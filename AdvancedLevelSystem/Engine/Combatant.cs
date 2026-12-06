using System;
using System.Collections.Generic;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Persistence;
using ProjectM;
using Unity.Entities;

namespace AdvancedLevelSystem.Engine;

public readonly record struct PendingStatHit(Entity EventEntity, StatChangeEvent EventData);

public static class Combatant
{
    // STATE
    private static readonly Dictionary<ulong, double> FractionalLeechVisual = new();
    private static readonly Dictionary<long, double> ProcessedStatEvents = new();
    private static double _lastStatPruneTime;

    private static long PackEntity(Entity e)
    {
        return ((long)e.Index << 32) | (uint)e.Version;
    }

    // SYNTHETIC_STAT_EVENT_GUARD
    public static void SpawnSyntheticStatChange(EntityManager em, Entity target, Entity source, float change, int flags)
    {
        if (Math.Abs(change) < 0.001f || !Runtime.Exists(em, target))
            return;

        try
        {
            var evEntity = StatChangeEvent.CreateStatChangeEvent(
                em,
                StatType.Health,
                target,
                change,
                flags,
                StatChangeReason.Default,
                source);

            if (evEntity != Entity.Null)
                ProcessedStatEvents[PackEntity(evEntity)] = Runtime.GetServerTime();
        }
        catch
        {
        }
    }

    // WEAPON_AND_SPELL_COMBAT_DISPATCH
    public static void ProcessCombatStatChanges(EntityManager em, World world, List<PendingStatHit> batch)
    {
        double now = Runtime.GetServerTime(world);
        if (now - _lastStatPruneTime >= 5.0)
        {
            _lastStatPruneTime = now;
            if (ProcessedStatEvents.Count > 256)
            {
                var stale = new List<long>();
                foreach (var kvp in ProcessedStatEvents)
                {
                    if (now - kvp.Value > 6.0)
                        stale.Add(kvp.Key);
                }
                for (int s = 0; s < stale.Count; s++)
                    ProcessedStatEvents.Remove(stale[s]);
            }
        }

        for (int i = 0; i < batch.Count; i++)
        {
            var item = batch[i];
            if (!ProcessedStatEvents.TryAdd(PackEntity(item.EventEntity), now))
                continue;

            var ev = item.EventData;
            if (ev.StatType != StatType.Health || ev.Change >= -0.01f)
                continue;

            if (!Runtime.Exists(em, ev.Entity) || Runtime.Has<Dead>(em, ev.Entity))
                continue;

            if (!Runtime.TryRead<EntityCategory>(em, ev.Entity, out var cat) || cat.MainCategory != MainEntityCategory.Unit)
                continue;

            bool isDoT = (ev.StatChangeFlags & (int)StatChangeFlag.IsDoT) != 0;
            if (!isDoT && ev.Change < -1.2f)
            {
                float mitigation = Metamorph.GetIncomingDamageMitigation(em, world, ev.Entity);
                if (mitigation > 0.01f)
                {
                    float reduced = MathF.Min(ev.Change * 0.35f, ev.Change + mitigation);
                    if (MathF.Abs(reduced - ev.Change) > 0.01f)
                    {
                        ev.Change = reduced;
                        ev.OriginalChange = reduced;
                        Runtime.TryWrite(em, item.EventEntity, in ev);
                    }
                }
            }

            if (!Resolver.TryResolvePlayerFromSource(em, world, ev.Source, Entity.Null, out var player, out string abilityName, out string groupName))
                continue;

            if (ev.Entity == player.CharacterEntity)
                continue;

            bool isPrimary = (ev.StatChangeFlags & (int)StatChangeFlag.PrimaryAttack) != 0;
            bool isCrit = (ev.StatChangeFlags & (int)StatChangeFlag.IsCritical) != 0;

            if (Metamorph.TryProcessBearFormHit(em, world, item.EventEntity, ev, in player, abilityName, groupName, isDoT))
                continue;

            string schoolStr = string.Empty;
            if (Runtime.TryRead<SchoolDebuffData>(em, ev.Source, out var debuffSchool))
                schoolStr = debuffSchool.AbilitySchool.ToString();
            else if (Runtime.TryRead<AbilityOwner>(em, ev.Source, out var abOwner) && Runtime.TryRead<VBloodAbilityData>(em, abOwner.AbilityGroup._Entity, out var vba))
                schoolStr = vba.AbilitySchool.ToString();

            var spellBranch = !isPrimary && !Branches.IsWeaponAbilityToken(abilityName, groupName)
                ? Branches.MapSpellSchool(schoolStr, abilityName, groupName)
                : null;

            if (spellBranch != null)
            {
                Sorcerer.ProcessSpellHit(em, world, item.EventEntity, ev, in player, spellBranch.Value, isDoT, isCrit);
                continue;
            }

            var weaponBranch = player.EquippedWeaponBranch is null or BranchId.Fishing
                ? BranchId.Unarmed
                : player.EquippedWeaponBranch.Value;

            var (flatDamage, flatCritDamage, flatLifeSteal, _, _) = Store.Instance.GetBranchSkills(player.PlatformId, player.CharacterName, weaponBranch);

            float extraDmg = 0f;
            if (!isDoT && flatDamage > 0.0)
                extraDmg += (float)flatDamage;

            if (isCrit && flatCritDamage > 0.0)
                extraDmg += (float)flatCritDamage;

            if (extraDmg > 0.001f)
            {
                ev.Change -= extraDmg;
                ev.OriginalChange -= extraDmg;
                Runtime.TryWrite(em, item.EventEntity, in ev);
            }

            if (!isDoT && flatLifeSteal > 0.001)
                ApplyFlatLifeSteal(em, in player, (float)flatLifeSteal);
        }
    }

    private static void ApplyFlatLifeSteal(EntityManager em, in ResolvedPlayer player, float healAmount)
    {
        if (healAmount <= 0f || !Runtime.TryRead<Health>(em, player.CharacterEntity, out var hp) || hp.IsDead)
            return;

        if (hp.Value >= hp.MaxHealth._Value - 0.01f)
            return;

        FractionalLeechVisual.TryGetValue(player.PlatformId, out double accum);
        accum += healAmount;

        int flags = (int)(StatChangeFlag.IsLeech | StatChangeFlag.TrueHealing);
        if (accum >= 1.0)
        {
            flags |= (int)StatChangeFlag.ShowSct;
            accum -= Math.Floor(accum);
        }
        FractionalLeechVisual[player.PlatformId] = accum;

        SpawnSyntheticStatChange(em, player.CharacterEntity, player.CharacterEntity, healAmount, flags);
    }

    // WEAPON_ATTACK_SPEED_SYNC
    public static void SyncPlayerWeaponAttackSpeed(
        EntityManager em,
        World world,
        in ResolvedPlayer player,
        Entity abilityGroupEntity,
        string abilityName,
        string groupName)
    {
        Haste.SyncServerPlayerWeapon(em, world, in player, abilityGroupEntity, abilityName, groupName);
    }

    public static void Reset()
    {
        FractionalLeechVisual.Clear();
        ProcessedStatEvents.Clear();
        _lastStatPruneTime = 0.0;
        Haste.Reset();
    }
}

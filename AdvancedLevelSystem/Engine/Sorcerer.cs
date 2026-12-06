using System;
using System.Collections.Generic;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Language;
using AdvancedLevelSystem.Persistence;
using ProjectM;
using Unity.Entities;

namespace AdvancedLevelSystem.Engine;

public static partial class Sorcerer
{
    // STATE_TYPES
    private sealed class PeriodicDotState
    {
        public Entity Target;
        public Entity Attacker;
        public float DamagePerTick;
        public int RemainingTicks;
        public double NextTickTime;
    }

    private sealed class DelayedHitState
    {
        public Entity Target;
        public Entity Attacker;
        public float Damage;
        public double ExecuteAtTime;
    }

    private sealed class PlagueMark
    {
        public ResolvedPlayer Player;
        public float ExplosionDamage;
        public double ExpireTime;
    }

    // COLLECTIONS
    private static readonly Dictionary<(long TargetKey, BranchId School), PeriodicDotState> ActiveDots = new();
    private static readonly List<DelayedHitState> PendingDelayedHits = new();
    private static readonly Dictionary<long, PlagueMark> ActivePlagueMarks = new();
    private static readonly Dictionary<long, (double ExpireTime, double LastShatterTime)> FrostMarks = new();
    private static readonly Dictionary<(long TargetKey, BranchId School), double> SignatureProcCooldowns = new();
    private static readonly Dictionary<long, (BranchId School, double ExpireTime)> RecentSpellTags = new();
    private static EntityQuery _unitQuery;
    private static World? _unitQueryWorld;
    private static bool _unitQueryReady;
    private static double _lastPeriodicSweep;

    private static long PackEntity(Entity e) => ((long)e.Index << 32) | (uint)e.Version;

    // SPELL_COOLDOWN_REDUCTION
    public static void ApplySpellCooldownReduction(
        EntityManager em,
        World world,
        in ResolvedPlayer player,
        Entity abilityGroupEntity,
        string abilityName,
        string groupName)
    {
        if (abilityGroupEntity == Entity.Null || Branches.IsWeaponAbilityToken(abilityName, groupName))
            return;

        string schoolStr = Runtime.TryRead<VBloodAbilityData>(em, abilityGroupEntity, out var vba)
            ? vba.AbilitySchool.ToString()
            : string.Empty;

        var spellBranch = Branches.MapSpellSchool(schoolStr, abilityName, groupName);
        if (spellBranch == null)
            return;

        double cdReducePct = Store.Instance.GetSkillValue(player.PlatformId, player.CharacterName, spellBranch.Value, SkillSlot.Third);
        if (cdReducePct <= 0.05 || !Runtime.TryRead<AbilityCooldownState>(em, abilityGroupEntity, out var cdState))
            return;

        double now = Runtime.ReadGameServerTime(em, world);
        float rem = (float)(cdState.CooldownEndTime - now);
        if (rem <= 0.35f)
            return;

        float reduced = Math.Max(0.35f, rem * (1f - Math.Clamp((float)cdReducePct, 0f, 35f) * 0.01f));
        cdState.CooldownEndTime = now + reduced;
        cdState.CurrentCooldown = reduced;
        Runtime.TryWrite(em, abilityGroupEntity, in cdState);
    }

    // SPELL_HIT_AND_SIGNATURES
    public static void ProcessSpellHit(
        EntityManager em,
        World world,
        Entity eventEntity,
        StatChangeEvent ev,
        in ResolvedPlayer player,
        BranchId spellBranch,
        bool isDoT,
        bool isCrit)
    {
        var (flatSpellDmg, flatSpellCrit, _, _, _) = Store.Instance.GetBranchSkills(player.PlatformId, player.CharacterName, spellBranch);
        var (sigLevel, sigValue) = Store.Instance.GetSkillLevelAndValue(player.PlatformId, player.CharacterName, spellBranch, SkillSlot.Fourth);

        float bonusDirect = 0f;
        if (!isDoT && flatSpellDmg > 0.0)
            bonusDirect += (float)flatSpellDmg;

        if (isCrit && flatSpellCrit > 0.0)
            bonusDirect += (float)flatSpellCrit;

        double now = Runtime.GetServerTime(world);
        long targetKey = PackEntity(ev.Entity);
        RecentSpellTags[targetKey] = (spellBranch, now + 6.0);

        if (!isDoT && spellBranch == BranchId.FrostMagic && sigLevel > 0 && sigValue > 0.0)
        {
            if (FrostMarks.TryGetValue(targetKey, out var frost) && now <= frost.ExpireTime && now - frost.LastShatterTime >= 0.6)
            {
                bonusDirect += 4.5f + (float)(sigValue * 2.0);
                FrostMarks[targetKey] = (now + 4.5, now);
                Rewards.EmitProcFloating(em, in player, ev.Entity, Texts.FloatFrostShatter);
            }
            else
            {
                FrostMarks[targetKey] = (now + 4.5, frost.LastShatterTime);
            }
        }

        if (bonusDirect > 0.001f)
        {
            ev.Change -= bonusDirect;
            ev.OriginalChange -= bonusDirect;
            Runtime.TryWrite(em, eventEntity, in ev);
        }

        if (isDoT || sigLevel <= 0 || sigValue <= 0.0)
            return;

        ApplySignatureEffect(em, world, ev.Entity, targetKey, in player, spellBranch, sigLevel, sigValue, now);
    }

    private static void ApplySignatureEffect(
        EntityManager em,
        World world,
        Entity target,
        long targetKey,
        in ResolvedPlayer player,
        BranchId spellBranch,
        int sigLevel,
        double sigValue,
        double now)
    {
        switch (spellBranch)
        {
            case BranchId.BloodMagic:
            {
                int durationTicks = Math.Clamp(2 + (sigLevel - 1) / 5, 2, 8);
                float dps = sigLevel <= 1 ? 5.0f : 5.0f + (float)Math.Max(0.0, sigValue - 0.35) * 1.5f;
                RegisterOrRefreshDot(target, targetKey, player.CharacterEntity, BranchId.BloodMagic, dps, durationTicks, now);
                break;
            }
            case BranchId.UnholyMagic:
            {
                RegisterOrRefreshDot(target, targetKey, player.CharacterEntity, BranchId.UnholyMagic, 3.0f + (float)sigValue, 4, now);
                ActivePlagueMarks[targetKey] = new PlagueMark
                {
                    Player = player,
                    ExplosionDamage = 8.0f + (float)(sigValue * 2.5),
                    ExpireTime = now + 4.5
                };
                break;
            }
            case BranchId.IllusionMagic:
            {
                if (!CanProcSignature(targetKey, BranchId.IllusionMagic, now, 0.5) || !Store.Instance.RollTrigger(Math.Min(55.0, 15.0 + sigValue * 0.40)))
                    break;

                MarkSignatureProc(targetKey, BranchId.IllusionMagic, now);
                PendingDelayedHits.Add(new DelayedHitState
                {
                    Target = target,
                    Attacker = player.CharacterEntity,
                    Damage = 4.0f + (float)(sigValue * 1.8),
                    ExecuteAtTime = now + 0.35
                });

                Combatant.SpawnSyntheticStatChange(
                    em,
                    player.CharacterEntity,
                    player.CharacterEntity,
                    2.0f + (float)(sigValue * 0.8),
                    (int)(StatChangeFlag.IsLeech | StatChangeFlag.TrueHealing | StatChangeFlag.ShowSct));

                Rewards.EmitProcFloating(em, in player, target, Texts.FloatPhantomEcho);
                break;
            }
            case BranchId.ChaosMagic:
            {
                RegisterOrRefreshDot(target, targetKey, player.CharacterEntity, BranchId.ChaosMagic, 3.5f + (float)sigValue, 3, now);
                if (!CanProcSignature(targetKey, BranchId.ChaosMagic, now, 0.65) || !Store.Instance.RollTrigger(Math.Min(55.0, 15.0 + sigValue * 0.40)))
                    break;

                MarkSignatureProc(targetKey, BranchId.ChaosMagic, now);
                int hitCount = DamageNearbyHostileUnits(em, world, player.CharacterEntity, target, 5.0f, 5, 6.0f + (float)(sigValue * 2.2), BranchId.ChaosMagic, now);
                if (hitCount > 0)
                    Rewards.EmitProcFloating(em, in player, target, string.Format(Texts.TurkishCulture, Texts.FloatChaosBlast, hitCount));
                break;
            }
            case BranchId.StormMagic:
            {
                if (!CanProcSignature(targetKey, BranchId.StormMagic, now, 0.45) || !Store.Instance.RollTrigger(Math.Min(60.0, 18.0 + sigValue * 0.42)))
                    break;

                MarkSignatureProc(targetKey, BranchId.StormMagic, now);
                int maxArcs = Math.Clamp(1 + (int)(sigValue / 15.0), 1, 5);
                int arced = DamageNearbyHostileUnits(em, world, player.CharacterEntity, target, 7.0f, maxArcs, 5.0f + (float)(sigValue * 1.8), BranchId.StormMagic, now);
                if (arced > 0)
                    Rewards.EmitProcFloating(em, in player, target, string.Format(Texts.TurkishCulture, Texts.FloatChainLightning, arced));
                break;
            }
        }
    }
}

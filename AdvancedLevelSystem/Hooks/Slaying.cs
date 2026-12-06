using System;
using System.Collections.Generic;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Engine;
using AdvancedLevelSystem.Language;
using AdvancedLevelSystem.Persistence;
using AdvancedLevelSystem.Preferences;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM;
using ProjectM.Gameplay.Systems;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedLevelSystem.Hooks;

// UNIT_AND_VBLOOD_KILL_HOOK
[HarmonyPatch(typeof(OnDeathSystem), nameof(OnDeathSystem.OnUpdate))]
public static class Slaying
{
    public static ManualLogSource? Log { get; set; }
    private static readonly Dictionary<long, double> ProcessedKills = new();

    private static long PackEntity(Entity e)
    {
        return ((long)e.Index << 32) | (uint)e.Version;
    }

    [HarmonyPrefix]
    public static void Prefix(OnDeathSystem __instance)
    {
        if (!Options.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (!Runtime.IsServerWorld(world))
                return;

            var query = __instance._Query;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            double now = Runtime.GetServerTime(world);
            PruneKills(now);

            var events = new List<DeathEvent>();
            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    if (Runtime.TryRead<DeathEvent>(em, entities[i], out var ev))
                        events.Add(ev);
                }
            }
            finally
            {
                if (entities.IsCreated)
                    entities.Dispose();
            }

            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                if (!Runtime.Exists(em, ev.Died) || Runtime.Has<PlayerCharacter>(em, ev.Died))
                    continue;

                if (!Runtime.TryRead<EntityCategory>(em, ev.Died, out var cat) || cat.MainCategory != MainEntityCategory.Unit)
                    continue;

                if (cat.UnitCategory is UnitCategory.CastleObject or UnitCategory.TargetDummy or UnitCategory.PlayerVampire or UnitCategory.Fish)
                    continue;

                if (Runtime.TryRead<Follower>(em, ev.Died, out var deadFollower) &&
                    deadFollower.Followed._Value != Entity.Null &&
                    Runtime.Has<PlayerCharacter>(em, deadFollower.Followed._Value))
                {
                    continue;
                }

                float maxHp = Runtime.TryRead<Health>(em, ev.Died, out var hpComp) ? hpComp.MaxHealth._Value : 0f;
                string diedName = Runtime.TryRead<PrefabGUID>(em, ev.Died, out var dGuid) ? Resolver.ResolvePrefabName(dGuid, world) : string.Empty;
                if (maxHp <= 0.1f || diedName.Contains("Breakable", StringComparison.OrdinalIgnoreCase) || diedName.Contains("TargetDummy", StringComparison.OrdinalIgnoreCase))
                    continue;

                long killKey = PackEntity(ev.Died);
                if (ProcessedKills.ContainsKey(killKey))
                    continue;

                if (!Resolver.TryResolvePlayerFromSource(em, world, ev.Source, ev.Killer, out var player, out string abilityName, out string groupName))
                    continue;

                ProcessedKills[killKey] = now;
                Sorcerer.TryTriggerPlagueDeathExplosion(em, world, ev.Died);

                string schoolStr = string.Empty;
                if (Runtime.TryRead<SchoolDebuffData>(em, ev.Source, out var debuffSchool))
                    schoolStr = debuffSchool.AbilitySchool.ToString();
                else if (Runtime.TryRead<AbilityOwner>(em, ev.Source, out var abOwner) && Runtime.TryRead<VBloodAbilityData>(em, abOwner.AbilityGroup._Entity, out var vba))
                    schoolStr = vba.AbilitySchool.ToString();

                BranchId? targetBranch = Branches.MapSpellSchool(schoolStr, abilityName, groupName);
                if (targetBranch == null && ev.Source == player.CharacterEntity && Sorcerer.TryGetRecentSpellSchool(ev.Died, now, out var recentSchool))
                    targetBranch = recentSchool;

                if (targetBranch == null || Branches.IsWeaponAbilityToken(abilityName, groupName))
                    targetBranch = player.EquippedWeaponBranch ?? BranchId.Unarmed;

                if (Branches.TryMapShapeshiftToken($"{abilityName}|{groupName}", out var formBranch) ||
                    Metamorph.TryDetectActiveShapeshiftForm(em, world, player.CharacterEntity, out formBranch))
                    targetBranch = formBranch;

                if (targetBranch == BranchId.Fishing)
                    targetBranch = BranchId.Unarmed;

                int unitLvl = Runtime.TryRead<UnitLevel>(em, ev.Died, out var ul) ? ul.Level._Value : 1;
                int hudEntryType = Runtime.TryRead<CharacterHUD>(em, ev.Died, out var chud) ? chud.PrefabTypeInt._Value : 1;
                int unitCatId = cat.UnitCategoryInt._Value;
                float bloodQuality = Runtime.TryRead<BloodConsumeSource>(em, ev.Died, out var bcs) ? bcs.BloodQuality : 0f;
                bool isMinion = Runtime.Has<Minion>(em, ev.Died);
                bool isVBlood = cat.MaterialCategory == MaterialCategory.VBlood
                             || Runtime.Has<VBloodUnit>(em, ev.Died)
                             || diedName.Contains("VBlood", StringComparison.OrdinalIgnoreCase);

                var killProfile = new CombatKillProfile(
                    unitLvl,
                    player.GearLevel,
                    hudEntryType,
                    unitCatId,
                    maxHp,
                    bloodQuality,
                    isMinion,
                    isVBlood,
                    diedName);

                double rawXp = Store.Instance.RollCombatXp(in killProfile, out string bonusTag);
                var outcome = Store.Instance.GrantBranchXp(player.PlatformId, player.CharacterName, targetBranch.Value, rawXp);
                Rewards.NotifyXpAndLevels(em, in player, ev.Died, outcome, isVBlood, bonusTag);
            }
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Texts.TurkishCulture, Texts.RuntimeWarning, nameof(Slaying), ex.Message));
        }
    }

    private static void PruneKills(double now)
    {
        if (ProcessedKills.Count <= 512)
            return;

        var stale = new List<long>();
        foreach (var kvp in ProcessedKills)
        {
            if (now - kvp.Value > 30.0)
                stale.Add(kvp.Key);
        }

        for (int i = 0; i < stale.Count; i++)
            ProcessedKills.Remove(stale[i]);
    }

    public static void Reset()
    {
        ProcessedKills.Clear();
    }
}

// VBLOOD_EXTRACT_BONUS_HOOK
[HarmonyPatch(typeof(VBloodSystem), nameof(VBloodSystem.OnUpdate))]
public static class VBloodExtractPatch
{
    [HarmonyPrefix]
    public static void Prefix(VBloodSystem __instance)
    {
        if (!Options.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (!Runtime.IsServerWorld(world))
                return;

            var list = __instance.EventList;
            if (!list.IsCreated || list.Length == 0)
                return;

            var em = __instance.EntityManager;
            for (int i = 0; i < list.Length; i++)
            {
                var ev = list[i];
                if (!Resolver.TryBuildResolvedPlayer(em, world, ev.Target, out var player))
                    continue;

                var branch = player.EquippedWeaponBranch is null or BranchId.Fishing
                    ? BranchId.Unarmed
                    : player.EquippedWeaponBranch.Value;

                int vbRefLvl = Math.Max(20, (int)MathF.Round(player.GearLevel));
                var vbProfile = new CombatKillProfile(vbRefLvl, player.GearLevel, 5, 0, 1500f, 100f, false, true, "VBloodExtract");
                double bonusXp = Store.Instance.RollCombatXp(in vbProfile, out _) * 0.75;
                var outcome = Store.Instance.GrantBranchXp(player.PlatformId, player.CharacterName, branch, bonusXp);
                Rewards.NotifyXpAndLevels(em, in player, player.CharacterEntity, outcome, true);
            }
        }
        catch (Exception ex)
        {
            Slaying.Log?.LogWarning(string.Format(Texts.TurkishCulture, Texts.RuntimeWarning, nameof(VBloodExtractPatch), ex.Message));
        }
    }
}

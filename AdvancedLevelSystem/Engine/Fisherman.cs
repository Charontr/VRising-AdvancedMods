using System;
using System.Collections.Generic;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Language;
using AdvancedLevelSystem.Persistence;
using ProjectM;
using Stunlock.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace AdvancedLevelSystem.Engine;

public static class Fisherman
{
    // STATE
    private static readonly Dictionary<int, (ulong PlatformId, string CharName, Entity CharEntity, double CastTime)> ActiveFishers = new();
    private static readonly List<int> ExpiredFisherKeys = new(8);

    public static bool HasActiveFishingWindow(double now)
    {
        if (ActiveFishers.Count == 0)
            return false;

        ExpiredFisherKeys.Clear();
        bool anyValid = false;
        foreach (var kvp in ActiveFishers)
        {
            if (now - kvp.Value.CastTime <= 15.0)
                anyValid = true;
            else
                ExpiredFisherKeys.Add(kvp.Key);
        }

        for (int i = 0; i < ExpiredFisherKeys.Count; i++)
            ActiveFishers.Remove(ExpiredFisherKeys[i]);

        return anyValid;
    }

    // CAST_AND_FLAT_FAST_PULL
    public static void NotifyPlayerFishingAction(EntityManager em, World world, in ResolvedPlayer player, Entity abilityGroupEntity)
    {
        double now = Runtime.GetServerTime(world);
        ActiveFishers[player.CharacterEntity.Index] = (player.PlatformId, player.CharacterName, player.CharacterEntity, now);

        double cdReducePct = Store.Instance.GetSkillValue(player.PlatformId, player.CharacterName, BranchId.Fishing, SkillSlot.Third);
        if (cdReducePct <= 0.05 || !Runtime.TryRead<AbilityCooldownState>(em, abilityGroupEntity, out var cdState))
            return;

        double gameNow = Runtime.ReadGameServerTime(em, world);
        float remaining = (float)(cdState.CooldownEndTime - gameNow);
        if (remaining <= 0.2f)
            return;

        float reduced = Math.Max(0.2f, remaining * (1f - Math.Clamp((float)cdReducePct, 0f, 35f) * 0.01f));
        cdState.CooldownEndTime = gameNow + reduced;
        cdState.CurrentCooldown = reduced;
        Runtime.TryWrite(em, abilityGroupEntity, in cdState);
    }

    // CATCH_AND_TREASURE
    public static void TryProcessFishingLootObtained(EntityManager em, World world, Entity ownerCharEntity, PrefabGUID itemGuid, int amount)
    {
        if (amount <= 0 || itemGuid._Value == 0)
            return;

        if (Rewards.ConsumeSuppressedGrant(ownerCharEntity, itemGuid))
            return;

        double now = Runtime.GetServerTime(world);
        if (!ActiveFishers.TryGetValue(ownerCharEntity.Index, out var session) || now - session.CastTime > 12.0)
            return;

        if (!Resolver.TryBuildResolvedPlayer(em, world, ownerCharEntity, out var player))
            return;

        string itemName = Resolver.ResolvePrefabName(itemGuid, world);
        if (itemName.StartsWith("Item_Weapon_", StringComparison.OrdinalIgnoreCase))
            return;

        var (flatExtraCatch, rareTreasureScore, _, _, _) = Store.Instance.GetBranchSkills(player.PlatformId, player.CharacterName, BranchId.Fishing);

        int bonusFish = Progression.ComputeGuaranteedCount(flatExtraCatch);
        if (bonusFish > 0 && Rewards.TryGrantItem(em, world, player.CharacterEntity, itemGuid, bonusFish))
            Rewards.EmitBonusResourceFloating(em, in player, player.CharacterEntity, itemName, bonusFish, false);

        if (rareTreasureScore > 0.0 && Store.Instance.RollTrigger(rareTreasureScore)
            && Rewards.TryResolveFishingTreasure(world, rareTreasureScore, out var tGuid, out string tName, out int tAmt)
            && Rewards.TryGrantItem(em, world, player.CharacterEntity, tGuid, tAmt))
        {
            Rewards.EmitBonusResourceFloating(em, in player, player.CharacterEntity, tName, tAmt, true);
        }

        double rawXp = Store.Instance.RollFishingXp(itemName);
        var outcome = Store.Instance.GrantBranchXp(player.PlatformId, player.CharacterName, BranchId.Fishing, rawXp);
        Rewards.NotifyXpAndLevels(em, in player, player.CharacterEntity, outcome);
    }

    // VORTEX_PRESERVATION
    public static void TryPreserveFishingSpot(EntityManager em, World world, Entity destroyedEntity)
    {
        if (ActiveFishers.Count == 0 || !Runtime.TryRead<PrefabGUID>(em, destroyedEntity, out var spotGuid))
            return;

        string spotName = Resolver.ResolvePrefabName(spotGuid, world);
        if (!spotName.Contains("Fish", StringComparison.OrdinalIgnoreCase)
            || spotName.StartsWith("AB_", StringComparison.OrdinalIgnoreCase)
            || spotName.StartsWith("Item_", StringComparison.OrdinalIgnoreCase))
            return;

        if (!Runtime.TryReadPosition(em, destroyedEntity, out float3 spotPos))
            return;

        double now = Runtime.GetServerTime(world);
        ResolvedPlayer matchedPlayer = default;
        bool found = false;

        foreach (var kvp in ActiveFishers.Values)
        {
            if (now - kvp.CastTime > 15.0 || !Runtime.TryReadPosition(em, kvp.CharEntity, out float3 pPos))
                continue;

            if (math.distancesq(spotPos.xz, pPos.xz) <= 400f && Resolver.TryBuildResolvedPlayer(em, world, kvp.CharEntity, out matchedPlayer))
            {
                found = true;
                break;
            }
        }

        if (!found)
            return;

        double vortexScore = Store.Instance.GetSkillValue(matchedPlayer.PlatformId, matchedPlayer.CharacterName, BranchId.Fishing, SkillSlot.Fourth);
        if (vortexScore <= 0.0 || !Store.Instance.RollTrigger(vortexScore))
            return;

        var ps = Runtime.GetPrefabSystem(world);
        if (ps == null || !ps._PrefabLookupMap.IsCreated || !ps._PrefabLookupMap.GuidToEntityMap.IsCreated)
            return;

        if (!ps._PrefabLookupMap.GuidToEntityMap.ContainsKey(spotGuid))
            return;

        try
        {
            Entity prefabEnt = ps._PrefabLookupMap.GuidToEntityMap[spotGuid];
            Entity respawned = em.Instantiate(prefabEnt);
            if (Runtime.TryRead<Translation>(em, respawned, out var tr))
            {
                tr.Value = spotPos;
                Runtime.TryWrite(em, respawned, in tr);
            }
            if (Runtime.TryRead<LocalTransform>(em, respawned, out var lt))
            {
                lt.Position = spotPos;
                Runtime.TryWrite(em, respawned, in lt);
            }

            Rewards.EmitProcFloating(em, in matchedPlayer, respawned, Texts.FloatVortexSaved);
        }
        catch
        {
        }
    }

    public static void Reset()
    {
        ActiveFishers.Clear();
    }
}

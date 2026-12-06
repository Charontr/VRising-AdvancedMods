using System;
using System.Collections.Generic;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Persistence;
using ProjectM;
using ProjectM.CastleBuilding;
using ProjectM.Network;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedLevelSystem.Engine;

public static partial class Artisan
{
    // SNAPSHOT_RECORDS
    private readonly record struct PendingCraftSnapshot(
        Entity Station,
        int PrevQueueLen,
        PrefabGUID RecipeGuid,
        float PrevProgress,
        Entity InitiateUser,
        float VanillaDuration);

    private readonly record struct TrackedWorkstationBoost(
        PrefabGUID RecipeGuid,
        int QueueLen,
        float LastProgress,
        double AppliedSpeedPct);

    private readonly record struct TrackedRefinerState(
        PrefabGUID RecipeGuid,
        double AdjustedStartTime,
        RefinementStatus Status,
        int PrevInputTotal,
        int PrevOutputTotal,
        bool BoostApplied,
        double AppliedSpeedPct);

    // STATE
    private static readonly List<PendingCraftSnapshot> CraftSnapshots = new(32);
    private static readonly Dictionary<long, TrackedWorkstationBoost> WorkstationBoosts = new(32);
    private static readonly Dictionary<long, TrackedRefinerState> RefinerStates = new(64);
    private static readonly Dictionary<long, ForgeState> LastForgeStates = new();
    private static readonly Dictionary<long, FusionForgeState> LastFusionStates = new();
    private static readonly Dictionary<long, Entity> LastJewelCraftedEntities = new();
    private static readonly Dictionary<long, PrefabGUID> LastJewelRecipes = new();

    private static EntityQuery _workstationQuery;
    private static EntityQuery _refinerQuery;
    private static EntityQuery _forgeQuery;
    private static EntityQuery _fusionQuery;
    private static EntityQuery _jewelQuery;
    private static EntityQuery _userQuery;
    private static World? _queryWorld;
    private static bool _queriesReady;
    private static double _lastRefineTickClock;
    private static double _lastJewelBoostTime;

    private static long PackEntity(Entity e) => ((long)e.Index << 32) | (uint)e.Version;

    // QUERY_INITIALIZATION
    private static void EnsureQueries(EntityManager em, World world)
    {
        if (_queriesReady && _queryWorld == world)
            return;

        _workstationQuery = Runtime.CreateQuery<QueuedWorkstationCraftAction>(em, false);
        _refinerQuery = Runtime.CreateQuery<Refinementstation>(em, true);
        _forgeQuery = Runtime.CreateQuery<Forge_Shared>(em, true);
        _fusionQuery = Runtime.CreateQuery<FusionForge_Shared>(em, false);
        _jewelQuery = Runtime.CreateQuery<JewelCraftingStation>(em, true);
        _userQuery = Runtime.CreateQuery<User>(em, false);

        _queryWorld = world;
        _queriesReady = true;
    }

    private static double GetEffectiveStationSpeedPct(EntityManager em, in ResolvedPlayer player, Entity stationEntity, BranchId branch)
    {
        double speedPct = Store.Instance.GetSkillValue(player.PlatformId, player.CharacterName, branch, SkillSlot.First);
        if (Runtime.Has<CastleHeartConnection>(em, stationEntity))
            speedPct += Store.Instance.GetSkillValue(player.PlatformId, player.CharacterName, BranchId.Construction, SkillSlot.First) + Nexus.GetSpiritCastleSpeedPct(player.PlatformId);
        return speedPct;
    }

    private static float ResolveVanillaStationSpeedMultiplier(EntityManager em, World world, Entity stationEntity)
    {
        try
        {
            var gds = Runtime.GetGameDataSystem(world);
            if (gds != null && gds.StationBonusLookupMap.IsCreated &&
                Runtime.TryRead<CastleWorkstation>(em, stationEntity, out var cw) &&
                Runtime.Has<StationBonusBuffer>(em, stationEntity))
            {
                var buf = em.GetBuffer<StationBonusBuffer>(stationEntity);
                bool hasBlood = cw.HasBloodEssence(buf, gds.StationBonusLookupMap, true);
                float mult = cw.GetProgressSpeedMultiplier(buf, gds.StationBonusLookupMap, hasBlood);
                if (mult > 0.05f && !float.IsNaN(mult) && !float.IsInfinity(mult))
                    return mult;
            }
        }
        catch
        {
        }

        return 1f;
    }

    // WORKSTATION_CRAFTING_CYCLE
    public static void BeforeUpdateCrafting(EntityManager em, World world, bool characterCraftOnly)
    {
        EnsureQueries(em, world);
        CraftSnapshots.Clear();
        if (_workstationQuery.IsEmptyIgnoreFilter)
            return;

        var stations = _workstationQuery.ToEntityArray(Allocator.Temp);
        try
        {
            for (int i = 0; i < stations.Length; i++)
            {
                Entity st = stations[i];
                bool isActorQueue = Runtime.Has<User>(em, st) || Runtime.Has<PlayerCharacter>(em, st);
                if (isActorQueue != characterCraftOnly)
                    continue;

                long key = PackEntity(st);
                if (Runtime.GetBufferLength<QueuedWorkstationCraftAction>(em, st) == 0)
                {
                    WorkstationBoosts.Remove(key);
                    continue;
                }
                Runtime.CompleteJobsSafe(em);
                var queue = Runtime.ReadBuffer<QueuedWorkstationCraftAction>(em, st);
                if (queue == null || queue.Count == 0)
                {
                    WorkstationBoosts.Remove(key);
                    continue;
                }

                var head = queue[0];
                if (head.RecipeGuid._Value == 0)
                    continue;

                if (head.Status == CraftingStatus.Normal &&
                    TryResolveStationAndBranch(em, world, st, head.InitiateUser, head.RecipeGuid, out var player, out var branch))
                {
                    double speedPct = GetEffectiveStationSpeedPct(em, in player, st, branch);
                    bool hasPrev = WorkstationBoosts.TryGetValue(key, out var prevBoost);
                    bool isNewQueueItem = !hasPrev
                                       || prevBoost.RecipeGuid._Value != head.RecipeGuid._Value
                                       || queue.Count != prevBoost.QueueLen
                                       || head.ProgressTime + 0.08f < prevBoost.LastProgress;

                    if (speedPct > 0.05 && (isNewQueueItem || speedPct > prevBoost.AppliedSpeedPct + 0.20))
                    {
                        float baseDur = ResolveRecipeDuration(world, head.RecipeGuid);
                        float vanillaMult = isActorQueue ? 1f : ResolveVanillaStationSpeedMultiplier(em, world, st);
                        float vanillaDur = MathF.Max(0.5f, baseDur / MathF.Max(0.1f, vanillaMult));
                        float remVanilla = MathF.Max(0f, vanillaDur - head.ProgressTime);
                        double oldFactor = isNewQueueItem ? 1.0 : 1.0 + Math.Max(0.0, prevBoost.AppliedSpeedPct) * 0.01;
                        double newFactor = 1.0 + speedPct * 0.01;
                        float shift = (float)Math.Max(0.0, remVanilla * (1.0 - oldFactor / newFactor));

                        if (shift > 0.005f)
                        {
                            try
                            {
                                var dynBuf = em.GetBuffer<QueuedWorkstationCraftAction>(st);
                                if (dynBuf.Length > 0)
                                {
                                    var act = dynBuf[0];
                                    act.ProgressTime = MathF.Min(vanillaDur - 0.04f, act.ProgressTime + shift);
                                    dynBuf[0] = act;
                                    head = act;
                                }
                            }
                            catch
                            {
                            }
                        }

                        WorkstationBoosts[key] = new TrackedWorkstationBoost(head.RecipeGuid, queue.Count, head.ProgressTime, speedPct);
                    }
                    else if (hasPrev)
                    {
                        WorkstationBoosts[key] = prevBoost with { QueueLen = queue.Count, LastProgress = head.ProgressTime };
                    }
                }

                CraftSnapshots.Add(new PendingCraftSnapshot(st, queue.Count, head.RecipeGuid, head.ProgressTime, head.InitiateUser,
                    MathF.Max(0.5f, ResolveRecipeDuration(world, head.RecipeGuid) / (isActorQueue ? 1f : ResolveVanillaStationSpeedMultiplier(em, world, st)))));
            }
        }
        finally
        {
            if (stations.IsCreated)
                stations.Dispose();
        }
    }

    public static void AfterUpdateCrafting(EntityManager em, World world)
    {
        if (CraftSnapshots.Count == 0)
            return;

        for (int i = 0; i < CraftSnapshots.Count; i++)
        {
            var snap = CraftSnapshots[i];
            if (!Runtime.Exists(em, snap.Station))
                continue;

            var queueAfter = Runtime.ReadBuffer<QueuedWorkstationCraftAction>(em, snap.Station);
            bool changedHead = queueAfter == null || queueAfter.Count == 0
                         || queueAfter.Count < snap.PrevQueueLen
                         || queueAfter[0].RecipeGuid._Value != snap.RecipeGuid._Value
                         || (snap.PrevProgress > 0.05f && queueAfter[0].ProgressTime + 0.04f < snap.PrevProgress);
            float step = Math.Clamp(UnityEngine.Time.deltaTime, 0.001f, 0.25f);
            bool finished = changedHead && snap.PrevProgress + step + 0.015f >= snap.VanillaDuration;

            if (finished)
                GrantStationCraftMastery(em, world, snap.Station, snap.InitiateUser, snap.RecipeGuid, Entity.Null, Entity.Null, false, false);
        }

        CraftSnapshots.Clear();
    }

    private static float ResolveRecipeDuration(World world, PrefabGUID recipeGuid)
    {
        if (recipeGuid._Value == 0)
            return 8f;

        var gds = Runtime.GetGameDataSystem(world);
        if (gds != null && gds.RecipeHashLookupMap.IsCreated && gds.RecipeHashLookupMap.TryGetValue(recipeGuid, out var rec))
            return MathF.Max(1f, rec.CraftDuration);

        return 8f;
    }

    public static void Reset()
    {
        CraftSnapshots.Clear();
        WorkstationBoosts.Clear();
        RefinerStates.Clear();
        LastForgeStates.Clear();
        LastFusionStates.Clear();
        LastJewelCraftedEntities.Clear();
        LastJewelRecipes.Clear();
        _queryWorld = null;
        _queriesReady = false;
        _lastRefineTickClock = 0.0;
        _lastJewelBoostTime = 0.0;
    }
}

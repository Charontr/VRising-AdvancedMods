using System;
using System.Collections.Generic;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Language;
using AdvancedLevelSystem.Persistence;
using ProjectM;
using ProjectM.Network;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace AdvancedLevelSystem.Engine;

public static partial class Architect
{
    // SNAPSHOT_MODELS
    private sealed class DeferredBuildCheck
    {
        public Entity CharacterEntity;
        public PrefabGUID PrefabGuid;
        public float3 SpawnPos;
        public double EnqueuedAt;
        public HashSet<long> ExistingNearby = null!;
    }

    private readonly record struct PendingWallpaper(
        Entity CharacterEntity,
        Entity TargetEntity,
        PrefabGUID BlueprintGuid,
        float3 TargetPos);

    private readonly record struct PendingRepair(
        Entity CharacterEntity,
        Entity TargetEntity,
        float PrevHealth,
        float MaxHealth,
        float3 TargetPos);

    private readonly record struct PendingDismantle(
        Entity CharacterEntity,
        Entity TargetEntity);

    private struct DismantleDebtEntry
    {
        public int Count;
        public double ExpiresAt;
    }

    // STATE
    private static readonly List<DeferredBuildCheck> DeferredBuilds = new(16);
    private static readonly HashSet<long> ClaimedSpawnEntities = new();
    private static readonly List<PendingWallpaper> PendingWallpapers = new(16);
    private static readonly List<PendingRepair> PendingRepairs = new(16);
    private static readonly List<PendingDismantle> PendingDismantles = new(16);
    private static readonly Dictionary<ulong, DismantleDebtEntry> DismantleDebts = new();
    private static readonly Dictionary<long, double> WallpaperCooldowns = new();

    private static EntityQuery _netIdSingletonQuery;
    private static EntityQuery _structureQuery;
    private static World? _queryWorld;
    private static bool _queryReady;
    private static double _lastDeferredSweepClock;
    private static bool _newBuilds;

    private static long PackEntity(Entity e) => ((long)e.Index << 32) | (uint)e.Version;

    // CAPTURE_BEFORE_PLACEMENT
    public static void BeforePlaceTileModels(PlaceTileModelSystem sys)
    {
        PendingWallpapers.Clear();
        PendingRepairs.Clear();
        PendingDismantles.Clear();
        _newBuilds = false;

        bool hasBuild = !sys._BuildTileQuery.IsEmptyIgnoreFilter;
        bool hasWallpaper = !sys._BuildWallpaperQuery.IsEmptyIgnoreFilter;
        bool hasRepair = !sys._RepairTileQuery.IsEmptyIgnoreFilter;
        bool hasDismantle = !sys._DismantleTileQuery.IsEmptyIgnoreFilter;
        if (!hasBuild && !hasWallpaper && !hasRepair && !hasDismantle)
            return;

        var world = sys.World;
        var em = sys.EntityManager;
        EnsureQueries(em, world);
        double now = Runtime.GetServerTime(world);

        if (hasBuild)
        {
            var ents = sys._BuildTileQuery.ToEntityArray(Allocator.Temp);
            NativeArray<Entity> structEnts = default;
            NativeArray<Translation> structPos = default;
            bool structLoaded = false;

            try
            {
                for (int i = 0; i < ents.Length; i++)
                {
                    Entity evEnt = ents[i];
                    if (!Runtime.TryRead<BuildTileModelEvent>(em, evEnt, out var ev) || ev.PrefabGuid._Value == 0)
                        continue;
                    if (ev.RebuildUniqueKey.Id != 0)
                        continue;
                    if (!Runtime.TryRead<FromCharacter>(em, evEnt, out var from) || !Runtime.Exists(em, from.Character))
                        continue;

                    if (!structLoaded)
                    {
                        if (!_structureQuery.IsEmptyIgnoreFilter)
                        {
                            structEnts = _structureQuery.ToEntityArray(Allocator.Temp);
                            structPos = _structureQuery.ToComponentDataArray<Translation>(Allocator.Temp);
                        }
                        structLoaded = true;
                    }

                    float3 spawnPos = ev.SpawnTranslation.Value;
                    var existing = SnapshotNearbyKeysFast(em, structEnts, structPos, spawnPos, 6.2f);
                    _newBuilds = true;
                    DeferredBuilds.Add(new DeferredBuildCheck
                    {
                        CharacterEntity = from.Character,
                        PrefabGuid = ev.PrefabGuid,
                        SpawnPos = spawnPos,
                        EnqueuedAt = now,
                        ExistingNearby = existing
                    });
                }
            }
            finally
            {
                if (structEnts.IsCreated)
                    structEnts.Dispose();
                if (structPos.IsCreated)
                    structPos.Dispose();
                if (ents.IsCreated)
                    ents.Dispose();
            }
        }

        if (!hasWallpaper && !hasRepair && !hasDismantle)
            return;

        if (!TryGetNetworkLookup(em, out var netMap))
            return;

        if (hasDismantle)
        {
            var ents = sys._DismantleTileQuery.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < ents.Length; i++)
                {
                    Entity evEnt = ents[i];
                    if (!Runtime.TryRead<DismantleTileModelEvent>(em, evEnt, out var ev))
                        continue;
                    if (!Runtime.TryRead<FromCharacter>(em, evEnt, out var from) || !Runtime.Exists(em, from.Character))
                        continue;
                    if (!netMap.TryGetValue(ev.Target, out Entity targetEnt) || !IsAliveNotDestroyed(em, targetEnt))
                        continue;

                    PendingDismantles.Add(new PendingDismantle(from.Character, targetEnt));
                }
            }
            finally
            {
                if (ents.IsCreated)
                    ents.Dispose();
            }
        }

        if (hasRepair)
        {
            var ents = sys._RepairTileQuery.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < ents.Length; i++)
                {
                    Entity evEnt = ents[i];
                    if (!Runtime.TryRead<RepairTileModelEvent>(em, evEnt, out var ev))
                        continue;
                    if (!Runtime.TryRead<FromCharacter>(em, evEnt, out var from) || !Runtime.Exists(em, from.Character))
                        continue;
                    if (!netMap.TryGetValue(ev.Target, out Entity targetEnt) || !Runtime.TryRead<Health>(em, targetEnt, out var hp))
                        continue;
                    if (hp.Value + 0.5f >= hp.MaxHealth._Value)
                        continue;

                    Runtime.TryReadPosition(em, targetEnt, out float3 tPos);
                    PendingRepairs.Add(new PendingRepair(from.Character, targetEnt, hp.Value, hp.MaxHealth._Value, tPos));
                }
            }
            finally
            {
                if (ents.IsCreated)
                    ents.Dispose();
            }
        }

        if (hasWallpaper)
        {
            var ents = sys._BuildWallpaperQuery.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < ents.Length; i++)
                {
                    Entity evEnt = ents[i];
                    if (!Runtime.TryRead<BuildWallpaperEvent>(em, evEnt, out var ev) || ev.NewParentBlueprint._Value == 0)
                        continue;
                    if (!Runtime.TryRead<FromCharacter>(em, evEnt, out var from) || !Runtime.Exists(em, from.Character))
                        continue;
                    if (!netMap.TryGetValue(ev.Target, out Entity targetEnt) || !Runtime.Exists(em, targetEnt))
                        continue;

                    long wallKey = PackEntity(targetEnt);
                    if (WallpaperCooldowns.TryGetValue(wallKey, out double until) && now < until)
                        continue;

                    Runtime.TryReadPosition(em, targetEnt, out float3 tPos);
                    PendingWallpapers.Add(new PendingWallpaper(from.Character, targetEnt, ev.NewParentBlueprint, tPos));
                }
            }
            finally
            {
                if (ents.IsCreated)
                    ents.Dispose();
            }
        }
    }

    // VERIFY_AND_REWARD_AFTER_PLACEMENT
    public static void AfterPlaceTileModels(PlaceTileModelSystem sys)
    {
        if (PendingDismantles.Count == 0 &&
            PendingRepairs.Count == 0 &&
            PendingWallpapers.Count == 0 &&
            DeferredBuilds.Count == 0)
        {
            return;
        }

        var world = sys.World;
        var em = sys.EntityManager;
        if (!_newBuilds && PendingDismantles.Count == 0 && PendingRepairs.Count == 0 && PendingWallpapers.Count == 0)
        {
            ProcessDeferredBuilds(em, world, false);
            return;
        }
        try { sys.Dependency.Complete(); }
        catch { }

        double now = Runtime.GetServerTime(world);

        for (int i = 0; i < PendingDismantles.Count; i++)
        {
            var dis = PendingDismantles[i];
            if (!IsAliveNotDestroyed(em, dis.TargetEntity) &&
                Resolver.TryBuildResolvedPlayer(em, world, dis.CharacterEntity, out var dPlayer))
            {
                RecordDismantleDebt(dPlayer.PlatformId, now);
            }
        }

        for (int i = 0; i < PendingRepairs.Count; i++)
        {
            var rep = PendingRepairs[i];
            if (!Runtime.TryRead<Health>(em, rep.TargetEntity, out var afterHp) || afterHp.Value <= rep.PrevHealth + 0.5f)
                continue;
            if (!Resolver.TryBuildResolvedPlayer(em, world, rep.CharacterEntity, out var player))
                continue;

            float3 pos = math.lengthsq(rep.TargetPos) > 0.01f
                ? rep.TargetPos
                : (Runtime.TryReadPosition(em, player.CharacterEntity, out float3 pPos) ? pPos : float3.zero);
            double rawXp = Store.Instance.RollConstructionXp("Repair", 4, true, out _);
            var outcome = Store.Instance.GrantBranchXp(player.PlatformId, player.CharacterName, BranchId.Construction, rawXp);
            Rewards.NotifyXpAndLevelsAtPos(in player, pos, true, pos, true, outcome, false, Texts.TagRepair, true);
        }

        for (int i = 0; i < PendingWallpapers.Count; i++)
        {
            var wp = PendingWallpapers[i];
            if (!Resolver.TryBuildResolvedPlayer(em, world, wp.CharacterEntity, out var player))
                continue;

            if (WallpaperCooldowns.Count > 256)
                WallpaperCooldowns.Clear();

            WallpaperCooldowns[PackEntity(wp.TargetEntity)] = now + 45.0;
            AwardStructurePlacement(em, world, in player, wp.BlueprintGuid, wp.TargetPos, true, Entity.Null);
        }

        PendingWallpapers.Clear();
        PendingRepairs.Clear();
        PendingDismantles.Clear();

        if (DeferredBuilds.Count > 0)
            ProcessDeferredBuilds(em, world, _newBuilds);
        _newBuilds = false;
    }

    // DEFERRED_SPAWN_BARRIER_VERIFICATION
    public static void TickDeferredBuilds(EntityManager em, World world)
    {
        if (DeferredBuilds.Count == 0)
            return;

        ProcessDeferredBuilds(em, world, false);
    }

    private static void ProcessDeferredBuilds(EntityManager em, World world, bool immediate)
    {
        double now = Runtime.GetServerTime(world);
        if (!immediate && now - _lastDeferredSweepClock < 0.06)
            return;

        _lastDeferredSweepClock = now;
        EnsureQueries(em, world);

        var candidates = GatherBoundedCandidates(em, DeferredBuilds, 6.2f);
        for (int i = DeferredBuilds.Count - 1; i >= 0; i--)
        {
            var chk = DeferredBuilds[i];
            if (TryFindNewlySpawnedStructure(chk, candidates, out Entity spawnedEnt, out float3 spawnedPos))
            {
                DeferredBuilds.RemoveAt(i);
                ClaimedSpawnEntities.Add(PackEntity(spawnedEnt));

                if (!Resolver.TryBuildResolvedPlayer(em, world, chk.CharacterEntity, out var player))
                    continue;
                if (TryConsumeDismantleDebt(player.PlatformId, now))
                    continue;

                AwardStructurePlacement(em, world, in player, chk.PrefabGuid, spawnedPos, false, spawnedEnt);
            }
            else if (now - chk.EnqueuedAt > 0.45)
            {
                DeferredBuilds.RemoveAt(i);
            }
        }

        if (DeferredBuilds.Count == 0 && ClaimedSpawnEntities.Count > 256)
            ClaimedSpawnEntities.Clear();
    }
}

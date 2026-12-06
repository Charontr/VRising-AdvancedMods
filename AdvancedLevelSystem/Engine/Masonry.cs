using System;
using System.Collections.Generic;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Language;
using AdvancedLevelSystem.Persistence;
using ProjectM;
using ProjectM.Network;
using ProjectM.Tiles;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace AdvancedLevelSystem.Engine;

public static partial class Architect
{
    // MASTERY_EXECUTION
    private static void AwardStructurePlacement(
        EntityManager em,
        World world,
        in ResolvedPlayer player,
        PrefabGUID blueprintGuid,
        float3 worldPos,
        bool isWallpaper,
        Entity spawnedEntity)
    {
        string bpName = Resolver.ResolvePrefabName(blueprintGuid, world);
        if ((string.IsNullOrEmpty(bpName) || bpName.StartsWith("Prefab_", StringComparison.Ordinal)) &&
            Runtime.Exists(em, spawnedEntity) &&
            Runtime.TryRead<PrefabGUID>(em, spawnedEntity, out var spGuid) &&
            spGuid._Value != 0)
        {
            bpName = Resolver.ResolvePrefabName(spGuid, world);
        }

        List<BlueprintRequirementBuffer>? reqs = ResolveBlueprintRequirements(em, world, blueprintGuid, spawnedEntity);
        int totalCost = 0;
        if (reqs != null)
        {
            for (int i = 0; i < reqs.Count; i++)
            {
                if (reqs[i].PrefabGUID._Value != 0 && reqs[i].Amount > 0)
                    totalCost += reqs[i].Amount;
            }
        }

        bool hasPos = math.lengthsq(worldPos) > 0.01f || Runtime.TryReadPosition(em, player.CharacterEntity, out worldPos);
        var (_, refundPct, freeBuildPct, catalystVal, _) = Store.Instance.GetBranchSkills(player.PlatformId, player.CharacterName, BranchId.Construction);

        Span<int> refundedPerReq = reqs == null ? Span<int>.Empty : reqs.Count <= 16 ? stackalloc int[reqs.Count] : new int[reqs.Count];
        refundedPerReq.Clear();

        if (refundPct > 0.05 && reqs is { Count: > 0 })
        {
            for (int i = 0; i < reqs.Count; i++)
            {
                var req = reqs[i];
                if (req.PrefabGUID._Value == 0 || req.Amount <= 0)
                    continue;

                int rawSaved = Store.Instance.ConsumeDeterministicSavings(player.PlatformId, BranchId.Construction, req.PrefabGUID._Value, req.Amount * (refundPct * 0.01));
                int saved = Math.Min(req.Amount, rawSaved);
                if (rawSaved > saved)
                    Store.Instance.RefundUnclaimedSavings(player.PlatformId, BranchId.Construction, req.PrefabGUID._Value, rawSaved - saved);
                if (saved <= 0)
                    continue;

                if (Rewards.TryGrantItem(em, world, player.CharacterEntity, req.PrefabGUID, saved))
                {
                    if (i < refundedPerReq.Length)
                        refundedPerReq[i] = saved;
                    string friendly = Texts.GetFriendlyItemName(Resolver.ResolvePrefabName(req.PrefabGUID, world));
                    string msg = string.Format(Texts.TurkishCulture, Texts.FloatMaterialRefund, saved, friendly);
                    Channel.Instance?.Publish(player.PlatformId, worldPos.x, worldPos.y, worldPos.z, hasPos, (0.96f, 0.92f, 0.56f), msg, true);
                }
                else
                {
                    Store.Instance.RefundUnclaimedSavings(player.PlatformId, BranchId.Construction, req.PrefabGUID._Value, saved);
                }
            }
        }

        if (freeBuildPct > 0.05 && reqs is { Count: > 0 } && totalCost > 0 && Store.Instance.RollTrigger(freeBuildPct))
        {
            string firstLabel = string.Empty;
            int firstAmt = 0;
            for (int i = 0; i < reqs.Count; i++)
            {
                var req = reqs[i];
                int already = i < refundedPerReq.Length ? refundedPerReq[i] : 0;
                int rem = req.Amount - already;
                if (req.PrefabGUID._Value == 0 || rem <= 0)
                    continue;

                if (Rewards.TryGrantItem(em, world, player.CharacterEntity, req.PrefabGUID, rem) && firstAmt == 0)
                {
                    firstAmt = rem;
                    firstLabel = Texts.GetFriendlyItemName(Resolver.ResolvePrefabName(req.PrefabGUID, world));
                }
            }

            if (firstAmt > 0)
            {
                string msg = string.Format(Texts.TurkishCulture, Texts.FloatFreeBuild, firstAmt, firstLabel);
                Channel.Instance?.Publish(player.PlatformId, worldPos.x, worldPos.y, worldPos.z, hasPos, (1.00f, 0.88f, 0.24f), msg, true);
            }
        }

        int catalystQty = Progression.ComputeGuaranteedCount(catalystVal);
        if (!isWallpaper && totalCost >= 4 && catalystQty > 0)
            ApplyConstructionCatalyst(em, world, in player, reqs, catalystQty, worldPos, hasPos);

        double rawXp = Store.Instance.RollConstructionXp(bpName, isWallpaper ? Math.Min(totalCost, 4) : totalCost, false, out string bonusTag);
        var outcome = Store.Instance.GrantBranchXp(player.PlatformId, player.CharacterName, BranchId.Construction, rawXp);
        float3 lvlPos = Runtime.TryReadPosition(em, player.CharacterEntity, out float3 pPos) ? pPos : worldPos;
        Rewards.NotifyXpAndLevelsAtPos(in player, worldPos, hasPos, lvlPos, true, outcome, false, bonusTag, true);
    }

    private static List<BlueprintRequirementBuffer>? ResolveBlueprintRequirements(
        EntityManager em,
        World world,
        PrefabGUID blueprintGuid,
        Entity spawnedEntity)
    {
        var gds = Runtime.GetGameDataSystem(world);
        if (gds != null && gds.BlueprintHashLookupMap.IsCreated)
        {
            if (gds.BlueprintHashLookupMap.TryGetValue(blueprintGuid, out var bpData) && Runtime.Exists(em, bpData.Entity))
            {
                var buf = Runtime.ReadBuffer<BlueprintRequirementBuffer>(em, bpData.Entity);
                if (buf is { Count: > 0 })
                    return buf;
            }

            if (Runtime.Exists(em, spawnedEntity) &&
                Runtime.TryRead<PrefabGUID>(em, spawnedEntity, out var spGuid) &&
                spGuid._Value != blueprintGuid._Value &&
                gds.BlueprintHashLookupMap.TryGetValue(spGuid, out var spBp) &&
                Runtime.Exists(em, spBp.Entity))
            {
                var buf = Runtime.ReadBuffer<BlueprintRequirementBuffer>(em, spBp.Entity);
                if (buf is { Count: > 0 })
                    return buf;
            }
        }

        var pcs = Runtime.GetPrefabSystem(world);
        if (pcs != null && pcs._PrefabGuidToEntityMap.IsCreated &&
            pcs._PrefabGuidToEntityMap.TryGetValue(blueprintGuid, out Entity prefabEnt) &&
            Runtime.Exists(em, prefabEnt))
        {
            var buf = Runtime.ReadBuffer<BlueprintRequirementBuffer>(em, prefabEnt);
            if (buf is { Count: > 0 })
                return buf;
        }

        return Runtime.Exists(em, spawnedEntity) ? Runtime.ReadBuffer<BlueprintRequirementBuffer>(em, spawnedEntity) : null;
    }

    private static void ApplyConstructionCatalyst(
        EntityManager em,
        World world,
        in ResolvedPlayer player,
        List<BlueprintRequirementBuffer>? requirements,
        int qty,
        float3 worldPos,
        bool hasPos)
    {
        if (!Reclamation.TrySelect(em, world, requirements, out var material))
            return;

        int amount = Math.Min(qty, material.Amount);
        if (amount <= 0)
            return;
        if (Rewards.TryGrantItem(em, world, player.CharacterEntity, material.Guid, amount))
        {
            string title = Texts.GetSubskillName(BranchId.Construction, SkillSlot.Fourth);
            string friendly = Texts.GetFriendlyItemName(material.Name);
            string msg = string.Format(Texts.TurkishCulture, Texts.FloatCraftMaterialReturn, title, amount, friendly);
            Channel.Instance?.Publish(player.PlatformId, worldPos.x, worldPos.y, worldPos.z, hasPos, (0.96f, 0.92f, 0.56f), msg, true);
        }
    }

    // STRUCTURE_SPATIAL_SNAPSHOT_HELPERS
    private static void EnsureQueries(EntityManager em, World world)
    {
        if (_queryReady && _queryWorld == world)
            return;

        _netIdSingletonQuery = Runtime.CreateQuery<NetworkIdSystem.Singleton>(em, true);
        _structureQuery = Runtime.CreateStructureQuery(em);
        _queryWorld = world;
        _queryReady = true;
    }

    private static HashSet<long> SnapshotNearbyKeysFast(EntityManager em, NativeArray<Entity> entities, NativeArray<Translation> positions, float3 center, float radius)
    {
        var keys = new HashSet<long>();
        if (!entities.IsCreated || !positions.IsCreated)
            return keys;
        int count = Math.Min(entities.Length, positions.Length);
        for (int i = 0; i < count; i++)
        {
            float3 pos = positions[i].Value;
            if (MathF.Abs(pos.x - center.x) <= radius && MathF.Abs(pos.z - center.z) <= radius)
                keys.Add(PackEntity(entities[i]));
        }
        return keys;
    }

    private static List<(Entity Ent, float3 Pos, int GuidVal)> GatherBoundedCandidates(EntityManager em, List<DeferredBuildCheck> checks, float radius)
    {
        var result = new List<(Entity, float3, int)>(64);
        if (_structureQuery.IsEmptyIgnoreFilter || checks.Count == 0)
            return result;
        var entities = _structureQuery.ToEntityArray(Allocator.Temp);
        var positions = _structureQuery.ToComponentDataArray<Translation>(Allocator.Temp);
        try
        {
            int count = Math.Min(entities.Length, positions.Length);
            for (int i = 0; i < count; i++)
            {
                float3 pos = positions[i].Value;
                bool nearby = false;
                for (int j = 0; j < checks.Count; j++)
                {
                    float3 center = checks[j].SpawnPos;
                    if (MathF.Abs(pos.x - center.x) <= radius && MathF.Abs(pos.z - center.z) <= radius)
                    {
                        nearby = true;
                        break;
                    }
                }
                if (!nearby)
                    continue;
                Entity e = entities[i];
                if (IsAliveNotDestroyed(em, e))
                    result.Add((e, pos, Runtime.TryRead<PrefabGUID>(em, e, out var guid) ? guid._Value : 0));
            }
        }
        finally
        {
            if (entities.IsCreated) entities.Dispose();
            if (positions.IsCreated) positions.Dispose();
        }
        return result;
    }

    private static bool TryFindNewlySpawnedStructure(
        DeferredBuildCheck chk,
        List<(Entity Ent, float3 Pos, int GuidVal)> candidates,
        out Entity matchedEntity,
        out float3 matchedPos)
    {
        matchedEntity = Entity.Null;
        matchedPos = chk.SpawnPos;
        float bestExactDistSq = 36f;
        float bestAnyDistSq = 18f;
        Entity exactEnt = Entity.Null;
        float3 exactPos = chk.SpawnPos;

        for (int i = 0; i < candidates.Count; i++)
        {
            var c = candidates[i];
            long key = PackEntity(c.Ent);
            if (chk.ExistingNearby.Contains(key) || ClaimedSpawnEntities.Contains(key))
                continue;

            float dSq = math.distancesq(chk.SpawnPos.xz, c.Pos.xz);
            if (c.GuidVal == chk.PrefabGuid._Value && dSq < bestExactDistSq)
            {
                bestExactDistSq = dSq;
                exactEnt = c.Ent;
                exactPos = c.Pos;
            }
            else if (dSq < bestAnyDistSq)
            {
                bestAnyDistSq = dSq;
                matchedEntity = c.Ent;
                matchedPos = c.Pos;
            }
        }

        if (exactEnt != Entity.Null)
        {
            matchedEntity = exactEnt;
            matchedPos = exactPos;
            return true;
        }

        return matchedEntity != Entity.Null;
    }

    // DISMANTLE_DEBT_AND_LOOKUP_HELPERS
    private static void RecordDismantleDebt(ulong platformId, double now)
    {
        if (DismantleDebts.TryGetValue(platformId, out var cur) && now < cur.ExpiresAt)
            DismantleDebts[platformId] = new DismantleDebtEntry { Count = Math.Min(24, cur.Count + 1), ExpiresAt = now + 90.0 };
        else
            DismantleDebts[platformId] = new DismantleDebtEntry { Count = 1, ExpiresAt = now + 90.0 };
    }

    private static bool TryConsumeDismantleDebt(ulong platformId, double now)
    {
        if (!DismantleDebts.TryGetValue(platformId, out var cur) || now >= cur.ExpiresAt || cur.Count <= 0)
        {
            DismantleDebts.Remove(platformId);
            return false;
        }

        if (cur.Count <= 1)
            DismantleDebts.Remove(platformId);
        else
            DismantleDebts[platformId] = new DismantleDebtEntry { Count = cur.Count - 1, ExpiresAt = cur.ExpiresAt };

        return true;
    }

    private static bool TryGetNetworkLookup(EntityManager em, out NetworkIdLookupMap lookup)
    {
        lookup = default;
        if (_netIdSingletonQuery.IsEmptyIgnoreFilter)
            return false;

        var arr = _netIdSingletonQuery.ToComponentDataArray<NetworkIdSystem.Singleton>(Allocator.Temp);
        try
        {
            if (arr.Length == 0)
                return false;

            lookup = arr[0]._NetworkIdLookupMap;
            return lookup._NetworkIdToEntityMap.IsCreated;
        }
        finally
        {
            if (arr.IsCreated)
                arr.Dispose();
        }
    }

    private static bool IsAliveNotDestroyed(EntityManager em, Entity entity)
    {
        if (!Runtime.Exists(em, entity) || Runtime.Has<Disabled>(em, entity))
            return false;

        return !Runtime.TryRead<DestroyState>(em, entity, out var ds) || ds.Value == DestroyStateEnum.NotDestroyed;
    }

    public static void Reset()
    {
        DeferredBuilds.Clear();
        ClaimedSpawnEntities.Clear();
        PendingWallpapers.Clear();
        PendingRepairs.Clear();
        PendingDismantles.Clear();
        DismantleDebts.Clear();
        WallpaperCooldowns.Clear();
        _queryWorld = null;
        _queryReady = false;
        _lastDeferredSweepClock = 0;
        _newBuilds = false;
    }
}

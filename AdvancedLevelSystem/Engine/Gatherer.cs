using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Language;
using AdvancedLevelSystem.Persistence;
using AdvancedLevelSystem.Preferences;
using ProjectM;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace AdvancedLevelSystem.Engine;

public readonly record struct PendingDamageHit(Entity EventEntity, DealDamageEvent EventData);

public static unsafe partial class Gatherer
{
    // STATE
    private static readonly Dictionary<long, double> ProcessedDamageEvents = new();
    private static readonly Dictionary<long, double> RecentEchoedTargets = new();
    private static readonly Dictionary<(ulong Pid, BranchId Branch), (double WindowEnd, int Count)> BurstBudgets = new();
    private static readonly List<float2> BatchSplashedOrigins = new(16);
    private static EntityQuery _resourceNodeQuery;
    private static World? _resourceQueryWorld;
    private static bool _resourceQueryReady;
    private static double _lastPruneTime;

    private static long PackEntity(Entity e) => ((long)e.Index << 32) | (uint)e.Version;

    public static bool MarkDamageEventSeen(Entity eventEntity, double now) =>
        ProcessedDamageEvents.TryAdd(PackEntity(eventEntity), now);

    // HIT_INTERCEPTION_AND_AREA_HARVEST
    public static void ProcessResourceDamageEvents(EntityManager em, World world, List<PendingDamageHit> hits)
    {
        double now = Runtime.GetServerTime(world);
        PruneStaleEntries(now);
        BatchSplashedOrigins.Clear();

        for (int i = 0; i < hits.Count; i++)
        {
            if (hits[i].EventData.Target != Entity.Null)
                RecentEchoedTargets[PackEntity(hits[i].EventData.Target)] = now + 0.14;
        }

        int hardLimit = Math.Clamp(Options.Instance.MultiHarvestMaxTargets.Value, 8, 32);
        NativeArray<Entity> cachedNodes = default;
        NativeArray<Translation> cachedTranslations = default;
        NativeArray<EntityCategory> cachedCategories = default;
        bool snapshotCreated = false;

        try
        {
            for (int i = 0; i < hits.Count; i++)
            {
                var hit = hits[i];
                var ev = hit.EventData;
                if (!Runtime.Exists(em, ev.Target) || Runtime.Has<Dead>(em, ev.Target))
                    continue;

                if (!Runtime.TryRead<EntityCategory>(em, ev.Target, out var cat))
                    continue;

                if (!Branches.TryMapMaterialEnum(cat.MaterialCategory, out var gatherBranch))
                    continue;

                if (cat.MaterialCategory == MaterialCategory.MassiveResource &&
                    Runtime.TryRead<PrefabGUID>(em, ev.Target, out var tGuid) &&
                    Resolver.ResolvePrefabName(tGuid, world).Contains("Tree", StringComparison.OrdinalIgnoreCase))
                {
                    gatherBranch = BranchId.Lumberjack;
                }

                if (!Resolver.TryResolvePlayerFromSource(em, world, ev.SpellSource, Entity.Null, out var player, out _, out _))
                    continue;

                var (_, _, areaRadiusMeters, oneShotScore, _) = Store.Instance.GetBranchSkills(player.PlatformId, player.CharacterName, gatherBranch);

                if (oneShotScore > 0.0 && Store.Instance.RollTrigger(oneShotScore))
                {
                    BoostDealDamageModifier(em, hit.EventEntity, 9999f);
                    Rewards.EmitProcFloating(em, in player, ev.Target, string.Format(
                        Texts.TurkishCulture,
                        Texts.FloatOneShot,
                        Texts.GetBranchName(gatherBranch)));
                }

                float clampedRadius = Math.Clamp((float)areaRadiusMeters, 0f, 8.0f);
                if (clampedRadius < 0.45f)
                    continue;

                var budgetKey = (player.PlatformId, gatherBranch);
                if (!BurstBudgets.TryGetValue(budgetKey, out var budget) || now >= budget.WindowEnd)
                    budget = (now + 0.08, 0);

                int remainingBudget = hardLimit - budget.Count;
                if (remainingBudget <= 0)
                    continue;

                if (!Runtime.TryReadPosition(em, ev.Target, out float3 originPos))
                    continue;

                if (IsNearExistingBatchOrigin(originPos.xz, 1.35f))
                    continue;

                BatchSplashedOrigins.Add(originPos.xz);

                if (!snapshotCreated)
                {
                    if (!_resourceQueryReady || _resourceQueryWorld != world)
                    {
                        _resourceNodeQuery = Runtime.CreateResourceQuery(em);
                        _resourceQueryWorld = world;
                        _resourceQueryReady = true;
                    }

                    if (!_resourceNodeQuery.IsEmptyIgnoreFilter)
                    {
                        cachedNodes = _resourceNodeQuery.ToEntityArray(Allocator.Temp);
                        cachedTranslations = _resourceNodeQuery.ToComponentDataArray<Translation>(Allocator.Temp);
                        cachedCategories = _resourceNodeQuery.ToComponentDataArray<EntityCategory>(Allocator.Temp);
                    }
                    snapshotCreated = true;
                }

                if (!cachedNodes.IsCreated || cachedNodes.Length == 0)
                    continue;

                int spawned = TriggerDeterministicAreaHarvest(
                    em,
                    world,
                    ev,
                    ev.Target,
                    originPos,
                    gatherBranch,
                    clampedRadius,
                    remainingBudget,
                    oneShotScore,
                    now,
                    cachedNodes,
                    cachedTranslations,
                    cachedCategories);

                if (spawned > 0)
                    BurstBudgets[budgetKey] = (budget.WindowEnd, budget.Count + spawned);
            }
        }
        finally
        {
            if (cachedNodes.IsCreated)
                cachedNodes.Dispose();
            if (cachedTranslations.IsCreated)
                cachedTranslations.Dispose();
            if (cachedCategories.IsCreated)
                cachedCategories.Dispose();
        }
    }

    private static bool IsNearExistingBatchOrigin(float2 xz, float minSep)
    {
        float minSq = minSep * minSep;
        for (int i = 0; i < BatchSplashedOrigins.Count; i++)
        {
            if (math.distancesq(BatchSplashedOrigins[i], xz) <= minSq)
                return true;
        }

        return false;
    }

    private static void BoostDealDamageModifier(EntityManager em, Entity eventEntity, float lethalMultiplier)
    {
        if (!Runtime.Exists(em, eventEntity))
            return;

        try
        {
            var ti = Runtime.GetTypeIndex<DealDamageEvent>();
            if (!em.HasComponentRaw(eventEntity, ti))
                return;

            byte* ptr = (byte*)em.GetComponentDataRawRW(eventEntity, ti);
            if (ptr != null)
                Unsafe.Write(ptr + 128, lethalMultiplier);
        }
        catch
        {
        }
    }

    private static int TriggerDeterministicAreaHarvest(
        EntityManager em,
        World world,
        DealDamageEvent sourceEvent,
        Entity originNode,
        float3 originPos,
        BranchId gatherBranch,
        float radius,
        int maxSpawnCount,
        double oneShotScore,
        double now,
        NativeArray<Entity> nodes,
        NativeArray<Translation> translations,
        NativeArray<EntityCategory> categories)
    {
        float radiusSq = radius * radius;
        int spawnedCount = 0;
        int len = Math.Min(nodes.Length, Math.Min(translations.Length, categories.Length));

        for (int i = 0; i < len && spawnedCount < maxSpawnCount; i++)
        {
            float3 pos = translations[i].Value;
            float dx = pos.x - originPos.x;
            if (dx > radius || dx < -radius)
                continue;

            float dz = pos.z - originPos.z;
            if (dz > radius || dz < -radius)
                continue;

            if (dx * dx + dz * dz > radiusSq)
                continue;

            var candidate = nodes[i];
            if (candidate == originNode)
                continue;

            var cat = categories[i];
            if (!Branches.TryMapMaterialEnum(cat.MaterialCategory, out var candBranch))
                continue;

            if (candBranch != gatherBranch && cat.MaterialCategory != MaterialCategory.MassiveResource)
                continue;

            long candKey = PackEntity(candidate);
            if (RecentEchoedTargets.TryGetValue(candKey, out double blockedUntil) && now < blockedUntil)
                continue;

            if (cat.MaterialCategory == MaterialCategory.MassiveResource &&
                Runtime.TryRead<PrefabGUID>(em, candidate, out var cGuid) &&
                Resolver.ResolvePrefabName(cGuid, world).Contains("Tree", StringComparison.OrdinalIgnoreCase))
            {
                candBranch = BranchId.Lumberjack;
            }

            if (candBranch != gatherBranch)
                continue;

            if (!Runtime.TryRead<Health>(em, candidate, out var hp) || hp.IsDead || hp.Value <= 0f)
                continue;

            RecentEchoedTargets[candKey] = now + 0.14;
            bool procOneShot = oneShotScore > 0.0 && Store.Instance.RollTrigger(oneShotScore);
            float appliedModifier = procOneShot ? 9999f : Math.Max(1f, sourceEvent.Modifier);

            try
            {
                Entity spawnedEv = DealDamageEvent.CreateDealDamageEvent(
                    em,
                    candidate,
                    sourceEvent.MainType,
                    sourceEvent.MainFactor,
                    sourceEvent.ResourceModifier,
                    sourceEvent.MaterialModifiers,
                    sourceEvent.SpellSource,
                    sourceEvent.RawDamage,
                    sourceEvent.RawDamagePercent,
                    appliedModifier,
                    sourceEvent.DealDamageFlags);

                if (spawnedEv != Entity.Null)
                {
                    ProcessedDamageEvents[PackEntity(spawnedEv)] = now;
                    spawnedCount++;
                }
            }
            catch
            {
            }
        }

        return spawnedCount;
    }
}

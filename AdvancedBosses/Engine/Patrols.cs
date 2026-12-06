using System;
using System.Collections.Generic;
using AdvancedBosses.Tuning;
using ProjectM;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedBosses.Engine;

public sealed class ActiveMiniBoss
{
    public Entity Entity { get; init; }
    public int PromotedLevel { get; init; }
    public float3 LastPosition { get; set; }
}

public static class Patrols
{
    // STATE
    private static readonly HashSet<long> EvaluatedSpawners = new();
    private static readonly Dictionary<long, ActiveMiniBoss> ActiveMiniBosses = new();
    private static readonly System.Random Rng = new();
    private static World? _queryWorld;
    private static EntityQuery _patrolSpawnerQuery;
    private static EntityQuery _movePatrolQuery;
    private static bool _queriesReady;

    // HEARTBEAT
    public static void Tick(EntityManager em, World world, List<float3> playerPositions)
    {
        if (!Knobs.Instance.EnablePatrolMiniBosses.Value || playerPositions.Count == 0)
            return;

        EnsureQueries(em, world);
        PruneDeadMiniBosses(em);

        int maxActive = Math.Max(1, Knobs.Instance.MaxActiveMiniBosses.Value);
        if (ActiveMiniBosses.Count >= maxActive)
            return;

        EvaluateCompositionPatrols(em, world, playerPositions, maxActive);
        EvaluateDirectPatrolUnits(em, world, playerPositions, maxActive);
    }

    public static bool TryConsumeDeadMiniBoss(Entity deadEntity, out int level)
    {
        level = 10;
        long packed = Bridge.PackEntity(deadEntity);
        if (!ActiveMiniBosses.TryGetValue(packed, out var info))
            return false;

        level = info.PromotedLevel;
        ActiveMiniBosses.Remove(packed);
        return true;
    }

    private static void EvaluateCompositionPatrols(EntityManager em, World world, List<float3> players, int maxActive)
    {
        if (_patrolSpawnerQuery.IsEmptyIgnoreFilter)
            return;

        const float maxPlayerRangeSq = 165f * 165f;
        var spawners = _patrolSpawnerQuery.ToEntityArray(Allocator.Temp);
        try
        {
            for (int i = 0; i < spawners.Length && ActiveMiniBosses.Count < maxActive; i++)
            {
                Entity spawner = spawners[i];
                long spawnerKey = Bridge.PackEntity(spawner);
                if (EvaluatedSpawners.Contains(spawnerKey))
                    continue;

                if (!Bridge.Has<PatrolState>(em, spawner) &&
                    !Bridge.Has<MovePatrolState>(em, spawner) &&
                    !Bridge.Has<GlobalPatrolState>(em, spawner))
                {
                    EvaluatedSpawners.Add(spawnerKey);
                    continue;
                }

                if (!Bridge.Has<UnitCompositionActiveUnit>(em, spawner))
                    continue;

                var units = em.GetBuffer<UnitCompositionActiveUnit>(spawner);
                if (units.Length == 0)
                    continue;

                Entity bestCandidate = Entity.Null;
                int bestLevel = 0;
                float3 bestPos = float3.zero;

                for (int u = 0; u < units.Length; u++)
                {
                    Entity cand = units[u].UnitEntity;
                    if (!IsEligibleMiniBossCandidate(em, world, cand, out int candLevel, out float3 candPos))
                        continue;

                    if (candLevel > bestLevel)
                    {
                        bestLevel = candLevel;
                        bestCandidate = cand;
                        bestPos = candPos;
                    }
                }

                if (bestCandidate == Entity.Null || !IsNearAnyPlayer(players, bestPos, maxPlayerRangeSq))
                    continue;

                EvaluatedSpawners.Add(spawnerKey);
                TryPromoteWithConstraints(em, bestCandidate, bestLevel, bestPos);
            }
        }
        finally
        {
            if (spawners.IsCreated)
                spawners.Dispose();
        }
    }

    private static void EvaluateDirectPatrolUnits(EntityManager em, World world, List<float3> players, int maxActive)
    {
        if (_movePatrolQuery.IsEmptyIgnoreFilter)
            return;

        const float maxPlayerRangeSq = 165f * 165f;
        var units = _movePatrolQuery.ToEntityArray(Allocator.Temp);
        try
        {
            for (int i = 0; i < units.Length && ActiveMiniBosses.Count < maxActive; i++)
            {
                Entity cand = units[i];
                long key = Bridge.PackEntity(cand);
                if (EvaluatedSpawners.Contains(key))
                    continue;

                if (!IsEligibleMiniBossCandidate(em, world, cand, out int level, out float3 pos))
                {
                    EvaluatedSpawners.Add(key);
                    continue;
                }

                if (!IsNearAnyPlayer(players, pos, maxPlayerRangeSq))
                    continue;

                EvaluatedSpawners.Add(key);
                TryPromoteWithConstraints(em, cand, level, pos);
            }
        }
        finally
        {
            if (units.IsCreated)
                units.Dispose();
        }
    }

    private static bool IsNearAnyPlayer(List<float3> players, float3 pos, float maxDistSq)
    {
        for (int i = 0; i < players.Count; i++)
            if (math.distancesq(players[i].xz, pos.xz) <= maxDistSq)
                return true;

        return false;
    }

    private static void TryPromoteWithConstraints(EntityManager em, Entity candidate, int baseLevel, float3 pos)
    {
        float minSpacing = Math.Max(40f, Knobs.Instance.MiniBossMinSpacing.Value);
        float minSpacingSq = minSpacing * minSpacing;

        foreach (var active in ActiveMiniBosses.Values)
            if (math.distancesq(active.LastPosition, pos) < minSpacingSq)
                return;

        double roll;
        lock (Rng) roll = Rng.NextDouble();

        if (roll >= Math.Clamp(Knobs.Instance.PatrolMiniBossChance.Value, 0f, 1f))
            return;

        PromoteToMiniBoss(em, candidate, baseLevel, pos);
    }

    private static void PromoteToMiniBoss(EntityManager em, Entity unit, int baseLevel, float3 pos)
    {
        var k = Knobs.Instance;
        int promotedLevel = baseLevel + Math.Clamp(k.MiniBossLevelBonus.Value, 1, 10);

        if (Bridge.TryRead<UnitLevel>(em, unit, out var ul))
        {
            ul.Level._Value = promotedLevel;
            Bridge.TryWrite(em, unit, in ul);
        }

        if (Bridge.TryRead<Health>(em, unit, out var hp))
        {
            float newMax = MathF.Round(hp.MaxHealth._Value * Math.Clamp(k.MiniBossHealthMult.Value, 1.1f, 4.0f), 1);
            hp.MaxHealth._Value = newMax;
            hp.MaxRecoveryHealth = newMax;
            hp.Value = newMax;
            Bridge.TryWrite(em, unit, in hp);
        }

        if (Bridge.TryRead<UnitStats>(em, unit, out var stats))
        {
            float pow = Math.Clamp(k.MiniBossPowerMult.Value, 1.05f, 3.0f);
            stats.PhysicalPower._Value = MathF.Round(stats.PhysicalPower._Value * pow, 2);
            stats.SpellPower._Value = MathF.Round(stats.SpellPower._Value * pow, 2);
            Bridge.TryWrite(em, unit, in stats);
        }

        if (Bridge.TryRead<AbilityBar_Shared>(em, unit, out var ab))
        {
            float spd = Math.Clamp(k.MiniBossSpeedMult.Value, 1.0f, 2.0f);
            ab.AbilityAttackSpeed._Value = MathF.Round(ab.AbilityAttackSpeed._Value * spd, 3);
            ab.PrimaryAttackSpeed._Value = MathF.Round(ab.PrimaryAttackSpeed._Value * spd, 3);
            Bridge.TryWrite(em, unit, in ab);
        }

        ActiveMiniBosses[Bridge.PackEntity(unit)] = new ActiveMiniBoss
        {
            Entity = unit,
            PromotedLevel = promotedLevel,
            LastPosition = pos
        };
    }

    private static bool IsEligibleMiniBossCandidate(EntityManager em, World world, Entity unit, out int level, out float3 pos)
    {
        level = 0;
        pos = float3.zero;

        if (!Bridge.Exists(em, unit) || Bridge.Has<VBloodUnit>(em, unit) || Bridge.IsPlayerOwnedOrCompanion(em, unit))
            return false;

        if (ActiveMiniBosses.ContainsKey(Bridge.PackEntity(unit)))
            return false;

        if (!Bridge.TryRead<Health>(em, unit, out var hp) || hp.IsDead || hp.MaxHealth._Value < 60f)
            return false;

        if (!Bridge.TryRead<UnitLevel>(em, unit, out var ul) || ul.Level._Value < 10)
            return false;

        if (!Bridge.TryReadPosition(em, unit, out pos))
            return false;

        PrefabGUID guid = Bridge.ReadPrefabGuid(em, unit);
        string name = Bridge.ResolvePrefabName(guid, world);
        if (string.IsNullOrEmpty(name))
            return false;

        string u = name.ToUpperInvariant();
        if (u.Contains("CARRIAGE") || u.Contains("CRITTER") || u.Contains("DEER") || u.Contains("MOOSE") ||
            u.Contains("HORSE") || u.Contains("COW") || u.Contains("SHEEP") || u.Contains("PIG") ||
            u.Contains("CHICKEN") || u.Contains("RAT") || u.Contains("VILLAGER") || u.Contains("WORKER"))
        {
            return false;
        }

        level = ul.Level._Value;
        return true;
    }

    private static void PruneDeadMiniBosses(EntityManager em)
    {
        if (ActiveMiniBosses.Count == 0)
            return;

        var stale = new List<long>();
        foreach (var kv in ActiveMiniBosses)
        {
            Entity e = kv.Value.Entity;
            if (!Bridge.Exists(em, e) || !Bridge.TryRead<Health>(em, e, out var hp) || hp.IsDead)
            {
                stale.Add(kv.Key);
                continue;
            }

            if (Bridge.TryReadPosition(em, e, out float3 curPos))
                kv.Value.LastPosition = curPos;
        }

        for (int i = 0; i < stale.Count; i++)
            ActiveMiniBosses.Remove(stale[i]);
    }

    private static void EnsureQueries(EntityManager em, World world)
    {
        if (_queriesReady && _queryWorld == world)
            return;

        if (_queriesReady && _queryWorld != null && _queryWorld != world)
        {
            try { _patrolSpawnerQuery.Dispose(); } catch { }
            try { _movePatrolQuery.Dispose(); } catch { }
            _queriesReady = false;
        }

        _patrolSpawnerQuery = Bridge.CreateQuery<UnitCompositionSpawner>(em);
        _movePatrolQuery = Bridge.CreateQuery<MovePatrolState, Health, UnitStats>(em);
        _queryWorld = world;
        _queriesReady = true;
    }

    public static void Reset()
    {
        EvaluatedSpawners.Clear();
        ActiveMiniBosses.Clear();
        if (_queriesReady)
        {
            try { _patrolSpawnerQuery.Dispose(); } catch { }
            try { _movePatrolQuery.Dispose(); } catch { }
            _queriesReady = false;
        }

        _queryWorld = null;
    }
}

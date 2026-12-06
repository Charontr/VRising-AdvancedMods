using System;
using System.Collections.Generic;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Language;
using ProjectM;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace AdvancedLevelSystem.Engine;

public static partial class Sorcerer
{
    // DEATH_EXPLOSION_AND_SERVER_TICK
    public static bool TryGetRecentSpellSchool(Entity diedEntity, double now, out BranchId school)
    {
        school = default;
        long key = PackEntity(diedEntity);
        if (!RecentSpellTags.Remove(key, out var entry) || now > entry.ExpireTime)
            return false;

        school = entry.School;
        return true;
    }

    public static void TryTriggerPlagueDeathExplosion(EntityManager em, World world, Entity diedEntity)
    {
        long key = PackEntity(diedEntity);
        if (!ActivePlagueMarks.Remove(key, out var mark))
            return;

        double now = Runtime.GetServerTime(world);
        if (now > mark.ExpireTime || !Runtime.Exists(em, mark.Player.CharacterEntity))
            return;

        int hitCount = DamageNearbyHostileUnits(em, world, mark.Player.CharacterEntity, diedEntity, 5.5f, 6, mark.ExplosionDamage, BranchId.UnholyMagic, now);
        if (hitCount > 0)
            Rewards.EmitProcFloating(em, in mark.Player, diedEntity, string.Format(Texts.TurkishCulture, Texts.FloatPlagueBurst, hitCount));
    }

    public static void TickActiveSpellEffects(EntityManager em, World world)
    {
        if (PendingDelayedHits.Count == 0 &&
            ActiveDots.Count == 0 &&
            ActivePlagueMarks.Count == 0 &&
            FrostMarks.Count == 0 &&
            SignatureProcCooldowns.Count == 0 &&
            RecentSpellTags.Count == 0)
        {
            return;
        }

        double now = Runtime.GetServerTime(world);
        if (now <= 0.0)
            return;

        for (int i = PendingDelayedHits.Count - 1; i >= 0; i--)
        {
            var hit = PendingDelayedHits[i];
            if (now < hit.ExecuteAtTime)
                continue;

            PendingDelayedHits.RemoveAt(i);
            if (IsAliveUnit(em, hit.Target) && Runtime.Exists(em, hit.Attacker))
                Combatant.SpawnSyntheticStatChange(em, hit.Target, hit.Attacker, -hit.Damage, (int)StatChangeFlag.ShowSct);
        }

        if (now - _lastPeriodicSweep < 0.12)
            return;

        _lastPeriodicSweep = now;

        if (ActiveDots.Count > 0)
        {
            var finished = new List<(long, BranchId)>();
            foreach (var kvp in ActiveDots)
            {
                var dot = kvp.Value;
                if (!IsAliveUnit(em, dot.Target) || !Runtime.Exists(em, dot.Attacker))
                {
                    finished.Add(kvp.Key);
                    continue;
                }

                if (now < dot.NextTickTime)
                    continue;

                Combatant.SpawnSyntheticStatChange(
                    em,
                    dot.Target,
                    dot.Attacker,
                    -dot.DamagePerTick,
                    (int)(StatChangeFlag.ShowSct | StatChangeFlag.IsDoT));

                dot.RemainingTicks--;
                dot.NextTickTime = now + 1.0;
                if (dot.RemainingTicks <= 0)
                    finished.Add(kvp.Key);
            }

            for (int i = 0; i < finished.Count; i++)
                ActiveDots.Remove(finished[i]);
        }

        PruneExpired(ActivePlagueMarks, value => now > value.ExpireTime);
        PruneExpired(FrostMarks, value => now > value.ExpireTime);
        PruneExpired(SignatureProcCooldowns, value => now - value > 30.0);
        PruneExpired(RecentSpellTags, value => now > value.ExpireTime);
    }

    private static void PruneExpired<TKey, TValue>(Dictionary<TKey, TValue> map, Func<TValue, bool> expired) where TKey : notnull
    {
        if (map.Count == 0) return;
        var stale = new List<TKey>();
        foreach (var entry in map)
            if (expired(entry.Value)) stale.Add(entry.Key);
        foreach (var key in stale) map.Remove(key);
    }

    // HELPERS
    private static void RegisterOrRefreshDot(Entity target, long targetKey, Entity attacker, BranchId school, float dps, int ticks, double now)
    {
        var key = (targetKey, school);
        if (ActiveDots.TryGetValue(key, out var existing))
        {
            existing.Target = target;
            existing.Attacker = attacker;
            existing.DamagePerTick = Math.Max(existing.DamagePerTick, dps);
            existing.RemainingTicks = Math.Max(existing.RemainingTicks, ticks);
            return;
        }

        ActiveDots[key] = new PeriodicDotState
        {
            Target = target,
            Attacker = attacker,
            DamagePerTick = dps,
            RemainingTicks = ticks,
            NextTickTime = now + 1.0
        };
    }

    private static bool CanProcSignature(long targetKey, BranchId school, double now, double cooldownSec) =>
        !SignatureProcCooldowns.TryGetValue((targetKey, school), out double last) || now - last >= cooldownSec;

    private static void MarkSignatureProc(long targetKey, BranchId school, double now) =>
        SignatureProcCooldowns[(targetKey, school)] = now;

    private static bool IsAliveUnit(EntityManager em, Entity entity) =>
        Runtime.Exists(em, entity)
        && !Runtime.Has<Dead>(em, entity)
        && Runtime.TryRead<Health>(em, entity, out var hp)
        && !hp.IsDead
        && hp.Value > 0.01f;

    private static int DamageNearbyHostileUnits(
        EntityManager em,
        World world,
        Entity playerChar,
        Entity originEntity,
        float radius,
        int maxCount,
        float damage,
        BranchId school,
        double now)
    {
        if (!Runtime.TryReadPosition(em, originEntity, out float3 originPos) ||
            !Runtime.TryRead<Team>(em, playerChar, out var playerTeam))
            return 0;

        if (!_unitQueryReady || _unitQueryWorld != world)
        {
            _unitQuery = Runtime.CreateUnitQuery(em);
            _unitQueryWorld = world;
            _unitQueryReady = true;
        }

        if (_unitQuery.IsEmptyIgnoreFilter)
            return 0;

        float radiusSq = radius * radius;
        var hits = new List<(Entity Unit, float DistSq)>(maxCount * 2);
        var units = _unitQuery.ToEntityArray(Allocator.Temp);
        var translations = _unitQuery.ToComponentDataArray<Translation>(Allocator.Temp);
        try
        {
            int len = Math.Min(units.Length, translations.Length);
            for (int i = 0; i < len; i++)
            {
                float3 uPos = translations[i].Value;
                float dx = uPos.x - originPos.x;
                if (dx > radius || dx < -radius)
                    continue;

                float dz = uPos.z - originPos.z;
                if (dz > radius || dz < -radius)
                    continue;

                float dSq = dx * dx + dz * dz;
                if (dSq > radiusSq)
                    continue;

                var u = units[i];
                if (u == originEntity || u == playerChar || Runtime.Has<PlayerCharacter>(em, u) || Runtime.Has<Dead>(em, u))
                    continue;

                if (!Runtime.TryRead<EntityCategory>(em, u, out var cat) || cat.MainCategory != MainEntityCategory.Unit)
                    continue;

                if (!Runtime.TryRead<Health>(em, u, out var hp) || hp.IsDead || hp.Value <= 0.01f)
                    continue;

                if (!Runtime.TryRead<Team>(em, u, out var uTeam) || !Team.IsHostile(playerTeam, uTeam) || Team.IsAllies(playerTeam, uTeam))
                    continue;

                hits.Add((u, dSq));
            }
        }
        finally
        {
            if (units.IsCreated)
                units.Dispose();
            if (translations.IsCreated)
                translations.Dispose();
        }

        if (hits.Count == 0)
            return 0;

        hits.Sort(static (a, b) => a.DistSq.CompareTo(b.DistSq));
        int count = Math.Min(maxCount, hits.Count);
        for (int i = 0; i < count; i++)
        {
            var unit = hits[i].Unit;
            RecentSpellTags[PackEntity(unit)] = (school, now + 6.0);
            Combatant.SpawnSyntheticStatChange(em, unit, playerChar, -damage, (int)StatChangeFlag.ShowSct);
        }

        return count;
    }

    public static void Reset()
    {
        ActiveDots.Clear();
        PendingDelayedHits.Clear();
        ActivePlagueMarks.Clear();
        FrostMarks.Clear();
        SignatureProcCooldowns.Clear();
        RecentSpellTags.Clear();
        _unitQueryReady = false;
        _unitQueryWorld = null;
        _lastPeriodicSweep = 0.0;
    }
}

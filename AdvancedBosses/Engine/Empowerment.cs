using System;
using System.Collections.Generic;
using AdvancedBosses.Tuning;
using ProjectM;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedBosses.Engine;

public static class Empowerment
{
    // STATE
    private static readonly HashSet<long> EmpoweredVBloods = new();
    private static World? _queryWorld;
    private static EntityQuery _vbloodQuery;
    private static bool _queryReady;

    // HEARTBEAT
    public static void Tick(EntityManager em, World world, List<float3> playerPositions)
    {
        EnsureQuery(em, world);
        if (_vbloodQuery.IsEmptyIgnoreFilter || playerPositions.Count == 0)
            return;

        var entities = _vbloodQuery.ToEntityArray(Allocator.Temp);
        try
        {
            for (int i = 0; i < entities.Length; i++)
            {
                Entity boss = entities[i];
                if (!Bridge.Exists(em, boss) || Bridge.IsPlayerOwnedOrCompanion(em, boss))
                    continue;

                if (!Bridge.TryRead<Health>(em, boss, out var hp) || hp.IsDead || hp.MaxHealth._Value <= 100f)
                    continue;

                int level = Bridge.TryRead<UnitLevel>(em, boss, out var ul) ? ul.Level._Value : 0;
                if (level < 10)
                    continue;

                long packed = Bridge.PackEntity(boss);
                if (Knobs.Instance.EnableVBloodScaling.Value && EmpoweredVBloods.Add(packed))
                    ApplyTieredEmpowerment(em, boss, level, hp);
            }
        }
        finally
        {
            if (entities.IsCreated)
                entities.Dispose();
        }
    }

    private static void ApplyTieredEmpowerment(EntityManager em, Entity boss, int level, Health hp)
    {
        var k = Knobs.Instance;
        float hpMult;
        float powerMult;
        float speedMult;
        int ccBonus = 0;
        float drBonus = 0f;

        if (level <= 37)
        {
            hpMult = k.Tier1HealthMult.Value;
            powerMult = k.Tier1PowerMult.Value;
            speedMult = k.Tier1SpeedMult.Value;
        }
        else if (level <= 57)
        {
            hpMult = k.Tier2HealthMult.Value;
            powerMult = k.Tier2PowerMult.Value;
            speedMult = k.Tier2SpeedMult.Value;
            ccBonus = k.Tier2CcBonus.Value;
        }
        else if (level <= 73)
        {
            hpMult = k.Tier3HealthMult.Value;
            powerMult = k.Tier3PowerMult.Value;
            speedMult = k.Tier3SpeedMult.Value;
            drBonus = k.Tier3DamageReductionBonus.Value;
        }
        else
        {
            hpMult = k.Tier4HealthMult.Value;
            powerMult = k.Tier4PowerMult.Value;
            speedMult = k.Tier4SpeedMult.Value;
            drBonus = k.Tier4DamageReductionBonus.Value;
        }

        float ratio = hp.MaxHealth._Value > 1f ? Math.Clamp(hp.Value / hp.MaxHealth._Value, 0.05f, 1.0f) : 1.0f;
        float newMaxHp = MathF.Round(hp.MaxHealth._Value * Math.Clamp(hpMult, 1.0f, 4.0f), 1);
        hp.MaxHealth._Value = newMaxHp;
        hp.MaxRecoveryHealth = newMaxHp;
        hp.Value = MathF.Round(newMaxHp * ratio, 1);
        Bridge.TryWrite(em, boss, in hp);

        if (Bridge.TryRead<UnitStats>(em, boss, out var stats))
        {
            float clampedPow = Math.Clamp(powerMult, 1.0f, 3.0f);
            stats.PhysicalPower._Value = MathF.Round(stats.PhysicalPower._Value * clampedPow, 2);
            stats.SpellPower._Value = MathF.Round(stats.SpellPower._Value * clampedPow, 2);
            if (ccBonus > 0)
                stats.CCReduction._Value += ccBonus;
            if (drBonus > 0f)
                stats.DamageReduction._Value = Math.Clamp(stats.DamageReduction._Value + drBonus, 0f, 0.65f);
            Bridge.TryWrite(em, boss, in stats);
        }

        if (Bridge.TryRead<AbilityBar_Shared>(em, boss, out var ab))
        {
            float clampedSpd = Math.Clamp(speedMult, 1.0f, 2.0f);
            ab.AbilityAttackSpeed._Value = MathF.Round(ab.AbilityAttackSpeed._Value * clampedSpd, 3);
            ab.PrimaryAttackSpeed._Value = MathF.Round(ab.PrimaryAttackSpeed._Value * clampedSpd, 3);
            Bridge.TryWrite(em, boss, in ab);
        }
    }

    private static void EnsureQuery(EntityManager em, World world)
    {
        if (_queryReady && _queryWorld == world)
            return;

        _vbloodQuery = Bridge.CreateQuery<VBloodUnit, Health, UnitStats>(em);
        _queryWorld = world;
        _queryReady = true;
    }

    public static void Reset()
    {
        EmpoweredVBloods.Clear();
        _queryWorld = null;
        _queryReady = false;
    }
}

using System;
using AdvancedFollowers.Roster;
using ProjectM;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace AdvancedFollowers.Companions;

public static partial class Arsenal
{
    // COMBAT_EFFECT_PROCS
    public static bool IsTargetRended(Entity target, double now)
    {
        if (target == Entity.Null || RendedTargets.IsEmpty)
            return false;

        if (RendedTargets.TryGetValue(Summoner.PackEntity(target), out double exp))
        {
            if (now <= exp)
                return true;
            RendedTargets.TryRemove(Summoner.PackEntity(target), out _);
        }

        return false;
    }

    public static float EvaluateOutgoingItemEffects(
        EntityManager em,
        World world,
        ActiveSpiritSession session,
        Entity ownerChar,
        Entity target,
        float currentDamage,
        bool isCrit,
        double now,
        out bool triggerCrushSlow,
        out float ownerBonusHeal)
    {
        triggerCrushSlow = false;
        ownerBonusHeal = 0f;

        var flags = session.GearSummary.EffectFlags;
        float p = Math.Clamp(session.GearSummary.EffectPotency, 0.25f, 1.00f);
        int hitNum = SpiritHitCounters.AddOrUpdate(session.PlatformId, 1, static (_, prev) => prev >= 10000 ? 1 : prev + 1);
        float mult = 1.0f;

        if (IsTargetRended(target, now))
            mult += 0.02f + 0.03f * p;

        if ((flags & SpiritGearEffects.RendBleed) != 0)
            RendedTargets[Summoner.PackEntity(target)] = now + 2.5 + 1.5 * p;

        if ((flags & SpiritGearEffects.ArmorPiercer) != 0)
        {
            bool elite = Bridge.Has<VBloodUnit>(em, target) || Bridge.Has<VBloodConsumeSource>(em, target) ||
                         (Bridge.TryRead<Health>(em, target, out var tHp) && tHp.MaxHealth._Value >= 450f);
            if (elite)
                mult += 0.03f + 0.04f * p;
        }

        if ((flags & SpiritGearEffects.LongshotPrecision) != 0 &&
            Bridge.TryReadPosition(em, session.SpiritEntity, out float3 sPos) &&
            Bridge.TryReadPosition(em, target, out float3 tPos) &&
            math.distance(sPos.xz, tPos.xz) >= 3.8f)
        {
            mult += 0.03f + 0.04f * p;
        }

        if ((flags & SpiritGearEffects.CrushingImpact) != 0 && (hitNum % 4 == 0))
        {
            mult += 0.03f + 0.05f * p;
            triggerCrushSlow = true;
        }

        if ((flags & (SpiritGearEffects.ShadowTempo | SpiritGearEffects.RogueInstinct)) != 0 && isCrit)
        {
            mult += 0.025f + 0.035f * p;
            Reflexes.GrantCombatAgilitySurge(session.SpiritEntity, 0.55 + 0.35 * p);
        }

        if ((flags & (SpiritGearEffects.ArcaneResonance | SpiritGearEffects.ScholarFocus)) != 0 && (hitNum % 4 == 0))
            mult += 0.035f + 0.05f * p;

        if ((flags & SpiritGearEffects.CrownCommand) != 0)
            mult += 0.015f + 0.025f * p;

        float finalDmg = currentDamage * mult;

        if ((flags & SpiritGearEffects.CleaveStrike) != 0 && (hitNum % 3 == 0))
            TriggerMeleeCleave(em, world, ownerChar, session.SpiritEntity, target, finalDmg * (0.08f + 0.08f * p));

        if ((flags & (SpiritGearEffects.SoulReap | SpiritGearEffects.BruteSiphon)) != 0)
            ownerBonusHeal = MathF.Min(4f + 6f * p, finalDmg * (0.006f + 0.008f * p));

        return finalDmg;
    }

    public static float EvaluateIncomingItemMitigation(
        EntityManager em,
        World world,
        ActiveSpiritSession session,
        Entity sourceEntity,
        float incomingDamage)
    {
        var flags = session.GearSummary.EffectFlags;
        float p = Math.Clamp(session.GearSummary.EffectPotency, 0.25f, 1.00f);
        float mitigated = incomingDamage;

        float defFrac = Math.Clamp(session.GearSummary.DefensePercent * 0.01f, 0f, 0.28f);
        if (defFrac > 0.005f)
            mitigated *= 1.0f - defFrac;

        if ((flags & SpiritGearEffects.BulwarkPlate) != 0 &&
            Bridge.TryRead<Health>(em, session.SpiritEntity, out var hp) &&
            hp.MaxHealth._Value > 20f &&
            incomingDamage >= hp.MaxHealth._Value * 0.24f)
        {
            mitigated *= 1.0f - (0.05f + 0.08f * p);
        }

        if ((flags & SpiritGearEffects.ShroudWard) != 0)
        {
            string sName = Bridge.ResolvePrefabName(Bridge.ReadPrefabGuid(em, sourceEntity), world).ToUpperInvariant();
            if (sName.Contains("PROJECTILE") || sName.Contains("AOE") || sName.Contains("NOVA") ||
                sName.Contains("FIRE") || sName.Contains("FROST") || sName.Contains("CHAOS") || sName.Contains("STORM"))
            {
                mitigated *= 1.0f - (0.05f + 0.07f * p);
            }
        }

        return MathF.Max(1f, mitigated);
    }

    private static void TriggerMeleeCleave(EntityManager em, World world, Entity ownerChar, Entity spiritEnt, Entity primaryTarget, float splashDmg)
    {
        if (splashDmg < 1f || !Bridge.TryReadPosition(em, primaryTarget, out float3 center) || !Bridge.TryRead<Team>(em, ownerChar, out var pTeam))
            return;

        var q = Guardian.GetUnitQuery(em, world);
        if (q.IsEmptyIgnoreFilter)
            return;

        var units = q.ToEntityArray(Allocator.Temp);
        var translations = q.ToComponentDataArray<Translation>(Allocator.Temp);
        try
        {
            int hitCount = 0;
            int len = Math.Min(units.Length, translations.Length);
            for (int i = 0; i < len && hitCount < 2; i++)
            {
                if (math.distancesq(center.xz, translations[i].Value.xz) > 3.4f * 3.4f)
                    continue;

                Entity u = units[i];
                if (u == primaryTarget || !Guardian.IsValidHostileTarget(em, u, ownerChar, spiritEnt, pTeam))
                    continue;

                if (Bridge.TryRead<Health>(em, u, out var hp) && hp.Value > splashDmg + 2f)
                {
                    hp.Value -= splashDmg;
                    Bridge.TryWrite(em, u, in hp);
                    hitCount++;
                }
            }
        }
        finally
        {
            if (units.IsCreated)
                units.Dispose();
            if (translations.IsCreated)
                translations.Dispose();
        }
    }

    public static void Reset()
    {
        RendedTargets.Clear();
        SpiritHitCounters.Clear();
    }
}

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using AdvancedFollowers.Roster;
using ProjectM;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedFollowers.Companions;

public static partial class Reflexes
{
    // MOB_LEARNING_MEMORY
    private sealed class EnemyPatternMemory
    {
        public int ObservedCasts;
        public int PunishedHits;
        public float AvgCastDistance = 3.5f;
        public int PreferredSide = 1;
        public double LastObservationTime;
        public readonly HashSet<int> SeenAbilityGuids = new();
    }

    private sealed class ReflexBrain
    {
        public double LastTickTime;
        public double NextScanTime;
        public double NextDodgeReadyTime;
        public double LastDodgeStartTime;

        public bool HasQueuedThreat;
        public bool QueuedIsGroundAoe;
        public int QueuedEnemyGuid;
        public int QueuedAbilityGuid;
        public float QueuedDistance;
        public double ReactionTriggerTime;
        public float3 ThreatDirection;
        public float3 ThreatOrigin;

        public double DashStartTime;
        public double DashEndTime;
        public float3 DashDirection;
        public float DashPeakSpeed;

        public double NextKiteProbeTime;
        public double NextKiteReadyTime;
        public double KiteStartTime;
        public double KiteEndTime;
        public float3 KiteDirection;
        public float KiteSpeed;
        public int KiteSide = 1;
    }

    private static readonly ConcurrentDictionary<(string SpiritId, int EnemyGuid), EnemyPatternMemory> PatternMemories = new();

    // LEARNING_RECORDS
    private static EnemyPatternMemory RecordObservedEnemyCast(
        string spiritId,
        int enemyGuid,
        int abilityGuid,
        float distance,
        double now)
    {
        if (PatternMemories.Count > 384)
            PatternMemories.Clear();

        var key = (spiritId ?? string.Empty, enemyGuid);
        var mem = PatternMemories.GetOrAdd(key, _ =>
        {
            int side;
            lock (Rng)
            {
                side = Rng.Next(0, 2) == 0 ? 1 : -1;
            }

            return new EnemyPatternMemory { PreferredSide = side, AvgCastDistance = distance };
        });

        lock (mem)
        {
            if (now - mem.LastObservationTime >= 0.45)
            {
                mem.ObservedCasts = Math.Min(40, mem.ObservedCasts + 1);
                mem.LastObservationTime = now;
            }

            mem.AvgCastDistance = mem.AvgCastDistance * 0.7f + distance * 0.3f;
            if (abilityGuid != 0 && mem.SeenAbilityGuids.Count < 16)
                mem.SeenAbilityGuids.Add(abilityGuid);
        }

        return mem;
    }

    public static void NotifySpiritHitByEnemy(EntityManager em, ActiveSpiritSession session, Entity attacker, double now)
    {
        if (!Bridge.Exists(em, attacker) || string.IsNullOrEmpty(session.SpiritId))
            return;

        int enemyGuid = Bridge.ReadPrefabGuid(em, attacker)._Value;
        if (enemyGuid == 0)
            return;

        var mem = PatternMemories.GetOrAdd((session.SpiritId, enemyGuid), _ => new EnemyPatternMemory());
        var brain = GetOrCreateBrain(session.SpiritEntity, now);

        lock (mem)
        {
            mem.PunishedHits = Math.Min(30, mem.PunishedHits + 1);
            if (now - brain.LastDodgeStartTime <= 1.25)
                mem.PreferredSide = -mem.PreferredSide;
        }
    }

    public static void GrantCombatAgilitySurge(Entity spiritEntity, double bonusSeconds)
    {
        if (spiritEntity == Entity.Null)
            return;

        if (Brains.TryGetValue(Summoner.PackEntity(spiritEntity), out var brain))
            brain.NextDodgeReadyTime = Math.Max(0.0, brain.NextDodgeReadyTime - bonusSeconds);
    }

    // MASTERY_AND_TIMING_CURVE
    private static double GetMobMastery(string spiritId, int enemyGuid, int abilityGuid, out int preferredSide)
    {
        preferredSide = 1;
        if (enemyGuid == 0 || !PatternMemories.TryGetValue((spiritId ?? string.Empty, enemyGuid), out var mem))
        {
            lock (Rng)
            {
                preferredSide = Rng.Next(0, 2) == 0 ? 1 : -1;
            }

            return 0.14;
        }

        lock (mem)
        {
            preferredSide = mem.PreferredSide;
            bool seenMove = abilityGuid != 0 && mem.SeenAbilityGuids.Contains(abilityGuid);
            double expScore = mem.ObservedCasts * 0.095 + mem.PunishedHits * 0.125 + (seenMove ? 0.10 : -0.04);
            double mastery = 0.12 + 0.66 * (1.0 - Math.Exp(-expScore / 0.62));
            return Math.Clamp(mastery, 0.10, 0.78);
        }
    }

    private static double ComputeHumanAnticipationDelay(double mastery)
    {
        double minDelay = 0.29 - mastery * 0.16;
        double jitterSpan = 0.14 - mastery * 0.05;
        lock (Rng)
        {
            return Math.Clamp(minDelay + Rng.NextDouble() * jitterSpan, 0.14, 0.44);
        }
    }

    // FOOTWORK_GEOMETRY
    private static float3 ComputeHumanFootworkVector(
        float3 threatDir,
        float threatDistance,
        bool isGroundAoe,
        int preferredSide,
        double mastery,
        bool hasAgileBoots,
        out float dashDuration,
        out float dashSpeed,
        out double cooldownSec)
    {
        double switchRoll;
        double mistakeRoll;
        double angleNoise;
        double cdNoise;

        lock (Rng)
        {
            switchRoll = Rng.NextDouble();
            mistakeRoll = Rng.NextDouble();
            angleNoise = (Rng.NextDouble() * 0.44) - 0.22;
            cdNoise = Rng.NextDouble() * 1.45;
        }

        int side = switchRoll < 0.30 ? -preferredSide : preferredSide;
        float3 baseDir;

        if (isGroundAoe)
        {
            baseDir = math.lengthsq(threatDir.xz) > 0.01f ? math.normalize(new float3(threatDir.x, 0f, threatDir.z)) : new float3(side, 0f, 0f);
        }
        else
        {
            float3 perp = new float3(-threatDir.z * side, 0f, threatDir.x * side);
            if (math.lengthsq(perp) < 0.01f)
                perp = new float3(side, 0f, 0f);
            else
                perp = math.normalize(perp);

            if (threatDistance < 3.65f)
            {
                float3 away = math.normalize(new float3(threatDir.x, 0f, threatDir.z));
                baseDir = math.normalize(perp * 0.76f + away * 0.34f);
            }
            else
            {
                baseDir = perp;
            }
        }

        float errScale = mistakeRoll < (0.26 - mastery * 0.12) ? 1.45f : 0.42f;
        float c = math.cos((float)angleNoise * errScale);
        float s = math.sin((float)angleNoise * errScale);
        float3 rotated = math.normalize(new float3(baseDir.x * c - baseDir.z * s, 0f, baseDir.x * s + baseDir.z * c));

        dashDuration = mistakeRoll < 0.18 ? 0.20f : 0.26f;
        float distMeters = mistakeRoll < 0.18 ? 1.85f : (2.85f + (float)mastery * 0.45f);
        if (hasAgileBoots)
            distMeters *= 1.12f;

        dashSpeed = distMeters / dashDuration;
        double baseCd = hasAgileBoots ? 2.45 : 3.05;
        cooldownSec = baseCd + cdNoise;
        return rotated;
    }

    // PERSONAL_SPACE_AND_THREAT_CHECK
    private static bool IsCasterThreateningSpirit(
        EntityManager em,
        Entity caster,
        ActiveSpiritSession session,
        float3 casterPos,
        float3 spiritPos,
        float dist)
    {
        if (dist <= 4.35f || session.CombatTarget == caster || session.FocusTarget == caster)
            return true;

        if (Bridge.TryRead<AggroConsumer>(em, caster, out var aggro) && aggro.AggroTarget._Entity == session.SpiritEntity)
            return true;

        if (Bridge.TryRead<EntityInput>(em, caster, out var input))
        {
            float2 aimVec = input.AimPosition.xz - casterPos.xz;
            float2 toSpirit = spiritPos.xz - casterPos.xz;
            if (math.lengthsq(aimVec) > 0.2f && math.lengthsq(toSpirit) > 0.2f)
            {
                if (math.dot(math.normalize(aimVec), math.normalize(toSpirit)) >= 0.45f)
                    return true;
            }
        }

        return false;
    }

    private static void MaintainPersonalSpaceOutOfCombat(
        EntityManager em,
        ActiveSpiritSession session,
        double now,
        float dt)
    {
        if (now - session.LastCombatTime < 2.2)
            return;

        if (!Bridge.TryRead<Follower>(em, session.SpiritEntity, out var follower) ||
            follower.ModeModifiable._Value == (int)FollowMode.Patrol)
        {
            return;
        }

        if (!Bridge.TryReadPosition(em, session.OwnerCharacter, out float3 oPos) ||
            !Bridge.TryReadPosition(em, session.SpiritEntity, out float3 sPos))
        {
            return;
        }

        float dist = math.distance(oPos.xz, sPos.xz);
        if (dist >= 2.35f)
            return;

        if (Bridge.TryRead<Velocity>(em, session.SpiritEntity, out var vel))
        {
            float2 toOwner = oPos.xz - sPos.xz;
            if (math.dot(vel.Value.xz, toOwner) > 0f)
            {
                vel.Value = new float3(0f, vel.Value.y, 0f);
                Bridge.TryWrite(em, session.SpiritEntity, in vel);
            }
        }

        float2 away = sPos.xz - oPos.xz;
        float2 dir = math.lengthsq(away) > 0.001f ? math.normalize(away) : new float2(0.78f, -0.62f);
        float step = MathF.Min(2.40f - dist, dt * 4.2f);
        Bridge.WritePosition(em, session.SpiritEntity, new float3(sPos.x + dir.x * step, sPos.y, sPos.z + dir.y * step));
    }
}

using System;
using System.Collections.Concurrent;
using AdvancedFollowers.Roster;
using AdvancedFollowers.Tuning;
using ProjectM;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedFollowers.Companions;

public static partial class Reflexes
{
    // STATE
    private static readonly ConcurrentDictionary<long, ReflexBrain> Brains = new();
    private static readonly System.Random Rng = new();
    private static EntityQuery _projectileQuery;
    private static EntityQuery _aoeQuery;
    private static World? _queryWorld;
    private static bool _queriesReady;

    // ENEMY_WINDUP_SIGNAL
    public static void NotifyEnemyCastNearSpirits(EntityManager em, World world, AbilityCastStartedEvent ev)
    {
        if (Knobs.Instance is { HumanLikeDodgeEnabled.Value: false })
            return;

        Entity caster = ev.Character;
        if (ActiveSpiritCountFast() == 0 || !Bridge.Exists(em, caster))
            return;

        if (Bridge.Has<PlayerCharacter>(em, caster) || Summoner.TryGetSessionBySpiritEntity(caster, out _))
            return;

        if (!Bridge.TryReadPosition(em, caster, out float3 casterPos))
            return;

        double now = Bridge.GetServerTime(world);
        int enemyGuid = Bridge.ReadPrefabGuid(em, caster)._Value;
        int abilityGuid = Bridge.Exists(em, ev.Ability) ? Bridge.ReadPrefabGuid(em, ev.Ability)._Value : 0;

        foreach (var session in Summoner.AllActiveSessions)
        {
            if (session.IsBatPhased || !Bridge.Exists(em, session.SpiritEntity))
                continue;

            if (Bridge.TryRead<Team>(em, session.SpiritEntity, out var sTeam) &&
                Bridge.TryRead<Team>(em, caster, out var cTeam) &&
                Team.IsAllies(sTeam, cTeam))
            {
                continue;
            }

            if (!Bridge.TryReadPosition(em, session.SpiritEntity, out float3 spiritPos))
                continue;

            float dist = math.distance(casterPos.xz, spiritPos.xz);
            if (dist > 11.5f || dist < 0.20f)
                continue;

            if (!IsCasterThreateningSpirit(em, caster, session, casterPos, spiritPos, dist))
                continue;

            if (enemyGuid != 0)
                RecordObservedEnemyCast(session.SpiritId, enemyGuid, abilityGuid, dist, now);

            var brain = GetOrCreateBrain(session.SpiritEntity, now);
            if (now < brain.NextDodgeReadyTime || brain.HasQueuedThreat || now < brain.DashEndTime)
                continue;

            double mastery = GetMobMastery(session.SpiritId, enemyGuid, abilityGuid, out _);
            float3 dir = math.normalize(new float3(spiritPos.x - casterPos.x, 0f, spiritPos.z - casterPos.z));
            QueueHumanReaction(brain, now, casterPos, dir, dist, enemyGuid, abilityGuid, false, mastery);
        }
    }

    // FRAME_TICK
    public static void TickAllReflexes(EntityManager em, World world)
    {
        if (ActiveSpiritCountFast() == 0)
            return;

        EnsureQueries(em, world);
        double now = Bridge.GetServerTime(world);
        bool dodgeEnabled = Knobs.Instance is not { HumanLikeDodgeEnabled.Value: false };
        bool kiteEnabled = Knobs.Instance is not { RangedKitingEnabled.Value: false };

        foreach (var session in Summoner.AllActiveSessions)
        {
            if (session.IsBatPhased || now - session.SpawnedAtServerTime < 1.5 || !Bridge.Exists(em, session.SpiritEntity))
                continue;

            var brain = GetOrCreateBrain(session.SpiritEntity, now);
            float dt = (float)Math.Clamp(now - brain.LastTickTime, 0.0, 0.08);
            brain.LastTickTime = now;

            if (dt > 0.0001f)
                MaintainPersonalSpaceOutOfCombat(em, session, now, dt);

            if (dt > 0.0001f && kiteEnabled && now >= brain.DashEndTime)
                TickRangedKitePositioning(em, world, session, brain, now, dt);

            if (!dodgeEnabled)
                continue;

            if (now < brain.DashEndTime && dt > 0.0001f)
            {
                ApplyActiveHumanSidestep(em, session, brain, now, dt);
                continue;
            }

            if (!brain.HasQueuedThreat && now >= brain.NextDodgeReadyTime && now >= brain.NextScanTime)
            {
                brain.NextScanTime = now + 0.12;
                ScanIncomingProjectilesAndAoEs(em, session, brain, now);
            }

            if (brain.HasQueuedThreat && now >= brain.ReactionTriggerTime)
            {
                brain.HasQueuedThreat = false;
                ExecuteLearnedHumanDodge(em, session, brain, now);
            }
        }
    }

    private static void ApplyActiveHumanSidestep(
        EntityManager em,
        ActiveSpiritSession session,
        ReflexBrain brain,
        double now,
        float dt)
    {
        double total = Math.Max(0.10, brain.DashEndTime - brain.DashStartTime);
        float progress = (float)Math.Clamp((now - brain.DashStartTime) / total, 0.0, 1.0);
        float ease = 1.30f - progress * 0.70f;
        float3 curVel = brain.DashDirection * (brain.DashPeakSpeed * ease);

        if (Bridge.TryRead<Velocity>(em, session.SpiritEntity, out var vel))
        {
            vel.Value = new float3(curVel.x, vel.Value.y, curVel.z);
            Bridge.TryWrite(em, session.SpiritEntity, in vel);
        }

        if (Bridge.TryReadPosition(em, session.SpiritEntity, out float3 sPos) &&
            Bridge.TryReadPosition(em, session.OwnerCharacter, out float3 oPos) &&
            math.distance(sPos.xz, oPos.xz) < 34f)
        {
            float3 nextPos = sPos + new float3(curVel.x, 0f, curVel.z) * (dt * 0.55f);
            Bridge.WritePosition(em, session.SpiritEntity, nextPos);
        }
    }

    // THREAT_SCANNING
    private static void ScanIncomingProjectilesAndAoEs(
        EntityManager em,
        ActiveSpiritSession session,
        ReflexBrain brain,
        double now)
    {
        if (!Bridge.TryReadPosition(em, session.SpiritEntity, out float3 spiritPos))
            return;

        Bridge.TryRead<Team>(em, session.SpiritEntity, out var spiritTeam);
        int focusEnemyGuid = session.CombatTarget != Entity.Null && Bridge.Exists(em, session.CombatTarget)
            ? Bridge.ReadPrefabGuid(em, session.CombatTarget)._Value
            : 0;
        double mastery = GetMobMastery(session.SpiritId, focusEnemyGuid, 0, out _);
        if (focusEnemyGuid == 0)
            mastery = 0.52;

        if (!_projectileQuery.IsEmptyIgnoreFilter)
        {
            var projEntities = _projectileQuery.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < projEntities.Length; i++)
                {
                    Entity pe = projEntities[i];
                    if (Bridge.TryRead<Team>(em, pe, out var pTeam) && Team.IsAllies(spiritTeam, pTeam))
                        continue;

                    if (!Bridge.TryRead<Projectile>(em, pe, out var proj) || !Bridge.TryReadPosition(em, pe, out float3 pPos))
                        continue;

                    float dist = math.distance(pPos.xz, spiritPos.xz);
                    if (dist < 1.6f || dist > 14.0f)
                        continue;

                    float2 travel = proj.EndPosition.xz - proj.StartPosition.xz;
                    if (math.lengthsq(travel) < 0.25f)
                        continue;

                    float2 dir2 = math.normalize(travel);
                    float2 toSpirit = spiritPos.xz - pPos.xz;
                    float forwardDot = math.dot(dir2, toSpirit);
                    if (forwardDot <= 0.45f)
                        continue;

                    float perpDist = math.length(toSpirit - dir2 * forwardDot);
                    if (perpDist <= 2.45f)
                    {
                        if (focusEnemyGuid != 0)
                            RecordObservedEnemyCast(session.SpiritId, focusEnemyGuid, 0, dist, now);
                        QueueHumanReaction(brain, now, pPos, new float3(dir2.x, 0f, dir2.y), dist, focusEnemyGuid, 0, false, mastery);
                        return;
                    }
                }
            }
            finally
            {
                if (projEntities.IsCreated)
                    projEntities.Dispose();
            }
        }

        if (!_aoeQuery.IsEmptyIgnoreFilter)
        {
            var aoeEntities = _aoeQuery.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < aoeEntities.Length; i++)
                {
                    Entity ae = aoeEntities[i];
                    if (Bridge.TryRead<Team>(em, ae, out var aTeam) && Team.IsAllies(spiritTeam, aTeam))
                        continue;

                    if (!Bridge.TryRead<TargetAoE>(em, ae, out var aoe))
                        continue;

                    float distToImpact = math.distance(aoe.EndPosition.xz, spiritPos.xz);
                    if (distToImpact <= 3.75f)
                    {
                        float2 escape2 = spiritPos.xz - aoe.EndPosition.xz;
                        float3 dir3 = math.lengthsq(escape2) > 0.05f
                            ? math.normalize(new float3(escape2.x, 0f, escape2.y))
                            : new float3(1f, 0f, 0f);
                        if (focusEnemyGuid != 0)
                            RecordObservedEnemyCast(session.SpiritId, focusEnemyGuid, 0, distToImpact, now);
                        QueueHumanReaction(brain, now, aoe.EndPosition, dir3, distToImpact, focusEnemyGuid, 0, true, Math.Max(0.45, mastery));
                        return;
                    }
                }
            }
            finally
            {
                if (aoeEntities.IsCreated)
                    aoeEntities.Dispose();
            }
        }
    }

    private static void QueueHumanReaction(
        ReflexBrain brain,
        double now,
        float3 origin,
        float3 threatDir,
        float dist,
        int enemyGuid,
        int abilityGuid,
        bool isGroundAoe,
        double mastery)
    {
        brain.HasQueuedThreat = true;
        brain.QueuedIsGroundAoe = isGroundAoe;
        brain.QueuedEnemyGuid = enemyGuid;
        brain.QueuedAbilityGuid = abilityGuid;
        brain.QueuedDistance = dist;
        brain.ReactionTriggerTime = now + ComputeHumanAnticipationDelay(mastery);
        brain.ThreatOrigin = origin;
        brain.ThreatDirection = threatDir;
    }

    // ADAPTIVE_HUMAN_EXECUTION
    private static void ExecuteLearnedHumanDodge(
        EntityManager em,
        ActiveSpiritSession session,
        ReflexBrain brain,
        double now)
    {
        var profile = Vault.Instance?.GetOrCreateProfile(session.PlatformId, session.CharacterName);
        if (profile != null && profile.Stance == CombatStance.Passive)
            return;

        double mastery = GetMobMastery(session.SpiritId, brain.QueuedEnemyGuid, brain.QueuedAbilityGuid, out int preferredSide);
        if (brain.QueuedIsGroundAoe && mastery < 0.42)
            mastery = 0.42;

        bool hasAgileBoots = (session.GearSummary.EffectFlags & SpiritGearEffects.AgileStep) != 0;
        if (hasAgileBoots)
            mastery += 0.08;

        if (Bridge.TryRead<AbilityBar_Shared>(em, session.SpiritEntity, out var castBar) && castBar.SyncedIsCasting)
            mastery -= 0.25;

        try
        {
            if (Bridge.Has<AggroBuffer>(em, session.SpiritEntity) && em.GetBuffer<AggroBuffer>(session.SpiritEntity).Length >= 3)
                mastery -= 0.12;
        }
        catch
        {
        }

        mastery = Math.Clamp(mastery, 0.10, 0.82);

        double roll;
        lock (Rng)
        {
            roll = Rng.NextDouble();
        }

        if (roll > mastery)
        {
            brain.NextDodgeReadyTime = now + 1.45;
            return;
        }

        brain.DashDirection = ComputeHumanFootworkVector(
            brain.ThreatDirection,
            brain.QueuedDistance,
            brain.QueuedIsGroundAoe,
            preferredSide,
            mastery,
            hasAgileBoots,
            out float duration,
            out float speed,
            out double cooldownSec);

        brain.DashPeakSpeed = speed;
        brain.DashStartTime = now;
        brain.LastDodgeStartTime = now;
        brain.DashEndTime = now + duration;
        brain.NextDodgeReadyTime = now + cooldownSec;
    }

    private static ReflexBrain GetOrCreateBrain(Entity spiritEntity, double now)
    {
        return Brains.GetOrAdd(Summoner.PackEntity(spiritEntity), _ => new ReflexBrain { LastTickTime = now });
    }

    private static int ActiveSpiritCountFast() => Summoner.AllActiveSessions.Count;

    private static void EnsureQueries(EntityManager em, World world)
    {
        if (_queriesReady && _queryWorld == world)
            return;

        _projectileQuery = Bridge.CreateQuery<Projectile>(em);
        _aoeQuery = Bridge.CreateQuery<TargetAoE>(em);
        _queryWorld = world;
        _queriesReady = true;
    }

    public static void RemoveSpiritBrain(Entity spiritEntity)
    {
        if (spiritEntity != Entity.Null)
            Brains.TryRemove(Summoner.PackEntity(spiritEntity), out _);
    }

    public static void Reset()
    {
        Brains.Clear();
        PatternMemories.Clear();
        RangedPrefabCache.Clear();
        _queryWorld = null;
        _queriesReady = false;
    }
}

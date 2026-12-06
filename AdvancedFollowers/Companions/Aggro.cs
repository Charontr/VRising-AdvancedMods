using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using AdvancedFollowers.Tuning;
using ProjectM;
using ProjectM.Behaviours;
using ProjectM.Shared;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedFollowers.Companions;

public static partial class Guardian
{
    // COMBAT_REACTION_AND_AGGRO_BUFFER
    public static void HandleOwnerEnteredCombatBuff(EntityManager em, World world, Entity ownerChar)
    {
        if (!Bridge.TryResolvePlayer(em, ownerChar, out var player))
            return;

        if (!Summoner.TryGetActiveSession(player.PlatformId, out var session) ||
            session.IsBatPhased ||
            !Bridge.Exists(em, session.SpiritEntity))
        {
            return;
        }

        var profile = Vault.Instance?.GetOrCreateProfile(player.PlatformId, player.CharacterName);
        if (profile == null || profile.Stance == CombatStance.Passive)
            return;

        double now = Bridge.GetServerTime(world);
        bool hasHostile = Summoner.PurgeAlliedInverseAggro(em, ownerChar, session.SpiritEntity, false, player.PlatformId, now);
        if (!hasHostile && !Auras.WasPlayerRecentlyInRealCombat(player.PlatformId, now, 5.5))
            return;

        session.LastCombatTime = now;
        session.LastEngageStartTime = now;

        EnterSpiritCombatMode(em, ownerChar, session.SpiritEntity, true);

        Bridge.TryRead<Team>(em, ownerChar, out var pTeam);
        SyncOwnerInverseAggro(em, ownerChar, session.SpiritEntity, pTeam);
    }

    public static void HandleOwnerExitedCombatBuff(EntityManager em, Entity ownerChar)
    {
        if (!Bridge.TryResolvePlayer(em, ownerChar, out var player))
            return;

        if (!Summoner.TryGetActiveSession(player.PlatformId, out var session) ||
            session.IsBatPhased ||
            !Bridge.Exists(em, session.SpiritEntity))
        {
            return;
        }

        if (Bridge.TryRead<CombatMusicListener_Shared>(em, ownerChar, out var music) && music.UnitPrefabGuid._Value != 0)
        {
            music.UnitPrefabGuid = PrefabGUID.Empty;
            Bridge.TryWrite(em, ownerChar, in music);
        }

        TryRelocateIfFar(em, ownerChar, session.SpiritEntity, 25f);
    }

    public static void NotifyCombatEngagement(EntityManager em, World world, ulong platformId, Entity enemyEntity, bool isSpiritInvolved)
    {
        if (!Summoner.TryGetActiveSession(platformId, out var session) || session.IsBatPhased || !Bridge.Exists(em, session.SpiritEntity))
            return;

        double now = Bridge.GetServerTime(world);
        if (isSpiritInvolved)
            session.LastCombatTime = now;

        var profile = Vault.Instance?.GetOrCreateProfile(platformId, session.CharacterName);
        if (profile == null || profile.Stance == CombatStance.Passive)
            return;

        if (!Bridge.Exists(em, enemyEntity) || enemyEntity == session.OwnerCharacter || enemyEntity == session.SpiritEntity)
            return;

        Bridge.TryRead<Team>(em, session.OwnerCharacter, out var pTeam);
        if (!IsValidHostileTarget(em, enemyEntity, session.OwnerCharacter, session.SpiritEntity, pTeam, false))
            return;

        session.LastCombatTime = now;
        if (session.CombatTarget != enemyEntity)
            session.LastEngageStartTime = now;

        session.CombatTarget = enemyEntity;

        bool hasFocus = session.FocusTarget != Entity.Null &&
                        IsValidHostileTarget(em, session.FocusTarget, session.OwnerCharacter, session.SpiritEntity, pTeam, false);

        if (hasFocus)
        {
            EngageSpiritOnTarget(em, session, session.OwnerCharacter, enemyEntity, false);
            EngageSpiritOnTarget(em, session, session.OwnerCharacter, session.FocusTarget, true);
        }
        else
        {
            EngageSpiritOnTarget(em, session, session.OwnerCharacter, enemyEntity, false);
        }
    }

    public static void EngageSpiritOnTarget(
        EntityManager em,
        ActiveSpiritSession session,
        Entity ownerChar,
        Entity targetEnemy,
        bool isFocusPriority)
    {
        Entity spiritEntity = session.SpiritEntity;
        if (!Bridge.Exists(em, spiritEntity) || !Bridge.Exists(em, targetEnemy))
            return;

        EnterSpiritCombatMode(em, ownerChar, spiritEntity, false);
        InjectTargetIntoAggroBuffer(em, ownerChar, spiritEntity, targetEnemy, isFocusPriority);
    }

    public static void EnterSpiritCombatMode(EntityManager em, Entity ownerChar, Entity spiritEntity, bool relocateIfFar)
    {
        if (!Bridge.Exists(em, spiritEntity) || !Bridge.Exists(em, ownerChar))
            return;

        if (Bridge.TryRead<Follower>(em, spiritEntity, out var follower))
        {
            if (follower.Followed._Value != ownerChar || follower.ModeModifiable._Value != (int)FollowMode.Patrol || follower.Stationary._Value)
            {
                follower.Followed._Value = ownerChar;
                follower.Offset = float2.zero;
                follower.ModeModifiable._Value = (int)FollowMode.Patrol;
                follower.Stationary._Value = false;
                Bridge.TryWrite(em, spiritEntity, in follower);
            }
        }

        if (Bridge.TryRead<AggroConsumer>(em, spiritEntity, out var consumer))
        {
            bool dirty = false;
            if (consumer.AggroAppliesCombatBuff) { consumer.AggroAppliesCombatBuff = false; dirty = true; }
            if (!consumer.Active._Value) { consumer.Active._Value = true; dirty = true; }
            if (consumer.DamageWeight <= 0.01f) { consumer.DamageWeight = 1f; dirty = true; }
            if (Bridge.TryReadPosition(em, ownerChar, out float3 ownerPos) && math.distancesq(consumer.PreCombatPosition, ownerPos) > 9f)
            {
                consumer.PreCombatPosition = ownerPos;
                dirty = true;
            }

            if (dirty) Bridge.TryWrite(em, spiritEntity, in consumer);
        }

        if (relocateIfFar)
            TryRelocateIfFar(em, ownerChar, spiritEntity, 25f);
    }

    public static void UpdateSpiritPreCombatPosition(EntityManager em, Entity ownerChar, Entity spiritEntity)
    {
        if (!Bridge.Exists(em, ownerChar) || !Bridge.Exists(em, spiritEntity))
            return;

        if (Bridge.TryReadPosition(em, ownerChar, out float3 ownerPos) &&
            Bridge.TryRead<AggroConsumer>(em, spiritEntity, out var consumer) &&
            math.distancesq(consumer.PreCombatPosition, ownerPos) > 4f)
        {
            consumer.PreCombatPosition = ownerPos;
            Bridge.TryWrite(em, spiritEntity, in consumer);
        }
    }

    public static void RestoreFollowState(EntityManager em, ActiveSpiritSession session, Entity ownerChar, CombatStance stance, float dt = 0.16f)
    {
        Entity spiritEntity = session.SpiritEntity;
        if (!Bridge.Exists(em, spiritEntity) || !Bridge.Exists(em, ownerChar))
            return;

        float3 spiritPos = float3.zero;
        bool hasPos = Bridge.TryReadPosition(em, ownerChar, out float3 ownerPos) &&
                      Bridge.TryReadPosition(em, spiritEntity, out spiritPos);
        float dist = hasPos ? math.distance(ownerPos.xz, spiritPos.xz) : 5f;

        if (Bridge.TryRead<Follower>(em, spiritEntity, out var follower))
        {
            bool wantStationary = follower.Stationary._Value ? dist < 4.40f : dist <= 3.35f;
            float2 radial = hasPos ? (spiritPos.xz - ownerPos.xz) : new float2(0.78f, -0.62f);
            float2 desiredOffset = math.lengthsq(radial) > 0.05f ? math.normalize(radial) * 3.15f : new float2(2.55f, -1.95f);
            bool dirty = false;

            if (follower.Followed._Value != ownerChar) { follower.Followed._Value = ownerChar; dirty = true; }
            if (follower.ModeModifiable._Value != (int)FollowMode.Unit) { follower.ModeModifiable._Value = (int)FollowMode.Unit; dirty = true; }
            if (math.distancesq(follower.Offset, desiredOffset) > 0.35f || follower.LastOffsetUpdateTime < 100000000.0)
            {
                follower.Offset = desiredOffset;
                follower.LastOffsetUpdateTime = 999999999.0;
                dirty = true;
            }

            if (follower.Stationary._Value != wantStationary) { follower.Stationary._Value = wantStationary; dirty = true; }
            if (dirty) Bridge.TryWrite(em, spiritEntity, in follower);

            if (wantStationary && hasPos && Bridge.TryRead<Velocity>(em, spiritEntity, out var vel))
            {
                float2 toOwner = ownerPos.xz - spiritPos.xz;
                if (math.dot(vel.Value.xz, toOwner) > 0.01f)
                {
                    vel.Value = new float3(0f, vel.Value.y, 0f);
                    Bridge.TryWrite(em, spiritEntity, in vel);
                }
            }
        }

        if (Bridge.TryRead<BehaviourTreeState>(em, spiritEntity, out var bt) && bt.Value == GenericEnemyState.Return)
        {
            bt.Value = GenericEnemyState.Follow;
            Bridge.TryWrite(em, spiritEntity, in bt);
        }
    }

    private static Entity SyncOwnerInverseAggro(EntityManager em, Entity ownerChar, Entity spiritEntity, Team playerTeam)
    {
        Entity firstAdded = Entity.Null;
        try
        {
            if (!Bridge.Has<InverseAggroBufferElement>(em, ownerChar))
                return Entity.Null;

            var inv = em.GetBuffer<InverseAggroBufferElement>(ownerChar);
            if (inv.Length == 0)
                return Entity.Null;

            TargetScratch.Clear();
            for (int i = 0; i < inv.Length; i++)
            {
                Entity enemy = inv[i].Entity;
                if (IsValidHostileTarget(em, enemy, ownerChar, spiritEntity, playerTeam, false))
                    TargetScratch.Add(enemy);
            }

            for (int i = 0; i < TargetScratch.Count; i++)
            {
                if (firstAdded == Entity.Null)
                    firstAdded = TargetScratch[i];
                InjectTargetIntoAggroBuffer(em, ownerChar, spiritEntity, TargetScratch[i], false);
            }
        }
        catch
        {
        }

        return firstAdded;
    }

    private static bool InjectTargetIntoAggroBuffer(
        EntityManager em,
        Entity ownerChar,
        Entity spiritEntity,
        Entity target,
        bool focusPriority)
    {
        try
        {
            if (!Bridge.Has<AggroBuffer>(em, spiritEntity))
                return false;

            var buffer = em.GetBuffer<AggroBuffer>(spiritEntity);
            int existingIdx = -1;
            for (int i = 0; i < buffer.Length; i++)
            {
                if (buffer[i].Entity == target)
                {
                    existingIdx = i;
                    break;
                }
            }

            if (existingIdx >= 0 && !focusPriority && (buffer[existingIdx].DamageValue >= 1f || buffer[existingIdx].ExternalValue >= 1f))
                return false;

            float dist = 4f;
            if (Bridge.TryReadPosition(em, ownerChar, out float3 oPos) && Bridge.TryReadPosition(em, target, out float3 tPos))
                dist = math.distance(oPos.xz, tPos.xz);

            float distFactor = math.saturate(1f - dist / MaxAggroRange);
            bool isBoss = Bridge.Has<VBloodUnit>(em, target) || Bridge.Has<VBloodConsumeSource>(em, target);
            float score = focusPriority ? FocusAggroValue : (isBoss ? BossAggroBase : StandardAggroBase) + DistanceAggroBonus * distFactor;
            float weight = focusPriority ? 25f : 1f;

            if (focusPriority)
            {
                for (int i = 0; i < buffer.Length; i++)
                {
                    if (i == existingIdx)
                        continue;

                    var other = buffer[i];
                    if (other.Weight > 0.1f)
                    {
                        other.Weight = 0.1f;
                        buffer[i] = other;
                    }
                }
            }

            if (existingIdx >= 0)
            {
                var cur = buffer[existingIdx];
                cur.DamageValue = MathF.Max(cur.DamageValue, score);
                cur.ExternalValue = MathF.Max(cur.ExternalValue, score);
                cur.Weight = MathF.Max(cur.Weight, weight);
                buffer[existingIdx] = cur;
            }
            else
            {
                buffer.Add(new AggroBuffer
                {
                    DamageValue = score,
                    ExternalValue = score,
                    Entity = target,
                    Weight = weight
                });
            }

            if (Bridge.Has<ExternalAggroBufferElement>(em, spiritEntity))
            {
                var extBuf = em.GetBuffer<ExternalAggroBufferElement>(spiritEntity);
                bool hasExt = false;
                for (int i = 0; i < extBuf.Length; i++)
                {
                    if (extBuf[i].Source == target)
                    {
                        hasExt = true;
                        if (focusPriority && extBuf[i].Value < score)
                        {
                            var e = extBuf[i];
                            e.Value = score;
                            extBuf[i] = e;
                        }

                        break;
                    }
                }

                if (!hasExt)
                {
                    extBuf.Add(new ExternalAggroBufferElement
                    {
                        Source = target,
                        Applier = target,
                        Value = score
                    });
                }
            }

            return true;
        }
        catch
        {
            return false;
        }
    }
}

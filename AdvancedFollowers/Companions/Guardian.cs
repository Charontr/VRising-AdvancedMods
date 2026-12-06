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
using Unity.Transforms;

namespace AdvancedFollowers.Companions;

public static partial class Guardian
{
    // CONSTANTS
    private const float MaxAggroRange = 30f;
    private const float DistanceAggroBonus = 150f;
    private const float StandardAggroBase = 450f;
    private const float BossAggroBase = 850f;
    private const float FocusAggroValue = 25000f;
    private const float OutOfCombatRelocateDistance = 28f;
    private const float CombatHardLeashDistance = 42f;

    // STATE
    private static readonly List<ActiveSpiritSession> SessionBuffer = new(8);
    private static readonly List<Entity> TargetScratch = new(16);
    private static readonly ConcurrentDictionary<ulong, int> LastBagChecksums = new();
    private static double _lastTickTime;
    private static double _lastHudSyncTime;
    private static double _lastBagPollTime;
    private static float _lastSyncedHp = -1f;
    private static float _lastSyncedMaxHp = -1f;
    private static string _lastSyncedFocus = string.Empty;
    private static EntityQuery _unitQuery;
    private static EntityQuery _playerQuery;
    private static World? _queryWorld;
    private static bool _queryReady;

    // STANCE_CONTROL
    public static void CycleStance(EntityManager em, World world, in PlayerActor player)
    {
        var vault = Vault.Instance;
        if (vault == null)
            return;

        em.CompleteAllTrackedJobs();

        var profile = vault.GetOrCreateProfile(player.PlatformId, player.CharacterName);
        profile.Stance = profile.Stance switch
        {
            CombatStance.Aggressive => CombatStance.Defensive,
            CombatStance.Defensive => CombatStance.Passive,
            _ => CombatStance.Aggressive
        };

        float curHp = 0f, maxHp = 0f;
        bool batPhased = false;
        string focusName = string.Empty;

        if (Summoner.TryGetActiveSession(player.PlatformId, out var session))
        {
            batPhased = session.IsBatPhased;
            session.AppliedStance = profile.Stance;

            if (profile.Stance == CombatStance.Passive)
            {
                session.FocusTarget = Entity.Null;
                session.CombatTarget = Entity.Null;
                session.FocusTargetName = string.Empty;
            }

            if (Bridge.Exists(em, session.SpiritEntity))
            {
                ApplyStanceToSpirit(em, session.SpiritEntity, player.CharacterEntity, profile.Stance);
                if (profile.Stance == CombatStance.Passive)
                {
                    ClearSpiritAggroBuffer(em, session.SpiritEntity);
                    RestoreFollowState(em, session, player.CharacterEntity, profile.Stance);
                }

                if (Bridge.TryRead<Health>(em, session.SpiritEntity, out var hp))
                {
                    curHp = hp.Value;
                    maxHp = hp.MaxHealth._Value;
                }
            }

            focusName = session.FocusTargetName;
        }

        vault.MarkDirty();
        vault.WriteHudSnapshot(profile, curHp, maxHp, batPhased, focusName, player.CharacterEntity);

        Bridge.SendChat(
            em,
            player.UserComponent,
            string.Format(
                Phrases.Turkish,
                Phrases.MsgStanceChanged,
                SpiritRecord.GetStanceLabel(profile.Stance),
                SpiritRecord.GetStanceDescription(profile.Stance)));
    }

    public static void ApplyStanceToSpirit(EntityManager em, Entity spiritEntity, Entity ownerChar, CombatStance stance)
    {
        if (!Bridge.Exists(em, spiritEntity))
            return;

        bool allowCombat = stance != CombatStance.Passive;

        if (Bridge.TryRead<Follower>(em, spiritEntity, out var follower))
        {
            if (follower.Followed._Value != ownerChar ||
                follower.ModeModifiable._Value != (int)FollowMode.Unit)
            {
                follower.Followed._Value = ownerChar;
                follower.Offset = new float2(2.55f, -1.95f);
                follower.LastOffsetUpdateTime = 999999999.0;
                follower.ModeModifiable._Value = (int)FollowMode.Unit;
                follower.Stationary._Value = false;
                Bridge.TryWrite(em, spiritEntity, in follower);
            }
        }

        if (Bridge.TryRead<AlertModifiers>(em, spiritEntity, out var alertMods))
        {
            alertMods.CircleRadiusFactor._Value = 0f;
            alertMods.ConeRadiusFactor._Value = 0f;
            Bridge.TryWrite(em, spiritEntity, in alertMods);
        }

        if (Bridge.TryRead<AggroModifiers>(em, spiritEntity, out var aggroMods))
        {
            aggroMods.CircleRadiusFactor._Value = 0f;
            aggroMods.ConeRadiusFactor._Value = 0f;
            Bridge.TryWrite(em, spiritEntity, in aggroMods);
        }

        if (Bridge.TryRead<GainAlertByVicinity>(em, spiritEntity, out var gainAlert))
        {
            gainAlert.Value.AggroValue = 0f;
            Bridge.TryWrite(em, spiritEntity, in gainAlert);
        }

        if (Bridge.TryRead<GainAggroByVicinity>(em, spiritEntity, out var gainVicinity))
        {
            gainVicinity.Value.AggroValue = 0f;
            Bridge.TryWrite(em, spiritEntity, in gainVicinity);
        }

        if (Bridge.TryRead<AggroConsumer>(em, spiritEntity, out var aggro))
        {
            if (Bridge.TryReadPosition(em, ownerChar, out float3 ownerPos))
                aggro.PreCombatPosition = ownerPos;
            else if (Bridge.TryReadPosition(em, spiritEntity, out float3 spiritPos))
                aggro.PreCombatPosition = spiritPos;

            if (allowCombat)
            {
                if (aggro.ProximityRadius < 20f)
                    aggro.ProximityRadius = 20f;
                if (aggro.ProximityWeight <= 0.01f)
                    aggro.ProximityWeight = 1f;
                if (aggro.DamageWeight <= 0.01f)
                    aggro.DamageWeight = 1f;
            }

            aggro.AggroAppliesCombatBuff = false;
            aggro.Active._Value = allowCombat;
            Bridge.TryWrite(em, spiritEntity, in aggro);
        }

        if (Bridge.TryRead<Aggroable>(em, spiritEntity, out var aggroable))
        {
            aggroable.Value._Value = allowCombat;
            aggroable.DistanceFactor._Value = allowCombat ? 1f : 0f;
            aggroable.AggroFactor._Value = allowCombat ? 1f : 0f;
            Bridge.TryWrite(em, spiritEntity, in aggroable);
        }
    }

    public static void SeedInitialCombatIfOwnerEngaged(
        EntityManager em,
        World world,
        Entity ownerChar,
        ActiveSpiritSession session,
        CombatStance stance,
        double now)
    {
        if (stance == CombatStance.Passive || !Bridge.Exists(em, ownerChar) || !Bridge.Exists(em, session.SpiritEntity))
            return;

        Bridge.TryRead<Team>(em, ownerChar, out var pTeam);
        Entity primary = SyncOwnerInverseAggro(em, ownerChar, session.SpiritEntity, pTeam);

        int scannedCount = 0;
        if (stance == CombatStance.Aggressive &&
            !IsPlayerDominating(em, world, ownerChar) &&
            Bridge.TryReadPosition(em, ownerChar, out float3 pPos) &&
            Bridge.TryReadPosition(em, session.SpiritEntity, out float3 sPos))
        {
            session.LastHostileScanTime = now;
            scannedCount = ScanAndInjectNearbyHostiles(em, world, ownerChar, session.SpiritEntity, pTeam, pPos, sPos, 16.5f);
        }

        Bridge.TryReadPosition(em, ownerChar, out float3 checkPos);
        if (primary != Entity.Null || scannedCount > 0 || CountLiveAggroTargets(em, ownerChar, session.SpiritEntity, pTeam, checkPos) > 0)
        {
            session.LastCombatTime = now;
            session.LastEngageStartTime = now;
            EnterSpiritCombatMode(em, ownerChar, session.SpiritEntity, false);
        }
    }

    // FOCUS_TARGET_COMMAND
    public static void CommandFocusTargetUnderCursor(EntityManager em, World world, in PlayerActor player)
    {
        var vault = Vault.Instance;
        if (vault == null)
            return;

        em.CompleteAllTrackedJobs();

        var profile = vault.GetOrCreateProfile(player.PlatformId, player.CharacterName);
        if (!Summoner.TryGetActiveSession(player.PlatformId, out var session) ||
            session.IsBatPhased ||
            !Bridge.Exists(em, session.SpiritEntity))
        {
            Bridge.SendChat(em, player.UserComponent, Phrases.MsgNoActiveSpirit);
            return;
        }

        if (profile.Stance == CombatStance.Passive)
        {
            Bridge.SendChat(em, player.UserComponent, Phrases.MsgFocusPassiveWarn);
            return;
        }

        Entity chosen = ResolveCursorEnemy(em, world, player.CharacterEntity, session.SpiritEntity);
        if (chosen == Entity.Null)
        {
            Bridge.SendChat(em, player.UserComponent, Phrases.MsgFocusNotFound);
            return;
        }

        var tGuid = Bridge.ReadPrefabGuid(em, chosen);
        string tPrefab = Bridge.ResolvePrefabName(tGuid, world);
        bool isVb = Bridge.Has<VBloodUnit>(em, chosen) || Bridge.Has<VBloodConsumeSource>(em, chosen);
        string targetDisplay = Nomenclature.ResolveUnitDisplayName(em, chosen, tPrefab, isVb);

        double now = Bridge.GetServerTime(world);
        session.FocusTarget = chosen;
        session.CombatTarget = chosen;
        session.FocusTargetName = targetDisplay;
        session.LastCombatTime = now;
        session.LastEngageStartTime = now;

        EngageSpiritOnTarget(em, session, player.CharacterEntity, chosen, true);

        string spiritName = session.SlotIndex >= 0 && session.SlotIndex < profile.Pool.Count
            ? profile.Pool[session.SlotIndex].DisplayName
            : Phrases.HudBarTitle;

        if (Bridge.TryRead<Health>(em, session.SpiritEntity, out var hp))
            vault.WriteHudSnapshot(profile, hp.Value, hp.MaxHealth._Value, false, targetDisplay, player.CharacterEntity);

        Bridge.SendChat(em, player.UserComponent, string.Format(Phrases.Turkish, Phrases.MsgFocusLocked, spiritName, targetDisplay));
    }

    private static Entity ResolveCursorEnemy(EntityManager em, World world, Entity playerChar, Entity spiritEntity)
    {
        if (!Bridge.TryRead<EntityInput>(em, playerChar, out var input))
            return Entity.Null;

        Bridge.TryRead<Team>(em, playerChar, out var playerTeam);

        if (IsValidHostileTarget(em, input.HoveredEntity, playerChar, spiritEntity, playerTeam, false))
            return input.HoveredEntity;

        EnsureQueries(em, world);
        if (_unitQuery.IsEmptyIgnoreFilter)
            return Entity.Null;

        float3 aim = input.AimPosition;
        Entity best = Entity.Null;
        float bestDistSq = 5.8f * 5.8f;

        var candidates = _unitQuery.ToEntityArray(Allocator.Temp);
        var translations = _unitQuery.ToComponentDataArray<Translation>(Allocator.Temp);
        try
        {
            int len = Math.Min(candidates.Length, translations.Length);
            for (int i = 0; i < len; i++)
            {
                float dSq = math.distancesq(aim.xz, translations[i].Value.xz);
                if (dSq >= bestDistSq)
                    continue;

                Entity c = candidates[i];
                if (!IsValidHostileTarget(em, c, playerChar, spiritEntity, playerTeam, false))
                    continue;

                bestDistSq = dSq;
                best = c;
            }
        }
        finally
        {
            if (candidates.IsCreated)
                candidates.Dispose();
            if (translations.IsCreated)
                translations.Dispose();
        }

        return best;
    }

    public static bool IsValidHostileTarget(
        EntityManager em,
        Entity candidate,
        Entity playerChar,
        Entity spiritEntity,
        Team playerTeam,
        bool requireNaturalHostility = false)
    {
        if (!Bridge.Exists(em, candidate) || candidate == playerChar || candidate == spiritEntity)
            return false;

        if (Bridge.Has<PlayerCharacter>(em, candidate) || Summoner.TryGetSessionBySpiritEntity(candidate, out _))
            return false;

        if (Bridge.TryRead<Follower>(em, candidate, out var candFol) &&
            candFol.Followed._Value != Entity.Null &&
            Bridge.Has<PlayerCharacter>(em, candFol.Followed._Value))
        {
            return false;
        }

        if (!Bridge.TryRead<Health>(em, candidate, out var hp) || hp.IsDead || hp.Value <= 0.1f || hp.MaxHealth._Value <= 1f)
            return false;

        if (Bridge.TryRead<EntityCategory>(em, candidate, out var cat))
        {
            if (cat.MainCategory != MainEntityCategory.Unit)
                return false;
        }
        else if (!Bridge.Has<Movement>(em, candidate) && !Bridge.Has<UnitLevel>(em, candidate) && !Bridge.Has<VBloodUnit>(em, candidate))
        {
            return false;
        }

        if (Bridge.TryRead<Team>(em, candidate, out var cTeam))
        {
            if (Team.IsAllies(playerTeam, cTeam))
                return false;

            if (requireNaturalHostility && !Team.IsHostile(playerTeam, cTeam))
                return false;
        }

        return true;
    }

}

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
    // PERIODIC_HEARTBEAT
    public static void TickAllActiveSpirits(EntityManager em, World world)
    {
        if (!Summoner.HasActiveSessions)
            return;

        double now = Bridge.GetServerTime(world);
        float dt = _lastTickTime > 0.0 ? (float)Math.Clamp(now - _lastTickTime, 0.0, 0.30) : 0.16f;
        if (now - _lastTickTime < 0.16)
            return;

        _lastTickTime = now;
        bool syncHudThisTick = now - _lastHudSyncTime >= 0.85;
        if (syncHudThisTick)
            _lastHudSyncTime = now;

        var vault = Vault.Instance;
        if (vault == null)
            return;

        float leashLimit = Math.Clamp(Knobs.Instance?.LeashTeleportMeters.Value ?? 125f, CombatHardLeashDistance, 300f);
        float oocDelay = Math.Max(1.5f, Knobs.Instance?.OutOfCombatDelaySeconds.Value ?? 5.0f);
        float regenPct = Math.Max(0.2f, Knobs.Instance?.OutOfCombatRegenPercentPerSec.Value ?? 3.5f) * 0.01f;

        SessionBuffer.Clear();
        foreach (var s in Summoner.AllActiveSessions)
            SessionBuffer.Add(s);

        for (int i = 0; i < SessionBuffer.Count; i++)
        {
            var session = SessionBuffer[i];
            if (!Bridge.TryResolvePlayer(em, session.OwnerCharacter, out var player) || !player.UserComponent.IsConnected)
            {
                var actor = new PlayerActor(session.OwnerCharacter, Entity.Null, default, session.PlatformId, session.CharacterName);
                Summoner.DismissActiveSpirit(em, world, in actor, true, false);
                continue;
            }

            var profile = vault.GetOrCreateProfile(player.PlatformId, player.CharacterName);
            bool playerInBatForm = IsPlayerInBatForm(em, world, player.CharacterEntity);

            if (playerInBatForm && !session.IsBatPhased)
            {
                PhaseOutForBatForm(em, player, profile, session);
                continue;
            }

            if (!playerInBatForm && session.IsBatPhased)
            {
                PhaseInFromBatForm(em, world, player, session);
                continue;
            }

            if (session.IsBatPhased || !Bridge.Exists(em, session.SpiritEntity))
                continue;

            MaintainAffiliationSunAndSpeed(em, player.CharacterEntity, session);
            if (TryRescueOwner(em, world, in player, session, now, dt))
                continue;
            if (session.AppliedStance != profile.Stance)
            {
                session.AppliedStance = profile.Stance;
                ApplyStanceToSpirit(em, session.SpiritEntity, player.CharacterEntity, profile.Stance);
            }

            float3 pPos = float3.zero;
            float3 sPos = float3.zero;
            bool hasPositions = Bridge.TryReadPosition(em, player.CharacterEntity, out pPos) &&
                                Bridge.TryReadPosition(em, session.SpiritEntity, out sPos);

            if (hasPositions && math.distance(pPos, sPos) >= MathF.Min(leashLimit, CombatHardLeashDistance))
            {
                session.CombatTarget = Entity.Null;
                ClearSpiritAggroBuffer(em, session.SpiritEntity);
                float3 nearOwner = pPos + new float3(2.65f, 0f, -2.05f);
                Bridge.WritePosition(em, session.SpiritEntity, nearOwner);
                UpdateSpiritPreCombatPosition(em, player.CharacterEntity, session.SpiritEntity);
                RestoreFollowState(em, session, player.CharacterEntity, profile.Stance, dt);
                sPos = nearOwner;
            }

            Bridge.TryRead<Team>(em, player.CharacterEntity, out var pTeam);

            if (session.FocusTarget != Entity.Null &&
                !IsValidHostileTarget(em, session.FocusTarget, player.CharacterEntity, session.SpiritEntity, pTeam, false))
            {
                session.FocusTarget = Entity.Null;
                session.FocusTargetName = string.Empty;
            }

            if (session.CombatTarget != Entity.Null &&
                !IsValidHostileTarget(em, session.CombatTarget, player.CharacterEntity, session.SpiritEntity, pTeam, false))
            {
                session.CombatTarget = Entity.Null;
            }

            if (profile.Stance == CombatStance.Passive)
            {
                ClearSpiritAggroBuffer(em, session.SpiritEntity);
                RestoreFollowState(em, session, player.CharacterEntity, profile.Stance, dt);
                TryRelocateIfFar(em, player.CharacterEntity, session.SpiritEntity, OutOfCombatRelocateDistance);
            }
            else
            {
                Entity invTarget = SyncOwnerInverseAggro(em, player.CharacterEntity, session.SpiritEntity, pTeam);

                int scannedCount = 0;
                if (profile.Stance == CombatStance.Aggressive &&
                    hasPositions &&
                    now - session.LastHostileScanTime >= 0.45 &&
                    !IsPlayerDominating(em, world, player.CharacterEntity))
                {
                    session.LastHostileScanTime = now;
                    scannedCount = ScanAndInjectNearbyHostiles(em, world, player.CharacterEntity, session.SpiritEntity, pTeam, pPos, sPos, 16.5f);
                }

                if (session.FocusTarget != Entity.Null)
                    InjectTargetIntoAggroBuffer(em, player.CharacterEntity, session.SpiritEntity, session.FocusTarget, true);
                else if (session.CombatTarget != Entity.Null)
                    InjectTargetIntoAggroBuffer(em, player.CharacterEntity, session.SpiritEntity, session.CombatTarget, false);

                int liveCount = CountLiveAggroTargets(em, player.CharacterEntity, session.SpiritEntity, pTeam, pPos);
                bool hasNativeAggro = Bridge.TryRead<AggroConsumer>(em, session.SpiritEntity, out var curConsumer) &&
                                      IsValidHostileTarget(em, curConsumer.AggroTarget._Entity, player.CharacterEntity, session.SpiritEntity, pTeam, false);
                bool inBtCombat = Bridge.TryRead<BehaviourTreeState>(em, session.SpiritEntity, out var curBt) &&
                                  curBt.Value == GenericEnemyState.Combat;

                if (invTarget != Entity.Null || scannedCount > 0 || liveCount > 0 || hasNativeAggro || inBtCombat)
                {
                    session.LastCombatTime = now;
                    EnterSpiritCombatMode(em, player.CharacterEntity, session.SpiritEntity, false);
                }
                else
                {
                    RestoreFollowState(em, session, player.CharacterEntity, profile.Stance, dt);
                    TryRelocateIfFar(em, player.CharacterEntity, session.SpiritEntity, OutOfCombatRelocateDistance);
                }
            }

            if (hasPositions)
                session.LastRecordedPos = sPos;

            float curHp = 0f, maxHp = 0f;
            if (Bridge.TryRead<Health>(em, session.SpiritEntity, out var hp) && !hp.IsDead)
            {
                maxHp = hp.MaxHealth._Value;
                curHp = hp.Value;
                if (now - session.LastCombatTime >= oocDelay && curHp < maxHp - 0.1f)
                {
                    curHp = MathF.Min(maxHp, curHp + maxHp * regenPct * dt);
                    hp.Value = curHp;
                    Bridge.TryWrite(em, session.SpiritEntity, in hp);
                }
            }

            Auras.TickPlayerPeriodicBlessings(em, world, in player, profile, session, dt);

            if (syncHudThisTick)
            {
                string curFocus = session.FocusTargetName ?? string.Empty;
                if (MathF.Abs(curHp - _lastSyncedHp) >= 0.5f ||
                    MathF.Abs(maxHp - _lastSyncedMaxHp) >= 0.5f ||
                    !string.Equals(curFocus, _lastSyncedFocus, StringComparison.Ordinal))
                {
                    _lastSyncedHp = curHp;
                    _lastSyncedMaxHp = maxHp;
                    _lastSyncedFocus = curFocus;
                    vault.WriteHudSnapshot(profile, curHp, maxHp, false, curFocus, player.CharacterEntity);
                }
            }
        }
    }

    private static int ScanAndInjectNearbyHostiles(
        EntityManager em,
        World world,
        Entity playerChar,
        Entity spiritEntity,
        Team playerTeam,
        float3 pPos,
        float3 sPos,
        float maxRadius)
    {
        EnsureQueries(em, world);
        if (_unitQuery.IsEmptyIgnoreFilter)
            return 0;

        int added = 0;
        float maxRadiusSq = maxRadius * maxRadius;
        float spiritRadius = maxRadius * 0.75f;
        float spiritRadiusSq = spiritRadius * spiritRadius;
        var candidates = _unitQuery.ToEntityArray(Allocator.Temp);
        var translations = _unitQuery.ToComponentDataArray<Translation>(Allocator.Temp);
        try
        {
            int len = Math.Min(candidates.Length, translations.Length);
            for (int i = 0; i < len; i++)
            {
                float3 cPos = translations[i].Value;
                if (math.distancesq(pPos.xz, cPos.xz) > maxRadiusSq && math.distancesq(sPos.xz, cPos.xz) > spiritRadiusSq)
                    continue;

                Entity c = candidates[i];
                if (c == playerChar || c == spiritEntity)
                    continue;

                if (!IsValidHostileTarget(em, c, playerChar, spiritEntity, playerTeam, true))
                    continue;

                string cName = Bridge.ResolvePrefabName(Bridge.ReadPrefabGuid(em, c), world);
                if (IsAmbientNonCombatUnit(cName))
                    continue;

                if (InjectTargetIntoAggroBuffer(em, playerChar, spiritEntity, c, false))
                    added++;
            }
        }
        finally
        {
            if (candidates.IsCreated)
                candidates.Dispose();
            if (translations.IsCreated)
                translations.Dispose();
        }

        return added;
    }

    private static bool IsAmbientNonCombatUnit(string prefabName)
    {
        if (string.IsNullOrEmpty(prefabName))
            return false;

        return prefabName.Contains("EnchantedCross", StringComparison.OrdinalIgnoreCase) ||
               prefabName.Contains("Horse", StringComparison.OrdinalIgnoreCase) ||
               prefabName.Contains("Deer", StringComparison.OrdinalIgnoreCase) ||
               prefabName.Contains("Pig", StringComparison.OrdinalIgnoreCase) ||
               prefabName.Contains("Cow", StringComparison.OrdinalIgnoreCase) ||
               prefabName.Contains("Sheep", StringComparison.OrdinalIgnoreCase) ||
               prefabName.Contains("Ram", StringComparison.OrdinalIgnoreCase) ||
               prefabName.Contains("Chicken", StringComparison.OrdinalIgnoreCase) ||
               prefabName.Contains("Critter", StringComparison.OrdinalIgnoreCase) ||
               prefabName.Contains("Crow", StringComparison.OrdinalIgnoreCase) ||
               (prefabName.Contains("Rat", StringComparison.OrdinalIgnoreCase) && !prefabName.Contains("Putrid", StringComparison.OrdinalIgnoreCase));
    }


    // QUERIES_AND_RESET
    public static EntityQuery GetUnitQuery(EntityManager em, World world)
    {
        EnsureQueries(em, world);
        return _unitQuery;
    }

    private static void EnsureQueries(EntityManager em, World world)
    {
        if (_queryReady && _queryWorld == world)
            return;

        _unitQuery = Bridge.CreateQuery<Movement, Health, Team, Translation>(em);
        _playerQuery = Bridge.CreateQuery<PlayerCharacter>(em);
        _queryWorld = world;
        _queryReady = true;
    }

    public static void Reset()
    {
        LastBagChecksums.Clear();
        _lastTickTime = 0.0;
        _lastHudSyncTime = 0.0;
        _lastBagPollTime = 0.0;
        _queryWorld = null;
        _queryReady = false;
    }
}

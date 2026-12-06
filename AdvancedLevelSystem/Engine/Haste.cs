using System;
using System.Collections.Generic;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Hooks;
using AdvancedLevelSystem.Persistence;
using ProjectM;
using ProjectM.Network;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedLevelSystem.Engine;

public static partial class Haste
{
    // STATE_TYPES
    private struct BarState
    {
        public int LastWeaponGuid;
        public BranchId? CachedBranch;
        public float CachedSpeedPct;
        public double NextSkillRefreshClock;

        public float LastSetPrimary;
        public float LastBonusPrimary;
        public float LastSetAbility;
        public float LastBonusAbility;
        public float LastSetPrimaryCd;
        public float LastBonusPrimaryCd;
        public float LastSetWeaponCd;
        public float LastBonusWeaponCd;

        public int LastScaledCastCounter;
        public int LastScaledSimCounter;
    }

    private static readonly Dictionary<int, BarState> ServerStates = new(8);
    private static readonly Dictionary<int, BarState> ClientStates = new(4);
    private static readonly Dictionary<int, double> ServerCooldownEnds = new(32);
    private static readonly Dictionary<int, double> ClientCooldownEnds = new(16);

    private static EntityQuery _serverPlayerQuery;
    private static World? _serverQueryWorld;
    private static bool _serverQueryReady;

    private static EntityQuery _clientLocalQuery;
    private static World? _clientQueryWorld;
    private static bool _clientQueryReady;

    // SERVER_FRAME_PULSE
    public static void TickServerWeaponSpeeds(EntityManager em, World world)
    {
        if (!_serverQueryReady || _serverQueryWorld != world)
        {
            _serverPlayerQuery = Runtime.CreateQuery<PlayerCharacter>(em);
            _serverQueryWorld = world;
            _serverQueryReady = true;
        }

        if (_serverPlayerQuery.IsEmptyIgnoreFilter)
            return;

        double clock = Runtime.GetServerTime();
        double gameNow = Runtime.ReadGameServerTime(em, world);
        var players = _serverPlayerQuery.ToEntityArray(Allocator.Temp);
        try
        {
            for (int i = 0; i < players.Length; i++)
            {
                Entity charEnt = players[i];
                if (!Runtime.TryRead<PlayerCharacter>(em, charEnt, out var pc) ||
                    !Runtime.TryRead<User>(em, pc.UserEntity, out var user) ||
                    !user.IsConnected ||
                    user.PlatformId == 0)
                {
                    continue;
                }

                ServerStates.TryGetValue(charEnt.Index, out var state);
                float speedPct = ResolveServerSpeedPct(em, world, charEnt, pc, user, clock, ref state);
                ApplyCharacterHaste(em, world, charEnt, speedPct, gameNow, ref state, ServerCooldownEnds);
                ServerStates[charEnt.Index] = state;
            }
        }
        finally
        {
            if (players.IsCreated)
                players.Dispose();
        }
    }

    // SERVER_EXPLICIT_SYNC
    public static void SyncServerPlayerWeapon(
        EntityManager em,
        World world,
        in ResolvedPlayer player,
        Entity abilityGroupEntity,
        string abilityName,
        string groupName)
    {
        int idx = player.CharacterEntity.Index;
        ServerStates.TryGetValue(idx, out var state);

        float speedPct = 0f;
        if (player.EquippedWeaponBranch is not null and not BranchId.Fishing)
        {
            speedPct = Math.Clamp(
                (float)Store.Instance.GetSkillValue(
                    player.PlatformId,
                    player.CharacterName,
                    player.EquippedWeaponBranch.Value,
                    SkillSlot.Fourth),
                0f,
                30f);
        }

        if (Runtime.TryRead<Shapeshift>(em, player.CharacterEntity, out var shift) && shift.IsShapeshifted)
            speedPct = 0f;

        state.CachedBranch = player.EquippedWeaponBranch;
        state.CachedSpeedPct = speedPct;
        state.NextSkillRefreshClock = Runtime.GetServerTime() + 0.35;

        double gameNow = Runtime.ReadGameServerTime(em, world);
        ApplyCharacterHaste(em, world, player.CharacterEntity, speedPct, gameNow, ref state, ServerCooldownEnds);

        if (speedPct > 0.05f &&
            abilityGroupEntity != Entity.Null &&
            (Branches.IsWeaponAbilityToken(abilityName, groupName) || Runtime.Has<WeaponAbilityData>(em, abilityGroupEntity)))
        {
            TryScaleGroupCooldown(em, abilityGroupEntity, speedPct, gameNow, ServerCooldownEnds);
        }

        ServerStates[idx] = state;
    }

    // CLIENT_FRAME_PULSE
    public static void TickClientWeaponSpeed(World world, EntityManager em)
    {
        if (!_clientQueryReady || _clientQueryWorld != world)
        {
            _clientLocalQuery = Runtime.CreateQuery<LocalCharacter>(em);
            _clientQueryWorld = world;
            _clientQueryReady = true;
        }

        if (_clientLocalQuery.IsEmptyIgnoreFilter)
            return;

        Entity localChar;
        var arr = _clientLocalQuery.ToEntityArray(Allocator.Temp);
        try
        {
            if (arr.Length == 0)
                return;
            localChar = arr[0];
        }
        finally
        {
            if (arr.IsCreated)
                arr.Dispose();
        }

        if (!Runtime.Exists(em, localChar))
            return;

        Stations.RefreshLocalSpeedCacheIfNeeded();

        int idx = localChar.Index;
        ClientStates.TryGetValue(idx, out var state);
        double clock = Runtime.GetServerTime();
        float speedPct = ResolveClientSpeedPct(em, world, localChar, clock, ref state);
        double gameNow = Runtime.ReadGameServerTime(em, world);

        ApplyCharacterHaste(em, world, localChar, speedPct, gameNow, ref state, ClientCooldownEnds);

        if (Runtime.TryRead<AbilityBar_Client>(em, localChar, out var clientBar) && clientBar.IsSimulating)
        {
            var sim = clientBar.SimulatedData;
            bool simChanged = SyncBarRates(ref sim, speedPct, ref state, false);
            if (speedPct > 0.05f && sim.CastStartedCounter != 0 && sim.CastStartedCounter != state.LastScaledSimCounter)
            {
                if (TryScaleActiveCastTimers(em, world, ref sim, speedPct))
                    simChanged = true;
                state.LastScaledSimCounter = sim.CastStartedCounter;
            }

            if (simChanged)
            {
                clientBar.SimulatedData = sim;
                Runtime.TryWrite(em, localChar, in clientBar);
            }
        }

        ClientStates[idx] = state;
    }

    public static void Reset()
    {
        ServerStates.Clear();
        ClientStates.Clear();
        ServerCooldownEnds.Clear();
        ClientCooldownEnds.Clear();
        _serverQueryReady = false;
        _serverQueryWorld = null;
        _clientQueryReady = false;
        _clientQueryWorld = null;
    }
}

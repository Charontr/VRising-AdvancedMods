using System;
using System.Collections.Generic;
using AdvancedBosses.Engine;
using AdvancedBosses.Lexicon;
using AdvancedBosses.Tuning;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM;
using ProjectM.Network;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedBosses.Interceptors;

// SERVER_HEARTBEAT_HOOK
[HarmonyPatch(typeof(ServerBootstrapSystem), nameof(ServerBootstrapSystem.OnUpdate))]
public static class Spawns
{
    public static ManualLogSource? Log { get; set; }

    private static readonly List<float3> PlayerPositions = new(8);
    private static World? _trackedWorld;
    private static EntityQuery _playerQuery;
    private static bool _playerQueryReady;
    private static double _worldSeenAt;
    private static double _lastTickTime;

    [HarmonyPrefix]
    public static void Prefix(ServerBootstrapSystem __instance)
    {
        if (Knobs.Instance is { Enabled.Value: false })
            return;

        try
        {
            var world = __instance.World;
            if (!Bridge.IsServerWorld(world))
                return;

            Bridge.TrackServerWorld(world);

            double now = Bridge.GetServerTime();
            if (_trackedWorld != world)
            {
                if (_playerQueryReady)
                {
                    try { _playerQuery.Dispose(); } catch { }
                    _playerQueryReady = false;
                }

                _trackedWorld = world;
                _worldSeenAt = now;
                _lastTickTime = 0.0;
            }

            if (now - _worldSeenAt < 4.0 || now - _lastTickTime < 2.0)
                return;

            _lastTickTime = now;

            var em = __instance.EntityManager;
            Drops.EnsureInitialized(em, world);
            Sanctums.PurgeOrphanChestsOnce(em, world);

            CollectConnectedPlayers(em);
            if (PlayerPositions.Count == 0)
                return;

            Empowerment.Tick(em, world, PlayerPositions);
            Patrols.Tick(em, world, PlayerPositions);
            Nemesis.Tick(em, world, PlayerPositions);
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Phrases.Turkish, Phrases.RuntimeWarn, nameof(Spawns), ex.Message));
        }
    }

    private static void CollectConnectedPlayers(EntityManager em)
    {
        PlayerPositions.Clear();
        if (!_playerQueryReady)
        {
            _playerQuery = Bridge.CreateQuery<PlayerCharacter>(em);
            _playerQueryReady = true;
        }

        if (_playerQuery.IsEmptyIgnoreFilter)
            return;

        var players = _playerQuery.ToEntityArray(Allocator.Temp);
        try
        {
            for (int i = 0; i < players.Length; i++)
            {
                Entity p = players[i];
                if (!Bridge.TryRead<PlayerCharacter>(em, p, out var pc) || pc.UserEntity == Entity.Null)
                    continue;

                if (!Bridge.TryRead<User>(em, pc.UserEntity, out var usr) || !usr.IsConnected)
                    continue;

                if (Bridge.TryReadPosition(em, p, out float3 pos))
                    PlayerPositions.Add(pos);
            }
        }
        finally
        {
            if (players.IsCreated)
                players.Dispose();
        }
    }

    public static void Reset()
    {
        PlayerPositions.Clear();
        if (_playerQueryReady)
        {
            try { _playerQuery.Dispose(); } catch { }
            _playerQueryReady = false;
        }

        _trackedWorld = null;
        _worldSeenAt = 0.0;
        _lastTickTime = 0.0;
    }
}

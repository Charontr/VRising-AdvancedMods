using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using BepInEx;
using BepInEx.Logging;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using ProjectM;
using ProjectM.Network;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace AdvancedFollowers.Companions;

public readonly record struct PlayerActor(
    Entity CharacterEntity,
    Entity UserEntity,
    User UserComponent,
    ulong PlatformId,
    string CharacterName);

public static unsafe partial class Bridge
{
    // CACHES
    private static readonly Stopwatch ServerClock = Stopwatch.StartNew();
    private static readonly ConcurrentDictionary<int, string> PrefabNames = new();
    private static World? _serverWorld;
    private static PrefabCollectionSystem? _prefabSystem;
    private static GameDataSystem? _gameDataSystem;

    private static class TypeCache<T> where T : struct
    {
        public static readonly TypeIndex Index =
            new ComponentType(Il2CppType.Of<T>(), ComponentType.AccessMode.ReadWrite).TypeIndex;
    }

    // PROCESS_DETECTION
    public static bool IsServerProcess()
    {
        string proc = Paths.ProcessName ?? string.Empty;
        if (proc.Contains("Server", StringComparison.OrdinalIgnoreCase))
            return true;

        return string.Equals(Application.productName, "VRisingServer", StringComparison.OrdinalIgnoreCase);
    }

    public static void SyncPluginToLocalServer(ManualLogSource? log)
    {
        try
        {
            string gameRoot = Paths.GameRootPath;
            if (string.IsNullOrWhiteSpace(gameRoot))
                return;

            string clientDll = Path.Combine(gameRoot, "BepInEx", "plugins", "AdvancedFollowers.dll");
            string serverPluginsDir = Path.Combine(gameRoot, "BepInEx_Server", "plugins");
            if (!File.Exists(clientDll) || !Directory.Exists(Path.Combine(gameRoot, "BepInEx_Server")))
                return;

            Directory.CreateDirectory(serverPluginsDir);
            string serverDll = Path.Combine(serverPluginsDir, "AdvancedFollowers.dll");
            File.Copy(clientDll, serverDll, true);
            log?.LogInfo(Phrases.LocalServerSynced);
        }
        catch
        {
        }
    }

    // WORLD_ACCESS
    public static bool IsServerWorld(World? world)
    {
        return world is { IsCreated: true } && string.Equals(world.Name, "Server", StringComparison.Ordinal);
    }

    public static World? GetServerWorld()
    {
        if (_serverWorld is { IsCreated: true })
            return _serverWorld;

        var all = World.s_AllWorlds;
        if (all == null)
            return null;

        for (int i = 0; i < all.Count; i++)
        {
            var w = all[i];
            if (IsServerWorld(w))
            {
                _serverWorld = w;
                _prefabSystem = null;
                _gameDataSystem = null;
                return w;
            }
        }

        return null;
    }

    public static double GetServerTime(World? world = null)
    {
        return ServerClock.Elapsed.TotalSeconds;
    }

    public static GameDataSystem? GetGameDataSystem(World world)
    {
        try
        {
            if (_gameDataSystem == null || _gameDataSystem.WasCollected || !_gameDataSystem.World.IsCreated)
                _gameDataSystem = world.GetExistingSystemManaged(Il2CppType.Of<GameDataSystem>())?.TryCast<GameDataSystem>();

            return _gameDataSystem;
        }
        catch
        {
            return null;
        }
    }

    // ECS_RAW_HELPERS
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static TypeIndex GetTypeIndex<T>() where T : struct => TypeCache<T>.Index;

    public static EntityQuery CreateQuery<T>(EntityManager em) where T : struct
    {
        var arr = new Il2CppStructArray<ComponentType>(1);
        arr[0] = new ComponentType(Il2CppType.Of<T>(), ComponentType.AccessMode.ReadOnly);
        return em.CreateEntityQuery(arr);
    }

    public static EntityQuery CreateQuery<T1, T2>(EntityManager em)
        where T1 : struct
        where T2 : struct
    {
        var arr = new Il2CppStructArray<ComponentType>(2);
        arr[0] = new ComponentType(Il2CppType.Of<T1>(), ComponentType.AccessMode.ReadOnly);
        arr[1] = new ComponentType(Il2CppType.Of<T2>(), ComponentType.AccessMode.ReadOnly);
        return em.CreateEntityQuery(arr);
    }

    public static EntityQuery CreateQuery<T1, T2, T3>(EntityManager em)
        where T1 : struct
        where T2 : struct
        where T3 : struct
    {
        var arr = new Il2CppStructArray<ComponentType>(3);
        arr[0] = new ComponentType(Il2CppType.Of<T1>(), ComponentType.AccessMode.ReadOnly);
        arr[1] = new ComponentType(Il2CppType.Of<T2>(), ComponentType.AccessMode.ReadOnly);
        arr[2] = new ComponentType(Il2CppType.Of<T3>(), ComponentType.AccessMode.ReadOnly);
        return em.CreateEntityQuery(arr);
    }

    public static EntityQuery CreateQuery<T1, T2, T3, T4>(EntityManager em)
        where T1 : struct
        where T2 : struct
        where T3 : struct
        where T4 : struct
    {
        var arr = new Il2CppStructArray<ComponentType>(4);
        arr[0] = new ComponentType(Il2CppType.Of<T1>(), ComponentType.AccessMode.ReadOnly);
        arr[1] = new ComponentType(Il2CppType.Of<T2>(), ComponentType.AccessMode.ReadOnly);
        arr[2] = new ComponentType(Il2CppType.Of<T3>(), ComponentType.AccessMode.ReadOnly);
        arr[3] = new ComponentType(Il2CppType.Of<T4>(), ComponentType.AccessMode.ReadOnly);
        return em.CreateEntityQuery(arr);
    }

    public static bool Exists(EntityManager em, Entity entity)
    {
        if (entity == Entity.Null || entity.Index < 0)
            return false;

        try
        {
            return em.Exists(entity);
        }
        catch
        {
            return false;
        }
    }

    public static bool Has<T>(EntityManager em, Entity entity) where T : struct
    {
        if (!Exists(em, entity))
            return false;

        try
        {
            return em.HasComponentRaw(entity, GetTypeIndex<T>());
        }
        catch
        {
            return false;
        }
    }

    public static bool TryRead<T>(EntityManager em, Entity entity, out T value) where T : struct
    {
        value = default;
        if (!Exists(em, entity))
            return false;

        try
        {
            var ti = GetTypeIndex<T>();
            if (!em.HasComponentRaw(entity, ti))
                return false;

            if (ti.IsZeroSized)
                return true;

            void* ptr = em.GetComponentDataRawRO(entity, ti);
            if (ptr == null)
                return false;

            value = Unsafe.Read<T>(ptr);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool TryWrite<T>(EntityManager em, Entity entity, in T value) where T : struct
    {
        if (!Exists(em, entity))
            return false;

        try
        {
            var ti = GetTypeIndex<T>();
            if (!em.HasComponentRaw(entity, ti) || ti.IsZeroSized)
                return false;

            void* ptr = em.GetComponentDataRawRW(entity, ti);
            if (ptr == null)
                return false;

            Unsafe.Write(ptr, value);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool AddOrWrite<T>(EntityManager em, Entity entity, in T value) where T : struct
    {
        if (!Exists(em, entity))
            return false;

        try
        {
            var ti = GetTypeIndex<T>();
            if (!em.HasComponentRaw(entity, ti))
                em.AddComponent(entity, new ComponentType(Il2CppType.Of<T>(), ComponentType.AccessMode.ReadWrite));

            if (ti.IsZeroSized)
                return true;

            void* ptr = em.GetComponentDataRawRW(entity, ti);
            if (ptr == null)
                return false;

            Unsafe.Write(ptr, value);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static void RemoveIfPresent<T>(EntityManager em, Entity entity) where T : struct
    {
        if (!Exists(em, entity))
            return;

        try
        {
            var ti = GetTypeIndex<T>();
            if (em.HasComponentRaw(entity, ti))
                em.RemoveComponent(entity, new ComponentType(Il2CppType.Of<T>(), ComponentType.AccessMode.ReadWrite));
        }
        catch
        {
        }
    }

    public static PrefabGUID ReadPrefabGuid(EntityManager em, Entity entity)
    {
        return TryRead<PrefabGUID>(em, entity, out var guid) ? guid : default;
    }

    public static bool TryReadPosition(EntityManager em, Entity entity, out float3 pos)
    {
        pos = float3.zero;
        if (!Exists(em, entity))
            return false;

        try
        {
            var tiTr = TypeCache<Translation>.Index;
            if (em.HasComponentRaw(entity, tiTr))
            {
                void* ptr = em.GetComponentDataRawRO(entity, tiTr);
                if (ptr != null)
                {
                    pos = Unsafe.Read<Translation>(ptr).Value;
                    return true;
                }
            }

            var tiLt = TypeCache<LocalTransform>.Index;
            if (em.HasComponentRaw(entity, tiLt))
            {
                void* ptr = em.GetComponentDataRawRO(entity, tiLt);
                if (ptr != null)
                {
                    pos = Unsafe.Read<LocalTransform>(ptr).Position;
                    return true;
                }
            }

            var tiLtw = TypeCache<LocalToWorld>.Index;
            if (em.HasComponentRaw(entity, tiLtw))
            {
                void* ptr = em.GetComponentDataRawRO(entity, tiLtw);
                if (ptr != null)
                {
                    pos = Unsafe.Read<LocalToWorld>(ptr).Position;
                    return true;
                }
            }
        }
        catch
        {
        }

        return false;
    }

    public static void WritePosition(EntityManager em, Entity entity, float3 newPos)
    {
        if (TryRead<LastTranslation>(em, entity, out var lastTr))
        {
            lastTr.Value = newPos;
            TryWrite(em, entity, in lastTr);
        }

        if (TryRead<Translation>(em, entity, out var tr))
        {
            tr.Value = newPos;
            TryWrite(em, entity, in tr);
        }

        if (TryRead<LocalTransform>(em, entity, out var lt))
        {
            lt.Position = newPos;
            TryWrite(em, entity, in lt);
        }
    }

}

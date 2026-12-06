using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using AdvancedBosses.Lexicon;
using BepInEx;
using BepInEx.Logging;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using ProjectM;
using Stunlock.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

namespace AdvancedBosses.Engine;

public static unsafe class Bridge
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

            string clientDll = Path.Combine(gameRoot, "BepInEx", "plugins", "AdvancedBosses.dll");
            string serverDir = Path.Combine(gameRoot, "BepInEx_Server");
            if (!File.Exists(clientDll) || !Directory.Exists(serverDir))
                return;

            string serverPluginsDir = Path.Combine(serverDir, "plugins");
            Directory.CreateDirectory(serverPluginsDir);
            File.Copy(clientDll, Path.Combine(serverPluginsDir, "AdvancedBosses.dll"), true);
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

    public static double GetServerTime() => ServerClock.Elapsed.TotalSeconds;

    public static long PackEntity(Entity e) => ((long)e.Index << 32) | (uint)e.Version;

    public static PrefabCollectionSystem? GetPrefabSystem(World world)
    {
        try
        {
            if (_prefabSystem == null || _prefabSystem.WasCollected || !_prefabSystem.World.IsCreated)
                _prefabSystem = world.GetExistingSystemManaged(Il2CppType.Of<PrefabCollectionSystem>())?.TryCast<PrefabCollectionSystem>();

            return _prefabSystem;
        }
        catch
        {
            return null;
        }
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

    // CROSS_MOD_PROTECTION
    public static bool IsPlayerOwnedOrCompanion(EntityManager em, Entity unit)
    {
        if (Has<Minion>(em, unit) || Has<PlayerCharacter>(em, unit) || Has<ServantEquipment>(em, unit))
            return true;

        if (TryRead<Follower>(em, unit, out var fol) && fol.Followed._Value != Entity.Null)
            return true;

        if (TryRead<EntityOwner>(em, unit, out var eo) && Has<PlayerCharacter>(em, eo.Owner))
            return true;

        if (TryRead<LifeTime>(em, unit, out var lt) && lt.EndAction == LifeTimeEndAction.None && lt.Duration >= 99000000f)
            return true;

        return false;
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

    public static PrefabGUID ReadPrefabGuid(EntityManager em, Entity entity)
    {
        return TryRead<PrefabGUID>(em, entity, out var guid) ? guid : default;
    }

    public static bool TryReadPosition(EntityManager em, Entity entity, out float3 pos)
    {
        if (TryRead<Translation>(em, entity, out var tr))
        {
            pos = tr.Value;
            return true;
        }

        if (TryRead<LocalTransform>(em, entity, out var lt))
        {
            pos = lt.Position;
            return true;
        }

        if (TryRead<LocalToWorld>(em, entity, out var ltw))
        {
            pos = ltw.Position;
            return true;
        }

        pos = float3.zero;
        return false;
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

    public static string ResolvePrefabName(PrefabGUID guid, World? world)
    {
        int hash = guid._Value;
        if (hash == 0)
            return string.Empty;

        if (PrefabNames.TryGetValue(hash, out string? cached))
            return cached;

        var w = world ?? _serverWorld;
        if (w is not { IsCreated: true })
            return string.Empty;

        try
        {
            var ps = GetPrefabSystem(w);
            if (ps != null && ps._PrefabLookupMap.IsCreated && ps._PrefabLookupMap.GuidToEntityMap.IsCreated &&
                ps._PrefabLookupMap.GuidToEntityMap.ContainsKey(guid))
            {
                string resolved = ps._PrefabLookupMap.GetName(guid);
                if (!string.IsNullOrEmpty(resolved))
                {
                    PrefabNames[hash] = resolved;
                    return resolved;
                }
            }
        }
        catch
        {
        }

        return string.Empty;
    }

    public static void TrackServerWorld(World world)
    {
        if (_serverWorld != world)
        {
            _serverWorld = world;
            _prefabSystem = null;
            _gameDataSystem = null;
        }
    }

    public static void Reset()
    {
        _serverWorld = null;
        _prefabSystem = null;
        _gameDataSystem = null;
        PrefabNames.Clear();
    }
}

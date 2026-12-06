using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using ProjectM;
using ProjectM.Tiles;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace AdvancedLevelSystem.Engine;

public static unsafe partial class Runtime
{
    // CACHES
    private static readonly Stopwatch ServerClock = Stopwatch.StartNew();
    private static PrefabCollectionSystem? _serverPrefabSystem;
    private static PrefabCollectionSystem? _clientPrefabSystem;
    private static GameDataSystem? _serverGameDataSystem;
    private static GameDataSystem? _clientGameDataSystem;
    private static World? _serverTimeWorld;
    private static EntityQuery _serverTimeQuery;
    private static bool _serverTimeReady;
    private static World? _clientTimeWorld;
    private static EntityQuery _clientTimeQuery;
    private static bool _clientTimeReady;

    private static class TypeCache<T> where T : struct
    {
        public static readonly TypeIndex Index =
            new ComponentType(Il2CppType.Of<T>(), ComponentType.AccessMode.ReadOnly).TypeIndex;
    }

    // WORLD_SYSTEMS
    public static bool IsServerWorld(World? world)
    {
        return world is { IsCreated: true } && string.Equals(world.Name, "Server", StringComparison.Ordinal);
    }

    public static PrefabCollectionSystem? GetPrefabSystem(World world)
    {
        bool isSrv = IsServerWorld(world);
        var cached = isSrv ? _serverPrefabSystem : _clientPrefabSystem;
        if (cached != null && !cached.WasCollected && cached.World == world)
            return cached;

        var sys = world.GetExistingSystemManaged(Il2CppType.Of<PrefabCollectionSystem>())?.TryCast<PrefabCollectionSystem>();
        if (isSrv)
            _serverPrefabSystem = sys;
        else
            _clientPrefabSystem = sys;
        return sys;
    }

    public static GameDataSystem? GetGameDataSystem(World world)
    {
        bool isSrv = IsServerWorld(world);
        var cached = isSrv ? _serverGameDataSystem : _clientGameDataSystem;
        if (cached != null && !cached.WasCollected && cached.World == world)
            return cached;

        var sys = world.GetExistingSystemManaged(Il2CppType.Of<GameDataSystem>())?.TryCast<GameDataSystem>();
        if (isSrv)
            _serverGameDataSystem = sys;
        else
            _clientGameDataSystem = sys;
        return sys;
    }

    public static double GetServerTime(World? world = null)
    {
        return ServerClock.Elapsed.TotalSeconds;
    }

    public static double ReadGameServerTime(EntityManager em, World world)
    {
        try
        {
            EntityQuery q;
            if (IsServerWorld(world))
            {
                if (!_serverTimeReady || _serverTimeWorld != world)
                {
                    _serverTimeQuery = CreateQuery<ServerTime>(em, false);
                    _serverTimeWorld = world;
                    _serverTimeReady = true;
                }
                q = _serverTimeQuery;
            }
            else
            {
                if (!_clientTimeReady || _clientTimeWorld != world)
                {
                    _clientTimeQuery = CreateQuery<ServerTime>(em, false);
                    _clientTimeWorld = world;
                    _clientTimeReady = true;
                }
                q = _clientTimeQuery;
            }

            if (!q.IsEmptyIgnoreFilter)
            {
                var ents = q.ToEntityArray(Allocator.Temp);
                try
                {
                    if (ents.Length > 0 && TryRead<ServerTime>(em, ents[0], out var st) && st.Time > 0.001)
                        return st.Time;
                }
                finally
                {
                    if (ents.IsCreated)
                        ents.Dispose();
                }
            }
        }
        catch
        {
        }

        return ServerClock.Elapsed.TotalSeconds;
    }

    public static void CompleteJobsSafe(EntityManager em)
    {
        try
        {
            em.CompleteAllTrackedJobs();
        }
        catch
        {
        }
    }

    // RAW_ECS_ACCESS
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static TypeIndex GetTypeIndex<T>() where T : struct => TypeCache<T>.Index;

    public static EntityQuery CreateQuery<TFirst>(EntityManager em, bool writable = false) where TFirst : struct
    {
        var arr = new Il2CppStructArray<ComponentType>(1);
        arr[0] = new ComponentType(Il2CppType.Of<TFirst>(), writable ? ComponentType.AccessMode.ReadWrite : ComponentType.AccessMode.ReadOnly);
        return em.CreateEntityQuery(arr);
    }

    public static EntityQuery CreateResourceQuery(EntityManager em)
    {
        var arr = new Il2CppStructArray<ComponentType>(4);
        arr[0] = new ComponentType(Il2CppType.Of<YieldResourcesOnDamageTaken>(), ComponentType.AccessMode.ReadOnly);
        arr[1] = new ComponentType(Il2CppType.Of<EntityCategory>(), ComponentType.AccessMode.ReadOnly);
        arr[2] = new ComponentType(Il2CppType.Of<Health>(), ComponentType.AccessMode.ReadOnly);
        arr[3] = new ComponentType(Il2CppType.Of<Translation>(), ComponentType.AccessMode.ReadOnly);
        return em.CreateEntityQuery(arr);
    }

    public static EntityQuery CreateUnitQuery(EntityManager em)
    {
        var arr = new Il2CppStructArray<ComponentType>(4);
        arr[0] = new ComponentType(Il2CppType.Of<EntityCategory>(), ComponentType.AccessMode.ReadOnly);
        arr[1] = new ComponentType(Il2CppType.Of<Health>(), ComponentType.AccessMode.ReadOnly);
        arr[2] = new ComponentType(Il2CppType.Of<Team>(), ComponentType.AccessMode.ReadOnly);
        arr[3] = new ComponentType(Il2CppType.Of<Translation>(), ComponentType.AccessMode.ReadOnly);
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

    public static int GetBufferLength<T>(EntityManager em, Entity entity) where T : struct
    {
        if (!Exists(em, entity))
            return 0;

        try
        {
            var ti = GetTypeIndex<T>();
            return em.HasComponentRaw(entity, ti) ? em.GetBufferLength(entity, ti) : 0;
        }
        catch
        {
            return 0;
        }
    }

    public static int ReadBuffSignature(EntityManager em, Entity entity)
    {
        if (!Exists(em, entity))
            return 0;

        try
        {
            var ti = TypeCache<BuffBuffer>.Index;
            if (!em.HasComponentRaw(entity, ti))
                return 0;

            int len = em.GetBufferLength(entity, ti);
            if (len <= 0)
                return 1;

            byte* basePtr = (byte*)em.GetBufferRawRO(entity, ti);
            if (basePtr == null)
                return 1;

            int stride = Unsafe.SizeOf<BuffBuffer>();
            int sig = 17 + len * 31;
            for (int i = 0; i < len; i++)
            {
                var elem = Unsafe.Read<BuffBuffer>(basePtr + i * stride);
                sig = unchecked(sig * 397 ^ elem.PrefabGuid._Value);
            }

            return sig == 0 ? 1 : sig;
        }
        catch
        {
            return 0;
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

    public static bool TryWrite<T>(EntityManager em, Entity entity, in T value) where T : unmanaged
    {
        if (!Exists(em, entity))
            return false;

        try
        {
            var ti = GetTypeIndex<T>();
            if (!em.HasComponentRaw(entity, ti) || ti.IsZeroSized)
                return false;

            em.CompleteAllTrackedJobs();
            fixed (T* ptr = &value)
            {
                em.SetComponentDataRaw(entity, ti, ptr, Unsafe.SizeOf<T>());
            }
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static List<T>? ReadBuffer<T>(EntityManager em, Entity entity) where T : unmanaged
    {
        if (!Exists(em, entity))
            return null;

        try
        {
            var ti = GetTypeIndex<T>();
            if (!em.HasComponentRaw(entity, ti))
                return null;

            int len = em.GetBufferLength(entity, ti);
            var list = new List<T>(Math.Max(0, len));
            if (len <= 0)
                return list;

            byte* basePtr = (byte*)em.GetBufferRawRO(entity, ti);
            if (basePtr == null)
                return list;

            int stride = Unsafe.SizeOf<T>();
            for (int i = 0; i < len; i++)
                list.Add(Unsafe.Read<T>(basePtr + i * stride));

            return list;
        }
        catch
        {
            return null;
        }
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
        }
        catch
        {
        }

        return false;
    }

    public static void Reset()
    {
        _serverPrefabSystem = null;
        _clientPrefabSystem = null;
        _serverGameDataSystem = null;
        _clientGameDataSystem = null;
        _serverTimeWorld = null;
        _serverTimeReady = false;
        _clientTimeWorld = null;
        _clientTimeReady = false;
        Resolver.Reset();
    }
}

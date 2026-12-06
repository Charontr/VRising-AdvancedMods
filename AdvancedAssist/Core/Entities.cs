using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using AdvancedAssist.Storage;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using ProjectM;
using ProjectM.Shared;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace AdvancedAssist.Core;

public static unsafe class Entities
{
    // CACHES
    private static readonly ConcurrentDictionary<Type, TypeIndex> TypeIndices = new();
    private static readonly ConcurrentDictionary<int, string> ComponentNames = new();

    // TYPE_INDEX
    public static TypeIndex GetTypeIndex<T>() where T : struct
    {
        return TypeIndices.GetOrAdd(typeof(T), static _ =>
            new ComponentType(Il2CppType.Of<T>(), ComponentType.AccessMode.ReadOnly).TypeIndex);
    }

    public static ComponentType ReadOnlyComponentType<T>() where T : struct
    {
        return new ComponentType(Il2CppType.Of<T>(), ComponentType.AccessMode.ReadOnly);
    }

    public static EntityQuery CreateReadOnlyQuery<T>(EntityManager em) where T : struct
    {
        var arr = new Il2CppStructArray<ComponentType>(1);
        arr[0] = ReadOnlyComponentType<T>();
        return em.CreateEntityQuery(arr);
    }

    // ENTITY_CHECKS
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

    public static string FormatEntity(Entity entity)
    {
        return entity == Entity.Null ? "Null" : $"{entity.Index}:{entity.Version}";
    }

    // COMPONENT_READERS
    public static bool Has<T>(EntityManager em, Entity entity) where T : struct
    {
        if (!Exists(em, entity))
            return false;

        try
        {
            var ti = GetTypeIndex<T>();
            return em.HasComponentRaw(entity, ti);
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

    public static PrefabGUID ReadPrefabGuid(EntityManager em, Entity entity)
    {
        return TryRead<PrefabGUID>(em, entity, out var guid) ? guid : default;
    }

    // POSITION_READER
    public static Float3Record? ReadPosition(EntityManager em, Entity entity)
    {
        if (TryRead<Translation>(em, entity, out var tr))
            return ToFloat3Record(tr.Value);

        if (TryRead<LocalToWorld>(em, entity, out var ltw))
            return ToFloat3Record(ltw.Position);

        if (TryRead<LocalTransform>(em, entity, out var lt))
            return ToFloat3Record(lt.Position);

        return null;
    }

    private static Float3Record ToFloat3Record(float3 v)
    {
        return new Float3Record
        {
            X = MathF.Round(v.x, 2),
            Y = MathF.Round(v.y, 2),
            Z = MathF.Round(v.z, 2)
        };
    }

    // BUFFER_READERS
    public static List<T>? TryReadBuffer<T>(EntityManager em, Entity entity) where T : unmanaged
    {
        if (!Exists(em, entity))
            return null;

        try
        {
            var ti = GetTypeIndex<T>();
            if (!em.HasComponentRaw(entity, ti))
                return null;

            int len = em.GetBufferLength(entity, ti);
            var result = new List<T>(len > 0 ? len : 0);
            if (len <= 0)
                return result;

            byte* basePtr = (byte*)em.GetBufferRawRO(entity, ti);
            if (basePtr == null)
                return result;

            int stride = Unsafe.SizeOf<T>();
            for (int i = 0; i < len; i++)
            {
                result.Add(Unsafe.Read<T>(basePtr + i * stride));
            }

            return result;
        }
        catch
        {
            return null;
        }
    }

    public static List<YieldBufferItem>? ReadYieldBuffer(EntityManager em, Entity entity, World? world)
    {
        var raw = TryReadBuffer<YieldResourcesOnDamageTaken>(em, entity);
        if (raw == null)
            return null;

        var list = new List<YieldBufferItem>(raw.Count);
        for (int i = 0; i < raw.Count; i++)
        {
            var item = raw[i];
            list.Add(new YieldBufferItem
            {
                ItemGuid = item.ItemType._Value,
                ItemName = Worlds.ResolvePrefabName(item.ItemType, world),
                TotalAmount = item.Amount,
                AmountTaken = item.AmountTaken,
                RemainingAmount = Math.Max(0, item.Amount - item.AmountTaken)
            });
        }

        return list;
    }

    public static List<DropTableEntry>? ReadDropTables(EntityManager em, Entity entity, World? world)
    {
        var raw = TryReadBuffer<DropTableBuffer>(em, entity);
        if (raw == null || raw.Count == 0)
            return null;

        var list = new List<DropTableEntry>(raw.Count);
        for (int i = 0; i < raw.Count; i++)
        {
            var dt = raw[i];
            list.Add(new DropTableEntry
            {
                DropTableGuid = dt.DropTableGuid._Value,
                DropTableName = Worlds.ResolvePrefabName(dt.DropTableGuid, world),
                Trigger = dt.DropTrigger.ToString()
            });
        }

        return list;
    }

    // ARCHETYPE_DUMP
    public static List<string>? ReadComponentNames(EntityManager em, Entity entity)
    {
        if (!Exists(em, entity))
            return null;

        try
        {
            var types = em.GetComponentTypes(entity, Allocator.Temp);
            try
            {
                var names = new List<string>(types.Length);
                for (int i = 0; i < types.Length; i++)
                {
                    var ct = types[i];
                    int rawIdx = ct.TypeIndex.Value;
                    if (!ComponentNames.TryGetValue(rawIdx, out string? label))
                    {
                        label = ct.GetManagedType()?.FullName ?? ct.ToString();
                        ComponentNames[rawIdx] = label;
                    }

                    names.Add(label);
                }

                return names;
            }
            finally
            {
                if (types.IsCreated)
                    types.Dispose();
            }
        }
        catch
        {
            return null;
        }
    }
}

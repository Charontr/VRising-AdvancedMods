using System;
using System.Collections.Concurrent;
using Il2CppInterop.Runtime;
using ProjectM;
using Stunlock.Core;
using Unity.Entities;

namespace AdvancedAssist.Core;

public static class Worlds
{
    // STATE
    private static World? _cachedServerWorld;
    private static PrefabCollectionSystem? _cachedPrefabSystem;
    private static readonly ConcurrentDictionary<int, string> PrefabNames = new();

    // WORLD_ACCESS
    public static World? Server
    {
        get
        {
            if (_cachedServerWorld is { IsCreated: true })
                return _cachedServerWorld;

            _cachedServerWorld = FindWorld("Server");
            _cachedPrefabSystem = null;
            return _cachedServerWorld;
        }
    }

    public static bool IsServerWorld(World? world)
    {
        return world is { IsCreated: true } && string.Equals(world.Name, "Server", StringComparison.Ordinal);
    }

    public static World? FindWorld(string name)
    {
        var worlds = World.s_AllWorlds;
        if (worlds == null)
            return null;

        for (int i = 0; i < worlds.Count; i++)
        {
            var world = worlds[i];
            if (world is { IsCreated: true } && string.Equals(world.Name, name, StringComparison.Ordinal))
                return world;
        }

        return null;
    }

    public static double GetElapsedTime(World? world)
    {
        if (world is not { IsCreated: true })
            return 0.0;

        try
        {
            return world.Time.ElapsedTime;
        }
        catch
        {
            return 0.0;
        }
    }

    // PREFAB_LOOKUP
    public static string ResolvePrefabName(PrefabGUID guid, World? world = null)
    {
        int hash = guid._Value;
        if (hash == 0)
            return "Empty";

        if (PrefabNames.TryGetValue(hash, out string? cached))
            return cached;

        var targetWorld = world ?? Server;
        if (targetWorld is not { IsCreated: true })
            return $"Prefab_{hash}";

        try
        {
            if (_cachedPrefabSystem == null || _cachedPrefabSystem.WasCollected || !_cachedPrefabSystem.World.IsCreated)
            {
                var sysBase = targetWorld.GetExistingSystemManaged(Il2CppType.Of<PrefabCollectionSystem>());
                _cachedPrefabSystem = sysBase?.TryCast<PrefabCollectionSystem>();
            }

            if (_cachedPrefabSystem != null)
            {
                var lookup = _cachedPrefabSystem._PrefabLookupMap;
                if (lookup.IsCreated && lookup.GuidToEntityMap.IsCreated && lookup.GuidToEntityMap.ContainsKey(guid))
                {
                    string resolved = lookup.GetName(guid);
                    if (!string.IsNullOrEmpty(resolved))
                    {
                        PrefabNames[hash] = resolved;
                        return resolved;
                    }
                }
            }
        }
        catch
        {
        }

        return $"Prefab_{hash}";
    }

    public static void Reset()
    {
        _cachedServerWorld = null;
        _cachedPrefabSystem = null;
        PrefabNames.Clear();
    }
}

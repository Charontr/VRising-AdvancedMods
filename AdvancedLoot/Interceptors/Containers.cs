using System;
using System.Collections.Generic;
using AdvancedLoot.Engine;
using AdvancedLoot.Lexicon;
using AdvancedLoot.Tuning;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedLoot.Interceptors;

// DROP_IN_INVENTORY_ON_SPAWN_HOOK
[HarmonyPatch(typeof(DropInInventoryOnSpawnSystem), nameof(DropInInventoryOnSpawnSystem.OnUpdate))]
public static class Containers
{
    public static ManualLogSource? Log { get; set; }

    private static readonly List<(Entity Entity, bool HadExtraRoll)> PendingChests = new(32);

    [HarmonyPrefix]
    public static void Prefix(DropInInventoryOnSpawnSystem __instance)
    {
        PendingChests.Clear();
        if (Knobs.Instance is { Enabled.Value: false })
            return;

        try
        {
            var world = __instance.World;
            if (!Bridge.IsServerWorld(world))
                return;

            var query = __instance._Query;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            em.CompleteAllTrackedJobs();

            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                bool allowExtraRoll = Knobs.Instance.GoldenExtraNativeRoll.Value;
                for (int i = 0; i < entities.Length; i++)
                {
                    Entity chest = entities[i];
                    bool hadExtra = false;
                    if (allowExtraRoll &&
                        Inspector.IsWorldLootChest(em, world, chest, out string pName) &&
                        Inspector.ClassifyChestTier(em, world, chest, pName) == ChestTier.Golden)
                    {
                        hadExtra = Inspector.TryAppendExtraGoldenDropRoll(em, world, chest);
                    }

                    PendingChests.Add((chest, hadExtra));
                }
            }
            finally
            {
                if (entities.IsCreated)
                    entities.Dispose();
            }
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Phrases.Turkish, Phrases.RuntimeWarn, nameof(Containers), ex.Message));
        }
    }

    [HarmonyPostfix]
    public static void Postfix(DropInInventoryOnSpawnSystem __instance)
    {
        if (PendingChests.Count == 0 || Knobs.Instance is { Enabled.Value: false })
            return;

        try
        {
            var world = __instance.World;
            if (!Bridge.IsServerWorld(world))
                return;

            var em = __instance.EntityManager;
            em.CompleteAllTrackedJobs();

            Regions.EnsureInitialized(em, world);
            Classifier.EnsureInitialized(em, world);
            Rebalancer.EnsurePersistenceLoaded();

            for (int i = 0; i < PendingChests.Count; i++)
            {
                var (chest, hadExtra) = PendingChests[i];
                if (hadExtra)
                    Inspector.RemoveAppendedDropRoll(em, chest);

                Rebalancer.TryRebalanceChest(em, world, chest, false, hadExtra);
            }
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Phrases.Turkish, Phrases.RuntimeWarn, nameof(Containers), ex.Message));
        }
        finally
        {
            PendingChests.Clear();
        }
    }
}

// SERVER_HEARTBEAT_AND_CHUNK_SCAN_HOOK
[HarmonyPatch(typeof(ServerBootstrapSystem), nameof(ServerBootstrapSystem.OnUpdate))]
public static class Pulse
{
    private static bool _catalogLogged;
    private static bool _startupScanLogged;
    private static double _worldSeenAt;
    private static double _lastChunkScanTime;
    private static World? _trackedWorld;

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

            double now = Bridge.GetServerTime();
            if (_trackedWorld != world)
            {
                _trackedWorld = world;
                _worldSeenAt = now;
                _lastChunkScanTime = 0.0;
                _catalogLogged = false;
                _startupScanLogged = false;
            }

            Rebalancer.FlushIfDirty();

            if (now - _worldSeenAt < 4.0 || now - _lastChunkScanTime < 2.5)
                return;

            _lastChunkScanTime = now;

            var em = __instance.EntityManager;
            Regions.EnsureInitialized(em, world);
            Classifier.EnsureInitialized(em, world);
            Rebalancer.EnsurePersistenceLoaded();

            if (!Classifier.IsReady)
                return;

            if (!_catalogLogged)
            {
                _catalogLogged = true;
                Containers.Log?.LogInfo(string.Format(Phrases.Turkish, Phrases.CatalogReady, Classifier.TotalClassified, Regions.PolygonCount));
            }

            if (Knobs.Instance.ScanExistingOnStartup.Value)
            {
                int count = Rebalancer.ScanActiveWorldChests(em, world);
                if (!_startupScanLogged && count > 0)
                {
                    _startupScanLogged = true;
                    Containers.Log?.LogInfo(string.Format(Phrases.Turkish, Phrases.StartupScanComplete, count));
                }
            }
        }
        catch (Exception ex)
        {
            Containers.Log?.LogWarning(string.Format(Phrases.Turkish, Phrases.RuntimeWarn, nameof(Pulse), ex.Message));
        }
    }

    public static void Reset()
    {
        _trackedWorld = null;
        _catalogLogged = false;
        _startupScanLogged = false;
        _lastChunkScanTime = 0.0;
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using AdvancedLoot.Tuning;
using ProjectM;
using ProjectM.Shared;
using ProjectM.Terrain;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedLoot.Engine;

public static partial class Rebalancer
{
    // STATE
    private const int MaxChestsPerScanTick = 6;
    private static readonly HashSet<string> ProcessedKeys = new(StringComparer.Ordinal);
    private static readonly HashSet<long> ProcessedRuntimeEntities = new();
    private static readonly HashSet<long> RejectedRuntimeEntities = new();
    private static readonly System.Random Rng = new();
    private static World? _queryWorld;
    private static EntityQuery _activeChestQuery;
    private static EntityQuery _invEventQuery;
    private static bool _queryReady;
    private static bool _loadedFromDisk;
    private static bool _dirty;
    private static int _flushBusy;
    private static double _lastFlushTime;

    public static int ProcessedCount => ProcessedKeys.Count;

    // PERSISTENCE
    public static void EnsurePersistenceLoaded()
    {
        if (_loadedFromDisk) return;
        _loadedFromDisk = true;
        try
        {
            string path = GetStateFilePath();
            if (!File.Exists(path)) return;
            var list = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(path, Encoding.UTF8));
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
                if (!string.IsNullOrEmpty(list[i]))
                    ProcessedKeys.Add(list[i]);
        }
        catch { }
    }

    public static void FlushIfDirty(bool force = false)
    {
        if (!_dirty) return;
        double now = Bridge.GetServerTime();
        if (!force && now - _lastFlushTime < 5.0) return;

        _lastFlushTime = now;
        _dirty = false;
        string path = GetStateFilePath();
        var snapshot = new List<string>(ProcessedKeys);

        if (force)
        {
            try { File.WriteAllText(path, JsonSerializer.Serialize(snapshot), Encoding.UTF8); }
            catch { }
            return;
        }

        if (Interlocked.CompareExchange(ref _flushBusy, 1, 0) != 0)
            return;

        ThreadPool.UnsafeQueueUserWorkItem(_ =>
        {
            try { File.WriteAllText(path, JsonSerializer.Serialize(snapshot), Encoding.UTF8); }
            catch { }
            finally { Interlocked.Exchange(ref _flushBusy, 0); }
        }, null);
    }

    private static string GetStateFilePath() => Path.Combine(Knobs.Instance.DataDirectory, "processed_chests.json");

    // REBALANCE_PIPELINE
    public static bool TryRebalanceChest(EntityManager em, World world, Entity chestEntity, bool isChunkScan, bool hadExtraNativeRoll = false)
    {
        long packed = ((long)chestEntity.Index << 32) | (uint)chestEntity.Version;
        if (ProcessedRuntimeEntities.Contains(packed) || RejectedRuntimeEntities.Contains(packed))
            return false;

        if (!Classifier.IsReady)
            return false;

        EnsureQuery(em, world);

        if (isChunkScan && Bridge.Has<DropInInventoryOnSpawn>(em, chestEntity))
            return false;

        if (!Inspector.IsWorldLootChest(em, world, chestEntity, out string prefabName))
        {
            RejectedRuntimeEntities.Add(packed);
            return false;
        }

        if (!Bridge.TryReadPosition(em, chestEntity, out float3 pos))
            return false;

        PrefabGUID chestGuid = Bridge.ReadPrefabGuid(em, chestEntity);
        string posKey = BuildPositionKey(chestGuid._Value, pos);
        if (isChunkScan && ProcessedKeys.Contains(posKey))
        {
            ProcessedRuntimeEntities.Add(packed);
            return false;
        }

        Entity invEntity = Inspector.ResolveInventoryEntity(em, chestEntity);
        if (!Inspector.TryGetSlotCounts(em, invEntity, out int occupied, out int totalSlots))
            return false;

        var gds = Bridge.GetGameDataSystem(world);
        if (gds == null || !gds.ItemHashLookupMap.IsCreated)
            return false;

        if (isChunkScan)
            em.CompleteAllTrackedJobs();

        int regionTier = Regions.ResolveChestTierLevel(em, world, chestEntity, pos, out _);
        ChestTier chestTier = Inspector.ClassifyChestTier(em, world, chestEntity, prefabName);
        int smartTier = Context.ResolveSmartTier(em, world, pos, regionTier, chestTier != ChestTier.Standard, out _);
        var bucket = Classifier.GetBucket(smartTier);

        bool shouldStrip = (chestTier == ChestTier.Golden && Knobs.Instance.StripTrashFromGolden.Value) ||
                           (chestTier != ChestTier.Standard && regionTier >= 2 && Knobs.Instance.StripTrashFromHighTiers.Value);

        int trashCount = CountInventoryTrash(em, world, invEntity, smartTier, out int nonTrashCount);
        int freeAfterStrip = Math.Max(0, totalSlots - (occupied - (shouldStrip ? trashCount : 0)));

        Context.TrySamplePlayerGearLevel(em, world, pos, out _, out ulong nearPid, out _);
        Nexus.GetPlayerLootBoost(nearPid, out float rareBoost, out float stackScale);

        var settings = AddItemSettings.Create(em, gds.ItemHashLookupMap, false, default, default, false, false, false, default);
        if (chestTier == ChestTier.Standard)
            PopulateStandardChest(settings, chestEntity, bucket, nonTrashCount, freeAfterStrip, rareBoost, stackScale);
        else if (chestTier == ChestTier.Reinforced)
            PopulateReinforcedChest(settings, chestEntity, bucket, freeAfterStrip, rareBoost, stackScale);
        else
            PopulateGoldenChest(settings, chestEntity, bucket, smartTier, freeAfterStrip, hadExtraNativeRoll, rareBoost, stackScale);

        if (shouldStrip && trashCount > 0)
            RemoveTrashKeepingAtLeastOneItem(em, world, chestEntity, invEntity, smartTier);

        SuppressPrematureInventoryEvents(em, chestEntity, invEntity);

        ProcessedRuntimeEntities.Add(packed);
        if (ProcessedKeys.Add(posKey))
            _dirty = true;

        return true;
    }

    private static int CountInventoryTrash(EntityManager em, World world, Entity invEntity, int smartTier, out int nonTrashCount)
    {
        nonTrashCount = 0;
        int trash = 0;
        try
        {
            var buf = em.GetBuffer<InventoryBuffer>(invEntity);
            for (int s = 0; s < buf.Length; s++)
            {
                var entry = buf[s];
                if (entry.Amount <= 0 || entry.ItemType._Value == 0)
                    continue;

                if (Classifier.IsTrashItem(entry.ItemType, world) || Context.IsObsoleteFillerItem(entry.ItemType, world, smartTier))
                    trash++;
                else
                    nonTrashCount++;
            }
        }
        catch { }

        return trash;
    }

    private static void RemoveTrashKeepingAtLeastOneItem(EntityManager em, World world, Entity chestEntity, Entity invEntity, int smartTier)
    {
        try
        {
            var toRemove = new List<(int Slot, PrefabGUID Guid, int Amount)>(8);
            int totalOccupied = 0;
            var buf = em.GetBuffer<InventoryBuffer>(invEntity);
            for (int s = 0; s < buf.Length; s++)
            {
                var entry = buf[s];
                if (entry.Amount <= 0 || entry.ItemType._Value == 0)
                    continue;

                totalOccupied++;
                if (Classifier.IsTrashItem(entry.ItemType, world) || Context.IsObsoleteFillerItem(entry.ItemType, world, smartTier))
                    toRemove.Add((s, entry.ItemType, entry.Amount));
            }

            int removable = Math.Min(toRemove.Count, Math.Max(0, totalOccupied - 1));
            for (int i = removable - 1; i >= 0; i--)
            {
                var rem = toRemove[i];
                if (!InventoryUtilitiesServer.TryRemoveItemAtIndex(em, chestEntity, rem.Guid, rem.Amount, rem.Slot, true))
                    InventoryUtilitiesServer.TryRemoveItemFromInventories(em, chestEntity, rem.Guid, rem.Amount);
            }
        }
        catch { }
    }

    private static void SuppressPrematureInventoryEvents(EntityManager em, Entity chestEntity, Entity invEntity)
    {
        try
        {
            if (_queryReady && !_invEventQuery.IsEmptyIgnoreFilter)
            {
                var evs = _invEventQuery.ToEntityArray(Allocator.Temp);
                try
                {
                    for (int i = 0; i < evs.Length; i++)
                    {
                        Entity e = evs[i];
                        if (Bridge.TryRead<InventoryChangedEvent>(em, e, out var ev) &&
                            (ev.InventoryEntity == invEntity || ev.InventoryEntity == chestEntity))
                        {
                            em.DestroyEntity(e);
                        }
                    }
                }
                finally
                {
                    if (evs.IsCreated)
                        evs.Dispose();
                }
            }

            if (Bridge.TryRead<DestroyAfterTimeOnInventoryChange>(em, chestEntity, out var datic) && datic.Triggered)
            {
                datic.Triggered = false;
                Bridge.TryWrite(em, chestEntity, in datic);
            }
        }
        catch { }
    }

    private static string BuildPositionKey(int prefabHash, float3 pos) =>
        $"{prefabHash}:{(int)MathF.Round(pos.x * 0.5f)}:{(int)MathF.Round(pos.z * 0.5f)}";

    // CHUNK_SCAN
    public static int ScanActiveWorldChests(EntityManager em, World world)
    {
        EnsureQuery(em, world);
        if (_activeChestQuery.IsEmptyIgnoreFilter)
            return 0;

        int rebalanced = 0;
        var entities = _activeChestQuery.ToEntityArray(Allocator.Temp);
        try
        {
            for (int i = 0; i < entities.Length && rebalanced < MaxChestsPerScanTick; i++)
                if (TryRebalanceChest(em, world, entities[i], true, false))
                    rebalanced++;
        }
        finally
        {
            if (entities.IsCreated)
                entities.Dispose();
        }

        if (rebalanced > 0)
            FlushIfDirty();

        return rebalanced;
    }

    private static void EnsureQuery(EntityManager em, World world)
    {
        if (_queryReady && _queryWorld == world)
            return;

        if (_queryReady && _queryWorld != null && _queryWorld != world)
        {
            try { _activeChestQuery.Dispose(); } catch { }
            try { _invEventQuery.Dispose(); } catch { }
            _queryReady = false;
        }

        _activeChestQuery = Bridge.CreateQuery<InventoryInstanceElement, DropTableBuffer>(em);
        _invEventQuery = Bridge.CreateQuery<InventoryChangedEvent>(em);
        _queryWorld = world;
        _queryReady = true;
    }

    public static void Reset()
    {
        FlushIfDirty(true);
        ProcessedRuntimeEntities.Clear();
        RejectedRuntimeEntities.Clear();
        if (_queryReady)
        {
            try { _activeChestQuery.Dispose(); } catch { }
            try { _invEventQuery.Dispose(); } catch { }
            _queryReady = false;
        }

        _queryWorld = null;
    }
}

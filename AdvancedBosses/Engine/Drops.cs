using System;
using System.Collections.Generic;
using AdvancedBosses.Lexicon;
using BepInEx.Logging;
using ProjectM;
using ProjectM.Shared;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedBosses.Engine;

public readonly record struct DropChoice(PrefabGUID Guid, int MinQty, int MaxQty);

public sealed class DropTierPool
{
    public List<DropChoice> Materials { get; } = new(32);
    public List<DropChoice> Coins { get; } = new(8);
    public List<DropChoice> Gems { get; } = new(16);
    public List<DropChoice> Research { get; } = new(8);
    public List<DropChoice> Potions { get; } = new(24);
    public List<DropChoice> BloodEssence { get; } = new(8);
    public List<DropChoice> Equipment { get; } = new(64);
    public List<DropChoice> Shattered { get; } = new(32);
    public List<DropChoice> Jewels { get; } = new(32);
}

public static class Drops
{
    // STATE
    private static readonly DropTierPool[] Pools = { new(), new(), new(), new(), new() };
    private static readonly System.Random Rng = new();
    private static World? _builtWorld;
    private static int _totalEntries;

    public static ManualLogSource? Log { get; set; }
    public static bool IsReady => _totalEntries > 0;

    // INITIALIZATION
    public static void EnsureInitialized(EntityManager em, World world)
    {
        if (_builtWorld == world && _totalEntries > 0)
            return;

        var ps = Bridge.GetPrefabSystem(world);
        var gds = Bridge.GetGameDataSystem(world);
        if (ps == null || gds == null || !gds.ItemHashLookupMap.IsCreated || !ps._PrefabLookupMap.IsCreated || !ps._PrefabLookupMap.GuidToEntityMap.IsCreated)
            return;

        if (ps._PrefabLookupMap.GuidToEntityMap.Count() < 100)
            return;

        for (int t = 0; t < Pools.Length; t++)
        {
            Pools[t].Materials.Clear();
            Pools[t].Coins.Clear();
            Pools[t].Gems.Clear();
            Pools[t].Research.Clear();
            Pools[t].Potions.Clear();
            Pools[t].BloodEssence.Clear();
            Pools[t].Equipment.Clear();
            Pools[t].Shattered.Clear();
            Pools[t].Jewels.Clear();
        }

        _totalEntries = 0;
        _builtWorld = world;

        var itemMap = gds.ItemHashLookupMap;
        var kv = ps._PrefabLookupMap.GuidToEntityMap.GetKeyValueArrays(Allocator.Temp);
        try
        {
            int count = kv.Length;
            for (int i = 0; i < count; i++)
            {
                PrefabGUID guid = kv.Keys[i];
                Entity prefab = kv.Values[i];
                if (guid._Value == 0 || !itemMap.TryGetValue(guid, out var data))
                    continue;

                string name = ps._PrefabLookupMap.GetName(guid);
                if (string.IsNullOrEmpty(name) || IsExcluded(name, data))
                    continue;

                Classify(em, guid, prefab, name.ToUpperInvariant(), data);
            }
        }
        finally
        {
            if (kv.Keys.IsCreated)
                kv.Dispose();
        }

        if (_totalEntries > 0)
            Log?.LogInfo(string.Format(Phrases.Turkish, Phrases.DropPoolReady, _totalEntries));
    }

    private static bool IsExcluded(string name, in ItemData data)
    {
        if (data.SoulBound || data.BloodBound || !data.CanBeDropped)
            return true;

        if (data.ItemType is ItemType.ItemBuilding or ItemType.Memory or ItemType.Tech or ItemType.VBloodEssence or ItemType.OrbOfKnowledge or ItemType.Bag or ItemType.Saddle)
            return true;

        if ((data.ItemCategory & (ItemCategory.Relic | ItemCategory.SoulBound | ItemCategory.BloodBound | ItemCategory.Fish)) != 0)
            return true;

        string u = name.ToUpperInvariant();
        return u.Contains("DEBUG") || u.Contains("TEST") || u.Contains("ADMIN") || u.Contains("TEMPLATE") ||
               u.Contains("COSMETIC") || u.Contains("SOULSHARD") || u.Contains("FISHINGPOLE") ||
               u.Contains("BLOODPOTION") || u.Contains("BLOODMERLOT") || u.Contains("EMPTY") || u.Contains("DLC") ||
               u.Contains("UNIQUE") || u.Contains("LEGENDARY") || u.Contains("EAT_RAT");
    }

    private static void Classify(EntityManager em, PrefabGUID guid, Entity prefab, string u, in ItemData data)
    {
        if (u.Contains("BLOODESSENCE"))
        {
            if (u.Contains("PRIMAL")) Add(4, p => p.BloodEssence, guid, 1, 2);
            else if (u.Contains("GREATER"))
            {
                Add(2, p => p.BloodEssence, guid, 1, 2);
                Add(3, p => p.BloodEssence, guid, 2, 4);
                Add(4, p => p.BloodEssence, guid, 3, 5);
            }
            else
            {
                Add(1, p => p.BloodEssence, guid, 40, 80);
            }
            return;
        }

        if (u.Contains("RESEARCH_PAPER")) { Add(1, p => p.Research, guid, 4, 8); return; }
        if (u.Contains("RESEARCH_SCROLL")) { Add(2, p => p.Research, guid, 4, 7); return; }
        if (u.Contains("RESEARCH_SCHEMATIC"))
        {
            Add(3, p => p.Research, guid, 3, 6);
            Add(4, p => p.Research, guid, 4, 7);
            return;
        }

        if (u.Contains("COIN_COPPER")) { Add(1, p => p.Coins, guid, 14, 30); return; }
        if (u.Contains("COIN_SILVER"))
        {
            Add(2, p => p.Coins, guid, 12, 26);
            Add(3, p => p.Coins, guid, 18, 34);
            return;
        }
        if (u.Contains("COIN_GOLD") || u.Contains("COIN_ROYAL")) { Add(4, p => p.Coins, guid, 8, 18); return; }

        if (data.ItemType == ItemType.Jewel || u.Contains("ITEM_JEWEL_"))
        {
            if (u.Contains("T01")) Add(1, p => p.Jewels, guid, 1, 1);
            else if (u.Contains("T02")) Add(2, p => p.Jewels, guid, 1, 1);
            else if (u.Contains("T03"))
            {
                Add(3, p => p.Jewels, guid, 1, 1);
                Add(4, p => p.Jewels, guid, 1, 1);
            }
            else if (u.Contains("T04")) Add(4, p => p.Jewels, guid, 1, 1);
            return;
        }

        if (u.Contains("_GEM_") || (data.ItemCategory & ItemCategory.Gem) != 0)
        {
            if (u.Contains("T01") || u.Contains("CRUDE")) Add(1, p => p.Gems, guid, 1, 2);
            else if (u.Contains("T02") || u.Contains("REGULAR")) Add(2, p => p.Gems, guid, 1, 2);
            else if (u.Contains("T03") || u.Contains("FLAWLESS"))
            {
                Add(3, p => p.Gems, guid, 1, 2);
                Add(4, p => p.Gems, guid, 1, 2);
            }
            return;
        }

        if (u.Contains("ITEM_INGREDIENT_"))
        {
            if (u.Contains("COPPERINGOT") || u.Contains("INGREDIENT_LEATHER") || u.Contains("COARSETHREAD") || u.Contains("WHETSTONE"))
                Add(1, p => p.Materials, guid, 4, 10);
            else if (u.Contains("IRONINGOT") || u.Contains("WOOLTHREAD") || u.Contains("INGREDIENT_GLASS") || u.Contains("SCOURGESTONE"))
                Add(2, p => p.Materials, guid, 4, 9);
            else if (u.Contains("DARKSILVER") || u.Contains("RADIUMALLOY") || u.Contains("SPECTRALDUST") || u.Contains("GHOSTYARN"))
                Add(3, p => p.Materials, guid, 3, 7);
            else if (u.Contains("GOLDINGOT") || u.Contains("POWERCORE") || u.Contains("ONYXTEAR") || u.Contains("IMPERIALTHREAD"))
                Add(4, p => p.Materials, guid, 2, 5);
            return;
        }

        if (data.ItemType == ItemType.Consumable && (u.Contains("POTION") || u.Contains("BREW") || u.Contains("ELIXIR") || u.Contains("SALVE")))
        {
            int tier = u.Contains("ELIXIR") || u.Contains("HOLY") ? 4 : u.Contains("WITCH") || u.Contains("RAGE") ? 3 : u.Contains("BREW") ? 2 : 1;
            Add(tier, p => p.Potions, guid, 1, 2);
            return;
        }

        if (data.ItemType == ItemType.Equippable && Bridge.Exists(em, prefab) && Bridge.TryRead<EquippableData>(em, prefab, out var eq))
        {
            if (eq.EquipmentType is EquipmentType.None or EquipmentType.Bag or EquipmentType.CosmeticChest or
                EquipmentType.CosmeticCloak or EquipmentType.CosmeticFootgear or EquipmentType.CosmeticGloves or EquipmentType.CosmeticLegs)
            {
                return;
            }

            if (Bridge.Has<ShatteredItem>(em, prefab) || u.Contains("SHATTERED"))
            {
                if (u.Contains("T01") || u.Contains("T02")) Add(3, p => p.Shattered, guid, 1, 1);
                if (u.Contains("T02") || u.Contains("T03")) Add(4, p => p.Shattered, guid, 1, 1);
                return;
            }

            int tier = u.Contains("SANGUINE") || u.Contains("SHADOWMOON") || u.Contains("T08") ? 4
                : u.Contains("DARKSILVER") || u.Contains("DAWNTHORN") || u.Contains("T06") || u.Contains("T07") ? 3
                : u.Contains("IRON") || u.Contains("HOLLOWFANG") || u.Contains("T04") || u.Contains("T05") ? 2
                : u.Contains("COPPER") || u.Contains("NIGHTSTALKER") || u.Contains("T02") || u.Contains("T03") ? 1 : 0;

            if (tier is >= 1 and <= 4)
                Add(tier, p => p.Equipment, guid, 1, 1);
        }
    }

    // NATIVE_GROUND_DROPS
    public static void DropVBloodLoot(EntityManager em, float3 deathPos, int unitLevel)
    {
        if (!IsReady)
            return;

        int tier = LevelToTier(unitLevel);
        var pool = Pools[tier];

        SpawnRandomFrom(em, deathPos, Roll(0.65f) ? pool.Materials : (Roll(0.55f) ? pool.Coins : pool.Gems));

        if (Roll(0.60f))
        {
            if (pool.Equipment.Count > 0 && Roll(0.45f))
                SpawnRandomFrom(em, deathPos, pool.Equipment);
            else if (pool.Gems.Count > 0 && Roll(0.55f))
                SpawnRandomFrom(em, deathPos, pool.Gems);
            else
                SpawnRandomFrom(em, deathPos, pool.Research);
        }

        if (Roll(0.35f))
        {
            SpawnRandomFrom(em, deathPos, pool.Potions);
            SpawnRandomFrom(em, deathPos, pool.BloodEssence);
        }
    }

    public static void DropMiniBossLoot(EntityManager em, float3 deathPos, int unitLevel)
    {
        if (!IsReady)
            return;

        int tier = LevelToTier(unitLevel);
        var pool = Pools[tier];

        double pick = NextDouble();
        if (pick < 0.50) SpawnRandomFrom(em, deathPos, pool.Materials);
        else if (pick < 0.80) SpawnRandomFrom(em, deathPos, pool.Coins);
        else SpawnRandomFrom(em, deathPos, pool.Potions);

        if (Roll(0.32f))
        {
            if (pool.Equipment.Count > 0 && Roll(0.45f))
                SpawnRandomFrom(em, deathPos, pool.Equipment);
            else if (pool.Gems.Count > 0 && Roll(0.50f))
                SpawnRandomFrom(em, deathPos, pool.Gems);
            else
                SpawnRandomFrom(em, deathPos, pool.Research);
        }
    }

    public static void DropNemesisLoot(EntityManager em, float3 deathPos, int unitLevel, int rank)
    {
        if (!IsReady)
            return;

        int tier = LevelToTier(unitLevel);
        var pool = Pools[tier];
        int clampedRank = Math.Clamp(rank, 1, 3);

        SpawnRandomFrom(em, deathPos, pool.Materials);
        SpawnRandomFrom(em, deathPos, pool.Coins);
        SpawnRandomFrom(em, deathPos, pool.BloodEssence);

        SpawnRandomFrom(em, deathPos, Roll(0.55f) ? pool.Gems : pool.Research);

        if (clampedRank >= 2 || Roll(0.50f))
            SpawnRandomFrom(em, deathPos, pool.Equipment.Count > 0 && Roll(0.60f) ? pool.Equipment : pool.Potions);

        if (clampedRank >= 3)
            SpawnRandomFrom(em, deathPos, pool.Gems.Count > 0 ? pool.Gems : pool.Materials);
    }

    private static void SpawnRandomFrom(EntityManager em, float3 pos, List<DropChoice> list)
    {
        if (list.Count == 0)
            return;

        DropChoice item;
        int qty;
        lock (Rng)
        {
            item = list[Rng.Next(list.Count)];
            qty = item.MinQty >= item.MaxQty ? item.MinQty : Rng.Next(item.MinQty, item.MaxQty + 1);
        }

        try
        {
            Entity dropEv = em.CreateEntity();
            var drop = new DropItemAroundPosition
            {
                Position = pos,
                ItemHash = item.Guid,
                Amount = Math.Max(1, qty),
                DontMerge = false
            };
            Bridge.AddOrWrite(em, dropEv, in drop);
        }
        catch
        {
        }
    }

    private static int LevelToTier(int level)
    {
        if (level >= 74) return 4;
        if (level >= 58) return 3;
        if (level >= 38) return 2;
        return 1;
    }

    private static void Add(int tier, Func<DropTierPool, List<DropChoice>> selector, PrefabGUID guid, int minQty, int maxQty)
    {
        selector(Pools[tier]).Add(new DropChoice(guid, minQty, maxQty));
        _totalEntries++;
    }

    private static bool Roll(float chance)
    {
        lock (Rng)
        {
            return Rng.NextDouble() < chance;
        }
    }

    private static double NextDouble()
    {
        lock (Rng)
        {
            return Rng.NextDouble();
        }
    }

    public static void Reset()
    {
        for (int t = 0; t < Pools.Length; t++)
        {
            Pools[t].Materials.Clear();
            Pools[t].Coins.Clear();
            Pools[t].Gems.Clear();
            Pools[t].Research.Clear();
            Pools[t].Potions.Clear();
            Pools[t].BloodEssence.Clear();
            Pools[t].Equipment.Clear();
            Pools[t].Shattered.Clear();
            Pools[t].Jewels.Clear();
        }

        _totalEntries = 0;
        _builtWorld = null;
    }
}

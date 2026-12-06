using System;
using System.Collections.Generic;
using ProjectM;
using ProjectM.Shared;
using Stunlock.Core;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedLoot.Engine;

public readonly record struct LootEntry(PrefabGUID Guid, string PrefabName, int MinQty, int MaxQty);

public sealed class TierBucket
{
    public List<LootEntry> Materials { get; } = new(32);
    public List<LootEntry> Research { get; } = new(8);
    public List<LootEntry> Coins { get; } = new(8);
    public List<LootEntry> Gems { get; } = new(16);
    public List<LootEntry> Potions { get; } = new(24);
    public List<LootEntry> Equipment { get; } = new(64);
    public List<LootEntry> Shattered { get; } = new(32);
    public List<LootEntry> Jewels { get; } = new(32);
    public List<LootEntry> Legendaries { get; } = new(16);
}

public static class Classifier
{
    // STATE
    private static readonly TierBucket[] Buckets = { new(), new(), new(), new(), new() };
    private static readonly HashSet<int> TrashGuids = new();
    private static World? _builtWorld;
    private static int _totalClassified;

    public static bool IsReady => _totalClassified > 0;
    public static int TotalClassified => _totalClassified;

    public static TierBucket GetBucket(int tier) => Buckets[Math.Clamp(tier, 1, 4)];

    public static bool IsTrashItem(PrefabGUID guid, World world)
    {
        if (TrashGuids.Contains(guid._Value))
            return true;

        string name = Bridge.ResolvePrefabName(guid, world);
        return IsTrashName(name);
    }

    // BUILD_CATALOG
    public static void EnsureInitialized(EntityManager em, World world)
    {
        if (_builtWorld == world && _totalClassified > 0)
            return;

        var ps = Bridge.GetPrefabSystem(world);
        var gds = Bridge.GetGameDataSystem(world);
        if (ps == null || gds == null || !gds.ItemHashLookupMap.IsCreated || !ps._PrefabLookupMap.IsCreated || !ps._PrefabLookupMap.GuidToEntityMap.IsCreated)
            return;

        if (ps._PrefabLookupMap.GuidToEntityMap.Count() < 100)
            return;

        for (int t = 0; t < Buckets.Length; t++)
        {
            Buckets[t].Materials.Clear();
            Buckets[t].Research.Clear();
            Buckets[t].Coins.Clear();
            Buckets[t].Gems.Clear();
            Buckets[t].Potions.Clear();
            Buckets[t].Equipment.Clear();
            Buckets[t].Shattered.Clear();
            Buckets[t].Jewels.Clear();
            Buckets[t].Legendaries.Clear();
        }

        TrashGuids.Clear();
        _totalClassified = 0;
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
                if (guid._Value == 0 || !itemMap.TryGetValue(guid, out var itemData))
                    continue;

                string name = ps._PrefabLookupMap.GetName(guid);
                if (string.IsNullOrEmpty(name))
                    continue;

                if (IsTrashName(name))
                {
                    TrashGuids.Add(guid._Value);
                    continue;
                }

                if (IsExcludedItem(name, itemData))
                    continue;

                ClassifyItem(em, guid, prefab, name, itemData);
            }
        }
        finally
        {
            if (kv.Keys.IsCreated)
                kv.Dispose();
        }
    }

    private static bool IsTrashName(string name)
    {
        if (string.IsNullOrEmpty(name))
            return false;

        string u = name.ToUpperInvariant();
        return u.Contains("PLANTFIBER") ||
               u.Contains("WOOD_STANDARD") ||
               u.Contains("SAWDUST") ||
               u.Contains("MINERAL_STONE") ||
               u.Contains("ROUGHSTONE") ||
               u.Contains("INGREDIENT_BONE") ||
               u.Contains("EAT_RAT") ||
               u.Contains("ROTTEN");
    }

    private static bool IsExcludedItem(string name, in ItemData data)
    {
        if (data.SoulBound || data.BloodBound || !data.CanBeDropped)
            return true;

        if (data.ItemType is ItemType.ItemBuilding or ItemType.Memory or ItemType.Tech or ItemType.VBloodEssence or ItemType.OrbOfKnowledge or ItemType.Bag or ItemType.Saddle)
            return true;

        if ((data.ItemCategory & (ItemCategory.Relic | ItemCategory.SoulBound | ItemCategory.BloodBound | ItemCategory.Fish)) != 0)
            return true;

        string u = name.ToUpperInvariant();
        return u.Contains("DEBUG") ||
               u.Contains("TEST") ||
               u.Contains("ADMIN") ||
               u.Contains("TEMPLATE") ||
               u.Contains("COSMETIC") ||
               u.Contains("SOULSHARD") ||
               u.Contains("FISHINGPOLE") ||
               u.Contains("BLOODPOTION") ||
               u.Contains("BLOODMERLOT") ||
               u.Contains("EMPTY") ||
               u.Contains("DLC") ||
               u.Contains("QUEST") ||
               u.Contains("KEY_");
    }

    private static void ClassifyItem(EntityManager em, PrefabGUID guid, Entity prefab, string name, in ItemData data)
    {
        string u = name.ToUpperInvariant();

        if (u.Contains("RESEARCH_PAPER"))
        {
            AddEntry(1, b => b.Research, guid, name, 4, 8);
            return;
        }

        if (u.Contains("RESEARCH_SCROLL"))
        {
            AddEntry(2, b => b.Research, guid, name, 4, 7);
            return;
        }

        if (u.Contains("RESEARCH_SCHEMATIC"))
        {
            AddEntry(3, b => b.Research, guid, name, 3, 6);
            AddEntry(4, b => b.Research, guid, name, 4, 7);
            return;
        }

        if (u.Contains("COIN_COPPER"))
        {
            AddEntry(1, b => b.Coins, guid, name, 12, 28);
            return;
        }

        if (u.Contains("COIN_SILVER"))
        {
            AddEntry(2, b => b.Coins, guid, name, 10, 24);
            AddEntry(3, b => b.Coins, guid, name, 16, 32);
            return;
        }

        if (u.Contains("COIN_GOLD") || u.Contains("COIN_ROYAL"))
        {
            AddEntry(4, b => b.Coins, guid, name, 8, 18);
            return;
        }

        if (data.ItemType == ItemType.Jewel || u.Contains("ITEM_JEWEL_"))
        {
            if (u.Contains("T01")) AddEntry(1, b => b.Jewels, guid, name, 1, 1);
            else if (u.Contains("T02")) AddEntry(2, b => b.Jewels, guid, name, 1, 1);
            else if (u.Contains("T03"))
            {
                AddEntry(3, b => b.Jewels, guid, name, 1, 1);
                AddEntry(4, b => b.Jewels, guid, name, 1, 1);
            }
            else if (u.Contains("T04")) AddEntry(4, b => b.Jewels, guid, name, 1, 1);
            return;
        }

        if (u.Contains("_GEM_") || (data.ItemCategory & ItemCategory.Gem) != 0)
        {
            if (u.Contains("T01") || u.Contains("CRUDE")) AddEntry(1, b => b.Gems, guid, name, 1, 2);
            else if (u.Contains("T02") || u.Contains("REGULAR")) AddEntry(2, b => b.Gems, guid, name, 1, 2);
            else if (u.Contains("T03") || u.Contains("FLAWLESS"))
            {
                AddEntry(3, b => b.Gems, guid, name, 1, 2);
                AddEntry(4, b => b.Gems, guid, name, 1, 2);
            }
            return;
        }

        if (TryClassifyMaterial(guid, name, u))
            return;

        if (data.ItemType == ItemType.Consumable && (u.Contains("POTION") || u.Contains("BREW") || u.Contains("ELIXIR") || u.Contains("SALVE")))
        {
            int tier = u.Contains("ELIXIR") || u.Contains("HOLY") || u.Contains("PURE") ? 4
                : u.Contains("WITCH") || u.Contains("RAGE") || u.Contains("GREATER") || u.Contains("T03") ? 3
                : u.Contains("BREW") || u.Contains("T02") ? 2 : 1;
            AddEntry(tier, b => b.Potions, guid, name, 1, 2);
            return;
        }

        if (data.ItemType == ItemType.Equippable && Bridge.Exists(em, prefab) && Bridge.TryRead<EquippableData>(em, prefab, out var eq))
            ClassifyEquipment(em, guid, prefab, name, u, eq);
    }

    private static bool TryClassifyMaterial(PrefabGUID guid, string name, string u)
    {
        if (!u.Contains("ITEM_INGREDIENT_"))
            return false;

        if (u.Contains("COPPERINGOT") || u.Contains("WHETSTONE") || u.Contains("INGREDIENT_LEATHER") ||
            u.Contains("COARSETHREAD") || u.Contains("STONEBRICK") || u.Contains("INGREDIENT_PLANK") ||
            u.Contains("SULFUR") || u.Contains("GRAVEDUST"))
        {
            AddEntry(1, b => b.Materials, guid, name, 4, 10);
            return true;
        }

        if (u.Contains("IRONINGOT") || u.Contains("SCOURGESTONE") || u.Contains("WOOLTHREAD") ||
            u.Contains("COTTONYARN") || u.Contains("INGREDIENT_GLASS") || u.Contains("REINFORCEDPLANK") ||
            u.Contains("THICKLEATHER") || u.Contains("QUARTZ"))
        {
            AddEntry(2, b => b.Materials, guid, name, 4, 9);
            return true;
        }

        if (u.Contains("DARKSILVER") || u.Contains("RADIUMALLOY") || u.Contains("SPECTRALDUST") ||
            u.Contains("GHOSTYARN") || u.Contains("GHOSTCRYSTAL") || u.Contains("TECHSCRAP") ||
            u.Contains("SILK") || u.Contains("PRISTINELEATHER") || u.Contains("MUTANTGREASE"))
        {
            AddEntry(3, b => b.Materials, guid, name, 3, 7);
            return true;
        }

        if (u.Contains("GOLDINGOT") || u.Contains("POWERCORE") || u.Contains("ONYXTEAR") ||
            u.Contains("IMPERIALTHREAD") || u.Contains("BATLEATHER") || u.Contains("STYGIANSHARD") ||
            u.Contains("BATTERYCHARGED") || u.Contains("GOLDJEWELRY"))
        {
            AddEntry(4, b => b.Materials, guid, name, 2, 5);
            return true;
        }

        return false;
    }

    private static void ClassifyEquipment(EntityManager em, PrefabGUID guid, Entity prefab, string name, string u, in EquippableData eq)
    {
        if (eq.EquipmentType is EquipmentType.None or EquipmentType.Bag or EquipmentType.CosmeticChest or
            EquipmentType.CosmeticCloak or EquipmentType.CosmeticFootgear or EquipmentType.CosmeticGloves or EquipmentType.CosmeticLegs)
        {
            return;
        }

        bool shattered = Bridge.Has<ShatteredItem>(em, prefab) || u.Contains("SHATTERED");
        bool uniqueLeg = u.Contains("UNIQUE") || u.Contains("LEGENDARY") || Bridge.Has<LegendaryItemInstance>(em, prefab);

        if (uniqueLeg)
        {
            if (shattered)
                AddEntry(4, b => b.Legendaries, guid, name, 1, 1);
            return;
        }

        if (shattered)
        {
            if (u.Contains("T01") || u.Contains("T02"))
                AddEntry(3, b => b.Shattered, guid, name, 1, 1);
            if (u.Contains("T02") || u.Contains("T03"))
                AddEntry(4, b => b.Shattered, guid, name, 1, 1);
            return;
        }

        int tier = ResolveEquipmentTier(u);
        if (tier is >= 1 and <= 4)
            AddEntry(tier, b => b.Equipment, guid, name, 1, 1);
    }

    private static int ResolveEquipmentTier(string u)
    {
        if (u.Contains("SANGUINE") || u.Contains("DRACULA") || u.Contains("SHADOWMOON") || u.Contains("BLOODMERLOT") || u.Contains("T08"))
            return 4;
        if (u.Contains("DARKSILVER") || u.Contains("DAWNTHORN") || u.Contains("T06") || u.Contains("T07"))
            return 3;
        if (u.Contains("IRON") || u.Contains("HOLLOWFANG") || u.Contains("T04") || u.Contains("T05"))
            return 2;
        if (u.Contains("COPPER") || u.Contains("NIGHTSTALKER") || u.Contains("T02") || u.Contains("T03"))
            return 1;

        return 0;
    }

    private static void AddEntry(int tier, Func<TierBucket, List<LootEntry>> selector, PrefabGUID guid, string name, int minQty, int maxQty)
    {
        selector(Buckets[tier]).Add(new LootEntry(guid, name, minQty, maxQty));
        _totalClassified++;
    }

    public static void Reset()
    {
        for (int t = 0; t < Buckets.Length; t++)
        {
            Buckets[t].Materials.Clear();
            Buckets[t].Research.Clear();
            Buckets[t].Coins.Clear();
            Buckets[t].Gems.Clear();
            Buckets[t].Potions.Clear();
            Buckets[t].Equipment.Clear();
            Buckets[t].Shattered.Clear();
            Buckets[t].Jewels.Clear();
            Buckets[t].Legendaries.Clear();
        }

        TrashGuids.Clear();
        _totalClassified = 0;
        _builtWorld = null;
    }
}

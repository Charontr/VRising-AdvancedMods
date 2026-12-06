using System;
using System.Collections.Generic;
using AdvancedLoot.Tuning;
using ProjectM;
using Unity.Entities;

namespace AdvancedLoot.Engine;

public static partial class Rebalancer
{
    // CHEST_TIER_ENRICHMENT
    private static void PopulateStandardChest(AddItemSettings settings, Entity chestEntity, TierBucket bucket, int nonTrashCount, int freeSlots, float rareBoost, float stackScale)
    {
        if (freeSlots <= 0) return;

        if (nonTrashCount < 2)
        {
            AddRandomFromPool(settings, chestEntity, bucket.Materials, 0.65f * stackScale);
            freeSlots--;
        }

        if (freeSlots > 0 && Roll(Knobs.Instance.StandardEquipChance.Value + rareBoost * 0.5f))
            AddRandomFromPool(settings, chestEntity, bucket.Equipment, 1.0f);
    }

    private static void PopulateReinforcedChest(AddItemSettings settings, Entity chestEntity, TierBucket bucket, int freeSlots, float rareBoost, float stackScale)
    {
        if (freeSlots <= 0) return;

        AddRandomFromPool(settings, chestEntity, bucket.Materials, 0.85f * stackScale);
        freeSlots--;

        if (freeSlots > 0 && Roll(0.65f + rareBoost * 0.5f))
        {
            AddRandomFromPool(settings, chestEntity, Roll(0.5f) ? bucket.Research : bucket.Coins, 0.85f * stackScale);
            freeSlots--;
        }

        if (freeSlots > 0 && Roll(Knobs.Instance.ReinforcedEquipChance.Value + rareBoost))
            AddRandomFromPool(settings, chestEntity, Roll(0.55f) ? bucket.Potions : bucket.Equipment, 1.0f);
    }

    private static void PopulateGoldenChest(
        AddItemSettings settings,
        Entity chestEntity,
        TierBucket bucket,
        int regionTier,
        int freeSlots,
        bool hadExtraNativeRoll,
        float rareBoost,
        float stackScale)
    {
        int budget = Math.Min(freeSlots, hadExtraNativeRoll ? 2 : 3);
        if (budget <= 0) return;

        if (regionTier < 4 && Roll(0.25f + rareBoost * 0.5f))
            AddCappedFromPool(settings, chestEntity, Classifier.GetBucket(regionTier + 1).Materials, 1, 2);
        else
            AddRandomFromPool(settings, chestEntity, bucket.Materials, 0.9f * stackScale);
        budget--;

        if (budget > 0)
        {
            var gemBucket = regionTier < 4 && Roll(0.28f + rareBoost * 0.5f) ? Classifier.GetBucket(regionTier + 1) : bucket;
            AddRandomFromPool(settings, chestEntity, Roll(0.52f) ? gemBucket.Gems : bucket.Research, 0.9f * stackScale);
            budget--;
        }

        if (budget > 0 && Roll(Knobs.Instance.GoldenEquipChance.Value + rareBoost))
        {
            double pick = NextDouble();
            if (pick < 0.35) AddRandomFromPool(settings, chestEntity, bucket.Coins, stackScale);
            else if (pick < 0.65) AddRandomFromPool(settings, chestEntity, bucket.Potions, 1.0f);
            else AddRandomFromPool(settings, chestEntity, bucket.Equipment, 1.0f);
        }
    }

    private static void AddRandomFromPool(AddItemSettings settings, Entity chestEntity, List<LootEntry> pool, float qtyScale)
    {
        if (pool.Count == 0) return;
        LootEntry entry;
        int amount;
        lock (Rng)
        {
            entry = pool[Rng.Next(pool.Count)];
            int raw = entry.MinQty >= entry.MaxQty ? entry.MinQty : Rng.Next(entry.MinQty, entry.MaxQty + 1);
            amount = Math.Max(1, (int)MathF.Round(raw * qtyScale));
        }
        try { InventoryUtilitiesServer.TryAddItem(settings, chestEntity, entry.Guid, amount); }
        catch { }
    }

    private static void AddCappedFromPool(AddItemSettings settings, Entity chestEntity, List<LootEntry> pool, int minQty, int maxQty)
    {
        if (pool.Count == 0) return;
        LootEntry entry;
        int amount;
        lock (Rng)
        {
            entry = pool[Rng.Next(pool.Count)];
            amount = Rng.Next(minQty, maxQty + 1);
        }
        try { InventoryUtilitiesServer.TryAddItem(settings, chestEntity, entry.Guid, amount); }
        catch { }
    }

    private static bool Roll(float chance)
    {
        if (chance <= 0f) return false;
        if (chance >= 1f) return true;
        lock (Rng) return Rng.NextDouble() < chance;
    }

    private static double NextDouble()
    {
        lock (Rng) return Rng.NextDouble();
    }
}

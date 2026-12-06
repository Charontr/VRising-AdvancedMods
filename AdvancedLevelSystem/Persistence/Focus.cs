using System;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Engine;
using ProjectM;
using Stunlock.Core;
using Unity.Entities;

namespace AdvancedLevelSystem.Persistence;

public enum RedistributeResult
{
    Success = 0,
    NoLevelsToReset = 1,
    InsufficientEssence = 2
}

public sealed partial class Store
{
    // DETERMINISTIC_SAVINGS_ACCUMULATOR
    private readonly System.Collections.Generic.Dictionary<(ulong Pid, BranchId Branch, int ItemKey), double> _savingsCarry = new();

    public int ConsumeDeterministicSavings(ulong platformId, BranchId branch, int itemKey, double exactSaved)
    {
        if (exactSaved <= 0.0001)
            return 0;

        lock (_sync)
        {
            var key = (platformId, branch, itemKey);
            _savingsCarry.TryGetValue(key, out double cur);
            double total = cur + exactSaved;
            int grant = (int)Math.Floor(total + 1e-6);
            _savingsCarry[key] = Math.Clamp(total - grant, 0.0, 16.0);
            return grant;
        }
    }

    public void RefundUnclaimedSavings(ulong platformId, BranchId branch, int itemKey, int count)
    {
        if (count <= 0)
            return;

        lock (_sync)
        {
            var key = (platformId, branch, itemKey);
            _savingsCarry.TryGetValue(key, out double cur);
            _savingsCarry[key] = Math.Clamp(cur + count, 0.0, 16.0);
        }
    }

    // SUBSKILL_FOCUS
    public int SetFocusedSlot(ulong platformId, string characterName, BranchId branchId, int requestedSlot)
    {
        int normalized = requestedSlot >= 0 && requestedSlot < Branches.SubskillCount ? requestedSlot : -1;
        lock (_sync)
        {
            var player = GetOrCreatePlayerUnsafe(platformId, characterName);
            var branch = player.GetOrCreateBranch(branchId);
            branch.FocusedSlot = branch.FocusedSlot == normalized && requestedSlot >= 0 ? -1 : normalized;
            player.UpdatedAtLocal = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", Language.Texts.TurkishCulture);
            _dirty = true;
            normalized = branch.FocusedSlot;
        }

        FlushToDisk();
        return normalized;
    }

    public int SetExplicitFocusedSlot(ulong platformId, string characterName, BranchId branchId, int slotIndex)
    {
        int normalized = slotIndex >= 0 && slotIndex < Branches.SubskillCount ? slotIndex : -1;
        lock (_sync)
        {
            var player = GetOrCreatePlayerUnsafe(platformId, characterName);
            var branch = player.GetOrCreateBranch(branchId);
            branch.FocusedSlot = normalized;
            player.UpdatedAtLocal = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", Language.Texts.TurkishCulture);
            _dirty = true;
        }

        FlushToDisk();
        return normalized;
    }

    public int GetFocusedSlot(ulong platformId, BranchId branchId)
    {
        lock (_sync)
        {
            if (!_db.Players.TryGetValue(platformId, out var player) || player == null)
                return -1;

            if (!player.Branches.TryGetValue(branchId.ToString(), out var br) || br == null)
                return -1;

            return br.FocusedSlot;
        }
    }

    public System.Collections.Generic.Dictionary<string, int> BuildCrossMasteryTotals()
    {
        var map = new System.Collections.Generic.Dictionary<string, int>();
        lock (_sync)
        {
            foreach (var kv in _db.Players)
            {
                if (kv.Key == 0 || kv.Value?.Branches == null)
                    continue;
                int sum = 0;
                foreach (var br in kv.Value.Branches.Values)
                    if (br != null && br.Level > 0)
                        sum += br.Level;
                map[kv.Key.ToString()] = sum;
            }
        }

        return map;
    }

    public BranchId GetHighestSpellBranch(ulong platformId)
    {
        BranchId best = BranchId.BloodMagic;
        double bestScore = -1.0;
        BranchId[] schools =
        {
            BranchId.BloodMagic, BranchId.UnholyMagic, BranchId.IllusionMagic,
            BranchId.FrostMagic, BranchId.ChaosMagic, BranchId.StormMagic
        };

        lock (_sync)
        {
            if (!_db.Players.TryGetValue(platformId, out var player) || player?.Branches == null)
                return best;

            for (int i = 0; i < schools.Length; i++)
            {
                if (player.Branches.TryGetValue(schools[i].ToString(), out var rec) && rec != null)
                {
                    double score = rec.Level * 10000.0 + rec.CurrentXp;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = schools[i];
                    }
                }
            }
        }

        return best;
    }

    // BLOOD_ESSENCE_REDISTRIBUTION
    public RedistributeResult TryRedistributeBranch(
        EntityManager em,
        World world,
        Entity playerChar,
        ulong platformId,
        string characterName,
        BranchId branchId,
        out int requiredEssence,
        out int availableEssence)
    {
        requiredEssence = 50;
        availableEssence = 0;

        int branchLevel;
        lock (_sync)
        {
            var player = GetOrCreatePlayerUnsafe(platformId, characterName);
            var branch = player.GetOrCreateBranch(branchId);
            branchLevel = branch.Level;
        }

        if (branchLevel <= 0)
            return RedistributeResult.NoLevelsToReset;

        requiredEssence = Progression.CalculateResetEssenceCost(branchLevel);
        if (!TryResolveBloodEssenceGuid(world, out var essenceGuid))
            return RedistributeResult.InsufficientEssence;

        availableEssence = CountPlayerItem(em, playerChar, essenceGuid);
        if (availableEssence < requiredEssence)
            return RedistributeResult.InsufficientEssence;

        if (!InventoryUtilitiesServer.TryRemoveItemFromInventories(em, playerChar, essenceGuid, requiredEssence))
            return RedistributeResult.InsufficientEssence;

        lock (_sync)
        {
            var player = GetOrCreatePlayerUnsafe(platformId, characterName);
            var branch = player.GetOrCreateBranch(branchId);
            Progression.RedistributeSubskills(branchId, branch, _rng);
            player.UpdatedAtLocal = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", Language.Texts.TurkishCulture);
            _dirty = true;
        }

        FlushToDisk();
        return RedistributeResult.Success;
    }

    private static bool TryResolveBloodEssenceGuid(World world, out PrefabGUID essenceGuid)
    {
        return Resolver.TryFindItemPrefab(
            world,
            new[] { "Item_Ingredient_BloodEssence_T01", "Item_BloodEssence_T01" },
            new[] { "BloodEssence_T01" },
            out essenceGuid,
            out _);
    }

    private static int CountPlayerItem(EntityManager em, Entity playerChar, PrefabGUID itemGuid)
    {
        int total = 0;
        try
        {
            if (!Runtime.Exists(em, playerChar) || !Runtime.Has<InventoryInstanceElement>(em, playerChar))
                return 0;

            var instances = em.GetBuffer<InventoryInstanceElement>(playerChar);
            for (int i = 0; i < instances.Length; i++)
            {
                Entity invEnt = instances[i].ExternalInventoryEntity._Entity;
                if (!Runtime.Exists(em, invEnt) || !Runtime.Has<InventoryBuffer>(em, invEnt))
                    continue;

                var buf = em.GetBuffer<InventoryBuffer>(invEnt);
                for (int s = 0; s < buf.Length; s++)
                {
                    if (buf[s].Amount > 0 && buf[s].ItemType._Value == itemGuid._Value)
                        total += buf[s].Amount;
                }
            }
        }
        catch
        {
        }

        return total;
    }
}

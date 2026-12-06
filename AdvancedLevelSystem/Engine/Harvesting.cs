using System;
using System.Collections.Generic;
using AdvancedLevelSystem.Domain;
using AdvancedLevelSystem.Persistence;
using ProjectM;
using Stunlock.Core;
using Unity.Entities;
using Unity.Mathematics;

namespace AdvancedLevelSystem.Engine;

public static unsafe partial class Gatherer
{
    // BATCH_ACCUMULATOR
    private sealed class GatherBreakAggregate
    {
        public ResolvedPlayer Player;
        public BranchId Branch;
        public double RawXpSum;
        public int NodeCount;
        public float3 PosSum;
        public int PosCount;
        public string BestBonusTag = string.Empty;
    }

    private sealed class BonusItemAggregate
    {
        public ResolvedPlayer Player;
        public PrefabGUID ItemGuid;
        public string ItemName = string.Empty;
        public int TotalAmount;
        public bool IsRareSecondary;
        public float3 AnchorPos;
        public bool HasPos;
    }

    private static readonly Dictionary<long, double> ProcessedDeadNodes = new();
    private static readonly Dictionary<(ulong Pid, BranchId Branch), GatherBreakAggregate> BreakBatchMap = new();
    private static readonly Dictionary<(ulong Pid, int ItemGuid, bool Rare), BonusItemAggregate> BonusItemBatchMap = new();

    // BATCHED_NODE_BREAK_REWARDS
    public static void ProcessBrokenResourceNodesBatch(EntityManager em, World world, Entity[] brokenNodes)
    {
        if (brokenNodes.Length == 0)
            return;

        BreakBatchMap.Clear();
        BonusItemBatchMap.Clear();
        double now = Runtime.GetServerTime(world);

        for (int n = 0; n < brokenNodes.Length; n++)
            AccumulateBrokenNode(em, world, brokenNodes[n], now);

        foreach (var itemKvp in BonusItemBatchMap)
        {
            var bonus = itemKvp.Value;
            if (bonus.TotalAmount > 0 && Rewards.TryGrantItem(em, world, bonus.Player.CharacterEntity, bonus.ItemGuid, bonus.TotalAmount))
                Rewards.EmitBonusResourceFloatingAtPos(in bonus.Player, bonus.AnchorPos, bonus.HasPos, bonus.ItemName, bonus.TotalAmount, bonus.IsRareSecondary);
        }

        foreach (var xpKvp in BreakBatchMap)
        {
            var agg = xpKvp.Value;
            float3 xpAnchor = agg.PosCount > 0 ? agg.PosSum / agg.PosCount : float3.zero;
            bool hasXpPos = agg.PosCount > 0 || Runtime.TryReadPosition(em, agg.Player.CharacterEntity, out xpAnchor);
            bool hasPlayerPos = Runtime.TryReadPosition(em, agg.Player.CharacterEntity, out float3 pPos);
            if (!hasPlayerPos)
                pPos = xpAnchor;

            string? tag = agg.NodeCount > 1
                ? (string.IsNullOrEmpty(agg.BestBonusTag) ? $"x{agg.NodeCount}" : $"{agg.BestBonusTag} x{agg.NodeCount}")
                : (string.IsNullOrEmpty(agg.BestBonusTag) ? null : agg.BestBonusTag);

            var outcome = Store.Instance.GrantBranchXp(agg.Player.PlatformId, agg.Player.CharacterName, agg.Branch, agg.RawXpSum, agg.NodeCount);
            Rewards.NotifyXpAndLevelsAtPos(in agg.Player, xpAnchor, hasXpPos, pPos, hasPlayerPos || hasXpPos, outcome, false, tag);
        }

        BreakBatchMap.Clear();
        BonusItemBatchMap.Clear();
    }

    private static void AccumulateBrokenNode(EntityManager em, World world, Entity nodeEntity, double now)
    {
        long nodeKey = PackEntity(nodeEntity);
        if (ProcessedDeadNodes.ContainsKey(nodeKey))
            return;

        if (!Runtime.TryRead<EntityCategory>(em, nodeEntity, out var cat) || !Branches.TryMapMaterialEnum(cat.MaterialCategory, out var gatherBranch))
            return;

        var yieldItems = Runtime.ReadBuffer<YieldResourcesOnDamageTaken>(em, nodeEntity);
        if (yieldItems == null || yieldItems.Count == 0)
            return;

        Entity killer = Entity.Null;
        Entity killerSource = Entity.Null;
        if (Runtime.TryRead<Dead>(em, nodeEntity, out var dead))
        {
            killer = dead.Killer;
            killerSource = dead.KillerSource;
        }

        if (!Resolver.TryResolvePlayerFromSource(em, world, killerSource, killer, out var player, out _, out _))
            return;

        ProcessedDeadNodes[nodeKey] = now;
        string nodePrefabName = Runtime.TryRead<PrefabGUID>(em, nodeEntity, out var nGuid) ? Resolver.ResolvePrefabName(nGuid, world) : string.Empty;
        float maxHp = Runtime.TryRead<Health>(em, nodeEntity, out var hp) ? hp.MaxHealth._Value : 1f;
        int totalCapacity = 0;
        string primaryItemName = Resolver.ResolvePrefabName(yieldItems[0].ItemType, world);
        for (int i = 0; i < yieldItems.Count; i++)
            totalCapacity += yieldItems[i].Amount;

        bool isMassive = cat.MaterialCategory == MaterialCategory.MassiveResource;
        if (isMassive && (nodePrefabName.Contains("Tree", StringComparison.OrdinalIgnoreCase) || primaryItemName.Contains("Wood", StringComparison.OrdinalIgnoreCase)))
            gatherBranch = BranchId.Lumberjack;

        bool hasNodePos = Runtime.TryReadPosition(em, nodeEntity, out float3 nodePos);
        var (extraResourceVal, extraItemScore, _, _, _) = Store.Instance.GetBranchSkills(player.PlatformId, player.CharacterName, gatherBranch);

        int guaranteedExtra = Progression.ComputeGuaranteedCount(extraResourceVal);
        if (guaranteedExtra > 0)
        {
            if (isMassive)
                guaranteedExtra = Math.Max(guaranteedExtra + 1, (int)Math.Round(guaranteedExtra * 1.5, MidpointRounding.AwayFromZero));

            QueueBonusItem(in player, yieldItems[0].ItemType, primaryItemName, guaranteedExtra, false, nodePos, hasNodePos);
        }

        if (extraItemScore > 0.0 && Store.Instance.RollTrigger(extraItemScore)
            && Rewards.TryResolveSecondaryGatherBonus(world, gatherBranch, nodePrefabName, primaryItemName, extraItemScore, out var secGuid, out string secName, out int secAmount))
        {
            QueueBonusItem(in player, secGuid, secName, secAmount, true, nodePos, hasNodePos);
        }

        var nodeProfile = new GatherNodeProfile(gatherBranch, nodePrefabName, primaryItemName, totalCapacity, cat.ResourceLevel._Value, maxHp, isMassive);
        double rawXp = Store.Instance.RollGatherXp(in nodeProfile, out string bonusTag);

        var xpKey = (player.PlatformId, gatherBranch);
        if (!BreakBatchMap.TryGetValue(xpKey, out var agg))
        {
            agg = new GatherBreakAggregate { Player = player, Branch = gatherBranch };
            BreakBatchMap[xpKey] = agg;
        }

        agg.RawXpSum += rawXp;
        agg.NodeCount++;
        if (hasNodePos)
        {
            agg.PosSum += nodePos;
            agg.PosCount++;
        }

        if (!string.IsNullOrEmpty(bonusTag) && string.IsNullOrEmpty(agg.BestBonusTag))
            agg.BestBonusTag = bonusTag;
    }

    private static void QueueBonusItem(in ResolvedPlayer player, PrefabGUID guid, string name, int amount, bool rare, float3 pos, bool hasPos)
    {
        if (guid._Value == 0 || amount <= 0)
            return;

        var key = (player.PlatformId, guid._Value, rare);
        if (!BonusItemBatchMap.TryGetValue(key, out var item))
        {
            item = new BonusItemAggregate { Player = player, ItemGuid = guid, ItemName = name, IsRareSecondary = rare, AnchorPos = pos, HasPos = hasPos };
            BonusItemBatchMap[key] = item;
        }

        item.TotalAmount += amount;
    }

    private static void PruneStaleEntries(double now)
    {
        if (now - _lastPruneTime < 4.0)
            return;

        _lastPruneTime = now;

        if (ProcessedDeadNodes.Count > 512)
        {
            var expired = new List<long>();
            foreach (var kvp in ProcessedDeadNodes)
            {
                if (now - kvp.Value > 30.0)
                    expired.Add(kvp.Key);
            }
            for (int i = 0; i < expired.Count; i++)
                ProcessedDeadNodes.Remove(expired[i]);
        }

        if (ProcessedDamageEvents.Count > 256)
        {
            var staleEv = new List<long>();
            foreach (var kvp in ProcessedDamageEvents)
            {
                if (now - kvp.Value > 6.0)
                    staleEv.Add(kvp.Key);
            }
            for (int i = 0; i < staleEv.Count; i++)
                ProcessedDamageEvents.Remove(staleEv[i]);
        }

        if (RecentEchoedTargets.Count > 256)
        {
            var staleTargets = new List<long>();
            foreach (var kvp in RecentEchoedTargets)
            {
                if (now >= kvp.Value)
                    staleTargets.Add(kvp.Key);
            }
            for (int i = 0; i < staleTargets.Count; i++)
                RecentEchoedTargets.Remove(staleTargets[i]);
        }

        if (BurstBudgets.Count > 64)
            BurstBudgets.Clear();
    }

    public static void Reset()
    {
        ProcessedDamageEvents.Clear();
        RecentEchoedTargets.Clear();
        BurstBudgets.Clear();
        BatchSplashedOrigins.Clear();
        ProcessedDeadNodes.Clear();
        BreakBatchMap.Clear();
        BonusItemBatchMap.Clear();
        Fisherman.Reset();
        Combatant.Reset();
        _resourceQueryReady = false;
        _resourceQueryWorld = null;
        _lastPruneTime = 0.0;
    }
}

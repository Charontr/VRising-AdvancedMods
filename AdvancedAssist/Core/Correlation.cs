using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using AdvancedAssist.Storage;
using ProjectM;
using Unity.Entities;

namespace AdvancedAssist.Core;

// SNAPSHOT_STRUCTS
public sealed class PendingDamageDeal
{
    public Entity Target { get; init; }
    public Entity SpellSource { get; init; }
    public string MainDamageType { get; init; } = string.Empty;
    public float MainFactor { get; init; }
    public float ResourceModifier { get; init; }
    public float RawDamage { get; init; }
    public float Modifier { get; init; }
    public float WoodModifier { get; init; }
    public float MineralModifier { get; init; }
    public float VegetationModifier { get; init; }
    public double CapturedTime { get; init; }
}

public sealed class PreStatChangeEntry
{
    public StatChangeEvent StatEvent { get; init; }
    public float? HealthBefore { get; init; }
    public float? MaxHealth { get; init; }
    public bool? WasDead { get; init; }
    public List<YieldBufferItem>? YieldsBefore { get; init; }
    public TargetSnapshot? TargetBefore { get; init; }
    public ActorSnapshot? Actor { get; init; }
    public SourceChainSnapshot? Source { get; init; }
    public PendingDamageDeal? DealDamage { get; init; }
}

public sealed class RecentPlayerAction
{
    public string ActionType { get; init; } = string.Empty;
    public int TargetGuid { get; init; }
    public string TargetName { get; init; } = string.Empty;
    public string SuggestedBranch { get; init; } = string.Empty;
    public double ServerTime { get; init; }
}

public sealed class LastCastSnapshot
{
    public int AbilityGuid { get; init; }
    public string AbilityName { get; init; } = string.Empty;
    public int AbilityGroupGuid { get; init; }
    public string AbilityGroupName { get; init; } = string.Empty;
    public double ServerTime { get; init; }
}

public static class Correlation
{
    // STATE
    private static readonly ConcurrentDictionary<long, PendingDamageDeal> PendingDeals = new();
    private static readonly List<PreStatChangeEntry> CurrentBatch = new(64);
    private static readonly ConcurrentDictionary<int, LastCastSnapshot> LastPlayerCast = new();
    private static readonly ConcurrentDictionary<int, RecentPlayerAction> RecentActions = new();
    private static readonly object BatchLock = new();

    private static long MakeKey(Entity target, Entity source)
    {
        return ((long)target.Index << 32) | (uint)source.Index;
    }

    // DEAL_DAMAGE_CORRELATION
    public static void StoreDealDamage(in DealDamageEvent ev, double serverTime)
    {
        if (PendingDeals.Count > 2048)
            PendingDeals.Clear();

        var item = new PendingDamageDeal
        {
            Target = ev.Target,
            SpellSource = ev.SpellSource,
            MainDamageType = ev.MainType.ToString(),
            MainFactor = MathF.Round(ev.MainFactor, 4),
            ResourceModifier = MathF.Round(ev.ResourceModifier, 4),
            RawDamage = MathF.Round(ev.RawDamage, 4),
            Modifier = MathF.Round(ev.Modifier, 4),
            WoodModifier = MathF.Round(ev.MaterialModifiers.Wood, 4),
            MineralModifier = MathF.Round(ev.MaterialModifiers.Minerals, 4),
            VegetationModifier = MathF.Round(ev.MaterialModifiers.Vegetation, 4),
            CapturedTime = serverTime
        };

        PendingDeals[MakeKey(ev.Target, ev.SpellSource)] = item;
        PendingDeals[MakeKey(ev.Target, Entity.Null)] = item;
    }

    public static PendingDamageDeal? TakeDealDamage(Entity target, Entity source, double serverTime)
    {
        if (PendingDeals.TryRemove(MakeKey(target, source), out var exact) && Math.Abs(serverTime - exact.CapturedTime) < 1.0)
            return exact;

        if (PendingDeals.TryRemove(MakeKey(target, Entity.Null), out var fallback) && Math.Abs(serverTime - fallback.CapturedTime) < 1.0)
            return fallback;

        return null;
    }

    // STAT_CHANGE_BATCH
    public static void SetStatChangeBatch(List<PreStatChangeEntry> entries)
    {
        lock (BatchLock)
        {
            CurrentBatch.Clear();
            CurrentBatch.AddRange(entries);
        }
    }

    public static List<PreStatChangeEntry> ConsumeStatChangeBatch()
    {
        lock (BatchLock)
        {
            var copy = new List<PreStatChangeEntry>(CurrentBatch);
            CurrentBatch.Clear();
            return copy;
        }
    }

    // ABILITY_AND_INVENTORY_CORRELATION
    public static void RecordPlayerCast(Entity characterEntity, int abilityGuid, string abilityName, int groupGuid, string groupName, double serverTime)
    {
        LastPlayerCast[characterEntity.Index] = new LastCastSnapshot
        {
            AbilityGuid = abilityGuid,
            AbilityName = abilityName,
            AbilityGroupGuid = groupGuid,
            AbilityGroupName = groupName,
            ServerTime = serverTime
        };
    }

    public static LastCastSnapshot? GetLastCast(Entity characterEntity, double serverTime)
    {
        if (LastPlayerCast.TryGetValue(characterEntity.Index, out var cast) && Math.Abs(serverTime - cast.ServerTime) <= 8.0)
            return cast;

        return null;
    }

    public static void RecordPlayerAction(Entity characterEntity, string actionType, int targetGuid, string targetName, string suggestedBranch, double serverTime)
    {
        if (characterEntity == Entity.Null)
            return;

        RecentActions[characterEntity.Index] = new RecentPlayerAction
        {
            ActionType = actionType,
            TargetGuid = targetGuid,
            TargetName = targetName,
            SuggestedBranch = suggestedBranch,
            ServerTime = serverTime
        };
    }

    public static RecentPlayerAction? GetRecentPlayerAction(Entity characterEntity, double serverTime)
    {
        if (characterEntity != Entity.Null && RecentActions.TryGetValue(characterEntity.Index, out var act) && Math.Abs(serverTime - act.ServerTime) <= 3.5)
            return act;

        return null;
    }

    public static void Clear()
    {
        PendingDeals.Clear();
        LastPlayerCast.Clear();
        RecentActions.Clear();
        lock (BatchLock)
        {
            CurrentBatch.Clear();
        }
    }
}

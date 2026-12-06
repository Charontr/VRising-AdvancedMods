using System;
using System.Collections.Generic;
using AdvancedAssist.Configuration;
using AdvancedAssist.Core;
using AdvancedAssist.Storage;
using HarmonyLib;
using ProjectM;
using ProjectM.Gameplay.Systems;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedAssist.Patches;

// DEAL_DAMAGE_CAPTURE
[HarmonyPatch(typeof(HandleGameplayEventsRecursiveSystem), nameof(HandleGameplayEventsRecursiveSystem.OnUpdate))]
public static class DealDamageCapturePatch
{
    private static EntityQuery _dealDamageQuery;
    private static bool _queryCreated;
    private static World? _queryWorld;

    [HarmonyPostfix]
    public static void Postfix(HandleGameplayEventsRecursiveSystem __instance)
    {
        if (!Settings.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (!Worlds.IsServerWorld(world))
                return;

            var em = __instance.EntityManager;
            if (!_queryCreated || _queryWorld != world)
            {
                _dealDamageQuery = Entities.CreateReadOnlyQuery<DealDamageEvent>(em);
                _queryWorld = world;
                _queryCreated = true;
            }

            if (_dealDamageQuery.IsEmptyIgnoreFilter)
                return;

            double serverTime = Worlds.GetElapsedTime(world);
            var entities = _dealDamageQuery.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    if (Entities.TryRead<DealDamageEvent>(em, entities[i], out var ev))
                        Correlation.StoreDealDamage(in ev, serverTime);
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
            Recorder.Instance.RecordError("DealDamageCapture", ex);
        }
    }
}

// STAT_CHANGE_CAPTURE
[HarmonyPatch(typeof(StatChangeSystem), nameof(StatChangeSystem.OnUpdate))]
public static class Combat
{
    [HarmonyPrefix]
    public static void Prefix(StatChangeSystem __instance)
    {
        if (!Settings.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (!Worlds.IsServerWorld(world))
                return;

            var query = __instance._Query;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            double serverTime = Worlds.GetElapsedTime(world);
            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                if (entities.Length == 0)
                    return;

                var batch = new List<PreStatChangeEntry>(entities.Length);
                for (int i = 0; i < entities.Length; i++)
                {
                    if (!Entities.TryRead<StatChangeEvent>(em, entities[i], out var sc))
                        continue;

                    if (sc.StatType == StatType.Blood && !Settings.Instance.RecordBloodChanges.Value)
                        continue;

                    if (sc.StatType == StatType.Health && sc.Change >= 0f)
                        continue;

                    var (rootActor, sourceChain) = Attribution.TraceSource(em, sc.Source, Entity.Null, world);
                    var actorSnap = Attribution.BuildActorSnapshot(em, rootActor, world, serverTime);
                    if (Settings.Instance.PlayerRelatedOnly.Value && !Attribution.IsPlayerInvolved(em, actorSnap, sc.Entity))
                        continue;

                    var targetBefore = Attribution.BuildTargetSnapshot(em, sc.Entity, world, true);
                    float? hpBefore = targetBefore?.HealthBefore;
                    float? maxHp = targetBefore?.MaxHealth;
                    bool? wasDead = targetBefore?.IsDeadAfter;
                    var yieldsBefore = Entities.ReadYieldBuffer(em, sc.Entity, world);
                    var dealDamage = Correlation.TakeDealDamage(sc.Entity, sc.Source, serverTime);

                    batch.Add(new PreStatChangeEntry
                    {
                        StatEvent = sc,
                        HealthBefore = hpBefore,
                        MaxHealth = maxHp,
                        WasDead = wasDead,
                        YieldsBefore = yieldsBefore,
                        TargetBefore = targetBefore,
                        Actor = actorSnap,
                        Source = sourceChain,
                        DealDamage = dealDamage
                    });
                }

                if (batch.Count > 0)
                    Correlation.SetStatChangeBatch(batch);
            }
            finally
            {
                if (entities.IsCreated)
                    entities.Dispose();
            }
        }
        catch (Exception ex)
        {
            Recorder.Instance.RecordError("StatChangePrefix", ex);
        }
    }

    [HarmonyPostfix]
    public static void Postfix(StatChangeSystem __instance)
    {
        if (!Settings.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (!Worlds.IsServerWorld(world))
                return;

            var batch = Correlation.ConsumeStatChangeBatch();
            if (batch.Count == 0)
                return;

            var em = __instance.EntityManager;
            double serverTime = Worlds.GetElapsedTime(world);

            for (int i = 0; i < batch.Count; i++)
            {
                var item = batch[i];
                var sc = item.StatEvent;
                var target = item.TargetBefore ?? Attribution.BuildTargetSnapshot(em, sc.Entity, world, true);

                float? hpAfter = null;
                bool? deadAfter = null;
                if (Entities.TryRead<Health>(em, sc.Entity, out var hpComp))
                {
                    hpAfter = MathF.Round(hpComp.Value, 2);
                    deadAfter = hpComp.IsDead;
                }

                if (target != null)
                {
                    target.HealthAfter = hpAfter;
                    target.IsDeadAfter = deadAfter;
                }

                var yieldsAfter = Entities.ReadYieldBuffer(em, sc.Entity, world);
                if (target != null && yieldsAfter != null)
                    target.YieldPool = yieldsAfter;

                var deltas = ComputeYieldDeltas(item.YieldsBefore, yieldsAfter);
                float actualDelta = item.HealthBefore.HasValue && hpAfter.HasValue
                    ? MathF.Round(hpAfter.Value - item.HealthBefore.Value, 2)
                    : MathF.Round(sc.Change, 2);

                bool killedOnHit = item.WasDead == false && (deadAfter == true || hpAfter is <= 0f);
                string branch = Attribution.SuggestSkillBranch(target);

                var dmg = new DamageDetails
                {
                    StatType = sc.StatType.ToString(),
                    Change = MathF.Round(sc.Change, 2),
                    OriginalChange = MathF.Round(sc.OriginalChange, 2),
                    ActualHealthDelta = actualDelta,
                    Reason = sc.Reason.ToString(),
                    Flags = ((StatChangeFlag)sc.StatChangeFlags).ToString(),
                    MainDamageType = item.DealDamage?.MainDamageType,
                    MainFactor = item.DealDamage?.MainFactor,
                    ResourceModifier = item.DealDamage?.ResourceModifier,
                    RawDamage = item.DealDamage?.RawDamage,
                    Modifier = item.DealDamage?.Modifier,
                    WoodModifier = item.DealDamage?.WoodModifier,
                    MineralModifier = item.DealDamage?.MineralModifier,
                    VegetationModifier = item.DealDamage?.VegetationModifier,
                    KilledOnThisHit = killedOnHit
                };

                string evtType = deltas is { Count: > 0 } ? "RESOURCE_HIT_YIELD" : "DAMAGE_HIT";
                Recorder.Instance.Emit(new TelemetryEvent
                {
                    ServerTime = Math.Round(serverTime, 3),
                    World = world.Name,
                    EventType = evtType,
                    SuggestedBranch = branch,
                    Actor = item.Actor,
                    Source = item.Source,
                    Target = target,
                    Damage = dmg,
                    ResourceYields = deltas
                });

                Recorder.Instance.Catalog.ObserveTarget(target, branch, true, false, item.Actor, item.Source);

                if (item.Actor is { IsPlayer: true } && target != null)
                {
                    var (rootPlayer, _) = Attribution.TraceSource(em, sc.Source, Entity.Null, world);
                    Correlation.RecordPlayerAction(rootPlayer, evtType, target.PrefabGuid, target.PrefabName, branch, serverTime);
                }
            }
        }
        catch (Exception ex)
        {
            Recorder.Instance.RecordError("StatChangePostfix", ex);
        }
    }

    private static List<YieldDeltaItem>? ComputeYieldDeltas(List<YieldBufferItem>? before, List<YieldBufferItem>? after)
    {
        if (before == null || after == null || after.Count == 0)
            return null;

        List<YieldDeltaItem>? deltas = null;
        int count = Math.Min(before.Count, after.Count);
        for (int i = 0; i < count; i++)
        {
            int diff = after[i].AmountTaken - before[i].AmountTaken;
            if (diff > 0)
            {
                deltas ??= new List<YieldDeltaItem>();
                deltas.Add(new YieldDeltaItem
                {
                    ItemGuid = after[i].ItemGuid,
                    ItemName = after[i].ItemName,
                    DeltaYielded = diff,
                    AmountTakenAfter = after[i].AmountTaken,
                    TotalNodeCapacity = after[i].TotalAmount,
                    TriggerStage = "OnDamageHit"
                });
            }
        }

        return deltas;
    }
}

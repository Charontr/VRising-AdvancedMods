using System;
using System.Collections.Generic;
using AdvancedAssist.Configuration;
using AdvancedAssist.Core;
using AdvancedAssist.Storage;
using HarmonyLib;
using ProjectM;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedAssist.Patches;

// RESOURCE_NODE_BREAK_PATCH
[HarmonyPatch(typeof(YieldResourcesSystem_Dead), nameof(YieldResourcesSystem_Dead.OnUpdate))]
public static class Harvest
{
    [HarmonyPrefix]
    public static void Prefix(YieldResourcesSystem_Dead __instance)
    {
        if (!Settings.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (!Worlds.IsServerWorld(world))
                return;

            var query = __instance.__query_1400280656_0;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            double serverTime = Worlds.GetElapsedTime(world);
            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    var nodeEntity = entities[i];
                    Entity killer = Entity.Null;
                    Entity killerSource = Entity.Null;
                    string reason = "Unknown";

                    if (Entities.TryRead<Dead>(em, nodeEntity, out var dead))
                    {
                        killer = dead.Killer;
                        killerSource = dead.KillerSource;
                        reason = dead.StatChangeReason.ToString();
                    }

                    var (rootActor, sourceChain) = Attribution.TraceSource(em, killerSource, killer, world);
                    var actorSnap = Attribution.BuildActorSnapshot(em, rootActor, world, serverTime);
                    if (Settings.Instance.PlayerRelatedOnly.Value && !Attribution.IsPlayerInvolved(em, actorSnap, nodeEntity))
                        continue;

                    var targetSnap = Attribution.BuildTargetSnapshot(em, nodeEntity, world, true);
                    string branch = Attribution.SuggestSkillBranch(targetSnap);

                    List<YieldDeltaItem>? finalBurst = null;
                    if (targetSnap?.YieldPool != null)
                    {
                        for (int y = 0; y < targetSnap.YieldPool.Count; y++)
                        {
                            var yp = targetSnap.YieldPool[y];
                            if (yp.RemainingAmount > 0)
                            {
                                finalBurst ??= new List<YieldDeltaItem>();
                                finalBurst.Add(new YieldDeltaItem
                                {
                                    ItemGuid = yp.ItemGuid,
                                    ItemName = yp.ItemName,
                                    DeltaYielded = yp.RemainingAmount,
                                    AmountTakenAfter = yp.TotalAmount,
                                    TotalNodeCapacity = yp.TotalAmount,
                                    TriggerStage = "OnNodeBreakFinalBurst"
                                });
                            }
                        }
                    }

                    Recorder.Instance.Emit(new TelemetryEvent
                    {
                        ServerTime = Math.Round(serverTime, 3),
                        World = world.Name,
                        EventType = "RESOURCE_NODE_BREAK",
                        SuggestedBranch = branch,
                        Actor = actorSnap,
                        Source = sourceChain,
                        Target = targetSnap,
                        ResourceYields = finalBurst,
                        Extra = new() { ["deathReason"] = reason }
                    });

                    Recorder.Instance.Catalog.ObserveTarget(targetSnap, branch, false, true, actorSnap, sourceChain);

                    if (actorSnap is { IsPlayer: true } && targetSnap != null)
                        Correlation.RecordPlayerAction(rootActor, "RESOURCE_NODE_BREAK", targetSnap.PrefabGuid, targetSnap.PrefabName, branch, serverTime);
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
            Recorder.Instance.RecordError("ResourceNodeBreak", ex);
        }
    }
}

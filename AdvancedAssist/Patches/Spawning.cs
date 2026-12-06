using System;
using AdvancedAssist.Configuration;
using AdvancedAssist.Core;
using AdvancedAssist.Storage;
using HarmonyLib;
using ProjectM;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedAssist.Patches;

// UNIT_SPAWN_REACT_PATCH
[HarmonyPatch(typeof(UnitSpawnerReactSystem), nameof(UnitSpawnerReactSystem.OnUpdate))]
public static class Spawning
{
    [HarmonyPrefix]
    public static void Prefix(UnitSpawnerReactSystem __instance)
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
                for (int i = 0; i < entities.Length; i++)
                {
                    Entity spawned = entities[i];
                    if (!Entities.TryRead<UnitSpawnHandler>(em, spawned, out var handler))
                        continue;

                    Entity stationOrOwner = handler.StationEntity;
                    var (rootActor, sourceChain) = Attribution.TraceSource(em, stationOrOwner, stationOrOwner, world);
                    var actorSnap = Attribution.BuildActorSnapshot(em, rootActor, world, serverTime);

                    bool hasFollower = Entities.Has<Follower>(em, spawned);
                    bool isMinion = Entities.Has<Minion>(em, spawned) || Entities.Has<IsMinion>(em, spawned);
                    if (Settings.Instance.PlayerRelatedOnly.Value &&
                        actorSnap is not { IsPlayer: true } &&
                        !hasFollower &&
                        !isMinion)
                    {
                        continue;
                    }

                    var targetSnap = Attribution.BuildTargetSnapshot(em, spawned, world, true);
                    double? lifeDuration = null;
                    if (Entities.TryRead<LifeTime>(em, spawned, out var lt))
                        lifeDuration = Math.Round(lt.Duration, 3);

                    Recorder.Instance.Emit(new TelemetryEvent
                    {
                        ServerTime = Math.Round(serverTime, 3),
                        World = world.Name,
                        EventType = "UNIT_SPAWNED",
                        SuggestedBranch = "TakipçiÇağrısı",
                        Actor = actorSnap,
                        Source = sourceChain,
                        Target = targetSnap,
                        Extra = new()
                        {
                            ["stationEntity"] = Entities.FormatEntity(stationOrOwner),
                            ["lifeDuration"] = lifeDuration,
                            ["hasFollower"] = hasFollower,
                            ["isMinion"] = isMinion
                        }
                    });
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
            Recorder.Instance.RecordError("UnitSpawn", ex);
        }
    }
}

// BESTIARY_BOOTSTRAP_PATCH
[HarmonyPatch(typeof(ServerBootstrapSystem), nameof(ServerBootstrapSystem.OnUpdate))]
public static class BestiaryBootstrapPatch
{
    [HarmonyPostfix]
    public static void Postfix(ServerBootstrapSystem __instance)
    {
        if (Bestiary.IsExported)
            return;

        Bestiary.TryExportOnce(__instance.World);
    }
}

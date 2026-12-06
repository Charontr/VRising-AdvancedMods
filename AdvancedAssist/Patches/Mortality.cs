using System;
using AdvancedAssist.Configuration;
using AdvancedAssist.Core;
using AdvancedAssist.Storage;
using HarmonyLib;
using ProjectM;
using ProjectM.Gameplay.Systems;
using ProjectM.Shared.Systems;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedAssist.Patches;

// ON_DEATH_PATCH
[HarmonyPatch(typeof(OnDeathSystem), nameof(OnDeathSystem.OnUpdate))]
public static class Mortality
{
    [HarmonyPrefix]
    public static void Prefix(OnDeathSystem __instance)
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
                    if (!Entities.TryRead<DeathEvent>(em, entities[i], out var ev))
                        continue;

                    var (rootActor, sourceChain) = Attribution.TraceSource(em, ev.Source, ev.Killer, world);
                    var actorSnap = Attribution.BuildActorSnapshot(em, rootActor, world, serverTime);
                    if (Settings.Instance.PlayerRelatedOnly.Value && !Attribution.IsPlayerInvolved(em, actorSnap, ev.Died))
                        continue;

                    var targetSnap = Attribution.BuildTargetSnapshot(em, ev.Died, world, true);
                    string branch = Attribution.SuggestSkillBranch(targetSnap);

                    Recorder.Instance.Emit(new TelemetryEvent
                    {
                        ServerTime = Math.Round(serverTime, 3),
                        World = world.Name,
                        EventType = "ENTITY_DEATH",
                        SuggestedBranch = branch,
                        Actor = actorSnap,
                        Source = sourceChain,
                        Target = targetSnap,
                        Extra = new()
                        {
                            ["statChangeReason"] = ev.StatChangeReason.ToString(),
                            ["rawKillerEntity"] = Entities.FormatEntity(ev.Killer),
                            ["rawSourceEntity"] = Entities.FormatEntity(ev.Source)
                        }
                    });

                    bool hasYieldPool = targetSnap?.YieldPool is { Count: > 0 };
                    if (!hasYieldPool)
                        Recorder.Instance.Catalog.ObserveTarget(targetSnap, branch, false, true, actorSnap, sourceChain);

                    if (actorSnap is { IsPlayer: true } && targetSnap != null)
                        Correlation.RecordPlayerAction(rootActor, "ENTITY_DEATH", targetSnap.PrefabGuid, targetSnap.PrefabName, branch, serverTime);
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
            Recorder.Instance.RecordError("OnDeath", ex);
        }
    }
}

// ON_KILL_PATCH
[HarmonyPatch(typeof(OnKillSystem), nameof(OnKillSystem.OnUpdate))]
public static class UnitKillPatch
{
    [HarmonyPrefix]
    public static void Prefix(OnKillSystem __instance)
    {
        if (!Settings.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (!Worlds.IsServerWorld(world))
                return;

            var query = __instance.__query_1438746367_0;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            double serverTime = Worlds.GetElapsedTime(world);
            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    if (!Entities.TryRead<DeathEvent>(em, entities[i], out var ev))
                        continue;

                    var (rootActor, sourceChain) = Attribution.TraceSource(em, ev.Source, ev.Killer, world);
                    var actorSnap = Attribution.BuildActorSnapshot(em, rootActor, world, serverTime);
                    if (Settings.Instance.PlayerRelatedOnly.Value && !Attribution.IsPlayerInvolved(em, actorSnap, ev.Died))
                        continue;

                    var targetSnap = Attribution.BuildTargetSnapshot(em, ev.Died, world, false);
                    string branch = Attribution.SuggestSkillBranch(targetSnap);

                    Recorder.Instance.Emit(new TelemetryEvent
                    {
                        ServerTime = Math.Round(serverTime, 3),
                        World = world.Name,
                        EventType = "UNIT_KILL_CONFIRMED",
                        SuggestedBranch = branch,
                        Actor = actorSnap,
                        Source = sourceChain,
                        Target = targetSnap,
                        Extra = new() { ["statChangeReason"] = ev.StatChangeReason.ToString() }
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
            Recorder.Instance.RecordError("OnKill", ex);
        }
    }
}

// ENTITY_DESTROY_PATCH
[HarmonyPatch(typeof(LogEntityDestroySystem), nameof(LogEntityDestroySystem.OnUpdate))]
public static class EntityDestroyPatch
{
    [HarmonyPrefix]
    public static void Prefix(LogEntityDestroySystem __instance)
    {
        if (!Settings.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (!Worlds.IsServerWorld(world))
                return;

            var query = __instance.__query_2067993818_0;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            double serverTime = Worlds.GetElapsedTime(world);
            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    var ent = entities[i];
                    bool recordAll = Settings.Instance.RecordAllDestroys.Value;

                    if (!recordAll)
                    {
                        if (Entities.Has<Dead>(em, ent))
                            continue;

                        bool isInteresting = false;
                        if (Entities.TryRead<EntityCategory>(em, ent, out var cat))
                        {
                            isInteresting = cat.MainCategory == MainEntityCategory.Resource
                                         || cat.MaterialCategory == MaterialCategory.Vegetation
                                         || cat.MaterialCategory == MaterialCategory.Wood
                                         || cat.MaterialCategory == MaterialCategory.Mineral;
                        }

                        if (!isInteresting && !Entities.Has<YieldResourcesOnPickup>(em, ent) && !Entities.Has<ItemPickup>(em, ent))
                            continue;
                    }

                    Entity killer = Entity.Null;
                    Entity killerSource = Entity.Null;
                    if (Entities.TryRead<Dead>(em, ent, out var dead))
                    {
                        killer = dead.Killer;
                        killerSource = dead.KillerSource;
                    }
                    else if (Entities.TryRead<EntityOwner>(em, ent, out var eo))
                    {
                        killer = eo.Owner;
                    }

                    var (rootActor, sourceChain) = Attribution.TraceSource(em, killerSource, killer, world);
                    var actorSnap = Attribution.BuildActorSnapshot(em, rootActor, world, serverTime);

                    var targetSnap = Attribution.BuildTargetSnapshot(em, ent, world, true);
                    string branch = Attribution.SuggestSkillBranch(targetSnap);

                    string destroyReason = Entities.TryRead<DestroyData>(em, ent, out var dd)
                        ? dd.DestroyReason.ToString()
                        : "Unknown";

                    if (!recordAll && destroyReason == "NoPlayerInRangeTimeout")
                        continue;

                    Recorder.Instance.Emit(new TelemetryEvent
                    {
                        ServerTime = Math.Round(serverTime, 3),
                        World = world.Name,
                        EventType = "ENTITY_DESTROY",
                        SuggestedBranch = branch,
                        Actor = actorSnap,
                        Source = sourceChain,
                        Target = targetSnap,
                        Extra = new() { ["destroyReason"] = destroyReason }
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
            Recorder.Instance.RecordError("EntityDestroy", ex);
        }
    }
}

// VBLOOD_CONSUME_PATCH
[HarmonyPatch(typeof(VBloodSystem), nameof(VBloodSystem.OnUpdate))]
public static class VBloodConsumePatch
{
    [HarmonyPrefix]
    public static void Prefix(VBloodSystem __instance)
    {
        if (!Settings.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (!Worlds.IsServerWorld(world))
                return;

            var list = __instance.EventList;
            if (!list.IsCreated || list.Length == 0)
                return;

            var em = __instance.EntityManager;
            double serverTime = Worlds.GetElapsedTime(world);

            for (int i = 0; i < list.Length; i++)
            {
                var ev = list[i];
                var actorSnap = Attribution.BuildActorSnapshot(em, ev.Target, world, serverTime);
                string bossName = Worlds.ResolvePrefabName(ev.Source, world);

                Recorder.Instance.Emit(new TelemetryEvent
                {
                    ServerTime = Math.Round(serverTime, 3),
                    World = world.Name,
                    EventType = "VBLOOD_CONSUME",
                    SuggestedBranch = "Savaşçı",
                    Actor = actorSnap,
                    Extra = new()
                    {
                        ["vBloodPrefabGuid"] = ev.Source._Value,
                        ["vBloodPrefabName"] = bossName
                    }
                });
            }
        }
        catch (Exception ex)
        {
            Recorder.Instance.RecordError("VBloodConsume", ex);
        }
    }
}

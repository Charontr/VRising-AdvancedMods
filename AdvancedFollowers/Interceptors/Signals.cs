using System;
using AdvancedFollowers.Companions;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using AdvancedFollowers.Tuning;
using HarmonyLib;
using ProjectM;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedFollowers.Interceptors;

// SERVER_MAIN_THREAD_HEARTBEAT_HOOK
[HarmonyPatch(typeof(ServerBootstrapSystem), nameof(ServerBootstrapSystem.OnUpdate))]
public static class CompanionPulsePatch
{
    private static double _lastPulseTime;

    [HarmonyPrefix]
    public static void Prefix(ServerBootstrapSystem __instance)
    {
        if (Knobs.Instance is { Enabled.Value: false })
            return;

        try
        {
            var world = __instance.World;
            if (!Bridge.IsServerWorld(world))
                return;

            Vault.Instance?.FlushIfDirtyThrottled();

            bool needsJobSync = Summoner.HasPendingBindings || !Summoner.IsStartupSweepFinished(world);
            bool hasActiveWork = needsJobSync || Summoner.HasActiveSessions;
            double now = Bridge.GetServerTime(world);
            double minInterval = hasActiveWork ? 0.16 : 1.05;

            if (now - _lastPulseTime < minInterval)
                return;

            _lastPulseTime = now;

            var em = __instance.EntityManager;
            if (needsJobSync)
                em.CompleteAllTrackedJobs();

            Summoner.TickStartupOrphanSweep(em, world);
            Summoner.TickPendingBindings(em, world);
            Guardian.TickPlayerBagSnapshots(em, world);
            Nexus.TickCrossModEvents(em, world);
            Expeditions.TickAllDuties(em, world);

            if (!Summoner.HasActiveSessions)
                return;

            Reflexes.TickAllReflexes(em, world);
            Guardian.TickAllActiveSpirits(em, world);
        }
        catch (Exception ex)
        {
            Battles.Log?.LogWarning(string.Format(Phrases.Turkish, Phrases.RuntimeWarn, nameof(CompanionPulsePatch), ex.Message));
        }
    }
}

// USER_DISCONNECT_CLEANUP_HOOK
[HarmonyPatch(typeof(ServerBootstrapSystem), nameof(ServerBootstrapSystem.OnUserDisconnected))]
public static class DisconnectPatch
{
    [HarmonyPostfix]
    public static void Postfix(ServerBootstrapSystem __instance)
    {
        if (Knobs.Instance is { Enabled.Value: false } || !Summoner.HasActiveSessions)
            return;

        try
        {
            var world = __instance.World;
            if (!Bridge.IsServerWorld(world))
                return;

            var em = __instance.EntityManager;
            em.CompleteAllTrackedJobs();
            Summoner.DismissDisconnectedUsers(em, world);
        }
        catch (Exception ex)
        {
            Battles.Log?.LogWarning(string.Format(Phrases.Turkish, Phrases.RuntimeWarn, nameof(DisconnectPatch), ex.Message));
        }
    }
}

// SAVE_ON_EXIT_CLEANUP_HOOK
[HarmonyPatch(typeof(GameBootstrap), nameof(GameBootstrap.SaveOnExit))]
public static class SaveExitPatch
{
    [HarmonyPrefix]
    public static void Prefix()
    {
        try
        {
            var world = Bridge.GetServerWorld();
            if (world is { IsCreated: true })
                Summoner.DismissAllForSaveOrShutdown(world.EntityManager, world);
        }
        catch (Exception ex)
        {
            Battles.Log?.LogWarning(string.Format(Phrases.Turkish, Phrases.RuntimeWarn, nameof(SaveExitPatch), ex.Message));
        }
    }
}

// ABILITY_CAST_DODGE_AND_HASTE_HOOK
[HarmonyPatch(typeof(AbilityCastStarted_SpawnPrefabSystem_Server), nameof(AbilityCastStarted_SpawnPrefabSystem_Server.OnUpdate))]
public static class CastSignalPatch
{
    [HarmonyPrefix]
    public static void Prefix(AbilityCastStarted_SpawnPrefabSystem_Server __instance)
    {
        if (Knobs.Instance is { Enabled.Value: false } || !Summoner.HasActiveSessions)
            return;

        try
        {
            var world = __instance.World;
            if (!Bridge.IsServerWorld(world))
                return;

            var query = __instance.__query_577032100_0;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    if (!Bridge.TryRead<AbilityCastStartedEvent>(em, entities[i], out var ev))
                        continue;

                    Reflexes.NotifyEnemyCastNearSpirits(em, world, ev);
                    Auras.ProcessAbilityCastStarted(em, world, ev);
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
            Battles.Log?.LogWarning(string.Format(Phrases.Turkish, Phrases.RuntimeWarn, nameof(CastSignalPatch), ex.Message));
        }
    }
}

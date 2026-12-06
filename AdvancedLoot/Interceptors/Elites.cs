using System;
using System.Collections.Concurrent;
using AdvancedLoot.Engine;
using AdvancedLoot.Lexicon;
using AdvancedLoot.Tuning;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM;
using ProjectM.Gameplay.Systems;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedLoot.Interceptors;

// ELITE_CONTEXTUAL_LOOT_HOOK
[HarmonyPatch(typeof(OnDeathSystem), nameof(OnDeathSystem.OnUpdate))]
public static class Elites
{
    public static ManualLogSource? Log { get; set; }

    private static readonly ConcurrentDictionary<long, double> ProcessedDeaths = new();
    private static double _lastCleanupTime;

    [HarmonyPrefix]
    public static void Prefix(OnDeathSystem __instance)
    {
        if (Knobs.Instance is { Enabled.Value: false } || !Knobs.Instance.EnableSmartLootContext.Value)
            return;

        try
        {
            var world = __instance.World;
            if (!Bridge.IsServerWorld(world))
                return;

            var query = __instance._Query;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            em.CompleteAllTrackedJobs();

            Regions.EnsureInitialized(em, world);
            Classifier.EnsureInitialized(em, world);
            if (!Classifier.IsReady)
                return;

            double now = Bridge.GetServerTime();
            CleanupStale(now);

            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    if (!Bridge.TryRead<DeathEvent>(em, entities[i], out var ev) || !Bridge.Exists(em, ev.Died))
                        continue;

                    long packed = ((long)ev.Died.Index << 32) | (uint)ev.Died.Version;
                    if (!ProcessedDeaths.TryAdd(packed, now))
                        continue;

                    Context.TryDropContextualEliteLoot(em, world, ev.Died);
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
            Log?.LogWarning(string.Format(Phrases.Turkish, Phrases.RuntimeWarn, nameof(Elites), ex.Message));
        }
    }

    private static void CleanupStale(double now)
    {
        if (now - _lastCleanupTime < 30.0)
            return;

        _lastCleanupTime = now;
        foreach (var kv in ProcessedDeaths)
        {
            if (now - kv.Value > 60.0)
                ProcessedDeaths.TryRemove(kv.Key, out _);
        }
    }

    public static void Reset()
    {
        ProcessedDeaths.Clear();
        _lastCleanupTime = 0.0;
    }
}

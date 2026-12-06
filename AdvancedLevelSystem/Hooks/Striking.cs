using System;
using System.Collections.Generic;
using AdvancedLevelSystem.Engine;
using AdvancedLevelSystem.Language;
using AdvancedLevelSystem.Preferences;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM;
using ProjectM.Gameplay.Systems;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedLevelSystem.Hooks;

// RESOURCE_STRIKE_INTERCEPTOR
[HarmonyPatch(typeof(HandleGameplayEventsRecursiveSystem), nameof(HandleGameplayEventsRecursiveSystem.OnUpdate))]
public static class Striking
{
    public static ManualLogSource? Log { get; set; }

    private static readonly List<PendingDamageHit> PendingHits = new(32);
    private static EntityQuery _damageQuery;
    private static World? _queryWorld;
    private static bool _queryInitialized;

    [HarmonyPostfix]
    public static void Postfix(HandleGameplayEventsRecursiveSystem __instance)
    {
        if (!Options.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (!Runtime.IsServerWorld(world))
                return;

            var em = __instance.EntityManager;
            if (!_queryInitialized || _queryWorld != world)
            {
                _damageQuery = Runtime.CreateQuery<DealDamageEvent>(em, true);
                _queryWorld = world;
                _queryInitialized = true;
            }

            if (_damageQuery.IsEmptyIgnoreFilter)
                return;

            PendingHits.Clear();
            double now = Runtime.GetServerTime(world);
            var entities = _damageQuery.ToEntityArray(Allocator.Temp);
            try
            {
                var yieldTi = Runtime.GetTypeIndex<YieldResourcesOnDamageTaken>();
                for (int i = 0; i < entities.Length; i++)
                {
                    Entity evEnt = entities[i];
                    if (!Gatherer.MarkDamageEventSeen(evEnt, now))
                        continue;

                    if (!Runtime.TryRead<DealDamageEvent>(em, evEnt, out var ev))
                        continue;

                    if (!Runtime.Exists(em, ev.Target) || !em.HasComponentRaw(ev.Target, yieldTi))
                        continue;

                    PendingHits.Add(new PendingDamageHit(evEnt, ev));
                }
            }
            finally
            {
                if (entities.IsCreated)
                    entities.Dispose();
            }

            if (PendingHits.Count > 0)
            {
                Gatherer.ProcessResourceDamageEvents(em, world, PendingHits);
                PendingHits.Clear();
            }
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Texts.TurkishCulture, Texts.RuntimeWarning, nameof(Striking), ex.Message));
        }
    }

    public static void Reset()
    {
        PendingHits.Clear();
        _queryInitialized = false;
        _queryWorld = null;
    }
}

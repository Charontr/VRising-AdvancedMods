using System;
using AdvancedLevelSystem.Preferences;
using AdvancedLevelSystem.Engine;
using AdvancedLevelSystem.Language;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM;
using Unity.Collections;
using Unity.Entities;

namespace AdvancedLevelSystem.Hooks;

// RESOURCE_NODE_BREAK_HOOK
[HarmonyPatch(typeof(YieldResourcesSystem_Dead), nameof(YieldResourcesSystem_Dead.OnUpdate))]
public static class Breaking
{
    public static ManualLogSource? Log { get; set; }

    [HarmonyPrefix]
    public static void Prefix(YieldResourcesSystem_Dead __instance)
    {
        if (!Options.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (!Runtime.IsServerWorld(world))
                return;

            var query = __instance.__query_1400280656_0;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;
            Entity[] snapshot;
            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                snapshot = new Entity[entities.Length];
                for (int i = 0; i < entities.Length; i++)
                    snapshot[i] = entities[i];
            }
            finally
            {
                if (entities.IsCreated)
                    entities.Dispose();
            }

            Gatherer.ProcessBrokenResourceNodesBatch(em, world, snapshot);
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Texts.TurkishCulture, Texts.RuntimeWarning, nameof(Breaking), ex.Message));
        }
    }
}

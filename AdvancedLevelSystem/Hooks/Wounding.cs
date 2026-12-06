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

namespace AdvancedLevelSystem.Hooks;

// WEAPON_AND_SPELL_STAT_CHANGE_HOOK
[HarmonyPatch(typeof(StatChangeSystem), nameof(StatChangeSystem.OnUpdate))]
public static class Wounding
{
    public static ManualLogSource? Log { get; set; }
    private static readonly List<PendingStatHit> StatBatch = new(64);

    [HarmonyPrefix]
    public static void Prefix(StatChangeSystem __instance)
    {
        if (!Options.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (!Runtime.IsServerWorld(world))
                return;

            var query = __instance._Query;
            if (query.IsEmptyIgnoreFilter)
                return;

            var em = __instance.EntityManager;

            StatBatch.Clear();
            var entities = query.ToEntityArray(Allocator.Temp);
            try
            {
                for (int i = 0; i < entities.Length; i++)
                {
                    if (Runtime.TryRead<StatChangeEvent>(em, entities[i], out var ev))
                        StatBatch.Add(new PendingStatHit(entities[i], ev));
                }
            }
            finally
            {
                if (entities.IsCreated)
                    entities.Dispose();
            }

            if (StatBatch.Count > 0)
            {
                Combatant.ProcessCombatStatChanges(em, world, StatBatch);
                StatBatch.Clear();
            }
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Texts.TurkishCulture, Texts.RuntimeWarning, nameof(Wounding), ex.Message));
        }
    }
}

// SERVER_HEARTBEAT_DOT_HOOK
[HarmonyPatch(typeof(ServerBootstrapSystem), nameof(ServerBootstrapSystem.OnUpdate))]
public static class ServerPulsePatch
{
    [HarmonyPostfix]
    public static void Postfix(ServerBootstrapSystem __instance)
    {
        if (!Options.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (Runtime.IsServerWorld(world))
            {
                Metamorph.TickMovement(__instance.EntityManager, world);
                Haste.TickServerWeaponSpeeds(__instance.EntityManager, world);
                Sorcerer.TickActiveSpellEffects(__instance.EntityManager, world);
                Artisan.TickRefinersAndSpecialStations(__instance.EntityManager, world);
                Architect.TickDeferredBuilds(__instance.EntityManager, world);
                Metamorph.TickShapeshiftAndCavalry(__instance.EntityManager, world);
                Nexus.Tick(__instance.EntityManager, world);
            }
        }
        catch (Exception ex)
        {
            Wounding.Log?.LogWarning(string.Format(Texts.TurkishCulture, Texts.RuntimeWarning, nameof(ServerPulsePatch), ex.Message));
        }
    }
}

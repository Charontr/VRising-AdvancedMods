using System;
using AdvancedLevelSystem.Engine;
using AdvancedLevelSystem.Language;
using AdvancedLevelSystem.Preferences;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM;
using ProjectM.Gameplay.Systems;

namespace AdvancedLevelSystem.Hooks;

// WORKSTATION_CRAFTING_HOOK
[HarmonyPatch(typeof(UpdateCraftingSystem), nameof(UpdateCraftingSystem.OnUpdate))]
public static class Crafting
{
    public static ManualLogSource? Log { get; set; }

    [HarmonyPrefix]
    public static void Prefix(UpdateCraftingSystem __instance)
    {
        if (!Options.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (Runtime.IsServerWorld(world))
                Artisan.BeforeUpdateCrafting(__instance.EntityManager, world, false);
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Texts.TurkishCulture, Texts.RuntimeWarning, nameof(Crafting), ex.Message));
        }
    }

    [HarmonyPostfix]
    public static void Postfix(UpdateCraftingSystem __instance)
    {
        if (!Options.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (Runtime.IsServerWorld(world))
            {
                Artisan.AfterUpdateCrafting(__instance.EntityManager, world);
                Artisan.TickRefinersAndSpecialStations(__instance.EntityManager, world);
                Nexus.Tick(__instance.EntityManager, world);
            }
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Texts.TurkishCulture, Texts.RuntimeWarning, nameof(Crafting), ex.Message));
        }
    }
}

// CHARACTER_INVENTORY_CRAFTING_HOOK
[HarmonyPatch(typeof(UpdateCharacterCraftingSystem), nameof(UpdateCharacterCraftingSystem.OnUpdate))]
public static class Handcrafting
{
    [HarmonyPrefix]
    public static void Prefix(UpdateCharacterCraftingSystem __instance)
    {
        if (!Options.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (Runtime.IsServerWorld(world))
                Artisan.BeforeUpdateCrafting(__instance.EntityManager, world, true);
        }
        catch (Exception ex)
        {
            Crafting.Log?.LogWarning(string.Format(Texts.TurkishCulture, Texts.RuntimeWarning, nameof(Handcrafting), ex.Message));
        }
    }

    [HarmonyPostfix]
    public static void Postfix(UpdateCharacterCraftingSystem __instance)
    {
        if (!Options.Instance.Enabled.Value)
            return;

        try
        {
            var world = __instance.World;
            if (Runtime.IsServerWorld(world))
                Artisan.AfterUpdateCrafting(__instance.EntityManager, world);
        }
        catch (Exception ex)
        {
            Crafting.Log?.LogWarning(string.Format(Texts.TurkishCulture, Texts.RuntimeWarning, nameof(Handcrafting), ex.Message));
        }
    }
}

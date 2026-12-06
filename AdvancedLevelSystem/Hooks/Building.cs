using System;
using AdvancedLevelSystem.Engine;
using AdvancedLevelSystem.Language;
using AdvancedLevelSystem.Preferences;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM;

namespace AdvancedLevelSystem.Hooks;

// CASTLE_BUILDING_HOOK
[HarmonyPatch(typeof(PlaceTileModelSystem), nameof(PlaceTileModelSystem.OnUpdate))]
public static class Building
{
    public static ManualLogSource? Log { get; set; }

    [HarmonyPrefix]
    public static void Prefix(PlaceTileModelSystem __instance)
    {
        if (!Options.Instance.Enabled.Value)
            return;

        try
        {
            if (Runtime.IsServerWorld(__instance.World))
                Architect.BeforePlaceTileModels(__instance);
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Texts.TurkishCulture, Texts.RuntimeWarning, nameof(Building), ex.Message));
        }
    }

    [HarmonyPostfix]
    public static void Postfix(PlaceTileModelSystem __instance)
    {
        if (!Options.Instance.Enabled.Value)
            return;

        try
        {
            if (Runtime.IsServerWorld(__instance.World))
                Architect.AfterPlaceTileModels(__instance);
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Texts.TurkishCulture, Texts.RuntimeWarning, nameof(Building), ex.Message));
        }
    }
}

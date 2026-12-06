using AdvancedLevelSystem.Engine;
using AdvancedLevelSystem.Preferences;
using HarmonyLib;
using ProjectM;

namespace AdvancedLevelSystem.Hooks;

// MOVEMENT_PREDICTION_PARITY
[HarmonyPatch(typeof(ShapeshiftSystem), nameof(ShapeshiftSystem.OnUpdate))]
public static class Motion
{
    [HarmonyPostfix]
    public static void Postfix(ShapeshiftSystem __instance)
    {
        if (!Options.Instance.Enabled.Value) return;
        try
        {
            Metamorph.TickMovement(__instance.EntityManager, __instance.World);
        }
        catch
        {
        }
    }
}

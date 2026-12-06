using System;
using AdvancedAssist.Core;
using AdvancedAssist.Localization;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM.Shared;

namespace AdvancedAssist.Patches;

// SERVER_PROCESS_LAUNCH_PATCH
[HarmonyPatch(typeof(StunProcess_PInvoke), nameof(StunProcess_PInvoke.Start))]
public static class Launcher
{
    public static ManualLogSource? Log { get; set; }

    [HarmonyPrefix]
    public static void Prefix(string fileName, out bool __state)
    {
        __state = false;
        try
        {
            if (!Bootstrap.IsServerExecutable(fileName))
                return;

            if (Log != null)
            {
                Bootstrap.EnsureLocalServerReady(Log, true);
                Log.LogInfo(Messages.ServerLaunchIntercepted);
            }

            Bootstrap.PushCleanDoorstopEnv();
            __state = true;
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Messages.TurkishCulture, Messages.ClientBootstrapWarning, "LauncherPrefix", ex.Message));
        }
    }

    [HarmonyPostfix]
    public static void Postfix(bool __state)
    {
        if (!__state)
            return;

        try
        {
            Bootstrap.PopDoorstopEnv();
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Messages.TurkishCulture, Messages.ClientBootstrapWarning, "LauncherPostfix", ex.Message));
        }
    }
}

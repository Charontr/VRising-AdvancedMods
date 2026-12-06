using System;
using AdvancedBosses.Engine;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM.Shared;

namespace AdvancedBosses.Interceptors;

// LOCAL_SERVER_LAUNCH_SYNC_HOOK
[HarmonyPatch(typeof(StunProcess_PInvoke), nameof(StunProcess_PInvoke.Start))]
public static class Gateway
{
    public static ManualLogSource? Log { get; set; }

    [HarmonyPrefix]
    public static void Prefix(string fileName)
    {
        if (!string.IsNullOrEmpty(fileName) && fileName.Contains("VRisingServer", StringComparison.OrdinalIgnoreCase))
            Bridge.SyncPluginToLocalServer(Log);
    }
}

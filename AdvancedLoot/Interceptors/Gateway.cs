using System;
using AdvancedLoot.Engine;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM;
using ProjectM.Shared;

namespace AdvancedLoot.Interceptors;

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

// SAVE_ON_EXIT_FLUSH_HOOK
[HarmonyPatch(typeof(GameBootstrap), nameof(GameBootstrap.SaveOnExit))]
public static class Shutdown
{
    [HarmonyPrefix]
    public static void Prefix()
    {
        try
        {
            Rebalancer.FlushIfDirty(true);
        }
        catch
        {
        }
    }
}

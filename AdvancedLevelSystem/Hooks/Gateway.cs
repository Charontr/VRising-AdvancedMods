using AdvancedLevelSystem.Engine;
using AdvancedLevelSystem.Language;
using BepInEx.Logging;
using HarmonyLib;
using ProjectM.Shared;

namespace AdvancedLevelSystem.Hooks;

// CLIENT_LOCAL_SERVER_GATEWAY
[HarmonyPatch(typeof(StunProcess_PInvoke), nameof(StunProcess_PInvoke.Start))]
public static class Gateway
{
    public static ManualLogSource? Log { get; set; }

    [HarmonyPrefix]
    public static void Prefix(string fileName, ref bool __state)
    {
        __state = false;
        if (!Serverboot.IsServerExecutable(fileName))
            return;

        if (Log != null)
        {
            Serverboot.SyncLocalServer(Log, true);
            Log.LogInfo(Texts.ServerLaunchSynced);
        }

        Serverboot.PushCleanDoorstopEnvironment();
        __state = true;
    }

    [HarmonyPostfix]
    public static void Postfix(bool __state)
    {
        if (__state)
            Serverboot.PopCleanDoorstopEnvironment();
    }
}

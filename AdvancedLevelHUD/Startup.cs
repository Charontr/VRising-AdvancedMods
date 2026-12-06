using System;
using System.Diagnostics;
using AdvancedLevelHUD.Customization;
using AdvancedLevelHUD.Triggers;
using AdvancedLevelHUD.Vocabulary;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace AdvancedLevelHUD;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class Startup : BasePlugin
{
    // METADATA
    public const string PluginGuid = "com.advancedlevel.hud";
    public const string PluginName = "AdvancedLevelHUD";
    public const string PluginVersion = "1.7.0";

    // STATE
    private Harmony? _harmony;

    // LIFECYCLE
    public override void Load()
    {
        Locale.Configure(Config);
        if (IsServerProcess())
        {
            Log.LogInfo(Captions.HudServerSkipped);
            return;
        }

        Layout.Initialize(Config);
        Conductor.Log = Log;

        _harmony = new Harmony(PluginGuid);
        ApplyPatchSafe(typeof(Conductor));
        ApplyPatchSafe(typeof(CursorMenuActivePatch));
        ApplyPatchSafe(typeof(CursorTypePatch));
        ApplyPatchSafe(typeof(CursorEnforcePatch));
        ApplyPatchSafe(typeof(InputSanitizePatch));
        ApplyPatchSafe(typeof(AbilityGuardPatch));

        Log.LogInfo(string.Format(Captions.Turkish, Captions.HudLoaded, Layout.Current.ToggleKeyName, Layout.DataDirectory));
    }

    private void ApplyPatchSafe(Type patchClass)
    {
        try
        {
            _harmony!.CreateClassProcessor(patchClass).Patch();
        }
        catch
        {
        }
    }

    public override bool Unload()
    {
        try
        {
            Layout.SaveToDisk();
            _harmony?.UnpatchSelf();
            Conductor.Teardown();
        }
        catch
        {
        }

        Log.LogInfo(Captions.HudUnloaded);
        return true;
    }

    private static bool IsServerProcess()
    {
        try
        {
            string procName = Process.GetCurrentProcess().ProcessName;
            return procName.Contains("Server", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}

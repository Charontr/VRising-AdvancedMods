using System;
using AdvancedBosses.Engine;
using AdvancedBosses.Interceptors;
using AdvancedBosses.Lexicon;
using AdvancedBosses.Tuning;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace AdvancedBosses;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class Loader : BasePlugin
{
    // METADATA
    public const string PluginGuid = "com.advancedbosses.mod";
    public const string PluginName = "AdvancedBosses";
    public const string PluginVersion = "1.3.0";

    // STATE
    private Harmony? _harmony;

    // LIFECYCLE
    public override void Load()
    {
        Locale.Configure(Config);
        var knobs = new Knobs(Config);
        _harmony = new Harmony(PluginGuid);

        if (!Bridge.IsServerProcess())
        {
            Gateway.Log = Log;
            Bridge.SyncPluginToLocalServer(Log);
            ApplyPatchSafe(typeof(Gateway));
            Log.LogInfo(Phrases.ClientLoaded);
            return;
        }

        Drops.Log = Log;
        Spawns.Log = Log;
        Deaths.Log = Log;

        ApplyPatchSafe(typeof(Spawns));
        ApplyPatchSafe(typeof(Deaths));

        Log.LogInfo(string.Format(Phrases.Turkish, Phrases.ServerLoaded, knobs.DataDirectory));
    }

    public override bool Unload()
    {
        try
        {
            _harmony?.UnpatchSelf();
        }
        catch
        {
        }

        Sanctums.Reset();
        Empowerment.Reset();
        Patrols.Reset();
        Nemesis.Reset();
        Nexus.Reset();
        Drops.Reset();
        Spawns.Reset();
        Deaths.Reset();
        Bridge.Reset();

        Log.LogInfo(Phrases.ServerUnloaded);
        return true;
    }

    private void ApplyPatchSafe(Type patchClass)
    {
        try
        {
            _harmony!.CreateClassProcessor(patchClass).Patch();
        }
        catch (Exception ex)
        {
            Log.LogError(string.Format(Phrases.Turkish, Phrases.PatchFailed, patchClass.Name, ex.Message));
        }
    }
}

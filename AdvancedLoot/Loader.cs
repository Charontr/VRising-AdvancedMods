using System;
using AdvancedLoot.Engine;
using AdvancedLoot.Interceptors;
using AdvancedLoot.Lexicon;
using AdvancedLoot.Tuning;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace AdvancedLoot;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class Loader : BasePlugin
{
    // METADATA
    public const string PluginGuid = "com.advancedloot.mod";
    public const string PluginName = "AdvancedLoot";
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

        Containers.Log = Log;
        Elites.Log = Log;
        ApplyPatchSafe(typeof(Containers));
        ApplyPatchSafe(typeof(Elites));
        ApplyPatchSafe(typeof(Pulse));
        ApplyPatchSafe(typeof(Shutdown));

        Log.LogInfo(string.Format(Phrases.Turkish, Phrases.ServerLoaded, knobs.DataDirectory));
    }

    public override bool Unload()
    {
        int saved = Rebalancer.ProcessedCount;
        try
        {
            _harmony?.UnpatchSelf();
        }
        catch
        {
        }

        Rebalancer.Reset();
        Context.Reset();
        Elites.Reset();
        Pulse.Reset();
        Classifier.Reset();
        Regions.Reset();
        Bridge.Reset();

        Log.LogInfo(string.Format(Phrases.Turkish, Phrases.ServerUnloaded, saved));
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

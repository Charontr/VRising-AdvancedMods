using System;
using AdvancedLevelSystem.Engine;
using AdvancedLevelSystem.Hooks;
using AdvancedLevelSystem.Language;
using AdvancedLevelSystem.Persistence;
using AdvancedLevelSystem.Preferences;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace AdvancedLevelSystem;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class Entrypoint : BasePlugin
{
    // METADATA
    public const string PluginGuid = "com.advancedlevel.system";
    public const string PluginName = "AdvancedLevelSystem";
    public const string PluginVersion = "1.10.0";

    // STATE
    private Harmony? _harmony;
    private Store? _store;
    private Channel? _channel;

    // LIFECYCLE
    public override void Load()
    {
        Locale.Configure(Config);
        var options = new Options(Config);
        _harmony = new Harmony(PluginGuid);

        if (!Serverboot.IsServerProcess())
        {
            Gateway.Log = Log;
            Floating.Log = Log;
            _channel = new Channel(options.DataDirectory, false);
            Serverboot.SyncLocalServer(Log, false);
            ApplyPatchSafe(typeof(Motion));
            ApplyPatchSafe(typeof(Gateway));
            ApplyPatchSafe(typeof(Floating));
            ApplyPatchSafe(typeof(Stations));
            ApplyPatchSafe(typeof(StationWorkstations));
            ApplyPatchSafe(typeof(StationRecipes));
            Log.LogInfo(string.Format(Texts.TurkishCulture, Texts.ClientBridgeReady, options.DataDirectory));
            return;
        }

        _channel = new Channel(options.DataDirectory, true);
        _store = new Store(Log, options);

        Striking.Log = Log;
        Breaking.Log = Log;
        Angling.Log = Log;
        Wounding.Log = Log;
        Slaying.Log = Log;
        Crafting.Log = Log;
        Building.Log = Log;
        Commands.Log = Log;

        ApplyPatchSafe(typeof(Motion));
        ApplyPatchSafe(typeof(Striking));
        ApplyPatchSafe(typeof(Breaking));
        ApplyPatchSafe(typeof(Angling));
        ApplyPatchSafe(typeof(AnglingBuffApplyPatch));
        ApplyPatchSafe(typeof(AnglingBuffDestroyPatch));
        ApplyPatchSafe(typeof(AnglingInventoryPatch));
        ApplyPatchSafe(typeof(AnglingSpotPatch));
        ApplyPatchSafe(typeof(Wounding));
        ApplyPatchSafe(typeof(ServerPulsePatch));
        ApplyPatchSafe(typeof(Slaying));
        ApplyPatchSafe(typeof(VBloodExtractPatch));
        ApplyPatchSafe(typeof(Crafting));
        ApplyPatchSafe(typeof(Handcrafting));
        ApplyPatchSafe(typeof(Building));
        ApplyPatchSafe(typeof(Commands));

        Log.LogInfo(string.Format(Texts.TurkishCulture, Texts.ServerSystemLoaded, options.DataDirectory));
    }

    public override bool Unload()
    {
        int count = _store?.PlayerCount ?? 0;

        try
        {
            _harmony?.UnpatchSelf();
        }
        catch
        {
        }

        _store?.Dispose();
        _channel?.Dispose();
        Floating.Reset();
        Stations.Reset();
        Striking.Reset();
        Gatherer.Reset();
        Combatant.Reset();
        Haste.Reset();
        Sorcerer.Reset();
        Artisan.Reset();
        Architect.Reset();
        Metamorph.Reset();
        Slaying.Reset();
        Runtime.Reset();

        if (_store != null)
            Log.LogInfo(string.Format(Texts.TurkishCulture, Texts.ServerSystemUnloaded, count));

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
            Log.LogError(string.Format(Texts.TurkishCulture, Texts.PatchError, patchClass.Name, ex.Message));
        }
    }
}

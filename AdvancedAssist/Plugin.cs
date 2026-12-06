using System;
using AdvancedAssist.Configuration;
using AdvancedAssist.Core;
using AdvancedAssist.Localization;
using AdvancedAssist.Patches;
using AdvancedAssist.Storage;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace AdvancedAssist;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class Plugin : BasePlugin
{
    // METADATA
    public const string PluginGuid = "com.advancedlevel.assist";
    public const string PluginName = "AdvancedAssist";
    public const string PluginVersion = "1.3.0";

    // STATE
    private Harmony? _harmony;
    private Recorder? _recorder;

    // LIFECYCLE
    public override void Load()
    {
        Locale.Configure(Config);
        var settings = new Settings(Config);
        _harmony = new Harmony(PluginGuid);

        if (!Bootstrap.IsServerProcess())
        {
            Launcher.Log = Log;
            Bootstrap.EnsureLocalServerReady(Log, false);
            ApplySafePatch(typeof(Launcher));
            Log.LogInfo(string.Format(Messages.TurkishCulture, Messages.ClientBootstrapReady, settings.OutputDirectory));
            return;
        }

        _recorder = new Recorder(Log, settings);

        ApplySafePatch(typeof(DealDamageCapturePatch));
        ApplySafePatch(typeof(Combat));
        ApplySafePatch(typeof(Harvest));
        ApplySafePatch(typeof(Mortality));
        ApplySafePatch(typeof(UnitKillPatch));
        ApplySafePatch(typeof(EntityDestroyPatch));
        ApplySafePatch(typeof(VBloodConsumePatch));
        ApplySafePatch(typeof(Inventory));
        ApplySafePatch(typeof(ItemPickupPatch));
        ApplySafePatch(typeof(EquipmentChangePatch));
        ApplySafePatch(typeof(Abilities));
        ApplySafePatch(typeof(Spawning));
        ApplySafePatch(typeof(BestiaryBootstrapPatch));

        Log.LogInfo(string.Format(Messages.TurkishCulture, Messages.ServerRecorderLoaded, settings.OutputDirectory));
    }

    public override bool Unload()
    {
        long total = _recorder?.TotalRecorded ?? 0;

        try
        {
            _harmony?.UnpatchSelf();
        }
        catch
        {
        }

        _recorder?.Dispose();
        Bestiary.Reset();
        Correlation.Clear();
        Worlds.Reset();

        if (_recorder != null)
            Log.LogInfo(string.Format(Messages.TurkishCulture, Messages.PluginUnloaded, total.ToString("N0", Messages.TurkishCulture)));

        return true;
    }

    private void ApplySafePatch(Type patchType)
    {
        try
        {
            _harmony!.CreateClassProcessor(patchType).Patch();
        }
        catch (Exception ex)
        {
            Log.LogError(string.Format(Messages.TurkishCulture, Messages.PatchFailed, patchType.Name, ex.Message));
        }
    }
}

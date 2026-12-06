using System;
using AdvancedFollowers.Companions;
using AdvancedFollowers.Interceptors;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Reliquary;
using AdvancedFollowers.Roster;
using AdvancedFollowers.Tuning;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace AdvancedFollowers;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class Loader : BasePlugin
{
    // METADATA
    public const string PluginGuid = "com.advancedfollowers.mod";
    public const string PluginName = "AdvancedFollowers";
    public const string PluginVersion = "1.7.0";

    // STATE
    private Harmony? _harmony;
    private Vault? _vault;

    // LIFECYCLE
    public override void Load()
    {
        Locale.Configure(Config);
        var knobs = new Knobs(Config);
        _harmony = new Harmony(PluginGuid);

        if (!Bridge.IsServerProcess())
        {
            Keybinds.Initialize(knobs.DataDirectory);
            Overseer.Log = Log;
            LocalServerLaunchPatch.Log = Log;

            Bridge.SyncPluginToLocalServer(Log);
            ApplyPatchSafe(typeof(LocalServerLaunchPatch));
            ApplyPatchSafe(typeof(Overseer));
            ApplyPatchSafe(typeof(CursorMenuActivePatch));
            ApplyPatchSafe(typeof(CursorTypePatch));
            ApplyPatchSafe(typeof(CursorEnforcePatch));
            ApplyPatchSafe(typeof(InputSanitizePatch));
            ApplyPatchSafe(typeof(AbilityGuardPatch));

            Log.LogInfo(string.Format(
                Phrases.Turkish,
                Phrases.ClientLoaded,
                Keybinds.Config.SummonKey,
                Keybinds.Config.StanceKey,
                Keybinds.Config.FocusKey,
                Keybinds.Config.PanelKey));
            return;
        }

        _vault = new Vault(knobs.DataDirectory, Log);

        Captures.Log = Log;
        Battles.Log = Log;
        Orders.Log = Log;

        ApplyPatchSafe(typeof(Captures));
        ApplyPatchSafe(typeof(Battles));
        ApplyPatchSafe(typeof(StateTransitionPatch));
        ApplyPatchSafe(typeof(CombatBuffPatch));
        ApplyPatchSafe(typeof(CombatBuffDestroyPatch));
        ApplyPatchSafe(typeof(DisconnectPatch));
        ApplyPatchSafe(typeof(SaveExitPatch));
        ApplyPatchSafe(typeof(CastSignalPatch));
        ApplyPatchSafe(typeof(CompanionPulsePatch));
        ApplyPatchSafe(typeof(Orders));
        ApplyPatchSafe(typeof(SpawnCompletionPatch));

        Log.LogInfo(string.Format(Phrases.Turkish, Phrases.ServerLoaded, knobs.DataDirectory));
    }

    public override bool Unload()
    {
        int savedCount = _vault?.ProfileCount ?? 0;

        try
        {
            _harmony?.UnpatchSelf();
        }
        catch
        {
        }

        _vault?.Dispose();
        Overseer.Reset();
        Summoner.Reset();
        Reflexes.Reset();
        Arsenal.Reset();
        Guardian.Reset();
        Auras.Reset();
        Captures.Reset();
        Bridge.Reset();

        if (_vault != null)
            Log.LogInfo(string.Format(Phrases.Turkish, Phrases.ServerUnloaded, savedCount));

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

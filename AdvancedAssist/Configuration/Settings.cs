using AdvancedAssist.Core;
using AdvancedAssist.Localization;
using BepInEx.Configuration;

namespace AdvancedAssist.Configuration;

public sealed class Settings
{
    // SINGLETON
    public static Settings Instance { get; private set; } = null!;

    // ENTRIES
    public ConfigEntry<bool> Enabled { get; }
    public ConfigEntry<bool> PlayerRelatedOnly { get; }
    public ConfigEntry<bool> IncludeComponentDump { get; }
    public ConfigEntry<bool> RecordAbilityCasts { get; }
    public ConfigEntry<bool> RecordInventoryChanges { get; }
    public ConfigEntry<bool> RecordBloodChanges { get; }
    public ConfigEntry<bool> RecordAllDestroys { get; }
    public ConfigEntry<int> FlushIntervalSeconds { get; }

    public string OutputDirectory { get; }

    // INITIALIZATION
    public Settings(ConfigFile config)
    {
        Enabled = config.Bind(
            Messages.CfgSectionGeneral,
            "Enabled",
            false,
            Messages.CfgEnabledDesc);

        PlayerRelatedOnly = config.Bind(
            Messages.CfgSectionFilters,
            "PlayerRelatedOnly",
            true,
            Messages.CfgPlayerRelatedOnlyDesc);

        IncludeComponentDump = config.Bind(
            Messages.CfgSectionFilters,
            "IncludeComponentDump",
            false,
            Messages.CfgIncludeComponentDumpDesc);

        RecordAbilityCasts = config.Bind(
            Messages.CfgSectionFilters,
            "RecordAbilityCasts",
            true,
            Messages.CfgRecordAbilityCastsDesc);

        RecordInventoryChanges = config.Bind(
            Messages.CfgSectionFilters,
            "RecordInventoryChanges",
            true,
            Messages.CfgRecordInventoryChangesDesc);

        RecordBloodChanges = config.Bind(
            Messages.CfgSectionFilters,
            "RecordBloodChanges",
            false,
            Messages.CfgRecordBloodChangesDesc);

        RecordAllDestroys = config.Bind(
            Messages.CfgSectionFilters,
            "RecordAllDestroys",
            false,
            Messages.CfgRecordAllDestroysDesc);

        FlushIntervalSeconds = config.Bind(
            Messages.CfgSectionStorage,
            "FlushIntervalSeconds",
            1,
            Messages.CfgFlushIntervalSecondsDesc);

        OutputDirectory = Bootstrap.ResolveSharedDataDirectory();
        Instance = this;
    }
}

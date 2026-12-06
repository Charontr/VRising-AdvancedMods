using System.IO;
using AdvancedLevelSystem.Engine;
using AdvancedLevelSystem.Language;
using BepInEx.Configuration;

namespace AdvancedLevelSystem.Preferences;

public sealed class Options
{
    // SINGLETON
    public static Options Instance { get; private set; } = null!;

    // ENTRIES
    public ConfigEntry<bool> Enabled { get; }
    public ConfigEntry<int> BaseLevelXp { get; }
    public ConfigEntry<float> GlobalXpMultiplier { get; }
    public ConfigEntry<float> VBloodBonusMultiplier { get; }
    public ConfigEntry<float> SkullMobBonusMultiplier { get; }
    public ConfigEntry<float> EliteMobBonusMultiplier { get; }
    public ConfigEntry<bool> ShowXpFloatingText { get; }
    public ConfigEntry<bool> ShowBonusResourceFloatingText { get; }
    public ConfigEntry<bool> ShowLevelUpFloatingText { get; }
    public ConfigEntry<bool> ShowProcFloatingText { get; }
    public ConfigEntry<float> MultiHarvestBaseRadius { get; }
    public ConfigEntry<float> MultiHarvestBonusRadius { get; }
    public ConfigEntry<int> MultiHarvestMaxTargets { get; }
    public string DataDirectory { get; }

    // INITIALIZATION
    public Options(ConfigFile config)
    {
        Enabled = config.Bind("Genel", "Enabled", true, Texts.DescEnabled);
        BaseLevelXp = config.Bind("Denge", "BaseLevelXp", 75, Texts.DescBaseXp);
        GlobalXpMultiplier = config.Bind("Denge", "GlobalXpMultiplier", 1.0f, Texts.DescGlobalXpMultiplier);
        VBloodBonusMultiplier = config.Bind("Denge", "VBloodBonusMultiplier", 1.0f, Texts.DescVBloodBonusMultiplier);
        SkullMobBonusMultiplier = config.Bind("Denge", "SkullMobBonusMultiplier", 1.0f, Texts.DescSkullBonusMultiplier);
        EliteMobBonusMultiplier = config.Bind("Denge", "EliteMobBonusMultiplier", 1.0f, Texts.DescEliteBonusMultiplier);
        ShowXpFloatingText = config.Bind("KayanYazilar", "ShowXpFloatingText", true, Texts.DescShowXpFloating);
        ShowBonusResourceFloatingText = config.Bind("KayanYazilar", "ShowBonusResourceFloatingText", true, Texts.DescShowBonusResFloating);
        ShowLevelUpFloatingText = config.Bind("KayanYazilar", "ShowLevelUpFloatingText", true, Texts.DescShowLevelUpFloating);
        ShowProcFloatingText = config.Bind("KayanYazilar", "ShowProcFloatingText", true, Texts.DescShowProcFloating);
        MultiHarvestBaseRadius = config.Bind("Toplama", "MultiHarvestBaseRadius", 5.5f, Texts.DescMultiHarvestBaseRadius);
        MultiHarvestBonusRadius = config.Bind("Toplama", "MultiHarvestBonusRadius", 4.5f, Texts.DescMultiHarvestBonusRadius);
        MultiHarvestMaxTargets = config.Bind("Toplama", "MultiHarvestMaxTargets", 8, Texts.DescMultiHarvestMaxTargets);

        DataDirectory = Serverboot.ResolveSharedDataDirectory();
        Directory.CreateDirectory(DataDirectory);
        Instance = this;
    }
}

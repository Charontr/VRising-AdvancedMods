using System.IO;
using AdvancedFollowers.Lexicon;
using BepInEx;
using BepInEx.Configuration;

namespace AdvancedFollowers.Tuning;

public sealed class Knobs
{
    // SINGLETON
    public static Knobs Instance { get; private set; } = null!;

    // PATHS
    public string DataDirectory { get; }

    // ENTRIES
    public ConfigEntry<bool> Enabled { get; }
    public ConfigEntry<int> MaxPoolSize { get; }
    public ConfigEntry<double> MobBaseCapturePercent { get; }
    public ConfigEntry<double> MobCapturePerFiveLevels { get; }
    public ConfigEntry<double> VBloodBaseCapturePercent { get; }
    public ConfigEntry<double> VBloodCapturePerFiveLevels { get; }
    public ConfigEntry<double> ShinyChancePercent { get; }
    public ConfigEntry<int> DefaultCaptureTargetMode { get; }
    public ConfigEntry<int> DefaultCaptureMinLevel { get; }
    public ConfigEntry<int> DeathCooldownSeconds { get; }
    public ConfigEntry<double> DeathXpLossPercent { get; }
    public ConfigEntry<int> SummonDismissCooldownSeconds { get; }
    public ConfigEntry<float> LeashTeleportMeters { get; }
    public ConfigEntry<float> OutOfCombatDelaySeconds { get; }
    public ConfigEntry<float> OutOfCombatRegenPercentPerSec { get; }
    public ConfigEntry<int> MaxSpiritLevel { get; }
    public ConfigEntry<int> PrestigeMinLevel { get; }
    public ConfigEntry<bool> HumanLikeDodgeEnabled { get; }
    public ConfigEntry<bool> RangedKitingEnabled { get; }

    // INITIALIZATION
    public Knobs(ConfigFile cfg)
    {
        DataDirectory = ResolveSharedDataDirectory();
        Directory.CreateDirectory(DataDirectory);

        Enabled = cfg.Bind(Phrases.SecGeneral, "Enabled", true, Phrases.DescEnabled);
        MaxPoolSize = cfg.Bind(Phrases.SecGeneral, "MaxPoolSize", 5, Phrases.DescMaxPool);

        MobBaseCapturePercent = cfg.Bind(Phrases.SecCapture, "MobBaseCapturePercent", 10.0, Phrases.DescMobBaseChance);
        MobCapturePerFiveLevels = cfg.Bind(Phrases.SecCapture, "MobCapturePerFiveLevels", 2.0, Phrases.DescMobStepChance);
        VBloodBaseCapturePercent = cfg.Bind(Phrases.SecCapture, "VBloodBaseCapturePercent", 5.0, Phrases.DescVBloodBaseChance);
        VBloodCapturePerFiveLevels = cfg.Bind(Phrases.SecCapture, "VBloodCapturePerFiveLevels", 1.0, Phrases.DescVBloodStepChance);
        ShinyChancePercent = cfg.Bind(Phrases.SecCapture, "ShinyChancePercent", 10.0, Phrases.DescShinyChance);
        DefaultCaptureTargetMode = cfg.Bind(Phrases.SecCapture, "DefaultCaptureTargetMode", 0, Phrases.DescDefaultCaptureTargetMode);
        DefaultCaptureMinLevel = cfg.Bind(Phrases.SecCapture, "DefaultCaptureMinLevel", 1, Phrases.DescDefaultCaptureMinLevel);

        DeathCooldownSeconds = cfg.Bind(Phrases.SecProgression, "DeathCooldownSeconds", 60, Phrases.DescDeathCooldown);
        DeathXpLossPercent = cfg.Bind(Phrases.SecProgression, "DeathXpLossPercent", 5.0, Phrases.DescDeathXpLossPercent);
        MaxSpiritLevel = cfg.Bind(Phrases.SecProgression, "MaxSpiritLevel", 100, Phrases.DescMaxSpiritLevel);
        PrestigeMinLevel = cfg.Bind(Phrases.SecProgression, "PrestigeMinLevel", 50, Phrases.DescPrestigeMinLevel);

        SummonDismissCooldownSeconds = cfg.Bind(Phrases.SecBehavior, "SummonDismissCooldownSeconds", 0, Phrases.DescSummonDismissCooldown);
        LeashTeleportMeters = cfg.Bind(Phrases.SecBehavior, "LeashTeleportMeters", 125f, Phrases.DescLeashMeters);
        OutOfCombatDelaySeconds = cfg.Bind(Phrases.SecBehavior, "OutOfCombatDelaySeconds", 5.0f, Phrases.DescOutCombatDelay);
        OutOfCombatRegenPercentPerSec = cfg.Bind(Phrases.SecBehavior, "OutOfCombatRegenPercentPerSec", 3.5f, Phrases.DescOutCombatRegen);
        HumanLikeDodgeEnabled = cfg.Bind(Phrases.SecBehavior, "HumanLikeDodgeEnabled", true, Phrases.DescDodgeEnabled);
        RangedKitingEnabled = cfg.Bind(Phrases.SecBehavior, "RangedKitingEnabled", true, Phrases.DescRangedKitingEnabled);

        Instance = this;
    }

    public static string ResolveSharedDataDirectory()
    {
        string gameRoot = Paths.GameRootPath;
        if (!string.IsNullOrWhiteSpace(gameRoot))
        {
            string trimmed = gameRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string folderName = Path.GetFileName(trimmed);
            if (string.Equals(folderName, "VRising_Server", System.StringComparison.OrdinalIgnoreCase))
            {
                string? parent = Path.GetDirectoryName(trimmed);
                if (!string.IsNullOrEmpty(parent))
                    gameRoot = parent;
            }

            return Path.Combine(gameRoot, "BepInEx", "AdvancedFollowersData");
        }

        return Path.Combine(Paths.BepInExRootPath, "AdvancedFollowersData");
    }
}

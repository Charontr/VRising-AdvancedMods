using System.IO;
using BepInEx;
using BepInEx.Configuration;

namespace AdvancedBosses.Tuning;

public sealed class Knobs
{
    // SINGLETON
    public static Knobs Instance { get; private set; } = null!;

    // ENTRIES
    public ConfigEntry<bool> Enabled { get; }
    public ConfigEntry<bool> EnableVBloodScaling { get; }
    public ConfigEntry<bool> EnableVBloodDrops { get; }
    public ConfigEntry<bool> EnablePatrolMiniBosses { get; }

    public ConfigEntry<float> Tier1HealthMult { get; }
    public ConfigEntry<float> Tier1PowerMult { get; }
    public ConfigEntry<float> Tier1SpeedMult { get; }

    public ConfigEntry<float> Tier2HealthMult { get; }
    public ConfigEntry<float> Tier2PowerMult { get; }
    public ConfigEntry<float> Tier2SpeedMult { get; }
    public ConfigEntry<int> Tier2CcBonus { get; }

    public ConfigEntry<float> Tier3HealthMult { get; }
    public ConfigEntry<float> Tier3PowerMult { get; }
    public ConfigEntry<float> Tier3SpeedMult { get; }
    public ConfigEntry<float> Tier3DamageReductionBonus { get; }

    public ConfigEntry<float> Tier4HealthMult { get; }
    public ConfigEntry<float> Tier4PowerMult { get; }
    public ConfigEntry<float> Tier4SpeedMult { get; }
    public ConfigEntry<float> Tier4DamageReductionBonus { get; }

    public ConfigEntry<float> PatrolMiniBossChance { get; }
    public ConfigEntry<int> MaxActiveMiniBosses { get; }
    public ConfigEntry<float> MiniBossMinSpacing { get; }
    public ConfigEntry<int> MiniBossLevelBonus { get; }
    public ConfigEntry<float> MiniBossHealthMult { get; }
    public ConfigEntry<float> MiniBossPowerMult { get; }
    public ConfigEntry<float> MiniBossSpeedMult { get; }

    public ConfigEntry<bool> EnableNemesisSystem { get; }
    public ConfigEntry<int> MaxActiveNemesis { get; }
    public ConfigEntry<int> NemesisLevelBonus { get; }
    public ConfigEntry<float> NemesisHealthMult { get; }
    public ConfigEntry<float> NemesisPowerMult { get; }

    public string DataDirectory { get; }

    // INITIALIZATION
    public Knobs(ConfigFile config)
    {
        Enabled = config.Bind("Genel", "Enabled", true, global::AdvancedBosses.Locale.Get("AdvancedBosses modunu etkinleştirir."));
        EnableVBloodScaling = config.Bind("Genel", "EnableVBloodScaling", true, global::AdvancedBosses.Locale.Get("V-Kanı bosslarının kademeli güçlendirmesini açar."));
        EnableVBloodDrops = config.Bind("Genel", "EnableVBloodDrops", true, global::AdvancedBosses.Locale.Get("V-Kanı bosslarından doğrudan yere doğal ganimet düşmesini açar."));
        EnablePatrolMiniBosses = config.Bind("Genel", "EnablePatrolMiniBosses", true, global::AdvancedBosses.Locale.Get("Haritada dolaşan devriye gruplarına dengeli Mini-Boss terfisi ekler."));

        Tier1HealthMult = config.Bind("VKaniKademe1", "HealthMultiplier", 1.25f, global::AdvancedBosses.Locale.Get("Sv. 10-37 V-Kanı can çarpanı."));
        Tier1PowerMult = config.Bind("VKaniKademe1", "PowerMultiplier", 1.14f, global::AdvancedBosses.Locale.Get("Sv. 10-37 V-Kanı fiziksel ve büyü gücü çarpanı."));
        Tier1SpeedMult = config.Bind("VKaniKademe1", "AttackSpeedMultiplier", 1.06f, global::AdvancedBosses.Locale.Get("Sv. 10-37 V-Kanı saldırı/yetenek hızı çarpanı."));

        Tier2HealthMult = config.Bind("VKaniKademe2", "HealthMultiplier", 1.35f, global::AdvancedBosses.Locale.Get("Sv. 38-57 V-Kanı can çarpanı."));
        Tier2PowerMult = config.Bind("VKaniKademe2", "PowerMultiplier", 1.20f, global::AdvancedBosses.Locale.Get("Sv. 38-57 V-Kanı fiziksel ve büyü gücü çarpanı."));
        Tier2SpeedMult = config.Bind("VKaniKademe2", "AttackSpeedMultiplier", 1.10f, global::AdvancedBosses.Locale.Get("Sv. 38-57 V-Kanı saldırı/yetenek hızı çarpanı."));
        Tier2CcBonus = config.Bind("VKaniKademe2", "CCReductionBonus", 8, global::AdvancedBosses.Locale.Get("Sv. 38-57 V-Kanı kitle kontrol azaltma bonusu."));

        Tier3HealthMult = config.Bind("VKaniKademe3", "HealthMultiplier", 1.45f, global::AdvancedBosses.Locale.Get("Sv. 58-73 V-Kanı can çarpanı."));
        Tier3PowerMult = config.Bind("VKaniKademe3", "PowerMultiplier", 1.24f, global::AdvancedBosses.Locale.Get("Sv. 58-73 V-Kanı fiziksel ve büyü gücü çarpanı."));
        Tier3SpeedMult = config.Bind("VKaniKademe3", "AttackSpeedMultiplier", 1.12f, global::AdvancedBosses.Locale.Get("Sv. 58-73 V-Kanı saldırı/yetenek hızı çarpanı."));
        Tier3DamageReductionBonus = config.Bind("VKaniKademe3", "DamageReductionBonus", 0.06f, global::AdvancedBosses.Locale.Get("Sv. 58-73 V-Kanı hasar azaltma bonusu."));

        Tier4HealthMult = config.Bind("VKaniKademe4", "HealthMultiplier", 1.55f, global::AdvancedBosses.Locale.Get("Sv. 74+ V-Kanı can çarpanı."));
        Tier4PowerMult = config.Bind("VKaniKademe4", "PowerMultiplier", 1.28f, global::AdvancedBosses.Locale.Get("Sv. 74+ V-Kanı fiziksel ve büyü gücü çarpanı."));
        Tier4SpeedMult = config.Bind("VKaniKademe4", "AttackSpeedMultiplier", 1.15f, global::AdvancedBosses.Locale.Get("Sv. 74+ V-Kanı saldırı/yetenek hızı çarpanı."));
        Tier4DamageReductionBonus = config.Bind("VKaniKademe4", "DamageReductionBonus", 0.10f, global::AdvancedBosses.Locale.Get("Sv. 74+ V-Kanı hasar azaltma bonusu."));

        PatrolMiniBossChance = config.Bind("DevriyeMiniBoss", "SpawnChance", 0.08f, global::AdvancedBosses.Locale.Get("Yeni bir devriye grubundan Mini-Boss çıkma olasılığı."));
        MaxActiveMiniBosses = config.Bind("DevriyeMiniBoss", "MaxActiveMapWide", 12, global::AdvancedBosses.Locale.Get("Harita genelinde aynı anda aktif olabilecek en fazla Mini-Boss sayısı."));
        MiniBossMinSpacing = config.Bind("DevriyeMiniBoss", "MinSpacingMeters", 180f, global::AdvancedBosses.Locale.Get("İki aktif Mini-Boss arasındaki minimum mesafe."));
        MiniBossLevelBonus = config.Bind("DevriyeMiniBoss", "LevelBonus", 3, global::AdvancedBosses.Locale.Get("Mini-Boss terfisinde eklenecek seviye artışı."));
        MiniBossHealthMult = config.Bind("DevriyeMiniBoss", "HealthMultiplier", 1.85f, global::AdvancedBosses.Locale.Get("Mini-Boss azami can çarpanı."));
        MiniBossPowerMult = config.Bind("DevriyeMiniBoss", "PowerMultiplier", 1.26f, global::AdvancedBosses.Locale.Get("Mini-Boss fiziksel ve büyü gücü çarpanı."));
        MiniBossSpeedMult = config.Bind("DevriyeMiniBoss", "AttackSpeedMultiplier", 1.10f, global::AdvancedBosses.Locale.Get("Mini-Boss saldırı/yetenek hızı çarpanı."));

        EnableNemesisSystem = config.Bind("IntikamciNemesis", "EnableNemesisSystem", true, global::AdvancedBosses.Locale.Get("Oyuncuyu öldüren yaratıkların bölgede güçlenip İntikamcı (Nemesis) olmasına izin verir."));
        MaxActiveNemesis = config.Bind("IntikamciNemesis", "MaxActiveNemesis", 6, global::AdvancedBosses.Locale.Get("Harita genelinde aynı anda bulunabilecek azami İntikamcı yaratık sayısı."));
        NemesisLevelBonus = config.Bind("IntikamciNemesis", "LevelBonusPerRank", 4, global::AdvancedBosses.Locale.Get("İntikamcı kademesi başına eklenecek seviye artışı."));
        NemesisHealthMult = config.Bind("IntikamciNemesis", "BaseHealthMultiplier", 1.60f, global::AdvancedBosses.Locale.Get("Kademe 1 İntikamcı azami can çarpanı."));
        NemesisPowerMult = config.Bind("IntikamciNemesis", "BasePowerMultiplier", 1.22f, global::AdvancedBosses.Locale.Get("Kademe 1 İntikamcı fiziksel ve büyü gücü çarpanı."));

        DataDirectory = Path.Combine(Paths.BepInExRootPath, "AdvancedBossesData");
        Directory.CreateDirectory(DataDirectory);
        Instance = this;
    }
}

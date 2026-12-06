using System.IO;
using BepInEx;
using BepInEx.Configuration;

namespace AdvancedLoot.Tuning;

public sealed class Knobs
{
    // SINGLETON
    public static Knobs Instance { get; private set; } = null!;

    // ENTRIES
    public ConfigEntry<bool> Enabled { get; }
    public ConfigEntry<bool> ScanExistingOnStartup { get; }
    public ConfigEntry<bool> StripTrashFromGolden { get; }
    public ConfigEntry<bool> StripTrashFromHighTiers { get; }
    public ConfigEntry<bool> GoldenExtraNativeRoll { get; }
    public ConfigEntry<float> StandardEquipChance { get; }
    public ConfigEntry<float> ReinforcedEquipChance { get; }
    public ConfigEntry<float> GoldenEquipChance { get; }
    public ConfigEntry<bool> EnableSmartLootContext { get; }
    public ConfigEntry<float> EliteContextDropChance { get; }
    public string DataDirectory { get; }

    // INITIALIZATION
    public Knobs(ConfigFile config)
    {
        Enabled = config.Bind(
            "Genel",
            "Enabled",
            true,
            global::AdvancedLoot.Locale.Get("AdvancedLoot dünya sandığı dengeleme sistemini etkinleştirir."));

        ScanExistingOnStartup = config.Bind(
            "Genel",
            "ScanExistingOnStartup",
            true,
            global::AdvancedLoot.Locale.Get("Sunucu açılışında haritada önceden doğmuş açılmamış dünya sandıklarını bir kez dengeler."));

        StripTrashFromGolden = config.Bind(
            "Temizlik",
            "StripTrashFromGolden",
            true,
            global::AdvancedLoot.Locale.Get("Altın sandıklardaki düşük seviyeli ham çöp eşyaları temizler."));

        StripTrashFromHighTiers = config.Bind(
            "Temizlik",
            "StripTrashFromHighTiers",
            true,
            global::AdvancedLoot.Locale.Get("Kademe 2, 3 ve 4 bölgelerindeki güçlendirilmiş ve altın sandıklardan ham çöp eşyaları temizler."));

        GoldenExtraNativeRoll = config.Bind(
            "Denge",
            "GoldenExtraNativeRoll",
            true,
            global::AdvancedLoot.Locale.Get("Doğal altın sandıklara oyunun kendi ganimet tablosundan bir ek çekiliş uygulayarak abartısız, doğal kalite artışı sağlar."));

        StandardEquipChance = config.Bind(
            "Denge",
            "StandardEquipChance",
            0.03f,
            global::AdvancedLoot.Locale.Get("Standart sandıklardan bölge kademesine uygun ekipman çıkma olasılığı (0.0 - 1.0)."));

        ReinforcedEquipChance = config.Bind(
            "Denge",
            "ReinforcedEquipChance",
            0.15f,
            global::AdvancedLoot.Locale.Get("Güçlendirilmiş sandıklardan bölge kademesine uygun ekipman veya iksir çıkma olasılığı (0.0 - 1.0)."));

        GoldenEquipChance = config.Bind(
            "Denge",
            "GoldenEquipChance",
            0.55f,
            global::AdvancedLoot.Locale.Get("Altın sandıklarda bölgeye uygun ek ekipman, iksir veya sikke bonusu olasılığı (0.0 - 1.0)."));

        EnableSmartLootContext = config.Bind(
            "AkilliBaglam",
            "EnableSmartLootContext",
            true,
            global::AdvancedLoot.Locale.Get("Sandık ve elit yaratık ganimetlerini yakındaki oyuncunun ekipman seviyesi ve bölge kademesiyle dengeli biçimde uyumlu hale getirir."));

        EliteContextDropChance = config.Bind(
            "AkilliBaglam",
            "EliteContextDropChance",
            0.22f,
            global::AdvancedLoot.Locale.Get("Elit ve yüksek seviyeli yaratıklardan oyuncunun ilerleme kademesine uygun ek ganimet düşme olasılığı (0.0 - 1.0)."));

        string root = Paths.GameRootPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.Equals(Path.GetFileName(root), "VRising_Server", System.StringComparison.OrdinalIgnoreCase))
        {
            string? parent = Path.GetDirectoryName(root);
            if (!string.IsNullOrEmpty(parent))
                root = parent;
        }

        DataDirectory = Path.Combine(root, "BepInEx", "AdvancedLootData");
        Directory.CreateDirectory(DataDirectory);
        Instance = this;
    }
}

using System;
using System.Collections.Generic;
using AdvancedLevelHUD.Vocabulary;
using UnityEngine;

namespace AdvancedLevelHUD.Snapshots;

// ENUMS
public enum BranchGroup
{
    Gather = 0,
    Craft = 1,
    Weapon = 2,
    Spell = 3,
    Form = 4
}

public enum SkillDisplayKind
{
    TriggerChance = 0,
    AreaRadius = 1,
    FlatFishCount = 2,
    FlatDamage = 3,
    FlatSeconds = 4,
    PercentXp = 5,
    SpellBlood = 6,
    SpellUnholy = 7,
    SpellIllusion = 8,
    SpellFrost = 9,
    SpellChaos = 10,
    SpellStorm = 11,
    PercentSpeed = 12,
    PercentRefund = 13,
    PercentDouble = 14,
    PercentCatalyst = 15,
    FlatMitigation = 16,
    PercentMastery = 17,
    PercentCooldown = 18,
    GuaranteedYield = 19,
    GuaranteedShardYield = 20
}

// METADATA_RECORDS
public sealed record SubskillMeta(
    string Name,
    string Description,
    SkillDisplayKind Kind,
    double StepMin,
    double StepMax,
    double MaxCap)
{
    public string FormatValue(double value)
    {
        return Kind switch
        {
            SkillDisplayKind.TriggerChance => string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("%{0:0.0} Şans"), Math.Min(MaxCap, value)),
            SkillDisplayKind.AreaRadius => value < 0.05
                ? "0 m"
                : string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("+{0:0.0} m Yarıçap"), Math.Min(MaxCap, value)),
            SkillDisplayKind.GuaranteedYield => value <= 0.0001
                ? global::AdvancedLevelHUD.Locale.Get("+0 Adet")
                : string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("+{0} Adet"), Math.Max(1, (int)Math.Ceiling(Math.Min(MaxCap, value) - 1e-6))),
            SkillDisplayKind.GuaranteedShardYield => value <= 0.0001
                ? global::AdvancedLevelHUD.Locale.Get("+0 Adet")
                : string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("+{0} Adet"), Math.Max(2, (int)Math.Ceiling(Math.Min(MaxCap, value) - 1e-6))),
            SkillDisplayKind.FlatFishCount => value <= 0.0001
                ? global::AdvancedLevelHUD.Locale.Get("+0 Balık")
                : string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("+{0} Balık"), Math.Max(1, (int)Math.Ceiling(Math.Min(MaxCap, value) - 1e-6))),
            SkillDisplayKind.FlatDamage => string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("+{0:0.0} Hasar"), value),
            SkillDisplayKind.FlatSeconds => string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("-{0:0.0} sn Bekleme"), value),
            SkillDisplayKind.PercentCooldown => string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("-%{0:0.0} Bekleme"), value),
            SkillDisplayKind.PercentXp => string.Format(Captions.Turkish, "+{0:0.0} XP", value),
            SkillDisplayKind.PercentSpeed => string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("+%{0:0.0} Hız"), value),
            SkillDisplayKind.PercentRefund => string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("%{0:0.0} Tasarruf"), value),
            SkillDisplayKind.PercentDouble => string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("%{0:0.0} Şans"), Math.Min(MaxCap, value)),
            SkillDisplayKind.PercentCatalyst => string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("%{0:0.0} Yan Ürün"), value),
            SkillDisplayKind.FlatMitigation => string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("-{0:0.0} Alınan Hasar"), value),
            SkillDisplayKind.PercentMastery => string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("+%{0:0.0} Verim"), value),
            SkillDisplayKind.SpellBlood => value <= 0.001
                ? global::AdvancedLevelHUD.Locale.Get("Pasif")
                : string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("{0:0.0} Kanama/sn"), 5.0 + Math.Max(0.0, value - 0.35) * 1.5),
            SkillDisplayKind.SpellUnholy => value <= 0.001
                ? global::AdvancedLevelHUD.Locale.Get("Pasif")
                : string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("{0:0.0}/sn + {1:0.0} Patlama"), 3.0 + value, 8.0 + value * 2.5),
            SkillDisplayKind.SpellIllusion => value <= 0.001
                ? global::AdvancedLevelHUD.Locale.Get("Pasif")
                : string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("%{0:0.0} Yankı ({1:0.0} Hsr)"), Math.Min(55.0, 15.0 + value * 0.40), 4.0 + value * 1.8),
            SkillDisplayKind.SpellFrost => value <= 0.001
                ? global::AdvancedLevelHUD.Locale.Get("Pasif")
                : string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("+{0:0.0} Buz Kırılması"), 4.5 + value * 2.0),
            SkillDisplayKind.SpellChaos => value <= 0.001
                ? global::AdvancedLevelHUD.Locale.Get("Pasif")
                : string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("%{0:0.0} İnfilak ({1:0.0} Hsr)"), Math.Min(55.0, 15.0 + value * 0.40), 6.0 + value * 2.2),
            SkillDisplayKind.SpellStorm => value <= 0.001
                ? global::AdvancedLevelHUD.Locale.Get("Pasif")
                : string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("%{0:0.0} Zincir ({1} Hedef)"), Math.Min(60.0, 18.0 + value * 0.42), Math.Clamp(1 + (int)(value / 15.0), 1, 5)),
            _ => value.ToString("0.0", Captions.Turkish)
        };
    }

    public string FormatStepAndCap()
    {
        return Kind switch
        {
            SkillDisplayKind.GuaranteedYield or SkillDisplayKind.GuaranteedShardYield or SkillDisplayKind.FlatFishCount =>
                string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("Kesin Kazanç · Artış: +{0:0.0}~{1:0.0} / Azami: +{2:0} Adet"), StepMin, StepMax, MaxCap),
            SkillDisplayKind.AreaRadius => string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("Kesin Etki · Artış: +{0:0.0}~{1:0.0} m / Azami: {2:0.0} m"), StepMin, StepMax, MaxCap),
            SkillDisplayKind.FlatSeconds => string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("Artış: -{0:0.0}~{1:0.0} sn / Azami: -{2:0.0} sn"), StepMin, StepMax, MaxCap),
            SkillDisplayKind.PercentCooldown => string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("Artış: -%{0:0.0}~{1:0.0} / Azami: -%{2:0.#}"), StepMin, StepMax, MaxCap),
            SkillDisplayKind.FlatDamage => string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("Artış: +{0:0.0}~{1:0.0} / Azami: +{2:0.#}"), StepMin, StepMax, MaxCap),
            SkillDisplayKind.FlatMitigation => string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("Artış: -{0:0.0}~{1:0.0} / Azami: -{2:0.#}"), StepMin, StepMax, MaxCap),
            SkillDisplayKind.PercentXp => string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("Artış: +{0:0.0}~{1:0.0} XP / Azami: +{2:0.#}"), StepMin, StepMax, MaxCap),
            SkillDisplayKind.TriggerChance or SkillDisplayKind.PercentDouble =>
                string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("Şansa Bağlı · Artış: +%{0:0.0}~{1:0.0} / Azami: %{2:0.#}"), StepMin, StepMax, MaxCap),
            _ => string.Format(Captions.Turkish, global::AdvancedLevelHUD.Locale.Get("Artış: +{0:0.0}~{1:0.0} / Azami: %{2:0.#}"), StepMin, StepMax, MaxCap)
        };
    }
}

public sealed record BranchMeta(
    string Key,
    string DisplayName,
    BranchGroup Group,
    int OrderIndex,
    SubskillMeta[] Subskills);

public static partial class Taxonomy
{
    // GROUP_COLORS
    public static readonly Color GatherColor = new(0.46f, 0.78f, 0.48f, 1f);
    public static readonly Color CraftColor = new(0.86f, 0.71f, 0.36f, 1f);
    public static readonly Color WeaponColor = new(0.88f, 0.24f, 0.30f, 1f);
    public static readonly Color SpellColor = new(0.44f, 0.68f, 0.94f, 1f);
    public static readonly Color FormColor = new(0.76f, 0.48f, 0.92f, 1f);

    // REGISTRY
    public static readonly IReadOnlyList<BranchMeta> All;
    private static readonly Dictionary<string, BranchMeta> ByKey;

    static Taxonomy()
    {
        var list = BuildBranchList();
        All = list;
        ByKey = new Dictionary<string, BranchMeta>(list.Count, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < list.Count; i++)
            ByKey[list[i].Key] = list[i];
    }

    public static BranchMeta? TryGet(string? key)
    {
        if (string.IsNullOrEmpty(key))
            return null;

        if (string.Equals(key, "Axe", StringComparison.OrdinalIgnoreCase))
            key = "Axes";

        return ByKey.TryGetValue(key, out var meta) ? meta : null;
    }

    public static Color GetGroupColor(BranchGroup group)
    {
        return group switch
        {
            BranchGroup.Gather => GatherColor,
            BranchGroup.Craft => CraftColor,
            BranchGroup.Weapon => WeaponColor,
            BranchGroup.Form => FormColor,
            _ => SpellColor
        };
    }

    public static string GetGroupBadgeText(BranchGroup group)
    {
        return group switch
        {
            BranchGroup.Gather => Captions.CatBadgeGather,
            BranchGroup.Craft => Captions.CatBadgeCraft,
            BranchGroup.Weapon => Captions.CatBadgeWeapon,
            BranchGroup.Form => Captions.CatBadgeForm,
            _ => Captions.CatBadgeSpell
        };
    }

    public static int CalculateResetEssenceCost(int branchLevel)
    {
        return branchLevel <= 0 ? 50 : Math.Clamp(40 + branchLevel * 12, 50, 400);
    }

    public static string GetCompactTileName(BranchMeta meta)
    {
        return meta.Key switch
        {
            "Fishing" => global::AdvancedLevelHUD.Locale.Get("Balıkçı"),
            "Workbench" => global::AdvancedLevelHUD.Locale.Get("Tezgâh"),
            "Sawmill" => global::AdvancedLevelHUD.Locale.Get("Kereste"),
            "AncestralForge" => global::AdvancedLevelHUD.Locale.Get("Ata Ocağı"),
            "AlchemyTable" => global::AdvancedLevelHUD.Locale.Get("Simya"),
            "GemCutting" => global::AdvancedLevelHUD.Locale.Get("Cevher"),
            "TailoringBench" => global::AdvancedLevelHUD.Locale.Get("Terzi"),
            "Greatsword" => global::AdvancedLevelHUD.Locale.Get("B. Kılıç"),
            "Longbow" => global::AdvancedLevelHUD.Locale.Get("Uzun Yay"),
            "Twinblades" => global::AdvancedLevelHUD.Locale.Get("Çift Bıçak"),
            "BloodMagic" => global::AdvancedLevelHUD.Locale.Get("Kan"),
            "UnholyMagic" => global::AdvancedLevelHUD.Locale.Get("Lanet"),
            "IllusionMagic" => global::AdvancedLevelHUD.Locale.Get("İllüzyon"),
            "FrostMagic" => global::AdvancedLevelHUD.Locale.Get("Buz"),
            "ChaosMagic" => global::AdvancedLevelHUD.Locale.Get("Kaos"),
            "StormMagic" => global::AdvancedLevelHUD.Locale.Get("Fırtına"),
            "WolfForm" => global::AdvancedLevelHUD.Locale.Get("Kurt"),
            "BearForm" => global::AdvancedLevelHUD.Locale.Get("Ayı"),
            "RatForm" => global::AdvancedLevelHUD.Locale.Get("Sıçan"),
            "BatForm" => global::AdvancedLevelHUD.Locale.Get("Yarasa"),
            _ => meta.DisplayName
        };
    }

    public static int GetRequiredXpForNextLevel(int currentLevel)
    {
        int safeLevel = Math.Max(0, currentLevel);
        if (safeLevel == 0)
            return 75;

        double factor = 1.0 + 0.08 * safeLevel + 0.006 * Math.Pow(safeLevel, 1.35);
        return Math.Max(75, (int)Math.Round(75.0 * factor, MidpointRounding.AwayFromZero));
    }
}

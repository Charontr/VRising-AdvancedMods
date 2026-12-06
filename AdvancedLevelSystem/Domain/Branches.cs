using System;
using ProjectM;

namespace AdvancedLevelSystem.Domain;

// BRANCH_IDENTIFIERS
public enum BranchId
{
    Lumberjack = 0,
    Miner = 1,
    Gardener = 2,
    Fishing = 3,
    Unarmed = 4,
    Sword = 5,
    Greatsword = 6,
    Axes = 7,
    Mace = 8,
    Spear = 9,
    Reaper = 10,
    Slashers = 11,
    Whip = 12,
    Claws = 13,
    Twinblades = 14,
    Crossbow = 15,
    Longbow = 16,
    Pistols = 17,
    Daggers = 18,
    BloodMagic = 19,
    UnholyMagic = 20,
    IllusionMagic = 21,
    FrostMagic = 22,
    ChaosMagic = 23,
    StormMagic = 24,
    Workbench = 25,
    Sawmill = 26,
    Furnace = 27,
    Anvil = 28,
    AncestralForge = 29,
    AlchemyTable = 30,
    GemCutting = 31,
    TailoringBench = 32,
    WolfForm = 33,
    BearForm = 34,
    RatForm = 35,
    BatForm = 36,
    Cavalry = 37,
    Grinder = 38,
    Construction = 39
}

// BRANCH_CATEGORY
public enum BranchCategory
{
    Gather = 0,
    Weapon = 1,
    Spell = 2,
    Craft = 3,
    Form = 4
}

// SUBSKILL_SLOTS
public enum SkillSlot
{
    First = 0,
    Second = 1,
    Third = 2,
    Fourth = 3,
    Fifth = 4
}

// FLAT_SKILL_TYPES
public enum SkillValueKind
{
    FlatBonusYield = 0,
    FlatBonusDamage = 1,
    FlatCritDamage = 2,
    FlatLifeSteal = 3,
    FlatAttackSpeed = 4,
    FlatCooldownSeconds = 5,
    FlatBonusXp = 6,
    TriggerScore = 7,
    SignaturePower = 8,
    AreaRadius = 9,
    PercentSpeed = 10,
    PercentRefund = 11,
    PercentDouble = 12,
    PercentCatalyst = 13,
    FlatDamageReduction = 14,
    PercentMastery = 15,
    PercentCooldown = 16
}

public readonly record struct SkillDefinition(
    SkillValueKind Kind,
    double MinStep,
    double MaxStep,
    double MaxCap,
    int Decimals);

public static partial class Branches
{
    // CONSTANTS
    public const int SubskillCount = 5;
    public static readonly BranchId[] All = (BranchId[])Enum.GetValues(typeof(BranchId));

    // DEFINITIONS
    public static SkillDefinition GetSkillDefinition(BranchId branch, SkillSlot slot)
    {
        if (slot == SkillSlot.Fifth)
            return new SkillDefinition(SkillValueKind.FlatBonusXp, 0.1, 0.5, 50.0, 1);

        var category = GetCategory(branch);
        if (category == BranchCategory.Form)
            return GetFormSkillDefinition(branch, slot);

        if (branch == BranchId.Construction || category == BranchCategory.Craft)
        {
            return slot switch
            {
                SkillSlot.First => new SkillDefinition(SkillValueKind.PercentSpeed, 0.1, 0.5, 30.0, 1),
                SkillSlot.Second => new SkillDefinition(SkillValueKind.PercentRefund, 0.1, 0.5, 25.0, 1),
                SkillSlot.Third => new SkillDefinition(SkillValueKind.PercentDouble, 0.1, 0.5, 20.0, 1),
                SkillSlot.Fourth => branch switch
                {
                    BranchId.AncestralForge => new SkillDefinition(SkillValueKind.FlatBonusYield, 0.1, 0.4, 12.0, 1),
                    BranchId.Sawmill or BranchId.Construction => new SkillDefinition(SkillValueKind.FlatBonusYield, 0.1, 0.3, 8.0, 1),
                    _ => new SkillDefinition(SkillValueKind.FlatBonusYield, 0.1, 0.2, 6.0, 1)
                },
                _ => new SkillDefinition(SkillValueKind.FlatBonusXp, 0.1, 0.5, 50.0, 1)
            };
        }

        if (category == BranchCategory.Weapon)
        {
            return slot switch
            {
                SkillSlot.First => new SkillDefinition(SkillValueKind.FlatBonusDamage, 0.1, 0.5, 40.0, 1),
                SkillSlot.Second => new SkillDefinition(SkillValueKind.FlatCritDamage, 0.1, 0.5, 50.0, 1),
                SkillSlot.Third => new SkillDefinition(SkillValueKind.FlatLifeSteal, 0.1, 0.5, 25.0, 1),
                SkillSlot.Fourth => new SkillDefinition(SkillValueKind.PercentSpeed, 0.1, 0.5, 30.0, 1),
                _ => new SkillDefinition(SkillValueKind.FlatBonusXp, 0.1, 0.5, 50.0, 1)
            };
        }

        if (category == BranchCategory.Spell)
        {
            return slot switch
            {
                SkillSlot.First => new SkillDefinition(SkillValueKind.FlatBonusDamage, 0.1, 0.5, 40.0, 1),
                SkillSlot.Second => new SkillDefinition(SkillValueKind.FlatCritDamage, 0.1, 0.5, 50.0, 1),
                SkillSlot.Third => new SkillDefinition(SkillValueKind.PercentCooldown, 0.1, 0.5, 35.0, 1),
                SkillSlot.Fourth => new SkillDefinition(SkillValueKind.SignaturePower, 0.1, 0.5, 100.0, 1),
                _ => new SkillDefinition(SkillValueKind.FlatBonusXp, 0.1, 0.5, 50.0, 1)
            };
        }

        if (branch == BranchId.Fishing)
        {
            return slot switch
            {
                SkillSlot.First => new SkillDefinition(SkillValueKind.FlatBonusYield, 0.1, 0.3, 6.0, 1),
                SkillSlot.Second => new SkillDefinition(SkillValueKind.TriggerScore, 0.1, 0.5, 45.0, 1),
                SkillSlot.Third => new SkillDefinition(SkillValueKind.PercentCooldown, 0.1, 0.5, 35.0, 1),
                SkillSlot.Fourth => new SkillDefinition(SkillValueKind.TriggerScore, 0.1, 0.5, 45.0, 1),
                _ => new SkillDefinition(SkillValueKind.FlatBonusXp, 0.1, 0.5, 50.0, 1)
            };
        }

        if (branch == BranchId.Gardener)
        {
            return slot switch
            {
                SkillSlot.First => new SkillDefinition(SkillValueKind.FlatBonusYield, 0.1, 0.4, 12.0, 1),
                SkillSlot.Second => new SkillDefinition(SkillValueKind.TriggerScore, 0.1, 0.5, 45.0, 1),
                SkillSlot.Third => new SkillDefinition(SkillValueKind.AreaRadius, 0.1, 0.5, 8.0, 1),
                SkillSlot.Fourth => new SkillDefinition(SkillValueKind.TriggerScore, 0.1, 0.5, 40.0, 1),
                _ => new SkillDefinition(SkillValueKind.FlatBonusXp, 0.1, 0.5, 50.0, 1)
            };
        }

        return slot switch
        {
            SkillSlot.First => new SkillDefinition(SkillValueKind.FlatBonusYield, 0.2, 0.6, 24.0, 1),
            SkillSlot.Second => new SkillDefinition(SkillValueKind.TriggerScore, 0.1, 0.5, 45.0, 1),
            SkillSlot.Third => new SkillDefinition(SkillValueKind.AreaRadius, 0.1, 0.5, 8.0, 1),
            SkillSlot.Fourth => new SkillDefinition(SkillValueKind.TriggerScore, 0.1, 0.5, 40.0, 1),
            _ => new SkillDefinition(SkillValueKind.FlatBonusXp, 0.1, 0.5, 50.0, 1)
        };
    }

    // CLASSIFICATION
    public static BranchCategory GetCategory(BranchId branch)
    {
        return branch switch
        {
            BranchId.Lumberjack or BranchId.Miner or BranchId.Gardener or BranchId.Fishing => BranchCategory.Gather,
            BranchId.BloodMagic or BranchId.UnholyMagic or BranchId.IllusionMagic or BranchId.FrostMagic or BranchId.ChaosMagic or BranchId.StormMagic => BranchCategory.Spell,
            BranchId.Construction or BranchId.Workbench or BranchId.Sawmill or BranchId.Grinder or BranchId.Furnace or BranchId.Anvil or BranchId.AncestralForge or BranchId.AlchemyTable or BranchId.GemCutting or BranchId.TailoringBench => BranchCategory.Craft,
            BranchId.WolfForm or BranchId.BearForm or BranchId.RatForm or BranchId.BatForm or BranchId.Cavalry => BranchCategory.Form,
            _ => BranchCategory.Weapon
        };
    }

    public static bool TryMapMaterialEnum(MaterialCategory material, out BranchId branch)
    {
        switch (material)
        {
            case MaterialCategory.Wood:
                branch = BranchId.Lumberjack;
                return true;
            case MaterialCategory.Mineral:
            case MaterialCategory.MassiveResource:
                branch = BranchId.Miner;
                return true;
            case MaterialCategory.Vegetation:
                branch = BranchId.Gardener;
                return true;
            default:
                branch = default;
                return false;
        }
    }

    public static bool TryMapGatherMaterial(string materialCategory, out BranchId branch)
    {
        switch (materialCategory)
        {
            case "Wood":
                branch = BranchId.Lumberjack;
                return true;
            case "Mineral":
            case "MassiveResource":
                branch = BranchId.Miner;
                return true;
            case "Vegetation":
                branch = BranchId.Gardener;
                return true;
            default:
                branch = default;
                return false;
        }
    }

    public static bool TryMapStationPrefab(string stationPrefabName, string recipeName, out BranchId branch)
    {
        string s = $"{stationPrefabName}|{recipeName}".ToUpperInvariant();

        if (s.Contains("ANCESTRALFORGE", StringComparison.Ordinal) || s.Contains("FUSIONFORGE", StringComparison.Ordinal) || s.Contains("SOULSHARD", StringComparison.Ordinal) || s.Contains("SHATTERED", StringComparison.Ordinal))
        {
            branch = BranchId.AncestralForge;
            return true;
        }

        if (s.Contains("GEMCUTTING", StringComparison.Ordinal) || s.Contains("JEWELCRAFT", StringComparison.Ordinal) || s.Contains("JEWEL_CRAFT", StringComparison.Ordinal) || s.Contains("JEWELRY", StringComparison.Ordinal) || s.Contains("ALTAR_SPECTRAL", StringComparison.Ordinal) || s.Contains("STYGIANALTAR", StringComparison.Ordinal) || s.Contains("STYGIAN", StringComparison.Ordinal))
        {
            branch = BranchId.GemCutting;
            return true;
        }

        if (s.Contains("ALCHEMY", StringComparison.Ordinal) || s.Contains("VERMINNEST", StringComparison.Ordinal) || s.Contains("VERMIN", StringComparison.Ordinal) || s.Contains("BLOODPRESS", StringComparison.Ordinal) || s.Contains("BLOODMIXER", StringComparison.Ordinal) || s.Contains("BLOODBANK", StringComparison.Ordinal) || s.Contains("BLOODPOTION", StringComparison.Ordinal) || s.Contains("ELIXIR", StringComparison.Ordinal) || s.Contains("BREW", StringComparison.Ordinal) || s.Contains("SALVE", StringComparison.Ordinal) || s.Contains("ALTAR_FROST", StringComparison.Ordinal) || s.Contains("ALTAR_UNHOLY", StringComparison.Ordinal) || s.Contains("TOMB", StringComparison.Ordinal))
        {
            branch = BranchId.AlchemyTable;
            return true;
        }

        if (s.Contains("STONECUTTING", StringComparison.Ordinal) || s.Contains("STONECUTTER", StringComparison.Ordinal) || s.Contains("GRINDER", StringComparison.Ordinal) || s.Contains("MORTAR", StringComparison.Ordinal))
        {
            branch = BranchId.Grinder;
            return true;
        }

        if (s.Contains("SAWMILL", StringComparison.Ordinal) || s.Contains("LUMBERMILL", StringComparison.Ordinal) || s.Contains("PAPERPRESS", StringComparison.Ordinal) || s.Contains("CARPENTRY", StringComparison.Ordinal))
        {
            branch = BranchId.Sawmill;
            return true;
        }

        if (s.Contains("FURNACE", StringComparison.Ordinal) || s.Contains("FABRICATOR", StringComparison.Ordinal) || s.Contains("TESLALIGHTNING", StringComparison.Ordinal) || s.Contains("SMELT", StringComparison.Ordinal))
        {
            branch = BranchId.Furnace;
            return true;
        }

        if (s.Contains("ANVIL", StringComparison.Ordinal) || s.Contains("SMITHY", StringComparison.Ordinal) || s.Contains("BLACKSMITH", StringComparison.Ordinal) || s.Contains("METALWORK", StringComparison.Ordinal) || s.Contains("WEAPONSTATION", StringComparison.Ordinal))
        {
            branch = BranchId.Anvil;
            return true;
        }

        if (s.Contains("TAILOR", StringComparison.Ordinal) || s.Contains("TANNERY", StringComparison.Ordinal) || s.Contains("LOOM", StringComparison.Ordinal) || s.Contains("LEATHERWORK", StringComparison.Ordinal) || s.Contains("OUTFITTER", StringComparison.Ordinal))
        {
            branch = BranchId.TailoringBench;
            return true;
        }

        if (s.Contains("SIMPLECRAFTING", StringComparison.Ordinal) || s.Contains("WORKBENCH", StringComparison.Ordinal) || s.Contains("WOODWORKING", StringComparison.Ordinal) || s.Contains("ARTISAN", StringComparison.Ordinal) || s.Contains("STUDY", StringComparison.Ordinal) || s.Contains("RESEARCH", StringComparison.Ordinal) || s.Contains("ATHENAEUM", StringComparison.Ordinal) || s.Contains("CRAFTINGSTATION", StringComparison.Ordinal) || s.Contains("REFINEMENTSTATION", StringComparison.Ordinal) || s.Contains("WORKSTATION", StringComparison.Ordinal) || s.Contains("CHARACTERCRAFT", StringComparison.Ordinal))
        {
            branch = BranchId.Workbench;
            return true;
        }

        branch = default;
        return false;
    }

    public static BranchId? MapWeaponNameOrType(string weaponTypeName, string weaponPrefabName)
    {
        string token = $"{weaponTypeName}|{weaponPrefabName}".ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(weaponPrefabName) || weaponPrefabName == "Empty" || weaponTypeName == "None")
            return BranchId.Unarmed;

        if (token.Contains("FISHINGPOLE", StringComparison.Ordinal)) return BranchId.Fishing;
        if (token.Contains("GREATSWORD", StringComparison.Ordinal)) return BranchId.Greatsword;
        if (token.Contains("SWORD", StringComparison.Ordinal)) return BranchId.Sword;
        if (token.Contains("AXE", StringComparison.Ordinal)) return BranchId.Axes;
        if (token.Contains("MACE", StringComparison.Ordinal)) return BranchId.Mace;
        if (token.Contains("SPEAR", StringComparison.Ordinal)) return BranchId.Spear;
        if (token.Contains("SCYTHE", StringComparison.Ordinal) || token.Contains("REAPER", StringComparison.Ordinal)) return BranchId.Reaper;
        if (token.Contains("SLASHER", StringComparison.Ordinal)) return BranchId.Slashers;
        if (token.Contains("WHIP", StringComparison.Ordinal)) return BranchId.Whip;
        if (token.Contains("CLAW", StringComparison.Ordinal)) return BranchId.Claws;
        if (token.Contains("TWINBLADE", StringComparison.Ordinal)) return BranchId.Twinblades;
        if (token.Contains("CROSSBOW", StringComparison.Ordinal)) return BranchId.Crossbow;
        if (token.Contains("LONGBOW", StringComparison.Ordinal) || token.Contains("BOW", StringComparison.Ordinal)) return BranchId.Longbow;
        if (token.Contains("PISTOL", StringComparison.Ordinal)) return BranchId.Pistols;
        if (token.Contains("DAGGER", StringComparison.Ordinal)) return BranchId.Daggers;

        return null;
    }

    public static BranchId? MapSpellSchool(string schoolName, string abilityName, string groupName)
    {
        string combined = $"{schoolName}|{abilityName}|{groupName}".ToUpperInvariant();

        if (combined.Contains("BLOOD", StringComparison.Ordinal) && !combined.Contains("VBLOOD", StringComparison.Ordinal)) return BranchId.BloodMagic;
        if (combined.Contains("UNHOLY", StringComparison.Ordinal) || combined.Contains("CORPSE", StringComparison.Ordinal) || combined.Contains("DEATHKNIGHT", StringComparison.Ordinal)) return BranchId.UnholyMagic;
        if (combined.Contains("ILLUSION", StringComparison.Ordinal) || combined.Contains("MOSQUITO", StringComparison.Ordinal) || combined.Contains("WISP", StringComparison.Ordinal)) return BranchId.IllusionMagic;
        if (combined.Contains("FROST", StringComparison.Ordinal) || combined.Contains("ICE", StringComparison.Ordinal) || combined.Contains("CHILL", StringComparison.Ordinal)) return BranchId.FrostMagic;
        if (combined.Contains("CHAOS", StringComparison.Ordinal) || combined.Contains("IGNITE", StringComparison.Ordinal)) return BranchId.ChaosMagic;
        if (combined.Contains("STORM", StringComparison.Ordinal) || combined.Contains("LIGHTNING", StringComparison.Ordinal) || combined.Contains("STATIC", StringComparison.Ordinal)) return BranchId.StormMagic;

        return null;
    }

    public static bool IsWeaponAbilityToken(string abilityName, string groupName)
    {
        string combined = $"{abilityName}|{groupName}".ToUpperInvariant();
        if (combined.Contains("SHAPESHIFT", StringComparison.Ordinal) || combined.Contains("BATVAMPIRE", StringComparison.Ordinal))
            return false;

        if (combined.Contains("UNARMED", StringComparison.Ordinal))
            return true;

        string[] prefixes =
        {
            "AB_VAMPIRE_AXE", "AB_VAMPIRE_MACE", "AB_VAMPIRE_SWORD", "AB_VAMPIRE_GREATSWORD",
            "AB_VAMPIRE_SPEAR", "AB_VAMPIRE_SLASHER", "AB_VAMPIRE_REAPER", "AB_VAMPIRE_CROSSBOW",
            "AB_VAMPIRE_LONGBOW", "AB_VAMPIRE_PISTOL", "AB_VAMPIRE_WHIP", "AB_VAMPIRE_CLAW",
            "AB_VAMPIRE_DAGGER", "AB_VAMPIRE_TWINBLADE",
            "AB_AXE_", "AB_MACE_", "AB_SWORD_", "AB_GREATSWORD_", "AB_SPEAR_",
            "AB_SLASHER", "AB_REAPER_", "AB_CROSSBOW_", "AB_LONGBOW_", "AB_PISTOL",
            "AB_WHIP_", "AB_CLAW", "AB_DAGGER", "AB_TWINBLADE", "MELEEATTACK", "WEAPON_"
        };

        for (int i = 0; i < prefixes.Length; i++)
        {
            if (combined.Contains(prefixes[i], StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}

using System;
using AdvancedLevelSystem.Language;

namespace AdvancedLevelSystem.Domain;

public static partial class Progression
{
    // VARIABLE_GATHER_NODE_XP
    public static double RollGatherNodeXp(in GatherNodeProfile node, Random rng, out string bonusTag)
    {
        bonusTag = string.Empty;
        string token = $"{node.PrefabName}|{node.PrimaryYieldItemName}".ToUpperInvariant();
        int resLvl = Math.Clamp(node.ResourceLevel, 0, 100);
        float hp = Math.Max(1f, node.MaxHealth);
        int cap = Math.Max(0, node.TotalYieldCapacity);

        double sizeMult = 1.0;
        if (node.IsMassiveResource || token.Contains("MASSIVE", StringComparison.Ordinal) || hp >= 580f)
        {
            sizeMult = 1.95;
            bonusTag = Texts.TagMassiveNode;
        }
        else if (token.Contains("LARGE", StringComparison.Ordinal) || token.Contains("BIG", StringComparison.Ordinal) || hp >= 250f || cap >= 140)
        {
            sizeMult = 1.35;
            bonusTag = Texts.TagRichNode;
        }
        else if (token.Contains("SMALL", StringComparison.Ordinal) || token.Contains("SAPLING", StringComparison.Ordinal) || token.Contains("PEBBLE", StringComparison.Ordinal) || (hp > 1f && hp < 52f && cap <= 35))
        {
            sizeMult = 0.72;
        }
        else if (cap > 60)
        {
            sizeMult += Math.Clamp((cap - 60) * 0.0025, 0.0, 0.22);
        }

        double minXp;
        double maxXp;
        double levelBonus;

        if (node.Branch == BranchId.Miner)
        {
            levelBonus = resLvl * 0.14;
            if (ContainsAny(token, "GOLD", "DARKSILVER", "OBSIDIAN", "STYGIAN")) { minXp = 18.5; maxXp = 28.5; }
            else if (ContainsAny(token, "SILVER", "GHOSTCRYSTAL")) { minXp = 14.5; maxXp = 22.5; }
            else if (ContainsAny(token, "IRON", "RADIUM", "MECHANICAL")) { minXp = 10.5; maxXp = 16.5; }
            else if (ContainsAny(token, "COPPER", "SULFUR", "SULPHUR", "QUARTZ")) { minXp = 6.8; maxXp = 11.2; }
            else if (ContainsAny(token, "COAL", "CLAY") || resLvl >= 12) { minXp = 5.2; maxXp = 8.6; }
            else { minXp = 4.2; maxXp = 7.2; }
        }
        else if (node.Branch == BranchId.Lumberjack)
        {
            levelBonus = resLvl * 0.12;
            if (ContainsAny(token, "CURSED", "GLOOM", "OAKVEIL", "SACRED", "CORRUPT")) { minXp = 10.5; maxXp = 17.5; }
            else if (ContainsAny(token, "OAK", "WEEPING", "WILLOW", "APPLE", "CHERRY", "CYPRESS", "ASPEN") || resLvl >= 18) { minXp = 6.8; maxXp = 11.2; }
            else { minXp = 4.8; maxXp = 8.0; }
        }
        else if (node.Branch == BranchId.Gardener)
        {
            levelBonus = resLvl * 0.10;
            if (ContainsAny(token, "GHOSTSHROOM", "SACREDGRAPES", "PLAGUEBRIER", "BLEEDINGHEART", "LOTUS", "TRIPPY")) { minXp = 10.5; maxXp = 17.5; }
            else if (ContainsAny(token, "COTTON", "SUNFLOWER", "THISTLE")) { minXp = 6.8; maxXp = 11.0; }
            else if (ContainsAny(token, "BLOODROSE", "FIREBLOSSOM", "SNOWFLOWER", "MOURNINGLILY", "HELLCLARION")) { minXp = 5.2; maxXp = 8.6; }
            else if (ContainsAny(token, "POLLEN", "FLOWER")) { minXp = 3.8; maxXp = 6.2; }
            else { minXp = 2.4; maxXp = 4.2; sizeMult = Math.Max(sizeMult, 0.95); }
        }
        else
        {
            levelBonus = resLvl * 0.12;
            minXp = 12.5;
            maxXp = 20.5;
        }

        double raw = RollDouble(minXp + levelBonus, maxXp + levelBonus * 1.25, rng) * sizeMult;
        return Math.Round(Math.Max(1.5, raw), 1, MidpointRounding.AwayFromZero);
    }

    public static double RollFishingCatchXp(string caughtItemName, Random rng)
    {
        string u = caughtItemName.ToUpperInvariant();
        if (ContainsAny(u, "GOLDEN", "BLOODSNAPPER", "SAGE", "CORRUPTED", "FLAWLESS", "SCHEMATIC", "BOOK", "HELMET", "HAT"))
            return Math.Round(RollDouble(23.0, 35.0, rng), 1, MidpointRounding.AwayFromZero);

        if (ContainsAny(u, "SWAMP", "GOBY", "TROUT", "FIERCE", "PIRANHA"))
            return Math.Round(RollDouble(16.0, 25.0, rng), 1, MidpointRounding.AwayFromZero);

        return Math.Round(RollDouble(12.5, 20.5, rng), 1, MidpointRounding.AwayFromZero);
    }

    // VARIABLE_COMBAT_KILL_XP
    public static double RollCombatKillXp(
        in CombatKillProfile kill,
        double vBloodMultiplier,
        double skullConfigMultiplier,
        double eliteConfigMultiplier,
        Random rng,
        out string bonusTag)
    {
        bonusTag = string.Empty;
        int lvl = Math.Clamp(kill.UnitLevel, 1, 120);
        double levelDelta = kill.PlayerGearLevel >= 1f ? lvl - kill.PlayerGearLevel : 0.0;
        bool isSkullThreat = kill.PlayerGearLevel >= 1f && levelDelta >= 10.0;

        if (kill.IsVBlood)
        {
            double vbRolled = RollDouble(56.0 + lvl * 1.70, 84.0 + lvl * 2.40, rng) * Math.Max(0.2, vBloodMultiplier);
            if (isSkullThreat)
                vbRolled *= (1.30 + Math.Min(0.30, (levelDelta - 10.0) * 0.02)) * Math.Max(0.2, skullConfigMultiplier);

            return Math.Round(vbRolled, 1, MidpointRounding.AwayFromZero);
        }

        double baseRoll = RollDouble(
            4.2 + lvl * 0.25 + Math.Pow(lvl, 1.18) * 0.04,
            7.0 + lvl * 0.38 + Math.Pow(lvl, 1.18) * 0.06,
            rng);

        string nameUpper = (kill.PrefabName ?? string.Empty).ToUpperInvariant();
        double expectedHp = Math.Max(60.0, 45.0 + lvl * 5.8);
        double hpRatio = kill.MaxHealth > 1f ? kill.MaxHealth / expectedHp : 1.0;

        bool isFodder = kill.IsSummonedMinion || kill.HudEntryType == 3 || (kill.MaxHealth > 0.5f && kill.MaxHealth <= 28f)
                     || ContainsAny(nameUpper, "RAT", "SPIDERLING", "VERMIN", "MOSQUITO", "CRITTER", "MAGGOT", "LARVA", "_SUMMON");

        bool isGateOrHunter = !isFodder && (kill.HudEntryType is 5 or 9 or 11
                     || ContainsAny(nameUpper, "VAMPIREHUNTER", "GATEBOSS", "SIEGEGOLEM", "STYGIAN_BOSS"));

        bool isElite = !isFodder && !isGateOrHunter && (kill.HudEntryType is 7 or 8 || hpRatio >= 2.30
                     || ContainsAny(nameUpper, "PALADIN", "LIGHTWEAVER", "NIGHTMARSHAL", "DEVASTATOR", "BRUTE", "GOLEM", "TREANT", "DIREBEAR", "BEAR_DIRE", "WEREWOLF", "ABOMINATION", "DRACULIN", "BLOODPROPHET", "SUCCUBUS", "EXAMINER", "CHARGER", "NIGHTMAIDEN", " KNIGHT", "_KNIGHT"));

        bool isNamedVeteran = !isFodder && !isGateOrHunter && !isElite && (kill.HudEntryType == 2 || hpRatio >= 1.65);

        double rankMult = isFodder ? 0.52
            : isGateOrHunter ? 2.15 * Math.Max(0.2, eliteConfigMultiplier)
            : isElite ? (kill.HudEntryType == 8 ? 1.68 : 1.55) * Math.Max(0.2, eliteConfigMultiplier)
            : isNamedVeteran ? 1.25 * Math.Max(0.2, eliteConfigMultiplier)
            : 1.0;

        double speciesMult = kill.UnitCategoryId switch
        {
            2 or 9 or 11 => 1.14,
            3 => 1.12,
            0 => 1.05,
            4 => kill.MaxHealth >= 260f ? 1.10 : 1.00,
            1 => kill.MaxHealth > 0.5f && kill.MaxHealth < 95f ? 0.90 : 1.06,
            _ => 1.00
        };

        double toughnessMult = isFodder ? 1.0 : Math.Clamp(0.92 + (hpRatio - 1.0) * 0.14, 0.88, 1.26);
        double bloodMult = kill.BloodQuality >= 99.5f ? 1.20 : kill.BloodQuality >= 80f ? 1.08 : 1.0;

        double threatMult = 1.0;
        if (isSkullThreat)
            threatMult = (1.48 + Math.Min(0.42, (levelDelta - 10.0) * 0.028)) * Math.Max(0.2, skullConfigMultiplier);
        else if (kill.PlayerGearLevel >= 1f && levelDelta >= 5.0)
            threatMult = 1.18 + (levelDelta - 5.0) * 0.045;
        else if (kill.PlayerGearLevel >= 1f && levelDelta >= 2.0)
            threatMult = 1.08;
        else if (kill.PlayerGearLevel >= 1f && levelDelta <= -20.0)
            threatMult = Math.Max(0.75, 1.0 + (levelDelta + 15.0) * 0.01);

        if (isSkullThreat && (isElite || isGateOrHunter)) bonusTag = Texts.TagSkullElite;
        else if (isSkullThreat) bonusTag = Texts.TagSkull;
        else if (isElite || isGateOrHunter) bonusTag = Texts.TagElite;

        double total = baseRoll * rankMult * speciesMult * toughnessMult * bloodMult * threatMult;
        return Math.Round(Math.Max(1.5, total), 1, MidpointRounding.AwayFromZero);
    }
}

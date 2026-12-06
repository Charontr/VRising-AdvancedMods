using System;
using System.Collections.Generic;
using AdvancedLevelSystem.Language;

namespace AdvancedLevelSystem.Domain;

public readonly record struct CombatKillProfile(
    int UnitLevel,
    float PlayerGearLevel,
    int HudEntryType,
    int UnitCategoryId,
    float MaxHealth,
    float BloodQuality,
    bool IsSummonedMinion,
    bool IsVBlood,
    string PrefabName);

public readonly record struct GatherNodeProfile(
    BranchId Branch,
    string PrefabName,
    string PrimaryYieldItemName,
    int TotalYieldCapacity,
    int ResourceLevel,
    float MaxHealth,
    bool IsMassiveResource);

public readonly record struct CraftRecipeProfile(
    BranchId Branch,
    string StationName,
    string RecipeName,
    string PrimaryOutputName,
    float CraftDuration,
    int TotalIngredientCount,
    bool IsRefinement,
    bool IsAncestralOrFusion);

public static partial class Progression
{
    // FOCUS_AND_REDISTRIBUTION
    public static int CalculateResetEssenceCost(int branchLevel)
    {
        return branchLevel <= 0 ? 50 : Math.Clamp(40 + branchLevel * 12, 50, 400);
    }

    private static double RollRandomSkillStep(SkillDefinition def, bool focused, Random rng)
    {
        int minTenths = Math.Max(1, (int)Math.Round(def.MinStep * 10.0, MidpointRounding.AwayFromZero));
        int maxTenths = Math.Max(minTenths, (int)Math.Round(def.MaxStep * 10.0, MidpointRounding.AwayFromZero));
        int pick = rng.Next(minTenths, maxTenths + 1);
        if (focused)
        {
            int pick2 = rng.Next(minTenths, maxTenths + 1);
            if (pick2 > pick)
                pick = pick2;
        }

        return Math.Clamp(Math.Round(pick * 0.1, def.Decimals, MidpointRounding.AwayFromZero), def.MinStep, def.MaxStep);
    }

    public static void RedistributeSubskills(BranchId branchId, BranchRecord branch, Random rng)
    {
        branch.EnsureSlots(branchId);
        for (int i = 0; i < Branches.SubskillCount; i++)
        {
            branch.Subskills[i].Level = 0;
            branch.Subskills[i].Value = 0.0;
        }

        int points = Math.Max(0, branch.Level);
        for (int p = 0; p < points; p++)
        {
            bool anyUpgraded = false;
            for (int i = 0; i < Branches.SubskillCount; i++)
            {
                var def = Branches.GetSkillDefinition(branchId, (SkillSlot)i);
                var sk = branch.Subskills[i];
                if (sk.Value >= def.MaxCap - 1e-6)
                    continue;

                double step = RollRandomSkillStep(def, branch.FocusedSlot == i, rng);
                sk.Level++;
                sk.Value = Math.Min(def.MaxCap, Math.Round(sk.Value + step, def.Decimals, MidpointRounding.AwayFromZero));
                anyUpgraded = true;
            }

            if (!anyUpgraded)
                break;
        }
    }

    // XP_CURVE
    public static int CalculateRequiredXp(int currentLevel, int baseXp = 75)
    {
        int safeBase = Math.Max(10, baseXp);
        int safeLevel = Math.Max(0, currentLevel);
        if (safeLevel == 0)
            return safeBase;

        double factor = 1.0 + 0.08 * safeLevel + 0.006 * Math.Pow(safeLevel, 1.35);
        return Math.Max(safeBase, (int)Math.Round(safeBase * factor, MidpointRounding.AwayFromZero));
    }

    // XP_AWARD_AND_FLAT_LEVEL_UP
    public static XpAwardOutcome AwardXp(
        PlayerRecord player,
        BranchId branchId,
        double rawBaseXp,
        int baseLevelXp,
        double globalMultiplier,
        Random rng,
        int actionCount = 1)
    {
        var branch = player.GetOrCreateBranch(branchId);
        int safeActions = Math.Max(1, actionCount);
        branch.ActionsCompleted += safeActions;

        double flatBonusXp = branch.GetValue(branchId, SkillSlot.Fifth) * safeActions;
        double effectiveXp = (Math.Max(0.1, rawBaseXp) + flatBonusXp) * Math.Max(0.05, globalMultiplier);
        effectiveXp = Math.Round(effectiveXp, 2, MidpointRounding.AwayFromZero);

        branch.TotalXpEarned = Math.Round(branch.TotalXpEarned + effectiveXp, 2, MidpointRounding.AwayFromZero);

        if (branch.IsFullyMaxed(branchId))
        {
            return new XpAwardOutcome
            {
                Branch = branchId,
                GrantedXp = effectiveXp,
                CurrentXpAfter = branch.CurrentXp,
                RequiredXpNext = CalculateRequiredXp(branch.Level, baseLevelXp),
                BranchLevelAfter = branch.Level,
                ReachedFullMastery = true
            };
        }

        branch.CurrentXp = Math.Round(branch.CurrentXp + effectiveXp, 2, MidpointRounding.AwayFromZero);
        var steps = new List<LevelUpStep>();
        bool justMaxed = false;

        int safety = 0;
        while (safety++ < 100 && !branch.IsFullyMaxed(branchId))
        {
            int req = CalculateRequiredXp(branch.Level, baseLevelXp);
            if (branch.CurrentXp + 1e-6 < req)
                break;

            branch.CurrentXp = Math.Max(0.0, Math.Round(branch.CurrentXp - req, 2, MidpointRounding.AwayFromZero));
            branch.Level++;

            var gains = new double[Branches.SubskillCount];
            bool anySlotAdvanced = false;
            for (int i = 0; i < Branches.SubskillCount; i++)
            {
                var def = Branches.GetSkillDefinition(branchId, (SkillSlot)i);
                var skill = branch.Subskills[i];
                if (skill.Value >= def.MaxCap - 1e-6)
                    continue;

                double step = RollRandomSkillStep(def, branch.FocusedSlot == i, rng);
                double before = skill.Value;
                double after = Math.Min(def.MaxCap, Math.Round(before + step, def.Decimals, MidpointRounding.AwayFromZero));
                double actualAdded = Math.Round(after - before, def.Decimals, MidpointRounding.AwayFromZero);

                skill.Level++;
                skill.Value = after;
                gains[i] = actualAdded;
                anySlotAdvanced = true;
            }

            if (!anySlotAdvanced)
            {
                justMaxed = true;
                break;
            }

            steps.Add(new LevelUpStep
            {
                NewBranchLevel = branch.Level,
                SlotAddedValues = gains
            });

            if (branch.IsFullyMaxed(branchId))
            {
                branch.CurrentXp = 0.0;
                justMaxed = true;
                break;
            }
        }

        var outcome = new XpAwardOutcome
        {
            Branch = branchId,
            GrantedXp = effectiveXp,
            CurrentXpAfter = branch.CurrentXp,
            RequiredXpNext = CalculateRequiredXp(branch.Level, baseLevelXp),
            BranchLevelAfter = branch.Level,
            ReachedFullMastery = justMaxed
        };
        outcome.LevelUps.AddRange(steps);
        return outcome;
    }

    // STATION_CRAFT_AND_REFINEMENT_XP
    public static double RollStationCraftXp(in CraftRecipeProfile recipe, Random rng, out string bonusTag)
    {
        bonusTag = string.Empty;
        if (recipe.IsAncestralOrFusion || recipe.Branch == BranchId.AncestralForge)
        {
            bonusTag = Texts.TagAncestralCraft;
            return Math.Round(RollDouble(26.0, 40.0, rng), 1, MidpointRounding.AwayFromZero);
        }

        string token = $"{recipe.RecipeName}|{recipe.PrimaryOutputName}".ToUpperInvariant();
        float dur = Math.Clamp(recipe.CraftDuration, 1f, 90f);
        int ingTotal = Math.Clamp(recipe.TotalIngredientCount, 1, 200);

        double tierMult = 1.0;
        if (ContainsAny(token, "SANGUINE", "DRACULA", "DARKSILVER", "GOLDINGOT", "GOLD_", "ONYXTEAR", "FLAWLESS", "POWERCORE", "PRISTINE", "GHOSTYARN", "BATLEATHER", "SCHEMATIC", "T08", "T09"))
        {
            tierMult = 2.15;
            bonusTag = Texts.TagMasterworkCraft;
        }
        else if (ContainsAny(token, "SILVER", "DAWNTHORN", "MERCILESS", "SILK", "RADIUM", "GLASS", "GHOSTCRYSTAL", "SPECTRALDUST", "REGULAR_", "SCROLL", "JEWEL", "T06", "T07"))
        {
            tierMult = 1.55;
        }
        else if (ContainsAny(token, "IRON", "HOLLOWFANG", "REINFORCED", "COTTON", "WOOL", "QUARTZ", "SULFUR", "SCOURGESTONE", "GRAVEDUST", "T04", "T05"))
        {
            tierMult = 1.25;
        }

        double baseMin;
        double baseMax;
        if (recipe.IsRefinement)
        {
            double durBonus = Math.Min(4.5, Math.Sqrt(dur) * 0.45);
            baseMin = 3.2 + durBonus;
            baseMax = 5.0 + durBonus * 1.25;
        }
        else
        {
            double costFactor = Math.Min(6.5, Math.Log2(1 + ingTotal) * 1.15);
            double durFactor = Math.Min(4.0, Math.Sqrt(dur) * 0.50);
            baseMin = 5.5 + costFactor + durFactor;
            baseMax = 8.8 + (costFactor + durFactor) * 1.25;
        }

        double rolled = RollDouble(baseMin, baseMax, rng) * tierMult;
        return Math.Round(Math.Clamp(rolled, 2.5, 52.0), 1, MidpointRounding.AwayFromZero);
    }

    // CASTLE_CONSTRUCTION_XP
    public static double RollConstructionXp(string blueprintName, int totalMaterialCost, bool isRepair, Random rng, out string bonusTag)
    {
        bonusTag = string.Empty;
        if (isRepair)
            return Math.Round(RollDouble(6.0, 10.5, rng), 1, MidpointRounding.AwayFromZero);

        string upper = (blueprintName ?? string.Empty).ToUpperInvariant();
        int safeCost = Math.Clamp(totalMaterialCost, 0, 240);
        if (safeCost == 0)
            return Math.Round(RollDouble(3.2, 5.8, rng), 1, MidpointRounding.AwayFromZero);

        double tierMult = 1.0;
        if (ContainsAny(upper, "CASTLEHEART", "TELEPORTER", "THRONE", "ANCESTRAL", "FUSION", "ATHENAEUM", "ALTAR", "PRISON"))
        {
            tierMult = 1.85;
            bonusTag = Texts.TagGrandStructure;
        }
        else if (ContainsAny(upper, "WORKSTATION", "REFINEMENT", "FURNACE", "ANVIL", "SMITHY", "ALCHEMY", "TAILOR", "LOOM", "LUMBERMILL", "SAWMILL", "GRINDER", "GEMCUTTING", "VERMIN", "TOMB"))
        {
            tierMult = 1.55;
            bonusTag = Texts.TagGrandStructure;
        }
        else if (ContainsAny(upper, "STONE", "BRICK", "PILLAR", "FOUNDATION", "STAIRS", "ROOF", "IRON", "GATE", "DOOR"))
        {
            tierMult = 1.20;
        }

        double costFactor = Math.Min(11.0, Math.Log2(1 + safeCost) * 1.65);
        double rolled = RollDouble(4.5 + costFactor, 7.2 + costFactor * 1.30, rng) * tierMult;
        return Math.Round(Math.Clamp(rolled, 3.2, 48.0), 1, MidpointRounding.AwayFromZero);
    }

    // FLAT_YIELD_AND_TRIGGER_ROLLS
    public static int ComputeGuaranteedCount(double flatBonusAmount, int minWhenActive = 1)
    {
        if (flatBonusAmount <= 0.0001)
            return 0;

        int ceil = (int)Math.Ceiling(flatBonusAmount - 1e-6);
        return Math.Max(minWhenActive, ceil);
    }

    public static int ComputeFlatBonusCount(double flatBonusAmount, Random rng)
    {
        if (flatBonusAmount <= 0.0)
            return 0;

        int guaranteed = (int)Math.Floor(flatBonusAmount);
        double fractional = flatBonusAmount - guaranteed;
        if (fractional > 1e-6 && rng.NextDouble() < fractional)
            guaranteed++;

        return guaranteed;
    }

    public static bool RollTriggerScore(double score, Random rng)
    {
        if (score <= 0.0)
            return false;
        if (score >= 100.0)
            return true;

        return rng.NextDouble() * 100.0 < score;
    }

    private static double RollDouble(double minInclusive, double maxInclusive, Random rng)
    {
        if (maxInclusive <= minInclusive)
            return minInclusive;

        return minInclusive + rng.NextDouble() * (maxInclusive - minInclusive);
    }

    private static bool ContainsAny(string haystack, params string[] needles)
    {
        if (string.IsNullOrEmpty(haystack))
            return false;

        for (int i = 0; i < needles.Length; i++)
        {
            if (haystack.Contains(needles[i], StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}

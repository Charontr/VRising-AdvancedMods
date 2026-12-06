using System;

namespace AdvancedLevelSystem.Domain;

public static partial class Branches
{
    // FORM_AND_CAVALRY_DEFINITIONS
    private static SkillDefinition GetFormSkillDefinition(BranchId branch, SkillSlot slot)
    {
        return branch switch
        {
            BranchId.WolfForm => slot switch
            {
                SkillSlot.First => new SkillDefinition(SkillValueKind.PercentSpeed, 0.1, 0.5, 20.0, 1),
                SkillSlot.Second => new SkillDefinition(SkillValueKind.PercentCooldown, 0.1, 0.5, 35.0, 1),
                SkillSlot.Third => new SkillDefinition(SkillValueKind.FlatDamageReduction, 0.1, 0.5, 25.0, 1),
                SkillSlot.Fourth => new SkillDefinition(SkillValueKind.PercentMastery, 0.1, 0.5, 35.0, 1),
                _ => new SkillDefinition(SkillValueKind.FlatBonusXp, 0.1, 0.5, 50.0, 1)
            },
            BranchId.BearForm => slot switch
            {
                SkillSlot.First => new SkillDefinition(SkillValueKind.FlatDamageReduction, 0.1, 0.5, 35.0, 1),
                SkillSlot.Second => new SkillDefinition(SkillValueKind.FlatBonusDamage, 0.1, 0.5, 40.0, 1),
                SkillSlot.Third => new SkillDefinition(SkillValueKind.PercentSpeed, 0.1, 0.5, 18.0, 1),
                SkillSlot.Fourth => new SkillDefinition(SkillValueKind.PercentCooldown, 0.1, 0.5, 35.0, 1),
                _ => new SkillDefinition(SkillValueKind.FlatBonusXp, 0.1, 0.5, 50.0, 1)
            },
            BranchId.RatForm => slot switch
            {
                SkillSlot.First => new SkillDefinition(SkillValueKind.PercentSpeed, 0.1, 0.5, 22.0, 1),
                SkillSlot.Second => new SkillDefinition(SkillValueKind.FlatDamageReduction, 0.1, 0.5, 25.0, 1),
                SkillSlot.Third => new SkillDefinition(SkillValueKind.PercentMastery, 0.1, 0.5, 35.0, 1),
                SkillSlot.Fourth => new SkillDefinition(SkillValueKind.PercentCooldown, 0.1, 0.5, 35.0, 1),
                _ => new SkillDefinition(SkillValueKind.FlatBonusXp, 0.1, 0.5, 50.0, 1)
            },
            BranchId.BatForm => slot switch
            {
                SkillSlot.First => new SkillDefinition(SkillValueKind.PercentSpeed, 0.1, 0.5, 20.0, 1),
                SkillSlot.Second => new SkillDefinition(SkillValueKind.PercentMastery, 0.1, 0.5, 35.0, 1),
                SkillSlot.Third => new SkillDefinition(SkillValueKind.FlatDamageReduction, 0.1, 0.5, 25.0, 1),
                SkillSlot.Fourth => new SkillDefinition(SkillValueKind.PercentCooldown, 0.1, 0.5, 35.0, 1),
                _ => new SkillDefinition(SkillValueKind.FlatBonusXp, 0.1, 0.5, 50.0, 1)
            },
            _ => slot switch
            {
                SkillSlot.First => new SkillDefinition(SkillValueKind.PercentSpeed, 0.1, 0.5, 18.0, 1),
                SkillSlot.Second => new SkillDefinition(SkillValueKind.PercentSpeed, 0.1, 0.5, 22.0, 1),
                SkillSlot.Third => new SkillDefinition(SkillValueKind.PercentMastery, 0.1, 0.5, 35.0, 1),
                SkillSlot.Fourth => new SkillDefinition(SkillValueKind.FlatDamageReduction, 0.1, 0.5, 30.0, 1),
                _ => new SkillDefinition(SkillValueKind.FlatBonusXp, 0.1, 0.5, 50.0, 1)
            }
        };
    }

    // FORM_TOKEN_MATCHERS
    public static bool TryMapShapeshiftToken(string token, out BranchId formBranch)
    {
        formBranch = default;
        if (string.IsNullOrWhiteSpace(token))
            return false;

        string u = token.ToUpperInvariant();
        if (!u.Contains("SHAPESHIFT", StringComparison.Ordinal) &&
            !u.Contains("BATVAMPIRE", StringComparison.Ordinal))
        {
            return false;
        }

        if (u.Contains("WOLF", StringComparison.Ordinal))
        {
            formBranch = BranchId.WolfForm;
            return true;
        }

        if (u.Contains("BEAR", StringComparison.Ordinal))
        {
            formBranch = BranchId.BearForm;
            return true;
        }

        if (u.Contains("RAT", StringComparison.Ordinal))
        {
            formBranch = BranchId.RatForm;
            return true;
        }

        if (u.Contains("BAT", StringComparison.Ordinal))
        {
            formBranch = BranchId.BatForm;
            return true;
        }

        return false;
    }
}

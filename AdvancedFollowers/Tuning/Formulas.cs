using System;
using AdvancedFollowers.Roster;

namespace AdvancedFollowers.Tuning;

public static class Formulas
{
    // CONSTANTS
    public const int DefaultMaxSpiritLevel = 100;
    public const int MaxPrestigeStars = 5;
    public const double BaseLevelXp = 100.0;
    public const double XpStepPerLevel = 50.0;

    public static int GetMaxSpiritLevel() => Math.Clamp(Knobs.Instance?.MaxSpiritLevel.Value ?? DefaultMaxSpiritLevel, 1, DefaultMaxSpiritLevel);
    public static int GetPrestigeMinLevel() => Math.Clamp(Knobs.Instance?.PrestigeMinLevel.Value ?? 50, 1, GetMaxSpiritLevel());

    // CAPTURE_ODDS
    public static double CalculateCapturePercent(int mobLevel, bool isVBlood)
    {
        int clampedLv = Math.Max(0, mobLevel);
        int fiveSteps = clampedLv / 5;

        if (isVBlood)
        {
            double baseVb = Knobs.Instance?.VBloodBaseCapturePercent.Value ?? 5.0;
            double stepVb = Knobs.Instance?.VBloodCapturePerFiveLevels.Value ?? 1.0;
            return Math.Clamp(baseVb + fiveSteps * stepVb, 0.0, 95.0);
        }

        double baseMob = Knobs.Instance?.MobBaseCapturePercent.Value ?? 10.0;
        double stepMob = Knobs.Instance?.MobCapturePerFiveLevels.Value ?? 2.0;
        return Math.Clamp(baseMob + fiveSteps * stepMob, 0.0, 95.0);
    }

    // LEVEL_CURVE
    public static double CalculateRequiredXp(int currentLevel)
    {
        int lv = Math.Max(1, currentLevel);
        return BaseLevelXp + (lv - 1) * XpStepPerLevel;
    }

    public static void AdvanceSpiritLevelsOffline(SpiritRecord spirit, double amount)
    {
        int maxLv = GetMaxSpiritLevel();
        if (spirit.Level >= maxLv)
        {
            spirit.Level = maxLv;
            spirit.CurrentXp = 0.0;
            return;
        }

        if (amount <= 0.01)
            return;

        spirit.CurrentXp = Math.Round(spirit.CurrentXp + amount, 2);
        spirit.TotalEarnedXp = Math.Round(spirit.TotalEarnedXp + amount, 2);

        int safety = 0;
        while (spirit.Level < maxLv && safety++ < 120)
        {
            double req = CalculateRequiredXp(spirit.Level);
            if (spirit.CurrentXp < req)
                break;

            spirit.CurrentXp = Math.Round(spirit.CurrentXp - req, 2);
            spirit.Level++;
        }

        if (spirit.Level >= maxLv)
        {
            spirit.Level = maxLv;
            spirit.CurrentXp = 0.0;
        }
    }

    // KILL_XP_ROLL
    public static double RollVictimRawXp(int victimLevel, bool isVBlood, Random rng)
    {
        int lv = Math.Max(1, victimLevel);

        if (isVBlood)
        {
            int baseRoll = rng.Next(100, 201);
            int tierBonus = (lv / 10) * 100;
            return baseRoll + tierBonus;
        }

        return lv switch
        {
            1 => rng.Next(1, 6),
            2 => rng.Next(5, 8),
            3 => rng.Next(7, 11),
            _ => rng.Next(2 * lv + 1, 3 * lv + 2)
        };
    }

    public static double ApplyKillAttributionFactor(double rawXp, bool killedBySpirit, double synergyMultiplier)
    {
        double share = killedBySpirit ? 1.0 : 0.5;
        return Math.Round(rawXp * share * Math.Max(1.0, synergyMultiplier), 2);
    }

    // STAT_GROWTH_ROLL
    public static (int StatIndex, double Delta) RollLevelUpStatGain(Random rng)
    {
        int statIndex = rng.Next(0, 5);
        double delta = Math.Round(0.30 + rng.NextDouble() * 0.70, 2);
        return (statIndex, delta);
    }

    // DEATH_XP_PENALTY
    public static double RollDeathXpLoss(int spiritLevel, double currentXp, Random rng)
    {
        if (currentXp <= 0.5)
            return 0.0;

        double maxPct = Math.Clamp(Knobs.Instance?.DeathXpLossPercent.Value ?? 5.0, 0.0, 100.0);
        if (maxPct <= 0.01)
            return 0.0;

        double req = CalculateRequiredXp(spiritLevel);
        double pct = (maxPct * 0.60) + rng.NextDouble() * (maxPct * 0.40);
        double rawLoss = Math.Min(75.0, Math.Round(req * (pct * 0.01), 1));
        return Math.Min(currentXp, Math.Max(1.0, rawLoss));
    }

    // FUSION_SACRIFICE_XP
    public static double CalculateFusionTransferXp(double sacrificedTotalEarnedXp, int sacrificedLevel, bool sacrificedIsVBlood = false)
    {
        double halfEarned = sacrificedTotalEarnedXp * 0.50;
        double baseFloor = 60.0 + Math.Max(1, sacrificedLevel) * 20.0;
        return Math.Round(Math.Max(halfEarned, baseFloor), 1);
    }

    // PRESTIGE_MULTIPLIERS
    public static float GetSpiritPrestigePowerFactor(int prestigeStars, bool isShiny, bool hasFullCircleSynergy)
    {
        float factor = 1.0f + Math.Clamp(prestigeStars, 0, MaxPrestigeStars) * 0.12f;
        if (isShiny)
            factor *= 1.15f;
        if (hasFullCircleSynergy)
            factor *= 1.08f;
        return factor;
    }

    public static float GetPlayerBlessingPotencyFactor(int totalGearScore, int prestigeStars)
    {
        float gearBonus = Math.Clamp(totalGearScore, 0, 70) * 0.005f;
        float starBonus = Math.Clamp(prestigeStars, 0, MaxPrestigeStars) * 0.10f;
        return 1.0f + gearBonus + starBonus;
    }

    // DURATION_FORMATTING
    public static string FormatCooldownCompact(int totalSeconds)
    {
        int s = Math.Max(0, totalSeconds);
        int m = s / 60;
        int rem = s % 60;
        return m > 0 ? $"{m}:{rem:00}" : string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("{0} sn"), (object)(rem));
    }

    public static string FormatCooldownSpoken(int totalSeconds)
    {
        int s = Math.Max(0, totalSeconds);
        int m = s / 60;
        int rem = s % 60;
        if (m > 0 && rem > 0)
            return string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("{0} dk {1} sn"), (object)(m), (object)(rem));
        return m > 0 ? string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("{0} dk"), (object)(m)) : string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("{0} sn"), (object)(rem));
    }
}

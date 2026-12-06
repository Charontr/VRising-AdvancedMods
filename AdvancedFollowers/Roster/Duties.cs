using System;
using System.Collections.Generic;
using AdvancedFollowers.Lexicon;

namespace AdvancedFollowers.Roster;

public enum SpiritDutyKind
{
    None = 0,
    CastleWork = 1,
    WoodExpedition = 2,
    MineralExpedition = 3,
    HerbExpedition = 4,
    EssenceExpedition = 5
}

public sealed class CrossBossFollowerEvent
{
    public ulong PlatformId { get; set; }
    public string CharacterName { get; set; } = string.Empty;
    public int BossKind { get; set; }
    public int BossLevel { get; set; }
    public int NemesisRank { get; set; }
    public double SpiritXp { get; set; }
    public int AncientShards { get; set; }
}

public sealed class CrossFollowerPlayerState
{
    public double CastleSpeedPct { get; set; }
    public double LootBonusPct { get; set; }
}

public sealed class CrossFollowerStateDocument
{
    public Dictionary<string, CrossFollowerPlayerState> Players { get; set; } = new();
}

public static class Duties
{
    public const long ExpeditionCycleMs = 180_000L;
    public const int ShardsRequiredForEvolution = 3;

    // LABELS
    public static string GetDutyLabel(SpiritDutyKind duty) => duty switch
    {
        SpiritDutyKind.CastleWork => Phrases.DutyCastleWork,
        SpiritDutyKind.WoodExpedition => Phrases.DutyWoodExp,
        SpiritDutyKind.MineralExpedition => Phrases.DutyMineralExp,
        SpiritDutyKind.HerbExpedition => Phrases.DutyHerbExp,
        SpiritDutyKind.EssenceExpedition => Phrases.DutyEssenceExp,
        _ => Phrases.DutyIdle
    };

    public static string GetDutyShortTag(SpiritDutyKind duty) => duty switch
    {
        SpiritDutyKind.CastleWork => global::AdvancedFollowers.Locale.Get("KAL"),
        SpiritDutyKind.WoodExpedition => global::AdvancedFollowers.Locale.Get("ODN"),
        SpiritDutyKind.MineralExpedition => global::AdvancedFollowers.Locale.Get("MDN"),
        SpiritDutyKind.HerbExpedition => global::AdvancedFollowers.Locale.Get("BTK"),
        SpiritDutyKind.EssenceExpedition => global::AdvancedFollowers.Locale.Get("ESN"),
        _ => string.Empty
    };

    public static SpiritDutyKind NextDuty(SpiritDutyKind current) => current switch
    {
        SpiritDutyKind.None => SpiritDutyKind.CastleWork,
        SpiritDutyKind.CastleWork => SpiritDutyKind.WoodExpedition,
        SpiritDutyKind.WoodExpedition => SpiritDutyKind.MineralExpedition,
        SpiritDutyKind.MineralExpedition => SpiritDutyKind.HerbExpedition,
        SpiritDutyKind.HerbExpedition => SpiritDutyKind.EssenceExpedition,
        _ => SpiritDutyKind.None
    };

    public static float ComputeSpiritCastleSpeedPct(SpiritRecord sp)
    {
        double raw = (6.0 + Math.Min(12.0, sp.Level * 0.20) + sp.PrestigeStars * 2.5) * (sp.IsShiny ? 1.25 : 1.0);
        return (float)Math.Round(raw, 1);
    }

    public static int ComputeDutyProgressPct(SpiritRecord sp, long nowUnixMs)
    {
        if (sp.Duty == SpiritDutyKind.None || sp.DutyStartedUnixMs <= 0)
            return 0;

        long elapsed = Math.Max(0L, nowUnixMs - sp.DutyStartedUnixMs);
        return (int)Math.Clamp((elapsed % ExpeditionCycleMs) * 100L / ExpeditionCycleMs, 0L, 99L);
    }
}

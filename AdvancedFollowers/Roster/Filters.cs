using System;
using AdvancedFollowers.Companions;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Tuning;
using Unity.Entities;

namespace AdvancedFollowers.Roster;

public enum CaptureTargetMode
{
    All = 0,
    VBloodOnly = 1,
    NormalOnly = 2
}

public sealed class SpiritCaptureSettings
{
    public bool AutoCaptureEnabled { get; set; } = true;
    public CaptureTargetMode TargetMode { get; set; } = CaptureTargetMode.All;
    public int MinMobLevel { get; set; } = 1;
    public bool VBloodIgnoresMinLevel { get; set; } = true;
    public bool ShinyOnly { get; set; }
    public bool PreventDuplicates { get; set; }
}

public static class Filters
{
    // DEFAULTS_AND_NORMALIZATION
    public static SpiritCaptureSettings CreateDefaultSettings()
    {
        int rawTarget = Knobs.Instance?.DefaultCaptureTargetMode.Value ?? 0;
        int rawMinLv = Knobs.Instance?.DefaultCaptureMinLevel.Value ?? 1;
        return new SpiritCaptureSettings
        {
            AutoCaptureEnabled = true,
            TargetMode = Enum.IsDefined(typeof(CaptureTargetMode), rawTarget) ? (CaptureTargetMode)rawTarget : CaptureTargetMode.All,
            MinMobLevel = Math.Clamp(rawMinLv, 1, Formulas.DefaultMaxSpiritLevel),
            VBloodIgnoresMinLevel = true,
            ShinyOnly = false,
            PreventDuplicates = false
        };
    }

    public static SpiritCaptureSettings EnsureNormalized(PlayerSoulProfile profile)
    {
        profile.CaptureFilter ??= CreateDefaultSettings();
        var cfg = profile.CaptureFilter;
        if (!Enum.IsDefined(typeof(CaptureTargetMode), cfg.TargetMode))
            cfg.TargetMode = CaptureTargetMode.All;
        cfg.MinMobLevel = Math.Clamp(cfg.MinMobLevel, 1, Formulas.GetMaxSpiritLevel());
        return cfg;
    }

    public static SpiritCaptureSettings CloneSettings(SpiritCaptureSettings src)
    {
        return new SpiritCaptureSettings
        {
            AutoCaptureEnabled = src.AutoCaptureEnabled,
            TargetMode = src.TargetMode,
            MinMobLevel = src.MinMobLevel,
            VBloodIgnoresMinLevel = src.VBloodIgnoresMinLevel,
            ShinyOnly = src.ShinyOnly,
            PreventDuplicates = src.PreventDuplicates
        };
    }

    // CAPTURE_ELIGIBILITY_CHECKS
    public static bool PassesPreRollFilter(PlayerSoulProfile profile, int mobLevel, bool isVBlood, int prefabGuid)
    {
        var cfg = EnsureNormalized(profile);
        if (!cfg.AutoCaptureEnabled)
            return false;

        if (cfg.TargetMode == CaptureTargetMode.VBloodOnly && !isVBlood)
            return false;

        if (cfg.TargetMode == CaptureTargetMode.NormalOnly && isVBlood)
            return false;

        bool bypassLevel = isVBlood && cfg.VBloodIgnoresMinLevel && cfg.TargetMode != CaptureTargetMode.VBloodOnly;
        if (!bypassLevel && mobLevel < cfg.MinMobLevel)
            return false;

        if (cfg.PreventDuplicates && prefabGuid != 0)
        {
            for (int i = 0; i < profile.Pool.Count; i++)
            {
                if (profile.Pool[i].PrefabGuid == prefabGuid)
                    return false;
            }
        }

        return true;
    }

    public static bool PassesPostRollFilter(PlayerSoulProfile profile, bool isShiny)
    {
        var cfg = EnsureNormalized(profile);
        return !cfg.ShinyOnly || isShiny;
    }

    // UI_AND_CHAT_SUMMARIES
    public static bool HasCustomFilterActive(SpiritCaptureSettings cfg)
    {
        return !cfg.AutoCaptureEnabled ||
               cfg.TargetMode != CaptureTargetMode.All ||
               cfg.MinMobLevel > 1 ||
               cfg.ShinyOnly ||
               cfg.PreventDuplicates;
    }

    public static string BuildCompactBadge(SpiritCaptureSettings cfg)
    {
        if (!cfg.AutoCaptureEnabled)
            return global::AdvancedFollowers.Locale.Get("Yakalama: Kapalı");

        if (!HasCustomFilterActive(cfg))
            return string.Empty;

        string target = cfg.TargetMode switch
        {
            CaptureTargetMode.VBloodOnly => global::AdvancedFollowers.Locale.Get("Sadece V-Kanı"),
            CaptureTargetMode.NormalOnly => global::AdvancedFollowers.Locale.Get("Sadece Normal"),
            _ => global::AdvancedFollowers.Locale.Get("Tümü")
        };

        string lv = cfg.MinMobLevel > 1 ? string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("Sv.{0}+"), (object)(cfg.MinMobLevel)) : string.Empty;
        string shiny = cfg.ShinyOnly ? global::AdvancedFollowers.Locale.Get("Kadim") : string.Empty;
        string core = cfg.TargetMode != CaptureTargetMode.All ? target : string.Empty;

        if (!string.IsNullOrEmpty(core) && !string.IsNullOrEmpty(lv))
            core += $" {lv}";
        else if (string.IsNullOrEmpty(core))
            core = !string.IsNullOrEmpty(lv) ? lv : (shiny.Length > 0 ? global::AdvancedFollowers.Locale.Get("Sadece Kadim") : global::AdvancedFollowers.Locale.Get("Tekrarsız"));

        if (cfg.ShinyOnly && !core.Contains(Locale.Get("Kadim"), StringComparison.Ordinal))
            core += global::AdvancedFollowers.Locale.Get(" · Kadim");

        return string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("Filtre: {0}"), (object)(core));
    }

    public static string BuildDetailedSummary(SpiritCaptureSettings cfg)
    {
        if (!cfg.AutoCaptureEnabled)
            return global::AdvancedFollowers.Locale.Get("Otomatik ruh yakalama şu an duraklatıldı; hiçbir yaratık mühürlenmez.");

        string targetDesc = cfg.TargetMode switch
        {
            CaptureTargetMode.VBloodOnly => global::AdvancedFollowers.Locale.Get("yalnızca V-Kanı patronları"),
            CaptureTargetMode.NormalOnly => global::AdvancedFollowers.Locale.Get("yalnızca normal yaratıklar"),
            _ => global::AdvancedFollowers.Locale.Get("normal yaratıklar ve V-Kanı patronları")
        };

        string lvDesc = cfg.MinMobLevel <= 1
            ? global::AdvancedFollowers.Locale.Get("her seviyede")
            : (cfg.TargetMode == CaptureTargetMode.All && cfg.VBloodIgnoresMinLevel
                ? string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("Sv.{0}+ (V-Kanı her seviyede)"), (object)(cfg.MinMobLevel))
                : string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("Sv.{0} ve üzerinde"), (object)(cfg.MinMobLevel)));

        string extra = string.Empty;
        if (cfg.ShinyOnly && cfg.PreventDuplicates)
            extra = global::AdvancedFollowers.Locale.Get(" · Sadece Kadim ve tekrarsız.");
        else if (cfg.ShinyOnly)
            extra = global::AdvancedFollowers.Locale.Get(" · Yalnızca Kadim gelenler.");
        else if (cfg.PreventDuplicates)
            extra = global::AdvancedFollowers.Locale.Get(" · Mahzende aynı tür varsa atlanır.");

        return string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("Aktif Kural: {0} {1} mühürlenir{2}"), (object)(lvDesc), (object)(targetDesc), (object)(extra));
    }

    // SERVER_UI_AND_CHAT_HANDLERS
    public static void HandleUiFilterAction(EntityManager em, in PlayerActor player, PlayerSoulProfile profile, string[] tokens)
    {
        if (tokens.Length < 2)
            return;

        var cfg = EnsureNormalized(profile);
        string sub = tokens[1].ToLowerInvariant();
        int maxLv = Formulas.GetMaxSpiritLevel();

        switch (sub)
        {
            case "toggle":
                cfg.AutoCaptureEnabled = !cfg.AutoCaptureEnabled;
                break;
            case "target":
                if (tokens.Length >= 3 && int.TryParse(tokens[2], out int tMode) && Enum.IsDefined(typeof(CaptureTargetMode), tMode))
                    cfg.TargetMode = (CaptureTargetMode)tMode;
                break;
            case "minlv":
                if (tokens.Length >= 3 && int.TryParse(tokens[2], out int minLv))
                    cfg.MinMobLevel = Math.Clamp(minLv, 1, maxLv);
                break;
            case "vbbypass":
                cfg.VBloodIgnoresMinLevel = !cfg.VBloodIgnoresMinLevel;
                break;
            case "shiny":
                cfg.ShinyOnly = !cfg.ShinyOnly;
                break;
            case "nodup":
                cfg.PreventDuplicates = !cfg.PreventDuplicates;
                break;
            case "reset":
                profile.CaptureFilter = CreateDefaultSettings();
                break;
        }

        PersistAndSync(em, in player, profile, false);
    }

    public static void HandleChatFilterCommand(EntityManager em, in PlayerActor player, PlayerSoulProfile profile, string[] parts)
    {
        var cfg = EnsureNormalized(profile);
        int maxLv = Formulas.GetMaxSpiritLevel();

        if (parts.Length >= 2)
        {
            string arg = Phrases.NormalizeForMatch(parts[1]);
            if (int.TryParse(arg, out int directLv))
            {
                cfg.MinMobLevel = Math.Clamp(directLv, 1, maxLv);
            }
            else switch (arg)
            {
                case "vblood":
                case "vkani":
                case "patron":
                case "boss":
                    cfg.TargetMode = CaptureTargetMode.VBloodOnly;
                    break;
                case "normal":
                case "yaratik":
                    cfg.TargetMode = CaptureTargetMode.NormalOnly;
                    break;
                case "tumu":
                case "all":
                case "hepsi":
                    cfg.TargetMode = CaptureTargetMode.All;
                    break;
                case "ancestral":
                case "kadim":
                    cfg.ShinyOnly = !cfg.ShinyOnly;
                    break;
                case "duplicates":
                case "tekrar":
                    cfg.PreventDuplicates = !cfg.PreventDuplicates;
                    break;
                case "off":
                case "kapat":
                case "durdur":
                    cfg.AutoCaptureEnabled = false;
                    break;
                case "on":
                case "ac":
                case "aktif":
                    cfg.AutoCaptureEnabled = true;
                    break;
                case "level":
                case "sv":
                case "seviye":
                    if (parts.Length >= 3 && int.TryParse(parts[2], out int parsedLv))
                        cfg.MinMobLevel = Math.Clamp(parsedLv, 1, maxLv);
                    break;
                case "sifirla":
                case "reset":
                    profile.CaptureFilter = CreateDefaultSettings();
                    cfg = profile.CaptureFilter;
                    break;
            }
        }

        PersistAndSync(em, in player, profile, true);
    }

    private static void PersistAndSync(EntityManager em, in PlayerActor player, PlayerSoulProfile profile, bool notifyChat)
    {
        float curHp = 0f, maxHp = 0f;
        bool bat = false;
        string focus = string.Empty;
        if (Summoner.TryGetActiveSession(player.PlatformId, out var sess))
        {
            bat = sess.IsBatPhased;
            focus = sess.FocusTargetName;
            if (Bridge.Exists(em, sess.SpiritEntity) && Bridge.TryRead<ProjectM.Health>(em, sess.SpiritEntity, out var hp))
            {
                curHp = hp.Value;
                maxHp = hp.MaxHealth._Value;
            }
        }

        Vault.Instance?.MarkDirty();
        Vault.Instance?.WriteHudSnapshot(profile, curHp, maxHp, bat, focus, player.CharacterEntity);
        if (notifyChat)
            Bridge.SendChat(em, player.UserComponent, BuildDetailedSummary(EnsureNormalized(profile)));
    }
}

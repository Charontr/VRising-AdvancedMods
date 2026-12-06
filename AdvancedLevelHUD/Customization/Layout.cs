using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using AdvancedLevelHUD.Vocabulary;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace AdvancedLevelHUD.Customization;

// THEME_ENUM_AND_PALETTE
public enum HudThemeId
{
    Crimson = 0,
    Brass = 1,
    Frost = 2,
    Emerald = 3
}

public readonly record struct ThemePalette(
    Color RimColor,
    Color WindowBg,
    Color HeaderBg,
    Color CardBg,
    Color CardSelectedBg,
    Color CardHoverBg,
    Color BorderColor,
    Color Accent,
    Color AccentSoft,
    Color GoldHighlight,
    Color TextPrimary,
    Color TextSecondary,
    Color TextMuted,
    Color BarTrackBg);

// PERSISTED_USER_SETTINGS
public sealed class HudUserSettings
{
    public int LayoutVersion { get; set; } = 4;
    public string ToggleKeyName { get; set; } = "K";
    public int Theme { get; set; } = (int)HudThemeId.Crimson;
    public float UiScale { get; set; } = 0.98f;
    public float FontScale { get; set; } = 1.0f;
    public float PanelOpacity { get; set; } = 0.97f;
    public float TrackerOpacity { get; set; } = 0.46f;
    public bool ShowMiniTracker { get; set; } = true;
    public bool TrackerCollapsed { get; set; }
    public bool AutoTrackRecentBranch { get; set; } = true;
    public bool ShowTrackerSubskills { get; set; }
    public int MaxTrackerRows { get; set; } = 2;
    public float MainPosX { get; set; } = 0f;
    public float MainPosY { get; set; } = 8f;
    public float TrackerPosX { get; set; } = -18f;
    public float TrackerPosY { get; set; } = -196f;
    public bool ActiveOnlyFilter { get; set; }
    public int SortMode { get; set; }
    public List<string> PinnedBranches { get; set; } = new() { "Lumberjack", "Sword" };
}

public static class Layout
{
    // CONSTANTS
    private static readonly UTF8Encoding Utf8NoBom = new(false);
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    // STATE
    public static HudUserSettings Current { get; private set; } = new();
    public static string DataDirectory { get; private set; } = string.Empty;
    public static int Revision { get; private set; } = 1;

    private static string _settingsPath = string.Empty;
    private static ConfigEntry<string>? _cfgHotkey;

    // INITIALIZATION
    public static void Initialize(ConfigFile config)
    {
        var cfgFolder = config.Bind("Genel", "DataFolderName", "AdvancedLevelData", global::AdvancedLevelHUD.Locale.Get("AdvancedLevelSystem veri klasörü adı."));
        _cfgHotkey = config.Bind("Genel", "DefaultToggleKey", "K", global::AdvancedLevelHUD.Locale.Get("Varsayılan HUD açma/kapama tuşu."));

        string rawFolder = string.IsNullOrWhiteSpace(cfgFolder.Value) ? "AdvancedLevelData" : cfgFolder.Value.Trim();
        DataDirectory = Path.IsPathRooted(rawFolder)
            ? rawFolder
            : Path.GetFullPath(Path.Combine(Paths.BepInExRootPath, rawFolder));

        Directory.CreateDirectory(DataDirectory);
        _settingsPath = Path.Combine(DataDirectory, "hud_settings.json");
        LoadFromDisk();
    }

    public static void LoadFromDisk()
    {
        try
        {
            if (File.Exists(_settingsPath))
            {
                string json = File.ReadAllText(_settingsPath, Utf8NoBom);
                var parsed = JsonSerializer.Deserialize<HudUserSettings>(json, JsonOpts);
                if (parsed != null)
                {
                    bool migrated = false;
                    if (parsed.LayoutVersion < 4)
                    {
                        parsed.TrackerOpacity = Math.Clamp(Math.Max(parsed.TrackerOpacity, 0.44f), 0.12f, 0.92f);
                        if (Math.Abs(parsed.TrackerPosX - (-14f)) < 4f && Math.Abs(parsed.TrackerPosY - (-188f)) < 12f)
                        {
                            parsed.TrackerPosX = -18f;
                            parsed.TrackerPosY = -196f;
                        }

                        parsed.LayoutVersion = 4;
                        migrated = true;
                    }

                    Current = parsed;
                    ClampSettings();
                    if (migrated)
                        SaveToDisk();
                    else
                        Revision++;
                    return;
                }
            }
        }
        catch
        {
        }

        Current = new HudUserSettings
        {
            ToggleKeyName = string.IsNullOrWhiteSpace(_cfgHotkey?.Value) ? "K" : _cfgHotkey!.Value.Trim()
        };
        ClampSettings();
        SaveToDisk();
    }

    public static void SaveToDisk()
    {
        ClampSettings();
        Revision++;

        if (string.IsNullOrEmpty(_settingsPath))
            return;

        try
        {
            if (_cfgHotkey != null)
                _cfgHotkey.Value = Current.ToggleKeyName;

            string json = JsonSerializer.Serialize(Current, JsonOpts);
            string tmp = _settingsPath + ".tmp";
            File.WriteAllText(tmp, json, Utf8NoBom);
            File.Move(tmp, _settingsPath, true);
        }
        catch
        {
        }
    }

    public static void NotifyHostScaleChanged() => Revision++;

    public static void ResetPositions()
    {
        Current.MainPosX = 0f;
        Current.MainPosY = 8f;
        Current.TrackerPosX = -18f;
        Current.TrackerPosY = -196f;
        SaveToDisk();
    }

    public static void ResetAllToDefaults()
    {
        var pinned = new List<string>(Current.PinnedBranches);
        Current = new HudUserSettings
        {
            PinnedBranches = pinned.Count > 0 ? pinned : new List<string> { "Lumberjack", "Sword" }
        };
        SaveToDisk();
    }

    public static bool IsPinned(string branchKey)
    {
        for (int i = 0; i < Current.PinnedBranches.Count; i++)
        {
            if (string.Equals(Current.PinnedBranches[i], branchKey, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    public static void TogglePin(string branchKey)
    {
        for (int i = Current.PinnedBranches.Count - 1; i >= 0; i--)
        {
            if (string.Equals(Current.PinnedBranches[i], branchKey, StringComparison.OrdinalIgnoreCase))
            {
                Current.PinnedBranches.RemoveAt(i);
                SaveToDisk();
                return;
            }
        }

        if (Current.PinnedBranches.Count >= 6)
            Current.PinnedBranches.RemoveAt(0);

        Current.PinnedBranches.Add(branchKey);
        SaveToDisk();
    }

    public static KeyCode GetToggleKeyCode()
    {
        if (Enum.TryParse<KeyCode>(Current.ToggleKeyName, true, out var kc) && kc != KeyCode.None)
            return kc;

        return KeyCode.K;
    }

    private static void ClampSettings()
    {
        if (string.IsNullOrWhiteSpace(Current.ToggleKeyName))
            Current.ToggleKeyName = "K";

        Current.Theme = Math.Clamp(Current.Theme, 0, 3);
        Current.UiScale = Math.Clamp(Current.UiScale, 0.70f, 1.25f);
        Current.FontScale = Math.Clamp(Current.FontScale, 0.85f, 1.20f);
        Current.PanelOpacity = Math.Clamp(Current.PanelOpacity, 0.65f, 1.0f);
        Current.TrackerOpacity = Math.Clamp(Current.TrackerOpacity, 0.08f, 0.92f);
        Current.MaxTrackerRows = Math.Clamp(Current.MaxTrackerRows, 1, 4);
        Current.SortMode = Math.Clamp(Current.SortMode, 0, 2);
        Current.MainPosX = Math.Clamp(Current.MainPosX, -760f, 760f);
        Current.MainPosY = Math.Clamp(Current.MainPosY, -420f, 420f);
        Current.TrackerPosX = Math.Clamp(Current.TrackerPosX, -1660f, -6f);
        Current.TrackerPosY = Math.Clamp(Current.TrackerPosY, -1020f, -6f);
        Current.PinnedBranches ??= new List<string>();
    }

    // OBSIDIAN_SLATE_PALETTES
    public static ThemePalette GetPalette() => (HudThemeId)Current.Theme switch
    {
        HudThemeId.Brass => new ThemePalette(
            RimColor: new Color(0.84f, 0.69f, 0.38f, 0.32f),
            WindowBg: new Color(0.035f, 0.038f, 0.052f, 0.97f),
            HeaderBg: new Color(0.055f, 0.058f, 0.078f, 0.96f),
            CardBg: new Color(0.072f, 0.076f, 0.102f, 0.94f),
            CardSelectedBg: new Color(0.165f, 0.138f, 0.082f, 0.96f),
            CardHoverBg: new Color(0.118f, 0.108f, 0.132f, 0.96f),
            BorderColor: new Color(0.76f, 0.63f, 0.36f, 0.22f),
            Accent: new Color(0.92f, 0.74f, 0.36f, 1f),
            AccentSoft: new Color(0.92f, 0.74f, 0.36f, 0.20f),
            GoldHighlight: new Color(0.98f, 0.86f, 0.54f, 1f),
            TextPrimary: new Color(0.96f, 0.95f, 0.92f, 1f),
            TextSecondary: new Color(0.73f, 0.72f, 0.76f, 1f),
            TextMuted: new Color(0.48f, 0.49f, 0.55f, 1f),
            BarTrackBg: new Color(0.020f, 0.022f, 0.032f, 0.92f)),

        HudThemeId.Frost => new ThemePalette(
            RimColor: new Color(0.36f, 0.72f, 0.94f, 0.30f),
            WindowBg: new Color(0.030f, 0.040f, 0.058f, 0.97f),
            HeaderBg: new Color(0.045f, 0.060f, 0.086f, 0.96f),
            CardBg: new Color(0.060f, 0.078f, 0.112f, 0.94f),
            CardSelectedBg: new Color(0.085f, 0.155f, 0.235f, 0.96f),
            CardHoverBg: new Color(0.082f, 0.118f, 0.175f, 0.96f),
            BorderColor: new Color(0.38f, 0.68f, 0.90f, 0.22f),
            Accent: new Color(0.32f, 0.76f, 0.96f, 1f),
            AccentSoft: new Color(0.32f, 0.76f, 0.96f, 0.20f),
            GoldHighlight: new Color(0.94f, 0.85f, 0.56f, 1f),
            TextPrimary: new Color(0.94f, 0.97f, 1.00f, 1f),
            TextSecondary: new Color(0.70f, 0.79f, 0.88f, 1f),
            TextMuted: new Color(0.46f, 0.55f, 0.66f, 1f),
            BarTrackBg: new Color(0.018f, 0.024f, 0.038f, 0.92f)),

        HudThemeId.Emerald => new ThemePalette(
            RimColor: new Color(0.28f, 0.82f, 0.58f, 0.30f),
            WindowBg: new Color(0.030f, 0.044f, 0.046f, 0.97f),
            HeaderBg: new Color(0.044f, 0.064f, 0.066f, 0.96f),
            CardBg: new Color(0.058f, 0.082f, 0.086f, 0.94f),
            CardSelectedBg: new Color(0.078f, 0.175f, 0.142f, 0.96f),
            CardHoverBg: new Color(0.076f, 0.128f, 0.116f, 0.96f),
            BorderColor: new Color(0.32f, 0.76f, 0.56f, 0.22f),
            Accent: new Color(0.28f, 0.84f, 0.60f, 1f),
            AccentSoft: new Color(0.28f, 0.84f, 0.60f, 0.20f),
            GoldHighlight: new Color(0.95f, 0.85f, 0.54f, 1f),
            TextPrimary: new Color(0.94f, 0.98f, 0.96f, 1f),
            TextSecondary: new Color(0.70f, 0.82f, 0.77f, 1f),
            TextMuted: new Color(0.46f, 0.58f, 0.54f, 1f),
            BarTrackBg: new Color(0.018f, 0.026f, 0.028f, 0.92f)),

        _ => new ThemePalette(
            RimColor: new Color(0.88f, 0.22f, 0.32f, 0.32f),
            WindowBg: new Color(0.034f, 0.037f, 0.052f, 0.97f),
            HeaderBg: new Color(0.052f, 0.056f, 0.078f, 0.96f),
            CardBg: new Color(0.068f, 0.074f, 0.102f, 0.94f),
            CardSelectedBg: new Color(0.215f, 0.075f, 0.115f, 0.96f),
            CardHoverBg: new Color(0.115f, 0.092f, 0.132f, 0.96f),
            BorderColor: new Color(0.62f, 0.66f, 0.78f, 0.16f),
            Accent: new Color(0.90f, 0.22f, 0.32f, 1f),
            AccentSoft: new Color(0.90f, 0.22f, 0.32f, 0.20f),
            GoldHighlight: new Color(0.95f, 0.82f, 0.52f, 1f),
            TextPrimary: new Color(0.95f, 0.95f, 0.97f, 1f),
            TextSecondary: new Color(0.71f, 0.73f, 0.79f, 1f),
            TextMuted: new Color(0.47f, 0.50f, 0.58f, 1f),
            BarTrackBg: new Color(0.020f, 0.022f, 0.034f, 0.92f))
    };

    public static string GetThemeDisplayName(HudThemeId theme) => theme switch
    {
        HudThemeId.Brass => Captions.ThemeGold,
        HudThemeId.Frost => Captions.ThemeFrost,
        HudThemeId.Emerald => Captions.ThemeEmerald,
        _ => Captions.ThemeCrimson
    };
}

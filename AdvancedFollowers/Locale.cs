using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using BepInEx.Configuration;

namespace AdvancedFollowers;

public static class Locale
{
    // STATE
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    private static readonly Lazy<Dictionary<string, string>> Translations = new(Read);
    private static ConfigEntry<string>? selection;
    private static bool english = Detect();
    internal static IReadOnlyDictionary<string, string> Catalog => Translations.Value;
    public static bool IsEnglish => english;
    public static CultureInfo Culture => english ? English : Turkish;
    public static string Language => english ? "en" : "tr";
    public static string Selected => selection?.Value ?? "auto";

    // CONFIGURATION
    public static void Configure(ConfigFile config)
    {
        selection = config.Bind("Localization", "Language", "auto", new ConfigDescription(
            "Dil / Language: auto, tr (Türkçe), en (English). Yeniden başlat / Restart to apply. Auto: system locale; other languages fall back to Turkish.",
            new AcceptableValueList<string>("auto", "tr", "en")));
        english = selection.Value == "en" || selection.Value == "auto" && Detect();
    }

    public static void Select(string value)
    {
        if (selection == null || value != "auto" && value != "tr" && value != "en")
            return;
        selection.Value = value;
        selection.ConfigFile.Save();
    }

    // DISPLAY
    public static string Get(string text)
    {
        if (english && Translations.Value.TryGetValue(text, out string? translated))
            return translated;
        return text;
    }

    public static string Display(string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;
        if (Translations.Value.TryGetValue(text, out string? translated))
            return english ? translated : text;
        if (!english)
            foreach (var pair in Translations.Value)
                if (string.Equals(pair.Value, text, StringComparison.Ordinal))
                    return pair.Key;
        return text;
    }

    public static bool Matches(string query, string text)
    {
        if (string.Equals(query, text, StringComparison.OrdinalIgnoreCase))
            return true;
        if (Translations.Value.TryGetValue(text, out string? translated))
            return string.Equals(query, translated, StringComparison.OrdinalIgnoreCase);
        foreach (var pair in Translations.Value)
            if (pair.Value == text && string.Equals(query, pair.Key, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    public static IEnumerable<string> Variants(string text)
    {
        yield return text;
        if (Translations.Value.TryGetValue(text, out string? translated))
            yield return translated;
        foreach (var pair in Translations.Value)
            if (pair.Value == text)
                yield return pair.Key;
    }

    public static string Choice => Selected switch
    {
        "tr" => "Türkçe",
        "en" => "English",
        _ => Get("Otomatik")
    };

    public static void Cycle()
    {
        Select(Selected == "auto" ? "tr" : Selected == "tr" ? "en" : "auto");
    }

    // RESOURCES
    private static bool Detect()
    {
        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "en";
    }

    private static Dictionary<string, string> Read()
    {
        using Stream? stream = typeof(Locale).Assembly.GetManifestResourceStream("AdvancedFollowers.English.json");
        if (stream == null)
            throw new InvalidOperationException("Missing embedded language catalog: AdvancedFollowers.English.json");
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream) ?? new(StringComparer.Ordinal);
    }
}

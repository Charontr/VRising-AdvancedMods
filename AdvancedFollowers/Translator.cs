using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using AdvancedFollowers.Companions;
using AdvancedFollowers.Roster;

namespace AdvancedFollowers;

public static class Translator
{
    // FORMATTED_SNAPSHOT_TEXT
    private sealed record Pattern(string Source, string Target, int Specificity, Regex Matcher);
    private static readonly Regex Hole = new(@"\{(\d+)(?:,-?\d+)?(?::[^}]+)?\}", RegexOptions.CultureInvariant);
    private static readonly Lazy<Pattern[]> Patterns = new(BuildPatterns);
    private static readonly Lazy<(Dictionary<string, string> Words, Regex Pattern)> Names = new(BuildNames);
    private static readonly ConcurrentDictionary<string, string> Cache = new(StringComparer.Ordinal);

    public static void Apply(HudSnapshotDocument snapshot)
    {
        if (snapshot.Language == Locale.Language)
            return;
        foreach (var spirit in snapshot.Spirits)
        {
            spirit.ArchetypeName = SpiritRecord.GetArchetypeLabel(spirit.Archetype);
            spirit.DutyLabel = Duties.GetDutyLabel(spirit.Duty);
            spirit.DutyShortTag = Duties.GetDutyShortTag(spirit.Duty);
            int score = (int)MathF.Round(spirit.Gear.TotalGearLevel);
            for (int i = 0; i < spirit.Blessings.Count; i++)
                spirit.Blessings[i] = Blessings.FormatBlessingView(spirit.Blessings[i].Id, score, spirit.PrestigeStars);
            spirit.Gear.EffectsSummary = Arsenal.BuildEffectsSummary(spirit.Gear.EffectFlags, spirit.Gear.EffectPotency);
            spirit.Gear.ActiveSetName = Name(spirit.Gear.ActiveSetName);
            foreach (var item in spirit.Equipment)
            {
                item.DisplayName = Name(item.DisplayName);
                item.StatSummary = Summary(item.StatSummary);
            }
        }
        foreach (var item in snapshot.BagItems)
        {
            item.DisplayName = Name(item.DisplayName);
            item.StatSummary = Summary(item.StatSummary);
        }
        foreach (var synergy in snapshot.Synergies)
        {
            synergy.Name = Locale.Display(synergy.Name);
            synergy.Summary = Locale.Display(synergy.Summary);
        }
        snapshot.Language = Locale.Language;
    }

    public static string Summary(string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;
        if (Cache.TryGetValue(text, out string? cached))
            return cached;
        string result = string.Join("  ·  ", text.Split("  ·  ", StringSplitOptions.None).Select(Translate));
        if (Cache.Count >= 2048)
            Cache.Clear();
        Cache.TryAdd(text, result);
        return result;
    }

    public static string Name(string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;
        var names = Names.Value;
        return names.Pattern.Replace(text, match => names.Words[match.Value]);
    }

    private static (Dictionary<string, string>, Regex) BuildNames()
    {
        var replacements = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in Locale.Catalog)
        {
            string source = Locale.IsEnglish ? pair.Key : pair.Value;
            string target = Locale.IsEnglish ? pair.Value : pair.Key;
            if (source.Length < 2 || source.Contains('{') || source.Contains('<') || source == target)
                continue;
            replacements.TryAdd(source, target);
        }
        string pattern = @"(?<!\p{L})(?:" + string.Join("|", replacements.Keys.OrderByDescending(x => x.Length).Select(Regex.Escape)) + @")(?!\p{L})";
        return (replacements, new Regex(pattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50)));
    }

    private static string Translate(string text)
    {
        string exact = Locale.Display(text);
        if (exact != text)
            return exact;
        foreach (var pattern in Patterns.Value)
        {
            if (!text.StartsWith(pattern.Source, StringComparison.Ordinal))
                continue;
            Match match = pattern.Matcher.Match(text);
            if (!match.Success)
                continue;
            return Hole.Replace(pattern.Target, hole =>
            {
                string value = match.Groups["p" + hole.Groups[1].Value].Value;
                CultureInfo source = CultureInfo.GetCultureInfo(Locale.IsEnglish ? "tr-TR" : "en-US");
                if (decimal.TryParse(value, NumberStyles.Float, source, out decimal number))
                    return number.ToString("0.############################", Locale.Culture);
                return Locale.Display(value);
            });
        }
        return text;
    }

    private static Pattern[] BuildPatterns()
    {
        var result = new List<Pattern>();
        foreach (var pair in Locale.Catalog)
        {
            string source = Locale.IsEnglish ? pair.Key : pair.Value;
            string target = Locale.IsEnglish ? pair.Value : pair.Key;
            MatchCollection holes = Hole.Matches(source);
            if (holes.Count == 0)
                continue;
            var pattern = new StringBuilder("\\A");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            int offset = 0;
            foreach (Match hole in holes)
            {
                pattern.Append(Regex.Escape(source[offset..hole.Index]));
                string id = "p" + hole.Groups[1].Value;
                pattern.Append(seen.Add(id) ? "(?<" + id + ">.+?)" : "\\k<" + id + ">");
                offset = hole.Index + hole.Length;
            }
            pattern.Append(Regex.Escape(source[offset..])).Append("\\z");
            result.Add(new Pattern(source[..holes[0].Index], target, Hole.Replace(source, string.Empty).Length,
                new Regex(pattern.ToString(), RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50))));
        }
        return result.OrderByDescending(x => x.Specificity).ThenByDescending(x => x.Source.Length).ToArray();
    }
}

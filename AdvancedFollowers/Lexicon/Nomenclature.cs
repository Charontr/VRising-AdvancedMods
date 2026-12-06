using AdvancedFollowers.Companions;
using System;
using System.Collections.Generic;
using ProjectM;
using Unity.Entities;

namespace AdvancedFollowers.Lexicon;

public static partial class Nomenclature
{
    static Nomenclature() { }

    // DISPLAY_NAME_RESOLUTION
    public static unsafe string ResolveUnitDisplayName(EntityManager em, Entity unitEntity, string prefabName, bool isVBlood)
    {
        try
        {
            if (em.Exists(unitEntity) && Bridge.Has<CharacterHUD>(em, unitEntity))
            {
                var chud = em.GetComponentData<CharacterHUD>(unitEntity);
                if (Stunlock.Localization.Localization.Initialized && Stunlock.Localization.Localization.HasKey(chud.LocalizedName))
                {
                    string loc = Phrases.SanitizeAsciiAndTurkish(Stunlock.Localization.Localization.Get(chud.LocalizedName, false));
                    if (!string.IsNullOrWhiteSpace(loc) && !loc.StartsWith("CHAR_", StringComparison.OrdinalIgnoreCase))
                        return loc;
                }

                string hudRaw = Phrases.SanitizeAsciiAndTurkish(chud.Name.ToString());
                if (!string.IsNullOrWhiteSpace(hudRaw) && !hudRaw.StartsWith("CHAR_", StringComparison.OrdinalIgnoreCase))
                    return hudRaw;
            }
        }
        catch
        {
        }

        return HumanizePrefabName(prefabName, isVBlood);
    }

    public static string HumanizePrefabName(string prefabName, bool isVBlood)
    {
        if (string.IsNullOrWhiteSpace(prefabName))
            return isVBlood ? global::AdvancedFollowers.Locale.Get("Kadim V-Kanı") : global::AdvancedFollowers.Locale.Get("Gezgin Ruh");

        string[] parts = prefabName.Split('_', StringSplitOptions.RemoveEmptyEntries);
        var translated = new List<string>(4);
        for (int i = 0; i < parts.Length; i++)
        {
            string token = parts[i];
            if (IgnoredTokens.Contains(token) || int.TryParse(token, out _))
                continue;

            if (TokenMap.TryGetValue(token, out string? tr))
            {
                string label = Locale.IsEnglish ? Locale.Display(tr) : tr;
                if (!translated.Contains(label))
                    translated.Add(label);
                continue;
            }

            bool matchedSub = false;
            foreach (var kv in TokenMap)
            {
                if (token.Contains(kv.Key, StringComparison.OrdinalIgnoreCase))
                {
                    if (!translated.Contains(kv.Value))
                        translated.Add(kv.Value);
                    matchedSub = true;
                }
            }

            if (!matchedSub && token.Length > 2)
                translated.Add(Phrases.SanitizeAsciiAndTurkish(token));

            if (translated.Count >= 3)
                break;
        }

        if (translated.Count == 0)
            return isVBlood ? global::AdvancedFollowers.Locale.Get("V-Kanı Muhafızı") : global::AdvancedFollowers.Locale.Get("Savaşçı Ruh");

        return string.Join(" ", translated);
    }

    public static string ResolveFriendlyItemName(string itemPrefabName)
    {
        if (string.IsNullOrWhiteSpace(itemPrefabName))
            return global::AdvancedFollowers.Locale.Get("Kaynak");

        if (ItemFriendlyNames.TryGetValue(itemPrefabName, out string? known))
            return known;

        string u = itemPrefabName.ToUpperInvariant();
        if (u.Contains("WOOD")) return global::AdvancedFollowers.Locale.Get("Odun");
        if (u.Contains("COPPER")) return global::AdvancedFollowers.Locale.Get("Bakır Cevheri");
        if (u.Contains("IRON")) return global::AdvancedFollowers.Locale.Get("Demir Cevheri");
        if (u.Contains("SILVER") && u.Contains("COIN")) return global::AdvancedFollowers.Locale.Get("Gümüş Para");
        if (u.Contains("SILVER")) return global::AdvancedFollowers.Locale.Get("Gümüş Cevheri");
        if (u.Contains("GOLD")) return global::AdvancedFollowers.Locale.Get("Altın Cevheri");
        if (u.Contains("SULPHUR")) return global::AdvancedFollowers.Locale.Get("Kükürt Cevheri");
        if (u.Contains("STONE")) return global::AdvancedFollowers.Locale.Get("Taş");
        if (u.Contains("FIBER")) return global::AdvancedFollowers.Locale.Get("Bitki Lifi");
        if (u.Contains("BLOODESSENCE")) return global::AdvancedFollowers.Locale.Get("Kan Özü");
        return global::AdvancedFollowers.Locale.Get("Kaynak");
    }

    public static string BuildInitials(string displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
            return global::AdvancedFollowers.Locale.Get("RH");

        string[] words = displayName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length >= 2)
            return $"{char.ToUpper(words[0][0], Phrases.Turkish)}{char.ToUpper(words[1][0], Phrases.Turkish)}";

        return words[0].Length >= 2
            ? words[0][..2].ToUpper(Phrases.Turkish)
            : words[0].ToUpper(Phrases.Turkish);
    }

    // EQUIPMENT_NAME_RESOLUTION
    public static string HumanizeEquipmentName(string prefabName, string fallbackSlotLabel)
    {
        if (string.IsNullOrWhiteSpace(prefabName))
            return fallbackSlotLabel;

        string[] parts = prefabName.Split('_', StringSplitOptions.RemoveEmptyEntries);
        var translated = new List<string>(5);

        for (int i = 0; i < parts.Length; i++)
        {
            string tok = parts[i];
            if (GearIgnoredTokens.Contains(tok) || int.TryParse(tok, out _))
                continue;

            if (GearTokenMap.TryGetValue(tok, out string? exact))
            {
                if (!translated.Contains(exact))
                    translated.Add(exact);
                continue;
            }

            if (TokenMap.TryGetValue(tok, out string? unitTok))
            {
                if (!translated.Contains(unitTok))
                    translated.Add(unitTok);
                continue;
            }

            bool subMatched = false;
            foreach (var kv in GearTokenMap)
            {
                if (kv.Key.Length >= 4 && tok.Contains(kv.Key, StringComparison.OrdinalIgnoreCase))
                {
                    if (!translated.Contains(kv.Value))
                        translated.Add(kv.Value);
                    subMatched = true;
                }
            }

            if (!subMatched && tok.Length > 2)
                translated.Add(Phrases.SanitizeAsciiAndTurkish(tok));

            if (translated.Count >= 4)
                break;
        }

        if (translated.Count == 0)
            return fallbackSlotLabel;

        return string.Join(" ", translated);
    }

    public static string HumanizeSetName(string setPrefabName)
    {
        string cleaned = HumanizeEquipmentName(setPrefabName, global::AdvancedFollowers.Locale.Get("Ruh Zırhı"));
        return cleaned.EndsWith("Seti", StringComparison.OrdinalIgnoreCase) ? cleaned : cleaned + global::AdvancedFollowers.Locale.Get(" Seti");
    }
}

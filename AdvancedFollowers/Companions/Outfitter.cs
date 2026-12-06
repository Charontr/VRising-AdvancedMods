using System;
using System.Collections.Generic;
using System.Text;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using ProjectM;
using ProjectM.Shared;
using Stunlock.Core;
using Unity.Entities;

namespace AdvancedFollowers.Companions;

public static class Outfitter
{
    // SPIRIT_GEAR_AGGREGATION
    public static (HudGearSummaryView Summary, List<HudEquippedItemView> EquippedViews) ComputeSpiritGear(
        EntityManager em,
        World world,
        SpiritRecord spirit)
    {
        var summary = new HudGearSummaryView();
        var views = new List<HudEquippedItemView>(spirit.Equipment.Count);
        var setCounts = new Dictionary<int, (string Name, GearArchetype Arch, float TierSum, int Count)>();
        float potencySum = 0f;

        for (int i = 0; i < spirit.Equipment.Count; i++)
        {
            var rec = spirit.Equipment[i];
            if (!Catalog.TryInspectItem(em, world, new PrefabGUID(rec.PrefabGuid), out var prof))
                continue;

            int durPct = rec.MaxDurability > 0.5f && rec.Durability >= 0f
                ? Math.Clamp((int)MathF.Round((rec.Durability / rec.MaxDurability) * 100f), 0, 100)
                : 100;

            float legAtk = rec.IsLegendary ? 1.2f + rec.StatMods.Count * 0.25f : 0f;
            float legCrit = rec.IsLegendary ? 1.0f + rec.LegendaryTier * 0.35f : 0f;
            float legHaste = rec.IsLegendary ? 1.2f : 0f;

            summary.EquippedCount++;
            summary.TotalGearLevel += prof.GearLevel;
            potencySum += prof.TierFactor + (rec.IsLegendary ? 0.08f : 0f);
            summary.AttackPercent += prof.AttackPercent + legAtk;
            summary.DefensePercent += prof.DefensePercent;
            summary.HealthPercent += prof.HealthPercent;
            summary.CritChancePercent += prof.CritChancePercent + legCrit;
            summary.CritDamagePercent += prof.CritDamagePercent + (rec.IsLegendary ? 2.5f : 0f);
            summary.AttackSpeedPercent += prof.AttackSpeedPercent + legHaste;
            summary.LifeLeechPercent += prof.LifeLeechPercent;
            summary.MoveSpeedPercent += prof.MoveSpeedPercent;
            summary.EffectFlags |= prof.EffectFlag;

            if (prof.SetGuid != 0)
            {
                setCounts.TryGetValue(prof.SetGuid, out var cur);
                setCounts[prof.SetGuid] = (prof.SetName, prof.Archetype, cur.TierSum + prof.TierFactor, cur.Count + 1);
            }

            views.Add(new HudEquippedItemView
            {
                Slot = rec.Slot,
                PrefabGuid = rec.PrefabGuid,
                DisplayName = prof.DisplayName,
                GearLevel = prof.GearLevel,
                DurabilityPercent = durPct,
                IsLegendary = rec.IsLegendary,
                StatSummary = FormatItemStatSummary(prof, rec.IsLegendary, legAtk)
            });
        }

        ApplyArmorSetSynergy(setCounts, summary);

        float avgTier = summary.EquippedCount > 0 ? potencySum / summary.EquippedCount : 0f;
        float coverageScale = summary.EquippedCount > 0 ? Math.Clamp(0.65f + summary.EquippedCount * 0.05f, 0.70f, 1.05f) : 0f;
        summary.EffectPotency = summary.EquippedCount > 0 ? Math.Clamp(avgTier * coverageScale, 0.25f, 1.00f) : 0f;

        summary.TotalGearLevel = MathF.Round(summary.TotalGearLevel, 1);
        summary.AttackPercent = MathF.Round(Arsenal.SoftCap(summary.AttackPercent, 14f, 22f), 1);
        summary.FlatPower = 0f;
        summary.DefensePercent = MathF.Round(Arsenal.SoftCap(summary.DefensePercent, 16f, 25f), 1);
        summary.FlatHealth = 0f;
        summary.HealthPercent = MathF.Round(Arsenal.SoftCap(summary.HealthPercent, 18f, 28f), 1);
        summary.CritChancePercent = MathF.Round(Arsenal.SoftCap(summary.CritChancePercent, 10f, 18f), 1);
        summary.CritDamagePercent = MathF.Round(Arsenal.SoftCap(summary.CritDamagePercent, 18f, 32f), 1);
        summary.AttackSpeedPercent = MathF.Round(Arsenal.SoftCap(summary.AttackSpeedPercent, 12f, 20f), 1);
        summary.LifeLeechPercent = MathF.Round(Arsenal.SoftCap(summary.LifeLeechPercent, 6f, 12f), 1);
        summary.MoveSpeedPercent = MathF.Round(Arsenal.SoftCap(summary.MoveSpeedPercent, 9f, 15f), 1);
        summary.EffectsSummary = Arsenal.BuildEffectsSummary(summary.EffectFlags, summary.EffectPotency);

        return (summary, views);
    }

    private static void ApplyArmorSetSynergy(
        Dictionary<int, (string Name, GearArchetype Arch, float TierSum, int Count)> setCounts,
        HudGearSummaryView summary)
    {
        foreach (var kv in setCounts)
        {
            int cnt = kv.Value.Count;
            if (cnt < 2)
                continue;

            if (cnt > summary.ActiveSetCount)
            {
                summary.ActiveSetCount = cnt;
                summary.ActiveSetName = kv.Value.Name;
            }

            float setTier = Math.Clamp(kv.Value.TierSum / cnt, 0.22f, 1.00f);
            float scale = cnt >= 4 ? 1.85f : 1.0f;

            switch (kv.Value.Arch)
            {
                case GearArchetype.Rogue:
                    summary.CritChancePercent += (0.8f + 1.4f * setTier) * scale;
                    summary.MoveSpeedPercent += (0.8f + 1.2f * setTier) * scale;
                    summary.EffectFlags |= SpiritGearEffects.RogueInstinct;
                    break;
                case GearArchetype.Brute:
                    summary.AttackSpeedPercent += (0.9f + 1.5f * setTier) * scale;
                    summary.LifeLeechPercent += (0.6f + 1.0f * setTier) * scale;
                    summary.EffectFlags |= SpiritGearEffects.BruteSiphon;
                    break;
                case GearArchetype.Scholar:
                    summary.AttackPercent += (0.9f + 1.5f * setTier) * scale;
                    summary.AttackSpeedPercent += (0.8f + 1.3f * setTier) * scale;
                    summary.EffectFlags |= SpiritGearEffects.ScholarFocus;
                    break;
                case GearArchetype.Warrior:
                    summary.AttackPercent += (0.9f + 1.5f * setTier) * scale;
                    summary.DefensePercent += (1.0f + 1.6f * setTier) * scale;
                    summary.EffectFlags |= SpiritGearEffects.BulwarkPlate;
                    break;
                default:
                    summary.DefensePercent += (0.8f + 1.4f * setTier) * scale;
                    summary.HealthPercent += (1.0f + 1.6f * setTier) * scale;
                    break;
            }
        }
    }

    // STAT_TEXT_AND_SPELLMOD_SERIALIZATION
    public static string FormatItemStatSummary(ItemStatProfile p, bool isLegendary = false, float extraAtk = 0f)
    {
        var sb = new StringBuilder(140);
        string effTag = Arsenal.GetShortEffectLabel(p.EffectFlag);
        int potPct = Math.Clamp((int)MathF.Round(p.TierFactor * 100f), 20, 100);
        if (!string.IsNullOrEmpty(effTag))
            AppendPart(sb, string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("Etki: {0} (%{1})"), (object)(effTag), (object)(potPct)));

        float atk = MathF.Round(p.AttackPercent + extraAtk, 1);
        if (atk >= 0.4f) AppendPart(sb, string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("+%{0} Hasar"), (object)(atk.ToString("0.#", Phrases.Turkish))));
        if (p.DefensePercent >= 0.4f) AppendPart(sb, string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("+%{0} Direnç"), (object)(p.DefensePercent.ToString("0.#", Phrases.Turkish))));
        if (p.HealthPercent >= 0.4f) AppendPart(sb, string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("+%{0} Can"), (object)(p.HealthPercent.ToString("0.#", Phrases.Turkish))));
        if (p.CritChancePercent >= 0.4f) AppendPart(sb, string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("+%{0} Kritik"), (object)(p.CritChancePercent.ToString("0.#", Phrases.Turkish))));
        if (p.CritDamagePercent >= 1f) AppendPart(sb, string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("+%{0} Kr.Hasar"), (object)(p.CritDamagePercent.ToString("0.#", Phrases.Turkish))));
        if (p.AttackSpeedPercent >= 0.4f) AppendPart(sb, string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("+%{0} Hız"), (object)(p.AttackSpeedPercent.ToString("0.#", Phrases.Turkish))));
        if (p.LifeLeechPercent >= 0.4f) AppendPart(sb, string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("+%{0} C.Çalma"), (object)(p.LifeLeechPercent.ToString("0.#", Phrases.Turkish))));
        if (p.MoveSpeedPercent >= 0.4f) AppendPart(sb, string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("+%{0} Hareket"), (object)(p.MoveSpeedPercent.ToString("0.#", Phrases.Turkish))));
        if (isLegendary) AppendPart(sb, Phrases.InvLegendaryTag);
        return sb.ToString();
    }

    private static void AppendPart(StringBuilder sb, string text)
    {
        if (sb.Length > 0)
            sb.Append("  ·  ");
        sb.Append(text);
    }

    public static void CopySpellModSetToList(in SpellModSet set, List<SpellModEntryRecord> dst)
    {
        dst.Clear();
        int count = Math.Clamp((int)set.Count, 0, 8);
        SpellMod[] arr = { set.Mod0, set.Mod1, set.Mod2, set.Mod3, set.Mod4, set.Mod5, set.Mod6, set.Mod7 };
        for (int i = 0; i < count; i++)
        {
            if (arr[i].Id._Value != 0)
                dst.Add(new SpellModEntryRecord { Id = arr[i].Id._Value, Power = arr[i].Power });
        }
    }

    public static void WriteListToSpellModSet(List<SpellModEntryRecord> src, ref SpellModSet dst)
    {
        int n = Math.Min(8, src.Count);
        dst.Count = (byte)n;
        for (int i = 0; i < 8; i++)
        {
            var mod = i < n ? new SpellMod { Id = new PrefabGUID(src[i].Id), Power = src[i].Power } : default;
            switch (i)
            {
                case 0: dst.Mod0 = mod; break;
                case 1: dst.Mod1 = mod; break;
                case 2: dst.Mod2 = mod; break;
                case 3: dst.Mod3 = mod; break;
                case 4: dst.Mod4 = mod; break;
                case 5: dst.Mod5 = mod; break;
                case 6: dst.Mod6 = mod; break;
                case 7: dst.Mod7 = mod; break;
            }
        }
    }
}

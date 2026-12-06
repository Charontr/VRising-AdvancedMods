using System;
using System.Text;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using UnityEngine;

namespace AdvancedFollowers.Reliquary;

public sealed partial class Hotbar
{
    private int _hoveredTooltipSlot = -1;
    private long _hoveredTooltipSeq = -1;

    // DOCK_ORIENTATION_AND_LAYOUT
    public void ApplyLayoutMode(bool preserveStoredAnchor)
    {
        bool vert = Keybinds.Config.VerticalLayout;
        bool hints = Keybinds.Config.ShowKeyHints;
        int mask = (vert ? 1 : 0) | (hints ? 2 : 0);

        if (!preserveStoredAnchor)
        {
            Keybinds.Config.BarAnchorX = vert ? 14f : 0f;
            Keybinds.Config.BarAnchorY = vert ? 8f : 104f;
            Keybinds.SaveConfig();
        }

        float span = 5f * MedallionSize + 4f * MedallionGap + 2f * DockPad;
        float barThickness = MedallionSize + 2f * DockPad;

        if (vert)
        {
            float totalH = hints ? span + 44f : span;
            _barRoot.anchorMin = _barRoot.anchorMax = _barRoot.pivot = new Vector2(0f, 0.5f);
            _barRoot.sizeDelta = new Vector2(barThickness, totalH);

            Artistry.ApplySprite(_dockSurface, Artistry.FrameSprite);
            _dockSurface.rectTransform.sizeDelta = new Vector2(barThickness, span);
            _dockShadow.rectTransform.sizeDelta = new Vector2(barThickness + 16f, span + 16f);

            for (int i = 0; i < 5; i++)
                _slots[i].RootRect.anchoredPosition = new Vector2(DockPad, -(DockPad + i * (MedallionSize + MedallionGap)));

            _chipsRoot.SetActive(hints);
            if (hints)
            {
                _chipsRect.anchorMin = _chipsRect.anchorMax = _chipsRect.pivot = new Vector2(0.5f, 1f);
                _chipsRect.anchoredPosition = new Vector2(0f, -(span + 4f));
                _chipsRect.sizeDelta = new Vector2(92f, 38f);
                for (int c = 0; c < 4; c++)
                {
                    _actionChips[c].Rect.anchorMin = _actionChips[c].Rect.anchorMax = _actionChips[c].Rect.pivot = new Vector2(0f, 1f);
                    _actionChips[c].Rect.anchoredPosition = new Vector2((c % 2) * 47f, -(c / 2) * 19f);
                    _actionChips[c].Rect.sizeDelta = new Vector2(44f, 17f);
                }
            }
        }
        else
        {
            float totalH = hints ? barThickness + 23f : barThickness;
            _barRoot.anchorMin = _barRoot.anchorMax = _barRoot.pivot = new Vector2(0.5f, 0f);
            _barRoot.sizeDelta = new Vector2(span, totalH);

            Artistry.ApplySprite(_dockSurface, Artistry.PillSprite);
            _dockSurface.rectTransform.sizeDelta = new Vector2(span, barThickness);
            _dockShadow.rectTransform.sizeDelta = new Vector2(span + 18f, barThickness + 16f);

            for (int i = 0; i < 5; i++)
                _slots[i].RootRect.anchoredPosition = new Vector2(DockPad + i * (MedallionSize + MedallionGap), -DockPad);

            _chipsRoot.SetActive(hints);
            if (hints)
            {
                _chipsRect.anchorMin = _chipsRect.anchorMax = _chipsRect.pivot = new Vector2(0.5f, 0f);
                _chipsRect.anchoredPosition = Vector2.zero;
                _chipsRect.sizeDelta = new Vector2(span, 19f);
                const float chipW = 72f, chipGap = 5f;
                float startX = (span - (4f * chipW + 3f * chipGap)) * 0.5f;
                for (int c = 0; c < 4; c++)
                {
                    _actionChips[c].Rect.anchorMin = _actionChips[c].Rect.anchorMax = _actionChips[c].Rect.pivot = new Vector2(0f, 0.5f);
                    _actionChips[c].Rect.anchoredPosition = new Vector2(startX + c * (chipW + chipGap), 0f);
                    _actionChips[c].Rect.sizeDelta = new Vector2(chipW, 18f);
                }
            }
        }

        Vector2 clamped = ClampAnchorToReferenceScreen(new Vector2(Keybinds.Config.BarAnchorX, Keybinds.Config.BarAnchorY), vert, hints);
        Keybinds.Config.BarAnchorX = clamped.x;
        Keybinds.Config.BarAnchorY = clamped.y;
        _barRoot.anchoredPosition = clamped;
        _appliedLayoutMask = mask;
        _appliedConfigSignature = -1;
    }

    private static Vector2 ClampAnchorToReferenceScreen(Vector2 raw, bool vert, bool hints)
    {
        float span = 5f * MedallionSize + 4f * MedallionGap + 2f * DockPad;
        float barThickness = MedallionSize + 2f * DockPad;
        if (vert)
        {
            float halfH = (hints ? span + 44f : span) * 0.5f;
            float x = Mathf.Clamp(Mathf.Round(raw.x), 4f, 1920f - barThickness - 6f);
            float y = Mathf.Clamp(Mathf.Round(raw.y), -534f + halfH, 534f - halfH);
            return new Vector2(x, y);
        }

        float h = hints ? barThickness + 23f : barThickness;
        float halfW = span * 0.5f;
        float hx = Mathf.Clamp(Mathf.Round(raw.x), -960f + halfW + 4f, 960f - halfW - 4f);
        float hy = Mathf.Clamp(Mathf.Round(raw.y), 4f, 1074f - h);
        return new Vector2(hx, hy);
    }

    private void RefreshHoverTooltip(HudSnapshotDocument snap, int hoveredSlot, long nowMs)
    {
        if (hoveredSlot < 0 || hoveredSlot >= snap.Spirits.Count)
        {
            if (_tooltipRoot.activeSelf) _tooltipRoot.SetActive(false);
            _hoveredTooltipSlot = -1;
            return;
        }

        if (!_tooltipRoot.activeSelf) _tooltipRoot.SetActive(true);

        if (Keybinds.Config.VerticalLayout)
        {
            bool openRight = _barRoot.position.x < Screen.width * 0.65f;
            float tipX = openRight ? (MedallionSize + 2f * DockPad + 10f) : -322f;
            bool nearBottom = _slots[hoveredSlot].RootRect.position.y < Screen.height * 0.25f;
            _tooltipRect.anchorMin = _tooltipRect.anchorMax = new Vector2(0f, 1f);
            _tooltipRect.pivot = new Vector2(0f, nearBottom ? 0f : 1f);
            _tooltipRect.anchoredPosition = new Vector2(tipX, -(DockPad + hoveredSlot * (MedallionSize + MedallionGap)));
        }
        else
        {
            bool openAbove = _barRoot.position.y < Screen.height * 0.65f;
            _tooltipRect.anchorMin = _tooltipRect.anchorMax = new Vector2(0.5f, openAbove ? 1f : 0f);
            _tooltipRect.pivot = new Vector2(0.5f, openAbove ? 0f : 1f);
            _tooltipRect.anchoredPosition = new Vector2(0f, openAbove ? 8f : -8f);
        }

        if (_hoveredTooltipSlot == hoveredSlot && _hoveredTooltipSeq == snap.Sequence)
            return;

        _hoveredTooltipSlot = hoveredSlot;
        _hoveredTooltipSeq = snap.Sequence;

        var sp = snap.Spirits[hoveredSlot];
        Color archTint = Artistry.GetArchetypeTint(sp.Archetype, sp.IsVBlood);
        _tooltipAccentBar.color = sp.IsActive ? Artistry.GlowActive : archTint;

        string stars = FormatPrestigeRoman(sp.PrestigeStars);
        string shinyPrefix = sp.IsShiny ? global::AdvancedFollowers.Locale.Get("[Kadim] ") : string.Empty;
        Artistry.SetShadowedLabel(_tooltipTitle, string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("#{0} {1}{2}{3}  (Sv.{4})"), (object)(sp.SlotNumber), (object)(shinyPrefix), (object)(sp.DisplayName), (object)(stars), (object)(sp.Level)), 11.8f, sp.IsShiny ? Artistry.GlowShiny : Artistry.TextRoyalGold);

        var sb = new StringBuilder(220);
        sb.Append(sp.ArchetypeName);
        if (sp.IsActive && sp.MaxHp > 0.5f)
            sb.Append(string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("  ·  Can: {0:0}/{1:0}  ·  [{2}]"), (object)(sp.CurrentHp), (object)(sp.MaxHp), (object)(SpiritRecord.GetStanceLabel(snap.Stance))));
        else if (sp.ReviveAvailableUnixMs > nowMs)
            sb.Append(string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("  ·  Dinlenmede: {0:0} sn"), (object)(Math.Ceiling((sp.ReviveAvailableUnixMs - nowMs) / 1000.0))));
        else if (sp.Duty == SpiritDutyKind.CastleWork)
            sb.Append(string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("  ·  Kale Görevi (+%{0:0.#} Hız)"), (object)(sp.CastleSpeedBonusPct)));
        else if (sp.Duty != SpiritDutyKind.None)
            sb.Append(string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("  ·  {0} (%{1})"), (object)(sp.DutyLabel), (object)(sp.DutyProgressPct)));

        int maxLv = Math.Max(1, snap.MaxSpiritLevel);
        sb.Append('\n').Append(sp.Level >= maxLv ? string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("XP: AZAMİ (Sv.{0})"), (object)(maxLv)) : $"XP: {sp.CurrentXp:0} / {sp.RequiredXp:0}");
        if (sp.Gear.EquippedCount > 0)
            sb.Append(string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("  ·  Kademe {0:0.#} ({1}/8)"), (object)(sp.Gear.TotalGearLevel), (object)(sp.Gear.EquippedCount)));

        for (int b = 0; b < sp.Blessings.Count; b++)
            sb.Append('\n').Append("· ").Append(sp.Blessings[b].Title).Append(": ").Append(sp.Blessings[b].Summary);

        Artistry.SetShadowedLabel(_tooltipBody, sb.ToString(), 9.8f, Artistry.TextBright);
    }

    private static string FormatPrestigeRoman(int stars) => stars switch
    {
        1 => " [I]", 2 => " [II]", 3 => " [III]", 4 => " [IV]", >= 5 => " [V]", _ => string.Empty
    };

    public void ResetPosition() => ApplyLayoutMode(false);
}

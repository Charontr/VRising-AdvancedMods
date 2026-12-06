using System;
using AdvancedFollowers.Companions;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using Unity.Entities;
using UnityEngine;

namespace AdvancedFollowers.Reliquary;

public sealed partial class Hotbar
{
    private long _appliedSnapshotSeq = -1;
    private long _appliedSecondBucket = -1;
    private int _appliedConfigSignature = -1;
    private bool _needsPortraitRetry;

    // INTERACTION_AND_ZERO_ALLOC_REFRESH
    private void OnSlotSquareClicked(int index)
    {
        var w = _clientWorld;
        if (w == null)
            return;

        float now = Time.realtimeSinceStartup;
        bool isDoubleClick = _lastClickedSlot == index && now - _lastClickRealtime <= 0.45f;

        var snap = Vault.ClientSnapshot;
        if (index >= snap.Spirits.Count)
        {
            if (isDoubleClick)
            {
                _lastClickedSlot = -1;
                OnOpenPanelRequested?.Invoke();
                return;
            }

            _lastClickedSlot = index;
            _lastClickRealtime = now;
            return;
        }

        if (isDoubleClick)
        {
            _lastClickedSlot = -1;
            Keybinds.SendServerAction(w, $"summon {index + 1}");
            return;
        }

        _lastClickedSlot = index;
        _lastClickRealtime = now;
        Keybinds.SendServerAction(w, $"select {index + 1}");
    }

    public void Refresh(bool visible, World? clientWorld)
    {
        _clientWorld = clientWorld;
        if (_barRoot.gameObject.activeSelf != visible)
            _barRoot.gameObject.SetActive(visible);

        if (!visible)
            return;

        int mask = (Keybinds.Config.VerticalLayout ? 1 : 0) | (Keybinds.Config.ShowKeyHints ? 2 : 0);
        if (mask != _appliedLayoutMask)
            ApplyLayoutMode(true);

        float scale = Mathf.Clamp(Keybinds.Config.BarScale, 0.65f, 1.30f);
        _barRoot.localScale = new Vector3(scale, scale, 1f);

        var snap = Vault.ClientSnapshot;
        long nowUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        long secBucket = nowUnixMs / 1000L;
        int cfgSig = HashCode.Combine(
            Mathf.RoundToInt(Keybinds.Config.Opacity * 1000f),
            Mathf.RoundToInt(Host.FontScale * 100f),
            Keybinds.Config.SummonKey,
            Keybinds.Config.StanceKey,
            Keybinds.Config.FocusKey,
            Keybinds.Config.PanelKey,
            mask);

        bool hasActiveCooldown = false;
        for (int i = 0; i < snap.Spirits.Count && i < 5; i++)
        {
            if (snap.Spirits[i].ReviveAvailableUnixMs > nowUnixMs) { hasActiveCooldown = true; break; }
        }

        if (snap.Sequence != _appliedSnapshotSeq ||
            cfgSig != _appliedConfigSignature ||
            (hasActiveCooldown && secBucket != _appliedSecondBucket) ||
            (_needsPortraitRetry && clientWorld != null))
        {
            _appliedSnapshotSeq = snap.Sequence;
            _appliedSecondBucket = secBucket;
            _appliedConfigSignature = cfgSig;
            RebuildSlotsAndChips(snap, nowUnixMs, clientWorld);
        }

        float dt = Mathf.Clamp(Time.unscaledDeltaTime, 0.001f, 0.08f);
        float lerpT = Mathf.Clamp(dt * 10f, 0.02f, 1f);
        float breath = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 3.4f);
        int hoveredSlot = -1;

        for (int i = 0; i < 5; i++)
        {
            var w = _slots[i];
            if (Mathf.Abs(w.AnimatedHpFill - w.TargetHpFill) > 0.001f)
            {
                w.AnimatedHpFill = Mathf.Lerp(w.AnimatedHpFill, w.TargetHpFill, lerpT);
                w.HpRingFill.fillAmount = w.AnimatedHpFill;
            }

            if (Mathf.Abs(w.AnimatedXpFill - w.TargetXpFill) > 0.001f)
            {
                w.AnimatedXpFill = Mathf.Lerp(w.AnimatedXpFill, w.TargetXpFill, lerpT);
                w.XpRingFill.fillAmount = w.AnimatedXpFill;
            }

            if (w.AuraGlow.gameObject.activeSelf)
            {
                Color baseHalo = w.IsSummonedActive ? Artistry.GlowActive : Artistry.GlowShiny;
                float haloAlpha = w.IsSummonedActive ? Mathf.Lerp(0.18f, 0.38f, breath) : 0.18f;
                w.AuraGlow.color = new Color(baseHalo.r, baseHalo.g, baseHalo.b, haloAlpha);
            }

            if (!Overseer.IsModalOpen && hoveredSlot < 0 && RectTransformUtility.RectangleContainsScreenPoint(w.RootRect, Keybinds.MousePositionGui, null))
                hoveredSlot = i;
        }

        RefreshHoverTooltip(snap, hoveredSlot, nowUnixMs);
    }

    private void RebuildSlotsAndChips(HudSnapshotDocument snap, long nowUnixMs, World? clientWorld)
    {
        float bgAlpha = Mathf.Clamp(Keybinds.Config.Opacity, 0.05f, 0.90f);
        float dockAlpha = Mathf.Clamp(bgAlpha * 0.72f, 0.04f, 0.72f);

        _dockSurface.color = new Color(0.026f, 0.030f, 0.046f, dockAlpha);
        _dockShadow.color = new Color(0f, 0f, 0f, Mathf.Clamp(dockAlpha * 0.65f, 0.03f, 0.34f));
        _dockTopSheen.color = new Color(1f, 1f, 1f, Mathf.Clamp(dockAlpha * 0.28f, 0.03f, 0.16f));

        bool hasActive = snap.ActiveSlotIndex >= 0 && snap.ActiveSlotIndex < snap.Spirits.Count;
        if (Keybinds.Config.ShowKeyHints)
        {
            bool vert = Keybinds.Config.VerticalLayout;
            string stanceShort = SpiritRecord.GetStanceShort(snap.Stance);
            string[] chipTexts =
            {
                vert ? $"[{Keybinds.Config.SummonKey}]" : $"[{Keybinds.Config.SummonKey}] {(hasActive ? global::AdvancedFollowers.Locale.Get("Gön") : global::AdvancedFollowers.Locale.Get("Çağır"))}",
                vert ? $"[{Keybinds.Config.StanceKey}]{stanceShort}" : $"[{Keybinds.Config.StanceKey}] {stanceShort}",
                vert ? $"[{Keybinds.Config.FocusKey}]" : $"[{Keybinds.Config.FocusKey}] {Phrases.BtnFocus}",
                vert ? $"[{Keybinds.Config.PanelKey}]" : $"[{Keybinds.Config.PanelKey}] {Phrases.BtnPanel}"
            };
            Color stanceTint = snap.Stance switch
            {
                CombatStance.Aggressive => Artistry.GlowActive,
                CombatStance.Defensive => Artistry.TextSoulCyan,
                _ => Artistry.TextSoft
            };
            Color[] chipColors = { hasActive ? Artistry.TextRoyalGold : Artistry.TextBright, stanceTint, Artistry.TextBright, Artistry.TextSoft };
            float chipBgAlpha = Mathf.Clamp(bgAlpha + 0.14f, 0.22f, 0.84f);
            for (int c = 0; c < 4; c++)
            {
                _actionChips[c].RestColor = new Color(0.030f, 0.035f, 0.052f, chipBgAlpha);
                _actionChips[c].HoverColor = new Color(0.145f, 0.090f, 0.140f, Mathf.Clamp(chipBgAlpha + 0.20f, 0.40f, 0.94f));
                _actionChips[c].Bg.color = _actionChips[c].RestColor;
                Artistry.SetShadowedLabel(_actionChips[c].Label, chipTexts[c], vert ? 8.5f : 9.1f, chipColors[c]);
            }
        }

        _needsPortraitRetry = false;
        for (int i = 0; i < 5; i++)
            PopulateSingleMedallion(_slots[i], i, snap, nowUnixMs, bgAlpha, clientWorld);
    }

    private void PopulateSingleMedallion(MedallionSlotWidget w, int i, HudSnapshotDocument snap, long nowUnixMs, float bgAlpha, World? clientWorld)
    {
        if (i >= snap.Spirits.Count)
        {
            float ghostAlpha = Mathf.Clamp(bgAlpha * 0.45f, 0.06f, 0.36f);
            w.IsSummonedActive = false; w.IsShinySpirit = false;
            w.TargetHpFill = w.AnimatedHpFill = 1f; w.TargetXpFill = w.AnimatedXpFill = 0f;
            w.RestSurfaceColor = new Color(0.022f, 0.026f, 0.040f, ghostAlpha);
            w.HoverSurfaceColor = new Color(0.085f, 0.062f, 0.105f, Mathf.Clamp(ghostAlpha + 0.18f, 0.20f, 0.58f));
            w.OrbSurface.color = w.RestSurfaceColor;
            w.AuraGlow.gameObject.SetActive(false);

            w.HpRingTrack.color = new Color(1f, 1f, 1f, 0.04f);
            w.HpRingFill.color = new Color(0.55f, 0.58f, 0.72f, Mathf.Clamp(ghostAlpha * 0.55f, 0.06f, 0.22f));
            w.HpRingFill.fillAmount = 1f;
            w.XpRingTrack.color = Color.clear; w.XpRingFill.fillAmount = 0f;

            w.PortraitImg.gameObject.SetActive(false);
            w.EmblemFill.gameObject.SetActive(true);
            w.EmblemFill.color = new Color(0.030f, 0.034f, 0.050f, ghostAlpha * 0.65f);
            Artistry.SetShadowedLabel(w.InitialsText, "·", 12f, new Color(0.60f, 0.64f, 0.76f, 0.28f));

            w.SlotPipBg.color = new Color(0.018f, 0.022f, 0.036f, Mathf.Clamp(ghostAlpha + 0.14f, 0.16f, 0.52f));
            Artistry.SetShadowedLabel(w.SlotNumLabel, (i + 1).ToString(), 8.4f, new Color(0.68f, 0.72f, 0.82f, 0.45f));
            w.StatusPillObj.SetActive(false); w.LevelPillObj.SetActive(false); w.CooldownOverlay.SetActive(false);
            return;
        }

        var sp = snap.Spirits[i];
        bool isSelected = i == snap.SelectedSlotIndex;
        int cdSec = sp.ReviveAvailableUnixMs > nowUnixMs ? (int)Math.Ceiling((sp.ReviveAvailableUnixMs - nowUnixMs) / 1000.0) : 0;
        float slotAlpha = Mathf.Clamp(bgAlpha + 0.24f, 0.30f, 0.92f);

        w.IsSummonedActive = sp.IsActive;
        w.IsShinySpirit = sp.IsShiny;
        w.RestSurfaceColor = sp.IsActive
            ? new Color(0.095f, 0.032f, 0.052f, Mathf.Clamp(slotAlpha + 0.10f, 0.42f, 0.95f))
            : isSelected ? new Color(0.072f, 0.064f, 0.092f, slotAlpha) : new Color(0.024f, 0.028f, 0.044f, slotAlpha);
        w.HoverSurfaceColor = new Color(0.160f, 0.092f, 0.148f, Mathf.Clamp(slotAlpha + 0.18f, 0.52f, 0.97f));
        w.OrbSurface.color = w.RestSurfaceColor;
        w.AuraGlow.gameObject.SetActive(sp.IsActive || sp.IsShiny);

        int maxLv = Math.Max(1, snap.MaxSpiritLevel);
        Color archTint = Artistry.GetArchetypeTint(sp.Archetype, sp.IsVBlood);
        w.TargetHpFill = cdSec > 0 ? 0f : (sp.IsActive && sp.MaxHp > 0.5f ? Mathf.Clamp01(sp.CurrentHp / sp.MaxHp) : 1f);
        w.TargetXpFill = sp.Level >= maxLv ? 1f : (sp.RequiredXp > 0.5 ? Mathf.Clamp01((float)(sp.CurrentXp / sp.RequiredXp)) : 0f);

        w.HpRingTrack.color = isSelected ? new Color(Artistry.BorderSelected.r, Artistry.BorderSelected.g, Artistry.BorderSelected.b, 0.28f) : new Color(1f, 1f, 1f, 0.10f);
        w.HpRingFill.color = sp.IsActive ? (sp.IsPhasedBat ? new Color(0.68f, 0.50f, 0.96f, 0.95f) : Artistry.BarHpFill) : isSelected ? Artistry.BorderSelected : new Color(archTint.r, archTint.g, archTint.b, 0.52f);
        w.HpRingFill.fillAmount = w.AnimatedHpFill;
        w.XpRingTrack.color = new Color(1f, 1f, 1f, 0.06f);
        w.XpRingFill.color = Artistry.BarXpFill;
        w.XpRingFill.fillAmount = w.AnimatedXpFill;

        var realPortrait = Artistry.ResolvePortraitSprite(clientWorld, sp.PrefabGuid);
        if (Artistry.IsUnityAlive(realPortrait))
        {
            w.PortraitImg.sprite = realPortrait;
            w.PortraitImg.color = cdSec > 0 ? new Color(0.55f, 0.42f, 0.45f, 0.80f) : Color.white;
            w.PortraitImg.gameObject.SetActive(true);
            w.EmblemFill.gameObject.SetActive(false);
        }
        else
        {
            if (clientWorld == null) _needsPortraitRetry = true;
            w.PortraitImg.gameObject.SetActive(false);
            w.EmblemFill.gameObject.SetActive(true);
            w.EmblemFill.color = new Color(archTint.r * 0.34f, archTint.g * 0.28f, archTint.b * 0.36f, 0.92f);
            Artistry.SetShadowedLabel(w.InitialsText, Nomenclature.BuildInitials(sp.DisplayName), 11.2f, Artistry.TextBright);
        }

        w.SlotPipBg.color = isSelected ? new Color(0.24f, 0.19f, 0.08f, 0.92f) : new Color(0.016f, 0.020f, 0.034f, 0.88f);
        Artistry.SetShadowedLabel(w.SlotNumLabel, sp.SlotNumber.ToString(), 8.5f, isSelected ? Artistry.TextRoyalGold : Artistry.TextSoft);

        if (sp.IsActive)
        {
            w.StatusPillObj.SetActive(true);
            Color stCol = snap.Stance switch { CombatStance.Aggressive => Artistry.GlowActive, CombatStance.Defensive => Artistry.TextSoulCyan, _ => Artistry.TextSoft };
            w.StatusPillBg.color = new Color(0.016f, 0.020f, 0.034f, 0.92f);
            Artistry.SetShadowedLabel(w.StatusLabel, SpiritRecord.GetStanceShort(snap.Stance), 7.6f, stCol);
        }
        else if (sp.IsShiny || sp.IsVBlood)
        {
            w.StatusPillObj.SetActive(true);
            w.StatusPillBg.color = new Color(0.016f, 0.020f, 0.034f, 0.90f);
            Artistry.SetShadowedLabel(w.StatusLabel, sp.IsShiny ? "KAD" : Phrases.BadgeVBlood, 7.6f, sp.IsShiny ? Artistry.GlowShiny : Artistry.TextDanger);
        }
        else w.StatusPillObj.SetActive(false);

        w.LevelPillObj.SetActive(true);
        w.LevelPillBg.color = new Color(0.014f, 0.018f, 0.030f, 0.92f);
        if (!sp.IsActive && sp.Duty == SpiritDutyKind.CastleWork)
            Artistry.SetShadowedLabel(w.LevelLabel, "KALE", 7.8f, Artistry.TextRoyalGold);
        else if (!sp.IsActive && sp.Duty != SpiritDutyKind.None)
            Artistry.SetShadowedLabel(w.LevelLabel, sp.DutyShortTag, 7.8f, Artistry.TextSoulCyan);
        else
            Artistry.SetShadowedLabel(w.LevelLabel, string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("Sv.{0}"), (object)(sp.Level)), 8.2f, sp.IsActive ? Artistry.TextBright : Artistry.TextRoyalGold);

        w.CooldownOverlay.SetActive(cdSec > 0);
        if (cdSec > 0)
            Artistry.SetShadowedLabel(w.CooldownLabel, cdSec >= 60 ? $"{cdSec / 60}:{cdSec % 60:00}" : $"{cdSec}s", 9.8f, Artistry.TextDanger);
    }
}

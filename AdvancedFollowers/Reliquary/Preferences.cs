using System;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedFollowers.Reliquary;

public sealed partial class Grimoire
{
    static Grimoire() { }

    private static readonly int[] LevelPresetValues = { 1, 25, 35, 50, 70, 80 };
    private static readonly string[] LevelPresetLabels = { global::AdvancedFollowers.Locale.Get("Tümü"), "25+", "35+", "50+", "70+", "80+" };

    // CAPTURE_FILTER_WIDGETS
    private Image _capAutoBtnBg = null!;
    private TextMeshProUGUI _capAutoBtnTxt = null!;
    private readonly Image[] _capTargetBtnBgs = new Image[3];
    private TextMeshProUGUI _capMinLevelValTxt = null!;
    private readonly Image[] _capPresetBtnBgs = new Image[6];
    private Image _capVbBypassBtnBg = null!;
    private TextMeshProUGUI _capVbBypassBtnTxt = null!;
    private Image _capShinyBtnBg = null!;
    private TextMeshProUGUI _capShinyBtnTxt = null!;
    private Image _capNoDupBtnBg = null!;
    private TextMeshProUGUI _capNoDupBtnTxt = null!;
    private TextMeshProUGUI _capSummaryTxt = null!;

    // TWO_COLUMN_SETTINGS_AND_CAPTURE_DECK
    private void BuildSettingsView(
        Transform parent,
        out TextMeshProUGUI scaleTxt,
        out TextMeshProUGUI opacityTxt,
        out TextMeshProUGUI orientationTxt,
        out TextMeshProUGUI showHintsTxt,
        out TextMeshProUGUI keySummonTxt,
        out TextMeshProUGUI keyStanceTxt,
        out TextMeshProUGUI keyFocusTxt,
        out TextMeshProUGUI keyPanelTxt)
    {
        var leftCard = Artistry.CreatePanel("InterfaceSettingsSlate", parent, Artistry.InnerSprite, Artistry.SurfaceAltar,
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(460f, 0f));
        Artistry.CreatePanel("LeftTopRule", leftCard.transform, Artistry.PillSprite, Artistry.CrimsonTrim,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -1f), new Vector2(-20f, 2f));

        var leftHdr = Artistry.CreateLabel("LeftHdr", leftCard.transform, Phrases.SetHdrInterface, 11.4f, Artistry.TextRoyalGold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetTopLeftRect(leftHdr.rectTransform, 18f, -10f, 420f, 22f);

        BuildSliderControl(leftCard.transform, Phrases.SetScale, -46f, 0.65f, 1.25f, () => Keybinds.Config.BarScale, v => Keybinds.Config.BarScale = v, out scaleTxt);
        BuildSliderControl(leftCard.transform, Phrases.SetOpacity, -90f, 0.05f, 0.90f, () => Keybinds.Config.Opacity, v => Keybinds.Config.Opacity = v, out opacityTxt);

        orientationTxt = BuildSettingToggleRow(leftCard.transform, Phrases.SetOrientation, -136f, () =>
        {
            Keybinds.Config.VerticalLayout = !Keybinds.Config.VerticalLayout;
            _hotbarRef.ApplyLayoutMode(false);
        });

        showHintsTxt = BuildSettingToggleRow(leftCard.transform, Phrases.SetShowKeyHints, -176f, () =>
        {
            Keybinds.Config.ShowKeyHints = !Keybinds.Config.ShowKeyHints;
            Keybinds.SaveConfig();
            _hotbarRef.ApplyLayoutMode(true);
        });

        keySummonTxt = BuildKeybindRow(leftCard.transform, Phrases.SetKeySummon, -222f, 1);
        keyStanceTxt = BuildKeybindRow(leftCard.transform, Phrases.SetKeyStance, -262f, 2);
        keyFocusTxt = BuildKeybindRow(leftCard.transform, Phrases.SetKeyFocus, -302f, 3);
        keyPanelTxt = BuildKeybindRow(leftCard.transform, Phrases.SetKeyPanel, -342f, 4);

        var hintCard = Artistry.CreatePanel("SlotHintCard", leftCard.transform, Artistry.InnerSprite, Artistry.SurfaceSlot,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -386f), new Vector2(-36f, 56f));
        var hint = Artistry.CreateLabel("SlotHint", hintCard.transform, Phrases.SetSlotKeysHint, 10.0f, Artistry.TextSoft, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
        hint.rectTransform.offsetMin = new Vector2(10f, 6f);
        hint.rectTransform.offsetMax = new Vector2(-10f, -6f);

        var resetBg = Artistry.CreatePanel("ResetBarPos", leftCard.transform, Artistry.PillSprite, Artistry.CrimsonButton,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -456f), new Vector2(216f, 32f));
        resetBg.raycastTarget = true;
        Artistry.CreateLabel("Txt", resetBg.transform, Phrases.SetResetPos, 10.4f, Artistry.TextBright, TextAlignmentOptions.Center, FontStyles.Bold);
        Keybinds.RegisterButton(resetBg.rectTransform, resetBg, () => _isOpen && _activeTab == 2, () => Artistry.CrimsonButton, () => Artistry.SurfaceHover, _hotbarRef.ResetPosition);

        BuildLanguageSelector(leftCard.transform);
        BuildCaptureFilterCard(parent);
    }

    private void BuildCaptureFilterCard(Transform parent)
    {
        var rightCard = Artistry.CreatePanel("CaptureFilterSlate", parent, Artistry.InnerSprite, Artistry.SurfaceAltar,
            new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(460f, 0f));
        Artistry.CreatePanel("RightTopRule", rightCard.transform, Artistry.PillSprite, Artistry.CrimsonTrim,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -1f), new Vector2(-20f, 2f));

        var rightHdr = Artistry.CreateLabel("RightHdr", rightCard.transform, Phrases.SetHdrCapture, 11.4f, Artistry.TextRoyalGold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetTopLeftRect(rightHdr.rectTransform, 18f, -10f, 420f, 22f);

        (_capAutoBtnBg, _capAutoBtnTxt) = BuildFilterToggleRow(rightCard.transform, Phrases.CapAutoLabel, -44f, () => SendCapCmd("toggle"));

        var targetLbl = Artistry.CreateLabel("TargetLbl", rightCard.transform, Phrases.CapTargetLabel, 10.6f, Artistry.TextSoft, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetTopLeftRect(targetLbl.rectTransform, 18f, -82f, 420f, 18f);

        string[] targetNames = { global::AdvancedFollowers.Locale.Get("Tümü"), global::AdvancedFollowers.Locale.Get("Sadece V-Kanı"), global::AdvancedFollowers.Locale.Get("Sadece Normal") };
        for (int t = 0; t < 3; t++)
        {
            int modeVal = t;
            var btn = Artistry.CreatePanel($"CapTarget_{t}", rightCard.transform, Artistry.PillSprite, Artistry.SlateButton,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f + t * 143f, -104f), new Vector2(138f, 28f));
            btn.raycastTarget = true;
            _capTargetBtnBgs[t] = btn;
            Artistry.CreateLabel("Txt", btn.transform, targetNames[t], 10.2f, Artistry.TextBright, TextAlignmentOptions.Center, FontStyles.Bold);
            Keybinds.RegisterButton(btn.rectTransform, btn, () => _isOpen && _activeTab == 2, () => btn.color, () => Artistry.SurfaceHover, () => SendCapCmd($"target {modeVal}"));
        }

        var minLvLbl = Artistry.CreateLabel("MinLvLbl", rightCard.transform, Phrases.CapMinLevelLabel, 10.8f, Artistry.TextBright, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetTopLeftRect(minLvLbl.rectTransform, 18f, -146f, 202f, 26f);

        BuildMinLevelStepperButton(rightCard.transform, "-5", 226f, -146f, 38f, -5);
        BuildMinLevelStepperButton(rightCard.transform, "-1", 268f, -146f, 34f, -1);

        var lvBadge = Artistry.CreatePanel("MinLvBadge", rightCard.transform, Artistry.InnerSprite, Artistry.SurfaceSlot,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(306f, -146f), new Vector2(56f, 26f));
        _capMinLevelValTxt = Artistry.CreateLabel("Val", lvBadge.transform, global::AdvancedFollowers.Locale.Get("Sv.1+"), 10.6f, Artistry.TextRoyalGold, TextAlignmentOptions.Center, FontStyles.Bold);

        BuildMinLevelStepperButton(rightCard.transform, "+1", 366f, -146f, 34f, +1);
        BuildMinLevelStepperButton(rightCard.transform, "+5", 404f, -146f, 38f, +5);

        for (int p = 0; p < LevelPresetValues.Length; p++)
        {
            int presetLv = LevelPresetValues[p];
            var pBtn = Artistry.CreatePanel($"LvPreset_{presetLv}", rightCard.transform, Artistry.PillSprite, Artistry.SlateButton,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f + p * 71.5f, -182f), new Vector2(66.5f, 25f));
            pBtn.raycastTarget = true;
            _capPresetBtnBgs[p] = pBtn;
            Artistry.CreateLabel("Txt", pBtn.transform, LevelPresetLabels[p], 9.8f, Artistry.TextBright, TextAlignmentOptions.Center, FontStyles.Bold);
            Keybinds.RegisterButton(pBtn.rectTransform, pBtn, () => _isOpen && _activeTab == 2, () => pBtn.color, () => Artistry.SurfaceHover, () => SendCapCmd($"minlv {presetLv}"));
        }

        (_capVbBypassBtnBg, _capVbBypassBtnTxt) = BuildFilterToggleRow(rightCard.transform, Phrases.CapVBloodBypassLabel, -222f, () => SendCapCmd("vbbypass"));
        (_capShinyBtnBg, _capShinyBtnTxt) = BuildFilterToggleRow(rightCard.transform, Phrases.CapShinyOnlyLabel, -262f, () => SendCapCmd("shiny"));
        (_capNoDupBtnBg, _capNoDupBtnTxt) = BuildFilterToggleRow(rightCard.transform, Phrases.CapNoDupLabel, -302f, () => SendCapCmd("nodup"));

        var sumBox = Artistry.CreatePanel("CapSummaryCard", rightCard.transform, Artistry.InnerSprite, Artistry.SurfaceSlot,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -346f), new Vector2(-36f, 96f));
        Artistry.CreatePanel("SumAccent", sumBox.transform, Artistry.PillSprite, Artistry.CrimsonTrim,
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(3f, 0f), new Vector2(3f, -14f));
        _capSummaryTxt = Artistry.CreateLabel("SumTxt", sumBox.transform, string.Empty, 10.1f, Artistry.TextBright, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
        _capSummaryTxt.rectTransform.offsetMin = new Vector2(13f, 8f);
        _capSummaryTxt.rectTransform.offsetMax = new Vector2(-10f, -8f);

        var resetCapBg = Artistry.CreatePanel("ResetCapBtn", rightCard.transform, Artistry.PillSprite, Artistry.SlateButton,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -456f), new Vector2(228f, 32f));
        resetCapBg.raycastTarget = true;
        Artistry.CreateLabel("Txt", resetCapBg.transform, Phrases.CapResetBtn, 10.2f, Artistry.TextRoyalGold, TextAlignmentOptions.Center, FontStyles.Bold);
        Keybinds.RegisterButton(resetCapBg.rectTransform, resetCapBg, () => _isOpen && _activeTab == 2, () => Artistry.SlateButton, () => Artistry.SurfaceHover, () => SendCapCmd("reset"));
    }

    private void BuildMinLevelStepperButton(Transform parent, string text, float x, float topY, float width, int delta)
    {
        var btn = Artistry.CreatePanel($"Step_{text}", parent, Artistry.PillSprite, Artistry.SlateButton,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, topY), new Vector2(width, 26f));
        btn.raycastTarget = true;
        Artistry.CreateLabel("Txt", btn.transform, text, 10.0f, Artistry.TextBright, TextAlignmentOptions.Center, FontStyles.Bold);
        Keybinds.RegisterButton(btn.rectTransform, btn, () => _isOpen && _activeTab == 2, () => Artistry.SlateButton, () => Artistry.SurfaceHover, () =>
        {
            var snap = Vault.ClientSnapshot;
            int maxLv = Math.Max(1, snap.MaxSpiritLevel);
            int nextLv = Math.Clamp(snap.CaptureFilter.MinMobLevel + delta, 1, maxLv);
            SendCapCmd($"minlv {nextLv}");
        });
    }

    private (Image Bg, TextMeshProUGUI Txt) BuildFilterToggleRow(Transform parent, string label, float topY, Action onClick)
    {
        var lbl = Artistry.CreateLabel("CapRowLbl", parent, label, 10.8f, Artistry.TextBright, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetTopLeftRect(lbl.rectTransform, 18f, topY, 224f, 28f);

        var btn = Artistry.CreatePanel("CapRowBtn", parent, Artistry.PillSprite, Artistry.SlateButton,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(252f, topY), new Vector2(190f, 28f));
        btn.raycastTarget = true;
        var txt = Artistry.CreateLabel("Txt", btn.transform, string.Empty, 10.0f, Artistry.TextBright, TextAlignmentOptions.Center, FontStyles.Bold);
        Keybinds.RegisterButton(btn.rectTransform, btn, () => _isOpen && _activeTab == 2, () => btn.color, () => Artistry.SurfaceHover, onClick);
        return (btn, txt);
    }

    private TextMeshProUGUI BuildSettingToggleRow(Transform parent, string label, float topY, Action onToggle)
    {
        var lbl = Artistry.CreateLabel("SetToggleLbl", parent, label, 10.8f, Artistry.TextBright, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetTopLeftRect(lbl.rectTransform, 18f, topY, 254f, 28f);

        var btn = Artistry.CreatePanel("SetToggleBtn", parent, Artistry.PillSprite, Artistry.EmeraldButton,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(282f, topY), new Vector2(160f, 28f));
        btn.raycastTarget = true;
        var txt = Artistry.CreateLabel("Txt", btn.transform, string.Empty, 10.2f, Artistry.TextBright, TextAlignmentOptions.Center, FontStyles.Bold);
        Keybinds.RegisterButton(btn.rectTransform, btn, () => _isOpen && _activeTab == 2, () => Artistry.EmeraldButton, () => Artistry.SurfaceHover, onToggle);
        return txt;
    }

    private void BuildSliderControl(Transform parent, string caption, float topY, float min, float max, Func<float> getter, Action<float> setter, out TextMeshProUGUI valLabel)
    {
        var lbl = Artistry.CreateLabel("Cap", parent, caption, 10.8f, Artistry.TextBright, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        SetTopLeftRect(lbl.rectTransform, 18f, topY, 192f, 26f);

        var track = Artistry.CreatePanel("Track", parent, Artistry.PillSprite, Artistry.BarTrack,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(216f, topY - 8f), new Vector2(172f, 9f));
        track.raycastTarget = true;
        var fill = Artistry.CreatePanel("Fill", track.transform, Artistry.PillSprite, Artistry.CrimsonTrim, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);

        valLabel = Artistry.CreateLabel("Val", parent, string.Empty, 10.6f, Artistry.TextRoyalGold, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        SetTopLeftRect(valLabel.rectTransform, 392f, topY, 50f, 26f);

        Keybinds.RegisterSlider(track.rectTransform, fill.rectTransform, () => _isOpen && _activeTab == 2, min, max, getter, setter, Keybinds.SaveConfig);
    }

    private TextMeshProUGUI BuildKeybindRow(Transform parent, string label, float topY, int targetId)
    {
        var lbl = Artistry.CreateLabel("KeyLbl", parent, label, 10.6f, Artistry.TextBright, TextAlignmentOptions.MidlineLeft);
        SetTopLeftRect(lbl.rectTransform, 18f, topY, 254f, 28f);

        var btn = Artistry.CreatePanel("KeyBtn", parent, Artistry.PillSprite, Artistry.SlateButton,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(282f, topY), new Vector2(160f, 28f));
        btn.raycastTarget = true;
        var txt = Artistry.CreateLabel("Txt", btn.transform, string.Empty, 10.2f, Artistry.TextRoyalGold, TextAlignmentOptions.Center, FontStyles.Bold);

        Keybinds.RegisterButton(btn.rectTransform, btn, () => _isOpen && _activeTab == 2, () => Artistry.SlateButton, () => Artistry.SurfaceHover, () =>
        {
            _activeRebindTarget = targetId;
            Keybinds.BeginRebind(chosenKey =>
            {
                switch (targetId)
                {
                    case 1: Keybinds.Config.SummonKey = chosenKey; break;
                    case 2: Keybinds.Config.StanceKey = chosenKey; break;
                    case 3: Keybinds.Config.FocusKey = chosenKey; break;
                    case 4: Keybinds.Config.PanelKey = chosenKey; break;
                }

                _activeRebindTarget = 0;
                Keybinds.SaveConfig();
            });
        });

        return txt;
    }

    private void SendCapCmd(string subArgs)
    {
        if (_clientWorld != null)
            Keybinds.SendServerAction(_clientWorld, $"cap {subArgs}");
    }

    private void RefreshPreferencesTab(HudSnapshotDocument snap)
    {
        _scaleValTxt.text = string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("%{0}"), (object)(Mathf.RoundToInt(Keybinds.Config.BarScale * 100f)));
        _opacityValTxt.text = string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("%{0}"), (object)(Mathf.RoundToInt(Keybinds.Config.Opacity * 100f)));
        _orientationValTxt.text = Keybinds.Config.VerticalLayout ? Phrases.ValVertical : Phrases.ValHorizontal;
        _showHintsValTxt.text = Keybinds.Config.ShowKeyHints ? Phrases.ValShown : Phrases.ValHidden;
        _rebindSummonTxt.text = Keybinds.IsRebinding && _activeRebindTarget == 1 ? Phrases.SetPressAnyKey : $"[{Keybinds.Config.SummonKey}]";
        _rebindStanceTxt.text = Keybinds.IsRebinding && _activeRebindTarget == 2 ? Phrases.SetPressAnyKey : $"[{Keybinds.Config.StanceKey}]";
        _rebindFocusTxt.text = Keybinds.IsRebinding && _activeRebindTarget == 3 ? Phrases.SetPressAnyKey : $"[{Keybinds.Config.FocusKey}]";
        _rebindPanelTxt.text = Keybinds.IsRebinding && _activeRebindTarget == 4 ? Phrases.SetPressAnyKey : $"[{Keybinds.Config.PanelKey}]";

        var cfg = snap.CaptureFilter ?? new SpiritCaptureSettings();
        _capAutoBtnBg.color = cfg.AutoCaptureEnabled ? Artistry.EmeraldButton : Artistry.CrimsonButton;
        _capAutoBtnTxt.text = cfg.AutoCaptureEnabled ? global::AdvancedFollowers.Locale.Get("AÇIK (Mühürleme Aktif)") : global::AdvancedFollowers.Locale.Get("KAPALI (Duraklatıldı)");

        for (int t = 0; t < 3; t++)
            _capTargetBtnBgs[t].color = (int)cfg.TargetMode == t ? Artistry.EmeraldButton : Artistry.SlateButton;

        int minLv = Math.Max(1, cfg.MinMobLevel);
        _capMinLevelValTxt.text = minLv <= 1 ? global::AdvancedFollowers.Locale.Get("Tümü") : string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("Sv.{0}+"), (object)(minLv));

        for (int p = 0; p < LevelPresetValues.Length; p++)
            _capPresetBtnBgs[p].color = minLv == LevelPresetValues[p] ? Artistry.GoldButton : Artistry.SlateButton;

        bool bypassApplicable = cfg.TargetMode == CaptureTargetMode.All && minLv > 1;
        _capVbBypassBtnBg.color = !bypassApplicable ? Artistry.SlateButton : (cfg.VBloodIgnoresMinLevel ? Artistry.EmeraldButton : Artistry.GoldButton);
        _capVbBypassBtnTxt.text = cfg.VBloodIgnoresMinLevel ? global::AdvancedFollowers.Locale.Get("Her Seviyede Yakala") : global::AdvancedFollowers.Locale.Get("Seviye Sınırına Uysun");

        _capShinyBtnBg.color = cfg.ShinyOnly ? Artistry.GoldButton : Artistry.SlateButton;
        _capShinyBtnTxt.text = cfg.ShinyOnly ? global::AdvancedFollowers.Locale.Get("Sadece Kadim") : global::AdvancedFollowers.Locale.Get("Normal + Kadim");

        _capNoDupBtnBg.color = cfg.PreventDuplicates ? Artistry.EmeraldButton : Artistry.SlateButton;
        _capNoDupBtnTxt.text = cfg.PreventDuplicates ? global::AdvancedFollowers.Locale.Get("Tekrarı Engelle") : global::AdvancedFollowers.Locale.Get("Serbest");

        _capSummaryTxt.text = Filters.BuildDetailedSummary(cfg) + global::AdvancedFollowers.Locale.Get("\n<color=#9ca3b8>Sohbet kısayolu: .ruh filtre vblood  |  .ruh filtre 35  |  .ruh filtre sifirla</color>");
    }

    private static void SetTopLeftRect(RectTransform rt, float x, float topY, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, topY);
        rt.sizeDelta = new Vector2(w, h);
    }
}

using System;
using AdvancedLevelHUD.Customization;
using AdvancedLevelHUD.Vocabulary;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedLevelHUD.Presentation;

public sealed partial class Dashboard
{
    // MODERN_SETTINGS_CUSTOMIZATION_PANE
    private void BuildSettingsPane(
        ThemePalette pal,
        out RectTransform settingsRoot,
        out Image settingsCard,
        out TextMeshProUGUI settingsTitle,
        out TextMeshProUGUI settingsSub,
        out TextMeshProUGUI hotkeyLabel,
        out Image hotkeyBtn,
        out TextMeshProUGUI hotkeyBtnTxt,
        out TextMeshProUGUI themeLabel,
        out SettingSliderWidget uiScaleSlider,
        out SettingSliderWidget fontScaleSlider,
        out SettingSliderWidget panelOpacitySlider,
        out SettingSliderWidget trackerOpacitySlider,
        out TextMeshProUGUI trackerSecTitle,
        out SettingToggleWidget toggleTrackerVis,
        out SettingToggleWidget toggleAutoRec,
        out SettingToggleWidget toggleTrackerSk,
        out TextMeshProUGUI trackerRowsTitle,
        out Image rowsMinusBtn,
        out TextMeshProUGUI rowsMinusTxt,
        out TextMeshProUGUI rowsCountTxt,
        out Image rowsPlusBtn,
        out TextMeshProUGUI rowsPlusTxt,
        out Image resetPosBtn,
        out TextMeshProUGUI resetPosTxt,
        out Image resetAllBtn,
        out TextMeshProUGUI resetAllTxt)
    {
        settingsRoot = Sprites.CreateRect("RightSettingsRoot", _root, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        settingsRoot.offsetMin = new Vector2(322f, 14f);
        settingsRoot.offsetMax = new Vector2(-14f, -94f);

        settingsCard = Sprites.CreatePanel("SettingsBg", settingsRoot, Sprites.CardSprite, pal.HeaderBg, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true);

        settingsTitle = Sprites.CreateText("SetTitle", settingsCard.transform, Captions.SettingsTitle, 13.0f, pal.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        settingsTitle.rectTransform.anchorMin = new Vector2(0f, 1f); settingsTitle.rectTransform.anchorMax = new Vector2(1f, 1f); settingsTitle.rectTransform.pivot = new Vector2(0.5f, 1f);
        settingsTitle.rectTransform.anchoredPosition = new Vector2(0f, -10f); settingsTitle.rectTransform.sizeDelta = new Vector2(0f, 18f);
        settingsTitle.rectTransform.offsetMin = new Vector2(16f, settingsTitle.rectTransform.offsetMin.y); settingsTitle.rectTransform.offsetMax = new Vector2(-16f, settingsTitle.rectTransform.offsetMax.y);

        settingsSub = Sprites.CreateText("SetSub", settingsCard.transform, Captions.SettingsSubtitle, 9.6f, pal.TextSecondary, TextAlignmentOptions.MidlineLeft);
        settingsSub.rectTransform.anchorMin = new Vector2(0f, 1f); settingsSub.rectTransform.anchorMax = new Vector2(1f, 1f); settingsSub.rectTransform.pivot = new Vector2(0.5f, 1f);
        settingsSub.rectTransform.anchoredPosition = new Vector2(0f, -29f); settingsSub.rectTransform.sizeDelta = new Vector2(0f, 15f);
        settingsSub.rectTransform.offsetMin = new Vector2(16f, settingsSub.rectTransform.offsetMin.y); settingsSub.rectTransform.offsetMax = new Vector2(-16f, settingsSub.rectTransform.offsetMax.y);

        hotkeyLabel = Sprites.CreateText("HotkeyLbl", settingsCard.transform, Captions.LabelHotkey, 10.8f, pal.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        hotkeyLabel.rectTransform.anchorMin = new Vector2(0f, 1f); hotkeyLabel.rectTransform.anchorMax = new Vector2(0.58f, 1f); hotkeyLabel.rectTransform.pivot = new Vector2(0f, 1f);
        hotkeyLabel.rectTransform.anchoredPosition = new Vector2(16f, -52f); hotkeyLabel.rectTransform.sizeDelta = new Vector2(0f, 24f);

        hotkeyBtn = Sprites.CreatePanel("HotkeyBtn", settingsCard.transform, Sprites.PillSprite, pal.CardSelectedBg,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -52f), new Vector2(210f, 24f), true);
        hotkeyBtnTxt = Sprites.CreateText("HotkeyBtnTxt", hotkeyBtn.transform, string.Empty, 10.2f, pal.GoldHighlight, TextAlignmentOptions.Center, FontStyles.Bold);

        var hotkeyBtnLocal = hotkeyBtn;
        Pointer.RegisterButton(hotkeyBtnLocal.rectTransform, hotkeyBtnLocal, () => hotkeyBtnLocal.gameObject.activeInHierarchy,
            () => Pointer.IsListeningForKey ? Layout.GetPalette().Accent : Layout.GetPalette().CardSelectedBg,
            () => Layout.GetPalette().CardHoverBg,
            () =>
            {
                Pointer.BeginKeybindCapture(newKey =>
                {
                    Layout.Current.ToggleKeyName = newKey;
                    Layout.SaveToDisk();
                });
                MarkDirty();
            });

        themeLabel = Sprites.CreateText("ThemeLbl", settingsCard.transform, Captions.LabelTheme, 10.8f, pal.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        themeLabel.rectTransform.anchorMin = new Vector2(0f, 1f); themeLabel.rectTransform.anchorMax = new Vector2(1f, 1f); themeLabel.rectTransform.pivot = new Vector2(0f, 1f);
        themeLabel.rectTransform.anchoredPosition = new Vector2(16f, -82f); themeLabel.rectTransform.sizeDelta = new Vector2(-32f, 16f);

        for (int i = 0; i < 4; i++)
        {
            int themeIdx = i;
            var tb = Sprites.CreatePanel($"ThemeBtn_{i}", settingsCard.transform, Sprites.PillSprite, pal.CardBg,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f + i * 134f, -102f), new Vector2(128f, 24f), true);
            var tt = Sprites.CreateText("ThemeTxt", tb.transform, Layout.GetThemeDisplayName((HudThemeId)i), 9.8f, pal.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);

            _themeBtns[i] = tb;
            _themeBtnTexts[i] = tt;

            Pointer.RegisterButton(tb.rectTransform, tb, () => tb.gameObject.activeInHierarchy,
                () => Layout.Current.Theme == themeIdx ? Layout.GetPalette().CardSelectedBg : Layout.GetPalette().CardBg,
                () => Layout.GetPalette().CardHoverBg,
                () =>
                {
                    Layout.Current.Theme = themeIdx;
                    Layout.SaveToDisk();
                });
        }

        uiScaleSlider = BuildSettingSlider(settingsCard.transform, pal, Captions.LabelUiScale, -135f, 0.70f, 1.25f,
            () => Layout.Current.UiScale, v => { Layout.Current.UiScale = (float)Math.Round(v, 2); MarkDirty(); });
        fontScaleSlider = BuildSettingSlider(settingsCard.transform, pal, Captions.LabelFontScale, -165f, 0.85f, 1.20f,
            () => Layout.Current.FontScale, v => { Layout.Current.FontScale = (float)Math.Round(v, 2); MarkDirty(); });
        panelOpacitySlider = BuildSettingSlider(settingsCard.transform, pal, Captions.LabelPanelOpacity, -195f, 0.65f, 1.00f,
            () => Layout.Current.PanelOpacity, v => { Layout.Current.PanelOpacity = (float)Math.Round(v, 2); MarkDirty(); });
        trackerOpacitySlider = BuildSettingSlider(settingsCard.transform, pal, Captions.LabelTrackerOpacity, -225f, 0.08f, 0.92f,
            () => Layout.Current.TrackerOpacity, v => { Layout.Current.TrackerOpacity = (float)Math.Round(v, 2); MarkDirty(); });

        trackerSecTitle = Sprites.CreateText("TrackerSecTitle", settingsCard.transform, Captions.LabelTrackerSection, 10.4f, pal.GoldHighlight, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        trackerSecTitle.rectTransform.anchorMin = new Vector2(0f, 1f); trackerSecTitle.rectTransform.anchorMax = new Vector2(1f, 1f); trackerSecTitle.rectTransform.pivot = new Vector2(0f, 1f);
        trackerSecTitle.rectTransform.anchoredPosition = new Vector2(16f, -257f); trackerSecTitle.rectTransform.sizeDelta = new Vector2(-32f, 16f);

        toggleTrackerVis = BuildSettingToggle(settingsCard.transform, pal, Captions.ToggleTrackerVisible, -278f,
            () => Layout.Current.ShowMiniTracker, () => { Layout.Current.ShowMiniTracker = !Layout.Current.ShowMiniTracker; Layout.SaveToDisk(); });
        toggleAutoRec = BuildSettingToggle(settingsCard.transform, pal, Captions.ToggleAutoRecent, -300f,
            () => Layout.Current.AutoTrackRecentBranch, () => { Layout.Current.AutoTrackRecentBranch = !Layout.Current.AutoTrackRecentBranch; Layout.SaveToDisk(); });
        toggleTrackerSk = BuildSettingToggle(settingsCard.transform, pal, Captions.ToggleTrackerSkills, -322f,
            () => Layout.Current.ShowTrackerSubskills, () => { Layout.Current.ShowTrackerSubskills = !Layout.Current.ShowTrackerSubskills; Layout.SaveToDisk(); });

        trackerRowsTitle = Sprites.CreateText("TrackerRowsTitle", settingsCard.transform, Captions.LabelTrackerRows, 10.6f, pal.TextPrimary, TextAlignmentOptions.MidlineLeft);
        trackerRowsTitle.rectTransform.anchorMin = new Vector2(0f, 1f); trackerRowsTitle.rectTransform.anchorMax = new Vector2(0.75f, 1f); trackerRowsTitle.rectTransform.pivot = new Vector2(0f, 1f);
        trackerRowsTitle.rectTransform.anchoredPosition = new Vector2(16f, -345f); trackerRowsTitle.rectTransform.sizeDelta = new Vector2(0f, 22f);

        rowsMinusBtn = Sprites.CreatePanel("RowsMinus", settingsCard.transform, Sprites.CircleSprite, pal.CardBg,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-68f, -345f), new Vector2(22f, 22f), true);
        rowsMinusTxt = Sprites.CreateText("MinusT", rowsMinusBtn.transform, "-", 12.5f, pal.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);

        rowsCountTxt = Sprites.CreateText("RowsCount", settingsCard.transform, "2", 11.2f, pal.GoldHighlight, TextAlignmentOptions.Center, FontStyles.Bold);
        rowsCountTxt.rectTransform.anchorMin = new Vector2(1f, 1f); rowsCountTxt.rectTransform.anchorMax = new Vector2(1f, 1f); rowsCountTxt.rectTransform.pivot = new Vector2(1f, 1f);
        rowsCountTxt.rectTransform.anchoredPosition = new Vector2(-40f, -345f); rowsCountTxt.rectTransform.sizeDelta = new Vector2(26f, 22f);

        rowsPlusBtn = Sprites.CreatePanel("RowsPlus", settingsCard.transform, Sprites.CircleSprite, pal.CardBg,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -345f), new Vector2(22f, 22f), true);
        rowsPlusTxt = Sprites.CreateText("PlusT", rowsPlusBtn.transform, "+", 12.0f, pal.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);

        var minusLocal = rowsMinusBtn;
        Pointer.RegisterButton(minusLocal.rectTransform, minusLocal, () => minusLocal.gameObject.activeInHierarchy,
            () => Layout.GetPalette().CardBg, () => Layout.GetPalette().CardHoverBg,
            () => { Layout.Current.MaxTrackerRows = Math.Max(1, Layout.Current.MaxTrackerRows - 1); Layout.SaveToDisk(); });

        var plusLocal = rowsPlusBtn;
        Pointer.RegisterButton(plusLocal.rectTransform, plusLocal, () => plusLocal.gameObject.activeInHierarchy,
            () => Layout.GetPalette().CardBg, () => Layout.GetPalette().CardHoverBg,
            () => { Layout.Current.MaxTrackerRows = Math.Min(4, Layout.Current.MaxTrackerRows + 1); Layout.SaveToDisk(); });

        resetPosBtn = Sprites.CreatePanel("ResetPosBtn", settingsCard.transform, Sprites.PillSprite, pal.CardSelectedBg,
            Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(16f, 12f), new Vector2(246f, 26f), true);
        resetPosTxt = Sprites.CreateText("ResetPosT", resetPosBtn.transform, Captions.ButtonResetPositions, 10.2f, pal.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);

        resetAllBtn = Sprites.CreatePanel("ResetAllBtn", settingsCard.transform, Sprites.PillSprite, pal.CardBg,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 12f), new Vector2(246f, 26f), true);
        resetAllTxt = Sprites.CreateText("ResetAllT", resetAllBtn.transform, Captions.ButtonResetDefaults, 10.2f, pal.TextSecondary, TextAlignmentOptions.Center, FontStyles.Bold);

        BuildLanguageSelector(settingsCard.transform, pal);

        var resetPosLocal = resetPosBtn;
        Pointer.RegisterButton(resetPosLocal.rectTransform, resetPosLocal, () => resetPosLocal.gameObject.activeInHierarchy,
            () => Layout.GetPalette().CardSelectedBg, () => Layout.GetPalette().Accent, Layout.ResetPositions);

        var resetAllLocal = resetAllBtn;
        Pointer.RegisterButton(resetAllLocal.rectTransform, resetAllLocal, () => resetAllLocal.gameObject.activeInHierarchy,
            () => Layout.GetPalette().CardBg, () => Layout.GetPalette().Accent, Layout.ResetAllToDefaults);
    }

    private SettingSliderWidget BuildSettingSlider(
        Transform parent,
        ThemePalette pal,
        string label,
        float topY,
        float min,
        float max,
        Func<float> getter,
        Action<float> setter)
    {
        var sw = new SettingSliderWidget();
        sw.Title = Sprites.CreateText("SliderTitle", parent, label, 10.4f, pal.TextPrimary, TextAlignmentOptions.MidlineLeft);
        sw.Title.rectTransform.anchorMin = new Vector2(0f, 1f); sw.Title.rectTransform.anchorMax = new Vector2(0.7f, 1f); sw.Title.rectTransform.pivot = new Vector2(0f, 1f);
        sw.Title.rectTransform.anchoredPosition = new Vector2(16f, topY); sw.Title.rectTransform.sizeDelta = new Vector2(0f, 15f);

        sw.ValueText = Sprites.CreateText("SliderVal", parent, global::AdvancedLevelHUD.Locale.Get("%100"), 10.4f, pal.GoldHighlight, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        sw.ValueText.rectTransform.anchorMin = new Vector2(1f, 1f); sw.ValueText.rectTransform.anchorMax = new Vector2(1f, 1f); sw.ValueText.rectTransform.pivot = new Vector2(1f, 1f);
        sw.ValueText.rectTransform.anchoredPosition = new Vector2(-16f, topY); sw.ValueText.rectTransform.sizeDelta = new Vector2(72f, 15f);

        sw.Track = Sprites.CreatePanel("SliderTrack", parent, Sprites.PillSprite, pal.BarTrackBg,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, topY - 17f), new Vector2(-32f, 8f), true);

        sw.Fill = Sprites.CreatePanel("SliderFill", sw.Track.transform, Sprites.PillSprite, pal.Accent,
            Vector2.zero, new Vector2(0.5f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, false);

        Pointer.RegisterSlider(sw.Track.rectTransform, sw.Fill.rectTransform, () => sw.Track.gameObject.activeInHierarchy, min, max, getter, setter, Layout.SaveToDisk);
        return sw;
    }

    private static SettingToggleWidget BuildSettingToggle(Transform parent, ThemePalette pal, string label, float topY, Func<bool> getter, Action onToggle)
    {
        var tw = new SettingToggleWidget();
        tw.Title = Sprites.CreateText("ToggleTitle", parent, label, 10.4f, pal.TextPrimary, TextAlignmentOptions.MidlineLeft);
        tw.Title.rectTransform.anchorMin = new Vector2(0f, 1f); tw.Title.rectTransform.anchorMax = new Vector2(0.75f, 1f); tw.Title.rectTransform.pivot = new Vector2(0f, 1f);
        tw.Title.rectTransform.anchoredPosition = new Vector2(16f, topY); tw.Title.rectTransform.sizeDelta = new Vector2(0f, 20f);

        tw.Pill = Sprites.CreatePanel("TogglePill", parent, Sprites.PillSprite, pal.CardSelectedBg,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, topY), new Vector2(78f, 20f), true);
        tw.PillText = Sprites.CreateText("ToggleTxt", tw.Pill.transform, Captions.StateEnabled, 9.8f, pal.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);

        Pointer.RegisterButton(tw.Pill.rectTransform, tw.Pill, () => tw.Pill.gameObject.activeInHierarchy,
            () => getter() ? Layout.GetPalette().Accent : Layout.GetPalette().CardBg,
            () => Layout.GetPalette().CardHoverBg,
            onToggle);

        return tw;
    }
}

using AdvancedLevelHUD.Customization;
using AdvancedLevelHUD.Vocabulary;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedLevelHUD.Presentation;

public sealed partial class Dashboard
{
    // HEADER_AND_MODERN_UNDERLINE_FILTER_BAR
    private void BuildHeaderBar(
        ThemePalette pal,
        out Image headerBg,
        out Image headerCrest,
        out Image headerAccentLine,
        out TextMeshProUGUI titleText,
        out TextMeshProUGUI statsText,
        out Image settingsToggleBtn,
        out TextMeshProUGUI settingsToggleText,
        out Image closeBtn,
        out TextMeshProUGUI closeBtnText)
    {
        headerBg = Sprites.CreatePanel(
            "CommandHeader",
            _root,
            Sprites.CardSprite,
            pal.HeaderBg,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -6f),
            new Vector2(-16f, 48f),
            true);

        headerAccentLine = Sprites.CreatePanel(
            "HeaderDivider",
            headerBg.transform,
            Sprites.SolidSprite,
            pal.BorderColor,
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0.5f, 0f),
            Vector2.zero,
            new Vector2(-12f, 1f),
            false);

        var crestOrb = Sprites.CreatePanel(
            "CrestOrb",
            headerBg.transform,
            Sprites.CircleSprite,
            new Color(0.02f, 0.024f, 0.038f, 0.85f),
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            new Vector2(12f, 0f),
            new Vector2(30f, 30f),
            false);

        headerCrest = Sprites.CreatePanel(
            "CrestIcon",
            crestOrb.transform,
            Sprites.CircleSprite,
            pal.Accent,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(18f, 18f),
            false);

        titleText = Sprites.CreateText(
            "MainTitle",
            headerBg.transform,
            Captions.MainTitle,
            14.0f,
            pal.TextPrimary,
            TextAlignmentOptions.MidlineLeft,
            FontStyles.Bold);
        titleText.rectTransform.anchorMin = new Vector2(0f, 1f);
        titleText.rectTransform.anchorMax = new Vector2(1f, 1f);
        titleText.rectTransform.pivot = new Vector2(0.5f, 1f);
        titleText.rectTransform.anchoredPosition = new Vector2(0f, -5f);
        titleText.rectTransform.sizeDelta = new Vector2(0f, 20f);
        titleText.rectTransform.offsetMin = new Vector2(50f, titleText.rectTransform.offsetMin.y);
        titleText.rectTransform.offsetMax = new Vector2(-216f, titleText.rectTransform.offsetMax.y);

        statsText = Sprites.CreateText(
            "StatsSub",
            headerBg.transform,
            string.Empty,
            10.2f,
            pal.TextSecondary,
            TextAlignmentOptions.MidlineLeft);
        statsText.rectTransform.anchorMin = new Vector2(0f, 0f);
        statsText.rectTransform.anchorMax = new Vector2(1f, 0f);
        statsText.rectTransform.pivot = new Vector2(0.5f, 0f);
        statsText.rectTransform.anchoredPosition = new Vector2(0f, 5f);
        statsText.rectTransform.sizeDelta = new Vector2(0f, 16f);
        statsText.rectTransform.offsetMin = new Vector2(50f, statsText.rectTransform.offsetMin.y);
        statsText.rectTransform.offsetMax = new Vector2(-216f, statsText.rectTransform.offsetMax.y);

        settingsToggleBtn = Sprites.CreatePanel(
            "CustomizePill",
            headerBg.transform,
            Sprites.PillSprite,
            pal.CardBg,
            new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f),
            new Vector2(-90f, 0f),
            new Vector2(114f, 28f),
            true);
        settingsToggleText = Sprites.CreateText("CustomizeTxt", settingsToggleBtn.transform, Captions.SettingsButtonOpen, 10.4f, pal.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);

        closeBtn = Sprites.CreatePanel(
            "ClosePill",
            headerBg.transform,
            Sprites.PillSprite,
            pal.CardSelectedBg,
            new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f),
            new Vector2(-10f, 0f),
            new Vector2(74f, 28f),
            true);
        closeBtnText = Sprites.CreateText("CloseTxt", closeBtn.transform, Captions.CloseGlyph, 10.4f, pal.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);

        Pointer.RegisterDragHandle(
            headerBg.rectTransform,
            _root,
            () => _root.gameObject.activeInHierarchy,
            pos =>
            {
                Layout.Current.MainPosX = pos.x;
                Layout.Current.MainPosY = pos.y;
                Layout.SaveToDisk();
            });

        var setBtnLocal = settingsToggleBtn;
        Pointer.RegisterButton(
            setBtnLocal.rectTransform,
            setBtnLocal,
            () => _root.gameObject.activeInHierarchy,
            () => _settingsTabOpen ? Layout.GetPalette().CardSelectedBg : Layout.GetPalette().CardBg,
            () => Layout.GetPalette().CardHoverBg,
            () =>
            {
                Pointer.CancelKeybindCapture();
                _settingsTabOpen = !_settingsTabOpen;
                MarkDirty();
            });

        var closeBtnLocal = closeBtn;
        Pointer.RegisterButton(
            closeBtnLocal.rectTransform,
            closeBtnLocal,
            () => _root.gameObject.activeInHierarchy,
            () => Layout.GetPalette().CardSelectedBg,
            () => Layout.GetPalette().Accent,
            Close);
    }

    private void BuildFilterToolbar(
        ThemePalette pal,
        out Image activeOnlyBtn,
        out TextMeshProUGUI activeOnlyText,
        out Image sortBtn,
        out TextMeshProUGUI sortText)
    {
        float x = 14f;
        float[] widths = { 78f, 88f, 82f, 78f, 74f, 74f, 86f };
        for (int i = 0; i < FilterTabCount; i++)
        {
            int tabIdx = i;
            var bg = Sprites.CreatePanel(
                $"NavTab_{i}",
                _root,
                Sprites.CardSprite,
                pal.CardBg,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(x, -60f),
                new Vector2(widths[i], 26f),
                true);

            var underline = Sprites.CreatePanel(
                "ActiveLine",
                bg.transform,
                Sprites.PillSprite,
                pal.Accent,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 1.5f),
                new Vector2(-14f, 2.2f),
                false);

            var txt = Sprites.CreateText("TabTxt", bg.transform, string.Empty, 9.6f, pal.TextSecondary, TextAlignmentOptions.Center, FontStyles.Bold);

            _tabBgs[i] = bg;
            _tabUnderlines[i] = underline;
            _tabTexts[i] = txt;
            x += widths[i] + 5f;

            Pointer.RegisterButton(
                bg.rectTransform,
                bg,
                () => _root.gameObject.activeInHierarchy,
                () => _selectedTab == tabIdx ? Layout.GetPalette().CardSelectedBg : Layout.GetPalette().HeaderBg,
                () => Layout.GetPalette().CardHoverBg,
                () =>
                {
                    _selectedTab = tabIdx;
                    _branchScroll.verticalNormalizedPosition = 1f;
                    MarkDirty();
                });
        }

        activeOnlyBtn = Sprites.CreatePanel(
            "ActiveOnlyPill",
            _root,
            Sprites.PillSprite,
            pal.HeaderBg,
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(-132f, -60f),
            new Vector2(122f, 26f),
            true);
        activeOnlyText = Sprites.CreateText("ActiveOnlyTxt", activeOnlyBtn.transform, Captions.FilterActiveOnlyOff, 9.5f, pal.TextSecondary, TextAlignmentOptions.Center, FontStyles.Bold);

        var actBtnLocal = activeOnlyBtn;
        Pointer.RegisterButton(
            actBtnLocal.rectTransform,
            actBtnLocal,
            () => _root.gameObject.activeInHierarchy,
            () => Layout.Current.ActiveOnlyFilter ? Layout.GetPalette().CardSelectedBg : Layout.GetPalette().HeaderBg,
            () => Layout.GetPalette().CardHoverBg,
            () =>
            {
                Layout.Current.ActiveOnlyFilter = !Layout.Current.ActiveOnlyFilter;
                Layout.SaveToDisk();
            });

        sortBtn = Sprites.CreatePanel(
            "SortPill",
            _root,
            Sprites.PillSprite,
            pal.HeaderBg,
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(-14f, -60f),
            new Vector2(112f, 26f),
            true);
        sortText = Sprites.CreateText("SortTxt", sortBtn.transform, Captions.SortByLevel, 9.5f, pal.TextSecondary, TextAlignmentOptions.Center, FontStyles.Bold);

        var sortBtnLocal = sortBtn;
        Pointer.RegisterButton(
            sortBtnLocal.rectTransform,
            sortBtnLocal,
            () => _root.gameObject.activeInHierarchy,
            () => Layout.GetPalette().HeaderBg,
            () => Layout.GetPalette().CardHoverBg,
            () =>
            {
                Layout.Current.SortMode = (Layout.Current.SortMode + 1) % 3;
                Layout.SaveToDisk();
            });
    }
}

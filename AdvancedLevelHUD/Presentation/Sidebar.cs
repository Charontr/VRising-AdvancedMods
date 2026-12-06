using System;
using AdvancedLevelHUD.Customization;
using AdvancedLevelHUD.Snapshots;
using AdvancedLevelHUD.Vocabulary;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedLevelHUD.Presentation;

public sealed partial class Dashboard
{
    private const float RowStep = 42f;

    // LEFT_NAVIGATION_RAIL
    private void BuildLeftBranchList(
        ThemePalette pal,
        out Image leftPaneBg,
        out ScrollRect scroll,
        out RectTransform content,
        out TextMeshProUGUI emptyLabel)
    {
        leftPaneBg = Sprites.CreatePanel(
            "LeftNavRail",
            _root,
            Sprites.CardSprite,
            pal.HeaderBg,
            new Vector2(0f, 0f),
            new Vector2(0f, 1f),
            new Vector2(0f, 0.5f),
            new Vector2(14f, -40f),
            new Vector2(298f, -106f),
            true);

        var viewport = Sprites.CreateRect(
            "Viewport",
            leftPaneBg.transform,
            Vector2.zero,
            Vector2.one,
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(-12f, -12f));
        Sprites.AddNativeComponent<RectMask2D>(viewport.gameObject);

        content = Sprites.CreateRect(
            "Content",
            viewport,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0.5f, 1f),
            Vector2.zero,
            new Vector2(0f, 1680f));

        scroll = Sprites.AddNativeComponent<ScrollRect>(leftPaneBg.gameObject);
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 28f;

        emptyLabel = Sprites.CreateText(
            "EmptyListTxt",
            viewport,
            Captions.EmptyBranchFilter,
            10.5f,
            pal.TextMuted,
            TextAlignmentOptions.Center,
            FontStyles.Normal,
            true);
        emptyLabel.rectTransform.offsetMin = new Vector2(14f, 14f);
        emptyLabel.rectTransform.offsetMax = new Vector2(-14f, -14f);

        Pointer.RegisterScrollArea(viewport, scroll, () => _root.gameObject.activeInHierarchy);

        for (int i = 0; i < TotalBranches; i++)
            _branchRows[i] = BuildBranchRowWidget(i, content, pal);
    }

    private BranchRowWidget BuildBranchRowWidget(int index, Transform parent, ThemePalette pal)
    {
        var w = new BranchRowWidget();

        w.Card = Sprites.CreatePanel(
            $"BranchRow_{index}",
            parent,
            Sprites.CardSprite,
            pal.CardBg,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -index * RowStep),
            new Vector2(-2f, 38f),
            true);

        w.SelectAccent = Sprites.CreatePanel(
            "SelectBar",
            w.Card.transform,
            Sprites.PillSprite,
            Taxonomy.GatherColor,
            new Vector2(0f, 0f),
            new Vector2(0f, 1f),
            new Vector2(0f, 0.5f),
            new Vector2(2f, 0f),
            new Vector2(3f, -10f),
            false);

        w.PinBtnBg = Sprites.CreatePanel(
            "PinBtn",
            w.Card.transform,
            Sprites.CircleSprite,
            pal.BarTrackBg,
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            new Vector2(9f, 1f),
            new Vector2(20f, 20f),
            true);

        w.PinPip = Sprites.CreatePanel(
            "PinPip",
            w.PinBtnBg.transform,
            Sprites.RingSprite,
            pal.TextMuted,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(11f, 11f),
            false);

        w.OrbWell = Sprites.CreatePanel(
            "IconOrb",
            w.Card.transform,
            Sprites.CircleSprite,
            pal.BarTrackBg,
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            new Vector2(33f, 1f),
            new Vector2(26f, 26f),
            false);

        w.RadialRing = Sprites.CreateRadialRing(
            "RowRing",
            w.OrbWell.transform,
            Taxonomy.GatherColor,
            Vector2.zero,
            Vector2.one,
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            Vector2.zero);

        w.BranchIcon = Sprites.CreatePanel(
            "RowIcon",
            w.OrbWell.transform,
            Sprites.CircleSprite,
            Color.white,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(15f, 15f),
            false);
        w.BranchIcon.type = Image.Type.Simple;
        w.BranchIcon.preserveAspect = true;

        w.NameLabel = Sprites.CreateText(
            "Name",
            w.Card.transform,
            string.Empty,
            11.2f,
            pal.TextPrimary,
            TextAlignmentOptions.MidlineLeft,
            FontStyles.Bold);
        w.NameLabel.rectTransform.anchorMin = new Vector2(0f, 0f);
        w.NameLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
        w.NameLabel.rectTransform.offsetMin = new Vector2(65f, 6f);
        w.NameLabel.rectTransform.offsetMax = new Vector2(-56f, -2f);
        w.NameLabel.overflowMode = TextOverflowModes.Ellipsis;

        w.LevelPill = Sprites.CreatePanel(
            "LvlPill",
            w.Card.transform,
            Sprites.PillSprite,
            pal.BarTrackBg,
            new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f),
            new Vector2(-8f, 1f),
            new Vector2(44f, 18f),
            false);

        w.LevelLabel = Sprites.CreateText(
            "Lvl",
            w.LevelPill.transform,
            global::AdvancedLevelHUD.Locale.Get("SV 0"),
            9.4f,
            pal.GoldHighlight,
            TextAlignmentOptions.Center,
            FontStyles.Bold);

        w.XpTrack = Sprites.CreatePanel(
            "XpTrack",
            w.Card.transform,
            Sprites.PillSprite,
            pal.BarTrackBg,
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(14f, 2.5f),
            new Vector2(-42f, 2.6f),
            false);

        w.XpFill = Sprites.CreatePanel(
            "XpFill",
            w.XpTrack.transform,
            Sprites.PillSprite,
            Taxonomy.GatherColor,
            new Vector2(0f, 0f),
            new Vector2(0f, 1f),
            new Vector2(0f, 0.5f),
            Vector2.zero,
            Vector2.zero,
            false);

        Pointer.RegisterButton(
            w.Card.rectTransform,
            w.Card,
            () => w.Card.gameObject.activeInHierarchy,
            () => string.Equals(_selectedBranchKey, w.BoundKey, StringComparison.OrdinalIgnoreCase)
                ? Layout.GetPalette().CardSelectedBg
                : Layout.GetPalette().CardBg,
            () => Layout.GetPalette().CardHoverBg,
            () =>
            {
                if (!string.IsNullOrEmpty(w.BoundKey))
                {
                    _selectedBranchKey = w.BoundKey;
                    _settingsTabOpen = false;
                    _animatedHeroXp = Reader.GetState(_selectedBranchKey).FillRatio;
                    MarkDirty();
                }
            });

        Pointer.RegisterButton(
            w.PinBtnBg.rectTransform,
            w.PinBtnBg,
            () => w.PinBtnBg.gameObject.activeInHierarchy,
            () => Layout.GetPalette().BarTrackBg,
            () => Layout.GetPalette().CardHoverBg,
            () =>
            {
                if (!string.IsNullOrEmpty(w.BoundKey))
                    Layout.TogglePin(w.BoundKey);
            });

        return w;
    }
}

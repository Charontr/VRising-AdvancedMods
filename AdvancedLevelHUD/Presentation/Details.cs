using AdvancedLevelHUD.Customization;
using AdvancedLevelHUD.Snapshots;
using AdvancedLevelHUD.Triggers;
using AdvancedLevelHUD.Vocabulary;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedLevelHUD.Presentation;

public sealed partial class Dashboard
{
    // BENTO_DETAIL_INSPECTOR
    private void BuildDetailPane(
        ThemePalette pal,
        out RectTransform detailRoot,
        out Image heroCard,
        out Image heroStripe,
        out Image heroRing,
        out Image heroIcon,
        out TextMeshProUGUI catBadge,
        out TextMeshProUGUI branchName,
        out TextMeshProUGUI levelBig,
        out Image pinBtn,
        out TextMeshProUGUI pinTxt,
        out Image resetBtn,
        out TextMeshProUGUI resetTxt,
        out Image xpTrack,
        out Image xpFill,
        out TextMeshProUGUI xpTxt,
        out TextMeshProUGUI subHeader)
    {
        detailRoot = Sprites.CreateRect(
            "RightDetailRoot",
            _root,
            Vector2.zero,
            Vector2.one,
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            Vector2.zero);
        detailRoot.offsetMin = new Vector2(322f, 14f);
        detailRoot.offsetMax = new Vector2(-14f, -94f);

        heroCard = Sprites.CreatePanel(
            "HeroBanner",
            detailRoot,
            Sprites.CardSprite,
            pal.HeaderBg,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0.5f, 1f),
            Vector2.zero,
            new Vector2(0f, 88f),
            false);

        heroStripe = Sprites.CreatePanel(
            "HeroTopRule",
            heroCard.transform,
            Sprites.PillSprite,
            Taxonomy.GatherColor,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -1f),
            new Vector2(-16f, 2f),
            false);

        var heroOrb = Sprites.CreatePanel(
            "HeroMedallion",
            heroCard.transform,
            Sprites.CircleSprite,
            pal.BarTrackBg,
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(12f, -10f),
            new Vector2(48f, 48f),
            false);

        Sprites.CreateRadialRing(
            "HeroRingTrack",
            heroOrb.transform,
            new Color(1f, 1f, 1f, 0.10f),
            Vector2.zero,
            Vector2.one,
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            Vector2.zero);

        heroRing = Sprites.CreateRadialRing(
            "HeroRingFill",
            heroOrb.transform,
            Taxonomy.GatherColor,
            Vector2.zero,
            Vector2.one,
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            Vector2.zero);

        heroIcon = Sprites.CreatePanel(
            "HeroBranchIcon",
            heroOrb.transform,
            Sprites.CircleSprite,
            Color.white,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(28f, 28f),
            false);
        heroIcon.type = Image.Type.Simple;
        heroIcon.preserveAspect = true;

        catBadge = Sprites.CreateText(
            "CategoryBadge",
            heroCard.transform,
            Captions.CatBadgeGather,
            9.2f,
            Taxonomy.GatherColor,
            TextAlignmentOptions.MidlineLeft,
            FontStyles.Bold);
        catBadge.rectTransform.anchorMin = new Vector2(0f, 1f);
        catBadge.rectTransform.anchorMax = new Vector2(1f, 1f);
        catBadge.rectTransform.pivot = new Vector2(0.5f, 1f);
        catBadge.rectTransform.anchoredPosition = new Vector2(0f, -9f);
        catBadge.rectTransform.sizeDelta = new Vector2(0f, 14f);
        catBadge.rectTransform.offsetMin = new Vector2(70f, catBadge.rectTransform.offsetMin.y);
        catBadge.rectTransform.offsetMax = new Vector2(-170f, catBadge.rectTransform.offsetMax.y);

        branchName = Sprites.CreateText(
            "HeroBranchName",
            heroCard.transform,
            string.Empty,
            19.0f,
            pal.TextPrimary,
            TextAlignmentOptions.MidlineLeft,
            FontStyles.Bold);
        branchName.rectTransform.anchorMin = new Vector2(0f, 1f);
        branchName.rectTransform.anchorMax = new Vector2(1f, 1f);
        branchName.rectTransform.pivot = new Vector2(0.5f, 1f);
        branchName.rectTransform.anchoredPosition = new Vector2(0f, -24f);
        branchName.rectTransform.sizeDelta = new Vector2(0f, 26f);
        branchName.rectTransform.offsetMin = new Vector2(70f, branchName.rectTransform.offsetMin.y);
        branchName.rectTransform.offsetMax = new Vector2(-170f, branchName.rectTransform.offsetMax.y);

        levelBig = Sprites.CreateText(
            "HeroLevelBig",
            heroCard.transform,
            global::AdvancedLevelHUD.Locale.Get("SEVİYE 0"),
            16.0f,
            pal.GoldHighlight,
            TextAlignmentOptions.MidlineRight,
            FontStyles.Bold);
        levelBig.rectTransform.anchorMin = new Vector2(1f, 1f);
        levelBig.rectTransform.anchorMax = new Vector2(1f, 1f);
        levelBig.rectTransform.pivot = new Vector2(1f, 1f);
        levelBig.rectTransform.anchoredPosition = new Vector2(-12f, -8f);
        levelBig.rectTransform.sizeDelta = new Vector2(150f, 20f);

        pinBtn = Sprites.CreatePanel(
            "HeroPinPill",
            heroCard.transform,
            Sprites.PillSprite,
            pal.CardBg,
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(-12f, -31f),
            new Vector2(138f, 24f),
            true);
        pinTxt = Sprites.CreateText("HeroPinTxt", pinBtn.transform, Captions.PinActionAdd, 9.8f, pal.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);

        var pinBtnLocal = pinBtn;
        Pointer.RegisterButton(
            pinBtnLocal.rectTransform,
            pinBtnLocal,
            () => pinBtnLocal.gameObject.activeInHierarchy,
            () => Layout.IsPinned(_selectedBranchKey) ? Layout.GetPalette().CardSelectedBg : Layout.GetPalette().CardBg,
            () => Layout.GetPalette().CardHoverBg,
            () => Layout.TogglePin(_selectedBranchKey));

        xpTxt = Sprites.CreateText(
            "HeroXpTxt",
            heroCard.transform,
            string.Empty,
            9.5f,
            pal.TextSecondary,
            TextAlignmentOptions.MidlineLeft,
            FontStyles.Bold);
        xpTxt.rectTransform.anchorMin = new Vector2(0f, 0f);
        xpTxt.rectTransform.anchorMax = new Vector2(1f, 0f);
        xpTxt.rectTransform.pivot = new Vector2(0.5f, 0f);
        xpTxt.rectTransform.anchoredPosition = new Vector2(0f, 17f);
        xpTxt.rectTransform.sizeDelta = new Vector2(0f, 14f);
        xpTxt.rectTransform.offsetMin = new Vector2(14f, xpTxt.rectTransform.offsetMin.y);
        xpTxt.rectTransform.offsetMax = new Vector2(-14f, xpTxt.rectTransform.offsetMax.y);

        xpTrack = Sprites.CreatePanel(
            "HeroXpTrack",
            heroCard.transform,
            Sprites.PillSprite,
            pal.BarTrackBg,
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(0f, 8f),
            new Vector2(-28f, 6.5f),
            false);

        xpFill = Sprites.CreatePanel(
            "HeroXpFill",
            xpTrack.transform,
            Sprites.PillSprite,
            Taxonomy.GatherColor,
            new Vector2(0f, 0f),
            new Vector2(0f, 1f),
            new Vector2(0f, 0.5f),
            Vector2.zero,
            Vector2.zero,
            false);

        subHeader = Sprites.CreateText(
            "SubSectionHeader",
            detailRoot,
            Captions.SubskillsSectionTitle,
            10.2f,
            pal.TextSecondary,
            TextAlignmentOptions.MidlineLeft,
            FontStyles.Bold);
        subHeader.rectTransform.anchorMin = new Vector2(0f, 1f);
        subHeader.rectTransform.anchorMax = new Vector2(1f, 1f);
        subHeader.rectTransform.pivot = new Vector2(0.5f, 1f);
        subHeader.rectTransform.anchoredPosition = new Vector2(0f, -95f);
        subHeader.rectTransform.sizeDelta = new Vector2(0f, 18f);
        subHeader.rectTransform.offsetMin = new Vector2(4f, subHeader.rectTransform.offsetMin.y);
        subHeader.rectTransform.offsetMax = new Vector2(-190f, subHeader.rectTransform.offsetMax.y);

        resetBtn = Sprites.CreatePanel(
            "BranchResetPill",
            detailRoot,
            Sprites.PillSprite,
            pal.HeaderBg,
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0f, -93f),
            new Vector2(182f, 22f),
            true);
        resetTxt = Sprites.CreateText("BranchResetTxt", resetBtn.transform, Captions.ResetBranchInactive, 9.2f, pal.TextSecondary, TextAlignmentOptions.Center, FontStyles.Bold);

        var resetBtnLocal = resetBtn;
        Pointer.RegisterButton(
            resetBtnLocal.rectTransform,
            resetBtnLocal,
            () => resetBtnLocal.gameObject.activeInHierarchy,
            () => Reader.GetState(_selectedBranchKey).Level > 0 ? Layout.GetPalette().CardSelectedBg : Layout.GetPalette().HeaderBg,
            () => Reader.GetState(_selectedBranchKey).Level > 0 ? Layout.GetPalette().Accent : Layout.GetPalette().HeaderBg,
            () =>
            {
                if (Reader.GetState(_selectedBranchKey).Level > 0)
                    Conductor.SendServerAction($"reset {_selectedBranchKey}");
            });

        for (int i = 0; i < 5; i++)
            _subskillCards[i] = BuildSubskillCard(i, detailRoot, pal);
    }

    private SubskillCardWidget BuildSubskillCard(int index, Transform parent, ThemePalette pal)
    {
        var sc = new SubskillCardWidget();

        sc.Card = Sprites.CreatePanel(
            $"SubskillCard_{index}",
            parent,
            Sprites.CardSprite,
            pal.CardBg,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -119f - index * 66f),
            new Vector2(0f, 61f),
            false);

        sc.LeftAccent = Sprites.CreatePanel(
            "LeftBar",
            sc.Card.transform,
            Sprites.PillSprite,
            pal.BorderColor,
            new Vector2(0f, 0f),
            new Vector2(0f, 1f),
            new Vector2(0f, 0.5f),
            new Vector2(3f, 0f),
            new Vector2(3f, -14f),
            false);

        sc.TitleLabel = Sprites.CreateText("SubTitle", sc.Card.transform, string.Empty, 11.8f, pal.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        sc.TitleLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
        sc.TitleLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
        sc.TitleLabel.rectTransform.pivot = new Vector2(0.5f, 1f);
        sc.TitleLabel.rectTransform.anchoredPosition = new Vector2(0f, -6f);
        sc.TitleLabel.rectTransform.sizeDelta = new Vector2(0f, 18f);
        sc.TitleLabel.rectTransform.offsetMin = new Vector2(14f, sc.TitleLabel.rectTransform.offsetMin.y);
        sc.TitleLabel.rectTransform.offsetMax = new Vector2(-254f, sc.TitleLabel.rectTransform.offsetMax.y);

        sc.FocusBtn = Sprites.CreatePanel(
            "FocusPill",
            sc.Card.transform,
            Sprites.PillSprite,
            pal.BarTrackBg,
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(-182f, -6f),
            new Vector2(68f, 18f),
            true);
        sc.FocusText = Sprites.CreateText("FocusTxt", sc.FocusBtn.transform, Captions.FocusActionIdle, 9.0f, pal.TextSecondary, TextAlignmentOptions.Center, FontStyles.Bold);

        int slotIdx = index;
        var focusBtnLocal = sc.FocusBtn;
        Pointer.RegisterButton(
            focusBtnLocal.rectTransform,
            focusBtnLocal,
            () => focusBtnLocal.gameObject.activeInHierarchy,
            () => Reader.GetState(_selectedBranchKey).FocusedSlot == slotIdx ? Layout.GetPalette().CardSelectedBg : Layout.GetPalette().BarTrackBg,
            () => Layout.GetPalette().CardHoverBg,
            () =>
            {
                var cur = Reader.GetState(_selectedBranchKey);
                int nextSlot = cur.FocusedSlot == slotIdx ? -1 : slotIdx;
                Reader.SetOptimisticFocus(_selectedBranchKey, nextSlot);
                Conductor.SendServerAction($"focus {_selectedBranchKey} {nextSlot}");
                MarkDirty();
            });

        sc.LevelPill = Sprites.CreatePanel(
            "LvlPill",
            sc.Card.transform,
            Sprites.PillSprite,
            pal.BarTrackBg,
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(1f, 1f),
            new Vector2(-124f, -6f),
            new Vector2(52f, 18f),
            false);
        sc.LevelText = Sprites.CreateText("LvlTxt", sc.LevelPill.transform, global::AdvancedLevelHUD.Locale.Get("SV 0"), 9.2f, pal.GoldHighlight, TextAlignmentOptions.Center, FontStyles.Bold);

        sc.ValueText = Sprites.CreateText("ValTxt", sc.Card.transform, string.Empty, 11.4f, pal.Accent, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        sc.ValueText.rectTransform.anchorMin = new Vector2(1f, 1f);
        sc.ValueText.rectTransform.anchorMax = new Vector2(1f, 1f);
        sc.ValueText.rectTransform.pivot = new Vector2(1f, 1f);
        sc.ValueText.rectTransform.anchoredPosition = new Vector2(-12f, -6f);
        sc.ValueText.rectTransform.sizeDelta = new Vector2(108f, 18f);

        sc.DescText = Sprites.CreateText("DescTxt", sc.Card.transform, string.Empty, 9.6f, pal.TextSecondary, TextAlignmentOptions.MidlineLeft);
        sc.DescText.rectTransform.anchorMin = new Vector2(0f, 1f);
        sc.DescText.rectTransform.anchorMax = new Vector2(1f, 1f);
        sc.DescText.rectTransform.pivot = new Vector2(0.5f, 1f);
        sc.DescText.rectTransform.anchoredPosition = new Vector2(0f, -26f);
        sc.DescText.rectTransform.sizeDelta = new Vector2(0f, 15f);
        sc.DescText.rectTransform.offsetMin = new Vector2(14f, sc.DescText.rectTransform.offsetMin.y);
        sc.DescText.rectTransform.offsetMax = new Vector2(-12f, sc.DescText.rectTransform.offsetMax.y);

        sc.CapTrack = Sprites.CreatePanel(
            "CapTrack",
            sc.Card.transform,
            Sprites.PillSprite,
            pal.BarTrackBg,
            Vector2.zero,
            Vector2.zero,
            Vector2.zero,
            new Vector2(14f, 7f),
            new Vector2(210f, 4.5f),
            false);

        sc.CapFill = Sprites.CreatePanel(
            "CapFill",
            sc.CapTrack.transform,
            Sprites.PillSprite,
            pal.Accent,
            new Vector2(0f, 0f),
            new Vector2(0f, 1f),
            new Vector2(0f, 0.5f),
            Vector2.zero,
            Vector2.zero,
            false);

        sc.MetaFooter = Sprites.CreateText("MetaFooter", sc.Card.transform, string.Empty, 8.8f, pal.TextMuted, TextAlignmentOptions.MidlineRight);
        sc.MetaFooter.rectTransform.anchorMin = new Vector2(0f, 0f);
        sc.MetaFooter.rectTransform.anchorMax = new Vector2(1f, 0f);
        sc.MetaFooter.rectTransform.pivot = new Vector2(0.5f, 0f);
        sc.MetaFooter.rectTransform.anchoredPosition = new Vector2(0f, 4f);
        sc.MetaFooter.rectTransform.sizeDelta = new Vector2(0f, 13f);
        sc.MetaFooter.rectTransform.offsetMin = new Vector2(232f, sc.MetaFooter.rectTransform.offsetMin.y);
        sc.MetaFooter.rectTransform.offsetMax = new Vector2(-12f, sc.MetaFooter.rectTransform.offsetMax.y);

        return sc;
    }
}

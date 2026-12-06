using System;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedFollowers.Reliquary;

public sealed partial class Grimoire
{
    // RIGHT_BENTO_INSPECTOR
    private void BuildRightInspectorColumn(
        Transform parent,
        out GameObject emptyHint,
        out GameObject contentRoot,
        out Image heroSeal,
        out Image portraitImg,
        out Image emblemBg,
        out TextMeshProUGUI emblemTxt,
        out TextMeshProUGUI titleTxt,
        out TextMeshProUGUI metaTxt,
        out RectTransform heroXpFill,
        out TextMeshProUGUI renameBanner,
        out Image btnSummonBg,
        out TextMeshProUGUI btnSummonTxt,
        out TextMeshProUGUI btnLockTxt,
        out TextMeshProUGUI btnQuickInvTxt,
        out Image btnDutyBg,
        out Image btnDutyIcon,
        out TextMeshProUGUI btnDutyTxt,
        out Image btnEvolveBg,
        out TextMeshProUGUI btnEvolveTxt,
        out TextMeshProUGUI gearEffectsTxt,
        out TextMeshProUGUI blessingsTxt,
        out GameObject fuseRoot,
        out TextMeshProUGUI fuseEmptyTxt,
        out Image prestigeBg,
        out TextMeshProUGUI prestigeTxt,
        out Image deleteBg,
        out TextMeshProUGUI deleteTxt)
    {
        var rightCol = Artistry.CreatePanel("RightInspector", parent, Artistry.InnerSprite, Artistry.SurfaceAltar, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(-318f, 0f));

        emptyHint = Artistry.CreateLabel("EmptyHint", rightCol.transform, Phrases.EmptySelectionHint, 12.6f, Artistry.TextSoft, TextAlignmentOptions.Center, FontStyles.Normal, true).gameObject;

        contentRoot = new GameObject("InspectorContent");
        contentRoot.transform.SetParent(rightCol.transform, false);
        var cRt = contentRoot.AddComponent<RectTransform>();
        cRt.anchorMin = Vector2.zero; cRt.anchorMax = Vector2.one;
        cRt.offsetMin = Vector2.zero; cRt.offsetMax = Vector2.zero;

        var heroCard = Artistry.CreatePanel("HeroBanner", cRt, Artistry.InnerSprite, Artistry.SurfaceCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(-20f, 92f));
        Artistry.CreatePanel("HeroRule", heroCard.transform, Artistry.PillSprite, Artistry.CrimsonTrim, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -1f), new Vector2(-18f, 2f));

        heroSeal = Artistry.CreatePanel("HeroArcaneRing", heroCard.transform, Artistry.OuterRingSprite, new Color(0.95f, 0.80f, 0.48f, 0.22f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(46f, 0f), new Vector2(76f, 76f));
        heroSeal.type = Image.Type.Simple;
        heroSeal.preserveAspect = true;

        var portRing = Artistry.CreatePanel("HeroPortRing", heroCard.transform, Artistry.OuterRingSprite, Artistry.BorderSelected, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(66f, 66f));
        var portMask = Artistry.CreatePanel("HeroPortMask", portRing.transform, Artistry.CircleSprite, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56f, 56f));
        var m = portMask.gameObject.AddComponent<Mask>();
        m.showMaskGraphic = false;

        emblemBg = Artistry.CreatePanel("BigEmblem", portMask.transform, Artistry.CircleSprite, Artistry.SurfaceSlot, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        emblemTxt = Artistry.CreateLabel("BigEmbTxt", emblemBg.transform, global::AdvancedFollowers.Locale.Get("RH"), 16f, Artistry.TextBright, TextAlignmentOptions.Center, FontStyles.Bold);

        var pGo = new GameObject("BigPortrait");
        pGo.transform.SetParent(portMask.transform, false);
        var pRt = pGo.AddComponent<RectTransform>();
        pRt.anchorMin = Vector2.zero; pRt.anchorMax = Vector2.one; pRt.offsetMin = Vector2.zero; pRt.offsetMax = Vector2.zero;
        portraitImg = pGo.AddComponent<Image>();
        portraitImg.preserveAspect = true; portraitImg.raycastTarget = false;

        titleTxt = Artistry.CreateLabel("SpiritTitle", heroCard.transform, string.Empty, 16.0f, Artistry.TextBright, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        titleTxt.rectTransform.anchorMin = new Vector2(0f, 1f); titleTxt.rectTransform.anchorMax = new Vector2(1f, 1f); titleTxt.rectTransform.pivot = new Vector2(0f, 1f);
        titleTxt.rectTransform.anchoredPosition = new Vector2(90f, -8f); titleTxt.rectTransform.sizeDelta = new Vector2(-254f, 24f);

        metaTxt = Artistry.CreateLabel("SpiritMeta", heroCard.transform, string.Empty, 10.8f, Artistry.TextSoft, TextAlignmentOptions.MidlineLeft);
        metaTxt.rectTransform.anchorMin = new Vector2(0f, 1f); metaTxt.rectTransform.anchorMax = new Vector2(1f, 1f); metaTxt.rectTransform.pivot = new Vector2(0f, 1f);
        metaTxt.rectTransform.anchoredPosition = new Vector2(90f, -33f); metaTxt.rectTransform.sizeDelta = new Vector2(-254f, 18f);

        var heroXpTrack = Artistry.CreatePanel("HeroXpTrack", heroCard.transform, Artistry.PillSprite, Artistry.BarTrack, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(90f, -56f), new Vector2(-258f, 6.5f));
        heroXpFill = Artistry.CreatePanel("HeroXpFill", heroXpTrack.transform, Artistry.PillSprite, Artistry.BarXpFill, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero).rectTransform;

        renameBanner = Artistry.CreateLabel("RenameInputBanner", heroCard.transform, string.Empty, 10.2f, Artistry.TextRoyalGold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        renameBanner.rectTransform.anchorMin = new Vector2(0f, 0f); renameBanner.rectTransform.anchorMax = new Vector2(1f, 0f); renameBanner.rectTransform.pivot = new Vector2(0f, 0f);
        renameBanner.rectTransform.anchoredPosition = new Vector2(90f, 5f); renameBanner.rectTransform.sizeDelta = new Vector2(-254f, 17f);

        (btnSummonBg, btnSummonTxt) = BuildInspectorButton(heroCard.transform, new Vector2(-10f, -10f), new Vector2(1f, 1f), new Vector2(146f, 32f), Artistry.EmeraldButton, () =>
        {
            var snap = Vault.ClientSnapshot;
            var w = _clientWorld;
            if (w != null && snap.SelectedSlotIndex >= 0 && snap.SelectedSlotIndex < snap.Spirits.Count)
                Keybinds.SendServerAction(w, $"summon {snap.SelectedSlotIndex + 1}");
        });

        (_, btnLockTxt) = BuildInspectorButton(heroCard.transform, new Vector2(-10f, -49f), new Vector2(1f, 1f), new Vector2(146f, 28f), Artistry.SlateButton, () =>
        {
            var snap = Vault.ClientSnapshot;
            var w = _clientWorld;
            if (w != null && snap.SelectedSlotIndex >= 0 && snap.SelectedSlotIndex < snap.Spirits.Count)
                Keybinds.SendServerAction(w, $"lock {snap.SelectedSlotIndex + 1}");
        });

        string[] stanceTitles = { Phrases.StanceAggressive, Phrases.StanceDefensive, Phrases.StancePassive };
        for (int s = 0; s < 3; s++)
        {
            int stCopy = s;
            var (bg, lbl) = BuildInspectorButton(cRt, new Vector2(10f + s * 102f, -105f), new Vector2(0f, 1f), new Vector2(96f, 27f), Artistry.SlateButton, () =>
            {
                var w = _clientWorld;
                if (w != null) Keybinds.SendServerAction(w, $"stance_set {stCopy}");
            });
            lbl.text = stanceTitles[s];
            _stancePillBgs[s] = bg;
        }

        var (_, renameBtnLbl) = BuildInspectorButton(cRt, new Vector2(322f, -105f), new Vector2(0f, 1f), new Vector2(128f, 27f), Artistry.SlateButton, StartInlineRename);
        renameBtnLbl.text = Phrases.BtnRename;

        (_, btnQuickInvTxt) = BuildInspectorButton(cRt, new Vector2(-10f, -105f), new Vector2(1f, 1f), new Vector2(146f, 27f), Artistry.GoldButton, () =>
        {
            _activeTab = 1;
            var w = _clientWorld;
            if (w != null) Keybinds.SendServerAction(w, "sync");
        });

        (btnDutyBg, btnDutyTxt) = BuildInspectorButton(cRt, new Vector2(10f, -138f), new Vector2(0f, 1f), new Vector2(382f, 27f), Artistry.SlateButton, () =>
        {
            var snap = Vault.ClientSnapshot;
            var w = _clientWorld;
            if (w != null && snap.SelectedSlotIndex >= 0 && snap.SelectedSlotIndex < snap.Spirits.Count)
                Keybinds.SendServerAction(w, $"duty_cycle {snap.SelectedSlotIndex + 1}");
        });
        btnDutyIcon = Artistry.CreatePanel("DutyItemIcon", btnDutyBg.transform, Artistry.CircleSprite, new Color(1f, 1f, 1f, 0.92f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(17f, 17f));
        btnDutyIcon.type = Image.Type.Simple;
        btnDutyIcon.preserveAspect = true;
        btnDutyTxt.rectTransform.offsetMin = new Vector2(28f, 0f);

        (btnEvolveBg, btnEvolveTxt) = BuildInspectorButton(cRt, new Vector2(-10f, -138f), new Vector2(1f, 1f), new Vector2(204f, 27f), Artistry.SlateButton, () =>
        {
            var snap = Vault.ClientSnapshot;
            var w = _clientWorld;
            if (w != null && snap.SelectedSlotIndex >= 0 && snap.SelectedSlotIndex < snap.Spirits.Count)
                Keybinds.SendServerAction(w, $"evolve {snap.SelectedSlotIndex + 1}");
        });

        var statsBox = Artistry.CreatePanel("StatsCard", cRt, Artistry.InnerSprite, Artistry.SurfaceCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -171f), new Vector2(-20f, 174f));
        var statsHeader = Artistry.CreateLabel("StatsHdr", statsBox.transform, Phrases.SectionStats, 11.0f, Artistry.TextRoyalGold, TextAlignmentOptions.TopLeft, FontStyles.Bold);
        statsHeader.rectTransform.offsetMin = new Vector2(12f, 0f); statsHeader.rectTransform.offsetMax = new Vector2(-12f, -6f);

        for (int i = 0; i < 5; i++)
            _statRows[i] = BuildStatBarRow(statsBox.transform, i, SpiritRecord.GetStatName(i));

        var effBanner = Artistry.CreatePanel("EffectsBanner", statsBox.transform, Artistry.InnerSprite, Artistry.BarTrack, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(-20f, 28f));
        gearEffectsTxt = Artistry.CreateLabel("GearEffTxt", effBanner.transform, Phrases.GearEffectsNone, 9.8f, Artistry.TextSoulCyan, TextAlignmentOptions.MidlineLeft, FontStyles.Bold, true);
        gearEffectsTxt.rectTransform.offsetMin = new Vector2(10f, 2f); gearEffectsTxt.rectTransform.offsetMax = new Vector2(-10f, -2f);

        var blessBox = Artistry.CreatePanel("BlessingCard", cRt, Artistry.InnerSprite, Artistry.SurfaceCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -352f), new Vector2(-20f, 102f));
        Artistry.CreatePanel("BlessRule", blessBox.transform, Artistry.PillSprite, Artistry.CrimsonTrim, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -1f), new Vector2(-18f, 2f));

        var bHdr = Artistry.CreateLabel("BHdr", blessBox.transform, Phrases.SectionBlessings, 11.2f, Artistry.TextRoyalGold, TextAlignmentOptions.TopLeft, FontStyles.Bold);
        bHdr.rectTransform.offsetMin = new Vector2(12f, 0f); bHdr.rectTransform.offsetMax = new Vector2(-12f, -6f);

        blessingsTxt = Artistry.CreateLabel("BBody", blessBox.transform, string.Empty, 10.4f, Artistry.TextBright, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
        blessingsTxt.rectTransform.offsetMin = new Vector2(12f, 8f); blessingsTxt.rectTransform.offsetMax = new Vector2(-12f, -26f);

        fuseRoot = Artistry.CreatePanel("FuseDrawer", cRt, Artistry.InnerSprite, Artistry.SurfaceSlot, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(-20f, 40f)).gameObject;
        fuseEmptyTxt = Artistry.CreateLabel("FuseEmpty", fuseRoot.transform, Phrases.FuseNoneEligible, 10.4f, Artistry.TextSoft, TextAlignmentOptions.Center);

        for (int c = 0; c < 4; c++)
        {
            int cCopy = c;
            var (fBg, fLbl) = BuildInspectorButton(fuseRoot.transform, new Vector2(8f + c * 145f, -7f), new Vector2(0f, 1f), new Vector2(138f, 26f), Artistry.CrimsonButton, () => OnFuseCandidateClicked(cCopy));
            _fuseCandidateBtns[c] = fBg.gameObject;
            _fuseCandidateLabels[c] = fLbl;
        }

        fuseRoot.SetActive(false);

        var (_, fuseOpenLbl) = BuildInspectorButton(cRt, new Vector2(10f, 8f), new Vector2(0f, 0f), new Vector2(188f, 30f), Artistry.SlateButton, () => { _fuseMenuOpen = !_fuseMenuOpen; });
        fuseOpenLbl.text = Phrases.BtnFuseOpen;

        (prestigeBg, prestigeTxt) = BuildInspectorButton(cRt, new Vector2(206f, 8f), new Vector2(0f, 0f), new Vector2(184f, 30f), Artistry.SlateButton, () =>
        {
            var snap = Vault.ClientSnapshot;
            var w = _clientWorld;
            if (w != null && snap.SelectedSlotIndex >= 0 && snap.SelectedSlotIndex < snap.Spirits.Count)
                Keybinds.SendServerAction(w, $"prestige {snap.SelectedSlotIndex + 1}");
        });

        (deleteBg, deleteTxt) = BuildInspectorButton(cRt, new Vector2(-10f, 8f), new Vector2(1f, 0f), new Vector2(168f, 30f), Artistry.CrimsonButton, OnDeleteSpiritClicked);
    }

    private StatBarRow BuildStatBarRow(Transform parent, int idx, string statTitle)
    {
        var row = new StatBarRow();
        float y = -26f - idx * 21f;

        row.NameLabel = Artistry.CreateLabel($"StatName_{idx}", parent, statTitle, 10.4f, Artistry.TextBright, TextAlignmentOptions.MidlineLeft);
        row.NameLabel.rectTransform.anchorMin = new Vector2(0f, 1f); row.NameLabel.rectTransform.anchorMax = new Vector2(0f, 1f); row.NameLabel.rectTransform.pivot = new Vector2(0f, 1f);
        row.NameLabel.rectTransform.anchoredPosition = new Vector2(12f, y); row.NameLabel.rectTransform.sizeDelta = new Vector2(142f, 18f);

        var track = Artistry.CreatePanel($"StatTrack_{idx}", parent, Artistry.PillSprite, Artistry.BarTrack, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(158f, y - 5.5f), new Vector2(-278f, 6.5f));
        row.Fill = Artistry.CreatePanel("Fill", track.transform, Artistry.PillSprite, Artistry.CrimsonTrim, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero).rectTransform;

        row.ValueLabel = Artistry.CreateLabel($"StatVal_{idx}", parent, global::AdvancedFollowers.Locale.Get("+%0"), 10.2f, Artistry.TextRoyalGold, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        row.ValueLabel.rectTransform.anchorMin = new Vector2(1f, 1f); row.ValueLabel.rectTransform.anchorMax = new Vector2(1f, 1f); row.ValueLabel.rectTransform.pivot = new Vector2(1f, 1f);
        row.ValueLabel.rectTransform.anchoredPosition = new Vector2(-12f, y); row.ValueLabel.rectTransform.sizeDelta = new Vector2(110f, 18f);

        return row;
    }

    private (Image Bg, TextMeshProUGUI Label) BuildInspectorButton(Transform parent, Vector2 pos, Vector2 anchorAndPivot, Vector2 size, Color restColor, Action onClick)
    {
        var bg = Artistry.CreatePanel("ActionPill", parent, Artistry.PillSprite, restColor, anchorAndPivot, anchorAndPivot, anchorAndPivot, pos, size);
        bg.raycastTarget = true;
        var lbl = Artistry.CreateLabel("Txt", bg.transform, string.Empty, 10.0f, Artistry.TextBright, TextAlignmentOptions.Center, FontStyles.Bold);
        Keybinds.RegisterButton(bg.rectTransform, bg, () => _isOpen && _activeTab == 0 && bg.gameObject.activeInHierarchy, () => bg.color, () => Artistry.SurfaceHover, onClick);
        return (bg, lbl);
    }
}

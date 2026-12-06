using System;
using System.Collections.Generic;
using System.Globalization;
using AdvancedLevelHUD.Customization;
using AdvancedLevelHUD.Snapshots;
using AdvancedLevelHUD.Vocabulary;
using UnityEngine;

namespace AdvancedLevelHUD.Presentation;

public sealed partial class Dashboard
{
    private readonly List<BranchState> _filteredScratch = new(TotalBranches);

    // VISUAL_REBUILD
    private void RebuildAllVisuals()
    {
        var cfg = Layout.Current;
        var pal = Layout.GetPalette();
        float fScale = Host.EffectiveFontScale(cfg.FontScale);

        _root.anchoredPosition = new Vector2(cfg.MainPosX, cfg.MainPosY);

        _outerRim.color = pal.RimColor;
        _windowBg.color = pal.WindowBg;
        _topHorizonLine.color = pal.Accent;
        _headerBg.color = pal.HeaderBg;
        _headerCrest.sprite = Host.GetBloodCrestSprite();
        _headerCrest.type = UnityEngine.UI.Image.Type.Simple;
        _headerCrest.preserveAspect = true;
        _headerCrest.color = new Color(1f, 0.92f, 0.92f, 0.95f);
        _headerAccentLine.color = pal.BorderColor;
        _titleText.color = pal.TextPrimary;
        _titleText.fontSize = 14.0f * fScale;

        _statsText.text = string.Format(Captions.Turkish, Captions.HeaderStatsFormat, Reader.PlayerName, Reader.TotalLevel, Reader.ActiveBranchCount);
        _statsText.color = pal.TextSecondary;
        _statsText.fontSize = 10.2f * fScale;

        _settingsToggleText.text = _settingsTabOpen ? Captions.SettingsButtonBack : Captions.SettingsButtonOpen;
        _settingsToggleText.color = _settingsTabOpen ? pal.GoldHighlight : pal.TextPrimary;
        _settingsToggleText.fontSize = 10.4f * fScale;
        _closeBtnText.color = pal.TextPrimary;
        _closeBtnText.fontSize = 10.4f * fScale;

        _tabTexts[0].text = string.Format(Captions.Turkish, Captions.TabAll, TotalBranches);
        _tabTexts[1].text = string.Format(Captions.Turkish, Captions.TabGather, 4);
        _tabTexts[2].text = string.Format(Captions.Turkish, Captions.TabCraft, 10);
        _tabTexts[3].text = string.Format(Captions.Turkish, Captions.TabWeapon, 15);
        _tabTexts[4].text = string.Format(Captions.Turkish, Captions.TabSpell, 6);
        _tabTexts[5].text = string.Format(Captions.Turkish, Captions.TabForm, 5);
        _tabTexts[6].text = string.Format(Captions.Turkish, Captions.TabPinned, cfg.PinnedBranches.Count);
        for (int i = 0; i < FilterTabCount; i++)
        {
            bool activeTab = _selectedTab == i;
            _tabUnderlines[i].gameObject.SetActive(activeTab);
            _tabUnderlines[i].color = pal.Accent;
            _tabTexts[i].color = activeTab ? pal.TextPrimary : pal.TextSecondary;
            _tabTexts[i].fontSize = 9.6f * fScale;
        }

        _activeOnlyText.text = cfg.ActiveOnlyFilter ? Captions.FilterActiveOnlyOn : Captions.FilterActiveOnlyOff;
        _activeOnlyText.color = cfg.ActiveOnlyFilter ? pal.GoldHighlight : pal.TextSecondary;
        _activeOnlyText.fontSize = 9.5f * fScale;

        _sortText.text = cfg.SortMode switch
        {
            1 => Captions.SortByCategory,
            2 => Captions.SortByName,
            _ => Captions.SortByLevel
        };
        _sortText.color = pal.TextSecondary;
        _sortText.fontSize = 9.5f * fScale;

        _leftPaneBg.color = pal.HeaderBg;
        PopulateBranchRows(pal, fScale);

        _detailRoot.gameObject.SetActive(!_settingsTabOpen);
        _settingsRoot.gameObject.SetActive(_settingsTabOpen);

        if (_settingsTabOpen)
            PopulateSettingsPane(pal, fScale);
        else
            PopulateSelectedDetailPane(pal, fScale);
    }

    private void PopulateBranchRows(ThemePalette pal, float fScale)
    {
        _filteredScratch.Clear();
        for (int i = 0; i < Taxonomy.All.Count; i++)
        {
            var st = Reader.GetState(Taxonomy.All[i].Key);
            if (Layout.Current.ActiveOnlyFilter && !st.HasAnyProgress)
                continue;

            bool tabMatch = _selectedTab switch
            {
                1 => st.Meta.Group == BranchGroup.Gather,
                2 => st.Meta.Group == BranchGroup.Craft,
                3 => st.Meta.Group == BranchGroup.Weapon,
                4 => st.Meta.Group == BranchGroup.Spell,
                5 => st.Meta.Group == BranchGroup.Form,
                6 => Layout.IsPinned(st.Meta.Key),
                _ => true
            };

            if (tabMatch)
                _filteredScratch.Add(st);
        }

        int sortMode = Layout.Current.SortMode;
        _filteredScratch.Sort((a, b) =>
        {
            if (sortMode == 0)
            {
                int cmpLvl = b.Level.CompareTo(a.Level);
                if (cmpLvl != 0) return cmpLvl;
                int cmpXp = b.CurrentXp.CompareTo(a.CurrentXp);
                if (cmpXp != 0) return cmpXp;
                return a.Meta.OrderIndex.CompareTo(b.Meta.OrderIndex);
            }

            if (sortMode == 2)
                return string.Compare(a.Meta.DisplayName, b.Meta.DisplayName, Captions.Turkish, CompareOptions.None);

            return a.Meta.OrderIndex.CompareTo(b.Meta.OrderIndex);
        });

        _emptyListLabel.gameObject.SetActive(_filteredScratch.Count == 0);
        _emptyListLabel.color = pal.TextMuted;

        for (int i = 0; i < TotalBranches; i++)
        {
            var w = _branchRows[i];
            if (i >= _filteredScratch.Count)
            {
                w.BoundKey = string.Empty;
                w.Card.gameObject.SetActive(false);
                continue;
            }

            var st = _filteredScratch[i];
            Color grpColor = Taxonomy.GetGroupColor(st.Meta.Group);
            bool pinned = Layout.IsPinned(st.Meta.Key);
            bool selected = string.Equals(_selectedBranchKey, st.Meta.Key, StringComparison.OrdinalIgnoreCase);

            w.BoundKey = st.Meta.Key;
            w.Card.gameObject.SetActive(true);
            w.Card.rectTransform.anchoredPosition = new Vector2(0f, -i * RowStep);
            w.Card.color = selected ? pal.CardSelectedBg : pal.CardBg;

            w.SelectAccent.color = selected
                ? Color.Lerp(grpColor, Color.white, 0.20f)
                : new Color(grpColor.r, grpColor.g, grpColor.b, 0.34f);

            w.PinBtnBg.color = pinned ? pal.CardSelectedBg : pal.BarTrackBg;
            w.PinPip.sprite = pinned ? Sprites.CircleSprite : Sprites.RingSprite;
            w.PinPip.rectTransform.sizeDelta = pinned ? new Vector2(8.5f, 8.5f) : new Vector2(11.5f, 11.5f);
            w.PinPip.color = pinned ? pal.GoldHighlight : new Color(pal.TextMuted.r, pal.TextMuted.g, pal.TextMuted.b, 0.48f);

            w.OrbWell.color = pal.BarTrackBg;
            w.RadialRing.color = new Color(grpColor.r, grpColor.g, grpColor.b, st.HasAnyProgress ? 0.92f : 0.20f);
            w.RadialRing.fillAmount = st.HasAnyProgress ? Mathf.Max(0.06f, st.FillRatio) : 1f;
            w.BranchIcon.sprite = Icons.GetBranchIcon(_clientWorld, st.Meta.Key, st.Meta.Group);
            w.BranchIcon.color = selected ? Color.white : new Color(0.92f, 0.92f, 0.94f, 0.88f);

            w.NameLabel.text = st.Meta.DisplayName;
            w.NameLabel.color = selected ? pal.GoldHighlight : pal.TextPrimary;
            w.NameLabel.fontSize = 11.2f * fScale;

            w.LevelPill.color = pal.BarTrackBg;
            w.LevelLabel.text = string.Format(Captions.Turkish, Captions.TrackerLevelFormat, st.Level);
            w.LevelLabel.color = st.Level > 0 ? pal.GoldHighlight : pal.TextMuted;
            w.LevelLabel.fontSize = 9.4f * fScale;

            w.XpTrack.color = pal.BarTrackBg;
            w.XpFill.color = Color.Lerp(grpColor, Color.white, 0.14f);
            w.XpFill.rectTransform.anchorMax = new Vector2(st.FillRatio, 1f);
        }

        _branchContent.sizeDelta = new Vector2(0f, Math.Max(100f, _filteredScratch.Count * RowStep + 4f));
    }

    private void PopulateSelectedDetailPane(ThemePalette pal, float fScale)
    {
        var st = Reader.GetState(_selectedBranchKey);
        Color grpColor = Taxonomy.GetGroupColor(st.Meta.Group);
        bool pinned = Layout.IsPinned(st.Meta.Key);

        _detailHeroCard.color = pal.HeaderBg;
        _detailHeroStripe.color = grpColor;
        _detailHeroRing.color = Color.Lerp(grpColor, Color.white, 0.15f);
        _detailHeroRing.fillAmount = _animatedHeroXp;
        _detailHeroIcon.sprite = Icons.GetBranchIcon(_clientWorld, st.Meta.Key, st.Meta.Group);
        _detailHeroIcon.color = new Color(1f, 1f, 1f, 0.98f);

        _detailCategoryBadge.text = Taxonomy.GetGroupBadgeText(st.Meta.Group);
        _detailCategoryBadge.color = grpColor;
        _detailCategoryBadge.fontSize = 9.2f * fScale;

        _detailBranchName.text = st.Meta.DisplayName;
        _detailBranchName.color = pal.TextPrimary;
        _detailBranchName.fontSize = 19.0f * fScale;

        _detailLevelBig.text = string.Format(Captions.Turkish, Captions.LevelBigFormat, st.Level);
        _detailLevelBig.color = st.Level > 0 ? pal.GoldHighlight : pal.TextMuted;
        _detailLevelBig.fontSize = 16.0f * fScale;

        _detailPinText.text = pinned ? Captions.PinActionRemove : Captions.PinActionAdd;
        _detailPinText.color = pinned ? pal.GoldHighlight : pal.TextPrimary;
        _detailPinText.fontSize = 9.8f * fScale;

        double remaining = Math.Max(0.0, st.NextXp - st.CurrentXp);
        _detailXpTrack.color = pal.BarTrackBg;
        _detailXpFill.color = Color.Lerp(grpColor, Color.white, 0.14f);
        _detailXpFill.rectTransform.anchorMax = new Vector2(_animatedHeroXp, 1f);
        _detailXpText.text = string.Format(Captions.Turkish, Captions.XpDetailFormat, st.CurrentXp, st.NextXp, st.FillRatio * 100f, remaining);
        _detailXpText.color = pal.TextSecondary;
        _detailXpText.fontSize = 9.5f * fScale;

        _subskillsHeader.color = pal.TextSecondary;
        _subskillsHeader.fontSize = 10.2f * fScale;

        int resetCost = Taxonomy.CalculateResetEssenceCost(st.Level);
        _detailResetText.text = st.Level > 0
            ? string.Format(Captions.Turkish, Captions.ResetBranchFormat, resetCost)
            : Captions.ResetBranchInactive;
        _detailResetText.color = st.Level > 0 ? pal.GoldHighlight : pal.TextMuted;
        _detailResetText.fontSize = 9.2f * fScale;

        for (int i = 0; i < 5; i++)
        {
            var sc = _subskillCards[i];
            var sm = st.Meta.Subskills[i];
            var sv = st.Subskills[i];
            bool active = sv.Value > 0.0001;
            bool focused = st.FocusedSlot == i;

            sc.Card.color = focused ? pal.CardSelectedBg : pal.CardBg;
            sc.LeftAccent.color = focused
                ? pal.GoldHighlight
                : (active ? grpColor : new Color(1f, 1f, 1f, 0.10f));

            sc.TitleLabel.text = $"{i + 1}.  {sm.Name}";
            sc.TitleLabel.color = focused ? pal.GoldHighlight : pal.TextPrimary;
            sc.TitleLabel.fontSize = 11.8f * fScale;

            sc.FocusText.text = focused ? Captions.FocusActionActive : Captions.FocusActionIdle;
            sc.FocusText.color = focused ? pal.GoldHighlight : pal.TextSecondary;
            sc.FocusText.fontSize = 9.0f * fScale;

            sc.LevelPill.color = pal.BarTrackBg;
            sc.LevelText.text = string.Format(Captions.Turkish, Captions.SubskillLevelBadge, sv.Level);
            sc.LevelText.color = sv.Level > 0 ? pal.GoldHighlight : pal.TextMuted;
            sc.LevelText.fontSize = 9.2f * fScale;

            sc.ValueText.text = active ? sm.FormatValue(sv.Value) : Captions.SubskillInactive;
            sc.ValueText.color = active ? Color.Lerp(grpColor, Color.white, 0.18f) : pal.TextMuted;
            sc.ValueText.fontSize = 11.4f * fScale;

            sc.DescText.text = sm.Description;
            sc.DescText.color = pal.TextSecondary;
            sc.DescText.fontSize = 9.6f * fScale;

            float capRatio = sm.MaxCap > 0.001 ? Mathf.Clamp01((float)(sv.Value / sm.MaxCap)) : 0f;
            sc.CapTrack.color = pal.BarTrackBg;
            sc.CapFill.color = Color.Lerp(grpColor, Color.white, 0.12f);
            sc.CapFill.rectTransform.anchorMax = new Vector2(capRatio, 1f);

            sc.MetaFooter.text = sm.FormatStepAndCap();
            sc.MetaFooter.color = pal.TextMuted;
            sc.MetaFooter.fontSize = 8.8f * fScale;
        }
    }

    private void PopulateSettingsPane(ThemePalette pal, float fScale)
    {
        var cfg = Layout.Current;

        _settingsCard.color = pal.HeaderBg;
        _settingsTitle.color = pal.TextPrimary;
        _settingsTitle.fontSize = 13.0f * fScale;
        _settingsSub.color = pal.TextSecondary;
        _settingsSub.fontSize = 9.6f * fScale;

        _hotkeyLabel.color = pal.TextPrimary;
        _hotkeyLabel.fontSize = 10.8f * fScale;
        _hotkeyBtnText.text = Pointer.IsListeningForKey
            ? Captions.HotkeyListening
            : string.Format(Captions.Turkish, Captions.HotkeyBindFormat, cfg.ToggleKeyName);
        _hotkeyBtnText.color = Pointer.IsListeningForKey ? pal.TextPrimary : pal.GoldHighlight;
        _hotkeyBtnText.fontSize = 10.2f * fScale;

        _themeLabel.color = pal.TextPrimary;
        _themeLabel.fontSize = 10.8f * fScale;
        for (int i = 0; i < 4; i++)
        {
            _themeBtnTexts[i].color = cfg.Theme == i ? pal.GoldHighlight : pal.TextSecondary;
            _themeBtnTexts[i].fontSize = 9.8f * fScale;
        }

        RefreshSliderVisual(_uiScaleSlider, pal, fScale, string.Format(global::AdvancedLevelHUD.Locale.Culture, global::AdvancedLevelHUD.Locale.Get("%{0}"), (object)((int)Math.Round(cfg.UiScale * 100f))));
        RefreshSliderVisual(_fontScaleSlider, pal, fScale, string.Format(global::AdvancedLevelHUD.Locale.Culture, global::AdvancedLevelHUD.Locale.Get("%{0}"), (object)((int)Math.Round(cfg.FontScale * 100f))));
        RefreshSliderVisual(_panelOpacitySlider, pal, fScale, string.Format(global::AdvancedLevelHUD.Locale.Culture, global::AdvancedLevelHUD.Locale.Get("%{0}"), (object)((int)Math.Round(cfg.PanelOpacity * 100f))));
        RefreshSliderVisual(_trackerOpacitySlider, pal, fScale, string.Format(global::AdvancedLevelHUD.Locale.Culture, global::AdvancedLevelHUD.Locale.Get("%{0}"), (object)((int)Math.Round(cfg.TrackerOpacity * 100f))));

        _trackerSectionTitle.color = pal.GoldHighlight;
        _trackerSectionTitle.fontSize = 10.4f * fScale;

        RefreshToggleVisual(_toggleTrackerVisible, pal, fScale, cfg.ShowMiniTracker);
        RefreshToggleVisual(_toggleAutoRecent, pal, fScale, cfg.AutoTrackRecentBranch);
        RefreshToggleVisual(_toggleTrackerSkills, pal, fScale, cfg.ShowTrackerSubskills);

        _trackerRowsTitle.color = pal.TextPrimary;
        _trackerRowsTitle.fontSize = 10.6f * fScale;
        _rowsMinusTxt.color = pal.TextPrimary;
        _rowsPlusTxt.color = pal.TextPrimary;
        _rowsCountTxt.text = cfg.MaxTrackerRows.ToString(Captions.Turkish);
        _rowsCountTxt.color = pal.GoldHighlight;
        _rowsCountTxt.fontSize = 11.2f * fScale;

        _resetPosTxt.color = pal.TextPrimary;
        _resetPosTxt.fontSize = 10.2f * fScale;
        _resetAllTxt.color = pal.TextSecondary;
        _resetAllTxt.fontSize = 10.2f * fScale;
    }

    private static void RefreshSliderVisual(SettingSliderWidget sw, ThemePalette pal, float fScale, string valStr)
    {
        sw.Title.color = pal.TextPrimary;
        sw.Title.fontSize = 10.4f * fScale;
        sw.ValueText.text = valStr;
        sw.ValueText.color = pal.GoldHighlight;
        sw.ValueText.fontSize = 10.4f * fScale;
        sw.Track.color = pal.BarTrackBg;
        sw.Fill.color = pal.Accent;
    }

    private static void RefreshToggleVisual(SettingToggleWidget tw, ThemePalette pal, float fScale, bool state)
    {
        tw.Title.color = pal.TextPrimary;
        tw.Title.fontSize = 10.4f * fScale;
        tw.PillText.text = state ? Captions.StateEnabled : Captions.StateDisabled;
        tw.PillText.color = state ? pal.TextPrimary : pal.TextMuted;
        tw.PillText.fontSize = 9.8f * fScale;
    }
}

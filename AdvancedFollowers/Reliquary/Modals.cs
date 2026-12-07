using System;
using System.Text;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using AdvancedFollowers.Tuning;
using Unity.Entities;
using UnityEngine;

namespace AdvancedFollowers.Reliquary;

public sealed partial class Grimoire
{
    // INTERACTIONS
    private void StartInlineRename()
    {
        var snap = Vault.ClientSnapshot;
        if (_clientWorld == null || snap.SelectedSlotIndex < 0 || snap.SelectedSlotIndex >= snap.Spirits.Count)
            return;

        int slotNumber = snap.SelectedSlotIndex + 1;
        string current = snap.Spirits[snap.SelectedSlotIndex].DisplayName;
        Keybinds.BeginRenameInput(
            current,
            committed =>
            {
                if (_clientWorld != null && !string.IsNullOrWhiteSpace(committed))
                    Keybinds.SendServerAction(_clientWorld, $"rename {slotNumber} {committed}");
            },
            () => { });
    }

    private void OnFuseCandidateClicked(int buttonIndex)
    {
        var snap = Vault.ClientSnapshot;
        int sacSlotNum = _fuseCandidateSlotNumbers[buttonIndex];
        if (_clientWorld == null || sacSlotNum <= 0 || snap.SelectedSlotIndex < 0 || snap.SelectedSlotIndex >= snap.Spirits.Count)
            return;

        int dstSlotNum = snap.SelectedSlotIndex + 1;
        _fuseMenuOpen = false;
        Keybinds.SendServerAction(_clientWorld, $"fuse {dstSlotNum} {sacSlotNum}");
    }

    private void OnDeleteSpiritClicked()
    {
        var snap = Vault.ClientSnapshot;
        if (_clientWorld == null || snap.SelectedSlotIndex < 0 || snap.SelectedSlotIndex >= snap.Spirits.Count)
            return;

        int slotNum = snap.SelectedSlotIndex + 1;
        float now = Time.realtimeSinceStartup;
        if (_deleteConfirmSlot == slotNum && now <= _deleteConfirmExpire)
        {
            _deleteConfirmSlot = -1;
            Keybinds.SendServerAction(_clientWorld, $"delete {slotNum}");
            return;
        }

        _deleteConfirmSlot = slotNum;
        _deleteConfirmExpire = now + 3.5f;
    }

    public void Toggle()
    {
        if (_isOpen) Close();
        else Open();
    }

    public void Open()
    {
        _isOpen = true;
        _openAnim = 0f;
        _windowGo.SetActive(true);
        if (_clientWorld != null)
            Keybinds.SendServerAction(_clientWorld, "sync");
    }

    public void Close()
    {
        _isOpen = false;
        _openAnim = 0f;
        _fuseMenuOpen = false;
        _deleteConfirmSlot = -1;
        Keybinds.CancelRenameInput();
        _windowGo.SetActive(false);
    }

    // REFRESH
    public void Refresh(bool inWorld, World? clientWorld)
    {
        _clientWorld = clientWorld;
        if (!inWorld)
        {
            if (_isOpen)
                Close();
            return;
        }

        if (!_isOpen)
            return;

        if (_openAnim < 1f)
        {
            _openAnim = Mathf.MoveTowards(_openAnim, 1f, Time.unscaledDeltaTime * 7.2f);
            float ease = 1f - Mathf.Pow(1f - _openAnim, 3f);
            _windowCanvasGroup.alpha = ease;
            _windowRect.localScale = Vector3.one * Mathf.Lerp(0.965f, 1f, ease);
        }
        else
        {
            _windowCanvasGroup.alpha = 1f;
            _windowRect.localScale = Vector3.one;
        }

        Artistry.ApplySprite(_bodyChamberBg, Host.GetWindowFrameSprite());
        _headerCrestImg.sprite = Host.GetBloodCrestSprite();
        _headerCrestImg.color = Host.HasNativeAssets ? new Color(1f, 0.88f, 0.88f, 0.96f) : Artistry.CrimsonTrim;
        _detailHeroSeal.sprite = Host.GetArcaneCircleSprite();

        var snap = Vault.ClientSnapshot;
        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        string baseSub = string.Format(Phrases.Turkish, Phrases.PanelSubtitle, snap.Spirits.Count, snap.MaxPoolSize, snap.Synergies.Count);
        string capBadge = Filters.BuildCompactBadge(snap.CaptureFilter ?? new SpiritCaptureSettings());
        _subtitleLabel.text = string.IsNullOrEmpty(capBadge) ? baseSub : $"{baseSub}  ·  <color=#f2d184>{capBadge}</color>";
        _sealStatusLabel.text = string.Format(Phrases.Turkish, Phrases.HeaderShardsAndCastle, snap.AncientShards, Duties.ShardsRequiredForEvolution, snap.TotalCastleSpeedBonusPct);
        _sealStatusLabel.color = snap.AncientShards >= Duties.ShardsRequiredForEvolution ? Artistry.TextRoyalGold : Artistry.TextSoulCyan;

        _rosterTabRoot.SetActive(_activeTab == 0);
        _wardrobe.RootObject.SetActive(_activeTab == 1);
        _settingsTabRoot.SetActive(_activeTab == 2);
        _tabRosterBtn.color = _activeTab == 0 ? Artistry.EmeraldButton : Artistry.SlateButton;
        _tabInventoryBtn.color = _activeTab == 1 ? Artistry.EmeraldButton : Artistry.SlateButton;
        _tabSettingsBtn.color = _activeTab == 2 ? Artistry.EmeraldButton : Artistry.SlateButton;

        if (_activeTab == 2)
        {
            RefreshPreferencesTab(snap);
            return;
        }

        if (_activeTab == 1)
        {
            _wardrobe.Refresh(snap, clientWorld);
            return;
        }

        RefreshRosterAndSynergies(snap, clientWorld, nowMs);
        RefreshSelectedInspector(snap, clientWorld, nowMs);
    }

    private void RefreshRosterAndSynergies(HudSnapshotDocument snap, World? clientWorld, long nowMs)
    {
        for (int i = 0; i < 5; i++)
        {
            var r = _rows[i];
            if (i >= snap.Spirits.Count)
            {
                r.CardBorder.color = Artistry.BorderMuted;
                r.PortraitFrame.color = Artistry.BorderMuted;
                r.PortraitImg.gameObject.SetActive(false);
                r.EmblemBg.gameObject.SetActive(true);
                r.EmblemBg.color = Artistry.SurfaceSlot;
                r.EmblemTxt.text = (i + 1).ToString();
                r.NameTxt.text = string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("Yuva #{0} - {1}"), (object)(i + 1), (object)(Phrases.EmptySlotLabel));
                r.NameTxt.color = Artistry.TextSoft;
                r.SubTxt.text = global::AdvancedFollowers.Locale.Get("Yaratık avlayarak ruh mühürle");
                r.RightTagTxt.text = string.Empty;
                r.XpFill.anchorMax = new Vector2(0f, 1f);
                continue;
            }

            var sp = snap.Spirits[i];
            bool selected = i == snap.SelectedSlotIndex;
            r.CardBorder.color = sp.IsActive ? Artistry.GlowActive : (selected ? Artistry.BorderSelected : Artistry.BorderMuted);
            r.PortraitFrame.color = sp.IsShiny ? Artistry.GlowShiny : (selected ? Artistry.BorderSelected : Artistry.BorderMuted);

            var spr = Artistry.ResolvePortraitSprite(clientWorld, sp.PrefabGuid);
            if (Artistry.IsUnityAlive(spr))
            {
                r.PortraitImg.sprite = spr;
                r.PortraitImg.gameObject.SetActive(true);
                r.EmblemBg.gameObject.SetActive(false);
            }
            else
            {
                r.PortraitImg.gameObject.SetActive(false);
                r.EmblemBg.gameObject.SetActive(true);
                Color c = Artistry.GetArchetypeTint(sp.Archetype, sp.IsVBlood);
                r.EmblemBg.color = new Color(c.r * 0.36f, c.g * 0.28f, c.b * 0.34f, 0.96f);
                r.EmblemTxt.text = Nomenclature.BuildInitials(sp.DisplayName);
            }

            int maxLv = Math.Max(1, snap.MaxSpiritLevel);
            bool isMaxLv = sp.Level >= maxLv;
            string stars = FormatPrestigeRoman(sp.PrestigeStars);
            r.NameTxt.text = $"#{sp.SlotNumber} {(sp.IsShiny ? global::AdvancedFollowers.Locale.Get("[Kadim] ") : string.Empty)}{sp.DisplayName}{stars}";
            r.NameTxt.color = selected ? Artistry.TextRoyalGold : Artistry.TextBright;
            r.SubTxt.text = isMaxLv
                ? string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("Sv.{0}/{1}  ·  {2}  ·  AZAMİ"), (object)(sp.Level), (object)(maxLv), (object)(sp.ArchetypeName))
                : string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("Sv.{0}/{1}  ·  {2}  ·  {3:0}/{4:0} XP"), (object)(sp.Level), (object)(maxLv), (object)(sp.ArchetypeName), (object)(sp.CurrentXp), (object)(sp.RequiredXp));

            float xpRatio = isMaxLv ? 1f : (sp.RequiredXp > 0.5 ? Mathf.Clamp01((float)(sp.CurrentXp / sp.RequiredXp)) : 0f);
            r.XpFill.anchorMax = new Vector2(xpRatio, 1f);

            int cd = sp.ReviveAvailableUnixMs > nowMs ? (int)Math.Ceiling((sp.ReviveAvailableUnixMs - nowMs) / 1000.0) : 0;
            if (sp.IsActive) { r.RightTagTxt.text = global::AdvancedFollowers.Locale.Get("AKTİF"); r.RightTagTxt.color = Artistry.TextDanger; }
            else if (cd > 0) { r.RightTagTxt.text = string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("{0} sn"), (object)(cd)); r.RightTagTxt.color = Artistry.TextDanger; }
            else if (sp.Duty == SpiritDutyKind.CastleWork) { r.RightTagTxt.text = string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("KALE +%{0:0.#}"), (object)(sp.CastleSpeedBonusPct)); r.RightTagTxt.color = Artistry.TextRoyalGold; }
            else if (sp.Duty != SpiritDutyKind.None) { r.RightTagTxt.text = string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("{0} %{1}"), (object)(sp.DutyShortTag), (object)(sp.DutyProgressPct)); r.RightTagTxt.color = Artistry.TextSoulCyan; }
            else if (sp.IsLocked) { r.RightTagTxt.text = global::AdvancedFollowers.Locale.Get("MÜHÜRLÜ"); r.RightTagTxt.color = Artistry.TextRoyalGold; }
            else r.RightTagTxt.text = string.Empty;
        }

        if (snap.Synergies.Count == 0)
        {
            _synergyBodyTxt.text = Phrases.NoActiveSynergy;
            _synergyBodyTxt.color = Artistry.TextSoft;
        }
        else
        {
            var sb = new StringBuilder(220);
            for (int i = 0; i < snap.Synergies.Count; i++)
                sb.Append("· <color=#e4c37a>").Append(snap.Synergies[i].Name).Append(":</color> ").Append(snap.Synergies[i].Summary).Append('\n');
            _synergyBodyTxt.text = sb.ToString().TrimEnd();
            _synergyBodyTxt.color = Artistry.TextBright;
        }
    }

    private void RefreshSelectedInspector(HudSnapshotDocument snap, World? clientWorld, long nowMs)
    {
        if (snap.Spirits.Count == 0 || snap.SelectedSlotIndex < 0 || snap.SelectedSlotIndex >= snap.Spirits.Count)
        {
            _emptyDetailHint.SetActive(true);
            _detailContentRoot.SetActive(false);
            return;
        }

        _emptyDetailHint.SetActive(false);
        _detailContentRoot.SetActive(true);

        var sp = snap.Spirits[snap.SelectedSlotIndex];
        var spr = Artistry.ResolvePortraitSprite(clientWorld, sp.PrefabGuid);
        if (Artistry.IsUnityAlive(spr))
        {
            _detailPortrait.sprite = spr;
            _detailPortrait.gameObject.SetActive(true);
            _detailEmblemBg.gameObject.SetActive(false);
        }
        else
        {
            _detailPortrait.gameObject.SetActive(false);
            _detailEmblemBg.gameObject.SetActive(true);
            _detailEmblemTxt.text = Nomenclature.BuildInitials(sp.DisplayName);
        }

        int maxLv = Math.Max(1, snap.MaxSpiritLevel);
        bool isMaxLv = sp.Level >= maxLv;
        string stars = FormatPrestigeRoman(sp.PrestigeStars);
        _detailTitleTxt.text = $"{(sp.IsShiny ? global::AdvancedFollowers.Locale.Get("[Kadim] ") : string.Empty)}{sp.DisplayName}{stars}";
        _detailMetaTxt.text = isMaxLv
            ? string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("Yuva #{0}   ·   {1}   ·   Sv.{2}/{3} (AZAMİ SEVİYE)"), (object)(sp.SlotNumber), (object)(sp.ArchetypeName), (object)(sp.Level), (object)(maxLv))
            : string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("Yuva #{0}   ·   {1}   ·   Sv.{2}/{3} ({4:0} / {5:0} XP)"), (object)(sp.SlotNumber), (object)(sp.ArchetypeName), (object)(sp.Level), (object)(maxLv), (object)(sp.CurrentXp), (object)(sp.RequiredXp));
        float heroXpRatio = isMaxLv ? 1f : (sp.RequiredXp > 0.5 ? Mathf.Clamp01((float)(sp.CurrentXp / sp.RequiredXp)) : 0f);
        _detailXpFill.anchorMax = new Vector2(heroXpRatio, 1f);

        _renameBannerTxt.text = Keybinds.IsTypingName
            ? string.Format(Phrases.Turkish, Phrases.RenameTypingHint, Keybinds.TypingBuffer)
            : (!string.IsNullOrEmpty(snap.FocusTargetName) && sp.IsActive ? string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("Odak Hedef: {0}"), (object)(snap.FocusTargetName)) : string.Empty);

        int reviveCd = sp.ReviveAvailableUnixMs > nowMs
            ? (int)Math.Ceiling((sp.ReviveAvailableUnixMs - nowMs) / 1000.0)
            : 0;
        string baseAction = sp.IsActive ? Phrases.BtnDismiss : Phrases.BtnSummon;
        _btnSummonDetailTxt.text = !sp.IsActive && reviveCd > 0 ? $"{baseAction} ({Formulas.FormatCooldownCompact(reviveCd)})" : baseAction;
        _btnSummonDetailBg.color = !sp.IsActive && reviveCd > 0 ? Artistry.SlateButton : Artistry.EmeraldButton;
        if (!sp.IsActive && sp.Duty != SpiritDutyKind.None)
        {
            _btnSummonDetailTxt.text = Locale.Get("Görevde");
            _btnSummonDetailBg.color = Artistry.SlateButton;
        }

        _btnLockDetailTxt.text = sp.IsLocked ? Phrases.BtnUnlock : Phrases.BtnLock;
        _btnQuickInvTxt.text = string.Format(Phrases.Turkish, Phrases.BtnOpenInventory, sp.Equipment.Count);

        for (int s = 0; s < 3; s++)
            _stancePillBgs[s].color = (int)snap.Stance == s ? Artistry.EmeraldButton : Artistry.SlateButton;

        var dutySpr = !sp.IsActive ? Host.GetDutySprite(clientWorld, sp.Duty) : null;
        _btnDutyIcon.gameObject.SetActive(Artistry.IsUnityAlive(dutySpr));
        if (Artistry.IsUnityAlive(dutySpr)) _btnDutyIcon.sprite = dutySpr!;
        _btnDutyTxt.rectTransform.offsetMin = Artistry.IsUnityAlive(dutySpr) ? new Vector2(28f, 0f) : Vector2.zero;

        if (sp.IsActive)
        {
            _btnDutyBg.color = Artistry.SlateButton;
            _btnDutyTxt.text = Phrases.DutyActiveCombat;
        }
        else if (sp.Duty == SpiritDutyKind.CastleWork)
        {
            _btnDutyBg.color = Artistry.GoldButton;
            _btnDutyTxt.text = string.Format(Phrases.Turkish, Phrases.BtnDutyCastleFormat, sp.CastleSpeedBonusPct);
        }
        else if (sp.Duty != SpiritDutyKind.None)
        {
            _btnDutyBg.color = Artistry.EmeraldButton;
            _btnDutyTxt.text = string.Format(Phrases.Turkish, Phrases.BtnDutyExpFormat, sp.DutyLabel, sp.DutyProgressPct);
        }
        else
        {
            _btnDutyBg.color = Artistry.SlateButton;
            _btnDutyTxt.text = Phrases.BtnDutyIdleFormat;
        }

        bool canEvolve = snap.AncientShards >= Duties.ShardsRequiredForEvolution;
        _btnEvolveBg.color = canEvolve ? Artistry.GoldButton : Artistry.SlateButton;
        _btnEvolveTxt.text = string.Format(
            Phrases.Turkish,
            sp.IsShiny ? Phrases.BtnEmpowerShiny : Phrases.BtnEvolveToShiny,
            snap.AncientShards,
            Duties.ShardsRequiredForEvolution);

        var g = sp.Gear;
        float[] vals = { g.AttackPercent, g.DefensePercent, g.AttackSpeedPercent, g.CritChancePercent, g.HealthPercent };
        float[] caps = { 22f, 25f, 20f, 18f, 28f };
        for (int i = 0; i < 5; i++)
        {
            _statRows[i].ValueLabel.text = i == 4
                ? string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("+%{0} · +%{1}"), (object)(g.HealthPercent.ToString("0.#", Phrases.Turkish)), (object)(g.LifeLeechPercent.ToString("0.#", Phrases.Turkish)))
                : string.Format(global::AdvancedFollowers.Locale.Culture, global::AdvancedFollowers.Locale.Get("+%{0}"), (object)(vals[i].ToString("0.#", Phrases.Turkish)));
            float barRatio = Mathf.Clamp01(vals[i] / caps[i]);
            _statRows[i].Fill.anchorMax = new Vector2(vals[i] > 0.05f ? Mathf.Max(0.03f, barRatio) : 0f, 1f);
        }

        _gearEffectsTxt.text = string.IsNullOrWhiteSpace(g.EffectsSummary) ? Phrases.GearEffectsNone : g.EffectsSummary;

        var bSb = new StringBuilder(260);
        for (int b = 0; b < sp.Blessings.Count; b++)
            bSb.Append("· <color=#e4c37a>").Append(sp.Blessings[b].Title).Append(":</color> ").Append(sp.Blessings[b].Summary).Append('\n');
        _blessingsBodyTxt.text = bSb.ToString().TrimEnd();

        bool canPrestige = sp.Level >= snap.PrestigeMinLevel && sp.PrestigeStars < Formulas.MaxPrestigeStars;
        _btnPrestigeBg.color = canPrestige ? Artistry.GoldButton : Artistry.SlateButton;
        _btnPrestigeTxt.text = string.Format(Phrases.Turkish, Phrases.BtnPrestige, snap.PrestigeMinLevel);

        bool awaitingConfirm = _deleteConfirmSlot == sp.SlotNumber && Time.realtimeSinceStartup <= _deleteConfirmExpire;
        _btnDeleteTxt.text = awaitingConfirm ? Phrases.BtnDeleteConfirm : Phrases.BtnDelete;
        _btnDeleteBg.color = sp.IsLocked ? Artistry.SlateButton : Artistry.CrimsonButton;

        if (isMaxLv) _fuseMenuOpen = false;
        _fusePickerRoot.SetActive(_fuseMenuOpen);
        if (_fuseMenuOpen)
        {
            int count = 0;
            for (int i = 0; i < snap.Spirits.Count && count < 4; i++)
            {
                if (i == snap.SelectedSlotIndex || snap.Spirits[i].IsLocked)
                    continue;

                _fuseCandidateSlotNumbers[count] = snap.Spirits[i].SlotNumber;
                _fuseCandidateLabels[count].text = $"#{snap.Spirits[i].SlotNumber} {TruncateShort(snap.Spirits[i].DisplayName, 8)} (+{snap.Spirits[i].FusionGrantPreviewXp:0})";
                _fuseCandidateBtns[count].SetActive(true);
                count++;
            }

            for (int rest = count; rest < 4; rest++)
            {
                _fuseCandidateSlotNumbers[rest] = 0;
                _fuseCandidateBtns[rest].SetActive(false);
            }

            _fuseEmptyLabel.gameObject.SetActive(count == 0);
        }
    }

    private static string FormatPrestigeRoman(int stars) => stars switch
    {
        1 => " [I]", 2 => " [II]", 3 => " [III]", 4 => " [IV]", >= 5 => " [V]", _ => string.Empty
    };

    private static string TruncateShort(string s, int max) => string.IsNullOrEmpty(s) || s.Length <= max ? s : s[..(max - 1)] + "..";
}

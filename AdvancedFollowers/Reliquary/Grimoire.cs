using System;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using TMPro;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedFollowers.Reliquary;

public sealed partial class Grimoire
{
    // ROSTER_ROW_WIDGET
    private sealed class RosterRow
    {
        public Image CardBorder = null!;
        public Image CardBg = null!;
        public Image PortraitFrame = null!;
        public Image PortraitImg = null!;
        public Image EmblemBg = null!;
        public TextMeshProUGUI EmblemTxt = null!;
        public TextMeshProUGUI NameTxt = null!;
        public TextMeshProUGUI SubTxt = null!;
        public TextMeshProUGUI RightTagTxt = null!;
        public RectTransform XpFill = null!;
    }

    private sealed class StatBarRow
    {
        public TextMeshProUGUI NameLabel = null!;
        public TextMeshProUGUI ValueLabel = null!;
        public RectTransform Fill = null!;
    }

    // FIELDS
    private readonly GameObject _windowGo;
    private readonly RectTransform _windowRect;
    private readonly TextMeshProUGUI _subtitleLabel;
    private readonly TextMeshProUGUI _sealStatusLabel;

    private readonly GameObject _rosterTabRoot;
    private readonly Wardrobe _wardrobe;
    private readonly GameObject _settingsTabRoot;
    private readonly Image _tabRosterBtn;
    private readonly Image _tabInventoryBtn;
    private readonly Image _tabSettingsBtn;
    private readonly TextMeshProUGUI _btnQuickInvTxt;

    private readonly RosterRow[] _rows = new RosterRow[5];
    private readonly TextMeshProUGUI _synergyBodyTxt;

    private readonly GameObject _emptyDetailHint;
    private readonly GameObject _detailContentRoot;
    private readonly Image _detailPortrait;
    private readonly Image _detailEmblemBg;
    private readonly TextMeshProUGUI _detailEmblemTxt;
    private readonly TextMeshProUGUI _detailTitleTxt;
    private readonly TextMeshProUGUI _detailMetaTxt;
    private readonly RectTransform _detailXpFill;
    private readonly TextMeshProUGUI _renameBannerTxt;

    private readonly Image _btnSummonDetailBg;
    private readonly TextMeshProUGUI _btnSummonDetailTxt;
    private readonly TextMeshProUGUI _btnLockDetailTxt;
    private readonly Image[] _stancePillBgs = new Image[3];
    private readonly Image _btnDutyBg;
    private readonly TextMeshProUGUI _btnDutyTxt;
    private readonly Image _btnEvolveBg;
    private readonly TextMeshProUGUI _btnEvolveTxt;

    private readonly StatBarRow[] _statRows = new StatBarRow[5];
    private readonly TextMeshProUGUI _gearEffectsTxt;
    private readonly TextMeshProUGUI _blessingsBodyTxt;

    private readonly GameObject _fusePickerRoot;
    private readonly GameObject[] _fuseCandidateBtns = new GameObject[4];
    private readonly TextMeshProUGUI[] _fuseCandidateLabels = new TextMeshProUGUI[4];
    private readonly int[] _fuseCandidateSlotNumbers = new int[4];
    private readonly TextMeshProUGUI _fuseEmptyLabel;

    private readonly Image _btnPrestigeBg;
    private readonly TextMeshProUGUI _btnPrestigeTxt;
    private readonly Image _btnDeleteBg;
    private readonly TextMeshProUGUI _btnDeleteTxt;

    private readonly TextMeshProUGUI _scaleValTxt;
    private readonly TextMeshProUGUI _opacityValTxt;
    private readonly TextMeshProUGUI _orientationValTxt;
    private readonly TextMeshProUGUI _showHintsValTxt;
    private readonly TextMeshProUGUI _rebindSummonTxt;
    private readonly TextMeshProUGUI _rebindStanceTxt;
    private readonly TextMeshProUGUI _rebindFocusTxt;
    private readonly TextMeshProUGUI _rebindPanelTxt;

    private readonly Hotbar _hotbarRef;
    private readonly CanvasGroup _windowCanvasGroup;
    private readonly Image _bodyChamberBg;
    private readonly Image _headerCrestImg;
    private readonly Image _detailHeroSeal;
    private readonly Image _btnDutyIcon;
    private World? _clientWorld;
    private bool _isOpen;
    private float _openAnim;
    private int _activeTab;
    private bool _fuseMenuOpen;
    private int _deleteConfirmSlot = -1;
    private float _deleteConfirmExpire;
    private int _activeRebindTarget;

    public bool IsOpen => _isOpen;

    // CONSTRUCTION
    public Grimoire(Transform canvasTransform, Hotbar hotbar)
    {
        _hotbarRef = hotbar;

        var outerRim = Artistry.CreatePanel(
            "AF_ObsidianSanctuary",
            canvasTransform,
            Artistry.FrameSprite,
            Artistry.BorderBrass,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, 10f),
            new Vector2(960f, 580f));
        _windowRect = outerRim.rectTransform;
        _windowGo = outerRim.gameObject;
        _windowCanvasGroup = _windowGo.AddComponent<CanvasGroup>();
        _windowCanvasGroup.alpha = 1f;

        var ambientShadow = Artistry.CreatePanel(
            "AmbientShadow",
            _windowRect,
            Artistry.GlowSprite,
            new Color(0f, 0f, 0f, 0.48f),
            Vector2.zero,
            Vector2.one,
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, -4f),
            new Vector2(36f, 36f));
        ambientShadow.transform.SetAsFirstSibling();

        _bodyChamberBg = Artistry.CreatePanel(
            "SanctuarySlate",
            _windowRect,
            Artistry.FrameSprite,
            Artistry.SurfaceDeep(0.97f),
            Vector2.zero,
            Vector2.one,
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(-2f, -2f));

        Artistry.CreatePanel(
            "TopHorizonRule",
            _bodyChamberBg.transform,
            Artistry.PillSprite,
            Artistry.CrimsonTrim,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -1f),
            new Vector2(-24f, 2f));

        var header = Artistry.CreatePanel(
            "CommandHeader",
            _windowRect,
            Artistry.InnerSprite,
            Artistry.SurfaceAltar,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -6f),
            new Vector2(-14f, 50f));
        Artistry.CreatePanel(
            "HeaderDivider",
            header.transform,
            Artistry.SolidSprite,
            Artistry.BorderMuted,
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0.5f, 0f),
            Vector2.zero,
            new Vector2(-12f, 1f));
        Keybinds.RegisterDrag(header.rectTransform, _windowRect, () => _isOpen, _ => { });

        var crestOrb = Artistry.CreatePanel(
            "CrestOrb",
            header.transform,
            Artistry.CircleSprite,
            Artistry.BarTrack,
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f),
            new Vector2(12f, 0f),
            new Vector2(32f, 32f));

        _headerCrestImg = Artistry.CreatePanel(
            "CrestIcon",
            crestOrb.transform,
            Artistry.CircleSprite,
            Artistry.CrimsonTrim,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(19f, 19f));
        _headerCrestImg.type = Image.Type.Simple;
        _headerCrestImg.preserveAspect = true;

        var title = Artistry.CreateLabel("Title", header.transform, Phrases.PanelTitle, 15.0f, Artistry.TextBright, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        title.rectTransform.anchorMin = new Vector2(0f, 1f); title.rectTransform.anchorMax = new Vector2(0.35f, 1f); title.rectTransform.pivot = new Vector2(0f, 1f);
        title.rectTransform.anchoredPosition = new Vector2(52f, -5f); title.rectTransform.sizeDelta = new Vector2(0f, 20f);

        _subtitleLabel = Artistry.CreateLabel("Sub", header.transform, string.Empty, 10.2f, Artistry.TextSoft, TextAlignmentOptions.MidlineLeft);
        _subtitleLabel.rectTransform.anchorMin = new Vector2(0f, 0f); _subtitleLabel.rectTransform.anchorMax = new Vector2(0.35f, 0f); _subtitleLabel.rectTransform.pivot = new Vector2(0f, 0f);
        _subtitleLabel.rectTransform.anchoredPosition = new Vector2(52f, 5f); _subtitleLabel.rectTransform.sizeDelta = new Vector2(0f, 17f);

        var sealBadge = Artistry.CreatePanel(
            "SealPill",
            header.transform,
            Artistry.PillSprite,
            Artistry.BarTrack,
            new Vector2(0.43f, 0.5f),
            new Vector2(0.43f, 0.5f),
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(226f, 26f));
        _sealStatusLabel = Artistry.CreateLabel("SealTxt", sealBadge.transform, Phrases.HeaderSealReady, 9.8f, Artistry.TextSoulCyan, TextAlignmentOptions.Center, FontStyles.Bold);

        _tabRosterBtn = BuildHeaderButton(header.transform, Phrases.TabRoster, new Vector2(-328f, 0f), 122f, () => { _activeTab = 0; });
        _tabInventoryBtn = BuildHeaderButton(header.transform, Phrases.TabInventory, new Vector2(-192f, 0f), 130f, () =>
        {
            _activeTab = 1;
            var w = _clientWorld;
            if (w != null) Keybinds.SendServerAction(w, "sync");
        });
        _tabSettingsBtn = BuildHeaderButton(header.transform, Phrases.TabSettings, new Vector2(-90f, 0f), 96f, () => { _activeTab = 2; });
        BuildHeaderButton(header.transform, "X " + Phrases.BtnClose, new Vector2(-10f, 0f), 74f, Close, true);

        _rosterTabRoot = new GameObject("RosterTab");
        _rosterTabRoot.transform.SetParent(_windowRect, false);
        var rtRoster = _rosterTabRoot.AddComponent<RectTransform>();
        rtRoster.anchorMin = Vector2.zero; rtRoster.anchorMax = Vector2.one;
        rtRoster.offsetMin = new Vector2(12f, 12f); rtRoster.offsetMax = new Vector2(-12f, -62f);

        _wardrobe = new Wardrobe(_windowRect, () => _isOpen && _activeTab == 1);
        _wardrobe.RootObject.SetActive(false);

        _settingsTabRoot = new GameObject("SettingsTab");
        _settingsTabRoot.transform.SetParent(_windowRect, false);
        var rtSet = _settingsTabRoot.AddComponent<RectTransform>();
        rtSet.anchorMin = Vector2.zero; rtSet.anchorMax = Vector2.one;
        rtSet.offsetMin = new Vector2(14f, 14f); rtSet.offsetMax = new Vector2(-14f, -62f);

        BuildLeftRosterColumn(rtRoster, out _synergyBodyTxt);
        BuildRightInspectorColumn(
            rtRoster, out _emptyDetailHint, out _detailContentRoot, out _detailHeroSeal, out _detailPortrait, out _detailEmblemBg,
            out _detailEmblemTxt, out _detailTitleTxt, out _detailMetaTxt, out _detailXpFill, out _renameBannerTxt,
            out _btnSummonDetailBg, out _btnSummonDetailTxt, out _btnLockDetailTxt, out _btnQuickInvTxt,
            out _btnDutyBg, out _btnDutyIcon, out _btnDutyTxt, out _btnEvolveBg, out _btnEvolveTxt,
            out _gearEffectsTxt, out _blessingsBodyTxt, out _fusePickerRoot, out _fuseEmptyLabel,
            out _btnPrestigeBg, out _btnPrestigeTxt, out _btnDeleteBg, out _btnDeleteTxt);

        BuildSettingsView(rtSet, out _scaleValTxt, out _opacityValTxt, out _orientationValTxt, out _showHintsValTxt,
            out _rebindSummonTxt, out _rebindStanceTxt, out _rebindFocusTxt, out _rebindPanelTxt);

        _settingsTabRoot.SetActive(false);
        _windowGo.SetActive(false);
    }

    private Image BuildHeaderButton(Transform parent, string text, Vector2 rightAnchoredPos, float width, Action onClick, bool isDanger = false)
    {
        Color rest = isDanger ? Artistry.CrimsonButton : Artistry.SlateButton;
        var bg = Artistry.CreatePanel("HdrPill_" + text, parent, Artistry.PillSprite, rest, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), rightAnchoredPos, new Vector2(width, 28f));
        bg.raycastTarget = true;
        Artistry.CreateLabel("Lbl", bg.transform, text, 10.4f, Artistry.TextBright, TextAlignmentOptions.Center, FontStyles.Bold);
        Keybinds.RegisterButton(bg.rectTransform, bg, () => _isOpen, () => bg.color, () => Artistry.SurfaceHover, onClick);
        return bg;
    }

    // LEFT_ROSTER_AND_SYNERGIES
    private void BuildLeftRosterColumn(Transform parent, out TextMeshProUGUI synergyTxt)
    {
        var leftCol = Artistry.CreatePanel("LeftRail", parent, Artistry.InnerSprite, Artistry.SurfaceAltar, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(308f, 0f));

        for (int i = 0; i < 5; i++)
            _rows[i] = BuildRosterRowWidget(leftCol.transform, i);

        var synBox = Artistry.CreatePanel("SynergyCard", leftCol.transform, Artistry.InnerSprite, Artistry.SurfaceSlot, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(-16f, 162f));
        Artistry.CreatePanel("SynRule", synBox.transform, Artistry.PillSprite, Artistry.CrimsonTrim, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -1f), new Vector2(-16f, 2f));

        var synHdr = Artistry.CreateLabel("SynHdr", synBox.transform, Phrases.SectionSynergies, 11.0f, Artistry.TextRoyalGold, TextAlignmentOptions.TopLeft, FontStyles.Bold);
        synHdr.rectTransform.offsetMin = new Vector2(12f, 0f); synHdr.rectTransform.offsetMax = new Vector2(-12f, -8f);

        synergyTxt = Artistry.CreateLabel("SynBody", synBox.transform, Phrases.NoActiveSynergy, 10.2f, Artistry.TextSoft, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
        synergyTxt.rectTransform.offsetMin = new Vector2(12f, 8f); synergyTxt.rectTransform.offsetMax = new Vector2(-12f, -28f);
    }

    private RosterRow BuildRosterRowWidget(Transform parent, int index)
    {
        var r = new RosterRow();
        float topY = -8f - index * 63.5f;

        r.CardBg = Artistry.CreatePanel($"PoolCard_{index + 1}", parent, Artistry.InnerSprite, Artistry.SurfaceCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, topY), new Vector2(-16f, 58f));
        r.CardBg.raycastTarget = true;

        r.CardBorder = Artistry.CreatePanel("LeftAccent", r.CardBg.transform, Artistry.PillSprite, Artistry.BorderMuted, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(2.5f, 0f), new Vector2(3f, -14f));

        r.PortraitFrame = Artistry.CreatePanel("PortRing", r.CardBg.transform, Artistry.OuterRingSprite, Artistry.BorderMuted, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 1f), new Vector2(42f, 42f));

        var portMask = Artistry.CreatePanel("PortMask", r.PortraitFrame.transform, Artistry.CircleSprite, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(35f, 35f));
        var m = portMask.gameObject.AddComponent<Mask>();
        m.showMaskGraphic = false;

        r.EmblemBg = Artistry.CreatePanel("Emblem", portMask.transform, Artistry.CircleSprite, Artistry.SurfaceSlot, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        r.EmblemTxt = Artistry.CreateLabel("EmbTxt", r.EmblemBg.transform, (index + 1).ToString(), 11.4f, Artistry.TextBright, TextAlignmentOptions.Center, FontStyles.Bold);

        var pGo = new GameObject("Portrait");
        pGo.transform.SetParent(portMask.transform, false);
        var pRt = pGo.AddComponent<RectTransform>();
        pRt.anchorMin = Vector2.zero; pRt.anchorMax = Vector2.one; pRt.offsetMin = Vector2.zero; pRt.offsetMax = Vector2.zero;
        r.PortraitImg = pGo.AddComponent<Image>();
        r.PortraitImg.preserveAspect = true; r.PortraitImg.raycastTarget = false;
        pGo.SetActive(false);

        r.NameTxt = Artistry.CreateLabel("Name", r.CardBg.transform, string.Empty, 11.6f, Artistry.TextBright, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        r.NameTxt.rectTransform.anchorMin = new Vector2(0f, 1f); r.NameTxt.rectTransform.anchorMax = new Vector2(1f, 1f); r.NameTxt.rectTransform.pivot = new Vector2(0.5f, 1f);
        r.NameTxt.rectTransform.anchoredPosition = new Vector2(0f, -5f); r.NameTxt.rectTransform.sizeDelta = new Vector2(0f, 20f);
        r.NameTxt.rectTransform.offsetMin = new Vector2(60f, r.NameTxt.rectTransform.offsetMin.y); r.NameTxt.rectTransform.offsetMax = new Vector2(-64f, r.NameTxt.rectTransform.offsetMax.y);
        r.NameTxt.overflowMode = TextOverflowModes.Ellipsis;

        r.SubTxt = Artistry.CreateLabel("Sub", r.CardBg.transform, string.Empty, 9.8f, Artistry.TextSoft, TextAlignmentOptions.MidlineLeft);
        r.SubTxt.rectTransform.anchorMin = new Vector2(0f, 1f); r.SubTxt.rectTransform.anchorMax = new Vector2(1f, 1f); r.SubTxt.rectTransform.pivot = new Vector2(0.5f, 1f);
        r.SubTxt.rectTransform.anchoredPosition = new Vector2(0f, -25f); r.SubTxt.rectTransform.sizeDelta = new Vector2(0f, 17f);
        r.SubTxt.rectTransform.offsetMin = new Vector2(60f, r.SubTxt.rectTransform.offsetMin.y); r.SubTxt.rectTransform.offsetMax = new Vector2(-64f, r.SubTxt.rectTransform.offsetMax.y);

        var xpTrack = Artistry.CreatePanel("XpTrack", r.CardBg.transform, Artistry.PillSprite, Artistry.BarTrack, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 5f), new Vector2(0f, 3.8f));
        xpTrack.rectTransform.offsetMin = new Vector2(60f, 5f); xpTrack.rectTransform.offsetMax = new Vector2(-10f, 8.8f);
        r.XpFill = Artistry.CreatePanel("XpFill", xpTrack.transform, Artistry.PillSprite, Artistry.BarXpFill, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero).rectTransform;

        r.RightTagTxt = Artistry.CreateLabel("Tag", r.CardBg.transform, string.Empty, 9.2f, Artistry.TextRoyalGold, TextAlignmentOptions.TopRight, FontStyles.Bold);
        r.RightTagTxt.rectTransform.anchorMin = new Vector2(1f, 1f); r.RightTagTxt.rectTransform.anchorMax = new Vector2(1f, 1f); r.RightTagTxt.rectTransform.pivot = new Vector2(1f, 1f);
        r.RightTagTxt.rectTransform.anchoredPosition = new Vector2(-8f, -6f); r.RightTagTxt.rectTransform.sizeDelta = new Vector2(64f, 18f);

        int slotIdx = index;
        Keybinds.RegisterButton(r.CardBg.rectTransform, r.CardBg, () => _isOpen && _activeTab == 0, () => Artistry.SurfaceCard, () => Artistry.SurfaceHover, () =>
        {
            _fuseMenuOpen = false;
            _deleteConfirmSlot = -1;
            var w = _clientWorld;
            if (w != null && slotIdx < Vault.ClientSnapshot.Spirits.Count)
                Keybinds.SendServerAction(w, $"select {slotIdx + 1}");
        });

        return r;
    }
}

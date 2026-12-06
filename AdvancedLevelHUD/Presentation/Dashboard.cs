using AdvancedLevelHUD.Customization;
using AdvancedLevelHUD.Snapshots;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedLevelHUD.Presentation;

public sealed partial class Dashboard
{
    // LIST_AND_SUBSKILL_VIEWS
    private sealed class BranchRowWidget
    {
        public Image Card = null!;
        public Image SelectAccent = null!;
        public Image OrbWell = null!;
        public Image RadialRing = null!;
        public Image BranchIcon = null!;
        public Image PinBtnBg = null!;
        public Image PinPip = null!;
        public TextMeshProUGUI NameLabel = null!;
        public Image LevelPill = null!;
        public TextMeshProUGUI LevelLabel = null!;
        public Image XpTrack = null!;
        public Image XpFill = null!;
        public string BoundKey = string.Empty;
    }

    private sealed class SubskillCardWidget
    {
        public Image Card = null!;
        public Image LeftAccent = null!;
        public TextMeshProUGUI TitleLabel = null!;
        public Image FocusBtn = null!;
        public TextMeshProUGUI FocusText = null!;
        public Image LevelPill = null!;
        public TextMeshProUGUI LevelText = null!;
        public TextMeshProUGUI ValueText = null!;
        public TextMeshProUGUI DescText = null!;
        public Image CapTrack = null!;
        public Image CapFill = null!;
        public TextMeshProUGUI MetaFooter = null!;
    }

    private sealed class SettingSliderWidget
    {
        public TextMeshProUGUI Title = null!;
        public TextMeshProUGUI ValueText = null!;
        public Image Track = null!;
        public Image Fill = null!;
    }

    private sealed class SettingToggleWidget
    {
        public TextMeshProUGUI Title = null!;
        public Image Pill = null!;
        public TextMeshProUGUI PillText = null!;
    }

    private const int TotalBranches = 40;
    private const int FilterTabCount = 7;

    // STATE
    private readonly RectTransform _root;
    private readonly CanvasGroup _canvasGroup;
    private readonly Image _ambientGlow;
    private readonly Image _outerRim;
    private readonly Image _windowBg;
    private readonly Image _topHorizonLine;
    private readonly Image _headerBg;
    private readonly Image _headerCrest;
    private readonly Image _headerAccentLine;
    private readonly TextMeshProUGUI _titleText;
    private readonly TextMeshProUGUI _statsText;
    private readonly Image _settingsToggleBtn;
    private readonly TextMeshProUGUI _settingsToggleText;
    private readonly Image _closeBtn;
    private readonly TextMeshProUGUI _closeBtnText;

    private readonly Image[] _tabBgs = new Image[FilterTabCount];
    private readonly Image[] _tabUnderlines = new Image[FilterTabCount];
    private readonly TextMeshProUGUI[] _tabTexts = new TextMeshProUGUI[FilterTabCount];
    private readonly Image _activeOnlyBtn;
    private readonly TextMeshProUGUI _activeOnlyText;
    private readonly Image _sortBtn;
    private readonly TextMeshProUGUI _sortText;

    private readonly Image _leftPaneBg;
    private readonly ScrollRect _branchScroll;
    private readonly RectTransform _branchContent;
    private readonly TextMeshProUGUI _emptyListLabel;
    private readonly BranchRowWidget[] _branchRows = new BranchRowWidget[TotalBranches];

    private readonly RectTransform _detailRoot;
    private readonly Image _detailHeroCard;
    private readonly Image _detailHeroStripe;
    private readonly Image _detailHeroRing;
    private readonly Image _detailHeroIcon;
    private readonly TextMeshProUGUI _detailCategoryBadge;
    private readonly TextMeshProUGUI _detailBranchName;
    private readonly TextMeshProUGUI _detailLevelBig;
    private readonly Image _detailPinBtn;
    private readonly TextMeshProUGUI _detailPinText;
    private readonly Image _detailResetBtn;
    private readonly TextMeshProUGUI _detailResetText;
    private readonly Image _detailXpTrack;
    private readonly Image _detailXpFill;
    private readonly TextMeshProUGUI _detailXpText;
    private readonly TextMeshProUGUI _subskillsHeader;
    private readonly SubskillCardWidget[] _subskillCards = new SubskillCardWidget[5];

    private readonly RectTransform _settingsRoot;
    private readonly Image _settingsCard;
    private readonly TextMeshProUGUI _settingsTitle;
    private readonly TextMeshProUGUI _settingsSub;
    private readonly TextMeshProUGUI _hotkeyLabel;
    private readonly Image _hotkeyBtn;
    private readonly TextMeshProUGUI _hotkeyBtnText;
    private readonly TextMeshProUGUI _themeLabel;
    private readonly Image[] _themeBtns = new Image[4];
    private readonly TextMeshProUGUI[] _themeBtnTexts = new TextMeshProUGUI[4];
    private readonly SettingSliderWidget _uiScaleSlider;
    private readonly SettingSliderWidget _fontScaleSlider;
    private readonly SettingSliderWidget _panelOpacitySlider;
    private readonly SettingSliderWidget _trackerOpacitySlider;
    private readonly TextMeshProUGUI _trackerSectionTitle;
    private readonly SettingToggleWidget _toggleTrackerVisible;
    private readonly SettingToggleWidget _toggleAutoRecent;
    private readonly SettingToggleWidget _toggleTrackerSkills;
    private readonly TextMeshProUGUI _trackerRowsTitle;
    private readonly Image _rowsMinusBtn;
    private readonly TextMeshProUGUI _rowsMinusTxt;
    private readonly TextMeshProUGUI _rowsCountTxt;
    private readonly Image _rowsPlusBtn;
    private readonly TextMeshProUGUI _rowsPlusTxt;
    private readonly Image _resetPosBtn;
    private readonly TextMeshProUGUI _resetPosTxt;
    private readonly Image _resetAllBtn;
    private readonly TextMeshProUGUI _resetAllTxt;

    private bool _isOpen;
    private bool _settingsTabOpen;
    private int _selectedTab;
    private string _selectedBranchKey = "Lumberjack";
    private int _appliedSettingsRev = -1;
    private int _appliedDataVer = -1;
    private float _animatedHeroXp;
    private float _openAnim;

    public bool IsOpen => _isOpen;

    // CONSTRUCTION
    public Dashboard(Transform canvasRoot)
    {
        var pal = Layout.GetPalette();

        _outerRim = Sprites.CreatePanel(
            "ALS_CodexWindow",
            canvasRoot,
            Sprites.FrameSprite,
            pal.RimColor,
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f),
            new Vector2(Layout.Current.MainPosX, Layout.Current.MainPosY),
            new Vector2(900f, 556f),
            true);

        _root = _outerRim.rectTransform;
        _canvasGroup = Sprites.AddNativeComponent<CanvasGroup>(_root.gameObject);
        _canvasGroup.alpha = Layout.Current.PanelOpacity;

        _ambientGlow = Sprites.CreatePanel(
            "AmbientShadow",
            _root,
            Sprites.GlowSprite,
            new Color(0f, 0f, 0f, 0.48f),
            Vector2.zero,
            Vector2.one,
            new Vector2(0.5f, 0.5f),
            new Vector2(0f, -4f),
            new Vector2(36f, 36f),
            false);
        _ambientGlow.transform.SetAsFirstSibling();

        _windowBg = Sprites.CreatePanel(
            "SlateCanvas",
            _root,
            Sprites.WindowSprite,
            pal.WindowBg,
            Vector2.zero,
            Vector2.one,
            new Vector2(0.5f, 0.5f),
            Vector2.zero,
            new Vector2(-2f, -2f),
            false);

        _topHorizonLine = Sprites.CreatePanel(
            "TopHorizonRule",
            _windowBg.transform,
            Sprites.PillSprite,
            pal.Accent,
            new Vector2(0f, 1f),
            new Vector2(1f, 1f),
            new Vector2(0.5f, 1f),
            new Vector2(0f, -1f),
            new Vector2(-24f, 2f),
            false);

        BuildHeaderBar(
            pal,
            out _headerBg,
            out _headerCrest,
            out _headerAccentLine,
            out _titleText,
            out _statsText,
            out _settingsToggleBtn,
            out _settingsToggleText,
            out _closeBtn,
            out _closeBtnText);

        BuildFilterToolbar(pal, out _activeOnlyBtn, out _activeOnlyText, out _sortBtn, out _sortText);
        BuildLeftBranchList(pal, out _leftPaneBg, out _branchScroll, out _branchContent, out _emptyListLabel);

        BuildDetailPane(
            pal,
            out _detailRoot,
            out _detailHeroCard,
            out _detailHeroStripe,
            out _detailHeroRing,
            out _detailHeroIcon,
            out _detailCategoryBadge,
            out _detailBranchName,
            out _detailLevelBig,
            out _detailPinBtn,
            out _detailPinText,
            out _detailResetBtn,
            out _detailResetText,
            out _detailXpTrack,
            out _detailXpFill,
            out _detailXpText,
            out _subskillsHeader);

        BuildSettingsPane(
            pal,
            out _settingsRoot,
            out _settingsCard,
            out _settingsTitle,
            out _settingsSub,
            out _hotkeyLabel,
            out _hotkeyBtn,
            out _hotkeyBtnText,
            out _themeLabel,
            out _uiScaleSlider,
            out _fontScaleSlider,
            out _panelOpacitySlider,
            out _trackerOpacitySlider,
            out _trackerSectionTitle,
            out _toggleTrackerVisible,
            out _toggleAutoRecent,
            out _toggleTrackerSkills,
            out _trackerRowsTitle,
            out _rowsMinusBtn,
            out _rowsMinusTxt,
            out _rowsCountTxt,
            out _rowsPlusBtn,
            out _rowsPlusTxt,
            out _resetPosBtn,
            out _resetPosTxt,
            out _resetAllBtn,
            out _resetAllTxt);

        _root.gameObject.SetActive(false);
    }

    // VISIBILITY_CONTROLS
    public void Toggle()
    {
        if (_isOpen) Close();
        else Open();
    }

    public void Open()
    {
        _isOpen = true;
        _openAnim = 0f;
        if (!string.IsNullOrEmpty(Reader.MostRecentBranchKey))
            _selectedBranchKey = Reader.MostRecentBranchKey!;
        _animatedHeroXp = Reader.GetState(_selectedBranchKey).FillRatio;
        MarkDirty();
    }

    public void OpenBranch(string? branchKey)
    {
        _isOpen = true;
        _openAnim = 0f;
        _settingsTabOpen = false;
        if (!string.IsNullOrEmpty(branchKey) && Taxonomy.TryGet(branchKey) != null)
            _selectedBranchKey = branchKey!;
        else if (!string.IsNullOrEmpty(Reader.MostRecentBranchKey))
            _selectedBranchKey = Reader.MostRecentBranchKey!;
        _animatedHeroXp = Reader.GetState(_selectedBranchKey).FillRatio;
        MarkDirty();
    }

    public void Close()
    {
        Pointer.CancelKeybindCapture();
        _isOpen = false;
        _openAnim = 0f;
        _root.gameObject.SetActive(false);
    }

    public void MarkDirty() => _appliedSettingsRev = -1;

    private Unity.Entities.World? _clientWorld;

    // FRAME_REFRESH
    public void Refresh(bool inWorld, Unity.Entities.World? clientWorld = null)
    {
        _clientWorld = clientWorld;
        bool show = inWorld && _isOpen;
        if (_root.gameObject.activeSelf != show)
            _root.gameObject.SetActive(show);

        if (!show)
            return;

        if (_openAnim < 1f)
        {
            _openAnim = Mathf.MoveTowards(_openAnim, 1f, Time.unscaledDeltaTime * 8.0f);
            float ease = 1f - Mathf.Pow(1f - _openAnim, 3f);
            _canvasGroup.alpha = Layout.Current.PanelOpacity * ease;
            _root.localScale = Vector3.one * (Layout.Current.UiScale * Mathf.Lerp(0.972f, 1f, ease));
        }
        else
        {
            _canvasGroup.alpha = Layout.Current.PanelOpacity;
            _root.localScale = Vector3.one * Layout.Current.UiScale;
        }

        if (_appliedSettingsRev != Layout.Revision || _appliedDataVer != Reader.DataVersion || Pointer.IsListeningForKey)
        {
            _appliedSettingsRev = Layout.Revision;
            _appliedDataVer = Reader.DataVersion;
            RebuildAllVisuals();
        }

        if (!_settingsTabOpen)
        {
            float target = Reader.GetState(_selectedBranchKey).FillRatio;
            _animatedHeroXp = Mathf.Lerp(_animatedHeroXp, target, Mathf.Clamp(Time.unscaledDeltaTime * 9f, 0.02f, 1f));
            _detailXpFill.rectTransform.anchorMax = new Vector2(_animatedHeroXp, 1f);
            _detailHeroRing.fillAmount = _animatedHeroXp;
        }
    }
}

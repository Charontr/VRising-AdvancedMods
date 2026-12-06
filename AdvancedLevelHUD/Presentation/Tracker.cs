using System;
using System.Collections.Generic;
using AdvancedLevelHUD.Customization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedLevelHUD.Presentation;

public sealed partial class Tracker
{
    private const float RibbonWidth = 228f;
    private const float BaseRibbonHeight = 42f;
    private const float SubRibbonHeight = 56f;
    private const float RibbonGap = 6f;

    // TELEMETRY_RIBBON_VIEW
    private sealed class TrackerRibbonView
    {
        public RectTransform Root = null!;
        public Image ShadowBackdrop = null!;
        public Image Surface = null!;
        public Image LeftEdgeAccent = null!;
        public Image TopHairline = null!;
        public Image OrbWell = null!;
        public Image RadialTrack = null!;
        public Image RadialFill = null!;
        public Image BranchIcon = null!;
        public (TextMeshProUGUI Main, TextMeshProUGUI Shadow) NameLabel;
        public Image LevelPill = null!;
        public (TextMeshProUGUI Main, TextMeshProUGUI Shadow) LevelLabel;
        public Image XpTrack = null!;
        public Image XpFill = null!;
        public Image SparkGlow = null!;
        public (TextMeshProUGUI Main, TextMeshProUGUI Shadow) PercentLabel;
        public GameObject SubRowObj = null!;
        public (TextMeshProUGUI Main, TextMeshProUGUI Shadow) SubSummaryLabel;

        public string BoundKey = string.Empty;
        public int LastLevel = -1;
        public double LastXp = -1.0;
        public float AnimatedFill;
        public float PulseStrength;
        public Color GroupColor;
        public Color RestSurfaceColor;
        public Color HoverSurfaceColor;
    }

    // UI_REFERENCES
    private readonly RectTransform _root;
    private readonly TrackerRibbonView[] _ribbons = new TrackerRibbonView[4];
    private readonly List<string> _displayKeys = new(6);

    private readonly GameObject _tooltipRoot;
    private readonly RectTransform _tooltipRect;
    private readonly Image _tooltipShadow;
    private readonly Image _tooltipSurface;
    private readonly Image _tooltipAccentBar;
    private readonly (TextMeshProUGUI Main, TextMeshProUGUI Shadow) _tooltipTitle;
    private readonly (TextMeshProUGUI Main, TextMeshProUGUI Shadow) _tooltipBody;

    private readonly Action<string?> _onRibbonClicked;
    private int _appliedSettingsRev = -1;
    private int _appliedDataVer = -1;
    private string _hoveredKey = string.Empty;
    private float _currentRowStep = BaseRibbonHeight + RibbonGap;

    // CONSTRUCTION
    public Tracker(Transform canvasRoot, Action<string?> onRibbonClicked)
    {
        _onRibbonClicked = onRibbonClicked;
        var pal = Layout.GetPalette();

        _root = Sprites.CreateRect("ALS_TrackerRoot", canvasRoot, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(Layout.Current.TrackerPosX, Layout.Current.TrackerPosY), new Vector2(RibbonWidth, BaseRibbonHeight));

        for (int i = 0; i < _ribbons.Length; i++)
            _ribbons[i] = BuildTelemetryRibbon(i, pal);

        _tooltipRect = Sprites.CreateRect("ALS_TrackerTooltip", _root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(-10f, 0f), new Vector2(256f, 122f));
        _tooltipRoot = _tooltipRect.gameObject;

        _tooltipShadow = Sprites.CreatePanel("TipShadow", _tooltipRect, Sprites.GlowSprite, new Color(0f, 0f, 0f, 0.42f), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(14f, 14f));
        _tooltipSurface = Sprites.CreatePanel("TipGlass", _tooltipRect, Sprites.CardSprite, new Color(0.035f, 0.040f, 0.058f, 0.92f), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        _tooltipAccentBar = Sprites.CreatePanel("TipAccent", _tooltipSurface.transform, Sprites.PillSprite, pal.Accent, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(3f, 0f), new Vector2(3f, -14f));

        _tooltipTitle = Sprites.CreateShadowedText("TipTitle", _tooltipSurface.transform, string.Empty, 12.0f, pal.GoldHighlight, TextAlignmentOptions.TopLeft, FontStyles.Bold);
        SetBothOffsets(_tooltipTitle, new Vector2(12f, 0f), new Vector2(-10f, -8f));

        _tooltipBody = Sprites.CreateShadowedText("TipBody", _tooltipSurface.transform, string.Empty, 10.0f, pal.TextPrimary, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
        SetBothOffsets(_tooltipBody, new Vector2(12f, 8f), new Vector2(-10f, -28f));

        _tooltipRoot.SetActive(false);

        Pointer.RegisterDragHandle(_root, _root, () => _root.gameObject.activeInHierarchy, pos =>
        {
            Layout.Current.TrackerPosX = pos.x;
            Layout.Current.TrackerPosY = pos.y;
            Layout.SaveToDisk();
        }, true);
    }

    private TrackerRibbonView BuildTelemetryRibbon(int index, ThemePalette pal)
    {
        var rb = new TrackerRibbonView
        {
            RestSurfaceColor = new Color(0.032f, 0.036f, 0.054f, 0.46f),
            HoverSurfaceColor = new Color(0.082f, 0.072f, 0.118f, 0.68f),
            GroupColor = pal.Accent
        };

        rb.Root = Sprites.CreateRect($"TelemetryRibbon_{index}", _root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, -index * (BaseRibbonHeight + RibbonGap)), new Vector2(RibbonWidth, BaseRibbonHeight));

        rb.ShadowBackdrop = Sprites.CreatePanel("AmbientShadow", rb.Root, Sprites.RibbonSprite, new Color(0f, 0f, 0f, 0.24f),
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(6f, 6f));

        rb.Surface = Sprites.CreatePanel("GlassSurface", rb.Root, Sprites.RibbonSprite, rb.RestSurfaceColor,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, true);

        rb.LeftEdgeAccent = Sprites.CreatePanel("EdgeBar", rb.Surface.transform, Sprites.PillSprite, pal.Accent,
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(2f, 0f), new Vector2(2.6f, -14f));

        rb.TopHairline = Sprites.CreatePanel("TopSpecular", rb.Surface.transform, Sprites.SolidSprite, new Color(1f, 1f, 1f, 0.14f),
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -0.5f), new Vector2(-20f, 1f));

        rb.OrbWell = Sprites.CreatePanel("MedallionWell", rb.Surface.transform, Sprites.CircleSprite, new Color(0.022f, 0.026f, 0.040f, 0.86f),
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(9f, -6f), new Vector2(30f, 30f));

        rb.RadialTrack = Sprites.CreateRadialRing("RingTrack", rb.OrbWell.transform, new Color(1f, 1f, 1f, 0.10f), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        rb.RadialFill = Sprites.CreateRadialRing("RingFill", rb.OrbWell.transform, pal.Accent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        rb.RadialFill.fillAmount = 0f;

        rb.BranchIcon = Sprites.CreatePanel("Icon", rb.OrbWell.transform, Sprites.CircleSprite, Color.white,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 18f));
        rb.BranchIcon.type = Image.Type.Simple;
        rb.BranchIcon.preserveAspect = true;

        rb.NameLabel = Sprites.CreateShadowedText("BranchName", rb.Surface.transform, string.Empty, 11.4f, pal.TextPrimary, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        ConfigureTopLeftStretch(rb.NameLabel, 46f, -56f, -5f, 17f);
        rb.NameLabel.Main.overflowMode = TextOverflowModes.Ellipsis;
        rb.NameLabel.Shadow.overflowMode = TextOverflowModes.Ellipsis;

        rb.LevelPill = Sprites.CreatePanel("LevelPill", rb.Surface.transform, Sprites.PillSprite, new Color(0.020f, 0.024f, 0.038f, 0.72f),
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-7f, -5.5f), new Vector2(45f, 16f));
        rb.LevelLabel = Sprites.CreateShadowedText("LevelTxt", rb.LevelPill.transform, global::AdvancedLevelHUD.Locale.Get("SV 0"), 9.6f, pal.GoldHighlight, TextAlignmentOptions.Center, FontStyles.Bold);
        SetBothOffsets(rb.LevelLabel, Vector2.zero, Vector2.zero);

        rb.XpTrack = Sprites.CreatePanel("XpTrack", rb.Surface.transform, Sprites.PillSprite, new Color(0.016f, 0.018f, 0.028f, 0.78f),
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(46f, -27.5f), new Vector2(-90f, 4.5f));
        rb.XpFill = Sprites.CreatePanel("XpFill", rb.XpTrack.transform, Sprites.PillSprite, pal.Accent,
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero);
        rb.SparkGlow = Sprites.CreatePanel("LeadSpark", rb.XpTrack.transform, Sprites.GlowSprite, Color.white,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(12f, 10f));

        rb.PercentLabel = Sprites.CreateShadowedText("PctTxt", rb.Surface.transform, "%0", 9.6f, pal.TextSecondary, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        ConfigureTopRightFixed(rb.PercentLabel, -8f, -23f, 36f, 14f);

        var subHolder = Sprites.CreateRect("SubSummaryRow", rb.Surface.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(0f, 14f));
        rb.SubRowObj = subHolder.gameObject;
        rb.SubSummaryLabel = Sprites.CreateShadowedText("SubSummary", subHolder, string.Empty, 9.0f, pal.TextSecondary, TextAlignmentOptions.MidlineLeft, FontStyles.Normal);
        SetBothOffsets(rb.SubSummaryLabel, new Vector2(46f, 0f), new Vector2(-8f, 0f));
        rb.SubSummaryLabel.Main.overflowMode = TextOverflowModes.Ellipsis;
        rb.SubSummaryLabel.Shadow.overflowMode = TextOverflowModes.Ellipsis;
        rb.SubRowObj.SetActive(false);

        var captured = rb;
        Pointer.RegisterButton(rb.Surface.rectTransform, rb.Surface,
            () => _root.gameObject.activeInHierarchy && captured.Root.gameObject.activeSelf,
            () => captured.RestSurfaceColor,
            () => captured.HoverSurfaceColor,
            () => _onRibbonClicked(captured.BoundKey));

        return rb;
    }

    private static void ConfigureTopLeftStretch((TextMeshProUGUI Main, TextMeshProUGUI Shadow) pair, float left, float right, float topY, float height)
    {
        SetTopStretchSingle(pair.Main.rectTransform, left, right, topY, height, Vector2.zero);
        SetTopStretchSingle(pair.Shadow.rectTransform, left, right, topY, height, new Vector2(1.1f, -1.1f));
    }

    private static void SetTopStretchSingle(RectTransform rt, float left, float right, float topY, float height, Vector2 delta)
    {
        rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(delta.x, topY + delta.y); rt.sizeDelta = new Vector2(0f, height);
        rt.offsetMin = new Vector2(left + delta.x, rt.offsetMin.y); rt.offsetMax = new Vector2(right + delta.x, rt.offsetMax.y);
    }

    private static void ConfigureTopRightFixed((TextMeshProUGUI Main, TextMeshProUGUI Shadow) pair, float rightX, float topY, float w, float h)
    {
        SetTopRightSingle(pair.Main.rectTransform, rightX, topY, w, h, Vector2.zero);
        SetTopRightSingle(pair.Shadow.rectTransform, rightX, topY, w, h, new Vector2(1.1f, -1.1f));
    }

    private static void SetTopRightSingle(RectTransform rt, float rightX, float topY, float w, float h, Vector2 delta)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(rightX + delta.x, topY + delta.y);
        rt.sizeDelta = new Vector2(w, h);
    }

    private static void SetBothOffsets((TextMeshProUGUI Main, TextMeshProUGUI Shadow) pair, Vector2 min, Vector2 max)
    {
        pair.Main.rectTransform.offsetMin = min; pair.Main.rectTransform.offsetMax = max;
        pair.Shadow.rectTransform.offsetMin = min + new Vector2(1.1f, -1.1f);
        pair.Shadow.rectTransform.offsetMax = max + new Vector2(1.1f, -1.1f);
    }
}

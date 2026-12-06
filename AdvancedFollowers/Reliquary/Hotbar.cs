using System;
using AdvancedFollowers.Lexicon;
using TMPro;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedFollowers.Reliquary;

public sealed partial class Hotbar
{
    private const float MedallionSize = 52f;
    private const float MedallionGap = 8f;
    private const float DockPad = 7f;

    // MEDALLION_SLOT_WIDGET
    private sealed class MedallionSlotWidget
    {
        public RectTransform RootRect = null!;
        public Image AuraGlow = null!;
        public Image OrbSurface = null!;
        public Image HpRingTrack = null!;
        public Image HpRingFill = null!;
        public Image XpRingTrack = null!;
        public Image XpRingFill = null!;
        public Image PortraitMask = null!;
        public Image EmblemFill = null!;
        public (TextMeshProUGUI Main, TextMeshProUGUI Shadow) InitialsText;
        public Image PortraitImg = null!;
        public Image SlotPipBg = null!;
        public (TextMeshProUGUI Main, TextMeshProUGUI Shadow) SlotNumLabel;
        public GameObject StatusPillObj = null!;
        public Image StatusPillBg = null!;
        public (TextMeshProUGUI Main, TextMeshProUGUI Shadow) StatusLabel;
        public GameObject LevelPillObj = null!;
        public Image LevelPillBg = null!;
        public (TextMeshProUGUI Main, TextMeshProUGUI Shadow) LevelLabel;
        public GameObject CooldownOverlay = null!;
        public Image CooldownVeil = null!;
        public (TextMeshProUGUI Main, TextMeshProUGUI Shadow) CooldownLabel;

        public float TargetHpFill;
        public float AnimatedHpFill;
        public float TargetXpFill;
        public float AnimatedXpFill;
        public bool IsSummonedActive;
        public bool IsShinySpirit;
        public Color RestSurfaceColor;
        public Color HoverSurfaceColor;
    }

    private sealed class ActionChipWidget
    {
        public RectTransform Rect = null!;
        public Image Bg = null!;
        public (TextMeshProUGUI Main, TextMeshProUGUI Shadow) Label;
        public Color RestColor;
        public Color HoverColor;
    }

    // FIELDS
    private readonly RectTransform _barRoot;
    private readonly Image _dockShadow;
    private readonly Image _dockSurface;
    private readonly Image _dockTopSheen;
    private readonly MedallionSlotWidget[] _slots = new MedallionSlotWidget[5];

    private readonly GameObject _chipsRoot;
    private readonly RectTransform _chipsRect;
    private readonly ActionChipWidget[] _actionChips = new ActionChipWidget[4];

    private readonly GameObject _tooltipRoot;
    private readonly RectTransform _tooltipRect;
    private readonly Image _tooltipShadow;
    private readonly Image _tooltipSurface;
    private readonly Image _tooltipAccentBar;
    private readonly (TextMeshProUGUI Main, TextMeshProUGUI Shadow) _tooltipTitle;
    private readonly (TextMeshProUGUI Main, TextMeshProUGUI Shadow) _tooltipBody;

    private World? _clientWorld;
    private int _lastClickedSlot = -1;
    private float _lastClickRealtime;
    private int _appliedLayoutMask = -1;

    public Action? OnOpenPanelRequested { get; set; }

    // CONSTRUCTION
    public Hotbar(Transform canvasTransform)
    {
        float span = 5f * MedallionSize + 4f * MedallionGap + 2f * DockPad;
        float barH = MedallionSize + 2f * DockPad;

        var rootGo = new GameObject("AF_ObsidianMedallionDock");
        rootGo.transform.SetParent(canvasTransform, false);
        _barRoot = rootGo.AddComponent<RectTransform>();
        _barRoot.anchorMin = _barRoot.anchorMax = _barRoot.pivot = new Vector2(0.5f, 0f);
        _barRoot.anchoredPosition = new Vector2(Keybinds.Config.BarAnchorX, Keybinds.Config.BarAnchorY);
        _barRoot.sizeDelta = new Vector2(span, barH);

        _dockShadow = Artistry.CreatePanel("DockShadow", _barRoot, Artistry.GlowSprite, new Color(0f, 0f, 0f, 0.28f),
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(-8f, 6f), new Vector2(span + 16f, barH + 14f));
        _dockSurface = Artistry.CreatePanel("DockGlass", _barRoot, Artistry.PillSprite, new Color(0.028f, 0.032f, 0.048f, 0.34f),
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(span, barH));
        _dockTopSheen = Artistry.CreatePanel("DockSheen", _dockSurface.transform, Artistry.SolidSprite, new Color(1f, 1f, 1f, 0.10f),
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -0.5f), new Vector2(-28f, 1f));

        for (int i = 0; i < 5; i++)
            _slots[i] = BuildMedallionSlot(i);

        Keybinds.RegisterDrag(_barRoot, _barRoot, () => _barRoot.gameObject.activeInHierarchy, pos =>
        {
            Vector2 clamped = ClampAnchorToReferenceScreen(pos, Keybinds.Config.VerticalLayout, Keybinds.Config.ShowKeyHints);
            _barRoot.anchoredPosition = clamped;
            Keybinds.Config.BarAnchorX = clamped.x;
            Keybinds.Config.BarAnchorY = clamped.y;
            Keybinds.SaveConfig();
        }, true);

        _chipsRoot = new GameObject("CommandChips");
        _chipsRoot.transform.SetParent(_barRoot, false);
        _chipsRect = _chipsRoot.AddComponent<RectTransform>();
        _chipsRect.anchorMin = new Vector2(0f, 0f); _chipsRect.anchorMax = new Vector2(1f, 0f);
        _chipsRect.pivot = new Vector2(0.5f, 0f); _chipsRect.sizeDelta = new Vector2(0f, 20f);

        Action[] chipActions =
        {
            () => { if (_clientWorld != null) Keybinds.SendServerAction(_clientWorld, "toggle"); },
            () => { if (_clientWorld != null) Keybinds.SendServerAction(_clientWorld, "stance"); },
            () => { if (_clientWorld != null) Keybinds.SendServerAction(_clientWorld, "focus"); },
            () => OnOpenPanelRequested?.Invoke()
        };
        for (int c = 0; c < 4; c++)
            _actionChips[c] = BuildActionChip(c, chipActions[c]);

        var tipHolder = new GameObject("SpiritTooltip");
        tipHolder.transform.SetParent(_barRoot, false);
        _tooltipRect = tipHolder.AddComponent<RectTransform>();
        _tooltipRect.anchorMin = _tooltipRect.anchorMax = new Vector2(0f, 1f);
        _tooltipRect.pivot = Vector2.zero; _tooltipRect.anchoredPosition = new Vector2(0f, 10f);
        _tooltipRect.sizeDelta = new Vector2(314f, 152f);
        _tooltipRoot = tipHolder;

        _tooltipShadow = Artistry.CreatePanel("TipShadow", _tooltipRect, Artistry.GlowSprite, new Color(0f, 0f, 0f, 0.44f), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -2f), new Vector2(16f, 16f));
        _tooltipSurface = Artistry.CreatePanel("TipGlass", _tooltipRect, Artistry.InnerSprite, new Color(0.032f, 0.036f, 0.054f, 0.94f), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        _tooltipAccentBar = Artistry.CreatePanel("TipAccent", _tooltipSurface.transform, Artistry.PillSprite, Artistry.CrimsonTrim, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(3f, 0f), new Vector2(3f, -14f));

        _tooltipTitle = Artistry.CreateShadowedLabel("TipTitle", _tooltipSurface.transform, string.Empty, 12.2f, Artistry.TextRoyalGold, TextAlignmentOptions.TopLeft, FontStyles.Bold);
        StretchBoth(_tooltipTitle, new Vector2(13f, 0f), new Vector2(-10f, -8f));

        _tooltipBody = Artistry.CreateShadowedLabel("TipBody", _tooltipSurface.transform, string.Empty, 10.2f, Artistry.TextBright, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
        StretchBoth(_tooltipBody, new Vector2(13f, 8f), new Vector2(-10f, -29f));

        _tooltipRoot.SetActive(false);
        ApplyLayoutMode(true);
    }

    private ActionChipWidget BuildActionChip(int index, Action onClick)
    {
        var chip = new ActionChipWidget { RestColor = new Color(0.035f, 0.040f, 0.058f, 0.52f), HoverColor = new Color(0.145f, 0.092f, 0.140f, 0.82f) };
        chip.Bg = Artistry.CreatePanel($"CmdChip_{index}", _chipsRect, Artistry.PillSprite, chip.RestColor, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(68f, 18f));
        chip.Bg.raycastTarget = true;
        chip.Rect = chip.Bg.rectTransform;
        chip.Label = Artistry.CreateShadowedLabel("ChipTxt", chip.Bg.transform, string.Empty, 9.2f, Artistry.TextBright, TextAlignmentOptions.Center, FontStyles.Bold);
        StretchBoth(chip.Label, Vector2.zero, Vector2.zero);

        var captured = chip;
        Keybinds.RegisterButton(chip.Rect, chip.Bg, () => _barRoot.gameObject.activeInHierarchy && _chipsRoot.activeSelf, () => captured.RestColor, () => captured.HoverColor, onClick);
        return chip;
    }

    private MedallionSlotWidget BuildMedallionSlot(int index)
    {
        var w = new MedallionSlotWidget { RestSurfaceColor = new Color(0.024f, 0.028f, 0.042f, 0.52f), HoverSurfaceColor = new Color(0.125f, 0.075f, 0.118f, 0.78f) };

        var holder = new GameObject($"SpiritMedallion_{index + 1}");
        holder.transform.SetParent(_barRoot, false);
        w.RootRect = holder.AddComponent<RectTransform>();
        w.RootRect.anchorMin = w.RootRect.anchorMax = w.RootRect.pivot = new Vector2(0f, 1f);
        w.RootRect.anchoredPosition = new Vector2(DockPad + index * (MedallionSize + MedallionGap), -DockPad);
        w.RootRect.sizeDelta = new Vector2(MedallionSize, MedallionSize);

        w.AuraGlow = Artistry.CreatePanel("AuraHalo", w.RootRect, Artistry.GlowSprite, Color.clear, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(68f, 68f));
        w.AuraGlow.gameObject.SetActive(false);

        w.OrbSurface = Artistry.CreatePanel("OrbWell", w.RootRect, Artistry.CircleSprite, w.RestSurfaceColor, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(50f, 50f));
        w.OrbSurface.raycastTarget = true;

        w.HpRingTrack = Artistry.CreateRadialGauge("HpRingTrack", w.OrbSurface.transform, Artistry.OuterRingSprite, new Color(1f, 1f, 1f, 0.08f), new Vector2(50f, 50f));
        w.HpRingFill = Artistry.CreateRadialGauge("HpRingFill", w.OrbSurface.transform, Artistry.OuterRingSprite, Artistry.BarHpFill, new Vector2(50f, 50f));
        w.XpRingTrack = Artistry.CreateRadialGauge("XpRingTrack", w.OrbSurface.transform, Artistry.InnerRingSprite, new Color(1f, 1f, 1f, 0.06f), new Vector2(42f, 42f));
        w.XpRingFill = Artistry.CreateRadialGauge("XpRingFill", w.OrbSurface.transform, Artistry.InnerRingSprite, Artistry.BarXpFill, new Vector2(42f, 42f));

        w.PortraitMask = Artistry.CreatePanel("PortraitMask", w.OrbSurface.transform, Artistry.CircleSprite, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(35f, 35f));
        w.PortraitMask.gameObject.AddComponent<Mask>().showMaskGraphic = false;

        w.EmblemFill = Artistry.CreatePanel("EmblemFill", w.PortraitMask.transform, Artistry.CircleSprite, Artistry.SurfaceSlot, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        w.InitialsText = Artistry.CreateShadowedLabel("Initials", w.EmblemFill.transform, (index + 1).ToString(), 11.4f, Artistry.TextSoft, TextAlignmentOptions.Center, FontStyles.Bold);
        StretchBoth(w.InitialsText, Vector2.zero, Vector2.zero);

        var portGo = new GameObject("PortraitSprite");
        portGo.transform.SetParent(w.PortraitMask.transform, false);
        var pRt = portGo.AddComponent<RectTransform>();
        pRt.anchorMin = Vector2.zero; pRt.anchorMax = Vector2.one; pRt.offsetMin = pRt.offsetMax = Vector2.zero;
        w.PortraitImg = portGo.AddComponent<Image>();
        w.PortraitImg.preserveAspect = true; w.PortraitImg.raycastTarget = false;
        portGo.SetActive(false);

        w.CooldownOverlay = new GameObject("CooldownOverlay");
        w.CooldownOverlay.transform.SetParent(w.OrbSurface.transform, false);
        var cdRt = w.CooldownOverlay.AddComponent<RectTransform>();
        cdRt.anchorMin = cdRt.anchorMax = cdRt.pivot = new Vector2(0.5f, 0.5f); cdRt.sizeDelta = new Vector2(38f, 38f);
        w.CooldownVeil = Artistry.CreatePanel("Veil", cdRt, Artistry.CircleSprite, Artistry.CrimsonDeadOverlay, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        w.CooldownLabel = Artistry.CreateShadowedLabel("CdTxt", cdRt, string.Empty, 10.2f, Artistry.TextDanger, TextAlignmentOptions.Center, FontStyles.Bold);
        StretchBoth(w.CooldownLabel, Vector2.zero, Vector2.zero);
        w.CooldownOverlay.SetActive(false);

        w.SlotPipBg = Artistry.CreatePanel("SlotPip", w.RootRect, Artistry.CircleSprite, new Color(0.018f, 0.022f, 0.036f, 0.86f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(15f, 15f));
        w.SlotNumLabel = Artistry.CreateShadowedLabel("SlotNum", w.SlotPipBg.transform, (index + 1).ToString(), 8.6f, Artistry.TextSoft, TextAlignmentOptions.Center, FontStyles.Bold);
        StretchBoth(w.SlotNumLabel, Vector2.zero, Vector2.zero);

        w.StatusPillBg = Artistry.CreatePanel("StatusPill", w.RootRect, Artistry.PillSprite, new Color(0.018f, 0.022f, 0.036f, 0.88f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(2f, 1f), new Vector2(24f, 13f));
        w.StatusPillObj = w.StatusPillBg.gameObject;
        w.StatusLabel = Artistry.CreateShadowedLabel("StatusTxt", w.StatusPillBg.transform, string.Empty, 7.8f, Artistry.TextRoyalGold, TextAlignmentOptions.Center, FontStyles.Bold);
        StretchBoth(w.StatusLabel, Vector2.zero, Vector2.zero);
        w.StatusPillObj.SetActive(false);

        w.LevelPillBg = Artistry.CreatePanel("LevelPill", w.RootRect, Artistry.PillSprite, new Color(0.016f, 0.020f, 0.032f, 0.90f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -3f), new Vector2(42f, 14f));
        w.LevelPillObj = w.LevelPillBg.gameObject;
        w.LevelLabel = Artistry.CreateShadowedLabel("LvlTxt", w.LevelPillBg.transform, global::AdvancedFollowers.Locale.Get("Sv.1"), 8.2f, Artistry.TextRoyalGold, TextAlignmentOptions.Center, FontStyles.Bold);
        StretchBoth(w.LevelLabel, Vector2.zero, Vector2.zero);
        w.LevelPillObj.SetActive(false);

        int slotIndex = index;
        var captured = w;
        Keybinds.RegisterButton(w.RootRect, w.OrbSurface, () => _barRoot.gameObject.activeInHierarchy, () => captured.RestSurfaceColor, () => captured.HoverSurfaceColor, () => OnSlotSquareClicked(slotIndex));
        return w;
    }

    private static void StretchBoth((TextMeshProUGUI Main, TextMeshProUGUI Shadow) pair, Vector2 min, Vector2 max)
    {
        pair.Main.rectTransform.offsetMin = min; pair.Main.rectTransform.offsetMax = max;
        pair.Shadow.rectTransform.offsetMin = min + new Vector2(1.1f, -1.1f);
        pair.Shadow.rectTransform.offsetMax = max + new Vector2(1.1f, -1.1f);
    }
}

using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedLevelHUD.Presentation;

public static partial class Sprites
{
    // CACHED_VECTOR_ASSETS
    private static readonly List<(TextMeshProUGUI Label, bool DisplayHeader)> ManagedLabels = new(160);
    private static Sprite? _windowSprite;
    private static Sprite? _cardSprite;
    private static Sprite? _ribbonSprite;
    private static Sprite? _pillSprite;
    private static Sprite? _ringSprite;
    private static Sprite? _circleSprite;
    private static Sprite? _glowSprite;
    private static Sprite? _solidSprite;

    public static Sprite FrameSprite => EnsureRoundedGlassSprite(ref _windowSprite, 64, 10f, 1.35f, true);
    public static Sprite WindowSprite => FrameSprite;
    public static Sprite CardSprite => EnsureRoundedGlassSprite(ref _cardSprite, 48, 7f, 1.0f, false);
    public static Sprite RibbonSprite => EnsureRibbonSprite(ref _ribbonSprite);
    public static Sprite PillSprite => EnsureRoundedGlassSprite(ref _pillSprite, 32, 13f, 0.8f, false);
    public static Sprite RingSprite => EnsureRadialRingSprite(ref _ringSprite, 64, 4.2f);
    public static Sprite CircleSprite => EnsureCircleSprite(ref _circleSprite, 48);
    public static Sprite DiamondSprite => CircleSprite;
    public static Sprite GlowSprite => EnsureSoftGlowSprite(ref _glowSprite, 36);
    public static Sprite SolidSprite => EnsureSolidSprite(ref _solidSprite);

    // OBJECT_VALIDATION
    public static bool IsUnityObjectAlive(UnityEngine.Object? obj)
    {
        if (ReferenceEquals(obj, null)) return false;
        try { return !obj.WasCollected && obj.Pointer != IntPtr.Zero && obj != null; }
        catch { return false; }
    }

    public static bool IsFontValid(TMP_FontAsset? font) => IsUnityObjectAlive(font);
    public static TMP_FontAsset? ResolveGameFont(Transform? ignoreRoot = null) => Host.ResolveFont(false, ignoreRoot);

    public static void ApplySprite(Image img, Sprite? sprite)
    {
        if (!IsUnityObjectAlive(img) || !IsUnityObjectAlive(sprite))
            return;

        img.sprite = sprite;
        bool hasSliceBorder = sprite!.border.sqrMagnitude > 0.5f;
        img.type = hasSliceBorder ? Image.Type.Sliced : Image.Type.Simple;
        img.preserveAspect = !hasSliceBorder && (sprite == CircleSprite || sprite == RingSprite);
    }

    public static void ValidateAndHealFonts(Transform? canvasRoot)
    {
        if (ManagedLabels.Count == 0)
            return;

        bool anyMissing = false;
        for (int i = 0; i < ManagedLabels.Count; i++)
        {
            var e = ManagedLabels[i];
            if (IsUnityObjectAlive(e.Label) && !IsFontValid(e.Label.font)) { anyMissing = true; break; }
        }

        if (!anyMissing)
            return;

        var dispFont = Host.ResolveFont(true, canvasRoot);
        var bodyFont = Host.ResolveFont(false, canvasRoot);
        for (int i = ManagedLabels.Count - 1; i >= 0; i--)
        {
            var entry = ManagedLabels[i];
            if (!IsUnityObjectAlive(entry.Label)) { ManagedLabels.RemoveAt(i); continue; }
            if (!IsFontValid(entry.Label.font))
            {
                var target = entry.DisplayHeader ? (dispFont ?? bodyFont) : (bodyFont ?? dispFont);
                if (IsFontValid(target)) { entry.Label.font = target; entry.Label.SetAllDirty(); }
            }
        }
    }

    public static void RebindAllManagedFonts()
    {
        var dispFont = Host.ResolveFont(true);
        var bodyFont = Host.ResolveFont(false);
        for (int i = ManagedLabels.Count - 1; i >= 0; i--)
        {
            var entry = ManagedLabels[i];
            if (!IsUnityObjectAlive(entry.Label)) { ManagedLabels.RemoveAt(i); continue; }
            var target = entry.DisplayHeader ? (dispFont ?? bodyFont) : (bodyFont ?? dispFont);
            if (IsFontValid(target) && entry.Label.font != target)
            {
                entry.Label.font = target;
                entry.Label.SetAllDirty();
            }
        }
    }

    public static void ClearManagedLabels()
    {
        ManagedLabels.Clear();
        Host.Reset();
    }

    // COMPONENT_BUILDERS
    public static T AddNativeComponent<T>(GameObject go) where T : Component => go.AddComponent(Il2CppType.Of<T>()).Cast<T>();

    public static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
    {
        var go = new GameObject(name);
        var rt = AddNativeComponent<RectTransform>(go);
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos; rt.sizeDelta = sizeDelta; rt.localScale = Vector3.one;
        return rt;
    }

    public static Image CreatePanel(string name, Transform parent, Sprite sprite, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta, bool raycast = false)
    {
        var rt = CreateRect(name, parent, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta);
        var img = AddNativeComponent<Image>(rt.gameObject);
        ApplySprite(img, sprite);
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    public static Image CreateRadialRing(string name, Transform parent, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
    {
        var rt = CreateRect(name, parent, anchorMin, anchorMax, pivot, anchoredPos, sizeDelta);
        var img = AddNativeComponent<Image>(rt.gameObject);
        img.sprite = RingSprite;
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Radial360;
        img.fillOrigin = (int)Image.Origin360.Top;
        img.fillClockwise = true;
        img.fillAmount = 1f;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    public static TextMeshProUGUI CreateText(string name, Transform parent, string initialText, float fontSize, Color color, TextAlignmentOptions alignment, FontStyles style = FontStyles.Normal, bool wrap = false, bool displayHeader = false)
    {
        var rt = CreateRect(name, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        var tmp = AddNativeComponent<TextMeshProUGUI>(rt.gameObject);
        bool useDisplay = displayHeader || fontSize >= 14.5f;
        var font = Host.ResolveFont(useDisplay);
        if (IsFontValid(font)) tmp.font = font;

        tmp.text = initialText;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.fontStyle = style;
        tmp.enableWordWrapping = wrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
        ManagedLabels.Add((tmp, useDisplay));
        return tmp;
    }

    public static (TextMeshProUGUI Main, TextMeshProUGUI Shadow) CreateShadowedText(string name, Transform parent, string initialText, float fontSize, Color color, TextAlignmentOptions alignment, FontStyles style = FontStyles.Bold, bool wrap = false)
    {
        bool useDisplay = fontSize >= 15.0f;
        var shadow = CreateText(name + "_Shd", parent, initialText, fontSize, new Color(0f, 0f, 0f, 0.88f), alignment, style, wrap, useDisplay);
        var main = CreateText(name, parent, initialText, fontSize, color, alignment, style, wrap, useDisplay);
        shadow.rectTransform.anchoredPosition = new Vector2(1.1f, -1.1f);
        return (main, shadow);
    }

    public static void SetShadowedText((TextMeshProUGUI Main, TextMeshProUGUI Shadow) pair, string text, float fontSize, Color color)
    {
        pair.Main.text = text; pair.Main.fontSize = fontSize; pair.Main.color = color;
        pair.Shadow.text = text; pair.Shadow.fontSize = fontSize; pair.Shadow.color = new Color(0f, 0f, 0f, Mathf.Clamp01(color.a * 0.88f));
    }
}

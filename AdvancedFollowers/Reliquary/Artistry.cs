using System;
using System.Collections.Generic;
using AdvancedFollowers.Roster;
using Il2CppInterop.Runtime;
using ProjectM;
using ProjectM.Portrait;
using Stunlock.Core;
using TMPro;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedFollowers.Reliquary;

public static partial class Artistry
{
    // CACHED_VECTOR_ASSETS
    private static Sprite? _frameSprite;
    private static Sprite? _innerSprite;
    private static Sprite? _pillSprite;
    private static Sprite? _circleSprite;
    private static Sprite? _outerRingSprite;
    private static Sprite? _innerRingSprite;
    private static Sprite? _glowSprite;
    private static Sprite? _solidSprite;

    private static readonly List<(TextMeshProUGUI Label, float BasePt, bool DisplayHeader)> ManagedLabels = new(192);
    private static readonly Dictionary<int, Sprite?> PortraitCache = new();
    private static readonly Dictionary<int, Sprite?> ItemIconCache = new();
    private static readonly List<Texture2D> ProceduralTextures = new();

    public static Sprite FrameSprite => EnsureRoundedGlassSprite(ref _frameSprite, 64, 10f, 1.3f, true);
    public static Sprite InnerSprite => EnsureRoundedGlassSprite(ref _innerSprite, 48, 7f, 0.9f, false);
    public static Sprite PillSprite => EnsureRoundedGlassSprite(ref _pillSprite, 32, 13f, 0.8f, false);
    public static Sprite CircleSprite => EnsureCircleSprite(ref _circleSprite, 64);
    public static Sprite DiamondSprite => CircleSprite;
    public static Sprite OuterRingSprite => EnsureRadialRingSprite(ref _outerRingSprite, 64, 3.8f);
    public static Sprite InnerRingSprite => EnsureRadialRingSprite(ref _innerRingSprite, 64, 2.8f);
    public static Sprite GlowSprite => EnsureSoftGlowSprite(ref _glowSprite, 48);
    public static Sprite SolidSprite => EnsureSolidSprite(ref _solidSprite);

    // OBSIDIAN_SANCTUARY_PALETTE
    public static Color SurfaceDeep(float opacity) => new(0.032f, 0.036f, 0.052f, Mathf.Clamp(opacity, 0.05f, 0.98f));
    public static Color SurfaceAltar => new(0.050f, 0.056f, 0.078f, 0.96f);
    public static Color SurfaceSlot => new(0.064f, 0.070f, 0.098f, 0.95f);
    public static Color SurfaceCard => new(0.074f, 0.082f, 0.114f, 0.95f);
    public static Color SurfaceHover => new(0.145f, 0.096f, 0.148f, 0.97f);
    public static Color BorderMuted => new(0.54f, 0.58f, 0.72f, 0.18f);
    public static Color BorderBrass => new(0.86f, 0.24f, 0.34f, 0.30f);
    public static Color BorderSelected => new(0.95f, 0.82f, 0.50f, 0.92f);
    public static Color GlowActive => new(0.90f, 0.22f, 0.32f, 1.0f);
    public static Color GlowShiny => new(0.76f, 0.46f, 0.96f, 1.0f);
    public static Color CrimsonTrim => new(0.90f, 0.22f, 0.32f, 0.96f);
    public static Color CrimsonDeadOverlay => new(0.16f, 0.024f, 0.042f, 0.88f);
    public static Color CrimsonButton => new(0.56f, 0.12f, 0.18f, 0.95f);
    public static Color EmeraldButton => new(0.76f, 0.18f, 0.28f, 0.96f);
    public static Color SlateButton => new(0.095f, 0.104f, 0.146f, 0.95f);
    public static Color GoldButton => new(0.42f, 0.32f, 0.14f, 0.95f);
    public static Color TextBright => new(0.95f, 0.95f, 0.97f, 1.0f);
    public static Color TextSoft => new(0.70f, 0.73f, 0.80f, 1.0f);
    public static Color TextSoulCyan => new(0.42f, 0.82f, 0.96f, 1.0f);
    public static Color TextRoyalGold => new(0.96f, 0.83f, 0.52f, 1.0f);
    public static Color TextDanger => new(0.96f, 0.34f, 0.42f, 1.0f);
    public static Color BarHpFill => new(0.90f, 0.20f, 0.30f, 1.0f);
    public static Color BarXpFill => new(0.94f, 0.76f, 0.36f, 1.0f);
    public static Color BarTrack => new(0.018f, 0.020f, 0.032f, 0.92f);

    public static Color GetArchetypeTint(SpiritArchetype arch, bool isVBlood) => isVBlood
        ? new Color(0.92f, 0.22f, 0.32f, 1f)
        : arch switch
        {
            SpiritArchetype.Beast => new Color(0.46f, 0.80f, 0.52f, 1f),
            SpiritArchetype.Undead => new Color(0.42f, 0.80f, 0.82f, 1f),
            SpiritArchetype.Human => new Color(0.88f, 0.74f, 0.46f, 1f),
            SpiritArchetype.Demon => new Color(0.86f, 0.34f, 0.62f, 1f),
            SpiritArchetype.Mechanical => new Color(0.58f, 0.74f, 0.90f, 1f),
            _ => new Color(0.74f, 0.70f, 0.84f, 1f)
        };

    // OBJECT_SAFETY
    public static bool IsUnityAlive(UnityEngine.Object? obj)
    {
        if (ReferenceEquals(obj, null)) return false;
        try { return obj != null && !obj.WasCollected && obj.Pointer != IntPtr.Zero; }
        catch { return false; }
    }

    public static void ApplySprite(Image img, Sprite? sprite)
    {
        if (!IsUnityAlive(img) || !IsUnityAlive(sprite)) return;
        img.sprite = sprite;
        bool hasSlice = sprite!.border.sqrMagnitude > 0.5f;
        img.type = hasSlice ? Image.Type.Sliced : Image.Type.Simple;
        img.preserveAspect = !hasSlice && (sprite == CircleSprite || sprite == OuterRingSprite || sprite == InnerRingSprite);
    }

    // REAL_PORTRAIT_AND_ITEM_EXTRACTION
    public static Sprite? ResolvePortraitSprite(World? clientWorld, int prefabGuid)
    {
        if (prefabGuid == 0) return null;
        if (PortraitCache.TryGetValue(prefabGuid, out var cached))
        {
            if (ReferenceEquals(cached, null)) return null;
            if (IsUnityAlive(cached)) return cached;
            PortraitCache.Remove(prefabGuid);
        }

        if (clientWorld is not { IsCreated: true }) return null;
        try
        {
            var gds = clientWorld.GetExistingSystemManaged(Il2CppType.Of<GameDataSystem>())?.TryCast<GameDataSystem>();
            if (gds != null)
            {
                var reg = gds.ManagedDataRegistry;
                var guid = new PrefabGUID(prefabGuid);
                var mHud = reg.GetOrDefaultWithoutLogging<ManagedCharacterHUD>(guid);
                if (mHud != null && !mHud.WasCollected && mHud.Pointer != IntPtr.Zero && IsUnityAlive(mHud.Icon))
                    return PortraitCache[prefabGuid] = mHud.Icon;

                var vbPortrait = reg.GetOrDefaultWithoutLogging<ServantPortraitData>(guid);
                if (vbPortrait != null && !vbPortrait.WasCollected && vbPortrait.Pointer != IntPtr.Zero)
                {
                    var sp = IsUnityAlive(vbPortrait.VampirePortrait) ? vbPortrait.VampirePortrait : vbPortrait.NormalPortrait;
                    if (IsUnityAlive(sp)) return PortraitCache[prefabGuid] = sp;
                }
            }
        }
        catch { }

        return PortraitCache[prefabGuid] = null;
    }

    public static Sprite? ResolveItemSprite(World? clientWorld, int itemPrefabGuid)
    {
        if (itemPrefabGuid == 0) return null;
        if (ItemIconCache.TryGetValue(itemPrefabGuid, out var cached))
        {
            if (ReferenceEquals(cached, null)) return null;
            if (IsUnityAlive(cached)) return cached;
            ItemIconCache.Remove(itemPrefabGuid);
        }

        if (clientWorld is not { IsCreated: true }) return null;
        try
        {
            var gds = clientWorld.GetExistingSystemManaged(Il2CppType.Of<GameDataSystem>())?.TryCast<GameDataSystem>();
            var mItem = gds?.ManagedDataRegistry.GetOrDefaultWithoutLogging<ManagedItemData>(new PrefabGUID(itemPrefabGuid));
            if (mItem != null && !mItem.WasCollected && mItem.Pointer != IntPtr.Zero && IsUnityAlive(mItem.Icon))
                return ItemIconCache[itemPrefabGuid] = mItem.Icon;
        }
        catch { }

        return ItemIconCache[itemPrefabGuid] = null;
    }

    // FONT_RESOLUTION_AND_HEALING
    public static string ResolvedFontName
    {
        get
        {
            var f = Host.ResolveFont(true);
            return IsUnityAlive(f) ? f!.name : global::AdvancedFollowers.Locale.Get("Varsayılan");
        }
    }

    public static TMP_FontAsset? ResolveGameFont() => Host.ResolveFont(false);

    public static void ReapplyFontScales()
    {
        float scale = Host.FontScale;
        for (int i = ManagedLabels.Count - 1; i >= 0; i--)
        {
            var entry = ManagedLabels[i];
            if (!IsUnityAlive(entry.Label)) { ManagedLabels.RemoveAt(i); continue; }
            entry.Label.fontSize = entry.BasePt * scale;
        }
    }

    public static void RebindAllManagedFonts()
    {
        var disp = Host.ResolveFont(true);
        var body = Host.ResolveFont(false);
        for (int i = ManagedLabels.Count - 1; i >= 0; i--)
        {
            var entry = ManagedLabels[i];
            if (!IsUnityAlive(entry.Label)) { ManagedLabels.RemoveAt(i); continue; }
            var target = entry.DisplayHeader ? (disp ?? body) : (body ?? disp);
            if (IsUnityAlive(target) && entry.Label.font != target)
            {
                entry.Label.font = target;
                if (IsUnityAlive(target!.material)) entry.Label.fontSharedMaterial = target.material;
                entry.Label.SetAllDirty();
            }
        }
    }

    public static void HealFontsRecursive(Transform root)
    {
        if (!IsUnityAlive(root) || ManagedLabels.Count == 0) return;
        bool anyMissing = false;
        for (int i = 0; i < ManagedLabels.Count; i++)
            if (IsUnityAlive(ManagedLabels[i].Label) && !IsUnityAlive(ManagedLabels[i].Label.font)) { anyMissing = true; break; }
        if (!anyMissing) return;

        var disp = Host.ResolveFont(true);
        var body = Host.ResolveFont(false);
        for (int i = ManagedLabels.Count - 1; i >= 0; i--)
        {
            var entry = ManagedLabels[i];
            if (!IsUnityAlive(entry.Label)) { ManagedLabels.RemoveAt(i); continue; }
            if (!IsUnityAlive(entry.Label.font))
            {
                var target = entry.DisplayHeader ? (disp ?? body) : (body ?? disp);
                if (IsUnityAlive(target))
                {
                    entry.Label.font = target;
                    if (IsUnityAlive(target!.material)) entry.Label.fontSharedMaterial = target.material;
                    entry.Label.SetAllDirty();
                }
            }
        }
    }

    // UI_BUILDERS
    public static Image CreatePanel(string name, Transform parent, Sprite sprite, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos; rt.sizeDelta = sizeDelta;
        var img = go.AddComponent<Image>();
        ApplySprite(img, sprite);
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    public static Image CreateRadialGauge(string name, Transform parent, Sprite ringSprite, Color color, Vector2 sizeDelta)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero; rt.sizeDelta = sizeDelta;
        var img = go.AddComponent<Image>();
        img.sprite = ringSprite; img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Radial360; img.fillOrigin = (int)Image.Origin360.Top;
        img.fillClockwise = true; img.fillAmount = 1f; img.color = color; img.raycastTarget = false;
        return img;
    }

    public static TextMeshProUGUI CreateLabel(string name, Transform parent, string text, float fontSize, Color color, TextAlignmentOptions alignment, FontStyles style = FontStyles.Normal, bool wordWrap = false, bool displayHeader = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var rt = go.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero; rt.sizeDelta = Vector2.zero;

        var tmp = go.AddComponent<TextMeshProUGUI>();
        bool useDisp = displayHeader || fontSize >= 14.5f;
        var font = Host.ResolveFont(useDisp);
        if (IsUnityAlive(font))
        {
            tmp.font = font;
            if (IsUnityAlive(font!.material)) tmp.fontSharedMaterial = font.material;
        }

        tmp.text = text; tmp.fontSize = fontSize * Host.FontScale; tmp.color = color;
        tmp.alignment = alignment; tmp.fontStyle = style;
        tmp.enableWordWrapping = wordWrap; tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
        ManagedLabels.Add((tmp, fontSize, useDisp));
        return tmp;
    }

    public static (TextMeshProUGUI Main, TextMeshProUGUI Shadow) CreateShadowedLabel(string name, Transform parent, string initialText, float fontSize, Color color, TextAlignmentOptions alignment, FontStyles style = FontStyles.Bold, bool wrap = false)
    {
        bool useDisp = fontSize >= 14.5f;
        var shadow = CreateLabel(name + "_Shd", parent, initialText, fontSize, new Color(0f, 0f, 0f, 0.90f), alignment, style, wrap, useDisp);
        var main = CreateLabel(name, parent, initialText, fontSize, color, alignment, style, wrap, useDisp);
        shadow.rectTransform.anchoredPosition = new Vector2(1.1f, -1.1f);
        return (main, shadow);
    }

    public static void SetShadowedLabel((TextMeshProUGUI Main, TextMeshProUGUI Shadow) pair, string text, float fontSize, Color color)
    {
        float scaled = fontSize * Host.FontScale;
        pair.Main.text = text; pair.Main.fontSize = scaled; pair.Main.color = color;
        pair.Shadow.text = text; pair.Shadow.fontSize = scaled; pair.Shadow.color = new Color(0f, 0f, 0f, Mathf.Clamp01(color.a * 0.90f));
    }

    public static void Cleanup()
    {
        ManagedLabels.Clear(); PortraitCache.Clear(); ItemIconCache.Clear();
        Host.Cleanup();
        for (int i = 0; i < ProceduralTextures.Count; i++)
            if (IsUnityAlive(ProceduralTextures[i])) UnityEngine.Object.Destroy(ProceduralTextures[i]);
        ProceduralTextures.Clear();
        _frameSprite = _innerSprite = _pillSprite = _circleSprite = _outerRingSprite = _innerRingSprite = _glowSprite = _solidSprite = null;
    }
}

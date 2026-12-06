using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using ProjectM;
using ProjectM.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedLevelHUD.Presentation;

public static class Host
{
    // TURKISH_AND_SYMBOL_GLYPHS
    private const string WarmGlyphSet = "çÇğĞıİöÖşŞüÜâîûÂÎÛ·%0123456789+-*/:()[]#<>.,!?";
    private const string SymbolGlyphSet = "★☆•·▲▼◀▶✓";

    // CACHED_HOST_ASSETS
    private static UICanvasBase? _hudCanvasBase;
    private static CanvasScaler? _hostScaler;
    private static Sprite? _bloodCrest;

    private static TMP_FontAsset? _displayFont;
    private static TMP_FontAsset? _bodyFont;
    private static TMP_FontAsset? _turkishFallbackSerif;
    private static TMP_FontAsset? _turkishFallbackSans;
    private static TMP_FontAsset? _symbolFallback;
    private static readonly HashSet<int> PatchedFontIds = new();

    private static float _nextProbeUnscaledTime;
    private static float _nextCanvasLookupTime;
    private static float _hostFontScale = 1.0f;
    private static bool _hostHudHidden;
    private static bool _fontsScannedOnce;

    public static float FontScale => _hostFontScale;
    public static float HostFontScale => _hostFontScale;
    public static bool IsHostHudHidden => _hostHudHidden;

    public static float EffectiveFontScale(float userFontScale) => Mathf.Clamp(_hostFontScale * userFontScale, 0.74f, 1.60f);

    // ZERO_STUTTER_HOST_SYNC
    public static void SyncWithGameHud(CanvasScaler? modScaler, CanvasGroup? modRootGroup)
    {
        float now = Time.unscaledTime;
        if (now >= _nextProbeUnscaledTime)
        {
            _nextProbeUnscaledTime = now + 0.50f;
            PollCachedHostState(now);
        }

        if (Sprites.IsUnityObjectAlive(modScaler) && Sprites.IsUnityObjectAlive(_hostScaler))
        {
            modScaler!.uiScaleMode = _hostScaler!.uiScaleMode;
            if (_hostScaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
            {
                modScaler.referenceResolution = _hostScaler.referenceResolution;
                modScaler.screenMatchMode = _hostScaler.screenMatchMode;
                modScaler.matchWidthOrHeight = _hostScaler.matchWidthOrHeight;
            }
            else if (_hostScaler.uiScaleMode == CanvasScaler.ScaleMode.ConstantPixelSize)
            {
                modScaler.scaleFactor = _hostScaler.scaleFactor;
            }
        }

        if (Sprites.IsUnityObjectAlive(modRootGroup))
        {
            float fadeBlack = 0f;
            if (Sprites.IsUnityObjectAlive(_hudCanvasBase) && Sprites.IsUnityObjectAlive(_hudCanvasBase!.FadeToBlack))
                fadeBlack = Mathf.Clamp01(_hudCanvasBase.FadeToBlack.alpha);

            float targetAlpha = _hostHudHidden ? 0f : Mathf.Clamp01(1f - fadeBlack * 0.98f);
            modRootGroup!.alpha = Mathf.MoveTowards(modRootGroup.alpha, targetAlpha, Time.unscaledDeltaTime * 7f);
        }
    }

    private static void PollCachedHostState(float now)
    {
        float prevScale = _hostFontScale;
        try
        {
            var cs = SettingsManager.ClientSettings;
            if (cs != null && !cs.WasCollected && cs.Pointer != IntPtr.Zero && cs.Interface != null && !cs.Interface.WasCollected)
            {
                float raw = cs.Interface.FontScaling;
                if (raw >= 0.5f && raw <= 2.5f)
                    _hostFontScale = Mathf.Clamp(raw, 0.78f, 1.45f);
            }
        }
        catch { }

        try
        {
            if (!Sprites.IsUnityObjectAlive(_hudCanvasBase) && now >= _nextCanvasLookupTime)
            {
                _nextCanvasLookupTime = now + 4.0f;
                var found = UnityEngine.Object.FindObjectOfType(Il2CppType.Of<UICanvasBase>())?.TryCast<UICanvasBase>();
                if (Sprites.IsUnityObjectAlive(found))
                {
                    _hudCanvasBase = found;
                    if (Sprites.IsUnityObjectAlive(found!.Canvas))
                        _hostScaler = found.Canvas.GetComponent(Il2CppType.Of<CanvasScaler>())?.TryCast<CanvasScaler>();
                    HarvestOnceFromHud(found);
                }
            }

            if (Sprites.IsUnityObjectAlive(_hudCanvasBase))
            {
                bool hidden = DisableUISettings.GetHideHUD();
                if (Sprites.IsUnityObjectAlive(_hudCanvasBase!.Canvas)) hidden |= !_hudCanvasBase.Canvas.enabled;
                if (Sprites.IsUnityObjectAlive(_hudCanvasBase.HUDParent)) hidden |= !_hudCanvasBase.HUDParent.gameObject.activeInHierarchy;
                _hostHudHidden = hidden;
            }
            else _hostHudHidden = false;
        }
        catch { _hostHudHidden = false; }

        if (Mathf.Abs(prevScale - _hostFontScale) > 0.01f)
            Customization.Layout.NotifyHostScaleChanged();
    }

    private static void HarvestOnceFromHud(UICanvasBase hud)
    {
        try
        {
            if (!Sprites.IsUnityObjectAlive(_bloodCrest) && Sprites.IsUnityObjectAlive(hud.BottomBarParent))
            {
                var bloodComp = hud.BottomBarParent.GetComponentInChildren(Il2CppType.Of<CharacterHUD_BloodComponent>(), true)?.TryCast<CharacterHUD_BloodComponent>();
                if (Sprites.IsUnityObjectAlive(bloodComp) && Sprites.IsUnityObjectAlive(bloodComp!.BloodIcon) && Sprites.IsUnityObjectAlive(bloodComp.BloodIcon.sprite))
                    _bloodCrest = bloodComp.BloodIcon.sprite;
            }

            bool upgraded = false;
            if ((!Sprites.IsFontValid(_bodyFont) || IsLowPriorityBuiltinFont(_bodyFont!.name)) && Sprites.IsUnityObjectAlive(hud.HUDAbilityBarParent))
            {
                var abEntry = hud.HUDAbilityBarParent.GetComponentInChildren(Il2CppType.Of<AbilityBarEntry>(), true)?.TryCast<AbilityBarEntry>();
                if (Sprites.IsUnityObjectAlive(abEntry) && Sprites.IsUnityObjectAlive(abEntry!.KeybindText) && Sprites.IsFontValid(abEntry.KeybindText.font))
                {
                    string fn = abEntry.KeybindText.font.name;
                    if (!IsExcludedFontName(fn))
                    {
                        _bodyFont = EnsureTurkishGlyphSupport(abEntry.KeybindText.font, false);
                        if (!Sprites.IsFontValid(_displayFont) || IsLowPriorityBuiltinFont(_displayFont!.name))
                            _displayFont = _bodyFont;
                        upgraded = true;
                    }
                }
            }

            if (!upgraded && (IsLowPriorityBuiltinFont(_bodyFont?.name ?? string.Empty) || IsLowPriorityBuiltinFont(_displayFont?.name ?? string.Empty)))
            {
                _fontsScannedOnce = false;
                ResolveFont(true);
                ResolveFont(false);
                upgraded = true;
            }

            if (upgraded)
                Sprites.RebindAllManagedFonts();
        }
        catch { }
    }

    public static Sprite GetBloodCrestSprite() => Sprites.IsUnityObjectAlive(_bloodCrest) ? _bloodCrest! : Sprites.CircleSprite;

    // CJK_AND_MAP_SAFE_FONT_RESOLVER
    private static bool IsExcludedFontName(string fn) =>
        fn.StartsWith("ALS_", StringComparison.Ordinal) || fn.StartsWith("AF_", StringComparison.Ordinal) ||
        fn.Contains("JP", StringComparison.OrdinalIgnoreCase) || fn.Contains("KR", StringComparison.OrdinalIgnoreCase) ||
        fn.Contains("SC", StringComparison.OrdinalIgnoreCase) || fn.Contains("TC", StringComparison.OrdinalIgnoreCase) ||
        fn.Contains("CJK", StringComparison.OrdinalIgnoreCase) || fn.Contains("DropShadow Map", StringComparison.OrdinalIgnoreCase);

    private static bool IsLowPriorityBuiltinFont(string fn) =>
        string.IsNullOrEmpty(fn) || fn.Contains("Liberation", StringComparison.OrdinalIgnoreCase);

    public static TMP_FontAsset? ResolveFont(bool displayHeader, Transform? ignoreRoot = null)
    {
        if (displayHeader && Sprites.IsFontValid(_displayFont)) return _displayFont;
        if (!displayHeader && Sprites.IsFontValid(_bodyFont)) return _bodyFont;
        if (_fontsScannedOnce) return displayHeader ? (_displayFont ?? _bodyFont) : (_bodyFont ?? _displayFont);

        _fontsScannedOnce = true;
        try
        {
            var fonts = Resources.FindObjectsOfTypeAll(Il2CppType.Of<TMP_FontAsset>());
            TMP_FontAsset? serifCandidate = null, sansCandidate = null, builtinFallback = null;
            if (fonts != null)
            {
                for (int i = 0; i < fonts.Length; i++)
                {
                    var f = fonts[i]?.TryCast<TMP_FontAsset>();
                    if (!Sprites.IsFontValid(f)) continue;
                    string fn = f!.name;
                    if (IsExcludedFontName(fn)) continue;
                    if (IsLowPriorityBuiltinFont(fn)) { builtinFallback ??= f; continue; }

                    if (fn.Contains("Nocturne", StringComparison.OrdinalIgnoreCase) || fn.Contains("Cinzel", StringComparison.OrdinalIgnoreCase) || fn.Contains("Trajan", StringComparison.OrdinalIgnoreCase))
                        serifCandidate ??= f;
                    else if (fn.Contains("Fira", StringComparison.OrdinalIgnoreCase) || fn.Contains("Source", StringComparison.OrdinalIgnoreCase) || fn.Contains("Roboto", StringComparison.OrdinalIgnoreCase) || fn.Contains("Inter", StringComparison.OrdinalIgnoreCase))
                        sansCandidate ??= f;
                    else
                        sansCandidate ??= f;
                }
            }

            var dispChoice = serifCandidate ?? sansCandidate ?? builtinFallback;
            var bodyChoice = sansCandidate ?? serifCandidate ?? builtinFallback;
            if (Sprites.IsFontValid(dispChoice)) _displayFont = EnsureTurkishGlyphSupport(dispChoice!, true);
            if (Sprites.IsFontValid(bodyChoice)) _bodyFont = EnsureTurkishGlyphSupport(bodyChoice!, false);
        }
        catch { }

        return displayHeader ? (_displayFont ?? _bodyFont) : (_bodyFont ?? _displayFont);
    }

    public static TMP_FontAsset EnsureTurkishGlyphSupport(TMP_FontAsset font, bool serifStyle)
    {
        if (!Sprites.IsFontValid(font)) return font;
        int id = font.GetInstanceID();
        if (PatchedFontIds.Contains(id)) return font;
        PatchedFontIds.Add(id);

        try
        {
            var table = font.fallbackFontAssetTable ?? new Il2CppSystem.Collections.Generic.List<TMP_FontAsset>();
            font.fallbackFontAssetTable = table;

            var trFb = GetOrCreateOsFallback(ref (serifStyle ? ref _turkishFallbackSerif : ref _turkishFallbackSans),
                serifStyle ? "ALS_TurkishFallback_Serif" : "ALS_TurkishFallback_Sans",
                serifStyle ? new[] { "Segoe UI Semibold", "Segoe UI", "Constantia", "Georgia" } : new[] { "Segoe UI", "Calibri", "Tahoma", "Arial" },
                WarmGlyphSet);
            AttachFallbackIfMissing(table, trFb);

            var symFb = GetOrCreateOsFallback(ref _symbolFallback, "ALS_SymbolFallback", new[] { "Segoe UI Symbol", "Arial Unicode MS", "Segoe UI" }, SymbolGlyphSet);
            AttachFallbackIfMissing(table, symFb);
        }
        catch { }

        return font;
    }

    private static void AttachFallbackIfMissing(Il2CppSystem.Collections.Generic.List<TMP_FontAsset> table, TMP_FontAsset? fb)
    {
        if (!Sprites.IsFontValid(fb)) return;
        for (int i = 0; i < table.Count; i++)
            if (table[i] == fb) return;
        table.Add(fb!);
    }

    private static TMP_FontAsset? GetOrCreateOsFallback(ref TMP_FontAsset? cacheSlot, string assetName, string[] candidates, string warmChars)
    {
        if (Sprites.IsFontValid(cacheSlot)) return cacheSlot;
        try
        {
            var il2cppNames = new Il2CppStringArray(candidates.Length);
            for (int i = 0; i < candidates.Length; i++) il2cppNames[i] = candidates[i];

            var osFont = Font.CreateDynamicFontFromOSFont(il2cppNames, 34);
            if (!Sprites.IsUnityObjectAlive(osFont)) return null;
            osFont.hideFlags = HideFlags.DontUnloadUnusedAsset;

            var tmpAsset = TMP_FontAsset.CreateFontAsset(osFont);
            if (!Sprites.IsFontValid(tmpAsset)) return null;
            tmpAsset.name = assetName;
            tmpAsset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            tmpAsset.hideFlags = HideFlags.DontUnloadUnusedAsset;
            tmpAsset.TryAddCharacters(warmChars, true);
            return cacheSlot = tmpAsset;
        }
        catch { return null; }
    }

    public static void Reset()
    {
        _hudCanvasBase = null; _hostScaler = null; _bloodCrest = null;
        _displayFont = null; _bodyFont = null;
        _fontsScannedOnce = false; _nextCanvasLookupTime = 0f;
        PatchedFontIds.Clear();
    }
}

using System;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using UnityEngine;

namespace AdvancedLevelSystem.Hooks;

public static partial class Floating
{
    // PROCEDURAL_GLASS_SPRITES
    private static Sprite EnsureCapsuleSprite()
    {
        if (IsUnityAlive(_capsuleSprite))
            return _capsuleSprite!;

        const int w = 64, h = 32;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontUnloadUnusedAsset
        };

        float r = (h - 2) * 0.5f;
        float halfW = w * 0.5f, halfH = h * 0.5f;
        for (int y = 0; y < h; y++)
        {
            float v = (float)y / (h - 1);
            for (int x = 0; x < w; x++)
            {
                float qx = Mathf.Max(Mathf.Abs(x + 0.5f - halfW) - (halfW - r - 1f), 0f);
                float qy = Mathf.Abs(y + 0.5f - halfH);
                float dist = Mathf.Sqrt(qx * qx + qy * qy) - r;
                float alpha = Mathf.Clamp01(0.85f - dist);
                float rim = dist > -1.35f && dist <= 0.6f ? 1f : 0f;
                float lum = Mathf.Lerp(0.82f, 1.0f, v) + rim * 0.22f;
                tex.SetPixel(x, y, new Color(Mathf.Clamp01(lum), Mathf.Clamp01(lum), Mathf.Clamp01(lum), alpha));
            }
        }

        tex.Apply(false, false);
        _capsuleSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0u, SpriteMeshType.FullRect, new Vector4(16f, 12f, 16f, 12f));
        _capsuleSprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return _capsuleSprite;
    }

    private static Sprite EnsurePipSprite()
    {
        if (IsUnityAlive(_pipSprite))
            return _pipSprite!;

        const int s = 20;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontUnloadUnusedAsset
        };

        float c = s * 0.5f, rad = c - 1.5f;
        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(c, c)) - rad;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(0.9f - d)));
            }
        }

        tex.Apply(false, false);
        _pipSprite = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        _pipSprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return _pipSprite;
    }

    // CJK_AND_MAP_SAFE_FONT_RESOLVER
    private static TMP_FontAsset? ResolveGameFont()
    {
        if (IsUnityAlive(_cachedFont))
            return _cachedFont;

        if (_fontSearchedOnce && IsUnityAlive(TMP_Settings.defaultFontAsset))
            return _cachedFont = AttachTurkishFallback(TMP_Settings.defaultFontAsset);

        _fontSearchedOnce = true;
        try
        {
            var all = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            TMP_FontAsset? preferred = null;
            TMP_FontAsset? fallback = null;
            TMP_FontAsset? builtin = null;
            for (int i = 0; i < all.Length; i++)
            {
                var f = all[i];
                if (!IsUnityAlive(f))
                    continue;
                string fn = f.name;
                if (fn.StartsWith("ALS_", StringComparison.Ordinal) || fn.StartsWith("AF_", StringComparison.Ordinal))
                    continue;
                if (fn.Contains("JP", StringComparison.OrdinalIgnoreCase) || fn.Contains("KR", StringComparison.OrdinalIgnoreCase) ||
                    fn.Contains("SC", StringComparison.OrdinalIgnoreCase) || fn.Contains("TC", StringComparison.OrdinalIgnoreCase) ||
                    fn.Contains("CJK", StringComparison.OrdinalIgnoreCase) || fn.Contains("DropShadow Map", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (fn.Contains("Liberation", StringComparison.OrdinalIgnoreCase))
                {
                    builtin ??= f;
                    continue;
                }

                fallback ??= f;
                if (fn.Contains("Fira", StringComparison.OrdinalIgnoreCase) ||
                    fn.Contains("Source", StringComparison.OrdinalIgnoreCase) ||
                    fn.Contains("Nocturne", StringComparison.OrdinalIgnoreCase))
                {
                    preferred ??= f;
                }
            }

            _cachedFont = AttachTurkishFallback(preferred ?? fallback ?? builtin ?? TMP_Settings.defaultFontAsset);
        }
        catch { }

        return _cachedFont;
    }

    private static TMP_FontAsset? AttachTurkishFallback(TMP_FontAsset? font)
    {
        if (!IsUnityAlive(font))
            return font;

        try
        {
            if (!IsUnityAlive(_turkishFallbackFont))
            {
                var names = new Il2CppStringArray(4);
                names[0] = "Segoe UI"; names[1] = "Calibri"; names[2] = "Tahoma"; names[3] = "Arial";
                var osF = Font.CreateDynamicFontFromOSFont(names, 32);
                if (IsUnityAlive(osF))
                {
                    osF.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    _turkishFallbackFont = TMP_FontAsset.CreateFontAsset(osF);
                    if (IsUnityAlive(_turkishFallbackFont))
                    {
                        _turkishFallbackFont.name = "ALS_OverlayTurkishFallback";
                        _turkishFallbackFont.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                        _turkishFallbackFont.hideFlags = HideFlags.DontUnloadUnusedAsset;
                        _turkishFallbackFont.TryAddCharacters("çÇğĞıİöÖşŞüÜ·+-*/%0123456789()[]#:", true);
                    }
                }
            }

            if (IsUnityAlive(_turkishFallbackFont))
            {
                var tbl = font!.fallbackFontAssetTable ?? new Il2CppSystem.Collections.Generic.List<TMP_FontAsset>();
                font.fallbackFontAssetTable = tbl;
                bool exists = false;
                for (int i = 0; i < tbl.Count; i++)
                    if (tbl[i] == _turkishFallbackFont) exists = true;
                if (!exists)
                    tbl.Add(_turkishFallbackFont!);
            }
        }
        catch { }

        return font;
    }
}

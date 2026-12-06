using System;
using System.Collections.Generic;
using AdvancedFollowers.Companions;
using AdvancedFollowers.Roster;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using ProjectM;
using ProjectM.UI;
using TMPro;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedFollowers.Reliquary;

public static class Host
{
    // TURKISH_AND_SYMBOL_GLYPHS
    private const string WarmGlyphSet = "çÇğĞıİöÖşŞüÜâîûÂÎÛ·%0123456789+-*/:()[]#<>.,!?";
    private const string SymbolGlyphSet = "★☆•·▲▼◀▶✓";

    // CACHED_HOST_UI
    private static UICanvasBase? _hudCanvasBase;
    private static CanvasScaler? _hostScaler;
    private static Sprite? _arcaneCircle;
    private static Sprite? _bloodCrest;

    private static readonly Dictionary<SpiritEquipSlot, Sprite> EquipSilhouettes = new();
    private static readonly Dictionary<SpiritDutyKind, Sprite?> DutySprites = new();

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
    private static bool _assetsScannedOnce;
    private static bool _fontsScannedOnce;

    public static float FontScale => _hostFontScale;
    public static bool HasNativeAssets => Artistry.IsUnityAlive(_bloodCrest) || Artistry.IsUnityAlive(_arcaneCircle);

    // ZERO_STUTTER_HOST_SYNC
    public static void SyncWithGameHud(CanvasScaler? modScaler, CanvasGroup? modRootGroup)
    {
        float now = Time.unscaledTime;
        if (now >= _nextProbeUnscaledTime)
        {
            _nextProbeUnscaledTime = now + 0.50f;
            PollCachedHostState(now);
        }

        if (Artistry.IsUnityAlive(modScaler) && Artistry.IsUnityAlive(_hostScaler))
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

        if (Artistry.IsUnityAlive(modRootGroup))
        {
            float fadeBlack = 0f;
            if (Artistry.IsUnityAlive(_hudCanvasBase) && Artistry.IsUnityAlive(_hudCanvasBase!.FadeToBlack))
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
            if (!Artistry.IsUnityAlive(_hudCanvasBase) && now >= _nextCanvasLookupTime)
            {
                _nextCanvasLookupTime = now + 4.0f;
                var found = UnityEngine.Object.FindObjectOfType(Il2CppType.Of<UICanvasBase>())?.TryCast<UICanvasBase>();
                if (Artistry.IsUnityAlive(found))
                {
                    _hudCanvasBase = found;
                    if (Artistry.IsUnityAlive(found!.Canvas))
                        _hostScaler = found.Canvas.GetComponent(Il2CppType.Of<CanvasScaler>())?.TryCast<CanvasScaler>();
                    HarvestOnceFromHudCanvas(found);
                }
            }

            if (Artistry.IsUnityAlive(_hudCanvasBase))
            {
                bool hidden = DisableUISettings.GetHideHUD();
                if (Artistry.IsUnityAlive(_hudCanvasBase!.Canvas)) hidden |= !_hudCanvasBase.Canvas.enabled;
                if (Artistry.IsUnityAlive(_hudCanvasBase.HUDParent)) hidden |= !_hudCanvasBase.HUDParent.gameObject.activeInHierarchy;
                _hostHudHidden = hidden;
            }
            else _hostHudHidden = false;
        }
        catch { _hostHudHidden = false; }

        if (Mathf.Abs(prevScale - _hostFontScale) > 0.01f)
            Artistry.ReapplyFontScales();
    }

    // ONE_SHOT_ASSET_HARVESTER
    private static void HarvestOnceFromHudCanvas(UICanvasBase hud)
    {
        if (_assetsScannedOnce) return;
        _assetsScannedOnce = true;

        try
        {
            var invs = Resources.FindObjectsOfTypeAll(Il2CppType.Of<InventorySubMenu>());
            if (invs != null)
            {
                for (int i = 0; i < invs.Length; i++)
                {
                    var inv = invs[i]?.TryCast<InventorySubMenu>();
                    if (!Artistry.IsUnityAlive(inv)) continue;
                    TryStoreSilhouette(SpiritEquipSlot.Headgear, inv!.Sprite_Head);
                    TryStoreSilhouette(SpiritEquipSlot.Chest, inv.Sprite_Chest);
                    TryStoreSilhouette(SpiritEquipSlot.Legs, inv.Sprite_Legs);
                    TryStoreSilhouette(SpiritEquipSlot.Footgear, inv.Sprite_Feet);
                    TryStoreSilhouette(SpiritEquipSlot.Cloak, inv.Sprite_Cloak);
                    TryStoreSilhouette(SpiritEquipSlot.Gloves, inv.Sprite_Gloves);
                    TryStoreSilhouette(SpiritEquipSlot.Weapon, inv.Sprite_Weapon);
                    TryStoreSilhouette(SpiritEquipSlot.MagicSource, inv.Sprite_Grimoire);
                }
            }

            var sbs = Resources.FindObjectsOfTypeAll(Il2CppType.Of<SpellbookMenu>());
            if (sbs != null)
            {
                for (int i = 0; i < sbs.Length; i++)
                {
                    var sb = sbs[i]?.TryCast<SpellbookMenu>();
                    if (Artistry.IsUnityAlive(sb) && !Artistry.IsUnityAlive(_arcaneCircle) && Artistry.IsUnityAlive(sb!.CircleImage) && Artistry.IsUnityAlive(sb.CircleImage.sprite))
                        _arcaneCircle = sb.CircleImage.sprite;
                }
            }

            bool upgraded = false;
            if ((!Artistry.IsUnityAlive(_bodyFont) || IsLowPriorityBuiltinFont(_bodyFont!.name)) && Artistry.IsUnityAlive(hud.HUDAbilityBarParent))
            {
                var abEntry = hud.HUDAbilityBarParent.GetComponentInChildren(Il2CppType.Of<AbilityBarEntry>(), true)?.TryCast<AbilityBarEntry>();
                if (Artistry.IsUnityAlive(abEntry) && Artistry.IsUnityAlive(abEntry!.KeybindText) && Artistry.IsUnityAlive(abEntry.KeybindText.font))
                {
                    if (!IsExcludedFontName(abEntry.KeybindText.font.name))
                    {
                        _bodyFont = EnsureTurkishGlyphSupport(abEntry.KeybindText.font, false);
                        if (!Artistry.IsUnityAlive(_displayFont) || IsLowPriorityBuiltinFont(_displayFont!.name))
                            _displayFont = _bodyFont;
                        upgraded = true;
                    }
                }
            }

            if (upgraded)
                Artistry.RebindAllManagedFonts();

            if (!Artistry.IsUnityAlive(_bloodCrest) && Artistry.IsUnityAlive(hud.BottomBarParent))
            {
                var bloodComp = hud.BottomBarParent.GetComponentInChildren(Il2CppType.Of<CharacterHUD_BloodComponent>(), true)?.TryCast<CharacterHUD_BloodComponent>();
                if (Artistry.IsUnityAlive(bloodComp) && Artistry.IsUnityAlive(bloodComp!.BloodIcon) && Artistry.IsUnityAlive(bloodComp.BloodIcon.sprite))
                    _bloodCrest = bloodComp.BloodIcon.sprite;
            }
        }
        catch { }
    }

    private static void TryStoreSilhouette(SpiritEquipSlot slot, Sprite? sp)
    {
        if (Artistry.IsUnityAlive(sp)) EquipSilhouettes[slot] = sp!;
    }

    // OBSIDIAN_SPRITE_ACCESSORS
    public static Sprite GetSlotFrameSprite(bool focused) => focused ? Artistry.FrameSprite : Artistry.InnerSprite;
    public static Sprite? GetEquipSilhouette(SpiritEquipSlot slot) => EquipSilhouettes.TryGetValue(slot, out var sp) && Artistry.IsUnityAlive(sp) ? sp : null;
    public static Sprite GetKeycapSprite() => Artistry.PillSprite;
    public static Sprite GetArcaneCircleSprite() => Artistry.IsUnityAlive(_arcaneCircle) ? _arcaneCircle! : Artistry.OuterRingSprite;
    public static Sprite GetBloodCrestSprite() => Artistry.IsUnityAlive(_bloodCrest) ? _bloodCrest! : Artistry.CircleSprite;
    public static Sprite GetWindowFrameSprite() => Artistry.FrameSprite;

    public static Sprite? GetDutySprite(World? clientWorld, SpiritDutyKind duty)
    {
        if (duty == SpiritDutyKind.None) return null;
        if (DutySprites.TryGetValue(duty, out var cached) && Artistry.IsUnityAlive(cached)) return cached;
        if (clientWorld is not { IsCreated: true }) return null;

        string itemPrefab = duty switch
        {
            SpiritDutyKind.CastleWork => "Item_Ingredient_StoneBrick",
            SpiritDutyKind.WoodExpedition => "Item_Ingredient_Wood",
            SpiritDutyKind.MineralExpedition => "Item_Ingredient_CopperOre",
            SpiritDutyKind.HerbExpedition => "Item_Ingredient_Plant_BloodRose",
            _ => "Item_Ingredient_BloodEssence_T01"
        };

        if (Auras.TryFindItemGuidByName(clientWorld, itemPrefab, out var guid))
        {
            var sp = Artistry.ResolveItemSprite(clientWorld, guid._Value);
            if (Artistry.IsUnityAlive(sp)) return DutySprites[duty] = sp;
        }
        return null;
    }

    // CJK_AND_MAP_SAFE_FONT_RESOLVER
    private static bool IsExcludedFontName(string fn) =>
        fn.StartsWith("ALS_", StringComparison.Ordinal) || fn.StartsWith("AF_", StringComparison.Ordinal) ||
        fn.Contains("JP", StringComparison.OrdinalIgnoreCase) || fn.Contains("KR", StringComparison.OrdinalIgnoreCase) ||
        fn.Contains("SC", StringComparison.OrdinalIgnoreCase) || fn.Contains("TC", StringComparison.OrdinalIgnoreCase) ||
        fn.Contains("CJK", StringComparison.OrdinalIgnoreCase) || fn.Contains("DropShadow Map", StringComparison.OrdinalIgnoreCase);

    private static bool IsLowPriorityBuiltinFont(string fn) =>
        string.IsNullOrEmpty(fn) || fn.Contains("Liberation", StringComparison.OrdinalIgnoreCase);

    public static TMP_FontAsset? ResolveFont(bool displayHeader)
    {
        if (displayHeader && Artistry.IsUnityAlive(_displayFont)) return _displayFont;
        if (!displayHeader && Artistry.IsUnityAlive(_bodyFont)) return _bodyFont;
        if (_fontsScannedOnce) return displayHeader ? (_displayFont ?? _bodyFont) : (_bodyFont ?? _displayFont);

        _fontsScannedOnce = true;
        try
        {
            var allFonts = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
            TMP_FontAsset? serifCandidate = null, sansCandidate = null, builtinFallback = null;
            for (int i = 0; i < allFonts.Length; i++)
            {
                var f = allFonts[i];
                if (!Artistry.IsUnityAlive(f)) continue;
                string fn = f.name;
                if (IsExcludedFontName(fn)) continue;
                if (IsLowPriorityBuiltinFont(fn)) { builtinFallback ??= f; continue; }

                if (fn.Contains("Nocturne", StringComparison.OrdinalIgnoreCase) || fn.Contains("Cinzel", StringComparison.OrdinalIgnoreCase) || fn.Contains("Trajan", StringComparison.OrdinalIgnoreCase))
                    serifCandidate ??= f;
                else if (fn.Contains("Fira", StringComparison.OrdinalIgnoreCase) || fn.Contains("Source", StringComparison.OrdinalIgnoreCase) || fn.Contains("Roboto", StringComparison.OrdinalIgnoreCase) || fn.Contains("Inter", StringComparison.OrdinalIgnoreCase))
                    sansCandidate ??= f;
                else
                    sansCandidate ??= f;
            }

            var dispChoice = serifCandidate ?? sansCandidate ?? builtinFallback;
            var bodyChoice = sansCandidate ?? serifCandidate ?? builtinFallback;
            if (Artistry.IsUnityAlive(dispChoice)) _displayFont = EnsureTurkishGlyphSupport(dispChoice!, true);
            if (Artistry.IsUnityAlive(bodyChoice)) _bodyFont = EnsureTurkishGlyphSupport(bodyChoice!, false);
        }
        catch { }

        return displayHeader ? (_displayFont ?? _bodyFont) : (_bodyFont ?? _displayFont);
    }

    public static TMP_FontAsset EnsureTurkishGlyphSupport(TMP_FontAsset font, bool serifStyle)
    {
        if (!Artistry.IsUnityAlive(font)) return font;
        int id = font.GetInstanceID();
        if (PatchedFontIds.Contains(id)) return font;
        PatchedFontIds.Add(id);

        try
        {
            var table = font.fallbackFontAssetTable ?? new Il2CppSystem.Collections.Generic.List<TMP_FontAsset>();
            font.fallbackFontAssetTable = table;

            var trFb = GetOrCreateOsFallback(ref (serifStyle ? ref _turkishFallbackSerif : ref _turkishFallbackSans),
                serifStyle ? "AF_TurkishFallback_Serif" : "AF_TurkishFallback_Sans",
                serifStyle ? new[] { "Segoe UI Semibold", "Segoe UI", "Constantia", "Georgia" } : new[] { "Segoe UI", "Calibri", "Tahoma", "Arial" },
                WarmGlyphSet);
            AttachFallbackIfMissing(table, trFb);

            var symFb = GetOrCreateOsFallback(ref _symbolFallback, "AF_SymbolFallback", new[] { "Segoe UI Symbol", "Arial Unicode MS", "Segoe UI" }, SymbolGlyphSet);
            AttachFallbackIfMissing(table, symFb);
        }
        catch { }

        return font;
    }

    private static void AttachFallbackIfMissing(Il2CppSystem.Collections.Generic.List<TMP_FontAsset> table, TMP_FontAsset? fb)
    {
        if (!Artistry.IsUnityAlive(fb)) return;
        for (int i = 0; i < table.Count; i++)
            if (table[i] == fb) return;
        table.Add(fb!);
    }

    private static TMP_FontAsset? GetOrCreateOsFallback(ref TMP_FontAsset? cacheSlot, string assetName, string[] candidates, string warmChars)
    {
        if (Artistry.IsUnityAlive(cacheSlot)) return cacheSlot;
        try
        {
            var il2cppNames = new Il2CppStringArray(candidates.Length);
            for (int i = 0; i < candidates.Length; i++) il2cppNames[i] = candidates[i];

            var osFont = Font.CreateDynamicFontFromOSFont(il2cppNames, 34);
            if (!Artistry.IsUnityAlive(osFont)) return null;
            osFont.hideFlags = HideFlags.DontUnloadUnusedAsset;

            var tmpAsset = TMP_FontAsset.CreateFontAsset(osFont);
            if (!Artistry.IsUnityAlive(tmpAsset)) return null;
            tmpAsset.name = assetName;
            tmpAsset.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            tmpAsset.hideFlags = HideFlags.DontUnloadUnusedAsset;
            tmpAsset.TryAddCharacters(warmChars, true);
            return cacheSlot = tmpAsset;
        }
        catch { return null; }
    }

    public static void Cleanup()
    {
        _hudCanvasBase = null; _hostScaler = null; _displayFont = null; _bodyFont = null;
        _assetsScannedOnce = false; _fontsScannedOnce = false; _nextCanvasLookupTime = 0f;
        EquipSilhouettes.Clear(); DutySprites.Clear(); PatchedFontIds.Clear();
    }
}

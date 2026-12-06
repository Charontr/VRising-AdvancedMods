using System;
using AdvancedLevelSystem.Engine;
using Il2CppInterop.Runtime;
using ProjectM;
using ProjectM.Network;
using ProjectM.UI;
using TMPro;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedLevelSystem.Hooks;

public static partial class Floating
{
    // OVERLAY_STATE
    private static GameObject? _canvasRoot;
    private static RectTransform? _canvasRect;
    private static CanvasScaler? _canvasScaler;
    private static UICanvasBase? _cachedUiBase;
    private static CanvasScaler? _cachedHostScaler;
    private static TMP_FontAsset? _cachedFont;
    private static TMP_FontAsset? _turkishFallbackFont;
    private static Sprite? _capsuleSprite;
    private static Sprite? _pipSprite;
    private static Camera? _cachedCamera;
    private static float _nextCameraProbeTime;
    private static float _nextHostSyncTime;
    private static float _nextUiBaseLookupTime;
    private static float _cachedHostFontScale = 1.0f;
    private static bool _fontSearchedOnce;

    private static World? _cachedWorld;
    private static EntityQuery _localCharQuery;
    private static bool _queriesReady;

    // CAMERA_AND_CANVAS_SETUP
    private static Camera? ResolveActiveCamera()
    {
        if (IsUnityAlive(_cachedCamera) && _cachedCamera!.enabled && _cachedCamera.gameObject.activeInHierarchy)
            return _cachedCamera;

        float now = Time.unscaledTime;
        if (now < _nextCameraProbeTime)
            return null;

        _nextCameraProbeTime = now + 2.0f;
        try
        {
            var mainCam = Camera.main;
            if (IsUnityAlive(mainCam) && mainCam!.enabled)
                return _cachedCamera = mainCam;

            var allCams = UnityEngine.Object.FindObjectsOfType<Camera>();
            Camera? best = null;
            int bestWidth = 0;
            for (int i = 0; i < allCams.Length; i++)
            {
                var c = allCams[i];
                if (!IsUnityAlive(c) || !c.enabled || !c.gameObject.activeInHierarchy)
                    continue;
                if (c.pixelWidth > bestWidth) { bestWidth = c.pixelWidth; best = c; }
            }

            _cachedCamera = best;
        }
        catch { }

        return _cachedCamera;
    }

    private static bool EnsureOverlayCanvas()
    {
        if (IsUnityAlive(_canvasRoot) && IsUnityAlive(_canvasRect) && Slots[0] != null && IsUnityAlive(Slots[0].Root))
        {
            SyncOverlayHostScale();
            return true;
        }

        if (IsUnityAlive(_canvasRoot))
            UnityEngine.Object.Destroy(_canvasRoot);

        var root = new GameObject("ALS_FloatingOverlayCanvas");
        UnityEngine.Object.DontDestroyOnLoad(root);
        root.hideFlags = HideFlags.HideAndDontSave;

        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 29100;

        _canvasScaler = root.AddComponent<CanvasScaler>();
        _canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        _canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
        _canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        _canvasScaler.matchWidthOrHeight = 0.5f;

        _canvasRoot = root;
        _canvasRect = root.GetComponent<RectTransform>();
        SyncOverlayHostScale();

        var font = ResolveGameFont();
        var capSpr = EnsureCapsuleSprite();
        var pipSpr = EnsurePipSprite();
        for (int i = 0; i < PoolCapacity; i++)
            Slots[i] = CreateFloatingSlot(root.transform, i, font, capSpr, pipSpr);

        return true;
    }

    private static float ResolveHostFontScale() => _cachedHostFontScale;

    private static void SyncOverlayHostScale()
    {
        float now = Time.unscaledTime;
        if (now < _nextHostSyncTime)
            return;

        _nextHostSyncTime = now + 1.5f;
        try
        {
            var cs = SettingsManager.ClientSettings;
            if (cs != null && !cs.WasCollected && cs.Pointer != IntPtr.Zero && cs.Interface != null && !cs.Interface.WasCollected)
            {
                float fs = cs.Interface.FontScaling;
                if (fs >= 0.5f && fs <= 2.5f)
                    _cachedHostFontScale = Mathf.Clamp(fs, 0.80f, 1.45f);
            }

            if (!IsUnityAlive(_cachedUiBase) && now >= _nextUiBaseLookupTime)
            {
                _nextUiBaseLookupTime = now + 4.0f;
                _cachedUiBase = UnityEngine.Object.FindObjectOfType(Il2CppType.Of<UICanvasBase>())?.TryCast<UICanvasBase>();
                if (IsUnityAlive(_cachedUiBase) && IsUnityAlive(_cachedUiBase!.Canvas))
                    _cachedHostScaler = _cachedUiBase.Canvas.GetComponent(Il2CppType.Of<CanvasScaler>())?.TryCast<CanvasScaler>();
            }

            if (IsUnityAlive(_canvasRoot))
                _canvasRoot!.SetActive(!DisableUISettings.GetHideHUD() && !DisableUISettings.GetHideSCT());

            if (IsUnityAlive(_cachedHostScaler) && IsUnityAlive(_canvasScaler) && _cachedHostScaler!.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
            {
                _canvasScaler!.referenceResolution = _cachedHostScaler.referenceResolution;
                _canvasScaler.screenMatchMode = _cachedHostScaler.screenMatchMode;
                _canvasScaler.matchWidthOrHeight = _cachedHostScaler.matchWidthOrHeight;
            }
        }
        catch { }
    }

    // CAPSULE_SLOT_BUILDER
    private static FloatingSlot CreateFloatingSlot(Transform parent, int idx, TMP_FontAsset? font, Sprite capSpr, Sprite pipSpr)
    {
        var holder = new GameObject($"FloatChip_{idx}");
        holder.transform.SetParent(parent, false);
        var rt = holder.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(180f, 26f);

        var pillGo = new GameObject("Backdrop");
        pillGo.transform.SetParent(holder.transform, false);
        var pRt = pillGo.AddComponent<RectTransform>();
        pRt.anchorMin = Vector2.zero; pRt.anchorMax = Vector2.one;
        pRt.offsetMin = pRt.offsetMax = Vector2.zero;
        var pillImg = pillGo.AddComponent<Image>();
        pillImg.sprite = capSpr;
        pillImg.type = Image.Type.Sliced;
        pillImg.raycastTarget = false;

        var lineGo = new GameObject("AccentLine");
        lineGo.transform.SetParent(pillGo.transform, false);
        var lRt = lineGo.AddComponent<RectTransform>();
        lRt.anchorMin = new Vector2(0.14f, 0f); lRt.anchorMax = new Vector2(0.86f, 0f);
        lRt.pivot = new Vector2(0.5f, 0f); lRt.anchoredPosition = new Vector2(0f, 1.2f); lRt.sizeDelta = new Vector2(0f, 1.5f);
        var lineImg = lineGo.AddComponent<Image>();
        lineImg.raycastTarget = false;

        var pipGo = new GameObject("AccentPip");
        pipGo.transform.SetParent(pillGo.transform, false);
        var pipRt = pipGo.AddComponent<RectTransform>();
        pipRt.anchorMin = pipRt.anchorMax = new Vector2(0f, 0.5f);
        pipRt.pivot = new Vector2(0f, 0.5f); pipRt.anchoredPosition = new Vector2(9f, 0f); pipRt.sizeDelta = new Vector2(6.5f, 6.5f);
        var pipImg = pipGo.AddComponent<Image>();
        pipImg.sprite = pipSpr;
        pipImg.preserveAspect = true;
        pipImg.raycastTarget = false;

        var shadowGo = new GameObject("Shadow");
        shadowGo.transform.SetParent(holder.transform, false);
        var sRt = shadowGo.AddComponent<RectTransform>();
        sRt.anchorMin = Vector2.zero; sRt.anchorMax = Vector2.one;
        sRt.offsetMin = new Vector2(21f, 0f); sRt.offsetMax = new Vector2(-11f, 0f); sRt.anchoredPosition = new Vector2(1.1f, -1.1f);
        var shadowTmp = shadowGo.AddComponent<TextMeshProUGUI>();
        ConfigureTmp(shadowTmp, font);

        var mainGo = new GameObject("Main");
        mainGo.transform.SetParent(holder.transform, false);
        var mRt = mainGo.AddComponent<RectTransform>();
        mRt.anchorMin = Vector2.zero; mRt.anchorMax = Vector2.one;
        mRt.offsetMin = new Vector2(20f, 0f); mRt.offsetMax = new Vector2(-12f, 0f);
        var mainTmp = mainGo.AddComponent<TextMeshProUGUI>();
        ConfigureTmp(mainTmp, font);

        holder.SetActive(false);
        return new FloatingSlot
        {
            Root = holder, Rect = rt, Backdrop = pillImg, AccentLine = lineImg,
            Pip = pipImg, ShadowLabel = shadowTmp, MainLabel = mainTmp
        };
    }

    private static void ConfigureTmp(TextMeshProUGUI tmp, TMP_FontAsset? font)
    {
        if (IsUnityAlive(font))
        {
            tmp.font = font;
            if (IsUnityAlive(font!.material)) tmp.fontSharedMaterial = font.material;
        }
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableWordWrapping = false;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
    }

    // ECS_AND_POOL_HELPERS
    private static int FindAvailableSlotIndex(float now)
    {
        int oldestIdx = 0;
        float oldestAge = -1f;
        for (int i = 0; i < PoolCapacity; i++)
        {
            if (!Slots[i].Active) return i;
            float age = now - Slots[i].SpawnUnscaledTime;
            if (age > oldestAge) { oldestAge = age; oldestIdx = i; }
        }
        return oldestIdx;
    }

    private static bool HasAnyActiveSlot()
    {
        for (int i = 0; i < PoolCapacity; i++)
            if (Slots[i] is { Active: true }) return true;
        return false;
    }

    private static void EnsureClientQuery(World world, EntityManager em)
    {
        if (_cachedWorld != world || !_queriesReady)
        {
            _cachedWorld = world;
            _localCharQuery = Runtime.CreateQuery<LocalCharacter>(em);
            _queriesReady = true;
        }
    }

    private static bool TryGetLocalCharacter(EntityManager em, out ulong platformId, out float3 position)
    {
        platformId = 0;
        position = float3.zero;
        if (_localCharQuery.IsEmptyIgnoreFilter) return false;

        Entity localEntity;
        var arr = _localCharQuery.ToEntityArray(Allocator.Temp);
        try
        {
            if (arr.Length == 0) return false;
            localEntity = arr[0];
        }
        finally { if (arr.IsCreated) arr.Dispose(); }

        if (!Runtime.TryReadPosition(em, localEntity, out position)) return false;
        if (Runtime.TryRead<PlayerCharacter>(em, localEntity, out var pc) && Runtime.TryRead<User>(em, pc.UserEntity, out var user))
            platformId = user.PlatformId;

        return true;
    }

    private static bool IsUnityAlive(UnityEngine.Object? obj)
    {
        if (ReferenceEquals(obj, null)) return false;
        try { return obj != null && !obj.WasCollected && obj.Pointer != IntPtr.Zero; }
        catch { return false; }
    }

    public static void Reset()
    {
        Inbox.Clear();
        PendingQueue.Clear();
        if (IsUnityAlive(_canvasRoot)) UnityEngine.Object.Destroy(_canvasRoot);
        _canvasRoot = null; _canvasRect = null; _canvasScaler = null;
        _cachedUiBase = null; _cachedHostScaler = null; _cachedFont = null;
        _cachedCamera = null; _cachedWorld = null; _queriesReady = false;
        _fontSearchedOnce = false; _nextUiBaseLookupTime = 0f;
        Array.Clear(Slots, 0, Slots.Length);
    }
}

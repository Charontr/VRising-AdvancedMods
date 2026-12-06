using AdvancedFollowers.Companions;
using System;
using AdvancedFollowers.Lexicon;
using AdvancedFollowers.Roster;
using AdvancedFollowers.Tuning;
using BepInEx.Logging;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using ProjectM;
using ProjectM.Network;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedFollowers.Reliquary;

// CLIENT_HUD_ORCHESTRATOR
[HarmonyPatch(typeof(ClientBootstrapSystem), nameof(ClientBootstrapSystem.OnUpdate))]
public static class Overseer
{
    public static ManualLogSource? Log { get; set; }
    public static bool IsModalOpen => _grimoire is { IsOpen: true };

    private static GameObject? _canvasRoot;
    private static CanvasScaler? _canvasScaler;
    private static CanvasGroup? _rootCanvasGroup;
    private static Hotbar? _hotbar;
    private static Grimoire? _grimoire;
    private static World? _cachedWorld;
    private static EntityQuery _localPlayerQuery;
    private static bool _queryReady;
    private static bool _initialSyncSent;
    private static float _nextFontHealCheck;

    [HarmonyPostfix]
    public static void Postfix(ClientBootstrapSystem __instance)
    {
        try
        {
            var world = __instance.World;
            bool inWorld = TryResolveClientPlayer(world, __instance.EntityManager, out ulong platformId);

            if (!inWorld)
            {
                _initialSyncSent = false;
                Shield.Reset();
                if (Artistry.IsUnityAlive(_canvasRoot))
                {
                    _hotbar?.Refresh(false, null);
                    _grimoire?.Refresh(false, null);
                }

                return;
            }

            if (!EnsureCanvas())
                return;

            Host.SyncWithGameHud(_canvasScaler, _rootCanvasGroup);

            Shield.RefreshNativeMenuState(world);
            if (Shield.IsNativeMenuOpen && _grimoire!.IsOpen)
                _grimoire.Close();

            float now = Time.unscaledTime;
            if (now >= _nextFontHealCheck)
            {
                _nextFontHealCheck = now + 5.0f;
                Artistry.HealFontsRecursive(_canvasRoot!.transform);
            }

            if (!_initialSyncSent)
            {
                _initialSyncSent = true;
                Keybinds.SendServerAction(world, "sync");
            }

            Vault.PollClientSnapshot(Knobs.Instance.DataDirectory, platformId);

            Keybinds.Tick(
                world,
                () => _grimoire!.Toggle(),
                () =>
                {
                    if (_grimoire!.IsOpen)
                        _grimoire.Close();
                });

            _hotbar!.Refresh(true, world);
            _grimoire!.Refresh(true, world);
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Phrases.Turkish, Phrases.RuntimeWarn, nameof(Overseer), ex.Message));
        }
    }

    private static bool EnsureCanvas()
    {
        if (Artistry.IsUnityAlive(_canvasRoot) && _hotbar != null && _grimoire != null)
            return true;

        Keybinds.ClearRegistrations();

        var root = new GameObject("AdvancedFollowers_Canvas");
        UnityEngine.Object.DontDestroyOnLoad(root);
        root.hideFlags = HideFlags.HideAndDontSave;

        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 29450;

        _canvasScaler = root.AddComponent<CanvasScaler>();
        _canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        _canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
        _canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        _canvasScaler.matchWidthOrHeight = 0.5f;

        _rootCanvasGroup = root.AddComponent<CanvasGroup>();
        _rootCanvasGroup.alpha = 1f;
        Host.SyncWithGameHud(_canvasScaler, _rootCanvasGroup);

        var hotbar = new Hotbar(root.transform);
        var grimRef = new Grimoire(root.transform, hotbar);
        hotbar.OnOpenPanelRequested = () => grimRef.Toggle();

        _canvasRoot = root;
        _hotbar = hotbar;
        _grimoire = grimRef;

        Log?.LogInfo(string.Format(Phrases.Turkish, Phrases.ClientHudCreated, Artistry.ResolvedFontName));
        return true;
    }

    private static bool TryResolveClientPlayer(World? world, EntityManager em, out ulong platformId)
    {
        platformId = 0;
        if (world is not { IsCreated: true } || !world.Name.StartsWith("Client", StringComparison.Ordinal))
            return false;

        if (!_queryReady || _cachedWorld != world)
        {
            var arr = new Il2CppStructArray<ComponentType>(2);
            arr[0] = new ComponentType(Il2CppType.Of<LocalCharacter>(), ComponentType.AccessMode.ReadOnly);
            arr[1] = new ComponentType(Il2CppType.Of<PlayerCharacter>(), ComponentType.AccessMode.ReadOnly);
            _localPlayerQuery = em.CreateEntityQuery(arr);
            _cachedWorld = world;
            _queryReady = true;
        }

        if (_localPlayerQuery.IsEmptyIgnoreFilter)
            return false;

        var entities = _localPlayerQuery.ToEntityArray(Allocator.Temp);
        try
        {
            if (entities.Length == 0)
                return false;

            Entity localChar = entities[0];
            if (!Bridge.Has<PlayerCharacter>(em, localChar))
                return false;

            var pc = em.GetComponentData<PlayerCharacter>(localChar);
            if (pc.UserEntity != Entity.Null && em.Exists(pc.UserEntity) && Bridge.Has<User>(em, pc.UserEntity))
            {
                var u = em.GetComponentData<User>(pc.UserEntity);
                platformId = u.PlatformId;
            }

            return true;
        }
        finally
        {
            if (entities.IsCreated)
                entities.Dispose();
        }
    }

    public static void Reset()
    {
        Shield.Reset();
        Keybinds.ClearRegistrations();
        if (Artistry.IsUnityAlive(_canvasRoot))
            UnityEngine.Object.Destroy(_canvasRoot);

        _canvasRoot = null;
        _canvasScaler = null;
        _rootCanvasGroup = null;
        _hotbar = null;
        _grimoire = null;
        _cachedWorld = null;
        _queryReady = false;
        _initialSyncSent = false;
        Artistry.Cleanup();
    }
}

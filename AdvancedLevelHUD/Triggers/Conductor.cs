using System;
using AdvancedLevelHUD.Customization;
using AdvancedLevelHUD.Presentation;
using AdvancedLevelHUD.Snapshots;
using AdvancedLevelHUD.Vocabulary;
using BepInEx.Logging;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using ProjectM;
using ProjectM.Network;
using ProjectM.UI;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedLevelHUD.Triggers;

// CLIENT_HUD_ORCHESTRATOR_HOOK
[HarmonyPatch(typeof(ClientBootstrapSystem), nameof(ClientBootstrapSystem.OnUpdate))]
public static class Conductor
{
    public static ManualLogSource? Log { get; set; }
    public static bool IsModalOpen => _dashboard is { IsOpen: true };

    private static GameObject? _canvasRoot;
    private static CanvasScaler? _canvasScaler;
    private static CanvasGroup? _rootCanvasGroup;
    private static Tracker? _tracker;
    private static Dashboard? _dashboard;
    private static World? _cachedWorld;
    private static EntityQuery _localCharQuery;
    private static bool _queryCreated;
    private static float _nextFontCheckTime;

    [HarmonyPostfix]
    public static void Postfix(ClientBootstrapSystem __instance)
    {
        try
        {
            var world = __instance.World;
            bool inWorld = TryResolveLocalPlayer(world, __instance.EntityManager, out ulong platformId, out string charName);

            if (!inWorld)
            {
                Shield.Reset();
                if (Sprites.IsUnityObjectAlive(_canvasRoot))
                {
                    _tracker?.Refresh(false, null);
                    _dashboard?.Refresh(false, null);
                }
                return;
            }

            if (!EnsureCanvasHierarchy())
                return;

            Host.SyncWithGameHud(_canvasScaler, _rootCanvasGroup);

            Shield.RefreshNativeMenuState(world);
            if (Shield.IsNativeMenuOpen && _dashboard!.IsOpen)
                _dashboard.Close();

            float now = Time.unscaledTime;
            if (now >= _nextFontCheckTime)
            {
                _nextFontCheckTime = now + 5.0f;
                Sprites.ValidateAndHealFonts(_canvasRoot!.transform);
            }

            Reader.PollIfNeeded(platformId, charName);
            Pointer.Tick(
                world,
                Layout.GetToggleKeyCode(),
                () => _dashboard!.Toggle(),
                () =>
                {
                    if (_dashboard!.IsOpen)
                        _dashboard.Close();
                });

            _tracker!.Refresh(true, world);
            _dashboard!.Refresh(true, world);
        }
        catch (Exception ex)
        {
            Log?.LogWarning(string.Format(Captions.Turkish, Captions.HudWarning, nameof(Conductor), ex.Message));
        }
    }

    private static bool EnsureCanvasHierarchy()
    {
        if (Sprites.IsUnityObjectAlive(_canvasRoot) && _tracker != null && _dashboard != null)
            return true;

        var font = Sprites.ResolveGameFont();
        if (!Sprites.IsFontValid(font))
            return false;

        Pointer.Reset();
        Sprites.ClearManagedLabels();

        _canvasRoot = new GameObject("AdvancedLevelHUD_Canvas");
        UnityEngine.Object.DontDestroyOnLoad(_canvasRoot);

        var canvas = Sprites.AddNativeComponent<Canvas>(_canvasRoot);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 550;

        _canvasScaler = Sprites.AddNativeComponent<CanvasScaler>(_canvasRoot);
        _canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        _canvasScaler.referenceResolution = new Vector2(1920f, 1080f);
        _canvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        _canvasScaler.matchWidthOrHeight = 0.5f;

        _rootCanvasGroup = Sprites.AddNativeComponent<CanvasGroup>(_canvasRoot);
        _rootCanvasGroup.alpha = 1f;

        Sprites.AddNativeComponent<GraphicRaycaster>(_canvasRoot);
        Host.SyncWithGameHud(_canvasScaler, _rootCanvasGroup);

        _dashboard = new Dashboard(_canvasRoot.transform);
        _tracker = new Tracker(_canvasRoot.transform, branchKey =>
        {
            if (_dashboard.IsOpen)
                _dashboard.Close();
            else
                _dashboard.OpenBranch(branchKey);
        });

        Log?.LogInfo(string.Format(Captions.Turkish, Captions.HudCanvasCreated, font!.name));
        return true;
    }

    private static bool TryResolveLocalPlayer(World? world, EntityManager em, out ulong platformId, out string characterName)
    {
        platformId = 0;
        characterName = string.Empty;

        if (world is not { IsCreated: true })
            return false;

        if (_cachedWorld != world || !_queryCreated)
        {
            _cachedWorld = world;
            var arr = new Il2CppStructArray<ComponentType>(1);
            arr[0] = new ComponentType(Il2CppType.Of<LocalCharacter>(), ComponentType.AccessMode.ReadOnly);
            _localCharQuery = em.CreateEntityQuery(arr);
            _queryCreated = true;
        }

        if (_localCharQuery.IsEmptyIgnoreFilter)
            return false;

        Entity localEntity = Entity.Null;
        var entities = _localCharQuery.ToEntityArray(Allocator.Temp);
        try
        {
            if (entities.Length > 0)
                localEntity = entities[0];
        }
        finally
        {
            if (entities.IsCreated)
                entities.Dispose();
        }

        if (localEntity == Entity.Null || !em.Exists(localEntity))
            return false;

        if (em.HasComponent(localEntity, new ComponentType(Il2CppType.Of<PlayerCharacter>())))
        {
            var pc = em.GetComponentData<PlayerCharacter>(localEntity);
            characterName = pc.Name.ToString();

            if (pc.UserEntity != Entity.Null
                && em.Exists(pc.UserEntity)
                && em.HasComponent(pc.UserEntity, new ComponentType(Il2CppType.Of<User>())))
            {
                var usr = em.GetComponentData<User>(pc.UserEntity);
                platformId = usr.PlatformId;
                if (string.IsNullOrWhiteSpace(characterName))
                    characterName = usr.CharacterName.ToString();
            }
        }

        return true;
    }

    public static void SendServerAction(string subCommand)
    {
        if (_cachedWorld is not { IsCreated: true } || string.IsNullOrWhiteSpace(subCommand))
            return;

        try
        {
            ChatHelper.SendChatMessageOfType(_cachedWorld.EntityManager, ".als !" + subCommand, ChatMessageType.Local);
            Reader.RequestImmediateRefresh();
        }
        catch
        {
        }
    }

    public static void Teardown()
    {
        Shield.Reset();
        Pointer.Reset();
        Reader.Reset();
        Sprites.ClearManagedLabels();
        _tracker = null;
        _dashboard = null;
        _canvasScaler = null;
        _rootCanvasGroup = null;
        _cachedWorld = null;
        _queryCreated = false;

        if (Sprites.IsUnityObjectAlive(_canvasRoot))
            UnityEngine.Object.Destroy(_canvasRoot);

        _canvasRoot = null;
    }
}

using System;
using HarmonyLib;
using Il2CppInterop.Runtime;
using ProjectM;
using ProjectM.UI;
using Unity.Entities;
using UnityEngine;

namespace AdvancedFollowers.Reliquary;

public static class Shield
{
    // STATE
    private static bool _modalOpen;
    private static bool _hoveringWidget;
    private static bool _holdPrimaryUntilRelease;
    private static float _suppressPrimaryUntil;
    private static float _suppressEscapeUntil;
    private static bool _nativeMenuOpen;
    private static World? _cachedMenuWorld;
    private static OpenHUDMenuSystem? _cachedMenuSystem;

    public static bool IsNativeMenuOpen => _nativeMenuOpen;
    public static bool IsModalOpen => _modalOpen;
    public static bool WantsMenuCursor => _modalOpen || _hoveringWidget;

    public static bool ShouldBlockPrimary =>
        _modalOpen || _hoveringWidget || _holdPrimaryUntilRelease || Time.unscaledTime < _suppressPrimaryUntil;

    public static bool ShouldSuppressEscape =>
        _modalOpen || Time.unscaledTime < _suppressEscapeUntil;

    // UPDATES
    public static void RefreshNativeMenuState(World? clientWorld)
    {
        if (clientWorld is not { IsCreated: true })
        {
            _nativeMenuOpen = false;
            _cachedMenuWorld = null;
            _cachedMenuSystem = null;
            return;
        }

        try
        {
            if (_cachedMenuWorld != clientWorld || _cachedMenuSystem == null || _cachedMenuSystem.WasCollected)
            {
                _cachedMenuWorld = clientWorld;
                _cachedMenuSystem = clientWorld.GetExistingSystemManaged(Il2CppType.Of<OpenHUDMenuSystem>())?.TryCast<OpenHUDMenuSystem>();
            }

            _nativeMenuOpen = _cachedMenuSystem != null && _cachedMenuSystem.CurrentMenuType != HUDMenuType.None;
        }
        catch
        {
            _nativeMenuOpen = false;
        }
    }

    public static void UpdateFrameState(bool modalOpen, bool hoveringWidget, bool mouseLeftDown)
    {
        if (_modalOpen && !modalOpen && mouseLeftDown)
        {
            _holdPrimaryUntilRelease = true;
            _suppressPrimaryUntil = Time.unscaledTime + 0.15f;
        }

        _modalOpen = modalOpen;
        _hoveringWidget = hoveringWidget;

        if (!mouseLeftDown && _holdPrimaryUntilRelease)
        {
            _holdPrimaryUntilRelease = false;
            _suppressPrimaryUntil = Time.unscaledTime + 0.06f;
        }
    }

    public static void NotifyPointerConsumed()
    {
        _holdPrimaryUntilRelease = true;
        _suppressPrimaryUntil = Time.unscaledTime + 0.15f;
    }

    public static void NotifyEscapeConsumed()
    {
        _suppressEscapeUntil = Time.unscaledTime + 0.25f;
    }

    public static void SanitizeInputSystem(InputActionSystem instance)
    {
        try
        {
            if (_modalOpen)
            {
                var performed = instance._PerformedInputActions;
                performed?.Clear();

                var active = instance._ActiveInputActions;
                var cancelled = instance._CancelledInputActions;
                if (active != null && active.Count > 0)
                {
                    if (cancelled != null)
                    {
                        foreach (var act in active)
                            cancelled.Add(act);
                    }

                    active.Clear();
                }

                var analogs = instance._AnalogValues;
                if (analogs != null)
                {
                    for (int i = 0; i < analogs.Length; i++)
                        analogs[i] = 0f;
                }

                return;
            }

            if (ShouldSuppressEscape)
            {
                RemoveAction(instance, ButtonInputAction.Back);
                RemoveAction(instance, ButtonInputAction.Menu_Close);
            }

            if (ShouldBlockPrimary)
                RemoveAction(instance, ButtonInputAction.Primary);
        }
        catch
        {
        }
    }

    private static void RemoveAction(InputActionSystem instance, ButtonInputAction action)
    {
        instance._PerformedInputActions?.Remove(action);
        var active = instance._ActiveInputActions;
        if (active != null && active.Remove(action))
            instance._CancelledInputActions?.Add(action);
    }

    public static void Reset()
    {
        _modalOpen = false;
        _hoveringWidget = false;
        _holdPrimaryUntilRelease = false;
        _suppressPrimaryUntil = 0f;
        _suppressEscapeUntil = 0f;
        _nativeMenuOpen = false;
    }
}

// CURSOR_MENU_ACTIVE_HOOK
[HarmonyPatch(typeof(SetCursorSystem), nameof(SetCursorSystem.IsInGameMenuActive))]
public static class CursorMenuActivePatch
{
    [HarmonyPostfix]
    public static void Postfix(ref bool __result)
    {
        if (Shield.WantsMenuCursor)
            __result = true;
    }
}

// CURSOR_TYPE_HOOK
[HarmonyPatch(typeof(SetCursorSystem), nameof(SetCursorSystem.GetCursorType))]
public static class CursorTypePatch
{
    [HarmonyPostfix]
    public static void Postfix(ref CursorType __result)
    {
        if (Shield.WantsMenuCursor)
            __result = CursorType.Menu_Normal;
    }
}

// CURSOR_ENFORCE_HOOK
[HarmonyPatch(typeof(SetCursorSystem), nameof(SetCursorSystem.OnUpdate))]
public static class CursorEnforcePatch
{
    [HarmonyPostfix]
    public static void Postfix()
    {
        if (Shield.WantsMenuCursor && CursorController.CursorType != CursorType.Menu_Normal)
            CursorController.Set(CursorType.Menu_Normal);
    }
}

// INPUT_ACTION_SANITIZE_HOOK
[HarmonyPatch(typeof(InputActionSystem), nameof(InputActionSystem.OnUpdate))]
public static class InputSanitizePatch
{
    [HarmonyPrefix]
    public static void Prefix(InputActionSystem __instance)
    {
        if (Shield.IsModalOpen || Shield.ShouldSuppressEscape || Shield.ShouldBlockPrimary)
            Shield.SanitizeInputSystem(__instance);
    }
}

// ABILITY_INPUT_GUARD_HOOK
[HarmonyPatch(typeof(AbilityInputSystem), nameof(AbilityInputSystem.OnUpdate))]
public static class AbilityGuardPatch
{
    [HarmonyPrefix]
    public static bool Prefix()
    {
        return !Shield.IsModalOpen && !Shield.ShouldBlockPrimary;
    }
}

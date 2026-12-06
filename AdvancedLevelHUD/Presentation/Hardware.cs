using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using AdvancedLevelHUD.Triggers;
using Il2CppInterop.Runtime;
using ProjectM.UI;
using Unity.Entities;
using UnityEngine;

namespace AdvancedLevelHUD.Presentation;

public static partial class Pointer
{
    // WIN32_INTEROP
    [StructLayout(LayoutKind.Sequential)]
    private struct WinPoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WinRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out WinPoint lpPoint);

    [DllImport("user32.dll")]
    private static extern bool ScreenToClient(IntPtr hWnd, ref WinPoint lpPoint);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hWnd, out WinRect lpRect);

    private static readonly (KeyCode Key, int Vk, bool IsTypingKey)[] SupportedKeys = BuildKeyTable();

    // KEYBOARD_AND_MOUSE_INPUT
    private static void HandleKeybindListening()
    {
        if (WasKeyPressedThisFrame(KeyCode.Escape, 0x1B))
        {
            Shield.NotifyEscapeConsumed();
            _keybindCallback = null;
            return;
        }

        for (int i = 0; i < SupportedKeys.Length; i++)
        {
            var entry = SupportedKeys[i];
            if (entry.Key == KeyCode.Escape)
                continue;

            if (WasKeyPressedThisFrame(entry.Key, entry.Vk))
            {
                var cb = _keybindCallback;
                _keybindCallback = null;
                cb?.Invoke(entry.Key.ToString());
                return;
            }
        }
    }

    private static bool WasKeyPressedThisFrame(KeyCode key, int vk)
    {
        if (_legacyInputSupported)
        {
            try
            {
                bool legacyPressed = Input.GetKeyDown(key);
                PrevKeyStates[vk] = (GetAsyncKeyState(vk) & 0x8000) != 0;
                if (legacyPressed)
                    return true;
            }
            catch
            {
                _legacyInputSupported = false;
            }
        }

        bool downNow = (GetAsyncKeyState(vk) & 0x8000) != 0;
        PrevKeyStates.TryGetValue(vk, out bool wasDown);
        PrevKeyStates[vk] = downNow;
        return downNow && !wasDown;
    }

    private static void ReadMouseState(IntPtr hwnd, out Vector2 pos, out bool leftDown, out bool pressedEdge, out bool releasedEdge, out float scrollDelta)
    {
        pos = Vector2.zero;
        leftDown = false;
        scrollDelta = 0f;

        bool gotPos = false;
        if (_legacyInputSupported)
        {
            try
            {
                Vector3 mp = Input.mousePosition;
                pos = new Vector2(mp.x, mp.y);
                leftDown = Input.GetMouseButton(0);
                scrollDelta = Input.mouseScrollDelta.y;
                gotPos = true;
            }
            catch
            {
                _legacyInputSupported = false;
            }
        }

        if (!gotPos)
        {
            leftDown = (GetAsyncKeyState(0x01) & 0x8000) != 0;
            if (hwnd != IntPtr.Zero && GetCursorPos(out var pt) && ScreenToClient(hwnd, ref pt) && GetClientRect(hwnd, out var rc))
            {
                int clientH = Math.Max(1, rc.Bottom - rc.Top);
                int clientW = Math.Max(1, rc.Right - rc.Left);
                float sx = (float)pt.X / clientW * Screen.width;
                float sy = (1f - (float)pt.Y / clientH) * Screen.height;
                pos = new Vector2(sx, sy);
            }
        }

        pressedEdge = leftDown && !_prevLeftDown;
        releasedEdge = !leftDown && _prevLeftDown;
        _prevLeftDown = leftDown;
    }

    private static bool IsGameWindowActive(out IntPtr fg)
    {
        fg = GetForegroundWindow();
        if (fg == IntPtr.Zero)
            return false;

        GetWindowThreadProcessId(fg, out uint pid);
        return pid == CurrentPid;
    }

    private static bool IsChatInputActive(World? clientWorld)
    {
        if (clientWorld is not { IsCreated: true })
            return false;

        try
        {
            var sys = clientWorld.GetExistingSystemManaged(Il2CppType.Of<ClientChatSystem>())?.TryCast<ClientChatSystem>();
            if (sys != null && sys.IsChatOpen)
                return true;
        }
        catch
        {
        }

        return false;
    }

    private static bool TryGetKeyEntry(KeyCode target, out int vk, out bool isTypingKey)
    {
        for (int i = 0; i < SupportedKeys.Length; i++)
        {
            if (SupportedKeys[i].Key == target)
            {
                vk = SupportedKeys[i].Vk;
                isTypingKey = SupportedKeys[i].IsTypingKey;
                return true;
            }
        }

        vk = 0x4B;
        isTypingKey = true;
        return false;
    }

    private static (KeyCode Key, int Vk, bool IsTypingKey)[] BuildKeyTable()
    {
        var list = new List<(KeyCode, int, bool)>(56);
        for (int i = 0; i < 26; i++)
            list.Add((KeyCode.A + i, 0x41 + i, true));

        for (int i = 0; i < 12; i++)
            list.Add((KeyCode.F1 + i, 0x70 + i, false));

        for (int i = 0; i <= 9; i++)
            list.Add((KeyCode.Alpha0 + i, 0x30 + i, true));

        list.Add((KeyCode.Tab, 0x09, true));
        list.Add((KeyCode.Insert, 0x2D, false));
        list.Add((KeyCode.Delete, 0x2E, false));
        list.Add((KeyCode.Home, 0x24, false));
        list.Add((KeyCode.End, 0x23, false));
        list.Add((KeyCode.PageUp, 0x21, false));
        list.Add((KeyCode.PageDown, 0x22, false));
        list.Add((KeyCode.BackQuote, 0xC0, true));
        return list.ToArray();
    }
}

using System;
using Il2CppInterop.Runtime;
using ProjectM.UI;
using Unity.Entities;
using UnityEngine;

namespace AdvancedFollowers.Reliquary;

public static partial class Keybinds
{
    // FRAME_INPUT_TICK
    public static void Tick(
        World clientWorld,
        Action onTogglePanel,
        Action onClosePanel)
    {
        if (!IsGameWindowFocused(out Vector2 unityScreenMouse))
        {
            _prevMouseLeft = false;
            _activeDrag = null;
            _pendingDrag = null;
            _pendingButtonIdx = -1;
            _activeSlider = null;
            Shield.UpdateFrameState(false, false, false);
            return;
        }

        MousePositionGui = unityScreenMouse;
        bool mouseDown = (GetAsyncKeyState(0x01) & 0x8000) != 0;
        bool mousePressed = mouseDown && !_prevMouseLeft;
        bool mouseReleased = !mouseDown && _prevMouseLeft;
        _prevMouseLeft = mouseDown;

        bool hoveringAny = TickPointerWidgets(unityScreenMouse, mouseDown, mousePressed, mouseReleased);
        Shield.UpdateFrameState(Overseer.IsModalOpen || _isTypingName || _rebindCallback != null, hoveringAny, mouseDown);

        if (_isTypingName)
        {
            TickNameTypingInput();
            return;
        }

        if (_rebindCallback != null)
        {
            TickKeyRebind();
            return;
        }

        if (WasVkPressedThisFrame(0x1B))
        {
            if (Overseer.IsModalOpen)
            {
                Shield.NotifyEscapeConsumed();
                onClosePanel();
            }

            return;
        }

        if (IsGameChatOpen(clientWorld) || Shield.IsNativeMenuOpen)
            return;

        if (WasNamedKeyPressed(Config.PanelKey))
        {
            onTogglePanel();
            return;
        }

        if (Overseer.IsModalOpen)
            return;

        bool altHeld = (GetAsyncKeyState(0x12) & 0x8000) != 0;
        if (altHeld)
        {
            for (int slot = 1; slot <= 5; slot++)
            {
                if (WasVkPressedThisFrame(0x30 + slot))
                {
                    SendServerAction(clientWorld, $"summon {slot}");
                    return;
                }
            }
        }

        if (WasNamedKeyPressed(Config.SummonKey))
            SendServerAction(clientWorld, "toggle");
        else if (WasNamedKeyPressed(Config.StanceKey))
            SendServerAction(clientWorld, "stance");
        else if (WasNamedKeyPressed(Config.FocusKey))
            SendServerAction(clientWorld, "focus");
    }

    private static bool TickPointerWidgets(Vector2 mousePos, bool mouseDown, bool mousePressed, bool mouseReleased)
    {
        if (_pendingDrag != null)
        {
            if (mouseDown && Vector2.Distance(mousePos, _dragStartMouse) > 5f)
            {
                _activeDrag = _pendingDrag;
                _pendingDrag = null;
                _pendingButtonIdx = -1;
            }
            else if (mouseReleased || !mouseDown)
            {
                int deferredIdx = _pendingButtonIdx;
                _pendingDrag = null;
                _pendingButtonIdx = -1;
                if (deferredIdx >= 0 && deferredIdx < Buttons.Count && Artistry.IsUnityAlive(Buttons[deferredIdx].Rect) && Buttons[deferredIdx].Visible() && IsPointInsideRect(Buttons[deferredIdx].Rect, mousePos))
                {
                    Shield.NotifyPointerConsumed();
                    Buttons[deferredIdx].OnClick();
                }
                return true;
            }
            else return true;
        }

        if (_activeDrag != null)
        {
            if (mouseDown && Artistry.IsUnityAlive(_activeDrag.Target))
            {
                float scale = _activeDrag.Target.lossyScale.x;
                if (scale < 0.01f) scale = 1f;
                Vector2 delta = (mousePos - _dragStartMouse) / scale;
                _activeDrag.Target.anchoredPosition = _dragStartAnchored + delta;
            }

            if (mouseReleased)
            {
                if (Artistry.IsUnityAlive(_activeDrag.Target))
                    _activeDrag.OnDrop(_activeDrag.Target.anchoredPosition);
                _activeDrag = null;
            }

            return true;
        }

        if (_activeSlider != null)
        {
            if (mouseDown && Artistry.IsUnityAlive(_activeSlider.Track))
                UpdateSliderFromMouse(_activeSlider, mousePos);

            if (mouseReleased)
            {
                _activeSlider.OnRelease();
                _activeSlider = null;
            }

            return true;
        }

        bool hoveringTrack = false;
        for (int i = Sliders.Count - 1; i >= 0; i--)
        {
            var sl = Sliders[i];
            if (!Artistry.IsUnityAlive(sl.Track) || !sl.Visible())
                continue;

            float ratio = Mathf.InverseLerp(sl.Min, sl.Max, sl.Getter());
            if (Artistry.IsUnityAlive(sl.Fill))
                sl.Fill.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);

            if (IsPointInsideRect(sl.Track, mousePos))
            {
                hoveringTrack = true;
                if (mousePressed)
                {
                    Shield.NotifyPointerConsumed();
                    _activeSlider = sl;
                    UpdateSliderFromMouse(sl, mousePos);
                    return true;
                }
            }
        }

        int hoveredBtn = -1;
        for (int i = Buttons.Count - 1; i >= 0; i--)
        {
            var b = Buttons[i];
            if (!Artistry.IsUnityAlive(b.Rect) || !b.Visible())
                continue;

            if (hoveredBtn < 0 && IsPointInsideRect(b.Rect, mousePos))
                hoveredBtn = i;
        }

        for (int i = 0; i < Buttons.Count; i++)
        {
            var b = Buttons[i];
            if (!Artistry.IsUnityAlive(b.Bg) || !b.Visible())
                continue;

            b.Bg.color = i == hoveredBtn ? b.HoverColor() : b.RestColor();
        }

        bool hoveringDrag = false;
        DragEntry? hitDrag = null;
        for (int i = Drags.Count - 1; i >= 0; i--)
        {
            var d = Drags[i];
            if (Artistry.IsUnityAlive(d.Handle) && d.Visible() && IsPointInsideRect(d.Handle, mousePos))
            {
                hoveringDrag = true;
                hitDrag = d;
                break;
            }
        }

        if (mousePressed)
        {
            if (hoveredBtn >= 0 && hitDrag is { AllowOverButtons: true })
            {
                Shield.NotifyPointerConsumed();
                _pendingDrag = hitDrag;
                _pendingButtonIdx = hoveredBtn;
                _dragStartMouse = mousePos;
                _dragStartAnchored = hitDrag.Target.anchoredPosition;
                return true;
            }

            if (hoveredBtn >= 0)
            {
                Shield.NotifyPointerConsumed();
                Buttons[hoveredBtn].OnClick();
                return true;
            }

            if (hitDrag != null)
            {
                Shield.NotifyPointerConsumed();
                _activeDrag = hitDrag;
                _dragStartMouse = mousePos;
                _dragStartAnchored = hitDrag.Target.anchoredPosition;
                return true;
            }
        }

        return hoveredBtn >= 0 || hoveringTrack || hoveringDrag;
    }

    private static void UpdateSliderFromMouse(SliderEntry sl, Vector2 mousePos)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(sl.Track, mousePos, null, out Vector2 local))
            return;

        Rect r = sl.Track.rect;
        float t = Mathf.Clamp01((local.x - r.xMin) / Mathf.Max(1f, r.width));
        sl.Setter(Mathf.Lerp(sl.Min, sl.Max, t));
    }

    public static bool IsPointInsideRect(RectTransform rect, Vector2 screenPos)
    {
        if (!Artistry.IsUnityAlive(rect))
            return false;

        return RectTransformUtility.RectangleContainsScreenPoint(rect, screenPos, null);
    }

    private static void TickKeyRebind()
    {
        if (WasVkPressedThisFrame(0x1B))
        {
            Shield.NotifyEscapeConsumed();
            _rebindCallback = null;
            return;
        }

        for (int i = 0; i < KeyTable.Length; i++)
        {
            if (WasVkPressedThisFrame(KeyTable[i].Vk))
            {
                var cb = _rebindCallback;
                _rebindCallback = null;
                cb?.Invoke(KeyTable[i].Name);
                return;
            }
        }
    }

    private static void TickNameTypingInput()
    {
        if (WasVkPressedThisFrame(0x1B))
        {
            Shield.NotifyEscapeConsumed();
            var cancel = _onNameCancel;
            CancelRenameInput();
            cancel?.Invoke();
            return;
        }

        if (WasVkPressedThisFrame(0x0D))
        {
            string committed = _typingBuffer.Trim();
            var commit = _onNameCommit;
            CancelRenameInput();
            commit?.Invoke(committed);
            return;
        }

        if (WasVkPressedThisFrame(0x08))
        {
            if (_typingBuffer.Length > 0)
                _typingBuffer = _typingBuffer[..^1];
            return;
        }

        if (WasVkPressedThisFrame(0x20) && _typingBuffer.Length < 22)
        {
            _typingBuffer += ' ';
            return;
        }

        bool shift = (GetAsyncKeyState(0x10) & 0x8000) != 0;
        for (int i = 0; i < KeyTable.Length; i++)
        {
            var k = KeyTable[i];
            if (k.Lower == '\0')
                continue;

            if (WasVkPressedThisFrame(k.Vk) && _typingBuffer.Length < 22)
            {
                _typingBuffer += shift ? k.Upper : k.Lower;
                return;
            }
        }
    }

    private static bool WasNamedKeyPressed(string keyName)
    {
        if (string.IsNullOrWhiteSpace(keyName))
            return false;

        for (int i = 0; i < KeyTable.Length; i++)
        {
            if (string.Equals(KeyTable[i].Name, keyName, StringComparison.OrdinalIgnoreCase))
                return WasVkPressedThisFrame(KeyTable[i].Vk);
        }

        return false;
    }

    private static bool WasVkPressedThisFrame(int vk)
    {
        bool down = (GetAsyncKeyState(vk) & 0x8000) != 0;
        PrevKeyStates.TryGetValue(vk, out bool wasDown);
        PrevKeyStates[vk] = down;
        return down && !wasDown;
    }

    private static bool IsGameChatOpen(World clientWorld)
    {
        try
        {
            var chatSys = clientWorld.GetExistingSystemManaged(Il2CppType.Of<ClientChatSystem>())?.TryCast<ClientChatSystem>();
            if (chatSys == null)
                return false;

            var win = chatSys._ChatWindow;
            if (!Artistry.IsUnityAlive(win))
                return false;

            if (win.IsChatFocused)
                return true;

            var inputField = win.ChatInputField;
            return Artistry.IsUnityAlive(inputField) && inputField.isFocused;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsGameWindowFocused(out Vector2 unityMouse)
    {
        unityMouse = Vector2.zero;
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero)
            return false;

        GetWindowThreadProcessId(fg, out uint pid);
        if (pid != _currentPid)
            return false;

        if (!GetCursorPos(out var pt) || !ScreenToClient(fg, ref pt) || !GetClientRect(fg, out var rc))
            return false;

        int h = Math.Max(1, rc.Bottom - rc.Top);
        unityMouse = new Vector2(pt.X, h - pt.Y);
        return true;
    }
}

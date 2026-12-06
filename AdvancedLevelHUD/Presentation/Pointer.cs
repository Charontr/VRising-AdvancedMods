using System;
using System.Collections.Generic;
using System.Diagnostics;
using AdvancedLevelHUD.Triggers;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedLevelHUD.Presentation;

public static partial class Pointer
{
    // WIDGET_RECORDS
    private sealed class ButtonBinding
    {
        public RectTransform Rect = null!;
        public Image Background = null!;
        public Func<bool> IsVisible = null!;
        public Func<Color> NormalColor = null!;
        public Func<Color> HoverColor = null!;
        public Action OnClick = null!;
    }

    private sealed class SliderBinding
    {
        public RectTransform HitRect = null!;
        public RectTransform FillRect = null!;
        public Func<bool> IsVisible = null!;
        public float Min;
        public float Max;
        public Func<float> Getter = null!;
        public Action<float> Setter = null!;
        public Action OnRelease = null!;
    }

    private sealed class DragBinding
    {
        public RectTransform HandleRect = null!;
        public RectTransform WindowRect = null!;
        public Func<bool> IsVisible = null!;
        public Action<Vector2> OnSaved = null!;
        public bool AllowOverButtons;
    }

    private sealed class ScrollBinding
    {
        public RectTransform ViewportRect = null!;
        public ScrollRect Scroll = null!;
        public Func<bool> IsVisible = null!;
    }

    // STATE
    private static readonly List<ButtonBinding> Buttons = new(64);
    private static readonly List<SliderBinding> Sliders = new(12);
    private static readonly List<DragBinding> Drags = new(4);
    private static readonly List<ScrollBinding> Scrolls = new(4);
    private static readonly Dictionary<int, bool> PrevKeyStates = new(64);

    private static readonly uint CurrentPid = (uint)Process.GetCurrentProcess().Id;
    private static bool _legacyInputSupported = true;
    private static bool _prevLeftDown;
    private static SliderBinding? _activeSlider;
    private static DragBinding? _activeDrag;
    private static DragBinding? _pendingDrag;
    private static Vector2 _dragPointerStart;
    private static Vector2 _dragWindowStart;
    private static Action<string>? _keybindCallback;

    public static bool IsListeningForKey => _keybindCallback != null;
    public static Vector2 LastMousePosition { get; private set; }

    // REGISTRATION
    public static void RegisterButton(RectTransform rect, Image bg, Func<bool> isVisible, Func<Color> normalColor, Func<Color> hoverColor, Action onClick)
    {
        Buttons.Add(new ButtonBinding
        {
            Rect = rect,
            Background = bg,
            IsVisible = isVisible,
            NormalColor = normalColor,
            HoverColor = hoverColor,
            OnClick = onClick
        });
    }

    public static void RegisterSlider(RectTransform hitRect, RectTransform fillRect, Func<bool> isVisible, float min, float max, Func<float> getter, Action<float> setter, Action onRelease)
    {
        Sliders.Add(new SliderBinding
        {
            HitRect = hitRect,
            FillRect = fillRect,
            IsVisible = isVisible,
            Min = min,
            Max = max,
            Getter = getter,
            Setter = setter,
            OnRelease = onRelease
        });
    }

    public static void RegisterDragHandle(RectTransform handleRect, RectTransform windowRect, Func<bool> isVisible, Action<Vector2> onSaved, bool allowOverButtons = false)
    {
        Drags.Add(new DragBinding
        {
            HandleRect = handleRect,
            WindowRect = windowRect,
            IsVisible = isVisible,
            OnSaved = onSaved,
            AllowOverButtons = allowOverButtons
        });
    }

    public static void RegisterScrollArea(RectTransform viewportRect, ScrollRect scroll, Func<bool> isVisible)
    {
        Scrolls.Add(new ScrollBinding
        {
            ViewportRect = viewportRect,
            Scroll = scroll,
            IsVisible = isVisible
        });
    }

    public static void BeginKeybindCapture(Action<string> onBound) => _keybindCallback = onBound;
    public static void CancelKeybindCapture() => _keybindCallback = null;

    // FRAME_TICK
    public static void Tick(World? clientWorld, KeyCode toggleKey, Action onTogglePressed, Action onEscapePressed)
    {
        bool focused = IsGameWindowActive(out IntPtr fgHwnd);
        if (!focused)
        {
            _prevLeftDown = false;
            _activeSlider = null;
            _activeDrag = null;
            _pendingDrag = null;
            Shield.UpdateFrameState(false, false, false);
            return;
        }

        ReadMouseState(fgHwnd, out Vector2 mousePos, out bool leftDown, out bool leftPressedEdge, out bool leftReleasedEdge, out float scrollDelta);
        LastMousePosition = mousePos;

        bool chatOpen = IsChatInputActive(clientWorld);
        if (_keybindCallback != null)
        {
            HandleKeybindListening();
        }
        else
        {
            if (WasKeyPressedThisFrame(KeyCode.Escape, 0x1B))
            {
                if (Conductor.IsModalOpen)
                {
                    Shield.NotifyEscapeConsumed();
                    onEscapePressed();
                }
            }
            else if (!Shield.IsNativeMenuOpen && TryGetKeyEntry(toggleKey, out int vk, out bool isTypingKey) && (!isTypingKey || !chatOpen))
            {
                if (WasKeyPressedThisFrame(toggleKey, vk))
                    onTogglePressed();
            }
        }

        UpdateDrag(mousePos, leftDown, leftPressedEdge, leftReleasedEdge, out bool fireDeferredButtonClick);
        UpdateSliders(mousePos, leftDown, leftPressedEdge, leftReleasedEdge);
        UpdateButtons(mousePos, leftPressedEdge && _pendingDrag == null && _activeDrag == null, fireDeferredButtonClick);
        UpdateScrollAreas(mousePos, scrollDelta);

        bool hoveringAny = _activeDrag != null || _pendingDrag != null || _activeSlider != null || IsPointerOverAnyWidget(mousePos);
        Shield.UpdateFrameState(Conductor.IsModalOpen || _keybindCallback != null, hoveringAny, leftDown);
    }

    // INTERACTION_UPDATES
    private static void UpdateDrag(Vector2 mousePos, bool leftDown, bool pressedEdge, bool releasedEdge, out bool fireDeferredClick)
    {
        fireDeferredClick = false;

        if (_pendingDrag != null)
        {
            if (leftDown && Vector2.Distance(mousePos, _dragPointerStart) > 5f)
            {
                _activeDrag = _pendingDrag;
                _pendingDrag = null;
            }
            else if (releasedEdge || !leftDown)
            {
                _pendingDrag = null;
                fireDeferredClick = true;
                return;
            }
        }

        if (_activeDrag != null)
        {
            if (leftDown && _activeDrag.WindowRect != null)
            {
                var parentRect = _activeDrag.WindowRect.parent?.TryCast<RectTransform>();
                if (parentRect != null
                    && RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, mousePos, null, out Vector2 curLocal)
                    && RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, _dragPointerStart, null, out Vector2 startLocal))
                {
                    _activeDrag.WindowRect.anchoredPosition = _dragWindowStart + (curLocal - startLocal);
                }
            }

            if (releasedEdge || !leftDown)
            {
                if (_activeDrag.WindowRect != null)
                    _activeDrag.OnSaved(_activeDrag.WindowRect.anchoredPosition);
                _activeDrag = null;
            }
            return;
        }

        if (!pressedEdge || _activeSlider != null)
            return;

        bool overBtn = HitAnyVisibleButton(mousePos);
        for (int i = Drags.Count - 1; i >= 0; i--)
        {
            var d = Drags[i];
            if (!d.IsVisible() || d.HandleRect == null || !d.HandleRect.gameObject.activeInHierarchy)
                continue;
            if (overBtn && !d.AllowOverButtons)
                continue;

            if (RectTransformUtility.RectangleContainsScreenPoint(d.HandleRect, mousePos, null))
            {
                Shield.NotifyPointerConsumed();
                _dragPointerStart = mousePos;
                _dragWindowStart = d.WindowRect.anchoredPosition;
                if (d.AllowOverButtons && overBtn)
                    _pendingDrag = d;
                else
                    _activeDrag = d;
                break;
            }
        }
    }

    private static void UpdateSliders(Vector2 mousePos, bool leftDown, bool pressedEdge, bool releasedEdge)
    {
        for (int i = 0; i < Sliders.Count; i++)
        {
            var s = Sliders[i];
            if (!s.IsVisible() || s.FillRect == null)
                continue;

            float norm = Mathf.InverseLerp(s.Min, s.Max, s.Getter());
            s.FillRect.anchorMax = new Vector2(Mathf.Clamp01(norm), 1f);
        }

        if (_activeSlider != null)
        {
            if (leftDown && _activeSlider.HitRect != null)
                ApplySliderFromPointer(_activeSlider, mousePos);

            if (releasedEdge || !leftDown)
            {
                _activeSlider.OnRelease();
                _activeSlider = null;
            }
            return;
        }

        if (!pressedEdge || _activeDrag != null)
            return;

        for (int i = Sliders.Count - 1; i >= 0; i--)
        {
            var s = Sliders[i];
            if (!s.IsVisible() || s.HitRect == null || !s.HitRect.gameObject.activeInHierarchy)
                continue;

            if (RectTransformUtility.RectangleContainsScreenPoint(s.HitRect, mousePos, null))
            {
                Shield.NotifyPointerConsumed();
                _activeSlider = s;
                ApplySliderFromPointer(s, mousePos);
                break;
            }
        }
    }

    private static void ApplySliderFromPointer(SliderBinding s, Vector2 mousePos)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(s.HitRect, mousePos, null, out Vector2 local))
            return;

        var r = s.HitRect.rect;
        if (r.width <= 1f)
            return;

        float t = Mathf.Clamp01((local.x - r.xMin) / r.width);
        s.Setter(Mathf.Lerp(s.Min, s.Max, t));
        s.FillRect.anchorMax = new Vector2(t, 1f);
    }

    private static bool HitAnyVisibleButton(Vector2 mousePos)
    {
        for (int i = Buttons.Count - 1; i >= 0; i--)
        {
            var b = Buttons[i];
            if (b.IsVisible() && b.Rect != null && b.Rect.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(b.Rect, mousePos, null))
            {
                return true;
            }
        }
        return false;
    }

    private static void UpdateButtons(Vector2 mousePos, bool pressedEdge, bool deferredReleaseClick)
    {
        ButtonBinding? clicked = null;
        for (int i = Buttons.Count - 1; i >= 0; i--)
        {
            var b = Buttons[i];
            if (!b.IsVisible() || b.Rect == null || !b.Rect.gameObject.activeInHierarchy)
                continue;

            bool hovered = _activeDrag == null && _activeSlider == null &&
                           RectTransformUtility.RectangleContainsScreenPoint(b.Rect, mousePos, null);

            if (b.Background != null)
                b.Background.color = hovered ? b.HoverColor() : b.NormalColor();

            if (hovered && (pressedEdge || deferredReleaseClick) && clicked == null)
                clicked = b;
        }

        if (clicked != null)
        {
            Shield.NotifyPointerConsumed();
            clicked.OnClick();
        }
    }

    private static bool IsPointerOverAnyWidget(Vector2 mousePos)
    {
        if (HitAnyVisibleButton(mousePos))
            return true;

        for (int i = Sliders.Count - 1; i >= 0; i--)
        {
            var s = Sliders[i];
            if (s.IsVisible() && s.HitRect != null && s.HitRect.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(s.HitRect, mousePos, null))
                return true;
        }

        for (int i = Drags.Count - 1; i >= 0; i--)
        {
            var d = Drags[i];
            if (d.IsVisible() && d.HandleRect != null && d.HandleRect.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(d.HandleRect, mousePos, null))
                return true;
        }

        return false;
    }

    private static void UpdateScrollAreas(Vector2 mousePos, float scrollDelta)
    {
        if (Mathf.Abs(scrollDelta) <= 0.001f)
            return;

        for (int i = Scrolls.Count - 1; i >= 0; i--)
        {
            var sc = Scrolls[i];
            if (!sc.IsVisible() || sc.ViewportRect == null || sc.Scroll == null || !sc.ViewportRect.gameObject.activeInHierarchy)
                continue;

            if (RectTransformUtility.RectangleContainsScreenPoint(sc.ViewportRect, mousePos, null))
            {
                sc.Scroll.verticalNormalizedPosition = Mathf.Clamp01(sc.Scroll.verticalNormalizedPosition + scrollDelta * 0.08f);
                break;
            }
        }
    }

    public static void Reset()
    {
        Buttons.Clear();
        Sliders.Clear();
        Drags.Clear();
        Scrolls.Clear();
        PrevKeyStates.Clear();
        _activeSlider = null;
        _activeDrag = null;
        _pendingDrag = null;
        _keybindCallback = null;
    }
}

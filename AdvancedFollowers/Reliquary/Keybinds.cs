using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using AdvancedFollowers.Lexicon;
using Il2CppInterop.Runtime;
using ProjectM.Network;
using ProjectM.UI;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;

namespace AdvancedFollowers.Reliquary;

public sealed class HudConfigModel
{
    public int LayoutVersion { get; set; } = 8;
    public bool VerticalLayout { get; set; } = false;
    public bool ShowKeyHints { get; set; } = false;
    public bool BarCollapsed { get; set; }
    public float BarAnchorX { get; set; } = 0f;
    public float BarAnchorY { get; set; } = 104f;
    public float BarScale { get; set; } = 0.96f;
    public float Opacity { get; set; } = 0.38f;
    public string SummonKey { get; set; } = "N";
    public string StanceKey { get; set; } = "Y";
    public string FocusKey { get; set; } = "U";
    public string PanelKey { get; set; } = "O";
}

public static partial class Keybinds
{
    // WIN32_APIS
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

    // WIDGET_REGISTRATIONS
    private sealed class ButtonEntry
    {
        public RectTransform Rect = null!;
        public Image Bg = null!;
        public Func<bool> Visible = null!;
        public Func<Color> RestColor = null!;
        public Func<Color> HoverColor = null!;
        public Action OnClick = null!;
    }

    private sealed class DragEntry
    {
        public RectTransform Handle = null!;
        public RectTransform Target = null!;
        public Func<bool> Visible = null!;
        public Action<Vector2> OnDrop = null!;
        public bool AllowOverButtons;
    }

    private sealed class SliderEntry
    {
        public RectTransform Track = null!;
        public RectTransform Fill = null!;
        public Func<bool> Visible = null!;
        public float Min;
        public float Max;
        public Func<float> Getter = null!;
        public Action<float> Setter = null!;
        public Action OnRelease = null!;
    }

    // STATE
    private static readonly UTF8Encoding Utf8NoBom = new(false);
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly (string Name, int Vk, char Lower, char Upper)[] KeyTable = BuildKeys();
    private static readonly Dictionary<int, bool> PrevKeyStates = new();
    private static readonly List<ButtonEntry> Buttons = new(96);
    private static readonly List<DragEntry> Drags = new(4);
    private static readonly List<SliderEntry> Sliders = new(8);

    private static uint _currentPid;
    private static string _configPath = string.Empty;
    private static bool _prevMouseLeft;
    private static DragEntry? _activeDrag;
    private static DragEntry? _pendingDrag;
    private static int _pendingButtonIdx = -1;
    private static Vector2 _dragStartMouse;
    private static Vector2 _dragStartAnchored;
    private static SliderEntry? _activeSlider;

    private static Action<string>? _rebindCallback;
    private static bool _isTypingName;
    private static string _typingBuffer = string.Empty;
    private static Action<string>? _onNameCommit;
    private static Action? _onNameCancel;

    public static HudConfigModel Config { get; private set; } = new();
    public static Vector2 MousePositionGui { get; private set; }
    public static bool IsRebinding => _rebindCallback != null;
    public static bool IsTypingName => _isTypingName;
    public static string TypingBuffer => _typingBuffer;

    // INITIALIZATION
    public static void Initialize(string dataDir)
    {
        _currentPid = (uint)Process.GetCurrentProcess().Id;
        Directory.CreateDirectory(dataDir);
        _configPath = Path.Combine(dataDir, "hud_config.json");

        if (File.Exists(_configPath))
        {
            try
            {
                string raw = File.ReadAllText(_configPath, Utf8NoBom);
                var loaded = JsonSerializer.Deserialize<HudConfigModel>(raw, JsonOpts);
                if (loaded != null)
                {
                    bool changed = false;
                    if (loaded.LayoutVersion < 2)
                    {
                        loaded.VerticalLayout = true;
                        loaded.ShowKeyHints = true;
                        loaded.BarAnchorX = 14f;
                        loaded.BarAnchorY = 16f;
                        changed = true;
                    }

                    if (loaded.LayoutVersion < 6)
                    {
                        loaded.BarScale = Math.Clamp(Math.Min(loaded.BarScale, 0.94f), 0.65f, 1.25f);
                        loaded.Opacity = Math.Clamp(loaded.Opacity, 0.72f, 0.99f);
                        loaded.LayoutVersion = 6;
                        changed = true;
                    }

                    if (loaded.LayoutVersion < 8)
                    {
                        loaded.Opacity = Math.Clamp(Math.Max(loaded.Opacity, 0.38f), 0.10f, 0.90f);
                        loaded.BarCollapsed = false;
                        loaded.LayoutVersion = 8;
                        changed = true;
                    }

                    loaded.BarScale = Math.Clamp(loaded.BarScale, 0.65f, 1.30f);
                    loaded.Opacity = Math.Clamp(loaded.Opacity, 0.05f, 0.90f);

                    Config = loaded;
                    if (changed)
                        SaveConfig();
                }
            }
            catch
            {
            }
        }
        else
        {
            SaveConfig();
        }
    }

    public static void SaveConfig()
    {
        if (string.IsNullOrEmpty(_configPath))
            return;

        string targetPath = _configPath;
        string serialized;
        try
        {
            serialized = JsonSerializer.Serialize(Config, JsonOpts);
        }
        catch
        {
            return;
        }

        ThreadPool.UnsafeQueueUserWorkItem(_ =>
        {
            try
            {
                string tmp = targetPath + ".tmp";
                File.WriteAllText(tmp, serialized, Utf8NoBom);
                File.Move(tmp, targetPath, true);
            }
            catch
            {
            }
        }, null);
    }

    // REGISTRATION_APIS
    public static void ClearRegistrations()
    {
        Buttons.Clear();
        Drags.Clear();
        Sliders.Clear();
        _activeDrag = null;
        _pendingDrag = null;
        _pendingButtonIdx = -1;
        _activeSlider = null;
    }

    public static void RegisterButton(
        RectTransform rect,
        Image bg,
        Func<bool> visible,
        Func<Color> restColor,
        Func<Color> hoverColor,
        Action onClick)
    {
        Buttons.Add(new ButtonEntry
        {
            Rect = rect,
            Bg = bg,
            Visible = visible,
            RestColor = restColor,
            HoverColor = hoverColor,
            OnClick = onClick
        });
    }

    public static void RegisterDrag(RectTransform handle, RectTransform target, Func<bool> visible, Action<Vector2> onDrop, bool allowOverButtons = false)
    {
        Drags.Add(new DragEntry
        {
            Handle = handle,
            Target = target,
            Visible = visible,
            OnDrop = onDrop,
            AllowOverButtons = allowOverButtons
        });
    }

    public static void RegisterSlider(
        RectTransform track,
        RectTransform fill,
        Func<bool> visible,
        float min,
        float max,
        Func<float> getter,
        Action<float> setter,
        Action onRelease)
    {
        Sliders.Add(new SliderEntry
        {
            Track = track,
            Fill = fill,
            Visible = visible,
            Min = min,
            Max = max,
            Getter = getter,
            Setter = setter,
            OnRelease = onRelease
        });
    }

    // REBIND_AND_TYPING_MODES
    public static void BeginRebind(Action<string> onKeyChosen)
    {
        _rebindCallback = onKeyChosen;
    }

    public static void BeginRenameInput(string initialText, Action<string> onCommit, Action onCancel)
    {
        _isTypingName = true;
        _typingBuffer = initialText ?? string.Empty;
        _onNameCommit = onCommit;
        _onNameCancel = onCancel;
    }

    public static void CancelRenameInput()
    {
        _isTypingName = false;
        _typingBuffer = string.Empty;
        _onNameCommit = null;
        _onNameCancel = null;
    }

    // SERVER_COMMAND_DISPATCH
    public static void SendServerAction(World clientWorld, string subCommand)
    {
        if (clientWorld is not { IsCreated: true } || string.IsNullOrWhiteSpace(subCommand))
            return;

        try
        {
            ChatHelper.SendChatMessageOfType(clientWorld.EntityManager, ".af !" + subCommand, ChatMessageType.Local);
        }
        catch
        {
        }
    }

    private static (string Name, int Vk, char Lower, char Upper)[] BuildKeys()
    {
        var list = new List<(string, int, char, char)>(48);
        for (char c = 'A'; c <= 'Z'; c++)
        {
            char lo = c == 'I' ? 'ı' : char.ToLowerInvariant(c);
            char up = c == 'I' ? 'I' : c;
            list.Add((c.ToString(), c, lo, up));
        }

        for (char d = '0'; d <= '9'; d++)
            list.Add((d.ToString(), d, d, d));

        list.Add(("Ş", 0xBA, 'ş', 'Ş'));
        list.Add(("Ö", 0xBC, 'ö', 'Ö'));
        list.Add(("Ç", 0xBE, 'ç', 'Ç'));
        list.Add(("Ö2", 0xBF, 'ö', 'Ö'));
        list.Add(("Ç2", 0xDC, 'ç', 'Ç'));
        list.Add(("Ğ", 0xDB, 'ğ', 'Ğ'));
        list.Add(("Ü", 0xDD, 'ü', 'Ü'));
        list.Add(("İ", 0xDE, 'i', 'İ'));

        for (int f = 1; f <= 12; f++)
            list.Add(($"F{f}", 0x6F + f, '\0', '\0'));

        return list.ToArray();
    }
}

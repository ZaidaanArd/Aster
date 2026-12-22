using System.Runtime.InteropServices;
using System.Windows.Input;

namespace DynamicIsland.Services;

/// <summary>A key with modifiers, written the way Settings shows it: "Ctrl+Alt+Space".</summary>
public sealed record HotkeyGesture(ModifierKeys Modifiers, Key Key)
{
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModWin = 0x0008;

    /// <summary>Needs Ctrl, Alt or Win (Shift alone would steal ordinary typing) and a non-modifier key.</summary>
    public bool IsValid =>
        (Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) != 0 &&
        Key != Key.None && !IsModifierKey(Key);

    public uint NativeModifiers =>
        ((Modifiers & ModifierKeys.Alt) != 0 ? ModAlt : 0) |
        ((Modifiers & ModifierKeys.Control) != 0 ? ModControl : 0) |
        ((Modifiers & ModifierKeys.Shift) != 0 ? ModShift : 0) |
        ((Modifiers & ModifierKeys.Windows) != 0 ? ModWin : 0);

    public uint VirtualKey => (uint)KeyInterop.VirtualKeyFromKey(Key);

    public override string ToString()
    {
        var parts = new List<string>(4);
        if ((Modifiers & ModifierKeys.Control) != 0)
        {
            parts.Add("Ctrl");
        }

        if ((Modifiers & ModifierKeys.Alt) != 0)
        {
            parts.Add("Alt");
        }

        if ((Modifiers & ModifierKeys.Shift) != 0)
        {
            parts.Add("Shift");
        }

        if ((Modifiers & ModifierKeys.Windows) != 0)
        {
            parts.Add("Win");
        }

        parts.Add(KeyName(Key));
        return string.Join("+", parts);
    }

    public static bool TryParse(string? text, out HotkeyGesture? gesture)
    {
        gesture = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var modifiers = ModifierKeys.None;
        var key = Key.None;
        foreach (var raw in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (raw.ToLowerInvariant())
            {
                case "ctrl":
                case "control":
                    modifiers |= ModifierKeys.Control;
                    continue;
                case "alt":
                    modifiers |= ModifierKeys.Alt;
                    continue;
                case "shift":
                    modifiers |= ModifierKeys.Shift;
                    continue;
                case "win":
                case "windows":
                    modifiers |= ModifierKeys.Windows;
                    continue;
            }

            if (key != Key.None || !TryParseKey(raw, out key))
            {
                return false;
            }
        }

        var parsed = new HotkeyGesture(modifiers, key);
        if (!parsed.IsValid)
        {
            return false;
        }

        gesture = parsed;
        return true;
    }

    public static bool IsModifierKey(Key key) => key is
        Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or
        Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.System;

    private static string KeyName(Key key) => key switch
    {
        >= Key.D0 and <= Key.D9 => ((int)(key - Key.D0)).ToString(),
        Key.OemComma => ",",
        Key.OemPeriod => ".",
        Key.OemMinus => "-",
        Key.OemPlus => "=",
        Key.Return => "Enter",
        _ => key.ToString()
    };

    private static bool TryParseKey(string text, out Key key)
    {
        key = text switch
        {
            "," => Key.OemComma,
            "." => Key.OemPeriod,
            "-" => Key.OemMinus,
            "=" => Key.OemPlus,
            _ when text.Length == 1 && char.IsDigit(text[0]) => Key.D0 + (text[0] - '0'),
            _ => Key.None
        };

        if (key != Key.None)
        {
            return true;
        }

        return Enum.TryParse(text, ignoreCase: true, out key) && key != Key.None;
    }
}

/// <summary>What each global shortcut does, and the keys it starts with.</summary>
public static class HotkeyActions
{
    public const string Toggle = "toggle";
    public const string Music = "music";
    public const string Shelf = "shelf";
    public const string Focus = "focus";
    public const string Inbox = "inbox";
    public const string Picker = "picker";

    // Ctrl+Alt+Space and Ctrl+Alt+M are often taken already (quick-launch bars, chat apps),
    // so the island answers to I and music to P (play).
    public static IReadOnlyList<(string Id, string Title, string Default)> All { get; } = new[]
    {
        (Toggle, "Open or close the island", "Ctrl+Alt+I"),
        (Music, "Music", "Ctrl+Alt+P"),
        (Shelf, "Shelf", "Ctrl+Alt+S"),
        (Focus, "Focus", "Ctrl+Alt+F"),
        (Inbox, "Notifications", "Ctrl+Alt+N"),
        (Picker, "Pick a color on screen", "Ctrl+Alt+C")
    };

    /// <summary>The user's keys for an action; empty when they switched it off.</summary>
    public static string Resolve(AppSettings settings, string id)
    {
        if (settings.Hotkeys.TryGetValue(id, out var custom))
        {
            return custom ?? string.Empty;
        }

        foreach (var action in All)
        {
            if (action.Id == id)
            {
                return action.Default;
            }
        }

        return string.Empty;
    }
}

/// <summary>Registers the global shortcuts on the island window; WM_HOTKEY arrives in its WndProc.</summary>
public sealed class HotkeyService : IDisposable
{
    public const int WM_HOTKEY = 0x0312;
    private const uint ModNoRepeat = 0x4000;
    private const int FirstId = 0x5A00;

    private readonly IntPtr _hwnd;
    private readonly Dictionary<int, string> _registered = new();
    private readonly HashSet<string> _failed = new(StringComparer.Ordinal);

    public HotkeyService(IntPtr hwnd)
    {
        _hwnd = hwnd;
    }

    /// <summary>True when Windows refused the action's keys (another app already uses them).</summary>
    public bool Failed(string actionId) => _failed.Contains(actionId);

    public void Apply(AppSettings settings)
    {
        Suspend();
        if (!settings.HotkeysEnabled)
        {
            return;
        }

        var id = FirstId;
        foreach (var (actionId, _, _) in HotkeyActions.All)
        {
            id++;
            if (!HotkeyGesture.TryParse(HotkeyActions.Resolve(settings, actionId), out var gesture) || gesture is null)
            {
                continue;
            }

            if (RegisterHotKey(_hwnd, id, gesture.NativeModifiers | ModNoRepeat, gesture.VirtualKey))
            {
                _registered[id] = actionId;
            }
            else
            {
                _failed.Add(actionId);
                DebugLog.Write($"hotkeys: {gesture} for {actionId} is taken (error {Marshal.GetLastWin32Error()})");
            }
        }

        DebugLog.Write($"hotkeys: registered {_registered.Count}, taken {_failed.Count}");
    }

    /// <summary>Lets go of every shortcut (while Settings records a new one, or on exit).</summary>
    public void Suspend()
    {
        foreach (var id in _registered.Keys)
        {
            UnregisterHotKey(_hwnd, id);
        }

        _registered.Clear();
        _failed.Clear();
    }

    public string? ActionFor(IntPtr wParam) =>
        _registered.TryGetValue(wParam.ToInt32(), out var action) ? action : null;

    public void Dispose() => Suspend();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}

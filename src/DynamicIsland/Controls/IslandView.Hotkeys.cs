using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>
/// Global keyboard shortcuts. The same shortcut again closes what it opened. An island opened
/// from the keyboard stays open until the cursor has been in and out, or for a few seconds if
/// the cursor never comes near.
/// </summary>
public partial class IslandView
{
    private const int KeyboardOpenHoldMs = 6000;
    private int _keyboardOpenToken;

    /// <summary>Asks the window to step aside and run the color picker.</summary>
    public event Action? ColorPickRequested;

    private void StartColorPicker()
    {
        HideToast();
        ColorPickRequested?.Invoke();
    }

    /// <summary>The picker closed; a color means the user clicked one.</summary>
    public void OnColorPicked(System.Windows.Media.Color? color)
    {
        if (color is not { } picked)
        {
            return;
        }

        var hex = ColorHex.Format(picked);
        var rgb = $"rgb({picked.R}, {picked.G}, {picked.B})";
        IgnoreNextSmartClipboard();
        if (_clipboard?.CopyText(hex) != true)
        {
            return;
        }

        ShowToast(
            null,
            $"{hex} copied \u00B7 Copy as rgb",
            null,
            3200,
            () =>
            {
                IgnoreNextSmartClipboard();
                CopySmartValue(rgb, $"Copied {rgb}");
            },
            swatch: picked);
    }

    private string PickerShortcutLabel()
    {
        var keys = _settings.Current.HotkeysEnabled
            ? HotkeyActions.Resolve(_settings.Current, HotkeyActions.Picker)
            : string.Empty;
        return string.IsNullOrEmpty(keys) ? "Copy from screen" : keys;
    }

    public void RunHotkey(string action)
    {
        _lastActivity = DateTime.Now;
        switch (action)
        {
            case HotkeyActions.Toggle:
                if (_expanded)
                {
                    SetExpanded(false);
                }
                else
                {
                    OpenFromKeyboard(null);
                }

                break;
            case HotkeyActions.Music:
                ToggleFromKeyboard(PanelMode.Music);
                break;
            case HotkeyActions.Shelf:
                ToggleFromKeyboard(PanelMode.Shelf);
                break;
            case HotkeyActions.Focus:
                ToggleFromKeyboard(PanelMode.Focus);
                break;
            case HotkeyActions.Inbox:
                if (_expanded && _mode == PanelMode.Inbox)
                {
                    SetExpanded(false);
                }
                else
                {
                    var wasExpanded = _expanded;
                    OpenInbox();
                    if (!wasExpanded)
                    {
                        HoldKeyboardOpen();
                    }
                }

                break;
            case HotkeyActions.Picker:
                StartColorPicker();
                break;
        }
    }

    private void ToggleFromKeyboard(PanelMode mode)
    {
        if (_expanded && _mode == mode)
        {
            SetExpanded(false);
            return;
        }

        if (_expanded)
        {
            SetMode(mode);
            return;
        }

        OpenFromKeyboard(mode);
    }

    private void OpenFromKeyboard(PanelMode? mode)
    {
        if (_peekActive)
        {
            DismissCurrentNotification();
        }

        Wake();
        _expandModeOverride = mode;
        SetExpanded(true);
        HoldKeyboardOpen();
    }

    /// <summary>Close again after a while unless the cursor came over to use it.</summary>
    private void HoldKeyboardOpen()
    {
        var token = ++_keyboardOpenToken;
        RunAfter(KeyboardOpenHoldMs, () =>
        {
            if (token == _keyboardOpenToken && _expanded && !_hovering)
            {
                SetExpanded(false);
            }
        });
    }
}

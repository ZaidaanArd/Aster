using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>Quick toggles (mic, speaker, dark mode, silence) and system alerts (mic mute, low battery).</summary>
public partial class IslandView
{
    private static readonly Brush ToggleOnBg = new SolidColorBrush(Color.FromArgb(0x30, 0x7C, 0x9C, 0xFF));
    private static readonly Brush ToggleOnFg = new SolidColorBrush(Color.FromRgb(0xB4, 0xC6, 0xFF));
    private static readonly Brush ToggleAlertBg = new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0x7A, 0x7A));

    private int _lowBatteryAnnounced = 101;
    private bool? _darkModeOverride;

    private void OnQuickTogglesClick(object sender, RoutedEventArgs e)
    {
        _lastActivity = DateTime.Now;
        if (_activePicker == PickerKind.QuickToggles)
        {
            CloseQuickPicker();
            return;
        }

        OpenQuickPicker(PickerKind.QuickToggles);
    }

    private UIElement CreateQuickToggleGrid()
    {
        var dark = _darkModeOverride ?? SystemThemeService.IsDarkMode();
        var grid = new UniformGrid { Columns = 2, Margin = new Thickness(0, 2, 0, 0) };

        grid.Children.Add(CreateToggleTile(
            _audio.IsMicMuted ? "" : "",
            "Microphone",
            !_audio.HasMicrophone ? "Not found" : _audio.IsMicMuted ? "Muted" : "On",
            active: _audio.IsMicMuted,
            alert: true,
            enabled: _audio.HasMicrophone,
            onClick: () => _audio.ToggleMicMute()));

        grid.Children.Add(CreateToggleTile(
            _audio.IsMuted ? "" : "",
            "Speaker",
            _audio.IsMuted ? "Muted" : $"{_audio.Volume}%",
            active: _audio.IsMuted,
            alert: true,
            enabled: _audio.IsAvailable,
            onClick: () =>
            {
                _audio.ToggleMute();
                UpdateAudioWidget();
            }));

        grid.Children.Add(CreateToggleTile(
            dark ? "" : "",
            "Appearance",
            dark ? "Dark" : "Light",
            active: dark,
            alert: false,
            enabled: true,
            onClick: () =>
            {
                var next = !(_darkModeOverride ?? SystemThemeService.IsDarkMode());
                _darkModeOverride = next;
                _ = SystemThemeService.SetDarkModeAsync(next).ContinueWith(_ => Dispatcher.BeginInvoke(new Action(() => _darkModeOverride = null)));
            }));

        grid.Children.Add(CreateToggleTile(
            "\uE790",
            "Pick color",
            PickerShortcutLabel(),
            active: false,
            alert: false,
            enabled: true,
            onClick: () =>
            {
                CloseQuickPicker();
                SetExpanded(false);
                StartColorPicker();
            }));

        grid.Children.Add(CreateToggleTile(
            "\uE7FC",
            "Game mode",
            GameModeTileState(),
            active: _gameSession is not null,
            alert: false,
            enabled: _settings.Current.GameMode,
            onClick: () =>
            {
                ToggleGameModeByHand();
                if (_activePicker == PickerKind.QuickToggles)
                {
                    RenderQuickPicker();
                }
            }));

        grid.Children.Add(CreateToggleTile(
            "",
            "Silence Aster",
            _settings.Current.Silenced ? "On" : "Off",
            active: _settings.Current.Silenced,
            alert: false,
            enabled: true,
            onClick: () =>
            {
                _settings.Current.Silenced = !_settings.Current.Silenced;
                _settings.Save();
                SilencedGlyph.Visibility = _settings.Current.Silenced ? Visibility.Visible : Visibility.Collapsed;
                if (_settings.Current.Silenced && _currentNotification is not null)
                {
                    EndNotificationPresentation(animate: true);
                }
            }));

        return grid;
    }

    private Button CreateToggleTile(string glyph, string label, string state, bool active, bool alert, bool enabled, Action onClick)
    {
        var icon = new TextBlock
        {
            Text = glyph,
            FontFamily = _glyphFont,
            FontSize = 14,
            Foreground = active
                ? (alert ? MutedAudioBrush : AccentEverywhereActive ? _accentBrush : ToggleOnFg)
                : (Brush)FindResource("TextPrimary"),
            VerticalAlignment = VerticalAlignment.Center,
            Width = 18,
            Margin = new Thickness(0, 0, 8, 0)
        };
        var title = new TextBlock
        {
            Text = label,
            FontFamily = _uiFont,
            FontSize = 10.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("TextPrimary")
        };
        var status = new TextBlock
        {
            Text = state,
            FontFamily = _uiFont,
            FontSize = 9.5,
            Foreground = (Brush)FindResource("TextTertiary"),
            Margin = new Thickness(0, 1, 0, 0)
        };

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(title);
        text.Children.Add(status);

        var stack = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 2, 2, 2) };
        stack.Children.Add(icon);
        stack.Children.Add(text);

        var button = new Button
        {
            Style = (Style)FindResource("PickerItemButton"),
            Background = active
                ? (alert ? ToggleAlertBg : AccentEverywhereActive ? _accentTintBrush : ToggleOnBg)
                : new SolidColorBrush(Color.FromArgb(0x0E, 0xFF, 0xFF, 0xFF)),
            Margin = new Thickness(0, 0, 4, 4),
            HorizontalContentAlignment = HorizontalAlignment.Left,
            IsEnabled = enabled,
            Opacity = enabled ? 1 : 0.45,
            Content = stack
        };
        button.Click += (_, e) =>
        {
            e.Handled = true;
            onClick();
            _lastActivity = DateTime.Now;
            // Re-render after the system applies the change.
            RunAfter(120, () =>
            {
                if (_activePicker == PickerKind.QuickToggles)
                {
                    RenderQuickPicker();
                }
            });
        };
        return button;
    }

    // ───────────────────────── System alerts ─────────────────────────

    private void OnMicMuteChanged(bool muted)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (_activePicker == PickerKind.QuickToggles)
            {
                RenderQuickPicker();
            }

            if (!_initialized || !_settings.Current.SystemAlerts)
            {
                return;
            }

            ShowToast(muted ? "" : "", muted ? "Microphone off" : "Microphone on", null, 1600);
        }));
    }

    /// <summary>Warns once at 20% and once at 10% per discharge cycle (resets when plugged in).</summary>
    private void CheckLowBattery(int percent, bool charging)
    {
        if (charging || !_battery.HasBattery)
        {
            _lowBatteryAnnounced = 101;
            return;
        }

        var threshold = percent <= 10 ? 10 : percent <= 20 ? 20 : 0;
        if (threshold == 0 || threshold >= _lowBatteryAnnounced || !_settings.Current.SystemAlerts)
        {
            return;
        }

        _lowBatteryAnnounced = threshold;
        var label = $"Battery {percent}%";
        var remaining = System.Windows.Forms.SystemInformation.PowerStatus.BatteryLifeRemaining;
        if (remaining > 0)
        {
            var time = TimeSpan.FromSeconds(remaining);
            label += time.TotalHours >= 1
                ? $" · ~{(int)time.TotalHours}h {time.Minutes}m left"
                : $" · ~{Math.Max(1, time.Minutes)}m left";
        }

        ShowToast("", label, percent / 100.0, 3600);
    }
}

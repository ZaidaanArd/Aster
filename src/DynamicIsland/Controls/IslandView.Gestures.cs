using System.Windows;
using System.Windows.Threading;

namespace DynamicIsland.Controls;

/// <summary>Horizontal swipe gestures on the pill and the live network speed in the header.</summary>
public partial class IslandView
{
    private const double SpeedThresholdBytes = 300 * 1024;

    private DispatcherTimer? _netSpeedTimer;
    private double _hScrollAccumulated;
    private DateTime _hScrollLast = DateTime.MinValue;
    private DateTime _hScrollCooldownUntil = DateTime.MinValue;

    // ───────────────────────── Gestures ─────────────────────────

    /// <summary>
    /// WM_MOUSEHWHEEL on the collapsed pill (touchpad two-finger swipe or tilt wheel):
    /// media → next/previous track, focus or timer → ±1 minute. One swipe = one action.
    /// </summary>
    public bool TryHandleHorizontalScroll(Point screenPoint, int delta)
    {
        if (!_initialized || !IsVisible || _expanded || _peekActive || delta == 0)
        {
            return false;
        }

        try
        {
            var local = PointFromScreen(screenPoint);
            if (local.X < 0 || local.Y < 0 || local.X > ActualWidth || local.Y > ActualHeight)
            {
                return false;
            }
        }
        catch
        {
            return false;
        }

        var now = DateTime.UtcNow;
        if (now - _hScrollLast > TimeSpan.FromMilliseconds(400))
        {
            _hScrollAccumulated = 0;
        }

        _hScrollLast = now;
        if (now < _hScrollCooldownUntil)
        {
            return true;
        }

        _hScrollAccumulated += delta;
        if (Math.Abs(_hScrollAccumulated) < 120)
        {
            return true;
        }

        var forward = _hScrollAccumulated > 0;
        _hScrollAccumulated = 0;
        _hScrollCooldownUntil = now.AddMilliseconds(650);
        _lastActivity = DateTime.Now;
        PerformSwipe(forward);
        return true;
    }

    private void PerformSwipe(bool forward)
    {
        var minute = TimeSpan.FromMinutes(forward ? 1 : -1);
        switch (ResolveActivities().Primary)
        {
            case ActivityKind.Media:
                NoteSkip(forward);
                _ = forward ? _media.NextAsync() : _media.PreviousAsync();
                ShowToast(forward ? "" : "", forward ? "Next track" : "Previous track", null, 1100);
                break;
            case ActivityKind.Focus:
                _focus.AdjustRemaining(minute);
                SetClockText();
                break;
            case ActivityKind.Timer when _timers.Soonest is { } timer:
                _timers.Adjust(timer, minute);
                SetClockText();
                break;
        }
    }

    // ───────────────────────── Network speed ─────────────────────────

    private void UpdateNetSpeedTimer()
    {
        var run = _initialized && _expanded && IsVisible;
        if (run)
        {
            if (_netSpeedTimer is null)
            {
                _netSpeedTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                _netSpeedTimer.Tick += (_, _) => SampleNetSpeed();
            }

            if (!_netSpeedTimer.IsEnabled)
            {
                _network.ResetSpeed();
                _network.SampleSpeed();
                _netSpeedTimer.Start();
            }
        }
        else if (_netSpeedTimer?.IsEnabled == true)
        {
            _netSpeedTimer.Stop();
            NetSpeedText.Visibility = Visibility.Collapsed;
            ApplyWeather();
            UpdateWaterWidget();
        }
    }

    private void SampleNetSpeed()
    {
        if (_network.SampleSpeed() is not { } speed)
        {
            return;
        }

        // Hidden by the user: weather and water keep their place.
        var busy = speed.Down + speed.Up >= SpeedThresholdBytes && HeaderAllowed("netspeed");
        NetSpeedText.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        NetSpeedText.Text = $"↓{FormatCompact(speed.Down)} ↑{FormatCompact(speed.Up)}";

        // The header is narrow: while traffic is shown, weather and water step aside.
        WeatherWidget.Visibility = HeaderVisibility("weather", !busy && _weatherInfo is not null && _settings.Current.Weather);
        if (_settings.Current.WaterReminderEnabled)
        {
            WaterButton.Visibility = HeaderVisibility("water", !busy);
        }
        WifiGlyph.ToolTip = $"Download {FormatRate(speed.Down)} · Upload {FormatRate(speed.Up)}";
    }

    private static string FormatCompact(double bytesPerSecond) => bytesPerSecond switch
    {
        >= 1024 * 1024 => $"{bytesPerSecond / (1024 * 1024):0.0}M",
        _ => $"{bytesPerSecond / 1024:0}K"
    };

    private static string FormatRate(double bytesPerSecond) => bytesPerSecond switch
    {
        >= 1024 * 1024 => $"{bytesPerSecond / (1024 * 1024):0.0} MB/s",
        >= 1024 => $"{bytesPerSecond / 1024:0} KB/s",
        _ => $"{bytesPerSecond:0} B/s"
    };
}

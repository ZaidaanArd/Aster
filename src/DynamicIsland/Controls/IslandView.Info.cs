using System.Windows;
using System.Windows.Media;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>Named timers, prayer times and weather as island activities / header info.</summary>
public partial class IslandView
{
    private const int PrayerCountdownMinutes = 30;

    private static readonly Brush TimerBrush = CreateFrozen(Color.FromRgb(0x5C, 0xD6, 0xC0));
    private static readonly Brush TimerPausedBrush = CreateFrozen(Color.FromArgb(0x99, 0x5C, 0xD6, 0xC0));
    private static readonly Brush PrayerBrush = CreateFrozen(Color.FromRgb(0x8F, 0xE3, 0xA1));
    private static readonly Brush RainBrush = CreateFrozen(Color.FromRgb(0x7C, 0xC4, 0xFF));

    private readonly PrayerTimesService _prayers;
    private readonly WeatherService _weather;
    private PrayerTime? _nextPrayer;
    private bool _prayerActivityWasActive;
    private WeatherInfo? _weatherInfo;
    private DateTime _lastRainAlert = DateTime.MinValue;

    private bool PrayerActivityActive =>
        _nextPrayer is { } prayer &&
        prayer.Time > DateTime.Now &&
        prayer.Time - DateTime.Now <= TimeSpan.FromMinutes(PrayerCountdownMinutes);

    /// <summary>"27°" next to the idle clock when weather is on.</summary>
    private string? WeatherSuffix =>
        _weatherInfo is { } weather && _settings.Current.Weather
            ? $"{Math.Round(weather.TemperatureC):0}°"
            : null;

    // ───────────────────────── Named timers ─────────────────────────

    private void ShowTimersView(bool show)
    {
        _timersView.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        _focusView.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnTimersChanged()
    {
        _focusView.SetTimerCount(_timers.Timers.Count);
        UpdateCompactVisual(animate: true);
    }

    private void OnTimersTick()
    {
        if (_bubbleWanted && _bubbleActivity == ActivityKind.Timer)
        {
            UpdateBubbleContent();
        }

        if (ResolveActivities().Primary == ActivityKind.Timer)
        {
            SetClockText();
        }
    }

    private void OnTimerCompleted(NamedTimer timer)
    {
        System.Media.SystemSounds.Asterisk.Play();
        TriggerMascotHappy(5);
        EnqueueNotification(new IslandNotification(
            -3,
            "Aster.Timer",
            $"{timer.Name} done",
            $"{Math.Round(timer.Duration.TotalMinutes):0} min",
            null,
            DateTime.Now,
            NotificationKind.Timer));
    }

    // ───────────────────────── Prayer times ─────────────────────────

    private void OnPrayersChanged()
    {
        if (!_initialized)
        {
            return;
        }

        _nextPrayer = _prayers.Next(DateTime.Now);
        PrayerHeaderText.Text = _nextPrayer is { } next ? $"{next.Name} {next.Time:HH:mm}" : string.Empty;
        PrayerHeaderText.Visibility = _nextPrayer is null ? Visibility.Collapsed : Visibility.Visible;

        var active = PrayerActivityActive;
        if (active != _prayerActivityWasActive)
        {
            _prayerActivityWasActive = active;
            UpdateCompactVisual(animate: true);
            return;
        }

        if (active)
        {
            SetClockText();
            if (_bubbleWanted && _bubbleActivity == ActivityKind.Prayer)
            {
                UpdateBubbleContent();
            }
        }
    }

    private void OnPrayerArrived(PrayerTime prayer)
    {
        if (!_initialized)
        {
            return;
        }

        if (_settings.Current.PrayerChime)
        {
            System.Media.SystemSounds.Exclamation.Play();
        }

        var place = _settings.Current.LocationName.Split(',')[0].Trim();
        EnqueueNotification(new IslandNotification(
            -4,
            "Aster.Prayer",
            $"Waktunya {prayer.Name}",
            string.IsNullOrEmpty(place) ? $"{prayer.Time:HH:mm}" : $"{prayer.Time:HH:mm} · {place}",
            null,
            DateTime.Now,
            NotificationKind.Prayer));
        OnPrayersChanged();
    }

    // ───────────────────────── Weather ─────────────────────────

    private void OnWeatherUpdated(WeatherInfo? weather)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _weatherInfo = weather;
            ApplyWeather();

            if (weather is not null &&
                _settings.Current.Weather &&
                weather.RainChanceNextHour >= 60 &&
                !MeetingActive &&
                !WeatherService.IsRainy(weather.Code) &&
                DateTime.Now - _lastRainAlert > TimeSpan.FromHours(3))
            {
                _lastRainAlert = DateTime.Now;
                ShowToast("", $"Rain likely within an hour · {weather.RainChanceNextHour}%", null, 3200);
            }
        }));
    }

    private void ApplyWeather()
    {
        if (!_initialized)
        {
            return;
        }

        var weather = _settings.Current.Weather ? _weatherInfo : null;
        WeatherWidget.Visibility = weather is null ? Visibility.Collapsed : Visibility.Visible;
        if (weather is not null)
        {
            WeatherGlyph.Text = WeatherService.Glyph(weather.Code, weather.IsDay);
            WeatherGlyph.Foreground = WeatherService.IsRainy(weather.Code) ? RainBrush : (Brush)FindResource("TextSecondary");
            WeatherTempText.Text = $"{Math.Round(weather.TemperatureC):0}°";
            WeatherWidget.ToolTip = $"{weather.TemperatureC:0.#}°C · rain next hour {weather.RainChanceNextHour}%" +
                                    (string.IsNullOrEmpty(_settings.Current.LocationName) ? string.Empty : $"\n{_settings.Current.LocationName}");
        }

        SetClockText();
        UpdateWeatherMood();
    }
}

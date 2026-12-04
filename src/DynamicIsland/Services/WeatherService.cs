using System.Globalization;
using System.Net.Http;
using System.Text.Json;

namespace DynamicIsland.Services;

public sealed record WeatherInfo(double TemperatureC, int Code, bool IsDay, int RainChanceNextHour, DateTime FetchedAt);

/// <summary>
/// Current temperature + condition and rain chance for the next hour from Open-Meteo (no API key).
/// Refreshes every 30 minutes while a location is set; only the saved coordinates are sent.
/// </summary>
public sealed class WeatherService : IDisposable
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12) };
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(30);

    private readonly SettingsService _settings;
    private Timer? _timer;
    private int _busy;
    private bool _disposed;

    public event Action<WeatherInfo?>? Updated;

    public WeatherInfo? Current { get; private set; }

    public WeatherService(SettingsService settings)
    {
        _settings = settings;
    }

    private bool IsActive => _settings.Current.Weather && _settings.Current.HasLocation;

    public void Start()
    {
        _timer ??= new Timer(_ => _ = RefreshAsync(), null, TimeSpan.FromSeconds(3), Interval);
    }

    /// <summary>Call after the location or toggle changes.</summary>
    public void Refresh() => _ = RefreshAsync();

    private async Task RefreshAsync()
    {
        if (_disposed || Interlocked.Exchange(ref _busy, 1) == 1)
        {
            return;
        }

        try
        {
            if (!IsActive)
            {
                if (Current is not null)
                {
                    Current = null;
                    Updated?.Invoke(null);
                }

                return;
            }

            var lat = _settings.Current.Latitude!.Value.ToString(CultureInfo.InvariantCulture);
            var lon = _settings.Current.Longitude!.Value.ToString(CultureInfo.InvariantCulture);
            var url = $"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}" +
                      "&current=temperature_2m,weather_code,is_day&hourly=precipitation_probability" +
                      "&forecast_hours=2&timezone=auto";

            using var response = await Http.GetAsync(url).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream).ConfigureAwait(false);

            var current = doc.RootElement.GetProperty("current");
            var rain = 0;
            if (doc.RootElement.TryGetProperty("hourly", out var hourly) &&
                hourly.TryGetProperty("precipitation_probability", out var probs))
            {
                foreach (var p in probs.EnumerateArray())
                {
                    if (p.ValueKind == JsonValueKind.Number)
                    {
                        rain = Math.Max(rain, p.GetInt32());
                    }
                }
            }

            Current = new WeatherInfo(
                current.GetProperty("temperature_2m").GetDouble(),
                current.GetProperty("weather_code").GetInt32(),
                current.TryGetProperty("is_day", out var day) && day.GetInt32() == 1,
                rain,
                DateTime.Now);
            Updated?.Invoke(Current);
        }
        catch (Exception ex)
        {
            DebugLog.Write($"weather: refresh failed {ex.Message}");
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    /// <summary>Segoe Fluent glyph for a WMO weather code.</summary>
    public static string Glyph(int code, bool isDay) => code switch
    {
        0 or 1 => isDay ? "" : "",
        >= 95 => "",
        _ => ""
    };

    public static bool IsRainy(int code) => code is >= 51 and <= 67 or >= 80 and <= 82 or >= 95;

    public void Dispose()
    {
        _disposed = true;
        _timer?.Dispose();
    }
}

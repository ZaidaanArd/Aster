using System.Net.Http;
using System.Text.Json;

namespace DynamicIsland.Services;

public sealed record LocationResult(string Name, double Latitude, double Longitude, string TimeZone);

/// <summary>
/// Turns a city name typed in Settings into coordinates via the Open-Meteo geocoding API.
/// Called only when the user presses "Find"; only the city text is sent.
/// </summary>
public static class LocationService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    public static async Task<LocationResult?> FindAsync(string city)
    {
        if (string.IsNullOrWhiteSpace(city))
        {
            return null;
        }

        var url = "https://geocoding-api.open-meteo.com/v1/search?count=1&language=en&format=json&name=" +
                  Uri.EscapeDataString(city.Trim());
        using var response = await Http.GetAsync(url).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        await using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream).ConfigureAwait(false);

        if (!doc.RootElement.TryGetProperty("results", out var results) || results.GetArrayLength() == 0)
        {
            return null;
        }

        var first = results[0];
        var name = first.GetProperty("name").GetString() ?? city;
        var region = first.TryGetProperty("admin1", out var admin) ? admin.GetString() : null;
        var country = first.TryGetProperty("country", out var c) ? c.GetString() : null;
        var label = string.Join(", ", new[] { name, region, country }.Where(p => !string.IsNullOrWhiteSpace(p)).Distinct());

        return new LocationResult(
            label,
            first.GetProperty("latitude").GetDouble(),
            first.GetProperty("longitude").GetDouble(),
            first.TryGetProperty("timezone", out var tz) ? tz.GetString() ?? string.Empty : string.Empty);
    }
}

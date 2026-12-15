using System.Windows;

namespace DynamicIsland.Controls;

/// <summary>One item of the open island's header that the user can switch off in Settings.</summary>
/// <remarks><paramref name="IconKey"/> names a geometry resource used instead of the glyph.</remarks>
public sealed record HeaderItem(string Id, string Glyph, string Title, string Description, string Tint, string? IconKey = null);

/// <summary>
/// The header along the top of the open island is the user's to arrange: every item can be
/// switched off in Settings → Appearance → Header. Each item still hides itself when it has
/// nothing to show (no battery, no weather yet); this only adds the user's say on top.
/// </summary>
public partial class IslandView
{
    public static IReadOnlyList<HeaderItem> HeaderItems { get; } = new[]
    {
        new HeaderItem("date", "\uE787", "Date", "The day and date before the clock.", "TintRed"),
        new HeaderItem("prayer", "\uE708", "Next prayer", "The next prayer and its time, when prayer times are on.", "TintMint"),
        new HeaderItem("bell", "\uEA8F", "Notifications", "The bell that opens the Inbox, with a dot for new ones.", "TintOrange"),
        new HeaderItem("water", string.Empty, "Water", "Glasses today, when the water reminder is on. Click to log one.", "TintTeal", "DropGeometry"),
        new HeaderItem("audio", "\uE767", "Audio output", "Switch speakers and headphones, or set each app's volume.", "TintPink"),
        new HeaderItem("netspeed", "\uE896", "Network speed", "Download and upload speed while something big is moving.", "TintGreen"),
        new HeaderItem("weather", "\uE753", "Weather", "Temperature and sky, when weather is on.", "TintTeal"),
        new HeaderItem("wifi", "\uE701", "Wi-Fi", "Dims when you're offline.", "TintIndigo"),
        new HeaderItem("battery", "\uE83F", "Battery", "Battery level and percentage on laptops.", "TintGreen")
    };

    private bool HeaderAllowed(string id) =>
        !_settings.Current.HiddenHeaderItems.Contains(id, StringComparer.OrdinalIgnoreCase);

    /// <summary>Visible only when the item has something to show and the user hasn't hidden it.</summary>
    private Visibility HeaderVisibility(string id, bool hasContent) =>
        hasContent && HeaderAllowed(id) ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Re-applies every header item after the user changed the list in Settings.</summary>
    private void ApplyHeaderVisibility()
    {
        if (!_initialized)
        {
            return;
        }

        DateText.Visibility = HeaderVisibility("date", true);
        DateSeparator.Visibility = DateText.Visibility;
        PrayerHeaderText.Visibility = HeaderVisibility("prayer", _nextPrayer is not null);
        NotificationHistoryButton.Visibility = HeaderVisibility("bell", true);
        WifiGlyph.Visibility = HeaderVisibility("wifi", true);
        if (!HeaderAllowed("netspeed"))
        {
            NetSpeedText.Visibility = Visibility.Collapsed;
        }

        ApplyWeather();
        UpdateWaterWidget();
        UpdateAudioWidget();
        UpdateBattery(_battery.Percent, _battery.IsCharging);
    }
}

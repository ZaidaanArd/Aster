using System.IO;
using System.Text.Json;

namespace DynamicIsland.Services;

public sealed class AppSettings
{
    public bool StartWithWindows { get; set; }
    public bool MinimalNotch { get; set; }
    public bool ShowMascot { get; set; } = true;
    public bool HideInFullscreen { get; set; } = true;
    public bool VolumeToast { get; set; } = true;
    public bool BrightnessToast { get; set; } = true;
    public bool LyricsEnabled { get; set; } = true;
    public string LyricsHighlightColor { get; set; } = ColorHex.DefaultLyricsHighlight;
    public bool WaterReminderEnabled { get; set; }
    public int WaterIntervalMinutes { get; set; } = 60;
    public int WaterActiveStartHour { get; set; } = 8;
    public int WaterActiveEndHour { get; set; } = 22;
    public int WaterDailyGoal { get; set; } = 8;
    public int WaterGlassesToday { get; set; }
    public string WaterDate { get; set; } = string.Empty;
    public bool CameraMirror { get; set; } = true;
    public bool GlassBackground { get; set; } = true;
    public string SurfaceTheme { get; set; } = string.Empty;
    public int GlassBlurStrength { get; set; } = 75;
    public bool FloatingIsland { get; set; }
    public bool BouncySpring { get; set; } = true;

    public string ResolveSurfaceTheme()
    {
        if (SurfaceTheme is "Obsidian" or "Frosted" or "AlbumWash" or "PureOled")
        {
            return SurfaceTheme;
        }

        return GlassBackground ? "Obsidian" : "PureOled";
    }
    public int FocusMinutes { get; set; } = 25;
    public int ShortBreakMinutes { get; set; } = 5;
    public int LongBreakMinutes { get; set; } = 15;
    public bool FocusChime { get; set; } = true;
    public int FocusSessionsToday { get; set; }
    public string FocusDate { get; set; } = string.Empty;
    public bool ScrollVolumeEnabled { get; set; } = true;
    public int ScrollVolumeStep { get; set; } = 4;

    // Live activities & glass polish
    public bool SplitPill { get; set; } = true;
    public bool PillLyrics { get; set; } = true;
    public bool GlassSheen { get; set; } = true;
    public bool AccentEverywhere { get; set; } = true;
    public bool MascotDances { get; set; } = true;
    public bool MascotWeather { get; set; } = true;
    public bool MascotAntics { get; set; } = true;
    public bool NotificationGlow { get; set; } = true;

    /// <summary>Header items the user switched off (ids from <c>IslandView.HeaderItems</c>).</summary>
    public List<string> HiddenHeaderItems { get; set; } = new();
    public bool AudioVisualizer { get; set; } = true;

    /// <summary>Per-song lyric timing correction in seconds (key = track key used by the lyrics cache).</summary>
    public Dictionary<string, double> LyricsOffsets { get; set; } = new();

    // Named timers
    public List<TimerPreset> TimerPresets { get; set; } = TimerPreset.Defaults();

    // Location (city typed in Settings, geocoded once) for prayer times & weather
    public string LocationName { get; set; } = string.Empty;
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string TimeZone { get; set; } = string.Empty;
    public bool PrayerTimes { get; set; } = true;
    public bool PrayerChime { get; set; } = true;
    public bool Weather { get; set; } = true;

    public bool HasLocation => Latitude is not null && Longitude is not null;

    // Windows notifications mirrored into the island
    public bool NotificationsEnabled { get; set; } = true;
    public bool NotificationPreview { get; set; } = true;
    public bool NotificationsDuringFocus { get; set; }
    public bool WelcomeBack { get; set; } = true;
    public bool GameMode { get; set; } = true;
    public List<string> NotificationMutedApps { get; set; } = new();

    // Hardware & privacy
    public bool PrivacyIndicator { get; set; } = true;
    public bool MeetingMode { get; set; } = true;
    public bool BluetoothToast { get; set; } = true;

    // Shelf extras & system controls
    public bool ScreenshotToShelf { get; set; } = true;
    public bool ClipboardHistory { get; set; } = true;
    public bool SmartClipboard { get; set; } = true;
    public bool ScreenshotText { get; set; } = true;
    public bool DownloadTracker { get; set; } = true;
    public bool SystemAlerts { get; set; } = true;
    public bool Silenced { get; set; }

    // Global keyboard shortcuts. A missing action uses its default; an empty string switches it off.
    public bool HotkeysEnabled { get; set; } = true;
    public Dictionary<string, string> Hotkeys { get; set; } = new();
}

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public string FilePath { get; }
    public AppSettings Current { get; private set; }
    public event Action? Changed;

    public SettingsService()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DynamicIsland");
        Directory.CreateDirectory(dir);
        FilePath = Path.Combine(dir, "settings.json");
        Current = Load();
    }

    private AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
            }
        }
        catch
        {
            // Corrupt settings should never stop the island from starting.
        }

        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, JsonOptions));
        }
        catch
        {
            // Ignore disk errors.
        }

        Changed?.Invoke();
    }
}

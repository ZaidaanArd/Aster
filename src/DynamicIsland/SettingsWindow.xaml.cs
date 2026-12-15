using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DynamicIsland.Controls;
using DynamicIsland.Interop;
using DynamicIsland.Services;

namespace DynamicIsland;

public partial class SettingsWindow : Window
{
    private static readonly Brush WaterFillBrush = new SolidColorBrush(Color.FromRgb(0x7F, 0xB8, 0xFF));
    private static readonly Brush WaterDoneBrush = new SolidColorBrush(Color.FromRgb(0x32, 0xD7, 0x4B));
    private static readonly Brush WaterTrackBrush = new SolidColorBrush(Color.FromArgb(0x2E, 0xFF, 0xFF, 0xFF));

    private readonly SettingsService _settings;
    private readonly LyricsService _lyrics;
    private readonly WaterService _water;
    private readonly MainWindow _mainWindow;
    private readonly Border[] _waterBars;
    private readonly string _initialPage;
    private readonly BackdropBlurHost _backdropBlur = new();
    private HwndSource? _source;
    private bool _loading;
    private readonly NotificationService? _notifications;

    public SettingsWindow(
        SettingsService settings,
        LyricsService lyrics,
        WaterService water,
        MainWindow mainWindow,
        double islandHeight,
        string initialPage = "General",
        NotificationService? notifications = null)
    {
        _settings = settings;
        _notifications = notifications;
        _lyrics = lyrics;
        _water = water;
        _mainWindow = mainWindow;
        _initialPage = initialPage;

        InitializeComponent();

        _waterBars = new[]
        {
            WaterSettingsBar1, WaterSettingsBar2, WaterSettingsBar3, WaterSettingsBar4,
            WaterSettingsBar5, WaterSettingsBar6, WaterSettingsBar7, WaterSettingsBar8
        };

        PositionBelowIsland(islandHeight);
        LoadFromSettings();
        ShowPage(_initialPage);

        SourceInitialized += OnSourceInitialized;
        LocationChanged += OnSettingsBoundsChanged;
        SizeChanged += OnSettingsBoundsChanged;
        IsVisibleChanged += OnSettingsVisibilityChanged;
        _water.StateChanged += OnWaterStateChanged;
        Closed += OnSettingsWindowClosed;

        var version = typeof(SettingsWindow).Assembly.GetName().Version;
        VersionText.Text = $"v{version?.ToString(3) ?? "0.12.0"}";
        AboutVersionText.Text = $"Version {version?.ToString(3) ?? "0.12.0"} \u00B7 for Windows 10 & 11";
        DataPathText.Text = _settings.FilePath;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        _source = HwndSource.FromHwnd(hwnd);
        _source?.AddHook(WndProc);

        if (NativeMethods.GetWindowRect(hwnd, out var rect))
        {
            if (_backdropBlur.Initialize(hwnd, rect.Left, rect.Top, rect.Width, rect.Height, topmost: false))
            {
                ApplyBackdropTheme();
                SyncSettingsBackdrop();
                _backdropBlur.SetVisible(IsVisible);
            }
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == DCompGlassInterop.WM_WINDOWPOSCHANGED)
        {
            SyncSettingsBackdrop();
        }

        return IntPtr.Zero;
    }

    private void OnSettingsBoundsChanged(object? sender, EventArgs e)
    {
        SyncSettingsBackdrop();
    }

    private void OnSettingsVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        _backdropBlur.SetVisible(IsVisible);
        if (IsVisible)
        {
            SyncSettingsBackdrop();
        }
    }

    private void SyncSettingsBackdrop()
    {
        if (!_backdropBlur.IsActive)
        {
            return;
        }

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || !NativeMethods.GetWindowRect(hwnd, out var rect))
        {
            return;
        }

        _backdropBlur.SyncPosition(rect.Left, rect.Top, rect.Width, rect.Height, hwnd);
        var w = ActualWidth > 0 ? ActualWidth : Width;
        var h = ActualHeight > 0 ? ActualHeight : Height;
        var dpi = VisualTreeHelper.GetDpi(this);
        _backdropBlur.UpdateCapsule(
            10.5,
            10.5,
            Math.Max(0, w - 21.0),
            Math.Max(0, h - 21.0),
            21.5,
            21.5,
            dpi.DpiScaleX,
            dpi.DpiScaleY);
    }

    public void ApplyBackdropTheme()
    {
        var theme = _settings.Current.ResolveSurfaceTheme();
        var blurStrength = Math.Clamp(_settings.Current.GlassBlurStrength, 0, 100);
        var (enabled, radius, saturation) = IslandView.ComputeBackdropStyle(theme, blurStrength);
        _backdropBlur.SetBlurStyle(enabled, radius, saturation);

        var useBlur = _backdropBlur.IsActive && enabled;
        if (theme == "PureOled")
        {
            WindowSurface.Background = new SolidColorBrush(Color.FromRgb(0x06, 0x06, 0x08));
            WindowSurface.BorderBrush = new SolidColorBrush(Color.FromArgb(0x1C, 0xFF, 0xFF, 0xFF));
        }
        else if (useBlur && theme == "Frosted")
        {
            WindowSurface.Background = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new(Color.FromArgb(0x88, 0x1A, 0x1E, 0x2F), 0),
                    new(Color.FromArgb(0x9E, 0x0E, 0x11, 0x1D), 0.58),
                    new(Color.FromArgb(0xB0, 0x09, 0x0B, 0x13), 1)
                },
                new Point(0, 0),
                new Point(0.8, 1));
            WindowSurface.BorderBrush = (Brush)FindResource("IslandFrostedRimBrush");
        }
        else if (useBlur && theme == "AlbumWash")
        {
            WindowSurface.Background = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new(Color.FromArgb(0x9E, 0x24, 0x18, 0x28), 0),
                    new(Color.FromArgb(0xB2, 0x12, 0x0E, 0x18), 0.58),
                    new(Color.FromArgb(0xC2, 0x0A, 0x09, 0x10), 1)
                },
                new Point(0, 0),
                new Point(0.8, 1));
            WindowSurface.BorderBrush = (Brush)FindResource("IslandFrostedRimBrush");
        }
        else if (useBlur)
        {
            WindowSurface.Background = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new(Color.FromArgb(0xB4, 0x15, 0x16, 0x1F), 0),
                    new(Color.FromArgb(0xC6, 0x0C, 0x0C, 0x12), 0.58),
                    new(Color.FromArgb(0xD4, 0x07, 0x07, 0x0B), 1)
                },
                new Point(0, 0),
                new Point(0.8, 1));
            WindowSurface.BorderBrush = (Brush)FindResource("IslandRimBrush");
        }
        else
        {
            WindowSurface.Background = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new(Color.FromRgb(0x15, 0x15, 0x1B), 0),
                    new(Color.FromRgb(0x0C, 0x0C, 0x11), 0.58),
                    new(Color.FromRgb(0x07, 0x07, 0x0A), 1)
                },
                new Point(0, 0),
                new Point(0.8, 1));
            WindowSurface.BorderBrush = new SolidColorBrush(Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF));
        }

        UpdateAppearancePreview();
    }

    private void PositionBelowIsland(double islandHeight)
    {
        var workArea = SystemParameters.WorkArea;
        const double gap = 8;

        Width = Math.Min(Width, Math.Max(620, workArea.Width - 24));
        Height = Math.Min(Height, Math.Max(440, workArea.Height - islandHeight - gap - 16));

        var top = islandHeight + gap;
        if (top + Height > workArea.Bottom)
        {
            top = Math.Max(workArea.Top, workArea.Bottom - Height);
        }

        if (top < workArea.Top)
        {
            top = workArea.Top;
        }

        Left = workArea.Left + (workArea.Width - Width) / 2;
        Top = top;
    }

    private void LoadFromSettings()
    {
        _loading = true;
        var settings = _settings.Current;

        ChkStartup.IsChecked = settings.StartWithWindows;
        ChkFullscreen.IsChecked = settings.HideInFullscreen;
        ChkFloating.IsChecked = settings.FloatingIsland;
        ChkMascot.IsChecked = settings.ShowMascot;
        ChkMinimal.IsChecked = settings.MinimalNotch;
        ChkVolume.IsChecked = settings.VolumeToast;
        ChkBrightness.IsChecked = settings.BrightnessToast;
        ChkScrollVolume.IsChecked = settings.ScrollVolumeEnabled;
        ChkBouncy.IsChecked = settings.BouncySpring;
        ChkLyrics.IsChecked = settings.LyricsEnabled;
        ChkChime.IsChecked = settings.FocusChime;
        ChkWater.IsChecked = settings.WaterReminderEnabled;
        ChkSplitPill.IsChecked = settings.SplitPill;
        ChkPillLyrics.IsChecked = settings.PillLyrics;
        ChkSheen.IsChecked = settings.GlassSheen;
        ChkNotifications.IsChecked = settings.NotificationsEnabled;
        ChkNotificationPreview.IsChecked = settings.NotificationPreview;
        ChkNotificationsFocus.IsChecked = settings.NotificationsDuringFocus;
        ChkWelcomeBack.IsChecked = settings.WelcomeBack;
        ChkPrivacy.IsChecked = settings.PrivacyIndicator;
        ChkBluetooth.IsChecked = settings.BluetoothToast;
        ChkSystemAlerts.IsChecked = settings.SystemAlerts;
        ChkVisualizer.IsChecked = settings.AudioVisualizer;
        ChkMeetingMode.IsChecked = settings.MeetingMode;
        ChkScreenshotShelf.IsChecked = settings.ScreenshotToShelf;
        ChkAccentEverywhere.IsChecked = settings.AccentEverywhere;
        ChkMascotDance.IsChecked = settings.MascotDances;
        ChkMascotWeather.IsChecked = settings.MascotWeather;
        ChkPrayer.IsChecked = settings.PrayerTimes;
        ChkPrayerChime.IsChecked = settings.PrayerChime;
        ChkWeather.IsChecked = settings.Weather;
        TxtCity.Text = settings.LocationName.Split(',')[0].Trim();
        UpdateLocationStatus();
        TxtTimerPresets.Text = string.Join(Environment.NewLine,
            (settings.TimerPresets.Count > 0 ? settings.TimerPresets : TimerPreset.Defaults())
                .Select(p => $"{p.Name} = {p.Minutes}"));
        ChkClipboard.IsChecked = settings.ClipboardHistory;
        ChkSmartClipboard.IsChecked = settings.SmartClipboard;
        ChkScreenshotText.IsChecked = settings.ScreenshotText;
        ChkDownloads.IsChecked = settings.DownloadTracker;
        ChkHotkeys.IsChecked = settings.HotkeysEnabled;
        ChkNotificationGlow.IsChecked = settings.NotificationGlow;
        ChkMascotAntics.IsChecked = settings.MascotAntics;
        ChkGameMode.IsChecked = settings.GameMode;
        BuildHeaderItems();
        BuildHotkeyRows();

        TxtScrollStep.Text = Math.Clamp(settings.ScrollVolumeStep, 1, 10).ToString();
        TxtFocus.Text = settings.FocusMinutes.ToString();
        TxtShort.Text = settings.ShortBreakMinutes.ToString();
        TxtLong.Text = settings.LongBreakMinutes.ToString();
        TxtWaterInterval.Text = Math.Clamp(settings.WaterIntervalMinutes, 1, 240).ToString();
        TxtWaterStart.Text = Math.Clamp(settings.WaterActiveStartHour, 0, 23).ToString();
        TxtWaterEnd.Text = Math.Clamp(settings.WaterActiveEndHour, 0, 23).ToString();
        TxtWaterGoal.Text = Math.Clamp(settings.WaterDailyGoal, 1, 20).ToString();

        var lyricColor = ColorHex.TryParse(settings.LyricsHighlightColor, out var parsedColor)
            ? parsedColor
            : Color.FromRgb(0x7C, 0x9C, 0xFF);
        var lyricHex = ColorHex.Format(lyricColor);
        TxtLyricsColor.Text = lyricHex;
        UpdateLyricsColorPreview(lyricColor);
        UpdateLyricsColorSwatches(lyricHex);

        _loading = false;
        UpdateAppearancePreview();
        UpdateWaterStatus();
        UpdateNotificationSection();
    }

    /// <summary>One switch per header item (Appearance → Header).</summary>
    private void BuildHeaderItems()
    {
        HeaderItemsList.Children.Clear();
        var first = true;
        foreach (var item in IslandView.HeaderItems)
        {
            if (!first)
            {
                HeaderItemsList.Children.Add(new Border { Style = (Style)FindResource("SettingsDivider") });
            }

            first = false;
            var toggle = new CheckBox
            {
                Style = (Style)FindResource("ToggleSwitch"),
                IsChecked = !_settings.Current.HiddenHeaderItems.Contains(item.Id, StringComparer.OrdinalIgnoreCase)
            };
            var id = item.Id;
            toggle.Checked += (_, _) => SetHeaderItemShown(id, true);
            toggle.Unchecked += (_, _) => SetHeaderItemShown(id, false);

            var row = new SettingsRow
            {
                Glyph = item.Glyph,
                Tint = (Brush)FindResource(item.Tint),
                Title = item.Title,
                Description = item.Description,
                Content = toggle
            };
            if (item.IconKey is { } key)
            {
                row.IconData = (Geometry)FindResource(key);
            }

            HeaderItemsList.Children.Add(row);
        }
    }

    private static readonly Dictionary<string, (string Glyph, string Tint)> HotkeyLooks = new()
    {
        [HotkeyActions.Toggle] = ("\uE8A7", "TintIndigo"),
        [HotkeyActions.Music] = ("\uE8D6", "TintPink"),
        [HotkeyActions.Shelf] = ("\uE8B7", "TintBlue"),
        [HotkeyActions.Focus] = ("\uE916", "TintOrange"),
        [HotkeyActions.Inbox] = ("\uEA8F", "TintRed"),
        [HotkeyActions.Picker] = ("\uE790", "TintPurple")
    };

    private string? _recordingHotkey;
    private Button? _recordingButton;

    /// <summary>One row per shortcut; click its keys to record new ones.</summary>
    private void BuildHotkeyRows()
    {
        HotkeyList.Children.Clear();
        var enabled = _settings.Current.HotkeysEnabled;
        foreach (var (id, title, _) in HotkeyActions.All)
        {
            HotkeyList.Children.Add(new Border { Style = (Style)FindResource("SettingsDivider") });

            var keys = HotkeyActions.Resolve(_settings.Current, id);
            var button = new Button
            {
                Style = (Style)FindResource("DarkButton"),
                Content = string.IsNullOrEmpty(keys) ? "Not set" : keys,
                FontSize = 10,
                Padding = new Thickness(10, 3, 10, 3),
                MinWidth = 118,
                IsEnabled = enabled,
                ToolTip = "Click, then press the new keys. Esc cancels, Backspace clears."
            };
            button.Click += (_, _) => BeginRecordHotkey(id, button);

            var look = HotkeyLooks.TryGetValue(id, out var found) ? found : (Glyph: "\uE765", Tint: "TintGray");
            HotkeyList.Children.Add(new SettingsRow
            {
                Glyph = look.Glyph,
                Tint = (Brush)FindResource(look.Tint),
                Title = title,
                Description = enabled && _mainWindow.HotkeyFailed(id)
                    ? "Another app already uses these keys. Pick different ones."
                    : null,
                Content = button
            });
        }
    }

    private void BeginRecordHotkey(string id, Button button)
    {
        EndRecordHotkey(apply: false);
        _recordingHotkey = id;
        _recordingButton = button;
        button.Content = "Press keys\u2026";
        _mainWindow.SuspendHotkeys();
        PreviewKeyDown += OnHotkeyRecordKeyDown;
        Deactivated += OnHotkeyRecordDeactivated;
    }

    private void OnHotkeyRecordDeactivated(object? sender, EventArgs e)
    {
        EndRecordHotkey(apply: true);
        BuildHotkeyRows();
    }

    private void OnHotkeyRecordKeyDown(object sender, KeyEventArgs e)
    {
        if (_recordingHotkey is not { } id || _recordingButton is not { } button)
        {
            return;
        }

        e.Handled = true;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var modifiers = Keyboard.Modifiers;

        if (key == Key.Escape)
        {
            EndRecordHotkey(apply: true);
            BuildHotkeyRows();
            return;
        }

        if (key is Key.Back or Key.Delete && modifiers == ModifierKeys.None)
        {
            SaveHotkey(id, string.Empty);
            return;
        }

        if (HotkeyGesture.IsModifierKey(key))
        {
            var held = new HotkeyGesture(modifiers, Key.None).ToString();
            button.Content = held.Replace("+None", "+\u2026");
            return;
        }

        var gesture = new HotkeyGesture(modifiers, key);
        if (!gesture.IsValid)
        {
            button.Content = "Add Ctrl or Alt\u2026";
            return;
        }

        SaveHotkey(id, gesture.ToString());
    }

    private void SaveHotkey(string id, string keys)
    {
        var hotkeys = _settings.Current.Hotkeys;
        if (keys.Length > 0)
        {
            // One shortcut, one action: the old owner of these keys lets go of them.
            foreach (var (other, _, _) in HotkeyActions.All)
            {
                if (other != id && string.Equals(HotkeyActions.Resolve(_settings.Current, other), keys, StringComparison.OrdinalIgnoreCase))
                {
                    hotkeys[other] = string.Empty;
                }
            }
        }

        hotkeys[id] = keys;
        _settings.Save();
        EndRecordHotkey(apply: true);
        BuildHotkeyRows();
    }

    private void EndRecordHotkey(bool apply)
    {
        if (_recordingHotkey is null)
        {
            return;
        }

        PreviewKeyDown -= OnHotkeyRecordKeyDown;
        Deactivated -= OnHotkeyRecordDeactivated;
        _recordingHotkey = null;
        _recordingButton = null;
        if (apply)
        {
            _mainWindow.ApplyHotkeys();
        }
    }

    private void SetHeaderItemShown(string id, bool shown)
    {
        if (_loading)
        {
            return;
        }

        var hidden = _settings.Current.HiddenHeaderItems;
        hidden.RemoveAll(h => string.Equals(h, id, StringComparison.OrdinalIgnoreCase));
        if (!shown)
        {
            hidden.Add(id);
        }

        _settings.Save();
        _mainWindow.ApplyIslandSettings();
    }

    private void UpdateNotificationSection()
    {
        var enabled = _settings.Current.NotificationsEnabled;
        ChkNotificationPreview.IsEnabled = enabled;
        ChkNotificationsFocus.IsEnabled = enabled;
        NotificationStatusText.Text = _notifications?.IsAvailable == true
            ? "Read locally from the Windows notification history. Nothing is uploaded."
            : "Windows notification history was not found on this PC, so notifications cannot be mirrored.";

        NotificationAppsList.Children.Clear();
        var seen = _notifications?.SeenApps ?? new Dictionary<string, string>();
        var apps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var muted in _settings.Current.NotificationMutedApps)
        {
            apps[muted] = seen.TryGetValue(muted, out var name) ? name : AppIdentity.PrettifyId(muted);
        }

        foreach (var (id, name) in seen)
        {
            apps[id] = name;
        }

        foreach (var (id, name) in apps.OrderBy(a => a.Value, StringComparer.CurrentCultureIgnoreCase))
        {
            NotificationAppsList.Children.Add(CreateNotificationAppRow(id, name));
        }

        NotificationAppsEmpty.Visibility = apps.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateLocationStatus()
    {
        var current = _settings.Current;
        LocationStatusText.Text = current.HasLocation
            ? $"\u2713 {current.LocationName}"
            : "No location set yet \u2014 type your city and press Find.";
    }

    private void OnCityKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            OnFindCityClick(sender, e);
        }
    }

    private async void OnFindCityClick(object sender, RoutedEventArgs e)
    {
        var city = TxtCity.Text.Trim();
        if (city.Length == 0)
        {
            return;
        }

        FindCityButton.IsEnabled = false;
        LocationStatusText.Text = "Searching\u2026";
        try
        {
            var result = await LocationService.FindAsync(city);
            if (result is null)
            {
                LocationStatusText.Text = $"Couldn't find \"{city}\". Try a nearby larger city.";
                return;
            }

            var current = _settings.Current;
            current.LocationName = result.Name;
            current.Latitude = result.Latitude;
            current.Longitude = result.Longitude;
            current.TimeZone = result.TimeZone;
            _settings.Save();
            UpdateLocationStatus();
            _mainWindow.RefreshLocationServices();
        }
        catch
        {
            LocationStatusText.Text = "Couldn't reach Open-Meteo. Check your connection and try again.";
        }
        finally
        {
            FindCityButton.IsEnabled = true;
        }
    }

    private void OnTimerPresetsLostFocus(object sender, RoutedEventArgs e)
    {
        var presets = new List<TimerPreset>();
        foreach (var raw in TxtTimerPresets.Text.Split('\n'))
        {
            var line = raw.Trim();
            var separator = line.LastIndexOf('=');
            if (separator <= 0 || !int.TryParse(line[(separator + 1)..].Trim().TrimEnd('m', 'M'), out var minutes))
            {
                continue;
            }

            var name = line[..separator].Trim();
            if (name.Length > 0 && minutes is > 0 and <= 600)
            {
                presets.Add(new TimerPreset { Name = name, Minutes = minutes });
            }
        }

        _settings.Current.TimerPresets = presets.Count > 0 ? presets : TimerPreset.Defaults();
        _settings.Save();
        TxtTimerPresets.Text = string.Join(Environment.NewLine, _settings.Current.TimerPresets.Select(p => $"{p.Name} = {p.Minutes}"));
    }

    private UIElement CreateNotificationAppRow(string appId, string name)
    {
        var muted = _settings.Current.NotificationMutedApps
            .Any(m => string.Equals(m, appId, StringComparison.OrdinalIgnoreCase));

        var grid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var label = new TextBlock
        {
            Text = name,
            Style = (Style)FindResource("SettingsLabel"),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Opacity = muted ? 0.55 : 1,
            ToolTip = appId
        };
        grid.Children.Add(label);

        var button = new Button
        {
            Content = muted ? "Unmute" : "Mute",
            Style = (Style)FindResource("DarkButton"),
            FontSize = 10,
            Padding = new Thickness(10, 3, 10, 3),
            MinWidth = 64,
            VerticalAlignment = VerticalAlignment.Center
        };
        button.Click += (_, _) =>
        {
            var list = _settings.Current.NotificationMutedApps;
            if (muted)
            {
                list.RemoveAll(m => string.Equals(m, appId, StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                list.Add(appId);
            }

            _settings.Save();
            UpdateNotificationSection();
        };
        Grid.SetColumn(button, 1);
        grid.Children.Add(button);
        return grid;
    }

    private void OnToggleChanged(object sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        if (ReferenceEquals(sender, ChkStartup))
        {
            _mainWindow.SetStartWithWindows(ChkStartup.IsChecked == true);
        }
        else if (ReferenceEquals(sender, ChkFullscreen))
        {
            _mainWindow.SetHideInFullscreen(ChkFullscreen.IsChecked == true);
        }
        else if (ReferenceEquals(sender, ChkFloating))
        {
            _mainWindow.SetFloatingIsland(ChkFloating.IsChecked == true);
            UpdateAppearancePreview();
        }
        else if (ReferenceEquals(sender, ChkMascot))
        {
            _mainWindow.SetShowMascot(ChkMascot.IsChecked == true);
            UpdateAppearancePreview();
        }
        else if (ReferenceEquals(sender, ChkMinimal))
        {
            _mainWindow.SetMinimalNotch(ChkMinimal.IsChecked == true);
            UpdateAppearancePreview();
        }
        else if (ReferenceEquals(sender, ChkVolume))
        {
            _settings.Current.VolumeToast = ChkVolume.IsChecked == true;
            _settings.Save();
        }
        else if (ReferenceEquals(sender, ChkBrightness))
        {
            _settings.Current.BrightnessToast = ChkBrightness.IsChecked == true;
            _settings.Save();
        }
        else if (ReferenceEquals(sender, ChkScrollVolume))
        {
            _settings.Current.ScrollVolumeEnabled = ChkScrollVolume.IsChecked == true;
            _settings.Save();
        }
        else if (ReferenceEquals(sender, ChkBouncy))
        {
            _mainWindow.SetBouncySpring(ChkBouncy.IsChecked == true);
        }
        else if (ReferenceEquals(sender, ChkLyrics))
        {
            _settings.Current.LyricsEnabled = ChkLyrics.IsChecked == true;
            _settings.Save();
        }
        else if (ReferenceEquals(sender, ChkChime))
        {
            _settings.Current.FocusChime = ChkChime.IsChecked == true;
            _settings.Save();
        }
        else if (ReferenceEquals(sender, ChkSplitPill))
        {
            _settings.Current.SplitPill = ChkSplitPill.IsChecked == true;
            _settings.Save();
            _mainWindow.ApplyIslandSettings();
        }
        else if (ReferenceEquals(sender, ChkPillLyrics))
        {
            _settings.Current.PillLyrics = ChkPillLyrics.IsChecked == true;
            _settings.Save();
            _mainWindow.ApplyIslandSettings();
        }
        else if (ReferenceEquals(sender, ChkSheen))
        {
            _settings.Current.GlassSheen = ChkSheen.IsChecked == true;
            _settings.Save();
            _mainWindow.ApplyIslandSettings();
        }
        else if (ReferenceEquals(sender, ChkNotifications))
        {
            _settings.Current.NotificationsEnabled = ChkNotifications.IsChecked == true;
            _settings.Save();
            UpdateNotificationSection();
        }
        else if (ReferenceEquals(sender, ChkNotificationPreview))
        {
            _settings.Current.NotificationPreview = ChkNotificationPreview.IsChecked == true;
            _settings.Save();
        }
        else if (ReferenceEquals(sender, ChkNotificationsFocus))
        {
            _settings.Current.NotificationsDuringFocus = ChkNotificationsFocus.IsChecked == true;
            _settings.Save();
        }
        else if (ReferenceEquals(sender, ChkWelcomeBack))
        {
            _settings.Current.WelcomeBack = ChkWelcomeBack.IsChecked == true;
            _settings.Save();
        }
        else if (ReferenceEquals(sender, ChkPrivacy))
        {
            _settings.Current.PrivacyIndicator = ChkPrivacy.IsChecked == true;
            _settings.Save();
            _mainWindow.ApplyIslandSettings();
        }
        else if (ReferenceEquals(sender, ChkAccentEverywhere))
        {
            _settings.Current.AccentEverywhere = ChkAccentEverywhere.IsChecked == true;
            _settings.Save();
            _mainWindow.ApplyIslandSettings();
        }
        else if (ReferenceEquals(sender, ChkMascotDance))
        {
            _settings.Current.MascotDances = ChkMascotDance.IsChecked == true;
            _settings.Save();
            _mainWindow.ApplyIslandSettings();
        }
        else if (ReferenceEquals(sender, ChkMascotWeather))
        {
            _settings.Current.MascotWeather = ChkMascotWeather.IsChecked == true;
            _settings.Save();
            _mainWindow.ApplyIslandSettings();
        }
        else if (ReferenceEquals(sender, ChkPrayer))
        {
            _settings.Current.PrayerTimes = ChkPrayer.IsChecked == true;
            _settings.Save();
            _mainWindow.RefreshLocationServices();
        }
        else if (ReferenceEquals(sender, ChkPrayerChime))
        {
            _settings.Current.PrayerChime = ChkPrayerChime.IsChecked == true;
            _settings.Save();
        }
        else if (ReferenceEquals(sender, ChkWeather))
        {
            _settings.Current.Weather = ChkWeather.IsChecked == true;
            _settings.Save();
            _mainWindow.RefreshLocationServices();
        }
        else if (ReferenceEquals(sender, ChkVisualizer))
        {
            _settings.Current.AudioVisualizer = ChkVisualizer.IsChecked == true;
            _settings.Save();
            _mainWindow.ApplyIslandSettings();
        }
        else if (ReferenceEquals(sender, ChkMeetingMode))
        {
            _settings.Current.MeetingMode = ChkMeetingMode.IsChecked == true;
            _settings.Save();
            _mainWindow.ApplyIslandSettings();
        }
        else if (ReferenceEquals(sender, ChkSystemAlerts))
        {
            _settings.Current.SystemAlerts = ChkSystemAlerts.IsChecked == true;
            _settings.Save();
        }
        else if (ReferenceEquals(sender, ChkScreenshotShelf))
        {
            _settings.Current.ScreenshotToShelf = ChkScreenshotShelf.IsChecked == true;
            _settings.Save();
        }
        else if (ReferenceEquals(sender, ChkClipboard))
        {
            _settings.Current.ClipboardHistory = ChkClipboard.IsChecked == true;
            _settings.Save();
            _mainWindow.ApplyIslandSettings();
        }
        else if (ReferenceEquals(sender, ChkSmartClipboard))
        {
            _settings.Current.SmartClipboard = ChkSmartClipboard.IsChecked == true;
            _settings.Save();
        }
        else if (ReferenceEquals(sender, ChkScreenshotText))
        {
            _settings.Current.ScreenshotText = ChkScreenshotText.IsChecked == true;
            _settings.Save();
        }
        else if (ReferenceEquals(sender, ChkDownloads))
        {
            _settings.Current.DownloadTracker = ChkDownloads.IsChecked == true;
            _settings.Save();
            _mainWindow.ApplyIslandSettings();
        }
        else if (ReferenceEquals(sender, ChkHotkeys))
        {
            _settings.Current.HotkeysEnabled = ChkHotkeys.IsChecked == true;
            _settings.Save();
            _mainWindow.ApplyHotkeys();
            BuildHotkeyRows();
        }
        else if (ReferenceEquals(sender, ChkNotificationGlow))
        {
            _settings.Current.NotificationGlow = ChkNotificationGlow.IsChecked == true;
            _settings.Save();
        }
        else if (ReferenceEquals(sender, ChkMascotAntics))
        {
            _settings.Current.MascotAntics = ChkMascotAntics.IsChecked == true;
            _settings.Save();
            _mainWindow.ApplyIslandSettings();
        }
        else if (ReferenceEquals(sender, ChkGameMode))
        {
            _settings.Current.GameMode = ChkGameMode.IsChecked == true;
            _settings.Save();
            _mainWindow.ApplyIslandSettings();
        }
        else if (ReferenceEquals(sender, ChkBluetooth))
        {
            _settings.Current.BluetoothToast = ChkBluetooth.IsChecked == true;
            _settings.Save();
        }
        else if (ReferenceEquals(sender, ChkWater))
        {
            _settings.Current.WaterReminderEnabled = ChkWater.IsChecked == true;
            _settings.Save();
            UpdateWaterStatus();
        }
    }

    private void OnSurfaceThemeClick(object sender, RoutedEventArgs e)
    {
        if (_loading || sender is not Button { Tag: string theme })
        {
            return;
        }

        _mainWindow.SetSurfaceTheme(theme);
        UpdateAppearancePreview();
    }

    private void OnGlassBlurClick(object sender, RoutedEventArgs e)
    {
        if (_loading || sender is not Button { Tag: string raw } || !int.TryParse(raw, out var strength))
        {
            return;
        }

        _mainWindow.SetGlassBlurStrength(strength);
        UpdateAppearancePreview();
    }

    private void UpdateAppearancePreview()
    {
        var theme = _settings.Current.ResolveSurfaceTheme();
        var floating = _settings.Current.FloatingIsland;
        var blurStrength = Math.Clamp(_settings.Current.GlassBlurStrength, 0, 100);
        var isOled = theme == "PureOled";
        var liveBlur = !isOled && blurStrength > 0;

        var activeBorder = new SolidColorBrush(Color.FromRgb(0xF6, 0xA6, 0xC8));
        var idleBorder = new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x32));
        var activeBg = new SolidColorBrush(Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF));
        var idleBg = new SolidColorBrush(Color.FromRgb(0x1C, 0x1C, 0x21));

        foreach (var btn in SurfaceThemeGrid.Children.OfType<Button>())
        {
            var selected = btn.Tag is string tag && string.Equals(tag, theme, StringComparison.OrdinalIgnoreCase);
            btn.BorderBrush = selected ? activeBorder : idleBorder;
            btn.Background = selected ? activeBg : idleBg;
        }

        var nearestBlur = blurStrength switch
        {
            <= 15 => 0,
            <= 60 => 45,
            <= 88 => 75,
            _ => 100
        };
        var pillActiveBg = new SolidColorBrush(Color.FromArgb(0x2A, 0xFF, 0xFF, 0xFF));
        foreach (var btn in GlassBlurGrid.Children.OfType<Button>())
        {
            var selected = btn.Tag is string tag && int.TryParse(tag, out var val) && val == nearestBlur;
            btn.Background = selected ? pillActiveBg : Brushes.Transparent;
            btn.Foreground = selected ? Brushes.White : (Brush)FindResource("TextSecondary");
        }

        GlassBlurGrid.IsEnabled = !isOled;
        GlassBlurGrid.Opacity = isOled ? 0.4 : 1.0;
        GlassBlurHint.Text = "Blur is disabled while Pure OLED is selected.";
        GlassBlurHint.Visibility = isOled ? Visibility.Visible : Visibility.Collapsed;

        PreviewIsland.Margin = new Thickness(0, floating ? 12 : 0, 0, 0);
        PreviewIsland.CornerRadius = floating ? new CornerRadius(18) : new CornerRadius(0, 0, 18, 18);
        PreviewIsland.BorderThickness = floating ? new Thickness(1) : new Thickness(0, 0, 1, 1);

        PreviewIsland.Background = theme switch
        {
            "Frosted" => (Brush)FindResource(liveBlur ? "IslandFrostedGlassLiveBackground" : "IslandFrostedBackground"),
            "PureOled" => (Brush)FindResource("IslandSolidBackground"),
            "AlbumWash" => new LinearGradientBrush(
                Color.FromArgb(liveBlur ? (byte)0x8A : (byte)0xDC, 0x54, 0x38, 0x4E),
                Color.FromArgb(liveBlur ? (byte)0xA6 : (byte)0xEE, 0x1D, 0x13, 0x1F),
                new Point(0, 0),
                new Point(0.3, 1)),
            _ => (Brush)FindResource(liveBlur ? "IslandObsidianGlassLiveBackground" : "IslandGlassBackground")
        };

        PreviewIsland.BorderBrush = theme switch
        {
            "Frosted" or "AlbumWash" => (Brush)FindResource("IslandFrostedRimBrush"),
            "PureOled" => (Brush)FindResource("IslandOledRimBrush"),
            _ => (Brush)FindResource("IslandRimBrush")
        };

        var themeName = theme switch
        {
            "Frosted" => "Frosted",
            "AlbumWash" => "Album Wash",
            "PureOled" => "Pure OLED",
            _ => "Obsidian"
        };
        var modeName = floating ? "Floating" : "Attached";
        var blurTag = liveBlur ? $" \u00B7 Blur {blurStrength}%" : string.Empty;
        PreviewThemeLabel.Text = $"{themeName} \u00B7 {modeName}{blurTag}";
    }

    private void OnLyricsColorSwatchClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string hex })
        {
            ApplyLyricsColor(hex);
        }
    }

    private void OnLyricsColorLostFocus(object sender, RoutedEventArgs e)
    {
        ApplyLyricsColor(TxtLyricsColor.Text);
    }

    private void OnLyricsColorKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ApplyLyricsColor(TxtLyricsColor.Text);
            Keyboard.ClearFocus();
        }
    }

    private void ApplyLyricsColor(string text)
    {
        if (_loading)
        {
            return;
        }

        if (!ColorHex.TryParse(text, out var color))
        {
            var fallback = ColorHex.TryParse(_settings.Current.LyricsHighlightColor, out var current)
                ? current
                : Color.FromRgb(0x7C, 0x9C, 0xFF);
            var fallbackHex = ColorHex.Format(fallback);
            TxtLyricsColor.Text = fallbackHex;
            UpdateLyricsColorPreview(fallback);
            UpdateLyricsColorSwatches(fallbackHex);
            return;
        }

        var hex = ColorHex.Format(color);
        _settings.Current.LyricsHighlightColor = hex;
        _settings.Save();

        TxtLyricsColor.Text = hex;
        UpdateLyricsColorPreview(color);
        UpdateLyricsColorSwatches(hex);
    }

    private void UpdateLyricsColorPreview(Color color)
    {
        LyricsColorPreview.Background = new SolidColorBrush(color);
        LyricsColorPreviewLine.Background = CreatePreviewHighlight(color);
    }

    private static Brush CreatePreviewHighlight(Color color)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1),
            GradientStops = new GradientStopCollection
            {
                new GradientStop(Color.FromArgb(0x34, color.R, color.G, color.B), 0),
                new GradientStop(Color.FromArgb(0x18, color.R, color.G, color.B), 1)
            }
        };
        brush.Freeze();
        return brush;
    }

    private void UpdateLyricsColorSwatches(string hex)
    {
        var idleBrush = new SolidColorBrush(Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF));

        foreach (var button in LyricsColorSwatches.Children.OfType<Button>())
        {
            var selected = button.Tag is string tag &&
                string.Equals(tag, hex, StringComparison.OrdinalIgnoreCase);
            button.BorderBrush = selected ? Brushes.White : idleBrush;
            button.BorderThickness = new Thickness(selected ? 1.5 : 1);
        }
    }

    private void ApplyDurations()
    {
        if (_loading)
        {
            return;
        }

        var focus = ParseMinutes(TxtFocus.Text, _settings.Current.FocusMinutes);
        var shortBreak = ParseMinutes(TxtShort.Text, _settings.Current.ShortBreakMinutes);
        var longBreak = ParseMinutes(TxtLong.Text, _settings.Current.LongBreakMinutes);

        _settings.Current.FocusMinutes = focus;
        _settings.Current.ShortBreakMinutes = shortBreak;
        _settings.Current.LongBreakMinutes = longBreak;

        TxtFocus.Text = focus.ToString();
        TxtShort.Text = shortBreak.ToString();
        TxtLong.Text = longBreak.ToString();

        _settings.Save();
    }

    private static int ParseMinutes(string text, int fallback)
    {
        if (!int.TryParse(text, out var value))
        {
            value = fallback;
        }

        return Math.Clamp(value, 1, 180);
    }

    private void OnNumericPreview(object sender, TextCompositionEventArgs e)
    {
        e.Handled = e.Text.Any(character => !char.IsDigit(character));
    }

    private void OnDurationLostFocus(object sender, RoutedEventArgs e)
    {
        ApplyDurations();
    }

    private void OnDurationKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ApplyDurations();
            Keyboard.ClearFocus();
        }
    }

    private void ApplyWaterSettings()
    {
        if (_loading)
        {
            return;
        }

        var interval = ParseRange(TxtWaterInterval.Text, _settings.Current.WaterIntervalMinutes, 1, 240);
        var start = ParseRange(TxtWaterStart.Text, _settings.Current.WaterActiveStartHour, 0, 23);
        var end = ParseRange(TxtWaterEnd.Text, _settings.Current.WaterActiveEndHour, 0, 23);
        var goal = ParseRange(TxtWaterGoal.Text, _settings.Current.WaterDailyGoal, 1, 20);

        _settings.Current.WaterIntervalMinutes = interval;
        _settings.Current.WaterActiveStartHour = start;
        _settings.Current.WaterActiveEndHour = end;
        _settings.Current.WaterDailyGoal = goal;

        TxtWaterInterval.Text = interval.ToString();
        TxtWaterStart.Text = start.ToString();
        TxtWaterEnd.Text = end.ToString();
        TxtWaterGoal.Text = goal.ToString();

        _settings.Save();
        UpdateWaterStatus();
    }

    private static int ParseRange(string text, int fallback, int minimum, int maximum)
    {
        if (!int.TryParse(text, out var value))
        {
            value = fallback;
        }

        return Math.Clamp(value, minimum, maximum);
    }

    private void OnWaterLostFocus(object sender, RoutedEventArgs e)
    {
        ApplyWaterSettings();
    }

    private void OnWaterKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ApplyWaterSettings();
            Keyboard.ClearFocus();
        }
    }

    private void OnWaterLogClick(object sender, RoutedEventArgs e)
    {
        _water.LogDrink();
        UpdateWaterStatus();
    }

    private void OnWaterPreviewClick(object sender, RoutedEventArgs e)
    {
        _water.Preview();
        UpdateWaterStatus();
    }

    private void OnWaterResetClick(object sender, RoutedEventArgs e)
    {
        _water.ResetToday();
        UpdateWaterStatus();
    }

    private void OnWaterStateChanged()
    {
        if (Dispatcher.CheckAccess())
        {
            UpdateWaterStatus();
        }
        else
        {
            Dispatcher.BeginInvoke(new Action(UpdateWaterStatus));
        }
    }

    private void UpdateWaterStatus()
    {
        var settings = _settings.Current;
        var count = _water.GlassesToday;
        var goal = _water.Goal;
        var text = $"{count} of {goal} glasses today";

        if (!settings.WaterReminderEnabled)
        {
            text += " \u00B7 reminders off";
        }
        else if (_water.GoalReached)
        {
            text += " \u00B7 goal reached";
        }
        else if (_water.NextReminderAt is { } next)
        {
            text += $" \u00B7 next {next:HH:mm}";
        }

        WaterStatusText.Text = text;

        var filled = goal > 0
            ? (int)Math.Round(Math.Clamp(count / (double)goal, 0, 1) * _waterBars.Length)
            : 0;
        var fillBrush = _water.GoalReached ? WaterDoneBrush : WaterFillBrush;
        for (var i = 0; i < _waterBars.Length; i++)
        {
            _waterBars[i].Background = i < filled ? fillBrush : WaterTrackBrush;
        }
    }

    private void OnSettingsLoaded(object sender, RoutedEventArgs e)
    {
        SelectPage(_initialPage, animate: false);
    }

    public void SelectPage(string page, bool animate = true)
    {
        var index = 0;
        var current = 0;
        foreach (var radio in NavStack.Children.OfType<RadioButton>())
        {
            if (radio.Tag is string tag && string.Equals(tag, page, StringComparison.OrdinalIgnoreCase))
            {
                radio.IsChecked = true;
                index = current;
                break;
            }

            current++;
        }

        MoveNavHighlight(index, animate);
        ShowPage(page);
    }

    private void OnNavChecked(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded || sender is not RadioButton { Tag: string page })
        {
            return;
        }

        var index = NavStack.Children.OfType<RadioButton>().ToList().IndexOf((RadioButton)sender);
        if (index >= 0)
        {
            MoveNavHighlight(index, animate: true);
        }

        ShowPage(page);
    }

    private void MoveNavHighlight(int index, bool animate)
    {
        var targetY = index * 41.0;
        if (!animate)
        {
            NavHighlightTransform.BeginAnimation(TranslateTransform.YProperty, null);
            NavHighlightTransform.Y = targetY;
            return;
        }

        var animation = new DoubleAnimation(
            NavHighlightTransform.Y,
            targetY,
            TimeSpan.FromMilliseconds(200))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        NavHighlightTransform.BeginAnimation(TranslateTransform.YProperty, animation);
    }

    private void OnAudioStepperChanged(object? sender, EventArgs e) => ApplyAudioSettings();

    private void OnDurationStepperChanged(object? sender, EventArgs e) => ApplyDurations();

    private void OnWaterStepperChanged(object? sender, EventArgs e) => ApplyWaterSettings();

    /// <summary>Large coloured icon tile next to the page title (matches the sidebar).</summary>
    private void UpdatePageIcon(string page)
    {
        var (glyph, tint) = page switch
        {
            "Appearance" => ("\uE790", "TintPurple"),
            "Lyrics" => ("\uE8BD", "TintPink"),
            "Focus" => ("\uE916", "TintOrange"),
            "Water" => (string.Empty, "TintTeal"),
            "Notifications" => ("\uEA8F", "TintRed"),
            "About" => ("\uE946", "TintBlue"),
            _ => ("\uE713", "TintGray")
        };

        PageIconTile.Background = (Brush)FindResource(tint);
        PageIconGlyph.Text = glyph;
        PageIconGlyph.Visibility = glyph.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        PageIconPath.Visibility = glyph.Length > 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void ShowPage(string page)
    {
        UpdatePageIcon(page);
        GeneralPage.Visibility = page == "General" ? Visibility.Visible : Visibility.Collapsed;
        AppearancePage.Visibility = page == "Appearance" ? Visibility.Visible : Visibility.Collapsed;
        LyricsPage.Visibility = page == "Lyrics" ? Visibility.Visible : Visibility.Collapsed;
        FocusPage.Visibility = page == "Focus" ? Visibility.Visible : Visibility.Collapsed;
        WaterPage.Visibility = page == "Water" ? Visibility.Visible : Visibility.Collapsed;
        NotificationsPage.Visibility = page == "Notifications" ? Visibility.Visible : Visibility.Collapsed;
        AboutPage.Visibility = page == "About" ? Visibility.Visible : Visibility.Collapsed;

        (PageTitle.Text, PageSubtitle.Text) = page switch
        {
            "Appearance" => ("Appearance", "Glass, motion, overlays, and island behavior."),
            "Lyrics" => ("Lyrics", "Source, highlight color, and local cache."),
            "Focus" => ("Focus", "Session lengths, named timers, and completion sound."),
            "Water" => ("Water", "Reminders, active hours and your daily goal."),
            "Notifications" => ("Notifications", "Windows notifications, privacy indicator, and device alerts."),
            "About" => ("About", "Data, credits, and app information."),
            _ => ("General", "Startup, fullscreen, location, and Shelf behavior.")
        };

        var target = page switch
        {
            "Appearance" => AppearancePage,
            "Lyrics" => LyricsPage,
            "Focus" => FocusPage,
            "Water" => WaterPage,
            "Notifications" => NotificationsPage,
            "About" => AboutPage,
            _ => GeneralPage
        };
        target.ScrollToTop();
    }

    private void OnAudioLostFocus(object sender, RoutedEventArgs e)
    {
        ApplyAudioSettings();
    }

    private void OnAudioKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ApplyAudioSettings();
            Keyboard.ClearFocus();
        }
    }

    private void ApplyAudioSettings()
    {
        if (_loading)
        {
            return;
        }

        var step = ParseRange(TxtScrollStep.Text, _settings.Current.ScrollVolumeStep, 1, 10);
        _settings.Current.ScrollVolumeStep = step;
        TxtScrollStep.Text = step.ToString();
        _settings.Save();
    }

    private void OnSettingsWindowClosed(object? sender, EventArgs e)
    {
        SourceInitialized -= OnSourceInitialized;
        LocationChanged -= OnSettingsBoundsChanged;
        SizeChanged -= OnSettingsBoundsChanged;
        IsVisibleChanged -= OnSettingsVisibilityChanged;
        _water.StateChanged -= OnWaterStateChanged;
        _source?.RemoveHook(WndProc);
        _backdropBlur.Dispose();
    }

    private void OnOpenDataFolderClick(object sender, RoutedEventArgs e)
    {
        var directory = Path.GetDirectoryName(_settings.FilePath);
        if (directory is not null && Directory.Exists(directory))
        {
            Process.Start(new ProcessStartInfo(directory) { UseShellExecute = true });
        }
    }

    private void OnClearLyricsCacheClick(object sender, RoutedEventArgs e)
    {
        _lyrics.ClearCache();
        MessageBox.Show(
            this,
            "Lyrics cache cleared. The next song will be fetched from LRCLIB again.",
            "Aster",
            MessageBoxButton.OK,
            MessageBoxImage.Information);
    }

    private void OnTitleBarMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        try
        {
            DragMove();
        }
        catch
        {
            // DragMove can throw if the mouse is released immediately.
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
        }
    }
}

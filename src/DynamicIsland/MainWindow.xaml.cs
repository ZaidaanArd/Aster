using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using DynamicIsland.Controls;
using DynamicIsland.Interop;
using DynamicIsland.Services;
using Microsoft.Win32;

namespace DynamicIsland;

public partial class MainWindow : Window
{
    private readonly SettingsService _settings;
    private readonly FullscreenWatcher _fullscreen;
    private readonly FocusService _focus;
    private readonly LyricsService _lyrics;
    private readonly WaterService _water;
    private readonly IslandView _island;

#if DEBUG
    /// <summary>Debug builds: states for the tray's Debug menu.</summary>
    public DebugCommands Debug { get; }
#endif
    private readonly NotificationService _notifications;
    private readonly ClipboardService _clipboard;
    private readonly PrayerTimesService _prayers;
    private readonly WeatherService _weather;
    private readonly BackdropBlurHost _backdropBlur = new();

    private HwndSource? _source;
    private HotkeyService? _hotkeys;
    private SettingsWindow? _settingsWindow;
    private bool _userHidden;
    private bool _fullscreenHidden;

    public MainWindow(
        SettingsService settings,
        MediaService media,
        AudioService audio,
        BrightnessService brightness,
        BatteryService battery,
        NetworkService network,
        FullscreenWatcher fullscreen,
        FocusService focus,
        LyricsService lyrics,
        WaterService water,
        CameraService camera,
        NotificationService notifications,
        PrivacyService privacy,
        BluetoothService bluetooth,
        ScreenshotService screenshots,
        ClipboardService clipboard,
        TimerService timers,
        PrayerTimesService prayers,
        WeatherService weather,
        AudioVisualizerService visualizer)
    {
        _prayers = prayers;
        _weather = weather;
        _clipboard = clipboard;
        _settings = settings;
        _fullscreen = fullscreen;
        _focus = focus;
        _lyrics = lyrics;
        _water = water;

        InitializeComponent();

        _water.IsSuppressed = true;
        IsVisibleChanged += OnIslandVisibilityChanged;

        _notifications = notifications;
        _island = new IslandView(
            settings, media, audio, brightness, battery, network, focus, lyrics, water, camera,
            notifications, privacy, bluetooth, screenshots, clipboard, timers, prayers, weather, visualizer);
        _island.SettingsRequested += ShowSettings;
        _island.ColorPickRequested += OnColorPickRequested;
        _island.BackdropGeometryChanged += OnBackdropGeometryChanged;
        _island.BubbleGeometryChanged += OnBubbleGeometryChanged;
        _island.BackdropStyleChanged += OnBackdropStyleChanged;
        IslandHost.Children.Add(_island);
#if DEBUG
        Debug = new DebugCommands(_island);
#endif

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closed += OnClosed;
        _fullscreen.Changed += OnFullscreenChanged;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        SystemEvents.SessionSwitch += OnSessionSwitch;
    }

    public bool IslandVisible => IsVisible;

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        DebugLog.Write("source initialized");

        NativeMethods.AddExtendedStyle(
            hwnd,
            NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE);

        var cornerPreference = NativeMethods.DWMWCP_DONOTROUND;
        NativeMethods.DwmSetWindowAttribute(
            hwnd,
            NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE,
            ref cornerPreference,
            sizeof(int));

        _source = HwndSource.FromHwnd(hwnd);
        _source?.AddHook(WndProc);
        NativeMethods.AddClipboardFormatListener(hwnd);
        _hotkeys = new HotkeyService(hwnd);
        _hotkeys.Apply(_settings.Current);

        PositionWindow();

        if (NativeMethods.GetWindowRect(hwnd, out var rect))
        {
            var ok = _backdropBlur.Initialize(hwnd, rect.Left, rect.Top, rect.Width, rect.Height, topmost: true);
            _island.SetNativeBackdropAvailable(ok);
            if (ok)
            {
                _island.RefreshBackdrop();
                _backdropBlur.SetVisible(IsVisible);
            }
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        PositionWindow();
        _island.RefreshBackdrop();

        if (_fullscreen.IsFullscreen && _settings.Current.HideInFullscreen)
        {
            _fullscreenHidden = true;
            Hide();
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _island.SettingsRequested -= ShowSettings;
        _island.ColorPickRequested -= OnColorPickRequested;
        _island.BackdropGeometryChanged -= OnBackdropGeometryChanged;
        _island.BubbleGeometryChanged -= OnBubbleGeometryChanged;
        _island.BackdropStyleChanged -= OnBackdropStyleChanged;
        _fullscreen.Changed -= OnFullscreenChanged;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        IsVisibleChanged -= OnIslandVisibilityChanged;
        if (_source is not null)
        {
            NativeMethods.RemoveClipboardFormatListener(_source.Handle);
        }

        _hotkeys?.Dispose();
        _source?.RemoveHook(WndProc);
        _backdropBlur.Dispose();
    }

    /// <summary>Shortcuts changed in Settings: register them again.</summary>
    public void ApplyHotkeys() => _hotkeys?.Apply(_settings.Current);

    /// <summary>Settings is recording a new shortcut: let go of the old ones so they don't fire.</summary>
    public void SuspendHotkeys() => _hotkeys?.Suspend();

    public bool HotkeyFailed(string actionId) => _hotkeys?.Failed(actionId) == true;

    /// <summary>Lock / unlock drive the island's "Welcome back" round-up.</summary>
    private void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (e.Reason == SessionSwitchReason.SessionLock)
            {
                _island.OnSessionLocked();
            }
            else if (e.Reason == SessionSwitchReason.SessionUnlock)
            {
                _island.OnSessionUnlocked();
            }
        }));
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            PositionWindow();
            _island.RefreshBackdrop();
        }));
    }

    private void OnIslandVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        _water.IsSuppressed = !IsVisible;
        _backdropBlur.SetVisible(IsVisible);
    }

    private void OnBackdropStyleChanged(bool enabled, float blurRadius, float saturation)
    {
        _backdropBlur.SetBlurStyle(enabled, blurRadius, saturation);
    }

    private void OnBackdropGeometryChanged(
        double topDip,
        double widthDip,
        double heightDip,
        double topRadiusDip,
        double bottomRadiusDip)
    {
        if (!_backdropBlur.IsActive)
        {
            return;
        }

        var windowWidth = ActualWidth > 0 ? ActualWidth : Width;
        var leftDip = (windowWidth - widthDip) / 2.0;
        var dpi = VisualTreeHelper.GetDpi(this);

        var floating = topRadiusDip > 0.5;
        if (floating)
        {
            _backdropBlur.UpdateCapsule(
                leftDip + 1.0,
                topDip + 1.0,
                Math.Max(0, widthDip - 2.0),
                Math.Max(0, heightDip - 2.0),
                Math.Max(0, topRadiusDip - 1.0),
                Math.Max(0, bottomRadiusDip - 1.0),
                dpi.DpiScaleX,
                dpi.DpiScaleY);
        }
        else
        {
            _backdropBlur.UpdateCapsule(
                leftDip + 1.0,
                0,
                Math.Max(0, widthDip - 2.0),
                Math.Max(0, heightDip - 1.0),
                0,
                Math.Max(0, bottomRadiusDip - 1.0),
                dpi.DpiScaleX,
                dpi.DpiScaleY);
        }
    }

    private void OnBubbleGeometryChanged(
        double islandWidthDip,
        double leftDip,
        double topDip,
        double widthDip,
        double heightDip,
        bool visible)
    {
        if (!_backdropBlur.IsActive)
        {
            return;
        }

        var windowWidth = ActualWidth > 0 ? ActualWidth : Width;
        var islandLeft = (windowWidth - islandWidthDip) / 2.0;
        var dpi = VisualTreeHelper.GetDpi(this);
        _backdropBlur.UpdateBubble(
            islandLeft + leftDip + 1.0,
            topDip + 1.0,
            Math.Max(0, widthDip - 2.0),
            Math.Max(0, heightDip - 2.0),
            visible,
            dpi.DpiScaleX,
            dpi.DpiScaleY);
    }

    private void PositionWindow()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        if (!NativeMethods.GetWindowRect(hwnd, out var rect))
        {
            return;
        }

        var monitor = NativeMethods.GetPrimaryMonitorRect();
        var x = monitor.Left + (monitor.Width - rect.Width) / 2;

        NativeMethods.SetWindowPos(
            hwnd,
            NativeMethods.HWND_TOPMOST,
            x,
            monitor.Top,
            0,
            0,
            NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);

        _backdropBlur.SyncPosition(x, monitor.Top, rect.Width, rect.Height, hwnd);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_MOUSEACTIVATE)
        {
            handled = true;
            return new IntPtr(NativeMethods.MA_NOACTIVATE);
        }

        if (msg == HotkeyService.WM_HOTKEY)
        {
            if (_hotkeys?.ActionFor(wParam) is { } action)
            {
                if (action != HotkeyActions.Picker && !IsVisible && !_fullscreenHidden)
                {
                    // Hidden from the tray: a shortcut brings the island back first.
                    ToggleVisibility();
                }

                _island.RunHotkey(action);
                handled = true;
            }

            return IntPtr.Zero;
        }

        if (msg == NativeMethods.WM_CLIPBOARDUPDATE)
        {
            _clipboard.OnClipboardUpdate();
            return IntPtr.Zero;
        }

        if (msg == NativeMethods.WM_MOUSEHWHEEL)
        {
            var hDelta = (short)((wParam.ToInt64() >> 16) & 0xFFFF);
            var hCoords = lParam.ToInt64();
            if (_island.TryHandleHorizontalScroll(
                    new Point((short)(hCoords & 0xFFFF), (short)((hCoords >> 16) & 0xFFFF)),
                    hDelta))
            {
                handled = true;
            }

            return IntPtr.Zero;
        }

        if (msg == NativeMethods.WM_MOUSEWHEEL)
        {
            var wheelDelta = (short)((wParam.ToInt64() >> 16) & 0xFFFF);
            var coords = lParam.ToInt64();
            var wheelX = (short)(coords & 0xFFFF);
            var wheelY = (short)((coords >> 16) & 0xFFFF);
            if (_island.TryHandleVolumeScroll(new Point(wheelX, wheelY), wheelDelta))
            {
                handled = true;
            }

            return IntPtr.Zero;
        }

        if (msg == NativeMethods.WM_DPICHANGED)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                PositionWindow();
                _island.RefreshBackdrop();
            }));
            return IntPtr.Zero;
        }

        if (msg == DCompGlassInterop.WM_WINDOWPOSCHANGED)
        {
            _backdropBlur.SyncZOrder(hwnd);
            return IntPtr.Zero;
        }

        if (msg != NativeMethods.WM_NCHITTEST)
        {
            return IntPtr.Zero;
        }

        var hit = lParam.ToInt64();
        var screenX = (short)(hit & 0xFFFF);
        var screenY = (short)((hit >> 16) & 0xFFFF);

        try
        {
            var point = PointFromScreen(new Point(screenX, screenY));
            var origin = _island.TranslatePoint(new Point(0, 0), this);
            var islandRect = new Rect(origin, new Size(_island.ActualWidth, _island.ActualHeight));

            var inside = islandRect.Contains(point);
            if (!inside && _island.BubbleHitRect is Rect bubble)
            {
                bubble.Offset(origin.X, origin.Y);
                inside = bubble.Contains(point);
            }

            handled = true;
            return inside
                ? new IntPtr(NativeMethods.HTCLIENT)
                : new IntPtr(NativeMethods.HTTRANSPARENT);
        }
        catch
        {
            handled = true;
            return new IntPtr(NativeMethods.HTTRANSPARENT);
        }
    }

    private bool _pickingColor;

    /// <summary>
    /// The island steps off screen so it isn't in the frozen screenshot, the picker runs, and
    /// the island comes back the way it was.
    /// </summary>
    private async void OnColorPickRequested()
    {
        if (_pickingColor)
        {
            return;
        }

        _pickingColor = true;
        var wasVisible = IsVisible;
        try
        {
            if (wasVisible)
            {
                Hide();
                // Give the compositor a frame or two to take the island (and its blur) away.
                await Task.Delay(120);
            }

            var color = await ColorPicker.PickAsync();
            _island.OnColorPicked(color);
        }
        catch (Exception ex)
        {
            DebugLog.Write($"color picker failed: {ex.Message}");
        }
        finally
        {
            _pickingColor = false;
            if (wasVisible && !_userHidden && !_fullscreenHidden)
            {
                ShowIsland();
            }
        }
    }

    public bool ToggleVisibility()
    {
        if (IsVisible)
        {
            DebugLog.Write("toggle: hiding by user");
            _userHidden = true;
            Hide();
        }
        else
        {
            DebugLog.Write("toggle: showing by user");
            _userHidden = false;
            ShowIsland();
        }

        return IsVisible;
    }

    private void ShowIsland()
    {
        DebugLog.Write("show island");

        if (!IsVisible)
        {
            Show();
        }

        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        NativeMethods.ShowWindow(hwnd, NativeMethods.SW_SHOWNOACTIVATE);
        NativeMethods.SetWindowPos(
            hwnd,
            NativeMethods.HWND_TOPMOST,
            0,
            0,
            0,
            0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
        _backdropBlur.SetVisible(true);
        _backdropBlur.SyncZOrder(hwnd);
        _island.RefreshBackdrop();
    }

    private void OnFullscreenChanged(bool fullscreen)
    {
        DebugLog.Write($"fullscreen changed: {fullscreen} hide={_settings.Current.HideInFullscreen} visible={IsVisible} fullscreenHidden={_fullscreenHidden} userHidden={_userHidden}");

        if (!_settings.Current.HideInFullscreen)
        {
            return;
        }

        if (fullscreen)
        {
            if (!IsVisible)
            {
                return;
            }

            _fullscreenHidden = true;
            Hide();
        }
        else if (_fullscreenHidden)
        {
            _fullscreenHidden = false;
            if (!_userHidden)
            {
                ShowIsland();
            }
        }
    }

    public void SetStartWithWindows(bool enabled)
    {
        _settings.Current.StartWithWindows = enabled;
        StartupService.SetEnabled(enabled);
        _settings.Save();
    }

    public void SetMinimalNotch(bool enabled)
    {
        _settings.Current.MinimalNotch = enabled;
        _settings.Save();
        _island.ApplySettings();
    }

    public void SetFloatingIsland(bool enabled)
    {
        _settings.Current.FloatingIsland = enabled;
        _settings.Save();
        _island.ApplySettings();
    }

    public void SetSurfaceTheme(string theme)
    {
        _settings.Current.SurfaceTheme = theme;
        _settings.Current.GlassBackground = !string.Equals(theme, "PureOled", StringComparison.OrdinalIgnoreCase);
        _settings.Save();
        _island.ApplySettings();
        _settingsWindow?.ApplyBackdropTheme();
    }

    public void SetGlassBlurStrength(int strength)
    {
        _settings.Current.GlassBlurStrength = Math.Clamp(strength, 0, 100);
        _settings.Save();
        _island.ApplySettings();
        _settingsWindow?.ApplyBackdropTheme();
    }

    public void SetShowMascot(bool enabled)
    {
        _settings.Current.ShowMascot = enabled;
        _settings.Save();
        _island.ApplySettings();
    }

    public void SetHideInFullscreen(bool enabled)
    {
        _settings.Current.HideInFullscreen = enabled;
        _settings.Save();

        if (!enabled && _fullscreenHidden)
        {
            _fullscreenHidden = false;
            if (!_userHidden)
            {
                ShowIsland();
            }
        }
    }

    public void SetGlassBackground(bool enabled)
    {
        _settings.Current.GlassBackground = enabled;
        _settings.Save();
        _island.ApplySettings();
    }

    public void ApplyIslandSettings()
    {
        _island.ApplySettings();
    }

    /// <summary>Location or prayer/weather toggles changed in Settings.</summary>
    public void RefreshLocationServices()
    {
        _prayers.Recompute(force: true);
        _weather.Refresh();
        _island.ApplySettings();
    }

    public void SetBouncySpring(bool enabled)
    {
        _settings.Current.BouncySpring = enabled;
        _settings.Save();
        _island.ApplySettings();
    }

    public void ShowSettings() => ShowSettingsPage("General");

    public void ShowAbout() => ShowSettingsPage("About");

    private void ShowSettingsPage(string page)
    {
        _island.SetSettingsOpen(true);

        if (_settingsWindow is { IsLoaded: true })
        {
            _settingsWindow.SelectPage(page);
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(_settings, _lyrics, _water, this, _island.CurrentPanelHeight, page, _notifications);
        _settingsWindow.Closed += (_, _) =>
        {
            _settingsWindow = null;
            _island.SetSettingsOpen(false);
        };
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }
}

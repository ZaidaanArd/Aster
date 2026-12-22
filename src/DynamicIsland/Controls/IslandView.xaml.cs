using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using DynamicIsland.Interop;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

public enum PanelMode
{
    Music,
    Camera,
    Shelf,
    Focus,
    Lyrics,
    Inbox
}

public partial class IslandView : UserControl
{
    private enum PickerKind
    {
        None,
        AudioOutput,
        MediaSessions,
        QuickToggles,
        Share
    }

    private const double PanelWidth = 500;
    private const double PanelHeight = 252;
    private const double CameraPanelWidth = 560;
    private const double CameraPanelHeight = 316;
    private const double LyricsExpandedWidth = 576;
    private const double LyricsExpandedHeight = 268;
    private const double MediaClosedWidth = 464;
    private const double MediaOpenWidth = 276;
    private const double LyricsPaneWidth = 264;
    private const double MusicClosedHeight = 170;
    private const double MusicOpenHeight = 186;
    private const double BigLyricsWidth = 640;
    private const double BigLyricsHeight = 288;

    private static readonly PanelMode[] AllModes =
    {
        PanelMode.Music,
        PanelMode.Camera,
        PanelMode.Shelf,
        PanelMode.Focus,
        PanelMode.Lyrics,
        PanelMode.Inbox
    };

    private static readonly Brush GreenBrush = new SolidColorBrush(Color.FromRgb(0x32, 0xD7, 0x4B));
    private static readonly Brush OrangeBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0x9F, 0x0A));
    private static readonly Brush WhiteBrush = new SolidColorBrush(Color.FromRgb(0xF5, 0xF5, 0xF7));
    private static readonly Brush FocusBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xB8, 0x6B));
    private static readonly Brush FocusPausedBrush = new SolidColorBrush(Color.FromArgb(0x99, 0xFF, 0xB8, 0x6B));
    private static readonly Brush LyricsButtonInactiveBrush = new SolidColorBrush(Color.FromRgb(0x94, 0x94, 0x9C));
    private static readonly Brush LyricsButtonActiveBrush = new SolidColorBrush(Color.FromArgb(0x33, 0x7C, 0x9C, 0xFF));
    private static readonly Brush WaterBrush = new SolidColorBrush(Color.FromRgb(0x7F, 0xB8, 0xFF));
    private static readonly Brush WaterTrackBrush = new SolidColorBrush(Color.FromArgb(0x2E, 0xFF, 0xFF, 0xFF));
    private static readonly Brush MutedAudioBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0x7A, 0x7A));
    private static readonly Brush PickerActiveBg = new SolidColorBrush(Color.FromArgb(0x1E, 0xFF, 0xFF, 0xFF));
    private static readonly Brush PlayGlyphBrush = new SolidColorBrush(Color.FromRgb(0x08, 0x08, 0x0A));
    private static readonly Brush PlayGlyphLightBrush = new SolidColorBrush(Color.FromRgb(0xFA, 0xFA, 0xFC));
    private static readonly Brush CameraDotIdleBrush = new SolidColorBrush(Color.FromRgb(0x24, 0x2A, 0x3E));
    private readonly GradientStop _washStop0 = new(Color.FromArgb(0xDC, 0x22, 0x1A, 0x28), 0);
    private readonly GradientStop _washStop1 = new(Color.FromArgb(0xEE, 0x0B, 0x09, 0x10), 1);
    private readonly LinearGradientBrush _albumWashBrush;

    private readonly SettingsService _settings;
    private readonly MediaService _media;
    private readonly AudioService _audio;
    private readonly BrightnessService _brightness;
    private readonly BatteryService _battery;
    private readonly NetworkService _network;
    private readonly FocusService _focus;
    private readonly FocusView _focusView;
    private readonly TimersView _timersView;
    private readonly TimerService _timers;
    private readonly LyricsService _lyrics;
    private readonly LyricsView _lyricsView;
    private readonly WaterService _water;
    private readonly CameraView _cameraView;
    private readonly ShelfView _shelfView;
    private readonly BigLyricsView _bigLyricsView;
    private readonly FontFamily _uiFont;
    private readonly FontFamily _glyphFont;
    private readonly SolidColorBrush _accentBrush = new(ArtworkAccent.Fallback);
    private readonly Border[] _waterBars;
    private readonly ScaleTransform[] _eqBars;
    private readonly double[] _eqLevels = { 0.52, 0.8, 0.38, 0.68, 0.58 };
    private readonly double[] _eqTargets = { 0.9, 0.4, 0.82, 0.5, 1.0 };

    private readonly DispatcherTimer _clockTimer;
    private readonly DispatcherTimer _hoverTimer;
    private readonly DispatcherTimer _collapseTimer;
    private readonly DispatcherTimer _progressTimer;
    private readonly DispatcherTimer _idleTimer;
    private readonly DispatcherTimer _blinkTimer;
    private readonly DispatcherTimer _toastTimer;
    private readonly DispatcherTimer _equalizerTimer;
    private readonly Random _random = new();

    private MediaSnapshot? _snapshot;
    private bool _expanded;
    private bool _hovering;
    private bool _hoverSuppressed;
    private bool _eyesShown;
    private bool _dozing;
    private bool _happyShown;
    private bool _tiredShown;
    private double _lookX;
    private double _lookY;
    private DateTime _happyUntil = DateTime.MinValue;
    private DispatcherTimer? _doubleBlinkTimer;
    private bool _springRunning;
    private double _springDamping = 21;
    private double _activeWidthStiffness = 240.0;
    private double _activeHeightStiffness = 240.0;
    private double _activeWidthDamping = 21.0;
    private double _activeHeightDamping = 21.0;
    private bool _wasCharging;
    private bool _initialized;
    private bool _toastVisible;
    private bool _minimalToastExpanded;
    private int _toastToken;
    private Action? _toastClick;

    private bool _compactMediaVisible;
    private int _compactAnimationToken;
    private bool _vinylRunning;
    private bool _vinylSlidOut;
    private bool _glowBreathing;
    private ImageSource? _lastArtSource;
    private Color _accentColor = ArtworkAccent.Fallback;
    private bool _accentApplied;

    private double _currentWidth = 300;
    private double _currentHeight = 38;
    private double _velocityWidth;
    private double _velocityHeight;
    private double _targetWidth = 300;
    private double _targetHeight = 38;
    private double _collapsedWidth = 300;
    private bool _pillBreathing;
    private double _collapsedHeight = 38;
    private double _expandedWidth = PanelWidth;
    private long _lastFrameTicks;
    private DateTime _shrinkGraceUntil = DateTime.MinValue;
    private double _graceWidth = CameraPanelWidth;
    private double _graceHeight = CameraPanelHeight;
    private double _currentTopRadius;
    private double _currentBottomRadius = 22.0;
    private bool _hasNativeBackdropBlur;

    private DateTime _lastActivity = DateTime.Now;
    private PanelMode _mode = PanelMode.Music;
    private bool _modeAnimating;
    private DispatcherTimer? _modeAnimationTimer;
    private bool _syncingTabs;
    private bool _lyricsOpen;
    private bool _lyricsAnimating;
    private int _lyricsAnimationToken;
    private bool _shelfDragOutActive;
    private bool _settingsOpen;
    private PickerKind _activePicker = PickerKind.None;
    private int _lastFocusSecond = -1;
    private bool _wasFocusRunning;

    public event Action? SettingsRequested;
    public event Action<double, double, double, double, double>? BackdropGeometryChanged;
    public event Action<bool, float, float>? BackdropStyleChanged;

    public double CurrentPanelHeight =>
        GetExpandedHeight(_mode) + (_settings.Current.FloatingIsland ? 10 : 0);

    private double GetExpandedWidth(PanelMode mode) => mode switch
    {
        PanelMode.Camera => CameraPanelWidth,
        PanelMode.Lyrics => BigLyricsWidth,
        PanelMode.Inbox => InboxWidth,
        PanelMode.Music when _lyricsOpen => LyricsExpandedWidth,
        _ => PanelWidth
    };

    private double GetExpandedHeight(PanelMode mode) => mode switch
    {
        PanelMode.Camera => CameraPanelHeight,
        PanelMode.Lyrics => BigLyricsHeight,
        PanelMode.Inbox => InboxHeight,
        PanelMode.Music when _lyricsOpen => LyricsExpandedHeight,
        _ => PanelHeight
    };

    public IslandView(
        SettingsService settings,
        MediaService media,
        AudioService audio,
        BrightnessService brightness,
        BatteryService battery,
        NetworkService network,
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
        _visualizer = visualizer;
        _screenshots = screenshots;
        _timers = timers;
        _prayers = prayers;
        _weather = weather;
        _settings = settings;
        _notifications = notifications;
        _privacy = privacy;
        _bluetooth = bluetooth;
        _media = media;
        _audio = audio;
        _brightness = brightness;
        _battery = battery;
        _network = network;
        _focus = focus;
        _lyrics = lyrics;
        _water = water;

        InitializeComponent();

        _albumWashBrush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0.25, 1),
            GradientStops = new GradientStopCollection { _washStop0, _washStop1 }
        };

        _uiFont = (FontFamily)FindResource("UiFont");
        _glyphFont = (FontFamily)FindResource("GlyphFont");

        _waterBars = new[]
        {
            WaterBar1, WaterBar2, WaterBar3, WaterBar4,
            WaterBar5, WaterBar6, WaterBar7, WaterBar8
        };
        _eqBars = new[] { EqBar1, EqBar2, EqBar3, EqBar4, EqBar5 };

        _focusView = new FocusView(focus);
        FocusHost.Children.Add(_focusView);
        _timersView = new TimersView(timers, settings) { Visibility = Visibility.Collapsed };
        FocusHost.Children.Add(_timersView);
        _focusView.TimersRequested += () => ShowTimersView(true);
        _timersView.PomodoroRequested += () => ShowTimersView(false);

        _lyricsView = new LyricsView(media, lyrics, settings)
        {
            Width = Math.Max(
                0,
                LyricsPaneWidth -
                LyricsCard.Margin.Left -
                LyricsCard.Margin.Right -
                LyricsCard.BorderThickness.Left -
                LyricsCard.BorderThickness.Right),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        LyricsHost.Children.Add(_lyricsView);

        _cameraView = new CameraView(camera, settings);
        CameraHost.Children.Add(_cameraView);

        _bigLyricsView = new BigLyricsView(media, lyrics);
        BigLyricsHost.Children.Add(_bigLyricsView);
        InitializeInbox();

        _clipboard = clipboard;
        clipboard.TextCopied += OnSmartClipboardText;

        _shelfView = new ShelfView();
        _shelfView.AttachClipboard(clipboard);
        _shelfView.Notice += message => ShowToast("\uE8C8", message, null, 1500);
        ShelfHost.Children.Add(_shelfView);

        _clockTimer = new DispatcherTimer(DispatcherPriority.Normal)
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _clockTimer.Tick += (_, _) => TickClock();

        _hoverTimer = new DispatcherTimer(DispatcherPriority.Input)
        {
            Interval = TimeSpan.FromMilliseconds(90)
        };
        _hoverTimer.Tick += (_, _) => CheckHover();

        _collapseTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(320)
        };
        _collapseTimer.Tick += (_, _) =>
        {
            _collapseTimer.Stop();
            CheckHover();
            if (!_hovering)
            {
                SetExpanded(false);
            }
        };

        _progressTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _progressTimer.Tick += (_, _) => UpdateProgress();

        _idleTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _idleTimer.Tick += (_, _) => UpdateIdleVisual();

        _blinkTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(_random.Next(2600, 5600))
        };
        _blinkTimer.Tick += (_, _) => Blink();

        _toastTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(1700)
        };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            HideToast();
        };

        _equalizerTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(120)
        };
        _equalizerTimer.Tick += (_, _) => TickEqualizer();

        _notificationTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(NotificationDurationMs)
        };
        _notificationTimer.Tick += (_, _) => OnNotificationTimerTick();

        MouseMove += OnSheenMouseMove;
        ArtBorder.MouseMove += OnArtMouseMove;
        ArtBorder.MouseLeave += OnArtMouseLeave;
        ArtBorder.MouseLeftButtonUp += OnArtMouseUp;
        ArtBorder.LostMouseCapture += (_, _) => EndArtDrag(commit: false);
        NotificationCard.PreviewMouseLeftButtonDown += OnNotificationMouseDown;
        NotificationCard.PreviewMouseMove += OnNotificationMouseMove;
        MouseLeave += OnSheenMouseLeave;

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        ApplySettings();
        SetClockText();
        UpdateBattery(_battery.Percent, _battery.IsCharging);
        UpdateNetwork(_network.IsConnected);
        _wasCharging = _battery.IsCharging;
        _snapshot = _media.Current;
        UpdateMediaUI(_snapshot);
        UpdateMediaSessionsUI(_media.Sessions);
        UpdateAudioWidget();
        UpdateProgress();
        UpdateWaterWidget();
        UpdateCompactVisual(animate: false);
        ApplyAccentColor(ArtworkAccent.Extract(_snapshot?.Artwork));

        _accentBrush.Changed += OnAccentBrushChanged;
        _media.SnapshotChanged += OnMediaSnapshot;
        _media.SessionsChanged += OnMediaSessionsChanged;
        _audio.VolumeChanged += OnVolumeChanged;
        _audio.DevicesChanged += OnAudioDevicesChanged;
        _brightness.BrightnessChanged += OnBrightnessChanged;
        _battery.Changed += OnBatteryChanged;
        _network.Changed += OnNetworkChanged;
        _focus.Tick += OnFocusTick;
        _focus.StateChanged += OnFocusStateChanged;
        _focus.Completed += OnFocusCompleted;
        _water.ReminderDue += OnWaterReminderDue;
        _water.StateChanged += OnWaterStateChanged;
        _shelfView.ItemsChanged += OnShelfItemsChanged;
        _shelfView.DragOutChanged += OnShelfDragOutChanged;
        Waveform.ScrubbingChanged += OnWaveformScrubbingChanged;
        _notifications.Received += OnNotificationReceived;
        _privacy.Changed += OnPrivacyChanged;
        _bluetooth.Changed += OnBluetoothChanged;
        _lyrics.Changed += OnPillLyricsDocumentChanged;
        _screenshots.Captured += OnScreenshotCaptured;
        _audio.MicMuteChanged += OnMicMuteChanged;
        _timers.Changed += OnTimersChanged;
        _timers.Tick += OnTimersTick;
        _timers.Completed += OnTimerCompleted;
        _prayers.Changed += OnPrayersChanged;
        _prayers.PrayerArrived += OnPrayerArrived;
        _weather.Updated += OnWeatherUpdated;
        EnsurePillLyricsLoaded();
        _privacyUsage = _privacy.Current;
        UpdatePrivacyIndicator();
        _weatherInfo = _weather.Current;
        ApplyWeather();
        OnPrayersChanged();

        _wasFocusRunning = _focus.IsRunning;
        UpdateTabVisuals();
        UpdateCameraActivation();
        UpdateShelfTabDot();
        IsVisibleChanged += OnIslandVisibilityChanged;

        _clockTimer.Start();
        _hoverTimer.Start();
        UpdateProgressTimer();
        _idleTimer.Start();
        _blinkTimer.Start();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _clockTimer.Stop();
        _hoverTimer.Stop();
        _collapseTimer.Stop();
        _progressTimer.Stop();
        _idleTimer.Stop();
        _blinkTimer.Stop();
        _doubleBlinkTimer?.Stop();
        _toastTimer.Stop();
        _equalizerTimer.Stop();
        _notificationTimer.Stop();
        _modeAnimationTimer?.Stop();
        StopBreathingGlow();
        StopBubbleSpring();
        _visualizer.SetActive(false);
        _vizPanelTimer?.Stop();
        CompositionTarget.Rendering -= OnRendering;
        _springRunning = false;
        _notifications.Received -= OnNotificationReceived;
        _privacy.Changed -= OnPrivacyChanged;
        _bluetooth.Changed -= OnBluetoothChanged;
        _lyrics.Changed -= OnPillLyricsDocumentChanged;
        _screenshots.Captured -= OnScreenshotCaptured;
        _audio.MicMuteChanged -= OnMicMuteChanged;
        _timers.Changed -= OnTimersChanged;
        _timers.Tick -= OnTimersTick;
        _timers.Completed -= OnTimerCompleted;
        _prayers.Changed -= OnPrayersChanged;
        _prayers.PrayerArrived -= OnPrayerArrived;
        _weather.Updated -= OnWeatherUpdated;

        _accentBrush.Changed -= OnAccentBrushChanged;
        _media.SnapshotChanged -= OnMediaSnapshot;
        _media.SessionsChanged -= OnMediaSessionsChanged;
        _audio.VolumeChanged -= OnVolumeChanged;
        _audio.DevicesChanged -= OnAudioDevicesChanged;
        _brightness.BrightnessChanged -= OnBrightnessChanged;
        _battery.Changed -= OnBatteryChanged;
        _network.Changed -= OnNetworkChanged;
        _focus.Tick -= OnFocusTick;
        _focus.StateChanged -= OnFocusStateChanged;
        _focus.Completed -= OnFocusCompleted;
        _water.ReminderDue -= OnWaterReminderDue;
        _water.StateChanged -= OnWaterStateChanged;
        _shelfView.ItemsChanged -= OnShelfItemsChanged;
        _shelfView.DragOutChanged -= OnShelfDragOutChanged;
        Waveform.ScrubbingChanged -= OnWaveformScrubbingChanged;
        IsVisibleChanged -= OnIslandVisibilityChanged;
        _cameraView.SetActive(false);
        _initialized = false;
    }

    public void SetNativeBackdropAvailable(bool available)
    {
        if (_hasNativeBackdropBlur == available)
        {
            return;
        }

        _hasNativeBackdropBlur = available;
        if (_initialized)
        {
            ApplySettings();
        }
    }

    public void SetSettingsOpen(bool open)
    {
        _settingsOpen = open;
        if (open)
        {
            _collapseTimer.Stop();
            _hoverSuppressed = false;
            _lastActivity = DateTime.Now;
            Wake();
            SetExpanded(true);
            return;
        }

        _lastActivity = DateTime.Now;
        CheckHover();
        if (!_hovering && _expanded)
        {
            _collapseTimer.Stop();
            _collapseTimer.Start();
        }
    }

    public void RefreshBackdrop()
    {
        UpdateInnerClip();
        NotifyBackdropStyle();
        NotifyBackdropGeometry();
    }

    public void ApplySettings()
    {
        _baseCollapsedWidth = Minimal ? 160 : 300;
        _collapsedWidth = _baseCollapsedWidth;
        _pillLyricShown = false;
        _pillLyricIndex = -1;
        CompactLyricText.BeginAnimation(OpacityProperty, null);
        CompactLyricText.Opacity = 0;
        CompactTitleText.BeginAnimation(OpacityProperty, null);
        CompactTitleText.Opacity = 1;
        _collapsedHeight = Minimal ? 12 : 38;

        var floating = _settings.Current.FloatingIsland;
        Margin = new Thickness(0, floating ? 10 : 0, 0, 0);

        var theme = _settings.Current.ResolveSurfaceTheme();
        var isOled = theme == "PureOled";
        var isFrosted = theme == "Frosted";
        var isWash = theme == "AlbumWash";
        var blurStrength = Math.Clamp(_settings.Current.GlassBlurStrength, 0, 100);
        var useLiveBlur = _hasNativeBackdropBlur && !isOled && blurStrength > 0;

        IslandBorder.Background = theme switch
        {
            "Frosted" => (Brush)FindResource(useLiveBlur ? "IslandFrostedGlassLiveBackground" : "IslandFrostedBackground"),
            "AlbumWash" => _albumWashBrush,
            "PureOled" => (Brush)FindResource("IslandSolidBackground"),
            _ => (Brush)FindResource(useLiveBlur ? "IslandObsidianGlassLiveBackground" : "IslandGlassBackground")
        };
        ShadowBorder.Background = (Brush)FindResource(
            isOled ? "IslandSolidShadow" : "IslandGlassShadow");
        BubbleSurface.Fill = IslandBorder.Background;
        BubbleShadow.Fill = ShadowBorder.Background;
        var lyricsBrush = isOled
            ? (Brush)FindResource("IslandSolidLyrics")
            : isFrosted
                ? (Brush)FindResource(useLiveBlur ? "IslandFrostedGlassLiveLyrics" : "IslandFrostedLyrics")
                : (Brush)FindResource("IslandGlassLyrics");
        LyricsCard.Background = lyricsBrush;
        QuickPickerCard.Background = lyricsBrush;
        ToastBorder.Background = isOled
            ? (Brush)FindResource("IslandSolidToast")
            : isFrosted
                ? (Brush)FindResource("IslandFrostedToast")
                : (Brush)FindResource("IslandGlassToast");
        GlassRim.BorderBrush = isOled
            ? (Brush)FindResource("IslandOledRimBrush")
            : isFrosted
                ? (Brush)FindResource("IslandFrostedRimBrush")
                : isWash
                    ? (Brush)FindResource("IslandFrostedRimBrush")
                    : (Brush)FindResource("IslandRimBrush");

        GlassNoise.Opacity = isFrosted
            ? (useLiveBlur ? 0.062 : 0.052)
            : (useLiveBlur ? 0.042 : 0.035);
        GlassSpecular.Opacity = isFrosted ? 1.0 : 0.88;

        if (isWash)
        {
            UpdateAlbumWashBrush(_accentColor, animate: false);
        }

        _springDamping = _settings.Current.BouncySpring ? 21.0 : 27.0;
        if (!_springRunning)
        {
            SetSpringProfile(cameraBounce: false);
        }
        UpdateChrome();
        UpdateShape();
        CollapsedLayer.Visibility = Minimal ? Visibility.Collapsed : Visibility.Visible;
        CollapsedLayer.IsHitTestVisible = !_expanded;

        if (!_expanded && !_peekActive)
        {
            _minimalToastExpanded = false;
            _targetWidth = _collapsedWidth;
            _targetHeight = _collapsedHeight;
            _currentWidth = _collapsedWidth;
            _currentHeight = _collapsedHeight;
            _velocityWidth = 0;
            _velocityHeight = 0;
            Width = _collapsedWidth;
            Height = _collapsedHeight;

            ExpandedLayer.Opacity = 0;
            CollapsedLayer.Opacity = Minimal ? 0 : 1;
            AmbientGlowHost.Opacity = 0;
            AmbientGlowHost.Visibility = Visibility.Collapsed;
        }

        if (!_settings.Current.ShowMascot)
        {
            ShowClock();
        }

        UpdateIdleVisual();
        UpdateWaterWidget();
        UpdateCompactVisual(animate: false);
        UpdatePrivacyIndicator();
        UpdateAlbumBackdrop(animate: false);
        ApplyAccentEverywhere(_accentColor, animate: false);
        UpdateDancingMascotVisibility();
        _shelfView.SetClipboardEnabled(_settings.Current.ClipboardHistory);
        SilencedGlyph.Visibility = _settings.Current.Silenced ? Visibility.Visible : Visibility.Collapsed;
        UpdateMeetingVisual();
        if (!SheenAllowed && _sheenShown)
        {
            HideSheen();
        }

        UpdateInnerClip();
        NotifyBackdropStyle();
        NotifyBackdropGeometry();
        ApplyBubbleTransform();
        EnsurePillLyricsLoaded();
        ApplyHeaderVisibility();
        ApplyDownloadSettings();
        ApplyGameModeSettings();
        if (!_settings.Current.MascotAntics)
        {
            StopAntic();
        }
    }

    private void NotifyBackdropStyle()
    {
        var (enabled, radius, saturation) = ComputeBackdropStyle(
            _settings.Current.ResolveSurfaceTheme(),
            _settings.Current.GlassBlurStrength);
        BackdropStyleChanged?.Invoke(enabled, radius, saturation);
    }

    public static (bool Enabled, float BlurRadius, float Saturation) ComputeBackdropStyle(string theme, int blurStrength)
    {
        var factor = Math.Clamp(blurStrength, 0, 100) / 100f;
        if (factor <= 0.005f || string.Equals(theme, "PureOled", StringComparison.OrdinalIgnoreCase))
        {
            return (false, 0f, 1f);
        }

        return theme switch
        {
            "Frosted" => (true, 32f * factor, 1f + 0.30f * factor),
            "AlbumWash" => (true, 26f * factor, 1f + 0.24f * factor),
            _ => (true, 20f * factor, 1f + 0.16f * factor)
        };
    }

    private void NotifyBackdropGeometry()
    {
        var topOffset = _settings.Current.FloatingIsland ? 10.0 : 0.0;
        BackdropGeometryChanged?.Invoke(
            topOffset,
            _currentWidth,
            _currentHeight,
            _currentTopRadius,
            _currentBottomRadius);
    }

    private void UpdateChrome()
    {
        var theme = _settings.Current.ResolveSurfaceTheme();
        var isOled = theme == "PureOled";
        var floating = _settings.Current.FloatingIsland;
        var liveBlur = _hasNativeBackdropBlur && !isOled && _settings.Current.GlassBlurStrength > 0;
        var compactPill = !_expanded && !Minimal;
        var showGlassLayers = !isOled && (_expanded || (liveBlur && compactPill));

        GlassNoise.Visibility = showGlassLayers ? Visibility.Visible : Visibility.Collapsed;
        GlassTopGlow.Visibility = !isOled && _expanded ? Visibility.Visible : Visibility.Collapsed;
        GlassSpecular.Visibility = !isOled && _expanded ? Visibility.Visible : Visibility.Collapsed;
        GlassRim.Visibility = (showGlassLayers || floating || (isOled && _expanded))
            ? Visibility.Visible
            : Visibility.Collapsed;

        ArtGlow.Visibility = _expanded ? Visibility.Visible : Visibility.Collapsed;
        var playing = _snapshot?.IsPlaying == true;
        ArtGlow.Opacity = isOled
            ? (playing ? 0.30 : 0.14)
            : (playing ? 1.0 : 0.55);
    }

    private void UpdateInnerClip()
    {
        var w = Math.Max(0, _currentWidth);
        var h = Math.Max(0, _currentHeight);
        if (_currentTopRadius < 0.5 && _currentBottomRadius > 0.5)
        {
            var r = Math.Min(_currentBottomRadius, Math.Min(w * 0.5, h));
            IslandInnerClip.Rect = new Rect(0, -r, w, h + r);
            IslandInnerClip.RadiusX = r;
            IslandInnerClip.RadiusY = r;
        }
        else
        {
            var r = Math.Min(Math.Max(_currentTopRadius, _currentBottomRadius), Math.Min(w, h) * 0.5);
            IslandInnerClip.Rect = new Rect(0, 0, w, h);
            IslandInnerClip.RadiusX = r;
            IslandInnerClip.RadiusY = r;
        }
    }

    private void UpdateShape(double progress = -1)
    {
        var floating = _settings.Current.FloatingIsland;
        if (!floating)
        {
            var radius = (!_expanded && !_minimalToastExpanded && !_peekActive && Minimal) ? 6.0 : 22.0;
            var corners = new CornerRadius(0, 0, radius, radius);
            IslandBorder.CornerRadius = corners;
            ShadowBorder.CornerRadius = corners;
            NotificationGlowBorder.CornerRadius = corners;
            NotificationGlowBorder.BorderThickness = new Thickness(2, 0, 2, 2);
            GlassRim.CornerRadius = new CornerRadius(0, 0, Math.Max(0, radius - 1), Math.Max(0, radius - 1));
            GlassRim.BorderThickness = new Thickness(0, 0, 1, 1);
            _currentTopRadius = 0;
            _currentBottomRadius = radius;
            UpdateInnerClip();
            NotifyBackdropGeometry();
            return;
        }

        var collapsedRadius = (!_minimalToastExpanded && !_peekActive && Minimal) ? 6.0 : 19.0;
        const double expandedRadius = 26.0;
        double r;
        if (progress >= 0)
        {
            r = collapsedRadius + (expandedRadius - collapsedRadius) * Math.Clamp(progress, 0, 1);
        }
        else
        {
            r = _expanded ? expandedRadius : collapsedRadius;
        }

        var floatingCorners = new CornerRadius(r);
        IslandBorder.CornerRadius = floatingCorners;
        ShadowBorder.CornerRadius = floatingCorners;
        NotificationGlowBorder.CornerRadius = floatingCorners;
        NotificationGlowBorder.BorderThickness = new Thickness(2);
        GlassRim.CornerRadius = new CornerRadius(Math.Max(0, r - 1));
        GlassRim.BorderThickness = new Thickness(1);
        _currentTopRadius = r;
        _currentBottomRadius = r;
        UpdateInnerClip();
        NotifyBackdropGeometry();
    }

    private void CheckHover()
    {
        if (_settingsOpen || _shelfDragOutActive || Waveform.IsScrubbing || _artDragging)
        {
            return;
        }

        try
        {
            if (PresentationSource.FromVisual(this) is null)
            {
                return;
            }

            if (!NativeMethods.GetCursorPos(out var cursor))
            {
                return;
            }

            var origin = PointToScreen(new Point(0, 0));
            var dpi = VisualTreeHelper.GetDpi(this);
            var rect = new Rect(
                origin.X,
                origin.Y,
                ActualWidth * dpi.DpiScaleX,
                ActualHeight * dpi.DpiScaleY);

            var inside = rect.Contains(cursor.X, cursor.Y);
            if (!_expanded && !_peekActive && !_toastVisible && !Minimal)
            {
                var near = rect;
                near.Inflate(48 * dpi.DpiScaleX, 40 * dpi.DpiScaleY);
                SetSwell(!inside && near.Contains(cursor.X, cursor.Y));
            }
            else if (_swellActive)
            {
                _swellActive = false;
            }

            if (!inside && _expanded && DateTime.UtcNow < _shrinkGraceUntil)
            {
                var centerX = origin.X + (ActualWidth * dpi.DpiScaleX) / 2.0;
                var graceW = _graceWidth * dpi.DpiScaleX;
                var graceH = _graceHeight * dpi.DpiScaleY;
                var graceRect = new Rect(centerX - graceW / 2.0, origin.Y, graceW, graceH);
                if (graceRect.Contains(cursor.X, cursor.Y))
                {
                    inside = true;
                }
            }
            else if (inside && _shrinkGraceUntil != DateTime.MinValue)
            {
                _shrinkGraceUntil = DateTime.MinValue;
            }

            if (!inside && _eyesShown && !_dozing && !_happyShown && !_expanded && !_compactMediaVisible && IsVisible)
            {
                UpdateMascotGaze(cursor, origin, dpi);
            }

            if (inside == _hovering)
            {
                if (!inside)
                {
                    _hoverSuppressed = false;
                }

                return;
            }

            _hovering = inside;
            _lastActivity = DateTime.Now;

            if (inside)
            {
                if (_peekActive)
                {
                    // Hovering a notification pauses it instead of opening the panel.
                    _hoverSuppressed = true;
                    return;
                }

                if (_hoverSuppressed)
                {
                    return;
                }

                _collapseTimer.Stop();
                Wake();
                SetExpanded(true);
            }
            else
            {
                _hoverSuppressed = false;
                _collapseTimer.Stop();
                _collapseTimer.Start();
            }
        }
        catch
        {
            // Layout or DPI transitions can briefly invalidate the visual tree.
        }
    }

    private void SetExpanded(bool expanded)
    {
        if (_expanded == expanded)
        {
            return;
        }

        if (!expanded && (_settingsOpen || _shelfDragOutActive || Waveform.IsScrubbing || _artDragging))
        {
            return;
        }

        IslandNotification? carryOver = null;
        if (expanded)
        {
            _minimalToastExpanded = false;
            _shrinkGraceUntil = DateTime.MinValue;
            if (_peekActive && _currentNotification is not null)
            {
                // The open panel shows the notification as a banner instead.
                carryOver = _currentNotification;
                EndPeekShape();
                _currentNotification = null;
            }

            if (_mode == PanelMode.Inbox && _expandModeOverride is null)
            {
                // The Inbox opens on purpose (bell, Welcome back); a plain hover gets the usual panel.
                SetMode(_modeBeforeInbox == PanelMode.Inbox ? PanelMode.Music : _modeBeforeInbox, animate: false);
            }

            if (_expandModeOverride is PanelMode forced)
            {
                _expandModeOverride = null;
                SetMode(forced, animate: false);
            }
            else if (ResolveActivities().Primary == ActivityKind.Timer)
            {
                SetMode(PanelMode.Focus, animate: false);
                ShowTimersView(true);
            }
            else if (_focus.HasSession && ResolveActivities().Primary != ActivityKind.Media)
            {
                SetMode(PanelMode.Focus, animate: false);
                ShowTimersView(false);
            }
        }
        else
        {
            _shrinkGraceUntil = DateTime.MinValue;
            CloseQuickPicker();
            if (_mode == PanelMode.Inbox)
            {
                MarkInboxSeen();
            }

            if (_bannerActive && _currentNotification is not null)
            {
                // Queued notifications continue as a peek once the panel closes.
                var queued = _notificationQueue.ToList();
                EndNotificationPresentation(animate: false);
                if (queued.Count > 0)
                {
                    carryOver = queued[0];
                    _notificationQueue.AddRange(queued.Skip(1));
                }
            }
        }

        _expanded = expanded;
        _pillBreathing = false;
        _swellActive = false;
        CollapsedLayer.IsHitTestVisible = !expanded;
        UpdateChrome();
        UpdateShape();

        var expandedWidth = GetExpandedWidth(_mode);
        var expandedHeight = GetExpandedHeight(_mode);
        _expandedWidth = expandedWidth;

        if (expanded)
        {
            ExpandedLayer.Width = PanelWidth - 36;
            ExpandedLayer.Height = PanelHeight - 36;
        }

        _targetWidth = expanded ? expandedWidth : _collapsedWidth;
        _targetHeight = expanded ? expandedHeight : _collapsedHeight;
        ExpandedLayer.IsHitTestVisible = expanded;

        if (expanded)
        {
            _equalizerTimer.Stop();
            _lastActivity = DateTime.Now;
            ShowClock();
            AmbientGlowHost.Visibility = Visibility.Visible;

            UpdateMediaUI(_snapshot);
            UpdateProgress();
            UpdateTabVisuals();
        }
        else
        {
            UpdateCompactVisual(animate: false);
            UpdateEqualizerTimer();
        }

        UpdateCameraActivation();
        UpdateProgressTimer();
        UpdateBreathingGlow();
        UpdateBubble();
        BeginHero(expanded);
        UpdateAlbumBackdrop(animate: false);
        UpdateVisualizer();
        if (expanded)
        {
            PlayStaggeredEntrance();
        }

        SetSpringProfile(cameraBounce: expanded && _mode == PanelMode.Camera);
        StartSpring();

        if (carryOver is not null)
        {
            var notification = carryOver;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_currentNotification is null)
                {
                    PresentNotification(notification, replacing: false);
                }
            }), DispatcherPriority.Background);
        }
    }

    private void OnIslandVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!IsVisible && _currentNotification is not null)
        {
            EndNotificationPresentation(animate: false);
        }

        UpdateBubble();
        UpdateCameraActivation();
        UpdateEqualizerTimer();
        UpdateProgressTimer();
        UpdateBreathingGlow();
    }

    private void UpdateProgressTimer()
    {
        UpdateNetSpeedTimer();
        if (_initialized && _expanded && IsVisible)
        {
            if (!_progressTimer.IsEnabled)
            {
                _progressTimer.Start();
            }
        }
        else
        {
            _progressTimer.Stop();
        }
    }

    private void OnWaveformScrubbingChanged(bool active)
    {
        if (active)
        {
            _collapseTimer.Stop();
            return;
        }

        _lastActivity = DateTime.Now;
        CheckHover();
    }

    private void UpdateCameraActivation()
    {
        var active = _mode == PanelMode.Camera && _expanded && IsVisible;
        DebugLog.Write(
            $"camera activation mode={_mode} expanded={_expanded} visible={IsVisible} active={active}");
        _cameraView.SetActive(active);
        UpdateHeaderCameraDot(active);
    }

    private void UpdateHeaderCameraDot(bool active)
    {
        // Aster's own camera or another app's camera = green, another app's microphone = orange.
        var privacyOn = _settings.Current.PrivacyIndicator;
        var camera = active || (privacyOn && _privacyUsage.CameraInUse);
        var mic = !camera && privacyOn && _privacyUsage.MicInUse;
        var color = camera
            ? Color.FromRgb(0x32, 0xD7, 0x4B)
            : Color.FromRgb(0xFF, 0x9F, 0x0A);

        HeaderCameraDot.Fill = camera ? GreenBrush : mic ? OrangeBrush : CameraDotIdleBrush;
        HeaderCameraGlow.Color = color;
        HeaderCameraGlow.Opacity = camera || mic ? 0.9 : 0;
        HeaderCameraBezel.BorderBrush = camera || mic
            ? new SolidColorBrush(Color.FromArgb(0x55, color.R, color.G, color.B))
            : new SolidColorBrush(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF));
        HeaderCameraButton.ToolTip = DescribePrivacyUsage() ?? "Open Camera";
    }

    private void OnHeaderCameraClick(object sender, RoutedEventArgs e)
    {
        _lastActivity = DateTime.Now;
        SetMode(PanelMode.Camera);
    }

    private void OnShelfItemsChanged()
    {
        UpdateShelfTabDot();
    }

    private void UpdateShelfTabDot()
    {
        ShelfTabDot.Opacity = _shelfView.Count > 0 ? 1 : 0;
    }

    private void OnShelfDragOutChanged(bool active)
    {
        _shelfDragOutActive = active;

        if (active)
        {
            _collapseTimer.Stop();
            return;
        }

        _lastActivity = DateTime.Now;
        CheckHover();
    }

    private void OnShelfDragEnter(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        SetExpanded(true);
        SetMode(PanelMode.Shelf, animate: false);
        ShowDropOverlay(true);
        LookAtDrag(e);

        e.Effects = DragDropEffects.Copy;
        e.Handled = true;
    }

    private void OnShelfDragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        if (!_expanded)
        {
            SetExpanded(true);
            SetMode(PanelMode.Shelf, animate: false);
        }

        ShowDropOverlay(true);
        LookAtDrag(e);
        e.Effects = DragDropEffects.Copy;
        e.Handled = true;
    }

    private void OnShelfDragLeave(object sender, DragEventArgs e)
    {
        HideDropOverlay(DropExit.Leave);
        e.Handled = true;
    }

    private void OnShelfDrop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            HideDropOverlay(DropExit.Leave);
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        SetExpanded(true);
        SetMode(PanelMode.Shelf, animate: false);

        var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
        var result = paths is null
            ? default
            : _shelfView.AddPaths(paths);
        HideDropOverlay(result.Added > 0 ? DropExit.Gulp : DropExit.Refuse);

        if (result.Added > 0)
        {
            ShowToast(
                "\uE8B7",
                result.Added == 1
                    ? "File added to shelf"
                    : $"{result.Added} files added to shelf",
                null,
                1800);
        }
        else if (result.Full)
        {
            ShowToast("\uE8B7", "Shelf is full (8)", null, 2200);
        }
        else if (result.Rejected > 0)
        {
            ShowToast("\uE8B7", "Already on shelf", null, 1800);
        }

        e.Effects = DragDropEffects.Copy;
        e.Handled = true;
    }

    private void SetSpringProfile(bool cameraBounce)
    {
        if (cameraBounce)
        {
            if (_settings.Current.BouncySpring)
            {
                // Elastic Dynamic Island bounce (~22% overshoot with subtle X/Y liquid phase stagger)
                _activeWidthStiffness = 360.0;
                _activeWidthDamping = 15.6;
                _activeHeightStiffness = 305.0;
                _activeHeightDamping = 14.6;
            }
            else
            {
                // Softer organic bounce when BouncySpring is disabled
                _activeWidthStiffness = 300.0;
                _activeWidthDamping = 20.5;
                _activeHeightStiffness = 270.0;
                _activeHeightDamping = 19.5;
            }
        }
        else
        {
            _activeWidthStiffness = 240.0;
            _activeHeightStiffness = 240.0;
            _activeWidthDamping = _springDamping;
            _activeHeightDamping = _springDamping;
        }
    }

    private void StartSpring()
    {
        if (_springRunning)
        {
            return;
        }

        _springRunning = true;
        _lastFrameTicks = 0;
        CompositionTarget.Rendering += OnRendering;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        var now = Stopwatch.GetTimestamp();
        if (_lastFrameTicks == 0)
        {
            _lastFrameTicks = now;
            return;
        }

        var dt = Math.Min((now - _lastFrameTicks) / (double)Stopwatch.Frequency, 0.05);
        _lastFrameTicks = now;

        var widthSettled = Step(ref _currentWidth, ref _velocityWidth, _targetWidth, dt, _activeWidthStiffness, _activeWidthDamping);
        var heightSettled = Step(ref _currentHeight, ref _velocityHeight, _targetHeight, dt, _activeHeightStiffness, _activeHeightDamping);

        Width = _currentWidth;
        Height = _currentHeight;

        const double minLayerW = PanelWidth - 36;
        const double minLayerH = PanelHeight - 36;
        var maxLayerW = Math.Max(Math.Max(BigLyricsWidth, InboxWidth), Math.Max(CameraPanelWidth, LyricsExpandedWidth)) + 32 - 36;
        var maxLayerH = Math.Max(Math.Max(BigLyricsHeight, InboxHeight), Math.Max(CameraPanelHeight, LyricsExpandedHeight)) + 32 - 36;
        if (_expanded)
        {
            var wantsLarger = _mode is PanelMode.Camera or PanelMode.Lyrics or PanelMode.Inbox || (_mode == PanelMode.Music && _lyricsOpen);
            var allowMorph = wantsLarger ||
                             ExpandedLayer.Width > minLayerW + 0.5 ||
                             ExpandedLayer.Height > minLayerH + 0.5;
            ExpandedLayer.Width = allowMorph
                ? Math.Clamp(_currentWidth - 36, minLayerW, maxLayerW)
                : minLayerW;
            ExpandedLayer.Height = allowMorph
                ? Math.Clamp(_currentHeight - 36, minLayerH, maxLayerH)
                : minLayerH;
        }

        var progress = _pillBreathing
            ? 0
            : Math.Clamp(
                (_currentWidth - _collapsedWidth) / Math.Max(1, PanelWidth - _collapsedWidth),
                0,
                1);

        if (_settings.Current.FloatingIsland)
        {
            UpdateShape(_minimalToastExpanded && !_expanded ? 0 : progress);
        }
        else
        {
            UpdateInnerClip();
            NotifyBackdropGeometry();
        }

        ExpandedLayer.Opacity = _expanded
            ? 1
            : _minimalToastExpanded || _peekActive
                ? 0
                : Math.Clamp((progress - 0.18) / 0.82, 0, 1);
        CollapsedLayer.Opacity = Minimal || _peekActive
            ? 0
            : Math.Clamp(1 - progress * 3, 0, 1);

        UpdateHero(progress);
        AlbumBackdropHost.Opacity = ExpandedLayer.Opacity;
        if (ActivityBubble.Visibility == Visibility.Visible)
        {
            ApplyBubbleTransform();
        }

        var glowOpacity = ExpandedLayer.Opacity * 0.9;
        if (glowOpacity > 0.01)
        {
            if (AmbientGlowHost.Visibility != Visibility.Visible)
            {
                AmbientGlowHost.Visibility = Visibility.Visible;
            }

            AmbientGlowHost.Opacity = glowOpacity;
        }
        else
        {
            AmbientGlowHost.Opacity = 0;
            AmbientGlowHost.Visibility = Visibility.Collapsed;
        }

        if (!widthSettled || !heightSettled)
        {
            return;
        }

        Width = _targetWidth;
        Height = _targetHeight;
        _currentWidth = _targetWidth;
        _currentHeight = _targetHeight;
        if (_expanded)
        {
            ExpandedLayer.Width = Math.Max(PanelWidth - 36, _targetWidth - 36);
            ExpandedLayer.Height = Math.Max(PanelHeight - 36, _targetHeight - 36);
        }

        UpdateInnerClip();
        NotifyBackdropGeometry();
        CompositionTarget.Rendering -= OnRendering;
        _springRunning = false;
        _pillBreathing = false;
        EndHero();
        if (ActivityBubble.Visibility == Visibility.Visible)
        {
            ApplyBubbleTransform();
        }

        if (!_expanded)
        {
            ExpandedLayer.Opacity = 0;
            CollapsedLayer.Opacity = Minimal || _peekActive ? 0 : 1;
            UpdateIdleVisual();
        }
    }

    private static bool Step(
        ref double value,
        ref double velocity,
        double target,
        double dt,
        double stiffness,
        double damping)
    {
        var force = (target - value) * stiffness;
        velocity += force * dt;
        velocity *= Math.Exp(-damping * dt);
        value += velocity * dt;

        if (Math.Abs(target - value) < 0.2 && Math.Abs(velocity) < 0.8)
        {
            value = target;
            velocity = 0;
            return true;
        }

        return false;
    }

    private void TickClock()
    {
        if (_bubbleWanted && _bubbleActivity == ActivityKind.Media)
        {
            UpdateBubbleContent();
        }

        SetClockText();
        UpdateIdleVisual();
    }

    private void SetClockText()
    {
        var now = DateTime.Now;
        switch (ResolveActivities().Primary)
        {
            case ActivityKind.Focus:
                ClockText.Text = FormatTime(_focus.Remaining);
                ClockText.Foreground = _focus.IsRunning ? FocusBrush : FocusPausedBrush;
                break;
            case ActivityKind.Timer when _timers.Soonest is { } timer:
                ClockText.Text = $"{timer.Name} \u00B7 {TimersView.Format(timer.Remaining)}";
                ClockText.Foreground = timer.IsPaused ? TimerPausedBrush : TimerBrush;
                break;
            case ActivityKind.Download when ShownDownload is { } download:
                ClockText.Text = DownloadPillText(download);
                ClockText.Foreground = DownloadBrush;
                break;
            case ActivityKind.Prayer when _nextPrayer is { } prayer:
                var minutes = Math.Max(1, (int)Math.Ceiling((prayer.Time - now).TotalMinutes));
                ClockText.Text = $"{prayer.Name} \u00B7 {minutes}m";
                ClockText.Foreground = PrayerBrush;
                break;
            default:
                ClockText.Text = WeatherSuffix is { } weather
                    ? now.ToString("HH:mm", CultureInfo.CurrentCulture) + "  " + weather
                    : now.ToString("HH:mm", CultureInfo.CurrentCulture);
                ClockText.Foreground = WhiteBrush;
                break;
        }

        var date = now.ToString("ddd, d MMM", CultureInfo.CurrentCulture);
        if (!string.IsNullOrEmpty(date))
        {
            DateText.Text = char.ToUpper(date[0], CultureInfo.CurrentCulture) + date[1..];
        }

        HeaderTimeText.Text = now.ToString("HH:mm", CultureInfo.CurrentCulture);
        RecomputePillWidth();
    }

    private void OnFocusTick()
    {
        if (_bubbleWanted && _bubbleActivity == ActivityKind.Focus)
        {
            UpdateBubbleContent();
        }

        if (!FocusInPill)
        {
            return;
        }

        var second = (int)_focus.Remaining.TotalSeconds;
        if (second == _lastFocusSecond)
        {
            return;
        }

        _lastFocusSecond = second;
        SetClockText();
    }

    private void OnFocusStateChanged()
    {
        UpdateTabVisuals();

        if (_focus.IsRunning && !_wasFocusRunning)
        {
            SetMode(PanelMode.Focus);
        }

        _wasFocusRunning = _focus.IsRunning;
        _lastFocusSecond = -1;
        SetClockText();
        UpdateCompactVisual(animate: true);
    }

    private void OnFocusCompleted(FocusPhase phase)
    {
        if (_settings.Current.FocusChime)
        {
            System.Media.SystemSounds.Asterisk.Play();
        }

        _lastActivity = DateTime.Now;
        UpdateTabVisuals();
        SetMode(PanelMode.Focus);
        UpdateCompactVisual(animate: true);

        var label = phase == FocusPhase.Focus
            ? "Focus complete \u00B7 Take a break"
            : "Break over \u00B7 Back to focus";
        TriggerMascotHappy(6);
        ShowToast("\uE916", label, null, 3200);
    }

    private void UpdateTabVisuals()
    {
        if (!_initialized)
        {
            return;
        }

        _syncingTabs = true;
        try
        {
            MusicTab.IsChecked = _mode == PanelMode.Music;
            // Big lyrics keeps the highlight on Music (ModeIndex) but leaves it unchecked so a click returns.
            CameraTab.IsChecked = _mode == PanelMode.Camera;
            ShelfTab.IsChecked = _mode == PanelMode.Shelf;
            FocusTab.IsChecked = _mode == PanelMode.Focus;
        }
        finally
        {
            _syncingTabs = false;
        }

        FocusTabDot.Opacity = _focus.HasSession ? 1 : 0;
    }

    private static int ModeIndex(PanelMode mode)
    {
        return mode switch
        {
            PanelMode.Music => 0,
            PanelMode.Lyrics => 0,
            PanelMode.Camera => 1,
            PanelMode.Shelf => 2,
            PanelMode.Focus => 3,
            // No tab of its own: slides in from the right and hides the tab highlight.
            PanelMode.Inbox => 4,
            _ => 0
        };
    }

    private FrameworkElement GetView(PanelMode mode)
    {
        return mode switch
        {
            PanelMode.Music => MusicView,
            PanelMode.Camera => CameraHost,
            PanelMode.Shelf => ShelfHost,
            PanelMode.Focus => FocusHost,
            PanelMode.Lyrics => BigLyricsHost,
            PanelMode.Inbox => InboxHost,
            _ => MusicView
        };
    }

    private TranslateTransform GetTranslate(PanelMode mode)
    {
        return mode switch
        {
            PanelMode.Music => MusicTranslate,
            PanelMode.Camera => CameraTranslate,
            PanelMode.Shelf => ShelfTranslate,
            PanelMode.Focus => FocusTranslate,
            PanelMode.Lyrics => BigLyricsTranslate,
            PanelMode.Inbox => InboxTranslate,
            _ => MusicTranslate
        };
    }

    private void SetMode(PanelMode mode, bool animate = true)
    {
        if (_modeAnimating)
        {
            return;
        }

        CloseQuickPicker();

        var oldMode = _mode;
        if (oldMode == mode)
        {
            UpdateTabVisuals();
            return;
        }

        if (oldMode == PanelMode.Inbox)
        {
            MarkInboxSeen();
        }

        _mode = mode;
        UpdateTabVisuals();
        UpdateCameraActivation();
        UpdateAlbumBackdrop(animate: true);
        UpdateVisualizer();

        var canAnimate = animate && _expanded && IsVisible;
        if (_expanded)
        {
            var prevWidth = GetExpandedWidth(oldMode);
            var prevHeight = GetExpandedHeight(oldMode);
            var targetWidth = GetExpandedWidth(mode);
            var targetHeight = GetExpandedHeight(mode);
            if (targetWidth < prevWidth || targetHeight < prevHeight)
            {
                _graceWidth = Math.Max(prevWidth, targetWidth);
                _graceHeight = Math.Max(prevHeight, targetHeight);
                _shrinkGraceUntil = DateTime.UtcNow.AddMilliseconds(1600);
            }
            else if (targetWidth > prevWidth || targetHeight > prevHeight)
            {
                _shrinkGraceUntil = DateTime.MinValue;
            }

            _expandedWidth = targetWidth;
            _targetWidth = targetWidth;
            _targetHeight = targetHeight;

            if (canAnimate)
            {
                SetSpringProfile(cameraBounce: oldMode == PanelMode.Camera || mode == PanelMode.Camera);
                StartSpring();
            }
            else
            {
                _currentWidth = targetWidth;
                _currentHeight = targetHeight;
                _velocityWidth = 0;
                _velocityHeight = 0;
                Width = targetWidth;
                Height = targetHeight;
                ExpandedLayer.Width = targetWidth - 36;
                ExpandedLayer.Height = targetHeight - 36;
                UpdateInnerClip();
                NotifyBackdropGeometry();
            }
        }

        if (!canAnimate)
        {
            SnapMode(mode);
            return;
        }

        AnimateModeSwitch(oldMode, mode);
    }

    private void SnapMode(PanelMode mode)
    {
        foreach (var candidate in AllModes)
        {
            var view = GetView(candidate);
            var translate = GetTranslate(candidate);

            view.BeginAnimation(OpacityProperty, null);
            translate.BeginAnimation(TranslateTransform.XProperty, null);
            translate.X = 0;
            view.Opacity = 1;
            view.Visibility = candidate == mode ? Visibility.Visible : Visibility.Collapsed;
        }

        SnapTabHighlight(mode);
    }

    private void AnimateModeSwitch(PanelMode oldMode, PanelMode newMode)
    {
        const double distance = 44;

        _modeAnimating = true;
        MusicTab.IsEnabled = false;
        CameraTab.IsEnabled = false;
        ShelfTab.IsEnabled = false;
        FocusTab.IsEnabled = false;

        var forward = ModeIndex(newMode) > ModeIndex(oldMode);
        var incoming = GetView(newMode);
        var outgoing = GetView(oldMode);
        var incomingTranslate = GetTranslate(newMode);
        var outgoingTranslate = GetTranslate(oldMode);

        foreach (var candidate in AllModes)
        {
            var view = GetView(candidate);
            var translate = GetTranslate(candidate);

            view.BeginAnimation(OpacityProperty, null);
            translate.BeginAnimation(TranslateTransform.XProperty, null);
            translate.X = 0;
            view.Opacity = 1;
            view.Visibility = candidate == oldMode || candidate == newMode
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        outgoing.Opacity = 1;
        outgoingTranslate.X = 0;

        incoming.Opacity = 0;
        incomingTranslate.X = forward ? distance : -distance;

        var outgoingX = new DoubleAnimation(
            0,
            forward ? -distance : distance,
            TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        var outgoingOpacity = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(190));
        outgoingTranslate.BeginAnimation(TranslateTransform.XProperty, outgoingX);
        outgoing.BeginAnimation(OpacityProperty, outgoingOpacity);

        var incomingX = new DoubleAnimation(
            incomingTranslate.X,
            0,
            TimeSpan.FromMilliseconds(260))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        var incomingOpacity = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(210));
        incomingTranslate.BeginAnimation(TranslateTransform.XProperty, incomingX);
        incoming.BeginAnimation(OpacityProperty, incomingOpacity);

        AnimateTabHighlight(newMode);

        _modeAnimationTimer?.Stop();
        _modeAnimationTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(280)
        };
        _modeAnimationTimer.Tick += (_, _) =>
        {
            _modeAnimationTimer?.Stop();
            FinishModeSwitch(newMode);
        };
        _modeAnimationTimer.Start();
    }

    private void FinishModeSwitch(PanelMode mode)
    {
        _modeAnimating = false;
        MusicTab.IsEnabled = true;
        CameraTab.IsEnabled = true;
        ShelfTab.IsEnabled = true;
        FocusTab.IsEnabled = true;

        foreach (var candidate in AllModes)
        {
            var view = GetView(candidate);
            var translate = GetTranslate(candidate);

            view.BeginAnimation(OpacityProperty, null);
            translate.BeginAnimation(TranslateTransform.XProperty, null);
            translate.X = 0;
            view.Opacity = 1;
            view.Visibility = candidate == mode ? Visibility.Visible : Visibility.Collapsed;
        }

        SnapTabHighlight(mode);
        UpdateTabVisuals();
    }

    private const double TabStepWidth = 70.0;

    private void AnimateTabHighlight(PanelMode mode)
    {
        if (!ShowTabHighlight(mode))
        {
            return;
        }

        var target = ModeIndex(mode) * TabStepWidth;
        var animation = new DoubleAnimation(
            TabHighlightTransform.X,
            target,
            TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        TabHighlightTransform.BeginAnimation(TranslateTransform.XProperty, animation);
    }

    /// <summary>The Inbox has no tab: the highlight fades out where it was and comes back after.</summary>
    private bool ShowTabHighlight(PanelMode mode)
    {
        var show = mode != PanelMode.Inbox;
        TabHighlight.BeginAnimation(OpacityProperty, new DoubleAnimation(show ? 1 : 0, TimeSpan.FromMilliseconds(180)));
        return show;
    }

    private void SnapTabHighlight(PanelMode mode)
    {
        if (!ShowTabHighlight(mode))
        {
            return;
        }

        TabHighlightTransform.BeginAnimation(TranslateTransform.XProperty, null);
        TabHighlightTransform.X = ModeIndex(mode) * TabStepWidth;
    }

    private void OnMusicTabChecked(object sender, RoutedEventArgs e)
    {
        if (_syncingTabs || !_initialized)
        {
            return;
        }

        SetMode(PanelMode.Music);
    }

    private void OnCameraTabChecked(object sender, RoutedEventArgs e)
    {
        if (_syncingTabs || !_initialized)
        {
            return;
        }

        SetMode(PanelMode.Camera);
    }

    private void OnShelfTabChecked(object sender, RoutedEventArgs e)
    {
        if (_syncingTabs || !_initialized)
        {
            return;
        }

        SetMode(PanelMode.Shelf);
    }

    private void OnFocusTabChecked(object sender, RoutedEventArgs e)
    {
        if (_syncingTabs || !_initialized)
        {
            return;
        }

        SetMode(PanelMode.Focus);
    }

    private void OnLyricsButtonClick(object sender, RoutedEventArgs e)
    {
        if (_lyricsAnimating)
        {
            return;
        }

        var prevWidth = GetExpandedWidth(_mode);
        var prevHeight = GetExpandedHeight(_mode);

        _lyricsOpen = !_lyricsOpen;

        if (_lyricsOpen)
        {
            LyricsPane.Visibility = Visibility.Visible;
            _ = _lyrics.LoadAsync(_snapshot);
        }

        if (_expanded && _mode == PanelMode.Music)
        {
            var targetWidth = GetExpandedWidth(_mode);
            var targetHeight = GetExpandedHeight(_mode);
            if (targetWidth < prevWidth || targetHeight < prevHeight)
            {
                _graceWidth = prevWidth;
                _graceHeight = prevHeight;
                _shrinkGraceUntil = DateTime.UtcNow.AddMilliseconds(1400);
            }
            else
            {
                _shrinkGraceUntil = DateTime.MinValue;
            }

            _expandedWidth = targetWidth;
            _targetWidth = targetWidth;
            _targetHeight = targetHeight;
            SetSpringProfile(cameraBounce: false);
            StartSpring();
        }

        SetLyricsButtonState();
        UpdateVinylSlide(animate: true);
        AnimateLyricsPane(_lyricsOpen);
    }

    // Prev 32 + Play 36 (8 px each side) + Next 32, three 28 px actions, and a 12 px gap.
    private const double FullControlsMinWidth = 116 + 3 * 28 + 12;

    /// <summary>
    /// The lyrics card squeezes the Music column to ~168 px; below the full width Share steps
    /// aside and the transport tightens so nothing overlaps (also mid-animation).
    /// </summary>
    private void OnControlsRowSizeChanged(object sender, SizeChangedEventArgs e)
    {
        var compact = e.NewSize.Width < FullControlsMinWidth;
        var shareVisibility = compact ? Visibility.Collapsed : Visibility.Visible;
        if (ShareButton.Visibility == shareVisibility)
        {
            return;
        }

        ShareButton.Visibility = shareVisibility;
        PlayButton.Margin = compact ? new Thickness(4, 0, 4, 0) : new Thickness(8, 0, 8, 0);
    }

    private void SetLyricsButtonState()
    {
        LyricsButton.Foreground = _lyricsOpen ? Brushes.White : LyricsButtonInactiveBrush;
        LyricsButton.Background = _lyricsOpen ? LyricsButtonActiveBrush : Brushes.Transparent;
        LyricsButton.ToolTip = _lyricsOpen ? "Hide lyrics" : "Show lyrics";
    }

    private void AnimateLyricsPane(bool open)
    {
        _lyricsAnimating = true;
        var token = ++_lyricsAnimationToken;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(300);

        if (open)
        {
            LyricsPane.Visibility = Visibility.Visible;
        }

        MusicView.BeginAnimation(HeightProperty, new DoubleAnimation(
            open ? MusicClosedHeight : MusicOpenHeight,
            open ? MusicOpenHeight : MusicClosedHeight,
            duration)
        {
            EasingFunction = ease
        });

        MusicMedia.BeginAnimation(WidthProperty, new DoubleAnimation(
            open ? MediaClosedWidth : MediaOpenWidth,
            open ? MediaOpenWidth : MediaClosedWidth,
            duration)
        {
            EasingFunction = ease
        });

        LyricsPane.BeginAnimation(WidthProperty, new DoubleAnimation(
            open ? 0 : LyricsPaneWidth,
            open ? LyricsPaneWidth : 0,
            duration)
        {
            EasingFunction = ease
        });

        LyricsPane.BeginAnimation(OpacityProperty, new DoubleAnimation(
            open ? 0 : 1,
            open ? 1 : 0,
            TimeSpan.FromMilliseconds(open ? 240 : 190))
        {
            EasingFunction = ease
        });

        LyricsTranslate.X = open ? 20 : 0;
        LyricsTranslate.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(
            open ? 20 : 0,
            open ? 0 : 16,
            duration)
        {
            EasingFunction = ease
        });

        var timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(320)
        };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (token != _lyricsAnimationToken)
            {
                return;
            }

            FinishLyricsAnimation(open);
        };
        timer.Start();
    }

    private void FinishLyricsAnimation(bool open)
    {
        _lyricsAnimating = false;

        MusicView.BeginAnimation(HeightProperty, null);
        MusicMedia.BeginAnimation(WidthProperty, null);
        LyricsPane.BeginAnimation(WidthProperty, null);
        LyricsPane.BeginAnimation(OpacityProperty, null);
        LyricsTranslate.BeginAnimation(TranslateTransform.XProperty, null);
        MusicInfoTranslate.BeginAnimation(TranslateTransform.XProperty, null);

        LyricsTranslate.X = 0;
        MusicInfoTranslate.X = 0;
        _lyricsView.Opacity = 1;

        if (open)
        {
            MusicView.Height = MusicOpenHeight;
            MusicMedia.Width = MediaOpenWidth;
            LyricsPane.Width = LyricsPaneWidth;
            LyricsPane.Opacity = 1;
        }
        else
        {
            MusicView.Height = MusicClosedHeight;
            MusicMedia.Width = MediaClosedWidth;
            LyricsPane.Width = 0;
            LyricsPane.Opacity = 0;
            LyricsPane.Visibility = Visibility.Collapsed;
        }
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        SettingsRequested?.Invoke();
    }

    private void OnCompactClick(object sender, MouseButtonEventArgs e)
    {
        if (_expanded || Minimal)
        {
            return;
        }

        _hoverSuppressed = false;
        _lastActivity = DateTime.Now;
        Wake();

        if (_snapshot is not null && (!_focus.HasSession || ResolveActivities().Primary == ActivityKind.Media))
        {
            _expandModeOverride = PanelMode.Music;
        }

        SetExpanded(true);
        e.Handled = true;
    }

    private void OnWaterReminderDue()
    {
        if (Dispatcher.CheckAccess())
        {
            ShowWaterReminder();
        }
        else
        {
            Dispatcher.BeginInvoke(new Action(ShowWaterReminder));
        }
    }

    private void ShowWaterReminder()
    {
        var count = _water.GlassesToday;
        var goal = _water.Goal;

        if (_water.GoalReached)
        {
            ShowToast(null, $"Goal reached \u00B7 {goal}/{goal}", 1, 2200, drop: true);
            return;
        }

        ShowToast(
            null,
            $"Time to drink \u00B7 {count}/{goal}",
            count / (double)goal,
            6000,
            OnWaterToastClick,
            drop: true);
    }

    private void OnWaterToastClick()
    {
        ShowWaterConfirmation(_water.LogDrink());
    }

    private void OnWaterClick(object sender, RoutedEventArgs e)
    {
        ShowWaterConfirmation(_water.LogDrink());
    }

    private void ShowWaterConfirmation(bool logged)
    {
        var count = _water.GlassesToday;
        var goal = _water.Goal;

        if (_water.GoalReached)
        {
            TriggerMascotHappy(5);
        }

        ShowToast(
            null,
            logged
                ? $"Glass logged \u00B7 {count}/{goal}"
                : $"Goal reached \u00B7 {goal}/{goal}",
            count / (double)goal,
            1800,
            drop: true);
    }

    private void OnWaterStateChanged()
    {
        if (Dispatcher.CheckAccess())
        {
            UpdateWaterWidget();
        }
        else
        {
            Dispatcher.BeginInvoke(new Action(UpdateWaterWidget));
        }
    }

    private void UpdateWaterWidget()
    {
        if (!_initialized)
        {
            return;
        }

        var enabled = _settings.Current.WaterReminderEnabled;
        WaterButton.Visibility = HeaderVisibility("water", enabled);

        if (!enabled)
        {
            return;
        }

        var count = _water.GlassesToday;
        var goal = _water.Goal;
        var reached = _water.GoalReached;

        WaterCountText.Text = $"{count}/{goal}";
        WaterButton.Foreground = reached ? GreenBrush : WaterBrush;

        var filled = goal > 0
            ? (int)Math.Round(Math.Clamp(count / (double)goal, 0, 1) * _waterBars.Length)
            : 0;
        var fillBrush = reached ? GreenBrush : WaterBrush;
        for (var i = 0; i < _waterBars.Length; i++)
        {
            _waterBars[i].Background = i < filled ? fillBrush : WaterTrackBrush;
        }

        WaterButton.ToolTip = reached
            ? $"Goal reached \u00B7 {goal} glasses today"
            : $"{count} of {goal} glasses today \u00B7 click to log";
    }

    private void UpdateIdleVisual()
    {
        if (!_initialized)
        {
            return;
        }

        UpdateWeatherMood();
        if (DateTime.Now < _stretchUntil)
        {
            // Welcome back stretch is playing; let it finish.
            return;
        }

        if (Minimal)
        {
            ClockText.Opacity = 0;
            EyesCanvas.Opacity = 0;
            return;
        }

        if (_compactMediaVisible)
        {
            _eyesShown = false;
            ClearDoze();
            ClockText.Opacity = 0;
            EyesCanvas.Opacity = 0;
            return;
        }

        if (_toastVisible)
        {
            return;
        }

        if (FocusInPill)
        {
            _eyesShown = false;
            ClearDoze();
            ClockText.BeginAnimation(OpacityProperty, null);
            EyesCanvas.BeginAnimation(OpacityProperty, null);
            ClockText.Opacity = 1;
            EyesCanvas.Opacity = 0;
            return;
        }

        if (_expanded || _hovering)
        {
            ShowClock();
            return;
        }

        var idleFor = DateTime.Now - _lastActivity;
        var mediaActive = _snapshot?.IsPlaying == true;
#if DEBUG
        mediaActive &= !_debugQuiet;
#endif
        var happyActive = DateTime.Now < _happyUntil;

        if (_settings.Current.ShowMascot && !mediaActive && happyActive)
        {
            ShowEyes();
            SetHappyVisual(true);
            return;
        }

        if (_happyShown)
        {
            SetHappyVisual(false);
        }

        if (_settings.Current.ShowMascot && !mediaActive && idleFor.TotalSeconds >= 8)
        {
            ShowEyes();
            UpdateMascotTiredState();
            var dozeAfter = IsNightTime ? 15 : 30;
            if (idleFor.TotalSeconds >= dozeAfter)
            {
                Doze();
            }
            else
            {
                MaybeRunAntic(idleFor, dozeAfter);
            }
        }
        else
        {
            ShowClock();
        }
    }

    private void TriggerMascotHappy(int seconds)
    {
        if (!_settings.Current.ShowMascot)
        {
            return;
        }

        var until = DateTime.Now.AddSeconds(seconds);
        if (until > _happyUntil)
        {
            _happyUntil = until;
        }
    }

    private void SetHappyVisual(bool happy)
    {
        if (_happyShown == happy)
        {
            return;
        }

        _happyShown = happy;
        if (happy)
        {
            StopAntic();
            ClearDoze();
            SetEyeShapesOpacity(0);
            HappyEyesGroup.Visibility = Visibility.Visible;
            Animate(HappyEyesGroup, OpacityProperty, 1, 180);
            Animate(EyesCanvas, OpacityProperty, 1, 180);
        }
        else
        {
            HappyEyesGroup.BeginAnimation(OpacityProperty, null);
            HappyEyesGroup.Opacity = 0;
            HappyEyesGroup.Visibility = Visibility.Collapsed;
            SetEyeShapesOpacity(_dozing ? 0 : 1);
            UpdateMascotTiredState();
        }
    }

    private void UpdateMascotTiredState()
    {
        var tired = _battery.HasBattery && !_battery.IsCharging && _battery.Percent <= 15;
        if (tired == _tiredShown)
        {
            return;
        }

        _tiredShown = tired;
        AnimateTiredLid(EyeLeftTiredClip, tired);
        AnimateTiredLid(EyeRightTiredClip, tired);
    }

    private void UpdateMascotGaze(NativeMethods.POINT cursor, Point origin, DpiScale dpi)
    {
        if (_anticHoldsGaze)
        {
            // Looking around or chasing a fly: the cursor can wait.
            return;
        }

        var centerX = origin.X + ActualWidth * dpi.DpiScaleX * 0.5;
        var centerY = origin.Y + ActualHeight * dpi.DpiScaleY * 0.5;
        var dx = cursor.X - centerX;
        var dy = cursor.Y - centerY;
        var dist = Math.Sqrt(dx * dx + dy * dy);

        const double maxOffsetX = 3.0;
        const double maxOffsetY = 2.0;
        var strength = Math.Min(1.0, dist / 240.0);
        var targetX = dist > 1 ? (dx / dist) * maxOffsetX * strength : 0;
        var targetY = dist > 1 ? (dy / dist) * maxOffsetY * strength : 0;

        _lookX += (targetX - _lookX) * 0.35;
        _lookY += (targetY - _lookY) * 0.35;
        ApplyEyeLook(_lookX / maxOffsetX);
    }

    private void ShowEyes()
    {
        if (_eyesShown || !_settings.Current.ShowMascot)
        {
            return;
        }

        _eyesShown = true;
        UpdateMascotTiredState();
        Animate(ClockText, OpacityProperty, 0, 240);
        Animate(EyesCanvas, OpacityProperty, _dozing ? 0.9 : 1, 240);
    }

    private void ShowClock()
    {
        if (!_eyesShown && !_dozing && !_happyShown)
        {
            ClockText.Opacity = 1;
            EyesCanvas.Opacity = 0;
            return;
        }

        _eyesShown = false;
        StopAntic();
        ClearDoze();
        SetHappyVisual(false);

        Animate(ClockText, OpacityProperty, 1, 220);
        Animate(EyesCanvas, OpacityProperty, 0, 180);
    }

    /// <summary>Capsules squash shut and cross-fade into curved closed lids, then little z's drift up.</summary>
    private void Doze()
    {
        if (_dozing || _happyShown)
        {
            return;
        }

        StopAntic();
        _dozing = true;
        _lookX = 0;
        _lookY = 0;
        ApplyEyeLook(0);
        RefreshSunglasses();

        var close = new DoubleAnimation(1, 0.12, TimeSpan.FromMilliseconds(240))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
        };
        EyeLeftScale.BeginAnimation(ScaleTransform.ScaleYProperty, close);
        EyeRightScale.BeginAnimation(ScaleTransform.ScaleYProperty, close);
        Animate(EyeLeft, OpacityProperty, 0, 260);
        Animate(EyeRight, OpacityProperty, 0, 260);

        SleepEyesGroup.BeginAnimation(OpacityProperty, null);
        SleepEyesGroup.Opacity = 0;
        SleepEyesGroup.Visibility = Visibility.Visible;
        SleepEyesGroup.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320))
        {
            BeginTime = TimeSpan.FromMilliseconds(140),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        });
        Animate(EyesCanvas, OpacityProperty, 0.9, 320);
        StartSleepZ();
    }

    private void Wake()
    {
        if (!_dozing)
        {
            return;
        }

        _dozing = false;
        StopSleepZ();
        Animate(SleepEyesGroup, OpacityProperty, 0, 140);
        SetEyeShapesOpacity(_happyShown ? 0 : 1);
        var wake = new DoubleAnimation(0.12, 1, TimeSpan.FromMilliseconds(320))
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 }
        };
        EyeLeftScale.BeginAnimation(ScaleTransform.ScaleYProperty, wake);
        EyeRightScale.BeginAnimation(ScaleTransform.ScaleYProperty, wake);
        Animate(EyesCanvas, OpacityProperty, 0, 180);
    }

    private void Blink()
    {
        _blinkTimer.Stop();

        if (_eyesShown && !_dozing && !_happyShown && !_expanded && !_compactMediaVisible)
        {
            RunSingleBlink();

            if (_random.NextDouble() < 0.25)
            {
                _doubleBlinkTimer?.Stop();
                _doubleBlinkTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(175)
                };
                _doubleBlinkTimer.Tick += (_, _) =>
                {
                    _doubleBlinkTimer?.Stop();
                    if (_eyesShown && !_dozing && !_happyShown && !_expanded && !_compactMediaVisible)
                    {
                        RunSingleBlink();
                    }
                };
                _doubleBlinkTimer.Start();
            }
        }

        _blinkTimer.Interval = TimeSpan.FromMilliseconds(_random.Next(2600, 5600));
        _blinkTimer.Start();
    }

    private void RunSingleBlink()
    {
        var blink = new DoubleAnimation(1, 0.08, TimeSpan.FromMilliseconds(65))
        {
            AutoReverse = true
        };
        EyeLeftScale.BeginAnimation(ScaleTransform.ScaleYProperty, blink);
        EyeRightScale.BeginAnimation(ScaleTransform.ScaleYProperty, blink);
    }

    private void OnMediaSnapshot(MediaSnapshot? snapshot)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            var lyricsTrackChanged =
                !string.Equals(_snapshot?.Title, snapshot?.Title, StringComparison.Ordinal) ||
                !string.Equals(_snapshot?.Artist, snapshot?.Artist, StringComparison.Ordinal) ||
                _snapshot?.Duration != snapshot?.Duration;

            var trackChanged = lyricsTrackChanged ||
                               _snapshot?.IsPlaying != snapshot?.IsPlaying;
            var hadTrack = _snapshot is not null;
            _snapshot = snapshot;
            if (trackChanged)
            {
                _lastActivity = DateTime.Now;
            }

            UpdateMediaUI(snapshot);
            UpdateProgress();
            UpdateIdleVisual();

            if (lyricsTrackChanged && snapshot is not null)
            {
                CheerForNewTrack();
                if (hadTrack)
                {
                    AnimateTrackChange();
                }
            }

            if (lyricsTrackChanged && (_lyricsOpen || PillLyricsAllowed))
            {
                _ = _lyrics.LoadAsync(snapshot);
            }
        }));
    }

    private void UpdateMediaUI(MediaSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            TitleText.Text = "Nothing playing";
            ArtistText.Text = "Start something on Spotify, YouTube, or Apple Music";
            ArtBrush.ImageSource = null;
            _lastArtSource = null;
            ArtFallback.Visibility = Visibility.Visible;
            ArtGlyph.Visibility = Visibility.Visible;
            CompactArtBrush.ImageSource = null;
            CompactArtFallback.Visibility = Visibility.Visible;
            CompactArtGlyph.Visibility = Visibility.Visible;
            CompactTitleText.Text = string.Empty;
            Vinyl.Opacity = 0;
            SetVinyl(false);
            Waveform.Seed = 0;
            Waveform.Duration = TimeSpan.Zero;
            PlayGlyph.Text = "\uE768";
            PrevButton.IsEnabled = false;
            PlayButton.IsEnabled = false;
            NextButton.IsEnabled = false;
            FooterSource.Text = string.Empty;
            PlayingDot.Opacity = 0;
            UpdateMediaSessionsUI(_media.Sessions);
            ApplyAccentColor(ArtworkAccent.Fallback);
            UpdateAlbumBackdrop(animate: true);
            UpdateChrome();
            UpdateBreathingGlow();
            UpdateCompactVisual(animate: true);
            return;
        }

        TitleText.Text = snapshot.Title;
        ArtistText.Text = string.IsNullOrWhiteSpace(snapshot.Artist)
            ? (string.IsNullOrWhiteSpace(snapshot.Album) ? "Unknown artist" : snapshot.Album)
            : snapshot.Artist;
        CompactTitleText.Text = snapshot.Title;

        var artChanged = !ReferenceEquals(_lastArtSource, snapshot.Artwork);
        _lastArtSource = snapshot.Artwork;

        if (snapshot.Artwork is not null)
        {
            ArtBrush.ImageSource = snapshot.Artwork;
            ArtFallback.Visibility = Visibility.Collapsed;
            ArtGlyph.Visibility = Visibility.Collapsed;
            CompactArtBrush.ImageSource = snapshot.Artwork;
            CompactArtFallback.Visibility = Visibility.Collapsed;
            CompactArtGlyph.Visibility = Visibility.Collapsed;

            if (artChanged && _expanded)
            {
                AnimateArtReveal();
            }
        }
        else
        {
            ArtBrush.ImageSource = null;
            ArtFallback.Visibility = Visibility.Visible;
            ArtGlyph.Visibility = Visibility.Visible;
            CompactArtBrush.ImageSource = null;
            CompactArtFallback.Visibility = Visibility.Visible;
            CompactArtGlyph.Visibility = Visibility.Visible;
        }

        Vinyl.Opacity = 1;
        SetVinyl(snapshot.IsPlaying);
        Waveform.Seed = StableHash($"{snapshot.Title}|{snapshot.Artist}|{snapshot.Album}");
        Waveform.Duration = snapshot.Duration;
        PlayGlyph.Text = snapshot.IsPlaying ? "\uE769" : "\uE768";
        PrevButton.IsEnabled = true;
        PlayButton.IsEnabled = true;
        NextButton.IsEnabled = true;
        FooterSource.Text = snapshot.SourceApp;
        PlayingDot.Opacity = snapshot.IsPlaying ? 1 : 0;
        UpdateMediaSessionsUI(_media.Sessions);

        ApplyAccentColor(ArtworkAccent.Extract(snapshot.Artwork));
        UpdateAlbumBackdrop(animate: artChanged);
        UpdateChrome();
        UpdateBreathingGlow();
        UpdateCompactVisual(animate: true);
    }

    private void UpdateCompactVisual(bool animate)
    {
        if (!_initialized)
        {
            return;
        }

        var showMedia = _snapshot is not null &&
                        !Minimal &&
                        ResolveActivities().Primary == ActivityKind.Media;
        var token = ++_compactAnimationToken;
        SetClockText();
        UpdateBubble();
        if (!showMedia)
        {
            HidePillLyric();
        }

        CompactMedia.Visibility = Visibility.Visible;
        CompactClock.Visibility = Visibility.Visible;

        if (!animate || showMedia == _compactMediaVisible)
        {
            _compactMediaVisible = showMedia;
            CompactMedia.BeginAnimation(OpacityProperty, null);
            CompactClock.BeginAnimation(OpacityProperty, null);
            CompactMedia.Opacity = showMedia && !_toastVisible ? 1 : 0;
            CompactClock.Opacity = showMedia ? 0 : 1;
            CompactMedia.Visibility = showMedia ? Visibility.Visible : Visibility.Collapsed;
            CompactClock.Visibility = showMedia ? Visibility.Collapsed : Visibility.Visible;
            RecomputePillWidth();
            UpdateEqualizerTimer();
            UpdateIdleVisual();
            return;
        }

        _compactMediaVisible = showMedia;
        var duration = TimeSpan.FromMilliseconds(150);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var fadeIn = showMedia ? CompactMedia : CompactClock;
        var fadeOut = showMedia ? CompactClock : CompactMedia;

        fadeIn.BeginAnimation(
            OpacityProperty,
            new DoubleAnimation(fadeIn.Opacity, 1, duration) { EasingFunction = ease });

        var fadeOutAnimation = new DoubleAnimation(fadeOut.Opacity, 0, duration) { EasingFunction = ease };
        fadeOutAnimation.Completed += (_, _) =>
        {
            if (token != _compactAnimationToken)
            {
                return;
            }

            fadeOut.BeginAnimation(OpacityProperty, null);
            fadeOut.Opacity = 0;
            fadeOut.Visibility = Visibility.Collapsed;
        };
        fadeOut.BeginAnimation(OpacityProperty, fadeOutAnimation);
        MorphSwap(fadeOut, fadeIn);

        RecomputePillWidth();
        UpdateEqualizerTimer();
        UpdateIdleVisual();
    }

    private void UpdateEqualizerTimer()
    {
        if (!_initialized)
        {
            return;
        }

        var shouldRun = _compactMediaVisible &&
                        !_expanded &&
                        IsVisible &&
                        !Minimal &&
                        _snapshot?.IsPlaying == true;

        if (shouldRun)
        {
            if (!_equalizerTimer.IsEnabled)
            {
                _equalizerTimer.Start();
            }

            UpdateVisualizer();
            return;
        }

        _equalizerTimer.Stop();
        FreezeEqualizer();
        HidePillLyric();
        UpdateVisualizer();
    }

    private void FreezeEqualizer()
    {
        RestDancingMascot();
        for (var i = 0; i < _eqBars.Length; i++)
        {
            _eqBars[i].BeginAnimation(ScaleTransform.ScaleYProperty, null);
            _eqBars[i].ScaleY = 0.3;
            _eqLevels[i] = 0.3;
        }
    }

    private void TickEqualizer()
    {
        if (!_compactMediaVisible || _snapshot?.IsPlaying != true)
        {
            _equalizerTimer.Stop();
            FreezeEqualizer();
            return;
        }

        UpdatePillLyric();

        var live = ReadVisualizer();
        for (var i = 0; i < _eqBars.Length; i++)
        {
            if (live)
            {
                _eqTargets[i] = 0.22 + 0.78 * _vizBands[i];
            }
            else if (_random.NextDouble() < 0.2)
            {
                _eqTargets[i] = 0.3 + _random.NextDouble() * 0.7;
            }

            _eqLevels[i] += (_eqTargets[i] - _eqLevels[i]) * (live ? 0.75 : 0.55);
            _eqBars[i].ScaleY = _eqLevels[i];
        }

        TickDancingMascot();
    }

    private void AnimateArtReveal()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(240);
        ArtBorder.BeginAnimation(OpacityProperty, new DoubleAnimation(0.55, 1, duration) { EasingFunction = ease });
        ArtScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.95, 1, duration) { EasingFunction = ease });
        ArtScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.95, 1, duration) { EasingFunction = ease });
    }

    private void SetVinyl(bool playing)
    {
        if (_snapshot is null)
        {
            _vinylRunning = false;
            VinylRotate.BeginAnimation(RotateTransform.AngleProperty, null);
            VinylRotate.Angle = 0;
            Vinyl.Opacity = 0;
            UpdateVinylSlide(animate: false);
            return;
        }

        if (playing && !_vinylRunning)
        {
            _vinylRunning = true;
            var from = VinylRotate.Angle % 360;
            VinylRotate.BeginAnimation(
                RotateTransform.AngleProperty,
                new DoubleAnimation(from, from + 360, TimeSpan.FromSeconds(7.5))
                {
                    RepeatBehavior = RepeatBehavior.Forever
                });
        }
        else if (!playing && _vinylRunning)
        {
            _vinylRunning = false;
            var angle = VinylRotate.Angle % 360;
            VinylRotate.BeginAnimation(RotateTransform.AngleProperty, null);
            VinylRotate.Angle = angle;
        }

        UpdateVinylSlide(animate: _expanded);
    }

    private void UpdateVinylSlide(bool animate)
    {
        var shouldSlide = _snapshot is not null && _snapshot.IsPlaying && !_lyricsOpen;
        var targetX = shouldSlide ? 24.0 : 0.0;
        var targetSpacer = shouldSlide ? 36.0 : 16.0;

        if (!animate)
        {
            _vinylSlidOut = shouldSlide;
            VinylSlide.BeginAnimation(TranslateTransform.XProperty, null);
            VinylSpacer.BeginAnimation(WidthProperty, null);
            VinylSlide.X = targetX;
            VinylSpacer.Width = targetSpacer;
            return;
        }

        if (shouldSlide == _vinylSlidOut)
        {
            return;
        }

        _vinylSlidOut = shouldSlide;
        var duration = TimeSpan.FromMilliseconds(300);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        VinylSlide.BeginAnimation(
            TranslateTransform.XProperty,
            new DoubleAnimation(VinylSlide.X, targetX, duration) { EasingFunction = ease });
        VinylSpacer.BeginAnimation(
            WidthProperty,
            new DoubleAnimation(VinylSpacer.Width, targetSpacer, duration) { EasingFunction = ease });
    }

    private void OnAccentBrushChanged(object? sender, EventArgs e)
    {
        Waveform.InvalidateVisual();
    }

    private void ApplyAccentColor(Color color)
    {
        if (_accentApplied && color == _accentColor)
        {
            return;
        }

        var animate = _accentApplied;
        _accentApplied = true;
        _accentColor = color;

        PlayButton.Background = _accentBrush;
        // Dark glyph on light accents, white glyph on deep ones, so play/pause always reads.
        PlayButton.Foreground = ArtworkAccent.IsLight(color) ? PlayGlyphBrush : PlayGlyphLightBrush;
        VinylLabel.Fill = _accentBrush;
        Waveform.PlayedBrush = _accentBrush;
        CompactEqBar1.Background = _accentBrush;
        CompactEqBar2.Background = _accentBrush;
        CompactEqBar3.Background = _accentBrush;
        CompactEqBar4.Background = _accentBrush;
        CompactEqBar5.Background = _accentBrush;
        ApplyAccentEverywhere(color, animate);

        if (!animate)
        {
            _accentBrush.BeginAnimation(SolidColorBrush.ColorProperty, null);
            _accentBrush.Color = color;
            SetShadowColor(PlayButton.Effect as DropShadowEffect, color, false);
            SetShadowColor(ArtShadow, color, false);
            SetGlowStops(color, false);
            UpdateAlbumWashBrush(color, false);
            return;
        }

        var duration = TimeSpan.FromMilliseconds(380);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        _accentBrush.BeginAnimation(
            SolidColorBrush.ColorProperty,
            new ColorAnimation(color, duration) { EasingFunction = ease });
        SetShadowColor(PlayButton.Effect as DropShadowEffect, color, true);
        SetShadowColor(ArtShadow, color, true);
        SetGlowStops(color, true);
        UpdateAlbumWashBrush(color, true);
    }

    private void UpdateAlbumWashBrush(Color color, bool animate)
    {
        var useLiveBlur = _hasNativeBackdropBlur && _settings.Current.GlassBlurStrength > 0;
        var top = Color.FromArgb(
            useLiveBlur ? (byte)0x8A : (byte)0xDC,
            BlendChannel(0x16, color.R, 0.30),
            BlendChannel(0x16, color.G, 0.30),
            BlendChannel(0x20, color.B, 0.30));
        var bottom = Color.FromArgb(
            useLiveBlur ? (byte)0xA6 : (byte)0xEE,
            BlendChannel(0x09, color.R, 0.16),
            BlendChannel(0x09, color.G, 0.16),
            BlendChannel(0x10, color.B, 0.16));

        AnimateStop(_washStop0, top, animate);
        AnimateStop(_washStop1, bottom, animate);
    }

    private static byte BlendChannel(byte baseValue, byte accentValue, double amount) =>
        (byte)Math.Clamp(baseValue * (1 - amount) + accentValue * amount, 0, 255);

    private static void SetShadowColor(DropShadowEffect? shadow, Color color, bool animate)
    {
        if (shadow is null)
        {
            return;
        }

        if (!animate)
        {
            shadow.BeginAnimation(DropShadowEffect.ColorProperty, null);
            shadow.Color = color;
            return;
        }

        shadow.BeginAnimation(
            DropShadowEffect.ColorProperty,
            new ColorAnimation(color, TimeSpan.FromMilliseconds(380))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
    }

    private void SetGlowStops(Color color, bool animate)
    {
        AnimateStop(ArtGlowStop0, Color.FromArgb(84, color.R, color.G, color.B), animate);
        AnimateStop(ArtGlowStop1, Color.FromArgb(27, color.R, color.G, color.B), animate);
        AnimateStop(ArtGlowStop2, Color.FromArgb(0, color.R, color.G, color.B), animate);

        AnimateStop(AmbientGlowStop0, Color.FromArgb(98, color.R, color.G, color.B), animate);
        AnimateStop(AmbientGlowStop1, Color.FromArgb(31, color.R, color.G, color.B), animate);
        AnimateStop(AmbientGlowStop2, Color.FromArgb(0, color.R, color.G, color.B), animate);

        AnimateStop(LyricsGlowStop0, Color.FromArgb(38, color.R, color.G, color.B), animate);
        AnimateStop(LyricsGlowStop1, Color.FromArgb(14, color.R, color.G, color.B), animate);
        AnimateStop(LyricsGlowStop2, Color.FromArgb(0, color.R, color.G, color.B), animate);
    }

    private static void AnimateStop(GradientStop stop, Color color, bool animate)
    {
        if (!animate)
        {
            stop.BeginAnimation(GradientStop.ColorProperty, null);
            stop.Color = color;
            return;
        }

        stop.BeginAnimation(
            GradientStop.ColorProperty,
            new ColorAnimation(color, TimeSpan.FromMilliseconds(380))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
    }

    private void UpdateBreathingGlow()
    {
        var shouldBreathe = _initialized && _expanded && IsVisible && _snapshot?.IsPlaying == true;
        if (shouldBreathe == _glowBreathing)
        {
            return;
        }

        if (shouldBreathe)
        {
            _glowBreathing = true;
            var artBreath = new DoubleAnimation(0.96, 1.08, TimeSpan.FromSeconds(4.2))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            var ambientBreath = new DoubleAnimation(0.97, 1.05, TimeSpan.FromSeconds(5.0))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            ArtGlowScale.BeginAnimation(ScaleTransform.ScaleXProperty, artBreath);
            ArtGlowScale.BeginAnimation(ScaleTransform.ScaleYProperty, artBreath);
            AmbientGlowScale.BeginAnimation(ScaleTransform.ScaleXProperty, ambientBreath);
            AmbientGlowScale.BeginAnimation(ScaleTransform.ScaleYProperty, ambientBreath);
        }
        else
        {
            StopBreathingGlow();
        }
    }

    private void StopBreathingGlow()
    {
        _glowBreathing = false;
        ArtGlowScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        ArtGlowScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        AmbientGlowScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        AmbientGlowScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        ArtGlowScale.ScaleX = 1;
        ArtGlowScale.ScaleY = 1;
        AmbientGlowScale.ScaleX = 1;
        AmbientGlowScale.ScaleY = 1;
    }

    private static int StableHash(string value)
    {
        unchecked
        {
            var hash = (int)2166136261;
            foreach (var c in value)
            {
                hash ^= c;
                hash *= 16777619;
            }

            return hash;
        }
    }

    private void UpdateProgress()
    {
        if (!_expanded)
        {
            return;
        }

        if (_snapshot is null)
        {
            Waveform.Progress = 0;
            Waveform.Seed = 0;
            FooterText.Text = string.Empty;
            return;
        }

        var duration = _snapshot.Duration;
        var position = _media.EstimatedPosition;
        var ratio = duration.TotalMilliseconds > 0
            ? Math.Clamp(position.TotalMilliseconds / duration.TotalMilliseconds, 0, 1)
            : 0;

        if (!Waveform.IsScrubbing)
        {
            Waveform.Progress = ratio;
        }

        FooterText.Text = duration > TimeSpan.Zero
            ? $"{FormatTime(position)} / {FormatTime(duration)}"
            : string.Empty;
    }

    private static string FormatTime(TimeSpan value)
    {
        if (value < TimeSpan.Zero)
        {
            value = TimeSpan.Zero;
        }

        return value.TotalHours >= 1
            ? value.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)
            : value.ToString(@"m\:ss", CultureInfo.InvariantCulture);
    }

    private void OnWaveformSeek(object sender, double ratio)
    {
        if (_snapshot is null || _snapshot.Duration <= TimeSpan.Zero)
        {
            return;
        }

        _lastActivity = DateTime.Now;
        _ = _media.SeekAsync(TimeSpan.FromTicks((long)(_snapshot.Duration.Ticks * ratio)));
    }

    private void OnPlayPauseClick(object sender, RoutedEventArgs e)
    {
        _lastActivity = DateTime.Now;
        _ = _media.TogglePlayPauseAsync();
    }

    private void OnPreviousClick(object sender, RoutedEventArgs e)
    {
        _lastActivity = DateTime.Now;
        NoteSkip(forward: false);
        _ = _media.PreviousAsync();
    }

    private void OnNextClick(object sender, RoutedEventArgs e)
    {
        _lastActivity = DateTime.Now;
        NoteSkip(forward: true);
        _ = _media.NextAsync();
    }

    private void OnVolumeChanged(int volume, bool muted)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            UpdateAudioWidget();

            if (!_settings.Current.VolumeToast)
            {
                return;
            }

            ShowToast(
                muted ? "\uE74F" : "\uE767",
                muted ? "Muted" : $"Volume {volume}%",
                muted ? 0 : volume / 100.0);
            _lastActivity = DateTime.Now;
        }));
    }

    private void OnAudioDevicesChanged()
    {
        _visualizer.Restart();
        Dispatcher.BeginInvoke(new Action(() =>
        {
            UpdateAudioWidget();
            if (_activePicker == PickerKind.AudioOutput)
            {
                RenderQuickPicker();
            }
        }));
    }

    private void UpdateAudioWidget()
    {
        if (!_initialized)
        {
            return;
        }

        AudioOutputButton.Visibility = HeaderVisibility("audio", _audio.IsAvailable);
        if (!_audio.IsAvailable)
        {
            return;
        }

        AudioOutputGlyph.Text = _audio.IsMuted
            ? "\uE74F"
            : _audio.Volume == 0
                ? "\uE992"
                : "\uE767";
        AudioOutputButton.Foreground = _audio.IsMuted
            ? MutedAudioBrush
            : (Brush)FindResource("TextSecondary");

        var deviceName = string.IsNullOrWhiteSpace(_audio.CurrentDeviceName)
            ? "Audio output"
            : _audio.CurrentDeviceName;
        var level = _audio.IsMuted ? "Muted" : $"{_audio.Volume}%";
        AudioOutputButton.ToolTip = $"{deviceName} \u00B7 {level}\nClick to switch output \u00B7 Right-click to mute";
    }

    public bool TryHandleVolumeScroll(Point screenPoint, int wheelDelta)
    {
        if (!_initialized ||
            !IsVisible ||
            wheelDelta == 0 ||
            !_settings.Current.ScrollVolumeEnabled ||
            !_audio.IsAvailable)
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

            if (_expanded)
            {
                if (_activePicker != PickerKind.None && IsPointInsideElement(screenPoint, QuickPickerOverlay))
                {
                    return false;
                }

                if (_mode == PanelMode.Music && _lyricsOpen && IsPointInsideElement(screenPoint, LyricsPane))
                {
                    return false;
                }

                if (_mode == PanelMode.Shelf && _shelfView.Count > 3 && IsPointInsideElement(screenPoint, ShelfHost))
                {
                    return false;
                }

                if (_mode == PanelMode.Inbox && IsPointInsideElement(screenPoint, InboxHost))
                {
                    return false;
                }
            }

            var step = Math.Clamp(_settings.Current.ScrollVolumeStep, 1, 10);
            var notches = Math.Sign(wheelDelta) * Math.Max(1, Math.Abs(wheelDelta) / 120);
            if (_audio.AdjustVolume(notches * step))
            {
                _lastActivity = DateTime.Now;
                return true;
            }
        }
        catch
        {
            // Ignore transient visual-tree coordinate errors.
        }

        return false;
    }

    private static bool IsPointInsideElement(Point screenPoint, FrameworkElement element)
    {
        if (element.Visibility != Visibility.Visible || element.ActualWidth <= 0 || element.ActualHeight <= 0)
        {
            return false;
        }

        try
        {
            var pt = element.PointFromScreen(screenPoint);
            return pt.X >= 0 && pt.Y >= 0 && pt.X <= element.ActualWidth && pt.Y <= element.ActualHeight;
        }
        catch
        {
            return false;
        }
    }

    private void OnAudioOutputClick(object sender, RoutedEventArgs e)
    {
        _lastActivity = DateTime.Now;
        if (_activePicker == PickerKind.AudioOutput)
        {
            CloseQuickPicker();
        }
        else
        {
            OpenQuickPicker(PickerKind.AudioOutput);
        }
    }

    private void OnAudioOutputMuteClick(object sender, MouseButtonEventArgs e)
    {
        _lastActivity = DateTime.Now;
        _audio.ToggleMute();
        e.Handled = true;
    }

    private void OnAudioOutputMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle)
        {
            _lastActivity = DateTime.Now;
            _audio.ToggleMute();
            e.Handled = true;
        }
    }

    private void OnMediaSessionsChanged(IReadOnlyList<MediaSessionInfo> sessions)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            UpdateMediaSessionsUI(sessions);
            if (_activePicker == PickerKind.MediaSessions)
            {
                RenderQuickPicker();
            }
        }));
    }

    private void UpdateMediaSessionsUI(IReadOnlyList<MediaSessionInfo> sessions)
    {
        if (!_initialized)
        {
            return;
        }

        var count = sessions.Count;
        MediaSourceButton.Visibility = count > 0 || _snapshot is not null
            ? Visibility.Visible
            : Visibility.Collapsed;

        if (count > 1)
        {
            MediaSessionCountText.Text = $"({count}) \u25BE";
            MediaSessionCountText.Visibility = Visibility.Visible;
            MediaSourceButton.ToolTip = $"Switch media session ({count} active)";
        }
        else
        {
            MediaSessionCountText.Visibility = Visibility.Collapsed;
            MediaSourceButton.ToolTip = count == 1
                ? "Active media session"
                : "No active media sessions";
        }
    }

    private void OnMediaSourceClick(object sender, RoutedEventArgs e)
    {
        if (_media.Sessions.Count == 0)
        {
            return;
        }

        _lastActivity = DateTime.Now;
        if (_activePicker == PickerKind.MediaSessions)
        {
            CloseQuickPicker();
        }
        else
        {
            OpenQuickPicker(PickerKind.MediaSessions);
        }
    }

    private void OpenQuickPicker(PickerKind kind)
    {
        _activePicker = kind;
        QuickPickerTitle.Text = kind switch
        {
            PickerKind.AudioOutput => "SOUND",
            PickerKind.QuickToggles => "QUICK TOGGLES",
            PickerKind.Share => "SHARE THIS SONG",
            _ => "MEDIA SESSIONS"
        };
        RenderQuickPicker();
        QuickPickerOverlay.Visibility = Visibility.Visible;
        QuickPickerScroll.ScrollToTop();
    }

    private void CloseQuickPicker()
    {
        _mixerTimer?.Stop();
        _activePicker = PickerKind.None;
        QuickPickerOverlay.Visibility = Visibility.Collapsed;
        QuickPickerList.Children.Clear();
    }

    private void RenderQuickPicker()
    {
        QuickPickerList.Children.Clear();

        if (_activePicker == PickerKind.AudioOutput)
        {
            var devices = _audio.GetOutputDevices();
            QuickPickerEmpty.Text = "No audio output devices found";
            QuickPickerEmpty.Visibility = devices.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            // App volumes first (used most), then output devices.
            QuickPickerEmpty.Visibility = Visibility.Collapsed;
            RenderMixerSection();
            QuickPickerList.Children.Add(new TextBlock
            {
                Text = "OUTPUT",
                FontFamily = _uiFont,
                FontSize = 9,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("TextSecondary"),
                Margin = new Thickness(4, 10, 0, 4)
            });

            foreach (var device in devices)
            {
                QuickPickerList.Children.Add(CreateAudioDeviceRow(device));
            }
        }
        else if (_activePicker == PickerKind.Share)
        {
            RenderSharePicker();
        }
        else if (_activePicker == PickerKind.QuickToggles)
        {
            QuickPickerEmpty.Visibility = Visibility.Collapsed;
            QuickPickerList.Children.Add(CreateQuickToggleGrid());
        }
        else if (_activePicker == PickerKind.MediaSessions)
        {
            var sessions = _media.Sessions;
            QuickPickerEmpty.Text = "No active media sessions";
            QuickPickerEmpty.Visibility = sessions.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            foreach (var session in sessions)
            {
                QuickPickerList.Children.Add(CreateMediaSessionRow(session));
            }
        }
    }

    private Button CreateAudioDeviceRow(AudioOutputDevice device)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var glyph = device.Name.Contains("headphone", StringComparison.OrdinalIgnoreCase) ||
                    device.Name.Contains("headset", StringComparison.OrdinalIgnoreCase) ||
                    device.Name.Contains("earbud", StringComparison.OrdinalIgnoreCase) ||
                    device.Name.Contains("airpod", StringComparison.OrdinalIgnoreCase) ||
                    device.Name.Contains("buds", StringComparison.OrdinalIgnoreCase)
            ? "\uE7F6"
            : "\uE767";

        var icon = new TextBlock
        {
            Text = glyph,
            FontFamily = _glyphFont,
            FontSize = 11.5,
            Foreground = device.IsDefault ? GreenBrush : (Brush)FindResource("TextSecondary"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        Grid.SetColumn(icon, 0);
        grid.Children.Add(icon);

        var name = new TextBlock
        {
            Text = device.Name,
            FontFamily = _uiFont,
            FontSize = 11,
            FontWeight = device.IsDefault ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = (Brush)FindResource("TextPrimary"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = device.Name
        };
        Grid.SetColumn(name, 1);
        grid.Children.Add(name);

        if (device.IsDefault)
        {
            var check = new TextBlock
            {
                Text = "\uE73E",
                FontFamily = _glyphFont,
                FontSize = 10.5,
                Foreground = GreenBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0)
            };
            Grid.SetColumn(check, 2);
            grid.Children.Add(check);
        }

        var button = new Button
        {
            Style = (Style)FindResource("PickerItemButton"),
            Background = device.IsDefault ? PickerActiveBg : Brushes.Transparent,
            Margin = new Thickness(0, 0, 0, 3),
            Content = grid
        };
        button.Click += (_, _) =>
        {
            CloseQuickPicker();
            if (device.IsDefault)
            {
                return;
            }

            if (_audio.SetDefaultOutputDevice(device.Id))
            {
                ShowToast("\uE767", device.Name, null, 2000);
            }
            else
            {
                ShowToast("\uE767", "Could not switch output", null, 2000);
            }
        };

        return button;
    }

    private Button CreateMediaSessionRow(MediaSessionInfo session)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var dot = new System.Windows.Shapes.Ellipse
        {
            Width = 6,
            Height = 6,
            Fill = session.IsPlaying ? GreenBrush : (Brush)FindResource("TextTertiary"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        Grid.SetColumn(dot, 0);
        grid.Children.Add(dot);

        var textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        textStack.Children.Add(new TextBlock
        {
            Text = session.Title,
            FontFamily = _uiFont,
            FontSize = 11,
            FontWeight = session.IsSelected ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = (Brush)FindResource("TextPrimary"),
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        var subtitle = string.IsNullOrWhiteSpace(session.Artist)
            ? session.SourceApp
            : $"{session.SourceApp} \u00B7 {session.Artist}";
        textStack.Children.Add(new TextBlock
        {
            Text = subtitle,
            FontFamily = _uiFont,
            FontSize = 9.5,
            Foreground = (Brush)FindResource("TextSecondary"),
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        Grid.SetColumn(textStack, 1);
        grid.Children.Add(textStack);

        if (session.IsSelected)
        {
            var check = new TextBlock
            {
                Text = "\uE73E",
                FontFamily = _glyphFont,
                FontSize = 10.5,
                Foreground = GreenBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0)
            };
            Grid.SetColumn(check, 2);
            grid.Children.Add(check);
        }

        var button = new Button
        {
            Style = (Style)FindResource("PickerItemButton"),
            Background = session.IsSelected ? PickerActiveBg : Brushes.Transparent,
            Margin = new Thickness(0, 0, 0, 3),
            Content = grid
        };
        button.Click += (_, _) =>
        {
            CloseQuickPicker();
            _ = _media.SelectSessionAsync(session.SessionKey);
            ShowToast("\uE8D6", $"Switched to {session.SourceApp}", null, 1800);
        };

        return button;
    }

    private void OnQuickPickerBackdropClick(object sender, MouseButtonEventArgs e)
    {
        CloseQuickPicker();
        e.Handled = true;
    }

    private void OnQuickPickerCloseClick(object sender, RoutedEventArgs e)
    {
        CloseQuickPicker();
    }

    private void OnBrightnessChanged(int brightness)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!_settings.Current.BrightnessToast)
            {
                return;
            }

            ShowToast("\uE706", $"Brightness {brightness}%", brightness / 100.0);
            _lastActivity = DateTime.Now;
        }));
    }

    private void OnBatteryChanged(int percent, bool charging)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            UpdateBattery(percent, charging);
            UpdateMascotTiredState();
            CheckLowBattery(percent, charging);
            if (charging && !_wasCharging)
            {
                TriggerMascotHappy(5);
                ShowChargingToast(percent);
            }

            _wasCharging = charging;
        }));
    }

    private void UpdateBattery(int percent, bool charging)
    {
        var hasBattery = _battery.HasBattery;
        BatteryWidget.Visibility = HeaderVisibility("battery", hasBattery);
        BatteryText.Visibility = BatteryWidget.Visibility;

        BatteryText.Text = $"{percent}%";
        BatteryFill.Width = 20 * Math.Clamp(percent, 0, 100) / 100.0;
        BatteryFill.Background = charging
            ? GreenBrush
            : percent <= 20
                ? OrangeBrush
                : WhiteBrush;
    }

    private void OnNetworkChanged(bool connected)
    {
        Dispatcher.BeginInvoke(new Action(() => UpdateNetwork(connected)));
    }

    private void UpdateNetwork(bool connected)
    {
        WifiGlyph.Opacity = connected ? 1 : 0.25;
    }

    private void ShowToast(
        string? glyph,
        string label,
        double? ratio,
        int durationMs = 1700,
        Action? onClick = null,
        bool drop = false,
        Color? swatch = null)
    {
        if (_peekActive)
        {
            return;
        }

        var wasVisible = _toastVisible && ToastBorder.Visibility == Visibility.Visible;
        var trackWasVisible = wasVisible && ToastTrack.Visibility == Visibility.Visible;

        _toastToken++;
        _toastVisible = true;
        _eyesShown = false;
        ClearDoze();
        SetHappyVisual(false);
        ClockText.BeginAnimation(OpacityProperty, null);
        EyesCanvas.BeginAnimation(OpacityProperty, null);
        ClockText.Opacity = 0;
        EyesCanvas.Opacity = 0;

        if (_compactMediaVisible && !wasVisible)
        {
            Animate(CompactMedia, OpacityProperty, 0, 120);
        }

        if (!_expanded && Minimal && !_minimalToastExpanded)
        {
            _minimalToastExpanded = true;
            _targetWidth = 300;
            _targetHeight = 38;
            UpdateShape();
            SetSpringProfile(cameraBounce: false);
            StartSpring();
        }

        ToastGlyph.Text = glyph ?? string.Empty;
        ToastGlyph.Visibility = drop || swatch is not null ? Visibility.Collapsed : Visibility.Visible;
        ResetChargingToast();
        ToastDrop.Visibility = drop ? Visibility.Visible : Visibility.Collapsed;
        ToastSwatch.Visibility = swatch is not null ? Visibility.Visible : Visibility.Collapsed;
        if (swatch is Color swatchColor)
        {
            ToastSwatch.Fill = new SolidColorBrush(swatchColor);
        }
        ToastLabel.Text = label;

        if (ratio is double value)
        {
            var targetWidth = 50 * Math.Clamp(value, 0, 1);
            ToastTrack.Visibility = Visibility.Visible;
            if (trackWasVisible)
            {
                ToastFill.BeginAnimation(
                    WidthProperty,
                    new DoubleAnimation(ToastFill.Width, targetWidth, TimeSpan.FromMilliseconds(75))
                    {
                        EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                    });
            }
            else
            {
                ToastFill.BeginAnimation(WidthProperty, null);
                ToastFill.Width = targetWidth;
            }
        }
        else
        {
            ToastFill.BeginAnimation(WidthProperty, null);
            ToastTrack.Visibility = Visibility.Collapsed;
        }

        _toastClick = onClick;
        ToastBorder.IsHitTestVisible = onClick is not null;
        ToastBorder.Cursor = onClick is not null ? Cursors.Hand : Cursors.Arrow;
        ToastBorder.Visibility = Visibility.Visible;
        RecomputePillWidth();

        if (!wasVisible)
        {
            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            ToastBorder.BeginAnimation(OpacityProperty, fade);
        }
        else
        {
            // Keep an already-visible toast steady without dipping back to 0 opacity.
            var currentOpacity = ToastBorder.Opacity;
            if (currentOpacity >= 0.96)
            {
                ToastBorder.BeginAnimation(OpacityProperty, null);
                ToastBorder.Opacity = 1;
            }
            else
            {
                var restore = new DoubleAnimation(currentOpacity, 1, TimeSpan.FromMilliseconds(90))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                ToastBorder.BeginAnimation(OpacityProperty, restore);
            }
        }

        _toastTimer.Stop();
        _toastTimer.Interval = TimeSpan.FromMilliseconds(durationMs);
        _toastTimer.Start();
    }

    private void OnToastMouseDown(object sender, MouseButtonEventArgs e)
    {
        var action = _toastClick;
        if (action is null)
        {
            return;
        }

        _toastClick = null;
        e.Handled = true;
        action();
    }

    private void HideToast()
    {
        _toastClick = null;
        ToastBorder.IsHitTestVisible = false;
        ToastBorder.Cursor = Cursors.Arrow;

        var token = ++_toastToken;
        var fade = new DoubleAnimation(ToastBorder.Opacity, 0, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        fade.Completed += (_, _) =>
        {
            if (token != _toastToken)
            {
                return;
            }

            ToastBorder.Visibility = Visibility.Collapsed;
            ToastBorder.BeginAnimation(OpacityProperty, null);
            ToastBorder.Opacity = 0;
            ToastFill.BeginAnimation(WidthProperty, null);
            _toastVisible = false;

            if (_minimalToastExpanded && !_expanded && Minimal)
            {
                _minimalToastExpanded = false;
                _targetWidth = _collapsedWidth;
                _targetHeight = _collapsedHeight;
                UpdateShape();
                SetSpringProfile(cameraBounce: false);
                StartSpring();
            }

            UpdateCompactVisual(animate: false);
            UpdateIdleVisual();
        };
        ToastBorder.BeginAnimation(OpacityProperty, fade);
    }

    private static void Animate(UIElement element, DependencyProperty property, double to, int milliseconds)
    {
        var animation = new DoubleAnimation(to, TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        element.BeginAnimation(property, animation);
    }
}

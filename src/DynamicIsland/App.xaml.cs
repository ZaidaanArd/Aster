using System.Threading;
using System.Windows;
using DynamicIsland.Services;

namespace DynamicIsland;

public partial class App : Application
{
    private Mutex? _mutex;
    private bool _ownsMutex;
    private SettingsService? _settings;
    private MediaService? _media;
    private AudioService? _audio;
    private BrightnessService? _brightness;
    private BatteryService? _battery;
    private NetworkService? _network;
    private FullscreenWatcher? _fullscreen;
    private FocusService? _focus;
    private LyricsService? _lyrics;
    private WaterService? _water;
    private CameraService? _camera;
    private NotificationService? _notifications;
    private PrivacyService? _privacy;
    private BluetoothService? _bluetooth;
    private ScreenshotService? _screenshots;
    private ClipboardService? _clipboard;
    private TimerService? _timers;
    private PrayerTimesService? _prayers;
    private WeatherService? _weather;
    private AudioVisualizerService? _visualizer;
    private TrayService? _tray;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _mutex = new Mutex(true, "Aster.SingleInstance", out var createdNew);
        _ownsMutex = createdNew;
        if (!createdNew)
        {
            Shutdown();
            return;
        }

        _settings = new SettingsService();
        StartupService.Migrate();
        _settings.Current.StartWithWindows = StartupService.IsEnabled();

        _media = new MediaService();
        _audio = new AudioService();
        _brightness = new BrightnessService();
        _brightness.Start();
        _battery = new BatteryService();
        _network = new NetworkService();
        _fullscreen = new FullscreenWatcher();
        _focus = new FocusService(_settings);
        _lyrics = new LyricsService(_settings);
        _water = new WaterService(_settings);
        _camera = new CameraService();
        _notifications = new NotificationService();
        _privacy = new PrivacyService();
        _bluetooth = new BluetoothService();
        _screenshots = new ScreenshotService();
        _clipboard = new ClipboardService(_settings);
        _timers = new TimerService();
        _prayers = new PrayerTimesService(_settings);
        _weather = new WeatherService(_settings);
        _visualizer = new AudioVisualizerService();
        // Compute prayer times before the island loads so the header shows them immediately.
        _prayers.Start();
        _weather.Start();

        var window = new MainWindow(
            _settings,
            _media,
            _audio,
            _brightness,
            _battery,
            _network,
            _fullscreen,
            _focus,
            _lyrics,
            _water,
            _camera,
            _notifications,
            _privacy,
            _bluetooth,
            _screenshots,
            _clipboard,
            _timers,
            _prayers,
            _weather,
            _visualizer);
        MainWindow = window;
        window.Show();

        _notifications.Start();
        _privacy.Start();
        _bluetooth.Start();
        _screenshots.Start();

        _tray = new TrayService(window, _settings, () => Shutdown());

        await _media.InitializeAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _media?.Dispose();
        _audio?.Dispose();
        _brightness?.Dispose();
        _battery?.Dispose();
        _network?.Dispose();
        _fullscreen?.Dispose();
        _focus?.Dispose();
        _lyrics?.Dispose();
        _water?.Dispose();
        _camera?.Dispose();
        _notifications?.Dispose();
        _privacy?.Dispose();
        _bluetooth?.Dispose();
        _screenshots?.Dispose();
        _timers?.Dispose();
        _prayers?.Dispose();
        _weather?.Dispose();
        _visualizer?.Dispose();

        if (_ownsMutex)
        {
            try
            {
                _mutex?.ReleaseMutex();
            }
            catch
            {
                // Ignore.
            }
        }

        _mutex?.Dispose();
        base.OnExit(e);
    }
}

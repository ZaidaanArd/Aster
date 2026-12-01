using System.Diagnostics;
using System.Management;

namespace DynamicIsland.Services;

public sealed class BrightnessService : IDisposable
{
    private ManagementEventWatcher? _watcher;
    private System.Threading.Timer? _fallbackTimer;
    private int _lastValue = -1;
    private int _polling;
    private bool _disposed;

    public bool IsSupported { get; private set; }
    public int Brightness { get; private set; }
    public event Action<int>? BrightnessChanged;

    public void Start()
    {
        if (!TryRead(out var value))
        {
            IsSupported = false;
            return;
        }

        IsSupported = true;
        Brightness = value;
        _lastValue = value;

        if (!TryStartEventWatcher())
        {
            // Fallback polling only if WMI brightness events are unsupported on this driver.
            _fallbackTimer = new System.Threading.Timer(_ => Poll(), null, 1200, 1200);
        }
    }

    private bool TryStartEventWatcher()
    {
        try
        {
            var scope = new ManagementScope(@"\\.\root\WMI");
            var query = new WqlEventQuery("SELECT * FROM WmiMonitorBrightnessEvent");
            var watcher = new ManagementEventWatcher(scope, query);
            watcher.EventArrived += OnBrightnessEventArrived;
            watcher.Start();
            _watcher = watcher;
            return true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Brightness WMI event watcher unavailable, falling back to polling: {ex.Message}");
            return false;
        }
    }

    private void OnBrightnessEventArrived(object sender, EventArrivedEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            var raw = e.NewEvent?.Properties["Brightness"]?.Value;
            if (raw is null)
            {
                return;
            }

            var value = Convert.ToInt32(raw);
            if (value is < 0 or > 100)
            {
                return;
            }

            NotifyValue(value);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Brightness event parse failed: {ex.Message}");
        }
    }

    private void Poll()
    {
        if (_disposed || Interlocked.Exchange(ref _polling, 1) == 1)
        {
            return;
        }

        try
        {
            if (TryRead(out var value))
            {
                NotifyValue(value);
            }
        }
        finally
        {
            Interlocked.Exchange(ref _polling, 0);
        }
    }

    private void NotifyValue(int value)
    {
        var previous = Interlocked.Exchange(ref _lastValue, value);
        if (value == previous)
        {
            return;
        }

        Brightness = value;
        BrightnessChanged?.Invoke(value);
    }

    private static bool TryRead(out int value)
    {
        value = 0;
        try
        {
            using var searcher = new ManagementObjectSearcher(
                "root\\WMI",
                "SELECT CurrentBrightness FROM WmiMonitorBrightness");
            using var results = searcher.Get();
            foreach (ManagementBaseObject item in results)
            {
                using var managementObject = (ManagementObject)item;
                var raw = managementObject["CurrentBrightness"];
                if (raw is null)
                {
                    continue;
                }

                value = Convert.ToInt32(raw);
                return value is >= 0 and <= 100;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Brightness read failed: {ex.Message}");
        }

        return false;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _fallbackTimer?.Dispose();
        _fallbackTimer = null;

        var watcher = _watcher;
        _watcher = null;
        if (watcher is not null)
        {
            try
            {
                watcher.EventArrived -= OnBrightnessEventArrived;
                watcher.Stop();
                watcher.Dispose();
            }
            catch
            {
                // Ignore WMI teardown errors.
            }
        }
    }
}

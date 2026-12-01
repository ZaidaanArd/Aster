using Microsoft.Win32;

namespace DynamicIsland.Services;

public sealed record PrivacyApp(string Key, string Name);

public sealed record PrivacyUsage(IReadOnlyList<PrivacyApp> CameraApps, IReadOnlyList<PrivacyApp> MicApps)
{
    public static readonly PrivacyUsage None = new(Array.Empty<PrivacyApp>(), Array.Empty<PrivacyApp>());

    public bool CameraInUse => CameraApps.Count > 0;
    public bool MicInUse => MicApps.Count > 0;
}

/// <summary>
/// Detects which apps are currently using the camera or microphone by reading the
/// Windows capability consent store (the same data behind the taskbar privacy icon).
/// An app is "in use" while LastUsedTimeStart is set and LastUsedTimeStop is 0.
/// Aster itself (Camera tab) is excluded.
/// </summary>
public sealed class PrivacyService : IDisposable
{
    private const string ConsentStore = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore";
    private const int PollIntervalMs = 1500;

    private readonly string? _ownKey;
    private Timer? _timer;
    private string _signature = string.Empty;
    private int _busy;
    private bool _disposed;

    public event Action<PrivacyUsage>? Changed;

    public PrivacyUsage Current { get; private set; } = PrivacyUsage.None;

    public PrivacyService()
    {
        var own = Environment.ProcessPath;
        _ownKey = string.IsNullOrEmpty(own) ? null : own.Replace('\\', '#');
    }

    public void Start()
    {
        if (_disposed || _timer is not null)
        {
            return;
        }

        _timer = new Timer(_ => Poll(), null, 500, PollIntervalMs);
    }

    private void Poll()
    {
        if (_disposed || Interlocked.Exchange(ref _busy, 1) == 1)
        {
            return;
        }

        try
        {
            var camera = Scan("webcam");
            var mic = Scan("microphone");
            var signature = string.Join('|', camera.Select(a => a.Key)) + "//" + string.Join('|', mic.Select(a => a.Key));
            if (signature == _signature)
            {
                return;
            }

            _signature = signature;
            Current = new PrivacyUsage(camera, mic);
            Changed?.Invoke(Current);
        }
        catch (Exception ex)
        {
            DebugLog.Write($"privacy: poll failed {ex.Message}");
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private List<PrivacyApp> Scan(string capability)
    {
        var apps = new List<PrivacyApp>();
        using var root = Registry.CurrentUser.OpenSubKey($@"{ConsentStore}\{capability}");
        if (root is null)
        {
            return apps;
        }

        foreach (var name in root.GetSubKeyNames())
        {
            if (string.Equals(name, "NonPackaged", StringComparison.OrdinalIgnoreCase))
            {
                using var nonPackaged = root.OpenSubKey(name);
                if (nonPackaged is null)
                {
                    continue;
                }

                foreach (var exeKey in nonPackaged.GetSubKeyNames())
                {
                    if (_ownKey is not null && string.Equals(exeKey, _ownKey, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    using var app = nonPackaged.OpenSubKey(exeKey);
                    if (IsInUse(app))
                    {
                        apps.Add(new PrivacyApp(exeKey, AppIdentity.NameFromExecutable(exeKey.Replace('#', '\\'))));
                    }
                }

                continue;
            }

            using var packaged = root.OpenSubKey(name);
            if (IsInUse(packaged))
            {
                apps.Add(new PrivacyApp(name, AppIdentity.NameFromPackageFamily(name)));
            }
        }

        apps.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
        return apps;
    }

    private static bool IsInUse(RegistryKey? key)
    {
        if (key is null)
        {
            return false;
        }

        var start = ToInt64(key.GetValue("LastUsedTimeStart"));
        var stop = ToInt64(key.GetValue("LastUsedTimeStop"));
        return start > 0 && stop == 0;
    }

    private static long ToInt64(object? value) => value switch
    {
        long l => l,
        int i => i,
        byte[] { Length: >= 8 } bytes => BitConverter.ToInt64(bytes, 0),
        _ => 0
    };

    public void Dispose()
    {
        _disposed = true;
        _timer?.Dispose();
        _timer = null;
    }
}

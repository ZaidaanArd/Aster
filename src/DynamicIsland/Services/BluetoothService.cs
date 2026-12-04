using Windows.Devices.Enumeration;

namespace DynamicIsland.Services;

public enum BluetoothDeviceKind
{
    Generic,
    Audio,
    Keyboard,
    Mouse,
    Phone
}

public sealed record BluetoothEvent(string Name, bool Connected, BluetoothDeviceKind Kind, int? BatteryPercent);

/// <summary>
/// Watches paired Bluetooth (Classic + LE) association endpoints and reports connect/disconnect
/// transitions. Battery level is read best-effort from the device container (works for most
/// hands-free headsets / earbuds on Windows 10 1809+).
/// </summary>
public sealed class BluetoothService : IDisposable
{
    private const string ClassicProtocol = "{e0cbf06c-cd8b-4647-bb8a-263b43f0f974}";
    private const string LeProtocol = "{bb7bb05e-5972-42b5-94fc-76eaa7084d49}";
    private const string IsConnectedKey = "System.Devices.Aep.IsConnected";
    private const string ContainerIdKey = "System.Devices.Aep.ContainerId";
    private const string CodMajorKey = "System.Devices.Aep.Bluetooth.Cod.Major";
    private const string CodMinorKey = "System.Devices.Aep.Bluetooth.Cod.Minor";
    private const string BatteryKey = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";

    private sealed class Endpoint
    {
        public required string Name;
        public bool Connected;
        public Guid? ContainerId;
        public BluetoothDeviceKind Kind;
    }

    private readonly object _gate = new();
    private readonly Dictionary<string, Endpoint> _endpoints = new();
    private readonly Dictionary<string, DateTime> _lastAnnounced = new(StringComparer.OrdinalIgnoreCase);
    private DeviceWatcher? _watcher;
    private bool _enumerated;
    private bool _disposed;

    public event Action<BluetoothEvent>? Changed;

    public void Start()
    {
        if (_disposed || _watcher is not null)
        {
            return;
        }

        try
        {
            var aqs =
                $"(System.Devices.Aep.ProtocolId:=\"{ClassicProtocol}\" OR System.Devices.Aep.ProtocolId:=\"{LeProtocol}\") " +
                "AND System.Devices.Aep.IsPaired:=System.StructuredQueryType.Boolean#True";
            _watcher = DeviceInformation.CreateWatcher(
                aqs,
                new[] { IsConnectedKey, ContainerIdKey, CodMajorKey, CodMinorKey },
                DeviceInformationKind.AssociationEndpoint);
            _watcher.Added += OnAdded;
            _watcher.Updated += OnUpdated;
            _watcher.Removed += OnRemoved;
            _watcher.EnumerationCompleted += (_, _) => _enumerated = true;
            _watcher.Start();
        }
        catch (Exception ex)
        {
            DebugLog.Write($"bluetooth: watcher failed {ex.Message}");
            _watcher = null;
        }
    }

    private void OnAdded(DeviceWatcher sender, DeviceInformation info)
    {
        Endpoint endpoint;
        lock (_gate)
        {
            endpoint = new Endpoint
            {
                Name = string.IsNullOrWhiteSpace(info.Name) ? "Bluetooth device" : info.Name,
                Connected = GetBool(info.Properties, IsConnectedKey),
                ContainerId = GetGuid(info.Properties, ContainerIdKey),
                Kind = GetKind(info.Properties)
            };
            _endpoints[info.Id] = endpoint;
        }

        // Newly paired devices that arrive already connected.
        if (_enumerated && endpoint.Connected)
        {
            Announce(endpoint, connected: true);
        }
    }

    private void OnUpdated(DeviceWatcher sender, DeviceInformationUpdate update)
    {
        Endpoint? endpoint;
        bool? transition = null;
        lock (_gate)
        {
            if (!_endpoints.TryGetValue(update.Id, out endpoint))
            {
                return;
            }

            if (update.Properties.ContainsKey(ContainerIdKey))
            {
                endpoint.ContainerId = GetGuid(update.Properties, ContainerIdKey) ?? endpoint.ContainerId;
            }

            if (update.Properties.ContainsKey(IsConnectedKey))
            {
                var connected = GetBool(update.Properties, IsConnectedKey);
                if (connected != endpoint.Connected)
                {
                    endpoint.Connected = connected;
                    transition = connected;
                }
            }
        }

        if (_enumerated && transition is bool value)
        {
            Announce(endpoint, value);
        }
    }

    private void OnRemoved(DeviceWatcher sender, DeviceInformationUpdate update)
    {
        lock (_gate)
        {
            _endpoints.Remove(update.Id);
        }
    }

    private async void Announce(Endpoint endpoint, bool connected)
    {
        // Classic + LE endpoints of the same earbuds flip together; announce once.
        var key = endpoint.Name + (connected ? "+" : "-");
        lock (_gate)
        {
            if (_lastAnnounced.TryGetValue(key, out var last) && DateTime.UtcNow - last < TimeSpan.FromSeconds(4))
            {
                return;
            }

            _lastAnnounced[key] = DateTime.UtcNow;
        }

        int? battery = null;
        if (connected && endpoint.ContainerId is Guid container)
        {
            // Hands-free profiles publish the battery level a moment after connecting.
            await Task.Delay(1500).ConfigureAwait(false);
            battery = await TryReadBatteryAsync(container).ConfigureAwait(false);
        }

        if (!_disposed)
        {
            Changed?.Invoke(new BluetoothEvent(endpoint.Name, connected, endpoint.Kind, battery));
        }
    }

    private static async Task<int?> TryReadBatteryAsync(Guid container)
    {
        try
        {
            var devices = await DeviceInformation.FindAllAsync(
                $"System.Devices.ContainerId:=\"{{{container}}}\"",
                new[] { BatteryKey },
                DeviceInformationKind.Device);

            foreach (var device in devices)
            {
                if (device.Properties.TryGetValue(BatteryKey, out var value) && value is byte level && level <= 100)
                {
                    return level;
                }
            }
        }
        catch
        {
            // Battery reporting is optional.
        }

        return null;
    }

    private static bool GetBool(IReadOnlyDictionary<string, object> props, string key) =>
        props.TryGetValue(key, out var value) && value is bool b && b;

    private static Guid? GetGuid(IReadOnlyDictionary<string, object> props, string key) =>
        props.TryGetValue(key, out var value) && value is Guid g ? g : null;

    private static BluetoothDeviceKind GetKind(IReadOnlyDictionary<string, object> props)
    {
        // Bluetooth Class of Device major classes: 2 = Phone, 4 = Audio/Video, 5 = Peripheral.
        var major = props.TryGetValue(CodMajorKey, out var m) && m is byte mb ? mb : (byte)0;
        var minor = props.TryGetValue(CodMinorKey, out var n) && n is byte nb ? nb : (byte)0;
        return major switch
        {
            2 => BluetoothDeviceKind.Phone,
            4 => BluetoothDeviceKind.Audio,
            5 when (minor & 0x10) != 0 => BluetoothDeviceKind.Keyboard,
            5 when (minor & 0x20) != 0 => BluetoothDeviceKind.Mouse,
            _ => BluetoothDeviceKind.Generic
        };
    }

    public void Dispose()
    {
        _disposed = true;
        if (_watcher is null)
        {
            return;
        }

        try
        {
            _watcher.Added -= OnAdded;
            _watcher.Updated -= OnUpdated;
            _watcher.Removed -= OnRemoved;
            if (_watcher.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted)
            {
                _watcher.Stop();
            }
        }
        catch
        {
            // Ignore shutdown races.
        }

        _watcher = null;
    }
}

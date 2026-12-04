using System.Net.NetworkInformation;
using System.Windows.Threading;

namespace DynamicIsland.Services;

public sealed class NetworkService : IDisposable
{
    private readonly DispatcherTimer _timer;

    public bool IsConnected { get; private set; }
    public event Action<bool>? Changed;

    public NetworkService()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _timer.Tick += (_, _) => Refresh();
        Refresh();
        _timer.Start();
    }

    private void Refresh()
    {
        bool connected;
        try
        {
            connected = NetworkInterface.GetIsNetworkAvailable() &&
                        NetworkInterface.GetAllNetworkInterfaces().Any(nic =>
                            nic.OperationalStatus == OperationalStatus.Up &&
                            nic.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                            nic.NetworkInterfaceType != NetworkInterfaceType.Tunnel);
        }
        catch
        {
            connected = false;
        }

        if (connected == IsConnected)
        {
            return;
        }

        IsConnected = connected;
        Changed?.Invoke(connected);
    }

    private long _lastReceived;
    private long _lastSent;
    private DateTime _lastSample;

    public void ResetSpeed() => _lastSample = default;

    /// <summary>Bytes/second down and up across active adapters since the previous call (null on the first call).</summary>
    public (double Down, double Up)? SampleSpeed()
    {
        long received = 0;
        long sent = 0;
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up ||
                    nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                var stats = nic.GetIPStatistics();
                received += stats.BytesReceived;
                sent += stats.BytesSent;
            }
        }
        catch
        {
            return null;
        }

        var now = DateTime.UtcNow;
        var previous = _lastSample;
        var (lastReceived, lastSent) = (_lastReceived, _lastSent);
        (_lastSample, _lastReceived, _lastSent) = (now, received, sent);
        if (previous == default)
        {
            return null;
        }

        var seconds = (now - previous).TotalSeconds;
        if (seconds <= 0.05)
        {
            return null;
        }

        return (Math.Max(0, (received - lastReceived) / seconds), Math.Max(0, (sent - lastSent) / seconds));
    }

    public void Dispose()
    {
        _timer.Stop();
    }
}

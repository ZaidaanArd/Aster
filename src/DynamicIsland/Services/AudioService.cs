using System.Diagnostics;
using DynamicIsland.Interop;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace DynamicIsland.Services;

public sealed record AudioOutputDevice(string Id, string Name, bool IsDefault);

public sealed partial class AudioService : IMMNotificationClient, IDisposable
{
    private readonly object _sync = new();
    private MMDeviceEnumerator? _enumerator;
    private MMDevice? _device;
    private AudioEndpointVolume? _volume;
    private MMDevice? _mic;
    private AudioEndpointVolume? _micVolume;
    private bool _notificationRegistered;
    private bool _disposed;

    public int Volume { get; private set; } = 50;
    public bool IsMuted { get; private set; }
    public bool IsAvailable { get; private set; }
    public string CurrentDeviceId { get; private set; } = string.Empty;
    public string CurrentDeviceName { get; private set; } = string.Empty;
    public bool HasMicrophone => _micVolume is not null;
    public bool IsMicMuted { get; private set; }

    public event Action<int, bool>? VolumeChanged;
    /// <summary>Raised only when the default microphone's mute state actually flips.</summary>
    public event Action<bool>? MicMuteChanged;
    public event Action? DevicesChanged;

    public AudioService()
    {
        TryInitialize();
    }

    private void TryInitialize()
    {
        try
        {
            lock (_sync)
            {
                _enumerator = new MMDeviceEnumerator();
                try
                {
                    _enumerator.RegisterEndpointNotificationCallback(this);
                    _notificationRegistered = true;
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Audio notification registration failed: {ex.Message}");
                }

                BindDefaultDeviceLocked();
                BindDefaultMicLocked();
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Audio init failed: {ex.Message}");
        }
    }

    private void BindDefaultMicLocked()
    {
        DetachMicLocked();
        if (_enumerator is null || _disposed)
        {
            return;
        }

        try
        {
            _mic = _enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
            _micVolume = _mic.AudioEndpointVolume;
            _micVolume.OnVolumeNotification += OnMicVolumeNotification;
            IsMicMuted = _micVolume.Mute;
        }
        catch (Exception ex)
        {
            // No microphone is a normal state.
            Debug.WriteLine($"Mic bind failed: {ex.Message}");
            DetachMicLocked();
        }
    }

    private void DetachMicLocked()
    {
        try
        {
            if (_micVolume is not null)
            {
                _micVolume.OnVolumeNotification -= OnMicVolumeNotification;
                _micVolume.Dispose();
                _micVolume = null;
            }

            _mic?.Dispose();
            _mic = null;
        }
        catch
        {
            // Ignore COM teardown failures.
        }
    }

    public bool ToggleMicMute()
    {
        if (_disposed)
        {
            return false;
        }

        lock (_sync)
        {
            if (_micVolume is null)
            {
                BindDefaultMicLocked();
                if (_micVolume is null)
                {
                    return false;
                }
            }

            try
            {
                // The notification callback raises MicMuteChanged.
                _micVolume.Mute = !_micVolume.Mute;
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"ToggleMicMute failed: {ex.Message}");
                return false;
            }
        }
    }

    private void OnMicVolumeNotification(AudioVolumeNotificationData data)
    {
        if (_disposed || data.Muted == IsMicMuted)
        {
            return;
        }

        IsMicMuted = data.Muted;
        MicMuteChanged?.Invoke(IsMicMuted);
    }

    private void BindDefaultDeviceLocked()
    {
        DetachCurrentDeviceLocked();

        if (_enumerator is null || _disposed)
        {
            IsAvailable = false;
            CurrentDeviceId = string.Empty;
            CurrentDeviceName = string.Empty;
            return;
        }

        try
        {
            _device = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            _volume = _device.AudioEndpointVolume;
            _volume.OnVolumeNotification += OnVolumeNotification;
            Volume = (int)Math.Round(_volume.MasterVolumeLevelScalar * 100);
            IsMuted = _volume.Mute;
            CurrentDeviceId = _device.ID ?? string.Empty;
            CurrentDeviceName = CleanDeviceName(_device.FriendlyName);
            IsAvailable = true;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Audio bind default failed: {ex.Message}");
            DetachCurrentDeviceLocked();
            IsAvailable = false;
            CurrentDeviceId = string.Empty;
            CurrentDeviceName = string.Empty;
        }
    }

    private void DetachCurrentDeviceLocked()
    {
        try
        {
            if (_volume is not null)
            {
                _volume.OnVolumeNotification -= OnVolumeNotification;
                _volume.Dispose();
                _volume = null;
            }

            _device?.Dispose();
            _device = null;
        }
        catch
        {
            // Ignore COM teardown failures.
        }
    }

    public IReadOnlyList<AudioOutputDevice> GetOutputDevices()
    {
        var result = new List<AudioOutputDevice>();

        lock (_sync)
        {
            if (_disposed || _enumerator is null)
            {
                return result;
            }

            try
            {
                var defaultId = CurrentDeviceId;
                try
                {
                    using var def = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                    defaultId = def.ID ?? defaultId;
                }
                catch
                {
                    // Fall back to cached default id.
                }

                var collection = _enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
                foreach (var endpoint in collection)
                {
                    using (endpoint)
                    {
                        var id = endpoint.ID ?? string.Empty;
                        if (string.IsNullOrEmpty(id))
                        {
                            continue;
                        }

                        var name = CleanDeviceName(endpoint.FriendlyName);
                        var isDefault = string.Equals(id, defaultId, StringComparison.OrdinalIgnoreCase);
                        result.Add(new AudioOutputDevice(id, name, isDefault));
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Audio enumerate failed: {ex.Message}");
            }
        }

        return result
            .OrderByDescending(device => device.IsDefault)
            .ThenBy(device => device.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public bool SetDefaultOutputDevice(string deviceId)
    {
        if (_disposed || string.IsNullOrWhiteSpace(deviceId))
        {
            return false;
        }

        if (!PolicyConfigInterop.TrySetDefaultPlaybackDevice(deviceId))
        {
            return false;
        }

        lock (_sync)
        {
            BindDefaultDeviceLocked();
        }

        DevicesChanged?.Invoke();
        return true;
    }

    public bool AdjustVolume(int deltaPercent)
    {
        if (_disposed || deltaPercent == 0)
        {
            return false;
        }

        int currentVolume;
        bool currentMuted;
        bool boundaryNoOp = false;

        lock (_sync)
        {
            if (_volume is null || !IsAvailable)
            {
                BindDefaultDeviceLocked();
                if (_volume is null || !IsAvailable)
                {
                    return false;
                }
            }

            try
            {
                var wasMuted = _volume.Mute;
                var current = (int)Math.Round(_volume.MasterVolumeLevelScalar * 100);
                var target = Math.Clamp(current + deltaPercent, 0, 100);

                if (wasMuted && deltaPercent > 0)
                {
                    _volume.Mute = false;
                }

                if (target != current)
                {
                    _volume.MasterVolumeLevelScalar = target / 100f;
                }
                else if (!(wasMuted && deltaPercent > 0))
                {
                    boundaryNoOp = true;
                }

                Volume = target;
                IsMuted = _volume.Mute;
                currentVolume = Volume;
                currentMuted = IsMuted;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"AdjustVolume failed: {ex.Message}");
                return false;
            }
        }

        // At 0% scrolling down or 100% scrolling up, WASAPI won't fire OnVolumeNotification;
        // surface the current level so scroll feedback still appears.
        if (boundaryNoOp)
        {
            VolumeChanged?.Invoke(currentVolume, currentMuted);
        }

        return true;
    }

    public bool ToggleMute()
    {
        if (_disposed)
        {
            return false;
        }

        lock (_sync)
        {
            if (_volume is null || !IsAvailable)
            {
                BindDefaultDeviceLocked();
                if (_volume is null || !IsAvailable)
                {
                    return false;
                }
            }

            try
            {
                _volume.Mute = !_volume.Mute;
                IsMuted = _volume.Mute;
                return true;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"ToggleMute failed: {ex.Message}");
                return false;
            }
        }
    }

    private void OnVolumeNotification(AudioVolumeNotificationData data)
    {
        if (_disposed)
        {
            return;
        }

        Volume = (int)Math.Round(data.MasterVolume * 100);
        IsMuted = data.Muted;
        VolumeChanged?.Invoke(Volume, IsMuted);
    }

    void IMMNotificationClient.OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
    {
        if (!_disposed && flow == DataFlow.Capture && role == Role.Communications)
        {
            lock (_sync)
            {
                BindDefaultMicLocked();
            }

            return;
        }

        if (_disposed || flow != DataFlow.Render || role != Role.Multimedia)
        {
            return;
        }

        int vol;
        bool muted;
        bool available;

        lock (_sync)
        {
            if (string.Equals(CurrentDeviceId, defaultDeviceId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            BindDefaultDeviceLocked();
            vol = Volume;
            muted = IsMuted;
            available = IsAvailable;
        }

        DevicesChanged?.Invoke();
        if (available)
        {
            VolumeChanged?.Invoke(vol, muted);
        }
    }

    void IMMNotificationClient.OnDeviceStateChanged(string deviceId, DeviceState newState)
    {
        if (!_disposed)
        {
            DevicesChanged?.Invoke();
        }
    }

    void IMMNotificationClient.OnDeviceAdded(string pwstrDeviceId)
    {
        if (!_disposed)
        {
            DevicesChanged?.Invoke();
        }
    }

    void IMMNotificationClient.OnDeviceRemoved(string deviceId)
    {
        if (!_disposed)
        {
            DevicesChanged?.Invoke();
        }
    }

    void IMMNotificationClient.OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key)
    {
        // Ignore high-frequency property chatter.
    }

    private static string CleanDeviceName(string? name)
    {
        return string.IsNullOrWhiteSpace(name) ? "Audio Output" : name.Trim();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        lock (_sync)
        {
            DetachCurrentDeviceLocked();
            DetachMicLocked();

            try
            {
                if (_enumerator is not null)
                {
                    if (_notificationRegistered)
                    {
                        _enumerator.UnregisterEndpointNotificationCallback(this);
                        _notificationRegistered = false;
                    }

                    _enumerator.Dispose();
                    _enumerator = null;
                }
            }
            catch
            {
                // Ignore COM teardown failures.
            }
        }
    }
}

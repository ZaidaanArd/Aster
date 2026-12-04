using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using NAudio.CoreAudioApi;

namespace DynamicIsland.Services;

public sealed record AppAudioSession(uint ProcessId, string Name, string? ExecutablePath, float Volume, bool Muted);

/// <summary>Per-app volume (Windows volume mixer) for the current output device.</summary>
public sealed partial class AudioService
{
    private const uint ProcessQueryLimitedInformation = 0x1000;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inheritHandle, uint processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder name, ref uint size);

    /// <summary>Apps currently holding an audio session on the default output, one entry per process.</summary>
    public IReadOnlyList<AppAudioSession> GetAppSessions()
    {
        var result = new Dictionary<uint, AppAudioSession>();
        lock (_sync)
        {
            if (_device is null || _disposed)
            {
                return Array.Empty<AppAudioSession>();
            }

            try
            {
                var manager = _device.AudioSessionManager;
                manager.RefreshSessions();
                var sessions = manager.Sessions;
                for (var i = 0; i < sessions.Count; i++)
                {
                    var session = sessions[i];
                    if (session.IsSystemSoundsSession ||
                        session.State == NAudio.CoreAudioApi.Interfaces.AudioSessionState.AudioSessionStateExpired)
                    {
                        continue;
                    }

                    var pid = session.GetProcessID;
                    if (pid == 0 || pid == (uint)Environment.ProcessId || result.ContainsKey(pid))
                    {
                        continue;
                    }

                    var path = TryGetProcessPath(pid);
                    var name = !string.IsNullOrWhiteSpace(session.DisplayName) && !session.DisplayName.StartsWith('@')
                        ? session.DisplayName
                        : path is not null ? AppIdentity.NameFromExecutable(path) : $"Process {pid}";

                    var volume = session.SimpleAudioVolume;
                    result[pid] = new AppAudioSession(pid, name, path, volume.Volume, volume.Mute);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Audio sessions failed: {ex.Message}");
            }
        }

        return result.Values.OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// <summary>Sets the volume (0..1) of every session owned by the process.</summary>
    public void SetAppVolume(uint processId, float volume) =>
        ForEachSession(processId, s => s.SimpleAudioVolume.Volume = Math.Clamp(volume, 0f, 1f));

    public void SetAppMute(uint processId, bool muted) =>
        ForEachSession(processId, s => s.SimpleAudioVolume.Mute = muted);

    private void ForEachSession(uint processId, Action<AudioSessionControl> action)
    {
        lock (_sync)
        {
            if (_device is null || _disposed)
            {
                return;
            }

            try
            {
                var sessions = _device.AudioSessionManager.Sessions;
                for (var i = 0; i < sessions.Count; i++)
                {
                    if (sessions[i].GetProcessID == processId)
                    {
                        action(sessions[i]);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Audio session update failed: {ex.Message}");
            }
        }
    }

    private static string? TryGetProcessPath(uint processId)
    {
        var handle = OpenProcess(ProcessQueryLimitedInformation, false, processId);
        if (handle == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var builder = new StringBuilder(1024);
            var size = (uint)builder.Capacity;
            return QueryFullProcessImageName(handle, 0, builder, ref size) && File.Exists(builder.ToString())
                ? builder.ToString()
                : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }
}

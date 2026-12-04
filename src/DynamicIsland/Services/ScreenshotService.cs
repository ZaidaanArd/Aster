using System.IO;
using System.Runtime.InteropServices;

namespace DynamicIsland.Services;

/// <summary>
/// Watches the Windows "Screenshots" known folder (where Win+PrtScn and the Windows 11 Snipping Tool
/// auto-save) and reports each new image once it has finished being written.
/// </summary>
public sealed class ScreenshotService : IDisposable
{
    private static readonly Guid FolderIdScreenshots = new("b7bede81-df94-4682-a7d8-57a52620b86f");

    private readonly object _gate = new();
    private readonly Dictionary<string, DateTime> _recent = new(StringComparer.OrdinalIgnoreCase);
    private FileSystemWatcher? _watcher;
    private bool _disposed;

    public event Action<string>? Captured;

    public string? FolderPath { get; private set; }

    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath(ref Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr ppszPath);

    public void Start()
    {
        if (_disposed || _watcher is not null)
        {
            return;
        }

        FolderPath = ResolveFolder();
        if (FolderPath is null || !Directory.Exists(FolderPath))
        {
            DebugLog.Write("screenshots: folder not found");
            return;
        }

        try
        {
            _watcher = new FileSystemWatcher(FolderPath)
            {
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.CreationTime,
                IncludeSubdirectories = false,
                EnableRaisingEvents = true
            };
            _watcher.Created += (_, e) => OnFileAppeared(e.FullPath);
            _watcher.Renamed += (_, e) => OnFileAppeared(e.FullPath);
            DebugLog.Write($"screenshots: watching {FolderPath}");
        }
        catch (Exception ex)
        {
            DebugLog.Write($"screenshots: watcher failed {ex.Message}");
        }
    }

    private static string? ResolveFolder()
    {
        try
        {
            var id = FolderIdScreenshots;
            if (SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out var ptr) == 0 && ptr != IntPtr.Zero)
            {
                var path = Marshal.PtrToStringUni(ptr);
                Marshal.FreeCoTaskMem(ptr);
                if (!string.IsNullOrEmpty(path))
                {
                    return path;
                }
            }
        }
        catch
        {
            // Fall through to the default location.
        }

        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
    }

    private async void OnFileAppeared(string path)
    {
        var extension = Path.GetExtension(path);
        if (!extension.Equals(".png", StringComparison.OrdinalIgnoreCase) &&
            !extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        lock (_gate)
        {
            if (_recent.TryGetValue(path, out var last) && DateTime.UtcNow - last < TimeSpan.FromSeconds(5))
            {
                return;
            }

            _recent[path] = DateTime.UtcNow;
        }

        // The writer may still hold the file; wait until it can be opened for reading.
        for (var attempt = 0; attempt < 8; attempt++)
        {
            await Task.Delay(150).ConfigureAwait(false);
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (stream.Length > 0)
                {
                    break;
                }
            }
            catch (IOException)
            {
                // Still being written.
            }
            catch
            {
                return;
            }
        }

        if (!_disposed && File.Exists(path))
        {
            Captured?.Invoke(path);
        }
    }

    public void Dispose()
    {
        _disposed = true;
        if (_watcher is not null)
        {
            _watcher.EnableRaisingEvents = false;
            _watcher.Dispose();
            _watcher = null;
        }
    }
}

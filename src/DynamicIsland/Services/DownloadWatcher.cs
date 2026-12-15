using System.IO;
using System.Runtime.InteropServices;

namespace DynamicIsland.Services;

/// <summary>A browser download that's still coming in.</summary>
public sealed record DownloadProgress(string TempPath, string? Name, long Bytes, double BytesPerSecond, DateTime StartedAt);

/// <summary>A download that landed in its folder under its final name.</summary>
public sealed record DownloadDone(string Path, string Name, long Bytes);

/// <summary>
/// Watches the Downloads folder for the files browsers write while downloading (Chrome and Edge
/// ".crdownload", Firefox ".part", Opera ".opdownload") and reports progress until each one is
/// renamed to its final name. Only names and sizes are looked at, never the contents.
/// </summary>
public sealed class DownloadWatcher : IDisposable
{
    private static readonly string[] TempExtensions = { ".crdownload", ".part", ".opdownload", ".partial" };
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    private readonly object _gate = new();
    private readonly List<FileSystemWatcher> _watchers = new();
    private readonly Dictionary<string, Tracked> _tracked = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _renamedTo = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _folders = new();
    private Timer? _poll;
    private bool _polling;

    /// <summary>The list of downloads in progress changed (started, grew, finished or stopped).</summary>
    public event Action? Changed;

    /// <summary>A download finished and has its final name.</summary>
    public event Action<DownloadDone>? Finished;

    public IReadOnlyList<DownloadProgress> Active
    {
        get
        {
            lock (_gate)
            {
                return _tracked.Values
                    .Where(t => t.Active)
                    .OrderBy(t => t.StartedAt)
                    .Select(t => new DownloadProgress(t.Path, FinalNameFor(Path.GetFileName(t.Path)), t.Bytes, t.Speed, t.StartedAt))
                    .ToList();
            }
        }
    }

    public void Start()
    {
        if (KnownDownloadsFolder() is { } folder)
        {
            Watch(folder);
        }
    }

    /// <summary>Also watch this folder (the Debug build points a fake download here).</summary>
    public void Watch(string folder)
    {
        lock (_gate)
        {
            if (!Directory.Exists(folder) || _folders.Contains(folder, StringComparer.OrdinalIgnoreCase))
            {
                return;
            }

            _folders.Add(folder);

            // Leftovers from downloads that were abandoned long ago are only noted, not shown,
            // unless they start growing again.
            foreach (var path in SafeTempFiles(folder))
            {
                _tracked[path] = new Tracked(path, SafeLength(path), dormant: true);
            }
        }

        try
        {
            var watcher = new FileSystemWatcher(folder)
            {
                IncludeSubdirectories = false,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite
            };
            watcher.Created += (_, e) => OnFileEvent(e.FullPath);
            watcher.Changed += (_, e) => OnFileEvent(e.FullPath);
            watcher.Renamed += (_, e) => OnRenamed(e.OldFullPath, e.FullPath);
            watcher.Deleted += (_, e) => OnFileEvent(e.FullPath);
            watcher.EnableRaisingEvents = true;
            lock (_gate)
            {
                _watchers.Add(watcher);
            }
        }
        catch (Exception ex)
        {
            DebugLog.Write($"downloads: watch failed {ex.Message}");
        }

        StartPolling();
    }

    // ───────────────────────── Naming (pure, tested) ─────────────────────────

    public static bool IsTempName(string fileName) =>
        TempExtensions.Any(ext => fileName.EndsWith(ext, StringComparison.OrdinalIgnoreCase) && fileName.Length > ext.Length);

    /// <summary>
    /// The name the file will have once it's done: "setup.exe.crdownload" → "setup.exe". Null
    /// while the browser hasn't decided yet ("Unconfirmed 123456.crdownload") or for a bare
    /// random temp name without an extension of its own.
    /// </summary>
    public static string? FinalNameFor(string tempFileName)
    {
        var ext = TempExtensions.FirstOrDefault(e => tempFileName.EndsWith(e, StringComparison.OrdinalIgnoreCase));
        if (ext is null)
        {
            return null;
        }

        var name = tempFileName[..^ext.Length];
        if (name.Length == 0 || name.StartsWith("Unconfirmed ", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return Path.HasExtension(name) ? name : null;
    }

    public static string FormatSize(long bytes) => bytes switch
    {
        >= 1L << 30 => $"{bytes / (double)(1L << 30):0.0} GB",
        >= 100L << 20 => $"{bytes / (double)(1L << 20):0} MB",
        >= 1L << 20 => $"{bytes / (double)(1L << 20):0.0} MB",
        >= 1L << 10 => $"{bytes / 1024.0:0} KB",
        _ => $"{bytes} B"
    };

    // ───────────────────────── Tracking ─────────────────────────

    private void OnFileEvent(string path)
    {
        if (IsTempName(Path.GetFileName(path)))
        {
            StartPolling();
        }
    }

    private void OnRenamed(string oldPath, string newPath)
    {
        var oldTemp = IsTempName(Path.GetFileName(oldPath));
        var newTemp = IsTempName(Path.GetFileName(newPath));
        lock (_gate)
        {
            if (oldTemp && newTemp && _tracked.Remove(oldPath, out var moved))
            {
                // Chrome: "Unconfirmed 123.crdownload" → "setup.exe.crdownload".
                moved.Path = newPath;
                _tracked[newPath] = moved;
            }
            else if (oldTemp && !newTemp)
            {
                _renamedTo[oldPath] = newPath;
            }
        }

        StartPolling();
    }

    private void StartPolling()
    {
        lock (_gate)
        {
            if (_polling)
            {
                return;
            }

            _polling = true;
            _poll ??= new Timer(_ => Poll());
            _poll.Change(TimeSpan.Zero, PollInterval);
        }
    }

    private void Poll()
    {
        var finished = new List<DownloadDone>();
        var changed = false;
        lock (_gate)
        {
            var now = DateTime.Now;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var folder in _folders)
            {
                foreach (var path in SafeTempFiles(folder))
                {
                    seen.Add(path);
                    var length = SafeLength(path);
                    if (!_tracked.TryGetValue(path, out var tracked))
                    {
                        _tracked[path] = new Tracked(path, length, dormant: false);
                        changed = true;
                        continue;
                    }

                    changed |= tracked.Sample(length, now);
                }
            }

            foreach (var gone in _tracked.Keys.Where(p => !seen.Contains(p)).ToList())
            {
                var tracked = _tracked[gone];
                _tracked.Remove(gone);
                if (!tracked.Active)
                {
                    continue;
                }

                changed = true;
                var final = _renamedTo.Remove(gone, out var renamed)
                    ? renamed
                    : FinalNameFor(Path.GetFileName(gone)) is { } name ? Path.Combine(Path.GetDirectoryName(gone)!, name) : null;
                if (final is not null && File.Exists(final))
                {
                    var bytes = SafeLength(final);
                    if (bytes > 0)
                    {
                        finished.Add(new DownloadDone(final, Path.GetFileName(final), bytes));
                    }
                }
            }

            _renamedTo.Clear();
            if (_tracked.Values.All(t => t.Dormant))
            {
                _polling = false;
                _poll?.Change(Timeout.Infinite, Timeout.Infinite);
            }
        }

        if (changed)
        {
            Changed?.Invoke();
        }

        foreach (var done in finished)
        {
            DebugLog.Write($"downloads: finished {done.Name} {done.Bytes}");
            Finished?.Invoke(done);
        }
    }

    private static IEnumerable<string> SafeTempFiles(string folder)
    {
        try
        {
            return Directory.EnumerateFiles(folder).Where(f => IsTempName(Path.GetFileName(f))).ToList();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    private static long SafeLength(string path)
    {
        try
        {
            return new FileInfo(path).Length;
        }
        catch
        {
            return 0;
        }
    }

    private static string? KnownDownloadsFolder()
    {
        var id = new Guid("374DE290-123F-4565-9164-39C4925E467B");
        if (SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out var pointer) != 0)
        {
            return null;
        }

        try
        {
            return Marshal.PtrToStringUni(pointer);
        }
        finally
        {
            Marshal.FreeCoTaskMem(pointer);
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            foreach (var watcher in _watchers)
            {
                watcher.Dispose();
            }

            _watchers.Clear();
            _poll?.Dispose();
            _poll = null;
        }
    }

    [DllImport("shell32.dll")]
    private static extern int SHGetKnownFolderPath(ref Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr ppszPath);

    private sealed class Tracked
    {
        public Tracked(string path, long bytes, bool dormant)
        {
            Path = path;
            Bytes = bytes;
            Dormant = dormant;
            StartedAt = DateTime.Now;
            LastSample = StartedAt;
        }

        public string Path { get; set; }
        public long Bytes { get; private set; }
        public double Speed { get; private set; }
        public DateTime StartedAt { get; private set; }
        public DateTime LastSample { get; private set; }
        public DateTime LastGrowth { get; private set; } = DateTime.Now;

        /// <summary>Was here before Aster started and hasn't moved since.</summary>
        public bool Dormant { get; private set; }

        public bool Active => !Dormant;

        /// <summary>Returns true when what the island shows should change.</summary>
        public bool Sample(long bytes, DateTime now)
        {
            var wasActive = Active;
            var seconds = (now - LastSample).TotalSeconds;
            if (bytes != Bytes)
            {
                if (Dormant)
                {
                    Dormant = false;
                    StartedAt = now;
                }

                if (seconds > 0.2 && bytes > Bytes)
                {
                    var instant = (bytes - Bytes) / seconds;
                    Speed = Speed <= 0 ? instant : Speed * 0.6 + instant * 0.4;
                }

                Bytes = bytes;
                LastGrowth = now;
            }

            else if (!Dormant && now - LastGrowth > TimeSpan.FromMinutes(1))
            {
                // Stalled or paused: out of the island until it moves again.
                Dormant = true;
                Speed = 0;
            }

            LastSample = now;
            return wasActive != Active || !Dormant;
        }
    }
}

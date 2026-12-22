using System.IO;
using System.Text;
using System.Xml.Linq;
using Microsoft.Data.Sqlite;

namespace DynamicIsland.Services;

public enum NotificationKind
{
    Windows,
    Screenshot,
    Timer,
    Prayer,

    /// <summary>Aster's own round-up after the PC was locked or a game ended. Never kept in history.</summary>
    Summary,

    /// <summary>A file finished downloading into the Downloads folder.</summary>
    Download
}

public sealed record IslandNotification(
    long Id,
    string AppId,
    string Title,
    string Body,
    string? ImagePath,
    DateTime Arrival,
    NotificationKind Kind = NotificationKind.Windows)
{
    /// <summary>How long the PC was locked, for a <see cref="NotificationKind.Summary"/>.</summary>
    public TimeSpan? AwayFor { get; init; }

    /// <summary>Small caps line above a summary's title, e.g. "PLAYED 1H 20M · ROBLOX". Overrides <see cref="AwayFor"/>.</summary>
    public string? Caption { get; init; }
}

/// <summary>
/// Mirrors new Windows toast notifications into the island.
/// Aster is an unpackaged Win32 app, so <c>UserNotificationListener</c> (which requires package identity)
/// is unavailable. Instead the per-user Windows notification database is read strictly read-only:
/// <c>%LOCALAPPDATA%\Microsoft\Windows\Notifications\wpndatabase.db</c>. Nothing leaves the machine.
/// </summary>
public sealed class NotificationService : IDisposable
{
    // Windows updates the WAL lazily, so file events are not reliable on their own; the query is ~1ms.
    private const int PollIntervalMs = 1200;
    private const int DebounceMs = 250;

    private readonly string _dbPath;
    private readonly object _gate = new();
    private readonly Dictionary<long, string> _recent = new();
    private readonly Queue<long> _recentOrder = new();
    private FileSystemWatcher? _watcher;
    private Timer? _pollTimer;
    private Timer? _debounceTimer;
    private long _lastOrder = -1;
    private int _busy;
    private bool _disposed;

    private readonly Dictionary<string, string> _seenApps = new(StringComparer.OrdinalIgnoreCase);

    public event Action<IslandNotification>? Received;

    public bool IsAvailable { get; private set; }

    /// <summary>Apps (AUMID → display name) that posted a notification this session, for the mute list in Settings.</summary>
    public IReadOnlyDictionary<string, string> SeenApps
    {
        get
        {
            lock (_gate)
            {
                return new Dictionary<string, string>(_seenApps, StringComparer.OrdinalIgnoreCase);
            }
        }
    }

    public void RememberApp(string appId, string name)
    {
        if (string.IsNullOrWhiteSpace(appId))
        {
            return;
        }

        lock (_gate)
        {
            _seenApps[appId] = name;
        }
    }

    public NotificationService()
    {
        _dbPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Microsoft", "Windows", "Notifications", "wpndatabase.db");
    }

    public void Start()
    {
        if (_disposed || IsAvailable)
        {
            return;
        }

        try
        {
            if (!File.Exists(_dbPath))
            {
                DebugLog.Write("notifications: database not found");
                return;
            }

            _lastOrder = QueryMaxOrder();
            IsAvailable = _lastOrder >= 0;
            if (!IsAvailable)
            {
                return;
            }

            _debounceTimer = new Timer(_ => Check(), null, Timeout.Infinite, Timeout.Infinite);
            _watcher = new FileSystemWatcher(Path.GetDirectoryName(_dbPath)!, "wpndatabase.db*")
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
                EnableRaisingEvents = true
            };
            _watcher.Changed += (_, _) => _debounceTimer?.Change(DebounceMs, Timeout.Infinite);

            // Safety net in case file change events are coalesced or missed.
            _pollTimer = new Timer(_ => Check(), null, PollIntervalMs, PollIntervalMs);
            DebugLog.Write($"notifications: listening from order={_lastOrder}");
        }
        catch (Exception ex)
        {
            IsAvailable = false;
            DebugLog.Write($"notifications: start failed {ex.Message}");
        }
    }

    private SqliteConnection Open()
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = _dbPath,
            Mode = SqliteOpenMode.ReadOnly,
            Cache = SqliteCacheMode.Private,
            Pooling = false,
            DefaultTimeout = 2
        };
        var connection = new SqliteConnection(builder.ToString());
        connection.Open();
        return connection;
    }

    private long QueryMaxOrder()
    {
        using var connection = Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT IFNULL(MAX([Order]), 0) FROM Notification";
        return Convert.ToInt64(command.ExecuteScalar() ?? 0L);
    }

    private void Check()
    {
        if (_disposed || !IsAvailable || Interlocked.Exchange(ref _busy, 1) == 1)
        {
            return;
        }

        var found = new List<IslandNotification>();
        try
        {
            using var connection = Open();
            using var command = connection.CreateCommand();
            command.CommandText =
                "SELECT n.[Order], n.Id, n.Payload, n.ArrivalTime, h.PrimaryId " +
                "FROM Notification n JOIN NotificationHandler h ON h.RecordId = n.HandlerId " +
                "WHERE n.[Order] > $last AND n.Type = 'toast' " +
                "ORDER BY n.[Order] LIMIT 20";
            command.Parameters.AddWithValue("$last", _lastOrder);

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var order = reader.GetInt64(0);
                _lastOrder = Math.Max(_lastOrder, order);

                var id = reader.GetInt64(1);
                var payload = reader.IsDBNull(2) ? null : DecodePayload(reader.GetValue(2));
                var arrival = reader.IsDBNull(3) ? DateTime.Now : FromFileTime(reader.GetInt64(3));
                var appId = reader.IsDBNull(4) ? string.Empty : reader.GetString(4);

                if (payload is null || !TryParse(payload, out var title, out var body, out var image))
                {
                    continue;
                }

                // Stale rows (e.g. replayed on reboot) are not "new" notifications.
                if (DateTime.Now - arrival > TimeSpan.FromMinutes(2))
                {
                    continue;
                }

                if (IsDuplicate(id, title + "\u0001" + body))
                {
                    continue;
                }

                found.Add(new IslandNotification(id, appId, title, body, image, arrival));
            }
        }
        catch (Exception ex)
        {
            DebugLog.Write($"notifications: check failed {ex.Message}");
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }

        foreach (var notification in found)
        {
            Received?.Invoke(notification);
        }
    }

    private bool IsDuplicate(long id, string signature)
    {
        lock (_gate)
        {
            // Progress-style toasts are rewritten under the same Id with identical text.
            if (_recent.TryGetValue(id, out var previous) && previous == signature)
            {
                return true;
            }

            if (!_recent.ContainsKey(id))
            {
                _recentOrder.Enqueue(id);
                if (_recentOrder.Count > 64)
                {
                    _recent.Remove(_recentOrder.Dequeue());
                }
            }

            _recent[id] = signature;
            return false;
        }
    }

    private static DateTime FromFileTime(long value)
    {
        try
        {
            return value > 0 ? DateTime.FromFileTimeUtc(value).ToLocalTime() : DateTime.Now;
        }
        catch
        {
            return DateTime.Now;
        }
    }

    private static string? DecodePayload(object value)
    {
        if (value is string text)
        {
            return text;
        }

        if (value is not byte[] bytes || bytes.Length == 0)
        {
            return null;
        }

        // UTF-16 payloads start with "<\0".
        if (bytes.Length > 1 && bytes[1] == 0)
        {
            return Encoding.Unicode.GetString(bytes).TrimStart('﻿');
        }

        return Encoding.UTF8.GetString(bytes).TrimStart('﻿');
    }

    internal static bool TryParse(string xml, out string title, out string body, out string? imagePath)
    {
        title = string.Empty;
        body = string.Empty;
        imagePath = null;

        try
        {
            var doc = XDocument.Parse(xml);
            var binding = doc.Descendants("binding").FirstOrDefault();
            if (binding is null)
            {
                return false;
            }

            var texts = binding.Elements("text")
                .Select(t => Normalize(t.Value))
                .Where(t => t.Length > 0)
                .ToList();
            if (texts.Count == 0)
            {
                texts = binding.Descendants("text")
                    .Select(t => Normalize(t.Value))
                    .Where(t => t.Length > 0)
                    .ToList();
            }

            if (texts.Count == 0)
            {
                return false;
            }

            title = texts[0];
            body = string.Join(" · ", texts.Skip(1));

            var logo = binding.Elements("image")
                .FirstOrDefault(i => string.Equals((string?)i.Attribute("placement"), "appLogoOverride", StringComparison.OrdinalIgnoreCase));
            imagePath = ResolveLocalImage((string?)logo?.Attribute("src"));
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string Normalize(string value) =>
        string.Join(' ', value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string? ResolveLocalImage(string? src)
    {
        if (string.IsNullOrWhiteSpace(src))
        {
            return null;
        }

        try
        {
            string path;
            if (Uri.TryCreate(src, UriKind.Absolute, out var uri))
            {
                if (!uri.IsFile)
                {
                    return null;
                }

                path = uri.LocalPath;
            }
            else
            {
                path = src;
            }

            return Path.IsPathRooted(path) && File.Exists(path) ? path : null;
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_watcher is not null)
        {
            _watcher.EnableRaisingEvents = false;
            _watcher.Dispose();
        }

        _pollTimer?.Dispose();
        _debounceTimer?.Dispose();
    }
}

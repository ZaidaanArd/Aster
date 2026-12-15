using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;
using DynamicIsland.Interop;

namespace DynamicIsland.Services;

/// <summary>A stretch of play, from the first 10 seconds in front to the game closing.</summary>
public sealed record GameSession(string Name, string? ExePath, DateTime StartedAt, bool Manual);

/// <summary>
/// Notices when a game is being played: the window in front belongs to a game library folder
/// (Steam, Epic, Riot, Roblox, Xbox, GOG), is a known game, or runs exclusive full screen.
/// A session starts after 10 seconds in front and ends when the game closes or after two
/// minutes of something else in front (a quick look at Discord doesn't end it).
/// </summary>
public sealed class GameWatcher : IDisposable
{
    private static readonly TimeSpan StartAfter = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan EndAfterAway = TimeSpan.FromMinutes(2);

    private static readonly string[] GameFolders =
    {
        @"\steamapps\common\",
        @"\epic games\",
        @"\riot games\",
        @"\roblox\versions\",
        @"\xboxgames\",
        @"\gog galaxy\games\",
        @"\ea games\",
        @"\ubisoft game launcher\games\",
        @"\battle.net\games\"
    };

    private static readonly HashSet<string> GameExes = new(StringComparer.OrdinalIgnoreCase)
    {
        "RobloxPlayerBeta.exe",
        "VALORANT-Win64-Shipping.exe",
        "League of Legends.exe",
        "Minecraft.Windows.exe",
        "GenshinImpact.exe",
        "StarRail.exe",
        "ZenlessZoneZero.exe",
        "FortniteClient-Win64-Shipping.exe",
        "cs2.exe",
        "dota2.exe",
        "r5apex.exe",
        "PUBG-Win64-Shipping.exe",
        "TslGame.exe",
        "osu!.exe",
        "GTA5.exe",
        "RDR2.exe",
        "eldenring.exe",
        "Overwatch.exe",
        "RocketLeague.exe"
    };

    /// <summary>Launchers and stores live next to games but aren't play.</summary>
    private static readonly HashSet<string> Launchers = new(StringComparer.OrdinalIgnoreCase)
    {
        "steam.exe",
        "steamwebhelper.exe",
        "EpicGamesLauncher.exe",
        "EpicWebHelper.exe",
        "RiotClientServices.exe",
        "RiotClientUx.exe",
        "RiotClientUxRender.exe",
        "RobloxPlayerLauncher.exe",
        "RobloxStudioBeta.exe",
        "GalaxyClient.exe",
        "EADesktop.exe",
        "upc.exe",
        "Battle.net.exe",
        "XboxPcApp.exe",
        "MinecraftLauncher.exe",
        "UnityCrashHandler64.exe",
        "CrashReportClient.exe"
    };

    private readonly DispatcherTimer _timer;
    private readonly Dictionary<uint, string?> _paths = new();
    private string? _candidatePath;
    private uint _candidatePid;
    private DateTime _candidateSince;
    private uint _sessionPid;
    private DateTime _lastInFront;

    public GameSession? Session { get; private set; }

    public event Action<GameSession>? Started;

    /// <summary>The session that ended and how long it lasted.</summary>
    public event Action<GameSession, TimeSpan>? Ended;

    public GameWatcher()
    {
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _timer.Tick += (_, _) => Poll();
    }

    public void Start() => _timer.Start();

    public void Stop()
    {
        _timer.Stop();
        _candidatePath = null;
    }

    /// <summary>Quick toggles: game mode on by hand, until switched off again.</summary>
    public void StartManual(string name = "Game", DateTime? startedAt = null, bool manual = true)
    {
        if (Session is not null)
        {
            return;
        }

        Session = new GameSession(name, null, startedAt ?? DateTime.Now, Manual: manual);
        _sessionPid = 0;
        _lastInFront = DateTime.Now;
        Started?.Invoke(Session);
    }

    public void EndSession(bool quiet = false)
    {
        if (Session is not { } session)
        {
            return;
        }

        Session = null;
        _sessionPid = 0;
        _candidatePath = null;
        if (!quiet)
        {
            Ended?.Invoke(session, DateTime.Now - session.StartedAt);
        }
    }

    // ───────────────────────── Matching (pure, tested) ─────────────────────────

    /// <summary>True for a game's executable, false for launchers and everything else.</summary>
    public static bool IsGamePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var exe = Path.GetFileName(path);
        if (Launchers.Contains(exe))
        {
            return false;
        }

        if (GameExes.Contains(exe))
        {
            return true;
        }

        var normalized = path.Replace('/', '\\');
        return GameFolders.Any(folder => normalized.Contains(folder, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>"RobloxPlayerBeta" → "Roblox"; otherwise the product name from the file.</summary>
    public static string FriendlyName(string path)
    {
        var exe = Path.GetFileNameWithoutExtension(path);
        if (exe.StartsWith("Roblox", StringComparison.OrdinalIgnoreCase))
        {
            return "Roblox";
        }

        if (exe.StartsWith("VALORANT", StringComparison.OrdinalIgnoreCase))
        {
            return "VALORANT";
        }

        if (exe.StartsWith("Minecraft", StringComparison.OrdinalIgnoreCase))
        {
            return "Minecraft";
        }

        var name = File.Exists(path) ? AppIdentity.NameFromExecutable(path) : exe;
        foreach (var suffix in new[] { "-Win64-Shipping", "-Win64", " Launcher" })
        {
            if (name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                name = name[..^suffix.Length];
            }
        }

        return string.IsNullOrWhiteSpace(name) ? exe : name.Trim();
    }

    // ───────────────────────── Polling ─────────────────────────

    private void Poll()
    {
        var now = DateTime.Now;
        var (pid, path) = ForegroundProcess();
        var isGame = path is not null && (IsGamePath(path) || RunningExclusiveFullscreen(pid));

        if (Session is { Manual: true })
        {
            return;
        }

        if (Session is { } session)
        {
            if (isGame)
            {
                _lastInFront = now;
            }

            if (_sessionPid != 0 && !ProcessAlive(_sessionPid))
            {
                EndSession();
            }
            else if (now - _lastInFront >= EndAfterAway)
            {
                EndSession();
            }

            return;
        }

        if (!isGame)
        {
            _candidatePath = null;
            return;
        }

        if (_candidatePid != pid || _candidatePath is null)
        {
            _candidatePid = pid;
            _candidatePath = path;
            _candidateSince = now;
            return;
        }

        if (now - _candidateSince < StartAfter)
        {
            return;
        }

        Session = new GameSession(FriendlyName(path!), path, _candidateSince, Manual: false);
        _sessionPid = pid;
        _lastInFront = now;
        DebugLog.Write($"game: started {Session.Name}");
        Started?.Invoke(Session);
    }

    private static bool RunningExclusiveFullscreen(uint pid)
    {
        if (pid == Environment.ProcessId)
        {
            return false;
        }

        try
        {
            return NativeMethods.SHQueryUserNotificationState(out var state) == 0 &&
                   state == NativeMethods.QUERY_USER_NOTIFICATION_STATE.QUNS_RUNNING_D3D_FULL_SCREEN;
        }
        catch
        {
            return false;
        }
    }

    private (uint Pid, string? Path) ForegroundProcess()
    {
        var hwnd = NativeMethods.GetForegroundWindow();
        if (hwnd == IntPtr.Zero || GetWindowThreadProcessId(hwnd, out var pid) == 0 || pid == 0)
        {
            return (0, null);
        }

        if (!_paths.TryGetValue(pid, out var path))
        {
            path = ProcessPath(pid);
            if (_paths.Count > 64)
            {
                _paths.Clear();
            }

            _paths[pid] = path;
        }

        return (pid, path);
    }

    private static string? ProcessPath(uint pid)
    {
        var handle = OpenProcess(ProcessQueryLimitedInformation, false, pid);
        if (handle == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            var buffer = new StringBuilder(1024);
            var size = (uint)buffer.Capacity;
            return QueryFullProcessImageName(handle, 0, buffer, ref size) ? buffer.ToString() : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    private static bool ProcessAlive(uint pid)
    {
        var handle = OpenProcess(Synchronize, false, pid);
        if (handle == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            return WaitForSingleObject(handle, 0) == WaitTimeout;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    public void Dispose() => _timer.Stop();

    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint Synchronize = 0x00100000;
    private const uint WaitTimeout = 0x00000102;

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inheritHandle, uint processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder name, ref uint size);

    [DllImport("kernel32.dll")]
    private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
}

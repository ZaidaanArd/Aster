using System.Windows;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>
/// Game mode: while a game is being played the island shrinks to the thin line, notifications
/// are kept for later instead of peeking, and the clipboard stays quiet. Volume and brightness
/// still show (handy mid-game). Afterwards one peek sums up the session and what came in.
/// </summary>
public partial class IslandView
{
    private static readonly TimeSpan GameSummaryAfter = TimeSpan.FromMinutes(5);

    private GameWatcher? _gameWatcher;
    private GameSession? _gameSession;
    private WeatherInfo? _weatherAtGameStart;

    /// <summary>The thin-line island: the user's setting, or a game being played.</summary>
    private bool Minimal => _settings.Current.MinimalNotch || _gameSession is not null;

    /// <summary>Notifications go to the Inbox without peeking (PC locked, or a game in front).</summary>
    private bool HoldingNotifications => _sessionLocked || _gameSession is not null;

    private void ApplyGameModeSettings()
    {
        if (_settings.Current.GameMode)
        {
            if (_gameWatcher is null)
            {
                _gameWatcher = new GameWatcher();
                _gameWatcher.Started += OnGameStarted;
                _gameWatcher.Ended += OnGameEnded;
            }

            _gameWatcher.Start();
            return;
        }

        if (_gameWatcher is not null)
        {
            _gameWatcher.EndSession(quiet: true);
            _gameWatcher.Stop();
        }
    }

    private void OnGameStarted(GameSession session)
    {
        DebugLog.Write($"game mode: on ({session.Name})");
        _gameSession = session;
        _weatherAtGameStart = _weatherInfo;
        if (_peekActive)
        {
            EndNotificationPresentation(animate: true);
        }

        HideToast();
        ApplySettings();
    }

    private void OnGameEnded(GameSession session, TimeSpan played)
    {
        DebugLog.Write($"game mode: off ({session.Name}, {played})");
        _gameSession = null;
        ApplySettings();
        if (!_initialized || played < GameSummaryAfter || _settings.Current.Silenced || MeetingActive)
        {
            return;
        }

        var name = session.Manual ? null : session.Name;
        var length = DescribePlayed(played);
        var caption = name is null ? $"PLAYED {length.ToUpperInvariant()}" : $"PLAYED {length.ToUpperInvariant()} \u00B7 {name.ToUpperInvariant()}";
        var missed = DescribeTimeAway(session.StartedAt, _weatherAtGameStart);
        var title = missed is null ? "GG!" : "Here's what came in";
        var body = missed ?? (name is null ? $"Played for {length}" : $"Played {name} for {length}");

        RunAfter(700, () => EnqueueNotification(new IslandNotification(
            -3,
            "Aster.GameMode",
            title,
            body,
            null,
            DateTime.Now,
            NotificationKind.Summary)
        {
            Caption = caption
        }));
    }

    public static string DescribePlayed(TimeSpan played) =>
        played.TotalHours >= 1
            ? played.Minutes == 0 ? $"{(int)played.TotalHours}h" : $"{(int)played.TotalHours}h {played.Minutes}m"
            : $"{Math.Max(1, (int)played.TotalMinutes)}m";

    private void ToggleGameModeByHand()
    {
        if (_gameWatcher is null)
        {
            return;
        }

        if (_gameSession is not null)
        {
            _gameWatcher.EndSession();
        }
        else
        {
            _gameWatcher.StartManual();
        }
    }

    private string GameModeTileState() =>
        !_settings.Current.GameMode ? "Off in Settings"
        : _gameSession is { Manual: true } ? "On"
        : _gameSession is { } session ? session.Name
        : "Auto";
}

using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>
/// Welcome back: while the PC is locked, notifications are still kept but don't peek (nobody
/// would see them). After 5+ minutes away, the mascot stretches awake and one summary peek
/// sums up what came in; clicking it opens the Inbox.
/// </summary>
public partial class IslandView
{
    private static readonly TimeSpan WelcomeBackAfter = TimeSpan.FromMinutes(5);

    private bool _sessionLocked;
    private DateTime? _lockedAt;
    private WeatherInfo? _weatherAtLock;
    private DateTime _stretchUntil = DateTime.MinValue;
    private TranslateTransform? _eyesHop;

    public void OnSessionLocked()
    {
        if (_sessionLocked)
        {
            return;
        }

        _sessionLocked = true;
        _lockedAt = DateTime.Now;
        _weatherAtLock = _weatherInfo;
    }

    public void OnSessionUnlocked()
    {
        var lockedAt = _lockedAt;
        _sessionLocked = false;
        _lockedAt = null;
        if (lockedAt is null || !_initialized)
        {
            return;
        }

        var away = DateTime.Now - lockedAt.Value;
        if (!_settings.Current.WelcomeBack || away < WelcomeBackAfter)
        {
            return;
        }

        StretchAwake();

        var summary = DescribeTimeAway(lockedAt.Value, _weatherAtLock);
        if (summary is null || _settings.Current.Silenced || MeetingActive)
        {
            return;
        }

        RunAfter(900, () => EnqueueNotification(new IslandNotification(
            -2,
            "Aster.WelcomeBack",
            "Welcome back",
            summary,
            null,
            DateTime.Now,
            NotificationKind.Summary)
        {
            AwayFor = away
        }));
    }

    /// <summary>
    /// "3 messages · 1 screenshot · Raining now", or null when nothing happened. At most three
    /// parts, most important first, so it fits on the peek's one line.
    /// </summary>
    private string? DescribeTimeAway(DateTime since, WeatherInfo? weatherBefore)
    {
        var missed = _notificationHistory.Where(n => n.Arrival >= since).ToList();
        var parts = new List<string>();

        var messages = missed.Count(n => n.Kind == NotificationKind.Windows);
        if (messages > 0)
        {
            parts.Add(messages == 1 ? "1 message" : $"{messages} messages");
        }

        var shots = missed.Count(n => n.Kind == NotificationKind.Screenshot);
        if (shots > 0)
        {
            parts.Add(shots == 1 ? "1 screenshot" : $"{shots} screenshots");
        }

        var downloads = missed.Count(n => n.Kind == NotificationKind.Download);
        if (downloads > 0)
        {
            parts.Add(downloads == 1 ? "1 download" : $"{downloads} downloads");
        }

        var now = _settings.Current.Weather ? _weatherInfo : null;
        var rainingNow = now is not null && WeatherService.IsRainy(now.Code);
        var rainedBefore = weatherBefore is not null && WeatherService.IsRainy(weatherBefore.Code);
        if (rainingNow && !rainedBefore)
        {
            parts.Add(now!.Code >= 95 ? "Storm outside" : "Raining now");
        }

        var timers = missed.Count(n => n.Kind == NotificationKind.Timer);
        if (timers > 0)
        {
            parts.Add(timers == 1 ? "1 timer done" : $"{timers} timers done");
        }

        var prayer = missed.FirstOrDefault(n => n.Kind == NotificationKind.Prayer);
        if (prayer is not null)
        {
            parts.Add(prayer.Title);
        }

        return parts.Count == 0 ? null : string.Join(" \u00B7 ", parts.Take(3));
    }

    /// <summary>
    /// Out of a doze: the closed lids pop open taller than usual, squash, settle, and the eyes hop,
    /// then a happy ^ ^. The idle logic holds off until the stretch is done.
    /// </summary>
    private void StretchAwake()
    {
        if (!_settings.Current.ShowMascot || Minimal || _compactMediaVisible ||
            FocusInPill || _expanded || _toastVisible || _peekActive || !IsVisible)
        {
            return;
        }

        ClearDoze();
        SetHappyVisual(false);
        _eyesShown = true;
        ClockText.BeginAnimation(OpacityProperty, null);
        ClockText.Opacity = 0;
        EyesCanvas.BeginAnimation(OpacityProperty, null);
        EyesCanvas.Opacity = 1;

        var spline = new KeySpline(0.3, 0, 0.3, 1);
        var tall = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(680) };
        tall.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.12, KeyTime.FromPercent(0)));
        tall.KeyFrames.Add(new SplineDoubleKeyFrame(1.3, KeyTime.FromPercent(0.4), spline));
        tall.KeyFrames.Add(new SplineDoubleKeyFrame(0.92, KeyTime.FromPercent(0.7), spline));
        tall.KeyFrames.Add(new SplineDoubleKeyFrame(1, KeyTime.FromPercent(1), spline));
        var wide = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(680) };
        wide.KeyFrames.Add(new SplineDoubleKeyFrame(0.86, KeyTime.FromPercent(0.4), spline));
        wide.KeyFrames.Add(new SplineDoubleKeyFrame(1.08, KeyTime.FromPercent(0.7), spline));
        wide.KeyFrames.Add(new SplineDoubleKeyFrame(1, KeyTime.FromPercent(1), spline));
        EyeLeftScale.BeginAnimation(ScaleTransform.ScaleYProperty, tall);
        EyeRightScale.BeginAnimation(ScaleTransform.ScaleYProperty, tall);
        EyeLeftScale.BeginAnimation(ScaleTransform.ScaleXProperty, wide);
        EyeRightScale.BeginAnimation(ScaleTransform.ScaleXProperty, wide);

        _eyesHop ??= new TranslateTransform();
        EyesCanvas.RenderTransform = _eyesHop;
        var hop = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(680) };
        hop.KeyFrames.Add(new SplineDoubleKeyFrame(-2.5, KeyTime.FromPercent(0.4), spline));
        hop.KeyFrames.Add(new SplineDoubleKeyFrame(0.5, KeyTime.FromPercent(0.7), spline));
        hop.KeyFrames.Add(new SplineDoubleKeyFrame(0, KeyTime.FromPercent(1), spline));
        _eyesHop.BeginAnimation(TranslateTransform.YProperty, hop);

        _stretchUntil = DateTime.Now.AddMilliseconds(760);
        // Awake and looking around for a while, not straight back to sleep.
        _lastActivity = DateTime.Now.AddSeconds(-8);
        RunAfter(700, () => TriggerMascotHappy(3));
    }
}

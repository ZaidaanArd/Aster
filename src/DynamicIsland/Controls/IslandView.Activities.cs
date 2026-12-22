using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>
/// Live activities layer of the island: split-pill bubble, notification peek/banner,
/// privacy indicator, Bluetooth toasts, shared-element album art and the glass sheen.
/// </summary>
public partial class IslandView
{
    private enum ActivityKind
    {
        None,
        Media,
        Focus,
        Timer,
        Prayer,
        Download
    }

    private const double BubbleSize = 38;
    private const double BubbleGap = 6;
    private const double BubbleTravel = BubbleSize + BubbleGap;
    private const double PeekWidth = 384;
    private const double PeekHeight = 64;
    private const int NotificationDurationMs = 5000;
    private const int MaxQueuedNotifications = 6;

    private static readonly Rect CompactArtRect = new(14, 8, 22, 22);
    private static readonly Brush PrivacyCameraBrush = new SolidColorBrush(Color.FromRgb(0x32, 0xD7, 0x4B));
    private static readonly Brush PrivacyMicBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0x9F, 0x0A));

    private readonly NotificationService _notifications;
    private readonly PrivacyService _privacy;
    private readonly BluetoothService _bluetooth;
    private readonly ScreenshotService _screenshots;
    private Point? _notificationPressPoint;
    private readonly DispatcherTimer _notificationTimer;
    private readonly List<IslandNotification> _notificationQueue = new();

    // Split pill
    private ActivityKind _bubbleActivity = ActivityKind.None;
    private bool _bubbleWanted;
    private double _bubbleOffset;
    private double _bubbleVelocity;
    private bool _bubbleSpringRunning;
    private long _bubbleLastTicks;
    private PanelMode? _expandModeOverride;

    // Notifications
    private IslandNotification? _currentNotification;
    private bool _peekActive;
    private bool _bannerActive;

    // Privacy
    private PrivacyUsage _privacyUsage = PrivacyUsage.None;

    // Hero art & sheen
    private bool _heroActive;
    private bool _sheenShown;

    /// <summary>Raised with (islandWidth, left, top, width, height, visible) in island-relative DIPs.</summary>
    public event Action<double, double, double, double, double, bool>? BubbleGeometryChanged;

    /// <summary>Hit-test rectangle of the split-pill bubble in island coordinates, if it is clickable.</summary>
    public Rect? BubbleHitRect =>
        _bubbleWanted && ActivityBubble.Visibility == Visibility.Visible && ActivityBubble.Opacity > 0.5
            ? new Rect(BubbleTranslate.X, 0, BubbleSize, BubbleSize)
            : null;

    // ───────────────────────── Activity resolution ─────────────────────────

    /// <summary>
    /// Ranks live activities: a running timer or focus session beats playing music, which beats
    /// an upcoming prayer, which beats paused things. The top two become pill + bubble.
    /// </summary>
    private (ActivityKind Primary, ActivityKind Secondary) ResolveActivities()
    {
#if DEBUG
        if (_debugQuiet)
        {
            return (ActivityKind.None, ActivityKind.None);
        }
#endif

        var candidates = new List<(ActivityKind Kind, double Score)>(4);
        if (_focus.ShowInPill)
        {
            candidates.Add((ActivityKind.Focus, _focus.IsRunning ? 3.0 : 1.0));
        }

        if (_timers.Soonest is { } timer)
        {
            candidates.Add((ActivityKind.Timer, timer.IsPaused ? 0.9 : 3.1));
        }

        if (_snapshot is not null)
        {
            candidates.Add((ActivityKind.Media, _snapshot.IsPlaying ? 2.0 : 0.5));
        }

        if (PrayerActivityActive)
        {
            candidates.Add((ActivityKind.Prayer, 1.5));
        }

        if (ShownDownload is not null)
        {
            candidates.Add((ActivityKind.Download, 2.5));
        }

        if (candidates.Count == 0)
        {
            return (ActivityKind.None, ActivityKind.None);
        }

        candidates.Sort((a, b) => b.Score.CompareTo(a.Score));
        return (candidates[0].Kind, candidates.Count > 1 ? candidates[1].Kind : ActivityKind.None);
    }

    /// <summary>True when the pill shows a text activity (focus, timer, prayer) in the clock slot.</summary>
    private bool FocusInPill => ResolveActivities().Primary is ActivityKind.Focus or ActivityKind.Timer or ActivityKind.Prayer or ActivityKind.Download;

    // ───────────────────────── Split pill bubble ─────────────────────────

    private void UpdateBubble()
    {
        if (!_initialized)
        {
            return;
        }

        var (_, secondary) = ResolveActivities();
        var want = secondary != ActivityKind.None &&
                   _settings.Current.SplitPill &&
                   !Minimal &&
                   !_expanded &&
                   !_peekActive &&
                   IsVisible;

        if (secondary != ActivityKind.None)
        {
            _bubbleActivity = secondary;
            UpdateBubbleContent();
        }

        if (!want || secondary != ActivityKind.Download)
        {
            // A spinning ring nobody sees would keep the render loop busy.
            SetBubbleSpin(false);
        }

        if (want == _bubbleWanted)
        {
            return;
        }

        _bubbleWanted = want;
        if (want)
        {
            ActivityBubble.Visibility = Visibility.Visible;
        }

        StartBubbleSpring();
    }

    private void UpdateBubbleContent()
    {
        double ratio;
        SetBubbleSpin(_bubbleActivity == ActivityKind.Download);
        if (_bubbleActivity == ActivityKind.Download && ShownDownload is { } download)
        {
            ratio = 0.28;
            SetDownloadBubble(download);
        }
        else if (_bubbleActivity == ActivityKind.Focus)
        {
            var total = _focus.Duration.TotalSeconds;
            ratio = total > 0 ? 1 - Math.Clamp(_focus.Remaining.TotalSeconds / total, 0, 1) : 0;
            var brush = _focus.IsRunning ? FocusBrush : FocusPausedBrush;
            BubbleRing.Stroke = brush;
            BubbleGlyph.Text = "";
            BubbleGlyph.Foreground = brush;
            BubbleGlyph.Visibility = Visibility.Visible;
            BubbleArt.Visibility = Visibility.Collapsed;
            ActivityBubble.ToolTip = $"Focus · {FormatTime(_focus.Remaining)} left";
        }
        else if (_bubbleActivity == ActivityKind.Media && _snapshot is not null)
        {
            var duration = _snapshot.Duration.TotalMilliseconds;
            ratio = duration > 0 ? Math.Clamp(_media.EstimatedPosition.TotalMilliseconds / duration, 0, 1) : 0;
            BubbleRing.Stroke = _accentBrush;
            var hasArt = _snapshot.Artwork is not null;
            BubbleArtBrush.ImageSource = _snapshot.Artwork;
            BubbleArt.Visibility = hasArt ? Visibility.Visible : Visibility.Collapsed;
            BubbleArt.Opacity = _snapshot.IsPlaying ? 1 : 0.55;
            BubbleGlyph.Text = _snapshot.IsPlaying ? "" : "";
            BubbleGlyph.Foreground = WhiteBrush;
            BubbleGlyph.Visibility = hasArt ? Visibility.Collapsed : Visibility.Visible;
            ActivityBubble.ToolTip = _snapshot.Title;
        }
        else if (_bubbleActivity == ActivityKind.Timer && _timers.Soonest is { } timer)
        {
            ratio = timer.Progress;
            BubbleRing.Stroke = TimerBrush;
            BubbleGlyph.Text = "\uE823";
            BubbleGlyph.Foreground = TimerBrush;
            BubbleGlyph.Visibility = Visibility.Visible;
            BubbleArt.Visibility = Visibility.Collapsed;
            ActivityBubble.ToolTip = $"{timer.Name} \u00B7 {TimersView.Format(timer.Remaining)} left";
        }
        else if (_bubbleActivity == ActivityKind.Prayer && _nextPrayer is { } prayer)
        {
            var window = TimeSpan.FromMinutes(PrayerCountdownMinutes).TotalSeconds;
            ratio = Math.Clamp(1 - (prayer.Time - DateTime.Now).TotalSeconds / window, 0, 1);
            BubbleRing.Stroke = PrayerBrush;
            BubbleGlyph.Text = "\uE708";
            BubbleGlyph.Foreground = PrayerBrush;
            BubbleGlyph.Visibility = Visibility.Visible;
            BubbleArt.Visibility = Visibility.Collapsed;
            ActivityBubble.ToolTip = $"{prayer.Name} {prayer.Time:HH:mm}";
        }
        else
        {
            return;
        }

        BubbleRing.Data = BuildRingArc(ratio, BubbleSize / 2, 16);
    }

    private static Geometry? BuildRingArc(double ratio, double center, double radius)
    {
        if (ratio <= 0.002)
        {
            return null;
        }

        if (ratio >= 0.998)
        {
            var full = new EllipseGeometry(new Point(center, center), radius, radius);
            full.Freeze();
            return full;
        }

        var angle = ratio * 2 * Math.PI - Math.PI / 2;
        var start = new Point(center, center - radius);
        var end = new Point(center + radius * Math.Cos(angle), center + radius * Math.Sin(angle));
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(start, false, false);
            ctx.ArcTo(end, new Size(radius, radius), 0, ratio > 0.5, SweepDirection.Clockwise, true, true);
        }

        geometry.Freeze();
        return geometry;
    }

    private void StartBubbleSpring()
    {
        if (_bubbleSpringRunning)
        {
            return;
        }

        _bubbleSpringRunning = true;
        _bubbleLastTicks = 0;
        CompositionTarget.Rendering += OnBubbleRendering;
    }

    private void StopBubbleSpring()
    {
        if (!_bubbleSpringRunning)
        {
            return;
        }

        _bubbleSpringRunning = false;
        CompositionTarget.Rendering -= OnBubbleRendering;
    }

    private void OnBubbleRendering(object? sender, EventArgs e)
    {
        var now = Stopwatch.GetTimestamp();
        if (_bubbleLastTicks == 0)
        {
            _bubbleLastTicks = now;
            return;
        }

        var dt = Math.Min((now - _bubbleLastTicks) / (double)Stopwatch.Frequency, 0.05);
        _bubbleLastTicks = now;

        var target = _bubbleWanted ? BubbleTravel : 0;
        var damping = _settings.Current.BouncySpring ? 14.5 : 21.0;
        var settled = Step(ref _bubbleOffset, ref _bubbleVelocity, target, dt, 230, damping);
        ApplyBubbleTransform();

        if (!settled)
        {
            return;
        }

        StopBubbleSpring();
        if (!_bubbleWanted)
        {
            ActivityBubble.Visibility = Visibility.Collapsed;
            ApplyBubbleTransform();
        }
    }

    /// <summary>Positions the bubble relative to the live pill width (also called every island spring frame).</summary>
    private void ApplyBubbleTransform()
    {
        var t = _bubbleOffset / BubbleTravel;
        var clamped = Math.Clamp(t, 0, 1);

        // Born inside the pill's right edge, then drips outward with squash & stretch.
        BubbleTranslate.X = _currentWidth - BubbleSize + _bubbleOffset;
        var stretch = Math.Clamp(Math.Abs(_bubbleVelocity) / 900.0, 0, 0.2);
        var scale = 0.5 + 0.5 * clamped;
        BubbleScale.ScaleX = scale * (1 + stretch);
        BubbleScale.ScaleY = scale * (1 - stretch * 0.55);
        ActivityBubble.Opacity = Math.Clamp(t * 1.8, 0, 1);
        NotifyBubbleGeometry();
    }

    private void NotifyBubbleGeometry()
    {
        var visible = ActivityBubble.Visibility == Visibility.Visible && ActivityBubble.Opacity > 0.02;
        var width = BubbleSize * BubbleScale.ScaleX;
        var height = BubbleSize * BubbleScale.ScaleY;
        var left = BubbleTranslate.X + (BubbleSize - width) / 2;
        var top = (_settings.Current.FloatingIsland ? 10.0 : 0.0) + (BubbleSize - height) / 2;
        BubbleGeometryChanged?.Invoke(_currentWidth, left, top, width, height, visible);
    }

    private void OnBubbleClick(object sender, MouseButtonEventArgs e)
    {
        if (!_bubbleWanted)
        {
            return;
        }

        if (_bubbleActivity == ActivityKind.Download && ShownDownload is { } download)
        {
            e.Handled = true;
            RevealFile(download.TempPath);
            return;
        }

        _hoverSuppressed = false;
        _lastActivity = DateTime.Now;
        Wake();
        _expandModeOverride = _bubbleActivity switch
        {
            ActivityKind.Focus => PanelMode.Focus,
            ActivityKind.Timer => PanelMode.Focus,
            ActivityKind.Media => PanelMode.Music,
            _ => null
        };
        ShowTimersView(_bubbleActivity == ActivityKind.Timer);
        SetExpanded(true);
        e.Handled = true;
    }

    // ───────────────────────── Shared-element album art ─────────────────────────

    private void BeginHero(bool expanding)
    {
        EndHero();
        if (Minimal || _mode != PanelMode.Music || _snapshot?.Artwork is null)
        {
            return;
        }

        // Expanding: only when the pill was showing the now-playing art.
        // Collapsing: only when the pill is about to show it again.
        var pillShowsMedia = expanding
            ? _compactMediaVisible
            : ResolveActivities().Primary == ActivityKind.Media;
        if (!pillShowsMedia)
        {
            return;
        }

        HeroArtBrush.ImageSource = _snapshot.Artwork;
        _heroActive = true;
        HeroArt.Visibility = Visibility.Visible;
        CompactArtBorder.Visibility = Visibility.Hidden;
        ArtBorder.Visibility = Visibility.Hidden;
        UpdateHero(expanding ? 0 : 1);
    }

    private void UpdateHero(double progress)
    {
        if (!_heroActive)
        {
            return;
        }

        if (_mode != PanelMode.Music)
        {
            EndHero();
            return;
        }

        Rect to;
        try
        {
            to = ArtBorder.IsVisible || ArtBorder.Visibility == Visibility.Hidden
                ? ArtBorder.TransformToAncestor(IslandContentGrid).TransformBounds(new Rect(0, 0, ArtBorder.Width, ArtBorder.Height))
                : CompactArtRect;
        }
        catch
        {
            to = CompactArtRect;
        }

        var p = Math.Clamp(progress, 0, 1);
        var eased = 1 - Math.Pow(1 - p, 2.2);
        var x = Lerp(CompactArtRect.X, to.X, eased);
        var y = Lerp(CompactArtRect.Y, to.Y, eased);
        var w = Lerp(CompactArtRect.Width, to.Width, eased);
        var h = Lerp(CompactArtRect.Height, to.Height, eased);

        HeroArt.Width = Math.Max(1, w);
        HeroArt.Height = Math.Max(1, h);
        HeroArtTranslate.X = x;
        HeroArtTranslate.Y = y;
        HeroArt.CornerRadius = new CornerRadius(Lerp(7, 20, eased));
    }

    private void EndHero()
    {
        if (!_heroActive)
        {
            return;
        }

        _heroActive = false;
        HeroArt.Visibility = Visibility.Collapsed;
        CompactArtBorder.Visibility = Visibility.Visible;
        ArtBorder.Visibility = Visibility.Visible;
    }

    private static double Lerp(double from, double to, double t) => from + (to - from) * t;

    // ───────────────────────── Glass sheen ─────────────────────────

    private bool SheenAllowed =>
        _settings.Current.GlassSheen &&
        _settings.Current.ResolveSurfaceTheme() != "PureOled" &&
        (_expanded || _peekActive || !Minimal);

    private void OnSheenMouseMove(object sender, MouseEventArgs e)
    {
        if (!SheenAllowed)
        {
            if (_sheenShown)
            {
                HideSheen();
            }

            return;
        }

        var point = e.GetPosition(IslandContentGrid);
        var x = point.X - GlassSheen.Width / 2;
        var y = point.Y - GlassSheen.Height / 2;

        if (!_sheenShown)
        {
            _sheenShown = true;
            GlassSheenTranslate.BeginAnimation(TranslateTransform.XProperty, null);
            GlassSheenTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            GlassSheenTranslate.X = x;
            GlassSheenTranslate.Y = y;
            Animate(GlassSheen, OpacityProperty, _expanded ? 1.0 : 0.75, 260);
            return;
        }

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        GlassSheenTranslate.BeginAnimation(
            TranslateTransform.XProperty,
            new DoubleAnimation(x, TimeSpan.FromMilliseconds(320)) { EasingFunction = ease });
        GlassSheenTranslate.BeginAnimation(
            TranslateTransform.YProperty,
            new DoubleAnimation(y, TimeSpan.FromMilliseconds(320)) { EasingFunction = ease });
    }

    private void OnSheenMouseLeave(object sender, MouseEventArgs e) => HideSheen();

    private void HideSheen()
    {
        _sheenShown = false;
        Animate(GlassSheen, OpacityProperty, 0, 420);
    }

    // ───────────────────────── Notifications ─────────────────────────

    private void OnNotificationReceived(IslandNotification notification)
    {
        Dispatcher.BeginInvoke(new Action(() => EnqueueNotification(notification)));
    }

    private void EnqueueNotification(IslandNotification notification)
    {
        if (!_initialized || !IsVisible)
        {
            return;
        }

        if (_settings.Current.Silenced && notification.Kind is NotificationKind.Windows or NotificationKind.Screenshot or NotificationKind.Download)
        {
            return;
        }

        if (notification.Kind == NotificationKind.Windows)
        {
            if (!_settings.Current.NotificationsEnabled)
            {
                return;
            }

            if (_focus.IsRunning && !_settings.Current.NotificationsDuringFocus)
            {
                return;
            }

            if (IsOwnApp(notification.AppId) || IsMuted(notification.AppId))
            {
                return;
            }

            var app = AppIdentity.FromAumid(notification.AppId);
            _notifications.RememberApp(notification.AppId, app.Name);
        }

        if (notification.Kind != NotificationKind.Summary)
        {
            RecordNotificationHistory(notification);
        }

        if (HoldingNotifications)
        {
            // Locked or playing: keep it in the Inbox for the round-up afterwards instead of peeking.
            return;
        }

        if (_currentNotification is null)
        {
            if (!TrySurpriseBeforePeek(notification))
            {
                PresentNotification(notification, replacing: false);
            }

            return;
        }

        _notificationQueue.Add(notification);
        if (_notificationQueue.Count > MaxQueuedNotifications)
        {
            _notificationQueue.RemoveAt(0);
        }

        UpdateNotificationQueueBadge();
    }

    private static bool IsOwnApp(string appId) =>
        appId.EndsWith("Aster.exe", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(appId, "Aster", StringComparison.OrdinalIgnoreCase);

    private bool IsMuted(string appId) =>
        _settings.Current.NotificationMutedApps.Any(m => string.Equals(m, appId, StringComparison.OrdinalIgnoreCase));

    private void PresentNotification(IslandNotification notification, bool replacing)
    {
        _currentNotification = notification;
        PopulateNotification(notification);
        PulseGlow(notification);

        var banner = _expanded;
        if (banner)
        {
            if (_peekActive)
            {
                EndPeekShape();
            }

            ConfigureCardAsBanner();
            if (!_bannerActive || !replacing)
            {
                _bannerActive = true;
                NotificationCard.Visibility = Visibility.Visible;
                NotificationCardTranslate.BeginAnimation(
                    TranslateTransform.YProperty,
                    new DoubleAnimation(-70, 0, TimeSpan.FromMilliseconds(420))
                    {
                        EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 }
                    });
                Animate(NotificationCard, OpacityProperty, 1, 200);
            }
        }
        else
        {
            if (_bannerActive)
            {
                _bannerActive = false;
            }

            ConfigureCardAsPeek();
            if (!_peekActive)
            {
                BeginPeekShape();
                NotificationCardTranslate.BeginAnimation(TranslateTransform.YProperty, null);
                NotificationCardTranslate.Y = 0;
                NotificationCard.Visibility = Visibility.Visible;
                NotificationCard.Opacity = 0;
                var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220))
                {
                    BeginTime = TimeSpan.FromMilliseconds(110),
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                NotificationCard.BeginAnimation(OpacityProperty, fade);
            }
        }

        if (replacing)
        {
            // Next notification slides up into place inside the same surface.
            NotificationContentTranslate.BeginAnimation(
                TranslateTransform.YProperty,
                new DoubleAnimation(16, 0, TimeSpan.FromMilliseconds(300))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                });
            NotificationContent.BeginAnimation(
                OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(240)));
            BlurIn(NotificationContent);
        }

        UpdateNotificationQueueBadge();
        _notificationTimer.Stop();
        _notificationTimer.Interval = TimeSpan.FromMilliseconds(NotificationDurationMs);
        _notificationTimer.Start();
    }

    private void PopulateNotification(IslandNotification notification)
    {
        UpdateNotificationAction(notification);
        if (notification.Kind == NotificationKind.Download)
        {
            PopulateDownloadNotification(notification);
            return;
        }

        if (notification.Kind == NotificationKind.Screenshot)
        {
            NotificationAppText.Text = "SCREENSHOT";
            NotificationTimeText.Text = "now";
            NotificationTitleText.Text = notification.Title;
            NotificationBodyText.Text = notification.Body;
            NotificationBodyText.Visibility = Visibility.Visible;
            NotificationAvatar.CornerRadius = new CornerRadius(9);
            NotificationAvatarImage.Source = LoadImage(notification.ImagePath);
            NotificationAvatarGlyph.Text = "\uE722";
            NotificationAvatarGlyph.Visibility = NotificationAvatarImage.Source is null ? Visibility.Visible : Visibility.Collapsed;
            NotificationBadge.Visibility = Visibility.Collapsed;
            NotificationCard.ToolTip = "Click to open \u00B7 Drag to share";
            return;
        }

        if (notification.Kind == NotificationKind.Summary)
        {
            NotificationAppText.Text = notification.Caption
                ?? (notification.AwayFor is TimeSpan away ? $"AWAY {DescribeAway(away)}" : "WELCOME BACK");
            NotificationTimeText.Text = "now";
            NotificationTitleText.Text = notification.Title;
            NotificationBodyText.Text = notification.Body;
            NotificationBodyText.Visibility = Visibility.Visible;
            NotificationAvatar.CornerRadius = new CornerRadius(19);
            NotificationAvatarImage.Source = null;
            NotificationAvatarGlyph.Text = "\uE76E";
            NotificationAvatarGlyph.Visibility = Visibility.Visible;
            NotificationBadge.Visibility = Visibility.Collapsed;
            NotificationCard.ToolTip = "Click to see what came in";
            return;
        }

        if (notification.Kind is NotificationKind.Timer or NotificationKind.Prayer)
        {
            var isTimer = notification.Kind == NotificationKind.Timer;
            NotificationAppText.Text = isTimer ? "TIMER" : "PRAYER";
            NotificationTimeText.Text = "now";
            NotificationTitleText.Text = notification.Title;
            NotificationBodyText.Text = notification.Body;
            NotificationBodyText.Visibility = Visibility.Visible;
            NotificationAvatar.CornerRadius = new CornerRadius(19);
            NotificationAvatarImage.Source = null;
            NotificationAvatarGlyph.Text = isTimer ? "\uE823" : "\uE708";
            NotificationAvatarGlyph.Visibility = Visibility.Visible;
            NotificationBadge.Visibility = Visibility.Collapsed;
            NotificationCard.ToolTip = "Click to dismiss";
            return;
        }

        NotificationAvatarGlyph.Text = "\uEA8F";
        var app = AppIdentity.FromAumid(notification.AppId);
        var preview = _settings.Current.NotificationPreview && !MeetingActive;

        NotificationAppText.Text = app.Name.ToUpperInvariant();
        NotificationTimeText.Text = DescribeAge(notification.Arrival);
        NotificationTitleText.Text = preview ? notification.Title : app.Name;
        NotificationBodyText.Text = preview
            ? notification.Body
            : "New notification";
        NotificationBodyText.Visibility = string.IsNullOrWhiteSpace(NotificationBodyText.Text)
            ? Visibility.Collapsed
            : Visibility.Visible;

        var avatar = preview ? LoadImage(notification.ImagePath) : null;
        if (avatar is not null)
        {
            NotificationAvatar.CornerRadius = new CornerRadius(19);
            NotificationAvatarImage.Source = avatar;
            NotificationAvatarGlyph.Visibility = Visibility.Collapsed;
            NotificationBadgeImage.Source = app.Icon;
            NotificationBadge.Visibility = app.Icon is null ? Visibility.Collapsed : Visibility.Visible;
        }
        else
        {
            NotificationAvatar.CornerRadius = new CornerRadius(11);
            NotificationAvatarImage.Source = app.Icon;
            NotificationAvatarGlyph.Visibility = app.Icon is null ? Visibility.Visible : Visibility.Collapsed;
            NotificationBadge.Visibility = Visibility.Collapsed;
        }

        NotificationCard.ToolTip = $"{app.Name} · Click to open · Right-click to mute";
    }

    private static string DescribeAway(TimeSpan away) =>
        away.TotalHours >= 1
            ? $"{(int)away.TotalHours} H {away.Minutes} MIN"
            : $"{Math.Max(1, (int)away.TotalMinutes)} MIN";

    private static string DescribeAge(DateTime arrival)
    {
        var age = DateTime.Now - arrival;
        return age.TotalSeconds < 50 ? "now" : $"{Math.Max(1, (int)age.TotalMinutes)}m ago";
    }

    internal static ImageSource? LoadImage(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return null;
        }

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            image.DecodePixelWidth = 76;
            image.UriSource = new Uri(path, UriKind.Absolute);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }

    private void UpdateNotificationQueueBadge()
    {
        var count = _notificationQueue.Count;
        NotificationQueueBadge.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        NotificationQueueText.Text = $"+{count}";
    }

    private void ConfigureCardAsPeek()
    {
        NotificationCard.HorizontalAlignment = HorizontalAlignment.Stretch;
        NotificationCard.Width = double.NaN;
        NotificationCard.Height = PeekHeight;
        NotificationCard.Margin = new Thickness(0);
        NotificationCard.Padding = new Thickness(13, 0, 10, 0);
        NotificationCard.Background = Brushes.Transparent;
        NotificationCard.BorderThickness = new Thickness(0);
    }

    private void ConfigureCardAsBanner()
    {
        NotificationCard.HorizontalAlignment = HorizontalAlignment.Center;
        NotificationCard.Width = PeekWidth - 16;
        NotificationCard.Height = 58;
        NotificationCard.Margin = new Thickness(0, 8, 0, 0);
        NotificationCard.Padding = new Thickness(11, 0, 8, 0);
        NotificationCard.Background = LyricsCard.Background;
        NotificationCard.BorderBrush = new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF));
        NotificationCard.BorderThickness = new Thickness(1);
    }

    private void BeginPeekShape()
    {
        // A notification takes over the pill: cancel any small toast first.
        if (_toastVisible)
        {
            _toastTimer.Stop();
            _toastToken++;
            ToastBorder.BeginAnimation(OpacityProperty, null);
            ToastBorder.Opacity = 0;
            ToastBorder.Visibility = Visibility.Collapsed;
            _toastVisible = false;
            _toastClick = null;
        }

        _minimalToastExpanded = false;
        _peekActive = true;
        _equalizerTimer.Stop();
        UpdateBubble();

        _targetWidth = PeekWidth;
        _targetHeight = PeekHeight;
        UpdateShape();
        SetSpringProfile(cameraBounce: true);
        StartSpring();
    }

    private void EndPeekShape()
    {
        if (!_peekActive)
        {
            return;
        }

        _peekActive = false;
        StopGlow();
        NotificationCard.BeginAnimation(OpacityProperty, null);
        NotificationCard.Opacity = 0;
        NotificationCard.Visibility = Visibility.Collapsed;
    }

    private void OnNotificationTimerTick()
    {
        if (NotificationCard.IsMouseOver)
        {
            // Reading it: hold, then give a short grace period once the cursor leaves.
            _notificationTimer.Interval = TimeSpan.FromMilliseconds(1800);
            return;
        }

        DismissCurrentNotification();
    }

    private void DismissCurrentNotification()
    {
        _notificationTimer.Stop();

        if (_notificationQueue.Count > 0)
        {
            var next = _notificationQueue[0];
            _notificationQueue.RemoveAt(0);
            PresentNotification(next, replacing: true);
            return;
        }

        EndNotificationPresentation(animate: true);
    }

    private void EndNotificationPresentation(bool animate)
    {
        _notificationTimer.Stop();
        _currentNotification = null;
        _notificationQueue.Clear();

        if (_bannerActive)
        {
            _bannerActive = false;
            if (animate)
            {
                var slide = new DoubleAnimation(0, -70, TimeSpan.FromMilliseconds(260))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
                };
                slide.Completed += (_, _) =>
                {
                    if (_currentNotification is null)
                    {
                        NotificationCard.Visibility = Visibility.Collapsed;
                    }
                };
                NotificationCardTranslate.BeginAnimation(TranslateTransform.YProperty, slide);
                Animate(NotificationCard, OpacityProperty, 0, 220);
            }
            else
            {
                NotificationCard.BeginAnimation(OpacityProperty, null);
                NotificationCard.Opacity = 0;
                NotificationCard.Visibility = Visibility.Collapsed;
            }
        }

        if (_peekActive)
        {
            _peekActive = false;
            if (animate)
            {
                var fade = new DoubleAnimation(NotificationCard.Opacity, 0, TimeSpan.FromMilliseconds(140));
                fade.Completed += (_, _) =>
                {
                    if (_currentNotification is null)
                    {
                        NotificationCard.Visibility = Visibility.Collapsed;
                    }
                };
                NotificationCard.BeginAnimation(OpacityProperty, fade);
            }
            else
            {
                NotificationCard.BeginAnimation(OpacityProperty, null);
                NotificationCard.Opacity = 0;
                NotificationCard.Visibility = Visibility.Collapsed;
            }

            if (!_expanded)
            {
                _targetWidth = _collapsedWidth;
                _targetHeight = _collapsedHeight;
                UpdateShape();
                SetSpringProfile(cameraBounce: false);
                StartSpring();
            }

            UpdateCompactVisual(animate: false);
            UpdateEqualizerTimer();
            UpdateIdleVisual();
        }
    }

    private void OnNotificationClick(object sender, MouseButtonEventArgs e)
    {
        var current = _currentNotification;
        if (current is null)
        {
            return;
        }

        e.Handled = true;
        if (current.Kind == NotificationKind.Summary)
        {
            DismissCurrentNotification();
            OpenInbox();
            return;
        }

        if (current.Kind == NotificationKind.Screenshot)
        {
            OpenFile(current.ImagePath);
        }
        else if (current.Kind == NotificationKind.Download)
        {
            RevealFile(current.ImagePath);
        }
        else if (current.Kind == NotificationKind.Windows)
        {
            OpenNotificationApp(current.AppId);
        }

        DismissCurrentNotification();
    }

    private void OnNotificationCloseClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        DismissCurrentNotification();
    }

    private void OnNotificationRightClick(object sender, MouseButtonEventArgs e)
    {
        var current = _currentNotification;
        if (current is null)
        {
            return;
        }

        e.Handled = true;
        if (current.Kind != NotificationKind.Windows)
        {
            DismissCurrentNotification();
            return;
        }

        var appId = current.AppId;
        if (!IsMuted(appId))
        {
            _settings.Current.NotificationMutedApps.Add(appId);
            _settings.Save();
        }

        _notificationQueue.RemoveAll(n => string.Equals(n.AppId, appId, StringComparison.OrdinalIgnoreCase));
        var name = AppIdentity.FromAumid(appId).Name;
        DismissCurrentNotification();
        RunAfter(450, () => ShowToast("", $"Muted {name}", null, 2200));
    }

    private static void OpenNotificationApp(string appId)
    {
        if (string.IsNullOrWhiteSpace(appId) || appId.IndexOfAny(new[] { '"', '\r', '\n' }) >= 0)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"shell:AppsFolder\\{appId}")
            {
                UseShellExecute = false
            });
        }
        catch (Exception ex)
        {
            DebugLog.Write($"notifications: open app failed {ex.Message}");
        }
    }

    private static void OpenFile(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            DebugLog.Write($"screenshots: open failed {ex.Message}");
        }
    }

    // ───────────────────────── Screenshots ─────────────────────────

    private void OnScreenshotCaptured(string path)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!_initialized)
            {
                return;
            }

            var toShelf = _settings.Current.ScreenshotToShelf;
            if (toShelf)
            {
                _shelfView.AddPaths(new[] { path });
            }

            // Read it now so "Copy text" is ready by the time anyone looks (also for the Inbox).
            ReadScreenshotText(path);

            if (MeetingActive)
            {
                // Someone may be watching your screen: keep the screenshot quietly on the Shelf.
                return;
            }

            EnqueueNotification(new IslandNotification(
                -1,
                "Aster.Screenshot",
                "Screenshot captured",
                toShelf ? "Saved to Shelf \u00B7 Drag to share" : "Drag to share \u00B7 Click to open",
                path,
                DateTime.Now,
                NotificationKind.Screenshot));
        }));
    }

    private void OnNotificationMouseDown(object sender, MouseButtonEventArgs e)
    {
        _notificationPressPoint = _currentNotification?.Kind is NotificationKind.Screenshot or NotificationKind.Download && !PressedNotificationAction(e)
            ? e.GetPosition(NotificationCard)
            : null;
    }

    private void OnNotificationMouseMove(object sender, MouseEventArgs e)
    {
        if (_notificationPressPoint is not Point start ||
            e.LeftButton != MouseButtonState.Pressed ||
            _currentNotification?.ImagePath is not string path ||
            !File.Exists(path))
        {
            return;
        }

        var delta = e.GetPosition(NotificationCard) - start;
        if (Math.Abs(delta.X) < 6 && Math.Abs(delta.Y) < 6)
        {
            return;
        }

        _notificationPressPoint = null;
        _notificationTimer.Stop();
        try
        {
            DragDrop.DoDragDrop(NotificationCard, new DataObject(DataFormats.FileDrop, new[] { path }), DragDropEffects.Copy);
        }
        catch (Exception ex)
        {
            DebugLog.Write($"screenshots: drag failed {ex.Message}");
        }

        DismissCurrentNotification();
    }

    private void RunAfter(int milliseconds, Action action)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            action();
        };
        timer.Start();
    }

    // ───────────────────────── Privacy indicator ─────────────────────────

    private void OnPrivacyChanged(PrivacyUsage usage)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            var previous = _privacyUsage;
            _privacyUsage = usage;
            UpdatePrivacyIndicator();

            var meetingNow = MeetingActive;
            var meetingStarted = meetingNow && !_meetingWasActive;
            _meetingWasActive = meetingNow;
            UpdateMeetingVisual();
            if (meetingStarted && _initialized)
            {
                var app = usage.CameraApps.Concat(usage.MicApps).FirstOrDefault()?.Name ?? "Call";
                ShowToast(usage.CameraInUse ? "\uE714" : "\uE720", $"{app} \u00B7 meeting mode on", null, 2800);
                return;
            }

            if (!_settings.Current.PrivacyIndicator || !_initialized)
            {
                return;
            }

            var newCamera = usage.CameraApps.FirstOrDefault(a => previous.CameraApps.All(p => p.Key != a.Key));
            var newMic = usage.MicApps.FirstOrDefault(a => previous.MicApps.All(p => p.Key != a.Key));
            if (newCamera is not null)
            {
                ShowToast("", $"{newCamera.Name} · using camera", null, 2600);
            }
            else if (newMic is not null)
            {
                ShowToast("", $"{newMic.Name} · using microphone", null, 2600);
            }
        }));
    }

    private void UpdatePrivacyIndicator()
    {
        if (!_initialized)
        {
            return;
        }

        var enabled = _settings.Current.PrivacyIndicator;
        var camera = enabled && _privacyUsage.CameraInUse;
        var mic = enabled && _privacyUsage.MicInUse;
        var show = camera || mic;

        var brush = camera ? PrivacyCameraBrush : PrivacyMicBrush;
        PrivacyDot.Fill = brush;
        PrivacyDotGlow.Color = ((SolidColorBrush)brush).Color;
        PrivacyDot.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        Animate(PrivacyDot, OpacityProperty, show ? 1 : 0, 220);
        CompactMedia.Margin = new Thickness(14, 0, show ? 24 : 14, 0);

        UpdateHeaderCameraDot(_mode == PanelMode.Camera && _expanded && IsVisible);
    }

    private string? DescribePrivacyUsage()
    {
        if (!_settings.Current.PrivacyIndicator)
        {
            return null;
        }

        var parts = new List<string>();
        if (_privacyUsage.CameraInUse)
        {
            parts.Add("Camera: " + string.Join(", ", _privacyUsage.CameraApps.Select(a => a.Name)));
        }

        if (_privacyUsage.MicInUse)
        {
            parts.Add("Microphone: " + string.Join(", ", _privacyUsage.MicApps.Select(a => a.Name)));
        }

        return parts.Count == 0 ? null : string.Join("\n", parts);
    }

    // ───────────────────────── Bluetooth ─────────────────────────

    private void OnBluetoothChanged(BluetoothEvent change)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!_initialized || !_settings.Current.BluetoothToast || _settings.Current.Silenced || MeetingActive)
            {
                return;
            }

            var glyph = change.Kind switch
            {
                BluetoothDeviceKind.Audio => "",
                BluetoothDeviceKind.Keyboard => "",
                BluetoothDeviceKind.Mouse => "",
                BluetoothDeviceKind.Phone => "",
                _ => ""
            };
            // The toast's track doubles as the battery gauge when the headset reports one.
            var state = change.Connected ? "Connected" : "Disconnected";
            ShowToast(glyph, $"{change.Name} · {state}", change.BatteryPercent / 100.0, 2600);
        }));
    }
}

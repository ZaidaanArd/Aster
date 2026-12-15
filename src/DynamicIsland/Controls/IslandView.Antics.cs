using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace DynamicIsland.Controls;

public enum MascotAntic
{
    Yawn,
    LookAround,
    Fly,
    Peek
}

/// <summary>
/// Little things the idle mascot does on its own: a yawn just before it nods off, a look around,
/// chasing a fly across the pill, or ducking out of sight and peeking back in from the edge.
/// Each antic is a short 30 fps burst; nothing runs between them.
/// </summary>
public partial class IslandView
{
    private const double LookRangeX = 3.0;
    private const double LookRangeY = 2.0;

    private static readonly (double T, double X, double Y)[] LookAroundFrames =
    {
        (260, -3, 0.3), (700, -3, 0.3), (980, 3, -0.4), (1420, 3, -0.4), (1650, -1.5, 0), (1900, 0, 0)
    };

    private static readonly (double T, double X, double Y)[] FlyPath =
    {
        (0, 96, 3), (450, 72, -1), (800, 53, 9), (1150, 40, 1), (1450, 23, 7), (1800, 8, -1),
        (2150, -10, 8), (2500, -46, 2), (2750, -82, 5)
    };

    // T, eyes drop (Y), look X, look Y
    private static readonly (double T, double Drop, double X, double Y)[] PeekFrames =
    {
        (0, 0, 0, 0), (280, 27, 0, 0), (900, 27, 0, 0), (1500, 12, 0, -1), (1650, 12, -2.6, -1),
        (1850, 12, 2.6, -1), (2050, 12, 0, -1), (2300, -2, 0, 0), (2450, 0, 0, 0)
    };

    private DispatcherTimer? _anticTimer;
    private MascotAntic? _antic;
    private MascotAntic? _lastAntic;
    private DateTime _anticStarted;
    private DateTime _nextAnticAt = DateTime.MinValue;
    private bool _yawnedThisIdle;
    private bool _anticHoldsGaze;
    private int _anticToken;

    private bool AnticCanPlay =>
        _settings.Current.MascotAntics &&
        _settings.Current.ShowMascot &&
        IsVisible &&
        _eyesShown &&
        !_dozing &&
        !_happyShown &&
        !_expanded &&
        !_hovering &&
        !_toastVisible &&
        !_peekActive &&
        !_compactMediaVisible;

    /// <summary>Idle tick while the eyes are open: maybe start an antic.</summary>
    private void MaybeRunAntic(TimeSpan idleFor, double dozeAfterSeconds)
    {
        if (idleFor.TotalSeconds < 9)
        {
            _yawnedThisIdle = false;
        }

        if (_antic is not null)
        {
            return;
        }

        if (!AnticCanPlay || EyesCanvas.Opacity < 0.5 || DateTime.Now < _stretchUntil)
        {
            _nextAnticAt = DateTime.MinValue;
            return;
        }

        var now = DateTime.Now;
        if (!_yawnedThisIdle && !_sunglassesShown && idleFor.TotalSeconds >= dozeAfterSeconds - 3.5)
        {
            _yawnedThisIdle = true;
            PlayAntic(MascotAntic.Yawn);
            return;
        }

        if (_nextAnticAt == DateTime.MinValue)
        {
            _nextAnticAt = now.AddSeconds(_random.Next(3, 7));
            return;
        }

        if (now < _nextAnticAt)
        {
            return;
        }

        _nextAnticAt = now.AddSeconds(_random.Next(10, 19));
        var choices = new[] { MascotAntic.LookAround, MascotAntic.Fly, MascotAntic.Peek }
            .Where(a => a != _lastAntic)
            .ToArray();
        PlayAntic(choices[_random.Next(choices.Length)]);
    }

    /// <summary>Starts an antic now (also used by the Debug menu).</summary>
    public void PlayAntic(MascotAntic antic)
    {
        StopAntic();
        _antic = antic;
        _lastAntic = antic;
        _anticStarted = DateTime.Now;
        _anticHoldsGaze = antic is MascotAntic.LookAround or MascotAntic.Fly or MascotAntic.Peek;
        var token = ++_anticToken;

        switch (antic)
        {
            case MascotAntic.Yawn:
                StartYawn();
                break;
            case MascotAntic.Fly:
                AnticFly.Visibility = Visibility.Visible;
                AnticFly.Opacity = 1;
                break;
            case MascotAntic.Peek:
                _eyesHop ??= new TranslateTransform();
                EyesCanvas.RenderTransform = _eyesHop;
                _eyesHop.BeginAnimation(TranslateTransform.YProperty, null);
                break;
        }

        if (_anticTimer is null)
        {
            _anticTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
            _anticTimer.Tick += (_, _) => OnAnticFrame();
        }

        _anticTimer.Start();
        RunAfter((int)AnticLength(antic) + 40, () =>
        {
            if (token == _anticToken && _antic == antic)
            {
                FinishAntic(blink: antic is MascotAntic.Fly or MascotAntic.Yawn);
            }
        });
    }

    private static double AnticLength(MascotAntic antic) => antic switch
    {
        MascotAntic.Yawn => 1700,
        MascotAntic.LookAround => LookAroundFrames[^1].T,
        MascotAntic.Fly => FlyPath[^1].T,
        _ => PeekFrames[^1].T
    };

    private void OnAnticFrame()
    {
        if (_antic is not { } antic)
        {
            _anticTimer?.Stop();
            return;
        }

        // The pill got busy (hover, a toast, a notification, music): stop right away.
        if (!AnticCanPlay)
        {
            StopAntic();
            return;
        }

        var ms = (DateTime.Now - _anticStarted).TotalMilliseconds;
        switch (antic)
        {
            case MascotAntic.LookAround:
            {
                var (x, y) = Sample(LookAroundFrames, ms, _lookX, _lookY);
                SetAnticLook(x, y);
                break;
            }
            case MascotAntic.Fly:
            {
                var (x, y) = Sample(FlyPath, ms, FlyPath[0].X, FlyPath[0].Y);
                // A little buzz on top of the path.
                x += Math.Sin(ms / 37.0) * 0.8;
                y += Math.Cos(ms / 29.0) * 1.1;
                Canvas.SetLeft(AnticFly, x);
                Canvas.SetTop(AnticFly, y);
                AnticFlyWings.Opacity = (int)(ms / 45) % 2 == 0 ? 0.75 : 0.25;

                // Eyes follow the fly.
                var dx = x - 31;
                var dy = y - 12;
                var dist = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
                var strength = Math.Min(1, dist / 26);
                SetAnticLook(dx / dist * LookRangeX * strength, dy / dist * LookRangeY * strength);
                break;
            }
            case MascotAntic.Peek:
            {
                var frame = SamplePeek(ms);
                if (_eyesHop is not null)
                {
                    _eyesHop.Y = frame.Drop;
                }

                SetAnticLook(frame.X, frame.Y);
                break;
            }
        }
    }

    private void StartYawn()
    {
        var squint = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(1500) };
        squint.KeyFrames.Add(new SplineDoubleKeyFrame(0.32, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(320)), new KeySpline(0.4, 0, 0.6, 1)));
        squint.KeyFrames.Add(new SplineDoubleKeyFrame(0.32, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1150))));
        squint.KeyFrames.Add(new SplineDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1500)), new KeySpline(0.4, 0, 0.6, 1)));
        EyeLeftScale.BeginAnimation(ScaleTransform.ScaleYProperty, squint);
        EyeRightScale.BeginAnimation(ScaleTransform.ScaleYProperty, squint);

        AnticMouth.Visibility = Visibility.Visible;
        AnticMouth.Opacity = 1;
        var open = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(1400) };
        open.KeyFrames.Add(new SplineDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(150))));
        open.KeyFrames.Add(new SplineDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(520)), new KeySpline(0.2, 0.7, 0.3, 1)));
        open.KeyFrames.Add(new SplineDoubleKeyFrame(0.85, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1050))));
        open.KeyFrames.Add(new SplineDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1400)), new KeySpline(0.4, 0, 0.6, 1)));
        var wide = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(1400) };
        wide.KeyFrames.Add(new SplineDoubleKeyFrame(0.4, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(150))));
        wide.KeyFrames.Add(new SplineDoubleKeyFrame(0.85, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(520))));
        wide.KeyFrames.Add(new SplineDoubleKeyFrame(0.75, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1050))));
        wide.KeyFrames.Add(new SplineDoubleKeyFrame(0.4, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1400))));
        Timeline.SetDesiredFrameRate(open, 30);
        Timeline.SetDesiredFrameRate(wide, 30);
        AnticMouthScale.BeginAnimation(ScaleTransform.ScaleYProperty, open);
        AnticMouthScale.BeginAnimation(ScaleTransform.ScaleXProperty, wide);
    }

    private void FinishAntic(bool blink)
    {
        var wasPlaying = _antic is not null;
        StopAntic();
        if (wasPlaying && blink && _eyesShown && !_dozing && !_happyShown && !_sunglassesShown)
        {
            RunSingleBlink();
        }
    }

    /// <summary>Puts everything back the way it was; safe to call when nothing is playing.</summary>
    private void StopAntic()
    {
        _anticTimer?.Stop();
        if (_antic is not { } antic)
        {
            return;
        }

        _antic = null;
        _anticToken++;
        _anticHoldsGaze = false;

        switch (antic)
        {
            case MascotAntic.Yawn:
                AnticMouthScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                AnticMouthScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                AnticMouthScale.ScaleY = 0;
                AnticMouth.Visibility = Visibility.Collapsed;
                if (!_dozing)
                {
                    EyeLeftScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                    EyeRightScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                    EyeLeftScale.ScaleY = 1;
                    EyeRightScale.ScaleY = 1;
                }

                break;
            case MascotAntic.Fly:
                AnticFly.Opacity = 0;
                AnticFly.Visibility = Visibility.Collapsed;
                break;
            case MascotAntic.Peek:
                if (_eyesHop is not null)
                {
                    _eyesHop.Y = 0;
                }

                break;
        }

        if (antic is not MascotAntic.Yawn && !_dozing)
        {
            SetAnticLook(0, 0);
        }
    }

    private void SetAnticLook(double x, double y)
    {
        _lookX = x;
        _lookY = y;
        ApplyEyeLook(x / LookRangeX);
    }

    /// <summary>Smoothstep between the two keyframes around <paramref name="ms"/>.</summary>
    private static (double X, double Y) Sample((double T, double X, double Y)[] frames, double ms, double startX, double startY)
    {
        var previous = (T: 0.0, X: startX, Y: startY);
        foreach (var frame in frames)
        {
            if (ms <= frame.T)
            {
                var span = frame.T - previous.T;
                var t = span <= 0 ? 1 : Math.Clamp((ms - previous.T) / span, 0, 1);
                var eased = t * t * (3 - 2 * t);
                return (previous.X + (frame.X - previous.X) * eased, previous.Y + (frame.Y - previous.Y) * eased);
            }

            previous = frame;
        }

        return (frames[^1].X, frames[^1].Y);
    }

    private static (double Drop, double X, double Y) SamplePeek(double ms)
    {
        var previous = PeekFrames[0];
        foreach (var frame in PeekFrames)
        {
            if (ms <= frame.T)
            {
                var span = frame.T - previous.T;
                var t = span <= 0 ? 1 : Math.Clamp((ms - previous.T) / span, 0, 1);
                var eased = t * t * (3 - 2 * t);
                return (
                    previous.Drop + (frame.Drop - previous.Drop) * eased,
                    previous.X + (frame.X - previous.X) * eased,
                    previous.Y + (frame.Y - previous.Y) * eased);
            }

            previous = frame;
        }

        var last = PeekFrames[^1];
        return (last.Drop, last.X, last.Y);
    }
}

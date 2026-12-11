using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace DynamicIsland.Controls;

/// <summary>
/// Album accent across the whole island (dock, toggles, focus ring, lyrics), the
/// mini mascot that dances in the media pill while music plays, and the idle capsule eyes.
/// </summary>
public partial class IslandView
{
    private static readonly Brush DefaultTabHighlight = CreateFrozen(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF));
    private readonly SolidColorBrush _accentTintBrush = new(Color.FromArgb(0x3A, 0xF6, 0xA6, 0xC8));

    private double _dancePhase;
    private int _danceTicks;
    private int _nextBlinkTick = 30;

    private bool AccentEverywhereActive => _settings.Current.AccentEverywhere && _snapshot is not null;

    private static bool IsNightTime => DateTime.Now.Hour >= 22 || DateTime.Now.Hour < 5;

    private static Brush CreateFrozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    // ───────────────────────── Accent everywhere ─────────────────────────

    private void ApplyAccentEverywhere(Color color, bool animate)
    {
        if (!_initialized)
        {
            return;
        }

        var tint = Color.FromArgb(0x3A, color.R, color.G, color.B);
        if (animate)
        {
            _accentTintBrush.BeginAnimation(
                SolidColorBrush.ColorProperty,
                new ColorAnimation(tint, TimeSpan.FromMilliseconds(380)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }
        else
        {
            _accentTintBrush.BeginAnimation(SolidColorBrush.ColorProperty, null);
            _accentTintBrush.Color = tint;
        }

        var on = AccentEverywhereActive;
        TabHighlight.Background = on ? _accentTintBrush : DefaultTabHighlight;
        _focusView.SetAccent(on ? color : null);
        _lyricsView.SetAccentOverride(on ? color : null);

        if (_activePicker == PickerKind.QuickToggles)
        {
            RenderQuickPicker();
        }
    }

    // ───────────────────────── Dancing mascot ─────────────────────────

    private bool MascotDanceEnabled => _settings.Current.MascotDances && _settings.Current.ShowMascot;

    private void UpdateDancingMascotVisibility()
    {
        var dance = MascotDanceEnabled;
        CompactMascot.Visibility = dance ? Visibility.Visible : Visibility.Collapsed;
        CompactEqualizer.Visibility = dance ? Visibility.Collapsed : Visibility.Visible;
        if (!dance)
        {
            RestDancingMascot();
        }
    }

    /// <summary>Bob, sway and blink on each equalizer tick (~120ms) — two bounces per second, swaying every other beat.</summary>
    private void TickDancingMascot()
    {
        if (!MascotDanceEnabled)
        {
            return;
        }

        // Energy follows the (simulated) equalizer so quiet moments bob less.
        var energy = 0.0;
        foreach (var level in _eqLevels)
        {
            energy += level;
        }

        energy /= _eqLevels.Length;
        _dancePhase += 0.12 * Math.PI * 2 * 1.9;
        // With real audio the hop follows the bass; otherwise a steady two-step.
        var bounce = _vizLive ? Math.Clamp(_vizBass * 1.15, 0, 1) : Math.Abs(Math.Sin(_dancePhase));

        CompactMascotTranslate.Y = -bounce * (1.5 + energy * 2.5);
        CompactMascotRotate.Angle = Math.Sin(_dancePhase / 2) * 9;
        CompactMascotScale.ScaleY = 1 - (1 - bounce) * 0.08;

        _danceTicks++;
        var blinking = _danceTicks >= _nextBlinkTick && _danceTicks < _nextBlinkTick + 1;
        CompactMascotEyes.RenderTransformOrigin = new Point(0.5, 0.5);
        CompactMascotEyes.RenderTransform = blinking ? new ScaleTransform(1, 0.15) : Transform.Identity;
        if (_danceTicks > _nextBlinkTick)
        {
            _nextBlinkTick = _danceTicks + _random.Next(22, 48);
        }

        // The capsule eyes glance left/right with the sway.
        var look = Math.Sin(_dancePhase / 2) * 1.2;
        CompactEyeLeftLook.X = look;
        CompactEyeRightLook.X = look;
    }

    private void RestDancingMascot()
    {
        CompactMascotTranslate.Y = 0;
        CompactMascotRotate.Angle = 0;
        CompactMascotScale.ScaleY = 1;
        CompactMascotEyes.RenderTransform = Transform.Identity;
        CompactEyeLeftLook.X = 0;
        CompactEyeRightLook.X = 0;
    }

    // ───────────────────────── Capsule eyes (idle mascot) ─────────────────────────

    private static readonly Rect EyeOpenClip = new(-10, -10, 30, 40);
    private static readonly Rect EyeTiredClip = new(-10, 6.5, 30, 40);
    private DispatcherTimer? _sleepZTimer;

    /// <summary>Glances both capsules; the eye on the far side of the gaze shrinks a touch for depth.</summary>
    private void ApplyEyeLook(double turn)
    {
        EyeLeftLook.X = _lookX;
        EyeLeftLook.Y = _lookY;
        EyeRightLook.X = _lookX;
        EyeRightLook.Y = _lookY;

        var left = 1 + turn * 0.05;
        var right = 1 - turn * 0.05;
        EyeLeftDepth.ScaleX = left;
        EyeLeftDepth.ScaleY = left;
        EyeRightDepth.ScaleX = right;
        EyeRightDepth.ScaleY = right;

        // Shades follow the gaze a little less than bare eyes would.
        SunglassesLook.X = _lookX * 0.7;
        SunglassesLook.Y = _lookY * 0.5;
    }

    private void SetEyeShapesOpacity(double opacity)
    {
        if (opacity > 0 && SunglassesWanted)
        {
            opacity = 0;
        }

        EyeLeft.BeginAnimation(OpacityProperty, null);
        EyeRight.BeginAnimation(OpacityProperty, null);
        EyeLeft.Opacity = opacity;
        EyeRight.Opacity = opacity;
        RefreshSunglasses();
    }

    /// <summary>Low battery: a slanted lid slides down over the top of each capsule.</summary>
    private static void AnimateTiredLid(RectangleGeometry clip, bool tired)
    {
        clip.BeginAnimation(
            RectangleGeometry.RectProperty,
            new RectAnimation(tired ? EyeTiredClip : EyeOpenClip, TimeSpan.FromMilliseconds(320))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
    }

    /// <summary>Back to open capsules immediately (no animation) and stop the z's.</summary>
    private void ClearDoze()
    {
        _dozing = false;
        StopSleepZ();
        if (SleepEyesGroup.Visibility == Visibility.Visible)
        {
            SleepEyesGroup.BeginAnimation(OpacityProperty, null);
            SleepEyesGroup.Opacity = 0;
            SleepEyesGroup.Visibility = Visibility.Collapsed;
        }

        EyeLeftScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        EyeRightScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        EyeLeftScale.ScaleY = 1;
        EyeRightScale.ScaleY = 1;
        SetEyeShapesOpacity(_happyShown ? 0 : 1);
    }

    private void StartSleepZ()
    {
        _sleepZTimer ??= CreateSleepZTimer();
        if (_sleepZTimer.IsEnabled)
        {
            return;
        }

        _sleepZTimer.Start();
        PuffSleepZ();
    }

    private DispatcherTimer CreateSleepZTimer()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        timer.Tick += (_, _) => PuffSleepZ();
        return timer;
    }

    /// <summary>One short drift at 30 fps every few seconds; nothing renders in between, so dozing stays cheap.</summary>
    private void PuffSleepZ()
    {
        if (!_dozing)
        {
            StopSleepZ();
            return;
        }

        if (!IsVisible)
        {
            return;
        }

        var duration = TimeSpan.FromMilliseconds(1800);
        var lift = new DoubleAnimation(3, -5, duration)
        {
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseOut }
        };
        var fade = new DoubleAnimationUsingKeyFrames { Duration = duration };
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(0)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0.9, KeyTime.FromPercent(0.3)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(1)));
        Timeline.SetDesiredFrameRate(lift, 30);
        Timeline.SetDesiredFrameRate(fade, 30);
        SleepZLift.BeginAnimation(TranslateTransform.YProperty, lift);
        SleepZ.BeginAnimation(OpacityProperty, fade);
    }

    private void StopSleepZ()
    {
        _sleepZTimer?.Stop();
        SleepZ.BeginAnimation(OpacityProperty, null);
        SleepZLift.BeginAnimation(TranslateTransform.YProperty, null);
        SleepZ.Opacity = 0;
    }

    /// <summary>A happy ^ ^ for a couple of seconds when a new song starts.</summary>
    private void CheerForNewTrack()
    {
        if (!MascotDanceEnabled)
        {
            return;
        }

        CompactMascotEyes.Visibility = Visibility.Collapsed;
        CompactMascotHappy.Visibility = Visibility.Visible;
        RunAfter(2200, () =>
        {
            CompactMascotHappy.Visibility = Visibility.Collapsed;
            CompactMascotEyes.Visibility = Visibility.Visible;
        });
    }
}

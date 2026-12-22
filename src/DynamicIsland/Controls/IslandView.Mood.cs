using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>What the idle mascot wears or sees around it, picked from the current weather.</summary>
public enum MascotMood
{
    None,
    Rain,
    Storm,
    Hot,
    ClearNight,
    Fog
}

/// <summary>
/// The idle mascot dresses for the weather: drops falling behind it in the rain, a bolt and wide
/// eyes in a storm, shades on a hot day, twinkling stars on a clear night and drifting fog.
/// Everything animates in short 30 fps bursts a few seconds apart, and only while the eyes show.
/// </summary>
public partial class IslandView
{
    private const double HotDayCelsius = 32;

    private MascotMood _mood = MascotMood.None;
    private MascotMood? _moodOverride;
    private DispatcherTimer? _moodTimer;
    private int _moodPuffs;
    private bool _sunglassesShown;
    private bool _fogFlip;

    private bool SunglassesWanted => _mood == MascotMood.Hot && !_dozing && !_happyShown;

    /// <summary>Debug menu: show a mood whatever the weather; null goes back to the real weather.</summary>
    public void SetMoodOverride(MascotMood? mood)
    {
        _moodOverride = mood;
        UpdateWeatherMood();
    }

    private MascotMood ResolveMood()
    {
        if (!_settings.Current.ShowMascot)
        {
            return MascotMood.None;
        }

        if (_moodOverride is MascotMood forced)
        {
            return forced;
        }

        if (!_settings.Current.MascotWeather || !_settings.Current.Weather ||
            _weatherInfo is not { } weather || DateTime.Now - weather.FetchedAt > TimeSpan.FromHours(3))
        {
            return MascotMood.None;
        }

        var code = weather.Code;
        if (code >= 95)
        {
            return MascotMood.Storm;
        }

        if (WeatherService.IsRainy(code))
        {
            return MascotMood.Rain;
        }

        if (code is 45 or 48)
        {
            return MascotMood.Fog;
        }

        if (!weather.IsDay && code <= 1)
        {
            return MascotMood.ClearNight;
        }

        if (weather.IsDay && code <= 2 && weather.TemperatureC >= HotDayCelsius)
        {
            return MascotMood.Hot;
        }

        return MascotMood.None;
    }

    /// <summary>Cheap enough to call every idle tick: only touches the visuals when something changed.</summary>
    private void UpdateWeatherMood()
    {
        if (!_initialized)
        {
            return;
        }

        var mood = ResolveMood();
        if (mood != _mood)
        {
            _mood = mood;
            ApplyMoodLayers();
        }

        RefreshSunglasses();

        if (_mood == MascotMood.None)
        {
            _moodTimer?.Stop();
            return;
        }

        if (_moodTimer is null)
        {
            _moodTimer = new DispatcherTimer();
            _moodTimer.Tick += (_, _) => PuffMood();
        }

        var interval = MoodInterval(_mood);
        if (_moodTimer.Interval != interval)
        {
            _moodTimer.Interval = interval;
        }

        if (!_moodTimer.IsEnabled)
        {
            _moodTimer.Start();
        }
    }

    private static TimeSpan MoodInterval(MascotMood mood) => mood switch
    {
        MascotMood.Rain or MascotMood.Storm => TimeSpan.FromMilliseconds(2200),
        MascotMood.ClearNight => TimeSpan.FromMilliseconds(3600),
        MascotMood.Fog => TimeSpan.FromMilliseconds(4500),
        _ => TimeSpan.FromMilliseconds(6000)
    };

    private void ApplyMoodLayers()
    {
        var mood = _mood;
        WeatherBack.Visibility = mood is MascotMood.Rain or MascotMood.Storm or MascotMood.ClearNight or MascotMood.Fog
            ? Visibility.Visible
            : Visibility.Collapsed;
        RainLayer.Visibility = mood is MascotMood.Rain or MascotMood.Storm ? Visibility.Visible : Visibility.Collapsed;
        StarsLayer.Visibility = mood == MascotMood.ClearNight ? Visibility.Visible : Visibility.Collapsed;
        FogLayer.Visibility = mood == MascotMood.Fog ? Visibility.Visible : Visibility.Collapsed;

        // Drop whatever the previous mood left running.
        StormBolt.BeginAnimation(OpacityProperty, null);
        StormBolt.Opacity = 0;
        foreach (UIElement drop in RainLayer.Children)
        {
            drop.BeginAnimation(OpacityProperty, null);
            drop.Opacity = 0;
        }

        FogLow.BeginAnimation(TranslateTransform.XProperty, null);
        FogHigh.BeginAnimation(TranslateTransform.XProperty, null);
        _moodPuffs = 0;
        PuffMood();
    }

    private void PuffMood()
    {
        if (_mood == MascotMood.None)
        {
            _moodTimer?.Stop();
            return;
        }

        if (!IsVisible || !_eyesShown || _expanded || EyesCanvas.Opacity < 0.05)
        {
            return;
        }

        _moodPuffs++;
        switch (_mood)
        {
            case MascotMood.Rain:
                PuffRain(heavy: false);
                break;
            case MascotMood.Storm:
                PuffRain(heavy: true);
                if (_moodPuffs % 3 == 1 || _random.NextDouble() < 0.2)
                {
                    FlashStorm();
                }

                break;
            case MascotMood.ClearNight:
                TwinkleStars();
                break;
            case MascotMood.Fog:
                DriftFog();
                break;
            case MascotMood.Hot:
                GlintSunglasses();
                break;
        }
    }

    private void PuffRain(bool heavy)
    {
        var duration = TimeSpan.FromMilliseconds(heavy ? 620 : 820);
        foreach (FrameworkElement drop in RainLayer.Children)
        {
            if (!heavy && _random.NextDouble() < 0.3)
            {
                continue;
            }

            var begin = TimeSpan.FromMilliseconds(_random.Next(0, heavy ? 520 : 900));
            var fall = new DoubleAnimation(0, 36, duration)
            {
                BeginTime = begin,
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
            };
            var fade = new DoubleAnimationUsingKeyFrames { Duration = duration, BeginTime = begin };
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(0)));
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(0.9, KeyTime.FromPercent(0.15)));
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(0.9, KeyTime.FromPercent(0.7)));
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(1)));
            Timeline.SetDesiredFrameRate(fall, 30);
            Timeline.SetDesiredFrameRate(fade, 30);

            if (drop.RenderTransform is TranslateTransform shift)
            {
                shift.BeginAnimation(TranslateTransform.YProperty, fall);
            }

            drop.BeginAnimation(OpacityProperty, fade);
        }
    }

    /// <summary>The bolt flickers and the capsules pop wide for a moment.</summary>
    private void FlashStorm()
    {
        var flash = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(460) };
        flash.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(0))));
        flash.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.15, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(80))));
        flash.KeyFrames.Add(new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(150))));
        flash.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(460))));
        Timeline.SetDesiredFrameRate(flash, 30);
        StormBolt.BeginAnimation(OpacityProperty, flash);

        if (!_dozing && !_happyShown && !_sunglassesShown)
        {
            WidenEyes(1.24, 420);
        }
    }

    private void TwinkleStars()
    {
        Twinkle(StarBig, StarBigScale, 0.85, TimeSpan.Zero);
        Twinkle(StarSmall, StarSmallScale, 0.6, TimeSpan.FromMilliseconds(_random.Next(300, 900)));
    }

    private static void Twinkle(UIElement star, ScaleTransform scale, double opacity, TimeSpan begin)
    {
        var duration = TimeSpan.FromMilliseconds(1100);
        var size = new DoubleAnimationUsingKeyFrames { Duration = duration, BeginTime = begin };
        size.KeyFrames.Add(new SplineDoubleKeyFrame(0.45, KeyTime.FromPercent(0.45), new KeySpline(0.4, 0, 0.6, 1)));
        size.KeyFrames.Add(new SplineDoubleKeyFrame(1.15, KeyTime.FromPercent(0.75), new KeySpline(0.4, 0, 0.6, 1)));
        size.KeyFrames.Add(new SplineDoubleKeyFrame(1, KeyTime.FromPercent(1), new KeySpline(0.4, 0, 0.6, 1)));
        var glow = new DoubleAnimationUsingKeyFrames { Duration = duration, BeginTime = begin };
        glow.KeyFrames.Add(new LinearDoubleKeyFrame(opacity * 0.35, KeyTime.FromPercent(0.45)));
        glow.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromPercent(0.75)));
        glow.KeyFrames.Add(new LinearDoubleKeyFrame(opacity, KeyTime.FromPercent(1)));
        Timeline.SetDesiredFrameRate(size, 30);
        Timeline.SetDesiredFrameRate(glow, 30);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, size);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, size);
        star.BeginAnimation(OpacityProperty, glow);
    }

    private void DriftFog()
    {
        _fogFlip = !_fogFlip;
        var duration = TimeSpan.FromMilliseconds(4400);
        var low = new DoubleAnimation(_fogFlip ? 5 : -3, duration)
        {
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        var high = new DoubleAnimation(_fogFlip ? -4 : 3, duration)
        {
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        Timeline.SetDesiredFrameRate(low, 20);
        Timeline.SetDesiredFrameRate(high, 20);
        FogLow.BeginAnimation(TranslateTransform.XProperty, low);
        FogHigh.BeginAnimation(TranslateTransform.XProperty, high);
    }

    private void GlintSunglasses()
    {
        if (!_sunglassesShown)
        {
            return;
        }

        var duration = TimeSpan.FromMilliseconds(650);
        var shine = new DoubleAnimationUsingKeyFrames { Duration = duration };
        shine.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(0)));
        shine.KeyFrames.Add(new LinearDoubleKeyFrame(0.95, KeyTime.FromPercent(0.35)));
        shine.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(1)));
        var sweep = new DoubleAnimation(-2.5, 6, duration)
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseInOut }
        };
        Timeline.SetDesiredFrameRate(shine, 30);
        Timeline.SetDesiredFrameRate(sweep, 30);
        SunglassesGlint.BeginAnimation(OpacityProperty, shine);
        SunglassesGlintShift.BeginAnimation(TranslateTransform.XProperty, sweep);
    }

    /// <summary>Shades go on only over open capsules; sleeping and happy faces take them off.</summary>
    private void RefreshSunglasses()
    {
        var want = SunglassesWanted;
        if (want == _sunglassesShown)
        {
            return;
        }

        _sunglassesShown = want;
        if (want)
        {
            Sunglasses.Visibility = Visibility.Visible;
            Animate(Sunglasses, OpacityProperty, 1, 200);
            Animate(EyeLeft, OpacityProperty, 0, 160);
            Animate(EyeRight, OpacityProperty, 0, 160);
        }
        else
        {
            Sunglasses.BeginAnimation(OpacityProperty, null);
            Sunglasses.Opacity = 0;
            Sunglasses.Visibility = Visibility.Collapsed;
            if (!_dozing && !_happyShown)
            {
                SetEyeShapesOpacity(1);
            }
        }
    }

    /// <summary>A quick wide-eyed pop (storm flash, a notification landing).</summary>
    private void WidenEyes(double amount, int milliseconds)
    {
        var duration = TimeSpan.FromMilliseconds(milliseconds);
        var tall = new DoubleAnimationUsingKeyFrames { Duration = duration };
        tall.KeyFrames.Add(new SplineDoubleKeyFrame(amount, KeyTime.FromPercent(0.3), new KeySpline(0.2, 0.8, 0.3, 1)));
        tall.KeyFrames.Add(new SplineDoubleKeyFrame(1, KeyTime.FromPercent(1), new KeySpline(0.4, 0, 0.6, 1)));
        var wide = new DoubleAnimationUsingKeyFrames { Duration = duration };
        wide.KeyFrames.Add(new SplineDoubleKeyFrame(1 + (amount - 1) * 0.45, KeyTime.FromPercent(0.3), new KeySpline(0.2, 0.8, 0.3, 1)));
        wide.KeyFrames.Add(new SplineDoubleKeyFrame(1, KeyTime.FromPercent(1), new KeySpline(0.4, 0, 0.6, 1)));
        EyeLeftScale.BeginAnimation(ScaleTransform.ScaleYProperty, tall);
        EyeRightScale.BeginAnimation(ScaleTransform.ScaleYProperty, tall);
        EyeLeftScale.BeginAnimation(ScaleTransform.ScaleXProperty, wide);
        EyeRightScale.BeginAnimation(ScaleTransform.ScaleXProperty, wide);
    }
}

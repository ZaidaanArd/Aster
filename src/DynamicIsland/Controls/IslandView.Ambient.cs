using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DynamicIsland.Controls;

/// <summary>
/// Album accent across the whole island (dock, toggles, focus ring, lyrics) and the
/// mini mascot that dances in the media pill while music plays.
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

        // Pupils glance left/right with the sway.
        var look = Math.Sin(_dancePhase / 2) * 1.2;
        CompactPupilLeft.Margin = new Thickness(3 + look, 1, 0, 0);
        CompactPupilRight.Margin = new Thickness(0, 1, 2 - look, 0);
    }

    private void RestDancingMascot()
    {
        CompactMascotTranslate.Y = 0;
        CompactMascotRotate.Angle = 0;
        CompactMascotScale.ScaleY = 1;
        CompactMascotEyes.RenderTransform = Transform.Identity;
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

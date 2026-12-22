using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DynamicIsland.Controls;

/// <summary>
/// The new song slides in from the side it came from: Next pushes the title and cover in from
/// the right, Previous from the left. Skips that didn't come through Aster (media keys, the
/// player itself) count as Next.
/// </summary>
public partial class IslandView
{
    private int _skipDirection = 1;
    private DateTime _skipAt = DateTime.MinValue;
    private bool _skipFromArtSwipe;

    private void NoteSkip(bool forward, bool fromArtSwipe = false)
    {
        _skipDirection = forward ? 1 : -1;
        _skipAt = DateTime.Now;
        _skipFromArtSwipe = fromArtSwipe;
    }

    private void AnimateTrackChange()
    {
        var recent = DateTime.Now - _skipAt < TimeSpan.FromSeconds(4);
        var direction = recent ? _skipDirection : 1;
        var coverAlreadyMoved = recent && _skipFromArtSwipe;
        _skipAt = DateTime.MinValue;

        SlideIn(TitleText, direction * 18, 0, fade: true);
        SlideIn(ArtistText, direction * 18, 45, fade: true);
        // The pill title shares its opacity with the sing-along lyric, so it only slides.
        SlideIn(CompactTitleText, direction * 14, 0, fade: false);

        if (_expanded && !coverAlreadyMoved)
        {
            ArtSwipe.BeginAnimation(
                TranslateTransform.XProperty,
                new DoubleAnimation(direction * 12, 0, TimeSpan.FromMilliseconds(360))
                {
                    EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.3 }
                });
        }
    }

    private static void SlideIn(FrameworkElement element, double from, int delayMs, bool fade)
    {
        if (element.RenderTransform is not TranslateTransform shift || shift.IsFrozen)
        {
            shift = new TranslateTransform();
            element.RenderTransform = shift;
        }

        var begin = TimeSpan.FromMilliseconds(delayMs);
        shift.BeginAnimation(
            TranslateTransform.XProperty,
            new DoubleAnimation(from, 0, TimeSpan.FromMilliseconds(340))
            {
                BeginTime = begin,
                FillBehavior = FillBehavior.Stop,
                EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.3 }
            });
        shift.X = 0;

        if (fade)
        {
            element.BeginAnimation(
                UIElement.OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(240))
                {
                    BeginTime = begin,
                    FillBehavior = FillBehavior.Stop,
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                });
        }
    }
}

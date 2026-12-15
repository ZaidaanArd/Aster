using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DynamicIsland.Controls;

/// <summary>
/// Album art that feels physical: it tilts toward the cursor with a moving highlight, and can be
/// swiped left/right (with rubber-band resistance) to skip to the next or previous track.
/// </summary>
public partial class IslandView
{
    private const double SwipeStartThreshold = 6;
    private const double SwipeCommitDistance = 48;
    private const double MaxTiltDegrees = 4.5;

    private Point? _artPress;
    private bool _artDragging;
    private double _artDragX;

    private void OnArtMouseMove(object sender, MouseEventArgs e)
    {
        if (_artPress is Point press && e.LeftButton == MouseButtonState.Pressed)
        {
            var dx = e.GetPosition(MusicArtGroup).X - press.X;
            if (!_artDragging && Math.Abs(dx) >= SwipeStartThreshold)
            {
                _artDragging = true;
                ArtBorder.CaptureMouse();
                ResetArtTilt(animate: true);
            }

            if (_artDragging)
            {
                DragArt(dx);
                return;
            }
        }

        if (!_artDragging && ArtBorder.ActualWidth > 0)
        {
            var p = e.GetPosition(ArtBorder);
            ApplyArtTilt(p.X / ArtBorder.ActualWidth, p.Y / ArtBorder.ActualHeight);
        }
    }

    private void OnArtMouseLeave(object sender, MouseEventArgs e)
    {
        if (!_artDragging)
        {
            ResetArtTilt(animate: true);
        }
    }

    private void OnArtMouseUp(object sender, MouseButtonEventArgs e)
    {
        _artPress = null;
        if (_artDragging)
        {
            e.Handled = true;
            EndArtDrag(commit: true);
        }
    }

    /// <summary>Tilt toward a relative cursor position (0..1 in both axes).</summary>
    private void ApplyArtTilt(double rx, double ry)
    {
        rx = Math.Clamp(rx, 0, 1);
        ry = Math.Clamp(ry, 0, 1);
        StopArtAnimations();
        ArtSkew.AngleX = (0.5 - ry) * MaxTiltDegrees;
        ArtSkew.AngleY = (rx - 0.5) * MaxTiltDegrees;
        ArtScale.ScaleX = 1.03;
        ArtScale.ScaleY = 1.03;
        ArtSheenBrush.Center = new Point(rx, ry);
        ArtSheenBrush.GradientOrigin = new Point(rx, ry);
        ArtSheen.Opacity = 1;
        ArtShadow.Direction = 270 + (0.5 - rx) * 50;
        ArtShadow.ShadowDepth = 4 + Math.Abs(rx - 0.5) * 4;
    }

    private void ResetArtTilt(bool animate)
    {
        if (!animate)
        {
            StopArtAnimations();
            ArtSkew.AngleX = 0;
            ArtSkew.AngleY = 0;
            ArtScale.ScaleX = 1;
            ArtScale.ScaleY = 1;
            ArtSheen.Opacity = 0;
            ArtShadow.Direction = 270;
            ArtShadow.ShadowDepth = 4;
            return;
        }

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(320);
        ArtSkew.BeginAnimation(SkewTransform.AngleXProperty, new DoubleAnimation(0, duration) { EasingFunction = ease });
        ArtSkew.BeginAnimation(SkewTransform.AngleYProperty, new DoubleAnimation(0, duration) { EasingFunction = ease });
        ArtScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, duration) { EasingFunction = ease });
        ArtScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, duration) { EasingFunction = ease });
        ArtSheen.BeginAnimation(OpacityProperty, new DoubleAnimation(0, duration));
        ArtShadow.Direction = 270;
        ArtShadow.ShadowDepth = 4;
    }

    private void StopArtAnimations()
    {
        ArtSkew.BeginAnimation(SkewTransform.AngleXProperty, null);
        ArtSkew.BeginAnimation(SkewTransform.AngleYProperty, null);
        ArtScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        ArtScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        ArtSheen.BeginAnimation(OpacityProperty, null);
    }

    /// <summary>Follow the finger with rubber-band resistance beyond 40 px.</summary>
    private void DragArt(double dx)
    {
        _artDragX = dx;
        var magnitude = Math.Abs(dx);
        var eased = magnitude <= 40 ? magnitude : 40 + (magnitude - 40) * 0.35;
        ArtSwipe.BeginAnimation(TranslateTransform.XProperty, null);
        ArtSwipe.X = Math.Sign(dx) * eased;
        ArtSkew.BeginAnimation(SkewTransform.AngleYProperty, null);
        ArtSkew.AngleY = Math.Clamp(dx * 0.06, -5, 5);
        ArtBorder.BeginAnimation(OpacityProperty, null);
        ArtBorder.Opacity = 1 - Math.Min(magnitude / 260, 0.35);
    }

    private void EndArtDrag(bool commit)
    {
        if (!_artDragging)
        {
            return;
        }

        _artDragging = false;
        if (ArtBorder.IsMouseCaptured)
        {
            ArtBorder.ReleaseMouseCapture();
        }

        var dx = _artDragX;
        _artDragX = 0;
        if (commit && Math.Abs(dx) >= SwipeCommitDistance && _snapshot is not null)
        {
            // Swipe left = next (like flipping a card away), right = previous.
            PlaySwipeTransition(forward: dx < 0, changeTrack: true);
            return;
        }

        SpringArtBack();
    }

    private void SpringArtBack()
    {
        var back = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.45 };
        ArtSwipe.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(380)) { EasingFunction = back });
        ArtSkew.BeginAnimation(SkewTransform.AngleYProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(300)));
        ArtBorder.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(200)));
    }

    /// <summary>The cover flies out in the swipe direction, the track changes, and the new cover slides in.</summary>
    private void PlaySwipeTransition(bool forward, bool changeTrack)
    {
        var direction = forward ? -1 : 1;
        var outAnim = new DoubleAnimation(direction * 120, TimeSpan.FromMilliseconds(170))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn }
        };
        outAnim.Completed += (_, _) =>
        {
            if (changeTrack)
            {
                NoteSkip(forward, fromArtSwipe: true);
                _ = forward ? _media.NextAsync() : _media.PreviousAsync();
            }

            ArtSwipe.BeginAnimation(TranslateTransform.XProperty, null);
            ArtSwipe.X = -direction * 90;
            ArtSwipe.BeginAnimation(
                TranslateTransform.XProperty,
                new DoubleAnimation(0, TimeSpan.FromMilliseconds(420))
                {
                    EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 }
                });
            ArtBorder.BeginAnimation(OpacityProperty, new DoubleAnimation(0.2, 1, TimeSpan.FromMilliseconds(320)));
            ArtSkew.BeginAnimation(SkewTransform.AngleYProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(320)));
        };
        ArtSwipe.BeginAnimation(TranslateTransform.XProperty, outAnim);
        ArtBorder.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(170)));
        _lastActivity = DateTime.Now;
    }
}

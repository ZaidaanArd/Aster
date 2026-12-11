using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>
/// Little mascot reactions: a startled look just before a notification lands, and a hungry face
/// on the Shelf drop target that gulps files down (or shakes its head when it can't take them).
/// </summary>
public partial class IslandView
{
    private const int SurpriseLeadMs = 170;

    private enum DropExit
    {
        Leave,
        Gulp,
        Refuse
    }

    private bool _dropShown;
    private int _dropToken;

    // ───────────────────────── Startled by a notification ─────────────────────────

    /// <summary>
    /// When the idle eyes are on screen, they pop wide and glance down for a beat before the
    /// notification takes over the pill. Returns false when there is nothing to react with.
    /// </summary>
    private bool TrySurpriseBeforePeek(IslandNotification notification)
    {
        if (_expanded || _peekActive || _toastVisible || _happyShown || !_eyesShown || !IsVisible ||
            _settings.Current.MinimalNotch || EyesCanvas.Opacity < 0.5)
        {
            return false;
        }

        // Hold the slot so anything arriving in the meantime queues behind this one.
        _currentNotification = notification;

        if (_dozing)
        {
            ClearDoze();
            EyesCanvas.BeginAnimation(OpacityProperty, null);
            EyesCanvas.Opacity = 1;
        }

        if (_sunglassesShown)
        {
            var hop = new DoubleAnimationUsingKeyFrames
            {
                Duration = TimeSpan.FromMilliseconds(260),
                FillBehavior = FillBehavior.Stop
            };
            hop.KeyFrames.Add(new SplineDoubleKeyFrame(-3, KeyTime.FromPercent(0.35), new KeySpline(0.2, 0.8, 0.3, 1)));
            hop.KeyFrames.Add(new SplineDoubleKeyFrame(0, KeyTime.FromPercent(1), new KeySpline(0.4, 0, 0.6, 1)));
            SunglassesLook.BeginAnimation(TranslateTransform.YProperty, hop);
        }
        else
        {
            WidenEyes(1.28, 320);
            var glance = new DoubleAnimationUsingKeyFrames
            {
                Duration = TimeSpan.FromMilliseconds(320),
                FillBehavior = FillBehavior.Stop
            };
            glance.KeyFrames.Add(new SplineDoubleKeyFrame(2.2, KeyTime.FromPercent(0.3), new KeySpline(0.2, 0.8, 0.3, 1)));
            glance.KeyFrames.Add(new LinearDoubleKeyFrame(2.2, KeyTime.FromPercent(1)));
            EyeLeftLook.BeginAnimation(TranslateTransform.YProperty, glance);
            EyeRightLook.BeginAnimation(TranslateTransform.YProperty, glance);
        }

        RunAfter(SurpriseLeadMs, () =>
        {
            // Silenced, cleared or already shown in the meantime: nothing left to present.
            if (!ReferenceEquals(_currentNotification, notification) || _peekActive || _bannerActive)
            {
                return;
            }

            PresentNotification(notification, replacing: false);
        });
        return true;
    }

    // ───────────────────────── Hungry drop target ─────────────────────────

    /// <summary>Called on every drag enter/over: only the first call after hiding does the pop-in.</summary>
    private void ShowDropOverlay(bool show)
    {
        if (!show)
        {
            HideDropOverlay(DropExit.Leave);
            return;
        }

        _dropToken++;
        DropOverlay.BeginAnimation(OpacityProperty, null);
        DropOverlay.Opacity = 1;
        DropOverlay.Visibility = Visibility.Visible;
        if (_dropShown)
        {
            return;
        }

        _dropShown = true;
        ResetDropFace();

        var full = _shelfView.IsFull;
        DropTitle.Text = full ? "Shelf is full" : "Drop to add to shelf";
        DropHint.Text = full ? "Remove a file to make room" : "Files stay until you close the app";

        // Pop in, then open wide for the files (a small worried mouth when it's full).
        var pop = new DoubleAnimation(0.82, 1, TimeSpan.FromMilliseconds(320))
        {
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.5 }
        };
        DropFaceScale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
        DropFaceScale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);

        var open = new DoubleAnimation(0.35, full ? 0.6 : 1.3, TimeSpan.FromMilliseconds(380))
        {
            BeginTime = TimeSpan.FromMilliseconds(80),
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.6 }
        };
        DropMouthScale.BeginAnimation(ScaleTransform.ScaleXProperty, open);
        DropMouthScale.BeginAnimation(ScaleTransform.ScaleYProperty, open);
    }

    /// <summary>The eyes follow the files around the drop target.</summary>
    private void LookAtDrag(DragEventArgs e)
    {
        if (!_dropShown)
        {
            return;
        }

        var p = e.GetPosition(DropFace);
        var x = Math.Clamp((p.X - 32) / 60, -1, 1) * 3;
        var y = Math.Clamp((p.Y - 20) / 50, -1, 1) * 2;
        DropEyeLeftLook.X = x;
        DropEyeRightLook.X = x;
        DropEyeLeftLook.Y = y;
        DropEyeRightLook.Y = y;
    }

    private void HideDropOverlay(DropExit exit)
    {
        if (!_dropShown)
        {
            DropOverlay.Visibility = Visibility.Collapsed;
            return;
        }

        var token = ++_dropToken;
        if (exit == DropExit.Leave)
        {
            // Moving across child elements fires leave + enter in pairs; only a real leave
            // (no drag-over within a few frames) gets the sad face.
            RunAfter(80, () =>
            {
                if (token == _dropToken)
                {
                    FinishDropOverlay(exit, token);
                }
            });
            return;
        }

        FinishDropOverlay(exit, token);
    }

    private void FinishDropOverlay(DropExit exit, int token)
    {
        _dropShown = false;
        var holdMs = 0;

        switch (exit)
        {
            case DropExit.Leave:
                // Disappointed: the eyes sag for a moment as the files leave.
                var sag = new DoubleAnimation(0.55, TimeSpan.FromMilliseconds(180))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                };
                DropEyeLeftScale.BeginAnimation(ScaleTransform.ScaleYProperty, sag);
                DropEyeRightScale.BeginAnimation(ScaleTransform.ScaleYProperty, sag);
                Animate(DropMouth, OpacityProperty, 0.4, 180);
                holdMs = 160;
                break;

            case DropExit.Gulp:
                // Mouth snaps shut, the face squashes as it swallows, then happy ^ ^.
                var shut = new DoubleAnimation(0.08, TimeSpan.FromMilliseconds(130))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
                };
                DropMouthScale.BeginAnimation(ScaleTransform.ScaleYProperty, shut);
                DropMouthScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.7, TimeSpan.FromMilliseconds(130)));

                var squash = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(420) };
                squash.KeyFrames.Add(new SplineDoubleKeyFrame(0.9, KeyTime.FromPercent(0.35), new KeySpline(0.3, 0, 0.7, 1)));
                squash.KeyFrames.Add(new SplineDoubleKeyFrame(1.04, KeyTime.FromPercent(0.7), new KeySpline(0.3, 0, 0.7, 1)));
                squash.KeyFrames.Add(new SplineDoubleKeyFrame(1, KeyTime.FromPercent(1), new KeySpline(0.3, 0, 0.7, 1)));
                DropFaceScale.BeginAnimation(ScaleTransform.ScaleYProperty, squash);

                RunAfter(160, () =>
                {
                    if (token != _dropToken)
                    {
                        return;
                    }

                    Animate(DropEyes, OpacityProperty, 0, 90);
                    Animate(DropHappyEyes, OpacityProperty, 1, 140);
                    Animate(DropMouth, OpacityProperty, 0, 120);
                });
                DropTitle.Text = "Yum";
                DropHint.Text = "Saved to the Shelf";
                TriggerMascotHappy(3);
                holdMs = 700;
                break;

            case DropExit.Refuse:
                // Shake of the head: it can't take these (full, or already on the Shelf).
                var shake = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(460) };
                foreach (var (x, at) in new[] { (-4.0, 0.12), (4.0, 0.3), (-3.0, 0.48), (2.5, 0.66), (-1.0, 0.84), (0.0, 1.0) })
                {
                    shake.KeyFrames.Add(new EasingDoubleKeyFrame(x, KeyTime.FromPercent(at), new SineEase()));
                }

                DropFaceShift.BeginAnimation(TranslateTransform.XProperty, shake);
                DropMouthScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.55, TimeSpan.FromMilliseconds(160)));
                DropMouthScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.35, TimeSpan.FromMilliseconds(160)));
                holdMs = 640;
                break;
        }

        RunAfter(holdMs, () =>
        {
            if (token != _dropToken)
            {
                return;
            }

            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(200))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            fade.Completed += (_, _) =>
            {
                if (token != _dropToken)
                {
                    return;
                }

                DropOverlay.Visibility = Visibility.Collapsed;
                DropOverlay.BeginAnimation(OpacityProperty, null);
                DropOverlay.Opacity = 1;
            };
            DropOverlay.BeginAnimation(OpacityProperty, fade);
        });
    }

    private void ResetDropFace()
    {
        foreach (var scale in new[] { DropFaceScale, DropEyeLeftScale, DropEyeRightScale, DropMouthScale })
        {
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            scale.ScaleX = 1;
            scale.ScaleY = 1;
        }

        DropFaceShift.BeginAnimation(TranslateTransform.XProperty, null);
        DropFaceShift.X = 0;
        foreach (var look in new[] { DropEyeLeftLook, DropEyeRightLook })
        {
            look.X = 0;
            look.Y = 0;
        }

        foreach (UIElement part in new UIElement[] { DropEyes, DropMouth })
        {
            part.BeginAnimation(OpacityProperty, null);
            part.Opacity = 1;
        }

        DropHappyEyes.BeginAnimation(OpacityProperty, null);
        DropHappyEyes.Opacity = 0;
    }
}

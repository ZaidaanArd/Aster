using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace DynamicIsland.Controls;

/// <summary>
/// Motion polish: gooey content morphs, staggered panel entrance, and the blurred
/// album-art backdrop behind the Music panel.
/// </summary>
public partial class IslandView
{
    private const int MorphMs = 230;
    private const int StaggerStepMs = 40;
    private const double BackdropOpacity = 0.8;

    private ImageSource? _backdropSource;

    // ───────────────────────── Gooey morph ─────────────────────────

    /// <summary>Liquid-looking swap: the outgoing element swells and blurs away while the new one condenses into focus.</summary>
    private void MorphSwap(UIElement from, UIElement to)
    {
        MorphOut(from);
        MorphIn(to);
    }

    private static void MorphIn(UIElement element) => RunMorph(element, 0.9, 1.0, 7, 0);

    private static void MorphOut(UIElement element) => RunMorph(element, 1.0, 1.07, 0, 7);

    /// <summary>Blur-only focus-in for elements whose RenderTransform is already animated elsewhere.</summary>
    private static void BlurIn(UIElement element) => RunMorph(element, 1, 1, 6, 0, withScale: false);

    private static void RunMorph(UIElement element, double scaleFrom, double scaleTo, double blurFrom, double blurTo, bool withScale = true)
    {
        var duration = TimeSpan.FromMilliseconds(MorphMs);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        ScaleTransform? scale = null;
        if (withScale)
        {
            scale = new ScaleTransform(scaleFrom, scaleFrom);
            element.RenderTransformOrigin = new Point(0.5, 0.5);
            element.RenderTransform = scale;
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(scaleFrom, scaleTo, duration) { EasingFunction = ease });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(scaleFrom, scaleTo, duration) { EasingFunction = ease });
        }

        var blur = new BlurEffect { Radius = blurFrom, KernelType = KernelType.Gaussian, RenderingBias = RenderingBias.Performance };
        element.Effect = blur;
        var blurAnimation = new DoubleAnimation(blurFrom, blurTo, duration) { EasingFunction = ease };
        blurAnimation.Completed += (_, _) =>
        {
            // Drop the effect and transform once settled so an idle pill costs nothing.
            if (ReferenceEquals(element.Effect, blur))
            {
                element.Effect = null;
            }

            if (scale is not null && ReferenceEquals(element.RenderTransform, scale))
            {
                element.RenderTransform = Transform.Identity;
            }
        };
        blur.BeginAnimation(BlurEffect.RadiusProperty, blurAnimation);
    }

    // ───────────────────────── Staggered entrance ─────────────────────────

    /// <summary>Panel content arrives in sequence: header, art, info, dock (iOS-style cascade).</summary>
    private void PlayStaggeredEntrance()
    {
        var sequence = _mode == PanelMode.Music
            ? new FrameworkElement[] { HeaderRow, MusicArtGroup, MusicInfoGroup, MusicFooter, DockRow }
            : new FrameworkElement[] { HeaderRow, SlideHost, DockRow };

        for (var i = 0; i < sequence.Length; i++)
        {
            var element = sequence[i];
            var delay = TimeSpan.FromMilliseconds(70 + i * StaggerStepMs);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

            element.BeginAnimation(OpacityProperty, null);
            element.Opacity = 0;
            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(280))
            {
                BeginTime = delay,
                EasingFunction = ease
            };
            fade.Completed += (_, _) =>
            {
                element.BeginAnimation(OpacityProperty, null);
                element.Opacity = 1;
            };
            element.BeginAnimation(OpacityProperty, fade);

            var translate = ReferenceEquals(element, HeaderRow)
                ? HeaderRowTranslate
                : ReferenceEquals(element, DockRow) ? DockRowTranslate : null;
            if (translate is not null)
            {
                var from = ReferenceEquals(element, HeaderRow) ? -6.0 : 8.0;
                translate.BeginAnimation(
                    TranslateTransform.YProperty,
                    new DoubleAnimation(from, 0, TimeSpan.FromMilliseconds(320)) { BeginTime = delay, EasingFunction = ease });
            }
        }
    }

    // ───────────────────────── Big lyrics ─────────────────────────

    private void OnBigLyricsClick(object sender, RoutedEventArgs e)
    {
        OpenBigLyrics();
        e.Handled = true;
    }

    private void OnArtMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            _artPress = null;
            OpenBigLyrics();
            e.Handled = true;
            return;
        }

        _artPress = e.GetPosition(MusicArtGroup);
    }

    private void OpenBigLyrics()
    {
        _lastActivity = DateTime.Now;
        EnsurePillLyricsLoaded();
        if (_lyricsOpen)
        {
            // Close the side lyrics card first so Music returns to its normal size later.
            _lyricsOpen = false;
            FinishLyricsAnimation(open: false);
            SetLyricsButtonState();
        }

        SetMode(PanelMode.Lyrics);
    }

    // ───────────────────────── Album-art backdrop ─────────────────────────

    private void UpdateAlbumBackdrop(bool animate)
    {
        if (!_initialized)
        {
            return;
        }

        var art = _snapshot?.Artwork;
        var show = (_mode == PanelMode.Music || _mode == PanelMode.Lyrics) &&
                   art is not null &&
                   _settings.Current.ResolveSurfaceTheme() != "PureOled";

        var artChanged = show && !ReferenceEquals(_backdropSource, art);
        if (artChanged)
        {
            _backdropSource = art;
            AlbumBackdropBrush.ImageSource = Shrink(art!);
        }

        var target = show ? BackdropOpacity : 0;
        if (animate)
        {
            if (artChanged && AlbumBackdrop.Opacity > 0.05)
            {
                AlbumBackdrop.BeginAnimation(OpacityProperty, null);
                AlbumBackdrop.Opacity = 0.2;
            }

            Animate(AlbumBackdrop, OpacityProperty, target, 450);
            Animate(AlbumBackdropShade, OpacityProperty, show ? 1 : 0, 450);
        }
        else
        {
            AlbumBackdrop.BeginAnimation(OpacityProperty, null);
            AlbumBackdropShade.BeginAnimation(OpacityProperty, null);
            AlbumBackdrop.Opacity = target;
            AlbumBackdropShade.Opacity = show ? 1 : 0;
        }
    }

    /// <summary>A ~20px copy of the cover: upscaling it with high-quality filtering is a free, very soft blur.</summary>
    private static ImageSource Shrink(ImageSource source)
    {
        try
        {
            if (source is BitmapSource bitmap && bitmap.PixelWidth > 0 && bitmap.PixelHeight > 0)
            {
                var scale = 20.0 / Math.Max(bitmap.PixelWidth, bitmap.PixelHeight);
                var small = new TransformedBitmap(bitmap, new ScaleTransform(scale, scale));
                small.Freeze();
                return small;
            }
        }
        catch
        {
            // Fall back to the full image; still blurred by the shade + low opacity.
        }

        return source;
    }
}

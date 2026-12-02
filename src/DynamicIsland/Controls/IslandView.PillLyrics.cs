using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>
/// Synced lyrics inside the compact pill: the current line replaces the song title,
/// fills karaoke-style while it is sung, and the pill breathes wider to fit each line.
/// </summary>
public partial class IslandView
{
    private const double MaxPillLyricWidth = 440;
    private const double PillLyricFallbackSeconds = 4.0;

    private const double IdlePillWidth = 184;
    private const double ToastPillMinWidth = 244;

    private double _baseCollapsedWidth = 300;
    private double _pillLyricWidth;
    private int _pillLyricIndex = -1;
    private bool _pillLyricShown;
    private bool _swellActive;

    private bool PillLyricsAllowed =>
        _settings.Current.PillLyrics &&
        _settings.Current.LyricsEnabled &&
        !_settings.Current.MinimalNotch;

    /// <summary>Fetch (or read from cache) lyrics for the current track so the pill can sing along.</summary>
    private void EnsurePillLyricsLoaded()
    {
        if (PillLyricsAllowed && _snapshot is not null)
        {
            _ = _lyrics.LoadAsync(_snapshot);
        }
    }

    private void OnPillLyricsDocumentChanged()
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _pillLyricIndex = -1;
            UpdatePillLyric();
        }));
    }

    /// <summary>Called on every equalizer tick (~120ms) while the pill shows playing media.</summary>
    private void UpdatePillLyric()
    {
        if (!_initialized)
        {
            return;
        }

        var document = _lyrics.Current;
        var active = PillLyricsAllowed &&
                     !_expanded &&
                     !_peekActive &&
                     _compactMediaVisible &&
                     _snapshot?.IsPlaying == true &&
                     document?.IsSynced == true &&
                     document.Lines.Count > 0 &&
                     IsSameTrack(document, _snapshot);

        if (!active)
        {
            HidePillLyric();
            return;
        }

        var lines = document!.Lines;
        var position = _media.EstimatedPosition.TotalSeconds + _lyrics.CurrentOffsetSeconds;
        var index = FindPillLyricIndex(lines, position);
        var text = index >= 0 ? lines[index].Text.Trim() : string.Empty;

        // Before the first line and during instrumental gaps the title comes back.
        if (string.IsNullOrEmpty(text) || text is "♪" or "♫")
        {
            HidePillLyric();
            return;
        }

        if (index != _pillLyricIndex || !_pillLyricShown)
        {
            _pillLyricIndex = index;
            ShowPillLyricLine(text);
        }

        var start = lines[index].TimeSeconds;
        var end = index + 1 < lines.Count ? lines[index + 1].TimeSeconds : start + PillLyricFallbackSeconds;
        // Finish the fill a little before the next line so it reads as "sung".
        var span = Math.Max(0.6, (end - start) * 0.9);
        SetLyricFill(Math.Clamp((position - start) / span, 0, 1));
    }

    private static bool IsSameTrack(LyricsDocument document, MediaSnapshot snapshot) =>
        string.IsNullOrEmpty(document.TrackTitle) ||
        string.Equals(document.TrackTitle, snapshot.Title, StringComparison.OrdinalIgnoreCase) ||
        snapshot.Title.Contains(document.TrackTitle, StringComparison.OrdinalIgnoreCase) ||
        document.TrackTitle.Contains(snapshot.Title, StringComparison.OrdinalIgnoreCase);

    private static int FindPillLyricIndex(IReadOnlyList<LyricsLine> lines, double seconds)
    {
        var low = 0;
        var high = lines.Count - 1;
        var result = -1;
        while (low <= high)
        {
            var mid = (low + high) / 2;
            if (lines[mid].TimeSeconds <= seconds)
            {
                result = mid;
                low = mid + 1;
            }
            else
            {
                high = mid - 1;
            }
        }

        return result;
    }

    private void ShowPillLyricLine(string text)
    {
        CompactLyricText.Text = text;
        CompactLyricText.Visibility = Visibility.Visible;
        SetLyricFill(0);

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        CompactLyricTranslate.BeginAnimation(
            TranslateTransform.YProperty,
            new DoubleAnimation(9, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
        CompactLyricText.BeginAnimation(
            OpacityProperty,
            new DoubleAnimation(_pillLyricShown ? 0.2 : 0, 1, TimeSpan.FromMilliseconds(240)) { EasingFunction = ease });

        if (!_pillLyricShown)
        {
            _pillLyricShown = true;
            Animate(CompactTitleText, OpacityProperty, 0, 160);
        }

        _pillLyricWidth = MeasurePillWidthFor(text);
        RecomputePillWidth();
    }

    private void HidePillLyric()
    {
        if (!_pillLyricShown)
        {
            return;
        }

        _pillLyricShown = false;
        _pillLyricIndex = -1;
        Animate(CompactLyricText, OpacityProperty, 0, 160);
        Animate(CompactTitleText, OpacityProperty, 1, 220);
        RecomputePillWidth();
    }

    private void SetLyricFill(double progress)
    {
        LyricFillStop1.Offset = progress;
        LyricFillStop2.Offset = Math.Min(1, progress + 0.04);
    }

    private double MeasureText(string text, double fontSize, FontWeight weight) =>
        new FormattedText(
            text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            new Typeface(_uiFont, FontStyles.Normal, weight, FontStretches.Normal),
            fontSize,
            Brushes.White,
            VisualTreeHelper.GetDpi(this).PixelsPerDip).WidthIncludingTrailingWhitespace;

    /// <summary>Pill chrome around a media/lyric line: margins + art + gaps + equalizer.</summary>
    private double MediaChromeWidth =>
        CompactMedia.Margin.Left + 22 + 8 + 8 + Math.Max(23, CompactEqualizer.ActualWidth) + CompactMedia.Margin.Right + 6;

    private double MeasurePillWidthFor(string text) =>
        Math.Clamp(
            Math.Ceiling(MeasureText(text, CompactLyricText.FontSize, FontWeights.Medium) + MediaChromeWidth),
            260,
            MaxPillLyricWidth);

    /// <summary>
    /// Sizes the collapsed pill to what it is showing: a compact clock, a snug timer,
    /// the song title, or the current lyric line. Minimal notch keeps its fixed size.
    /// </summary>
    private void RecomputePillWidth()
    {
        if (!_initialized)
        {
            return;
        }

        double width;
        if (_settings.Current.MinimalNotch)
        {
            width = _baseCollapsedWidth;
        }
        else
        {
            var primary = ResolveActivities().Primary;
            if (_pillLyricShown && _compactMediaVisible)
            {
                width = _pillLyricWidth;
            }
            else if (primary == ActivityKind.Media && _snapshot is not null)
            {
                var title = string.IsNullOrEmpty(_snapshot.Title) ? " " : _snapshot.Title;
                width = Math.Clamp(Math.Ceiling(MeasureText(title, 12, FontWeights.Medium) + MediaChromeWidth), 240, 340);
            }
            else if (primary is ActivityKind.Focus or ActivityKind.Timer or ActivityKind.Prayer)
            {
                var text = string.IsNullOrEmpty(ClockText.Text) ? "00:00" : ClockText.Text;
                width = Math.Clamp(Math.Ceiling(MeasureText(text, 15, FontWeights.SemiBold) + 96), 150, 300);
            }
            else if (WeatherSuffix is not null)
            {
                width = Math.Clamp(Math.Ceiling(MeasureText(ClockText.Text ?? "00:00", 15, FontWeights.SemiBold) + 96), IdlePillWidth, 240);
            }
            else
            {
                width = IdlePillWidth;
            }

            if (_toastVisible)
            {
                width = Math.Max(width, ToastPillMinWidth);
            }
        }

        SetPillWidth(width);
    }

    /// <summary>Records the collapsed width and springs to it when nothing else owns the shape.</summary>
    private void SetPillWidth(double width)
    {
        if (Math.Abs(_collapsedWidth - width) < 0.5)
        {
            return;
        }

        _collapsedWidth = width;
        ApplyCollapsedTarget();
    }

    /// <summary>Hover swell: the pill leans toward a nearby cursor before it opens.</summary>
    private void SetSwell(bool active)
    {
        if (_swellActive == active)
        {
            return;
        }

        _swellActive = active;
        ApplyCollapsedTarget();
    }

    private void ApplyCollapsedTarget()
    {
        if (_expanded || _peekActive || _minimalToastExpanded)
        {
            return;
        }

        var swell = _swellActive && !_settings.Current.MinimalNotch;
        var width = _collapsedWidth + (swell ? 14 : 0);
        var height = _collapsedHeight + (swell ? 3 : 0);
        if (Math.Abs(_targetWidth - width) < 0.5 && Math.Abs(_targetHeight - height) < 0.5)
        {
            return;
        }

        // Only a pure collapsed resize "breathes"; a collapse already in flight keeps its fade.
        if (!_springRunning || _pillBreathing)
        {
            _pillBreathing = true;
        }

        _targetWidth = width;
        _targetHeight = height;
        SetSpringProfile(cameraBounce: false);
        StartSpring();
    }
}

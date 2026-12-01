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

    private double _baseCollapsedWidth = 300;
    private int _pillLyricIndex = -1;
    private bool _pillLyricShown;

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
        var position = _media.EstimatedPosition.TotalSeconds;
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

        SetPillWidth(MeasurePillWidthFor(text));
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
        SetPillWidth(_baseCollapsedWidth);
    }

    private void SetLyricFill(double progress)
    {
        LyricFillStop1.Offset = progress;
        LyricFillStop2.Offset = Math.Min(1, progress + 0.04);
    }

    private double MeasurePillWidthFor(string text)
    {
        var formatted = new FormattedText(
            text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            new Typeface(_uiFont, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal),
            CompactLyricText.FontSize,
            Brushes.White,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);

        // left margin + art + gap + text + text margin + equalizer + right margin
        var chrome = CompactMedia.Margin.Left + 22 + 8 + 8 + CompactEqualizer.ActualWidth + CompactMedia.Margin.Right + 6;
        return Math.Clamp(Math.Ceiling(formatted.WidthIncludingTrailingWhitespace + chrome), _baseCollapsedWidth, MaxPillLyricWidth);
    }

    /// <summary>Springs the collapsed pill to a new width (lyrics breathing) when nothing else owns the shape.</summary>
    private void SetPillWidth(double width)
    {
        if (Math.Abs(_collapsedWidth - width) < 0.5)
        {
            return;
        }

        _collapsedWidth = width;
        if (_expanded || _peekActive || _minimalToastExpanded)
        {
            return;
        }

        // Only a pure collapsed resize "breathes"; a collapse already in flight keeps its fade.
        if (!_springRunning || _pillBreathing)
        {
            _pillBreathing = true;
        }

        _targetWidth = width;
        SetSpringProfile(cameraBounce: false);
        StartSpring();
    }
}

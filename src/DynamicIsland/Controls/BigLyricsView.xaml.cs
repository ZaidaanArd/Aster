using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>
/// Immersive karaoke view. Every synced line lives in one column; when the active line changes
/// the column glides upward so the new line settles in the middle, while the others dim by distance.
/// The active line fills left-to-right as it is sung.
/// </summary>
public partial class BigLyricsView : UserControl
{
    private const double LineFontSize = 21;
    private const double ActiveScale = 1.06;
    private static readonly TimeSpan GlideDuration = TimeSpan.FromMilliseconds(720);
    private static readonly TimeSpan JumpDuration = TimeSpan.FromMilliseconds(380);
    private static readonly Brush InactiveBrush = Frozen(Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF));

    private readonly MediaService _media;
    private readonly LyricsService _lyrics;
    private readonly DispatcherTimer _timer;
    private readonly List<TextBlock> _lineBlocks = new();
    private readonly LinearGradientBrush _fillBrush;
    private readonly GradientStop _fillEdge;
    private readonly GradientStop _fillFade;

    private LyricsDocument? _renderedDocument;
    private int _index = int.MinValue;

    public BigLyricsView(MediaService media, LyricsService lyrics)
    {
        _media = media;
        _lyrics = lyrics;
        InitializeComponent();

        // One karaoke brush that moves to whichever line is active.
        _fillEdge = new GradientStop(Colors.White, 0);
        _fillFade = new GradientStop(Color.FromArgb(0x70, 0xFF, 0xFF, 0xFF), 0);
        _fillBrush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 0),
            GradientStops = new GradientStopCollection
            {
                new GradientStop(Colors.White, 0),
                _fillEdge,
                _fillFade,
                new GradientStop(Color.FromArgb(0x70, 0xFF, 0xFF, 0xFF), 1)
            }
        };

        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(80) };
        _timer.Tick += (_, _) => Update();
        IsVisibleChanged += (_, _) => SyncTimer();
        Viewport.SizeChanged += (_, _) => CenterOn(_index, animate: false);
        Loaded += (_, _) => _lyrics.Changed += OnLyricsChanged;
        Unloaded += (_, _) =>
        {
            _lyrics.Changed -= OnLyricsChanged;
            _timer.Stop();
        };
    }

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private void OnOffsetMinusClick(object sender, RoutedEventArgs e)
    {
        _lyrics.AdjustOffset(-0.5);
        e.Handled = true;
    }

    private void OnOffsetPlusClick(object sender, RoutedEventArgs e)
    {
        _lyrics.AdjustOffset(0.5);
        e.Handled = true;
    }

    private void OnLyricsChanged() => Dispatcher.BeginInvoke(new Action(() =>
    {
        _renderedDocument = null;
        Update();
    }));

    private void SyncTimer()
    {
        if (IsVisible)
        {
            _renderedDocument = null;
            Update();
            _timer.Start();
        }
        else
        {
            _timer.Stop();
        }
    }

    private void Update()
    {
        var snapshot = _media.Current;
        CaptionText.Text = snapshot is null
            ? "Nothing playing"
            : string.IsNullOrWhiteSpace(snapshot.Artist) ? snapshot.Title : $"{snapshot.Title} · {snapshot.Artist}";

        var document = _lyrics.Current;
        if (snapshot is null)
        {
            ShowMessage("Nothing playing", "Start a song to sing along.");
            return;
        }

        if (_lyrics.IsLoading)
        {
            ShowMessage("Finding lyrics…", "Looking up LRCLIB");
            return;
        }

        if (document?.IsSynced != true || document.Lines.Count == 0)
        {
            ShowMessage(
                document?.IsInstrumental == true ? "Instrumental" : "No synced lyrics",
                document?.IsInstrumental == true ? "Enjoy the music ♪" : "This track has no time-synced lyrics.");
            return;
        }

        MessagePanel.Visibility = Visibility.Collapsed;
        LinesPanel.Visibility = Visibility.Visible;
        SyncDot.Visibility = Visibility.Visible;

        if (!ReferenceEquals(document, _renderedDocument))
        {
            BuildLines(document);
        }

        var lines = document.Lines;
        var position = _media.EstimatedPosition.TotalSeconds + _lyrics.CurrentOffsetSeconds;
        BigOffsetText.Text = LyricsService.FormatOffset(_lyrics.CurrentOffsetSeconds);
        var index = FindIndex(lines, position);

        if (index != _index)
        {
            var previous = _index;
            _index = index;
            ApplyLineStates(previous, index);

            // A natural advance glides slowly; seeks and skips move faster.
            var natural = previous != int.MinValue && index == previous + 1;
            CenterOn(index, animate: previous != int.MinValue, duration: natural ? GlideDuration : JumpDuration);
        }

        if (index >= 0)
        {
            var start = lines[index].TimeSeconds;
            var end = index + 1 < lines.Count ? lines[index + 1].TimeSeconds : start + 4;
            SetFill(Math.Clamp((position - start) / Math.Max(0.6, (end - start) * 0.9), 0, 1));
        }
    }

    private void BuildLines(LyricsDocument document)
    {
        _renderedDocument = document;
        _index = int.MinValue;
        LinesPanel.Children.Clear();
        _lineBlocks.Clear();

        var font = (FontFamily)FindResource("UiFont");
        foreach (var line in document.Lines)
        {
            var text = line.Text.Trim();
            var block = new TextBlock
            {
                Text = text.Length == 0 ? "♪" : text,
                FontFamily = font,
                FontSize = LineFontSize,
                FontWeight = FontWeights.SemiBold,
                Foreground = InactiveBrush,
                Opacity = 0.28,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 540,
                Margin = new Thickness(0, 6, 0, 6),
                HorizontalAlignment = HorizontalAlignment.Center,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1, 1)
            };
            _lineBlocks.Add(block);
            LinesPanel.Children.Add(block);
        }

        // Start with the first line resting in the middle.
        LinesPanel.UpdateLayout();
        CenterOn(0, animate: false);
    }

    /// <summary>Active line: full white with the karaoke fill and a slight lift; others fade with distance.</summary>
    private void ApplyLineStates(int previous, int active)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        for (var i = 0; i < _lineBlocks.Count; i++)
        {
            var block = _lineBlocks[i];
            var distance = active < 0 ? i + 1 : Math.Abs(i - active);
            var opacity = distance switch
            {
                0 => 1.0,
                1 => 0.5,
                2 => 0.32,
                _ => 0.2
            };

            if (Math.Abs(block.Opacity - opacity) > 0.01)
            {
                block.BeginAnimation(OpacityProperty, new DoubleAnimation(opacity, GlideDuration) { EasingFunction = ease });
            }

            var isActive = i == active;
            block.Foreground = isActive ? _fillBrush : InactiveBrush;

            if (block.RenderTransform is ScaleTransform scale && (isActive || i == previous))
            {
                var target = isActive ? ActiveScale : 1.0;
                var grow = new DoubleAnimation(target, GlideDuration) { EasingFunction = ease };
                scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
                scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
            }
        }

        SetFill(0);
    }

    /// <summary>Glide the column so the given line's center sits in the middle of the viewport.</summary>
    private void CenterOn(int index, bool animate, TimeSpan? duration = null)
    {
        if (_lineBlocks.Count == 0 || Viewport.ActualHeight <= 0)
        {
            return;
        }

        var block = _lineBlocks[Math.Clamp(index, 0, _lineBlocks.Count - 1)];
        double lineCenter;
        try
        {
            lineCenter = block.TranslatePoint(new Point(0, 0), LinesPanel).Y + block.ActualHeight / 2;
        }
        catch
        {
            return;
        }

        var target = Viewport.ActualHeight / 2 - lineCenter;
        if (!animate)
        {
            LinesTranslate.BeginAnimation(TranslateTransform.YProperty, null);
            LinesTranslate.Y = target;
            return;
        }

        LinesTranslate.BeginAnimation(
            TranslateTransform.YProperty,
            new DoubleAnimation(target, duration ?? GlideDuration)
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
            });
    }

    private void ShowMessage(string title, string text)
    {
        _renderedDocument = null;
        _index = int.MinValue;
        LinesPanel.Children.Clear();
        _lineBlocks.Clear();
        LinesPanel.Visibility = Visibility.Collapsed;
        SyncDot.Visibility = Visibility.Collapsed;
        MessagePanel.Visibility = Visibility.Visible;
        MessageTitle.Text = title;
        MessageText.Text = text;
    }

    private void SetFill(double progress)
    {
        _fillEdge.Offset = progress;
        _fillFade.Offset = Math.Min(1, progress + 0.03);
    }

    private static int FindIndex(IReadOnlyList<LyricsLine> lines, double seconds)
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
}

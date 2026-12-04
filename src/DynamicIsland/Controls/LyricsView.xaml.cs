using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

public partial class LyricsView : UserControl
{
    private const int ScrollDurationMs = 240;

    private static readonly Brush InactiveLineBrush = CreateFrozenBrush(Color.FromRgb(0xC8, 0xC8, 0xD2));
    private static readonly Brush ActiveLineBrush = CreateFrozenBrush(Color.FromArgb(0xFA, 0xFF, 0xFF, 0xFF));
    private static readonly Brush PlainLineBrush = CreateFrozenBrush(Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF));
    private static readonly Brush HoverLineBrush = CreateFrozenBrush(Color.FromArgb(0x12, 0xFF, 0xFF, 0xFF));
    private static readonly Brush MutedDotBrush = CreateFrozenBrush(Color.FromRgb(0x6E, 0x6E, 0x78));

    private readonly MediaService _media;
    private readonly LyricsService _lyrics;
    private readonly SettingsService _settings;
    private readonly FontFamily _uiFont;
    private readonly DispatcherTimer _timer;
    private readonly DispatcherTimer _scrollTimer;
    private readonly List<LyricsLineVisual> _lineVisuals = new();

    private Color _highlightColor;
    private Brush _highlightBrush;
    private Brush _highlightBorderBrush;
    private Brush _accentSolidBrush;
    private string _highlightKey;
    private Color? _accentOverride;
    private int _currentLine = -1;
    private bool _initialized;
    private bool _rendering;
    private bool _loadingVisuals;
    private bool _statusActive;
    private double _scrollFrom;
    private double _scrollTo;
    private long _scrollStartTicks;
    private DateTime _manualScrollUntil = DateTime.MinValue;

    public LyricsView(MediaService media, LyricsService lyrics, SettingsService settings)
    {
        _media = media;
        _lyrics = lyrics;
        _settings = settings;

        _highlightKey = settings.Current.LyricsHighlightColor;
        _highlightColor = ResolveHighlightColor(_highlightKey);
        _highlightBrush = CreateHighlightBrush(_highlightColor);
        _highlightBorderBrush = CreateHighlightBorderBrush(_highlightColor);
        _accentSolidBrush = CreateFrozenBrush(_highlightColor);

        InitializeComponent();
        _uiFont = (FontFamily)FindResource("UiFont");

        _timer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _timer.Tick += (_, _) => UpdatePlayback();

        _scrollTimer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(15)
        };
        _scrollTimer.Tick += OnScrollTick;

        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        IsVisibleChanged += OnVisibleChanged;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        _lyrics.Changed += OnLyricsChanged;
        _lyrics.OffsetChanged += OnOffsetChanged;
        UpdateOffsetText();
        _settings.Changed += OnSettingsChanged;
        RenderLyrics();
        UpdatePlaybackTimer();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _timer.Stop();
        _scrollTimer.Stop();
        StopLoadingVisuals();
        _lyrics.Changed -= OnLyricsChanged;
        _settings.Changed -= OnSettingsChanged;
        _initialized = false;
    }

    private void OnVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        UpdatePlaybackTimer();
        if (IsVisible && _initialized)
        {
            UpdatePlayback();
        }
    }

    private void UpdatePlaybackTimer()
    {
        if (_initialized && IsVisible)
        {
            if (!_timer.IsEnabled)
            {
                _timer.Start();
            }
        }
        else
        {
            _timer.Stop();
            _scrollTimer.Stop();
        }
    }

    private void OnLyricsChanged()
    {
        if (Dispatcher.CheckAccess())
        {
            RenderLyrics();
            UpdateOffsetText();
        }
        else
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                RenderLyrics();
                UpdateOffsetText();
            }));
        }
    }

    private void OnSettingsChanged()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(OnSettingsChanged));
            return;
        }

        if (!_initialized)
        {
            return;
        }

        var key = _settings.Current.LyricsHighlightColor;
        if (string.Equals(key, _highlightKey, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _highlightKey = key;
        _highlightColor = EffectiveHighlight(key);
        _highlightBrush = CreateHighlightBrush(_highlightColor);
        _highlightBorderBrush = CreateHighlightBorderBrush(_highlightColor);
        _accentSolidBrush = CreateFrozenBrush(_highlightColor);

        if (_statusActive)
        {
            StatusDot.Fill = _accentSolidBrush;
        }

        foreach (var visual in _lineVisuals)
        {
            visual.Highlight.Background = _highlightBrush;
            visual.Highlight.BorderBrush = _highlightBorderBrush;
            visual.AccentBar.Background = _accentSolidBrush;
        }
    }

    /// <summary>Album accent tints the highlight while the user keeps the default lyric colour.</summary>
    public void SetAccentOverride(Color? accent)
    {
        if (_accentOverride == accent)
        {
            return;
        }

        _accentOverride = accent;
        _highlightKey = "__accent_refresh__";
        OnSettingsChanged();
    }

    private Color EffectiveHighlight(string? key) =>
        _accentOverride is Color accent &&
        string.Equals(key, ColorHex.DefaultLyricsHighlight, StringComparison.OrdinalIgnoreCase)
            ? accent
            : ResolveHighlightColor(key);

    private static Color ResolveHighlightColor(string? text) =>
        ColorHex.TryParse(text, out var color)
            ? color
            : Color.FromRgb(0x7C, 0x9C, 0xFF);

    private static Brush CreateHighlightBrush(Color color)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1),
            GradientStops = new GradientStopCollection
            {
                new GradientStop(Color.FromArgb(0x20, color.R, color.G, color.B), 0),
                new GradientStop(Color.FromArgb(0x0C, color.R, color.G, color.B), 1)
            }
        };

        brush.Freeze();
        return brush;
    }

    private static Brush CreateHighlightBorderBrush(Color color)
    {
        var brush = new SolidColorBrush(Color.FromArgb(0x1E, color.R, color.G, color.B));
        brush.Freeze();
        return brush;
    }

    private void RenderLyrics()
    {
        if (!_initialized)
        {
            return;
        }

        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(new Action(RenderLyrics));
            return;
        }

        if (_rendering)
        {
            return;
        }

        _rendering = true;
        try
        {
            _scrollTimer.Stop();
            _manualScrollUntil = DateTime.MinValue;
            LyricsStack.Children.Clear();
            _lineVisuals.Clear();
            _currentLine = -1;
            LyricsScroll.ScrollToTop();

            RefreshButton.IsEnabled = _media.Current is not null && !_lyrics.IsLoading;

            if (_lyrics.IsLoading)
            {
                StartLoadingVisuals();
                SetStatus("SEARCHING", _accentSolidBrush, "Fetching lyrics from LRCLIB", active: true);
                ShowMessage("Searching lyrics", "Looking up synced lines on LRCLIB...");
                return;
            }

            StopLoadingVisuals();

            var document = _lyrics.Current;
            if (document is null)
            {
                SetStatus("LRCLIB", MutedDotBrush, "Lyrics from LRCLIB", active: false);
                if (_media.Current is null)
                {
                    ShowMessage("Nothing playing", "Start a track to follow lyrics live.");
                }
                else
                {
                    ShowMessage("Lyrics unavailable", _lyrics.StatusMessage ?? "No matching lyrics found for this track.");
                }

                return;
            }

            if (document.IsInstrumental)
            {
                SetStatus("INSTRUMENTAL", MutedDotBrush, "Instrumental track", active: false);
                ShowMessage("Instrumental", "Enjoy the music — no vocals on this track.");
                return;
            }

            if (document.IsSynced && document.Lines.Count > 0)
            {
                SetStatus("SYNCED", _accentSolidBrush, "Synced lyrics \u00B7 Click any line to seek", active: true);
                HideMessage();

                for (var index = 0; index < document.Lines.Count; index++)
                {
                    var visual = CreateLineVisual(document.Lines[index], index);
                    _lineVisuals.Add(visual);
                    LyricsStack.Children.Add(visual.Border);
                }

                Dispatcher.BeginInvoke(new Action(() =>
                {
                    UpdatePlayback();
                    ScrollToCurrentLine();
                }), DispatcherPriority.Background);
                return;
            }

            if (!string.IsNullOrWhiteSpace(document.PlainLyrics))
            {
                SetStatus("PLAIN", MutedDotBrush, "Plain lyrics \u00B7 LRCLIB", active: false);
                HideMessage();

                var text = new TextBlock
                {
                    Text = document.PlainLyrics.Trim(),
                    TextWrapping = TextWrapping.Wrap,
                    FontFamily = _uiFont,
                    FontSize = 11.5,
                    Foreground = PlainLineBrush,
                    LineHeight = 18.5,
                    LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
                    Margin = new Thickness(6, 2, 6, 4)
                };
                LyricsStack.Children.Add(text);
                return;
            }

            SetStatus("LRCLIB", MutedDotBrush, "Lyrics from LRCLIB", active: false);
            ShowMessage("No lyrics found", "Try refreshing or playing another track.");
        }
        finally
        {
            _rendering = false;
        }
    }

    private LyricsLineVisual CreateLineVisual(LyricsLine line, int index)
    {
        var text = new TextBlock
        {
            Text = line.Text,
            TextWrapping = TextWrapping.Wrap,
            FontFamily = _uiFont,
            FontSize = 11.5,
            FontWeight = FontWeights.Medium,
            Foreground = InactiveLineBrush,
            LineHeight = 17,
            LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            Margin = new Thickness(12, 4.5, 10, 4.5),
            Opacity = 0.62
        };

        var highlight = new Border
        {
            Background = _highlightBrush,
            BorderBrush = _highlightBorderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Opacity = 0,
            IsHitTestVisible = false
        };

        var accentBar = new Border
        {
            Width = 2.5,
            CornerRadius = new CornerRadius(1.25),
            Background = _accentSolidBrush,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Stretch,
            Margin = new Thickness(4.5, 5.5, 0, 5.5),
            Opacity = 0,
            IsHitTestVisible = false
        };

        var content = new Grid();
        content.Children.Add(highlight);
        content.Children.Add(accentBar);
        content.Children.Add(text);

        var border = new Border
        {
            Background = Brushes.Transparent,
            CornerRadius = new CornerRadius(9),
            Margin = new Thickness(0, 0, 0, 2.5),
            Cursor = Cursors.Hand,
            Tag = line.Time,
            ToolTip = $"Jump to {FormatTimestamp(line.Time)}",
            Child = content
        };

        border.MouseEnter += (_, _) =>
        {
            if (_currentLine != index)
            {
                border.Background = HoverLineBrush;
                text.Opacity = 0.88;
            }
        };
        border.MouseLeave += (_, _) =>
        {
            border.Background = Brushes.Transparent;
            if (_currentLine != index)
            {
                text.Opacity = GetInactiveOpacity(index, _currentLine);
            }
        };
        border.MouseLeftButtonDown += OnLyricLineClick;

        return new LyricsLineVisual(border, highlight, accentBar, text);
    }

    private static string FormatTimestamp(TimeSpan time) =>
        time.TotalHours >= 1
            ? time.ToString(@"h\:mm\:ss")
            : time.ToString(@"m\:ss");

    private static double GetInactiveOpacity(int index, int currentLine)
    {
        if (currentLine < 0)
        {
            return 0.64;
        }

        return Math.Abs(index - currentLine) switch
        {
            1 => 0.62,
            2 => 0.38,
            _ => 0.22
        };
    }

    private void OnOffsetChanged() => Dispatcher.BeginInvoke(new Action(UpdateOffsetText));

    private void UpdateOffsetText()
    {
        var offset = _lyrics.CurrentOffsetSeconds;
        OffsetText.Text = LyricsService.FormatOffset(offset);
        OffsetText.Opacity = Math.Abs(offset) < 0.01 ? 0.6 : 1;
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

    private void OnLyricLineClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { Tag: TimeSpan time })
        {
            _manualScrollUntil = DateTime.MinValue;
            // Seek to where the line is sung, accounting for the per-song offset.
            var target = time - TimeSpan.FromSeconds(_lyrics.CurrentOffsetSeconds);
            _ = _media.SeekAsync(target < TimeSpan.Zero ? TimeSpan.Zero : target);
            e.Handled = true;
        }
    }

    private void UpdatePlayback()
    {
        var document = _lyrics.Current;
        if (document?.IsSynced != true || _lineVisuals.Count == 0 || !IsVisible)
        {
            return;
        }

        var position = _media.EstimatedPosition + TimeSpan.FromSeconds(_lyrics.CurrentOffsetSeconds);
        var index = FindLineIndex(document.Lines, position);
        if (index == _currentLine)
        {
            return;
        }

        SetCurrentLine(index);
    }

    private void SetCurrentLine(int index)
    {
        var oldIndex = _currentLine;
        _currentLine = index;
        ApplyLineState(index, oldIndex);

        Dispatcher.BeginInvoke(new Action(ScrollToCurrentLine), DispatcherPriority.Background);
    }

    private void ApplyLineState(int index, int oldIndex)
    {
        for (var i = 0; i < _lineVisuals.Count; i++)
        {
            var visual = _lineVisuals[i];
            var active = i == index;

            if (active)
            {
                visual.Border.Background = Brushes.Transparent;
            }

            visual.Text.Foreground = active ? ActiveLineBrush : InactiveLineBrush;
            visual.Text.FontWeight = active ? FontWeights.SemiBold : FontWeights.Medium;
            visual.Text.Opacity = active
                ? 1.0
                : visual.Border.IsMouseOver
                    ? 0.88
                    : GetInactiveOpacity(i, index);

            if (active)
            {
                AnimateActiveVisual(visual, 1);
            }
            else if (i == oldIndex)
            {
                AnimateActiveVisual(visual, 0);
            }
            else
            {
                visual.Highlight.BeginAnimation(OpacityProperty, null);
                visual.Highlight.Opacity = 0;
                visual.AccentBar.BeginAnimation(OpacityProperty, null);
                visual.AccentBar.Opacity = 0;
            }
        }
    }

    private static void AnimateActiveVisual(LyricsLineVisual visual, double target)
    {
        var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(200);

        visual.Highlight.BeginAnimation(
            OpacityProperty,
            new DoubleAnimation(target, duration) { EasingFunction = ease });
        visual.AccentBar.BeginAnimation(
            OpacityProperty,
            new DoubleAnimation(target, duration) { EasingFunction = ease });
    }

    private void ScrollToCurrentLine()
    {
        if (DateTime.Now < _manualScrollUntil)
        {
            return;
        }

        if (_currentLine < 0 || _currentLine >= _lineVisuals.Count || !LyricsScroll.IsVisible)
        {
            return;
        }

        if (LyricsScroll.ViewportHeight <= 0)
        {
            return;
        }

        try
        {
            var visual = _lineVisuals[_currentLine];
            var y = visual.Border
                .TransformToAncestor(LyricsStack)
                .Transform(new Point(0, 0)).Y;

            var target = y - (LyricsScroll.ViewportHeight - visual.Border.ActualHeight) / 2;
            target = Math.Clamp(target, 0, LyricsScroll.ScrollableHeight);
            AnimateScrollTo(target);
        }
        catch
        {
            // Layout can be transiently invalid while the panel is resizing.
        }
    }

    private void AnimateScrollTo(double target)
    {
        var from = LyricsScroll.VerticalOffset;
        if (Math.Abs(target - from) < 0.5)
        {
            LyricsScroll.ScrollToVerticalOffset(target);
            return;
        }

        _scrollFrom = from;
        _scrollTo = target;
        _scrollStartTicks = Stopwatch.GetTimestamp();
        _scrollTimer.Start();
    }

    private void OnScrollTick(object? sender, EventArgs e)
    {
        if (!LyricsScroll.IsVisible)
        {
            _scrollTimer.Stop();
            return;
        }

        var elapsedMs =
            (Stopwatch.GetTimestamp() - _scrollStartTicks) * 1000.0 / Stopwatch.Frequency;
        var progress = Math.Clamp(elapsedMs / ScrollDurationMs, 0, 1);
        var eased = 1 - Math.Pow(1 - progress, 3);

        LyricsScroll.ScrollToVerticalOffset(_scrollFrom + (_scrollTo - _scrollFrom) * eased);

        if (progress >= 1)
        {
            _scrollTimer.Stop();
        }
    }

    private void OnLyricsWheel(object sender, MouseWheelEventArgs e)
    {
        _scrollTimer.Stop();
        _manualScrollUntil = DateTime.Now.AddSeconds(5);
    }

    private static int FindLineIndex(IReadOnlyList<LyricsLine> lines, TimeSpan position)
    {
        var low = 0;
        var high = lines.Count - 1;
        var result = -1;
        var seconds = position.TotalSeconds;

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

    private void SetStatus(string text, Brush dotBrush, string tooltip, bool active)
    {
        _statusActive = active;
        LyricsStatus.Text = text;
        StatusBadge.ToolTip = tooltip;
        StatusDot.Fill = dotBrush;
        StatusDot.Opacity = 1;
    }

    private void StartLoadingVisuals()
    {
        if (_loadingVisuals)
        {
            return;
        }

        _loadingVisuals = true;

        var pulse = new DoubleAnimation(0.35, 1, TimeSpan.FromMilliseconds(650))
        {
            AutoReverse = true,
            RepeatBehavior = RepeatBehavior.Forever,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        StatusDot.BeginAnimation(OpacityProperty, pulse);

        var spin = new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(900))
        {
            RepeatBehavior = RepeatBehavior.Forever
        };
        RefreshRotate.BeginAnimation(RotateTransform.AngleProperty, spin);
    }

    private void StopLoadingVisuals()
    {
        if (!_loadingVisuals)
        {
            return;
        }

        _loadingVisuals = false;
        StatusDot.BeginAnimation(OpacityProperty, null);
        StatusDot.Opacity = 1;
        RefreshRotate.BeginAnimation(RotateTransform.AngleProperty, null);
        RefreshRotate.Angle = 0;
    }

    private void ShowMessage(string title, string message, string glyph = "\uE8D6")
    {
        LyricsMessageTitle.Text = title;
        LyricsMessage.Text = message;
        LyricsMessageGlyph.Text = glyph;
        LyricsMessagePanel.Visibility = Visibility.Visible;
        LyricsScroll.Visibility = Visibility.Collapsed;
    }

    private void HideMessage()
    {
        LyricsMessagePanel.Visibility = Visibility.Collapsed;
        LyricsScroll.Visibility = Visibility.Visible;
    }

    private void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        _ = _lyrics.LoadAsync(_media.Current, force: true);
    }

    private static Brush CreateFrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private sealed record LyricsLineVisual(
        Border Border,
        Border Highlight,
        Border AccentBar,
        TextBlock Text);
}

using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DynamicIsland.Controls;

public sealed class WaveformScrubber : FrameworkElement
{
    public static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
        nameof(Progress),
        typeof(double),
        typeof(WaveformScrubber),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty DurationProperty = DependencyProperty.Register(
        nameof(Duration),
        typeof(TimeSpan),
        typeof(WaveformScrubber),
        new FrameworkPropertyMetadata(TimeSpan.Zero));

    public static readonly DependencyProperty SeedProperty = DependencyProperty.Register(
        nameof(Seed),
        typeof(int),
        typeof(WaveformScrubber),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PlayedBrushProperty = DependencyProperty.Register(
        nameof(PlayedBrush),
        typeof(Brush),
        typeof(WaveformScrubber),
        new FrameworkPropertyMetadata(
            new SolidColorBrush(Color.FromRgb(0xF6, 0xA6, 0xC8)),
            FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TrackBrushProperty = DependencyProperty.Register(
        nameof(TrackBrush),
        typeof(Brush),
        typeof(WaveformScrubber),
        new FrameworkPropertyMetadata(
            new SolidColorBrush(Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF)),
            FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Live audio energy (0..1): bars around the playhead pulse with the music.</summary>
    public static readonly DependencyProperty LiveLevelProperty = DependencyProperty.Register(
        nameof(LiveLevel),
        typeof(double),
        typeof(WaveformScrubber),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public double LiveLevel
    {
        get => (double)GetValue(LiveLevelProperty);
        set => SetValue(LiveLevelProperty, value);
    }

    private bool _isHovering;
    private bool _isDragging;
    private double _hoverRatio;
    private double _dragRatio;

    public double Progress
    {
        get => (double)GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    public TimeSpan Duration
    {
        get => (TimeSpan)GetValue(DurationProperty);
        set => SetValue(DurationProperty, value);
    }

    public int Seed
    {
        get => (int)GetValue(SeedProperty);
        set => SetValue(SeedProperty, value);
    }

    public Brush PlayedBrush
    {
        get => (Brush)GetValue(PlayedBrushProperty);
        set => SetValue(PlayedBrushProperty, value);
    }

    public Brush TrackBrush
    {
        get => (Brush)GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public bool IsScrubbing => _isDragging;

    public event EventHandler<double>? SeekRequested;
    public event Action<bool>? ScrubbingChanged;

    public WaveformScrubber()
    {
        Height = 20;
        Cursor = Cursors.Hand;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        var width = ActualWidth;
        var height = ActualHeight;
        if (width < 8 || height < 6)
        {
            return;
        }

        drawingContext.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));

        const double barWidth = 2.5;
        const double gap = 2.0;
        const double step = barWidth + gap;

        var count = Math.Max(1, (int)Math.Floor((width + gap) / step));
        if (count < 1)
        {
            return;
        }

        var total = count * step - gap;
        var left = (width - total) / 2;
        var activeProgress = Math.Clamp(_isDragging ? _dragRatio : Progress, 0, 1);
        var hoverRatio = Math.Clamp(_hoverRatio, 0, 1);
        var playedIndex = Math.Clamp((int)Math.Floor(activeProgress * count), 0, count - 1);
        var hoverIndex = _isHovering || _isDragging
            ? Math.Clamp((int)Math.Floor(hoverRatio * count), 0, count - 1)
            : -1;

        var accentColor = ExtractColor(PlayedBrush, Color.FromRgb(0xF6, 0xA6, 0xC8));
        var playedEdge = activeProgress * width;
        var hoverEdge = hoverRatio * width;

        var previewBrush = CreatePreviewBrush(accentColor, 0x6E);
        var playheadBrush = CreatePreviewBrush(Lighten(accentColor, 0.25), 0xFF);
        var hoverBarBrush = CreatePreviewBrush(Lighten(accentColor, 0.35), 0xFF);
        var played = PlayedBrush;
        var track = TrackBrush;

        var maxBarHeight = height - 2.0;

        for (var i = 0; i < count; i++)
        {
            var noise = Hash(Seed, i) / (double)int.MaxValue;
            var wave = 0.5 + 0.5 * Math.Sin(i * 0.63 + (Seed % 29) * 0.37);
            var mix = 0.58 * noise + 0.42 * wave;
            var baseHeight = 3.5 + (maxBarHeight - 4.5) * (0.14 + 0.86 * mix);

            var x = left + i * step;
            var barCenter = x + barWidth / 2;
            var isPlayed = barCenter <= playedEdge;

            // Subtle height boost at the playhead and gentle magnetic wave near hover cursor.
            var scale = 1.0;
            if (activeProgress > 0.001 && i == playedIndex)
            {
                scale = Math.Max(scale, 1.15);
            }

            var live = LiveLevel;
            if (live > 0.01)
            {
                var dist = Math.Abs(i - playedIndex);
                if (dist <= 9)
                {
                    // Each bar reacts a little differently so the pulse reads as music, not a block.
                    var falloff = Math.Cos(dist / 9.0 * (Math.PI / 2));
                    var jitter = 0.55 + 0.45 * noise;
                    scale = Math.Max(scale, 1.0 + live * 0.9 * falloff * jitter);
                }
            }

            if (hoverIndex >= 0)
            {
                var dist = Math.Abs(i - hoverIndex);
                if (dist <= 3)
                {
                    var boost = 1.0 + 0.22 * Math.Cos(dist / 3.5 * (Math.PI / 2));
                    scale = Math.Max(scale, boost);
                }
            }

            var barHeight = Math.Min(maxBarHeight, baseHeight * scale);
            var y = (height - barHeight) / 2;

            Brush brush;
            if (hoverIndex >= 0 && i == hoverIndex)
            {
                brush = hoverBarBrush;
            }
            else if (activeProgress > 0.001 && i == playedIndex)
            {
                brush = playheadBrush;
            }
            else if (_isHovering && !_isDragging)
            {
                var betweenForward = !isPlayed && barCenter <= hoverEdge;
                var betweenBackward = isPlayed && barCenter > hoverEdge;
                if (betweenForward || betweenBackward)
                {
                    brush = previewBrush;
                }
                else
                {
                    brush = isPlayed ? played : track;
                }
            }
            else
            {
                brush = isPlayed ? played : track;
            }

            drawingContext.DrawRoundedRectangle(
                brush,
                null,
                new Rect(x, y, barWidth, barHeight),
                barWidth / 2,
                barWidth / 2);
        }
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        _isHovering = true;
        UpdatePointerRatio(e.GetPosition(this).X);
        InvalidateVisual();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        UpdatePointerRatio(e.GetPosition(this).X);
        if (_isDragging)
        {
            _dragRatio = _hoverRatio;
        }

        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (!_isDragging)
        {
            _isHovering = false;
            ToolTip = "Seek";
            InvalidateVisual();
        }
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);

        if (ActualWidth <= 0)
        {
            return;
        }

        _isHovering = true;
        _isDragging = true;
        ScrubbingChanged?.Invoke(true);
        UpdatePointerRatio(e.GetPosition(this).X);
        _dragRatio = _hoverRatio;
        CaptureMouse();
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);

        if (!_isDragging)
        {
            return;
        }

        UpdatePointerRatio(e.GetPosition(this).X);
        _dragRatio = _hoverRatio;
        _isDragging = false;
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }

        ScrubbingChanged?.Invoke(false);
        Progress = _dragRatio;
        SeekRequested?.Invoke(this, _dragRatio);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (_isDragging)
        {
            _isDragging = false;
            ScrubbingChanged?.Invoke(false);
            InvalidateVisual();
        }
    }

    private void UpdatePointerRatio(double x)
    {
        if (ActualWidth <= 0)
        {
            return;
        }

        _hoverRatio = Math.Clamp(x / ActualWidth, 0, 1);

        if (Duration > TimeSpan.Zero)
        {
            var target = TimeSpan.FromTicks((long)(Duration.Ticks * _hoverRatio));
            ToolTip = $"{FormatTime(target)} / {FormatTime(Duration)}";
        }
        else
        {
            ToolTip = "Seek";
        }
    }

    private static string FormatTime(TimeSpan value)
    {
        if (value < TimeSpan.Zero)
        {
            value = TimeSpan.Zero;
        }

        return value.TotalHours >= 1
            ? value.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)
            : value.ToString(@"m\:ss", CultureInfo.InvariantCulture);
    }

    private static Color ExtractColor(Brush? brush, Color fallback) =>
        brush is SolidColorBrush solid ? solid.Color : fallback;

    private static Color Lighten(Color color, double amount)
    {
        var r = (byte)Math.Clamp(color.R + (255 - color.R) * amount, 0, 255);
        var g = (byte)Math.Clamp(color.G + (255 - color.G) * amount, 0, 255);
        var b = (byte)Math.Clamp(color.B + (255 - color.B) * amount, 0, 255);
        return Color.FromRgb(r, g, b);
    }

    private static Brush CreatePreviewBrush(Color color, byte alpha)
    {
        var brush = new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
        brush.Freeze();
        return brush;
    }

    private static int Hash(int seed, int index)
    {
        unchecked
        {
            var value = seed * 374761393 + index * 668265263;
            value = (value ^ (value >> 13)) * 1274126177;
            return (value ^ (value >> 16)) & 0x7FFFFFFF;
        }
    }
}

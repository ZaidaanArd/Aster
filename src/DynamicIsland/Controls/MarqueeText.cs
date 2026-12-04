using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace DynamicIsland.Controls;

/// <summary>
/// Displays single-line text and gently scrolls back-and-forth only when the text
/// overflows the available width and the control is visible.
/// </summary>
public sealed class MarqueeText : Border
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text),
        typeof(string),
        typeof(MarqueeText),
        new FrameworkPropertyMetadata(string.Empty, OnTextPropertyChanged));

    public static readonly DependencyProperty FontFamilyProperty =
        TextBlock.FontFamilyProperty.AddOwner(typeof(MarqueeText), new FrameworkPropertyMetadata(OnStylePropertyChanged));

    public static readonly DependencyProperty FontSizeProperty =
        TextBlock.FontSizeProperty.AddOwner(typeof(MarqueeText), new FrameworkPropertyMetadata(12.0, OnStylePropertyChanged));

    public static readonly DependencyProperty FontWeightProperty =
        TextBlock.FontWeightProperty.AddOwner(typeof(MarqueeText), new FrameworkPropertyMetadata(FontWeights.Normal, OnStylePropertyChanged));

    public static readonly DependencyProperty ForegroundProperty =
        TextBlock.ForegroundProperty.AddOwner(typeof(MarqueeText), new FrameworkPropertyMetadata(Brushes.White, OnStylePropertyChanged));

    private static readonly Brush EdgeFadeMask = CreateEdgeFadeMask();

    private readonly Canvas _host;
    private readonly TextBlock _textBlock;
    private readonly TranslateTransform _translate;
    private double _lastOverflow;
    private bool _animating;

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public FontFamily FontFamily
    {
        get => (FontFamily)GetValue(FontFamilyProperty);
        set => SetValue(FontFamilyProperty, value);
    }

    public double FontSize
    {
        get => (double)GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    public FontWeight FontWeight
    {
        get => (FontWeight)GetValue(FontWeightProperty);
        set => SetValue(FontWeightProperty, value);
    }

    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    public MarqueeText()
    {
        ClipToBounds = true;
        Background = Brushes.Transparent;
        SnapsToDevicePixels = true;

        _translate = new TranslateTransform();
        _textBlock = new TextBlock
        {
            TextWrapping = TextWrapping.NoWrap,
            RenderTransform = _translate
        };

        _host = new Canvas
        {
            ClipToBounds = true,
            VerticalAlignment = VerticalAlignment.Center
        };
        _host.Children.Add(_textBlock);
        Child = _host;

        SizeChanged += (_, _) => UpdateMarquee();
        IsVisibleChanged += (_, _) => UpdateMarquee();
        Loaded += (_, _) => UpdateMarquee();
        Unloaded += (_, _) => StopAnimation();
    }

    protected override Size MeasureOverride(Size constraint)
    {
        _textBlock.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var desiredHeight = Math.Ceiling(_textBlock.DesiredSize.Height);
        _host.Height = desiredHeight;
        var desiredWidth = double.IsInfinity(constraint.Width)
            ? _textBlock.DesiredSize.Width
            : Math.Min(constraint.Width, _textBlock.DesiredSize.Width);
        return new Size(desiredWidth, desiredHeight);
    }

    private static void OnTextPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var control = (MarqueeText)d;
        control._textBlock.Text = (string?)e.NewValue ?? string.Empty;
        control._lastOverflow = -1;
        control.InvalidateMeasure();
        control.UpdateMarquee();
    }

    private static void OnStylePropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var control = (MarqueeText)d;
        control._textBlock.FontFamily = control.FontFamily;
        control._textBlock.FontSize = control.FontSize;
        control._textBlock.FontWeight = control.FontWeight;
        control._textBlock.Foreground = control.Foreground;
        control._lastOverflow = -1;
        control.InvalidateMeasure();
        control.UpdateMarquee();
    }

    private void UpdateMarquee()
    {
        if (!IsLoaded || !IsVisible || ActualWidth <= 4 || string.IsNullOrEmpty(_textBlock.Text))
        {
            StopAnimation();
            OpacityMask = null;
            return;
        }

        _textBlock.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var textWidth = _textBlock.DesiredSize.Width;
        var available = ActualWidth;
        var overflow = textWidth - available;

        if (overflow <= 2.0)
        {
            StopAnimation();
            OpacityMask = null;
            _lastOverflow = 0;
            return;
        }

        OpacityMask = EdgeFadeMask;

        if (_animating && Math.Abs(overflow - _lastOverflow) < 1.5)
        {
            return;
        }

        _lastOverflow = overflow;
        var shift = -(overflow + 8.0);
        var travelSeconds = Math.Clamp(Math.Abs(shift) / 28.0, 1.4, 9.0);
        var t1 = TimeSpan.FromSeconds(2.0);
        var t2 = t1 + TimeSpan.FromSeconds(travelSeconds);
        var t3 = t2 + TimeSpan.FromSeconds(1.5);
        var t4 = t3 + TimeSpan.FromSeconds(travelSeconds * 0.75);
        var total = t4 + TimeSpan.FromSeconds(1.2);

        var animation = new DoubleAnimationUsingKeyFrames
        {
            RepeatBehavior = RepeatBehavior.Forever,
            Duration = total
        };
        animation.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        animation.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(t1)));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(shift, KeyTime.FromTimeSpan(t2))
        {
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        });
        animation.KeyFrames.Add(new LinearDoubleKeyFrame(shift, KeyTime.FromTimeSpan(t3)));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(t4))
        {
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        });
        animation.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(total)));

        _animating = true;
        _translate.BeginAnimation(TranslateTransform.XProperty, animation);
    }

    private void StopAnimation()
    {
        if (!_animating && _translate.X == 0)
        {
            return;
        }

        _animating = false;
        _translate.BeginAnimation(TranslateTransform.XProperty, null);
        _translate.X = 0;
    }

    private static Brush CreateEdgeFadeMask()
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 0),
            GradientStops = new GradientStopCollection
            {
                new GradientStop(Color.FromArgb(0x20, 0xFF, 0xFF, 0xFF), 0.0),
                new GradientStop(Colors.White, 0.04),
                new GradientStop(Colors.White, 0.93),
                new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 1.0)
            }
        };
        brush.Freeze();
        return brush;
    }
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>Named countdown timers: preset chips to start, and a list of running timers with pause/cancel.</summary>
public partial class TimersView : UserControl
{
    private static readonly Brush TimerBrush = Frozen(Color.FromRgb(0x5C, 0xD6, 0xC0));
    private static readonly Brush ChipBg = Frozen(Color.FromArgb(0x14, 0x5C, 0xD6, 0xC0));
    private static readonly Brush ChipBorder = Frozen(Color.FromArgb(0x33, 0x5C, 0xD6, 0xC0));
    private static readonly Brush TrackBrush = Frozen(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF));

    private readonly TimerService _timers;
    private readonly SettingsService _settings;
    private readonly FontFamily _uiFont;
    private readonly FontFamily _glyphFont;
    private readonly Dictionary<Guid, (TextBlock Time, Path Ring, TextBlock PauseGlyph)> _rows = new();

    public event Action? PomodoroRequested;

    public TimersView(TimerService timers, SettingsService settings)
    {
        _timers = timers;
        _settings = settings;
        InitializeComponent();
        _uiFont = (FontFamily)FindResource("UiFont");
        _glyphFont = (FontFamily)FindResource("GlyphFont");

        _timers.Changed += RenderActive;
        _timers.Tick += UpdateRows;
        _settings.Changed += () => Dispatcher.BeginInvoke(new Action(RenderPresets));
        RenderPresets();
        RenderActive();
    }

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private void OnPomodoroClick(object sender, RoutedEventArgs e) => PomodoroRequested?.Invoke();

    private void RenderPresets()
    {
        PresetPanel.Children.Clear();
        var presets = _settings.Current.TimerPresets is { Count: > 0 } list ? list : TimerPreset.Defaults();
        foreach (var preset in presets.Take(6))
        {
            var chip = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9, 3, 9, 3),
                Margin = new Thickness(0, 0, 6, 5),
                Background = ChipBg,
                BorderBrush = ChipBorder,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                ToolTip = $"Start \"{preset.Name}\" for {preset.Minutes} min",
                Child = new TextBlock
                {
                    Text = $"{preset.Name} · {preset.Minutes}m",
                    FontFamily = _uiFont,
                    FontSize = 10,
                    FontWeight = FontWeights.Medium,
                    Foreground = (Brush)FindResource("TextPrimary")
                }
            };
            var captured = preset;
            chip.MouseLeftButtonUp += (_, e) =>
            {
                _timers.Start(captured.Name, captured.Minutes);
                e.Handled = true;
            };
            PresetPanel.Children.Add(chip);
        }
    }

    private void RenderActive()
    {
        ActiveList.Children.Clear();
        _rows.Clear();
        foreach (var timer in _timers.Timers)
        {
            ActiveList.Children.Add(CreateRow(timer));
        }

        EmptyText.Visibility = _timers.Timers.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateRows();
    }

    private UIElement CreateRow(NamedTimer timer)
    {
        var ring = new Path { Stroke = TimerBrush, StrokeThickness = 2.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        var ringHost = new Grid { Width = 24, Height = 24, Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
        ringHost.Children.Add(new Ellipse { Width = 20, Height = 20, Stroke = TrackBrush, StrokeThickness = 2.4 });
        ringHost.Children.Add(ring);

        var name = new TextBlock
        {
            Text = timer.Name,
            FontFamily = _uiFont,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("TextPrimary"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        var time = new TextBlock
        {
            FontFamily = _uiFont,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = TimerBrush,
            Margin = new Thickness(8, 0, 6, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        time.SetValue(Typography.NumeralAlignmentProperty, FontNumeralAlignment.Tabular);

        var pauseGlyph = new TextBlock { FontFamily = _glyphFont, FontSize = 10 };
        var pause = new Button { Style = (Style)FindResource("MiniIconButton"), Width = 22, Height = 22, Content = pauseGlyph, ToolTip = "Pause / resume" };
        pause.Click += (_, e) => { _timers.TogglePause(timer); e.Handled = true; };
        var cancel = new Button
        {
            Style = (Style)FindResource("MiniIconButton"),
            Width = 22,
            Height = 22,
            ToolTip = "Cancel",
            Content = new TextBlock { Text = "×", FontFamily = _uiFont, FontSize = 12, Margin = new Thickness(0, -1, 0, 0) }
        };
        cancel.Click += (_, e) => { _timers.Cancel(timer); e.Handled = true; };

        var grid = new Grid { Margin = new Thickness(0, 0, 0, 5) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(name, 1);
        Grid.SetColumn(time, 2);
        Grid.SetColumn(pause, 3);
        Grid.SetColumn(cancel, 4);
        grid.Children.Add(ringHost);
        grid.Children.Add(name);
        grid.Children.Add(time);
        grid.Children.Add(pause);
        grid.Children.Add(cancel);

        _rows[timer.Id] = (time, ring, pauseGlyph);
        return new Border
        {
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(8, 5, 6, 5),
            Margin = new Thickness(0, 0, 0, 5),
            Background = Frozen(Color.FromArgb(0x0E, 0xFF, 0xFF, 0xFF)),
            Child = grid
        };
    }

    private void UpdateRows()
    {
        foreach (var timer in _timers.Timers)
        {
            if (!_rows.TryGetValue(timer.Id, out var row))
            {
                continue;
            }

            row.Time.Text = Format(timer.Remaining);
            row.Time.Opacity = timer.IsPaused ? 0.5 : 1;
            row.PauseGlyph.Text = timer.IsPaused ? "" : "";
            row.Ring.Data = Arc(timer.Progress, 12, 10);
        }
    }

    internal static string Format(TimeSpan value) =>
        value.TotalHours >= 1 ? value.ToString(@"h\:mm\:ss") : value.ToString(@"m\:ss");

    internal static Geometry? Arc(double ratio, double center, double radius)
    {
        if (ratio <= 0.002)
        {
            return null;
        }

        if (ratio >= 0.998)
        {
            return new EllipseGeometry(new Point(center, center), radius, radius);
        }

        var angle = ratio * 2 * Math.PI - Math.PI / 2;
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(new Point(center, center - radius), false, false);
            ctx.ArcTo(
                new Point(center + radius * Math.Cos(angle), center + radius * Math.Sin(angle)),
                new Size(radius, radius), 0, ratio > 0.5, SweepDirection.Clockwise, true, true);
        }

        geometry.Freeze();
        return geometry;
    }
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>Per-app volume rows under the output devices in the SOUND picker.</summary>
public partial class IslandView
{
    private readonly Dictionary<uint, (Slider Slider, TextBlock MuteGlyph, TextBlock Percent)> _mixerRows = new();
    private DispatcherTimer? _mixerTimer;
    private string _mixerSignature = string.Empty;

    private void RenderMixerSection()
    {
        _mixerRows.Clear();
        var sessions = _audio.GetAppSessions();
        _mixerSignature = string.Join(',', sessions.Select(s => s.ProcessId));

        QuickPickerList.Children.Add(new TextBlock
        {
            Text = "APPS",
            FontFamily = _uiFont,
            FontSize = 9,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("TextSecondary"),
            Margin = new Thickness(4, 0, 0, 4)
        });

        if (sessions.Count == 0)
        {
            QuickPickerList.Children.Add(new TextBlock
            {
                Text = "No apps are playing audio",
                FontFamily = _uiFont,
                FontSize = 10,
                Foreground = (Brush)FindResource("TextTertiary"),
                Margin = new Thickness(4, 0, 0, 4)
            });
        }

        foreach (var session in sessions)
        {
            QuickPickerList.Children.Add(CreateMixerRow(session));
        }

        _mixerTimer ??= CreateMixerTimer();
        _mixerTimer.Start();
    }

    private DispatcherTimer CreateMixerTimer()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => RefreshMixer();
        return timer;
    }

    /// <summary>Keeps values live; rebuilds only when apps start/stop (never while a slider is being dragged).</summary>
    private void RefreshMixer()
    {
        if (_activePicker != PickerKind.AudioOutput)
        {
            _mixerTimer?.Stop();
            return;
        }

        var sessions = _audio.GetAppSessions();
        var signature = string.Join(',', sessions.Select(s => s.ProcessId));
        var dragging = _mixerRows.Values.Any(r => r.Slider.IsMouseCaptureWithin);
        if (signature != _mixerSignature && !dragging)
        {
            RenderQuickPicker();
            return;
        }

        foreach (var session in sessions)
        {
            if (_mixerRows.TryGetValue(session.ProcessId, out var row) && !row.Slider.IsMouseCaptureWithin)
            {
                row.Slider.Value = session.Volume;
                ApplyMuteVisual(row.MuteGlyph, row.Percent, session.Muted, session.Volume);
            }
        }
    }

    private UIElement CreateMixerRow(AppAudioSession session)
    {
        FrameworkElement icon;
        var image = session.ExecutablePath is { } path ? AppIdentity.IconForExecutable(path) : null;
        if (image is not null)
        {
            icon = new Image { Source = image, Width = 18, Height = 18 };
        }
        else
        {
            icon = new TextBlock
            {
                Text = "",
                FontFamily = _glyphFont,
                FontSize = 12,
                Width = 18,
                TextAlignment = TextAlignment.Center,
                Foreground = (Brush)FindResource("TextSecondary")
            };
        }

        icon.VerticalAlignment = VerticalAlignment.Center;
        icon.Margin = new Thickness(2, 0, 8, 0);

        var name = new TextBlock
        {
            Text = session.Name,
            FontFamily = _uiFont,
            FontSize = 10.5,
            Foreground = (Brush)FindResource("TextPrimary"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Width = 82,
            ToolTip = session.Name
        };

        var slider = new Slider
        {
            Style = (Style)FindResource("MixerSlider"),
            Minimum = 0,
            Maximum = 1,
            Value = session.Volume,
            Foreground = _accentBrush,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 6, 0)
        };

        var percent = new TextBlock
        {
            FontFamily = _uiFont,
            FontSize = 9.5,
            Width = 26,
            TextAlignment = TextAlignment.Right,
            Foreground = (Brush)FindResource("TextTertiary"),
            VerticalAlignment = VerticalAlignment.Center
        };
        percent.SetValue(System.Windows.Documents.Typography.NumeralAlignmentProperty, FontNumeralAlignment.Tabular);

        var muteGlyph = new TextBlock { FontFamily = _glyphFont, FontSize = 10.5 };
        var mute = new Button
        {
            Style = (Style)FindResource("MiniIconButton"),
            Width = 22,
            Height = 22,
            Content = muteGlyph,
            ToolTip = "Mute / unmute",
            Margin = new Thickness(2, 0, 0, 0)
        };

        var pid = session.ProcessId;
        var muted = session.Muted;
        ApplyMuteVisual(muteGlyph, percent, muted, session.Volume);
        slider.ValueChanged += (_, e) =>
        {
            _audio.SetAppVolume(pid, (float)e.NewValue);
            ApplyMuteVisual(muteGlyph, percent, muted, e.NewValue);
            _lastActivity = DateTime.Now;
        };
        mute.Click += (_, e) =>
        {
            e.Handled = true;
            muted = !muted;
            _audio.SetAppMute(pid, muted);
            ApplyMuteVisual(muteGlyph, percent, muted, slider.Value);
        };

        var grid = new Grid { Margin = new Thickness(0, 1, 0, 1), MinHeight = 26 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(name, 1);
        Grid.SetColumn(slider, 2);
        Grid.SetColumn(percent, 3);
        Grid.SetColumn(mute, 4);
        grid.Children.Add(icon);
        grid.Children.Add(name);
        grid.Children.Add(slider);
        grid.Children.Add(percent);
        grid.Children.Add(mute);

        _mixerRows[pid] = (slider, muteGlyph, percent);
        return grid;
    }

    private static void ApplyMuteVisual(TextBlock glyph, TextBlock percent, bool muted, double volume)
    {
        glyph.Text = muted ? "" : "";
        glyph.Foreground = muted ? MutedAudioBrush : Brushes.White;
        percent.Text = muted ? "off" : $"{Math.Round(volume * 100):0}";
    }
}

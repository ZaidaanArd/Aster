using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>Immersive karaoke view: previous, current (filling) and next synced line, centered.</summary>
public partial class BigLyricsView : UserControl
{
    private readonly MediaService _media;
    private readonly LyricsService _lyrics;
    private readonly DispatcherTimer _timer;
    private int _index = int.MinValue;

    public BigLyricsView(MediaService media, LyricsService lyrics)
    {
        _media = media;
        _lyrics = lyrics;
        InitializeComponent();

        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(90) };
        _timer.Tick += (_, _) => Update();
        IsVisibleChanged += (_, _) => SyncTimer();
        Loaded += (_, _) => _lyrics.Changed += OnLyricsChanged;
        Unloaded += (_, _) =>
        {
            _lyrics.Changed -= OnLyricsChanged;
            _timer.Stop();
        };
    }

    private void OnLyricsChanged() => Dispatcher.BeginInvoke(new Action(() =>
    {
        _index = int.MinValue;
        Update();
    }));

    private void SyncTimer()
    {
        if (IsVisible)
        {
            _index = int.MinValue;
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
        LineStack.Visibility = Visibility.Visible;
        SyncDot.Visibility = Visibility.Visible;

        var lines = document.Lines;
        var position = _media.EstimatedPosition.TotalSeconds;
        var index = FindIndex(lines, position);

        if (index != _index)
        {
            var advanced = _index != int.MinValue && index == _index + 1;
            _index = index;
            PreviousLine.Text = index > 0 ? Clean(lines[index - 1].Text) : string.Empty;
            CurrentLine.Text = index >= 0 ? DisplayText(lines[index].Text) : "♪";
            NextLine.Text = index + 1 < lines.Count ? Clean(lines[index + 1].Text) : string.Empty;
            AnimateLineChange(advanced);
        }

        if (index < 0)
        {
            SetFill(0);
            return;
        }

        var start = lines[index].TimeSeconds;
        var end = index + 1 < lines.Count ? lines[index + 1].TimeSeconds : start + 4;
        SetFill(Math.Clamp((position - start) / Math.Max(0.6, (end - start) * 0.9), 0, 1));
    }

    private void ShowMessage(string title, string text)
    {
        _index = int.MinValue;
        LineStack.Visibility = Visibility.Collapsed;
        SyncDot.Visibility = Visibility.Collapsed;
        MessagePanel.Visibility = Visibility.Visible;
        MessageTitle.Text = title;
        MessageText.Text = text;
    }

    private void AnimateLineChange(bool advanced)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(advanced ? 360 : 200);
        LineStackTranslate.BeginAnimation(
            TranslateTransform.YProperty,
            new DoubleAnimation(advanced ? 22 : 0, 0, duration) { EasingFunction = ease });

        var blur = new BlurEffect { Radius = 6, RenderingBias = RenderingBias.Performance };
        CurrentLine.Effect = blur;
        var fade = new DoubleAnimation(6, 0, duration) { EasingFunction = ease };
        fade.Completed += (_, _) =>
        {
            if (ReferenceEquals(CurrentLine.Effect, blur))
            {
                CurrentLine.Effect = null;
            }
        };
        blur.BeginAnimation(BlurEffect.RadiusProperty, fade);
    }

    private void SetFill(double progress)
    {
        FillStop1.Offset = progress;
        FillStop2.Offset = Math.Min(1, progress + 0.03);
    }

    private static string Clean(string text) => text.Trim();

    private static string DisplayText(string text)
    {
        var value = text.Trim();
        return value.Length == 0 ? "♪" : value;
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

using System.Windows.Threading;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>Feeds the real audio spectrum into the pill equalizer, the dancing mascot and the waveform.</summary>
public partial class IslandView
{
    private static readonly TimeSpan SimulatedEqInterval = TimeSpan.FromMilliseconds(120);
    private static readonly TimeSpan LiveEqInterval = TimeSpan.FromMilliseconds(50);

    private readonly AudioVisualizerService _visualizer;
    private readonly float[] _vizBands = new float[AudioVisualizerService.BandCount];
    private DispatcherTimer? _vizPanelTimer;
    private bool _vizLive;
    private float _vizBass;

    /// <summary>Capture only while something visible would react to it.</summary>
    private bool VisualizerWanted =>
        _initialized &&
        _settings.Current.AudioVisualizer &&
        IsVisible &&
        _snapshot?.IsPlaying == true &&
        !_peekActive &&
        ((!_expanded && _compactMediaVisible && !_settings.Current.MinimalNotch) ||
         (_expanded && _mode is PanelMode.Music or PanelMode.Lyrics));

    private void UpdateVisualizer()
    {
        var want = VisualizerWanted;
        _visualizer.SetActive(want);
        _equalizerTimer.Interval = want ? LiveEqInterval : SimulatedEqInterval;

        if (want && _expanded)
        {
            if (_vizPanelTimer is null)
            {
                _vizPanelTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(40) };
                _vizPanelTimer.Tick += (_, _) => TickPanelVisualizer();
            }

            _vizPanelTimer.Start();
        }
        else
        {
            _vizPanelTimer?.Stop();
            Waveform.LiveLevel = 0;
        }

        if (!want)
        {
            _vizLive = false;
        }
    }

    /// <summary>Pulls fresh band levels; false when no real audio is flowing (simulation takes over).</summary>
    private bool ReadVisualizer()
    {
        if (!_visualizer.HasSignal)
        {
            _vizLive = false;
            _vizBass = 0;
            return false;
        }

        _vizBass = _visualizer.Read(_vizBands);
        _vizLive = true;
        return true;
    }

    private void TickPanelVisualizer()
    {
        if (!ReadVisualizer())
        {
            Waveform.LiveLevel *= 0.8;
            return;
        }

        // Weighted energy: bass and low-mids drive the pulse most.
        var energy = _vizBands[0] * 0.4 + _vizBands[1] * 0.3 + _vizBands[2] * 0.2 + _vizBands[3] * 0.1;
        Waveform.LiveLevel = Math.Clamp(energy, 0, 1);
    }
}

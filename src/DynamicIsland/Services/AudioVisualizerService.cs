using NAudio.Dsp;
using NAudio.Wave;

namespace DynamicIsland.Services;

/// <summary>
/// Real-time spectrum of whatever is playing, via WASAPI loopback on the default output.
/// Audio is analysed in memory (FFT → 5 bands + bass energy) and never stored or sent anywhere.
/// Capture only runs while <see cref="SetActive"/> is true, so an idle island costs nothing.
/// </summary>
public sealed class AudioVisualizerService : IDisposable
{
    public const int BandCount = 5;
    private const int FftSize = 1024;
    private const int FftExponent = 10;

    // Band edges in Hz (log-ish spacing): bass, low-mid, mid, presence, air.
    private static readonly double[] BandEdges = { 30, 150, 450, 1400, 4500, 14000 };

    private readonly object _gate = new();
    private readonly float[] _window = new float[FftSize];
    private readonly Complex[] _fft = new Complex[FftSize];
    private readonly float[] _bands = new float[BandCount];
    private readonly float[] _peaks = new float[BandCount];
    private readonly float[] _ring = new float[FftSize];
    private int _ringFill;
    private int _sinceLastFft;
    private WasapiLoopbackCapture? _capture;
    private DateTime _lastSignal = DateTime.MinValue;
    private bool _active;
    private bool _disposed;
    private int _sampleRate = 48000;

    /// <summary>True while fresh audio has arrived recently.</summary>
    public bool HasSignal
    {
        get
        {
            lock (_gate)
            {
                return _active && DateTime.UtcNow - _lastSignal < TimeSpan.FromMilliseconds(400);
            }
        }
    }

    public AudioVisualizerService()
    {
        for (var i = 0; i < FftSize; i++)
        {
            _window[i] = (float)FastFourierTransform.HannWindow(i, FftSize);
        }

        for (var b = 0; b < BandCount; b++)
        {
            _peaks[b] = 0.02f;
        }
    }

    public void SetActive(bool active)
    {
        if (_disposed || active == _active)
        {
            return;
        }

        _active = active;
        if (active)
        {
            StartCapture();
        }
        else
        {
            StopCapture();
        }
    }

    /// <summary>Call when the default output device changes.</summary>
    public void Restart()
    {
        if (!_active || _disposed)
        {
            return;
        }

        StopCapture();
        StartCapture();
    }

    /// <summary>Copies the smoothed band levels (0..1) and returns bass energy (0..1).</summary>
    public float Read(float[] bands)
    {
        lock (_gate)
        {
            // Without fresh audio the levels fall away smoothly.
            var stale = DateTime.UtcNow - _lastSignal > TimeSpan.FromMilliseconds(150);
            for (var b = 0; b < BandCount; b++)
            {
                if (stale)
                {
                    _bands[b] *= 0.82f;
                }

                bands[b] = _bands[b];
            }

            return _bands[0];
        }
    }

    private void StartCapture()
    {
        try
        {
            var capture = new WasapiLoopbackCapture();
            _sampleRate = capture.WaveFormat.SampleRate;
            capture.DataAvailable += OnData;
            capture.RecordingStopped += (_, e) =>
            {
                if (e.Exception is not null)
                {
                    DebugLog.Write($"visualizer: capture stopped {e.Exception.Message}");
                }
            };
            capture.StartRecording();
            _capture = capture;
        }
        catch (Exception ex)
        {
            DebugLog.Write($"visualizer: start failed {ex.Message}");
            _capture = null;
        }
    }

    private void StopCapture()
    {
        var capture = _capture;
        _capture = null;
        if (capture is null)
        {
            return;
        }

        try
        {
            capture.DataAvailable -= OnData;
            capture.StopRecording();
            capture.Dispose();
        }
        catch
        {
            // Device may already be gone.
        }
    }

    private void OnData(object? sender, WaveInEventArgs e)
    {
        if (sender is not WasapiLoopbackCapture capture || e.BytesRecorded == 0)
        {
            return;
        }

        var format = capture.WaveFormat;
        var channels = Math.Max(1, format.Channels);
        var isFloat = format.Encoding == WaveFormatEncoding.IeeeFloat ||
                      (format.Encoding == WaveFormatEncoding.Extensible && format.BitsPerSample == 32);
        var bytesPerSample = format.BitsPerSample / 8;
        var frameBytes = bytesPerSample * channels;
        if (frameBytes == 0)
        {
            return;
        }

        for (var offset = 0; offset + frameBytes <= e.BytesRecorded; offset += frameBytes)
        {
            float mono = 0;
            for (var c = 0; c < channels; c++)
            {
                var at = offset + c * bytesPerSample;
                mono += isFloat
                    ? BitConverter.ToSingle(e.Buffer, at)
                    : bytesPerSample == 2 ? BitConverter.ToInt16(e.Buffer, at) / 32768f : 0f;
            }

            Push(mono / channels);
        }
    }

    private void Push(float sample)
    {
        // Sliding window: shift is cheap at this size, and we analyse every half-window (hop 512).
        if (_ringFill < FftSize)
        {
            _ring[_ringFill++] = sample;
        }
        else
        {
            Array.Copy(_ring, 1, _ring, 0, FftSize - 1);
            _ring[FftSize - 1] = sample;
        }

        if (_ringFill == FftSize && ++_sinceLastFft >= FftSize / 2)
        {
            _sinceLastFft = 0;
            Analyse();
        }
    }

    private void Analyse()
    {
        for (var i = 0; i < FftSize; i++)
        {
            _fft[i].X = _ring[i] * _window[i];
            _fft[i].Y = 0;
        }

        FastFourierTransform.FFT(true, FftExponent, _fft);

        var binHz = _sampleRate / (double)FftSize;
        Span<float> raw = stackalloc float[BandCount];
        for (var b = 0; b < BandCount; b++)
        {
            var from = Math.Max(1, (int)(BandEdges[b] / binHz));
            var to = Math.Min(FftSize / 2 - 1, (int)(BandEdges[b + 1] / binHz));
            double sum = 0;
            for (var k = from; k <= to; k++)
            {
                sum += Math.Sqrt(_fft[k].X * _fft[k].X + _fft[k].Y * _fft[k].Y);
            }

            raw[b] = (float)(sum / Math.Max(1, to - from + 1));
        }

        lock (_gate)
        {
            _lastSignal = DateTime.UtcNow;
            for (var b = 0; b < BandCount; b++)
            {
                // Adaptive gain: each band normalises against its own slowly-decaying peak.
                _peaks[b] = Math.Max(raw[b], _peaks[b] * 0.995f);
                _peaks[b] = Math.Max(_peaks[b], 0.0005f);
                var level = Math.Clamp(raw[b] / _peaks[b], 0f, 1f);
                level = MathF.Pow(level, 1.4f);

                // Fast attack, gentle release.
                _bands[b] = level > _bands[b]
                    ? _bands[b] + (level - _bands[b]) * 0.65f
                    : _bands[b] + (level - _bands[b]) * 0.22f;
            }
        }
    }

    public void Dispose()
    {
        _disposed = true;
        StopCapture();
    }
}

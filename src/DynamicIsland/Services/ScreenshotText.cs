using System.IO;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage;
using Windows.Storage.Streams;

namespace DynamicIsland.Services;

/// <summary>
/// Reads the text in a screenshot with the OCR built into Windows (the languages installed for
/// the user, English as a fallback). Runs on the device, nothing leaves it. Results are kept for
/// the last few screenshots so the peek and the Inbox don't read the same picture twice.
/// </summary>
public sealed class ScreenshotText
{
    private const int MaxCached = 10;

    private readonly object _gate = new();
    private readonly Dictionary<string, Task<string?>> _results = new(StringComparer.OrdinalIgnoreCase);
    private readonly LinkedList<string> _order = new();
    private OcrEngine? _engine;
    private bool _engineTried;

    public static ScreenshotText Shared { get; } = new();

    /// <summary>The text already read from this picture, or null when it isn't ready (or has none).</summary>
    public string? TryGet(string? path)
    {
        if (path is null)
        {
            return null;
        }

        lock (_gate)
        {
            return _results.TryGetValue(path, out var task) && task.IsCompletedSuccessfully ? task.Result : null;
        }
    }

    /// <summary>Reads the picture once; later calls for the same path share the first result.</summary>
    public Task<string?> ReadAsync(string path)
    {
        lock (_gate)
        {
            if (_results.TryGetValue(path, out var existing))
            {
                return existing;
            }

            var task = RecognizeAsync(path);
            _results[path] = task;
            _order.AddLast(path);
            while (_order.Count > MaxCached && _order.First is { } oldest)
            {
                _results.Remove(oldest.Value);
                _order.RemoveFirst();
            }

            return task;
        }
    }

    public static int CountWords(string text) =>
        text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    /// <summary>The first couple of lines, for a tooltip.</summary>
    public static string Preview(string text, int lines = 2)
    {
        var picked = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(lines + 1).ToList();
        var preview = string.Join("\n", picked.Take(lines));
        if (preview.Length > 140)
        {
            preview = preview[..140].TrimEnd() + "…";
        }

        return picked.Count > lines ? preview + "\n…" : preview;
    }

    private async Task<string?> RecognizeAsync(string path)
    {
        var engine = Engine();
        if (engine is null)
        {
            return null;
        }

        // The capture tool may still be writing the file when we hear about it.
        for (var attempt = 0; attempt < 4; attempt++)
        {
            try
            {
                using var bitmap = await LoadAsync(path, OcrEngine.MaxImageDimension);
                var result = await engine.RecognizeAsync(bitmap);
                var text = string.Join("\n", result.Lines.Select(line => line.Text)).Trim();
                DebugLog.Write($"ocr: {Path.GetFileName(path)} lines={result.Lines.Count} chars={text.Length}");
                return text.Length >= 3 ? text : null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException || ex.HResult == unchecked((int)0x80070020))
            {
                await Task.Delay(400);
            }
            catch (Exception ex)
            {
                DebugLog.Write($"ocr: failed {ex.Message}");
                return null;
            }
        }

        return null;
    }

    private OcrEngine? Engine()
    {
        lock (_gate)
        {
            if (!_engineTried)
            {
                _engineTried = true;
                try
                {
                    _engine = OcrEngine.TryCreateFromUserProfileLanguages()
                              ?? OcrEngine.TryCreateFromLanguage(new Language("en-US"));
                }
                catch (Exception ex)
                {
                    DebugLog.Write($"ocr: no engine {ex.Message}");
                }

                if (_engine is null)
                {
                    DebugLog.Write("ocr: no recognizer installed for the user's languages");
                }
            }

            return _engine;
        }
    }

    private static async Task<SoftwareBitmap> LoadAsync(string path, uint maxDimension)
    {
        var file = await StorageFile.GetFileFromPathAsync(path);
        using IRandomAccessStream stream = await file.OpenAsync(FileAccessMode.Read);
        var decoder = await BitmapDecoder.CreateAsync(stream);

        var transform = new BitmapTransform();
        var longest = Math.Max(decoder.PixelWidth, decoder.PixelHeight);
        if (longest > maxDimension)
        {
            var scale = (double)maxDimension / longest;
            transform.ScaledWidth = (uint)Math.Max(1, decoder.PixelWidth * scale);
            transform.ScaledHeight = (uint)Math.Max(1, decoder.PixelHeight * scale);
            transform.InterpolationMode = BitmapInterpolationMode.Fant;
        }

        return await decoder.GetSoftwareBitmapAsync(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Premultiplied,
            transform,
            ExifOrientationMode.IgnoreExifOrientation,
            ColorManagementMode.DoNotColorManage);
    }
}

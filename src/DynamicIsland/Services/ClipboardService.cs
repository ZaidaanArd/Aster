using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DynamicIsland.Services;

public sealed class ClipItem
{
    public required Guid Id { get; init; }
    public string? Text { get; init; }
    public BitmapSource? Image { get; init; }
    public BitmapSource? Thumbnail { get; init; }
    public required DateTime CopiedAt { get; init; }
}

/// <summary>
/// Session-only clipboard history (last 10 text/image copies). Items live in memory only and are
/// never written to disk. Content that apps mark as private (password managers set
/// ExcludeClipboardContentFromMonitorProcessing / CanIncludeInClipboardHistory=0) is skipped.
/// Must be used from the UI (STA) thread; <see cref="OnClipboardUpdate"/> is driven by WM_CLIPBOARDUPDATE.
/// </summary>
public sealed class ClipboardService
{
    public const int MaxItems = 10;
    private const int MaxTextLength = 4000;

    private readonly SettingsService _settings;
    private readonly List<ClipItem> _items = new();
    private DateTime _suppressUntil = DateTime.MinValue;

    public event Action? Changed;

    /// <summary>Text the user just copied (not private, not Aster's own copy), for the smart clipboard.</summary>
    public event Action<string>? TextCopied;

    public IReadOnlyList<ClipItem> Items => _items;

    public ClipboardService(SettingsService settings)
    {
        _settings = settings;
    }

    public void OnClipboardUpdate()
    {
        var record = _settings.Current.ClipboardHistory;
        var smart = _settings.Current.SmartClipboard;
        if ((!record && !smart) || DateTime.UtcNow < _suppressUntil)
        {
            return;
        }

        try
        {
            var data = Clipboard.GetDataObject();
            if (data is null || IsPrivate(data))
            {
                return;
            }

            ClipItem? item = null;
            if (data.GetDataPresent(DataFormats.UnicodeText))
            {
                var text = (data.GetData(DataFormats.UnicodeText) as string)?.Trim();
                if (!string.IsNullOrEmpty(text) && smart)
                {
                    TextCopied?.Invoke(text);
                }

                if (!string.IsNullOrEmpty(text) && record)
                {
                    if (text.Length > MaxTextLength)
                    {
                        text = text[..MaxTextLength];
                    }

                    item = new ClipItem { Id = Guid.NewGuid(), Text = text, CopiedAt = DateTime.Now };
                }
            }
            else if (record && Clipboard.ContainsImage())
            {
                var image = Clipboard.GetImage();
                if (image is not null)
                {
                    image.Freeze();
                    item = new ClipItem
                    {
                        Id = Guid.NewGuid(),
                        Image = image,
                        Thumbnail = MakeThumbnail(image),
                        CopiedAt = DateTime.Now
                    };
                }
            }

            if (item is null)
            {
                return;
            }

            // Re-copying something already in the list moves it to the top.
            if (item.Text is not null)
            {
                _items.RemoveAll(i => i.Text == item.Text);
            }

            _items.Insert(0, item);
            if (_items.Count > MaxItems)
            {
                _items.RemoveRange(MaxItems, _items.Count - MaxItems);
            }

            Changed?.Invoke();
        }
        catch (Exception ex)
        {
            // Another app may be holding the clipboard open; the next update will catch up.
            DebugLog.Write($"clipboard: read failed {ex.Message}");
        }
    }

    /// <summary>Puts an item back on the clipboard without re-recording it.</summary>
    public bool CopyBack(ClipItem item)
    {
        try
        {
            _suppressUntil = DateTime.UtcNow.AddMilliseconds(600);
            if (item.Text is not null)
            {
                Clipboard.SetText(item.Text);
            }
            else if (item.Image is not null)
            {
                Clipboard.SetImage(item.Image);
            }

            _items.Remove(item);
            _items.Insert(0, item);
            Changed?.Invoke();
            return true;
        }
        catch (Exception ex)
        {
            DebugLog.Write($"clipboard: copy back failed {ex.Message}");
            return false;
        }
    }

    /// <summary>Puts text on the clipboard for the user (a smart-clipboard answer) without reacting to it.</summary>
    public bool CopyText(string text)
    {
        try
        {
            _suppressUntil = DateTime.UtcNow.AddMilliseconds(600);
            Clipboard.SetText(text);
            return true;
        }
        catch (Exception ex)
        {
            DebugLog.Write($"clipboard: copy text failed {ex.Message}");
            return false;
        }
    }

    public void Remove(ClipItem item)
    {
        if (_items.Remove(item))
        {
            Changed?.Invoke();
        }
    }

    public void Clear()
    {
        if (_items.Count == 0)
        {
            return;
        }

        _items.Clear();
        Changed?.Invoke();
    }

    private static bool IsPrivate(IDataObject data)
    {
        if (data.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing"))
        {
            return true;
        }

        try
        {
            if (data.GetDataPresent("CanIncludeInClipboardHistory") &&
                data.GetData("CanIncludeInClipboardHistory") is MemoryStream stream &&
                stream.Length >= 4)
            {
                var bytes = stream.ToArray();
                return BitConverter.ToInt32(bytes, 0) == 0;
            }
        }
        catch
        {
            // Treat unreadable markers as non-private text; the explicit exclude flag is checked above.
        }

        return false;
    }

    private static BitmapSource MakeThumbnail(BitmapSource image)
    {
        var scale = Math.Min(1.0, 64.0 / Math.Max(image.PixelWidth, image.PixelHeight));
        if (scale >= 1.0)
        {
            return image;
        }

        var thumb = new TransformedBitmap(image, new ScaleTransform(scale, scale));
        thumb.Freeze();
        return thumb;
    }
}

using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>
/// Browser downloads as a live activity: "↓ setup.exe · 34 MB" in the pill (or a spinning ring in
/// the bubble) while it comes in, then a peek with the file when it lands. Clicking shows the file
/// in its folder rather than running it: a stray click on a fresh installer shouldn't start it.
/// </summary>
public partial class IslandView
{
    private const double DownloadShowAfterSeconds = 1.5;
    private static readonly Brush DownloadBrush = CreateFrozen(Color.FromRgb(0x4F, 0xA3, 0xFF));

    private DownloadWatcher? _downloadWatcher;
    private IReadOnlyList<DownloadProgress> _downloads = Array.Empty<DownloadProgress>();
    private bool _downloadActivityWasActive;
    private RotateTransform? _bubbleSpin;

    /// <summary>The download the island shows: the oldest one that has been going a moment.</summary>
    private DownloadProgress? ShownDownload =>
        _downloads.FirstOrDefault(d => (DateTime.Now - d.StartedAt).TotalSeconds >= DownloadShowAfterSeconds);

    private void ApplyDownloadSettings()
    {
        if (_settings.Current.DownloadTracker)
        {
            if (_downloadWatcher is null)
            {
                _downloadWatcher = new DownloadWatcher();
                _downloadWatcher.Changed += () => Dispatcher.BeginInvoke(new Action(OnDownloadsChanged));
                _downloadWatcher.Finished += done => Dispatcher.BeginInvoke(new Action(() => OnDownloadFinished(done)));
                _downloadWatcher.Start();
            }

            return;
        }

        if (_downloadWatcher is not null)
        {
            _downloadWatcher.Dispose();
            _downloadWatcher = null;
            _downloads = Array.Empty<DownloadProgress>();
            OnDownloadsChanged();
        }
    }

    private void OnDownloadsChanged()
    {
        if (!_initialized)
        {
            return;
        }

        _downloads = _downloadWatcher?.Active ?? Array.Empty<DownloadProgress>();
        var active = ShownDownload is not null;
        if (active != _downloadActivityWasActive)
        {
            _downloadActivityWasActive = active;
            UpdateCompactVisual(animate: true);
            return;
        }

        if (!active)
        {
            return;
        }

        if (ResolveActivities().Primary == ActivityKind.Download)
        {
            SetClockText();
        }

        if (_bubbleWanted && _bubbleActivity == ActivityKind.Download)
        {
            UpdateBubbleContent();
        }
    }

    private void OnDownloadFinished(DownloadDone done)
    {
        if (!_initialized)
        {
            return;
        }

        _downloads = _downloadWatcher?.Active ?? Array.Empty<DownloadProgress>();
        EnqueueNotification(new IslandNotification(
            -1,
            "Aster.Download",
            done.Name,
            DownloadWatcher.FormatSize(done.Bytes),
            done.Path,
            DateTime.Now,
            NotificationKind.Download));
    }

    /// <summary>Pill text while a download runs.</summary>
    private string DownloadPillText(DownloadProgress download)
    {
        var name = MeetingActive || download.Name is null ? "Downloading" : ShortenFileName(download.Name, 22);
        var more = _downloads.Count > 1 ? $" +{_downloads.Count - 1}" : string.Empty;
        return $"\u2193 {name}{more} \u00B7 {DownloadWatcher.FormatSize(download.Bytes)}";
    }

    /// <summary>"a-very-long-installer-name-x64.exe" → "a-very-long-ins…x64.exe".</summary>
    public static string ShortenFileName(string name, int max)
    {
        if (name.Length <= max)
        {
            return name;
        }

        var ext = Path.GetExtension(name);
        var keepTail = Math.Min(ext.Length + 3, max / 2);
        var head = Math.Max(1, max - keepTail - 1);
        return name[..head] + "\u2026" + name[^keepTail..];
    }

    private void SetDownloadBubble(DownloadProgress download)
    {
        BubbleRing.Stroke = DownloadBrush;
        BubbleGlyph.Text = "\uE896";
        BubbleGlyph.Foreground = DownloadBrush;
        BubbleGlyph.Visibility = Visibility.Visible;
        BubbleArt.Visibility = Visibility.Collapsed;
        var speed = download.BytesPerSecond > 0 ? $" \u00B7 {DownloadWatcher.FormatSize((long)download.BytesPerSecond)}/s" : string.Empty;
        ActivityBubble.ToolTip = MeetingActive || download.Name is null
            ? $"Downloading{speed}"
            : $"{download.Name}{Environment.NewLine}{DownloadWatcher.FormatSize(download.Bytes)}{speed}";
    }

    /// <summary>The size of a download isn't known, so its ring spins instead of filling.</summary>
    private void SetBubbleSpin(bool spin)
    {
        if (spin)
        {
            if (_bubbleSpin is null)
            {
                _bubbleSpin = new RotateTransform(0, BubbleSize / 2, BubbleSize / 2);
                BubbleRing.RenderTransform = _bubbleSpin;
                _bubbleSpin.BeginAnimation(
                    RotateTransform.AngleProperty,
                    new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(1300)) { RepeatBehavior = RepeatBehavior.Forever });
            }

            return;
        }

        if (_bubbleSpin is not null)
        {
            _bubbleSpin.BeginAnimation(RotateTransform.AngleProperty, null);
            _bubbleSpin = null;
            BubbleRing.RenderTransform = Transform.Identity;
        }
    }

    private void PopulateDownloadNotification(IslandNotification notification)
    {
        var hidden = MeetingActive;
        NotificationAppText.Text = "DOWNLOAD";
        NotificationTimeText.Text = "now";
        NotificationTitleText.Text = hidden ? "Download finished" : notification.Title;
        NotificationBodyText.Text = hidden
            ? "Click to show in folder"
            : $"{notification.Body} \u00B7 Click to show in folder";
        NotificationBodyText.Visibility = Visibility.Visible;
        NotificationAvatar.CornerRadius = new CornerRadius(11);
        var icon = !hidden && notification.ImagePath is { } path && File.Exists(path)
            ? AppIdentity.IconForExecutable(path)
            : null;
        NotificationAvatarImage.Source = icon;
        NotificationAvatarGlyph.Text = "\uE896";
        NotificationAvatarGlyph.Visibility = icon is null ? Visibility.Visible : Visibility.Collapsed;
        NotificationBadge.Visibility = Visibility.Collapsed;
        NotificationCard.ToolTip = "Click to show in folder \u00B7 Drag to share";
    }

    /// <summary>Opens the folder with the file selected.</summary>
    private static void RevealFile(string? path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true });
            }
            else if (!string.IsNullOrEmpty(path) && Path.GetDirectoryName(path) is { } folder && Directory.Exists(folder))
            {
                Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            DebugLog.Write($"downloads: reveal failed {ex.Message}");
        }
    }
}

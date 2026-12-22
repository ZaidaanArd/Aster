#if DEBUG
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>
/// Debug builds only: puts the island into states that are slow to reach for real (weather moods,
/// a full Inbox, Welcome back after a lock) so they can be looked at. Driven from the tray's
/// Debug menu or <see cref="DebugCommands"/>. Not compiled into Release.
/// </summary>
public partial class IslandView
{
    public void DebugMood(MascotMood? mood)
    {
        SetMoodOverride(mood);
        DebugShowIdleEyes();
    }

    /// <summary>Pretend nobody has touched the island for a few seconds, so the mascot shows.</summary>
    public void DebugShowIdleEyes(bool asleep = false)
    {
        if (_expanded)
        {
            SetExpanded(false);
        }

        _happyUntil = DateTime.MinValue;
        _lastActivity = DateTime.Now.AddSeconds(asleep ? -60 : -9);
        UpdateIdleVisual();
    }

    public void DebugFillInbox()
    {
        // Oldest first, as they would have arrived.
        foreach (var sample in DebugSamples(DateTime.Now).OrderBy(n => n.Arrival))
        {
            RecordNotificationHistory(sample);
        }
    }

    public void DebugOpenInbox(InboxFilter filter = InboxFilter.All) => OpenInbox(filter);

    public void DebugCloseInbox() => CloseInbox();

    public void DebugCollapse() => SetExpanded(false);

    public void DebugClearInbox()
    {
        _notificationHistory.Clear();
        if (InboxOpen)
        {
            _inboxView.Update(_notificationHistory, animate: true);
        }
    }

    /// <summary>A notification lands while the idle eyes are showing.</summary>
    public void DebugSurprise()
    {
        DebugShowIdleEyes();
        RunAfter(1200, () => EnqueueNotification(new IslandNotification(
            9001,
            "MSEdge",
            "Rina",
            "Udah sampai? Aku tunggu di depan ya",
            null,
            DateTime.Now)));
    }

    /// <summary>Locked 23 minutes ago, a few things came in, then unlocked.</summary>
    public void DebugWelcomeBack()
    {
        DebugShowIdleEyes(asleep: true);
        OnSessionLocked();
        _lockedAt = DateTime.Now.AddMinutes(-23);
        var arrived = DateTime.Now.AddMinutes(-9);
        foreach (var sample in DebugSamples(arrived).Take(5).OrderBy(n => n.Arrival))
        {
            EnqueueNotification(sample);
        }

        RunAfter(1500, OnSessionUnlocked);
    }

    public void DebugDropFace(bool gulp)
    {
        SetExpanded(true);
        SetMode(PanelMode.Shelf, animate: false);
        RunAfter(450, () => ShowDropOverlay(true));
        RunAfter(2200, () => HideDropOverlay(gulp ? DropExit.Gulp : DropExit.Refuse));
    }

    public void DebugSmartClipboard(string text) => OnSmartClipboardText(text);

    private IEnumerable<IslandNotification> DebugSamples(DateTime around)
    {
        var id = 9100;
        IslandNotification Make(string app, string title, string body, int minutesAgo, NotificationKind kind = NotificationKind.Windows, string? image = null) =>
            new(id++, app, title, body, image, around.AddMinutes(-minutesAgo), kind);

        yield return Make("MSEdge", "Rina", "Udah sampai? Aku tunggu di depan ya", 0);
        yield return Make("MSEdge", "Rina", "Jangan lupa bawa charger", 2);
        yield return Make("MSEdge", "Rina", "Oke, nanti kabarin", 4);
        yield return Make("Aster.Screenshot", "Screenshot captured", "Saved to Shelf", 1, NotificationKind.Screenshot, DebugImage(0));
        yield return Make("Aster.Timer", "Pasta", "Timer finished \u00B7 10 min", 3, NotificationKind.Timer);
        yield return Make("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", "Calculator", "Your result is ready", 6);
        yield return Make("Aster.Screenshot", "Screenshot captured", "Saved to Shelf", 8, NotificationKind.Screenshot, DebugImage(1));
        yield return Make("Aster.Prayer", "Maghrib", "18:02 \u00B7 time to pray", 12, NotificationKind.Prayer);
        yield return Make("windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel", "Windows Update", "Restart tonight to finish installing updates", 40);
    }

    /// <summary>A small gradient picture in %TEMP% standing in for a screenshot.</summary>
    private static string DebugImage(int index)
    {
        var path = Path.Combine(Path.GetTempPath(), $"aster-debug-shot-{index}.png");
        if (File.Exists(path))
        {
            return path;
        }

        var colors = index == 0
            ? (Color.FromRgb(0x3A, 0x6F, 0xF7), Color.FromRgb(0xF6, 0xA6, 0xC8))
            : (Color.FromRgb(0x1F, 0xB2, 0x8A), Color.FromRgb(0xFF, 0xD2, 0x6A));
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(new LinearGradientBrush(colors.Item1, colors.Item2, 30), null, new Rect(0, 0, 320, 200));
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF)), null, new Rect(24, 24, 180, 18), 6, 6);
            dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(0x88, 0xFF, 0xFF, 0xFF)), null, new Rect(24, 54, 260, 110), 10, 10);
        }

        var bitmap = new RenderTargetBitmap(320, 200, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
        return path;
    }
}
#endif

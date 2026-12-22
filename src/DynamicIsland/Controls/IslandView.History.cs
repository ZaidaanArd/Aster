using System.Windows;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>
/// Session-only notification history behind the header bell, shown as the island's own
/// "Inbox" mode: the island morphs into a notification center instead of a small popup.
/// </summary>
public partial class IslandView
{
    private const int MaxHistory = 30;
    private const double InboxWidth = 540;
    private const double InboxHeight = 312;

    private readonly List<IslandNotification> _notificationHistory = new();
    private NotificationCenterView _inboxView = null!;
    private PanelMode _modeBeforeInbox = PanelMode.Music;
    private DateTime _inboxSeenAt = DateTime.MinValue;

    private bool InboxOpen => _expanded && _mode == PanelMode.Inbox;

    private void InitializeInbox()
    {
        _inboxView = new NotificationCenterView();
        _inboxView.OpenRequested += OnInboxOpen;
        _inboxView.RemoveRequested += n =>
        {
            _notificationHistory.Remove(n);
            _inboxView.Update(_notificationHistory);
        };
        _inboxView.MuteRequested += MuteFromInbox;
        _inboxView.CopyRequested += CopyFromInbox;
        _inboxView.CopyScreenshotTextRequested += CopyScreenshotTextFromInbox;
        _inboxView.ClearRequested += () =>
        {
            _notificationHistory.Clear();
            _inboxView.Update(_notificationHistory, animate: true);
        };
        _inboxView.CloseRequested += CloseInbox;
        _inboxView.DragOutChanged += OnShelfDragOutChanged;
        InboxHost.Children.Add(_inboxView);
    }

    private void RecordNotificationHistory(IslandNotification notification)
    {
        _notificationHistory.Insert(0, notification);
        if (_notificationHistory.Count > MaxHistory)
        {
            _notificationHistory.RemoveRange(MaxHistory, _notificationHistory.Count - MaxHistory);
        }

        if (InboxOpen)
        {
            _inboxView.Update(_notificationHistory);
        }
        else
        {
            NotificationUnreadDot.Visibility = Visibility.Visible;
        }
    }

    private void OnNotificationHistoryClick(object sender, RoutedEventArgs e)
    {
        _lastActivity = DateTime.Now;
        if (_mode == PanelMode.Inbox)
        {
            CloseInbox();
            return;
        }

        OpenInbox();
    }

    /// <summary>Morph into the notification center; <paramref name="filter"/> picks the starting chip.</summary>
    private void OpenInbox(InboxFilter filter = InboxFilter.All)
    {
        _lastActivity = DateTime.Now;
        NotificationUnreadDot.Visibility = Visibility.Collapsed;
        if (_mode != PanelMode.Inbox)
        {
            _modeBeforeInbox = _mode;
        }

        _inboxView.PreviewAllowed = _settings.Current.NotificationPreview && !MeetingActive;
        _inboxView.ScreenshotTextAllowed = _settings.Current.ScreenshotText;
        _inboxView.Show(_notificationHistory, _inboxSeenAt, filter);

        if (_expanded)
        {
            SetMode(PanelMode.Inbox);
        }
        else
        {
            _expandModeOverride = PanelMode.Inbox;
            SetExpanded(true);
        }
    }

    private void CloseInbox()
    {
        if (_mode != PanelMode.Inbox)
        {
            return;
        }

        SetMode(_modeBeforeInbox == PanelMode.Inbox ? PanelMode.Music : _modeBeforeInbox);
    }

    /// <summary>Leaving the Inbox marks everything in it as seen.</summary>
    private void MarkInboxSeen() => _inboxSeenAt = DateTime.Now;

    private void OnInboxOpen(IslandNotification notification)
    {
        if (notification.Kind == NotificationKind.Screenshot)
        {
            OpenFile(notification.ImagePath);
        }
        else if (notification.Kind == NotificationKind.Download)
        {
            RevealFile(notification.ImagePath);
        }
        else if (notification.Kind == NotificationKind.Windows)
        {
            OpenNotificationApp(notification.AppId);
        }
    }

    private void MuteFromInbox(string appId)
    {
        if (string.IsNullOrWhiteSpace(appId) || IsOwnApp(appId))
        {
            return;
        }

        if (!IsMuted(appId))
        {
            _settings.Current.NotificationMutedApps.Add(appId);
            _settings.Save();
        }

        _notificationQueue.RemoveAll(n => string.Equals(n.AppId, appId, StringComparison.OrdinalIgnoreCase));
        ShowToast("\uE7ED", $"Muted {AppIdentity.FromAumid(appId).Name}", null, 2000);
    }

    private void CopyFromInbox(string text)
    {
        try
        {
            // Through the normal clipboard so it also lands in Shelf → Clipboard.
            IgnoreNextSmartClipboard();
            Clipboard.SetText(text);
            ShowToast("\uE8C8", "Copied to clipboard", null, 1400);
        }
        catch (Exception ex)
        {
            DebugLog.Write($"inbox: copy failed {ex.Message}");
        }
    }
}

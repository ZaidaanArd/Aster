using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>
/// "Copy text" on a screenshot: the picture is read in the background as soon as it lands, and
/// the peek grows a chip once there's text in it. The Inbox filmstrip offers the same.
/// </summary>
public partial class IslandView
{
    private bool ScreenshotTextOn => _settings.Current.ScreenshotText;

    private async void ReadScreenshotText(string path)
    {
        if (!ScreenshotTextOn)
        {
            return;
        }

        var text = await ScreenshotText.Shared.ReadAsync(path);
        if (text is not null &&
            _currentNotification is { Kind: NotificationKind.Screenshot } current &&
            string.Equals(current.ImagePath, path, StringComparison.OrdinalIgnoreCase))
        {
            ShowNotificationAction(text, animate: true);
        }
    }

    /// <summary>Called for every peek; only a screenshot with text read from it gets the chip.</summary>
    private void UpdateNotificationAction(IslandNotification notification)
    {
        var text = notification.Kind == NotificationKind.Screenshot && ScreenshotTextOn
            ? ScreenshotText.Shared.TryGet(notification.ImagePath)
            : null;
        if (text is null)
        {
            NotificationActionButton.Visibility = Visibility.Collapsed;
            return;
        }

        ShowNotificationAction(text, animate: false);
    }

    private void ShowNotificationAction(string text, bool animate)
    {
        NotificationActionGlyph.Text = "\uE8C8";
        NotificationActionText.Text = "Copy text";
        NotificationActionButton.ToolTip = ScreenshotText.Preview(text);
        NotificationActionButton.Tag = text;
        NotificationActionButton.IsEnabled = true;
        NotificationActionButton.Visibility = Visibility.Visible;
        if (animate)
        {
            NotificationActionButton.BeginAnimation(
                OpacityProperty,
                new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
        }
    }

    private void OnNotificationActionClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        _lastActivity = DateTime.Now;
        if (NotificationActionButton.Tag is not string text)
        {
            return;
        }

        IgnoreNextSmartClipboard();
        if (_clipboard?.CopyText(text) != true)
        {
            return;
        }

        var words = ScreenshotText.CountWords(text);
        NotificationActionGlyph.Text = "\uE73E";
        NotificationActionText.Text = words == 1 ? "Copied 1 word" : $"Copied {words} words";
        NotificationActionButton.IsEnabled = false;
        NotificationActionButton.Opacity = 1;

        var shown = _currentNotification;
        _notificationTimer.Stop();
        RunAfter(1100, () =>
        {
            if (ReferenceEquals(_currentNotification, shown))
            {
                DismissCurrentNotification();
            }
        });
    }

    /// <summary>The Inbox asked for the text in one of its screenshots.</summary>
    private async void CopyScreenshotTextFromInbox(string path)
    {
        var text = await ScreenshotText.Shared.ReadAsync(path);
        if (text is null)
        {
            ShowToast("\uE8C8", "No text found in this screenshot", null, 1600);
            return;
        }

        IgnoreNextSmartClipboard();
        if (_clipboard?.CopyText(text) == true)
        {
            var words = ScreenshotText.CountWords(text);
            ShowToast("\uE73E", words == 1 ? "Copied 1 word" : $"Copied {words} words", null, 1600);
        }
    }

    private bool PressedNotificationAction(MouseButtonEventArgs e) =>
        e.OriginalSource is DependencyObject source && IsWithin(source, NotificationActionButton);

    private static bool IsWithin(DependencyObject? node, DependencyObject container)
    {
        while (node is not null)
        {
            if (ReferenceEquals(node, container))
            {
                return true;
            }

            node = node is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(node)
                : LogicalTreeHelper.GetParent(node);
        }

        return false;
    }
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>
/// Meeting mode (auto when another app uses the camera/mic): message previews hidden, screenshot
/// peeks and chatty toasts held back. Plus "share this song" copy actions.
/// </summary>
public partial class IslandView
{
    private bool _meetingWasActive;

    private bool MeetingActive =>
        _settings.Current.MeetingMode && (_privacyUsage.CameraInUse || _privacyUsage.MicInUse);

    private void UpdateMeetingVisual()
    {
        MeetingGlyph.Visibility = MeetingActive ? Visibility.Visible : Visibility.Collapsed;
        MeetingGlyph.ToolTip = "Meeting mode: notification text hidden while " +
                               (_privacyUsage.CameraInUse ? "your camera" : "your microphone") + " is in use";
    }

    // ───────────────────────── Share ─────────────────────────

    private void OnShareClick(object sender, RoutedEventArgs e)
    {
        _lastActivity = DateTime.Now;
        if (_activePicker == PickerKind.Share)
        {
            CloseQuickPicker();
            return;
        }

        OpenQuickPicker(PickerKind.Share);
    }

    private void RenderSharePicker()
    {
        var snapshot = _snapshot;
        QuickPickerEmpty.Text = "Nothing playing";
        QuickPickerEmpty.Visibility = snapshot is null ? Visibility.Visible : Visibility.Collapsed;
        if (snapshot is null)
        {
            return;
        }

        var label = string.IsNullOrWhiteSpace(snapshot.Artist) ? snapshot.Title : $"{snapshot.Title} – {snapshot.Artist}";
        var query = Uri.EscapeDataString(string.IsNullOrWhiteSpace(snapshot.Artist) ? snapshot.Title : $"{snapshot.Title} {snapshot.Artist}");

        QuickPickerList.Children.Add(CreateShareRow("", "Copy title & artist", label, label));
        QuickPickerList.Children.Add(CreateShareRow("", "Copy Spotify link", "open.spotify.com/search", $"https://open.spotify.com/search/{query}"));
        QuickPickerList.Children.Add(CreateShareRow("", "Copy YouTube Music link", "music.youtube.com/search", $"https://music.youtube.com/search?q={query}"));
    }

    private Button CreateShareRow(string glyph, string title, string detail, string text)
    {
        var icon = new TextBlock
        {
            Text = glyph,
            FontFamily = _glyphFont,
            FontSize = 12,
            Width = 20,
            Foreground = _accentBrush,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 9, 0)
        };
        var titleBlock = new TextBlock
        {
            Text = title,
            FontFamily = _uiFont,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("TextPrimary")
        };
        var detailBlock = new TextBlock
        {
            Text = detail,
            FontFamily = _uiFont,
            FontSize = 9.5,
            Foreground = (Brush)FindResource("TextTertiary"),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(titleBlock);
        stack.Children.Add(detailBlock);

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(icon);
        row.Children.Add(stack);

        var button = new Button
        {
            Style = (Style)FindResource("PickerItemButton"),
            Background = Brushes.Transparent,
            Margin = new Thickness(0, 0, 0, 3),
            Content = row
        };
        button.Click += (_, e) =>
        {
            e.Handled = true;
            try
            {
                // Goes through the normal clipboard, so it also lands in Shelf → Clipboard.
                IgnoreNextSmartClipboard();
                Clipboard.SetText(text);
                CloseQuickPicker();
                ShowToast("", "Copied to clipboard", null, 1500);
            }
            catch (Exception ex)
            {
                DebugLog.Write($"share: copy failed {ex.Message}");
            }
        };
        return button;
    }
}

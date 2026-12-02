using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>Session-only list of recent notifications (and screenshots) behind the header bell.</summary>
public partial class IslandView
{
    private const int MaxHistory = 30;
    private readonly List<IslandNotification> _notificationHistory = new();

    private void RecordNotificationHistory(IslandNotification notification)
    {
        _notificationHistory.Insert(0, notification);
        if (_notificationHistory.Count > MaxHistory)
        {
            _notificationHistory.RemoveRange(MaxHistory, _notificationHistory.Count - MaxHistory);
        }

        if (_activePicker == PickerKind.NotificationHistory)
        {
            RenderQuickPicker();
        }
        else
        {
            NotificationUnreadDot.Visibility = Visibility.Visible;
        }
    }

    private void OnNotificationHistoryClick(object sender, RoutedEventArgs e)
    {
        _lastActivity = DateTime.Now;
        if (_activePicker == PickerKind.NotificationHistory)
        {
            CloseQuickPicker();
            return;
        }

        NotificationUnreadDot.Visibility = Visibility.Collapsed;
        OpenQuickPicker(PickerKind.NotificationHistory);
    }

    private void RenderNotificationHistory()
    {
        QuickPickerEmpty.Text = "No notifications yet this session";
        QuickPickerEmpty.Visibility = _notificationHistory.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        foreach (var notification in _notificationHistory)
        {
            QuickPickerList.Children.Add(CreateHistoryRow(notification));
        }

        if (_notificationHistory.Count > 0)
        {
            var clear = new Button
            {
                Style = (Style)FindResource("PickerItemButton"),
                Background = Brushes.Transparent,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                Content = new TextBlock
                {
                    Text = "Clear history",
                    FontFamily = _uiFont,
                    FontSize = 10,
                    Foreground = (Brush)FindResource("TextTertiary")
                }
            };
            clear.Click += (_, e) =>
            {
                e.Handled = true;
                _notificationHistory.Clear();
                RenderQuickPicker();
            };
            QuickPickerList.Children.Add(clear);
        }
    }

    private Button CreateHistoryRow(IslandNotification notification)
    {
        var screenshot = notification.Kind == NotificationKind.Screenshot;
        var app = notification.Kind == NotificationKind.Windows ? AppIdentity.FromAumid(notification.AppId) : null;
        var preview = (_settings.Current.NotificationPreview && !MeetingActive) || screenshot;

        FrameworkElement icon;
        var image = screenshot ? LoadImage(notification.ImagePath) : app?.Icon;
        if (image is not null)
        {
            icon = new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(screenshot ? 5 : 6),
                ClipToBounds = true,
                Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill }
            };
        }
        else
        {
            icon = new TextBlock
            {
                Text = notification.Kind switch
                {
                    NotificationKind.Screenshot => "",
                    NotificationKind.Timer => "",
                    NotificationKind.Prayer => "",
                    _ => ""
                },
                FontFamily = _glyphFont,
                FontSize = 12,
                Width = 22,
                TextAlignment = TextAlignment.Center,
                Foreground = (Brush)FindResource("TextSecondary"),
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        icon.Margin = new Thickness(0, 0, 9, 0);
        icon.VerticalAlignment = VerticalAlignment.Center;

        var title = new TextBlock
        {
            Text = preview ? notification.Title : app?.Name ?? "Notification",
            FontFamily = _uiFont,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("TextPrimary"),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        var detail = new TextBlock
        {
            Text = (notification.Kind switch
                    {
                        NotificationKind.Screenshot => "Screenshot",
                        NotificationKind.Timer => "Timer",
                        NotificationKind.Prayer => "Prayer",
                        _ => app?.Name ?? string.Empty
                    }) +
                   (preview && !string.IsNullOrWhiteSpace(notification.Body) ? " · " + notification.Body : string.Empty),
            FontFamily = _uiFont,
            FontSize = 9.5,
            Foreground = (Brush)FindResource("TextTertiary"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 1, 0, 0)
        };
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(title);
        text.Children.Add(detail);

        var age = new TextBlock
        {
            Text = DescribeHistoryAge(notification.Arrival),
            FontFamily = _uiFont,
            FontSize = 9,
            Foreground = (Brush)FindResource("TextTertiary"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0)
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(text, 1);
        Grid.SetColumn(age, 2);
        grid.Children.Add(icon);
        grid.Children.Add(text);
        grid.Children.Add(age);

        var button = new Button
        {
            Style = (Style)FindResource("PickerItemButton"),
            Background = Brushes.Transparent,
            Margin = new Thickness(0, 0, 0, 3),
            Content = grid
        };
        button.Click += (_, e) =>
        {
            e.Handled = true;
            CloseQuickPicker();
            if (screenshot)
            {
                OpenFile(notification.ImagePath);
            }
            else if (notification.Kind == NotificationKind.Windows)
            {
                OpenNotificationApp(notification.AppId);
            }
        };
        return button;
    }

    private static string DescribeHistoryAge(DateTime arrival)
    {
        var age = DateTime.Now - arrival;
        if (age.TotalMinutes < 1)
        {
            return "now";
        }

        return age.TotalHours < 1 ? $"{(int)age.TotalMinutes}m" : arrival.ToString("HH:mm");
    }
}

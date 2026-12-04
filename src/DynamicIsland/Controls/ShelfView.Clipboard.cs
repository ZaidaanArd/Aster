using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>Clipboard history tab of the Shelf: recent copies, click to copy again.</summary>
public partial class ShelfView
{
    private static readonly Brush ActiveTabBrush = CreateFrozenBrush(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF));

    private ClipboardService? _clipboard;
    private bool _clipboardMode;
    private bool _clipboardEnabled = true;

    /// <summary>Short confirmation text for the island toast ("Copied").</summary>
    public event Action<string>? Notice;

    public void AttachClipboard(ClipboardService clipboard)
    {
        _clipboard = clipboard;
        clipboard.Changed += RenderClipboard;
        RenderClipboard();
    }

    public void SetClipboardEnabled(bool enabled)
    {
        _clipboardEnabled = enabled;
        RenderClipboard();
    }

    private void OnFilesModeClick(object sender, MouseButtonEventArgs e)
    {
        _clipboardMode = false;
        ApplyShelfMode();
        e.Handled = true;
    }

    private void OnClipboardModeClick(object sender, MouseButtonEventArgs e)
    {
        _clipboardMode = true;
        ApplyShelfMode();
        e.Handled = true;
    }

    private void OnClipboardClearClick(object sender, RoutedEventArgs e)
    {
        _clipboard?.Clear();
        e.Handled = true;
    }

    private void ApplyShelfMode()
    {
        FilesModeTab.Background = _clipboardMode ? Brushes.Transparent : ActiveTabBrush;
        ClipboardModeTab.Background = _clipboardMode ? ActiveTabBrush : Brushes.Transparent;
        Render();
        RenderClipboard();
    }

    private void RenderClipboard()
    {
        var items = _clipboard?.Items ?? Array.Empty<ClipItem>();
        ClipboardCount.Text = items.Count > 0 ? items.Count.ToString() : string.Empty;
        ClipboardList.Children.Clear();

        if (_clipboardMode)
        {
            for (var i = 0; i < items.Count; i++)
            {
                ClipboardList.Children.Add(CreateClipChip(items[i], i == items.Count - 1));
            }
        }

        var hasItems = items.Count > 0;
        ClipboardScroll.Visibility = _clipboardMode && hasItems ? Visibility.Visible : Visibility.Collapsed;
        ClipboardEmpty.Visibility = _clipboardMode && !hasItems ? Visibility.Visible : Visibility.Collapsed;
        ClipboardClearButton.Visibility = _clipboardMode && hasItems ? Visibility.Visible : Visibility.Collapsed;
        (ClipboardEmptyTitle.Text, ClipboardEmptyText.Text) = _clipboardEnabled
            ? ("Nothing copied yet", "Text and images you copy show up here. Kept in memory only.")
            : ("Clipboard history is off", "Turn it on in Settings → General → Shelf.");
    }

    private Border CreateClipChip(ClipItem item, bool isLast)
    {
        FrameworkElement preview;
        if (item.Thumbnail is not null)
        {
            preview = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(8),
                BorderBrush = CreateFrozenBrush(Color.FromArgb(0x2E, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(1),
                VerticalAlignment = VerticalAlignment.Center,
                Background = new ImageBrush(item.Thumbnail) { Stretch = Stretch.UniformToFill }
            };
        }
        else
        {
            preview = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(8),
                Background = CreateFrozenBrush(Color.FromArgb(0x1A, 0x7C, 0x9C, 0xFF)),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "",
                    FontFamily = _glyphFont,
                    FontSize = 11,
                    Foreground = CreateFrozenBrush(Color.FromRgb(0x9C, 0xB4, 0xFF)),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
        }

        var title = new TextBlock
        {
            Text = item.Text is not null ? SingleLine(item.Text) : $"Image · {item.Image?.PixelWidth}×{item.Image?.PixelHeight}",
            FontFamily = _uiFont,
            FontSize = 11,
            FontWeight = FontWeights.Medium,
            Foreground = (Brush)FindResource("TextPrimary"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };

        var meta = new TextBlock
        {
            Text = DescribeAge(item.CopiedAt) + (item.Text is not null && item.Text.Length > 60 ? $" · {item.Text.Length} chars" : string.Empty),
            FontFamily = _uiFont,
            FontSize = 8.5,
            Foreground = MutedBrush,
            Margin = new Thickness(0, 1.5, 0, 0)
        };

        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
        text.Children.Add(title);
        text.Children.Add(meta);

        var remove = new Button
        {
            Style = (Style)FindResource("MiniIconButton"),
            Width = 22,
            Height = 22,
            ToolTip = "Remove",
            Opacity = 0.45,
            VerticalAlignment = VerticalAlignment.Center,
            Content = new TextBlock
            {
                Text = "×",
                FontFamily = _uiFont,
                FontSize = 12,
                Margin = new Thickness(0, -1, 0, 0)
            }
        };
        remove.Click += (_, e) =>
        {
            _clipboard?.Remove(item);
            e.Handled = true;
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(9) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(text, 2);
        Grid.SetColumn(remove, 3);
        grid.Children.Add(preview);
        grid.Children.Add(text);
        grid.Children.Add(remove);

        var card = new Border
        {
            Style = (Style)FindResource("ShelfChipCard"),
            Padding = new Thickness(8, 6, 6, 6),
            Margin = isLast ? new Thickness(0) : new Thickness(0, 0, 0, 6),
            Cursor = Cursors.Hand,
            ToolTip = item.Text is not null ? Preview(item.Text) + "\n\nClick to copy again" : "Click to copy again",
            Child = grid
        };
        card.MouseEnter += (_, _) => remove.Opacity = 1;
        card.MouseLeave += (_, _) => remove.Opacity = 0.45;
        card.MouseLeftButtonUp += (_, e) =>
        {
            if (IsInsideButton(e.OriginalSource as DependencyObject, card))
            {
                return;
            }

            if (_clipboard?.CopyBack(item) == true)
            {
                Notice?.Invoke("Copied to clipboard");
            }

            e.Handled = true;
        };

        return card;
    }

    private static string SingleLine(string text) =>
        string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string Preview(string text) => text.Length > 300 ? text[..300] + "…" : text;

    private static string DescribeAge(DateTime time)
    {
        var age = DateTime.Now - time;
        if (age.TotalSeconds < 50)
        {
            return "just now";
        }

        return age.TotalMinutes < 60 ? $"{(int)age.TotalMinutes}m ago" : time.ToString("HH:mm");
    }
}

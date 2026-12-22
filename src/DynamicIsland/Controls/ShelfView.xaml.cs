using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DynamicIsland.Services;
using Microsoft.Win32;

namespace DynamicIsland.Controls;

public readonly record struct ShelfAddResult(int Added, int Rejected, bool Full);

public partial class ShelfView : UserControl
{
    private const int MaxItems = 8;

    private static readonly Brush MissingBrush = CreateFrozenBrush(Color.FromRgb(0xFF, 0x6B, 0x63));
    private static readonly Brush MutedBrush = CreateFrozenBrush(Color.FromRgb(0x6E, 0x6E, 0x78));
    private static readonly Brush DropZoneRestBg = CreateFrozenBrush(Color.FromArgb(0x08, 0xFF, 0xFF, 0xFF));
    private static readonly Brush DropZoneHoverBg = CreateFrozenBrush(Color.FromArgb(0x13, 0xFF, 0xFF, 0xFF));
    private static readonly Brush DropZoneRestDash = CreateFrozenBrush(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF));
    private static readonly Brush DropZoneHoverDash = CreateFrozenBrush(Color.FromArgb(0x4D, 0xFF, 0xFF, 0xFF));
    private static readonly Brush DropIconRestBg = CreateFrozenBrush(Color.FromArgb(0x12, 0xFF, 0xFF, 0xFF));
    private static readonly Brush DropIconHoverBg = CreateFrozenBrush(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF));

    private readonly List<ShelfItem> _items = new();
    private readonly DispatcherTimer _existenceTimer;
    private readonly FontFamily _uiFont;
    private readonly FontFamily _glyphFont;

    private Point _dragStart;
    private ShelfItem? _dragItem;
    private FrameworkElement? _dragSource;

    public event Action? ItemsChanged;
    public event Action<bool>? DragOutChanged;

    public int Count => _items.Count;

    public ShelfView()
    {
        InitializeComponent();
        _uiFont = (FontFamily)FindResource("UiFont");
        _glyphFont = (FontFamily)FindResource("GlyphFont");

        _existenceTimer = new DispatcherTimer(DispatcherPriority.Background)
        {
            Interval = TimeSpan.FromSeconds(2)
        };
        _existenceTimer.Tick += (_, _) => RefreshExistence();

        IsVisibleChanged += OnVisibleChanged;
        Unloaded += OnUnloaded;

        Render();
        ApplyShelfMode();
    }

    public bool IsFull => _items.Count >= MaxItems;

    public ShelfAddResult AddPaths(IReadOnlyList<string> paths)
    {
        var added = 0;
        var rejected = 0;
        var full = false;

        foreach (var raw in paths)
        {
            if (_items.Count >= MaxItems)
            {
                full = true;
                rejected++;
                continue;
            }

            if (string.IsNullOrWhiteSpace(raw))
            {
                rejected++;
                continue;
            }

            string path;
            try
            {
                path = Path.GetFullPath(raw);
            }
            catch
            {
                rejected++;
                continue;
            }

            if (_items.Any(item => string.Equals(item.Path, path, StringComparison.OrdinalIgnoreCase)))
            {
                rejected++;
                continue;
            }

            var isDirectory = Directory.Exists(path);
            var exists = isDirectory || File.Exists(path);
            var name = GetName(path);

            _items.Add(new ShelfItem(path, name, isDirectory, exists));
            added++;
        }

        if (added > 0)
        {
            Render();
            ItemsChanged?.Invoke();
        }

        return new ShelfAddResult(added, rejected, full);
    }

    private void OnVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
        {
            RefreshExistence();
            _existenceTimer.Start();
        }
        else
        {
            _existenceTimer.Stop();
            _dragItem = null;
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _existenceTimer.Stop();
        _dragItem = null;
    }

    private void RefreshExistence()
    {
        var changed = false;

        foreach (var item in _items)
        {
            var isDirectory = Directory.Exists(item.Path);
            var exists = isDirectory || File.Exists(item.Path);
            if (item.Exists != exists)
            {
                item.Exists = exists;
                changed = true;
            }
        }

        if (changed)
        {
            Render();
            ItemsChanged?.Invoke();
        }
    }

    private void Render()
    {
        ShelfList.Children.Clear();

        for (var i = 0; i < _items.Count; i++)
        {
            ShelfList.Children.Add(CreateChip(_items[i], isLast: i == _items.Count - 1));
        }

        var hasItems = _items.Count > 0;
        var isFull = _items.Count >= MaxItems;
        ShelfScroll.Visibility = hasItems && !_clipboardMode ? Visibility.Visible : Visibility.Collapsed;
        EmptyState.Visibility = !hasItems && !_clipboardMode ? Visibility.Visible : Visibility.Collapsed;
        ShelfCount.Text = $"{_items.Count} / {MaxItems}";
        ClearButton.Visibility = hasItems ? Visibility.Visible : Visibility.Collapsed;
        BrowseTrigger.Cursor = isFull ? Cursors.Arrow : Cursors.Hand;
        BrowseTrigger.Opacity = isFull ? 0.5 : 1;
        BrowseTrigger.ToolTip = isFull
            ? "Shelf is full (8 / 8)"
            : "Drop files here or click to browse";
    }

    private Border CreateChip(ShelfItem item, bool isLast)
    {
        var badgeBackground = CreateFrozenBrush(Color.FromArgb(
            0x26,
            item.BadgeColor.R,
            item.BadgeColor.G,
            item.BadgeColor.B));
        var badgeForeground = CreateFrozenBrush(item.BadgeColor);

        Border badge;
        if (item.Exists && item.Thumbnail is not null)
        {
            badge = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(8),
                BorderBrush = CreateFrozenBrush(Color.FromArgb(0x2E, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(1),
                ClipToBounds = true,
                VerticalAlignment = VerticalAlignment.Center,
                Background = new ImageBrush(item.Thumbnail) { Stretch = Stretch.UniformToFill }
            };
        }
        else
        {
            badge = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(8),
                Background = badgeBackground,
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = item.BadgeText,
                    FontFamily = _uiFont,
                    FontSize = 8,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = badgeForeground,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
        }

        var name = new TextBlock
        {
            Text = item.Name,
            FontFamily = _uiFont,
            FontSize = 11,
            FontWeight = FontWeights.Medium,
            Foreground = (Brush)FindResource("TextPrimary"),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };

        var metaLabel = BuildMetaLabel(item);
        var meta = new TextBlock
        {
            Text = metaLabel,
            FontFamily = _uiFont,
            FontSize = 8.5,
            Foreground = item.Exists ? MutedBrush : MissingBrush,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 1.5, 0, 0)
        };

        var textStack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0)
        };
        textStack.Children.Add(name);
        textStack.Children.Add(meta);

        var reveal = new Button
        {
            Style = (Style)FindResource("MiniIconButton"),
            Width = 22,
            Height = 22,
            Margin = new Thickness(0, 0, 2, 0),
            ToolTip = "Reveal in Explorer",
            IsEnabled = item.Exists,
            Content = new TextBlock
            {
                Text = "\uE8DA",
                FontFamily = _glyphFont,
                FontSize = 10
            }
        };
        reveal.Click += (_, e) =>
        {
            RevealInExplorer(item);
            e.Handled = true;
        };

        var remove = new Button
        {
            Style = (Style)FindResource("MiniIconButton"),
            Width = 22,
            Height = 22,
            ToolTip = "Remove from shelf",
            Content = new TextBlock
            {
                Text = "\u00D7",
                FontFamily = _uiFont,
                FontSize = 12,
                Margin = new Thickness(0, -1, 0, 0)
            }
        };
        remove.Click += (_, e) =>
        {
            Remove(item);
            e.Handled = true;
        };

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Opacity = 0.45
        };
        actions.Children.Add(reveal);
        actions.Children.Add(remove);

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(9) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        Grid.SetColumn(badge, 0);
        Grid.SetColumn(textStack, 2);
        Grid.SetColumn(actions, 3);

        grid.Children.Add(badge);
        grid.Children.Add(textStack);
        grid.Children.Add(actions);

        var card = new Border
        {
            Style = (Style)FindResource("ShelfChipCard"),
            Padding = new Thickness(8, 6, 6, 6),
            Margin = isLast ? new Thickness(0) : new Thickness(0, 0, 0, 6),
            Tag = item,
            ToolTip = $"{item.Path}\nDrag out to copy \u00B7 Double-click to open",
            Cursor = item.Exists ? Cursors.Hand : Cursors.Arrow,
            Opacity = item.Exists ? 1 : 0.55,
            Child = grid
        };

        card.MouseEnter += (_, _) => actions.Opacity = 1;
        card.MouseLeave += (_, _) => actions.Opacity = 0.45;
        card.PreviewMouseLeftButtonDown += OnCardMouseDown;
        card.PreviewMouseMove += OnCardMouseMove;
        card.MouseLeftButtonDown += OnCardMouseLeftButtonDown;
        card.MouseRightButtonUp += OnCardMouseRightButtonUp;

        return card;
    }

    private static string BuildMetaLabel(ShelfItem item)
    {
        var size = GetSizeLabel(item);
        if (!item.Exists)
        {
            return size;
        }

        try
        {
            var parent = Path.GetFileName(Path.GetDirectoryName(item.Path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)));
            if (!string.IsNullOrWhiteSpace(parent))
            {
                return $"{size} \u00B7 {parent}";
            }
        }
        catch
        {
            // Ignore invalid parent paths.
        }

        return size;
    }

    private static void RevealInExplorer(ShelfItem item)
    {
        if (!item.Exists)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{item.Path}\"")
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            DebugLog.Write($"shelf reveal failed: {ex}");
        }
    }

    private void OnCardMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: ShelfItem item } card)
        {
            return;
        }

        if (!item.Exists || IsInsideButton(e.OriginalSource as DependencyObject, card))
        {
            return;
        }

        _dragStart = e.GetPosition(this);
        _dragItem = item;
        _dragSource = card;
    }

    private void OnCardMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed ||
            _dragItem is null ||
            _dragSource is null ||
            !ReferenceEquals(sender, _dragSource))
        {
            return;
        }

        if (sender is not FrameworkElement card ||
            IsInsideButton(e.OriginalSource as DependencyObject, card))
        {
            return;
        }

        var position = e.GetPosition(this);
        if (Math.Abs(position.X - _dragStart.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(position.Y - _dragStart.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        var item = _dragItem;
        _dragItem = null;

        if (!item.Exists)
        {
            return;
        }

        var data = new DataObject(DataFormats.FileDrop, new[] { item.Path });

        DragOutChanged?.Invoke(true);
        try
        {
            DragDrop.DoDragDrop(card, data, DragDropEffects.Copy);
        }
        finally
        {
            DragOutChanged?.Invoke(false);
        }

        e.Handled = true;
    }

    private void OnCardMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 2)
        {
            return;
        }

        if (sender is not FrameworkElement { Tag: ShelfItem item } card)
        {
            return;
        }

        if (!item.Exists || IsInsideButton(e.OriginalSource as DependencyObject, card))
        {
            return;
        }

        _dragItem = null;

        try
        {
            Process.Start(new ProcessStartInfo(item.Path) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            DebugLog.Write($"shelf open failed: {ex}");
        }

        e.Handled = true;
    }

    private void OnCardMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: ShelfItem item } || !item.Exists)
        {
            return;
        }

        RevealInExplorer(item);
        e.Handled = true;
    }

    private void OnDropZoneMouseEnter(object sender, MouseEventArgs e)
    {
        if (_items.Count >= MaxItems)
        {
            return;
        }

        DropZoneBg.Background = DropZoneHoverBg;
        DropZoneDash.Stroke = DropZoneHoverDash;
        DropIconBadge.Background = DropIconHoverBg;
    }

    private void OnDropZoneMouseLeave(object sender, MouseEventArgs e)
    {
        DropZoneBg.Background = DropZoneRestBg;
        DropZoneDash.Stroke = DropZoneRestDash;
        DropIconBadge.Background = DropIconRestBg;
    }

    private void OnBrowseClick(object sender, MouseButtonEventArgs e)
    {
        if (_items.Count >= MaxItems)
        {
            return;
        }

        var dialog = new OpenFileDialog
        {
            Title = "Add files to Aster Shelf",
            Multiselect = true,
            CheckFileExists = true
        };

        DragOutChanged?.Invoke(true);
        try
        {
            if (dialog.ShowDialog() == true && dialog.FileNames.Length > 0)
            {
                AddPaths(dialog.FileNames);
            }
        }
        finally
        {
            DragOutChanged?.Invoke(false);
        }

        e.Handled = true;
    }

    private static bool IsInsideButton(DependencyObject? source, DependencyObject card)
    {
        while (source is not null && !ReferenceEquals(source, card))
        {
            if (source is Button)
            {
                return true;
            }

            source = VisualTreeHelper.GetParent(source);
        }

        return false;
    }

    private void Remove(ShelfItem item)
    {
        if (!_items.Remove(item))
        {
            return;
        }

        Render();
        ItemsChanged?.Invoke();
    }

    private void OnClearClick(object sender, RoutedEventArgs e)
    {
        if (_items.Count == 0)
        {
            return;
        }

        _items.Clear();
        Render();
        ItemsChanged?.Invoke();
    }

    private static string GetName(string path)
    {
        var trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var name = Path.GetFileName(trimmed);
        return string.IsNullOrWhiteSpace(name) ? path : name;
    }

    private static string GetSizeLabel(ShelfItem item)
    {
        if (item.IsDirectory)
        {
            return "Folder";
        }

        if (!item.Exists)
        {
            return "Missing";
        }

        try
        {
            var length = new FileInfo(item.Path).Length;
            if (length < 1024)
            {
                return $"{length} B";
            }

            if (length < 1024 * 1024)
            {
                return $"{length / 1024.0:0} KB";
            }

            if (length < 1024L * 1024 * 1024)
            {
                return $"{length / (1024.0 * 1024):0.0} MB";
            }

            return $"{length / (1024.0 * 1024 * 1024):0.0} GB";
        }
        catch
        {
            return "\u2014";
        }
    }

    private static (string Text, Color Color) GetBadge(string path, bool isDirectory)
    {
        if (isDirectory)
        {
            return ("DIR", Color.FromRgb(0xFF, 0xB8, 0x6B));
        }

        var extension = Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(extension))
        {
            return ("FILE", Color.FromRgb(0x94, 0x94, 0x9C));
        }

        var badge = extension.Length > 4 ? extension[..4] : extension;
        var color = extension switch
        {
            "PNG" or "JPG" or "JPEG" or "GIF" or "WEBP" or "BMP" or "SVG" or "HEIC" =>
                Color.FromRgb(0x7F, 0xB8, 0xFF),
            "PDF" =>
                Color.FromRgb(0xFF, 0x7A, 0x7A),
            "DOC" or "DOCX" or "TXT" or "MD" or "RTF" or "ODT" =>
                Color.FromRgb(0xE6, 0xE6, 0xEB),
            "XLS" or "XLSX" or "CSV" or "ODS" =>
                Color.FromRgb(0x6F, 0xE3, 0xA5),
            "PPT" or "PPTX" or "ODP" =>
                Color.FromRgb(0xFF, 0xB8, 0x6B),
            "ZIP" or "RAR" or "7Z" or "TAR" or "GZ" =>
                Color.FromRgb(0xFF, 0xD3, 0x6B),
            "MP3" or "WAV" or "FLAC" or "AAC" or "M4A" =>
                Color.FromRgb(0xC0, 0x8C, 0xFF),
            "MP4" or "MOV" or "MKV" or "AVI" or "WEBM" =>
                Color.FromRgb(0xFF, 0x8A, 0xB8),
            "CS" or "PS1" or "JS" or "TS" or "TSX" or "JSX" or "PY" or "HTML" or "CSS" or "SH" or "BAT" or "SQL" =>
                Color.FromRgb(0x67, 0xD8, 0xEF),
            "JSON" or "XAML" or "XML" or "YAML" or "YML" or "CSPROJ" or "SLN" or "TOML" or "INI" =>
                Color.FromRgb(0xB7, 0x94, 0xFF),
            _ => Color.FromRgb(0x94, 0x94, 0x9C)
        };

        return (badge, color);
    }

    private static Brush CreateFrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static BitmapImage? TryLoadThumbnail(string path, bool isDirectory, bool exists)
    {
        if (isDirectory || !exists)
        {
            return null;
        }

        var ext = Path.GetExtension(path).TrimStart('.').ToUpperInvariant();
        if (ext is not ("PNG" or "JPG" or "JPEG" or "BMP" or "GIF" or "WEBP" or "ICO"))
        {
            return null;
        }

        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length == 0 || info.Length > 25 * 1024 * 1024)
            {
                return null;
            }

            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 64;
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    private sealed class ShelfItem
    {
        public ShelfItem(string path, string name, bool isDirectory, bool exists)
        {
            Path = path;
            Name = name;
            IsDirectory = isDirectory;
            Exists = exists;
            (BadgeText, BadgeColor) = GetBadge(path, isDirectory);
            Thumbnail = TryLoadThumbnail(path, isDirectory, exists);
        }

        public string Path { get; }
        public string Name { get; }
        public bool IsDirectory { get; }
        public bool Exists { get; set; }
        public string BadgeText { get; }
        public Color BadgeColor { get; }
        public BitmapImage? Thumbnail { get; }
    }
}

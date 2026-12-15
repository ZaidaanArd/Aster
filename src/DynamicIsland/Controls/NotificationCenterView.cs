using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

public enum InboxFilter
{
    All,
    Messages,
    Screenshots,
    Reminders
}

/// <summary>
/// The island's notification center: this session's notifications as cards, stacked per app,
/// with screenshots as a filmstrip and timers/prayers as compact reminders. Built in code so the
/// cards can be laid out from whatever is in the history.
/// </summary>
public sealed class NotificationCenterView : UserControl
{
    private const int MaxThumbs = 7;

    private static readonly Brush CardBrush = Frozen(0x16, 0xFF, 0xFF, 0xFF);
    private static readonly Brush CardHoverBrush = Frozen(0x22, 0xFF, 0xFF, 0xFF);
    private static readonly Brush CardEdgeBrush = Frozen(0x1E, 0xFF, 0xFF, 0xFF);
    private static readonly Brush SheetNearBrush = Frozen(0x10, 0xFF, 0xFF, 0xFF);
    private static readonly Brush SheetFarBrush = Frozen(0x0A, 0xFF, 0xFF, 0xFF);
    private static readonly Brush ChipBrush = Frozen(0x2C, 0xFF, 0xFF, 0xFF);
    private static readonly Brush ChipHoverBrush = Frozen(0x14, 0xFF, 0xFF, 0xFF);
    private static readonly Brush ActionBrush = Frozen(0x26, 0xFF, 0xFF, 0xFF);
    private static readonly Brush ActionHoverBrush = Frozen(0x48, 0xFF, 0xFF, 0xFF);
    private static readonly Brush TileBrush = Frozen(0x14, 0xFF, 0xFF, 0xFF);
    private static readonly Brush BadgeRingBrush = Frozen(0xFF, 0x12, 0x12, 0x15);
    private static readonly Brush TimerBrush = Frozen(0xFF, 0xFF, 0xB3, 0x40);
    private static readonly Brush PrayerBrush = Frozen(0xFF, 0x7F, 0xD1, 0xAE);
    private static readonly Brush DownloadBrush = Frozen(0xFF, 0x4F, 0xA3, 0xFF);
    private static readonly Brush NewPillBrush = Frozen(0x33, 0x8F, 0xA8, 0xFF);

    private readonly FontFamily _uiFont;
    private readonly FontFamily _glyphFont;
    private readonly Brush _primary;
    private readonly Brush _secondary;
    private readonly Brush _tertiary;
    private readonly Brush _accent;

    private readonly TextBlock _countText;
    private readonly Border _countPill;
    private readonly StackPanel _chips;
    private readonly Border _clearButton;
    private readonly ScrollViewer _scroll;
    private readonly StackPanel _list;
    private readonly DispatcherTimer _ageTimer;
    private readonly List<(TextBlock Text, DateTime Arrival)> _ages = new();
    private readonly HashSet<string> _openStacks = new(StringComparer.OrdinalIgnoreCase);

    private IReadOnlyList<IslandNotification> _items = Array.Empty<IslandNotification>();
    private DateTime _newSince = DateTime.MinValue;
    private InboxFilter _filter = InboxFilter.All;
    private string? _justOpenedStack;
    private Point? _thumbPress;

    public NotificationCenterView()
    {
        _uiFont = (FontFamily)Application.Current.FindResource("UiFont");
        _glyphFont = (FontFamily)Application.Current.FindResource("GlyphFont");
        _primary = (Brush)Application.Current.FindResource("TextPrimary");
        _secondary = (Brush)Application.Current.FindResource("TextSecondary");
        _tertiary = (Brush)Application.Current.FindResource("TextTertiary");
        _accent = (Brush)Application.Current.FindResource("LyricsAccent");

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(28) });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        // ── Header: title + count, filter chips, clear, close ──
        var header = new Grid { Margin = new Thickness(2, 0, 0, 4) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var title = Text("Notifications", 13, _primary, FontWeights.SemiBold);
        title.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(title);

        _countText = Text("0", 9.5, _secondary, FontWeights.SemiBold);
        _countPill = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(6, 1, 6, 1),
            Margin = new Thickness(7, 1, 0, 0),
            Background = ChipHoverBrush,
            VerticalAlignment = VerticalAlignment.Center,
            Child = _countText
        };
        Grid.SetColumn(_countPill, 1);
        header.Children.Add(_countPill);

        _chips = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        foreach (var filter in Enum.GetValues<InboxFilter>())
        {
            _chips.Children.Add(CreateChip(filter));
        }

        Grid.SetColumn(_chips, 3);
        header.Children.Add(_chips);

        _clearButton = CreateTextButton("Clear", () => ClearRequested?.Invoke());
        _clearButton.Margin = new Thickness(8, 0, 2, 0);
        Grid.SetColumn(_clearButton, 4);
        header.Children.Add(_clearButton);

        var close = CreateRoundButton("\uE711", 22, 9, () => CloseRequested?.Invoke(), "Back");
        close.Margin = new Thickness(4, 0, 0, 0);
        Grid.SetColumn(close, 5);
        header.Children.Add(close);
        root.Children.Add(header);

        // ── Cards ──
        _list = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        _scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            CanContentScroll = false,
            Focusable = false,
            Content = _list
        };

        // Cards fade out at the bottom edge of the panel: there is more below. The mask sits on a
        // frame with a (transparent) background so it spans the whole area, not just the cards.
        var frame = new Border
        {
            Background = Brushes.Transparent,
            Child = _scroll,
            OpacityMask = new LinearGradientBrush(
                new GradientStopCollection
                {
                    new(Colors.Black, 0),
                    new(Colors.Black, 0.88),
                    new(Colors.Transparent, 1)
                },
                new Point(0, 0),
                new Point(0, 1))
        };
        Grid.SetRow(frame, 1);
        root.Children.Add(frame);

        Content = root;

        _ageTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _ageTimer.Tick += (_, _) => RefreshAges();
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible)
            {
                RefreshAges();
                _ageTimer.Start();
            }
            else
            {
                _ageTimer.Stop();
            }
        };
    }

    /// <summary>Show sender and text; off (setting, or a meeting) shows only the app name.</summary>
    public bool PreviewAllowed { get; set; } = true;

    public event Action<IslandNotification>? OpenRequested;
    public event Action<IslandNotification>? RemoveRequested;
    public event Action<string>? MuteRequested;
    public event Action<string>? CopyRequested;
    public event Action<string>? CopyScreenshotTextRequested;

    /// <summary>Thumbnails offer "Copy text" (Settings → Copy text from screenshots).</summary>
    public bool ScreenshotTextAllowed { get; set; } = true;
    public event Action? ClearRequested;
    public event Action? CloseRequested;

    /// <summary>A screenshot is being dragged out: the island should stay open until it lands.</summary>
    public event Action<bool>? DragOutChanged;

    /// <summary>Fresh open: everything that arrived after <paramref name="newSince"/> is listed as new.</summary>
    public void Show(IReadOnlyList<IslandNotification> items, DateTime newSince, InboxFilter filter = InboxFilter.All)
    {
        _items = items;
        _newSince = newSince;
        _filter = filter;
        _openStacks.Clear();
        Render(animate: true);
        _scroll.ScrollToTop();
    }

    /// <summary>The history changed while open (new arrival, removal): redraw without the entrance.</summary>
    public void Update(IReadOnlyList<IslandNotification> items, bool animate = false)
    {
        _items = items;
        Render(animate);
    }

    // ───────────────────────── Rendering ─────────────────────────

    private bool Matches(IslandNotification n) => _filter switch
    {
        InboxFilter.Messages => n.Kind == NotificationKind.Windows,
        InboxFilter.Screenshots => n.Kind == NotificationKind.Screenshot,
        InboxFilter.Reminders => n.Kind is NotificationKind.Timer or NotificationKind.Prayer,
        _ => true
    };

    private void Render(bool animate)
    {
        _ages.Clear();
        _list.Children.Clear();

        var shown = _items.Where(Matches).OrderByDescending(n => n.Arrival).ToList();
        var fresh = shown.Where(n => n.Arrival > _newSince).ToList();
        var earlier = shown.Where(n => n.Arrival <= _newSince).ToList();

        var newCount = _items.Count(n => n.Arrival > _newSince);
        _countText.Text = newCount > 0 ? $"{newCount} new" : _items.Count.ToString();
        _countText.Foreground = newCount > 0 ? _accent : _secondary;
        _countPill.Background = newCount > 0 ? NewPillBrush : ChipHoverBrush;
        _countPill.Visibility = _items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _clearButton.Visibility = _items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateChips();

        var blocks = new List<FrameworkElement>();
        if (shown.Count == 0)
        {
            blocks.Add(BuildEmpty());
        }
        else
        {
            if (fresh.Count > 0)
            {
                blocks.Add(SectionLabel("NEW", newDot: true));
                blocks.AddRange(BuildSection(fresh, "new"));
            }

            if (earlier.Count > 0)
            {
                blocks.Add(SectionLabel(fresh.Count > 0 ? "EARLIER" : "EARLIER THIS SESSION", newDot: false));
                blocks.AddRange(BuildSection(earlier, "earlier"));
            }
        }

        for (var i = 0; i < blocks.Count; i++)
        {
            _list.Children.Add(blocks[i]);
            if (animate)
            {
                Enter(blocks[i], i);
            }
        }

        _justOpenedStack = null;
    }

    private IEnumerable<FrameworkElement> BuildSection(List<IslandNotification> items, string section)
    {
        // Newest first; each app (and the screenshots, and the reminders) becomes one block,
        // placed where its newest item falls.
        var order = new List<string>();
        var groups = new Dictionary<string, List<IslandNotification>>(StringComparer.OrdinalIgnoreCase);
        foreach (var n in items)
        {
            var key = n.Kind switch
            {
                NotificationKind.Windows => "app:" + n.AppId,
                NotificationKind.Screenshot => "shots",
                NotificationKind.Download => "downloads",
                _ => "reminders"
            };
            if (!groups.TryGetValue(key, out var list))
            {
                groups[key] = list = new List<IslandNotification>();
                order.Add(key);
            }

            list.Add(n);
        }

        foreach (var key in order)
        {
            var group = groups[key];
            yield return key switch
            {
                "shots" => BuildFilmstrip(group),
                "reminders" or "downloads" => BuildReminders(group),
                _ => BuildAppGroup(group, section + ":" + key)
            };
        }
    }

    private FrameworkElement SectionLabel(string text, bool newDot)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(3, 4, 0, 5) };
        if (newDot)
        {
            row.Children.Add(new Ellipse
            {
                Width = 5,
                Height = 5,
                Fill = _accent,
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        row.Children.Add(Text(text, 9, newDot ? _accent : _secondary, FontWeights.SemiBold));
        return row;
    }

    // ───────────────────────── Message cards ─────────────────────────

    private FrameworkElement BuildAppGroup(List<IslandNotification> items, string stackKey)
    {
        var app = AppIdentity.FromAumid(items[0].AppId);
        if (items.Count == 1)
        {
            var single = BuildMessageCard(items[0], app, footer: null, () => OpenRequested?.Invoke(items[0]));
            single.Margin = new Thickness(0, 0, 0, 6);
            return single;
        }

        if (!_openStacks.Contains(stackKey))
        {
            return BuildStack(items, app, stackKey);
        }

        // Open stack: a small header, then every card, springing in one after another.
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 4) };
        var head = new Grid { Margin = new Thickness(3, 0, 0, 4) };
        head.Children.Add(Text($"{app.Name} \u00B7 {items.Count}", 9.5, _secondary, FontWeights.SemiBold));
        var less = CreateTextButton("Show less", () =>
        {
            _openStacks.Remove(stackKey);
            Render(animate: false);
        });
        less.HorizontalAlignment = HorizontalAlignment.Right;
        head.Children.Add(less);
        panel.Children.Add(head);

        var spring = _justOpenedStack == stackKey;
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var card = BuildMessageCard(item, app, footer: null, () => OpenRequested?.Invoke(item));
            card.Margin = new Thickness(0, 0, 0, 6);
            panel.Children.Add(card);
            if (spring)
            {
                SpringIn(card, i);
            }
        }

        return panel;
    }

    /// <summary>Newest card in front, the rest peeking out underneath as narrower sheets.</summary>
    private FrameworkElement BuildStack(List<IslandNotification> items, AppInfo app, string stackKey)
    {
        var depth = Math.Min(2, items.Count - 1);
        var more = items.Count - 1;

        var footer = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
        footer.Children.Add(Text($"+{more} more from {app.Name}", 9.5, _accent, FontWeights.SemiBold));
        footer.Children.Add(Glyph("\uE70D", 7.5, _accent, new Thickness(5, 1, 0, 0)));

        var front = BuildMessageCard(items[0], app, footer, () =>
        {
            _openStacks.Add(stackKey);
            _justOpenedStack = stackKey;
            Render(animate: false);
        });

        // The cards are glass, so the sheets can't hide behind the front card: they are drawn
        // only where they stick out, as strips under its bottom edge.
        var host = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
        host.Children.Add(front);
        for (var k = 1; k <= depth; k++)
        {
            host.Children.Add(new Border
            {
                Height = 5,
                Margin = new Thickness(10 * k, 0, 10 * k, 0),
                CornerRadius = new CornerRadius(0, 0, 8, 8),
                Background = k == 1 ? SheetNearBrush : SheetFarBrush,
                BorderBrush = CardEdgeBrush,
                BorderThickness = new Thickness(1, 0, 1, 1)
            });
        }

        return host;
    }

    private Border BuildMessageCard(IslandNotification item, AppInfo app, FrameworkElement? footer, Action onClick)
    {
        var preview = PreviewAllowed;

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var avatar = BuildAvatar(item, app, preview);
        avatar.VerticalAlignment = VerticalAlignment.Top;
        avatar.Margin = new Thickness(0, 1, 0, 0);
        grid.Children.Add(avatar);

        var text = new StackPanel();
        Grid.SetColumn(text, 1);

        var top = new Grid();
        var meta = new StackPanel { Orientation = Orientation.Horizontal };
        meta.Children.Add(Text(app.Name, 9.5, _secondary, FontWeights.SemiBold));
        meta.Children.Add(Text(" \u00B7 ", 9.5, _secondary));
        meta.Children.Add(Age(item.Arrival, 9.5));
        top.Children.Add(meta);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, -3, -3, -4),
            Opacity = 0,
            IsHitTestVisible = false
        };
        if (preview)
        {
            actions.Children.Add(CreateRoundButton("\uE8C8", 19, 8.5, () => CopyRequested?.Invoke(CopyTextFor(item)), "Copy text"));
        }

        actions.Children.Add(CreateRoundButton("\uE7ED", 19, 8.5, () => MuteRequested?.Invoke(item.AppId), $"Mute {app.Name}"));
        actions.Children.Add(CreateRoundButton("\uE711", 19, 7.5, () => RemoveRequested?.Invoke(item), "Dismiss"));
        top.Children.Add(actions);
        text.Children.Add(top);

        var titleText = preview ? item.Title : app.Name;
        if (!string.IsNullOrWhiteSpace(titleText))
        {
            var title = Text(titleText, 11.5, _primary, FontWeights.SemiBold);
            title.Margin = new Thickness(0, 2, 0, 0);
            text.Children.Add(title);
        }

        var bodyText = preview ? item.Body : "New notification";
        if (!string.IsNullOrWhiteSpace(bodyText))
        {
            var body = Text(bodyText, 10.5, _secondary);
            body.TextWrapping = TextWrapping.Wrap;
            body.LineHeight = 14;
            body.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            body.MaxHeight = 28;
            body.Margin = new Thickness(0, 1, 0, 0);
            text.Children.Add(body);
        }

        if (footer is not null)
        {
            text.Children.Add(footer);
        }

        grid.Children.Add(text);

        var card = Card(grid);
        card.MouseEnter += (_, _) => SetHover(card, actions, true);
        card.MouseLeave += (_, _) => SetHover(card, actions, false);
        card.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            onClick();
        };
        card.MouseRightButtonUp += (_, e) =>
        {
            e.Handled = true;
            MuteRequested?.Invoke(item.AppId);
        };
        card.ToolTip = footer is null ? $"Open {app.Name} \u00B7 Right-click to mute" : "Show all";
        return card;
    }

    private static string CopyTextFor(IslandNotification item) =>
        string.IsNullOrWhiteSpace(item.Body) ? item.Title : $"{item.Title}\n{item.Body}";

    private FrameworkElement BuildAvatar(IslandNotification item, AppInfo app, bool preview)
    {
        var size = 30.0;
        var host = new Grid { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Left };
        var sender = preview ? IslandView.LoadImage(item.ImagePath) : null;
        if (sender is not null)
        {
            host.Children.Add(new Ellipse
            {
                Width = size,
                Height = size,
                Fill = new ImageBrush(sender) { Stretch = Stretch.UniformToFill }
            });

            if (app.Icon is not null)
            {
                // App badge on the sender's picture, like the peek card.
                host.Children.Add(new Border
                {
                    Width = 15,
                    Height = 15,
                    CornerRadius = new CornerRadius(4.5),
                    BorderBrush = BadgeRingBrush,
                    BorderThickness = new Thickness(1.5),
                    Background = new ImageBrush(app.Icon) { Stretch = Stretch.Uniform },
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, -4, -3)
                });
            }

            return host;
        }

        var tile = new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(9),
            Background = TileBrush
        };
        tile.Child = app.Icon is not null
            ? new Image { Source = app.Icon, Width = 20, Height = 20, Stretch = Stretch.Uniform }
            : Glyph("\uEA8F", 12, _secondary, new Thickness(0));
        host.Children.Add(tile);
        return host;
    }

    // ───────────────────────── Screenshots ─────────────────────────

    private FrameworkElement BuildFilmstrip(List<IslandNotification> shots)
    {
        var panel = new StackPanel();
        var top = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 7) };
        top.Children.Add(Glyph("\uE722", 10, _secondary, new Thickness(0, 0, 6, 0)));
        top.Children.Add(Text(shots.Count == 1 ? "Screenshot" : $"{shots.Count} screenshots", 9.5, _secondary, FontWeights.SemiBold));
        top.Children.Add(Text(" \u00B7 ", 9.5, _secondary));
        top.Children.Add(Age(shots[0].Arrival, 9.5));
        var hint = Text("  \u00B7  click to open, drag to share", 9.5, _secondary);
        hint.Opacity = 0.75;
        top.Children.Add(hint);
        panel.Children.Add(top);

        var strip = new StackPanel { Orientation = Orientation.Horizontal };
        var visible = shots.Count > MaxThumbs ? MaxThumbs - 1 : shots.Count;
        for (var i = 0; i < visible; i++)
        {
            strip.Children.Add(BuildThumb(shots[i]));
        }

        if (shots.Count > visible)
        {
            var rest = new Border
            {
                Width = 56,
                Height = 36,
                CornerRadius = new CornerRadius(7),
                Background = TileBrush,
                Child = new TextBlock
                {
                    Text = $"+{shots.Count - visible}",
                    FontFamily = _uiFont,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = _secondary,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            strip.Children.Add(rest);
        }

        panel.Children.Add(strip);
        var card = Card(panel);
        card.Cursor = Cursors.Arrow;
        card.Margin = new Thickness(0, 0, 0, 6);
        return card;
    }

    private FrameworkElement BuildThumb(IslandNotification shot)
    {
        var image = LoadThumb(shot.ImagePath);
        var frame = new Border
        {
            Width = 56,
            Height = 36,
            CornerRadius = new CornerRadius(7),
            BorderBrush = CardEdgeBrush,
            BorderThickness = new Thickness(1),
            Background = image is null ? TileBrush : new ImageBrush(image) { Stretch = Stretch.UniformToFill },
            Cursor = Cursors.Hand,
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = new ScaleTransform(1, 1),
            ToolTip = System.IO.Path.GetFileName(shot.ImagePath)
        };
        if (image is null)
        {
            frame.Child = Glyph("\uE722", 12, _tertiary, new Thickness(0));
        }

        var remove = CreateRoundButton("\uE711", 15, 6.5, () => RemoveRequested?.Invoke(shot), "Dismiss");
        remove.HorizontalAlignment = HorizontalAlignment.Right;
        remove.VerticalAlignment = VerticalAlignment.Top;
        remove.Margin = new Thickness(0, -5, -5, 0);
        remove.Opacity = 0;
        remove.IsHitTestVisible = false;

        var host = new Grid { Margin = new Thickness(0, 0, 6, 0) };
        host.Children.Add(frame);
        host.Children.Add(remove);

        Border? copyText = null;
        if (ScreenshotTextAllowed && shot.ImagePath is string imagePath)
        {
            copyText = CreateRoundButton("\uE8D2", 15, 7, () => CopyScreenshotTextRequested?.Invoke(imagePath), "Copy text");
            copyText.HorizontalAlignment = HorizontalAlignment.Left;
            copyText.VerticalAlignment = VerticalAlignment.Bottom;
            copyText.Margin = new Thickness(3, 0, 0, 3);
            copyText.Opacity = 0;
            copyText.IsHitTestVisible = false;
            host.Children.Add(copyText);
        }

        host.MouseEnter += (_, _) =>
        {
            frame.BorderBrush = _accent;
            AnimateScale((ScaleTransform)frame.RenderTransform, 1.06);
            remove.IsHitTestVisible = true;
            remove.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(120)));
            if (copyText is not null)
            {
                copyText.IsHitTestVisible = true;
                copyText.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(120)));
            }
        };
        host.MouseLeave += (_, _) =>
        {
            frame.BorderBrush = CardEdgeBrush;
            AnimateScale((ScaleTransform)frame.RenderTransform, 1);
            remove.IsHitTestVisible = false;
            remove.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(120)));
            if (copyText is not null)
            {
                copyText.IsHitTestVisible = false;
                copyText.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(120)));
            }
        };

        frame.MouseLeftButtonDown += (_, e) => _thumbPress = e.GetPosition(frame);
        frame.MouseLeftButtonUp += (_, e) =>
        {
            if (_thumbPress is null)
            {
                return;
            }

            _thumbPress = null;
            e.Handled = true;
            OpenRequested?.Invoke(shot);
        };
        frame.MouseMove += (_, e) =>
        {
            if (_thumbPress is not Point start || e.LeftButton != MouseButtonState.Pressed ||
                shot.ImagePath is not string path || !System.IO.File.Exists(path))
            {
                return;
            }

            var delta = e.GetPosition(frame) - start;
            if (Math.Abs(delta.X) < 6 && Math.Abs(delta.Y) < 6)
            {
                return;
            }

            _thumbPress = null;
            DragOutChanged?.Invoke(true);
            try
            {
                DragDrop.DoDragDrop(frame, new DataObject(DataFormats.FileDrop, new[] { path }), DragDropEffects.Copy);
            }
            catch (Exception ex)
            {
                DebugLog.Write($"inbox: drag failed {ex.Message}");
            }
            finally
            {
                DragOutChanged?.Invoke(false);
            }
        };
        return host;
    }

    private static ImageSource? LoadThumb(string? path)
    {
        if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path))
        {
            return null;
        }

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            image.DecodePixelWidth = 120;
            image.UriSource = new Uri(path, UriKind.Absolute);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }

    // ───────────────────────── Reminders ─────────────────────────

    private FrameworkElement BuildReminders(List<IslandNotification> reminders)
    {
        var panel = new StackPanel();
        for (var i = 0; i < reminders.Count; i++)
        {
            panel.Children.Add(BuildReminderRow(reminders[i], last: i == reminders.Count - 1));
        }

        var card = Card(panel);
        card.Cursor = Cursors.Arrow;
        card.Padding = new Thickness(10, 6, 8, 6);
        card.Margin = new Thickness(0, 0, 0, 6);
        return card;
    }

    private FrameworkElement BuildReminderRow(IslandNotification item, bool last)
    {
        var timer = item.Kind == NotificationKind.Timer;
        var download = item.Kind == NotificationKind.Download;
        var row = new Grid { Margin = new Thickness(0, 0, 0, last ? 0 : 4), Background = Brushes.Transparent };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        row.Children.Add(download
            ? Glyph("\uE896", 11, DownloadBrush, new Thickness(0))
            : Glyph(timer ? "\uE823" : "\uE708", 11, timer ? TimerBrush : PrayerBrush, new Thickness(0)));

        var line = new TextBlock
        {
            FontFamily = _uiFont,
            FontSize = 11,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        line.Inlines.Add(new System.Windows.Documents.Run(item.Title) { Foreground = _primary, FontWeight = FontWeights.SemiBold });
        if (!string.IsNullOrWhiteSpace(item.Body))
        {
            line.Inlines.Add(new System.Windows.Documents.Run("  " + item.Body) { Foreground = _secondary, FontSize = 10 });
        }

        Grid.SetColumn(line, 1);
        row.Children.Add(line);

        var right = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        var age = Age(item.Arrival, 9.5);
        age.HorizontalAlignment = HorizontalAlignment.Right;
        right.Children.Add(age);
        var remove = CreateRoundButton("\uE711", 17, 7, () => RemoveRequested?.Invoke(item), "Dismiss");
        remove.Opacity = 0;
        remove.IsHitTestVisible = false;
        right.Children.Add(remove);
        Grid.SetColumn(right, 2);
        row.Children.Add(right);

        if (download)
        {
            // Click shows the file in its folder; drag hands the file itself to another app.
            row.Cursor = Cursors.Hand;
            row.ToolTip = "Click to show in folder \u00B7 Drag to share";
            Point? press = null;
            row.MouseLeftButtonDown += (_, e) => press = e.GetPosition(row);
            row.MouseLeftButtonUp += (_, e) =>
            {
                if (press is null)
                {
                    return;
                }

                press = null;
                e.Handled = true;
                OpenRequested?.Invoke(item);
            };
            row.MouseMove += (_, e) =>
            {
                if (press is not Point start || e.LeftButton != MouseButtonState.Pressed ||
                    item.ImagePath is not string path || !System.IO.File.Exists(path))
                {
                    return;
                }

                var delta = e.GetPosition(row) - start;
                if (Math.Abs(delta.X) < 6 && Math.Abs(delta.Y) < 6)
                {
                    return;
                }

                press = null;
                DragOutChanged?.Invoke(true);
                try
                {
                    DragDrop.DoDragDrop(row, new DataObject(DataFormats.FileDrop, new[] { path }), DragDropEffects.Copy);
                }
                catch (Exception ex)
                {
                    DebugLog.Write($"inbox: drag failed {ex.Message}");
                }
                finally
                {
                    DragOutChanged?.Invoke(false);
                }
            };
        }

        row.MouseEnter += (_, _) =>
        {
            age.Opacity = 0;
            remove.Opacity = 1;
            remove.IsHitTestVisible = true;
        };
        row.MouseLeave += (_, _) =>
        {
            age.Opacity = 1;
            remove.Opacity = 0;
            remove.IsHitTestVisible = false;
        };
        return row;
    }

    // ───────────────────────── Empty state ─────────────────────────

    private FrameworkElement BuildEmpty()
    {
        var panel = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 38, 0, 0)
        };

        // The mascot, fast asleep: nothing needs you.
        var face = new Canvas { Width = 62, Height = 24, HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var data in new[] { "M 15,12 Q 20,17.5 25,12", "M 37,12 Q 42,17.5 47,12" })
        {
            face.Children.Add(new Path
            {
                Data = Geometry.Parse(data),
                Stroke = _primary,
                StrokeThickness = 2.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            });
        }

        var z = new TextBlock
        {
            Text = "z z",
            FontFamily = _uiFont,
            FontSize = 8,
            FontWeight = FontWeights.SemiBold,
            Foreground = _secondary,
            RenderTransform = new TranslateTransform()
        };
        Canvas.SetLeft(z, 50);
        Canvas.SetTop(z, -2);
        face.Children.Add(z);
        var drift = new DoubleAnimation(2, -3, TimeSpan.FromMilliseconds(1600))
        {
            AutoReverse = true,
            RepeatBehavior = new RepeatBehavior(4),
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        Timeline.SetDesiredFrameRate(drift, 24);
        z.RenderTransform.BeginAnimation(TranslateTransform.YProperty, drift);
        panel.Children.Add(face);

        var (title, hint) = _filter switch
        {
            InboxFilter.Messages => ("No messages", "Notifications from your apps gather here"),
            InboxFilter.Screenshots => ("No screenshots", "Press Win+Shift+S and they show up here"),
            InboxFilter.Reminders => ("No reminders", "Finished timers and prayer times land here"),
            _ => ("All caught up", "New notifications gather here while Aster runs")
        };
        var heading = Text(title, 12.5, _primary, FontWeights.SemiBold);
        heading.HorizontalAlignment = HorizontalAlignment.Center;
        heading.Margin = new Thickness(0, 10, 0, 0);
        panel.Children.Add(heading);
        var sub = Text(hint, 10, _secondary);
        sub.HorizontalAlignment = HorizontalAlignment.Center;
        sub.Margin = new Thickness(0, 3, 0, 0);
        panel.Children.Add(sub);
        return panel;
    }

    // ───────────────────────── Chips & buttons ─────────────────────────

    private Border CreateChip(InboxFilter filter)
    {
        var chip = new Border
        {
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(2, 0, 0, 0),
            Cursor = Cursors.Hand,
            Background = Brushes.Transparent,
            Tag = filter,
            Child = Text(filter.ToString(), 10, _secondary, FontWeights.Medium)
        };
        chip.MouseEnter += (_, _) =>
        {
            if (_filter != filter)
            {
                chip.Background = ChipHoverBrush;
            }
        };
        chip.MouseLeave += (_, _) => UpdateChips();
        chip.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            if (_filter == filter)
            {
                return;
            }

            _filter = filter;
            Render(animate: true);
            _scroll.ScrollToTop();
        };
        return chip;
    }

    private void UpdateChips()
    {
        foreach (Border chip in _chips.Children)
        {
            var active = chip.Tag is InboxFilter f && f == _filter;
            chip.Background = active ? ChipBrush : Brushes.Transparent;
            ((TextBlock)chip.Child).Foreground = active ? _primary : _secondary;
        }
    }

    private Border CreateTextButton(string label, Action onClick)
    {
        var text = Text(label, 10, _secondary, FontWeights.Medium);
        var button = new Border
        {
            Padding = new Thickness(5, 2, 5, 2),
            CornerRadius = new CornerRadius(8),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center,
            Child = text
        };
        button.MouseEnter += (_, _) => text.Foreground = _primary;
        button.MouseLeave += (_, _) => text.Foreground = _secondary;
        button.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            onClick();
        };
        return button;
    }

    private Border CreateRoundButton(string glyph, double size, double glyphSize, Action onClick, string tip)
    {
        var button = new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size / 2),
            Background = ActionBrush,
            Cursor = Cursors.Hand,
            Margin = new Thickness(3, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = tip,
            Child = Glyph(glyph, glyphSize, _primary, new Thickness(0))
        };
        button.MouseEnter += (_, _) => button.Background = ActionHoverBrush;
        button.MouseLeave += (_, _) => button.Background = ActionBrush;
        button.MouseLeftButtonDown += (_, e) => e.Handled = true;
        button.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            onClick();
        };
        return button;
    }

    // ───────────────────────── Helpers ─────────────────────────

    private static Border Card(UIElement content) => new()
    {
        CornerRadius = new CornerRadius(12),
        Background = CardBrush,
        BorderBrush = CardEdgeBrush,
        BorderThickness = new Thickness(1),
        Padding = new Thickness(10, 8, 10, 8),
        Cursor = Cursors.Hand,
        Child = content
    };

    private static void SetHover(Border card, FrameworkElement actions, bool hover)
    {
        card.Background = hover ? CardHoverBrush : CardBrush;
        actions.IsHitTestVisible = hover;
        actions.BeginAnimation(OpacityProperty, new DoubleAnimation(hover ? 1 : 0, TimeSpan.FromMilliseconds(hover ? 140 : 100)));
    }

    private TextBlock Text(string text, double size, Brush brush, FontWeight? weight = null) => new()
    {
        Text = text,
        FontFamily = _uiFont,
        FontSize = size,
        FontWeight = weight ?? FontWeights.Normal,
        Foreground = brush,
        TextTrimming = TextTrimming.CharacterEllipsis
    };

    private TextBlock Glyph(string glyph, double size, Brush brush, Thickness margin) => new()
    {
        Text = glyph,
        FontFamily = _glyphFont,
        FontSize = size,
        Foreground = brush,
        Margin = margin,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
    };

    private TextBlock Age(DateTime arrival, double size)
    {
        var text = Text(DescribeAge(arrival), size, _secondary);
        _ages.Add((text, arrival));
        return text;
    }

    private void RefreshAges()
    {
        foreach (var (text, arrival) in _ages)
        {
            text.Text = DescribeAge(arrival);
        }
    }

    public static string DescribeAge(DateTime arrival)
    {
        var age = DateTime.Now - arrival;
        if (age.TotalMinutes < 1)
        {
            return "now";
        }

        if (age.TotalHours < 1)
        {
            return $"{(int)age.TotalMinutes}m";
        }

        return age.TotalHours < 6 ? $"{(int)age.TotalHours}h" : arrival.ToString("HH:mm");
    }

    private static void Enter(FrameworkElement element, int index)
    {
        var shift = new TranslateTransform(0, 10);
        element.RenderTransform = shift;
        element.Opacity = 0;
        var begin = TimeSpan.FromMilliseconds(Math.Min(index, 10) * 30);
        element.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)) { BeginTime = begin });
        shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(380))
        {
            BeginTime = begin,
            EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.3 }
        });
    }

    /// <summary>Cards fanning out of an opened stack: each drops from behind the one above it.</summary>
    private static void SpringIn(FrameworkElement element, int index)
    {
        var shift = new TranslateTransform(0, index == 0 ? 0 : -14 * index);
        element.RenderTransform = shift;
        element.Opacity = index == 0 ? 1 : 0;
        var begin = TimeSpan.FromMilliseconds(index * 40);
        if (index > 0)
        {
            element.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)) { BeginTime = begin });
        }

        shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(460))
        {
            BeginTime = begin,
            EasingFunction = new ElasticEase { EasingMode = EasingMode.EaseOut, Oscillations = 1, Springiness = 6 }
        });
    }

    private static void AnimateScale(ScaleTransform scale, double to)
    {
        var animation = new DoubleAnimation(to, TimeSpan.FromMilliseconds(160))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }

    private static Brush Frozen(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}

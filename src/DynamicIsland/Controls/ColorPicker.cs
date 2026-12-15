using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using DynamicIsland.Interop;

namespace DynamicIsland.Controls;

/// <summary>
/// Pick any color on screen. The screen is frozen into a screenshot first, so hover effects and
/// tooltips stay still; one borderless window per monitor shows it with a magnifier under the
/// cursor. Click (or Enter) picks, Esc or right-click cancels, arrow keys move one pixel.
/// Nothing is saved: the screenshot lives in memory until the picker closes.
/// </summary>
public sealed class ColorPicker
{
    private const int LoupePixels = 11;
    private const double LoupeCell = 11;

    private readonly byte[] _pixels;
    private readonly int _stride;
    private readonly System.Drawing.Rectangle _virtual;
    private readonly BitmapSource _frozen;
    private readonly List<PickerWindow> _windows = new();
    private readonly TaskCompletionSource<Color?> _result = new();

    private ColorPicker(byte[] pixels, int stride, System.Drawing.Rectangle virtualScreen, BitmapSource frozen)
    {
        _pixels = pixels;
        _stride = stride;
        _virtual = virtualScreen;
        _frozen = frozen;
    }

    /// <summary>Freezes the screen, lets the user pick, and returns the color (null when cancelled).</summary>
    public static Task<Color?> PickAsync()
    {
        var virtualScreen = System.Windows.Forms.SystemInformation.VirtualScreen;
        if (virtualScreen.Width <= 0 || virtualScreen.Height <= 0)
        {
            return Task.FromResult<Color?>(null);
        }

        byte[] pixels;
        int stride;
        using (var bitmap = new System.Drawing.Bitmap(virtualScreen.Width, virtualScreen.Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
        {
            using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
            {
                graphics.CopyFromScreen(virtualScreen.Left, virtualScreen.Top, 0, 0, virtualScreen.Size);
            }

            var data = bitmap.LockBits(
                new System.Drawing.Rectangle(0, 0, bitmap.Width, bitmap.Height),
                System.Drawing.Imaging.ImageLockMode.ReadOnly,
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            stride = data.Stride;
            pixels = new byte[stride * bitmap.Height];
            Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
            bitmap.UnlockBits(data);
        }

        // The desktop is opaque; drop whatever alpha the capture left behind.
        for (var i = 3; i < pixels.Length; i += 4)
        {
            pixels[i] = 255;
        }

        var frozen = BitmapSource.Create(virtualScreen.Width, virtualScreen.Height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        frozen.Freeze();

        var picker = new ColorPicker(pixels, stride, virtualScreen, frozen);
        picker.Open();
        return picker._result.Task;
    }

#if DEBUG
    private static ColorPicker? _open;

    /// <summary>Debug builds only: close the picker as if Esc was pressed.</summary>
    public static void DebugCancel() => _open?.Finish(null);
#endif

    private void Open()
    {
#if DEBUG
        _open = this;
#endif
        foreach (var screen in System.Windows.Forms.Screen.AllScreens)
        {
            var window = new PickerWindow(this, screen.Bounds);
            _windows.Add(window);
            window.Show();
        }

        NativeMethods.GetCursorPos(out var cursor);
        foreach (var window in _windows)
        {
            window.UpdateLoupe(cursor);
            if (window.Contains(cursor))
            {
                window.Activate();
                window.Focus();
            }
        }
    }

    private Color ColorAt(int x, int y)
    {
        var px = x - _virtual.Left;
        var py = y - _virtual.Top;
        if (px < 0 || py < 0 || px >= _virtual.Width || py >= _virtual.Height)
        {
            return Colors.Black;
        }

        var i = py * _stride + px * 4;
        return Color.FromRgb(_pixels[i + 2], _pixels[i + 1], _pixels[i]);
    }

    private void Finish(Color? color)
    {
        if (_result.Task.IsCompleted)
        {
            return;
        }

        foreach (var window in _windows)
        {
            window.Close();
        }

        _windows.Clear();
        _result.TrySetResult(color);
    }

    private void MoveCursor(int dx, int dy)
    {
        if (!NativeMethods.GetCursorPos(out var cursor))
        {
            return;
        }

        SetCursorPos(cursor.X + dx, cursor.Y + dy);
        NativeMethods.GetCursorPos(out cursor);
        foreach (var window in _windows)
        {
            window.UpdateLoupe(cursor);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    private sealed class PickerWindow : Window
    {
        private static readonly IntPtr HwndTopmost = new(-1);
        private const uint SwpShowWindow = 0x0040;

        private readonly ColorPicker _owner;
        private readonly System.Drawing.Rectangle _bounds;
        private readonly Canvas _overlay = new() { IsHitTestVisible = false };
        private readonly Grid _loupe;
        private readonly WriteableBitmap _zoom = new(LoupePixels, LoupePixels, 96, 96, PixelFormats.Bgra32, null);
        private readonly Border _label;
        private readonly TextBlock _hexText;
        private readonly Ellipse _swatch;

        public PickerWindow(ColorPicker owner, System.Drawing.Rectangle bounds)
        {
            _owner = owner;
            _bounds = bounds;

            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            ShowActivated = true;
            Background = Brushes.Black;
            Cursor = Cursors.Cross;
            Title = "Pick a color";

            var shot = new Image
            {
                Source = new CroppedBitmap(owner._frozen, new Int32Rect(
                    bounds.Left - owner._virtual.Left,
                    bounds.Top - owner._virtual.Top,
                    bounds.Width,
                    bounds.Height)),
                Stretch = Stretch.Fill
            };
            RenderOptions.SetBitmapScalingMode(shot, BitmapScalingMode.NearestNeighbor);

            var size = LoupePixels * LoupeCell;
            var zoomImage = new Image { Source = _zoom, Width = size, Height = size, Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(zoomImage, BitmapScalingMode.NearestNeighbor);

            var grid = new Canvas { Width = size, Height = size };
            var gridBrush = new SolidColorBrush(Color.FromArgb(0x30, 0, 0, 0));
            for (var i = 1; i < LoupePixels; i++)
            {
                grid.Children.Add(new Rectangle { Width = 1, Height = size, Fill = gridBrush, Margin = new Thickness(i * LoupeCell, 0, 0, 0) });
                grid.Children.Add(new Rectangle { Width = size, Height = 1, Fill = gridBrush, Margin = new Thickness(0, i * LoupeCell, 0, 0) });
            }

            var center = (LoupePixels / 2) * LoupeCell;
            grid.Children.Add(new Rectangle
            {
                Width = LoupeCell + 2,
                Height = LoupeCell + 2,
                Stroke = Brushes.White,
                StrokeThickness = 1.5,
                Margin = new Thickness(center - 1, center - 1, 0, 0)
            });
            grid.Children.Add(new Rectangle
            {
                Width = LoupeCell + 4,
                Height = LoupeCell + 4,
                Stroke = new SolidColorBrush(Color.FromArgb(0x99, 0, 0, 0)),
                StrokeThickness = 1,
                Margin = new Thickness(center - 2, center - 2, 0, 0)
            });

            _loupe = new Grid
            {
                Width = size,
                Height = size,
                Clip = new EllipseGeometry(new Point(size / 2, size / 2), size / 2, size / 2)
            };
            _loupe.Children.Add(zoomImage);
            _loupe.Children.Add(grid);
            _loupe.Children.Add(new Ellipse { Stroke = Brushes.White, StrokeThickness = 2.5 });

            _swatch = new Ellipse { Width = 12, Height = 12, Stroke = new SolidColorBrush(Color.FromArgb(0x66, 255, 255, 255)), StrokeThickness = 1, Margin = new Thickness(0, 0, 6, 0) };
            _hexText = new TextBlock
            {
                Foreground = Brushes.White,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                FontFamily = new FontFamily("Segoe UI"),
                VerticalAlignment = VerticalAlignment.Center
            };
            var labelRow = new StackPanel { Orientation = Orientation.Horizontal };
            labelRow.Children.Add(_swatch);
            labelRow.Children.Add(_hexText);
            _label = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xE6, 0x14, 0x14, 0x1A)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x33, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(9, 4, 11, 4),
                Child = labelRow
            };

            var hint = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0xD9, 0x14, 0x14, 0x1A)),
                CornerRadius = new CornerRadius(13),
                Padding = new Thickness(14, 6, 14, 6),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 56, 0, 0),
                IsHitTestVisible = false,
                Child = new TextBlock
                {
                    Text = "Click to copy a color · Esc to cancel",
                    Foreground = new SolidColorBrush(Color.FromArgb(0xE6, 255, 255, 255)),
                    FontSize = 12,
                    FontFamily = new FontFamily("Segoe UI")
                }
            };

            _overlay.Children.Add(_loupe);
            _overlay.Children.Add(_label);

            var root = new Grid();
            root.Children.Add(shot);
            root.Children.Add(hint);
            root.Children.Add(_overlay);
            Content = root;

            SourceInitialized += (_, _) =>
            {
                // Physical pixels, whatever this monitor's scale.
                var hwnd = new WindowInteropHelper(this).Handle;
                SetWindowPos(hwnd, HwndTopmost, _bounds.Left, _bounds.Top, _bounds.Width, _bounds.Height, SwpShowWindow);
            };

            MouseMove += (_, _) =>
            {
                if (NativeMethods.GetCursorPos(out var cursor))
                {
                    foreach (var window in _owner._windows)
                    {
                        window.UpdateLoupe(cursor);
                    }
                }
            };
            MouseLeftButtonUp += (_, _) => PickHere();
            MouseRightButtonUp += (_, _) => _owner.Finish(null);
            KeyDown += OnKeyDown;
        }

        public bool Contains(NativeMethods.POINT cursor) => _bounds.Contains(cursor.X, cursor.Y);

        private void PickHere()
        {
            if (NativeMethods.GetCursorPos(out var cursor))
            {
                _owner.Finish(_owner.ColorAt(cursor.X, cursor.Y));
            }
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            switch (e.Key)
            {
                case Key.Escape:
                    _owner.Finish(null);
                    break;
                case Key.Enter:
                case Key.Space:
                    PickHere();
                    break;
                case Key.Left:
                    _owner.MoveCursor(-1, 0);
                    break;
                case Key.Right:
                    _owner.MoveCursor(1, 0);
                    break;
                case Key.Up:
                    _owner.MoveCursor(0, -1);
                    break;
                case Key.Down:
                    _owner.MoveCursor(0, 1);
                    break;
                default:
                    return;
            }

            e.Handled = true;
        }

        public void UpdateLoupe(NativeMethods.POINT cursor)
        {
            if (!Contains(cursor))
            {
                _overlay.Visibility = Visibility.Collapsed;
                return;
            }

            _overlay.Visibility = Visibility.Visible;

            // Magnified pixels around the cursor.
            var half = LoupePixels / 2;
            var buffer = new byte[LoupePixels * LoupePixels * 4];
            for (var y = 0; y < LoupePixels; y++)
            {
                for (var x = 0; x < LoupePixels; x++)
                {
                    var color = _owner.ColorAt(cursor.X + x - half, cursor.Y + y - half);
                    var i = (y * LoupePixels + x) * 4;
                    buffer[i] = color.B;
                    buffer[i + 1] = color.G;
                    buffer[i + 2] = color.R;
                    buffer[i + 3] = 255;
                }
            }

            _zoom.WritePixels(new Int32Rect(0, 0, LoupePixels, LoupePixels), buffer, LoupePixels * 4, 0);

            var picked = _owner.ColorAt(cursor.X, cursor.Y);
            _hexText.Text = Services.ColorHex.Format(picked);
            _swatch.Fill = new SolidColorBrush(picked);

            // Place the loupe beside the cursor (in this window's DIPs), flipping near the edges.
            var dpi = VisualTreeHelper.GetDpi(this);
            var localX = (cursor.X - _bounds.Left) / dpi.DpiScaleX;
            var localY = (cursor.Y - _bounds.Top) / dpi.DpiScaleY;
            var size = LoupePixels * LoupeCell;
            var width = ActualWidth > 0 ? ActualWidth : _bounds.Width / dpi.DpiScaleX;
            var height = ActualHeight > 0 ? ActualHeight : _bounds.Height / dpi.DpiScaleY;

            var left = localX + 22;
            var top = localY + 22;
            if (left + size > width)
            {
                left = localX - 22 - size;
            }

            if (top + size + 34 > height)
            {
                top = localY - 22 - size - 34;
            }

            Canvas.SetLeft(_loupe, left);
            Canvas.SetTop(_loupe, top);
            _label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(_label, left + (size - _label.DesiredSize.Width) / 2);
            Canvas.SetTop(_label, top + size + 8);
        }
    }
}

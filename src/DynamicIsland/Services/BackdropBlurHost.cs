using System.Numerics;
using System.Runtime.InteropServices;
using DynamicIsland.Interop;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;

namespace DynamicIsland.Services;

/// <summary>
/// Hosts a lightweight, click-through Windows.UI.Composition HWND synchronized directly behind
/// a WPF transparent window to render true hardware-accelerated desktop backdrop blur + vibrancy
/// with custom hardware-antialiased rounded capsule corners at 60/120fps.
/// </summary>
public sealed class BackdropBlurHost : IDisposable
{
    private const string WindowClassName = "AsterBackdropBlurHostClass";

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    private static readonly WndProcDelegate StaticWndProc = OnWndProc;
    private static bool _classRegistered;

    private IntPtr _hwnd;
    private IntPtr _ownerHwnd;
    private Compositor? _compositor;
    private DesktopWindowTarget? _target;
    private ContainerVisual? _root;
    private SpriteVisual? _blurVisual;
    private CompositionRoundedRectangleGeometry? _clipGeometry;
    private CompositionGeometricClip? _clip;
    private SpriteVisual? _bubbleVisual;
    private CompositionRoundedRectangleGeometry? _bubbleClipGeometry;
    private CompositionGeometricClip? _bubbleClip;
    private bool _bubbleShown;
    private CompositionEffectFactory? _effectFactory;
    private CompositionEffectBrush? _effectBrush;
    private CompositionBackdropBrush? _backdropBrush;

    private bool _hasSaturation;
    private bool _enabled = true;
    private bool _visible = true;
    private float _blurRadius = 22f;
    private float _saturation = 1.2f;
    private bool _disposed;

    public bool IsActive => _blurVisual is not null && !_disposed;

    public bool Initialize(IntPtr ownerHwnd, int x, int y, int widthPx, int heightPx, bool topmost)
    {
        if (_disposed || ownerHwnd == IntPtr.Zero)
        {
            return false;
        }

        _ownerHwnd = ownerHwnd;

        try
        {
            EnsureWindowClass();

            // WS_EX_TRANSPARENT only makes a window click-through when combined with WS_EX_LAYERED;
            // without it this full-size helper window swallowed clicks and scrolling under the island.
            var exStyle =
                DCompGlassInterop.WS_EX_NOREDIRECTIONBITMAP |
                DCompGlassInterop.WS_EX_LAYERED |
                DCompGlassInterop.WS_EX_TRANSPARENT |
                NativeMethods.WS_EX_TOOLWINDOW |
                NativeMethods.WS_EX_NOACTIVATE |
                (topmost ? NativeMethods.WS_EX_TOPMOST : 0);

            _hwnd = DCompGlassInterop.CreateWindowExW(
                exStyle,
                WindowClassName,
                "AsterBackdropBlur",
                DCompGlassInterop.WS_POPUP,
                x,
                y,
                Math.Max(1, widthPx),
                Math.Max(1, heightPx),
                IntPtr.Zero,
                IntPtr.Zero,
                DCompGlassInterop.GetModuleHandleW(null),
                IntPtr.Zero);

            if (_hwnd == IntPtr.Zero)
            {
                DebugLog.Write($"backdrop blur CreateWindowExW failed: err={Marshal.GetLastWin32Error()}");
                return false;
            }

            // A layered window stays invisible until its attributes are set; keep it fully opaque.
            DCompGlassInterop.SetLayeredWindowAttributes(_hwnd, 0, 255, DCompGlassInterop.LWA_ALPHA);

            // Windows 11 only renders HostBackdropBrush for windows that opt in; without this the
            // "glass" showed a flat fill instead of the blurred desktop. Fails harmlessly on Windows 10.
            var useHostBackdrop = 1;
            var backdropHr = NativeMethods.DwmSetWindowAttribute(
                _hwnd,
                NativeMethods.DWMWA_USE_HOSTBACKDROPBRUSH,
                ref useHostBackdrop,
                sizeof(int));
            DebugLog.Write($"backdrop DWMWA_USE_HOSTBACKDROPBRUSH hr=0x{backdropHr:X8}");

            _compositor = DCompGlassInterop.GetOrCreateThreadCompositor();
            _target = DCompGlassInterop.CreateDesktopWindowTarget(_compositor, _hwnd, isTopmost: true);

            _root = _compositor.CreateContainerVisual();
            _root.RelativeSizeAdjustment = Vector2.One;
            _target.Root = _root;

            _backdropBrush = _compositor.CreateHostBackdropBrush();
            BuildEffectBrush();

            _clipGeometry = _compositor.CreateRoundedRectangleGeometry();
            _clip = _compositor.CreateGeometricClip(_clipGeometry);

            _blurVisual = _compositor.CreateSpriteVisual();
            _blurVisual.Brush = _effectBrush;
            _blurVisual.Clip = _clip;
            _blurVisual.Size = Vector2.Zero;
            _blurVisual.Opacity = 0f;

            _root.Children.InsertAtTop(_blurVisual);

            // Second capsule for the split-pill activity bubble, sharing the same blur brush.
            _bubbleClipGeometry = _compositor.CreateRoundedRectangleGeometry();
            _bubbleClip = _compositor.CreateGeometricClip(_bubbleClipGeometry);
            _bubbleVisual = _compositor.CreateSpriteVisual();
            _bubbleVisual.Brush = _effectBrush;
            _bubbleVisual.Clip = _bubbleClip;
            _bubbleVisual.Size = Vector2.Zero;
            _bubbleVisual.Opacity = 0f;
            _root.Children.InsertAtTop(_bubbleVisual);

            SyncPosition(x, y, widthPx, heightPx, ownerHwnd);
            NativeMethods.ShowWindow(_hwnd, NativeMethods.SW_SHOWNOACTIVATE);
            SyncZOrder(ownerHwnd);

            DebugLog.Write($"backdrop blur initialized active=true hasSaturation={_hasSaturation}");
            return true;
        }
        catch (Exception ex)
        {
            DebugLog.Write($"backdrop blur init failed (falling back to translucent glass): {ex}");
            CleanupResources();
            return false;
        }
    }

    private void BuildEffectBrush()
    {
        if (_compositor is null || _backdropBrush is null)
        {
            return;
        }

        // Try GaussianBlur(Saturation(backdrop)) first for Apple-style frosted glass vibrancy.
        var satNode = new DCompGlassInterop.D2DEffectNode
        {
            Name = "Sat",
            EffectId = DCompGlassInterop.ClsidD2D1Saturation,
            Properties = new object[] { Math.Clamp(_saturation, 0.5f, 1.5f) },
            NamedProperties = new Dictionary<string, uint>(StringComparer.Ordinal)
            {
                ["Saturation"] = 0
            },
            Sources = new object[] { new CompositionEffectSourceParameter("backdrop") }
        };

        var blurWithSat = new DCompGlassInterop.D2DEffectNode
        {
            Name = "Blur",
            EffectId = DCompGlassInterop.ClsidD2D1GaussianBlur,
            // 0: StandardDeviation (float), 1: Optimization (1=Balanced), 2: BorderMode (1=Hard)
            Properties = new object[] { _blurRadius, 1u, 1u },
            NamedProperties = new Dictionary<string, uint>(StringComparer.Ordinal)
            {
                ["BlurAmount"] = 0
            },
            Sources = new object[] { satNode }
        };

        var factory = DCompGlassInterop.CreateEffectFactory(
            _compositor,
            blurWithSat,
            new[] { "Blur.BlurAmount", "Sat.Saturation" });

        var status = factory.LoadStatus;
        if (status is CompositionEffectFactoryLoadStatus.Success or CompositionEffectFactoryLoadStatus.Pending)
        {
            _effectFactory = factory;
            _effectBrush = factory.CreateBrush();
            _effectBrush.SetSourceParameter("backdrop", _backdropBrush);
            _hasSaturation = true;
            return;
        }

        var satErr = factory.ExtendedError;
        DebugLog.Write($"backdrop blur+sat factory status={status} err={satErr}; retrying blur-only");
        factory.Dispose();

        // Fallback to pure GaussianBlur(backdrop).
        var blurOnly = new DCompGlassInterop.D2DEffectNode
        {
            Name = "Blur",
            EffectId = DCompGlassInterop.ClsidD2D1GaussianBlur,
            Properties = new object[] { _blurRadius, 1u, 1u },
            NamedProperties = new Dictionary<string, uint>(StringComparer.Ordinal)
            {
                ["BlurAmount"] = 0
            },
            Sources = new object[] { new CompositionEffectSourceParameter("backdrop") }
        };

        factory = DCompGlassInterop.CreateEffectFactory(
            _compositor,
            blurOnly,
            new[] { "Blur.BlurAmount" });

        status = factory.LoadStatus;
        if (status is not (CompositionEffectFactoryLoadStatus.Success or CompositionEffectFactoryLoadStatus.Pending))
        {
            var err = factory.ExtendedError;
            factory.Dispose();
            throw new InvalidOperationException($"CompositionEffectFactory failed: {status} ({err})");
        }

        _effectFactory = factory;
        _effectBrush = factory.CreateBrush();
        _effectBrush.SetSourceParameter("backdrop", _backdropBrush);
        _hasSaturation = false;
    }

    public void SetBlurStyle(bool enabled, float blurRadius, float saturation)
    {
        _enabled = enabled && blurRadius > 0.5f;
        _blurRadius = Math.Clamp(blurRadius, 0f, 60f);
        _saturation = Math.Clamp(saturation, 0.5f, 1.45f);

        if (_blurVisual is null || _effectBrush is null)
        {
            return;
        }

        try
        {
            _effectBrush.Properties.InsertScalar("Blur.BlurAmount", _blurRadius);
            if (_hasSaturation)
            {
                _effectBrush.Properties.InsertScalar("Sat.Saturation", _saturation);
            }

            _blurVisual.Opacity = _enabled && _visible ? 1f : 0f;
            if (_bubbleVisual is not null)
            {
                _bubbleVisual.Opacity = _enabled && _visible && _bubbleShown ? 1f : 0f;
            }
        }
        catch (Exception ex)
        {
            DebugLog.Write($"backdrop SetBlurStyle failed: {ex.Message}");
        }
    }

    public void UpdateCapsule(
        double leftDip,
        double topDip,
        double widthDip,
        double heightDip,
        double topRadiusDip,
        double bottomRadiusDip,
        double dpiX,
        double dpiY)
    {
        if (_blurVisual is null || _clipGeometry is null)
        {
            return;
        }

        if (widthDip <= 1 || heightDip <= 1)
        {
            _blurVisual.Opacity = 0f;
            return;
        }

        var sx = (float)Math.Max(0.5, dpiX);
        var sy = (float)Math.Max(0.5, dpiY);

        var x = (float)(leftDip * sx);
        var y = (float)(topDip * sy);
        var w = (float)(widthDip * sx);
        var h = (float)(heightDip * sy);
        var rTop = (float)(Math.Max(0, topRadiusDip) * sx);
        var rBottom = (float)(Math.Max(0, bottomRadiusDip) * sx);

        _blurVisual.Offset = new Vector3(x, y, 0f);
        _blurVisual.Size = new Vector2(w, h);

        // When top corners are sharp (Attached Notch, topRadius == 0) and bottom corners are rounded,
        // shift the rounded-rect clip upward by rBottom so the top arcs fall above y=0 (clipped by HWND top edge),
        // leaving sharp 90-degree top corners and hardware-antialiased circular bottom corners.
        if (rTop < 0.5f && rBottom > 0.5f)
        {
            var r = Math.Min(rBottom, Math.Min(w * 0.5f, h));
            _clipGeometry.Offset = new Vector2(0f, -r);
            _clipGeometry.Size = new Vector2(w, h + r);
            _clipGeometry.CornerRadius = new Vector2(r, r);
        }
        else
        {
            var r = Math.Min(Math.Max(rTop, rBottom), Math.Min(w, h) * 0.5f);
            _clipGeometry.Offset = Vector2.Zero;
            _clipGeometry.Size = new Vector2(w, h);
            _clipGeometry.CornerRadius = new Vector2(r, r);
        }

        _blurVisual.Opacity = _enabled && _visible ? 1f : 0f;
    }

    /// <summary>Positions the circular blur behind the split-pill bubble (window-relative DIPs).</summary>
    public void UpdateBubble(
        double leftDip,
        double topDip,
        double widthDip,
        double heightDip,
        bool visible,
        double dpiX,
        double dpiY)
    {
        if (_bubbleVisual is null || _bubbleClipGeometry is null)
        {
            return;
        }

        _bubbleShown = visible && widthDip > 1 && heightDip > 1;
        if (!_bubbleShown)
        {
            _bubbleVisual.Opacity = 0f;
            return;
        }

        var sx = (float)Math.Max(0.5, dpiX);
        var sy = (float)Math.Max(0.5, dpiY);
        var w = (float)(widthDip * sx);
        var h = (float)(heightDip * sy);

        _bubbleVisual.Offset = new Vector3((float)(leftDip * sx), (float)(topDip * sy), 0f);
        _bubbleVisual.Size = new Vector2(w, h);
        _bubbleClipGeometry.Offset = Vector2.Zero;
        _bubbleClipGeometry.Size = new Vector2(w, h);
        _bubbleClipGeometry.CornerRadius = new Vector2(w * 0.5f, h * 0.5f);
        _bubbleVisual.Opacity = _enabled && _visible ? 1f : 0f;
    }

    public void SyncPosition(int x, int y, int widthPx, int heightPx, IntPtr ownerHwnd)
    {
        if (_hwnd == IntPtr.Zero || _disposed)
        {
            return;
        }

        if (ownerHwnd != IntPtr.Zero)
        {
            _ownerHwnd = ownerHwnd;
        }

        NativeMethods.SetWindowPos(
            _hwnd,
            _ownerHwnd != IntPtr.Zero ? _ownerHwnd : NativeMethods.HWND_TOPMOST,
            x,
            y,
            Math.Max(1, widthPx),
            Math.Max(1, heightPx),
            NativeMethods.SWP_NOACTIVATE);
    }

    public void SyncZOrder(IntPtr ownerHwnd)
    {
        if (_hwnd == IntPtr.Zero || _disposed)
        {
            return;
        }

        if (ownerHwnd != IntPtr.Zero)
        {
            _ownerHwnd = ownerHwnd;
        }

        if (_ownerHwnd == IntPtr.Zero)
        {
            return;
        }

        NativeMethods.SetWindowPos(
            _hwnd,
            _ownerHwnd,
            0,
            0,
            0,
            0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
    }

    public void SetVisible(bool visible)
    {
        _visible = visible;
        if (_hwnd == IntPtr.Zero || _disposed)
        {
            return;
        }

        if (visible)
        {
            NativeMethods.ShowWindow(_hwnd, NativeMethods.SW_SHOWNOACTIVATE);
            SyncZOrder(_ownerHwnd);
            if (_blurVisual is not null)
            {
                _blurVisual.Opacity = _enabled ? 1f : 0f;
            }

            if (_bubbleVisual is not null)
            {
                _bubbleVisual.Opacity = _enabled && _bubbleShown ? 1f : 0f;
            }
        }
        else
        {
            if (_blurVisual is not null)
            {
                _blurVisual.Opacity = 0f;
            }

            if (_bubbleVisual is not null)
            {
                _bubbleVisual.Opacity = 0f;
            }

            NativeMethods.ShowWindow(_hwnd, NativeMethods.SW_HIDE);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CleanupResources();
    }

    private void CleanupResources()
    {
        try
        {
            if (_target is not null)
            {
                _target.Root = null;
                _target.Dispose();
            }
        }
        catch
        {
            // Ignore shutdown disposal errors.
        }

        _blurVisual?.Dispose();
        _clip?.Dispose();
        _clipGeometry?.Dispose();
        _bubbleVisual?.Dispose();
        _bubbleClip?.Dispose();
        _bubbleClipGeometry?.Dispose();
        _bubbleVisual = null;
        _bubbleClip = null;
        _bubbleClipGeometry = null;
        _root?.Dispose();
        _effectBrush?.Dispose();
        _effectFactory?.Dispose();
        _backdropBrush?.Dispose();

        _target = null;
        _blurVisual = null;
        _clip = null;
        _clipGeometry = null;
        _root = null;
        _effectBrush = null;
        _effectFactory = null;
        _backdropBrush = null;
        _compositor = null;

        if (_hwnd != IntPtr.Zero)
        {
            DCompGlassInterop.DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }
    }

    private static void EnsureWindowClass()
    {
        if (_classRegistered)
        {
            return;
        }

        var wndClass = new DCompGlassInterop.WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<DCompGlassInterop.WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(StaticWndProc),
            hInstance = DCompGlassInterop.GetModuleHandleW(null),
            lpszClassName = WindowClassName
        };

        var atom = DCompGlassInterop.RegisterClassExW(ref wndClass);
        if (atom == 0)
        {
            var err = Marshal.GetLastWin32Error();
            // ERROR_CLASS_ALREADY_EXISTS = 1410
            if (err != 1410)
            {
                throw new InvalidOperationException($"RegisterClassExW failed with error {err}");
            }
        }

        _classRegistered = true;
    }

    private static IntPtr OnWndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == NativeMethods.WM_NCHITTEST)
        {
            return new IntPtr(NativeMethods.HTTRANSPARENT);
        }

        if (msg == NativeMethods.WM_MOUSEACTIVATE)
        {
            return new IntPtr(NativeMethods.MA_NOACTIVATE);
        }

        return DCompGlassInterop.DefWindowProcW(hWnd, msg, wParam, lParam);
    }
}

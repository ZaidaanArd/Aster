using System.Collections;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Windows.Foundation;
using Windows.Graphics.Effects;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using WinRT;

namespace DynamicIsland.Interop;

internal static unsafe class DCompGlassInterop
{
    public const int WS_POPUP = unchecked((int)0x80000000);
    public const int WS_EX_NOREDIRECTIONBITMAP = 0x00200000;
    public const int WS_EX_TRANSPARENT = 0x00000020;
    public const int WS_EX_LAYERED = 0x00080000;
    public const uint LWA_ALPHA = 0x00000002;

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

    public const int WM_WINDOWPOSCHANGED = 0x0047;

    private static readonly Guid IidCompositorDesktopInterop = new("29E691FA-4567-4DCA-B319-D0F207EB6807");
    private static readonly Guid IidInspectable = new("AF86E2E0-B12D-4C6A-9C5A-D7AA65101E90");
    private static readonly Guid IidGraphicsEffect = new("CB51C0CE-8FE6-4636-B202-861FAA07D8F3");
    private static readonly Guid IidGraphicsEffectSource = new("2D8F9DDC-4339-4EB9-9216-F9DEB75658A2");
    private static readonly Guid IidGraphicsEffectD2D1Interop = new("2FC57384-A068-44D7-A331-30982FCF7177");
    private static readonly Guid IidPropertyValue = new("4BD682DD-7554-40E9-9A9B-82654EDE7E62");

    public static readonly Guid ClsidD2D1GaussianBlur = new("1FEB6D69-2FE6-4AC9-8C58-1D7F93E7A6A5");
    public static readonly Guid ClsidD2D1Saturation = new("5CB2D9CF-327D-459F-A0CE-40C0B2086BF7");

    [ThreadStatic]
    private static IntPtr _dispatcherQueueController;

    [ThreadStatic]
    private static Compositor? _threadCompositor;

    [StructLayout(LayoutKind.Sequential)]
    private struct DispatcherQueueOptions
    {
        public int dwSize;
        public int threadType;
        public int apartmentType;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct WNDCLASSEX
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [DllImport("CoreMessaging.dll")]
    private static extern int CreateDispatcherQueueController(
        DispatcherQueueOptions options,
        out IntPtr dispatcherQueueController);

    [DllImport("api-ms-win-core-winrt-string-l1-1-0.dll", CharSet = CharSet.Unicode)]
    private static extern int WindowsCreateString(string? sourceString, uint length, out IntPtr hstring);

    [DllImport("api-ms-win-core-winrt-string-l1-1-0.dll")]
    private static extern IntPtr WindowsGetStringRawBuffer(IntPtr hstring, out uint length);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr GetModuleHandleW(string? lpModuleName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern ushort RegisterClassExW(ref WNDCLASSEX lpwcx);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    public static extern IntPtr CreateWindowExW(
        int dwExStyle,
        string lpClassName,
        string lpWindowName,
        int dwStyle,
        int x,
        int y,
        int nWidth,
        int nHeight,
        IntPtr hWndParent,
        IntPtr hMenu,
        IntPtr hInstance,
        IntPtr lpParam);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    public static Compositor GetOrCreateThreadCompositor()
    {
        if (_threadCompositor is not null)
        {
            return _threadCompositor;
        }

        if (_dispatcherQueueController == IntPtr.Zero)
        {
            var options = new DispatcherQueueOptions
            {
                dwSize = Marshal.SizeOf<DispatcherQueueOptions>(),
                threadType = 2,   // DQTYPE_THREAD_CURRENT
                apartmentType = 2 // DQTAT_COM_STA
            };

            var hr = CreateDispatcherQueueController(options, out var controller);
            // Ignore if a DispatcherQueue is already attached to this thread.
            if (hr >= 0 && controller != IntPtr.Zero)
            {
                _dispatcherQueueController = controller;
            }
        }

        _threadCompositor = new Compositor();
        return _threadCompositor;
    }

    public static DesktopWindowTarget CreateDesktopWindowTarget(Compositor compositor, IntPtr hwnd, bool isTopmost)
    {
        var thisPtr = ((IWinRTObject)compositor).NativeObject.ThisPtr;
        var iid = IidCompositorDesktopInterop;
        var hr = Marshal.QueryInterface(thisPtr, ref iid, out var interopPtr);
        if (hr < 0 || interopPtr == IntPtr.Zero)
        {
            Marshal.ThrowExceptionForHR(hr);
        }

        try
        {
            var vtable = *(IntPtr**)interopPtr;
            // IUnknown (0,1,2) -> CreateDesktopWindowTarget (3)
            var createTarget = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int, out IntPtr, int>)vtable[3];
            hr = createTarget(interopPtr, hwnd, isTopmost ? 1 : 0, out var targetPtr);
            if (hr < 0 || targetPtr == IntPtr.Zero)
            {
                Marshal.ThrowExceptionForHR(hr);
            }

            try
            {
                return MarshalInspectable<DesktopWindowTarget>.FromAbi(targetPtr);
            }
            finally
            {
                Marshal.Release(targetPtr);
            }
        }
        finally
        {
            Marshal.Release(interopPtr);
        }
    }

    public static CompositionEffectFactory CreateEffectFactory(
        Compositor compositor,
        D2DEffectNode rootEffect,
        IEnumerable<string>? animatableProperties = null)
    {
        var ccw = D2DEffectComWrappers.Instance.GetOrCreateComInterfaceForObject(
            rootEffect,
            CreateComInterfaceFlags.None);
        try
        {
            var iid = IidGraphicsEffect;
            var hr = Marshal.QueryInterface(ccw, ref iid, out var gePtr);
            if (hr < 0 || gePtr == IntPtr.Zero)
            {
                Marshal.ThrowExceptionForHR(hr);
            }

            try
            {
                var effect = MarshalInterface<IGraphicsEffect>.FromAbi(gePtr);
                return animatableProperties is null
                    ? compositor.CreateEffectFactory(effect)
                    : compositor.CreateEffectFactory(effect, animatableProperties);
            }
            finally
            {
                Marshal.Release(gePtr);
            }
        }
        finally
        {
            Marshal.Release(ccw);
        }
    }

    internal enum GraphicsEffectPropertyMapping
    {
        Unknown = 0,
        Direct = 1
    }

    internal sealed class D2DEffectNode
    {
        public string Name { get; set; } = string.Empty;
        public Guid EffectId { get; init; }
        public object[] Properties { get; init; } = Array.Empty<object>();
        public Dictionary<string, uint> NamedProperties { get; init; } = new(StringComparer.Ordinal);
        public object[] Sources { get; init; } = Array.Empty<object>();
    }

    private sealed class D2DEffectComWrappers : ComWrappers
    {
        public static readonly D2DEffectComWrappers Instance = new();

        private static readonly ComInterfaceEntry* Entries;
        private const int EntryCount = 4;

        static D2DEffectComWrappers()
        {
            GetIUnknownImpl(out var fpQueryInterface, out var fpAddRef, out var fpRelease);

            // IInspectable (6 slots)
            var inspectableVtbl = (IntPtr*)RuntimeHelpers.AllocateTypeAssociatedMemory(
                typeof(D2DEffectComWrappers),
                sizeof(IntPtr) * 6);
            inspectableVtbl[0] = fpQueryInterface;
            inspectableVtbl[1] = fpAddRef;
            inspectableVtbl[2] = fpRelease;
            inspectableVtbl[3] = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, uint*, IntPtr*, int>)&GetIids;
            inspectableVtbl[4] = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)&GetRuntimeClassName;
            inspectableVtbl[5] = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, int*, int>)&GetTrustLevel;

            // IGraphicsEffectSource (6 slots, inherits IInspectable)
            var sourceVtbl = (IntPtr*)RuntimeHelpers.AllocateTypeAssociatedMemory(
                typeof(D2DEffectComWrappers),
                sizeof(IntPtr) * 6);
            for (var i = 0; i < 6; i++)
            {
                sourceVtbl[i] = inspectableVtbl[i];
            }

            // IGraphicsEffect (8 slots: IInspectable + get_Name + put_Name)
            var effectVtbl = (IntPtr*)RuntimeHelpers.AllocateTypeAssociatedMemory(
                typeof(D2DEffectComWrappers),
                sizeof(IntPtr) * 8);
            for (var i = 0; i < 6; i++)
            {
                effectVtbl[i] = inspectableVtbl[i];
            }
            effectVtbl[6] = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)&GetEffectName;
            effectVtbl[7] = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, IntPtr, int>)&SetEffectName;

            // IGraphicsEffectD2D1Interop (9 slots: IUnknown + 6 methods)
            var d2dVtbl = (IntPtr*)RuntimeHelpers.AllocateTypeAssociatedMemory(
                typeof(D2DEffectComWrappers),
                sizeof(IntPtr) * 9);
            d2dVtbl[0] = fpQueryInterface;
            d2dVtbl[1] = fpAddRef;
            d2dVtbl[2] = fpRelease;
            d2dVtbl[3] = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, Guid*, int>)&GetEffectId;
            d2dVtbl[4] = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, char*, uint*, int*, int>)&GetNamedPropertyMapping;
            d2dVtbl[5] = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)&GetPropertyCount;
            d2dVtbl[6] = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)&GetProperty;
            d2dVtbl[7] = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)&GetSource;
            d2dVtbl[8] = (IntPtr)(delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)&GetSourceCount;

            Entries = (ComInterfaceEntry*)RuntimeHelpers.AllocateTypeAssociatedMemory(
                typeof(D2DEffectComWrappers),
                sizeof(ComInterfaceEntry) * EntryCount);
            Entries[0] = new ComInterfaceEntry { IID = IidGraphicsEffect, Vtable = (IntPtr)effectVtbl };
            Entries[1] = new ComInterfaceEntry { IID = IidGraphicsEffectSource, Vtable = (IntPtr)sourceVtbl };
            Entries[2] = new ComInterfaceEntry { IID = IidGraphicsEffectD2D1Interop, Vtable = (IntPtr)d2dVtbl };
            Entries[3] = new ComInterfaceEntry { IID = IidInspectable, Vtable = (IntPtr)inspectableVtbl };
        }

        protected override ComInterfaceEntry* ComputeVtables(object obj, CreateComInterfaceFlags flags, out int count)
        {
            if (obj is D2DEffectNode)
            {
                count = EntryCount;
                return Entries;
            }

            count = 0;
            return null;
        }

        protected override object? CreateObject(IntPtr externalComObject, CreateObjectFlags flags) => null;

        protected override void ReleaseObjects(IEnumerable objects)
        {
        }

        private static D2DEffectNode GetNode(IntPtr thisPtr) =>
            ComInterfaceDispatch.GetInstance<D2DEffectNode>((ComInterfaceDispatch*)thisPtr);

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int GetIids(IntPtr thisPtr, uint* iidCount, IntPtr* iids)
        {
            if (iidCount is not null) *iidCount = 0;
            if (iids is not null) *iids = IntPtr.Zero;
            return 0;
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int GetRuntimeClassName(IntPtr thisPtr, IntPtr* className)
        {
            const string name = "DynamicIsland.D2DEffectNode";
            var hr = WindowsCreateString(name, (uint)name.Length, out var hs);
            if (className is not null) *className = hs;
            return hr;
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int GetTrustLevel(IntPtr thisPtr, int* trustLevel)
        {
            if (trustLevel is not null) *trustLevel = 0; // BaseTrust
            return 0;
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int GetEffectName(IntPtr thisPtr, IntPtr* hstring)
        {
            try
            {
                var name = GetNode(thisPtr).Name ?? string.Empty;
                var hr = WindowsCreateString(name, (uint)name.Length, out var hs);
                if (hstring is not null) *hstring = hs;
                return hr;
            }
            catch (Exception ex)
            {
                if (hstring is not null) *hstring = IntPtr.Zero;
                return ex.HResult;
            }
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int SetEffectName(IntPtr thisPtr, IntPtr hstring)
        {
            try
            {
                var raw = WindowsGetStringRawBuffer(hstring, out var len);
                GetNode(thisPtr).Name = raw == IntPtr.Zero ? string.Empty : new string((char*)raw, 0, (int)len);
                return 0;
            }
            catch (Exception ex)
            {
                return ex.HResult;
            }
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int GetEffectId(IntPtr thisPtr, Guid* id)
        {
            try
            {
                if (id is not null) *id = GetNode(thisPtr).EffectId;
                return 0;
            }
            catch (Exception ex)
            {
                if (id is not null) *id = Guid.Empty;
                return ex.HResult;
            }
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int GetNamedPropertyMapping(IntPtr thisPtr, char* namePtr, uint* index, int* mapping)
        {
            try
            {
                var name = namePtr is null ? string.Empty : new string(namePtr);
                if (GetNode(thisPtr).NamedProperties.TryGetValue(name, out var mappedIndex))
                {
                    if (index is not null) *index = mappedIndex;
                    if (mapping is not null) *mapping = (int)GraphicsEffectPropertyMapping.Direct;
                    return 0;
                }

                if (index is not null) *index = 0xFFFFFFFF;
                if (mapping is not null) *mapping = (int)GraphicsEffectPropertyMapping.Unknown;
                return unchecked((int)0x80070057); // E_INVALIDARG
            }
            catch (Exception ex)
            {
                if (index is not null) *index = 0;
                if (mapping is not null) *mapping = 0;
                return ex.HResult;
            }
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int GetPropertyCount(IntPtr thisPtr, uint* count)
        {
            try
            {
                if (count is not null) *count = (uint)GetNode(thisPtr).Properties.Length;
                return 0;
            }
            catch (Exception ex)
            {
                if (count is not null) *count = 0;
                return ex.HResult;
            }
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int GetProperty(IntPtr thisPtr, uint index, IntPtr* value)
        {
            if (value is not null) *value = IntPtr.Zero;
            try
            {
                var props = GetNode(thisPtr).Properties;
                if (index >= props.Length)
                {
                    return unchecked((int)0x80070057);
                }

                object propVal = props[index] switch
                {
                    float f => PropertyValue.CreateSingle(f),
                    uint u => PropertyValue.CreateUInt32(u),
                    int i => PropertyValue.CreateInt32(i),
                    bool b => PropertyValue.CreateBoolean(b),
                    var other => other
                };

                var inspectablePtr = MarshalInspectable<object>.FromManaged(propVal);
                try
                {
                    var iid = IidPropertyValue;
                    var hr = Marshal.QueryInterface(inspectablePtr, ref iid, out var propPtr);
                    if (value is not null) *value = propPtr;
                    return hr;
                }
                finally
                {
                    Marshal.Release(inspectablePtr);
                }
            }
            catch (Exception ex)
            {
                return ex.HResult;
            }
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int GetSource(IntPtr thisPtr, uint index, IntPtr* source)
        {
            if (source is not null) *source = IntPtr.Zero;
            try
            {
                var sources = GetNode(thisPtr).Sources;
                if (index >= sources.Length)
                {
                    return unchecked((int)0x80070057);
                }

                var item = sources[index];
                if (item is D2DEffectNode childNode)
                {
                    var ccw = Instance.GetOrCreateComInterfaceForObject(childNode, CreateComInterfaceFlags.None);
                    try
                    {
                        var iid = IidGraphicsEffectSource;
                        var hr = Marshal.QueryInterface(ccw, ref iid, out var srcPtr);
                        if (source is not null) *source = srcPtr;
                        return hr;
                    }
                    finally
                    {
                        Marshal.Release(ccw);
                    }
                }

                if (item is IGraphicsEffectSource winrtSource)
                {
                    var srcPtr = MarshalInterface<IGraphicsEffectSource>.FromManaged(winrtSource);
                    if (source is not null) *source = srcPtr;
                    return 0;
                }

                return unchecked((int)0x80070057);
            }
            catch (Exception ex)
            {
                return ex.HResult;
            }
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
        private static int GetSourceCount(IntPtr thisPtr, uint* count)
        {
            try
            {
                if (count is not null) *count = (uint)GetNode(thisPtr).Sources.Length;
                return 0;
            }
            catch (Exception ex)
            {
                if (count is not null) *count = 0;
                return ex.HResult;
            }
        }
    }
}

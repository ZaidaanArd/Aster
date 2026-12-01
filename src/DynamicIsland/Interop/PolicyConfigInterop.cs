using System.Runtime.InteropServices;

namespace DynamicIsland.Interop;

internal enum AudioDeviceRole
{
    Console = 0,
    Multimedia = 1,
    Communications = 2
}

/// <summary>
/// Undocumented but stable Windows Core Audio policy COM interface used to
/// switch the default playback device without administrator privileges.
/// </summary>
internal static class PolicyConfigInterop
{
    [ComImport]
    [Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    private sealed class PolicyConfigClient
    {
    }

    [ComImport]
    [Guid("F8679F50-850A-41CF-9C72-430F290290C8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPolicyConfig
    {
        [PreserveSig]
        int GetMixFormat(
            [MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
            IntPtr ppFormat);

        [PreserveSig]
        int GetDeviceFormat(
            [MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
            int bDefault,
            IntPtr ppFormat);

        [PreserveSig]
        int ResetDeviceFormat(
            [MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName);

        [PreserveSig]
        int SetDeviceFormat(
            [MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
            IntPtr pEndpointFormat,
            IntPtr mixFormat);

        [PreserveSig]
        int GetProcessingPeriod(
            [MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
            int bDefault,
            IntPtr pmftDefaultPeriod,
            IntPtr pmftMinimumPeriod);

        [PreserveSig]
        int SetProcessingPeriod(
            [MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
            IntPtr pmftPeriod);

        [PreserveSig]
        int GetShareMode(
            [MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
            IntPtr pMode);

        [PreserveSig]
        int SetShareMode(
            [MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
            IntPtr mode);

        [PreserveSig]
        int GetPropertyValue(
            [MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
            IntPtr key,
            IntPtr pv);

        [PreserveSig]
        int SetPropertyValue(
            [MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
            IntPtr key,
            IntPtr pv);

        [PreserveSig]
        int SetDefaultEndpoint(
            [MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
            AudioDeviceRole eRole);

        [PreserveSig]
        int SetEndpointVisibility(
            [MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName,
            int bVisible);
    }

    public static bool TrySetDefaultPlaybackDevice(string deviceId)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            return false;
        }

        object? client = null;
        try
        {
            client = new PolicyConfigClient();
            if (client is not IPolicyConfig policy)
            {
                return false;
            }

            var hrConsole = policy.SetDefaultEndpoint(deviceId, AudioDeviceRole.Console);
            var hrMultimedia = policy.SetDefaultEndpoint(deviceId, AudioDeviceRole.Multimedia);
            _ = policy.SetDefaultEndpoint(deviceId, AudioDeviceRole.Communications);

            return hrConsole == 0 || hrMultimedia == 0;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (client is not null && Marshal.IsComObject(client))
            {
                try
                {
                    Marshal.ReleaseComObject(client);
                }
                catch
                {
                    // Ignore COM release errors.
                }
            }
        }
    }
}

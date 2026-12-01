using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace DynamicIsland.Services;

/// <summary>Reads and switches the Windows app/system light-dark mode (same keys as Settings → Personalization → Colors).</summary>
public static class SystemThemeService
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private static readonly IntPtr HwndBroadcast = new(0xFFFF);
    private const uint WmSettingChange = 0x001A;
    private const uint SmtoAbortIfHung = 0x0002;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(
        IntPtr hWnd,
        uint msg,
        UIntPtr wParam,
        string lParam,
        uint fuFlags,
        uint uTimeout,
        out UIntPtr lpdwResult);

    public static bool IsDarkMode()
    {
        using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
        return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
    }

    /// <summary>Switches apps and the system shell; the broadcast runs off the UI thread so a hung window can't stall Aster.</summary>
    public static Task SetDarkModeAsync(bool dark) => Task.Run(() =>
    {
        using (var key = Registry.CurrentUser.CreateSubKey(PersonalizeKey))
        {
            var value = dark ? 0 : 1;
            key.SetValue("AppsUseLightTheme", value, RegistryValueKind.DWord);
            key.SetValue("SystemUsesLightTheme", value, RegistryValueKind.DWord);
        }

        SendMessageTimeout(HwndBroadcast, WmSettingChange, UIntPtr.Zero, "ImmersiveColorSet", SmtoAbortIfHung, 500, out _);
    });
}

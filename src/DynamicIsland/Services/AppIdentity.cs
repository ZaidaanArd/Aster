using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows.Media;
using DynamicIsland.Interop;

namespace DynamicIsland.Services;

public sealed record AppInfo(string Name, ImageSource? Icon);

/// <summary>
/// Resolves friendly app names (and icons, on the UI thread) from AppUserModelIDs,
/// executable paths, or package family names. Results are cached for the session.
/// </summary>
public static class AppIdentity
{
    private static readonly ConcurrentDictionary<string, AppInfo> Cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Name + icon for an AppUserModelID. Call on the UI (STA) thread.</summary>
    public static AppInfo FromAumid(string aumid)
    {
        if (string.IsNullOrWhiteSpace(aumid))
        {
            return new AppInfo("Notification", null);
        }

        return Cache.GetOrAdd("aumid:" + aumid, _ =>
        {
            var (name, icon) = ShellItemInterop.Resolve(@"shell:AppsFolder\" + aumid, 64);
            return new AppInfo(string.IsNullOrWhiteSpace(name) ? PrettifyId(aumid) : name!, icon);
        });
    }

    /// <summary>Icon for an executable path (UI thread; cached).</summary>
    public static ImageSource? IconForExecutable(string path)
    {
        return Cache.GetOrAdd("exe:" + path, _ =>
        {
            var (_, icon) = ShellItemInterop.Resolve(path, 32);
            return new AppInfo(NameFromExecutable(path), icon);
        }).Icon;
    }

    /// <summary>Friendly name for an executable path. Safe on any thread.</summary>
    public static string NameFromExecutable(string path)
    {
        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            if (!string.IsNullOrWhiteSpace(info.FileDescription))
            {
                return info.FileDescription.Trim();
            }

            if (!string.IsNullOrWhiteSpace(info.ProductName))
            {
                return info.ProductName.Trim();
            }
        }
        catch
        {
            // File may be gone or inaccessible.
        }

        return Path.GetFileNameWithoutExtension(path);
    }

    /// <summary>Friendly name for a package family name such as "Microsoft.WindowsCamera_8wekyb3d8bbwe".</summary>
    public static string NameFromPackageFamily(string familyName) => PrettifyId(familyName);

    /// <summary>Turns "com.squirrel.Discord.Discord" or "Microsoft.WindowsCamera_8wekyb3d8bbwe" into "Discord" / "Windows Camera".</summary>
    public static string PrettifyId(string id)
    {
        var value = id;
        var bang = value.IndexOf('!');
        if (bang > 0)
        {
            value = value[..bang];
        }

        var underscore = value.IndexOf('_');
        if (underscore > 0)
        {
            value = value[..underscore];
        }

        if (value.Contains('\\') || value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            value = Path.GetFileNameWithoutExtension(value);
        }
        else
        {
            var parts = value.Split('.', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length > 0)
            {
                value = parts[^1];
            }
        }

        var builder = new StringBuilder(value.Length + 4);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (i > 0 && char.IsUpper(c) && char.IsLower(value[i - 1]))
            {
                builder.Append(' ');
            }

            builder.Append(c);
        }

        var result = builder.ToString().Trim();
        return result.Length == 0 ? id : result;
    }
}

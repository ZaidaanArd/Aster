using System.Windows.Input;
using DynamicIsland.Controls;
using DynamicIsland.Services;
using Xunit;

namespace DynamicIsland.Tests;

public class GameWatcherTests
{
    [Theory]
    [InlineData(@"C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight\hollow_knight.exe")]
    [InlineData(@"D:\SteamLibrary\steamapps\common\Stardew Valley\Stardew Valley.exe")]
    [InlineData(@"C:\Program Files\Epic Games\Fortnite\FortniteGame\Binaries\Win64\FortniteClient-Win64-Shipping.exe")]
    [InlineData(@"C:\Riot Games\VALORANT\live\ShooterGame\Binaries\Win64\VALORANT-Win64-Shipping.exe")]
    [InlineData(@"C:\Users\me\AppData\Local\Roblox\Versions\version-abc\RobloxPlayerBeta.exe")]
    [InlineData(@"C:\XboxGames\Forza Horizon 5\Content\ForzaHorizon5.exe")]
    [InlineData(@"E:\Games\osu!\osu!.exe")]
    public void Games_AreRecognised(string path) => Assert.True(GameWatcher.IsGamePath(path));

    [Theory]
    [InlineData(@"C:\Program Files (x86)\Steam\steam.exe")]
    [InlineData(@"C:\Program Files (x86)\Steam\bin\cef\cef.win7x64\steamwebhelper.exe")]
    [InlineData(@"C:\Program Files (x86)\Epic Games\Launcher\Portal\Binaries\Win64\EpicGamesLauncher.exe")]
    [InlineData(@"C:\Riot Games\Riot Client\RiotClientServices.exe")]
    [InlineData(@"C:\Users\me\AppData\Local\Roblox\Versions\version-abc\RobloxPlayerLauncher.exe")]
    [InlineData(@"C:\Program Files\Google\Chrome\Application\chrome.exe")]
    [InlineData(@"C:\Windows\explorer.exe")]
    [InlineData("")]
    [InlineData(null)]
    public void Launchers_AndOtherApps_AreNot(string? path) => Assert.False(GameWatcher.IsGamePath(path));

    [Theory]
    [InlineData(@"C:\Roblox\Versions\v\RobloxPlayerBeta.exe", "Roblox")]
    [InlineData(@"C:\Riot Games\VALORANT\live\VALORANT-Win64-Shipping.exe", "VALORANT")]
    public void FriendlyNames(string path, string expected) => Assert.Equal(expected, GameWatcher.FriendlyName(path));

    [Theory]
    [InlineData(80, "1h 20m")]
    [InlineData(120, "2h")]
    [InlineData(7, "7m")]
    [InlineData(0.2, "1m")]
    public void PlayedTime_IsShort(double minutes, string expected) =>
        Assert.Equal(expected, IslandView.DescribePlayed(TimeSpan.FromMinutes(minutes)));
}

public class DownloadWatcherTests
{
    [Theory]
    [InlineData("setup.exe.crdownload", "setup.exe")]
    [InlineData("Photos.zip.part", "Photos.zip")]
    [InlineData("movie.mkv.opdownload", "movie.mkv")]
    [InlineData("report.PDF.CRDOWNLOAD", "report.PDF")]
    public void FinalName_DropsTheBrowserExtension(string temp, string expected)
    {
        Assert.True(DownloadWatcher.IsTempName(temp));
        Assert.Equal(expected, DownloadWatcher.FinalNameFor(temp));
    }

    [Theory]
    [InlineData("Unconfirmed 123456.crdownload")]
    [InlineData("k3Jd9x.part")]
    public void UndecidedNames_HaveNoFinalNameYet(string temp)
    {
        Assert.True(DownloadWatcher.IsTempName(temp));
        Assert.Null(DownloadWatcher.FinalNameFor(temp));
    }

    [Theory]
    [InlineData("setup.exe")]
    [InlineData("notes.txt")]
    [InlineData(".crdownload")]
    [InlineData("partial.docx")]
    public void FinishedFiles_AreNotTemp(string name) => Assert.False(DownloadWatcher.IsTempName(name));

    [Theory]
    [InlineData(512, "512 B")]
    [InlineData(2048, "2 KB")]
    [InlineData(3L * 1024 * 1024 + 300 * 1024, "3.3 MB")]
    [InlineData(250L * 1024 * 1024, "250 MB")]
    [InlineData(5L * 1024 * 1024 * 1024 / 2, "2.5 GB")]
    public void Sizes_ReadNaturally(long bytes, string expected) =>
        Assert.Equal(expected, DownloadWatcher.FormatSize(bytes).Replace(',', '.'));

    [Fact]
    public void LongNames_KeepTheirEnd()
    {
        var shortened = IslandView.ShortenFileName("a-very-long-installer-name-x64.exe", 22);
        Assert.Equal(22, shortened.Length);
        Assert.EndsWith("x64.exe", shortened);
        Assert.Contains("\u2026", shortened);
        Assert.Equal("short.zip", IslandView.ShortenFileName("short.zip", 22));
    }
}

public class HotkeyTests
{
    [Theory]
    [InlineData("Ctrl+Alt+Space", ModifierKeys.Control | ModifierKeys.Alt, Key.Space)]
    [InlineData("ctrl + shift + m", ModifierKeys.Control | ModifierKeys.Shift, Key.M)]
    [InlineData("Win+Alt+5", ModifierKeys.Windows | ModifierKeys.Alt, Key.D5)]
    [InlineData("Alt+F9", ModifierKeys.Alt, Key.F9)]
    [InlineData("Ctrl+Alt+,", ModifierKeys.Control | ModifierKeys.Alt, Key.OemComma)]
    public void Parse(string text, ModifierKeys modifiers, Key key)
    {
        Assert.True(HotkeyGesture.TryParse(text, out var gesture));
        Assert.Equal(modifiers, gesture!.Modifiers);
        Assert.Equal(key, gesture.Key);
    }

    [Theory]
    [InlineData("Ctrl+Alt+Space")]
    [InlineData("Ctrl+Shift+M")]
    [InlineData("Alt+Win+5")]
    [InlineData("Ctrl+Alt+,")]
    public void Format_RoundTrips(string text)
    {
        Assert.True(HotkeyGesture.TryParse(text, out var gesture));
        Assert.True(HotkeyGesture.TryParse(gesture!.ToString(), out var again));
        Assert.Equal(gesture, again);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Space")]
    [InlineData("Shift+A")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Ctrl+A+B")]
    [InlineData("Ctrl+Banana")]
    public void Rejects_UnsafeOrBrokenKeys(string text) => Assert.False(HotkeyGesture.TryParse(text, out _));

    [Fact]
    public void NativeCodes()
    {
        Assert.True(HotkeyGesture.TryParse("Ctrl+Alt+N", out var gesture));
        Assert.Equal(0x0003u, gesture!.NativeModifiers);
        Assert.Equal(0x4Eu, gesture.VirtualKey);
    }

    [Fact]
    public void Defaults_AndSwitchedOff()
    {
        var settings = new AppSettings();
        Assert.Equal("Ctrl+Alt+I", HotkeyActions.Resolve(settings, HotkeyActions.Toggle));
        settings.Hotkeys[HotkeyActions.Toggle] = string.Empty;
        Assert.Equal(string.Empty, HotkeyActions.Resolve(settings, HotkeyActions.Toggle));
        foreach (var (_, _, keys) in HotkeyActions.All)
        {
            Assert.True(HotkeyGesture.TryParse(keys, out _));
        }
    }
}

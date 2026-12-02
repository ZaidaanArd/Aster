using DynamicIsland.Services;
using Xunit;

namespace DynamicIsland.Tests;

public class LrcParserTests
{
    [Fact]
    public void ParsesTimestamps_AndSortsLines()
    {
        var lines = LyricsService.ParseLrc("[00:15.50]Second\n[00:03.20]First\n[01:02]Third");

        Assert.Equal(new[] { "First", "Second", "Third" }, lines.Select(l => l.Text));
        Assert.Equal(3.2, lines[0].TimeSeconds, 3);
        Assert.Equal(15.5, lines[1].TimeSeconds, 3);
        Assert.Equal(62.0, lines[2].TimeSeconds, 3);
    }

    [Fact]
    public void RepeatedChorus_WithSeveralTimestamps_BecomesSeveralLines()
    {
        var lines = LyricsService.ParseLrc("[00:10.00][00:40.00][01:10.00]Chorus line");

        Assert.Equal(3, lines.Count);
        Assert.All(lines, l => Assert.Equal("Chorus line", l.Text));
        Assert.Equal(new[] { 10.0, 40.0, 70.0 }, lines.Select(l => l.TimeSeconds));
    }

    [Theory]
    [InlineData("[00:01.5]x", 1.5)]
    [InlineData("[00:01.50]x", 1.5)]
    [InlineData("[00:01.500]x", 1.5)]
    [InlineData("[00:01:25]x", 1.25)]
    public void FractionLengths_AreInterpretedCorrectly(string lrc, double expected)
    {
        Assert.Equal(expected, LyricsService.ParseLrc(lrc).Single().TimeSeconds, 3);
    }

    [Fact]
    public void SkipsMetadata_AndEmptyLines()
    {
        var lines = LyricsService.ParseLrc("[ar:Someone]\n[ti:Song]\n\n[00:05.00]   \n[00:06.00]Real line\r\n");

        Assert.Single(lines);
        Assert.Equal("Real line", lines[0].Text);
    }
}

public class NotificationParserTests
{
    [Fact]
    public void ToastGeneric_TakesTitleAndBody()
    {
        const string xml = "<toast><visual><binding template='ToastGeneric'><text>Sarah</text><text>See you at 7?</text></binding></visual></toast>";

        Assert.True(NotificationService.TryParse(xml, out var title, out var body, out var image));
        Assert.Equal("Sarah", title);
        Assert.Equal("See you at 7?", body);
        Assert.Null(image);
    }

    [Fact]
    public void ExtraTexts_AreJoinedIntoTheBody_AndWhitespaceIsNormalised()
    {
        const string xml = "<toast><visual><binding template='ToastGeneric'><text>Build</text><text>  Passed \n in 2m </text><text>main</text></binding></visual></toast>";

        Assert.True(NotificationService.TryParse(xml, out var title, out var body, out _));
        Assert.Equal("Build", title);
        Assert.Equal("Passed in 2m \u00B7 main", body);
    }

    [Fact]
    public void LegacyTemplate_StillParses()
    {
        const string xml = "<toast><visual><binding template='ToastText02'><text id='1'>Reminder</text><text id='2'>Stand up</text></binding></visual></toast>";

        Assert.True(NotificationService.TryParse(xml, out var title, out var body, out _));
        Assert.Equal("Reminder", title);
        Assert.Equal("Stand up", body);
    }

    [Fact]
    public void LogoOverride_PointingToMissingFile_IsIgnored()
    {
        const string xml = "<toast><visual><binding template='ToastGeneric'><text>Hi</text><image placement='appLogoOverride' src='file:///C:/definitely/missing/avatar.png'/></binding></visual></toast>";

        Assert.True(NotificationService.TryParse(xml, out _, out _, out var image));
        Assert.Null(image);
    }

    [Theory]
    [InlineData("not xml at all")]
    [InlineData("<toast><visual></visual></toast>")]
    [InlineData("<toast><visual><binding template='ToastGeneric'><text>   </text></binding></visual></toast>")]
    public void UnusablePayloads_AreRejected(string xml)
    {
        Assert.False(NotificationService.TryParse(xml, out _, out _, out _));
    }
}

public class AppIdentityTests
{
    [Theory]
    [InlineData("com.squirrel.Discord.Discord", "Discord")]
    [InlineData("Microsoft.WindowsCamera_8wekyb3d8bbwe", "Windows Camera")]
    [InlineData("5319275A.WhatsAppDesktop_cv1g1gvanyjgm!App", "Whats App Desktop")]
    [InlineData(@"C:\Program Files\Zoom\Zoom.exe", "Zoom")]
    public void PrettifyId_ProducesReadableNames(string id, string expected)
    {
        Assert.Equal(expected, AppIdentity.PrettifyId(id));
    }
}

public class LyricsOffsetFormatTests
{
    [Theory]
    [InlineData(0, "0.0s")]
    [InlineData(0.004, "0.0s")]
    [InlineData(0.5, "+0.5s")]
    [InlineData(-1.25, "-1.25s")]
    [InlineData(2, "+2.0s")]
    public void FormatOffset_IsSignedAndCompact(double seconds, string expected)
    {
        Assert.Equal(expected, LyricsService.FormatOffset(seconds));
    }
}

using System.Windows.Media;
using DynamicIsland.Services;
using Xunit;

namespace DynamicIsland.Tests;

public class ClipboardSmartTests
{
    [Theory]
    [InlineData("https://github.com/ZaidaanArd/Aster", "github.com", "/ZaidaanArd/Aster")]
    [InlineData("  http://example.org  ", "example.org", null)]
    [InlineData("www.youtube.com/watch?v=abc", "youtube.com", "/watch?v=abc")]
    public void Links_AreRecognised(string text, string label, string? detail)
    {
        var s = ClipboardSmart.Classify(text);

        Assert.NotNull(s);
        Assert.Equal(ClipKind.Link, s!.Kind);
        Assert.Equal(label, s.Label);
        Assert.Equal(detail, s.Detail);
        Assert.StartsWith("http", s.Value);
    }

    [Theory]
    [InlineData("ftp://files.example.org/a.zip")]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///C:/Windows/notepad.exe")]
    [InlineData("see https://example.org for more")]
    [InlineData("https://example.org\nsecond line")]
    public void OnlyWebLinks_OnTheirOwn_AreOffered(string text)
    {
        Assert.Null(ClipboardSmart.Classify(text));
    }

    [Theory]
    [InlineData("#F6A6C8", "#F6A6C8", "rgb(246, 166, 200)", 255, 246, 166, 200)]
    [InlineData("#abc", "#AABBCC", "rgb(170, 187, 204)", 255, 170, 187, 204)]
    [InlineData("#00000080", "#00000080", "rgba(0, 0, 0, 0.5)", 128, 0, 0, 0)]
    public void HexColours_ShowTheSwatch_AndOfferRgb(string text, string label, string rgb, byte a, byte r, byte g, byte b)
    {
        var s = ClipboardSmart.Classify(text);

        Assert.NotNull(s);
        Assert.Equal(ClipKind.Color, s!.Kind);
        Assert.Equal(label, s.Label);
        Assert.Equal(rgb, s.Value);
        Assert.Equal(Color.FromArgb(a, r, g, b), s.Swatch);
    }

    [Fact]
    public void RgbColours_OfferHex()
    {
        var s = ClipboardSmart.Classify("rgb(246, 166, 200)");

        Assert.NotNull(s);
        Assert.Equal(ClipKind.Color, s!.Kind);
        Assert.Equal("#F6A6C8", s.Value);
    }

    [Theory]
    [InlineData("12*8+5", "101")]
    [InlineData("12 × 8 + 5 =", "101")]
    [InlineData("3 x 4", "12")]
    [InlineData("(2+3)*4", "20")]
    [InlineData("2^3^2", "512")]
    [InlineData("100 - 25", "75")]
    [InlineData("-5+3", "-2")]
    [InlineData("200*15%", "30")]
    [InlineData("1,000+250", "1250")]
    [InlineData("0.1+0.2", "0.3")]
    [InlineData("10/4", "2.5")]
    public void Sums_AreWorkedOut(string text, string answer)
    {
        var s = ClipboardSmart.Classify(text);

        Assert.NotNull(s);
        Assert.Equal(ClipKind.Math, s!.Kind);
        Assert.Equal("= " + answer, s.Label);
        Assert.Equal(answer, s.Value);
    }

    [Theory]
    [InlineData("42")]
    [InlineData("2026-12-11")]
    [InlineData("12/05/2026")]
    [InlineData("0812-3456")]
    [InlineData("+62 812 3456 789")]
    [InlineData("10-20")]
    [InlineData("1920x1080")]
    [InlineData("1.2.3")]
    [InlineData("192.168.1.1")]
    [InlineData("7/0")]
    [InlineData("1,5*2")]
    [InlineData("(2+3")]
    [InlineData("50%")]
    [InlineData("hello world")]
    [InlineData("")]
    public void ThingsThatOnlyLookLikeSums_AreLeftAlone(string text)
    {
        Assert.Null(ClipboardSmart.Classify(text));
    }
}

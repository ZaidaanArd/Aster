using System.Windows.Media;
using System.Windows.Media.Imaging;
using DynamicIsland.Services;
using Xunit;

namespace DynamicIsland.Tests;

public class ArtworkAccentTests
{
    private static BitmapSource SolidImage(Func<int, int, Color> pixel, int size = 32)
    {
        var stride = size * 4;
        var data = new byte[stride * size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var c = pixel(x, y);
                var i = y * stride + x * 4;
                data[i] = c.B;
                data[i + 1] = c.G;
                data[i + 2] = c.R;
                data[i + 3] = 255;
            }
        }

        var bitmap = BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, data, stride);
        bitmap.Freeze();
        return bitmap;
    }

    [Fact]
    public void MonochromeCover_GetsNeutralSilver_NotPink()
    {
        var accent = StaThread.Run(() => ArtworkAccent.Extract(SolidImage((x, y) =>
        {
            var v = (byte)((x + y) * 4);
            return Color.FromRgb(v, v, v);
        })));

        Assert.NotEqual(ArtworkAccent.Fallback, accent);
        Assert.True(Math.Max(accent.R, Math.Max(accent.G, accent.B)) - Math.Min(accent.R, Math.Min(accent.G, accent.B)) < 40,
            $"Expected a near-neutral accent but got {accent}");
        Assert.True(ArtworkAccent.IsLight(accent));
    }

    [Fact]
    public void ColorfulCover_KeepsItsHue()
    {
        var accent = StaThread.Run(() => ArtworkAccent.Extract(SolidImage((_, _) => Color.FromRgb(40, 90, 220))));

        Assert.True(accent.B > accent.R && accent.B > accent.G, $"Expected a blue accent but got {accent}");
    }

    [Fact]
    public void NoArtwork_UsesFallback()
    {
        Assert.Equal(ArtworkAccent.Fallback, ArtworkAccent.Extract(null));
    }

    [Theory]
    [InlineData(255, 255, 255, true)]
    [InlineData(215, 219, 227, true)]
    [InlineData(20, 20, 30, false)]
    [InlineData(40, 60, 200, false)]
    public void IsLight_PicksGlyphContrast(byte r, byte g, byte b, bool light)
    {
        Assert.Equal(light, ArtworkAccent.IsLight(Color.FromRgb(r, g, b)));
    }
}

public class TimerServiceTests
{
    [Fact]
    public void Start_CountsDownFromTheGivenMinutes()
    {
        StaThread.Run(() =>
        {
            var service = new TimerService();
            var timer = service.Start("Tea", 3);

            Assert.Equal("Tea", timer.Name);
            Assert.InRange(timer.Remaining.TotalSeconds, 175, 180);
            Assert.Same(timer, service.Soonest);
            service.Dispose();
        });
    }

    [Fact]
    public void Adjust_NeverGoesBelowTenSeconds_AndCanExtend()
    {
        StaThread.Run(() =>
        {
            var service = new TimerService();
            var timer = service.Start("Noodles", 3);

            service.Adjust(timer, TimeSpan.FromMinutes(-10));
            Assert.InRange(timer.Remaining.TotalSeconds, 9, 10.5);

            service.Adjust(timer, TimeSpan.FromMinutes(5));
            Assert.InRange(timer.Remaining.TotalMinutes, 5.0, 5.2);
            Assert.True(timer.Duration >= timer.Remaining);
            service.Dispose();
        });
    }

    [Fact]
    public void Pause_FreezesRemaining_AndSoonestPrefersRunningTimers()
    {
        StaThread.Run(() =>
        {
            var service = new TimerService();
            var paused = service.Start("Short", 1);
            var running = service.Start("Long", 20);
            service.TogglePause(paused);

            var before = paused.Remaining;
            Thread.Sleep(120);
            Assert.Equal(before, paused.Remaining);
            Assert.Same(running, service.Soonest);

            service.Cancel(running);
            Assert.Same(paused, service.Soonest);
            service.Dispose();
        });
    }
}

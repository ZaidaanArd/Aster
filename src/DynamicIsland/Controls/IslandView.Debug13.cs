#if DEBUG
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DynamicIsland.Services;

namespace DynamicIsland.Controls;

/// <summary>Debug builds only: the 0.13 states (charging, glow, antics, downloads, games, OCR…).</summary>
public partial class IslandView
{
    public void DebugCharge(int percent) => ShowChargingToast(percent);

    /// <summary>A notification from a real app, so its icon colour drives the glow.</summary>
    public void DebugGlow(string app)
    {
        var (aumid, title, body) = app.ToLowerInvariant() switch
        {
            "whatsapp" => ("5319275A.WhatsAppDesktop_cv1g1gvanyjgm!App", "Rina", "Udah sampai? Aku tunggu di depan ya"),
            "discord" => ("com.squirrel.Discord.Discord", "#general", "Mabar jam 8?"),
            "spotify" => ("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", "Spotify", "New release from an artist you follow"),
            _ => ("MSEdge", "Microsoft Edge", "Your download is ready")
        };
        EnqueueNotification(new IslandNotification(9300, aumid, title, body, null, DateTime.Now));
    }

    public void DebugAntic(string name)
    {
        var antic = name.ToLowerInvariant() switch
        {
            "yawn" => MascotAntic.Yawn,
            "fly" => MascotAntic.Fly,
            "peek" => MascotAntic.Peek,
            _ => MascotAntic.LookAround
        };
        DebugShowIdleEyes();
        RunAfter(400, () => PlayAntic(antic));
    }

    /// <summary>Opens the music panel and plays the slide-in as if a song was skipped.</summary>
    public void DebugSkip(bool forward)
    {
        if (!_expanded)
        {
            _expandModeOverride = PanelMode.Music;
            SetExpanded(true);
        }
        else
        {
            SetMode(PanelMode.Music);
        }

        RunAfter(500, () =>
        {
            NoteSkip(forward);
            AnimateTrackChange();
        });
    }

    /// <summary>A fake download in %TEMP%: grows for a few seconds, then gets its final name.</summary>
    public async void DebugDownload()
    {
        if (_downloadWatcher is null)
        {
            DebugLog.Write("debug: downloads are off in Settings");
            return;
        }

        var folder = Path.Combine(Path.GetTempPath(), "aster-debug", "downloads");
        Directory.CreateDirectory(folder);
        _downloadWatcher.Watch(folder);
        var final = Path.Combine(folder, "aster-demo-setup-x64.exe");
        var temp = final + ".crdownload";
        File.Delete(final);
        File.Delete(temp);

        var chunk = new byte[3 * 1024 * 1024];
        await using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
        {
            for (var i = 0; i < 14; i++)
            {
                await stream.WriteAsync(chunk);
                await stream.FlushAsync();
                await Task.Delay(500);
            }
        }

        File.Move(temp, final);
    }

    public void DebugGame(bool start)
    {
        if (_gameWatcher is null)
        {
            DebugLog.Write("debug: game mode is off in Settings");
            return;
        }

        if (start)
        {
            _gameWatcher.StartManual("Roblox", DateTime.Now.AddMinutes(-80), manual: false);
            // Something comes in mid-game; it should wait for the round-up.
            RunAfter(1500, () => EnqueueNotification(new IslandNotification(
                9400, "5319275A.WhatsAppDesktop_cv1g1gvanyjgm!App", "Rina", "Udah selesai mainnya?", null, DateTime.Now)));
        }
        else
        {
            _gameWatcher.EndSession();
        }
    }

    /// <summary>A screenshot with words in it, to try "Copy text".</summary>
    public void DebugOcr(bool press = false)
    {
        if (press)
        {
            DebugPressNotificationAction();
            return;
        }

        var path = DebugTextImage();
        ReadScreenshotText(path);
        EnqueueNotification(new IslandNotification(
            -1,
            "Aster.Screenshot",
            "Screenshot captured",
            "Drag to share \u00B7 Click to open",
            path,
            DateTime.Now,
            NotificationKind.Screenshot));
    }

    public void DebugHotkey(string action) => RunHotkey(action);

    private bool _debugQuiet;

    /// <summary>Pretend nothing is going on (no music, prayer, timers) so the idle mascot can show.</summary>
    public void DebugQuiet(bool quiet)
    {
        _debugQuiet = quiet;
        UpdateCompactVisual(animate: true);
        UpdateBubble();
        SetClockText();
    }

    public void DebugPicker(bool cancel)
    {
        if (cancel)
        {
            ColorPicker.DebugCancel();
        }
        else
        {
            StartColorPicker();
        }
    }

    /// <summary>Presses the chip on the current peek ("Copy text").</summary>
    public void DebugPressNotificationAction() =>
        OnNotificationActionClick(NotificationActionButton, new RoutedEventArgs());

    /// <summary>Hides header items for this run only (not saved): "header date,wifi" or "header reset".</summary>
    public void DebugHeader(string ids)
    {
        _settings.Current.HiddenHeaderItems.Clear();
        if (ids != "reset")
        {
            _settings.Current.HiddenHeaderItems.AddRange(ids.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }

        ApplyHeaderVisibility();
        if (!_expanded)
        {
            Wake();
            SetExpanded(true);
        }
    }

    public void DebugExpand(string mode)
    {
        var target = mode.ToLowerInvariant() switch
        {
            "shelf" => PanelMode.Shelf,
            "focus" => PanelMode.Focus,
            _ => PanelMode.Music
        };
        if (_expanded)
        {
            SetMode(target);
            return;
        }

        Wake();
        _expandModeOverride = target;
        SetExpanded(true);
    }

    private static string DebugTextImage()
    {
        var path = Path.Combine(Path.GetTempPath(), "aster-debug-text.png");
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, 900, 300));
            var typeface = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            var lines = new[]
            {
                "Meeting notes - Tuesday",
                "Ship the island update before Friday.",
                "Order: 2x coffee, 1x croissant. Total 58.000"
            };
            for (var i = 0; i < lines.Length; i++)
            {
                var text = new FormattedText(lines[i], CultureInfo.InvariantCulture, FlowDirection.LeftToRight, typeface, i == 0 ? 40 : 30, Brushes.Black, 1.0);
                dc.DrawText(text, new Point(40, 40 + i * 70));
            }
        }

        var bitmap = new RenderTargetBitmap(900, 300, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using (var stream = File.Create(path))
        {
            encoder.Save(stream);
        }

        return path;
    }
}
#endif

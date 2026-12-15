#if DEBUG
using System.IO;
using System.Windows.Threading;
using DynamicIsland.Controls;

namespace DynamicIsland.Services;

/// <summary>
/// Debug builds only: the same states as the tray's Debug menu, but driven by writing one line to
/// <c>%TEMP%\aster-debug\command.txt</c>, so they can be checked without touching the mouse.
/// The file is read and deleted every half second. Not compiled into Release.
/// </summary>
public sealed class DebugCommands
{
    private readonly IslandView _island;
    private readonly DispatcherTimer _timer;
    private readonly string _file;

    public DebugCommands(IslandView island)
    {
        _island = island;
        var dir = Path.Combine(Path.GetTempPath(), "aster-debug");
        Directory.CreateDirectory(dir);
        _file = Path.Combine(dir, "command.txt");
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _timer.Tick += (_, _) => Poll();
        _timer.Start();
    }

    private void Poll()
    {
        if (!File.Exists(_file))
        {
            return;
        }

        string line;
        try
        {
            line = File.ReadAllText(_file).Trim();
            File.Delete(_file);
        }
        catch
        {
            return;
        }

        try
        {
            Run(line);
            DebugLog.Write($"debug: ran '{line}'");
        }
        catch (Exception ex)
        {
            DebugLog.Write($"debug: '{line}' failed {ex.Message}");
        }
    }

    public void Run(string line)
    {
        var space = line.IndexOf(' ');
        var verb = (space < 0 ? line : line[..space]).ToLowerInvariant();
        var arg = space < 0 ? string.Empty : line[(space + 1)..].Trim();

        switch (verb)
        {
            case "mood":
                _island.DebugMood(ParseMood(arg));
                break;
            case "eyes":
                _island.DebugShowIdleEyes();
                break;
            case "sleep":
                _island.DebugShowIdleEyes(asleep: true);
                break;
            case "inbox":
                RunInbox(arg.ToLowerInvariant());
                break;
            case "surprise":
                _island.DebugSurprise();
                break;
            case "welcome":
                _island.DebugWelcomeBack();
                break;
            case "drop":
                _island.DebugDropFace(gulp: arg != "refuse");
                break;
            case "clip":
                _island.DebugSmartClipboard(arg);
                break;
            case "collapse":
                _island.DebugCollapse();
                break;
            case "charge":
                _island.DebugCharge(int.TryParse(arg, out var percent) ? percent : 67);
                break;
            case "glow":
                _island.DebugGlow(arg);
                break;
            case "antic":
                _island.DebugAntic(arg);
                break;
            case "skip":
                _island.DebugSkip(forward: arg != "prev");
                break;
            case "download":
                _island.DebugDownload();
                break;
            case "game":
                _island.DebugGame(start: arg != "end");
                break;
            case "ocr":
                _island.DebugOcr(press: arg == "copy");
                break;
            case "quiet":
                _island.DebugQuiet(arg != "off");
                break;
            case "picker":
                _island.DebugPicker(cancel: arg == "cancel");
                break;
            case "hotkey":
                _island.DebugHotkey(arg);
                break;
            case "header":
                _island.DebugHeader(arg);
                break;
            case "expand":
                _island.DebugExpand(arg);
                break;
        }
    }

    private void RunInbox(string arg)
    {
        switch (arg)
        {
            case "fill":
                _island.DebugFillInbox();
                break;
            case "clear":
                _island.DebugClearInbox();
                break;
            case "close":
                _island.DebugCloseInbox();
                break;
            case "messages":
                _island.DebugOpenInbox(InboxFilter.Messages);
                break;
            case "screenshots":
                _island.DebugOpenInbox(InboxFilter.Screenshots);
                break;
            case "reminders":
                _island.DebugOpenInbox(InboxFilter.Reminders);
                break;
            default:
                _island.DebugOpenInbox();
                break;
        }
    }

    public static MascotMood? ParseMood(string name) => name.ToLowerInvariant() switch
    {
        "rain" => MascotMood.Rain,
        "storm" => MascotMood.Storm,
        "hot" => MascotMood.Hot,
        "night" => MascotMood.ClearNight,
        "fog" => MascotMood.Fog,
        _ => null
    };
}
#endif

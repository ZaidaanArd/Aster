using System.Drawing;
using Forms = System.Windows.Forms;

namespace DynamicIsland.Services;

public sealed class TrayService : IDisposable
{
    private readonly MainWindow _window;
    private readonly SettingsService _settings;
    private readonly Action _exit;
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Forms.ToolStripMenuItem _showHideItem;
    private readonly Forms.ToolStripMenuItem _startWithWindowsItem;
    private readonly Forms.ToolStripMenuItem _floatingItem;
    private readonly Forms.ToolStripMenuItem _minimalItem;
    private readonly Forms.ToolStripMenuItem _mascotItem;
    private readonly Forms.ToolStripMenuItem _fullscreenItem;
    private readonly Icon _icon;

    public TrayService(MainWindow window, SettingsService settings, Action exit)
    {
        _window = window;
        _settings = settings;
        _exit = exit;

        var menu = new Forms.ContextMenuStrip();
        menu.Opening += (_, _) => Refresh();

        _showHideItem = new Forms.ToolStripMenuItem("Hide Aster");
        _showHideItem.Click += (_, _) =>
        {
            _window.ToggleVisibility();
            Refresh();
        };
        menu.Items.Add(_showHideItem);
        menu.Items.Add(new Forms.ToolStripSeparator());

        _startWithWindowsItem = new Forms.ToolStripMenuItem("Start with Windows")
        {
            CheckOnClick = true
        };
        _startWithWindowsItem.Click += (_, _) =>
            _window.SetStartWithWindows(_startWithWindowsItem.Checked);
        menu.Items.Add(_startWithWindowsItem);

        _floatingItem = new Forms.ToolStripMenuItem("Floating island")
        {
            CheckOnClick = true
        };
        _floatingItem.Click += (_, _) => _window.SetFloatingIsland(_floatingItem.Checked);
        menu.Items.Add(_floatingItem);

        _minimalItem = new Forms.ToolStripMenuItem("Minimal notch")
        {
            CheckOnClick = true
        };
        _minimalItem.Click += (_, _) => _window.SetMinimalNotch(_minimalItem.Checked);
        menu.Items.Add(_minimalItem);

        _mascotItem = new Forms.ToolStripMenuItem("Show mascot")
        {
            CheckOnClick = true
        };
        _mascotItem.Click += (_, _) => _window.SetShowMascot(_mascotItem.Checked);
        menu.Items.Add(_mascotItem);

        _fullscreenItem = new Forms.ToolStripMenuItem("Hide in fullscreen")
        {
            CheckOnClick = true
        };
        _fullscreenItem.Click += (_, _) => _window.SetHideInFullscreen(_fullscreenItem.Checked);
        menu.Items.Add(_fullscreenItem);

        menu.Items.Add(new Forms.ToolStripSeparator());
#if DEBUG
        menu.Items.Add(CreateDebugMenu());
#endif

        var settingsItem = new Forms.ToolStripMenuItem("Settings...");
        settingsItem.Click += (_, _) => _window.ShowSettings();
        menu.Items.Add(settingsItem);

        var aboutItem = new Forms.ToolStripMenuItem("About Aster");
        aboutItem.Click += (_, _) => _window.ShowAbout();
        menu.Items.Add(aboutItem);

        var exitItem = new Forms.ToolStripMenuItem("Exit");
        exitItem.Click += (_, _) => _exit();
        menu.Items.Add(exitItem);

        _icon = LoadIcon();
        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = _icon,
            Text = "Aster",
            ContextMenuStrip = menu,
            Visible = true
        };
        _notifyIcon.DoubleClick += (_, _) =>
        {
            _window.ToggleVisibility();
            Refresh();
        };

        Refresh();
    }

#if DEBUG
    /// <summary>Debug builds only: jump straight to states that are slow to reach for real.</summary>
    private Forms.ToolStripMenuItem CreateDebugMenu()
    {
        var debug = new Forms.ToolStripMenuItem("Debug");
        Forms.ToolStripMenuItem Item(string text, string command)
        {
            var item = new Forms.ToolStripMenuItem(text);
            item.Click += (_, _) => _window.Debug.Run(command);
            return item;
        }

        var mood = new Forms.ToolStripMenuItem("Mascot weather");
        mood.DropDownItems.Add(Item("Rain", "mood rain"));
        mood.DropDownItems.Add(Item("Storm", "mood storm"));
        mood.DropDownItems.Add(Item("Hot day", "mood hot"));
        mood.DropDownItems.Add(Item("Clear night", "mood night"));
        mood.DropDownItems.Add(Item("Fog", "mood fog"));
        mood.DropDownItems.Add(Item("Real weather", "mood off"));
        debug.DropDownItems.Add(mood);

        debug.DropDownItems.Add(Item("Fill Inbox with samples", "inbox fill"));
        debug.DropDownItems.Add(Item("Open Inbox", "inbox open"));
        debug.DropDownItems.Add(Item("Clear Inbox", "inbox clear"));
        debug.DropDownItems.Add(Item("Startled by a notification", "surprise"));
        debug.DropDownItems.Add(Item("Welcome back (locked 23 min)", "welcome"));
        debug.DropDownItems.Add(Item("Drop face: gulp", "drop gulp"));
        debug.DropDownItems.Add(Item("Drop face: refuse", "drop refuse"));

        debug.DropDownItems.Add(new Forms.ToolStripSeparator());
        debug.DropDownItems.Add(Item("Charging", "charge 67"));
        debug.DropDownItems.Add(Item("Glow: WhatsApp", "glow whatsapp"));
        debug.DropDownItems.Add(Item("Glow: Discord", "glow discord"));
        var antics = new Forms.ToolStripMenuItem("Mascot antic");
        antics.DropDownItems.Add(Item("Yawn", "antic yawn"));
        antics.DropDownItems.Add(Item("Look around", "antic look"));
        antics.DropDownItems.Add(Item("Chase a fly", "antic fly"));
        antics.DropDownItems.Add(Item("Peek", "antic peek"));
        debug.DropDownItems.Add(antics);
        debug.DropDownItems.Add(Item("Skip: next", "skip next"));
        debug.DropDownItems.Add(Item("Skip: previous", "skip prev"));
        debug.DropDownItems.Add(Item("Fake download", "download"));
        debug.DropDownItems.Add(Item("Game: start (Roblox, 1h 20m)", "game start"));
        debug.DropDownItems.Add(Item("Game: end", "game end"));
        debug.DropDownItems.Add(Item("Screenshot with text", "ocr"));
        return debug;
    }
#endif

    private static Icon LoadIcon()
    {
        try
        {
            var stream = System.Windows.Application.GetResourceStream(
                new Uri("pack://application:,,,/Assets/icon.ico"))?.Stream;
            if (stream is not null)
            {
                // Ask for the tray's own size so Windows picks the pixel-tuned
                // 16/20/24 px frame instead of shrinking the 32 px one.
                return new Icon(stream, Forms.SystemInformation.SmallIconSize);
            }
        }
        catch
        {
            // Fall through to the system icon.
        }

        return SystemIcons.Application;
    }

    private void Refresh()
    {
        _showHideItem.Text = _window.IslandVisible ? "Hide Aster" : "Show Aster";
        _startWithWindowsItem.Checked = _settings.Current.StartWithWindows;
        _floatingItem.Checked = _settings.Current.FloatingIsland;
        _minimalItem.Checked = _settings.Current.MinimalNotch;
        _mascotItem.Checked = _settings.Current.ShowMascot;
        _fullscreenItem.Checked = _settings.Current.HideInFullscreen;
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _icon.Dispose();
    }
}

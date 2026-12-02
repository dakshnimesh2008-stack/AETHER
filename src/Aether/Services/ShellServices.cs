using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Aether.Services;

public static class StartupService
{
    const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public static void Set(bool on)
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(Key, true)!;
            if (on) k.SetValue("AETHER", $"\"{Environment.ProcessPath}\" --minimized"); else k.DeleteValue("AETHER", false);
        }
        catch (Exception ex) { Log.Error("Startup registry", ex); }
    }
}

public sealed class TrayService : IDisposable
{
    readonly NotifyIcon _icon; readonly ToolStripMenuItem _pause;
    public TrayService(WallpaperController c, Action show, Action exit)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("Open AETHER", null, (_, _) => show());
        _pause = new ToolStripMenuItem("Pause / Resume", null, (_, _) => c.TogglePause());
        menu.Items.Add(_pause);
        menu.Items.Add("Next wallpaper", null, (_, _) => c.Next());
        menu.Items.Add("Previous wallpaper", null, (_, _) => c.Previous());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => exit());
        _icon = new NotifyIcon { Text = "AETHER — Your Desktop. Your Atmosphere.", Visible = true, ContextMenuStrip = menu,
                                 Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? SystemIcons.Application };
        _icon.DoubleClick += (_, _) => show();
        c.StateChanged += () => _pause.Text = c.Settings.Current.UserPaused ? "Resume" : "Pause";
    }
    public void Balloon(string title, string msg, bool error) =>
        _icon.ShowBalloonTip(4000, title, msg, error ? ToolTipIcon.Warning : ToolTipIcon.Info);
    public void Dispose() { _icon.Visible = false; _icon.Dispose(); }
}

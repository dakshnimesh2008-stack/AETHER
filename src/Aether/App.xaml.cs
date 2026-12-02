using System;
using System.Linq;
using System.Threading;
using System.Windows;
using LibVLCSharp.Shared;
using Aether.Data;
using Aether.Services;

namespace Aether;

public partial class App : Application
{
    Mutex? _single;
    public static SettingsService Settings { get; } = new();
    public static Database Db { get; } = new();
    public static FolderService Folders { get; private set; } = null!;
    public static MediaService Media { get; } = new();
    public static DownloadService Downloads { get; private set; } = null!;
    public static WallpaperController Controller { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        _single = new Mutex(true, "AETHER-SingleInstance-7f3c", out bool first);
        if (!first) { MessageBox.Show("AETHER is already running (check the system tray).", "AETHER"); Shutdown(); return; }
        base.OnStartup(e);
        AppPaths.Ensure();
        DispatcherUnhandledException += (_, a) => { Log.Error("Unhandled UI exception", a.Exception); a.Handled = true; };   // crash recovery: log + keep running
        AppDomain.CurrentDomain.UnhandledException += (_, a) => Log.Error("Fatal", a.ExceptionObject as Exception);

        try { Core.Initialize(); }
        catch (Exception ex) { Log.Error("LibVLC init", ex); MessageBox.Show("The bundled video engine (LibVLC) failed to load.\n\n" + ex.Message, "AETHER"); Shutdown(); return; }

        Settings.Load(); Db.Init(); ThemeService.Apply(Settings.Current);
        Folders = new FolderService(Db);
        Downloads = new DownloadService(Db, Settings, Media);
        Controller = new WallpaperController(Settings, Db, Folders);
        RegisterBundled();
        Controller.Start();
        if (Settings.Current.AutoEnabled) { Folders.StartWatching(); }

        var win = new Views.MainWindow();
        MainWindow = win;
        if (!e.Args.Contains("--minimized")) win.Show();
    }

    /// Registers whatever real video files ship in Assets\Wallpapers (see Assets/Wallpapers/README.md).
    static async void RegisterBundled()
    {
        try
        {
            if (!System.IO.Directory.Exists(AppPaths.BundledWallpapers)) return;
            foreach (var f in System.IO.Directory.EnumerateFiles(AppPaths.BundledWallpapers).Where(FolderService.IsVideo))
            {
                if (Db.GetWallpapers(Models.WallpaperSource.Default).Any(w => w.Path == f)) continue;
                var wp = await Media.ProbeAsync(f, Models.WallpaperSource.Default);
                if (wp == null) continue;
                wp.Name = System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(wp.Name.Replace('-', ' ').Replace('_', ' '));
                wp.ThumbPath = await Media.ThumbnailAsync(f);
                Db.UpsertWallpaper(wp);
            }
        }
        catch (Exception ex) { Log.Error("Register bundled", ex); }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { Controller?.Dispose(); Folders?.Dispose(); Settings.Save(); } catch { }
        _single?.ReleaseMutex();
        base.OnExit(e);
    }
}

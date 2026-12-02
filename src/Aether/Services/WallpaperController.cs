using System;
using System.IO;
using System.Linq;
using System.Threading;
using Timer = System.Threading.Timer;
using System.Windows;
using System.Windows.Forms;
using Aether.Data;
using Aether.Models;

namespace Aether.Services;

/// Single entry point for applying wallpapers. Manual selection and folder-automation are separate paths.
public sealed class WallpaperController : IDisposable
{
    public SettingsService Settings { get; }
    public Database Db { get; }
    public FolderService Folders { get; }
    public WallpaperPlayer Player { get; } = new();
    public event Action? StateChanged;
    public event Action<string, string, bool>? Notice;            // title, message, isError
    AppSettings S => Settings.Current;
    Timer? _tick; bool _autoPaused;

    public WallpaperController(SettingsService s, Database db, FolderService f) { Settings = s; Db = db; Folders = f; }

    void Raise(string title, string msg, bool err) => Notice?.Invoke(title, msg, err);
    void State() => StateChanged?.Invoke();

    public void Start()
    {
        if (S.CurrentPath != null)
        {
            if (File.Exists(S.CurrentPath)) Apply(S.CurrentPath, S.CurrentSource, announce: false, record: false);
            else { Raise("Missing file", $"Last wallpaper is missing: {S.CurrentPath}", true); S.CurrentPath = null; Settings.Save(); }
        }
        foreach (var kv in S.MonitorWallpapers.ToList())
        {
            var scr = Screen.AllScreens.FirstOrDefault(x => x.DeviceName == kv.Key);
            if (scr != null && File.Exists(kv.Value)) Player.Play(kv.Value, scr, S);
        }
        if (S.UserPaused) Player.Pause();
        _tick = new Timer(_ => System.Windows.Application.Current?.Dispatcher.BeginInvoke(new Action(Tick)), null, 5000, 10000);
    }

    // ---------- applying ----------
    public bool Apply(string path, WallpaperSource src, string? monitor = null, bool announce = true, bool record = true)
    {
        if (!File.Exists(path)) { Raise("Missing file", "The video file no longer exists: " + path, true); return false; }
        if (!FolderService.IsVideo(path)) { Raise("Unsupported media", "Unsupported file type: " + Path.GetExtension(path), true); return false; }
        var targets = monitor != null ? Screen.AllScreens.Where(s => s.DeviceName == monitor).ToArray()
                    : S.AllMonitors ? Screen.AllScreens : new[] { Screen.PrimaryScreen! };
        bool ok = false;
        foreach (var scr in targets) ok |= Player.Play(path, scr, S);
        if (!ok) { Raise("Playback failed", "Could not play " + Path.GetFileName(path), true); return false; }
        if (monitor == null)
        {
            foreach (var scr in Screen.AllScreens.Except(targets)) Player.Stop(scr.DeviceName);
            S.CurrentPath = path; S.CurrentSource = src; S.MonitorWallpapers.Clear();
        }
        else S.MonitorWallpapers[monitor] = path;
        if (record) Db.AddHistory(path, src);
        if (S.UserPaused) Player.Pause();
        Settings.Save(); State();
        if (announce) Raise("Wallpaper applied", Path.GetFileNameWithoutExtension(path), false);
        return true;
    }

    // ---------- navigation ----------
    public void Next()
    {
        if (S.CurrentSource == WallpaperSource.Folder && S.AutoEnabled) { ChangeFromFolders(false); return; }
        var lib = Db.GetWallpapers().OrderBy(w => w.Name).ToList();
        if (lib.Count == 0) { Raise("Nothing to switch to", "Your library is empty.", true); return; }
        int i = lib.FindIndex(w => string.Equals(w.Path, S.CurrentPath, StringComparison.OrdinalIgnoreCase));
        var n = lib[(i + 1) % lib.Count]; Apply(n.Path, n.Source);
    }

    public void Previous()
    {
        var h = Db.RecentHistory(2);
        if (h.Count < 2) { Raise("No previous wallpaper", "History is empty.", true); return; }
        Db.PopLatestHistory(); Db.PopLatestHistory();
        if (!Apply(h[1].path, h[1].src)) State();
    }

    public void TogglePause()
    {
        S.UserPaused = !S.UserPaused;
        if (S.UserPaused) Player.Pause(); else if (!_autoPaused) Player.Resume();
        Settings.Save(); State();
    }

    public void ApplyPlaybackSettings() { Player.ApplySettings(S); Settings.Save(); }

    // ---------- automation (folders ONLY) ----------
    public bool ChangeFromFolders(bool announceNone = true)
    {
        var all = Folders.EnabledVideos();
        if (all.Count == 0)
        {
            Raise("No videos available", "Automation is on, but your enabled folders contain no playable videos. Wallpaper left unchanged.", true);
            return false;
        }
        for (int attempt = 0; attempt < 4 && all.Count > 0; attempt++)
        {
            var recent = Db.RecentHistory(Math.Max(S.AvoidRecent, 1)).Select(r => r.path).ToList();
            var pick = WallpaperPicker.Pick(all, recent, S.LastAutoPath ?? S.CurrentPath, S.RandomOrder, S.AvoidRecent);
            if (pick == null) break;
            S.LastAutoPath = pick;
            if (Apply(pick, WallpaperSource.Folder, announce: false))
            {
                ScheduleNext();
                if (S.NotifyAuto) Raise("Wallpaper changed", Path.GetFileNameWithoutExtension(pick), false);
                return true;
            }
            all.Remove(pick);                                  // corrupt/unplayable: try another folder video
        }
        Raise("No playable videos", "None of the videos in your enabled folders could be played.", true);
        return false;
    }

    public void ScheduleNext() { S.NextChangeUtc = S.AutoEnabled ? DateTime.UtcNow.AddMinutes(Math.Max(1, S.IntervalMinutes)) : null; Settings.Save(); State(); }

    public void SetAutomation(bool on)
    {
        S.AutoEnabled = on;
        if (on) { Folders.StartWatching(); if (S.NextChangeUtc == null || S.NextChangeUtc < DateTime.UtcNow) ScheduleNext(); }
        else S.NextChangeUtc = null;
        Settings.Save(); State();
    }

    void Tick()
    {
        try
        {
            if (S.AutoEnabled && S.NextChangeUtc is { } due && due <= DateTime.UtcNow) { if (!ChangeFromFolders()) ScheduleNext(); }
            EvaluateAutoPause();
        }
        catch (Exception ex) { Log.Error("Tick", ex); }
    }

    // ---------- performance: fullscreen + battery ----------
    void EvaluateAutoPause()
    {
        bool want = false;
        if (S.PauseOnFullscreen && Helpers.Native.SHQueryUserNotificationState(out var st) == 0 && (st == 2 || st == 3 || st == 4)) want = true;
        if (S.PauseOnBattery && SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline) want = true;
        if (want && !_autoPaused) { _autoPaused = true; Player.Pause(); State(); }
        else if (!want && _autoPaused) { _autoPaused = false; if (!S.UserPaused) Player.Resume(); State(); }
    }
    public bool AutoPaused => _autoPaused;

    public void Dispose() { _tick?.Dispose(); Player.Dispose(); }
}

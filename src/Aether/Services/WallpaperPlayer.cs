using System;
using System.Collections.Generic;
using System.Windows.Forms;
using LibVLCSharp.Shared;
using Aether.Models;

namespace Aether.Services;

/// One LibVLC instance, one MediaPlayer per monitor surface.
public sealed class WallpaperPlayer : IDisposable
{
    readonly DesktopHost _host = new();
    readonly Dictionary<string, MediaPlayer> _players = new();
    readonly Dictionary<string, string> _paths = new();
    LibVLC? _vlc;
    string _vlcKey = "";

    public bool IsPaused { get; private set; }
    public bool HasVideo => _players.Count > 0;

    static string VlcKey(AppSettings s) => $"{s.HwAccel}|{s.PerfMode}";

    LibVLC GetVlc(AppSettings s)
    {
        if (_vlc != null && _vlcKey == VlcKey(s)) return _vlc;
        DisposePlayers(); _vlc?.Dispose();
        var args = new List<string> { "--no-video-title-show", "--no-osd", "--no-snapshot-preview", "--quiet",
                                      s.HwAccel ? "--avcodec-hw=any" : "--avcodec-hw=none" };
        if (s.PerfMode == "Low") { args.Add("--avcodec-skiploopfilter=4"); args.Add("--avcodec-threads=2"); }
        if (s.PerfMode == "High") args.Add("--avcodec-threads=0");
        _vlc = new LibVLC(args.ToArray()); _vlcKey = VlcKey(s);
        return _vlc;
    }

    /// Plays `path` on the given screen(s).
    public bool Play(string path, Screen screen, AppSettings s)
    {
        try
        {
            var vlc = GetVlc(s);
            var hwnd = _host.GetSurface(screen);
            if (hwnd == IntPtr.Zero) return false;
            if (!_players.TryGetValue(screen.DeviceName, out var mp))
            {
                mp = new MediaPlayer(vlc) { Hwnd = hwnd };
                _players[screen.DeviceName] = mp;
            }
            using var media = new Media(vlc, path, FromType.FromPath);
            if (s.Loop) media.AddOption(":input-repeat=65535");
            if (s.PerfMode == "Low") media.AddOption(":avcodec-skiploopfilter=4");
            mp.Play(media);
            _paths[screen.DeviceName] = path;
            ApplySettings(mp, screen, s);
            IsPaused = false;
            return true;
        }
        catch (Exception ex) { Log.Error("Play failed: " + path, ex); return false; }
    }

    public void ApplySettings(AppSettings s)
    {
        foreach (var scr in Screen.AllScreens)
            if (_players.TryGetValue(scr.DeviceName, out var mp)) ApplySettings(mp, scr, s);
    }

    static void ApplySettings(MediaPlayer mp, Screen scr, AppSettings s)
    {
        mp.Mute = s.Muted; mp.Volume = Math.Clamp(s.Volume, 0, 100);
        mp.SetRate((float)Math.Clamp(s.Speed, 0.25, 4.0));
        mp.SetAdjustInt(VideoAdjustOption.Enable, 1);
        mp.SetAdjustFloat(VideoAdjustOption.Brightness, (float)s.Brightness);   // 0..2, default 1
        mp.SetAdjustFloat(VideoAdjustOption.Contrast, (float)s.Contrast);       // 0..2, default 1
        mp.SetAdjustFloat(VideoAdjustOption.Saturation, (float)s.Saturation);   // 0..3, default 1
        var ratio = $"{scr.Bounds.Width}:{scr.Bounds.Height}";
        switch (s.Aspect)
        {
            case "Stretch": mp.CropGeometry = null; mp.AspectRatio = ratio; mp.Scale = 0; break;   // distort to monitor
            case "Fit":     mp.CropGeometry = null; mp.AspectRatio = null;  mp.Scale = 0; break;   // letterbox
            default:        mp.AspectRatio = null;  mp.CropGeometry = ratio; mp.Scale = 0; break;  // Fill: crop to monitor ratio
        }
    }

    public void Pause() { foreach (var p in _players.Values) p.SetPause(true); IsPaused = true; }
    public void Resume() { foreach (var p in _players.Values) p.SetPause(false); IsPaused = false; }

    public void Stop(string? device = null)
    {
        if (device == null) { DisposePlayers(); return; }
        if (_players.Remove(device, out var mp)) { mp.Stop(); mp.Dispose(); }
        _paths.Remove(device); _host.Release(device);
    }

    void DisposePlayers()
    {
        foreach (var p in _players.Values) { try { p.Stop(); p.Dispose(); } catch { } }
        _players.Clear(); _paths.Clear();
    }

    public void Dispose() { DisposePlayers(); _vlc?.Dispose(); _host.Dispose(); }
}

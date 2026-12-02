using System;
using System.Collections.Generic;

namespace Aether.Models;

public enum WallpaperSource { Default, Local, Url, Folder }

public sealed class Wallpaper
{
    public long Id { get; set; }
    public string Path { get; set; } = "";
    public string Name { get; set; } = "";
    public WallpaperSource Source { get; set; }
    public long DurationMs { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public long SizeBytes { get; set; }
    public string? Sha256 { get; set; }
    public string? SourceUrl { get; set; }
    public string? ThumbPath { get; set; }
    public DateTime AddedUtc { get; set; } = DateTime.UtcNow;
    public string Info => Width > 0
        ? $"{Width}x{Height} · {TimeSpan.FromMilliseconds(DurationMs):mm\\:ss} · {SizeBytes / 1048576.0:F1} MB"
        : $"{SizeBytes / 1048576.0:F1} MB";
}

public sealed class WatchedFolder
{
    public long Id { get; set; }
    public string Path { get; set; } = "";
    public bool Enabled { get; set; } = true;
}

public sealed class AppSettings
{
    // General
    public bool StartWithWindows { get; set; }
    public bool CloseToTray { get; set; } = true;
    public bool MinimizeToTray { get; set; } = true;
    public string Language { get; set; } = "en";
    public bool NotifyApplied { get; set; } = true;
    public bool NotifyAuto { get; set; } = true;
    public bool NotifyNewVideo { get; set; } = true;
    public bool NotifyDownload { get; set; } = true;
    public bool NotifyErrors { get; set; } = true;
    // Appearance
    public string Theme { get; set; } = "AMOLED";      // Dark | AMOLED | Light
    public string Accent { get; set; } = "#7C5CFF";
    public bool Animations { get; set; } = true;
    // Playback
    public bool Loop { get; set; } = true;
    public bool Muted { get; set; } = true;
    public int Volume { get; set; } = 50;
    public double Speed { get; set; } = 1.0;
    public double Brightness { get; set; } = 1.0;
    public double Contrast { get; set; } = 1.0;
    public double Saturation { get; set; } = 1.0;
    public string Aspect { get; set; } = "Fill";         // Fill | Fit | Stretch
    // Performance
    public string PerfMode { get; set; } = "Balanced";   // Low | Balanced | High
    public bool HwAccel { get; set; } = true;
    public bool PauseOnFullscreen { get; set; } = true;
    public bool PauseOnBattery { get; set; } = true;
    // Display
    public bool AllMonitors { get; set; } = true;
    public Dictionary<string, string> MonitorWallpapers { get; set; } = new(); // device name -> path
    // Automation (folder-only)
    public bool AutoEnabled { get; set; }
    public int IntervalMinutes { get; set; } = 30;
    public bool RandomOrder { get; set; } = true;
    public int AvoidRecent { get; set; } = 5;
    public DateTime? NextChangeUtc { get; set; }
    public string? LastAutoPath { get; set; }
    // Storage
    public string DownloadDir { get; set; } = "";
    public long MaxDownloadBytes { get; set; } = 4L * 1024 * 1024 * 1024;
    // State
    public string? CurrentPath { get; set; }
    public WallpaperSource CurrentSource { get; set; } = WallpaperSource.Local;
    public bool UserPaused { get; set; }
}

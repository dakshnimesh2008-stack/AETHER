using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using LibVLCSharp.Shared;
using Aether.Models;

namespace Aether.Services;

public sealed class MediaService
{
    /// Probes duration/resolution via LibVLC; returns null if the file is unreadable/corrupt.
    public async Task<Wallpaper?> ProbeAsync(string path, WallpaperSource src, string? url = null)
    {
        try
        {
            var fi = new FileInfo(path);
            if (!fi.Exists || fi.Length == 0) return null;
            using var vlc = new LibVLC("--quiet");
            using var media = new Media(vlc, path, FromType.FromPath);
            var status = await media.Parse(MediaParseOptions.ParseLocal, 8000);
            int w = 0, h = 0;
            foreach (var t in media.Tracks) if (t.TrackType == TrackType.Video) { w = (int)t.Data.Video.Width; h = (int)t.Data.Video.Height; break; }
            if (status != MediaParsedStatus.Done || w == 0) return null;   // no video track -> unsupported / corrupt
            return new Wallpaper { Path = path, Name = Path.GetFileNameWithoutExtension(path), Source = src, DurationMs = media.Duration,
                Width = w, Height = h, SizeBytes = fi.Length, SourceUrl = url, Sha256 = await HashAsync(path) };
        }
        catch (Exception ex) { Log.Error("Probe failed " + path, ex); return null; }
    }

    public static async Task<string> HashAsync(string path)
    {
        await using var fs = File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(fs));
    }

    /// Thumbnail with ffmpeg (bundled next to the exe in ffmpeg\ffmpeg.exe, or on PATH). Returns null if unavailable.
    public async Task<string?> ThumbnailAsync(string video)
    {
        try
        {
            var key = Convert.ToHexString(SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(video)))[..16];
            var outPath = Path.Combine(AppPaths.Thumbs, key + ".jpg");
            if (File.Exists(outPath)) return outPath;
            var ff = Path.Combine(AppContext.BaseDirectory, "ffmpeg", "ffmpeg.exe");
            if (!File.Exists(ff)) ff = "ffmpeg";
            var psi = new ProcessStartInfo(ff) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardError = true };
            foreach (var a in new[] { "-y", "-loglevel", "error", "-ss", "1", "-i", video, "-frames:v", "1", "-vf", "scale=480:-1", outPath }) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!;
            if (!p.WaitForExit(15000)) { try { p.Kill(true); } catch { } return null; }
            return File.Exists(outPath) ? outPath : null;
        }
        catch (Exception ex) { Log.Error("Thumbnail failed (ffmpeg missing?)", ex); return null; }
    }
}

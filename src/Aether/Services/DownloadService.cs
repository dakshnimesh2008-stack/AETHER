using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Aether.Data;
using Aether.Models;

namespace Aether.Services;

public sealed class DownloadService
{
    static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = true, MaxAutomaticRedirections = 5 }) { Timeout = Timeout.InfiniteTimeSpan };
    readonly Database _db; readonly SettingsService _settings; readonly MediaService _media;
    public DownloadService(Database db, SettingsService s, MediaService m) { _db = db; _settings = s; _media = m; Http.DefaultRequestHeaders.UserAgent.ParseAdd("AETHER/1.0"); }

    public sealed record Validation(bool Ok, string Message, Uri? Uri);

    public static Validation ValidateUrl(string text)
    {
        if (!Uri.TryCreate(text?.Trim(), UriKind.Absolute, out var u) || (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps))
            return new(false, "Enter a full http(s) URL.", null);
        var host = u.Host.ToLowerInvariant();
        string[] pages = { "youtube.com", "youtu.be", "instagram.com", "tiktok.com", "facebook.com", "vimeo.com", "twitter.com", "x.com" };
        if (pages.Any(p => host == p || host.EndsWith("." + p)))
            return new(false, "This is a web page link, not a direct video file. AETHER only imports direct video URLs (.mp4/.webm/…).", u);
        return new(true, "Looks like a direct URL. It will be verified when the download starts.", u);
    }

    /// Streams to a .part file, verifies content type + file signature + decodability, then adds to the URL library.
    public async Task<(bool ok, string message, Wallpaper? wp)> DownloadAsync(Uri uri, IProgress<double> progress, CancellationToken ct)
    {
        var dir = string.IsNullOrWhiteSpace(_settings.Current.DownloadDir) ? AppPaths.Downloads : _settings.Current.DownloadDir;
        Directory.CreateDirectory(dir);
        long id = _db.StartDownload(uri.ToString());
        string part = Path.Combine(AppPaths.Temp, Guid.NewGuid().ToString("N") + ".part");
        try
        {
            using var resp = await Http.SendAsync(new HttpRequestMessage(HttpMethod.Get, uri), HttpCompletionOption.ResponseHeadersRead, ct);
            if (resp.StatusCode is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
                return Fail(id, "Access denied (authentication or permission required). AETHER does not bypass access restrictions.");
            if (!resp.IsSuccessStatusCode) return Fail(id, $"Server returned {(int)resp.StatusCode} {resp.ReasonPhrase}.");

            var ctype = resp.Content.Headers.ContentType?.MediaType ?? "";
            var ext = Path.GetExtension(uri.AbsolutePath).ToLowerInvariant();
            bool extOk = FolderService.Supported.Contains(ext);
            if (ctype.StartsWith("text/") || ctype.Contains("html") || ctype.Contains("json")) return Fail(id, "That URL is a web page, not a video file.");
            if (!ctype.StartsWith("video/") && !extOk && ctype != "application/octet-stream") return Fail(id, $"Unsupported content type '{ctype}'.");
            if (!extOk) ext = ctype switch { "video/webm" => ".webm", "video/quicktime" => ".mov", "video/x-matroska" => ".mkv", _ => ".mp4" };

            long? len = resp.Content.Headers.ContentLength; long max = _settings.Current.MaxDownloadBytes;
            if (len > max) return Fail(id, $"File is larger than the {max / 1048576} MB limit.");

            long total = 0;
            await using (var src = await resp.Content.ReadAsStreamAsync(ct))
            await using (var dst = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
            {
                var buf = new byte[81920]; int n;
                while ((n = await src.ReadAsync(buf, ct)) > 0)
                {
                    await dst.WriteAsync(buf.AsMemory(0, n), ct);
                    total += n;
                    if (total > max) return Fail(id, "Download exceeded the size limit and was stopped.");
                    if (len > 0) progress.Report((double)total / len.Value);
                }
            }
            if (!HasVideoSignature(part)) return Fail(id, "Downloaded data is not a recognised video container.");

            var name = Sanitize(Path.GetFileNameWithoutExtension(uri.AbsolutePath)); if (name.Length == 0) name = "video";
            var final = Path.Combine(dir, name + ext); int k = 1;
            while (File.Exists(final)) final = Path.Combine(dir, $"{name}-{k++}{ext}");
            File.Move(part, final);                       // stored as data only; never executed

            var wp = await _media.ProbeAsync(final, WallpaperSource.Url, uri.ToString());
            if (wp == null) { TryDelete(final); return Fail(id, "The file could not be decoded (corrupt or unsupported codec)."); }
            wp.ThumbPath = await _media.ThumbnailAsync(final);
            if (!_db.UpsertWallpaper(wp)) { TryDelete(final); return Fail(id, "This video is already in your library (duplicate)."); }
            _db.FinishDownload(id, "done", final, total, null);
            progress.Report(1);
            return (true, "Imported " + wp.Name, wp);
        }
        catch (OperationCanceledException) { _db.FinishDownload(id, "cancelled", null, 0, null); return (false, "Download cancelled.", null); }
        catch (HttpRequestException ex) { return Fail(id, "Network error: " + ex.Message); }
        catch (Exception ex) { Log.Error("Download", ex); return Fail(id, "Unexpected error: " + ex.Message); }
        finally { TryDelete(part); }
    }

    (bool, string, Wallpaper?) Fail(long id, string msg) { _db.FinishDownload(id, "failed", null, 0, msg); return (false, msg, null); }
    static void TryDelete(string p) { try { if (File.Exists(p)) File.Delete(p); } catch { } }
    static string Sanitize(string s) => string.Concat(s.Where(c => !Path.GetInvalidFileNameChars().Contains(c))).Trim();

    static bool HasVideoSignature(string path)
    {
        using var fs = File.OpenRead(path); var h = new byte[12]; if (fs.Read(h, 0, 12) < 12) return false;
        bool mp4 = h[4] == 'f' && h[5] == 't' && h[6] == 'y' && h[7] == 'p';                 // MP4 / MOV
        bool ebml = h[0] == 0x1A && h[1] == 0x45 && h[2] == 0xDF && h[3] == 0xA3;            // WebM / MKV
        bool avi = h[0] == 'R' && h[1] == 'I' && h[2] == 'F' && h[3] == 'F' && h[8] == 'A';  // AVI
        return mp4 || ebml || avi;
    }
}

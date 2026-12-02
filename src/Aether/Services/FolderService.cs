using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Aether.Data;

namespace Aether.Services;

public sealed class FolderService : IDisposable
{
    public static readonly HashSet<string> Supported = new(StringComparer.OrdinalIgnoreCase) { ".mp4", ".mkv", ".mov", ".avi", ".webm" };
    readonly Database _db;
    readonly List<FileSystemWatcher> _watchers = new();
    Timer? _debounce;
    public event Action<IReadOnlyList<string>>? NewVideos;     // paths detected since last scan
    public event Action<string>? FolderMissing;
    public event Action? Changed;
    HashSet<string> _known = new(StringComparer.OrdinalIgnoreCase);

    public FolderService(Database db) { _db = db; }

    public static bool IsVideo(string p) => Supported.Contains(Path.GetExtension(p));

    public IEnumerable<string> VideosIn(string folder)
    {
        if (!Directory.Exists(folder)) return Array.Empty<string>();
        try
        {
            return Directory.EnumerateFiles(folder, "*.*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true })
                            .Where(IsVideo).ToList();      // unsupported files are ignored
        }
        catch (Exception ex) { Log.Error("Scan failed " + folder, ex); return Array.Empty<string>(); }
    }

    /// The ONLY source automation may use.
    public List<string> EnabledVideos() =>
        _db.GetFolders().Where(f => f.Enabled).SelectMany(f => VideosIn(f.Path)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    public void Rescan(bool notify)
    {
        var current = new HashSet<string>(EnabledVideos(), StringComparer.OrdinalIgnoreCase);
        foreach (var f in _db.GetFolders().Where(f => f.Enabled && !Directory.Exists(f.Path))) FolderMissing?.Invoke(f.Path);
        var added = current.Except(_known).ToList();
        _known = current;
        if (notify && added.Count > 0) NewVideos?.Invoke(added);
        Changed?.Invoke();
    }

    public void StartWatching()
    {
        StopWatching();
        _known = new HashSet<string>(EnabledVideos(), StringComparer.OrdinalIgnoreCase);
        foreach (var f in _db.GetFolders().Where(f => f.Enabled && Directory.Exists(f.Path)))
        {
            try
            {
                var w = new FileSystemWatcher(f.Path) { IncludeSubdirectories = true, EnableRaisingEvents = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite };
                FileSystemEventHandler h = (_, _) => Debounce();
                w.Created += h; w.Deleted += h; w.Renamed += (_, _) => Debounce();
                _watchers.Add(w);
            }
            catch (Exception ex) { Log.Error("Watcher failed " + f.Path, ex); }
        }
    }

    void Debounce() { _debounce?.Dispose(); _debounce = new Timer(_ => Rescan(true), null, 2500, Timeout.Infinite); }   // wait for copies to finish
    void StopWatching() { foreach (var w in _watchers) w.Dispose(); _watchers.Clear(); }
    public void Dispose() { StopWatching(); _debounce?.Dispose(); }
}

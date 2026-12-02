using System;
using System.Collections.Generic;
using Aether.Models;
using Aether.Services;
using Microsoft.Data.Sqlite;

namespace Aether.Data;

public sealed class Database
{
    readonly string _cs = new SqliteConnectionStringBuilder { DataSource = AppPaths.Db }.ToString();
    SqliteConnection Open() { var c = new SqliteConnection(_cs); c.Open(); return c; }

    public void Init()
    {
        using var c = Open();
        Exec(c, @"
PRAGMA journal_mode=WAL;
CREATE TABLE IF NOT EXISTS wallpapers(id INTEGER PRIMARY KEY, path TEXT UNIQUE NOT NULL, name TEXT, source INT, duration_ms INT, width INT, height INT,
  size_bytes INT, sha256 TEXT, source_url TEXT, thumb TEXT, added_utc TEXT);
CREATE TABLE IF NOT EXISTS folders(id INTEGER PRIMARY KEY, path TEXT UNIQUE NOT NULL, enabled INT NOT NULL DEFAULT 1);
CREATE TABLE IF NOT EXISTS history(id INTEGER PRIMARY KEY, path TEXT NOT NULL, source INT, applied_utc TEXT);
CREATE TABLE IF NOT EXISTS downloads(id INTEGER PRIMARY KEY, url TEXT, file TEXT, status TEXT, bytes INT, error TEXT, started_utc TEXT, finished_utc TEXT);");
    }

    static void Exec(SqliteConnection c, string sql, params (string, object?)[] p)
    {
        using var cmd = c.CreateCommand(); cmd.CommandText = sql;
        foreach (var (k, v) in p) cmd.Parameters.AddWithValue(k, v ?? DBNull.Value);
        cmd.ExecuteNonQuery();
    }

    public bool UpsertWallpaper(Wallpaper w)
    {
        using var c = Open();
        using var chk = c.CreateCommand();
        chk.CommandText = "SELECT COUNT(*) FROM wallpapers WHERE path=$p OR (sha256 IS NOT NULL AND sha256=$h)";
        chk.Parameters.AddWithValue("$p", w.Path); chk.Parameters.AddWithValue("$h", (object?)w.Sha256 ?? DBNull.Value);
        if ((long)chk.ExecuteScalar()! > 0) return false;   // duplicate
        Exec(c, "INSERT INTO wallpapers(path,name,source,duration_ms,width,height,size_bytes,sha256,source_url,thumb,added_utc) VALUES($p,$n,$s,$d,$w,$h,$sz,$sh,$u,$t,$a)",
            ("$p", w.Path), ("$n", w.Name), ("$s", (int)w.Source), ("$d", w.DurationMs), ("$w", w.Width), ("$h", w.Height),
            ("$sz", w.SizeBytes), ("$sh", w.Sha256), ("$u", w.SourceUrl), ("$t", w.ThumbPath), ("$a", w.AddedUtc.ToString("O")));
        return true;
    }

    public List<Wallpaper> GetWallpapers(WallpaperSource? src = null)
    {
        var list = new List<Wallpaper>();
        using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id,path,name,source,duration_ms,width,height,size_bytes,sha256,source_url,thumb,added_utc FROM wallpapers"
            + (src != null ? " WHERE source=$s" : "") + " ORDER BY added_utc DESC";
        if (src != null) cmd.Parameters.AddWithValue("$s", (int)src);
        using var r = cmd.ExecuteReader();
        while (r.Read()) list.Add(new Wallpaper
        {
            Id = r.GetInt64(0), Path = r.GetString(1), Name = r.IsDBNull(2) ? "" : r.GetString(2), Source = (WallpaperSource)r.GetInt32(3),
            DurationMs = r.GetInt64(4), Width = r.GetInt32(5), Height = r.GetInt32(6), SizeBytes = r.GetInt64(7),
            Sha256 = r.IsDBNull(8) ? null : r.GetString(8), SourceUrl = r.IsDBNull(9) ? null : r.GetString(9),
            ThumbPath = r.IsDBNull(10) ? null : r.GetString(10), AddedUtc = DateTime.Parse(r.GetString(11)).ToUniversalTime()
        });
        return list;
    }

    /// Removes the LIBRARY ENTRY only. Never touches the file on disk.
    public void RemoveWallpaper(long id) { using var c = Open(); Exec(c, "DELETE FROM wallpapers WHERE id=$i", ("$i", id)); }

    public List<WatchedFolder> GetFolders()
    {
        var l = new List<WatchedFolder>(); using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT id,path,enabled FROM folders ORDER BY path"; using var r = cmd.ExecuteReader();
        while (r.Read()) l.Add(new WatchedFolder { Id = r.GetInt64(0), Path = r.GetString(1), Enabled = r.GetInt32(2) == 1 });
        return l;
    }
    public bool AddFolder(string path) { using var c = Open(); try { Exec(c, "INSERT INTO folders(path,enabled) VALUES($p,1)", ("$p", path)); return true; } catch (SqliteException) { return false; } }
    public void RemoveFolder(long id) { using var c = Open(); Exec(c, "DELETE FROM folders WHERE id=$i", ("$i", id)); }
    public void SetFolderEnabled(long id, bool en) { using var c = Open(); Exec(c, "UPDATE folders SET enabled=$e WHERE id=$i", ("$e", en ? 1 : 0), ("$i", id)); }

    public void AddHistory(string path, WallpaperSource src) { using var c = Open(); Exec(c, "INSERT INTO history(path,source,applied_utc) VALUES($p,$s,$t)", ("$p", path), ("$s", (int)src), ("$t", DateTime.UtcNow.ToString("O"))); }
    public List<(string path, WallpaperSource src)> RecentHistory(int n)
    {
        var l = new List<(string, WallpaperSource)>(); using var c = Open(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT path,source FROM history ORDER BY id DESC LIMIT $n"; cmd.Parameters.AddWithValue("$n", n);
        using var r = cmd.ExecuteReader(); while (r.Read()) l.Add((r.GetString(0), (WallpaperSource)r.GetInt32(1))); return l;
    }
    public void PopLatestHistory() { using var c = Open(); Exec(c, "DELETE FROM history WHERE id=(SELECT MAX(id) FROM history)"); }
    public void ClearHistory() { using var c = Open(); Exec(c, "DELETE FROM history"); }

    public long StartDownload(string url)
    {
        using var c = Open();
        Exec(c, "INSERT INTO downloads(url,status,started_utc) VALUES($u,'running',$t)", ("$u", url), ("$t", DateTime.UtcNow.ToString("O")));
        using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT last_insert_rowid()"; return (long)cmd.ExecuteScalar()!;
    }
    public void FinishDownload(long id, string status, string? file, long bytes, string? err)
    {
        using var c = Open();
        Exec(c, "UPDATE downloads SET status=$s,file=$f,bytes=$b,error=$e,finished_utc=$t WHERE id=$i",
            ("$s", status), ("$f", file), ("$b", bytes), ("$e", err), ("$t", DateTime.UtcNow.ToString("O")), ("$i", id));
    }
}

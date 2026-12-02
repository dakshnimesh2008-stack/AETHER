using System;
using System.IO;
using System.Text.Json;
using Aether.Models;

namespace Aether.Services;

public static class AppPaths
{
    public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AETHER");
    public static string Db => Path.Combine(Root, "aether.db");
    public static string SettingsFile => Path.Combine(Root, "settings.json");
    public static string Thumbs => Path.Combine(Root, "thumbs");
    public static string Downloads => Path.Combine(Root, "downloads");
    public static string Temp => Path.Combine(Root, "temp");
    public static string Logs => Path.Combine(Root, "logs");
    public static string BundledWallpapers => Path.Combine(AppContext.BaseDirectory, "Assets", "Wallpapers");
    public static void Ensure() { foreach (var d in new[] { Root, Thumbs, Downloads, Temp, Logs }) Directory.CreateDirectory(d); }
}

public sealed class SettingsService
{
    static readonly JsonSerializerOptions Opt = new() { WriteIndented = true };
    readonly object _lock = new();
    public AppSettings Current { get; private set; } = new();

    public void Load()
    {
        try
        {
            if (File.Exists(AppPaths.SettingsFile))
                Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(AppPaths.SettingsFile)) ?? new();
        }
        catch (Exception ex)
        {
            Log.Error("Settings corrupt, backing up and resetting", ex);
            try { File.Move(AppPaths.SettingsFile, AppPaths.SettingsFile + ".corrupt", true); } catch { }
            Current = new();
        }
    }

    public void Save()
    {
        lock (_lock)
        {
            try
            {
                var tmp = AppPaths.SettingsFile + ".tmp";
                File.WriteAllText(tmp, JsonSerializer.Serialize(Current, Opt));
                File.Move(tmp, AppPaths.SettingsFile, true);
            }
            catch (Exception ex) { Log.Error("Settings save failed", ex); }
        }
    }

    public void RestoreDefaults() { Current = new(); Save(); }
}

public static class Log
{
    public static void Error(string msg, Exception? ex = null) => Write("ERROR", msg + (ex != null ? " :: " + ex : ""));
    public static void Info(string msg) => Write("INFO", msg);
    static void Write(string lvl, string msg)
    {
        try { File.AppendAllText(Path.Combine(AppPaths.Logs, "aether.log"), $"{DateTime.Now:O} [{lvl}] {msg}{Environment.NewLine}"); } catch { }
    }
}

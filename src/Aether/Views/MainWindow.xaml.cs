using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;
using Aether.Helpers;
using Aether.Models;
using Aether.Services;

namespace Aether.Views;

public sealed class FolderRow { public WatchedFolder F { get; init; } = null!; public string Path => F.Path; public bool Enabled => F.Enabled; public string Status { get; set; } = ""; }

public partial class MainWindow : Window
{
    static AppSettings S => App.Settings.Current;
    static WallpaperController C => App.Controller;
    readonly Dictionary<string, FrameworkElement> _pages = new();
    readonly TrayService _tray;
    bool _loading = true, _exiting;
    CancellationTokenSource? _dlCts;
    static readonly (string, int)[] Intervals = { ("1 minute", 1), ("5 minutes", 5), ("10 minutes", 10), ("15 minutes", 15), ("30 minutes", 30), ("1 hour", 60),
        ("2 hours", 120), ("3 hours", 180), ("6 hours", 360), ("12 hours", 720), ("24 hours", 1440), ("Custom…", -1) };

    public MainWindow()
    {
        InitializeComponent();
        foreach (var (n, el) in new (string, FrameworkElement)[] { ("Home", PageHome), ("Defaults", PageDefaults), ("MyVideos", PageMyVideos), ("Url", PageUrl),
            ("Folders", PageFolders), ("Automation", PageAutomation), ("Settings", PageSettings) }) _pages[n] = el;
        foreach (var (label, _) in Intervals) CmbInterval.Items.Add(label);

        _tray = new TrayService(C, ShowFromTray, ExitApp);
        C.StateChanged += () => Dispatcher.BeginInvoke(RefreshAll);
        C.Notice += (t, m, e) => Dispatcher.BeginInvoke(() => Notify(t, m, e));
        App.Folders.NewVideos += list => Dispatcher.BeginInvoke(() => { if (S.NotifyNewVideo) Notify("New video detected", $"{list.Count} new video(s) found in your folders", false); RefreshFolders(); });
        App.Folders.FolderMissing += p => Dispatcher.BeginInvoke(() => Notify("Folder missing", p, true));
        App.Folders.Changed += () => Dispatcher.BeginInvoke(RefreshFolders);
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized && S.MinimizeToTray) Hide(); };

        LoadSettingsToUi();
        _loading = false;
        RefreshAll(); RefreshLibraries(); RefreshFolders();
    }

    // ---------- shell ----------
    void Notify(string title, string msg, bool err)
    {
        if (err && !S.NotifyErrors) return;
        if (title == "Wallpaper applied" && !S.NotifyApplied) return;
        _tray.Balloon(title, msg, err);
    }
    void ShowFromTray() { Show(); WindowState = WindowState.Normal; Activate(); }
    void ExitApp() { _exiting = true; _tray.Dispose(); Application.Current.Shutdown(); }
    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_exiting && S.CloseToTray) { e.Cancel = true; Hide(); return; }
        base.OnClosing(e);
    }

    void OnNav(object s, RoutedEventArgs e)
    {
        if (_pages.Count == 0) return;
        var tag = (string)((RadioButton)s).Tag;
        foreach (var kv in _pages) kv.Value.Visibility = kv.Key == tag ? Visibility.Visible : Visibility.Collapsed;
        if (S.Animations) _pages[tag].BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
        RefreshLibraries(); RefreshFolders(); RefreshAll();
    }

    // ---------- refresh ----------
    static ImageSource? LoadImage(string? p)
    {
        try { if (p == null || !File.Exists(p)) return null; var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(p); b.EndInit(); b.Freeze(); return b; }
        catch { return null; }
    }

    async void RefreshAll()
    {
        var cur = S.CurrentPath;
        TxtName.Text = cur == null ? "Nothing applied yet" : Path.GetFileNameWithoutExtension(cur);
        TxtStatus.Text = cur == null ? "Pick a wallpaper from Default Wallpapers, My Videos, URL Wallpapers — or enable Automation."
            : C.Player.IsPaused ? (C.AutoPaused ? "Paused automatically (fullscreen app or battery)" : "Paused") : "Playing · " + S.CurrentSource;
        BtnPause.Content = S.UserPaused ? "Resume" : "Pause";
        var all = App.Db.GetWallpapers();
        TxtCount.Text = $"{all.Count} wallpapers";
        TxtAuto.Text = S.AutoEnabled ? $"On · every {IntervalLabel()} · {(S.RandomOrder ? "random" : "sequential")}" : "Off";
        TxtNext.Text = S.AutoEnabled && S.NextChangeUtc is { } n ? $"   Next change: {n.ToLocalTime():t}" : "";
        QuickMute.IsChecked = S.Muted; QuickLoop.IsChecked = S.Loop;
        RecentList.ItemsSource = App.Db.RecentHistory(8).Select(h => new { Name = Path.GetFileNameWithoutExtension(h.path), Path = h.path, Source = h.src }).ToList();
        HistoryList.ItemsSource = App.Db.RecentHistory(50).Select(h => Path.GetFileNameWithoutExtension(h.path) + "   (" + h.src + ")").ToList();
        var w = all.FirstOrDefault(x => x.Path == cur);
        var thumb = w?.ThumbPath ?? (cur != null ? await App.Media.ThumbnailAsync(cur) : null);
        HomePreview.Source = LoadImage(thumb);
    }

    string IntervalLabel() => Intervals.FirstOrDefault(i => i.Item2 == S.IntervalMinutes).Item1 ?? $"{S.IntervalMinutes} min";

    void RefreshLibraries()
    {
        DefaultsList.ItemsSource = App.Db.GetWallpapers(WallpaperSource.Default); DefaultsEmpty.Visibility = ((List<Wallpaper>)DefaultsList.ItemsSource).Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UrlList.ItemsSource = App.Db.GetWallpapers(WallpaperSource.Url);
        var q = SearchBox?.Text?.Trim() ?? "";
        IEnumerable<Wallpaper> l = App.Db.GetWallpapers(WallpaperSource.Local).Where(w => q.Length == 0 || w.Name.Contains(q, StringComparison.OrdinalIgnoreCase));
        l = (SortBox?.SelectedIndex ?? 0) switch { 1 => l.OrderBy(w => w.Name), 2 => l.OrderByDescending(w => w.DurationMs), 3 => l.OrderByDescending(w => w.SizeBytes), _ => l };
        LocalList.ItemsSource = l.ToList();
    }

    void RefreshFolders()
    {
        var sel = (FolderList.SelectedItem as FolderRow)?.Path;
        var rows = App.Db.GetFolders().Select(f => new FolderRow { F = f, Status = !Directory.Exists(f.Path) ? "⚠ Folder missing" : $"{App.Folders.VideosIn(f.Path).Count()} supported video(s)" + (f.Enabled ? "" : " · disabled") }).ToList();
        FolderList.ItemsSource = rows; FolderList.SelectedItem = rows.FirstOrDefault(r => r.Path == sel);
    }

    // ---------- library actions ----------
    void OnApply(object s, RoutedEventArgs e) { var w = (Wallpaper)((FrameworkElement)s).Tag; C.Apply(w.Path, w.Source); }
    void OnApplyRecent(object s, RoutedEventArgs e) { dynamic d = ((FrameworkElement)s).Tag; C.Apply((string)d.Path, (WallpaperSource)d.Source); }
    void OnPreview(object s, RoutedEventArgs e)
    {
        var w = (Wallpaper)((FrameworkElement)s).Tag;
        if (!File.Exists(w.Path)) { MessageBox.Show("File not found:\n" + w.Path, "AETHER"); return; }
        new PreviewWindow(w.Path).Show();
    }
    void OnRemove(object s, RoutedEventArgs e)
    {
        var w = (Wallpaper)((FrameworkElement)s).Tag;
        if (w.Source == WallpaperSource.Default) { MessageBox.Show("Bundled wallpapers can't be removed.", "AETHER"); return; }
        if (w.Source == WallpaperSource.Url)
        {
            var r = MessageBox.Show("Also delete the downloaded copy stored by AETHER?\n\nYes = remove entry and file\nNo = remove entry only", "Remove URL wallpaper", MessageBoxButton.YesNoCancel);
            if (r == MessageBoxResult.Cancel) return;
            App.Db.RemoveWallpaper(w.Id);
            if (r == MessageBoxResult.Yes && S.CurrentPath != w.Path) try { File.Delete(w.Path); } catch (Exception ex) { Log.Error("Delete", ex); }
        }
        else { App.Db.RemoveWallpaper(w.Id); }    // My Videos: library entry only, original file is never touched
        RefreshLibraries(); RefreshAll();
    }
    void OnSearch(object s, RoutedEventArgs e) { if (!_loading && IsLoaded) RefreshLibraries(); }

    async void OnImport(object s, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Filter = "Videos|*.mp4;*.mkv;*.mov;*.avi;*.webm" };
        if (dlg.ShowDialog() != true) return;
        int ok = 0; var errs = new List<string>();
        foreach (var f in dlg.FileNames)
        {
            var wp = await App.Media.ProbeAsync(f, WallpaperSource.Local);
            if (wp == null) { errs.Add(Path.GetFileName(f) + " — unsupported or corrupted"); continue; }
            wp.ThumbPath = await App.Media.ThumbnailAsync(f);
            if (App.Db.UpsertWallpaper(wp)) ok++; else errs.Add(Path.GetFileName(f) + " — already in library");
        }
        RefreshLibraries(); RefreshAll();
        if (errs.Count > 0) MessageBox.Show($"Imported {ok}.\n\nSkipped:\n" + string.Join("\n", errs), "AETHER");
    }

    // ---------- URL ----------
    void OnUrlChanged(object s, TextChangedEventArgs e) { if (UrlBox.Text.Length == 0) { UrlStatus.Text = ""; return; } UrlStatus.Text = DownloadService.ValidateUrl(UrlBox.Text).Message; }
    async void OnDownload(object s, RoutedEventArgs e)
    {
        var v = DownloadService.ValidateUrl(UrlBox.Text);
        if (!v.Ok) { UrlStatus.Text = v.Message; return; }
        _dlCts = new CancellationTokenSource(); BtnDownload.IsEnabled = false; BtnCancel.IsEnabled = true; DlProgress.Value = 0; UrlStatus.Text = "Downloading…";
        var (ok, msg, _) = await App.Downloads.DownloadAsync(v.Uri!, new Progress<double>(p => DlProgress.Value = p), _dlCts.Token);
        UrlStatus.Text = msg; BtnDownload.IsEnabled = true; BtnCancel.IsEnabled = false;
        if (S.NotifyDownload) Notify(ok ? "Download completed" : "Download failed", msg, !ok);
        if (ok) UrlBox.Clear();
        RefreshLibraries(); RefreshAll();
    }
    void OnCancelDownload(object s, RoutedEventArgs e) => _dlCts?.Cancel();

    // ---------- folders ----------
    void OnAddFolder(object s, RoutedEventArgs e)
    {
        using var d = new Forms.FolderBrowserDialog { Description = "Choose a folder of videos for automatic wallpapers" };
        if (d.ShowDialog() != Forms.DialogResult.OK) return;
        if (!App.Db.AddFolder(d.SelectedPath)) MessageBox.Show("That folder is already in the list.", "AETHER");
        App.Folders.StartWatching(); RefreshFolders();
    }
    void OnRemoveFolder(object s, RoutedEventArgs e) { if (FolderList.SelectedItem is FolderRow r) { App.Db.RemoveFolder(r.F.Id); App.Folders.StartWatching(); RefreshFolders(); FolderContents.ItemsSource = null; } }
    void OnRescan(object s, RoutedEventArgs e) { App.Folders.Rescan(true); RefreshFolders(); }
    void OnFolderToggle(object s, RoutedEventArgs e) { var r = (FolderRow)((FrameworkElement)s).Tag; App.Db.SetFolderEnabled(r.F.Id, ((CheckBox)s).IsChecked == true); App.Folders.StartWatching(); RefreshFolders(); }
    void OnFolderSelected(object s, SelectionChangedEventArgs e) =>
        FolderContents.ItemsSource = (FolderList.SelectedItem as FolderRow) is { } r ? App.Folders.VideosIn(r.Path).Select(Path.GetFileName).ToList() : null;

    // ---------- automation ----------
    void OnAutoToggle(object s, RoutedEventArgs e)
    {
        if (ChkAuto.IsChecked == true && !App.Db.GetFolders().Any(f => f.Enabled))
        { MessageBox.Show("Add and enable at least one folder first (Folders page). Automation only uses your folders.", "AETHER"); ChkAuto.IsChecked = false; return; }
        C.SetAutomation(ChkAuto.IsChecked == true);
        if (S.AutoEnabled && App.Folders.EnabledVideos().Count == 0) Notify("No videos available", "Your enabled folders contain no playable videos.", true);
    }
    void OnIntervalChanged(object s, SelectionChangedEventArgs e)
    {
        if (_loading || CmbInterval.SelectedIndex < 0) return;
        int m = Intervals[CmbInterval.SelectedIndex].Item2;
        bool custom = m < 0; TxtCustom.Visibility = LblCustom.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        if (!custom) { S.IntervalMinutes = m; C.ScheduleNext(); }
    }
    void OnCustomChanged(object s, RoutedEventArgs e) { if (int.TryParse(TxtCustom.Text, out var m) && m >= 1 && m <= 10080) { S.IntervalMinutes = m; C.ScheduleNext(); } else TxtCustom.Text = S.IntervalMinutes.ToString(); }
    void OnModeChanged(object s, SelectionChangedEventArgs e) { if (_loading) return; S.RandomOrder = CmbMode.SelectedIndex == 0; App.Settings.Save(); }
    void OnAvoidChanged(object s, RoutedPropertyChangedEventArgs<double> e) { LblAvoid.Text = ((int)SldAvoid.Value).ToString(); if (_loading) return; S.AvoidRecent = (int)SldAvoid.Value; App.Settings.Save(); }
    void OnChangeNow(object s, RoutedEventArgs e) { if (!App.Db.GetFolders().Any(f => f.Enabled)) { MessageBox.Show("No enabled folders. Add one on the Folders page.", "AETHER"); return; } C.ChangeFromFolders(); }
    void OnClearHistory(object s, RoutedEventArgs e) { App.Db.ClearHistory(); RefreshAll(); }

    // ---------- home controls ----------
    void OnPrev(object s, RoutedEventArgs e) => C.Previous();
    void OnNext(object s, RoutedEventArgs e) => C.Next();
    void OnPause(object s, RoutedEventArgs e) => C.TogglePause();
    void OnQuick(object s, RoutedEventArgs e) { S.Muted = QuickMute.IsChecked == true; S.Loop = QuickLoop.IsChecked == true; C.ApplyPlaybackSettings(); LoadSettingsToUi(); if (!S.Loop) Notify("Loop off", "Takes effect the next time a wallpaper is applied.", false); }

    // ---------- settings ----------
    void LoadSettingsToUi()
    {
        bool prev = _loading; _loading = true;
        ChkStartup.IsChecked = S.StartWithWindows; ChkCloseTray.IsChecked = S.CloseToTray; ChkMinTray.IsChecked = S.MinimizeToTray;
        ChkNApplied.IsChecked = S.NotifyApplied; ChkNAuto.IsChecked = S.NotifyAuto; ChkNNew.IsChecked = S.NotifyNewVideo; ChkNDl.IsChecked = S.NotifyDownload; ChkNErr.IsChecked = S.NotifyErrors;
        CmbTheme.SelectedIndex = S.Theme switch { "Dark" => 0, "Light" => 2, _ => 1 }; ChkAnim.IsChecked = S.Animations;
        ChkLoop.IsChecked = S.Loop; ChkMute.IsChecked = S.Muted; SldVol.Value = S.Volume; SldSpeed.Value = S.Speed; SldBri.Value = S.Brightness; SldCon.Value = S.Contrast; SldSat.Value = S.Saturation;
        CmbAspect.SelectedIndex = S.Aspect switch { "Fit" => 1, "Stretch" => 2, _ => 0 };
        CmbPerf.SelectedIndex = S.PerfMode switch { "Low" => 0, "High" => 2, _ => 1 }; ChkHw.IsChecked = S.HwAccel; ChkFull.IsChecked = S.PauseOnFullscreen; ChkBatt.IsChecked = S.PauseOnBattery;
        ChkAllMon.IsChecked = S.AllMonitors;
        MonitorList.ItemsSource = Forms.Screen.AllScreens.Select(sc => $"{sc.DeviceName.TrimStart('\\', '.')}  ·  {sc.Bounds.Width}×{sc.Bounds.Height}  ·  aspect {Aspect(sc.Bounds.Width, sc.Bounds.Height)}{(sc.Primary ? "  ·  primary" : "")}").ToList();
        TxtDlDir.Text = string.IsNullOrWhiteSpace(S.DownloadDir) ? AppPaths.Downloads : S.DownloadDir; UpdateCacheLabel();
        ChkAuto.IsChecked = S.AutoEnabled; CmbMode.SelectedIndex = S.RandomOrder ? 0 : 1; SldAvoid.Value = S.AvoidRecent; LblAvoid.Text = S.AvoidRecent.ToString();
        int idx = Array.FindIndex(Intervals, i => i.Item2 == S.IntervalMinutes);
        if (idx < 0) { idx = Intervals.Length - 1; TxtCustom.Text = S.IntervalMinutes.ToString(); TxtCustom.Visibility = LblCustom.Visibility = Visibility.Visible; }
        CmbInterval.SelectedIndex = idx;
        LblVol.Text = $"{S.Volume}"; LblSpeed.Text = $"{S.Speed:F2}×"; LblBri.Text = $"{S.Brightness:F2}"; LblCon.Text = $"{S.Contrast:F2}"; LblSat.Text = $"{S.Saturation:F2}";
        _loading = prev;
    }
    static string Aspect(int w, int h) { int a = w, b = h; while (b != 0) (a, b) = (b, a % b); return $"{w / a}:{h / a}"; }

    void OnSetting(object s, RoutedEventArgs e)
    {
        if (_loading) return;
        bool hwBefore = S.HwAccel; string perfBefore = S.PerfMode, themeBefore = S.Theme; bool allMonBefore = S.AllMonitors;
        S.StartWithWindows = ChkStartup.IsChecked == true; S.CloseToTray = ChkCloseTray.IsChecked == true; S.MinimizeToTray = ChkMinTray.IsChecked == true;
        S.NotifyApplied = ChkNApplied.IsChecked == true; S.NotifyAuto = ChkNAuto.IsChecked == true; S.NotifyNewVideo = ChkNNew.IsChecked == true; S.NotifyDownload = ChkNDl.IsChecked == true; S.NotifyErrors = ChkNErr.IsChecked == true;
        S.Theme = new[] { "Dark", "AMOLED", "Light" }[Math.Max(0, CmbTheme.SelectedIndex)]; S.Animations = ChkAnim.IsChecked == true;
        S.PerfMode = new[] { "Low", "Balanced", "High" }[Math.Max(0, CmbPerf.SelectedIndex)]; S.HwAccel = ChkHw.IsChecked == true;
        S.PauseOnFullscreen = ChkFull.IsChecked == true; S.PauseOnBattery = ChkBatt.IsChecked == true; S.AllMonitors = ChkAllMon.IsChecked == true;
        StartupService.Set(S.StartWithWindows);
        if (S.Theme != themeBefore) ThemeService.Apply(S);
        App.Settings.Save();
        if ((hwBefore != S.HwAccel || perfBefore != S.PerfMode || allMonBefore != S.AllMonitors) && S.CurrentPath != null) C.Apply(S.CurrentPath, S.CurrentSource, announce: false, record: false);   // engine args / monitor set changed
    }
    void OnAccent(object s, RoutedEventArgs e) { S.Accent = (string)((Button)s).Tag; ThemeService.Apply(S); App.Settings.Save(); }

    void OnPlayback(object s, RoutedEventArgs e)
    {
        if (_loading) return;
        S.Loop = ChkLoop.IsChecked == true; S.Muted = ChkMute.IsChecked == true; S.Aspect = new[] { "Fill", "Fit", "Stretch" }[Math.Max(0, CmbAspect.SelectedIndex)];
        C.ApplyPlaybackSettings();
        if (S.CurrentPath != null && sender_is_loop(s)) C.Apply(S.CurrentPath, S.CurrentSource, announce: false, record: false);   // loop is a media option -> reload
    }
    static bool sender_is_loop(object s) => s is CheckBox c && c.Name == "ChkLoop";
    void OnSlider(object s, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded) return;
        LblVol.Text = $"{(int)SldVol.Value}"; LblSpeed.Text = $"{SldSpeed.Value:F2}×"; LblBri.Text = $"{SldBri.Value:F2}"; LblCon.Text = $"{SldCon.Value:F2}"; LblSat.Text = $"{SldSat.Value:F2}";
        if (_loading) return;
        S.Volume = (int)SldVol.Value; S.Speed = SldSpeed.Value; S.Brightness = SldBri.Value; S.Contrast = SldCon.Value; S.Saturation = SldSat.Value;
        C.ApplyPlaybackSettings();
    }
    void OnResetPlayback(object s, RoutedEventArgs e) { var d = new AppSettings(); S.Loop = d.Loop; S.Muted = d.Muted; S.Volume = d.Volume; S.Speed = d.Speed; S.Brightness = d.Brightness; S.Contrast = d.Contrast; S.Saturation = d.Saturation; S.Aspect = d.Aspect; LoadSettingsToUi(); C.ApplyPlaybackSettings(); }

    void OnMonitorVideo(object s, RoutedEventArgs e)
    {
        int i = MonitorList.SelectedIndex; if (i < 0) { MessageBox.Show("Select a monitor first.", "AETHER"); return; }
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Videos|*.mp4;*.mkv;*.mov;*.avi;*.webm" };
        if (dlg.ShowDialog() == true) C.Apply(dlg.FileName, WallpaperSource.Local, Forms.Screen.AllScreens[i].DeviceName);
    }

    void OnBrowseDl(object s, RoutedEventArgs e) { using var d = new Forms.FolderBrowserDialog(); if (d.ShowDialog() == Forms.DialogResult.OK) { S.DownloadDir = d.SelectedPath; TxtDlDir.Text = d.SelectedPath; App.Settings.Save(); } }
    static long DirSize(string p) => Directory.Exists(p) ? new DirectoryInfo(p).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0;
    void UpdateCacheLabel() => TxtCache.Text = $"Thumbnails: {DirSize(AppPaths.Thumbs) / 1048576.0:F1} MB · Temp: {DirSize(AppPaths.Temp) / 1048576.0:F1} MB · Downloads: {DirSize(AppPaths.Downloads) / 1048576.0:F1} MB";
    void OnClearThumbs(object s, RoutedEventArgs e) { foreach (var f in Directory.GetFiles(AppPaths.Thumbs)) try { File.Delete(f); } catch { } UpdateCacheLabel(); }
    void OnClearTemp(object s, RoutedEventArgs e) { foreach (var f in Directory.GetFiles(AppPaths.Temp)) try { File.Delete(f); } catch { } UpdateCacheLabel(); }

    void OnRestoreDefaults(object s, RoutedEventArgs e)
    {
        if (MessageBox.Show("Restore all settings to defaults? Your library and folders are kept.", "AETHER", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        var cur = S.CurrentPath; var src = S.CurrentSource;
        App.Settings.RestoreDefaults(); S.CurrentPath = cur; S.CurrentSource = src;
        StartupService.Set(false); ThemeService.Apply(S); LoadSettingsToUi(); C.ApplyPlaybackSettings();
    }
}

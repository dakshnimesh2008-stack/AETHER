# AETHER — Your Desktop. Your Atmosphere.

A Windows 10/11 live-wallpaper app: C# · .NET 10 · WPF · LibVLCSharp · SQLite · Inno Setup.

> **Status: source complete, NOT yet compiled or run by the author's tooling.** The code was written in a Linux
> sandbox with no .NET SDK, no Windows and no network, so nothing below is "verified working" until you run the
> CI workflow and the manual test checklist. See *Verification status*.

## Build
Requirements: Windows 10/11 x64, .NET 10 SDK, (Inno Setup 6 for the installer), PowerShell.

```powershell
./scripts/fetch-deps.ps1                       # ffmpeg (LGPL) for thumbnails
./scripts/fetch-default-wallpapers.ps1         # after you fill assets/wallpapers.manifest.json
dotnet test tests/Aether.Tests
dotnet publish src/Aether/Aether.csproj -c Release -r win-x64 --self-contained true -o publish/win-x64
iscc /DAppVersion=1.0.0 installer\AETHER.iss   # -> dist\AETHER-Setup.exe
```
Or push to GitHub: `.github/workflows/build.yml` produces `AETHER-Setup.exe` and a portable ZIP as artifacts.
LibVLC (the `VideoLAN.LibVLC.Windows` NuGet package) is bundled in the publish output, so VLC need not be installed.

## How it works
* **Desktop hosting** (`DesktopHost.cs`): sends `0x052C` to `Progman` to create the `WorkerW` layer behind the icons, then creates one
  native child window per monitor inside it. LibVLC renders into those HWNDs (`MediaPlayer.Hwnd`). Icons (SHELLDLL_DefView) stay above;
  the taskbar is untouched. Handles both the classic and the Windows 11 24H2 window layout. On exit the static wallpaper is restored.
* **Folder-only automation** (`WallpaperController.ChangeFromFolders`): candidates come from `FolderService.EnabledVideos()` only — never from
  Defaults, My Videos or URL libraries. No videos ⇒ a notification and **no change** (no silent fallback). The schedule is persisted
  (`NextChangeUtc`), so it resumes after restart (an overdue change fires shortly after launch).
* **URL import** (`DownloadService.cs`): http(s) only; known page sites (YouTube, Instagram, …) are rejected as non-direct; HTML responses rejected;
  401/403 reported, never bypassed; size cap; container-signature check; LibVLC decode probe; SHA-256 duplicate detection; stored as data, never executed.
* **Data**: SQLite (`%LOCALAPPDATA%\AETHER\aether.db`) for library/folders/history/downloads; JSON (`settings.json`, atomic write) for settings.

## Known limitations (honest)
* **Bundled wallpapers are not included.** I can't verify video licences or download files from my environment, and the spec forbids fake entries.
  Add 5–6 licensed videos (see `src/Aether/Assets/Wallpapers/README.md`); until then the Default page shows an empty state.
* **Per-monitor playback**: independent video per monitor is implemented (one player per screen) but untested on real multi-monitor rigs. Monitors with mixed DPI are the main risk.
* **Fill / Fit / Stretch** use LibVLC crop/aspect on the monitor's pixel ratio; exact behaviour should be eyeballed.
* **Low/Balanced/High** modes only change decoder threading / loop-filter skipping and hardware decode flags — they do not change resolution or frame rate.
* **Loop = off** holds the last frame; "Play once" restarts only when a wallpaper is re-applied. Toggling Loop re-applies the current wallpaper.
* **Pause on fullscreen** uses `SHQueryUserNotificationState` (detects D3D fullscreen / presentation / busy state); borderless-windowed games may not trigger it.
* **Notifications** are tray balloon/toast notifications, not custom-designed popups.
* **UI** uses code-behind rather than strict MVVM, and Language is English only.
* **Audio is muted by default**; audio from a desktop-hosted window plays like any app.
* Web-page links (YouTube etc.) are intentionally unsupported; a direct file URL is required.
* AETHER does not replace the Windows lock-screen wallpaper.

## Verification status (fill in after running)
| Area | Status |
|---|---|
| WallpaperPicker logic (unit tests written) | written, **not run** |
| Compile of WPF app | **not compiled** |
| Desktop hosting on Win10 / Win11 / 24H2 | **untested** |
| Folder automation, intervals, restart resume | **untested** |
| URL import, local import, thumbnails | **untested** |
| Tray, startup, theme, settings persistence | **untested** |
| Fullscreen / battery pause | **untested** |
| Multi-monitor | **untested** |
| Installer / uninstaller | **untested** |

## Manual test checklist
First launch · default wallpapers · import 1 / many videos · URL import (direct mp4, page link rejected, 404, cancel) · add/disable/remove folders ·
drop a new file into a watched folder · delete a file · random + sequential · every interval + custom · empty folders ⇒ notification, no change ·
restart mid-interval · Play/Pause/Loop/Mute/Volume/Speed/Brightness/Contrast/Saturation/Aspect · theme switch · persistence · start with Windows ·
tray menu · fullscreen game · unplug power · 2 monitors · missing/corrupt file · install · uninstall (+ data-removal prompt).

## Licences
MIT for AETHER code. LibVLC/LibVLCSharp and FFmpeg builds are LGPL — keep their notices and dynamic linking as shipped.

using System;
using System.Collections.Generic;
using System.Windows.Forms;
using Aether.Helpers;

namespace Aether.Services;

/// Embeds one native child window per monitor inside the desktop's WorkerW window
/// (behind the icon layer), the same technique used by other live-wallpaper apps.
/// Desktop icons live in SHELLDLL_DefView, which stays above this window.
public sealed class DesktopHost : IDisposable
{
    IntPtr _workerW;
    readonly Dictionary<string, IntPtr> _windows = new();

    public bool Attach()
    {
        var progman = Native.FindWindow("Progman", null);
        if (progman == IntPtr.Zero) return false;
        // Ask Progman to spawn the WorkerW behind the icons.
        Native.SendMessageTimeout(progman, 0x052C, new IntPtr(0xD), new IntPtr(1), 0, 1000, out _);
        Native.SendMessageTimeout(progman, 0x052C, IntPtr.Zero, IntPtr.Zero, 0, 1000, out _);

        _workerW = IntPtr.Zero;
        // Windows 10 / early Win11: top-level WorkerW that follows the one holding SHELLDLL_DefView.
        Native.EnumWindows((top, _) =>
        {
            if (Native.FindWindowEx(top, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
                _workerW = Native.FindWindowEx(IntPtr.Zero, top, "WorkerW", null);
            return true;
        }, IntPtr.Zero);
        // Windows 11 24H2+: WorkerW is a child of Progman.
        if (_workerW == IntPtr.Zero) _workerW = Native.FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
        if (_workerW == IntPtr.Zero) Log.Error("WorkerW not found - live wallpaper cannot attach");
        return _workerW != IntPtr.Zero;
    }

    /// Returns (or creates) the render surface HWND for a given screen.
    public IntPtr GetSurface(Screen screen)
    {
        if (_workerW == IntPtr.Zero && !Attach()) return IntPtr.Zero;
        Native.GetWindowRect(_workerW, out var pr);
        int x = screen.Bounds.X - pr.Left, y = screen.Bounds.Y - pr.Top;
        if (_windows.TryGetValue(screen.DeviceName, out var h) && h != IntPtr.Zero)
        {
            Native.MoveWindow(h, x, y, screen.Bounds.Width, screen.Bounds.Height, true);
            return h;
        }
        h = Native.CreateWindowEx(0, "Static", "AETHER", Native.WS_CHILD | Native.WS_VISIBLE | Native.WS_CLIPSIBLINGS,
            x, y, screen.Bounds.Width, screen.Bounds.Height, _workerW, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (h == IntPtr.Zero) { Log.Error("CreateWindowEx failed for " + screen.DeviceName); return IntPtr.Zero; }
        _windows[screen.DeviceName] = h;
        return h;
    }

    public void Release(string device)
    {
        if (_windows.Remove(device, out var h)) Native.DestroyWindow(h);
    }

    public void Dispose()
    {
        foreach (var h in _windows.Values) Native.DestroyWindow(h);
        _windows.Clear();
        // Ask Windows to repaint the user's normal static wallpaper.
        Native.SystemParametersInfo(Native.SPI_SETDESKWALLPAPER, 0, null, Native.SPIF_UPDATE | Native.SPIF_SENDCHANGE);
    }
}

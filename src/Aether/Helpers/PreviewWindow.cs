using System;
using System.Drawing;
using System.Windows.Forms;
using LibVLCSharp.Shared;

namespace Aether.Helpers;

/// Small standalone preview player (never touches the desktop wallpaper).
public sealed class PreviewWindow : Form
{
    readonly LibVLC _vlc = new("--quiet"); readonly MediaPlayer _mp; readonly Panel _surface = new() { Dock = DockStyle.Fill, BackColor = Color.Black };
    public PreviewWindow(string path)
    {
        Text = "Preview — " + System.IO.Path.GetFileName(path); Size = new Size(960, 580); StartPosition = FormStartPosition.CenterScreen; BackColor = Color.Black;
        Controls.Add(_surface); CreateControl();
        _mp = new MediaPlayer(_vlc) { Hwnd = _surface.Handle, Mute = true };
        using var m = new Media(_vlc, path, FromType.FromPath); m.AddOption(":input-repeat=65535"); _mp.Play(m);
        FormClosed += (_, _) => { _mp.Stop(); _mp.Dispose(); _vlc.Dispose(); };
    }
}

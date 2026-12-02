using System.Windows;
using System.Windows.Media;
using Aether.Models;

namespace Aether.Services;

public static class ThemeService
{
    public static void Apply(AppSettings s)
    {
        var r = System.Windows.Application.Current.Resources;
        (string bg, string surf, string surf2, string text, string sub, string border) = s.Theme switch
        {
            "Light" => ("#F3F4F8", "#FFFFFF", "#ECEEF4", "#14151A", "#5E6372", "#DADDE6"),
            "Dark"  => ("#16171C", "#1F2127", "#282B33", "#F2F3F7", "#9AA0AE", "#323641"),
            _       => ("#000000", "#0B0B0E", "#15161B", "#F4F5F9", "#8F95A3", "#1D1F26"),   // AMOLED
        };
        void Set(string key, string hex) => r[key] = new SolidColorBrush((System.Windows.Media.Color)ColorConverter.ConvertFromString(hex));
        Set("BgBrush", bg); Set("SurfaceBrush", surf); Set("Surface2Brush", surf2); Set("TextBrush", text); Set("SubTextBrush", sub);
        Set("BorderBrushX", border); Set("AccentBrush", s.Accent);
    }
}

using System.Windows.Media;

namespace PulseDrop
{
    public class ThemePalette
    {
        public bool IsDark;
        public Color BgOuter;
        public Color BgTopbar;
        public Color BgCanvas;
        public Color BgSurface;
        public Color BgElevated;
        public Color BgInput;
        public Color Border;
        public Color BorderStrong;
        public Color Text;
        public Color TextMuted;
        public Color TextDim;
        public Color Accent;
        public Color AccentBright;
        public Color Success;
        public Color Warn;
        public Color Danger;

        public static ThemePalette Dark()
        {
            ThemePalette p = new ThemePalette();
            p.IsDark = true;
            p.BgOuter = Color.FromRgb(18, 17, 24);
            p.BgTopbar = Color.FromArgb(236, 22, 21, 29);
            p.BgCanvas = Color.FromRgb(23, 22, 29);
            p.BgSurface = Color.FromArgb(245, 31, 30, 39);
            p.BgElevated = Color.FromRgb(42, 41, 52);
            p.BgInput = Color.FromArgb(236, 27, 26, 35);
            p.Border = Color.FromArgb(255, 48, 46, 60);
            p.BorderStrong = Color.FromArgb(255, 68, 65, 84);
            p.Text = Color.FromRgb(245, 245, 249);
            p.TextMuted = Color.FromRgb(172, 170, 185);
            p.TextDim = Color.FromRgb(118, 117, 138);
            p.Accent = Color.FromRgb(217, 24, 86);
            p.AccentBright = Color.FromRgb(255, 59, 115);
            p.Success = Color.FromRgb(48, 209, 88);
            p.Warn = Color.FromRgb(255, 159, 10);
            p.Danger = Color.FromRgb(255, 69, 58);
            return p;
        }

        public static ThemePalette Light()
        {
            ThemePalette p = new ThemePalette();
            p.IsDark = false;
            p.BgOuter = Color.FromRgb(238, 239, 245);
            p.BgTopbar = Color.FromArgb(248, 255, 255, 255);
            p.BgCanvas = Color.FromRgb(245, 246, 251);
            p.BgSurface = Color.FromArgb(252, 255, 255, 255);
            p.BgElevated = Color.FromRgb(234, 235, 242);
            p.BgInput = Color.FromRgb(255, 255, 255);
            p.Border = Color.FromRgb(218, 220, 232);
            p.BorderStrong = Color.FromRgb(192, 195, 212);
            p.Text = Color.FromRgb(24, 24, 30);
            p.TextMuted = Color.FromRgb(84, 86, 104);
            p.TextDim = Color.FromRgb(132, 134, 152);
            p.Accent = Color.FromRgb(206, 20, 76);
            p.AccentBright = Color.FromRgb(230, 34, 94);
            p.Success = Color.FromRgb(18, 158, 92);
            p.Warn = Color.FromRgb(208, 122, 0);
            p.Danger = Color.FromRgb(216, 48, 56);
            return p;
        }
    }
}

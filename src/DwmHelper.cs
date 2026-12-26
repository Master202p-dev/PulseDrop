using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Shell;

namespace PulseDrop
{
    public static class DwmHelper
    {
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static void ApplyChrome(Window win, int cornerRadius, int resizeBorder)
        {
            if (win == null) return;
            win.WindowStyle = WindowStyle.None;
            win.AllowsTransparency = false;

            WindowChrome chrome = new WindowChrome();
            chrome.CaptionHeight = 0;
            chrome.CornerRadius = new CornerRadius(cornerRadius);
            chrome.GlassFrameThickness = new Thickness(1);
            chrome.ResizeBorderThickness = new Thickness(resizeBorder);
            chrome.UseAeroCaptionButtons = false;
            WindowChrome.SetWindowChrome(win, chrome);
        }

        public static void ApplyNativeRoundedCorners(Window win, bool isDark)
        {
            if (win == null) return;
            try
            {
                IntPtr hwnd = new WindowInteropHelper(win).Handle;
                if (hwnd == IntPtr.Zero) return;

                int darkVal = isDark ? 1 : 0;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkVal, sizeof(int));

                int cornerPref = DWMWCP_ROUND;
                DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, sizeof(int));
            }
            catch { }
        }
    }
}

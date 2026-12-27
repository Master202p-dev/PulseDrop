using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace PulseDrop
{
    /// <summary>
    /// High-refresh-rate unlock (144+ FPS / monitor native Hz) and Spring Follow window drag physics.
    /// Runs at 0% CPU when idle; operates strictly in physical screen pixels for crisp High-DPI support.
    /// </summary>
    public sealed class SmoothWindowPhysics
    {
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const int ENUM_CURRENT_SETTINGS = -1;
        private const double STIFFNESS = 250.0;
        private const double DAMPING = 24.0;
        private const double SUB_STEP = 1.0 / 240.0;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        }

        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT lpPoint);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern bool EnumDisplaySettings(string dev, int mode, ref DEVMODE dm);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT r);

        private static bool _fpsUnlocked;
        public static int TargetFps { get; private set; }

        public static void UnlockHighRefreshRate()
        {
            if (_fpsUnlocked) return;
            _fpsUnlocked = true;
            int hz = 144;
            try
            {
                DEVMODE dm = new DEVMODE();
                dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
                if (EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref dm) && dm.dmDisplayFrequency > hz)
                    hz = dm.dmDisplayFrequency;
            }
            catch { }
            TargetFps = Math.Max(144, hz);
            try
            {
                Timeline.DesiredFrameRateProperty.OverrideMetadata(
                    typeof(Timeline),
                    new FrameworkPropertyMetadata { DefaultValue = TargetFps }
                );
            }
            catch { }
        }

        private readonly Window _win;
        private readonly UIElement _dragHandle;
        private readonly Action _onDoubleClick;
        private readonly Stopwatch _sw = new Stopwatch();
        private IntPtr _hwnd;
        private bool _dragging;
        private bool _pendingRestore;
        private POINT _restoreStartPt;
        private bool _loopActive;
        private double _x, _y, _vx, _vy, _tx, _ty, _offX, _offY, _lastSec;

        public SmoothWindowPhysics(Window win, UIElement dragHandle, Action onDoubleClick)
        {
            _win = win;
            _dragHandle = dragHandle;
            _onDoubleClick = onDoubleClick;
            _win.SourceInitialized += delegate { _hwnd = new WindowInteropHelper(_win).Handle; };
            _win.Closed += delegate { _dragging = false; _pendingRestore = false; StopLoop(); };
            _dragHandle.MouseLeftButtonDown += OnDown;
            _dragHandle.MouseMove += OnMove;
            _dragHandle.MouseLeftButtonUp += OnUp;
            _dragHandle.LostMouseCapture += delegate { _dragging = false; _pendingRestore = false; };
        }

        private void OnDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2)
            {
                if (_onDoubleClick != null) _onDoubleClick();
                return;
            }
            if (e.LeftButton != MouseButtonState.Pressed) return;
            if (_hwnd == IntPtr.Zero) _hwnd = new WindowInteropHelper(_win).Handle;
            POINT pt;
            RECT rc;
            if (!GetCursorPos(out pt) || !GetWindowRect(_hwnd, out rc)) return;

            if (_win.WindowState == WindowState.Maximized)
            {
                _pendingRestore = true;
                _restoreStartPt = pt;
                _dragHandle.CaptureMouse();
                return;
            }
            if (!SystemParameters.ClientAreaAnimation)
            {
                try { _win.DragMove(); } catch { }
                return;
            }

            _x = _tx = rc.Left;
            _y = _ty = rc.Top;
            _vx = _vy = 0;
            _offX = pt.X - rc.Left;
            _offY = pt.Y - rc.Top;
            _dragging = true;
            _dragHandle.CaptureMouse();
            StartLoop();
        }

        private void OnMove(object sender, MouseEventArgs e)
        {
            if (_pendingRestore)
            {
                if (e.LeftButton != MouseButtonState.Pressed)
                {
                    _pendingRestore = false;
                    if (_dragHandle.IsMouseCaptured) _dragHandle.ReleaseMouseCapture();
                    return;
                }
                POINT cur;
                if (!GetCursorPos(out cur)) return;
                if (Math.Abs(cur.X - _restoreStartPt.X) < 6 && Math.Abs(cur.Y - _restoreStartPt.Y) < 6) return;

                _pendingRestore = false;
                RECT maxRc;
                GetWindowRect(_hwnd, out maxRc);
                double maxW = Math.Max(1.0, maxRc.Right - maxRc.Left);
                double ratio = Math.Max(0.1, Math.Min(0.9, (cur.X - maxRc.Left) / maxW));

                _win.WindowState = WindowState.Normal;
                RECT normRc;
                if (!GetWindowRect(_hwnd, out normRc)) return;
                double normW = Math.Max(1.0, normRc.Right - normRc.Left);
                double newOffX = normW * ratio;
                double newOffY = Math.Min(42.0, Math.Max(12.0, cur.Y - maxRc.Top));
                double targetLeft = cur.X - newOffX;
                double targetTop = cur.Y - newOffY;
                SetWindowPos(_hwnd, IntPtr.Zero, (int)Math.Round(targetLeft), (int)Math.Round(targetTop), 0, 0,
                    SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);

                if (!SystemParameters.ClientAreaAnimation)
                {
                    if (_dragHandle.IsMouseCaptured) _dragHandle.ReleaseMouseCapture();
                    try { _win.DragMove(); } catch { }
                    return;
                }
                _x = _tx = targetLeft;
                _y = _ty = targetTop;
                _vx = _vy = 0;
                _offX = newOffX;
                _offY = newOffY;
                _dragging = true;
                StartLoop();
                return;
            }
            if (!_dragging) return;
            POINT pt;
            if (GetCursorPos(out pt))
            {
                _tx = pt.X - _offX;
                _ty = pt.Y - _offY;
            }
        }

        private void OnUp(object sender, MouseButtonEventArgs e)
        {
            _pendingRestore = false;
            if (!_dragging)
            {
                if (_dragHandle.IsMouseCaptured) _dragHandle.ReleaseMouseCapture();
                return;
            }
            _dragging = false;
            if (_dragHandle.IsMouseCaptured) _dragHandle.ReleaseMouseCapture();
        }

        private void StartLoop()
        {
            if (_loopActive) return;
            _loopActive = true;
            _sw.Restart();
            _lastSec = 0;
            CompositionTarget.Rendering += OnRenderFrame;
        }

        private void StopLoop()
        {
            if (!_loopActive) return;
            _loopActive = false;
            CompositionTarget.Rendering -= OnRenderFrame;
            _sw.Stop();
        }

        private void OnRenderFrame(object sender, EventArgs e)
        {
            if (_hwnd == IntPtr.Zero) { StopLoop(); return; }
            double now = _sw.Elapsed.TotalSeconds;
            double rem = Math.Min(0.05, Math.Max(0.001, now - _lastSec));
            _lastSec = now;
            while (rem > 0)
            {
                double dt = Math.Min(SUB_STEP, rem);
                rem -= dt;
                double ax = (_tx - _x) * STIFFNESS - _vx * DAMPING;
                double ay = (_ty - _y) * STIFFNESS - _vy * DAMPING;
                _vx += ax * dt;
                _vy += ay * dt;
                _x += _vx * dt;
                _y += _vy * dt;
            }
            SetWindowPos(_hwnd, IntPtr.Zero, (int)Math.Round(_x), (int)Math.Round(_y), 0, 0,
                SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);

            if (!_dragging && Math.Abs(_tx - _x) < 0.35 && Math.Abs(_ty - _y) < 0.35
                && Math.Abs(_vx) < 2.0 && Math.Abs(_vy) < 2.0)
            {
                SetWindowPos(_hwnd, IntPtr.Zero, (int)Math.Round(_tx), (int)Math.Round(_ty), 0, 0,
                    SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
                StopLoop();
            }
        }
    }
}

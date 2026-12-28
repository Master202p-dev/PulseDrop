using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace PulseDrop
{
    /// <summary>
    /// Native 1:1 window dragging (DragMove) and GPU Funnel Warp animation
    /// for open, minimize, and restore transitions (0% idle CPU, High-DPI aware, C# 5).
    /// </summary>
    public sealed class FunnelWindowAnimator
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int MONITOR_DEFAULTTONEAREST = 2;

        private const int COLS = 16;
        private const int ROWS = 24;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public int dwFlags;
        }

        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int idx);
        [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int idx, int val);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hWnd, int flags);
        [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr hMon, ref MONITORINFO mi);

        public static bool ReduceMotion
        {
            get { try { return !SystemParameters.ClientAreaAnimation; } catch { return false; } }
        }

        public static int Dur(int ms) { return ReduceMotion ? 1 : Math.Max(1, ms); }

        /// <summary>
        /// Attaches strictly 1:1 native DragMove() on the header while ignoring interactive buttons/inputs/clickable items.
        /// </summary>
        public static void AttachNativeDrag(Window win, UIElement dragHandle, Action onDoubleClick)
        {
            if (win == null || dragHandle == null) return;
            dragHandle.PreviewMouseLeftButtonDown += delegate (object s, MouseButtonEventArgs e)
            {
                if (e.LeftButton != MouseButtonState.Pressed) return;
                if (IsInteractiveChild(e.OriginalSource as DependencyObject, dragHandle)) return;
                if (e.ClickCount == 2)
                {
                    if (onDoubleClick != null) onDoubleClick();
                    e.Handled = true;
                    return;
                }
                try { win.DragMove(); } catch { }
            };
        }

        private static bool IsInteractiveChild(DependencyObject src, DependencyObject root)
        {
            DependencyObject cur = src;
            while (cur != null && cur != root)
            {
                if (cur is ButtonBase || cur is TextBoxBase) return true;
                FrameworkElement fe = cur as FrameworkElement;
                if (fe != null && fe.Cursor == Cursors.Hand) return true;
                cur = VisualTreeHelper.GetParent(cur);
            }
            return false;
        }

        private readonly Window _win;
        private readonly FrameworkElement _visualRoot;
        private Window _activeOverlay;
        private EventHandler _activeTick;
        private bool _animating;
        private bool _wasMinimized;
        private bool _closing;

        public bool SuppressAnimations { get; set; }

        public FunnelWindowAnimator(Window win, FrameworkElement visualRoot)
        {
            _win = win;
            _visualRoot = visualRoot;
            _win.StateChanged += OnStateChanged;
            _win.Closed += delegate { CleanupOverlay(); };
        }

        public void PlayOpen(int durationMs)
        {
            if (SuppressAnimations || ReduceMotion || _animating) { _win.Opacity = 1; return; }
            _win.UpdateLayout();
            RunFunnel(false, durationMs > 0 ? durationMs : 380, delegate { _win.Opacity = 1; });
        }

        public void AnimateMinimize(int durationMs)
        {
            if (_animating || _closing) return;
            if (SuppressAnimations || ReduceMotion) { _win.WindowState = WindowState.Minimized; return; }
            RunFunnel(true, durationMs > 0 ? durationMs : 380, delegate
            {
                _wasMinimized = true;
                _win.WindowState = WindowState.Minimized;
                _win.Opacity = 1;
            });
        }

        public void AnimateClose(Action onBeforeClose)
        {
            if (_closing) return;
            _closing = true;
            CleanupOverlay();
            if (onBeforeClose != null) onBeforeClose();
            if (SuppressAnimations || ReduceMotion || !_win.IsVisible)
            {
                try { _win.Close(); } catch { }
                return;
            }
            ScaleTransform sc = new ScaleTransform(1.0, 1.0);
            _visualRoot.RenderTransformOrigin = new Point(0.5, 0.5);
            _visualRoot.RenderTransform = sc;
            CubicEase easeIn = new CubicEase { EasingMode = EasingMode.EaseIn };
            Duration d = new Duration(TimeSpan.FromMilliseconds(150));
            DoubleAnimation fade = new DoubleAnimation(0.0, d) { EasingFunction = easeIn };
            DoubleAnimation sx = new DoubleAnimation(0.94, d) { EasingFunction = easeIn };
            DoubleAnimation sy = new DoubleAnimation(0.94, d) { EasingFunction = easeIn };
            fade.Completed += delegate { try { _win.Close(); } catch { } };
            sc.BeginAnimation(ScaleTransform.ScaleXProperty, sx);
            sc.BeginAnimation(ScaleTransform.ScaleYProperty, sy);
            _win.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        public bool IsClosing { get { return _closing; } }

        private void OnStateChanged(object sender, EventArgs e)
        {
            if ((_win.WindowState == WindowState.Normal || _win.WindowState == WindowState.Maximized) && _wasMinimized)
            {
                _wasMinimized = false;
                if (!SuppressAnimations && !ReduceMotion) PlayOpen(380);
            }
            else if (_win.WindowState == WindowState.Minimized)
            {
                _wasMinimized = true;
            }
        }

        private void CleanupOverlay()
        {
            if (_activeTick != null)
            {
                CompositionTarget.Rendering -= _activeTick;
                _activeTick = null;
            }
            _animating = false;
            if (_activeOverlay != null)
            {
                try { _activeOverlay.Close(); } catch { }
                _activeOverlay = null;
            }
        }

        private void RunFunnel(bool minimize, int durationMs, Action onDone)
        {
            IntPtr hwnd = new WindowInteropHelper(_win).Handle;
            if (hwnd == IntPtr.Zero || _visualRoot.ActualWidth < 8 || _visualRoot.ActualHeight < 8)
            {
                if (onDone != null) onDone();
                return;
            }

            MONITORINFO mi = new MONITORINFO();
            mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
            GetMonitorInfo(MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST), ref mi);

            PresentationSource ps = PresentationSource.FromVisual(_win);
            Matrix toDip = ps != null && ps.CompositionTarget != null
                ? ps.CompositionTarget.TransformFromDevice
                : Matrix.Identity;

            Point mTopLeft = toDip.Transform(new Point(mi.rcMonitor.Left, mi.rcMonitor.Top));
            Point mBotRight = toDip.Transform(new Point(mi.rcMonitor.Right, mi.rcMonitor.Bottom));
            Point wBotRight = toDip.Transform(new Point(mi.rcWork.Right, mi.rcWork.Bottom));

            double monLeft = mTopLeft.X;
            double monTop = mTopLeft.Y;
            double monW = Math.Max(1, mBotRight.X - mTopLeft.X);
            double monH = Math.Max(1, mBotRight.Y - mTopLeft.Y);

            double dpiX = 96.0, dpiY = 96.0;
            if (ps != null && ps.CompositionTarget != null)
            {
                dpiX = 96.0 * ps.CompositionTarget.TransformToDevice.M11;
                dpiY = 96.0 * ps.CompositionTarget.TransformToDevice.M22;
            }
            int pxW = Math.Max(1, (int)Math.Round(_visualRoot.ActualWidth * dpiX / 96.0));
            int pxH = Math.Max(1, (int)Math.Round(_visualRoot.ActualHeight * dpiY / 96.0));
            RenderTargetBitmap rtb = new RenderTargetBitmap(pxW, pxH, dpiX, dpiY, PixelFormats.Pbgra32);
            rtb.Render(_visualRoot);
            rtb.Freeze();

            Point winOrigin;
            try { winOrigin = _visualRoot.PointToScreen(new Point(0, 0)); }
            catch
            {
                if (onDone != null) onDone();
                return;
            }
            Point winDip = toDip.Transform(winOrigin);
            double wLeft = winDip.X - monLeft;
            double wTop = winDip.Y - monTop;
            double wRight = wLeft + _visualRoot.ActualWidth;
            double wBot = wTop + _visualRoot.ActualHeight;

            double targetX = Math.Max(60, Math.Min(monW - 60, (wLeft + wRight) * 0.5));
            double targetY = Math.Max(monH - 48, wBotRight.Y - monTop);

            MeshGeometry3D mesh = new MeshGeometry3D();
            Point3DCollection positions = new Point3DCollection((COLS + 1) * (ROWS + 1));
            PointCollection uvs = new PointCollection((COLS + 1) * (ROWS + 1));
            for (int r = 0; r <= ROWS; r++)
            {
                double v = (double)r / ROWS;
                for (int c = 0; c <= COLS; c++)
                {
                    double u = (double)c / COLS;
                    positions.Add(new Point3D(0, 0, 0));
                    uvs.Add(new Point(u, v));
                }
            }
            for (int r = 0; r < ROWS; r++)
            {
                for (int c = 0; c < COLS; c++)
                {
                    int tl = r * (COLS + 1) + c;
                    int tr = tl + 1;
                    int bl = tl + (COLS + 1);
                    int br = bl + 1;
                    mesh.TriangleIndices.Add(tl); mesh.TriangleIndices.Add(bl); mesh.TriangleIndices.Add(br);
                    mesh.TriangleIndices.Add(tl); mesh.TriangleIndices.Add(br); mesh.TriangleIndices.Add(tr);
                }
            }
            mesh.Positions = positions;
            mesh.TextureCoordinates = uvs;

            ImageBrush brush = new ImageBrush(rtb);
            RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.HighQuality);
            DiffuseMaterial mat = new DiffuseMaterial(brush);
            mat.AmbientColor = Colors.White;
            GeometryModel3D model = new GeometryModel3D(mesh, mat);
            Model3DGroup grp = new Model3DGroup();
            grp.Children.Add(new AmbientLight(Colors.White));
            grp.Children.Add(model);

            Viewport3D vp = new Viewport3D();
            vp.Camera = new OrthographicCamera(new Point3D(monW * 0.5, -monH * 0.5, 100), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), monW);
            vp.Children.Add(new ModelVisual3D { Content = grp });

            Window overlay = new Window
            {
                WindowStyle = WindowStyle.None,
                AllowsTransparency = true,
                Background = Brushes.Transparent,
                ShowInTaskbar = false,
                ShowActivated = false,
                Topmost = true,
                IsHitTestVisible = false,
                Left = monLeft,
                Top = monTop,
                Width = monW,
                Height = monH,
                Content = vp
            };
            overlay.SourceInitialized += delegate
            {
                IntPtr oh = new WindowInteropHelper(overlay).Handle;
                int ex = GetWindowLong(oh, GWL_EXSTYLE);
                SetWindowLong(oh, GWL_EXSTYLE, ex | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW);
            };

            UpdateFunnelMesh(mesh, minimize ? 0.0 : 1.0, wLeft, wTop, wRight, wBot, targetX, targetY);
            _animating = true;
            _activeOverlay = overlay;
            overlay.Show();
            _win.BeginAnimation(UIElement.OpacityProperty, null);
            _win.Opacity = 0;

            Stopwatch sw = Stopwatch.StartNew();
            EventHandler tick = null;
            tick = delegate
            {
                double raw = sw.Elapsed.TotalMilliseconds / durationMs;
                if (raw >= 1.0)
                {
                    CompositionTarget.Rendering -= tick;
                    _activeTick = null;
                    sw.Stop();
                    _animating = false;
                    if (onDone != null) onDone();
                    if (_activeOverlay == overlay) _activeOverlay = null;
                    try { overlay.Close(); } catch { }
                    return;
                }
                double t = minimize ? raw : (1.0 - EaseOutCubic(raw));
                UpdateFunnelMesh(mesh, t, wLeft, wTop, wRight, wBot, targetX, targetY);
                vp.Opacity = t > 0.85 ? Math.Max(0.0, 1.0 - (t - 0.85) / 0.15) : 1.0;
            };
            _activeTick = tick;
            CompositionTarget.Rendering += tick;
        }

        private static void UpdateFunnelMesh(MeshGeometry3D mesh, double t,
            double wLeft, double wTop, double wRight, double wBot, double targetX, double targetY)
        {
            double pinch = EaseOutCubic(Math.Min(1.0, t * 1.45));
            double slide = EaseInOutCubic(Math.Max(0.0, (t - 0.12) / 0.88));
            double topY = Lerp(wTop, targetY - 12.0, Math.Pow(slide, 1.65));
            double botY = Lerp(wBot, targetY, Math.Pow(slide, 0.85));

            Point3DCollection pts = mesh.Positions;
            int idx = 0;
            for (int r = 0; r <= ROWS; r++)
            {
                double v = (double)r / ROWS;
                double sCurve = v * v * (3.0 - 2.0 * v);
                double rowPinch = Math.Min(1.0, pinch * (0.18 + 0.82 * sCurve) + Math.Pow(slide, 1.5) * 0.96);
                double rowLeft = Lerp(wLeft, targetX - 18.0, rowPinch);
                double rowRight = Lerp(wRight, targetX + 18.0, rowPinch);
                double y = Lerp(topY, botY, v);

                for (int c = 0; c <= COLS; c++)
                {
                    double u = (double)c / COLS;
                    pts[idx++] = new Point3D(Lerp(rowLeft, rowRight, u), -y, 0);
                }
            }
        }

        private static double Lerp(double a, double b, double t) { return a + (b - a) * t; }
        private static double EaseOutCubic(double t) { double k = 1.0 - t; return 1.0 - k * k * k; }
        private static double EaseInOutCubic(double t) { return t < 0.5 ? 4.0 * t * t * t : 1.0 - Math.Pow(-2.0 * t + 2.0, 3.0) * 0.5; }
    }
}

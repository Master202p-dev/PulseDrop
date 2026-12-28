using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace PulseDrop
{
    public enum GlassWinBtnKind
    {
        Minimize,
        Maximize,
        Close
    }

    /// <summary>
    /// Reusable spring-physics animation helpers & glass UI controls (strictly C# 5).
    /// </summary>
    public static class GlassUi
    {
        public static bool ReduceMotion
        {
            get
            {
                try { return !SystemParameters.ClientAreaAnimation; }
                catch { return false; }
            }
        }

        private static TimeSpan Dur(int ms)
        {
            return TimeSpan.FromMilliseconds(ReduceMotion ? 1 : Math.Max(1, ms));
        }

        private static string XamlDur(int ms)
        {
            int actual = ReduceMotion ? 1 : Math.Max(1, ms);
            return "0:0:" + (actual / 1000.0).ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static string SpringEaseXml(double amplitude)
        {
            if (ReduceMotion) return "";
            return "<DoubleAnimation.EasingFunction><BackEase EasingMode='EaseOut' Amplitude='" +
                amplitude.ToString("0.##", CultureInfo.InvariantCulture) + "'/></DoubleAnimation.EasingFunction>";
        }

        private static string CubicEaseOutXml()
        {
            if (ReduceMotion) return "";
            return "<DoubleAnimation.EasingFunction><CubicEase EasingMode='EaseOut'/></DoubleAnimation.EasingFunction>";
        }

        public static DoubleAnimation MakeEase(double? from, double to, int ms)
        {
            DoubleAnimation a = new DoubleAnimation();
            if (from.HasValue) a.From = from.Value;
            a.To = to;
            a.Duration = new Duration(Dur(ms));
            CubicEase e = new CubicEase();
            e.EasingMode = EasingMode.EaseOut;
            a.EasingFunction = e;
            return a;
        }

        public static DoubleAnimation MakeEaseIn(double? from, double to, int ms)
        {
            DoubleAnimation a = new DoubleAnimation();
            if (from.HasValue) a.From = from.Value;
            a.To = to;
            a.Duration = new Duration(Dur(ms));
            CubicEase e = new CubicEase();
            e.EasingMode = EasingMode.EaseIn;
            a.EasingFunction = e;
            return a;
        }

        public static DoubleAnimation MakeSpring(double? from, double to, int ms, double amplitude)
        {
            DoubleAnimation a = new DoubleAnimation();
            if (from.HasValue) a.From = from.Value;
            a.To = to;
            a.Duration = new Duration(Dur(ms));
            BackEase e = new BackEase();
            e.EasingMode = EasingMode.EaseOut;
            e.Amplitude = amplitude;
            a.EasingFunction = e;
            return a;
        }

        public static ColorAnimation MakeColorEase(Color to, int ms)
        {
            ColorAnimation ca = new ColorAnimation();
            ca.To = to;
            ca.Duration = new Duration(Dur(ms));
            CubicEase e = new CubicEase();
            e.EasingMode = EasingMode.EaseOut;
            ca.EasingFunction = e;
            return ca;
        }

        public static void AnimateProgress(ProgressBar bar, double toValue, int ms)
        {
            if (bar == null) return;
            double clamped = Math.Max(bar.Minimum, Math.Min(bar.Maximum, toValue));
            if (ReduceMotion)
            {
                bar.BeginAnimation(ProgressBar.ValueProperty, null);
                bar.Value = clamped;
                return;
            }
            bar.BeginAnimation(ProgressBar.ValueProperty, MakeEase(null, clamped, ms));
        }

        public static void ShakeElement(FrameworkElement el)
        {
            if (el == null || ReduceMotion) return;
            TranslateTransform tt = el.RenderTransform as TranslateTransform;
            if (tt == null)
            {
                tt = new TranslateTransform();
                el.RenderTransform = tt;
            }
            DoubleAnimationUsingKeyFrames kf = new DoubleAnimationUsingKeyFrames();
            kf.Duration = new Duration(TimeSpan.FromMilliseconds(330));
            kf.KeyFrames.Add(new LinearDoubleKeyFrame(-6, KeyTime.FromPercent(0.18)));
            kf.KeyFrames.Add(new LinearDoubleKeyFrame(6, KeyTime.FromPercent(0.38)));
            kf.KeyFrames.Add(new LinearDoubleKeyFrame(-4, KeyTime.FromPercent(0.60)));
            kf.KeyFrames.Add(new LinearDoubleKeyFrame(3, KeyTime.FromPercent(0.80)));
            kf.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(1.00)));
            tt.BeginAnimation(TranslateTransform.XProperty, kf);
        }

        public static void AttachPointerSpotlight(Border overlayLayer, FrameworkElement host, double radius)
        {
            RadialGradientBrush brush = new RadialGradientBrush(Color.FromArgb(44, 255, 255, 255), Color.FromArgb(0, 255, 255, 255));
            brush.RadiusX = radius;
            brush.RadiusY = radius;
            overlayLayer.Background = brush;
            overlayLayer.Opacity = 0;
            overlayLayer.IsHitTestVisible = false;

            host.MouseEnter += delegate
            {
                if (ReduceMotion) return;
                overlayLayer.BeginAnimation(UIElement.OpacityProperty, MakeEase(null, 1.0, 150));
            };
            host.MouseLeave += delegate
            {
                overlayLayer.BeginAnimation(UIElement.OpacityProperty, MakeEase(null, 0.0, 240));
            };
            host.MouseMove += delegate (object s, MouseEventArgs e)
            {
                if (host.ActualWidth < 1 || host.ActualHeight < 1) return;
                Point p = e.GetPosition(host);
                Point rel = new Point(p.X / host.ActualWidth, p.Y / host.ActualHeight);
                brush.Center = rel;
                brush.GradientOrigin = rel;
            };
        }

        public static LinearGradientBrush MakeSpecularBorderBrush(bool isDark)
        {
            LinearGradientBrush b = new LinearGradientBrush();
            b.StartPoint = new Point(0, 0);
            b.EndPoint = new Point(0, 1);
            if (isDark)
            {
                b.GradientStops.Add(new GradientStop(Color.FromArgb(72, 255, 255, 255), 0.0));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(26, 255, 255, 255), 0.45));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(18, 255, 255, 255), 1.0));
            }
            else
            {
                b.GradientStops.Add(new GradientStop(Color.FromArgb(230, 255, 255, 255), 0.0));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(30, 0, 0, 0), 1.0));
            }
            return b;
        }

        public static LinearGradientBrush MakeAccentGradientBrush(ThemePalette theme)
        {
            LinearGradientBrush b = new LinearGradientBrush();
            b.StartPoint = new Point(0, 0);
            b.EndPoint = new Point(0, 1);
            b.GradientStops.Add(new GradientStop(Color.FromRgb(255, 76, 128), 0.0));
            b.GradientStops.Add(new GradientStop(theme.Accent, 1.0));
            return b;
        }

        public static string ToHex(Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}{3:X2}", c.A, c.R, c.G, c.B);
        }

        /// <summary>
        /// Glass Circle window control button (28x28 px, strictly right side of titlebar, vector Path glyph).
        /// </summary>
        public static Button MakeGlassCircleWindowBtn(GlassWinBtnKind kind, bool isDark, Action onClick)
        {
            string data;
            Color hoverBg;
            Color hoverBorder;
            Color hoverFg;
            if (kind == GlassWinBtnKind.Minimize)
            {
                data = "M 2.5,6 L 9.5,6";
                hoverBg = Color.FromRgb(254, 188, 46);
                hoverBorder = Color.FromRgb(255, 213, 110);
                hoverFg = Color.FromRgb(61, 40, 0);
            }
            else if (kind == GlassWinBtnKind.Maximize)
            {
                data = "M 2.6,6.6 L 2.6,9.4 L 5.4,9.4 M 6.6,2.6 L 9.4,2.6 L 9.4,5.4";
                hoverBg = Color.FromRgb(40, 200, 64);
                hoverBorder = Color.FromRgb(92, 228, 112);
                hoverFg = Color.FromRgb(5, 51, 13);
            }
            else
            {
                data = "M 3.2,3.2 L 8.8,8.8 M 8.8,3.2 L 3.2,8.8";
                hoverBg = Color.FromRgb(255, 95, 87);
                hoverBorder = Color.FromRgb(255, 135, 128);
                hoverFg = Colors.White;
            }

            Color restBg = isDark ? Color.FromArgb(20, 255, 255, 255) : Color.FromArgb(16, 0, 0, 0);
            Color restBorder = isDark ? Color.FromArgb(38, 255, 255, 255) : Color.FromArgb(28, 0, 0, 0);
            Color restFg = isDark ? Color.FromArgb(218, 245, 247, 250) : Color.FromArgb(210, 32, 34, 42);

            Button btn = new Button
            {
                Width = 28,
                Height = 28,
                Cursor = Cursors.Hand,
                FocusVisualStyle = null,
                Background = new SolidColorBrush(restBg),
                BorderBrush = new SolidColorBrush(restBorder),
                Foreground = new SolidColorBrush(restFg),
                Margin = new Thickness(6, 0, 0, 0)
            };

            string glowHex = ToHex(Color.FromArgb(140, hoverBg.R, hoverBg.G, hoverBg.B));
            string glowZeroHex = ToHex(Color.FromArgb(0, hoverBg.R, hoverBg.G, hoverBg.B));
            string dHover = XamlDur(160);
            string dExit = XamlDur(220);
            string dPress = XamlDur(75);
            string dRelease = XamlDur(280);
            string springXml = SpringEaseXml(0.45);
            string cubicXml = CubicEaseOutXml();

            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "  <Grid RenderTransformOrigin='0.5,0.5' Background='Transparent' SnapsToDevicePixels='True'>" +
                "    <Grid.RenderTransform><ScaleTransform x:Name='sc' ScaleX='1' ScaleY='1'/></Grid.RenderTransform>" +
                "    <Border x:Name='halo' Margin='-4' CornerRadius='18' Opacity='0' IsHitTestVisible='False'>" +
                "      <Border.Background><RadialGradientBrush><GradientStop Color='" + glowHex + "' Offset='0'/><GradientStop Color='" + glowZeroHex + "' Offset='1'/></RadialGradientBrush></Border.Background>" +
                "    </Border>" +
                "    <Border CornerRadius='14' Background='{TemplateBinding Background}' BorderThickness='1' BorderBrush='{TemplateBinding BorderBrush}'/>" +
                "    <Border x:Name='hoverBg' CornerRadius='14' Background='" + ToHex(hoverBg) + "' BorderThickness='1' BorderBrush='" + ToHex(hoverBorder) + "' Opacity='0' IsHitTestVisible='False'/>" +
                "    <Canvas Width='12' Height='12' HorizontalAlignment='Center' VerticalAlignment='Center' IsHitTestVisible='False'>" +
                "      <Path x:Name='glyphRest' Data='" + data + "' Stroke='{TemplateBinding Foreground}' " +
                "            StrokeThickness='1.5' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round'/>" +
                "      <Path x:Name='glyphHover' Data='" + data + "' Stroke='" + ToHex(hoverFg) + "' Opacity='0' " +
                "            StrokeThickness='1.5' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round'/>" +
                "    </Canvas>" +
                "  </Grid>" +
                "  <ControlTemplate.Triggers>" +
                "    <Trigger Property='IsMouseOver' Value='True'>" +
                "      <Trigger.EnterActions><BeginStoryboard><Storyboard>" +
                "        <DoubleAnimation Storyboard.TargetName='halo' Storyboard.TargetProperty='Opacity' To='1' Duration='" + dHover + "'>" + cubicXml + "</DoubleAnimation>" +
                "        <DoubleAnimation Storyboard.TargetName='hoverBg' Storyboard.TargetProperty='Opacity' To='1' Duration='" + dHover + "'>" + cubicXml + "</DoubleAnimation>" +
                "        <DoubleAnimation Storyboard.TargetName='glyphHover' Storyboard.TargetProperty='Opacity' To='1' Duration='" + dHover + "'>" + cubicXml + "</DoubleAnimation>" +
                "        <DoubleAnimation Storyboard.TargetName='glyphRest' Storyboard.TargetProperty='Opacity' To='0' Duration='" + dHover + "'>" + cubicXml + "</DoubleAnimation>" +
                "      </Storyboard></BeginStoryboard></Trigger.EnterActions>" +
                "      <Trigger.ExitActions><BeginStoryboard><Storyboard>" +
                "        <DoubleAnimation Storyboard.TargetName='halo' Storyboard.TargetProperty='Opacity' To='0' Duration='" + dExit + "'>" + cubicXml + "</DoubleAnimation>" +
                "        <DoubleAnimation Storyboard.TargetName='hoverBg' Storyboard.TargetProperty='Opacity' To='0' Duration='" + dExit + "'>" + cubicXml + "</DoubleAnimation>" +
                "        <DoubleAnimation Storyboard.TargetName='glyphHover' Storyboard.TargetProperty='Opacity' To='0' Duration='" + dExit + "'>" + cubicXml + "</DoubleAnimation>" +
                "        <DoubleAnimation Storyboard.TargetName='glyphRest' Storyboard.TargetProperty='Opacity' To='1' Duration='" + dExit + "'>" + cubicXml + "</DoubleAnimation>" +
                "      </Storyboard></BeginStoryboard></Trigger.ExitActions>" +
                "    </Trigger>" +
                "    <Trigger Property='IsPressed' Value='True'>" +
                "      <Trigger.EnterActions><BeginStoryboard><Storyboard>" +
                "        <DoubleAnimation Storyboard.TargetName='sc' Storyboard.TargetProperty='ScaleX' To='0.88' Duration='" + dPress + "'/>" +
                "        <DoubleAnimation Storyboard.TargetName='sc' Storyboard.TargetProperty='ScaleY' To='0.88' Duration='" + dPress + "'/>" +
                "      </Storyboard></BeginStoryboard></Trigger.EnterActions>" +
                "      <Trigger.ExitActions><BeginStoryboard><Storyboard>" +
                "        <DoubleAnimation Storyboard.TargetName='sc' Storyboard.TargetProperty='ScaleX' To='1' Duration='" + dRelease + "'>" + springXml + "</DoubleAnimation>" +
                "        <DoubleAnimation Storyboard.TargetName='sc' Storyboard.TargetProperty='ScaleY' To='1' Duration='" + dRelease + "'>" + springXml + "</DoubleAnimation>" +
                "      </Storyboard></BeginStoryboard></Trigger.ExitActions>" +
                "    </Trigger>" +
                "  </ControlTemplate.Triggers>" +
                "</ControlTemplate>";
            btn.Template = (ControlTemplate)XamlReader.Parse(xaml);
            if (onClick != null) btn.Click += delegate { onClick(); };
            return btn;
        }

        /// <summary>
        /// Full 5-phase interactive button (Primary / Secondary Glass / Danger) with hover lift, focus ring & spring press.
        /// </summary>
        public static Button MakeInteractiveButton(string text, string variant, ThemePalette theme, double radius, int height, bool enableSpotlight, Action onClick)
        {
            bool isPrimary = variant == "primary";
            bool isDanger = variant == "danger";

            Button btn = new Button();
            btn.Height = height;
            btn.Padding = new Thickness(isPrimary ? 18 : 14, 0, isPrimary ? 18 : 14, 0);
            btn.FontSize = 12.5;
            btn.FontWeight = isPrimary ? FontWeights.SemiBold : FontWeights.Normal;
            btn.Cursor = Cursors.Hand;
            btn.FocusVisualStyle = null;

            if (isPrimary)
            {
                btn.Background = MakeAccentGradientBrush(theme);
                btn.Foreground = Brushes.White;
                btn.BorderBrush = new SolidColorBrush(Color.FromArgb(100, 255, 165, 196));
            }
            else if (isDanger)
            {
                btn.Background = new SolidColorBrush(Color.FromArgb(36, 255, 69, 58));
                btn.Foreground = new SolidColorBrush(Color.FromRgb(255, 123, 115));
                btn.BorderBrush = new SolidColorBrush(Color.FromArgb(90, 255, 69, 58));
            }
            else
            {
                btn.Background = new SolidColorBrush(theme.IsDark ? Color.FromArgb(20, 255, 255, 255) : Color.FromArgb(14, 0, 0, 0));
                btn.Foreground = new SolidColorBrush(theme.Text);
                btn.BorderBrush = MakeSpecularBorderBrush(theme.IsDark);
            }
            btn.BorderThickness = new Thickness(1);

            Border spotLayer = new Border { CornerRadius = new CornerRadius(Math.Max(2, radius - 1)), IsHitTestVisible = false };
            Grid contentGrid = new Grid();
            if (enableSpotlight) contentGrid.Children.Add(spotLayer);
            TextBlock label = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            contentGrid.Children.Add(label);
            btn.Content = contentGrid;

            string r = radius.ToString(CultureInfo.InvariantCulture);
            string ri = Math.Max(2, radius - 1).ToString(CultureInfo.InvariantCulture);
            string rf = (radius + 2).ToString(CultureInfo.InvariantCulture);
            string focusHex = ToHex(Color.FromArgb(170, theme.AccentBright.R, theme.AccentBright.G, theme.AccentBright.B));
            string hlColor = theme.IsDark ? "#FFFFFF" : "#000000";
            string hlOp = isPrimary ? "0.14" : "0.10";

            string dHIn = XamlDur(150);
            string dHInY = XamlDur(160);
            string dHOut = XamlDur(240);
            string dPIn = XamlDur(75);
            string dPOut = XamlDur(320);
            string dPOutY = XamlDur(260);
            string dPOutOp = XamlDur(200);
            string cubicXml = CubicEaseOutXml();
            string springXml = SpringEaseXml(0.45);

            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "  <Grid RenderTransformOrigin='0.5,0.5' SnapsToDevicePixels='True'>" +
                "    <Grid.RenderTransform><TransformGroup><ScaleTransform x:Name='sc' ScaleX='1' ScaleY='1'/><TranslateTransform x:Name='tr' Y='0'/></TransformGroup></Grid.RenderTransform>" +
                "    <Border x:Name='focusRing' Margin='-2' CornerRadius='" + rf + "' BorderThickness='2' BorderBrush='" + focusHex + "' Opacity='0' IsHitTestVisible='False'/>" +
                "    <Border CornerRadius='" + r + "' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'>" +
                "      <Grid>" +
                "        <Border x:Name='hl' CornerRadius='" + ri + "' Background='" + hlColor + "' Opacity='0' IsHitTestVisible='False'/>" +
                "        <Border x:Name='ps' CornerRadius='" + ri + "' Background='#000000' Opacity='0' IsHitTestVisible='False'/>" +
                "        <ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "      </Grid>" +
                "    </Border>" +
                "  </Grid>" +
                "  <ControlTemplate.Triggers>" +
                "    <Trigger Property='IsMouseOver' Value='True'>" +
                "      <Trigger.EnterActions><BeginStoryboard><Storyboard>" +
                "        <DoubleAnimation Storyboard.TargetName='hl' Storyboard.TargetProperty='Opacity' To='" + hlOp + "' Duration='" + dHIn + "'/>" +
                "        <DoubleAnimation Storyboard.TargetName='tr' Storyboard.TargetProperty='Y' To='-1' Duration='" + dHInY + "'>" + cubicXml + "</DoubleAnimation>" +
                "      </Storyboard></BeginStoryboard></Trigger.EnterActions>" +
                "      <Trigger.ExitActions><BeginStoryboard><Storyboard>" +
                "        <DoubleAnimation Storyboard.TargetName='hl' Storyboard.TargetProperty='Opacity' To='0' Duration='" + dHOut + "'/>" +
                "        <DoubleAnimation Storyboard.TargetName='tr' Storyboard.TargetProperty='Y' To='0' Duration='" + dHOut + "'>" + cubicXml + "</DoubleAnimation>" +
                "      </Storyboard></BeginStoryboard></Trigger.ExitActions>" +
                "    </Trigger>" +
                "    <Trigger Property='IsPressed' Value='True'>" +
                "      <Trigger.EnterActions><BeginStoryboard><Storyboard>" +
                "        <DoubleAnimation Storyboard.TargetName='sc' Storyboard.TargetProperty='ScaleX' To='0.955' Duration='" + dPIn + "'/>" +
                "        <DoubleAnimation Storyboard.TargetName='sc' Storyboard.TargetProperty='ScaleY' To='0.955' Duration='" + dPIn + "'/>" +
                "        <DoubleAnimation Storyboard.TargetName='tr' Storyboard.TargetProperty='Y' To='0.5' Duration='" + dPIn + "'/>" +
                "        <DoubleAnimation Storyboard.TargetName='ps' Storyboard.TargetProperty='Opacity' To='0.12' Duration='" + dPIn + "'/>" +
                "      </Storyboard></BeginStoryboard></Trigger.EnterActions>" +
                "      <Trigger.ExitActions><BeginStoryboard><Storyboard>" +
                "        <DoubleAnimation Storyboard.TargetName='sc' Storyboard.TargetProperty='ScaleX' To='1' Duration='" + dPOut + "'>" + springXml + "</DoubleAnimation>" +
                "        <DoubleAnimation Storyboard.TargetName='sc' Storyboard.TargetProperty='ScaleY' To='1' Duration='" + dPOut + "'>" + springXml + "</DoubleAnimation>" +
                "        <DoubleAnimation Storyboard.TargetName='tr' Storyboard.TargetProperty='Y' To='0' Duration='" + dPOutY + "'/>" +
                "        <DoubleAnimation Storyboard.TargetName='ps' Storyboard.TargetProperty='Opacity' To='0' Duration='" + dPOutOp + "'/>" +
                "      </Storyboard></BeginStoryboard></Trigger.ExitActions>" +
                "    </Trigger>" +
                "    <Trigger Property='IsKeyboardFocused' Value='True'>" +
                "      <Setter TargetName='focusRing' Property='Opacity' Value='1'/>" +
                "    </Trigger>" +
                "    <Trigger Property='IsEnabled' Value='False'>" +
                "      <Setter Property='Opacity' Value='0.40'/>" +
                "      <Setter Property='Cursor' Value='Arrow'/>" +
                "    </Trigger>" +
                "  </ControlTemplate.Triggers>" +
                "</ControlTemplate>";
            btn.Template = (ControlTemplate)XamlReader.Parse(xaml);
            if (enableSpotlight) AttachPointerSpotlight(spotLayer, btn, 0.85);
            if (onClick != null) btn.Click += delegate { onClick(); };
            return btn;
        }

        public static Button MakeGlassIconButton(string glyph, int size, double radius, ThemePalette theme, string tooltip, Action onClick)
        {
            Button btn = new Button
            {
                Width = size,
                Height = size,
                Cursor = Cursors.Hand,
                FocusVisualStyle = null,
                Background = Brushes.Transparent,
                Foreground = new SolidColorBrush(theme.TextMuted),
                ToolTip = string.IsNullOrEmpty(tooltip) ? null : tooltip,
                Content = new TextBlock
                {
                    Text = glyph,
                    FontSize = size <= 30 ? 12.5 : 14.5,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            string r = radius.ToString(CultureInfo.InvariantCulture);
            string hl = theme.IsDark ? "#1CFFFFFF" : "#14000000";
            string fgHover = ToHex(theme.Text);
            string diIn = XamlDur(140);
            string diOut = XamlDur(220);
            string diPIn = XamlDur(75);
            string diPOut = XamlDur(280);
            string diSpring = SpringEaseXml(0.45);
            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "  <Grid RenderTransformOrigin='0.5,0.5' Background='Transparent'>" +
                "    <Grid.RenderTransform><ScaleTransform x:Name='sc' ScaleX='1' ScaleY='1'/></Grid.RenderTransform>" +
                "    <Border x:Name='bd' CornerRadius='" + r + "' Background='{TemplateBinding Background}'/>" +
                "    <Border x:Name='hl' CornerRadius='" + r + "' Background='" + hl + "' Opacity='0'/>" +
                "    <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
                "  </Grid>" +
                "  <ControlTemplate.Triggers>" +
                "    <Trigger Property='IsMouseOver' Value='True'>" +
                "      <Setter Property='Foreground' Value='" + fgHover + "'/>" +
                "      <Trigger.EnterActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='hl' Storyboard.TargetProperty='Opacity' To='1' Duration='" + diIn + "'/></Storyboard></BeginStoryboard></Trigger.EnterActions>" +
                "      <Trigger.ExitActions><BeginStoryboard><Storyboard><DoubleAnimation Storyboard.TargetName='hl' Storyboard.TargetProperty='Opacity' To='0' Duration='" + diOut + "'/></Storyboard></BeginStoryboard></Trigger.ExitActions>" +
                "    </Trigger>" +
                "    <Trigger Property='IsPressed' Value='True'>" +
                "      <Trigger.EnterActions><BeginStoryboard><Storyboard>" +
                "        <DoubleAnimation Storyboard.TargetName='sc' Storyboard.TargetProperty='ScaleX' To='0.90' Duration='" + diPIn + "'/>" +
                "        <DoubleAnimation Storyboard.TargetName='sc' Storyboard.TargetProperty='ScaleY' To='0.90' Duration='" + diPIn + "'/>" +
                "      </Storyboard></BeginStoryboard></Trigger.EnterActions>" +
                "      <Trigger.ExitActions><BeginStoryboard><Storyboard>" +
                "        <DoubleAnimation Storyboard.TargetName='sc' Storyboard.TargetProperty='ScaleX' To='1' Duration='" + diPOut + "'>" + diSpring + "</DoubleAnimation>" +
                "        <DoubleAnimation Storyboard.TargetName='sc' Storyboard.TargetProperty='ScaleY' To='1' Duration='" + diPOut + "'>" + diSpring + "</DoubleAnimation>" +
                "      </Storyboard></BeginStoryboard></Trigger.ExitActions>" +
                "    </Trigger>" +
                "  </ControlTemplate.Triggers>" +
                "</ControlTemplate>";
            btn.Template = (ControlTemplate)XamlReader.Parse(xaml);
            if (onClick != null) btn.Click += delegate { onClick(); };
            return btn;
        }

        /// <summary>
        /// Calm concentric glass segmented control (Height=28, CornerRadius 9/7, spring sliding pill).
        /// </summary>
        public class GlassSegmentedSwitch
        {
            public Border Root;
            private Border _pill;
            private TranslateTransform _slide;
            private TextBlock _leftText;
            private TextBlock _rightText;
            private int _selectedIndex;
            private double _segWidth;
            private ThemePalette _theme;
            private Action<int> _onChange;

            public GlassSegmentedSwitch(string leftLabel, string rightLabel, int initialIndex, double segWidth, ThemePalette theme, Action<int> onChange)
            {
                _selectedIndex = initialIndex;
                _segWidth = segWidth;
                _theme = theme;
                _onChange = onChange;

                Root = new Border
                {
                    Height = 28,
                    Width = segWidth * 2 + 4,
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(2),
                    Background = new SolidColorBrush(theme.IsDark ? Color.FromArgb(18, 255, 255, 255) : Color.FromArgb(14, 0, 0, 0)),
                    BorderThickness = new Thickness(1),
                    BorderBrush = MakeSpecularBorderBrush(theme.IsDark),
                    VerticalAlignment = VerticalAlignment.Center
                };

                Grid g = new Grid();
                _slide = new TranslateTransform(initialIndex == 1 ? segWidth : 0, 0);
                _pill = new Border
                {
                    Width = segWidth,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    CornerRadius = new CornerRadius(7),
                    Background = new SolidColorBrush(theme.IsDark ? Color.FromArgb(44, 255, 255, 255) : Colors.White),
                    BorderThickness = new Thickness(0.8),
                    BorderBrush = new SolidColorBrush(theme.IsDark ? Color.FromArgb(56, 255, 255, 255) : Color.FromArgb(24, 0, 0, 0)),
                    RenderTransform = _slide
                };
                g.Children.Add(_pill);

                Grid labels = new Grid();
                labels.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(segWidth) });
                labels.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(segWidth) });

                Border lb = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand };
                _leftText = new TextBlock { Text = leftLabel, FontSize = 11.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                lb.Child = _leftText;
                lb.MouseLeftButtonUp += delegate { SetIndex(0, true); };

                Border rb = new Border { Background = Brushes.Transparent, Cursor = Cursors.Hand };
                _rightText = new TextBlock { Text = rightLabel, FontSize = 11.5, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                rb.Child = _rightText;
                rb.MouseLeftButtonUp += delegate { SetIndex(1, true); };

                Grid.SetColumn(lb, 0);
                Grid.SetColumn(rb, 1);
                labels.Children.Add(lb);
                labels.Children.Add(rb);
                g.Children.Add(labels);
                Root.Child = g;
                UpdateLabelColors();
            }

            public void SetIndex(int idx, bool notify)
            {
                _selectedIndex = idx == 1 ? 1 : 0;
                _slide.BeginAnimation(TranslateTransform.XProperty, MakeSpring(null, _selectedIndex == 1 ? _segWidth : 0, 300, 0.30));
                UpdateLabelColors();
                if (notify && _onChange != null) _onChange(_selectedIndex);
            }

            private void UpdateLabelColors()
            {
                Color active = _theme.Text;
                Color idle = _theme.TextMuted;
                _leftText.Foreground = new SolidColorBrush(_selectedIndex == 0 ? active : idle);
                _rightText.Foreground = new SolidColorBrush(_selectedIndex == 1 ? active : idle);
            }
        }

        public static TextBox MakeGlassTextBox(string text, ThemePalette theme, int height)
        {
            TextBox tb = new TextBox();
            tb.Text = text ?? "";
            tb.Height = height;
            tb.Padding = new Thickness(11, 0, 11, 0);
            tb.FontSize = 12.5;
            tb.Foreground = new SolidColorBrush(theme.Text);
            tb.Background = new SolidColorBrush(theme.IsDark ? Color.FromArgb(32, 255, 255, 255) : Color.FromRgb(255, 255, 255));
            tb.BorderBrush = new SolidColorBrush(theme.IsDark ? Color.FromArgb(46, 255, 255, 255) : Color.FromArgb(34, 0, 0, 0));
            tb.BorderThickness = new Thickness(1);
            tb.VerticalContentAlignment = VerticalAlignment.Center;
            tb.CaretBrush = new SolidColorBrush(theme.AccentBright);
            tb.SelectionBrush = new SolidColorBrush(Color.FromArgb(110, theme.AccentBright.R, theme.AccentBright.G, theme.AccentBright.B));

            string focusHex = ToHex(theme.AccentBright);
            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='TextBox'>" +
                "  <Border x:Name='bd' CornerRadius='9' Background='{TemplateBinding Background}' " +
                "          BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'>" +
                "    <ScrollViewer x:Name='PART_ContentHost' Margin='0' VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/>" +
                "  </Border>" +
                "  <ControlTemplate.Triggers>" +
                "    <Trigger Property='IsKeyboardFocused' Value='True'>" +
                "      <Setter TargetName='bd' Property='BorderBrush' Value='" + focusHex + "'/>" +
                "    </Trigger>" +
                "  </ControlTemplate.Triggers>" +
                "</ControlTemplate>";
            tb.Template = (ControlTemplate)XamlReader.Parse(xaml);
            return tb;
        }

        public static ComboBox MakeGlassComboBox(string[] items, string selected, ThemePalette theme)
        {
            ComboBox cb = new ComboBox();
            cb.ItemsSource = items;
            cb.SelectedItem = selected;
            cb.Height = 34;
            cb.FontSize = 12.5;
            cb.Foreground = new SolidColorBrush(theme.Text);
            cb.Cursor = Cursors.Hand;

            string bg = ToHex(theme.IsDark ? Color.FromArgb(30, 255, 255, 255) : Color.FromRgb(255, 255, 255));
            string bgHover = ToHex(theme.IsDark ? Color.FromArgb(46, 255, 255, 255) : Color.FromRgb(246, 246, 252));
            string border = ToHex(theme.IsDark ? Color.FromArgb(46, 255, 255, 255) : Color.FromArgb(36, 0, 0, 0));
            string accent = ToHex(theme.AccentBright);
            string popBg = ToHex(theme.IsDark ? Color.FromRgb(30, 29, 39) : Color.FromRgb(255, 255, 255));
            string itemHover = ToHex(theme.IsDark ? Color.FromArgb(42, theme.AccentBright.R, theme.AccentBright.G, theme.AccentBright.B) : Color.FromArgb(24, theme.Accent.R, theme.Accent.G, theme.Accent.B));
            string fg = ToHex(theme.Text);
            string muted = ToHex(theme.TextMuted);

            string xaml =
                "<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>" +
                "  <Style TargetType='ComboBoxItem'>" +
                "    <Setter Property='Foreground' Value='" + fg + "'/>" +
                "    <Setter Property='Cursor' Value='Hand'/>" +
                "    <Setter Property='Template'>" +
                "      <Setter.Value>" +
                "        <ControlTemplate TargetType='ComboBoxItem'>" +
                "          <Border x:Name='ib' CornerRadius='7' Padding='10,6,10,6' Margin='2,1,2,1' Background='Transparent'>" +
                "            <ContentPresenter/>" +
                "          </Border>" +
                "          <ControlTemplate.Triggers>" +
                "            <Trigger Property='IsHighlighted' Value='True'>" +
                "              <Setter TargetName='ib' Property='Background' Value='" + itemHover + "'/>" +
                "              <Setter Property='Foreground' Value='" + accent + "'/>" +
                "            </Trigger>" +
                "            <Trigger Property='IsSelected' Value='True'>" +
                "              <Setter TargetName='ib' Property='Background' Value='" + itemHover + "'/>" +
                "              <Setter Property='FontWeight' Value='SemiBold'/>" +
                "            </Trigger>" +
                "          </ControlTemplate.Triggers>" +
                "        </ControlTemplate>" +
                "      </Setter.Value>" +
                "    </Setter>" +
                "  </Style>" +
                "  <ControlTemplate x:Key='GlassCbTmpl' TargetType='ComboBox'>" +
                "    <Grid>" +
                "      <ToggleButton x:Name='tb' Focusable='False' Cursor='Hand' ClickMode='Press' " +
                "                    IsChecked='{Binding Path=IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>" +
                "        <ToggleButton.Template>" +
                "          <ControlTemplate TargetType='ToggleButton'>" +
                "            <Border x:Name='bd' CornerRadius='9' Background='" + bg + "' BorderBrush='" + border + "' BorderThickness='1' Padding='11,0,10,0'>" +
                "              <Grid>" +
                "                <Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>" +
                "                <Path Grid.Column='1' Data='M 0 0 L 4 4 L 8 0' Stroke='" + muted + "' StrokeThickness='1.6' " +
                "                      StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' VerticalAlignment='Center'/>" +
                "              </Grid>" +
                "            </Border>" +
                "            <ControlTemplate.Triggers>" +
                "              <Trigger Property='IsMouseOver' Value='True'>" +
                "                <Setter TargetName='bd' Property='Background' Value='" + bgHover + "'/>" +
                "                <Setter TargetName='bd' Property='BorderBrush' Value='" + accent + "'/>" +
                "              </Trigger>" +
                "              <Trigger Property='IsChecked' Value='True'>" +
                "                <Setter TargetName='bd' Property='BorderBrush' Value='" + accent + "'/>" +
                "              </Trigger>" +
                "            </ControlTemplate.Triggers>" +
                "          </ControlTemplate>" +
                "        </ToggleButton.Template>" +
                "      </ToggleButton>" +
                "      <ContentPresenter IsHitTestVisible='False' Margin='11,0,30,0' VerticalAlignment='Center' HorizontalAlignment='Left' " +
                "                        Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}'/>" +
                "      <Popup Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade' VerticalOffset='4'>" +
                "        <Border MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}' MaxHeight='240' " +
                "                CornerRadius='11' Background='" + popBg + "' BorderBrush='" + border + "' BorderThickness='1' Padding='4'>" +
                "          <ScrollViewer VerticalScrollBarVisibility='Auto'><StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Contained'/></ScrollViewer>" +
                "        </Border>" +
                "      </Popup>" +
                "    </Grid>" +
                "  </ControlTemplate>" +
                "</ResourceDictionary>";

            ResourceDictionary rd = (ResourceDictionary)XamlReader.Parse(xaml);
            cb.Resources.MergedDictionaries.Add(rd);
            cb.Template = (ControlTemplate)rd["GlassCbTmpl"];
            return cb;
        }

        public class GlassSwitchControl
        {
            public Grid Root;
            public TextBlock LabelText;
            public bool IsChecked;
            private Border _track;
            private TranslateTransform _knobSlide;
            private Color _onColor;
            private Color _offColor;
            private Action<bool> _onChanged;

            public GlassSwitchControl(string label, bool initial, ThemePalette theme, Color onColor, Action<bool> onChanged)
            {
                IsChecked = initial;
                _onColor = onColor;
                _offColor = theme.IsDark ? Color.FromArgb(62, 255, 255, 255) : Color.FromArgb(52, 0, 0, 0);
                _onChanged = onChanged;

                Root = new Grid();
                Root.Margin = new Thickness(0, 2, 0, 2);
                Root.Cursor = Cursors.Hand;
                Root.Background = Brushes.Transparent;
                Root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                Root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
                Root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                TextBlock tb = new TextBlock
                {
                    Text = label,
                    Tag = "text",
                    FontSize = 12.6,
                    Foreground = new SolidColorBrush(theme.Text),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap
                };
                LabelText = tb;
                Grid.SetColumn(tb, 0);
                Root.Children.Add(tb);

                _track = new Border
                {
                    Width = 40,
                    Height = 22,
                    CornerRadius = new CornerRadius(11),
                    Background = new SolidColorBrush(initial ? _onColor : _offColor),
                    VerticalAlignment = VerticalAlignment.Center
                };
                _knobSlide = new TranslateTransform(initial ? 18 : 0, 0);
                Border knob = new Border
                {
                    Width = 18,
                    Height = 18,
                    CornerRadius = new CornerRadius(9),
                    Background = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Margin = new Thickness(2, 0, 0, 0),
                    RenderTransform = _knobSlide
                };
                _track.Child = knob;
                Grid.SetColumn(_track, 2);
                Root.Children.Add(_track);

                Root.MouseLeftButtonUp += delegate { SetValue(!IsChecked, true); };
            }

            public void SetValue(bool val, bool notify)
            {
                IsChecked = val;
                SolidColorBrush bg = _track.Background as SolidColorBrush;
                if (bg == null || bg.IsFrozen)
                {
                    bg = new SolidColorBrush(val ? _offColor : _onColor);
                    _track.Background = bg;
                }
                bg.BeginAnimation(SolidColorBrush.ColorProperty, MakeColorEase(val ? _onColor : _offColor, 200));
                _knobSlide.BeginAnimation(TranslateTransform.XProperty, MakeSpring(null, val ? 18 : 0, 290, 0.35));
                if (notify && _onChanged != null) _onChanged(val);
            }
        }
    }
}

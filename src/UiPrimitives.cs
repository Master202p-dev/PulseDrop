using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace PulseDrop
{
    /// <summary>
    /// Reusable macOS/iOS-grade animation helpers & custom dark-glass controls (strictly C# 5).
    /// Animates only GPU-cheap opacity & transforms; supports interruption & Windows reduced-motion.
    /// </summary>
    public static class MacUi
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

        public static void AnimateProgress(ProgressBar pb, double toValue, int ms)
        {
            if (pb == null) return;
            if (ReduceMotion)
            {
                pb.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty, null);
                pb.Value = toValue;
                return;
            }
            pb.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty, MakeEase(null, toValue, ms));
        }

        public static LinearGradientBrush MakeSpecularBorderBrush(bool isDark)
        {
            LinearGradientBrush b = new LinearGradientBrush();
            b.StartPoint = new Point(0, 0);
            b.EndPoint = new Point(0, 1);
            if (isDark)
            {
                b.GradientStops.Add(new GradientStop(Color.FromArgb(62, 255, 255, 255), 0.0));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(24, 255, 255, 255), 0.45));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(14, 255, 255, 255), 1.0));
            }
            else
            {
                b.GradientStops.Add(new GradientStop(Color.FromArgb(230, 255, 255, 255), 0.0));
                b.GradientStops.Add(new GradientStop(Color.FromArgb(30, 0, 0, 0), 1.0));
            }
            return b;
        }

        public static LinearGradientBrush MakeAccentGradientBrush()
        {
            LinearGradientBrush b = new LinearGradientBrush();
            b.StartPoint = new Point(0, 0);
            b.EndPoint = new Point(0, 1);
            // Hue-shifted rose-crimson gradient (never chalky RGB white)
            b.GradientStops.Add(new GradientStop(Color.FromRgb(255, 76, 128), 0.0));
            b.GradientStops.Add(new GradientStop(Color.FromRgb(217, 24, 86), 1.0));
            return b;
        }

        public static string ToHex(Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}{3:X2}", c.A, c.R, c.G, c.B);
        }

        /// <summary>
        /// Tactile macOS button with hover glaze (150ms in / 280ms out) and press squeeze (80ms / 360ms spring back).
        /// </summary>
        public static Button MakeMacButton(string text, bool isPrimary, ThemePalette theme, double radius, int height, Action onClick)
        {
            Button btn = new Button();
            btn.Content = text;
            btn.Height = height;
            btn.Padding = new Thickness(isPrimary ? 16 : 13, 0, isPrimary ? 16 : 13, 0);
            btn.FontSize = 12.2;
            btn.FontWeight = isPrimary ? FontWeights.SemiBold : FontWeights.Normal;
            btn.Foreground = isPrimary ? Brushes.White : new SolidColorBrush(theme.Text);
            btn.Background = isPrimary ? (Brush)MakeAccentGradientBrush() : new SolidColorBrush(theme.IsDark ? Color.FromArgb(24, 255, 255, 255) : Color.FromArgb(14, 0, 0, 0));
            btn.BorderBrush = isPrimary
                ? new SolidColorBrush(Color.FromArgb(90, 255, 160, 190))
                : new SolidColorBrush(theme.BorderStrong);
            btn.BorderThickness = new Thickness(1);
            btn.Cursor = Cursors.Hand;

            string r = radius.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string hlColor = theme.IsDark ? "#FFFFFF" : "#000000";
            string hlOpacity = isPrimary ? "0.14" : "0.09";
            string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
                "  <Grid RenderTransformOrigin='0.5,0.5'>" +
                "    <Grid.RenderTransform><ScaleTransform x:Name='sc' ScaleX='1' ScaleY='1'/></Grid.RenderTransform>" +
                "    <Border CornerRadius='" + r + "' Background='{TemplateBinding Background}' " +
                "            BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'/>" +
                "    <Border x:Name='hl' CornerRadius='" + r + "' Background='" + hlColor + "' Opacity='0'/>" +
                "    <ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='Center' VerticalAlignment='Center' RecognizesAccessKey='True'/>" +
                "  </Grid>" +
                "  <ControlTemplate.Triggers>" +
                "    <Trigger Property='IsMouseOver' Value='True'>" +
                "      <Trigger.EnterActions><BeginStoryboard><Storyboard>" +
                "        <DoubleAnimation Storyboard.TargetName='hl' Storyboard.TargetProperty='Opacity' To='" + hlOpacity + "' Duration='0:0:0.15'/>" +
                "      </Storyboard></BeginStoryboard></Trigger.EnterActions>" +
                "      <Trigger.ExitActions><BeginStoryboard><Storyboard>" +
                "        <DoubleAnimation Storyboard.TargetName='hl' Storyboard.TargetProperty='Opacity' To='0' Duration='0:0:0.26'/>" +
                "      </Storyboard></BeginStoryboard></Trigger.ExitActions>" +
                "    </Trigger>" +
                "    <Trigger Property='IsPressed' Value='True'>" +
                "      <Trigger.EnterActions><BeginStoryboard><Storyboard>" +
                "        <DoubleAnimation Storyboard.TargetName='sc' Storyboard.TargetProperty='ScaleX' To='0.955' Duration='0:0:0.08'/>" +
                "        <DoubleAnimation Storyboard.TargetName='sc' Storyboard.TargetProperty='ScaleY' To='0.955' Duration='0:0:0.08'/>" +
                "      </Storyboard></BeginStoryboard></Trigger.EnterActions>" +
                "      <Trigger.ExitActions><BeginStoryboard><Storyboard>" +
                "        <DoubleAnimation Storyboard.TargetName='sc' Storyboard.TargetProperty='ScaleX' To='1' Duration='0:0:0.36'>" +
                "          <DoubleAnimation.EasingFunction><BackEase EasingMode='EaseOut' Amplitude='0.42'/></DoubleAnimation.EasingFunction>" +
                "        </DoubleAnimation>" +
                "        <DoubleAnimation Storyboard.TargetName='sc' Storyboard.TargetProperty='ScaleY' To='1' Duration='0:0:0.36'>" +
                "          <DoubleAnimation.EasingFunction><BackEase EasingMode='EaseOut' Amplitude='0.42'/></DoubleAnimation.EasingFunction>" +
                "        </DoubleAnimation>" +
                "      </Storyboard></BeginStoryboard></Trigger.ExitActions>" +
                "    </Trigger>" +
                "    <Trigger Property='IsEnabled' Value='False'>" +
                "      <Setter Property='Opacity' Value='0.48'/>" +
                "    </Trigger>" +
                "  </ControlTemplate.Triggers>" +
                "</ControlTemplate>";
            btn.Template = (ControlTemplate)XamlReader.Parse(xaml);
            if (onClick != null) btn.Click += delegate { onClick(); };
            return btn;
        }

        /// <summary>
        /// Custom rounded dark-glass TextBox matching Apple Sequoia inputs (zero sharp Win32 rectangle).
        /// </summary>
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
            tb.SelectionBrush = new SolidColorBrush(Color.FromArgb(110, 255, 59, 115));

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

        /// <summary>
        /// Custom rounded dark-glass ComboBox (eliminates the ugly bright-white Win32 dropdown & blue border!).
        /// </summary>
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
            string itemHover = ToHex(theme.IsDark ? Color.FromArgb(42, 255, 59, 115) : Color.FromArgb(24, 225, 29, 88));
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

        /// <summary>
        /// Animated iOS-style pill toggle switch (replaces harsh white square Win32 CheckBoxes).
        /// </summary>
        public class MacSwitchControl
        {
            public Grid Root;
            public bool IsChecked;
            private Border _track;
            private TranslateTransform _knobSlide;
            private Color _onColor;
            private Color _offColor;
            private Action<bool> _onChanged;

            public MacSwitchControl(string label, bool initial, ThemePalette theme, Color onColor, Action<bool> onChanged)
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
                    FontSize = 12.6,
                    Foreground = new SolidColorBrush(theme.Text),
                    VerticalAlignment = VerticalAlignment.Center,
                    TextWrapping = TextWrapping.Wrap
                };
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

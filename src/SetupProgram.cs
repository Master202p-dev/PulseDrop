using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

[assembly: AssemblyTitle("PulseDropSetup")]
[assembly: AssemblyDescription("Smart open-source installer and updater for PulseDrop")]
[assembly: AssemblyCompany("Master202p")]
[assembly: AssemblyProduct("PulseDrop")]

namespace PulseDrop
{
    public class SetupWindow : Window
    {
        private bool _updateMode;
        private string _installDir;
        private int _parentPid;
        private string _targetVer;
        private bool _createDesktopShortcut = true;
        private bool _createStartMenuShortcut = true;
        private bool _launchAfterInstall = true;
        private bool _telemetryOptIn = false;
        private AppManifest _manifest;
        private RevisionReport _report;
        private ThemePalette _theme;

        private Border _card;
        private StackPanel _contentHost;
        private GlassUi.GlassSegmentedSwitch _headerLangSwitch;
        private StackPanel _winControls;
        private FunnelWindowAnimator _funnel;
        private int _step;
        private bool _installDone;
        private TextBox _dirBox;
        private TextBlock _progTitle;
        private string _progPhase = "prep";
        private string _progItemName = "";
        private string _progError = "";

        public SetupWindow(bool updateMode, string initialLang, string dirArg, int parentPid, string targetVer)
        {
            _theme = ThemePalette.Dark();
            _updateMode = updateMode;
            _parentPid = parentPid;
            _targetVer = (targetVer ?? "").Trim().TrimStart('v', 'V');
            _installDir = !string.IsNullOrWhiteSpace(dirArg)
                ? dirArg.Trim().TrimEnd('\\')
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppInfo.Name);
            if (_installDir.Length == 2 && _installDir[1] == ':') _installDir += "\\";
            if (_updateMode)
            {
                _createDesktopShortcut = false;
                _createStartMenuShortcut = false;
                _launchAfterInstall = true;
            }
            if (!string.IsNullOrEmpty(initialLang)) Loc.InitLanguage(initialLang);

            Title = AppInfo.Name + " Setup";
            Width = 600;
            Height = 606;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.NoResize;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            Background = new SolidColorBrush(_theme.BgCanvas);
            DwmHelper.ApplyChrome(this, 14, 0);

            _card = new Border
            {
                Background = new SolidColorBrush(_theme.BgCanvas),
                BorderThickness = new Thickness(1),
                BorderBrush = GlassUi.MakeSpecularBorderBrush(true)
            };

            DockPanel dp = new DockPanel();
            Border hdr = new Border
            {
                Height = 48,
                Padding = new Thickness(18, 0, 12, 0),
                BorderThickness = new Thickness(0, 0, 0, 1),
                BorderBrush = new SolidColorBrush(_theme.Border),
                Background = new SolidColorBrush(_theme.BgTopbar)
            };
            FunnelWindowAnimator.AttachNativeDrag(this, hdr, null);

            DockPanel hd = new DockPanel();

            // Right side: calm glass RU | EN segment (28 px, CornerRadius 9/7) + 1x16 divider + Glass Circles (−, ×)
            StackPanel rightSide = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _headerLangSwitch = new GlassUi.GlassSegmentedSwitch(
                "RU",
                "EN",
                Loc.IsEn ? 1 : 0,
                40,
                _theme,
                delegate (int idx)
                {
                    Loc.SetLanguage(idx == 1 ? "en" : "ru");
                    if (_step == 1 && _dirBox != null)
                    {
                        string typed = (_dirBox.Text ?? "").Trim();
                        if (!string.IsNullOrEmpty(typed)) _installDir = typed;
                    }
                    if (_step == 2 && !_installDone)
                    {
                        RefreshProgressTexts();
                        return;
                    }
                    RenderCurrentStep(true);
                }
            );
            rightSide.Children.Add(_headerLangSwitch.Root);

            Border sep = new Border { Width = 1, Height = 16, Background = new SolidColorBrush(Color.FromArgb(34, 255, 255, 255)), Margin = new Thickness(14, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            rightSide.Children.Add(sep);

            _winControls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _winControls.Children.Add(GlassUi.MakeGlassCircleWindowBtn(GlassWinBtnKind.Minimize, true, delegate { if (_funnel != null) _funnel.AnimateMinimize(380); else WindowState = WindowState.Minimized; }));
            _winControls.Children.Add(GlassUi.MakeGlassCircleWindowBtn(GlassWinBtnKind.Close, true, Close));
            rightSide.Children.Add(_winControls);

            DockPanel.SetDock(rightSide, Dock.Right);
            hd.Children.Add(rightSide);

            hd.Children.Add(new TextBlock
            {
                Text = AppInfo.Name + " Setup  ·  v" + AppInfo.Version,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(_theme.Text),
                VerticalAlignment = VerticalAlignment.Center
            });
            hdr.Child = hd;
            DockPanel.SetDock(hdr, Dock.Top);
            dp.Children.Add(hdr);

            _contentHost = new StackPanel { Margin = new Thickness(30, 26, 30, 26) };
            dp.Children.Add(_contentHost);
            _card.Child = dp;
            Content = _card;
            _funnel = new FunnelWindowAnimator(this, _card);

            SourceInitialized += delegate { DwmHelper.ApplyNativeRoundedCorners(this, true); };
            Activated += delegate { _winControls.BeginAnimation(OpacityProperty, GlassUi.MakeEase(null, 1.0, 150)); };
            Deactivated += delegate { _winControls.BeginAnimation(OpacityProperty, GlassUi.MakeEase(null, 0.45, 150)); };
            Closing += delegate (object s, System.ComponentModel.CancelEventArgs e)
            {
                if (_funnel != null && !_funnel.IsClosing && !GlassUi.ReduceMotion && IsVisible)
                {
                    e.Cancel = true;
                    _funnel.AnimateClose(null);
                }
            };
            Loaded += delegate
            {
                if (_funnel != null) _funnel.PlayOpen(380);
            };

            if (_updateMode) { _step = 2; _installDone = false; RunInstall(); }
            else { _step = 0; RenderCurrentStep(false); }
        }

        private void RenderCurrentStep(bool animate)
        {
            _contentHost.Children.Clear();
            if (_step == 0) RenderLanguageStep();
            else if (_step == 1) RenderOptionsAndRevisionStep();
            else if (_installDone) RenderDoneStep();
            else RenderProgressStep();

            if (animate && !GlassUi.ReduceMotion)
            {
                TranslateTransform tr = new TranslateTransform(22, 0);
                _contentHost.RenderTransform = tr;
                _contentHost.BeginAnimation(OpacityProperty, GlassUi.MakeEase(0.0, 1.0, 220));
                tr.BeginAnimation(TranslateTransform.XProperty, GlassUi.MakeEase(22, 0, 280));
            }
        }

        private void RenderLanguageStep()
        {
            _contentHost.Children.Add(new TextBlock
            {
                Text = "PulseDrop",
                FontSize = 32,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(_theme.Text),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 22, 0, 0)
            });
            _contentHost.Children.Add(new TextBlock
            {
                Text = Loc.T("Выберите язык установки", "Choose installer language"),
                FontSize = 13.5,
                Foreground = new SolidColorBrush(_theme.TextMuted),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 6, 0, 32)
            });

            Grid g = new Grid { Margin = new Thickness(0, 0, 0, 36) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border ruCard = MakeLangCard("Русский", "Язык по умолчанию", !Loc.IsEn, delegate
            {
                Loc.SetLanguage("ru");
                _headerLangSwitch.SetIndex(0, false);
                RenderCurrentStep(false);
            });
            Border enCard = MakeLangCard("English", "International interface", Loc.IsEn, delegate
            {
                Loc.SetLanguage("en");
                _headerLangSwitch.SetIndex(1, false);
                RenderCurrentStep(false);
            });
            Grid.SetColumn(ruCard, 0);
            Grid.SetColumn(enCard, 2);
            g.Children.Add(ruCard);
            g.Children.Add(enCard);
            _contentHost.Children.Add(g);

            Button next = GlassUi.MakeInteractiveButton(Loc.T("Продолжить →", "Continue →"), "primary", _theme, 12, 42, true, delegate
            {
                _step = 1;
                LoadManifestAndInspect();
            });
            next.HorizontalAlignment = HorizontalAlignment.Center;
            next.MinWidth = 220;
            _contentHost.Children.Add(next);
        }

        private Border MakeLangCard(string title, string sub, bool selected, Action onClick)
        {
            Border b = new Border
            {
                CornerRadius = new CornerRadius(16),
                BorderThickness = new Thickness(selected ? 1.6 : 1.0),
                BorderBrush = selected ? (Brush)new SolidColorBrush(_theme.AccentBright) : GlassUi.MakeSpecularBorderBrush(true),
                Background = new SolidColorBrush(selected ? Color.FromArgb(34, _theme.AccentBright.R, _theme.AccentBright.G, _theme.AccentBright.B) : Color.FromArgb(18, 255, 255, 255)),
                Cursor = Cursors.Hand,
                Focusable = true,
                FocusVisualStyle = null,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1, 1),
                ClipToBounds = true
            };
            Grid inner = new Grid();
            Border spot = new Border { CornerRadius = new CornerRadius(15), IsHitTestVisible = false };
            Border focusRing = new Border { CornerRadius = new CornerRadius(15), BorderThickness = new Thickness(2), BorderBrush = new SolidColorBrush(Color.FromArgb(180, _theme.AccentBright.R, _theme.AccentBright.G, _theme.AccentBright.B)), Opacity = 0, IsHitTestVisible = false };
            inner.Children.Add(spot);
            inner.Children.Add(focusRing);

            StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(20, 30, 20, 30) };
            sp.Children.Add(new TextBlock
            {
                Text = selected ? ("✓  " + title) : title,
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(selected ? _theme.Text : _theme.Text),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            sp.Children.Add(new TextBlock
            {
                Text = sub,
                FontSize = 12,
                Foreground = new SolidColorBrush(_theme.TextMuted),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 6, 0, 0)
            });
            inner.Children.Add(sp);
            b.Child = inner;

            GlassUi.AttachPointerSpotlight(spot, b, 0.9);
            b.MouseEnter += delegate
            {
                ScaleTransform sc = (ScaleTransform)b.RenderTransform;
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, GlassUi.MakeEase(null, 1.02, 150));
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, GlassUi.MakeEase(null, 1.02, 150));
            };
            b.MouseLeave += delegate
            {
                ScaleTransform sc = (ScaleTransform)b.RenderTransform;
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, GlassUi.MakeEase(null, 1.0, 220));
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, GlassUi.MakeEase(null, 1.0, 220));
            };
            bool cardPressed = false;
            b.GotKeyboardFocus += delegate { focusRing.Opacity = 1; };
            b.LostKeyboardFocus += delegate { focusRing.Opacity = 0; };
            b.KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter || e.Key == Key.Space)
                {
                    e.Handled = true;
                    onClick();
                }
            };
            b.MouseLeftButtonDown += delegate
            {
                cardPressed = true;
                b.CaptureMouse();
                b.Focus();
                ScaleTransform sc = (ScaleTransform)b.RenderTransform;
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, GlassUi.MakeEase(null, 0.98, 75));
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, GlassUi.MakeEase(null, 0.98, 75));
            };
            b.MouseLeftButtonUp += delegate
            {
                bool shouldFire = cardPressed && b.IsMouseOver;
                cardPressed = false;
                if (b.IsMouseCaptured) b.ReleaseMouseCapture();
                ScaleTransform sc = (ScaleTransform)b.RenderTransform;
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, GlassUi.MakeSpring(null, 1.0, 300, 0.35));
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, GlassUi.MakeSpring(null, 1.0, 300, 0.35));
                if (shouldFire) onClick();
            };
            b.LostMouseCapture += delegate { cardPressed = false; };
            return b;
        }

        private void LoadManifestAndInspect()
        {
            _contentHost.Children.Clear();
            _contentHost.Children.Add(new TextBlock
            {
                Text = Loc.T("Проверка манифеста и папки установки...", "Checking manifest and installation folder..."),
                Foreground = new SolidColorBrush(_theme.TextMuted),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 145, 0, 0)
            });
            Thread t = new Thread(delegate ()
            {
                if (_manifest == null)
                {
                    try { _manifest = UpdaterCore.FetchOnlineManifest(AppInfo.ManifestUrl); }
                    catch { _manifest = LoadEmbeddedManifest(); }
                }
                _report = UpdaterCore.InspectDirectory(_installDir, _manifest);
                Dispatcher.BeginInvoke(new Action(delegate () { RenderCurrentStep(true); }));
            });
            t.IsBackground = true;
            t.Start();
        }

        private static AppManifest LoadEmbeddedManifest()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                using (Stream st = asm.GetManifestResourceStream("manifest.json"))
                {
                    if (st != null)
                    {
                        using (StreamReader sr = new StreamReader(st, Encoding.UTF8))
                            return UpdaterCore.ParseManifest(sr.ReadToEnd());
                    }
                }
            }
            catch { }
            return new AppManifest { version = AppInfo.Version, app = AppInfo.Name };
        }

        private void RenderOptionsAndRevisionStep()
        {
            string ver = _manifest != null && !string.IsNullOrEmpty(_manifest.version) ? _manifest.version : AppInfo.Version;
            _contentHost.Children.Add(new TextBlock
            {
                Text = Loc.T("Настройка установки v" + ver, "Configure install v" + ver),
                FontSize = 19,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(_theme.Text),
                Margin = new Thickness(0, 0, 0, 12)
            });

            _contentHost.Children.Add(new TextBlock
            {
                Text = Loc.T("Папка установки:", "Install folder:"),
                FontSize = 12,
                Foreground = new SolidColorBrush(_theme.TextMuted),
                Margin = new Thickness(0, 0, 0, 5)
            });
            DockPanel dirRow = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            _dirBox = GlassUi.MakeGlassTextBox(_installDir, _theme, 36);
            _dirBox.TextChanged += delegate
            {
                string typed = (_dirBox.Text ?? "").Trim();
                if (!string.IsNullOrEmpty(typed)) _installDir = typed;
            };
            Button browse = GlassUi.MakeInteractiveButton(Loc.T("Обзор...", "Browse..."), "glass", _theme, 10, 36, false, delegate
            {
                string picked = NativeDialogs.PickFolder(this, _installDir, Loc.T("Выберите папку для установки PulseDrop", "Choose PulseDrop install folder"));
                if (!string.IsNullOrEmpty(picked))
                {
                    _installDir = picked;
                    _report = UpdaterCore.InspectDirectory(_installDir, _manifest);
                    RenderCurrentStep(false);
                }
            });
            browse.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(browse, Dock.Right);
            dirRow.Children.Add(browse);
            dirRow.Children.Add(_dirBox);
            _contentHost.Children.Add(dirRow);

            Border optBox = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(_theme.Border),
                Background = new SolidColorBrush(Color.FromArgb(20, 255, 255, 255)),
                Padding = new Thickness(16, 10, 16, 10),
                Margin = new Thickness(0, 0, 0, 14)
            };
            StackPanel optStack = new StackPanel();
            Color okGreen = _theme.Success;
            optStack.Children.Add(new GlassUi.GlassSwitchControl(Loc.T("Создать ярлык на рабочем столе", "Create Desktop shortcut"), _createDesktopShortcut, _theme, okGreen, delegate (bool v) { _createDesktopShortcut = v; }).Root);
            optStack.Children.Add(new Border { Height = 1, Background = new SolidColorBrush(_theme.Border), Margin = new Thickness(0, 6, 0, 6) });
            optStack.Children.Add(new GlassUi.GlassSwitchControl(Loc.T("Создать ярлык в меню «Пуск»", "Create Start Menu shortcut"), _createStartMenuShortcut, _theme, okGreen, delegate (bool v) { _createStartMenuShortcut = v; }).Root);
            optStack.Children.Add(new Border { Height = 1, Background = new SolidColorBrush(_theme.Border), Margin = new Thickness(0, 6, 0, 6) });
            optStack.Children.Add(new GlassUi.GlassSwitchControl(Loc.T("Запустить PulseDrop после установки", "Launch PulseDrop after installation"), _launchAfterInstall, _theme, okGreen, delegate (bool v) { _launchAfterInstall = v; }).Root);
            optStack.Children.Add(new Border { Height = 1, Background = new SolidColorBrush(_theme.Border), Margin = new Thickness(0, 6, 0, 6) });
            optStack.Children.Add(new GlassUi.GlassSwitchControl(Loc.T("Отправлять анонимную диагностику (Opt-In, без файлов и ссылок)", "Send anonymous diagnostics (Opt-In, no files or URLs)"), _telemetryOptIn, _theme, okGreen, delegate (bool v) { _telemetryOptIn = v; }).Root);
            optBox.Child = optStack;
            _contentHost.Children.Add(optBox);

            Border revBox = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(_theme.Border),
                Background = new SolidColorBrush(Color.FromArgb(14, 255, 255, 255)),
                Padding = new Thickness(16, 12, 16, 12),
                Margin = new Thickness(0, 0, 0, 20)
            };
            StackPanel stats = new StackPanel();
            if (_report != null)
            {
                stats.Children.Add(new TextBlock { Text = Loc.T("• К установке / обновлению: ", "• To install / update: ") + _report.DownloadCount, Foreground = new SolidColorBrush(_theme.AccentBright), FontSize = 12, Margin = new Thickness(0, 0, 0, 4) });
                stats.Children.Add(new TextBlock { Text = Loc.T("• Уже актуальны (SHA-256): ", "• Already up to date (SHA-256): ") + _report.UpToDateCount, Foreground = new SolidColorBrush(_theme.Success), FontSize = 12, Margin = new Thickness(0, 0, 0, 4) });
                stats.Children.Add(new TextBlock { Text = Loc.T("• Старые файлы к очистке: ", "• Obsolete files to clean: ") + _report.ObsoleteCount, Foreground = new SolidColorBrush(_theme.Warn), FontSize = 12, Margin = new Thickness(0, 0, 0, 4) });
                stats.Children.Add(new TextBlock { Text = Loc.T("• Защищённые личные файлы: ", "• Protected personal files: ") + _report.ProtectedCount, Foreground = new SolidColorBrush(_theme.TextMuted), FontSize = 12 });
            }
            revBox.Child = stats;
            _contentHost.Children.Add(revBox);

            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            row.Children.Add(GlassUi.MakeInteractiveButton(Loc.T("← Назад", "← Back"), "glass", _theme, 12, 40, false, delegate { _step = 0; RenderCurrentStep(true); }));
            Button go = GlassUi.MakeInteractiveButton(Loc.T("Установить", "Install"), "primary", _theme, 12, 40, true, delegate
            {
                string typed = _dirBox != null ? (_dirBox.Text ?? "").Trim() : "";
                if (!string.IsNullOrEmpty(typed)) _installDir = typed;
                _report = UpdaterCore.InspectDirectory(_installDir, _manifest);
                _step = 2;
                _installDone = false;
                RunInstall();
            });
            go.Margin = new Thickness(10, 0, 0, 0);
            go.MinWidth = 156;
            row.Children.Add(go);
            _contentHost.Children.Add(row);
        }

        private ProgressBar _pb;
        private TextBlock _progMsg;

        private void RefreshProgressTexts()
        {
            if (_progTitle != null)
                _progTitle.Text = _updateMode
                    ? Loc.T("Обновление PulseDrop...", "Updating PulseDrop...")
                    : Loc.T("Установка PulseDrop...", "Installing PulseDrop...");
            if (_progMsg != null)
            {
                if (_progPhase == "error") _progMsg.Text = _progError;
                else if (_progPhase == "wait_pid") _progMsg.Text = Loc.T("Ожидание закрытия предыдущей версии...", "Waiting for previous instance to exit...");
                else if (_progPhase == "manifest") _progMsg.Text = Loc.T("Проверка манифеста и версии...", "Validating manifest and version...");
                else if (_progPhase == "item") _progMsg.Text = Loc.T("Подготовка и проверка SHA-256: ", "Staging & verifying SHA-256: ") + _progItemName;
                else if (_progPhase == "swap") _progMsg.Text = Loc.T("Атомарное обновление файлов...", "Applying atomic swap...");
                else if (_progPhase == "verify") _progMsg.Text = Loc.T("Контрольная проверка SHA-256 и версии...", "Final SHA-256 & version check...");
                else if (_progPhase == "shortcut") _progMsg.Text = Loc.T("Создание ярлыков...", "Creating shortcuts...");
                else _progMsg.Text = Loc.T("Подготовка...", "Preparing...");
            }
        }

        private void RenderProgressStep()
        {
            _progPhase = "prep";
            _progItemName = "";
            _progError = "";
            _progTitle = new TextBlock
            {
                Text = _updateMode
                    ? Loc.T("Обновление PulseDrop...", "Updating PulseDrop...")
                    : Loc.T("Установка PulseDrop...", "Installing PulseDrop..."),
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(_theme.Text),
                Margin = new Thickness(0, 82, 0, 22),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _contentHost.Children.Add(_progTitle);
            _pb = new ProgressBar
            {
                Height = 8,
                Minimum = 0,
                Maximum = 100,
                Value = 12,
                Foreground = new SolidColorBrush(_theme.AccentBright),
                Background = new SolidColorBrush(_theme.BgElevated),
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 0, 0, 14)
            };
            _progMsg = new TextBlock
            {
                FontSize = 12.5,
                Foreground = new SolidColorBrush(_theme.TextMuted),
                Text = Loc.T("Подготовка...", "Preparing..."),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _contentHost.Children.Add(_pb);
            _contentHost.Children.Add(_progMsg);
        }

        private void RenderDoneStep()
        {
            Border check = new Border
            {
                Width = 60,
                Height = 60,
                CornerRadius = new CornerRadius(30),
                Background = new SolidColorBrush(Color.FromArgb(40, 48, 209, 88)),
                BorderThickness = new Thickness(2),
                BorderBrush = new SolidColorBrush(_theme.Success),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 52, 0, 18)
            };
            check.Child = new TextBlock { Text = "✓", FontSize = 28, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(_theme.Success), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _contentHost.Children.Add(check);

            _contentHost.Children.Add(new TextBlock { Text = Loc.T("Установка завершена!", "Installation Complete!"), FontSize = 21, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(_theme.Text), HorizontalAlignment = HorizontalAlignment.Center });
            _contentHost.Children.Add(new TextBlock { Text = _installDir, FontSize = 12, Foreground = new SolidColorBrush(_theme.TextMuted), HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 28) });

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            btns.Children.Add(GlassUi.MakeInteractiveButton(Loc.T("Открыть папку", "Open Folder"), "glass", _theme, 12, 40, false, delegate { NativeDialogs.OpenFolder(_installDir); }));
            Button launch = GlassUi.MakeInteractiveButton(Loc.T("Запустить PulseDrop", "Launch PulseDrop"), "primary", _theme, 12, 40, true, delegate
            {
                string exePath = Path.Combine(_installDir, "PulseDrop.exe");
                if (File.Exists(exePath))
                    Process.Start(new ProcessStartInfo(exePath, "--lang " + Loc.Current) { UseShellExecute = true });
                Close();
            });
            launch.Margin = new Thickness(10, 0, 0, 0);
            btns.Children.Add(launch);
            Button closeBtn = GlassUi.MakeInteractiveButton(Loc.T("Закрыть", "Close"), "glass", _theme, 12, 40, false, Close);
            closeBtn.Margin = new Thickness(10, 0, 0, 0);
            btns.Children.Add(closeBtn);
            _contentHost.Children.Add(btns);
        }

        private void RunInstall()
        {
            RenderCurrentStep(true);
            Thread t = new Thread(delegate ()
            {
                string stagingDir = null;
                try
                {
                    if (_parentPid > 0)
                    {
                        Dispatcher.BeginInvoke(new Action(delegate () { _progPhase = "wait_pid"; RefreshProgressTexts(); GlassUi.AnimateProgress(_pb, 16, 180); }));
                        UpdaterCore.WaitForProcessExit(_parentPid, 15000);
                    }

                    if (!Directory.Exists(_installDir)) Directory.CreateDirectory(_installDir);
                    string exePath = Path.Combine(_installDir, "PulseDrop.exe");
                    string oldVer = UpdaterCore.ReadExecutableVersion(exePath);

                    Dispatcher.BeginInvoke(new Action(delegate () { _progPhase = "manifest"; RefreshProgressTexts(); GlassUi.AnimateProgress(_pb, 26, 180); }));
                    if (_manifest == null)
                    {
                        try { _manifest = UpdaterCore.FetchOnlineManifest(AppInfo.ManifestUrl, 8000, null); }
                        catch
                        {
                            AppManifest emb = LoadEmbeddedManifest();
                            if (!string.IsNullOrEmpty(_targetVer) && UpdaterCore.CompareVersions(emb.version, _targetVer) != 0)
                                throw new InvalidDataException(Loc.T("Нет сети, а встроенный пакет имеет другую версию", "Offline and embedded package version does not match target"));
                            _manifest = emb;
                        }
                    }

                    string validErr;
                    if (!UpdaterCore.ValidateManifestIntegrity(_manifest, _targetVer, out validErr))
                        throw new InvalidDataException(validErr);

                    if (_updateMode && !string.IsNullOrEmpty(oldVer) && UpdaterCore.CompareVersions(_manifest.version, oldVer) < 0)
                        throw new InvalidOperationException(Loc.T("Откат на более старую версию запрещён (" + oldVer + " → " + _manifest.version + ")", "Downgrade is blocked (" + oldVer + " -> " + _manifest.version + ")"));

                    string spaceErr;
                    if (!UpdaterCore.HasFreeSpaceForUpdate(_installDir, UpdaterCore.ComputeRequiredUpdateBytes(_manifest), out spaceErr))
                        throw new IOException(spaceErr);

                    _report = UpdaterCore.InspectDirectory(_installDir, _manifest);

                    // 1. Stage & verify SHA-256 of EVERY file before touching the live folder!
                    stagingDir = Path.Combine(_installDir, ".staging-v" + _manifest.version + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
                    Directory.CreateDirectory(stagingDir);
                    List<string> stagedNames = new List<string>();
                    string expectedExeSha = "";

                    if (_report != null)
                    {
                        foreach (RevisionItem item in _report.Items)
                        {
                            if (string.Equals(item.Name, "PulseDrop.exe", StringComparison.OrdinalIgnoreCase))
                                expectedExeSha = item.ExpectedSha256;

                            if (item.Action != FileActionKind.Download && item.Action != FileActionKind.Update) continue;
                            string itemName = item.Name;
                            Dispatcher.BeginInvoke(new Action(delegate () { _progPhase = "item"; _progItemName = itemName; RefreshProgressTexts(); GlassUi.AnimateProgress(_pb, 56, 220); }));

                            string partPath = Path.Combine(stagingDir, item.Name + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".part");
                            string stagedPath = Path.Combine(stagingDir, item.Name);

                            bool okDl = TryDownloadFile(item.DownloadUrl, partPath);
                            if (!okDl)
                            {
                                // Offline fallback allowed ONLY if embedded binary SHA-256 strictly matches manifest!
                                TryExtractEmbedded(item.Name, partPath);
                            }
                            UpdaterCore.VerifyStagedFile(partPath, stagedPath, item.ExpectedSha256);
                            stagedNames.Add(item.Name);
                        }
                    }

                    // 2. Atomic swap with full rollback on any error!
                    if (stagedNames.Count > 0)
                    {
                        Dispatcher.BeginInvoke(new Action(delegate () { _progPhase = "swap"; RefreshProgressTexts(); GlassUi.AnimateProgress(_pb, 76, 180); }));
                        UpdaterCore.SwapWithRollback(_installDir, stagingDir, stagedNames.ToArray(), string.IsNullOrEmpty(oldVer) ? "prev" : oldVer);
                    }

                    // 3. Clean obsolete PulseDrop artifacts & verify installed executable SHA-256 + FileVersionInfo
                    UpdaterCore.SafeDeleteObsolete(_report);
                    Dispatcher.BeginInvoke(new Action(delegate () { _progPhase = "verify"; RefreshProgressTexts(); GlassUi.AnimateProgress(_pb, 88, 160); }));
                    UpdaterCore.VerifyInstalledExecutable(exePath, expectedExeSha, _manifest.version);

                    if (!_updateMode)
                    {
                        AppSettings s = Storage.LoadSettings();
                        s.Lang = Loc.Current;
                        s.TelemetryEnabled = _telemetryOptIn;
                        s.TelemetryPromptShown = true;
                        if (string.IsNullOrEmpty(s.InstallId)) s.InstallId = Guid.NewGuid().ToString("N");
                        Storage.SaveSettings(s);
                        TryAddToUserPath(_installDir);
                    }

                    if (_createDesktopShortcut && File.Exists(exePath))
                    {
                        Dispatcher.BeginInvoke(new Action(delegate () { _progPhase = "shortcut"; RefreshProgressTexts(); GlassUi.AnimateProgress(_pb, 94, 150); }));
                        TryCreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "PulseDrop.lnk"), exePath);
                    }
                    if (_createStartMenuShortcut && File.Exists(exePath))
                    {
                        string startDir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                        TryCreateShortcut(Path.Combine(startDir, "PulseDrop.lnk"), exePath);
                    }

                    string launchArgs = "--lang " + Loc.Current;
                    if (_updateMode && !string.IsNullOrEmpty(oldVer))
                        launchArgs += " --updated-from " + oldVer;

                    Dispatcher.BeginInvoke(new Action(delegate ()
                    {
                        GlassUi.AnimateProgress(_pb, 100, 160);
                        if (_launchAfterInstall && File.Exists(exePath))
                        {
                            Process.Start(new ProcessStartInfo(exePath, launchArgs) { UseShellExecute = true });
                            if (_funnel != null) _funnel.SuppressAnimations = true;
                            Close();
                        }
                        else
                        {
                            _installDone = true;
                            RenderCurrentStep(true);
                        }
                    }));
                }
                catch (Exception ex)
                {
                    string errText = ex.Message;
                    Dispatcher.BeginInvoke(new Action(delegate ()
                    {
                        _progPhase = "error";
                        _progError = errText;
                        RefreshProgressTexts();
                        if (_progMsg != null) _progMsg.Foreground = new SolidColorBrush(_theme.Danger);
                        Button closeErr = GlassUi.MakeInteractiveButton(Loc.T("Закрыть", "Close"), "glass", _theme, 11, 36, false, Close);
                        closeErr.HorizontalAlignment = HorizontalAlignment.Center;
                        closeErr.Margin = new Thickness(0, 18, 0, 0);
                        _contentHost.Children.Add(closeErr);
                    }));
                }
                finally
                {
                    try { if (!string.IsNullOrEmpty(stagingDir) && Directory.Exists(stagingDir)) Directory.Delete(stagingDir, true); } catch { }
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        private static void TryAddToUserPath(string installDir)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(installDir)) return;
                string full = Path.GetFullPath(installDir).TrimEnd('\\');
                string tempRoot = Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\');
                if (full.StartsWith(tempRoot, StringComparison.OrdinalIgnoreCase)) return;

                string current = Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User) ?? "";
                string[] parts = current.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string p in parts)
                {
                    if (string.Equals(p.Trim().TrimEnd('\\'), full, StringComparison.OrdinalIgnoreCase))
                        return;
                }
                string updated = string.IsNullOrEmpty(current) ? full : (current.TrimEnd(';') + ";" + full);
                Environment.SetEnvironmentVariable("PATH", updated, EnvironmentVariableTarget.User);
            }
            catch { }
        }

        private static void TryCreateShortcut(string shortcutPath, string targetExe)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                if (t == null) return;
                object shell = Activator.CreateInstance(t);
                object link = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
                link.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { targetExe });
                link.GetType().InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { Path.GetDirectoryName(targetExe) });
                link.GetType().InvokeMember("IconLocation", BindingFlags.SetProperty, null, link, new object[] { targetExe + ",0" });
                link.GetType().InvokeMember("Description", BindingFlags.SetProperty, null, link, new object[] { "PulseDrop — YouTube & Media Downloader" });
                link.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
            }
            catch { }
        }

        private static bool TryDownloadFile(string url, string dest)
        {
            if (string.IsNullOrEmpty(url)) return false;
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = "PulseDropSetup/" + AppInfo.Version;
                req.AllowAutoRedirect = true;
                req.Timeout = 30000;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream input = resp.GetResponseStream())
                using (FileStream fs = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.Read))
                {
                    input.CopyTo(fs);
                }
                return true;
            }
            catch { return false; }
        }

        private static void TryExtractEmbedded(string name, string dest)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream st = asm.GetManifestResourceStream(name))
            {
                if (st == null) throw new FileNotFoundException("Embedded resource missing: " + name);
                using (FileStream fs = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.Read))
                    st.CopyTo(fs);
            }
        }
    }

    public static class SetupProgram
    {
        [STAThread]
        public static void Main(string[] args)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            bool updateMode = false;
            string lang = null;
            string dirArg = null;
            int pid = 0;
            string targetVer = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--update", StringComparison.OrdinalIgnoreCase)) updateMode = true;
                else if (string.Equals(args[i], "--lang", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) lang = args[++i];
                else if (string.Equals(args[i], "--dir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) dirArg = args[++i];
                else if (string.Equals(args[i], "--pid", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) int.TryParse(args[++i], out pid);
                else if (string.Equals(args[i], "--target-ver", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) targetVer = args[++i];
            }
            Application app = new Application();
            app.Run(new SetupWindow(updateMode, lang, dirArg, pid, targetVer));
        }
    }
}

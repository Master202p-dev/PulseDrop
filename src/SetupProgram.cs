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
using System.Windows.Media.Effects;

[assembly: AssemblyTitle("PulseDropSetup")]
[assembly: AssemblyDescription("Smart open-source installer and updater for PulseDrop")]
[assembly: AssemblyCompany("Master202p")]
[assembly: AssemblyProduct("PulseDrop")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace PulseDrop
{
    public class SetupWindow : Window
    {
        private bool _updateMode;
        private string _installDir;
        private bool _createDesktopShortcut = true;
        private bool _createStartMenuShortcut = true;
        private bool _launchAfterInstall = true;
        private AppManifest _manifest;
        private RevisionReport _report;

        private Border _card;
        private StackPanel _contentHost;
        private TextBlock _langRuBtn;
        private TextBlock _langEnBtn;
        private Border _langRuPill;
        private Border _langEnPill;
        private int _step;
        private bool _installDone;

        public SetupWindow(bool updateMode, string initialLang)
        {
            _updateMode = updateMode;
            _installDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppInfo.Name);
            if (!string.IsNullOrEmpty(initialLang)) Loc.InitLanguage(initialLang);

            Title = AppInfo.Name + " Setup";
            Width = 590;
            Height = 560;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;

            Grid root = new Grid { Margin = new Thickness(16) };
            _card = new Border
            {
                CornerRadius = new CornerRadius(18),
                Background = new SolidColorBrush(Color.FromRgb(22, 21, 29)),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromRgb(68, 64, 88)),
                Effect = new DropShadowEffect { BlurRadius = 32, ShadowDepth = 8, Opacity = 0.65, Color = Colors.Black },
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(0.94, 0.94),
                Opacity = 0
            };

            DockPanel dp = new DockPanel();
            Border hdr = new Border { Height = 46, Padding = new Thickness(16, 0, 14, 0), BorderThickness = new Thickness(0, 0, 0, 1), BorderBrush = new SolidColorBrush(Color.FromRgb(42, 40, 54)) };
            hdr.MouseLeftButtonDown += delegate { try { DragMove(); } catch { } };
            DockPanel hd = new DockPanel();

            // macOS traffic-light dots in Setup header
            StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            dots.Children.Add(MakeDot(Color.FromRgb(255, 95, 86), delegate { Close(); }));
            dots.Children.Add(MakeDot(Color.FromRgb(255, 189, 46), delegate { WindowState = WindowState.Minimized; }));
            DockPanel.SetDock(dots, Dock.Left);
            hd.Children.Add(dots);

            // Header RU | EN segmented pill
            Border langWrap = new Border
            {
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(2),
                Background = new SolidColorBrush(Color.FromRgb(32, 30, 42)),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromRgb(64, 60, 82)),
                VerticalAlignment = VerticalAlignment.Center
            };
            StackPanel ls = new StackPanel { Orientation = Orientation.Horizontal };
            _langRuPill = new Border { CornerRadius = new CornerRadius(999), Padding = new Thickness(8, 2, 8, 2), Cursor = Cursors.Hand };
            _langRuBtn = new TextBlock { Text = "RU", FontSize = 10.5, FontWeight = FontWeights.Bold };
            _langRuPill.Child = _langRuBtn;
            _langRuPill.MouseLeftButtonUp += delegate { Loc.SetLanguage("ru"); RefreshLangButtons(); RenderCurrentStep(true); };

            _langEnPill = new Border { CornerRadius = new CornerRadius(999), Padding = new Thickness(8, 2, 8, 2), Cursor = Cursors.Hand };
            _langEnBtn = new TextBlock { Text = "EN", FontSize = 10.5, FontWeight = FontWeights.Bold };
            _langEnPill.Child = _langEnBtn;
            _langEnPill.MouseLeftButtonUp += delegate { Loc.SetLanguage("en"); RefreshLangButtons(); RenderCurrentStep(true); };
            ls.Children.Add(_langRuPill);
            ls.Children.Add(_langEnPill);
            langWrap.Child = ls;
            DockPanel.SetDock(langWrap, Dock.Right);
            hd.Children.Add(langWrap);

            hd.Children.Add(new TextBlock { Text = AppInfo.Name + " Setup  ·  v" + AppInfo.Version, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
            hdr.Child = hd;
            DockPanel.SetDock(hdr, Dock.Top);
            dp.Children.Add(hdr);

            _contentHost = new StackPanel { Margin = new Thickness(28, 22, 28, 24) };
            dp.Children.Add(_contentHost);
            _card.Child = dp;
            root.Children.Add(_card);
            Content = root;

            Loaded += delegate
            {
                _card.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
                ScaleTransform sc = (ScaleTransform)_card.RenderTransform;
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.94, 1.0, TimeSpan.FromMilliseconds(360)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.22 } });
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.94, 1.0, TimeSpan.FromMilliseconds(360)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.22 } });
            };

            RefreshLangButtons();
            if (_updateMode) { _step = 1; LoadManifestAndInspect(); }
            else { _step = 0; RenderCurrentStep(false); }
        }

        private Border MakeDot(Color c, Action onClick)
        {
            Border b = new Border { Width = 12, Height = 12, CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(c), Margin = new Thickness(0, 0, 7, 0), Cursor = Cursors.Hand };
            b.MouseLeftButtonUp += delegate { onClick(); };
            return b;
        }

        private void RefreshLangButtons()
        {
            bool en = Loc.IsEn;
            _langRuPill.Background = !en ? new SolidColorBrush(Color.FromRgb(255, 59, 115)) : Brushes.Transparent;
            _langRuBtn.Foreground = !en ? Brushes.White : new SolidColorBrush(Color.FromRgb(140, 138, 158));
            _langEnPill.Background = en ? new SolidColorBrush(Color.FromRgb(255, 59, 115)) : Brushes.Transparent;
            _langEnBtn.Foreground = en ? Brushes.White : new SolidColorBrush(Color.FromRgb(140, 138, 158));
        }

        private void RenderCurrentStep(bool animate)
        {
            _contentHost.Children.Clear();
            if (_step == 0) RenderLanguageStep();
            else if (_step == 1) RenderOptionsAndRevisionStep();
            else if (_installDone) RenderDoneStep();
            else RenderProgressStep();

            if (animate)
            {
                TranslateTransform tr = new TranslateTransform(0, 12);
                _contentHost.RenderTransform = tr;
                _contentHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(220)));
                tr.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(280)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            }
        }

        private void RenderLanguageStep()
        {
            _contentHost.Children.Add(new TextBlock { Text = "PulseDrop", FontSize = 30, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 16, 0, 0) });
            _contentHost.Children.Add(new TextBlock { Text = Loc.T("Выберите язык установки", "Choose installer language"), FontSize = 13.5, Foreground = new SolidColorBrush(Color.FromRgb(166, 165, 184)), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 28) });

            Grid g = new Grid { Margin = new Thickness(0, 0, 0, 32) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border ruCard = MakeLangCard("Русский", "Язык по умолчанию", !Loc.IsEn, delegate { Loc.SetLanguage("ru"); RefreshLangButtons(); RenderCurrentStep(true); });
            Border enCard = MakeLangCard("English", "International interface", Loc.IsEn, delegate { Loc.SetLanguage("en"); RefreshLangButtons(); RenderCurrentStep(true); });
            Grid.SetColumn(ruCard, 0); Grid.SetColumn(enCard, 2);
            g.Children.Add(ruCard); g.Children.Add(enCard);
            _contentHost.Children.Add(g);

            Button next = MakeSetupAccentBtn(Loc.T("Продолжить →", "Continue →"), delegate { _step = 1; LoadManifestAndInspect(); });
            next.HorizontalAlignment = HorizontalAlignment.Center;
            next.MinWidth = 200;
            _contentHost.Children.Add(next);
        }

        private Border MakeLangCard(string title, string sub, bool selected, Action onClick)
        {
            Border b = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1.6),
                BorderBrush = new SolidColorBrush(selected ? Color.FromRgb(255, 59, 115) : Color.FromRgb(64, 60, 82)),
                Background = new SolidColorBrush(selected ? Color.FromArgb(40, 255, 59, 115) : Color.FromRgb(32, 31, 42)),
                Padding = new Thickness(18, 26, 18, 26),
                Cursor = Cursors.Hand,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1, 1)
            };
            StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = sub, FontSize = 11.8, Foreground = new SolidColorBrush(Color.FromRgb(166, 165, 184)), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 5, 0, 0) });
            b.Child = sp;
            b.MouseEnter += delegate
            {
                ScaleTransform sc = (ScaleTransform)b.RenderTransform;
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.03, TimeSpan.FromMilliseconds(140)));
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.03, TimeSpan.FromMilliseconds(140)));
            };
            b.MouseLeave += delegate
            {
                ScaleTransform sc = (ScaleTransform)b.RenderTransform;
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(160)));
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(160)));
            };
            b.MouseLeftButtonUp += delegate { onClick(); };
            return b;
        }

        private void LoadManifestAndInspect()
        {
            _contentHost.Children.Clear();
            _contentHost.Children.Add(new TextBlock { Text = Loc.T("Проверка манифеста и папки установки...", "Checking manifest and installation folder..."), Foreground = new SolidColorBrush(Color.FromRgb(166, 165, 184)), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 140, 0, 0) });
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
            _contentHost.Children.Add(new TextBlock { Text = Loc.T("Настройка установки v" + ver, "Configure install v" + ver), FontSize = 19, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 12) });

            // 1. Install directory chooser (Куда качать!)
            _contentHost.Children.Add(new TextBlock { Text = Loc.T("Папка установки (куда установить):", "Install folder (where to install):"), FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(176, 174, 194)), Margin = new Thickness(0, 0, 0, 5) });
            DockPanel dirRow = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            TextBox dirBox = new TextBox
            {
                Text = _installDir,
                Height = 34,
                Padding = new Thickness(10, 4, 10, 4),
                VerticalContentAlignment = VerticalAlignment.Center,
                FontSize = 12.2,
                Foreground = Brushes.White,
                Background = new SolidColorBrush(Color.FromRgb(30, 29, 40)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(68, 64, 88)),
                BorderThickness = new Thickness(1)
            };
            Button browse = MakeSetupGhostBtn(Loc.T("Обзор...", "Browse..."), delegate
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
            dirRow.Children.Add(dirBox);
            _contentHost.Children.Add(dirRow);

            // 2. Options: Create desktop shortcut? Start Menu? Launch after install?
            Border optBox = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromRgb(56, 53, 72)), Background = new SolidColorBrush(Color.FromRgb(29, 28, 38)), Padding = new Thickness(14, 12, 14, 12), Margin = new Thickness(0, 0, 0, 14) };
            StackPanel optStack = new StackPanel();
            optStack.Children.Add(MakeToggleRow(Loc.T("Создать ярлык на рабочем столе", "Create Desktop shortcut"), _createDesktopShortcut, delegate (bool v) { _createDesktopShortcut = v; }));
            optStack.Children.Add(MakeToggleRow(Loc.T("Создать ярлык в меню «Пуск»", "Create Start Menu shortcut"), _createStartMenuShortcut, delegate (bool v) { _createStartMenuShortcut = v; }));
            optStack.Children.Add(MakeToggleRow(Loc.T("Запустить PulseDrop после установки", "Launch PulseDrop after installation"), _launchAfterInstall, delegate (bool v) { _launchAfterInstall = v; }));
            optBox.Child = optStack;
            _contentHost.Children.Add(optBox);

            // 3. Revision preview card
            Border revBox = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromRgb(56, 53, 72)), Background = new SolidColorBrush(Color.FromRgb(26, 25, 34)), Padding = new Thickness(14, 11, 14, 11), Margin = new Thickness(0, 0, 0, 18) };
            StackPanel stats = new StackPanel();
            if (_report != null)
            {
                stats.Children.Add(new TextBlock { Text = Loc.T("• К установке/обновлению: ", "• To install/update: ") + _report.DownloadCount, Foreground = new SolidColorBrush(Color.FromRgb(255, 59, 115)), FontSize = 12, Margin = new Thickness(0, 0, 0, 4) });
                stats.Children.Add(new TextBlock { Text = Loc.T("• Уже актуальны (SHA-256): ", "• Already up to date (SHA-256): ") + _report.UpToDateCount, Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153)), FontSize = 12, Margin = new Thickness(0, 0, 0, 4) });
                stats.Children.Add(new TextBlock { Text = Loc.T("• Старые файлы к очистке: ", "• Obsolete files to clean: ") + _report.ObsoleteCount, Foreground = new SolidColorBrush(Color.FromRgb(251, 191, 36)), FontSize = 12, Margin = new Thickness(0, 0, 0, 4) });
                stats.Children.Add(new TextBlock { Text = Loc.T("• Защищённые личные файлы: ", "• Protected personal files: ") + _report.ProtectedCount, Foreground = new SolidColorBrush(Color.FromRgb(166, 165, 184)), FontSize = 12 });
            }
            revBox.Child = stats;
            _contentHost.Children.Add(revBox);

            // Buttons row
            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            row.Children.Add(MakeSetupGhostBtn(Loc.T("← Назад", "← Back"), delegate { _step = 0; RenderCurrentStep(true); }));
            Button go = MakeSetupAccentBtn(Loc.T("Установить", "Install"), delegate
            {
                string typed = (dirBox.Text ?? "").Trim();
                if (!string.IsNullOrEmpty(typed)) _installDir = typed;
                _report = UpdaterCore.InspectDirectory(_installDir, _manifest);
                _step = 2;
                _installDone = false;
                RunInstall();
            });
            go.Margin = new Thickness(10, 0, 0, 0);
            go.MinWidth = 140;
            row.Children.Add(go);
            _contentHost.Children.Add(row);
        }

        private Grid MakeToggleRow(string label, bool initial, Action<bool> onChanged)
        {
            bool state = initial;
            Grid g = new Grid { Margin = new Thickness(0, 4, 0, 4), Cursor = Cursors.Hand };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock tb = new TextBlock { Text = label, FontSize = 12.6, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(tb, 0);
            g.Children.Add(tb);

            // iOS-style animated sliding pill switch
            Border track = new Border
            {
                Width = 40,
                Height = 22,
                CornerRadius = new CornerRadius(11),
                Background = new SolidColorBrush(state ? Color.FromRgb(255, 59, 115) : Color.FromRgb(64, 62, 82))
            };
            TranslateTransform knobSlide = new TranslateTransform(state ? 18 : 0, 0);
            Border knob = new Border
            {
                Width = 18,
                Height = 18,
                CornerRadius = new CornerRadius(9),
                Background = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(2, 0, 0, 0),
                RenderTransform = knobSlide
            };
            track.Child = knob;
            Grid.SetColumn(track, 1);
            g.Children.Add(track);

            g.MouseLeftButtonUp += delegate
            {
                state = !state;
                track.Background = new SolidColorBrush(state ? Color.FromRgb(255, 59, 115) : Color.FromRgb(64, 62, 82));
                knobSlide.BeginAnimation(TranslateTransform.XProperty,
                    new DoubleAnimation(state ? 18 : 0, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
                onChanged(state);
            };
            return g;
        }

        private ProgressBar _pb;
        private TextBlock _progMsg;

        private void RenderProgressStep()
        {
            _contentHost.Children.Add(new TextBlock { Text = Loc.T("Установка PulseDrop...", "Installing PulseDrop..."), FontSize = 20, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Margin = new Thickness(0, 70, 0, 20), HorizontalAlignment = HorizontalAlignment.Center });
            _pb = new ProgressBar { Height = 10, Minimum = 0, Maximum = 100, Value = 12, Foreground = new SolidColorBrush(Color.FromRgb(255, 59, 115)), Background = new SolidColorBrush(Color.FromRgb(42, 40, 54)), BorderThickness = new Thickness(0), Margin = new Thickness(0, 0, 0, 14) };
            _progMsg = new TextBlock { FontSize = 12.5, Foreground = new SolidColorBrush(Color.FromRgb(166, 165, 184)), Text = Loc.T("Подготовка...", "Preparing..."), HorizontalAlignment = HorizontalAlignment.Center };
            _contentHost.Children.Add(_pb);
            _contentHost.Children.Add(_progMsg);
        }

        private void RenderDoneStep()
        {
            Border check = new Border
            {
                Width = 58,
                Height = 58,
                CornerRadius = new CornerRadius(29),
                Background = new SolidColorBrush(Color.FromArgb(40, 52, 211, 153)),
                BorderThickness = new Thickness(2),
                BorderBrush = new SolidColorBrush(Color.FromRgb(52, 211, 153)),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 44, 0, 16)
            };
            check.Child = new TextBlock { Text = "✓", FontSize = 28, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _contentHost.Children.Add(check);

            _contentHost.Children.Add(new TextBlock { Text = Loc.T("Установка завершена!", "Installation Complete!"), FontSize = 20, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center });
            _contentHost.Children.Add(new TextBlock { Text = _installDir, FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(166, 165, 184)), HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 26) });

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            btns.Children.Add(MakeSetupGhostBtn(Loc.T("Открыть папку", "Open Folder"), delegate { NativeDialogs.OpenFolder(_installDir); }));
            Button launch = MakeSetupAccentBtn(Loc.T("Запустить PulseDrop", "Launch PulseDrop"), delegate
            {
                string exePath = Path.Combine(_installDir, "PulseDrop.exe");
                if (File.Exists(exePath))
                    Process.Start(new ProcessStartInfo(exePath, "--lang " + Loc.Current) { UseShellExecute = true });
                Close();
            });
            launch.Margin = new Thickness(10, 0, 0, 0);
            btns.Children.Add(launch);
            Button closeBtn = MakeSetupGhostBtn(Loc.T("Закрыть", "Close"), Close);
            closeBtn.Margin = new Thickness(10, 0, 0, 0);
            btns.Children.Add(closeBtn);
            _contentHost.Children.Add(btns);
        }

        private void RunInstall()
        {
            RenderCurrentStep(true);
            Thread t = new Thread(delegate ()
            {
                try
                {
                    if (!Directory.Exists(_installDir)) Directory.CreateDirectory(_installDir);
                    if (_report != null)
                    {
                        foreach (RevisionItem item in _report.Items)
                        {
                            if (item.Action != FileActionKind.Download && item.Action != FileActionKind.Update) continue;
                            Dispatcher.BeginInvoke(new Action(delegate () { _progMsg.Text = item.Name; _pb.Value = 52; }));
                            string tmp = item.FullPath + ".part";
                            if (!TryDownloadFile(item.DownloadUrl, tmp))
                                TryExtractEmbedded(item.Name, tmp);
                            UpdaterCore.VerifyAndInstallFile(tmp, item.FullPath, item.ExpectedSha256);
                        }
                        UpdaterCore.SafeDeleteObsolete(_report);
                    }

                    AppSettings s = Storage.LoadSettings();
                    s.Lang = Loc.Current;
                    Storage.SaveSettings(s);

                    string exePath = Path.Combine(_installDir, "PulseDrop.exe");
                    if (_createDesktopShortcut && File.Exists(exePath))
                    {
                        Dispatcher.BeginInvoke(new Action(delegate () { _progMsg.Text = Loc.T("Создание ярлыка...", "Creating shortcuts..."); _pb.Value = 82; }));
                        TryCreateShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "PulseDrop.lnk"), exePath);
                    }
                    if (_createStartMenuShortcut && File.Exists(exePath))
                    {
                        string startDir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                        TryCreateShortcut(Path.Combine(startDir, "PulseDrop.lnk"), exePath);
                    }

                    Dispatcher.BeginInvoke(new Action(delegate ()
                    {
                        _pb.Value = 100;
                        if (_launchAfterInstall && File.Exists(exePath))
                        {
                            Process.Start(new ProcessStartInfo(exePath, "--lang " + Loc.Current) { UseShellExecute = true });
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
                    Dispatcher.BeginInvoke(new Action(delegate () { _progMsg.Text = ex.Message; _progMsg.Foreground = new SolidColorBrush(Color.FromRgb(248, 113, 113)); }));
                }
            });
            t.IsBackground = true;
            t.Start();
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
                using (FileStream fs = new FileStream(dest, FileMode.Create, FileAccess.Write))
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
                using (FileStream fs = new FileStream(dest, FileMode.Create, FileAccess.Write))
                    st.CopyTo(fs);
            }
        }

        private Button MakeSetupAccentBtn(string text, Action onClick)
        {
            Button b = new Button
            {
                Content = text,
                Height = 36,
                Padding = new Thickness(18, 0, 18, 0),
                Background = new SolidColorBrush(Color.FromRgb(255, 59, 115)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            b.Click += delegate { onClick(); };
            return b;
        }

        private Button MakeSetupGhostBtn(string text, Action onClick)
        {
            Button b = new Button
            {
                Content = text,
                Height = 34,
                Padding = new Thickness(14, 0, 14, 0),
                Foreground = new SolidColorBrush(Color.FromRgb(196, 194, 212)),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromRgb(74, 70, 96)),
                Cursor = Cursors.Hand
            };
            b.Click += delegate { onClick(); };
            return b;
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
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--update", StringComparison.OrdinalIgnoreCase)) updateMode = true;
                else if (string.Equals(args[i], "--lang", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) lang = args[++i];
            }
            Application app = new Application();
            app.Run(new SetupWindow(updateMode, lang));
        }
    }
}

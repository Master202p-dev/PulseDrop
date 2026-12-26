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
using System.Windows.Media.Effects;

[assembly: AssemblyTitle("PulseDropSetup")]
[assembly: AssemblyDescription("Smart open-source installer and updater for PulseDrop")]
[assembly: AssemblyCompany("Master202p")]
[assembly: AssemblyProduct("PulseDrop")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace PulseDrop
{
    public class SetupWindow : Window
    {
        private bool _updateMode;
        private string _installDir;
        private AppManifest _manifest;
        private RevisionReport _report;

        private Border _card;
        private StackPanel _contentHost;
        private TextBlock _langRuBtn;
        private TextBlock _langEnBtn;

        public SetupWindow(bool updateMode, string initialLang)
        {
            _updateMode = updateMode;
            _installDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppInfo.Name);
            if (!string.IsNullOrEmpty(initialLang)) Loc.InitLanguage(initialLang);

            Title = AppInfo.Name + " Setup";
            Width = 540;
            Height = 460;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;

            Grid root = new Grid { Margin = new Thickness(14) };
            _card = new Border
            {
                CornerRadius = new CornerRadius(16),
                Background = new SolidColorBrush(Color.FromRgb(22, 21, 29)),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromRgb(64, 60, 82)),
                Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Opacity = 0.6, Color = Colors.Black }
            };

            DockPanel dp = new DockPanel();
            Border hdr = new Border { Height = 44, Padding = new Thickness(16, 0, 12, 0), BorderThickness = new Thickness(0, 0, 0, 1), BorderBrush = new SolidColorBrush(Color.FromRgb(42, 40, 54)) };
            hdr.MouseLeftButtonDown += delegate { try { DragMove(); } catch { } };
            DockPanel hd = new DockPanel();

            TextBlock closeX = new TextBlock { Text = "×", FontSize = 20, Foreground = new SolidColorBrush(Color.FromRgb(166, 165, 184)), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 2) };
            closeX.MouseLeftButtonUp += delegate { Close(); };
            DockPanel.SetDock(closeX, Dock.Right);
            hd.Children.Add(closeX);

            StackPanel langSwitch = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _langRuBtn = new TextBlock { Text = "RU", FontSize = 11, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand };
            _langEnBtn = new TextBlock { Text = "EN", FontSize = 11, FontWeight = FontWeights.Bold, Cursor = Cursors.Hand };
            _langRuBtn.MouseLeftButtonUp += delegate { Loc.SetLanguage("ru"); RefreshLangButtons(); RenderCurrentStep(); };
            _langEnBtn.MouseLeftButtonUp += delegate { Loc.SetLanguage("en"); RefreshLangButtons(); RenderCurrentStep(); };
            langSwitch.Children.Add(_langRuBtn);
            langSwitch.Children.Add(_langEnBtn);
            DockPanel.SetDock(langSwitch, Dock.Right);
            hd.Children.Add(langSwitch);

            hd.Children.Add(new TextBlock { Text = AppInfo.Name + " Setup", FontSize = 13.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
            hdr.Child = hd;
            DockPanel.SetDock(hdr, Dock.Top);
            dp.Children.Add(hdr);

            _contentHost = new StackPanel { Margin = new Thickness(26, 22, 26, 22) };
            dp.Children.Add(_contentHost);
            _card.Child = dp;
            root.Children.Add(_card);
            Content = root;

            RefreshLangButtons();
            if (_updateMode) { _step = 1; LoadManifestAndInspect(); }
            else { _step = 0; RenderCurrentStep(); }
        }

        private int _step;

        private void RefreshLangButtons()
        {
            _langRuBtn.Foreground = new SolidColorBrush(!Loc.IsEn ? Color.FromRgb(255, 59, 115) : Color.FromRgb(120, 118, 138));
            _langEnBtn.Foreground = new SolidColorBrush(Loc.IsEn ? Color.FromRgb(255, 59, 115) : Color.FromRgb(120, 118, 138));
        }

        private void RenderCurrentStep()
        {
            _contentHost.Children.Clear();
            if (_step == 0) RenderLanguageStep();
            else if (_step == 1) RenderRevisionStep();
            else RenderProgressStep();
        }

        private void RenderLanguageStep()
        {
            _contentHost.Children.Add(new TextBlock { Text = "PulseDrop", FontSize = 26, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center });
            _contentHost.Children.Add(new TextBlock { Text = Loc.T("Выберите язык установки", "Choose installer language"), FontSize = 13, Foreground = new SolidColorBrush(Color.FromRgb(166, 165, 184)), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 24) });

            Grid g = new Grid { Margin = new Thickness(0, 0, 0, 26) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border ruCard = MakeLangCard("Русский", "Язык по умолчанию", !Loc.IsEn, delegate { Loc.SetLanguage("ru"); RefreshLangButtons(); RenderCurrentStep(); });
            Border enCard = MakeLangCard("English", "International interface", Loc.IsEn, delegate { Loc.SetLanguage("en"); RefreshLangButtons(); RenderCurrentStep(); });
            Grid.SetColumn(ruCard, 0); Grid.SetColumn(enCard, 2);
            g.Children.Add(ruCard); g.Children.Add(enCard);
            _contentHost.Children.Add(g);

            Button next = MakeSetupAccentBtn(Loc.T("Продолжить →", "Continue →"), delegate { _step = 1; LoadManifestAndInspect(); });
            next.HorizontalAlignment = HorizontalAlignment.Center;
            next.MinWidth = 180;
            _contentHost.Children.Add(next);
        }

        private Border MakeLangCard(string title, string sub, bool selected, Action onClick)
        {
            Border b = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1.6),
                BorderBrush = new SolidColorBrush(selected ? Color.FromRgb(255, 59, 115) : Color.FromRgb(64, 60, 82)),
                Background = new SolidColorBrush(selected ? Color.FromArgb(40, 255, 59, 115) : Color.FromRgb(32, 31, 42)),
                Padding = new Thickness(18, 22, 18, 22),
                Cursor = Cursors.Hand
            };
            StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = title, FontSize = 16, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = sub, FontSize = 11.5, Foreground = new SolidColorBrush(Color.FromRgb(166, 165, 184)), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) });
            b.Child = sp;
            b.MouseLeftButtonUp += delegate { onClick(); };
            return b;
        }

        private void LoadManifestAndInspect()
        {
            _contentHost.Children.Clear();
            _contentHost.Children.Add(new TextBlock { Text = Loc.T("Проверка манифеста и папки установки...", "Checking manifest and installation folder..."), Foreground = new SolidColorBrush(Color.FromRgb(166, 165, 184)), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 90, 0, 0) });
            Thread t = new Thread(delegate ()
            {
                try { _manifest = UpdaterCore.FetchOnlineManifest(AppInfo.ManifestUrl); }
                catch { _manifest = LoadEmbeddedManifest(); }
                _report = UpdaterCore.InspectDirectory(_installDir, _manifest);
                Dispatcher.BeginInvoke(new Action(delegate () { RenderCurrentStep(); }));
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

        private void RenderRevisionStep()
        {
            _contentHost.Children.Add(new TextBlock { Text = Loc.T("Готово к установке v" + (_manifest != null ? _manifest.version : AppInfo.Version), "Ready to install v" + (_manifest != null ? _manifest.version : AppInfo.Version)), FontSize = 18, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 8) });
            _contentHost.Children.Add(new TextBlock { Text = Loc.T("Папка: ", "Folder: ") + _installDir, FontSize = 11.5, Foreground = new SolidColorBrush(Color.FromRgb(166, 165, 184)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14) });

            Border box = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromRgb(56, 53, 72)), Background = new SolidColorBrush(Color.FromRgb(30, 29, 40)), Padding = new Thickness(16), Margin = new Thickness(0, 0, 0, 18) };
            StackPanel stats = new StackPanel();
            if (_report != null)
            {
                stats.Children.Add(new TextBlock { Text = Loc.T("• К установке/обновлению: ", "• To install/update: ") + _report.DownloadCount, Foreground = new SolidColorBrush(Color.FromRgb(255, 59, 115)), FontSize = 12.6, Margin = new Thickness(0, 0, 0, 6) });
                stats.Children.Add(new TextBlock { Text = Loc.T("• Уже актуальны (SHA-256): ", "• Already up to date (SHA-256): ") + _report.UpToDateCount, Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153)), FontSize = 12.6, Margin = new Thickness(0, 0, 0, 6) });
                stats.Children.Add(new TextBlock { Text = Loc.T("• Старые артефакты к очистке: ", "• Obsolete artifacts to clean: ") + _report.ObsoleteCount, Foreground = new SolidColorBrush(Color.FromRgb(251, 191, 36)), FontSize = 12.6, Margin = new Thickness(0, 0, 0, 6) });
                stats.Children.Add(new TextBlock { Text = Loc.T("• Защищённые личные файлы: ", "• Protected personal files: ") + _report.ProtectedCount, Foreground = new SolidColorBrush(Color.FromRgb(166, 165, 184)), FontSize = 12.6 });
            }
            box.Child = stats;
            _contentHost.Children.Add(box);

            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button back = new Button { Content = Loc.T("← Назад", "← Back"), Height = 34, Padding = new Thickness(14, 0, 14, 0), Margin = new Thickness(0, 0, 10, 0), Foreground = new SolidColorBrush(Color.FromRgb(180, 178, 196)), Background = Brushes.Transparent, BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromRgb(70, 66, 90)), Cursor = Cursors.Hand };
            back.Click += delegate { _step = 0; RenderCurrentStep(); };
            row.Children.Add(back);

            Button go = MakeSetupAccentBtn(Loc.T("Установить и запустить", "Install & Launch"), delegate { _step = 2; RunInstall(); });
            row.Children.Add(go);
            _contentHost.Children.Add(row);
        }

        private ProgressBar _pb;
        private TextBlock _progMsg;

        private void RenderProgressStep()
        {
            _contentHost.Children.Add(new TextBlock { Text = Loc.T("Установка PulseDrop...", "Installing PulseDrop..."), FontSize = 18, FontWeight = FontWeights.Bold, Foreground = Brushes.White, Margin = new Thickness(0, 40, 0, 18) });
            _pb = new ProgressBar { Height = 10, Minimum = 0, Maximum = 100, Value = 10, Foreground = new SolidColorBrush(Color.FromRgb(255, 59, 115)), Background = new SolidColorBrush(Color.FromRgb(42, 40, 54)), BorderThickness = new Thickness(0), Margin = new Thickness(0, 0, 0, 12) };
            _progMsg = new TextBlock { FontSize = 12.2, Foreground = new SolidColorBrush(Color.FromRgb(166, 165, 184)), Text = Loc.T("Подготовка...", "Preparing...") };
            _contentHost.Children.Add(_pb);
            _contentHost.Children.Add(_progMsg);
        }

        private void RunInstall()
        {
            RenderCurrentStep();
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
                            Dispatcher.BeginInvoke(new Action(delegate () { _progMsg.Text = item.Name; _pb.Value = 45; }));
                            string tmp = item.FullPath + ".part";

                            // Try embedded copy first if offline, else download via HTTPS
                            if (!TryDownloadFile(item.DownloadUrl, tmp))
                                TryExtractEmbedded(item.Name, tmp);

                            UpdaterCore.VerifyAndInstallFile(tmp, item.FullPath, item.ExpectedSha256);
                        }
                        UpdaterCore.SafeDeleteObsolete(_report);
                    }

                    // Persist selected language into settings.json
                    AppSettings s = Storage.LoadSettings();
                    s.Lang = Loc.Current;
                    Storage.SaveSettings(s);

                    string exePath = Path.Combine(_installDir, "PulseDrop.exe");
                    Dispatcher.BeginInvoke(new Action(delegate ()
                    {
                        _pb.Value = 100;
                        _progMsg.Text = Loc.T("Готово! Запускаю PulseDrop...", "Done! Launching PulseDrop...");
                        if (File.Exists(exePath))
                            Process.Start(new ProcessStartInfo(exePath, "--lang " + Loc.Current) { UseShellExecute = true });
                        Close();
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

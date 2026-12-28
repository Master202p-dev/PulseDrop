using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace PulseDrop
{
    public partial class MainWindow : Window
    {
        private AppSettings _settings;
        private YtDlpService _service;
        private List<DownloadTask> _tasks;
        private List<FeedItem> _feeds;
        private List<LogEntry> _logs;
        private ThemePalette _theme;

        private string _activeView = "grid";
        private string _filterStatus = "all";
        private string _filterText = "";
        private bool _draftSubtitles;
        private bool _draftPlaylist;
        private bool _draftSaveThumb;
        private bool _draftEmbedThumb = true;
        private bool _draftEmbedMeta = true;
        private bool _draftSponsorBlock;
        private string _draftQuality = "1080p";
        private string _draftContainer = "mp4";
        private string _draftAudioLang = "auto";
        private string _draftCookies = "none";
        private string _draftTrimStart = "";
        private string _draftTrimEnd = "";

        private bool _drawerOpen;
        private bool _bannerVisible;
        private bool _bannerDismissed;
        private int _activeStepIndex;
        private DispatcherTimer _spotlightTimer;
        private DispatcherTimer _bannerTimer;

        // Core structural containers
        private Grid _rootOverlayHost;
        private Border _shellBorder;
        private Canvas _ambientCanvas;
        private Border _topbar;
        private Border _urlSectionBorder;
        private Border _urlBarBorder;
        private TextBox _urlInput;
        private TextBlock _urlPlaceholder;
        private Button _downloadBtn;
        private Button _qualityBtn;
        private Border _toolbarBorder;
        private Border _folderPillBtn;
        private TextBlock _folderPathText;
        private Border _folderPresetBtn;
        private Border _filterBar;
        private TextBox _filterInput;
        private Grid _viewContainer;
        private ScrollViewer _gridScroll;
        private StackPanel _emptyStatePanel;
        private WrapPanel _downloadsGridPanel;
        private ScrollViewer _listScroll;
        private StackPanel _downloadsListPanel;
        private Grid _feedsView;
        private TextBox _feedUrlInput;
        private StackPanel _feedsListPanel;
        private Grid _consoleView;
        private ScrollViewer _consoleScroll;
        private StackPanel _consolePanel;
        private StackPanel _chipsPanel;

        // View tabs
        private Border _tabGrid;
        private Border _tabList;
        private Border _tabFeeds;
        private Border _tabConsole;

        // Inline tool buttons
        private Border _btnTrim;
        private Border _btnPreview;
        private Border _btnMore;
        private Border _btnSubs;
        private Border _btnPlaylist;
        private Border _btnThumb;
        private Border _btnFilter;

        // Topbar & statusbar widgets
        private TextBlock _lblMenuFile;
        private TextBlock _lblMenuDownloads;
        private TextBlock _lblMenuTools;
        private TextBlock _lblMenuGuide;
        private StackPanel _glassControlsPanel;
        private Button _winBtnMin;
        private Button _winBtnMax;
        private Button _winBtnClose;
        private Border _statusCheckDot;
        private TextBlock _statusCheckGlyph;
        private Button _themeDarkBtn;
        private Button _themeLightBtn;
        private Button _gearBtn;
        public bool SuppressFunnel { get; set; }
        public bool SuppressConsentPrompt { get; set; }
        public string UpdatedFromVersion { get; set; }
        private bool _skipEntranceAnim;
        private FunnelWindowAnimator _funnel;
        private Button _updateStatusBtn;
        private TextBlock _updateStatusText;
        private bool _updateBusy;
        private volatile bool _updateCancelRequested;
        private System.Net.HttpWebRequest _activeUpdateReq;
        private DispatcherTimer _updateResetTimer;
        private TextBlock _statActive;
        private TextBlock _statDone;
        private TextBlock _statErr;
        private TextBlock _statusYtDlpText;
        private Border _ffmpegBadge;
        private TextBlock _ffmpegBadgeText;
        private TextBlock _heroCtaText;
        private TextBlock _heroVerText;
        private TextBlock _heroChangelogText;

        // Instruction banner, drawer & spotlight ring
        private Border _instructionBanner;
        private TranslateTransform _bannerSlide;
        private TextBlock _bannerTitle;
        private TextBlock _bannerSub;
        private Border _drawerBackdrop;
        private Border _guideDrawer;
        private TranslateTransform _drawerSlide;
        private TextBlock _drawerKicker;
        private TextBlock _drawerTitle;
        private TextBlock _drawerIntro;
        private StackPanel _stepsPanel;
        private StackPanel _faqPanel;
        private GlassUi.GlassSwitchControl _chkShowPopupStartup;
        private GlassUi.GlassSwitchControl _consoleAutoScrollSwitch;
        private Border _spotlightRing;
        private Border _modalOverlay;
        private Border _modalCard;
        private StackPanel _toastStack;
        private Popup _activePopup;
        private List<Border> _stepBorders = new List<Border>();
        private List<TextBlock> _stepBodies = new List<TextBlock>();
        private List<FrameworkElement> _stepActionPanels = new List<FrameworkElement>();
        private List<FrameworkElement> _stepTargets = new List<FrameworkElement>();

        public MainWindow()
        {
            _settings = Storage.LoadSettings();
            if (SuppressConsentPrompt) _settings.TelemetryPromptShown = true;
            Loc.InitLanguage(_settings.Lang);
            TelemetryClient.Init(AppInfo.Name, AppInfo.Version, TelemetryClient.DefaultEndpointUrl, _settings.TelemetryEnabled, _settings.InstallId, _settings.Lang);
            TelemetryClient.SetContextProvider(CollectTelemetryContext);
            _theme = _settings.Theme == "light" ? ThemePalette.Light() : ThemePalette.Dark();
            _tasks = Storage.LoadHistory();
            _feeds = Storage.LoadFeeds();
            _logs = new List<LogEntry>();

            SyncDraftFromSettings();

            _service = new YtDlpService(_settings);
            _service.TaskUpdated += OnTaskUpdated;
            _service.LogAdded += OnLogAdded;
            _service.ToolsUpdated += OnToolsUpdated;

            Title = AppInfo.Name;
            Width = 1280;
            Height = 780;
            MinWidth = 980;
            MinHeight = 640;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.CanResize;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            Background = new SolidColorBrush(_theme.BgCanvas);
            DwmHelper.ApplyChrome(this, 12, 6);

            TryLoadWindowIcon();
            BuildShell();
            _funnel = new FunnelWindowAnimator(this, _shellBorder);
            ApplyThemeVisuals();
            UpdateLocalizedTexts();
            RenderTasks();
            RenderFeeds();

            SourceInitialized += delegate { DwmHelper.ApplyNativeRoundedCorners(this, _theme.IsDark); };
            Activated += delegate { UpdateWindowControlsActive(true); };
            Deactivated += delegate { UpdateWindowControlsActive(false); };
            StateChanged += OnWindowStateChanged;
            Loaded += OnMainLoaded;
            Closing += OnMainClosing;
            KeyDown += OnMainKeyDown;
            SizeChanged += delegate { RepositionSpotlight(); };
            Loc.LanguageChanged += OnLanguageChanged;
        }

        private void TryLoadWindowIcon()
        {
            try
            {
                string icoPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"build\icon.ico");
                if (!File.Exists(icoPath))
                    icoPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "icon.ico");
                if (File.Exists(icoPath))
                {
                    Icon = BitmapFrame.Create(new Uri(icoPath, UriKind.Absolute));
                }
            }
            catch { }
        }

        private ImageSource LoadBrandImage()
        {
            try
            {
                string png = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"docs\assets\icon.png");
                if (File.Exists(png))
                {
                    BitmapImage bi = new BitmapImage();
                    bi.BeginInit();
                    bi.UriSource = new Uri(png, UriKind.Absolute);
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.EndInit();
                    return bi;
                }
                using (Stream st = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("icon.png"))
                {
                    if (st != null)
                    {
                        BitmapImage bi = new BitmapImage();
                        bi.BeginInit();
                        bi.StreamSource = st;
                        bi.CacheOption = BitmapCacheOption.OnLoad;
                        bi.EndInit();
                        return bi;
                    }
                }
                string ico = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"build\icon.ico");
                if (!File.Exists(ico))
                    ico = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "icon.ico");
                if (File.Exists(ico))
                    return BitmapFrame.Create(new Uri(ico, UriKind.Absolute));
            }
            catch { }
            return null;
        }

        private void SyncDraftFromSettings()
        {
            _draftQuality = _settings.Quality ?? "1080p";
            _draftContainer = _settings.Container ?? "mp4";
            _draftAudioLang = string.IsNullOrEmpty(_settings.AudioLang) ? "auto" : _settings.AudioLang;
            _draftSubtitles = _settings.Subtitles;
            _draftPlaylist = _settings.PlaylistMode;
            _draftSaveThumb = _settings.SaveThumbnail;
            _draftEmbedThumb = _settings.EmbedThumbnail;
            _draftEmbedMeta = _settings.EmbedMetadata;
            _draftSponsorBlock = _settings.SponsorBlockRemove;
            _draftCookies = _settings.CookiesBrowser ?? "none";
        }

        private void OnMainLoaded(object sender, RoutedEventArgs e)
        {
            if (_funnel != null)
            {
                _funnel.SuppressAnimations = SuppressFunnel || _skipEntranceAnim;
                _funnel.PlayOpen(380);
            }
            StartAmbientOrbAnimations();

            if (!string.IsNullOrEmpty(UpdatedFromVersion))
            {
                ShowToast(Loc.T("PulseDrop обновлён до v" + AppInfo.Version + "!", "PulseDrop updated to v" + AppInfo.Version + "!"), "success");
            }

            Thread t = new Thread(delegate ()
            {
                ToolStatus st = _service.RefreshTools();
                if (_settings.TelemetryEnabled)
                    TelemetryClient.TrackEventAsync("start", "app_start", null, 0, true, CollectTelemetryContextWithTools(st));
            });
            t.IsBackground = true;
            t.Start();

            if (!_settings.TelemetryPromptShown && !SuppressConsentPrompt && !_skipEntranceAnim)
            {
                Dispatcher.BeginInvoke(new Action(delegate ()
                {
                    if (!_settings.TelemetryPromptShown && !SuppressConsentPrompt)
                        ShowTelemetryConsentModal();
                }), DispatcherPriority.ApplicationIdle);
            }

            if (_settings.ShowInstructionPopup && !_bannerDismissed)
            {
                _bannerTimer = new DispatcherTimer();
                _bannerTimer.Interval = TimeSpan.FromMilliseconds(600);
                _bannerTimer.Tick += delegate
                {
                    _bannerTimer.Stop();
                    if (!_drawerOpen && !_bannerDismissed)
                        ShowInstructionBanner();
                };
                _bannerTimer.Start();
            }
        }

        private void OnMainClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            CancelActiveUpdateRequest();
            TelemetryClient.SaveSessionSummaryOnExit();
            if (_service != null) _service.StopAll();
            Storage.SaveHistory(_tasks);
            Storage.SaveSettings(_settings);
            if (_funnel != null && !_funnel.IsClosing && !SuppressFunnel && !_skipEntranceAnim && !GlassUi.ReduceMotion && IsVisible)
            {
                e.Cancel = true;
                _funnel.SuppressAnimations = false;
                _funnel.AnimateClose(null);
            }
        }

        private void OnLanguageChanged()
        {
            Dispatcher.BeginInvoke(new Action(delegate ()
            {
                UpdateLocalizedTexts();
                RenderDraftChips();
                RenderTasks();
                RenderFeeds();
                RebuildGuideDrawerSteps();
                UpdateToolsBadge(_service.Tools);
            }));
        }

        private void OnWindowStateChanged(object sender, EventArgs e)
        {
            if (_shellBorder == null) return;
            if (WindowState == WindowState.Minimized)
            {
                StopAmbientOrbAnimations();
                return;
            }
            StartAmbientOrbAnimations();
            if (WindowState == WindowState.Maximized)
            {
                _shellBorder.Margin = new Thickness(7);
                _shellBorder.CornerRadius = new CornerRadius(0);
                _shellBorder.BorderThickness = new Thickness(0);
            }
            else
            {
                _shellBorder.Margin = new Thickness(0);
                _shellBorder.CornerRadius = new CornerRadius(0);
                _shellBorder.BorderThickness = new Thickness(1);
            }
        }

        private void BuildShell()
        {
            _shellBorder = new Border();
            _shellBorder.CornerRadius = new CornerRadius(0);
            _shellBorder.BorderThickness = new Thickness(1);
            _shellBorder.ClipToBounds = true;

            _rootOverlayHost = new Grid();
            _rootOverlayHost.ClipToBounds = true;

            // 1. Ambient animated radial glow canvas
            _ambientCanvas = new Canvas();
            _ambientCanvas.IsHitTestVisible = false;
            BuildAmbientOrbs();
            _rootOverlayHost.Children.Add(_ambientCanvas);

            // 2. Main vertical layout
            DockPanel mainDock = new DockPanel();
            mainDock.LastChildFill = true;

            _topbar = BuildTopBar();
            DockPanel.SetDock(_topbar, Dock.Top);
            mainDock.Children.Add(_topbar);

            _urlSectionBorder = BuildUrlSection();
            DockPanel.SetDock(_urlSectionBorder, Dock.Top);
            mainDock.Children.Add(_urlSectionBorder);

            _toolbarBorder = BuildToolbar();
            DockPanel.SetDock(_toolbarBorder, Dock.Top);
            mainDock.Children.Add(_toolbarBorder);

            _filterBar = BuildFilterBar();
            DockPanel.SetDock(_filterBar, Dock.Top);
            mainDock.Children.Add(_filterBar);

            Border statusBar = BuildStatusBar();
            DockPanel.SetDock(statusBar, Dock.Bottom);
            mainDock.Children.Add(statusBar);

            _viewContainer = BuildWorkspaceViews();
            mainDock.Children.Add(_viewContainer);

            _rootOverlayHost.Children.Add(mainDock);

            // 4. Auto-peeking clickable instruction banner (edge tab & status pill removed to reduce duplicate entries)
            _instructionBanner = BuildInstructionBanner();
            _rootOverlayHost.Children.Add(_instructionBanner);

            // 5. Drawer backdrop & slide-out interactive Guide Drawer
            _drawerBackdrop = new Border();
            _drawerBackdrop.Background = new SolidColorBrush(Color.FromArgb(62, 6, 6, 12));
            _drawerBackdrop.Visibility = Visibility.Collapsed;
            _drawerBackdrop.Opacity = 0;
            _drawerBackdrop.MouseLeftButtonDown += delegate { CloseGuideDrawer(); };
            _rootOverlayHost.Children.Add(_drawerBackdrop);

            _guideDrawer = BuildGuideDrawer();
            _rootOverlayHost.Children.Add(_guideDrawer);

            // 6. Floating animated Spotlight Ring
            _spotlightRing = new Border();
            _spotlightRing.HorizontalAlignment = HorizontalAlignment.Left;
            _spotlightRing.VerticalAlignment = VerticalAlignment.Top;
            _spotlightRing.IsHitTestVisible = false;
            _spotlightRing.Visibility = Visibility.Collapsed;
            _spotlightRing.CornerRadius = new CornerRadius(11);
            _spotlightRing.BorderThickness = new Thickness(2.5);
            _spotlightRing.BorderBrush = new SolidColorBrush(Color.FromRgb(255, 59, 115));
            _spotlightRing.Background = new SolidColorBrush(Color.FromArgb(30, 255, 59, 115));
            _rootOverlayHost.Children.Add(_spotlightRing);

            // 7. Modal overlay
            _modalOverlay = new Border();
            _modalOverlay.Background = new SolidColorBrush(Color.FromArgb(165, 6, 6, 12));
            _modalOverlay.Visibility = Visibility.Collapsed;
            _modalOverlay.MouseLeftButtonDown += delegate (object s, MouseButtonEventArgs e)
            {
                if (e.OriginalSource == _modalOverlay) CloseModal();
            };
            _modalCard = new Border();
            _modalCard.HorizontalAlignment = HorizontalAlignment.Center;
            _modalCard.VerticalAlignment = VerticalAlignment.Center;
            _modalCard.CornerRadius = new CornerRadius(18);
            _modalCard.BorderThickness = new Thickness(1);
            _modalCard.MaxWidth = 720;
            _modalCard.MinWidth = 420;
            _modalCard.MaxHeight = 760;
            _modalOverlay.Child = _modalCard;
            _rootOverlayHost.Children.Add(_modalOverlay);

            // 8. Floating HUD Toast Stack
            _toastStack = new StackPanel();
            _toastStack.HorizontalAlignment = HorizontalAlignment.Right;
            _toastStack.VerticalAlignment = VerticalAlignment.Top;
            _toastStack.Margin = new Thickness(0, 48, 22, 0);
            _toastStack.IsHitTestVisible = false;
            _rootOverlayHost.Children.Add(_toastStack);

            _shellBorder.Child = _rootOverlayHost;
            ApplySleekScrollbarStyle();
            Content = _shellBorder;
        }

        private Ellipse _orbPink;
        private Ellipse _orbViolet;
        private Ellipse _orbBlue;

        private void BuildAmbientOrbs()
        {
            _orbPink = new Ellipse { Width = 520, Height = 520, IsHitTestVisible = false };
            RadialGradientBrush r1 = new RadialGradientBrush();
            r1.GradientStops.Add(new GradientStop(Color.FromArgb(44, 255, 45, 106), 0.0));
            r1.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 45, 106), 1.0));
            _orbPink.Fill = r1;
            Canvas.SetLeft(_orbPink, 380);
            Canvas.SetTop(_orbPink, 170);
            _ambientCanvas.Children.Add(_orbPink);

            _orbViolet = new Ellipse { Width = 440, Height = 440, IsHitTestVisible = false };
            RadialGradientBrush r2 = new RadialGradientBrush();
            r2.GradientStops.Add(new GradientStop(Color.FromArgb(30, 191, 90, 242), 0.0));
            r2.GradientStops.Add(new GradientStop(Color.FromArgb(0, 191, 90, 242), 1.0));
            _orbViolet.Fill = r2;
            Canvas.SetLeft(_orbViolet, -110);
            Canvas.SetTop(_orbViolet, 260);
            _ambientCanvas.Children.Add(_orbViolet);

            _orbBlue = new Ellipse { Width = 400, Height = 400, IsHitTestVisible = false };
            RadialGradientBrush r3 = new RadialGradientBrush();
            r3.GradientStops.Add(new GradientStop(Color.FromArgb(24, 10, 132, 255), 0.0));
            r3.GradientStops.Add(new GradientStop(Color.FromArgb(0, 10, 132, 255), 1.0));
            _orbBlue.Fill = r3;
            Canvas.SetLeft(_orbBlue, 900);
            Canvas.SetTop(_orbBlue, -120);
            _ambientCanvas.Children.Add(_orbBlue);
        }

        private bool _orbsRunning;

        private void StartAmbientOrbAnimations()
        {
            if (_orbsRunning || GlassUi.ReduceMotion || _orbPink == null) return;
            _orbsRunning = true;
            TranslateTransform t1 = new TranslateTransform();
            _orbPink.RenderTransform = t1;
            DoubleAnimation ax1 = new DoubleAnimation(-35, 35, TimeSpan.FromSeconds(11)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() };
            DoubleAnimation ay1 = new DoubleAnimation(-24, 24, TimeSpan.FromSeconds(9)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() };
            t1.BeginAnimation(TranslateTransform.XProperty, ax1);
            t1.BeginAnimation(TranslateTransform.YProperty, ay1);

            TranslateTransform t2 = new TranslateTransform();
            _orbViolet.RenderTransform = t2;
            DoubleAnimation ay2 = new DoubleAnimation(22, -28, TimeSpan.FromSeconds(12)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() };
            t2.BeginAnimation(TranslateTransform.YProperty, ay2);

            TranslateTransform t3 = new TranslateTransform();
            _orbBlue.RenderTransform = t3;
            DoubleAnimation ax3 = new DoubleAnimation(26, -30, TimeSpan.FromSeconds(13)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() };
            t3.BeginAnimation(TranslateTransform.XProperty, ax3);
        }

        private void StopAmbientOrbAnimations()
        {
            if (!_orbsRunning) return;
            _orbsRunning = false;
            if (_orbPink != null && _orbPink.RenderTransform is TranslateTransform)
            {
                ((TranslateTransform)_orbPink.RenderTransform).BeginAnimation(TranslateTransform.XProperty, null);
                ((TranslateTransform)_orbPink.RenderTransform).BeginAnimation(TranslateTransform.YProperty, null);
            }
            if (_orbViolet != null && _orbViolet.RenderTransform is TranslateTransform)
                ((TranslateTransform)_orbViolet.RenderTransform).BeginAnimation(TranslateTransform.YProperty, null);
            if (_orbBlue != null && _orbBlue.RenderTransform is TranslateTransform)
                ((TranslateTransform)_orbBlue.RenderTransform).BeginAnimation(TranslateTransform.XProperty, null);
        }

        private Border BuildTopBar()
        {
            Border bar = new Border();
            bar.Height = 46;
            bar.Padding = new Thickness(14, 0, 12, 0);
            bar.BorderThickness = new Thickness(0, 0, 0, 1);

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Left: Brand icon + wordmark + clean menu items (NO cramped dots on left!)
            StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            StackPanel brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0), Cursor = Cursors.Hand };
            ImageSource brandSrc = LoadBrandImage();
            if (brandSrc != null)
            {
                Image img = new Image { Source = brandSrc, Width = 22, Height = 22, Margin = new Thickness(0, 0, 7, 0) };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                brand.Children.Add(img);
            }
            TextBlock brandName = new TextBlock { Text = AppInfo.Name, FontWeight = FontWeights.SemiBold, FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center };
            brandName.Tag = "text";
            brand.Children.Add(brandName);
            brand.MouseLeftButtonUp += delegate { ShowChangelogModal(); };
            left.Children.Add(brand);

            left.Children.Add(BuildMenuTrigger(out _lblMenuFile, false, delegate (Border anchor) { ShowFileMenu(anchor); }));
            left.Children.Add(BuildMenuTrigger(out _lblMenuDownloads, false, delegate (Border anchor) { ShowDownloadsMenu(anchor); }));
            left.Children.Add(BuildMenuTrigger(out _lblMenuTools, false, delegate (Border anchor) { ShowToolsMenu(anchor); }));
            left.Children.Add(BuildMenuTrigger(out _lblMenuGuide, true, delegate { OpenGuideDrawer(); }));

            Grid.SetColumn(left, 0);
            g.Children.Add(left);

            // Center spacer + 1:1 native DragMove across entire empty header bar
            Border drag = new Border { Background = Brushes.Transparent };
            Grid.SetColumn(drag, 1);
            g.Children.Add(drag);
            FunnelWindowAnimator.AttachNativeDrag(this, bar, ToggleMaximize);

            // Right: Tools status dot + theme toggles + settings gear + divider + Glass Circles (28x28 px)
            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _statusCheckDot = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(14),
                Margin = new Thickness(0, 0, 4, 0),
                Cursor = Cursors.Hand,
                Background = new SolidColorBrush(Color.FromArgb(30, 48, 209, 88))
            };
            _statusCheckGlyph = new TextBlock
            {
                Text = "✓",
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = new SolidColorBrush(_theme.Success)
            };
            _statusCheckDot.Child = _statusCheckGlyph;
            _statusCheckDot.MouseLeftButtonUp += delegate { ShowToolsInstallerModal(false); };
            right.Children.Add(_statusCheckDot);

            _themeDarkBtn = GlassUi.MakeGlassIconButton("☾", 28, 9, _theme, Loc.T("Тёмная тема", "Dark theme"), delegate { SetTheme("dark"); });
            _themeLightBtn = GlassUi.MakeGlassIconButton("☀", 28, 9, _theme, Loc.T("Светлая тема", "Light theme"), delegate { SetTheme("light"); });
            _gearBtn = GlassUi.MakeGlassIconButton("⚙", 28, 9, _theme, Loc.T("Настройки и язык (Ctrl+,)", "Settings & Language (Ctrl+,)"), delegate { ShowSettingsModal(); });
            right.Children.Add(_themeDarkBtn);
            right.Children.Add(_themeLightBtn);
            right.Children.Add(_gearBtn);

            Border sep = new Border { Width = 1, Height = 16, Background = new SolidColorBrush(_theme.IsDark ? Color.FromArgb(36, 255, 255, 255) : Color.FromArgb(26, 0, 0, 0)), Margin = new Thickness(12, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
            right.Children.Add(sep);

            _glassControlsPanel = BuildGlassWindowControls();
            right.Children.Add(_glassControlsPanel);

            Grid.SetColumn(right, 2);
            g.Children.Add(right);

            bar.Child = g;
            return bar;
        }

        private StackPanel BuildGlassWindowControls()
        {
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _winBtnMin = GlassUi.MakeGlassCircleWindowBtn(GlassWinBtnKind.Minimize, _theme.IsDark, MinimizeSmoothly);
            _winBtnMax = GlassUi.MakeGlassCircleWindowBtn(GlassWinBtnKind.Maximize, _theme.IsDark, ToggleMaximize);
            _winBtnClose = GlassUi.MakeGlassCircleWindowBtn(GlassWinBtnKind.Close, _theme.IsDark, Close);
            sp.Children.Add(_winBtnMin);
            sp.Children.Add(_winBtnMax);
            sp.Children.Add(_winBtnClose);
            return sp;
        }

        private void MinimizeSmoothly()
        {
            if (_funnel != null) _funnel.AnimateMinimize(380);
            else WindowState = WindowState.Minimized;
        }

        private static void AttachMiniTactile(FrameworkElement el, double pressScale, double restScale)
        {
            el.MouseLeftButtonDown += delegate
            {
                ScaleTransform sc = el.RenderTransform as ScaleTransform;
                if (sc == null) return;
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, GlassUi.MakeEase(null, pressScale, 75));
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, GlassUi.MakeEase(null, pressScale, 75));
            };
            el.MouseLeftButtonUp += delegate
            {
                ScaleTransform sc = el.RenderTransform as ScaleTransform;
                if (sc == null) return;
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, GlassUi.MakeSpring(null, restScale, 280, 0.35));
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, GlassUi.MakeSpring(null, restScale, 280, 0.35));
            };
            el.MouseLeave += delegate
            {
                ScaleTransform sc = el.RenderTransform as ScaleTransform;
                if (sc == null) return;
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, GlassUi.MakeEase(null, restScale, 180));
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, GlassUi.MakeEase(null, restScale, 180));
            };
        }

        private void UpdateWindowControlsActive(bool active)
        {
            if (_glassControlsPanel == null) return;
            _glassControlsPanel.BeginAnimation(OpacityProperty, GlassUi.MakeEase(null, active ? 1.0 : 0.45, 150));
        }

        private void SwitchLanguage(string lang)
        {
            _settings.Lang = lang;
            Storage.SaveSettings(_settings);
            Loc.SetLanguage(lang);
            TelemetryClient.SetLanguage(lang);
            TelemetryClient.RecordAction("switch_lang", true, 0, lang);
            ApplyThemeVisuals();
        }

        private void SetTheme(string mode)
        {
            _settings.Theme = mode == "light" ? "light" : "dark";
            _theme = _settings.Theme == "light" ? ThemePalette.Light() : ThemePalette.Dark();
            Storage.SaveSettings(_settings);
            Background = new SolidColorBrush(_theme.BgCanvas);
            DwmHelper.ApplyNativeRoundedCorners(this, _theme.IsDark);
            ApplyThemeVisuals();
            RenderTasks();
            RenderFeeds();
            RenderLogs();
            RebuildGuideDrawerSteps();
        }

        private Border BuildMenuTrigger(out TextBlock label, bool accent, Action<Border> onClick)
        {
            Border b = new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(9, 4, 9, 4),
                Margin = new Thickness(1, 0, 1, 0),
                Cursor = Cursors.Hand,
                Background = Brushes.Transparent,
                Tag = accent ? "menuAccent" : "menuNormal"
            };
            label = new TextBlock { FontSize = 12.3, FontWeight = accent ? FontWeights.SemiBold : FontWeights.Normal };
            b.Child = label;
            b.MouseEnter += delegate
            {
                b.Background = accent
                    ? new SolidColorBrush(Color.FromArgb(40, 255, 59, 115))
                    : new SolidColorBrush(Color.FromArgb(26, 255, 255, 255));
            };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            b.MouseLeftButtonUp += delegate { onClick(b); };
            return b;
        }

        private Border BuildIconPill(string glyph, Action onClick)
        {
            Border b = new Border
            {
                Width = 28,
                Height = 26,
                CornerRadius = new CornerRadius(7),
                Margin = new Thickness(1, 0, 1, 0),
                Cursor = Cursors.Hand,
                Background = Brushes.Transparent
            };
            TextBlock tb = new TextBlock
            {
                Text = glyph,
                FontSize = 13,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            tb.Tag = "mutedText";
            b.Child = tb;
            b.MouseEnter += delegate { b.Background = new SolidColorBrush(Color.FromArgb(28, 255, 255, 255)); };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            b.MouseLeftButtonUp += delegate { onClick(); };
            return b;
        }

        private Border BuildUrlSection()
        {
            Border sec = new Border();
            sec.Padding = new Thickness(46, 16, 46, 8);

            StackPanel outer = new StackPanel();
            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _urlBarBorder = new Border
            {
                Height = 48,
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1.3),
                Padding = new Thickness(6, 0, 8, 0)
            };

            Grid barGrid = new Grid();
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border pasteBtn = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(8), Cursor = Cursors.Hand, Background = Brushes.Transparent };
            TextBlock pasteGlyph = new TextBlock { Text = "✂", FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            pasteGlyph.Tag = "dimText";
            pasteBtn.Child = pasteGlyph;
            pasteBtn.MouseEnter += delegate { pasteBtn.Background = new SolidColorBrush(Color.FromArgb(30, 255, 59, 115)); };
            pasteBtn.MouseLeave += delegate { pasteBtn.Background = Brushes.Transparent; };
            pasteBtn.MouseLeftButtonUp += delegate { PasteFromClipboard(); };
            Grid.SetColumn(pasteBtn, 0);
            barGrid.Children.Add(pasteBtn);

            Grid inputHost = new Grid { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 8, 0) };
            _urlPlaceholder = new TextBlock { FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            _urlInput = new TextBox
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontSize = 13.5,
                VerticalContentAlignment = VerticalAlignment.Center,
                CaretBrush = new SolidColorBrush(Color.FromRgb(255, 59, 115))
            };
            _urlInput.TextChanged += delegate
            {
                _urlPlaceholder.Visibility = string.IsNullOrEmpty(_urlInput.Text) ? Visibility.Visible : Visibility.Collapsed;
            };
            _urlInput.GotFocus += delegate
            {
                _urlBarBorder.BorderBrush = new SolidColorBrush(_theme.AccentBright);
            };
            _urlInput.LostFocus += delegate
            {
                _urlBarBorder.BorderBrush = new SolidColorBrush(_theme.BorderStrong);
            };
            _urlInput.KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    SubmitUrlInput();
                }
            };
            inputHost.Children.Add(_urlPlaceholder);
            inputHost.Children.Add(_urlInput);
            Grid.SetColumn(inputHost, 1);
            barGrid.Children.Add(inputHost);

            // Inline tool icons
            StackPanel tools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _btnTrim = MakeInlineToolBtn("⊞", delegate { ShowTrimPopover(_btnTrim); });
            _btnPreview = MakeInlineToolBtn("⌕", delegate { ShowPreviewModal(_urlInput.Text); });
            _btnMore = MakeInlineToolBtn("⋯", delegate { ShowMoreOptionsPopover(_btnMore); });
            _btnSubs = MakeInlineToolBtn("CC", delegate { _draftSubtitles = !_draftSubtitles; RefreshInlineToolStates(); RenderDraftChips(); });
            _btnPlaylist = MakeInlineToolBtn("☰", delegate { _draftPlaylist = !_draftPlaylist; RefreshInlineToolStates(); RenderDraftChips(); });
            _btnThumb = MakeInlineToolBtn("▣", delegate { _draftSaveThumb = !_draftSaveThumb; RefreshInlineToolStates(); RenderDraftChips(); });

            tools.Children.Add(_btnTrim);
            tools.Children.Add(_btnPreview);
            tools.Children.Add(_btnMore);
            tools.Children.Add(_btnSubs);
            tools.Children.Add(_btnPlaylist);
            tools.Children.Add(_btnThumb);

            _qualityBtn = new Button
            {
                Content = "1080p",
                Height = 32,
                MinWidth = 58,
                Padding = new Thickness(10, 0, 10, 0),
                Margin = new Thickness(6, 0, 0, 0),
                Cursor = Cursors.Hand,
                FontSize = 12.8,
                FontWeight = FontWeights.Bold,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0)
            };
            _qualityBtn.Template = MakeFlatButtonTemplate(8);
            _qualityBtn.Click += delegate { ShowQualityPopover(_qualityBtn); };
            tools.Children.Add(_qualityBtn);

            Grid.SetColumn(tools, 2);
            barGrid.Children.Add(tools);
            _urlBarBorder.Child = barGrid;
            Grid.SetColumn(_urlBarBorder, 0);
            row.Children.Add(_urlBarBorder);

            // Download button with full tactile press/spring animation
            _downloadBtn = new Button
            {
                Width = 48,
                Height = 48,
                Content = "↓",
                FontSize = 20,
                FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand,
                FocusVisualStyle = null,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1, 1)
            };
            _downloadBtn.Template = MakeOutlinedGlowButtonTemplate(12);
            _downloadBtn.MouseEnter += delegate
            {
                ScaleTransform s = (ScaleTransform)_downloadBtn.RenderTransform;
                s.BeginAnimation(ScaleTransform.ScaleXProperty, GlassUi.MakeEase(null, 1.06, 150));
                s.BeginAnimation(ScaleTransform.ScaleYProperty, GlassUi.MakeEase(null, 1.06, 150));
            };
            _downloadBtn.MouseLeave += delegate
            {
                ScaleTransform s = (ScaleTransform)_downloadBtn.RenderTransform;
                s.BeginAnimation(ScaleTransform.ScaleXProperty, GlassUi.MakeEase(null, 1.0, 220));
                s.BeginAnimation(ScaleTransform.ScaleYProperty, GlassUi.MakeEase(null, 1.0, 220));
            };
            _downloadBtn.PreviewMouseLeftButtonDown += delegate
            {
                ScaleTransform s = (ScaleTransform)_downloadBtn.RenderTransform;
                s.BeginAnimation(ScaleTransform.ScaleXProperty, GlassUi.MakeEase(null, 0.92, 75));
                s.BeginAnimation(ScaleTransform.ScaleYProperty, GlassUi.MakeEase(null, 0.92, 75));
            };
            _downloadBtn.PreviewMouseLeftButtonUp += delegate
            {
                ScaleTransform s = (ScaleTransform)_downloadBtn.RenderTransform;
                s.BeginAnimation(ScaleTransform.ScaleXProperty, GlassUi.MakeSpring(null, 1.06, 290, 0.42));
                s.BeginAnimation(ScaleTransform.ScaleYProperty, GlassUi.MakeSpring(null, 1.06, 290, 0.42));
            };
            _downloadBtn.Click += delegate { SubmitUrlInput(); };
            Grid.SetColumn(_downloadBtn, 2);
            row.Children.Add(_downloadBtn);

            outer.Children.Add(row);

            _chipsPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 6, 0, 0) };
            outer.Children.Add(_chipsPanel);

            sec.Child = outer;
            return sec;
        }

        private Border MakeInlineToolBtn(string label, Action onClick)
        {
            bool isCC = label == "CC";
            Border b = new Border
            {
                Width = 31,
                Height = 31,
                CornerRadius = new CornerRadius(7),
                Margin = new Thickness(1, 0, 1, 0),
                Cursor = Cursors.Hand,
                Background = Brushes.Transparent
            };
            TextBlock tb = new TextBlock
            {
                Text = label,
                FontSize = isCC ? 10 : 15,
                FontWeight = isCC ? FontWeights.Bold : FontWeights.Normal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (isCC)
            {
                Border ccFrame = new Border
                {
                    CornerRadius = new CornerRadius(3),
                    BorderThickness = new Thickness(1.4),
                    Padding = new Thickness(3, 0, 3, 0),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                ccFrame.Child = tb;
                b.Child = ccFrame;
            }
            else
            {
                b.Child = tb;
            }
            b.MouseLeftButtonUp += delegate { onClick(); };
            return b;
        }

        private Border BuildToolbar()
        {
            Border bar = new Border();
            bar.Padding = new Thickness(46, 4, 46, 10);
            bar.BorderThickness = new Thickness(0, 0, 0, 1);

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel tabs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _tabGrid = MakeViewTab("⊞", "grid");
            _tabList = MakeViewTab("≡", "list");
            _tabFeeds = MakeViewTab("ツ", "feeds");
            _tabConsole = MakeViewTab(">_", "console");
            // Keep clean RSS dot/wave text symbol
            ((TextBlock)_tabFeeds.Child).Text = "◉";
            tabs.Children.Add(_tabGrid);
            tabs.Children.Add(_tabList);
            tabs.Children.Add(_tabFeeds);
            tabs.Children.Add(_tabConsole);
            Grid.SetColumn(tabs, 0);
            g.Children.Add(tabs);

            // Right: Filter + Enhanced Folder Picker Pill (with Presets Dropdown + Open Explorer)
            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _btnFilter = new Border
            {
                Width = 32,
                Height = 32,
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(0, 0, 10, 0),
                Cursor = Cursors.Hand,
                Background = Brushes.Transparent,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1, 1)
            };
            TextBlock fGlyph = new TextBlock { Text = "⏷", FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _btnFilter.Child = fGlyph;
            AttachMiniTactile(_btnFilter, 0.90, 1.0);
            _btnFilter.MouseEnter += delegate { _btnFilter.Background = new SolidColorBrush(_theme.IsDark ? Color.FromArgb(24, 255, 255, 255) : Color.FromArgb(16, 0, 0, 0)); };
            _btnFilter.MouseLeave += delegate { _btnFilter.Background = Brushes.Transparent; };
            _btnFilter.MouseLeftButtonUp += delegate { ToggleFilterBar(); };
            right.Children.Add(_btnFilter);

            // Composite Folder Picker Pill
            StackPanel folderGroup = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _folderPillBtn = new Border
            {
                Height = 32,
                MaxWidth = 300,
                CornerRadius = new CornerRadius(16, 0, 0, 16),
                BorderThickness = new Thickness(1.4, 1.4, 0, 1.4),
                Padding = new Thickness(12, 0, 10, 0),
                Cursor = Cursors.Hand,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1, 1)
            };
            StackPanel fpContent = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            TextBlock folderGlyph = new TextBlock { Text = "📁", FontSize = 12, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            _folderPathText = new TextBlock { FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 235 };
            fpContent.Children.Add(folderGlyph);
            fpContent.Children.Add(_folderPathText);
            _folderPillBtn.Child = fpContent;
            AttachMiniTactile(_folderPillBtn, 0.96, 1.0);
            _folderPillBtn.MouseEnter += delegate { _folderPillBtn.Background = new SolidColorBrush(Color.FromArgb(36, 255, 59, 115)); };
            _folderPillBtn.MouseLeave += delegate { _folderPillBtn.Background = new SolidColorBrush(Color.FromArgb(18, 255, 59, 115)); };
            _folderPillBtn.MouseLeftButtonUp += delegate { PickDownloadFolder(); };

            _folderPresetBtn = new Border
            {
                Height = 32,
                Width = 28,
                CornerRadius = new CornerRadius(0, 16, 16, 0),
                BorderThickness = new Thickness(1, 1.4, 1.4, 1.4),
                Cursor = Cursors.Hand,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1, 1)
            };
            TextBlock chev = new TextBlock { Text = "▾", FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _folderPresetBtn.Child = chev;
            AttachMiniTactile(_folderPresetBtn, 0.90, 1.0);
            _folderPresetBtn.MouseEnter += delegate { _folderPresetBtn.Background = new SolidColorBrush(Color.FromArgb(46, 255, 59, 115)); };
            _folderPresetBtn.MouseLeave += delegate { _folderPresetBtn.Background = new SolidColorBrush(Color.FromArgb(26, 255, 59, 115)); };
            _folderPresetBtn.MouseLeftButtonUp += delegate { ShowFolderPresetsPopover(_folderPresetBtn); };

            Border openExpBtn = new Border
            {
                Width = 30,
                Height = 30,
                CornerRadius = new CornerRadius(15),
                Margin = new Thickness(6, 0, 0, 0),
                Cursor = Cursors.Hand,
                Background = Brushes.Transparent
            };
            TextBlock expGlyph = new TextBlock { Text = "↗", FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            expGlyph.Tag = "dimText";
            openExpBtn.Child = expGlyph;
            openExpBtn.MouseEnter += delegate { openExpBtn.Background = new SolidColorBrush(Color.FromArgb(30, 255, 59, 115)); };
            openExpBtn.MouseLeave += delegate { openExpBtn.Background = Brushes.Transparent; };
            openExpBtn.MouseLeftButtonUp += delegate { NativeDialogs.OpenFolder(_settings.DownloadDir); };

            folderGroup.Children.Add(_folderPillBtn);
            folderGroup.Children.Add(_folderPresetBtn);
            folderGroup.Children.Add(openExpBtn);
            right.Children.Add(folderGroup);

            Grid.SetColumn(right, 2);
            g.Children.Add(right);

            bar.Child = g;
            return bar;
        }

        private Border MakeViewTab(string glyph, string viewName)
        {
            Border b = new Border
            {
                Width = 32,
                Height = 32,
                CornerRadius = new CornerRadius(9),
                Margin = new Thickness(0, 0, 5, 0),
                Cursor = Cursors.Hand,
                Tag = viewName,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1, 1)
            };
            TextBlock tb = new TextBlock
            {
                Text = glyph,
                FontSize = viewName == "console" ? 11.5 : 15,
                FontWeight = FontWeights.Bold,
                FontFamily = viewName == "console" ? new FontFamily("Consolas") : FontFamily,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            b.Child = tb;
            b.MouseEnter += delegate
            {
                ScaleTransform sc = (ScaleTransform)b.RenderTransform;
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.13, TimeSpan.FromMilliseconds(150)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 } });
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.13, TimeSpan.FromMilliseconds(150)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.35 } });
            };
            b.MouseLeave += delegate
            {
                ScaleTransform sc = (ScaleTransform)b.RenderTransform;
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            };
            b.MouseLeftButtonUp += delegate { SwitchView(viewName); };
            return b;
        }

        private Border BuildFilterBar()
        {
            Border bar = new Border
            {
                Padding = new Thickness(46, 8, 46, 8),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Visibility = Visibility.Collapsed
            };
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _filterInput = GlassUi.MakeGlassTextBox("", _theme, 32);
            _filterInput.Width = 300;
            _filterInput.TextChanged += delegate
            {
                _filterText = _filterInput.Text ?? "";
                RenderTasks();
            };
            sp.Children.Add(_filterInput);
            sp.Children.Add(MakeFilterChip("all", "Все", "All"));
            sp.Children.Add(MakeFilterChip("active", "Активные", "Active"));
            sp.Children.Add(MakeFilterChip("completed", "Готовые", "Done"));
            sp.Children.Add(MakeFilterChip("error", "Ошибки", "Errors"));

            Button clrBtn = MakeGhostButton(Loc.T("Очистить готовые", "Clear completed"), delegate
            {
                _tasks.RemoveAll(delegate (DownloadTask t) { return t.Status == "completed"; });
                Storage.SaveHistory(_tasks);
                RenderTasks();
            });
            clrBtn.Margin = new Thickness(12, 0, 0, 0);
            sp.Children.Add(clrBtn);

            bar.Child = sp;
            return bar;
        }

        private Border MakeFilterChip(string status, string ru, string en)
        {
            Border b = new Border
            {
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(11, 4, 11, 4),
                Margin = new Thickness(6, 0, 0, 0),
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Tag = "filter_" + status
            };
            TextBlock tb = new TextBlock { Text = Loc.T(ru, en), FontSize = 11.5 };
            b.Child = tb;
            b.MouseLeftButtonUp += delegate
            {
                _filterStatus = status;
                ApplyThemeVisuals();
                RenderTasks();
            };
            return b;
        }

        private Grid BuildWorkspaceViews()
        {
            Grid host = new Grid();

            // GRID view + empty hero state
            _gridScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(46, 18, 46, 68) };
            Grid gridInner = new Grid { MinHeight = 460 };
            _emptyStatePanel = BuildHeroEmptyState();
            _downloadsGridPanel = new WrapPanel { ItemWidth = 304, HorizontalAlignment = HorizontalAlignment.Left };
            gridInner.Children.Add(_emptyStatePanel);
            gridInner.Children.Add(_downloadsGridPanel);
            _gridScroll.Content = gridInner;
            host.Children.Add(_gridScroll);

            // LIST view
            _listScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(46, 18, 46, 68), Visibility = Visibility.Collapsed };
            _downloadsListPanel = new StackPanel();
            _listScroll.Content = _downloadsListPanel;
            host.Children.Add(_listScroll);

            // FEEDS view
            _feedsView = new Grid { Margin = new Thickness(46, 18, 46, 68), Visibility = Visibility.Collapsed };
            _feedsView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _feedsView.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel feedTop = new DockPanel { Margin = new Thickness(0, 0, 0, 14) };
            Button addFeedBtn = MakeAccentButton(Loc.T("Добавить подписку", "Add Feed"), delegate { AddFeedFromInput(); });
            addFeedBtn.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(addFeedBtn, Dock.Right);
            feedTop.Children.Add(addFeedBtn);

            Button refFeedBtn = MakeGhostButton(Loc.T("Обновить все", "Refresh All"), delegate { RefreshAllFeeds(); });
            refFeedBtn.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(refFeedBtn, Dock.Right);
            feedTop.Children.Add(refFeedBtn);

            _feedUrlInput = new TextBox { Height = 34, Padding = new Thickness(10, 4, 10, 4), VerticalContentAlignment = VerticalAlignment.Center, FontSize = 12.8 };
            feedTop.Children.Add(_feedUrlInput);
            Grid.SetRow(feedTop, 0);
            _feedsView.Children.Add(feedTop);

            ScrollViewer fScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _feedsListPanel = new StackPanel();
            fScroll.Content = _feedsListPanel;
            Grid.SetRow(fScroll, 1);
            _feedsView.Children.Add(fScroll);
            host.Children.Add(_feedsView);

            // CONSOLE view
            _consoleView = new Grid { Margin = new Thickness(46, 18, 46, 48), Visibility = Visibility.Collapsed };
            _consoleView.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _consoleView.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel cHead = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            Button clrLog = MakeGhostButton(Loc.T("Очистить", "Clear"), delegate { _logs.Clear(); _consolePanel.Children.Clear(); });
            DockPanel.SetDock(clrLog, Dock.Right);
            cHead.Children.Add(clrLog);

            _consoleAutoScrollSwitch = new GlassUi.GlassSwitchControl(Loc.T("Автопрокрутка", "Auto-scroll"), true, _theme, Color.FromRgb(48, 209, 88), null);
            _consoleAutoScrollSwitch.Root.Margin = new Thickness(0, 0, 14, 0);
            _consoleAutoScrollSwitch.Root.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(_consoleAutoScrollSwitch.Root, Dock.Right);
            cHead.Children.Add(_consoleAutoScrollSwitch.Root);

            TextBlock cTitle = new TextBlock { Text = Loc.T("Консоль yt-dlp", "yt-dlp Console"), FontWeight = FontWeights.SemiBold, FontSize = 14, VerticalAlignment = VerticalAlignment.Center };
            cTitle.Tag = "text";
            cHead.Children.Add(cTitle);
            Grid.SetRow(cHead, 0);
            _consoleView.Children.Add(cHead);

            Border cBox = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush(Color.FromRgb(12, 12, 16)),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(_theme.Border),
                Padding = new Thickness(12)
            };
            _consoleScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _consolePanel = new StackPanel();
            _consoleScroll.Content = _consolePanel;
            cBox.Child = _consoleScroll;
            Grid.SetRow(cBox, 1);
            _consoleView.Children.Add(cBox);
            host.Children.Add(_consoleView);

            return host;
        }

        private StackPanel BuildHeroEmptyState()
        {
            StackPanel sp = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, -10, 0, 0)
            };

            // Floating glowing animated PulseDrop emblem + orbiting sparkle dots
            Grid mascotStage = new Grid { Width = 170, Height = 142, Margin = new Thickness(0, 0, 0, 10) };

            Ellipse halo = new Ellipse
            {
                Width = 148,
                Height = 148,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            RadialGradientBrush hBrush = new RadialGradientBrush();
            hBrush.GradientStops.Add(new GradientStop(Color.FromArgb(75, 255, 59, 115), 0));
            hBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 191, 90, 242), 1));
            halo.Fill = hBrush;
            mascotStage.Children.Add(halo);

            ScaleTransform hScale = new ScaleTransform(1, 1);
            halo.RenderTransformOrigin = new Point(0.5, 0.5);
            halo.RenderTransform = hScale;
            DoubleAnimation hPulse = new DoubleAnimation(0.92, 1.12, TimeSpan.FromSeconds(2.6)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() };
            hScale.BeginAnimation(ScaleTransform.ScaleXProperty, hPulse);
            hScale.BeginAnimation(ScaleTransform.ScaleYProperty, hPulse);

            ImageSource iconSrc = LoadBrandImage();
            if (iconSrc != null)
            {
                Image heroIcon = new Image { Source = iconSrc, Width = 104, Height = 104, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                RenderOptions.SetBitmapScalingMode(heroIcon, BitmapScalingMode.HighQuality);
                TranslateTransform bob = new TranslateTransform();
                heroIcon.RenderTransform = bob;
                bob.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-5, 5, TimeSpan.FromSeconds(2.8)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase() });
                mascotStage.Children.Add(heroIcon);
            }

            // Orbiting twinkling sparkles
            Ellipse spark1 = new Ellipse { Width = 7, Height = 7, Fill = new SolidColorBrush(Color.FromRgb(255, 224, 102)), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(24, 24, 0, 0) };
            spark1.BeginAnimation(OpacityProperty, new DoubleAnimation(0.35, 1.0, TimeSpan.FromSeconds(1.5)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
            Ellipse spark2 = new Ellipse { Width = 6, Height = 6, Fill = new SolidColorBrush(Color.FromRgb(77, 210, 255)), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 26, 26) };
            spark2.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, 0.3, TimeSpan.FromSeconds(1.8)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
            Ellipse spark3 = new Ellipse { Width = 5, Height = 5, Fill = new SolidColorBrush(Color.FromRgb(255, 105, 180)), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 32, 22, 0) };
            spark3.BeginAnimation(OpacityProperty, new DoubleAnimation(0.4, 1.0, TimeSpan.FromSeconds(1.2)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
            mascotStage.Children.Add(spark1);
            mascotStage.Children.Add(spark2);
            mascotStage.Children.Add(spark3);

            sp.Children.Add(mascotStage);

            // Hero CTA Button with Pointer Spotlight & spring press
            Border cta = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1.5),
                Padding = new Thickness(24, 10, 24, 10),
                HorizontalAlignment = HorizontalAlignment.Center,
                Cursor = Cursors.Hand,
                Tag = "heroCta",
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1, 1)
            };
            Grid ctaGrid = new Grid();
            Border ctaSpot = new Border { CornerRadius = new CornerRadius(10), Margin = new Thickness(-24, -10, -24, -10), IsHitTestVisible = false };
            ctaGrid.Children.Add(ctaSpot);
            _heroCtaText = new TextBlock { FontSize = 13.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            ctaGrid.Children.Add(_heroCtaText);
            cta.Child = ctaGrid;
            GlassUi.AttachPointerSpotlight(ctaSpot, cta, 0.85);
            cta.MouseEnter += delegate
            {
                cta.Background = GlassUi.MakeAccentGradientBrush(_theme);
                _heroCtaText.Foreground = Brushes.White;
                ScaleTransform sc = (ScaleTransform)cta.RenderTransform;
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, GlassUi.MakeEase(null, 1.03, 150));
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, GlassUi.MakeEase(null, 1.03, 150));
            };
            cta.MouseLeave += delegate
            {
                cta.Background = new SolidColorBrush(Color.FromArgb(18, 255, 59, 115));
                _heroCtaText.Foreground = new SolidColorBrush(_theme.AccentBright);
                ScaleTransform sc = (ScaleTransform)cta.RenderTransform;
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, GlassUi.MakeEase(null, 1.0, 220));
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, GlassUi.MakeEase(null, 1.0, 220));
            };
            cta.MouseLeftButtonDown += delegate
            {
                ScaleTransform sc = (ScaleTransform)cta.RenderTransform;
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, GlassUi.MakeEase(null, 0.955, 75));
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, GlassUi.MakeEase(null, 0.955, 75));
            };
            cta.MouseLeftButtonUp += delegate
            {
                ScaleTransform sc = (ScaleTransform)cta.RenderTransform;
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, GlassUi.MakeSpring(null, 1.0, 320, 0.45));
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, GlassUi.MakeSpring(null, 1.0, 320, 0.45));
                OpenGuideDrawer();
            };
            sp.Children.Add(cta);

            _heroVerText = new TextBlock { FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 4) };
            sp.Children.Add(_heroVerText);

            _heroChangelogText = new TextBlock { FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Center, Cursor = Cursors.Hand };
            _heroChangelogText.MouseLeftButtonUp += delegate { ShowChangelogModal(); };
            sp.Children.Add(_heroChangelogText);

            return sp;
        }

        private Border BuildStatusBar()
        {
            Border bar = new Border { Height = 30, Padding = new Thickness(14, 0, 14, 0), BorderThickness = new Thickness(0, 1, 0, 0) };
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _statActive = new TextBlock { FontSize = 11, Margin = new Thickness(0, 0, 10, 0) };
            _statDone = new TextBlock { FontSize = 11, Margin = new Thickness(0, 0, 10, 0) };
            _statErr = new TextBlock { FontSize = 11, Visibility = Visibility.Collapsed };
            System.Windows.Documents.Typography.SetNumeralAlignment(_statActive, FontNumeralAlignment.Tabular);
            System.Windows.Documents.Typography.SetNumeralAlignment(_statDone, FontNumeralAlignment.Tabular);
            System.Windows.Documents.Typography.SetNumeralAlignment(_statErr, FontNumeralAlignment.Tabular);
            left.Children.Add(_statActive);
            left.Children.Add(_statDone);
            left.Children.Add(_statErr);
            Grid.SetColumn(left, 0);
            g.Children.Add(left);

            _statusYtDlpText = new TextBlock
            {
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
            _statusYtDlpText.MouseLeftButtonUp += delegate { ShowToolsInstallerModal(false); };
            Grid.SetColumn(_statusYtDlpText, 1);
            g.Children.Add(_statusYtDlpText);

            StackPanel right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _ffmpegBadge = new Border { CornerRadius = new CornerRadius(5), Padding = new Thickness(7, 1, 7, 1), Margin = new Thickness(0, 0, 10, 0), BorderThickness = new Thickness(1), Cursor = Cursors.Hand };
            _ffmpegBadgeText = new TextBlock { Text = "FFmpeg", FontSize = 10, FontWeight = FontWeights.Bold };
            _ffmpegBadge.Child = _ffmpegBadgeText;
            _ffmpegBadge.MouseLeftButtonUp += delegate { ShowToolsInstallerModal(false); };
            right.Children.Add(_ffmpegBadge);

            TextBlock conBtn = new TextBlock { Text = ">_", FontFamily = new FontFamily("Consolas"), FontWeight = FontWeights.Bold, FontSize = 11.5, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            conBtn.Tag = "mutedText";
            conBtn.MouseLeftButtonUp += delegate { SwitchView("console"); };
            right.Children.Add(conBtn);

            _updateStatusBtn = new Button
            {
                Height = 22,
                MinWidth = 96,
                Padding = new Thickness(9, 0, 9, 0),
                Cursor = Cursors.Hand,
                FocusVisualStyle = null,
                VerticalAlignment = VerticalAlignment.Center,
                BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(_theme.IsDark ? Color.FromArgb(18, 255, 255, 255) : Color.FromArgb(12, 0, 0, 0)),
                BorderBrush = new SolidColorBrush(_theme.BorderStrong),
                Foreground = new SolidColorBrush(_theme.TextMuted)
            };
            _updateStatusText = new TextBlock
            {
                Text = Loc.T("Обновления", "Updates"),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            System.Windows.Documents.Typography.SetNumeralAlignment(_updateStatusText, FontNumeralAlignment.Tabular);
            _updateStatusBtn.Content = _updateStatusText;
            _updateStatusBtn.Template = MakeOutlinedGlowButtonTemplate(7);
            _updateStatusBtn.RenderTransformOrigin = new Point(0.5, 0.5);
            _updateStatusBtn.RenderTransform = new ScaleTransform(1, 1);
            AttachMiniTactile(_updateStatusBtn, 0.94, 1.0);
            _updateStatusBtn.Click += delegate { ShowAppUpdateModal(); };
            right.Children.Add(_updateStatusBtn);

            Grid.SetColumn(right, 2);
            g.Children.Add(right);

            bar.Child = g;
            return bar;
        }
    }
}

using System;
using System.Collections.Generic;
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
    public partial class MainWindow
    {
        /* ==================== INSTRUCTION BANNER & DRAWER ==================== */
        private Border BuildEdgeTab()
        {
            Border tab = new Border
            {
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                CornerRadius = new CornerRadius(12, 0, 0, 12),
                BorderThickness = new Thickness(1.4, 1.4, 0, 1.4),
                BorderBrush = new SolidColorBrush(_theme.AccentBright),
                Background = new SolidColorBrush(_theme.BgSurface),
                Padding = new Thickness(8, 13, 8, 14),
                Cursor = Cursors.Hand,
                RenderTransform = new TranslateTransform(4, 0)
            };

            StackPanel sp = new StackPanel { Orientation = Orientation.Vertical, HorizontalAlignment = HorizontalAlignment.Center };
            TextBlock q = new TextBlock
            {
                Text = "?",
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = new SolidColorBrush(_theme.AccentBright),
                Margin = new Thickness(0, 0, 0, 6)
            };
            _edgeTabText = new TextBlock
            {
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(_theme.AccentBright),
                LayoutTransform = new RotateTransform(90),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            sp.Children.Add(q);
            sp.Children.Add(_edgeTabText);
            tab.Child = sp;

            tab.MouseEnter += delegate
            {
                tab.Background = new SolidColorBrush(_theme.AccentBright);
                q.Foreground = Brushes.White;
                _edgeTabText.Foreground = Brushes.White;
                ((TranslateTransform)tab.RenderTransform).BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(160)) { EasingFunction = new CubicEase() });
            };
            tab.MouseLeave += delegate
            {
                tab.Background = new SolidColorBrush(_theme.BgSurface);
                q.Foreground = new SolidColorBrush(_theme.AccentBright);
                _edgeTabText.Foreground = new SolidColorBrush(_theme.AccentBright);
                ((TranslateTransform)tab.RenderTransform).BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(4, TimeSpan.FromMilliseconds(160)));
            };
            tab.MouseLeftButtonUp += delegate { OpenGuideDrawer(); };
            return tab;
        }

        private Border BuildInstructionBanner()
        {
            _bannerSlide = new TranslateTransform(0, 140);
            Border banner = new Border
            {
                Width = 356,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 22, 42),
                CornerRadius = new CornerRadius(13),
                BorderThickness = new Thickness(4, 1.2, 1.2, 1.2),
                BorderBrush = new SolidColorBrush(_theme.AccentBright),
                Padding = new Thickness(14, 12, 12, 12),
                Cursor = Cursors.Hand,
                Opacity = 0,
                Visibility = Visibility.Collapsed,
                RenderTransform = _bannerSlide
            };

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border iconWrap = new Border
            {
                Width = 38,
                Height = 38,
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush(Color.FromArgb(36, 255, 59, 115)),
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            TextBlock iconGlyph = new TextBlock { Text = "?", FontSize = 18, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(_theme.AccentBright), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            iconWrap.Child = iconGlyph;
            Grid.SetColumn(iconWrap, 0);
            g.Children.Add(iconWrap);

            StackPanel body = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _bannerTitle = new TextBlock { FontSize = 13.5, FontWeight = FontWeights.Bold };
            _bannerSub = new TextBlock { FontSize = 11.4, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 6, 0) };
            body.Children.Add(_bannerTitle);
            body.Children.Add(_bannerSub);
            Grid.SetColumn(body, 1);
            g.Children.Add(body);

            StackPanel rightCol = new StackPanel { VerticalAlignment = VerticalAlignment.Stretch };
            TextBlock closeX = new TextBlock { Text = "×", FontSize = 15, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, -4, 0, 4), Cursor = Cursors.Hand };
            closeX.Tag = "dimText";
            closeX.MouseLeftButtonUp += delegate (object s, MouseButtonEventArgs e)
            {
                e.Handled = true;
                _bannerDismissed = true;
                HideInstructionBanner();
            };
            TextBlock arrow = new TextBlock { Text = "→", FontSize = 16, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(_theme.AccentBright), HorizontalAlignment = HorizontalAlignment.Center };
            rightCol.Children.Add(closeX);
            rightCol.Children.Add(arrow);
            Grid.SetColumn(rightCol, 2);
            g.Children.Add(rightCol);

            banner.Child = g;
            banner.MouseEnter += delegate
            {
                _bannerSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-3, TimeSpan.FromMilliseconds(140)) { EasingFunction = new CubicEase() });
            };
            banner.MouseLeave += delegate
            {
                if (_bannerVisible)
                    _bannerSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(140)));
            };
            banner.MouseLeftButtonUp += delegate { OpenGuideDrawer(); };
            return banner;
        }

        public void ShowInstructionBanner()
        {
            if (_drawerOpen) return;
            _bannerVisible = true;
            _instructionBanner.Visibility = Visibility.Visible;
            _bannerSlide.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(120, 0, TimeSpan.FromMilliseconds(420))
                {
                    EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.28 }
                });
            _instructionBanner.BeginAnimation(OpacityProperty,
                new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
        }

        private void HideInstructionBanner()
        {
            _bannerVisible = false;
            DoubleAnimation slideOut = new DoubleAnimation(0, 110, TimeSpan.FromMilliseconds(220));
            slideOut.Completed += delegate
            {
                if (!_bannerVisible) _instructionBanner.Visibility = Visibility.Collapsed;
            };
            _bannerSlide.BeginAnimation(TranslateTransform.YProperty, slideOut);
            _instructionBanner.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(200)));
        }

        private Border BuildGuideDrawer()
        {
            _drawerSlide = new TranslateTransform(450, 0);
            Border drawer = new Border
            {
                Width = 426,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Stretch,
                Margin = new Thickness(0, 160, 0, 30),
                CornerRadius = new CornerRadius(14, 0, 0, 0),
                BorderThickness = new Thickness(1.4, 1.4, 0, 0),
                BorderBrush = new SolidColorBrush(Color.FromArgb(145, 255, 59, 115)),
                Visibility = Visibility.Collapsed,
                RenderTransform = _drawerSlide
            };

            DockPanel dock = new DockPanel();

            Border header = new Border { Padding = new Thickness(18, 14, 14, 12), BorderThickness = new Thickness(0, 0, 0, 1), BorderBrush = new SolidColorBrush(_theme.Border) };
            DockPanel hDock = new DockPanel();
            TextBlock closeBtn = new TextBlock { Text = "×", FontSize = 22, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, Padding = new Thickness(6, 0, 6, 2) };
            closeBtn.Tag = "mutedText";
            closeBtn.MouseLeftButtonUp += delegate { CloseGuideDrawer(); };
            DockPanel.SetDock(closeBtn, Dock.Right);
            hDock.Children.Add(closeBtn);

            StackPanel hTitles = new StackPanel();
            _drawerKicker = new TextBlock { FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(_theme.AccentBright) };
            _drawerTitle = new TextBlock { FontSize = 17, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 2, 0, 0) };
            hTitles.Children.Add(_drawerKicker);
            hTitles.Children.Add(_drawerTitle);
            hDock.Children.Add(hTitles);
            header.Child = hDock;
            DockPanel.SetDock(header, Dock.Top);
            dock.Children.Add(header);

            // Footer
            Border footer = new Border { Padding = new Thickness(18, 10, 18, 12), BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = new SolidColorBrush(_theme.Border) };
            DockPanel fDock = new DockPanel();
            Button updTools = MakeGhostButton(Loc.T("yt-dlp / FFmpeg", "yt-dlp / FFmpeg"), delegate
            {
                CloseGuideDrawer();
                ShowToolsInstallerModal(false);
            });
            DockPanel.SetDock(updTools, Dock.Right);
            fDock.Children.Add(updTools);

            _chkShowPopupStartup = new GlassUi.GlassSwitchControl(
                Loc.T("Показывать плашку при запуске", "Show banner on startup"),
                _settings.ShowInstructionPopup,
                _theme,
                Color.FromRgb(48, 209, 88),
                delegate (bool v) { _settings.ShowInstructionPopup = v; Storage.SaveSettings(_settings); }
            );
            _chkShowPopupStartup.Root.VerticalAlignment = VerticalAlignment.Center;
            _chkShowPopupStartup.Root.Margin = new Thickness(0, 0, 12, 0);
            fDock.Children.Add(_chkShowPopupStartup.Root);
            footer.Child = fDock;
            DockPanel.SetDock(footer, Dock.Bottom);
            dock.Children.Add(footer);

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(18, 12, 18, 14) };
            StackPanel content = new StackPanel();
            _drawerIntro = new TextBlock { FontSize = 12.2, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
            content.Children.Add(_drawerIntro);

            _stepsPanel = new StackPanel();
            content.Children.Add(_stepsPanel);

            TextBlock faqHdr = new TextBlock { Text = Loc.T("ЧАСТЫЕ ВОПРОСЫ", "FAQ & TIPS"), FontSize = 10.5, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 14, 0, 8) };
            faqHdr.Tag = "dimText";
            content.Children.Add(faqHdr);

            _faqPanel = new StackPanel();
            content.Children.Add(_faqPanel);
            sv.Content = content;
            dock.Children.Add(sv);

            drawer.Child = dock;
            RebuildGuideDrawerSteps();
            return drawer;
        }

        private void RebuildGuideDrawerSteps()
        {
            if (_stepsPanel == null || _faqPanel == null) return;
            _stepsPanel.Children.Clear();
            _faqPanel.Children.Clear();
            _stepBorders.Clear();
            _stepBodies.Clear();
            _stepActionPanels.Clear();
            _stepTargets.Clear();

            string[][] steps = new string[][]
            {
                new string[] {
                    Loc.T("Скопируйте ссылку на видео", "Copy a video link"),
                    Loc.T("Поддерживаются YouTube, Shorts, прямые эфиры, плейлисты и 1000+ сайтов через yt-dlp.", "Supports YouTube, Shorts, livestreams, playlists, and 1000+ sites via yt-dlp.")
                },
                new string[] {
                    Loc.T("Вставьте ссылку в верхнюю строку", "Paste the link into the top bar"),
                    Loc.T("Нажмите Ctrl+L или кликните в поле сверху. Лупа справа откроет предпросмотр и список форматов.", "Press Ctrl+L or click the input bar. The magnifier opens video preview and format picker.")
                },
                new string[] {
                    Loc.T("Выберите качество, звук или обрезку", "Choose quality, audio, or trim"),
                    Loc.T("Нажмите розовую кнопку качества (1080p), чтобы выбрать 4K, HD, 480p или MP3/FLAC. Рядом — обрезка, субтитры CC и доп. опции.", "Click the pink quality button (1080p) for 4K, HD, 480p, or MP3/FLAC. Next to it: trim, CC subtitles, and more options.")
                },
                new string[] {
                    Loc.T("Укажите папку сохранения", "Pick your output folder"),
                    Loc.T("Нажмите на розовую плашку пути (откроется выбор папки Windows) или стрелку ▾ справа для быстрых папок.", "Click the pink path pill for the native Windows folder picker, or ▾ beside it for quick presets.")
                },
                new string[] {
                    Loc.T("Нажмите Enter или кнопку ↓", "Press Enter or click ↓"),
                    Loc.T("Видео сразу встанет в очередь с живым прогрессом, скоростью и оставшимся временем.", "The video enters the queue with live progress, speed, and ETA.")
                },
                new string[] {
                    Loc.T("Следите за загрузками и логами", "Manage files and logs"),
                    Loc.T("Переключайте виды слева: Сетка, Список, Подписки RSS и живая Консоль >_. Готовый файл можно открыть в 1 клик.", "Switch views on the left: Grid, List, RSS Feeds, and live Console >_. Open finished files in 1 click.")
                }
            };

            FrameworkElement[] targets = new FrameworkElement[]
            {
                _urlBarBorder,
                _urlInput,
                _qualityBtn,
                _folderPillBtn,
                _downloadBtn,
                _tabGrid
            };

            for (int i = 0; i < steps.Length; i++)
            {
                int idx = i;
                Border card = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    BorderThickness = new Thickness(1),
                    Margin = new Thickness(0, 0, 0, 7),
                    Padding = new Thickness(11, 9, 11, 9),
                    Cursor = Cursors.Hand
                };
                StackPanel sp = new StackPanel();
                DockPanel head = new DockPanel();

                Border num = new Border
                {
                    Width = 22,
                    Height = 22,
                    CornerRadius = new CornerRadius(11),
                    Margin = new Thickness(0, 0, 10, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                TextBlock numTb = new TextBlock { Text = (i + 1).ToString(), FontSize = 11, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                num.Child = numTb;
                DockPanel.SetDock(num, Dock.Left);
                head.Children.Add(num);

                TextBlock chev = new TextBlock { Text = "›", FontSize = 16, VerticalAlignment = VerticalAlignment.Center };
                chev.Tag = "dimText";
                DockPanel.SetDock(chev, Dock.Right);
                head.Children.Add(chev);

                TextBlock title = new TextBlock { Text = steps[i][0], FontSize = 12.6, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
                title.Foreground = new SolidColorBrush(_theme.Text);
                head.Children.Add(title);
                sp.Children.Add(head);

                TextBlock body = new TextBlock
                {
                    Text = steps[i][1],
                    FontSize = 11.7,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(32, 7, 0, 0),
                    Foreground = new SolidColorBrush(_theme.TextMuted),
                    Visibility = Visibility.Collapsed
                };
                sp.Children.Add(body);

                WrapPanel actions = new WrapPanel { Margin = new Thickness(32, 8, 0, 0), Visibility = Visibility.Collapsed };
                if (idx == 0) actions.Children.Add(MakeAccentButton(Loc.T("Вставить из буфера", "Paste from clipboard"), delegate { PasteFromClipboard(); }));
                if (idx == 2) actions.Children.Add(MakeGhostButton(Loc.T("Открыть качество", "Open quality"), delegate { CloseGuideDrawer(); ShowQualityPopover(_qualityBtn); }));
                if (idx == 3) actions.Children.Add(MakeGhostButton(Loc.T("Выбрать папку", "Browse folder"), delegate { PickDownloadFolder(); }));
                if (idx == 5) actions.Children.Add(MakeGhostButton(Loc.T("Открыть консоль", "Open console"), delegate { CloseGuideDrawer(); SwitchView("console"); }));
                sp.Children.Add(actions);

                card.Child = sp;
                card.MouseLeftButtonUp += delegate { SelectGuideStep(idx); };

                _stepBorders.Add(card);
                _stepBodies.Add(body);
                _stepActionPanels.Add(actions);
                _stepTargets.Add(targets[idx]);
                _stepsPanel.Children.Add(card);
            }

            // FAQ items
            string[][] faqs = new string[][]
            {
                new string[] {
                    Loc.T("YouTube просит подтвердить, что я не бот", "YouTube asks to verify I'm not a bot"),
                    Loc.T("Нажмите ⋯ в строке ссылки → выберите Cookies вашего браузера (Edge / Chrome / Firefox).", "Click ⋯ in the URL bar → select your browser Cookies (Edge / Chrome / Firefox).")
                },
                new string[] {
                    Loc.T("Как скачать только отрезок видео?", "How to download only a clip?"),
                    Loc.T("Нажмите иконку ⊞ в строке ссылки, укажите начало (00:30) и конец (01:45). FFmpeg обрежет точно.", "Click ⊞ in the URL bar, set start (00:30) and end (01:45). FFmpeg trims accurately.")
                },
                new string[] {
                    Loc.T("Горячие клавиши", "Keyboard shortcuts"),
                    Loc.T("F1 — инструкция · Ctrl+L — ссылка · Ctrl+B — пакетная загрузка · Ctrl+, — настройки · Esc — закрыть.", "F1 — guide · Ctrl+L — URL · Ctrl+B — batch · Ctrl+, — settings · Esc — close.")
                }
            };

            foreach (string[] faq in faqs)
            {
                Border fb = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    BorderThickness = new Thickness(1),
                    BorderBrush = new SolidColorBrush(_theme.Border),
                    Background = new SolidColorBrush(_theme.BgSurface),
                    Margin = new Thickness(0, 0, 0, 6),
                    Padding = new Thickness(11, 8, 11, 8),
                    Cursor = Cursors.Hand
                };
                StackPanel fsp = new StackPanel();
                TextBlock qt = new TextBlock { Text = "▸ " + faq[0], FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(_theme.Text), TextWrapping = TextWrapping.Wrap };
                TextBlock at = new TextBlock { Text = faq[1], FontSize = 11.5, Foreground = new SolidColorBrush(_theme.TextMuted), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(14, 5, 0, 0), Visibility = Visibility.Collapsed };
                fsp.Children.Add(qt);
                fsp.Children.Add(at);
                fb.Child = fsp;
                fb.MouseLeftButtonUp += delegate
                {
                    bool open = at.Visibility == Visibility.Visible;
                    at.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
                    qt.Text = (open ? "▸ " : "▾ ") + faq[0];
                };
                _faqPanel.Children.Add(fb);
            }

            if (_drawerOpen)
                SelectGuideStep(_activeStepIndex);
            else
                StyleGuideStepCards(_activeStepIndex);
        }

        private void StyleGuideStepCards(int activeIdx)
        {
            for (int i = 0; i < _stepBorders.Count; i++)
            {
                bool active = i == activeIdx;
                Border card = _stepBorders[i];
                card.BorderBrush = new SolidColorBrush(active ? _theme.AccentBright : _theme.Border);
                card.Background = new SolidColorBrush(active
                    ? (_theme.IsDark ? Color.FromArgb(40, 255, 59, 115) : Color.FromArgb(20, 225, 29, 88))
                    : _theme.BgSurface);
                _stepBodies[i].Visibility = active ? Visibility.Visible : Visibility.Collapsed;
                _stepActionPanels[i].Visibility = (active && ((WrapPanel)_stepActionPanels[i]).Children.Count > 0) ? Visibility.Visible : Visibility.Collapsed;

                StackPanel sp = (StackPanel)card.Child;
                DockPanel head = (DockPanel)sp.Children[0];
                Border num = (Border)head.Children[0];
                TextBlock numTb = (TextBlock)num.Child;
                num.Background = new SolidColorBrush(active ? _theme.AccentBright : _theme.BgElevated);
                numTb.Foreground = active ? Brushes.White : new SolidColorBrush(_theme.TextMuted);
            }
        }

        public void SelectGuideStep(int idx)
        {
            if (idx < 0 || idx >= _stepTargets.Count) return;
            _activeStepIndex = idx;
            StyleGuideStepCards(idx);
            HighlightTarget(_stepTargets[idx]);
        }

        private void HighlightTarget(FrameworkElement target)
        {
            if (target == null || !_drawerOpen) return;
            if (_spotlightTimer != null) _spotlightTimer.Stop();

            try
            {
                Point pt = target.TranslatePoint(new Point(0, 0), _rootOverlayHost);
                double pad = 5;
                Thickness destMargin = new Thickness(Math.Max(2, pt.X - pad), Math.Max(2, pt.Y - pad), 0, 0);
                double destW = Math.Max(24, target.ActualWidth + pad * 2);
                double destH = Math.Max(24, target.ActualHeight + pad * 2);

                if (_spotlightRing.Visibility == Visibility.Visible && _spotlightRing.Width > 0)
                {
                    // Smooth spring glide from previous target to next target
                    CubicEase ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                    _spotlightRing.BeginAnimation(MarginProperty, new ThicknessAnimation(destMargin, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
                    _spotlightRing.BeginAnimation(WidthProperty, new DoubleAnimation(destW, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
                    _spotlightRing.BeginAnimation(HeightProperty, new DoubleAnimation(destH, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
                }
                else
                {
                    _spotlightRing.BeginAnimation(MarginProperty, null);
                    _spotlightRing.BeginAnimation(WidthProperty, null);
                    _spotlightRing.BeginAnimation(HeightProperty, null);
                    _spotlightRing.Margin = destMargin;
                    _spotlightRing.Width = destW;
                    _spotlightRing.Height = destH;
                    _spotlightRing.Visibility = Visibility.Visible;
                    _spotlightRing.BeginAnimation(OpacityProperty,
                        new DoubleAnimation(0.45, 1.0, TimeSpan.FromMilliseconds(650)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
                }
            }
            catch { }

            _spotlightTimer = new DispatcherTimer();
            _spotlightTimer.Interval = TimeSpan.FromSeconds(5.5);
            _spotlightTimer.Tick += delegate
            {
                _spotlightTimer.Stop();
                _spotlightRing.Visibility = Visibility.Collapsed;
            };
            _spotlightTimer.Start();
        }

        private void RepositionSpotlight()
        {
            if (_drawerOpen && _spotlightRing.Visibility == Visibility.Visible && _activeStepIndex < _stepTargets.Count)
                HighlightTarget(_stepTargets[_activeStepIndex]);
            SyncDrawerTopMargin();
        }

        private void SyncDrawerTopMargin()
        {
            if (_toolbarBorder == null || _guideDrawer == null) return;
            try
            {
                Point pt = _toolbarBorder.TranslatePoint(new Point(0, _toolbarBorder.ActualHeight), _rootOverlayHost);
                double top = Math.Max(140, pt.Y + 4);
                _guideDrawer.Margin = new Thickness(0, top, 0, 30);
                _drawerBackdrop.Margin = new Thickness(0, top, 0, 30);
            }
            catch { }
        }

        public void OpenGuideDrawer()
        {
            CloseActivePopup();
            HideInstructionBanner();
            SyncDrawerTopMargin();
            _drawerOpen = true;
            _drawerBackdrop.Visibility = Visibility.Visible;
            _drawerBackdrop.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));

            _guideDrawer.Visibility = Visibility.Visible;
            DoubleAnimation slideIn = new DoubleAnimation(440, 0, TimeSpan.FromMilliseconds(320))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            slideIn.Completed += delegate
            {
                if (_drawerOpen) SelectGuideStep(_activeStepIndex);
            };
            _drawerSlide.BeginAnimation(TranslateTransform.XProperty, slideIn);
        }

        public void CloseGuideDrawer()
        {
            _drawerOpen = false;
            _spotlightRing.Visibility = Visibility.Collapsed;
            if (_spotlightTimer != null) _spotlightTimer.Stop();

            _drawerBackdrop.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(180)));
            DoubleAnimation slideOut = new DoubleAnimation(0, 440, TimeSpan.FromMilliseconds(240));
            slideOut.Completed += delegate
            {
                if (!_drawerOpen)
                {
                    _guideDrawer.Visibility = Visibility.Collapsed;
                    _drawerBackdrop.Visibility = Visibility.Collapsed;
                }
            };
            _drawerSlide.BeginAnimation(TranslateTransform.XProperty, slideOut);
        }

        /* ==================== POPOVERS & MENUS ==================== */
        private void CloseActivePopup()
        {
            if (_activePopup != null)
            {
                _activePopup.IsOpen = false;
                _activePopup = null;
            }
        }

        private void ShowGlassPopup(FrameworkElement anchor, UIElement content, PlacementMode mode)
        {
            CloseActivePopup();
            Border card = new Border
            {
                CornerRadius = new CornerRadius(11),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(_theme.BorderStrong),
                Background = new SolidColorBrush(_theme.BgSurface),
                Padding = new Thickness(6),
                Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 6, Opacity = 0.48, Color = Colors.Black },
                Child = content
            };
            Popup pop = new Popup
            {
                PlacementTarget = anchor,
                Placement = mode,
                VerticalOffset = 6,
                StaysOpen = false,
                AllowsTransparency = true,
                Child = card,
                PopupAnimation = PopupAnimation.Fade
            };
            _activePopup = pop;
            pop.IsOpen = true;
        }

        private Border MakeMenuRow(string label, string hint, bool danger, Action onClick)
        {
            Border row = new Border { CornerRadius = new CornerRadius(7), Padding = new Thickness(10, 7, 10, 7), MinWidth = 220, Cursor = Cursors.Hand, Background = Brushes.Transparent };
            DockPanel dp = new DockPanel();
            if (!string.IsNullOrEmpty(hint))
            {
                TextBlock h = new TextBlock { Text = hint, FontSize = 10.5, FontFamily = new FontFamily("Consolas"), Foreground = new SolidColorBrush(_theme.TextDim), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
                DockPanel.SetDock(h, Dock.Right);
                dp.Children.Add(h);
            }
            TextBlock t = new TextBlock { Text = label, FontSize = 12.2, Foreground = new SolidColorBrush(danger ? _theme.Danger : _theme.Text) };
            dp.Children.Add(t);
            row.Child = dp;
            row.MouseEnter += delegate { row.Background = new SolidColorBrush(_theme.BgElevated); };
            row.MouseLeave += delegate { row.Background = Brushes.Transparent; };
            row.MouseLeftButtonUp += delegate { CloseActivePopup(); onClick(); };
            return row;
        }

        private void ShowFileMenu(Border anchor)
        {
            StackPanel sp = new StackPanel();
            sp.Children.Add(MakeMenuRow(Loc.T("Вставить ссылку из буфера", "Paste URL from clipboard"), "Ctrl+V", false, PasteFromClipboard));
            sp.Children.Add(MakeMenuRow(Loc.T("Пакетная загрузка...", "Batch download..."), "Ctrl+B", false, ShowBatchModal));
            sp.Children.Add(MakeMenuSep());
            sp.Children.Add(MakeMenuRow(Loc.T("Выбрать папку сохранения...", "Choose output folder..."), "", false, PickDownloadFolder));
            sp.Children.Add(MakeMenuRow(Loc.T("Открыть папку загрузок", "Open downloads folder"), "", false, delegate { NativeDialogs.OpenFolder(_settings.DownloadDir); }));
            sp.Children.Add(MakeMenuSep());
            sp.Children.Add(MakeMenuRow(Loc.T("Настройки", "Settings"), "Ctrl+,", false, ShowSettingsModal));
            sp.Children.Add(MakeMenuRow(Loc.T("Выход", "Quit"), "", true, Close));
            ShowGlassPopup(anchor, sp, PlacementMode.Bottom);
        }

        private void ShowDownloadsMenu(Border anchor)
        {
            StackPanel sp = new StackPanel();
            sp.Children.Add(MakeMenuRow(Loc.T("Новая загрузка", "New download"), "Ctrl+L", false, delegate { _urlInput.Focus(); }));
            sp.Children.Add(MakeMenuRow(Loc.T("Предпросмотр и форматы", "Preview & formats"), "", false, delegate { ShowPreviewModal(_urlInput.Text); }));
            sp.Children.Add(MakeMenuSep());
            sp.Children.Add(MakeMenuRow(Loc.T("Повторить с ошибкой", "Retry failed"), "", false, RetryFailedTasks));
            sp.Children.Add(MakeMenuRow(Loc.T("Отменить все активные", "Cancel all active"), "", false, CancelAllTasks));
            sp.Children.Add(MakeMenuRow(Loc.T("Очистить завершённые", "Clear completed"), "", false, delegate
            {
                _tasks.RemoveAll(delegate (DownloadTask t) { return t.Status == "completed"; });
                Storage.SaveHistory(_tasks);
                RenderTasks();
            }));
            ShowGlassPopup(anchor, sp, PlacementMode.Bottom);
        }

        private void ShowToolsMenu(Border anchor)
        {
            StackPanel sp = new StackPanel();
            sp.Children.Add(MakeMenuRow(Loc.T("Установить / обновить yt-dlp и FFmpeg", "Install / update yt-dlp & FFmpeg"), "", false, delegate { ShowToolsInstallerModal(false); }));
            sp.Children.Add(MakeMenuRow(Loc.T("Проверить обновления PulseDrop", "Check PulseDrop updates"), "", false, ShowAppUpdateModal));
            sp.Children.Add(MakeMenuSep());
            sp.Children.Add(MakeMenuRow(Loc.T("Открыть консоль логов", "Open console logs"), "", false, delegate { SwitchView("console"); }));
            sp.Children.Add(MakeMenuRow(Loc.T("Список изменений", "Changelog"), "", false, ShowChangelogModal));
            sp.Children.Add(MakeMenuSep());
            sp.Children.Add(MakeMenuRow(Loc.T("Открыть сайт проекта", "Visit project website"), "", false, delegate { NativeDialogs.OpenUrl(AppInfo.SiteUrl); }));
            ShowGlassPopup(anchor, sp, PlacementMode.Bottom);
        }

        private void ShowFolderPresetsPopover(Border anchor)
        {
            StackPanel sp = new StackPanel { MinWidth = 260 };
            sp.Children.Add(MakePopoverHeader(Loc.T("БЫСТРЫЙ ВЫБОР ПАПКИ", "QUICK FOLDERS")));

            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string[][] presets = new string[][]
            {
                new string[] { Loc.T("Загрузки", "Downloads"), System.IO.Path.Combine(profile, "Downloads") },
                new string[] { Loc.T("Видео", "Videos"), Environment.GetFolderPath(Environment.SpecialFolder.MyVideos) },
                new string[] { Loc.T("Музыка", "Music"), Environment.GetFolderPath(Environment.SpecialFolder.MyMusic) },
                new string[] { Loc.T("Рабочий стол", "Desktop"), Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) }
            };
            foreach (string[] p in presets)
            {
                string path = p[1];
                if (string.IsNullOrEmpty(path)) continue;
                sp.Children.Add(MakeMenuRow("📁  " + p[0], "", false, delegate { ApplyDownloadDir(path); }));
            }

            if (_settings.RecentDirs != null && _settings.RecentDirs.Count > 0)
            {
                sp.Children.Add(MakeMenuSep());
                sp.Children.Add(MakePopoverHeader(Loc.T("НЕДАВНИЕ", "RECENT")));
                foreach (string r in _settings.RecentDirs)
                {
                    string rp = r;
                    string shortName = System.IO.Path.GetFileName(rp.TrimEnd('\\'));
                    if (string.IsNullOrEmpty(shortName)) shortName = rp;
                    sp.Children.Add(MakeMenuRow(shortName, rp.Length > 22 ? "..." + rp.Substring(rp.Length - 22) : rp, false, delegate { ApplyDownloadDir(rp); }));
                }
            }

            sp.Children.Add(MakeMenuSep());
            sp.Children.Add(MakeMenuRow(Loc.T("Выбрать другую папку...", "Browse another folder..."), "", false, PickDownloadFolder));
            sp.Children.Add(MakeMenuRow(Loc.T("Открыть текущую в Проводнике", "Open current in Explorer"), "", false, delegate { NativeDialogs.OpenFolder(_settings.DownloadDir); }));
            ShowGlassPopup(anchor, sp, PlacementMode.Bottom);
        }

        private void ShowQualityPopover(FrameworkElement anchor)
        {
            StackPanel sp = new StackPanel { MinWidth = 210 };
            sp.Children.Add(MakePopoverHeader(Loc.T("КАЧЕСТВО ВИДЕО", "VIDEO QUALITY")));
            string[][] vids = new string[][]
            {
                new string[] { "best", Loc.T("Лучшее доступное", "Best available"), "MAX" },
                new string[] { "2160p", "4K Ultra HD", "2160p" },
                new string[] { "1440p", "2K Quad HD", "1440p" },
                new string[] { "1080p", "Full HD", "1080p" },
                new string[] { "720p", "HD", "720p" },
                new string[] { "480p", "SD", "480p" },
                new string[] { "360p", Loc.T("Компактное", "Compact"), "360p" }
            };
            foreach (string[] v in vids) AddQualityRow(sp, v[0], v[1], v[2]);
            sp.Children.Add(MakeMenuSep());
            sp.Children.Add(MakePopoverHeader(Loc.T("ТОЛЬКО АУДИО", "AUDIO ONLY")));
            AddQualityRow(sp, "mp3", Loc.T("Аудио MP3", "Audio MP3"), "320k");
            AddQualityRow(sp, "m4a", Loc.T("Аудио M4A", "Audio M4A"), "AAC");
            AddQualityRow(sp, "wav", Loc.T("Аудио WAV", "Audio WAV"), "PCM");
            AddQualityRow(sp, "flac", Loc.T("Аудио FLAC", "Audio FLAC"), "Lossless");
            ShowGlassPopup(anchor, sp, PlacementMode.Bottom);
        }

        private void AddQualityRow(StackPanel sp, string code, string label, string badge)
        {
            bool active = string.Equals(_draftQuality, code, StringComparison.OrdinalIgnoreCase);
            Border row = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 6, 10, 6),
                Cursor = Cursors.Hand,
                Background = active ? new SolidColorBrush(Color.FromArgb(40, 255, 59, 115)) : Brushes.Transparent
            };
            DockPanel dp = new DockPanel();
            TextBlock b = new TextBlock { Text = badge, FontSize = 10.5, Foreground = new SolidColorBrush(active ? _theme.AccentBright : _theme.TextDim), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(b, Dock.Right);
            dp.Children.Add(b);
            TextBlock t = new TextBlock { Text = label, FontSize = 12.2, FontWeight = active ? FontWeights.Bold : FontWeights.Normal, Foreground = new SolidColorBrush(active ? _theme.AccentBright : _theme.Text) };
            dp.Children.Add(t);
            row.Child = dp;
            row.MouseEnter += delegate { if (!active) row.Background = new SolidColorBrush(_theme.BgElevated); };
            row.MouseLeave += delegate { if (!active) row.Background = Brushes.Transparent; };
            row.MouseLeftButtonUp += delegate
            {
                _draftQuality = code;
                _settings.Quality = code;
                Storage.SaveSettings(_settings);
                RefreshInlineToolStates();
                CloseActivePopup();
            };
            sp.Children.Add(row);
        }

        private void ShowTrimPopover(FrameworkElement anchor)
        {
            StackPanel sp = new StackPanel { Width = 280, Margin = new Thickness(6) };
            sp.Children.Add(MakePopoverHeader(Loc.T("ОБРЕЗКА ПО ВРЕМЕНИ", "TIME TRIM")));
            Grid g = new Grid { Margin = new Thickness(0, 4, 0, 8) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBox tbStart = MakeStyledTextBox(_draftTrimStart, "00:00:10");
            TextBox tbEnd = MakeStyledTextBox(_draftTrimEnd, "00:01:30");
            TextBlock arr = new TextBlock { Text = "→", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = new SolidColorBrush(_theme.TextDim) };
            Grid.SetColumn(tbStart, 0); Grid.SetColumn(arr, 1); Grid.SetColumn(tbEnd, 2);
            g.Children.Add(tbStart); g.Children.Add(arr); g.Children.Add(tbEnd);
            sp.Children.Add(g);

            TextBlock hint = new TextBlock { Text = Loc.T("Формат ЧЧ:ММ:СС или ММ:СС или секунды.", "Format HH:MM:SS, MM:SS, or seconds."), FontSize = 11, Foreground = new SolidColorBrush(_theme.TextDim), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
            sp.Children.Add(hint);

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            btns.Children.Add(MakeGhostButton(Loc.T("Сбросить", "Clear"), delegate
            {
                _draftTrimStart = ""; _draftTrimEnd = "";
                RefreshInlineToolStates(); RenderDraftChips(); CloseActivePopup();
            }));
            Button ok = MakeAccentButton(Loc.T("Готово", "Apply"), delegate
            {
                _draftTrimStart = (tbStart.Text ?? "").Trim();
                _draftTrimEnd = (tbEnd.Text ?? "").Trim();
                RefreshInlineToolStates(); RenderDraftChips(); CloseActivePopup();
            });
            ok.Margin = new Thickness(8, 0, 0, 0);
            btns.Children.Add(ok);
            sp.Children.Add(btns);
            ShowGlassPopup(anchor, sp, PlacementMode.Bottom);
        }

        private void ShowMoreOptionsPopover(FrameworkElement anchor)
        {
            StackPanel sp = new StackPanel { Width = 290, Margin = new Thickness(8) };
            sp.Children.Add(MakePopoverHeader(Loc.T("ОПЦИИ ЗАГРУЗКИ", "DOWNLOAD OPTIONS")));

            Color okGreen = Color.FromRgb(48, 209, 88);
            sp.Children.Add(new GlassUi.GlassSwitchControl(Loc.T("Встроить обложку", "Embed thumbnail"), _draftEmbedThumb, _theme, okGreen, delegate (bool v) { _draftEmbedThumb = v; }).Root);
            sp.Children.Add(new GlassUi.GlassSwitchControl(Loc.T("Встроить метаданные", "Embed metadata"), _draftEmbedMeta, _theme, okGreen, delegate (bool v) { _draftEmbedMeta = v; }).Root);
            sp.Children.Add(new GlassUi.GlassSwitchControl(Loc.T("Вырезать рекламу (SponsorBlock)", "Remove sponsors (SponsorBlock)"), _draftSponsorBlock, _theme, okGreen, delegate (bool v) { _draftSponsorBlock = v; RenderDraftChips(); }).Root);

            sp.Children.Add(new TextBlock { Text = Loc.T("Контейнер", "Container"), FontSize = 11, Foreground = new SolidColorBrush(_theme.TextMuted), Margin = new Thickness(0, 8, 0, 4) });
            ComboBox cbCont = GlassUi.MakeGlassComboBox(new string[] { "mp4", "mkv", "webm" }, _draftContainer, _theme);
            cbCont.SelectionChanged += delegate { if (cbCont.SelectedItem != null) _draftContainer = cbCont.SelectedItem.ToString(); };
            sp.Children.Add(cbCont);

            sp.Children.Add(new TextBlock { Text = Loc.T("Cookies браузера", "Browser cookies"), FontSize = 11, Foreground = new SolidColorBrush(_theme.TextMuted), Margin = new Thickness(0, 8, 0, 4) });
            ComboBox cbCook = GlassUi.MakeGlassComboBox(new string[] { "none", "edge", "chrome", "firefox", "brave", "opera", "vivaldi" }, _draftCookies, _theme);
            cbCook.SelectionChanged += delegate { if (cbCook.SelectedItem != null) { _draftCookies = cbCook.SelectedItem.ToString(); RenderDraftChips(); } };
            sp.Children.Add(cbCook);

            ShowGlassPopup(anchor, sp, PlacementMode.Bottom);
        }

        private UIElement MakeMenuSep()
        {
            return new Border { Height = 1, Background = new SolidColorBrush(_theme.Border), Margin = new Thickness(6, 4, 6, 4) };
        }

        private UIElement MakePopoverHeader(string text)
        {
            return new TextBlock { Text = text, FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(_theme.TextDim), Margin = new Thickness(8, 4, 8, 4) };
        }

        /* ==================== MODALS ==================== */
        private void OpenModal(string title, UIElement body, UIElement footer)
        {
            CloseActivePopup();
            _modalCard.Background = new SolidColorBrush(_theme.IsDark ? Color.FromRgb(26, 25, 35) : Color.FromRgb(255, 255, 255));
            _modalCard.BorderBrush = GlassUi.MakeSpecularBorderBrush(_theme.IsDark);

            DockPanel dp = new DockPanel();
            Border hdr = new Border { Padding = new Thickness(20, 14, 16, 12), BorderThickness = new Thickness(0, 0, 0, 1), BorderBrush = new SolidColorBrush(_theme.Border) };
            DockPanel hd = new DockPanel();
            TextBlock x = new TextBlock { Text = "×", FontSize = 21, Cursor = Cursors.Hand, Foreground = new SolidColorBrush(_theme.TextMuted), Padding = new Thickness(6, 0, 6, 0) };
            x.MouseLeftButtonUp += delegate { CloseModal(); };
            DockPanel.SetDock(x, Dock.Right);
            hd.Children.Add(x);
            hd.Children.Add(new TextBlock { Text = title, FontSize = 15.5, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(_theme.Text), VerticalAlignment = VerticalAlignment.Center });
            hdr.Child = hd;
            DockPanel.SetDock(hdr, Dock.Top);
            dp.Children.Add(hdr);

            if (footer != null)
            {
                Border ftr = new Border { Padding = new Thickness(20, 12, 20, 14), BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = new SolidColorBrush(_theme.Border), Child = footer };
                DockPanel.SetDock(ftr, Dock.Bottom);
                dp.Children.Add(ftr);
            }

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(20, 14, 20, 16), Content = body };
            dp.Children.Add(sv);
            _modalCard.Child = dp;

            _modalOverlay.BeginAnimation(UIElement.OpacityProperty, null);
            _modalOverlay.Visibility = Visibility.Visible;
            _modalOverlay.BeginAnimation(UIElement.OpacityProperty, GlassUi.MakeEase(0, 1, 180));
            TransformGroup mtg = new TransformGroup();
            ScaleTransform st = new ScaleTransform(0.92, 0.92);
            TranslateTransform mtr = new TranslateTransform(0, 14);
            mtg.Children.Add(st);
            mtg.Children.Add(mtr);
            _modalCard.RenderTransformOrigin = new Point(0.5, 0.5);
            _modalCard.RenderTransform = mtg;
            st.BeginAnimation(ScaleTransform.ScaleXProperty, GlassUi.MakeSpring(0.92, 1, 290, 0.32));
            st.BeginAnimation(ScaleTransform.ScaleYProperty, GlassUi.MakeSpring(0.92, 1, 290, 0.32));
            mtr.BeginAnimation(TranslateTransform.YProperty, GlassUi.MakeEase(14, 0, 260));
        }

        private void CloseModal()
        {
            DoubleAnimation fadeOut = GlassUi.MakeEaseIn(null, 0, 145);
            fadeOut.Completed += delegate
            {
                if (_modalOverlay.Opacity <= 0.02)
                    _modalOverlay.Visibility = Visibility.Collapsed;
            };
            _modalOverlay.BeginAnimation(UIElement.OpacityProperty, fadeOut);
            TransformGroup tg = _modalCard.RenderTransform as TransformGroup;
            if (tg != null && tg.Children.Count > 0 && tg.Children[0] is ScaleTransform)
            {
                ScaleTransform sc = (ScaleTransform)tg.Children[0];
                sc.BeginAnimation(ScaleTransform.ScaleXProperty, GlassUi.MakeEaseIn(null, 0.95, 145));
                sc.BeginAnimation(ScaleTransform.ScaleYProperty, GlassUi.MakeEaseIn(null, 0.95, 145));
            }
        }

        private void ShowBatchModal()
        {
            StackPanel sp = new StackPanel { Width = 460 };
            sp.Children.Add(new TextBlock { Text = Loc.T("Вставьте ссылки (по одной на строку):", "Paste URLs (one per line):"), Foreground = new SolidColorBrush(_theme.TextMuted), Margin = new Thickness(0, 0, 0, 8) });
            TextBox tb = MakeStyledTextBox("", "");
            tb.AcceptsReturn = true;
            tb.Height = 180;
            tb.VerticalContentAlignment = VerticalAlignment.Top;
            tb.TextWrapping = TextWrapping.NoWrap;
            sp.Children.Add(tb);

            StackPanel ftr = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            ftr.Children.Add(MakeGhostButton(Loc.T("Отмена", "Cancel"), CloseModal));
            Button go = MakeAccentButton(Loc.T("Скачать все", "Download All"), delegate
            {
                string[] lines = (tb.Text ?? "").Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                int added = 0;
                foreach (string line in lines)
                {
                    if (YtDlpService.IsValidUrl(line))
                    {
                        EnqueueUrl(line.Trim(), null, null, null);
                        added++;
                    }
                }
                CloseModal();
                ShowToast(Loc.T("Добавлено ссылок: ", "Queued links: ") + added, "success");
            });
            go.Margin = new Thickness(8, 0, 0, 0);
            ftr.Children.Add(go);
            OpenModal(Loc.T("Пакетная загрузка", "Batch Download"), sp, ftr);
        }

        private void ShowSettingsModal()
        {
            ShowSettingsModal(null, null, null, null, null, null, null, null, null, null, null, null);
        }

        private void ShowSettingsModal(
            string dDir, string dQ, string dC, string dBr, string dCk, string dTmpl, string dExtra,
            bool? dThumb, bool? dMeta, bool? dSb, bool? dPopup, bool? dOpen)
        {
            StackPanel sp = new StackPanel { Width = 548 };

            string curDir = dDir ?? _settings.DownloadDir;
            string curQ = dQ ?? _settings.Quality;
            string curC = dC ?? _settings.Container;
            string curBr = dBr ?? _settings.AudioBitrate;
            string curCk = dCk ?? _settings.CookiesBrowser;
            string curTmpl = dTmpl ?? _settings.FilenameTemplate;
            string curExtra = dExtra ?? _settings.CustomArgs;
            bool curThumb = dThumb.HasValue ? dThumb.Value : _settings.EmbedThumbnail;
            bool curMeta = dMeta.HasValue ? dMeta.Value : _settings.EmbedMetadata;
            bool curSb = dSb.HasValue ? dSb.Value : _settings.SponsorBlockRemove;
            bool curPopup = dPopup.HasValue ? dPopup.Value : _settings.ShowInstructionPopup;
            bool curOpen = dOpen.HasValue ? dOpen.Value : _settings.AutoOpenFolder;

            TextBox dirBox = MakeStyledTextBox(curDir, "");
            ComboBox qBox = GlassUi.MakeGlassComboBox(new string[] { "best", "2160p", "1440p", "1080p", "720p", "480p", "360p", "mp3", "m4a", "wav", "flac" }, curQ, _theme);
            ComboBox brBox = GlassUi.MakeGlassComboBox(new string[] { "320", "256", "192", "128" }, curBr, _theme);
            ComboBox cBox = GlassUi.MakeGlassComboBox(new string[] { "mp4", "mkv", "webm" }, curC, _theme);
            ComboBox ckBox = GlassUi.MakeGlassComboBox(new string[] { "none", "edge", "chrome", "firefox", "brave", "opera", "vivaldi" }, curCk, _theme);
            TextBox tmplBox = MakeStyledTextBox(curTmpl, "");
            TextBox extraBox = MakeStyledTextBox(curExtra, "--limit-rate 5M");
            Color okGreen = Color.FromRgb(48, 209, 88);
            GlassUi.GlassSwitchControl swThumb = new GlassUi.GlassSwitchControl(Loc.T("Встраивать обложку в файл", "Embed cover thumbnail"), curThumb, _theme, okGreen, null);
            GlassUi.GlassSwitchControl swMeta = new GlassUi.GlassSwitchControl(Loc.T("Встраивать метаданные (автор, название)", "Embed metadata (artist, title)"), curMeta, _theme, okGreen, null);
            GlassUi.GlassSwitchControl swSb = new GlassUi.GlassSwitchControl(Loc.T("Удалять рекламу (SponsorBlock)", "Remove sponsors (SponsorBlock)"), curSb, _theme, okGreen, null);
            GlassUi.GlassSwitchControl swPopup = new GlassUi.GlassSwitchControl(Loc.T("Показывать вылазящую плашку инструкции при запуске", "Show instruction pop-up banner on startup"), curPopup, _theme, okGreen, null);
            GlassUi.GlassSwitchControl swOpen = new GlassUi.GlassSwitchControl(Loc.T("Открывать папку после завершения", "Reveal file in Explorer when done"), curOpen, _theme, okGreen, null);

            // Language selector lives cleanly inside Settings (NOT crowding the main window header!)
            DockPanel langRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            GlassUi.GlassSegmentedSwitch langSw = new GlassUi.GlassSegmentedSwitch(
                "Русский",
                "English",
                Loc.IsEn ? 1 : 0,
                84,
                _theme,
                delegate (int idx)
                {
                    SwitchLanguage(idx == 1 ? "en" : "ru");
                    ShowSettingsModal(
                        dirBox.Text,
                        qBox.SelectedItem != null ? qBox.SelectedItem.ToString() : curQ,
                        cBox.SelectedItem != null ? cBox.SelectedItem.ToString() : curC,
                        brBox.SelectedItem != null ? brBox.SelectedItem.ToString() : curBr,
                        ckBox.SelectedItem != null ? ckBox.SelectedItem.ToString() : curCk,
                        tmplBox.Text,
                        extraBox.Text,
                        swThumb.IsChecked, swMeta.IsChecked, swSb.IsChecked, swPopup.IsChecked, swOpen.IsChecked);
                }
            );
            DockPanel.SetDock(langSw.Root, Dock.Right);
            langRow.Children.Add(langSw.Root);
            langRow.Children.Add(new TextBlock
            {
                Text = Loc.T("Язык интерфейса", "Interface language"),
                FontSize = 12.6,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(_theme.Text),
                VerticalAlignment = VerticalAlignment.Center
            });
            sp.Children.Add(langRow);

            sp.Children.Add(MakeFieldLabel(Loc.T("Папка сохранения по умолчанию", "Default download folder")));
            DockPanel dirRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            Button pickBtn = MakeGhostButton(Loc.T("Обзор...", "Browse..."), delegate
            {
                string picked = NativeDialogs.PickFolder(this, dirBox.Text, Loc.T("Выберите папку сохранения", "Select output folder"));
                if (!string.IsNullOrEmpty(picked)) dirBox.Text = picked;
            });
            pickBtn.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(pickBtn, Dock.Right);
            dirRow.Children.Add(pickBtn);
            dirRow.Children.Add(dirBox);
            sp.Children.Add(dirRow);

            Grid twoCol = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            twoCol.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            twoCol.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            twoCol.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel left = new StackPanel();
            left.Children.Add(MakeFieldLabel(Loc.T("Качество по умолчанию", "Default quality")));
            qBox.Margin = new Thickness(0, 0, 0, 6);
            left.Children.Add(qBox);
            left.Children.Add(MakeFieldLabel(Loc.T("Битрейт аудио", "Audio bitrate")));
            left.Children.Add(brBox);
            Grid.SetColumn(left, 0);
            twoCol.Children.Add(left);

            StackPanel right = new StackPanel();
            right.Children.Add(MakeFieldLabel(Loc.T("Контейнер видео", "Video container")));
            cBox.Margin = new Thickness(0, 0, 0, 6);
            right.Children.Add(cBox);
            right.Children.Add(MakeFieldLabel(Loc.T("Cookies браузера", "Browser cookies")));
            right.Children.Add(ckBox);
            Grid.SetColumn(right, 2);
            twoCol.Children.Add(right);
            sp.Children.Add(twoCol);

            sp.Children.Add(MakeFieldLabel(Loc.T("Шаблон имени файла", "Filename template")));
            tmplBox.Margin = new Thickness(0, 0, 0, 8);
            sp.Children.Add(tmplBox);

            sp.Children.Add(MakeFieldLabel(Loc.T("Доп. аргументы yt-dlp", "Extra yt-dlp arguments")));
            extraBox.Margin = new Thickness(0, 0, 0, 10);
            sp.Children.Add(extraBox);

            Border togglesCard = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(_theme.Border),
                Background = new SolidColorBrush(_theme.IsDark ? Color.FromArgb(20, 255, 255, 255) : Color.FromArgb(10, 0, 0, 0)),
                Padding = new Thickness(14, 4, 14, 4)
            };
            StackPanel tgStack = new StackPanel();
            tgStack.Children.Add(swThumb.Root);
            tgStack.Children.Add(MakeMenuSep());
            tgStack.Children.Add(swMeta.Root);
            tgStack.Children.Add(MakeMenuSep());
            tgStack.Children.Add(swSb.Root);
            tgStack.Children.Add(MakeMenuSep());
            tgStack.Children.Add(swPopup.Root);
            tgStack.Children.Add(MakeMenuSep());
            tgStack.Children.Add(swOpen.Root);
            togglesCard.Child = tgStack;
            sp.Children.Add(togglesCard);

            StackPanel ftr = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            ftr.Children.Add(MakeGhostButton(Loc.T("Отмена", "Cancel"), CloseModal));
            Button save = MakeAccentButton(Loc.T("Сохранить", "Save"), delegate
            {
                if (!string.IsNullOrEmpty(dirBox.Text)) Storage.AddRecentDir(_settings, dirBox.Text);
                if (qBox.SelectedItem != null) _settings.Quality = qBox.SelectedItem.ToString();
                if (cBox.SelectedItem != null) _settings.Container = cBox.SelectedItem.ToString();
                if (brBox.SelectedItem != null) _settings.AudioBitrate = brBox.SelectedItem.ToString();
                if (ckBox.SelectedItem != null) _settings.CookiesBrowser = ckBox.SelectedItem.ToString();
                _settings.FilenameTemplate = string.IsNullOrEmpty(tmplBox.Text) ? "%(title).150s [%(id)s].%(ext)s" : tmplBox.Text.Trim();
                _settings.CustomArgs = (extraBox.Text ?? "").Trim();
                _settings.EmbedThumbnail = swThumb.IsChecked;
                _settings.EmbedMetadata = swMeta.IsChecked;
                _settings.SponsorBlockRemove = swSb.IsChecked;
                _settings.ShowInstructionPopup = swPopup.IsChecked;
                _settings.AutoOpenFolder = swOpen.IsChecked;
                Storage.SaveSettings(_settings);
                SyncDraftFromSettings();
                UpdateLocalizedTexts();
                RefreshInlineToolStates();
                RenderDraftChips();
                if (_chkShowPopupStartup != null) _chkShowPopupStartup.SetValue(_settings.ShowInstructionPopup, false);
                CloseModal();
                ShowToast(Loc.T("Настройки сохранены", "Settings saved"), "success");
            });
            save.Margin = new Thickness(8, 0, 0, 0);
            ftr.Children.Add(save);
            OpenModal(Loc.T("Настройки PulseDrop", "PulseDrop Settings"), sp, ftr);
        }

        private void ShowPreviewModal(string url)
        {
            string clean = (url ?? "").Trim();
            if (!YtDlpService.IsValidUrl(clean))
            {
                ShowToast(Loc.T("Введите корректную ссылку для предпросмотра", "Enter a valid URL to preview"), "warn");
                _urlInput.Focus();
                return;
            }
            TextBlock loading = new TextBlock { Text = Loc.T("Загружаю информацию через yt-dlp...", "Fetching video metadata via yt-dlp..."), Foreground = new SolidColorBrush(_theme.TextMuted), Margin = new Thickness(0, 24, 0, 24), HorizontalAlignment = HorizontalAlignment.Center };
            OpenModal(Loc.T("Предпросмотр видео", "Video Preview"), loading, MakeGhostButton(Loc.T("Закрыть", "Close"), CloseModal));

            Thread t = new Thread(delegate ()
            {
                try
                {
                    VideoInfo info = _service.FetchVideoInfo(clean);
                    Dispatcher.BeginInvoke(new Action(delegate ()
                    {
                        StackPanel sp = new StackPanel { Width = 580 };
                        Grid top = new Grid();
                        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
                        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
                        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                        Border thWrap = new Border { Height = 124, CornerRadius = new CornerRadius(10), Background = new SolidColorBrush(_theme.BgElevated), ClipToBounds = true };
                        if (!string.IsNullOrEmpty(info.Thumbnail))
                        {
                            try
                            {
                                Image im = new Image { Stretch = Stretch.UniformToFill, Source = new BitmapImage(new Uri(info.Thumbnail, UriKind.Absolute)) };
                                thWrap.Child = im;
                            }
                            catch { }
                        }
                        Grid.SetColumn(thWrap, 0);
                        top.Children.Add(thWrap);

                        StackPanel meta = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                        meta.Children.Add(new TextBlock { Text = info.Title, FontSize = 14.5, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(_theme.Text), TextWrapping = TextWrapping.Wrap });
                        meta.Children.Add(new TextBlock { Text = info.Uploader + (!string.IsNullOrEmpty(info.Duration) ? ("  ·  " + info.Duration) : ""), FontSize = 12, Foreground = new SolidColorBrush(_theme.TextMuted), Margin = new Thickness(0, 6, 0, 12) });
                        WrapPanel quick = new WrapPanel();
                        quick.Children.Add(MakeAccentButton(Loc.T("Скачать (", "Download (") + _draftQuality + ")", delegate { CloseModal(); EnqueueUrl(info.WebpageUrl, null, null, info); }));
                        Button mp3Btn = MakeGhostButton("MP3", delegate { CloseModal(); EnqueueUrl(info.WebpageUrl, "mp3", null, info); });
                        mp3Btn.Margin = new Thickness(8, 0, 0, 0);
                        quick.Children.Add(mp3Btn);
                        meta.Children.Add(quick);
                        Grid.SetColumn(meta, 2);
                        top.Children.Add(meta);
                        sp.Children.Add(top);

                        sp.Children.Add(new TextBlock { Text = Loc.T("ДОСТУПНЫЕ ФОРМАТЫ", "AVAILABLE FORMATS"), FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(_theme.TextDim), Margin = new Thickness(0, 16, 0, 8) });
                        WrapPanel fmtWrap = new WrapPanel();
                        foreach (VideoFormatInfo f in info.Formats)
                        {
                            VideoFormatInfo fi = f;
                            Border fb = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(_theme.BorderStrong), Background = new SolidColorBrush(_theme.BgElevated), Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 0, 8, 8), MinWidth = 125, Cursor = Cursors.Hand };
                            StackPanel fsp = new StackPanel();
                            fsp.Children.Add(new TextBlock { Text = fi.Resolution + " " + fi.Ext.ToUpperInvariant(), FontWeight = FontWeights.Bold, FontSize = 12, Foreground = new SolidColorBrush(_theme.Text) });
                            fsp.Children.Add(new TextBlock { Text = (!string.IsNullOrEmpty(fi.Fps) ? (fi.Fps + " fps · ") : "") + fi.SizeText, FontSize = 10.5, Foreground = new SolidColorBrush(_theme.TextDim) });
                            fb.Child = fsp;
                            fb.MouseLeftButtonUp += delegate { CloseModal(); EnqueueUrl(info.WebpageUrl, fi.Resolution, fi.FormatId, info); };
                            fmtWrap.Children.Add(fb);
                        }
                        sp.Children.Add(fmtWrap);
                        OpenModal(Loc.T("Предпросмотр видео", "Video Preview"), sp, MakeGhostButton(Loc.T("Закрыть", "Close"), CloseModal));
                    }));
                }
                catch (Exception ex)
                {
                    Dispatcher.BeginInvoke(new Action(delegate ()
                    {
                        TextBlock err = new TextBlock { Text = ex.Message, Foreground = new SolidColorBrush(_theme.Danger), TextWrapping = TextWrapping.Wrap, MaxWidth = 460 };
                        OpenModal(Loc.T("Ошибка предпросмотра", "Preview Error"), err, MakeGhostButton(Loc.T("Закрыть", "Close"), CloseModal));
                    }));
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        private void ShowChangelogModal()
        {
            StackPanel sp = new StackPanel { Width = 460 };
            sp.Children.Add(new TextBlock { Text = "PulseDrop v" + AppInfo.Version + " — 2026-12-26", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(_theme.AccentBright), Margin = new Thickness(0, 0, 0, 10) });
            string[] items = Loc.IsEn
                ? new string[] {
                    "• Native C# WPF desktop app with dark glass & animated ambient glows",
                    "• Live RU | EN language switcher & Dark / Light themes",
                    "• Auto-peeking clickable Instruction Banner + slide-out Guide Drawer with spotlight ring",
                    "• Modern Windows folder picker pill with quick presets & recent folders",
                    "• Deep yt-dlp & FFmpeg auto-discovery + 1-click HTTPS installer (no winget)",
                    "• Time trimming, CC subtitles, playlists, SponsorBlock, RSS feeds & live console",
                    "• Smart SHA-256 open-source updater & personal file protection"
                }
                : new string[] {
                    "• Нативное C# WPF приложение в тёмном стеклянном стиле с плавными анимациями",
                    "• Живое переключение RU | EN и тёмная / светлая темы без перезапуска",
                    "• Вылазящая кликабельная плашка с инструкцией + выдвижная панель с подсветкой кнопок",
                    "• Современный выбор папки Windows + быстрые пресеты и недавние папки",
                    "• Глубокий автопоиск yt-dlp и FFmpeg + прямая установка по HTTPS в 1 клик (без winget)",
                    "• Обрезка по таймкодам, субтитры CC, плейлисты, SponsorBlock, RSS и консоль логов",
                    "• Умный open-source апдейтер с проверкой SHA-256 и защитой личных файлов"
                };
            foreach (string it in items)
                sp.Children.Add(new TextBlock { Text = it, FontSize = 12.4, Foreground = new SolidColorBrush(_theme.TextMuted), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });

            StackPanel ftr = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            ftr.Children.Add(MakeGhostButton(Loc.T("Сайт проекта ↗", "Website ↗"), delegate { NativeDialogs.OpenUrl(AppInfo.SiteUrl); }));
            Button ok = MakeAccentButton(Loc.T("Понятно", "Got it"), CloseModal);
            ok.Margin = new Thickness(8, 0, 0, 0);
            ftr.Children.Add(ok);
            OpenModal(Loc.T("О программе и изменениях", "About & Changelog"), sp, ftr);
        }

        private CancellationTokenSource _toolCts;

        private void ShowToolsInstallerModal(bool autoDownload)
        {
            ToolStatus st = _service.RefreshTools();
            StackPanel sp = new StackPanel { Width = 540 };
            sp.Children.Add(new TextBlock
            {
                Text = Loc.T(
                    "Найдено компонентов: " + st.ReadyCount + " из 4. Всё скачивается напрямую по HTTPS без winget и прав администратора.",
                    "Components detected: " + st.ReadyCount + " / 4. Direct HTTPS downloads with no winget or admin rights."
                ),
                FontSize = 12,
                Foreground = new SolidColorBrush(_theme.TextMuted),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            });

            StackPanel cards = new StackPanel();
            cards.Children.Add(MakeComponentRow(
                "yt-dlp.exe",
                Loc.T("Движок загрузки YouTube и 1000+ сайтов", "Core downloader for YouTube & 1000+ sites"),
                st.YtDlpReady,
                st.YtDlpReady ? (st.YtDlpVersion + " · " + st.YtDlpPath) : Loc.T("Не найден", "Not found")
            ));
            cards.Children.Add(MakeComponentRow(
                "ffmpeg.exe",
                Loc.T("Склейка 1080p/4K видео + звука, обрезка и MP3", "Merge 1080p/4K video+audio, trim & MP3 convert"),
                st.FfmpegReady,
                st.FfmpegReady ? st.FfmpegPath : Loc.T("Не найден", "Not found")
            ));
            cards.Children.Add(MakeComponentRow(
                "ffprobe.exe",
                Loc.T("Анализ видео/аудио потоков и метаданных", "Stream inspection & duration metadata"),
                st.FfprobeReady,
                st.FfprobeReady ? st.FfprobePath : Loc.T("Не найден (ставится вместе с FFmpeg)", "Not found (bundled with FFmpeg)")
            ));
            string jsLabel = st.JsRuntimeReady ? (st.JsRuntimeName.ToUpperInvariant() + " (" + st.JsRuntimeVersion + ")") : "Deno / Node.js";
            cards.Children.Add(MakeComponentRow(
                "YouTube JS Runtime · " + jsLabel,
                Loc.T("Нужен yt-dlp для расшифровки YouTube JS-защиты", "Required by yt-dlp to solve YouTube JS challenges"),
                st.JsRuntimeReady,
                st.JsRuntimeReady ? st.JsRuntimePath : Loc.T("Не найден — установится Deno", "Not found — will install Deno")
            ));
            sp.Children.Add(cards);

            ProgressBar pb = new ProgressBar { Height = 8, Minimum = 0, Maximum = 100, Value = 0, Foreground = new SolidColorBrush(_theme.AccentBright), Background = new SolidColorBrush(_theme.BgElevated), Visibility = Visibility.Collapsed, Margin = new Thickness(0, 10, 0, 5) };
            TextBlock progText = new TextBlock { FontSize = 11.5, Foreground = new SolidColorBrush(_theme.TextMuted) };
            sp.Children.Add(pb);
            sp.Children.Add(progText);

            StackPanel ftr = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button cancelBtn = MakeGhostButton(Loc.T("Закрыть", "Close"), delegate
            {
                if (_toolCts != null) _toolCts.Cancel();
                CloseModal();
            });
            ftr.Children.Add(cancelBtn);

            if (st.MissingCount > 0)
            {
                bool busy = ToolLocator.IsInstalling;
                Button dlAll = MakeAccentButton(
                    busy
                        ? Loc.T("Загрузка выполняется...", "Downloading...")
                        : Loc.T("Установить всё недостающее (" + st.MissingCount + ")", "Install All Missing (" + st.MissingCount + ")"),
                    null
                );
                dlAll.Margin = new Thickness(8, 0, 0, 0);
                dlAll.IsEnabled = !busy;
                if (busy)
                {
                    pb.Visibility = Visibility.Visible;
                    pb.IsIndeterminate = true;
                    progText.Text = Loc.T("Идёт установка компонентов в фоне — подождите немного...", "Installing components in background — please wait...");
                }
                dlAll.Click += delegate
                {
                    if (ToolLocator.IsInstalling)
                    {
                        ShowToast(Loc.T("Загрузка уже идёт...", "Download already running..."), "warn");
                        return;
                    }
                    _toolCts = new CancellationTokenSource();
                    pb.Visibility = Visibility.Visible;
                    pb.IsIndeterminate = false;
                    dlAll.IsEnabled = false;
                    dlAll.Content = Loc.T("Загрузка...", "Downloading...");
                    Thread t = new Thread(delegate ()
                    {
                        try
                        {
                            ToolLocator.DownloadAllMissing(st, delegate (double pct, string txt)
                            {
                                Dispatcher.BeginInvoke(new Action(delegate () { pb.Value = pct; progText.Text = txt; }));
                            }, _toolCts.Token);
                            _service.RefreshTools();
                            Dispatcher.BeginInvoke(new Action(delegate ()
                            {
                                ShowToast(Loc.T("Все компоненты установлены!", "All components installed!"), "success");
                                ShowToolsInstallerModal(false);
                            }));
                        }
                        catch (Exception ex)
                        {
                            Dispatcher.BeginInvoke(new Action(delegate ()
                            {
                                progText.Text = ex.Message;
                                dlAll.IsEnabled = true;
                                dlAll.Content = Loc.T("Повторить установку", "Retry install");
                            }));
                        }
                    });
                    t.IsBackground = true;
                    t.Start();
                };
                ftr.Children.Add(dlAll);
            }
            else
            {
                Button updYt = MakeAccentButton(Loc.T("Обновить yt-dlp", "Update yt-dlp"), null);
                updYt.Margin = new Thickness(8, 0, 0, 0);
                updYt.Click += delegate
                {
                    _toolCts = new CancellationTokenSource();
                    pb.Visibility = Visibility.Visible;
                    updYt.IsEnabled = false;
                    Thread t = new Thread(delegate ()
                    {
                        try
                        {
                            ToolLocator.DownloadYtDlp(delegate (double pct, string txt)
                            {
                                Dispatcher.BeginInvoke(new Action(delegate () { pb.Value = pct; progText.Text = txt; }));
                            }, _toolCts.Token);
                            _service.RefreshTools();
                            Dispatcher.BeginInvoke(new Action(delegate ()
                            {
                                ShowToast(Loc.T("yt-dlp обновлён!", "yt-dlp updated!"), "success");
                                ShowToolsInstallerModal(false);
                            }));
                        }
                        catch (Exception ex)
                        {
                            Dispatcher.BeginInvoke(new Action(delegate () { progText.Text = ex.Message; updYt.IsEnabled = true; }));
                        }
                    });
                    t.IsBackground = true;
                    t.Start();
                };
                ftr.Children.Add(updYt);
            }

            Button rescan = MakeGhostButton(Loc.T("Перепроверить", "Rescan"), delegate { ShowToolsInstallerModal(false); });
            rescan.Margin = new Thickness(8, 0, 0, 0);
            ftr.Children.Add(rescan);

            OpenModal(Loc.T("Компоненты приложения", "App Components"), sp, ftr);
        }

        private Border MakeComponentRow(string name, string desc, bool ok, string detail)
        {
            Border row = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(ok ? Color.FromArgb(90, 52, 211, 153) : Color.FromArgb(110, 251, 191, 36)),
                Background = new SolidColorBrush(ok ? Color.FromArgb(18, 52, 211, 153) : Color.FromArgb(18, 251, 191, 36)),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 0, 8)
            };
            DockPanel dp = new DockPanel();
            Border badge = new Border
            {
                Width = 26,
                Height = 26,
                CornerRadius = new CornerRadius(13),
                Background = new SolidColorBrush(ok ? Color.FromArgb(40, 52, 211, 153) : Color.FromArgb(45, 251, 191, 36)),
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            badge.Child = new TextBlock { Text = ok ? "✓" : "!", FontSize = 13, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(ok ? _theme.Success : _theme.Warn), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(badge, Dock.Left);
            dp.Children.Add(badge);

            StackPanel info = new StackPanel();
            info.Children.Add(new TextBlock { Text = name, FontSize = 12.8, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(_theme.Text) });
            info.Children.Add(new TextBlock { Text = desc, FontSize = 11.2, Foreground = new SolidColorBrush(_theme.TextMuted) });
            info.Children.Add(new TextBlock { Text = detail, FontSize = 10.6, FontFamily = new FontFamily("Consolas"), Foreground = new SolidColorBrush(_theme.TextDim), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) });
            dp.Children.Add(info);
            row.Child = dp;
            return row;
        }

        private void ShowAppUpdateModal()
        {
            TextBlock status = new TextBlock { Text = Loc.T("Проверяю manifest.json на GitHub Pages...", "Checking manifest.json on GitHub Pages..."), Foreground = new SolidColorBrush(_theme.TextMuted) };
            OpenModal(Loc.T("Обновления PulseDrop", "PulseDrop Updates"), status, MakeGhostButton(Loc.T("Закрыть", "Close"), CloseModal));

            Thread t = new Thread(delegate ()
            {
                try
                {
                    AppManifest m = UpdaterCore.FetchOnlineManifest(AppInfo.ManifestUrl);
                    bool newer = UpdaterCore.IsNewerVersion(m.version, AppInfo.Version);
                    Dispatcher.BeginInvoke(new Action(delegate ()
                    {
                        StackPanel sp = new StackPanel { Width = 440 };
                        sp.Children.Add(new TextBlock
                        {
                            Text = newer
                                ? Loc.T("Доступна новая версия v" + m.version + "!", "New version v" + m.version + " is available!")
                                : Loc.T("У вас последняя версия (v" + AppInfo.Version + ").", "You have the latest version (v" + AppInfo.Version + ")."),
                            FontSize = 14,
                            FontWeight = FontWeights.Bold,
                            Foreground = new SolidColorBrush(newer ? _theme.AccentBright : _theme.Success),
                            Margin = new Thickness(0, 0, 0, 8)
                        });
                        List<string> notes = Loc.IsEn && m.notes_en != null && m.notes_en.Count > 0 ? m.notes_en : m.notes;
                        if (notes != null)
                            foreach (string n in notes)
                                sp.Children.Add(new TextBlock { Text = "• " + n, FontSize = 12, Foreground = new SolidColorBrush(_theme.TextMuted), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) });
                        StackPanel ftr = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                        ftr.Children.Add(MakeGhostButton(Loc.T("Закрыть", "Close"), CloseModal));
                        if (newer && !string.IsNullOrEmpty(m.installerUrl))
                        {
                            Button dl = MakeAccentButton(Loc.T("Скачать обновление", "Download Update"), delegate { NativeDialogs.OpenUrl(m.installerUrl); CloseModal(); });
                            dl.Margin = new Thickness(8, 0, 0, 0);
                            ftr.Children.Add(dl);
                        }
                        OpenModal(Loc.T("Обновления PulseDrop", "PulseDrop Updates"), sp, ftr);
                    }));
                }
                catch (Exception ex)
                {
                    Dispatcher.BeginInvoke(new Action(delegate ()
                    {
                        status.Text = Loc.T("Не удалось проверить обновления: ", "Could not check updates: ") + ex.Message;
                        status.Foreground = new SolidColorBrush(_theme.Warn);
                    }));
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        /* ==================== RENDERING & ACTIONS ==================== */
        private void SwitchView(string view)
        {
            _activeView = view;
            _gridScroll.Visibility = view == "grid" ? Visibility.Visible : Visibility.Collapsed;
            _listScroll.Visibility = view == "list" ? Visibility.Visible : Visibility.Collapsed;
            _feedsView.Visibility = view == "feeds" ? Visibility.Visible : Visibility.Collapsed;
            _consoleView.Visibility = view == "console" ? Visibility.Visible : Visibility.Collapsed;

            UIElement target = view == "grid" ? (UIElement)_gridScroll : view == "list" ? (UIElement)_listScroll : view == "feeds" ? (UIElement)_feedsView : (UIElement)_consoleView;
            TranslateTransform tr = new TranslateTransform(0, 10);
            target.RenderTransform = tr;
            target.BeginAnimation(OpacityProperty, new DoubleAnimation(0.35, 1, TimeSpan.FromMilliseconds(200)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            tr.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            ApplyThemeVisuals();
            if (view == "console") _consoleScroll.ScrollToEnd();
        }

        private void ToggleFilterBar()
        {
            bool open = _filterBar.Visibility == Visibility.Visible;
            _filterBar.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
            if (!open) _filterInput.Focus();
            ApplyThemeVisuals();
        }

        private void PickDownloadFolder()
        {
            string picked = NativeDialogs.PickFolder(this, _settings.DownloadDir, Loc.T("Выберите папку для сохранения видео", "Choose video download folder"));
            if (!string.IsNullOrEmpty(picked)) ApplyDownloadDir(picked);
        }

        private void ApplyDownloadDir(string dir)
        {
            Storage.AddRecentDir(_settings, dir);
            _folderPathText.Text = _settings.DownloadDir;
            ShowToast(Loc.T("Папка сохранена: ", "Folder updated: ") + _settings.DownloadDir, "success");
        }

        private void PasteFromClipboard()
        {
            try
            {
                if (Clipboard.ContainsText())
                {
                    _urlInput.Text = Clipboard.GetText().Trim();
                    _urlInput.Focus();
                    _urlInput.CaretIndex = _urlInput.Text.Length;
                    ShowToast(Loc.T("Ссылка вставлена", "Link pasted"), "info");
                }
            }
            catch { }
        }

        private void SubmitUrlInput()
        {
            string raw = (_urlInput.Text ?? "").Trim();
            if (!YtDlpService.IsValidUrl(raw))
            {
                GlassUi.ShakeElement(_urlBarBorder);
                _urlInput.Focus();
                ShowToast(Loc.T("Вставьте корректную ссылку http:// или https://", "Paste a valid http:// or https:// link"), "warn");
                return;
            }
            EnqueueUrl(raw, null, null, null);
            _urlInput.Text = "";
        }

        private void EnqueueUrl(string url, string qualityOverride, string formatId, VideoInfo meta)
        {
            DownloadTask task = new DownloadTask();
            task.Url = url;
            task.Title = meta != null && !string.IsNullOrEmpty(meta.Title) ? meta.Title : url;
            task.Uploader = meta != null ? meta.Uploader : "";
            task.Duration = meta != null ? meta.Duration : "";
            task.Thumbnail = meta != null ? meta.Thumbnail : "";
            task.Quality = !string.IsNullOrEmpty(qualityOverride) ? qualityOverride : _draftQuality;
            task.Container = _draftContainer;
            task.FormatId = formatId ?? "";
            task.Subtitles = _draftSubtitles;
            task.PlaylistMode = _draftPlaylist;
            task.EmbedThumbnail = _draftEmbedThumb;
            task.EmbedMetadata = _draftEmbedMeta;
            task.SaveThumbnail = _draftSaveThumb;
            task.SponsorBlockRemove = _draftSponsorBlock;
            task.TrimStart = _draftTrimStart;
            task.TrimEnd = _draftTrimEnd;
            task.CookiesBrowser = _draftCookies;
            task.DownloadDir = _settings.DownloadDir;

            _tasks.Insert(0, task);
            Storage.SaveHistory(_tasks);
            _service.Enqueue(task);
            RenderTasks();
            if (_activeView == "feeds" || _activeView == "console") SwitchView("grid");
            ShowToast(Loc.T("Добавлено в очередь!", "Added to queue!"), "success");
        }

        private void RetryFailedTasks()
        {
            int count = 0;
            foreach (DownloadTask t in _tasks)
            {
                if (t.Status == "error" || t.Status == "cancelled")
                {
                    _service.Enqueue(t);
                    count++;
                }
            }
            ShowToast(Loc.T("Повторно запущено: ", "Retried: ") + count, "info");
        }

        private void CancelAllTasks()
        {
            int count = 0;
            foreach (DownloadTask t in _tasks)
            {
                if (t.Status == "queued" || t.Status == "downloading" || t.Status == "processing")
                {
                    _service.Cancel(t);
                    count++;
                }
            }
            Storage.SaveHistory(_tasks);
            RenderTasks();
            ShowToast(Loc.T("Отменено: ", "Cancelled: ") + count, "warn");
        }

        private void OnTaskUpdated(DownloadTask task)
        {
            Dispatcher.BeginInvoke(new Action(delegate ()
            {
                Storage.SaveHistory(_tasks);
                RenderTasks();
            }));
        }

        private void OnLogAdded(LogEntry entry)
        {
            Dispatcher.BeginInvoke(new Action(delegate ()
            {
                _logs.Add(entry);
                if (_logs.Count > 500) _logs.RemoveAt(0);
                AppendLogLine(entry);
            }));
        }

        private void OnToolsUpdated(ToolStatus st)
        {
            Dispatcher.BeginInvoke(new Action(delegate () { UpdateToolsBadge(st); }));
        }

        private void UpdateToolsBadge(ToolStatus st)
        {
            if (st == null) return;
            if (st.YtDlpReady)
            {
                string extra = st.JsRuntimeReady ? (" · " + st.JsRuntimeName) : "";
                _statusYtDlpText.Text = "yt-dlp " + st.YtDlpVersion + extra + " · " + st.ReadyCount + "/4";
                _statusCheckGlyph.Text = st.AllReady ? "✓" : st.ReadyCount.ToString();
                _statusCheckGlyph.FontSize = st.AllReady ? 12 : 10.5;
                _statusCheckGlyph.Foreground = new SolidColorBrush(st.AllReady ? _theme.Success : _theme.Warn);
                _statusCheckDot.Background = new SolidColorBrush(st.AllReady ? Color.FromArgb(30, 52, 211, 153) : Color.FromArgb(30, 251, 191, 36));
            }
            else
            {
                _statusYtDlpText.Text = Loc.T("Компоненты: " + st.ReadyCount + "/4 — нажмите для установки", "Components: " + st.ReadyCount + "/4 — click to install");
                _statusCheckGlyph.Text = "!";
                _statusCheckGlyph.FontSize = 12;
                _statusCheckGlyph.Foreground = new SolidColorBrush(_theme.Danger);
                _statusCheckDot.Background = new SolidColorBrush(Color.FromArgb(35, 248, 113, 113));
            }
            _ffmpegBadge.BorderBrush = new SolidColorBrush(st.AllReady ? Color.FromArgb(110, 52, 211, 153) : Color.FromArgb(120, 251, 191, 36));
            _ffmpegBadge.Background = new SolidColorBrush(st.AllReady ? Color.FromArgb(24, 52, 211, 153) : Color.FromArgb(24, 251, 191, 36));
            _ffmpegBadgeText.Foreground = new SolidColorBrush(st.AllReady ? _theme.Success : _theme.Warn);
            _ffmpegBadgeText.Text = Loc.T("Компоненты " + st.ReadyCount + "/4", "Tools " + st.ReadyCount + "/4");
        }

        private void RenderTasks()
        {
            int active = 0, done = 0, err = 0;
            foreach (DownloadTask t in _tasks)
            {
                if (t.Status == "queued" || t.Status == "downloading" || t.Status == "processing") active++;
                else if (t.Status == "completed") done++;
                else if (t.Status == "error") err++;
            }
            _statActive.Text = Loc.T("Активных: ", "Active: ") + active;
            _statDone.Text = Loc.T("Готово: ", "Done: ") + done;
            _statErr.Text = Loc.T("Ошибок: ", "Errors: ") + err;
            _statErr.Visibility = err > 0 ? Visibility.Visible : Visibility.Collapsed;

            _emptyStatePanel.Visibility = _tasks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            _downloadsGridPanel.Children.Clear();
            _downloadsListPanel.Children.Clear();

            string q = (_filterText ?? "").Trim().ToLowerInvariant();
            foreach (DownloadTask t in _tasks)
            {
                if (_filterStatus == "active" && !(t.Status == "queued" || t.Status == "downloading" || t.Status == "processing")) continue;
                if (_filterStatus == "completed" && t.Status != "completed") continue;
                if (_filterStatus == "error" && !(t.Status == "error" || t.Status == "cancelled")) continue;
                if (!string.IsNullOrEmpty(q))
                {
                    string hay = ((t.Title ?? "") + " " + (t.Uploader ?? "") + " " + (t.Url ?? "")).ToLowerInvariant();
                    if (hay.IndexOf(q, StringComparison.Ordinal) < 0) continue;
                }
                _downloadsGridPanel.Children.Add(BuildTaskCard(t));
                _downloadsListPanel.Children.Add(BuildTaskRow(t));
            }
        }

        private Border BuildTaskCard(DownloadTask t)
        {
            Border card = new Border
            {
                Width = 288,
                Margin = new Thickness(0, 0, 16, 16),
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(t.Status == "completed" ? Color.FromArgb(95, 52, 211, 153) : t.Status == "error" ? Color.FromArgb(120, 248, 113, 113) : _theme.Border),
                Background = new SolidColorBrush(_theme.BgSurface),
                ClipToBounds = true
            };
            StackPanel sp = new StackPanel();
            Grid th = new Grid { Height = 152, Background = new SolidColorBrush(_theme.BgElevated) };
            if (!string.IsNullOrEmpty(t.Thumbnail))
            {
                try { th.Children.Add(new Image { Source = new BitmapImage(new Uri(t.Thumbnail, UriKind.Absolute)), Stretch = Stretch.UniformToFill }); } catch { }
            }
            else
            {
                th.Children.Add(new TextBlock { Text = t.IsAudio ? "AUDIO" : "VIDEO", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(_theme.TextDim), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            }
            Border qBadge = new Border { CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(Color.FromArgb(215, 18, 17, 24)), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(_theme.AccentBright), Padding = new Thickness(6, 2, 6, 2), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8) };
            qBadge.Child = new TextBlock { Text = (t.Quality ?? "1080p").ToUpperInvariant(), FontSize = 10, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(_theme.AccentBright) };
            th.Children.Add(qBadge);
            if (!string.IsNullOrEmpty(t.Duration))
            {
                Border dBadge = new Border { CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(Color.FromArgb(215, 12, 12, 16)), Padding = new Thickness(5, 1, 5, 1), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(8) };
                dBadge.Child = new TextBlock { Text = t.Duration, FontSize = 10, FontFamily = new FontFamily("Consolas"), Foreground = Brushes.White };
                th.Children.Add(dBadge);
            }
            sp.Children.Add(th);

            StackPanel body = new StackPanel { Margin = new Thickness(11, 10, 11, 10) };
            body.Children.Add(new TextBlock { Text = t.Title, FontSize = 12.6, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(_theme.Text), TextWrapping = TextWrapping.Wrap, MaxHeight = 36, TextTrimming = TextTrimming.CharacterEllipsis });
            body.Children.Add(new TextBlock { Text = !string.IsNullOrEmpty(t.Uploader) ? t.Uploader : t.Url, FontSize = 11, Foreground = new SolidColorBrush(_theme.TextDim), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 3, 0, 7) });

            ProgressBar pb = new ProgressBar { Height = 5, Minimum = 0, Maximum = 100, Value = t.Progress, Background = new SolidColorBrush(_theme.BgElevated), Foreground = new SolidColorBrush(t.Status == "completed" ? _theme.Success : t.Status == "error" ? _theme.Danger : _theme.AccentBright), BorderThickness = new Thickness(0) };
            body.Children.Add(pb);

            string stats = t.Status == "downloading"
                ? (Math.Round(t.Progress) + "%" + (!string.IsNullOrEmpty(t.Speed) ? (" · " + t.Speed) : "") + (!string.IsNullOrEmpty(t.Eta) ? (" · " + t.Eta) : ""))
                : (t.Status == "completed" && !string.IsNullOrEmpty(t.SizeText) ? (Loc.T("Готово · ", "Done · ") + t.SizeText) : t.StatusText);
            body.Children.Add(new TextBlock { Text = stats, FontSize = 10.8, Foreground = new SolidColorBrush(_theme.TextMuted), Margin = new Thickness(0, 5, 0, 6) });
            if (!string.IsNullOrEmpty(t.Error))
                body.Children.Add(new TextBlock { Text = t.Error, FontSize = 10.5, Foreground = new SolidColorBrush(_theme.Danger), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });

            WrapPanel acts = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
            if (t.Status == "completed")
            {
                acts.Children.Add(MakeCardBtn(Loc.T("Открыть", "Open"), true, delegate { NativeDialogs.OpenFile(t.FilePath); }));
                acts.Children.Add(MakeCardBtn(Loc.T("В папке", "Show"), false, delegate { NativeDialogs.RevealFile(t.FilePath, t.DownloadDir); }));
            }
            else if (t.Status == "queued" || t.Status == "downloading" || t.Status == "processing")
            {
                acts.Children.Add(MakeCardBtn(Loc.T("Отмена", "Cancel"), false, delegate { _service.Cancel(t); }));
            }
            else
            {
                acts.Children.Add(MakeCardBtn(Loc.T("Повтор", "Retry"), true, delegate { _service.Enqueue(t); }));
            }
            acts.Children.Add(MakeCardBtn("×", false, delegate
            {
                _service.Cancel(t);
                _tasks.Remove(t);
                Storage.SaveHistory(_tasks);
                RenderTasks();
            }));
            body.Children.Add(acts);
            sp.Children.Add(body);
            card.Child = sp;
            return card;
        }

        private Border BuildTaskRow(DownloadTask t)
        {
            Border row = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(_theme.Border),
                Background = new SolidColorBrush(_theme.BgSurface),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 0, 8)
            };
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel info = new StackPanel();
            info.Children.Add(new TextBlock { Text = t.Title, FontWeight = FontWeights.SemiBold, FontSize = 12.6, Foreground = new SolidColorBrush(_theme.Text), TextTrimming = TextTrimming.CharacterEllipsis });
            info.Children.Add(new TextBlock { Text = (t.Quality ?? "1080p") + " · " + (!string.IsNullOrEmpty(t.Uploader) ? t.Uploader : t.Url), FontSize = 11, Foreground = new SolidColorBrush(_theme.TextDim), TextTrimming = TextTrimming.CharacterEllipsis });
            Grid.SetColumn(info, 0);
            g.Children.Add(info);

            StackPanel pr = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 12, 0) };
            pr.Children.Add(new ProgressBar { Height = 5, Minimum = 0, Maximum = 100, Value = t.Progress, Background = new SolidColorBrush(_theme.BgElevated), Foreground = new SolidColorBrush(t.Status == "completed" ? _theme.Success : t.Status == "error" ? _theme.Danger : _theme.AccentBright), BorderThickness = new Thickness(0) });
            pr.Children.Add(new TextBlock { Text = t.StatusText, FontSize = 10.5, Foreground = new SolidColorBrush(_theme.TextMuted), Margin = new Thickness(0, 3, 0, 0) });
            Grid.SetColumn(pr, 1);
            g.Children.Add(pr);

            StackPanel acts = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            if (t.Status == "completed") acts.Children.Add(MakeCardBtn(Loc.T("Открыть", "Open"), true, delegate { NativeDialogs.OpenFile(t.FilePath); }));
            else if (t.Status == "error" || t.Status == "cancelled") acts.Children.Add(MakeCardBtn(Loc.T("Повтор", "Retry"), true, delegate { _service.Enqueue(t); }));
            acts.Children.Add(MakeCardBtn("×", false, delegate { _service.Cancel(t); _tasks.Remove(t); Storage.SaveHistory(_tasks); RenderTasks(); }));
            Grid.SetColumn(acts, 2);
            g.Children.Add(acts);

            row.Child = g;
            return row;
        }

        private Border MakeCardBtn(string text, bool accent, Action onClick)
        {
            Border b = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(4, 0, 0, 0), Cursor = Cursors.Hand, Background = Brushes.Transparent };
            b.Child = new TextBlock { Text = text, FontSize = 11.2, FontWeight = accent ? FontWeights.SemiBold : FontWeights.Normal, Foreground = new SolidColorBrush(accent ? _theme.AccentBright : _theme.TextMuted) };
            b.MouseEnter += delegate { b.Background = new SolidColorBrush(_theme.BgElevated); };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            b.MouseLeftButtonUp += delegate { onClick(); };
            return b;
        }

        private void AddFeedFromInput()
        {
            string url = (_feedUrlInput.Text ?? "").Trim();
            if (string.IsNullOrEmpty(url)) return;
            ShowToast(Loc.T("Подключаю подписку...", "Fetching feed..."), "info");
            Thread t = new Thread(delegate ()
            {
                try
                {
                    FeedItem item = FeedsService.FetchFeed(url);
                    Dispatcher.BeginInvoke(new Action(delegate ()
                    {
                        _feeds.Insert(0, item);
                        Storage.SaveFeeds(_feeds);
                        _feedUrlInput.Text = "";
                        RenderFeeds();
                        ShowToast(Loc.T("Подписка добавлена!", "Feed added!"), "success");
                    }));
                }
                catch (Exception ex)
                {
                    Dispatcher.BeginInvoke(new Action(delegate () { ShowToast(ex.Message, "error"); }));
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        private void RefreshAllFeeds()
        {
            Thread t = new Thread(delegate ()
            {
                foreach (FeedItem f in _feeds)
                {
                    try
                    {
                        FeedItem updated = FeedsService.FetchFeed(f.RssUrl);
                        f.Entries = updated.Entries;
                        f.Error = "";
                    }
                    catch (Exception ex) { f.Error = ex.Message; }
                }
                Storage.SaveFeeds(_feeds);
                Dispatcher.BeginInvoke(new Action(delegate () { RenderFeeds(); ShowToast(Loc.T("Подписки обновлены", "Feeds refreshed"), "success"); }));
            });
            t.IsBackground = true;
            t.Start();
        }

        private void RenderFeeds()
        {
            if (_feedsListPanel == null) return;
            _feedsListPanel.Children.Clear();
            if (_feeds.Count == 0)
            {
                _feedsListPanel.Children.Add(new TextBlock { Text = Loc.T("Подписок пока нет. Вставьте ссылку на канал или плейлист YouTube выше.", "No feeds yet. Paste a YouTube channel or playlist URL above."), Foreground = new SolidColorBrush(_theme.TextDim), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 48, 0, 0) });
                return;
            }
            foreach (FeedItem f in _feeds)
            {
                FeedItem fi = f;
                Border grp = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(_theme.Border), Background = new SolidColorBrush(_theme.BgSurface), Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, 12) };
                StackPanel gsp = new StackPanel();
                DockPanel head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
                Button del = MakeGhostButton(Loc.T("Удалить", "Remove"), delegate { _feeds.Remove(fi); Storage.SaveFeeds(_feeds); RenderFeeds(); });
                DockPanel.SetDock(del, Dock.Right);
                head.Children.Add(del);
                head.Children.Add(new TextBlock { Text = fi.Title, FontSize = 14, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(_theme.Text), VerticalAlignment = VerticalAlignment.Center });
                gsp.Children.Add(head);
                WrapPanel wp = new WrapPanel();
                foreach (FeedEntry e in fi.Entries)
                {
                    FeedEntry entry = e;
                    Border ec = new Border { Width = 212, CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(_theme.BgElevated), Margin = new Thickness(0, 0, 10, 10), Padding = new Thickness(8) };
                    StackPanel esp = new StackPanel();
                    esp.Children.Add(new TextBlock { Text = entry.Title, FontSize = 11.6, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(_theme.Text), TextWrapping = TextWrapping.Wrap, MaxHeight = 36, Margin = new Thickness(0, 0, 0, 8) });
                    esp.Children.Add(MakeAccentButton(Loc.T("Скачать", "Download"), delegate { EnqueueUrl(entry.Url, null, null, null); }));
                    ec.Child = esp;
                    wp.Children.Add(ec);
                }
                gsp.Children.Add(wp);
                grp.Child = gsp;
                _feedsListPanel.Children.Add(grp);
            }
        }

        private void RenderLogs()
        {
            if (_consolePanel == null) return;
            _consolePanel.Children.Clear();
            foreach (LogEntry e in _logs) AppendLogLine(e);
        }

        private void AppendLogLine(LogEntry entry)
        {
            if (_consolePanel == null) return;
            Color c = Color.FromRgb(212, 212, 224);
            if (entry.Level == "cmd") c = Color.FromRgb(96, 165, 250);
            else if (entry.Level == "success") c = _theme.Success;
            else if (entry.Level == "warn") c = _theme.Warn;
            else if (entry.Level == "error") c = _theme.Danger;

            TextBlock tb = new TextBlock { FontFamily = new FontFamily("Consolas"), FontSize = 11.8, TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(c), Text = "[" + entry.Time + "] " + entry.Message };
            _consolePanel.Children.Add(tb);
            while (_consolePanel.Children.Count > 500) _consolePanel.Children.RemoveAt(0);
            if (_consoleAutoScrollSwitch != null && _consoleAutoScrollSwitch.IsChecked && _activeView == "console")
                _consoleScroll.ScrollToEnd();
        }

        private void RenderDraftChips()
        {
            _chipsPanel.Children.Clear();
            if (!string.IsNullOrEmpty(_draftTrimStart) || !string.IsNullOrEmpty(_draftTrimEnd))
                AddChip(Loc.T("Обрезка: ", "Trim: ") + (string.IsNullOrEmpty(_draftTrimStart) ? "0:00" : _draftTrimStart) + " → " + (string.IsNullOrEmpty(_draftTrimEnd) ? Loc.T("конец", "end") : _draftTrimEnd), delegate { _draftTrimStart = ""; _draftTrimEnd = ""; RefreshInlineToolStates(); RenderDraftChips(); });
            if (_draftSubtitles)
                AddChip(Loc.T("Субтитры CC", "Subtitles CC"), delegate { _draftSubtitles = false; RefreshInlineToolStates(); RenderDraftChips(); });
            if (_draftPlaylist)
                AddChip(Loc.T("Плейлист", "Playlist"), delegate { _draftPlaylist = false; RefreshInlineToolStates(); RenderDraftChips(); });
            if (_draftSaveThumb)
                AddChip(Loc.T("Обложка", "Thumbnail"), delegate { _draftSaveThumb = false; RefreshInlineToolStates(); RenderDraftChips(); });
            if (_draftSponsorBlock)
                AddChip("SponsorBlock", delegate { _draftSponsorBlock = false; RenderDraftChips(); });
            if (_draftCookies != "none" && !string.IsNullOrEmpty(_draftCookies))
                AddChip("Cookies: " + _draftCookies, delegate { _draftCookies = "none"; RenderDraftChips(); });
        }

        private void AddChip(string text, Action onRemove)
        {
            Border b = new Border { CornerRadius = new CornerRadius(999), Padding = new Thickness(9, 2, 7, 2), Margin = new Thickness(0, 0, 6, 0), Background = new SolidColorBrush(Color.FromArgb(32, 255, 59, 115)), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(80, 255, 59, 115)) };
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = text, FontSize = 11, Foreground = new SolidColorBrush(_theme.AccentBright), VerticalAlignment = VerticalAlignment.Center });
            TextBlock x = new TextBlock { Text = " ×", FontSize = 12, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(_theme.AccentBright), Cursor = Cursors.Hand };
            x.MouseLeftButtonUp += delegate { onRemove(); };
            sp.Children.Add(x);
            b.Child = sp;
            _chipsPanel.Children.Add(b);
        }

        private void RefreshInlineToolStates()
        {
            string q = (_draftQuality ?? "1080p").ToUpperInvariant();
            _qualityBtn.Content = q == "BEST" ? "MAX" : _draftQuality;
            _qualityBtn.Foreground = new SolidColorBrush(_theme.AccentBright);

            StyleTool(_btnTrim, !string.IsNullOrEmpty(_draftTrimStart) || !string.IsNullOrEmpty(_draftTrimEnd));
            StyleTool(_btnPreview, false);
            StyleTool(_btnMore, _draftSponsorBlock || (_draftCookies != "none" && !string.IsNullOrEmpty(_draftCookies)));
            StyleTool(_btnSubs, _draftSubtitles);
            StyleTool(_btnPlaylist, _draftPlaylist);
            StyleTool(_btnThumb, _draftSaveThumb);
        }

        private void StyleTool(Border b, bool active)
        {
            if (b == null) return;
            b.Background = active ? new SolidColorBrush(Color.FromArgb(38, 255, 59, 115)) : Brushes.Transparent;
            Color fg = active ? _theme.AccentBright : _theme.TextMuted;
            if (b.Child is TextBlock) ((TextBlock)b.Child).Foreground = new SolidColorBrush(fg);
            else if (b.Child is Border)
            {
                Border inner = (Border)b.Child;
                inner.BorderBrush = new SolidColorBrush(fg);
                if (inner.Child is TextBlock) ((TextBlock)inner.Child).Foreground = new SolidColorBrush(fg);
            }
        }

        private void ShowToast(string text, string kind)
        {
            Color accent = _theme.AccentBright;
            if (kind == "success") accent = _theme.Success;
            else if (kind == "warn") accent = _theme.Warn;
            else if (kind == "error") accent = _theme.Danger;

            Border t = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(3, 1, 1, 1),
                BorderBrush = new SolidColorBrush(accent),
                Background = new SolidColorBrush(_theme.BgSurface),
                Padding = new Thickness(12, 8, 14, 8),
                Margin = new Thickness(0, 0, 0, 8),
                Child = new TextBlock { Text = text, FontSize = 12, Foreground = new SolidColorBrush(_theme.Text) }
            };
            TranslateTransform tr = new TranslateTransform(40, 0);
            t.RenderTransform = tr;
            _toastStack.Children.Add(t);
            tr.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(40, 0, TimeSpan.FromMilliseconds(220)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });

            DispatcherTimer dt = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(3200) };
            dt.Tick += delegate
            {
                dt.Stop();
                DoubleAnimation fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(240));
                fade.Completed += delegate { _toastStack.Children.Remove(t); };
                t.BeginAnimation(OpacityProperty, fade);
            };
            dt.Start();
        }

        private void ApplyThemeVisuals()
        {
            _shellBorder.Background = new SolidColorBrush(_theme.BgCanvas);
            _shellBorder.BorderBrush = new SolidColorBrush(_theme.BorderStrong);
            _topbar.Background = new SolidColorBrush(_theme.BgTopbar);
            _topbar.BorderBrush = new SolidColorBrush(_theme.Border);
            _urlBarBorder.Background = new SolidColorBrush(_theme.BgInput);
            _urlBarBorder.BorderBrush = new SolidColorBrush(_theme.BorderStrong);
            _urlInput.Foreground = new SolidColorBrush(_theme.Text);
            _urlPlaceholder.Foreground = new SolidColorBrush(_theme.TextDim);
            _toolbarBorder.BorderBrush = new SolidColorBrush(_theme.Border);
            _filterBar.Background = new SolidColorBrush(_theme.BgSurface);
            _filterBar.BorderBrush = new SolidColorBrush(_theme.Border);
            _filterInput.Background = new SolidColorBrush(_theme.BgInput);
            _filterInput.BorderBrush = new SolidColorBrush(_theme.BorderStrong);
            _filterInput.Foreground = new SolidColorBrush(_theme.Text);
            _feedUrlInput.Background = new SolidColorBrush(_theme.BgInput);
            _feedUrlInput.BorderBrush = new SolidColorBrush(_theme.BorderStrong);
            _feedUrlInput.Foreground = new SolidColorBrush(_theme.Text);

            _downloadBtn.BorderBrush = new SolidColorBrush(_theme.AccentBright);
            _downloadBtn.Foreground = new SolidColorBrush(_theme.AccentBright);
            _downloadBtn.Background = new SolidColorBrush(Color.FromArgb(18, 255, 59, 115));

            _folderPillBtn.BorderBrush = new SolidColorBrush(_theme.AccentBright);
            _folderPillBtn.Background = new SolidColorBrush(Color.FromArgb(18, 255, 59, 115));
            _folderPathText.Foreground = new SolidColorBrush(_theme.AccentBright);
            _folderPresetBtn.BorderBrush = new SolidColorBrush(_theme.AccentBright);
            _folderPresetBtn.Background = new SolidColorBrush(Color.FromArgb(26, 255, 59, 115));
            ((TextBlock)_folderPresetBtn.Child).Foreground = new SolidColorBrush(_theme.AccentBright);
            ((TextBlock)_btnFilter.Child).Foreground = new SolidColorBrush(_theme.AccentBright);

            _heroCtaText.Foreground = new SolidColorBrush(_theme.AccentBright);
            DependencyObject ctaParent = _heroCtaText.Parent;
            Border ctaBorder = ctaParent as Border;
            if (ctaBorder == null && ctaParent is FrameworkElement)
                ctaBorder = ((FrameworkElement)ctaParent).Parent as Border;
            if (ctaBorder != null)
            {
                ctaBorder.BorderBrush = new SolidColorBrush(_theme.AccentBright);
                ctaBorder.Background = new SolidColorBrush(Color.FromArgb(18, 255, 59, 115));
            }
            _heroVerText.Foreground = new SolidColorBrush(_theme.TextMuted);
            _heroChangelogText.Foreground = new SolidColorBrush(_theme.TextDim);

            Color restBg = _theme.IsDark ? Color.FromArgb(20, 255, 255, 255) : Color.FromArgb(16, 0, 0, 0);
            Color restBorder = _theme.IsDark ? Color.FromArgb(38, 255, 255, 255) : Color.FromArgb(28, 0, 0, 0);
            Color restFg = _theme.IsDark ? Color.FromArgb(218, 245, 247, 250) : Color.FromArgb(210, 32, 34, 42);
            Button[] winBtns = new Button[] { _winBtnMin, _winBtnMax, _winBtnClose };
            foreach (Button wb in winBtns)
            {
                if (wb == null) continue;
                wb.Background = new SolidColorBrush(restBg);
                wb.BorderBrush = new SolidColorBrush(restBorder);
                wb.Foreground = new SolidColorBrush(restFg);
            }
            if (_themeDarkBtn != null) _themeDarkBtn.Foreground = new SolidColorBrush(_theme.TextMuted);
            if (_themeLightBtn != null) _themeLightBtn.Foreground = new SolidColorBrush(_theme.TextMuted);
            if (_gearBtn != null) _gearBtn.Foreground = new SolidColorBrush(_theme.TextMuted);

            _statActive.Foreground = new SolidColorBrush(_theme.TextMuted);
            _statDone.Foreground = new SolidColorBrush(_theme.TextMuted);
            _statErr.Foreground = new SolidColorBrush(_theme.Danger);
            _statusYtDlpText.Foreground = new SolidColorBrush(_theme.TextDim);

            _instructionBanner.Background = new SolidColorBrush(_theme.BgSurface);
            _bannerTitle.Foreground = new SolidColorBrush(_theme.Text);
            _bannerSub.Foreground = new SolidColorBrush(_theme.TextMuted);
            _guideDrawer.Background = new SolidColorBrush(_theme.IsDark ? Color.FromArgb(245, 22, 21, 29) : Color.FromArgb(250, 255, 255, 255));
            _drawerTitle.Foreground = new SolidColorBrush(_theme.Text);
            _drawerIntro.Foreground = new SolidColorBrush(_theme.TextMuted);
            _edgeTab.Background = new SolidColorBrush(_theme.BgSurface);

            // Theme toggle highlight
            _themeDarkBtn.Background = _theme.IsDark ? new SolidColorBrush(_theme.BgElevated) : Brushes.Transparent;
            _themeLightBtn.Background = !_theme.IsDark ? new SolidColorBrush(_theme.BgElevated) : Brushes.Transparent;

            // Active view tab
            Border[] tabs = new Border[] { _tabGrid, _tabList, _tabFeeds, _tabConsole };
            foreach (Border t in tabs)
            {
                bool active = string.Equals(t.Tag as string, _activeView, StringComparison.Ordinal);
                t.Background = active ? new SolidColorBrush(_theme.AccentBright) : Brushes.Transparent;
                ((TextBlock)t.Child).Foreground = active ? Brushes.White : new SolidColorBrush(_theme.TextMuted);
            }

            // Recursive light/dark tinting for tagged labels
            UpdateTaggedBrushes(_shellBorder);
            RefreshInlineToolStates();
        }

        private void UpdateTaggedBrushes(DependencyObject parent)
        {
            int count = VisualTreeHelper.GetChildrenCount(parent);
            for (int i = 0; i < count; i++)
            {
                DependencyObject ch = VisualTreeHelper.GetChild(parent, i);
                if (ch is TextBlock)
                {
                    TextBlock tb = (TextBlock)ch;
                    string tag = tb.Tag as string;
                    if (tag == "text") tb.Foreground = new SolidColorBrush(_theme.Text);
                    else if (tag == "mutedText") tb.Foreground = new SolidColorBrush(_theme.TextMuted);
                    else if (tag == "dimText") tb.Foreground = new SolidColorBrush(_theme.TextDim);
                }
                else if (ch is Border)
                {
                    Border b = (Border)ch;
                    string tag = b.Tag as string;
                    if (tag == "menuNormal" && b.Child is TextBlock)
                        ((TextBlock)b.Child).Foreground = new SolidColorBrush(_theme.TextMuted);
                    else if (tag == "menuAccent" && b.Child is TextBlock)
                        ((TextBlock)b.Child).Foreground = new SolidColorBrush(_theme.AccentBright);
                    else if (tag != null && tag.StartsWith("filter_"))
                    {
                        bool act = tag == ("filter_" + _filterStatus);
                        b.BorderBrush = new SolidColorBrush(act ? _theme.AccentBright : _theme.BorderStrong);
                        b.Background = act ? new SolidColorBrush(Color.FromArgb(30, 255, 59, 115)) : Brushes.Transparent;
                        if (b.Child is TextBlock) ((TextBlock)b.Child).Foreground = new SolidColorBrush(act ? _theme.AccentBright : _theme.TextMuted);
                    }
                }
                UpdateTaggedBrushes(ch);
            }
        }

        private void UpdateLocalizedTexts()
        {
            _lblMenuFile.Text = Loc.T("Файл", "File");
            _lblMenuDownloads.Text = Loc.T("Загрузки", "Downloads");
            _lblMenuTools.Text = Loc.T("Инструменты", "Tools");
            _lblMenuGuide.Text = Loc.T("Инструкция", "Guide");

            _urlPlaceholder.Text = Loc.T("Вставьте ссылку и нажмите Enter, чтобы скачать!", "Paste a URL and press Enter to download!");
            _folderPathText.Text = _settings.DownloadDir;
            _heroCtaText.Text = Loc.T("♥  Как скачать? Инструкция", "♥  How to Download? Guide");
            _heroVerText.Text = AppInfo.Name + " v" + AppInfo.Version;
            _heroChangelogText.Text = Loc.T("список изменений", "open change log");
            _statusGuideLabel.Text = Loc.T("Инструкция", "Guide");

            _edgeTabText.Text = Loc.T("Инструкция", "Guide");
            _bannerTitle.Text = Loc.T("Инструкция по скачиванию", "Download Guide");
            _bannerSub.Text = Loc.T("Нажмите — покажем всё по шагам и подсветим кнопки", "Click to open the interactive step-by-step guide");
            _drawerKicker.Text = Loc.T("БЫСТРЫЙ ГИД", "QUICK GUIDE");
            _drawerTitle.Text = Loc.T("Как пользоваться PulseDrop", "How to use PulseDrop");
            _drawerIntro.Text = Loc.T("Нажмите на любой шаг ниже — я подсвечу нужную кнопку прямо над панелью.", "Click any step below — I'll highlight the matching button right above.");
        }

        private void OnMainKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.F1)
            {
                e.Handled = true;
                if (_drawerOpen) CloseGuideDrawer(); else OpenGuideDrawer();
            }
            else if (e.Key == Key.Escape)
            {
                CloseActivePopup();
                if (_modalOverlay.Visibility == Visibility.Visible) CloseModal();
                else if (_drawerOpen) CloseGuideDrawer();
            }
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.L)
            {
                _urlInput.Focus(); _urlInput.SelectAll();
            }
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.B)
            {
                ShowBatchModal();
            }
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.OemComma)
            {
                ShowSettingsModal();
            }
        }

        private void ToggleMaximize()
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        /* ==================== UI HELPERS ==================== */
        private TextBlock MakeFieldLabel(string text)
        {
            return new TextBlock { Text = text, FontSize = 11.5, Foreground = new SolidColorBrush(_theme.TextMuted), Margin = new Thickness(0, 0, 0, 4) };
        }

        private TextBox MakeStyledTextBox(string text, string tag)
        {
            return GlassUi.MakeGlassTextBox(text, _theme, 34);
        }

        private Button MakeAccentButton(string text, Action onClick)
        {
            return GlassUi.MakeInteractiveButton(text, "primary", _theme, 12, 36, true, onClick);
        }

        private Button MakeGhostButton(string text, Action onClick)
        {
            return GlassUi.MakeInteractiveButton(text, "glass", _theme, 11, 34, false, onClick);
        }

        private ControlTemplate MakeFlatButtonTemplate(double radius)
        {
            ControlTemplate ct = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            ct.VisualTree = bd;
            return ct;
        }

        private ControlTemplate MakeOutlinedGlowButtonTemplate(double radius)
        {
            ControlTemplate ct = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            bd.SetValue(Border.BorderThicknessProperty, new Thickness(1.3));
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            ct.VisualTree = bd;
            return ct;
        }

        public void RenderScreenshots(string outDir)
        {
            _skipEntranceAnim = true;
            _rootOverlayHost.BeginAnimation(OpacityProperty, null);
            _rootOverlayHost.Opacity = 1;
            if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);
            UpdateLayout();
            ShowInstructionBanner();
            DoEventsWait(950);

            SwitchLanguage("ru");
            DoEventsWait(300);
            SaveControlPng(System.IO.Path.Combine(outDir, "preview-app.png"));

            SwitchLanguage("en");
            DoEventsWait(300);
            SaveControlPng(System.IO.Path.Combine(outDir, "preview-app-en.png"));

            SwitchLanguage("ru");
            OpenGuideDrawer();
            SelectGuideStep(2);
            DoEventsWait(650);
            SaveControlPng(System.IO.Path.Combine(outDir, "preview-guide.png"));

            CloseGuideDrawer();
            DoEventsWait(300);
            ShowToolsInstallerModal(false);
            DoEventsWait(450);
            SaveControlPng(System.IO.Path.Combine(outDir, "preview-tools.png"));

            CloseModal();
            DoEventsWait(260);
            ShowSettingsModal();
            DoEventsWait(450);
            SaveControlPng(System.IO.Path.Combine(outDir, "preview-settings.png"));
            CloseModal();
        }

        private void ApplySleekScrollbarStyle()
        {
            try
            {
                string xaml =
                    "<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>" +
                    "  <Style TargetType='ScrollBar'>" +
                    "    <Setter Property='Width' Value='7'/>" +
                    "    <Setter Property='MinWidth' Value='7'/>" +
                    "    <Setter Property='Background' Value='Transparent'/>" +
                    "    <Setter Property='Template'>" +
                    "      <Setter.Value>" +
                    "        <ControlTemplate TargetType='ScrollBar'>" +
                    "          <Grid Background='Transparent' Margin='1,4,1,4'>" +
                    "            <Track x:Name='PART_Track' IsDirectionReversed='true'>" +
                    "              <Track.Thumb>" +
                    "                <Thumb>" +
                    "                  <Thumb.Template>" +
                    "                    <ControlTemplate TargetType='Thumb'>" +
                    "                      <Border Background='#58566A' CornerRadius='3.5'/>" +
                    "                    </ControlTemplate>" +
                    "                  </Thumb.Template>" +
                    "                </Thumb>" +
                    "              </Track.Thumb>" +
                    "            </Track>" +
                    "          </Grid>" +
                    "        </ControlTemplate>" +
                    "      </Setter.Value>" +
                    "    </Setter>" +
                    "  </Style>" +
                    "</ResourceDictionary>";
                ResourceDictionary dict = (ResourceDictionary)System.Windows.Markup.XamlReader.Parse(xaml);
                Resources.MergedDictionaries.Add(dict);
            }
            catch { }
        }

        private void DoEventsWait(int ms)
        {
            DateTime end = DateTime.UtcNow.AddMilliseconds(ms);
            while (DateTime.UtcNow < end)
            {
                Dispatcher.Invoke(DispatcherPriority.Background, new Action(delegate { }));
                Thread.Sleep(25);
            }
            UpdateLayout();
        }

        private void SaveControlPng(string filePath)
        {
            int w = (int)Math.Ceiling(_shellBorder.ActualWidth);
            int h = (int)Math.Ceiling(_shellBorder.ActualHeight);
            if (w <= 0 || h <= 0) return;
            RenderTargetBitmap rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(_shellBorder);
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (FileStream fs = new FileStream(filePath, FileMode.Create, FileAccess.Write))
            {
                enc.Save(fs);
            }
        }
    }
}

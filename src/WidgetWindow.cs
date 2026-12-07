using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;
using Drawing = System.Drawing;

namespace DailyPulseWidget
{
    public class WidgetWindow : Window
    {
        private WidgetState _state;
        private DispatcherTimer _midnightTimer;
        private WinForms.NotifyIcon _trayIcon;
        private WinForms.ToolStripMenuItem _trayTopMostItem;
        private WinForms.ToolStripMenuItem _trayStartupItem;
        private bool _isExiting;
        private bool _isCollapsed;
        private int _activeTab; // 0 = Tasks, 1 = Activity, 2 = Bunked
        private DateTime _calendarMonth;
        private string _selectedHistoryDate;
        private bool _newTaskIsDaily = true;

        // Colors
        private static readonly Color BgCard = Color.FromArgb(242, 17, 21, 30);
        private static readonly Color BgSurface = Color.FromRgb(26, 32, 46);
        private static readonly Color BgSurfaceHover = Color.FromRgb(34, 42, 60);
        private static readonly Color BorderSubtle = Color.FromRgb(46, 55, 76);
        private static readonly Color TextPrimary = Color.FromRgb(241, 245, 249);
        private static readonly Color TextMuted = Color.FromRgb(148, 163, 184);
        private static readonly Color TextDim = Color.FromRgb(100, 116, 139);
        private static readonly Color AccentIndigo = Color.FromRgb(99, 102, 241);
        private static readonly Color AccentEmerald = Color.FromRgb(16, 185, 129);
        private static readonly Color AccentAmber = Color.FromRgb(245, 158, 11);
        private static readonly Color AccentRed = Color.FromRgb(239, 68, 68);
        private static readonly Color AccentCyan = Color.FromRgb(56, 189, 248);

        // UI Elements
        private Border _rootBorder;
        private Ellipse _statusDot;
        private TextBlock _dateText;
        private TextBlock _collapsedSummaryText;
        private Button _pinButton;
        private Button _collapseButton;
        private StackPanel _bodyPanel;

        private TextBlock _kpiStreakVal;
        private TextBlock _kpiContinuingVal;
        private TextBlock _kpiTodayVal;
        private TextBlock _kpiBunkedVal;
        private Border _progressFill;
        private Grid _progressTrack;

        private Button _tabTasksBtn;
        private Button _tabActivityBtn;
        private Button _tabBunkedBtn;

        private Grid _tasksTabPanel;
        private Grid _activityTabPanel;
        private Grid _bunkedTabPanel;

        private TextBox _newTaskBox;
        private TextBlock _placeholderText;
        private Button _dailyToggleBtn;
        private StackPanel _taskListPanel;
        private TextBlock _emptyTasksText;

        private TextBlock _activitySummaryText;
        private TextBlock _calMonthTitle;
        private UniformGrid _calGrid;
        private Border _dayDetailCard;

        private Border _bunkedBanner;
        private StackPanel _bunkedListPanel;

        private CheckBox _startupCheckBox;

        public WidgetWindow()
        {
            _state = StorageService.Load();
            _state.Settings.StartWithWindows = StorageService.IsStartupEnabled();
            StreakEngine.RolloverIfNeeded(_state, DateTime.Today);
            StorageService.Save(_state);

            _calendarMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            _selectedHistoryDate = StreakEngine.FormatDate(DateTime.Today);

            ConfigureWindow();
            BuildUI();
            InitTrayIcon();
            InitMidnightTimer();
            RefreshAllUI();
        }

        private void ConfigureWindow()
        {
            Title = "DailyPulse Widget";
            Width = 388;
            SizeToContent = SizeToContent.Height;
            MaxHeight = 680;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = _state.Settings.AlwaysOnTop;

            Rect workArea = SystemParameters.WorkArea;
            if (_state.Settings.HasSavedPosition &&
                _state.Settings.WindowLeft >= workArea.Left - 100 &&
                _state.Settings.WindowLeft <= workArea.Right - 80 &&
                _state.Settings.WindowTop >= workArea.Top - 20 &&
                _state.Settings.WindowTop <= workArea.Bottom - 80)
            {
                Left = _state.Settings.WindowLeft;
                Top = _state.Settings.WindowTop;
            }
            else
            {
                Left = workArea.Right - Width - 20;
                Top = workArea.Top + 20;
            }

            LocationChanged += delegate
            {
                if (WindowState == WindowState.Normal && IsLoaded)
                {
                    _state.Settings.WindowLeft = Left;
                    _state.Settings.WindowTop = Top;
                    _state.Settings.HasSavedPosition = true;
                }
            };

            Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                if (!_isExiting)
                {
                    e.Cancel = true;
                    Hide();
                }
                else
                {
                    StorageService.Save(_state);
                }
            };
        }

        private static Brush BrushFrom(Color c)
        {
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        private void BuildUI()
        {
            Border outerWrap = new Border();
            outerWrap.Padding = new Thickness(10);
            outerWrap.Background = Brushes.Transparent;

            _rootBorder = new Border();
            _rootBorder.Background = BrushFrom(BgCard);
            _rootBorder.BorderBrush = BrushFrom(BorderSubtle);
            _rootBorder.BorderThickness = new Thickness(1);
            _rootBorder.CornerRadius = new CornerRadius(16);
            _rootBorder.Padding = new Thickness(14);
            _rootBorder.Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 18,
                ShadowDepth = 4,
                Opacity = 0.55
            };

            StackPanel mainStack = new StackPanel();

            // 1. HEADER BAR
            Grid header = new Grid();
            header.Background = Brushes.Transparent;
            header.Cursor = Cursors.SizeAll;
            header.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    DragMove();
                    StorageService.Save(_state);
                }
            };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel titleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _statusDot = new Ellipse { Width = 9, Height = 9, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            _statusDot.Fill = BrushFrom(AccentIndigo);
            titleRow.Children.Add(_statusDot);

            TextBlock titleTxt = new TextBlock
            {
                Text = "DailyPulse",
                Foreground = BrushFrom(TextPrimary),
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            titleRow.Children.Add(titleTxt);

            _dateText = new TextBlock
            {
                Foreground = BrushFrom(TextMuted),
                FontSize = 11.5,
                Margin = new Thickness(8, 1, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            titleRow.Children.Add(_dateText);

            _collapsedSummaryText = new TextBlock
            {
                Foreground = BrushFrom(AccentCyan),
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(8, 1, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            titleRow.Children.Add(_collapsedSummaryText);

            Grid.SetColumn(titleRow, 0);
            header.Children.Add(titleRow);

            StackPanel winBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _pinButton = CreateHeaderIconButton("PIN", "Pin Always on Top");
            _pinButton.Click += delegate
            {
                _state.Settings.AlwaysOnTop = !_state.Settings.AlwaysOnTop;
                Topmost = _state.Settings.AlwaysOnTop;
                if (_trayTopMostItem != null) _trayTopMostItem.Checked = _state.Settings.AlwaysOnTop;
                StorageService.Save(_state);
                UpdatePinButtonVisual();
            };

            _collapseButton = CreateHeaderIconButton("–", "Collapse / Expand");
            _collapseButton.Click += delegate
            {
                _isCollapsed = !_isCollapsed;
                _bodyPanel.Visibility = _isCollapsed ? Visibility.Collapsed : Visibility.Visible;
                _collapsedSummaryText.Visibility = _isCollapsed ? Visibility.Visible : Visibility.Collapsed;
                _dateText.Visibility = _isCollapsed ? Visibility.Collapsed : Visibility.Visible;
                _collapseButton.Content = _isCollapsed ? "+" : "–";
            };

            Button hideBtn = CreateHeaderIconButton("×", "Hide to System Tray");
            hideBtn.Click += delegate { Hide(); };

            winBtns.Children.Add(_pinButton);
            winBtns.Children.Add(_collapseButton);
            winBtns.Children.Add(hideBtn);
            Grid.SetColumn(winBtns, 1);
            header.Children.Add(winBtns);
            mainStack.Children.Add(header);

            // BODY PANEL (collapsible)
            _bodyPanel = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };

            // 2. KPI STRIP
            Grid kpiGrid = new Grid();
            for (int i = 0; i < 4; i++)
            {
                kpiGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            }

            _kpiStreakVal = AddKpiCard(kpiGrid, 0, "STREAK", AccentAmber, false, null);
            _kpiContinuingVal = AddKpiCard(kpiGrid, 1, "CONTINUING", AccentCyan, false, null);
            _kpiTodayVal = AddKpiCard(kpiGrid, 2, "TODAY", AccentEmerald, false, null);
            _kpiBunkedVal = AddKpiCard(kpiGrid, 3, "BUNKED", AccentRed, true, delegate { SwitchTab(2); });
            _bodyPanel.Children.Add(kpiGrid);

            // Progress bar
            _progressTrack = new Grid { Height = 5, Margin = new Thickness(0, 8, 0, 10) };
            Border trackBg = new Border { Background = BrushFrom(BgSurface), CornerRadius = new CornerRadius(3) };
            _progressFill = new Border
            {
                Background = BrushFrom(AccentEmerald),
                CornerRadius = new CornerRadius(3),
                HorizontalAlignment = HorizontalAlignment.Left,
                Width = 0
            };
            _progressTrack.Children.Add(trackBg);
            _progressTrack.Children.Add(_progressFill);
            _progressTrack.SizeChanged += delegate { UpdateProgressBar(); };
            _bodyPanel.Children.Add(_progressTrack);

            // 3. SEGMENTED TABS
            Border tabWrap = new Border
            {
                Background = BrushFrom(BgSurface),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(3),
                Margin = new Thickness(0, 0, 0, 10)
            };
            Grid tabGrid = new Grid();
            tabGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tabGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tabGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _tabTasksBtn = CreateTabButton("Tasks", 0);
            _tabActivityBtn = CreateTabButton("Activity", 1);
            _tabBunkedBtn = CreateTabButton("Bunked", 2);
            Grid.SetColumn(_tabTasksBtn, 0);
            Grid.SetColumn(_tabActivityBtn, 1);
            Grid.SetColumn(_tabBunkedBtn, 2);
            tabGrid.Children.Add(_tabTasksBtn);
            tabGrid.Children.Add(_tabActivityBtn);
            tabGrid.Children.Add(_tabBunkedBtn);
            tabWrap.Child = tabGrid;
            _bodyPanel.Children.Add(tabWrap);

            // 4. TAB PANELS
            BuildTasksTab();
            BuildActivityTab();
            BuildBunkedTab();

            _bodyPanel.Children.Add(_tasksTabPanel);
            _bodyPanel.Children.Add(_activityTabPanel);
            _bodyPanel.Children.Add(_bunkedTabPanel);

            // 5. FOOTER UTILITY BAR
            Border footerBorder = new Border
            {
                BorderBrush = BrushFrom(BorderSubtle),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Margin = new Thickness(0, 10, 0, 0),
                Padding = new Thickness(0, 8, 0, 0)
            };
            Grid footerGrid = new Grid();
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _startupCheckBox = new CheckBox
            {
                Content = "Start with Windows",
                IsChecked = _state.Settings.StartWithWindows,
                Foreground = BrushFrom(TextMuted),
                FontSize = 11,
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
            _startupCheckBox.Checked += delegate { ToggleStartup(true); };
            _startupCheckBox.Unchecked += delegate { ToggleStartup(false); };
            Grid.SetColumn(_startupCheckBox, 0);
            footerGrid.Children.Add(_startupCheckBox);

            StackPanel footerLinks = new StackPanel { Orientation = Orientation.Horizontal };
            Button dataBtn = CreateFooterLink("Data Folder");
            dataBtn.Click += delegate { OpenDataFolder(); };
            Button quitBtn = CreateFooterLink("Quit");
            quitBtn.Margin = new Thickness(10, 0, 0, 0);
            quitBtn.Foreground = BrushFrom(Color.FromRgb(248, 113, 113));
            quitBtn.Click += delegate { ExitApp(); };

            footerLinks.Children.Add(dataBtn);
            footerLinks.Children.Add(quitBtn);
            Grid.SetColumn(footerLinks, 1);
            footerGrid.Children.Add(footerLinks);

            footerBorder.Child = footerGrid;
            _bodyPanel.Children.Add(footerBorder);

            mainStack.Children.Add(_bodyPanel);
            _rootBorder.Child = mainStack;
            outerWrap.Child = _rootBorder;
            Content = outerWrap;

            UpdatePinButtonVisual();
            UpdateTabVisuals();
        }

        private Button CreateHeaderIconButton(string text, string tooltip)
        {
            Button btn = new Button
            {
                Content = text,
                ToolTip = tooltip,
                MinWidth = 26,
                Height = 24,
                Margin = new Thickness(4, 0, 0, 0),
                Padding = new Thickness(6, 0, 6, 0),
                Background = BrushFrom(BgSurface),
                Foreground = BrushFrom(TextMuted),
                BorderThickness = new Thickness(0),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand
            };
            ApplyRoundedButtonTemplate(btn, 6, BgSurface, BgSurfaceHover);
            return btn;
        }

        private TextBlock AddKpiCard(Grid parent, int col, string label, Color accent, bool clickable, RoutedEventHandler onClick)
        {
            Border card = new Border
            {
                Background = BrushFrom(BgSurface),
                BorderBrush = BrushFrom(BorderSubtle),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(6, 7, 6, 7),
                Margin = new Thickness(col == 0 ? 0 : 3, 0, col == 3 ? 0 : 3, 0),
                Cursor = clickable ? Cursors.Hand : Cursors.Arrow
            };
            if (clickable && onClick != null)
            {
                card.ToolTip = "View all bunked days";
                card.MouseLeftButtonUp += delegate { onClick(card, new RoutedEventArgs()); };
            }

            StackPanel sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            TextBlock val = new TextBlock
            {
                Text = "0",
                Foreground = BrushFrom(accent),
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            TextBlock lbl = new TextBlock
            {
                Text = label,
                Foreground = BrushFrom(TextDim),
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 1, 0, 0)
            };
            sp.Children.Add(val);
            sp.Children.Add(lbl);
            card.Child = sp;
            Grid.SetColumn(card, col);
            parent.Children.Add(card);
            return val;
        }

        private Button CreateTabButton(string text, int index)
        {
            Button btn = new Button
            {
                Content = text,
                Height = 28,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            btn.Click += delegate { SwitchTab(index); };
            return btn;
        }

        private Button CreateFooterLink(string text)
        {
            Button btn = new Button
            {
                Content = text,
                Background = Brushes.Transparent,
                Foreground = BrushFrom(TextMuted),
                BorderThickness = new Thickness(0),
                FontSize = 11,
                Cursor = Cursors.Hand,
                Padding = new Thickness(4, 2, 4, 2)
            };
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            tpl.VisualTree = cp;
            btn.Template = tpl;
            return btn;
        }

        private void BuildTasksTab()
        {
            _tasksTabPanel = new Grid();
            _tasksTabPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _tasksTabPanel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Add-task bar
            Border addWrap = new Border
            {
                Background = BrushFrom(BgSurface),
                BorderBrush = BrushFrom(BorderSubtle),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(8, 5, 6, 5),
                Margin = new Thickness(0, 0, 0, 8)
            };
            Grid addGrid = new Grid();
            addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            addGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Grid inputHolder = new Grid { VerticalAlignment = VerticalAlignment.Center };
            _placeholderText = new TextBlock
            {
                Text = "Add a task (e.g. Workout, Read 20m)...",
                Foreground = BrushFrom(TextDim),
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                Margin = new Thickness(2, 0, 0, 0)
            };
            _newTaskBox = new TextBox
            {
                Background = Brushes.Transparent,
                Foreground = BrushFrom(TextPrimary),
                CaretBrush = BrushFrom(AccentCyan),
                BorderThickness = new Thickness(0),
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            _newTaskBox.TextChanged += delegate
            {
                _placeholderText.Visibility = string.IsNullOrEmpty(_newTaskBox.Text) ? Visibility.Visible : Visibility.Collapsed;
            };
            _newTaskBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    AddNewTask();
                }
            };
            inputHolder.Children.Add(_placeholderText);
            inputHolder.Children.Add(_newTaskBox);
            Grid.SetColumn(inputHolder, 0);
            addGrid.Children.Add(inputHolder);

            _dailyToggleBtn = new Button
            {
                Content = "DAILY",
                ToolTip = "Toggle between Daily (auto-refreshes every day) and One-time task",
                Height = 24,
                Padding = new Thickness(8, 0, 8, 0),
                Margin = new Thickness(6, 0, 5, 0),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            _dailyToggleBtn.Click += delegate
            {
                _newTaskIsDaily = !_newTaskIsDaily;
                UpdateDailyToggleVisual();
            };
            Grid.SetColumn(_dailyToggleBtn, 1);
            addGrid.Children.Add(_dailyToggleBtn);

            Button addBtn = new Button
            {
                Content = "+",
                ToolTip = "Add Task",
                Width = 26,
                Height = 24,
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand
            };
            ApplyRoundedButtonTemplate(addBtn, 6, AccentIndigo, Color.FromRgb(129, 140, 248));
            addBtn.Click += delegate { AddNewTask(); };
            Grid.SetColumn(addBtn, 2);
            addGrid.Children.Add(addBtn);

            addWrap.Child = addGrid;
            Grid.SetRow(addWrap, 0);
            _tasksTabPanel.Children.Add(addWrap);

            // Scrollable task list
            ScrollViewer scroll = new ScrollViewer
            {
                MaxHeight = 320,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            StackPanel listHolder = new StackPanel();
            _taskListPanel = new StackPanel();
            _emptyTasksText = new TextBlock
            {
                Text = "No tasks yet. Add a Daily habit above so it refreshes every day and builds your streak!",
                Foreground = BrushFrom(TextDim),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(12, 18, 12, 18)
            };
            listHolder.Children.Add(_taskListPanel);
            listHolder.Children.Add(_emptyTasksText);
            scroll.Content = listHolder;

            Grid.SetRow(scroll, 1);
            _tasksTabPanel.Children.Add(scroll);

            UpdateDailyToggleVisual();
        }

        private void BuildActivityTab()
        {
            _activityTabPanel = new Grid { Visibility = Visibility.Collapsed };
            ScrollViewer scroll = new ScrollViewer
            {
                MaxHeight = 360,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            StackPanel stack = new StackPanel();

            _activitySummaryText = new TextBlock
            {
                Foreground = BrushFrom(TextMuted),
                FontSize = 11.5,
                Margin = new Thickness(2, 0, 2, 8),
                TextWrapping = TextWrapping.Wrap
            };
            stack.Children.Add(_activitySummaryText);

            // Month navigation
            Border calCard = new Border
            {
                Background = BrushFrom(BgSurface),
                BorderBrush = BrushFrom(BorderSubtle),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10)
            };
            StackPanel calStack = new StackPanel();

            Grid navGrid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            navGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            navGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            navGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Button prevBtn = CreateHeaderIconButton("‹", "Previous Month");
            prevBtn.Click += delegate
            {
                _calendarMonth = _calendarMonth.AddMonths(-1);
                RefreshCalendar();
            };
            _calMonthTitle = new TextBlock
            {
                Foreground = BrushFrom(TextPrimary),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Button nextBtn = CreateHeaderIconButton("›", "Next Month");
            nextBtn.Click += delegate
            {
                _calendarMonth = _calendarMonth.AddMonths(1);
                RefreshCalendar();
            };

            Grid.SetColumn(prevBtn, 0);
            Grid.SetColumn(_calMonthTitle, 1);
            Grid.SetColumn(nextBtn, 2);
            navGrid.Children.Add(prevBtn);
            navGrid.Children.Add(_calMonthTitle);
            navGrid.Children.Add(nextBtn);
            calStack.Children.Add(navGrid);

            // Weekday headers
            UniformGrid dowGrid = new UniformGrid { Columns = 7, Margin = new Thickness(0, 0, 0, 4) };
            string[] dows = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };
            for (int i = 0; i < dows.Length; i++)
            {
                dowGrid.Children.Add(new TextBlock
                {
                    Text = dows[i],
                    Foreground = BrushFrom(TextDim),
                    FontSize = 10,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
            }
            calStack.Children.Add(dowGrid);

            _calGrid = new UniformGrid { Columns = 7 };
            calStack.Children.Add(_calGrid);

            // Legend
            StackPanel legend = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
            AddLegendDot(legend, AccentEmerald, "Done");
            AddLegendDot(legend, AccentAmber, "Partial");
            AddLegendDot(legend, AccentRed, "Bunked");
            calStack.Children.Add(legend);

            calCard.Child = calStack;
            stack.Children.Add(calCard);

            // Day detail card
            _dayDetailCard = new Border
            {
                Background = BrushFrom(BgSurface),
                BorderBrush = BrushFrom(BorderSubtle),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 8, 0, 0)
            };
            stack.Children.Add(_dayDetailCard);

            scroll.Content = stack;
            _activityTabPanel.Children.Add(scroll);
        }

        private void AddLegendDot(StackPanel parent, Color color, string text)
        {
            StackPanel item = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 0, 6, 0) };
            item.Children.Add(new Border
            {
                Width = 8,
                Height = 8,
                CornerRadius = new CornerRadius(2),
                Background = BrushFrom(color),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0)
            });
            item.Children.Add(new TextBlock
            {
                Text = text,
                Foreground = BrushFrom(TextMuted),
                FontSize = 10
            });
            parent.Children.Add(item);
        }

        private void BuildBunkedTab()
        {
            _bunkedTabPanel = new Grid { Visibility = Visibility.Collapsed };
            ScrollViewer scroll = new ScrollViewer
            {
                MaxHeight = 360,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            StackPanel stack = new StackPanel();

            _bunkedBanner = new Border
            {
                Background = BrushFrom(BgSurface),
                BorderBrush = BrushFrom(BorderSubtle),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 8)
            };
            stack.Children.Add(_bunkedBanner);

            _bunkedListPanel = new StackPanel();
            stack.Children.Add(_bunkedListPanel);

            scroll.Content = stack;
            _bunkedTabPanel.Children.Add(scroll);
        }

        private void SwitchTab(int tabIndex)
        {
            _activeTab = tabIndex;
            _tasksTabPanel.Visibility = tabIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
            _activityTabPanel.Visibility = tabIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
            _bunkedTabPanel.Visibility = tabIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
            UpdateTabVisuals();
            if (tabIndex == 1)
            {
                RefreshActivityTab();
            }
            else if (tabIndex == 2)
            {
                RefreshBunkedTab();
            }
        }

        private void UpdateTabVisuals()
        {
            Button[] btns = { _tabTasksBtn, _tabActivityBtn, _tabBunkedBtn };
            for (int i = 0; i < btns.Length; i++)
            {
                bool active = (i == _activeTab);
                Color bg = active ? AccentIndigo : BgSurface;
                Color hover = active ? AccentIndigo : BgSurfaceHover;
                btns[i].Foreground = BrushFrom(active ? Colors.White : TextMuted);
                ApplyRoundedButtonTemplate(btns[i], 8, bg, hover);
            }
        }

        private void UpdatePinButtonVisual()
        {
            if (_state.Settings.AlwaysOnTop)
            {
                _pinButton.Content = "PINNED";
                _pinButton.Foreground = BrushFrom(AccentCyan);
                ApplyRoundedButtonTemplate(_pinButton, 6, Color.FromRgb(22, 46, 68), Color.FromRgb(30, 62, 92));
            }
            else
            {
                _pinButton.Content = "PIN";
                _pinButton.Foreground = BrushFrom(TextMuted);
                ApplyRoundedButtonTemplate(_pinButton, 6, BgSurface, BgSurfaceHover);
            }
        }

        private void UpdateDailyToggleVisual()
        {
            if (_newTaskIsDaily)
            {
                _dailyToggleBtn.Content = "DAILY";
                _dailyToggleBtn.Foreground = BrushFrom(AccentEmerald);
                ApplyRoundedButtonTemplate(_dailyToggleBtn, 6, Color.FromRgb(16, 52, 44), Color.FromRgb(22, 68, 56));
            }
            else
            {
                _dailyToggleBtn.Content = "ONCE";
                _dailyToggleBtn.Foreground = BrushFrom(AccentAmber);
                ApplyRoundedButtonTemplate(_dailyToggleBtn, 6, Color.FromRgb(56, 42, 20), Color.FromRgb(74, 54, 24));
            }
        }

        private void AddNewTask()
        {
            string title = _newTaskBox.Text != null ? _newTaskBox.Text.Trim() : "";
            if (string.IsNullOrEmpty(title)) return;

            TaskItem item = new TaskItem();
            item.Title = title;
            item.IsDaily = _newTaskIsDaily;
            item.CreatedDate = StreakEngine.FormatDate(DateTime.Today);
            _state.Tasks.Add(item);

            _newTaskBox.Text = "";
            StreakEngine.SyncDaySnapshot(_state, DateTime.Today);
            StorageService.Save(_state);
            RefreshAllUI();
        }

        private void RefreshAllUI()
        {
            DateTime today = DateTime.Today;
            _dateText.Text = today.ToString("ddd, MMM dd", CultureInfo.InvariantCulture);

            StreakStats stats = StreakEngine.ComputeStats(_state, today);

            int totalDaily = 0;
            int doneDaily = 0;
            foreach (TaskItem t in _state.Tasks)
            {
                if (t.IsDaily)
                {
                    totalDaily++;
                    if (t.IsCompleted) doneDaily++;
                }
            }

            _kpiStreakVal.Text = stats.CurrentStreak + "d";
            _kpiContinuingVal.Text = stats.ContinuingDaysSpan + "d";
            _kpiTodayVal.Text = totalDaily > 0 ? string.Format("{0}/{1}", doneDaily, totalDaily) : "0/0";
            _kpiBunkedVal.Text = stats.BunkedDaysCount + "d";

            _collapsedSummaryText.Text = string.Format("Streak {0}d  •  {1}/{2} done", stats.CurrentStreak, doneDaily, totalDaily);

            if (totalDaily > 0 && doneDaily == totalDaily)
            {
                _statusDot.Fill = BrushFrom(AccentEmerald);
            }
            else if (doneDaily > 0)
            {
                _statusDot.Fill = BrushFrom(AccentAmber);
            }
            else
            {
                _statusDot.Fill = BrushFrom(AccentIndigo);
            }

            UpdateProgressBar();
            RefreshTaskList();

            if (_activeTab == 1) RefreshActivityTab();
            if (_activeTab == 2) RefreshBunkedTab();
        }

        private void UpdateProgressBar()
        {
            int total = 0;
            int done = 0;
            foreach (TaskItem t in _state.Tasks)
            {
                if (t.IsDaily)
                {
                    total++;
                    if (t.IsCompleted) done++;
                }
            }
            if (total == 0)
            {
                foreach (TaskItem t in _state.Tasks)
                {
                    total++;
                    if (t.IsCompleted) done++;
                }
            }

            double ratio = total > 0 ? (double)done / total : 0.0;
            double trackWidth = _progressTrack.ActualWidth;
            if (trackWidth <= 0) trackWidth = 340;
            _progressFill.Width = Math.Max(0, trackWidth * ratio);
            _progressFill.Background = BrushFrom(ratio >= 1.0 && total > 0 ? AccentEmerald : AccentIndigo);
        }

        private void RefreshTaskList()
        {
            _taskListPanel.Children.Clear();
            _emptyTasksText.Visibility = _state.Tasks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            // Show Daily tasks first, then One-time tasks (unchecked before checked within each group)
            List<TaskItem> ordered = new List<TaskItem>(_state.Tasks);
            ordered.Sort(delegate(TaskItem a, TaskItem b)
            {
                if (a.IsDaily != b.IsDaily) return a.IsDaily ? -1 : 1;
                if (a.IsCompleted != b.IsCompleted) return a.IsCompleted ? 1 : -1;
                return 0;
            });

            foreach (TaskItem task in ordered)
            {
                _taskListPanel.Children.Add(BuildTaskRow(task));
            }
        }

        private UIElement BuildTaskRow(TaskItem task)
        {
            Border row = new Border
            {
                Background = BrushFrom(task.IsCompleted ? Color.FromRgb(20, 26, 38) : BgSurface),
                BorderBrush = BrushFrom(BorderSubtle),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(9, 7, 8, 7),
                Margin = new Thickness(0, 0, 0, 6)
            };

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Custom checkbox button
            Button chkBtn = new Button
            {
                Width = 20,
                Height = 20,
                Margin = new Thickness(0, 0, 9, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(0),
                Content = task.IsCompleted ? "✓" : "",
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.White
            };
            Color chkBg = task.IsCompleted ? AccentEmerald : Color.FromRgb(34, 42, 60);
            Color chkHover = task.IsCompleted ? Color.FromRgb(52, 211, 153) : Color.FromRgb(50, 62, 88);
            ApplyRoundedButtonTemplate(chkBtn, 6, chkBg, chkHover);
            chkBtn.Click += delegate
            {
                StreakEngine.ToggleTaskCompletion(_state, task, !task.IsCompleted, DateTime.Today);
                StorageService.Save(_state);
                RefreshAllUI();
            };
            Grid.SetColumn(chkBtn, 0);
            grid.Children.Add(chkBtn);

            // Title + streak subline
            StackPanel textCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            TextBlock title = new TextBlock
            {
                Text = task.Title,
                Foreground = BrushFrom(task.IsCompleted ? TextDim : TextPrimary),
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap
            };
            if (task.IsCompleted)
            {
                title.TextDecorations = TextDecorations.Strikethrough;
            }
            textCol.Children.Add(title);

            if (task.IsDaily && task.TaskStreak > 0)
            {
                TextBlock streakSub = new TextBlock
                {
                    Text = string.Format("Streak: {0}d  (Best {1}d)", task.TaskStreak, task.BestTaskStreak),
                    Foreground = BrushFrom(AccentAmber),
                    FontSize = 10,
                    Margin = new Thickness(0, 1, 0, 0)
                };
                textCol.Children.Add(streakSub);
            }
            Grid.SetColumn(textCol, 1);
            grid.Children.Add(textCol);

            // Daily / Once badge (clickable to convert!)
            Button typeBadge = new Button
            {
                Content = task.IsDaily ? "DAILY" : "ONCE",
                ToolTip = "Click to switch between Daily and One-time",
                Height = 20,
                Padding = new Thickness(6, 0, 6, 0),
                Margin = new Thickness(6, 0, 4, 0),
                FontSize = 9.5,
                FontWeight = FontWeights.Bold,
                Foreground = BrushFrom(task.IsDaily ? AccentEmerald : AccentAmber),
                BorderThickness = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
            Color badgeBg = task.IsDaily ? Color.FromRgb(16, 52, 44) : Color.FromRgb(56, 42, 20);
            Color badgeHover = task.IsDaily ? Color.FromRgb(22, 68, 56) : Color.FromRgb(74, 54, 24);
            ApplyRoundedButtonTemplate(typeBadge, 5, badgeBg, badgeHover);
            typeBadge.Click += delegate
            {
                task.IsDaily = !task.IsDaily;
                if (task.IsDaily && task.IsCompleted && task.LastCompletedDate == StreakEngine.FormatDate(DateTime.Today))
                {
                    if (task.TaskStreak == 0) task.TaskStreak = 1;
                    if (task.BestTaskStreak < task.TaskStreak) task.BestTaskStreak = task.TaskStreak;
                }
                StreakEngine.SyncDaySnapshot(_state, DateTime.Today);
                StorageService.Save(_state);
                RefreshAllUI();
            };
            Grid.SetColumn(typeBadge, 2);
            grid.Children.Add(typeBadge);

            // Delete button
            Button delBtn = new Button
            {
                Content = "×",
                ToolTip = "Delete task",
                Width = 22,
                Height = 20,
                FontSize = 13,
                Foreground = BrushFrom(TextDim),
                BorderThickness = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
            ApplyRoundedButtonTemplate(delBtn, 5, Brushes.Transparent, Color.FromRgb(65, 28, 36));
            delBtn.Click += delegate
            {
                _state.Tasks.Remove(task);
                StreakEngine.SyncDaySnapshot(_state, DateTime.Today);
                StorageService.Save(_state);
                RefreshAllUI();
            };
            Grid.SetColumn(delBtn, 3);
            grid.Children.Add(delBtn);

            row.Child = grid;
            return row;
        }

        private void RefreshActivityTab()
        {
            StreakStats stats = StreakEngine.ComputeStats(_state, DateTime.Today);
            _activitySummaryText.Text = string.Format(
                "Continuing for {0} day(s) since {1}  •  Best Streak: {2}d  •  Consistency: {3}%",
                stats.ContinuingDaysSpan,
                stats.FirstDate.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture),
                stats.BestStreak,
                stats.ConsistencyPercent);

            RefreshCalendar();
            RefreshSelectedDayDetail();
        }

        private void RefreshCalendar()
        {
            _calGrid.Children.Clear();
            _calMonthTitle.Text = _calendarMonth.ToString("MMMM yyyy", CultureInfo.InvariantCulture);

            DateTime firstOfMonth = new DateTime(_calendarMonth.Year, _calendarMonth.Month, 1);
            int daysInMonth = DateTime.DaysInMonth(_calendarMonth.Year, _calendarMonth.Month);
            // Monday = 0 .. Sunday = 6
            int offset = ((int)firstOfMonth.DayOfWeek + 6) % 7;

            for (int i = 0; i < offset; i++)
            {
                _calGrid.Children.Add(new Border { Height = 30, Margin = new Thickness(2) });
            }

            DateTime today = DateTime.Today;
            string todayStr = StreakEngine.FormatDate(today);

            for (int day = 1; day <= daysInMonth; day++)
            {
                DateTime dt = new DateTime(_calendarMonth.Year, _calendarMonth.Month, day);
                string dateStr = StreakEngine.FormatDate(dt);
                DayActivity act = StreakEngine.FindDay(_state, dateStr);

                Color cellBg = Color.FromRgb(20, 25, 36);
                Color cellText = TextDim;

                if (dt <= today && act != null)
                {
                    if (act.Status == DayStatus.Completed)
                    {
                        cellBg = Color.FromRgb(16, 115, 82);
                        cellText = Colors.White;
                    }
                    else if (act.Status == DayStatus.Partial)
                    {
                        cellBg = Color.FromRgb(146, 94, 14);
                        cellText = Colors.White;
                    }
                    else if (act.Status == DayStatus.Bunked)
                    {
                        if (dt < today)
                        {
                            cellBg = Color.FromRgb(153, 39, 45);
                            cellText = Colors.White;
                        }
                        else
                        {
                            cellBg = Color.FromRgb(38, 48, 70);
                            cellText = TextPrimary;
                        }
                    }
                }
                else if (dt == today)
                {
                    cellBg = Color.FromRgb(38, 48, 70);
                    cellText = TextPrimary;
                }

                bool isSelected = dateStr == _selectedHistoryDate;
                bool isToday = dateStr == todayStr;

                Border cell = new Border
                {
                    Height = 30,
                    Margin = new Thickness(2),
                    CornerRadius = new CornerRadius(6),
                    Background = BrushFrom(cellBg),
                    BorderBrush = BrushFrom(isSelected ? AccentCyan : (isToday ? TextMuted : Colors.Transparent)),
                    BorderThickness = new Thickness(isSelected ? 1.5 : (isToday ? 1 : 0)),
                    Cursor = Cursors.Hand
                };

                TextBlock num = new TextBlock
                {
                    Text = day.ToString(CultureInfo.InvariantCulture),
                    Foreground = BrushFrom(cellText),
                    FontSize = 11,
                    FontWeight = isToday ? FontWeights.Bold : FontWeights.Normal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                cell.Child = num;
                string capturedDate = dateStr;
                cell.MouseLeftButtonUp += delegate
                {
                    _selectedHistoryDate = capturedDate;
                    RefreshCalendar();
                    RefreshSelectedDayDetail();
                };

                _calGrid.Children.Add(cell);
            }
        }

        private void RefreshSelectedDayDetail()
        {
            DateTime dt = StreakEngine.ParseDate(_selectedHistoryDate, DateTime.Today);
            DayActivity act = StreakEngine.FindDay(_state, _selectedHistoryDate);
            DateTime today = DateTime.Today;

            StackPanel sp = new StackPanel();
            Grid head = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock dTitle = new TextBlock
            {
                Text = dt.ToString("ddd, MMM dd, yyyy", CultureInfo.InvariantCulture),
                Foreground = BrushFrom(TextPrimary),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold
            };
            Grid.SetColumn(dTitle, 0);
            head.Children.Add(dTitle);

            string statusLabel = "No Data";
            Color statusColor = TextDim;
            if (act != null)
            {
                if (act.Status == DayStatus.Completed) { statusLabel = "COMPLETED"; statusColor = AccentEmerald; }
                else if (act.Status == DayStatus.Partial) { statusLabel = "PARTIAL"; statusColor = AccentAmber; }
                else if (act.Status == DayStatus.Bunked)
                {
                    if (dt < today) { statusLabel = "BUNKED"; statusColor = AccentRed; }
                    else { statusLabel = "IN PROGRESS"; statusColor = AccentCyan; }
                }
                else { statusLabel = "NO DAILY TASKS"; statusColor = TextDim; }
            }

            TextBlock badge = new TextBlock
            {
                Text = statusLabel,
                Foreground = BrushFrom(statusColor),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(badge, 1);
            head.Children.Add(badge);
            sp.Children.Add(head);

            if (act == null)
            {
                sp.Children.Add(new TextBlock
                {
                    Text = dt > today ? "Future date." : "No activity tracked on this date.",
                    Foreground = BrushFrom(TextDim),
                    FontSize = 11
                });
            }
            else
            {
                sp.Children.Add(new TextBlock
                {
                    Text = string.Format("Daily: {0}/{1} done  •  One-time done: {2}",
                        act.CompletedDailyTasks, act.TotalDailyTasks, act.CompletedOnceTasks),
                    Foreground = BrushFrom(TextMuted),
                    FontSize = 11,
                    Margin = new Thickness(0, 0, 0, 4)
                });

                if (act.CompletedTaskTitles != null && act.CompletedTaskTitles.Count > 0)
                {
                    sp.Children.Add(new TextBlock
                    {
                        Text = "Done: " + string.Join(", ", act.CompletedTaskTitles.ToArray()),
                        Foreground = BrushFrom(AccentEmerald),
                        FontSize = 10.5,
                        TextWrapping = TextWrapping.Wrap
                    });
                }
                if (act.MissedDailyTitles != null && act.MissedDailyTitles.Count > 0)
                {
                    sp.Children.Add(new TextBlock
                    {
                        Text = "Missed: " + string.Join(", ", act.MissedDailyTitles.ToArray()),
                        Foreground = BrushFrom(dt < today ? AccentRed : TextMuted),
                        FontSize = 10.5,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 2, 0, 0)
                    });
                }
            }

            _dayDetailCard.Child = sp;
        }

        private void RefreshBunkedTab()
        {
            StreakStats stats = StreakEngine.ComputeStats(_state, DateTime.Today);

            StackPanel bannerStack = new StackPanel();
            if (stats.BunkedDaysCount == 0)
            {
                bannerStack.Children.Add(new TextBlock
                {
                    Text = "0 Bunked Days!",
                    Foreground = BrushFrom(AccentEmerald),
                    FontSize = 13.5,
                    FontWeight = FontWeights.Bold
                });
                bannerStack.Children.Add(new TextBlock
                {
                    Text = string.Format("You have been continuing for {0} day(s) without bunking a single full day.", stats.ContinuingDaysSpan),
                    Foreground = BrushFrom(TextMuted),
                    FontSize = 11.5,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 3, 0, 0)
                });
            }
            else
            {
                bannerStack.Children.Add(new TextBlock
                {
                    Text = string.Format("{0} Day(s) Bunked", stats.BunkedDaysCount),
                    Foreground = BrushFrom(AccentRed),
                    FontSize = 13.5,
                    FontWeight = FontWeights.Bold
                });
                bannerStack.Children.Add(new TextBlock
                {
                    Text = string.Format("Days where 0 daily tasks were completed (continuing {0}d total, {1}% full completion).",
                        stats.ContinuingDaysSpan, stats.ConsistencyPercent),
                    Foreground = BrushFrom(TextMuted),
                    FontSize = 11,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 3, 0, 0)
                });
            }
            _bunkedBanner.Child = bannerStack;

            _bunkedListPanel.Children.Clear();

            foreach (DayActivity act in stats.BunkedDays)
            {
                DateTime dt = StreakEngine.ParseDate(act.Date, DateTime.Today);
                int daysAgo = (DateTime.Today - dt).Days;

                Border card = new Border
                {
                    Background = BrushFrom(Color.FromRgb(42, 22, 28)),
                    BorderBrush = BrushFrom(Color.FromRgb(110, 42, 52)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(10, 8, 10, 8),
                    Margin = new Thickness(0, 0, 0, 6)
                };

                StackPanel sp = new StackPanel();
                Grid top = new Grid();
                top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                TextBlock dTxt = new TextBlock
                {
                    Text = dt.ToString("ddd, MMM dd, yyyy", CultureInfo.InvariantCulture),
                    Foreground = BrushFrom(TextPrimary),
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold
                };
                TextBlock agoTxt = new TextBlock
                {
                    Text = daysAgo == 1 ? "Yesterday" : string.Format("{0} days ago", daysAgo),
                    Foreground = BrushFrom(Color.FromRgb(252, 165, 165)),
                    FontSize = 10.5
                };
                Grid.SetColumn(dTxt, 0);
                Grid.SetColumn(agoTxt, 1);
                top.Children.Add(dTxt);
                top.Children.Add(agoTxt);
                sp.Children.Add(top);

                if (act.MissedDailyTitles != null && act.MissedDailyTitles.Count > 0)
                {
                    sp.Children.Add(new TextBlock
                    {
                        Text = string.Format("Skipped ({0}): {1}", act.TotalDailyTasks, string.Join(", ", act.MissedDailyTitles.ToArray())),
                        Foreground = BrushFrom(TextMuted),
                        FontSize = 11,
                        TextWrapping = TextWrapping.Wrap,
                        Margin = new Thickness(0, 3, 0, 0)
                    });
                }

                card.Child = sp;
                _bunkedListPanel.Children.Add(card);
            }
        }

        private void ApplyRoundedButtonTemplate(Button btn, double radius, Color normalBg, Color hoverBg)
        {
            ApplyRoundedButtonTemplate(btn, radius, BrushFrom(normalBg), BrushFrom(hoverBg));
        }

        private void ApplyRoundedButtonTemplate(Button btn, double radius, Brush normalBg, Color hoverBg)
        {
            ApplyRoundedButtonTemplate(btn, radius, normalBg, BrushFrom(hoverBg));
        }

        private void ApplyRoundedButtonTemplate(Button btn, double radius, Brush normalBg, Brush hoverBg)
        {
            ControlTemplate template = new ControlTemplate(typeof(Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.Name = "bd";
            border.SetValue(Border.BackgroundProperty, normalBg);
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(cp);

            template.VisualTree = border;

            Trigger hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, hoverBg, "bd"));
            template.Triggers.Add(hoverTrigger);

            btn.Template = template;
        }

        private void InitMidnightTimer()
        {
            _midnightTimer = new DispatcherTimer();
            _midnightTimer.Interval = TimeSpan.FromSeconds(30);
            _midnightTimer.Tick += delegate
            {
                if (StreakEngine.RolloverIfNeeded(_state, DateTime.Today))
                {
                    _selectedHistoryDate = StreakEngine.FormatDate(DateTime.Today);
                    StorageService.Save(_state);
                    RefreshAllUI();
                }
            };
            _midnightTimer.Start();
        }

        private void InitTrayIcon()
        {
            _trayIcon = new WinForms.NotifyIcon();
            _trayIcon.Text = "DailyPulse Task Widget";
            _trayIcon.Icon = CreateTrayIcon();
            _trayIcon.Visible = true;

            _trayIcon.MouseClick += delegate(object s, WinForms.MouseEventArgs e)
            {
                if (e.Button == WinForms.MouseButtons.Left)
                {
                    ToggleVisibility();
                }
            };

            WinForms.ContextMenuStrip menu = new WinForms.ContextMenuStrip();
            menu.Items.Add("Show / Hide Widget", null, delegate { ToggleVisibility(); });

            _trayTopMostItem = new WinForms.ToolStripMenuItem("Always on Top");
            _trayTopMostItem.Checked = _state.Settings.AlwaysOnTop;
            _trayTopMostItem.Click += delegate
            {
                _state.Settings.AlwaysOnTop = !_state.Settings.AlwaysOnTop;
                Topmost = _state.Settings.AlwaysOnTop;
                _trayTopMostItem.Checked = _state.Settings.AlwaysOnTop;
                StorageService.Save(_state);
                UpdatePinButtonVisual();
            };
            menu.Items.Add(_trayTopMostItem);

            _trayStartupItem = new WinForms.ToolStripMenuItem("Start with Windows");
            _trayStartupItem.Checked = _state.Settings.StartWithWindows;
            _trayStartupItem.Click += delegate
            {
                bool next = !_state.Settings.StartWithWindows;
                ToggleStartup(next);
                _startupCheckBox.IsChecked = next;
            };
            menu.Items.Add(_trayStartupItem);

            menu.Items.Add("Open Data Folder", null, delegate { OpenDataFolder(); });
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add("Exit DailyPulse", null, delegate { ExitApp(); });

            _trayIcon.ContextMenuStrip = menu;
        }

        private Drawing.Icon CreateTrayIcon()
        {
            Drawing.Bitmap bmp = new Drawing.Bitmap(32, 32);
            using (Drawing.Graphics g = Drawing.Graphics.FromImage(bmp))
            {
                g.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Drawing.Color.Transparent);
                using (Drawing.SolidBrush bg = new Drawing.SolidBrush(Drawing.Color.FromArgb(255, 16, 185, 129)))
                {
                    g.FillEllipse(bg, 2, 2, 28, 28);
                }
                using (Drawing.Pen pen = new Drawing.Pen(Drawing.Color.White, 3.2f))
                {
                    pen.StartCap = Drawing.Drawing2D.LineCap.Round;
                    pen.EndCap = Drawing.Drawing2D.LineCap.Round;
                    pen.LineJoin = Drawing.Drawing2D.LineJoin.Round;
                    g.DrawLines(pen, new Drawing.PointF[]
                    {
                        new Drawing.PointF(9f, 16.5f),
                        new Drawing.PointF(14f, 21.5f),
                        new Drawing.PointF(23f, 11.5f)
                    });
                }
            }
            IntPtr hIcon = bmp.GetHicon();
            return Drawing.Icon.FromHandle(hIcon);
        }

        public void ShowAndFocus()
        {
            if (!IsVisible) Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        private void ToggleVisibility()
        {
            if (IsVisible)
            {
                Hide();
            }
            else
            {
                ShowAndFocus();
            }
        }

        private void ToggleStartup(bool enabled)
        {
            _state.Settings.StartWithWindows = enabled;
            if (_trayStartupItem != null) _trayStartupItem.Checked = enabled;
            string exePath = Assembly.GetExecutingAssembly().Location;
            StorageService.SetStartupEnabled(enabled, exePath);
            StorageService.Save(_state);
        }

        private void OpenDataFolder()
        {
            try
            {
                string dir = StorageService.GetDataDirectory();
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", dir);
            }
            catch
            {
            }
        }

        private void ExitApp()
        {
            _isExiting = true;
            if (_midnightTimer != null) _midnightTimer.Stop();
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            StorageService.Save(_state);
            Close();
            Application.Current.Shutdown();
        }
    }
}

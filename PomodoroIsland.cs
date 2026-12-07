using System;
using System.Globalization;
using System.IO;
using IOPath = System.IO.Path;
using System.Media;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Drawing = System.Drawing;
using WinForms = System.Windows.Forms;

namespace PomodoroIsland
{
    internal enum Phase { Focus, ShortBreak, LongBreak }

    internal sealed class Cfg
    {
        public int FocusMin = 25;
        public int ShortMin = 5;
        public int LongMin = 15;
        public int LongEvery = 4;
        public bool AutoStartBreak = true;
        public bool AutoStartFocus = false;
        public bool Topmost = true;
        public double Left = double.NaN;
        public double Top = double.NaN;
    }

    internal static class Store
    {
        private static string Dir
        {
            get { return IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PomodoroIsland"); }
        }
        private static string FilePath
        {
            get { return IOPath.Combine(Dir, "config.ini"); }
        }
        private static int Int(string s, int fallback)
        {
            int v;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : fallback;
        }
        private static bool Bool(string s, bool fallback)
        {
            if (s == "1" || s.Equals("true", StringComparison.OrdinalIgnoreCase)) return true;
            if (s == "0" || s.Equals("false", StringComparison.OrdinalIgnoreCase)) return false;
            return fallback;
        }
        private static double Dbl(string s, double fallback)
        {
            double v;
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : fallback;
        }
        public static Cfg Load()
        {
            var c = new Cfg();
            try
            {
                if (!File.Exists(FilePath)) return c;
                foreach (string raw in File.ReadAllLines(FilePath))
                {
                    int i = raw.IndexOf('=');
                    if (i <= 0) continue;
                    string k = raw.Substring(0, i).Trim();
                    string v = raw.Substring(i + 1).Trim();
                    if (k == "focus") c.FocusMin = Int(v, c.FocusMin);
                    else if (k == "short") c.ShortMin = Int(v, c.ShortMin);
                    else if (k == "long") c.LongMin = Int(v, c.LongMin);
                    else if (k == "every") c.LongEvery = Int(v, c.LongEvery);
                    else if (k == "autoBreak") c.AutoStartBreak = Bool(v, c.AutoStartBreak);
                    else if (k == "autoFocus") c.AutoStartFocus = Bool(v, c.AutoStartFocus);
                    else if (k == "topmost") c.Topmost = Bool(v, c.Topmost);
                    else if (k == "left") c.Left = Dbl(v, c.Left);
                    else if (k == "top") c.Top = Dbl(v, c.Top);
                }
            }
            catch { }
            return c;
        }
        public static void Save(Cfg c)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                var lines = new string[]
                {
                    "focus=" + c.FocusMin.ToString(CultureInfo.InvariantCulture),
                    "short=" + c.ShortMin.ToString(CultureInfo.InvariantCulture),
                    "long=" + c.LongMin.ToString(CultureInfo.InvariantCulture),
                    "every=" + c.LongEvery.ToString(CultureInfo.InvariantCulture),
                    "autoBreak=" + (c.AutoStartBreak ? "1" : "0"),
                    "autoFocus=" + (c.AutoStartFocus ? "1" : "0"),
                    "topmost=" + (c.Topmost ? "1" : "0"),
                    "left=" + c.Left.ToString("0.##", CultureInfo.InvariantCulture),
                    "top=" + c.Top.ToString("0.##", CultureInfo.InvariantCulture)
                };
                File.WriteAllLines(FilePath, lines);
            }
            catch { }
        }
    }

    internal sealed class IslandWindow : Window
    {
        private readonly Cfg _cfg;
        private Phase _phase = Phase.Focus;
        private bool _running;
        private DateTime _endAt;
        private TimeSpan _remaining;
        private int _rounds;

        private DispatcherTimer _timer;
        private TextBlock _time;
        private TextBlock _label;
        private Ellipse _dot;
        private Border _track;
        private Border _fill;
        private Border _pill;

        private WinForms.NotifyIcon _tray;
        private WinForms.ContextMenuStrip _menu;
        private WinForms.ToolStripMenuItem _miPlay;
        private WinForms.ToolStripMenuItem _miTop;
        private WinForms.ToolStripMenuItem _miAuto;

        private bool _dragging;
        private bool _moved;
        private Point _dragStart;

        private static readonly Color FocusColor = Color.FromRgb(0xFF, 0x6B, 0x5B);
        private static readonly Color BreakColor = Color.FromRgb(0x3A, 0xE4, 0x89);
        private static readonly Color LongColor = Color.FromRgb(0x4E, 0xA8, 0xFF);
        private static readonly Color IdleColor = Color.FromRgb(0x8A, 0x8A, 0x8E);

        public IslandWindow()
        {
            _cfg = Store.Load();
            BuildWindow();
            BuildUi();
            BuildTimer();
            BuildTray();
            ResetPhase(Phase.Focus, false);
            ApplyPosition();
            UpdateUi();
            Loaded += delegate { ApplyPosition(); };
        }

        private void BuildWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = _cfg.Topmost;
            Width = 200;
            Height = 44;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Title = "Pomodoro Island";
        }

        private void BuildUi()
        {
            var root = new Grid();

            _pill = new Border();
            _pill.CornerRadius = new CornerRadius(22);
            _pill.Background = new SolidColorBrush(Color.FromArgb(0xF2, 0x11, 0x11, 0x13));
            _pill.BorderBrush = new SolidColorBrush(Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF));
            _pill.BorderThickness = new Thickness(1);
            _pill.Effect = new DropShadowEffect
            {
                BlurRadius = 22,
                ShadowDepth = 6,
                Direction = 270,
                Opacity = 0.38,
                Color = Colors.Black
            };
            root.Children.Add(_pill);

            var content = new Grid();
            content.Margin = new Thickness(14, 0, 14, 0);
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _dot = new Ellipse();
            _dot.Width = 8;
            _dot.Height = 8;
            _dot.Fill = new SolidColorBrush(IdleColor);
            _dot.VerticalAlignment = VerticalAlignment.Center;
            _dot.Margin = new Thickness(0, 0, 10, 0);
            Grid.SetColumn(_dot, 0);
            content.Children.Add(_dot);

            _time = new TextBlock();
            _time.Text = "25:00";
            _time.FontFamily = new FontFamily("Segoe UI");
            _time.FontSize = 18;
            _time.FontWeight = FontWeights.SemiBold;
            _time.Foreground = new SolidColorBrush(Color.FromArgb(0xFF, 0xF2, 0xF2, 0xF4));
            _time.VerticalAlignment = VerticalAlignment.Center;
            _time.Width = 70;
            _time.TextAlignment = TextAlignment.Center;
            Grid.SetColumn(_time, 1);
            content.Children.Add(_time);

            _label = new TextBlock();
            _label.Text = "点击开始";
            _label.FontFamily = new FontFamily("Segoe UI");
            _label.FontSize = 11;
            _label.Foreground = new SolidColorBrush(Color.FromArgb(0x8C, 0xFF, 0xFF, 0xFF));
            _label.VerticalAlignment = VerticalAlignment.Center;
            _label.Margin = new Thickness(9, 1, 0, 0);
            _label.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetColumn(_label, 2);
            content.Children.Add(_label);

            Grid.SetColumnSpan(content, 1);
            root.Children.Add(content);

            var bar = new Grid();
            bar.Height = 2.5;
            bar.Margin = new Thickness(14, 0, 14, 5);
            bar.VerticalAlignment = VerticalAlignment.Bottom;

            _track = new Border();
            _track.CornerRadius = new CornerRadius(1.5);
            _track.Background = new SolidColorBrush(Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF));
            bar.Children.Add(_track);

            _fill = new Border();
            _fill.CornerRadius = new CornerRadius(1.5);
            _fill.HorizontalAlignment = HorizontalAlignment.Left;
            _fill.Width = 0;
            _fill.Background = new SolidColorBrush(FocusColor);
            bar.Children.Add(_fill);

            root.Children.Add(bar);

            Content = root;

            MouseLeftButtonDown += OnDown;
            MouseMove += OnMove;
            MouseLeftButtonUp += OnUp;
            MouseRightButtonUp += OnRightUp;
        }

        private void BuildTimer()
        {
            _timer = new DispatcherTimer(DispatcherPriority.Normal);
            _timer.Interval = TimeSpan.FromMilliseconds(200);
            _timer.Tick += delegate { Tick(); };
            _timer.Start();
        }

        private void BuildTray()
        {
            _menu = new WinForms.ContextMenuStrip();
            _menu.ShowImageMargin = false;

            _miPlay = new WinForms.ToolStripMenuItem("开始");
            _miPlay.Click += delegate { Toggle(); };
            _menu.Items.Add(_miPlay);

            var miReset = new WinForms.ToolStripMenuItem("重置这一轮");
            miReset.Click += delegate { ResetPhase(_phase, true); };
            _menu.Items.Add(miReset);

            var miSkip = new WinForms.ToolStripMenuItem("跳过");
            miSkip.Click += delegate { Complete(true); };
            _menu.Items.Add(miSkip);

            _menu.Items.Add(new WinForms.ToolStripSeparator());

            var miSettings = new WinForms.ToolStripMenuItem("设置…");
            miSettings.Click += delegate { OpenSettings(); };
            _menu.Items.Add(miSettings);

            _miTop = new WinForms.ToolStripMenuItem("置顶");
            _miTop.Checked = _cfg.Topmost;
            _miTop.Click += delegate
            {
                _cfg.Topmost = !_cfg.Topmost;
                _miTop.Checked = _cfg.Topmost;
                Topmost = _cfg.Topmost;
                Store.Save(_cfg);
            };
            _menu.Items.Add(_miTop);

            _miAuto = new WinForms.ToolStripMenuItem("开机自启");
            _miAuto.Checked = IsAutoStart();
            _miAuto.Click += delegate
            {
                bool on = !IsAutoStart();
                SetAutoStart(on);
                _miAuto.Checked = on;
            };
            _menu.Items.Add(_miAuto);

            _menu.Items.Add(new WinForms.ToolStripSeparator());

            var miExit = new WinForms.ToolStripMenuItem("退出");
            miExit.Click += delegate { ExitApp(); };
            _menu.Items.Add(miExit);

            _menu.Opening += delegate
            {
                _miPlay.Text = _running ? "暂停" : "开始";
                _miTop.Checked = _cfg.Topmost;
                _miAuto.Checked = IsAutoStart();
            };

            _tray = new WinForms.NotifyIcon();
            _tray.Icon = MakeIcon();
            _tray.Text = "番茄钟";
            _tray.Visible = true;
            _tray.ContextMenuStrip = _menu;
            _tray.DoubleClick += delegate
            {
                if (Visibility == Visibility.Visible) Hide();
                else Show();
            };
        }

        private static Drawing.Icon MakeIcon()
        {
            using (var bmp = new Drawing.Bitmap(32, 32))
            {
                using (var g = Drawing.Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.Clear(Drawing.Color.Transparent);
                    using (var body = new Drawing.SolidBrush(Drawing.Color.FromArgb(255, 255, 99, 88)))
                    {
                        g.FillEllipse(body, 3, 7, 26, 24);
                    }
                    using (var leaf = new Drawing.SolidBrush(Drawing.Color.FromArgb(255, 58, 228, 137)))
                    {
                        g.FillEllipse(leaf, 12, 2, 8, 9);
                    }
                }
                IntPtr h = bmp.GetHicon();
                return Drawing.Icon.FromHandle(h);
            }
        }

        private void ApplyPosition()
        {
            double screenW = SystemParameters.PrimaryScreenWidth;
            double screenH = SystemParameters.PrimaryScreenHeight;
            double l = _cfg.Left;
            double t = _cfg.Top;
            bool ok = !double.IsNaN(l) && !double.IsNaN(t)
                && l > -Width + 40 && l < screenW - 60
                && t > -Height + 10 && t < screenH - 60;
            if (!ok)
            {
                l = (screenW - Width) / 2.0;
                t = 8;
            }
            Left = l;
            Top = t;
        }

        private int Duration(Phase p)
        {
            if (p == Phase.Focus) return Math.Max(1, _cfg.FocusMin) * 60;
            if (p == Phase.ShortBreak) return Math.Max(1, _cfg.ShortMin) * 60;
            return Math.Max(1, _cfg.LongMin) * 60;
        }

        private void ResetPhase(Phase p, bool keepRunning)
        {
            _phase = p;
            _remaining = TimeSpan.FromSeconds(Duration(p));
            _running = false;
            if (keepRunning) Start();
            UpdateUi();
        }

        private void Start()
        {
            if (_remaining.TotalSeconds <= 0) _remaining = TimeSpan.FromSeconds(Duration(_phase));
            _endAt = DateTime.Now.Add(_remaining);
            _running = true;
            UpdateUi();
        }

        private void Pause()
        {
            TimeSpan left = _endAt - DateTime.Now;
            _remaining = left > TimeSpan.Zero ? left : TimeSpan.Zero;
            _running = false;
            UpdateUi();
        }

        private void Toggle()
        {
            if (_running) Pause();
            else Start();
        }

        private void Tick()
        {
            if (!_running) return;
            TimeSpan left = _endAt - DateTime.Now;
            if (left <= TimeSpan.Zero)
            {
                Complete(false);
                return;
            }
            _remaining = left;
            UpdateUi();
        }

        private void Complete(bool skipped)
        {
            bool wasFocus = _phase == Phase.Focus;
            _running = false;

            if (wasFocus)
            {
                _rounds++;
                Phase next = (_rounds % Math.Max(1, _cfg.LongEvery) == 0) ? Phase.LongBreak : Phase.ShortBreak;
                _phase = next;
                _remaining = TimeSpan.FromSeconds(Duration(next));
                if (!skipped) Notify("专注完成", "休息一下，第 " + _rounds + " 轮完成", true);
                if (_cfg.AutoStartBreak && !skipped) Start();
            }
            else
            {
                _phase = Phase.Focus;
                _remaining = TimeSpan.FromSeconds(Duration(Phase.Focus));
                if (!skipped) Notify("休息结束", "开始第 " + (_rounds + 1) + " 轮专注", true);
                if (_cfg.AutoStartFocus && !skipped) Start();
            }
            UpdateUi();
        }

        private void Notify(string title, string body, bool sound)
        {
            try
            {
                if (sound) SystemSounds.Asterisk.Play();
                _tray.ShowBalloonTip(4000, title, body, WinForms.ToolTipIcon.None);
            }
            catch { }
        }

        private void UpdateUi()
        {
            int totalSec = Duration(_phase);
            double leftSec = Math.Max(0, _remaining.TotalSeconds);
            int m = (int)(leftSec / 60);
            int s = (int)(leftSec % 60);
            _time.Text = string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", m, s);

            Color accent;
            string label;
            if (_phase == Phase.Focus)
            {
                accent = _running ? FocusColor : IdleColor;
                label = _running ? "专注中" : "专注";
            }
            else if (_phase == Phase.ShortBreak)
            {
                accent = _running ? BreakColor : IdleColor;
                label = _running ? "休息中" : "短休息";
            }
            else
            {
                accent = _running ? LongColor : IdleColor;
                label = _running ? "长休息中" : "长休息";
            }

            _dot.Fill = new SolidColorBrush(accent);
            _fill.Background = new SolidColorBrush(accent);
            _label.Text = label;

            double ratio = totalSec > 0 ? 1.0 - (leftSec / totalSec) : 0;
            if (ratio < 0) ratio = 0;
            if (ratio > 1) ratio = 1;
            double w = _track.ActualWidth;
            _fill.Width = w > 0 ? w * ratio : 0;

            _miPlay.Text = _running ? "暂停" : "开始";
        }

        private void OnDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            _dragging = true;
            _moved = false;
            _dragStart = e.GetPosition(this);
        }

        private void OnMove(object sender, MouseEventArgs e)
        {
            if (!_dragging || _moved) return;
            Point p = e.GetPosition(this);
            double dx = p.X - _dragStart.X;
            double dy = p.Y - _dragStart.Y;
            if (Math.Abs(dx) <= 4 && Math.Abs(dy) <= 4) return;
            _dragging = false;
            _moved = true;
            try { DragMove(); }
            catch { }
            _cfg.Left = Left;
            _cfg.Top = Top;
            Store.Save(_cfg);
        }

        private void OnUp(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            if (!_dragging) return;
            _dragging = false;
            if (e.ClickCount >= 2) ResetPhase(_phase, false);
            else Toggle();
        }

        private void OnRightUp(object sender, MouseButtonEventArgs e)
        {
            _menu.Show(WinForms.Cursor.Position);
        }

        private void OpenSettings()
        {
            bool wasRunning = _running;
            Pause();
            var dlg = new SettingsWindow(_cfg);
            dlg.Owner = this;
            dlg.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            bool? ok = dlg.ShowDialog();
            if (ok == true)
            {
                Store.Save(_cfg);
                if (_phase != Phase.Focus) _remaining = TimeSpan.FromSeconds(Duration(_phase));
                else if (!wasRunning) _remaining = TimeSpan.FromSeconds(Duration(_phase));
                else _remaining = TimeSpan.FromSeconds(Duration(_phase));
                _running = false;
            }
            UpdateUi();
        }

        private static bool IsAutoStart()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", false))
                {
                    if (key == null) return false;
                    return key.GetValue("PomodoroIsland") != null;
                }
            }
            catch { return false; }
        }

        private static void SetAutoStart(bool on)
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                {
                    if (key == null) return;
                    if (on)
                    {
                        string exe = Assembly.GetEntryAssembly().Location;
                        key.SetValue("PomodoroIsland", "\"" + exe + "\"");
                    }
                    else
                    {
                        key.DeleteValue("PomodoroIsland", false);
                    }
                }
            }
            catch { }
        }

        public void RenderPreview(string path)
        {
            var root = Content as Grid;
            if (root == null) return;

            root.Width = Width;
            root.Height = Height;
            root.HorizontalAlignment = HorizontalAlignment.Center;
            root.VerticalAlignment = VerticalAlignment.Center;

            var canvas = new Grid();
            canvas.Width = 240;
            canvas.Height = 64;
            var bg = new LinearGradientBrush();
            bg.StartPoint = new Point(0, 0);
            bg.EndPoint = new Point(1, 1);
            bg.GradientStops.Add(new GradientStop(Color.FromRgb(0xF7, 0xF7, 0xFA), 0));
            bg.GradientStops.Add(new GradientStop(Color.FromRgb(0xE4, 0xE4, 0xEC), 1));
            canvas.Background = bg;
            Content = null;
            canvas.Children.Add(root);

            _phase = Phase.Focus;
            _running = true;
            _remaining = TimeSpan.FromSeconds(25 * 60 - 187);

            canvas.Measure(new Size(240, 64));
            canvas.Arrange(new Rect(0, 0, 240, 64));
            UpdateUi();
            canvas.UpdateLayout();

            double scale = 3;
            var bmp = new RenderTargetBitmap((int)(240 * scale), (int)(64 * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bmp.Render(canvas);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = File.Create(path)) enc.Save(fs);
        }

        private void ExitApp()
        {
            try
            {
                if (_tray != null) { _tray.Visible = false; _tray.Dispose(); }
            }
            catch { }
            Application.Current.Shutdown();
        }
    }

    internal sealed class SettingsWindow : Window
    {
        private readonly Cfg _cfg;
        private readonly TextBox _focus;
        private readonly TextBox _short;
        private readonly TextBox _long;
        private readonly TextBox _every;
        private readonly CheckBox _autoBreak;
        private readonly CheckBox _autoFocus;

        public SettingsWindow(Cfg cfg)
        {
            _cfg = cfg;
            Title = "番茄钟设置";
            Width = 340;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;

            var root = new Border();
            root.CornerRadius = new CornerRadius(16);
            root.Background = new SolidColorBrush(Color.FromRgb(0x1C, 0x1C, 0x1F));
            root.BorderBrush = new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF));
            root.BorderThickness = new Thickness(1);
            root.Padding = new Thickness(22);
            root.Effect = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 8, Opacity = 0.5, Color = Colors.Black };

            var panel = new StackPanel();
            root.Child = panel;

            AddTitle(panel, "番茄钟设置");
            _focus = AddRow(panel, "专注（分钟）", cfg.FocusMin);
            _short = AddRow(panel, "短休息（分钟）", cfg.ShortMin);
            _long = AddRow(panel, "长休息（分钟）", cfg.LongMin);
            _every = AddRow(panel, "每几轮长休息", cfg.LongEvery);

            _autoBreak = AddCheck(panel, "专注结束自动开始休息", cfg.AutoStartBreak);
            _autoFocus = AddCheck(panel, "休息结束自动开始下一轮", cfg.AutoStartFocus);

            var row = new StackPanel();
            row.Orientation = Orientation.Horizontal;
            row.HorizontalAlignment = HorizontalAlignment.Right;
            row.Margin = new Thickness(0, 18, 0, 0);

            var cancel = MakeButton("取消");
            cancel.Click += delegate { DialogResult = false; Close(); };
            row.Children.Add(cancel);

            var save = MakeButton("保存");
            save.Margin = new Thickness(10, 0, 0, 0);
            save.Click += delegate { Save(); };
            row.Children.Add(save);

            panel.Children.Add(row);
            Content = root;

            MouseLeftButtonDown += delegate (object s, MouseButtonEventArgs e) { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        }

        private void AddTitle(Panel panel, string text)
        {
            var t = new TextBlock();
            t.Text = text;
            t.FontSize = 16;
            t.FontWeight = FontWeights.SemiBold;
            t.Foreground = new SolidColorBrush(Color.FromRgb(0xF2, 0xF2, 0xF4));
            t.Margin = new Thickness(0, 0, 0, 16);
            panel.Children.Add(t);
        }

        private TextBox AddRow(Panel panel, string label, int value)
        {
            var g = new Grid();
            g.Margin = new Thickness(0, 0, 0, 10);
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });

            var l = new TextBlock();
            l.Text = label;
            l.FontSize = 13;
            l.Foreground = new SolidColorBrush(Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF));
            l.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(l, 0);
            g.Children.Add(l);

            var box = new TextBox();
            box.Text = value.ToString(CultureInfo.InvariantCulture);
            box.Background = new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x2E));
            box.Foreground = new SolidColorBrush(Color.FromRgb(0xF2, 0xF2, 0xF4));
            box.BorderBrush = new SolidColorBrush(Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF));
            box.Padding = new Thickness(8, 4, 8, 4);
            box.HorizontalContentAlignment = HorizontalAlignment.Center;
            Grid.SetColumn(box, 1);
            g.Children.Add(box);

            panel.Children.Add(g);
            return box;
        }

        private CheckBox AddCheck(Panel panel, string text, bool value)
        {
            var cb = new CheckBox();
            cb.Content = text;
            cb.IsChecked = value;
            cb.FontSize = 13;
            cb.Foreground = new SolidColorBrush(Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF));
            cb.Margin = new Thickness(0, 4, 0, 0);
            panel.Children.Add(cb);
            return cb;
        }

        private static Button MakeButton(string text)
        {
            var b = new Button();
            b.Content = text;
            b.Padding = new Thickness(18, 6, 18, 6);
            b.Background = new SolidColorBrush(Color.FromRgb(0x2C, 0x2C, 0x31));
            b.Foreground = new SolidColorBrush(Color.FromRgb(0xF2, 0xF2, 0xF4));
            b.BorderBrush = new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF));
            b.BorderThickness = new Thickness(1);
            return b;
        }

        private void Save()
        {
            int f, s, l, e;
            if (!int.TryParse(_focus.Text.Trim(), out f) || f < 1 || f > 180) { Warn("专注时长需要 1–180 分钟"); return; }
            if (!int.TryParse(_short.Text.Trim(), out s) || s < 1 || s > 60) { Warn("短休息需要 1–60 分钟"); return; }
            if (!int.TryParse(_long.Text.Trim(), out l) || l < 1 || l > 90) { Warn("长休息需要 1–90 分钟"); return; }
            if (!int.TryParse(_every.Text.Trim(), out e) || e < 1 || e > 12) { Warn("长休息间隔需要 1–12 轮"); return; }

            _cfg.FocusMin = f;
            _cfg.ShortMin = s;
            _cfg.LongMin = l;
            _cfg.LongEvery = e;
            _cfg.AutoStartBreak = _autoBreak.IsChecked == true;
            _cfg.AutoStartFocus = _autoFocus.IsChecked == true;
            DialogResult = true;
            Close();
        }

        private void Warn(string msg)
        {
            WinForms.MessageBox.Show(msg, "番茄钟", WinForms.MessageBoxButtons.OK, WinForms.MessageBoxIcon.Warning);
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            if (args != null && args.Length >= 2 && args[0] == "--shot")
            {
                var win = new IslandWindow();
                win.RenderPreview(args[1]);
                return;
            }
            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.Run(new IslandWindow());
        }
    }
}
// NightShift: shuts down or suspends the PC once Steam has finished downloading.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Path = System.IO.Path;
using ShapePath = System.Windows.Shapes.Path;

namespace NightShift
{
    sealed class Settings
    {
        public string Action = "shutdown";
        public int Delay = 3;
        public string Language = T.Default();

        // The latest time of day, in minutes after midnight. Only the time is remembered:
        // the switch itself is off at every start, so a forgotten setting cannot surprise anyone.
        public int Latest = 7 * 60;

        public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NightShift");
        static readonly string FilePath = Path.Combine(Folder, "ayarlar.json");

        public static Settings Load()
        {
            var settings = new Settings();
            try
            {
                if (!File.Exists(FilePath)) return settings;
                string json = File.ReadAllText(FilePath);
                string action = Regex.Match(json, "\"Action\"\\s*:\\s*\"(\\w+)\"").Groups[1].Value;
                if (action == "shutdown" || action == "sleep") settings.Action = action;
                string language = Regex.Match(json, "\"Language\"\\s*:\\s*\"(\\w+)\"").Groups[1].Value;
                if (Array.IndexOf(T.Codes, language) >= 0) settings.Language = language;
                string delay = Regex.Match(json, "\"Delay\"\\s*:\\s*(\\d+)").Groups[1].Value;
                // Values saved by older versions map to the nearest current option.
                if (delay == "1") settings.Delay = 1;
                else if (delay == "2" || delay == "3") settings.Delay = 3;
                else if (delay == "5" || delay == "10") settings.Delay = 5;
                int latest;
                if (int.TryParse(Regex.Match(json, "\"Latest\"\\s*:\\s*(\\d+)").Groups[1].Value, out latest) && latest < 24 * 60)
                    settings.Latest = latest - latest % 15;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return settings;
        }

        public void Save()
        {
#if !TEST
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(FilePath, "{\r\n    \"Action\": \"" + Action + "\",\r\n    \"Delay\": " + Delay + ",\r\n    \"Latest\": " + Latest + ",\r\n    \"Language\": \"" + Language + "\"\r\n}\r\n", Encoding.UTF8);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
#endif
        }
    }

    // The last 10 shutdowns, sleeps and errors, one per line: time|kind|reason.
    static class History
    {
        const int Limit = 10;
        public static string FilePath = Path.Combine(Settings.Folder, "gecmis.txt");

        // Newest first.
        public static List<string[]> Read()
        {
            try
            {
                if (File.Exists(FilePath))
                    return File.ReadAllLines(FilePath).Select(l => l.Split('|')).Where(p => p.Length == 3).Reverse().Take(Limit).ToList();
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return new List<string[]>();
        }

        public static void Add(string kind, string reason)
        {
            try
            {
                var lines = File.Exists(FilePath) ? File.ReadAllLines(FilePath).ToList() : new List<string>();
                lines.Add(DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "|" + kind + "|" + reason);
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                File.WriteAllLines(FilePath, lines.Skip(Math.Max(0, lines.Count - Limit)).ToArray());
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    sealed partial class App
    {
        const string Muted = "#9D93C0";
        const string Soft = "#B7A5F5";
        const string Tiffany = "#19D3CC";
        const string Violet = "#7C5CE6";
        const string Red = "#FF5C75";
        const string White = "#F5F3FF";

        [DllImport("shell32.dll")]
        static extern int SetCurrentProcessExplicitAppUserModelID([MarshalAs(UnmanagedType.LPWStr)] string id);

        [DllImport("kernel32.dll")]
        static extern uint SetThreadExecutionState(uint flags);

        [StructLayout(LayoutKind.Sequential)]
        struct Bounds { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        static extern bool GetWindowRect(IntPtr window, out Bounds bounds);

        const uint KeepAwake = 0x80000001;
        const uint AllowSleep = 0x80000000;

        readonly Settings config = Settings.Load();
        readonly Window form;
        readonly Window warn;

        // Main window
        readonly Panel titleBar, queue;
        readonly Button closeButton, minButton, mainButton;
        readonly ShapePath arc, glow;
        readonly Ellipse head;
        readonly TextBlock percent, gameName, sizeLine, info, queueTitle, queueTotal, status;
        readonly Border infoBox, queueBadge;
        readonly TextBlock queueLabel, whenLabel, delayLabel;
        readonly Button langButton;
        readonly Border storeTabs;
        readonly RadioButton tabSteam, tabEpic;
        readonly Grid tabGrid;
        readonly Border tabPill;
        readonly TranslateTransform tabShift;
        string pillAt;
        string view = "steam";
        bool viewChosen;
        bool settingTabs;
        readonly Popup langPopup;
        SteamData lastData;
        readonly RadioButton shutdownChoice, sleepChoice;

        // Countdown window
        readonly TextBlock warnTitle, warnInfo, clock;
        readonly Button cancelButton, nowButton;
        readonly ShapePath warnArc, warnGlow;

        // Latest time and history page
        readonly CheckBox latestSwitch;
        readonly RepeatButton latestMinus, latestPlus;
        readonly TextBlock latestLabel, latestTime, historyTitle;
        readonly Panel latestPanel, mainPage, historyPage, historyList;
        readonly Button historyButton, backButton;
        DateTime? latest;   // when to act even if the downloads are not done; null when off
        bool forced;        // the running countdown was started by that time
        int readFailures;

        bool watching;
        readonly HashSet<string> tracked = new HashSet<string>();
        readonly Dictionary<string, DateTime> unresolved = new Dictionary<string, DateTime>();
        int clear;
        int tick;
        DateTime? deadline;
        TimeSpan countdown = TimeSpan.FromMinutes(3);
        bool sessionEnding;
        DateTime? lastTick;
        readonly Dictionary<string, double> shown = new Dictionary<string, double>();
        string queueKey;
        bool exiting;
        bool filled;
        bool filling;
        double target;
        Task<SteamData> job;
        Task<SteamData> probe;
        Action<SteamData> probeDone;
        bool animating;
        RotateTransform spin;

        readonly DispatcherTimer timer = new DispatcherTimer();
        readonly Stopwatch fillClock = new Stopwatch();

        static string Resource(string name)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
                return reader.ReadToEnd();
        }

        static T Find<T>(Window window, string name) where T : class
        {
            var element = window.FindName(name) as T;
            if (element == null) throw new InvalidOperationException("Missing element: " + name);
            return element;
        }

        static Brush Paint(string hex)
        {
            return (Brush)new BrushConverter().ConvertFromString(hex);
        }

        static Color Rgb(string hex)
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }

        static void Loop(IAnimatable item, DependencyProperty property, double from, double to, double seconds, bool reverse, int fps)
        {
            var animation = new DoubleAnimation(from, to, new Duration(TimeSpan.FromSeconds(seconds)));
            animation.RepeatBehavior = RepeatBehavior.Forever;
            animation.AutoReverse = reverse;
            Timeline.SetDesiredFrameRate(animation, fps);
            item.BeginAnimation(property, animation);
        }

        App()
        {
            form = (Window)XamlReader.Parse(Resource("Main.xaml"));
            warn = (Window)XamlReader.Parse(Resource("Warn.xaml"));

            // Flowing frame colours. The halo lives on its own cached layer so it is not
            // blurred again on every frame.
            var layers = (Grid)form.Content;
            var frame = (Border)layers.Children[0];
            var halo = new Border { CornerRadius = frame.CornerRadius, Background = frame.Background, Effect = frame.Effect, CacheMode = new BitmapCache() };
            frame.Effect = null;
            frame.Background = null;
            layers.Children.Insert(0, halo);
            spin = new RotateTransform(0, 0.5, 0.5);
            frame.BorderBrush.RelativeTransform = spin;

            // The countdown window frame blinks red.
            var alarm = (Border)((Grid)warn.Content).Children[0];
            var alarmBrush = new SolidColorBrush(Rgb(Red));
            alarm.BorderBrush = alarmBrush;
            Loop(alarmBrush, Brush.OpacityProperty, 1, 0.2, 0.55, true, 30);

            titleBar = Find<Panel>(form, "TitleBar");
            closeButton = Find<Button>(form, "CloseButton");
            minButton = Find<Button>(form, "MinButton");
            arc = Find<ShapePath>(form, "Arc");
            glow = Find<ShapePath>(form, "Glow");
            head = Find<Ellipse>(form, "Head");
            percent = Find<TextBlock>(form, "Percent");
            gameName = Find<TextBlock>(form, "GameName");
            sizeLine = Find<TextBlock>(form, "SizeLine");
            info = Find<TextBlock>(form, "Info");
            infoBox = Find<Border>(form, "InfoBox");
            queueTitle = Find<TextBlock>(form, "QueueTitle");
            queueBadge = Find<Border>(form, "QueueBadge");
            queueTotal = Find<TextBlock>(form, "QueueTotal");
            queue = Find<Panel>(form, "Queue");
            shutdownChoice = Find<RadioButton>(form, "ShutdownChoice");
            sleepChoice = Find<RadioButton>(form, "SleepChoice");
            mainButton = Find<Button>(form, "MainButton");
            status = Find<TextBlock>(form, "Status");
            queueLabel = Find<TextBlock>(form, "QueueLabel");
            whenLabel = Find<TextBlock>(form, "WhenLabel");
            delayLabel = Find<TextBlock>(form, "DelayLabel");
            langButton = Find<Button>(form, "LangButton");
            langPopup = Find<Popup>(form, "LangPopup");
            storeTabs = Find<Border>(form, "StoreTabs");
            tabSteam = Find<RadioButton>(form, "TabSteam");
            tabEpic = Find<RadioButton>(form, "TabEpic");
            tabGrid = Find<Grid>(form, "TabGrid");
            tabPill = Find<Border>(form, "TabPill");
            tabShift = Find<TranslateTransform>(form, "TabShift");

            latestSwitch = Find<CheckBox>(form, "LatestSwitch");
            latestMinus = Find<RepeatButton>(form, "LatestMinus");
            latestPlus = Find<RepeatButton>(form, "LatestPlus");
            latestLabel = Find<TextBlock>(form, "LatestLabel");
            latestTime = Find<TextBlock>(form, "LatestTime");
            latestPanel = Find<Panel>(form, "LatestPanel");
            mainPage = Find<Panel>(form, "MainPage");
            historyPage = Find<Panel>(form, "HistoryPage");
            historyList = Find<Panel>(form, "HistoryList");
            historyTitle = Find<TextBlock>(form, "HistoryTitle");
            historyButton = Find<Button>(form, "HistoryButton");
            backButton = Find<Button>(form, "BackButton");

            warnTitle = Find<TextBlock>(warn, "WarnTitle");
            warnInfo = Find<TextBlock>(warn, "WarnInfo");
            clock = Find<TextBlock>(warn, "Clock");
            cancelButton = Find<Button>(warn, "CancelButton");
            nowButton = Find<Button>(warn, "NowButton");
            warnArc = Find<ShapePath>(warn, "WarnArc");
            warnGlow = Find<ShapePath>(warn, "WarnGlow");

            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("NightShift.ico"))
            {
                var icon = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                form.Icon = icon;
                warn.Icon = icon;
                Find<Image>(form, "Logo").Source = icon;
            }

            Animate(true);
            WireEvents();
            ApplyLanguage();
            SetMainButton(false);
            SetStatus("", Muted);
            // The first read happens in the background: the window must appear at once.
            RequestView();
        }

        // Starts or stops every endless animation of the main window.
        void Animate(bool on)
        {
            if (on == animating) return;
            animating = on;

            Action<IAnimatable, DependencyProperty, double, double, double, double, bool> run =
                (item, property, from, to, seconds, begin, reverse) =>
                {
                    if (!on) { item.BeginAnimation(property, null); return; }
                    var animation = new DoubleAnimation(from, to, new Duration(TimeSpan.FromSeconds(seconds)));
                    animation.BeginTime = TimeSpan.FromSeconds(begin);
                    animation.RepeatBehavior = RepeatBehavior.Forever;
                    animation.AutoReverse = reverse;
                    Timeline.SetDesiredFrameRate(animation, 60);
                    item.BeginAnimation(property, animation);
                };

            run(spin, RotateTransform.AngleProperty, 0, 360, 9, 0, false);
            run(Find<Canvas>(form, "GlowLayer"), UIElement.OpacityProperty, 0.45, 1, 1.6, 0, true);
            foreach (var wave in new[] { new { Name = "A", Begin = 0.0 }, new { Name = "B", Begin = 1.2 } })
            {
                var scale = Find<ScaleTransform>(form, "Wave" + wave.Name);
                run(scale, ScaleTransform.ScaleXProperty, 1, 1.15, 2.4, wave.Begin, false);
                run(scale, ScaleTransform.ScaleYProperty, 1, 1.15, 2.4, wave.Begin, false);
                run(Find<Ellipse>(form, "Ring" + wave.Name), UIElement.OpacityProperty, 0.8, 0, 2.4, wave.Begin, false);
            }
        }

        // Hidden means minimized, or another window covers this one completely. A window
        // that is merely unfocused but visible keeps animating.
        bool Hidden()
        {
            if (form.WindowState == WindowState.Minimized) return true;
            IntPtr own = new System.Windows.Interop.WindowInteropHelper(form).Handle;
            IntPtr front = GetForegroundWindow();
            if (own == IntPtr.Zero || front == IntPtr.Zero || front == own || warn.IsActive) return false;
            Bounds mine, other;
            if (!GetWindowRect(own, out mine) || !GetWindowRect(front, out other)) return false;
            return other.Left <= mine.Left && other.Top <= mine.Top && other.Right >= mine.Right && other.Bottom >= mine.Bottom;
        }

        void WireEvents()
        {
            form.StateChanged += (s, e) => Animate(!Hidden());
            form.Activated += (s, e) => Animate(true);
            titleBar.MouseLeftButtonDown += (s, e) => form.DragMove();
            closeButton.Click += (s, e) => form.Close();
            // When Windows itself is shutting down or logging off, no question may hold it up.
            form.SourceInitialized += (s, e) =>
            {
                var source = (System.Windows.Interop.HwndSource)PresentationSource.FromVisual(form);
                source.AddHook((IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled) =>
                {
                    if (message == 0x11 || message == 0x16) sessionEnding = true;
                    return IntPtr.Zero;
                });
            };
            // Quitting while watching means nothing will happen when the downloads finish: ask first.
            form.Closing += (s, e) =>
            {
                if (watching && !sessionEnding && MessageBox.Show(form, T.Get("confirmExit"), "NightShift", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                    e.Cancel = true;
            };
            minButton.Click += (s, e) => form.WindowState = WindowState.Minimized;
            mainButton.Click += (s, e) => { if (watching) ResetWatch("", Muted); else StartWatch(); };

            shutdownChoice.IsChecked = config.Action == "shutdown";
            sleepChoice.IsChecked = config.Action == "sleep";
            shutdownChoice.Checked += (s, e) => Choose("shutdown");
            sleepChoice.Checked += (s, e) => Choose("sleep");

            Find<RadioButton>(form, "D" + config.Delay).IsChecked = true;
            foreach (int minutes in new[] { 1, 3, 5 })
            {
                int value = minutes;
                Find<RadioButton>(form, "D" + value).Checked += (s, e) => { config.Delay = value; config.Save(); };
            }

            ShowLatest();
            latestSwitch.Checked += (s, e) => { ShowLatest(); ArmLatest(); };
            latestSwitch.Unchecked += (s, e) => { ShowLatest(); ArmLatest(); };
            latestMinus.Click += (s, e) => StepLatest(-15);
            latestPlus.Click += (s, e) => StepLatest(15);
            historyButton.Click += (s, e) => ShowHistory(true);
            backButton.Click += (s, e) => ShowHistory(false);

            langButton.Click += (s, e) => langPopup.IsOpen = !langPopup.IsOpen;
            for (int i = 0; i < T.Codes.Length; i++)
            {
                string code = T.Codes[i];
                var item = Find<Button>(form, "Lang" + code.ToUpperInvariant());
                item.Content = T.Names[i];
                item.Click += (s, e) =>
                {
                    langPopup.IsOpen = false;
                    config.Language = code;
                    config.Save();
                    ApplyLanguage();
                };
            }

            tabGrid.SizeChanged += (s, e) => MovePill(false);
            tabSteam.Checked += (s, e) => ChooseStore("steam");
            tabEpic.Checked += (s, e) => ChooseStore("epic");

            cancelButton.Click += (s, e) => ResetWatch("", Muted);
            nowButton.Click += (s, e) => FinalAction();
            // Alt+F4 must not destroy the countdown window; it counts as "stop".
            warn.Closing += (s, e) => { if (!exiting) { e.Cancel = true; ResetWatch("", Muted); } };

            timer.Interval = TimeSpan.FromSeconds(1);
            timer.Tick += (s, e) => Tick();

            // The ring fills from zero once the window is on screen.
            if (target > 0) percent.Text = Pct(0);
            form.ContentRendered += (s, e) =>
            {
                filling = true;
                fillClock.Start();
                CompositionTarget.Rendering += FillStep;
            };
        }

        // Sets every text of both windows in the chosen language.
        void ApplyLanguage()
        {
            T.Language = config.Language;
            queueLabel.Text = T.Get("queue");
            whenLabel.Text = T.Get("when");
            delayLabel.Text = T.Get("delay");
            shutdownChoice.Content = T.Get("shutdown");
            sleepChoice.Content = T.Get("sleep");
            foreach (int minutes in new[] { 1, 3, 5 })
                Find<RadioButton>(form, "D" + minutes).Content = T.F("minutes", minutes);
            closeButton.ToolTip = T.Get("close");
            minButton.ToolTip = T.Get("minimize");
            langButton.ToolTip = T.Get("language");
            langButton.Content = config.Language.ToUpperInvariant();
            for (int i = 0; i < T.Codes.Length; i++)
                Find<Button>(form, "Lang" + T.Codes[i].ToUpperInvariant()).Background = Paint(T.Codes[i] == config.Language ? Violet : "#2A2147");
            cancelButton.Content = T.Get("stop");
            latestLabel.Text = T.Get("latest");
            latestLabel.ToolTip = T.Get("latest");
            historyButton.Content = T.Get("history");
            historyTitle.Text = T.Get("history");
            backButton.Content = "‹  " + T.Get("back");
            if (historyPage.Visibility == Visibility.Visible) FillHistory();
            SetMainButton(watching);
            SetWarnTexts();
            if (deadline == null) SetStatus("", Muted);
            queueKey = null;
            ShowDownload(lastData ?? new SteamData());
        }

        void Choose(string action)
        {
            config.Action = action;
            config.Save();
            // The countdown window must say what will really happen.
            SetWarnTexts();
            if (watching && deadline == null) SetStatus("", Soft);
        }

        void ShowLatest()
        {
            latestTime.Text = (config.Latest / 60).ToString("00") + ":" + (config.Latest % 60).ToString("00");
            latestPanel.Opacity = latestSwitch.IsChecked == true ? 1 : 0.45;
        }

        void StepLatest(int minutes)
        {
            config.Latest = (config.Latest + minutes + 24 * 60) % (24 * 60);
            config.Save();
            ShowLatest();
            ArmLatest();
        }

        // The next time the clock shows the chosen time.
        static DateTime NextTime(DateTime now, int minutes)
        {
            DateTime time = now.Date.AddMinutes(minutes);
            return time > now ? time : time.AddDays(1);
        }

        // Called when watching starts and whenever the switch or the time changes.
        void ArmLatest()
        {
            latest = watching && latestSwitch.IsChecked == true ? NextTime(DateTime.Now, config.Latest) : (DateTime?)null;
            // A countdown started by the old time no longer applies.
            if (forced && deadline != null)
            {
                deadline = null;
                forced = false;
                clear = 0;
                warn.Hide();
                SetStatus("", Soft);
            }
        }

        // The history page replaces the main page; watching goes on behind it.
        void ShowHistory(bool on)
        {
            if (on)
            {
                // Same height, so the window does not jump.
                historyPage.Height = Math.Max(0, mainPage.ActualHeight - historyPage.Margin.Top);
                FillHistory();
            }
            mainPage.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
            historyPage.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        }

        void FillHistory()
        {
            historyList.Children.Clear();
            foreach (string[] entry in History.Read())
            {
                DateTime time;
                string when = DateTime.TryParseExact(entry[0], "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out time)
                    ? time.ToString("g", T.Culture) : entry[0];
                bool error = entry[1] == "error";
                var texts = new StackPanel();
                var top = new DockPanel();
                var date = new TextBlock { Text = when, Foreground = Paint(Muted), FontSize = 11.5 };
                DockPanel.SetDock(date, Dock.Right);
                top.Children.Add(date);
                top.Children.Add(new TextBlock { Text = T.Find("log_" + entry[1]), Foreground = Paint(error ? Red : White), FontSize = 12.5, FontWeight = FontWeights.SemiBold });
                texts.Children.Add(top);
                texts.Children.Add(new TextBlock { Text = T.Find("why_" + entry[2]), Foreground = Paint(Muted), FontSize = 11.5, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap });
                historyList.Children.Add(new Border { Child = texts, Background = Paint("#1E1736"), CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 9, 14, 9), Margin = new Thickness(0, 0, 0, 8) });
            }
            if (historyList.Children.Count == 0)
                historyList.Children.Add(new TextBlock { Text = T.Get("historyEmpty"), Foreground = Paint(Muted), FontSize = 12.5, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 24, 0, 0) });
        }

        void SetStatus(string message, string color)
        {
            status.Text = message;
            status.Visibility = message.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            status.Foreground = Paint(color);
        }

        // Red (0) - orange (40) - yellow (70) - green (100).
        static Color ScaleColor(double value)
        {
            double[][] stops =
            {
                new double[] { 0, 0xFF, 0x5C, 0x75 }, new double[] { 40, 0xFF, 0xB4, 0x54 },
                new double[] { 70, 0xE6, 0xD8, 0x5C }, new double[] { 100, 0x4C, 0xE0, 0x8A }
            };
            value = Math.Max(0, Math.Min(100, value));
            int i = 1;
            while (i < 3 && value > stops[i][0]) i++;
            double[] a = stops[i - 1], b = stops[i];
            double t = (value - a[0]) / (b[0] - a[0]);
            Func<int, byte> channel = n => (byte)Math.Round(a[n] + (b[n] - a[n]) * t);
            return Color.FromRgb(channel(1), channel(2), channel(3));
        }

        static void Tint(UIElement element, Color color)
        {
            var effect = element.Effect as DropShadowEffect;
            if (effect != null) effect.Color = color;
        }

        void SetPercentColor(double value)
        {
            Color color = ScaleColor(value);
            percent.Foreground = new SolidColorBrush(color);
            Tint(percent, color);
        }

        static Geometry RingGeometry(double ratio, out double x, out double y)
        {
            // 188 px ring with a 12 px stroke
            ratio = Math.Min(ratio, 0.9999);
            double angle = 2 * Math.PI * ratio;
            x = 94 + 88 * Math.Sin(angle);
            y = 94 - 88 * Math.Cos(angle);
            return Geometry.Parse(string.Format(CultureInfo.InvariantCulture, "M 94,6 A 88,88 0 {0} 1 {1:F2},{2:F2}", ratio > 0.5 ? 1 : 0, x, y));
        }

        void SetRing(double ratio)
        {
            target = ratio;
            if (filled) DrawRing(ratio);
        }

        void DrawRing(double ratio)
        {
            if (ratio <= 0)
            {
                arc.Data = null;
                glow.Data = null;
                head.Visibility = Visibility.Collapsed;
                return;
            }
            double x, y;
            arc.Data = RingGeometry(ratio, out x, out y);
            glow.Data = filling ? null : arc.Data;
            head.Margin = new Thickness(x - 4, y - 4, 0, 0);
            head.Visibility = Visibility.Visible;
        }

        void FillStep(object sender, EventArgs e)
        {
            double k = Math.Min(1, fillClock.Elapsed.TotalSeconds / 1.4);
            double eased = 1 - Math.Pow(1 - k, 3);
            if (k >= 1)
            {
                CompositionTarget.Rendering -= FillStep;
                filling = false;
                filled = true;
            }
            DrawRing(target * eased);
            if (target > 0)
            {
                percent.Text = Pct(100 * target * eased);
                SetPercentColor(100 * target * eased);
            }
        }

        static string Gigabytes(double bytes)
        {
            return (bytes / (1024d * 1024 * 1024)).ToString("N1", T.Culture);
        }

        static string Pct(double value)
        {
            return T.F("pct", Math.Floor(value).ToString("N0", T.Culture));
        }

        static double Left(SteamApp app)
        {
            return Math.Max(0, app.Total - app.Done);
        }

        void ShowQueue(List<SteamApp> games)
        {
            string key = string.Join("\n", games.Select(g => g.Name + "|" + (g.Total - g.Done)));
            queueTitle.Text = games.Count.ToString();
            queueBadge.Visibility = games.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (key == queueKey) return;
            queueKey = key;
            queue.Children.Clear();

            double total = games.Sum(g => Left(g));
            queueTotal.Text = total > 0 ? T.F("total", Gigabytes(total)) : "";

            foreach (SteamApp game in games.Take(3))
            {
                double ratio = game.Total > 0 && game.Done > 0 ? (double)game.Done / game.Total : 0;
                string detail = game.Total <= 0 ? T.Get("queued")
                    : ratio > 0 ? T.F("left", Gigabytes(Left(game)))
                    : T.F("gb", Gigabytes(Left(game)));
                queue.Children.Add(QueueCard(game.Name, detail, ratio));
            }
            if (games.Count == 0) queue.Children.Add(QueueCard(T.Get("queueEmpty"), "", 0));
        }

        // The part of the card border from top centre, clockwise, covering `ratio`.
        static List<Point> FramePoints(double w, double h, double r, double ratio)
        {
            double x0 = 3, y0 = 3, x1 = w - 3, y1 = h - 3;
            var points = new List<Point> { new Point(w / 2, y0) };
            // corner centre and start angle
            double[][] corners =
            {
                new[] { x1 - r, y0 + r, -90 }, new[] { x1 - r, y1 - r, 0 },
                new[] { x0 + r, y1 - r, 90 }, new[] { x0 + r, y0 + r, 180 }
            };
            foreach (double[] corner in corners)
                for (int i = 0; i <= 10; i++)
                {
                    double a = (corner[2] + 9 * i) * Math.PI / 180;
                    points.Add(new Point(corner[0] + r * Math.Cos(a), corner[1] + r * Math.Sin(a)));
                }
            points.Add(new Point(w / 2, y0));

            double total = 0;
            for (int i = 1; i < points.Count; i++) total += (points[i] - points[i - 1]).Length;
            double need = total * Math.Min(1, ratio);
            var result = new List<Point> { points[0] };
            for (int i = 1; i < points.Count && need > 0; i++)
            {
                double step = (points[i] - points[i - 1]).Length;
                if (step <= need) result.Add(points[i]);
                else result.Add(points[i - 1] + (points[i] - points[i - 1]) * (need / step));
                need -= step;
            }
            return result;
        }

        static UIElement QueueCard(string name, string detail, double ratio)
        {
            const string xaml =
                "<Grid xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" Width=\"344\" Height=\"54\" Margin=\"0,0,0,8\">" +
                "<Border Margin=\"2\" CornerRadius=\"13\" Background=\"#1E1736\" BorderBrush=\"#33295A\" BorderThickness=\"2\"/>" +
                "<Canvas/>" +
                "<DockPanel Margin=\"18,0\">" +
                "<TextBlock DockPanel.Dock=\"Right\" Foreground=\"#19D3CC\" FontSize=\"18\" VerticalAlignment=\"Center\"/>" +
                "<StackPanel VerticalAlignment=\"Center\"><TextBlock Foreground=\"#F5F3FF\" FontSize=\"12.5\" TextTrimming=\"CharacterEllipsis\"/>" +
                "<TextBlock Foreground=\"#9D93C0\" FontSize=\"11\" Margin=\"0,2,0,0\"/></StackPanel>" +
                "</DockPanel></Grid>";
            var card = (Grid)XamlReader.Parse(xaml);
            var canvas = (Canvas)card.Children[1];
            var dock = (DockPanel)card.Children[2];
            var texts = (StackPanel)dock.Children[1];
            ((TextBlock)texts.Children[0]).Text = name;
            ((TextBlock)texts.Children[1]).Text = detail;
            if (detail.Length == 0) texts.Children[1].Visibility = Visibility.Collapsed;
            if (ratio <= 0) return card;

            ((TextBlock)dock.Children[0]).Text = Pct(100 * ratio);
            List<Point> points = FramePoints(344, 54, 12, ratio);
            foreach (var layer in new[] { new[] { 7, 0.25 }, new[] { 2, 1.0 } })
            {
                var line = new Polyline
                {
                    Stroke = Paint(Tiffany), StrokeThickness = layer[0], Opacity = layer[1],
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round
                };
                foreach (Point point in points) line.Points.Add(point);
                canvas.Children.Add(line);
            }
            // start and end dots
            AddDot(canvas, points[0], 5, Tiffany);
            AddDot(canvas, points[points.Count - 1], 7, "#FFFFFF");
            return card;
        }

        static void AddDot(Canvas canvas, Point at, double size, string color)
        {
            var dot = new Ellipse { Width = size, Height = size, Fill = Paint(color) };
            Canvas.SetLeft(dot, at.X - size / 2);
            Canvas.SetTop(dot, at.Y - size / 2);
            canvas.Children.Add(dot);
        }

        // Turns the info line into a red warning badge.
        void SetInfoWarning(bool on)
        {
            if (on)
            {
                string text = info.Text;
                info.Inlines.Clear();
                info.Inlines.Add(new Run("⚠  ") { Foreground = Paint(Red), FontSize = 13 });
                info.Inlines.Add(new Run(text));
                info.Foreground = Paint("#FF9AAA");
                infoBox.Background = Paint("#1E1736");
                infoBox.BorderBrush = Paint("#66FF5C75");
            }
            else
            {
                info.Foreground = Paint(Muted);
                infoBox.Background = null;
                infoBox.BorderBrush = null;
            }
        }

        // The line under the game name; empty text hides it.
        void SetInfo(string text, bool warning)
        {
            info.Text = text;
            // Hidden, not collapsed: the window must not change height when the line comes and goes.
            infoBox.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Hidden;
            SetInfoWarning(warning);
        }

        static string Title(string name)
        {
            return name.ToUpperInvariant();
        }

        void ChooseStore(string store)
        {
            if (settingTabs) return;
            view = store;
            viewChosen = true;
            queueKey = null;
            if (lastData != null) ShowDownload(lastData);
        }

        // One tab label: the store name and a small note next to it: the progress of its
        // active download, or how many downloads are waiting.
        static void SetTab(RadioButton tab, string name, string note, bool selected, bool active)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            row.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center });
            if (note.Length > 0)
                row.Children.Add(new TextBlock
                {
                    Text = note, FontSize = 12, FontWeight = FontWeights.Normal, Margin = new Thickness(8, 1, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = Paint(selected ? "#BBFFFFFF" : active ? Tiffany : "#6F6699")
                });
            tab.Content = row;
        }

        // The glass pill slides under the chosen tab.
        void MovePill(bool animate)
        {
            double half = tabGrid.ActualWidth / 2;
            if (half <= 0) return;
            tabPill.Width = half;
            double x = view == "epic" ? half : 0;
            if (!animate || pillAt == null)
            {
                tabShift.BeginAnimation(TranslateTransform.XProperty, null);
                tabShift.X = x;
            }
            else if (pillAt != view)
            {
                var slide = new DoubleAnimation(x, new Duration(TimeSpan.FromMilliseconds(240))) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
                tabShift.BeginAnimation(TranslateTransform.XProperty, slide);
            }
            pillAt = view;
        }

        // The progress to show: it never goes backwards while the same download is running.
        double ShownRatio(Progress progress)
        {
            double previous;
            shown.TryGetValue(progress.Id, out previous);
            double ratio = Math.Max(progress.Ratio, previous);
            shown[progress.Id] = ratio;
            return ratio;
        }

        string TabNote(int count, Progress progress)
        {
            if (progress != null) return Pct(100 * ShownRatio(progress));
            return count > 0 ? count.ToString() : "";
        }

        void UpdateTabs(SteamData data)
        {
            bool both = data.HasSteam && data.HasEpic;
            storeTabs.Visibility = both ? Visibility.Visible : Visibility.Collapsed;
            int steamCount = data.Pending.Count(a => a.Store == "steam");
            int epicCount = data.Pending.Count(a => a.Store == "epic");

            if (!both) view = data.HasEpic && !data.HasSteam ? "epic" : "steam";
            else if (!viewChosen)
            {
                // Follow the download that is actually running until the user picks a tab.
                if (data.SteamProgress != null) view = "steam";
                else if (data.EpicProgress != null) view = "epic";
                else view = steamCount > 0 || epicCount == 0 ? "steam" : "epic";
            }

            settingTabs = true;
            SetTab(tabSteam, "Steam", TabNote(steamCount, data.SteamProgress), view == "steam", data.SteamProgress != null);
            SetTab(tabEpic, "Epic", TabNote(epicCount, data.EpicProgress), view == "epic", data.EpicProgress != null);
            tabSteam.IsChecked = view == "steam";
            tabEpic.IsChecked = view == "epic";
            settingTabs = false;
            MovePill(true);
        }
        // Shows the chosen store: its active download in the ring and its queue below.
        void ShowDownload(SteamData data)
        {
            lastData = data;
            // The "never goes backwards" memory only applies to a download that is still running;
            // the same game downloaded again later must start from its own progress.
            var live = new HashSet<string>();
            if (data.SteamProgress != null) live.Add(data.SteamProgress.Id);
            if (data.EpicProgress != null) live.Add(data.EpicProgress.Id);
            foreach (string key in shown.Keys.ToList())
                if (!live.Contains(key)) shown.Remove(key);
            UpdateTabs(data);
            List<SteamApp> pending = data.Pending.Where(a => a.Store == view).ToList();
            Progress progress = view == "epic" ? data.EpicProgress : data.SteamProgress;
            sizeLine.Visibility = Visibility.Collapsed;
            double ratio = 0;
            if (progress != null)
            {
                // The estimate may wobble; the percentage must not go backwards.
                ratio = ShownRatio(progress);
                gameName.Text = Title(progress.Name);
                percent.Text = Pct(100 * ratio);
                SetPercentColor(Math.Floor(100 * ratio));
                sizeLine.Text = T.F("gb", Gigabytes(ratio * progress.Total) + " / " + Gigabytes(progress.Total));
                sizeLine.Visibility = Visibility.Visible;
                // Only a pause is a warning; a disk phase is normal work.
                SetInfo(progress.Paused ? T.Get("paused") : progress.Phase != null ? T.Get(progress.Phase) : "", progress.Paused);
            }
            else if (pending.Count > 0)
            {
                gameName.Text = Title(pending[0].Name);
                percent.Text = "...";
                percent.Foreground = Paint(White);
                SetInfo(T.Get("waiting"), false);
            }
            else
            {
                gameName.Text = T.Get("nothing");
                percent.Text = "–";
                percent.Foreground = Paint(White);
                SetInfo(T.Get("startDownload"), false);
            }
            SetRing(ratio);
            string top = progress != null ? progress.Id : pending.Count > 0 ? pending[0].Id : null;
            ShowQueue(pending.Where(a => a.Id != top).ToList());
        }

        void SetMainButton(bool on)
        {
            mainButton.Content = on ? T.Get("stop") : T.Get("start");
            mainButton.Background = Paint(on ? Red : Violet);
            Tint(mainButton, Rgb(on ? Red : Violet));
        }

        void ResetWatch(string message, string color)
        {
            watching = false;
            deadline = null;
            latest = null;
            forced = false;
            tracked.Clear();
            unresolved.Clear();
            warn.Hide();
            SetMainButton(false);
            SetStatus(message, color);
            SetThreadExecutionState(AllowSleep);
        }

        void FinalAction()
        {
            string action = config.Action;
            string reason = forced ? "deadline" : "downloads";
            ResetWatch(T.Get(forced ? "deadlineReached" : "finished"), Muted);
            // Written first: once the PC goes down there is no later.
            History.Add(action == "sleep" ? "sleep" : "shutdown", reason);
            if (historyPage.Visibility == Visibility.Visible) FillHistory();
            PowerOff(action == "sleep");
        }

        // The last look before acting: the last read can be 10 seconds old, and reads can fail.
        // A download that started meanwhile cancels the countdown; an unreadable state restarts it.
        void TryFinish()
        {
            // The latest time does not depend on the downloads: nothing to check.
            if (forced) { FinalAction(); return; }
            if (probe != null) return;
            DateTime asked = deadline.Value;
            Probe(data =>
            {
                // Stopped, cancelled or restarted while the read was running: this answer is stale.
                if (!watching || forced || deadline != asked) return;
                if (data == null) { StartCountdown(false); return; }
                if (data.Pending.Count > 0) { UpdateView(data); return; }
                FinalAction();
            });
        }

        // A one-off read on a background thread; `done` gets null when the read failed.
        void Probe(Action<SteamData> done)
        {
            probe = Task.Factory.StartNew<SteamData>(Steam.Read);
            probeDone = done;
        }

        void ReceiveProbe()
        {
            if (probe == null || !probe.IsCompleted) return;
            Task<SteamData> finished = probe;
            Action<SteamData> done = probeDone;
            probe = null;
            probeDone = null;
            if (finished.IsFaulted) { var observed = finished.Exception; done(null); }
            else done(finished.Result);
        }

        void WarnRing(double ratio)
        {
            Color color = ScaleColor(100 * ratio);
            var brush = new SolidColorBrush(color);
            warnArc.Stroke = brush;
            warnGlow.Stroke = brush;
            clock.Foreground = brush;
            Tint(clock, color);
            if (ratio <= 0)
            {
                warnArc.Data = null;
                warnGlow.Data = null;
                return;
            }
            double x, y;
            warnArc.Data = RingGeometry(ratio, out x, out y);
            warnGlow.Data = warnArc.Data;
        }

        double RingRatio()
        {
            return Math.Min(1, Math.Max(0, (deadline.Value - DateTime.Now).TotalSeconds) / countdown.TotalSeconds);
        }

        void SmoothRing()
        {
            WarnRing(RingRatio());
        }

        // Runs once per screen frame while the countdown is open, so the ring drains smoothly.
        void RingStep(object sender, EventArgs e)
        {
            if (deadline == null || !warn.IsVisible)
            {
                CompositionTarget.Rendering -= RingStep;
                return;
            }
            SmoothRing();
        }

        int UpdateClock()
        {
            int left = Math.Max(0, (int)Math.Ceiling((deadline.Value - DateTime.Now).TotalSeconds));
            clock.Text = (left / 60).ToString("00") + ":" + (left % 60).ToString("00");
            SmoothRing();
            SetStatus(T.F(config.Action == "sleep" ? "sleepIn" : "shutdownIn", clock.Text), Tiffany);
            return left;
        }

        void SetWarnTexts()
        {
            bool sleep = config.Action == "sleep";
            warnTitle.Text = T.Get(sleep ? "warnSleep" : "warnShutdown");
            warnInfo.Text = T.Get(forced ? "warnDeadline" : "warnInfo");
            nowButton.Content = T.Get(sleep ? "nowSleep" : "nowShutdown");
        }

        void StartCountdown(bool byTime)
        {
            forced = byTime;
            // The length is fixed now: changing the setting during the countdown must not distort the ring.
            countdown = TimeSpan.FromMinutes(config.Delay);
            deadline = DateTime.Now + countdown;
            SetWarnTexts();
            UpdateClock();
            warn.Show();
            warn.Activate();
            CompositionTarget.Rendering -= RingStep;
            CompositionTarget.Rendering += RingStep;
        }

        // Steam is read on a background thread so the window never stalls.
        void RequestView()
        {
            if (job == null) job = Task.Factory.StartNew<SteamData>(Steam.Read);
        }

        void ReceiveView()
        {
            if (job == null || !job.IsCompleted) return;
            Task<SteamData> finished = job;
            job = null;
            if (finished.IsFaulted)
            {
                var observed = finished.Exception;
                ReadFailed();
                return;
            }
            readFailures = 0;
            UpdateView(finished.Result);
        }

        void ReadFailed()
        {
            clear = 0;
            SetStatus(T.Get("retry"), Tiffany);
            // One failed read is normal while a launcher writes its files; three in a row are not.
            if (watching && ++readFailures == 3) History.Add("error", "read");
        }

        static bool IsRunning(string name)
        {
            Process[] list = Process.GetProcessesByName(name);
            try { return list.Length > 0; }
            finally { foreach (Process p in list) p.Dispose(); }
        }

        void UpdateView(SteamData data)
        {
            ShowDownload(data);
            if (!watching) return;

            foreach (SteamApp app in data.Pending) tracked.Add(app.Id);
            // A countdown started by the latest time runs whatever the downloads do.
            if (forced && deadline != null) return;
            if (data.Pending.Count > 0)
            {
                clear = 0;
                // The 10-minute "abandoned" clocks only count time with nothing downloading.
                unresolved.Clear();
                // A new download during the countdown cancels it.
                if (deadline != null) { deadline = null; warn.Hide(); }
                // Downloads that sit still because the launcher itself is closed would wait forever.
                bool steamStuck = data.Pending.Any(a => a.Store == "steam") && !IsRunning("steam");
                bool epicStuck = data.Pending.Any(a => a.Store == "epic") && !IsRunning("EpicGamesLauncher");
                SetStatus(steamStuck ? T.Get("steamClosed") : epicStuck ? T.Get("epicClosed") : "", steamStuck || epicStuck ? Tiffany : Soft);
                return;
            }

            // Once the countdown runs, only a new download cancels it (above); an app that
            // disappears meanwhile (uninstalled, a drive removed) does not.
            if (deadline != null) return;

            // An app seen downloading that is neither installed nor pending (for example a queued
            // update the log no longer shows, or a library on a disconnected drive) is not
            // finished yet. Only after 10 minutes in that state is it taken as abandoned.
            DateTime now = DateTime.Now;
            bool waiting = false;
            foreach (string id in tracked.ToList())
            {
                SteamApp app = data.Apps.FirstOrDefault(a => a.Id == id);
                if (app != null && app.Installed) { unresolved.Remove(id); continue; }
                DateTime since;
                if (!unresolved.TryGetValue(id, out since)) { since = now; unresolved[id] = now; }
                if (now - since < TimeSpan.FromMinutes(10)) waiting = true;
            }
            if (waiting)
            {
                clear = 0;
                if (deadline != null) { deadline = null; warn.Hide(); }
                // Not silent: the user should see that the app is still checking.
                SetStatus(T.Get("checking"), Soft);
                return;
            }

            // Nothing seen downloading ever got installed (even after the wait above): the
            // download was cancelled or removed, which must not count as finished.
            if (!data.Apps.Any(a => a.Installed && tracked.Contains(a.Id)))
            {
                ResetWatch(T.Get("cancelled"), Tiffany);
                return;
            }

            clear++;
            SetStatus(T.Get("checking"), Soft);
            if (clear >= 3) StartCountdown(false);
        }

        void StartWatch()
        {
            if (probe != null) return;
            SetStatus(T.Get("checking"), Soft);
            Probe(data =>
            {
                if (data == null) { SetStatus(T.Get("unreachable"), Tiffany); return; }
                if (!data.Apps.Any(a => a.Pending)) { SetStatus(T.Get("startFirst"), Tiffany); return; }
                watching = true;
                clear = 0;
                tick = 0;
                readFailures = 0;
                deadline = null;
                forced = false;
                warn.Hide();
                ArmLatest();
                SetMainButton(true);
                // Keep the PC from going to sleep on its own while watching.
                SetThreadExecutionState(KeepAwake);
                UpdateView(data);
            });
        }

        // The timer ticks once a second. A much longer gap (or the clock going backwards) means
        // the PC was asleep, the clock was changed or the app froze. Acting on a stale deadline
        // would shut the PC down without a warning, so the countdown starts over instead.
        bool ClockJumped()
        {
            DateTime now = DateTime.Now;
            bool jumped = lastTick != null && (now - lastTick.Value > TimeSpan.FromSeconds(5) || now < lastTick.Value);
            lastTick = now;
            return jumped;
        }

        void Tick()
        {
            Animate(!Hidden());
            if (ClockJumped() && deadline != null)
            {
                deadline = null;
                warn.Hide();
                clear = 0;
                SetStatus(T.Get("woke"), Soft);
                return;
            }
            // Before the countdown check: at zero it returns early every tick while the final
            // read is running, and that read's result must still be picked up.
            ReceiveProbe();
            if (watching && deadline == null && latest != null && DateTime.Now >= latest.Value) StartCountdown(true);
            if (deadline != null && UpdateClock() == 0)
            {
                TryFinish();
                return;
            }
            tick++;
            ReceiveView();
            if (tick % 10 == 0) RequestView();
        }

        void Run()
        {
            // An unexpected UI error must not close the app while it is watching.
            Dispatcher.CurrentDispatcher.UnhandledException += (s, e) => e.Handled = true;
            timer.Start();
            ListenForSecondCopy();
            form.ShowDialog();
            timer.Stop();
            exiting = true;
            warn.Close();
        }

#if !TEST
        // Said out loud when the PC does not go down: otherwise the screen would just say "finished".
        void PowerFailed()
        {
            form.Dispatcher.BeginInvoke(new Action(() =>
            {
                SetStatus(T.Get("powerFailed"), Red);
                History.Add("error", "power");
                if (historyPage.Visibility == Visibility.Visible) FillHistory();
            }));
        }

        void PowerOff(bool sleep)
        {
            try
            {
                if (sleep)
                {
                    if (!System.Windows.Forms.Application.SetSuspendState(System.Windows.Forms.PowerState.Suspend, false, false)) PowerFailed();
                }
                else
                {
                    var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/s /f /t 0") { CreateNoWindow = true, UseShellExecute = false });
                    process.EnableRaisingEvents = true;
                    process.Exited += (s, e) => { if (process.ExitCode != 0) PowerFailed(); };
                }
            }
            catch (Exception) { PowerFailed(); }
        }

        // A second copy asks the first one to come to the front.
        internal static System.Threading.EventWaitHandle ShowSignal;

        void BringToFront()
        {
            if (form.WindowState == WindowState.Minimized) form.WindowState = WindowState.Normal;
            form.Activate();
        }

        void ListenForSecondCopy()
        {
            if (ShowSignal == null) return;
            var listener = new System.Threading.Thread(() =>
            {
                while (ShowSignal.WaitOne())
                    form.Dispatcher.BeginInvoke(new Action(BringToFront));
            });
            listener.IsBackground = true;
            listener.Start();
        }

        [STAThread]
        static void Main()
        {
            // Keep the taskbar showing the NightShift icon.
            SetCurrentProcessExplicitAppUserModelID("NightShift.App");
            // Only one copy may run: two would show two countdowns and fight over the settings file.
            bool first, created;
            ShowSignal = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, @"Local\NightShift.Show", out created);
            using (var mutex = new System.Threading.Mutex(true, @"Local\NightShift.SingleInstance", out first))
            {
                if (!first) { ShowSignal.Set(); return; }
                new App().Run();
            }
        }
#endif
    }
}

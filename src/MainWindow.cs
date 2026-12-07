// ORTS Consist Maker Utility - main window: navigation, global search, status bar, app context.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ConsistMaker
{
    public static class AppInfo
    {
        public const string Name = "ORTS CONSIST MAKER UTILITY";
        public const string Version = "1.0.1";
        public const string VersionName = "First Rake";
        public const string Author = "Piscongentine";
    }

    /// <summary>Base for all pages.</summary>
    public class Page : Grid
    {
        public MainWindow Main;
        public Library Lib { get { return Main.Lib; } }
        public virtual void OnShow() { }
        public virtual void OnData() { }   // library / consists reloaded
    }

    public class MainWindow : Window
    {
        public Settings Settings;
        public Library Lib = new Library { TrainsFolder = "" };
        public List<Consist> Consists = new List<Consist>();
        readonly Grid host = new Grid();
        readonly StackPanel nav = new StackPanel();
        readonly TextBlock status = new TextBlock();
        readonly TextBlock statusRight = new TextBlock();
        readonly Dictionary<string, Page> pages = new Dictionary<string, Page>();
        readonly Dictionary<string, RadioButton> navButtons = new Dictionary<string, RadioButton>();
        readonly SearchBox global = new SearchBox("Search consists, locos and coaches…  (Ctrl+F)");
        readonly Popup globalPop = new Popup();
        readonly ListBox globalList = new ListBox();
        Page current;
        public string StartPage = "home";

        public HomePage Home; public StaticsPage Statics; public PlannerPage Planner; public HowPage How; public ReplacerPage Replacer; public RepairPage RepairP; public AutoPage Auto; public CustomPage Custom;
        public EditorPage Editor; public ManagerPage Manager; public AboutPage About;

        public MainWindow(Settings s)
        {
            Settings = s;
            Title = "ORTS Consist Maker Utility";
            Width = 1360; Height = 860; MinWidth = 1100; MinHeight = 700;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Theme.B("#0B1622");
            FontFamily = Theme.UiFont;
            Foreground = Brushes.White;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            Theme.DarkTitle(this);
            try { Icon = Theme.Logo(); } catch { }

            // ---- neon window: own title bar (WindowChrome keeps resize, snap and the system menu)
            WindowStyle = WindowStyle.None;
            System.Windows.Shell.WindowChrome.SetWindowChrome(this, new System.Windows.Shell.WindowChrome { CaptionHeight = 64, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false });
            Grid root = new Grid();
            root.Background = new LinearGradientBrush(Theme.C("#0A1424"), Theme.C("#050B16"), 90);
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(70) });
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) });
            Border frame = new Border { Child = root, BorderBrush = Theme.B("#1A3A5C"), BorderThickness = new Thickness(1) };
            Content = frame;
            StateChanged += delegate { frame.BorderThickness = WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(1); frame.BorderBrush = WindowState == WindowState.Maximized ? Theme.B("#050B16") : Theme.B("#1A3A5C"); };

            // ---- header
            Grid top = new Grid { Margin = new Thickness(18, 0, 0, 0) };
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.ColumnDefinitions.Add(new ColumnDefinition());
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(460) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Shapes.Ellipse logo = new System.Windows.Shapes.Ellipse { Width = 46, Height = 46, Margin = new Thickness(0, 0, 14, 0), Stroke = Theme.B("#39E37A"), StrokeThickness = 1.5 };
            try { logo.Fill = new ImageBrush(Theme.Logo()) { Stretch = Stretch.UniformToFill }; } catch { }
            logo.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Theme.C("#2BFF88"), BlurRadius = 22, ShadowDepth = 0, Opacity = 0.85 };
            brand.Children.Add(logo);
            StackPanel bt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            TextBlock name = new TextBlock { FontFamily = Theme.HeadFont, FontSize = 21, FontWeight = FontWeights.SemiBold };
            name.Inlines.Add(new System.Windows.Documents.Run("ORTS CONSIST MAKER ") { Foreground = Brushes.White });
            name.Inlines.Add(new System.Windows.Documents.Run("UTILITY") { Foreground = Theme.B("#22D3FF") });
            name.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Theme.C("#00B7FF"), BlurRadius = 12, ShadowDepth = 0, Opacity = 0.45 };
            bt.Children.Add(name);
            bt.Children.Add(new TextBlock { Text = "by " + AppInfo.Author + "  ·  Made in Bharat  ·  v" + AppInfo.Version, FontSize = 11.5, Foreground = Theme.B("#7FA6C4") });
            brand.Children.Add(bt);
            top.Children.Add(brand);
            Grid.SetColumn(global, 2); global.VerticalAlignment = VerticalAlignment.Center; global.Pill = true;
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(global, true);
            top.Children.Add(global);
            StackPanel caps = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
            Button bMin = CapButton(Icons.Min, false), bMax = CapButton(Icons.Max, false), bClose = CapButton(Icons.Close, true);
            bMin.Click += delegate { WindowState = WindowState.Minimized; };
            bMax.Click += delegate { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; };
            bClose.Click += delegate { Close(); };
            StateChanged += delegate { ((TextBlock)bMax.Content).Text = WindowState == WindowState.Maximized ? Icons.Restore : Icons.Max; };
            // Help: report a bug (by email)
            StackPanel bugC = new StackPanel { Orientation = Orientation.Horizontal };
            bugC.Children.Add(Icons.Glyph(Icons.Bug, 13, Theme.B("#FFB3C6")));
            bugC.Children.Add(new TextBlock { Text = "  Report a bug", VerticalAlignment = VerticalAlignment.Center });
            Button bug = new Button { Content = bugC, Margin = new Thickness(0, 14, 12, 0), Padding = new Thickness(12, 6, 12, 6), VerticalAlignment = VerticalAlignment.Top, ToolTip = "Help: send a bug report to " + BugReport.Email };
            bug.Click += delegate { BugReport.Open(this, CurrentKey); };
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(bug, true);
            caps.Children.Add(bug);
            caps.Children.Add(bMin); caps.Children.Add(bMax); caps.Children.Add(bClose);
            Grid.SetColumn(caps, 3); top.Children.Add(caps);
            Border topBar = new Border { Child = top, BorderThickness = new Thickness(0, 0, 0, 1), Background = new LinearGradientBrush(Theme.C("#0D1B30"), Theme.C("#091322"), 90) };
            topBar.BorderBrush = new LinearGradientBrush(Color.FromArgb(0, 0, 183, 255), Color.FromArgb(0, 0, 183, 255), 0) { GradientStops = { new GradientStop(Color.FromArgb(30, 0, 183, 255), 0), new GradientStop(Color.FromArgb(200, 0, 200, 255), 0.5), new GradientStop(Color.FromArgb(30, 0, 183, 255), 1) } };
            root.Children.Add(topBar);

            // ---- body: sidebar (nav + night train art) and page host
            Grid body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(236) });
            body.ColumnDefinitions.Add(new ColumnDefinition());
            Grid.SetRow(body, 1);
            root.Children.Add(body);
            Grid side = new Grid();
            side.RowDefinitions.Add(new RowDefinition());
            side.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            side.Children.Add(new ScrollViewer { Content = nav, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(12, 14, 12, 10) });
            sideArt.Height = 150; sideArt.Stretch = Stretch.UniformToFill; sideArt.VerticalAlignment = VerticalAlignment.Bottom;
            sideArt.OpacityMask = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, 90) { GradientStops = { new GradientStop(Color.FromArgb(0, 0, 0, 0), 0), new GradientStop(Colors.Black, 0.45) } };
            Grid.SetRow(sideArt, 1); side.Children.Add(sideArt);
            Border navBorder = new Border { BorderBrush = Theme.B("#14304A"), BorderThickness = new Thickness(0, 0, 1, 0), Child = side, Background = new LinearGradientBrush(Theme.C("#0B1729"), Theme.C("#060E1A"), 90) };
            body.Children.Add(navBorder);
            // every page gets the Home look: the night train art, faded, behind its header
            pageArt.Height = 420; pageArt.Stretch = Stretch.UniformToFill; pageArt.VerticalAlignment = VerticalAlignment.Top; pageArt.HorizontalAlignment = HorizontalAlignment.Stretch; pageArt.Opacity = 0.55; pageArt.IsHitTestVisible = false;
            pageArt.OpacityMask = new LinearGradientBrush { StartPoint = new Point(0.5, 0), EndPoint = new Point(0.5, 1), GradientStops = { new GradientStop(Color.FromArgb(255, 0, 0, 0), 0), new GradientStop(Color.FromArgb(140, 0, 0, 0), 0.35), new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.75) } };
            Grid.SetColumn(pageArt, 1); body.Children.Add(pageArt);
            Grid.SetColumn(host, 1); host.Margin = new Thickness(22, 18, 22, 14);
            body.Children.Add(host);

            // ---- status bar
            Grid sb = new Grid { Margin = new Thickness(14, 0, 16, 0) };
            StackPanel sl = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            sl.Children.Add(new TextBlock { Text = Icons.Train, FontFamily = Icons.Font, FontSize = 13, Foreground = Theme.B("#22D3FF"), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
            status.Foreground = Theme.B("#8FB3C7"); status.FontSize = 11.5; status.VerticalAlignment = VerticalAlignment.Center;
            sl.Children.Add(status);
            statusRight.Foreground = Theme.B("#4F7488"); statusRight.FontSize = 11.5; statusRight.VerticalAlignment = VerticalAlignment.Center; statusRight.HorizontalAlignment = HorizontalAlignment.Right;
            sb.Children.Add(sl); sb.Children.Add(statusRight);
            Border sbb = new Border { Child = sb, BorderBrush = Theme.B("#14304A"), BorderThickness = new Thickness(0, 1, 0, 0), Background = Theme.B("#07101D") };
            Grid.SetRow(sbb, 2); root.Children.Add(sbb);

            Home = new HomePage(); RepairP = new RepairPage(); Auto = new AutoPage(); Custom = new CustomPage();
            Editor = new EditorPage(); Manager = new ManagerPage(); About = new AboutPage(); Statics = new StaticsPage(); Planner = new PlannerPage(); How = new HowPage(); Replacer = new ReplacerPage();
            AddPage("home", Icons.Home, "Home", Home);
            AddPage("manager", Icons.List, "Consist manager", Manager);
            AddPage("auto", Icons.Bolt, "Create automatically", Auto);
            AddPage("custom", Icons.Add, "Create custom", Custom);
            AddPage("editor", Icons.Edit, "Create manually", Editor);
            AddPage("replacer", Icons.Swap, "Bulk replacer", Replacer);
            AddPage("repair", Icons.Repair, "Consist repair", RepairP);
            AddPage("statics", Icons.Parking, "Activity statics", Statics);
            AddPage("planner", Icons.Ruler, "Platform planner", Planner);
            nav.Children.Add(new Border { Height = 1, Background = Theme.B("#18465A"), Margin = new Thickness(6, 10, 6, 10) });
            AddPage("how", Icons.Help, "How it works", How);
            AddPage("about", Icons.Info, "About", About);

            // ---- global search
            globalList.MaxHeight = 460; globalList.Padding = new Thickness(3);
            globalPop.Child = new Border { Background = Theme.B("#0F1D2C"), BorderBrush = Theme.B("#1F6F8B"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Child = globalList, Margin = new Thickness(0, 4, 0, 0) };
            globalPop.PlacementTarget = global; globalPop.Placement = PlacementMode.Bottom; globalPop.StaysOpen = false; globalPop.AllowsTransparency = true; globalPop.Width = 480;
            globalPop.PopupAnimation = PopupAnimation.Fade;
            global.Changed += GlobalSearch;
            globalList.PreviewMouseLeftButtonUp += delegate { GlobalPick(); };
            global.Box.PreviewKeyDown += (o, e) =>
            {
                if (e.Key == Key.Down && globalList.Items.Count > 0) { globalList.SelectedIndex = Math.Min(globalList.Items.Count - 1, globalList.SelectedIndex + 1); globalList.ScrollIntoView(globalList.SelectedItem); e.Handled = true; }
                else if (e.Key == Key.Up && globalList.SelectedIndex > 0) { globalList.SelectedIndex--; e.Handled = true; }
                else if (e.Key == Key.Enter) { if (globalList.SelectedIndex < 0 && globalList.Items.Count > 0) globalList.SelectedIndex = 0; GlobalPick(); e.Handled = true; }
            };
            PreviewKeyDown += (o, e) => { if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { global.Box.Focus(); e.Handled = true; } };

            Loaded += delegate
            {
                if (!Settings.IsSet) { Go("home"); Home.FirstRun(); }
                else { Reload(ShotDir != null ? (Action)Shots : null); Go(StartPage); }
            };
        }

        public readonly Image sideArt = new Image();
        public readonly Image pageArt = new Image();
        public string CurrentKey = "home";

        Button CapButton(string glyph, bool close)
        {
            Button b = new Button { Width = 46, Height = 34, Cursor = System.Windows.Input.Cursors.Arrow, Focusable = false };
            TextBlock t = Icons.Glyph(glyph, 10, Theme.B("#B9CFE2"));
            t.HorizontalAlignment = HorizontalAlignment.Center;
            b.Content = t;
            ControlTemplate ct = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border), "bd");
            bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            ct.VisualTree = bd;
            Trigger tr = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            tr.Setters.Add(new Setter(Border.BackgroundProperty, close ? Theme.B("#E81123") : Theme.B("#1A2D45"), "bd"));
            ct.Triggers.Add(tr);
            b.Template = ct;
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(b, true);
            return b;
        }

        void AddPage(string key, string glyph, string text, Page p)
        {
            p.Main = this;
            pages[key] = p;
            StackPanel content = new StackPanel { Orientation = Orientation.Horizontal };
            TextBlock gi = Icons.Glyph(glyph, 15, null);
            gi.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding("Foreground") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(RadioButton), 1) });
            gi.Margin = new Thickness(0, 0, 14, 0); gi.Width = 18;
            content.Children.Add(gi);
            content.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            RadioButton rb = new RadioButton { Content = content, GroupName = "nav", Style = Theme.S("Nav") };
            rb.Checked += delegate { Show(key); };
            navButtons[key] = rb;
            nav.Children.Add(rb);
        }

        public void Go(string key) { if (navButtons.ContainsKey(key)) { if (navButtons[key].IsChecked == true) Show(key); else navButtons[key].IsChecked = true; } }

        void Show(string key)
        {
            Page p = pages[key];
            CurrentKey = key;
            if (current == p) { p.OnShow(); return; }
            host.Children.Clear();
            host.Children.Add(p);
            current = p;
            pageArt.Visibility = p == Home ? Visibility.Collapsed : Visibility.Visible;
            Theme.FadeIn(p, 280, 14);
            p.OnShow();
        }

        public void SetStatus(string s) { status.Text = s; }

        /// <summary>Test aid (--shots=dir): visits every page and saves a PNG of the window, then closes.</summary>
        public string ShotDir;
        void Shots()
        {
            string[] keys = { "home", "manager", "auto", "custom", "editor", "replacer", "repair", "statics", "planner", "how", "about" };
            int i = 0;
            System.Windows.Threading.DispatcherTimer t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(3500) };
            Action step = null;
            step = () =>
            {
                if (i >= keys.Length) { t.Stop(); try { ReloadConsists(); Replacer.TestAllModes(); ReloadConsists(); } catch (Exception ex) { File.AppendAllText(Path.Combine(ShotDir, "errors.txt"), "reload after save: " + ex + Environment.NewLine); } Close(); return; }
                string k = keys[i++];
                Go(k);
                if (k == "manager" && Consists.Count > 0) { Manager.SelectConsist(Consists.First(c => c.Units.Count > 5).Path); Dispatcher.BeginInvoke(new Action(() => Manager.ClickUnitForTest(1)), System.Windows.Threading.DispatcherPriority.ApplicationIdle); }
                if (k == "replacer") Dispatcher.BeginInvoke(new Action(() => Replacer.TestSetup()), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                if (k == "statics") Dispatcher.BeginInvoke(new Action(() => Statics.OpenFirstBroken()), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                if (k == "planner") Dispatcher.BeginInvoke(new Action(() => Planner.TestSetup()), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                if (k == "editor" && Consists.Count > 0) { Editor.LoadConsist(Consists.First(c => c.Units.Count > 5)); }
            };
            t.Tick += delegate
            {
                string k = keys[i - 1];
                try
                {
                    FrameworkElement root = (FrameworkElement)Content;
                    System.Windows.Media.Imaging.RenderTargetBitmap rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                    rtb.Render(new System.Windows.Shapes.Rectangle { Width = root.ActualWidth, Height = root.ActualHeight, Fill = Background });
                    rtb.Render(root);
                    System.Windows.Media.Imaging.PngBitmapEncoder enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                    Directory.CreateDirectory(ShotDir);
                    using (FileStream fs = File.Create(Path.Combine(ShotDir, i.ToString("00") + "_" + k + ".png"))) enc.Save(fs);
                }
                catch (Exception ex) { File.AppendAllText(Path.Combine(ShotDir, "errors.txt"), k + ": " + ex + "\r\n"); }
                if (k == "manager")
                {   // picture of the right-click menu of a unit (it opens in its own popup window)
                    try
                    {
                        ContextMenu m = Manager.MenuForTest(1);
                        if (m != null)
                        {
                            m.UpdateLayout();
                            System.Windows.Media.Imaging.RenderTargetBitmap mb = new System.Windows.Media.Imaging.RenderTargetBitmap(Math.Max(1, (int)m.ActualWidth), Math.Max(1, (int)m.ActualHeight), 96, 96, PixelFormats.Pbgra32);
                            mb.Render(m);
                            System.Windows.Media.Imaging.PngBitmapEncoder me = new System.Windows.Media.Imaging.PngBitmapEncoder();
                            me.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(mb));
                            using (FileStream fs = File.Create(Path.Combine(ShotDir, "menu.png"))) me.Save(fs);
                            m.IsOpen = false;
                        }
                    }
                    catch (Exception ex) { File.AppendAllText(Path.Combine(ShotDir, "errors.txt"), "menu: " + ex + Environment.NewLine); }
                }
                step();
            };
            step();
            t.Start();
        }

        /// <summary>Rescans TRAINSET + CONSISTS in the background, then tells every page.</summary>
        public void Reload(Action done)
        {
            string folder = Settings.TrainsFolder;
            SetStatus("Scanning " + folder + " …");
            Cursor = Cursors.AppStarting;
            Task.Factory.StartNew(() =>
            {
                Library lib = Library.Scan(folder);
                List<Consist> cons = Repair.LoadAll(lib);
                return Tuple.Create(lib, cons);
            }).ContinueWith(t =>
            {
                Cursor = null;
                if (t.IsFaulted) { SetStatus("Scan failed: " + t.Exception.GetBaseException().Message); return; }
                Lib = t.Result.Item1; Consists = t.Result.Item2;
                int broken = Repair.Scan(Lib, Consists).Count;
                SetStatus(Lib.Locos.Count() + " locos  ·  " + Lib.Coaches.Count() + " coaches / wagons  ·  " + Consists.Count + " consists" + (broken > 0 ? "  ·  " + broken + " need repair" : ""));
                statusRight.Text = Lib.TrainsFolder;
                foreach (Page p in pages.Values)
                {
                    try { p.OnData(); }
                    catch (Exception ex) { AppLog.Write("refresh of " + p.GetType().Name, ex); }
                }
                Art.Get(Lib, (h, sa) => { if (sa != null) { sideArt.Source = sa; Theme.FadeIn(sideArt, 900, 0); } Home.SetArt(h); if (h != null) pageArt.Source = h; });
                if (ShotDir == null) Thumbs.Prewarm(Lib.All);
                if (current != null) current.OnShow();
                if (done != null) done();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        public void ReloadConsists()
        {
            Consists = Repair.LoadAll(Lib);
            // one page failing to refresh must not stop the others (or the "Saved" message after a save)
            foreach (Page p in pages.Values)
            {
                try { p.OnData(); }
                catch (Exception ex) { AppLog.Write("refresh of " + p.GetType().Name, ex); }
            }
        }

        class Hit
        {
            public string Kind, Text, Sub; public Consist C; public Stock S;
            public override string ToString() { return Text; }
        }

        void GlobalSearch(string q)
        {
            if (string.IsNullOrWhiteSpace(q)) { globalPop.IsOpen = false; return; }
            List<object> items = new List<object>();
            string ql = q.ToLowerInvariant();
            foreach (Consist c in Consists.Where(c => SearchBox.Match((c.Title + " " + c.FileName).ToLowerInvariant(), ql)).Take(30))
                items.Add(Item("CONSIST", c.Title, c.FileName + ".con  ·  " + c.Units.Count + " units", new Hit { C = c }));
            foreach (Stock s in Lib.Locos.Where(s => SearchBox.Match(s.Search, ql)).Take(30))
                items.Add(Item("LOCO", s.File, s.Sub, new Hit { S = s }));
            foreach (Stock s in Lib.Coaches.Where(s => SearchBox.Match(s.Search, ql)).Take(60))
                items.Add(Item(s.Category, s.File, s.Sub, new Hit { S = s }));
            if (items.Count == 0) items.Add(new ListBoxItem { Content = new TextBlock { Text = "Nothing found", Foreground = Theme.B("#8FB3C7") }, IsEnabled = false });
            globalList.ItemsSource = items;
            globalPop.IsOpen = true;
        }

        ListBoxItem Item(string tag, string text, string sub, Hit h)
        {
            StackPanel p = new StackPanel { Orientation = Orientation.Horizontal };
            Brush bg = tag == "CONSIST" ? Theme.B("#19D39A") : (tag == "LOCO" ? Theme.B("#00B2FF") : Theme.CategoryBrush(tag));
            p.Children.Add(new Border { Background = bg, CornerRadius = new CornerRadius(4), Padding = new Thickness(5, 1, 5, 1), MinWidth = 60, Margin = new Thickness(0, 0, 8, 0), Child = new TextBlock { Text = tag, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = tag == "CONSIST" ? Theme.B("#06121C") : Brushes.White, HorizontalAlignment = HorizontalAlignment.Center }, VerticalAlignment = VerticalAlignment.Center });
            StackPanel t = new StackPanel();
            t.Children.Add(new TextBlock { Text = text, FontSize = 13 });
            t.Children.Add(new TextBlock { Text = sub, FontSize = 11, Foreground = Theme.B("#8FB3C7") });
            p.Children.Add(t);
            return new ListBoxItem { Content = p, Tag = h };
        }

        void GlobalPick()
        {
            ListBoxItem it = globalList.SelectedItem as ListBoxItem;
            if (it == null || !(it.Tag is Hit)) return;
            Hit h = (Hit)it.Tag;
            globalPop.IsOpen = false;
            global.Text = "";
            if (h.C != null) { Go("manager"); Manager.SelectConsist(h.C.Path); }
            else if (h.S != null) { Go("editor"); Editor.FocusStock(h.S); }
        }

        /// <summary>Message listing every consist saved, with display and file names.</summary>
        public void ShowSaved(List<Consist> saved, List<string> notes)
        {
            System.Text.StringBuilder b = new System.Text.StringBuilder();
            b.Append(saved.Count == 1 ? "1 consist saved" : saved.Count + " consists saved");
            b.Append(" in " + Lib.ConsistsFolder + ":\r\n\r\n");
            int i = 1;
            foreach (Consist c in saved)
                b.Append(i++ + ".  " + c.Name + "\r\n      file: " + Path.GetFileName(c.Path) + "   (" + c.Units.Count + " units)\r\n");
            if (notes != null && notes.Count > 0) { b.Append("\r\nNotes:\r\n"); foreach (string n in notes.Distinct()) b.Append("•  " + n + "\r\n"); }
            Dialog.Show(this, "Saved", b.ToString());
        }

        /// <summary>Unique .con path for a file name; adds " (2)", " (3)"… when taken.</summary>
        public string FreePath(string fileName, HashSet<string> reserved)
        {
            string baseName = Names.SafeFile(fileName);
            string p = Path.Combine(Lib.ConsistsFolder, baseName + ".con");
            int n = 2;
            while (File.Exists(p) || (reserved != null && reserved.Contains(p.ToLowerInvariant())))
                p = Path.Combine(Lib.ConsistsFolder, baseName + " (" + n++ + ").con");
            if (reserved != null) reserved.Add(p.ToLowerInvariant());
            return p;
        }
    }

    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            string trains = null, page = "home", selftest = null, report = null, shots = null;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a.StartsWith("--trains=")) trains = a.Substring(9).Trim('"');
                else if (a.StartsWith("--page=")) page = a.Substring(7);
                else if (a == "--selftest" && i + 1 < args.Length) selftest = args[++i];
                else if (a.StartsWith("--report=")) report = a.Substring(9).Trim('"');
                else if (a.StartsWith("--shots=")) shots = a.Substring(8).Trim('"');
                else if (a == "--extrastest" && i + 2 < args.Length) return SelfTest.ExtrasTest(args[i + 1], args[i + 2]);
                else if (a == "--acedump" && i + 2 < args.Length) return SelfTest.AceDump(args[i + 1], args[i + 2]);
                else if (a == "--shapedump" && i + 2 < args.Length) return SelfTest.ShapeDump(args[i + 1], args[i + 2]);
                else if (a == "--arttest" && i + 2 < args.Length) return SelfTest.ArtTest(args[i + 1], args[i + 2]);
                else if (a == "--acttest" && i + 2 < args.Length) return SelfTest.ActTest(args[i + 1], args[i + 2]);
                else if (a == "--thumbtest" && i + 2 < args.Length) return SelfTest.ThumbTest(args[i + 1], args[i + 2], i + 3 < args.Length ? args[i + 3] : null);
            }
            if (selftest != null) return SelfTest.Run(selftest, report ?? Path.Combine(Path.GetTempPath(), "ConsistMaker-selftest.txt"));
            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            Theme.Load(app);
            app.DispatcherUnhandledException += (s, e) =>
            {
                e.Handled = true;
                string logged = AppLog.Write("unexpected error", e.Exception);
                Dialog.Show(app.MainWindow, "Something went wrong", e.Exception.Message + Environment.NewLine + Environment.NewLine +
                    (logged != null ? "The details were written to " + logged : "The details could not be written to a log file."));
            };
            Settings st = Settings.Load();
            if (trains != null && Directory.Exists(trains)) st.TrainsFolder = trains;
            MainWindow w = new MainWindow(st) { StartPage = page, ShotDir = shots };
            if (shots != null) { w.Left = -20000; w.Top = 0; w.WindowStartupLocation = WindowStartupLocation.Manual; w.ShowActivated = false; w.ShowInTaskbar = false; }
            return app.Run(w);
        }
    }
}

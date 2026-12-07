// ORTS Consist Maker Utility - theme helpers, small UI factories, animations, dialogs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace ConsistMaker
{
    public static class Theme
    {
        // font roles (all ship with Windows 11; Segoe UI is the fallback on older Windows)
        public static readonly FontFamily UiFont = new FontFamily("Segoe UI Variable Text, Segoe UI");          // body, tabs, buttons, inputs
        public static readonly FontFamily SmallFont = new FontFamily("Segoe UI Variable Small, Segoe UI");      // captions, sub lines, chips (<= 12 px)
        public static readonly FontFamily DisplayFont = new FontFamily("Segoe UI Variable Display, Segoe UI");  // page titles, big headings
        public static readonly FontFamily HeadFont = new FontFamily("Bahnschrift, Segoe UI");                   // app name, numbers, section labels (DIN, rail signage feel)
        public static readonly FontFamily MonoFont = new FontFamily("Cascadia Mono, Consolas");                 // tagline, licence, diffs
        static readonly Dictionary<string, SolidColorBrush> brushes = new Dictionary<string, SolidColorBrush>();

        public static Color C(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
        public static SolidColorBrush B(string hex)
        {
            SolidColorBrush b;
            if (!brushes.TryGetValue(hex, out b)) { b = new SolidColorBrush(C(hex)); b.Freeze(); brushes[hex] = b; }
            return b;
        }

        public static void Load(Application app)
        {
            using (Stream s = typeof(Theme).Assembly.GetManifestResourceStream("ConsistMaker.Theme.xaml"))
                app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(s));
        }

        public static BitmapImage Logo()
        {
            try
            {
                Stream s = typeof(Theme).Assembly.GetManifestResourceStream("ConsistMaker.logo.png");
                if (s == null) return null;
                BitmapImage b = new BitmapImage();
                b.BeginInit(); b.StreamSource = s; b.CacheOption = BitmapCacheOption.OnLoad; b.EndInit(); b.Freeze();
                return b;
            }
            catch { return null; }
        }

        public static Style S(string key) { return (Style)Application.Current.FindResource(key); }

        // ---------------- factories

        public static Border Card(UIElement child, double pad = 14)
        {
            // glass card like the Home page: soft gradient, cyan-to-violet edge, faint glow
            Border b = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14), Padding = new Thickness(pad), Child = child };
            b.Background = new LinearGradientBrush(C("#D9112540"), C("#EE0A1628"), new Point(0, 0), new Point(0.4, 1));
            b.BorderBrush = new LinearGradientBrush(Color.FromArgb(170, 0, 198, 255), Color.FromArgb(90, 140, 82, 255), new Point(0, 0), new Point(1, 1));
            return b;
        }

        public static TextBlock H(string text, double size = 11.5)
        {
            return new TextBlock { Text = text.ToUpperInvariant(), FontFamily = HeadFont, FontSize = size, Foreground = B("#19D39A"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) };
        }

        public static TextBlock Title(string text)
        {
            TextBlock t = new TextBlock { Text = text, FontFamily = DisplayFont, FontSize = 30, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 2) };
            t.Foreground = new LinearGradientBrush(Colors.White, C("#9BE7FF"), new Point(0, 0), new Point(1, 0));
            t.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = C("#00B7FF"), BlurRadius = 16, ShadowDepth = 0, Opacity = 0.55 };
            return t;
        }

        public static TextBlock Muted(string text, double size = 12.5)
        {
            return new TextBlock { Text = text, FontFamily = size <= 12 ? SmallFont : UiFont, Foreground = B("#9CC0D8"), FontSize = size, TextWrapping = TextWrapping.Wrap };
        }

        public static Button Btn(string text, RoutedEventHandler click, string style = null, string tip = null)
        {
            Button b = new Button { Content = text, Margin = new Thickness(0, 0, 8, 0) };
            if (style != null) b.Style = S(style);
            if (tip != null) b.ToolTip = tip;
            if (click != null) b.Click += click;
            return b;
        }

        public static RadioButton Seg(string text, string group, bool on)
        {
            return new RadioButton { Content = text, GroupName = group, IsChecked = on, Style = S("Seg") };
        }

        public static StackPanel Row(params UIElement[] kids)
        {
            StackPanel p = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (UIElement k in kids) p.Children.Add(Detach(k));
            return p;
        }

        /// <summary>
        /// Takes a control out of the panel / border / content it is in now, so it can be placed again.
        /// Pages that rebuild a part of their layout (e.g. after a save) reuse their controls; WPF refuses a control
        /// that still has a parent ("Specified element is already the logical child of another element").
        /// </summary>
        public static T Detach<T>(T element) where T : UIElement
        {
            if (element == null) return null;
            DependencyObject parent = LogicalTreeHelper.GetParent(element) ?? System.Windows.Media.VisualTreeHelper.GetParent(element);
            Panel panel = parent as Panel;
            if (panel != null) { panel.Children.Remove(element); return element; }
            Decorator decorator = parent as Decorator;
            if (decorator != null) { if (decorator.Child == element) decorator.Child = null; return element; }
            ContentControl content = parent as ContentControl;
            if (content != null) { if (content.Content == element) content.Content = null; return element; }
            ContentPresenter presenter = parent as ContentPresenter;
            if (presenter != null) { if (presenter.Content == element) presenter.Content = null; return element; }
            ItemsControl items = parent as ItemsControl;
            if (items != null) items.Items.Remove(element);
            return element;
        }

        public static StackPanel Field(string label, UIElement control)
        {
            StackPanel p = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            p.Children.Add(new TextBlock { Text = label, FontFamily = SmallFont, Foreground = B("#8FB3C7"), FontSize = 12, Margin = new Thickness(0, 0, 0, 4) });
            p.Children.Add(Detach(control));
            return p;
        }

        public static Brush CategoryBrush(string cat)
        {
            switch (cat)
            {
                case Cat.Loco: return B("#00B2FF");
                case Cat.POWER: return B("#3DA5FF");
                case Cat.AC1: return B("#C9A54A");
                case Cat.AC2: return B("#2FB8A8");
                case Cat.AC3: case Cat.AC3E: return B("#1F8FA8");
                case Cat.EC: return B("#B08ED6");
                case Cat.CC: return B("#6C8BD9");
                case Cat.SS: return B("#5C7A99");
                case Cat.SL: return B("#3D6FB3");
                case Cat.GS: return B("#7D8FA3");
                case Cat.SLR: case Cat.LUG: return B("#8A7A62");
                case Cat.PC: return B("#D98E4A");
                case Cat.EOG: return B("#4F6A7A");
                case Cat.VISTA: return B("#19D39A");
                case Cat.FREIGHT: return B("#8A5A44");
                default: return B("#55606E");
            }
        }

        // ---------------- animations

        public static void FadeIn(UIElement e, double ms = 260, double dy = 10, double delayMs = 0)
        {
            e.Opacity = 0;
            TranslateTransform t = new TranslateTransform(0, dy);
            e.RenderTransform = t;
            IEasingFunction ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            DoubleAnimation op = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)) { BeginTime = TimeSpan.FromMilliseconds(delayMs), EasingFunction = ease };
            DoubleAnimation y = new DoubleAnimation(dy, 0, TimeSpan.FromMilliseconds(ms)) { BeginTime = TimeSpan.FromMilliseconds(delayMs), EasingFunction = ease };
            e.BeginAnimation(UIElement.OpacityProperty, op);
            t.BeginAnimation(TranslateTransform.YProperty, y);
        }

        // ---------------- dark title bar

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);
        public static void DarkTitle(Window w)
        {
            w.SourceInitialized += delegate
            {
                try
                {
                    IntPtr h = new WindowInteropHelper(w).Handle;
                    int on = 1; DwmSetWindowAttribute(h, 20, ref on, 4);
                    int cap = 0x0022160B; DwmSetWindowAttribute(h, 35, ref cap, 4);   // caption colour (Win11) = #0B1622 (BGR)
                    int border = 0x008B6F1F; DwmSetWindowAttribute(h, 34, ref border, 4);
                }
                catch { }
            };
        }
    }

    /// <summary>Themed message box. Returns true for the primary button.</summary>
    public static class Dialog
    {
        public static bool Show(Window owner, string title, string text, string ok = "OK", string cancel = null, bool danger = false)
        {
            Window w = new Window
            {
                Owner = owner, WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
                SizeToContent = SizeToContent.WidthAndHeight, WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
                ShowInTaskbar = owner == null, FontFamily = Theme.UiFont, ResizeMode = ResizeMode.NoResize, Title = title
            };
            bool result = false;
            StackPanel p = new StackPanel { MaxWidth = 620, MinWidth = 380 };
            p.Children.Add(new TextBlock { Text = title, FontFamily = Theme.DisplayFont, FontWeight = FontWeights.SemiBold, FontSize = 19, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 10) });
            TextBox body = new TextBox
            {
                Text = text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, BorderThickness = new Thickness(0), Background = Brushes.Transparent,
                Foreground = Theme.B("#C8DCE8"), FontSize = 13, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0)
            };
            p.Children.Add(body);
            StackPanel bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            if (cancel != null) bar.Children.Add(Theme.Btn(cancel, delegate { w.Close(); }));
            Button okb = Theme.Btn(ok, delegate { result = true; w.Close(); }, danger ? "Danger" : "Primary");
            okb.Margin = new Thickness(0); okb.IsDefault = true;
            bar.Children.Add(okb);
            p.Children.Add(bar);
            Border frame = new Border
            {
                Background = Theme.B("#0B1622"), BorderBrush = Theme.B("#1F6F8B"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
                Padding = new Thickness(24, 20, 24, 20), Margin = new Thickness(18), Child = p,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 28, ShadowDepth = 0, Opacity = 0.7, Color = Colors.Black }
            };
            frame.MouseLeftButtonDown += delegate { try { w.DragMove(); } catch { } };
            w.Content = frame;
            w.KeyDown += (s, e) => { if (e.Key == Key.Escape) w.Close(); };
            w.Loaded += delegate
            {
                frame.RenderTransformOrigin = new Point(0.5, 0.5);
                ScaleTransform st = new ScaleTransform(0.94, 0.94); frame.RenderTransform = st;
                DoubleAnimation a = new DoubleAnimation(0.94, 1, TimeSpan.FromMilliseconds(200)) { EasingFunction = new BackEase { Amplitude = 0.3, EasingMode = EasingMode.EaseOut } };
                st.BeginAnimation(ScaleTransform.ScaleXProperty, a); st.BeginAnimation(ScaleTransform.ScaleYProperty, a);
                frame.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)));
            };
            w.ShowDialog();
            return result;
        }
    }

    /// <summary>The error log. Writes with file sharing (Help reads it too) and falls back to %TEMP% when needed.</summary>
    public static class AppLog
    {
        public static string File { get { return Path.Combine(Settings.Dir, "error.log"); } }

        /// <summary>Appends a dated entry; returns the file it went into (null if nothing could be written).</summary>
        public static string Write(string what, Exception error)
        {
            string text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + what + (error == null ? "" : ": " + error) + Environment.NewLine + Environment.NewLine;
            foreach (string path in new[] { File, Path.Combine(Path.GetTempPath(), "ORTS Consist Maker error.log") })
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using (FileStream fs = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                    using (StreamWriter w = new StreamWriter(fs, new System.Text.UTF8Encoding(false)))
                        w.Write(text);
                    return path;
                }
                catch { }
            }
            return null;
        }
    }

    public class Settings
    {
        public static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ORTS Consist Maker"); } }
        static string FilePath { get { return Path.Combine(Dir, "settings.txt"); } }
        public static string BackupDir { get { return Path.Combine(Dir, "Backups"); } }
        public string TrainsFolder = "";
        public string LastLoco = "";

        public static Settings Load()
        {
            Settings s = new Settings();
            try
            {
                if (File.Exists(FilePath))
                    foreach (string line in File.ReadAllLines(FilePath))
                    {
                        int i = line.IndexOf('=');
                        if (i < 0) continue;
                        string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim();
                        if (k == "TrainsFolder") s.TrainsFolder = v;
                        else if (k == "LastLoco") s.LastLoco = v;
                    }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllLines(FilePath, new[] { "TrainsFolder=" + TrainsFolder, "LastLoco=" + LastLoco });
            }
            catch { }
        }

        public bool IsSet { get { return !string.IsNullOrEmpty(TrainsFolder) && Directory.Exists(Path.Combine(TrainsFolder, "TRAINSET")); } }
    }
}

// ORTS Consist Maker Utility - How it works: animated step-by-step tutorials played over screenshots recorded from the app.
// Steps come from Help\steps.txt (same file the GIF maker uses); GIFs for sharing sit next to it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace ConsistMaker
{
    public class HowPage : Page
    {
        class Step { public string Image, Caption; public Rect Box; }
        class Tut { public string Key, Title, Sub; public List<Step> Steps = new List<Step>(); }

        public static string HelpDir { get { return System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Help"); } }
        const double SW = 1360, SH = 860;

        readonly List<Tut> tuts = new List<Tut>();
        readonly StackPanel tutList = new StackPanel();
        readonly Image shot = new Image { Stretch = Stretch.Fill, Width = SW, Height = SH };
        readonly System.Windows.Shapes.Path dim = new System.Windows.Shapes.Path { Fill = new SolidColorBrush(Color.FromArgb(150, 2, 6, 14)) };
        readonly Rectangle ring = new Rectangle { Width = 100, Height = 40, RadiusX = 10, RadiusY = 10, Stroke = Theme.B("#22D3FF"), StrokeThickness = 3 };
        readonly Canvas overlay = new Canvas { Width = SW, Height = SH };
        readonly Grid stage = new Grid { Width = SW, Height = SH };
        readonly TextBlock stepTitle = new TextBlock { Foreground = Theme.B("#39E37A"), FontWeight = FontWeights.SemiBold, FontSize = 12 };
        readonly TextBlock caption = new TextBlock { Foreground = Brushes.White, FontSize = 16, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
        readonly StackPanel dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        readonly Button playBtn;
        readonly System.Windows.Threading.DispatcherTimer timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        readonly Dictionary<string, BitmapImage> images = new Dictionary<string, BitmapImage>();
        readonly Dictionary<Tut, Border> tutCards = new Dictionary<Tut, Border>();
        Tut cur; int idx; bool playing = true;

        public HowPage()
        {
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition());
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(270) });
            ColumnDefinitions.Add(new ColumnDefinition());
            StackPanel top = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            top.Children.Add(Theme.Title("How it works"));
            top.Children.Add(Theme.Muted("Short tutorials recorded from this app. They play by themselves; use the arrows to go at your own pace. The same tutorials are saved as GIFs you can share."));
            SetColumnSpan(top, 2); Children.Add(top);

            StackPanel left = new StackPanel();
            left.Children.Add(tutList);
            Button gifs = Theme.Btn("Open GIF folder", delegate { try { System.Diagnostics.Process.Start("explorer.exe", "\"" + HelpDir + "\""); } catch { } });
            gifs.Margin = new Thickness(0, 10, 0, 0); gifs.HorizontalAlignment = HorizontalAlignment.Left;
            left.Children.Add(gifs);
            // help: something not working?
            StackPanel hc = new StackPanel();
            hc.Children.Add(Theme.H("Need help?"));
            hc.Children.Add(Theme.Muted("Found a bug or something confusing? Report it on GitHub (details filled in for you), or email a suggestion.", 12));
            Button rb = Theme.Btn("Report a bug", delegate { BugReport.Open(Main, "how"); }, "Primary");
            rb.Margin = new Thickness(0, 10, 0, 0); rb.HorizontalAlignment = HorizontalAlignment.Left;
            hc.Children.Add(rb);
            hc.Children.Add(new TextBlock { Text = "Bugs: GitHub issues  ·  Ideas: " + BugReport.Email, TextWrapping = TextWrapping.Wrap, Foreground = Theme.B("#22D3FF"), FontSize = 12, Margin = new Thickness(0, 8, 0, 0) });
            Border hcb = Theme.Card(hc); hcb.Margin = new Thickness(0, 16, 0, 0);
            left.Children.Add(hcb);
            Grid.SetRow(left, 1); Children.Add(left);

            // stage: screenshot + dimmed surroundings + pulsing ring, scaled to fit
            stage.Children.Add(shot);
            overlay.Children.Add(dim);
            ring.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Theme.C("#00C6FF"), BlurRadius = 24, ShadowDepth = 0, Opacity = 0.95 };
            Canvas.SetLeft(ring, 0); Canvas.SetTop(ring, 0);
            overlay.Children.Add(ring);
            stage.Children.Add(overlay);
            Viewbox vb = new Viewbox { Child = stage, Stretch = Stretch.Uniform };
            Border frame = new Border { Child = vb, CornerRadius = new CornerRadius(10), BorderBrush = Theme.B("#1E4466"), BorderThickness = new Thickness(1), Background = Theme.B("#050B16"), ClipToBounds = true };

            Grid rg = new Grid { Margin = new Thickness(14, 0, 0, 0) };
            rg.RowDefinitions.Add(new RowDefinition());
            rg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rg.Children.Add(frame);
            Grid bar = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            bar.ColumnDefinitions.Add(new ColumnDefinition());
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel capP = new StackPanel(); capP.Children.Add(stepTitle); capP.Children.Add(caption);
            bar.Children.Add(capP);
            playBtn = Theme.Btn("Pause", delegate { playing = !playing; playBtn.Content = playing ? "Pause" : "Play"; if (playing) timer.Start(); else timer.Stop(); });
            StackPanel ctl = Theme.Row(dots, Theme.Btn("◀", delegate { Go(idx - 1, true); }), playBtn, Theme.Btn("▶", delegate { Go(idx + 1, true); }));
            ctl.Margin = new Thickness(14, 0, 0, 0); ctl.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(ctl, 1); bar.Children.Add(ctl);
            Border barB = Theme.Card(bar); barB.Margin = new Thickness(0, 12, 0, 0);
            Grid.SetRow(barB, 1); rg.Children.Add(barB);
            Grid.SetRow(rg, 1); Grid.SetColumn(rg, 1); Children.Add(rg);

            timer.Tick += delegate { Next(); };
            Load();
        }

        void Load()
        {
            string f = System.IO.Path.Combine(HelpDir, "steps.txt");
            if (!File.Exists(f)) { caption.Text = "Tutorial files are missing (" + f + ")."; return; }
            foreach (string raw in File.ReadAllLines(f))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                string[] p = line.Split('|');
                if (p[0] == "tutorial" && p.Length >= 4) tuts.Add(new Tut { Key = p[1], Title = p[2], Sub = p[3] });
                else if (p[0] == "step" && p.Length >= 4 && tuts.Count > 0)
                {
                    double[] r = p[2].Split(',').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                    tuts[tuts.Count - 1].Steps.Add(new Step { Image = p[1], Box = new Rect(r[0], r[1], r[2], r[3]), Caption = p[3] });
                }
            }
            string[] grads = { "#1D4DFF,#00C6FF", "#11998E,#38EF7D", "#7F00FF,#C471ED", "#F7971E,#FF5F6D", "#0ED2F7,#2A6DF4" };
            int i = 0;
            foreach (Tut t in tuts)
            {
                Tut tt = t;
                string[] g = grads[i++ % grads.Length].Split(',');
                StackPanel c = new StackPanel();
                c.Children.Add(new TextBlock { Text = t.Title, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 14 });
                c.Children.Add(new TextBlock { Text = t.Sub + "  ·  " + t.Steps.Count + " steps", Foreground = Theme.B("#DDEBFF"), FontSize = 11.5, Opacity = 0.85 });
                Border b = new Border { Child = c, CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 0, 8), Cursor = System.Windows.Input.Cursors.Hand, Opacity = 0.55 };
                b.Background = new LinearGradientBrush(Theme.C(g[0]), Theme.C(g[1]), 0);
                b.MouseLeftButtonUp += delegate { Open(tt); };
                tutCards[t] = b;
                tutList.Children.Add(b);
            }
            if (tuts.Count > 0) Open(tuts[0]);
        }

        public override void OnShow() { if (playing && cur != null) timer.Start(); }

        void Open(Tut t)
        {
            cur = t;
            foreach (KeyValuePair<Tut, Border> kv in tutCards) kv.Value.Opacity = kv.Key == t ? 1 : 0.55;
            dots.Children.Clear();
            for (int k = 0; k < t.Steps.Count; k++) dots.Children.Add(new Ellipse { Width = 8, Height = 8, Margin = new Thickness(3, 0, 3, 0) });
            Go(0, true);
        }

        void Next()
        {
            if (cur == null) return;
            if (!IsVisible) { timer.Stop(); return; }
            if (idx + 1 < cur.Steps.Count) Go(idx + 1, false);
            else
            {
                int ti = tuts.IndexOf(cur);
                Open(tuts[(ti + 1) % tuts.Count]);
            }
        }

        BitmapImage Img(string name)
        {
            BitmapImage b;
            if (images.TryGetValue(name, out b)) return b;
            try
            {
                b = new BitmapImage();
                b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(System.IO.Path.Combine(HelpDir, name)); b.EndInit(); b.Freeze();
            }
            catch { b = null; }
            images[name] = b;
            return b;
        }

        void Go(int i, bool user)
        {
            if (cur == null || cur.Steps.Count == 0) return;
            idx = (i + cur.Steps.Count) % cur.Steps.Count;
            Step s = cur.Steps[idx];
            BitmapImage img = Img(s.Image);
            if (shot.Source != img) { shot.Source = img; Theme.FadeIn(shot, 300, 0); }
            Rect r = s.Box; r.Inflate(6, 6);
            dim.Data = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, SW, SH)), new RectangleGeometry(r, 10, 10));
            // move the ring smoothly to the new box, then pulse
            Duration d = new Duration(TimeSpan.FromMilliseconds(450));
            IEasingFunction ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
            ring.BeginAnimation(Canvas.LeftProperty, new DoubleAnimation(r.X, d) { EasingFunction = ease });
            ring.BeginAnimation(Canvas.TopProperty, new DoubleAnimation(r.Y, d) { EasingFunction = ease });
            ring.BeginAnimation(WidthProperty, new DoubleAnimation(r.Width, d) { EasingFunction = ease });
            ring.BeginAnimation(HeightProperty, new DoubleAnimation(r.Height, d) { EasingFunction = ease });
            ring.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0.45, new Duration(TimeSpan.FromMilliseconds(700))) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever });
            stepTitle.Text = cur.Title.ToUpperInvariant() + "  ·  STEP " + (idx + 1) + " OF " + cur.Steps.Count;
            caption.Text = s.Caption;
            Theme.FadeIn(caption, 260, 6);
            for (int k = 0; k < dots.Children.Count; k++) ((Ellipse)dots.Children[k]).Fill = Theme.B(k == idx ? "#22D3FF" : "#24415E");
            if (user && playing) { timer.Stop(); timer.Start(); }
            else if (playing && !timer.IsEnabled) timer.Start();
        }
    }
}

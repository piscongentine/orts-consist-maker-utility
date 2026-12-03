// ORTS Consist Maker Utility - Platform-fit planner: route -> path -> tick stops -> how many coaches fit.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ConsistMaker
{
    public class PlannerPage : Page
    {
        readonly ComboBox route = new ComboBox(), path = new ComboBox();
        readonly StackPanel stopsPanel = new StackPanel();
        readonly TextBlock stopsInfo = new TextBlock { Foreground = Theme.B("#8FB3C7"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 6) };
        readonly RadioButton locos1 = Theme.Seg("1 loco", "plloco", true), locos2 = Theme.Seg("2 locos", "plloco", false), locos0 = Theme.Seg("Self-propelled (VB / EMU)", "plloco", false);
        readonly TextBox margin = new TextBox { Text = "10", Width = 60 };
        readonly StackPanel result = new StackPanel();
        readonly StackPanel fits = new StackPanel();
        List<Stop> stops = new List<Stop>();
        bool loadingRoutes, testPending;
        int loadToken;

        public PlannerPage()
        {
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition());
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(400) });
            ColumnDefinitions.Add(new ColumnDefinition());
            StackPanel top = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            top.Children.Add(Theme.Title("Platform-fit planner"));
            top.Children.Add(Theme.Muted("Pick a route and a path, tick the stations your train stops at, and see the longest rake that fits every ticked platform, plus which of your consists already fit."));
            SetColumnSpan(top, 2); Children.Add(top);

            Grid lg = new Grid();
            for (int i = 0; i < 4; i++) lg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            lg.RowDefinitions.Add(new RowDefinition());
            lg.Children.Add(Theme.Field("Route", route));
            StackPanel pf = Theme.Field("Path", path); pf.Margin = new Thickness(0, 10, 0, 0);
            Grid.SetRow(pf, 1); lg.Children.Add(pf);
            StackPanel sel = Theme.Row(Theme.Btn("Tick all", delegate { TickAll(true); }), Theme.Btn("Untick all", delegate { TickAll(false); }));
            sel.Margin = new Thickness(0, 12, 0, 0);
            Grid.SetRow(sel, 2); lg.Children.Add(sel);
            Grid.SetRow(stopsInfo, 3); lg.Children.Add(stopsInfo);
            ScrollViewer ssv = new ScrollViewer { Content = stopsPanel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Grid.SetRow(ssv, 4); lg.Children.Add(ssv);
            Border lc = Theme.Card(lg);
            Grid.SetRow(lc, 1); Children.Add(lc);

            Grid rg = new Grid { Margin = new Thickness(14, 0, 0, 0) };
            rg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rg.RowDefinitions.Add(new RowDefinition());
            StackPanel opts = new StackPanel();
            opts.Children.Add(Theme.H("Traction"));
            StackPanel lr = Theme.Row(locos1, locos2, locos0, new TextBlock { Text = "   spare margin (m)", VerticalAlignment = VerticalAlignment.Center, Foreground = Theme.B("#8FB3C7") }, margin);
            lr.Margin = new Thickness(0, 6, 0, 0);
            opts.Children.Add(lr);
            rg.Children.Add(Theme.Card(opts));
            Border rc = Theme.Card(result); rc.Margin = new Thickness(0, 12, 0, 0);
            Grid.SetRow(rc, 1); rg.Children.Add(rc);
            StackPanel fc = new StackPanel();
            fc.Children.Add(Theme.H("Your consists against the shortest ticked platform"));
            ScrollViewer fsv = new ScrollViewer { Content = fits, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 8, 0, 0) };
            Grid fg = new Grid();
            fg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            fg.RowDefinitions.Add(new RowDefinition());
            fg.Children.Add(fc); Grid.SetRow(fsv, 1); fg.Children.Add(fsv);
            Border fb = Theme.Card(fg); fb.Margin = new Thickness(0, 12, 0, 0);
            Grid.SetRow(fb, 2); rg.Children.Add(fb);
            Grid.SetColumn(rg, 1); Grid.SetRow(rg, 1); Children.Add(rg);

            route.SelectionChanged += delegate { LoadPaths(); };
            path.SelectionChanged += delegate { LoadStops(); };
            RoutedEventHandler re = delegate { Compute(); };
            locos1.Checked += re; locos2.Checked += re; locos0.Checked += re;
            margin.TextChanged += delegate { Compute(); };
            ShowMessage("Choose a route to begin.");
        }

        bool Ready { get { return Main != null && Lib != null && !string.IsNullOrEmpty(Lib.TrainsFolder); } }

        public override void OnShow() { if (route.Items.Count == 0) LoadRoutes(); }
        public override void OnData() { route.Items.Clear(); if (Main != null && IsVisible) LoadRoutes(); }

        class Item { public string Text, Value; public object Tag; public override string ToString() { return Text; } }

        void LoadRoutes()
        {
            if (!Ready || loadingRoutes) return;
            route.Items.Clear();
            foreach (string r in RouteDb.Routes(Lib.TrainsFolder)) route.Items.Add(new Item { Text = Path.GetFileName(r), Value = r });
            if (route.Items.Count == 0) { ShowMessage("No routes with a track database were found next to this TRAINS folder."); return; }
            route.SelectedIndex = 0;
        }

        void LoadPaths()
        {
            path.Items.Clear(); stopsPanel.Children.Clear(); stops = new List<Stop>();
            Item r = route.SelectedItem as Item; if (r == null) return;
            foreach (PathFile p in PathFile.List(r.Value)) path.Items.Add(new Item { Text = p.Name, Value = p.FilePath, Tag = p });
            stopsInfo.Text = path.Items.Count + " paths";
            if (path.Items.Count > 0) path.SelectedIndex = 0; else ShowMessage("This route has no paths.");
        }

        void LoadStops()
        {
            Item r = route.SelectedItem as Item, p = path.SelectedItem as Item;
            stopsPanel.Children.Clear(); stops = new List<Stop>();
            if (r == null || p == null) return;
            int token = ++loadToken;
            string folder = r.Value; PathFile pf = (PathFile)p.Tag;
            stopsInfo.Text = "Reading the track database and path…";
            ShowMessage("Working…");
            Task.Run(() =>
            {
                RouteDb db = RouteDb.Load(folder);
                if (db.Error != null) throw new Exception(db.Error);
                pf.Read();
                return db.StopsOnPath(pf);
            }).ContinueWith(t =>
            {
                if (token != loadToken) return;
                if (t.IsFaulted) { stopsInfo.Text = "Could not read this route: " + t.Exception.GetBaseException().Message; ShowMessage("—"); return; }
                stops = t.Result;
                foreach (Stop sx in stops) if (sx.MinLength < 30) sx.Ticked = false;   // staff halts / sidings: not real stops
                FillStops();
                if (testPending) { testPending = false; }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        void FillStops()
        {
            stopsPanel.Children.Clear();
            foreach (Stop s in stops)
            {
                Stop st = s;
                CheckBox cb = new CheckBox { IsChecked = st.Ticked, Margin = new Thickness(0, 3, 0, 3) };
                StackPanel c = new StackPanel();
                Grid line = new Grid();
                line.ColumnDefinitions.Add(new ColumnDefinition());
                line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                line.Children.Add(new TextBlock { Text = (st.Order + 1) + ".  " + st.Station, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis });
                TextBlock len = new TextBlock { Text = st.MinLength.ToString("0") + " m", Foreground = Theme.B("#22D3FF"), Margin = new Thickness(10, 0, 0, 0) };
                Grid.SetColumn(len, 1); line.Children.Add(len);
                c.Children.Add(line);
                c.Children.Add(new TextBlock { Text = string.Join("  ·  ", st.Platforms.Select(x => x.Name + " " + x.Length.ToString("0") + " m")), Foreground = Theme.B("#6F93AB"), FontSize = 11.5, TextWrapping = TextWrapping.Wrap });
                c.Width = 320;
                cb.Content = c;
                cb.Checked += delegate { st.Ticked = true; Compute(); };
                cb.Unchecked += delegate { st.Ticked = false; Compute(); };
                stopsPanel.Children.Add(cb);
            }
            stopsInfo.Text = stops.Count == 0 ? "No platforms were found along this path." : stops.Count + " stations with platforms along this path, in running order. Untick the ones your train runs through.";
            Compute();
        }

        void TickAll(bool on) { foreach (UIElement e in stopsPanel.Children) ((CheckBox)e).IsChecked = on; }

        void ShowMessage(string m)
        {
            result.Children.Clear(); fits.Children.Clear();
            result.Children.Add(Theme.H("Result"));
            result.Children.Add(new TextBlock { Text = m, Foreground = Theme.B("#8FB3C7"), Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap });
        }

        static double Avg(IEnumerable<double> v, double fallback) { List<double> l = v.Where(x => x > 5 && x < 40).ToList(); return l.Count == 0 ? fallback : l.Average(); }

        void Compute()
        {
            if (!Ready) return;
            List<Stop> on = stops.Where(s => s.Ticked && s.Platforms.Count > 0).ToList();
            if (on.Count == 0) { ShowMessage(stops.Count == 0 ? "No stations on this path." : "Tick at least one stop."); return; }
            Stop limit = on.OrderBy(s => s.MinLength).First();
            double plat = limit.MinLength;
            double spare; if (!double.TryParse(margin.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out spare)) spare = 10;
            int nLoco = locos0.IsChecked == true ? 0 : locos2.IsChecked == true ? 2 : 1;
            double locoLen = Avg(Lib.Locos.Where(s => s.Category == Cat.Loco || s.Kind == StockKind.Loco).Select(s => s.Length), 20.0);
            double lhb = Avg(Lib.Coaches.Where(s => s.Family == "LHB").Select(s => s.Length), 23.54);
            double icf = Avg(Lib.Coaches.Where(s => s.Family == "ICF").Select(s => s.Length), 22.3);
            double vb = Avg(Lib.All.Where(s => s.Family == "VB").Select(s => s.Length), 24.0);
            double room = plat - spare - nLoco * locoLen;

            result.Children.Clear();
            result.Children.Add(Theme.H("Result"));
            TextBlock big = new TextBlock { FontFamily = Theme.HeadFont, FontSize = 30, Foreground = Brushes.White, Margin = new Thickness(0, 6, 0, 0) };
            int bestLhb = Math.Max(0, (int)Math.Floor(room / lhb)), bestIcf = Math.Max(0, (int)Math.Floor(room / icf)), bestVb = Math.Max(0, (int)Math.Floor((plat - spare) / vb));
            if (nLoco == 0) big.Inlines.Add(new System.Windows.Documents.Run(bestVb + " cars") { Foreground = Theme.B("#22D3FF") });
            else
            {
                big.Inlines.Add(new System.Windows.Documents.Run(bestLhb + " LHB") { Foreground = Theme.B("#22D3FF") });
                big.Inlines.Add(new System.Windows.Documents.Run("   or   ") { FontSize = 16, Foreground = Theme.B("#6F93AB") });
                big.Inlines.Add(new System.Windows.Documents.Run(bestIcf + " ICF") { Foreground = Theme.B("#39E37A") });
                big.Inlines.Add(new System.Windows.Documents.Run("  coaches") { FontSize = 16, Foreground = Theme.B("#8FB3C7") });
            }
            big.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Theme.C("#00B7FF"), BlurRadius = 14, ShadowDepth = 0, Opacity = 0.4 };
            result.Children.Add(big);
            result.Children.Add(new TextBlock
            {
                Text = "Shortest ticked platform: " + plat.ToString("0") + " m at " + limit.Station + " (" + limit.Platforms.OrderBy(x => x.Length).First().Name + ").  "
                     + "Room for coaches = " + plat.ToString("0") + " − " + spare.ToString("0") + " spare" + (nLoco > 0 ? " − " + nLoco + " × " + locoLen.ToString("0.0") + " m loco" : "") + " = " + Math.Max(0, nLoco == 0 ? plat - spare : room).ToString("0") + " m.  "
                     + "Average lengths from your TRAINSET: LHB " + lhb.ToString("0.00") + " m, ICF " + icf.ToString("0.00") + " m" + (nLoco == 0 ? ", VB car " + vb.ToString("0.00") + " m" : "") + ".",
                Foreground = Theme.B("#8FB3C7"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0)
            });
            WrapPanel tight = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            foreach (Stop s in on.OrderBy(x => x.MinLength).Take(6))
            {
                Border chip = new Border { CornerRadius = new CornerRadius(11), Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 6, 6), Background = Theme.B(s == limit ? "#3A1D2B" : "#12263C"), BorderBrush = Theme.B(s == limit ? "#FF5C8A" : "#1E4466"), BorderThickness = new Thickness(1) };
                chip.Child = new TextBlock { Text = s.Station + "  " + s.MinLength.ToString("0") + " m", Foreground = Brushes.White, FontSize = 11.5 };
                tight.Children.Add(chip);
            }
            result.Children.Add(tight);

            fits.Children.Clear();
            List<Tuple<Consist, double>> rows = Main.Consists.Select(c => Tuple.Create(c, c.LengthM(Lib))).OrderByDescending(x => x.Item2 <= plat ? 1 : 0).ThenByDescending(x => x.Item2 <= plat ? x.Item2 : -x.Item2).ToList();
            int nFit = rows.Count(x => x.Item2 <= plat);
            fits.Children.Add(new TextBlock { Text = nFit + " of " + rows.Count + " consists fit (" + plat.ToString("0") + " m). Longest fitting first; click one to open it in the Consist manager.", Foreground = Theme.B("#8FB3C7"), FontSize = 12, Margin = new Thickness(0, 0, 0, 6), TextWrapping = TextWrapping.Wrap });
            foreach (Tuple<Consist, double> row in rows.Take(150))
            {
                Consist c = row.Item1; bool ok = row.Item2 <= plat;
                Grid g = new Grid { Margin = new Thickness(0, 2, 0, 2) };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
                g.Children.Add(Icons.Glyph(ok ? Icons.Check : Icons.Warn, 12, Theme.B(ok ? "#39E37A" : "#FF5C8A")));
                TextBlock nm = new TextBlock { Text = c.Title, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = c.FileName };
                Grid.SetColumn(nm, 1); g.Children.Add(nm);
                TextBlock ln = new TextBlock { Text = row.Item2.ToString("0") + " m", Foreground = Theme.B(ok ? "#22D3FF" : "#FF8FAE"), HorizontalAlignment = HorizontalAlignment.Right };
                Grid.SetColumn(ln, 2); g.Children.Add(ln);
                double diff = plat - row.Item2;
                TextBlock df = new TextBlock { Text = (diff >= 0 ? "+" : "") + diff.ToString("0"), Foreground = Theme.B("#6F93AB"), HorizontalAlignment = HorizontalAlignment.Right };
                Grid.SetColumn(df, 3); g.Children.Add(df);
                Button b = new Button { Content = g, HorizontalContentAlignment = HorizontalAlignment.Stretch, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(6, 3, 6, 3), Cursor = System.Windows.Input.Cursors.Hand, Style = null };
                b.Template = FlatTemplate();
                b.Click += delegate { Main.Go("manager"); Main.Manager.SelectConsist(c.Path); };
                fits.Children.Add(b);
            }
        }

        static ControlTemplate flat;
        static ControlTemplate FlatTemplate()
        {
            if (flat != null) return flat;
            ControlTemplate ct = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border), "bd");
            bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            bd.SetValue(Border.PaddingProperty, new Thickness(6, 3, 6, 3));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
            bd.AppendChild(cp);
            ct.VisualTree = bd;
            Trigger tr = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            tr.Setters.Add(new Setter(Border.BackgroundProperty, Theme.B("#14304A"), "bd"));
            ct.Triggers.Add(tr);
            flat = ct;
            return ct;
        }

        /// <summary>Screenshot hook: choose the first path that has several stops.</summary>
        public void TestSetup()
        {
            testPending = true;
            if (route.Items.Count == 0) LoadRoutes();
        }
    }
}

// ORTS Consist Maker Utility - Home / setup, consist repair, create automatically, create custom.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Effects;
using System.Windows.Controls.Primitives;

namespace ConsistMaker
{
    /// <summary>Display name + file name with "same as display name" (ticked by default).</summary>
    public class NameFields : StackPanel
    {
        public readonly TextBox Display = new TextBox();
        public readonly TextBox FileName = new TextBox();
        public readonly CheckBox Same = new CheckBox { Content = "File name same as display name", IsChecked = true, Margin = new Thickness(0, 2, 0, 10) };

        public NameFields()
        {
            Children.Add(Theme.Field("Display name (shown in Open Rails)", Display));
            Children.Add(Same);
            Children.Add(Theme.Field("File name (.con)", FileName));
            Display.TextChanged += delegate { if (Same.IsChecked == true) FileName.Text = Names.SafeFile(Display.Text); };
            Same.Checked += delegate { FileName.IsEnabled = false; FileName.Text = Names.SafeFile(Display.Text); };
            Same.Unchecked += delegate { FileName.IsEnabled = true; };
            FileName.IsEnabled = false;
        }

        public string DisplayText { get { return Display.Text.Trim(); } }
        public string FileText { get { return Same.IsChecked == true ? Names.SafeFile(Display.Text) : Names.SafeFile(FileName.Text); } }
        public bool Valid { get { return DisplayText.Length > 0; } }
    }

    // ============================================================== HOME / SETUP
    public class HomePage : Page
    {
        readonly TextBox folder = new TextBox();
        readonly UniformGrid stats = new UniformGrid { Rows = 1, Margin = new Thickness(0, 18, 0, 0) };
        readonly StackPanel firstRun = new StackPanel();
        readonly Image art = new Image { Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };

        public HomePage()
        {
            // night train art behind the welcome text, fading into the page
            Grid artBox = new Grid { Height = 330, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(-22, -18, -22, 0), ClipToBounds = true, IsHitTestVisible = false };
            artBox.Children.Add(art);
            artBox.OpacityMask = new LinearGradientBrush(Colors.Black, Color.FromArgb(0, 0, 0, 0), 90) { GradientStops = { new GradientStop(Colors.Black, 0), new GradientStop(Color.FromArgb(220, 0, 0, 0), 0.55), new GradientStop(Color.FromArgb(0, 0, 0, 0), 1) } };
            Grid leftFade = new Grid { IsHitTestVisible = false };
            leftFade.Background = new LinearGradientBrush(Color.FromArgb(235, 8, 16, 30), Color.FromArgb(0, 8, 16, 30), 0) { GradientStops = { new GradientStop(Color.FromArgb(240, 8, 16, 30), 0), new GradientStop(Color.FromArgb(150, 8, 16, 30), 0.35), new GradientStop(Color.FromArgb(0, 8, 16, 30), 0.65) } };
            artBox.Children.Add(leftFade);
            Children.Add(artBox);

            StackPanel p = new StackPanel();
            TextBlock welcome = new TextBlock { Text = "Welcome", FontFamily = Theme.DisplayFont, FontSize = 46, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, Margin = new Thickness(0, 26, 0, 0) };
            welcome.Effect = new DropShadowEffect { Color = Theme.C("#00A8FF"), BlurRadius = 24, ShadowDepth = 0, Opacity = 0.55 };
            p.Children.Add(welcome);
            p.Children.Add(new TextBlock { Text = "// Build. Run. Enjoy./", FontFamily = Theme.MonoFont, FontSize = 17, Foreground = Theme.B("#22D3FF"), Margin = new Thickness(2, 2, 0, 6) });
            p.Children.Add(new TextBlock { Text = "Create, repair and manage MSTS / Open Rails consists and activity statics for ORTS INDIA.", Foreground = Theme.B("#A9C2D8"), FontSize = 13.5, Margin = new Thickness(2, 0, 0, 0) });
            firstRun.Margin = new Thickness(0, 14, 0, 0);
            firstRun.Visibility = Visibility.Collapsed;
            Border fr = Theme.Card(new TextBlock { Text = "First start: choose your rolling stock folder. It is the TRAINS folder that holds TRAINSET (locos and coaches) and CONSISTS. It is remembered for next time.", TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White });
            fr.BorderBrush = Theme.B("#00B2FF");
            firstRun.Children.Add(fr);
            p.Children.Add(firstRun);

            p.Children.Add(new Border { Height = 70 });
            p.Children.Add(stats);

            StackPanel quick = new StackPanel();
            quick.Children.Add(Theme.H("Quick start"));
            UniformGrid qb = new UniformGrid { Columns = 4, Margin = new Thickness(0, 10, 0, 0) };
            qb.Children.Add(QuickBtn(Icons.Bolt, "Rajdhani / Shatabdi / Express", "Real IR formations", "auto", "#1D4DFF", "#00B4FF"));
            qb.Children.Add(QuickBtn(Icons.Add, "Custom rake", "Single or double loco", "custom", "#0F9D6E", "#19D39A"));
            qb.Children.Add(QuickBtn(Icons.Swap, "Bulk replacer", "7 modes, before / after", "replacer", "#6A2CD8", "#A35CFF"));
            qb.Children.Add(QuickBtn(Icons.Parking, "Activity statics", "Edit, add and repair", "statics", "#C2410C", "#FF8A3D"));
            qb.Children.Add(QuickBtn(Icons.List, "Consist manager", "View, edit, replace", "manager", "#0E7490", "#22D3EE"));
            qb.Children.Add(QuickBtn(Icons.Edit, "Classic editor", "Unit by unit", "editor", "#1E3A8A", "#3B82F6"));
            qb.Children.Add(QuickBtn(Icons.Repair, "Repair consists", "Fix missing stock", "repair", "#9F1239", "#F43F5E"));
            qb.Children.Add(QuickBtn(Icons.Info, "About", "Licence and features", "about", "#334155", "#64748B"));
            quick.Children.Add(qb);
            Border qc = Theme.Card(quick, 18); qc.Margin = new Thickness(0, 18, 0, 0);
            p.Children.Add(qc);

            StackPanel set = new StackPanel();
            set.Children.Add(Theme.H("Rolling stock folder (TRAINS)"));
            Grid row = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(folder);
            Button browse = Theme.Btn("Browse…", delegate { Browse(); }); browse.Margin = new Thickness(8, 0, 0, 0);
            Grid.SetColumn(browse, 1); row.Children.Add(browse);
            Button save = Theme.Btn("Save and scan", delegate { Apply(); }, "Primary"); save.Margin = new Thickness(8, 0, 0, 0);
            Grid.SetColumn(save, 2); row.Children.Add(save);
            set.Children.Add(row);
            set.Children.Add(new TextBlock { Text = "Must contain TRAINSET and CONSISTS, e.g. C:\\OR\\TRAINS", Foreground = Theme.B("#4F7488"), FontSize = 11.5, Margin = new Thickness(0, 6, 0, 0) });
            Border sc = Theme.Card(set, 18); sc.Margin = new Thickness(0, 18, 0, 0);
            p.Children.Add(sc);
            Children.Add(new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        }

        public void SetArt(BitmapSource b) { if (b != null) { art.Source = b; Theme.FadeIn(art, 900, 0); } }

        Button QuickBtn(string glyph, string title, string sub, string page, string c1, string c2)
        {
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            Border ic = new Border { Width = 38, Height = 38, CornerRadius = new CornerRadius(10), Background = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), Margin = new Thickness(0, 0, 12, 0), Child = Icons.Glyph(glyph, 17, Brushes.White) };
            ((TextBlock)ic.Child).HorizontalAlignment = HorizontalAlignment.Center;
            g.Children.Add(ic);
            StackPanel t = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            t.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 13.5, Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis });
            t.Children.Add(new TextBlock { Text = sub, FontSize = 11.5, Foreground = new SolidColorBrush(Color.FromArgb(210, 255, 255, 255)), TextTrimming = TextTrimming.CharacterEllipsis });
            Grid.SetColumn(t, 1); g.Children.Add(t);
            Button b = new Button { Content = g, Cursor = System.Windows.Input.Cursors.Hand, Margin = new Thickness(0, 0, 12, 12), HorizontalContentAlignment = HorizontalAlignment.Stretch };
            LinearGradientBrush bg = new LinearGradientBrush(Theme.C(c1), Theme.C(c2), 0);
            ControlTemplate ct = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border), "bd");
            bd.SetValue(Border.BackgroundProperty, bg);
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
            bd.SetValue(Border.PaddingProperty, new Thickness(14, 12, 14, 12));
            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            bd.AppendChild(cp);
            ct.VisualTree = bd;
            Trigger tr = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            tr.Setters.Add(new Setter(UIElement.EffectProperty, new DropShadowEffect { Color = Theme.C(c2), BlurRadius = 22, ShadowDepth = 0, Opacity = 0.8 }, "bd"));
            ct.Triggers.Add(tr);
            b.Template = ct;
            b.Click += delegate { Main.Go(page); };
            return b;
        }

        public void FirstRun()
        {
            firstRun.Visibility = Visibility.Visible;
            if (string.IsNullOrEmpty(folder.Text)) folder.Text = Directory.Exists(@"C:\OR\TRAINS") ? @"C:\OR\TRAINS" : "";
            Theme.FadeIn(firstRun, 400, 16);
        }

        void Browse()
        {
            System.Windows.Forms.FolderBrowserDialog d = new System.Windows.Forms.FolderBrowserDialog { Description = "Choose the TRAINS folder (it holds TRAINSET and CONSISTS)", SelectedPath = folder.Text };
            if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) folder.Text = d.SelectedPath;
        }

        void Apply()
        {
            string f = folder.Text.Trim().TrimEnd('\\');
            if (Path.GetFileName(f).Equals("TRAINSET", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(f).Equals("CONSISTS", StringComparison.OrdinalIgnoreCase)) f = Path.GetDirectoryName(f);
            if (!Directory.Exists(Path.Combine(f, "TRAINSET"))) { Dialog.Show(Main, "Folder not valid", "No TRAINSET folder inside:\r\n" + f + "\r\n\r\nChoose the TRAINS folder (for example C:\\OR\\TRAINS)."); return; }
            Directory.CreateDirectory(Path.Combine(f, "CONSISTS"));
            Main.Settings.TrainsFolder = f; Main.Settings.Save();
            firstRun.Visibility = Visibility.Collapsed;
            Main.Reload(null);
        }

        public override void OnShow()
        {
            if (string.IsNullOrEmpty(folder.Text)) folder.Text = Main.Settings.TrainsFolder;
        }

        public override void OnData()
        {
            folder.Text = Main.Settings.TrainsFolder;
            stats.Children.Clear();
            int broken = Repair.Scan(Lib, Main.Consists).Count;
            Stat(Icons.Train, "Locomotives", Lib.Locos.Count().ToString(), "#1D4DFF", "#00B4FF");
            Stat(Icons.Coach, "Coaches", Lib.Coaches.Count(s => s.Kind == StockKind.Coach).ToString(), "#0F9D6E", "#19D39A");
            Stat(Icons.Grid, "LHB / ICF", Lib.Coaches.Count(s => s.Family == "LHB") + " / " + Lib.Coaches.Count(s => s.Family == "ICF"), "#6A2CD8", "#A35CFF");
            Stat(Icons.List, "Consists", Main.Consists.Count.ToString(), "#0E7490", "#22D3EE");
            Stat(broken > 0 ? Icons.Warn : Icons.Check, "Need repair", broken.ToString(), "#C2410C", "#FF8A3D");
            int i = 0;
            foreach (UIElement e in stats.Children) Theme.FadeIn(e, 300, 12, i++ * 60);
        }

        void Stat(string glyph, string label, string value, string c1, string c2)
        {
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            StackPanel s = new StackPanel();
            s.Children.Add(new TextBlock { Text = value, FontFamily = Theme.HeadFont, FontSize = 30, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White });
            s.Children.Add(new TextBlock { Text = label, Foreground = new SolidColorBrush(Color.FromArgb(225, 255, 255, 255)), FontSize = 12.5 });
            g.Children.Add(s);
            Border ic = new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(22), Background = new SolidColorBrush(Color.FromArgb(55, 255, 255, 255)), VerticalAlignment = VerticalAlignment.Center, Child = Icons.Glyph(glyph, 19, Brushes.White) };
            ((TextBlock)ic.Child).HorizontalAlignment = HorizontalAlignment.Center;
            Grid.SetColumn(ic, 1); g.Children.Add(ic);
            Border b = new Border { Child = g, CornerRadius = new CornerRadius(14), Padding = new Thickness(18, 14, 16, 14), Margin = new Thickness(0, 0, 12, 0), Background = new LinearGradientBrush(Theme.C(c1), Theme.C(c2), 20) };
            b.Effect = new DropShadowEffect { Color = Theme.C(c2), BlurRadius = 18, ShadowDepth = 0, Opacity = 0.45 };
            stats.Children.Add(b);
        }
    }

    // ============================================================== REPAIR
    public class RepairPage : Page
    {
        readonly StackPanel list = new StackPanel();
        readonly StockPicker loco = new StockPicker("Search a loco…");
        readonly RadioButton lhb = Theme.Seg("LHB", "repfam", true), icf = Theme.Seg("ICF", "repfam", false), anyf = Theme.Seg("Any", "repfam", false);
        readonly Preview3D preview = new Preview3D();
        readonly TextBlock head = new TextBlock { Foreground = Theme.B("#8FB3C7"), FontSize = 12.5, Margin = new Thickness(0, 0, 0, 8) };
        List<BrokenConsist> broken = new List<BrokenConsist>();
        readonly List<CheckBox> checks = new List<CheckBox>();

        public RepairPage()
        {
            ColumnDefinitions.Add(new ColumnDefinition());
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(400) });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition());
            StackPanel top = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            top.Children.Add(Theme.Title("Consist repair"));
            top.Children.Add(Theme.Muted("Finds consists whose locos or coaches are missing from TRAINSET and swaps them for stock you have. The original file is backed up first."));
            SetColumnSpan(top, 2); Children.Add(top);

            Grid left = new Grid();
            left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            left.RowDefinitions.Add(new RowDefinition());
            StackPanel bar = new StackPanel();
            bar.Children.Add(head);
            bar.Children.Add(Theme.Row(Theme.Btn("Select all", delegate { SetAll(true); }), Theme.Btn("Select none", delegate { SetAll(false); }), Theme.Btn("Rescan", delegate { Main.Reload(null); })));
            bar.Margin = new Thickness(0, 0, 0, 10);
            left.Children.Add(bar);
            ScrollViewer sv = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Grid.SetRow(sv, 1); left.Children.Add(sv);
            Border lc = Theme.Card(left); Grid.SetRow(lc, 1); Children.Add(lc);

            StackPanel right = new StackPanel { Margin = new Thickness(14, 0, 0, 0) };
            right.Children.Add(Theme.H("Replacement stock"));
            right.Children.Add(Theme.Field("Loco to use for missing locos", loco));
            right.Children.Add(Theme.Field("Coach type for missing coaches", Theme.Row(lhb, icf, anyf)));
            right.Children.Add(Theme.Muted("Each missing coach is replaced by a coach of the same class (1A, 2A, 3A, SL, GS, SLR, pantry, EOG…) from the chosen family.", 11.5));
            Button selRepair = Theme.Btn("Repair selected", delegate { DoRepair(false); }, "Primary"); selRepair.Margin = new Thickness(0, 14, 8, 0);
            Button allRepair = Theme.Btn("Select all and repair", delegate { DoRepair(true); }, "Good"); allRepair.Margin = new Thickness(0, 14, 0, 0);
            right.Children.Add(Theme.Row(selRepair, allRepair));
            preview.Height = 260; preview.Margin = new Thickness(0, 16, 0, 0);
            right.Children.Add(preview);
            Grid.SetRow(right, 1); Grid.SetColumn(right, 1); Children.Add(right);
            loco.Hover += preview.Show;
            loco.SelectedChanged += s => { preview.Show(s); if (s != null) { Main.Settings.LastLoco = s.Key; Main.Settings.Save(); } RefreshPlans(); };
            lhb.Checked += delegate { RefreshPlans(); }; icf.Checked += delegate { RefreshPlans(); }; anyf.Checked += delegate { RefreshPlans(); };
        }

        string Family { get { return lhb.IsChecked == true ? "LHB" : (icf.IsChecked == true ? "ICF" : "Any"); } }

        public override void OnData()
        {
            loco.SetSource(Lib.Locos.OrderBy(s => s.IsAI).ThenBy(s => s.File));
            if (loco.Selected == null)
            {
                Stock last;
                Lib.ByKey.TryGetValue(Main.Settings.LastLoco ?? "", out last);
                if (last == null) last = Lib.Locos.FirstOrDefault(s => !s.IsAI);
                loco.Selected = last;
            }
            broken = Repair.Scan(Lib, Main.Consists);
            Build();
        }

        void Build()
        {
            list.Children.Clear(); checks.Clear();
            head.Text = broken.Count == 0 ? "All " + Main.Consists.Count + " consists are complete. Nothing to repair." : broken.Count + " of " + Main.Consists.Count + " consists have missing stock:";
            RefreshPlans();
        }

        void RefreshPlans()
        {
            if (Lib == null) return;
            list.Children.Clear(); checks.Clear();
            int i = 0;
            foreach (BrokenConsist b in broken)
            {
                Repair.Plan(Lib, b, loco.Selected, Family);
                StackPanel p = new StackPanel();
                CheckBox cb = new CheckBox { IsChecked = b.Selected, Tag = b };
                StackPanel t = new StackPanel();
                t.Children.Add(new TextBlock { Text = b.Consist.Title, FontSize = 14, FontWeight = FontWeights.SemiBold });
                t.Children.Add(new TextBlock { Text = Path.GetFileName(b.Consist.Path) + "  ·  " + b.Summary, Foreground = Theme.B("#FFB547"), FontSize = 11.5 });
                cb.Content = t;
                BrokenConsist bc = b;
                cb.Checked += delegate { bc.Selected = true; }; cb.Unchecked += delegate { bc.Selected = false; };
                checks.Add(cb);
                p.Children.Add(cb);
                StackPanel units = new StackPanel { Margin = new Thickness(26, 6, 0, 0) };
                foreach (BrokenUnit m in b.Missing)
                {
                    Grid g = new Grid();
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    g.Children.Add(new TextBlock { Text = "#" + (m.Index + 1) + "  " + (m.Unit.IsEngine ? "Engine " : "") + m.Unit.File + "  (" + m.GuessedCategory + ")", Foreground = Theme.B("#FF8A9A"), FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = m.Unit.Folder + "\\" + m.Unit.File });
                    TextBlock arrow = new TextBlock { Text = "→", Foreground = Theme.B("#8FB3C7"), HorizontalAlignment = HorizontalAlignment.Center };
                    Grid.SetColumn(arrow, 1); g.Children.Add(arrow);
                    TextBlock to = new TextBlock { Text = m.Replacement != null ? m.Replacement.File + "  (" + m.Replacement.Category + ")" : "no replacement found", Foreground = m.Replacement != null ? Theme.B("#19D39A") : Theme.B("#8FB3C7"), FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = m.Replacement != null ? m.Replacement.Folder : null };
                    Grid.SetColumn(to, 2); g.Children.Add(to);
                    Stock rep = m.Replacement;
                    to.MouseEnter += delegate { if (rep != null) preview.Show(rep); };
                    units.Children.Add(g);
                }
                p.Children.Add(units);
                Border card = new Border { Child = p, Padding = new Thickness(10), Margin = new Thickness(0, 0, 0, 8), CornerRadius = new CornerRadius(8), Background = Theme.B("#0B1622"), BorderBrush = Theme.B("#18465A"), BorderThickness = new Thickness(1) };
                list.Children.Add(card);
                Theme.FadeIn(card, 240, 8, Math.Min(500, i++ * 35));
            }
        }

        void SetAll(bool on) { foreach (CheckBox c in checks) c.IsChecked = on; }

        void DoRepair(bool all)
        {
            if (all) SetAll(true);
            List<BrokenConsist> todo = broken.Where(b => b.Selected).ToList();
            if (todo.Count == 0) { Dialog.Show(Main, "Nothing selected", "Tick the consists to repair first."); return; }
            if (loco.Selected == null && todo.Any(b => b.Missing.Any(m => m.Unit.IsEngine))) { Dialog.Show(Main, "Choose a loco", "Pick the loco to use for missing locos."); return; }
            if (!Dialog.Show(Main, "Repair " + todo.Count + " consist" + (todo.Count > 1 ? "s" : "") + "?", "Missing locos → " + (loco.Selected != null ? loco.Selected.File : "-") + "\r\nMissing coaches → same class, " + Family + " coaches\r\n\r\nOriginals are backed up to:\r\n" + Settings.BackupDir, "Repair", "Cancel")) return;
            List<string> done = new List<string>();
            int units = 0;
            foreach (BrokenConsist b in todo)
            {
                try { int n = Repair.Apply(Lib, b, Settings.BackupDir); units += n; done.Add(b.Consist.Title + "  (" + Path.GetFileName(b.Consist.Path) + ") - " + n + " of " + b.Missing.Count + " fixed"); }
                catch (Exception ex) { done.Add(b.Consist.Title + " - FAILED: " + ex.Message); }
            }
            Main.ReloadConsists();
            broken = Repair.Scan(Lib, Main.Consists);
            Build();
            Dialog.Show(Main, "Repair finished", units + " units replaced in " + todo.Count + " consists:\r\n\r\n" + string.Join("\r\n", done));
        }
    }

    // ============================================================== CREATE AUTOMATICALLY
    public class AutoPage : Page
    {
        readonly StackPanel templates = new StackPanel();
        readonly RadioButton lhb = Theme.Seg("LHB", "autofam", true), icf = Theme.Seg("ICF", "autofam", false);
        readonly StockPicker loco = new StockPicker("Search a loco…");
        readonly StockPicker loco2 = new StockPicker("Second loco (optional)…");
        readonly ComboBox coachSet = new ComboBox();
        readonly TextBox copies = new TextBox { Text = "1", Width = 70 };
        readonly NameFields names = new NameFields();
        readonly ConsistStrip strip = new ConsistStrip();
        readonly Preview3D preview = new Preview3D();
        readonly TextBlock note = new TextBlock { Foreground = Theme.B("#8FB3C7"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
        RakeTemplate template = RakeTemplate.All[0];
        Consist built;
        List<string> notes = new List<string>();

        public AutoPage()
        {
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition());
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(340) });
            ColumnDefinitions.Add(new ColumnDefinition());
            StackPanel top = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            top.Children.Add(Theme.Title("Create automatically"));
            top.Children.Add(Theme.Muted("Real Indian Railways formations. Pick the train type, loco and coach family; the right coaches are chosen for you."));
            SetColumnSpan(top, 3); Children.Add(top);

            StackPanel tp = new StackPanel();
            tp.Children.Add(Theme.H("1  ·  Train type"));
            tp.Children.Add(templates);
            tp.Children.Add(note);
            Border tc = Theme.Card(new ScrollViewer { Content = tp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Grid.SetRow(tc, 1); Children.Add(tc);
            for (int i = 0; i < RakeTemplate.All.Length; i++)
            {
                RakeTemplate t = RakeTemplate.All[i];
                RadioButton rb = new RadioButton { GroupName = "tpl", Style = Theme.S("Seg"), IsChecked = i == 0, HorizontalContentAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8) };
                StackPanel c = new StackPanel { Margin = new Thickness(2, 4, 2, 4), Width = 230 };
                c.Children.Add(new TextBlock { Text = t.Name, FontSize = 15, FontFamily = Theme.HeadFont });
                c.Children.Add(new TextBlock { Text = t.LhbOrder.Length + " coaches LHB · " + t.IcfOrder.Length + " ICF", FontSize = 11.5, Foreground = Theme.B("#8FB3C7") });
                rb.Content = c;
                rb.Checked += delegate { template = t; if (names.Display.Text.Length == 0 || RakeTemplate.All.Any(x => names.Display.Text.StartsWith(x.Name))) names.Display.Text = t.Name; Rebuild(); };
                templates.Children.Add(rb);
            }

            StackPanel op = new StackPanel();
            op.Children.Add(Theme.H("2  ·  Loco and coaches"));
            op.Children.Add(Theme.Field("Loco", loco));
            op.Children.Add(Theme.Field("Second loco (double heading, optional)", loco2));
            op.Children.Add(Theme.Field("Coach family", Theme.Row(lhb, icf)));
            op.Children.Add(Theme.Field("Coach set", coachSet));
            op.Children.Add(Theme.H("3  ·  Names and copies"));
            op.Children.Add(names);
            op.Children.Add(Theme.Field("How many copies", copies));
            Button save = Theme.Btn("Save consist(s)", delegate { Save(); }, "Primary"); save.Margin = new Thickness(0, 6, 0, 0); save.Padding = new Thickness(18, 9, 18, 9);
            op.Children.Add(save);
            Border oc = Theme.Card(new ScrollViewer { Content = op, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            oc.Margin = new Thickness(12, 0, 0, 0);
            Grid.SetRow(oc, 1); Grid.SetColumn(oc, 1); Children.Add(oc);

            preview.Margin = new Thickness(12, 0, 0, 0);
            Grid.SetRow(preview, 1); Grid.SetColumn(preview, 2); Children.Add(preview);
            strip.Margin = new Thickness(0, 12, 0, 0);
            Grid.SetRow(strip, 2); SetColumnSpan(strip, 3); Children.Add(strip);
            strip.UnitClicked += i => { if (built != null && i < built.Units.Count) preview.Show(Lib.Resolve(built.Units[i])); };
            strip.Editable = true;

            loco.Hover += preview.Show; loco2.Hover += preview.Show;
            loco.SelectedChanged += s => { preview.Show(s); Rebuild(); };
            loco2.SelectedChanged += s => Rebuild();
            lhb.Checked += delegate { FillSets(); Rebuild(); }; icf.Checked += delegate { FillSets(); Rebuild(); };
            coachSet.SelectionChanged += delegate { Rebuild(); };
            names.Display.Text = template.Name;
        }

        string Family { get { return icf.IsChecked == true ? "ICF" : "LHB"; } }

        public override void OnData()
        {
            loco.SetSource(Lib.Locos.OrderBy(s => s.IsAI).ThenBy(s => s.File));
            loco2.SetSource(Lib.Locos.OrderBy(s => s.IsAI).ThenBy(s => s.File));
            if (loco.Selected == null) { Stock l; Lib.ByKey.TryGetValue(Main.Settings.LastLoco ?? "", out l); loco.Selected = l ?? Lib.Locos.FirstOrDefault(s => !s.IsAI); }
            FillSets();
            Rebuild();
        }

        void FillSets()
        {
            if (Lib == null) return;
            List<string> sets = new List<string> { "Auto (best match)" };
            sets.AddRange(Lib.Coaches.Where(s => s.Kind == StockKind.Coach && s.Family == Family).Select(s => s.Folder).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s));
            coachSet.ItemsSource = sets;
            coachSet.SelectedIndex = 0;
        }

        void Rebuild()
        {
            if (Lib == null || Lib.All.Count == 0) return;
            string pref = coachSet.SelectedIndex > 0 ? coachSet.SelectedItem as string : null;
            built = RakeBuilder.Build(Lib, new[] { loco.Selected, loco2.Selected }, template.Order(Family), Family, pref, out notes);
            note.Text = template.Note + (notes.Count > 0 ? "\n\n" + string.Join("\n", notes) : "");
            strip.Show(built, Lib);
        }

        void Save()
        {
            if (built == null || built.Units.Count == 0) return;
            if (loco.Selected == null) { Dialog.Show(Main, "Choose a loco", "Pick the loco for this rake."); return; }
            if (!names.Valid) { Dialog.Show(Main, "Name missing", "Type a display name."); return; }
            int n;
            if (!int.TryParse(copies.Text.Trim(), out n) || n < 1 || n > 50) { Dialog.Show(Main, "Copies", "Type a number of copies from 1 to 50."); return; }
            List<Consist> saved = new List<Consist>();
            HashSet<string> reserved = new HashSet<string>();
            for (int i = 1; i <= n; i++)
            {
                Consist c = built.Clone();
                string suffix = n > 1 ? " " + i : "";
                c.Name = names.DisplayText + suffix;
                string path = Main.FreePath(names.FileText + suffix, reserved);
                c.CfgName = Path.GetFileNameWithoutExtension(path);
                c.Save(path, Lib);
                saved.Add(c);
            }
            Main.ReloadConsists();
            Main.ShowSaved(saved, notes);
        }
    }

    // ============================================================== CREATE CUSTOM
    public class CustomPage : Page
    {
        readonly RadioButton single = Theme.Seg("Single loco", "cl", true), dbl = Theme.Seg("Double loco", "cl", false);
        readonly StockPicker loco1 = new StockPicker("First loco…"), loco2 = new StockPicker("Second loco…");
        readonly StackPanel loco2Field;
        readonly StackPanel rows = new StackPanel();
        readonly List<RowUi> rowUis = new List<RowUi>();
        readonly NameFields names = new NameFields();
        readonly ConsistStrip strip = new ConsistStrip();
        readonly Preview3D preview = new Preview3D();
        Consist built;

        class RowUi
        {
            public ComboBox Cat; public TextBox Count; public StockPicker[] Models = new StockPicker[3]; public ComboBox Mix; public Border View;
        }

        public CustomPage()
        {
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition());
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            ColumnDefinitions.Add(new ColumnDefinition());
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(380) });
            StackPanel top = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            top.Children.Add(Theme.Title("Create custom"));
            top.Children.Add(Theme.Muted("Single or double loco, then add coach groups in order. Each group can mix up to 3 coach models (alternating or in blocks)."));
            SetColumnSpan(top, 2); Children.Add(top);

            StackPanel left = new StackPanel();
            left.Children.Add(Theme.H("Locos"));
            left.Children.Add(Theme.Row(single, dbl));
            Grid lg = new Grid { Margin = new Thickness(0, 10, 0, 6) };
            lg.ColumnDefinitions.Add(new ColumnDefinition()); lg.ColumnDefinitions.Add(new ColumnDefinition());
            StackPanel f1 = Theme.Field("Loco 1", loco1); f1.Margin = new Thickness(0, 0, 8, 0);
            loco2Field = Theme.Field("Loco 2", loco2); Grid.SetColumn(loco2Field, 1); loco2Field.Visibility = Visibility.Collapsed;
            lg.Children.Add(f1); lg.Children.Add(loco2Field);
            left.Children.Add(lg);
            left.Children.Add(Theme.H("Coach groups (in order from the loco)"));
            left.Children.Add(rows);
            left.Children.Add(Theme.Row(Theme.Btn("+  Add group", delegate { AddRow(Cat.SL, 4); Rebuild(); }), Theme.Btn("Fill from Express template", delegate { FillTemplate(); })));
            Border lc = Theme.Card(new ScrollViewer { Content = left, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Grid.SetRow(lc, 1); Children.Add(lc);

            // right column: preview shrinks, names + Save always visible (scrolls on small windows)
            Grid right = new Grid { Margin = new Thickness(12, 0, 0, 0) };
            right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            preview.Height = 240;
            right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            right.Children.Add(preview);
            StackPanel nm = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            nm.Children.Add(names);
            Button save = Theme.Btn("Save consist", delegate { Save(); }, "Primary"); save.Padding = new Thickness(18, 9, 18, 9);
            nm.Children.Add(save);
            Border nmc = Theme.Card(nm);
            Grid.SetRow(nmc, 1); right.Children.Add(nmc);
            ScrollViewer rsv = new ScrollViewer { Content = right, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Grid.SetRow(rsv, 1); Grid.SetColumn(rsv, 1); Children.Add(rsv);
            strip.Margin = new Thickness(0, 12, 0, 0);
            Grid.SetRow(strip, 2); SetColumnSpan(strip, 2); Children.Add(strip);
            strip.UnitClicked += i => { if (built != null && i < built.Units.Count) preview.Show(Lib.Resolve(built.Units[i])); };
            strip.Editable = true;

            single.Checked += delegate { loco2Field.Visibility = Visibility.Collapsed; Rebuild(); };
            dbl.Checked += delegate { loco2Field.Visibility = Visibility.Visible; Theme.FadeIn(loco2Field, 220, 6); Rebuild(); };
            loco1.Hover += preview.Show; loco2.Hover += preview.Show;
            loco1.SelectedChanged += s => { preview.Show(s); Rebuild(); };
            loco2.SelectedChanged += s => { preview.Show(s); Rebuild(); };
            names.Display.Text = "Custom rake";
        }

        public override void OnData()
        {
            IEnumerable<Stock> ls = Lib.Locos.OrderBy(s => s.IsAI).ThenBy(s => s.File);
            loco1.SetSource(ls); loco2.SetSource(ls);
            if (loco1.Selected == null) { Stock l; Lib.ByKey.TryGetValue(Main.Settings.LastLoco ?? "", out l); loco1.Selected = l ?? Lib.Locos.FirstOrDefault(s => !s.IsAI); }
            foreach (RowUi r in rowUis) SetModelSources(r);
            if (rowUis.Count == 0) FillTemplate();
            Rebuild();
        }

        void FillTemplate()
        {
            rows.Children.Clear(); rowUis.Clear();
            AddRow(Cat.SLR, 1); AddRow(Cat.GS, 2); AddRow(Cat.SL, 8); AddRow(Cat.AC3, 6); AddRow(Cat.AC2, 2); AddRow(Cat.GS, 2); AddRow(Cat.SLR, 1);
            Rebuild();
        }

        void AddRow(string cat, int count)
        {
            RowUi r = new RowUi();
            r.Cat = new ComboBox { ItemsSource = Cat.Passenger.Concat(new[] { Cat.FREIGHT, Cat.POWER }).ToList(), SelectedItem = cat, Width = 78 };
            r.Count = new TextBox { Text = count.ToString(), Width = 48, Margin = new Thickness(6, 0, 6, 0) };
            r.Mix = new ComboBox { ItemsSource = new[] { "Alternate", "Blocks" }, SelectedIndex = 0, Width = 98, Margin = new Thickness(6, 0, 0, 0), ToolTip = "How the models are mixed: A B C A B C… or AAA BBB CCC" };
            // line 1: class, count, mix mode, remove      line 2: up to three coach models
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (int k = 0; k < 3; k++) g.ColumnDefinitions.Add(new ColumnDefinition());
            StackPanel line1 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            line1.Children.Add(r.Cat);
            line1.Children.Add(new TextBlock { Text = "×", Foreground = Theme.B("#8FB3C7"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) });
            line1.Children.Add(r.Count);
            line1.Children.Add(new TextBlock { Text = "coaches,  mix:", Foreground = Theme.B("#8FB3C7"), VerticalAlignment = VerticalAlignment.Center });
            line1.Children.Add(r.Mix);
            Button del = Theme.Btn("✕  Remove group", null, "Danger"); del.Padding = new Thickness(9, 4, 9, 4); del.Margin = new Thickness(10, 0, 0, 0);
            line1.Children.Add(del);
            Grid.SetColumnSpan(line1, 3); g.Children.Add(line1);
            for (int k = 0; k < 3; k++)
            {
                StockPicker sp = new StockPicker(k == 0 ? "Coach model…" : "Mix model " + (k + 1) + " (optional)");
                sp.Margin = new Thickness(0, 0, k < 2 ? 6 : 0, 0);
                Grid.SetRow(sp, 1); Grid.SetColumn(sp, k); g.Children.Add(sp);
                r.Models[k] = sp;
                sp.Hover += preview.Show;
                sp.SelectedChanged += s => { preview.Show(s); Rebuild(); };
            }
            Border b = new Border { Child = g, Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(10), CornerRadius = new CornerRadius(8), Background = Theme.B("#0B1622"), BorderBrush = Theme.B("#18465A"), BorderThickness = new Thickness(1) };
            r.View = b;
            del.Click += delegate { rows.Children.Remove(b); rowUis.Remove(r); Rebuild(); };
            r.Cat.SelectionChanged += delegate { SetModelSources(r); r.Models[0].Selected = DefaultFor(r.Cat.SelectedItem as string); Rebuild(); };
            r.Count.TextChanged += delegate { Rebuild(); };
            r.Mix.SelectionChanged += delegate { Rebuild(); };
            rows.Children.Add(b);
            rowUis.Add(r);
            if (Lib != null) { SetModelSources(r); r.Models[0].Selected = DefaultFor(cat); }
            Theme.FadeIn(b, 220, 6);
        }

        Stock DefaultFor(string cat)
        {
            if (Lib == null) return null;
            string fam = rowUis.SelectMany(x => x.Models).Where(m => m.Selected != null).Select(m => m.Selected.Family).FirstOrDefault() ?? "LHB";
            Dictionary<string, Stock> p = Lib.PickModels(fam, new[] { cat }, rowUis.SelectMany(x => x.Models).Where(m => m.Selected != null).Select(m => m.Selected.Folder).FirstOrDefault());
            Stock s; p.TryGetValue(cat, out s); return s;
        }

        void SetModelSources(RowUi r)
        {
            string cat = r.Cat.SelectedItem as string;
            // same category first, then every other coach (so any model can be mixed in)
            List<Stock> items = Lib.Coaches.Where(s => s.Category == cat).Concat(Lib.Coaches.Where(s => s.Category != cat)).ToList();
            foreach (StockPicker sp in r.Models) sp.SetSource(items);
        }

        void Rebuild()
        {
            if (Lib == null) return;
            List<CustomRow> list = new List<CustomRow>();
            foreach (RowUi r in rowUis)
            {
                int n; int.TryParse(r.Count.Text.Trim(), out n);
                list.Add(new CustomRow { Category = r.Cat.SelectedItem as string, Count = Math.Max(0, Math.Min(60, n)), Models = r.Models.Select(m => m.Selected).ToArray(), Mix = r.Mix.SelectedIndex == 1 ? MixMode.Blocks : MixMode.Alternate });
            }
            built = RakeBuilder.BuildCustom(dbl.IsChecked == true ? new[] { loco1.Selected, loco2.Selected } : new[] { loco1.Selected }, list);
            strip.Show(built, Lib);
        }

        void Save()
        {
            if (built == null || built.Units.Count == 0) { Dialog.Show(Main, "Empty", "Add a loco and at least one coach group."); return; }
            if (loco1.Selected == null || (dbl.IsChecked == true && loco2.Selected == null)) { Dialog.Show(Main, "Choose the loco(s)", dbl.IsChecked == true ? "Pick both locos for double heading." : "Pick the loco."); return; }
            if (!names.Valid) { Dialog.Show(Main, "Name missing", "Type a display name."); return; }
            Consist c = built.Clone();
            c.Name = names.DisplayText;
            string path = Main.FreePath(names.FileText, null);
            c.CfgName = Path.GetFileNameWithoutExtension(path);
            c.Save(path, Lib);
            Main.ReloadConsists();
            Main.ShowSaved(new List<Consist> { c }, null);
        }
    }
}

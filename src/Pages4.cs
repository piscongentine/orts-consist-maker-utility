// ORTS Consist Maker Utility - Bulk replacer: side-by-side before / after workspace with 7 modes over many consists.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ConsistMaker
{
    public class ReplacerPage : Page
    {
        static readonly string[] Modes =
        {
            "1 · Replace a loco model",
            "2 · Replace a coach / wagon model",
            "3 · Replace a whole coach class (e.g. every 3A)",
            "4 · Switch coach family (ICF ⇄ LHB)",
            "5 · Repair missing units",
            "6 · Reverse the rake (locos stay in front)",
            "7 · Insert or remove units",
        };
        readonly SearchBox search = new SearchBox("Search consists…");
        readonly StackPanel list = new StackPanel();
        readonly Dictionary<Consist, CheckBox> checks = new Dictionary<Consist, CheckBox>();
        readonly ComboBox mode = new ComboBox();
        readonly StackPanel pars = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
        readonly StockPicker from = new StockPicker("Replace this model…"), to = new StockPicker("…with this model");
        readonly ComboBox cls = new ComboBox();
        readonly RadioButton famL = Theme.Seg("LHB", "rpfam", true), famI = Theme.Seg("ICF", "rpfam", false), famA = Theme.Seg("Any", "rpfam", false);
        readonly StockPicker loco = new StockPicker("Loco for missing locos…");
        readonly ComboBox insAct = new ComboBox();
        readonly TextBox count = new TextBox { Text = "1", Width = 60, HorizontalAlignment = HorizontalAlignment.Left };
        readonly RadioButton outOver = Theme.Seg("Overwrite (backup kept)", "rpout", true), outCopy = Theme.Seg("Save as copies", "rpout", false);
        readonly TextBox suffix = new TextBox { Text = " (new)", Width = 140 };
        readonly ConsistStrip before = new ConsistStrip(), after = new ConsistStrip();
        readonly TextBlock beforeT = new TextBlock(), afterT = new TextBlock(), summary = new TextBlock { Foreground = Theme.B("#8FB3C7"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
        readonly TextBlock countSel = new TextBlock { Foreground = Theme.B("#8FB3C7"), FontSize = 12, Margin = new Thickness(0, 6, 0, 6) };
        Consist focus;

        public ReplacerPage()
        {
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition());
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
            ColumnDefinitions.Add(new ColumnDefinition());
            StackPanel top = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            top.Children.Add(Theme.Title("Bulk replacer"));
            top.Children.Add(Theme.Muted("Tick consists, choose a mode, and compare Before / After side by side before applying. Works on many consists at once; originals are backed up or kept as they are."));
            SetColumnSpan(top, 2); Children.Add(top);

            Grid lg = new Grid();
            lg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            lg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            lg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            lg.RowDefinitions.Add(new RowDefinition());
            lg.Children.Add(search);
            StackPanel sel = Theme.Row(Theme.Btn("All shown", delegate { SetAll(true); }), Theme.Btn("None", delegate { SetAll(false); }), Theme.Btn("Only affected", delegate { OnlyAffected(); }));
            sel.Margin = new Thickness(0, 8, 0, 0);
            Grid.SetRow(sel, 1); lg.Children.Add(sel);
            Grid.SetRow(countSel, 2); lg.Children.Add(countSel);
            ScrollViewer lsv = new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Grid.SetRow(lsv, 3); lg.Children.Add(lsv);
            Border lc = Theme.Card(lg);
            Grid.SetRow(lc, 1); Children.Add(lc);
            search.Changed += delegate { FillList(); };

            StackPanel right = new StackPanel { Margin = new Thickness(14, 0, 0, 0) };
            StackPanel mc = new StackPanel();
            mc.Children.Add(Theme.H("Mode"));
            foreach (string m in Modes) mode.Items.Add(m);
            mode.SelectedIndex = 0;
            mode.Margin = new Thickness(0, 6, 0, 0);
            mc.Children.Add(mode);
            mc.Children.Add(pars);
            StackPanel outp = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            outp.Children.Add(Theme.H("Result"));
            StackPanel orow = Theme.Row(outOver, outCopy, new TextBlock { Text = "  suffix", VerticalAlignment = VerticalAlignment.Center, Foreground = Theme.B("#8FB3C7") }, suffix);
            orow.Margin = new Thickness(0, 6, 0, 0);
            outp.Children.Add(orow);
            mc.Children.Add(outp);
            Button apply = Theme.Btn("Apply to ticked consists", delegate { Apply(); }, "Primary");
            apply.Margin = new Thickness(0, 12, 0, 0); apply.HorizontalAlignment = HorizontalAlignment.Left; apply.Padding = new Thickness(18, 9, 18, 9);
            mc.Children.Add(apply);
            mc.Children.Add(summary);
            right.Children.Add(Theme.Card(mc));

            beforeT.Margin = afterT.Margin = new Thickness(0, 12, 0, 4);
            beforeT.FontWeight = afterT.FontWeight = FontWeights.SemiBold;
            right.Children.Add(beforeT); right.Children.Add(before);
            right.Children.Add(afterT); right.Children.Add(after);
            after.Editable = false;
            ScrollViewer rsv = new ScrollViewer { Content = right, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Grid.SetRow(rsv, 1); Grid.SetColumn(rsv, 1); Children.Add(rsv);

            foreach (string c in Cat.Passenger) cls.Items.Add(c);
            cls.Items.Add(Cat.FREIGHT);
            cls.SelectedIndex = 2;
            foreach (string a in new[] { "Insert at the front (after the locos)", "Insert at the end", "Insert as second loco (double heading)", "Remove every unit of a model" }) insAct.Items.Add(a);
            insAct.SelectedIndex = 1;
            mode.SelectionChanged += delegate { BuildParams(); Preview(); };
            from.SelectedChanged += delegate { Preview(); };
            to.SelectedChanged += delegate { Preview(); };
            loco.SelectedChanged += delegate { Preview(); };
            cls.SelectionChanged += delegate { Preview(); };
            insAct.SelectionChanged += delegate { BuildParams(); Preview(); };
            count.TextChanged += delegate { Preview(); };
            foreach (RadioButton r in new[] { famL, famI, famA }) r.Checked += delegate { Preview(); };
            BuildParams();
        }

        public override void OnShow() { if (checks.Count == 0 || checks.Count != Main.Consists.Count) OnData(); }

        public override void OnData()
        {
            if (Lib == null || Main == null) return;
            from.SetSource(Lib.All); to.SetSource(Lib.All); loco.SetSource(Lib.Locos);
            checks.Clear();
            foreach (Consist c in Main.Consists.OrderBy(c => c.Title))
            {
                CheckBox cb = new CheckBox { Content = c.Title + "   (" + c.Units.Count + ")", Margin = new Thickness(0, 2, 0, 2), Tag = c };
                cb.Checked += delegate { Preview(); }; cb.Unchecked += delegate { Preview(); };
                cb.MouseEnter += delegate { if (focus != c) { focus = c; Preview(); } };
                checks[c] = cb;
            }
            FillList();
            BuildParams();
        }

        /// <summary>Test aid: mode 4 (switch family) on every consist, first one focused.</summary>
        /// <summary>Test aid: every mode twice, then a data refresh (each rebuilds the options).</summary>
        public void TestAllModes()
        {
            for (int round = 0; round < 2; round++) for (int m = 0; m < mode.Items.Count; m++) mode.SelectedIndex = m;
            OnData();
        }

        public void TestSetup()
        {
            mode.SelectedIndex = 3; famL.IsChecked = true;
            SetAll(true);
            focus = checks.Keys.FirstOrDefault(c => c.Units.Count > 8 && c.Units.Any(u => { Stock s = Lib.Resolve(u); return s != null && s.Family == "ICF"; }));
            Preview();
        }

        void FillList()
        {
            list.Children.Clear();
            string q = search.Text.ToLowerInvariant();
            foreach (KeyValuePair<Consist, CheckBox> kv in checks)
                if (SearchBox.Match((kv.Key.Title + " " + kv.Key.FileName).ToLowerInvariant(), q)) list.Children.Add(kv.Value);
            UpdateCount();
        }

        void SetAll(bool on) { foreach (UIElement e in list.Children) ((CheckBox)e).IsChecked = on; Preview(); }

        void OnlyAffected()
        {
            foreach (KeyValuePair<Consist, CheckBox> kv in checks) { int n; Transform(kv.Key, out n); kv.Value.IsChecked = n > 0; }
            Preview();
        }

        List<Consist> Ticked() { return checks.Where(k => k.Value.IsChecked == true).Select(k => k.Key).ToList(); }
        void UpdateCount() { countSel.Text = Ticked().Count + " of " + checks.Count + " consists ticked  ·  hover a name to preview it"; }

        bool Ready { get { return Main != null && Lib != null; } }

        void BuildParams()
        {
            if (!Ready) return;
            pars.Children.Clear();
            int m = mode.SelectedIndex;
            Func<string, UIElement, UIElement> field = (l, c) => { StackPanel f = Theme.Field(l, c); f.Margin = new Thickness(0, 0, 0, 8); return f; };
            switch (m)
            {
                case 0:
                    { from.SetSource(Lib.Locos); to.SetSource(Lib.Locos); }
                    pars.Children.Add(field("Replace this loco", from)); pars.Children.Add(field("with", to)); break;
                case 1:
                    { from.SetSource(Lib.Coaches); to.SetSource(Lib.Coaches); }
                    pars.Children.Add(field("Replace this coach / wagon", from)); pars.Children.Add(field("with", to)); break;
                case 2:
                    to.SetSource(Lib.Coaches);
                    pars.Children.Add(field("Every coach of class", cls)); pars.Children.Add(field("becomes", to)); break;
                case 3:
                    pars.Children.Add(field("Make every coach", Theme.Row(famL, famI)));
                    pars.Children.Add(Theme.Muted("Each coach becomes the same class in the other family (3A stays 3A, SL stays SL…).", 11.5)); break;
                case 4:
                    pars.Children.Add(field("Coach family for replacements", Theme.Row(famL, famI, famA)));
                    pars.Children.Add(field("Loco for missing locos", loco)); break;
                case 5:
                    pars.Children.Add(Theme.Muted("Turns the rake end for end: coaches in reverse order and flipped, locos kept at the front.", 11.5)); break;
                case 6:
                    to.SetSource(insAct.SelectedIndex == 2 ? Lib.Locos : Lib.All);
                    pars.Children.Add(field("Action", insAct));
                    pars.Children.Add(field(insAct.SelectedIndex == 3 ? "Model to remove" : "Unit to insert", to));
                    if (insAct.SelectedIndex < 2) pars.Children.Add(field("How many", count));
                    break;
            }
        }

        string Fam { get { return famL.IsChecked == true ? "LHB" : (famI.IsChecked == true ? "ICF" : ""); } }

        static bool Same(ConsistUnit u, Stock s) { return s != null && string.Equals(u.File, s.File, StringComparison.OrdinalIgnoreCase) && string.Equals(u.Folder, s.Folder, StringComparison.OrdinalIgnoreCase); }
        static void Put(ConsistUnit u, Stock s) { u.File = s.File; u.Folder = s.Folder; u.IsEngine = s.IsEngine; }

        /// <summary>The consist after the current mode; <paramref name="changed"/> = units changed (0 = not affected).</summary>
        Consist Transform(Consist c, out int changed)
        {
            Consist r = c.Clone();
            changed = 0;
            if (Lib == null) return r;
            switch (mode.SelectedIndex)
            {
                case 0:
                case 1:
                    if (from.Selected == null || to.Selected == null) break;
                    foreach (ConsistUnit u in r.Units) if (Same(u, from.Selected)) { Put(u, to.Selected); changed++; }
                    break;
                case 2:
                    if (to.Selected == null || cls.SelectedItem == null) break;
                    string want = (string)cls.SelectedItem;
                    foreach (ConsistUnit u in r.Units)
                    {
                        if (u.IsEngine) continue;
                        Stock s = Lib.Resolve(u);
                        string cat = s != null ? s.Category : Classifier.Category(u.File ?? "", u.Folder ?? "", "", false, "");
                        if (cat == want && !Same(u, to.Selected)) { Put(u, to.Selected); changed++; }
                    }
                    break;
                case 3:
                {
                    string fam = famL.IsChecked == true ? "LHB" : "ICF";
                    List<string> cats = new List<string>();
                    foreach (ConsistUnit u in r.Units) { Stock s = Lib.Resolve(u); if (s != null && s.Kind == StockKind.Coach && !u.IsEngine) cats.Add(s.Category); }
                    Dictionary<string, Stock> pick = Lib.PickModels(fam, cats.Distinct(), null);
                    foreach (ConsistUnit u in r.Units)
                    {
                        Stock s = Lib.Resolve(u); Stock p;
                        if (s == null || u.IsEngine || s.Kind != StockKind.Coach || s.Family == fam) continue;
                        if (pick.TryGetValue(s.Category, out p) && p != null) { Put(u, p); changed++; }
                    }
                    break;
                }
                case 4:
                    foreach (BrokenConsist b in Repair.Scan(Lib, new[] { r }))
                    {
                        Repair.Plan(Lib, b, loco.Selected, Fam);
                        foreach (BrokenUnit m in b.Missing) if (m.Replacement != null) { Put(r.Units[m.Index], m.Replacement); changed++; }
                    }
                    break;
                case 5:
                {
                    List<ConsistUnit> locos = r.Units.TakeWhile(u => u.IsEngine).ToList();
                    List<ConsistUnit> rest = r.Units.Skip(locos.Count).ToList();
                    if (rest.Count < 2) break;
                    rest.Reverse();
                    foreach (ConsistUnit u in rest) u.Flip = !u.Flip;
                    r.Units = locos.Concat(rest).ToList();
                    changed = rest.Count;
                    break;
                }
                case 6:
                {
                    if (to.Selected == null) break;
                    int n; if (!int.TryParse(count.Text.Trim(), out n) || n < 1) n = 1; n = Math.Min(n, 30);
                    ConsistUnit nu = new ConsistUnit { File = to.Selected.File, Folder = to.Selected.Folder, IsEngine = to.Selected.IsEngine };
                    int lead = r.Units.TakeWhile(u => u.IsEngine).Count();
                    switch (insAct.SelectedIndex)
                    {
                        case 0: for (int k = 0; k < n; k++) r.Units.Insert(lead, nu.Clone()); changed = n; break;
                        case 1: for (int k = 0; k < n; k++) r.Units.Add(nu.Clone()); changed = n; break;
                        case 2: if (lead >= 1 && lead < 2) { r.Units.Insert(1, nu.Clone()); changed = 1; } break;
                        case 3: changed = r.Units.RemoveAll(u => Same(u, to.Selected)); break;
                    }
                    break;
                }
            }
            return r;
        }

        void Preview()
        {
            if (!Ready) return;
            UpdateCount();
            List<Consist> t = Ticked();
            int affected = 0, units = 0;
            foreach (Consist c in t) { int n; Transform(c, out n); if (n > 0) { affected++; units += n; } }
            Consist f = focus ?? t.FirstOrDefault();
            if (f != null)
            {
                int n;
                Consist a = Transform(f, out n);
                beforeT.Text = "BEFORE  ·  " + f.Title;
                afterT.Text = "AFTER  ·  " + (n > 0 ? n + " unit" + (n == 1 ? "" : "s") + " changed" : "no change for this consist");
                afterT.Foreground = n > 0 ? Theme.B("#19D39A") : Theme.B("#8FB3C7");
                before.Show(f, Lib); after.Show(a, Lib);
            }
            else { beforeT.Text = "BEFORE"; afterT.Text = "AFTER"; before.Show(null, Lib); after.Show(null, Lib); }
            summary.Text = t.Count == 0 ? "Tick the consists to work on (or use Only affected)." : affected + " of " + t.Count + " ticked consists will change  ·  " + units + " units in total.";
        }

        void Apply()
        {
            List<Consist> t = Ticked();
            List<Tuple<Consist, Consist>> work = new List<Tuple<Consist, Consist>>();
            foreach (Consist c in t) { int n; Consist a = Transform(c, out n); if (n > 0) work.Add(Tuple.Create(c, a)); }
            if (work.Count == 0) { Dialog.Show(Main, "Nothing to change", "None of the ticked consists is affected by this mode."); return; }
            bool copy = outCopy.IsChecked == true;
            if (!Dialog.Show(Main, "Apply to " + work.Count + " consists?", Modes[mode.SelectedIndex] + "\r\n\r\n" + (copy ? "New files are saved next to the originals with the suffix \"" + suffix.Text + "\"." : "The consists are overwritten; originals go to:\r\n" + Settings.BackupDir), "Apply", "Cancel")) return;
            List<Consist> saved = new List<Consist>();
            HashSet<string> reserved = new HashSet<string>();
            foreach (Tuple<Consist, Consist> w in work)
            {
                Consist a = w.Item2;
                if (copy)
                {
                    a.Name = w.Item1.Title + suffix.Text;
                    a.CfgName = a.Name;
                    a.Path = Main.FreePath(Path.GetFileNameWithoutExtension(w.Item1.Path) + suffix.Text, reserved);
                }
                else EditorPage.Backup(w.Item1.Path);
                a.Save(a.Path, Lib);
                saved.Add(a);
            }
            Main.ReloadConsists();
            OnData();
            Main.ShowSaved(saved, null);
        }
    }
}

// ORTS Consist Maker Utility - Activity statics page: view, edit, create and repair the static consists of activities.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace ConsistMaker
{
    public class StaticsPage : Page
    {
        readonly SearchBox search = new SearchBox("Search activities and routes…");
        readonly CheckBox onlyBroken = new CheckBox { Content = "Only activities with missing stock", Margin = new Thickness(0, 8, 0, 8) };
        readonly ListBox acts = new ListBox();
        readonly ListBox statics = new ListBox { Height = 150 };
        readonly ConsistStrip strip = new ConsistStrip();
        readonly TextBlock title = new TextBlock { FontSize = 20, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly TextBlock sub = new TextBlock { Foreground = Theme.B("#8FB3C7"), FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly TextBlock summary = new TextBlock { Foreground = Theme.B("#8FB3C7"), FontSize = 12, Margin = new Thickness(0, 0, 0, 6) };
        readonly RadioButton fLhb = Theme.Seg("LHB", "stfam", false), fIcf = Theme.Seg("ICF", "stfam", true), fAny = Theme.Seg("Any", "stfam", false);
        readonly CheckBox dropMissing = new CheckBox { Content = "Remove units that have no match (instead of leaving them)", IsChecked = true, Margin = new Thickness(0, 8, 0, 0) };
        readonly StockPicker loco = new StockPicker("Loco for missing locos…");
        Button saveBtn, revertBtn;
        List<ActFile> all = new List<ActFile>();
        ActFile act;
        ActStatic cur;
        bool loading, pendingOpen;

        public StaticsPage()
        {
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition());
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(340) });
            ColumnDefinitions.Add(new ColumnDefinition());
            StackPanel top = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            top.Children.Add(Theme.Title("Activity statics"));
            top.Children.Add(Theme.Muted("Static (parked) consists inside activities. Edit them like a consist (right-click a unit), add new ones at a platform or siding, and repair missing stock in one go. Activities are backed up before every save."));
            SetColumnSpan(top, 2); Children.Add(top);

            // left: activities
            Grid lg = new Grid();
            lg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            lg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            lg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            lg.RowDefinitions.Add(new RowDefinition());
            lg.Children.Add(search);
            Grid.SetRow(onlyBroken, 1); lg.Children.Add(onlyBroken);
            Grid.SetRow(summary, 2); lg.Children.Add(summary);
            Grid.SetRow(acts, 3); lg.Children.Add(acts);
            Border lc = Theme.Card(lg);
            Grid.SetRow(lc, 1); Children.Add(lc);
            search.Changed += delegate { FillActs(); };
            onlyBroken.Checked += delegate { FillActs(); };
            onlyBroken.Unchecked += delegate { FillActs(); };
            acts.SelectionChanged += delegate { if (loading) return; ListBoxItem li = acts.SelectedItem as ListBoxItem; PickAct(li == null ? null : li.Tag as ActFile); };

            // right: one activity
            StackPanel right = new StackPanel { Margin = new Thickness(14, 0, 0, 0) };
            right.Children.Add(title); right.Children.Add(sub);
            saveBtn = Theme.Btn("Save activity", delegate { Save(); }, "Primary");
            revertBtn = Theme.Btn("Revert", delegate { if (act != null) PickAct(ActFile.Load(act.Path), true); });
            StackPanel bar = Theme.Row(saveBtn, revertBtn, Theme.Btn("Open folder", delegate { if (act != null) Process.Start("explorer.exe", "/select,\"" + act.Path + "\""); }));
            bar.Margin = new Thickness(0, 10, 0, 10);
            right.Children.Add(bar);

            Grid two = new Grid();
            two.ColumnDefinitions.Add(new ColumnDefinition());
            two.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
            StackPanel sl = new StackPanel();
            sl.Children.Add(Theme.H("Statics in this activity"));
            statics.Margin = new Thickness(0, 6, 0, 8);
            sl.Children.Add(statics);
            WrapPanel sbtn = new WrapPanel();
            foreach (Button bt in new[] { Theme.Btn("+  New static…", delegate { NewStatic(); }), Theme.Btn("Fill from consist…", delegate { LoadFromConsist(); }), Theme.Btn("Delete static", delegate { DeleteStatic(); }, "Danger") })
            { bt.Margin = new Thickness(0, 0, 8, 6); sbtn.Children.Add(bt); }
            sl.Children.Add(sbtn);
            two.Children.Add(Theme.Card(sl));
            statics.SelectionChanged += delegate { if (!loading) PickStatic(statics.SelectedIndex >= 0 && act != null ? Visible()[statics.SelectedIndex] : null); };

            StackPanel rp = new StackPanel();
            rp.Children.Add(Theme.H("Repair missing stock"));
            rp.Children.Add(Theme.Muted("Missing coaches → same class from the chosen family; missing freight → a freight wagon you have; missing locos → the loco below.", 11.5));
            StackPanel fam = Theme.Row(fLhb, fIcf, fAny); fam.Margin = new Thickness(0, 8, 0, 8);
            rp.Children.Add(fam);
            rp.Children.Add(loco);
            rp.Children.Add(dropMissing);
            StackPanel rb = Theme.Row(Theme.Btn("Repair this activity", delegate { RepairActs(act == null ? new List<ActFile>() : new List<ActFile> { act }); }, "Good"),
                                      Theme.Btn("Repair ALL", delegate { RepairActs(all.Where(a => a.MissingTotal > 0).ToList()); }));
            rb.Margin = new Thickness(0, 10, 0, 0);
            rp.Children.Add(rb);
            Border rc = Theme.Card(rp);
            rc.Margin = new Thickness(12, 0, 0, 0);
            Grid.SetColumn(rc, 1); two.Children.Add(rc);
            right.Children.Add(two);

            strip.Margin = new Thickness(0, 12, 0, 0);
            strip.Editable = true;
            strip.Edited += delegate { if (cur != null) { cur.Dirty = true; cur.Check(Lib); RefreshStatics(); UpdateButtons(); } };
            right.Children.Add(strip);
            right.Children.Add(Theme.Muted("Statics are stored rear-first in the activity: unit 1 is the far end. Right-click a unit to replace, delete or add coaches / locos before or after it; drag to reorder; Ctrl+Z to undo.", 11.5));
            ScrollViewer rsv = new ScrollViewer { Content = right, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            Grid.SetRow(rsv, 1); Grid.SetColumn(rsv, 1); Children.Add(rsv);
            UpdateButtons();
        }

        public override void OnShow() { if (all.Count == 0) Load(); }

        /// <summary>Test aid: opens the first activity that has missing stock.</summary>
        public void OpenFirstBroken()
        {
            ActFile a = all.FirstOrDefault(x => x.MissingTotal > 0);
            if (a == null) { pendingOpen = true; return; }
            pendingOpen = false;
            onlyBroken.IsChecked = true;
            foreach (ListBoxItem it in acts.Items) if (it.Tag == a) acts.SelectedItem = it;
        }
        public override void OnData() { all.Clear(); if (IsVisible) Load(); }

        void Load()
        {
            if (Lib == null || string.IsNullOrEmpty(Lib.TrainsFolder)) return;
            loco.SetSource(Lib.Locos);
            if (loco.Selected == null) { Stock l; Lib.ByKey.TryGetValue(Main.Settings.LastLoco ?? "", out l); loco.Selected = l ?? Lib.Locos.FirstOrDefault(s => !s.IsAI); }
            summary.Text = "Reading activities…";
            string trains = Lib.TrainsFolder; Library lib = Lib;
            Task.Factory.StartNew(() => ActivityScan.All(trains, lib)).ContinueWith(t =>
            {
                all = t.Exception == null ? t.Result : new List<ActFile>();
                FillActs();
                if (pendingOpen) OpenFirstBroken();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        void FillActs()
        {
            loading = true;
            acts.Items.Clear();
            string q = search.Text.ToLowerInvariant();
            foreach (ActFile a in all)
            {
                if (onlyBroken.IsChecked == true && a.MissingTotal == 0) continue;
                if (!SearchBox.Match((a.Title + " " + a.RouteName + " " + Path.GetFileName(a.Path)).ToLowerInvariant(), q)) continue;
                StackPanel p = new StackPanel();
                p.Children.Add(new TextBlock { Text = a.Title, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis });
                p.Children.Add(new TextBlock { Text = a.RouteName + "  ·  " + a.Statics.Count + " static" + (a.Statics.Count == 1 ? "" : "s") + (a.MissingTotal > 0 ? "  ·  " + a.MissingTotal + " missing" : "") + (a.Error != null ? "  ·  cannot read" : ""), FontSize = 11, Foreground = a.MissingTotal > 0 || a.Error != null ? Theme.B("#FFB547") : Theme.B("#8FB3C7") });
                ListBoxItem it = new ListBoxItem { Content = p, Tag = a };
                acts.Items.Add(it);
                if (a == act) acts.SelectedItem = it;
            }
            int broken = all.Count(a => a.MissingTotal > 0);
            summary.Text = all.Count + " activities  ·  " + all.Sum(a => a.Statics.Count) + " statics  ·  " + broken + " with missing stock (" + all.Sum(a => a.MissingTotal) + " units)";
            loading = false;
        }

        List<ActStatic> Visible() { return act == null ? new List<ActStatic>() : act.Statics.Where(s => !s.Deleted).ToList(); }

        bool ConfirmLeave()
        {
            if (act == null || !act.Dirty) return true;
            return Dialog.Show(Main, "Discard changes?", "The statics of \"" + act.Title + "\" have unsaved changes.", "Discard", "Keep editing", true);
        }

        void PickAct(ActFile a, bool force = false)
        {
            if (a == act && !force) return;
            if (!force && !ConfirmLeave()) { loading = true; foreach (ListBoxItem it in acts.Items) if (it.Tag == act) acts.SelectedItem = it; loading = false; return; }
            if (force && a != null)
            {
                foreach (ActStatic s in a.Statics) s.Check(Lib);
                int i = all.FindIndex(x => x.Path == a.Path); if (i >= 0) all[i] = a;
            }
            act = a; cur = null;
            title.Text = a == null ? "" : a.Title;
            sub.Text = a == null ? "" : a.RouteName + "  ·  " + Path.GetFileName(a.Path) + (a.Error != null ? "  ·  " + a.Error : "");
            RefreshStatics();
            if (Visible().Count > 0) statics.SelectedIndex = 0; else PickStatic(null);
            if (force) FillActs();
            UpdateButtons();
        }

        void RefreshStatics()
        {
            loading = true;
            int keep = statics.SelectedIndex;
            statics.Items.Clear();
            foreach (ActStatic s in Visible())
            {
                StackPanel p = new StackPanel();
                p.Children.Add(new TextBlock { Text = s.Title + (s.Dirty ? "   •  edited" : ""), FontSize = 13, Foreground = s.Missing > 0 ? Theme.B("#FFB547") : Brushes.White });
                p.Children.Add(new TextBlock { Text = s.PosText, FontSize = 11, Foreground = Theme.B("#8FB3C7") });
                statics.Items.Add(new ListBoxItem { Content = p });
            }
            if (cur != null) statics.SelectedIndex = Visible().IndexOf(cur);
            else if (keep >= 0 && keep < statics.Items.Count) statics.SelectedIndex = keep;
            loading = false;
        }

        void PickStatic(ActStatic s)
        {
            cur = s;
            strip.SelectedIndex = -1;
            strip.Show(s == null ? null : s.Consist, Lib);
        }

        void UpdateButtons()
        {
            bool d = act != null && act.Dirty;
            saveBtn.IsEnabled = d; revertBtn.IsEnabled = d;
        }

        void Save()
        {
            if (act == null || !act.Dirty) return;
            try
            {
                string bak = act.Save(Settings.BackupDir);
                foreach (ActStatic s in act.Statics) s.Check(Lib);
                cur = null;
                RefreshStatics();
                if (statics.Items.Count > 0) statics.SelectedIndex = 0; else PickStatic(null);
                FillActs();
                UpdateButtons();
                Main.SetStatus("Saved " + Path.GetFileName(act.Path) + (bak != null ? "  ·  backup: " + bak : ""));
            }
            catch (Exception ex) { Dialog.Show(Main, "Could not save", ex.Message); }
        }

        void DeleteStatic()
        {
            if (cur == null) { Dialog.Show(Main, "Select a static", "Pick the static to delete in the list first."); return; }
            if (!Dialog.Show(Main, "Delete static #" + cur.Id + "?", "It is removed from the activity when you press Save activity (a backup is kept).", "Delete", "Cancel", true)) return;
            if (cur.Block == null) act.Statics.Remove(cur); else cur.Deleted = true;
            cur = null;
            RefreshStatics();
            if (statics.Items.Count > 0) statics.SelectedIndex = 0; else PickStatic(null);
            UpdateButtons();
        }

        void LoadFromConsist()
        {
            if (cur == null) { Dialog.Show(Main, "Select a static", "Pick (or create) the static to fill first."); return; }
            Consist c = ConsistChooser.Pick(Main, Main.Consists, "Take the units of which consist?");
            if (c == null) return;
            cur.Consist.Units = c.Units.Select(u => u.Clone()).ToList();
            cur.Dirty = true; cur.Check(Lib);
            strip.Show(cur.Consist, Lib);
            RefreshStatics(); UpdateButtons();
        }

        void NewStatic()
        {
            if (act == null) { Dialog.Show(Main, "Choose an activity", "Pick the activity on the left first."); return; }
            if (act.Error != null) { Dialog.Show(Main, "Cannot edit", act.Error); return; }
            NewStaticDialog d = new NewStaticDialog(Main, act, cur);
            if (d.ShowDialog() != true) return;
            ActStatic s = act.AddNew();
            s.TX = d.Pos.TX; s.TZ = d.Pos.TZ;
            s.X = d.Pos.X.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            s.Z = d.Pos.Z.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
            s.Direction = d.Forward ? 1 : 0;
            s.Where = d.Where;
            if (d.Source != null) s.Consist.Units = d.Source.Units.Select(u => u.Clone()).ToList();
            s.Check(Lib);
            cur = s;
            RefreshStatics();
            strip.Show(s.Consist, Lib);
            UpdateButtons();
            if (s.Consist.Units.Count == 0) Main.SetStatus("New static #" + s.Id + " is empty: right-click the empty strip to add coaches or a loco, or use Load units from a consist.");
        }

        string Family { get { return fLhb.IsChecked == true ? "LHB" : (fIcf.IsChecked == true ? "ICF" : ""); } }

        void RepairActs(List<ActFile> list)
        {
            list = list.Where(a => a != null && a.Error == null && a.MissingTotal > 0).ToList();
            if (list.Count == 0) { Dialog.Show(Main, "Nothing to repair", "No missing stock in " + (act == null ? "these activities" : "this activity") + "."); return; }
            if (list.Count > 1 && act != null && act.Dirty && list.Contains(act)) { Dialog.Show(Main, "Save first", "Save or revert the open activity before repairing all."); return; }
            int units = list.Sum(a => a.MissingTotal);
            if (!Dialog.Show(Main, "Repair " + units + " missing units in " + list.Count + " activit" + (list.Count == 1 ? "y" : "ies") + "?",
                "Coaches → " + (Family == "" ? "any family" : Family) + " coaches of the same class\r\nFreight → freight wagons you have\r\nLocos → " + (loco.Selected != null ? loco.Selected.File : "(none)") + "\r\n" + (dropMissing.IsChecked == true ? "Units with no match are removed.\r\n" : "") + "\r\nEvery activity is backed up first to:\r\n" + Path.Combine(Settings.BackupDir, "Activities"), "Repair", "Cancel")) return;
            int fixedU, removed, files;
            List<string> errors = StaticRepair.Run(Lib, list, loco.Selected, Family, dropMissing.IsChecked == true, Settings.BackupDir, out fixedU, out removed, out files);
            if (act != null) PickAct(act, true);
            FillActs();
            Dialog.Show(Main, "Statics repaired", fixedU + " units replaced, " + removed + " removed, in " + files + " activit" + (files == 1 ? "y" : "ies") + "." + (errors.Count > 0 ? "\r\n\r\nProblems:\r\n" + string.Join("\r\n", errors) : "") + "\r\n\r\nBackups: " + Path.Combine(Settings.BackupDir, "Activities"));
        }
    }

    /// <summary>Choose where a new static goes: a platform or siding of the route, or next to an existing static.</summary>
    public class NewStaticDialog : Window
    {
        public WorldPos Pos;
        public bool Forward = true;
        public string Where;
        public Consist Source;
        readonly ComboBox place = new ComboBox { IsEditable = false };
        readonly ComboBox src;
        readonly RadioButton fwd = Theme.Seg("Forward", "nsdir", true), rev = Theme.Seg("Reversed", "nsdir", false);
        readonly List<object[]> spots = new List<object[]>();   // label, WorldPos

        public NewStaticDialog(MainWindow owner, ActFile act, ActStatic near)
        {
            Owner = owner; Title = "New static consist";
            Width = 640; SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = Theme.B("#0B1622"); Foreground = Brushes.White; ShowInTaskbar = false; ResizeMode = ResizeMode.NoResize;
            SourceInitialized += delegate { Theme.DarkTitle(this); };
            StackPanel p = new StackPanel { Margin = new Thickness(18) };
            p.Children.Add(Theme.H("Where"));
            RouteDb db = RouteDb.Load(act.Route);
            if (near != null)
            {
                WorldPos w = new WorldPos { TX = near.TX, TZ = near.TZ, X = Num(near.X), Z = Num(near.Z) };
                spots.Add(new object[] { "Same place as static #" + near.Id + " (then edit the position if needed)", w });
            }
            foreach (Platform pl in db.AllPlatforms().OrderBy(x => x.Station).ThenBy(x => x.Name))
            {
                WorldPos? w = db.StartPos(pl); if (w == null) continue;
                spots.Add(new object[] { "Platform  ·  " + pl.Station + "  ·  " + pl.Name + "  ·  " + pl.Length.ToString("0") + " m", w.Value });
            }
            foreach (Platform sd in db.AllSidings().OrderBy(x => x.Name))
            {
                WorldPos? w = db.StartPos(sd); if (w == null) continue;
                spots.Add(new object[] { "Siding  ·  " + sd.Name + "  ·  " + sd.Length.ToString("0") + " m", w.Value });
            }
            foreach (object[] s in spots) place.Items.Add(s[0]);
            if (place.Items.Count > 0) place.SelectedIndex = 0;
            place.MaxDropDownHeight = 420;
            p.Children.Add(place);
            p.Children.Add(Theme.Muted(db.Error != null ? "Route track data could not be read: " + db.Error : spots.Count + " places found (platforms and sidings of " + db.Name + "). The static starts at the beginning of the platform / siding.", 11.5));
            p.Children.Add(new Border { Height = 10 });
            p.Children.Add(Theme.H("Direction"));
            p.Children.Add(Theme.Row(fwd, rev));
            p.Children.Add(Theme.Muted("If it extends off the platform the wrong way in the game, open it again and choose the other direction.", 11.5));
            p.Children.Add(new Border { Height = 10 });
            p.Children.Add(Theme.H("Units"));
            src = new ComboBox { IsEditable = true, IsTextSearchEnabled = true, MaxDropDownHeight = 420 };
            src.Items.Add("(empty - fill it later)");
            foreach (Consist c in owner.Consists.OrderBy(c => c.Title)) src.Items.Add(new ComboBoxItem { Content = c.Title + "   (" + c.Units.Count + " units)", Tag = c });
            src.SelectedIndex = 0;
            p.Children.Add(src);
            Button ok = Theme.Btn("Create static", delegate { Accept(); }, "Primary");
            Button cancel = Theme.Btn("Cancel", delegate { DialogResult = false; });
            StackPanel b = Theme.Row(ok, cancel); b.HorizontalAlignment = HorizontalAlignment.Right; b.Margin = new Thickness(0, 16, 0, 0);
            p.Children.Add(b);
            Content = p;
        }

        static double Num(string s) { double v; double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v); return v; }

        void Accept()
        {
            if (place.SelectedIndex < 0) { Dialog.Show(this, "Where?", "This route has no platforms or sidings in its track database; place the static next to an existing one instead."); return; }
            object[] s = spots[place.SelectedIndex];
            Pos = (WorldPos)s[1]; Where = ((string)s[0]).Split(new[] { "  ·  " }, StringSplitOptions.None).Skip(1).FirstOrDefault();
            Forward = fwd.IsChecked == true;
            ComboBoxItem ci = src.SelectedItem as ComboBoxItem;
            Source = ci != null ? ci.Tag as Consist : null;
            DialogResult = true;
        }
    }

    /// <summary>Searchable list of the consists in the TRAINS\CONSISTS folder.</summary>
    public static class ConsistChooser
    {
        public static Consist Pick(Window owner, List<Consist> consists, string title)
        {
            Window w = new Window { Owner = owner, Title = title, Width = 560, Height = 560, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Theme.B("#0B1622"), Foreground = Brushes.White, ShowInTaskbar = false };
            w.SourceInitialized += delegate { Theme.DarkTitle(w); };
            Grid g = new Grid { Margin = new Thickness(16) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition());
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            SearchBox sb = new SearchBox("Search consists…");
            ListBox lb = new ListBox { Margin = new Thickness(0, 8, 0, 8) };
            Consist result = null;
            Action fill = () =>
            {
                lb.Items.Clear();
                foreach (Consist c in consists.Where(c => SearchBox.Match((c.Title + " " + c.FileName).ToLowerInvariant(), sb.Text.ToLowerInvariant())).OrderBy(c => c.Title))
                {
                    StackPanel p = new StackPanel();
                    p.Children.Add(new TextBlock { Text = c.Title, FontSize = 13 });
                    p.Children.Add(new TextBlock { Text = c.FileName + ".con  ·  " + c.Units.Count + " units", FontSize = 11, Foreground = Theme.B("#8FB3C7") });
                    lb.Items.Add(new ListBoxItem { Content = p, Tag = c });
                }
                if (lb.Items.Count > 0) lb.SelectedIndex = 0;
            };
            Action accept = () => { ListBoxItem it = lb.SelectedItem as ListBoxItem; if (it == null) return; result = (Consist)it.Tag; w.DialogResult = true; };
            sb.Changed += delegate { fill(); };
            lb.MouseDoubleClick += delegate { accept(); };
            g.Children.Add(sb);
            Grid.SetRow(lb, 1); g.Children.Add(lb);
            StackPanel b = Theme.Row(Theme.Btn("Use this consist", delegate { accept(); }, "Primary"), Theme.Btn("Cancel", delegate { w.DialogResult = false; }));
            b.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetRow(b, 2); g.Children.Add(b);
            w.Content = g;
            w.Loaded += delegate { fill(); sb.Box.Focus(); };
            return w.ShowDialog() == true ? result : null;
        }
    }
}

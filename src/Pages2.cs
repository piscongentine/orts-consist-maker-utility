// ORTS Consist Maker Utility - manual (classic) editor, consist manager, About.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace ConsistMaker
{
    // ============================================================== MANUAL EDITOR
    public class EditorPage : Page
    {
        readonly RadioButton fAll = Theme.Seg("All", "ef", true), fLoco = Theme.Seg("Locos", "ef", false), fCoach = Theme.Seg("Coaches", "ef", false);
        readonly SearchBox search = new SearchBox("Search stock…");
        readonly ListBox lib = new ListBox();
        readonly ListBox units = new ListBox();
        readonly ConsistStrip strip = new ConsistStrip();
        readonly Preview3D preview = new Preview3D();
        readonly NameFields names = new NameFields();
        readonly TextBlock fileInfo = new TextBlock { Foreground = Theme.B("#8FB3C7"), FontSize = 11.5, Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap };
        Consist work = new Consist();
        bool dirty;

        public EditorPage()
        {
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition());
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
            ColumnDefinitions.Add(new ColumnDefinition());
            Grid top = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            StackPanel tt = new StackPanel();
            tt.Children.Add(Theme.Title("Create manually"));
            tt.Children.Add(Theme.Muted("Classic editor: add, remove and reorder units. Double-click stock to add it at the end; Delete removes; Alt+↑/↓ moves."));
            top.Children.Add(tt);
            StackPanel tb = Theme.Row(Theme.Btn("New", delegate { New(); }), Theme.Btn("Open in manager…", delegate { Main.Go("manager"); }));
            tb.HorizontalAlignment = HorizontalAlignment.Right; tb.VerticalAlignment = VerticalAlignment.Bottom;
            top.Children.Add(tb);
            SetColumnSpan(top, 3); Children.Add(top);

            // library
            Grid lg = new Grid();
            lg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            lg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            lg.RowDefinitions.Add(new RowDefinition());
            lg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            lg.Children.Add(Theme.H("Rolling stock"));
            StackPanel fl = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            fl.Children.Add(Theme.Row(fAll, fLoco, fCoach));
            search.Margin = new Thickness(0, 8, 0, 0);
            fl.Children.Add(search);
            Grid.SetRow(fl, 1); lg.Children.Add(fl);
            lib.ItemTemplate = StockPicker.StockTemplate();
            Grid.SetRow(lib, 2); lg.Children.Add(lib);
            StackPanel la = Theme.Row(Theme.Btn("Add after selected ▸", delegate { Add(false); }, "Primary"), Theme.Btn("Add at end", delegate { Add(true); }));
            la.Margin = new Thickness(0, 8, 0, 0);
            Grid.SetRow(la, 3); lg.Children.Add(la);
            Border lc = Theme.Card(lg); Grid.SetRow(lc, 1); Children.Add(lc);

            // units
            Grid ug = new Grid { Margin = new Thickness(0) };
            ug.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            ug.RowDefinitions.Add(new RowDefinition());
            ug.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            ug.Children.Add(Theme.H("Consist units (front first)"));
            Grid.SetRow(units, 1); ug.Children.Add(units);
            WrapPanel ub = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            foreach (Button b in new[] {
                Theme.Btn("▲ Up", delegate { Move(-1); }), Theme.Btn("▼ Down", delegate { Move(1); }),
                Theme.Btn("⇄ Flip", delegate { Flip(); }), Theme.Btn("⧉ Copy", delegate { Dup(); }),
                Theme.Btn("✕ Remove", delegate { Remove(); }, "Danger") }) { b.Margin = new Thickness(0, 0, 6, 6); b.Padding = new Thickness(10, 5, 10, 5); ub.Children.Add(b); }
            Grid.SetRow(ub, 2); ug.Children.Add(ub);
            Border uc = Theme.Card(ug); uc.Margin = new Thickness(12, 0, 0, 0);
            Grid.SetRow(uc, 1); Grid.SetColumn(uc, 1); Children.Add(uc);

            // preview + names
            Grid rg = new Grid { Margin = new Thickness(12, 0, 0, 0) };
            rg.RowDefinitions.Add(new RowDefinition());
            rg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rg.Children.Add(preview);
            StackPanel nm = new StackPanel();
            nm.Children.Add(fileInfo);
            nm.Children.Add(names);
            StackPanel sb = Theme.Row(Theme.Btn("Save", delegate { Save(false); }, "Primary"), Theme.Btn("Save as new copy", delegate { Save(true); }));
            nm.Children.Add(sb);
            Border nc = Theme.Card(nm); nc.Margin = new Thickness(0, 12, 0, 0);
            Grid.SetRow(nc, 1); rg.Children.Add(nc);
            Grid.SetRow(rg, 1); Grid.SetColumn(rg, 2); Children.Add(rg);

            strip.Margin = new Thickness(0, 12, 0, 0);
            Grid.SetRow(strip, 2); SetColumnSpan(strip, 3); Children.Add(strip);

            search.Changed += delegate { FilterLib(); };
            fAll.Checked += delegate { FilterLib(); }; fLoco.Checked += delegate { FilterLib(); }; fCoach.Checked += delegate { FilterLib(); };
            lib.SelectionChanged += delegate { if (lib.SelectedItem is Stock) preview.Show((Stock)lib.SelectedItem); };
            lib.MouseDoubleClick += delegate { Add(true); };
            units.SelectionChanged += delegate { int i = units.SelectedIndex; strip.Select(i); if (i >= 0 && i < work.Units.Count) preview.Show(Lib.Resolve(work.Units[i])); };
            strip.UnitClicked += i => { units.SelectedIndex = i; };
            strip.Editable = true;
            strip.Edited += delegate { dirty = true; Refresh(strip.SelectedIndex); };
            units.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Delete) { Remove(); e.Handled = true; }
                else if (Keyboard.Modifiers == ModifierKeys.Alt && e.SystemKey == Key.Up) { Move(-1); e.Handled = true; }
                else if (Keyboard.Modifiers == ModifierKeys.Alt && e.SystemKey == Key.Down) { Move(1); e.Handled = true; }
            };
            names.Display.Text = "New consist";
        }

        public override void OnData() { FilterLib(); Refresh(); }

        void FilterLib()
        {
            if (Lib == null) return;
            IEnumerable<Stock> src = fLoco.IsChecked == true ? Lib.Locos : (fCoach.IsChecked == true ? Lib.Coaches : Lib.All.AsEnumerable());
            string q = search.Text;
            lib.ItemsSource = src.Where(s => SearchBox.Match(s.Search, q)).ToList();
        }

        public void FocusStock(Stock s)
        {
            fAll.IsChecked = true;
            search.Text = s.File;
            lib.SelectedItem = s;
            lib.ScrollIntoView(s);
            preview.Show(s);
        }

        public void LoadConsist(Consist c)
        {
            work = c.Clone();
            names.Same.IsChecked = string.Equals(Names.SafeFile(c.Name), c.FileName, StringComparison.OrdinalIgnoreCase);
            names.Display.Text = c.Title;
            if (names.Same.IsChecked != true) names.FileName.Text = c.FileName;
            dirty = false;
            Refresh();
        }

        void New()
        {
            if (dirty && !Dialog.Show(Main, "Discard changes?", "The consist being edited has unsaved changes.", "Discard", "Keep editing", true)) return;
            work = new Consist(); names.Same.IsChecked = true; names.Display.Text = "New consist"; dirty = false; Refresh();
        }

        void Refresh(int select = -1)
        {
            if (Lib == null) return;
            units.ItemsSource = null;
            units.ItemsSource = work.Units.Select((u, i) => (i + 1) + ".  " + (u.IsEngine ? "🚆 " : "") + u.File + (u.Flip ? "  ⇄" : "") + (Lib.Exists(u) ? "" : "   ⚠ missing")).ToList();
            strip.Show(work, Lib);
            if (select >= 0 && select < work.Units.Count) units.SelectedIndex = select;
            fileInfo.Text = work.Path != null ? "Editing: " + Path.GetFileName(work.Path) + (dirty ? "   (unsaved changes)" : "") : "New consist (not saved yet)";
        }

        void Add(bool atEnd)
        {
            Stock s = lib.SelectedItem as Stock;
            if (s == null) return;
            int at = atEnd || units.SelectedIndex < 0 ? work.Units.Count : units.SelectedIndex + 1;
            work.Units.Insert(at, ConsistUnit.From(s));
            dirty = true; Refresh(at);
        }

        void Move(int d)
        {
            int i = units.SelectedIndex, j = i + d;
            if (i < 0 || j < 0 || j >= work.Units.Count) return;
            ConsistUnit u = work.Units[i]; work.Units.RemoveAt(i); work.Units.Insert(j, u);
            dirty = true; Refresh(j);
        }

        void Flip() { int i = units.SelectedIndex; if (i < 0) return; work.Units[i].Flip = !work.Units[i].Flip; dirty = true; Refresh(i); }
        void Dup() { int i = units.SelectedIndex; if (i < 0) return; work.Units.Insert(i + 1, work.Units[i].Clone()); dirty = true; Refresh(i + 1); }
        void Remove() { int i = units.SelectedIndex; if (i < 0) return; work.Units.RemoveAt(i); dirty = true; Refresh(Math.Min(i, work.Units.Count - 1)); }

        void Save(bool asCopy)
        {
            if (work.Units.Count == 0) { Dialog.Show(Main, "Empty consist", "Add at least one unit."); return; }
            if (!names.Valid) { Dialog.Show(Main, "Name missing", "Type a display name."); return; }
            Consist c = work.Clone();
            c.Name = names.DisplayText;
            string path;
            string wanted = Path.Combine(Lib.ConsistsFolder, names.FileText + ".con");
            if (!asCopy && work.Path != null && string.Equals(wanted, work.Path, StringComparison.OrdinalIgnoreCase)) path = work.Path;
            else if (!asCopy && File.Exists(wanted))
            {
                if (!Dialog.Show(Main, "Replace file?", Path.GetFileName(wanted) + " already exists. Replace it? (The old file is backed up.)", "Replace", "Cancel", true)) return;
                Backup(wanted); path = wanted;
            }
            else path = Main.FreePath(names.FileText, null);
            if (path == work.Path) Backup(path);
            c.CfgName = Path.GetFileNameWithoutExtension(path);
            c.Save(path, Lib);
            work = c.Clone(); dirty = false;
            Main.ReloadConsists();
            Refresh();
            Main.ShowSaved(new List<Consist> { c }, null);
        }

        public static void Backup(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                Directory.CreateDirectory(Settings.BackupDir);
                File.Copy(path, Path.Combine(Settings.BackupDir, Path.GetFileNameWithoutExtension(path) + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".con"), true);
            }
            catch { }
        }
    }

    // ============================================================== MANAGER
    public class ManagerPage : Page
    {
        readonly SearchBox search = new SearchBox("Search consists…");
        readonly ListBox list = new ListBox();
        readonly ConsistStrip strip = new ConsistStrip();
        readonly Preview3D preview = new Preview3D();
        readonly TextBlock title = new TextBlock { FontFamily = Theme.DisplayFont, FontWeight = FontWeights.SemiBold, FontSize = 21, TextTrimming = TextTrimming.CharacterEllipsis };
        readonly TextBlock sub = new TextBlock { Foreground = Theme.B("#8FB3C7"), FontSize = 12, TextWrapping = TextWrapping.Wrap };
        readonly TextBlock unitInfo = new TextBlock { FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
        readonly StockPicker replace = new StockPicker("Replace with… (search)");
        readonly Button saveBtn, revertBtn;
        readonly FrameworkElement detail;
        Consist sel, edit;
        bool dirty;
        readonly WrapPanel checksPanel = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        readonly RadioButton lAll = Theme.Seg("All", "mgrf", true), lFav = Theme.Seg("★ Favourites", "mgrf", false), lRecent = Theme.Seg("Recent", "mgrf", false);
        Button favBtn;
        static UsageIndex usage; static bool usageBusy;

        class Row
        {
            public Consist C; public string Title { get; set; } public string Sub { get; set; } public bool Broken { get; set; }
        }

        public ManagerPage()
        {
            ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
            ColumnDefinitions.Add(new ColumnDefinition());
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition());
            StackPanel top = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            top.Children.Add(Theme.Title("Consist manager"));
            top.Children.Add(Theme.Muted("View, edit, delete and fix consists. Click a unit in the strip to preview it and replace that single loco or coach."));
            SetColumnSpan(top, 2); Children.Add(top);

            Grid lg = new Grid();
            lg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            lg.RowDefinitions.Add(new RowDefinition());
            StackPanel lhead = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            lhead.Children.Add(search);
            StackPanel lsegs = Theme.Row(lAll, lFav, lRecent); lsegs.Margin = new Thickness(0, 8, 0, 0);
            lhead.Children.Add(lsegs);
            lg.Children.Add(lhead);
            RoutedEventHandler lf = delegate { Fill(); };
            lAll.Checked += lf; lFav.Checked += lf; lRecent.Checked += lf;
            list.ItemTemplate = RowTemplate();
            Grid.SetRow(list, 1); lg.Children.Add(list);
            Border lc = Theme.Card(lg); Grid.SetRow(lc, 1); Children.Add(lc);

            Grid rg = new Grid { Margin = new Thickness(12, 0, 0, 0) };
            rg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rg.RowDefinitions.Add(new RowDefinition());
            StackPanel hd = new StackPanel();
            hd.Children.Add(title); hd.Children.Add(sub); hd.Children.Add(checksPanel);
            saveBtn = Theme.Btn("Save changes", delegate { SaveEdit(); }, "Primary");
            revertBtn = Theme.Btn("Revert", delegate { if (sel != null) Select(sel); });
            StackPanel acts = Theme.Row(saveBtn, revertBtn, Theme.Btn("Open in editor", delegate { if (edit != null) { Main.Editor.LoadConsist(edit); Main.Go("editor"); } }),
                Theme.Btn("Duplicate", delegate { Duplicate(); }), Theme.Btn("Delete", delegate { Delete(); }, "Danger"));
            acts.Margin = new Thickness(0, 10, 0, 6);
            hd.Children.Add(acts);
            favBtn = Theme.Btn("☆ Favourite", delegate { if (sel == null) return; Favs.Toggle(sel.Path); UpdateFav(); Fill(); });
            StackPanel more = Theme.Row(favBtn, Theme.Btn("Compare…", delegate { Compare(); }), Theme.Btn("Coach chart PNG…", delegate { Chart(); }),
                Theme.Btn("Export pack…", delegate { ExportPack(); }), Theme.Btn("Import pack…", delegate { ImportPack(); }));
            more.Margin = new Thickness(0, 0, 0, 10);
            hd.Children.Add(more);
            rg.Children.Add(hd);
            Grid.SetRow(strip, 1); rg.Children.Add(strip);
            Grid low = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            low.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(340) });
            low.ColumnDefinitions.Add(new ColumnDefinition());
            StackPanel up = new StackPanel();
            up.Children.Add(Theme.H("Selected unit"));
            up.Children.Add(unitInfo);
            up.Children.Add(Theme.Field("Replace with", replace));
            WrapPanel ub = new WrapPanel();
            foreach (Button b in new[] { Theme.Btn("Replace", delegate { DoReplace(false); }, "Primary"), Theme.Btn("Replace all like it", delegate { DoReplace(true); }),
                Theme.Btn("⇄ Flip", delegate { Mod(u => u.Flip = !u.Flip); }), Theme.Btn("✕ Remove", delegate { RemoveUnit(); }, "Danger") })
            { b.Margin = new Thickness(0, 0, 6, 6); ub.Children.Add(b); }
            up.Children.Add(ub);
            Border uc = Theme.Card(up);
            low.Children.Add(uc);
            preview.Margin = new Thickness(12, 0, 0, 0);
            Grid.SetColumn(preview, 1); low.Children.Add(preview);
            Grid.SetRow(low, 2); rg.Children.Add(low);
            detail = rg;
            Grid.SetRow(rg, 1); Grid.SetColumn(rg, 1); Children.Add(rg);

            search.Changed += delegate { Fill(); };
            list.SelectionChanged += delegate
            {
                Row r = list.SelectedItem as Row;
                if (r == null || r.C == sel) return;
                if (dirty && sel != null && !Dialog.Show(Main, "Discard changes?", "Unsaved changes to " + sel.Title + " will be lost.", "Discard", "Keep editing", true))
                {
                    foreach (Row x in list.Items) if (x.C == sel) { list.SelectedItem = x; break; }
                    return;
                }
                Select(r.C);
            };
            strip.UnitClicked += UnitClicked;
            strip.Editable = true;
            strip.Edited += delegate { dirty = true; int k = strip.SelectedIndex; ShowEdit(); strip.Select(k); };
            replace.Hover += preview.Show;
            replace.SelectedChanged += s => { if (s != null) preview.Show(s); };
            UpdateButtons();
        }

        static DataTemplate RowTemplate()
        {
            FrameworkElementFactory p = new FrameworkElementFactory(typeof(StackPanel));
            FrameworkElementFactory t1 = new FrameworkElementFactory(typeof(TextBlock));
            t1.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Title"));
            t1.SetValue(TextBlock.FontSizeProperty, 13.5);
            t1.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            FrameworkElementFactory t2 = new FrameworkElementFactory(typeof(TextBlock));
            t2.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Sub"));
            t2.SetValue(TextBlock.FontSizeProperty, 11.0);
            t2.SetValue(TextBlock.FontFamilyProperty, Theme.SmallFont);
            t2.SetValue(TextBlock.ForegroundProperty, Theme.B("#8FB3C7"));
            p.AppendChild(t1); p.AppendChild(t2);
            return new DataTemplate { VisualTree = p };
        }

        public override void OnData() { BuildUsage(); Fill(); if (sel != null) { Consist again = Main.Consists.FirstOrDefault(c => string.Equals(c.Path, sel.Path, StringComparison.OrdinalIgnoreCase)); if (again != null && !dirty) Select(again); } }

        void Fill()
        {
            if (Lib == null) return;
            string q = search.Text.ToLowerInvariant();
            List<Consist> broken = Repair.Scan(Lib, Main.Consists).Select(b => b.Consist).ToList();
            HashSet<string> recent = new HashSet<string>(Favs.Recent, StringComparer.OrdinalIgnoreCase);
            List<string> recentOrder = Favs.Recent;
            IEnumerable<Consist> src = Main.Consists;
            if (lFav.IsChecked == true) src = src.Where(c => Favs.IsFav(c.Path));
            else if (lRecent.IsChecked == true) src = src.Where(c => c.Path != null && recent.Contains(c.Path)).OrderBy(c => recentOrder.FindIndex(r => string.Equals(r, c.Path, StringComparison.OrdinalIgnoreCase)));
            list.ItemsSource = src.Where(c => SearchBox.Match((c.Title + " " + c.FileName + " " + string.Join(" ", c.Units.Select(u => u.File))).ToLowerInvariant(), q))
                .Select(c => new Row { C = c, Title = (Favs.IsFav(c.Path) ? "★ " : "") + c.Title, Broken = broken.Contains(c), Sub = c.FileName + ".con  ·  " + c.Units.Count + " units" + (broken.Contains(c) ? "  ·  ⚠ needs repair" : "") }).ToList();
        }

        public void SelectConsist(string path)
        {
            search.Text = "";
            Fill();
            foreach (Row r in list.Items) if (string.Equals(r.C.Path, path, StringComparison.OrdinalIgnoreCase)) { list.SelectedItem = r; list.ScrollIntoView(r); break; }
        }

        void Select(Consist c)
        {
            sel = c; edit = c.Clone(); dirty = false;
            Favs.Touch(c.Path); UpdateFav();
            strip.SelectedIndex = -1;
            ShowEdit();
            Theme.FadeIn(detail, 220, 8);
            preview.Clear("Click a unit in the strip to preview it");
            unitInfo.Text = "Click a loco or coach in the strip above.";
        }

        void ShowEdit()
        {
            if (edit == null) return;
            title.Text = edit.Title;
            double len = edit.LengthM(Lib);
            sub.Text = Path.GetFileName(edit.Path) + "  ·  TrainCfg \"" + edit.CfgName + "\"  ·  " + len.ToString("0") + " m  ·  max " + (edit.MaxVelocity * 3.6).ToString("0") + " km/h" + (dirty ? "   ·   UNSAVED CHANGES" : "");
            strip.Show(edit, Lib);
            ConsistStats.Of(edit, Lib).Fill(checksPanel, usage != null && sel != null ? usage.For(sel) : null);
            UpdateButtons();
        }

        void UpdateFav() { if (favBtn != null) favBtn.Content = sel != null && Favs.IsFav(sel.Path) ? "★ Favourite" : "☆ Favourite"; }

        void BuildUsage()
        {
            if (usageBusy || Lib == null || string.IsNullOrEmpty(Lib.TrainsFolder)) return;
            usageBusy = true;
            string trains = Lib.TrainsFolder; List<Consist> cons = Main.Consists.ToList();
            System.Threading.Tasks.Task.Run(() => UsageIndex.Build(trains, cons)).ContinueWith(t =>
            {
                usageBusy = false;
                if (!t.IsFaulted) { usage = t.Result; if (edit != null) ShowEdit(); }
            }, System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext());
        }

        void Compare()
        {
            if (edit == null) return;
            Consist other = ConsistChooser.Pick(Main, Main.Consists.Where(c => c != sel).ToList(), "Compare " + edit.Title + " with…");
            if (other != null) CompareWindow.Show(Main, edit, other, Lib);
        }

        void Chart()
        {
            if (edit == null) return;
            Microsoft.Win32.SaveFileDialog d = new Microsoft.Win32.SaveFileDialog { Filter = "PNG picture|*.png", FileName = Names.SafeFile(edit.Title) + " - coach chart.png" };
            if (d.ShowDialog(Main) != true) return;
            string f = d.FileName;
            Main.SetStatus("Drawing the coach chart…");
            ChartExport.Save(edit, Lib, f, ok =>
            {
                Main.SetStatus(ok ? "Coach chart saved: " + f : "Could not draw the chart (see error.log)");
                if (ok) try { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + f + "\""); } catch { }
            });
        }

        void ExportPack()
        {
            if (sel == null) return;
            Microsoft.Win32.SaveFileDialog d = new Microsoft.Win32.SaveFileDialog { Filter = "Consist pack (zip)|*.zip", FileName = Names.SafeFile(sel.Title) + " - pack.zip" };
            if (d.ShowDialog(Main) != true) return;
            bool stock = Dialog.Show(Main, "Include the rolling stock?", "Include the TRAINSET folders this consist uses, so the pack works on a PC that does not have them?\n\nYes makes a bigger file. No adds only the consist and a list of the stock it needs.", "Include stock", "Consist only");
            try { Main.SetStatus("Pack saved: " + Packs.Export(new List<Consist> { sel }, Lib, d.FileName, stock) + "  ·  " + d.FileName); }
            catch (Exception ex) { Dialog.Show(Main, "Could not make the pack", ex.Message); }
        }

        void ImportPack()
        {
            Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog { Filter = "Consist pack (zip)|*.zip" };
            if (d.ShowDialog(Main) != true) return;
            try
            {
                List<string> added;
                string msg = Packs.Import(d.FileName, Lib, out added);
                Dialog.Show(Main, "Pack imported", msg + (added.Count > 0 ? "\n\nRescan the TRAINS folder (Home) if the pack brought new rolling stock." : ""));
                Main.ReloadConsists();
                if (added.Count > 0) SelectConsist(added[0]);
            }
            catch (Exception ex) { Dialog.Show(Main, "Could not import the pack", ex.Message); }
        }

        void UpdateButtons() { saveBtn.IsEnabled = dirty; revertBtn.IsEnabled = dirty; }

        public void ClickUnitForTest(int i) { strip.Select(i); UnitClicked(i); }
        public ContextMenu MenuForTest(int i) { strip.Editable = true; return strip.OpenMenuForTest(i); }

        void UnitClicked(int i)
        {
            if (edit == null || i < 0 || i >= edit.Units.Count) return;
            ConsistUnit u = edit.Units[i];
            Stock s = Lib.Resolve(u);
            unitInfo.Inlines.Clear();
            unitInfo.Inlines.Add(new Run("#" + (i + 1) + "  " + (u.IsEngine ? "Engine" : "Wagon") + (u.Flip ? " (flipped)" : "") + "\n") { Foreground = Theme.B("#8FB3C7") });
            unitInfo.Inlines.Add(new Run(u.File + "\n") { FontWeight = FontWeights.SemiBold });
            unitInfo.Inlines.Add(new Run(u.Folder + "\n") { Foreground = Theme.B("#8FB3C7") });
            if (s != null) unitInfo.Inlines.Add(new Run(Cat.Long(s.Category) + (string.IsNullOrEmpty(s.Family) ? "" : "  ·  " + s.Family) + "  ·  " + s.Length.ToString("0.0") + " m") { Foreground = Theme.B("#19D39A") });
            else unitInfo.Inlines.Add(new Run("Not found in TRAINSET - replace it") { Foreground = Theme.B("#FFB547") });
            preview.Show(s);
            if (s == null) preview.Clear("This unit is missing from TRAINSET");
            // offer stock of the same kind first
            string cat = s != null ? s.Category : (u.IsEngine ? Cat.Loco : Classifier.Category(u.File ?? "", u.Folder ?? "", "", false, ""));
            IEnumerable<Stock> pool = u.IsEngine && (s == null || s.Kind == StockKind.Loco) ? Lib.Locos.OrderBy(x => x.IsAI).ThenBy(x => x.File)
                : Lib.Coaches.Where(x => x.Category == cat).Concat(Lib.Coaches.Where(x => x.Category != cat)).Concat(Lib.Locos);
            replace.SetSource(pool);
            replace.Selected = null;
        }

        void Mod(Action<ConsistUnit> f)
        {
            int i = strip.SelectedIndex;
            if (edit == null || i < 0) return;
            f(edit.Units[i]); dirty = true; ShowEdit(); strip.Select(i); UnitClicked(i);
        }

        void DoReplace(bool all)
        {
            int i = strip.SelectedIndex;
            Stock s = replace.Selected;
            if (edit == null || i < 0) { Dialog.Show(Main, "Select a unit", "Click the loco or coach to replace in the strip."); return; }
            if (s == null) { Dialog.Show(Main, "Choose stock", "Search and pick the replacement first."); return; }
            ConsistUnit old = edit.Units[i].Clone();
            int n = 0;
            for (int k = 0; k < edit.Units.Count; k++)
            {
                ConsistUnit u = edit.Units[k];
                if (k == i || (all && string.Equals(u.File, old.File, StringComparison.OrdinalIgnoreCase) && string.Equals(u.Folder, old.Folder, StringComparison.OrdinalIgnoreCase) && u.IsEngine == old.IsEngine))
                { u.File = s.File; u.Folder = s.Folder; u.IsEngine = s.IsEngine; n++; }
            }
            dirty = true; ShowEdit(); strip.Select(i); UnitClicked(i);
            Main.SetStatus(n + " unit" + (n > 1 ? "s" : "") + " replaced with " + s.File + " - press Save changes to keep it");
        }

        void RemoveUnit()
        {
            int i = strip.SelectedIndex;
            if (edit == null || i < 0) return;
            edit.Units.RemoveAt(i); dirty = true; strip.SelectedIndex = -1; ShowEdit();
        }

        void SaveEdit()
        {
            if (edit == null || !dirty) return;
            EditorPage.Backup(edit.Path);
            edit.Save(edit.Path, Lib);
            string p = edit.Path;
            dirty = false;
            Main.ReloadConsists();
            SelectConsist(p);
            Main.SetStatus("Saved " + Path.GetFileName(p) + " (old version backed up)");
        }

        void Duplicate()
        {
            if (edit == null) return;
            Consist c = edit.Clone();
            c.Name = edit.Title + " copy";
            string path = Main.FreePath(c.Name, null);
            c.CfgName = Path.GetFileNameWithoutExtension(path);
            c.Save(path, Lib);
            Main.ReloadConsists();
            SelectConsist(path);
            Main.ShowSaved(new List<Consist> { c }, null);
        }

        void Delete()
        {
            if (sel == null) return;
            List<UsageIndex.Use> uses = usage != null ? usage.For(sel) : new List<UsageIndex.Use>();
            string usedText = usage == null ? "Still checking which activities use it." : uses.Count == 0 ? "No activity or service on your routes uses it: safe to delete." :
                "WARNING: used by " + uses.Count + " service(s); these activities will not load until you pick another consist:\n" + string.Join("\n", uses.Take(12).Select(u => "  • " + u)) + (uses.Count > 12 ? "\n  … and " + (uses.Count - 12) + " more" : "");
            if (!Dialog.Show(Main, "Delete consist?", sel.Title + "\n" + sel.Path + "\n\n" + usedText + "\n\nThe file goes to the Recycle Bin (and a backup copy is kept).", "Delete", "Cancel", true)) return;
            try
            {
                EditorPage.Backup(sel.Path);
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(sel.Path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            }
            catch (Exception ex) { Dialog.Show(Main, "Could not delete", ex.Message); return; }
            sel = null; edit = null; dirty = false;
            title.Text = ""; sub.Text = ""; strip.Show(null, Lib); preview.Clear("");
            Main.ReloadConsists();
        }
    }

    // ============================================================== ABOUT
    public class AboutPage : Page
    {
        public const string Licence =
@"ORTS Consist Maker Utility Licence

Copyright (c) 2026 Piscongentine. All rights to the name ""ORTS Consist Maker Utility"", its logo
and the name ""Piscongentine"" are reserved.

Permission is granted, free of charge, to any person who obtains a copy of this software and
its source code (the ""Software""), to use, copy, modify, merge and share the Software, and to
share modified versions of it, under these conditions:

1. Keep the credit. This copyright notice and this licence must stay in every copy and every
   modified version, and must not be removed or changed.

2. Do not claim it as your own. You may not present the Software, or a modified version, as
   your own original work, and you may not replace or remove the author's name.

3. Rename modified versions. A modified version must not be called ""ORTS Consist Maker Utility""
   and must not use its logo or the name ""Piscongentine"" for its name, branding or publicity.
   You must say clearly that it is based on ORTS Consist Maker Utility by Piscongentine.

4. No selling. You may not sell the Software or a modified version of it.

THE SOFTWARE IS PROVIDED ""AS IS"", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING
BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN
CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE. Back up your
Open Rails content before using the repair, replace and delete features.";

        static readonly string[] Features =
        {
            "Setup: choose your TRAINS folder once (TRAINSET + CONSISTS); it is remembered.",
            "Consist repair: finds consists with missing locos or coaches; select all and repair, or pick which ones. You choose the loco and the coach family (LHB / ICF); each missing coach is replaced by one of the same class. Originals are backed up.",
            "Create automatically: real Indian Railways formations for Rajdhani, Shatabdi, Superfast and Express rakes (1A / 2A / 3A, Sleeper, General, SLR, pantry, EOG), LHB or ICF, any loco, optional second loco, a chosen coach set, any number of copies.",
            "Create custom: single or double loco, coach groups in any order, up to 3 coach models mixed per group (alternating or in blocks).",
            "Create manually: classic editor - add, remove, reorder, flip and copy units with a live strip and 3D preview.",
            "Consist manager: view every consist as a horizontal strip with a slider; click a loco or coach to preview and replace it (or all like it); edit, duplicate, delete (to the Recycle Bin).",
            "Search everywhere: global search (Ctrl+F) for consists, locos and coaches, plus search boxes on every list and picker.",
            "3D preview: MSTS .s shapes with .ace textures in every mode - drag to rotate, right-drag to move, wheel to zoom.",
            "Display name and file name for every consist, with 'same as display name' ticked by default; a message lists every consist saved.",
            "Writes standard MSTS / Open Rails .con files (UTF-16) that ORTS INDIA, Open Rails and MSTS can load.",
        };

        public AboutPage()
        {
            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            StackPanel l = new StackPanel();
            l.Children.Add(new Image { Source = Theme.Logo(), Width = 190, Height = 190 });
            Border flag = new Border { Margin = new Thickness(14, 18, 14, 0), Height = 6, CornerRadius = new CornerRadius(3) };
            LinearGradientBrush fb = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            fb.GradientStops.Add(new GradientStop(Theme.C("#FF9933"), 0)); fb.GradientStops.Add(new GradientStop(Theme.C("#FF9933"), 0.333));
            fb.GradientStops.Add(new GradientStop(Colors.White, 0.333)); fb.GradientStops.Add(new GradientStop(Colors.White, 0.666));
            fb.GradientStops.Add(new GradientStop(Theme.C("#138808"), 0.666)); fb.GradientStops.Add(new GradientStop(Theme.C("#138808"), 1));
            flag.Background = fb;
            l.Children.Add(flag);
            l.Children.Add(new TextBlock { Text = "Made in Bharat", HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0), FontWeight = FontWeights.SemiBold, Foreground = Theme.B("#19D39A") });
            g.Children.Add(l);
            StackPanel r = new StackPanel { Margin = new Thickness(28, 0, 0, 0) };
            r.Children.Add(new TextBlock { Text = AppInfo.Name.ToUpperInvariant(), FontFamily = Theme.HeadFont, FontWeight = FontWeights.SemiBold, FontSize = 32 });
            r.Children.Add(new TextBlock { Text = "Version " + AppInfo.Version + "  “" + AppInfo.VersionName + "”", FontSize = 14, Foreground = Theme.B("#00B2FF"), Margin = new Thickness(0, 2, 0, 0) });
            TextBlock by = new TextBlock { FontSize = 14, Margin = new Thickness(0, 14, 0, 0), Foreground = Theme.B("#C8DCE8") };
            by.Inlines.Add(new Run("Made by ")); by.Inlines.Add(new Run("Piscongentine") { FontWeight = FontWeights.Bold, Foreground = Brushes.White }); by.Inlines.Add(new Run(" · Made in Bharat"));
            r.Children.Add(by);
            StackPanel help = Theme.Row(Theme.Btn("Report a bug", delegate { BugReport.Open(Main, "about"); }, "Primary"), Theme.Btn("How it works", delegate { Main.Go("how"); }),
                Theme.Btn("GitHub issues", delegate { BugReport.OpenUrl(BugReport.IssuesUrl); }));
            help.Margin = new Thickness(0, 14, 0, 0);
            r.Children.Add(help);
            r.Children.Add(new TextBlock { Text = "Suggestions:  " + BugReport.Email + "   ·   Bugs:  " + BugReport.IssuesUrl, FontFamily = Theme.SmallFont, FontSize = 12, Foreground = Theme.B("#22D3FF"), Margin = new Thickness(0, 10, 0, 0), TextWrapping = TextWrapping.Wrap });
            r.Children.Add(new TextBlock { Text = "Creates, repairs and manages MSTS / Open Rails consists for ORTS INDIA and Open Rails. Point it at your TRAINS folder and build real Indian Railways rakes in seconds, fix consists with missing stock, and see every loco and coach in 3D.", TextWrapping = TextWrapping.Wrap, Foreground = Theme.B("#8FB3C7"), FontSize = 13.5, Margin = new Thickness(0, 12, 0, 0), LineHeight = 21 });
            r.Children.Add(new TextBlock { Text = "FEATURES", FontFamily = Theme.HeadFont, Foreground = Theme.B("#19D39A"), FontSize = 12, Margin = new Thickness(0, 22, 0, 8) });
            foreach (string f in Features)
            {
                Grid fr = new Grid { Margin = new Thickness(0, 0, 0, 6) };
                fr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
                fr.ColumnDefinitions.Add(new ColumnDefinition());
                fr.Children.Add(new TextBlock { Text = "▸", Foreground = Theme.B("#00B2FF") });
                TextBlock ft = new TextBlock { Text = f, TextWrapping = TextWrapping.Wrap, FontSize = 13, Foreground = Theme.B("#D8E6EE") };
                Grid.SetColumn(ft, 1); fr.Children.Add(ft);
                r.Children.Add(fr);
            }
            r.Children.Add(new TextBlock { Text = "LICENCE", FontFamily = Theme.HeadFont, Foreground = Theme.B("#19D39A"), FontSize = 12, Margin = new Thickness(0, 22, 0, 8) });
            r.Children.Add(new Border { Background = Theme.B("#0A1520"), CornerRadius = new CornerRadius(8), Padding = new Thickness(14), BorderBrush = Theme.B("#18465A"), BorderThickness = new Thickness(1),
                Child = new TextBlock { Text = Licence, FontFamily = Theme.MonoFont, FontSize = 11.5, Foreground = Theme.B("#8FB3C7"), TextWrapping = TextWrapping.Wrap } });
            r.Children.Add(new TextBlock { Text = "Formations follow Indian Railways standard rakes (Railway Board composition policy and published coach positions); real trains vary.", Foreground = Theme.B("#4F7488"), FontSize = 11.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 14, 0, 0) });
            Grid.SetColumn(r, 1); g.Children.Add(r);
            Border card = Theme.Card(g, 32); card.MaxWidth = 1040; card.HorizontalAlignment = HorizontalAlignment.Left;
            Children.Add(new ScrollViewer { Content = card, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        }
    }
}

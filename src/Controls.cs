// ORTS Consist Maker Utility - shared controls: searchable stock picker, consist strip with slider, search box.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace ConsistMaker
{
    /// <summary>Text box with a search icon and a placeholder.</summary>
    public class SearchBox : Grid
    {
        public readonly TextBox Box = new TextBox();
        readonly TextBlock hint = new TextBlock();
        public event Action<string> Changed;
        public string Text { get { return Box.Text; } set { Box.Text = value; } }
        /// <summary>Rounded "pill" look used by the header search.</summary>
        public bool Pill
        {
            set
            {
                if (!value) return;
                Box.Tag = "19"; Box.Height = 38; Box.Padding = new Thickness(34, 6, 14, 6);
                Box.Background = Theme.B("#0C1A2D"); Box.BorderBrush = Theme.B("#1E4E78");
                hint.Margin = new Thickness(36, 0, 0, 0);
                icon.Margin = new Thickness(14, 0, 0, 1);
                Box.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Theme.C("#0094FF"), BlurRadius = 14, ShadowDepth = 0, Opacity = 0.35 };
            }
        }
        readonly TextBlock icon = new TextBlock();

        public SearchBox(string placeholder)
        {
            Box.Padding = new Thickness(28, 6, 8, 6);
            Children.Add(Box);
            icon.Text = Icons.Search; icon.FontFamily = Icons.Font; icon.FontSize = 13; icon.Foreground = Theme.B("#8FB3C7"); icon.Margin = new Thickness(10, 0, 0, 1); icon.VerticalAlignment = VerticalAlignment.Center; icon.IsHitTestVisible = false;
            hint.Text = placeholder; hint.Foreground = Theme.B("#4F7488"); hint.FontSize = 13; hint.IsHitTestVisible = false;
            hint.Margin = new Thickness(30, 0, 0, 0); hint.VerticalAlignment = VerticalAlignment.Center;
            Children.Add(icon); Children.Add(hint);
            Box.TextChanged += delegate { hint.Visibility = Box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; if (Changed != null) Changed(Box.Text); };
            Box.KeyDown += (s, e) => { if (e.Key == Key.Escape) Box.Text = ""; };
        }

        public static bool Match(string haystack, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            foreach (string w in query.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (haystack.IndexOf(w, StringComparison.Ordinal) < 0) return false;
            return true;
        }
    }

    /// <summary>Pick one loco or coach: type to search, results drop down, hovering previews.</summary>
    public class StockPicker : Grid
    {
        readonly SearchBox search;
        readonly Popup pop = new Popup();
        readonly ListBox list = new ListBox();
        IList<Stock> source = new List<Stock>();
        Stock selected;
        bool setting;
        public event Action<Stock> SelectedChanged;
        public event Action<Stock> Hover;
        public bool AllowNone;

        public StockPicker(string placeholder)
        {
            search = new SearchBox(placeholder);
            Children.Add(search);
            list.MaxHeight = 320; list.Padding = new Thickness(3);
            list.ItemTemplate = StockTemplate();
            Border b = new Border { Background = Theme.B("#0F1D2C"), BorderBrush = Theme.B("#1F6F8B"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Child = list, Margin = new Thickness(0, 3, 0, 0) };
            pop.Child = b; pop.PlacementTarget = search; pop.Placement = PlacementMode.Bottom; pop.StaysOpen = false; pop.AllowsTransparency = true; pop.PopupAnimation = PopupAnimation.Slide;
            search.Changed += t => { if (setting) return; Filter(t); pop.IsOpen = true; };
            search.Box.GotKeyboardFocus += delegate { search.Box.SelectAll(); Filter(selected != null && search.Text == selected.File ? "" : search.Text); pop.IsOpen = true; };
            search.Box.PreviewMouseLeftButtonDown += (s, e) => { if (!search.Box.IsKeyboardFocusWithin) { search.Box.Focus(); e.Handled = true; } };
            search.Box.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Down) { pop.IsOpen = true; if (list.Items.Count > 0) { list.SelectedIndex = Math.Min(list.Items.Count - 1, list.SelectedIndex + 1); list.ScrollIntoView(list.SelectedItem); } e.Handled = true; }
                else if (e.Key == Key.Up) { if (list.SelectedIndex > 0) { list.SelectedIndex--; list.ScrollIntoView(list.SelectedItem); } e.Handled = true; }
                else if (e.Key == Key.Enter) { if (list.SelectedItem is Stock) Choose((Stock)list.SelectedItem); else if (list.Items.Count > 0) Choose(list.Items[0] as Stock); e.Handled = true; }
            };
            list.PreviewMouseLeftButtonUp += (s, e) => { if (list.SelectedItem is Stock) Choose((Stock)list.SelectedItem); };
            list.SelectionChanged += delegate { if (Hover != null && list.SelectedItem is Stock) Hover((Stock)list.SelectedItem); };
            pop.Closed += delegate { setting = true; search.Text = selected != null ? selected.File : ""; setting = false; };
            pop.Width = 460;
        }

        public static DataTemplate StockTemplate()
        {
            FrameworkElementFactory g = new FrameworkElementFactory(typeof(StackPanel));
            g.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            FrameworkElementFactory tag = new FrameworkElementFactory(typeof(Border));
            tag.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            tag.SetValue(Border.PaddingProperty, new Thickness(5, 1, 5, 1));
            tag.SetValue(Border.MarginProperty, new Thickness(0, 0, 8, 0));
            tag.SetValue(Border.MinWidthProperty, 44.0);
            tag.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("CatText") { Converter = new CatBrushConverter() });
            FrameworkElementFactory tt = new FrameworkElementFactory(typeof(TextBlock));
            tt.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("CatText"));
            tt.SetValue(TextBlock.FontSizeProperty, 11.0); tt.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            tt.SetValue(TextBlock.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            tag.AppendChild(tt);
            g.AppendChild(tag);
            FrameworkElementFactory col = new FrameworkElementFactory(typeof(StackPanel));
            FrameworkElementFactory t1 = new FrameworkElementFactory(typeof(TextBlock));
            t1.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("FileText"));
            t1.SetValue(TextBlock.FontSizeProperty, 13.0);
            FrameworkElementFactory t2 = new FrameworkElementFactory(typeof(TextBlock));
            t2.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Sub"));
            t2.SetValue(TextBlock.FontSizeProperty, 11.0); t2.SetValue(TextBlock.ForegroundProperty, Theme.B("#8FB3C7"));
            col.AppendChild(t1); col.AppendChild(t2);
            g.AppendChild(col);
            return new DataTemplate { VisualTree = g };
        }

        public void SetSource(IEnumerable<Stock> items) { source = items.ToList(); Filter(""); }

        void Filter(string q)
        {
            list.ItemsSource = source.Where(s => SearchBox.Match(s.Search, q)).Take(400).ToList();
        }

        void Choose(Stock s)
        {
            pop.IsOpen = false;
            Selected = s;
        }

        public Stock Selected
        {
            get { return selected; }
            set
            {
                selected = value;
                setting = true; search.Text = value != null ? value.File : ""; setting = false;
                if (SelectedChanged != null) SelectedChanged(value);
            }
        }
    }

    public class CatBrushConverter : System.Windows.Data.IValueConverter
    {
        public object Convert(object v, Type t, object p, System.Globalization.CultureInfo c) { return Theme.CategoryBrush(v as string); }
        public object ConvertBack(object v, Type t, object p, System.Globalization.CultureInfo c) { return null; }
    }

    /// <summary>
    /// The whole consist as a horizontal strip of side-view silhouettes (length to scale) with a slider,
    /// like the stock consist editor. Click a unit to select it.
    /// </summary>
    /// <summary>
    /// Horizontal rake view built from real side pictures of each unit (rendered from its own 3D model),
    /// with IR coach numbers, to-scale lengths, slider, Ctrl+wheel zoom, click / Ctrl / Shift / marquee
    /// selection and drag-to-reorder.
    /// </summary>
    public class ConsistStrip : Grid
    {
        readonly ScrollViewer sv = new ScrollViewer();
        readonly Canvas overlay = new Canvas { IsHitTestVisible = false };
        readonly Grid inner = new Grid();
        readonly StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 8, 10, 4), VerticalAlignment = VerticalAlignment.Bottom };
        readonly Slider slider = new Slider { Minimum = 0, Maximum = 1, Margin = new Thickness(8, 4, 8, 2) };
        readonly TextBlock info = new TextBlock { Foreground = Theme.B("#8FB3C7"), FontSize = 11.5, Margin = new Thickness(8, 0, 8, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        readonly List<Border> cells = new List<Border>();
        readonly System.Windows.Shapes.Rectangle band = new System.Windows.Shapes.Rectangle { Stroke = Theme.B("#00B2FF"), StrokeThickness = 1, Fill = new SolidColorBrush(Color.FromArgb(40, 0, 178, 255)), Visibility = Visibility.Collapsed };
        public event Action<int> UnitClicked;
        public event Action SelectionChanged;
        /// <summary>(indices moved, insert-before index). Only raised when AllowReorder.</summary>
        public event Action<List<int>, int> Reordered;
        public bool AllowReorder;
        public int SelectedIndex = -1;
        public readonly SortedSet<int> Selected = new SortedSet<int>();
        public double Scale = 9;
        public string[] Numbers = new string[0];
        Consist shown; Library shownLib;
        bool syncing;
        Point downAt; bool marquee; int dragFrom = -1; bool dragging;

        public ConsistStrip()
        {
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            sv.HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden;
            sv.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
            inner.Children.Add(row);
            inner.Children.Add(overlay);
            overlay.Children.Add(band);
            inner.Background = Brushes.Transparent;
            sv.Content = inner;
            sv.Height = 118;
            // rails under the rake
            Grid track = new Grid();
            track.Children.Add(new Border { Background = new LinearGradientBrush(Theme.C("#0E2233"), Theme.C("#08121C"), 90) });
            track.Children.Add(new Border { Height = 2, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 22), Background = new LinearGradientBrush(Color.FromArgb(0, 0, 178, 255), Color.FromArgb(160, 0, 178, 255), 0) { GradientStops = { new GradientStop(Color.FromArgb(0, 0, 178, 255), 0), new GradientStop(Color.FromArgb(170, 0, 210, 255), 0.5), new GradientStop(Color.FromArgb(0, 0, 178, 255), 1) } }, IsHitTestVisible = false });
            track.Children.Add(sv);
            Border frame = new Border { CornerRadius = new CornerRadius(10), BorderBrush = Theme.B("#1B4F6B"), BorderThickness = new Thickness(1), Child = track, ClipToBounds = true };
            Children.Add(frame);
            SetRow(slider, 1); Children.Add(slider);
            SetRow(info, 2); Children.Add(info);
            slider.ValueChanged += delegate { if (syncing) return; sv.ScrollToHorizontalOffset(slider.Value * sv.ScrollableWidth); };
            sv.ScrollChanged += delegate
            {
                syncing = true;
                slider.Value = sv.ScrollableWidth > 0 ? sv.HorizontalOffset / sv.ScrollableWidth : 0;
                slider.IsEnabled = sv.ScrollableWidth > 0;
                syncing = false;
            };
            sv.PreviewMouseWheel += (s, e) =>
            {
                if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
                {
                    Scale = Math.Max(4, Math.Min(30, Scale * (e.Delta > 0 ? 1.15 : 1 / 1.15)));
                    if (shown != null) Show(shown, shownLib);
                }
                else sv.ScrollToHorizontalOffset(sv.HorizontalOffset - e.Delta * 0.6);
                e.Handled = true;
            };
            // marquee on empty space
            inner.MouseLeftButtonDown += (s, e) =>
            {
                if (e.OriginalSource != inner && e.OriginalSource != row) return;
                marquee = true; downAt = e.GetPosition(inner); inner.CaptureMouse();
                if ((Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) == 0) { Selected.Clear(); Paint(); }
                Canvas.SetLeft(band, downAt.X); Canvas.SetTop(band, downAt.Y); band.Width = 0; band.Height = 0; band.Visibility = Visibility.Visible;
            };
            inner.MouseMove += (s, e) =>
            {
                if (!marquee) return;
                Point p = e.GetPosition(inner);
                Rect r = new Rect(downAt, p);
                Canvas.SetLeft(band, r.X); Canvas.SetTop(band, r.Y); band.Width = r.Width; band.Height = r.Height;
                for (int k = 0; k < cells.Count; k++)
                {
                    Rect cr = cells[k].TransformToAncestor(inner).TransformBounds(new Rect(0, 0, cells[k].ActualWidth, cells[k].ActualHeight));
                    if (cr.IntersectsWith(r)) Selected.Add(k);
                }
                if (Selected.Count > 0) SelectedIndex = Selected.Min;
                Paint();
            };
            inner.MouseLeftButtonUp += (s, e) =>
            {
                if (!marquee) return;
                marquee = false; inner.ReleaseMouseCapture(); band.Visibility = Visibility.Collapsed;
                if (SelectionChanged != null) SelectionChanged();
            };
            AllowDrop = true;
            DragOver += (s, e) => { e.Effects = e.Data.GetDataPresent("cm-strip") ? DragDropEffects.Move : DragDropEffects.None; e.Handled = true; };
            Drop += (s, e) =>
            {
                if (!e.Data.GetDataPresent("cm-strip")) return;
                int to = InsertIndexAt(e.GetPosition(row));
                List<int> moved = Selected.ToList();
                if (Reordered != null) Reordered(moved, to);
                else if (Editable) MoveUnits(moved, to);
            };
            Focusable = true;
            FocusVisualStyle = null;
            // right-click on empty space: add units at the end (works for an empty consist too)
            inner.MouseRightButtonUp += (s, e) =>
            {
                if (!Editable || shown == null || (e.OriginalSource != inner && e.OriginalSource != row)) return;
                ContextMenu m = new ContextMenu();
                int n;
                MenuItem a1 = new MenuItem { Header = "Add coach at the end…" }; a1.Click += delegate { Stock st = Ask("Add coach at the end", false, true, out n); Insert(shown.Units.Count, st, n); };
                MenuItem a2 = new MenuItem { Header = "Add loco at the end…" }; a2.Click += delegate { Stock st = Ask("Add loco at the end", true, true, out n); Insert(shown.Units.Count, st, n); };
                MenuItem a3 = new MenuItem { Header = "Add loco at the front…" }; a3.Click += delegate { Stock st = Ask("Add loco at the front", true, true, out n); Insert(0, st, n); };
                MenuItem a4 = new MenuItem { Header = "Paste at the end (" + clip.Count + ")", IsEnabled = clip.Count > 0 }; a4.Click += delegate { Paste(shown.Units.Count); };
                MenuItem a5 = new MenuItem { Header = "Undo", InputGestureText = "Ctrl+Z", IsEnabled = undo.Count > 0 }; a5.Click += delegate { Undo(); };
                m.Items.Add(a1); m.Items.Add(a2); m.Items.Add(a3); m.Items.Add(a4); m.Items.Add(new Separator()); m.Items.Add(a5);
                m.PlacementTarget = inner; m.IsOpen = true; e.Handled = true;
            };
            PreviewMouseDown += delegate { if (!IsKeyboardFocusWithin) Focus(); };
            KeyDown += (s, e) =>
            {
                if (!Editable || shown == null) return;
                bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
                if (e.Key == Key.Delete) { DeleteSelected(); e.Handled = true; }
                else if (ctrl && e.Key == Key.C) { CopySelected(); e.Handled = true; }
                else if (ctrl && e.Key == Key.X) { CopySelected(); DeleteSelected(); e.Handled = true; }
                else if (ctrl && e.Key == Key.V) { Paste(SelectedIndex < 0 ? shown.Units.Count : Selected.Max + 1); e.Handled = true; }
                else if (ctrl && e.Key == Key.Z) { Undo(); e.Handled = true; }
                else if (ctrl && e.Key == Key.Y) { Redo(); e.Handled = true; }
                else if (ctrl && e.Key == Key.A) { Selected.Clear(); for (int k = 0; k < shown.Units.Count; k++) Selected.Add(k); Paint(); e.Handled = true; }
                else if (e.Key == Key.Left && SelectedIndex > 0) { Select(SelectedIndex - 1); if (UnitClicked != null) UnitClicked(SelectedIndex); e.Handled = true; }
                else if (e.Key == Key.Right && SelectedIndex < shown.Units.Count - 1) { Select(SelectedIndex + 1); if (UnitClicked != null) UnitClicked(SelectedIndex); e.Handled = true; }
            };
        }

        // ---------------- editing (right-click menu, keys, drag) ----------------

        /// <summary>When true the strip edits the shown consist itself (menu, Delete, Ctrl+C/X/V/Z/Y, drag) and raises Edited.</summary>
        public bool Editable;
        public event Action Edited;
        static readonly List<ConsistUnit> clip = new List<ConsistUnit>();
        readonly List<List<ConsistUnit>> undo = new List<List<ConsistUnit>>(), redo = new List<List<ConsistUnit>>();

        public void ResetHistory() { undo.Clear(); redo.Clear(); }

        void Snapshot()
        {
            undo.Add(shown.Units.Select(u => u.Clone()).ToList());
            if (undo.Count > 100) undo.RemoveAt(0);
            redo.Clear();
        }

        void Changed(IEnumerable<int> select)
        {
            Show(shown, shownLib);
            Selected.Clear();
            foreach (int k in select) if (k >= 0 && k < shown.Units.Count) Selected.Add(k);
            SelectedIndex = Selected.Count > 0 ? Selected.Min : -1;
            Paint();
            if (SelectedIndex >= 0) cells[SelectedIndex].BringIntoView();
            if (Edited != null) Edited();
            if (SelectedIndex >= 0 && UnitClicked != null) UnitClicked(SelectedIndex);
        }

        public void Undo()
        {
            if (shown == null || undo.Count == 0) return;
            redo.Add(shown.Units.Select(u => u.Clone()).ToList());
            shown.Units = undo[undo.Count - 1]; undo.RemoveAt(undo.Count - 1);
            Changed(new int[0]);
        }

        public void Redo()
        {
            if (shown == null || redo.Count == 0) return;
            undo.Add(shown.Units.Select(u => u.Clone()).ToList());
            shown.Units = redo[redo.Count - 1]; redo.RemoveAt(redo.Count - 1);
            Changed(new int[0]);
        }

        static ConsistUnit FromStock(Stock s) { return new ConsistUnit { File = s.File, Folder = s.Folder, IsEngine = s.IsEngine }; }

        void ReplaceSelected(Stock s)
        {
            if (s == null || Selected.Count == 0) return;
            Snapshot();
            foreach (int k in Selected) { ConsistUnit u = shown.Units[k]; u.File = s.File; u.Folder = s.Folder; u.IsEngine = s.IsEngine; }
            Changed(Selected.ToList());
        }

        void Insert(int at, Stock s, int n)
        {
            if (s == null) return;
            Snapshot();
            at = Math.Max(0, Math.Min(shown.Units.Count, at));
            for (int k = 0; k < n; k++) shown.Units.Insert(at + k, FromStock(s));
            Changed(Enumerable.Range(at, n));
        }

        void DeleteSelected()
        {
            if (Selected.Count == 0) return;
            Snapshot();
            int first = Selected.Min;
            foreach (int k in Selected.Reverse()) shown.Units.RemoveAt(k);
            Changed(new[] { Math.Min(first, shown.Units.Count - 1) });
        }

        void FlipSelected()
        {
            if (Selected.Count == 0) return;
            Snapshot();
            foreach (int k in Selected) shown.Units[k].Flip = !shown.Units[k].Flip;
            Changed(Selected.ToList());
        }

        void CopySelected()
        {
            if (Selected.Count == 0) return;
            clip.Clear();
            foreach (int k in Selected) clip.Add(shown.Units[k].Clone());
            try { Clipboard.SetText(string.Join(Environment.NewLine, clip.Select(u => (u.IsEngine ? "Engine " : "Wagon ") + u.Folder + "/" + u.File + (u.Flip ? " (flipped)" : "")))); } catch { }
        }

        void Paste(int at)
        {
            if (clip.Count == 0) return;
            Snapshot();
            at = Math.Max(0, Math.Min(shown.Units.Count, at));
            for (int k = 0; k < clip.Count; k++) shown.Units.Insert(at + k, clip[k].Clone());
            Changed(Enumerable.Range(at, clip.Count));
        }

        void MoveUnits(List<int> moved, int to)
        {
            if (moved.Count == 0) return;
            Snapshot();
            List<ConsistUnit> items = moved.Select(k => shown.Units[k]).ToList();
            int before = moved.Count(k => k < to);
            foreach (int k in moved.OrderByDescending(k => k)) shown.Units.RemoveAt(k);
            int at = Math.Max(0, Math.Min(shown.Units.Count, to - before));
            shown.Units.InsertRange(at, items);
            Changed(Enumerable.Range(at, items.Count));
        }

        void Reverse()
        {
            Snapshot();
            shown.Units.Reverse();
            foreach (ConsistUnit u in shown.Units) u.Flip = !u.Flip;
            Changed(new int[0]);
        }

        Stock Ask(string title, bool engine, bool count, out int n)
        {
            return StockDialog.Pick(Window.GetWindow(this), shownLib, title, engine, count, out n);
        }

        ContextMenu Menu(int idx)
        {
            ContextMenu m = new ContextMenu();
            ConsistUnit u = shown.Units[idx];
            int many = Selected.Count;
            string what = many > 1 ? many + " selected units" : (idx < Numbers.Length ? Numbers[idx] : "unit " + (idx + 1));
            Action<string, string, Action, bool> add = (text, key, act, on) =>
            {
                MenuItem mi = new MenuItem { Header = text, InputGestureText = key ?? "", IsEnabled = on };
                mi.Click += delegate { act(); };
                m.Items.Add(mi);
            };
            int n;
            add("Replace " + what + "…", null, () => { Stock s = Ask("Replace " + what + " with…", u.IsEngine, false, out n); ReplaceSelected(s); }, true);
            add("Delete " + what, "Del", DeleteSelected, true);
            add("Flip " + what, null, FlipSelected, true);
            m.Items.Add(new Separator());
            int after = (many > 1 ? Selected.Max : idx) + 1, before = many > 1 ? Selected.Min : idx;
            add("Add coach after…", null, () => { Stock s = Ask("Add coach after " + what, false, true, out n); Insert(after, s, n); }, true);
            add("Add loco after…", null, () => { Stock s = Ask("Add loco after " + what, true, true, out n); Insert(after, s, n); }, true);
            add("Add coach before…", null, () => { Stock s = Ask("Add coach before " + what, false, true, out n); Insert(before, s, n); }, true);
            add("Add loco before…", null, () => { Stock s = Ask("Add loco before " + what, true, true, out n); Insert(before, s, n); }, true);
            m.Items.Add(new Separator());
            add("Copy", "Ctrl+C", CopySelected, true);
            add("Cut", "Ctrl+X", () => { CopySelected(); DeleteSelected(); }, true);
            add("Paste after (" + clip.Count + ")", "Ctrl+V", () => Paste(after), clip.Count > 0);
            add("Paste before (" + clip.Count + ")", null, () => Paste(before), clip.Count > 0);
            m.Items.Add(new Separator());
            add("Move left", null, () => MoveUnits(Selected.ToList(), Math.Max(0, before - 1)), before > 0);
            add("Move right", null, () => MoveUnits(Selected.ToList(), Math.Min(shown.Units.Count, after + 1)), after < shown.Units.Count);
            add("Reverse whole rake", null, Reverse, true);
            add("Select all", "Ctrl+A", () => { Selected.Clear(); for (int k = 0; k < shown.Units.Count; k++) Selected.Add(k); Paint(); }, true);
            m.Items.Add(new Separator());
            add("Undo", "Ctrl+Z", Undo, undo.Count > 0);
            add("Redo", "Ctrl+Y", Redo, redo.Count > 0);
            return m;
        }

        /// <summary>Test aid: the right-click menu of a unit, opened, so it can be pictured.</summary>
        public ContextMenu OpenMenuForTest(int idx)
        {
            if (shown == null || idx >= shown.Units.Count) return null;
            ContextMenu m = Menu(idx);
            m.PlacementTarget = this;
            m.IsOpen = true;
            return m;
        }

        void OpenMenu(Border cell, int idx)
        {
            if (!Editable || shown == null) return;
            if (!Selected.Contains(idx)) { Select(idx); if (UnitClicked != null) UnitClicked(idx); }
            ContextMenu m = Menu(idx);
            m.PlacementTarget = cell;
            m.IsOpen = true;
        }

        void Unused()
        {
        }

        int InsertIndexAt(Point p)
        {
            double x = 0;
            for (int k = 0; k < cells.Count; k++)
            {
                double w = cells[k].ActualWidth + cells[k].Margin.Left + cells[k].Margin.Right;
                if (p.X < x + w / 2) return k;
                x += w;
            }
            return cells.Count;
        }

        public void Show(Consist c, Library lib)
        {
            row.Children.Clear(); cells.Clear();
            if (!ReferenceEquals(c, shown)) ResetHistory();
            shown = c; shownLib = lib;
            if (c == null) { info.Text = ""; Numbers = new string[0]; Selected.Clear(); return; }
            double total = 0, mass = 0; int missing = 0;
            List<string> cats = new List<string>();
            List<Stock> stock = new List<Stock>();
            for (int i = 0; i < c.Units.Count; i++)
            {
                ConsistUnit u = c.Units[i];
                Stock s = lib.Resolve(u);
                stock.Add(s);
                cats.Add(s != null ? s.Category : (u.IsEngine ? Cat.Loco : Classifier.Category(u.File ?? "", u.Folder ?? "", "", false, "")));
            }
            Numbers = Cat.Numbers(cats);
            for (int i = 0; i < c.Units.Count; i++)
            {
                ConsistUnit u = c.Units[i];
                Stock s = stock[i];
                bool ok = s != null || lib.Exists(u);
                if (!ok) missing++;
                double len = s != null && s.Length > 1 ? s.Length : 22;
                total += len;
                if (s != null) mass += s.MassT;
                Border cell = Cell(i, u, s, cats[i], len, ok);
                row.Children.Add(cell);
                cells.Add(cell);
                if (c.Units.Count < 60) Theme.FadeIn(cell, 200, 0, Math.Min(500, i * 14));
            }
            Selected.RemoveWhere(k => k >= c.Units.Count);
            int locos = c.Units.Count(u => u.IsEngine);
            info.Text = c.Units.Count + " units  ·  " + locos + " loco" + (locos == 1 ? "" : "s") + " + " + (c.Units.Count - locos) + " coaches  ·  " + total.ToString("0") + " m" + (mass > 0 ? "  ·  " + mass.ToString("0") + " t" : "") + (missing > 0 ? "  ·  " + missing + " MISSING" : "") + "      Ctrl+wheel: zoom · drag on empty space: select several";
            info.Foreground = missing > 0 ? Theme.B("#FFB547") : Theme.B("#8FB3C7");
            Select(SelectedIndex < c.Units.Count ? SelectedIndex : -1, true);
        }

        Border Cell(int i, ConsistUnit u, Stock s, string cat, double len, bool ok)
        {
            double w = Math.Max(30, len * Scale);
            double boxH = 4.9 * Scale;
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(boxH) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            // coach number pill
            Border pill = new Border
            {
                CornerRadius = new CornerRadius(8), Padding = new Thickness(6, 0, 6, 1), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 3),
                Background = ok ? Theme.CategoryBrush(cat) : Theme.B("#7A2235"),
                Child = new TextBlock { Text = ok ? (i < Numbers.Length ? Numbers[i] : cat) : "MISSING", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = Brushes.White }
            };
            g.Children.Add(pill);
            // picture (real side view) or silhouette fallback while it renders
            Grid pic = new Grid { Width = w, VerticalAlignment = VerticalAlignment.Bottom };
            Grid.SetRow(pic, 1);
            pic.Children.Add(Silhouette(u, cat, w, ok));
            g.Children.Add(pic);
            if (ok && s != null)
            {
                Action<BitmapSource> put = b =>
                {
                    if (b == null) return;
                    double iw = b.PixelWidth / Thumbs.PxPerM * Scale, ih = b.PixelHeight / Thumbs.PxPerM * Scale;
                    Image img = new Image { Source = b, Width = iw, Height = Math.Min(ih, boxH), Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, IsHitTestVisible = false };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    if (u.Flip) { img.RenderTransformOrigin = new Point(0.5, 0.5); img.RenderTransform = new ScaleTransform(-1, 1); }
                    pic.Width = Math.Max(w, iw);
                    pic.Children.Clear();
                    pic.Children.Add(img);
                };
                BitmapSource now = Thumbs.Peek(s);
                if (now != null) put(now); else Thumbs.Get(s, put);
            }
            TextBlock num = new TextBlock { Text = (i + 1).ToString() + (u.Flip ? "  ⇄" : ""), FontSize = 10.5, Foreground = Theme.B("#6F93A8"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
            Grid.SetRow(num, 2);
            g.Children.Add(num);
            Border cell = new Border { Child = g, Margin = new Thickness(1, 0, 1, 0), Padding = new Thickness(3, 2, 3, 2), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1.5), BorderBrush = Brushes.Transparent, Background = Brushes.Transparent, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Bottom };
            cell.ToolTip = (i < Numbers.Length ? Numbers[i] + "  ·  " : "") + (i + 1) + ". " + (u.IsEngine ? "Engine  " : "Wagon  ") + u.File + "\n" + u.Folder + (s != null ? "\n" + Cat.Long(s.Category) + (string.IsNullOrEmpty(s.Family) ? "" : " · " + s.Family) + " · " + s.Length.ToString("0.0") + " m" + (s.MassT > 0 ? " · " + s.MassT.ToString("0.#") + " t" : "") : (ok ? "" : "\nNOT FOUND in TRAINSET")) + (u.Flip ? "\nflipped" : "");
            int idx = i;
            cell.PreviewMouseLeftButtonDown += (o, e) => { downAt = e.GetPosition(this); dragFrom = idx; dragging = false; };
            cell.PreviewMouseMove += (o, e) =>
            {
                if (!AllowReorder || dragFrom != idx || e.LeftButton != MouseButtonState.Pressed || dragging) return;
                Point p = e.GetPosition(this);
                if (Math.Abs(p.X - downAt.X) < 10) return;
                dragging = true;
                if (!Selected.Contains(idx)) { Selected.Clear(); Selected.Add(idx); SelectedIndex = idx; Paint(); }
                DragDrop.DoDragDrop(cell, new DataObject("cm-strip", idx), DragDropEffects.Move);
                dragging = false; dragFrom = -1;
            };
            cell.MouseLeftButtonUp += (o, e) =>
            {
                if (dragging) return;
                dragFrom = -1;
                ModifierKeys m = Keyboard.Modifiers;
                if ((m & ModifierKeys.Control) != 0) { if (!Selected.Remove(idx)) Selected.Add(idx); SelectedIndex = idx; Paint(); }
                else if ((m & ModifierKeys.Shift) != 0 && SelectedIndex >= 0) { int a = Math.Min(SelectedIndex, idx), b = Math.Max(SelectedIndex, idx); for (int k = a; k <= b; k++) Selected.Add(k); Paint(); }
                else Select(idx);
                if (UnitClicked != null) UnitClicked(idx);
                if (SelectionChanged != null) SelectionChanged();
                e.Handled = true;
            };
            cell.MouseRightButtonUp += (o, e) => { OpenMenu(cell, idx); e.Handled = true; };
            cell.MouseEnter += delegate { if (!Selected.Contains(idx)) cell.Background = Theme.B("#10283A"); };
            cell.MouseLeave += delegate { if (!Selected.Contains(idx)) cell.Background = Brushes.Transparent; };
            return cell;
        }

        static UIElement Silhouette(ConsistUnit u, string cat, double w, bool ok)
        {
            Brush body = ok ? Theme.CategoryBrush(cat) : Theme.B("#5A2230");
            Grid g = new Grid { Width = w, Height = 34, VerticalAlignment = VerticalAlignment.Bottom, Opacity = 0.55 };
            g.Children.Add(new Border { Height = 26, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(1, 0, 1, 0), Background = body, CornerRadius = u.IsEngine ? new CornerRadius(u.Flip ? 2 : 9, u.Flip ? 9 : 2, 2, 2) : new CornerRadius(4) });
            g.Children.Add(new Border { Width = 14, Height = 5, CornerRadius = new CornerRadius(2), Background = Theme.B("#2A3A48"), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(w * 0.12, 0, 0, 1) });
            g.Children.Add(new Border { Width = 14, Height = 5, CornerRadius = new CornerRadius(2), Background = Theme.B("#2A3A48"), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, w * 0.12, 1) });
            return g;
        }

        public void Select(int i) { Select(i, false); }

        void Select(int i, bool keepMulti)
        {
            SelectedIndex = i;
            if (!keepMulti || Selected.Count <= 1) { Selected.Clear(); if (i >= 0) Selected.Add(i); }
            Paint();
            if (i >= 0 && i < cells.Count) cells[i].BringIntoView();
        }

        void Paint()
        {
            for (int k = 0; k < cells.Count; k++)
            {
                bool on = Selected.Contains(k);
                cells[k].BorderBrush = on ? Theme.B("#00C8FF") : Brushes.Transparent;
                cells[k].Background = on ? new SolidColorBrush(Color.FromArgb(70, 0, 150, 230)) : Brushes.Transparent;
                cells[k].Effect = on ? new System.Windows.Media.Effects.DropShadowEffect { Color = Theme.C("#00B2FF"), BlurRadius = 14, ShadowDepth = 0, Opacity = 0.7 } : null;
            }
        }
    }
}

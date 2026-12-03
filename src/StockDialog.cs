using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ConsistMaker
{
    /// <summary>Modal chooser for a loco or coach: search, Locos / Coaches / All, real side pictures, and a count.</summary>
    public class StockDialog : Window
    {
        readonly Library lib;
        readonly SearchBox search = new SearchBox("Search locos and coaches…  (name, folder, class: 3A, SL, EOG, LHB…)");
        readonly ListBox list = new ListBox();
        readonly Image pic = new Image { Height = 70, Stretch = Stretch.Uniform, Margin = new Thickness(0, 6, 0, 6) };
        readonly TextBlock picText = new TextBlock { Foreground = Theme.B("#8FB3C7"), FontSize = 12, TextWrapping = TextWrapping.Wrap };
        readonly TextBox count = new TextBox { Text = "1", Width = 60 };
        string kind = "all";
        
        public Stock Result;
        public int Count = 1;

        public static Stock Pick(Window owner, Library lib, string title, bool engine, bool askCount, out int n)
        {
            StockDialog d = new StockDialog(lib, title, engine ? "loco" : "coach", askCount) { Owner = owner };
            n = 1;
            if (d.ShowDialog() != true) return null;
            n = d.Count;
            return d.Result;
        }

        StockDialog(Library lib, string title, string startKind, bool askCount)
        {
            this.lib = lib;
            Title = title;
            Width = 720; Height = 640;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = Theme.B("#0B1622");
            Foreground = Brushes.White;
            FontFamily = Theme.UiFont;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.CanResizeWithGrip;
            SourceInitialized += delegate { Theme.DarkTitle(this); };
            Grid g = new Grid { Margin = new Thickness(16) };
            for (int i = 0; i < 5; i++) g.RowDefinitions.Add(new RowDefinition { Height = i == 2 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            g.Children.Add(Theme.H(title));
            StackPanel top = new StackPanel { Margin = new Thickness(0, 6, 0, 8) };
            top.Children.Add(search);
            WrapPanel kp = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            foreach (string[] k in new[] { new[] { "loco", "Locos" }, new[] { "coach", "Coaches" }, new[] { "freight", "Freight" }, new[] { "all", "All" } })
            {
                string key = k[0];
                RadioButton b = Theme.Seg(k[1], "stockkind", key == startKind);
                b.Checked += delegate { kind = key; if (IsLoaded) Fill(); };
                kp.Children.Add(b);
            }
            top.Children.Add(kp);
            Grid.SetRow(top, 1); g.Children.Add(top);
            list.ItemTemplate = StockPicker.StockTemplate();
            list.Background = Theme.B("#0E1C2A");
            list.BorderBrush = Theme.B("#18465A");
            Grid.SetRow(list, 2); g.Children.Add(list);
            StackPanel info = new StackPanel();
            info.Children.Add(pic); info.Children.Add(picText);
            Grid.SetRow(info, 3); g.Children.Add(info);
            StackPanel bottom = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            if (askCount)
            {
                bottom.Children.Add(new TextBlock { Text = "How many", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), Foreground = Theme.B("#8FB3C7") });
                bottom.Children.Add(count);
                count.Margin = new Thickness(0, 0, 16, 0);
            }
            Button ok = Theme.Btn("Use this", delegate { Accept(); }, "Primary");
            Button cancel = Theme.Btn("Cancel", delegate { DialogResult = false; });
            cancel.Margin = new Thickness(8, 0, 0, 0);
            bottom.Children.Add(ok); bottom.Children.Add(cancel);
            Grid.SetRow(bottom, 4); g.Children.Add(bottom);
            Content = g;
            kind = startKind;
            search.Changed += delegate { Fill(); };
            list.SelectionChanged += delegate { ShowPick(list.SelectedItem as Stock); };
            list.MouseDoubleClick += delegate { if (list.SelectedItem is Stock) Accept(); };
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) { DialogResult = false; e.Handled = true; }
                else if (e.Key == Key.Enter && list.SelectedItem is Stock) { Accept(); e.Handled = true; }
                else if (e.Key == Key.Down && search.Box.IsKeyboardFocusWithin && list.Items.Count > 0) { list.SelectedIndex = Math.Min(list.Items.Count - 1, list.SelectedIndex + 1); list.ScrollIntoView(list.SelectedItem); e.Handled = true; }
                else if (e.Key == Key.Up && search.Box.IsKeyboardFocusWithin && list.Items.Count > 0) { list.SelectedIndex = Math.Max(0, list.SelectedIndex - 1); list.ScrollIntoView(list.SelectedItem); e.Handled = true; }
            };
            Loaded += delegate { Fill(); search.Box.Focus(); };
        }

        void Fill()
        {
            IEnumerable<Stock> src = lib.All;
            if (kind == "loco") src = src.Where(s => s.Kind == StockKind.Loco);
            else if (kind == "coach") src = src.Where(s => s.Kind == StockKind.Coach);
            else if (kind == "freight") src = src.Where(s => s.Kind == StockKind.Freight || s.Kind == StockKind.Other);
            string q = search.Text;
            List<Stock> r = src.Where(s => SearchBox.Match(s.Search, q)).OrderBy(s => s.Kind).ThenBy(s => s.Category).ThenBy(s => s.File).ToList();
            list.ItemsSource = r;
            if (r.Count > 0) list.SelectedIndex = 0;
        }

        void ShowPick(Stock s)
        {
            pic.Source = null;
            if (s == null) { picText.Text = ""; return; }
            picText.Text = s.File + "  ·  " + s.Folder + "  ·  " + Cat.Long(s.Category) + (string.IsNullOrEmpty(s.Family) ? "" : "  ·  " + s.Family) + "  ·  " + s.Length.ToString("0.0") + " m" + (s.MassT > 0 ? "  ·  " + s.MassT.ToString("0.#") + " t" : "") + (s.PowerKW > 0 ? "  ·  " + s.PowerKW.ToString("0") + " kW" : "");
            Stock want = s;
            Thumbs.Get(s, b => { if (list.SelectedItem == want) pic.Source = b; });
        }

        void Accept()
        {
            Stock s = list.SelectedItem as Stock;
            if (s == null) return;
            int n;
            if (!int.TryParse(count.Text.Trim(), out n) || n < 1) n = 1;
            Count = Math.Min(50, n);
            Result = s;
            DialogResult = true;
        }
    }
}

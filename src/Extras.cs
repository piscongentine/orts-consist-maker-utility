// ORTS Consist Maker Utility - extras: consist stats + checks, favourites / recent, coach chart PNG, packs (zip), compare.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ConsistMaker
{
    // ------------------------------------------------------------------ stats and checks
    public class ConsistStats
    {
        public int Units, Locos, Coaches, Freight, Missing, Lhb, Icf;
        public double LengthM, MassT, PowerKW, SpeedKmh;
        public List<string> Warnings = new List<string>();
        public List<string> Good = new List<string>();

        public double KwPerT { get { return MassT > 0 ? PowerKW / MassT : 0; } }

        public static ConsistStats Of(Consist c, Library lib)
        {
            ConsistStats s = new ConsistStats();
            List<Stock> st = c.Units.Select(u => lib.Resolve(u)).ToList();
            s.Units = c.Units.Count;
            double minSpeed = 0;
            for (int i = 0; i < st.Count; i++)
            {
                Stock k = st[i];
                if (k == null) { s.Missing++; s.LengthM += 22; continue; }
                s.LengthM += k.Length; s.MassT += k.MassT;
                if (k.Kind == StockKind.Loco) { s.Locos++; s.PowerKW += k.PowerKW; if (k.MaxSpeed > 0) minSpeed = minSpeed <= 0 ? k.MaxSpeed : Math.Min(minSpeed, k.MaxSpeed); }
                else if (k.Kind == StockKind.Freight) s.Freight++;
                else s.Coaches++;
                if (k.Kind != StockKind.Loco && k.Family == "LHB") s.Lhb++;
                if (k.Kind != StockKind.Loco && k.Family == "ICF") s.Icf++;
            }
            s.SpeedKmh = (c.MaxVelocity > 0 ? c.MaxVelocity : minSpeed) * 3.6;

            if (s.Missing > 0) s.Warnings.Add(s.Missing + " missing unit" + (s.Missing == 1 ? "" : "s") + " (not in TRAINSET)");
            if (s.Lhb > 0 && s.Icf > 0) s.Warnings.Add("Mixed LHB and ICF coaches (" + s.Lhb + " LHB, " + s.Icf + " ICF): couplers differ in real life");
            if (s.Units > 0 && s.Locos == 0 && !st.Any(k => k != null && k.Category == Cat.POWER)) s.Warnings.Add("No loco and no power car: the train cannot move (fine for a static)");
            if (st.Count > 0 && st[0] != null && st[0].Kind != StockKind.Loco && s.Locos > 0) s.Warnings.Add("The first unit is not a loco: the loco is not at the front");
            List<Stock> pax = st.Where(k => k != null && k.Kind == StockKind.Coach).ToList();
            if (pax.Count >= 6)
            {
                Stock firstCoach = st.FirstOrDefault(k => k != null && k.Kind != StockKind.Loco), lastCoach = st.LastOrDefault(k => k != null);
                Func<Stock, bool> endCar = k => k != null && (k.Category == Cat.EOG || k.Category == Cat.SLR || k.Category == Cat.LUG || k.Category == Cat.POWER);
                if (!endCar(firstCoach) || !endCar(lastCoach)) s.Warnings.Add("Passenger rake without an EOG / SLR at both ends");
                else s.Good.Add("EOG / SLR at both ends");
            }
            if (s.Locos > 0 && s.MassT > 0 && s.KwPerT < 3 && s.Freight == 0) s.Warnings.Add("Under-powered: " + s.KwPerT.ToString("0.0") + " kW/t (a passenger train likes 6+)");
            if (s.LengthM > 700) s.Warnings.Add("Longer than 700 m: few Indian platforms take it");
            if (s.Missing == 0 && s.Units > 0) s.Good.Add("All units found");
            return s;
        }

        public static Border Chip(string text, string fg, string bg, string border)
        {
            return new Border
            {
                CornerRadius = new CornerRadius(11), Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 6, 6),
                Background = Theme.B(bg), BorderBrush = Theme.B(border), BorderThickness = new Thickness(1),
                Child = new TextBlock { Text = text, FontFamily = Theme.SmallFont, Foreground = Theme.B(fg), FontSize = 11.5 }
            };
        }

        /// <summary>Fills a wrap panel with stat chips, then warnings (red) and passes (green).</summary>
        public void Fill(Panel p, List<UsageIndex.Use> uses)
        {
            p.Children.Clear();
            p.Children.Add(Chip(LengthM.ToString("0") + " m", "#22D3FF", "#0F2436", "#1E4466"));
            p.Children.Add(Chip(MassT.ToString("0") + " t", "#22D3FF", "#0F2436", "#1E4466"));
            if (PowerKW > 0) p.Children.Add(Chip((PowerKW / 1000).ToString("0.0") + " MW  ·  " + KwPerT.ToString("0.0") + " kW/t", "#22D3FF", "#0F2436", "#1E4466"));
            if (SpeedKmh > 0) p.Children.Add(Chip("max " + SpeedKmh.ToString("0") + " km/h", "#22D3FF", "#0F2436", "#1E4466"));
            p.Children.Add(Chip(Locos + " loco  ·  " + Coaches + " coach" + (Freight > 0 ? "  ·  " + Freight + " wagon" : ""), "#B9CFE2", "#0F2436", "#1E4466"));
            if (Lhb + Icf > 0) p.Children.Add(Chip(Lhb > 0 && Icf > 0 ? "LHB " + Lhb + " / ICF " + Icf : (Lhb > 0 ? "LHB" : "ICF"), "#B9CFE2", "#0F2436", "#1E4466"));
            if (uses != null) p.Children.Add(Chip(uses.Count == 0 ? "not used by any activity" : "used by " + uses.Count + " service" + (uses.Count == 1 ? "" : "s"), "#C9A6FF", "#1E1536", "#4B2D7F"));
            foreach (string w in Warnings) p.Children.Add(Chip("⚠ " + w, "#FFB3C6", "#3A1D2B", "#7A2E4A"));
            foreach (string g in Good) p.Children.Add(Chip("✓ " + g, "#8FF0B5", "#10291F", "#1F5C3F"));
        }
    }

    // ------------------------------------------------------------------ favourites and recent
    public static class Favs
    {
        static string FilePath { get { return Path.Combine(Settings.Dir, "favourites.txt"); } }
        static HashSet<string> fav; static List<string> recent;

        static void Load()
        {
            if (fav != null) return;
            fav = new HashSet<string>(StringComparer.OrdinalIgnoreCase); recent = new List<string>();
            try
            {
                if (File.Exists(FilePath))
                    foreach (string l in File.ReadAllLines(FilePath))
                    {
                        if (l.StartsWith("F|")) fav.Add(l.Substring(2));
                        else if (l.StartsWith("R|")) recent.Add(l.Substring(2));
                    }
            }
            catch { }
        }

        static void Save()
        {
            try { Directory.CreateDirectory(Settings.Dir); File.WriteAllLines(FilePath, fav.Select(f => "F|" + f).Concat(recent.Select(r => "R|" + r)).ToArray()); } catch { }
        }

        public static bool IsFav(string path) { Load(); return path != null && fav.Contains(path); }
        public static void Toggle(string path) { Load(); if (path == null) return; if (!fav.Remove(path)) fav.Add(path); Save(); }
        public static List<string> Recent { get { Load(); return recent.ToList(); } }
        public static void Touch(string path)
        {
            Load(); if (path == null) return;
            recent.RemoveAll(r => string.Equals(r, path, StringComparison.OrdinalIgnoreCase));
            recent.Insert(0, path);
            if (recent.Count > 15) recent.RemoveRange(15, recent.Count - 15);
            Save();
        }
    }

    // ------------------------------------------------------------------ coach position chart PNG
    public static class ChartExport
    {
        /// <summary>Renders a coach position chart (pictures, coach numbers, positions, stats) and saves it as PNG. done(ok) runs on the UI thread.</summary>
        public static void Save(Consist c, Library lib, string file, Action<bool> done)
        {
            List<Stock> st = c.Units.Select(u => lib.Resolve(u)).ToList();
            BitmapSource[] pics = new BitmapSource[st.Count];
            int left = st.Count;
            if (left == 0) { done(false); return; }
            for (int i = 0; i < st.Count; i++)
            {
                int k = i;
                if (st[k] == null) { if (--left == 0) done(Draw(c, lib, st, pics, file)); continue; }
                Thumbs.Get(st[k], b => { pics[k] = b; if (--left == 0) done(Draw(c, lib, st, pics, file)); });
            }
        }

        static bool Draw(Consist c, Library lib, List<Stock> st, BitmapSource[] pics, string file)
        {
            try
            {
                const double px = 11, unitH = 74, top = 110, gap = 6, pad = 40;
                string[] nums = Cat.Numbers(st.Select(s => s == null ? "?" : (s.Kind == StockKind.Loco ? Cat.Loco : s.Category)).ToList());
                double[] w = st.Select(s => Math.Max(60, (s != null && s.Length > 0 ? s.Length : 22) * px)).ToArray();
                // wrap into rows so long rakes stay readable
                double maxRow = 2800; List<List<int>> rows = new List<List<int>> { new List<int>() }; double x = 0;
                for (int i = 0; i < st.Count; i++) { if (x + w[i] > maxRow && rows[rows.Count - 1].Count > 0) { rows.Add(new List<int>()); x = 0; } rows[rows.Count - 1].Add(i); x += w[i] + gap; }
                double W = Math.Min(maxRow, w.Sum() + gap * st.Count) + pad * 2, rowH = unitH + 70, H = top + rows.Count * rowH + 60;
                DrawingVisual dv = new DrawingVisual();
                using (DrawingContext dc = dv.RenderOpen())
                {
                    dc.DrawRectangle(new LinearGradientBrush(Theme.C("#0A1424"), Theme.C("#050B16"), 90), null, new Rect(0, 0, W, H));
                    Typeface head = new Typeface(Theme.DisplayFont, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), ui = new Typeface(Theme.UiFont, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
                    Func<string, Typeface, double, Brush, FormattedText> T = (t, f, sz, b) => new FormattedText(t, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, f, sz, b, 1.0);
                    dc.DrawText(T(c.Title, head, 30, Brushes.White), new Point(pad, 26));
                    ConsistStats s = ConsistStats.Of(c, lib);
                    dc.DrawText(T("Coach position chart  ·  " + s.Units + " units  ·  " + s.LengthM.ToString("0") + " m  ·  " + s.MassT.ToString("0") + " t" + (s.SpeedKmh > 0 ? "  ·  max " + s.SpeedKmh.ToString("0") + " km/h" : "") + "   →  direction of travel", ui, 15, Theme.B("#8FB3C7")), new Point(pad, 68));
                    for (int r = 0; r < rows.Count; r++)
                    {
                        double y = top + r * rowH + 26; x = pad;
                        dc.DrawRectangle(Theme.B("#1E6FA0"), null, new Rect(pad, y + unitH + 2, W - pad * 2, 2));
                        foreach (int i in rows[r])
                        {
                            Rect box = new Rect(x, y, w[i], unitH);
                            if (pics[i] != null)
                            {
                                double sc = Math.Min(box.Width / pics[i].PixelWidth, box.Height / pics[i].PixelHeight);
                                double iw = pics[i].PixelWidth * sc, ih = pics[i].PixelHeight * sc;
                                dc.PushTransform(new ScaleTransform(c.Units[i].Flip ? -1 : 1, 1, box.X + box.Width / 2, 0));
                                dc.DrawImage(pics[i], new Rect(box.X + (box.Width - iw) / 2, box.Bottom - ih, iw, ih));
                                dc.Pop();
                            }
                            else dc.DrawRoundedRectangle(Theme.B(st[i] == null ? "#3A1D2B" : "#1A2D45"), null, new Rect(box.X, box.Y + 14, box.Width, box.Height - 18), 6, 6);
                            string tag = nums[i] ?? "";
                            if (st[i] == null) tag = "MISSING";
                            FormattedText ft = T(tag, head, 14, Brushes.White);
                            Rect pill = new Rect(box.X + box.Width / 2 - ft.Width / 2 - 9, y - 24, ft.Width + 18, 20);
                            dc.DrawRoundedRectangle(st[i] == null ? Theme.B("#B0294F") : Theme.CategoryBrush(st[i].Kind == StockKind.Loco ? Cat.Loco : st[i].Category), null, pill, 10, 10);
                            dc.DrawText(ft, new Point(pill.X + 9, pill.Y + 1));
                            FormattedText pos = T((i + 1).ToString(), ui, 12, Theme.B("#6F93AB"));
                            dc.DrawText(pos, new Point(box.X + box.Width / 2 - pos.Width / 2, box.Bottom + 8));
                            x += w[i] + gap;
                        }
                    }
                    dc.DrawText(T("Made with ORTS Consist Maker Utility  ·  by " + AppInfo.Author + "  ·  Made in Bharat", ui, 12, Theme.B("#4F7488")), new Point(pad, H - 34));
                }
                RenderTargetBitmap rtb = new RenderTargetBitmap((int)Math.Ceiling(W), (int)Math.Ceiling(H), 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
                Thumbs.SavePng(rtb, file);
                return true;
            }
            catch (Exception ex) { try { File.AppendAllText(Path.Combine(Settings.Dir, "error.log"), DateTime.Now + "  chart: " + ex + Environment.NewLine); } catch { } return false; }
        }
    }

    // ------------------------------------------------------------------ packs: share consists as one zip
    public static class Packs
    {
        /// <summary>Zip with CONSISTS\*.con, a readme listing the rolling stock each needs, and (optionally) the TRAINSET folders themselves.</summary>
        public static string Export(IList<Consist> cons, Library lib, string zipPath, bool includeStock)
        {
            if (File.Exists(zipPath)) File.Delete(zipPath);
            HashSet<string> folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            StringBuilder readme = new StringBuilder();
            readme.AppendLine("ORTS Consist Maker Utility pack  ·  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            readme.AppendLine("Copy CONSISTS (and TRAINSET if present) into your TRAINS folder, or use Import pack in the Consist manager.");
            readme.AppendLine();
            int missing = 0;
            using (ZipArchive z = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                foreach (Consist c in cons)
                {
                    if (c.Path == null || !File.Exists(c.Path)) continue;
                    z.CreateEntryFromFile(c.Path, "CONSISTS/" + Path.GetFileName(c.Path));
                    readme.AppendLine(c.Title + "  (" + Path.GetFileName(c.Path) + ")");
                    foreach (ConsistUnit u in c.Units)
                    {
                        Stock s = lib.Resolve(u);
                        readme.AppendLine("    TRAINSET\\" + u.Folder + "\\" + u.File + (u.IsEngine ? ".eng" : ".wag") + (s == null ? "    <- MISSING on the maker's PC" : ""));
                        if (s == null) missing++; else folders.Add(u.Folder);
                    }
                    readme.AppendLine();
                }
                if (includeStock)
                    foreach (string f in folders)
                    {
                        string d = Path.Combine(lib.TrainsetFolder, f);
                        if (!Directory.Exists(d)) continue;
                        foreach (string file in Directory.GetFiles(d, "*", SearchOption.AllDirectories))
                            z.CreateEntryFromFile(file, "TRAINSET/" + f + "/" + file.Substring(d.Length + 1).Replace('\\', '/'), CompressionLevel.Optimal);
                    }
                ZipArchiveEntry re = z.CreateEntry("README - required rolling stock.txt");
                using (StreamWriter sw = new StreamWriter(re.Open(), Encoding.UTF8)) sw.Write(readme.ToString());
            }
            return cons.Count + " consist" + (cons.Count == 1 ? "" : "s") + ", " + folders.Count + " stock folder" + (folders.Count == 1 ? "" : "s") + (includeStock ? " included" : " listed") + (missing > 0 ? ", " + missing + " units missing here" : "");
        }

        /// <summary>Unpacks into the TRAINS folder. Existing consists are kept (the new one gets " (imported)"); existing stock files are never overwritten.</summary>
        public static string Import(string zipPath, Library lib, out List<string> newConsists)
        {
            newConsists = new List<string>();
            int cons = 0, stock = 0, skipped = 0;
            using (ZipArchive z = ZipFile.OpenRead(zipPath))
                foreach (ZipArchiveEntry e in z.Entries)
                {
                    if (string.IsNullOrEmpty(e.Name)) continue;
                    string rel = e.FullName.Replace('/', '\\');
                    if (rel.Contains("..")) continue;
                    if (rel.StartsWith("CONSISTS\\", StringComparison.OrdinalIgnoreCase) && rel.EndsWith(".con", StringComparison.OrdinalIgnoreCase))
                    {
                        string dst = Path.Combine(lib.ConsistsFolder, e.Name);
                        if (File.Exists(dst)) dst = Path.Combine(lib.ConsistsFolder, Path.GetFileNameWithoutExtension(e.Name) + " (imported).con");
                        e.ExtractToFile(dst, false); cons++; newConsists.Add(dst);
                    }
                    else if (rel.StartsWith("TRAINSET\\", StringComparison.OrdinalIgnoreCase))
                    {
                        string dst = Path.Combine(lib.TrainsFolder, rel);
                        if (File.Exists(dst)) { skipped++; continue; }
                        Directory.CreateDirectory(Path.GetDirectoryName(dst));
                        e.ExtractToFile(dst, false); stock++;
                    }
                }
            return cons + " consist" + (cons == 1 ? "" : "s") + " and " + stock + " stock file" + (stock == 1 ? "" : "s") + " added" + (skipped > 0 ? " (" + skipped + " stock files you already had were kept)" : "") + ".";
        }
    }

    // ------------------------------------------------------------------ compare two consists
    public static class CompareWindow
    {
        public static void Show(Window owner, Consist a, Consist b, Library lib)
        {
            Window w = new Window { Owner = owner, Title = "Compare consists", Width = 1180, Height = 640, WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Theme.B("#0B1622"), Foreground = Brushes.White, ShowInTaskbar = false };
            w.SourceInitialized += delegate { Theme.DarkTitle(w); };
            StackPanel p = new StackPanel { Margin = new Thickness(18) };
            ConsistStats sa = ConsistStats.Of(a, lib), sb = ConsistStats.Of(b, lib);
            foreach (Tuple<Consist, ConsistStats, string> t in new[] { Tuple.Create(a, sa, "A"), Tuple.Create(b, sb, "B") })
            {
                p.Children.Add(new TextBlock { Text = t.Item3 + "  ·  " + t.Item1.Title, FontFamily = Theme.DisplayFont, FontWeight = FontWeights.SemiBold, FontSize = 18, Margin = new Thickness(0, 6, 0, 4) });
                ConsistStrip s = new ConsistStrip { Height = 150 };
                s.Show(t.Item1, lib);
                p.Children.Add(s);
            }
            Grid g = new Grid { Margin = new Thickness(0, 14, 0, 0) };
            for (int c = 0; c < 4; c++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = c == 0 ? new GridLength(200) : new GridLength(170) });
            string[][] rows =
            {
                new[] { "", "A", "B", "Difference" },
                new[] { "Units", sa.Units.ToString(), sb.Units.ToString(), (sb.Units - sa.Units).ToString("+0;-0;0") },
                new[] { "Length", sa.LengthM.ToString("0") + " m", sb.LengthM.ToString("0") + " m", (sb.LengthM - sa.LengthM).ToString("+0;-0;0") + " m" },
                new[] { "Mass", sa.MassT.ToString("0") + " t", sb.MassT.ToString("0") + " t", (sb.MassT - sa.MassT).ToString("+0;-0;0") + " t" },
                new[] { "Power", (sa.PowerKW / 1000).ToString("0.0") + " MW", (sb.PowerKW / 1000).ToString("0.0") + " MW", ((sb.PowerKW - sa.PowerKW) / 1000).ToString("+0.0;-0.0;0") + " MW" },
                new[] { "kW per tonne", sa.KwPerT.ToString("0.0"), sb.KwPerT.ToString("0.0"), (sb.KwPerT - sa.KwPerT).ToString("+0.0;-0.0;0") },
                new[] { "Max speed", sa.SpeedKmh.ToString("0") + " km/h", sb.SpeedKmh.ToString("0") + " km/h", (sb.SpeedKmh - sa.SpeedKmh).ToString("+0;-0;0") },
                new[] { "LHB / ICF", sa.Lhb + " / " + sa.Icf, sb.Lhb + " / " + sb.Icf, "" },
                new[] { "Missing units", sa.Missing.ToString(), sb.Missing.ToString(), "" },
            };
            for (int r = 0; r < rows.Length; r++)
            {
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                for (int c = 0; c < 4; c++)
                {
                    TextBlock tb = new TextBlock { Text = rows[r][c], Margin = new Thickness(0, 3, 0, 3), Foreground = Theme.B(r == 0 || c == 0 ? "#8FB3C7" : (c == 3 ? "#22D3FF" : "#FFFFFF")), FontWeight = r == 0 ? FontWeights.SemiBold : FontWeights.Normal };
                    Grid.SetRow(tb, r); Grid.SetColumn(tb, c); g.Children.Add(tb);
                }
            }
            p.Children.Add(Theme.Card(g));
            // unit-by-unit differences
            List<string> diffs = new List<string>();
            int n = Math.Max(a.Units.Count, b.Units.Count);
            for (int i = 0; i < n; i++)
            {
                string ua = i < a.Units.Count ? a.Units[i].File : "—", ub = i < b.Units.Count ? b.Units[i].File : "—";
                if (!string.Equals(ua, ub, StringComparison.OrdinalIgnoreCase)) diffs.Add("#" + (i + 1) + "   " + ua + "   →   " + ub);
            }
            p.Children.Add(new TextBlock { Text = diffs.Count == 0 ? "Same units in the same order." : diffs.Count + " positions differ:", Foreground = Theme.B("#8FB3C7"), Margin = new Thickness(0, 12, 0, 4) });
            foreach (string d in diffs.Take(60)) p.Children.Add(new TextBlock { Text = d, FontFamily = Theme.MonoFont, FontSize = 12, Foreground = Theme.B("#B9CFE2") });
            w.Content = new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            w.ShowDialog();
        }
    }
}

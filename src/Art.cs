// ORTS Consist Maker Utility - night train art rendered from the user's own rolling stock (no third-party
// pictures are shipped): Vande Bharat if present, otherwise a loco + coaches. Glow, headlights, light trails.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

namespace ConsistMaker
{
    public static class Art
    {
        const int Version = 7;
        public const int W = 1600, H = 560;

        public static string HomeFile(string key) { return System.IO.Path.Combine(Settings.Dir, "Art", "home_" + key + "_v" + Version + ".png"); }
        public static string SideFile(string key) { return System.IO.Path.Combine(Settings.Dir, "Art", "side_" + key + "_v" + Version + ".png"); }

        /// <summary>The units to draw: Vande Bharat driving car + chair cars, else the fastest electric loco + LHB coaches.</summary>
        public static List<Stock> Pick(Library lib)
        {
            List<Stock> r = new List<Stock>();
            Func<string, Stock> byFile = f => lib.All.FirstOrDefault(s => s.File.Equals(f, StringComparison.OrdinalIgnoreCase) && s.ShapePath != null && File.Exists(s.ShapePath));
            Stock dc = byFile("vbdc");
            if (dc != null)
            {
                r.Add(dc);
                foreach (string f in new[] { "vbcc", "vbPowerCar1", "vbcc3", "vbPowerCar2" }) { Stock s = byFile(f); if (s != null) r.Add(s); }
                if (r.Count >= 3) return r;
                r.Clear();
            }
            Stock loco = lib.Locos.Where(s => !s.IsAI && s.ShapePath != null && File.Exists(s.ShapePath) && s.File.ToUpperInvariant().Contains("WAP7")).FirstOrDefault()
                      ?? lib.Locos.FirstOrDefault(s => !s.IsAI && s.ShapePath != null && File.Exists(s.ShapePath));
            if (loco == null) return r;
            r.Add(loco);
            foreach (Stock c in lib.Coaches.Where(s => s.Family == "LHB" && s.ShapePath != null && File.Exists(s.ShapePath) && s.Category != Cat.EOG).Take(4)) r.Add(c);
            return r;
        }

        /// <summary>Home banner: a loco-hauled Rajdhani / Tejas rake (WAP-7 + LHB Tejas-Rajdhani coaches), else any loco + LHB.</summary>
        public static List<Stock> PickHome(Library lib)
        {
            List<Stock> r = new List<Stock>();
            Func<Stock, bool> ok = s => s.ShapePath != null && File.Exists(s.ShapePath);
            Stock loco = lib.Locos.Where(s => !s.IsAI && ok(s) && s.Kind == StockKind.Loco && Regex.IsMatch(s.File + " " + s.Folder, "WAP.?7", RegexOptions.IgnoreCase)).OrderBy(s => s.Folder.ToUpperInvariant().Contains("AB") ? 1 : 0).FirstOrDefault()
                      ?? lib.Locos.FirstOrDefault(s => !s.IsAI && ok(s) && s.Kind == StockKind.Loco);
            if (loco == null) return r;
            r.Add(loco);
            List<Stock> raj = lib.Coaches.Where(s => ok(s) && Regex.IsMatch(s.Folder + " " + s.File, "TEJAS|RAJDHANI", RegexOptions.IgnoreCase) && s.Family == "LHB" && s.Category != Cat.EOG).ToList();
            string[] order = { "AC1", "AC2", "AC3", "AC3", "PANTRY", "AC3" };
            foreach (string o in order)
            {
                Stock c = raj.FirstOrDefault(x => x.File.ToUpperInvariant().EndsWith(o));
                if (c != null) r.Add(c);
            }
            if (r.Count < 4) foreach (Stock c in raj.Take(5 - r.Count)) r.Add(c);
            if (r.Count < 4) foreach (Stock c in lib.Coaches.Where(s => s.Family == "LHB" && ok(s) && s.Category != Cat.EOG).Take(5 - r.Count)) r.Add(c);
            return r;
        }

        public static string KeyOf(List<Stock> units) { return units.Count == 0 ? "none" : units[0].File.ToLowerInvariant().Replace(' ', '_'); }

        /// <summary>Gets (or renders once, on the background render thread) the home and sidebar pictures. done runs on the UI thread.</summary>
        public static void Get(Library lib, Action<BitmapSource, BitmapSource> done)
        {
            List<Stock> hu = PickHome(lib), su = Pick(lib);
            if (su.Count == 0) su = hu;
            if (hu.Count == 0) hu = su;
            if (hu.Count == 0) { done(null, null); return; }
            string hk = KeyOf(hu), sk = KeyOf(su);
            System.Windows.Threading.Dispatcher ui = System.Windows.Threading.Dispatcher.CurrentDispatcher;
            ThreadPool.QueueUserWorkItem(delegate
            {
                BitmapSource h = Load(HomeFile(hk)), s = Load(SideFile(sk));
                if (h != null && s != null) { ui.BeginInvoke(new Action(() => done(h, s))); return; }
                Thumbs.Run(() =>
                {
                    BitmapSource hh = h, ss = s, tmp;
                    try
                    {
                        if (hh == null) { Render(hu, out hh, out tmp); if (hh != null) Thumbs.SavePng(hh, HomeFile(hk)); }
                        if (ss == null) { Render(su, out tmp, out ss); if (ss != null) Thumbs.SavePng(ss, SideFile(sk)); }
                    }
                    catch (Exception ex) { try { File.AppendAllText(System.IO.Path.Combine(Settings.Dir, "error.log"), DateTime.Now + "  art: " + ex + Environment.NewLine); } catch { } }
                    ui.BeginInvoke(new Action(() => done(hh, ss)));
                });
            });
        }

        // world-space vertices of a model (applies nested transforms)
        static void Collect(Model3D m, Matrix3D parent, List<Point3D> pts)
        {
            Matrix3D mx = m.Transform != null ? m.Transform.Value * parent : parent;
            Model3DGroup g = m as Model3DGroup;
            if (g != null) { foreach (Model3D c in g.Children) Collect(c, mx, pts); return; }
            GeometryModel3D gm = m as GeometryModel3D;
            MeshGeometry3D mesh = gm != null ? gm.Geometry as MeshGeometry3D : null;
            if (mesh == null) return;
            foreach (Point3D p in mesh.Positions) pts.Add(mx.Transform(p));
        }

        /// <summary>Head-lamp points on the real nose surface: the front-most vertex in each lamp band.</summary>
        static List<Point3D> Lamps(Model3D lead, bool selfPropelled, double height)
        {
            List<Point3D> pts = new List<Point3D>();
            Collect(lead, Matrix3D.Identity, pts);
            List<Point3D> r = new List<Point3D>();
            if (pts.Count == 0) return r;
            // bands (x centre, y centre): Vande Bharat lamps sit low beside the coupler fairing; a loco has twin roof lamps + two marker lamps
            double[][] bands = selfPropelled
                ? new[] { new[] { -1.0, 2.0 }, new[] { 1.0, 2.0 } }
                : new[] { new[] { -0.17, 2.45 }, new[] { 0.17, 2.45 }, new[] { -0.28, 4.05 }, new[] { 0.28, 4.05 } };
            foreach (double[] b in bands)
            {
                List<Point3D> near = pts.Where(p => Math.Abs(p.X - b[0]) < 0.4 && Math.Abs(p.Y - b[1]) < 0.35).ToList();
                if (near.Count == 0) continue;
                double z = near.Min(p => p.Z);
                r.Add(new Point3D(b[0], b[1], z - 0.04));
            }
            return r;
        }

        static BitmapSource Load(string f)
        {
            try
            {
                if (!File.Exists(f)) return null;
                BitmapImage b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.UriSource = new Uri(f); b.EndInit(); b.Freeze();
                return b;
            }
            catch { return null; }
        }

        static GeometryModel3D Box(Point3D a, Point3D b, Material m)
        {
            MeshGeometry3D g = new MeshGeometry3D();
            double x0 = Math.Min(a.X, b.X), x1 = Math.Max(a.X, b.X), y0 = Math.Min(a.Y, b.Y), y1 = Math.Max(a.Y, b.Y), z0 = Math.Min(a.Z, b.Z), z1 = Math.Max(a.Z, b.Z);
            Point3D[] p = { new Point3D(x0, y0, z0), new Point3D(x1, y0, z0), new Point3D(x1, y1, z0), new Point3D(x0, y1, z0), new Point3D(x0, y0, z1), new Point3D(x1, y0, z1), new Point3D(x1, y1, z1), new Point3D(x0, y1, z1) };
            foreach (Point3D q in p) g.Positions.Add(q);
            int[] idx = { 0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7, 0, 1, 5, 0, 5, 4, 3, 7, 6, 3, 6, 2, 0, 4, 7, 0, 7, 3, 1, 2, 6, 1, 6, 5 };
            foreach (int i in idx) g.TriangleIndices.Add(i);
            return new GeometryModel3D(g, m) { BackMaterial = m };
        }

        /// <summary>Renders the scene (STA thread). home = wide banner, side = sidebar crop around the front.</summary>
        public static void Render(List<Stock> units, out BitmapSource home, out BitmapSource side)
        {
            home = null; side = null;
            Model3DGroup train = new Model3DGroup();
            double z = 0, frontZ = 0, height = 4;
            bool first = true; Model3D lead = null; bool selfProp = false;
            for (int i = 0; i < units.Count; i++)
            {
                Rect3D bb;
                Model3DGroup m = Preview3D.Build(units[i].ShapePath, CancellationToken.None, out bb);
                if (m == null || bb.IsEmpty) continue;
                double len = bb.SizeZ;
                // after the Z mirror the front of a vehicle is at -Z: place units one behind the other along +Z
                // the leading driving car is turned so its nose leads (its cab is at the far end of the model)
                bool turn = i == 0 && units[i].File.StartsWith("vbdc", StringComparison.OrdinalIgnoreCase);
                Transform3DGroup tg = new Transform3DGroup();
                if (turn) { tg.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), 180))); tg.Children.Add(new TranslateTransform3D(0, 0, z + bb.Z + bb.SizeZ)); }
                else tg.Children.Add(new TranslateTransform3D(0, 0, z - bb.Z));
                Model3DGroup holder = new Model3DGroup { Transform = tg };
                holder.Children.Add(m);
                train.Children.Add(holder);
                if (first) { frontZ = z; height = bb.SizeY; first = false; lead = holder; selfProp = turn; }
                z += len + 0.4;
            }
            if (first) return;

            // ---- 3D scene: night lighting, track with glowing rails and light trails
            Model3DGroup root = new Model3DGroup();
            root.Children.Add(new AmbientLight(Color.FromRgb(58, 66, 92)));
            root.Children.Add(new DirectionalLight(Color.FromRgb(105, 125, 170), new Vector3D(0.6, -0.8, 0.3)));
            root.Children.Add(new DirectionalLight(Color.FromRgb(40, 110, 170), new Vector3D(-0.5, -0.2, -0.6)));
            root.Children.Add(new PointLight(Color.FromRgb(255, 240, 200), new Point3D(0, 2.5, frontZ - 8)) { Range = 30, ConstantAttenuation = 0.6, LinearAttenuation = 0.05 });
            root.Children.Add(train);
            Material ground = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(10, 16, 26)));
            root.Children.Add(Box(new Point3D(-60, -0.35, frontZ - 400), new Point3D(60, -0.3, z + 400), ground));
            Material ballast = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(26, 30, 38)));
            root.Children.Add(Box(new Point3D(-2.2, -0.3, frontZ - 400), new Point3D(2.2, -0.05, z + 400), ballast));
            MaterialGroup railMat = new MaterialGroup();
            railMat.Children.Add(new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(40, 50, 60))));
            railMat.Children.Add(new EmissiveMaterial(new SolidColorBrush(Color.FromRgb(0, 150, 220))));
            foreach (double x in new[] { -0.75, 0.75 }) root.Children.Add(Box(new Point3D(x - 0.04, -0.05, frontZ - 400), new Point3D(x + 0.04, 0.12, z + 400), railMat));
            // light trails beside the train (long thin emissive ribbons)
            Color[] trail = { Color.FromRgb(0, 200, 255), Color.FromRgb(60, 120, 255), Color.FromRgb(0, 255, 200) };
            for (int k = 0; k < 3; k++)
            {
                MaterialGroup tm = new MaterialGroup();
                tm.Children.Add(new DiffuseMaterial(Brushes.Black));
                tm.Children.Add(new EmissiveMaterial(new SolidColorBrush(trail[k])));
                double x = -2.4 - k * 0.5, y = 0.4 + k * 0.55;
                root.Children.Add(Box(new Point3D(x, y, frontZ + 6), new Point3D(x - 0.03, y + 0.05, z + 300), tm));
            }

            PerspectiveCamera cam = new PerspectiveCamera { FieldOfView = 34, NearPlaneDistance = 0.3, FarPlaneDistance = 2000 };
            cam.Position = new Point3D(-15, 3.2, frontZ - 34);
            Point3D look = new Point3D(9, height * 0.32, frontZ + 30);
            cam.LookDirection = look - cam.Position;
            cam.UpDirection = new Vector3D(0, 1, 0);
            Viewport3D vp = new Viewport3D { Camera = cam, Width = W, Height = H };
            ModelVisual3D mv = new ModelVisual3D { Content = root };
            vp.Children.Add(mv);

            // ---- 2D composition: sky, stars, the 3D render, bloom, headlight flares, vignette
            Grid g = new Grid { Width = W, Height = H, ClipToBounds = true };
            g.Background = new LinearGradientBrush(Color.FromRgb(4, 10, 24), Color.FromRgb(10, 26, 52), 90);
            Canvas stars = new Canvas();
            Random rnd = new Random(7);
            for (int i = 0; i < 140; i++)
            {
                double s = rnd.NextDouble() * 1.6 + 0.4;
                Ellipse e = new Ellipse { Width = s, Height = s, Fill = new SolidColorBrush(Color.FromArgb((byte)rnd.Next(60, 200), 200, 225, 255)) };
                Canvas.SetLeft(e, rnd.NextDouble() * W); Canvas.SetTop(e, rnd.NextDouble() * H * 0.45);
                stars.Children.Add(e);
            }
            g.Children.Add(stars);
            // city glow on the horizon
            g.Children.Add(new Rectangle { Height = H * 0.5, VerticalAlignment = VerticalAlignment.Center, Fill = new RadialGradientBrush(Color.FromArgb(90, 0, 120, 255), Color.FromArgb(0, 0, 60, 160)) { RadiusX = 0.7, RadiusY = 0.5 } });
            g.Children.Add(vp);
            g.Measure(new Size(W, H)); g.Arrange(new Rect(0, 0, W, H)); g.UpdateLayout();

            RenderTargetBitmap baseImg = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32);
            baseImg.Render(g);

            // project the head lamps to 2D
            GeneralTransform3DTo2D tr = mv.TransformToAncestor(vp);
            List<Point> lamps = new List<Point>();
            foreach (Point3D p in Lamps(lead, selfProp, height))
            {
                Point q; if (tr != null && tr.TryTransform(p, out q)) lamps.Add(new Point(W - q.X, q.Y));   // picture is flipped below
            }

            Grid fx = new Grid { Width = W, Height = H };
            fx.Children.Add(new Image { Source = baseImg, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(-1, 1) });   // the 3D view is mirrored: flip so lettering reads correctly
            Image bloom = new Image { Source = baseImg, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(-1, 1), Opacity = 0.3, Effect = new BlurEffect { Radius = 18, KernelType = KernelType.Gaussian } };
            fx.Children.Add(bloom);
            Canvas flares = new Canvas();
            foreach (Point q in lamps)
            {
                double r = 24;
                Ellipse halo = new Ellipse { Width = r * 2, Height = r * 2, Fill = new RadialGradientBrush(Color.FromArgb(230, 255, 250, 225), Color.FromArgb(0, 120, 190, 255)) };
                Canvas.SetLeft(halo, q.X - r); Canvas.SetTop(halo, q.Y - r);
                flares.Children.Add(halo);
                Rectangle streak = new Rectangle { Width = 240, Height = 2, Fill = new LinearGradientBrush(Color.FromArgb(0, 150, 210, 255), Color.FromArgb(0, 150, 210, 255), 0) { GradientStops = { new GradientStop(Color.FromArgb(0, 150, 210, 255), 0), new GradientStop(Color.FromArgb(200, 210, 240, 255), 0.5), new GradientStop(Color.FromArgb(0, 150, 210, 255), 1) } } };
                Canvas.SetLeft(streak, q.X - 120); Canvas.SetTop(streak, q.Y - 1);
                flares.Children.Add(streak);
            }
            // headlight beam on the track ahead
            if (lamps.Count > 0)
            {
                Point c = new Point(lamps.Average(l => l.X), lamps.Max(l => l.Y));
                Polygon beam = new Polygon { Points = new PointCollection { new Point(c.X, c.Y), new Point(c.X + 520, H), new Point(c.X - 140, H) }, Fill = new LinearGradientBrush(Color.FromArgb(70, 255, 245, 210), Color.FromArgb(0, 255, 245, 210), 90), Effect = new BlurEffect { Radius = 30 } };
                flares.Children.Add(beam);
            }
            fx.Children.Add(flares);
            fx.Children.Add(new Rectangle { Fill = new RadialGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(170, 2, 6, 14)) { RadiusX = 0.75, RadiusY = 0.9 } });
            fx.Measure(new Size(W, H)); fx.Arrange(new Rect(0, 0, W, H)); fx.UpdateLayout();
            RenderTargetBitmap final = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32);
            final.Render(fx);
            final.Freeze();
            home = final;

            // sidebar: crop around the front, scaled to 472x300 (2x of 236x150)
            double cx = lamps.Count > 0 ? lamps.Average(l => l.X) : W * 0.6, cy = lamps.Count > 0 ? lamps[0].Y : H * 0.55;
            int cw = 700, ch = 445;
            int x0 = (int)Math.Max(0, Math.Min(W - cw, cx - cw * 0.62)), y0 = (int)Math.Max(0, Math.Min(H - ch, cy - ch * 0.55));
            CroppedBitmap crop = new CroppedBitmap(final, new Int32Rect(x0, y0, cw, ch));
            TransformedBitmap sm = new TransformedBitmap(crop, new ScaleTransform(472.0 / cw, 300.0 / ch));
            sm.Freeze();
            side = sm;
        }
    }
}

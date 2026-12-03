// ORTS Consist Maker Utility - small 3D preview of a loco or coach (.s shape with .ace textures).
// Drag = orbit, right-drag = pan, wheel = zoom, double-click = reset. Models are built on a worker thread.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Media3D;

namespace ConsistMaker
{
    public class Preview3D : Border
    {
        readonly Viewport3D vp = new Viewport3D();
        readonly PerspectiveCamera cam = new PerspectiveCamera();
        readonly Model3DGroup holder = new Model3DGroup();
        readonly TextBlock caption = new TextBlock();
        readonly TextBlock status = new TextBlock();
        readonly Grid grid = new Grid();
        static readonly Dictionary<string, Model3DGroup> cache = new Dictionary<string, Model3DGroup>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, Rect3D> cacheBounds = new Dictionary<string, Rect3D>(StringComparer.OrdinalIgnoreCase);
        CancellationTokenSource cts;
        double yaw = 35, pitch = 14, dist = 30;
        Point3D target = new Point3D(0, 2, 0);
        Point last; bool rot, pan;
        double fitDist = 30;
        string currentKey;
        readonly AxisAngleRotation3D spin = new AxisAngleRotation3D(new Vector3D(0, 1, 0), 0);
        public bool AutoSpin = true;

        public Preview3D()
        {
            CornerRadius = new CornerRadius(8);
            BorderBrush = Theme.B("#18465A");
            BorderThickness = new Thickness(1);
            Background = new LinearGradientBrush(Theme.C("#132A3E"), Theme.C("#0A131D"), 90);
            ClipToBounds = true;
            cam.FieldOfView = 40; cam.NearPlaneDistance = 0.1; cam.FarPlaneDistance = 1000;
            vp.Camera = cam;
            Model3DGroup root = new Model3DGroup();
            root.Children.Add(new AmbientLight(Color.FromRgb(120, 128, 140)));
            root.Children.Add(new DirectionalLight(Color.FromRgb(210, 210, 205), new Vector3D(-0.5, -1, -0.7)));
            root.Children.Add(new DirectionalLight(Color.FromRgb(80, 95, 115), new Vector3D(0.6, -0.3, 0.8)));
            holder.Transform = new RotateTransform3D(spin);
            root.Children.Add(holder);
            root.Children.Add(Ground());
            ModelVisual3D mv = new ModelVisual3D(); mv.Content = root;
            vp.Children.Add(mv);
            grid.Children.Add(vp);
            caption.Margin = new Thickness(10, 8, 10, 0); caption.FontSize = 12; caption.Foreground = Theme.B("#8FB3C7");
            caption.TextTrimming = TextTrimming.CharacterEllipsis; caption.IsHitTestVisible = false;
            status.HorizontalAlignment = HorizontalAlignment.Center; status.VerticalAlignment = VerticalAlignment.Center;
            status.Foreground = Theme.B("#8FB3C7"); status.FontSize = 12; status.IsHitTestVisible = false; status.TextAlignment = TextAlignment.Center;
            TextBlock hint = new TextBlock { Text = "drag: rotate · right-drag: move · wheel: zoom", FontSize = 10.5, Foreground = Theme.B("#4F7488"), Margin = new Thickness(10, 0, 0, 6), VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false };
            grid.Children.Add(caption); grid.Children.Add(status); grid.Children.Add(hint);
            Child = grid;
            status.Text = "Select a loco or coach to preview it in 3D";
            MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) { ResetView(); return; } rot = true; StopSpin(); last = e.GetPosition(this); CaptureMouse(); };
            MouseRightButtonDown += (s, e) => { pan = true; StopSpin(); last = e.GetPosition(this); CaptureMouse(); };
            MouseLeftButtonUp += (s, e) => { rot = false; if (!pan) ReleaseMouseCapture(); };
            MouseRightButtonUp += (s, e) => { pan = false; if (!rot) ReleaseMouseCapture(); };
            MouseMove += OnMove;
            MouseWheel += (s, e) => { dist *= e.Delta > 0 ? 0.88 : 1.14; dist = Math.Max(2, Math.Min(400, dist)); Update(); e.Handled = true; };
            Update();
        }

        static GeometryModel3D Ground()
        {
            MeshGeometry3D m = new MeshGeometry3D();
            double s = 60;
            m.Positions = new Point3DCollection { new Point3D(-s, 0, -s), new Point3D(s, 0, -s), new Point3D(s, 0, s), new Point3D(-s, 0, s) };
            m.TriangleIndices = new Int32Collection { 0, 2, 1, 0, 3, 2 };
            RadialGradientBrush rb = new RadialGradientBrush(Color.FromArgb(120, 31, 111, 139), Color.FromArgb(0, 11, 22, 34));
            m.TextureCoordinates = new PointCollection { new Point(0, 0), new Point(1, 0), new Point(1, 1), new Point(0, 1) };
            DiffuseMaterial mat = new DiffuseMaterial(rb);
            GeometryModel3D g = new GeometryModel3D(m, mat);
            g.BackMaterial = mat;
            return g;
        }

        void OnMove(object s, MouseEventArgs e)
        {
            if (!rot && !pan) return;
            Point p = e.GetPosition(this);
            Vector d = p - last; last = p;
            if (rot) { yaw -= d.X * 0.5; pitch = Math.Max(-10, Math.Min(85, pitch + d.Y * 0.4)); }
            else
            {
                double k = dist / Math.Max(200, ActualHeight) * 1.2;
                double yr = yaw * Math.PI / 180;
                Vector3D right = new Vector3D(Math.Cos(yr), 0, -Math.Sin(yr));
                target += right * (-d.X * k) + new Vector3D(0, d.Y * k, 0);
            }
            Update();
        }

        void Update()
        {
            double yr = yaw * Math.PI / 180, pr = pitch * Math.PI / 180;
            Vector3D off = new Vector3D(Math.Sin(yr) * Math.Cos(pr), Math.Sin(pr), Math.Cos(yr) * Math.Cos(pr)) * dist;
            cam.Position = target + off;
            cam.LookDirection = -off;
            cam.UpDirection = new Vector3D(0, 1, 0);
        }

        void ResetView() { yaw = 35; pitch = 14; dist = fitDist; Update(); }

        void StopSpin()
        {
            double a = spin.Angle;
            spin.BeginAnimation(AxisAngleRotation3D.AngleProperty, null);
            spin.Angle = a;
        }

        void StartSpin()
        {
            if (!AutoSpin) return;
            DoubleAnimation da = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(28)) { RepeatBehavior = RepeatBehavior.Forever };
            spin.BeginAnimation(AxisAngleRotation3D.AngleProperty, da);
        }

        public void Clear(string msg)
        {
            if (cts != null) cts.Cancel();
            holder.Children.Clear();
            currentKey = null;
            caption.Text = "";
            status.Text = msg ?? "";
        }

        public void Show(Stock s)
        {
            if (s == null) { Clear("Select a loco or coach to preview it in 3D"); return; }
            caption.Text = s.File + "  ·  " + Cat.Long(s.Category) + (string.IsNullOrEmpty(s.Family) ? "" : "  ·  " + s.Family) + "  ·  " + s.Length.ToString("0.0") + " m";
            string key = s.ShapePath ?? "";
            if (key == currentKey) return;
            currentKey = key;
            if (cts != null) cts.Cancel();
            holder.Children.Clear();
            if (string.IsNullOrEmpty(key) || !File.Exists(key)) { status.Text = "Shape file not found\n" + (s.ShapePath ?? "(no WagonShape)"); return; }
            Model3DGroup cached;
            if (cache.TryGetValue(key, out cached)) { Present(cached, cacheBounds[key]); return; }
            status.Text = "Loading 3D model…";
            CancellationTokenSource my = cts = new CancellationTokenSource();
            Task.Factory.StartNew(() =>
            {
                Rect3D bounds;
                Model3DGroup g = Build(key, my.Token, out bounds);
                return Tuple.Create(g, bounds);
            }, my.Token, TaskCreationOptions.LongRunning, TaskScheduler.Default).ContinueWith(t =>
            {
                if (my.IsCancellationRequested || key != currentKey) return;
                if (t.IsFaulted || t.Result.Item1 == null) { status.Text = "Could not read this shape"; return; }
                lock (cache) { cache[key] = t.Result.Item1; cacheBounds[key] = t.Result.Item2; }
                Present(t.Result.Item1, t.Result.Item2);
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        void Present(Model3DGroup g, Rect3D bb)
        {
            status.Text = "";
            holder.Children.Clear();
            holder.Children.Add(g);
            if (!bb.IsEmpty)
            {
                target = new Point3D(bb.X + bb.SizeX / 2, bb.Y + bb.SizeY * 0.45, bb.Z + bb.SizeZ / 2);
                double size = Math.Max(bb.SizeX, Math.Max(bb.SizeY, bb.SizeZ));
                fitDist = Math.Max(4, size * 1.25);
            }
            dist = fitDist * 1.6;
            Update();
            // smooth zoom-in when a model appears
            double from = dist, to = fitDist;
            DateTime t0 = DateTime.Now;
            EventHandler h = null;
            h = (s, e) =>
            {
                double k = Math.Min(1, (DateTime.Now - t0).TotalMilliseconds / 450.0);
                k = 1 - Math.Pow(1 - k, 3);
                dist = from + (to - from) * k; Update();
                if (k >= 1) CompositionTarget.Rendering -= h;
            };
            CompositionTarget.Rendering += h;
            StartSpin();
        }

        /// <summary>Builds frozen geometry (safe to hand to the UI thread).</summary>
        public static Model3DGroup Build(string shapePath, CancellationToken ct, out Rect3D bounds)
        {
            bounds = Rect3D.Empty;
            ShapeModel sm = ShapeReader.Load(shapePath);
            if (sm.Error != null) return null;
            string folder = Path.GetDirectoryName(shapePath);
            Matrix3D[] world = ShapeReader.World(sm, null);
            Dictionary<string, Material> mats = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, List<ShapeMesh>> groups = new Dictionary<string, List<ShapeMesh>>();
            List<string> order = new List<string>();
            foreach (ShapeMesh m in sm.Meshes)
            {
                string key = m.Matrix + "|" + (m.Texture ?? "") + "|" + m.Alpha + "|" + m.Blend;
                List<ShapeMesh> g;
                if (!groups.TryGetValue(key, out g)) { g = new List<ShapeMesh>(); groups[key] = g; order.Add(key); }
                g.Add(m);
            }
            Model3DGroup opaque = new Model3DGroup(), alpha = new Model3DGroup();
            Dictionary<GeometryModel3D, double> cover = new Dictionary<GeometryModel3D, double>();
            foreach (string key in order)
            {
                ct.ThrowIfCancellationRequested();
                List<ShapeMesh> g = groups[key];
                MeshGeometry3D mesh = new MeshGeometry3D();
                Point3DCollection pos = new Point3DCollection(); Vector3DCollection nrm = new Vector3DCollection();
                PointCollection uv = new PointCollection(); Int32Collection idx = new Int32Collection();
                foreach (ShapeMesh m in g)
                {
                    int b0 = pos.Count;
                    foreach (Point3D p in m.Positions) pos.Add(p);
                    foreach (Vector3D n in m.Normals) nrm.Add(n);
                    foreach (Point p in m.UVs) uv.Add(p);
                    foreach (int i in m.Indices) idx.Add(b0 + i);
                }
                mesh.Positions = pos; mesh.Normals = nrm; mesh.TextureCoordinates = uv; mesh.TriangleIndices = idx;
                mesh.Freeze();
                int mode = g[0].Blend ? 2 : (g[0].Alpha ? 1 : 0);
                string tex = (g[0].Texture ?? "") + "|" + mode;
                Material mat;
                if (!mats.TryGetValue(tex, out mat)) { mat = MakeMaterial(folder, g[0].Texture, mode); mats[tex] = mat; }
                string faces = Environment.GetEnvironmentVariable("CM_FACES") ?? "front";   // Open Rails culls back faces; drawing both showed interior walls through the body
                GeometryModel3D gm = faces == "both" ? new GeometryModel3D(mesh, mat) { BackMaterial = mat } : faces == "front" ? new GeometryModel3D(mesh, mat) : new GeometryModel3D(mesh, null) { BackMaterial = mat };
                int mi = Math.Max(0, Math.Min(world.Length - 1, g[0].Matrix));
                gm.Transform = new MatrixTransform3D(world[mi]);
                gm.Freeze();
                (g[0].Alpha ? alpha : opaque).Children.Add(gm);
                cover[gm] = Coverage(mat);
            }
            // WPF writes depth even for clear pixels: draw mostly-solid cut-outs first, mostly-clear layers (shine, glass) last
            List<Model3D> sorted = alpha.Children.OrderByDescending(x => { double c; return cover.TryGetValue((GeometryModel3D)x, out c) ? c : 1; }).ToList();
            alpha = new Model3DGroup();
            foreach (Model3D x in sorted) alpha.Children.Add(x);
            Model3DGroup all = new Model3DGroup();
            all.Children.Add(opaque); all.Children.Add(alpha);
            // MSTS is left-handed (+Z forward): mirror Z so the model is not reversed in WPF
            all.Transform = new ScaleTransform3D(1, 1, -1);
            all.Freeze();
            bounds = all.Bounds;
            return all;
        }

        static readonly Dictionary<Material, double> coverCache = new Dictionary<Material, double>();
        /// <summary>Share of a texture's pixels that are not see-through (1 = solid).</summary>
        static double Coverage(Material m)
        {
            lock (coverCache)
            {
                double c; if (coverCache.TryGetValue(m, out c)) return c;
                c = 1;
                DiffuseMaterial dm = m as DiffuseMaterial;
                ImageBrush ib = dm != null ? dm.Brush as ImageBrush : null;
                System.Windows.Media.Imaging.BitmapSource b = ib != null ? ib.ImageSource as System.Windows.Media.Imaging.BitmapSource : null;
                if (b != null && b.Format == PixelFormats.Pbgra32)
                {
                    int w = b.PixelWidth, h = b.PixelHeight; byte[] px = new byte[w * h * 4];
                    b.CopyPixels(px, w * 4, 0);
                    int on = 0, n = 0;
                    for (int i = 3; i < px.Length; i += 4 * 7) { n++; if (px[i] > 0) on++; }
                    c = n == 0 ? 1 : (double)on / n;
                }
                coverCache[m] = c;
                return c;
            }
        }

        static Material MakeMaterial(string folder, string tex, int mode)
        {
            System.Windows.Media.Imaging.BitmapSource bmp = null;
            if (!string.IsNullOrEmpty(tex))
            {
                string p = Path.Combine(folder, tex);
                if (!File.Exists(p))
                {
                    string up = Path.Combine(Path.GetDirectoryName(folder) ?? folder, tex);
                    string sub = Path.Combine(folder, "TEXTURES", tex);
                    p = File.Exists(up) ? up : (File.Exists(sub) ? sub : null);
                }
                if (p != null) bmp = AceReader.LoadCached(p, 1024, mode);
            }
            Material m;
            if (bmp != null)
            {
                ImageBrush br = new ImageBrush(bmp) { ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 1, 1), TileMode = TileMode.Tile };
                RenderOptions.SetBitmapScalingMode(br, BitmapScalingMode.Linear);
                br.Freeze();
                m = new DiffuseMaterial(br);
            }
            else m = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(140, 150, 165)));
            m.Freeze();
            return m;
        }
    }
}

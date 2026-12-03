using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Threading;

namespace ConsistMaker
{
    /// <summary>
    /// Side-view pictures of the real locos and coaches, rendered from their own .s/.ace files
    /// (front on the left, transparent background) on one background STA thread and cached as PNG.
    /// </summary>
    public static class Thumbs
    {
        public const double PxPerM = 30;          // stored resolution
        const int Version = 7;
        static Dispatcher worker;
        static readonly object gate = new object();
        static readonly Dictionary<string, BitmapSource> mem = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, List<Action<BitmapSource>>> waiting = new Dictionary<string, List<Action<BitmapSource>>>(StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> failed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static string Dir { get { return Path.Combine(Settings.Dir, "Thumbs"); } }

        static Dispatcher Worker()
        {
            lock (gate)
            {
                if (worker != null) return worker;
                ManualResetEvent ready = new ManualResetEvent(false);
                Thread t = new Thread(() => { worker = Dispatcher.CurrentDispatcher; ready.Set(); Dispatcher.Run(); });
                t.SetApartmentState(ApartmentState.STA);
                t.IsBackground = true;
                t.Priority = ThreadPriority.BelowNormal;
                t.Name = "thumbs";
                t.Start();
                ready.WaitOne();
                return worker;
            }
        }

        static string KeyOf(Stock s)
        {
            if (s == null || string.IsNullOrEmpty(s.ShapePath) || !File.Exists(s.ShapePath)) return null;
            return s.ShapePath;
        }

        static string FileOf(string shapePath)
        {
            long t = 0;
            try { t = File.GetLastWriteTimeUtc(shapePath).Ticks; } catch { }
            using (MD5 md5 = MD5.Create())
            {
                byte[] h = md5.ComputeHash(Encoding.UTF8.GetBytes(shapePath.ToLowerInvariant() + "|" + t + "|" + Version));
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < 10; i++) sb.Append(h[i].ToString("x2"));
                return Path.Combine(Dir, Path.GetFileNameWithoutExtension(shapePath) + "_" + sb + ".png");
            }
        }

        /// <summary>Runs work on the background STA render thread.</summary>
        public static void Run(Action a) { Worker().BeginInvoke(DispatcherPriority.Background, a); }

        /// <summary>Already-known picture (memory) or null.</summary>
        public static BitmapSource Peek(Stock s)
        {
            string k = KeyOf(s); if (k == null) return null;
            lock (gate) { BitmapSource b; return mem.TryGetValue(k, out b) ? b : null; }
        }

        /// <summary>Gets the picture: from memory, disk, or renders it; <paramref name="done"/> runs on the calling (UI) thread. Null if the shape cannot be drawn.</summary>
        public static void Get(Stock s, Action<BitmapSource> done)
        {
            string k = KeyOf(s);
            if (k == null) { done(null); return; }
            Dispatcher ui = Dispatcher.CurrentDispatcher;
            Action<BitmapSource> back = b => ui.BeginInvoke(new Action(() => done(b)));
            lock (gate)
            {
                BitmapSource b;
                if (mem.TryGetValue(k, out b)) { done(b); return; }
                if (failed.Contains(k)) { done(null); return; }
                List<Action<BitmapSource>> list;
                if (waiting.TryGetValue(k, out list)) { list.Add(back); return; }
                waiting[k] = new List<Action<BitmapSource>> { back };
            }
            ThreadPool.QueueUserWorkItem(delegate
            {
                // disk first (cheap, no STA needed)
                BitmapSource disk = LoadPng(FileOf(k));
                if (disk != null) { Finish(k, disk); return; }
                Worker().BeginInvoke(DispatcherPriority.Background, new Action(() =>
                {
                    BitmapSource r = null;
                    try { r = Render(k); } catch { r = null; }
                    if (r != null) { try { SavePng(r, FileOf(k)); } catch { } }
                    Finish(k, r);
                }));
            });
        }

        /// <summary>Renders every stock picture not yet on disk, quietly in the background.</summary>
        public static void Prewarm(IEnumerable<Stock> all)
        {
            List<Stock> list = all.Where(s => KeyOf(s) != null).GroupBy(s => s.ShapePath, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
            ThreadPool.QueueUserWorkItem(delegate
            {
                foreach (Stock s in list)
                {
                    string k = s.ShapePath;
                    lock (gate) { if (mem.ContainsKey(k) || waiting.ContainsKey(k) || failed.Contains(k)) continue; }
                    if (File.Exists(FileOf(k))) continue;
                    ManualResetEvent ev = new ManualResetEvent(false);
                    Worker().BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
                    {
                        try
                        {
                            BitmapSource r = Render(k);
                            if (r != null) SavePng(r, FileOf(k)); else lock (gate) failed.Add(k);
                        }
                        catch { lock (gate) failed.Add(k); }
                        ev.Set();
                    }));
                    ev.WaitOne(30000);
                }
            });
        }

        static void Finish(string k, BitmapSource b)
        {
            List<Action<BitmapSource>> list;
            lock (gate)
            {
                if (b != null) mem[k] = b; else failed.Add(k);
                if (!waiting.TryGetValue(k, out list)) list = new List<Action<BitmapSource>>();
                waiting.Remove(k);
            }
            foreach (Action<BitmapSource> a in list) a(b);
        }

        static BitmapSource LoadPng(string f)
        {
            try
            {
                if (!File.Exists(f)) return null;
                BitmapImage bi = new BitmapImage();
                bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.UriSource = new Uri(f); bi.EndInit();
                bi.Freeze();
                return bi;
            }
            catch { return null; }
        }

        public static void SavePng(BitmapSource b, string f)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(b));
            string tmp = f + ".tmp";
            using (FileStream fs = File.Create(tmp)) enc.Save(fs);
            if (File.Exists(f)) File.Delete(f);
            File.Move(tmp, f);
        }

        /// <summary>Side view, front on the left. Must run on an STA thread.</summary>
        public static BitmapSource Render(string shapePath)
        {
            Rect3D bb;
            Model3DGroup model = Preview3D.Build(shapePath, CancellationToken.None, out bb);
            if (model == null || bb.IsEmpty || bb.SizeZ < 1) return null;
            return RenderSide(model, bb, PxPerM, true);
        }

        /// <summary>Orthographic side view of a frozen model. Supersampled 2x then reduced for smooth edges.</summary>
        public static BitmapSource RenderSide(Model3DGroup model, Rect3D bb, double pxPerM, bool trim)
        {
            const int ss = 3;
            double pad = 0.15;
            double wM = bb.SizeZ + pad * 2, hM = bb.SizeY + pad * 2;
            if (wM > 60 || hM > 15)
            {
                // stray geometry far from the body: frame a normal vehicle around the origin instead
                Rect3D frame = new Rect3D(-2.5, -0.3, -14, 5, 5.6, 28);
                bb = Rect3D.Intersect(bb, frame);
                if (bb.IsEmpty) return null;
                wM = bb.SizeZ + pad * 2; hM = bb.SizeY + pad * 2;
            }
            int W = (int)Math.Ceiling(wM * pxPerM), H = (int)Math.Ceiling(hM * pxPerM);
            if (W < 8 || H < 8) return null;
            Viewport3D vp = new Viewport3D();
            OrthographicCamera cam = new OrthographicCamera();
            double cx = bb.X + bb.SizeX / 2, cy = bb.Y + bb.SizeY / 2, cz = bb.Z + bb.SizeZ / 2;
            // looking along +X from the -X side: screen-right is +Z (rear after the Z mirror) so the front sits on the left
            bool other = Environment.GetEnvironmentVariable("CM_THUMB_SIDE") == "R";
            cam.Position = other ? new Point3D(bb.X + bb.SizeX + 2, cy, cz) : new Point3D(bb.X - 2, cy, cz);
            cam.LookDirection = new Vector3D(other ? -1 : 1, 0, 0);
            cam.UpDirection = new Vector3D(0, 1, 0);
            cam.Width = wM;
            cam.NearPlaneDistance = 0.5; cam.FarPlaneDistance = bb.SizeX + 4;   // tight depth range: no z-fighting of window / livery overlays
            vp.Camera = cam;
            Model3DGroup root = new Model3DGroup();
            root.Children.Add(new AmbientLight(Color.FromRgb(150, 154, 160)));
            root.Children.Add(new DirectionalLight(Color.FromRgb(200, 198, 190), new Vector3D(0.8, -0.5, 0.25)));
            root.Children.Add(new DirectionalLight(Color.FromRgb(60, 66, 76), new Vector3D(0.3, 0.6, -0.5)));
            root.Children.Add(model);
            ModelVisual3D mv = new ModelVisual3D { Content = root };
            vp.Children.Add(mv);
            vp.Width = W * ss; vp.Height = H * ss;
            vp.Measure(new Size(W * ss, H * ss)); vp.Arrange(new Rect(0, 0, W * ss, H * ss)); vp.UpdateLayout();
            RenderTargetBitmap big = new RenderTargetBitmap(W * ss, H * ss, 96, 96, PixelFormats.Pbgra32);
            big.Render(vp);
            // reduce with high quality filtering
            DrawingVisual dv = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(dv, BitmapScalingMode.HighQuality);
            using (DrawingContext dc = dv.RenderOpen())
            {
                // the raw view comes out mirrored (lettering reversed, cab on the right): flip it so the
                // front is on the left and the livery text reads correctly
                dc.PushTransform(new MatrixTransform(-1, 0, 0, 1, W, 0));
                dc.DrawImage(big, new Rect(0, 0, W, H));
                dc.Pop();
            }
            RenderTargetBitmap small = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32);
            small.Render(dv);
            BitmapSource result = small;
            if (trim) result = TrimTopBottom(small);
            if (result == null) return null;
            result.Freeze();
            return result;
        }

        /// <summary>Cuts empty rows top and bottom (keeps full width so length stays to scale). Null if the picture is empty.</summary>
        static BitmapSource TrimTopBottom(BitmapSource b)
        {
            int w = b.PixelWidth, h = b.PixelHeight, stride = w * 4;
            byte[] px = new byte[stride * h];
            b.CopyPixels(px, stride, 0);
            int top = -1, bottom = -1;
            for (int y = 0; y < h && top < 0; y++) for (int x = 0; x < w; x++) if (px[y * stride + x * 4 + 3] > 8) { top = y; break; }
            if (top < 0) return null;
            for (int y = h - 1; y >= 0 && bottom < 0; y--) for (int x = 0; x < w; x++) if (px[y * stride + x * 4 + 3] > 8) { bottom = y; break; }
            int nh = bottom - top + 1;
            if (nh < 4) return null;
            return new CroppedBitmap(b, new Int32Rect(0, top, w, nh));
        }
    }
}

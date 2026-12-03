// ORTS Consist Maker Utility - command-line self test on real content (never writes to the real CONSISTS folder).
// ORTS Consist Maker Utility.exe --selftest C:\OR\TRAINS [--report=file]
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace ConsistMaker
{
    public static class SelfTest
    {
        public static int Run(string trains, string report)
        {
            StringBuilder r = new StringBuilder();
            int fails = 0;
            Action<bool, string> check = (ok, what) => { r.AppendLine((ok ? "PASS  " : "FAIL  ") + what); if (!ok) fails++; };
            try
            {
                DateTime t0 = DateTime.Now;
                Library lib = Library.Scan(trains);
                r.AppendLine("Scan " + trains + ": " + lib.All.Count + " files in " + (DateTime.Now - t0).TotalMilliseconds.ToString("0") + " ms, " + lib.Errors.Count + " errors");
                foreach (string e in lib.Errors) r.AppendLine("  error: " + e);
                check(lib.Locos.Any(), "locos found (" + lib.Locos.Count() + ")");
                check(lib.Coaches.Any(), "coaches found (" + lib.Coaches.Count() + ")");
                r.AppendLine();
                r.AppendLine("Classification (category / family -> count):");
                foreach (var g in lib.All.GroupBy(s => s.Category + " / " + (s.Family == "" ? "-" : s.Family)).OrderBy(g => g.Key))
                    r.AppendLine("  " + g.Key.PadRight(18) + g.Count());
                r.AppendLine("Unclassified (\"?\"):");
                foreach (Stock s in lib.All.Where(s => s.Category == Cat.OTHER)) r.AppendLine("  " + s.Folder + "/" + s.File + "  len " + s.Length.ToString("0.0"));
                r.AppendLine("Coaches:");
                foreach (Stock s in lib.All.Where(s => s.Kind == StockKind.Coach)) r.AppendLine("  " + s.Category.PadRight(5) + s.Family.PadRight(5) + s.Length.ToString("0.0").PadLeft(5) + "  " + s.Folder + "/" + s.File);
                r.AppendLine();

                // round trip of every existing consist
                List<Consist> all = Repair.LoadAll(lib);
                string tmp = Path.Combine(Path.GetTempPath(), "ConsistMakerSelfTest");
                if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                Directory.CreateDirectory(tmp);
                int rt = 0;
                foreach (Consist c in all)
                {
                    if (c.Error != null) { check(false, "read " + Path.GetFileName(c.Path) + ": " + c.Error); continue; }
                    string p = Path.Combine(tmp, "rt_" + Path.GetFileName(c.Path));
                    Consist copy = c.Clone(); copy.Save(p, lib);
                    Consist back = Consist.Load(p);
                    bool same = back.Error == null && back.Name == c.Name && back.Units.Count == c.Units.Count &&
                        back.Units.Zip(c.Units, (a, b) => a.File == b.File && a.Folder == b.Folder && a.IsEngine == b.IsEngine && a.Flip == b.Flip).All(x => x);
                    if (same) rt++; else check(false, "round trip " + Path.GetFileName(c.Path));
                }
                check(rt == all.Count, "round trip of " + rt + "/" + all.Count + " consists (read, write, read back: same units, flips, names)");
                byte[] head = File.ReadAllBytes(Directory.GetFiles(tmp)[0]);
                check(head[0] == 0xFF && head[1] == 0xFE, "written as UTF-16 LE with BOM");

                // repair on copies
                List<BrokenConsist> broken = Repair.Scan(lib, all);
                r.AppendLine();
                r.AppendLine(broken.Count + " consists need repair:");
                Stock loco = lib.Locos.FirstOrDefault(s => !s.IsAI);
                foreach (BrokenConsist b in broken)
                {
                    string p = Path.Combine(tmp, "repair_" + Path.GetFileName(b.Consist.Path));
                    File.Copy(b.Consist.Path, p, true);
                    b.Consist = Consist.Load(p);
                    Repair.Plan(lib, b, loco, "LHB");
                    r.AppendLine("  " + Path.GetFileName(p) + "  " + b.Summary);
                    foreach (BrokenUnit m in b.Missing) r.AppendLine("     #" + (m.Index + 1) + " " + m.Unit.File + " (" + m.GuessedCategory + ") -> " + (m.Replacement != null ? m.Replacement.File + " (" + m.Replacement.Category + ")" : "none"));
                    Repair.Apply(lib, b, Path.Combine(tmp, "bak"));
                    List<BrokenConsist> again = Repair.Scan(lib, new[] { Consist.Load(p) });
                    int left = again.Count == 0 ? 0 : again[0].Missing.Count;
                    check(left == 0, "repaired " + Path.GetFileName(b.Consist.Path) + (left > 0 ? " (" + left + " still missing)" : ""));
                }
                check(Directory.Exists(Path.Combine(tmp, "bak")) || broken.Count == 0, "backups made before repair");

                // synthetic broken consist: a missing loco and missing coaches of known classes
                {
                    Consist s = new Consist { Name = "Broken test", CfgName = "Broken test" };
                    s.Units.Add(new ConsistUnit { IsEngine = true, File = "GONE_WAP7", Folder = "GONE LOCO" });
                    foreach (string f in new[] { "GONE_EOG", "GONE_AC1", "GONE_2AC", "GONE_3AC", "GONE_3AC", "GONE_PANTRY", "GONE_SLP", "GONE_GS", "GONE_SLR" })
                        s.Units.Add(new ConsistUnit { File = f, Folder = "GONE SET" });
                    string p = Path.Combine(tmp, "broken_test.con");
                    s.Save(p, lib);
                    foreach (string fam in new[] { "LHB", "ICF" })
                    {
                        List<BrokenConsist> bl = Repair.Scan(lib, new[] { Consist.Load(p) });
                        check(bl.Count == 1 && bl[0].Missing.Count == 10, "scan finds 10 missing units in the broken test consist");
                        Repair.Plan(lib, bl[0], loco, fam);
                        r.AppendLine("      " + fam + ": " + string.Join("  ", bl[0].Missing.Select(m => m.GuessedCategory + "->" + (m.Replacement == null ? "none" : m.Replacement.Category + ":" + m.Replacement.File))));
                        bool classesKept = bl[0].Missing.All(m => m.Replacement != null && (m.Unit.IsEngine ? m.Replacement == loco : (m.Replacement.Category == m.GuessedCategory || Cat.Fallbacks(m.GuessedCategory).Contains(m.Replacement.Category))));
                        check(classesKept, "repair plan (" + fam + ") keeps each coach class and uses the chosen loco");
                        string q = Path.Combine(tmp, "broken_test_" + fam + ".con");
                        File.Copy(p, q, true);
                        bl[0].Consist = Consist.Load(q);
                        Repair.Plan(lib, bl[0], loco, fam);
                        Repair.Apply(lib, bl[0], Path.Combine(tmp, "bak"));
                        check(Repair.Scan(lib, new[] { Consist.Load(q) }).Count == 0, "broken test consist fully repaired (" + fam + ")");
                    }
                }

                // templates
                r.AppendLine();
                foreach (RakeTemplate t in RakeTemplate.All)
                    foreach (string fam in new[] { "LHB", "ICF" })
                    {
                        List<string> notes;
                        Consist c = RakeBuilder.Build(lib, new[] { loco }, t.Order(fam), fam, null, out notes);
                        c.Name = t.Name + " " + fam; c.CfgName = c.Name;
                        string p = Path.Combine(tmp, "tpl_" + Names.SafeFile(c.Name) + ".con");
                        c.Save(p, lib);
                        Consist back = Consist.Load(p);
                        bool allExist = back.Units.All(u => lib.Exists(u));
                        check(allExist && back.Units.Count == t.Order(fam).Length + 1, t.Name + " " + fam + ": " + back.Units.Count + " units, all in TRAINSET");
                        r.AppendLine("      " + string.Join(" ", back.Units.Skip(1).Select(u => { Stock s = lib.Resolve(u); return s == null ? "??" : s.Category; })));
                        r.AppendLine("      sets: " + string.Join(", ", back.Units.Skip(1).Select(u => u.Folder).Distinct()));
                        foreach (string n in notes) r.AppendLine("      note: " + n);
                    }

                // custom mix
                Stock[] three = lib.Coaches.Where(s => s.Category == Cat.AC3).Take(3).ToArray();
                Consist cu = RakeBuilder.BuildCustom(new[] { loco, lib.Locos.Skip(1).FirstOrDefault(s => !s.IsAI) }, new List<CustomRow> { new CustomRow { Category = Cat.AC3, Count = 6, Models = new[] { three.ElementAtOrDefault(0), three.ElementAtOrDefault(1), three.ElementAtOrDefault(2) } } });
                check(cu.Units.Count == 8 && cu.Units.Skip(2).Select(u => u.File).Distinct().Count() == Math.Min(3, three.Length), "custom: double loco + 6×3A mixing " + three.Length + " models");

                // 3D preview build on a handful of shapes
                int ok3d = 0, tried = 0;
                foreach (Stock s in lib.All.Where(s => s.ShapePath != null).GroupBy(s => s.Folder).Select(g => g.First()).Take(12))
                {
                    tried++;
                    System.Windows.Media.Media3D.Rect3D bb;
                    var m = Preview3D.Build(s.ShapePath, CancellationToken.None, out bb);
                    if (m != null && !bb.IsEmpty) ok3d++; else r.AppendLine("  3D failed: " + s.ShapePath);
                }
                check(ok3d >= tried - 1, "3D preview built " + ok3d + "/" + tried + " shapes");
                Directory.Delete(tmp, true);
            }
            catch (Exception ex) { check(false, "exception: " + ex); }
            r.Insert(0, (fails == 0 ? "ALL PASSED" : fails + " FAILED") + "\r\n\r\n");
            File.WriteAllText(report, r.ToString());
            return fails == 0 ? 0 : 1;
        }
    
        /// <summary>--thumbtest TRAINS OUTDIR [filter]: renders side pictures of matching stock (all when no filter) to OUTDIR and reports timings.</summary>
        public static int ThumbTest(string trains, string outDir, string filter)
        {
            Directory.CreateDirectory(outDir);
            Library lib = Library.Scan(trains);
            StringBuilder r = new StringBuilder();
            int ok = 0, bad = 0;
            DateTime t0 = DateTime.Now;
            foreach (Stock s in lib.All.Where(x => x.ShapePath != null && (filter == null || x.Search.Contains(filter.ToLowerInvariant()))).GroupBy(x => x.ShapePath.ToLowerInvariant()).Select(g => g.First()))
            {
                DateTime t = DateTime.Now;
                try
                {
                    System.Windows.Media.Imaging.BitmapSource b = Thumbs.Render(s.ShapePath);
                    if (b == null) { bad++; r.AppendLine("FAIL  " + s.Folder + "/" + s.File); continue; }
                    Thumbs.SavePng(b, Path.Combine(outDir, s.Folder + "__" + s.File + ".png"));
                    ok++;
                    r.AppendLine("ok    " + s.Folder + "/" + s.File + "  " + b.PixelWidth + "x" + b.PixelHeight + "  " + (DateTime.Now - t).TotalMilliseconds.ToString("0") + " ms");
                }
                catch (Exception e) { bad++; r.AppendLine("ERR   " + s.Folder + "/" + s.File + "  " + e.Message); }
            }
            r.AppendLine(ok + " rendered, " + bad + " failed, " + (DateTime.Now - t0).TotalSeconds.ToString("0.0") + " s");
            File.WriteAllText(Path.Combine(outDir, "report.txt"), r.ToString());
            return bad == 0 ? 0 : 1;
        }

        /// <summary>--acttest TRAINS REPORT: round trip of every activity's static consists on temp copies (originals untouched).</summary>
        public static int ActTest(string trains, string report)
        {
            StringBuilder r = new StringBuilder();
            int fail = 0, files = 0, statics = 0;
            Library lib = Library.Scan(trains);
            DateTime t0 = DateTime.Now;
            List<ActFile> all = ActivityScan.All(trains, lib);
            r.AppendLine("Loaded " + all.Count + " activities in " + (DateTime.Now - t0).TotalMilliseconds.ToString("0") + " ms; " + all.Sum(a => a.Statics.Count) + " statics; " + all.Sum(a => a.MissingTotal) + " missing units");
            string tmp = Path.Combine(Path.GetTempPath(), "ConsistMaker-acttest");
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            foreach (ActFile src in all.Where(a => a.Error == null))
            {
                files++;
                string dir = Path.Combine(tmp, src.RouteName, "ACTIVITIES");
                Directory.CreateDirectory(dir);
                string copy = Path.Combine(dir, Path.GetFileName(src.Path));
                File.Copy(src.Path, copy);
                ActFile a = ActFile.Load(copy);
                string before = Sig(a);
                // 1) unchanged save keeps bytes
                byte[] b0 = File.ReadAllBytes(copy);
                a.Save(Path.Combine(tmp, "bak"));
                if (!b0.SequenceEqual(File.ReadAllBytes(copy))) { fail++; r.AppendLine("FAIL unchanged save altered bytes: " + src.Path); }
                // 2) rewrite every static
                foreach (ActStatic s in a.Statics) s.Dirty = true;
                a.Save(Path.Combine(tmp, "bak"));
                ActFile b = ActFile.Load(copy);
                if (Sig(b) != before) { fail++; r.AppendLine("FAIL rewrite changed content: " + src.Path + Environment.NewLine + "   " + before + Environment.NewLine + "   " + Sig(b)); }
                statics += b.Statics.Count;
                // 3) add one and delete the first
                ActStatic n = b.AddNew();
                n.TX = 1; n.TZ = 2; n.X = "3.5"; n.Z = "-4.25"; n.Direction = 0;
                n.Consist.Units.Add(new ConsistUnit { File = "TESTWAG", Folder = "TEST FOLDER" });
                n.Consist.Units.Add(new ConsistUnit { File = "TESTENG", Folder = "TESTF", IsEngine = true, Flip = true });
                int had = b.Statics.Count - 1;
                if (had > 0) b.Statics[0].Deleted = true;
                b.Save(Path.Combine(tmp, "bak"));
                ActFile c = ActFile.Load(copy);
                ActStatic got = c.Statics.FirstOrDefault(x => x.Id == n.Id);
                bool ok = c.Error == null && got != null && c.Statics.Count == had - (had > 0 ? 1 : 0) + 1 && got.Consist.Units.Count == 2 && got.Consist.Units[1].IsEngine && got.Consist.Units[1].Flip && got.Consist.Units[0].Folder == "TEST FOLDER" && got.TX == 1 && got.Z == "-4.25" && got.Direction == 0;
                if (!ok) { fail++; r.AppendLine("FAIL add/delete: " + src.Path + " -> " + (c.Error ?? "") + " count " + c.Statics.Count); }
                // the rest of the file must still parse like ORTS expects (Tr_Activity_File children intact)
                if (c.Name != a.Name) { fail++; r.AppendLine("FAIL header lost: " + src.Path); }
            }
            // 4) repair every activity copy and check nothing is missing afterwards
            List<ActFile> copies = Directory.GetFiles(tmp, "*.act", SearchOption.AllDirectories).Where(f => !f.Contains(Path.DirectorySeparatorChar + "bak" + Path.DirectorySeparatorChar)).Select(f => ActFile.Load(f)).ToList();
            foreach (ActFile a in copies) foreach (ActStatic s in a.Statics) s.Check(lib);
            int before2 = copies.Sum(a => a.MissingTotal);
            int fx, rm, fl;
            List<string> errs = StaticRepair.Run(lib, copies.Where(a => a.MissingTotal > 0).ToList(), lib.Locos.FirstOrDefault(), "ICF", true, Path.Combine(tmp, "bak"), out fx, out rm, out fl);
            List<ActFile> after = Directory.GetFiles(tmp, "*.act", SearchOption.AllDirectories).Where(f => !f.Contains(Path.DirectorySeparatorChar + "bak" + Path.DirectorySeparatorChar)).Select(f => ActFile.Load(f)).ToList();
            foreach (ActFile a in after) foreach (ActStatic s in a.Statics) s.Check(lib);
            int left = after.Sum(a => a.MissingTotal);
            r.AppendLine("Repair on copies: " + before2 + " missing -> " + fx + " replaced, " + rm + " removed, " + fl + " files, " + left + " still missing, " + errs.Count + " errors" + (errs.Count > 0 ? ": " + string.Join("; ", errs) : ""));
            if (left > 0 || errs.Count > 0 || after.Any(a => a.Error != null)) fail++;
            r.AppendLine(files + " activity files, " + statics + " statics round-tripped, " + fail + " failures");
            File.WriteAllText(report, r.ToString());
            return fail == 0 ? 0 : 1;
        }

        static string Sig(ActFile a)
        {
            return string.Join(" | ", a.Statics.Select(s => s.Id + ":" + s.Direction + ":" + s.TX + "," + s.TZ + "," + s.X + "," + s.Z + ":" + string.Join(",", s.Consist.Units.Select(u => (u.IsEngine ? "E" : "W") + (u.Flip ? "f" : "") + u.Folder + "/" + u.File))));
        }

        /// <summary>--arttest TRAINS OUTDIR: renders the night art to OUTDIR.</summary>
        public static int ArtTest(string trains, string outDir)
        {
            Library lib = Library.Scan(trains);
            List<Stock> u = Art.PickHome(lib);
            System.Windows.Media.Imaging.BitmapSource h, sd, t1, t2;
            Art.Render(u, out h, out t1);
            Art.Render(Art.Pick(lib), out t2, out sd);
            if (t2 != null) Thumbs.SavePng(t2, Path.Combine(outDir, "vb_full.png"));
            if (h == null) return 1;
            Thumbs.SavePng(h, Path.Combine(outDir, "home.png"));
            Thumbs.SavePng(sd, Path.Combine(outDir, "side.png"));
            File.WriteAllText(Path.Combine(outDir, "units.txt"), string.Join(Environment.NewLine, u.Select(x => x.Folder + "/" + x.File)));
            return 0;
        }

        public static int ExtrasTest(string trains, string outDir)
        {
            Directory.CreateDirectory(outDir);
            Library lib = Library.Scan(trains);
            List<Consist> cons = Repair.LoadAll(lib);
            StringBuilder r = new StringBuilder();
            int warn = 0;
            foreach (Consist c in cons)
            {
                ConsistStats st = ConsistStats.Of(c, lib);
                warn += st.Warnings.Count;
                r.AppendLine(c.FileName + " | " + st.LengthM.ToString("0") + " m | " + st.MassT.ToString("0") + " t | " + st.KwPerT.ToString("0.0") + " kW/t | " + string.Join("; ", st.Warnings));
            }
            Consist pick = cons.FirstOrDefault(c => c.Units.Count > 15) ?? cons.First();
            bool chartOk = false;
            System.Windows.Threading.DispatcherFrame fr = new System.Windows.Threading.DispatcherFrame();
            ChartExport.Save(pick, lib, Path.Combine(outDir, "chart.png"), ok => { chartOk = ok; fr.Continue = false; });
            System.Windows.Threading.Dispatcher.PushFrame(fr);
            string zip = Path.Combine(outDir, "pack.zip");
            string ex = Packs.Export(new List<Consist> { pick }, lib, zip, true);
            string tmp = Path.Combine(outDir, "import_TRAINS");
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            Directory.CreateDirectory(Path.Combine(tmp, "CONSISTS")); Directory.CreateDirectory(Path.Combine(tmp, "TRAINSET"));
            Library tl = new Library { TrainsFolder = tmp };
            List<string> added;
            string im = Packs.Import(zip, tl, out added);
            Library back = Library.Scan(tmp);
            Consist ic = Consist.Load(added[0]);
            int missing = ic.Units.Count(u => back.Resolve(u) == null);
            r.Insert(0, "consists " + cons.Count + ", warnings " + warn + Environment.NewLine + "chart " + chartOk + " (" + pick.FileName + ")" + Environment.NewLine + "export: " + ex + Environment.NewLine + "import: " + im + Environment.NewLine + "imported consist missing units on clean TRAINS: " + missing + Environment.NewLine + Environment.NewLine);
            File.WriteAllText(Path.Combine(outDir, "extras.txt"), r.ToString());
            return chartOk && missing == 0 ? 0 : 1;
        }

        /// <summary>--acedump file.ace outdir: decodes a texture with and without its alpha channel, plus the alpha as grey, and reports the format.</summary>
        public static int AceDump(string ace, string outDir)
        {
            Directory.CreateDirectory(outDir);
            string kind; byte[] d = Simis.ReadPayload(ace, out kind);
            int opt = BitConverter.ToInt32(d, 4), w = BitConverter.ToInt32(d, 8), h = BitConverter.ToInt32(d, 12), fmt = BitConverter.ToInt32(d, 16), ch = BitConverter.ToInt32(d, 20);
            string n = Path.GetFileNameWithoutExtension(ace);
            System.Windows.Media.Imaging.BitmapSource a = AceReader.Load(ace, 4096, true), b = AceReader.Load(ace, 4096, false);
            if (a != null) Thumbs.SavePng(a, Path.Combine(outDir, n + "_alpha.png"));
            if (b != null) Thumbs.SavePng(b, Path.Combine(outDir, n + "_solid.png"));
            File.AppendAllText(Path.Combine(outDir, "acedump.txt"), n + "  opt=" + opt + " " + w + "x" + h + " fmt=0x" + fmt.ToString("X") + " ch=" + ch + " kind=" + kind + " decoded=" + (a != null) + Environment.NewLine);
            return a != null ? 0 : 1;
        }

        /// <summary>--shapedump file.s report: one line per mesh (texture, alpha, matrix, world X/Y/Z range, triangles).</summary>
        public static int ShapeDump(string shape, string report)
        {
            ShapeModel m = ShapeReader.Load(shape);
            StringBuilder r = new StringBuilder();
            r.AppendLine("error=" + m.Error + " meshes=" + m.Meshes.Count + " matrices=" + m.Matrices.Count);
            System.Windows.Media.Media3D.Matrix3D[] w = ShapeReader.World(m, null);
            for (int k = 0; k < m.Matrices.Count; k++) r.AppendLine("  matrix " + k + " " + m.Matrices[k].Name + " parent=" + m.Matrices[k].Parent);
            foreach (ShapeMesh me in m.Meshes)
            {
                System.Windows.Media.Media3D.Matrix3D mx = w[Math.Max(0, Math.Min(w.Length - 1, me.Matrix))];
                List<System.Windows.Media.Media3D.Point3D> pts = me.Positions.Select(p => mx.Transform(p)).ToList();
                if (pts.Count == 0) continue;
                r.AppendLine(string.Format("{0,-28} " + me.Shader + (me.Blend ? " BLEND" : "") + " alpha={1} mat={2} x {3:0.00}..{4:0.00}  y {5:0.00}..{6:0.00}  z {7:0.00}..{8:0.00}  tris={9}", me.Texture, me.Alpha, me.Matrix, pts.Min(p => p.X), pts.Max(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.Y), pts.Min(p => p.Z), pts.Max(p => p.Z), me.Indices.Count / 3));
            }
            File.WriteAllText(report, r.ToString());
            return 0;
        }
}
}

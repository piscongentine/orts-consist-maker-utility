// ORTS Consist Maker Utility - rolling stock library, coach classifier and consist (.con) reader / writer.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace ConsistMaker
{
    public enum StockKind { Loco, Coach, Freight, Other }

    /// <summary>Coach category codes used by Indian Railways.</summary>
    public static class Cat
    {
        public const string Loco = "LOCO", AC1 = "1A", AC2 = "2A", AC3 = "3A", AC3E = "3E", EC = "EC", CC = "CC", SS = "2S",
            SL = "SL", GS = "GS", SLR = "SLR", PC = "PC", EOG = "EOG", LUG = "LUG", VISTA = "EV", POWER = "PCAR", FREIGHT = "FRT", OTHER = "?";

        public static readonly string[] Passenger = { AC1, AC2, AC3, AC3E, EC, CC, SS, SL, GS, SLR, PC, EOG, LUG, VISTA };

        public static string Long(string c)
        {
            switch (c)
            {
                case Loco: return "Locomotive";
                case AC1: return "1A  First AC";
                case AC2: return "2A  AC 2-tier";
                case AC3: return "3A  AC 3-tier";
                case AC3E: return "3E  AC 3-tier economy";
                case EC: return "EC  Executive chair car";
                case CC: return "CC  AC chair car";
                case SS: return "2S  Second sitting";
                case SL: return "SL  Sleeper";
                case GS: return "GS  General (unreserved)";
                case SLR: return "SLR  Seating-cum-luggage / guard";
                case PC: return "PC  Pantry car";
                case EOG: return "EOG  Power / generator car";
                case LUG: return "LUG  Luggage / parcel van";
                case VISTA: return "EV  Vistadome";
                case POWER: return "Power car (EMU / Vande Bharat)";
                case FREIGHT: return "Freight wagon";
                default: return "Other";
            }
        }

        /// <summary>Indian Railways coach-number prefix (H1, A1, B1, M1, E1, C1, D1, S1) or fixed tag for unnumbered vehicles.</summary>
        public static string Prefix(string c, out bool numbered)
        {
            numbered = true;
            switch (c)
            {
                case AC1: return "H";
                case AC2: return "A";
                case AC3: return "B";
                case AC3E: return "M";
                case EC: return "E";
                case CC: return "C";
                case SS: return "D";
                case SL: return "S";
                case VISTA: return "EV";
            }
            numbered = false;
            switch (c)
            {
                case Loco: return "LOCO";
                case LUG: return "VP";
                case POWER: return "DTC";
                case FREIGHT: return "WAGON";
                case OTHER: return "?";
                default: return c;
            }
        }

        /// <summary>Coach numbers for a whole rake, in order: H1, A1, A2, B1 ... GS, SLR.</summary>
        public static string[] Numbers(IList<string> cats)
        {
            Dictionary<string, int> n = new Dictionary<string, int>();
            string[] r = new string[cats.Count];
            for (int i = 0; i < cats.Count; i++)
            {
                bool numbered;
                string p = Prefix(cats[i], out numbered);
                if (!numbered) { r[i] = p; continue; }
                int k; n.TryGetValue(p, out k); k++; n[p] = k;
                r[i] = p + k;
            }
            return r;
        }

        /// <summary>Category to use when a wanted one is not in the chosen family (keeps the rake sensible).</summary>
        public static string[] Fallbacks(string c)
        {
            switch (c)
            {
                case AC3E: return new[] { AC3 };
                case AC1: return new[] { AC2 };
                case EC: return new[] { CC };
                case CC: return new[] { EC, SS };
                case SS: return new[] { CC, GS };
                case GS: return new[] { SS, SL };
                case SLR: return new[] { LUG, EOG, GS };
                case EOG: return new[] { SLR, LUG };
                case LUG: return new[] { SLR, EOG };
                case PC: return new[] { AC3 };
                case SL: return new[] { GS };
                default: return new string[0];
            }
        }
    }

    public class Stock
    {
        public string Path;          // full path of .eng / .wag
        public string Folder;        // TRAINSET sub folder name (as written in the .con)
        public string File;          // file name without extension
        public bool IsEngine;
        public string Name;          // display name from the file
        public string WagonType = ""; // Engine / Carriage / Freight ...
        public string EngineType = ""; // Electric / Diesel / Steam
        public StockKind Kind;
        public string Category = Cat.OTHER;
        public string Family = "";   // LHB / ICF / VB / Freight / ""
        public double Length = 0;    // m
        public double MaxSpeed = 0;  // m/s (engines)
        public string ShapePath;
        public bool IsAI;
        public double MassT = 0;     // tonnes
        public double PowerKW = 0;   // engines
        public double ForceKN = 0;   // engines, max tractive force
        public double Height = 0;    // m

        public string Key { get { return (Folder + "/" + File).ToLowerInvariant(); } }
        public string Title { get { return string.IsNullOrEmpty(Name) ? File : Name; } }
        public string Label { get { return File + "   ·   " + Folder; } }
        public string FileText { get { return File; } }
        public string CatText { get { return Category; } }
        public string Sub { get { return Folder + (string.IsNullOrEmpty(Family) ? "" : "  ·  " + Family) + (string.IsNullOrEmpty(Name) || Name == File ? "" : "  ·  " + Name) + (IsAI ? "  ·  AI" : ""); } }
        public string Search { get { return (File + " " + Folder + " " + Name + " " + Category + " " + Family + " " + Cat.Long(Category)).ToLowerInvariant(); } }
        public override string ToString() { return File + "  (" + Folder + ")"; }
    }

    public static class Classifier
    {
        static bool Has(string s, string pattern) { return Regex.IsMatch(s, pattern, RegexOptions.IgnoreCase); }

        /// <summary>Works out the IR coach category from the file / folder / display names.</summary>
        public static string Category(string file, string folder, string name, bool engine, string wagonType)
        {
            if (engine)
            {
                if (Has(folder, "vandebharat") || Has(file, "^vb")) return Cat.POWER;
                return Cat.Loco;
            }
            string f = file.ToUpperInvariant();
            string all = (file + " " + name).ToUpperInvariant();
            if (Has(wagonType, "freight") || Has(all, "BCN|BOXN|BRN|BTPN|BOBR|TANK|HOPPER|FREIGHT|GOODS")) return Cat.FREIGHT;
            if (Has(folder, "vandebharat") || Has(f, "^VB")) return Has(f, "POWERCAR") ? Cat.POWER : (Has(f, "EXCC") ? Cat.EC : Cat.CC);
            // order matters: specific before generic
            if (Has(f, "VISTA")) return Cat.VISTA;
            if (Has(f, "PANTRY|(^|_|-)PC($|_|\\b)|RAJPC")) return Cat.PC;
            if (Has(f, "PRCL|PARCEL|LUGG|(^|_)VP($|_)")) return Cat.LUG;
            if (Has(f, "EOG|GENCAR|POWERCAR|(^|_|-)GC($|_)|RAJGC|_AC_GC")) return Cat.EOG;
            if (Has(f, "SLR|LSLRD|LWLRRM|GUARD|BRAKE|HCP")) return Cat.SLR;
            if (Has(f, "ECONOMY|3E")) return Cat.AC3E;
            if (Has(f, "EXECUTIVE|EXC|ECC|(^|_)EC($|_)")) return Cat.EC;
            if (Has(f, "AC1|1AC|(^|_)H1($|_)|FIRST|(^|_)1A($|_)|RAJ1$")) return Cat.AC1;
            if (Has(f, "AC2|2AC|(^|_)2A($|_)|RAJ2$")) return Cat.AC2;
            if (Has(f, "AC3|3AC|(^|_)3A($|_)|RAJ3$")) return Cat.AC3;
            if (Has(f, "ACC|ACSITTING|AC_CHAIR|(^|_)CC($|_)") && !Has(f, "(^|_)CC($|_)") ) return Cat.CC;
            if (Has(f, "(^|_)CC($|_)|CHAIRCAR|(^|_)SC($|_)|SECOND|2S|SITTING")) return Has(f, "ACSITTING") ? Cat.CC : Cat.SS;
            if (Has(f, "SLP|SLEEPER|(^|_)SL($|_)|_SL_")) return Cat.SL;
            if (Has(f, "(^|_)GS($|_)|GEN($|_)|GENERAL|UR($|_)")) return Cat.GS;
            if (Has(f, "SHATABDI_AC")) return Cat.CC;
            if (Has(wagonType, "engine|tender")) return Cat.OTHER;
            return Cat.OTHER;
        }

        public static string Family(string file, string folder, string name, StockKind kind, double length)
        {
            if (kind == StockKind.Freight) return "Freight";
            string all = (file + " " + folder + " " + name).ToUpperInvariant();
            if (Has(all, "VANDEBHARAT|^VB")) return "VB";
            if (kind == StockKind.Loco) return "";
            if (Has(all, "LHB|HAMSAFAR|HUMSAFAR|TEJAS|BEZEL|GOMTI")) return "LHB";
            if (Has(all, "ICF|SCW|UTKRISHT|BLUE|VIJAY|MANGALA|GRB|JAN_")) return "ICF";
            if (length >= 23.2) return "LHB";
            if (length > 0) return "ICF";
            return "ICF";
        }
    }

    public class Library
    {
        public string TrainsFolder;
        public string TrainsetFolder { get { return Path.Combine(TrainsFolder, "TRAINSET"); } }
        public string ConsistsFolder { get { return Path.Combine(TrainsFolder, "CONSISTS"); } }
        public List<Stock> All = new List<Stock>();
        public Dictionary<string, Stock> ByKey = new Dictionary<string, Stock>(StringComparer.OrdinalIgnoreCase);
        public List<string> Errors = new List<string>();

        public IEnumerable<Stock> Locos { get { return All.Where(s => s.Kind == StockKind.Loco); } }
        public IEnumerable<Stock> Coaches { get { return All.Where(s => s.Kind != StockKind.Loco); } }

        public static Library Scan(string trainsFolder)
        {
            Library lib = new Library();
            lib.TrainsFolder = trainsFolder;
            if (!Directory.Exists(lib.TrainsetFolder)) return lib;
            List<string> files = new List<string>();
            foreach (string dir in Directory.GetDirectories(lib.TrainsetFolder))
            {
                try
                {
                    files.AddRange(Directory.GetFiles(dir, "*.eng"));
                    files.AddRange(Directory.GetFiles(dir, "*.wag"));
                }
                catch { }
            }
            Stock[] res = new Stock[files.Count];
            Parallel.For(0, files.Count, i =>
            {
                try { res[i] = Load(files[i]); }
                catch (Exception ex) { lock (lib.Errors) lib.Errors.Add(files[i] + ": " + ex.Message); }
            });
            foreach (Stock s in res)
            {
                if (s == null) continue;
                lib.All.Add(s);
                if (!lib.ByKey.ContainsKey(s.Key)) lib.ByKey[s.Key] = s;
            }
            lib.All.Sort((a, b) => string.Compare(a.Folder + "/" + a.File, b.Folder + "/" + b.File, StringComparison.OrdinalIgnoreCase));
            return lib;
        }

        public Stock Find(string folder, string file, bool engine)
        {
            Stock s;
            if (ByKey.TryGetValue(folder + "/" + file, out s) && s.IsEngine == engine) return s;
            // same file and folder but other extension does not count: OR looks for .eng for Engine, .wag for Wagon
            return null;
        }

        public bool Exists(ConsistUnit u)
        {
            string p = Path.Combine(TrainsetFolder, u.Folder ?? "", (u.File ?? "") + (u.IsEngine ? ".eng" : ".wag"));
            return System.IO.File.Exists(p);
        }

        public static Stock Load(string path)
        {
            Stock s = new Stock();
            s.Path = path;
            s.Folder = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(path));
            s.File = System.IO.Path.GetFileNameWithoutExtension(path);
            s.IsEngine = path.EndsWith(".eng", StringComparison.OrdinalIgnoreCase);
            s.IsAI = s.IsEngine && Regex.IsMatch(s.File, "AI$", RegexOptions.IgnoreCase);
            Encoding enc;
            string text = Stf.ReadText(path, out enc);
            StfNode root = Stf.Parse(text);
            StfNode wagon = root.Child("Wagon");
            StfNode engine = root.Child("Engine");
            ReadWagon(s, wagon, System.IO.Path.GetDirectoryName(path), root);
            if (engine != null)
            {
                StfNode n = engine.Child("Name"); if (n != null && !string.IsNullOrEmpty(n.Value(0))) s.Name = n.Value(0);
                StfNode t = engine.Child("Type"); if (t != null) s.EngineType = t.Value(0) ?? "";
                StfNode mv = engine.Child("MaxVelocity"); if (mv != null) s.MaxSpeed = Stf.ParseUnit(mv.Value(0), 0);
                StfNode mp = engine.Child("MaxPower"); if (mp != null) s.PowerKW = Stf.ParseUnit(mp.Value(0), 0) / 1000.0;
                StfNode mf = engine.Child("MaxForce"); if (mf != null) s.ForceKN = ParseForce(mf.Value(0)) / 1000.0;
            }
            s.Category = Classifier.Category(s.File, s.Folder, s.Name ?? "", s.IsEngine, s.WagonType);
            if (s.IsEngine) s.Kind = s.Category == Cat.POWER ? StockKind.Coach : StockKind.Loco;
            else s.Kind = s.Category == Cat.FREIGHT ? StockKind.Freight : (s.Category == Cat.OTHER ? StockKind.Other : StockKind.Coach);
            // Vande Bharat driving cars are engines and act as locos for the picker
            if (s.IsEngine && s.Category == Cat.POWER && Regex.IsMatch(s.File, "^vbdc", RegexOptions.IgnoreCase)) { s.Kind = StockKind.Loco; s.Category = Cat.Loco; }
            if (s.Length <= 0) s.Length = s.Kind == StockKind.Loco ? 20.5 : (s.Kind == StockKind.Freight ? 15 : 22.5);
            s.Family = Classifier.Family(s.File, s.Folder, s.Name ?? "", s.Kind, s.Length);
            return s;
        }

        /// <summary>Mass in tonnes from "54t", "54t-uk", "120000lb", "54000kg" or plain kg.</summary>
        public static double ParseMass(string v)
        {
            if (string.IsNullOrEmpty(v)) return 0;
            double n = Stf.ParseNumber(v, double.NaN);
            if (double.IsNaN(n)) return 0;
            string u = v.ToLowerInvariant();
            if (u.Contains("t-uk")) return n * 1.016;
            if (u.Contains("t-us")) return n * 0.907;
            if (u.EndsWith("lb")) return n * 0.000453592;
            if (u.EndsWith("kg")) return n / 1000.0;
            if (u.EndsWith("t")) return n;
            return n / 1000.0;
        }

        static double ParseForce(string v)
        {
            if (string.IsNullOrEmpty(v)) return 0;
            double n = Stf.ParseNumber(v, double.NaN);
            if (double.IsNaN(n)) return 0;
            string u = v.ToLowerInvariant();
            if (u.EndsWith("kn")) return n * 1000;
            if (u.EndsWith("lbf")) return n * 4.44822;
            return n;
        }

        static void ReadWagon(Stock s, StfNode wagon, string dir, StfNode root)
        {
            if (wagon == null) return;
            StfNode t = wagon.Child("Type"); if (t != null) s.WagonType = t.Value(0) ?? "";
            StfNode ws = wagon.Child("WagonShape");
            if (ws != null && ws.Value(0) != null) s.ShapePath = System.IO.Path.Combine(dir, ws.Value(0));
            StfNode size = wagon.Child("Size");
            if (size != null) { s.Length = Stf.ParseUnit(size.Value(2), 0); s.Height = Stf.ParseUnit(size.Value(1), 0); }
            StfNode ms = wagon.Child("Mass"); if (ms != null) s.MassT = ParseMass(ms.Value(0));
            StfNode n = wagon.Child("Name");
            if (n != null && !string.IsNullOrEmpty(n.Value(0))) s.Name = n.Value(0);
            if (s.Length <= 0 || s.ShapePath == null)
            {
                // Open Rails include ( file ) - follow one level
                foreach (StfNode inc in root.Find("Include"))
                {
                    try
                    {
                        string p = System.IO.Path.Combine(dir, inc.Value(0) ?? "");
                        if (!System.IO.File.Exists(p)) continue;
                        Encoding e;
                        StfNode r2 = Stf.Parse(Stf.ReadText(p, out e));
                        StfNode w2 = r2.Child("Wagon");
                        if (w2 == null) continue;
                        if (s.Length <= 0) { StfNode sz = w2.Child("Size"); if (sz != null) s.Length = Stf.ParseUnit(sz.Value(2), 0); }
                        if (s.MassT <= 0) { StfNode m2 = w2.Child("Mass"); if (m2 != null) s.MassT = ParseMass(m2.Value(0)); }
                        if (s.ShapePath == null) { StfNode sh = w2.Child("WagonShape"); if (sh != null) s.ShapePath = System.IO.Path.Combine(dir, sh.Value(0)); }
                    }
                    catch { }
                }
            }
        }

        /// <summary>Coaches of a family (LHB / ICF) grouped by category.</summary>
        public Dictionary<string, List<Stock>> CoachesByCategory(string family)
        {
            Dictionary<string, List<Stock>> d = new Dictionary<string, List<Stock>>();
            foreach (Stock s in Coaches)
            {
                if (s.Kind != StockKind.Coach) continue;
                if (!string.IsNullOrEmpty(family) && family != "Any" && s.Family != family) continue;
                List<Stock> l;
                if (!d.TryGetValue(s.Category, out l)) { l = new List<Stock>(); d[s.Category] = l; }
                l.Add(s);
            }
            return d;
        }

        /// <summary>
        /// Picks one coach model per category for a family. Prefers one coach set (folder) that covers the
        /// most of the wanted categories so the rake looks uniform; gaps are filled from other sets.
        /// </summary>
        public Dictionary<string, Stock> PickModels(string family, IEnumerable<string> wanted, string preferredFolder)
        {
            Dictionary<string, List<Stock>> by = CoachesByCategory(family);
            List<string> cats = wanted.Distinct().ToList();
            Dictionary<string, int> score = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, List<Stock>> kv in by)
                if (cats.Contains(kv.Key))
                    foreach (string folder in kv.Value.Select(x => x.Folder).Distinct(StringComparer.OrdinalIgnoreCase))
                    { int v; score.TryGetValue(folder, out v); score[folder] = v + 1; }
            List<string> folders = score.OrderByDescending(k => k.Value).ThenBy(k => k.Key).Select(k => k.Key).ToList();
            if (!string.IsNullOrEmpty(preferredFolder)) { folders.Remove(preferredFolder); folders.Insert(0, preferredFolder); }
            Dictionary<string, Stock> pick = new Dictionary<string, Stock>();
            foreach (string c in cats)
            {
                Stock s = Best(by, c, folders);
                if (s == null) foreach (string fb in Cat.Fallbacks(c)) { s = Best(by, fb, folders); if (s != null) break; }
                if (s == null && family != "Any")
                {
                    // nothing in this family at all: borrow from any family
                    Dictionary<string, List<Stock>> any = CoachesByCategory("Any");
                    s = Best(any, c, folders);
                }
                if (s != null) pick[c] = s;
            }
            return pick;
        }

        static Stock Best(Dictionary<string, List<Stock>> by, string cat, List<string> folders)
        {
            List<Stock> l;
            if (!by.TryGetValue(cat, out l) || l.Count == 0) return null;
            foreach (string f in folders)
            {
                Stock s = l.FirstOrDefault(x => string.Equals(x.Folder, f, StringComparison.OrdinalIgnoreCase));
                if (s != null) return s;
            }
            return l[0];
        }

        public Stock Resolve(ConsistUnit u)
        {
            Stock s;
            ByKey.TryGetValue((u.Folder ?? "") + "/" + (u.File ?? ""), out s);
            if (s != null && s.IsEngine != u.IsEngine) return null;
            return s;
        }
    }

    public class ConsistUnit
    {
        public bool IsEngine;
        public string File;
        public string Folder;
        public bool Flip;
        public int UiD;

        public ConsistUnit Clone() { return (ConsistUnit)MemberwiseClone(); }
        public static ConsistUnit From(Stock s) { return new ConsistUnit { IsEngine = s.IsEngine, File = s.File, Folder = s.Folder }; }
        public override string ToString() { return File + "  (" + Folder + ")" + (Flip ? "  ⇄" : ""); }
    }

    public class Consist
    {
        public string Path;          // .con path (null when new)
        public string CfgName = "";  // TrainCfg ( "..." )
        public string Name = "";     // Name ( "..." ) shown in the launcher
        public double MaxVelocity = 0; // m/s, 0 = compute
        public double MaxAccel = 0.5;
        public double Durability = 1;
        public List<ConsistUnit> Units = new List<ConsistUnit>();
        public string Error;

        public string FileName { get { return Path == null ? "" : System.IO.Path.GetFileNameWithoutExtension(Path); } }
        public string Title { get { return string.IsNullOrEmpty(Name) ? (string.IsNullOrEmpty(CfgName) ? FileName : CfgName) : Name; } }

        public Consist Clone()
        {
            Consist c = (Consist)MemberwiseClone();
            c.Units = Units.Select(u => u.Clone()).ToList();
            return c;
        }

        public static Consist Load(string path)
        {
            Consist c = new Consist();
            c.Path = path;
            try
            {
                Encoding enc;
                StfNode root = Stf.Parse(Stf.ReadText(path, out enc));
                StfNode train = root.Child("Train");
                StfNode cfg = train != null ? train.Child("TrainCfg") : root.Child("TrainCfg");
                if (cfg == null) { c.Error = "No TrainCfg block"; return c; }
                c.ReadCfg(cfg);
            }
            catch (Exception ex) { c.Error = ex.Message; }
            return c;
        }

        /// <summary>Reads a TrainCfg block (from a .con, or a static consist inside an .act).</summary>
        public void ReadCfg(StfNode cfg)
        {
            CfgName = cfg.Value(0) ?? "";
            StfNode n = cfg.Child("Name"); if (n != null) Name = n.Value(0) ?? "";
            StfNode mv = cfg.Child("MaxVelocity");
            if (mv != null) { MaxVelocity = Stf.ParseNumber(mv.Value(0), 0); MaxAccel = Stf.ParseNumber(mv.Value(1), 0.5); }
            StfNode du = cfg.Child("Durability"); if (du != null) Durability = Stf.ParseNumber(du.Value(0), 1);
            foreach (StfNode k in cfg.Children())
            {
                bool eng = string.Equals(k.Name, "Engine", StringComparison.OrdinalIgnoreCase);
                bool wag = string.Equals(k.Name, "Wagon", StringComparison.OrdinalIgnoreCase);
                if (!eng && !wag) continue;
                ConsistUnit u = new ConsistUnit { IsEngine = eng };
                StfNode d = k.Child(eng ? "EngineData" : "WagonData");
                if (d != null) { u.File = d.Value(0); u.Folder = d.Value(1); }
                u.Flip = k.Child("Flip") != null;
                StfNode id = k.Child("UiD"); if (id != null) u.UiD = (int)Stf.ParseNumber(id.Value(0), 0);
                Units.Add(u);
            }
        }

        /// <summary>The TrainCfg block, each line prefixed by <paramref name="indent"/>. Speed is capped to the slowest loco when <paramref name="lib"/> is given.</summary>
        public string CfgBlock(Library lib, string indent, bool keepSpeed)
        {
            double mv = MaxVelocity;
            if (lib != null && !keepSpeed)
            {
                double min = 0;
                foreach (ConsistUnit u in Units)
                {
                    Stock s = lib.Resolve(u);
                    if (s != null && s.IsEngine && s.Kind == StockKind.Loco && s.MaxSpeed > 0) min = min <= 0 ? s.MaxSpeed : Math.Min(min, s.MaxSpeed);
                }
                if (min > 0 && (mv <= 0 || mv > min)) mv = min;
            }
            if (mv <= 0 && !keepSpeed) mv = 36.11111;
            string t = indent;
            const string NL = "\r\n", T = "\t";
            StringBuilder b = new StringBuilder();
            b.Append(t + "TrainCfg ( \"" + (CfgName ?? "").Replace("\"", "'") + "\"" + NL);
            b.Append(t + T + "Name ( \"" + (Name ?? "").Replace("\"", "'") + "\" )" + NL);
            b.Append(t + T + "Serial ( 1 )" + NL);
            b.Append(t + T + "MaxVelocity ( " + Num(mv) + " " + Num(MaxAccel <= 0 ? (keepSpeed ? 0.001 : 0.5) : MaxAccel) + " )" + NL);
            b.Append(t + T + "NextWagonUID ( " + Units.Count + " )" + NL);
            b.Append(t + T + "Durability ( " + Num(Durability <= 0 ? 1 : Durability) + " )" + NL);
            int id = 0;
            foreach (ConsistUnit u in Units)
            {
                u.UiD = id++;
                if (u.IsEngine)
                {
                    b.Append(t + T + "Engine (" + NL);
                    if (u.Flip) b.Append(t + T + T + "Flip ( )" + NL);
                    b.Append(t + T + T + "UiD ( " + u.UiD + " )" + NL);
                    b.Append(t + T + T + "EngineData ( " + Q(u.File) + " " + Q(u.Folder) + " )" + NL);
                    b.Append(t + T + ")" + NL);
                }
                else
                {
                    b.Append(t + T + "Wagon (" + NL);
                    b.Append(t + T + T + "WagonData ( " + Q(u.File) + " " + Q(u.Folder) + " )" + NL);
                    if (u.Flip) b.Append(t + T + T + "Flip ( )" + NL);
                    b.Append(t + T + T + "UiD ( " + u.UiD + " )" + NL);
                    b.Append(t + T + ")" + NL);
                }
            }
            b.Append(t + ")" + NL);
            return b.ToString();
        }

        static string Q(string s)
        {
            s = s ?? "";
            if (s.Length > 0 && Regex.IsMatch(s, "^[A-Za-z0-9_.\\-]+$")) return s;
            return "\"" + s.Replace("\"", "'") + "\"";
        }

        static string Num(double v) { return v.ToString("0.00000", CultureInfo.InvariantCulture); }

        /// <summary>Writes the consist in the MSTS format (UTF-16 LE with BOM, SIMISA header, tabs, CRLF).</summary>
        public string ToText(Library lib)
        {
            double mv = MaxVelocity;
            if (lib != null)
            {
                double min = 0;
                foreach (ConsistUnit u in Units)
                {
                    Stock s = lib.Resolve(u);
                    if (s != null && s.IsEngine && s.Kind == StockKind.Loco && s.MaxSpeed > 0) min = min <= 0 ? s.MaxSpeed : Math.Min(min, s.MaxSpeed);
                }
                if (min > 0 && (mv <= 0 || mv > min)) mv = min;
            }
            if (mv <= 0) mv = 36.11111;
            StringBuilder b = new StringBuilder();
            b.Append("SIMISA@@@@@@@@@@JINX0D0t______\r\n\r\n");
            b.Append("Train (\r\n");
            b.Append("\tTrainCfg ( " + "\"" + (CfgName ?? "").Replace("\"", "'") + "\"" + "\r\n");
            b.Append("\t\tName ( \"" + (Name ?? "").Replace("\"", "'") + "\" )\r\n");
            b.Append("\t\tSerial ( 1 )\r\n");
            b.Append("\t\tMaxVelocity ( " + Num(mv) + " " + Num(MaxAccel <= 0 ? 0.5 : MaxAccel) + " )\r\n");
            b.Append("\t\tNextWagonUID ( " + Units.Count + " )\r\n");
            b.Append("\t\tDurability ( " + Num(Durability <= 0 ? 1 : Durability) + " )\r\n");
            int id = 0;
            foreach (ConsistUnit u in Units)
            {
                u.UiD = id++;
                if (u.IsEngine)
                {
                    b.Append("\t\tEngine (\r\n");
                    if (u.Flip) b.Append("\t\t\tFlip ( )\r\n");
                    b.Append("\t\t\tUiD ( " + u.UiD + " )\r\n");
                    b.Append("\t\t\tEngineData ( " + Q(u.File) + " " + Q(u.Folder) + " )\r\n");
                    b.Append("\t\t)\r\n");
                }
                else
                {
                    b.Append("\t\tWagon (\r\n");
                    b.Append("\t\t\tWagonData ( " + Q(u.File) + " " + Q(u.Folder) + " )\r\n");
                    if (u.Flip) b.Append("\t\t\tFlip ( )\r\n");
                    b.Append("\t\t\tUiD ( " + u.UiD + " )\r\n");
                    b.Append("\t\t)\r\n");
                }
            }
            b.Append("\t)\r\n");
            b.Append(")\r\n");
            return b.ToString();
        }

        public void Save(string path, Library lib)
        {
            string text = ToText(lib);
            string tmp = path + ".tmp";
            Stf.WriteText(tmp, text, new UnicodeEncoding(false, true));
            if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
            System.IO.File.Move(tmp, path);
            Path = path;
        }

        public double LengthM(Library lib)
        {
            double t = 0;
            foreach (ConsistUnit u in Units) { Stock s = lib.Resolve(u); t += s != null ? s.Length : 22; }
            return t;
        }
    }

    public static class Names
    {
        /// <summary>Makes a safe file name (Windows) from a display name.</summary>
        public static string SafeFile(string s)
        {
            s = (s ?? "").Trim();
            foreach (char c in System.IO.Path.GetInvalidFileNameChars()) s = s.Replace(c.ToString(), "");
            s = s.Trim().TrimEnd('.');
            return s.Length == 0 ? "New consist" : s;
        }
    }
}

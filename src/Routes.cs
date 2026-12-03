// ORTS Consist Maker Utility - routes: track database (platforms), paths (.pat), services and activities.
// Used by the platform-fit planner and by "used by activities" / safe delete.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ConsistMaker
{
    public struct WorldPos
    {
        public int TX, TZ; public double X, Y, Z;
        public double Dist(WorldPos o)
        {
            double dx = (o.TX - TX) * 2048.0 + o.X - X, dz = (o.TZ - TZ) * 2048.0 + o.Z - Z, dy = o.Y - Y;
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }

    public class TdbNode
    {
        public int Index;
        public string Kind;                // V (vector), J (junction), E (end)
        public WorldPos Pos;               // junction / end position
        public List<WorldPos> Sections = new List<WorldPos>();
        public List<int> Pins = new List<int>();
        public List<int> Items = new List<int>();
    }

    public class PlatformItem
    {
        public int Id, Link;
        public string Name, Station;
        public WorldPos Pos;
        public double Offset;
        public int Node = -1;
        public int MinWait;
    }

    public class Platform
    {
        public string Station, Name;
        public double Length;
        public int StartId;          // the platform item a service stop refers to (PlatformStartID)
        public int Node;
        public double SortKey;
        public override string ToString() { return Name + "  " + Length.ToString("0") + " m"; }
    }

    public class Stop
    {
        public string Station;
        public List<Platform> Platforms = new List<Platform>();
        public double MinLength { get { return Platforms.Count == 0 ? 0 : Platforms.Min(p => p.Length); } }
        public bool Ticked = true;
        public int Order;
    }

    public class RouteDb
    {
        public string Folder, Name;
        public Dictionary<int, TdbNode> Nodes = new Dictionary<int, TdbNode>();
        public Dictionary<int, PlatformItem> Items = new Dictionary<int, PlatformItem>();
        public Dictionary<int, PlatformItem> SidingItems = new Dictionary<int, PlatformItem>();
        public string Error;
        static readonly Dictionary<string, RouteDb> cache = new Dictionary<string, RouteDb>(StringComparer.OrdinalIgnoreCase);

        public static string RoutesFolder(string trainsFolder)
        {
            string p = Path.Combine(Path.GetDirectoryName(trainsFolder.TrimEnd('\\')) ?? "", "ROUTES");
            return Directory.Exists(p) ? p : null;
        }

        public static List<string> Routes(string trainsFolder)
        {
            string r = RoutesFolder(trainsFolder);
            if (r == null) return new List<string>();
            return Directory.GetDirectories(r).Where(d => Directory.GetFiles(d, "*.tdb").Length > 0).OrderBy(d => d).ToList();
        }

        static double N(string s) { double v; double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v); return v; }
        static int I(string s) { int v; int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v); return v; }

        public static RouteDb Load(string folder)
        {
            lock (cache) { RouteDb c; if (cache.TryGetValue(folder, out c)) return c; }
            RouteDb db = new RouteDb { Folder = folder, Name = Path.GetFileName(folder) };
            try
            {
                string tdb = Directory.GetFiles(folder, "*.tdb").First();
                Encoding enc;
                StfNode root = Stf.Parse(Stf.ReadText(tdb, out enc));
                StfNode tdbn = root.Child("TrackDB");
                StfNode nodes = tdbn != null ? tdbn.Child("TrackNodes") : null;
                if (nodes != null)
                    foreach (StfNode tn in nodes.Children("TrackNode"))
                    {
                        TdbNode n = new TdbNode { Index = I(tn.Value(0)) };
                        StfNode v = tn.Child("TrVectorNode");
                        if (v != null)
                        {
                            n.Kind = "V";
                            StfNode secs = v.Child("TrVectorSections");
                            if (secs != null)
                            {
                                List<string> vals = secs.Values();
                                int count = vals.Count > 0 ? I(vals[0]) : 0;
                                for (int k = 0; k < count && 1 + k * 16 + 12 < vals.Count; k++)
                                {
                                    int b = 1 + k * 16;
                                    n.Sections.Add(new WorldPos { TX = I(vals[b + 8]), TZ = I(vals[b + 9]), X = N(vals[b + 10]), Y = N(vals[b + 11]), Z = N(vals[b + 12]) });
                                }
                            }
                            StfNode refs = v.Child("TrItemRefs");
                            if (refs != null) foreach (StfNode r in refs.Children("TrItemRef")) n.Items.Add(I(r.Value(0)));
                        }
                        else
                        {
                            n.Kind = tn.Child("TrJunctionNode") != null ? "J" : "E";
                            StfNode uid = tn.Child("UiD");
                            if (uid != null)
                            {
                                List<string> u = uid.Values();
                                if (u.Count >= 9) n.Pos = new WorldPos { TX = I(u[4]), TZ = I(u[5]), X = N(u[6]), Y = N(u[7]), Z = N(u[8]) };
                            }
                        }
                        StfNode pins = tn.Child("TrPins");
                        if (pins != null) foreach (StfNode p in pins.Children("TrPin")) n.Pins.Add(I(p.Value(0)));
                        db.Nodes[n.Index] = n;
                    }
                StfNode table = tdbn != null ? tdbn.Child("TrItemTable") : null;
                if (table != null)
                    foreach (StfNode it in table.Children("PlatformItem"))
                    {
                        PlatformItem p = new PlatformItem();
                        StfNode id = it.Child("TrItemId"); if (id != null) p.Id = I(id.Value(0));
                        StfNode sd = it.Child("TrItemSData"); if (sd != null) p.Offset = N(sd.Value(0));
                        StfNode rd = it.Child("TrItemRData");
                        if (rd != null) { List<string> r = rd.Values(); if (r.Count >= 5) p.Pos = new WorldPos { X = N(r[0]), Y = N(r[1]), Z = N(r[2]), TX = I(r[3]), TZ = I(r[4]) }; }
                        StfNode pd = it.Child("PlatformTrItemData"); if (pd != null) p.Link = I(pd.Value(1));
                        StfNode pn = it.Child("PlatformName"); if (pn != null) p.Name = pn.Value(0);
                        StfNode st = it.Child("Station"); if (st != null) p.Station = st.Value(0);
                        StfNode mw = it.Child("PlatformMinWaitingTime"); if (mw != null) p.MinWait = I(mw.Value(0));
                        db.Items[p.Id] = p;
                    }
                if (table != null)
                    foreach (StfNode it in table.Children("SidingItem"))
                    {
                        PlatformItem p = new PlatformItem();
                        StfNode id = it.Child("TrItemId"); if (id != null) p.Id = I(id.Value(0));
                        StfNode sd = it.Child("TrItemSData"); if (sd != null) p.Offset = N(sd.Value(0));
                        StfNode rd = it.Child("TrItemRData");
                        if (rd != null) { List<string> r = rd.Values(); if (r.Count >= 5) p.Pos = new WorldPos { X = N(r[0]), Y = N(r[1]), Z = N(r[2]), TX = I(r[3]), TZ = I(r[4]) }; }
                        StfNode pd = it.Child("SidingTrItemData"); if (pd != null) p.Link = I(pd.Value(1));
                        StfNode pn = it.Child("SidingName"); if (pn != null) p.Name = pn.Value(0);
                        p.Station = "Siding";
                        db.SidingItems[p.Id] = p;
                    }
                foreach (TdbNode n in db.Nodes.Values)
                    foreach (int i in n.Items)
                    {
                        PlatformItem p;
                        if (db.Items.TryGetValue(i, out p)) p.Node = n.Index;
                        if (db.SidingItems.TryGetValue(i, out p)) p.Node = n.Index;
                    }
            }
            catch (Exception ex) { db.Error = ex.Message; }
            lock (cache) cache[folder] = db;
            return db;
        }

        /// <summary>Every platform of the route (pairs of platform items), one entry per platform.</summary>
        public List<Platform> AllPlatforms()
        {
            List<Platform> r = new List<Platform>();
            HashSet<int> done = new HashSet<int>();
            foreach (PlatformItem a in Items.Values)
            {
                if (done.Contains(a.Id)) continue;
                PlatformItem b;
                if (!Items.TryGetValue(a.Link, out b) || b.Link != a.Id) continue;
                done.Add(a.Id); done.Add(b.Id);
                double len = a.Node == b.Node && a.Node >= 0 ? Math.Abs(a.Offset - b.Offset) : a.Pos.Dist(b.Pos);
                r.Add(new Platform { Station = (a.Station ?? b.Station ?? "").Trim(), Name = (a.Name ?? "").Trim(), Length = len, StartId = Math.Min(a.Id, b.Id), Node = a.Node, SortKey = Math.Min(a.Offset, b.Offset) });
            }
            return r;
        }

        /// <summary>Sidings (pairs of siding items) with their usable length.</summary>
        public List<Platform> AllSidings()
        {
            List<Platform> r = new List<Platform>();
            HashSet<int> done = new HashSet<int>();
            foreach (PlatformItem a in SidingItems.Values)
            {
                if (done.Contains(a.Id)) continue;
                PlatformItem b;
                if (!SidingItems.TryGetValue(a.Link, out b) || b.Link != a.Id) continue;
                done.Add(a.Id); done.Add(b.Id);
                double len = a.Node == b.Node && a.Node >= 0 ? Math.Abs(a.Offset - b.Offset) : a.Pos.Dist(b.Pos);
                r.Add(new Platform { Station = "Siding", Name = (a.Name ?? "").Trim(), Length = len, StartId = a.Offset <= b.Offset ? a.Id : b.Id, Node = a.Node, SortKey = Math.Min(a.Offset, b.Offset) });
            }
            return r;
        }

        /// <summary>World position of the start (lower offset) end of a platform or siding.</summary>
        public WorldPos? StartPos(Platform p)
        {
            PlatformItem a;
            if (Items.TryGetValue(p.StartId, out a) || SidingItems.TryGetValue(p.StartId, out a))
            {
                PlatformItem b;
                Dictionary<int, PlatformItem> d = Items.ContainsKey(a.Id) ? Items : SidingItems;
                if (d.TryGetValue(a.Link, out b) && b.Offset < a.Offset) return b.Pos;
                return a.Pos;
            }
            return null;
        }

        public Platform PlatformOf(int itemId)
        {
            PlatformItem a;
            if (!Items.TryGetValue(itemId, out a)) return null;
            return AllPlatforms().FirstOrDefault(p => p.StartId == Math.Min(a.Id, a.Link));
        }

        /// <summary>
        /// The vector nodes a path runs over, in order. Path nodes sit on junctions (matched by position);
        /// two junctions in a row share one vector node; the start / end points lie on a vector node next to
        /// the first / last junction (the one whose sections pass closest).
        /// </summary>
        public List<int> PathNodes(PathFile p)
        {
            List<int> res = new List<int>();
            List<WorldPos> pts = p.Ordered();
            if (pts.Count == 0) return res;
            List<int> junction = pts.Select(pt => MatchJunction(pt)).ToList();
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                int a = junction[i], b = junction[i + 1];
                int v = -1;
                if (a >= 0 && b >= 0) v = Connecting(a, b, pts[i], pts[i + 1]);
                else if (a >= 0) v = NearestAdjacent(a, pts[i + 1]);
                else if (b >= 0) v = NearestAdjacent(b, pts[i]);
                else v = NearestVector(pts[i], pts[i + 1]);
                if (v >= 0 && (res.Count == 0 || res[res.Count - 1] != v)) res.Add(v);
            }
            return res;
        }

        int MatchJunction(WorldPos p)
        {
            foreach (TdbNode n in Nodes.Values) if (n.Kind != "V" && n.Pos.Dist(p) < 1.5) return n.Index;
            return -1;
        }

        int Connecting(int a, int b, WorldPos pa, WorldPos pb)
        {
            TdbNode na = Nodes[a];
            int best = -1; double bd = double.MaxValue;
            foreach (int v in na.Pins)
            {
                TdbNode vn; if (!Nodes.TryGetValue(v, out vn) || vn.Kind != "V") continue;
                if (!vn.Pins.Contains(b)) continue;
                double d = vn.Sections.Count == 0 ? 0 : vn.Sections.Min(s => Math.Min(s.Dist(pa), s.Dist(pb)));
                if (d < bd) { bd = d; best = v; }
            }
            return best >= 0 ? best : NearestAdjacent(a, pb);
        }

        int NearestAdjacent(int j, WorldPos p)
        {
            int best = -1; double bd = double.MaxValue;
            foreach (int v in Nodes[j].Pins)
            {
                TdbNode vn; if (!Nodes.TryGetValue(v, out vn) || vn.Kind != "V" || vn.Sections.Count == 0) continue;
                double d = vn.Sections.Min(s => s.Dist(p));
                if (d < bd) { bd = d; best = v; }
            }
            return best;
        }

        int NearestVector(WorldPos a, WorldPos b)
        {
            int best = -1; double bd = double.MaxValue;
            foreach (TdbNode vn in Nodes.Values)
            {
                if (vn.Kind != "V" || vn.Sections.Count == 0) continue;
                double d = vn.Sections.Min(s => s.Dist(a)) + vn.Sections.Min(s => s.Dist(b));
                if (d < bd) { bd = d; best = vn.Index; }
            }
            return best;
        }

        /// <summary>Stations along a path, in running order, with the platforms the path uses.</summary>
        public List<Stop> StopsOnPath(PathFile p)
        {
            List<int> nodes = PathNodes(p);
            Dictionary<int, int> order = new Dictionary<int, int>();
            for (int i = 0; i < nodes.Count; i++) if (!order.ContainsKey(nodes[i])) order[nodes[i]] = i;
            List<Platform> on = AllPlatforms().Where(pl => order.ContainsKey(pl.Node)).OrderBy(pl => order[pl.Node]).ThenBy(pl => pl.SortKey).ToList();
            List<Stop> stops = new List<Stop>();
            foreach (Platform pl in on)
            {
                string st = string.IsNullOrEmpty(pl.Station) ? pl.Name : pl.Station;
                Stop s = stops.FirstOrDefault(x => string.Equals(x.Station, st, StringComparison.OrdinalIgnoreCase));
                if (s == null) { s = new Stop { Station = st, Order = stops.Count }; stops.Add(s); }
                s.Platforms.Add(pl);
            }
            return stops;
        }
    }

    public class PathFile
    {
        public string FilePath, Name;
        public List<WorldPos> Pdps = new List<WorldPos>();
        public List<int[]> PathNodes = new List<int[]>();   // next, nextSiding, pdpIndex

        public override string ToString() { return Name; }

        public static List<PathFile> List(string routeFolder)
        {
            List<PathFile> r = new List<PathFile>();
            string d = Path.Combine(routeFolder, "PATHS");
            if (!Directory.Exists(d)) return r;
            foreach (string f in Directory.GetFiles(d, "*.pat").OrderBy(x => x))
            {
                PathFile p = new PathFile { FilePath = f, Name = Path.GetFileNameWithoutExtension(f) };
                r.Add(p);
            }
            return r;
        }

        public void Read()
        {
            if (Pdps.Count > 0) return;
            Encoding enc;
            StfNode root = Stf.Parse(Stf.ReadText(FilePath, out enc));
            StfNode pdps = root.Child("TrackPDPs");
            if (pdps != null)
                foreach (StfNode t in pdps.Children("TrackPDP"))
                {
                    List<string> v = t.Values();
                    if (v.Count >= 5) Pdps.Add(new WorldPos { TX = int.Parse(v[0]), TZ = int.Parse(v[1]), X = Stf.ParseNumber(v[2], 0), Y = Stf.ParseNumber(v[3], 0), Z = Stf.ParseNumber(v[4], 0) });
                }
            StfNode tp = root.Child("TrackPath");
            if (tp != null)
            {
                StfNode nm = tp.Child("TrPathName"); if (nm != null && !string.IsNullOrEmpty(nm.Value(0))) Name = nm.Value(0);
                StfNode ns = tp.Child("TrPathNodes");
                if (ns != null)
                    foreach (StfNode n in ns.Children("TrPathNode"))
                    {
                        List<string> v = n.Values();
                        if (v.Count >= 4) PathNodes.Add(new[] { (int)(long)Stf.ParseNumber(v[1], -1), (int)(long)Stf.ParseNumber(v[2], -1), (int)Stf.ParseNumber(v[3], 0) });
                    }
            }
        }

        /// <summary>Main-line path points in running order (follows "next" links from node 0).</summary>
        public List<WorldPos> Ordered()
        {
            Read();
            List<WorldPos> r = new List<WorldPos>();
            HashSet<int> seen = new HashSet<int>();
            int i = 0;
            while (i >= 0 && i < PathNodes.Count && seen.Add(i))
            {
                int pdp = PathNodes[i][2];
                if (pdp >= 0 && pdp < Pdps.Count) r.Add(Pdps[pdp]);
                long next = PathNodes[i][0];
                i = next < 0 || next >= PathNodes.Count ? -1 : (int)next;
            }
            if (r.Count == 0) r.AddRange(Pdps);
            return r;
        }
    }

    /// <summary>Services and activities that use each consist (by its file name).</summary>
    public class UsageIndex
    {
        public class Use { public string Route, Activity, Service; public override string ToString() { return Route + " › " + (Activity ?? "(service only)") + "  ·  service " + Service; } }
        public Dictionary<string, List<Use>> ByConsist = new Dictionary<string, List<Use>>(StringComparer.OrdinalIgnoreCase);
        public List<Use> MissingConsist = new List<Use>();   // services whose consist does not exist
        public Dictionary<Use, string> MissingName = new Dictionary<Use, string>();

        static string Text(string f) { Encoding e; try { return Stf.ReadText(f, out e); } catch { return ""; } }

        public static UsageIndex Build(string trainsFolder, IEnumerable<Consist> consists)
        {
            UsageIndex u = new UsageIndex();
            HashSet<string> existing = new HashSet<string>(consists.Select(c => c.FileName), StringComparer.OrdinalIgnoreCase);
            foreach (string route in RouteDb.Routes(trainsFolder))
            {
                string rn = Path.GetFileName(route);
                Dictionary<string, string> svcConsist = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string sd = Path.Combine(route, "SERVICES");
                if (Directory.Exists(sd))
                    foreach (string f in Directory.GetFiles(sd, "*.srv"))
                    {
                        Match m = Regex.Match(Text(f), "Train_Config\\s*\\(\\s*\"?([^\")]+?)\"?\\s*\\)", RegexOptions.IgnoreCase);
                        if (m.Success) svcConsist[Path.GetFileNameWithoutExtension(f)] = m.Groups[1].Value.Trim();
                    }
                HashSet<string> usedSvc = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string ad = Path.Combine(route, "ACTIVITIES");
                if (Directory.Exists(ad))
                    foreach (string f in Directory.GetFiles(ad, "*.act"))
                    {
                        string t = Text(f);
                        string act = Path.GetFileNameWithoutExtension(f);
                        List<string> svcs = new List<string>();
                        Match ps = Regex.Match(t, "Player_Service_Definition\\s*\\(\\s*\"?([^\"\\r\\n(]+?)\"?\\s*[\\r\\n(]", RegexOptions.IgnoreCase);
                        if (ps.Success) svcs.Add(ps.Groups[1].Value.Trim());
                        foreach (Match m in Regex.Matches(t, "Service_Definition\\s*\\(\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase)) svcs.Add(m.Groups[1].Value.Trim());
                        foreach (string s in svcs.Distinct(StringComparer.OrdinalIgnoreCase))
                        {
                            string con;
                            if (!svcConsist.TryGetValue(s, out con)) continue;
                            usedSvc.Add(s);
                            u.Add(con, new Use { Route = rn, Activity = act, Service = s }, existing);
                        }
                    }
                foreach (KeyValuePair<string, string> kv in svcConsist)
                    if (!usedSvc.Contains(kv.Key)) u.Add(kv.Value, new Use { Route = rn, Service = kv.Key }, existing);
            }
            return u;
        }

        void Add(string consist, Use use, HashSet<string> existing)
        {
            List<Use> l;
            if (!ByConsist.TryGetValue(consist, out l)) { l = new List<Use>(); ByConsist[consist] = l; }
            l.Add(use);
            if (!existing.Contains(consist)) { MissingConsist.Add(use); MissingName[use] = consist; }
        }

        public List<Use> For(Consist c)
        {
            List<Use> l;
            return ByConsist.TryGetValue(c.FileName, out l) ? l : new List<Use>();
        }

        /// <summary>Service stops (PlatformStartID) for pre-ticking stops in the planner.</summary>
        public static List<int> ServiceStops(string srvPath)
        {
            List<int> r = new List<int>();
            foreach (Match m in Regex.Matches(Text(srvPath), "PlatformStartID\\s*\\(\\s*(\\d+)\\s*\\)")) r.Add(int.Parse(m.Groups[1].Value));
            return r;
        }

        public static string ServicePath(string srvPath)
        {
            Match m = Regex.Match(Text(srvPath), "PathID\\s*\\(\\s*\"?([^\")]+?)\"?\\s*\\)");
            return m.Success ? m.Groups[1].Value.Trim() : null;
        }
    }
}

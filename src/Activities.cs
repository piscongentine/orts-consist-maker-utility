// ORTS Consist Maker Utility - static consists inside activities (.act ActivityObjects / WagonsList).
// Only the static blocks that changed are rewritten; the rest of the activity file is kept byte for byte.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ConsistMaker
{
    /// <summary>A "Name ( ... )" block found in raw STF text.</summary>
    public class Blk
    {
        public string Name;
        public int Start, Open, Close;     // name start, '(' and matching ')'
        public string Inner(string t) { return t.Substring(Open + 1, Close - Open - 1); }
        public List<string> Values(string t)
        {
            List<string> r = new List<string>();
            string s = Inner(t);
            int i = 0;
            while (i < s.Length)
            {
                if (char.IsWhiteSpace(s[i])) { i++; continue; }
                if (s[i] == '"') { int j = s.IndexOf('"', i + 1); if (j < 0) j = s.Length - 1; r.Add(s.Substring(i + 1, j - i - 1)); i = j + 1; continue; }
                int k = i; while (k < s.Length && !char.IsWhiteSpace(s[k])) k++;
                r.Add(s.Substring(i, k - i)); i = k;
            }
            return r;
        }

        /// <summary>Child blocks directly inside [from, to).</summary>
        public static List<Blk> Children(string t, int from, int to)
        {
            List<Blk> r = new List<Blk>();
            int i = from;
            while (i < to)
            {
                char c = t[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (c == '"') { int j = t.IndexOf('"', i + 1); i = j < 0 ? to : j + 1; continue; }
                if (c == '(') { int close = Match(t, i); i = close < 0 ? to : close + 1; continue; }
                if (c == ')') { i++; continue; }
                int k = i; while (k < to && !char.IsWhiteSpace(t[k]) && t[k] != '(' && t[k] != ')' && t[k] != '"') k++;
                string word = t.Substring(i, k - i);
                int p = k; while (p < to && char.IsWhiteSpace(t[p])) p++;
                if (p < to && t[p] == '(')
                {
                    int close = Match(t, p);
                    if (close < 0) break;
                    r.Add(new Blk { Name = word, Start = i, Open = p, Close = close });
                    i = close + 1;
                }
                else i = k;
            }
            return r;
        }

        public List<Blk> Children(string t) { return Children(t, Open + 1, Close); }
        public Blk Child(string t, string name) { return Children(t).FirstOrDefault(b => string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase)); }

        static int Match(string t, int open)
        {
            int depth = 0;
            for (int i = open; i < t.Length; i++)
            {
                char c = t[i];
                if (c == '"') { int j = t.IndexOf('"', i + 1); if (j < 0) return -1; i = j; continue; }
                if (c == '(') depth++;
                else if (c == ')') { depth--; if (depth == 0) return i; }
            }
            return -1;
        }
    }

    public class ActStatic
    {
        public ActFile Act;
        public int Id;
        public int Direction = 1;
        public int TX, TZ;
        public string X = "0", Z = "0";
        public Consist Consist = new Consist();
        public Blk Block;          // null for a new static
        public bool Dirty, Deleted;
        public int Missing;        // units not found in TRAINSET (set by Check)
        public string Where;       // optional note: "Platform X" / "Siding Y"

        public string Title { get { return "Static #" + Id + "  ·  " + Consist.Units.Count + " units" + (Missing > 0 ? "  ·  " + Missing + " missing" : "") + (string.IsNullOrEmpty(Where) ? "" : "  ·  " + Where); } }
        public string PosText { get { return "tile " + TX + " " + TZ + "   x " + X + "   z " + Z + "   " + (Direction == 0 ? "reversed" : "forward"); } }

        public void Check(Library lib) { Missing = Consist.Units.Count(u => !lib.Exists(u)); }

        public string Text(string indent)
        {
            string t = indent;
            StringBuilder b = new StringBuilder();
            b.Append("ActivityObject (\r\n");
            b.Append(t + "\tObjectType ( WagonsList )\r\n");
            b.Append(t + "\tTrain_Config (\r\n");
            b.Append(Consist.CfgBlock(null, t + "\t\t", true));
            b.Append(t + "\t)\r\n");
            b.Append(t + "\tDirection ( " + Direction + " )\r\n");
            b.Append(t + "\tID ( " + Id + " )\r\n");
            b.Append(t + "\tTile ( " + TX + " " + TZ + " " + X + " " + Z + " )\r\n");
            b.Append(t + ")");
            return b.ToString();
        }
    }

    public class ActFile
    {
        public string Path, Route, Name, Text, Error;
        public Encoding Enc;
        public List<ActStatic> Statics = new List<ActStatic>();
        Blk fileBlk, objectsBlk;

        public string RouteName { get { return System.IO.Path.GetFileName(Route); } }
        public string Title { get { return (string.IsNullOrEmpty(Name) ? System.IO.Path.GetFileNameWithoutExtension(Path) : Name); } }
        public int MissingTotal { get { return Statics.Sum(s => s.Missing); } }
        public bool Dirty { get { return Statics.Any(s => s.Dirty || s.Deleted); } }

        public static ActFile Load(string path)
        {
            ActFile a = new ActFile { Path = path, Route = System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(path)) };
            try
            {
                Encoding enc;
                a.Text = Stf.ReadText(path, out enc);
                a.Enc = enc;
                a.Parse();
            }
            catch (Exception ex) { a.Error = ex.Message; }
            return a;
        }

        void Parse()
        {
            Statics.Clear();
            string t = Text;
            Blk act = Blk.Children(t, 0, t.Length).FirstOrDefault(b => b.Name.Equals("Tr_Activity", StringComparison.OrdinalIgnoreCase));
            if (act == null) { Error = "No Tr_Activity block"; return; }
            Blk head = act.Child(t, "Tr_Activity_Header");
            if (head != null) { Blk n = head.Child(t, "Name"); if (n != null) { List<string> v = n.Values(t); if (v.Count > 0) Name = v[0]; } }
            fileBlk = act.Child(t, "Tr_Activity_File");
            if (fileBlk == null) { Error = "No Tr_Activity_File block"; return; }
            objectsBlk = fileBlk.Child(t, "ActivityObjects");
            if (objectsBlk == null) return;
            foreach (Blk ob in objectsBlk.Children(t).Where(b => b.Name.Equals("ActivityObject", StringComparison.OrdinalIgnoreCase)))
            {
                ActStatic s = new ActStatic { Act = this, Block = ob };
                foreach (Blk k in ob.Children(t))
                {
                    List<string> v = k.Values(t);
                    switch (k.Name.ToLowerInvariant())
                    {
                        case "id": if (v.Count > 0) s.Id = Int(v[0]); break;
                        case "direction": if (v.Count > 0) s.Direction = Int(v[0]); break;
                        case "tile": if (v.Count >= 4) { s.TX = Int(v[0]); s.TZ = Int(v[1]); s.X = v[2]; s.Z = v[3]; } break;
                        case "train_config":
                            StfNode cfg = Stf.Parse(k.Inner(t)).Child("TrainCfg");
                            if (cfg != null) s.Consist.ReadCfg(cfg);
                            break;
                    }
                }
                Statics.Add(s);
            }
        }

        static int Int(string s) { int v; int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v); return v; }

        public int NextId()
        {
            int m = 32767;
            foreach (ActStatic s in Statics) if (s.Id > m) m = s.Id;
            return m + 1;
        }

        public ActStatic AddNew()
        {
            ActStatic s = new ActStatic { Act = this, Id = NextId(), Dirty = true };
            s.Consist.Name = "Loose consist.";
            s.Consist.MaxVelocity = 0; s.Consist.MaxAccel = 0.001; s.Consist.Durability = 1;
            Statics.Add(s);
            return s;
        }

        static string IndentOf(string t, int pos)
        {
            int ls = t.LastIndexOf('\n', Math.Max(0, pos - 1)) + 1;
            int i = ls; while (i < pos && (t[i] == ' ' || t[i] == '\t')) i++;
            return t.Substring(ls, i - ls);
        }

        /// <summary>Writes the changes (backup first). Returns the backup path.</summary>
        public string Save(string backupFolder)
        {
            string t = Text;
            string bak = null;
            if (File.Exists(Path))
            {
                string dir = System.IO.Path.Combine(backupFolder, "Activities", RouteName);
                Directory.CreateDirectory(dir);
                bak = System.IO.Path.Combine(dir, System.IO.Path.GetFileNameWithoutExtension(Path) + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".act");
                File.Copy(Path, bak, true);
            }
            // edits to existing blocks, from the end of the file backwards so offsets stay valid
            List<ActStatic> old = Statics.Where(s => s.Block != null && (s.Dirty || s.Deleted)).OrderByDescending(s => s.Block.Start).ToList();
            List<ActStatic> added = Statics.Where(s => s.Block == null && !s.Deleted).ToList();
            StringBuilder b = new StringBuilder(t);
            // new statics go at the end of ActivityObjects (or a new ActivityObjects block at the end of Tr_Activity_File)
            if (added.Count > 0)
            {
                if (objectsBlk != null)
                {
                    string ind = IndentOf(t, objectsBlk.Start) + "\t";
                    StringBuilder add = new StringBuilder();
                    foreach (ActStatic s in added) add.Append(ind + s.Text(ind) + "\r\n");
                    int at = objectsBlk.Close;
                    // put it on its own line before the closing ')'
                    int ls = t.LastIndexOf('\n', at - 1) + 1;
                    bool onlyWs = t.Substring(ls, at - ls).Trim().Length == 0;
                    b.Insert(onlyWs ? ls : at, onlyWs ? add.ToString() : "\r\n" + add.ToString());
                }
                else
                {
                    string ind = IndentOf(t, fileBlk.Start) + "\t";
                    StringBuilder add = new StringBuilder();
                    add.Append(ind + "ActivityObjects (\r\n");
                    foreach (ActStatic s in added) add.Append(ind + "\t" + s.Text(ind + "\t") + "\r\n");
                    add.Append(ind + ")\r\n");
                    int at = fileBlk.Close;
                    int ls = t.LastIndexOf('\n', at - 1) + 1;
                    bool onlyWs = t.Substring(ls, at - ls).Trim().Length == 0;
                    b.Insert(onlyWs ? ls : at, onlyWs ? add.ToString() : "\r\n" + add.ToString());
                }
            }
            foreach (ActStatic s in old)
            {
                if (objectsBlk != null && s.Block.Start > objectsBlk.Close) continue; // never happens; guard
                int len = s.Block.Close + 1 - s.Block.Start;
                if (s.Deleted)
                {
                    // remove the whole line(s) incl. indentation and line break
                    int ls = t.LastIndexOf('\n', s.Block.Start - 1) + 1;
                    int end = s.Block.Close + 1;
                    while (end < t.Length && (t[end] == ' ' || t[end] == '\t')) end++;
                    if (end < t.Length && t[end] == '\r') end++;
                    if (end < t.Length && t[end] == '\n') end++;
                    bool lineOnly = t.Substring(ls, s.Block.Start - ls).Trim().Length == 0;
                    int from = lineOnly ? ls : s.Block.Start;
                    b.Remove(from, end - from);
                }
                else
                {
                    b.Remove(s.Block.Start, len);
                    b.Insert(s.Block.Start, s.Text(IndentOf(t, s.Block.Start)));
                }
            }
            // added text sits after every old block (end of ActivityObjects), so earlier replacements did not shift it
            Text = b.ToString();
            Stf.WriteText(Path, Text, Enc);
            Parse();
            return bak;
        }
    }

    public static class ActivityScan
    {
        /// <summary>Every activity of every route next to the TRAINS folder, loaded in parallel.</summary>
        public static List<ActFile> All(string trainsFolder, Library lib)
        {
            string routes = RouteDb.RoutesFolder(trainsFolder);
            if (routes == null) return new List<ActFile>();
            List<string> files = new List<string>();
            foreach (string r in Directory.GetDirectories(routes))
            {
                string a = System.IO.Path.Combine(r, "ACTIVITIES");
                if (Directory.Exists(a)) files.AddRange(Directory.GetFiles(a, "*.act"));
            }
            ActFile[] res = new ActFile[files.Count];
            Parallel.For(0, files.Count, i => { res[i] = ActFile.Load(files[i]); if (lib != null) foreach (ActStatic s in res[i].Statics) s.Check(lib); });
            return res.OrderBy(a => a.RouteName).ThenBy(a => a.Title).ToList();
        }
    }

    public static class StaticRepair
    {
        /// <summary>Replaces missing units in the statics of the given activities and saves each (backup first).</summary>
        public static List<string> Run(Library lib, List<ActFile> list, Stock loco, string family, bool dropMissing, string backupDir, out int fixedU, out int removed, out int files)
        {
            fixedU = 0; removed = 0; files = 0;
            List<string> errors = new List<string>();
            List<Stock> freight = lib.All.Where(s => s.Kind == StockKind.Freight).ToList();
            foreach (ActFile a in list)
            {
                try
                {
                    int rr = 0;
                    foreach (ActStatic s in a.Statics.Where(x => x.Missing > 0 && !x.Deleted))
                    {
                        foreach (BrokenConsist b in Repair.Scan(lib, new[] { s.Consist }))
                        {
                            Repair.Plan(lib, b, loco, family);
                            List<int> drop = new List<int>();
                            foreach (BrokenUnit m in b.Missing)
                            {
                                Stock rep = m.Replacement;
                                if (m.GuessedCategory == Cat.FREIGHT && freight.Count > 0) rep = freight[(m.Index + rr++) % freight.Count];
                                if (rep != null) { ConsistUnit u = s.Consist.Units[m.Index]; u.File = rep.File; u.Folder = rep.Folder; u.IsEngine = rep.IsEngine; fixedU++; }
                                else if (dropMissing) drop.Add(m.Index);
                            }
                            foreach (int k in drop.OrderByDescending(k => k)) { s.Consist.Units.RemoveAt(k); removed++; }
                        }
                        s.Dirty = true;
                    }
                    a.Save(backupDir);
                    foreach (ActStatic s in a.Statics) s.Check(lib);
                    files++;
                }
                catch (Exception ex) { errors.Add(a.Title + ": " + ex.Message); }
            }
            return errors;
        }
    }
}

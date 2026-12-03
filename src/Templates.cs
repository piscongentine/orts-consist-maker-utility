// ORTS Consist Maker Utility - Indian Railways rake templates, rake builder and consist repair.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ConsistMaker
{
    public class RakeTemplate
    {
        public string Name;
        public string Note;
        public string[] LhbOrder;   // coach categories, loco end first
        public string[] IcfOrder;

        public string[] Order(string family) { return family == "ICF" ? IcfOrder : LhbOrder; }

        /// <summary>Repeats a category n times.</summary>
        static IEnumerable<string> N(string c, int n) { return Enumerable.Repeat(c, n); }
        static string[] Seq(params object[] parts)
        {
            List<string> l = new List<string>();
            foreach (object p in parts) { if (p is string) l.Add((string)p); else l.AddRange((IEnumerable<string>)p); }
            return l.ToArray();
        }

        // Formations follow the Indian Railways standard rakes (Railway Board policy: 22-coach LHB Mail/Express
        // with 12 non-AC + 8 AC coaches; LHB Rajdhani 1A + 2A + 3A + pantry between two EOG power cars;
        // Shatabdi executive + AC chair cars between EOG cars). ICF rakes use SLR guard/luggage ends and
        // are a little shorter, as on the real ICF services.
        public static readonly RakeTemplate[] All =
        {
            new RakeTemplate
            {
                Name = "Rajdhani Express",
                Note = "Fully AC. LHB: EOG + 1A + 5×2A + pantry + 11×3A + EOG (20). ICF: EOG + 1A + 4×2A + pantry + 10×3A + EOG (18).",
                LhbOrder = Seq(Cat.EOG, Cat.AC1, N(Cat.AC2, 5), Cat.PC, N(Cat.AC3, 11), Cat.EOG),
                IcfOrder = Seq(Cat.EOG, Cat.AC1, N(Cat.AC2, 4), Cat.PC, N(Cat.AC3, 10), Cat.EOG),
            },
            new RakeTemplate
            {
                Name = "Shatabdi Express",
                Note = "Day train, all chair cars. LHB: EOG + 2×EC + 13×CC + EOG (17). ICF: EOG + EC + 11×CC + EOG (14).",
                LhbOrder = Seq(Cat.EOG, N(Cat.EC, 2), N(Cat.CC, 13), Cat.EOG),
                IcfOrder = Seq(Cat.EOG, Cat.EC, N(Cat.CC, 11), Cat.EOG),
            },
            new RakeTemplate
            {
                Name = "Superfast Express",
                Note = "22-coach standard. 1A + 2×2A + 6×3A + pantry + 7×SL + 4×GS, SLR / power car at both ends.",
                LhbOrder = Seq(Cat.EOG, N(Cat.GS, 2), Cat.AC1, N(Cat.AC2, 2), N(Cat.AC3, 6), Cat.PC, N(Cat.SL, 7), N(Cat.GS, 2), Cat.SLR),
                IcfOrder = Seq(Cat.SLR, N(Cat.GS, 2), Cat.AC1, N(Cat.AC2, 2), N(Cat.AC3, 5), Cat.PC, N(Cat.SL, 7), N(Cat.GS, 2), Cat.SLR),
            },
            new RakeTemplate
            {
                Name = "Express (Mail / Express)",
                Note = "22-coach standard: 8 AC (2×2A + 6×3A) + 12 non-AC (8×SL + 4×GS) + SLR / power car ends.",
                LhbOrder = Seq(Cat.SLR, N(Cat.GS, 2), N(Cat.SL, 8), N(Cat.AC3, 6), N(Cat.AC2, 2), N(Cat.GS, 2), Cat.EOG),
                IcfOrder = Seq(Cat.SLR, N(Cat.GS, 2), N(Cat.SL, 8), N(Cat.AC3, 5), N(Cat.AC2, 2), N(Cat.GS, 2), Cat.SLR),
            },
        };
    }

    public static class RakeBuilder
    {
        /// <summary>Builds a consist from locos + a list of coach categories using one model per category.</summary>
        public static Consist Build(Library lib, IList<Stock> locos, IList<string> order, string family, string preferredFolder, out List<string> notes)
        {
            notes = new List<string>();
            Consist c = new Consist();
            foreach (Stock l in locos) if (l != null) c.Units.Add(ConsistUnit.From(l));
            Dictionary<string, Stock> pick = lib.PickModels(family, order, preferredFolder);
            foreach (string cat in order)
            {
                Stock s;
                if (pick.TryGetValue(cat, out s)) c.Units.Add(ConsistUnit.From(s));
                else if (!notes.Contains("No " + cat + " coach found - skipped")) notes.Add("No " + cat + " coach found - skipped");
            }
            foreach (KeyValuePair<string, Stock> kv in pick)
                if (kv.Value.Category != kv.Key) notes.Add(kv.Key + " not in " + family + " - used " + kv.Value.File + " (" + kv.Value.Category + ")");
            // the last coach runs backwards so its end (EOG / SLR cab end) faces outward
            if (c.Units.Count > locos.Count(x => x != null) + 1)
            {
                ConsistUnit last = c.Units[c.Units.Count - 1];
                Stock ls = lib.Resolve(last);
                if (ls != null && (ls.Category == Cat.EOG || ls.Category == Cat.SLR)) last.Flip = true;
            }
            return c;
        }

        /// <summary>Custom rake: per category a count and up to three models mixed in turn.</summary>
        public static Consist BuildCustom(IList<Stock> locos, IList<CustomRow> rows)
        {
            Consist c = new Consist();
            foreach (Stock l in locos) if (l != null) c.Units.Add(ConsistUnit.From(l));
            foreach (CustomRow r in rows)
            {
                List<Stock> models = r.Models.Where(m => m != null).ToList();
                if (models.Count == 0 || r.Count <= 0) continue;
                for (int i = 0; i < r.Count; i++)
                {
                    Stock s = r.Mix == MixMode.Alternate ? models[i % models.Count] : models[Math.Min(models.Count - 1, i * models.Count / r.Count)];
                    ConsistUnit u = ConsistUnit.From(s);
                    c.Units.Add(u);
                }
            }
            return c;
        }
    }

    public enum MixMode { Alternate, Blocks }

    public class CustomRow
    {
        public string Category;
        public int Count = 1;
        public Stock[] Models = new Stock[3];
        public MixMode Mix = MixMode.Alternate;
    }

    // ------------------------------------------------------------------ repair

    public class BrokenUnit
    {
        public int Index;
        public ConsistUnit Unit;
        public string GuessedCategory;
        public Stock Replacement;
    }

    public class BrokenConsist
    {
        public Consist Consist;
        public List<BrokenUnit> Missing = new List<BrokenUnit>();
        public bool Selected = true;
        public string Summary
        {
            get
            {
                int e = Missing.Count(m => m.Unit.IsEngine), w = Missing.Count - e;
                List<string> p = new List<string>();
                if (e > 0) p.Add(e + " loco" + (e > 1 ? "s" : ""));
                if (w > 0) p.Add(w + " coach" + (w > 1 ? "es" : "") + "/wagon" + (w > 1 ? "s" : ""));
                return "missing " + string.Join(" + ", p) + " of " + Consist.Units.Count;
            }
        }
    }

    public static class Repair
    {
        public static List<Consist> LoadAll(Library lib)
        {
            List<Consist> r = new List<Consist>();
            if (!Directory.Exists(lib.ConsistsFolder)) return r;
            foreach (string f in Directory.GetFiles(lib.ConsistsFolder, "*.con").OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                r.Add(Consist.Load(f));
            return r;
        }

        public static List<BrokenConsist> Scan(Library lib, IEnumerable<Consist> consists)
        {
            List<BrokenConsist> res = new List<BrokenConsist>();
            foreach (Consist c in consists)
            {
                BrokenConsist b = new BrokenConsist { Consist = c };
                for (int i = 0; i < c.Units.Count; i++)
                {
                    ConsistUnit u = c.Units[i];
                    if (lib.Exists(u)) continue;
                    BrokenUnit m = new BrokenUnit { Index = i, Unit = u };
                    m.GuessedCategory = u.IsEngine
                        ? Classifier.Category(u.File ?? "", u.Folder ?? "", "", true, "Engine")
                        : Classifier.Category(u.File ?? "", u.Folder ?? "", "", false, "");
                    b.Missing.Add(m);
                }
                if (b.Missing.Count > 0) res.Add(b);
            }
            return res;
        }

        /// <summary>Picks replacements: locos -> the chosen loco; coaches -> same category in the chosen family.</summary>
        public static void Plan(Library lib, BrokenConsist b, Stock loco, string family)
        {
            Dictionary<string, Stock> pick = lib.PickModels(family, b.Missing.Where(m => !m.Unit.IsEngine).Select(m => Norm(m.GuessedCategory)), null);
            foreach (BrokenUnit m in b.Missing)
            {
                if (m.Unit.IsEngine && m.GuessedCategory != Cat.POWER) { m.Replacement = loco; continue; }
                Stock s;
                string cat = Norm(m.GuessedCategory);
                if (pick.TryGetValue(cat, out s)) m.Replacement = s;
                else if (m.GuessedCategory == Cat.FREIGHT) m.Replacement = lib.All.FirstOrDefault(x => x.Kind == StockKind.Freight);
                else m.Replacement = null;
            }
        }

        static string Norm(string c)
        {
            // unknown coaches become 3A in AC-looking rakes or SL otherwise: use GS as a neutral default
            if (c == Cat.OTHER || c == Cat.Loco || c == Cat.POWER) return Cat.GS;
            return c;
        }

        /// <summary>Applies the planned replacements and saves; original goes to the backup folder first.</summary>
        public static int Apply(Library lib, BrokenConsist b, string backupFolder)
        {
            int fixedCount = 0;
            Consist c = b.Consist;
            if (c.Path != null && File.Exists(c.Path))
            {
                Directory.CreateDirectory(backupFolder);
                string bak = Path.Combine(backupFolder, Path.GetFileNameWithoutExtension(c.Path) + "." + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".con");
                File.Copy(c.Path, bak, true);
            }
            foreach (BrokenUnit m in b.Missing)
            {
                if (m.Replacement == null) continue;
                ConsistUnit u = c.Units[m.Index];
                u.File = m.Replacement.File; u.Folder = m.Replacement.Folder; u.IsEngine = m.Replacement.IsEngine;
                fixedCount++;
            }
            c.Save(c.Path, lib);
            return fixedCount;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;

namespace WotBanMonitor
{
    /// <summary>单场评分样本：全部数据来自本机回放。</summary>
    public sealed class BattleRatingSample
    {
        public int TankId;
        public int Damage;
        public int Kills;
        public int Spots;
        public int Defense;
        public int Assisted;
        public string TankName = "";
        public bool Win;
    }

    public sealed class RatingResult
    {
        public bool HasWn8;
        public bool HasWnx;
        public int Wn8;
        public int Wnx;
        public int Count;
    }

    /// <summary>
    /// 本地 WN8 / WNX 计算。期望值表内嵌在程序里，不联网。
    /// WN8 使用 XVM 的每车期望值；WNX 使用 Tomato.gg 公开的期望值与公式。
    /// </summary>
    public static class Wn8Calculator
    {
        private sealed class Wn8Exp
        {
            public double Damage, Frags, Spots, Defense, WinRate;
        }

        private sealed class WnxExp
        {
            public double Damage, Frags, Spots, Assist;
        }

        private static readonly Dictionary<int, Wn8Exp> Wn8Table = new Dictionary<int, Wn8Exp>();
        private static readonly Dictionary<int, WnxExp> WnxTable = new Dictionary<int, WnxExp>();
        private static readonly Dictionary<string, WnxExp> WnxByName = new Dictionary<string, WnxExp>(StringComparer.OrdinalIgnoreCase);
        private static bool _loaded;
        private static readonly object LoadLock = new object();

        public static int Wn8Count { get { EnsureLoaded(); return Wn8Table.Count; } }
        public static int WnxCount { get { EnsureLoaded(); return WnxTable.Count; } }

        private static void EnsureLoaded()
        {
            if (_loaded) return;
            lock (LoadLock)
            {
                if (_loaded) return;
                try { LoadWn8(); } catch { }
                try { LoadWnx(); } catch { }
                _loaded = true;
            }
        }

        private static Stream GetResource(string name)
        {
            try { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }
            catch { return null; }
        }

        private static string ReadGzipText(string resource)
        {
            using (Stream raw = GetResource(resource))
            {
                if (raw == null) return null;
                using (GZipStream gz = new GZipStream(raw, CompressionMode.Decompress))
                using (StreamReader sr = new StreamReader(gz, Encoding.UTF8))
                    return sr.ReadToEnd();
            }
        }

        private static double Num(Dictionary<string, object> row, string key)
        {
            object v;
            if (row == null || !row.TryGetValue(key, out v) || v == null) return 0;
            double d;
            if (v is double) return (double)v;
            if (v is int) return (int)v;
            if (v is long) return (long)v;
            return double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out d) ? d : 0;
        }

        private static string NormalizeName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            StringBuilder sb = new StringBuilder(name.Length);
            foreach (char c in name)
            {
                if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        private static bool TryGetWnx(BattleRatingSample s, out WnxExp e)
        {
            e = null;
            string n = NormalizeName(s.TankName);
            if (n.Length > 0 && WnxByName.TryGetValue(n, out e)) return true;
            return WnxTable.TryGetValue(s.TankId, out e);
        }
        private static void LoadWn8()
        {
            string text = ReadGzipText("Wn8Data.wn8exp.json.gz");
            if (string.IsNullOrEmpty(text)) return;
            JavaScriptSerializer ser = new JavaScriptSerializer();
            Dictionary<string, object> root = ser.Deserialize<Dictionary<string, object>>(text);
            object raw;
            if (root == null || !root.TryGetValue("data", out raw) || raw == null) return;
            System.Collections.IEnumerable list = raw as System.Collections.IEnumerable;
            if (list == null) return;
            foreach (object o in list)
            {
                Dictionary<string, object> row = o as Dictionary<string, object>;
                if (row == null) continue;
                int id = (int)Math.Round(Num(row, "IDNum"));
                if (id <= 0) continue;
                Wn8Exp e = new Wn8Exp();
                e.Defense = Num(row, "expDef");
                e.Frags = Num(row, "expFrag");
                e.Spots = Num(row, "expSpot");
                e.Damage = Num(row, "expDamage");
                e.WinRate = Num(row, "expWinRate");
                if (e.Damage <= 0) continue;
                Wn8Table[id] = e;
            }
        }

        private static void LoadWnx()
        {
            string text = ReadGzipText("WnxData.wnxexp.tsv.gz");
            if (string.IsNullOrEmpty(text)) return;
            string[] lines = text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 1; i < lines.Length; i++)
            {
                string[] p = lines[i].Split('\t');
                if (p.Length < 6) continue;
                int id;
                if (!int.TryParse(p[0], out id) || id <= 0) continue;
                WnxExp e = new WnxExp();
                if (!double.TryParse(p[2], NumberStyles.Any, CultureInfo.InvariantCulture, out e.Damage)) continue;
                double.TryParse(p[3], NumberStyles.Any, CultureInfo.InvariantCulture, out e.Frags);
                double.TryParse(p[4], NumberStyles.Any, CultureInfo.InvariantCulture, out e.Spots);
                double.TryParse(p[5], NumberStyles.Any, CultureInfo.InvariantCulture, out e.Assist);
                if (e.Damage <= 0) continue;
                WnxTable[id] = e;
                if (!string.IsNullOrEmpty(p[1])) WnxByName[NormalizeName(p[1])] = e;
            }
        }

        public static RatingResult Rate(IEnumerable<BattleRatingSample> samples)
        {
            RatingResult r = new RatingResult();
            EnsureLoaded();
            int n8 = 0, nw = 0, wins8 = 0, winsw = 0;
            double dmg8 = 0, frag8 = 0, spot8 = 0, def8 = 0, expDmg8 = 0, expFrag8 = 0, expSpot8 = 0, expDef8 = 0, expWin8 = 0;
            double dmgW = 0, fragW = 0, spotW = 0, expDmgW = 0, expFragW = 0, expSpotW = 0;
            if (samples != null)
            {
                foreach (BattleRatingSample s in samples)
                {
                    if (s == null) continue;
                    Wn8Exp e8;
                    if (Wn8Table.TryGetValue(s.TankId, out e8))
                    {
                        n8++;
                        if (s.Win) wins8++;
                        dmg8 += s.Damage;
                        frag8 += s.Kills;
                        spot8 += s.Spots;
                        def8 += s.Defense;
                        expDmg8 += e8.Damage;
                        expFrag8 += e8.Frags;
                        expSpot8 += e8.Spots;
                        expDef8 += e8.Defense;
                        expWin8 += e8.WinRate;
                    }
                    WnxExp ew;
                    if (TryGetWnx(s, out ew))
                    {
                        nw++;
                        if (s.Win) winsw++;
                        dmgW += s.Damage + s.Assisted * 0.67;
                        fragW += s.Kills;
                        spotW += s.Spots;
                        expDmgW += ew.Damage + ew.Assist * 0.67;
                        expFragW += ew.Frags;
                        expSpotW += ew.Spots;
                    }
                }
            }
            if (n8 > 0 && expDmg8 > 0)
            {
                double rD = dmg8 / expDmg8;
                double rF = expFrag8 > 0 ? frag8 / expFrag8 : 0;
                double rS = expSpot8 > 0 ? spot8 / expSpot8 : 0;
                double rDef = expDef8 > 0 ? def8 / expDef8 : 0;
                double actualWin = wins8 * 100.0 / n8;
                double expWin = expWin8 / n8;
                double rW = expWin > 0 ? actualWin / expWin : 0;
                double cD = Math.Max(0, (rD - 0.22) / 0.78);
                double cF = Math.Max(0, Math.Min(cD + 0.2, (rF - 0.12) / 0.88));
                double cS = Math.Max(0, Math.Min(cD + 0.1, (rS - 0.38) / 0.62));
                double cDef = Math.Max(0, Math.Min(cD + 0.1, (rDef - 0.10) / 0.90));
                double cW = Math.Max(0, (rW - 0.71) / 0.29);
                double v = 980 * cD + 210 * cD * cF + 155 * cF + 75 * cDef + 145 * Math.Min(1.8, cW);
                r.Wn8 = (int)Math.Round(v);
                r.HasWn8 = true;
            }
            if (nw > 0 && expDmgW > 0)
            {
                double rD = dmgW / expDmgW;
                double rF = expFragW > 0 ? fragW / expFragW : 0;
                double rS = expSpotW > 0 ? spotW / expSpotW : 0;
                double cD = Math.Max(0, Math.Min(rD - 0.22, (rD - 0.22) / 0.78));
                double cF = Math.Max(0, Math.Min(cD + 0.4, (rF - 0.12) / 0.88));
                double cS = Math.Max(0, Math.Min(cD + 0.2, (rS - 0.38) / 0.62));
                double raw = 750 * cD + 200 * cF + 50 * cS;
                double v = Math.Round(raw * Math.Pow(raw / 1000.0, 0.45)) * 1.65;
                r.Wnx = (int)Math.Round(v);
                r.HasWnx = true;
            }
            r.Count = Math.Max(n8, nw);
            return r;
        }

        public static string DebugLookup(int id)
        {
            EnsureLoaded();
            Wn8Exp a; WnxExp b;
            string s = "id=" + id;
            if (Wn8Table.TryGetValue(id, out a)) s += " wn8exp dmg=" + a.Damage.ToString("0") + " frag=" + a.Frags.ToString("0.00") + " spot=" + a.Spots.ToString("0.00") + " def=" + a.Defense.ToString("0.00") + " wr=" + a.WinRate.ToString("0.0");
            else s += " wn8exp=missing";
            if (WnxTable.TryGetValue(id, out b)) s += " wnxexp dmg=" + b.Damage.ToString("0") + " assist=" + b.Assist.ToString("0");
            else s += " wnxexp=missing";
            return s;
        }

        public static string FormatWn8(RatingResult r)
        {
            return r != null && r.HasWn8 ? r.Wn8.ToString() : "—";
        }

        public static string FormatWnx(RatingResult r)
        {
            return r != null && r.HasWnx ? r.Wnx.ToString() : "—";
        }
    }
}



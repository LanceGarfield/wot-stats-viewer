using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace WotBanMonitor
{
    /// <summary>
    /// 车辆内部名 -> 游戏官方中文名（来自客户端本地化文件 res/text/lc_messages/*_vehicles.mo，
    /// 打包成 vehicles.tsv.gz 内嵌于 exe）。
    /// </summary>
    public static class VehicleNames
    {
        private static readonly Dictionary<string, string> Map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> Cache = new Dictionary<string, string>(StringComparer.Ordinal);
        private static readonly string[] Suffixes = new string[]
        {
            "_FL", "_BF", "_Gold", "_IGR", "_7x7", "_P", "_SH", "_LS", "_test",
            "_2", "_3", "_A", "_B", "_C", "_H", "_D", "_M", "_S"
        };
        private static bool _loaded;

        public static int Count { get { return Map.Count; } }

        public static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                string resName = null;
                foreach (string n in asm.GetManifestResourceNames())
                {
                    if (n.EndsWith("vehicles.tsv.gz", StringComparison.OrdinalIgnoreCase)) { resName = n; break; }
                }
                Stream s = null;
                if (resName != null) s = asm.GetManifestResourceStream(resName);
                if (s == null)
                {
                    string local = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "vehicles.tsv.gz");
                    if (File.Exists(local)) s = File.OpenRead(local);
                }
                if (s == null) return;
                using (s)
                using (GZipStream gz = new GZipStream(s, CompressionMode.Decompress))
                using (StreamReader r = new StreamReader(gz, Encoding.UTF8, true))
                {
                    string line = r.ReadLine();
                    if (line != null && line.StartsWith("key\t")) line = r.ReadLine();
                    while (line != null)
                    {
                        if (line.Length > 0)
                        {
                            int tab = line.IndexOf('\t');
                            if (tab > 0 && tab < line.Length - 1)
                            {
                                string k = line.Substring(0, tab).Trim();
                                string v = line.Substring(tab + 1).Trim();
                                if (k.Length > 0 && v.Length > 0) Map[k] = v;
                            }
                        }
                        line = r.ReadLine();
                    }
                }
            }
            catch { }
        }

        /// <summary>把回放里的车辆内部名（如 france:F38_Bat_Chatillon155_58 / uk-GB83_FV4005）转成官方中文名。</summary>
        public static string Display(string vehicleType)
        {
            if (string.IsNullOrEmpty(vehicleType)) return "";
            string cached;
            if (Cache.TryGetValue(vehicleType, out cached)) return cached;
            string result = Resolve(vehicleType);
            if (string.IsNullOrEmpty(result)) result = Pretty(vehicleType);
            Cache[vehicleType] = result;
            return result;
        }

        private static string Resolve(string vehicleType)
        {
            string chassis = ChassisOf(vehicleType);
            string name;
            if (Map.TryGetValue(chassis, out name)) return name;
            if (Map.TryGetValue(vehicleType, out name)) return name;

            List<string> candidates = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            seen.Add(chassis);
            List<string> frontier = new List<string>();
            frontier.Add(chassis);
            for (int depth = 0; depth < 3; depth++)
            {
                List<string> next = new List<string>();
                foreach (string c in frontier)
                {
                    foreach (string cand in OneStep(c))
                    {
                        if (cand.Length == 0 || seen.Contains(cand)) continue;
                        seen.Add(cand);
                        candidates.Add(cand);
                        next.Add(cand);
                    }
                }
                frontier = next;
                if (frontier.Count == 0) break;
            }
            foreach (string cand in candidates)
            {
                if (Map.TryGetValue(cand, out name)) return name;
            }
            return null;
        }

        private static IEnumerable<string> OneStep(string c)
        {
            foreach (string suf in Suffixes)
            {
                if (c.EndsWith(suf, StringComparison.Ordinal) && c.Length > suf.Length)
                {
                    yield return c.Substring(0, c.Length - suf.Length);
                    break;
                }
            }
            int us = c.IndexOf('_');
            if (us > 0)
            {
                string head = c.Substring(0, us);
                bool headOk = head.Length >= 1 && head.Length <= 4;
                for (int i = 0; i < head.Length && headOk; i++)
                {
                    char ch = head[i];
                    if (!(char.IsLetter(ch) || char.IsDigit(ch))) headOk = false;
                }
                if (headOk && head.Length > 0 && char.IsLetter(head[0]))
                {
                    yield return c.Substring(us + 1);
                }
            }
            if (c.Length >= 3 && char.IsUpper(c[c.Length - 1]) && c[c.Length - 2] != '_')
            {
                yield return c.Substring(0, c.Length - 1);
            }
        }

        private static string ChassisOf(string vehicleType)
        {
            string vt = vehicleType.Trim();
            int colon = vt.IndexOf(':');
            if (colon >= 0 && colon + 1 < vt.Length) return vt.Substring(colon + 1);
            int dash = vt.IndexOf('-');
            if (dash > 0)
            {
                string prefix = vt.Substring(0, dash).ToLowerInvariant();
                switch (prefix)
                {
                    case "uk": case "us": case "usa": case "ru": case "ussr":
                    case "de": case "germany": case "fr": case "france":
                    case "cn": case "china": case "jp": case "japan":
                    case "cz": case "czech": case "pl": case "poland":
                    case "se": case "sweden": case "it": case "italy":
                    case "gb":
                        return vt.Substring(dash + 1);
                }
            }
            return vt;
        }

        private static string Pretty(string vehicleType)
        {
            string s = ChassisOf(vehicleType);
            if (s.Length == 0) s = vehicleType;
            foreach (string suf in Suffixes)
            {
                if (s.EndsWith(suf, StringComparison.Ordinal) && s.Length > suf.Length)
                {
                    s = s.Substring(0, s.Length - suf.Length);
                    break;
                }
            }
            int us = s.IndexOf('_');
            if (us > 0 && us <= 4) s = s.Substring(us + 1);
            s = s.Replace('_', ' ');
            if (s.Length == 0) s = vehicleType;
            return s;
        }
    }
}

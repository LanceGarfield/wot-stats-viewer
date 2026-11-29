using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace WotBanMonitor
{
    /// <summary>车辆等级 / 车型信息：官网查询一次后永久缓存到本地，避免反复访问被官网限制。</summary>
    public static class VehicleInfoService
    {
        public sealed class Info
        {
            public string Key = "";
            public int Tier;
            public string ClassCode = "";   // LT / MT / HT / TD / SPG
            public string DisplayName = "";
            public long FetchedTicks;
        }

        private static readonly Dictionary<string, Info> Cache = new Dictionary<string, Info>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, DateTime> Failed = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private static readonly object Sync = new object();
        private static DateTime _lastQueryUtc = DateTime.MinValue;
        private static DateTime _cooldownUntil = DateTime.MinValue;
        private static bool _loaded;

        public static string CacheFile = "";
        public static Action<string> Log;

        private const int QueryIntervalMs = 1500;
        private const int FailureCooldownSeconds = 300;

        public static int Count { get { lock (Sync) { return Cache.Count; } } }

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            lock (Sync)
            {
                if (_loaded) return;
                _loaded = true;
                LoadCache();
            }
        }

        private static void LoadCache()
        {
            try
            {
                if (string.IsNullOrEmpty(CacheFile) || !File.Exists(CacheFile)) return;
                foreach (string line in File.ReadAllLines(CacheFile, Encoding.UTF8))
                {
                    if (string.IsNullOrEmpty(line)) continue;
                    string[] parts = line.Split('\t');
                    if (parts.Length < 3) continue;
                    Info info = new Info();
                    info.Key = parts[0];
                    int tier;
                    if (!int.TryParse(parts[1], out tier) || tier <= 0) continue;
                    info.Tier = tier;
                    info.ClassCode = parts[2];
                    if (parts.Length >= 4) info.DisplayName = parts[3];
                    long ticks = 0;
                    if (parts.Length >= 5) long.TryParse(parts[4], out ticks);
                    info.FetchedTicks = ticks;
                    lock (Sync) { Cache[info.Key] = info; }
                }
                LogLine("vehicle info cache loaded count=" + Cache.Count);
            }
            catch (Exception ex)
            {
                LogLine("vehicle info cache load error: " + ex.Message);
            }
        }

        private static void SaveCache(Info info)
        {
            if (info == null || string.IsNullOrEmpty(CacheFile)) return;
            try
            {
                string dir = Path.GetDirectoryName(CacheFile);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string line = info.Key + "\t" + info.Tier + "\t" + info.ClassCode + "\t" + (info.DisplayName ?? "") + "\t" + info.FetchedTicks;
                lock (Sync)
                {
                    File.AppendAllText(CacheFile, line + "\r\n", new UTF8Encoding(false));
                    Cache[info.Key] = info;
                }
            }
            catch (Exception ex)
            {
                LogLine("vehicle info cache save error: " + ex.Message);
            }
        }

        public static bool TryGetCached(string vehicleType, out int tier, out string classCode)
        {
            tier = 0;
            classCode = "";
            if (string.IsNullOrEmpty(vehicleType)) return false;
            EnsureLoaded();
            lock (Sync)
            {
                Info info;
                if (!Cache.TryGetValue(vehicleType, out info)) return false;
                tier = info.Tier;
                classCode = info.ClassCode;
                return tier > 0 && !string.IsNullOrEmpty(classCode);
            }
        }

        /// <summary>先查本地缓存；没有则联网查一次官网，成功就保存到缓存文件。</summary>
        public static bool Resolve(string vehicleType, int typeCompDescr, out int tier, out string classCode, out string message)
        {
            tier = 0;
            classCode = "";
            message = "";
            if (string.IsNullOrEmpty(vehicleType))
            {
                message = "车辆名为空";
                return false;
            }
            if (TryGetCached(vehicleType, out tier, out classCode)) return true;

            lock (Sync)
            {
                if (Failed.ContainsKey(vehicleType) && (DateTime.UtcNow - Failed[vehicleType]).TotalSeconds < FailureCooldownSeconds)
                {
                    message = "查询失败冷却中（" + (int)(FailureCooldownSeconds - (DateTime.UtcNow - Failed[vehicleType]).TotalSeconds) + " 秒）";
                    return false;
                }
                if (DateTime.UtcNow < _cooldownUntil)
                {
                    message = "官网查询冷却中";
                    return false;
                }
                double since = (DateTime.UtcNow - _lastQueryUtc).TotalMilliseconds;
                if (since < QueryIntervalMs) Thread.Sleep((int)(QueryIntervalMs - since));
                _lastQueryUtc = DateTime.UtcNow;
            }

            try
            {
                Info info = QueryOfficial(vehicleType, typeCompDescr, out message);
                if (info != null && info.Tier > 0 && !string.IsNullOrEmpty(info.ClassCode))
                {
                    info.Key = vehicleType;
                    info.FetchedTicks = DateTime.UtcNow.Ticks;
                    SaveCache(info);
                    tier = info.Tier;
                    classCode = info.ClassCode;
                    return true;
                }
                lock (Sync) { Failed[vehicleType] = DateTime.UtcNow; }
                if (string.IsNullOrEmpty(message)) message = "官网没有解析到等级/车型";
                return false;
            }
            catch (Exception ex)
            {
                lock (Sync) { Failed[vehicleType] = DateTime.UtcNow; }
                message = ex.Message;
                LogLine("vehicle info query failed " + vehicleType + " : " + ex.Message);
                return false;
            }
        }

        /// <summary>批量解析（扫描后后台补全），跳过已有缓存和失败冷却中的车辆。</summary>
        public static void Prefetch(IEnumerable<string> vehicleTypes)
        {
            if (vehicleTypes == null) return;
            List<string> todo = new List<string>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string vt in vehicleTypes)
            {
                if (string.IsNullOrEmpty(vt) || !seen.Add(vt)) continue;
                int tier; string cls;
                if (TryGetCached(vt, out tier, out cls)) continue;
                todo.Add(vt);
            }
            if (todo.Count == 0) return;
            LogLine("vehicle info prefetch start count=" + todo.Count);
            Thread th = new Thread(delegate()
            {
                foreach (string vt in todo)
                {
                    int tier; string cls; string msg;
                    if (Resolve(vt, 0, out tier, out cls, out msg)) LogLine("vehicle info ok " + vt + " tier=" + tier + " class=" + cls);
                    else LogLine("vehicle info fail " + vt + " : " + msg);
                }
                LogLine("vehicle info prefetch done cached=" + Count);
            });
            th.IsBackground = true;
            th.Start();
        }

        public static string ClassName(string code)
        {
            switch (code)
            {
                case "LT": return "轻型坦克";
                case "MT": return "中型坦克";
                case "HT": return "重型坦克";
                case "TD": return "自行反坦克炮";
                case "SPG": return "自行火炮";
                default: return "";
            }
        }

        private static Info QueryOfficial(string vehicleType, int typeCompDescr, out string message)
        {
            message = "";
            string name = vehicleType;
            int colon = name.IndexOf(':');
            if (colon >= 0 && colon + 1 < name.Length) name = name.Substring(colon + 1);
            string q = Uri.EscapeDataString(name);

            List<string> searchUrls = new List<string>();
            if (typeCompDescr > 0)
            {
                searchUrls.Add("https://wotgame.cn/zh-cn/tankopedia/" + typeCompDescr + "-" + name + "/");
                searchUrls.Add("https://worldoftanks.asia/zh-sg/tankopedia/" + typeCompDescr + "-" + name + "/");
            }
            searchUrls.Add("https://wotgame.cn/zh-cn/tankopedia/?search=" + q);
            searchUrls.Add("https://wotgame.cn/zh-cn/tankopedia/?q=" + q);
            searchUrls.Add("https://worldoftanks.asia/zh-sg/tankopedia/?search=" + q);

            List<string> errors = new List<string>();
            foreach (string url in searchUrls)
            {
                try
                {
                    string html = Fetch(url);
                    if (string.IsNullOrEmpty(html)) { errors.Add(url + ": empty"); continue; }

                    Info parsed = ParsePage(html, name);
                    if (parsed != null) return parsed;

                    string detailUrl = FindDetailUrl(html, name, url);
                    if (!string.IsNullOrEmpty(detailUrl))
                    {
                        string detail = Fetch(detailUrl);
                        if (!string.IsNullOrEmpty(detail))
                        {
                            parsed = ParsePage(detail, name);
                            if (parsed != null) return parsed;
                        }
                    }
                    errors.Add(url + ": no parse");
                }
                catch (Exception ex)
                {
                    errors.Add(url + ": " + ex.Message);
                }
            }
            message = string.Join("; ", errors.ToArray());
            return null;
        }

        private static string Fetch(string url)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36";
            req.Accept = "text/html,application/xhtml+xml,application/json;q=0.9,*/*;q=0.8";
            req.Headers["Accept-Language"] = "zh-CN,zh;q=0.9";
            req.Timeout = 6000;
            req.ReadWriteTimeout = 6000;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            try
            {
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream s = resp.GetResponseStream())
                {
                    if (s == null) return "";
                    using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                    {
                        string text = r.ReadToEnd();
                        if (text.Length > 2000000) text = text.Substring(0, 2000000);
                        return text;
                    }
                }
            }
            finally
            {
                req.Abort();
            }
        }

        private static string FindDetailUrl(string html, string name, string baseUrl)
        {
            Match m = Regex.Match(html, "tankopedia/(\\d+)-([A-Za-z0-9_\\-]+)/", RegexOptions.IgnoreCase);
            while (m.Success)
            {
                string slug = m.Groups[2].Value;
                if (slug.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf(slug, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Uri b = new Uri(baseUrl);
                    return b.GetLeftPart(UriPartial.Authority) + "/zh-cn/tankopedia/" + m.Groups[1].Value + "-" + slug + "/";
                }
                m = m.NextMatch();
            }
            return "";
        }

        private static Info ParsePage(string html, string name)
        {
            if (string.IsNullOrEmpty(html)) return null;
            Info info = new Info();
            info.DisplayName = name;

            info.Tier = ParseTierFromHtml(html);
            info.ClassCode = ParseClassFromHtml(html);
            if (info.Tier <= 0 || string.IsNullOrEmpty(info.ClassCode))
            {
                ParseFromNextData(html, info);
            }
            if (info.Tier > 0 && !string.IsNullOrEmpty(info.ClassCode)) return info;
            return null;
        }

        private static int ParseTierFromHtml(string html)
        {
            Match m = Regex.Match(html, "等级\\s*(?:<[^>]*>\\s*)*(?:(?:等级)\\s*(?:<[^>]*>\\s*)*)?([IVXLC]+)", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                int v = RomanToInt(m.Groups[1].Value);
                if (v >= 1 && v <= 11) return v;
            }
            m = Regex.Match(html, "\\b(?:level|tier)\\b[^0-9]{0,40}(\\d{1,2})", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                int v;
                if (int.TryParse(m.Groups[1].Value, out v) && v >= 1 && v <= 11) return v;
            }
            return 0;
        }

        private static string ParseClassFromHtml(string html)
        {
            int i = html.IndexOf("类型", StringComparison.Ordinal);
            if (i >= 0)
            {
                string seg = html.Substring(i, Math.Min(2000, html.Length - i));
                if (seg.IndexOf("轻型坦克", StringComparison.Ordinal) >= 0) return "LT";
                if (seg.IndexOf("中型坦克", StringComparison.Ordinal) >= 0) return "MT";
                if (seg.IndexOf("重型坦克", StringComparison.Ordinal) >= 0) return "HT";
                if (seg.IndexOf("自行反坦克炮", StringComparison.Ordinal) >= 0 || seg.IndexOf("坦克歼击车", StringComparison.Ordinal) >= 0) return "TD";
                if (seg.IndexOf("自行火炮", StringComparison.Ordinal) >= 0) return "SPG";
            }
            return ParseClassCode(html);
        }

        private static string ParseClassCode(string html)
        {
            string[] codes = new string[] { "lightTank", "mediumTank", "heavyTank", "AT-SPG", "SPG" };
            string[] maps = new string[] { "LT", "MT", "HT", "TD", "SPG" };
            for (int i = 0; i < codes.Length; i++)
            {
                if (html.IndexOf("\"" + codes[i] + "\"", StringComparison.OrdinalIgnoreCase) >= 0) return maps[i];
                if (html.IndexOf(codes[i], StringComparison.OrdinalIgnoreCase) >= 0) return maps[i];
            }
            return "";
        }

        private static void ParseFromNextData(string html, Info info)
        {
            int i = html.IndexOf("__NEXT_DATA__", StringComparison.Ordinal);
            if (i < 0) return;
            int end = html.IndexOf("</script>", i, StringComparison.OrdinalIgnoreCase);
            if (end <= i) return;
            string json = html.Substring(i, end - i);
            Match m = Regex.Match(json, "\"level\"\\s*:\\s*(\\d{1,2})");
            if (m.Success && info.Tier <= 0)
            {
                int v;
                if (int.TryParse(m.Groups[1].Value, out v) && v >= 1 && v <= 11) info.Tier = v;
            }
            if (string.IsNullOrEmpty(info.ClassCode))
            {
                Match c = Regex.Match(json, "\"type\"\\s*:\\s*\"(lightTank|mediumTank|heavyTank|AT-SPG|SPG)\"");
                if (c.Success) info.ClassCode = ParseClassCode(c.Value);
            }
        }

        private static int RomanToInt(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            s = s.ToUpperInvariant();
            int[] vals = new int[] { 10, 9, 5, 4, 1 };
            string[] syms = new string[] { "X", "IX", "V", "IV", "I" };
            int total = 0;
            for (int i = 0; i < syms.Length; i++)
            {
                while (s.StartsWith(syms[i], StringComparison.Ordinal))
                {
                    total += vals[i];
                    s = s.Substring(syms[i].Length);
                }
            }
            return total;
        }

        /// <summary>测试用：解析一段官网坦克百科 HTML。</summary>
        public static bool ParseHtmlForTest(string html, string name, out int tier, out string classCode)
        {
            tier = 0; classCode = "";
            Info info = ParsePage(html, name);
            if (info == null) return false;
            tier = info.Tier; classCode = info.ClassCode;
            return tier > 0 && !string.IsNullOrEmpty(classCode);
        }

        private static void LogLine(string msg)
        {
            try { if (Log != null) Log("VEH " + msg); } catch { }
        }
    }
}



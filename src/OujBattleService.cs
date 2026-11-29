using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Security.Cryptography;

namespace WotBanMonitor
{
    public sealed class OujBattleSummary
    {
        public string ArenaId = "";
        public string Tank = "";
        public string Mode = "";
        public string Result = "";
        public int Win;       // 1 胜 / 0 负 / 2 平
        public int BoxScore;
        public DateTime Time;
    }

    public sealed class OujBattleDetail
    {
        public int Damage;
        public int Kills;
        public int Xp;
        public int Blocked;
        public int Assisted;
        public int Spotted;
        public int DefensePoints;
        public int Shots;
        public int Piercings;
        public int HitsReceived;
        public int PotentialDamage;
        public int Mileage;
        public bool Survived;
        public int TypeCompDescr;
        public int BoxScore;
        public bool Ok;
    }

    /// <summary>偶游战斗日志：最近战绩列表与单场详情。</summary>
    public static class OujBattleService
    {
        private const string ListUrl = "https://wotbox.ouj.com/wotbox/index.php?r=default/battlelog&pn=";
        private const string DetailUrl = "https://wotapp.ouj.com/?r=wotboxapi/battledetail&pn=";
        private const string Referer = "https://wotbox.ouj.com/wotbox/index.php?r=default/battlelog";

        public static List<OujBattleSummary> LoadRecent(string nick, int maxPages, out string error)
        {
            error = null;
            List<OujBattleSummary> list = new List<OujBattleSummary>();
            if (string.IsNullOrEmpty(nick)) { error = "昵称为空"; return list; }
            if (maxPages < 1) maxPages = 1;
            try
            {
                for (int p = 1; p <= maxPages; p++)
                {
                    string cacheName = "list_" + Hash(nick) + "_p" + p + ".html";
                    string html;
                    int before = list.Count;
                    if (TryReadCache(cacheName, TimeSpan.FromMinutes(20), out html))
                    {
                        ParsePage(html, list);
                    }
                    else
                    {
                        try
                        {
                            html = Get(ListUrl + Uri.EscapeDataString(nick) + "&p=" + p);
                            SaveCache(cacheName, html);
                            ParsePage(html, list);
                        }
                        catch
                        {
                            if (TryReadCache(cacheName, TimeSpan.MaxValue, out html)) ParsePage(html, list);
                            else throw;
                        }
                    }
                    if (list.Count == before) break;
                    if (html.IndexOf("class=\"next\"", StringComparison.Ordinal) < 0) break;
                }
            }
            catch (Exception ex) { error = ex.Message; }
            return list;
        }

        private static void ParsePage(string html, List<OujBattleSummary> list)
        {
            MatchCollection blocks = Regex.Matches(html, "(?is)<li[^>]*class=\"[^\"]*log-list[^\"]*\"[^>]*arena-id=\"(\\d+)\"[^>]*>(.*?)</li>");
            foreach (Match m in blocks)
            {
                OujBattleSummary b = new OujBattleSummary();
                b.ArenaId = m.Groups[1].Value;
                string body = m.Groups[2].Value;
                Match tank = Regex.Match(body, "class=\"list-tank-title\"[^>]*>([^<]+)<");
                if (tank.Success) b.Tank = WebUtility.HtmlDecode(tank.Groups[1].Value.Trim());
                Match state = Regex.Match(body, "class=\"state (victory|fail|even)\"");
                if (state.Success)
                {
                    b.Result = state.Groups[1].Value == "victory" ? "胜利" : (state.Groups[1].Value == "fail" ? "失败" : "平局");
                    b.Win = state.Groups[1].Value == "victory" ? 1 : (state.Groups[1].Value == "fail" ? 0 : 2);
                }
                Match game = Regex.Match(body, "class=\"game\"[^>]*>([^<]*)<em[^>]*>(\\d+)</em>");
                if (game.Success)
                {
                    b.Mode = WebUtility.HtmlDecode(game.Groups[1].Value.Trim());
                    int v; if (int.TryParse(game.Groups[2].Value, out v)) b.BoxScore = v;
                }
                Match time = Regex.Match(body, "class=\"list-cont-time\"[^>]*>([^<]+)<");
                if (time.Success) b.Time = ParseTime(time.Groups[1].Value.Trim());
                if (!string.IsNullOrEmpty(b.ArenaId)) list.Add(b);
            }
        }

        private static DateTime ParseTime(string text)
        {
            DateTime now = DateTime.Now;
            DateTime dt;
            if (DateTime.TryParseExact(text, "MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
            {
                dt = new DateTime(now.Year, dt.Month, dt.Day, dt.Hour, dt.Minute, 0);
                if (dt > now.AddDays(2)) dt = dt.AddYears(-1);
                return dt;
            }
            return now;
        }

        public static OujBattleDetail FetchDetail(string nick, string arenaId, out string error)
        {
            error = null;
            OujBattleDetail d = new OujBattleDetail();
            if (string.IsNullOrEmpty(nick) || string.IsNullOrEmpty(arenaId)) { error = "参数为空"; return d; }
            try
            {
                string cacheName = "detail_" + Hash(arenaId) + ".json";
                string json;
                if (!TryReadCache(cacheName, TimeSpan.MaxValue, out json))
                {
                    json = Get(DetailUrl + Uri.EscapeDataString(nick) + "&arena_id=" + Uri.EscapeDataString(arenaId));
                    SaveCache(cacheName, json);
                }
                json = json.Trim();
                if (json.StartsWith("(")) json = json.Substring(1);
                if (json.EndsWith(")")) json = json.Substring(0, json.Length - 1);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 32 * 1024 * 1024;
                Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
                object resultObj;
                Dictionary<string, object> result = root != null && root.TryGetValue("result", out resultObj) ? resultObj as Dictionary<string, object> : null;
                if (result == null) { error = "详情为空"; return d; }
                foreach (string teamKey in new string[] { "team_a", "team_b" })
                {
                    object teamObj;
                    object[] team = result.TryGetValue(teamKey, out teamObj) ? teamObj as object[] : null;
                    if (team == null) continue;
                    foreach (object item in team)
                    {
                        Dictionary<string, object> p = item as Dictionary<string, object>;
                        if (p == null) continue;
                        string name = ToStr(p, "name");
                        if (!string.Equals(name, nick, StringComparison.OrdinalIgnoreCase)) continue;
                        d.BoxScore = ToInt(p, "combat");
                        object vObj;
                        Dictionary<string, object> v = p.TryGetValue("vehicle", out vObj) ? vObj as Dictionary<string, object> : null;
                        if (v == null) break;
                        d.Damage = ToInt(v, "damageDealt");
                        d.Kills = ToInt(v, "kills");
                        d.Xp = ToInt(v, "xp");
                        d.Blocked = ToInt(v, "damageBlockedByArmor");
                        d.Assisted = ToInt(v, "damageAssistedTrack") + ToInt(v, "damageAssistedRadio") + ToInt(v, "damageAssistedStun");
                        d.Spotted = ToInt(v, "spotted");
                        d.Shots = ToInt(v, "shots");
                        d.Piercings = ToInt(v, "piercings");
                        d.HitsReceived = ToInt(v, "directHitsReceived");
                        d.PotentialDamage = ToInt(v, "potentialDamageReceived");
                        d.Mileage = ToInt(v, "mileage");
                        d.TypeCompDescr = ToInt(v, "typeCompDescr");
                        d.Survived = ToInt(v, "deathReason") == -1;
                        d.Ok = true;
                        return d;
                    }
                }
                error = "详情里没有找到该玩家";
            }
            catch (Exception ex) { error = ex.Message; }
            return d;
        }

        private static int ToInt(Dictionary<string, object> d, string key)
        {
            object o;
            if (d == null || !d.TryGetValue(key, out o) || o == null) return 0;
            try { return Convert.ToInt32(o, CultureInfo.InvariantCulture); } catch { return 0; }
        }

        private static string ToStr(Dictionary<string, object> d, string key)
        {
            object o;
            if (d == null || !d.TryGetValue(key, out o) || o == null) return "";
            return Convert.ToString(o);
        }

        private static string CacheDir()
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WOTBanMonitor", "ouj_battle_cache");
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                return dir;
            }
            catch { return null; }
        }

        private static string Hash(string text)
        {
            try
            {
                using (MD5 md5 = MD5.Create())
                {
                    byte[] b = md5.ComputeHash(Encoding.UTF8.GetBytes(text ?? ""));
                    StringBuilder sb = new StringBuilder();
                    for (int i = 0; i < b.Length; i++) sb.Append(b[i].ToString("x2"));
                    return sb.ToString();
                }
            }
            catch { return "x"; }
        }

        private static bool TryReadCache(string name, TimeSpan maxAge, out string text)
        {
            text = null;
            try
            {
                string dir = CacheDir();
                if (dir == null) return false;
                string p = Path.Combine(dir, name);
                if (!File.Exists(p)) return false;
                if (maxAge != TimeSpan.MaxValue && DateTime.UtcNow - File.GetLastWriteTimeUtc(p) > maxAge) return false;
                text = File.ReadAllText(p, Encoding.UTF8);
                return !string.IsNullOrEmpty(text);
            }
            catch { return false; }
        }

        private static void SaveCache(string name, string text)
        {
            try
            {
                string dir = CacheDir();
                if (dir == null || string.IsNullOrEmpty(text)) return;
                File.WriteAllText(Path.Combine(dir, name), text, new UTF8Encoding(false));
            }
            catch { }
        }
        private static string Get(string url)
        {
            if (url.IndexOf("wotapp.ouj.com", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                try
                {
                    using (WebClient wc = new WebClient())
                    {
                        wc.Headers[HttpRequestHeader.UserAgent] = "Mozilla/5.0";
                        wc.Headers[HttpRequestHeader.Referer] = Referer;
                        wc.Headers[HttpRequestHeader.Accept] = "*/*";
                        wc.Headers[HttpRequestHeader.AcceptLanguage] = "zh-CN,zh;q=0.9";
                        string text = wc.DownloadString(url);
                        if (!string.IsNullOrEmpty(text)) return text;
                    }
                }
                catch { }
            }
            return OujPowerService.FetchAny(url);
        }
    }
}






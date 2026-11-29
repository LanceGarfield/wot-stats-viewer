using System;
using System.IO;
using System.Net;
using System.Text;

namespace WotBanMonitor
{
    /// <summary>启动时预热“我的账号”官方战绩：查询成功后写入 official_cache.txt，供信息卡/账号页直接使用。</summary>
    public static class OfficialPrefetch
    {
        public static Action<string> Log;

        public static bool TryFetchAndCache(string accountId, out string message)
        {
            message = "";
            if (string.IsNullOrEmpty(accountId)) { message = "账号ID为空"; return false; }
            string path = OfficialCachePath();
            if (string.IsNullOrEmpty(path)) { message = "无法定位缓存目录"; return false; }
            try
            {
                // 已有 6 小时内缓存则直接用，不再联网
                if (HasFreshCache(path, accountId)) { message = "已有缓存"; return true; }
                string json = Fetch(accountId, out message);
                if (string.IsNullOrEmpty(json)) return false;
                Save(path, accountId, json);
                message = "OK";
                return true;
            }
            catch (Exception ex)
            {
                message = ex.Message;
                LogLine("official prefetch error " + accountId + " : " + ex.Message);
                return false;
            }
        }

        private static string OfficialCachePath()
        {
            try { return Path.Combine(Program.DataDir(), "official_cache.txt"); }
            catch { return ""; }
        }

        private static bool HasFreshCache(string path, string accountId)
        {
            try
            {
                if (!File.Exists(path)) return false;
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string[] parts = line.Split('\t');
                    if (parts.Length < 2 || !string.Equals(parts[0], accountId, StringComparison.OrdinalIgnoreCase)) continue;
                    if (parts.Length < 3) return false;
                    long ticks;
                    if (!long.TryParse(parts[2], out ticks)) return false;
                    return (DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc)).TotalHours < 6;
                }
            }
            catch { }
            return false;
        }

        private static void Save(string path, string accountId, string json)
        {
            try
            {
                string line = accountId + "\t" + Convert.ToBase64String(Encoding.UTF8.GetBytes(json)) + "\t" + DateTime.UtcNow.Ticks;
                File.AppendAllText(path, line + "\r\n", new UTF8Encoding(false));
                LogLine("official prefetch cached " + accountId);
            }
            catch (Exception ex) { LogLine("official prefetch save error: " + ex.Message); }
        }

        private static string Fetch(string accountId, out string message)
        {
            message = "";
            string url = "https://wotgame.cn/wotup/profile/summary/?spa_id=" + Uri.EscapeDataString(accountId) + "&battle_type=random";
            string err = "";
            for (int attempt = 1; attempt <= 2; attempt++)
            {
                try
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                    req.Method = "GET";
                    req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36";
                    req.Accept = "application/json,text/plain,*/*";
                    req.Headers["Accept-Language"] = "zh-CN,zh;q=0.9";
                    req.Timeout = 9000;
                    req.ReadWriteTimeout = 9000;
                    req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    using (Stream s = resp.GetResponseStream())
                    {
                        if (s == null) { err = "无响应"; continue; }
                        using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                        {
                            string text = r.ReadToEnd();
                            if (!string.IsNullOrEmpty(text) && text.IndexOf("\"data\"", StringComparison.Ordinal) >= 0)
                            {
                                LogLine("official prefetch ok " + accountId + " len=" + text.Length);
                                return text;
                            }
                            err = "返回内容无效";
                        }
                    }
                }
                catch (Exception ex)
                {
                    err = ex.Message;
                    LogLine("official prefetch attempt " + attempt + " fail " + accountId + " : " + ex.Message);
                }
            }
            message = err;
            return null;
        }

        private static void LogLine(string msg)
        {
            try { if (Log != null) Log(msg); } catch { }
        }
    }
}

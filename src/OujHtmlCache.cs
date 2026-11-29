using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace WotBanMonitor
{
    /// <summary>偶游完整页面 HTML 的本地缓存：启动时预取“我的账号”后，账号页直接读缓存，不再联网。</summary>
    public static class OujHtmlCache
    {
        public static string CacheFile = "";
        public static Action<string> Log;

        public static void Save(string key, string html)
        {
            if (string.IsNullOrEmpty(CacheFile) || string.IsNullOrEmpty(key) || string.IsNullOrEmpty(html)) return;
            try
            {
                string line = key + "\t" + Convert.ToBase64String(Encoding.UTF8.GetBytes(html)) + "\t" + DateTime.UtcNow.Ticks;
                File.AppendAllText(CacheFile, line + "\r\n", new UTF8Encoding(false));
                LogLine("ouj html cached " + key + " len=" + html.Length);
            }
            catch (Exception ex) { LogLine("ouj html cache save error: " + ex.Message); }
        }

        public static bool TryLoad(string key, out string html, out long ticks)
        {
            html = null;
            ticks = 0;
            if (string.IsNullOrEmpty(CacheFile) || string.IsNullOrEmpty(key) || !File.Exists(CacheFile)) return false;
            try
            {
                foreach (string line in File.ReadAllLines(CacheFile, Encoding.UTF8))
                {
                    string[] parts = line.Split('\t');
                    if (parts.Length < 2 || !string.Equals(parts[0], key, StringComparison.OrdinalIgnoreCase)) continue;
                    html = Encoding.UTF8.GetString(Convert.FromBase64String(parts[1]));
                    if (parts.Length >= 3) long.TryParse(parts[2], out ticks);
                    return !string.IsNullOrEmpty(html);
                }
            }
            catch (Exception ex) { LogLine("ouj html cache load error: " + ex.Message); }
            return false;
        }

        private static void LogLine(string msg)
        {
            try { if (Log != null) Log(msg); } catch { }
        }
    }
}

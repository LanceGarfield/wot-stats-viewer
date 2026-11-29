using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace WotBanMonitor
{
    /// <summary>
    /// 封禁名单自动更新：
    ///   1) 到坦克世界官网公告里探测最新的「账号封禁公告」（banwave_MMDD）；
    ///   2) 打开官方封禁名单页 wot.360.cn/fjmd（JS 渲染，依次尝试：直接请求 → IE 内核 → Edge 无头浏览器）；
    ///   3) 解析表格行（日期 / 昵称 / 原因 / 时长）并合并到程序目录 bans_import.tsv。
    /// </summary>
    public static class BanUpdater
    {
        public const string ListUrl = "https://wot.360.cn/fjmd/index.html";
        private const string AnnouncementPrefix = "https://wotgame.cn/zh-cn/news/announcement/banwave_";

        /// <summary>数据/日志目录（主程序设置为 %LOCALAPPDATA%\WOTBanMonitor）。</summary>
        public static string DataDir = "";

        private static string CheckFile() { return Path.Combine(Dir(), "ban_check.txt"); }

        private static string ReadCheckDay()
        {
            try { string p = CheckFile(); if (File.Exists(p)) return File.ReadAllText(p).Trim(); } catch { }
            return "";
        }

        private static void WriteCheckDay()
        {
            try { File.WriteAllText(CheckFile(), DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)); } catch { }
        }

        private static string Dir()
        {
            try { if (!string.IsNullOrEmpty(DataDir)) return DataDir; } catch { }
            try { return AppDomain.CurrentDomain.BaseDirectory; } catch { return Path.GetTempPath(); }
        }

        /// <summary>诊断日志（主程序注入 net.log）。</summary>
        public static Action<string> Log;

        private static void L(string message)
        {
            try { if (Log != null) Log(message); } catch { }
        }

        /// <summary>
        /// 执行一次检查/更新。
        /// force=true 时即使没有更新的公告也会抓取名单页（用于手动按钮验证抓取能力）。
        /// 返回是否写入了新数据。
        /// </summary>
        public static bool CheckAndUpdate(BanDatabase db, bool force, out string message, out int added)
        {
            added = 0;
            message = "";
            try
            {
                if (db == null) { message = "封号库未初始化"; return false; }
                string latest = FindLatestAnnouncementDay();
                bool newer = latest != null && (db.LatestDay.Length != 10 || string.CompareOrdinal(latest, db.LatestDay) > 0);
                if (!force && !newer)
                {
                    message = latest == null
                        ? "没有在官网找到近期的「账号封禁公告」，稍后再试。"
                        : "已是最新：官网最新公告 " + latest + "，当前封号库最新 " + db.LatestDay + "。";
                    return false;
                }

                string html;
                string mode;
                List<BanDbRow> rows = FetchRows(out html, out mode);
                if (rows.Count == 0)
                {
                    message = "检测到官网封禁公告（" + (latest == null ? "—" : latest) + "），但封禁名单页是动态加载，自动抓取没成功。\r\n"
                        + "已依次尝试：直接请求、IE 内核渲染、Edge 无头浏览器；页面已保存到数据目录 ban_page_*.html。\r\n"
                        + "可点左侧「打开封禁名单」手动查看，或把 ban_page_*.html 发给开发者分析。";
                    return false;
                }

                string storePath = Path.Combine(Dir(), "bans_import.tsv");
                added = MergeToStore(storePath, rows);
                db.BulkStorePath = storePath;
                db.Load();
                message = string.Format("封禁名单已抓取（{0}）：官网名单 {1} 条，新增/更新 {2} 个昵称；当前封号库 {3:N0} 条，最新日期 {4}。",
                    mode, rows.Count, added, db.Count, string.IsNullOrEmpty(db.LatestDay) ? "—" : db.LatestDay);
                return true;
            }
            catch (Exception ex)
            {
                message = "检查封禁名单失败：" + ex.Message;
                return false;
            }
        }

        /// <summary>依次尝试多种方式抓取封禁名单页并解析。</summary>
        private static List<BanDbRow> FetchRows(out string html, out string mode)
        {
            html = null;
            mode = "";
            // 1) 普通 HTTP 请求（若页面恰好服务端渲染就能直接拿到）
            try { html = HttpGet(ListUrl); }
            catch (Exception ex) { L("ban fetch plain failed: " + ex.Message); }
            List<BanDbRow> rows = ParseRows(html);
            if (rows.Count > 0) { mode = "直接请求"; return rows; }
            SaveDump("plain", html);

            // 2) IE 内核渲染（STA 线程 + IE COM，兼容页面里的老式 AJAX）
            try
            {
                string ieHtml = FetchWithIe(ListUrl, 15000);
                if (!string.IsNullOrEmpty(ieHtml))
                {
                    rows = ParseRows(ieHtml);
                    if (rows.Count > 0) { html = ieHtml; mode = "IE内核渲染"; return rows; }
                    SaveDump("ie", ieHtml);
                }
            }
            catch (Exception ex) { L("ban fetch ie failed: " + ex.Message); }

            // 3) Edge / Chrome 无头浏览器渲染
            try
            {
                string edgeHtml = FetchWithHeadless(ListUrl, 20000);
                if (!string.IsNullOrEmpty(edgeHtml))
                {
                    rows = ParseRows(edgeHtml);
                    if (rows.Count > 0) { html = edgeHtml; mode = "Edge无头浏览器"; return rows; }
                    SaveDump("edge", edgeHtml);
                }
            }
            catch (Exception ex) { L("ban fetch edge failed: " + ex.Message); }

            return new List<BanDbRow>();
        }

        /// <summary>探测最近 14 天里最新的账号封禁公告日期（yyyy-MM-dd）。</summary>
        private static string FindLatestAnnouncementDay()
        {
            DateTime today = DateTime.Now.Date;
            for (int i = 0; i <= 10; i++)
            {
                DateTime d = today.AddDays(-i);
                string dayText = d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                string url = AnnouncementPrefix + d.ToString("MMdd", CultureInfo.InvariantCulture) + "/";
                try
                {
                    string html = HttpGet(url);
                    if (string.IsNullOrEmpty(html)) continue;
                    // 必须是该日期对应的公告正文，避免 404 页面“最新新闻”里出现别的封禁公告造成误判
                    if (html.IndexOf(dayText + "账号封禁公告", StringComparison.Ordinal) >= 0
                        || html.IndexOf(dayText + "使用脚本", StringComparison.Ordinal) >= 0)
                    {
                        return dayText;
                    }
                }
                catch { }
            }
            return null;
        }

        public static int MergeToStore(string storePath, List<BanDbRow> rows)
        {
            Dictionary<string, BanDbRow> map = new Dictionary<string, BanDbRow>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(storePath))
            {
                foreach (string line in File.ReadAllLines(storePath, Encoding.UTF8))
                {
                    if (string.IsNullOrEmpty(line)) continue;
                    string[] p = line.Split('\t');
                    if (p.Length < 1) continue;
                    string nick = BanDatabase.CleanNick(p[0]);
                    if (nick.Length == 0 || nick == "nickname") continue;
                    BanDbRow r = new BanDbRow();
                    r.Nickname = nick;
                    r.Reason = p.Length > 1 ? p[1] : "";
                    r.Duration = p.Length > 2 ? p[2] : "";
                    r.Day = p.Length > 3 ? p[3] : "";
                    r.Wgid = p.Length > 4 ? p[4] : "";
                    r.Count = 1;
                    if (p.Length > 5)
                    {
                        int c;
                        if (int.TryParse(p[5], out c) && c > 0) r.Count = c;
                    }
                    map[nick] = r;
                }
            }
            int changed = 0;
            foreach (BanDbRow row in rows)
            {
                if (string.IsNullOrEmpty(row.Nickname)) continue;
                BanDbRow old;
                if (map.TryGetValue(row.Nickname, out old))
                {
                    if (string.CompareOrdinal(row.Day, old.Day) > 0)
                    {
                        old.Day = row.Day;
                        old.Reason = row.Reason;
                        old.Duration = row.Duration;
                        if (!string.IsNullOrEmpty(row.Wgid)) old.Wgid = row.Wgid;
                        old.Count = Math.Max(old.Count, row.Count);
                        changed++;
                    }
                }
                else
                {
                    map[row.Nickname] = row;
                    changed++;
                }
            }
            StringBuilder sb = new StringBuilder();
            sb.Append("nickname\treason\tduration\tday\twgid\tcount\r\n");
            List<string> names = new List<string>(map.Keys);
            names.Sort(StringComparer.OrdinalIgnoreCase);
            foreach (string n in names)
            {
                BanDbRow r = map[n];
                sb.Append(r.Nickname).Append('\t')
                  .Append(r.Reason).Append('\t')
                  .Append(r.Duration).Append('\t')
                  .Append(r.Day).Append('\t')
                  .Append(r.Wgid).Append('\t')
                  .Append(r.Count).Append("\r\n");
            }
            File.WriteAllText(storePath, sb.ToString(), new UTF8Encoding(false));
            return changed;
        }

        /// <summary>用内置浏览器（Edge 无头优先，IE 内核兜底，最后直接请求）渲染并返回页面 HTML。</summary>
        public static string FetchRenderedHtml(string url, int waitMs)
        {
            string best = null;
            try
            {
                string edge = FetchWithHeadless(url, waitMs + 5000);
                if (!string.IsNullOrEmpty(edge)) best = edge;
            }
            catch (Exception ex) { L("render edge failed: " + ex.Message); }
            if (string.IsNullOrEmpty(best) || best.Length < 500)
            {
                try
                {
                    string ie = FetchWithIe(url, waitMs);
                    if (!string.IsNullOrEmpty(ie) && (best == null || ie.Length > best.Length)) best = ie;
                }
                catch (Exception ex) { L("render ie failed: " + ex.Message); }
            }
            if (string.IsNullOrEmpty(best))
            {
                try { best = HttpGet(url); } catch { }
            }
            return best;
        }
        /// <summary>从官方封禁名单页 HTML 中提取 日期/昵称/原因/时长。</summary>
        public static List<BanDbRow> ParseRows(string html)
        {
            List<BanDbRow> rows = new List<BanDbRow>();
            if (string.IsNullOrEmpty(html)) return rows;
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // 1) 表格行：<tr><td>日期</td><td>昵称</td><td>原因</td><td>时长</td></tr>
            MatchCollection trs = Regex.Matches(html, @"<tr[^>]*>([\s\S]*?)</tr>", RegexOptions.IgnoreCase);
            foreach (Match tr in trs)
            {
                List<string> cells = new List<string>();
                MatchCollection tds = Regex.Matches(tr.Groups[1].Value, @"<t[dh][^>]*>([\s\S]*?)</t[dh]>", RegexOptions.IgnoreCase);
                foreach (Match td in tds) cells.Add(CleanCell(td.Groups[1].Value));
                if (cells.Count < 4) continue;
                AddRow(rows, seen, cells[0], cells[1], cells[2], cells[3]);
            }

            // 2) 纯文本行：日期 昵称 原因 时长
            if (rows.Count == 0)
            {
                string text = Regex.Replace(html, @"<[^>]*>", " ");
                text = WebUtility.HtmlDecode(text);
                string[] lines = Regex.Split(text, @"\r?\n");
                Regex lineRe = new Regex(@"^\s*(\d{4}-\d{2}-\d{2})\s+(\S.{0,68}?)\s+(违规[^\s]*|使用违规[^\s]*)\s+(永久|\d+\s*天)\s*$", RegexOptions.IgnoreCase);
                foreach (string raw in lines)
                {
                    Match m = lineRe.Match(raw.Trim());
                    if (m.Success) AddRow(rows, seen, m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value, m.Groups[4].Value);
                }
            }
            return rows;
        }

        private static void AddRow(List<BanDbRow> rows, HashSet<string> seen, string day, string nick, string reason, string duration)
        {
            day = (day ?? "").Trim();
            nick = BanDatabase.CleanNick(nick);
            reason = (reason ?? "").Trim();
            duration = (duration ?? "").Trim();
            if (!Regex.IsMatch(day, @"^\d{4}-\d{2}-\d{2}$")) return;
            if (nick.Length == 0 || nick.Length > 70) return;
            if (nick.IndexOf('\t') >= 0 || nick.IndexOf('\n') >= 0) return;
            if (!seen.Add(nick)) return;
            BanDbRow r = new BanDbRow();
            r.Nickname = nick;
            r.Day = day;
            r.Reason = reason;
            r.Duration = duration;
            r.Count = 1;
            rows.Add(r);
        }

        private static string CleanCell(string html)
        {
            if (string.IsNullOrEmpty(html)) return "";
            string s = Regex.Replace(html, @"<[^>]*>", " ");
            s = WebUtility.HtmlDecode(s);
            s = Regex.Replace(s, @"\s+", " ").Trim();
            return s;
        }

        // ------------------------------------------------------------ 抓取方式

        private static string HttpGet(string url)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36";
                req.Accept = "text/html,application/xhtml+xml,*/*";
                try { req.Headers.Add("Accept-Language", "zh-CN,zh;q=0.9"); } catch { }
                try { req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate; } catch { }
                req.Timeout = 8000;
                req.ReadWriteTimeout = 8000;
                req.KeepAlive = false;
                req.AllowAutoRedirect = true;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream s = resp.GetResponseStream())
                using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                {
                    return r.ReadToEnd();
                }
            }
            catch (WebException ex)
            {
                try
                {
                    if (ex.Response != null)
                    {
                        using (Stream s = ex.Response.GetResponseStream())
                        using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                        {
                            return r.ReadToEnd();
                        }
                    }
                }
                catch { }
                throw;
            }
        }

        /// <summary>IE 内核渲染：在 STA 线程里用 IE COM 打开页面并轮询 innerHTML。</summary>
        private static string FetchWithIe(string url, int waitMs)
        {
            string result = null;
            Thread th = new Thread(delegate()
            {
                try { result = FetchWithIeCore(url, waitMs); }
                catch { }
            });
            try { th.SetApartmentState(ApartmentState.STA); } catch { }
            th.IsBackground = true;
            th.Start();
            th.Join(waitMs + 8000);
            return result;
        }

        private static string FetchWithIeCore(string url, int waitMs)
        {
            Type ieType = Type.GetTypeFromProgID("InternetExplorer.Application");
            if (ieType == null) { L("IE COM not available"); return null; }
            object ie = null;
            try
            {
                ie = Activator.CreateInstance(ieType);
                ieType.InvokeMember("Visible", BindingFlags.SetProperty, null, ie, new object[] { false });
                ieType.InvokeMember("Silent", BindingFlags.SetProperty, null, ie, new object[] { true });
                ieType.InvokeMember("Navigate", BindingFlags.InvokeMethod, null, ie, new object[] { url });
                DateTime deadline = DateTime.UtcNow.AddMilliseconds(waitMs);
                string best = null;
                while (DateTime.UtcNow < deadline)
                {
                    Thread.Sleep(500);
                    string html = GetIeHtml(ieType, ie);
                    if (!string.IsNullOrEmpty(html) && html.Length > 800) best = html;
                    if (best != null && ParseRows(best).Count > 0) break;
                }
                L("IE render html len=" + (best == null ? 0 : best.Length));
                return best;
            }
            catch (Exception ex) { L("IE COM error: " + ex.Message); return null; }
            finally
            {
                try { if (ie != null) ieType.InvokeMember("Quit", BindingFlags.InvokeMethod, null, ie, null); } catch { }
            }
        }

        private static string GetIeHtml(Type ieType, object ie)
        {
            try
            {
                object doc = ieType.InvokeMember("Document", BindingFlags.GetProperty, null, ie, null);
                if (doc == null) return null;
                object body = doc.GetType().InvokeMember("body", BindingFlags.GetProperty, null, doc, null);
                if (body == null) return null;
                object html = body.GetType().InvokeMember("innerHTML", BindingFlags.GetProperty, null, body, null);
                return html as string;
            }
            catch { return null; }
        }

        /// <summary>Edge / Chrome 无头浏览器渲染并输出 DOM。</summary>
        private static string FetchWithHeadless(string url, int budgetMs)
        {
            string exe = FindChromium();
            if (string.IsNullOrEmpty(exe)) { L("Edge/Chrome not found"); return null; }
            string profile = Path.Combine(Path.GetTempPath(), "wotban_headless_" + Guid.NewGuid().ToString("N"));
            string args = "--headless=new --disable-gpu --no-first-run --no-default-browser-check --disable-extensions "
                + "--user-data-dir=\"" + profile + "\" --virtual-time-budget=" + budgetMs + " --dump-dom \"" + url + "\"";
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = exe;
                psi.Arguments = args;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                using (Process p = Process.Start(psi))
                {
                    string stdout = p.StandardOutput.ReadToEnd();
                    if (!p.WaitForExit(30000))
                    {
                        try { p.Kill(); } catch { }
                    }
                    L("headless html len=" + (stdout == null ? 0 : stdout.Length));
                    return stdout;
                }
            }
            catch (Exception ex) { L("headless error: " + ex.Message); return null; }
            finally
            {
                try { if (Directory.Exists(profile)) Directory.Delete(profile, true); } catch { }
            }
        }

        private static string FindChromium()
        {
            List<string> candidates = new List<string>();
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            candidates.Add(Path.Combine(pf86, "Microsoft\\Edge\\Application\\msedge.exe"));
            candidates.Add(Path.Combine(pf, "Microsoft\\Edge\\Application\\msedge.exe"));
            candidates.Add(Path.Combine(local, "Microsoft\\Edge\\Application\\msedge.exe"));
            candidates.Add(Path.Combine(pf, "Google\\Chrome\\Application\\chrome.exe"));
            candidates.Add(Path.Combine(pf86, "Google\\Chrome\\Application\\chrome.exe"));
            candidates.Add(Path.Combine(local, "Google\\Chrome\\Application\\chrome.exe"));
            foreach (string c in candidates) if (!string.IsNullOrEmpty(c) && File.Exists(c)) return c;
            return null;
        }

        private static void SaveDump(string mode, string html)
        {
            try
            {
                if (string.IsNullOrEmpty(html)) return;
                string path = Path.Combine(Dir(), "ban_page_" + mode + ".html");
                string text = html.Length > 4 * 1024 * 1024 ? html.Substring(0, 4 * 1024 * 1024) : html;
                File.WriteAllText(path, text, new UTF8Encoding(false));
                L("ban page dumped: " + path + " len=" + html.Length);
            }
            catch { }
        }
    }
}





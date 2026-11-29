using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace WotBanMonitor
{
    /// <summary>
    /// 偶游战斗力后台查询服务：按昵称（优先账号ID）查询 wotbox.ouj.com 并缓存结果。
    /// 由于偶游站点可能拦截非浏览器请求（403），这里内置多套请求策略，
    /// 并保留 Edge/Chrome headless 兜底；成功的策略会被记住。
    /// </summary>
    public static class OujPowerService
    {
        private const string BaseUrl = "https://wotbox.ouj.com/wotbox/index.php?r=default/index";
        private static readonly object Sync = new object();
        private static readonly object StrategySync = new object();
        private static readonly object EdgeSync = new object();
        private static readonly Dictionary<string, int> Cache = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, long> CacheTicks = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        private const int CacheValidDays = 7;
        private static readonly HashSet<string> Loading = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> Failed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Semaphore Slots = new Semaphore(1, 1);
        private static DateTime _cooldownUntil = DateTime.MinValue;
        private static bool _cooldownLoaded;

        /// <summary>冷却记录文件（主程序设置为 exe 目录），用于跨启动保持冷却。</summary>
        public static string CooldownFile = "";
        /// <summary>偶游战力持久缓存文件（跨启动保留，避免重复查询）。</summary>
        public static string CacheFile = "";
        private static bool _cacheLoaded;

        private static void EnsureCacheLoaded()
        {
            if (_cacheLoaded) return;
            _cacheLoaded = true;
            try
            {
                if (string.IsNullOrEmpty(CacheFile) || !File.Exists(CacheFile)) return;
                foreach (string line in File.ReadAllLines(CacheFile, Encoding.UTF8))
                {
                    string[] parts = line.Split('\t');
                    if (parts.Length < 2) continue;
                    int p;
                    if (!int.TryParse(parts[1].Trim(), out p) || p <= 0) continue;
                    long t = 0;
                    if (parts.Length >= 3) long.TryParse(parts[2].Trim(), out t);
                    lock (Sync)
                    {
                        Cache[parts[0]] = p;
                        if (t > 0) CacheTicks[parts[0]] = t;
                    }
                }
            }
            catch { }
        }

        private static void SaveCacheEntry(string key, int power)
        {
            try
            {
                if (string.IsNullOrEmpty(CacheFile) || string.IsNullOrEmpty(key) || power <= 0) return;
                File.AppendAllText(CacheFile, key + "\t" + power + "\t" + DateTime.UtcNow.Ticks + "\r\n", new UTF8Encoding(false));
            }
            catch { }
        }

        private static void EnsureCooldownLoaded()
        {
            if (_cooldownLoaded) return;
            _cooldownLoaded = true;
            try
            {
                if (!string.IsNullOrEmpty(CooldownFile) && File.Exists(CooldownFile))
                {
                    long ticks;
                    if (long.TryParse(File.ReadAllText(CooldownFile).Trim(), out ticks))
                    {
                        DateTime until = new DateTime(ticks, DateTimeKind.Utc);
                        if (until > DateTime.UtcNow) _cooldownUntil = until;
                    }
                }
            }
            catch { }
        }

        /// <summary>偶游是否正在限流冷却中。</summary>
        public static bool IsCoolingDown
        {
            get { EnsureCooldownLoaded(); return DateTime.UtcNow < _cooldownUntil; }
        }

        public static int CooldownSecondsLeft
        {
            get
            {
                EnsureCooldownLoaded();
                double s = (_cooldownUntil - DateTime.UtcNow).TotalSeconds;
                return s > 0 ? (int)s : 0;
            }
        }

        private static void EnterCooldown(int seconds)
        {
            _cooldownUntil = DateTime.UtcNow.AddSeconds(seconds);
            try
            {
                if (!string.IsNullOrEmpty(CooldownFile)) File.WriteAllText(CooldownFile, _cooldownUntil.Ticks.ToString());
            }
            catch { }
            LogLine("cooldown " + seconds + "s");
        }
        private static int _preferredStrategy = -1;
        private static readonly string[] StrategyNames = new string[]
        {
            "会话Cookie+完整头", "https+完整浏览器头", "http+完整浏览器头", "https+仅UA",
            "Edge无头浏览器", "IE控件兜底", "IE COM兜底"
        };

        /// <summary>网络诊断日志输出（由主程序注入）。</summary>
        public static Action<string> NetLog;

        /// <summary>测试用：返回模拟战斗力，不联网。</summary>
        public static bool Mock;

        private static void LogLine(string message)
        {
            try { if (NetLog != null) NetLog(message); }
            catch { }
        }

        /// <summary>返回 "1234" / "…"（加载中） / "—"（失败或未知）。</summary>
        public static string Display(string nick)
        {
            EnsureCacheLoaded();
            if (string.IsNullOrEmpty(nick)) return "—";
            lock (Sync)
            {
                int p;
                if (Cache.TryGetValue(nick, out p)) return p.ToString();
                if (Loading.Contains(nick)) return "…";
            }
            return "—";
        }

        public static void Request(string nick, string accountId, Action<string, int> done)
        {
            Request(nick, accountId, done, false);
        }

        public static void Request(string nick, string accountId, Action<string, int> done, bool force)
        {
            EnsureCacheLoaded();
            bool hasNick = !string.IsNullOrEmpty(nick);
            bool hasId = !string.IsNullOrEmpty(accountId);
            if (!hasNick && !hasId) return;
            string key = hasNick ? nick : ("id:" + accountId);
            if (IsCoolingDown)
            {
                lock (Sync) { Failed.Add(key); }
                if (done != null) done(key, -1);
                return;
            }
            lock (Sync)
            {
                if (!force)
                {
                    int p;
                    if (Cache.TryGetValue(key, out p))
                    {
                        long t;
                        CacheTicks.TryGetValue(key, out t);
                        bool fresh = t > 0 && (DateTime.UtcNow - new DateTime(t, DateTimeKind.Utc)).TotalDays < CacheValidDays;
                        if (fresh || Failed.Contains(key))
                        {
                            if (done != null) done(key, p);
                            return;
                        }
                    }
                }
                else
                {
                    Cache.Remove(key);
                    CacheTicks.Remove(key);
                    Failed.Remove(key);
                }
                if (Loading.Contains(key)) return;
                Loading.Add(key);
            }
            if (Mock)
            {
                int m = 1000 + (key.Length * 37) % 900;
                lock (Sync)
                {
                    Cache[key] = m;
                    SaveCacheEntry(key, m);
                    Loading.Remove(key);
                }
                if (done != null) done(key, m);
                return;
            }
            Thread worker = new Thread(delegate()
            {
                Slots.WaitOne();
                try
                {
                    Thread.Sleep(700); // 降速，避免被偶游站点限流
                    OujStats st = Fetch(nick, accountId);
                    if (st != null && st.HasPower)
                    {
                        lock (Sync) { Cache[key] = st.Power; }
                        SaveCacheEntry(key, st.Power);
                        if (done != null) done(key, st.Power);
                    }
                    else
                    {
                        lock (Sync) { Failed.Add(key); }
                        if (done != null) done(key, -1);
                    }
                }
                catch (Exception ex)
                {
                    LogLine("ouj power error nick=" + (nick ?? "") + " acc=" + (accountId ?? "") + " : " + ex.Message);
                    lock (Sync) { Failed.Add(key); }
                    if (done != null) done(key, -1);
                }
                finally
                {
                    lock (Sync) { Loading.Remove(key); }
                    Slots.Release();
                }
            });
            worker.IsBackground = true;
            worker.Name = "ouj-power";
            worker.Start();
        }

        private static OujStats Fetch(string nick, string accountId)
        {
            string stamp = DateTime.UtcNow.Ticks.ToString();
            // 昵称查询优先：官方战绩页的搜索入口就是 pn=昵称，pid=账号ID 会返回 403/错误页。
            if (!string.IsNullOrEmpty(nick))
            {
                string pnUrl = BaseUrl + "&pn=" + Uri.EscapeDataString(nick) + "&_t=" + stamp;
                OujStats s2 = OujStats.Parse(FetchHtml(pnUrl));
                LogLine("ouj pn want=" + nick + " page=" + s2.DisplayedName
                    + " power=" + (s2.HasPower ? s2.Power.ToString() : "-"));
                if (s2.Any)
                {
                    if (!OujStats.NameMatches(s2.DisplayedName, nick))
                    {
                        LogLine("ouj pn mismatch: want=" + nick + " got=" + s2.DisplayedName);
                    }
                    return s2;
                }
            }
            if (string.IsNullOrEmpty(accountId)) return null;
            string url = BaseUrl + "&pid=" + Uri.EscapeDataString(accountId) + "&_t=" + DateTime.UtcNow.Ticks.ToString();
            string html = FetchHtml(url);
            OujStats st = OujStats.Parse(html);
            LogLine("ouj pid acc=" + accountId + " want=" + (nick ?? "") + " page=" + st.DisplayedName
                + " power=" + (st.HasPower ? st.Power.ToString() : "-"));
            if (st.Any) return st;
            return null;
        }

        /// <summary>同步查询一次偶游战斗力（账号页/测试用），优先昵称。</summary>
        public static OujStats FetchNow(string nick, string accountId)
        {
            return Fetch(nick, accountId);
        }
        /// <summary>清除某昵称缓存（“刷新战力”用）。</summary>
        public static void Reset(string nick)
        {
            if (string.IsNullOrEmpty(nick)) return;
            lock (Sync)
            {
                Cache.Remove(nick);
                Failed.Remove(nick);
            }
        }

        /// <summary>按内置策略抓取偶游页面 HTML（供玩家信息弹窗复用）。</summary>
        public static string FetchHtml(string url)
        {
            if (IsCoolingDown)
            {
                throw new WebException("偶游限流冷却中，请 " + CooldownSecondsLeft + " 秒后再试");
            }
            int start;
            lock (StrategySync) { start = _preferredStrategy >= 0 ? _preferredStrategy : 0; }
            StringBuilder errs = new StringBuilder();
            int limit = start >= 4 ? 3 : StrategyNames.Length;
            for (int i = 0; i < limit; i++)
            {
                int strat = (start + i) % StrategyNames.Length;
                try
                {
                    string html;
                    if (strat == 0) html = FetchWithCookie(url);
                    else if (strat == 4) html = FetchWithBrowser(url);
                    else if (strat == 5) html = FetchWithWebBrowser(url);
                    else if (strat == 6) html = FetchWithIe(url);
                    else html = FetchWithRequest(url, strat == 1 ? 0 : (strat == 2 ? 1 : 4));
                    if (IsBlockedPage(html))
                    {
                        errs.Append(StrategyNames[strat] + ":被拦截; ");
                        LogLine("ouj strategy [" + StrategyNames[strat] + "] blocked, trying next");
                        continue;
                    }
                    if (!string.IsNullOrEmpty(html) && html.IndexOf("个人战绩", StringComparison.Ordinal) >= 0)
                    {
                        if (strat != start)
                        {
                            LogLine("ouj strategy switched to [" + StrategyNames[strat] + "]");
                        }
                        LogLine("ouj ok via [" + StrategyNames[strat] + "]");
                        lock (StrategySync) { _preferredStrategy = strat; }
                        return html;
                    }
                    errs.Append(StrategyNames[strat] + ":内容无效; ");
                }
                catch (Exception ex)
                {
                    errs.Append(StrategyNames[strat] + ":" + ex.Message + "; ");
                    LogLine("ouj strategy [" + StrategyNames[strat] + "] failed: " + ex.Message);
                }
            }
            EnterCooldown(1800);
            throw new WebException("偶游页面获取失败（" + errs.ToString().TrimEnd(' ', ';') + "）");
        }

        /// <summary>抓取偶游任意页面/JSON（战斗日志、单场详情等），不做“个人战绩”关键字校验。</summary>
        public static string FetchAny(string url)
        {
            if (IsCoolingDown) throw new WebException("偶游限流冷却中，请 " + CooldownSecondsLeft + " 秒后再试");
            StringBuilder errs = new StringBuilder();
            if (url.IndexOf("wotapp.ouj.com", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                try { string ie = FetchWithIe(url); if (!string.IsNullOrEmpty(ie) && !IsBlockedPage(ie)) return ie; } catch { }
            }
            for (int strat = 0; strat < StrategyNames.Length; strat++)
            {
                try
                {
                    string html;
                    if (strat == 0) html = FetchWithCookie(url);
                    else if (strat == 4) html = FetchWithBrowser(url);
                    else if (strat == 5) html = FetchWithWebBrowser(url);
                    else if (strat == 6) html = FetchWithIe(url);
                    else html = FetchWithRequest(url, strat == 1 ? 0 : (strat == 2 ? 1 : 4));
                    if (!string.IsNullOrEmpty(html) && !IsBlockedPage(html)) return html;
                    errs.Append(StrategyNames[strat] + ":内容无效; ");
                }
                catch (Exception ex)
                {
                    errs.Append(StrategyNames[strat] + ":" + ex.Message + "; ");
                }
            }
            throw new WebException("偶游页面获取失败（" + errs.ToString().TrimEnd(' ', ';') + "）");
        }
        private static string FetchWithRequest(string url, int strat)
        {            bool useHttp = (strat == 1 || strat == 3);
            bool full = (strat != 4);
            bool referer = (strat == 0 || strat == 1);
            string target = url;
            if (useHttp && target.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                target = "http://" + target.Substring(8);
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(target);
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36";
            req.AllowAutoRedirect = true;
            req.KeepAlive = true;
            req.Timeout = 8000;
            req.ReadWriteTimeout = 8000;
            if (full)
            {
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8";
                req.Headers.Add("Accept-Language", "zh-CN,zh;q=0.9");
                req.Headers.Add("Upgrade-Insecure-Requests", "1");
                req.Headers.Add("Sec-Fetch-Site", "none");
                req.Headers.Add("Sec-Fetch-Mode", "navigate");
                req.Headers.Add("Sec-Fetch-User", "?1");
                req.Headers.Add("Sec-Fetch-Dest", "document");
                req.Headers.Add("sec-ch-ua", "\"Chromium\";v=\"124\", \"Google Chrome\";v=\"124\", \"Not-A.Brand\";v=\"99\"");
                req.Headers.Add("sec-ch-ua-mobile", "?0");
                req.Headers.Add("sec-ch-ua-platform", "\"Windows\"");
                try { req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate; }
                catch { }
            }
            else
            {
                req.Accept = "*/*";
            }
            if (referer)
            {
                try { req.Referer = "https://wot.ouj.com/zhanji/index.html"; }
                catch { }
            }
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream s = resp.GetResponseStream())
            using (StreamReader r = new StreamReader(s, Encoding.UTF8))
            {
                return r.ReadToEnd();
            }
        }

        private static bool _ieWarmed;
        private static bool _cookieSkip;
        private static DateTime _cookieSkipAt = DateTime.MinValue;

        private static string FetchWithCookie(string url)
        {
            if (_cookieSkip && (DateTime.UtcNow - _cookieSkipAt).TotalMinutes < 10)
            {
                throw new WebException("站点未下发会话Cookie");
            }
            CookieContainer jar = GetSessionJar();
            if (jar == null) throw new WebException("会话初始化失败");
            if (jar.Count == 0)
            {
                _cookieSkip = true;
                _cookieSkipAt = DateTime.UtcNow;
                throw new WebException("站点未下发会话Cookie");
            }
            return GetWithJar(url, jar, "https://wot.ouj.com/zhanji/index.html", true);
        }

        private static CookieContainer _sessionJar;
        private static DateTime _sessionAt = DateTime.MinValue;
        private static readonly object JarSync = new object();

        private static CookieContainer GetSessionJar()
        {
            lock (JarSync)
            {
                if (_sessionJar != null && (DateTime.UtcNow - _sessionAt).TotalMinutes < 10) return _sessionJar;
                CookieContainer jar = new CookieContainer();
                try { GetWithJar("https://wot.ouj.com/zhanji/index.html", jar, null, false); }
                catch (Exception ex) { LogLine("warmup ouj: " + ex.Message); }
                try { GetWithJar("https://wotbox.ouj.com/playerSearch2018.php", jar, "https://wot.ouj.com/zhanji/index.html", false); }
                catch (Exception ex) { LogLine("warmup wotbox: " + ex.Message); }
                LogLine("cookie jar count=" + jar.Count);
                _sessionJar = jar;
                _sessionAt = DateTime.UtcNow;
                return jar;
            }
        }

        private static string GetWithJar(string url, CookieContainer jar, string referer, bool full)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.CookieContainer = jar;
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36";
            req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8";
            try { req.Headers.Add("Accept-Language", "zh-CN,zh;q=0.9"); } catch { }
            if (full)
            {
                try { req.Headers.Add("Upgrade-Insecure-Requests", "1"); } catch { }
                try { req.Headers.Add("Sec-Fetch-Site", "none"); } catch { }
                try { req.Headers.Add("Sec-Fetch-Mode", "navigate"); } catch { }
                try { req.Headers.Add("Sec-Fetch-User", "?1"); } catch { }
                try { req.Headers.Add("Sec-Fetch-Dest", "document"); } catch { }
                try { req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate; } catch { }
            }
            if (!string.IsNullOrEmpty(referer)) { try { req.Referer = referer; } catch { } }
            req.Timeout = 8000;
            req.ReadWriteTimeout = 8000;
            req.KeepAlive = true;
            req.AllowAutoRedirect = true;
            try
            {
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (Stream s = resp.GetResponseStream())
                using (StreamReader r = new StreamReader(s, Encoding.UTF8))
                {
                    return r.ReadToEnd();
                }
            }
            catch (WebException ex)
            {
                LogLine("cookie req " + url + " -> " + ex.Message);
                try
                {
                    if (ex.Response != null)
                    {
                        using (Stream es = ex.Response.GetResponseStream())
                        using (StreamReader er = new StreamReader(es, Encoding.UTF8))
                        {
                            string body = er.ReadToEnd();
                            if (body.Length > 200) body = body.Substring(0, 200);
                            LogLine("resp body: " + body.Replace("\r", " ").Replace("\n", " "));
                        }
                    }
                }
                catch { }
                throw;
            }
        }

        private static string FetchWithBrowser(string url)
        {
            List<string> browsers = FindBrowsers();
            if (browsers.Count == 0) throw new WebException("未找到 Edge/Chrome");
            string lastErr = null;
            bool elevated = IsElevated();
            foreach (string browser in browsers)
            {
                if (elevated)
                {
                    // 管理员权限运行时直接启动 Edge 会触发“现有实例权限不一致”弹窗，
                    // 这里通过 explorer.exe 以普通权限静默启动浏览器。
                    try
                    {
                        string html = RunBrowserViaExplorer(browser, url);
                        if (!string.IsNullOrEmpty(html)) return html;
                    }
                    catch (Exception ex) { lastErr = ex.Message; LogLine("browser de-elevated failed: " + ex.Message); }
                }
                else
                {
                    try
                    {
                        string html = RunBrowserToFile(browser, url);
                        if (!string.IsNullOrEmpty(html)) return html;
                    }
                    catch (Exception ex) { lastErr = ex.Message; LogLine("browser direct failed: " + ex.Message); }
                }
            }
            throw new WebException("浏览器兜底失败：" + (lastErr ?? "无输出"));
        }

        public static bool IsElevated()
        {
            try
            {
                using (System.Security.Principal.WindowsIdentity id = System.Security.Principal.WindowsIdentity.GetCurrent())
                {
                    System.Security.Principal.WindowsPrincipal p = new System.Security.Principal.WindowsPrincipal(id);
                    return p.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
                }
            }
            catch { return false; }
        }

        /// <summary>关闭 Edge 的 Elevation Service（只写当前用户策略），避免权限不一致弹窗。</summary>
        public static void PrepareEdgePolicy()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Policies\Microsoft\Edge"))
                {
                    if (k != null)
                    {
                        k.SetValue("ElevationServiceEnabled", 0, Microsoft.Win32.RegistryValueKind.DWord);
                        k.SetValue("CommandLineFlagSecurityWarningsEnabled", 0, Microsoft.Win32.RegistryValueKind.DWord);
                    }
                }
            }
            catch { }
        }

        private static string RunBrowserViaExplorer(string browser, string url)
        {
            // 兼容旧调用：不再使用临时 VBS，直接走无窗口浏览器路径。
            return RunBrowserToFile(browser, url);
        }
        private static string RunBrowserToFile(string browser, string url)
        {
            lock (EdgeSync)
            {
                string profile = Path.Combine(Path.GetTempPath(), "wotbm_br_" + Guid.NewGuid().ToString("N"));
                string outFile = Path.Combine(Path.GetTempPath(), "wotbm_out_" + Guid.NewGuid().ToString("N") + ".html");
                string errFile = Path.Combine(Path.GetTempPath(), "wotbm_err_" + Guid.NewGuid().ToString("N") + ".txt");
                try
                {
                    string flags = "--headless=new --disable-gpu --no-first-run --no-default-browser-check --disable-extensions --mute-audio --disable-dev-shm-usage --no-sandbox";
                    string args = flags + " --user-data-dir=\"" + profile + "\" --virtual-time-budget=12000 --dump-dom \"" + url + "\"";
                    string cmd = "\"\"" + browser + "\" " + args + " > \"" + outFile + "\" 2> \"" + errFile + "\"\"";
                    ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/c " + cmd);
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    using (Process p = Process.Start(psi))
                    {
                        if (!p.WaitForExit(60000)) { try { p.Kill(); } catch { } }
                    }
                    string html = File.Exists(outFile) ? File.ReadAllText(outFile, Encoding.UTF8) : null;
                    string err = File.Exists(errFile) ? File.ReadAllText(errFile, Encoding.UTF8) : null;
                    LogLine("browser[file] " + Path.GetFileName(browser) + " out=" + (html == null ? 0 : html.Length)
                        + (string.IsNullOrEmpty(err) ? "" : " err=" + Short(err, 160)));
                    return html;
                }
                finally
                {
                    try { Directory.Delete(profile, true); } catch { }
                    try { if (File.Exists(outFile)) File.Delete(outFile); } catch { }
                    try { if (File.Exists(errFile)) File.Delete(errFile); } catch { }
                }
            }
        }

        private static string Short(string s, int n)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("\r", " ").Replace("\n", " ");
            return s.Length > n ? s.Substring(0, n) : s;
        }

        private static string FetchWithWebBrowser(string url)
        {
            string html = null;
            string err = null;
            Thread t = new Thread(delegate()
            {
                System.Windows.Forms.Form form = null;
                System.Windows.Forms.WebBrowser browser = null;
                try
                {
                    form = new System.Windows.Forms.Form();
                    form.ShowInTaskbar = false;
                    form.FormBorderStyle = System.Windows.Forms.FormBorderStyle.None;
                    form.StartPosition = System.Windows.Forms.FormStartPosition.Manual;
                    form.Location = new System.Drawing.Point(-4000, -4000);
                    form.Size = new System.Drawing.Size(1280, 900);
                    browser = new System.Windows.Forms.WebBrowser();
                    browser.ScriptErrorsSuppressed = true;
                    browser.Width = 1280;
                    browser.Height = 900;
                    form.Controls.Add(browser);
                    form.Show();
                    if (!_ieWarmed)
                    {
                        try
                        {
                            browser.Navigate("https://wot.ouj.com/zhanji/index.html");
                            for (int i = 0; i < 80; i++)
                            {
                                System.Windows.Forms.Application.DoEvents();
                                Thread.Sleep(100);
                                try
                                {
                                    if (browser.ReadyState == System.Windows.Forms.WebBrowserReadyState.Complete) break;
                                }
                                catch { }
                            }
                            _ieWarmed = true;
                        }
                        catch (Exception ex) { LogLine("ie warmup: " + ex.Message); }
                    }
                    browser.Navigate(url);
                    for (int i = 0; i < 200; i++)
                    {
                        System.Windows.Forms.Application.DoEvents();
                        Thread.Sleep(100);
                        try
                        {
                            if (browser.ReadyState == System.Windows.Forms.WebBrowserReadyState.Complete)
                            {
                                string text = browser.DocumentText;
                                if (!string.IsNullOrEmpty(text) && text.Length > 800 && LooksLikePlayerPage(text))
                                {
                                    html = text;
                                    break;
                                }
                            }
                        }
                        catch { }
                    }
                    if (string.IsNullOrEmpty(html))
                    {
                        try { html = browser.DocumentText; }
                        catch (Exception ex) { err = ex.Message; }
                    }
                    if (string.IsNullOrEmpty(html)) err = err ?? "IE 页面为空";
                }
                catch (Exception ex) { err = ex.Message; }
                finally
                {
                    try { if (browser != null) browser.Dispose(); } catch { }
                    try { if (form != null) form.Close(); } catch { }
                }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join(35000);
            if (string.IsNullOrEmpty(html))
            {
                throw new WebException("IE 控件兜底失败：" + (err ?? "超时"));
            }
            LogLine("ie webbrowser out=" + html.Length + (LooksLikePlayerPage(html) ? " ok" : " invalid"));
            return html;
        }

        private static bool IsBlockedPage(string html)
        {
            if (string.IsNullOrEmpty(html)) return false;
            if (html.Length > 6000) return false; // 正常战绩页远大于这个
            string lower = html.ToLowerInvariant();
            return lower.IndexOf("forbidden", StringComparison.Ordinal) >= 0
                || lower.IndexOf("403 forbidden", StringComparison.Ordinal) >= 0
                || lower.IndexOf("访问被拒绝", StringComparison.Ordinal) >= 0
                || lower.IndexOf("请求被拦截", StringComparison.Ordinal) >= 0;
        }

        private static bool LooksLikePlayerPage(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            return text.IndexOf("个人战绩", StringComparison.Ordinal) >= 0
                || text.IndexOf("没有找到您搜索的玩家", StringComparison.Ordinal) >= 0;
        }

        /// <summary>设置 IE 控件使用 IE11 模式（避免 WebBrowser 默认的 IE7 兼容模式）。</summary>
        public static void EnableIe11Mode()
        {
            try
            {
                string exe = Path.GetFileName(System.Windows.Forms.Application.ExecutablePath);
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(
                    @"Software\Microsoft\Internet Explorer\Main\FeatureControl\FEATURE_BROWSER_EMULATION"))
                {
                    if (key != null) key.SetValue(exe, 11001, Microsoft.Win32.RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        private static string FetchWithIe(string url)
        {
            object ie = null;
            string html = null;
            string err = null;
            Thread t = new Thread(delegate()
            {
                Type comType = null;
                try
                {
                    comType = Type.GetTypeFromProgID("InternetExplorer.Application");
                    if (comType == null) { err = "IE COM 不可用"; return; }
                    ie = Activator.CreateInstance(comType);
                    comType.InvokeMember("Visible", BindingFlags.SetProperty, null, ie, new object[] { false });
                    comType.InvokeMember("Silent", BindingFlags.SetProperty, null, ie, new object[] { true });
                    if (!_ieWarmed)
                    {
                        try
                        {
                            comType.InvokeMember("Navigate", BindingFlags.InvokeMethod, null, ie, new object[] { "https://wot.ouj.com/zhanji/index.html" });
                            for (int i = 0; i < 80; i++)
                            {
                                Thread.Sleep(100);
                                object busy0 = comType.InvokeMember("Busy", BindingFlags.GetProperty, null, ie, null);
                                if (busy0 is bool && !(bool)busy0) break;
                            }
                            _ieWarmed = true;
                        }
                        catch { }
                    }
                    comType.InvokeMember("Navigate", BindingFlags.InvokeMethod, null, ie, new object[] { url });
                    for (int i = 0; i < 200; i++)
                    {
                        Thread.Sleep(120);
                        object busy = comType.InvokeMember("Busy", BindingFlags.GetProperty, null, ie, null);
                        if (busy is bool && (bool)busy) continue;
                        object doc = comType.InvokeMember("Document", BindingFlags.GetProperty, null, ie, null);
                        if (doc == null) continue;
                        object de = doc.GetType().InvokeMember("documentElement", BindingFlags.GetProperty, null, doc, null);
                        if (de == null) continue;
                        object oh = de.GetType().InvokeMember("outerHTML", BindingFlags.GetProperty, null, de, null);
                        string text = oh as string;
                        if (!string.IsNullOrEmpty(text) && text.Length > 800 && LooksLikePlayerPage(text))
                        {
                            html = text;
                            break;
                        }
                    }
                    if (string.IsNullOrEmpty(html)) err = "IE 读取为空";
                }
                catch (Exception ex) { err = ex.Message; }
                finally
                {
                    try { if (ie != null && comType != null) comType.InvokeMember("Quit", BindingFlags.InvokeMethod, null, ie, null); }
                    catch { }
                }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join(30000);
            if (string.IsNullOrEmpty(html))
            {
                throw new WebException("IE 兜底失败：" + (err ?? "超时"));
            }
            LogLine("ie fallback out=" + html.Length);
            return html;
        }

        private static List<string> FindBrowsers()
        {
            List<string> list = new List<string>();
            string[] names = new string[] { "msedge.exe", "chrome.exe" };
            foreach (string name in names)
            {
                try
                {
                    object v = Registry.GetValue(
                        @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\" + name,
                        "", null);
                    if (v is string && ((string)v).Length > 0 && File.Exists((string)v)) AddUnique(list, (string)v);
                }
                catch { }
            }
            string[] candidates = new string[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Microsoft\Edge\Application\msedge.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Google\Chrome\Application\chrome.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Google\Chrome\Application\chrome.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Google\Chrome\Application\chrome.exe")
            };
            foreach (string c in candidates)
            {
                try { if (!string.IsNullOrEmpty(c) && File.Exists(c)) AddUnique(list, c); }
                catch { }
            }
            return list;
        }

        private static void AddUnique(List<string> list, string v)
        {
            foreach (string x in list) if (string.Equals(x, v, StringComparison.OrdinalIgnoreCase)) return;
            list.Add(v);
        }
    }
}











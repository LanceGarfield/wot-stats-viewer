using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace WotBanMonitor
{
    /// <summary>
    /// 封号名单库：内置数据（打包进 exe 的 bans.tsv.gz）+ 程序目录下的 user_bans.tsv（手动导入）。
    /// 昵称匹配使用不区分大小写比较（游戏内昵称本身不区分大小写唯一）。
    /// </summary>
    public sealed class BanDatabase
    {
        private readonly Dictionary<string, BanInfo> _byName = new Dictionary<string, BanInfo>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, BanInfo> _byWgid = new Dictionary<string, BanInfo>(StringComparer.Ordinal);

        public string LatestDay = "";
        public string UserStorePath = "";
        public string BulkStorePath = "";
        public int UserStoreCount;

        public int Count { get { return _byName.Count; } }

        public void Load()
        {
            _byName.Clear();
            _byWgid.Clear();
            LatestDay = "";
            UserStoreCount = 0;
            LoadEmbedded();
            LoadBulkStore();
            LoadUserStore();
        }

        private void LoadBulkStore()
        {
            if (string.IsNullOrEmpty(BulkStorePath) || !File.Exists(BulkStorePath)) return;
            using (StreamReader r = new StreamReader(BulkStorePath, Encoding.UTF8, true))
            {
                ReadRecords(r, false);
            }
        }

        private void LoadEmbedded()
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            string resName = null;
            foreach (string n in asm.GetManifestResourceNames())
            {
                if (n.EndsWith("bans.tsv.gz", StringComparison.OrdinalIgnoreCase)) { resName = n; break; }
            }
            if (resName == null) throw new InvalidOperationException("内置封号数据缺失：资源 bans.tsv.gz 未找到");
            using (Stream s = asm.GetManifestResourceStream(resName))
            using (GZipStream gz = new GZipStream(s, CompressionMode.Decompress))
            using (StreamReader r = new StreamReader(gz, Encoding.UTF8, true))
            {
                ReadRecords(r, false);
            }
        }

        private void LoadUserStore()
        {
            if (string.IsNullOrEmpty(UserStorePath) || !File.Exists(UserStorePath)) return;
            using (StreamReader r = new StreamReader(UserStorePath, Encoding.UTF8, true))
            {
                ReadRecords(r, true);
            }
        }

        private void ReadRecords(StreamReader r, bool user)
        {
            string line = r.ReadLine();
            if (line != null && line.StartsWith("nickname\t", StringComparison.OrdinalIgnoreCase)) line = r.ReadLine();
            while (line != null)
            {
                if (line.Length > 0)
                {
                    string[] p = line.Split('\t');
                    string nick = CleanNick(p.Length > 0 ? p[0] : null);
                    if (nick.Length > 0 && nick.Length <= 70)
                    {
                        BanInfo info = new BanInfo();
                        info.Nickname = nick;
                        info.Reason = p.Length > 1 ? p[1].Trim() : "";
                        info.Duration = p.Length > 2 ? p[2].Trim() : "";
                        info.Day = p.Length > 3 ? p[3].Trim() : "";
                        info.Wgid = p.Length > 4 ? p[4].Trim() : "";
                        info.Count = 1;
                        if (p.Length > 5)
                        {
                            int cnt;
                            if (int.TryParse(p[5].Trim(), out cnt) && cnt > 0) info.Count = cnt;
                        }
                        if (info.Day.Length == 10 && string.CompareOrdinal(info.Day, LatestDay) > 0) LatestDay = info.Day;
                        _byName[nick] = info;
                        if (info.Wgid.Length > 0) _byWgid[info.Wgid] = info;
                        if (user) UserStoreCount++;
                    }
                }
                line = r.ReadLine();
            }
        }

        /// <summary>取同一封禁批次（同一天）的全部记录，用于查看完整名单。</summary>
        public List<BanInfo> GetByDay(string day)
        {
            List<BanInfo> list = new List<BanInfo>();
            if (string.IsNullOrEmpty(day)) return list;
            foreach (BanInfo b in _byName.Values)
            {
                if (b != null && string.Equals(b.Day, day, StringComparison.Ordinal)) list.Add(b);
            }
            list.Sort(delegate(BanInfo a, BanInfo c) { return string.Compare(a.Nickname, c.Nickname, StringComparison.OrdinalIgnoreCase); });
            return list;
        }
        public static string CleanNick(string s)        {
            if (s == null) return "";
            s = s.Replace("\u200b", "").Replace("\ufeff", "");
            return s.Trim().Trim('"', '\'', ' ');
        }

        public bool TryMatch(string name, string accountId, out BanInfo info, out bool byAccountId)
        {
            info = null;
            byAccountId = false;
            if (!string.IsNullOrEmpty(accountId))
            {
                BanInfo w;
                if (_byWgid.TryGetValue(accountId.Trim(), out w)) { info = w; byAccountId = true; return true; }
            }
            if (!string.IsNullOrEmpty(name))
            {
                BanInfo b;
                if (_byName.TryGetValue(name.Trim(), out b)) { info = b; return true; }
            }
            return false;
        }

        /// <summary>按昵称或账号ID精确查找封禁记录（供封禁玩家搜索使用）。</summary>
        public BanInfo Find(string query, out bool byAccountId)
        {
            byAccountId = false;
            if (string.IsNullOrEmpty(query)) return null;
            string q = CleanNick(query);
            BanInfo byId;
            if (_byWgid.TryGetValue(q, out byId)) { byAccountId = true; return byId; }
            BanInfo byName;
            if (_byName.TryGetValue(q, out byName)) return byName;
            return null;
        }
        /// <summary>把手动导入的昵称写入 user_bans.tsv 并重新加载。返回新增数量。</summary>
        public int Import(IEnumerable<string> nicknames, out int added, out int skipped)
        {
            added = 0;
            skipped = 0;
            List<string> newLines = new List<string>();
            string day = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in nicknames)
            {
                string nick = CleanNick(raw);
                if (nick.Length == 0 || nick.Length > 70) { skipped++; continue; }
                if (nick.IndexOf('\t') >= 0 || nick.IndexOf('\n') >= 0) { skipped++; continue; }
                if (_byName.ContainsKey(nick) || !seen.Add(nick)) { skipped++; continue; }
                newLines.Add(nick + "\t手动导入\t\t" + day + "\t");
                added++;
            }
            if (newLines.Count > 0)
            {
                string dir = System.IO.Path.GetDirectoryName(UserStorePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                bool writeHeader = !File.Exists(UserStorePath) || new FileInfo(UserStorePath).Length == 0;
                using (StreamWriter w = new StreamWriter(UserStorePath, true, new UTF8Encoding(false)))
                {
                    if (writeHeader) w.Write("nickname\treason\tduration\tday\twgid\r\n");
                    foreach (string l in newLines) w.WriteLine(l);
                }
                Load();
            }
            return added;
        }
    }

    /// <summary>把用户粘贴/导入的文本解析成昵称列表。</summary>
    public static class NicknameImporter
    {
        private static readonly string[] HeaderWords = new string[]
        {
            "昵称", "玩家昵称", "玩家", "玩家名", "账号", "账号id", "序号", "编号",
            "原因", "处罚原因", "处罚", "封禁原因", "封禁时长", "时长", "日期", "封禁日期",
            "军团", "军团名称", "数据来源", "公告", "名单", "说明", "备注"
        };

        public static List<string> ParseNames(string text, out int ignored)
        {
            List<string> result = new List<string>();
            ignored = 0;
            if (text == null) return result;
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in lines)
            {
                string s = raw.Trim();
                if (s.Length == 0) continue;
                if (s.StartsWith("#") || s.StartsWith("//")) { ignored++; continue; }
                s = s.Trim().Trim('"', '\'', ' ');
                s = Regex.Replace(s, @"^[\-\*\u2022\u00b7]+\s*", "");
                s = Regex.Replace(s, @"^\d+\s*[\.、,，:：]\s*", "");
                int tab = s.IndexOf('\t');
                if (tab >= 0) s = s.Substring(0, tab).Trim();
                else
                {
                    int comma = s.IndexOf(',');
                    if (comma > 0) s = s.Substring(0, comma).Trim();
                }
                s = Regex.Replace(s, @"^\[[^\]]{1,24}\]\s*", "");
                s = s.Trim();
                if (IsHeaderWord(s)) { ignored++; continue; }
                if (s.Length < 1 || s.Length > 70) { ignored++; continue; }
                if (s.IndexOf('\t') >= 0) { ignored++; continue; }
                if (seen.Add(s)) result.Add(s);
                else ignored++;
            }
            return result;
        }

        private static bool IsHeaderWord(string s)
        {
            if (s.Length == 0) return true;
            string lower = s.ToLowerInvariant();
            foreach (string w in HeaderWords)
            {
                if (lower == w.ToLowerInvariant()) return true;
            }
            if (s.StartsWith("封禁公告") || s.StartsWith("处罚名单") || s.StartsWith("使用违规")) return true;
            if (s.IndexOf("公告", StringComparison.Ordinal) >= 0 && s.Length > 6) return true;
            return false;
        }

        /// <summary>尽量自动判断文本文件编码（UTF-8 / GBK）。</summary>
        public static string ReadTextFileAuto(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            try
            {
                UTF8Encoding strict = new UTF8Encoding(false, true);
                return strict.GetString(bytes);
            }
            catch
            {
                return Encoding.Default.GetString(bytes);
            }
        }
    }
}



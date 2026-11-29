using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace WotBanMonitor
{
    /// <summary>
    /// 一个封号记录（读取 bans.db 用）。
    /// </summary>
    public sealed class BanDbRow
    {
        public string Nickname = "";
        public string Reason = "";
        public string Duration = "";
        public string Day = "";
        public string Wgid = "";
        public int Count = 1;
    }

    /// <summary>
    /// 读取原工具/新版封号库 bans.db（SQLite）。
    /// 使用 Windows 10/11 自带的 winsqlite3.dll，无需额外依赖。
    /// </summary>
    public static class SqliteBanReader
    {
        private const int SQLITE_OK = 0;
        private const int SQLITE_ROW = 100;
        private const int SQLITE_DONE = 101;
        private const int SQLITE_OPEN_READONLY = 1;

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_open_v2(byte[] filename, out IntPtr db, int flags, IntPtr vfs);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int nBytes, out IntPtr stmt, IntPtr tail);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_step(IntPtr stmt);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr sqlite3_column_text(IntPtr stmt, int col);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_finalize(IntPtr stmt);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_close(IntPtr db);

        [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr sqlite3_errmsg(IntPtr db);

        /// <summary>读取 bans.db：先读 bans 表，再读 ban_wgid 表补账号ID。</summary>
        public static List<BanDbRow> Read(string path)
        {
            List<BanDbRow> rows = new List<BanDbRow>();
            IntPtr db;
            byte[] nameBytes = Encoding.UTF8.GetBytes(path + "\0");
            int rc = sqlite3_open_v2(nameBytes, out db, SQLITE_OPEN_READONLY, IntPtr.Zero);
            if (rc != SQLITE_OK)
            {
                string msg = db != IntPtr.Zero ? Marshal.PtrToStringAnsi(sqlite3_errmsg(db)) : ("code " + rc);
                if (db != IntPtr.Zero) sqlite3_close(db);
                throw new InvalidOperationException("无法打开 bans.db：" + msg);
            }
            try
            {
                Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                Dictionary<string, BanDbRow> byName = new Dictionary<string, BanDbRow>(StringComparer.OrdinalIgnoreCase);
                Query(db,
                    "SELECT nickname, reason, duration, day, wgid FROM bans",
                    delegate(IntPtr stmt)
                    {
                        string nick = Cleanup(Col(stmt, 0));
                        if (nick.Length == 0) return;
                        int c;
                        counts.TryGetValue(nick, out c);
                        counts[nick] = c + 1;
                        if (!byName.ContainsKey(nick))
                        {
                            BanDbRow row = new BanDbRow();
                            row.Nickname = nick;
                            row.Reason = Cleanup(Col(stmt, 1));
                            row.Duration = Cleanup(Col(stmt, 2));
                            row.Day = Cleanup(Col(stmt, 3));
                            row.Wgid = Cleanup(Col(stmt, 4));
                            byName[nick] = row;
                        }
                    });
                Query(db,
                    "SELECT wgid, nickname, reason, duration, day FROM ban_wgid",
                    delegate(IntPtr stmt)
                    {
                        string wgid = Cleanup(Col(stmt, 0));
                        string nick = Cleanup(Col(stmt, 1));
                        if (wgid.Length == 0 || nick.Length == 0) return;
                        BanDbRow row;
                        if (byName.TryGetValue(nick, out row))
                        {
                            if (string.IsNullOrEmpty(row.Wgid)) row.Wgid = wgid;
                        }
                        else
                        {
                            BanDbRow r2 = new BanDbRow();
                            r2.Nickname = nick;
                            r2.Reason = Cleanup(Col(stmt, 2));
                            r2.Duration = Cleanup(Col(stmt, 3));
                            r2.Day = Cleanup(Col(stmt, 4));
                            r2.Wgid = wgid;
                            byName[nick] = r2;
                            counts[nick] = 1;
                        }
                    });
                foreach (BanDbRow row in byName.Values)
                {
                    int c;
                    counts.TryGetValue(row.Nickname, out c);
                    row.Count = c > 0 ? c : 1;
                    rows.Add(row);
                }
            }
            finally
            {
                sqlite3_close(db);
            }
            return rows;
        }

        private delegate void RowCallback(IntPtr stmt);

        private static void Query(IntPtr db, string sql, RowCallback cb)
        {
            byte[] sqlBytes = Encoding.UTF8.GetBytes(sql + "\0");
            IntPtr stmt;
            int rc = sqlite3_prepare_v2(db, sqlBytes, -1, out stmt, IntPtr.Zero);
            if (rc != SQLITE_OK)
            {
                throw new InvalidOperationException("读取 bans.db 失败：" + Marshal.PtrToStringAnsi(sqlite3_errmsg(db)));
            }
            try
            {
                while (true)
                {
                    rc = sqlite3_step(stmt);
                    if (rc == SQLITE_ROW) { cb(stmt); continue; }
                    if (rc == SQLITE_DONE) break;
                    throw new InvalidOperationException("遍历 bans.db 失败：" + Marshal.PtrToStringAnsi(sqlite3_errmsg(db)));
                }
            }
            finally
            {
                sqlite3_finalize(stmt);
            }
        }

        private static string Col(IntPtr stmt, int col)
        {
            IntPtr p = sqlite3_column_text(stmt, col);
            if (p == IntPtr.Zero) return "";
            int len = 0;
            while (Marshal.ReadByte(p, len) != 0) len++;
            if (len <= 0) return "";
            byte[] buf = new byte[len];
            Marshal.Copy(p, buf, 0, len);
            return Encoding.UTF8.GetString(buf);
        }

        private static string Cleanup(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("\t", " ").Replace("\r", " ").Replace("\n", " ").Trim();
            return s.Length > 120 ? s.Substring(0, 120) : s;
        }
    }
}

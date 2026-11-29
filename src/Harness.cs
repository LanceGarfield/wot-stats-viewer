using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;

namespace WotBanMonitor
{
    /// <summary>命令行自检工具：不启动界面，验证回放解析与封号匹配是否正确。</summary>
    public static class Harness
    {
        public static int Main(string[] args)
        {
            try { Console.OutputEncoding = Encoding.UTF8; }
            catch { }
            if (args.Length >= 3 && args[0] == "--bantest")
            {
                string bhtml = File.ReadAllText(args[1], Encoding.UTF8);
                List<BanDbRow> brows = BanUpdater.ParseRows(bhtml);
                int merged = BanUpdater.MergeToStore(args[2], brows);
                BanDatabase bdb = new BanDatabase();
                bdb.BulkStorePath = args[2];
                bdb.UserStorePath = "";
                bdb.Load();
                BanInfo binfo;
                bool byAcc;
                bool hit = bdb.TryMatch("测试玩家A", "", out binfo, out byAcc);
                Console.WriteLine("parsed={0} merged={1} dbCount={2} latest={3} match={4} reason={5}",
                    brows.Count, merged, bdb.Count, bdb.LatestDay, hit, hit ? binfo.Reason : "-");
                return 0;
            }            if (args.Length >= 2 && args[0] == "--batch")
            {
                BanDatabase bdb = new BanDatabase();
                bdb.BulkStorePath = "";
                bdb.UserStorePath = "";
                bdb.Load();
                List<BanInfo> blist = bdb.GetByDay(args[1]);
                Console.WriteLine("day={0} count={1}", args[1], blist.Count);
                for (int i = 0; i < blist.Count && i < 5; i++) Console.WriteLine("  {0}\t{1}\t{2}\t{3}", blist[i].Nickname, blist[i].Reason, blist[i].Duration, blist[i].Day);
                return 0;
            }
            if (args.Length >= 2 && args[0] == "--banhtml")
            {
                string html = File.ReadAllText(args[1], Encoding.UTF8);
                List<BanDbRow> brows = BanUpdater.ParseRows(html);
                Console.WriteLine("rows={0}", brows.Count);
                for (int i = 0; i < brows.Count && i < 5; i++)
                {
                    BanDbRow br = brows[i];
                    Console.WriteLine("{0}\t{1}\t{2}\t{3}", br.Day, br.Nickname, br.Reason, br.Duration);
                }
                return 0;
            }
            if (args.Length >= 2 && args[0] == "--bansdb")
            {
                List<BanDbRow> rows = SqliteBanReader.Read(args[1]);
                string latest = "";
                foreach (BanDbRow r in rows) if (r.Day.Length == 10 && string.CompareOrdinal(r.Day, latest) > 0) latest = r.Day;
                Console.WriteLine("rows={0} latest={1}", rows.Count, latest);
                if (rows.Count > 0)
                {
                    BanDbRow r0 = rows[0];
                    Console.WriteLine("sample nick={0} reason={1} duration={2} day={3} wgid={4} count={5}",
                        r0.Nickname, r0.Reason, r0.Duration, r0.Day, r0.Wgid, r0.Count);
                }
                return 0;
            }
            if (args.Length >= 2 && args[0] == "--ouj")
            {
                string text = File.ReadAllText(args[1], Encoding.UTF8);
                OujStats s = OujStats.Parse(text);
                Console.WriteLine("ANY={0} POWER={1}({2}) WINRATE={3}({4}) RECORD={5} {6}/{7}/{8} HIT={9}({10}) LEVEL={11}({12})",
                    s.Any, s.HasPower, s.Power, s.HasWinRate, s.WinRate, s.HasRecord, s.Wins, s.Losses, s.Total,
                    s.HasHitRate, s.HitRate, s.HasLevel, s.AvgLevel);
                Console.WriteLine("DAMAGE={0}({1}) XP={2}({3}) FRAGS={4}({5}) CAP={6}({7}) DEF={8}({9}) SPOT={10}({11})",
                    s.HasDamage, s.Damage, s.HasXp, s.Xp, s.HasFrags, s.Frags, s.HasCapture, s.Capture,
                    s.HasDefend, s.Defend, s.HasSpot, s.Spot);
                Console.WriteLine("UPDATE={0} COMMENT={1} PAGE={2}", s.UpdateTime, s.Comment, s.DisplayedName);
                return 0;
            }
            if (args.Length >= 2 && args[0] == "--tankpage")
            {
                string html = File.ReadAllText(args[1], Encoding.UTF8);
                string nm = args.Length >= 3 ? args[2] : "test";
                int tt; string tc;
                bool okp = VehicleInfoService.ParseHtmlForTest(html, nm, out tt, out tc);
                Console.WriteLine("parse={0} tier={1} class={2}", okp ? "OK" : "FAIL", tt, tc);
                return 0;
            }
            if (args.Length >= 2 && args[0] == "--vehinfo")
            {
                VehicleInfoService.CacheFile = Path.Combine(Path.GetDirectoryName(typeof(Harness).Assembly.Location), "vehicle_info.tsv");
                VehicleInfoService.Log = delegate(string m) { Console.WriteLine(m); };
                VehicleInfoService.EnsureLoaded();
                int forcedId = 0;
                if (args.Length >= 3) int.TryParse(args[2], out forcedId);
                int tier; string cls; string msg;
                bool ok = VehicleInfoService.Resolve(args[1], forcedId, out tier, out cls, out msg);
                Console.WriteLine("{0}\t{1}\ttier={2}\tclass={3}\tmsg={4}", args[1], ok ? "OK" : "FAIL", tier, cls, msg);
                return 0;
            }            if (args.Length >= 2 && args[0] == "--replay")
            {
                VehicleNames.Load();
                BattleRecord r = ReplayParser.Parse(args[1]);
                Console.WriteLine("battle time={0} map={1} mode={2} result={3} duration={4}s players={5} banned={6} recorder={7}",
                    r.FullTimeText, r.MapDisplay, r.Mode, r.Result, r.DurationSec, r.Players.Count, r.BannedCount, r.RecorderName);
                foreach (PlayerEntry p in r.Players)
                {
                    BattleStats st = p.Stats;
                    if (st == null)
                    {
                        Console.WriteLine("{0}\tteam={1}\ttank={2}\t(no stats)", p.Name, p.Team, p.Tank);
                        continue;
                    }
                    Console.WriteLine("{0}\tteam={1}\ttank={2}\tdmg={3}\tspotA={4}\ttrackA={5}\tstunA={6}\tspotted={7}\tpot={8}\trecv={9}\thp={10}\tcap={11}\tdef={12}\tkills={13}\txp={14}",
                        p.Name, p.Team, p.Tank, st.DamageDealt, st.AssistSpotting, st.AssistTracking, st.AssistStun,
                        st.Spotted, st.PotentialDamage, st.DamageReceived, st.HealthLeft, st.CapturePoints, st.DefensePoints, st.Kills, st.Xp);
                }
                return 0;
            }
            if (args.Length >= 3 && args[0] == "--exportbanids")
            {
                string scanDir = args[1];
                string outPath = args[2];
                VehicleNames.Load();
                BanDatabase bdb = new BanDatabase();
                bdb.UserStorePath = "";
                bdb.BulkStorePath = "";
                bdb.Load();
                FileInfo[] files = new DirectoryInfo(scanDir).GetFiles("*.wotreplay", SearchOption.AllDirectories);
                Console.WriteLine("files_begin");
                Array.Sort(files, delegate(FileInfo a, FileInfo c) { return c.LastWriteTime.CompareTo(a.LastWriteTime); });
                Dictionary<string, string> ids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                int parsed = 0, matched = 0;
                foreach (FileInfo fi in files)
                {
                    Console.WriteLine("parse " + fi.Name);
                    try
                    {
                        BattleRecord rec = ReplayParser.Parse(fi.FullName);
                        parsed++;
                        foreach (PlayerEntry p in rec.Players)
                        {
                            if (p == null || string.IsNullOrEmpty(p.AccountId)) continue;
                            string acc = p.AccountId.Trim();
                            if (!IsDigits(acc) || acc.Length < 5) continue;
                            BanInfo info;
                            bool byAcc;
                            if (!bdb.TryMatch(p.Name, acc, out info, out byAcc)) continue;
                            string reason = info.Reason == null ? "" : info.Reason;
                            string kind = reason.IndexOf("脚本", StringComparison.Ordinal) >= 0 ? "IS" : "IB";
                            string year = info.Day != null && info.Day.Length >= 4 ? info.Day.Substring(0, 4) : "2026";
                            string prev;
                            if (ids.TryGetValue(acc, out prev))
                            {
                                if (prev.StartsWith("IB", StringComparison.OrdinalIgnoreCase)) continue;
                            }
                            ids[acc] = kind + "\t" + year + "\t" + acc;
                            matched++;
                        }
                    }
                    catch { }
                }
                List<string> outLines = new List<string>();
                foreach (KeyValuePair<string, string> kv in ids) outLines.Add(kv.Value);
                outLines.Sort(StringComparer.Ordinal);
                File.WriteAllLines(outPath, outLines.ToArray(), new UTF8Encoding(false));
                Console.WriteLine("replays={0} matched_players={1} unique_ids={2} -> {3}", parsed, matched, ids.Count, outPath);
                return 0;
            }

            string dir = args.Length > 0 ? args[0] : @"D:\World_of_Tanks_CN\replays";
            string exeDir = Path.GetDirectoryName(typeof(Harness).Assembly.Location);
            VehicleNames.Load();
            BanDatabase bans = new BanDatabase();
            bans.UserStorePath = Path.Combine(exeDir, "user_bans.tsv");

            Stopwatch sw = Stopwatch.StartNew();
            bans.Load();
            Console.WriteLine("BANDB count={0} latest={1} user={2} load_ms={3}", bans.Count, bans.LatestDay, bans.UserStoreCount, sw.ElapsedMilliseconds);

            sw.Restart();
            FileInfo[] infos = new DirectoryInfo(dir).GetFiles("*.wotreplay", SearchOption.AllDirectories);
            Array.Sort(infos, delegate(FileInfo a, FileInfo b) { return b.LastWriteTime.CompareTo(a.LastWriteTime); });
            Console.WriteLine("FILES {0}", infos.Length);

            List<BattleRecord> records = new List<BattleRecord>();
            List<string> errors = new List<string>();
            int withResults = 0, withPlayers = 0, totalPlayers = 0;
            foreach (FileInfo fi in infos)
            {
                try
                {
                    BattleRecord r = ReplayParser.Parse(fi.FullName);
                    if (r.HasResults) withResults++;
                    if (r.Players.Count > 0) withPlayers++;
                    totalPlayers += r.Players.Count;
                    records.Add(r);
                }
                catch (Exception ex)
                {
                    errors.Add(fi.Name + " => " + ex.Message);
                }
            }
            Console.WriteLine("PARSE ok={0} err={1} ms={2} withResults={3} withPlayers={4} players={5}",
                records.Count, errors.Count, sw.ElapsedMilliseconds, withResults, withPlayers, totalPlayers);
            foreach (string e in errors) Console.WriteLine("PARSE_ERR " + e);

            sw.Restart();
            int hitBattles = 0, appearances = 0, byAccount = 0;
            HashSet<string> uniq = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> sample = new List<string>();
            foreach (BattleRecord r in records)
            {
                r.BannedCount = 0;
                foreach (PlayerEntry p in r.Players)
                {
                    BanInfo info;
                    bool byAcc;
                    if (bans.TryMatch(p.Name, p.AccountId, out info, out byAcc))
                    {
                        p.Ban = info;
                        p.MatchedByAccount = byAcc;
                        r.BannedCount++;
                        appearances++;
                        if (byAcc) byAccount++;
                        uniq.Add(p.Name);
                        if (sample.Count < 12)
                        {
                            sample.Add(string.Format("{0} | {1} | {2} | {3} | {4}", p.Name, info.Reason, info.Day, byAcc ? "账号" : "昵称", r.MapDisplay));
                        }
                    }
                }
                if (r.BannedCount > 0) hitBattles++;
            }
            Console.WriteLine("MATCH hitBattles={0} appearances={1} unique={2} byAccount={3} ms={4}",
                hitBattles, appearances, uniq.Count, byAccount, sw.ElapsedMilliseconds);
            foreach (string s in sample) Console.WriteLine("HIT " + s);

            int shown = 0;
            foreach (BattleRecord r in records)
            {
                if (r.BannedCount == 0) continue;
                if (shown++ >= 5) break;
                Console.WriteLine("BATTLE {0} | {1} | {2} | {3} | recorder={4} | players={5} | banned={6} | results={7}",
                    r.TimeText, r.MapDisplay, r.Mode, r.Result, r.RecorderName, r.Players.Count, r.BannedCount, r.HasResults);
                foreach (PlayerEntry p in r.Players)
                {
                    if (!p.Banned) continue;
                    Console.WriteLine("   BAN {0} | team={1} | clan={2} | tank={3} | acct={4} | {5} | {6}",
                        p.Name, p.Team, p.Clan, p.Tank, p.AccountId, p.Ban.Reason, p.Ban.Day);
                }
            }
            return 0;
        }

        private static bool IsDigits(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++) if (!char.IsDigit(s[i])) return false;
            return true;
        }
    }
}






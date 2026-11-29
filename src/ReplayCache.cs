using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace WotBanMonitor
{
    /// <summary>已解析回放的磁盘缓存：启动时复用，只重新解析新增/变化的录像。</summary>
    public static class ReplayCache
    {
        private const int Version = 1;
        private const string FileName = "replay_cache.bin.gz";

        public sealed class Entry
        {
            public long Ticks;
            public long Length;
            public BattleRecord Record;
        }

        private static string CachePath()
        {
            try { return Path.Combine(Program.DataDir(), FileName); }
            catch { return null; }
        }

        public static Dictionary<string, Entry> Load()
        {
            Dictionary<string, Entry> map = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
            string path = CachePath();
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return map;
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (GZipStream gz = new GZipStream(fs, CompressionMode.Decompress))
                using (BinaryReader r = new BinaryReader(gz, Encoding.UTF8))
                {
                    if (r.ReadInt32() != Version) return map;
                    int count = r.ReadInt32();
                    for (int i = 0; i < count; i++)
                    {
                        Entry e = new Entry();
                        e.Ticks = r.ReadInt64();
                        e.Length = r.ReadInt64();
                        e.Record = ReadRecord(r);
                        if (e.Record != null && !string.IsNullOrEmpty(e.Record.Path)) map[e.Record.Path] = e;
                    }
                }
            }
            catch { map.Clear(); }
            return map;
        }

        public static void Save(IEnumerable<BattleRecord> records)
        {
            string path = CachePath();
            if (string.IsNullOrEmpty(path) || records == null) return;
            try
            {
                string tmp = path + ".tmp";
                List<BattleRecord> list = new List<BattleRecord>();
                foreach (BattleRecord b in records) if (b != null && !string.IsNullOrEmpty(b.Path)) list.Add(b);
                using (FileStream fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                using (GZipStream gz = new GZipStream(fs, CompressionLevel.Fastest))
                using (BinaryWriter w = new BinaryWriter(gz, Encoding.UTF8))
                {
                    w.Write(Version);
                    w.Write(list.Count);
                    foreach (BattleRecord b in list)
                    {
                        long ticks = 0, len = 0;
                        try { FileInfo fi = new FileInfo(b.Path); if (fi.Exists) { ticks = fi.LastWriteTimeUtc.Ticks; len = fi.Length; } } catch { }
                        w.Write(ticks);
                        w.Write(len);
                        WriteRecord(w, b);
                    }
                }
                try { if (File.Exists(path)) File.Delete(path); } catch { }
                File.Move(tmp, path);
            }
            catch
            {
                try { if (File.Exists(path + ".tmp")) File.Delete(path + ".tmp"); } catch { }
            }
        }

        private static void W(BinaryWriter w, string s) { w.Write(s ?? ""); }

        private static void WriteRecord(BinaryWriter w, BattleRecord b)
        {
            W(w, b.Path);
            w.Write(b.Time.ToBinary());
            W(w, b.MapDisplay); W(w, b.MapName); W(w, b.Mode); W(w, b.GameplayId);
            w.Write(b.BattleType); w.Write(b.WinnerTeam); w.Write(b.RecorderTeam);
            W(w, b.Result); W(w, b.RecorderName); W(w, b.RecorderTank); W(w, b.RecorderTankRaw);
            W(w, b.Version); W(w, b.Server); w.Write(b.DurationSec); w.Write(b.HasResults); w.Write(b.BannedCount);
            w.Write(b.Players == null ? 0 : b.Players.Count);
            if (b.Players == null) return;
            foreach (PlayerEntry pe in b.Players)
            {
                PlayerEntry p = pe ?? new PlayerEntry();
                W(w, p.Name); W(w, p.Clan); W(w, p.Tank); W(w, p.TankRaw); W(w, p.AccountId);
                w.Write(p.Team); w.Write(p.MatchedByAccount); w.Write(p.IsSelf); w.Write(p.Stats != null);
                if (p.Stats != null)
                {
                    BattleStats s = p.Stats;
                    W(w, s.AccountId);
                    w.Write(s.Xp); w.Write(s.Shots); w.Write(s.Piercings); w.Write(s.DamageDealt);
                    w.Write(s.HitsReceived); w.Write(s.PotentialDamage); w.Write(s.BlockedDamage); w.Write(s.Spotted);
                    w.Write(s.DamagedVehicles); w.Write(s.Kills); w.Write(s.AssistedDamage); w.Write(s.AssistSpotting);
                    w.Write(s.AssistTracking); w.Write(s.AssistStun); w.Write(s.DamageReceived); w.Write(s.HealthLeft);
                    w.Write(s.TypeCompDescr); w.Write(s.CapturePoints); w.Write(s.DefensePoints); w.Write(s.Mileage);
                    w.Write(s.IsAlive);
                }
            }
        }

        private static string R(BinaryReader r) { return r.ReadString(); }

        private static BattleRecord ReadRecord(BinaryReader r)
        {
            BattleRecord b = new BattleRecord();
            b.Path = R(r);
            long timeBin = r.ReadInt64();
            if (timeBin != 0) { try { b.Time = DateTime.FromBinary(timeBin); } catch { b.Time = DateTime.MinValue; } }
            b.MapDisplay = R(r); b.MapName = R(r); b.Mode = R(r); b.GameplayId = R(r);
            b.BattleType = r.ReadInt32(); b.WinnerTeam = r.ReadInt32(); b.RecorderTeam = r.ReadInt32();
            b.Result = R(r); b.RecorderName = R(r); b.RecorderTank = R(r); b.RecorderTankRaw = R(r);
            b.Version = R(r); b.Server = R(r); b.DurationSec = r.ReadInt32(); b.HasResults = r.ReadBoolean(); b.BannedCount = r.ReadInt32();
            int n = r.ReadInt32();
            b.Players = new List<PlayerEntry>(Math.Max(0, n));
            for (int i = 0; i < n; i++)
            {
                PlayerEntry p = new PlayerEntry();
                p.Name = R(r); p.Clan = R(r); p.Tank = R(r); p.TankRaw = R(r); p.AccountId = R(r);
                p.Team = r.ReadInt32(); p.MatchedByAccount = r.ReadBoolean(); p.IsSelf = r.ReadBoolean();
                if (r.ReadBoolean())
                {
                    BattleStats s = new BattleStats();
                    s.AccountId = R(r);
                    s.Xp = r.ReadInt32(); s.Shots = r.ReadInt32(); s.Piercings = r.ReadInt32(); s.DamageDealt = r.ReadInt32();
                    s.HitsReceived = r.ReadInt32(); s.PotentialDamage = r.ReadInt32(); s.BlockedDamage = r.ReadInt32(); s.Spotted = r.ReadInt32();
                    s.DamagedVehicles = r.ReadInt32(); s.Kills = r.ReadInt32(); s.AssistedDamage = r.ReadInt32(); s.AssistSpotting = r.ReadInt32();
                    s.AssistTracking = r.ReadInt32(); s.AssistStun = r.ReadInt32(); s.DamageReceived = r.ReadInt32(); s.HealthLeft = r.ReadInt32();
                    s.TypeCompDescr = r.ReadInt32(); s.CapturePoints = r.ReadInt32(); s.DefensePoints = r.ReadInt32(); s.Mileage = r.ReadInt32();
                    s.IsAlive = r.ReadBoolean();
                    p.Stats = s;
                }
                b.Players.Add(p);
            }
            return b;
        }
    }
}


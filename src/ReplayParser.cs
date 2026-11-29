using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace WotBanMonitor
{
    /// <summary>
    /// 坦克世界回放解析器。
    ///
    /// 支持两种回放结构：
    ///  v1（旧）：[4字节魔数][JSON长度 u32][玩家/车辆信息 JSON][战斗二进制数据]
    ///  v2（2.x）：[4字节魔数][版本 u32=2][元数据 JSON 长度 u32][元数据 JSON]
    ///            [战斗结果 JSON 长度 u32][战斗结果 JSON][战斗二进制数据]
    ///
    /// v2 的元数据里没有 players 字段，玩家名单在战斗结果 JSON 的 [0].players 里；
    /// 若回放未打完（没有战斗结果段），则退回使用元数据 vehicles 里的 name/team 字段。
    /// </summary>
    public static class ReplayParser
    {
        private static readonly JavaScriptSerializer Serializer = new JavaScriptSerializer();

        static ReplayParser()
        {
            Serializer.MaxJsonLength = 128 * 1024 * 1024;
            Serializer.RecursionLimit = 200;
        }

        public static BattleRecord Parse(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            int jsonPos = FindJsonStart(data);
            if (jsonPos < 0) throw new InvalidDataException("未找到回放 JSON 段");

            int jsonLen = (int)ReadUInt32(data, jsonPos - 4);
            if (jsonLen <= 0 || jsonPos + jsonLen > data.Length)
                throw new InvalidDataException("回放 JSON 长度异常");

            string metaJson = Encoding.UTF8.GetString(data, jsonPos, jsonLen).TrimEnd(' ', '\0', '\r', '\n');
            Dictionary<string, object> meta = AsDict(Serializer.DeserializeObject(metaJson));
            if (meta == null) throw new InvalidDataException("回放元数据不是 JSON 对象");

            object[] results = TryParseResults(data, jsonPos + jsonLen);

            BattleRecord rec = new BattleRecord();
            rec.Path = path;
            rec.MapName = GetStr(meta, "mapName");
            rec.MapDisplay = GetStr(meta, "mapDisplayName");
            if (string.IsNullOrEmpty(rec.MapDisplay)) rec.MapDisplay = rec.MapName;
            rec.BattleType = GetInt(meta, "battleType", 0);
            rec.GameplayId = GetStr(meta, "gameplayID");
            rec.RecorderName = GetStr(meta, "playerName");
            string recorderVehicleType = GetStr(meta, "playerVehicle");
            rec.RecorderTankRaw = recorderVehicleType;
            rec.RecorderTank = VehicleNames.Display(recorderVehicleType);
            rec.Version = GetStr(meta, "clientVersionFromExe");
            rec.Server = GetStr(meta, "serverName");
            rec.Time = ParseDateTime(GetStr(meta, "dateTime"), path);
            rec.Mode = ModeName(rec.BattleType, rec.GameplayId);

            Dictionary<string, Dictionary<string, object>> vehicles = BuildVehicleIndex(meta, results);

            Dictionary<string, object> resultRoot = null;
            if (results != null && results.Length > 0)
            {
                resultRoot = AsDict(results[0]);
                if (resultRoot != null) rec.HasResults = true;
            }

            if (resultRoot != null)
            {
                Dictionary<string, object> common = AsDict(GetObj(resultRoot, "common"));
                if (common != null)
                {
                    rec.WinnerTeam = GetInt(common, "winnerTeam", 0);
                    rec.DurationSec = GetInt(common, "duration", 0);
                }
                Dictionary<string, object> players = AsDict(GetObj(resultRoot, "players"));
                if (players != null && players.Count > 0)
                {
                    foreach (KeyValuePair<string, object> kv in players)
                    {
                        Dictionary<string, object> p = AsDict(kv.Value);
                        if (p == null) continue;
                        PlayerEntry pe = new PlayerEntry();
                        pe.Name = GetStr(p, "name");
                        if (string.IsNullOrEmpty(pe.Name)) pe.Name = GetStr(p, "realName");
                        if (string.IsNullOrEmpty(pe.Name)) continue;
                        pe.Clan = CleanClan(GetStr(p, "clanAbbrev"));
                        pe.Team = GetInt(p, "team", 0);
                        if (IsNumericId(kv.Key)) pe.AccountId = kv.Key.Trim();
                        FillFromVehicle(pe, vehicles);
                        rec.Players.Add(pe);
                    }
                }
            }

            if (rec.Players.Count == 0)
            {
                // 旧版 v1：元数据中带 players
                Dictionary<string, object> legacyPlayers = AsDict(GetObj(meta, "players"));
                if (legacyPlayers != null && legacyPlayers.Count > 0)
                {
                    foreach (KeyValuePair<string, object> kv in legacyPlayers)
                    {
                        Dictionary<string, object> p = AsDict(kv.Value);
                        if (p == null) continue;
                        PlayerEntry pe = new PlayerEntry();
                        pe.Name = GetStr(p, "name");
                        if (string.IsNullOrEmpty(pe.Name)) continue;
                        pe.Clan = CleanClan(GetStr(p, "clanAbbrev"));
                        pe.Team = GetInt(p, "team", 0);
                        FillFromVehicle(pe, vehicles);
                        rec.Players.Add(pe);
                    }
                }
            }

            if (rec.Players.Count == 0)
            {
                // 未打完的回放没有战斗结果段：退回元数据的车辆列表（含 fakeName/name/team）
                Dictionary<string, object> metaVehicles = AsDict(GetObj(meta, "vehicles"));
                if (metaVehicles != null)
                {
                    foreach (KeyValuePair<string, object> kv in metaVehicles)
                    {
                        Dictionary<string, object> v = AsDict(kv.Value);
                        if (v == null) continue;
                        string name = GetStr(v, "name");
                        if (string.IsNullOrEmpty(name)) name = GetStr(v, "fakeName");
                        if (string.IsNullOrEmpty(name)) continue;
                        PlayerEntry pe = new PlayerEntry();
                        pe.Name = name;
                        pe.Clan = CleanClan(GetStr(v, "clanAbbrev"));
                        pe.Team = GetInt(v, "team", 0);
                        pe.AccountId = GetStr(v, "accountDBID");
                        if (string.IsNullOrEmpty(pe.AccountId)) pe.AccountId = GetStr(v, "account_id");
                        string vt = GetStr(v, "vehicleType");
                        if (!string.IsNullOrEmpty(vt))
                        {
                            pe.TankRaw = vt;
                            pe.Tank = VehicleNames.Display(vt);
                        }
                        rec.Players.Add(pe);
                    }
                }
            }

            foreach (PlayerEntry pe in rec.Players) FillFromVehicle(pe, vehicles);

            // 解析每名玩家的对局内数据（战斗结果 JSON 的 vehicles 统计）
            if (resultRoot != null && results.Length > 1)
            {
                Dictionary<string, object> statChunks = AsDict(GetObj(resultRoot, "vehicles"));
                Dictionary<string, object> statsRoster = AsDict(results[1]);
                if (statChunks != null && statsRoster != null)
                {
                    Dictionary<string, BattleStats> statsByName = new Dictionary<string, BattleStats>(StringComparer.OrdinalIgnoreCase);
                    Dictionary<string, BattleStats> statsByAccount = new Dictionary<string, BattleStats>(StringComparer.Ordinal);
                    foreach (KeyValuePair<string, object> kv in statsRoster)
                    {
                        Dictionary<string, object> veh = AsDict(kv.Value);
                        if (veh == null) continue;
                        object chunkObj;
                        if (!statChunks.TryGetValue(kv.Key, out chunkObj)) continue;
                        BattleStats st = ParseBattleStats(chunkObj);
                        if (st == null) continue;
                        st.IsAlive = GetInt(veh, "isAlive", 1) != 0;
                        string nm = GetStr(veh, "name");
                        if (!string.IsNullOrEmpty(nm)) statsByName[nm] = st;
                        if (!string.IsNullOrEmpty(st.AccountId)) statsByAccount[st.AccountId] = st;
                    }
                    foreach (PlayerEntry pe in rec.Players)
                    {
                        BattleStats st;
                        if (!string.IsNullOrEmpty(pe.AccountId) && statsByAccount.TryGetValue(pe.AccountId, out st))
                        {
                            pe.Stats = st;
                        }
                        else if (!string.IsNullOrEmpty(pe.Name) && statsByName.TryGetValue(pe.Name, out st))
                        {
                            pe.Stats = st;
                        }
                    }
                }
            }

            // 找到录制者所在的队伍，用于胜负判定与“我方/敌方”标注
            if (!string.IsNullOrEmpty(rec.RecorderName))
            {
                foreach (PlayerEntry pe in rec.Players)
                {
                    if (string.Equals(pe.Name, rec.RecorderName, StringComparison.OrdinalIgnoreCase))
                    {
                        rec.RecorderTeam = pe.Team;
                        break;
                    }
                }
            }

            if (rec.HasResults)
            {
                if (rec.WinnerTeam <= 0) rec.Result = "平局/未知";
                else if (rec.RecorderTeam > 0) rec.Result = rec.WinnerTeam == rec.RecorderTeam ? "胜利" : "失败";
                else rec.Result = "—";
            }
            else
            {
                rec.Result = "—";
            }

            rec.Players.Sort(ComparePlayers);
            return rec;
        }

        private static BattleStats ParseBattleStats(object chunkObj)
        {
            object[] arr = AsArray(chunkObj);
            Dictionary<string, object> d = arr != null && arr.Length > 0 ? AsDict(arr[0]) : AsDict(chunkObj);
            if (d == null) return null;
            BattleStats st = new BattleStats();
            st.AccountId = GetStr(d, "accountDBID");
            st.Xp = GetInt(d, "xp", 0);
            st.Shots = GetInt(d, "shots", 0);
            st.Piercings = GetInt(d, "piercings", 0);
            st.DamageDealt = GetInt(d, "damageDealt", 0);
            st.HitsReceived = GetInt(d, "directHitsReceived", 0) + GetInt(d, "explosionHitsReceived", 0);
            st.PotentialDamage = GetInt(d, "potentialDamageReceived", 0);
            st.DamageReceived = GetInt(d, "damageReceived", 0);
            st.HealthLeft = GetInt(d, "health", 0);
            st.TypeCompDescr = GetInt(d, "typeCompDescr", 0);
            st.BlockedDamage = GetInt(d, "damageBlockedByArmor", 0);
            st.Spotted = GetInt(d, "spotted", 0);
            st.DamagedVehicles = GetInt(d, "damaged", 0);
            st.Kills = GetInt(d, "kills", 0);
            st.AssistedDamage = GetInt(d, "damageAssistedTrack", 0) + GetInt(d, "damageAssistedRadio", 0)
                + GetInt(d, "damageAssistedStun", 0) + GetInt(d, "damageAssistedSmoke", 0)
                + GetInt(d, "damageAssistedInspire", 0);
            st.CapturePoints = GetInt(d, "capturePoints", 0);
            st.DefensePoints = GetInt(d, "droppedCapturePoints", 0);
            st.Mileage = GetInt(d, "mileage", 0);
            return st;
        }

        private static int ComparePlayers(PlayerEntry a, PlayerEntry b)
        {
            int c = a.Team.CompareTo(b.Team);
            if (c != 0) return c;
            return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>清理测试插件误写入的军团标记，正常军团名原样返回。</summary>
        private static string CleanClan(string clan)
        {
            if (string.IsNullOrEmpty(clan)) return "";
            clan = clan.Trim();
            if (clan == "封") return "";
            return clan;
        }
        private static void FillFromVehicle(PlayerEntry pe, Dictionary<string, Dictionary<string, object>> vehicles)
        {
            if (vehicles == null || string.IsNullOrEmpty(pe.Name)) return;
            Dictionary<string, object> v;
            if (!vehicles.TryGetValue(pe.Name, out v)) return;
            string vt = GetStr(v, "vehicleType");
            if (!string.IsNullOrEmpty(vt))
            {
                pe.TankRaw = vt;
                pe.Tank = VehicleNames.Display(vt);
            }
            if (string.IsNullOrEmpty(pe.Clan)) pe.Clan = CleanClan(GetStr(v, "clanAbbrev"));
            if (pe.Team == 0) pe.Team = GetInt(v, "team", 0);
            if (string.IsNullOrEmpty(pe.AccountId)) pe.AccountId = GetStr(v, "accountDBID");
            if (string.IsNullOrEmpty(pe.AccountId)) pe.AccountId = GetStr(v, "account_id");
        }

        private static Dictionary<string, Dictionary<string, object>> BuildVehicleIndex(
            Dictionary<string, object> meta, object[] results)
        {
            Dictionary<string, Dictionary<string, object>> index =
                new Dictionary<string, Dictionary<string, object>>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, object> metaSource = AsDict(GetObj(meta, "vehicles"));
            if (metaSource != null)
            {
                foreach (KeyValuePair<string, object> kv in metaSource)
                {
                    Dictionary<string, object> v = AsDict(kv.Value);
                    if (v == null) continue;
                    string nm = GetStr(v, "name");
                    if (string.IsNullOrEmpty(nm)) nm = GetStr(v, "fakeName");
                    if (!string.IsNullOrEmpty(nm)) index[nm] = v;
                }
            }
            Dictionary<string, object> resultSource = results != null && results.Length > 1 ? AsDict(results[1]) : null;
            if (resultSource != null)
            {
                foreach (KeyValuePair<string, object> kv in resultSource)
                {
                    Dictionary<string, object> v = AsDict(kv.Value);
                    if (v == null) continue;
                    string nm = GetStr(v, "name");
                    if (string.IsNullOrEmpty(nm)) nm = GetStr(v, "fakeName");
                    if (!string.IsNullOrEmpty(nm)) index[nm] = v;
                }
            }
            return index;
        }

        private static object[] TryParseResults(byte[] data, int offset)
        {
            try
            {
                if (offset + 8 > data.Length) return null;
                uint len = BitConverter.ToUInt32(data, offset);
                if (len == 0 || len > (uint)(data.Length - offset - 4)) return null;
                byte first = data[offset + 4];
                if (first != (byte)'[' && first != (byte)'{') return null;
                string json = Encoding.UTF8.GetString(data, offset + 4, (int)len).TrimEnd(' ', '\0', '\r', '\n');
                object parsed = Serializer.DeserializeObject(json);
                object[] arr = AsArray(parsed);
                if (arr != null) return arr;
                Dictionary<string, object> d = AsDict(parsed);
                if (d != null) return new object[] { d };
                return null;
            }
            catch
            {
                return null;
            }
        }

        private static int FindJsonStart(byte[] data)
        {
            int max = Math.Min(64, data.Length - 1);
            for (int i = 0; i <= max - 1; i++)
            {
                if (data[i] == (byte)'{' && data[i + 1] == (byte)'"') return i;
            }
            return -1;
        }

        private static uint ReadUInt32(byte[] data, int offset)
        {
            if (offset < 0 || offset + 4 > data.Length) return 0;
            return BitConverter.ToUInt32(data, offset);
        }

        private static bool IsNumericId(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            s = s.Trim();
            if (s.Length < 8 || s.Length > 12) return false;
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] < '0' || s[i] > '9') return false;
            }
            return true;
        }

        private static DateTime ParseDateTime(string text, string path)
        {
            DateTime dt;
            if (!string.IsNullOrEmpty(text))
            {
                string t = text.Trim();
                if (DateTime.TryParseExact(t, "dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt)) return dt;
                if (DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt)) return dt;
            }
            string fn = Path.GetFileNameWithoutExtension(path);
            if (fn != null && fn.Length >= 13 && fn[8] == '_')
            {
                if (DateTime.TryParseExact(fn.Substring(0, 13), "yyyyMMdd_HHmm", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt)) return dt;
            }
            try { return File.GetLastWriteTime(path); }
            catch { return DateTime.MinValue; }
        }

        private static string ModeName(int battleType, string gameplayId)
        {
            switch (battleType)
            {
                case 1: return "标准战斗";
                case 2: return "训练房";
                case 3: return "连队战斗";
                case 4: return "锦标赛";
                case 5: return "领土战";
                case 6: return "历史战";
                case 7: return "新手教程";
                case 27: return "前线模式";
                default: return "模式 " + battleType.ToString(CultureInfo.InvariantCulture);
            }
        }

        /// <summary>"france:F38_Bat_Chatillon155_58" 或 "uk-GB83_FV4005" -> 便于阅读的短名。</summary>
        private static string PrettyTank(string vehicleType)
        {
            if (string.IsNullOrEmpty(vehicleType)) return "";
            string s = vehicleType.Trim();
            int colon = s.IndexOf(':');
            if (colon >= 0 && colon + 1 < s.Length) s = s.Substring(colon + 1);
            int dash = s.IndexOf('-');
            if (dash > 0 && dash <= 3 && dash + 1 < s.Length) s = s.Substring(dash + 1);
            return s;
        }

        private static object GetObj(Dictionary<string, object> d, string key)
        {
            if (d == null) return null;
            object v;
            if (d.TryGetValue(key, out v)) return v;
            return null;
        }

        private static string GetStr(Dictionary<string, object> d, string key)
        {
            object v = GetObj(d, key);
            if (v == null) return null;
            string s = v as string;
            if (s != null) return s;
            return Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        private static int GetInt(Dictionary<string, object> d, string key, int def)
        {
            object v = GetObj(d, key);
            if (v == null) return def;
            try
            {
                if (v is int) return (int)v;
                if (v is long) return (int)(long)v;
                if (v is decimal) return (int)(decimal)v;
                if (v is double) return (int)(double)v;
                int r;
                if (int.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out r)) return r;
            }
            catch { }
            return def;
        }

        private static Dictionary<string, object> AsDict(object o)
        {
            return o as Dictionary<string, object>;
        }

        private static object[] AsArray(object o)
        {
            object[] arr = o as object[];
            if (arr != null) return arr;
            ArrayList list = o as ArrayList;
            return list != null ? list.ToArray() : null;
        }
    }
}





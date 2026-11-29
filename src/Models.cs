using System;
using System.Collections.Generic;

namespace WotBanMonitor
{
    /// <summary>一条封号记录。</summary>
    public sealed class BanInfo
    {
        public string Nickname = "";
        public string Reason = "";
        public string Duration = "";
        public string Day = "";
        public string Wgid = "";
        public int Count = 1;   // 历史封号次数
    }

    /// <summary>一名玩家在本场战斗内的数据（来自回放战斗结果）。</summary>
    public sealed class BattleStats
    {
        public string AccountId = "";
        public int Xp;
        public int Shots;
        public int Piercings;
        public int DamageDealt;
        public int HitsReceived;
        public int PotentialDamage;
        public int BlockedDamage;
        public int Spotted;
        public int DamagedVehicles;
        public int Kills;
        public int AssistedDamage;
        public int AssistSpotting;
        public int AssistTracking;
        public int AssistStun;
        public int DamageReceived;
        public int HealthLeft;
        public int TypeCompDescr;
        public int CapturePoints;
        public int DefensePoints;
        public int Mileage;
        public bool IsAlive;

        /// <summary>本局战斗力评分：按本场伤害/击杀/协助/点亮/占旗/防守/经验折算，不联网。</summary>
        public int Power
        {
            get
            {
                double v = 500
                    + DamageDealt * 0.45
                    + Kills * 100
                    + AssistedDamage * 0.30
                    + Spotted * 80
                    + CapturePoints * 20
                    + DefensePoints * 40
                    + Xp * 0.15
                    + BlockedDamage * 0.05
                    - HitsReceived * 2;
                if (v < 100) v = 100;
                if (v > 5000) v = 5000;
                return (int)Math.Round(v);
            }
        }
    }

    /// <summary>参战玩家。</summary>
    public sealed class PlayerEntry
    {
        public string Name = "";
        public string Clan = "";
        public string Tank = "";      // 官方中文名（显示用）
        public string TankRaw = "";   // 回放里的内部名
        public string AccountId = "";
        public int Team;
        public BanInfo Ban;
        public bool MatchedByAccount;
        public bool IsSelf;   // 是否是录制者本人（本机）
        public BattleStats Stats;   // 本场对局数据（可能为空）

        public bool Banned { get { return Ban != null; } }
    }

    /// <summary>当前扫描到的本机回放，供战绩明细等页面直接使用，不联网。</summary>
    public static class LocalBattleStore
    {
        public static List<BattleRecord> Records = new List<BattleRecord>();
    }
    /// <summary>一场战斗（一个回放文件）。</summary>
    public sealed class BattleRecord
    {
        public string Path = "";
        public DateTime Time = DateTime.MinValue;
        public string MapDisplay = "";
        public string MapName = "";
        public string Mode = "";
        public string GameplayId = "";
        public int BattleType;
        public int WinnerTeam;
        public int RecorderTeam;
        public string Result = "—";
        public string RecorderName = "";
        public string RecorderTank = "";
        public string RecorderTankRaw = "";
        public string Version = "";
        public string Server = "";
        public int DurationSec;
        public bool HasResults;
        public int BannedCount;
        public List<PlayerEntry> Players = new List<PlayerEntry>();

        public string TimeText
        {
            get { return Time == DateTime.MinValue ? "—" : Time.ToString("MM-dd HH:mm"); }
        }

        public string FullTimeText
        {
            get { return Time == DateTime.MinValue ? "—" : Time.ToString("yyyy-MM-dd HH:mm:ss"); }
        }

        public string DurationText
        {
            get
            {
                if (DurationSec <= 0) return "—";
                return string.Format("{0}:{1:00}", DurationSec / 60, DurationSec % 60);
            }
        }
    }

    /// <summary>军团成员（来自本机回放统计）。</summary>
    public sealed class ClanMember
    {
        public string Name = "";
        public string AccountId = "";
        public int Power = -1;
        public int PowerSum;
        public int Battles;
        public string PowerText { get { return Power < 0 ? "—" : Power.ToString(); } }
    }

    /// <summary>盒子效率预览行。</summary>
    public sealed class BoxRow
    {
        public PlayerEntry Player;
        public int Tier;
        public string ClassCode = "";
        public BoxPowerResult Result;
    }

    /// <summary>封禁名单统计里的一名玩家（跨回放聚合）。</summary>
    public sealed class BanStatRow
    {
        public string Name = "";
        public string Clan = "";
        public string AccountId = "";
        public int Total;
        public int Enemy;
        public int Ally;
        public DateTime FirstTime;
        public DateTime LastTime;
        public BanInfo Ban;
        public readonly List<BattleRecord> Battles = new List<BattleRecord>();

        public string FirstText { get { return FirstTime == DateTime.MinValue ? "—" : FirstTime.ToString("yyyy-MM-dd"); } }
        public string LastText { get { return LastTime == DateTime.MinValue ? "—" : LastTime.ToString("yyyy-MM-dd"); } }
        public string BanDayText { get { return Ban == null || string.IsNullOrEmpty(Ban.Day) ? "—" : Ban.Day; } }
        public string BanReasonText { get { return Ban == null || string.IsNullOrEmpty(Ban.Reason) ? "—" : Ban.Reason; } }
    }

    /// <summary>封禁名单统计里点开玩家后的同场记录。</summary>
    public sealed class BanBattleRef
    {
        public BattleRecord Battle;
        public bool IsEnemy;
        public int EnemyBanned;
        public int AllyBanned;
        public string Tank = "";
    }

    /// <summary>一场对局里的封禁玩家（含本场数据）。</summary>
    public sealed class BannedBattlePlayerRow
    {
        public PlayerEntry Player;
        public bool IsEnemy;
    }

    /// <summary>封禁批次名单里的一行（附本机回放里统计到的军团/平均本局战斗力）。</summary>
    public sealed class BanRow
    {
        public BanInfo Ban;
        public string Clan = "";
        public int Power = -1;   // -1 表示本机回放里没有该玩家的战斗数据
        public int OujPower = -1;   // -1 表示还没查到偶游战力
        public bool OujLoading;
        public string PowerText { get { return Power < 0 ? "—" : Power.ToString(); } }
    }
}










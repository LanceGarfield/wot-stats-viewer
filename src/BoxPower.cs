using System;

namespace WotBanMonitor
{
    /// <summary>单场盒子效率（详情战斗力）计算模型 v2，按 NGA 公开公式实现。</summary>
    public sealed class BoxPowerResult
    {
        public bool Ok;
        public string Error = "";
        public int Tier;
        public string ClassCode = "";
        public bool Win;
        public double DamageScore;
        public double SpotScore;
        public double ResistanceScore;
        public double BaseScore;      // B
        public double CaptureBonus;   // bC
        public double DefenseBonus;   // bF
        public double Multiplier;     // M
        public double Unclamped;      // U
        public double Score;          // S
        public int ListScore;         // ceil(S)
        public bool Capped;
        public double AssistTotal;
        public double WeightedDamage;
    }

    public static class BoxPower
    {
        // 等级 -> [伤害基准 E, 战斗力上限 L]
        private static readonly double[] TierBase = new double[] { 0, 0, 0, 0, 0, 650, 800, 1100, 1500, 1800, 2000, 2300 };
        private static readonly double[] TierCap = new double[] { 0, 0, 0, 0, 0, 1350, 1500, 1650, 2000, 2300, 2600, 3000 };

        // 车型参数：rho 车型修正 / alpha 协助比例 / spotWin 胜利发现分 / spotOther 失败发现分
        private static double Rho(string cls)
        {
            return cls == "TD" ? 0.9 : 1.0;
        }
        private static double Alpha(string cls)
        {
            if (cls == "LT" || cls == "SPG") return 0.7;
            return 0.5;
        }
        private static double SpotWin(string cls)
        {
            if (cls == "LT") return 82.5;
            if (cls == "MT") return 66;
            if (cls == "HT") return 55;
            return 44;
        }
        private static double SpotOther(string cls)
        {
            return cls == "LT" ? 40.5 : 36;
        }

        /// <summary>根据回放内的本场数据计算盒子效率。tier 为 5~11，classCode 为 LT/MT/HT/TD/SPG。</summary>
        public static BoxPowerResult Calculate(int tier, string classCode, bool win, BattleStats st)
        {
            BoxPowerResult r = new BoxPowerResult();
            r.Tier = tier;
            r.ClassCode = classCode;
            r.Win = win;
            if (tier < 5 || tier > 11) { r.Error = "等级不支持（仅 5-11 级）"; return r; }
            if (string.IsNullOrEmpty(classCode) || (classCode != "LT" && classCode != "MT" && classCode != "HT" && classCode != "TD" && classCode != "SPG"))
            {
                r.Error = "车型未知";
                return r;
            }
            if (st == null) { r.Error = "没有本场数据"; return r; }

            double E = TierBase[tier];
            double L = TierCap[tier];
            double rho = Rho(classCode);
            double alpha = Alpha(classCode);
            double sigma = win ? SpotWin(classCode) : SpotOther(classCode);
            double d = win ? 704.0 : 513.0;
            double lambda = win ? 220.0 : 180.0;
            double upper = win ? 506.0 : 414.0;

            double A = (double)st.AssistSpotting + st.AssistTracking + st.AssistStun;
            double W = (double)st.DamageDealt + alpha * A;
            double denom = (double)st.DamageReceived + st.HealthLeft;
            if (denom <= 0) { r.Error = "受伤 + 剩余血量必须大于 0"; return r; }

            double resistanceRaw = lambda * (((double)st.PotentialDamage - 0.8 * st.DamageReceived) / denom);
            double resistance = Math.Min(upper, Math.Max(0.0, resistanceRaw));
            double damage = d * W / (E * rho);
            double spot = sigma * st.Spotted;
            double B = damage + spot + resistance;

            double bC = st.CapturePoints < 75 ? 0.0007 * st.CapturePoints : 0.002 * st.CapturePoints;
            double bF = st.DefensePoints < 75 ? 0.0015 * st.DefensePoints : 0.0025 * st.DefensePoints;
            double M = 1.0 + bC + bF;
            double U = B * M;
            double S = Math.Min(L, U);

            r.DamageScore = damage;
            r.SpotScore = spot;
            r.ResistanceScore = resistance;
            r.BaseScore = B;
            r.CaptureBonus = bC;
            r.DefenseBonus = bF;
            r.Multiplier = M;
            r.Unclamped = U;
            r.Score = S;
            r.ListScore = (int)Math.Ceiling(S);
            r.Capped = U > L;
            r.AssistTotal = A;
            r.WeightedDamage = W;
            r.Ok = true;
            return r;
        }
    }
}

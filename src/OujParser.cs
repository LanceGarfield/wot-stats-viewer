using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.IO;
using System.Net;
using System.Web.Script.Serialization;
using System.Text.RegularExpressions;

namespace WotBanMonitor
{
    /// <summary>
    /// 偶游盒子（wotbox.ouj.com）个人战绩页解析器。
    /// 页面为服务端渲染 HTML，这里先去标签再按文本顺序提取数值。
    /// </summary>
    public sealed class OujStats
    {
        public bool HasPower;
        public int Power;

        public bool HasWinRate;
        public double WinRate;

        public bool HasRecord;
        public int Wins, Losses, Total;

        public bool HasHitRate;
        public int HitRate;

        public bool HasLevel;
        public double AvgLevel;

        public bool HasDamage;
        public int Damage;
        public bool HasXp;
        public int Xp;
        public bool HasFrags;
        public double Frags;
        public bool HasCapture;
        public double Capture;
        public bool HasDefend;
        public double Defend;
        public bool HasSpot;
        public double Spot;

        public string UpdateTime = "";
        public string Comment = "";
        /// <summary>页面自报的玩家昵称（从页面链接里的 pn= 参数解析），用于校验返回页是否对应当前玩家。</summary>
        public string DisplayedName = "";

        public bool Any { get { return HasPower || HasWinRate || HasRecord; } }

        private static string ExtractDisplayedName(string html)
        {
            if (string.IsNullOrEmpty(html)) return "";
            try
            {
                Match m = Regex.Match(html, @"[?&]pn=([^""'&<>\s\\]+)", RegexOptions.IgnoreCase);
                if (!m.Success) return "";
                string raw = m.Groups[1].Value;
                return Uri.UnescapeDataString(raw).Trim();
            }
            catch { return ""; }
        }

        public static bool NameMatches(string displayed, string requested)
        {
            if (string.IsNullOrEmpty(displayed) || string.IsNullOrEmpty(requested)) return true;
            return string.Equals(displayed.Trim(), requested.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        public static OujStats Parse(string html)
        {
            OujStats s = new OujStats();
            if (string.IsNullOrEmpty(html)) return s;
            string text = ToText(html);

            Match m = Regex.Match(text, @"战斗力\s*(?:[:：]\s*)?([0-9]{3,5})");
            if (!m.Success) m = Regex.Match(text, @"战斗力(?!超过)[\s\S]{0,40}?([0-9]{3,5})");
            if (m.Success)
            {
                int v;
                if (int.TryParse(m.Groups[1].Value, out v)) { s.HasPower = true; s.Power = v; }
            }

            m = Regex.Match(text, @"胜率[\s\S]{0,60}?([0-9]{1,3})\s*%");
            if (m.Success)
            {
                double v;
                if (double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out v))
                {
                    s.HasWinRate = true;
                    s.WinRate = v;
                }
            }

            m = Regex.Match(text, @"胜\s*([0-9]{1,6})\s*负\s*([0-9]{1,6})\s*总\s*([0-9]{1,6})");
            if (!m.Success) m = Regex.Match(text, @"胜\s*([0-9]{1,6})[\s\S]{0,20}?负\s*([0-9]{1,6})[\s\S]{0,20}?总\s*([0-9]{1,6})");
            if (m.Success)
            {
                int wins, losses, total;
                if (int.TryParse(m.Groups[1].Value, out wins) && int.TryParse(m.Groups[2].Value, out losses)
                    && int.TryParse(m.Groups[3].Value, out total))
                {
                    s.HasRecord = true;
                    s.Wins = wins; s.Losses = losses; s.Total = total;
                }
            }

            m = Regex.Match(text, @"命中率[\s\S]{0,30}?([0-9]{1,3})\s*%");
            if (m.Success)
            {
                int v;
                if (int.TryParse(m.Groups[1].Value, out v)) { s.HasHitRate = true; s.HitRate = v; }
            }

            m = Regex.Match(text, @"出战等级[\s\S]{0,40}?([0-9]{1,2}(?:\.[0-9])?)");
            if (m.Success)
            {
                double v;
                if (double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out v))
                {
                    s.HasLevel = true;
                    s.AvgLevel = v;
                }
            }

            s.HasDamage = TryInt(text, @"杀伤[\s\S]{0,60}?([0-9][0-9,]*)", out s.Damage);
            s.HasXp = TryInt(text, @"经验[\s\S]{0,60}?([0-9][0-9,]*)", out s.Xp);
            s.HasFrags = TryDouble(text, @"击毁[\s\S]{0,60}?([0-9]+(?:\.[0-9]+)?)", out s.Frags);
            s.HasCapture = TryDouble(text, @"占领[\s\S]{0,60}?([0-9]+(?:\.[0-9]+)?)", out s.Capture);
            s.HasDefend = TryDouble(text, @"防守[\s\S]{0,60}?([0-9]+(?:\.[0-9]+)?)", out s.Defend);
            s.HasSpot = TryDouble(text, @"发现[\s\S]{0,60}?([0-9]+(?:\.[0-9]+)?)", out s.Spot);

            s.DisplayedName = ExtractDisplayedName(html);
            Match m2 = Regex.Match(text, @"更新时间[:：]\s*([0-9]{4}-[0-9]{2}-[0-9]{2}(?:[ 0-9:]{0,9}))");
            if (m2.Success) s.UpdateTime = m2.Groups[1].Value.Trim();

            m = Regex.Match(text, @"盒子评价\s*([\s\S]{0,160}?)\s*(?:使用频率最高|近1000场|近期战绩|$)");
            if (m.Success)
            {
                string c = m.Groups[1].Value.Trim();
                c = Regex.Replace(c, @"\s+", " ");
                if (c.Length > 120) c = c.Substring(0, 120);
                s.Comment = c;
            }

            return s;
        }

        private static bool TryInt(string text, string pattern, out int value)
        {
            value = 0;
            Match m = Regex.Match(text, pattern);
            if (!m.Success) return false;
            string raw = m.Groups[1].Value.Replace(",", "");
            return int.TryParse(raw, out value);
        }

        private static bool TryDouble(string text, string pattern, out double value)
        {
            value = 0;
            Match m = Regex.Match(text, pattern);
            if (!m.Success) return false;
            return double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out value);
        }

        private static string ToText(string html)
        {
            string s = Regex.Replace(html, @"(?is)<script[\s\S]*?</script>", " ");
            s = Regex.Replace(s, @"(?is)<style[\s\S]*?</style>", " ");
            s = Regex.Replace(s, @"<[^>]*>", " ");
            s = Regex.Replace(s, @"&nbsp;?", " ").Replace("&#160;", " ");
            s = s.Replace("&amp;", "&").Replace("&lt;", "<").Replace("&gt;", ">").Replace("&quot;", "\"");
            s = Regex.Replace(s, @"\s+", " ");
            return s;
        }
    }
    internal sealed class AccountSearchResult
    {
        public string Id = "";
        public string Name = "";
        public string ClanTag = "";
    }

    /// <summary>官网 accounts 搜索接口：用昵称解析账号ID（需要 XHR 请求头）。</summary>
    internal static class OfficialAccountSearch
    {
        public static AccountSearchResult Find(string nick)
        {
            if (string.IsNullOrEmpty(nick)) return null;
            string url = "https://wotgame.cn/zh-cn/community/accounts/search/?name="
                + Uri.EscapeDataString(nick.Trim()) + "&name_gt=";
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36";
            req.Referer = "https://wotgame.cn/zh-cn/community/accounts/";
            req.Accept = "application/json, text/javascript, */*; q=0.01";
            req.Headers.Add("X-Requested-With", "XMLHttpRequest");
            req.Timeout = 9000;
            req.ReadWriteTimeout = 9000;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream s = resp.GetResponseStream())
            using (StreamReader r = new StreamReader(s, Encoding.UTF8))
            {
                string json = r.ReadToEnd();
                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
                object[] arr = root != null && root.ContainsKey("response") ? root["response"] as object[] : null;
                if (arr == null || arr.Length == 0) return null;
                Dictionary<string, object> first = arr[0] as Dictionary<string, object>;
                if (first == null) return null;
                object idObj, nameObj, clanObj;
                AccountSearchResult result = new AccountSearchResult();
                if (first.TryGetValue("account_id", out idObj) && idObj != null) result.Id = Convert.ToString(idObj).Trim();
                if (first.TryGetValue("account_name", out nameObj) && nameObj != null) result.Name = Convert.ToString(nameObj);
                if (first.TryGetValue("clan_tag", out clanObj) && clanObj != null) result.ClanTag = Convert.ToString(clanObj);
                return string.IsNullOrEmpty(result.Id) ? null : result;
            }
        }
    }

}




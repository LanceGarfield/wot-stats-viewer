using System;
using System.Globalization;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace WotBanMonitor
{
    internal sealed class AccountTankRow
    {
        public string Name = "";
        public string TechName = "";
        public int Tier;
        public string Type = "";
        public int Battles;
        public double WinRate;
        public int AvgDamage;
        public int Marks;
        public int Mastery;
        public string Nation = "";
    }

    internal sealed class AccountSnapshot
    {
        public bool Ok;
        public string Error = "";
        public int Wtr;
        public int Battles;
        public double WinRate;
        public int AvgDamage;
        public int MaxDamage;
        public int Frags;
        public int MaxFrags;
        public int AvgAssist;
        public int AvgBlocked;
        public int MaxAssist;
        public int MaxBlocked;
        public int AvgXp;
        public int MaxXp;
        public int UniqueAchievements;
        public int TotalAchievements;
        public int MasteryOwned;
        public int VehiclesCount;
        public int Marks3, Marks2, Marks1, Marks0;
        public bool OujOk;
        public string OujError = "";
        public int OujPower;
        public double OujWinRate;
        public int OujTotal, OujWins;
        public int OujDamage;
        public double OujFrags;
        public string OujUpdate = "";
        public string OujCachedPower = "";
        public long CachedTicks;
        public List<AccountTankRow> Tanks = new List<AccountTankRow>();
    }

    /// <summary>坦克战绩列表（坦克/等级/类型/场次/胜率/场均伤害/环数/精通）。</summary>
    public sealed class AccountTankList : DarkScrollList
    {
        public AccountTankList()
        {
            RowHeight = Theme.S(30);
            HeaderHeight = Theme.S(28);
            AutoSelectFirst = false;
            EmptyText = "正在从官网查询坦克战绩…";
        }

        private void Cols(int width, out int nameW, out int nationW, out int tierW, out int typeW, out int battlesW,
            out int wrW, out int dmgW, out int marksW, out int masteryW, out int gap)
        {
            gap = Theme.S(10);
            nationW = Theme.S(64);
            tierW = Theme.S(48);
            typeW = Theme.S(78);
            battlesW = Theme.S(62);
            wrW = Theme.S(64);
            dmgW = Theme.S(78);
            marksW = Theme.S(58);
            masteryW = Theme.S(54);
            nameW = width - ScrollBarWidth - Theme.S(24) - gap * 8 - nationW - tierW - typeW - battlesW - wrW - dmgW - marksW - masteryW;
            if (nameW < Theme.S(120)) nameW = Theme.S(120);
        }

        protected override void PaintHeader(Graphics g)
        {
            int nameW, nationW, tierW, typeW, battlesW, wrW, dmgW, marksW, masteryW, gap;
            Cols(Width, out nameW, out nationW, out tierW, out typeW, out battlesW, out wrW, out dmgW, out marksW, out masteryW, out gap);
            Font f = Theme.Cached(8.5f);
            int x = Theme.S(12);
            Theme.DrawText(g, "坦克", f, Theme.TextMuted, new Rectangle(x, 0, nameW, HeaderHeight), Theme.LeftFlags); x += nameW + gap;
            Theme.DrawText(g, "国家", f, Theme.TextMuted, new Rectangle(x, 0, nationW, HeaderHeight), Theme.LeftFlags); x += nationW + gap;
            Theme.DrawText(g, "等级", f, Theme.TextMuted, new Rectangle(x, 0, tierW, HeaderHeight), Theme.LeftFlags); x += tierW + gap;
            Theme.DrawText(g, "类型", f, Theme.TextMuted, new Rectangle(x, 0, typeW, HeaderHeight), Theme.LeftFlags); x += typeW + gap;
            Theme.DrawText(g, "场次", f, Theme.TextMuted, new Rectangle(x, 0, battlesW, HeaderHeight), Theme.LeftFlags); x += battlesW + gap;
            Theme.DrawText(g, "胜率", f, Theme.TextMuted, new Rectangle(x, 0, wrW, HeaderHeight), Theme.LeftFlags); x += wrW + gap;
            Theme.DrawText(g, "场均伤害", f, Theme.TextMuted, new Rectangle(x, 0, dmgW, HeaderHeight), Theme.LeftFlags); x += dmgW + gap;
            Theme.DrawText(g, "环数", f, Theme.TextMuted, new Rectangle(x, 0, marksW, HeaderHeight), Theme.LeftFlags); x += marksW + gap;
            Theme.DrawText(g, "精通", f, Theme.TextMuted, new Rectangle(x, 0, masteryW, HeaderHeight), Theme.LeftFlags);
        }

        protected override void PaintRow(Graphics g, Rectangle r, int index, object rowObj, bool selected, bool hover)
        {
            AccountTankRow row = rowObj as AccountTankRow;
            if (row == null) return;
            int nameW, nationW, tierW, typeW, battlesW, wrW, dmgW, marksW, masteryW, gap;
            Cols(r.Width, out nameW, out nationW, out tierW, out typeW, out battlesW, out wrW, out dmgW, out marksW, out masteryW, out gap);
            int x = Theme.S(12);
            Theme.DrawText(g, row.Name, Theme.Cached(8.5f), Theme.TextPrimary, new Rectangle(x, r.Y, nameW, r.Height), Theme.LeftFlags); x += nameW + gap;
            Theme.DrawText(g, NationName(row.Nation), Theme.Cached(8.5f), Theme.TextMuted, new Rectangle(x, r.Y, nationW, r.Height), Theme.LeftFlags); x += nationW + gap;
            Theme.DrawText(g, row.Tier > 0 ? ("Lv." + row.Tier) : "—", Theme.Cached(8.5f), Theme.TextMuted, new Rectangle(x, r.Y, tierW, r.Height), Theme.LeftFlags); x += tierW + gap;
            Theme.DrawText(g, TypeName(row.Type), Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, typeW, r.Height), Theme.LeftFlags); x += typeW + gap;
            Theme.DrawText(g, row.Battles.ToString("N0"), Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, battlesW, r.Height), Theme.LeftFlags); x += battlesW + gap;
            Theme.DrawText(g, row.Battles > 0 ? row.WinRate.ToString("0.00") + "%" : "—", Theme.Cached(8.5f),
                row.WinRate >= 50 ? Theme.Friendly : Theme.DangerText, new Rectangle(x, r.Y, wrW, r.Height), Theme.LeftFlags); x += wrW + gap;
            Theme.DrawText(g, row.AvgDamage.ToString("N0"), Theme.Cached(8.5f), Theme.TextPrimary, new Rectangle(x, r.Y, dmgW, r.Height), Theme.LeftFlags); x += dmgW + gap;
            string marks = row.Marks >= 3 ? "3环" : (row.Marks == 2 ? "2环" : (row.Marks == 1 ? "1环" : "—"));
            Theme.DrawText(g, marks, Theme.Cached(8.5f), row.Marks > 0 ? Theme.Accent : Theme.TextMuted, new Rectangle(x, r.Y, marksW, r.Height), Theme.LeftFlags); x += marksW + gap;
            string mastery = row.Mastery >= 4 ? "M" : (row.Mastery == 3 ? "1级" : (row.Mastery == 2 ? "2级" : (row.Mastery == 1 ? "3级" : "—")));
            Theme.DrawText(g, mastery, Theme.Cached(8.5f), row.Mastery >= 3 ? Theme.Accent : Theme.TextMuted, new Rectangle(x, r.Y, masteryW, r.Height), Theme.LeftFlags);
        }

        public static string NationName(string nation)
        {
            if (nation == "china") return "中国";
            if (nation == "ussr") return "苏联";
            if (nation == "germany") return "德国";
            if (nation == "usa") return "美国";
            if (nation == "france") return "法国";
            if (nation == "uk") return "英国";
            if (nation == "japan") return "日本";
            if (nation == "czech") return "捷克";
            if (nation == "poland") return "波兰";
            if (nation == "sweden") return "瑞典";
            if (nation == "italy") return "意大利";
            return string.IsNullOrEmpty(nation) ? "—" : nation;
        }

        private static string TypeName(string type)
        {
            if (type == "lightTank") return "轻型坦克";
            if (type == "mediumTank") return "中型坦克";
            if (type == "heavyTank") return "重型坦克";
            if (type == "AT-SPG") return "自行反坦克炮";
            if (type == "SPG") return "自行火炮";
            return string.IsNullOrEmpty(type) ? "—" : type;
        }
    }

    /// <summary>“我的账号”扩展页：官网个人战绩、成就/精通、坦克环数一次采集展示。</summary>
    public sealed class MyAccountForm : Form
    {
        private readonly bool _selfAccount;
        private SearchBox _searchBox;
        private FlatButton _btnSearch;
        private bool _lookupRunning;
        private readonly string _nick;
        private readonly string _accountId;
        private readonly string _clan;
        private readonly int _localCount;
        private readonly int _localWins;

        private Label _name;
        private Label _sub;
        private Label _status;
        private StatCard[] _cards = new StatCard[11];
        private int _uniqueAch, _totalAch, _masteryOwned, _vehiclesCount;
        private CardPanel _achCard;
        private Label _achLine1;
        private Label _achLine2;
        private Label _achLine3;
        private CardPanel _markCard;
        private CardPanel _oujCard;
        private Label _oujLine1;
        private Label _oujLine2;
        private Label _oujLine3;
        private Label _tankTitle;
        private FlatButton _btnFilterAll;
        private FlatButton _btnFilter3;
        private FlatButton _btnFilter2;
        private FlatButton _btnFilter1;
        private FilterDropdown _countryCombo;
        private FilterDropdown _tierCombo;
        private readonly List<AccountTankRow> _allTanks = new List<AccountTankRow>();
        private int _markFilter;
        private string _tankCountText = "";
        private Label _markLine1;
        private Label _markLine2;
        private Label _markLine3;
        private CardPanel _tankCard;
        private AccountTankList _tankList;
        private FlatButton _btnRefresh;
        private FlatButton _btnHistory;
        private FlatButton _btnClose;
        private bool _loading;

        private readonly BanInfo _banInfo;
        public MyAccountForm(string nick, string accountId, string clan, int localCount, int localWins, bool selfAccount = true, BanInfo ban = null)
        {
            _selfAccount = selfAccount;
            _nick = nick == null ? "" : nick;
            _accountId = accountId == null ? "" : accountId;
            _clan = clan == null ? "" : clan;
            _localCount = localCount;
            _localWins = localWins;
            _banInfo = ban;

            SuspendLayout();
            Text = selfAccount ? "我的账号" : "玩家资料";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.WindowBg;
            ClientSize = new Size(Theme.S(1180), Theme.S(820));
            MinimumSize = new Size(Theme.S(980), Theme.S(640));
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = Theme.Cached(9.5f);

            _name = new Label();
            _name.Text = _nick;
            _name.AutoSize = false;
            _name.Font = Theme.Cached(17f, FontStyle.Bold);
            _name.ForeColor = Theme.TextPrimary;

            _sub = new Label();
            _sub.AutoSize = false;
            _sub.Font = Theme.Cached(9f);
            _sub.ForeColor = Theme.TextSecondary;
            string clanText = string.IsNullOrEmpty(_clan) ? "无军团" : (_clan + " 军团");
            string localRate = _localCount > 0 ? (_localWins * 100.0 / _localCount).ToString("0.0") + "%" : "—";
            _sub.Text = "账号ID " + (_accountId.Length > 0 ? _accountId : "—") + "   ·   " + clanText
                + "   ·   本机录制 " + _localCount + " 场 · 胜率 " + localRate
                + "   ·   " + (_banInfo == null ? "未在封禁名单" : ("封禁 " + (_banInfo.Day ?? "—") + " " + (_banInfo.Reason ?? "")));
            _sub.ForeColor = _banInfo == null ? Theme.TextSecondary : Theme.DangerText;

            _status = new Label();
            _status.AutoSize = false;
            _status.Font = Theme.Cached(8.5f);
            _status.ForeColor = Theme.TextMuted;
            _status.Text = "正在从 wotgame.cn 查询个人战绩、成就与坦克数据…";

            Controls.Add(_name);
            Controls.Add(_sub);
            Controls.Add(_status);

            for (int i = 0; i < _cards.Length; i++)
            {
                _cards[i] = new StatCard();
                Controls.Add(_cards[i]);
            }
            _cards[0].Title = "WTR 个人等级";
            _cards[0].ValueColor = Theme.Accent;
            _cards[1].Title = "总场次";
            _cards[2].Title = "胜率";
            _cards[3].Title = "场均伤害";
            _cards[4].Title = "最高伤害";
            _cards[5].Title = "击毁坦克";
            _cards[6].Title = "最高击毁";
            _cards[7].Title = "场均助攻";
            _cards[8].Title = "场均抵挡";
            _cards[9].Title = "最高协助";
            _cards[10].Title = "最高抵挡";

            _searchBox = new SearchBox();
            _searchBox.Placeholder = "昵称 / 账号ID / 官网链接";
            _btnSearch = new FlatButton();
            _btnSearch.Text = "查询";
            _btnSearch.Primary = true;
            _btnSearch.Click += delegate { StartAccountLookup(); };
            _searchBox.KeyDown += delegate(object s, KeyEventArgs ke)
            {
                if (ke.KeyCode == Keys.Enter) { ke.SuppressKeyPress = true; StartAccountLookup(); }
            };
            Controls.Add(_searchBox);
            Controls.Add(_btnSearch);

            _achCard = new CardPanel();
            _achLine1 = MakeCardLabel(10f, FontStyle.Bold, Theme.TextPrimary);
            _achLine2 = MakeCardLabel(9f, FontStyle.Regular, Theme.TextSecondary);
            _achLine3 = MakeCardLabel(9f, FontStyle.Regular, Theme.TextMuted);
            _achLine1.Text = "成就与勋章";
            _achLine2.Text = "独特成就 — / 总计 —";
            _achLine3.Text = "点击查看全部勋章 →";
            _achCard.Controls.Add(_achLine1);
            _achCard.Controls.Add(_achLine2);
            _achCard.Controls.Add(_achLine3);
            _achCard.Cursor = Cursors.Hand;
            _achLine1.Cursor = Cursors.Hand; _achLine2.Cursor = Cursors.Hand; _achLine3.Cursor = Cursors.Hand;
            _achCard.Click += delegate { OpenAchievements(); };
            _achLine1.Click += delegate { OpenAchievements(); };
            _achLine2.Click += delegate { OpenAchievements(); };
            _achLine3.Click += delegate { OpenAchievements(); };
            Controls.Add(_achCard);

            _markCard = new CardPanel();
            _markLine1 = MakeCardLabel(10f, FontStyle.Bold, Theme.TextPrimary);
            _markLine2 = MakeCardLabel(9f, FontStyle.Regular, Theme.TextSecondary);
            _markLine3 = MakeCardLabel(9f, FontStyle.Regular, Theme.TextMuted);
            _markLine1.Text = "坦克环数（三环 / 二环 / 一环）";
            _markLine2.Text = "三环 — 辆   二环 — 辆   一环 — 辆";
            _markLine3.Text = "共 — 辆坦克";
            _markCard.Controls.Add(_markLine1);
            _markCard.Controls.Add(_markLine2);
            _markCard.Controls.Add(_markLine3);
            Controls.Add(_markCard);

            _oujCard = new CardPanel();
            _oujLine1 = MakeCardLabel(10f, FontStyle.Bold, Theme.TextPrimary);
            _oujLine2 = MakeCardLabel(9f, FontStyle.Regular, Theme.TextSecondary);
            _oujLine3 = MakeCardLabel(9f, FontStyle.Regular, Theme.TextMuted);
            _oujLine1.Text = "偶游效率（wotbox.ouj.com）";
            _oujLine2.Text = "查询中…";
            _oujLine3.Text = "";
            _oujCard.Controls.Add(_oujLine1);
            _oujCard.Controls.Add(_oujLine2);
            _oujCard.Controls.Add(_oujLine3);
            Controls.Add(_oujCard);

            _tankCard = new CardPanel();
            _tankTitle = MakeCardLabel(10f, FontStyle.Bold, Theme.TextPrimary);
            _tankTitle.Text = "坦克战绩";
            _tankCard.Controls.Add(_tankTitle);
            _btnFilterAll = MakeFilterButton("全部", 0);
            _btnFilter3 = MakeFilterButton("三环", 3);
            _btnFilter2 = MakeFilterButton("二环", 2);
            _btnFilter1 = MakeFilterButton("一环", 1);
            _tankCard.Controls.Add(_btnFilterAll);
            _tankCard.Controls.Add(_btnFilter3);
            _tankCard.Controls.Add(_btnFilter2);
            _tankCard.Controls.Add(_btnFilter1);
            _countryCombo = MakeFilterCombo(true);
            _tierCombo = MakeFilterCombo(false);
            _tankCard.Controls.Add(_countryCombo);
            _tankCard.Controls.Add(_tierCombo);
            _tankList = new AccountTankList();
            _tankCard.Controls.Add(_tankList);
            Controls.Add(_tankCard);

            _btnHistory = new FlatButton();
            _btnHistory.Text = "战绩明细";
            _btnHistory.ShowBorder = true;
            _btnHistory.Click += delegate { using (BattleHistoryForm dlg = new BattleHistoryForm(_nick, _accountId)) { dlg.ShowDialog(this); } };
            Controls.Add(_btnHistory);
            _btnRefresh = new FlatButton();
            _btnRefresh.Text = "刷新数据";
            _btnRefresh.ShowBorder = true;
            _btnRefresh.Click += delegate { StartFetch(); };
            Controls.Add(_btnRefresh);

            _btnClose = new FlatButton();
            _btnClose.Text = "关闭";
            _btnClose.Primary = true;
            _btnClose.Click += delegate { Close(); };
            Controls.Add(_btnClose);

            Shown += delegate
            {
                Native.DarkTitleBar(this);
                Program.EnableEscClose(this);
                LayoutUi();
                if (string.IsNullOrEmpty(_accountId))
                {
                    _status.Text = "本机回放没有记录账号ID，无法查询官网资料。";
                    _status.ForeColor = Theme.TextMuted;
                    _btnRefresh.Enabled = false;
                }
                else
                {
                    AccountSnapshot cached = LoadCache(_accountId);
                    if (cached != null)
                    {
                        ApplySnapshot(cached);
                        DateTime at = new DateTime(cached.CachedTicks, DateTimeKind.Utc).ToLocalTime();
                        _status.Text = "显示本地缓存（" + at.ToString("MM-dd HH:mm") + " 更新）；点「刷新数据」才会联网更新。";
                    }
                    else
                    {
                        StartFetch();
                    }
                }
            };
            Resize += delegate { LayoutUi(); };
            string lookupTest = Environment.GetEnvironmentVariable("WOTBM_ACCOUNT_LOOKUP");
            if (selfAccount && !string.IsNullOrEmpty(lookupTest))
            {
                System.Windows.Forms.Timer lt = new System.Windows.Forms.Timer();
                lt.Interval = 1200;
                lt.Tick += delegate
                {
                    lt.Stop(); lt.Dispose();
                    _searchBox.Text = lookupTest;
                    StartAccountLookup();
                };
                lt.Start();
            }
            ResumeLayout(false);
        }

        private static Label MakeCardLabel(float size, FontStyle style, Color color)
        {
            Label l = new Label();
            l.AutoSize = false;
            l.Font = Theme.Cached(size, style);
            l.ForeColor = color;
            return l;
        }

        private void LayoutUi()
        {
            int pad = Theme.S(18);
            int W = ClientSize.Width;
            int H = ClientSize.Height;
            _name.Bounds = new Rectangle(pad, Theme.S(14), Math.Max(Theme.S(300), W - pad * 2 - Theme.S(390)), Theme.S(34));
            _sub.Bounds = new Rectangle(pad + Theme.S(2), Theme.S(50), W - pad * 2, Theme.S(22));
            _status.Bounds = new Rectangle(pad + Theme.S(2), Theme.S(74), W - pad * 2, Theme.S(20));
            if (_btnSearch != null)
            {
                _btnSearch.Bounds = new Rectangle(W - pad - Theme.S(72), Theme.S(12), Theme.S(72), Theme.S(32));
                _searchBox.Bounds = new Rectangle(_btnSearch.Left - Theme.S(8) - Theme.S(236), Theme.S(12), Theme.S(236), Theme.S(32));
            }
            int gap = Theme.S(8);
            int cardW = Math.Max(Theme.S(110), (W - pad * 2 - gap * 5) / 6);
            int cardY = Theme.S(100);
            int cardH = Theme.S(70);
            for (int i = 0; i < 6 && i < _cards.Length; i++)
                _cards[i].Bounds = new Rectangle(pad + i * (cardW + gap), cardY, cardW, cardH);
            int row2Y = cardY + cardH + Theme.S(8);
            for (int i = 6; i < _cards.Length; i++)
                _cards[i].Bounds = new Rectangle(pad + (i - 6) * (cardW + gap), row2Y, cardW, cardH);

            int secondY = row2Y + cardH + Theme.S(12);

            int secondH = Theme.S(96);
            int thirdW = (W - pad * 2 - Theme.S(24)) / 3;
            _achCard.Bounds = new Rectangle(pad, secondY, thirdW, secondH);
            _markCard.Bounds = new Rectangle(pad + thirdW + Theme.S(12), secondY, thirdW, secondH);
            if (_oujCard != null) _oujCard.Bounds = new Rectangle(pad + (thirdW + Theme.S(12)) * 2, secondY, thirdW, secondH);
            _achLine1.Bounds = new Rectangle(Theme.S(14), Theme.S(10), thirdW - Theme.S(28), Theme.S(22));
            _achLine2.Bounds = new Rectangle(Theme.S(14), Theme.S(36), thirdW - Theme.S(28), Theme.S(22));
            _achLine3.Bounds = new Rectangle(Theme.S(14), Theme.S(60), thirdW - Theme.S(28), Theme.S(22));
            _markLine1.Bounds = new Rectangle(Theme.S(14), Theme.S(10), thirdW - Theme.S(28), Theme.S(22));
            _markLine2.Bounds = new Rectangle(Theme.S(14), Theme.S(36), thirdW - Theme.S(28), Theme.S(22));
            _markLine3.Bounds = new Rectangle(Theme.S(14), Theme.S(60), thirdW - Theme.S(28), Theme.S(22));
            _oujLine1.Bounds = new Rectangle(Theme.S(14), Theme.S(10), thirdW - Theme.S(28), Theme.S(22));
            _oujLine2.Bounds = new Rectangle(Theme.S(14), Theme.S(36), thirdW - Theme.S(28), Theme.S(22));
            _oujLine3.Bounds = new Rectangle(Theme.S(14), Theme.S(60), thirdW - Theme.S(28), Theme.S(22));

            int tankY = secondY + secondH + Theme.S(12);
            int tankH = Math.Max(Theme.S(160), H - tankY - Theme.S(62));
            _tankCard.Bounds = new Rectangle(pad, tankY, W - pad * 2, tankH);
            int fbh = Theme.S(26);
            int fby = Theme.S(8);
            _tankTitle.Bounds = new Rectangle(Theme.S(14), Theme.S(10), Theme.S(170), Theme.S(22));
            _countryCombo.Bounds = new Rectangle(Theme.S(190), Theme.S(8), Theme.S(132), Theme.S(26));
            _tierCombo.Bounds = new Rectangle(Theme.S(330), Theme.S(8), Theme.S(102), Theme.S(26));
            int fbx = _tankCard.Width - Theme.S(14);
            _btnFilter1.Bounds = new Rectangle(fbx - Theme.S(64), fby, Theme.S(64), fbh); fbx -= Theme.S(70);
            _btnFilter2.Bounds = new Rectangle(fbx - Theme.S(64), fby, Theme.S(64), fbh); fbx -= Theme.S(70);
            _btnFilter3.Bounds = new Rectangle(fbx - Theme.S(64), fby, Theme.S(64), fbh); fbx -= Theme.S(70);
            _btnFilterAll.Bounds = new Rectangle(fbx - Theme.S(64), fby, Theme.S(64), fbh);
            _tankList.Bounds = new Rectangle(Theme.S(8), Theme.S(40), _tankCard.Width - Theme.S(16), _tankCard.Height - Theme.S(48));

            int by = H - Theme.S(46);
            _btnClose.Bounds = new Rectangle(W - pad - Theme.S(96), by, Theme.S(96), Theme.S(32));
            _btnRefresh.Bounds = new Rectangle(_btnClose.Left - Theme.S(10) - Theme.S(104), by, Theme.S(104), Theme.S(32));
            _btnHistory.Bounds = new Rectangle(_btnRefresh.Left - Theme.S(10) - Theme.S(104), by, Theme.S(104), Theme.S(32));
        }

        private void StartFetch()
        {
            if (_loading || string.IsNullOrEmpty(_accountId)) return;
            _loading = true;
            _btnRefresh.Enabled = false;
            _status.Text = "正在从 wotgame.cn 查询个人战绩、成就与坦克数据…";
            _status.ForeColor = Theme.TextMuted;
            Program.RunLog("myaccount fetch start id=" + _accountId);
            Thread th = new Thread(delegate()
            {
                AccountSnapshot snap = Fetch(_accountId);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _loading = false;
                        _btnRefresh.Enabled = true;
                        if (IsDisposed) return;
                        if (!snap.Ok)
                        {
                            _status.Text = "查询失败：" + snap.Error + "（可点「刷新数据」重试）";
                            _status.ForeColor = Theme.DangerText;
                            Program.RunLog("myaccount fetch fail: " + snap.Error);
                            return;
                        }
                        ApplySnapshot(snap);
                        SaveCache(snap);
                    });
                }
                catch
                {
                    _loading = false;
                }
            });
            th.IsBackground = true;
            th.Start();
        }

        private void ApplySnapshot(AccountSnapshot snap)
        {
            _cards[0].Value = snap.Wtr > 0 ? snap.Wtr.ToString("N0") : "—";
            _cards[1].Value = snap.Battles.ToString("N0");
            _cards[2].Value = snap.WinRate > 0 ? snap.WinRate.ToString("0.00") + "%" : "—";
            _cards[3].Value = snap.AvgDamage.ToString("N0");
            _cards[4].Value = snap.MaxDamage.ToString("N0");
            _cards[5].Value = snap.Frags.ToString("N0");
            _cards[6].Value = snap.MaxFrags.ToString("N0");
            _cards[7].Value = snap.AvgAssist.ToString("N0");
            _cards[8].Value = snap.AvgBlocked.ToString("N0");
            _cards[9].Value = snap.MaxAssist.ToString("N0");
            _cards[10].Value = snap.MaxBlocked.ToString("N0");

            _achLine2.Text = "独特成就 " + snap.UniqueAchievements.ToString("N0") + " / 总计 " + snap.TotalAchievements.ToString("N0");
            _achLine3.Text = "战斗精通 " + snap.MasteryOwned.ToString("N0") + " / " + snap.VehiclesCount.ToString("N0") + " 辆   ·   点击查看全部勋章 →";

            _uniqueAch = snap.UniqueAchievements; _totalAch = snap.TotalAchievements; _masteryOwned = snap.MasteryOwned; _vehiclesCount = snap.VehiclesCount;
            _markLine2.Text = "三环 " + snap.Marks3 + " 辆   二环 " + snap.Marks2 + " 辆   一环 " + snap.Marks1 + " 辆";
            _markLine3.Text = "无环 " + snap.Marks0 + " 辆   ·   共 " + snap.Tanks.Count + " 辆";

            if (snap.OujOk)
            {
                _oujLine2.Text = "战力 " + snap.OujPower.ToString("N0") + "   ·   胜率 " + (snap.OujWinRate > 0 ? snap.OujWinRate.ToString("0.0") + "%" : "—");
            int oujLosses = Math.Max(0, snap.OujTotal - snap.OujWins);
            _oujLine3.Text = "场次 " + snap.OujTotal.ToString("N0") + "（胜 " + snap.OujWins.ToString("N0") + " / 败 " + oujLosses.ToString("N0") + "）" + (string.IsNullOrEmpty(snap.OujUpdate) ? "" : "   ·   " + snap.OujUpdate);
            }
            else
            {
                if (!string.IsNullOrEmpty(snap.OujCachedPower))
                {
                    _oujLine2.Text = "战力 " + snap.OujCachedPower + "（本地缓存）";
                    _oujLine3.Text = "刷新失败：" + snap.OujError;
                }
                else
                {
                    _oujLine2.Text = "偶游数据获取失败";
                    _oujLine3.Text = snap.OujError;
                }
            }
            _allTanks.Clear();
            _allTanks.AddRange(snap.Tanks);
            _tankCountText = "共 " + snap.Tanks.Count + " 辆坦克";
            ApplyTankFilter();
            _status.Text = snap.CachedTicks > 0 ? "显示本地缓存数据（点「刷新数据」才会联网更新）" : ("查询完成：官方战绩 + 成就 + " + snap.Tanks.Count + " 辆坦克数据（点击「刷新数据」可重新查询）");
            _status.ForeColor = Theme.TextMuted;
            Program.RunLog("myaccount fetch done tanks=" + snap.Tanks.Count);
        }

        private FlatButton MakeFilterButton(string text, int filter)
        {
            FlatButton b = new FlatButton();
            b.Text = text;
            b.Font = Theme.Cached(8.5f);
            b.ShowBorder = true;
            b.Click += delegate
            {
                _markFilter = filter;
                UpdateFilterButtons();
                ApplyTankFilter();
            };
            return b;
        }

        private void UpdateFilterButtons()
        {
            if (_btnFilterAll == null) return;
            _btnFilterAll.Primary = _markFilter == 0;
            _btnFilter3.Primary = _markFilter == 3;
            _btnFilter2.Primary = _markFilter == 2;
            _btnFilter1.Primary = _markFilter == 1;
            _btnFilterAll.Invalidate(); _btnFilter3.Invalidate(); _btnFilter2.Invalidate(); _btnFilter1.Invalidate();
        }

        private void ApplyTankFilter()
        {
            if (_tankList == null) return;
            string country = _countryCombo != null && _countryCombo.SelectedItem != null ? Convert.ToString(_countryCombo.SelectedItem) : "全部国家";
            string tierText = _tierCombo != null && _tierCombo.SelectedItem != null ? Convert.ToString(_tierCombo.SelectedItem) : "全部等级";
            int tierFilter = 0;
            if (tierText.StartsWith("Lv."))
            {
                int v; if (int.TryParse(tierText.Substring(3), out v)) tierFilter = v;
            }
            List<object> rows = new List<object>();
            int n = 0;
            for (int i = 0; i < _allTanks.Count; i++)
            {
                AccountTankRow t = _allTanks[i];
                if (_markFilter > 0 && t.Marks != _markFilter) continue;
                if (tierFilter > 0 && t.Tier != tierFilter) continue;
                if (country != "全部国家")
                {
                    string rn = AccountTankList.NationName(t.Nation);
                    if (country == "其他")
                    {
                        if (NationOrder(t.Nation) != 99) continue;
                    }
                    else if (rn != country) continue;
                }
                rows.Add(t); n++;
            }
            _tankList.EmptyText = (_markFilter > 0 || country != "全部国家" || tierFilter > 0) ? "没有符合条件的坦克" : "没有坦克战绩数据";
            _tankList.SetRows(rows);
            if (_tankTitle != null)
            {
                List<string> labels = new List<string>();
                if (country != "全部国家") labels.Add(country);
                if (tierFilter > 0) labels.Add("Lv." + tierFilter);
                if (_markFilter > 0) labels.Add(_markFilter + "环");
                string prefix = labels.Count > 0 ? (string.Join(" · ", labels.ToArray()) + " · ") : "";
                _tankTitle.Text = "坦克战绩（" + prefix + n + " 辆）";
            }
        }

        private FilterDropdown MakeFilterCombo(bool country)
        {
            FilterDropdown cb = new FilterDropdown();
            if (country)
            {
                cb.Items = new string[] { "全部国家", "中国", "苏联", "德国", "美国", "法国", "英国", "日本", "捷克", "波兰", "瑞典", "意大利", "其他" };
            }
            else
            {
                string[] tiers = new string[12];
                tiers[0] = "全部等级";
                for (int lv = 11; lv >= 1; lv--) tiers[12 - lv] = "Lv." + lv;
                cb.Items = tiers;
            }
            cb.SelectedIndex = 0;
            cb.SelectedIndexChanged += delegate { ApplyTankFilter(); };
            return cb;
        }


        private static int NationOrder(string nation)
        {
            switch (nation)
            {
                case "china": return 1;
                case "ussr": return 2;
                case "germany": return 3;
                case "usa": return 4;
                case "france": return 5;
                case "uk": return 6;
                case "japan": return 7;
                case "czech": return 8;
                case "poland": return 9;
                case "sweden": return 10;
                case "italy": return 11;
                default: return 99;
            }
        }

        private static int CompareTank(AccountTankRow a, AccountTankRow c)
        {
            int na = NationOrder(a.Nation);
            int nc = NationOrder(c.Nation);
            if (na != nc) return na - nc;
            if (a.Marks != c.Marks) return c.Marks - a.Marks;
            if (a.Tier != c.Tier) return c.Tier - a.Tier;
            if (a.Battles != c.Battles) return c.Battles - a.Battles;
            return string.Compare(a.Name, c.Name, StringComparison.OrdinalIgnoreCase);
        }

        private void OpenAchievements()
        {
            if (string.IsNullOrEmpty(_accountId)) return;
            using (AchievementsForm dlg = new AchievementsForm(_accountId, _uniqueAch, _totalAch, _masteryOwned, _vehiclesCount))
            {
                dlg.ShowDialog(this);
            }
        }


        private string CachePath()
        {
            return Path.Combine(Program.DataDir(), "my_account_cache.txt");
        }

        private void SaveCache(AccountSnapshot s)
        {
            try
            {
                if (s == null || string.IsNullOrEmpty(_accountId)) return;
                List<string> keep = new List<string>();
                string p = CachePath();
                if (File.Exists(p))
                {
                    foreach (string line in File.ReadAllLines(p, Encoding.UTF8))
                    {
                        string[] parts = line.Split('|');
                        if (parts.Length > 1 && parts[0] == "acc" && parts[1] == _accountId) continue;
                        keep.Add(line);
                    }
                }
                StringBuilder sb = new StringBuilder();
                sb.Append("acc3|").Append(_accountId).Append("|").Append(DateTime.UtcNow.Ticks);
                sb.Append("|").Append(s.Wtr).Append("|").Append(s.Battles).Append("|").Append(s.WinRate.ToString("R", CultureInfo.InvariantCulture));
                sb.Append("|").Append(s.AvgDamage).Append("|").Append(s.MaxDamage).Append("|").Append(s.Frags).Append("|").Append(s.MaxFrags);
                sb.Append("|").Append(s.AvgAssist).Append("|").Append(s.AvgBlocked).Append("|").Append(s.MaxAssist).Append("|").Append(s.MaxBlocked);
                sb.Append("|").Append(s.AvgXp).Append("|").Append(s.MaxXp);
                sb.Append("|").Append(s.UniqueAchievements).Append("|").Append(s.TotalAchievements).Append("|").Append(s.MasteryOwned).Append("|").Append(s.VehiclesCount);
                sb.Append("|").Append(s.Marks3).Append("|").Append(s.Marks2).Append("|").Append(s.Marks1).Append("|").Append(s.Marks0);
                sb.Append("|").Append(s.OujOk ? 1 : 0).Append("|").Append(s.OujPower).Append("|").Append(s.OujWinRate.ToString("R", CultureInfo.InvariantCulture));
                sb.Append("|").Append(s.OujTotal).Append("|").Append(s.OujWins).Append("|").Append(s.OujDamage).Append("|").Append(s.OujFrags.ToString("R", CultureInfo.InvariantCulture));
                sb.Append("|").Append(Clean(s.OujUpdate)).Append("|").Append(Clean(s.OujError)).Append("|").Append(Clean(s.OujCachedPower));
                keep.Add(sb.ToString());
                foreach (AccountTankRow t in s.Tanks)
                {
                    keep.Add("T|" + Clean(t.Name) + "|" + Clean(t.TechName) + "|" + t.Tier + "|" + Clean(t.Type) + "|" + t.Battles + "|"
                        + t.WinRate.ToString("R", CultureInfo.InvariantCulture) + "|" + t.AvgDamage + "|" + t.Marks + "|" + t.Mastery + "|" + Clean(t.Nation));
                }
                File.WriteAllLines(CachePath(), keep.ToArray(), new UTF8Encoding(false));
                Program.RunLog("myaccount cache saved id=" + _accountId + " tanks=" + s.Tanks.Count);
            }
            catch (Exception ex) { Program.RunLog("myaccount cache save error: " + ex.Message); }
        }

        private AccountSnapshot LoadCache(string accountId)
        {
            try
            {
                string p = CachePath();
                if (!File.Exists(p)) return null;
                string[] lines = File.ReadAllLines(p, Encoding.UTF8);
                AccountSnapshot s = null;
                for (int i = 0; i < lines.Length; i++)
                {
                    string[] parts = lines[i].Split('|');
                    if (s == null)
                    {
                        if (parts.Length < 34 || parts[0] != "acc3" || parts[1] != accountId) continue;
                        s = new AccountSnapshot();
                        s.Ok = true;
                        s.CachedTicks = ParseLong(parts[2]);
                        s.Wtr = ParseInt(parts[3]); s.Battles = ParseInt(parts[4]); s.WinRate = ParseDouble(parts[5]);
                        s.AvgDamage = ParseInt(parts[6]); s.MaxDamage = ParseInt(parts[7]); s.Frags = ParseInt(parts[8]); s.MaxFrags = ParseInt(parts[9]);
                        s.AvgAssist = ParseInt(parts[10]); s.AvgBlocked = ParseInt(parts[11]); s.MaxAssist = ParseInt(parts[12]); s.MaxBlocked = ParseInt(parts[13]);
                        s.AvgXp = ParseInt(parts[14]); s.MaxXp = ParseInt(parts[15]);
                        s.UniqueAchievements = ParseInt(parts[16]); s.TotalAchievements = ParseInt(parts[17]);
                        s.MasteryOwned = ParseInt(parts[18]); s.VehiclesCount = ParseInt(parts[19]);
                        s.Marks3 = ParseInt(parts[20]); s.Marks2 = ParseInt(parts[21]); s.Marks1 = ParseInt(parts[22]); s.Marks0 = ParseInt(parts[23]);
                        s.OujOk = parts[24] == "1"; s.OujPower = ParseInt(parts[25]); s.OujWinRate = ParseDouble(parts[26]);
                        s.OujTotal = ParseInt(parts[27]); s.OujWins = ParseInt(parts[28]); s.OujDamage = ParseInt(parts[29]);
                        s.OujFrags = ParseDouble(parts[30]); s.OujUpdate = parts[31]; s.OujError = parts[32]; s.OujCachedPower = parts[33];
                    }
                    else if (parts.Length >= 10 && parts[0] == "T")
                    {
                        AccountTankRow t = new AccountTankRow();
                        t.Name = parts[1]; t.TechName = parts[2]; t.Tier = ParseInt(parts[3]); t.Type = parts[4];
                        t.Battles = ParseInt(parts[5]); t.WinRate = ParseDouble(parts[6]); t.AvgDamage = ParseInt(parts[7]);
                        t.Marks = ParseInt(parts[8]); t.Mastery = ParseInt(parts[9]); t.Nation = parts.Length > 10 ? parts[10] : "";
                        s.Tanks.Add(t);
                    }
                    else if (parts.Length > 1 && parts[0].StartsWith("acc")) break;
                }
                return s;
            }
            catch (Exception ex) { Program.RunLog("myaccount cache load error: " + ex.Message); return null; }
        }

        private static string Clean(string s)
        {
            if (s == null) return "";
            return s.Replace("|", "/").Replace("\\r", " ").Replace("\\n", " ");
        }

        private static int ParseInt(string s) { int v; int.TryParse(s, out v); return v; }
        private static long ParseLong(string s) { long v; long.TryParse(s, out v); return v; }
        private static double ParseDouble(string s) { double v; double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v); return v; }


        private void StartAccountLookup()
        {
            if (_lookupRunning) return;
            string q = (_searchBox.Text == null ? "" : _searchBox.Text.Trim());
            if (q.Length == 0) return;
            _lookupRunning = true;
            _status.Text = "正在查找玩家…";
            _status.ForeColor = Theme.TextMuted;
            Program.RunLog("account lookup q=" + q);
            Thread th = new Thread(delegate()
            {
                string id = null;
                string name = "";
                string error = null;
                try
                {
                    string digits = ExtractAccountId(q);
                    if (digits != null)
                    {
                        id = digits;
                    }
                    else
                    {
                        AccountSearchResult found = OfficialAccountSearch.Find(q);
                        if (found != null)
                        {
                            id = found.Id;
                            name = found.Name;
                        }
                    }
                }
                catch (Exception ex) { error = ex.Message; }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _lookupRunning = false;
                        if (IsDisposed) return;
                        if (string.IsNullOrEmpty(id))
                        {
                            _status.Text = error == null ? ("没有找到玩家：" + q) : ("查找失败：" + error);
                            _status.ForeColor = Theme.DangerText;
                            return;
                        }
                        Program.RunLog("account lookup open id=" + id + " name=" + (name ?? ""));
                        _status.Text = "正在打开玩家资料：" + (string.IsNullOrEmpty(name) ? id : name);
                        using (MyAccountForm dlg = new MyAccountForm(name, id, "", 0, 0, false))
                        {
                            dlg.ShowDialog(this);
                        }
                        _searchBox.Text = "";
                    });
                }
                catch { _lookupRunning = false; }
            });
            th.IsBackground = true;
            th.Start();
        }

        private static string ExtractAccountId(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string t = text.Trim();
            bool allDigits = t.Length >= 6;
            for (int i = 0; i < t.Length; i++)
            {
                if (!char.IsDigit(t[i])) { allDigits = false; break; }
            }
            if (allDigits) return t;
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(t, @"accounts/(\d{5,})");
            if (m.Success) return m.Groups[1].Value;
            return null;
        }
        // ---------------------------------------------------------------- fetch

        private static string HttpGet(string url)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36";
            req.Headers.Add("Accept-Language", "zh-CN,zh;q=0.9");
            req.Headers.Add("X-Requested-With", "XMLHttpRequest");
            req.Referer = "https://wotgame.cn/zh-cn/community/accounts/";
            req.Timeout = 20000;
            req.ReadWriteTimeout = 20000;
            req.Proxy = null;
            using (WebResponse resp = req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                return sr.ReadToEnd();
            }
        }

        private static string HttpPostJson(string url, string body)
        {
            byte[] data = Encoding.UTF8.GetBytes(body);
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "POST";
            req.ContentType = "application/json; charset=utf-8";
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36";
            req.Headers.Add("Accept-Language", "zh-CN,zh;q=0.9");
            req.Headers.Add("X-Requested-With", "XMLHttpRequest");
            req.Referer = "https://wotgame.cn/zh-cn/community/accounts/";
            req.Timeout = 25000;
            req.ReadWriteTimeout = 25000;
            req.Proxy = null;
            req.ContentLength = data.Length;
            using (Stream s = req.GetRequestStream()) s.Write(data, 0, data.Length);
            using (WebResponse resp = req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                return sr.ReadToEnd();
            }
        }

        private AccountSnapshot Fetch(string accountId)
        {
            AccountSnapshot snap = new AccountSnapshot();
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 8 * 1024 * 1024;

                string summaryJson = HttpGet("https://wotgame.cn/wotup/profile/summary/?spa_id="
                    + Uri.EscapeDataString(accountId) + "&battle_type=random");
                Dictionary<string, object> root = ser.DeserializeObject(summaryJson) as Dictionary<string, object>;
                Dictionary<string, object> data = root != null && root.ContainsKey("data") ? root["data"] as Dictionary<string, object> : null;
                if (data == null) throw new Exception("官方战绩返回数据为空");
                snap.Wtr = GetInt(data, "wtr");
                snap.Battles = GetInt(data, "battles_count");
                snap.WinRate = GetDouble(data, "wins_ratio");
                snap.AvgDamage = GetInt(data, "damage_per_battle_average");
                snap.MaxDamage = GetInt(data, "damage_max");
                snap.Frags = GetInt(data, "frags_count");
                snap.MaxFrags = GetInt(data, "frags_max");
                snap.AvgAssist = GetInt(data, "battle_avg_assisted");
                snap.AvgBlocked = GetInt(data, "battle_avg_blocked");
                snap.MaxAssist = GetInt(data, "assisted_max");
                snap.MaxBlocked = GetInt(data, "blocked_max");
                snap.AvgXp = GetInt(data, "xp_per_battle_average");
                snap.MaxXp = GetInt(data, "xp_max");

                try
                {
                    string achJson = HttpGet("https://wotgame.cn/wotup/profile/achievements/short/?language=zh-cn&spa_id="
                        + Uri.EscapeDataString(accountId));
                    Dictionary<string, object> ar = ser.DeserializeObject(achJson) as Dictionary<string, object>;
                    Dictionary<string, object> ad = ar != null && ar.ContainsKey("data") ? ar["data"] as Dictionary<string, object> : null;
                    if (ad != null)
                    {
                        snap.UniqueAchievements = GetInt(ad, "unique_achievements_count");
                        snap.TotalAchievements = GetInt(ad, "total_achievements_count");
                        Dictionary<string, object> mastery = ad.ContainsKey("mastery") ? ad["mastery"] as Dictionary<string, object> : null;
                        if (mastery != null)
                        {
                            snap.VehiclesCount = GetInt(mastery, "vehicles_count");
                            snap.MasteryOwned = GetInt(mastery, "mastery_count");
                        }
                    }
                }
                catch { }

                string body = "{\"battle_type\":\"random\",\"only_in_garage\":false,\"spa_id\":" + accountId
                    + ",\"premium\":[0,1],\"collector_vehicle\":[0,1],\"nation\":[],\"role\":[],\"type\":[],\"tier\":[],\"language\":\"zh-cn\"}";
                string vehJson = HttpPostJson("https://wotgame.cn/wotup/profile/vehicles/list/", body);
                Dictionary<string, object> vr = ser.DeserializeObject(vehJson) as Dictionary<string, object>;
                Dictionary<string, object> vd = vr != null && vr.ContainsKey("data") ? vr["data"] as Dictionary<string, object> : null;
                object[] rows = vd != null && vd.ContainsKey("data") ? vd["data"] as object[] : null;
                object[] paramNames = vd != null && vd.ContainsKey("parameters") ? vd["parameters"] as object[] : null;
                Dictionary<string, int> col = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                if (paramNames != null)
                {
                    for (int pi = 0; pi < paramNames.Length; pi++)
                    {
                        string pn = paramNames[pi] == null ? "" : Convert.ToString(paramNames[pi]);
                        if (pn.Length > 0) col[pn] = pi;
                    }
                }
                if (rows != null)
                {
                    for (int i = 0; i < rows.Length; i++)
                    {
                        object[] row = rows[i] as object[];
                        if (row == null || row.Length < 10) continue;
                        AccountTankRow t = new AccountTankRow();
                        t.TechName = ColStr(row, col, "tech_name", 1);
                        t.Name = ColStr(row, col, "name", 7);
                        t.Tier = ColInt(row, col, "tier", 8);
                        t.Type = ColStr(row, col, "type", 5);
                        t.Nation = ColStr(row, col, "nation", 4);
                        t.Battles = ColInt(row, col, "battles_count", 15);
                        t.WinRate = ColDouble(row, col, "wins_ratio", 25);
                        t.AvgDamage = ColInt(row, col, "damage_per_battle_average", 20);
                        t.Marks = ColInt(row, col, "marksOnGun", 18);
                        t.Mastery = ColInt(row, col, "markOfMastery", 21);
                        if (t.Battles <= 0) continue;
                        if (t.Marks >= 3) snap.Marks3++;
                        else if (t.Marks == 2) snap.Marks2++;
                        else if (t.Marks == 1) snap.Marks1++;
                        else snap.Marks0++;
                        snap.Tanks.Add(t);
                    }
                    snap.Tanks.Sort(CompareTank);
                }
                try
                {
                    OujStats os = OujPowerService.FetchNow(_nick, accountId);
                    if (os != null && os.Any)
                    {
                        snap.OujOk = true;
                        snap.OujPower = os.Power;
                        snap.OujWinRate = os.WinRate;
                        snap.OujTotal = os.Total;
                        snap.OujWins = os.Wins;
                        snap.OujDamage = os.Damage;
                        snap.OujFrags = os.Frags;
                        snap.OujUpdate = os.UpdateTime;
                    }
                    else
                    {
                        snap.OujOk = false;
                        snap.OujError = "页面返回内容无法解析（偶游可能限制了访问）";
                        string cpw = OujPowerService.Display(_nick);
                        if (!string.IsNullOrEmpty(cpw) && cpw != "—" && cpw != "…") snap.OujCachedPower = cpw;
                    }
                }
                catch (Exception oex)
                {
                    snap.OujOk = false;
                    snap.OujError = "偶游查询失败：" + oex.Message;
                }
                snap.Ok = true;
                return snap;
            }
            catch (Exception ex)
            {
                snap.Ok = false;
                snap.Error = ex.Message;
                return snap;
            }
        }

        private static int GetInt(Dictionary<string, object> d, string key)
        {
            object o;
            if (d == null || !d.TryGetValue(key, out o) || o == null) return 0;
            try { return Convert.ToInt32(o); } catch { return 0; }
        }

        private static string GetStr(Dictionary<string, object> d, string key)
        {
            object o;
            if (d == null || !d.TryGetValue(key, out o) || o == null) return "";
            return Convert.ToString(o);
        }

        private static double GetDouble(Dictionary<string, object> d, string key)
        {
            object o;
            if (d == null || !d.TryGetValue(key, out o) || o == null) return 0;
            try { return Convert.ToDouble(o); } catch { return 0; }
        }

        private static int ColIndex(Dictionary<string, int> col, string name, int fallback)
        {
            int idx;
            if (col != null && col.TryGetValue(name, out idx)) return idx;
            return fallback;
        }

        private static string ColStr(object[] row, Dictionary<string, int> col, string name, int fallback)
        {
            return Str(row, ColIndex(col, name, fallback));
        }

        private static int ColInt(object[] row, Dictionary<string, int> col, string name, int fallback)
        {
            return Num(row, ColIndex(col, name, fallback));
        }

        private static double ColDouble(object[] row, Dictionary<string, int> col, string name, int fallback)
        {
            return Dbl(row, ColIndex(col, name, fallback));
        }


        private static string Str(object[] row, int i)
        {
            if (row == null || i < 0 || i >= row.Length || row[i] == null) return "";
            return Convert.ToString(row[i]);
        }

        private static int Num(object[] row, int i)
        {
            if (row == null || i < 0 || i >= row.Length || row[i] == null) return 0;
            try { return Convert.ToInt32(row[i]); } catch { return 0; }
        }

        private static double Dbl(object[] row, int i)
        {
            if (row == null || i < 0 || i >= row.Length || row[i] == null) return 0;
            try { return Convert.ToDouble(row[i]); } catch { return 0; }
        }
    }
}

























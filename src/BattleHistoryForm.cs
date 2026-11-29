using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace WotBanMonitor
{
    /// <summary>顶部汇总行。</summary>
    public sealed class BattleStatsBar : Control
    {
        public string[] Captions = new string[0];
        public string[] Values = new string[0];
        public Color ValueColor = Theme.TextPrimary;

        public BattleStatsBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
            Height = Theme.S(70);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            int n = Math.Max(Captions.Length, Values.Length);
            if (n == 0) return;
            int w = Width / n;
            Font cf = Theme.Cached(8.5f);
            Font vf = Theme.Cached(12f, FontStyle.Bold);
            for (int i = 0; i < n; i++)
            {
                int x = i * w;
                Rectangle cr = new Rectangle(x + Theme.S(6), Theme.S(8), w - Theme.S(12), Theme.S(20));
                Rectangle vr = new Rectangle(x + Theme.S(6), Theme.S(28), w - Theme.S(12), Theme.S(30));
                string cap = i < Captions.Length ? Captions[i] : "";
                string val = i < Values.Length ? Values[i] : "—";
                Theme.DrawText(g, cap, cf, Theme.TextMuted, cr, Theme.LeftFlags);
                Theme.DrawText(g, val, vf, i == 0 ? Theme.Accent : ValueColor, vr, Theme.LeftFlags);
                if (i > 0)
                {
                    using (Pen p = new Pen(Theme.CardBorder, 1))
                        g.DrawLine(p, x, Theme.S(12), x, Height - Theme.S(12));
                }
            }
        }
    }

    public sealed class TankHistoryRow
    {
        public string Tank = "";
        public int Battles, Wins, Losses, BoxSum, BoxCount;
        public int Damage, Kills, Xp, Blocked, Assisted, Alive, DetailCount;
        public int Wn8, Wnx;
        public bool HasWn8, HasWnx;
    }

    /// <summary>暗色「战斗记录」表。</summary>
    public sealed class BattleHistoryList : DarkScrollList
    {
        public BattleHistoryList()
        {
            RowHeight = Theme.S(30);
            HeaderHeight = Theme.S(28);
            AutoSelectFirst = false;
            EmptyText = "暂无战斗记录";
        }

        private void Cols(int width, out int timeW, out int resultW, out int tankW, out int modeW, out int boxW, out int gap)
        {
            gap = Theme.S(8);
            timeW = Theme.S(104);
            resultW = Theme.S(54);
            modeW = Theme.S(64);
            boxW = Theme.S(70);
            int avail = width - ScrollBarWidth - Theme.S(24) - timeW - resultW - modeW - boxW - gap * 5;
            if (avail < Theme.S(120)) avail = Theme.S(120);
            tankW = avail;
        }

        protected override void PaintHeader(Graphics g)
        {
            int timeW, resultW, tankW, modeW, boxW, gap;
            Cols(Width, out timeW, out resultW, out tankW, out modeW, out boxW, out gap);
            Font f = Theme.Cached(8.5f);
            int x = Theme.S(12);
            Theme.DrawText(g, "时间", f, Theme.TextMuted, new Rectangle(x, 0, timeW, HeaderHeight), Theme.LeftFlags); x += timeW + gap;
            Theme.DrawText(g, "结果", f, Theme.TextMuted, new Rectangle(x, 0, resultW, HeaderHeight), Theme.LeftFlags); x += resultW + gap;
            Theme.DrawText(g, "坦克", f, Theme.TextMuted, new Rectangle(x, 0, tankW, HeaderHeight), Theme.LeftFlags); x += tankW + gap;
            Theme.DrawText(g, "模式", f, Theme.TextMuted, new Rectangle(x, 0, modeW, HeaderHeight), Theme.LeftFlags); x += modeW + gap;
            Theme.DrawText(g, "盒子效率", f, Theme.TextMuted, new Rectangle(x, 0, boxW, HeaderHeight), Theme.LeftFlags);
        }

        protected override void PaintRow(Graphics g, Rectangle r, int index, object rowObj, bool selected, bool hover)
        {
            OujBattleSummary b = rowObj as OujBattleSummary;
            if (b == null) return;
            int timeW, resultW, tankW, modeW, boxW, gap;
            Cols(r.Width, out timeW, out resultW, out tankW, out modeW, out boxW, out gap);
            int x = Theme.S(12);
            Theme.DrawText(g, b.Time.ToString("MM-dd HH:mm"), Theme.Cached(8.5f), Theme.TextMuted, new Rectangle(x, r.Y, timeW, r.Height), Theme.LeftFlags); x += timeW + gap;
            Color rc = b.Win == 1 ? Theme.Friendly : (b.Win == 0 ? Theme.DangerText : Theme.TextMuted);
            Theme.DrawText(g, b.Result, Theme.Cached(8.5f), rc, new Rectangle(x, r.Y, resultW, r.Height), Theme.LeftFlags); x += resultW + gap;
            Theme.DrawText(g, b.Tank, Theme.Cached(8.5f), Theme.TextPrimary, new Rectangle(x, r.Y, tankW, r.Height), Theme.LeftFlags); x += tankW + gap;
            Theme.DrawText(g, b.Mode, Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, modeW, r.Height), Theme.LeftFlags); x += modeW + gap;
            Theme.DrawText(g, b.BoxScore > 0 ? b.BoxScore.ToString() : "—", Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, boxW, r.Height), Theme.LeftFlags);
        }
    }

    /// <summary>暗色「各坦克战绩」表。</summary>
    public sealed class TankStatsList : DarkScrollList
    {
        public TankStatsList()
        {
            RowHeight = Theme.S(29);
            HeaderHeight = Theme.S(28);
            AutoSelectFirst = false;
            EmptyText = "暂无坦克战绩";
        }

        private int[] Widths()
        {
            int avail = Math.Max(Theme.S(700), Width - ScrollBarWidth - Theme.S(24));
            int tank = (int)(avail * 0.16);
            int src = (int)(avail * 0.055);
            int battles = (int)(avail * 0.055);
            int wins = (int)(avail * 0.055);
            int losses = (int)(avail * 0.055);
            int wr = (int)(avail * 0.065);
            int box = (int)(avail * 0.075);
            int camp = (int)(avail * 0.075);
            int wn8 = (int)(avail * 0.075);
            int rest = avail - tank - src - battles - wins - losses - wr - box - camp - wn8;
            int dmg = (int)(rest * 0.20);
            int kills = (int)(rest * 0.15);
            int xp = (int)(rest * 0.17);
            int blocked = (int)(rest * 0.16);
            int assist = (int)(rest * 0.16);
            int alive = rest - dmg - kills - xp - blocked - assist;
            return new int[] { tank, src, battles, wins, losses, wr, box, camp, wn8, dmg, kills, xp, blocked, assist, alive };
        }

        private static readonly string[] Headers = new string[] { "坦克", "来源", "场次", "胜利", "失败", "胜率", "本局评分", "WNX", "标准WN8", "伤害", "击毁", "经验", "抵挡", "协助", "存活" };

        protected override void PaintHeader(Graphics g)
        {
            int[] w = Widths();
            Font f = Theme.Cached(8f);
            int x = Theme.S(12);
            for (int i = 0; i < Headers.Length; i++)
            {
                Theme.DrawText(g, Headers[i], f, Theme.TextMuted, new Rectangle(x, 0, w[i], HeaderHeight), Theme.LeftFlags);
                x += w[i];
            }
        }

        protected override void PaintRow(Graphics g, Rectangle r, int index, object rowObj, bool selected, bool hover)
        {
            TankHistoryRow t = rowObj as TankHistoryRow;
            if (t == null) return;
            int[] w = Widths();
            int x = Theme.S(12);
            Theme.DrawText(g, t.Tank, Theme.Cached(8.5f), Theme.TextPrimary, new Rectangle(x, r.Y, w[0], r.Height), Theme.LeftFlags); x += w[0];
            Theme.DrawText(g, "本地", Theme.Cached(8f), Theme.TextMuted, new Rectangle(x, r.Y, w[1], r.Height), Theme.LeftFlags); x += w[1];
            Theme.DrawText(g, t.Battles.ToString(), Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, w[2], r.Height), Theme.LeftFlags); x += w[2];
            Theme.DrawText(g, t.Wins.ToString(), Theme.Cached(8.5f), Theme.Friendly, new Rectangle(x, r.Y, w[3], r.Height), Theme.LeftFlags); x += w[3];
            Theme.DrawText(g, t.Losses.ToString(), Theme.Cached(8.5f), Theme.DangerText, new Rectangle(x, r.Y, w[4], r.Height), Theme.LeftFlags); x += w[4];
            Theme.DrawText(g, t.Battles > 0 ? (t.Wins * 100.0 / t.Battles).ToString("0.0") + "%" : "—", Theme.Cached(8f),
                t.Wins * 100.0 >= t.Battles * 50 ? Theme.Friendly : Theme.DangerText, new Rectangle(x, r.Y, w[5], r.Height), Theme.LeftFlags); x += w[5];
            Theme.DrawText(g, t.BoxCount > 0 ? (t.BoxSum / t.BoxCount).ToString() : "—", Theme.Cached(8f), Theme.TextSecondary, new Rectangle(x, r.Y, w[6], r.Height), Theme.LeftFlags); x += w[6];
            Theme.DrawText(g, t.HasWnx ? t.Wnx.ToString() : "—", Theme.Cached(8f), Theme.TextSecondary, new Rectangle(x, r.Y, w[7], r.Height), Theme.LeftFlags); x += w[7];
            Theme.DrawText(g, t.HasWn8 ? t.Wn8.ToString() : "—", Theme.Cached(8f), Theme.TextSecondary, new Rectangle(x, r.Y, w[8], r.Height), Theme.LeftFlags); x += w[8];
            Theme.DrawText(g, t.DetailCount > 0 ? (t.Damage / t.DetailCount).ToString() : "—", Theme.Cached(8f), Theme.TextPrimary, new Rectangle(x, r.Y, w[9], r.Height), Theme.LeftFlags); x += w[9];
            Theme.DrawText(g, t.DetailCount > 0 ? ((double)t.Kills / t.DetailCount).ToString("0.0") : "—", Theme.Cached(8f), Theme.TextSecondary, new Rectangle(x, r.Y, w[10], r.Height), Theme.LeftFlags); x += w[10];
            Theme.DrawText(g, t.DetailCount > 0 ? (t.Xp / t.DetailCount).ToString() : "—", Theme.Cached(8f), Theme.TextSecondary, new Rectangle(x, r.Y, w[11], r.Height), Theme.LeftFlags); x += w[11];
            Theme.DrawText(g, t.DetailCount > 0 ? (t.Blocked / t.DetailCount).ToString() : "—", Theme.Cached(8f), Theme.TextSecondary, new Rectangle(x, r.Y, w[12], r.Height), Theme.LeftFlags); x += w[12];
            Theme.DrawText(g, t.DetailCount > 0 ? (t.Assisted / t.DetailCount).ToString() : "—", Theme.Cached(8f), Theme.TextSecondary, new Rectangle(x, r.Y, w[13], r.Height), Theme.LeftFlags); x += w[13];
            Theme.DrawText(g, t.DetailCount > 0 ? (t.Alive * 100.0 / t.DetailCount).ToString("0.0") + "%" : "—", Theme.Cached(8f), Theme.TextSecondary, new Rectangle(x, r.Y, w[14], r.Height), Theme.LeftFlags);
        }
    }

    /// <summary>玩家战绩明细：汇总、各坦克战绩、战斗列表、单场详情。</summary>
    public sealed class BattleHistoryForm : Form
    {
        private readonly string _nick;
        private readonly string _accountId;
        private readonly List<OujBattleSummary> _all = new List<OujBattleSummary>();
        private readonly List<OujBattleSummary> _view = new List<OujBattleSummary>();
        private readonly Dictionary<string, OujBattleDetail> _details = new Dictionary<string, OujBattleDetail>(StringComparer.Ordinal);
        private BattleHistoryList _list;
        private TankStatsList _tankList;
        private BattleStatsBar _stats;
        private Label _title;
        private Label _status;
        private SearchBox _tankFilter;
        private InfoTable _detail;
        private FlatButton _btnBattles;
        private FlatButton _btnTanks;
        private FlatButton _btnSync;
        private bool _sourceOuj;
        private bool _syncing;
        private readonly List<FlatButton> _rangeChips = new List<FlatButton>();
        private int _range;
        private int _loadGen;
        private bool _showTanks = true;
        private bool _loadingDetail;
        private bool _loadingList;

        public BattleHistoryForm(string nick)
            : this(nick, null)
        {
        }

        public BattleHistoryForm(string nick, string accountId)
        {
            _nick = nick == null ? "" : nick;
            _accountId = accountId == null ? "" : accountId;
            SuspendLayout();
            Text = "战绩明细";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.WindowBg;
            ClientSize = new Size(Theme.S(1100), Theme.S(820));
            MinimumSize = new Size(Theme.S(900), Theme.S(700));
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = Theme.Cached(9.5f);

            _title = new Label();
            _title.Text = (string.IsNullOrEmpty(_nick) ? _accountId : _nick) + " · 战绩明细";
            _title.Font = Theme.Cached(13f, FontStyle.Bold);
            _title.ForeColor = Theme.TextPrimary;
            _title.AutoSize = false;

            _stats = new BattleStatsBar();
            _stats.Captions = new string[] { "场次", "胜利", "失败", "胜率", "本局评分", "WNX", "标准WN8", "平均伤害", "平均击毁", "平均经验" };
            _stats.Values = new string[] { "—", "—", "—", "—", "—", "—", "—", "—", "—", "—" };

            _tankFilter = new SearchBox();
            _tankFilter.Placeholder = "按坦克筛选";

            _status = new Label();
            _status.AutoSize = false;
            _status.Font = Theme.Cached(8.5f);
            _status.ForeColor = Theme.TextMuted;
            _status.Text = "正在读取本机回放…";

            string[] ranges = new string[] { "全部", "今日", "昨日", "3日", "7日", "30日" };
            for (int i = 0; i < ranges.Length; i++)
            {
                FlatButton chip = new FlatButton();
                chip.Text = ranges[i];
                chip.Size = new Size(Theme.S(60), Theme.S(28));
                int idx = i;
                chip.Primary = i == 0;
                chip.Click += delegate
                {
                    _range = idx;
                    UpdateRangeButtons();
                    ApplyFilter();
                };
                _rangeChips.Add(chip);
                Controls.Add(chip);
            }

            _btnTanks = new FlatButton();
            _btnTanks.Text = "各坦克战绩";
            _btnTanks.Primary = true;
            _btnTanks.Size = new Size(Theme.S(104), Theme.S(30));
            _btnTanks.Click += delegate { SetView(true); };

            _btnBattles = new FlatButton();
            _btnBattles.Text = "战斗记录";
            _btnBattles.ShowBorder = true;
            _btnBattles.Size = new Size(Theme.S(94), Theme.S(30));
            _btnBattles.Click += delegate { SetView(false); };

            _btnSync = new FlatButton();
            _btnSync.Text = "从偶游同步";
            _btnSync.ShowBorder = true;
            _btnSync.Size = new Size(Theme.S(120), Theme.S(30));
            _btnSync.Click += delegate { SyncFromOuj(); };
            _list = new BattleHistoryList();
            _list.SelectionChanged += delegate { ShowSelectedDetail(); };

            _tankList = new TankStatsList();
            _detail = new InfoTable();

            FlatButton btnClose = new FlatButton();
            btnClose.Text = "关闭";
            btnClose.Size = new Size(Theme.S(96), Theme.S(32));
            btnClose.Click += delegate { Close(); };

            Controls.Add(_title);
            Controls.Add(_stats);
            Controls.Add(_tankFilter);
            Controls.Add(_status);
            Controls.Add(_btnSync);
            Controls.Add(_btnTanks);
            Controls.Add(_btnBattles);
            Controls.Add(_list);
            Controls.Add(_tankList);
            Controls.Add(_detail);
            Controls.Add(btnClose);

            _tankFilter.ValueChanged += delegate { ApplyFilter(); };
            Resize += delegate { LayoutUi(); };
            Shown += delegate
            {
                Native.DarkTitleBar(this);
                Program.EnableEscClose(this);
                LayoutUi();
                SetView(true);
                LoadBattlesLocal();
                if (_all.Count == 0) LoadOujCache();
            };
            ResumeLayout(false);
        }

        private void UpdateRangeButtons()
        {
            for (int i = 0; i < _rangeChips.Count; i++)
            {
                _rangeChips[i].Primary = (i == _range);
                _rangeChips[i].Invalidate();
            }
        }
        private void LayoutUi()
        {
            int pad = Theme.S(18);
            int W = ClientSize.Width;
            int H = ClientSize.Height;
            _title.Bounds = new Rectangle(pad, Theme.S(12), W - pad * 2, Theme.S(28));
            _stats.Bounds = new Rectangle(pad, Theme.S(42), W - pad * 2, Theme.S(66));
            int chipY = Theme.S(116);
            int x = pad;
            for (int i = 0; i < _rangeChips.Count; i++)
            {
                _rangeChips[i].Bounds = new Rectangle(x, chipY, Theme.S(60), Theme.S(28));
                x += Theme.S(64);
            }
            _tankFilter.Bounds = new Rectangle(x + Theme.S(8), chipY - Theme.S(2), Theme.S(180), Theme.S(32));
            _btnSync.Bounds = new Rectangle(W - pad - Theme.S(104) - Theme.S(8) - Theme.S(94) - Theme.S(8) - Theme.S(120), chipY - Theme.S(1), Theme.S(120), Theme.S(30));
            _btnTanks.Bounds = new Rectangle(W - pad - Theme.S(104) - Theme.S(8) - Theme.S(94), chipY - Theme.S(1), Theme.S(104), Theme.S(30));
            _btnBattles.Bounds = new Rectangle(W - pad - Theme.S(94), chipY - Theme.S(1), Theme.S(94), Theme.S(30));
            _status.Bounds = new Rectangle(pad, Theme.S(152), W - pad * 2, Theme.S(20));

            int listY = Theme.S(178);
            int bottom = H - Theme.S(56);
            int detailH = Theme.S(340);
            int listH = Math.Max(Theme.S(180), bottom - listY - detailH - Theme.S(8));
            _tankList.Bounds = new Rectangle(pad, listY, W - pad * 2, Math.Max(Theme.S(180), bottom - listY));
            _list.Bounds = new Rectangle(pad, listY, W - pad * 2, listH);
            _detail.Bounds = new Rectangle(pad, listY + listH + Theme.S(8), W - pad * 2, detailH - Theme.S(8));
            foreach (Control c in Controls)
            {
                FlatButton b = c as FlatButton;
                if (b != null && b.Text == "关闭")
                {
                    b.Bounds = new Rectangle(W - pad - Theme.S(96), H - Theme.S(44), Theme.S(96), Theme.S(32));
                    break;
                }
            }
        }

        private void SetView(bool tanks)
        {
            _showTanks = tanks;
            _tankList.Visible = tanks;
            _list.Visible = !tanks;
            _detail.Visible = !tanks;
            _btnTanks.Primary = tanks;
            _btnBattles.Primary = !tanks;
            _btnTanks.Invalidate();
            _btnBattles.Invalidate();
        }

        private string OujCachePath()
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WOTBanMonitor", "ouj_history_cache");
                Directory.CreateDirectory(dir);
                string key = !string.IsNullOrEmpty(_accountId) ? _accountId : _nick;
                using (MD5 md5 = MD5.Create())
                {
                    byte[] b = md5.ComputeHash(Encoding.UTF8.GetBytes(key ?? ""));
                    StringBuilder sb = new StringBuilder();
                    for (int i = 0; i < b.Length; i++) sb.Append(b[i].ToString("x2"));
                    return Path.Combine(dir, sb.ToString() + ".tsv");
                }
            }
            catch { return null; }
        }

        private void SaveOujCache()
        {
            try
            {
                string p = OujCachePath();
                if (string.IsNullOrEmpty(p)) return;
                StringBuilder sb = new StringBuilder();
                sb.Append("# ouj battle cache\r\n");
                foreach (OujBattleSummary b in _all)
                {
                    sb.Append(b.ArenaId).Append('\t')
                      .Append(b.Time.ToString("yyyy-MM-dd HH:mm:ss")).Append('\t')
                      .Append((b.Tank ?? "").Replace('\t', ' ')).Append('\t')
                      .Append((b.Mode ?? "").Replace('\t', ' ')).Append('\t')
                      .Append((b.Result ?? "").Replace('\t', ' ')).Append('\t')
                      .Append(b.Win).Append('\t')
                      .Append(b.BoxScore).Append("\r\n");
                }
                File.WriteAllText(p, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        private bool LoadOujCache()
        {
            try
            {
                string p = OujCachePath();
                if (string.IsNullOrEmpty(p) || !File.Exists(p)) return false;
                List<OujBattleSummary> rows = new List<OujBattleSummary>();
                foreach (string line in File.ReadAllLines(p, Encoding.UTF8))
                {
                    if (line.Length == 0 || line[0] == '#') continue;
                    string[] q = line.Split('\t');
                    if (q.Length < 7) continue;
                    OujBattleSummary b = new OujBattleSummary();
                    b.ArenaId = q[0];
                    DateTime t;
                    if (DateTime.TryParse(q[1], out t)) b.Time = t;
                    b.Tank = q[2];
                    b.Mode = q[3];
                    b.Result = q[4];
                    int v;
                    if (int.TryParse(q[5], out v)) b.Win = v;
                    if (int.TryParse(q[6], out v)) b.BoxScore = v;
                    rows.Add(b);
                }
                if (rows.Count == 0) return false;
                _all.Clear();
                _all.AddRange(rows);
                _details.Clear();
                _sourceOuj = true;
                _btnSync.Text = "重新同步";
                DateTime stamp = File.GetLastWriteTime(p);
                _status.Text = "显示偶游缓存：" + rows.Count + " 场 · 同步于 " + stamp.ToString("MM-dd HH:mm") + "。可点「重新同步」更新。";
                ApplyFilter();
                return true;
            }
            catch { return false; }
        }

        private void SyncFromOuj()
        {
            if (_syncing) return;
            _syncing = true;
            _btnSync.Enabled = false;
            _status.Text = "正在从偶游同步战绩，请稍候…";
            Thread th = new Thread(delegate()
            {
                string error;
                List<OujBattleSummary> data = OujBattleService.LoadRecent(_nick, 2, out error);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _syncing = false;
                        _btnSync.Enabled = true;
                        if (data == null || data.Count == 0)
                        {
                            _status.Text = "偶游同步失败：" + (string.IsNullOrEmpty(error) ? "没有取到战绩" : error) + "。可稍后重试，已有缓存不会被覆盖。";
                            return;
                        }
                        _all.Clear();
                        _all.AddRange(data);
                        _details.Clear();
                        _sourceOuj = true;
                        _btnSync.Text = "重新同步";
                        SaveOujCache();
                        ApplyFilter();
                        _status.Text = "偶游战绩已同步：" + data.Count + " 场 · 已写入本地缓存。";
                    });
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }
        private void LoadBattlesLocal()
        {
            _all.Clear();
            _details.Clear();
            List<BattleRecord> records = LocalBattleStore.Records;
            int matched = 0;
            if (records != null)
            {
                foreach (BattleRecord rec in records)
                {
                    if (rec == null || rec.Players == null) continue;
                    PlayerEntry hit = null;
                    foreach (PlayerEntry p in rec.Players)
                    {
                        if (p == null) continue;
                        if (!string.IsNullOrEmpty(_accountId) && string.Equals(p.AccountId, _accountId, StringComparison.Ordinal)) { hit = p; break; }
                        if (!string.IsNullOrEmpty(_nick) && string.Equals(p.Name, _nick, StringComparison.OrdinalIgnoreCase)) { hit = p; break; }
                    }
                    if (hit == null) continue;
                    OujBattleSummary b = new OujBattleSummary();
                    b.ArenaId = rec.Path;
                    b.Tank = string.IsNullOrEmpty(hit.Tank) ? hit.TankRaw : hit.Tank;
                    b.Mode = rec.Mode;
                    b.Result = rec.Result;
                    b.Win = rec.Result == "胜利" ? 1 : (rec.Result == "失败" ? 0 : 2);
                    b.Time = rec.Time;
                    b.BoxScore = hit.Stats == null ? 0 : hit.Stats.Power;
                    _all.Add(b);
                    OujBattleDetail d = new OujBattleDetail();
                    if (hit.Stats != null)
                    {
                        d.Damage = hit.Stats.DamageDealt;
                        d.Kills = hit.Stats.Kills;
                        d.Xp = hit.Stats.Xp;
                        d.Blocked = hit.Stats.BlockedDamage;
                        d.Assisted = hit.Stats.AssistedDamage;
                        d.DefensePoints = hit.Stats.DefensePoints;
                        d.Spotted = hit.Stats.Spotted;
                        d.Shots = hit.Stats.Shots;
                        d.Piercings = hit.Stats.Piercings;
                        d.HitsReceived = hit.Stats.HitsReceived;
                        d.PotentialDamage = hit.Stats.PotentialDamage;
                        d.Mileage = hit.Stats.Mileage;
                        d.TypeCompDescr = hit.Stats.TypeCompDescr;
                        d.Survived = hit.Stats.IsAlive;
                        d.BoxScore = hit.Stats.Power;
                        d.Ok = true;
                    }
                    _details[rec.Path] = d;
                    matched++;
                }
            }
            _all.Sort(delegate(OujBattleSummary x, OujBattleSummary y) { return y.Time.CompareTo(x.Time); });
            _status.Text = matched == 0
                ? "本机回放里没有该玩家的对局记录。"
                : ("数据来自本机回放：" + matched + " 场，不联网。");
            ApplyFilter();
        }
        private void ApplyFilter()
        {
            string tank = _tankFilter == null || _tankFilter.Text == null ? "" : _tankFilter.Text.Trim();
            DateTime today = DateTime.Now.Date;
            _view.Clear();
            foreach (OujBattleSummary b in _all)
            {
                if (tank.Length > 0 && (b.Tank ?? "").IndexOf(tank, StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (_range == 1 && b.Time.Date != today) continue;
                if (_range == 2 && b.Time.Date != today.AddDays(-1)) continue;
                if (_range == 3 && b.Time.Date < today.AddDays(-2)) continue;
                if (_range == 4 && b.Time.Date < today.AddDays(-6)) continue;
                if (_range == 5 && b.Time.Date < today.AddDays(-29)) continue;
                _view.Add(b);
            }
            _list.SetRows(_view);
            if (_list.RowCount > 0) _list.SelectedIndex = 0;
            RefreshTankTable();
            UpdateSummary();
            _loadGen++;
        }

        private void StartDetailFetch(int gen, List<OujBattleSummary> battles)
        {
            Thread th = new Thread(delegate()
            {
                int count = 0;
                foreach (OujBattleSummary b in battles)
                {
                    if (gen != _loadGen) return;
                    if (_details.ContainsKey(b.ArenaId)) continue;
                    string error;
                    OujBattleDetail d = OujBattleService.FetchDetail(_nick, b.ArenaId, out error);
                    if (!d.Ok) continue;
                    if (d.BoxScore <= 0) d.BoxScore = b.BoxScore;
                        OujBattleSummary now = _list.SelectedRow as OujBattleSummary;
                        if (now == null || now.ArenaId != b.ArenaId) { ShowSelectedDetail(); return; }
                    lock (_details) { _details[b.ArenaId] = d; }
                    count++;
                    if (count % 3 == 0)
                    {
                        try
                        {
                            BeginInvoke((MethodInvoker)delegate
                            {
                                if (gen != _loadGen) return;
                                RefreshTankTable();
                                UpdateSummary();
                            });
                        }
                        catch { return; }
                    }
                }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        if (gen != _loadGen) return;
                        RefreshTankTable();
                        UpdateSummary();
                        _status.Text = "已加载 " + _view.Count + " 场，详情已补齐。";
                    });
                }
                catch { }
            });
            th.IsBackground = true;
            th.Start();
        }

        private void RefreshTankTable()
        {
            Dictionary<string, TankHistoryRow> map = new Dictionary<string, TankHistoryRow>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, List<BattleRatingSample>> samples = new Dictionary<string, List<BattleRatingSample>>(StringComparer.OrdinalIgnoreCase);
            foreach (OujBattleSummary b in _view)
            {
                string key = b.Tank ?? "—";
                TankHistoryRow a;
                if (!map.TryGetValue(key, out a)) { a = new TankHistoryRow(); a.Tank = key; map[key] = a; }
                a.Battles++;
                if (b.Win == 1) a.Wins++;
                else if (b.Win == 0) a.Losses++;
                if (b.BoxScore > 0) { a.BoxSum += b.BoxScore; a.BoxCount++; }
                OujBattleDetail d;
                if (_details.TryGetValue(b.ArenaId, out d))
                {
                    a.DetailCount++;
                    a.Damage += d.Damage;
                    a.Kills += d.Kills;
                    a.Xp += d.Xp;
                    a.Blocked += d.Blocked;
                    a.Assisted += d.Assisted;
                    if (d.Survived) a.Alive++;
                    List<BattleRatingSample> list;
                    if (!samples.TryGetValue(key, out list)) { list = new List<BattleRatingSample>(); samples[key] = list; }
                    BattleRatingSample s = new BattleRatingSample();
                    s.TankId = d.TypeCompDescr;
                    s.TankName = b.Tank;
                    s.Damage = d.Damage;
                    s.Kills = d.Kills;
                    s.Spots = d.Spotted;
                    s.Defense = d.DefensePoints;
                    s.Assisted = d.Assisted;
                    s.Win = b.Win == 1;
                    list.Add(s);
                }
            }
            foreach (TankHistoryRow a in map.Values)
            {
                List<BattleRatingSample> list;
                if (!samples.TryGetValue(a.Tank, out list)) continue;
                RatingResult r = Wn8Calculator.Rate(list);
                a.Wn8 = r.Wn8;
                a.Wnx = r.Wnx;
                a.HasWn8 = r.HasWn8;
                a.HasWnx = r.HasWnx;
            }
            List<TankHistoryRow> rows = new List<TankHistoryRow>(map.Values);
            rows.Sort(delegate(TankHistoryRow x, TankHistoryRow y) { return y.Battles.CompareTo(x.Battles); });
            _tankList.SetRows(rows);
        }
        private void UpdateSummary()
        {
            int battles = _view.Count;
            int wins = 0, losses = 0;
            int boxSum = 0, boxCount = 0;
            int dmg = 0, kills = 0, xp = 0, details = 0;
            List<BattleRatingSample> samples = new List<BattleRatingSample>();
            foreach (OujBattleSummary b in _view)
            {
                if (b.Win == 1) wins++;
                else if (b.Win == 0) losses++;
                if (b.BoxScore > 0) { boxSum += b.BoxScore; boxCount++; }
                OujBattleDetail d;
                if (_details.TryGetValue(b.ArenaId, out d))
                {
                    details++;
                    dmg += d.Damage;
                    kills += d.Kills;
                    xp += d.Xp;
                    BattleRatingSample s = new BattleRatingSample();
                    s.TankId = d.TypeCompDescr;
                    s.TankName = b.Tank;
                    s.Damage = d.Damage;
                    s.Kills = d.Kills;
                    s.Spots = d.Spotted;
                    s.Defense = d.DefensePoints;
                    s.Assisted = d.Assisted;
                    s.Win = b.Win == 1;
                    samples.Add(s);
                }
            }
            RatingResult rr = Wn8Calculator.Rate(samples);
            _stats.Values = new string[]
            {
                battles.ToString(),
                wins.ToString(),
                losses.ToString(),
                battles > 0 ? (wins * 100.0 / battles).ToString("0.0") + "%" : "—",
                boxCount > 0 ? (boxSum / boxCount).ToString() : "—",
                Wn8Calculator.FormatWnx(rr),
                Wn8Calculator.FormatWn8(rr),
                details > 0 ? (dmg / details).ToString() : "—",
                details > 0 ? ((double)kills / details).ToString("0.0") : "—",
                details > 0 ? (xp / details).ToString() : "—"
            };
            _stats.Invalidate();
        }
        private void ShowSelectedDetail()
        {
            if (_loadingDetail) return;
            OujBattleSummary b = _list.SelectedRow as OujBattleSummary;
            if (b == null) return;
            _detail.Rows.Clear();
            _detail.Rows.Add(new string[] { "本场详情", "正在读取 " + b.Time.ToString("MM-dd HH:mm") + " · " + b.Tank + "…" });
            OujBattleDetail cached;
            if (_details.TryGetValue(b.ArenaId, out cached)) { ShowDetail(b, cached); return; }
            if (!_sourceOuj)
            {
                _detail.Rows.Clear();
                _detail.Rows.Add(new string[] { "本场详情", "本机回放没有记录这场详细结果。" });
                return;
            }
            _loadingDetail = true;
            _status.Text = "正在读取 " + b.Time.ToString("MM-dd HH:mm") + " · " + b.Tank + " 的单场详情…";
            Thread th = new Thread(delegate()
            {
                string error;
                OujBattleDetail d = OujBattleService.FetchDetail(_nick, b.ArenaId, out error);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _loadingDetail = false;
                        OujBattleSummary now = _list.SelectedRow as OujBattleSummary;
                        if (now != null && now.ArenaId != b.ArenaId) { ShowSelectedDetail(); return; }
                        if (!d.Ok)
                        {
                            _detail.Rows.Clear();
                            _detail.Rows.Add(new string[] { "本场详情", error == null ? "读取失败" : error });
                            _status.Text = "单场详情读取失败。";
                            return;
                        }
                        lock (_details) { _details[b.ArenaId] = d; }
                        ShowDetail(b, d);
                        RefreshTankTable();
                        UpdateSummary();
                    });
                }
                catch { _loadingDetail = false; }
            });
            th.IsBackground = true;
            th.Start();
        }

        private void ShowDetail(OujBattleSummary b, OujBattleDetail d)
        {
            _detail.Rows.Clear();
            _detail.Rows.Add(new string[] { "坦克", b.Tank });
            _detail.Rows.Add(new string[] { "结果", b.Result + " · " + b.Mode });
            BattleRatingSample sample = new BattleRatingSample();
            sample.TankId = d.TypeCompDescr;
            sample.TankName = b.Tank;
            sample.Damage = d.Damage;
            sample.Kills = d.Kills;
            sample.Spots = d.Spotted;
            sample.Defense = d.DefensePoints;
            sample.Assisted = d.Assisted;
            sample.Win = b.Win == 1;
            RatingResult rr = Wn8Calculator.Rate(new BattleRatingSample[] { sample });
            string line3 = (d.BoxScore > 0 ? d.BoxScore.ToString() : "—")
                + " · " + Wn8Calculator.FormatWn8(rr) + " · " + Wn8Calculator.FormatWnx(rr);
            _detail.Rows.Add(new string[] { "本局 / WN8 / WNX", line3 });
            _detail.Rows.Add(new string[] { "造成伤害", d.Damage.ToString() });
            _detail.Rows.Add(new string[] { "击毁", d.Kills.ToString() });
            _detail.Rows.Add(new string[] { "经验", d.Xp.ToString() });
            _detail.Rows.Add(new string[] { "抵挡", d.Blocked.ToString() });
            _detail.Rows.Add(new string[] { "协助", d.Assisted.ToString() });
            _detail.Rows.Add(new string[] { "点亮", d.Spotted.ToString() });
            _detail.Rows.Add(new string[] { "射击 / 击穿", d.Shots + " / " + d.Piercings });
            _detail.Rows.Add(new string[] { "被击中", d.HitsReceived.ToString() });
            _detail.Rows.Add(new string[] { "潜在伤害", d.PotentialDamage.ToString() });
            _detail.Rows.Add(new string[] { "行驶里程", d.Mileage.ToString() + " 米" });
            _detail.Rows.Add(new string[] { "存活", d.Survived ? "是" : "否" });
            _status.Text = "单场详情已加载。";
        }
    }
}















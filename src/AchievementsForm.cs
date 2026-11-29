using System;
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
    internal sealed class AchievementItem
    {
        public string Name = "";
        public string Description = "";
        public string Condition = "";
        public string HeroInfo = "";
        public string IconPath = "";
        public string IconBigPath = "";
        public int Value = -1;
    }

    internal sealed class AchievementGroup
    {
        public string Name = "";
        public int Earned;
        public int Available;
        public List<AchievementItem> Items = new List<AchievementItem>();
    }

    /// <summary>成就与勋章：官网风格图标网格，鼠标悬停显示勋章大图与详细说明。</summary>
    internal sealed class AchievementTip : Control
    {
        public AchievementItem Item;
        public Image Icon;

        public AchievementTip()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            BackColor = Color.FromArgb(28, 29, 31);
        }

        private static void DrawWrapped(Graphics g, string text, Font font, Color color, Rectangle rect)
        {
            if (string.IsNullOrEmpty(text)) return;
            TextRenderer.DrawText(g, text, font, rect, color,
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.TextBoxControl);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRounded(g, r, Theme.S(8), Color.FromArgb(28, 29, 31));
            Theme.DrawRounded(g, r, Theme.S(8), Theme.CardBorder, 1);
            if (Icon != null) g.DrawImage(Icon, new Rectangle(Theme.S(10), Theme.S(10), Theme.S(110), Theme.S(110)));
            if (Item == null) return;
            TextRenderer.DrawText(g, Item.Name, Theme.Cached(9.5f, FontStyle.Bold),
                new Rectangle(Theme.S(128), Theme.S(12), Width - Theme.S(142), Theme.S(24)), Theme.TextPrimary,
                TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, "获得次数：" + (Item.Value >= 0 ? Item.Value.ToString("N0") : "未获得"),
                Theme.Cached(8.5f, FontStyle.Bold),
                new Rectangle(Theme.S(128), Theme.S(40), Width - Theme.S(142), Theme.S(20)), Theme.Accent,
                TextFormatFlags.NoPadding);
            DrawWrapped(g, Item.Description, Theme.Cached(8.5f), Theme.TextSecondary,
                new Rectangle(Theme.S(12), Theme.S(128), Width - Theme.S(24), Theme.S(54)));
            string cond = Item.Condition == null ? "" : Item.Condition;
            if (!string.IsNullOrEmpty(Item.HeroInfo)) cond += (cond.Length > 0 ? "\n" : "") + "历史参考：" + Item.HeroInfo;
            DrawWrapped(g, cond, Theme.Cached(8f), Theme.TextMuted,
                new Rectangle(Theme.S(12), Theme.S(190), Width - Theme.S(24), Height - Theme.S(200)));
        }
    }


    internal sealed class BufferedFlowPanel : FlowLayoutPanel
    {
        public BufferedFlowPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        }
    }


    public sealed class AchievementsForm : Form
    {
        private readonly string _accountId;
        private readonly int _unique;
        private readonly int _total;
        private readonly int _masteryOwned;
        private readonly int _vehicles;

        private Label _title;
        private Label _sub;
        private Label _status;
        private BufferedFlowPanel _panel;
        private AchievementTip _tip;
        private FlatButton _btnRefresh;
        private FlatButton _btnClose;
        private bool _loading;

        private readonly Dictionary<string, Image> _icons = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        private readonly List<AchievementItem> _allItems = new List<AchievementItem>();
        private int _loadedIcons;
        private System.Windows.Forms.Timer _hideTimer;
        private Control _hoveredTile;
        private bool _tipHover;
        private string _cacheDir;
        private readonly Dictionary<AchievementItem, PictureBox> _tilePics = new Dictionary<AchievementItem, PictureBox>();
        private readonly List<KeyValuePair<AchievementItem, Image>> _pendingIcons = new List<KeyValuePair<AchievementItem, Image>>();
        private readonly object _pendingLock = new object();
        private System.Windows.Forms.Timer _iconApplyTimer;
        private int _iconTotal;
        private volatile bool _iconLoadDone;

        public AchievementsForm(string accountId, int unique, int total, int masteryOwned, int vehicles)
        {
            _accountId = accountId == null ? "" : accountId;
            _unique = unique;
            _total = total;
            _masteryOwned = masteryOwned;
            _vehicles = vehicles;

            SuspendLayout();
            Text = "成就与勋章";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.WindowBg;
            ClientSize = new Size(Theme.S(1020), Theme.S(760));
            MinimumSize = new Size(Theme.S(820), Theme.S(580));
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = Theme.Cached(9.5f);

            _title = new Label();
            _title.Text = "成就与勋章";
            _title.AutoSize = false;
            _title.Font = Theme.Cached(15f, FontStyle.Bold);
            _title.ForeColor = Theme.TextPrimary;
            _sub = new Label();
            _sub.AutoSize = false;
            _sub.Font = Theme.Cached(9f);
            _sub.ForeColor = Theme.TextSecondary;
            _sub.Text = "独特成就 " + _unique.ToString("N0") + " / 总计 " + _total.ToString("N0")
                + "   ·   战斗精通 " + _masteryOwned.ToString("N0") + " / " + _vehicles.ToString("N0") + " 辆";
            _status = new Label();
            _status.AutoSize = false;
            _status.Font = Theme.Cached(8.5f);
            _status.ForeColor = Theme.TextMuted;
            _status.Text = "正在从 wotgame.cn 查询勋章列表…";

            _panel = new BufferedFlowPanel();
            _panel.FlowDirection = FlowDirection.TopDown;
            _panel.WrapContents = false;
            _panel.AutoScroll = true;
            _panel.BackColor = Theme.WindowBg;
            _panel.Padding = new Padding(0);

            Controls.Add(_panel);
            Controls.Add(_title);
            Controls.Add(_sub);
            Controls.Add(_status);

            BuildTooltip();

            _btnRefresh = new FlatButton();
            _btnRefresh.Text = "刷新";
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
                LoadCacheOrFetch();
            };
            Resize += delegate { LayoutUi(); };
            _iconApplyTimer = new System.Windows.Forms.Timer();
            _iconApplyTimer.Interval = 60;
            _iconApplyTimer.Tick += delegate { ApplyPendingIcons(); };
            FormClosed += delegate { if (_iconApplyTimer != null) _iconApplyTimer.Stop(); };
            ResumeLayout(false);
        }

        private void BuildTooltip()
        {
            _tip = new AchievementTip();
            _tip.Visible = false;
            _tip.Width = Theme.S(340);
            _tip.Height = Theme.S(320);
            Controls.Add(_tip);
            _tip.BringToFront();
            _tip.MouseEnter += delegate { _tipHover = true; CancelHideTip(); };
            _tip.MouseLeave += delegate { _tipHover = false; ScheduleHideTip(); };
        }


        private void LayoutUi()
        {
            int pad = Theme.S(18);
            int W = ClientSize.Width;
            int H = ClientSize.Height;
            _title.Bounds = new Rectangle(pad, Theme.S(14), W - pad * 2, Theme.S(32));
            _sub.Bounds = new Rectangle(pad + Theme.S(2), Theme.S(50), W - pad * 2, Theme.S(22));
            _status.Bounds = new Rectangle(pad + Theme.S(2), Theme.S(74), W - pad * 2, Theme.S(20));
            int panelY = Theme.S(100);
            _panel.Bounds = new Rectangle(pad, panelY, W - pad * 2, Math.Max(Theme.S(180), H - panelY - Theme.S(62)));
            if (_btnRefresh != null) _btnRefresh.Bounds = new Rectangle(_btnClose.Left - Theme.S(10) - Theme.S(88), H - Theme.S(46), Theme.S(88), Theme.S(32));
            _btnClose.Bounds = new Rectangle(W - pad - Theme.S(96), H - Theme.S(46), Theme.S(96), Theme.S(32));
        }

        private string CachePath()
        {
            return Path.Combine(Program.DataDir(), "achievements_" + _accountId + ".json");
        }

        private void LoadCacheOrFetch()
        {
            try
            {
                string p = CachePath();
                if (File.Exists(p))
                {
                    string json = File.ReadAllText(p, Encoding.UTF8);
                    DateTime at = File.GetLastWriteTime(p);
                    List<AchievementGroup> groups = ParseGroups(json);
                    if (groups != null && groups.Count > 0)
                    {
                        Program.RunLog("achievements cache loaded id=" + _accountId);
                        BuildGrid(groups);
                        _status.Text = "显示本地缓存（" + at.ToString("MM-dd HH:mm") + "）；点「刷新」才会重新查询官网。";
                        _status.ForeColor = Theme.TextMuted;
                        return;
                    }
                }
            }
            catch { }
            StartFetch();
        }

        private static List<AchievementGroup> ParseGroups(string json)
        {
            List<AchievementGroup> groups = new List<AchievementGroup>();
            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 8 * 1024 * 1024;
            Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
            Dictionary<string, object> data = root != null && root.ContainsKey("data") ? root["data"] as Dictionary<string, object> : null;
            object[] rawGroups = data != null && data.ContainsKey("data") ? data["data"] as object[] : null;
            if (rawGroups == null) return groups;
            for (int i = 0; i < rawGroups.Length; i++)
            {
                Dictionary<string, object> grp = rawGroups[i] as Dictionary<string, object>;
                if (grp == null) continue;
                AchievementGroup g = new AchievementGroup();
                g.Name = GetStr(grp, "mark");
                if (string.IsNullOrEmpty(g.Name)) g.Name = GetStr(grp, "name");
                g.Earned = GetInt(grp, "earned_achievements");
                g.Available = GetInt(grp, "available_achievements");
                object[] items = grp.ContainsKey("achievements") ? grp["achievements"] as object[] : null;
                if (items != null)
                {
                    for (int j = 0; j < items.Length; j++)
                    {
                        object[] row = items[j] as object[];
                        if (row == null || row.Length < 10) continue;
                        AchievementItem it = new AchievementItem();
                        it.Name = RowStr(row, 4);
                        it.Description = RowStr(row, 5);
                        it.Condition = RowStr(row, 6);
                        it.HeroInfo = RowStr(row, 7);
                        it.IconPath = RowStr(row, 8);
                        it.IconBigPath = RowStr(row, 9);
                        int val;
                        if (row.Length > 10 && row[10] != null && int.TryParse(Convert.ToString(row[10]), out val)) it.Value = val;
                        g.Items.Add(it);
                    }
                }
                groups.Add(g);
            }
            return groups;
        }


        private void StartFetch()
        {
            if (_loading || string.IsNullOrEmpty(_accountId)) return;
            Program.RunLog("achievements fetch start id=" + _accountId);
            _loading = true;
            Thread th = new Thread(delegate()
            {
                List<AchievementGroup> groups = new List<AchievementGroup>();
                string error = null;
                try
                {
                    string url = "https://wotgame.cn/wotup/profile/achievements/full/?language=zh-cn&spa_id="
                        + Uri.EscapeDataString(_accountId);
                    string json = HttpGet(url);
                    groups = ParseGroups(json);
                    try { File.WriteAllText(CachePath(), json); } catch { }
                }
                catch (Exception ex) { error = ex.Message; }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _loading = false;
                        if (IsDisposed) return;
                        if (error != null)
                        {
                            _status.Text = "查询失败：" + error;
                            _status.ForeColor = Theme.DangerText;
                            return;
                        }
                        BuildGrid(groups);
                    });
                }
                catch { _loading = false; }
            });
            th.IsBackground = true;
            th.Start();
        }

        private void BuildGrid(List<AchievementGroup> groups)
        {
            _panel.SuspendLayout();
            _panel.Controls.Clear();
            _allItems.Clear();
            _icons.Clear();
            _tilePics.Clear();

            int panelW = Math.Max(Theme.S(400), ClientSize.Width - Theme.S(36) - Theme.S(48));
            for (int i = 0; i < groups.Count; i++)
            {
                AchievementGroup g = groups[i];
                g.Items.Sort(CompareAchievement);
                Panel block = new Panel();
                block.Width = panelW;
                block.AutoSize = false;

                block.Margin = new Padding(0, 0, 0, Theme.S(8));
                block.BackColor = Theme.WindowBg;

                Label head = new Label();
                head.AutoSize = false;
                head.Font = Theme.Cached(10f, FontStyle.Bold);
                head.ForeColor = Theme.Accent;
                head.Text = "  " + g.Name + "   " + g.Earned + "/" + g.Available;
                head.Height = Theme.S(28);
                head.Width = panelW;
                head.Location = new Point(0, 0);
                block.Controls.Add(head);

                BufferedFlowPanel icons = new BufferedFlowPanel();
                icons.FlowDirection = FlowDirection.LeftToRight;
                icons.WrapContents = true;
                icons.AutoSize = false;

                icons.Location = new Point(0, Theme.S(30));
                icons.Width = panelW - Theme.S(20);
                icons.BackColor = Theme.WindowBg;
                icons.Margin = new Padding(0);

                int tileW = Theme.S(92);
                int perRow = Math.Max(1, icons.Width / tileW);
                icons.Width = perRow * tileW;
                for (int j = 0; j < g.Items.Count; j++)
                {
                    AchievementItem it = g.Items[j];
                    _allItems.Add(it);
                    icons.Controls.Add(MakeTile(it));
                }
                int rows = (g.Items.Count + perRow - 1) / perRow;
                icons.Height = Math.Max(Theme.S(88), rows * tileW + Theme.S(4));
                block.Height = Theme.S(30) + icons.Height + Theme.S(8);
                block.Controls.Add(icons);
                _panel.Controls.Add(block);
            }
            _status.Text = "共 " + _allItems.Count + " 枚勋章，正在加载图标…（鼠标悬停查看详情）";
            _status.ForeColor = Theme.TextMuted;
            _panel.ResumeLayout(false);
            _panel.PerformLayout();
            _iconTotal = _allItems.Count;
            _loadedIcons = 0;
            _iconLoadDone = false;
            _iconApplyTimer.Start();
            StartIconLoader();
            if (Environment.GetEnvironmentVariable("WOTBM_ACH_TIP") == "1" && _allItems.Count > 0)
            {
                System.Windows.Forms.Timer tt = new System.Windows.Forms.Timer();
                tt.Interval = 1500;
                tt.Tick += delegate
                {
                    tt.Stop(); tt.Dispose();
                    Program.RunLog("ach tip timer fire items=" + _allItems.Count);
                    ShowTip(_allItems[0]);
                };
                tt.Start();
            }
        }

        private Panel MakeTile(AchievementItem it)
        {
            Panel tile = new Panel();
            tile.Size = new Size(Theme.S(88), Theme.S(88));
            tile.Margin = new Padding(Theme.S(2));
            tile.BackColor = Theme.WindowBg;
            tile.Cursor = Cursors.Hand;
            tile.Tag = it;

            PictureBox pic = new PictureBox();
            pic.Size = new Size(Theme.S(56), Theme.S(52));
            pic.Location = new Point(Theme.S(16), Theme.S(2));
            pic.SizeMode = PictureBoxSizeMode.Zoom;
            pic.BackColor = Color.Transparent;
            pic.Cursor = Cursors.Hand;
            pic.Tag = it;
            tile.Controls.Add(pic);
            _tilePics[it] = pic;

            Label count = new Label();
            count.AutoSize = false;
            count.Size = new Size(Theme.S(84), Theme.S(18));
            count.Location = new Point(Theme.S(2), Theme.S(56));
            count.TextAlign = ContentAlignment.MiddleCenter;
            count.Font = Theme.Cached(8f);
            count.ForeColor = it.Value > 0 ? Theme.Accent : Theme.TextMuted;
            count.Text = it.Value >= 0 ? it.Value.ToString("N0") : "—";
            count.BackColor = Color.Transparent;
            count.Cursor = Cursors.Hand;
            count.Tag = it;
            tile.Controls.Add(count);

            tile.MouseEnter += delegate { _hoveredTile = tile; _tipHover = false; ShowTip(it); };
            pic.MouseEnter += delegate { _hoveredTile = tile; _tipHover = false; ShowTip(it); };
            count.MouseEnter += delegate { _hoveredTile = tile; _tipHover = false; ShowTip(it); };
            tile.MouseLeave += delegate { if (_hoveredTile == tile) _hoveredTile = null; ScheduleHideTip(); };
            pic.MouseLeave += delegate { if (_hoveredTile == tile) _hoveredTile = null; ScheduleHideTip(); };
            count.MouseLeave += delegate { if (_hoveredTile == tile) _hoveredTile = null; ScheduleHideTip(); };
            return tile;
        }

        private void StartIconLoader()
        {
            _cacheDir = Path.Combine(Program.DataDir(), "achievement_icons");
            try { if (!Directory.Exists(_cacheDir)) Directory.CreateDirectory(_cacheDir); } catch { }
            List<AchievementItem> items = new List<AchievementItem>(_allItems);
            Thread th = new Thread(delegate()
            {
                for (int i = 0; i < items.Count; i++)
                {
                    AchievementItem it = items[i];
                    try
                    {
                        string path = GetIconFile(it.IconPath);
                        if (path == null) continue;
                        byte[] bytes = File.Exists(path) ? File.ReadAllBytes(path) : Download("https://wotgame.cn/dcont/" + it.IconPath);
                        if (bytes == null || bytes.Length == 0) continue;
                        if (!File.Exists(path)) { try { File.WriteAllBytes(path, bytes); } catch { } }
                        Image img = Image.FromStream(new MemoryStream(bytes));
                        lock (_pendingLock)
                        {
                            _pendingIcons.Add(new KeyValuePair<AchievementItem, Image>(it, img));
                        }
                    }
                    catch { }
                }
                _iconLoadDone = true;
            });
            th.IsBackground = true;
            th.Start();
        }

        private string GetIconFile(string iconPath)
        {
            if (string.IsNullOrEmpty(iconPath) || string.IsNullOrEmpty(_cacheDir)) return null;
            string name = iconPath.Replace('/', '_').Replace('\\', '_');
            return Path.Combine(_cacheDir, name);
        }

        private void AttachIcon(AchievementItem it, Image img)
        {
            if (!string.IsNullOrEmpty(it.IconPath) && !_icons.ContainsKey(it.IconPath)) _icons[it.IconPath] = img;
            PictureBox pic;
            if (_tilePics.TryGetValue(it, out pic) && pic != null && !pic.IsDisposed)
            {
                pic.Image = img;
            }
            if (_tip.Visible && _tip.Tag == it) { _tip.Icon = img; _tip.Invalidate(); }
        }

        private void ApplyPendingIcons()
        {
            List<KeyValuePair<AchievementItem, Image>> batch = new List<KeyValuePair<AchievementItem, Image>>();
            lock (_pendingLock)
            {
                int n = Math.Min(10, _pendingIcons.Count);
                for (int i = 0; i < n; i++)
                {
                    batch.Add(_pendingIcons[i]);
                    _loadedIcons++;
                }
                if (n > 0) _pendingIcons.RemoveRange(0, n);
            }
            for (int i = 0; i < batch.Count; i++) AttachIcon(batch[i].Key, batch[i].Value);
            if (batch.Count > 0)
            {
                _status.Text = _loadedIcons >= _iconTotal
                    ? ("共 " + _allItems.Count + " 枚勋章（鼠标悬停查看详情）")
                    : ("勋章图标加载中… " + _loadedIcons + " / " + _iconTotal);
            }
            lock (_pendingLock)
            {
                if (_iconLoadDone && _pendingIcons.Count == 0) _iconApplyTimer.Stop();
            }
        }

        private static int CompareAchievement(AchievementItem a, AchievementItem c)
        {
            bool ae = a.Value > 0;
            bool ce = c.Value > 0;
            if (ae != ce) return ae ? -1 : 1;
            if (a.Value != c.Value) return c.Value.CompareTo(a.Value);
            return string.Compare(a.Name, c.Name, StringComparison.OrdinalIgnoreCase);
        }


        private void ShowTip(AchievementItem it)
        {
            if (it == null) return;
            CancelHideTip();
            if (_tip.Visible && _tip.Tag == it) return;
            _tip.Tag = it;
            Image img;
            if (!string.IsNullOrEmpty(it.IconPath) && _icons.TryGetValue(it.IconPath, out img)) _tip.Icon = img;
            else _tip.Icon = null;
            _tip.Item = it;

            Point p = PointToClient(Cursor.Position);
            int x = p.X + Theme.S(18);
            int y = p.Y + Theme.S(18);
            if (x + _tip.Width > ClientSize.Width - Theme.S(8)) x = p.X - _tip.Width - Theme.S(12);
            if (y + _tip.Height > ClientSize.Height - Theme.S(8)) y = ClientSize.Height - _tip.Height - Theme.S(8);
            if (x < Theme.S(4)) x = Theme.S(4);
            if (y < Theme.S(4)) y = Theme.S(4);
            _tip.Location = new Point(x, y);
            _tip.Visible = true;
            _tip.BringToFront();
            _tip.Invalidate();
        }


        private void CancelHideTip()
        {
            if (_hideTimer != null)
            {
                _hideTimer.Stop();
            }
        }

        private void ScheduleHideTip()
        {
            if (_hideTimer == null)
            {
                _hideTimer = new System.Windows.Forms.Timer();
                _hideTimer.Interval = 220;
                _hideTimer.Tick += delegate
                {
                    _hideTimer.Stop();
                    if (_tipHover || _hoveredTile != null) return;
                    HideTip();
                };
            }
            _hideTimer.Stop();
            _hideTimer.Start();
        }


        private void HideTip()
        {
            if (_tip != null && !_tip.IsDisposed)
            {
                _tip.Visible = false;
                _tip.Tag = null;
            }
        }

        private static byte[] Download(string url)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36";
                req.Timeout = 15000;
                req.ReadWriteTimeout = 15000;
                req.Proxy = null;
                using (WebResponse resp = req.GetResponse())
                using (Stream s = resp.GetResponseStream())
                using (MemoryStream ms = new MemoryStream())
                {
                    byte[] buf = new byte[8192];
                    int n;
                    while ((n = s.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
                    return ms.ToArray();
                }
            }
            catch { return null; }
        }

        private static string HttpGet(string url)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0 Safari/537.36";
            req.Headers.Add("Accept-Language", "zh-CN,zh;q=0.9");
            req.Referer = "https://wotgame.cn/zh-cn/community/accounts/";
            req.Timeout = 25000;
            req.ReadWriteTimeout = 25000;
            req.Proxy = null;
            using (WebResponse resp = req.GetResponse())
            using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                return sr.ReadToEnd();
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

        private static string RowStr(object[] row, int i)
        {
            if (row == null || i < 0 || i >= row.Length || row[i] == null) return "";
            return Convert.ToString(row[i]);
        }
    }
}











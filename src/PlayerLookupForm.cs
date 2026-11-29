using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace WotBanMonitor
{
    /// <summary>玩家速查：输入昵称/账号ID，解析后打开资料页并显示封禁状态。</summary>
    public sealed class PlayerLookupForm : Form
    {
        private readonly BanDatabase _bans;
        private SearchBox _search;
        private FlatButton _btnSearch;
        private Label _status;
        private bool _searching;

        public PlayerLookupForm(BanDatabase bans)
        {
            _bans = bans;
            SuspendLayout();
            Text = "玩家速查";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.WindowBg;
            ClientSize = new Size(Theme.S(560), Theme.S(210));
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = Theme.Cached(9.5f);

            Label title = new Label();
            title.Text = "玩家速查";
            title.Font = Theme.Cached(13f, FontStyle.Bold);
            title.ForeColor = Theme.TextPrimary;
            title.Location = new Point(Theme.S(20), Theme.S(16));
            title.Size = new Size(Theme.S(520), Theme.S(26));

            _search = new SearchBox();
            _search.Placeholder = "输入完整昵称或账号ID";
            _search.Bounds = new Rectangle(Theme.S(20), Theme.S(56), Theme.S(400), Theme.S(34));
            _search.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; StartLookup(); }
            };

            _btnSearch = new FlatButton();
            _btnSearch.Text = "查询";
            _btnSearch.Primary = true;
            _btnSearch.Size = new Size(Theme.S(100), Theme.S(34));
            _btnSearch.Location = new Point(Theme.S(430), Theme.S(56));
            _btnSearch.Click += delegate { StartLookup(); };

            _status = new Label();
            _status.AutoSize = false;
            _status.Font = Theme.Cached(8.5f);
            _status.ForeColor = Theme.TextMuted;
            _status.Location = new Point(Theme.S(20), Theme.S(104));
            _status.Size = new Size(Theme.S(520), Theme.S(50));
            _status.Text = "输入昵称或账号ID后点「查询」，会打开该玩家的官方战绩、偶游效率与坦克资料。";

            FlatButton btnClose = new FlatButton();
            btnClose.Text = "关闭";
            btnClose.Size = new Size(Theme.S(96), Theme.S(32));
            btnClose.Location = new Point(ClientSize.Width - Theme.S(20) - Theme.S(96), ClientSize.Height - Theme.S(44));
            btnClose.Click += delegate { Close(); };

            Controls.Add(title);
            Controls.Add(_search);
            Controls.Add(_btnSearch);
            Controls.Add(_status);
            Controls.Add(btnClose);
            Shown += delegate
            {
                Native.DarkTitleBar(this); Program.EnableEscClose(this); _search.Focus();
                string envQuery = Environment.GetEnvironmentVariable("WOTBM_LOOKUP_QUERY");
                if (!string.IsNullOrEmpty(envQuery)) { _search.Text = envQuery; StartLookup(); }
            };
            ResumeLayout(false);
        }

        private static bool IsDigits(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++) if (s[i] < '0' || s[i] > '9') return false;
            return true;
        }

        private void StartLookup()
        {
            if (_searching) return;
            string q = _search.Text == null ? "" : _search.Text.Trim();
            if (q.Length < 2) { _status.Text = "请输入至少 2 个字符的昵称或账号ID。"; return; }
            _searching = true;
            _btnSearch.Enabled = false;
            _status.Text = "正在查询…";
            Thread th = new Thread(delegate()
            {
                string id = null;
                string name = q;
                string error = null;
                try
                {
                    if (IsDigits(q) && q.Length >= 5)
                    {
                        id = q;
                        name = "";
                    }
                    else
                    {
                        AccountSearchResult r = OfficialAccountSearch.Find(q);
                        if (r != null) { id = r.Id; name = r.Name; }
                    }
                }
                catch (Exception ex) { error = ex.Message; }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _searching = false;
                        _btnSearch.Enabled = true;
                        if (string.IsNullOrEmpty(id))
                        {
                            _status.Text = error == null ? "没有找到该昵称对应的账号，请确认昵称完整且区分大小写。" : ("查询失败：" + error);
                            return;
                        }
                        BanInfo ban = null;
                        bool byAcc = false;
                        try { if (_bans != null) _bans.TryMatch(name, id, out ban, out byAcc); } catch { }
                        using (MyAccountForm dlg = new MyAccountForm(name, id, "", 0, 0, false, ban))
                        {
                            dlg.ShowDialog(this);
                        }
                        _status.Text = "已打开玩家资料：" + (string.IsNullOrEmpty(name) ? id : name);
                    });
                }
                catch { _searching = false; }
            });
            th.IsBackground = true;
            th.Name = "player-lookup";
            th.Start();
        }
    }
}


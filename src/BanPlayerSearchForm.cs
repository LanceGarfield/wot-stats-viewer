using System;
using System.Drawing;
using System.Windows.Forms;

namespace WotBanMonitor
{
    /// <summary>封禁玩家搜索：直接用软件内置官方封禁名单匹配昵称/账号ID。</summary>
    public sealed class BanPlayerSearchForm : Form
    {
        public BanPlayerSearchForm(string query, bool numeric, BanInfo info, bool byAccountId, BanStatRow row)
        {
            SuspendLayout();
            Text = "封禁玩家搜索";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.WindowBg;
            ClientSize = new Size(Theme.S(640), Theme.S(360));
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = Theme.Cached(9.5f);

            Label title = new Label();
            title.Text = "封禁玩家搜索：" + query;
            title.Font = Theme.Cached(13f, FontStyle.Bold);
            title.ForeColor = Theme.TextPrimary;
            title.Location = new Point(Theme.S(20), Theme.S(16));
            title.Size = new Size(Theme.S(600), Theme.S(28));

            ChipControl chip = new ChipControl();
            chip.Text = info == null ? "不在官方封禁名单" : "在官方封禁名单";
            chip.ChipBack = info == null ? Color.FromArgb(36, 70, 56) : Theme.DangerBg;
            chip.ChipFore = info == null ? Theme.Friendly : Theme.DangerText;
            chip.Bounds = new Rectangle(Theme.S(20), Theme.S(52), Theme.S(150), Theme.S(24));

            InfoTable table = new InfoTable();
            table.Rows.Add(new string[] { "查询内容", query });
            table.Rows.Add(new string[] { "匹配方式", numeric ? "账号ID" : "昵称" });
            table.Rows.Add(new string[] { "封禁昵称", info == null ? "—" : (string.IsNullOrEmpty(info.Nickname) ? "—" : info.Nickname) });
            table.Rows.Add(new string[] { "账号ID", info != null && !string.IsNullOrEmpty(info.Wgid) ? info.Wgid : (row != null && !string.IsNullOrEmpty(row.AccountId) ? row.AccountId : "—") });
            table.Rows.Add(new string[] { "封禁日期", info == null || string.IsNullOrEmpty(info.Day) ? "—" : info.Day });
            table.Rows.Add(new string[] { "封禁原因", info == null || string.IsNullOrEmpty(info.Reason) ? "—" : info.Reason });
            table.Rows.Add(new string[] { "封禁时长", info == null || string.IsNullOrEmpty(info.Duration) ? "—" : info.Duration });
            table.Rows.Add(new string[] { "历史封禁次数", info == null ? "—" : info.Count.ToString() });
            table.Rows.Add(new string[] { "本机回放", row == null ? "本机回放未遇到该玩家" : ("同场 " + row.Total + " 次（敌方 " + row.Enemy + " / 队友 " + row.Ally + "），最近 " + row.LastText) });
            table.Bounds = new Rectangle(Theme.S(20), Theme.S(86), Theme.S(600), Theme.S(24) * table.Rows.Count);

            FlatButton btn = new FlatButton();
            btn.Text = "关闭";
            btn.Size = new Size(Theme.S(96), Theme.S(32));
            btn.Location = new Point(ClientSize.Width - Theme.S(20) - Theme.S(96), ClientSize.Height - Theme.S(46));
            btn.Click += delegate { Close(); };

            Controls.Add(title);
            Controls.Add(chip);
            Controls.Add(table);
            Controls.Add(btn);
            Shown += delegate { Native.DarkTitleBar(this); Program.EnableEscClose(this); };
            ResumeLayout(false);
        }
    }
}
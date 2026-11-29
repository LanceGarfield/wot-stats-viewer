using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace WotBanMonitor
{
    public sealed class TankEncounterRow
    {
        public string Tank = "";
        public int Battles;
        public int Appearances;
        public string RateText = "—";
        public string AvgText = "—";
    }

    public sealed class TankEncounterList : DarkScrollList
    {
        public TankEncounterList()
        {
            RowHeight = Theme.S(30);
            HeaderHeight = Theme.S(30);
            AutoSelectFirst = false;
            EmptyText = "没有匹配到坦克";
        }

        private void Cols(int width, out int nameW, out int battleW, out int rateW, out int appearW, out int avgW, out int gap)
        {
            gap = Theme.S(10);
            battleW = Theme.S(90);
            rateW = Theme.S(80);
            appearW = Theme.S(90);
            avgW = Theme.S(80);
            nameW = Math.Max(Theme.S(180), width - ScrollBarWidth - Theme.S(24) - battleW - rateW - appearW - avgW - gap * 4);
        }

        protected override void PaintHeader(Graphics g)
        {
            int nameW, battleW, rateW, appearW, avgW, gap;
            Cols(Width, out nameW, out battleW, out rateW, out appearW, out avgW, out gap);
            Font f = Theme.Cached(8.5f);
            int x = Theme.S(12);
            Theme.DrawText(g, "坦克", f, Theme.TextMuted, new Rectangle(x, 0, nameW, HeaderHeight), Theme.LeftFlags); x += nameW + gap;
            Theme.DrawText(g, "出现对局", f, Theme.TextMuted, new Rectangle(x, 0, battleW, HeaderHeight), Theme.LeftFlags); x += battleW + gap;
            Theme.DrawText(g, "对局占比", f, Theme.TextMuted, new Rectangle(x, 0, rateW, HeaderHeight), Theme.LeftFlags); x += rateW + gap;
            Theme.DrawText(g, "总出现次数", f, Theme.TextMuted, new Rectangle(x, 0, appearW, HeaderHeight), Theme.LeftFlags); x += appearW + gap;
            Theme.DrawText(g, "平均每场", f, Theme.TextMuted, new Rectangle(x, 0, avgW, HeaderHeight), Theme.LeftFlags);
        }

        protected override void PaintRow(Graphics g, Rectangle r, int index, object rowObj, bool selected, bool hover)
        {
            TankEncounterRow row = rowObj as TankEncounterRow;
            if (row == null) return;
            int nameW, battleW, rateW, appearW, avgW, gap;
            Cols(Width, out nameW, out battleW, out rateW, out appearW, out avgW, out gap);
            int x = Theme.S(12);
            Theme.DrawText(g, row.Tank, Theme.Cached(9f), Theme.TextPrimary, new Rectangle(x, r.Y, nameW, r.Height), Theme.LeftFlags); x += nameW + gap;
            Theme.DrawText(g, row.Battles.ToString(), Theme.Cached(9f), Theme.TextSecondary, new Rectangle(x, r.Y, battleW, r.Height), Theme.LeftFlags); x += battleW + gap;
            Theme.DrawText(g, row.RateText, Theme.Cached(9f), Theme.Accent, new Rectangle(x, r.Y, rateW, r.Height), Theme.LeftFlags); x += rateW + gap;
            Theme.DrawText(g, row.Appearances.ToString(), Theme.Cached(9f), Theme.TextSecondary, new Rectangle(x, r.Y, appearW, r.Height), Theme.LeftFlags); x += appearW + gap;
            Theme.DrawText(g, row.AvgText, Theme.Cached(9f), Theme.TextSecondary, new Rectangle(x, r.Y, avgW, r.Height), Theme.LeftFlags);
        }
    }

    /// <summary>统计本机录像中，某辆坦克出现在多少场对局里。</summary>
    public sealed class TankEncounterForm : Form
    {
        private readonly List<BattleRecord> _battles;
        private readonly List<TankEncounterRow> _rows = new List<TankEncounterRow>();
        private readonly List<TankEncounterRow> _viewRows = new List<TankEncounterRow>();
        private SearchBox _search;
        private TankEncounterList _list;
        private BattleStatsBar _stats;
        private Label _status;
        private Label _hint;
        private Label _title;

        public TankEncounterForm(List<BattleRecord> battles)
        {
            _battles = battles ?? new List<BattleRecord>();
            SuspendLayout();
            Text = "坦克匹配比例";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.WindowBg;
            ClientSize = new Size(Theme.S(920), Theme.S(650));
            MinimumSize = new Size(Theme.S(760), Theme.S(520));
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = false;
            ShowInTaskbar = false;
            Font = Theme.Cached(9.5f);

            _title = new Label();
            _title.Text = "坦克匹配比例";
            _title.Font = Theme.Cached(14f, FontStyle.Bold);
            _title.ForeColor = Theme.TextPrimary;
            _title.AutoSize = false;

            _hint = new Label();
            _hint.Text = "统计范围：本机已扫描的全部对局。某辆坦克只要出现在任意一方，这一场就计入。";
            _hint.Font = Theme.Cached(8.5f);
            _hint.ForeColor = Theme.TextMuted;
            _hint.AutoSize = false;

            _search = new SearchBox();
            _search.Placeholder = "输入坦克名称，例如 BZ-79";

            _stats = new BattleStatsBar();
            _stats.Captions = new string[] { "总对局", "匹配坦克", "出现场次", "出现比例" };
            _stats.Values = new string[] { "—", "—", "—", "—" };

            _status = new Label();
            _status.AutoSize = false;
            _status.Font = Theme.Cached(8.5f);
            _status.ForeColor = Theme.TextMuted;

            _list = new TankEncounterList();
            _list.SelectionChanged += delegate { UpdateSummary(); };

            FlatButton btnClose = new FlatButton();
            btnClose.Text = "关闭";
            btnClose.Size = new Size(Theme.S(96), Theme.S(32));
            btnClose.Click += delegate { Close(); };

            Controls.Add(_title);
            Controls.Add(_hint);
            Controls.Add(_search);
            Controls.Add(_stats);
            Controls.Add(_status);
            Controls.Add(_list);
            Controls.Add(btnClose);

            _search.ValueChanged += delegate { ApplyFilter(); };
            Resize += delegate { LayoutUi(); };
            Shown += delegate
            {
                Native.DarkTitleBar(this);
                Program.EnableEscClose(this);
                LayoutUi();
                BuildRows();
                ApplyFilter();
                _search.Focus();
            };
            ResumeLayout(false);
        }

        private void LayoutUi()
        {
            int pad = Theme.S(18);
            int W = ClientSize.Width;
            int H = ClientSize.Height;
            _title.Bounds = new Rectangle(pad, Theme.S(12), W - pad * 2, Theme.S(30));
            _hint.Bounds = new Rectangle(pad, Theme.S(44), W - pad * 2, Theme.S(22));
            _search.Bounds = new Rectangle(pad, Theme.S(76), Theme.S(300), Theme.S(34));
            FlatButton close = null;
            foreach (Control c in Controls)
            {
                FlatButton b = c as FlatButton;
                if (b != null && b.Text == "关闭") { close = b; break; }
            }
            if (close != null) close.Bounds = new Rectangle(W - pad - Theme.S(96), H - Theme.S(44), Theme.S(96), Theme.S(32));
            _stats.Bounds = new Rectangle(pad, Theme.S(120), W - pad * 2, Theme.S(68));
            _status.Bounds = new Rectangle(pad, Theme.S(194), W - pad * 2, Theme.S(20));
            int bottom = H - Theme.S(58);
            _list.Bounds = new Rectangle(pad, Theme.S(220), W - pad * 2, Math.Max(Theme.S(180), bottom - Theme.S(220)));
        }

        private void BuildRows()
        {
            Dictionary<string, TankEncounterRow> map = new Dictionary<string, TankEncounterRow>(StringComparer.OrdinalIgnoreCase);
            foreach (BattleRecord rec in _battles)
            {
                if (rec == null || rec.Players == null) continue;
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (PlayerEntry p in rec.Players)
                {
                    if (p == null) continue;
                    string tank = string.IsNullOrEmpty(p.Tank) ? p.TankRaw : p.Tank;
                    if (string.IsNullOrEmpty(tank)) continue;
                    TankEncounterRow row;
                    if (!map.TryGetValue(tank, out row)) { row = new TankEncounterRow(); row.Tank = tank; map[tank] = row; }
                    row.Appearances++;
                    if (seen.Add(tank)) row.Battles++;
                }
            }
            List<TankEncounterRow> list = new List<TankEncounterRow>(map.Values);
            list.Sort(delegate(TankEncounterRow a, TankEncounterRow b)
            {
                int c = b.Battles.CompareTo(a.Battles);
                if (c != 0) return c;
                return string.Compare(a.Tank, b.Tank, StringComparison.OrdinalIgnoreCase);
            });
            for (int i = 0; i < list.Count; i++)
            {
                if (_battles.Count > 0) list[i].RateText = (list[i].Battles * 100.0 / _battles.Count).ToString("0.0") + "%";
                else list[i].RateText = "—";
                list[i].AvgText = list[i].Battles > 0 ? ((double)list[i].Appearances / list[i].Battles).ToString("0.00") : "—";
            }
            _rows.Clear();
            _rows.AddRange(list);
        }

        private void ApplyFilter()
        {
            string q = _search == null || _search.Text == null ? "" : _search.Text.Trim();
            List<TankEncounterRow> view = new List<TankEncounterRow>();
            foreach (TankEncounterRow row in _rows)
            {
                if (q.Length > 0 && (row.Tank ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                view.Add(row);
            }
            _list.SetRows(view);
            _list.SelectedIndex = view.Count > 0 ? 0 : -1;
            _status.Text = q.Length == 0
                ? ("共 " + _rows.Count + " 种坦克，按出现对局从高到低排列。")
                : ("匹配到 " + view.Count + " 种坦克。");
            UpdateSummary();
        }

        private TankEncounterRow SelectedRow()
        {
            return _list.SelectedRow as TankEncounterRow;
        }

        private void UpdateSummary()
        {
            int total = _battles.Count;
            string q = _search == null || _search.Text == null ? "" : _search.Text.Trim();
            TankEncounterRow row = null;
            if (q.Length > 0 && _viewRows.Count == 1) row = _viewRows[0];
            if (row == null)
            {
                _stats.Values = new string[]
                {
                    total.ToString(),
                    (q.Length == 0 ? _rows.Count : _viewRows.Count) + " 种",
                    "—",
                    "—"
                };
            }
            else
            {
                _stats.Values = new string[]
                {
                    total.ToString(),
                    "1 辆",
                    row.Battles.ToString(),
                    total > 0 ? (row.Battles * 100.0 / total).ToString("0.0") + "%" : "—"
                };
            }
            _stats.Invalidate();
        }
    }
}




using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WotBanMonitor
{
    public enum IconKind { Scan, Import, Export, Info, Search, Copy, Refresh, Close }

    public static class Native
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        public static extern int SetWindowTheme(IntPtr hwnd, string subApp, string subIdList);

        public static void DarkTitleBar(Form f)
        {
            try
            {
                if (f == null || !f.IsHandleCreated) return;
                int v = 1;
                int r = DwmSetWindowAttribute(f.Handle, 20, ref v, sizeof(int));
                if (r != 0) DwmSetWindowAttribute(f.Handle, 19, ref v, sizeof(int));
                int round = 2;
                DwmSetWindowAttribute(f.Handle, 33, ref round, sizeof(int));
            }
            catch { }
        }
    }

    public static class IconPainter
    {
        public static void Draw(Graphics g, IconKind kind, Rectangle r, Color color, float penWidth)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int s = Math.Min(r.Width, r.Height);
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;
            using (Pen pen = new Pen(color, penWidth))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                switch (kind)
                {
                    case IconKind.Search:
                        g.DrawEllipse(pen, cx - s * 0.28f, cy - s * 0.34f, s * 0.56f, s * 0.56f);
                        g.DrawLine(pen, cx + s * 0.16f, cy + s * 0.14f, cx + s * 0.34f, cy + s * 0.34f);
                        break;
                    case IconKind.Scan:
                        g.DrawEllipse(pen, cx - s * 0.32f, cy - s * 0.32f, s * 0.64f, s * 0.64f);
                        g.DrawLine(pen, cx, cy - s * 0.44f, cx, cy - s * 0.20f);
                        g.DrawLine(pen, cx, cy + s * 0.20f, cx, cy + s * 0.44f);
                        g.DrawLine(pen, cx - s * 0.44f, cy, cx - s * 0.20f, cy);
                        g.DrawLine(pen, cx + s * 0.20f, cy, cx + s * 0.44f, cy);
                        break;
                    case IconKind.Refresh:
                        g.DrawArc(pen, cx - s * 0.34f, cy - s * 0.34f, s * 0.68f, s * 0.68f, -70, 290);
                        using (SolidBrush bRefresh = new SolidBrush(color))
                        {
                            PointF[] tri = new PointF[]
                            {
                                new PointF(cx + s * 0.30f, cy - s * 0.44f),
                                new PointF(cx + s * 0.50f, cy - s * 0.22f),
                                new PointF(cx + s * 0.22f, cy - s * 0.18f)
                            };
                            g.FillPolygon(bRefresh, tri);
                        }
                        break;
                    case IconKind.Import:
                        g.DrawLine(pen, cx, cy - s * 0.34f, cx, cy + s * 0.10f);
                        using (SolidBrush bDown = new SolidBrush(color))
                        {
                            PointF[] tri = new PointF[]
                            {
                                new PointF(cx - s * 0.14f, cy + s * 0.04f),
                                new PointF(cx + s * 0.14f, cy + s * 0.04f),
                                new PointF(cx, cy + s * 0.22f)
                            };
                            g.FillPolygon(bDown, tri);
                        }
                        DrawTray(g, pen, cx, cy, s);
                        break;
                    case IconKind.Export:
                        g.DrawLine(pen, cx, cy + s * 0.18f, cx, cy - s * 0.20f);
                        using (SolidBrush bUp = new SolidBrush(color))
                        {
                            PointF[] tri = new PointF[]
                            {
                                new PointF(cx - s * 0.14f, cy - s * 0.16f),
                                new PointF(cx + s * 0.14f, cy - s * 0.16f),
                                new PointF(cx, cy - s * 0.34f)
                            };
                            g.FillPolygon(bUp, tri);
                        }
                        DrawTray(g, pen, cx, cy, s);
                        break;
                    case IconKind.Copy:
                        g.DrawRectangle(pen, cx - s * 0.30f, cy - s * 0.30f, s * 0.42f, s * 0.42f);
                        g.DrawRectangle(pen, cx - s * 0.10f, cy - s * 0.10f, s * 0.42f, s * 0.42f);
                        break;
                    case IconKind.Close:
                        g.DrawLine(pen, cx - s * 0.24f, cy - s * 0.24f, cx + s * 0.24f, cy + s * 0.24f);
                        g.DrawLine(pen, cx + s * 0.24f, cy - s * 0.24f, cx - s * 0.24f, cy + s * 0.24f);
                        break;
                    case IconKind.Info:
                        g.DrawEllipse(pen, cx - s * 0.34f, cy - s * 0.34f, s * 0.68f, s * 0.68f);
                        g.DrawLine(pen, cx, cy - s * 0.06f, cx, cy + s * 0.20f);
                        using (SolidBrush bInfo = new SolidBrush(color)) g.FillEllipse(bInfo, cx - s * 0.04f, cy - s * 0.22f, s * 0.08f, s * 0.08f);
                        break;
                }
            }
        }

        private static void DrawTray(Graphics g, Pen pen, float cx, float cy, int s)
        {
            g.DrawLines(pen, new PointF[]
            {
                new PointF(cx - s * 0.30f, cy + s * 0.10f),
                new PointF(cx - s * 0.30f, cy + s * 0.30f),
                new PointF(cx + s * 0.30f, cy + s * 0.30f),
                new PointF(cx + s * 0.30f, cy + s * 0.10f)
            });
        }
    }

    public class CardPanel : Panel
    {
        public int Radius = 12;
        public Color FillColor = Theme.CardBg;
        public bool ShowBorder = true;

        public CardPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
            FillColor = Theme.CardBg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.PaintGradientSlice(g, this);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRounded(g, r, Theme.S(Radius), FillColor);
            if (ShowBorder) Theme.DrawRounded(g, r, Theme.S(Radius), Theme.CardBorder, 1);
        }
    }

    public class SectionHeader : Control
    {
        public string Title = "";
        public string RightText = "";
        public Color DotColor = Theme.Accent;
        public bool ShowDot = true;
        public bool ShowUnderline = true;

        public SectionHeader()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            int x = Theme.S(2);
            int cy = Height / 2;
            if (ShowDot)
            {
                int d = Theme.S(7);
                using (SolidBrush b = new SolidBrush(DotColor)) g.FillEllipse(b, x, cy - d / 2, d, d);
                x += d + Theme.S(8);
            }
            int rightW = Theme.S(300);
            int titleW = Theme.TextWidth(Title, Theme.Cached(10f, FontStyle.Bold));
            if (titleW > Width - x - rightW) titleW = Math.Max(0, Width - x - rightW);
            Theme.DrawText(g, Title, Theme.Cached(10f, FontStyle.Bold), Theme.TextPrimary,
                new Rectangle(x, 0, Width - x - rightW, Height), Theme.LeftFlags);
            if (ShowUnderline && titleW > 0)
            {
                Theme.FillRounded(g, new Rectangle(x, Height - Theme.S(5), titleW, Theme.S(3)), Theme.S(2), Theme.Accent);
            }
            Theme.DrawText(g, RightText, Theme.Cached(8.5f), Theme.TextMuted,
                new Rectangle(Width - rightW - 2, 0, rightW, Height), Theme.RightFlags);
        }
    }

    public class IconButton : Control
    {
        public IconKind Kind = IconKind.Info;
        private bool _hover;
        private bool _press;

        public IconButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.SidebarBg;
            Size = new Size(Theme.S(44), Theme.S(44));
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _press = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _press = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _press = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (_hover || _press)
            {
                Color bg = _press ? Theme.CardBgAlt : Theme.CardBg;
                Theme.FillRounded(g, r, Theme.S(12), bg);
            }
            Color ic = _hover ? Theme.Accent : Theme.TextSecondary;
            int pad = Theme.S(11);
            IconPainter.Draw(g, Kind, new Rectangle(pad, pad, Width - pad * 2, Height - pad * 2), ic, Theme.S(1.8));
        }
    }

    public class FlatButton : Control
    {
        public bool Primary;
        public bool ShowBorder = true;
        private bool _hover;
        private bool _press;

        public FlatButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
            Height = Theme.S(32);
            Cursor = Cursors.Hand;
            Font = Theme.Cached(9f);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _press = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _press = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _press = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color bg;
            if (Primary) bg = _press ? Theme.AccentDark : (_hover ? Color.FromArgb(250, 96, 96) : Theme.Accent);
            else bg = _press ? Theme.CardBg : (_hover ? Color.FromArgb(78, 66, 56) : Theme.CardBgAlt);
            Theme.FillRounded(g, r, Theme.S(10), bg);
            if (!Primary && ShowBorder) Theme.DrawRounded(g, r, Theme.S(10), Theme.CardBorder, 1);
            Color tc = Primary ? Color.White : Theme.TextPrimary;
            Theme.DrawText(g, Text, Font, tc, r, Theme.CenterFlags);
        }
    }


    public sealed class FilterDropdown : Control
    {
        public string[] Items = new string[0];
        private int _selected;
        private bool _hover;
        private bool _press;
        public event EventHandler SelectedIndexChanged;

        public FilterDropdown()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
            Height = Theme.S(26);
            Cursor = Cursors.Hand;
            Font = Theme.Cached(8.5f);
        }

        public int SelectedIndex
        {
            get { return _selected; }
            set
            {
                int v = value;
                if (v < 0) v = 0;
                if (Items != null && Items.Length > 0 && v >= Items.Length) v = Items.Length - 1;
                if (_selected == v) return;
                _selected = v;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public string SelectedItem
        {
            get
            {
                if (Items == null || Items.Length == 0) return "";
                if (_selected < 0 || _selected >= Items.Length) return Items[0];
                return Items[_selected];
            }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _press = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _press = true; Invalidate();
                ShowMenu();
            }
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e) { _press = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color bg = _press ? Theme.CardBg : (_hover ? Color.FromArgb(78, 66, 56) : Theme.CardBgAlt);
            Theme.FillRounded(g, r, Theme.S(10), bg);
            Theme.DrawRounded(g, r, Theme.S(10), Theme.CardBorder, 1);
            string text = SelectedItem;
            Rectangle tr = new Rectangle(Theme.S(10), 0, Width - Theme.S(30), Height);
            Theme.DrawText(g, text, Font, Theme.TextPrimary, tr, Theme.LeftFlags);
            int ax = Width - Theme.S(15);
            int ay = Height / 2;
            using (Pen p = new Pen(Theme.TextMuted, Math.Max(1f, Theme.S(1))))
            {
                g.DrawLine(p, ax - Theme.S(4), ay - Theme.S(2), ax, ay + Theme.S(2));
                g.DrawLine(p, ax, ay + Theme.S(2), ax + Theme.S(4), ay - Theme.S(2));
            }
        }

        private void ShowMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Font = Theme.Cached(9f);
            menu.BackColor = Theme.CardBg;
            menu.ForeColor = Theme.TextPrimary;
            menu.ShowImageMargin = false;
            menu.Renderer = new ToolStripProfessionalRenderer(new DarkMenuColorTable());
            menu.Padding = new Padding(Theme.S(2));
            for (int i = 0; i < Items.Length; i++)
            {
                int idx = i;
                ToolStripMenuItem item = new ToolStripMenuItem(Items[i]);
                item.ForeColor = Theme.TextPrimary;
                item.BackColor = Theme.CardBg;
                item.Padding = new Padding(Theme.S(8), Theme.S(4), Theme.S(16), Theme.S(4));
                if (i == _selected) item.Font = Theme.Cached(9f, FontStyle.Bold);
                item.Click += delegate { SelectedIndex = idx; };
                menu.Items.Add(item);
            }
            menu.ShowCheckMargin = false;
            menu.Opened += delegate
            {
                try
                {
                    using (GraphicsPath p = Theme.RoundedRect(new Rectangle(0, 0, menu.Width, menu.Height), Theme.S(10)))
                    {
                        menu.Region = new Region(p);
                    }
                }
                catch { }
            };
            menu.Show(this, new Point(0, Height + Theme.S(2)));
        }
    }

    public sealed class DarkMenuColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.CardBg; } }
        public override Color MenuBorder { get { return Theme.CardBorder; } }
        public override Color MenuItemBorder { get { return Theme.Accent; } }
        public override Color MenuItemSelected { get { return Theme.CardBgAlt; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.CardBgAlt; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.CardBgAlt; } }
        public override Color ImageMarginGradientBegin { get { return Theme.CardBg; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.CardBg; } }
        public override Color ImageMarginGradientEnd { get { return Theme.CardBg; } }
        public override Color SeparatorDark { get { return Theme.CardBorder; } }
        public override Color SeparatorLight { get { return Theme.CardBorder; } }
    }
    public class TogglePill : Control
    {
        public string Label = "只看命中场次";
        public event EventHandler CheckedChanged;
        private bool _checked;
        private bool _hover;

        public TogglePill()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
            Height = Theme.S(32);
            Cursor = Cursors.Hand;
        }

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.PaintGradientSlice(g, this);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color bg = _checked ? Theme.AccentBg : (_hover ? Color.FromArgb(100, 84, 69) : Theme.SearchBg);
            Theme.FillRounded(g, r, Theme.S(16), bg);
            Theme.DrawRounded(g, r, Theme.S(16), _checked ? Theme.Accent : Theme.SearchBorder, 1);
            int knobD = Theme.S(16);
            int kx = Width - knobD - Theme.S(7);
            int ky = (Height - knobD) / 2;
            using (SolidBrush b = new SolidBrush(_checked ? Theme.Accent : Theme.TextMuted))
                g.FillEllipse(b, kx, ky, knobD, knobD);
            Color tc = _checked ? Color.White : Theme.TextSecondary;
            Theme.DrawText(g, Label, Theme.Cached(8.5f), tc, new Rectangle(Theme.S(12), 0, Width - Theme.S(30), Height), Theme.LeftFlags);
        }
    }

    public class SearchBox : Control
    {
        private TextBox _tb;
        public string Placeholder = "搜索昵称 / 地图";
        public event EventHandler ValueChanged;

        public SearchBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
            Cursor = Cursors.IBeam;
            _tb = new TextBox();
            _tb.BorderStyle = BorderStyle.None;
            _tb.BackColor = Theme.SearchBg;
            _tb.ForeColor = Theme.TextPrimary;
            _tb.Font = Theme.Cached(9.5f);
            _tb.TextChanged += delegate
            {
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            };
            _tb.GotFocus += delegate { Invalidate(); };
            _tb.LostFocus += delegate { Invalidate(); };
            Controls.Add(_tb);
        }

        public new string Text
        {
            get { return _tb.Text; }
            set { _tb.Text = value; }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            int h = _tb.PreferredHeight;
            _tb.SetBounds(Theme.S(38), Math.Max(0, (Height - h) / 2),
                Math.Max(Theme.S(20), Width - Theme.S(48)), h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.PaintGradientSlice(g, this);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRounded(g, r, Theme.S(12), Theme.SearchBg);
            Theme.DrawRounded(g, r, Theme.S(12), Theme.SearchBorder, 1);
            IconPainter.Draw(g, IconKind.Search,
                new Rectangle(Theme.S(13), (Height - Theme.S(15)) / 2, Theme.S(15), Theme.S(15)),
                Theme.TextSecondary, Theme.S(1.6));
            if (_tb.TextLength == 0 && !_tb.Focused)
            {
                Theme.DrawText(g, Placeholder, Theme.Cached(9f), Theme.TextMuted,
                    new Rectangle(Theme.S(38), 0, Width - Theme.S(48), Height), Theme.LeftFlags);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            _tb.Focus();
        }
    }

    public class InfoText : Control
    {
        public string Title = "";
        public string Sub = "";
        public float Progress = -1f;

        public InfoText()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            int pad = Theme.S(4);
            Theme.DrawText(g, Title, Theme.Cached(10f, FontStyle.Bold), Theme.TextPrimary,
                new Rectangle(pad, Theme.S(6), Width - pad * 2, Theme.S(22)), Theme.LeftFlags);
            Theme.DrawText(g, Sub, Theme.Cached(8.5f), Theme.TextMuted,
                new Rectangle(pad, Theme.S(30), Width - pad * 2, Theme.S(18)), Theme.LeftFlags);
            if (Progress >= 0f)
            {
                int barY = Height - Theme.S(9);
                Rectangle back = new Rectangle(pad, barY, Width - pad * 2, Theme.S(4));
                Theme.FillRounded(g, back, Theme.S(2), Theme.CardBgAlt);
                int w = (int)((Width - pad * 2) * Math.Min(1f, Math.Max(0f, Progress)));
                if (w > 3) Theme.FillRounded(g, new Rectangle(back.X, back.Y, w, back.Height), Theme.S(2), Theme.Accent);
            }
        }
    }

    // ---------------------------------------------------------------- lists

    public abstract class DarkScrollList : Control
    {
        protected readonly List<object> _rows = new List<object>();
        private int _selected = -1;
        private int _hover = -1;
        private int _scroll;
        private bool _thumbDragging;
        private int _thumbDragY;
        private int _thumbDragScroll;
        private int _lastClickIndex = -1;
        private DateTime _lastClickTime = DateTime.MinValue;

        public int RowHeight = Theme.S(46);
        public int HeaderHeight = Theme.S(26);
        public string EmptyText = "暂无数据";
        public bool AutoSelectFirst = true;
        public event EventHandler SelectionChanged;
        public event Action<object> RowDoubleClicked;
        public event Action<object> RowRightClicked;
        public event Action ScrollChanged;

        public int ScrollValue { get { return _scroll; } }

        public int VisibleFirstRow { get { return _scroll / Math.Max(1, RowHeight); } }

        public int VisibleLastRow
        {
            get
            {
                int viewH = Height - HeaderHeight;
                if (viewH <= 0) return VisibleFirstRow;
                int last = (_scroll + viewH) / Math.Max(1, RowHeight);
                return Math.Min(RowCount - 1, last);
            }
        }

        protected DarkScrollList()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
        }

        public int RowCount { get { return _rows.Count; } }

        public int SelectedIndex { get { return _selected; } set { SetSelected(value, true); } }

        public object SelectedRow { get { return GetRow(_selected); } }

        public object GetRow(int index)
        {
            if (index < 0 || index >= _rows.Count) return null;
            return _rows[index];
        }

        public void SetRows(IEnumerable<object> rows)
        {
            _rows.Clear();
            if (rows != null)
            {
                foreach (object o in rows) _rows.Add(o);
            }
            _scroll = 0;
            _hover = -1;
            _selected = (_rows.Count > 0 && AutoSelectFirst) ? 0 : -1;
            Invalidate();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }

        public int ScrollMax
        {
            get
            {
                int total = RowCount * RowHeight;
                int viewH = Height - HeaderHeight;
                return Math.Max(0, total - viewH);
            }
        }

        protected int ScrollBarWidth { get { return Theme.S(8); } }

        protected void SetSelected(int index, bool raise)
        {
            if (index < 0) index = -1;
            if (index >= RowCount) index = RowCount - 1;
            if (index == _selected) return;
            _selected = index;
            EnsureVisible(index);
            Invalidate();
            if (raise && SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }

        protected void ReplaceRowsKeepScroll(IEnumerable<object> rows)
        {
            int keep = _scroll;
            _rows.Clear();
            if (rows != null)
            {
                foreach (object o in rows) _rows.Add(o);
            }
            _hover = -1;
            _selected = -1;
            _scroll = Math.Max(0, Math.Min(ScrollMax, keep));
            Invalidate();
        }
        protected void SetScroll(int value)
        {
            int v = Math.Max(0, Math.Min(ScrollMax, value));
            if (v == _scroll) return;
            _scroll = v;
            Invalidate();
            if (ScrollChanged != null) ScrollChanged();
        }

        protected void EnsureVisible(int index)
        {
            if (index < 0) return;
            int top = index * RowHeight;
            int viewH = Height - HeaderHeight;
            if (top < _scroll) _scroll = top;
            else if (top + RowHeight > _scroll + viewH) _scroll = top + RowHeight - viewH;
            if (_scroll < 0) _scroll = 0;
            if (_scroll > ScrollMax) _scroll = ScrollMax;
        }

        protected int RowAtPoint(int y)
        {
            if (y < HeaderHeight) return -1;
            int idx = (y - HeaderHeight + _scroll) / Math.Max(1, RowHeight);
            if (idx < 0 || idx >= RowCount) return -1;
            return idx;
        }

        /// <summary>某一行的控件内坐标区域（考虑当前滚动位置）。</summary>
        protected Rectangle GetRowBounds(int index)
        {
            int first = _scroll / Math.Max(1, RowHeight);
            int y = HeaderHeight - (_scroll % Math.Max(1, RowHeight));
            int rowW = Width - ScrollBarWidth;
            return new Rectangle(0, y + (index - first) * RowHeight, rowW, RowHeight);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_scroll > ScrollMax) _scroll = ScrollMax;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            if (HeaderHeight > 0) PaintHeader(g);
            Rectangle view = new Rectangle(0, HeaderHeight, Width, Height - HeaderHeight);
            if (RowCount == 0)
            {
                Theme.DrawText(g, EmptyText, Theme.Cached(9f), Theme.TextMuted, view, Theme.CenterFlags);
                return;
            }
            g.SetClip(view);
            int first = _scroll / Math.Max(1, RowHeight);
            int y = HeaderHeight - (_scroll % Math.Max(1, RowHeight));
            int rowW = Width - ScrollBarWidth;
            for (int i = first; i < RowCount; i++)
            {
                if (y > Height) break;
                Rectangle r = new Rectangle(0, y, rowW, RowHeight);
                bool sel = (i == _selected);
                bool hov = (i == _hover);
                if (sel)
                {
                    using (SolidBrush b = new SolidBrush(Theme.RowSelected)) g.FillRectangle(b, r);
                }
                else if (hov)
                {
                    using (SolidBrush b = new SolidBrush(Theme.RowHover)) g.FillRectangle(b, r);
                }
                if (sel)
                {
                    using (SolidBrush b = new SolidBrush(Theme.Accent))
                        g.FillRectangle(b, new Rectangle(0, y + Theme.S(7), Theme.S(3), RowHeight - Theme.S(14)));
                }
                PaintRow(g, r, i, _rows[i], sel, hov);
                y += RowHeight;
            }
            g.ResetClip();
            PaintScroll(g);
        }

        private void PaintScroll(Graphics g)
        {
            int viewH = Height - HeaderHeight;
            if (ScrollMax <= 0 || viewH <= 0) return;
            int trackX = Width - Theme.S(6);
            int trackY = HeaderHeight + Theme.S(4);
            int trackH = viewH - Theme.S(8);
            int thumbH = ThumbHeight();
            int thumbY = trackY + (int)((long)(trackH - thumbH) * _scroll / Math.Max(1, ScrollMax));
            Theme.FillRounded(g, new Rectangle(trackX, trackY, Theme.S(3), trackH), Theme.S(2), Theme.ScrollTrack);
            Theme.FillRounded(g, new Rectangle(trackX, thumbY, Theme.S(3), thumbH), Theme.S(2), Theme.ScrollThumb);
        }

        private int ThumbHeight()
        {
            int viewH = Height - HeaderHeight;
            int total = RowCount * RowHeight;
            if (total <= viewH) return Math.Max(0, viewH);
            int h = (int)((long)viewH * viewH / total);
            return Math.Max(Theme.S(24), Math.Min(viewH, h));
        }

        private Rectangle ThumbHitRect()
        {
            if (ScrollMax <= 0) return Rectangle.Empty;
            int viewH = Height - HeaderHeight;
            int trackY = HeaderHeight + Theme.S(4);
            int trackH = viewH - Theme.S(8);
            int thumbH = ThumbHeight();
            int thumbY = trackY + (int)((long)(trackH - thumbH) * _scroll / Math.Max(1, ScrollMax));
            return new Rectangle(Width - Theme.S(12), thumbY - Theme.S(4), Theme.S(14), thumbH + Theme.S(8));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_thumbDragging)
            {
                int viewH = Height - HeaderHeight;
                int trackH = viewH - Theme.S(8);
                int thumbH = ThumbHeight();
                int range = Math.Max(1, trackH - thumbH);
                int delta = e.Y - _thumbDragY;
                SetScroll(_thumbDragScroll + (int)((long)delta * ScrollMax / range));
                return;
            }
            int idx = RowAtPoint(e.Y);
            if (idx != _hover)
            {
                _hover = idx;
                Cursor = idx >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button != MouseButtons.Left) return;
            Rectangle thumb = ThumbHitRect();
            if (!thumb.IsEmpty && thumb.Contains(e.Location))
            {
                _thumbDragging = true;
                _thumbDragY = e.Y;
                _thumbDragScroll = _scroll;
                return;
            }
            int idx = RowAtPoint(e.Y);
            if (idx >= 0)
            {
                bool doubleClick = (idx == _lastClickIndex)
                    && ((DateTime.Now - _lastClickTime).TotalMilliseconds <= SystemInformation.DoubleClickTime);
                _lastClickIndex = idx;
                _lastClickTime = DateTime.Now;
                SetSelected(idx, true);
                if (doubleClick && RowDoubleClicked != null)
                {
                    _lastClickIndex = -1;
                    RowDoubleClicked(_rows[idx]);
                }
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _thumbDragging = false;
            if (e.Button == MouseButtons.Right)
            {
                int idx = RowAtPoint(e.Y);
                if (idx >= 0)
                {
                    SetSelected(idx, true);
                    if (RowRightClicked != null) RowRightClicked(_rows[idx]);
                }
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            SetScroll(_scroll - (e.Delta > 0 ? Theme.S(60) : -Theme.S(60)));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = -1;
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Up || keyData == Keys.Down || keyData == Keys.PageUp
                || keyData == Keys.PageDown || keyData == Keys.Home || keyData == Keys.End) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int idx = _selected;
            int page = Math.Max(1, (Height - HeaderHeight) / Math.Max(1, RowHeight));
            if (e.KeyCode == Keys.Down) idx++;
            else if (e.KeyCode == Keys.Up) idx--;
            else if (e.KeyCode == Keys.PageDown) idx += page;
            else if (e.KeyCode == Keys.PageUp) idx -= page;
            else if (e.KeyCode == Keys.Home) idx = 0;
            else if (e.KeyCode == Keys.End) idx = RowCount - 1;
            else return;
            SetSelected(Math.Max(0, Math.Min(RowCount - 1, idx)), true);
            e.Handled = true;
        }

        protected void DrawChip(Graphics g, string text, Font font, Rectangle r, Color bg, Color fg)
        {
            Theme.FillRounded(g, r, Theme.S(10), bg);
            Theme.DrawText(g, text, font, fg, r, Theme.CenterFlags);
        }

        protected virtual void PaintHeader(Graphics g) { }

        protected abstract void PaintRow(Graphics g, Rectangle r, int index, object row, bool selected, bool hover);
    }

    public class BattleList : DarkScrollList
    {
        public BattleList()
        {
            RowHeight = Theme.S(46);
            HeaderHeight = Theme.S(26);
            EmptyText = "还没有扫描到回放";
        }

        private void Cols(int width, out int timeW, out int mapW, out int tankW, out int resW, out int chipW, out int gap)
        {
            gap = Theme.S(8);
            timeW = Theme.S(76);
            resW = Theme.S(34);
            chipW = Theme.S(58);
            int avail = width - ScrollBarWidth - Theme.S(24) - timeW - resW - chipW - gap * 4;
            if (avail < Theme.S(130)) avail = Theme.S(130);
            mapW = (int)(avail * 0.54);
            tankW = avail - mapW;
        }

        protected override void PaintHeader(Graphics g)
        {
            int timeW, mapW, tankW, resW, chipW, gap;
            Cols(Width, out timeW, out mapW, out tankW, out resW, out chipW, out gap);
            Font f = Theme.Cached(8.5f);
            int x = Theme.S(12);
            Theme.DrawText(g, "时间", f, Theme.TextMuted, new Rectangle(x, 0, timeW, HeaderHeight), Theme.LeftFlags);
            x += timeW + gap;
            Theme.DrawText(g, "地图", f, Theme.TextMuted, new Rectangle(x, 0, mapW, HeaderHeight), Theme.LeftFlags);
            x += mapW + gap;
            Theme.DrawText(g, "车辆", f, Theme.TextMuted, new Rectangle(x, 0, tankW, HeaderHeight), Theme.LeftFlags);
            x += tankW + gap;
            Theme.DrawText(g, "胜负", f, Theme.TextMuted, new Rectangle(x, 0, resW, HeaderHeight), Theme.CenterFlags);
            x += resW + gap;
            Theme.DrawText(g, "封号", f, Theme.TextMuted, new Rectangle(x, 0, chipW, HeaderHeight), Theme.CenterFlags);
        }

        protected override void PaintRow(Graphics g, Rectangle r, int index, object rowObj, bool selected, bool hover)
        {
            BattleRecord b = rowObj as BattleRecord;
            if (b == null) return;
            int timeW, mapW, tankW, resW, chipW, gap;
            Cols(r.Width, out timeW, out mapW, out tankW, out resW, out chipW, out gap);
            int x = Theme.S(12);
            Theme.DrawText(g, b.TimeText, Theme.Cached(8.5f), Theme.TextMuted, new Rectangle(x, r.Y, timeW, r.Height), Theme.LeftFlags);
            x += timeW + gap;
            Color mapColor = b.BannedCount > 0 ? Theme.TextPrimary : Color.FromArgb(206, 208, 216);
            Theme.DrawText(g, b.MapDisplay, Theme.Cached(9.5f), mapColor, new Rectangle(x, r.Y, mapW, r.Height), Theme.LeftFlags);
            x += mapW + gap;
            string tank = b.RecorderTank;
            Theme.DrawText(g, string.IsNullOrEmpty(tank) ? "—" : tank, Theme.Cached(8f), Theme.TextSecondary,
                new Rectangle(x, r.Y, tankW, r.Height), Theme.LeftFlags);
            x += tankW + gap;
            Color rc = b.Result == "胜利" ? Theme.Friendly : (b.Result == "失败" ? Theme.Enemy : Theme.TextMuted);
            string rt = b.Result == "胜利" ? "胜" : (b.Result == "失败" ? "负" : "—");
            Theme.DrawText(g, rt, Theme.Cached(9f), rc, new Rectangle(x, r.Y, resW, r.Height), Theme.CenterFlags);
            x += resW + gap;
            if (b.BannedCount > 0)
            {
                DrawChip(g, "封号 " + b.BannedCount, Theme.Cached(8f),
                    new Rectangle(x, r.Y + (r.Height - Theme.S(20)) / 2, chipW, Theme.S(20)),
                    Theme.DangerBg, Theme.DangerText);
            }
            else
            {
                Theme.DrawText(g, "—", Theme.Cached(8.5f), Theme.TextMuted, new Rectangle(x, r.Y, chipW, r.Height), Theme.CenterFlags);
            }
        }
    }

    public class TeamList : DarkScrollList
    {
        public TeamList()
        {
            RowHeight = Theme.S(40);
            HeaderHeight = Theme.S(26);
            EmptyText = "本场没有玩家数据";
            AutoSelectFirst = false;
        }

        private void Cols(int width, out int nameW, out int acctW, out int reasonW, out int tankW, out int clanW, out int powerW, out int cntW, out int gap)
        {
            gap = Theme.S(10);
            acctW = Theme.S(108);
            powerW = Theme.S(92);
            cntW = Theme.S(66);
            int avail = width - ScrollBarWidth - Theme.S(24) - acctW - powerW - cntW - gap * 6;
            if (avail < Theme.S(220)) avail = Theme.S(220);
            nameW = (int)(avail * 1.10 / 4.35);
            reasonW = (int)(avail * 1.50 / 4.35);
            tankW = (int)(avail * 1.00 / 4.35);
            clanW = avail - nameW - reasonW - tankW;
            if (clanW < Theme.S(56))
            {
                int deficit = Theme.S(56) - clanW;
                clanW = Theme.S(56);
                tankW = Math.Max(Theme.S(70), tankW - deficit);
            }
        }

        public event Action<PlayerEntry, Point> PowerHover;
        public event Action PowerLeave;
        private int _powerHoverRow = -1;

        private int PowerColumnLeft()
        {
            int nameW, acctW, reasonW, tankW, clanW, powerW, cntW, gap;
            Cols(Width, out nameW, out acctW, out reasonW, out tankW, out clanW, out powerW, out cntW, out gap);
            return Theme.S(12) + nameW + gap + acctW + gap + reasonW + gap + tankW + gap + clanW + gap;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = RowAtPoint(e.Y);
            int left = PowerColumnLeft();
            bool on = idx >= 0;
            if (on)
            {
                PlayerEntry p = GetRow(idx) as PlayerEntry;
                if (p != null && PowerHover != null)
                {
                    _powerHoverRow = idx;
                    PowerHover(p, PointToScreen(new Point(e.X + Theme.S(16), e.Y + Theme.S(12))));
                }
            }
            else if (_powerHoverRow >= 0)
            {
                _powerHoverRow = -1;
                if (PowerLeave != null) PowerLeave();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_powerHoverRow >= 0)
            {
                _powerHoverRow = -1;
                if (PowerLeave != null) PowerLeave();
            }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (_powerHoverRow >= 0)
            {
                _powerHoverRow = -1;
                if (PowerLeave != null) PowerLeave();
            }
            base.OnMouseWheel(e);
        }

        protected override void PaintHeader(Graphics g)
        {
            int nameW, acctW, reasonW, tankW, clanW, powerW, cntW, gap;
            Cols(Width, out nameW, out acctW, out reasonW, out tankW, out clanW, out powerW, out cntW, out gap);
            Font f = Theme.Cached(8.5f);
            int x = Theme.S(12);
            Theme.DrawText(g, "昵称", f, Theme.TextMuted, new Rectangle(x, 0, nameW, HeaderHeight), Theme.LeftFlags); x += nameW + gap;
            Theme.DrawText(g, "账号ID", f, Theme.TextMuted, new Rectangle(x, 0, acctW, HeaderHeight), Theme.LeftFlags); x += acctW + gap;
            Theme.DrawText(g, "封禁原因", f, Theme.TextMuted, new Rectangle(x, 0, reasonW, HeaderHeight), Theme.LeftFlags); x += reasonW + gap;
            Theme.DrawText(g, "车辆", f, Theme.TextMuted, new Rectangle(x, 0, tankW, HeaderHeight), Theme.LeftFlags); x += tankW + gap;
            Theme.DrawText(g, "军团", f, Theme.TextMuted, new Rectangle(x, 0, clanW, HeaderHeight), Theme.LeftFlags); x += clanW + gap;
            Theme.DrawText(g, "封禁日期", f, Theme.TextMuted, new Rectangle(x, 0, powerW, HeaderHeight), Theme.LeftFlags); x += powerW + gap;
            Theme.DrawText(g, "历史封禁数", f, Theme.TextMuted,
                new Rectangle(x, 0, Math.Max(cntW, Width - x - Theme.S(8)), HeaderHeight), Theme.RightFlags);
        }

        protected override void PaintRow(Graphics g, Rectangle r, int index, object rowObj, bool selected, bool hover)
        {
            PlayerEntry p = rowObj as PlayerEntry;
            if (p == null) return;
            int nameW, acctW, reasonW, tankW, clanW, powerW, cntW, gap;
            Cols(r.Width, out nameW, out acctW, out reasonW, out tankW, out clanW, out powerW, out cntW, out gap);
            int x = Theme.S(12);
            if (p.IsSelf)
            {
                // 自己那一行：淡红底 + 左侧红色竖条，方便一眼定位
                using (SolidBrush b = new SolidBrush(Color.FromArgb(46, Theme.Accent)))
                    g.FillRectangle(b, r);
                using (SolidBrush b = new SolidBrush(Theme.Accent))
                    g.FillRectangle(b, new Rectangle(0, r.Y + Theme.S(4), Theme.S(4), r.Height - Theme.S(8)));
            }
            if (p.Banned)
            {
                using (SolidBrush b = new SolidBrush(Theme.Danger))
                    g.FillRectangle(b, new Rectangle(p.IsSelf ? Theme.S(4) : 0, r.Y + Theme.S(8), Theme.S(3), r.Height - Theme.S(16)));
            }
            Font f = Theme.Cached(9f);
            Color nameColor = p.Banned ? Theme.DangerText : (p.IsSelf ? Theme.Accent : Theme.TextPrimary);
            Font nameFont = p.IsSelf ? Theme.Cached(9.5f, FontStyle.Bold) : f;
            int nameAvail = nameW;
            if (p.IsSelf)
            {
                // 昵称前加红色「我」小标签，确保一眼看到自己
                Rectangle me = new Rectangle(Theme.S(12), r.Y + (r.Height - Theme.S(18)) / 2, Theme.S(20), Theme.S(18));
                Theme.FillRounded(g, me, Theme.S(4), Theme.Accent);
                Theme.DrawText(g, "我", Theme.Cached(8f, FontStyle.Bold), Color.White, me, Theme.CenterFlags);
                x += Theme.S(26);
                nameAvail = Math.Max(Theme.S(20), nameW - Theme.S(26));
            }
            Theme.DrawText(g, p.Name, nameFont, nameColor, new Rectangle(x, r.Y, nameAvail, r.Height), Theme.LeftFlags);
            x = Theme.S(12) + nameW + gap;
            Theme.DrawText(g, string.IsNullOrEmpty(p.AccountId) ? "—" : p.AccountId,
                Theme.Cached(8.5f), Theme.TextMuted, new Rectangle(x, r.Y, acctW, r.Height), Theme.LeftFlags);
            x += acctW + gap;
            if (p.Banned)
            {
                string reason = p.Ban.Reason == null ? "" : p.Ban.Reason;
                string when = "";
                if (!string.IsNullOrEmpty(p.Ban.Day) || !string.IsNullOrEmpty(p.Ban.Duration))
                {
                    when = "(" + (p.Ban.Duration == null ? "" : p.Ban.Duration)
                        + (string.IsNullOrEmpty(p.Ban.Day) ? "" : ", " + p.Ban.Day) + ")";
                }
                string text = string.Format("违规{0}次；{1}{2}", p.Ban.Count, reason, when);
                Theme.DrawText(g, text, Theme.Cached(8.5f), Theme.DangerText,
                    new Rectangle(x, r.Y, reasonW, r.Height), Theme.LeftFlags);
            }
            else
            {
                Theme.DrawText(g, "无违规", Theme.Cached(8.5f), Theme.Friendly,
                    new Rectangle(x, r.Y, reasonW, r.Height), Theme.LeftFlags);
            }
            x += reasonW + gap;
            Theme.DrawText(g, string.IsNullOrEmpty(p.Tank) ? "—" : p.Tank, Theme.Cached(8.5f),
                p.Banned ? Color.FromArgb(236, 190, 190) : Theme.TextSecondary,
                new Rectangle(x, r.Y, tankW, r.Height), Theme.LeftFlags);
            x += tankW + gap;
            Theme.DrawText(g, string.IsNullOrEmpty(p.Clan) ? "—" : p.Clan, Theme.Cached(8.5f),
                p.Banned ? Theme.DangerText : Theme.TextSecondary,
                new Rectangle(x, r.Y, clanW, r.Height), Theme.LeftFlags);
            x += clanW + gap;
            string banDay = (p.Banned && p.Ban != null && !string.IsNullOrEmpty(p.Ban.Day)) ? p.Ban.Day : "—";
            Theme.DrawText(g, banDay, Theme.Cached(8.5f), p.Banned ? Theme.DangerText : Theme.TextMuted,
                new Rectangle(x, r.Y, powerW, r.Height), Theme.LeftFlags);
            x += powerW + gap;
            int cnt = p.Banned ? p.Ban.Count : 0;
            Theme.DrawText(g, cnt.ToString(), Theme.Cached(8.5f),
                cnt > 0 ? Theme.DangerText : Theme.TextMuted,
                new Rectangle(r.Width - ScrollBarWidth - Theme.S(14) - cntW, r.Y, cntW, r.Height), Theme.RightFlags);
        }
    }

    /// <summary>左侧栏：Logo、标题、统计信息（导航按钮作为子控件由主窗口摆放）。</summary>
    public class SidePanel : Panel
    {
        public string Title = "WOT战绩查询器";
        public string Subtitle = "Tank Statistics Viewer";
        public string[] StatLabels = new string[0];
        public string[] StatValues = new string[0];
        public string StatusText = "";
        public bool StatusWarn;
        public string Version = "";
        public int NavEndY = 0;

        public SidePanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.SidebarBg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.PaintFrosted(g, this, 0, Theme.SidebarTint, 228, false);
            using (Pen p = new Pen(Color.FromArgb(46, 255, 255, 255))) g.DrawLine(p, Width - 1, 0, Width - 1, Height);

            Rectangle logo = new Rectangle(Theme.S(18), Theme.S(18), Theme.S(44), Theme.S(44));
            using (GraphicsPath path = Theme.RoundedRect(logo, Theme.S(12)))
            using (LinearGradientBrush b = new LinearGradientBrush(logo, Theme.Accent, Theme.AccentDark, LinearGradientMode.ForwardDiagonal))
                g.FillPath(b, path);
            IconPainter.Draw(g, IconKind.Scan,
                new Rectangle(logo.X + Theme.S(11), logo.Y + Theme.S(11), Theme.S(22), Theme.S(22)), Color.White, Theme.S(1.9));

            Theme.DrawText(g, Title, Theme.Cached(11f, FontStyle.Bold), Theme.TextPrimary,
                new Rectangle(Theme.S(74), Theme.S(20), Width - Theme.S(84), Theme.S(22)), Theme.LeftFlags);
            Theme.DrawText(g, Subtitle, Theme.Cached(8f), Theme.TextMuted,
                new Rectangle(Theme.S(75), Theme.S(42), Width - Theme.S(85), Theme.S(18)), Theme.LeftFlags);

            int y = NavEndY + Theme.S(14);
            using (Pen p = new Pen(Color.FromArgb(34, 255, 255, 255))) g.DrawLine(p, Theme.S(20), y, Width - Theme.S(20), y);
            Theme.DrawText(g, "统计", Theme.Cached(8.5f), Theme.TextMuted,
                new Rectangle(Theme.S(20), y + Theme.S(6), Width - Theme.S(40), Theme.S(20)), Theme.LeftFlags);
            int ry = y + Theme.S(32);
            for (int i = 0; i < StatLabels.Length; i++)
            {
                Theme.DrawText(g, StatLabels[i], Theme.Cached(8f), Theme.TextMuted,
                    new Rectangle(Theme.S(20), ry, Width - Theme.S(40), Theme.S(18)), Theme.LeftFlags);
                Theme.DrawText(g, StatValues[i], Theme.Cached(9.5f, FontStyle.Bold), Theme.TextPrimary,
                    new Rectangle(Theme.S(20), ry + Theme.S(14), Width - Theme.S(40), Theme.S(20)), Theme.LeftFlags);
                ry += Theme.S(36);
            }
            if (!string.IsNullOrEmpty(StatusText))
            {
                int statusBottom = Version.Length > 0 ? Theme.S(30) : Theme.S(14);
                Rectangle sr = new Rectangle(Theme.S(20), Height - statusBottom - Theme.S(40), Width - Theme.S(40), Theme.S(40));
                Theme.DrawText(g, StatusText, Theme.Cached(8f), StatusWarn ? Theme.DangerText : Theme.TextMuted, sr,
                    TextFormatFlags.Left | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            }
            if (Version.Length > 0)
            {
                Theme.DrawText(g, Version, Theme.Cached(7.5f), Theme.TextMuted,
                    new Rectangle(Theme.S(20), Height - Theme.S(28), Width - Theme.S(40), Theme.S(18)), Theme.LeftFlags);
            }
        }
    }

    /// <summary>侧栏导航按钮（图标 + 文字，参考网易云左侧菜单）。</summary>
    public class NavButton : Control
    {
        public IconKind Icon = IconKind.Refresh;
        public string Label = "";
        public bool Active;
        private bool _hover;

        public NavButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.SidebarBg;
            Height = Theme.S(40);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.PaintFrosted(g, this, 0, Theme.SidebarTint, 240, false);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (Active)
            {
                Theme.FillRounded(g, r, Theme.S(8), Theme.Accent);
            }
            else if (_hover)
            {
                Theme.FillRounded(g, r, Theme.S(8), Color.FromArgb(150, 26, 26, 26));
            }
            Color ic = Active ? Color.White : (_hover ? Theme.TextPrimary : Theme.TextSecondary);
            IconPainter.Draw(g, Icon,
                new Rectangle(Theme.S(14), (Height - Theme.S(16)) / 2, Theme.S(16), Theme.S(16)), ic, Theme.S(1.7));
            Color tc = Active ? Color.White : Theme.TextSecondary;
            Theme.DrawText(g, Label, Theme.Cached(9.5f, Active ? FontStyle.Bold : FontStyle.Regular), tc,
                new Rectangle(Theme.S(40), 0, Width - Theme.S(48), Height), Theme.LeftFlags);
        }
    }

    /// <summary>顶部右侧统计文字（画在渐变背景上）。</summary>
    public class StatsTop : Control
    {
        public string Line1 = "";
        public string Line2 = "";

        public StatsTop()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.WindowBg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.PaintGradientSlice(g, this);
            int h = Height / 2;
            Theme.DrawText(g, Line1, Theme.Cached(9.5f, FontStyle.Bold), Theme.TextPrimary,
                new Rectangle(0, 0, Width, h), Theme.RightFlags);
            Theme.DrawText(g, Line2, Theme.Cached(8.5f), Theme.TextSecondary,
                new Rectangle(0, h, Width, Height - h), Theme.RightFlags);
        }
    }

    /// <summary>底部信息条左侧的“封面”方块。</summary>
    public class CoverBox : Control
    {
        public string Caption = "";
        public Image Thumb;

        public CoverBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (Thumb != null)
            {
                GraphicsState state = g.Save();
                try
                {
                    using (GraphicsPath p = Theme.RoundedRect(r, Theme.S(8)))
                    {
                        g.SetClip(p);
                        float sw = Thumb.Width;
                        float sh = Thumb.Height;
                        float scale = Math.Max((float)Width / sw, (float)Height / sh);
                        float dw = sw * scale;
                        float dh = sh * scale;
                        g.DrawImage(Thumb, (Width - dw) / 2f, (Height - dh) / 2f, dw, dh);
                    }
                }
                finally
                {
                    g.Restore(state);
                }
                Theme.DrawRounded(g, r, Theme.S(8), Color.FromArgb(70, 70, 70), 1);
                return;
            }
            using (GraphicsPath p = Theme.RoundedRect(r, Theme.S(10)))
            using (LinearGradientBrush b = new LinearGradientBrush(r, Theme.Accent, Theme.AccentDark, LinearGradientMode.ForwardDiagonal))
                g.FillPath(b, p);
            Theme.DrawText(g, Caption, Theme.Cached(13f, FontStyle.Bold), Color.White, r, Theme.CenterFlags);
        }
    }

    /// <summary>圆形头像（玩家信息弹窗）。</summary>
    public class AvatarCircle : Control
    {
        public string Caption = "";

        public AvatarCircle()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.WindowBg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (LinearGradientBrush b = new LinearGradientBrush(r, Theme.Accent, Theme.AccentDark, LinearGradientMode.ForwardDiagonal))
                g.FillEllipse(b, r);
            Theme.DrawText(g, Caption, Theme.Cached(22f, FontStyle.Bold), Color.White, r, Theme.CenterFlags);
        }
    }

    /// <summary>圆角标签（封号 / 未封号等状态）。</summary>
    public class ChipControl : Control
    {
        public Color ChipBack = Theme.DangerBg;
        public Color ChipFore = Theme.DangerText;

        public ChipControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.WindowBg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRounded(g, r, Theme.S(12), ChipBack);
            Theme.DrawText(g, Text, Theme.Cached(8.5f), ChipFore, r, Theme.CenterFlags);
        }
    }

    /// <summary>“标签 - 值”两列信息表（玩家信息弹窗）。</summary>
    /// <summary>封禁批次名单列表：最新批次显示 昵称/军团/效率/原因/时长/日期；老批次只显示 昵称/原因/时长/日期。</summary>
    public class BanBatchList : DarkScrollList
    {
        public bool ShowExtra = true;

        public BanBatchList()
        {
            RowHeight = Theme.S(30);
            HeaderHeight = Theme.S(26);
            AutoSelectFirst = false;
            EmptyText = "没有该批次的名单数据";
        }

        private void Cols(int width, out int nameW, out int clanW, out int powerW, out int reasonW, out int durW, out int dayW, out int gap)
        {
            gap = Theme.S(8);
            if (ShowExtra)
            {
                clanW = Theme.S(96);
                powerW = Theme.S(56);
                durW = Theme.S(72);
                dayW = Theme.S(92);
                int avail = width - ScrollBarWidth - Theme.S(24) - clanW - powerW - durW - dayW - gap * 5;
                if (avail < Theme.S(220)) avail = Theme.S(220);
                nameW = (int)(avail * 1.25 / 2.25);
                reasonW = avail - nameW;
            }
            else
            {
                clanW = 0;
                powerW = 0;
                durW = Theme.S(90);
                dayW = Theme.S(100);
                int avail = width - ScrollBarWidth - Theme.S(24) - durW - dayW - gap * 3;
                if (avail < Theme.S(220)) avail = Theme.S(220);
                nameW = (int)(avail * 1.15 / 2.15);
                reasonW = avail - nameW;
            }
        }

        protected override void PaintHeader(Graphics g)
        {
            int nameW, clanW, powerW, reasonW, durW, dayW, gap;
            Cols(Width, out nameW, out clanW, out powerW, out reasonW, out durW, out dayW, out gap);
            Font f = Theme.Cached(8.5f);
            int x = Theme.S(12);
            Theme.DrawText(g, "昵称", f, Theme.TextMuted, new Rectangle(x, 0, nameW, HeaderHeight), Theme.LeftFlags); x += nameW + gap;
            if (ShowExtra)
            {
                Theme.DrawText(g, "军团", f, Theme.TextMuted, new Rectangle(x, 0, clanW, HeaderHeight), Theme.LeftFlags); x += clanW + gap;
                Theme.DrawText(g, "效率", f, Theme.TextMuted, new Rectangle(x, 0, powerW, HeaderHeight), Theme.LeftFlags); x += powerW + gap;
            }
            Theme.DrawText(g, "封禁原因", f, Theme.TextMuted, new Rectangle(x, 0, reasonW, HeaderHeight), Theme.LeftFlags); x += reasonW + gap;
            Theme.DrawText(g, "封禁时长", f, Theme.TextMuted, new Rectangle(x, 0, durW, HeaderHeight), Theme.LeftFlags); x += durW + gap;
            Theme.DrawText(g, "封禁日期", f, Theme.TextMuted, new Rectangle(x, 0, dayW, HeaderHeight), Theme.LeftFlags);
        }

        public void ReorderRows(IEnumerable<object> rows)
        {
            ReplaceRowsKeepScroll(rows);
        }

        protected override void PaintRow(Graphics g, Rectangle r, int index, object rowObj, bool selected, bool hover)
        {
            BanRow row = rowObj as BanRow;
            if (row == null || row.Ban == null) return;
            BanInfo b = row.Ban;
            int nameW, clanW, powerW, reasonW, durW, dayW, gap;
            Cols(r.Width, out nameW, out clanW, out powerW, out reasonW, out durW, out dayW, out gap);
            int x = Theme.S(12);
            Theme.DrawText(g, b.Nickname, Theme.Cached(9f), Theme.TextPrimary, new Rectangle(x, r.Y, nameW, r.Height), Theme.LeftFlags); x += nameW + gap;
            if (ShowExtra)
            {
                Theme.DrawText(g, string.IsNullOrEmpty(row.Clan) ? "—" : row.Clan, Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, clanW, r.Height), Theme.LeftFlags); x += clanW + gap;
                Theme.DrawText(g, row.OujPower >= 0 ? row.OujPower.ToString() : (row.OujLoading ? "…" : row.PowerText),
                    Theme.Cached(8.5f),
                    row.OujPower >= 0 ? Theme.Accent : (row.OujLoading ? Theme.TextMuted : Theme.TextMuted),
                    new Rectangle(x, r.Y, powerW, r.Height), Theme.LeftFlags); x += powerW + gap;
            }
            Theme.DrawText(g, b.Reason == null ? "—" : b.Reason, Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, reasonW, r.Height), Theme.LeftFlags); x += reasonW + gap;
            Theme.DrawText(g, b.Duration == null ? "—" : b.Duration, Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, durW, r.Height), Theme.LeftFlags); x += durW + gap;
            Theme.DrawText(g, b.Day == null ? "—" : b.Day, Theme.Cached(8.5f), Theme.TextMuted, new Rectangle(x, r.Y, dayW, r.Height), Theme.LeftFlags);
        }
    }

    /// <summary>军团成员列表（昵称 / 账号ID / 战斗力 / 出现场次），数据来自本机回放统计。</summary>
    public class ClanMemberList : DarkScrollList
    {
        public ClanMemberList()
        {
            RowHeight = Theme.S(30);
            HeaderHeight = Theme.S(26);
            AutoSelectFirst = false;
            EmptyText = "本机回放里没有遇到过该军团的成员";
        }

        private void Cols(int width, out int nameW, out int acctW, out int powerW, out int cntW, out int gap)
        {
            gap = Theme.S(10);
            acctW = Theme.S(110);
            powerW = Theme.S(66);
            cntW = Theme.S(80);
            nameW = Math.Max(Theme.S(160), width - ScrollBarWidth - Theme.S(24) - acctW - powerW - cntW - gap * 3);
        }

        protected override void PaintHeader(Graphics g)
        {
            int nameW, acctW, powerW, cntW, gap;
            Cols(Width, out nameW, out acctW, out powerW, out cntW, out gap);
            Font f = Theme.Cached(8.5f);
            int x = Theme.S(12);
            Theme.DrawText(g, "昵称", f, Theme.TextMuted, new Rectangle(x, 0, nameW, HeaderHeight), Theme.LeftFlags); x += nameW + gap;
            Theme.DrawText(g, "账号ID", f, Theme.TextMuted, new Rectangle(x, 0, acctW, HeaderHeight), Theme.LeftFlags); x += acctW + gap;
            Theme.DrawText(g, "效率", f, Theme.TextMuted, new Rectangle(x, 0, powerW, HeaderHeight), Theme.LeftFlags); x += powerW + gap;
            Theme.DrawText(g, "出现场次", f, Theme.TextMuted, new Rectangle(x, 0, cntW, HeaderHeight), Theme.LeftFlags);
        }

        protected override void PaintRow(Graphics g, Rectangle r, int index, object rowObj, bool selected, bool hover)
        {
            ClanMember m = rowObj as ClanMember;
            if (m == null) return;
            int nameW, acctW, powerW, cntW, gap;
            Cols(r.Width, out nameW, out acctW, out powerW, out cntW, out gap);
            int x = Theme.S(12);
            Theme.DrawText(g, m.Name, Theme.Cached(9f), Theme.TextPrimary, new Rectangle(x, r.Y, nameW, r.Height), Theme.LeftFlags); x += nameW + gap;
            Theme.DrawText(g, string.IsNullOrEmpty(m.AccountId) ? "—" : m.AccountId, Theme.Cached(8.5f), Theme.TextMuted, new Rectangle(x, r.Y, acctW, r.Height), Theme.LeftFlags); x += acctW + gap;
            Theme.DrawText(g, m.PowerText, Theme.Cached(8.5f), m.Power < 0 ? Theme.TextMuted : Theme.Accent, new Rectangle(x, r.Y, powerW, r.Height), Theme.LeftFlags); x += powerW + gap;
            Theme.DrawText(g, m.Battles + " 场", Theme.Cached(8.5f), Theme.TextMuted, new Rectangle(x, r.Y, cntW, r.Height), Theme.LeftFlags);
        }
    }

    /// <summary>盒子效率预览列表。</summary>
    public class BoxPowerList : DarkScrollList
    {
        public BoxPowerList()
        {
            RowHeight = Theme.S(32);
            HeaderHeight = Theme.S(28);
            AutoSelectFirst = false;
            EmptyText = "没有可计算的玩家数据";
        }

        private void Cols(int width, out int nameW, out int tankW, out int tierW, out int clsW, out int dmgW,
            out int assistW, out int spotW, out int resW, out int capW, out int scoreW, out int gap)
        {
            gap = Theme.S(8);
            int avail = width - ScrollBarWidth - Theme.S(24) - gap * 9;
            if (avail < Theme.S(500)) avail = Theme.S(500);
            double sum = 1.15 + 1.05 + 0.45 + 0.65 + 0.65 + 0.65 + 0.50 + 0.70 + 0.70 + 0.75;
            nameW = (int)(avail * 1.15 / sum);
            tankW = (int)(avail * 1.05 / sum);
            tierW = (int)(avail * 0.45 / sum);
            clsW = (int)(avail * 0.65 / sum);
            dmgW = (int)(avail * 0.65 / sum);
            assistW = (int)(avail * 0.65 / sum);
            spotW = (int)(avail * 0.50 / sum);
            resW = (int)(avail * 0.70 / sum);
            capW = (int)(avail * 0.70 / sum);
            scoreW = (int)(avail * 0.75 / sum);
        }

        protected override void PaintHeader(Graphics g)
        {
            int nameW, tankW, tierW, clsW, dmgW, assistW, spotW, resW, capW, scoreW, gap;
            Cols(Width, out nameW, out tankW, out tierW, out clsW, out dmgW, out assistW, out spotW, out resW, out capW, out scoreW, out gap);
            Font f = Theme.Cached(8.5f);
            int x = Theme.S(12);
            Theme.DrawText(g, "昵称", f, Theme.TextMuted, new Rectangle(x, 0, nameW, HeaderHeight), Theme.LeftFlags); x += nameW + gap;
            Theme.DrawText(g, "车辆", f, Theme.TextMuted, new Rectangle(x, 0, tankW, HeaderHeight), Theme.LeftFlags); x += tankW + gap;
            Theme.DrawText(g, "等级", f, Theme.TextMuted, new Rectangle(x, 0, tierW, HeaderHeight), Theme.LeftFlags); x += tierW + gap;
            Theme.DrawText(g, "车型", f, Theme.TextMuted, new Rectangle(x, 0, clsW, HeaderHeight), Theme.LeftFlags); x += clsW + gap;
            Theme.DrawText(g, "伤害", f, Theme.TextMuted, new Rectangle(x, 0, dmgW, HeaderHeight), Theme.LeftFlags); x += dmgW + gap;
            Theme.DrawText(g, "助攻", f, Theme.TextMuted, new Rectangle(x, 0, assistW, HeaderHeight), Theme.LeftFlags); x += assistW + gap;
            Theme.DrawText(g, "发现", f, Theme.TextMuted, new Rectangle(x, 0, spotW, HeaderHeight), Theme.LeftFlags); x += spotW + gap;
            Theme.DrawText(g, "承伤分", f, Theme.TextMuted, new Rectangle(x, 0, resW, HeaderHeight), Theme.LeftFlags); x += resW + gap;
            Theme.DrawText(g, "占/防", f, Theme.TextMuted, new Rectangle(x, 0, capW, HeaderHeight), Theme.LeftFlags); x += capW + gap;
            Theme.DrawText(g, "盒效率", f, Theme.TextMuted, new Rectangle(x, 0, scoreW, HeaderHeight), Theme.LeftFlags);
        }

        protected override void PaintRow(Graphics g, Rectangle r, int index, object rowObj, bool selected, bool hover)
        {
            BoxRow row = rowObj as BoxRow;
            if (row == null || row.Player == null) return;
            PlayerEntry p = row.Player;
            BattleStats st = p.Stats;
            int nameW, tankW, tierW, clsW, dmgW, assistW, spotW, resW, capW, scoreW, gap;
            Cols(r.Width, out nameW, out tankW, out tierW, out clsW, out dmgW, out assistW, out spotW, out resW, out capW, out scoreW, out gap);
            int x = Theme.S(12);
            Color nc = p.Banned ? Theme.DangerText : Theme.TextPrimary;
            Theme.DrawText(g, p.Name, Theme.Cached(9f), nc, new Rectangle(x, r.Y, nameW, r.Height), Theme.LeftFlags); x += nameW + gap;
            Theme.DrawText(g, string.IsNullOrEmpty(p.Tank) ? "—" : p.Tank, Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, tankW, r.Height), Theme.LeftFlags); x += tankW + gap;
            Theme.DrawText(g, row.Tier > 0 ? row.Tier.ToString() : "?", Theme.Cached(8.5f), Theme.TextMuted, new Rectangle(x, r.Y, tierW, r.Height), Theme.LeftFlags); x += tierW + gap;
            Theme.DrawText(g, string.IsNullOrEmpty(row.ClassCode) ? "?" : BoxClassName(row.ClassCode), Theme.Cached(8.5f), Theme.TextMuted, new Rectangle(x, r.Y, clsW, r.Height), Theme.LeftFlags); x += clsW + gap;
            if (row.Result != null && row.Result.Ok)
            {
                Theme.DrawText(g, st == null ? "—" : st.DamageDealt.ToString(), Theme.Cached(8.5f), Theme.TextPrimary, new Rectangle(x, r.Y, dmgW, r.Height), Theme.LeftFlags); x += dmgW + gap;
                Theme.DrawText(g, st == null ? "—" : st.AssistedDamage.ToString(), Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, assistW, r.Height), Theme.LeftFlags); x += assistW + gap;
                Theme.DrawText(g, st == null ? "—" : st.Spotted.ToString(), Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, spotW, r.Height), Theme.LeftFlags); x += spotW + gap;
                Theme.DrawText(g, Math.Round(row.Result.ResistanceScore).ToString(), Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, resW, r.Height), Theme.LeftFlags); x += resW + gap;
                Theme.DrawText(g, st == null ? "—" : (st.CapturePoints + "/" + st.DefensePoints), Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, capW, r.Height), Theme.LeftFlags); x += capW + gap;
                Color sc = row.Result.Capped ? Theme.DangerText : Theme.Accent;
                Theme.DrawText(g, row.Result.ListScore.ToString(), Theme.Cached(9f, FontStyle.Bold), sc, new Rectangle(x, r.Y, scoreW, r.Height), Theme.LeftFlags);
            }
            else
            {
                string msg = row.Result == null ? "查询中…" : ("— " + (row.Result.Error ?? ""));
                Theme.DrawText(g, msg, Theme.Cached(8.5f), Theme.TextMuted, new Rectangle(x, r.Y, r.Width - x - Theme.S(12), r.Height), Theme.LeftFlags);
            }
        }

        private static string BoxClassName(string code)
        {
            switch (code)
            {
                case "LT": return "轻坦";
                case "MT": return "中坦";
                case "HT": return "重坦";
                case "TD": return "坦歼";
                case "SPG": return "火炮";
                default: return code;
            }
        }
    }
    /// <summary>统计卡片（标题小字 + 数值大字）。</summary>
    public class StatCard : Control
    {
        public string Title = "";
        private string _value = "—";
        public string Value
        {
            get { return _value; }
            set { _value = value; Invalidate(); }
        }
        public Color ValueColor = Theme.TextPrimary;
        public bool Clickable;
        public event Action Clicked;

        public StatCard()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.WindowBg;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Cursor = Clickable ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (Clickable && e.Button == MouseButtons.Left && Clicked != null) Clicked();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            Theme.FillRounded(g, r, Theme.S(8), Theme.CardBg);
            Theme.DrawRounded(g, r, Theme.S(8), Theme.CardBorder, 1);
            Theme.DrawText(g, Title, Theme.Cached(8.5f), Theme.TextMuted,
                new Rectangle(Theme.S(12), Theme.S(8), Width - Theme.S(24), Theme.S(18)), Theme.LeftFlags);
            Theme.DrawText(g, Value, Theme.Cached(15f, FontStyle.Bold), ValueColor,
                new Rectangle(Theme.S(12), Theme.S(28), Width - Theme.S(24), Theme.S(30)), Theme.LeftFlags);
        }
    }

    /// <summary>封禁名单统计列表（玩家/军团/同场次数/敌方/队友/首次/最近/封禁日期/原因）。</summary>
    public class BanStatsList : DarkScrollList
    {
        public event Action<BanStatRow> PlayerClicked;

        public BanStatsList()
        {
            RowHeight = Theme.S(34);
            HeaderHeight = Theme.S(28);
            AutoSelectFirst = false;
            EmptyText = "没有找到匹配的封禁玩家";
        }

        private void Cols(int width, out int nameW, out int clanW, out int totalW, out int enemyW, out int allyW,
            out int firstW, out int lastW, out int banW, out int reasonW, out int gap)
        {
            gap = Theme.S(8);
            int avail = width - ScrollBarWidth - Theme.S(24) - gap * 9;
            if (avail < Theme.S(500)) avail = Theme.S(500);
            double sum = 1.25 + 1.02 + 0.62 + 0.55 + 0.55 + 0.86 + 0.86 + 0.92 + 1.20;
            nameW = (int)(avail * 1.25 / sum);
            clanW = (int)(avail * 1.02 / sum);
            totalW = (int)(avail * 0.62 / sum);
            enemyW = (int)(avail * 0.55 / sum);
            allyW = (int)(avail * 0.55 / sum);
            firstW = (int)(avail * 0.86 / sum);
            lastW = (int)(avail * 0.86 / sum);
            banW = (int)(avail * 0.92 / sum);
            reasonW = Math.Max(Theme.S(80), avail - nameW - clanW - totalW - enemyW - allyW - firstW - lastW - banW);
        }

        private bool InNameColumn(int x)
        {
            int nameW, clanW, totalW, enemyW, allyW, firstW, lastW, banW, reasonW, gap;
            Cols(Width, out nameW, out clanW, out totalW, out enemyW, out allyW, out firstW, out lastW, out banW, out reasonW, out gap);
            return x >= Theme.S(12) && x < Theme.S(12) + nameW;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = RowAtPoint(e.Y);
            BanStatRow row = idx >= 0 ? GetRow(idx) as BanStatRow : null;
            Cursor = (row != null && InNameColumn(e.X)) ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int idx = RowAtPoint(e.Y);
            if (idx < 0) return;
            BanStatRow row = GetRow(idx) as BanStatRow;
            if (row != null && InNameColumn(e.X) && PlayerClicked != null) PlayerClicked(row);
        }

        protected override void PaintHeader(Graphics g)
        {
            int nameW, clanW, totalW, enemyW, allyW, firstW, lastW, banW, reasonW, gap;
            Cols(Width, out nameW, out clanW, out totalW, out enemyW, out allyW, out firstW, out lastW, out banW, out reasonW, out gap);
            Font f = Theme.Cached(8.5f);
            int x = Theme.S(12);
            Theme.DrawText(g, "玩家", f, Theme.TextMuted, new Rectangle(x, 0, nameW, HeaderHeight), Theme.LeftFlags); x += nameW + gap;
            Theme.DrawText(g, "军团", f, Theme.TextMuted, new Rectangle(x, 0, clanW, HeaderHeight), Theme.LeftFlags); x += clanW + gap;
            Theme.DrawText(g, "同场次数", f, Theme.TextMuted, new Rectangle(x, 0, totalW, HeaderHeight), Theme.LeftFlags); x += totalW + gap;
            Theme.DrawText(g, "敌方", f, Theme.TextMuted, new Rectangle(x, 0, enemyW, HeaderHeight), Theme.LeftFlags); x += enemyW + gap;
            Theme.DrawText(g, "队友", f, Theme.TextMuted, new Rectangle(x, 0, allyW, HeaderHeight), Theme.LeftFlags); x += allyW + gap;
            Theme.DrawText(g, "首次同场", f, Theme.TextMuted, new Rectangle(x, 0, firstW, HeaderHeight), Theme.LeftFlags); x += firstW + gap;
            Theme.DrawText(g, "最近同场", f, Theme.TextMuted, new Rectangle(x, 0, lastW, HeaderHeight), Theme.LeftFlags); x += lastW + gap;
            Theme.DrawText(g, "封禁日期", f, Theme.TextMuted, new Rectangle(x, 0, banW, HeaderHeight), Theme.LeftFlags); x += banW + gap;
            Theme.DrawText(g, "封禁原因", f, Theme.TextMuted, new Rectangle(x, 0, reasonW, HeaderHeight), Theme.LeftFlags);
        }

        protected override void PaintRow(Graphics g, Rectangle r, int index, object rowObj, bool selected, bool hover)
        {
            BanStatRow row = rowObj as BanStatRow;
            if (row == null) return;
            int nameW, clanW, totalW, enemyW, allyW, firstW, lastW, banW, reasonW, gap;
            Cols(r.Width, out nameW, out clanW, out totalW, out enemyW, out allyW, out firstW, out lastW, out banW, out reasonW, out gap);
            int x = Theme.S(12);
            Theme.DrawText(g, row.Name, Theme.Cached(9f, FontStyle.Bold), Theme.Accent, new Rectangle(x, r.Y, nameW, r.Height), Theme.LeftFlags); x += nameW + gap;
            Theme.DrawText(g, string.IsNullOrEmpty(row.Clan) ? "—" : row.Clan, Theme.Cached(8.5f), Theme.TextMuted, new Rectangle(x, r.Y, clanW, r.Height), Theme.LeftFlags); x += clanW + gap;
            Theme.DrawText(g, row.Total.ToString(), Theme.Cached(9f, FontStyle.Bold), Theme.TextPrimary, new Rectangle(x, r.Y, totalW, r.Height), Theme.LeftFlags); x += totalW + gap;
            Theme.DrawText(g, row.Enemy.ToString(), Theme.Cached(8.5f), row.Enemy > 0 ? Theme.DangerText : Theme.TextMuted, new Rectangle(x, r.Y, enemyW, r.Height), Theme.LeftFlags); x += enemyW + gap;
            Theme.DrawText(g, row.Ally.ToString(), Theme.Cached(8.5f), row.Ally > 0 ? Theme.Friendly : Theme.TextMuted, new Rectangle(x, r.Y, allyW, r.Height), Theme.LeftFlags); x += allyW + gap;
            Theme.DrawText(g, row.FirstText, Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, firstW, r.Height), Theme.LeftFlags); x += firstW + gap;
            Theme.DrawText(g, row.LastText, Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, lastW, r.Height), Theme.LeftFlags); x += lastW + gap;
            Theme.DrawText(g, row.BanDayText, Theme.Cached(8.5f), Theme.DangerText, new Rectangle(x, r.Y, banW, r.Height), Theme.LeftFlags); x += banW + gap;
            Theme.DrawText(g, row.BanReasonText, Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, reasonW, r.Height), Theme.LeftFlags);
        }
    }

    /// <summary>一场对局的全部玩家本场数据列表（封禁玩家标红）。</summary>
    public class BattlePlayersList : DarkScrollList
    {
        public BattlePlayersList()
        {
            RowHeight = Theme.S(30);
            HeaderHeight = Theme.S(28);
            AutoSelectFirst = false;
            EmptyText = "该场没有玩家数据";
        }

        private void Cols(int width, out int nameW, out int tankW, out int sideW, out int dmgW, out int killW,
            out int assistW, out int spotW, out int blockW, out int xpW, out int reasonW, out int gap)
        {
            gap = Theme.S(8);
            int avail = width - ScrollBarWidth - Theme.S(24) - gap * 9;
            if (avail < Theme.S(460)) avail = Theme.S(460);
            double sum = 1.15 + 1.05 + 0.50 + 0.65 + 0.50 + 0.65 + 0.50 + 0.65 + 0.60 + 1.00;
            nameW = (int)(avail * 1.15 / sum);
            tankW = (int)(avail * 1.05 / sum);
            sideW = (int)(avail * 0.50 / sum);
            dmgW = (int)(avail * 0.65 / sum);
            killW = (int)(avail * 0.50 / sum);
            assistW = (int)(avail * 0.65 / sum);
            spotW = (int)(avail * 0.50 / sum);
            blockW = (int)(avail * 0.65 / sum);
            xpW = (int)(avail * 0.60 / sum);
            reasonW = Math.Max(Theme.S(80), avail - nameW - tankW - sideW - dmgW - killW - assistW - spotW - blockW - xpW);
        }

        protected override void PaintHeader(Graphics g)
        {
            int nameW, tankW, sideW, dmgW, killW, assistW, spotW, blockW, xpW, reasonW, gap;
            Cols(Width, out nameW, out tankW, out sideW, out dmgW, out killW, out assistW, out spotW, out blockW, out xpW, out reasonW, out gap);
            Font f = Theme.Cached(8.5f);
            int x = Theme.S(12);
            Theme.DrawText(g, "昵称", f, Theme.TextMuted, new Rectangle(x, 0, nameW, HeaderHeight), Theme.LeftFlags); x += nameW + gap;
            Theme.DrawText(g, "车辆", f, Theme.TextMuted, new Rectangle(x, 0, tankW, HeaderHeight), Theme.LeftFlags); x += tankW + gap;
            Theme.DrawText(g, "阵营", f, Theme.TextMuted, new Rectangle(x, 0, sideW, HeaderHeight), Theme.LeftFlags); x += sideW + gap;
            Theme.DrawText(g, "伤害", f, Theme.TextMuted, new Rectangle(x, 0, dmgW, HeaderHeight), Theme.LeftFlags); x += dmgW + gap;
            Theme.DrawText(g, "击杀", f, Theme.TextMuted, new Rectangle(x, 0, killW, HeaderHeight), Theme.LeftFlags); x += killW + gap;
            Theme.DrawText(g, "协助", f, Theme.TextMuted, new Rectangle(x, 0, assistW, HeaderHeight), Theme.LeftFlags); x += assistW + gap;
            Theme.DrawText(g, "点亮", f, Theme.TextMuted, new Rectangle(x, 0, spotW, HeaderHeight), Theme.LeftFlags); x += spotW + gap;
            Theme.DrawText(g, "抵挡", f, Theme.TextMuted, new Rectangle(x, 0, blockW, HeaderHeight), Theme.LeftFlags); x += blockW + gap;
            Theme.DrawText(g, "经验", f, Theme.TextMuted, new Rectangle(x, 0, xpW, HeaderHeight), Theme.LeftFlags); x += xpW + gap;
            Theme.DrawText(g, "封禁原因", f, Theme.TextMuted, new Rectangle(x, 0, reasonW, HeaderHeight), Theme.LeftFlags);
        }

        protected override void PaintRow(Graphics g, Rectangle r, int index, object rowObj, bool selected, bool hover)
        {
            BannedBattlePlayerRow row = rowObj as BannedBattlePlayerRow;
            if (row == null || row.Player == null) return;
            PlayerEntry p = row.Player;
            BattleStats st = p.Stats;
            bool banned = p.Banned;
            int nameW, tankW, sideW, dmgW, killW, assistW, spotW, blockW, xpW, reasonW, gap;
            Cols(r.Width, out nameW, out tankW, out sideW, out dmgW, out killW, out assistW, out spotW, out blockW, out xpW, out reasonW, out gap);
            int x = Theme.S(12);
            Color nameColor = banned ? Theme.DangerText : Theme.TextPrimary;
            Font nf = banned ? Theme.Cached(9f, FontStyle.Bold) : Theme.Cached(9f);
            Theme.DrawText(g, p.Name, nf, nameColor, new Rectangle(x, r.Y, nameW, r.Height), Theme.LeftFlags); x += nameW + gap;
            Theme.DrawText(g, string.IsNullOrEmpty(p.Tank) ? "—" : p.Tank, Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, tankW, r.Height), Theme.LeftFlags); x += tankW + gap;
            Theme.DrawText(g, row.IsEnemy ? "敌方" : "队友", Theme.Cached(8.5f), row.IsEnemy ? Theme.DangerText : Theme.Friendly, new Rectangle(x, r.Y, sideW, r.Height), Theme.LeftFlags); x += sideW + gap;
            Theme.DrawText(g, st == null ? "—" : st.DamageDealt.ToString(), Theme.Cached(8.5f), banned ? Theme.DangerText : Theme.TextPrimary, new Rectangle(x, r.Y, dmgW, r.Height), Theme.LeftFlags); x += dmgW + gap;
            Theme.DrawText(g, st == null ? "—" : st.Kills.ToString(), Theme.Cached(8.5f), Theme.TextPrimary, new Rectangle(x, r.Y, killW, r.Height), Theme.LeftFlags); x += killW + gap;
            Theme.DrawText(g, st == null ? "—" : st.AssistedDamage.ToString(), Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, assistW, r.Height), Theme.LeftFlags); x += assistW + gap;
            Theme.DrawText(g, st == null ? "—" : st.Spotted.ToString(), Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, spotW, r.Height), Theme.LeftFlags); x += spotW + gap;
            Theme.DrawText(g, st == null ? "—" : st.BlockedDamage.ToString(), Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, blockW, r.Height), Theme.LeftFlags); x += blockW + gap;
            Theme.DrawText(g, st == null ? "—" : st.Xp.ToString(), Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, xpW, r.Height), Theme.LeftFlags); x += xpW + gap;
            string reason = banned && p.Ban != null && !string.IsNullOrEmpty(p.Ban.Reason) ? p.Ban.Reason : "—";
            Theme.DrawText(g, reason, Theme.Cached(8.5f), banned ? Theme.DangerText : Theme.TextMuted, new Rectangle(x, r.Y, reasonW, r.Height), Theme.LeftFlags);
        }
    }
    /// <summary>某个封禁玩家的同场记录列表。</summary>
    public class BanBattlesList : DarkScrollList
    {
        public BanBattlesList()
        {
            RowHeight = Theme.S(32);
            HeaderHeight = Theme.S(28);
            AutoSelectFirst = false;
            EmptyText = "没有同场记录";
        }

        private void Cols(int width, out int timeW, out int mapW, out int tankW, out int resultW, out int sideW, out int banW, out int gap)
        {
            gap = Theme.S(10);
            timeW = Theme.S(150);
            resultW = Theme.S(60);
            sideW = Theme.S(60);
            banW = Theme.S(70);
            int avail = width - ScrollBarWidth - Theme.S(24) - timeW - resultW - sideW - banW - gap * 5;
            if (avail < Theme.S(240)) avail = Theme.S(240);
            mapW = (int)(avail * 0.5);
            tankW = avail - mapW;
        }

        protected override void PaintHeader(Graphics g)
        {
            int timeW, mapW, tankW, resultW, sideW, banW, gap;
            Cols(Width, out timeW, out mapW, out tankW, out resultW, out sideW, out banW, out gap);
            Font f = Theme.Cached(8.5f);
            int x = Theme.S(12);
            Theme.DrawText(g, "时间", f, Theme.TextMuted, new Rectangle(x, 0, timeW, HeaderHeight), Theme.LeftFlags); x += timeW + gap;
            Theme.DrawText(g, "地图", f, Theme.TextMuted, new Rectangle(x, 0, mapW, HeaderHeight), Theme.LeftFlags); x += mapW + gap;
            Theme.DrawText(g, "车辆", f, Theme.TextMuted, new Rectangle(x, 0, tankW, HeaderHeight), Theme.LeftFlags); x += tankW + gap;
            Theme.DrawText(g, "胜负", f, Theme.TextMuted, new Rectangle(x, 0, resultW, HeaderHeight), Theme.LeftFlags); x += resultW + gap;
            Theme.DrawText(g, "阵营", f, Theme.TextMuted, new Rectangle(x, 0, sideW, HeaderHeight), Theme.LeftFlags); x += sideW + gap;
            Theme.DrawText(g, "本场封号", f, Theme.TextMuted, new Rectangle(x, 0, banW, HeaderHeight), Theme.LeftFlags);
        }

        protected override void PaintRow(Graphics g, Rectangle r, int index, object rowObj, bool selected, bool hover)
        {
            BanBattleRef b = rowObj as BanBattleRef;
            if (b == null || b.Battle == null) return;
            int timeW, mapW, tankW, resultW, sideW, banW, gap;
            Cols(r.Width, out timeW, out mapW, out tankW, out resultW, out sideW, out banW, out gap);
            int x = Theme.S(12);
            Theme.DrawText(g, b.Battle.FullTimeText, Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, timeW, r.Height), Theme.LeftFlags); x += timeW + gap;
            Theme.DrawText(g, b.Battle.MapDisplay, Theme.Cached(8.5f), Theme.TextPrimary, new Rectangle(x, r.Y, mapW, r.Height), Theme.LeftFlags); x += mapW + gap;
            Theme.DrawText(g, string.IsNullOrEmpty(b.Tank) ? "—" : b.Tank, Theme.Cached(8.5f), Theme.TextSecondary, new Rectangle(x, r.Y, tankW, r.Height), Theme.LeftFlags); x += tankW + gap;
            Color rc = b.Battle.Result == "胜" ? Theme.Friendly : (b.Battle.Result == "负" ? Theme.DangerText : Theme.TextMuted);
            Theme.DrawText(g, b.Battle.Result, Theme.Cached(9f, FontStyle.Bold), rc, new Rectangle(x, r.Y, resultW, r.Height), Theme.LeftFlags); x += resultW + gap;
            Theme.DrawText(g, b.IsEnemy ? "敌方" : "队友", Theme.Cached(8.5f), b.IsEnemy ? Theme.DangerText : Theme.Friendly, new Rectangle(x, r.Y, sideW, r.Height), Theme.LeftFlags); x += sideW + gap;
            Theme.DrawText(g, b.Battle.BannedCount.ToString(), Theme.Cached(8.5f), Theme.TextMuted, new Rectangle(x, r.Y, banW, r.Height), Theme.LeftFlags);
        }
    }
    public class InfoTable : Control
    {
        public readonly List<string[]> Rows = new List<string[]>();
        public int RowHeight = Theme.S(24);

        public InfoTable()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            int y = 0;
            foreach (string[] row in Rows)
            {
                if (row.Length >= 2)
                {
                    Theme.DrawText(g, row[0], Theme.Cached(9f), Theme.TextMuted,
                        new Rectangle(0, y, Theme.S(92), RowHeight), Theme.LeftFlags);
                    Theme.DrawText(g, row[1], Theme.Cached(9f), Theme.TextPrimary,
                        new Rectangle(Theme.S(96), y, Width - Theme.S(96), RowHeight), Theme.LeftFlags);
                }
                y += RowHeight;
            }
        }
    }

    /// <summary>官方战绩数字面板（4 列 × N 行小卡片）。</summary>
    public class StatsPanel : Control
    {
        public string Title = "官方战绩";
        public string Status = "";
        public string[][] Cells = new string[0][];

        public StatsPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.WindowBg;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            Theme.DrawText(g, Title, Theme.Cached(9.5f, FontStyle.Bold), Theme.TextPrimary,
                new Rectangle(0, 0, Width, Theme.S(22)), Theme.LeftFlags);
            int top = Theme.S(26);
            if (Cells == null || Cells.Length == 0)
            {
                if (!string.IsNullOrEmpty(Status))
                {
                    Theme.DrawText(g, Status, Theme.Cached(9f), Theme.TextMuted,
                        new Rectangle(0, top, Width, Height - top), Theme.LeftFlags);
                }
                return;
            }
            const int cols = 4;
            int rowCount = (Cells.Length + cols - 1) / cols;
            int cw = Width / cols;
            int ch = Math.Max(Theme.S(46), (Height - top) / Math.Max(1, rowCount));
            for (int i = 0; i < Cells.Length; i++)
            {
                int cx = (i % cols) * cw;
                int cy = top + (i / cols) * ch;
                string label = Cells[i].Length > 0 ? Cells[i][0] : "";
                string value = Cells[i].Length > 1 ? Cells[i][1] : "";
                // 中文标签在上、数值在下（符合阅读习惯）
                Theme.DrawText(g, label, Theme.Cached(8f), Theme.TextMuted,
                    new Rectangle(cx, cy + Theme.S(2), cw - Theme.S(8), Theme.S(16)), Theme.LeftFlags);
                Theme.DrawText(g, value, Theme.Cached(11.5f, FontStyle.Bold), Theme.TextPrimary,
                    new Rectangle(cx, cy + Theme.S(19), cw - Theme.S(8), Theme.S(26)), Theme.LeftFlags);
            }
        }
    }

    /// <summary>胶囊筛选按钮（参考网易云“官方 / 会员”筛选）。选中为红色实心，未选中为描边。</summary>
    public class ChipFilter : Control
    {
        public string Label = "";
        public event EventHandler CheckedChanged;
        private bool _checked;
        private bool _hover;

        public ChipFilter()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.WindowBg;
            Height = Theme.S(30);
            Cursor = Cursors.Hand;
        }

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Theme.PaintGradientSlice(g, this);
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (_checked)
            {
                Theme.FillRounded(g, r, Theme.S(15), Theme.Accent);
            }
            else
            {
                Color bg = _hover ? Theme.CardBgAlt : Color.FromArgb(0, 0, 0);
                if (_hover) Theme.FillRounded(g, r, Theme.S(15), bg);
                Theme.DrawRounded(g, r, Theme.S(15), Theme.SearchBorder, 1);
            }
            Color tc = _checked ? Color.White : (_hover ? Theme.TextPrimary : Theme.TextSecondary);
            Theme.DrawText(g, Label, Theme.Cached(9f, _checked ? FontStyle.Bold : FontStyle.Regular), tc, r, Theme.CenterFlags);
        }
    }

    /// <summary>暗色可滚动文本显示（使用说明用，避免系统白色滚动条）。</summary>
    public class DarkTextViewer : Control
    {
        private int _scroll;
        private bool _drag;
        private int _dragY;
        private int _dragScroll;
        private int _contentH;

        public DarkTextViewer()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.CardBg;
            ForeColor = Theme.TextSecondary;
            Font = Theme.Cached(9f);
        }

        private int BarW { get { return Theme.S(12); } }
        private int ViewW { get { return Math.Max(Theme.S(40), Width - BarW - Theme.S(6)); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            Font f = Font ?? Theme.Cached(9f);
            Size full = TextRenderer.MeasureText(Text ?? "", f, new Size(ViewW, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            _contentH = full.Height + Theme.S(6);
            int max = Math.Max(0, _contentH - Height);
            if (_scroll > max) _scroll = max;
            if (_scroll < 0) _scroll = 0;

            Region old = g.Clip;
            g.SetClip(new Rectangle(0, 0, ViewW, Height));
            TextRenderer.DrawText(g, Text ?? "", f, new Rectangle(0, -_scroll, ViewW, _contentH),
                ForeColor, TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            g.Clip = old;

            if (max > 0)
            {
                int thumbH = Math.Max(Theme.S(24), (int)((long)Height * Height / Math.Max(1, _contentH)));
                int thumbY = (int)((long)(Height - thumbH) * _scroll / max);
                Theme.FillRounded(g, new Rectangle(Width - BarW, 0, Theme.S(4), Height), Theme.S(2), Theme.ScrollTrack);
                Theme.FillRounded(g, new Rectangle(Width - BarW, thumbY, Theme.S(4), thumbH), Theme.S(2), Theme.ScrollThumb);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            int max = Math.Max(0, _contentH - Height);
            _scroll -= e.Delta > 0 ? Theme.S(60) : -Theme.S(60);
            if (_scroll < 0) _scroll = 0;
            if (_scroll > max) _scroll = max;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int max = Math.Max(0, _contentH - Height);
            if (max <= 0) return;
            int thumbH = Math.Max(Theme.S(24), (int)((long)Height * Height / Math.Max(1, _contentH)));
            int thumbY = (int)((long)(Height - thumbH) * _scroll / max);
            if (e.X >= Width - BarW - Theme.S(4) && e.Y >= thumbY && e.Y <= thumbY + thumbH)
            {
                _drag = true;
                _dragY = e.Y;
                _dragScroll = _scroll;
            }
            else if (e.X >= Width - BarW - Theme.S(4))
            {
                _scroll += e.Y < thumbY ? -Height : Height;
                if (_scroll < 0) _scroll = 0;
                if (_scroll > max) _scroll = max;
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_drag) return;
            int max = Math.Max(0, _contentH - Height);
            int thumbH = Math.Max(Theme.S(24), (int)((long)Height * Height / Math.Max(1, _contentH)));
            int range = Math.Max(1, Height - thumbH);
            _scroll = _dragScroll + (int)((long)(e.Y - _dragY) * max / range);
            if (_scroll < 0) _scroll = 0;
            if (_scroll > max) _scroll = max;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _drag = false;
        }
    }

    public static class DarkMessageBox
    {
        /// <summary>带「重新选择/取消」两个按钮的确认框，返回是否确认。</summary>
        public static bool Ask(IWin32Window owner, string text, string caption)
        {
            using (Form f = new Form())
            {
                f.Text = caption;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = FormStartPosition.CenterParent;
                f.ClientSize = new Size(Theme.S(500), Theme.S(200));
                f.BackColor = Theme.CardBg;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.ShowInTaskbar = false;
                f.KeyPreview = true;
                f.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) { e.Handled = true; try { f.Close(); } catch { } } };
                Label lbl = new Label();
                lbl.Text = text;
                lbl.AutoSize = false;
                lbl.Location = new Point(Theme.S(20), Theme.S(16));
                lbl.Size = new Size(Theme.S(460), Theme.S(104));
                lbl.ForeColor = Theme.TextPrimary;
                lbl.Font = Theme.Cached(9.5f);
                FlatButton yes = new FlatButton();
                yes.Primary = true;
                yes.Text = "重新选择";
                yes.Size = new Size(Theme.S(110), Theme.S(32));
                yes.Location = new Point(Theme.S(250), Theme.S(146));
                yes.Click += delegate { f.DialogResult = DialogResult.OK; f.Close(); };
                FlatButton no = new FlatButton();
                no.Text = "取消";
                no.Size = new Size(Theme.S(90), Theme.S(32));
                no.Location = new Point(Theme.S(390), Theme.S(146));
                no.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
                f.Controls.Add(lbl);
                f.Controls.Add(yes);
                f.Controls.Add(no);
                f.Shown += delegate { Native.DarkTitleBar(f); };
                return f.ShowDialog(owner) == DialogResult.OK;
            }
        }
        public static void Show(IWin32Window owner, string text, string caption)
        {
            using (Form f = new Form())
            {
                f.Text = caption;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = FormStartPosition.CenterParent;
                f.ClientSize = new Size(Theme.S(440), Theme.S(170));
                f.BackColor = Theme.CardBg;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.ShowInTaskbar = false;
                Label lbl = new Label();
                lbl.Text = text;
                lbl.AutoSize = false;
                lbl.Location = new Point(Theme.S(20), Theme.S(18));
                lbl.Size = new Size(Theme.S(400), Theme.S(96));
                lbl.ForeColor = Theme.TextPrimary;
                lbl.Font = Theme.Cached(9.5f);
                FlatButton ok = new FlatButton();
                ok.Primary = true;
                ok.Text = "知道了";
                ok.Size = new Size(Theme.S(96), Theme.S(32));
                ok.Location = new Point(Theme.S(324), Theme.S(122));
                ok.Click += delegate { f.Close(); };
                f.Controls.Add(lbl);
                f.Controls.Add(ok);
                f.KeyPreview = true;
                f.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) { e.Handled = true; try { f.Close(); } catch { } } };
                f.Shown += delegate { Native.DarkTitleBar(f); };
                f.ShowDialog(owner);
            }
        }
    }
}























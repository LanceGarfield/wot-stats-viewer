using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WotBanMonitor
{
    /// <summary>暖色渐变深色主题（参考网易云音乐桌面端的暗色/暖色风格）。</summary>
    public static class Theme
    {
        public static float Scale = 1f;
        public static string FontFamily = "Microsoft YaHei UI";

        // ---- 背景（纯黑风格，参考网易云音乐默认暗色） ----
        public static readonly Color WindowTop = Color.FromArgb(22, 22, 22);
        public static readonly Color WindowMid = Color.FromArgb(10, 10, 10);
        public static readonly Color WindowBottom = Color.FromArgb(0, 0, 0);

        // ---- 面板 / 卡片 ----
        public static readonly Color WindowBg = Color.FromArgb(0, 0, 0);
        public static readonly Color SidebarBg = Color.FromArgb(12, 12, 12);
        public static readonly Color SidebarTint = Color.FromArgb(0, 0, 0);
        public static readonly Color CardBg = Color.FromArgb(26, 26, 26);
        public static readonly Color CardBgAlt = Color.FromArgb(38, 38, 38);
        public static readonly Color CardBorder = Color.FromArgb(46, 46, 46);
        public static readonly Color SearchBg = Color.FromArgb(32, 32, 32);
        public static readonly Color SearchBorder = Color.FromArgb(52, 52, 52);

        // ---- 文字 ----
        public static readonly Color TextPrimary = Color.FromArgb(238, 238, 238);
        public static readonly Color TextSecondary = Color.FromArgb(176, 176, 176);
        public static readonly Color TextMuted = Color.FromArgb(120, 120, 120);

        // ---- 强调色（网易云红）----
        public static readonly Color Accent = Color.FromArgb(236, 65, 65);
        public static readonly Color AccentDark = Color.FromArgb(188, 44, 44);
        public static readonly Color AccentBg = Color.FromArgb(58, 24, 24);

        // ---- 阵营色 ----
        public static readonly Color Friendly = Color.FromArgb(61, 214, 140);
        public static readonly Color Enemy = Color.FromArgb(255, 107, 107);

        // ---- 封号 / 危险 ----
        public static readonly Color Danger = Color.FromArgb(236, 65, 65);
        public static readonly Color DangerBg = Color.FromArgb(58, 26, 26);
        public static readonly Color DangerText = Color.FromArgb(255, 152, 152);

        // ---- 列表 ----
        public static readonly Color RowHover = Color.FromArgb(32, 32, 32);
        public static readonly Color RowSelected = Color.FromArgb(48, 30, 30);
        public static readonly Color ScrollThumb = Color.FromArgb(86, 86, 86);
        public static readonly Color ScrollTrack = Color.FromArgb(20, 20, 20);

        public static void Init()
        {
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Scale = g.DpiX / 96f;
            }
            catch { Scale = 1f; }
            if (Scale <= 0.5f || Scale > 4f) Scale = 1f;
            FontFamily = PickFont("Microsoft YaHei UI", "Microsoft YaHei", "Segoe UI");
        }

        public static int S(double v) { return (int)Math.Round(v * Scale); }

        public static Font F(float pt) { return F(pt, FontStyle.Regular); }

        public static Font F(float pt, FontStyle style)
        {
            try { return new Font(FontFamily, pt, style, GraphicsUnit.Point); }
            catch { return SystemFonts.MessageBoxFont; }
        }

        private static readonly Dictionary<string, Font> FontCache = new Dictionary<string, Font>();

        public static Font Cached(float pt) { return Cached(pt, FontStyle.Regular); }

        /// <summary>缓存字体，避免在绘制循环里反复创建 GDI 字体句柄。</summary>
        public static Font Cached(float pt, FontStyle style)
        {
            string key = pt.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "|" + ((int)style).ToString();
            Font f;
            if (FontCache.TryGetValue(key, out f)) return f;
            f = F(pt, style);
            FontCache[key] = f;
            return f;
        }

        public static LinearGradientBrush CreateWindowBrush(Rectangle r)
        {
            if (r.Width <= 0 || r.Height <= 0) r = new Rectangle(0, 0, 1, 1);
            LinearGradientBrush b = new LinearGradientBrush(r, WindowTop, WindowBottom, LinearGradientMode.ForwardDiagonal);
            ColorBlend blend = new ColorBlend();
            blend.Colors = new Color[] { WindowTop, WindowMid, WindowBottom };
            blend.Positions = new float[] { 0f, 0.45f, 1f };
            b.InterpolationColors = blend;
            return b;
        }

        /// <summary>把主窗口的渐变背景按控件位置对齐地画到控件上（用于“透明”效果）。</summary>
        public static void PaintGradientSlice(Graphics g, Control c)
        {
            Form f = c.FindForm();
            Rectangle brushRect;
            if (f != null && f.ClientSize.Width > 0 && c.IsHandleCreated)
            {
                Point pt = f.PointToClient(c.PointToScreen(Point.Empty));
                brushRect = new Rectangle(-pt.X, -pt.Y, f.ClientSize.Width, f.ClientSize.Height);
            }
            else
            {
                brushRect = c.ClientRectangle;
            }
            using (LinearGradientBrush b = CreateWindowBrush(brushRect)) g.FillRectangle(b, c.ClientRectangle);
        }

        public static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            if (r.Width <= 0 || r.Height <= 0) return p;
            int d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            if (d < 2) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRounded(Graphics g, Rectangle r, int radius, Color color)
        {
            using (GraphicsPath p = RoundedRect(r, radius))
            using (SolidBrush b = new SolidBrush(color)) g.FillPath(b, p);
        }

        public static void DrawRounded(Graphics g, Rectangle r, int radius, Color color, int width)
        {
            using (GraphicsPath p = RoundedRect(r, radius))
            using (Pen pen = new Pen(color, width)) g.DrawPath(pen, p);
        }

        /// <summary>渐变背景 + 半透明色块（模拟毛玻璃面板）。</summary>
        public static void PaintFrosted(Graphics g, Control c, int radius, Color fill, int alpha, bool border)
        {
            PaintGradientSlice(g, c);
            Rectangle r = new Rectangle(0, 0, c.Width - 1, c.Height - 1);
            using (GraphicsPath p = RoundedRect(r, radius))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(alpha, fill.R, fill.G, fill.B))) g.FillPath(b, p);
            if (border)
            {
                using (GraphicsPath p = RoundedRect(r, radius))
                using (Pen pen = new Pen(Color.FromArgb(40, 255, 255, 255), 1)) g.DrawPath(pen, p);
            }
        }

        public static readonly TextFormatFlags LeftFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter
            | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
        public static readonly TextFormatFlags RightFlags = TextFormatFlags.Right | TextFormatFlags.VerticalCenter
            | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
        public static readonly TextFormatFlags CenterFlags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
            | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;

        public static void DrawText(Graphics g, string text, Font font, Color color, Rectangle r, TextFormatFlags flags)
        {
            TextRenderer.DrawText(g, text == null ? "" : text, font, r, color, flags);
        }

        public static int TextWidth(string text, Font font)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            return TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Width;
        }

        private static string PickFont(params string[] names)
        {
            foreach (string n in names)
            {
                try
                {
                    using (Font f = new Font(n, 9f))
                    {
                        if (string.Equals(f.Name, n, StringComparison.OrdinalIgnoreCase)) return n;
                    }
                }
                catch { }
            }
            return SystemFonts.MessageBoxFont.FontFamily.Name;
        }
    }
}

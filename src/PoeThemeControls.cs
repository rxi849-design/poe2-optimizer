using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Poe2Optimizer
{
    /// <summary>Простой слайдер-бегунок переключения тёмной и белой темы с золотой рамкой.</summary>
    public class PoeThemeToggle : Control
    {
        bool hover;

        public PoeThemeToggle()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
            TabStop = true;
            Size = new Size(54, 28);
            Margin = new Padding(0);
            PoeTheme.Changed += OnThemeChanged;
        }

        void OnThemeChanged(object sender, EventArgs e)
        {
            if (!IsDisposed) Invalidate();
        }

        public void AutoMeasure()
        {
            int h = Math.Max(26, Math.Min(32, PoeTheme.FontButton.Height + 12));
            int w = h * 2 - 2;
            if (Width != w || Height != h) Size = new Size(w, h);
        }

        public override Size GetPreferredSize(Size proposedSize) { AutoMeasure(); return Size; }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            Focus();
            PoeTheme.SetLight(!PoeTheme.IsLight, true);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
                PoeTheme.SetLight(!PoeTheme.IsLight, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (r.Width <= 4 || r.Height <= 4) return;
            bool light = PoeTheme.IsLight;

            Color trackTop = light ? Color.FromArgb(247, 242, 229) : Color.FromArgb(24, 20, 29);
            Color trackBot = light ? Color.FromArgb(255, 254, 250) : Color.FromArgb(16, 14, 20);
            Color border = (hover || Focused) ? (light ? PoeTheme.BorderBronzeHi : PoeTheme.Gold) : PoeTheme.BorderGold;

            g.Clear(PoeTheme.ResolveParentBackColor(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var trackPath = PoeTheme.CreateRoundedRect(r, 4))
            {
                using (var br = new LinearGradientBrush(r, trackTop, trackBot, LinearGradientMode.Vertical))
                    g.FillPath(br, trackPath);
                using (var p = new Pen(border, 1.15f))
                    g.DrawPath(p, trackPath);
            }

            g.SmoothingMode = SmoothingMode.AntiAlias;

            float cy = Height / 2f;
            float leftCx = Height * 0.48f;
            float rightCx = Width - Height * 0.48f;

            DrawMoon(g, leftCx, cy, 4.4f, light ? PoeTheme.GoldMuted : PoeTheme.Gold, trackTop);
            DrawSun(g, rightCx, cy, 3.0f, light ? PoeTheme.Gold : PoeTheme.GoldMuted);

            int pad = 3;
            int thumbSize = Math.Max(14, Height - pad * 2);
            int tx = light ? (Width - pad - thumbSize) : pad;
            var thumb = new Rectangle(tx, pad, thumbSize - 1, thumbSize - 1);
            Color tTop = light ? Color.FromArgb(255, 255, 255) : Color.FromArgb(54, 43, 29);
            Color tBot = light ? Color.FromArgb(246, 238, 218) : Color.FromArgb(32, 26, 19);
            using (var thumbPath = PoeTheme.CreateRoundedRect(thumb, 3))
            {
                using (var tbr = new LinearGradientBrush(thumb, tTop, tBot, LinearGradientMode.Vertical))
                    g.FillPath(tbr, thumbPath);
                using (var tp = new Pen(PoeTheme.BorderGold, 1.1f))
                    g.DrawPath(tp, thumbPath);
            }

            float tcx = thumb.Left + thumb.Width / 2f;
            float tcy = thumb.Top + thumb.Height / 2f;
            if (light) DrawSun(g, tcx, tcy, 3.1f, PoeTheme.Gold);
            else DrawMoon(g, tcx, tcy, 4.4f, PoeTheme.Gold, Color.FromArgb(43, 34, 24));

            g.SmoothingMode = SmoothingMode.Default;
        }

        static void DrawMoon(Graphics g, float cx, float cy, float r, Color color, Color cutout)
        {
            using (var b1 = new SolidBrush(color))
                g.FillEllipse(b1, cx - r, cy - r, r * 2f, r * 2f);
            using (var b2 = new SolidBrush(cutout))
                g.FillEllipse(b2, cx - r * 0.35f, cy - r * 1.12f, r * 1.65f, r * 1.65f);
        }

        static void DrawSun(Graphics g, float cx, float cy, float r, Color color)
        {
            using (var br = new SolidBrush(color))
                g.FillEllipse(br, cx - r, cy - r, r * 2f, r * 2f);
            using (var p = new Pen(color, 1.15f))
            {
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4.0;
                    float x1 = cx + (float)Math.Cos(a) * (r + 1.4f);
                    float y1 = cy + (float)Math.Sin(a) * (r + 1.4f);
                    float x2 = cx + (float)Math.Cos(a) * (r + 3.0f);
                    float y2 = cy + (float)Math.Sin(a) * (r + 3.0f);
                    g.DrawLine(p, x1, y1, x2, y2);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) PoeTheme.Changed -= OnThemeChanged;
            base.Dispose(disposing);
        }
    }

    /// <summary>Компактная кнопка выпадающего меню дополнительных утилит в стиле Path of Exile 2.</summary>
    public class PoeToolsButton : Control
    {
        readonly ContextMenuStrip menu;
        bool hover, pressed;

        public ContextMenuStrip DropMenu { get { return menu; } }

        public PoeToolsButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            Font = PoeTheme.FontButton;
            ForeColor = PoeTheme.TextPrimary;
            Cursor = Cursors.Hand;
            TabStop = true;
            Margin = new Padding(0, 0, 8, 4);

            menu = new ContextMenuStrip
            {
                Renderer = new PoeMenuRenderer(),
                BackColor = PoeTheme.BgSurface,
                ForeColor = PoeTheme.TextPrimary,
                Font = PoeTheme.FontBody,
                ShowImageMargin = true,
                ShowCheckMargin = true
            };
        }

        public override string Text
        {
            get { return base.Text; }
            set { base.Text = value; AutoMeasure(); Invalidate(); }
        }

        public void RefreshTheme()
        {
            menu.BackColor = PoeTheme.BgSurface;
            menu.ForeColor = PoeTheme.TextPrimary;
            menu.Invalidate(true);
            Invalidate();
        }

        public void AutoMeasure()
        {
            var sz = TextRenderer.MeasureText(base.Text ?? "Tools", Font, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            int w = Math.Max(104, 16 + sz.Width + 26);
            int h = Math.Max(32, PoeTheme.FontButton.Height + 16);
            if (Width != w || Height != h) Size = new Size(w, h);
        }

        public override Size GetPreferredSize(Size proposedSize) { AutoMeasure(); return Size; }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; pressed = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left && Enabled) { Focus(); pressed = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (pressed) { pressed = false; Invalidate(); } }
        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (!Enabled) return;
            RefreshTheme();
            menu.Show(this, new Point(0, Height + 2));
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space || e.KeyCode == Keys.Down) && Enabled) OnClick(EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (r.Width <= 1 || r.Height <= 1) return;

            bool light = PoeTheme.IsLight;
            Color top, bot, border, ink;
            if (!Enabled)
            {
                top = light ? Color.FromArgb(244, 241, 235) : Color.FromArgb(24, 22, 29);
                bot = light ? Color.FromArgb(237, 233, 226) : Color.FromArgb(19, 17, 23);
                border = light ? Color.FromArgb(204, 196, 180) : Color.FromArgb(56, 48, 40);
                ink = PoeTheme.TextDisabled;
            }
            else if (light)
            {
                top = pressed ? Color.FromArgb(241, 235, 220) : hover ? Color.FromArgb(255, 252, 244) : Color.FromArgb(255, 255, 255);
                bot = pressed ? Color.FromArgb(233, 225, 206) : hover ? Color.FromArgb(248, 241, 224) : Color.FromArgb(248, 245, 238);
                border = (hover || Focused) ? PoeTheme.BorderBronzeHi : PoeTheme.BorderGold;
                ink = (hover || Focused) ? PoeTheme.Gold : PoeTheme.TextPrimary;
            }
            else
            {
                top = pressed ? Color.FromArgb(26, 24, 29) : hover ? Color.FromArgb(46, 41, 49) : Color.FromArgb(35, 32, 38);
                bot = pressed ? Color.FromArgb(19, 18, 22) : hover ? Color.FromArgb(32, 28, 35) : Color.FromArgb(24, 22, 27);
                border = (hover || Focused) ? PoeTheme.BorderGold : PoeTheme.BorderBronze;
                ink = (hover || Focused) ? PoeTheme.Gold : PoeTheme.TextPrimary;
            }

            g.Clear(PoeTheme.ResolveParentBackColor(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = PoeTheme.CreateRoundedRect(r, 4))
            {
                using (var br = new LinearGradientBrush(r, top, bot, LinearGradientMode.Vertical))
                    g.FillPath(br, path);
                using (var p = new Pen(border, (Enabled && Focused) ? 1.4f : 1f))
                    g.DrawPath(p, path);
            }
            g.SmoothingMode = SmoothingMode.Default;

            int dy = pressed ? 1 : 0;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float ax = Width - 13f, ay = Height / 2f + dy - 1.2f;
            using (var ap = new Pen(Enabled ? PoeTheme.GoldSoft : PoeTheme.TextDisabled, 1.4f))
                g.DrawLines(ap, new[] { new PointF(ax - 3.4f, ay), new PointF(ax, ay + 3.4f), new PointF(ax + 3.4f, ay) });
            g.SmoothingMode = SmoothingMode.Default;

            var tr = new Rectangle(12, dy, Math.Max(1, Width - 32), Math.Max(1, Height - 1));
            TextRenderer.DrawText(g, base.Text ?? "", Font, tr, ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) menu.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>Единый тематический бейдж/кнопка прав администратора в шапке с векторным щитом и галочкой.</summary>
    public class PoeAdminChip : Control
    {
        bool isAdmin;
        bool hover;
        bool pressed;
        string labelText = "";

        public PoeAdminChip()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            Font = PoeTheme.FontSmallBold;
            ForeColor = PoeTheme.GoldSoft;
            Margin = new Padding(0);
            TabStop = false;
        }

        public bool IsAdmin { get { return isAdmin; } }

        public void SetState(bool admin, string rawText)
        {
            isAdmin = admin;
            labelText = CleanLabel(rawText);
            base.Text = labelText;
            Cursor = admin ? Cursors.Default : Cursors.Hand;
            TabStop = !admin;
            if (admin) { hover = false; pressed = false; }
            AutoMeasure();
            Invalidate();
        }

        static string CleanLabel(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            string t = s.Trim();
            while (t.Length > 0 && (t[0] == '✓' || t[0] == '✔' || t[0] == '▲' || t[0] == '!' || t[0] == ' '))
                t = t.Substring(1);
            return t.Trim();
        }

        public void AutoMeasure()
        {
            var sz = TextRenderer.MeasureText(labelText ?? "", Font, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            int w = Math.Max(82, 30 + sz.Width + 14);
            int h = Math.Max(32, PoeTheme.FontButton.Height + 16);
            if (Width != w || Height != h) Size = new Size(w, h);
        }

        public override Size GetPreferredSize(Size proposedSize) { AutoMeasure(); return Size; }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); if (!isAdmin) { hover = true; Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (hover || pressed) { hover = false; pressed = false; Invalidate(); } }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!isAdmin && e.Button == MouseButtons.Left) { Focus(); pressed = true; Invalidate(); }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (pressed) { pressed = false; Invalidate(); }
        }
        protected override void OnClick(EventArgs e)
        {
            if (!isAdmin) base.OnClick(e);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!isAdmin && (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)) OnClick(EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (r.Width <= 1 || r.Height <= 1) return;

            bool light = PoeTheme.IsLight;
            Color top, bot, border, iconStroke, iconFill, glyphCol, txtCol;

            if (isAdmin)
            {
                top = light ? Color.FromArgb(255, 253, 247) : Color.FromArgb(27, 23, 21);
                bot = light ? Color.FromArgb(247, 241, 226) : Color.FromArgb(19, 16, 17);
                border = light ? Color.FromArgb(204, 168, 102) : PoeTheme.BorderBronzeHi;
                iconStroke = PoeTheme.BorderGold;
                iconFill = light ? Color.FromArgb(52, 192, 152, 82) : Color.FromArgb(46, 215, 179, 108);
                glyphCol = PoeTheme.Gold;
                txtCol = light ? PoeTheme.Gold : PoeTheme.GoldSoft;
            }
            else if (light)
            {
                top = pressed ? Color.FromArgb(241, 234, 216) : hover ? Color.FromArgb(255, 251, 240) : Color.FromArgb(255, 255, 255);
                bot = pressed ? Color.FromArgb(232, 222, 198) : hover ? Color.FromArgb(247, 238, 215) : Color.FromArgb(249, 244, 232);
                border = (hover || Focused) ? PoeTheme.BorderBronzeHi : PoeTheme.BorderGold;
                iconStroke = PoeTheme.Warn;
                iconFill = Color.FromArgb(32, PoeTheme.Warn);
                glyphCol = PoeTheme.Warn;
                txtCol = (hover || Focused) ? PoeTheme.Gold : PoeTheme.TextPrimary;
            }
            else
            {
                top = pressed ? Color.FromArgb(28, 23, 19) : hover ? Color.FromArgb(48, 39, 29) : Color.FromArgb(34, 28, 25);
                bot = pressed ? Color.FromArgb(19, 16, 14) : hover ? Color.FromArgb(32, 26, 20) : Color.FromArgb(22, 18, 20);
                border = (hover || Focused) ? PoeTheme.Gold : PoeTheme.BorderGold;
                iconStroke = PoeTheme.Gold;
                iconFill = Color.FromArgb(34, PoeTheme.BorderGold);
                glyphCol = PoeTheme.Gold;
                txtCol = (hover || Focused) ? PoeTheme.Gold : PoeTheme.TextPrimary;
            }

            g.Clear(PoeTheme.ResolveParentBackColor(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = PoeTheme.CreateRoundedRect(r, 4))
            {
                using (var br = new LinearGradientBrush(r, top, bot, LinearGradientMode.Vertical))
                    g.FillPath(br, path);
                using (var p = new Pen(border, (!isAdmin && Focused) ? 1.4f : 1f))
                    g.DrawPath(p, path);
            }
            g.SmoothingMode = SmoothingMode.Default;

            int dy = pressed ? 1 : 0;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cx = 16.5f;
            float cy = Height / 2f + dy;

            using (var shield = new GraphicsPath())
            {
                shield.AddPolygon(new[]
                {
                    new PointF(cx, cy - 6.8f),
                    new PointF(cx + 5.6f, cy - 4.4f),
                    new PointF(cx + 5.1f, cy + 0.8f),
                    new PointF(cx, cy + 6.7f),
                    new PointF(cx - 5.1f, cy + 0.8f),
                    new PointF(cx - 5.6f, cy - 4.4f)
                });
                using (var sb = new SolidBrush(iconFill)) g.FillPath(sb, shield);
                using (var sp = new Pen(iconStroke, 1.2f) { LineJoin = LineJoin.Round }) g.DrawPath(sp, shield);
            }

            using (var gp = new Pen(glyphCol, 1.45f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                if (isAdmin)
                {
                    g.DrawLines(gp, new[]
                    {
                        new PointF(cx - 2.6f, cy + 0.1f),
                        new PointF(cx - 0.6f, cy + 2.2f),
                        new PointF(cx + 2.9f, cy - 2.0f)
                    });
                }
                else
                {
                    g.DrawLine(gp, cx, cy + 2.8f, cx, cy - 2.6f);
                    g.DrawLines(gp, new[]
                    {
                        new PointF(cx - 2.4f, cy - 0.4f),
                        new PointF(cx, cy - 2.8f),
                        new PointF(cx + 2.4f, cy - 0.4f)
                    });
                }
            }
            g.SmoothingMode = SmoothingMode.Default;

            var tr = new Rectangle(27, dy, Math.Max(1, Width - 38), Math.Max(1, Height - 1));
            TextRenderer.DrawText(g, labelText ?? "", Font, tr, txtCol,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>Тематический тонкий вертикальный скроллбар поверх стандартного белого VScrollBar таблицы DataGridView.</summary>
    public sealed class PoeGridScrollBar : Control
    {
        readonly DataGridView grid;
        readonly ScrollBar native;
        readonly Action<int> applyScrollValue;
        readonly Action<MouseEventArgs> forwardWheel;
        bool hoverTrack;
        bool hoverThumb;
        bool dragging;
        int dragOffsetY;

        public PoeGridScrollBar(DataGridView owner, ScrollBar nativeBar, Action<int> setScroll, Action<MouseEventArgs> onWheel)
        {
            grid = owner;
            native = nativeBar;
            applyScrollValue = setScroll;
            forwardWheel = onWheel;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
            Visible = false;
            Cursor = Cursors.Default;
        }

        int HeaderCutY()
        {
            if (grid == null || !grid.ColumnHeadersVisible) return 0;
            return Math.Max(0, grid.ColumnHeadersHeight - Top);
        }

        Rectangle TrackArea()
        {
            int topY = HeaderCutY() + 4;
            int h = Math.Max(12, Height - topY - 4);
            int w = 8;
            int x = Math.Max(1, (Width - w) / 2);
            return new Rectangle(x, topY, w, h);
        }

        void GetMetrics(out int min, out int maxVal, out int large, out int range, out int val)
        {
            min = native.Minimum;
            large = Math.Max(1, native.LargeChange);
            range = Math.Max(1, native.Maximum - native.Minimum + 1);
            maxVal = Math.Max(min, native.Maximum - large + 1);
            val = Math.Max(min, Math.Min(maxVal, native.Value));
        }

        Rectangle ThumbRect()
        {
            int min, maxVal, large, range, val;
            GetMetrics(out min, out maxVal, out large, out range, out val);
            var area = TrackArea();
            if (maxVal <= min || area.Height <= 16) return area;

            int thumbH = Math.Max(28, (int)Math.Round(area.Height * ((double)large / range)));
            if (thumbH > area.Height) thumbH = area.Height;
            int travel = Math.Max(1, area.Height - thumbH);
            double ratio = (double)(val - min) / (maxVal - min);
            int y = area.Top + (int)Math.Round(travel * ratio);
            return new Rectangle(area.Left, y, area.Width, thumbH);
        }

        void SetFromThumbTop(int thumbTop)
        {
            int min, maxVal, large, range, val;
            GetMetrics(out min, out maxVal, out large, out range, out val);
            if (maxVal <= min) return;
            var area = TrackArea();
            var tr = ThumbRect();
            int travel = Math.Max(1, area.Height - tr.Height);
            double ratio = (double)(thumbTop - area.Top) / travel;
            if (ratio < 0.0) ratio = 0.0;
            if (ratio > 1.0) ratio = 1.0;
            int next = min + (int)Math.Round(ratio * (maxVal - min));
            applyScrollValue(next);
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hoverTrack = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hoverTrack = false;
            hoverThumb = false;
            if (!dragging) Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging)
            {
                SetFromThumbTop(e.Y - dragOffsetY);
                return;
            }
            bool ht = ThumbRect().Contains(e.Location);
            if (ht != hoverThumb)
            {
                hoverThumb = ht;
                Cursor = ht ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            var area = TrackArea();
            if (e.Y < area.Top - 2) return;
            var tr = ThumbRect();
            if (tr.Contains(e.Location))
            {
                dragging = true;
                dragOffsetY = e.Y - tr.Top;
                Capture = true;
                Invalidate();
            }
            else
            {
                SetFromThumbTop(e.Y - tr.Height / 2);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (dragging)
            {
                dragging = false;
                Capture = false;
                Invalidate();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (forwardWheel != null) forwardWheel(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var full = ClientRectangle;
            if (full.Width <= 1 || full.Height <= 1) return;

            bool light = PoeTheme.IsLight;
            using (var bg = new SolidBrush(PoeTheme.BgInput))
                g.FillRectangle(bg, full);
            PoeTheme.DrawWindowWatermark(g, this, full);

            int hdrY = HeaderCutY();
            if (hdrY > 0)
            {
                using (var hb = new SolidBrush(PoeTheme.BgCardHeadTop))
                    g.FillRectangle(hb, 0, 0, full.Width, hdrY);
                using (var hp = new Pen(PoeTheme.BorderBronze, 1f))
                    g.DrawLine(hp, 0, hdrY - 1, full.Width, hdrY - 1);
            }

            using (var sep = new Pen(Color.FromArgb(light ? 120 : 90, PoeTheme.BorderSubtle), 1f))
                g.DrawLine(sep, 0, hdrY, 0, full.Height);

            var area = TrackArea();
            var rail = new Rectangle(area.Left + 2, area.Top, Math.Max(4, area.Width - 4), Math.Max(8, area.Height));
            Color railCol = light ? Color.FromArgb(234, 228, 215) : Color.FromArgb(26, 24, 29);
            var prevSm = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var rPath = PoeTheme.CreateRoundedRect(rail, 2))
            using (var rb = new SolidBrush(railCol))
                g.FillPath(rb, rPath);

            var tr = ThumbRect();
            if (tr.Width <= 1 || tr.Height <= 2) { g.SmoothingMode = prevSm; return; }

            Color tTop, tBot, tBorder;
            if (dragging)
            {
                tTop = PoeTheme.Gold;
                tBot = PoeTheme.BorderGold;
                tBorder = light ? PoeTheme.BorderBronzeHi : PoeTheme.Gold;
            }
            else if (hoverThumb || hoverTrack)
            {
                tTop = light ? Color.FromArgb(204, 164, 92) : PoeTheme.GoldSoft;
                tBot = light ? Color.FromArgb(174, 132, 60) : PoeTheme.BorderGold;
                tBorder = light ? PoeTheme.BorderBronzeHi : PoeTheme.Gold;
            }
            else
            {
                tTop = light ? Color.FromArgb(212, 180, 120) : PoeTheme.BorderBronzeHi;
                tBot = light ? Color.FromArgb(188, 148, 78) : PoeTheme.BorderBronze;
                tBorder = light ? PoeTheme.BorderGold : PoeTheme.BorderBronzeHi;
            }

            var thumbDraw = new Rectangle(tr.X, tr.Y, Math.Max(4, tr.Width - 1), Math.Max(6, tr.Height - 1));
            using (var tPath = PoeTheme.CreateRoundedRect(thumbDraw, 3))
            {
                using (var tb = new LinearGradientBrush(tr, tTop, tBot, LinearGradientMode.Horizontal))
                    g.FillPath(tb, tPath);
                using (var tp = new Pen(tBorder, 1f))
                    g.DrawPath(tp, tPath);
            }
            g.SmoothingMode = prevSm;

            if (tr.Height >= 42)
            {
                Color dotCol = light ? Color.FromArgb(145, 255, 252, 244) : Color.FromArgb(120, 14, 12, 18);
                int cy = tr.Top + tr.Height / 2;
                int dx = tr.Left + 2;
                int dw = Math.Max(2, tr.Width - 4);
                using (var dp = new Pen(dotCol, 1f))
                {
                    g.DrawLine(dp, dx, cy - 4, dx + dw - 1, cy - 4);
                    g.DrawLine(dp, dx, cy, dx + dw - 1, cy);
                    g.DrawLine(dp, dx, cy + 4, dx + dw - 1, cy + 4);
                }
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Poe2Optimizer
{
    /// <summary>Аккуратная выпадающая кнопка выбора профиля оптимизации в стиле Path of Exile 2.</summary>
    public class PoeProfileButton : Control
    {
        readonly ContextMenuStrip menu;
        readonly Dictionary<Profile, ToolStripMenuItem> items = new Dictionary<Profile, ToolStripMenuItem>();
        Profile selected = Profile.MaxFps;
        Profile? recommended;
        bool hover, pressed;
        string displayText = "";

        public event EventHandler SelectedProfileChanged;

        static readonly Profile[] Order =
        {
            Profile.UltraPerf,
            Profile.MaxFps,
            Profile.Vram8Gb,
            Profile.Balanced,
            Profile.LaptopCool,
            Profile.Endgame,
            Profile.Quality,
            Profile.WeakPc
        };

        public PoeProfileButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            Font = PoeTheme.FontButton;
            ForeColor = PoeTheme.Gold;
            Cursor = Cursors.Hand;
            TabStop = true;
            Margin = new Padding(0, 0, 12, 4);

            menu = new ContextMenuStrip
            {
                Renderer = new PoeMenuRenderer(),
                BackColor = PoeTheme.BgSurface,
                ForeColor = PoeTheme.TextPrimary,
                Font = PoeTheme.FontBody,
                ShowImageMargin = true,
                ShowCheckMargin = true
            };
            foreach (var pr in Order)
            {
                var p = pr;
                var mi = new ToolStripMenuItem { Tag = p, Padding = new Padding(4, 5, 14, 5) };
                mi.Click += (s, e) => SelectedProfile = p;
                items[p] = mi;
                menu.Items.Add(mi);
            }
            RefreshLocale();
        }

        public Profile SelectedProfile
        {
            get { return selected; }
            set
            {
                bool changed = selected != value;
                selected = value;
                SyncTextAndChecks();
                if (changed && SelectedProfileChanged != null)
                    SelectedProfileChanged(this, EventArgs.Empty);
            }
        }

        public void SetRecommended(Profile rec)
        {
            if (recommended.HasValue && recommended.Value == rec) return;
            recommended = rec;
            RefreshLocale();
        }

        public void RefreshLocale()
        {
            SetItemText(Profile.UltraPerf, Loc.T("prof.ultra"), Loc.T("prof.ultra_sub"));
            SetItemText(Profile.MaxFps, Loc.T("prof.max"), Loc.T("prof.max_sub"));
            SetItemText(Profile.Vram8Gb, Loc.T("prof.vram8"), Loc.T("prof.vram8_sub"));
            SetItemText(Profile.Balanced, Loc.T("prof.bal"), Loc.T("prof.bal_sub"));
            SetItemText(Profile.LaptopCool, Loc.T("prof.laptop"), Loc.T("prof.laptop_sub"));
            SetItemText(Profile.Endgame, Loc.T("prof.end"), Loc.T("prof.end_sub"));
            SetItemText(Profile.Quality, Loc.T("prof.qual"), Loc.T("prof.qual_sub"));
            SetItemText(Profile.WeakPc, Loc.T("prof.weak"), Loc.T("prof.weak_sub"));
            SyncTextAndChecks();
        }

        void SetItemText(Profile p, string title, string sub)
        {
            ToolStripMenuItem mi;
            if (!items.TryGetValue(p, out mi)) return;
            string mark = (recommended.HasValue && recommended.Value == p) ? " " + Loc.T("prof.rec_tag") : "";
            mi.Text = title + mark + "   —   " + sub;
            mi.ToolTipText = sub;
        }

        static string ShortName(Profile p)
        {
            switch (p)
            {
                case Profile.UltraPerf: return Loc.T("prof.ultra");
                case Profile.Vram8Gb: return Loc.T("prof.vram8");
                case Profile.Balanced: return Loc.T("prof.bal");
                case Profile.LaptopCool: return Loc.T("prof.laptop");
                case Profile.Endgame: return Loc.T("prof.end");
                case Profile.Quality: return Loc.T("prof.qual");
                case Profile.WeakPc: return Loc.T("prof.weak");
                default: return Loc.T("prof.max");
            }
        }

        void SyncTextAndChecks()
        {
            displayText = Loc.F("prof.btn", ShortName(selected));
            base.Text = displayText;
            foreach (var kv in items) kv.Value.Checked = kv.Key == selected;
            AutoMeasure();
            Invalidate();
        }

        public void AutoMeasure()
        {
            var sz = TextRenderer.MeasureText(displayText ?? "Profile", Font, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            int w = Math.Max(176, 28 + sz.Width + 28);
            int h = Math.Max(32, PoeTheme.FontButton.Height + 16);
            if (Width != w || Height != h) Size = new Size(w, h);
        }

        public override Size GetPreferredSize(Size proposedSize) { AutoMeasure(); return Size; }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; pressed = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { Focus(); pressed = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); if (pressed) { pressed = false; Invalidate(); } }
        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            menu.BackColor = PoeTheme.BgSurface;
            menu.ForeColor = PoeTheme.TextPrimary;
            SyncTextAndChecks();
            menu.Show(this, new Point(0, Height + 2));
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space || e.KeyCode == Keys.Down) OnClick(EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (r.Width <= 1 || r.Height <= 1) return;

            bool light = PoeTheme.IsLight;
            Color top = light
                ? (pressed ? Color.FromArgb(242, 234, 214) : hover ? Color.FromArgb(255, 252, 243) : Color.FromArgb(255, 255, 255))
                : (pressed ? Color.FromArgb(30, 24, 18) : hover ? Color.FromArgb(54, 43, 30) : Color.FromArgb(38, 31, 24));
            Color bot = light
                ? (pressed ? Color.FromArgb(234, 223, 198) : hover ? Color.FromArgb(248, 240, 218) : Color.FromArgb(249, 245, 234))
                : (pressed ? Color.FromArgb(20, 16, 13) : hover ? Color.FromArgb(34, 27, 20) : Color.FromArgb(23, 19, 17));
            Color border = (hover || Focused) ? (light ? PoeTheme.BorderBronzeHi : PoeTheme.Gold) : PoeTheme.BorderGold;

            g.Clear(PoeTheme.ResolveParentBackColor(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = PoeTheme.CreateRoundedRect(r, 4))
            {
                using (var br = new LinearGradientBrush(r, top, bot, LinearGradientMode.Vertical))
                    g.FillPath(br, path);
                using (var p = new Pen(border, Focused ? 1.4f : 1f))
                    g.DrawPath(p, path);
            }
            g.SmoothingMode = SmoothingMode.Default;

            int dy = pressed ? 1 : 0;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            PoeTheme.DrawDiamond(g, 14f, Height / 2f + dy, 3.6f, PoeTheme.Gold);
            float ax = Width - 13.5f, ay = Height / 2f + dy - 1.2f;
            using (var ap = new Pen(PoeTheme.Gold, 1.45f))
                g.DrawLines(ap, new[] { new PointF(ax - 3.6f, ay), new PointF(ax, ay + 3.6f), new PointF(ax + 3.6f, ay) });
            g.SmoothingMode = SmoothingMode.Default;

            var tr = new Rectangle(24, dy, Math.Max(1, Width - 46), Math.Max(1, Height - 1));
            TextRenderer.DrawText(g, displayText, Font, tr, PoeTheme.Gold,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) menu.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>Компактная карточка оценки комплектующих для Path of Exile 2 (0–100 баллов, ранг S–D).</summary>
    public class PoeScoreCard : Control
    {
        readonly ToolTip tip;
        HardwareScore score;
        readonly List<KeyValuePair<Rectangle, ComponentScore>> hitRects = new List<KeyValuePair<Rectangle, ComponentScore>>();
        string lastTip = "";

        public PoeScoreCard(ToolTip sharedTip)
        {
            tip = sharedTip;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = PoeTheme.BgSurface;
            Height = 96;
            Dock = DockStyle.Top;
        }

        public void SetScore(HardwareScore hs)
        {
            score = hs;
            Invalidate();
        }

        public static Color ColorForScore(int val)
        {
            if (val >= 82) return PoeTheme.Ok;
            if (val >= 64) return PoeTheme.Gold;
            if (val >= 46) return PoeTheme.Warn;
            return PoeTheme.Crit;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (tip == null) return;
            string found = "";
            foreach (var kv in hitRects)
            {
                if (kv.Key.Contains(e.Location))
                {
                    var c = kv.Value;
                    found = string.Format("{0}: {1}/100 ({2})\n{3}", c.Label, c.Score, c.Detail, c.Hint);
                    break;
                }
            }
            if (found != lastTip)
            {
                lastTip = found;
                tip.SetToolTip(this, found);
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (tip != null && lastTip != "") { lastTip = ""; tip.SetToolTip(this, ""); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (r.Width <= 4 || r.Height <= 4) return;
            hitRects.Clear();

            using (var baseBr = new SolidBrush(PoeTheme.BgInput))
                g.FillRectangle(baseBr, ClientRectangle);
            PoeTheme.DrawWindowWatermark(g, this, e.ClipRectangle);
            bool light = PoeTheme.IsLight;
            using (var br = new LinearGradientBrush(r,
                light ? Color.FromArgb(248, 255, 255, 255) : Color.FromArgb(224, PoeTheme.BgSurfaceAlt),
                light ? Color.FromArgb(242, 250, 247, 240) : Color.FromArgb(214, PoeTheme.BgSurface),
                LinearGradientMode.Vertical))
                g.FillRectangle(br, r);
            using (var bp = new Pen(PoeTheme.BorderBronze, 1f))
                g.DrawRectangle(bp, r);
            PoeTheme.DrawCornerAccents(g, new Rectangle(0, 0, Width, Height), light ? Color.FromArgb(145, PoeTheme.BorderGold) : PoeTheme.BorderGold, 4);

            int overall = score != null ? score.Overall : 0;
            string rank = score != null ? score.Rank : "—";
            Color rankColor = score != null ? ColorForScore(overall) : PoeTheme.GoldMuted;

            // Left diamond emblem with overall score
            float cx = 48f, cy = Height / 2f, rad = 30f;
            var outer = new[] { new PointF(cx, cy - rad), new PointF(cx + rad, cy), new PointF(cx, cy + rad), new PointF(cx - rad, cy) };
            var inner = new[] { new PointF(cx, cy - rad + 4), new PointF(cx + rad - 4, cy), new PointF(cx, cy + rad - 4), new PointF(cx - rad + 4, cy) };
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var fbr = new SolidBrush(light ? Color.FromArgb(250, 255, 255, 255) : Color.FromArgb(230, 14, 12, 18))) g.FillPolygon(fbr, outer);
            using (var p1 = new Pen(rankColor, 1.6f)) g.DrawPolygon(p1, outer);
            using (var p2 = new Pen(Color.FromArgb(110, PoeTheme.Gold), 1f)) g.DrawPolygon(p2, inner);
            g.SmoothingMode = SmoothingMode.Default;

            var numRect = new Rectangle((int)(cx - 26), (int)(cy - 18), 52, 24);
            TextRenderer.DrawText(g, score != null ? overall.ToString(CultureInfo.InvariantCulture) : "…",
                PoeTheme.FontDisplay, numRect, rankColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            var rkRect = new Rectangle((int)(cx - 20), (int)(cy + 6), 40, 14);
            TextRenderer.DrawText(g, rank, PoeTheme.FontBadge, rkRect, PoeTheme.GoldSoft,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            // Title & target summary
            int infoX = 90;
            int infoW = Math.Max(160, Math.Min(230, Width / 4));
            TextRenderer.DrawText(g, Loc.T("sc2.title"), PoeTheme.FontBadge,
                new Rectangle(infoX, 17, infoW, 16), PoeTheme.GoldMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            string targetTxt = score != null ? Loc.T(score.TargetKey) : Loc.T("tile.scanning");
            TextRenderer.DrawText(g, targetTxt, PoeTheme.FontBodyBold,
                new Rectangle(infoX, 36, infoW, 20), PoeTheme.TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (score != null && score.Weakest != null)
            {
                string wk = Loc.F("sc2.weak", score.Weakest.Label, score.Weakest.Score);
                TextRenderer.DrawText(g, wk, PoeTheme.FontSmall,
                    new Rectangle(infoX, 58, infoW, 18), score.Weakest.Score < 60 ? PoeTheme.Warn : PoeTheme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            // Vertical divider
            int divX = infoX + infoW + 10;
            using (var dp = new Pen(PoeTheme.BorderSubtle, 1f))
                g.DrawLine(dp, divX, 14, divX, Height - 14);

            // 5 component horizontal score bars arranged in 1 clean row (equal columns)
            if (score == null || score.All.Count == 0) return;
            int areaX = divX + 16;
            int areaW = Math.Max(120, Width - areaX - 16);
            int n = score.All.Count;
            int gap = 14;
            int colW = Math.Max(60, (areaW - gap * (n - 1)) / n);

            for (int i = 0; i < n; i++)
            {
                var c = score.All[i];
                int bx = areaX + i * (colW + gap);
                var cell = new Rectangle(bx, 12, colW, Height - 24);
                hitRects.Add(new KeyValuePair<Rectangle, ComponentScore>(cell, c));

                Color cc = ColorForScore(c.Score);
                bool isWeak = score.Weakest == c && c.Score < 72;

                TextRenderer.DrawText(g, c.Label.ToUpperInvariant(), PoeTheme.FontSmallBold,
                    new Rectangle(bx, 18, colW - 38, 16), isWeak ? PoeTheme.Warn : PoeTheme.GoldSoft,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                TextRenderer.DrawText(g, c.Score.ToString(CultureInfo.InvariantCulture), PoeTheme.FontBodyBold,
                    new Rectangle(bx + colW - 38, 16, 38, 18), cc,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                // Bar track
                int barY = 41;
                int barH = 10;
                var track = new Rectangle(bx, barY, colW, barH);
                using (var tbr = new SolidBrush(light ? Color.FromArgb(255, 236, 230, 216) : Color.FromArgb(240, 12, 11, 16)))
                    g.FillRectangle(tbr, track);
                int fillW = Math.Max(2, (int)Math.Round((colW - 2) * (Math.Max(0, Math.Min(100, c.Score)) / 100.0)));
                var fill = new Rectangle(bx + 1, barY + 1, fillW, barH - 2);
                if (fill.Width > 0)
                {
                    using (var fbr = new LinearGradientBrush(fill, PoeTheme.Blend(cc, Color.Black, 0.35f), cc, LinearGradientMode.Horizontal))
                        g.FillRectangle(fbr, fill);
                }
                using (var tp = new Pen(isWeak ? PoeTheme.Warn : PoeTheme.BorderBronze, 1f))
                    g.DrawRectangle(tp, track);

                // Tick marks at 25/50/75%
                using (var tk = new Pen(light ? Color.FromArgb(115, 255, 255, 255) : Color.FromArgb(75, 10, 9, 12), 1f))
                {
                    g.DrawLine(tk, bx + colW / 4, barY + 1, bx + colW / 4, barY + barH - 1);
                    g.DrawLine(tk, bx + colW / 2, barY + 1, bx + colW / 2, barY + barH - 1);
                    g.DrawLine(tk, bx + colW * 3 / 4, barY + 1, bx + colW * 3 / 4, barY + barH - 1);
                }

                // Detail subline
                TextRenderer.DrawText(g, c.Detail ?? "", PoeTheme.FontSmall,
                    new Rectangle(bx, 58, colW, 18), PoeTheme.TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }

    /// <summary>Живой график нагрузки CPU/GPU/VRAM/Температуры/Частоты в стиле Path of Exile 2 с наведением.</summary>
    public class PoeLoadChart : Control
    {
        public sealed class PointData
        {
            public double Time;
            public double Gpu = -1;
            public double Cpu = -1;
            public double Core = -1;
            public double VramPct = -1;
            public double VramMB = -1;
            public double Temp = -1;
            public double EffMHz = -1;
        }

        readonly List<PointData> data = new List<PointData>();
        const int MaxPoints = 90;
        bool throttleMode;
        double refMHz = 5000;
        int hoverIdx = -1;
        Rectangle plotRect;

        static Color ColGpu { get { return PoeTheme.Gold; } }
        static Color ColCore { get { return PoeTheme.IsLight ? Color.FromArgb(196, 52, 44) : Color.FromArgb(228, 98, 86); } }
        static Color ColCpu { get { return PoeTheme.IsLight ? Color.FromArgb(36, 106, 178) : Color.FromArgb(124, 174, 224); } }
        static Color ColVram { get { return PoeTheme.IsLight ? Color.FromArgb(26, 134, 68) : Color.FromArgb(108, 194, 132); } }
        static Color ColTemp { get { return PoeTheme.IsLight ? Color.FromArgb(194, 118, 16) : Color.FromArgb(238, 162, 68); } }

        public PoeLoadChart()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = PoeTheme.BgInput;
            Dock = DockStyle.Fill;
        }

        public void Reset(bool isThrottleMode, double cpuBaseMHz)
        {
            data.Clear();
            throttleMode = isThrottleMode;
            refMHz = cpuBaseMHz > 1000 ? cpuBaseMHz * 1.45 : 5000;
            hoverIdx = -1;
            Invalidate();
        }

        public void AddSample(Sample s, long vramTotalMB)
        {
            if (s == null) return;
            if (s.EffMHz > refMHz) refMHz = Math.Ceiling(s.EffMHz / 500.0) * 500.0;
            var pt = new PointData
            {
                Time = s.Time,
                Gpu = s.GpuUtil,
                Cpu = s.CpuTotal,
                Core = s.CpuMaxCore,
                VramMB = s.VramMB,
                VramPct = (s.VramMB >= 0 && vramTotalMB > 0) ? Math.Min(100.0, s.VramMB * 100.0 / vramTotalMB) : -1,
                Temp = s.GpuTemp > 0 ? s.GpuTemp : s.ZoneTempC,
                EffMHz = s.EffMHz
            };
            data.Add(pt);
            if (data.Count > MaxPoints) data.RemoveAt(0);
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (data.Count < 2 || !plotRect.Contains(e.Location))
            {
                if (hoverIdx != -1) { hoverIdx = -1; Invalidate(); }
                return;
            }
            double frac = (double)(e.X - plotRect.Left) / Math.Max(1, plotRect.Width);
            int idx = Math.Max(0, Math.Min(data.Count - 1, (int)Math.Round(frac * (data.Count - 1))));
            if (idx != hoverIdx) { hoverIdx = idx; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverIdx != -1) { hoverIdx = -1; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var bg = new SolidBrush(PoeTheme.BgInput))
                g.FillRectangle(bg, ClientRectangle);
            PoeTheme.DrawWindowWatermark(g, this, e.ClipRectangle);
            using (var shade = new SolidBrush(Color.FromArgb(190, PoeTheme.BgInput)))
                g.FillRectangle(shade, ClientRectangle);

            int padL = 42, padR = 14, padT = 34, padB = 22;
            plotRect = new Rectangle(padL, padT, Math.Max(40, Width - padL - padR), Math.Max(40, Height - padT - padB));

            // Legend strip at top
            DrawLegend(g, 12, 7, Width - 24);

            // Grid background
            using (var pbg = new SolidBrush(PoeTheme.IsLight ? Color.FromArgb(232, 252, 251, 248) : Color.FromArgb(145, 10, 9, 13)))
                g.FillRectangle(pbg, plotRect);
            using (var gridPen = new Pen(Color.FromArgb(72, PoeTheme.BorderBronze), 1f))
            {
                for (int i = 0; i <= 4; i++)
                {
                    int pct = i * 25;
                    int y = plotRect.Bottom - (int)Math.Round(plotRect.Height * pct / 100.0);
                    g.DrawLine(gridPen, plotRect.Left, y, plotRect.Right, y);
                    var lr = new Rectangle(2, y - 8, padL - 6, 16);
                    TextRenderer.DrawText(g, pct + "%", PoeTheme.FontBadge, lr, PoeTheme.TextDisabled,
                        TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
            }
            using (var border = new Pen(PoeTheme.BorderSubtle, 1f))
                g.DrawRectangle(border, plotRect);

            if (data.Count == 0)
            {
                TextRenderer.DrawText(g, Loc.T("chart.idle"), PoeTheme.FontBody, plotRect, PoeTheme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                return;
            }

            // Time axis min/max labels
            string t0 = FormatSec(data[0].Time);
            string t1 = FormatSec(data[data.Count - 1].Time);
            TextRenderer.DrawText(g, t0, PoeTheme.FontBadge, new Rectangle(plotRect.Left, plotRect.Bottom + 3, 60, 15), PoeTheme.TextDisabled, TextFormatFlags.Left | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, t1, PoeTheme.FontBadge, new Rectangle(plotRect.Right - 60, plotRect.Bottom + 3, 60, 15), PoeTheme.TextDisabled, TextFormatFlags.Right | TextFormatFlags.NoPrefix);

            g.SetClip(new Rectangle(plotRect.Left + 1, plotRect.Top + 1, plotRect.Width - 1, plotRect.Height - 1));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (throttleMode)
            {
                DrawSeries(g, p => p.Cpu, ColCpu, true, false, 1.8f);
                DrawSeries(g, p => p.EffMHz > 0 ? Math.Min(100.0, p.EffMHz * 100.0 / refMHz) : -1, ColGpu, true, false, 2.2f);
                DrawSeries(g, p => p.Temp > 0 ? Math.Min(100.0, p.Temp) : -1, ColCore, false, true, 1.7f);
            }
            else
            {
                DrawSeries(g, p => p.VramPct, ColVram, false, false, 1.5f);
                DrawSeries(g, p => p.Cpu, ColCpu, false, false, 1.5f);
                DrawSeries(g, p => p.Core, ColCore, true, false, 1.9f);
                DrawSeries(g, p => p.Gpu, ColGpu, true, false, 2.2f);
                DrawSeries(g, p => p.Temp > 0 ? Math.Min(100.0, p.Temp) : -1, ColTemp, false, true, 1.5f);
            }

            // Hover crosshair
            if (hoverIdx >= 0 && hoverIdx < data.Count && data.Count >= 2)
            {
                float hx = plotRect.Left + (float)hoverIdx / (data.Count - 1) * plotRect.Width;
                using (var hp = new Pen(Color.FromArgb(140, PoeTheme.GoldSoft), 1f) { DashStyle = DashStyle.Dot })
                    g.DrawLine(hp, hx, plotRect.Top, hx, plotRect.Bottom);
            }

            g.SmoothingMode = SmoothingMode.Default;
            g.ResetClip();

            if (hoverIdx >= 0 && hoverIdx < data.Count)
                DrawHoverTooltip(g, hoverIdx);
        }

        void DrawLegend(Graphics g, int x, int y, int maxW)
        {
            var last = data.Count > 0 ? data[data.Count - 1] : null;
            var entries = new List<Tuple<Color, string, bool>>();
            string pk = Loc.T("chart.peak");
            if (throttleMode)
            {
                entries.Add(Tuple.Create(ColGpu, FormatLegend(Loc.T("chart.mhz"), last != null ? last.EffMHz : -1, MaxOf(p => p.EffMHz), " " + Loc.T("mon.mhz"), pk), false));
                entries.Add(Tuple.Create(ColCpu, FormatLegend(Loc.T("chart.cpu"), last != null ? last.Cpu : -1, MaxOf(p => p.Cpu), "%", pk), false));
                entries.Add(Tuple.Create(ColCore, FormatLegend(Loc.T("chart.temp"), last != null ? last.Temp : -1, MaxOf(p => p.Temp), "°C", pk), true));
            }
            else
            {
                entries.Add(Tuple.Create(ColGpu, FormatLegend(Loc.T("chart.gpu"), last != null ? last.Gpu : -1, MaxOf(p => p.Gpu), "%", pk), false));
                entries.Add(Tuple.Create(ColCore, FormatLegend(Loc.T("chart.core"), last != null ? last.Core : -1, MaxOf(p => p.Core), "%", pk), false));
                entries.Add(Tuple.Create(ColCpu, FormatLegend(Loc.T("chart.cpu"), last != null ? last.Cpu : -1, MaxOf(p => p.Cpu), "%", pk), false));
                entries.Add(Tuple.Create(ColVram, FormatLegend(Loc.T("chart.vram"), last != null ? last.VramPct : -1, MaxOf(p => p.VramPct), "%", pk), false));
                entries.Add(Tuple.Create(ColTemp, FormatLegend(Loc.T("chart.temp"), last != null ? last.Temp : -1, MaxOf(p => p.Temp), "°C", pk), true));
            }

            int cx = x;
            foreach (var it in entries)
            {
                var sz = TextRenderer.MeasureText(it.Item2, PoeTheme.FontSmallBold, new Size(int.MaxValue, 20), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                int itemW = 16 + sz.Width + 14;
                if (cx + itemW > x + maxW && cx > x) break;
                using (var pen = new Pen(it.Item1, 2.2f))
                {
                    if (it.Item3) pen.DashStyle = DashStyle.Dash;
                    g.DrawLine(pen, cx, y + 10, cx + 12, y + 10);
                }
                TextRenderer.DrawText(g, it.Item2, PoeTheme.FontSmallBold, new Rectangle(cx + 16, y, sz.Width + 2, 20),
                    it.Item1, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                cx += itemW;
            }
        }

        double MaxOf(Func<PointData, double> sel)
        {
            double m = -1;
            foreach (var d in data) { double v = sel(d); if (v > m) m = v; }
            return m;
        }

        static string FormatLegend(string name, double cur, double peak, string unit, string pkWord)
        {
            if (cur < 0 && peak < 0) return name + ": —";
            return string.Format(CultureInfo.InvariantCulture, "{0}: {1:0}{2} ({3} {4:0})",
                name, Math.Max(0, cur), unit, pkWord, Math.Max(0, peak));
        }

        void DrawSeries(Graphics g, Func<PointData, double> sel, Color color, bool fillArea, bool dashed, float width)
        {
            var seg = new List<PointF>();
            int denom = Math.Max(1, data.Count - 1);
            for (int i = 0; i < data.Count; i++)
            {
                double v = sel(data[i]);
                if (v < 0) { FlushSegment(g, seg, color, fillArea, dashed, width); seg.Clear(); continue; }
                float px = data.Count == 1 ? plotRect.Left + plotRect.Width / 2f : plotRect.Left + (float)i / denom * plotRect.Width;
                float py = plotRect.Bottom - (float)(Math.Max(0, Math.Min(100, v)) / 100.0 * (plotRect.Height - 4)) - 2f;
                seg.Add(new PointF(px, py));
            }
            FlushSegment(g, seg, color, fillArea, dashed, width);
        }

        void FlushSegment(Graphics g, List<PointF> pts, Color color, bool fillArea, bool dashed, float width)
        {
            if (pts.Count == 0) return;
            if (pts.Count == 1)
            {
                using (var br = new SolidBrush(color))
                    g.FillEllipse(br, pts[0].X - 2.5f, pts[0].Y - 2.5f, 5f, 5f);
                return;
            }
            if (fillArea)
            {
                using (var path = new GraphicsPath())
                {
                    path.AddLine(pts[0].X, plotRect.Bottom, pts[0].X, pts[0].Y);
                    path.AddLines(pts.ToArray());
                    path.AddLine(pts[pts.Count - 1].X, pts[pts.Count - 1].Y, pts[pts.Count - 1].X, plotRect.Bottom);
                    path.CloseFigure();
                    using (var br = new LinearGradientBrush(plotRect, Color.FromArgb(52, color), Color.FromArgb(4, color), LinearGradientMode.Vertical))
                        g.FillPath(br, path);
                }
            }
            using (var pen = new Pen(color, width) { LineJoin = LineJoin.Round })
            {
                if (dashed) pen.DashStyle = DashStyle.Dash;
                g.DrawLines(pen, pts.ToArray());
            }
        }

        void DrawHoverTooltip(Graphics g, int idx)
        {
            var p = data[idx];
            var lines = new List<string> { FormatSec(p.Time) };
            if (p.Gpu >= 0 && !throttleMode) lines.Add(string.Format(CultureInfo.InvariantCulture, "{0}: {1:0}%", Loc.T("chart.gpu"), p.Gpu));
            if (p.Core >= 0 && !throttleMode) lines.Add(string.Format(CultureInfo.InvariantCulture, "{0}: {1:0}%", Loc.T("chart.core"), p.Core));
            if (p.Cpu >= 0) lines.Add(string.Format(CultureInfo.InvariantCulture, "{0}: {1:0}%", Loc.T("chart.cpu"), p.Cpu));
            if (p.EffMHz > 0 && throttleMode) lines.Add(string.Format(CultureInfo.InvariantCulture, "{0}: {1:0} {2}", Loc.T("chart.mhz"), p.EffMHz, Loc.T("mon.mhz")));
            if (p.VramMB >= 0 && !throttleMode) lines.Add(string.Format(CultureInfo.InvariantCulture, "{0}: {1:0} {2}", Loc.T("chart.vram"), p.VramMB, Loc.T("mon.mb")));
            if (p.Temp > 0) lines.Add(string.Format(CultureInfo.InvariantCulture, "{0}: {1:0}°C", Loc.T("chart.temp"), p.Temp));

            string txt = string.Join("\n", lines);
            var sz = TextRenderer.MeasureText(txt, PoeTheme.FontMonoSmall, new Size(220, 200), TextFormatFlags.NoPrefix);
            int bw = sz.Width + 16, bh = sz.Height + 10;
            int hx = plotRect.Left + (int)Math.Round((double)idx / Math.Max(1, data.Count - 1) * plotRect.Width);
            int bx = hx + 12 + bw <= plotRect.Right ? hx + 12 : Math.Max(plotRect.Left + 4, hx - bw - 12);
            int by = plotRect.Top + 8;
            var box = new Rectangle(bx, by, bw, bh);
            using (var br = new SolidBrush(Color.FromArgb(238, PoeTheme.BgHeader))) g.FillRectangle(br, box);
            using (var pen = new Pen(PoeTheme.BorderGold, 1f)) g.DrawRectangle(pen, box);
            TextRenderer.DrawText(g, txt, PoeTheme.FontMonoSmall, new Rectangle(bx + 8, by + 5, sz.Width, sz.Height), PoeTheme.TextPrimary, TextFormatFlags.NoPrefix);
        }

        static string FormatSec(double sec)
        {
            int s = Math.Max(0, (int)Math.Round(sec));
            return (s / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (s % 60).ToString("00", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Единый безопасный диалог очистки кэша шейдеров (PoE 2 + опционально GPU).</summary>
    public sealed class CacheCleanDialog : Form
    {
        readonly long poeBytes;
        readonly long gpuBytes;
        PoeCheckBox cbGpu;
        PoeButton btnGo;

        public bool IncludeGpuCache { get { return cbGpu != null && cbGpu.Visible && cbGpu.Checked; } }

        public CacheCleanDialog(SystemReport r)
        {
            poeBytes = r != null ? r.Game.ShaderCacheBytes : 0;
            gpuBytes = r != null ? r.Game.GpuCacheBytes : 0;

            Text = Loc.T("cc.title");
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = PoeTheme.BgCanvas;
            ForeColor = PoeTheme.TextPrimary;
            Font = PoeTheme.FontBody;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(520, 360);
            var ico = PoeTheme.LoadAppIcon();
            if (ico != null) Icon = ico;

            BuildUi(r);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            PoeTheme.ApplyDarkTitleBar(Handle);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var p = new Pen(PoeTheme.BorderBronze, 1f))
                e.Graphics.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            PoeTheme.DrawCornerAccents(e.Graphics, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height), PoeTheme.BorderGold, 5);
        }

        void BuildUi(SystemReport r)
        {
            int pad = 18, y = 16, innerW = ClientSize.Width - pad * 2;
            Controls.Add(new Label { Text = Loc.T("cc.head"), Font = PoeTheme.FontSection, ForeColor = PoeTheme.Gold, Location = new Point(pad, y), Size = new Size(innerW, 22) });
            y += 28;

            Controls.Add(new Label { Text = Loc.F("cc.poe_sec", Util.Bytes(poeBytes)), Font = PoeTheme.FontSmallBold, ForeColor = PoeTheme.GoldSoft, Location = new Point(pad, y), Size = new Size(innerW, 18) });
            y += 22;

            var poeLines = new List<string>();
            if (r != null && r.Game.ShaderCacheBreakdown.Count > 0)
                foreach (var kv in r.Game.ShaderCacheBreakdown) poeLines.Add("  • " + kv.Key + "  —  " + Util.Bytes(kv.Value));
            else
                poeLines.Add("  " + Loc.T("cc.none_found"));

            int poeH = Math.Min(96, Math.Max(26, poeLines.Count * 19 + 8));
            var lblPoe = new Label
            {
                Text = string.Join("\n", poeLines),
                Font = PoeTheme.FontMonoSmall,
                ForeColor = PoeTheme.TextSecondary,
                BackColor = PoeTheme.BgInput,
                Padding = new Padding(6, 4, 6, 4),
                Location = new Point(pad, y),
                Size = new Size(innerW, poeH)
            };
            Controls.Add(lblPoe);
            y += poeH + 12;

            cbGpu = new PoeCheckBox(Loc.F("cc.gpu_cb", Util.Bytes(gpuBytes)), poeBytes == 0 && gpuBytes > 0)
            {
                Location = new Point(pad, y),
                BackColor = PoeTheme.BgCanvas,
                Visible = gpuBytes > 0
            };
            cbGpu.CheckedChanged += (s, e) => UpdateBtn();
            Controls.Add(cbGpu);
            if (cbGpu.Visible)
            {
                y += cbGpu.Height + 4;
                var gpuLines = r.Game.GpuCacheEntries.Where(x => x.Bytes > 0)
                    .Select(x => "  • " + x.Label + "  —  " + Util.Bytes(x.Bytes)).ToList();
                int gpuH = Math.Min(96, Math.Max(24, gpuLines.Count * 19 + 8));
                Controls.Add(new Label
                {
                    Text = string.Join("\n", gpuLines),
                    Font = PoeTheme.FontMonoSmall,
                    ForeColor = PoeTheme.TextMuted,
                    BackColor = PoeTheme.BgInput,
                    Padding = new Padding(6, 4, 6, 4),
                    Location = new Point(pad, y),
                    Size = new Size(innerW, gpuH)
                });
                y += gpuH + 12;
            }

            Controls.Add(new Label
            {
                Text = Loc.T("cc.note"),
                Font = PoeTheme.FontSmall,
                ForeColor = PoeTheme.GoldMuted,
                Location = new Point(pad, y),
                Size = new Size(innerW, 38)
            });
            y += 46;

            var btnCancel = new PoeButton { Text = Loc.T("ac.cancel"), ButtonStyle = PoeButtonStyle.Standard };
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            btnGo = new PoeButton { Text = Loc.F("cc.btn_go", Util.Bytes(poeBytes)), ButtonStyle = PoeButtonStyle.Primary };
            btnGo.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
            btnCancel.Location = new Point(pad + innerW - btnCancel.Width, y);
            Controls.Add(btnGo);
            Controls.Add(btnCancel);
            UpdateBtn(btnCancel);

            ClientSize = new Size(ClientSize.Width, y + btnCancel.Height + 16);
        }

        void UpdateBtn(PoeButton cancelRef = null)
        {
            long total = poeBytes + (IncludeGpuCache ? gpuBytes : 0);
            btnGo.Text = Loc.F("cc.btn_go", Util.Bytes(total));
            btnGo.Enabled = total > 0;
            int right = cancelRef != null ? cancelRef.Left - 10 : ClientSize.Width - 120;
            if (cancelRef == null)
            {
                foreach (Control c in Controls)
                    if (c is PoeButton && c != btnGo) { right = c.Left - 10; break; }
            }
            btnGo.Location = new Point(right - btnGo.Width, btnGo.Top == 0 && cancelRef != null ? cancelRef.Top : btnGo.Top);
        }
    }

    /// <summary>Окно проверки актуальности драйверов, рантаймов и лимита кэша NVIDIA.</summary>
    public sealed class DriversDialog : Form
    {
        readonly PoeDataGridView grid;
        readonly PoeButton btnOpen;

        public DriversDialog(DriverReport dr)
        {
            Text = Loc.T("drv.dlg_title");
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = PoeTheme.BgCanvas;
            ForeColor = PoeTheme.TextPrimary;
            Font = PoeTheme.FontBody;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(860, 480);
            MinimumSize = new Size(680, 360);
            var ico = PoeTheme.LoadAppIcon();
            if (ico != null) Icon = ico;

            var top = new Panel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(18, 12, 18, 6), BackColor = PoeTheme.BgHeader };
            top.Controls.Add(new Label { Text = Loc.T("drv.dlg_title"), Font = PoeTheme.FontDialogTitle, ForeColor = PoeTheme.TextPrimary, Dock = DockStyle.Top, Height = 23, AutoEllipsis = true });
            var drvSub = new Label { Text = Loc.T("drv.dlg_sub"), Font = PoeTheme.FontSmall, ForeColor = PoeTheme.TextMuted, Dock = DockStyle.Fill, AutoEllipsis = true };
            top.Controls.Add(drvSub);
            drvSub.BringToFront();

            var bot = new Panel { Dock = DockStyle.Bottom, Height = 48, Padding = new Padding(16, 8, 16, 8), BackColor = PoeTheme.BgHeader };
            var btnClose = new PoeButton { Text = Loc.T("drv.close"), ButtonStyle = PoeButtonStyle.Standard, Dock = DockStyle.Right };
            btnClose.Click += (s, e) => Close();
            var spacer = new Panel { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };
            btnOpen = new PoeButton { Text = Loc.T("drv.open_url"), ButtonStyle = PoeButtonStyle.Primary, Dock = DockStyle.Right, Enabled = false };
            btnOpen.Click += (s, e) => OpenSelectedUrl();
            bot.Controls.Add(btnOpen);
            bot.Controls.Add(spacer);
            bot.Controls.Add(btnClose);

            grid = new PoeDataGridView { Dock = DockStyle.Fill, ReadOnly = true };
            PoeTheme.StyleGrid(grid);
            grid.Columns.Add(Col(Loc.T("drv.col_cat"), 10, 68));
            grid.Columns.Add(Col(Loc.T("drv.col_name"), 34, 180));
            grid.Columns.Add(Col(Loc.T("drv.col_ver"), 20, 120));
            grid.Columns.Add(Col(Loc.T("drv.col_date"), 12, 82));
            grid.Columns.Add(Col(Loc.T("drv.col_st"), 24, 140));
            grid.SelectionChanged += (s, e) => UpdateOpenBtn();
            grid.CellDoubleClick += (s, e) => OpenSelectedUrl();

            if (dr != null)
            {
                foreach (var it in dr.Items)
                {
                    string ver = string.IsNullOrEmpty(it.Note) ? it.Version : it.Version + "\n" + it.Note;
                    string dt = it.Date.HasValue ? it.Date.Value.ToString("dd.MM.yyyy") : "—";
                    int idx = grid.Rows.Add(it.Category, it.Name, ver, dt, it.StatusText);
                    var row = grid.Rows[idx];
                    row.Tag = it;
                    Color sc = it.Status == Severity.Critical ? PoeTheme.Crit
                             : it.Status == Severity.Warning ? PoeTheme.Warn
                             : it.Status == Severity.Ok ? PoeTheme.Ok
                             : PoeTheme.TextSecondary;
                    row.Cells[4].Style.ForeColor = sc;
                    row.Cells[4].Style.SelectionForeColor = sc;
                    row.Cells[4].Style.Font = PoeTheme.FontSmallBold;
                }
            }

            BackColor = PoeTheme.BgInput;
            grid.RowTemplate.MinimumHeight = 34;
            Controls.Add(grid);
            Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = PoeTheme.BorderSubtle });
            Controls.Add(top);
            Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = PoeTheme.BorderSubtle });
            Controls.Add(bot);
            if (grid.Rows.Count > 0) { grid.Rows[0].Selected = true; UpdateOpenBtn(); }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            PoeTheme.ApplyDarkTitleBar(Handle);
        }

        static DataGridViewTextBoxColumn Col(string h, float w, int min)
        {
            var c = new DataGridViewTextBoxColumn { HeaderText = h, FillWeight = w, MinimumWidth = min, SortMode = DataGridViewColumnSortMode.NotSortable };
            c.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            return c;
        }

        void UpdateOpenBtn()
        {
            var it = grid.SelectedRows.Count > 0 ? grid.SelectedRows[0].Tag as DriverItem : null;
            btnOpen.Enabled = it != null && !string.IsNullOrEmpty(it.DownloadUrl);
        }

        void OpenSelectedUrl()
        {
            var it = grid.SelectedRows.Count > 0 ? grid.SelectedRows[0].Tag as DriverItem : null;
            if (it == null || string.IsNullOrEmpty(it.DownloadUrl)) return;
            try { Process.Start(new ProcessStartInfo(it.DownloadUrl) { UseShellExecute = true }); } catch { }
        }
    }

    /// <summary>Окно пинг-теста шлюзов Path of Exile 2 (TCP / прямой ICMP через физический адаптер).</summary>
    public sealed class PingDialog : Form
    {
        readonly PoeDataGridView grid;
        readonly Label lblSummary;
        readonly Label lblNote;
        readonly PoeButton btnRetest;
        volatile bool cancelled;
        bool running;

        public PingDialog()
        {
            Text = Loc.T("png.title");
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = PoeTheme.BgInput;
            ForeColor = PoeTheme.TextPrimary;
            Font = PoeTheme.FontBody;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(720, 564);
            MinimumSize = new Size(560, 380);
            var ico = PoeTheme.LoadAppIcon();
            if (ico != null) Icon = ico;

            var top = new Panel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(18, 12, 18, 6), BackColor = PoeTheme.BgHeader };
            top.Controls.Add(new Label { Text = Loc.T("png.head_auto"), Font = PoeTheme.FontDialogTitle, ForeColor = PoeTheme.TextPrimary, Dock = DockStyle.Top, Height = 23, AutoEllipsis = true });
            lblSummary = new Label { Text = "...", Font = PoeTheme.FontSmall, ForeColor = PoeTheme.TextMuted, Dock = DockStyle.Fill, AutoEllipsis = true };
            top.Controls.Add(lblSummary);
            lblSummary.BringToFront();
            var topLine = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = PoeTheme.BorderSubtle };

            lblNote = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 28,
                Padding = new Padding(18, 0, 18, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Font = PoeTheme.FontSmall,
                ForeColor = PoeTheme.TextMuted,
                BackColor = PoeTheme.BgSurfaceAlt,
                Text = Loc.T("png.note_anycast"),
                Visible = false
            };

            var botLine = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = PoeTheme.BorderSubtle };
            var bot = new Panel { Dock = DockStyle.Bottom, Height = 48, Padding = new Padding(16, 8, 16, 8), BackColor = PoeTheme.BgHeader };
            var btnClose = new PoeButton { Text = Loc.T("drv.close"), ButtonStyle = PoeButtonStyle.Standard, Dock = DockStyle.Right };
            btnClose.Click += (s, e) => Close();
            var sp = new Panel { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };
            btnRetest = new PoeButton { Text = Loc.T("png.retest"), ButtonStyle = PoeButtonStyle.Primary, Dock = DockStyle.Right };
            btnRetest.Click += async (s, e) => await RunTest();
            bot.Controls.Add(btnRetest);
            bot.Controls.Add(sp);
            bot.Controls.Add(btnClose);

            grid = new PoeDataGridView { Dock = DockStyle.Fill, ReadOnly = true };
            PoeTheme.StyleGrid(grid);
            grid.RowTemplate.MinimumHeight = 35;
            grid.DefaultCellStyle.Padding = new Padding(12, 8, 12, 8);
            grid.AlternatingRowsDefaultCellStyle.Padding = new Padding(12, 8, 12, 8);
            grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(12, 0, 12, 0);
            grid.Columns.Add(Col(Loc.T("png.col_gw"), 30, 150));
            grid.Columns.Add(Col(Loc.T("png.col_reg"), 10, 54));
            grid.Columns.Add(Col(Loc.T("png.col_ping"), 16, 82));
            grid.Columns.Add(Col(Loc.T("png.col_jit"), 14, 68));
            grid.Columns.Add(Col(Loc.T("png.col_loss"), 12, 60));
            grid.Columns.Add(Col(Loc.T("png.col_net"), 18, 92));

            Controls.Add(grid);
            Controls.Add(topLine);
            Controls.Add(top);
            Controls.Add(lblNote);
            Controls.Add(botLine);
            Controls.Add(bot);

            Shown += async (s, e) => await RunTest();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            PoeTheme.ApplyDarkTitleBar(Handle);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            cancelled = true;
            base.OnFormClosing(e);
        }

        static DataGridViewTextBoxColumn Col(string h, float w, int min)
        {
            return new DataGridViewTextBoxColumn { HeaderText = h, FillWeight = w, MinimumWidth = min, SortMode = DataGridViewColumnSortMode.NotSortable };
        }

        async Task RunTest()
        {
            if (running) return;
            running = true;
            cancelled = false;
            btnRetest.Enabled = false;
            lblNote.Visible = false;
            grid.Rows.Clear();
            var gws = PingTester.Gateways;
            lblSummary.Font = PoeTheme.FontSmall;
            lblSummary.ForeColor = PoeTheme.TextMuted;
            lblSummary.Text = Loc.F("png.running", 0, gws.Length);

            var results = new List<PingResult>();
            int done = 0;
            var tasks = gws.Select(gw => Task.Run(() =>
            {
                var r = PingTester.Measure(gw, 3, 1100, () => cancelled);
                int cur = System.Threading.Interlocked.Increment(ref done);
                lock (results) results.Add(r);
                if (!cancelled && !IsDisposed)
                {
                    try
                    {
                        BeginInvoke(new Action(() =>
                        {
                            if (IsDisposed) return;
                            lblSummary.Text = Loc.F("png.running", cur, gws.Length);
                            RenderSorted(results);
                        }));
                    }
                    catch { }
                }
            })).ToArray();

            await Task.WhenAll(tasks);
            running = false;
            if (IsDisposed || cancelled) return;

            var sorted = RenderSorted(results);
            bool crossSpoof = PingTester.HasCrossRegionSpoof(sorted);
            if (crossSpoof)
            {
                foreach (var item in sorted)
                    if (!item.IsAnycast && item.AvgMs >= 0 && item.AvgMs <= 8) item.Intercepted = true;
                sorted = RenderSorted(results);
            }

            lblNote.Visible = sorted.Any(x => x.IsAnycast && x.Ok);
            var best = sorted.FirstOrDefault(x => x.Ok);
            bool anyIntercepted = crossSpoof || sorted.Any(x => x.Intercepted);
            lblSummary.Font = PoeTheme.FontSmallBold;
            if (best != null)
            {
                PingTester.LastBestResult = best;
                string mode = (best.AvgMs <= 55 && best.JitterMs <= 15) ? Loc.T("png.lockstep") : Loc.T("png.predictive");
                lblSummary.ForeColor = PoeTheme.Ok;
                lblSummary.Text = !string.IsNullOrEmpty(best.BypassAdapter)
                    ? Loc.F("png.done_direct", best.Name, best.AvgMs, best.JitterMs, mode, best.BypassAdapter)
                    : Loc.F("png.done_m", best.Name, best.AvgMs, best.JitterMs, mode, best.Method);
            }
            else if (anyIntercepted)
            {
                string tun = PingTester.DetectTunAdapterName();
                lblSummary.ForeColor = PoeTheme.Warn;
                lblSummary.Text = string.IsNullOrEmpty(tun) ? Loc.T("png.vpn_warn") : Loc.F("png.vpn_warn_adp", tun);
            }
            else
            {
                lblSummary.ForeColor = PoeTheme.Warn;
                lblSummary.Text = Loc.T("png.fail");
            }
            btnRetest.Enabled = true;
        }

        List<PingResult> RenderSorted(List<PingResult> raw)
        {
            List<PingResult> list;
            lock (raw)
            {
                PingTester.MarkSharedAnycast(raw);
                list = raw.OrderBy(x => x.Ok ? 0 : x.Intercepted ? 1 : 2)
                          .ThenBy(x => x.IsAnycast ? 1 : 0)
                          .ThenBy(x => x.AvgMs)
                          .ThenBy(x => x.Name)
                          .ToList();
            }
            grid.SuspendLayout();
            grid.Rows.Clear();
            foreach (var r in list)
            {
                string name = r.IsAnycast ? r.Name + "  (CF)" : r.Name;
                string avg = r.Intercepted ? Loc.T("png.vpn_cell") : r.Ok ? r.AvgMs + " ms" : Loc.T("png.timeout");
                string jit = r.Ok ? r.JitterMs + " ms" : "—";
                string loss = r.Intercepted ? "—" : r.LossPct + "%";
                string net = !r.Ok ? "—" : (r.AvgMs <= 55 && r.JitterMs <= 15) ? Loc.T("png.lockstep") : Loc.T("png.predictive");
                int i = grid.Rows.Add(name, r.Region, avg, jit, loss, net);
                var row = grid.Rows[i];
                Color c = r.Intercepted ? PoeTheme.Warn : !r.Ok ? PoeTheme.TextDisabled : r.AvgMs <= 55 ? PoeTheme.Ok : r.AvgMs <= 90 ? PoeTheme.Gold : r.AvgMs <= 130 ? PoeTheme.Warn : PoeTheme.Crit;
                row.Cells[2].Style.ForeColor = c;
                row.Cells[2].Style.SelectionForeColor = c;
                row.Cells[2].Style.Font = PoeTheme.FontBodyBold;
                if (r.IsAnycast)
                {
                    row.Cells[0].Style.ForeColor = PoeTheme.TextSecondary;
                }
                if (!string.IsNullOrEmpty(r.Host))
                {
                    string via = !string.IsNullOrEmpty(r.BypassAdapter) ? r.Method + " (" + r.BypassAdapter + ")" : r.Method;
                    string range = r.Ok ? " · " + Loc.F("png.tt_range", r.MinMs, r.MaxMs) : "";
                    string tt = r.Host + (r.Port > 0 ? ":" + r.Port : "") + (string.IsNullOrEmpty(r.Ip) ? "" : " [" + r.Ip + "]") + " · " + via + range;
                    for (int col = 0; col < row.Cells.Count; col++) row.Cells[col].ToolTipText = tt;
                }
            }
            grid.ResumeLayout();
            grid.SyncScrollBar();
            grid.ClearSelection();
            return list;
        }
    }
}
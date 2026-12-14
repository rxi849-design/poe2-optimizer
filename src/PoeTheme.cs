using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Poe2Optimizer
{
    public enum PoeButtonStyle { Standard, Primary, Danger }

    public static class PoeTheme
    {
        // Палитра Path of Exile 2: строгий вулканический обсидиан (или чистая белая тема) с золотой рамкой
        public static bool IsLight { get; private set; }
        public static event EventHandler Changed;

        public static Color BgCanvas = Color.FromArgb(13, 12, 14);
        public static Color BgHeader = Color.FromArgb(17, 16, 19);
        public static Color BgHeaderTop = Color.FromArgb(22, 20, 24);
        public static Color BgSurface = Color.FromArgb(22, 20, 24);
        public static Color BgSurfaceAlt = Color.FromArgb(27, 25, 30);
        public static Color BgSurfaceHover = Color.FromArgb(36, 33, 39);
        public static Color BgRowSelect = Color.FromArgb(48, 39, 28);
        public static Color BgInput = Color.FromArgb(16, 15, 18);
        public static Color BgBanner = Color.FromArgb(25, 22, 21);
        public static Color BgCardHeadTop = Color.FromArgb(30, 27, 32);
        public static Color BgCardHeadBot = Color.FromArgb(23, 21, 25);

        public static Color BorderSubtle = Color.FromArgb(44, 38, 33);
        public static Color BorderBronze = Color.FromArgb(78, 64, 46);
        public static Color BorderBronzeHi = Color.FromArgb(124, 100, 68);
        public static Color BorderGold = Color.FromArgb(194, 155, 86);

        public static Color Gold = Color.FromArgb(219, 184, 114);
        public static Color GoldSoft = Color.FromArgb(188, 156, 98);
        public static Color GoldMuted = Color.FromArgb(152, 128, 86);

        public static Color TextPrimary = Color.FromArgb(236, 230, 220);
        public static Color TextSecondary = Color.FromArgb(192, 184, 172);
        public static Color TextMuted = Color.FromArgb(150, 143, 132);
        public static Color TextDisabled = Color.FromArgb(112, 106, 98);

        public static Color CrimsonTop = Color.FromArgb(136, 36, 28);
        public static Color CrimsonBot = Color.FromArgb(84, 22, 17);
        public static Color CrimsonHoverTop = Color.FromArgb(164, 46, 36);
        public static Color CrimsonHoverBot = Color.FromArgb(108, 28, 22);

        public static Color Ok = Color.FromArgb(108, 198, 134);
        public static Color Warn = Color.FromArgb(232, 180, 82);
        public static Color Crit = Color.FromArgb(234, 104, 94);
        public static Color Info = Color.FromArgb(138, 180, 222);

        static string ThemePath { get { return Path.Combine(Util.AppDataRoot, "theme.ini"); } }

        public static void LoadSaved(string overrideTheme = null)
        {
            bool light = false;
            if (!string.IsNullOrEmpty(overrideTheme))
            {
                light = string.Equals(overrideTheme, "light", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(overrideTheme, "white", StringComparison.OrdinalIgnoreCase);
            }
            else
            {
                try
                {
                    if (File.Exists(ThemePath))
                    {
                        string txt = File.ReadAllText(ThemePath, Encoding.UTF8).Trim();
                        light = txt.IndexOf("light", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                txt.IndexOf("white", StringComparison.OrdinalIgnoreCase) >= 0;
                    }
                }
                catch { }
            }
            ApplyPalette(light);
        }

        public static void SetLight(bool light, bool save = true)
        {
            if (IsLight == light) return;
            ApplyPalette(light);
            if (save)
            {
                try
                {
                    Directory.CreateDirectory(Util.AppDataRoot);
                    File.WriteAllText(ThemePath, "Theme=" + (light ? "light" : "dark") + "\r\n", Encoding.UTF8);
                }
                catch { }
            }
            var h = Changed;
            if (h != null) h(null, EventArgs.Empty);
        }

        static void ApplyPalette(bool light)
        {
            IsLight = light;
            if (light)
            {
                BgCanvas = Color.FromArgb(244, 241, 235);
                BgHeader = Color.FromArgb(255, 255, 255);
                BgHeaderTop = Color.FromArgb(255, 255, 255);
                BgSurface = Color.FromArgb(255, 255, 255);
                BgSurfaceAlt = Color.FromArgb(250, 248, 244);
                BgSurfaceHover = Color.FromArgb(245, 241, 231);
                BgRowSelect = Color.FromArgb(248, 241, 223);
                BgInput = Color.FromArgb(255, 255, 255);
                BgBanner = Color.FromArgb(253, 250, 242);
                BgCardHeadTop = Color.FromArgb(255, 255, 255);
                BgCardHeadBot = Color.FromArgb(250, 247, 240);

                BorderSubtle = Color.FromArgb(232, 225, 211);
                BorderBronze = Color.FromArgb(210, 198, 176);
                BorderBronzeHi = Color.FromArgb(154, 114, 42);
                BorderGold = Color.FromArgb(184, 144, 72);

                Gold = Color.FromArgb(132, 92, 22);
                GoldSoft = Color.FromArgb(142, 102, 32);
                GoldMuted = Color.FromArgb(130, 104, 60);

                TextPrimary = Color.FromArgb(26, 23, 20);
                TextSecondary = Color.FromArgb(64, 58, 51);
                TextMuted = Color.FromArgb(102, 94, 84);
                TextDisabled = Color.FromArgb(146, 138, 126);

                CrimsonTop = Color.FromArgb(150, 38, 30);
                CrimsonBot = Color.FromArgb(106, 25, 19);
                CrimsonHoverTop = Color.FromArgb(174, 46, 36);
                CrimsonHoverBot = Color.FromArgb(124, 31, 24);

                Ok = Color.FromArgb(20, 122, 60);
                Warn = Color.FromArgb(152, 92, 4);
                Crit = Color.FromArgb(188, 42, 36);
                Info = Color.FromArgb(30, 96, 168);
            }
            else
            {
                BgCanvas = Color.FromArgb(13, 12, 14);
                BgHeader = Color.FromArgb(17, 16, 19);
                BgHeaderTop = Color.FromArgb(22, 20, 24);
                BgSurface = Color.FromArgb(22, 20, 24);
                BgSurfaceAlt = Color.FromArgb(27, 25, 30);
                BgSurfaceHover = Color.FromArgb(36, 33, 39);
                BgRowSelect = Color.FromArgb(48, 39, 28);
                BgInput = Color.FromArgb(16, 15, 18);
                BgBanner = Color.FromArgb(25, 22, 21);
                BgCardHeadTop = Color.FromArgb(30, 27, 32);
                BgCardHeadBot = Color.FromArgb(23, 21, 25);

                BorderSubtle = Color.FromArgb(44, 38, 33);
                BorderBronze = Color.FromArgb(78, 64, 46);
                BorderBronzeHi = Color.FromArgb(124, 100, 68);
                BorderGold = Color.FromArgb(194, 155, 86);

                Gold = Color.FromArgb(219, 184, 114);
                GoldSoft = Color.FromArgb(188, 156, 98);
                GoldMuted = Color.FromArgb(152, 128, 86);

                TextPrimary = Color.FromArgb(236, 230, 220);
                TextSecondary = Color.FromArgb(192, 184, 172);
                TextMuted = Color.FromArgb(150, 143, 132);
                TextDisabled = Color.FromArgb(112, 106, 98);

                CrimsonTop = Color.FromArgb(136, 36, 28);
                CrimsonBot = Color.FromArgb(84, 22, 17);
                CrimsonHoverTop = Color.FromArgb(164, 46, 36);
                CrimsonHoverBot = Color.FromArgb(108, 28, 22);

                Ok = Color.FromArgb(108, 198, 134);
                Warn = Color.FromArgb(232, 180, 82);
                Crit = Color.FromArgb(234, 104, 94);
                Info = Color.FromArgb(138, 180, 222);
            }

            // Пересоздаём водяной знак с подходящей прозрачностью для новой темы
            watermarkLoaded = false;
            watermarkScaledSize = -1;
            if (watermarkScaled != null) { watermarkScaled.Dispose(); watermarkScaled = null; }
            if (watermarkBase != null) { watermarkBase.Dispose(); watermarkBase = null; }
        }

        // Шрифты с безопасным фоллбэком для любой Windows 10/11
        static readonly HashSet<string> InstalledFonts = LoadInstalledFonts();
        static readonly string SerifFamily = PickFont("Constantia", "Palatino Linotype", "Georgia", "Serif");
        static readonly string UiFamily = PickFont("Segoe UI", "Tahoma", "Arial");
        static readonly string UiSemiFamily = PickFont("Segoe UI Semibold", "Segoe UI", "Tahoma");
        static readonly string MonoFamily = PickFont("Cascadia Mono", "Consolas", "Courier New");

        public static readonly Font FontDisplay = MakeFont(SerifFamily, 14.0f, FontStyle.Bold);
        public static readonly Font FontSection = MakeFont(UiSemiFamily, 8.25f, FontStyle.Bold);
        public static readonly Font FontNav = MakeFont(UiSemiFamily, 8.75f, FontStyle.Bold);
        public static readonly Font FontNavBadge = MakeFont(UiSemiFamily, 7.6f, FontStyle.Bold);
        public static readonly Font FontBody = MakeFont(UiFamily, 9.0f, FontStyle.Regular);
        public static readonly Font FontBodyBold = MakeFont(UiSemiFamily, 9.0f, FontStyle.Bold);
        public static readonly Font FontButton = MakeFont(UiSemiFamily, 8.75f, FontStyle.Bold);
        public static readonly Font FontSheet = MakeFont(UiFamily, 8.8f, FontStyle.Regular);
        public static readonly Font FontSheetBold = MakeFont(UiSemiFamily, 8.8f, FontStyle.Bold);
        public static readonly Font FontSmall = MakeFont(UiFamily, 8.25f, FontStyle.Regular);
        public static readonly Font FontSmallBold = MakeFont(UiSemiFamily, 8.0f, FontStyle.Bold);
        public static readonly Font FontBadge = MakeFont(UiSemiFamily, 7.4f, FontStyle.Bold);
        public static readonly Font FontMono = MakeFont(MonoFamily, 8.8f, FontStyle.Regular);
        public static readonly Font FontMonoSmall = MakeFont(MonoFamily, 8.2f, FontStyle.Regular);

        static Bitmap watermarkBase;
        static Bitmap watermarkScaled;
        static int watermarkScaledSize = -1;
        static bool watermarkLoaded;
        public static bool IsResizing;

        public static Icon LoadAppIcon()
        {
            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Poe2Optimizer.app.ico"))
                {
                    if (s != null) return new Icon(s);
                }
            }
            catch { }
            try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            return null;
        }

        static Bitmap GetScaledWatermark(int targetSize)
        {
            if (!watermarkLoaded)
            {
                watermarkLoaded = true;
                try
                {
                    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Poe2Optimizer.bg_knight.png"))
                    {
                        if (s != null)
                        {
                            using (var raw = new Bitmap(s))
                            {
                                var faded = new Bitmap(raw.Width, raw.Height, PixelFormat.Format32bppPArgb);
                                using (var g = Graphics.FromImage(faded))
                                using (var ia = new ImageAttributes())
                                {
                                    var cm = new ColorMatrix { Matrix33 = IsLight ? 0.045f : 0.105f };
                                    ia.SetColorMatrix(cm, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                                    g.DrawImage(raw, new Rectangle(0, 0, raw.Width, raw.Height),
                                        0, 0, raw.Width, raw.Height, GraphicsUnit.Pixel, ia);
                                }
                                watermarkBase = faded;
                            }
                        }
                    }
                }
                catch { watermarkBase = null; }
            }
            if (watermarkBase == null) return null;

            // Во время перетаскивания рамки окна не пересоздаём и не ресэмплируем битмап — мгновенный рендер без лагов
            if (IsResizing && watermarkScaled != null)
                return watermarkScaled;

            if (watermarkScaled != null && watermarkScaledSize == targetSize)
                return watermarkScaled;

            var old = watermarkScaled;
            var next = new Bitmap(targetSize, targetSize, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(next))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.CompositingMode = CompositingMode.SourceCopy;
                g.DrawImage(watermarkBase, new Rectangle(0, 0, targetSize, targetSize));
            }
            watermarkScaled = next;
            watermarkScaledSize = targetSize;
            if (old != null) old.Dispose();
            return watermarkScaled;
        }

        public static void DrawWindowWatermark(Graphics g, Control ctrl, Rectangle? clip = null)
        {
            if (ctrl == null) return;
            // Быстрый расчёт смещения относительно Form без Win32 PointToScreen на каждую ячейку
            int ox = 0, oy = 0;
            Control cur = ctrl;
            Form form = null;
            while (cur != null)
            {
                form = cur as Form;
                if (form != null) break;
                ox += cur.Left;
                oy += cur.Top;
                cur = cur.Parent;
            }
            if (form == null) return;

            var fcs = form.ClientSize;
            if (fcs.Width <= 0 || fcs.Height <= 0) return;

            int desired = Math.Max(320, Math.Min(500, (int)(Math.Min(fcs.Width * 0.44, fcs.Height * 0.65))));
            var bmp = GetScaledWatermark(desired);
            if (bmp == null) return;

            int size = bmp.Width;
            var localRect = new Rectangle(
                fcs.Width - size - 14 - ox,
                fcs.Height - size - 20 - oy,
                size,
                size);

            Rectangle visible = clip ?? ctrl.ClientRectangle;
            Rectangle inter = Rectangle.Intersect(localRect, visible);
            if (inter.Width <= 0 || inter.Height <= 0) return;

            var srcRect = new Rectangle(inter.X - localRect.X, inter.Y - localRect.Y, inter.Width, inter.Height);
            var prevInterp = g.InterpolationMode;
            var prevQual = g.CompositingQuality;
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.CompositingQuality = CompositingQuality.HighSpeed;
            g.DrawImage(bmp, inter, srcRect, GraphicsUnit.Pixel);
            g.InterpolationMode = prevInterp;
            g.CompositingQuality = prevQual;
        }

        static HashSet<string> LoadInstalledFonts()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (var col = new InstalledFontCollection())
                    foreach (var f in col.Families) set.Add(f.Name);
            }
            catch { }
            return set;
        }

        static string PickFont(params string[] candidates)
        {
            foreach (var c in candidates)
                if (InstalledFonts.Contains(c)) return c;
            return "Segoe UI";
        }

        static Font MakeFont(string family, float size, FontStyle style)
        {
            try
            {
                // Segoe UI Semibold имеет нативный полужирный вес Regular; искусственный Bold утолщает кириллицу
                if (string.Equals(family, "Segoe UI Semibold", StringComparison.OrdinalIgnoreCase) && style == FontStyle.Bold)
                    return new Font(family, size, FontStyle.Regular, GraphicsUnit.Point);
                return new Font(family, size, style, GraphicsUnit.Point);
            }
            catch
            {
                return new Font("Segoe UI", size, style, GraphicsUnit.Point);
            }
        }

        public static Color Blend(Color baseColor, Color tint, float amount)
        {
            amount = Math.Max(0f, Math.Min(1f, amount));
            int r = (int)(baseColor.R + (tint.R - baseColor.R) * amount);
            int g = (int)(baseColor.G + (tint.G - baseColor.G) * amount);
            int b = (int)(baseColor.B + (tint.B - baseColor.B) * amount);
            return Color.FromArgb(r, g, b);
        }

        public static void EnableDoubleBuffer(Control c)
        {
            try
            {
                typeof(Control).InvokeMember("DoubleBuffered",
                    BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.SetProperty,
                    null, c, new object[] { true });
            }
            catch { }
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr hWnd, string pszSubAppName, string pszSubIdList);

        static int ToColorRef(Color c) { return c.R | (c.G << 8) | (c.B << 16); }

        public static void ApplyDarkTitleBar(IntPtr handle)
        {
            if (handle == IntPtr.Zero) return;
            try
            {
                int dark = IsLight ? 0 : 1;
                if (DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int)) != 0)
                    DwmSetWindowAttribute(handle, 19, ref dark, sizeof(int));

                // Windows 11: окраска системной полосы заголовка и золотой/бронзовой рамки окна
                int caption = ToColorRef(BgHeaderTop);
                DwmSetWindowAttribute(handle, 35, ref caption, sizeof(int));
                int border = ToColorRef(IsLight ? BorderGold : BorderBronze);
                DwmSetWindowAttribute(handle, 34, ref border, sizeof(int));
                int text = ToColorRef(Gold);
                DwmSetWindowAttribute(handle, 36, ref text, sizeof(int));
            }
            catch { }
        }

        public static void ApplyDarkScrollBar(Control c)
        {
            if (c == null) return;
            Action apply = () =>
            {
                if (!c.IsHandleCreated) return;
                try { SetWindowTheme(c.Handle, IsLight ? "Explorer" : "DarkMode_Explorer", null); } catch { }
            };
            if (c.IsHandleCreated) apply();
            else c.HandleCreated += (s, e) => apply();
        }

        public static void DrawDiamond(Graphics g, float cx, float cy, float radius, Color fill, Color? stroke = null)
        {
            var pts = new[]
            {
                new PointF(cx, cy - radius),
                new PointF(cx + radius, cy),
                new PointF(cx, cy + radius),
                new PointF(cx - radius, cy)
            };
            using (var br = new SolidBrush(fill))
                g.FillPolygon(br, pts);
            if (stroke.HasValue)
                using (var p = new Pen(stroke.Value, 1f))
                    g.DrawPolygon(p, pts);
        }

        public static readonly Font FontDialogTitle = MakeFont(UiSemiFamily, 10.5f, FontStyle.Bold);

        public static GraphicsPath CreateRoundedRect(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            if (d <= 1) { path.AddRectangle(r); return path; }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static Color ResolveParentBackColor(Control c)
        {
            Control cur = c != null ? c.Parent : null;
            while (cur != null)
            {
                if (cur.BackColor != Color.Transparent && cur.BackColor.A == 255)
                    return cur.BackColor;
                cur = cur.Parent;
            }
            return BgCanvas;
        }

        /// <summary>Показывает модальный диалог поверх полупрозрачной затемняющей подложки.</summary>
        public static DialogResult ShowModal(Form owner, Form dialog)
        {
            if (dialog == null) return DialogResult.Cancel;
            if (owner == null || owner.IsDisposed || !owner.Visible || owner.WindowState == FormWindowState.Minimized)
                return dialog.ShowDialog(owner);

            using (var dim = new Form())
            {
                dim.StartPosition = FormStartPosition.Manual;
                dim.FormBorderStyle = FormBorderStyle.None;
                dim.ShowInTaskbar = false;
                dim.BackColor = Color.Black;
                dim.Opacity = IsLight ? 0.22 : 0.46;
                dim.Bounds = owner.Bounds;
                dim.Enabled = false;
                dim.Owner = owner;
                dim.Show();
                try
                {
                    dialog.StartPosition = FormStartPosition.CenterParent;
                    return dialog.ShowDialog(dim);
                }
                finally
                {
                    dim.Close();
                    if (!owner.IsDisposed) owner.Activate();
                }
            }
        }

        public static void DrawCornerAccents(Graphics g, Rectangle rect, Color c, int len)
        {
            if (rect.Width < len * 2 + 2 || rect.Height < len * 2 + 2) return;
            using (var pen = new Pen(c, 1f))
            {
                int l = rect.Left, t = rect.Top, r = rect.Right - 1, b = rect.Bottom - 1;
                g.DrawLine(pen, l, t, l + len, t);
                g.DrawLine(pen, l, t, l, t + len);
                g.DrawLine(pen, r - len, t, r, t);
                g.DrawLine(pen, r, t, r, t + len);
                g.DrawLine(pen, l, b - len, l, b);
                g.DrawLine(pen, l, b, l + len, b);
                g.DrawLine(pen, r, b - len, r, b);
                g.DrawLine(pen, r - len, b, r, b);
            }
        }

        public static void DrawOrnamentalRule(Graphics g, int x1, int x2, int y, Color edge, Color center)
        {
            int w = x2 - x1;
            if (w <= 4) return;
            var rect = new Rectangle(x1, y, w, 1);
            using (var br = new LinearGradientBrush(rect, edge, edge, LinearGradientMode.Horizontal))
            {
                br.InterpolationColors = new ColorBlend
                {
                    Colors = new[] { edge, center, center, edge },
                    Positions = new[] { 0f, 0.2f, 0.8f, 1f }
                };
                g.FillRectangle(br, rect);
            }
        }

        public static void StyleGrid(DataGridView dgv)
        {
            dgv.EnableHeadersVisualStyles = false;
            dgv.BorderStyle = BorderStyle.None;
            dgv.ScrollBars = ScrollBars.Vertical;
            dgv.BackgroundColor = BgInput;
            dgv.GridColor = BorderSubtle;
            dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dgv.RowHeadersVisible = false;
            dgv.AllowUserToAddRows = false;
            dgv.AllowUserToDeleteRows = false;
            dgv.AllowUserToResizeRows = false;
            dgv.AllowUserToOrderColumns = false;
            dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv.MultiSelect = false;
            dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgv.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            dgv.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            dgv.ColumnHeadersHeight = Math.Max(30, FontSmallBold.Height + 16);
            dgv.RowTemplate.MinimumHeight = Math.Max(30, FontBody.Height + 14);
            dgv.ShowCellToolTips = true;

            dgv.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = BgCardHeadTop,
                ForeColor = GoldSoft,
                Font = FontSmallBold,
                Padding = new Padding(8, 0, 8, 0),
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                SelectionBackColor = BgCardHeadTop,
                SelectionForeColor = GoldSoft,
                WrapMode = DataGridViewTriState.False
            };

            dgv.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = BgSurface,
                ForeColor = TextPrimary,
                Font = FontBody,
                Padding = new Padding(8, 7, 8, 7),
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                SelectionBackColor = BgRowSelect,
                SelectionForeColor = TextPrimary,
                WrapMode = DataGridViewTriState.True
            };

            dgv.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = BgSurfaceAlt,
                ForeColor = TextPrimary,
                Font = FontBody,
                Padding = new Padding(8, 7, 8, 7),
                Alignment = DataGridViewContentAlignment.MiddleLeft,
                SelectionBackColor = BgRowSelect,
                SelectionForeColor = TextPrimary,
                WrapMode = DataGridViewTriState.True
            };

            EnableDoubleBuffer(dgv);
            ApplyDarkScrollBar(dgv);

            dgv.RowPrePaint += (s, e) =>
            {
                e.PaintParts &= ~DataGridViewPaintParts.Focus;
            };

            int hoveredRow = -1;
            dgv.CellMouseEnter += (s, e) =>
            {
                if (e.RowIndex == hoveredRow) return;
                int prev = hoveredRow;
                hoveredRow = e.RowIndex;
                if (prev >= 0 && prev < dgv.RowCount) dgv.InvalidateRow(prev);
                if (hoveredRow >= 0 && hoveredRow < dgv.RowCount) dgv.InvalidateRow(hoveredRow);
            };
            dgv.MouseLeave += (s, e) =>
            {
                if (hoveredRow < 0) return;
                int prev = hoveredRow;
                hoveredRow = -1;
                if (prev >= 0 && prev < dgv.RowCount) dgv.InvalidateRow(prev);
            };

            dgv.Scroll += (s, e) => dgv.Invalidate();

            dgv.CellPainting += (s, e) =>
            {
                if (e.RowIndex == -1)
                {
                    var hr = e.CellBounds;
                    if (hr.Width > 0 && hr.Height > 0)
                        using (var bg = new LinearGradientBrush(hr, BgCardHeadTop, BgCardHeadBot, LinearGradientMode.Vertical))
                            e.Graphics.FillRectangle(bg, hr);
                    using (var p = new Pen(BorderBronze, 1f))
                        e.Graphics.DrawLine(p, hr.Left, hr.Bottom - 1, hr.Right, hr.Bottom - 1);

                    var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
                                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
                    bool centerCol = e.ColumnIndex >= 0 && dgv.Columns[e.ColumnIndex] is DataGridViewCheckBoxColumn;
                    flags |= centerCol ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left;
                    var tr = centerCol ? hr : new Rectangle(hr.Left + 8, hr.Top, Math.Max(4, hr.Width - 14), hr.Height - 1);
                    TextRenderer.DrawText(e.Graphics, Convert.ToString(e.FormattedValue) ?? "", FontSmallBold, tr, GoldSoft, flags);
                    e.Handled = true;
                    return;
                }

                bool isSelected = (e.State & DataGridViewElementStates.Selected) != 0;
                Color rowColor = isSelected
                    ? BgRowSelect
                    : (e.RowIndex == hoveredRow ? BgSurfaceHover : (e.RowIndex % 2 == 1 ? BgSurfaceAlt : BgSurface));

                // Базовый обсидиан + полупрозрачная строка поверх единого водяного знака окна
                using (var baseBr = new SolidBrush(BgInput))
                    e.Graphics.FillRectangle(baseBr, e.CellBounds);
                DrawWindowWatermark(e.Graphics, dgv, e.CellBounds);
                int tintAlpha = IsLight ? (isSelected ? 248 : (e.RowIndex == hoveredRow ? 242 : (e.RowIndex % 2 == 1 ? 234 : 224))) : (isSelected ? 236 : (e.RowIndex == hoveredRow ? 220 : (e.RowIndex % 2 == 1 ? 196 : 176)));
                using (var rowBr = new SolidBrush(Color.FromArgb(tintAlpha, rowColor)))
                    e.Graphics.FillRectangle(rowBr, e.CellBounds);

                if (isSelected && e.ColumnIndex == 0)
                    using (var acc = new SolidBrush(BorderGold))
                        e.Graphics.FillRectangle(acc, e.CellBounds.Left, e.CellBounds.Top, 2, e.CellBounds.Height);

                using (var p = new Pen(BorderSubtle, 1f))
                    e.Graphics.DrawLine(p, e.CellBounds.Left, e.CellBounds.Bottom - 1, e.CellBounds.Right, e.CellBounds.Bottom - 1);

                if (e.ColumnIndex >= 0 && dgv.Columns[e.ColumnIndex] is DataGridViewCheckBoxColumn)
                {
                    bool isChecked = e.FormattedValue is bool && (bool)e.FormattedValue;
                    var cell = dgv.Rows[e.RowIndex].Cells[e.ColumnIndex];
                    bool ro = cell.ReadOnly || dgv.Rows[e.RowIndex].ReadOnly;

                    int sz = 15;
                    var box = new Rectangle(
                        e.CellBounds.Left + (e.CellBounds.Width - sz) / 2,
                        e.CellBounds.Top + (e.CellBounds.Height - sz) / 2,
                        sz, sz);

                    var prevMode = e.Graphics.SmoothingMode;
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    DrawStyledCheckGlyph(e.Graphics, box, isChecked, !ro, e.RowIndex == hoveredRow && !ro);
                    e.Graphics.SmoothingMode = prevMode;
                    e.Handled = true;
                    return;
                }

                e.PaintContent(e.CellBounds);
                e.Handled = true;
            };
        }

        public static void RefreshGridColors(DataGridView dgv)
        {
            if (dgv == null) return;
            dgv.BackgroundColor = BgInput;
            dgv.GridColor = BorderSubtle;
            dgv.ColumnHeadersDefaultCellStyle.BackColor = BgCardHeadTop;
            dgv.ColumnHeadersDefaultCellStyle.SelectionBackColor = BgCardHeadTop;
            dgv.ColumnHeadersDefaultCellStyle.ForeColor = GoldSoft;
            dgv.ColumnHeadersDefaultCellStyle.SelectionForeColor = GoldSoft;
            dgv.DefaultCellStyle.BackColor = BgSurface;
            dgv.DefaultCellStyle.ForeColor = TextPrimary;
            dgv.DefaultCellStyle.SelectionBackColor = BgRowSelect;
            dgv.DefaultCellStyle.SelectionForeColor = TextPrimary;
            dgv.AlternatingRowsDefaultCellStyle.BackColor = BgSurfaceAlt;
            dgv.AlternatingRowsDefaultCellStyle.ForeColor = TextPrimary;
            dgv.AlternatingRowsDefaultCellStyle.SelectionBackColor = BgRowSelect;
            dgv.AlternatingRowsDefaultCellStyle.SelectionForeColor = TextPrimary;
            ApplyDarkScrollBar(dgv);
            dgv.Invalidate(true);
        }

        public static void ApplyToTree(Control root)
        {
            if (root == null) return;
            if (root is Form || root is PoeWatermarkPanel)
            {
                root.BackColor = BgCanvas;
                root.ForeColor = TextPrimary;
            }
            else if (root is PoeHeaderPanel || root is PoeNavBar)
            {
                root.BackColor = BgHeader;
            }
            else if (root is PoeCard)
            {
                var card = (PoeCard)root;
                card.BackColor = BgSurface;
                card.ForeColor = TextPrimary;
                card.Body.BackColor = BgInput;
            }
            else if (root is PoeToolbarCard)
            {
                root.BackColor = BgSurface;
                foreach (Control ch in root.Controls) ch.BackColor = BgSurface;
            }
            else if (root is PoeSplitContainer)
            {
                var sc = (PoeSplitContainer)root;
                sc.BackColor = BgCanvas;
                sc.Panel1.BackColor = BgCanvas;
                sc.Panel2.BackColor = BgCanvas;
            }
            else if (root is PoeStatTile)
            {
                root.BackColor = BgSurface;
            }
            else if (root is PoeBanner)
            {
                root.BackColor = BgBanner;
                root.ForeColor = TextSecondary;
            }
            else if (root is PoeLogView)
            {
                root.BackColor = BgInput;
                root.ForeColor = TextPrimary;
            }
            else if (root is DataGridView)
            {
                RefreshGridColors((DataGridView)root);
                var pg = root as PoeDataGridView;
                if (pg != null) pg.SyncScrollBar();
            }
            else if (root is PoeCheckBox || root is PoeRadioButton)
            {
                root.ForeColor = TextPrimary;
                if (root.Parent != null && root.Parent.BackColor != Color.Transparent)
                    root.BackColor = root.Parent.BackColor;
            }
            else if (root is PoeToolsButton)
            {
                ((PoeToolsButton)root).RefreshTheme();
            }

            foreach (Control ch in root.Controls)
                ApplyToTree(ch);
            root.Invalidate();
        }

        public static void DrawStyledCheckGlyph(Graphics g, Rectangle box, bool isChecked, bool enabled, bool hover)
        {
            Color bg = !enabled
                ? (IsLight ? Color.FromArgb(242, 240, 235) : Color.FromArgb(22, 21, 25))
                : isChecked ? (IsLight ? Color.FromArgb(248, 240, 218) : Color.FromArgb(62, 47, 27)) : BgInput;
            Color border = !enabled
                ? (IsLight ? Color.FromArgb(214, 206, 192) : Color.FromArgb(54, 48, 41))
                : (isChecked || hover) ? BorderGold : BorderBronzeHi;

            using (var cPath = CreateRoundedRect(box, 3))
            {
                using (var br = new SolidBrush(bg))
                    g.FillPath(br, cPath);
                using (var p = new Pen(border, 1f))
                    g.DrawPath(p, cPath);
            }

            if (isChecked)
            {
                Color checkColor = enabled ? Gold : TextDisabled;
                using (var p = new Pen(checkColor, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    g.DrawLines(p, new[]
                    {
                        new PointF(box.Left + 3.2f, box.Top + box.Height * 0.52f),
                        new PointF(box.Left + box.Width * 0.43f, box.Bottom - 3.6f),
                        new PointF(box.Right - 3.1f, box.Top + 3.8f)
                    });
                }
            }
        }
    }

    public class PoeWatermarkPanel : Panel
    {
        public PoeWatermarkPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = PoeTheme.BgCanvas;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var br = new SolidBrush(BackColor))
                e.Graphics.FillRectangle(br, e.ClipRectangle);
            PoeTheme.DrawWindowWatermark(e.Graphics, this, e.ClipRectangle);
        }
    }

    public class PoeDataGridView : DataGridView
    {
        static readonly MethodInfo MiVScroll = typeof(DataGridView).GetMethod(
            "DataGridViewVScroll", BindingFlags.Instance | BindingFlags.NonPublic);

        readonly PoeGridScrollBar themedVBar;
        bool syncingBar;

        public PoeDataGridView()
        {
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
            ScrollBars = ScrollBars.Vertical;

            var vsb = VerticalScrollBar;
            themedVBar = new PoeGridScrollBar(this, vsb, ApplyVScrollValue, ForwardWheel);
            Controls.Add(themedVBar);

            vsb.VisibleChanged += (s, e) => SyncScrollBar();
            vsb.SizeChanged += (s, e) => SyncScrollBar();
            vsb.LocationChanged += (s, e) => SyncScrollBar();
            vsb.ValueChanged += (s, e) => { if (themedVBar.Visible) themedVBar.Invalidate(); };

            Scroll += (s, e) => { if (themedVBar.Visible) themedVBar.Invalidate(); };
            RowsAdded += (s, e) => SyncScrollBar();
            RowsRemoved += (s, e) => SyncScrollBar();
            RowHeightChanged += (s, e) => SyncScrollBar();
            ColumnHeadersHeightChanged += (s, e) => SyncScrollBar();
            DataBindingComplete += (s, e) => SyncScrollBar();
        }

        void ForwardWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            SyncScrollBar();
        }

        public void ApplyVScrollValue(int targetVal)
        {
            var vsb = VerticalScrollBar;
            if (vsb == null || !vsb.Visible) return;
            int large = Math.Max(1, vsb.LargeChange);
            int maxVal = Math.Max(vsb.Minimum, vsb.Maximum - large + 1);
            int clamped = Math.Max(vsb.Minimum, Math.Min(maxVal, targetVal));
            int old = vsb.Value;
            if (clamped == old) return;

            try
            {
                if (MiVScroll != null)
                {
                    vsb.Value = clamped;
                    MiVScroll.Invoke(this, new object[] { vsb, new ScrollEventArgs(ScrollEventType.ThumbTrack, old, clamped, ScrollOrientation.VerticalScroll) });
                    MiVScroll.Invoke(this, new object[] { vsb, new ScrollEventArgs(ScrollEventType.EndScroll, clamped, clamped, ScrollOrientation.VerticalScroll) });
                    Invalidate();
                    return;
                }
            }
            catch { }

            try
            {
                if (RowCount > 0 && maxVal > vsb.Minimum)
                {
                    int vis = Math.Max(1, DisplayedRowCount(false));
                    int maxRow = Math.Max(0, RowCount - vis);
                    double ratio = (double)(clamped - vsb.Minimum) / (maxVal - vsb.Minimum);
                    int row = Math.Max(0, Math.Min(maxRow, (int)Math.Round(ratio * maxRow)));
                    FirstDisplayedScrollingRowIndex = row;
                }
            }
            catch { }
        }

        public void SyncScrollBar()
        {
            if (syncingBar || themedVBar == null || IsDisposed) return;
            syncingBar = true;
            try
            {
                var vsb = VerticalScrollBar;
                bool show = vsb != null && vsb.Visible && vsb.Width > 0 && vsb.Height > 0;
                if (themedVBar.Visible != show) themedVBar.Visible = show;
                if (show)
                {
                    // Перекрываем нативный белый VScrollBar целиком (включая стык в зоне заголовка таблицы)
                    var target = new Rectangle(vsb.Left, 0, Math.Max(vsb.Width, ClientSize.Width - vsb.Left), ClientSize.Height);
                    if (themedVBar.Bounds != target) themedVBar.Bounds = target;
                    themedVBar.BringToFront();
                    themedVBar.Invalidate();
                }
            }
            finally { syncingBar = false; }
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            SyncScrollBar();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            SyncScrollBar();
        }

        protected override void PaintBackground(Graphics graphics, Rectangle clipBounds, Rectangle gridBounds)
        {
            using (var br = new SolidBrush(PoeTheme.BgInput))
                graphics.FillRectangle(br, clipBounds);
            PoeTheme.DrawWindowWatermark(graphics, this, clipBounds);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            SyncScrollBar();
            Invalidate();
        }
    }

    // Двойная буферизация, ровный TextRenderer, бесшовный фон-гравюра и тонкий бронзовый скроллбар
    public class PoeLogView : Control
    {
        struct Run
        {
            public string Text;
            public Color Color;
            public Font Font;
        }

        class Paragraph
        {
            public readonly List<Run> Runs = new List<Run>();
            public int Indent;
            public int HangingIndent;
        }

        struct VisualSpan
        {
            public string Text;
            public Color Color;
            public Font Font;
            public int X;
            public int Height;
        }

        class VisualLine
        {
            public readonly List<VisualSpan> Spans = new List<VisualSpan>();
            public int Y;
            public int Height;
        }

        readonly List<Paragraph> paragraphs = new List<Paragraph>();
        readonly List<VisualLine> lines = new List<VisualLine>();
        Paragraph activeParagraph;
        int contentHeight;
        int scrollY;
        int layoutWidth = -1;
        bool layoutDirty = true;
        bool hoverTrack;
        bool draggingThumb;
        int dragOffsetY;

        public int PadLeft { get; set; }
        public int PadTop { get; set; }
        public int PadRight { get; set; }
        public int PadBottom { get; set; }
        public int MaxParagraphs { get; set; }
        public int LineSpacing { get; set; }

        const int ScrollBarWidth = 10;

        public PoeLogView(Font defaultFont, int padH = 14, int padV = 12)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            Font = defaultFont ?? PoeTheme.FontBody;
            ForeColor = PoeTheme.TextPrimary;
            BackColor = PoeTheme.BgInput;
            PadLeft = padH;
            PadTop = padV;
            PadRight = padH;
            PadBottom = padV;
            LineSpacing = 3;
            MaxParagraphs = 0;

            var menu = new ContextMenuStrip();
            menu.Items.Add("Копировать всё", null, (s, e) => CopyAll());
            ContextMenuStrip = menu;
        }

        public void CopyAll()
        {
            try
            {
                var sb = new StringBuilder();
                for (int i = 0; i < paragraphs.Count; i++)
                {
                    if (i > 0) sb.AppendLine();
                    foreach (var r in paragraphs[i].Runs) sb.Append(r.Text);
                }
                string txt = sb.ToString();
                if (!string.IsNullOrEmpty(txt)) Clipboard.SetText(txt);
            }
            catch { }
        }

        public void Clear()
        {
            paragraphs.Clear();
            lines.Clear();
            activeParagraph = null;
            contentHeight = 0;
            scrollY = 0;
            layoutDirty = true;
            Invalidate();
        }

        public void SetPlainText(string text, Color color, Font font = null)
        {
            Clear();
            Append(text ?? "", color, font ?? Font, 0, 0);
        }

        public void Append(string text, Color color, Font font = null, int indent = 0, int hangingIndent = 0)
        {
            if (text == null) return;
            Font f = font ?? Font;
            string norm = text.Replace("\r\n", "\n").Replace('\r', '\n');
            int start = 0;
            while (start <= norm.Length)
            {
                int nl = norm.IndexOf('\n', start);
                string part = nl < 0 ? norm.Substring(start) : norm.Substring(start, nl - start);
                if (activeParagraph == null && (part.Length > 0 || nl >= 0))
                {
                    activeParagraph = new Paragraph { Indent = indent, HangingIndent = hangingIndent };
                    paragraphs.Add(activeParagraph);
                    if (MaxParagraphs > 0 && paragraphs.Count > MaxParagraphs)
                        paragraphs.RemoveRange(0, paragraphs.Count - MaxParagraphs);
                }
                if (part.Length > 0 && activeParagraph != null)
                {
                    if (activeParagraph.Runs.Count == 0 && (indent != 0 || hangingIndent != 0))
                    {
                        activeParagraph.Indent = indent;
                        activeParagraph.HangingIndent = hangingIndent;
                    }
                    activeParagraph.Runs.Add(new Run { Text = part, Color = color, Font = f });
                }
                if (nl < 0) break;
                activeParagraph = null;
                start = nl + 1;
                if (start == norm.Length) break;
            }
            layoutDirty = true;
            Invalidate();
        }

        public void ScrollToTop()
        {
            scrollY = 0;
            Invalidate();
        }

        public void ScrollToBottom()
        {
            EnsureLayout();
            scrollY = MaxScroll();
            Invalidate();
        }

        int MaxScroll()
        {
            return Math.Max(0, contentHeight - ClientSize.Height);
        }

        int TextAreaWidth(bool reserveScroll)
        {
            return Math.Max(40, ClientSize.Width - PadLeft - PadRight - (reserveScroll ? ScrollBarWidth + 4 : 0));
        }

        static int MeasureWidth(Graphics g, string s, Font f)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            return TextRenderer.MeasureText(g, s, f, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
        }

        static List<string> Tokenize(string text)
        {
            var tokens = new List<string>();
            int i = 0;
            while (i < text.Length)
            {
                bool ws = char.IsWhiteSpace(text[i]);
                int j = i + 1;
                while (j < text.Length && char.IsWhiteSpace(text[j]) == ws) j++;
                tokens.Add(text.Substring(i, j - i));
                i = j;
            }
            return tokens;
        }

        void EnsureLayout()
        {
            if (PoeTheme.IsResizing && lines.Count > 0) return;
            if (!layoutDirty && layoutWidth == ClientSize.Width) return;
            layoutWidth = ClientSize.Width;
            layoutDirty = false;
            if (ClientSize.Width <= 4) { lines.Clear(); contentHeight = 0; return; }

            var widthCache = new Dictionary<string, int>(256);
            using (var g = CreateGraphics())
            {
                BuildLines(g, TextAreaWidth(false), widthCache);
                if (contentHeight > ClientSize.Height)
                    BuildLines(g, TextAreaWidth(true), widthCache);
            }
            if (scrollY > MaxScroll()) scrollY = MaxScroll();
            if (scrollY < 0) scrollY = 0;
        }

        static int MeasureCached(Graphics g, string s, Font f, Dictionary<string, int> cache)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            string k = f.GetHashCode() + "\x01" + s;
            int w;
            if (cache.TryGetValue(k, out w)) return w;
            w = MeasureWidth(g, s, f);
            cache[k] = w;
            return w;
        }

        void BuildLines(Graphics g, int availW, Dictionary<string, int> widthCache)
        {
            lines.Clear();
            int y = PadTop;
            int emptyH = Math.Max(10, Font.Height / 2 + 2);

            foreach (var para in paragraphs)
            {
                if (para.Runs.Count == 0)
                {
                    y += emptyH;
                    continue;
                }

                int firstX = PadLeft + para.Indent;
                int wrapX = PadLeft + para.Indent + para.HangingIndent;
                int maxRight = PadLeft + availW;
                if (wrapX > maxRight - 40) wrapX = firstX;

                var line = new VisualLine { Y = y, Height = Font.Height };
                int x = firstX;
                bool isFirstLine = true;

                Action flushLine = () =>
                {
                    lines.Add(line);
                    y += line.Height + LineSpacing;
                    line = new VisualLine { Y = y, Height = Font.Height };
                    isFirstLine = false;
                    x = wrapX;
                };

                foreach (var run in para.Runs)
                {
                    var tokens = Tokenize(run.Text);
                    int rh = run.Font.Height;
                    foreach (var rawTok in tokens)
                    {
                        string tok = rawTok;
                        if (line.Spans.Count == 0 && !isFirstLine && string.IsNullOrWhiteSpace(tok))
                            continue;

                        int tw = MeasureCached(g, tok, run.Font, widthCache);
                        if (x + tw <= maxRight)
                        {
                            line.Spans.Add(new VisualSpan { Text = tok, Color = run.Color, Font = run.Font, X = x, Height = rh });
                            x += tw;
                            if (rh > line.Height) line.Height = rh;
                            continue;
                        }

                        if (line.Spans.Count > 0 && !string.IsNullOrWhiteSpace(tok))
                            flushLine();

                        // Если один токен (например, длинный путь) шире строки — режем по символам
                        while (tok.Length > 0)
                        {
                            int limit = Math.Max(16, maxRight - x);
                            int fit = tok.Length;
                            if (MeasureCached(g, tok, run.Font, widthCache) > limit)
                            {
                                int lo = 1, hi = tok.Length;
                                while (lo < hi)
                                {
                                    int mid = (lo + hi + 1) / 2;
                                    if (MeasureCached(g, tok.Substring(0, mid), run.Font, widthCache) <= limit) lo = mid;
                                    else hi = mid - 1;
                                }
                                fit = Math.Max(1, lo);
                            }
                            string chunk = tok.Substring(0, fit);
                            int cw = MeasureCached(g, chunk, run.Font, widthCache);
                            line.Spans.Add(new VisualSpan { Text = chunk, Color = run.Color, Font = run.Font, X = x, Height = rh });
                            x += cw;
                            if (rh > line.Height) line.Height = rh;
                            tok = tok.Substring(fit);
                            if (tok.Length > 0) flushLine();
                        }
                    }
                }
                if (line.Spans.Count > 0)
                {
                    lines.Add(line);
                    y += line.Height + LineSpacing;
                }
            }
            contentHeight = y + PadBottom;
        }

        Rectangle ThumbRect()
        {
            int max = MaxScroll();
            if (max <= 0) return Rectangle.Empty;
            int trackTop = 4;
            int trackH = Math.Max(20, ClientSize.Height - 8);
            int thumbH = Math.Max(28, (int)((double)ClientSize.Height * trackH / Math.Max(1, contentHeight)));
            int travel = Math.Max(1, trackH - thumbH);
            int thumbY = trackTop + (int)((double)scrollY * travel / max);
            return new Rectangle(ClientSize.Width - ScrollBarWidth - 2, thumbY, ScrollBarWidth - 2, thumbH);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            layoutDirty = true;
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            EnsureLayout();
            int max = MaxScroll();
            if (max <= 0) return;
            scrollY = Math.Max(0, Math.Min(max, scrollY - e.Delta / 2));
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (e.Button != MouseButtons.Left) return;
            EnsureLayout();
            var tr = ThumbRect();
            if (tr.IsEmpty) return;
            var hitThumb = Rectangle.Inflate(tr, 3, 2);
            if (hitThumb.Contains(e.Location))
            {
                draggingThumb = true;
                dragOffsetY = e.Y - tr.Top;
                Capture = true;
                Invalidate();
            }
            else if (e.X >= ClientSize.Width - ScrollBarWidth - 6)
            {
                int trackTop = 4;
                int trackH = Math.Max(20, ClientSize.Height - 8);
                int travel = Math.Max(1, trackH - tr.Height);
                double frac = Math.Max(0.0, Math.Min(1.0, (e.Y - trackTop - tr.Height / 2.0) / travel));
                scrollY = (int)Math.Round(frac * MaxScroll());
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (draggingThumb)
            {
                int trackTop = 4;
                int trackH = Math.Max(20, ClientSize.Height - 8);
                int thumbH = ThumbRect().Height;
                int travel = Math.Max(1, trackH - thumbH);
                double frac = Math.Max(0.0, Math.Min(1.0, (e.Y - dragOffsetY - trackTop) / (double)travel));
                scrollY = (int)Math.Round(frac * MaxScroll());
                Invalidate();
                return;
            }
            bool over = MaxScroll() > 0 && e.X >= ClientSize.Width - ScrollBarWidth - 6;
            if (over != hoverTrack) { hoverTrack = over; Invalidate(); }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (draggingThumb) { draggingThumb = false; Capture = false; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverTrack && !draggingThumb) { hoverTrack = false; Invalidate(); }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            var k = keyData & Keys.KeyCode;
            return k == Keys.Up || k == Keys.Down || k == Keys.PageUp || k == Keys.PageDown || k == Keys.Home || k == Keys.End || base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Control && e.KeyCode == Keys.C) { CopyAll(); return; }
            EnsureLayout();
            int max = MaxScroll();
            if (max <= 0) return;
            int step = Math.Max(24, Font.Height * 2);
            int page = Math.Max(step, ClientSize.Height - 40);
            int next = scrollY;
            if (e.KeyCode == Keys.Down) next += step;
            else if (e.KeyCode == Keys.Up) next -= step;
            else if (e.KeyCode == Keys.PageDown) next += page;
            else if (e.KeyCode == Keys.PageUp) next -= page;
            else if (e.KeyCode == Keys.Home) next = 0;
            else if (e.KeyCode == Keys.End) next = max;
            next = Math.Max(0, Math.Min(max, next));
            if (next != scrollY) { scrollY = next; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            EnsureLayout();
            var g = e.Graphics;
            using (var bg = new SolidBrush(BackColor))
                g.FillRectangle(bg, e.ClipRectangle);
            PoeTheme.DrawWindowWatermark(g, this, e.ClipRectangle);
            using (var veil = new SolidBrush(Color.FromArgb(PoeTheme.IsLight ? 165 : 145, BackColor)))
                g.FillRectangle(veil, e.ClipRectangle);

            int viewTop = e.ClipRectangle.Top + scrollY;
            int viewBot = e.ClipRectangle.Bottom + scrollY;
            int clipRight = ClientSize.Width - (MaxScroll() > 0 ? ScrollBarWidth + 4 : 4);

            var state = g.Save();
            g.SetClip(new Rectangle(0, 0, Math.Max(1, clipRight), ClientSize.Height), CombineMode.Intersect);
            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            foreach (var line in lines)
            {
                if (line.Y + line.Height < viewTop) continue;
                if (line.Y > viewBot) break;
                int baseY = line.Y - scrollY;
                foreach (var sp in line.Spans)
                {
                    int dy = baseY + (line.Height - sp.Height);
                    TextRenderer.DrawText(g, sp.Text, sp.Font, new Point(sp.X, dy), sp.Color, flags);
                }
            }
            g.Restore(state);

            var tr = ThumbRect();
            if (!tr.IsEmpty)
            {
                bool light = PoeTheme.IsLight;
                var track = new Rectangle(tr.Left + 2, 4, Math.Max(4, tr.Width - 4), Math.Max(8, ClientSize.Height - 8));
                Color railCol = light ? Color.FromArgb(234, 228, 215) : Color.FromArgb(26, 24, 29);
                var prevSm = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var rPath = PoeTheme.CreateRoundedRect(track, 2))
                using (var tbr = new SolidBrush(railCol))
                    g.FillPath(tbr, rPath);
                var thumb = new Rectangle(tr.Left + 1, tr.Top, Math.Max(4, tr.Width - 2), Math.Max(8, tr.Height));
                Color tTop = draggingThumb ? PoeTheme.Gold : hoverTrack ? (light ? Color.FromArgb(204, 164, 92) : PoeTheme.GoldSoft) : (light ? Color.FromArgb(212, 180, 120) : PoeTheme.BorderBronzeHi);
                Color tBot = draggingThumb ? PoeTheme.BorderGold : hoverTrack ? (light ? Color.FromArgb(174, 132, 60) : PoeTheme.BorderGold) : (light ? Color.FromArgb(188, 148, 78) : PoeTheme.BorderBronze);
                var thumbDraw = new Rectangle(thumb.X, thumb.Y, Math.Max(4, thumb.Width - 1), Math.Max(6, thumb.Height - 1));
                using (var tPath = PoeTheme.CreateRoundedRect(thumbDraw, 3))
                {
                    using (var br = new LinearGradientBrush(thumb, tTop, tBot, LinearGradientMode.Horizontal))
                        g.FillPath(br, tPath);
                    using (var tp = new Pen(light ? PoeTheme.BorderGold : PoeTheme.BorderBronzeHi, 1f))
                        g.DrawPath(tp, tPath);
                }
                g.SmoothingMode = prevSm;
            }
        }
    }

    sealed class PoeMenuColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return PoeTheme.BgSurface; } }
        public override Color MenuBorder { get { return PoeTheme.BorderGold; } }
        public override Color MenuItemBorder { get { return PoeTheme.BorderBronzeHi; } }
        public override Color MenuItemSelected { get { return PoeTheme.BgRowSelect; } }
        public override Color ImageMarginGradientBegin { get { return PoeTheme.BgHeader; } }
        public override Color ImageMarginGradientMiddle { get { return PoeTheme.BgHeader; } }
        public override Color ImageMarginGradientEnd { get { return PoeTheme.BgHeader; } }
        public override Color SeparatorDark { get { return PoeTheme.BorderSubtle; } }
    }

    sealed class PoeMenuRenderer : ToolStripProfessionalRenderer
    {
        public PoeMenuRenderer() : base(new PoeMenuColorTable()) { RoundedEdges = false; }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var r = new Rectangle(2, 1, e.Item.Width - 4, e.Item.Height - 2);
            if (e.Item.Selected)
            {
                using (var br = new SolidBrush(PoeTheme.BgRowSelect)) e.Graphics.FillRectangle(br, r);
                using (var p = new Pen(PoeTheme.BorderGold, 1f)) e.Graphics.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1);
            }
            else
            {
                using (var br = new SolidBrush(PoeTheme.BgSurface)) e.Graphics.FillRectangle(br, e.Item.ContentRectangle);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var mi = e.Item as ToolStripMenuItem;
            e.TextColor = (mi != null && mi.Checked) || e.Item.Selected ? PoeTheme.Gold : PoeTheme.TextPrimary;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var r = e.ImageRectangle;
            TextRenderer.DrawText(e.Graphics, "✓", PoeTheme.FontSmallBold, r, PoeTheme.Gold,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    public class PoeLangButton : Control
    {
        readonly ContextMenuStrip menu;
        bool hover;
        bool pressed;
        string shortText = "RU";

        public PoeLangButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            Font = PoeTheme.FontSmallBold;
            ForeColor = PoeTheme.Gold;
            Cursor = Cursors.Hand;
            TabStop = true;

            menu = new ContextMenuStrip
            {
                Renderer = new PoeMenuRenderer(),
                BackColor = PoeTheme.BgSurface,
                ForeColor = PoeTheme.TextPrimary,
                Font = PoeTheme.FontBody,
                ShowImageMargin = true,
                ShowCheckMargin = true
            };
            foreach (var li in Loc.Languages)
            {
                var info = li;
                var item = new ToolStripMenuItem(info.NativeName + "  (" + info.Code + ")")
                {
                    Tag = info.Code,
                    Padding = new Padding(2, 3, 10, 3)
                };
                item.Click += (s, e) => Loc.Set(info.Code, true);
                menu.Items.Add(item);
            }
            RefreshLabel();
        }

        public void RefreshLabel()
        {
            var cur = Loc.CurrentInfo;
            shortText = cur.ShortLabel;
            base.Text = shortText;
            foreach (ToolStripItem it in menu.Items)
            {
                var mi = it as ToolStripMenuItem;
                if (mi != null)
                    mi.Checked = string.Equals(mi.Tag as string, cur.Code, StringComparison.OrdinalIgnoreCase);
            }
            AutoMeasure();
            Invalidate();
        }

        public void AutoMeasure()
        {
            var sz = TextRenderer.MeasureText(shortText ?? "EN", Font, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            int w = Math.Max(66, 24 + sz.Width + 20);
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
            RefreshLabel();
            menu.Show(this, new Point(Width - menu.PreferredSize.Width, Height + 2));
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

            Color top = PoeTheme.IsLight
                ? (pressed ? Color.FromArgb(241, 235, 220) : hover ? Color.FromArgb(255, 252, 244) : Color.FromArgb(255, 255, 255))
                : (pressed ? Color.FromArgb(24, 21, 29) : hover ? Color.FromArgb(44, 38, 50) : Color.FromArgb(30, 26, 36));
            Color bot = PoeTheme.IsLight
                ? (pressed ? Color.FromArgb(233, 225, 206) : hover ? Color.FromArgb(248, 241, 224) : Color.FromArgb(248, 245, 238))
                : (pressed ? Color.FromArgb(17, 15, 21) : hover ? Color.FromArgb(29, 25, 34) : Color.FromArgb(20, 17, 25));
            Color border = (hover || Focused) ? PoeTheme.BorderGold : PoeTheme.BorderBronze;
            Color ink = (hover || Focused) ? PoeTheme.Gold : PoeTheme.TextPrimary;

            g.Clear(PoeTheme.ResolveParentBackColor(this));
            var prevSm = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = PoeTheme.CreateRoundedRect(r, 4))
            {
                using (var br = new LinearGradientBrush(r, top, bot, LinearGradientMode.Vertical))
                    g.FillPath(br, path);
                using (var p = new Pen(PoeTheme.IsLight ? ((hover || Focused) ? PoeTheme.BorderBronzeHi : PoeTheme.BorderGold) : border, 1f))
                    g.DrawPath(p, path);
            }
            g.SmoothingMode = prevSm;

            // Crisp vector globe icon
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int dy = pressed ? 1 : 0;
            float gx = 13.5f, gy = Height / 2f + dy, gr = 5.5f;
            using (var gp = new Pen(PoeTheme.GoldSoft, 1.15f))
            {
                g.DrawEllipse(gp, gx - gr, gy - gr, gr * 2, gr * 2);
                g.DrawEllipse(gp, gx - gr * 0.48f, gy - gr, gr * 0.96f, gr * 2);
                g.DrawLine(gp, gx - gr, gy, gx + gr, gy);
            }
            // Down chevron
            float ax = Width - 11.5f, ay = Height / 2f + dy - 1f;
            using (var ap = new Pen(PoeTheme.GoldSoft, 1.3f))
                g.DrawLines(ap, new[] { new PointF(ax - 3.2f, ay), new PointF(ax, ay + 3.2f), new PointF(ax + 3.2f, ay) });
            g.SmoothingMode = SmoothingMode.Default;

            var tr = new Rectangle(22, dy, Math.Max(1, Width - 38), Math.Max(1, Height - 1));
            TextRenderer.DrawText(g, shortText ?? "", Font, tr, ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) menu.Dispose();
            base.Dispose(disposing);
        }
    }

    public class PoeHeaderPanel : Panel
    {
        const string TitleText = "POE II  ·  UNOFFICIAL OPTIMIZER";

        readonly PoeAdminChip adminChip;
        readonly PoeButton btnElevate;
        readonly ToolTip tipRef;
        readonly PoeThemeToggle toggleTheme;
        readonly PoeLangButton btnLang;
        bool lastAdmin;
        int cachedTextRight = 400;

        public PoeHeaderPanel(PoeButton elevateButton, ToolTip sharedTip = null)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Dock = DockStyle.Top;
            BackColor = PoeTheme.BgHeader;

            btnElevate = elevateButton;
            tipRef = sharedTip;

            adminChip = new PoeAdminChip { Anchor = AnchorStyles.None, Margin = new Padding(0) };
            adminChip.Click += (s, e) => { if (btnElevate != null) btnElevate.TriggerClick(); };

            btnLang = new PoeLangButton { Anchor = AnchorStyles.None, Margin = new Padding(0) };
            if (sharedTip != null) sharedTip.SetToolTip(btnLang, Loc.T("hdr.lang_tip"));

            toggleTheme = new PoeThemeToggle { Anchor = AnchorStyles.None, Margin = new Padding(0) };
            if (sharedTip != null) sharedTip.SetToolTip(toggleTheme, Loc.T("hdr.theme_tip"));

            Controls.Add(adminChip);
            Controls.Add(toggleTheme);
            Controls.Add(btnLang);
            adminChip.BringToFront();
            toggleTheme.BringToFront();
            btnLang.BringToFront();

            Height = Math.Max(66, PoeTheme.FontDisplay.Height + PoeTheme.FontSmall.Height + 28);
        }

        public PoeLangButton LangButton { get { return btnLang; } }

        public void SetAdminState(bool isAdmin)
        {
            lastAdmin = isAdmin;
            adminChip.SetState(isAdmin, isAdmin ? Loc.T("hdr.admin") : Loc.T("btn.elevate"));
            if (tipRef != null)
                tipRef.SetToolTip(adminChip, Loc.T(isAdmin ? "hdr.admin_tip" : "hdr.noadmin_tip"));
            LayoutChildren();
            Invalidate();
        }

        public void RefreshLocale(ToolTip sharedTip = null)
        {
            btnLang.RefreshLabel();
            if (sharedTip != null)
            {
                sharedTip.SetToolTip(btnLang, Loc.T("hdr.lang_tip"));
                sharedTip.SetToolTip(toggleTheme, Loc.T("hdr.theme_tip"));
            }
            SetAdminState(lastAdmin);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            LayoutChildren();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            LayoutChildren();
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            LayoutChildren();
        }

        public void LayoutChildren()
        {
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            if (w < 120 || h < 20) return;

            const int padX = 18;
            const int minTextBlock = 190;
            const int textLeft = padX + 38;
            int rightX = w - padX;
            int midY = (h - 1) / 2;

            btnLang.AutoMeasure();
            int lx = Math.Max(textLeft + 80, rightX - btnLang.Width);
            int ly = Math.Max(4, midY - btnLang.Height / 2);
            btnLang.Location = new Point(lx, ly);
            rightX = lx - 10;

            toggleTheme.AutoMeasure();
            int tx = Math.Max(textLeft + 80, rightX - toggleTheme.Width);
            int ty = Math.Max(4, midY - toggleTheme.Height / 2);
            toggleTheme.Location = new Point(tx, ty);
            rightX = tx - 10;

            if (adminChip != null)
            {
                adminChip.AutoMeasure();
                if (rightX - adminChip.Width >= textLeft + minTextBlock)
                {
                    adminChip.Visible = true;
                    int ax = rightX - adminChip.Width;
                    int ay = Math.Max(4, midY - adminChip.Height / 2);
                    adminChip.Location = new Point(ax, ay);
                    rightX = ax - 14;
                }
                else
                {
                    adminChip.Visible = false;
                    rightX -= 6;
                }
            }

            int nextTextRight = Math.Max(textLeft + 40, rightX);
            if (nextTextRight != cachedTextRight)
            {
                cachedTextRight = nextTextRight;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = ClientRectangle;
            if (r.Width <= 0 || r.Height <= 0) return;

            using (var br = new LinearGradientBrush(r, PoeTheme.BgHeaderTop, PoeTheme.BgHeader, LinearGradientMode.Vertical))
                g.FillRectangle(br, r);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var gp = new GraphicsPath())
            {
                gp.AddEllipse(-20, -24, 180, r.Height + 48);
                using (var pgb = new PathGradientBrush(gp))
                {
                    pgb.CenterColor = Color.FromArgb(26, PoeTheme.BorderGold);
                    pgb.SurroundColors = new[] { Color.Transparent };
                    g.FillPath(pgb, gp);
                }
            }

            // Векторный ромб-орб в духе PoE 2
            float cx = 18 + 13;
            float cy = (r.Height - 1) / 2f;
            PoeTheme.DrawDiamond(g, cx, cy, 11.5f, PoeTheme.IsLight ? Color.FromArgb(255, 252, 245) : Color.FromArgb(28, 22, 18), PoeTheme.BorderGold);
            PoeTheme.DrawDiamond(g, cx, cy, 7.2f, Color.FromArgb(106, 28, 20), PoeTheme.Gold);
            PoeTheme.DrawDiamond(g, cx, cy, 2.6f, PoeTheme.Gold);
            g.SmoothingMode = SmoothingMode.Default;

            // Рисуем заголовок и подзаголовок напрямую (исключает перекрытие/фон дочерних Label)
            const int textLeft = 18 + 38;
            int textW = Math.Max(20, cachedTextRight - textLeft);
            int titleH = PoeTheme.FontDisplay.Height;
            int subH = PoeTheme.FontSmall.Height;
            const int gapY = 3;
            int topY = Math.Max(6, (r.Height - 1 - (titleH + gapY + subH)) / 2);

            var titleRect = new Rectangle(textLeft, topY, textW, titleH + 2);
            var subRect = new Rectangle(textLeft + 1, topY + titleH + gapY, textW, subH + 2);

            TextRenderer.DrawText(g, TitleText, PoeTheme.FontDisplay, titleRect, PoeTheme.Gold,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, Loc.T("hdr.subtitle"), PoeTheme.FontSmall, subRect, PoeTheme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            PoeTheme.DrawOrnamentalRule(g, 0, r.Width, r.Height - 1, PoeTheme.BorderBronze, PoeTheme.BorderGold);
        }
    }

    public class PoePillBadge : Control
    {
        Color accent = PoeTheme.Gold;

        public PoePillBadge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Font = PoeTheme.FontBadge;
            TabStop = false;
        }

        public void Set(string text, Color statusColor)
        {
            Text = text ?? "";
            accent = statusColor;
            AutoMeasure();
            Invalidate();
        }

        public void AutoMeasure()
        {
            var sz = TextRenderer.MeasureText(Text ?? "", Font, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            int w = Math.Max(42, sz.Width + 14);
            int h = Math.Max(20, Font.Height + 7);
            if (Width != w || Height != h) Size = new Size(w, h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (r.Width <= 0 || r.Height <= 0) return;

            Color bgBase = PoeTheme.IsLight ? PoeTheme.BgSurface : PoeTheme.BgCanvas;
            Color bg = PoeTheme.Blend(bgBase, accent, PoeTheme.IsLight ? 0.10f : 0.14f);
            Color bd = PoeTheme.Blend(bgBase, accent, PoeTheme.IsLight ? 0.42f : 0.46f);
            g.Clear(PoeTheme.ResolveParentBackColor(this));
            var prevSm = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = PoeTheme.CreateRoundedRect(r, 3))
            {
                using (var br = new SolidBrush(bg)) g.FillPath(br, path);
                using (var p = new Pen(bd, 1f)) g.DrawPath(p, path);
            }
            g.SmoothingMode = prevSm;

            var tr = new Rectangle(4, 0, Math.Max(1, Width - 8), Height);
            TextRenderer.DrawText(g, Text ?? "", Font, tr, accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    public class PoeButton : Control
    {
        PoeButtonStyle btnStyle = PoeButtonStyle.Standard;
        bool hover;
        bool pressed;
        bool autoSizedWidth = true;

        public PoeButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            Font = PoeTheme.FontButton;
            ForeColor = PoeTheme.TextPrimary;
            Cursor = Cursors.Hand;
            Margin = new Padding(0, 0, 8, 4);
            AutoMeasure();
        }

        public PoeButtonStyle ButtonStyle
        {
            get { return btnStyle; }
            set { btnStyle = value; if (autoSizedWidth) AutoMeasure(); Invalidate(); }
        }

        public bool AutoSizedWidth
        {
            get { return autoSizedWidth; }
            set { autoSizedWidth = value; if (value) AutoMeasure(); }
        }

        public override string Text
        {
            get { return base.Text; }
            set
            {
                base.Text = value;
                if (autoSizedWidth) AutoMeasure();
                Invalidate();
            }
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (autoSizedWidth) AutoMeasure();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (autoSizedWidth) AutoMeasure();
        }

        public void AutoMeasure()
        {
            string t = base.Text ?? "";
            Size sz = TextRenderer.MeasureText(t, Font, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            int padX = btnStyle == PoeButtonStyle.Primary ? 34 : 28;
            int w = Math.Max(88, sz.Width + padX);
            int h = Math.Max(32, Font.Height + 16);
            if (Width != w || Height != h) Size = new Size(w, h);
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            if (autoSizedWidth) AutoMeasure();
            return Size;
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; pressed = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && Enabled) { Focus(); pressed = true; Invalidate(); }
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (pressed) { pressed = false; Invalidate(); }
        }
        public void TriggerClick() { if (Enabled) OnClick(EventArgs.Empty); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if ((e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) && Enabled) OnClick(EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (r.Width <= 1 || r.Height <= 1) return;

            bool light = PoeTheme.IsLight;
            Color top, bot, hi, border, txt;
            if (!Enabled)
            {
                top = light ? Color.FromArgb(244, 241, 235) : Color.FromArgb(24, 22, 29);
                bot = light ? Color.FromArgb(237, 233, 226) : Color.FromArgb(19, 17, 23);
                hi = Color.Transparent;
                border = light ? Color.FromArgb(204, 196, 180) : Color.FromArgb(56, 48, 40);
                txt = PoeTheme.TextDisabled;
            }
            else if (btnStyle == PoeButtonStyle.Primary)
            {
                top = pressed ? Color.FromArgb(108, 28, 22) : hover ? PoeTheme.CrimsonHoverTop : PoeTheme.CrimsonTop;
                bot = pressed ? Color.FromArgb(66, 17, 14) : hover ? PoeTheme.CrimsonHoverBot : PoeTheme.CrimsonBot;
                hi = Color.FromArgb(55, 240, 198, 128);
                border = hover ? Color.FromArgb(232, 188, 108) : PoeTheme.BorderGold;
                txt = Color.FromArgb(250, 243, 229);
            }
            else if (btnStyle == PoeButtonStyle.Danger)
            {
                top = light
                    ? (pressed ? Color.FromArgb(244, 218, 215) : hover ? Color.FromArgb(254, 238, 236) : Color.FromArgb(255, 246, 245))
                    : (pressed ? Color.FromArgb(52, 19, 21) : hover ? Color.FromArgb(74, 26, 28) : Color.FromArgb(44, 19, 21));
                bot = light
                    ? (pressed ? Color.FromArgb(236, 204, 200) : hover ? Color.FromArgb(248, 224, 221) : Color.FromArgb(250, 236, 234))
                    : (pressed ? Color.FromArgb(32, 13, 15) : hover ? Color.FromArgb(48, 17, 19) : Color.FromArgb(28, 13, 15));
                hi = Color.FromArgb(light ? 25 : 30, 228, 94, 84);
                border = hover ? PoeTheme.Crit : (light ? Color.FromArgb(204, 104, 98) : Color.FromArgb(132, 54, 48));
                txt = light ? Color.FromArgb(158, 36, 30) : Color.FromArgb(242, 206, 200);
            }
            else if (light)
            {
                top = pressed ? Color.FromArgb(241, 235, 220) : hover ? Color.FromArgb(255, 252, 244) : Color.FromArgb(255, 255, 255);
                bot = pressed ? Color.FromArgb(233, 225, 206) : hover ? Color.FromArgb(248, 241, 224) : Color.FromArgb(248, 245, 238);
                hi = Color.FromArgb(hover ? 80 : 40, 255, 255, 255);
                border = (hover || Focused) ? PoeTheme.BorderBronzeHi : PoeTheme.BorderGold;
                txt = (hover || Focused) ? PoeTheme.Gold : PoeTheme.TextPrimary;
            }
            else
            {
                top = pressed ? Color.FromArgb(26, 24, 29) : hover ? Color.FromArgb(46, 41, 49) : Color.FromArgb(35, 32, 38);
                bot = pressed ? Color.FromArgb(19, 18, 22) : hover ? Color.FromArgb(32, 28, 35) : Color.FromArgb(24, 22, 27);
                hi = Color.FromArgb(hover ? 36 : 18, 219, 184, 114);
                border = (hover || Focused) ? PoeTheme.BorderGold : PoeTheme.BorderBronze;
                txt = (hover || Focused) ? PoeTheme.Gold : PoeTheme.TextPrimary;
            }

            g.Clear(PoeTheme.ResolveParentBackColor(this));
            var prevSm = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = PoeTheme.CreateRoundedRect(r, 4))
            {
                using (var br = new LinearGradientBrush(r, top, bot, LinearGradientMode.Vertical))
                    g.FillPath(br, path);
                if (hi.A > 0 && !pressed)
                    using (var hp = new Pen(hi, 1f))
                        g.DrawLine(hp, 4, 1, Width - 5, 1);
                using (var p = new Pen(border, (Enabled && Focused) ? 1.4f : 1f))
                    g.DrawPath(p, path);
            }
            g.SmoothingMode = prevSm;

            var textRect = new Rectangle(10, pressed ? 1 : 0, Math.Max(1, Width - 20), Math.Max(1, Height - 1));
            TextRenderer.DrawText(g, base.Text ?? "", Font, textRect, txt,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    public class PoeRadioButton : Control
    {
        bool isChecked;
        bool hover;

        public event EventHandler CheckedChanged;

        public PoeRadioButton(string text, bool checkedInitial = false)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            Font = PoeTheme.FontBody;
            ForeColor = PoeTheme.TextPrimary;
            BackColor = PoeTheme.BgSurface;
            Cursor = Cursors.Hand;
            Margin = new Padding(0, 0, 16, 4);
            base.Text = text ?? "";
            isChecked = checkedInitial;
            AutoMeasure();
        }

        public bool Checked
        {
            get { return isChecked; }
            set
            {
                if (isChecked == value) return;
                isChecked = value;
                if (isChecked && Parent != null)
                {
                    foreach (Control c in Parent.Controls)
                    {
                        var rb = c as PoeRadioButton;
                        if (rb != null && rb != this && rb.Checked) rb.Checked = false;
                    }
                }
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        void AutoMeasure()
        {
            var sz = TextRenderer.MeasureText(Text ?? "", Font, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            Size = new Size(22 + sz.Width + 6, Math.Max(32, Font.Height + 12));
        }

        public override Size GetPreferredSize(Size proposedSize) { AutoMeasure(); return Size; }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); AutoMeasure(); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); AutoMeasure(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnClick(EventArgs e) { base.OnClick(e); if (Enabled) { Focus(); Checked = true; } }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if ((e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) && Enabled) Checked = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : PoeTheme.BgSurface);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float cx = 8f;
            float cy = Height / 2f;
            Color outerBorder = !Enabled ? PoeTheme.BorderSubtle : (isChecked || hover || Focused) ? PoeTheme.BorderGold : PoeTheme.BorderBronzeHi;
            Color fill = isChecked ? (PoeTheme.IsLight ? Color.FromArgb(248, 239, 214) : Color.FromArgb(46, 35, 22)) : PoeTheme.BgInput;
            PoeTheme.DrawDiamond(g, cx, cy, 6.8f, fill, outerBorder);
            if (isChecked)
                PoeTheme.DrawDiamond(g, cx, cy, 3.2f, Enabled ? PoeTheme.Gold : PoeTheme.TextDisabled);

            Color tc = !Enabled ? PoeTheme.TextDisabled : isChecked ? PoeTheme.Gold : hover ? PoeTheme.TextPrimary : PoeTheme.TextSecondary;
            var tr = new Rectangle(21, 0, Math.Max(1, Width - 22), Height);
            TextRenderer.DrawText(g, Text ?? "", Font, tr, tc,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    public class PoeCheckBox : Control
    {
        bool isChecked;
        bool hover;

        public event EventHandler CheckedChanged;

        public PoeCheckBox(string text, bool checkedInitial = false)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.Selectable, true);
            Font = PoeTheme.FontBody;
            ForeColor = PoeTheme.TextPrimary;
            BackColor = PoeTheme.BgSurface;
            Cursor = Cursors.Hand;
            Margin = new Padding(0, 0, 16, 4);
            base.Text = text ?? "";
            isChecked = checkedInitial;
            AutoMeasure();
        }

        public bool Checked
        {
            get { return isChecked; }
            set
            {
                if (isChecked == value) return;
                isChecked = value;
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        void AutoMeasure()
        {
            var sz = TextRenderer.MeasureText(Text ?? "", Font, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            Size = new Size(22 + sz.Width + 6, Math.Max(32, Font.Height + 12));
        }

        public override Size GetPreferredSize(Size proposedSize) { AutoMeasure(); return Size; }
        protected override void OnFontChanged(EventArgs e) { base.OnFontChanged(e); AutoMeasure(); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); AutoMeasure(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnClick(EventArgs e) { base.OnClick(e); if (Enabled) { Focus(); Checked = !Checked; } }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if ((e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) && Enabled) Checked = !Checked;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : PoeTheme.BgSurface);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int sz = 14;
            var box = new Rectangle(1, (Height - sz) / 2, sz, sz);
            PoeTheme.DrawStyledCheckGlyph(g, box, isChecked, Enabled, hover || Focused);

            Color tc = !Enabled ? PoeTheme.TextDisabled : isChecked ? PoeTheme.TextPrimary : hover ? PoeTheme.TextPrimary : PoeTheme.TextSecondary;
            var tr = new Rectangle(21, 0, Math.Max(1, Width - 22), Height);
            TextRenderer.DrawText(g, Text ?? "", Font, tr, tc,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    public class PoeNavBar : Control
    {
        readonly List<string> titles = new List<string>();
        readonly List<string> badges = new List<string>();
        Rectangle[] cachedRects = new Rectangle[0];
        int selectedIndex;
        int hoverIndex = -1;

        public event EventHandler SelectedIndexChanged;

        public PoeNavBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Height = Math.Max(40, PoeTheme.FontNav.Height + 24);
            Dock = DockStyle.Top;
            BackColor = PoeTheme.BgHeader;
            Cursor = Cursors.Hand;
        }

        public void SetTabs(params string[] items)
        {
            titles.Clear();
            badges.Clear();
            foreach (var it in items) { titles.Add(it); badges.Add(""); }
            RecomputeRects();
            Invalidate();
        }

        public void UpdateTabTitles(params string[] items)
        {
            if (items.Length != titles.Count) { SetTabs(items); return; }
            for (int i = 0; i < items.Length; i++) titles[i] = items[i];
            RecomputeRects();
            Invalidate();
        }

        public void SetBadge(int index, string text)
        {
            if (index < 0 || index >= badges.Count) return;
            string v = text ?? "";
            if (badges[index] == v) return;
            badges[index] = v;
            RecomputeRects();
            Invalidate();
        }

        public int SelectedIndex
        {
            get { return selectedIndex; }
            set
            {
                if (value < 0 || value >= titles.Count || value == selectedIndex) return;
                selectedIndex = value;
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            RecomputeRects();
        }

        void RecomputeRects()
        {
            int n = titles.Count;
            cachedRects = new Rectangle[n];
            if (n == 0) return;

            int padLeft = 18;
            int padRight = 18;
            int gap = 4;
            int avail = Math.Max(n * 80, Width - padLeft - padRight - gap * (n - 1));
            var natural = new int[n];
            int total = 0;

            for (int i = 0; i < n; i++)
            {
                int tw = TextRenderer.MeasureText(titles[i], PoeTheme.FontNav, new Size(int.MaxValue, int.MaxValue),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
                int bw = 0;
                if (!string.IsNullOrEmpty(badges[i]))
                {
                    int btw = TextRenderer.MeasureText(badges[i], PoeTheme.FontNavBadge, new Size(int.MaxValue, int.MaxValue),
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
                    bw = Math.Max(20, btw + 10) + 8;
                }
                natural[i] = Math.Max(118, tw + bw + 34);
                total += natural[i];
            }

            int x = padLeft;
            for (int i = 0; i < n; i++)
            {
                int w = total <= avail ? natural[i] : Math.Max(76, (int)Math.Floor((double)natural[i] * avail / total));
                if (i == n - 1 && total > avail) w = Math.Max(76, Width - padRight - x);
                cachedRects[i] = new Rectangle(x, 0, w, Height - 1);
                x += w + gap;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int hit = -1;
            for (int i = 0; i < cachedRects.Length; i++)
                if (cachedRects[i].Contains(e.Location)) { hit = i; break; }
            if (hit != hoverIndex) { hoverIndex = hit; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverIndex != -1) { hoverIndex = -1; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            for (int i = 0; i < cachedRects.Length; i++)
                if (cachedRects[i].Contains(e.Location)) { SelectedIndex = i; break; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(PoeTheme.BgHeader);

            using (var line = new Pen(PoeTheme.BorderSubtle, 1f))
                g.DrawLine(line, 0, Height - 1, Width, Height - 1);

            if (cachedRects.Length != titles.Count) RecomputeRects();

            for (int i = 0; i < titles.Count; i++)
            {
                var r = cachedRects[i];
                bool active = i == selectedIndex;
                bool hov = i == hoverIndex;

                if (active)
                {
                    using (var br = new LinearGradientBrush(r,
                        PoeTheme.IsLight ? Color.FromArgb(255, 255, 255) : Color.FromArgb(25, 23, 27),
                        PoeTheme.IsLight ? Color.FromArgb(249, 243, 227) : Color.FromArgb(40, 32, 23),
                        LinearGradientMode.Vertical))
                        g.FillRectangle(br, r);
                    using (var pSide = new Pen(PoeTheme.BorderSubtle, 1f))
                    {
                        g.DrawLine(pSide, r.Left, 6, r.Left, Height - 1);
                        g.DrawLine(pSide, r.Right - 1, 6, r.Right - 1, Height - 1);
                    }
                    using (var p = new Pen(PoeTheme.BorderGold, 2f))
                        g.DrawLine(p, r.Left + 1, Height - 2, r.Right - 2, Height - 2);
                    PoeTheme.DrawDiamond(g, r.Left + r.Width / 2f, Height - 2.5f, 3.2f, PoeTheme.Gold);
                }
                else if (hov)
                {
                    using (var br = new SolidBrush(PoeTheme.IsLight ? Color.FromArgb(248, 245, 238) : Color.FromArgb(27, 25, 30)))
                        g.FillRectangle(br, new Rectangle(r.Left, 4, r.Width, r.Height - 4));
                    using (var p = new Pen(PoeTheme.BorderBronze, 1f))
                        g.DrawLine(p, r.Left + 8, Height - 1, r.Right - 8, Height - 1);
                }

                string title = titles[i];
                string badge = badges[i];
                bool hasBadge = !string.IsNullOrEmpty(badge);

                int badgeW = 0, badgeH = Math.Max(16, PoeTheme.FontNavBadge.Height + 4);
                if (hasBadge)
                {
                    int btw = TextRenderer.MeasureText(badge, PoeTheme.FontNavBadge, new Size(int.MaxValue, int.MaxValue),
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
                    badgeW = Math.Max(20, btw + 10);
                }

                int innerPad = 12;
                int availTextW = Math.Max(20, r.Width - innerPad * 2 - (hasBadge ? badgeW + 7 : 0));
                int measuredTextW = TextRenderer.MeasureText(title, PoeTheme.FontNav, new Size(int.MaxValue, int.MaxValue),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width;
                int drawTextW = Math.Min(availTextW, measuredTextW);
                int groupW = drawTextW + (hasBadge ? badgeW + 7 : 0);
                int startX = r.Left + Math.Max(innerPad, (r.Width - groupW) / 2);

                Color tc = active ? PoeTheme.Gold : hov ? PoeTheme.TextPrimary : PoeTheme.TextMuted;
                var tr = new Rectangle(startX, 0, drawTextW, r.Height - 1);
                TextRenderer.DrawText(g, title, PoeTheme.FontNav, tr, tc,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

                if (hasBadge)
                {
                    var brRect = new Rectangle(tr.Right + 7, (r.Height - badgeH) / 2, badgeW, badgeH);
                    Color bBg = PoeTheme.IsLight
                        ? (active ? Color.FromArgb(247, 237, 210) : Color.FromArgb(242, 239, 232))
                        : (active ? Color.FromArgb(62, 47, 26) : Color.FromArgb(31, 27, 36));
                    Color bBd = active ? PoeTheme.BorderGold : PoeTheme.BorderBronze;
                    Color bTx = active ? PoeTheme.Gold : PoeTheme.TextSecondary;
                    using (var bPath = PoeTheme.CreateRoundedRect(brRect, 3))
                    {
                        using (var br = new SolidBrush(bBg)) g.FillPath(br, bPath);
                        using (var p = new Pen(bBd, 1f)) g.DrawPath(p, bPath);
                    }
                    TextRenderer.DrawText(g, badge, PoeTheme.FontNavBadge, brRect, bTx,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                }
            }
        }
    }

    public class PoeCard : Panel
    {
        readonly Panel body;
        string title = "";
        int headerHeight;
        bool flushBody;

        public PoeCard(string cardTitle, bool flush = false)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = PoeTheme.BgSurface;
            ForeColor = PoeTheme.TextPrimary;
            title = cardTitle ?? "";
            flushBody = flush;
            UpdateHeaderPadding();

            body = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = PoeTheme.BgInput
            };
            Controls.Add(body);
        }

        public Panel Body { get { return body; } }

        public string Title
        {
            get { return title; }
            set
            {
                title = value ?? "";
                UpdateHeaderPadding();
                Invalidate();
            }
        }

        void UpdateHeaderPadding()
        {
            headerHeight = string.IsNullOrEmpty(title) ? 0 : Math.Max(30, PoeTheme.FontSection.Height + 15);
            if (flushBody)
                Padding = new Padding(1, headerHeight > 0 ? headerHeight + 1 : 1, 1, 1);
            else
                Padding = new Padding(8, headerHeight > 0 ? headerHeight + 8 : 8, 8, 8);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (r.Width <= 2 || r.Height <= 2) return;

            using (var bg = new SolidBrush(PoeTheme.BgSurface))
                g.FillRectangle(bg, ClientRectangle);
            PoeTheme.DrawWindowWatermark(g, this, e.ClipRectangle);

            if (headerHeight > 0)
            {
                var hr = new Rectangle(1, 1, Width - 2, headerHeight - 1);
                using (var br = new LinearGradientBrush(hr,
                    Color.FromArgb(228, PoeTheme.BgCardHeadTop),
                    Color.FromArgb(228, PoeTheme.BgCardHeadBot),
                    LinearGradientMode.Vertical))
                    g.FillRectangle(br, hr);
                using (var lp = new Pen(PoeTheme.BorderSubtle, 1f))
                    g.DrawLine(lp, 1, headerHeight, Width - 2, headerHeight);

                g.SmoothingMode = SmoothingMode.AntiAlias;
                PoeTheme.DrawDiamond(g, 14.5f, 1 + (headerHeight - 1) / 2f, 2.7f, PoeTheme.BorderGold);
                g.SmoothingMode = SmoothingMode.Default;

                var tr = new Rectangle(24, 1, Math.Max(10, Width - 36), headerHeight - 1);
                TextRenderer.DrawText(g, title, PoeTheme.FontSection, tr, PoeTheme.GoldSoft,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            using (var bp = new Pen(PoeTheme.BorderBronze, 1f))
                g.DrawRectangle(bp, r);

            PoeTheme.DrawCornerAccents(g, new Rectangle(0, 0, Width, Height), PoeTheme.IsLight ? Color.FromArgb(135, PoeTheme.BorderGold) : PoeTheme.BorderGold, 4);
        }
    }

    public class PoeStatTile : Panel
    {
        string headerText;
        readonly PoePillBadge badge;
        readonly ToolTip tip;
        string valueText = Loc.T("tile.scanning");
        string subText = "";
        Color accentColor = PoeTheme.BorderGold;
        int scorePct = -1;

        public void SetScore(int score)
        {
            scorePct = score < 0 ? -1 : Math.Min(100, score);
            Invalidate();
        }

        public string HeaderText
        {
            get { return headerText; }
            set { headerText = value ?? ""; Invalidate(); }
        }

        public static int RecommendedHeight()
        {
            int hTop = Math.Max(20, PoeTheme.FontBadge.Height + 7);
            int hVal = Math.Max(22, PoeTheme.FontBodyBold.Height + 5);
            int hSub = Math.Max(20, PoeTheme.FontSmall.Height + 6);
            return hTop + hVal + hSub + 22;
        }

        public PoeStatTile(string header, ToolTip sharedTip)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = PoeTheme.BgSurface;
            Margin = new Padding(0, 0, 8, 8);
            headerText = header ?? "";
            tip = sharedTip;

            badge = new PoePillBadge();
            badge.Set("…", PoeTheme.GoldMuted);
            Controls.Add(badge);
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            PositionBadge();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            PositionBadge();
        }

        void PositionBadge()
        {
            const int left = 14;
            int right = Math.Max(left + 40, ClientSize.Width - 11);
            int innerW = right - left;
            badge.AutoMeasure();
            int bw = Math.Min(badge.Width, Math.Max(40, innerW / 2));
            badge.SetBounds(right - bw, 9, bw, badge.Height);
        }

        public void SetData(string value, string sub, string badgeText, Color statusColor)
        {
            accentColor = statusColor;
            valueText = value ?? "";
            subText = sub ?? "";
            badge.Set(badgeText ?? "", statusColor);
            PositionBadge();
            if (tip != null)
            {
                string full = (headerText + ": " + valueText + (string.IsNullOrEmpty(subText) ? "" : "\n" + subText)).Trim();
                tip.SetToolTip(this, full);
                tip.SetToolTip(badge, full);
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (r.Width <= 1 || r.Height <= 1) return;

            using (var baseBr = new SolidBrush(PoeTheme.BgInput))
                g.FillRectangle(baseBr, r);
            PoeTheme.DrawWindowWatermark(g, this, e.ClipRectangle);
            using (var br = new LinearGradientBrush(r,
                PoeTheme.IsLight ? Color.FromArgb(248, 255, 255, 255) : Color.FromArgb(224, PoeTheme.BgSurfaceAlt),
                PoeTheme.IsLight ? Color.FromArgb(242, 250, 247, 240) : Color.FromArgb(212, PoeTheme.BgSurface),
                LinearGradientMode.Vertical))
                g.FillRectangle(br, r);

            using (var p = new Pen(PoeTheme.BorderBronze, 1f))
                g.DrawRectangle(p, r);
            using (var br = new SolidBrush(accentColor))
                g.FillRectangle(br, 1, 1, 3, Math.Max(1, Height - 2));

            const int left = 14;
            int right = Math.Max(left + 40, ClientSize.Width - 11);
            int innerW = right - left;
            int top = 9;
            int bh = badge.Height;

            var headRect = new Rectangle(left, top, Math.Max(20, badge.Left - left - 8), bh);
            TextRenderer.DrawText(g, headerText, PoeTheme.FontBadge, headRect, PoeTheme.GoldMuted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            int valY = top + bh + 5;
            int valH = Math.Max(20, PoeTheme.FontBodyBold.Height + 3);
            var valRect = new Rectangle(left, valY, innerW, valH);
            TextRenderer.DrawText(g, valueText, PoeTheme.FontBodyBold, valRect, PoeTheme.TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            int subY = valY + valH + 2;
            int subH = Math.Max(14, ClientSize.Height - subY - 7);
            var subRect = new Rectangle(left, subY, innerW, subH);
            TextRenderer.DrawText(g, subText, PoeTheme.FontSmall, subRect, PoeTheme.TextMuted,
                TextFormatFlags.Left | TextFormatFlags.Top |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            // Мини-шкала убрана: сводные шкалы показаны на верхней hero-карточке PoeScoreCard
        }
    }

    public class PoeBanner : Control
    {
        string bannerText = "";

        public PoeBanner(string text)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Dock = DockStyle.Top;
            Font = PoeTheme.FontSmall;
            ForeColor = PoeTheme.TextSecondary;
            BackColor = PoeTheme.BgBanner;
            bannerText = text ?? "";
            SizeChanged += (s, e) => UpdateHeight();
            UpdateHeight();
        }

        public string BannerText
        {
            get { return bannerText; }
            set { bannerText = value ?? ""; UpdateHeight(); Invalidate(); }
        }

        void UpdateHeight()
        {
            int w = Math.Max(180, ClientSize.Width - 28);
            var sz = TextRenderer.MeasureText(bannerText, Font, new Size(w, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl);
            int h = Math.Max(32, sz.Height + 18);
            if (Height != h) Height = h;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdateHeight();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (r.Width <= 1 || r.Height <= 1) return;

            using (var bg = new SolidBrush(BackColor)) g.FillRectangle(bg, r);
            PoeTheme.DrawWindowWatermark(g, this, e.ClipRectangle);
            using (var tint = new SolidBrush(Color.FromArgb(175, BackColor))) g.FillRectangle(tint, r);
            using (var p = new Pen(PoeTheme.BorderSubtle, 1f)) g.DrawRectangle(p, r);
            using (var bar = new SolidBrush(PoeTheme.BorderGold)) g.FillRectangle(bar, 0, 0, 2, Height);

            var tr = new Rectangle(14, 9, Math.Max(20, Width - 26), Math.Max(10, Height - 16));
            TextRenderer.DrawText(g, bannerText, Font, tr, ForeColor,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak |
                TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl);
        }
    }

    public class PoeSplitContainer : SplitContainer
    {
        bool hoverGrip;

        public PoeSplitContainer(Orientation orientation)
        {
            Dock = DockStyle.Fill;
            Orientation = orientation;
            BackColor = PoeTheme.BgCanvas;
            SplitterWidth = 8;
            Panel1.BackColor = PoeTheme.BgCanvas;
            Panel2.BackColor = PoeTheme.BgCanvas;
            PoeTheme.EnableDoubleBuffer(this);
            Paint += DrawGrip;
            SplitterMoved += (s, e) => Invalidate(true);
            MouseMove += (s, e) =>
            {
                bool h = SplitterRectangle.Contains(e.Location);
                if (h != hoverGrip) { hoverGrip = h; Invalidate(SplitterRectangle); }
            };
            MouseLeave += (s, e) =>
            {
                if (hoverGrip) { hoverGrip = false; Invalidate(SplitterRectangle); }
            };
        }

        void DrawGrip(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            var sr = SplitterRectangle;
            using (var bg = new SolidBrush(PoeTheme.BgCanvas))
                g.FillRectangle(bg, sr);
            PoeTheme.DrawWindowWatermark(g, this, sr);
            if (!hoverGrip) return;
            using (var bar = new SolidBrush(Color.FromArgb(165, PoeTheme.BorderGold)))
            {
                int cx = sr.Left + sr.Width / 2;
                int cy = sr.Top + sr.Height / 2;
                if (Orientation == Orientation.Horizontal)
                    g.FillRectangle(bar, cx - 22, cy - 1, 44, 2);
                else
                    g.FillRectangle(bar, cx - 1, cy - 22, 2, 44);
            }
        }
    }

    public class PoeToolbarCard : Panel
    {
        readonly FlowLayoutPanel flow;

        public PoeToolbarCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Dock = DockStyle.Top;
            BackColor = PoeTheme.BgSurface;
            Padding = new Padding(12, 8, 12, 4);

            flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoSize = false,
                BackColor = PoeTheme.BgSurface,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            Controls.Add(flow);
            Resize += (s, e) => ReflowHeight();
        }

        public Control.ControlCollection Items { get { return flow.Controls; } }

        public void ReflowHeight()
        {
            int availW = Math.Max(200, ClientSize.Width - Padding.Horizontal);
            int x = 0;
            int rowH = 0;
            int totalH = 0;

            foreach (Control c in flow.Controls)
            {
                if (!c.Visible) continue;
                var pref = c.GetPreferredSize(new Size(availW, 0));
                int cw = pref.Width + c.Margin.Horizontal;
                int ch = pref.Height + c.Margin.Vertical;
                if (x > 0 && x + cw > availW)
                {
                    totalH += rowH;
                    x = cw;
                    rowH = ch;
                }
                else
                {
                    x += cw;
                    if (ch > rowH) rowH = ch;
                }
            }
            totalH += rowH;
            int target = Math.Max(46, totalH + Padding.Vertical + 2);
            if (Height != target) Height = target;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ReflowHeight();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            if (r.Width <= 1 || r.Height <= 1) return;
            using (var bg = new SolidBrush(PoeTheme.BgSurface)) g.FillRectangle(bg, r);
            using (var p = new Pen(PoeTheme.BorderBronze, 1f)) g.DrawRectangle(p, r);
            PoeTheme.DrawCornerAccents(g, new Rectangle(0, 0, Width, Height), PoeTheme.IsLight ? Color.FromArgb(145, PoeTheme.BorderGold) : PoeTheme.BorderGold, 4);
        }
    }

    public class PoeProgressBar : Control
    {
        readonly Timer timer;
        int offset;

        public PoeProgressBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Size = new Size(168, 8);
            timer = new Timer { Interval = 32 };
            timer.Tick += (s, e) => { offset = (offset + 6) % Math.Max(1, Width + 68); Invalidate(); };
            Visible = false;
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (timer != null) timer.Enabled = Visible;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var bg = new SolidBrush(PoeTheme.BgInput)) g.FillRectangle(bg, r);
            int barW = 68;
            int x = offset - barW;
            var bar = new Rectangle(x, 1, barW, Math.Max(1, Height - 2));
            using (var br = new LinearGradientBrush(bar, PoeTheme.BgInput, PoeTheme.Gold, LinearGradientMode.Horizontal))
            {
                br.InterpolationColors = new ColorBlend(3)
                {
                    Colors = new[] { PoeTheme.BgInput, PoeTheme.Gold, PoeTheme.BgInput },
                    Positions = new[] { 0f, 0.5f, 1f }
                };
                g.SetClip(new Rectangle(1, 1, Math.Max(1, Width - 2), Math.Max(1, Height - 2)));
                g.FillRectangle(br, bar);
                g.ResetClip();
            }
            using (var p = new Pen(PoeTheme.BorderBronze, 1f)) g.DrawRectangle(p, r);
        }
    }
}

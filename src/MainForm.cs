using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Poe2Optimizer
{
    public class MainForm : Form
    {
        const int WM_ENTERSIZEMOVE = 0x0231;
        const int WM_EXITSIZEMOVE = 0x0232;

        SystemReport report;
        Plan plan;
        List<Tweak> tweaks;
        readonly PlanOptions opts = new PlanOptions();

        readonly string overrideConfig;
        readonly string screenshotDir;

        PoeHeaderPanel header;
        PoeNavBar nav;
        PoeWatermarkPanel contentHost;
        readonly List<Panel> pages = new List<Panel>();
        Label lblStatus, lblSafe;
        PoeProgressBar progress;
        PoeButton btnScan, btnReport, btnLaunchGame, btnOpenCfg, btnClearShaders, btnGoOpt;
        PoeButton btnCalc, btnApply;
        PoeButton btnThrottle, btnMonitor, btnSaveBase, btnRecalc;
        PoeButton btnRestore, btnOpenDir, btnResetGame, btnRefresh, btnElevate;
        PoeBanner driftBanner;
        Panel driftGap;
        PoeLogView logScan, logSheet, logMon, logVerdict, logTweakDesc;
        PoeDataGridView dgvChanges, dgvTweaks, dgvBackups;
        PoeRadioButton rbMax, rbBal, rbEndgame, rbWeak;
        PoeCheckBox cbAnti, cbMuteSfx, cbCleanScreen;
        PoeToolbarCard optToolbar;
        PoeStatTile tCpu, tGpu, tRam, tMon, tGame, tSys;
        PoeSplitContainer splitOpt, splitLower;
        double ratioOpt = 0.48;
        double ratioLower = 0.46;
        bool adjustingSplitters;
        readonly ToolTip tip = new ToolTip { AutoPopDelay = 15000, InitialDelay = 250 };

        bool monitoring, testing, suppressCalc, splitInit, userCleanScreen;
        readonly List<Sample> monSamples = new List<Sample>();

        public MainForm() : this(null, null) { }

        public MainForm(string overrideConfigPath, string screenshotFolder)
        {
            overrideConfig = overrideConfigPath;
            screenshotDir = screenshotFolder;
            Text = "PoE II · Unofficial Optimizer";
            AutoScaleMode = AutoScaleMode.Dpi;
            Size = new Size(1260, 850);
            MinimumSize = new Size(1000, 680);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = PoeTheme.BgCanvas;
            ForeColor = PoeTheme.TextPrimary;
            Font = PoeTheme.FontBody;
            DoubleBuffered = true;
            var appIcon = PoeTheme.LoadAppIcon();
            if (appIcon != null) Icon = appIcon;
            BuildUi();
            Shown += async (s, e) =>
            {
                header.LayoutChildren();
                await DoScan();
                if (screenshotDir != null) TakeScreenshots();
            };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            PoeTheme.ApplyDarkTitleBar(Handle);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_ENTERSIZEMOVE)
            {
                PoeTheme.IsResizing = true;
            }
            else if (m.Msg == WM_EXITSIZEMOVE)
            {
                PoeTheme.IsResizing = false;
                base.WndProc(ref m);
                FinishResize();
                return;
            }
            base.WndProc(ref m);
        }

        void FinishResize()
        {
            if (header != null) header.LayoutChildren();
            if (pages.Count > 1 && pages[1].Visible)
            {
                if (optToolbar != null) optToolbar.ReflowHeight();
                ApplySplitterRatios();
            }
            Invalidate(true);
        }

        FormWindowState lastWinState = FormWindowState.Normal;
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState != lastWinState)
            {
                lastWinState = WindowState;
                if (WindowState != FormWindowState.Minimized) FinishResize();
                return;
            }
            if (header != null) header.LayoutChildren();
            if (!PoeTheme.IsResizing && pages.Count > 1 && pages[1].Visible)
            {
                if (optToolbar != null) optToolbar.ReflowHeight();
                ApplySplitterRatios();
            }
        }

        // ============================== UI ==============================
        void BuildUi()
        {
            SuspendLayout();

            btnElevate = Btn("Запустить от админа", PoeButtonStyle.Standard, Elevate);
            header = new PoeHeaderPanel(btnElevate);

            nav = new PoeNavBar();
            nav.SetTabs("I. СИСТЕМА", "II. ОПТИМИЗАЦИЯ", "III. МОНИТОРИНГ", "IV. БЭКАПЫ");
            nav.SelectedIndexChanged += (s, e) => ShowPage(nav.SelectedIndex);

            // Статус-бар с короткой отметкой безопасности
            var status = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = Math.Max(30, PoeTheme.FontSmall.Height + 14),
                ColumnCount = 3,
                RowCount = 1,
                BackColor = PoeTheme.BgHeader,
                Padding = new Padding(18, 0, 18, 0)
            };
            status.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            status.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            status.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            lblStatus = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                ForeColor = PoeTheme.TextMuted,
                Font = PoeTheme.FontSmall,
                Text = "Готово",
                Margin = new Padding(0)
            };
            progress = new PoeProgressBar { Anchor = AnchorStyles.Right, Margin = new Padding(10, 0, 12, 0) };
            lblSafe = new Label
            {
                AutoSize = true,
                Anchor = AnchorStyles.Right,
                ForeColor = PoeTheme.GoldMuted,
                Font = PoeTheme.FontBadge,
                Text = "Unofficial  ·  Не аффилирована с GGG  ·  Не трогает память игры и Content.ggpk",
                Margin = new Padding(10, 0, 0, 0)
            };
            tip.SetToolTip(lblSafe, "Неофициальная утилита (не связана с Grinding Gear Games). Работает при закрытой игре и меняет только poe2_production_Config.ini и стандартные настройки Windows.");
            status.Controls.Add(lblStatus, 0, 0);
            status.Controls.Add(progress, 1, 0);
            status.Controls.Add(lblSafe, 2, 0);
            var statusLine = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = PoeTheme.BorderSubtle };

            contentHost = new PoeWatermarkPanel { Dock = DockStyle.Fill, Padding = new Padding(18, 14, 18, 12) };
            pages.Add(PageSystem());
            pages.Add(PageOptimize());
            pages.Add(PageMonitor());
            pages.Add(PageBackups());
            foreach (var p in pages)
            {
                p.Dock = DockStyle.Fill;
                p.BackColor = PoeTheme.BgCanvas;
                p.Visible = false;
                contentHost.Controls.Add(p);
            }
            pages[0].Visible = true;

            Controls.Add(contentHost);
            Controls.Add(nav);
            Controls.Add(header);
            Controls.Add(statusLine);
            Controls.Add(status);
            ResumeLayout(true);
            UpdateAdmin();
        }

        void ShowPage(int i)
        {
            for (int k = 0; k < pages.Count; k++) pages[k].Visible = k == i;
            if (i == 1)
            {
                if (optToolbar != null) optToolbar.ReflowHeight();
                ApplySplitterRatios();
            }
            if (i == 3) RefreshBackups();
            pages[i].Invalidate(true);
        }

        PoeButton Btn(string text, PoeButtonStyle style, Action a)
        {
            var b = new PoeButton { Text = text, ButtonStyle = style };
            b.Click += (s, e) => { if (b.Enabled) a(); };
            return b;
        }

        static FlowLayoutPanel ActionBar()
        {
            return new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = true,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
                Padding = new Padding(0, 0, 0, 8)
            };
        }

        static Panel Gap(int h) { return new Panel { Dock = DockStyle.Top, Height = h, BackColor = Color.Transparent }; }

        static void Fill(PoeCard card, Control c) { c.Dock = DockStyle.Fill; card.Body.Controls.Add(c); }

        // ---------- I. Система ----------
        Panel PageSystem()
        {
            var p = new PoeWatermarkPanel();
            var bar = ActionBar();
            btnScan = Btn("Сканировать заново", PoeButtonStyle.Standard, async () => await DoScan());
            btnReport = Btn("Сохранить отчёт…", PoeButtonStyle.Standard, SaveReport);
            btnOpenCfg = Btn("Папка конфига / фильтров", PoeButtonStyle.Standard, OpenConfigFolder);
            btnClearShaders = Btn("Очистить шейдеры", PoeButtonStyle.Standard, ClearShadersNow);
            btnLaunchGame = Btn("Запустить PoE 2", PoeButtonStyle.Standard, LaunchGame);
            btnGoOpt = Btn("К оптимизации  →", PoeButtonStyle.Primary, () => nav.SelectedIndex = 1);
            tip.SetToolTip(btnClearShaders, "Удаляет накопленный кэш шейдеров PoE 2. Полезно после крупных патчей при статтерах.");
            bar.Controls.AddRange(new Control[] { btnScan, btnReport, btnOpenCfg, btnClearShaders, btnLaunchGame, btnGoOpt });

            int tileH = PoeStatTile.RecommendedHeight();
            var grid = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = (tileH + 8) * 2,
                ColumnCount = 3,
                RowCount = 2,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            for (int i = 0; i < 3; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

            tCpu = Tile("ПРОЦЕССОР"); tGpu = Tile("ВИДЕОКАРТА"); tRam = Tile("ПАМЯТЬ И XMP");
            tMon = Tile("МОНИТОР"); tGame = Tile("PATH OF EXILE 2"); tSys = Tile("СИСТЕМА И ПИТАНИЕ");
            grid.Controls.Add(tCpu, 0, 0); grid.Controls.Add(tGpu, 1, 0); grid.Controls.Add(tRam, 2, 0);
            grid.Controls.Add(tMon, 0, 1); grid.Controls.Add(tGame, 1, 1); grid.Controls.Add(tSys, 2, 1);
            tRam.Margin = new Padding(0, 0, 0, 8);
            tSys.Margin = new Padding(0, 0, 0, 8);

            var card = new PoeCard("ДИАГНОСТИКА И РЕКОМЕНДАЦИИ", flush: true) { Dock = DockStyle.Fill };
            logScan = new PoeLogView(PoeTheme.FontBody, 16, 12);
            Fill(card, logScan);

            p.Controls.Add(card);
            p.Controls.Add(Gap(4));
            p.Controls.Add(grid);
            p.Controls.Add(bar);
            return p;
        }

        PoeStatTile Tile(string h) { var t = new PoeStatTile(h, tip); t.Dock = DockStyle.Fill; return t; }

        // ---------- II. Оптимизация ----------
        Panel PageOptimize()
        {
            var p = new PoeWatermarkPanel();
            optToolbar = new PoeToolbarCard();
            rbMax = new PoeRadioButton("Макс. FPS", true);
            rbBal = new PoeRadioButton("Баланс", false);
            rbEndgame = new PoeRadioButton("Карты / Breach", false);
            rbWeak = new PoeRadioButton("Слабый ПК", false);
            tip.SetToolTip(rbEndgame, "Минимум фризов в густых пачках: упор на Dynamic Culling, динамическое разрешение и низкую нагрузку звука.");
            tip.SetToolTip(rbWeak, "Агрессивная оптимизация для слабых ПК и ноутбуков: графика в минимум, лимит 60 FPS, отключение SFX на CPU (=false).");

            var sep = new Panel { Width = 1, Height = 20, BackColor = PoeTheme.BorderSubtle, Margin = new Padding(0, 6, 14, 4) };
            cbAnti = new PoeCheckBox("Анти-троттлинг", false);
            cbCleanScreen = new PoeCheckBox("Чистый экран", false);
            cbMuteSfx = new PoeCheckBox("Без SFX (=false, CPU ↑)", false) { Margin = new Padding(0, 0, 16, 4) };
            tip.SetToolTip(cbAnti, "Снижает лимит FPS и активирует эффективный Turbo Boost для ноутбуков и горячих ПК.");
            tip.SetToolTip(cbCleanScreen, "Уменьшает визуальный шум от скилов: Bloom → 0, отключает экранные эффекты, Runic Ward, искажения времени и анимации UI, активирует Dynamic Culling. Архивы игры не трогает.");
            tip.SetToolTip(cbMuteSfx, "Неофициальный твик конфига (на свой страх и риск): отключает CPU-декодирование SFX и музыки (=false). Лутфильтр, боссы и чат остаются.");

            rbMax.CheckedChanged += (s, e) => { if (rbMax.Checked) OnProfileChanged(); };
            rbBal.CheckedChanged += (s, e) => { if (rbBal.Checked) OnProfileChanged(); };
            rbEndgame.CheckedChanged += (s, e) => { if (rbEndgame.Checked) OnProfileChanged(); };
            rbWeak.CheckedChanged += (s, e) => { if (rbWeak.Checked) OnProfileChanged(); };
            cbAnti.CheckedChanged += (s, e) => AutoCalc();
            cbCleanScreen.CheckedChanged += (s, e) =>
            {
                if (!suppressCalc)
                {
                    if (rbEndgame.Checked || rbWeak.Checked)
                    {
                        if (!cbCleanScreen.Checked) { suppressCalc = true; cbCleanScreen.Checked = true; suppressCalc = false; return; }
                    }
                    else
                    {
                        userCleanScreen = cbCleanScreen.Checked;
                    }
                }
                AutoCalc();
            };
            cbMuteSfx.CheckedChanged += (s, e) => AutoCalc();

            btnCalc = Btn("Пересчитать", PoeButtonStyle.Standard, Calc);
            btnApply = Btn("ПРИМЕНИТЬ С БЭКАПОМ", PoeButtonStyle.Primary, async () => await DoApply());
            optToolbar.Items.AddRange(new Control[] { rbMax, rbBal, rbEndgame, rbWeak, sep, cbAnti, cbCleanScreen, cbMuteSfx, btnCalc, btnApply });
            optToolbar.ReflowHeight();

            driftBanner = new PoeBanner("") { Visible = false, ForeColor = PoeTheme.Warn };
            driftGap = Gap(8);
            driftGap.Visible = false;

            // Верх: изменения конфига (+ колонка «Эффект»)
            dgvChanges = new PoeDataGridView();
            PoeTheme.StyleGrid(dgvChanges);
            dgvChanges.Columns.Add(new DataGridViewCheckBoxColumn
            {
                HeaderText = "✓",
                Width = 36,
                MinimumWidth = 36,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Resizable = DataGridViewTriState.False
            });
            dgvChanges.Columns.Add(TextCol("Настройка", 22, 130));
            var colChange = TextCol("Было → Станет", 17, 120);
            colChange.DefaultCellStyle.Font = PoeTheme.FontBodyBold;
            colChange.DefaultCellStyle.ForeColor = PoeTheme.Gold;
            colChange.DefaultCellStyle.SelectionForeColor = PoeTheme.Gold;
            dgvChanges.Columns.Add(colChange);
            var colImp = TextCol("Эффект", 11, 84);
            colImp.DefaultCellStyle.Font = PoeTheme.FontSmallBold;
            colImp.DefaultCellStyle.ForeColor = PoeTheme.Ok;
            colImp.DefaultCellStyle.SelectionForeColor = PoeTheme.Ok;
            dgvChanges.Columns.Add(colImp);
            var colKey = TextCol("Ключ INI", 16, 120);
            colKey.DefaultCellStyle.Font = PoeTheme.FontMonoSmall;
            colKey.DefaultCellStyle.ForeColor = PoeTheme.TextMuted;
            colKey.DefaultCellStyle.SelectionForeColor = PoeTheme.TextSecondary;
            dgvChanges.Columns.Add(colKey);
            dgvChanges.Columns.Add(TextCol("Почему", 34, 175));
            for (int i = 1; i < dgvChanges.Columns.Count; i++) dgvChanges.Columns[i].ReadOnly = true;
            dgvChanges.CurrentCellDirtyStateChanged += (s, e) => { if (dgvChanges.IsCurrentCellDirty) dgvChanges.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            dgvChanges.CellValueChanged += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex != 0) return;
                var c = dgvChanges.Rows[e.RowIndex].Tag as PlannedChange;
                if (c == null) return;
                c.Enabled = Convert.ToBoolean(dgvChanges.Rows[e.RowIndex].Cells[0].Value);
                UpdatePlanStatus();
            };
            var cardChanges = new PoeCard("ИЗМЕНЕНИЯ КОНФИГА  ·  POE2_PRODUCTION_CONFIG.INI", flush: true);
            Fill(cardChanges, dgvChanges);

            // Низ слева: системные твики + описание
            dgvTweaks = new PoeDataGridView { Dock = DockStyle.Fill, Margin = new Padding(0) };
            PoeTheme.StyleGrid(dgvTweaks);
            dgvTweaks.Columns.Add(new DataGridViewCheckBoxColumn
            {
                HeaderText = "✓",
                Width = 36,
                MinimumWidth = 36,
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Resizable = DataGridViewTriState.False
            });
            dgvTweaks.Columns.Add(TextCol("Оптимизация", 68, 148));
            var colSt = TextCol("Статус", 32, 96);
            colSt.DefaultCellStyle.Font = PoeTheme.FontSmallBold;
            dgvTweaks.Columns.Add(colSt);
            dgvTweaks.Columns[1].ReadOnly = true;
            dgvTweaks.Columns[2].ReadOnly = true;
            dgvTweaks.CurrentCellDirtyStateChanged += (s, e) => { if (dgvTweaks.IsCurrentCellDirty) dgvTweaks.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            dgvTweaks.CellValueChanged += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex != 0) return;
                var t = dgvTweaks.Rows[e.RowIndex].Tag as Tweak;
                if (t == null) return;
                t.Recommended = t.Available && Convert.ToBoolean(dgvTweaks.Rows[e.RowIndex].Cells[0].Value);
                UpdatePlanStatus();
            };
            dgvTweaks.SelectionChanged += (s, e) => ShowTweakDesc();

            logTweakDesc = new PoeLogView(PoeTheme.FontSmall, 12, 8) { Dock = DockStyle.Fill, Margin = new Padding(0) };
            var descLine = new Panel { Dock = DockStyle.Fill, BackColor = PoeTheme.BorderSubtle, Margin = new Padding(0) };

            var tweaksLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = PoeTheme.BgInput,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            tweaksLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            tweaksLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            tweaksLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 1f));
            tweaksLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, Math.Max(82, PoeTheme.FontSmall.Height * 4 + 24)));
            tweaksLayout.Controls.Add(dgvTweaks, 0, 0);
            tweaksLayout.Controls.Add(descLine, 0, 1);
            tweaksLayout.Controls.Add(logTweakDesc, 0, 2);

            var cardTweaks = new PoeCard("СИСТЕМНЫЕ ОПТИМИЗАЦИИ WINDOWS", flush: true);
            Fill(cardTweaks, tweaksLayout);

            // Низ справа: лист настроек
            logSheet = new PoeLogView(PoeTheme.FontSheet, 14, 10);
            var cardSheet = new PoeCard("ЛИСТ НАСТРОЕК И РУЧНЫЕ РЕКОМЕНДАЦИИ", flush: true);
            Fill(cardSheet, logSheet);

            splitLower = new PoeSplitContainer(Orientation.Vertical);
            cardTweaks.Dock = DockStyle.Fill;
            cardSheet.Dock = DockStyle.Fill;
            splitLower.Panel1.Controls.Add(cardTweaks);
            splitLower.Panel2.Controls.Add(cardSheet);

            splitOpt = new PoeSplitContainer(Orientation.Horizontal);
            cardChanges.Dock = DockStyle.Fill;
            splitOpt.Panel1.Controls.Add(cardChanges);
            splitOpt.Panel2.Controls.Add(splitLower);

            splitOpt.SplitterMoved += (s, e) =>
            {
                if (!adjustingSplitters && splitInit && splitOpt.Height > 0)
                    ratioOpt = (double)splitOpt.SplitterDistance / splitOpt.Height;
            };
            splitLower.SplitterMoved += (s, e) =>
            {
                if (!adjustingSplitters && splitInit && splitLower.Width > 0)
                    ratioLower = (double)splitLower.SplitterDistance / splitLower.Width;
            };

            p.Controls.Add(splitOpt);
            p.Controls.Add(driftGap);
            p.Controls.Add(driftBanner);
            p.Controls.Add(Gap(10));
            p.Controls.Add(optToolbar);
            return p;
        }

        static DataGridViewTextBoxColumn TextCol(string header, float weight, int minWidth)
        {
            var c = new DataGridViewTextBoxColumn
            {
                HeaderText = header,
                FillWeight = weight,
                MinimumWidth = minWidth,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            c.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            return c;
        }

        void ApplySplitterRatios()
        {
            if (splitOpt == null || splitLower == null) return;
            adjustingSplitters = true;
            try
            {
                const int minTop = 160, minBot = 200;
                int availH = splitOpt.Height - splitOpt.SplitterWidth;
                if (availH >= minTop + minBot)
                {
                    if (splitOpt.Panel1MinSize != minTop) splitOpt.Panel1MinSize = minTop;
                    if (splitOpt.Panel2MinSize != minBot) splitOpt.Panel2MinSize = minBot;
                    int targetH = (int)Math.Round(splitOpt.Height * ratioOpt);
                    splitOpt.SplitterDistance = Math.Max(minTop, Math.Min(availH - minBot, targetH));
                }

                const int minLeft = 320, minRight = 280;
                int availW = splitLower.Width - splitLower.SplitterWidth;
                if (availW >= minLeft + minRight)
                {
                    if (splitLower.Panel1MinSize != minLeft) splitLower.Panel1MinSize = minLeft;
                    if (splitLower.Panel2MinSize != minRight) splitLower.Panel2MinSize = minRight;
                    int targetW = (int)Math.Round(splitLower.Width * ratioLower);
                    splitLower.SplitterDistance = Math.Max(minLeft, Math.Min(availW - minRight, targetW));
                }
                splitInit = true;
            }
            catch { }
            finally { adjustingSplitters = false; }
        }

        // ---------- III. Мониторинг ----------
        Panel PageMonitor()
        {
            var p = new PoeWatermarkPanel();
            var bar = ActionBar();
            btnThrottle = Btn("Тест троттлинга CPU (60 с)", PoeButtonStyle.Standard, async () => await DoThrottle());
            btnMonitor = Btn("Старт мониторинга игры", PoeButtonStyle.Standard, ToggleMonitor);
            btnSaveBase = Btn("Сохранить как «ДО»", PoeButtonStyle.Standard, SaveMonitorBaseline);
            btnSaveBase.Enabled = false;
            btnRecalc = Btn("Пересчитать по результатам  →", PoeButtonStyle.Primary, () => { nav.SelectedIndex = 1; Calc(); });
            tip.SetToolTip(btnSaveBase, "Сохраняет текущий замер как эталон ДО оптимизации. Следующий замер автоматически покажет разницу ДО → ПОСЛЕ.");
            bar.Controls.AddRange(new Control[] { btnThrottle, btnMonitor, btnSaveBase, btnRecalc });

            var banner = new PoeBanner(
                "• Тест троттлинга — 60 с нагрузки на CPU для проверки удержания частот. Перед стартом закройте игру.\n" +
                "• Мониторинг «ДО / ПОСЛЕ» — нажмите «Старт», поиграйте 2–5 минут на карте → «Стоп и анализ» → «Сохранить как «ДО»». После оптимизации повторите — программа сравнит показатели.\n" +
                "• Только пассивное чтение счётчиков Windows, без вмешательства в процесс игры.");

            var cardVerdict = new PoeCard("ВЕРДИКТ И СРАВНЕНИЕ  «ДО / ПОСЛЕ»", flush: true)
            {
                Dock = DockStyle.Bottom,
                Height = Math.Max(142, PoeTheme.FontBody.Height * 5 + 58)
            };
            logVerdict = new PoeLogView(PoeTheme.FontBody, 14, 10);
            var existingBase = GameMonitor.LoadBaseline();
            logVerdict.SetPlainText(
                existingBase != null
                    ? string.Format("Сохранён эталон «ДО» от {0:dd.MM.yyyy HH:mm} (GPU {1:0}%, CPU пик. ядро {2:0}%, VRAM {3:0} МБ). После нового замера появится сравнение.",
                        existingBase.TakenAt, existingBase.GpuAvg, existingBase.CpuMaxCoreAvg, existingBase.VramMaxMB)
                    : "Запустите тест троттлинга или мониторинг игры — здесь появится вывод.",
                PoeTheme.TextMuted);
            Fill(cardVerdict, logVerdict);

            var cardMon = new PoeCard("ТЕЛЕМЕТРИЯ В РЕАЛЬНОМ ВРЕМЕНИ", flush: true) { Dock = DockStyle.Fill };
            logMon = new PoeLogView(PoeTheme.FontMonoSmall, 14, 10) { MaxParagraphs = 2000 };
            Fill(cardMon, logMon);

            p.Controls.Add(cardMon);
            p.Controls.Add(Gap(10).WithDock(DockStyle.Bottom));
            p.Controls.Add(cardVerdict);
            p.Controls.Add(Gap(10));
            p.Controls.Add(banner);
            p.Controls.Add(bar);
            return p;
        }

        // ---------- IV. Бэкапы ----------
        Panel PageBackups()
        {
            var p = new PoeWatermarkPanel();
            var bar = ActionBar();
            btnRestore = Btn("Откатить выбранный бэкап", PoeButtonStyle.Primary, DoRestore);
            btnOpenDir = Btn("Открыть папку", PoeButtonStyle.Standard, () => { var d = SelectedBackup(); if (d != null) Process.Start("explorer.exe", "\"" + d + "\""); });
            btnResetGame = Btn("Сброс игры к заводским", PoeButtonStyle.Danger, DoResetGame);
            btnRefresh = Btn("Обновить", PoeButtonStyle.Standard, RefreshBackups);
            bar.Controls.AddRange(new Control[] { btnRestore, btnOpenDir, btnResetGame, btnRefresh });

            var banner = new PoeBanner(
                "• Перед каждым применением создаётся точка восстановления с автономным файлом RESTORE.cmd (откат конфига, реестра и схемы питания).\n" +
                "• «Заводские настройки» (_ORIGINAL) — снимок до первого запуска оптимизатора.\n" +
                "• Папка бэкапов: " + BackupSession.BackupsRoot);

            dgvBackups = new PoeDataGridView();
            PoeTheme.StyleGrid(dgvBackups);
            dgvBackups.ReadOnly = true;
            dgvBackups.Columns.Add(TextCol("Точка восстановления", 26, 165));
            dgvBackups.Columns.Add(TextCol("Что изменено", 32, 195));
            var colDir = TextCol("Путь", 42, 240);
            colDir.DefaultCellStyle.Font = PoeTheme.FontMonoSmall;
            colDir.DefaultCellStyle.ForeColor = PoeTheme.TextMuted;
            colDir.DefaultCellStyle.SelectionForeColor = PoeTheme.TextSecondary;
            dgvBackups.Columns.Add(colDir);
            var card = new PoeCard("ТОЧКИ ВОССТАНОВЛЕНИЯ", flush: true) { Dock = DockStyle.Fill };
            Fill(card, dgvBackups);

            p.Controls.Add(card);
            p.Controls.Add(Gap(10));
            p.Controls.Add(banner);
            p.Controls.Add(bar);
            return p;
        }

        // ============================== Быстрые действия ==============================
        void OpenConfigFolder()
        {
            try
            {
                string dir = report != null && !string.IsNullOrEmpty(report.Game.ConfigPath)
                    ? Path.GetDirectoryName(report.Game.ConfigPath)
                    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"My Games\Path of Exile 2");
                if (Directory.Exists(dir)) Process.Start("explorer.exe", "\"" + dir + "\"");
                else MessageBox.Show(this, "Папка не найдена:\n" + dir, "POE2 Optimizer", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "POE2 Optimizer", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void ClearShadersNow()
        {
            if (report == null) return;
            if (GameLocator.IsGameRunning()) { MessageBox.Show(this, "Сначала закройте Path of Exile 2.", "Игра запущена", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (report.Game.ShaderCacheDirs.Count == 0 || report.Game.ShaderCacheBytes == 0) { MessageBox.Show(this, "Кэш шейдеров PoE 2 не найден или уже очищен.", "Очистка шейдеров"); return; }
            string sizeStr = Util.Bytes(report.Game.ShaderCacheBytes);
            if (MessageBox.Show(this, "Очистить содержимое папок кэша шейдеров PoE 2 (" + sizeStr + ")? Сами папки сохранятся.\n\nНа первых 1–2 картах игра заново скомпилирует шейдеры — возможны короткие подлагивания.", "Очистка шейдеров", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            long freed; List<string> errs;
            int cnt = Engine.ClearShaderCache(report, out freed, out errs);
            UpdateQuickButtons();
            RenderTiles();
            Calc();
            lblStatus.Text = "Кэш шейдеров очищен: освобождено " + Util.Bytes(freed) + ".";
            if (errs.Count > 0)
                MessageBox.Show(this, "Очищено: " + Util.Plural(cnt, "папка", "папки", "папок") + " (" + Util.Bytes(freed) + ").\nЗанятые файлы пропущены:\n" + string.Join("\n", errs), "Очистка шейдеров", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        void LaunchGame()
        {
            if (report == null || report.Game.InstallDir == null)
            {
                MessageBox.Show(this, "Установленная копия Path of Exile 2 не найдена.", "Запуск игры", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                if (report.Game.Source.StartsWith("Steam", StringComparison.OrdinalIgnoreCase))
                    Process.Start(new ProcessStartInfo("steam://rungameid/" + GameLocator.SteamAppId) { UseShellExecute = true });
                else if (report.Game.Exes.Count > 0)
                    Process.Start(new ProcessStartInfo(report.Game.Exes[0]) { WorkingDirectory = report.Game.InstallDir, UseShellExecute = true });
                lblStatus.Text = "Запуск Path of Exile 2…";
            }
            catch (Exception ex) { MessageBox.Show(this, "Не удалось запустить игру: " + ex.Message, "Запуск игры", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void UpdateQuickButtons()
        {
            if (report == null) return;
            btnClearShaders.Text = report.Game.ShaderCacheBytes > 0
                ? "Очистить шейдеры (" + Util.Bytes(report.Game.ShaderCacheBytes) + ")"
                : "Шейдеры очищены";
            btnClearShaders.Enabled = report.Game.ShaderCacheDirs.Count > 0 && report.Game.ShaderCacheBytes > 0;
            btnLaunchGame.Enabled = report.Game.InstallDir != null;
        }

        void SaveMonitorBaseline()
        {
            if (report == null || report.LastSnapshot == null) return;
            GameMonitor.SaveBaseline(report.LastSnapshot);
            lblStatus.Text = "Эталон «ДО» сохранён. После применения оптимизации проведите повторный замер.";
        }

        // ============================== Логика ==============================
        void Busy(bool on, string text)
        {
            progress.Visible = on;
            lblStatus.Text = text;
            foreach (var b in new[] { btnScan, btnCalc, btnApply, btnThrottle, btnRestore, btnResetGame, btnGoOpt, btnClearShaders })
                if (b != null) b.Enabled = !on;
            if (!on && report != null) UpdateQuickButtons();
            if (testing || monitoring) { btnApply.Enabled = false; btnScan.Enabled = false; }
        }

        void UpdateAdmin() { header.SetAdminState(Util.IsAdmin()); }

        void Elevate()
        {
            try
            {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath) { Verb = "runas", UseShellExecute = true });
                Application.Exit();
            }
            catch { }
        }

        async Task DoScan()
        {
            Busy(true, "Сканирование системы…");
            logScan.Clear();
            var sr = await Task.Run(() => Scanner.Scan(t => { try { BeginInvoke(new Action(() => lblStatus.Text = "Сканирование: " + t)); } catch { } }));
            if (overrideConfig != null)
            {
                sr.Game.ConfigPath = overrideConfig;
                sr.Game.ConfigExists = File.Exists(overrideConfig);
                sr.Findings.Clear();
                Advisor.Analyze(sr);
            }
            if (report != null)
            {
                sr.ThrottleTested = report.ThrottleTested; sr.CpuThrottleDetected = report.CpuThrottleDetected; sr.ThrottleSummary = report.ThrottleSummary;
                sr.MonitorDone = report.MonitorDone; sr.LastBottleneck = report.LastBottleneck; sr.MonitorSummary = report.MonitorSummary;
                sr.LastSnapshot = report.LastSnapshot;
            }
            report = sr;
            suppressCalc = true;
            cbAnti.Checked = report.IsLaptop || report.CpuThrottleDetected;
            suppressCalc = false;
            RenderFindings();
            UpdateDriftBanner();
            Calc();
            Busy(false, "Сканирование завершено. Проверьте рекомендации и перейдите во вкладку «Оптимизация».");
        }

        void UpdateDriftBanner()
        {
            var drift = report != null && report.Game.ConfigExists ? Engine.CheckPatchDrift(report.Game.ConfigPath) : null;
            if (drift != null)
            {
                driftBanner.BannerText = string.Format(
                    "▲  Обнаружены изменения конфига после последнего применения («{0}» от {1:dd.MM.yyyy}): {2} ({3}). Возможно, вышел патч PoE 2 — нажмите «ПРИМЕНИТЬ С БЭКАПОМ», чтобы вернуть настройки.",
                    drift.ProfileName, drift.AppliedAt, Util.Plural(drift.ChangedCount, "изменённый параметр", "изменённых параметра", "изменённых параметров"), string.Join(", ", drift.Keys.Take(5)) + (drift.Keys.Count > 5 ? "…" : ""));
                driftBanner.Visible = true;
                driftGap.Visible = true;
            }
            else
            {
                driftBanner.Visible = false;
                driftGap.Visible = false;
            }
        }

        void RenderTiles()
        {
            var r = report;
            var g = r.MainGpu;
            Color tierC = r.CpuTier >= 4 ? PoeTheme.Ok : r.CpuTier >= 3 ? PoeTheme.BorderGold : PoeTheme.Warn;
            tCpu.SetData(r.CpuName, string.Format("{0} / {1}{2}",
                Util.Plural(r.CpuCores, "ядро", "ядра", "ядер"),
                Util.Plural(r.CpuThreads, "поток", "потока", "потоков"),
                r.CpuX3D ? " · 3D V-Cache" : ""), "КЛАСС " + r.CpuTier + "/5", tierC);

            Color gC = g.Tier >= 4 ? PoeTheme.Ok : g.Tier >= 3 ? PoeTheme.BorderGold : PoeTheme.Warn;
            string drv = g.DriverDate.HasValue ? "драйвер " + g.DriverDate.Value.ToString("dd.MM.yyyy") : (g.DriverVersion != "" ? "драйвер " + g.DriverVersion : "");
            tGpu.SetData(g.Name, (g.VramMB > 0 ? Util.Bytes(g.VramMB * 1048576L) + " VRAM" : "VRAM ?") + (drv != "" ? " · " + drv : ""), "КЛАСС " + g.Tier + "/5", gC);

            string xb; Color xc;
            switch (r.XmpStatus)
            {
                case "on": xb = "XMP ВКЛ"; xc = PoeTheme.Ok; break;
                case "off": xb = "XMP ВЫКЛ"; xc = PoeTheme.Crit; break;
                case "likely_off": xb = "XMP ?"; xc = PoeTheme.Warn; break;
                case "n/a": xb = "XMP Н/Д"; xc = PoeTheme.GoldSoft; break;
                default: xb = "XMP ?"; xc = PoeTheme.GoldSoft; break;
            }
            if (r.RamTotalMB > 0 && r.RamTotalMB < 15000) xc = PoeTheme.Crit;
            string ramSub = r.Ram.Count > 0 ? string.Format("{0} MT/s · {1}", r.RamConfigured, Util.Plural(r.Ram.Count, "планка", "планки", "планок")) : "частота: см. Диспетчер задач";
            tRam.SetData(Util.Bytes(r.RamTotalMB * 1048576L) + (r.RamType != "?" ? " " + r.RamType : ""), ramSub, xb, xc);

            var d = r.Display;
            bool notMax = d.MaxRefreshAtRes > d.Refresh + 5;
            tMon.SetData(string.Format("{0}×{1} @ {2} Гц", d.Width, d.Height, d.Refresh),
                notMax ? "Доступно " + d.MaxRefreshAtRes + " Гц — включите в Windows" : "Лимит FPS: " + (plan != null ? plan.FpsCap : (d.Refresh >= 100 ? d.Refresh - 3 : d.Refresh)),
                notMax ? "▲ НЕ МАКС." : d.Refresh + " ГЦ", notMax ? PoeTheme.Warn : PoeTheme.Ok);

            var gm = r.Game;
            string gb = gm.InstallDir == null ? "НЕ НАЙДЕНА" : gm.Source.StartsWith("Steam") ? "STEAM" : "GGG";
            Color gcol = gm.InstallDir == null ? PoeTheme.Warn : gm.ConfigExists ? PoeTheme.Ok : PoeTheme.Warn;
            string gSub = (gm.DriveType != "неизвестно" ? gm.DriveType : "диск ?") + (gm.ShaderCacheBytes > 0 ? " · кэш " + Util.Bytes(gm.ShaderCacheBytes) : "");
            tGame.SetData(gm.ConfigExists ? "Конфиг найден" : "Конфиг не найден", gSub, gb, gcol);

            tSys.SetData(r.OsName == "" ? "Windows" : r.OsName, "Питание: " + (r.PowerSchemeName == "" ? "?" : r.PowerSchemeName) + (r.OnBattery ? " · ОТ БАТАРЕИ" : ""),
                r.IsLaptop ? "НОУТБУК" : "ПК", r.OnBattery ? PoeTheme.Crit : PoeTheme.GoldSoft);
        }

        void RenderFindings()
        {
            logScan.Clear();
            var r = report;
            int crit = r.Findings.Count(f => f.Level == Severity.Critical), warn = r.Findings.Count(f => f.Level == Severity.Warning), ok = r.Findings.Count(f => f.Level == Severity.Ok);
            logScan.Append(
                crit + warn == 0
                    ? string.Format("Критично: 0  ·  Внимание: 0  ·  OK: {0}. Серьёзных проблем не найдено.\n", ok)
                    : string.Format("Критично: {0}  ·  Внимание: {1}  ·  OK: {2}. Красное и жёлтое стоит исправить в первую очередь.\n", crit, warn, ok),
                crit > 0 ? PoeTheme.Crit : warn > 0 ? PoeTheme.Warn : PoeTheme.Ok,
                PoeTheme.FontBodyBold);

            var order = r.Findings.GroupBy(f => f.Category).OrderByDescending(gr => gr.Max(f => (int)f.Level)).ToList();
            foreach (var grp in order)
            {
                logScan.Append("\n", PoeTheme.TextPrimary, PoeTheme.FontSmall);
                logScan.Append(grp.Key.ToUpperInvariant() + "\n", PoeTheme.Gold, PoeTheme.FontSection);
                foreach (var f in grp.OrderByDescending(x => (int)x.Level))
                {
                    Color c = f.Level == Severity.Critical ? PoeTheme.Crit : f.Level == Severity.Warning ? PoeTheme.Warn : f.Level == Severity.Ok ? PoeTheme.Ok : PoeTheme.TextSecondary;
                    string mark = f.Level == Severity.Critical ? "✕ [Критично]" : f.Level == Severity.Warning ? "▲ [Внимание]" : f.Level == Severity.Ok ? "✓ [OK]" : "• [Инфо]";
                    logScan.Append(mark + "  " + f.Text + "\n", c, PoeTheme.FontBody, 8, 16);
                }
            }
            logScan.ScrollToTop();
        }

        void OnProfileChanged()
        {
            suppressCalc = true;
            cbCleanScreen.Checked = rbEndgame.Checked || rbWeak.Checked ? true : userCleanScreen;
            suppressCalc = false;
            AutoCalc();
        }

        void AutoCalc() { if (!suppressCalc && report != null) Calc(); }

        void Calc()
        {
            if (report == null) return;
            opts.Profile = rbBal.Checked ? Profile.Balanced : rbEndgame.Checked ? Profile.Endgame : rbWeak.Checked ? Profile.WeakPc : Profile.MaxFps;
            opts.AntiThrottle = cbAnti.Checked;
            opts.CleanScreen = cbCleanScreen.Checked;
            opts.MuteSfxCpu = cbMuteSfx.Checked;
            plan = GameOptimizer.BuildPlan(report, opts);
            tweaks = SystemTweaks.Build(report, opts, plan);

            dgvChanges.SuspendLayout();
            dgvChanges.Rows.Clear();
            foreach (var c in plan.Changes)
            {
                int i = dgvChanges.Rows.Add(c.Enabled, c.Title, c.OldValue + " → " + c.NewValue, c.Impact, c.Key, c.Reason);
                var row = dgvChanges.Rows[i];
                row.Tag = c;
                if (c.IsUpgrade || c.Impact.Contains("↑"))
                {
                    row.Cells[3].Style.ForeColor = PoeTheme.Warn;
                    row.Cells[3].Style.SelectionForeColor = PoeTheme.Warn;
                }
                else if (c.Impact.Contains("↓↓↓"))
                {
                    row.Cells[3].Style.ForeColor = PoeTheme.Gold;
                    row.Cells[3].Style.SelectionForeColor = PoeTheme.Gold;
                }
            }
            if (plan.Changes.Count == 0)
            {
                int i = dgvChanges.Rows.Add(false, report.Game.ConfigExists ? "Конфиг уже оптимален" : "Конфиг не найден", "—", "—", "—",
                    report.Game.ConfigExists ? "Для выбранного профиля изменения не требуются." : "Запустите игру один раз, выйдите и нажмите «Сканировать заново».");
                dgvChanges.Rows[i].ReadOnly = true;
                dgvChanges.Rows[i].DefaultCellStyle.ForeColor = PoeTheme.TextMuted;
            }
            dgvChanges.ResumeLayout();
            dgvChanges.ClearSelection();

            dgvTweaks.SuspendLayout();
            dgvTweaks.Rows.Clear();
            foreach (var t in tweaks)
            {
                string st = !t.Available ? t.UnavailableReason : !t.Reversible ? "Без отката" : t.RequiresAdmin ? "Админ · готово" : "Готово";
                int i = dgvTweaks.Rows.Add(t.Available && t.Recommended, t.Title, st);
                var row = dgvTweaks.Rows[i];
                row.Tag = t;
                if (!t.Available)
                {
                    row.Cells[0].ReadOnly = true;
                    row.DefaultCellStyle.ForeColor = PoeTheme.TextMuted;
                    row.Cells[2].Style.ForeColor = PoeTheme.TextDisabled;
                    row.Cells[2].Style.SelectionForeColor = PoeTheme.TextMuted;
                }
                else
                {
                    Color sc = t.Reversible ? PoeTheme.Ok : PoeTheme.Warn;
                    row.Cells[2].Style.ForeColor = sc;
                    row.Cells[2].Style.SelectionForeColor = sc;
                }
            }
            dgvTweaks.ResumeLayout();
            if (dgvTweaks.Rows.Count > 0) { dgvTweaks.ClearSelection(); dgvTweaks.Rows[0].Selected = true; ShowTweakDesc(); }

            logSheet.Clear();
            if (plan.Notes.Count > 0)
            {
                foreach (var n in plan.Notes) logSheet.Append("•  " + n + "\n", PoeTheme.Info, PoeTheme.FontSmall, 0, 14);
                logSheet.Append("\n", PoeTheme.TextPrimary, PoeTheme.FontSmall);
            }
            foreach (var s in plan.Sheet)
            {
                Color c = s.WillChange ? PoeTheme.Ok : s.AlreadyOk ? PoeTheme.TextMuted : PoeTheme.Warn;
                string st = s.WillChange ? "→ изменит программа" : s.AlreadyOk ? "✓ уже оптимально" : "▲ вручную: " + s.Note;
                logSheet.Append(s.Title + ":  ", PoeTheme.TextPrimary, PoeTheme.FontSheetBold);
                logSheet.Append(s.Value, PoeTheme.Gold, PoeTheme.FontSheetBold);
                if (!string.IsNullOrEmpty(s.Impact)) logSheet.Append("   [" + s.Impact + "]", s.Impact.Contains("↑") ? PoeTheme.Warn : PoeTheme.GoldMuted, PoeTheme.FontBadge);
                logSheet.Append("\n", PoeTheme.TextPrimary, PoeTheme.FontSheet);
                logSheet.Append(st + "\n", c, PoeTheme.FontSmall, 12, 0);
                logSheet.Append(s.Reason + "\n\n", PoeTheme.TextMuted, PoeTheme.FontSmall, 12, 0);
            }
            logSheet.ScrollToTop();

            if (tMon != null && report != null) RenderTiles();
            UpdatePlanStatus();
        }

        void UpdatePlanStatus()
        {
            if (plan == null || tweaks == null) return;
            int nCfg = plan.Changes.Count(x => x.Enabled), nTw = tweaks.Count(t => t.Available && t.Recommended);
            nav.SetBadge(1, (nCfg + nTw).ToString());
            lblStatus.Text = string.Format("План ({0}): {1}, {2}  ·  Лимит FPS: {3}",
                GameOptimizer.ProfileRu(opts.Profile), Util.Plural(nCfg, "изменение конфига", "изменения конфига", "изменений конфига"), Util.Plural(nTw, "системный твик", "системных твика", "системных твиков"), plan.FpsCap);
        }

        void ShowTweakDesc()
        {
            if (dgvTweaks.SelectedRows.Count == 0) return;
            var t = dgvTweaks.SelectedRows[0].Tag as Tweak;
            if (t == null) return;
            logTweakDesc.Clear();
            logTweakDesc.Append(t.Title + "\n", PoeTheme.Gold, PoeTheme.FontSmallBold);
            logTweakDesc.Append(t.Description, PoeTheme.TextSecondary, PoeTheme.FontSmall);
            logTweakDesc.ScrollToTop();
        }

        async Task DoApply()
        {
            if (report == null || plan == null) return;
            if (screenshotDir != null) return;
            if (GameLocator.IsGameRunning()) { MessageBox.Show(this, "Закройте Path of Exile 2 перед применением настроек.", "Игра запущена", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            int nCfg = plan.Changes.Count(c => c.Enabled), nTw = tweaks.Count(t => t.Available && t.Recommended);
            if (nCfg + nTw == 0) { MessageBox.Show(this, "Нечего применять: всё уже оптимально или ничего не выбрано.", "POE2 Optimizer"); return; }
            if (MessageBox.Show(this, string.Format("Профиль: {0}\nБудет затронуто: {1} игры и {2} Windows.\n\nПеред изменениями создаётся бэкап с файлом RESTORE.cmd для полного отката.\n\nПродолжить?",
                GameOptimizer.ProfileRu(opts.Profile),
                Util.Plural(nCfg, "настройка", "настройки", "настроек"),
                Util.Plural(nTw, "настройка", "настройки", "настроек")),
                "Применить оптимизацию", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            Busy(true, "Применение…");
            var res = await Task.Run(() => Engine.Apply(report, plan, tweaks, opts));
            Busy(false, res.Ok ? "Оптимизация применена. Бэкап: " + res.BackupDir : "Применено с ошибками — смотрите отчёт.");
            string msg = (res.Ok ? "Готово!\n\n" : "Выполнено частично.\n\n") +
                         string.Join("\n", res.Done.Take(25).Select(d => "✓ " + d)) +
                         (res.Errors.Count > 0 ? "\n\nОшибки:\n" + string.Join("\n", res.Errors.Select(e => "✕ " + e)) : "") +
                         "\n\nОткат: " + (res.BackupDir ?? "-") + "\\RESTORE.cmd\n\nОткрыть отчёт?";
            if (MessageBox.Show(this, msg, "POE2 Optimizer", MessageBoxButtons.YesNo, res.Ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning) == DialogResult.Yes && res.ReportPath != null)
                try { Process.Start("notepad.exe", "\"" + res.ReportPath + "\""); } catch { }
            await DoScan();
        }

        void SetVerdict(string text, Color c)
        {
            logVerdict.SetPlainText(text, c, PoeTheme.FontBody);
        }

        async Task DoThrottle()
        {
            if (report == null || monitoring) return;
            if (MessageBox.Show(this, "60 секунд процессор будет загружен на 100%. Закройте игру и тяжёлые программы. Начать?", "Тест троттлинга", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            testing = true; bool cancel = false;
            Busy(true, "Тест троттлинга CPU…");
            btnThrottle.Enabled = false;
            logMon.Clear();
            logMon.Append("ТЕСТ ТРОТТЛИНГА CPU\n", PoeTheme.Gold, PoeTheme.FontSection);
            FormClosingEventHandler h = (s, e) => cancel = true;
            FormClosing += h;
            await Task.Run(() => ThrottleTest.Run(report, 60, smp => { try { BeginInvoke(new Action(() => { logMon.Append(smp.Line() + "\n", PoeTheme.TextPrimary, PoeTheme.FontMonoSmall); logMon.ScrollToBottom(); })); } catch { } }, () => cancel));
            FormClosing -= h;
            testing = false;
            Color vc = report.CpuThrottleDetected ? PoeTheme.Crit : PoeTheme.Ok;
            SetVerdict(report.ThrottleSummary, vc);
            logMon.Append("\n" + report.ThrottleSummary + "\n", vc, PoeTheme.FontMonoSmall);
            logMon.ScrollToBottom();
            if (report.CpuThrottleDetected) cbAnti.Checked = true;
            Busy(false, "Тест завершён.");
            btnThrottle.Enabled = true;
        }

        void ToggleMonitor()
        {
            if (report == null || testing) return;
            if (!monitoring)
            {
                monitoring = true;
                btnSaveBase.Enabled = false;
                monSamples.Clear();
                logMon.Clear();
                logMon.Append("МОНИТОРИНГ ИГРЫ — запустите PoE 2 и играйте. Замер каждые 2 с.\n", PoeTheme.Gold, PoeTheme.FontSection);
                btnMonitor.Text = "Стоп и анализ";
                btnMonitor.ButtonStyle = PoeButtonStyle.Danger;
                Busy(false, "Мониторинг идёт…");
                Task.Run(() =>
                {
                    var sw = Stopwatch.StartNew();
                    while (monitoring)
                    {
                        var smp = Sensors.Read(report, sw.Elapsed.TotalSeconds, true);
                        lock (monSamples) monSamples.Add(smp);
                        try { BeginInvoke(new Action(() => { logMon.Append(smp.Line() + "\n", smp.GameRunning ? PoeTheme.TextPrimary : PoeTheme.TextMuted, PoeTheme.FontMonoSmall); logMon.ScrollToBottom(); })); } catch { }
                        for (int i = 0; i < 20 && monitoring; i++) System.Threading.Thread.Sleep(100);
                    }
                });
            }
            else
            {
                monitoring = false;
                btnMonitor.Text = "Старт мониторинга игры";
                btnMonitor.ButtonStyle = PoeButtonStyle.Standard;
                List<Sample> copy; lock (monSamples) copy = monSamples.ToList();
                string verdict = GameMonitor.Analyze(report, copy);
                logMon.Append("\n" + verdict + "\n", PoeTheme.Gold, PoeTheme.FontMonoSmall);

                var baseline = GameMonitor.LoadBaseline();
                string cmp = (baseline != null && report.LastSnapshot != null) ? GameMonitor.FormatComparison(baseline, report.LastSnapshot) : "";
                if (!string.IsNullOrEmpty(cmp)) logMon.Append("\n" + cmp, PoeTheme.Info, PoeTheme.FontMonoSmall);

                Color vc = report.LastBottleneck == Bottleneck.Balanced ? PoeTheme.Ok : report.LastBottleneck == Bottleneck.Unknown ? PoeTheme.Warn : PoeTheme.Crit;
                logVerdict.Clear();
                logVerdict.Append(verdict.Split(new[] { "ВЕРДИКТ:" }, StringSplitOptions.None).Last().Trim() + "\n", vc, PoeTheme.FontBody);
                if (!string.IsNullOrEmpty(cmp))
                {
                    logVerdict.Append("\n", PoeTheme.TextPrimary, PoeTheme.FontSmall);
                    logVerdict.Append(cmp, PoeTheme.Info, PoeTheme.FontMonoSmall);
                }
                btnSaveBase.Enabled = report.LastSnapshot != null;
                if (report.LastBottleneck == Bottleneck.Thermal) cbAnti.Checked = true;
                Busy(false, "Мониторинг завершён. Узкое место: " + GameOptimizer.BottleneckRu(report.LastBottleneck) + ".");
                logMon.ScrollToBottom();
            }
        }

        void RefreshBackups()
        {
            if (dgvBackups == null) return;
            dgvBackups.Rows.Clear();
            foreach (var d in BackupList.All())
            {
                string n = Path.GetFileName(d);
                bool orig = n.StartsWith("_ORIGINAL");
                string name = orig ? "★  Заводские настройки" : FormatStamp(n);
                string desc = Engine.SummarizeBackup(d, orig);
                int i = dgvBackups.Rows.Add(name, desc, d);
                dgvBackups.Rows[i].Tag = d;
                if (orig)
                {
                    dgvBackups.Rows[i].Cells[0].Style.ForeColor = PoeTheme.Gold;
                    dgvBackups.Rows[i].Cells[0].Style.SelectionForeColor = PoeTheme.Gold;
                }
            }
            if (dgvBackups.Rows.Count == 0)
            {
                int i = dgvBackups.Rows.Add("Бэкапов пока нет", "Создаются автоматически при применении оптимизации", BackupSession.BackupsRoot);
                dgvBackups.Rows[i].DefaultCellStyle.ForeColor = PoeTheme.TextMuted;
            }
            dgvBackups.ClearSelection();
            if (dgvBackups.Rows.Count > 0 && dgvBackups.Rows[0].Tag != null) dgvBackups.Rows[0].Selected = true;
        }

        static string FormatStamp(string n)
        {
            DateTime dt;
            if (DateTime.TryParseExact(n, "yyyy-MM-dd_HH-mm-ss", null, System.Globalization.DateTimeStyles.None, out dt))
                return dt.ToString("dd.MM.yyyy  HH:mm:ss");
            return n;
        }

        string SelectedBackup()
        {
            if (dgvBackups.SelectedRows.Count == 0) return null;
            return dgvBackups.SelectedRows[0].Tag as string;
        }

        void DoRestore()
        {
            var d = SelectedBackup();
            if (d == null) { MessageBox.Show(this, "Выберите точку восстановления в списке.", "Откат"); return; }
            if (GameLocator.IsGameRunning()) { MessageBox.Show(this, "Сначала закройте Path of Exile 2.", "Откат"); return; }
            if (MessageBox.Show(this, "Откатить изменения из бэкапа:\n" + d + "\n\nОткроется окно восстановления.", "Откат", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            string err;
            if (!Engine.RunRestore(d, out err)) MessageBox.Show(this, "Ошибка: " + err, "Откат", MessageBoxButtons.OK, MessageBoxIcon.Error);
            else lblStatus.Text = "Запущено восстановление. После завершения нажмите «Сканировать заново».";
        }

        void DoResetGame()
        {
            if (report == null) return;
            if (MessageBox.Show(this, "Сбросить настройки игры к заводским?\nТекущий конфиг будет сохранён в бэкап, игра создаст новый с настройками по умолчанию.", "Сброс", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try { string dir = Engine.ResetGameConfig(report); MessageBox.Show(this, "Готово. Бэкап старого конфига:\n" + dir, "Сброс"); RefreshBackups(); UpdateDriftBanner(); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Сброс", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void SaveReport()
        {
            if (report == null) return;
            using (var d = new SaveFileDialog { Filter = "Текст|*.txt", FileName = "POE2_Optimizer_отчёт_" + DateTime.Now.ToString("yyyy-MM-dd") + ".txt" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                File.WriteAllText(d.FileName, Report.Build(report, plan, tweaks, null), new System.Text.UTF8Encoding(true));
                lblStatus.Text = "Отчёт сохранён: " + d.FileName;
            }
        }

        // ============================== Скриншоты и аудит вёрстки ==============================
        [DllImport("user32.dll")]
        static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

        void Snap(string file)
        {
            Application.DoEvents();
            System.Threading.Thread.Sleep(140);
            Application.DoEvents();
            using (var bmp = new Bitmap(Width, Height))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    IntPtr hdc = g.GetHdc();
                    bool ok = false;
                    try { ok = PrintWindow(Handle, hdc, 2); } finally { g.ReleaseHdc(hdc); }
                    if (!ok) DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height));
                }
                bmp.Save(Path.Combine(screenshotDir, file), ImageFormat.Png);
            }
        }

        void AuditLayout(string tag, List<string> log)
        {
            log.Add("=== " + tag + " (" + Width + "x" + Height + ", client=" + ClientSize.Width + "x" + ClientSize.Height + ") ===");
            int issues = 0;
            Action<Control> walk = null;
            walk = parent =>
            {
                var visibleKids = new List<Control>();
                foreach (Control c in parent.Controls)
                {
                    if (!c.Visible) continue;
                    visibleKids.Add(c);
                    var cs = parent.ClientSize;
                    if (!(parent is ScrollableControl && ((ScrollableControl)parent).AutoScroll))
                    {
                        if (c.Left < 0 || c.Top < 0 || c.Right > cs.Width + 1 || c.Bottom > cs.Height + 1)
                        {
                            log.Add(string.Format("  [CLIP] {0} '{1}' rect={2} parent={3} client={4}",
                                c.GetType().Name, (c.Text ?? "").Replace("\n", " "), c.Bounds, parent.GetType().Name, cs));
                            issues++;
                        }
                    }
                    if (c is PoeButton || c is PoeRadioButton || c is PoeCheckBox || c is PoePillBadge)
                    {
                        var pref = c is PoePillBadge ? c.Size : c.GetPreferredSize(new Size(int.MaxValue, int.MaxValue));
                        if (c.Width + 1 < pref.Width || c.Height + 1 < pref.Height)
                        {
                            log.Add(string.Format("  [SHRINK] {0} '{1}' size={2} pref={3}", c.GetType().Name, c.Text, c.Size, pref));
                            issues++;
                        }
                    }
                    var dgv = c as DataGridView;
                    if (dgv != null)
                    {
                        int minSum = 0;
                        foreach (DataGridViewColumn col in dgv.Columns) if (col.Visible) minSum += col.MinimumWidth;
                        if (minSum > dgv.ClientSize.Width)
                        {
                            log.Add(string.Format("  [GRID-OVERFLOW] cols={0} minSum={1} width={2}", dgv.Columns.Count, minSum, dgv.ClientSize.Width));
                            issues++;
                        }
                    }
                    walk(c);
                }
                if (!(parent is TableLayoutPanel) && !(parent is SplitContainer))
                {
                    for (int i = 0; i < visibleKids.Count; i++)
                        for (int j = i + 1; j < visibleKids.Count; j++)
                        {
                            var a = visibleKids[i]; var b = visibleKids[j];
                            if (a.Bounds.IntersectsWith(b.Bounds))
                            {
                                log.Add(string.Format("  [OVERLAP] {0} {1} <-> {2} {3} inside {4}",
                                    a.GetType().Name, a.Bounds, b.GetType().Name, b.Bounds, parent.GetType().Name));
                                issues++;
                            }
                        }
                }
            };
            walk(this);
            log.Add("  Issues: " + issues);
        }

        void TakeScreenshots()
        {
            try
            {
                Directory.CreateDirectory(screenshotDir);
                var log = new List<string>();
                header.SetAdminState(false);
                header.LayoutChildren();
                for (int i = 0; i < 4; i++)
                {
                    nav.SelectedIndex = i;
                    Snap("tab" + (i + 1) + ".png");
                    AuditLayout("tab" + (i + 1), log);
                }
                rbWeak.Checked = true;
                nav.SelectedIndex = 1;
                optToolbar.ReflowHeight();
                ApplySplitterRatios();
                Snap("tab2_weak.png");
                AuditLayout("tab2_weak", log);
                log.Add("  weakChanges=" + plan.Changes.Count + ", optToolbar.Height=" + optToolbar.Height);

                Size = new Size(1000, 680);
                FinishResize();
                Snap("tab2_narrow.png");
                AuditLayout("tab2_narrow", log);
                log.Add("  narrow optToolbar.Height=" + optToolbar.Height);
                nav.SelectedIndex = 0;
                Snap("tab1_narrow.png");
                AuditLayout("tab1_narrow", log);
                nav.SelectedIndex = 2;
                Snap("tab3_narrow.png");
                AuditLayout("tab3_narrow", log);
                nav.SelectedIndex = 3;
                Snap("tab4_narrow.png");
                AuditLayout("tab4_narrow", log);
                File.WriteAllLines(Path.Combine(screenshotDir, "layout_audit.txt"), log);
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(Path.Combine(screenshotDir, "error.txt"), ex.ToString()); } catch { }
            }
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e) { monitoring = false; base.OnFormClosing(e); }
    }

    static class ControlExt
    {
        public static Panel WithDock(this Panel p, DockStyle d) { p.Dock = d; return p; }
    }
}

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
        AutoCacheSettings autoCache;
        Timer gameWatchTimer;
        bool wasGameRunning;
        bool startupAutoCacheDone;
        bool autoCacheBusy;

        readonly string overrideConfig;
        readonly string screenshotDir;

        PoeHeaderPanel header;
        PoeNavBar nav;
        PoeWatermarkPanel contentHost;
        readonly List<Panel> pages = new List<Panel>();
        Label lblStatus, lblSafe;
        PoeProgressBar progress;
        PoeButton btnScan, btnReport, btnLaunchGame, btnOpenCfg, btnClearShaders, btnAutoCache, btnGoOpt;
        PoeButton btnCalc, btnApply;
        PoeButton btnThrottle, btnMonitor, btnSaveBase, btnRecalc;
        PoeButton btnRestore, btnOpenDir, btnResetGame, btnRefresh, btnElevate;
        PoeBanner driftBanner, monBanner, bakBanner;
        Panel driftGap;
        PoeCard cardDiag, cardChanges, cardTweaks, cardSheet, cardVerdict, cardMon, cardBackups;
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
            autoCache = AutoCacheSettings.Load();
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
            InitGameWatcher();
            Loc.Changed += OnLanguageChanged;
            Shown += async (s, e) =>
            {
                header.LayoutChildren();
                await DoScan();
                if (screenshotDir != null) TakeScreenshots();
            };
        }

        void InitGameWatcher()
        {
            gameWatchTimer = new Timer { Interval = 5000 };
            gameWatchTimer.Tick += async (s, e) => await CheckGameExitTick();
            SyncGameWatcher();
        }

        void SyncGameWatcher()
        {
            if (gameWatchTimer == null) return;
            bool shouldWatch = screenshotDir == null && autoCache != null && autoCache.Enabled && autoCache.AfterGameExit;
            if (shouldWatch && !gameWatchTimer.Enabled)
            {
                wasGameRunning = GameLocator.IsGameRunning();
                gameWatchTimer.Start();
            }
            else if (!shouldWatch && gameWatchTimer.Enabled)
            {
                gameWatchTimer.Stop();
                wasGameRunning = false;
            }
        }

        async Task CheckGameExitTick()
        {
            if (autoCacheBusy || report == null || testing) return;
            bool running = GameLocator.IsGameRunning();
            if (wasGameRunning && !running)
            {
                wasGameRunning = false;
                await Task.Delay(3000);
                if (!IsDisposed && !GameLocator.IsGameRunning())
                    await RunAutoCacheIfNeeded(AutoCacheTrigger.AfterGameExit);
            }
            else
            {
                wasGameRunning = running;
            }
        }

        async Task<AutoCacheResult> RunAutoCacheIfNeeded(AutoCacheTrigger trigger)
        {
            var empty = new AutoCacheResult();
            if (screenshotDir != null || report == null || autoCache == null || !autoCache.Enabled || autoCacheBusy)
                return empty;
            autoCacheBusy = true;
            try
            {
                var res = await Task.Run(() => AutoCache.TryRun(report, autoCache, trigger));
                if (!IsDisposed && res.Ran)
                {
                    UpdateQuickButtons();
                    RenderTiles();
                    if (plan != null) Calc();
                    lblStatus.Text = Loc.F("ac.st_cleaned", res.ReasonText, Util.Bytes(res.FreedBytes));
                }
                else if (!IsDisposed)
                {
                    UpdateAutoCacheButton();
                }
                return res;
            }
            finally { autoCacheBusy = false; }
        }

        void OpenAutoCacheSettings()
        {
            using (var dlg = new AutoCacheDialog(autoCache, report))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    UpdateAutoCacheButton();
                    SyncGameWatcher();
                }
            }
        }

        void UpdateAutoCacheButton()
        {
            if (btnAutoCache == null) return;
            btnAutoCache.Text = AutoCache.ButtonLabel(autoCache);
            tip.SetToolTip(btnAutoCache, AutoCache.ButtonTooltip(autoCache));
        }

        void OnLanguageChanged(object sender, EventArgs e)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(ApplyLanguage)); } catch { } return; }
            ApplyLanguage();
        }

        void ApplyLanguage()
        {
            SuspendLayout();

            btnElevate.Text = Loc.T("btn.elevate");
            header.RefreshLocale(tip);
            nav.UpdateTabTitles(Loc.T("tab.sys"), Loc.T("tab.opt"), Loc.T("tab.mon"), Loc.T("tab.bak"));
            lblSafe.Text = Loc.T("st.safe");
            tip.SetToolTip(lblSafe, Loc.T("st.safe_tip"));

            // System page
            btnScan.Text = Loc.T("btn.scan");
            btnReport.Text = Loc.T("btn.report");
            btnOpenCfg.Text = Loc.T("btn.opencfg");
            tip.SetToolTip(btnClearShaders, Loc.T("btn.shaders_tip"));
            UpdateAutoCacheButton();
            btnLaunchGame.Text = Loc.T("btn.launch");
            btnGoOpt.Text = Loc.T("btn.go_opt");
            tCpu.HeaderText = Loc.T("tile.cpu");
            tGpu.HeaderText = Loc.T("tile.gpu");
            tRam.HeaderText = Loc.T("tile.ram");
            tMon.HeaderText = Loc.T("tile.mon");
            tGame.HeaderText = Loc.T("tile.game");
            tSys.HeaderText = Loc.T("tile.sys");
            cardDiag.Title = Loc.T("card.diag");
            if (report != null)
            {
                UpdateQuickButtons();
                report.Findings.Clear();
                Scanner.ScanBackground(report);
                Advisor.Analyze(report);
                RenderTiles();
                RenderFindings();
            }
            else
            {
                btnClearShaders.Text = Loc.T("btn.shaders");
            }

            // Optimize page
            rbMax.Text = Loc.T("prof.max");
            rbBal.Text = Loc.T("prof.bal");
            rbEndgame.Text = Loc.T("prof.end");
            rbWeak.Text = Loc.T("prof.weak");
            tip.SetToolTip(rbEndgame, Loc.T("prof.end_tip"));
            tip.SetToolTip(rbWeak, Loc.T("prof.weak_tip"));
            cbAnti.Text = Loc.T("cb.anti");
            cbCleanScreen.Text = Loc.T("cb.clean");
            cbMuteSfx.Text = Loc.T("cb.sfx");
            tip.SetToolTip(cbAnti, Loc.T("cb.anti_tip"));
            tip.SetToolTip(cbCleanScreen, Loc.T("cb.clean_tip"));
            tip.SetToolTip(cbMuteSfx, Loc.T("cb.sfx_tip"));
            btnCalc.Text = Loc.T("btn.calc");
            btnApply.Text = Loc.T("btn.apply");
            dgvChanges.Columns[1].HeaderText = Loc.T("col.setting");
            dgvChanges.Columns[2].HeaderText = Loc.T("col.change");
            dgvChanges.Columns[3].HeaderText = Loc.T("col.impact");
            dgvChanges.Columns[4].HeaderText = Loc.T("col.key");
            dgvChanges.Columns[5].HeaderText = Loc.T("col.why");
            cardChanges.Title = Loc.T("card.changes");
            dgvTweaks.Columns[1].HeaderText = Loc.T("col.opt");
            dgvTweaks.Columns[2].HeaderText = Loc.T("col.status");
            cardTweaks.Title = Loc.T("card.tweaks");
            cardSheet.Title = Loc.T("card.sheet");
            UpdateDriftBanner();
            if (report != null) Calc();
            optToolbar.ReflowHeight();

            // Monitor page
            btnThrottle.Text = Loc.T("btn.throttle");
            btnMonitor.Text = monitoring ? Loc.T("btn.mon_stop") : Loc.T("btn.mon_start");
            btnSaveBase.Text = Loc.T("btn.save_base");
            tip.SetToolTip(btnSaveBase, Loc.T("btn.save_base_tip"));
            btnRecalc.Text = Loc.T("btn.recalc");
            monBanner.BannerText = Loc.T("mon.banner");
            cardVerdict.Title = Loc.T("card.verdict");
            cardMon.Title = Loc.T("card.mon");
            if (report == null || (!report.ThrottleTested && !report.MonitorDone))
                RenderIdleVerdict();

            // Backups page
            btnRestore.Text = Loc.T("btn.restore");
            btnOpenDir.Text = Loc.T("btn.opendir");
            btnResetGame.Text = Loc.T("btn.reset");
            btnRefresh.Text = Loc.T("btn.refresh");
            bakBanner.BannerText = Loc.F("bak.banner", BackupSession.BackupsRoot);
            dgvBackups.Columns[0].HeaderText = Loc.T("col.bpoint");
            dgvBackups.Columns[1].HeaderText = Loc.T("col.bwhat");
            dgvBackups.Columns[2].HeaderText = Loc.T("col.bpath");
            cardBackups.Title = Loc.T("card.backups");
            if (pages.Count > 3 && pages[3].Visible) RefreshBackups();

            if (report == null) lblStatus.Text = Loc.T("st.ready");
            ResumeLayout(true);
            FinishResize();
        }

        void RenderIdleVerdict()
        {
            var existingBase = GameMonitor.LoadBaseline();
            logVerdict.SetPlainText(
                existingBase != null
                    ? Loc.F("mon.base_info",
                        existingBase.TakenAt.ToString("dd.MM.yyyy HH:mm"),
                        existingBase.GpuAvg,
                        existingBase.CpuMaxCoreAvg,
                        existingBase.VramMaxMB,
                        Loc.T("mon.mb"))
                    : Loc.T("mon.idle"),
                PoeTheme.TextMuted);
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

            btnElevate = Btn(Loc.T("btn.elevate"), PoeButtonStyle.Standard, Elevate);
            header = new PoeHeaderPanel(btnElevate, tip);

            nav = new PoeNavBar();
            nav.SetTabs(Loc.T("tab.sys"), Loc.T("tab.opt"), Loc.T("tab.mon"), Loc.T("tab.bak"));
            nav.SelectedIndexChanged += (s, e) => ShowPage(nav.SelectedIndex);

            // Status bar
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
                Text = Loc.T("st.ready"),
                Margin = new Padding(0)
            };
            progress = new PoeProgressBar { Anchor = AnchorStyles.Right, Margin = new Padding(10, 0, 12, 0) };
            lblSafe = new Label
            {
                AutoSize = true,
                Anchor = AnchorStyles.Right,
                ForeColor = PoeTheme.GoldMuted,
                Font = PoeTheme.FontBadge,
                Text = Loc.T("st.safe"),
                Margin = new Padding(10, 0, 0, 0)
            };
            tip.SetToolTip(lblSafe, Loc.T("st.safe_tip"));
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

        // ---------- I. System ----------
        Panel PageSystem()
        {
            var p = new PoeWatermarkPanel();
            var bar = ActionBar();
            btnScan = Btn(Loc.T("btn.scan"), PoeButtonStyle.Standard, async () => await DoScan());
            btnReport = Btn(Loc.T("btn.report"), PoeButtonStyle.Standard, SaveReport);
            btnOpenCfg = Btn(Loc.T("btn.opencfg"), PoeButtonStyle.Standard, OpenConfigFolder);
            btnClearShaders = Btn(Loc.T("btn.shaders"), PoeButtonStyle.Standard, ClearShadersNow);
            btnAutoCache = Btn(AutoCache.ButtonLabel(autoCache), PoeButtonStyle.Standard, OpenAutoCacheSettings);
            btnLaunchGame = Btn(Loc.T("btn.launch"), PoeButtonStyle.Standard, async () => await LaunchGame());
            btnGoOpt = Btn(Loc.T("btn.go_opt"), PoeButtonStyle.Primary, () => nav.SelectedIndex = 1);
            tip.SetToolTip(btnClearShaders, Loc.T("btn.shaders_tip"));
            tip.SetToolTip(btnAutoCache, AutoCache.ButtonTooltip(autoCache));
            bar.Controls.AddRange(new Control[] { btnScan, btnReport, btnOpenCfg, btnClearShaders, btnAutoCache, btnLaunchGame, btnGoOpt });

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

            tCpu = Tile(Loc.T("tile.cpu")); tGpu = Tile(Loc.T("tile.gpu")); tRam = Tile(Loc.T("tile.ram"));
            tMon = Tile(Loc.T("tile.mon")); tGame = Tile(Loc.T("tile.game")); tSys = Tile(Loc.T("tile.sys"));
            grid.Controls.Add(tCpu, 0, 0); grid.Controls.Add(tGpu, 1, 0); grid.Controls.Add(tRam, 2, 0);
            grid.Controls.Add(tMon, 0, 1); grid.Controls.Add(tGame, 1, 1); grid.Controls.Add(tSys, 2, 1);
            tRam.Margin = new Padding(0, 0, 0, 8);
            tSys.Margin = new Padding(0, 0, 0, 8);

            cardDiag = new PoeCard(Loc.T("card.diag"), flush: true) { Dock = DockStyle.Fill };
            logScan = new PoeLogView(PoeTheme.FontBody, 16, 12);
            Fill(cardDiag, logScan);

            p.Controls.Add(cardDiag);
            p.Controls.Add(Gap(4));
            p.Controls.Add(grid);
            p.Controls.Add(bar);
            return p;
        }

        PoeStatTile Tile(string h) { var t = new PoeStatTile(h, tip); t.Dock = DockStyle.Fill; return t; }

        // ---------- II. Optimize ----------
        Panel PageOptimize()
        {
            var p = new PoeWatermarkPanel();
            optToolbar = new PoeToolbarCard();
            rbMax = new PoeRadioButton(Loc.T("prof.max"), true);
            rbBal = new PoeRadioButton(Loc.T("prof.bal"), false);
            rbEndgame = new PoeRadioButton(Loc.T("prof.end"), false);
            rbWeak = new PoeRadioButton(Loc.T("prof.weak"), false);
            tip.SetToolTip(rbEndgame, Loc.T("prof.end_tip"));
            tip.SetToolTip(rbWeak, Loc.T("prof.weak_tip"));

            var sep = new Panel { Width = 1, Height = 20, BackColor = PoeTheme.BorderSubtle, Margin = new Padding(0, 6, 14, 4) };
            cbAnti = new PoeCheckBox(Loc.T("cb.anti"), false);
            cbCleanScreen = new PoeCheckBox(Loc.T("cb.clean"), false);
            cbMuteSfx = new PoeCheckBox(Loc.T("cb.sfx"), false) { Margin = new Padding(0, 0, 16, 4) };
            tip.SetToolTip(cbAnti, Loc.T("cb.anti_tip"));
            tip.SetToolTip(cbCleanScreen, Loc.T("cb.clean_tip"));
            tip.SetToolTip(cbMuteSfx, Loc.T("cb.sfx_tip"));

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

            btnCalc = Btn(Loc.T("btn.calc"), PoeButtonStyle.Standard, Calc);
            btnApply = Btn(Loc.T("btn.apply"), PoeButtonStyle.Primary, async () => await DoApply());
            optToolbar.Items.AddRange(new Control[] { rbMax, rbBal, rbEndgame, rbWeak, sep, cbAnti, cbCleanScreen, cbMuteSfx, btnCalc, btnApply });
            optToolbar.ReflowHeight();

            driftBanner = new PoeBanner("") { Visible = false, ForeColor = PoeTheme.Warn };
            driftGap = Gap(8);
            driftGap.Visible = false;

            // Top: config changes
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
            dgvChanges.Columns.Add(TextCol(Loc.T("col.setting"), 22, 130));
            var colChange = TextCol(Loc.T("col.change"), 17, 120);
            colChange.DefaultCellStyle.Font = PoeTheme.FontBodyBold;
            colChange.DefaultCellStyle.ForeColor = PoeTheme.Gold;
            colChange.DefaultCellStyle.SelectionForeColor = PoeTheme.Gold;
            dgvChanges.Columns.Add(colChange);
            var colImp = TextCol(Loc.T("col.impact"), 11, 84);
            colImp.DefaultCellStyle.Font = PoeTheme.FontSmallBold;
            colImp.DefaultCellStyle.ForeColor = PoeTheme.Ok;
            colImp.DefaultCellStyle.SelectionForeColor = PoeTheme.Ok;
            dgvChanges.Columns.Add(colImp);
            var colKey = TextCol(Loc.T("col.key"), 16, 120);
            colKey.DefaultCellStyle.Font = PoeTheme.FontMonoSmall;
            colKey.DefaultCellStyle.ForeColor = PoeTheme.TextMuted;
            colKey.DefaultCellStyle.SelectionForeColor = PoeTheme.TextSecondary;
            dgvChanges.Columns.Add(colKey);
            dgvChanges.Columns.Add(TextCol(Loc.T("col.why"), 34, 175));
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
            cardChanges = new PoeCard(Loc.T("card.changes"), flush: true);
            Fill(cardChanges, dgvChanges);

            // Bottom left: Windows tweaks + description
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
            dgvTweaks.Columns.Add(TextCol(Loc.T("col.opt"), 68, 148));
            var colSt = TextCol(Loc.T("col.status"), 32, 96);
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

            cardTweaks = new PoeCard(Loc.T("card.tweaks"), flush: true);
            Fill(cardTweaks, tweaksLayout);

            // Bottom right: settings sheet
            logSheet = new PoeLogView(PoeTheme.FontSheet, 14, 10);
            cardSheet = new PoeCard(Loc.T("card.sheet"), flush: true);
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
                int availH = splitOpt.Height - splitOpt.SplitterWidth;
                if (availH > 80)
                {
                    int minTop = Math.Min(160, availH / 3);
                    int minBot = Math.Min(200, availH / 3);
                    if (splitOpt.Panel1MinSize != minTop) splitOpt.Panel1MinSize = minTop;
                    if (splitOpt.Panel2MinSize != minBot) splitOpt.Panel2MinSize = minBot;
                    int targetH = (int)Math.Round(splitOpt.Height * ratioOpt);
                    splitOpt.SplitterDistance = Math.Max(minTop, Math.Min(availH - minBot, targetH));
                    splitOpt.PerformLayout();
                }

                int availW = splitLower.Width - splitLower.SplitterWidth;
                if (availW > 120)
                {
                    int minLeft = Math.Min(320, availW / 3);
                    int minRight = Math.Min(280, availW / 3);
                    if (splitLower.Panel1MinSize != minLeft) splitLower.Panel1MinSize = minLeft;
                    if (splitLower.Panel2MinSize != minRight) splitLower.Panel2MinSize = minRight;
                    int targetW = (int)Math.Round(splitLower.Width * ratioLower);
                    splitLower.SplitterDistance = Math.Max(minLeft, Math.Min(availW - minRight, targetW));
                    splitLower.PerformLayout();
                }
                splitInit = true;
            }
            catch { }
            finally { adjustingSplitters = false; }
        }

        // ---------- III. Monitor ----------
        Panel PageMonitor()
        {
            var p = new PoeWatermarkPanel();
            var bar = ActionBar();
            btnThrottle = Btn(Loc.T("btn.throttle"), PoeButtonStyle.Standard, async () => await DoThrottle());
            btnMonitor = Btn(Loc.T("btn.mon_start"), PoeButtonStyle.Standard, ToggleMonitor);
            btnSaveBase = Btn(Loc.T("btn.save_base"), PoeButtonStyle.Standard, SaveMonitorBaseline);
            btnSaveBase.Enabled = false;
            btnRecalc = Btn(Loc.T("btn.recalc"), PoeButtonStyle.Primary, () => { nav.SelectedIndex = 1; Calc(); });
            tip.SetToolTip(btnSaveBase, Loc.T("btn.save_base_tip"));
            bar.Controls.AddRange(new Control[] { btnThrottle, btnMonitor, btnSaveBase, btnRecalc });

            monBanner = new PoeBanner(Loc.T("mon.banner"));

            cardVerdict = new PoeCard(Loc.T("card.verdict"), flush: true)
            {
                Dock = DockStyle.Bottom,
                Height = Math.Max(142, PoeTheme.FontBody.Height * 5 + 58)
            };
            logVerdict = new PoeLogView(PoeTheme.FontBody, 14, 10);
            RenderIdleVerdict();
            Fill(cardVerdict, logVerdict);

            cardMon = new PoeCard(Loc.T("card.mon"), flush: true) { Dock = DockStyle.Fill };
            logMon = new PoeLogView(PoeTheme.FontMonoSmall, 14, 10) { MaxParagraphs = 2000 };
            Fill(cardMon, logMon);

            p.Controls.Add(cardMon);
            p.Controls.Add(Gap(10).WithDock(DockStyle.Bottom));
            p.Controls.Add(cardVerdict);
            p.Controls.Add(Gap(10));
            p.Controls.Add(monBanner);
            p.Controls.Add(bar);
            return p;
        }

        // ---------- IV. Backups ----------
        Panel PageBackups()
        {
            var p = new PoeWatermarkPanel();
            var bar = ActionBar();
            btnRestore = Btn(Loc.T("btn.restore"), PoeButtonStyle.Primary, DoRestore);
            btnOpenDir = Btn(Loc.T("btn.opendir"), PoeButtonStyle.Standard, () => { var d = SelectedBackup(); if (d != null) Process.Start("explorer.exe", "\"" + d + "\""); });
            btnResetGame = Btn(Loc.T("btn.reset"), PoeButtonStyle.Danger, DoResetGame);
            btnRefresh = Btn(Loc.T("btn.refresh"), PoeButtonStyle.Standard, RefreshBackups);
            bar.Controls.AddRange(new Control[] { btnRestore, btnOpenDir, btnResetGame, btnRefresh });

            bakBanner = new PoeBanner(Loc.F("bak.banner", BackupSession.BackupsRoot));

            dgvBackups = new PoeDataGridView();
            PoeTheme.StyleGrid(dgvBackups);
            dgvBackups.ReadOnly = true;
            dgvBackups.Columns.Add(TextCol(Loc.T("col.bpoint"), 26, 165));
            dgvBackups.Columns.Add(TextCol(Loc.T("col.bwhat"), 32, 195));
            var colDir = TextCol(Loc.T("col.bpath"), 42, 240);
            colDir.DefaultCellStyle.Font = PoeTheme.FontMonoSmall;
            colDir.DefaultCellStyle.ForeColor = PoeTheme.TextMuted;
            colDir.DefaultCellStyle.SelectionForeColor = PoeTheme.TextSecondary;
            dgvBackups.Columns.Add(colDir);
            cardBackups = new PoeCard(Loc.T("card.backups"), flush: true) { Dock = DockStyle.Fill };
            Fill(cardBackups, dgvBackups);

            p.Controls.Add(cardBackups);
            p.Controls.Add(Gap(10));
            p.Controls.Add(bakBanner);
            p.Controls.Add(bar);
            return p;
        }

        // ============================== Quick actions ==============================
        void OpenConfigFolder()
        {
            try
            {
                string dir = report != null && !string.IsNullOrEmpty(report.Game.ConfigPath)
                    ? Path.GetDirectoryName(report.Game.ConfigPath)
                    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"My Games\Path of Exile 2");
                if (Directory.Exists(dir)) Process.Start("explorer.exe", "\"" + dir + "\"");
                else MessageBox.Show(this, Loc.F("dlg.folder_404", dir), "POE2 Optimizer", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "POE2 Optimizer", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void ClearShadersNow()
        {
            if (report == null) return;
            if (GameLocator.IsGameRunning()) { MessageBox.Show(this, Loc.T("dlg.close_game"), Loc.T("dlg.running_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (report.Game.ShaderCacheDirs.Count == 0 || report.Game.ShaderCacheBytes == 0) { MessageBox.Show(this, Loc.T("dlg.shd_none"), Loc.T("dlg.shd_title")); return; }
            string sizeStr = Util.Bytes(report.Game.ShaderCacheBytes);
            if (MessageBox.Show(this, Loc.F("dlg.shd_confirm", sizeStr), Loc.T("dlg.shd_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            long freed; List<string> errs;
            int cnt = Engine.ClearShaderCache(report, out freed, out errs);
            UpdateQuickButtons();
            RenderTiles();
            Calc();
            lblStatus.Text = Loc.F("st.shd_done", Util.Bytes(freed));
            if (errs.Count > 0)
                MessageBox.Show(this, Loc.F("dlg.shd_warn", Loc.Plural(cnt, "pl.folder"), Util.Bytes(freed), string.Join("\n", errs)), Loc.T("dlg.shd_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        async Task LaunchGame()
        {
            if (report == null || report.Game.InstallDir == null)
            {
                MessageBox.Show(this, Loc.T("dlg.launch_404"), Loc.T("dlg.launch_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            AutoCacheResult acRes = await RunAutoCacheIfNeeded(AutoCacheTrigger.BeforeGameLaunch);
            try
            {
                if (report.Game.Source.StartsWith("Steam", StringComparison.OrdinalIgnoreCase))
                    Process.Start(new ProcessStartInfo("steam://rungameid/" + GameLocator.SteamAppId) { UseShellExecute = true });
                else if (report.Game.Exes.Count > 0)
                    Process.Start(new ProcessStartInfo(report.Game.Exes[0]) { WorkingDirectory = report.Game.InstallDir, UseShellExecute = true });
                lblStatus.Text = acRes.Ran
                    ? Loc.F("ac.st_cleaned", acRes.ReasonText, Util.Bytes(acRes.FreedBytes)) + "  " + Loc.T("st.launching")
                    : Loc.T("st.launching");
            }
            catch (Exception ex) { MessageBox.Show(this, Loc.F("dlg.launch_err", ex.Message), Loc.T("dlg.launch_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void UpdateQuickButtons()
        {
            if (report == null) return;
            btnClearShaders.Text = report.Game.ShaderCacheBytes > 0
                ? Loc.F("btn.shaders_n", Util.Bytes(report.Game.ShaderCacheBytes))
                : Loc.T("btn.shaders_done");
            btnClearShaders.Enabled = report.Game.ShaderCacheDirs.Count > 0 && report.Game.ShaderCacheBytes > 0;
            btnLaunchGame.Enabled = report.Game.InstallDir != null;
            UpdateAutoCacheButton();
        }

        void SaveMonitorBaseline()
        {
            if (report == null || report.LastSnapshot == null) return;
            GameMonitor.SaveBaseline(report.LastSnapshot);
            lblStatus.Text = Loc.T("st.base_saved");
        }

        // ============================== Logic ==============================
        void Busy(bool on, string text)
        {
            progress.Visible = on;
            lblStatus.Text = text;
            foreach (var b in new[] { btnScan, btnCalc, btnApply, btnThrottle, btnRestore, btnResetGame, btnGoOpt, btnClearShaders, btnAutoCache })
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
            Busy(true, Loc.T("st.scanning"));
            logScan.Clear();
            var sr = await Task.Run(() => Scanner.Scan(t => { try { BeginInvoke(new Action(() => lblStatus.Text = Loc.F("st.scanning_step", t))); } catch { } }));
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
            AutoCacheResult acRes = null;
            if (!startupAutoCacheDone)
            {
                startupAutoCacheDone = true;
                acRes = await RunAutoCacheIfNeeded(AutoCacheTrigger.AppStart);
                if (acRes.Ran)
                {
                    report.Findings.Clear();
                    Advisor.Analyze(report);
                }
            }
            suppressCalc = true;
            cbAnti.Checked = report.IsLaptop || report.CpuThrottleDetected;
            suppressCalc = false;
            RenderFindings();
            UpdateDriftBanner();
            Calc();
            string doneMsg = (acRes != null && acRes.Ran)
                ? Loc.F("ac.st_cleaned", acRes.ReasonText, Util.Bytes(acRes.FreedBytes))
                : Loc.T("st.scan_done");
            Busy(false, doneMsg);
            SyncGameWatcher();
        }

        void UpdateDriftBanner()
        {
            var drift = report != null && report.Game.ConfigExists ? Engine.CheckPatchDrift(report.Game.ConfigPath) : null;
            if (drift != null)
            {
                driftBanner.BannerText = Loc.F("drift.banner",
                    drift.ProfileName,
                    drift.AppliedAt.ToString("dd.MM.yyyy"),
                    Loc.Plural(drift.ChangedCount, "pl.param"),
                    string.Join(", ", drift.Keys.Take(5)) + (drift.Keys.Count > 5 ? "…" : ""));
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
                Loc.Plural(r.CpuCores, "pl.core"),
                Loc.Plural(r.CpuThreads, "pl.thread"),
                r.CpuX3D ? " · 3D V-Cache" : ""), Loc.F("tile.tier", r.CpuTier), tierC);

            Color gC = g.Tier >= 4 ? PoeTheme.Ok : g.Tier >= 3 ? PoeTheme.BorderGold : PoeTheme.Warn;
            string drv = g.DriverDate.HasValue ? Loc.F("tile.driver", g.DriverDate.Value.ToString("dd.MM.yyyy"))
                       : (g.DriverVersion != "" ? Loc.F("tile.driver", g.DriverVersion) : "");
            tGpu.SetData(g.Name, (g.VramMB > 0 ? Util.Bytes(g.VramMB * 1048576L) + " VRAM" : "VRAM ?") + (drv != "" ? " · " + drv : ""), Loc.F("tile.tier", g.Tier), gC);

            string xb; Color xc;
            switch (r.XmpStatus)
            {
                case "on": xb = Loc.T("tile.xmp_on"); xc = PoeTheme.Ok; break;
                case "off": xb = Loc.T("tile.xmp_off"); xc = PoeTheme.Crit; break;
                case "likely_off": xb = Loc.T("tile.xmp_q"); xc = PoeTheme.Warn; break;
                case "n/a": xb = Loc.T("tile.xmp_na"); xc = PoeTheme.GoldSoft; break;
                default: xb = Loc.T("tile.xmp_q"); xc = PoeTheme.GoldSoft; break;
            }
            if (r.RamTotalMB > 0 && r.RamTotalMB < 15000) xc = PoeTheme.Crit;
            string ramSub = r.Ram.Count > 0
                ? string.Format("{0} MT/s · {1}", r.RamConfigured, Loc.Plural(r.Ram.Count, "pl.stick"))
                : Loc.T("tile.ram_sub_none");
            tRam.SetData(Util.Bytes(r.RamTotalMB * 1048576L) + (r.RamType != "?" ? " " + r.RamType : ""), ramSub, xb, xc);

            var d = r.Display;
            bool notMax = d.MaxRefreshAtRes > d.Refresh + 5;
            string hzCur = Loc.F("tile.hz", d.Refresh);
            tMon.SetData(string.Format("{0}×{1} @ {2}", d.Width, d.Height, hzCur),
                notMax ? Loc.F("tile.hz_up", d.MaxRefreshAtRes) : Loc.F("tile.fps_cap", plan != null ? plan.FpsCap : (d.Refresh >= 100 ? d.Refresh - 3 : d.Refresh)),
                notMax ? Loc.T("tile.not_max") : hzCur.ToUpperInvariant(), notMax ? PoeTheme.Warn : PoeTheme.Ok);

            var gm = r.Game;
            string gb = gm.InstallDir == null ? Loc.T("tile.not_found") : gm.Source.StartsWith("Steam") ? "STEAM" : "GGG";
            Color gcol = gm.InstallDir == null ? PoeTheme.Warn : gm.ConfigExists ? PoeTheme.Ok : PoeTheme.Warn;
            string drvLabel = gm.DriveType == "unknown" ? Loc.T("tile.drive_q")
                            : gm.DriveType == "USB" ? Loc.T("drv.usb")
                            : gm.DriveType;
            string gSub = drvLabel + (gm.ShaderCacheBytes > 0 ? " · " + Loc.F("tile.cache", Util.Bytes(gm.ShaderCacheBytes)) : "");
            tGame.SetData(gm.ConfigExists ? Loc.T("tile.cfg_ok") : Loc.T("tile.cfg_no"), gSub, gb, gcol);

            tSys.SetData(r.OsName == "" ? "Windows" : r.OsName,
                Loc.F("tile.power", r.PowerSchemeName == "" ? "?" : r.PowerSchemeName) + (r.OnBattery ? Loc.T("tile.battery") : ""),
                r.IsLaptop ? Loc.T("tile.laptop") : Loc.T("tile.pc"), r.OnBattery ? PoeTheme.Crit : PoeTheme.GoldSoft);
        }

        void RenderFindings()
        {
            logScan.Clear();
            var r = report;
            int crit = r.Findings.Count(f => f.Level == Severity.Critical), warn = r.Findings.Count(f => f.Level == Severity.Warning), ok = r.Findings.Count(f => f.Level == Severity.Ok);
            logScan.Append(
                crit + warn == 0
                    ? Loc.F("find.ok", ok)
                    : Loc.F("find.warn", crit, warn, ok),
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
                    string mark = f.Level == Severity.Critical ? Loc.T("sev.crit") : f.Level == Severity.Warning ? Loc.T("sev.warn") : f.Level == Severity.Ok ? Loc.T("sev.ok") : Loc.T("sev.info");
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
                int i = dgvChanges.Rows.Add(false, report.Game.ConfigExists ? Loc.T("chg.opt") : Loc.T("chg.no_cfg"), "—", "—", "—",
                    report.Game.ConfigExists ? Loc.T("chg.opt_desc") : Loc.T("chg.no_cfg_desc"));
                dgvChanges.Rows[i].ReadOnly = true;
                dgvChanges.Rows[i].DefaultCellStyle.ForeColor = PoeTheme.TextMuted;
            }
            dgvChanges.ResumeLayout();
            dgvChanges.ClearSelection();

            dgvTweaks.SuspendLayout();
            dgvTweaks.Rows.Clear();
            foreach (var t in tweaks)
            {
                string st = !t.Available ? t.UnavailableReason : !t.Reversible ? Loc.T("tw.no_undo") : t.RequiresAdmin ? Loc.T("tw.admin_ready") : Loc.T("tw.ready");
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
                string st = s.WillChange ? Loc.T("sh.will") : s.AlreadyOk ? Loc.T("sh.ok") : Loc.F("sh.manual", s.Note);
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
            lblStatus.Text = Loc.F("st.plan",
                GameOptimizer.ProfileRu(opts.Profile),
                Loc.Plural(nCfg, "pl.cfg"),
                Loc.Plural(nTw, "pl.tw"),
                plan.FpsCap);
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
            if (GameLocator.IsGameRunning()) { MessageBox.Show(this, Loc.T("dlg.close_before_apply"), Loc.T("dlg.running_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            int nCfg = plan.Changes.Count(c => c.Enabled), nTw = tweaks.Count(t => t.Available && t.Recommended);
            if (nCfg + nTw == 0) { MessageBox.Show(this, Loc.T("dlg.nothing"), "POE2 Optimizer"); return; }
            if (MessageBox.Show(this, Loc.F("dlg.apply_confirm",
                GameOptimizer.ProfileRu(opts.Profile),
                Loc.Plural(nCfg, "pl.set"),
                Loc.Plural(nTw, "pl.set")),
                Loc.T("dlg.apply_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            Busy(true, Loc.T("st.applying"));
            var res = await Task.Run(() => Engine.Apply(report, plan, tweaks, opts));
            Busy(false, res.Ok ? Loc.F("st.apply_ok", res.BackupDir) : Loc.T("st.apply_err"));
            string msg = (res.Ok ? Loc.T("dlg.done") : Loc.T("dlg.partial")) +
                         string.Join("\n", res.Done.Take(25).Select(d => "✓ " + d)) +
                         (res.Errors.Count > 0 ? Loc.T("dlg.errors") + string.Join("\n", res.Errors.Select(e => "✕ " + e)) : "") +
                         Loc.F("dlg.rollback", res.BackupDir ?? "-");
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
            if (MessageBox.Show(this, Loc.T("dlg.thr_confirm"), Loc.T("dlg.thr_title"), MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            testing = true; bool cancel = false;
            Busy(true, Loc.T("st.thr_run"));
            btnThrottle.Enabled = false;
            logMon.Clear();
            logMon.Append(Loc.T("mon.thr_hdr"), PoeTheme.Gold, PoeTheme.FontSection);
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
            Busy(false, Loc.T("st.thr_done"));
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
                logMon.Append(Loc.T("mon.live_hdr"), PoeTheme.Gold, PoeTheme.FontSection);
                btnMonitor.Text = Loc.T("btn.mon_stop");
                btnMonitor.ButtonStyle = PoeButtonStyle.Danger;
                Busy(false, Loc.T("st.mon_run"));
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
                btnMonitor.Text = Loc.T("btn.mon_start");
                btnMonitor.ButtonStyle = PoeButtonStyle.Standard;
                List<Sample> copy; lock (monSamples) copy = monSamples.ToList();
                string verdict = GameMonitor.Analyze(report, copy);
                logMon.Append("\n" + verdict + "\n", PoeTheme.Gold, PoeTheme.FontMonoSmall);

                var baseline = GameMonitor.LoadBaseline();
                string cmp = (baseline != null && report.LastSnapshot != null) ? GameMonitor.FormatComparison(baseline, report.LastSnapshot) : "";
                if (!string.IsNullOrEmpty(cmp)) logMon.Append("\n" + cmp, PoeTheme.Info, PoeTheme.FontMonoSmall);

                Color vc = report.LastBottleneck == Bottleneck.Balanced ? PoeTheme.Ok : report.LastBottleneck == Bottleneck.Unknown ? PoeTheme.Warn : PoeTheme.Crit;
                logVerdict.Clear();
                string mark = Loc.T("mon.verdict_mark");
                logVerdict.Append(verdict.Split(new[] { mark }, StringSplitOptions.None).Last().Trim() + "\n", vc, PoeTheme.FontBody);
                if (!string.IsNullOrEmpty(cmp))
                {
                    logVerdict.Append("\n", PoeTheme.TextPrimary, PoeTheme.FontSmall);
                    logVerdict.Append(cmp, PoeTheme.Info, PoeTheme.FontMonoSmall);
                }
                btnSaveBase.Enabled = report.LastSnapshot != null;
                if (report.LastBottleneck == Bottleneck.Thermal) cbAnti.Checked = true;
                Busy(false, Loc.F("st.mon_done", GameOptimizer.BottleneckRu(report.LastBottleneck)));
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
                string name = orig ? Loc.T("bak.orig") : FormatStamp(n);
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
                int i = dgvBackups.Rows.Add(Loc.T("bak.none"), Loc.T("bak.none_desc"), BackupSession.BackupsRoot);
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
            string ttl = Loc.T("dlg.rst_title");
            if (d == null) { MessageBox.Show(this, Loc.T("dlg.rst_pick"), ttl); return; }
            if (GameLocator.IsGameRunning()) { MessageBox.Show(this, Loc.T("dlg.close_game"), ttl); return; }
            if (MessageBox.Show(this, Loc.F("dlg.rst_confirm", d), ttl, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            string err;
            if (!Engine.RunRestore(d, out err)) MessageBox.Show(this, Loc.F("err.prefix", err), ttl, MessageBoxButtons.OK, MessageBoxIcon.Error);
            else lblStatus.Text = Loc.T("st.rst_run");
        }

        void DoResetGame()
        {
            if (report == null) return;
            string ttl = Loc.T("dlg.reset_title");
            if (MessageBox.Show(this, Loc.T("dlg.reset_confirm"), ttl, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try { string dir = Engine.ResetGameConfig(report); MessageBox.Show(this, Loc.F("dlg.reset_done", dir), ttl); RefreshBackups(); UpdateDriftBanner(); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, ttl, MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void SaveReport()
        {
            if (report == null) return;
            using (var d = new SaveFileDialog { Filter = Loc.T("dlg.rep_filter"), FileName = Loc.F("dlg.rep_file", DateTime.Now.ToString("yyyy-MM-dd")) })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                File.WriteAllText(d.FileName, Report.Build(report, plan, tweaks, null), new System.Text.UTF8Encoding(true));
                lblStatus.Text = Loc.F("st.rep_saved", d.FileName);
            }
        }

        // ============================== Screenshots & layout audit ==============================
        [DllImport("user32.dll")]
        static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);

        void SnapControl(Control ctl, string file)
        {
            Application.DoEvents();
            System.Threading.Thread.Sleep(140);
            Application.DoEvents();
            using (var bmp = new Bitmap(ctl.Width, ctl.Height))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    IntPtr hdc = g.GetHdc();
                    bool ok = false;
                    try { ok = PrintWindow(ctl.Handle, hdc, 2); } finally { g.ReleaseHdc(hdc); }
                    if (!ok) ctl.DrawToBitmap(bmp, new Rectangle(0, 0, ctl.Width, ctl.Height));
                }
                bmp.Save(Path.Combine(screenshotDir, file), ImageFormat.Png);
            }
        }

        void Snap(string file) { SnapControl(this, file); }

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
                    if (c is PoeButton || c is PoeRadioButton || c is PoeCheckBox || c is PoePillBadge || c is PoeLangButton)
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
                using (var dlg = new AutoCacheDialog(autoCache, report))
                {
                    dlg.StartPosition = FormStartPosition.CenterScreen;
                    dlg.Show(this);
                    SnapControl(dlg, "autocache_dlg.png");
                    dlg.Close();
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

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            monitoring = false;
            Loc.Changed -= OnLanguageChanged;
            if (gameWatchTimer != null) { gameWatchTimer.Stop(); gameWatchTimer.Dispose(); }
            base.OnFormClosing(e);
        }
    }

    static class ControlExt
    {
        public static Panel WithDock(this Panel p, DockStyle d) { p.Dock = d; return p; }
    }
}

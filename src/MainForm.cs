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
        AffinitySettings affinity;
        NotifyIcon trayIcon;
        ToolStripMenuItem trayOpenItem, trayExitItem;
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
        TableLayoutPanel statusBarPanel, diagBarPanel, sheetBarPanel, tweaksLayoutPanel;
        Panel statusLinePanel, diagLinePanel, sheetLinePanel, optSepPanel, tweakDescLinePanel, optAdvBarPanel, optAdvLinePanel, monLogBarPanel;
        Label lblStatus, lblSafe, lblDiagSummary, lblSheetSummary;
        PoeCheckBox cbDiagAll, cbSheetAll, cbOptAdvanced, cbMonLog;
        PoeProgressBar progress;
        PoeButton btnScan, btnLaunchGame, btnClearShaders, btnAutoCache, btnGoOpt;
        PoeToolsButton btnTools;
        ToolStripMenuItem miSysScan, miDrivers, miAffinity, miLogs, miShareCard, miReport, miOpenCfg;
        PoeButton btnApply, btnReapplyDrift, btnSysScan;
        PoeButton btnThrottle, btnMonitor, btnSaveBase, btnPing, btnCrashes, btnRecalc;
        PoeButton btnRestore, btnOpenDir, btnResetGame, btnRefresh, btnFilters, btnElevate;
        PoeBanner optBanner, driftBanner, monBanner, bakBanner;
        TableLayoutPanel driftRow;
        Panel driftGap;
        Profile lastDriftProfile = Profile.MaxFps;
        PoeScoreCard scoreCard;
        PoeLoadChart loadChart;
        PoeCard cardDiag, cardChanges, cardTweaks, cardSheet, cardVerdict, cardChart, cardMon, cardBackups;
        PoeLogView logScan, logSheet, logMon, logVerdict, logTweakDesc;
        PoeDataGridView dgvChanges, dgvTweaks, dgvBackups;
        PoeProfileButton btnProfile;
        PoeCheckBox cbAnti, cbMuteSfx, cbCleanScreen;
        PoeToolbarCard optToolbar;
        PoeStatTile tCpu, tGpu, tRam, tMon, tGame, tSys;
        PoeSplitContainer splitOpt, splitLower, splitMon;
        double ratioOpt = 0.50;
        double ratioLower = 0.50;
        double ratioMon = 0.68;
        bool adjustingSplitters;
        readonly ToolTip tip = new ToolTip { AutoPopDelay = 15000, InitialDelay = 250 };

        volatile bool monitoring, testing, throttleCancel;
        bool suppressCalc, splitInit, userCleanScreen, userMuteSfx;
        static bool IsForceClean(Profile pr) { return pr == Profile.UltraPerf || pr == Profile.Endgame || pr == Profile.WeakPc; }
        static bool IsForceMuteSfx(Profile pr) { return pr == Profile.UltraPerf || pr == Profile.WeakPc; }
        readonly List<Sample> monSamples = new List<Sample>();

        public MainForm() : this(null, null) { }

        public MainForm(string overrideConfigPath, string screenshotFolder)
        {
            overrideConfig = overrideConfigPath;
            screenshotDir = screenshotFolder;
            autoCache = AutoCacheSettings.Load();
            affinity = AffinitySettings.Load();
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
            InitTrayIcon();
            InitGameWatcher();
            Loc.Changed += OnLanguageChanged;
            PoeTheme.Changed += OnThemeChanged;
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

        void InitTrayIcon()
        {
            if (screenshotDir != null) return;
            var menu = new ContextMenuStrip();
            trayOpenItem = new ToolStripMenuItem(Loc.T("af.tray_open"), null, (s, e) => RestoreFromTray());
            trayExitItem = new ToolStripMenuItem(Loc.T("af.tray_exit"), null, (s, e) => { if (trayIcon != null) trayIcon.Visible = false; Close(); });
            menu.Items.Add(trayOpenItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(trayExitItem);
            trayIcon = new NotifyIcon
            {
                Icon = Icon ?? SystemIcons.Application,
                Text = Loc.T("af.tray_tip"),
                ContextMenuStrip = menu,
                Visible = false
            };
            trayIcon.DoubleClick += (s, e) => RestoreFromTray();
        }

        void RestoreFromTray()
        {
            if (IsDisposed) return;
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
            if (trayIcon != null) trayIcon.Visible = false;
        }

        void SyncGameWatcher()
        {
            if (gameWatchTimer == null) return;
            bool watchCache = autoCache != null && autoCache.Enabled && autoCache.AfterGameExit;
            bool watchAffinity = affinity != null && affinity.Enabled && affinity.BackgroundWatch;
            bool shouldWatch = screenshotDir == null && (watchCache || watchAffinity);
            gameWatchTimer.Interval = watchAffinity ? 3000 : 5000;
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
            if (!watchAffinity && trayIcon != null && trayIcon.Visible) RestoreFromTray();
        }

        async Task CheckGameExitTick()
        {
            bool running = GameLocator.IsGameRunning();
            if (running && affinity != null && affinity.Enabled && affinity.BackgroundWatch)
            {
                var afRes = AffinityGuard.ApplyToRunning(affinity, false);
                if (afRes.AppliedCount > 0 && !IsDisposed)
                    lblStatus.Text = Loc.F("af.st_applied", afRes.MaskLabel);
            }
            if (autoCacheBusy || report == null || testing) { wasGameRunning = running; return; }
            if (wasGameRunning && !running && autoCache != null && autoCache.Enabled && autoCache.AfterGameExit)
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
                if (PoeTheme.ShowModal(this, dlg) == DialogResult.OK)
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

        void UpdateRecalcButton()
        {
            if (btnRecalc == null) return;
            bool hasData = report != null && (report.MonitorDone || report.ThrottleTested) && !monitoring && !testing;
            btnRecalc.Enabled = hasData;
            tip.SetToolTip(btnRecalc, Loc.T(hasData ? "btn.recalc_tip_ready" : "btn.recalc_tip_idle"));
        }

        void OnThemeChanged(object sender, EventArgs e)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke(new Action(ApplyTheme)); } catch { } return; }
            ApplyTheme();
        }

        void ApplyTheme()
        {
            SuspendLayout();
            PoeTheme.ApplyDarkTitleBar(Handle);
            PoeTheme.ApplyToTree(this);

            if (statusBarPanel != null) statusBarPanel.BackColor = PoeTheme.BgHeader;
            if (statusLinePanel != null) statusLinePanel.BackColor = PoeTheme.BorderSubtle;
            if (lblStatus != null) lblStatus.ForeColor = PoeTheme.TextMuted;
            if (lblSafe != null) lblSafe.ForeColor = PoeTheme.GoldMuted;
            if (diagBarPanel != null) diagBarPanel.BackColor = PoeTheme.BgSurfaceAlt;
            if (diagLinePanel != null) diagLinePanel.BackColor = PoeTheme.BorderSubtle;
            if (cbDiagAll != null) cbDiagAll.BackColor = PoeTheme.BgSurfaceAlt;
            if (sheetBarPanel != null) sheetBarPanel.BackColor = PoeTheme.BgSurfaceAlt;
            if (sheetLinePanel != null) sheetLinePanel.BackColor = PoeTheme.BorderSubtle;
            if (cbSheetAll != null) cbSheetAll.BackColor = PoeTheme.BgSurfaceAlt;
            if (optSepPanel != null) optSepPanel.BackColor = PoeTheme.BorderSubtle;
            if (optAdvBarPanel != null) optAdvBarPanel.BackColor = PoeTheme.BgSurfaceAlt;
            if (optAdvLinePanel != null) optAdvLinePanel.BackColor = PoeTheme.BorderSubtle;
            if (cbOptAdvanced != null) cbOptAdvanced.BackColor = PoeTheme.BgSurfaceAlt;
            if (monLogBarPanel != null) monLogBarPanel.BackColor = PoeTheme.BgCanvas;
            if (cbMonLog != null) cbMonLog.BackColor = PoeTheme.BgCanvas;
            if (tweaksLayoutPanel != null) tweaksLayoutPanel.BackColor = PoeTheme.BgInput;
            if (tweakDescLinePanel != null) tweakDescLinePanel.BackColor = PoeTheme.BorderSubtle;

            if (optBanner != null) optBanner.ForeColor = PoeTheme.TextSecondary;
            if (driftBanner != null) driftBanner.ForeColor = PoeTheme.Warn;
            if (monBanner != null) monBanner.ForeColor = PoeTheme.TextSecondary;
            if (bakBanner != null) bakBanner.ForeColor = PoeTheme.TextSecondary;

            if (dgvChanges != null && dgvChanges.Columns.Count >= 5)
            {
                dgvChanges.Columns[2].DefaultCellStyle.ForeColor = PoeTheme.Gold;
                dgvChanges.Columns[2].DefaultCellStyle.SelectionForeColor = PoeTheme.Gold;
                dgvChanges.Columns[3].DefaultCellStyle.ForeColor = PoeTheme.Ok;
                dgvChanges.Columns[3].DefaultCellStyle.SelectionForeColor = PoeTheme.Ok;
                dgvChanges.Columns[4].DefaultCellStyle.ForeColor = PoeTheme.TextMuted;
                dgvChanges.Columns[4].DefaultCellStyle.SelectionForeColor = PoeTheme.TextSecondary;
            }
            if (dgvBackups != null && dgvBackups.Columns.Count >= 3)
            {
                dgvBackups.Columns[2].DefaultCellStyle.ForeColor = PoeTheme.TextMuted;
                dgvBackups.Columns[2].DefaultCellStyle.SelectionForeColor = PoeTheme.TextSecondary;
            }

            header.SetAdminState(Util.IsAdmin());
            if (report != null)
            {
                RenderTiles();
                RenderFindings();
                if (scoreCard != null) scoreCard.Invalidate();
                Calc();
            }
            if (report == null || (!report.ThrottleTested && !report.MonitorDone))
                RenderIdleVerdict();

            ResumeLayout(true);
            Invalidate(true);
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
            tip.SetToolTip(btnClearShaders, Loc.T("btn.shaders_tip"));
            tip.SetToolTip(btnTools, Loc.T("btn.tools_tip"));
            if (miSysScan != null) { miSysScan.Text = Loc.T("btn.sys_scan"); miSysScan.ToolTipText = Loc.T("btn.sys_scan_tip"); }
            if (miReport != null) miReport.Text = Loc.T("btn.report");
            if (miOpenCfg != null) miOpenCfg.Text = Loc.T("btn.opencfg");
            if (miShareCard != null) { miShareCard.Text = Loc.T("btn.share_card"); miShareCard.ToolTipText = Loc.T("btn.share_card_tip"); }
            if (miLogs != null) miLogs.ToolTipText = Loc.T("btn.logs_tip");
            if (miDrivers != null) miDrivers.ToolTipText = Loc.T("btn.drivers_tip");
            if (cbDiagAll != null) tip.SetToolTip(cbDiagAll, Loc.T("diag.all_tip"));
            UpdateAutoCacheButton();
            UpdateAffinityButton();
            btnLaunchGame.Text = Loc.T("btn.launch");
            btnGoOpt.Text = Loc.T("btn.go_opt");
            if (trayOpenItem != null) trayOpenItem.Text = Loc.T("af.tray_open");
            if (trayExitItem != null) trayExitItem.Text = Loc.T("af.tray_exit");
            if (trayIcon != null) trayIcon.Text = Loc.T("af.tray_tip");
            tCpu.HeaderText = Loc.T("tile.cpu");
            tGpu.HeaderText = Loc.T("tile.gpu");
            tRam.HeaderText = Loc.T("tile.ram");
            tMon.HeaderText = Loc.T("tile.mon");
            tGame.HeaderText = Loc.T("tile.game");
            tSys.HeaderText = Loc.T("tile.sys");
            cardDiag.Title = Loc.T("card.diag");
            if (report != null)
            {
                report.Drivers = DriverChecker.Scan(report);
                report.ArchMatch = HardwareDb.Match(report);
                report.Score = HardwareScorer.Evaluate(report);
                if (scoreCard != null) scoreCard.SetScore(report.Score);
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
                btnTools.Text = Loc.T("btn.tools");
                if (miLogs != null) miLogs.Text = Loc.T("btn.logs");
                if (miDrivers != null) miDrivers.Text = Loc.T("btn.drivers");
                if (scoreCard != null) scoreCard.Invalidate();
            }

            // Optimize page
            btnProfile.RefreshLocale();
            tip.SetToolTip(btnProfile, Loc.T("prof.btn_tip"));
            btnReapplyDrift.Text = Loc.T("drift.reapply");
            cbAnti.Text = Loc.T("cb.anti");
            cbCleanScreen.Text = Loc.T("cb.clean");
            cbMuteSfx.Text = Loc.T("cb.sfx");
            tip.SetToolTip(cbAnti, Loc.T("cb.anti_tip"));
            tip.SetToolTip(cbCleanScreen, Loc.T("cb.clean_tip"));
            tip.SetToolTip(cbMuteSfx, Loc.T("cb.sfx_tip"));
            btnApply.Text = Loc.T("btn.apply");
            tip.SetToolTip(btnApply, Loc.T("btn.apply_tip"));
            if (optBanner != null) optBanner.BannerText = Loc.T("opt.hint");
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
            if (cbSheetAll != null) tip.SetToolTip(cbSheetAll, Loc.T("sheet.all_tip"));
            if (cbOptAdvanced != null) tip.SetToolTip(cbOptAdvanced, Loc.T("opt.adv_tip"));
            if (btnSysScan != null) { btnSysScan.Text = Loc.T("btn.sys_scan"); tip.SetToolTip(btnSysScan, Loc.T("btn.sys_scan_tip")); }
            UpdateDriftBanner();
            if (report != null) Calc();
            else
            {
                if (cbSheetAll != null) cbSheetAll.Text = Loc.F("sheet.all", 0);
                if (lblSheetSummary != null) lblSheetSummary.Text = Loc.T("sheet.none");
            }
            optToolbar.ReflowHeight();

            // Monitor page
            btnThrottle.Text = testing ? Loc.T("btn.thr_stop") : Loc.T("btn.throttle");
            btnMonitor.Text = monitoring ? Loc.T("btn.mon_stop") : Loc.T("btn.mon_start");
            btnSaveBase.Text = Loc.T("btn.save_base");
            tip.SetToolTip(btnSaveBase, Loc.T("btn.save_base_tip"));
            btnPing.Text = Loc.T("btn.ping");
            tip.SetToolTip(btnPing, Loc.T("btn.ping_tip"));
            btnCrashes.Text = Loc.T("btn.crashes");
            tip.SetToolTip(btnCrashes, Loc.T("btn.crashes_tip"));
            btnRecalc.Text = Loc.T("btn.recalc");
            UpdateRecalcButton();
            monBanner.BannerText = Loc.T("mon.banner");
            cardChart.Title = Loc.T("card.chart");
            if (loadChart != null) loadChart.Invalidate();
            cardVerdict.Title = Loc.T("card.verdict");
            cardMon.Title = Loc.T("card.mon");
            if (cbMonLog != null) { cbMonLog.Text = Loc.T("mon.show_log"); tip.SetToolTip(cbMonLog, Loc.T("mon.show_log_tip")); }
            if (report == null || (!report.ThrottleTested && !report.MonitorDone))
                RenderIdleVerdict();

            // Backups page
            btnRestore.Text = Loc.T("btn.restore");
            btnOpenDir.Text = Loc.T("btn.opendir");
            btnResetGame.Text = Loc.T("btn.reset");
            btnRefresh.Text = Loc.T("btn.refresh");
            btnFilters.Text = Loc.T("btn.filters");
            tip.SetToolTip(btnFilters, Loc.T("btn.filters_tip"));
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
            if (pages.Count > 2 && pages[2].Visible)
                ApplyMonitorSplitter();
            Invalidate(true);
        }

        FormWindowState lastWinState = FormWindowState.Normal;
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState != lastWinState)
            {
                lastWinState = WindowState;
                if (WindowState == FormWindowState.Minimized)
                {
                    if (screenshotDir == null && trayIcon != null && affinity != null && affinity.Enabled && affinity.BackgroundWatch && affinity.MinimizeToTray)
                    {
                        trayIcon.Visible = true;
                        Hide();
                    }
                    return;
                }
                FinishResize();
                return;
            }
            if (header != null) header.LayoutChildren();
            if (!PoeTheme.IsResizing && pages.Count > 1 && pages[1].Visible)
            {
                if (optToolbar != null) optToolbar.ReflowHeight();
                ApplySplitterRatios();
            }
            if (!PoeTheme.IsResizing && pages.Count > 2 && pages[2].Visible)
                ApplyMonitorSplitter();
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
            var status = statusBarPanel = new TableLayoutPanel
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
            var statusLine = statusLinePanel = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = PoeTheme.BorderSubtle };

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
            if (i == 2) ApplyMonitorSplitter();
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
            btnClearShaders = Btn(Loc.T("btn.shaders"), PoeButtonStyle.Standard, async () => await ClearShadersNow());
            btnAutoCache = Btn(AutoCache.ButtonLabel(autoCache), PoeButtonStyle.Standard, OpenAutoCacheSettings);

            btnTools = new PoeToolsButton { Text = Loc.T("btn.tools") };
            miSysScan = new ToolStripMenuItem(Loc.T("btn.sys_scan")) { Padding = new Padding(4, 5, 14, 5), ToolTipText = Loc.T("btn.sys_scan_tip") };
            miSysScan.Click += async (s, e) => await OpenSystemScanDialog(true);
            miDrivers = new ToolStripMenuItem(Loc.T("btn.drivers")) { Padding = new Padding(4, 5, 14, 5), ToolTipText = Loc.T("btn.drivers_tip") };
            miDrivers.Click += (s, e) => OpenDriversDialog();
            miAffinity = new ToolStripMenuItem(Loc.T("btn.affinity")) { Padding = new Padding(4, 5, 14, 5), ToolTipText = Loc.T("btn.affinity_tip") };
            miAffinity.Click += (s, e) => OpenAffinityDialog();
            miLogs = new ToolStripMenuItem(Loc.T("btn.logs")) { Padding = new Padding(4, 5, 14, 5), ToolTipText = Loc.T("btn.logs_tip") };
            miLogs.Click += async (s, e) => await CleanLogsNow();
            miShareCard = new ToolStripMenuItem(Loc.T("btn.share_card")) { Padding = new Padding(4, 5, 14, 5), ToolTipText = Loc.T("btn.share_card_tip") };
            miShareCard.Click += (s, e) => OpenShareCard();
            miReport = new ToolStripMenuItem(Loc.T("btn.report")) { Padding = new Padding(4, 5, 14, 5) };
            miReport.Click += (s, e) => SaveReport();
            miOpenCfg = new ToolStripMenuItem(Loc.T("btn.opencfg")) { Padding = new Padding(4, 5, 14, 5) };
            miOpenCfg.Click += (s, e) => OpenConfigFolder();
            btnTools.DropMenu.Items.AddRange(new ToolStripItem[]
            {
                miSysScan, new ToolStripSeparator(),
                miDrivers, miAffinity, miLogs,
                new ToolStripSeparator(),
                miShareCard, miReport, miOpenCfg
            });

            btnLaunchGame = Btn(Loc.T("btn.launch"), PoeButtonStyle.Standard, async () => await LaunchGame());
            btnGoOpt = Btn(Loc.T("btn.go_opt"), PoeButtonStyle.Primary, () => nav.SelectedIndex = 1);
            tip.SetToolTip(btnClearShaders, Loc.T("btn.shaders_tip"));
            tip.SetToolTip(btnTools, Loc.T("btn.tools_tip"));
            UpdateAutoCacheButton();
            UpdateAffinityButton();
            bar.Controls.AddRange(new Control[] { btnScan, btnClearShaders, btnAutoCache, btnTools, btnLaunchGame, btnGoOpt });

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

            scoreCard = new PoeScoreCard(tip);

            cardDiag = new PoeCard(Loc.T("card.diag"), flush: true) { Dock = DockStyle.Fill };
            diagBarPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = Math.Max(34, PoeTheme.FontBody.Height + 16),
                ColumnCount = 2,
                RowCount = 1,
                BackColor = PoeTheme.BgSurfaceAlt,
                Padding = new Padding(14, 0, 12, 0),
                Margin = new Padding(0)
            };
            diagBarPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            diagBarPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            lblDiagSummary = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Font = PoeTheme.FontBodyBold,
                ForeColor = PoeTheme.TextMuted,
                Text = Loc.T("tile.scanning"),
                Margin = new Padding(0)
            };
            cbDiagAll = new PoeCheckBox(Loc.F("diag.all", 0), false)
            {
                Anchor = AnchorStyles.Right,
                BackColor = PoeTheme.BgSurfaceAlt,
                Margin = new Padding(8, 0, 0, 0)
            };
            tip.SetToolTip(cbDiagAll, Loc.T("diag.all_tip"));
            cbDiagAll.CheckedChanged += (s, e) => { if (report != null) RenderFindings(); };
            diagBarPanel.Controls.Add(lblDiagSummary, 0, 0);
            diagBarPanel.Controls.Add(cbDiagAll, 1, 0);
            diagLinePanel = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = PoeTheme.BorderSubtle };
            logScan = new PoeLogView(PoeTheme.FontBody, 16, 12) { Dock = DockStyle.Fill };
            cardDiag.Body.Controls.Add(logScan);
            cardDiag.Body.Controls.Add(diagLinePanel);
            cardDiag.Body.Controls.Add(diagBarPanel);

            p.Controls.Add(cardDiag);
            p.Controls.Add(Gap(8));
            p.Controls.Add(grid);
            p.Controls.Add(Gap(8));
            p.Controls.Add(scoreCard);
            p.Controls.Add(Gap(4));
            p.Controls.Add(bar);
            return p;
        }

        PoeStatTile Tile(string h) { var t = new PoeStatTile(h, tip); t.Dock = DockStyle.Fill; return t; }

        // ---------- II. Optimize ----------
        Panel PageOptimize()
        {
            var p = new PoeWatermarkPanel();
            optToolbar = new PoeToolbarCard();
            btnProfile = new PoeProfileButton();
            tip.SetToolTip(btnProfile, Loc.T("prof.btn_tip"));

            var sep = optSepPanel = new Panel { Width = 1, Height = 20, BackColor = PoeTheme.BorderSubtle, Margin = new Padding(0, 6, 14, 4) };
            cbAnti = new PoeCheckBox(Loc.T("cb.anti"), false);
            cbCleanScreen = new PoeCheckBox(Loc.T("cb.clean"), false);
            cbMuteSfx = new PoeCheckBox(Loc.T("cb.sfx"), false) { Margin = new Padding(0, 0, 16, 4) };
            tip.SetToolTip(cbAnti, Loc.T("cb.anti_tip"));
            tip.SetToolTip(cbCleanScreen, Loc.T("cb.clean_tip"));
            tip.SetToolTip(cbMuteSfx, Loc.T("cb.sfx_tip"));

            btnProfile.SelectedProfileChanged += (s, e) => OnProfileChanged();
            cbAnti.CheckedChanged += (s, e) => AutoCalc();
            cbCleanScreen.CheckedChanged += (s, e) =>
            {
                if (!suppressCalc)
                {
                    if (IsForceClean(btnProfile.SelectedProfile))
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
            cbMuteSfx.CheckedChanged += (s, e) =>
            {
                if (!suppressCalc)
                {
                    if (IsForceMuteSfx(btnProfile.SelectedProfile))
                    {
                        if (!cbMuteSfx.Checked) { suppressCalc = true; cbMuteSfx.Checked = true; suppressCalc = false; return; }
                    }
                    else
                    {
                        userMuteSfx = cbMuteSfx.Checked;
                    }
                }
                AutoCalc();
            };

            btnApply = Btn(Loc.T("btn.apply"), PoeButtonStyle.Primary, async () => await DoApply());
            tip.SetToolTip(btnApply, Loc.T("btn.apply_tip"));
            optToolbar.Items.AddRange(new Control[] { btnProfile, sep, cbAnti, cbCleanScreen, cbMuteSfx, btnApply });
            optToolbar.ReflowHeight();

            optBanner = new PoeBanner(Loc.T("opt.hint"));

            driftBanner = new PoeBanner("") { Dock = DockStyle.Fill, ForeColor = PoeTheme.Warn, Margin = new Padding(0) };
            btnReapplyDrift = Btn(Loc.T("drift.reapply"), PoeButtonStyle.Primary, async () =>
            {
                btnProfile.SelectedProfile = lastDriftProfile;
                Calc();
                await DoApply();
            });
            btnReapplyDrift.Anchor = AnchorStyles.Right;
            btnReapplyDrift.Margin = new Padding(8, 0, 0, 0);
            driftRow = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = Color.Transparent,
                Margin = new Padding(0),
                Padding = new Padding(0),
                Visible = false
            };
            driftRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            driftRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            driftRow.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            driftRow.Controls.Add(driftBanner, 0, 0);
            driftRow.Controls.Add(btnReapplyDrift, 1, 0);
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
            var colKey = TextCol(Loc.T("col.key"), 14, 100);
            colKey.DefaultCellStyle.Font = PoeTheme.FontMonoSmall;
            colKey.DefaultCellStyle.ForeColor = PoeTheme.TextMuted;
            colKey.DefaultCellStyle.SelectionForeColor = PoeTheme.TextSecondary;
            colKey.Visible = false;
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
            var descLine = tweakDescLinePanel = new Panel { Dock = DockStyle.Fill, BackColor = PoeTheme.BorderSubtle, Margin = new Padding(0) };

            var tweaksLayout = tweaksLayoutPanel = new TableLayoutPanel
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

            // Bottom right: settings sheet (manual tips by default, toggle for full list)
            cardSheet = new PoeCard(Loc.T("card.sheet"), flush: true);
            sheetBarPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = Math.Max(34, PoeTheme.FontBody.Height + 16),
                ColumnCount = 2,
                RowCount = 1,
                BackColor = PoeTheme.BgSurfaceAlt,
                Padding = new Padding(14, 0, 12, 0),
                Margin = new Padding(0)
            };
            sheetBarPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            sheetBarPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            lblSheetSummary = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                Font = PoeTheme.FontSmallBold,
                ForeColor = PoeTheme.TextMuted,
                Text = Loc.T("sheet.none"),
                Margin = new Padding(0)
            };
            cbSheetAll = new PoeCheckBox(Loc.F("sheet.all", 0), false)
            {
                Anchor = AnchorStyles.Right,
                BackColor = PoeTheme.BgSurfaceAlt,
                Margin = new Padding(8, 0, 0, 0)
            };
            tip.SetToolTip(cbSheetAll, Loc.T("sheet.all_tip"));
            cbSheetAll.CheckedChanged += (s, e) => RenderSheet();
            sheetBarPanel.Controls.Add(lblSheetSummary, 0, 0);
            sheetBarPanel.Controls.Add(cbSheetAll, 1, 0);
            sheetLinePanel = new Panel { Dock = DockStyle.Top, Height = 1, BackColor = PoeTheme.BorderSubtle };
            logSheet = new PoeLogView(PoeTheme.FontSheet, 14, 10) { Dock = DockStyle.Fill };
            cardSheet.Body.Controls.Add(logSheet);
            cardSheet.Body.Controls.Add(sheetLinePanel);
            cardSheet.Body.Controls.Add(sheetBarPanel);

            splitLower = new PoeSplitContainer(Orientation.Vertical);
            cardTweaks.Dock = DockStyle.Fill;
            cardSheet.Dock = DockStyle.Fill;
            splitLower.Panel1.Controls.Add(cardTweaks);
            splitLower.Panel2.Controls.Add(cardSheet);

            splitOpt = new PoeSplitContainer(Orientation.Horizontal);
            cardChanges.Dock = DockStyle.Fill;
            splitOpt.Panel1.Controls.Add(cardChanges);
            splitOpt.Panel2.Controls.Add(splitLower);
            splitOpt.Panel2Collapsed = true;

            optAdvLinePanel = new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = PoeTheme.BorderSubtle };
            optAdvBarPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 36,
                BackColor = PoeTheme.BgSurfaceAlt,
                Padding = new Padding(12, 2, 12, 2)
            };
            cbOptAdvanced = new PoeCheckBox(Loc.F("opt.adv", 0), false)
            {
                Dock = DockStyle.Left,
                BackColor = PoeTheme.BgSurfaceAlt,
                Margin = new Padding(0)
            };
            tip.SetToolTip(cbOptAdvanced, Loc.T("opt.adv_tip"));
            cbOptAdvanced.CheckedChanged += (s, e) =>
            {
                splitOpt.Panel2Collapsed = !cbOptAdvanced.Checked;
                if (cbOptAdvanced.Checked) ApplySplitterRatios();
                splitOpt.Invalidate(true);
            };
            btnSysScan = new PoeButton
            {
                Text = Loc.T("btn.sys_scan"),
                ButtonStyle = PoeButtonStyle.Standard,
                Dock = DockStyle.Right,
                Font = PoeTheme.FontSmallBold,
                Margin = new Padding(0),
                Padding = new Padding(10, 0, 10, 0)
            };
            btnSysScan.Click += async (s, e) => await OpenSystemScanDialog(true);
            tip.SetToolTip(btnSysScan, Loc.T("btn.sys_scan_tip"));
            optAdvBarPanel.Controls.Add(cbOptAdvanced);
            optAdvBarPanel.Controls.Add(btnSysScan);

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
            p.Controls.Add(optAdvLinePanel);
            p.Controls.Add(optAdvBarPanel);
            p.Controls.Add(driftGap);
            p.Controls.Add(driftRow);
            p.Controls.Add(Gap(8));
            p.Controls.Add(optBanner);
            p.Controls.Add(Gap(8));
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
            if (splitOpt == null || splitLower == null || splitOpt.Panel2Collapsed) return;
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

        void ApplyMonitorSplitter()
        {
            if (splitMon == null || splitMon.Panel2Collapsed) return;
            adjustingSplitters = true;
            try
            {
                int availH = splitMon.Height - splitMon.SplitterWidth;
                if (availH > 120)
                {
                    int minTop = Math.Min(150, availH / 3);
                    int minBot = Math.Min(110, availH / 3);
                    if (splitMon.Panel1MinSize != minTop) splitMon.Panel1MinSize = minTop;
                    if (splitMon.Panel2MinSize != minBot) splitMon.Panel2MinSize = minBot;
                    int targetH = (int)Math.Round(splitMon.Height * ratioMon);
                    splitMon.SplitterDistance = Math.Max(minTop, Math.Min(availH - minBot, targetH));
                    splitMon.PerformLayout();
                }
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
            btnSaveBase.Visible = false;
            btnPing = Btn(Loc.T("btn.ping"), PoeButtonStyle.Standard, OpenPingDialog);
            btnCrashes = Btn(Loc.T("btn.crashes"), PoeButtonStyle.Standard, async () => await OpenCrashAnalyzer());
            btnRecalc = Btn(Loc.T("btn.recalc"), PoeButtonStyle.Primary, async () => await ApplyMonitorToProfile());
            UpdateRecalcButton();
            tip.SetToolTip(btnSaveBase, Loc.T("btn.save_base_tip"));
            tip.SetToolTip(btnPing, Loc.T("btn.ping_tip"));
            tip.SetToolTip(btnCrashes, Loc.T("btn.crashes_tip"));
            bar.Controls.AddRange(new Control[] { btnThrottle, btnMonitor, btnSaveBase, btnPing, btnCrashes, btnRecalc });

            monBanner = new PoeBanner(Loc.T("mon.banner"));

            cardVerdict = new PoeCard(Loc.T("card.verdict"), flush: true)
            {
                Dock = DockStyle.Bottom,
                Height = Math.Max(104, PoeTheme.FontBody.Height * 3 + 46)
            };
            logVerdict = new PoeLogView(PoeTheme.FontBody, 14, 10);
            RenderIdleVerdict();
            Fill(cardVerdict, logVerdict);

            cardChart = new PoeCard(Loc.T("card.chart"), flush: true) { Dock = DockStyle.Fill };
            loadChart = new PoeLoadChart();
            Fill(cardChart, loadChart);

            cardMon = new PoeCard(Loc.T("card.mon"), flush: true) { Dock = DockStyle.Fill };
            logMon = new PoeLogView(PoeTheme.FontMonoSmall, 14, 10) { MaxParagraphs = 2000 };
            Fill(cardMon, logMon);

            splitMon = new PoeSplitContainer(Orientation.Horizontal);
            splitMon.Panel1.Controls.Add(cardChart);
            splitMon.Panel2.Controls.Add(cardMon);
            splitMon.Panel2Collapsed = true;

            monLogBarPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 32,
                BackColor = PoeTheme.BgCanvas,
                Padding = new Padding(0, 2, 0, 0)
            };
            cbMonLog = new PoeCheckBox(Loc.T("mon.show_log"), false)
            {
                Dock = DockStyle.Left,
                BackColor = PoeTheme.BgCanvas,
                Margin = new Padding(0)
            };
            tip.SetToolTip(cbMonLog, Loc.T("mon.show_log_tip"));
            cbMonLog.CheckedChanged += (s, e) =>
            {
                splitMon.Panel2Collapsed = !cbMonLog.Checked;
                if (cbMonLog.Checked) ApplyMonitorSplitter();
                splitMon.Invalidate(true);
            };
            monLogBarPanel.Controls.Add(cbMonLog);
            splitMon.SplitterMoved += (s, e) =>
            {
                if (!adjustingSplitters && splitMon.Height > 0)
                    ratioMon = (double)splitMon.SplitterDistance / splitMon.Height;
            };

            p.Controls.Add(splitMon);
            p.Controls.Add(monLogBarPanel);
            p.Controls.Add(Gap(6).WithDock(DockStyle.Bottom));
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
            btnFilters = Btn(Loc.T("btn.filters"), PoeButtonStyle.Standard, OpenFiltersDialog);
            tip.SetToolTip(btnFilters, Loc.T("btn.filters_tip"));
            bar.Controls.AddRange(new Control[] { btnRestore, btnOpenDir, btnFilters, btnResetGame, btnRefresh });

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
            colDir.Visible = false;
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

        async Task ClearShadersNow()
        {
            if (report == null) return;
            if (GameLocator.IsGameRunning()) { MessageBox.Show(this, Loc.T("dlg.close_game"), Loc.T("dlg.running_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            if (report.Game.ShaderCacheBytes + report.Game.GpuCacheBytes <= 0) { MessageBox.Show(this, Loc.T("dlg.shd_none"), Loc.T("dlg.shd_title")); return; }
            bool includeGpu;
            using (var dlg = new CacheCleanDialog(report))
            {
                if (PoeTheme.ShowModal(this, dlg) != DialogResult.OK) return;
                includeGpu = dlg.IncludeGpuCache;
            }
            if (GameLocator.IsGameRunning()) { MessageBox.Show(this, Loc.T("dlg.close_game"), Loc.T("dlg.running_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            Busy(true, Loc.T("cc.cleaning"));
            long freed = 0;
            int cnt = 0;
            List<string> errs = null;
            await Task.Run(() =>
            {
                cnt = Maintenance.ClearAllSafeCaches(report, includeGpu, out freed, out errs);
                report.Drivers = DriverChecker.Scan(report);
                report.Score = HardwareScorer.Evaluate(report);
            });
            if (IsDisposed || Disposing) return;
            report.Findings.Clear();
            Advisor.Analyze(report);
            if (scoreCard != null) scoreCard.SetScore(report.Score);
            UpdateQuickButtons();
            RenderTiles();
            RenderFindings();
            Calc();
            Busy(false, Loc.F("st.shd_done", Util.Bytes(freed)));
            if (errs != null && errs.Count > 0)
                MessageBox.Show(this, Loc.F("dlg.shd_warn", Loc.Plural(cnt, "pl.folder"), Util.Bytes(freed), string.Join("\n", errs)), Loc.T("dlg.shd_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        async Task CleanLogsNow()
        {
            if (report == null) return;
            if (GameLocator.IsGameRunning()) { MessageBox.Show(this, Loc.T("dlg.close_game"), Loc.T("dlg.running_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            var m = report.Maintenance ?? Maintenance.Scan(report);
            report.Maintenance = m;
            bool hasBigLog = m.LogBytes > 256 * 1024;
            bool hasDumps = m.DumpFiles.Count > 0;
            if (!hasBigLog && !hasDumps)
            {
                MessageBox.Show(this, Loc.T("dlg.logs_none"), Loc.T("btn.logs"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, Loc.F("dlg.logs_confirm", Util.Bytes(m.TotalBytes)), Loc.T("btn.logs"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            Busy(true, Loc.T("st.logs_busy"));
            long freed = 0;
            int trimmed = 0, dumps = 0;
            List<string> warns = null;
            await Task.Run(() => Maintenance.CleanLogsAndDumps(report, 5000, out freed, out trimmed, out dumps, out warns));
            if (IsDisposed || Disposing) return;
            report.Findings.Clear();
            Advisor.Analyze(report);
            UpdateQuickButtons();
            RenderFindings();
            Busy(false, Loc.F("st.logs_done", Util.Bytes(freed)));
            if (warns != null && warns.Count > 0)
                MessageBox.Show(this, string.Join("\n", warns), Loc.T("btn.logs"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        void OpenDriversDialog()
        {
            if (report == null) return;
            if (report.Drivers == null) report.Drivers = DriverChecker.Scan(report);
            using (var dlg = new DriversDialog(report.Drivers))
                PoeTheme.ShowModal(this, dlg);
        }

        void OpenPingDialog()
        {
            using (var dlg = new PingDialog())
                PoeTheme.ShowModal(this, dlg);
        }

        void UpdateAffinityButton()
        {
            if (miAffinity == null) return;
            bool on = affinity != null && affinity.Enabled;
            miAffinity.Text = on ? Loc.T("btn.affinity_on") : Loc.T("btn.affinity");
            miAffinity.Checked = on;
            miAffinity.ToolTipText = Loc.T("btn.affinity_tip");
        }

        void OpenAffinityDialog()
        {
            using (var dlg = new AffinityDialog(affinity))
            {
                if (PoeTheme.ShowModal(this, dlg) == DialogResult.OK)
                {
                    UpdateAffinityButton();
                    SyncGameWatcher();
                }
            }
        }

        void WatchLaunchedAffinity()
        {
            if (affinity == null || !affinity.Enabled) return;
            var snap = affinity;
            Task.Run(async () =>
            {
                for (int i = 0; i < 45; i++)
                {
                    if (IsDisposed || Disposing) return;
                    var res = AffinityGuard.ApplyToRunning(snap, false);
                    if (res.AppliedCount > 0)
                    {
                        try
                        {
                            BeginInvoke(new Action(() =>
                            {
                                if (!IsDisposed) lblStatus.Text = Loc.F("af.st_applied", res.MaskLabel);
                            }));
                        }
                        catch { }
                        return;
                    }
                    await Task.Delay(2000);
                }
            });
        }

        async Task OpenCrashAnalyzer()
        {
            CrashAction next = CrashAction.None;
            using (var dlg = new CrashAnalyzerDialog(report))
            {
                if (PoeTheme.ShowModal(this, dlg) == DialogResult.OK)
                    next = dlg.RequestedAction;
            }
            if (IsDisposed || Disposing) return;
            if (next == CrashAction.OpenPing) OpenPingDialog();
            else if (next == CrashAction.OpenOptimize) nav.SelectedIndex = 1;
            else if (next == CrashAction.OpenCache)
            {
                nav.SelectedIndex = 0;
                await ClearShadersNow();
            }
        }

        void OpenShareCard()
        {
            if (report == null) return;
            var bmp = ShareCardRenderer.Render(report, plan, PingTester.LastBestResult);
            using (var dlg = new ShareCardDialog(bmp, true))
                PoeTheme.ShowModal(this, dlg);
        }

        void OpenFiltersDialog()
        {
            using (var dlg = new LootFilterDialog(report))
                PoeTheme.ShowModal(this, dlg);
        }

        async Task LaunchGame()
        {
            if (report == null || report.Game.InstallDir == null)
            {
                MessageBox.Show(this, Loc.T("dlg.launch_404"), Loc.T("dlg.launch_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            AutoCacheResult acRes = await RunAutoCacheIfNeeded(AutoCacheTrigger.BeforeGameLaunch);
            if (IsDisposed || Disposing) return;
            try
            {
                if (report.Game.Source.StartsWith("Steam", StringComparison.OrdinalIgnoreCase))
                    Process.Start(new ProcessStartInfo("steam://rungameid/" + GameLocator.SteamAppId) { UseShellExecute = true });
                else if (report.Game.Exes.Count > 0)
                    Process.Start(new ProcessStartInfo(report.Game.Exes[0]) { WorkingDirectory = report.Game.InstallDir, UseShellExecute = true });
                if (affinity != null && affinity.Enabled)
                    WatchLaunchedAffinity();
                lblStatus.Text = acRes.Ran
                    ? Loc.F("ac.st_cleaned", acRes.ReasonText, Util.Bytes(acRes.FreedBytes)) + "  " + Loc.T("st.launching")
                    : Loc.T("st.launching");
            }
            catch (Exception ex) { MessageBox.Show(this, Loc.F("dlg.launch_err", ex.Message), Loc.T("dlg.launch_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }

        void UpdateQuickButtons()
        {
            if (report == null) return;
            long totalCache = report.Game.ShaderCacheBytes + report.Game.GpuCacheBytes;
            btnClearShaders.Text = totalCache > 0
                ? Loc.F("btn.shaders_n", Util.Bytes(totalCache))
                : Loc.T("btn.shaders_done");
            btnClearShaders.Enabled = totalCache > 0;
            if (miLogs != null)
            {
                long logBytes = report.Maintenance != null ? report.Maintenance.TotalBytes : 0;
                miLogs.Text = logBytes >= 1024 * 1024 ? Loc.F("btn.logs_n", Util.Bytes(logBytes)) : Loc.T("btn.logs");
                miLogs.Enabled = report.Maintenance != null && (report.Maintenance.LogBytes > 256 * 1024 || report.Maintenance.DumpFiles.Count > 0);
            }
            int drvIssues = report.Drivers != null ? (report.Drivers.Criticals + report.Drivers.Warnings) : 0;
            if (miDrivers != null)
            {
                miDrivers.Text = drvIssues > 0 ? Loc.F("btn.drivers_warn", drvIssues) : Loc.T("btn.drivers");
                miDrivers.Enabled = true;
            }
            if (btnTools != null)
            {
                btnTools.Text = drvIssues > 0 ? Loc.F("btn.tools_n", drvIssues) : Loc.T("btn.tools");
                btnTools.Enabled = true;
            }
            btnLaunchGame.Enabled = report.Game.InstallDir != null;
            UpdateAutoCacheButton();
            UpdateAffinityButton();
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
            foreach (var b in new Control[] { btnScan, btnApply, btnThrottle, btnRestore, btnResetGame, btnGoOpt, btnClearShaders, btnAutoCache, btnTools, btnCrashes, btnFilters, btnReapplyDrift })
                if (b != null) b.Enabled = !on;
            if (!on && report != null) UpdateQuickButtons();
            if (testing) { btnThrottle.Enabled = true; btnApply.Enabled = false; btnScan.Enabled = false; }
            if (monitoring) { btnApply.Enabled = false; btnScan.Enabled = false; }
            UpdateRecalcButton();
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
            var sr = await Task.Run(() => Scanner.Scan(t => { try { BeginInvoke(new Action(() => { if (!IsDisposed) lblStatus.Text = Loc.F("st.scanning_step", t); })); } catch { } }));
            if (IsDisposed || Disposing) return;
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
                if (sr.CpuThrottleDetected) sr.Score = HardwareScorer.Evaluate(sr);
            }
            report = sr;
            if (scoreCard != null) scoreCard.SetScore(report.Score);
            if (btnProfile != null) btnProfile.SetRecommended(GameOptimizer.RecommendProfile(report));
            AutoCacheResult acRes = null;
            if (!startupAutoCacheDone)
            {
                startupAutoCacheDone = true;
                acRes = await RunAutoCacheIfNeeded(AutoCacheTrigger.AppStart);
                if (IsDisposed || Disposing) return;
                if (acRes.Ran)
                {
                    report.Drivers = DriverChecker.Scan(report);
                    report.Score = HardwareScorer.Evaluate(report);
                    if (scoreCard != null) scoreCard.SetScore(report.Score);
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
                lastDriftProfile = drift.Profile;
                driftBanner.BannerText = Loc.F("drift.banner",
                    drift.ProfileName,
                    drift.AppliedAt.ToString("dd.MM.yyyy"),
                    Loc.Plural(drift.ChangedCount, "pl.param"),
                    string.Join(", ", drift.Keys.Take(5)) + (drift.Keys.Count > 5 ? "…" : ""));
                driftRow.Visible = true;
                driftGap.Visible = true;
            }
            else
            {
                driftRow.Visible = false;
                driftGap.Visible = false;
            }
        }

        void RenderTiles()
        {
            var r = report;
            var g = r.MainGpu;
            var sc = r.Score;
            int cpuSc = sc != null ? sc.Cpu.Score : -1;
            Color tierC = cpuSc >= 0 ? PoeScoreCard.ColorForScore(cpuSc) : (r.CpuTier >= 4 ? PoeTheme.Ok : r.CpuTier >= 3 ? PoeTheme.BorderGold : PoeTheme.Warn);
            tCpu.SetData(r.CpuName, string.Format("{0} / {1}{2}",
                Loc.Plural(r.CpuCores, "pl.core"),
                Loc.Plural(r.CpuThreads, "pl.thread"),
                r.CpuX3D ? " · 3D V-Cache" : ""),
                cpuSc >= 0 ? Loc.F("sc2.score_of", cpuSc) : Loc.F("tile.tier", r.CpuTier), tierC);
            tCpu.SetScore(cpuSc);

            int gpuSc = sc != null ? sc.Gpu.Score : -1;
            Color gC = gpuSc >= 0 ? PoeScoreCard.ColorForScore(gpuSc) : (g.Tier >= 4 ? PoeTheme.Ok : g.Tier >= 3 ? PoeTheme.BorderGold : PoeTheme.Warn);
            string drv = g.DriverDate.HasValue ? Loc.F("tile.driver", g.DriverDate.Value.ToString("dd.MM.yyyy"))
                       : (g.DriverVersion != "" ? Loc.F("tile.driver", DriverChecker.FormatGpuVersion(g.Vendor, g.DriverVersion)) : "");
            tGpu.SetData(g.Name, (g.VramMB > 0 ? Util.Bytes(g.VramMB * 1048576L) + " VRAM" : "VRAM ?") + (drv != "" ? " · " + drv : ""),
                gpuSc >= 0 ? Loc.F("sc2.score_of", gpuSc) : Loc.F("tile.tier", g.Tier), gC);
            tGpu.SetScore(gpuSc);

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
            tRam.SetScore(sc != null ? sc.Ram.Score : -1);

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
            tGame.SetScore(sc != null ? sc.Storage.Score : -1);

            tSys.SetData(r.OsName == "" ? "Windows" : r.OsName,
                Loc.F("tile.power", r.PowerSchemeName == "" ? "?" : r.PowerSchemeName) + (r.OnBattery ? Loc.T("tile.battery") : ""),
                r.IsLaptop ? Loc.T("tile.laptop") : Loc.T("tile.pc"), r.OnBattery ? PoeTheme.Crit : PoeTheme.GoldSoft);
        }

        void RenderFindings()
        {
            logScan.Clear();
            var r = report;
            int crit = r.Findings.Count(f => f.Level == Severity.Critical);
            int warn = r.Findings.Count(f => f.Level == Severity.Warning);
            bool showAll = cbDiagAll != null && cbDiagAll.Checked;
            if (cbDiagAll != null) cbDiagAll.Text = Loc.F("diag.all", r.Findings.Count);

            if (lblDiagSummary != null)
            {
                if (crit + warn == 0)
                {
                    lblDiagSummary.ForeColor = PoeTheme.Ok;
                    lblDiagSummary.Text = Loc.T("diag.clean_short");
                }
                else
                {
                    var parts = new List<string>();
                    if (crit > 0) parts.Add(Loc.F("diag.crit_n", crit));
                    if (warn > 0) parts.Add(Loc.F("diag.warn_n", warn));
                    lblDiagSummary.ForeColor = crit > 0 ? PoeTheme.Crit : PoeTheme.Warn;
                    lblDiagSummary.Text = Loc.F("diag.issues_short", string.Join(" · ", parts));
                }
            }

            var visible = showAll
                ? r.Findings
                : r.Findings.Where(f => f.Level == Severity.Critical || f.Level == Severity.Warning).ToList();

            if (visible.Count == 0)
            {
                logScan.Append(Loc.F("diag.clean_hint", r.Findings.Count), PoeTheme.TextMuted, PoeTheme.FontBody);
                logScan.ScrollToTop();
                return;
            }

            var order = visible.GroupBy(f => f.Category).OrderByDescending(gr => gr.Max(f => (int)f.Level)).ToList();
            bool first = true;
            foreach (var grp in order)
            {
                if (!first) logScan.Append("\n", PoeTheme.TextPrimary, PoeTheme.FontSmall);
                first = false;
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
            var pr = btnProfile.SelectedProfile;
            cbCleanScreen.Checked = IsForceClean(pr) ? true : userCleanScreen;
            cbMuteSfx.Checked = IsForceMuteSfx(pr) ? true : userMuteSfx;
            if (pr == Profile.LaptopCool) cbAnti.Checked = true;
            suppressCalc = false;
            AutoCalc();
        }

        async Task ApplyMonitorToProfile()
        {
            if (report == null) return;
            if (!report.MonitorDone && !report.ThrottleTested)
            {
                MessageBox.Show(this, Loc.T("mon.apply_none"), Loc.T("mon.apply_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            Profile prevProfile = btnProfile.SelectedProfile;
            Profile targetProfile = prevProfile;
            bool wantAnti = cbAnti.Checked;
            bool wantClean = cbCleanScreen.Checked;
            bool wantMute = cbMuteSfx.Checked;
            bool ramTip = false;

            if (report.CpuThrottleDetected || report.LastBottleneck == Bottleneck.Thermal)
            {
                wantAnti = true;
                if (report.IsLaptop || (report.MainGpu != null && report.MainGpu.IsLaptopGpu))
                    targetProfile = Profile.LaptopCool;
                else if (targetProfile == Profile.Quality || targetProfile == Profile.MaxFps)
                    targetProfile = Profile.Balanced;
            }

            switch (report.LastBottleneck)
            {
                case Bottleneck.Cpu:
                    bool heavyCpu = (report.LastSnapshot != null && report.LastSnapshot.CpuMaxCoreAvg >= 90) || prevProfile == Profile.Endgame;
                    targetProfile = heavyCpu
                        ? Profile.UltraPerf
                        : (report.CpuTier <= 2 && report.MainGpu != null && report.MainGpu.Tier <= 2)
                            ? Profile.WeakPc
                            : Profile.Endgame;
                    wantClean = true;
                    if (heavyCpu || (report.LastSnapshot != null && report.LastSnapshot.CpuMaxCoreAvg >= 88))
                        wantMute = true;
                    break;
                case Bottleneck.Gpu:
                    if (prevProfile == Profile.MaxFps || prevProfile == Profile.Vram8Gb)
                        targetProfile = Profile.UltraPerf;
                    else if (report.MainGpu != null && report.MainGpu.Tier <= 2)
                        targetProfile = Profile.WeakPc;
                    else if (targetProfile == Profile.Quality || targetProfile == Profile.Balanced)
                        targetProfile = Profile.MaxFps;
                    break;
                case Bottleneck.Vram:
                    if (report.MainGpu != null && report.MainGpu.VramMB > 0 && report.MainGpu.VramMB < 6800)
                        targetProfile = Profile.UltraPerf;
                    else if (report.MainGpu != null && report.MainGpu.VramMB > 0 && report.MainGpu.VramMB <= 8500)
                        targetProfile = Profile.Vram8Gb;
                    else if (targetProfile == Profile.Quality)
                        targetProfile = Profile.Balanced;
                    break;
                case Bottleneck.Ram:
                    ramTip = true;
                    if (targetProfile == Profile.Quality || targetProfile == Profile.Balanced)
                        targetProfile = Profile.MaxFps;
                    break;
                case Bottleneck.Balanced:
                    if (!report.CpuThrottleDetected && report.LastSnapshot != null &&
                        report.LastSnapshot.GpuAvg >= 0 && report.LastSnapshot.GpuAvg < 72 &&
                        report.LastSnapshot.CpuMaxCoreAvg >= 0 && report.LastSnapshot.CpuMaxCoreAvg < 72)
                    {
                        targetProfile = (report.MainGpu != null && report.MainGpu.Tier >= 4 && report.MainGpu.VramMB >= 11500)
                            ? Profile.Quality
                            : Profile.Balanced;
                    }
                    break;
            }

            var lines = new List<string>();
            if (targetProfile != prevProfile)
                lines.Add(Loc.F("mon.apply_prof", GameOptimizer.ProfileRu(prevProfile), GameOptimizer.ProfileRu(targetProfile)));
            if (wantAnti && !cbAnti.Checked)
                lines.Add(Loc.F("mon.apply_opt_on", cbAnti.Text));
            if (wantClean && !cbCleanScreen.Checked)
                lines.Add(Loc.F("mon.apply_opt_on", cbCleanScreen.Text));
            if (wantMute && !cbMuteSfx.Checked)
                lines.Add(Loc.F("mon.apply_opt_on", cbMuteSfx.Text));

            suppressCalc = true;
            btnProfile.SelectedProfile = targetProfile;
            cbAnti.Checked = wantAnti;
            cbCleanScreen.Checked = IsForceClean(targetProfile) ? true : wantClean;
            if (!IsForceClean(targetProfile))
                userCleanScreen = cbCleanScreen.Checked;
            cbMuteSfx.Checked = IsForceMuteSfx(targetProfile) ? true : wantMute;
            if (!IsForceMuteSfx(targetProfile))
                userMuteSfx = cbMuteSfx.Checked;
            suppressCalc = false;

            Calc();
            optToolbar.ReflowHeight();

            int nCfg = plan != null ? plan.Changes.Count(c => c.Enabled) : 0;
            if (lines.Count == 0)
                lines.Add(Loc.F("mon.apply_same", GameOptimizer.ProfileRu(targetProfile)));
            lines.Add(Loc.F("mon.apply_plan", Loc.Plural(nCfg, "pl.cfg")));
            if (ramTip)
                lines.Add(Loc.T("mon.apply_ram_tip"));

            string headerLine = report.MonitorDone
                ? Loc.F("mon.apply_hdr", GameOptimizer.BottleneckRu(report.LastBottleneck))
                : Loc.T("mon.apply_thr");
            string body = headerLine + "\n\n" + string.Join("\n", lines);
            lblStatus.Text = Loc.F("mon.apply_done", GameOptimizer.ProfileRu(targetProfile));

            nav.SelectedIndex = 1;
            int nTw = tweaks != null ? tweaks.Count(t => t.Available && t.Recommended) : 0;
            if (nCfg + nTw > 0)
            {
                if (MessageBox.Show(this, body + "\n\n" + Loc.T("mon.apply_ask"),
                    Loc.T("mon.apply_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    await DoApply();
                }
            }
            else
            {
                MessageBox.Show(this, body, Loc.T("mon.apply_title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        void AutoCalc() { if (!suppressCalc && report != null) Calc(); }

        void Calc()
        {
            if (report == null) return;
            opts.Profile = btnProfile.SelectedProfile;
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
                if (!string.IsNullOrEmpty(c.Key)) row.Cells[1].ToolTipText = c.Key;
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

            RenderSheet();

            if (tMon != null && report != null) RenderTiles();
            UpdatePlanStatus();
        }

        void RenderSheet()
        {
            if (logSheet == null) return;
            logSheet.Clear();
            if (plan == null) return;

            int manualCount = plan.Sheet.Count(s => !s.WillChange && !s.AlreadyOk);
            bool showAll = cbSheetAll != null && cbSheetAll.Checked;
            if (cbSheetAll != null) cbSheetAll.Text = Loc.F("sheet.all", plan.Sheet.Count);

            if (lblSheetSummary != null)
            {
                if (manualCount == 0)
                {
                    lblSheetSummary.ForeColor = PoeTheme.Ok;
                    lblSheetSummary.Text = Loc.T("sheet.none");
                }
                else
                {
                    lblSheetSummary.ForeColor = PoeTheme.Warn;
                    lblSheetSummary.Text = Loc.F("sheet.manual_n", manualCount);
                }
            }

            if (showAll && plan.Notes.Count > 0)
            {
                foreach (var n in plan.Notes) logSheet.Append("\u2022  " + n + "\n", PoeTheme.Info, PoeTheme.FontSmall, 0, 14);
                logSheet.Append("\n", PoeTheme.TextPrimary, PoeTheme.FontSmall);
            }

            var items = showAll
                ? plan.Sheet
                : plan.Sheet.Where(s => !s.WillChange && !s.AlreadyOk).ToList();

            if (items.Count == 0)
            {
                logSheet.Append(Loc.F("sheet.none_hint", plan.Sheet.Count), PoeTheme.TextMuted, PoeTheme.FontBody);
                logSheet.ScrollToTop();
                return;
            }

            foreach (var s in items)
            {
                Color c = s.WillChange ? PoeTheme.Ok : s.AlreadyOk ? PoeTheme.TextMuted : PoeTheme.Warn;
                string st = s.WillChange ? Loc.T("sh.will") : s.AlreadyOk ? Loc.T("sh.ok") : Loc.F("sh.manual", s.Note);
                logSheet.Append(s.Title + ":  ", PoeTheme.TextPrimary, PoeTheme.FontSheetBold);
                logSheet.Append(s.Value, PoeTheme.Gold, PoeTheme.FontSheetBold);
                if (!string.IsNullOrEmpty(s.Impact)) logSheet.Append("   [" + s.Impact + "]", s.Impact.Contains("\u2191") ? PoeTheme.Warn : PoeTheme.GoldMuted, PoeTheme.FontBadge);
                logSheet.Append("\n", PoeTheme.TextPrimary, PoeTheme.FontSheet);
                logSheet.Append(st + "\n", c, PoeTheme.FontSmall, 12, 0);
                logSheet.Append(s.Reason + "\n\n", PoeTheme.TextMuted, PoeTheme.FontSmall, 12, 0);
            }
            logSheet.ScrollToTop();
        }

        void UpdatePlanStatus()
        {
            if (plan == null || tweaks == null) return;
            int nCfg = plan.Changes.Count(x => x.Enabled), nTw = tweaks.Count(t => t.Available && t.Recommended);
            int nManual = plan.Sheet.Count(s => !s.WillChange && !s.AlreadyOk);
            if (cbOptAdvanced != null) cbOptAdvanced.Text = Loc.F("opt.adv", nTw + nManual);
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

        Tuple<Plan, List<Tweak>> RebuildForScanDialog(Profile pr)
        {
            if (report == null) return null;
            var o = new PlanOptions
            {
                Profile = pr,
                AntiThrottle = pr == Profile.LaptopCool ? true : cbAnti.Checked,
                CleanScreen = IsForceClean(pr) ? true : userCleanScreen,
                MuteSfxCpu = IsForceMuteSfx(pr) ? true : userMuteSfx
            };
            var p = GameOptimizer.BuildPlan(report, o);
            var tw = SystemTweaks.Build(report, o, p);
            return Tuple.Create(p, tw);
        }

        void SyncOptGridsFromState()
        {
            if (plan == null || tweaks == null) return;
            dgvChanges.SuspendLayout();
            foreach (DataGridViewRow row in dgvChanges.Rows)
            {
                var c = row.Tag as PlannedChange;
                if (c != null) row.Cells[0].Value = c.Enabled;
            }
            dgvChanges.ResumeLayout();
            dgvTweaks.SuspendLayout();
            foreach (DataGridViewRow row in dgvTweaks.Rows)
            {
                var t = row.Tag as Tweak;
                if (t != null) row.Cells[0].Value = t.Available && t.Recommended;
            }
            dgvTweaks.ResumeLayout();
            UpdatePlanStatus();
        }

        async Task OpenSystemScanDialog(bool previewOnly)
        {
            if (report == null || plan == null) return;
            if (screenshotDir != null) return;
            if (!previewOnly && GameLocator.IsGameRunning())
            {
                MessageBox.Show(this, Loc.T("dlg.close_before_apply"), Loc.T("dlg.running_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DialogResult dr;
            bool switched;
            bool wantAdmin;
            Profile chosenProfile;
            Plan chosenPlan;
            List<Tweak> chosenTweaks;
            using (var dlg = new SystemScanDialog(report, plan, tweaks, opts.Profile, RebuildForScanDialog, previewOnly))
            {
                dr = PoeTheme.ShowModal(this, dlg);
                switched = dlg.ProfileSwitched;
                wantAdmin = dlg.RequestRestartAdmin;
                chosenProfile = dlg.SelectedProfile;
                chosenPlan = dlg.CurrentPlan;
                chosenTweaks = dlg.CurrentTweaks;
            }

            if (wantAdmin || dr == DialogResult.Retry)
            {
                Elevate();
                return;
            }

            if (switched)
            {
                var enabledKeys = new HashSet<string>(
                    (chosenPlan != null ? chosenPlan.Changes : new List<PlannedChange>()).Where(c => c.Enabled).Select(c => c.Key),
                    StringComparer.OrdinalIgnoreCase);
                var enabledTweaks = new HashSet<string>(
                    (chosenTweaks ?? new List<Tweak>()).Where(t => t.Available && t.Recommended).Select(t => t.Id),
                    StringComparer.OrdinalIgnoreCase);

                suppressCalc = true;
                btnProfile.SelectedProfile = chosenProfile;
                cbCleanScreen.Checked = IsForceClean(chosenProfile) ? true : userCleanScreen;
                cbMuteSfx.Checked = IsForceMuteSfx(chosenProfile) ? true : userMuteSfx;
                if (chosenProfile == Profile.LaptopCool) cbAnti.Checked = true;
                opts.Profile = chosenProfile;
                opts.AntiThrottle = cbAnti.Checked;
                opts.CleanScreen = cbCleanScreen.Checked;
                opts.MuteSfxCpu = cbMuteSfx.Checked;
                suppressCalc = false;
                Calc();
                if (chosenPlan != null && plan != null)
                    foreach (var c in plan.Changes) c.Enabled = enabledKeys.Contains(c.Key);
                if (chosenTweaks != null && tweaks != null)
                    foreach (var t in tweaks) t.Recommended = t.Available && enabledTweaks.Contains(t.Id);
                SyncOptGridsFromState();
            }
            else
            {
                if (chosenPlan != null && !ReferenceEquals(chosenPlan, plan))
                {
                    var enabledKeys = new HashSet<string>(chosenPlan.Changes.Where(c => c.Enabled).Select(c => c.Key), StringComparer.OrdinalIgnoreCase);
                    foreach (var c in plan.Changes) c.Enabled = enabledKeys.Contains(c.Key);
                }
                if (chosenTweaks != null && !ReferenceEquals(chosenTweaks, tweaks))
                {
                    var enabledTweaks = new HashSet<string>(chosenTweaks.Where(t => t.Available && t.Recommended).Select(t => t.Id), StringComparer.OrdinalIgnoreCase);
                    foreach (var t in tweaks) t.Recommended = t.Available && enabledTweaks.Contains(t.Id);
                }
                SyncOptGridsFromState();
            }

            if (dr != DialogResult.OK) return;

            if (GameLocator.IsGameRunning())
            {
                MessageBox.Show(this, Loc.T("dlg.close_before_apply"), Loc.T("dlg.running_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            int nCfg = plan.Changes.Count(c => c.Enabled), nTw = tweaks.Count(t => t.Available && t.Recommended);
            if (nCfg + nTw == 0)
            {
                MessageBox.Show(this, Loc.T("dlg.nothing"), "POE2 Optimizer");
                return;
            }
            await ExecuteApplyNow();
        }

        async Task DoApply()
        {
            await OpenSystemScanDialog(false);
        }

        async Task ExecuteApplyNow()
        {
            Busy(true, Loc.T("st.applying"));
            var res = await Task.Run(() => Engine.Apply(report, plan, tweaks, opts));
            if (IsDisposed || Disposing) return;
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
            if (testing)
            {
                throttleCancel = true;
                btnThrottle.Enabled = false;
                return;
            }
            if (MessageBox.Show(this, Loc.T("dlg.thr_confirm"), Loc.T("dlg.thr_title"), MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            testing = true;
            throttleCancel = false;
            Busy(true, Loc.T("st.thr_run"));
            btnThrottle.Text = Loc.T("btn.thr_stop");
            btnThrottle.ButtonStyle = PoeButtonStyle.Danger;
            btnThrottle.Enabled = true;
            long vramTotal = report.MainGpu != null ? report.MainGpu.VramMB : 0;
            if (loadChart != null) loadChart.Reset(true, report.CpuBaseMHz);
            logMon.Clear();
            logMon.Append(Loc.T("mon.thr_hdr"), PoeTheme.Gold, PoeTheme.FontSection);
            FormClosingEventHandler h = (s, e) => throttleCancel = true;
            FormClosing += h;
            await Task.Run(() => ThrottleTest.Run(report, 60, smp =>
            {
                try
                {
                    BeginInvoke(new Action(() =>
                    {
                        if (IsDisposed || Disposing) return;
                        if (loadChart != null) loadChart.AddSample(smp, vramTotal);
                        logMon.Append(smp.Line() + "\n", PoeTheme.TextPrimary, PoeTheme.FontMonoSmall);
                        logMon.ScrollToBottom();
                    }));
                }
                catch { }
            }, () => throttleCancel));
            FormClosing -= h;
            testing = false;
            if (IsDisposed || Disposing) return;
            btnThrottle.Text = Loc.T("btn.throttle");
            btnThrottle.ButtonStyle = PoeButtonStyle.Standard;
            report.Score = HardwareScorer.Evaluate(report);
            if (scoreCard != null) scoreCard.SetScore(report.Score);
            RenderTiles();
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
                btnSaveBase.Visible = false;
                monSamples.Clear();
                long vramTotal = report.MainGpu != null ? report.MainGpu.VramMB : 0;
                if (loadChart != null) loadChart.Reset(false, report.CpuBaseMHz);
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
                        try
                        {
                            BeginInvoke(new Action(() =>
                            {
                                if (IsDisposed || Disposing) return;
                                if (loadChart != null) loadChart.AddSample(smp, vramTotal);
                                logMon.Append(smp.Line() + "\n", smp.GameRunning ? PoeTheme.TextPrimary : PoeTheme.TextMuted, PoeTheme.FontMonoSmall);
                                logMon.ScrollToBottom();
                            }));
                        }
                        catch { }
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
                bool hasSnap = report.LastSnapshot != null;
                btnSaveBase.Enabled = hasSnap;
                btnSaveBase.Visible = hasSnap;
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
                dgvBackups.Rows[i].Cells[0].ToolTipText = d;
                dgvBackups.Rows[i].Cells[1].ToolTipText = d;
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
            try
            {
                string dir = Engine.ResetGameConfig(report);
                report.Game.ConfigExists = false;
                report.Findings.Clear();
                Advisor.Analyze(report);
                RenderTiles();
                RenderFindings();
                UpdateDriftBanner();
                Calc();
                RefreshBackups();
                MessageBox.Show(this, Loc.F("dlg.reset_done", dir), ttl);
            }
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
                    if (c is PoeButton || c is PoeRadioButton || c is PoeCheckBox || c is PoePillBadge || c is PoeLangButton || c is PoeProfileButton || c is PoeThemeToggle || c is PoeToolsButton || c is PoeAdminChip)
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
                if (!(parent is TableLayoutPanel) && !(parent is SplitContainer) && !(parent is DataGridView))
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
                btnProfile.SelectedProfile = Profile.WeakPc;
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
            throttleCancel = true;
            Loc.Changed -= OnLanguageChanged;
            PoeTheme.Changed -= OnThemeChanged;
            if (gameWatchTimer != null) { gameWatchTimer.Stop(); gameWatchTimer.Dispose(); }
            if (trayIcon != null)
            {
                trayIcon.Visible = false;
                if (trayIcon.ContextMenuStrip != null) trayIcon.ContextMenuStrip.Dispose();
                trayIcon.Dispose();
            }
            base.OnFormClosing(e);
        }
    }

    static class ControlExt
    {
        public static Panel WithDock(this Panel p, DockStyle d) { p.Dock = d; return p; }
    }
}

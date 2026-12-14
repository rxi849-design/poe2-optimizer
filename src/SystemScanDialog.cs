using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Poe2Optimizer
{
    /// <summary>
    /// Модальное окно сканера системы и предпросмотра оптимизации:
    /// показывает найденную архитектуру CPU/GPU, подобранную стратегию,
    /// редактируемый список системных (ОС) и игровых настроек, а также проверки драйверов/BIOS.
    /// </summary>
    public sealed class SystemScanDialog : Form
    {
        readonly SystemReport report;
        readonly Func<Profile, Tuple<Plan, List<Tweak>>> rebuildCallback;
        Plan plan;
        List<Tweak> tweaks;
        Profile currentProfile;
        readonly bool previewOnlyMode;

        readonly Label lblTitle;
        readonly Label lblSummary;
        readonly Label lblArchHead;
        readonly Label lblArchMeta;
        readonly Label lblArchReason;
        readonly PoePillBadge badgeStrategy;
        readonly PoeButton btnUseRec;

        readonly PoeButton tabOs;
        readonly PoeButton tabGame;
        readonly PoeButton tabChecks;

        readonly PoeDataGridView gridOs;
        readonly PoeDataGridView gridGame;
        readonly PoeDataGridView gridChecks;
        readonly PoeLogView detailBox;

        readonly Label lblAdminNote;
        readonly PoeButton btnResetSafe;
        readonly PoeButton btnApply;
        readonly PoeButton btnCancel;

        int activeTab; // 0 = OS, 1 = Game, 2 = Checks
        bool filling;

        public Profile SelectedProfile { get { return currentProfile; } }
        public Plan CurrentPlan { get { return plan; } }
        public List<Tweak> CurrentTweaks { get { return tweaks; } }
        public bool ProfileSwitched { get; private set; }
        public bool RequestRestartAdmin { get; private set; }

        public SystemScanDialog(SystemReport report, Plan plan, List<Tweak> tweaks, Profile currentProfile,
            Func<Profile, Tuple<Plan, List<Tweak>>> rebuildCallback, bool previewOnlyMode)
        {
            this.report = report;
            this.plan = plan;
            this.tweaks = tweaks ?? new List<Tweak>();
            this.currentProfile = currentProfile;
            this.rebuildCallback = rebuildCallback;
            this.previewOnlyMode = previewOnlyMode;

            Text = Loc.T("scan.dlg_title");
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = PoeTheme.BgCanvas;
            ForeColor = PoeTheme.TextPrimary;
            Font = PoeTheme.FontBody;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(980, 680);
            MinimumSize = new Size(760, 520);
            var ico = PoeTheme.LoadAppIcon();
            if (ico != null) Icon = ico;

            // Header
            var top = new Panel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(18, 12, 18, 6), BackColor = PoeTheme.BgHeader };
            lblTitle = new Label
            {
                Text = Loc.T("scan.dlg_title"),
                Font = PoeTheme.FontDialogTitle,
                ForeColor = PoeTheme.TextPrimary,
                Dock = DockStyle.Top,
                Height = 23,
                AutoEllipsis = true
            };
            lblSummary = new Label
            {
                Text = "",
                Font = PoeTheme.FontSmall,
                ForeColor = PoeTheme.TextMuted,
                Dock = DockStyle.Fill,
                AutoEllipsis = true
            };
            top.Controls.Add(lblSummary);
            top.Controls.Add(lblTitle);

            // Architecture hero card
            var archCard = new Panel
            {
                Dock = DockStyle.Top,
                Height = 104,
                BackColor = PoeTheme.BgSurface,
                Padding = new Padding(16, 10, 16, 10)
            };
            archCard.Paint += (s, e) =>
            {
                var r = new Rectangle(0, 0, archCard.Width - 1, archCard.Height - 1);
                if (r.Width <= 2 || r.Height <= 2) return;
                using (var br = new System.Drawing.Drawing2D.LinearGradientBrush(r, PoeTheme.BgCardHeadTop, PoeTheme.BgSurface, System.Drawing.Drawing2D.LinearGradientMode.Vertical))
                    e.Graphics.FillRectangle(br, r);
                using (var p = new Pen(PoeTheme.BorderBronze, 1f)) e.Graphics.DrawRectangle(p, r);
                PoeTheme.DrawCornerAccents(e.Graphics, new Rectangle(0, 0, archCard.Width, archCard.Height), PoeTheme.IsLight ? Color.FromArgb(145, PoeTheme.BorderGold) : PoeTheme.BorderGold, 4);
                using (var bar = new SolidBrush(PoeTheme.BorderGold)) e.Graphics.FillRectangle(bar, 1, 1, 3, Math.Max(1, archCard.Height - 2));
            };

            var archTopRow = new Panel { Dock = DockStyle.Top, Height = 26, BackColor = Color.Transparent };
            lblArchHead = new Label
            {
                Dock = DockStyle.Fill,
                Font = PoeTheme.FontBodyBold,
                ForeColor = PoeTheme.Gold,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            badgeStrategy = new PoePillBadge { Dock = DockStyle.Right, Margin = new Padding(8, 2, 0, 2) };
            btnUseRec = new PoeButton { ButtonStyle = PoeButtonStyle.Standard, Dock = DockStyle.Right, Height = 26, Visible = false, Font = PoeTheme.FontSmallBold };
            btnUseRec.Click += (s, e) => ApplyRecommendedProfile();
            var archTopSp = new Panel { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };
            archTopRow.Controls.Add(lblArchHead);
            archTopRow.Controls.Add(btnUseRec);
            archTopRow.Controls.Add(archTopSp);
            archTopRow.Controls.Add(badgeStrategy);

            lblArchMeta = new Label
            {
                Dock = DockStyle.Top,
                Height = 22,
                BackColor = Color.Transparent,
                Font = PoeTheme.FontSmallBold,
                ForeColor = PoeTheme.TextSecondary,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true
            };
            lblArchReason = new Label
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Transparent,
                Font = PoeTheme.FontSmall,
                ForeColor = PoeTheme.TextMuted,
                TextAlign = ContentAlignment.TopLeft,
                AutoEllipsis = true,
                Padding = new Padding(0, 4, 0, 0)
            };
            archCard.Controls.Add(lblArchReason);
            archCard.Controls.Add(lblArchMeta);
            archCard.Controls.Add(archTopRow);

            // Tab switcher strip
            var tabBar = new Panel { Dock = DockStyle.Top, Height = 44, Padding = new Padding(0, 10, 0, 2), BackColor = Color.Transparent };
            tabOs = new PoeButton { Dock = DockStyle.Left, Font = PoeTheme.FontSmallBold };
            tabGame = new PoeButton { Dock = DockStyle.Left, Font = PoeTheme.FontSmallBold };
            tabChecks = new PoeButton { Dock = DockStyle.Left, Font = PoeTheme.FontSmallBold };
            tabOs.Click += (s, e) => SelectTab(0);
            tabGame.Click += (s, e) => SelectTab(1);
            tabChecks.Click += (s, e) => SelectTab(2);
            tabBar.Controls.Add(tabChecks);
            tabBar.Controls.Add(new Panel { Dock = DockStyle.Left, Width = 8, BackColor = Color.Transparent });
            tabBar.Controls.Add(tabGame);
            tabBar.Controls.Add(new Panel { Dock = DockStyle.Left, Width = 8, BackColor = Color.Transparent });
            tabBar.Controls.Add(tabOs);

            // Grids
            gridOs = BuildOsGrid();
            gridGame = BuildGameGrid();
            gridChecks = BuildChecksGrid();

            var gridHost = new Panel { Dock = DockStyle.Fill, BackColor = PoeTheme.BgInput, Padding = new Padding(1) };
            gridHost.Paint += (s, e) =>
            {
                using (var p = new Pen(PoeTheme.BorderBronze, 1f))
                    e.Graphics.DrawRectangle(p, 0, 0, gridHost.Width - 1, gridHost.Height - 1);
            };
            gridHost.Controls.Add(gridOs);
            gridHost.Controls.Add(gridGame);
            gridHost.Controls.Add(gridChecks);

            // Description strip at bottom of content
            var detCard = new PoeCard(Loc.T("scan.det_head"), flush: true) { Dock = DockStyle.Bottom, Height = 96 };
            detailBox = new PoeLogView(PoeTheme.FontSmall, 12, 8) { Dock = DockStyle.Fill };
            detCard.Body.Controls.Add(detailBox);

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 12, 16, 10), BackColor = PoeTheme.BgCanvas };
            body.Controls.Add(gridHost);
            body.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 8, BackColor = Color.Transparent });
            body.Controls.Add(detCard);
            body.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 6, BackColor = Color.Transparent });
            body.Controls.Add(tabBar);
            body.Controls.Add(archCard);

            // Footer
            var bot = new Panel { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(16, 9, 16, 9), BackColor = PoeTheme.BgHeader };
            btnResetSafe = new PoeButton { Text = Loc.T("scan.btn_safe"), ButtonStyle = PoeButtonStyle.Standard, Dock = DockStyle.Left };
            btnResetSafe.Click += (s, e) => ResetToRecommended();

            lblAdminNote = new Label
            {
                Dock = DockStyle.Fill,
                AutoSize = false,
                AutoEllipsis = true,
                Padding = new Padding(12, 0, 12, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                Font = PoeTheme.FontSmall,
                ForeColor = PoeTheme.Warn,
                Cursor = Cursors.Hand,
                Visible = report != null && !report.IsAdmin,
                Text = Loc.T("scan.admin_hint")
            };
            lblAdminNote.Click += (s, e) =>
            {
                RequestRestartAdmin = true;
                DialogResult = DialogResult.Retry;
                Close();
            };

            btnCancel = new PoeButton { Text = Loc.T("scan.btn_cancel"), ButtonStyle = PoeButtonStyle.Standard, Dock = DockStyle.Right };
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            var botSp = new Panel { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };
            btnApply = new PoeButton { Text = Loc.T("scan.btn_apply"), ButtonStyle = PoeButtonStyle.Primary, Dock = DockStyle.Right };
            btnApply.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };

            bot.Controls.Add(lblAdminNote);
            bot.Controls.Add(btnApply);
            bot.Controls.Add(botSp);
            bot.Controls.Add(btnCancel);
            bot.Controls.Add(btnResetSafe);

            Controls.Add(body);
            Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = PoeTheme.BorderSubtle });
            Controls.Add(top);
            Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = PoeTheme.BorderSubtle });
            Controls.Add(bot);

            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } };

            PopulateAll();
            SelectTab(0);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            PoeTheme.ApplyDarkTitleBar(Handle);
        }

        PoeDataGridView BuildOsGrid()
        {
            var g = new PoeDataGridView { Dock = DockStyle.Fill };
            PoeTheme.StyleGrid(g);
            g.RowTemplate.MinimumHeight = 33;
            g.Columns.Add(new DataGridViewCheckBoxColumn
            {
                HeaderText = "",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = 34,
                MinimumWidth = 34,
                Resizable = DataGridViewTriState.False,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            g.Columns.Add(Col(Loc.T("scan.col_cat"), 11, 78));
            g.Columns.Add(Col(Loc.T("scan.col_param"), 31, 180));
            g.Columns.Add(Col(Loc.T("scan.col_change"), 24, 150));
            g.Columns.Add(Col(Loc.T("scan.col_impact"), 13, 86));
            g.Columns.Add(Col(Loc.T("scan.col_status"), 21, 118));
            for (int c = 1; c < g.Columns.Count; c++) g.Columns[c].ReadOnly = true;

            g.CurrentCellDirtyStateChanged += (s, e) => { if (g.IsCurrentCellDirty) g.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            g.CellValueChanged += (s, e) =>
            {
                if (filling || e.RowIndex < 0 || e.ColumnIndex != 0) return;
                var t = g.Rows[e.RowIndex].Tag as Tweak;
                if (t == null) return;
                t.Recommended = t.Available && Convert.ToBoolean(g.Rows[e.RowIndex].Cells[0].Value);
                UpdateCounters();
            };
            g.SelectionChanged += (s, e) => ShowDetail();
            return g;
        }

        PoeDataGridView BuildGameGrid()
        {
            var g = new PoeDataGridView { Dock = DockStyle.Fill, Visible = false };
            PoeTheme.StyleGrid(g);
            g.RowTemplate.MinimumHeight = 33;
            g.Columns.Add(new DataGridViewCheckBoxColumn
            {
                HeaderText = "",
                AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
                Width = 34,
                MinimumWidth = 34,
                Resizable = DataGridViewTriState.False,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
            g.Columns.Add(Col(Loc.T("scan.col_param"), 30, 170));
            g.Columns.Add(Col(Loc.T("scan.col_change"), 24, 145));
            g.Columns.Add(Col(Loc.T("scan.col_impact"), 12, 80));
            g.Columns.Add(Col(Loc.T("scan.col_reason"), 34, 180));
            for (int c = 1; c < g.Columns.Count; c++) g.Columns[c].ReadOnly = true;

            g.CurrentCellDirtyStateChanged += (s, e) => { if (g.IsCurrentCellDirty) g.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            g.CellValueChanged += (s, e) =>
            {
                if (filling || e.RowIndex < 0 || e.ColumnIndex != 0) return;
                var ch = g.Rows[e.RowIndex].Tag as PlannedChange;
                if (ch == null) return;
                ch.Enabled = Convert.ToBoolean(g.Rows[e.RowIndex].Cells[0].Value);
                UpdateCounters();
            };
            g.SelectionChanged += (s, e) => ShowDetail();
            return g;
        }

        PoeDataGridView BuildChecksGrid()
        {
            var g = new PoeDataGridView { Dock = DockStyle.Fill, ReadOnly = true, Visible = false };
            PoeTheme.StyleGrid(g);
            g.RowTemplate.MinimumHeight = 33;
            g.Columns.Add(Col(Loc.T("scan.col_cat"), 10, 66));
            g.Columns.Add(Col(Loc.T("scan.col_param"), 28, 170));
            g.Columns.Add(Col(Loc.T("scan.col_now"), 28, 150));
            g.Columns.Add(Col(Loc.T("scan.col_rec"), 20, 120));
            g.Columns.Add(Col(Loc.T("scan.col_status"), 14, 92));
            g.SelectionChanged += (s, e) => ShowDetail();
            return g;
        }

        static DataGridViewTextBoxColumn Col(string h, float w, int min)
        {
            var c = new DataGridViewTextBoxColumn
            {
                HeaderText = h,
                FillWeight = w,
                MinimumWidth = min,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            c.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            return c;
        }

        void PopulateAll()
        {
            filling = true;
            try
            {
                var arch = report != null ? (report.ArchMatch ?? HardwareDb.Match(report)) : new HardwareMatch();
                if (report != null && report.ArchMatch == null) report.ArchMatch = arch;

                lblArchHead.Text = Loc.F("scan.arch_head", arch.Cpu.Family, arch.Gpu.Family);
                string vramTxt = (report != null && report.MainGpu != null && report.MainGpu.VramMB > 0)
                    ? Util.Bytes(report.MainGpu.VramMB * 1048576L) : "?";
                string resTxt = report != null ? (report.Display.Width + "×" + report.Display.Height + " " + report.Display.Refresh + "Hz") : "";
                string texReasonKey;
                Lvl curTex = HardwareDb.PickTextureLevel(report, arch.Gpu, currentProfile, out texReasonKey);
                lblArchMeta.Text = string.Format("CPU: {0} ({1}C/{2}T)  ·  GPU: {3} ({4})  ·  {5}  ·  API: {6}",
                    report != null ? report.CpuName : "?",
                    report != null ? report.CpuCores : 0,
                    report != null ? report.CpuThreads : 0,
                    report != null && report.MainGpu != null ? report.MainGpu.Name : "?",
                    vramTxt, resTxt, arch.PreferredRenderer);
                lblArchReason.Text = Loc.F("scan.arch_desc",
                    GameOptimizer.ProfileRu(currentProfile),
                    LevelLabel(curTex),
                    Loc.T(texReasonKey),
                    Loc.T(arch.BalanceKey));
                badgeStrategy.Set(arch.StrategyTitle, arch.RecommendedProfile == Profile.Balanced || arch.RecommendedProfile == Profile.Quality ? PoeTheme.Ok : PoeTheme.Gold);

                bool diffRec = rebuildCallback != null && currentProfile != arch.RecommendedProfile;
                btnUseRec.Visible = diffRec;
                if (diffRec)
                    btnUseRec.Text = Loc.F("scan.use_rec", GameOptimizer.ProfileRu(arch.RecommendedProfile));

                // 1. OS tweaks grid
                gridOs.SuspendLayout();
                gridOs.Rows.Clear();
                foreach (var t in tweaks)
                {
                    string cat = string.IsNullOrEmpty(t.Category) ? "OS" : t.Category;
                    string delta = (!string.IsNullOrEmpty(t.CurrentValue) && !string.IsNullOrEmpty(t.TargetValue))
                        ? (t.AlreadyApplied ? t.CurrentValue : t.CurrentValue + " → " + t.TargetValue)
                        : "—";
                    string imp = string.IsNullOrEmpty(t.Impact) ? "—" : t.Impact;
                    string st;
                    Color stCol;
                    if (t.AlreadyApplied) { st = Loc.T("scan.st_ok"); stCol = PoeTheme.Ok; }
                    else if (!t.Available) { st = t.UnavailableReason; stCol = t.RequiresAdmin && report != null && !report.IsAdmin ? PoeTheme.Warn : PoeTheme.TextDisabled; }
                    else if (!t.Reversible) { st = Loc.T("tw.no_undo"); stCol = PoeTheme.Warn; }
                    else if (t.RebootRequired) { st = Loc.T("scan.st_reboot"); stCol = PoeTheme.Info; }
                    else if (t.RequiresAdmin) { st = Loc.T("tw.admin_ready"); stCol = PoeTheme.Ok; }
                    else { st = Loc.T("tw.ready"); stCol = PoeTheme.Ok; }

                    int i = gridOs.Rows.Add(t.Available && t.Recommended, cat, t.Title, delta, imp, st);
                    var row = gridOs.Rows[i];
                    row.Tag = t;
                    if (!t.Available)
                    {
                        row.Cells[0].ReadOnly = true;
                        row.DefaultCellStyle.ForeColor = PoeTheme.TextMuted;
                    }
                    else if (t.Recommended)
                    {
                        row.Cells[4].Style.ForeColor = PoeTheme.Gold;
                        row.Cells[4].Style.SelectionForeColor = PoeTheme.Gold;
                    }
                    row.Cells[5].Style.ForeColor = stCol;
                    row.Cells[5].Style.SelectionForeColor = stCol;
                }
                gridOs.ResumeLayout();
                gridOs.SyncScrollBar();
                if (gridOs.Rows.Count > 0) { gridOs.ClearSelection(); gridOs.Rows[0].Selected = true; }

                // 2. Game config grid
                gridGame.SuspendLayout();
                gridGame.Rows.Clear();
                if (plan != null && plan.Changes.Count > 0)
                {
                    foreach (var c in plan.Changes)
                    {
                        int i = gridGame.Rows.Add(c.Enabled, c.Title, c.OldValue + " → " + c.NewValue, c.Impact, c.Reason);
                        var row = gridGame.Rows[i];
                        row.Tag = c;
                        Color ic = (c.IsUpgrade || c.Impact.Contains("↑")) ? PoeTheme.Warn : c.Impact.Contains("↓↓↓") ? PoeTheme.Gold : PoeTheme.TextSecondary;
                        row.Cells[3].Style.ForeColor = ic;
                        row.Cells[3].Style.SelectionForeColor = ic;
                    }
                }
                else
                {
                    int i = gridGame.Rows.Add(false,
                        report != null && report.Game.ConfigExists ? Loc.T("chg.opt") : Loc.T("chg.no_cfg"),
                        "—", "—",
                        report != null && report.Game.ConfigExists ? Loc.T("chg.opt_desc") : Loc.T("chg.no_cfg_desc"));
                    gridGame.Rows[i].ReadOnly = true;
                    gridGame.Rows[i].DefaultCellStyle.ForeColor = PoeTheme.TextMuted;
                }
                gridGame.ResumeLayout();
                gridGame.SyncScrollBar();
                if (gridGame.Rows.Count > 0) { gridGame.ClearSelection(); gridGame.Rows[0].Selected = true; }

                // 3. Hardware / driver / BIOS checks grid
                gridChecks.SuspendLayout();
                gridChecks.Rows.Clear();
                foreach (var chk in arch.Checks)
                {
                    string st = chk.Level == Severity.Ok ? "OK"
                              : chk.Level == Severity.Critical ? Loc.T("cr.lvl_crit")
                              : chk.Level == Severity.Warning ? Loc.T("cr.lvl_warn")
                              : Loc.T("scan.st_info");
                    int i = gridChecks.Rows.Add(chk.Category, chk.Title, chk.Current, chk.Recommended, st);
                    var row = gridChecks.Rows[i];
                    row.Tag = chk;
                    Color sc = chk.Level == Severity.Ok ? PoeTheme.Ok
                             : chk.Level == Severity.Critical ? PoeTheme.Crit
                             : chk.Level == Severity.Warning ? PoeTheme.Warn
                             : PoeTheme.Info;
                    row.Cells[4].Style.ForeColor = sc;
                    row.Cells[4].Style.SelectionForeColor = sc;
                    row.Cells[4].Style.Font = PoeTheme.FontBodyBold;
                }
                gridChecks.ResumeLayout();
                gridChecks.SyncScrollBar();
                if (gridChecks.Rows.Count > 0) { gridChecks.ClearSelection(); gridChecks.Rows[0].Selected = true; }
            }
            finally
            {
                filling = false;
            }
            UpdateCounters();
            ShowDetail();
        }

        void SelectTab(int idx)
        {
            activeTab = idx;
            gridOs.Visible = idx == 0;
            gridGame.Visible = idx == 1;
            gridChecks.Visible = idx == 2;
            tabOs.ButtonStyle = idx == 0 ? PoeButtonStyle.Primary : PoeButtonStyle.Standard;
            tabGame.ButtonStyle = idx == 1 ? PoeButtonStyle.Primary : PoeButtonStyle.Standard;
            tabChecks.ButtonStyle = idx == 2 ? PoeButtonStyle.Primary : PoeButtonStyle.Standard;
            if (idx == 0) gridOs.SyncScrollBar();
            else if (idx == 1) gridGame.SyncScrollBar();
            else gridChecks.SyncScrollBar();
            ShowDetail();
        }

        void UpdateCounters()
        {
            int nOsSel = tweaks.Count(t => t.Available && t.Recommended);
            int nOsAvail = tweaks.Count(t => t.Available);
            int nGameSel = plan != null ? plan.Changes.Count(c => c.Enabled) : 0;
            int nGameTot = plan != null ? plan.Changes.Count : 0;
            var checks = (report != null && report.ArchMatch != null) ? report.ArchMatch.Checks : new List<SystemCheckItem>();
            int nWarn = checks.Count(c => c.Level == Severity.Warning || c.Level == Severity.Critical);
            int totalSel = nOsSel + nGameSel;

            tabOs.Text = Loc.F("scan.tab_os", nOsSel, nOsAvail);
            tabGame.Text = Loc.F("scan.tab_game", nGameSel, nGameTot);
            tabChecks.Text = nWarn > 0 ? Loc.F("scan.tab_chk_w", nWarn) : Loc.F("scan.tab_chk", checks.Count);

            lblSummary.Text = Loc.F("scan.summary", nOsSel, nGameSel, nWarn);
            btnApply.Text = previewOnlyMode
                ? (totalSel > 0 ? Loc.F("scan.btn_apply_n", totalSel) : Loc.T("scan.btn_apply"))
                : Loc.F("scan.btn_apply_n", totalSel);
            btnApply.Enabled = totalSel > 0;
        }

        void ShowDetail()
        {
            detailBox.Clear();
            if (activeTab == 0 && gridOs.SelectedRows.Count > 0)
            {
                var t = gridOs.SelectedRows[0].Tag as Tweak;
                if (t == null) return;
                detailBox.Append(t.Title, PoeTheme.Gold, PoeTheme.FontSmallBold);
                string meta = "";
                if (!string.IsNullOrEmpty(t.Risk)) meta += "  [" + t.Risk + "]";
                if (t.RebootRequired) meta += "  [" + Loc.T("scan.st_reboot") + "]";
                if (meta.Length > 0) detailBox.Append(meta, t.RebootRequired ? PoeTheme.Info : PoeTheme.Ok, PoeTheme.FontBadge);
                detailBox.Append("\n" + t.Description, PoeTheme.TextSecondary, PoeTheme.FontSmall);
                if (!t.Available && !t.AlreadyApplied && !string.IsNullOrEmpty(t.UnavailableReason))
                    detailBox.Append("\n" + t.UnavailableReason, PoeTheme.Warn, PoeTheme.FontSmallBold);
            }
            else if (activeTab == 1 && gridGame.SelectedRows.Count > 0)
            {
                var c = gridGame.SelectedRows[0].Tag as PlannedChange;
                if (c == null) return;
                detailBox.Append(c.Title + "  (" + c.Key + ": " + c.OldValue + " → " + c.NewValue + ")\n", PoeTheme.Gold, PoeTheme.FontSmallBold);
                detailBox.Append(c.Reason, PoeTheme.TextSecondary, PoeTheme.FontSmall);
            }
            else if (activeTab == 2 && gridChecks.SelectedRows.Count > 0)
            {
                var chk = gridChecks.SelectedRows[0].Tag as SystemCheckItem;
                if (chk == null) return;
                detailBox.Append(chk.Title + "  —  " + chk.Current + " → " + chk.Recommended + "\n", PoeTheme.Gold, PoeTheme.FontSmallBold);
                detailBox.Append(chk.ActionNote, PoeTheme.TextSecondary, PoeTheme.FontSmall);
            }
            detailBox.ScrollToTop();
        }

        void ApplyRecommendedProfile()
        {
            if (rebuildCallback == null || report == null) return;
            var arch = report.ArchMatch ?? HardwareDb.Match(report);
            currentProfile = arch.RecommendedProfile;
            var rebuilt = rebuildCallback(currentProfile);
            if (rebuilt != null)
            {
                plan = rebuilt.Item1;
                tweaks = rebuilt.Item2 ?? new List<Tweak>();
                ProfileSwitched = true;
                PopulateAll();
            }
        }

        void ResetToRecommended()
        {
            if (rebuildCallback != null)
            {
                var rebuilt = rebuildCallback(currentProfile);
                if (rebuilt != null)
                {
                    plan = rebuilt.Item1;
                    tweaks = rebuilt.Item2 ?? new List<Tweak>();
                    PopulateAll();
                    return;
                }
            }
            foreach (var t in tweaks) t.Recommended = t.Available && t.Reversible && t.DefaultRecommended;
            if (plan != null) foreach (var c in plan.Changes) c.Enabled = true;
            PopulateAll();
        }

        static string LevelLabel(Lvl lvl)
        {
            switch (lvl)
            {
                case Lvl.Off: return Loc.T("lvl.off");
                case Lvl.Low: return Loc.T("lvl.low");
                case Lvl.Medium: return Loc.T("lvl.med");
                default: return Loc.T("lvl.high");
            }
        }
    }
}

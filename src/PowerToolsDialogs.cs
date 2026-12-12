using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Poe2Optimizer
{
    // =========================================================================
    // Диалог настройки Анти-фриза загрузок (CPU Affinity & Priority)
    // =========================================================================
    public sealed class AffinityDialog : Form
    {
        readonly AffinitySettings settings;
        readonly int logicalCount;
        readonly PoeCheckBox cbEnable, cbPrio, cbWatch, cbTray;
        readonly PoeRadioButton rbSkip2, rbFirstN;
        readonly NumericUpDown numFirstN;
        readonly Label lblPreview, lblStatus;
        readonly PoeButton btnApplyNow;

        public AffinityDialog(AffinitySettings current)
        {
            settings = current ?? new AffinitySettings();
            logicalCount = AffinityGuard.SupportedLogicalCount();

            Text = Loc.T("af.title");
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = PoeTheme.BgCanvas;
            ForeColor = PoeTheme.TextPrimary;
            Font = PoeTheme.FontBody;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(540, 412);
            var ico = PoeTheme.LoadAppIcon();
            if (ico != null) Icon = ico;

            int pad = 18, y = 16, innerW = ClientSize.Width - pad * 2;
            Controls.Add(new Label
            {
                Text = Loc.T("af.head"),
                Font = PoeTheme.FontSection,
                ForeColor = PoeTheme.Gold,
                Location = new Point(pad, y),
                Size = new Size(innerW, 20)
            });
            y += 24;

            Controls.Add(new Label
            {
                Text = Loc.T("af.desc"),
                Font = PoeTheme.FontSmall,
                ForeColor = PoeTheme.TextMuted,
                Location = new Point(pad, y),
                Size = new Size(innerW, 42)
            });
            y += 48;

            cbEnable = new PoeCheckBox(Loc.T("af.cb_enable"), settings.Enabled)
            {
                Location = new Point(pad, y),
                BackColor = PoeTheme.BgCanvas
            };
            cbEnable.CheckedChanged += (s, e) => SyncState();
            Controls.Add(cbEnable);
            y += cbEnable.Height + 12;

            var modeBox = new Panel
            {
                Location = new Point(pad, y),
                Size = new Size(innerW, 92),
                BackColor = PoeTheme.BgSurface
            };
            modeBox.Paint += (s, e) =>
            {
                using (var p = new Pen(PoeTheme.BorderSubtle, 1f))
                    e.Graphics.DrawRectangle(p, 0, 0, modeBox.Width - 1, modeBox.Height - 1);
            };
            rbSkip2 = new PoeRadioButton(Loc.T("af.mode_skip2"), settings.Mode == AffinityMode.SkipFirstTwo)
            {
                Location = new Point(12, 12),
                BackColor = PoeTheme.BgSurface
            };
            rbSkip2.CheckedChanged += (s, e) => SyncState();

            rbFirstN = new PoeRadioButton(Loc.T("af.mode_firstn"), settings.Mode == AffinityMode.FirstN)
            {
                Location = new Point(12, 42),
                BackColor = PoeTheme.BgSurface
            };
            rbFirstN.CheckedChanged += (s, e) => SyncState();

            int maxN = Math.Max(4, logicalCount);
            int curN = Math.Max(4, Math.Min(maxN, settings.FirstNCount));
            numFirstN = new NumericUpDown
            {
                Minimum = 4,
                Maximum = maxN,
                Value = curN,
                Width = 62,
                Location = new Point(rbFirstN.Right + 10, 41),
                BackColor = PoeTheme.BgInput,
                ForeColor = PoeTheme.Gold,
                BorderStyle = BorderStyle.FixedSingle,
                Font = PoeTheme.FontBodyBold
            };
            numFirstN.ValueChanged += (s, e) => UpdatePreview();

            lblPreview = new Label
            {
                Location = new Point(12, 68),
                Size = new Size(innerW - 24, 18),
                Font = PoeTheme.FontMonoSmall,
                ForeColor = PoeTheme.GoldSoft,
                BackColor = PoeTheme.BgSurface
            };
            modeBox.Controls.AddRange(new Control[] { rbSkip2, rbFirstN, numFirstN, lblPreview });
            Controls.Add(modeBox);
            y += modeBox.Height + 12;

            cbPrio = new PoeCheckBox(Loc.T("af.cb_prio"), settings.AboveNormalPriority)
            {
                Location = new Point(pad, y),
                BackColor = PoeTheme.BgCanvas
            };
            Controls.Add(cbPrio);
            y += cbPrio.Height + 8;

            cbWatch = new PoeCheckBox(Loc.T("af.cb_watch"), settings.BackgroundWatch)
            {
                Location = new Point(pad, y),
                BackColor = PoeTheme.BgCanvas
            };
            cbWatch.CheckedChanged += (s, e) => SyncState();
            Controls.Add(cbWatch);
            y += cbWatch.Height + 8;

            cbTray = new PoeCheckBox(Loc.T("af.cb_tray"), settings.MinimizeToTray)
            {
                Location = new Point(pad + 20, y),
                BackColor = PoeTheme.BgCanvas
            };
            Controls.Add(cbTray);
            y += cbTray.Height + 12;

            lblStatus = new Label
            {
                Location = new Point(pad, y),
                Size = new Size(innerW, 20),
                Font = PoeTheme.FontSmall,
                ForeColor = PoeTheme.TextMuted,
                Text = Loc.T("af.safe_note")
            };
            Controls.Add(lblStatus);
            y += 28;

            btnApplyNow = new PoeButton { Text = Loc.T("af.apply_now"), ButtonStyle = PoeButtonStyle.Standard, Location = new Point(pad, y) };
            btnApplyNow.Click += (s, e) => ApplyNow();

            var btnCancel = new PoeButton { Text = Loc.T("ac.cancel"), ButtonStyle = PoeButtonStyle.Standard };
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            var btnSave = new PoeButton { Text = Loc.T("af.save"), ButtonStyle = PoeButtonStyle.Primary };
            btnSave.Click += (s, e) =>
            {
                WriteTo(settings);
                settings.Save();
                AffinityGuard.ResetTracked();
                DialogResult = DialogResult.OK;
                Close();
            };

            btnCancel.Location = new Point(pad + innerW - btnCancel.Width, y);
            btnSave.Location = new Point(btnCancel.Left - 8 - btnSave.Width, y);
            Controls.AddRange(new Control[] { btnApplyNow, btnSave, btnCancel });
            ClientSize = new Size(ClientSize.Width, y + btnCancel.Height + 16);

            SyncState();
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

        void WriteTo(AffinitySettings target)
        {
            target.Enabled = cbEnable.Checked;
            target.Mode = rbFirstN.Checked ? AffinityMode.FirstN : AffinityMode.SkipFirstTwo;
            target.FirstNCount = (int)numFirstN.Value;
            target.AboveNormalPriority = cbPrio.Checked;
            target.BackgroundWatch = cbWatch.Checked;
            target.MinimizeToTray = cbWatch.Checked && cbTray.Checked;
        }

        void SyncState()
        {
            bool on = cbEnable.Checked;
            rbSkip2.Enabled = on && logicalCount >= 6;
            if (logicalCount < 6 && rbSkip2.Checked) rbFirstN.Checked = true;
            rbFirstN.Enabled = on;
            numFirstN.Enabled = on && rbFirstN.Checked;
            cbPrio.Enabled = on;
            cbWatch.Enabled = on;
            cbTray.Enabled = on && cbWatch.Checked;
            btnApplyNow.Enabled = GameLocator.IsGameRunning();
            UpdatePreview();
        }

        void UpdatePreview()
        {
            var tmp = new AffinitySettings();
            WriteTo(tmp);
            lblPreview.Text = Loc.F("af.preview", AffinityGuard.DescribeMask(tmp, logicalCount), logicalCount);
        }

        void ApplyNow()
        {
            var tmp = new AffinitySettings();
            WriteTo(tmp);
            var res = AffinityGuard.ApplyToRunning(tmp, true);
            if (res.AppliedCount > 0)
            {
                lblStatus.ForeColor = PoeTheme.Ok;
                lblStatus.Text = Loc.F("af.applied_ok", res.MaskLabel);
            }
            else if (res.FoundCount == 0)
            {
                lblStatus.ForeColor = PoeTheme.Warn;
                lblStatus.Text = Loc.T("af.not_running");
            }
            else
            {
                lblStatus.ForeColor = PoeTheme.Crit;
                lblStatus.Text = Loc.F("af.applied_err", res.Error);
            }
        }
    }

    // =========================================================================
    // Диалог разбора вылетов и дисконнектов по Client.txt
    // =========================================================================
    public sealed class CrashAnalyzerDialog : Form
    {
        readonly SystemReport report;
        readonly PoeDataGridView grid;
        readonly PoeLogView details;
        readonly Label lblSummary;
        readonly PoeButton btnRange, btnAction, btnActionCache, btnOpenLog, btnRescan;
        int daysWindow = 7;
        string currentLogPath = "";
        CrashAction selectedAction = CrashAction.None;

        public CrashAction RequestedAction { get; private set; }

        public CrashAnalyzerDialog(SystemReport r)
        {
            report = r;
            Text = Loc.T("cr.title");
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = PoeTheme.BgCanvas;
            ForeColor = PoeTheme.TextPrimary;
            Font = PoeTheme.FontBody;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(840, 510);
            MinimumSize = new Size(660, 380);
            var ico = PoeTheme.LoadAppIcon();
            if (ico != null) Icon = ico;

            var top = new Panel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(18, 12, 18, 6), BackColor = PoeTheme.BgHeader };
            top.Controls.Add(new Label { Text = Loc.T("cr.title"), Font = PoeTheme.FontDialogTitle, ForeColor = PoeTheme.TextPrimary, Dock = DockStyle.Top, Height = 23, AutoEllipsis = true });
            lblSummary = new Label { Text = Loc.T("cr.scanning"), Font = PoeTheme.FontSmall, ForeColor = PoeTheme.TextMuted, Dock = DockStyle.Fill, AutoEllipsis = true };
            top.Controls.Add(lblSummary);
            lblSummary.BringToFront();

            var bot = new Panel { Dock = DockStyle.Bottom, Height = 48, Padding = new Padding(16, 8, 16, 8), BackColor = PoeTheme.BgHeader };
            btnRange = new PoeButton { Text = Loc.T("cr.range_7"), ButtonStyle = PoeButtonStyle.Standard, Dock = DockStyle.Left };
            btnRange.Click += async (s, e) =>
            {
                daysWindow = daysWindow == 7 ? 0 : 7;
                btnRange.Text = daysWindow == 7 ? Loc.T("cr.range_7") : Loc.T("cr.range_all");
                await RunScan();
            };
            var spL1 = new Panel { Dock = DockStyle.Left, Width = 8, BackColor = Color.Transparent };
            btnOpenLog = new PoeButton { Text = Loc.T("cr.open_log"), ButtonStyle = PoeButtonStyle.Standard, Dock = DockStyle.Left, Enabled = false };
            btnOpenLog.Click += (s, e) =>
            {
                if (!string.IsNullOrEmpty(currentLogPath) && File.Exists(currentLogPath))
                    try { Process.Start(new ProcessStartInfo(currentLogPath) { UseShellExecute = true }); } catch { }
            };
            var spL2 = new Panel { Dock = DockStyle.Left, Width = 8, BackColor = Color.Transparent };
            btnRescan = new PoeButton { Text = Loc.T("btn.refresh"), ButtonStyle = PoeButtonStyle.Standard, Dock = DockStyle.Left };
            btnRescan.Click += async (s, e) => await RunScan();

            var btnClose = new PoeButton { Text = Loc.T("drv.close"), ButtonStyle = PoeButtonStyle.Standard, Dock = DockStyle.Right };
            btnClose.Click += (s, e) => Close();
            var spR = new Panel { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };
            btnAction = new PoeButton { Text = "", ButtonStyle = PoeButtonStyle.Primary, Dock = DockStyle.Right, Visible = false };
            btnAction.Click += (s, e) =>
            {
                RequestedAction = selectedAction;
                DialogResult = DialogResult.OK;
                Close();
            };
            var spR2 = new Panel { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };
            btnActionCache = new PoeButton { Text = Loc.T("cr.go_cache"), ButtonStyle = PoeButtonStyle.Standard, Dock = DockStyle.Right, Visible = false };
            btnActionCache.Click += (s, e) =>
            {
                RequestedAction = CrashAction.OpenCache;
                DialogResult = DialogResult.OK;
                Close();
            };

            bot.Controls.AddRange(new Control[] { btnActionCache, spR2, btnAction, spR, btnClose, btnRescan, spL2, btnOpenLog, spL1, btnRange });

            grid = new PoeDataGridView { Dock = DockStyle.Fill, ReadOnly = true };
            PoeTheme.StyleGrid(grid);
            grid.Columns.Add(Col(Loc.T("cr.col_type"), 48, 220));
            grid.Columns.Add(Col(Loc.T("cr.col_cnt"), 12, 70));
            grid.Columns.Add(Col(Loc.T("cr.col_last"), 24, 136));
            grid.Columns.Add(Col(Loc.T("cr.col_lvl"), 16, 92));
            grid.SelectionChanged += (s, e) => ShowSelected();

            var cardGrid = new PoeCard("", flush: true) { Dock = DockStyle.Fill };
            cardGrid.Body.Controls.Add(grid);

            var cardDet = new PoeCard(Loc.T("cr.det_head"), flush: true) { Dock = DockStyle.Bottom, Height = 148 };
            details = new PoeLogView(PoeTheme.FontBody, 14, 10) { Dock = DockStyle.Fill };
            cardDet.Body.Controls.Add(details);

            grid.RowTemplate.MinimumHeight = 34;
            var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 10, 14, 10), BackColor = PoeTheme.BgCanvas };
            host.Controls.Add(cardGrid);
            host.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 10, BackColor = Color.Transparent });
            host.Controls.Add(cardDet);

            Controls.Add(host);
            Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = PoeTheme.BorderSubtle });
            Controls.Add(top);
            Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = PoeTheme.BorderSubtle });
            Controls.Add(bot);

            Shown += async (s, e) => await RunScan();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            PoeTheme.ApplyDarkTitleBar(Handle);
        }

        static DataGridViewTextBoxColumn Col(string h, float w, int min)
        {
            return new DataGridViewTextBoxColumn { HeaderText = h, FillWeight = w, MinimumWidth = min, SortMode = DataGridViewColumnSortMode.NotSortable };
        }

        async Task RunScan()
        {
            btnRange.Enabled = false;
            btnRescan.Enabled = false;
            grid.Rows.Clear();
            details.Clear();
            btnAction.Visible = false;
            btnActionCache.Visible = false;
            lblSummary.ForeColor = PoeTheme.GoldSoft;
            lblSummary.Text = Loc.T("cr.scanning");

            int win = daysWindow;
            var res = await Task.Run(() => CrashAnalyzer.Analyze(report, win, 16));
            if (IsDisposed || Disposing) return;

            currentLogPath = res.LogPath;
            btnOpenLog.Enabled = !string.IsNullOrEmpty(currentLogPath) && File.Exists(currentLogPath);
            btnRange.Enabled = true;
            btnRescan.Enabled = true;

            if (!string.IsNullOrEmpty(res.Error))
            {
                lblSummary.ForeColor = PoeTheme.Warn;
                lblSummary.Text = res.Error;
                details.SetPlainText(res.Error, PoeTheme.TextMuted);
                return;
            }

            if (res.Entries.Count == 0)
            {
                lblSummary.ForeColor = PoeTheme.Ok;
                lblSummary.Text = Loc.F("cr.clean", Util.Bytes(res.ScannedBytes), win > 0 ? Loc.T("cr.win_7") : Loc.T("cr.win_all"));
                details.SetPlainText(Loc.T("cr.clean_desc"), PoeTheme.Ok);
                return;
            }

            lblSummary.ForeColor = res.Entries.Any(x => x.Level == Severity.Critical) ? PoeTheme.Crit : PoeTheme.Warn;
            lblSummary.Text = Loc.F("cr.found", res.TotalEvents, res.Entries.Count, Util.Bytes(res.ScannedBytes));

            foreach (var it in res.Entries)
            {
                string last = it.LastSeen.HasValue ? it.LastSeen.Value.ToString("dd.MM.yyyy HH:mm") : "—";
                string lvl = it.Level == Severity.Critical ? Loc.T("cr.lvl_crit") : Loc.T("cr.lvl_warn");
                int idx = grid.Rows.Add(it.Title, it.Count + "×", last, lvl);
                var row = grid.Rows[idx];
                row.Tag = it;
                Color c = it.Level == Severity.Critical ? PoeTheme.Crit : PoeTheme.Warn;
                row.Cells[3].Style.ForeColor = c;
                row.Cells[3].Style.SelectionForeColor = c;
                row.Cells[3].Style.Font = PoeTheme.FontSmallBold;
            }
            if (grid.Rows.Count > 0) { grid.Rows[0].Selected = true; ShowSelected(); }
        }

        void ShowSelected()
        {
            var it = grid.SelectedRows.Count > 0 ? grid.SelectedRows[0].Tag as CrashEntry : null;
            details.Clear();
            selectedAction = CrashAction.None;
            btnAction.Visible = false;
            if (it == null) return;

            details.Append(it.Advice + "\n\n", PoeTheme.TextPrimary, PoeTheme.FontBody);
            if (!string.IsNullOrEmpty(it.SampleLine))
                details.Append(it.SampleLine, PoeTheme.TextMuted, PoeTheme.FontMonoSmall);

            selectedAction = it.Action;
            btnActionCache.Visible = false;
            if (selectedAction == CrashAction.OpenPing) { btnAction.Text = Loc.T("cr.go_ping"); btnAction.Visible = true; }
            else if (selectedAction == CrashAction.OpenOptimize)
            {
                btnAction.Text = Loc.T("cr.go_opt");
                btnAction.Visible = true;
                btnActionCache.Visible = it.Key == "dxgi" || it.Key == "vulkan";
            }
            else if (selectedAction == CrashAction.OpenCache) { btnAction.Text = Loc.T("cr.go_cache"); btnAction.Visible = true; }
        }
    }

    // =========================================================================
    // Диалог предпросмотра, копирования и сохранения PNG-карточки ПК
    // =========================================================================
    public sealed class ShareCardDialog : Form
    {
        readonly Bitmap cardBmp;
        readonly Label lblCopied;

        public ShareCardDialog(Bitmap bmp, bool autoCopy)
        {
            cardBmp = bmp;
            Text = Loc.T("shr.title");
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = PoeTheme.BgCanvas;
            ForeColor = PoeTheme.TextPrimary;
            Font = PoeTheme.FontBody;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(908, 522);
            var ico = PoeTheme.LoadAppIcon();
            if (ico != null) Icon = ico;

            var pic = new PictureBox
            {
                Image = cardBmp,
                SizeMode = PictureBoxSizeMode.Zoom,
                Dock = DockStyle.Fill,
                BackColor = PoeTheme.BgCanvas
            };
            var picHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 12, 14, 6), BackColor = PoeTheme.BgCanvas };
            picHost.Controls.Add(pic);

            var bot = new Panel { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(14, 9, 14, 9), BackColor = PoeTheme.BgHeader };
            lblCopied = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Font = PoeTheme.FontSmallBold,
                ForeColor = PoeTheme.Ok,
                Text = ""
            };

            var btnClose = new PoeButton { Text = Loc.T("drv.close"), ButtonStyle = PoeButtonStyle.Standard, Dock = DockStyle.Right };
            btnClose.Click += (s, e) => Close();
            var sp1 = new Panel { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };
            var btnSave = new PoeButton { Text = Loc.T("shr.save_png"), ButtonStyle = PoeButtonStyle.Standard, Dock = DockStyle.Right };
            btnSave.Click += (s, e) => SavePng();
            var sp2 = new Panel { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };
            var btnCopy = new PoeButton { Text = Loc.T("shr.copy"), ButtonStyle = PoeButtonStyle.Primary, Dock = DockStyle.Right };
            btnCopy.Click += (s, e) => CopyToClipboard();

            bot.Controls.Add(lblCopied);
            bot.Controls.Add(btnCopy);
            bot.Controls.Add(sp2);
            bot.Controls.Add(btnSave);
            bot.Controls.Add(sp1);
            bot.Controls.Add(btnClose);

            Controls.Add(picHost);
            Controls.Add(bot);

            if (autoCopy) CopyToClipboard();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            PoeTheme.ApplyDarkTitleBar(Handle);
        }

        void CopyToClipboard()
        {
            try
            {
                Clipboard.SetImage(cardBmp);
                lblCopied.ForeColor = PoeTheme.Ok;
                lblCopied.Text = Loc.T("shr.copied");
            }
            catch (Exception ex)
            {
                lblCopied.ForeColor = PoeTheme.Warn;
                lblCopied.Text = ex.Message;
            }
        }

        void SavePng()
        {
            using (var sfd = new SaveFileDialog
            {
                Filter = "PNG Image (*.png)|*.png",
                FileName = "POE2_PC_Card_" + DateTime.Now.ToString("yyyy-MM-dd") + ".png"
            })
            {
                if (sfd.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    cardBmp.Save(sfd.FileName, ImageFormat.Png);
                    lblCopied.ForeColor = PoeTheme.Ok;
                    lblCopied.Text = Loc.F("shr.saved", Path.GetFileName(sfd.FileName));
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && cardBmp != null) cardBmp.Dispose();
            base.Dispose(disposing);
        }
    }

    // =========================================================================
    // Диалог аудитора лут-фильтров (.filter)
    // =========================================================================
    public sealed class LootFilterDialog : Form
    {
        readonly SystemReport report;
        readonly PoeDataGridView grid;
        readonly PoeLogView details;
        readonly Label lblSummary;
        readonly PoeCheckBox cbBackup;
        readonly PoeButton btnBackupNow;
        LootFilterReport current;

        public LootFilterDialog(SystemReport r)
        {
            report = r;
            Text = Loc.T("flt.title");
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = PoeTheme.BgCanvas;
            ForeColor = PoeTheme.TextPrimary;
            Font = PoeTheme.FontBody;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(840, 510);
            MinimumSize = new Size(660, 380);
            var ico = PoeTheme.LoadAppIcon();
            if (ico != null) Icon = ico;

            var top = new Panel { Dock = DockStyle.Top, Height = 64, Padding = new Padding(18, 12, 18, 6), BackColor = PoeTheme.BgHeader };
            top.Controls.Add(new Label { Text = Loc.T("flt.title"), Font = PoeTheme.FontDialogTitle, ForeColor = PoeTheme.TextPrimary, Dock = DockStyle.Top, Height = 23, AutoEllipsis = true });
            lblSummary = new Label { Text = "...", Font = PoeTheme.FontSmall, ForeColor = PoeTheme.TextMuted, Dock = DockStyle.Fill, AutoEllipsis = true };
            top.Controls.Add(lblSummary);
            lblSummary.BringToFront();

            var bot = new Panel { Dock = DockStyle.Bottom, Height = 82, Padding = new Padding(16, 6, 16, 9), BackColor = PoeTheme.BgHeader };
            cbBackup = new PoeCheckBox(Loc.T("flt.cb_backup"), LootFilterAuditor.IncludeInBackup)
            {
                Dock = DockStyle.Top,
                BackColor = PoeTheme.BgHeader
            };
            cbBackup.CheckedChanged += (s, e) => LootFilterAuditor.IncludeInBackup = cbBackup.Checked;

            var btnRow = new Panel { Dock = DockStyle.Bottom, Height = 36, BackColor = Color.Transparent };
            var btnOpen = new PoeButton { Text = Loc.T("btn.opendir"), ButtonStyle = PoeButtonStyle.Standard, Dock = DockStyle.Left };
            btnOpen.Click += (s, e) =>
            {
                string dir = current != null ? current.Directory : LootFilterAuditor.GetFilterDir(report);
                if (Directory.Exists(dir)) Process.Start("explorer.exe", "\"" + dir + "\"");
            };
            var sp1 = new Panel { Dock = DockStyle.Left, Width = 8, BackColor = Color.Transparent };
            btnBackupNow = new PoeButton { Text = Loc.T("flt.backup_now"), ButtonStyle = PoeButtonStyle.Standard, Dock = DockStyle.Left };
            btnBackupNow.Click += (s, e) => BackupNow();
            var sp2 = new Panel { Dock = DockStyle.Left, Width = 8, BackColor = Color.Transparent };
            var btnRefresh = new PoeButton { Text = Loc.T("btn.refresh"), ButtonStyle = PoeButtonStyle.Standard, Dock = DockStyle.Left };
            btnRefresh.Click += (s, e) => LoadFilters();

            var btnClose = new PoeButton { Text = Loc.T("drv.close"), ButtonStyle = PoeButtonStyle.Primary, Dock = DockStyle.Right };
            btnClose.Click += (s, e) => Close();

            btnRow.Controls.AddRange(new Control[] { btnClose, btnRefresh, sp2, btnBackupNow, sp1, btnOpen });
            bot.Controls.Add(cbBackup);
            bot.Controls.Add(btnRow);

            grid = new PoeDataGridView { Dock = DockStyle.Fill, ReadOnly = true };
            PoeTheme.StyleGrid(grid);
            grid.Columns.Add(Col(Loc.T("flt.col_name"), 38, 190));
            grid.Columns.Add(Col(Loc.T("flt.col_size"), 12, 74));
            grid.Columns.Add(Col(Loc.T("flt.col_date"), 16, 100));
            grid.Columns.Add(Col(Loc.T("flt.col_snd"), 10, 62));
            grid.Columns.Add(Col(Loc.T("flt.col_st"), 24, 135));
            grid.SelectionChanged += (s, e) => ShowSelected();

            var cardGrid = new PoeCard("", flush: true) { Dock = DockStyle.Fill };
            cardGrid.Body.Controls.Add(grid);

            var cardDet = new PoeCard(Loc.T("flt.det_head"), flush: true) { Dock = DockStyle.Bottom, Height = 128 };
            details = new PoeLogView(PoeTheme.FontMonoSmall, 14, 10) { Dock = DockStyle.Fill };
            cardDet.Body.Controls.Add(details);

            var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 10, 14, 10), BackColor = PoeTheme.BgCanvas };
            host.Controls.Add(cardGrid);
            host.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 10, BackColor = Color.Transparent });
            host.Controls.Add(cardDet);

            grid.RowTemplate.MinimumHeight = 34;
            Controls.Add(host);
            Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = PoeTheme.BorderSubtle });
            Controls.Add(top);
            Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = PoeTheme.BorderSubtle });
            Controls.Add(bot);

            LoadFilters();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            PoeTheme.ApplyDarkTitleBar(Handle);
        }

        static DataGridViewTextBoxColumn Col(string h, float w, int min)
        {
            return new DataGridViewTextBoxColumn { HeaderText = h, FillWeight = w, MinimumWidth = min, SortMode = DataGridViewColumnSortMode.NotSortable };
        }

        void LoadFilters()
        {
            grid.Rows.Clear();
            details.Clear();
            current = LootFilterAuditor.Scan(report);
            btnBackupNow.Enabled = current.Items.Count > 0;

            if (current.Items.Count == 0)
            {
                lblSummary.ForeColor = PoeTheme.TextMuted;
                lblSummary.Text = Loc.F("flt.empty", current.Directory);
                details.SetPlainText(Loc.T("flt.empty_hint"), PoeTheme.TextMuted);
                return;
            }

            if (current.BrokenCount > 0)
            {
                lblSummary.ForeColor = PoeTheme.Crit;
                lblSummary.Text = Loc.F("flt.sum_bad", current.Items.Count, current.BrokenCount, current.TotalMissingSounds);
            }
            else if (current.OldCount > 0)
            {
                lblSummary.ForeColor = PoeTheme.Warn;
                lblSummary.Text = Loc.F("flt.sum_old", current.Items.Count, current.OldCount);
            }
            else
            {
                lblSummary.ForeColor = PoeTheme.Ok;
                lblSummary.Text = Loc.F("flt.sum_ok", current.Items.Count);
            }

            foreach (var it in current.Items)
            {
                int idx = grid.Rows.Add(it.FileName, Util.Bytes(it.Bytes), it.LastWrite.ToString("dd.MM.yyyy"), it.SoundRefs.ToString(), it.StatusText);
                var row = grid.Rows[idx];
                row.Tag = it;
                Color c = it.Status == Severity.Critical ? PoeTheme.Crit : it.Status == Severity.Warning ? PoeTheme.Warn : PoeTheme.Ok;
                row.Cells[4].Style.ForeColor = c;
                row.Cells[4].Style.SelectionForeColor = c;
                row.Cells[4].Style.Font = PoeTheme.FontSmallBold;
            }
            if (grid.Rows.Count > 0) { grid.Rows[0].Selected = true; ShowSelected(); }
        }

        void ShowSelected()
        {
            var it = grid.SelectedRows.Count > 0 ? grid.SelectedRows[0].Tag as LootFilterItem : null;
            details.Clear();
            if (it == null) return;
            if (it.MissingSounds.Count > 0)
            {
                details.Append(Loc.T("flt.miss_hdr") + "\n", PoeTheme.Crit, PoeTheme.FontSmallBold);
                foreach (var s in it.MissingSounds)
                    details.Append("  • " + s + "\n", PoeTheme.TextPrimary, PoeTheme.FontMonoSmall);
            }
            else if (it.SoundRefs > 0)
            {
                details.SetPlainText(Loc.F("flt.all_snd_ok", it.SoundRefs), PoeTheme.Ok);
            }
            else
            {
                details.SetPlainText(Loc.T("flt.no_snd"), PoeTheme.TextMuted);
            }
        }

        void BackupNow()
        {
            string cfgPath = report != null && report.Game != null ? report.Game.ConfigPath : Path.Combine(LootFilterAuditor.GetFilterDir(report), "poe2_production_Config.ini");
            string dir;
            int cnt;
            if (Engine.BackupFiltersOnly(cfgPath, out dir, out cnt))
                MessageBox.Show(this, Loc.F("flt.bak_ok", cnt, dir), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            else
                MessageBox.Show(this, Loc.T("flt.bak_none"), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}

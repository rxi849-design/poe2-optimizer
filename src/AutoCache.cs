using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace Poe2Optimizer
{
    public enum AutoCacheMode
    {
        SizeLimit,
        IntervalDays,
        OnPatch,
        Always
    }

    public enum AutoCacheTrigger
    {
        AppStart,
        BeforeGameLaunch,
        AfterGameExit,
        ManualCheck
    }

    public sealed class AutoCacheSettings
    {
        public bool Enabled;
        public AutoCacheMode Mode = AutoCacheMode.SizeLimit;
        public int MaxSizeGB = 4;
        public int IntervalDays = 14;
        public bool IncludeNvidia;
        public bool OnAppStart = true;
        public bool BeforeGameLaunch = true;
        public bool AfterGameExit;
        public DateTime LastCleanedUtc = DateTime.MinValue;
        public long LastFreedBytes;
        public string LastGameStamp = "";

        static string SettingsPath { get { return Path.Combine(Util.AppDataRoot, "autocache.ini"); } }

        public static AutoCacheSettings Load()
        {
            var s = new AutoCacheSettings();
            try
            {
                if (!File.Exists(SettingsPath)) return s;
                var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var ln in File.ReadAllLines(SettingsPath, Encoding.UTF8))
                {
                    int eq = ln.IndexOf('=');
                    if (eq > 0) d[ln.Substring(0, eq).Trim()] = ln.Substring(eq + 1).Trim();
                }
                s.Enabled = ParseBool(d, "Enabled", false);
                AutoCacheMode mode;
                string mv;
                if (d.TryGetValue("Mode", out mv) && Enum.TryParse(mv, true, out mode)) s.Mode = mode;
                s.MaxSizeGB = ClampInt(ParseInt(d, "MaxSizeGB", 4), 1, 64);
                s.IntervalDays = ClampInt(ParseInt(d, "IntervalDays", 14), 1, 180);
                s.IncludeNvidia = ParseBool(d, "IncludeNvidia", false);
                s.OnAppStart = ParseBool(d, "OnAppStart", true);
                s.BeforeGameLaunch = ParseBool(d, "BeforeGameLaunch", true);
                s.AfterGameExit = ParseBool(d, "AfterGameExit", false);
                string dtStr;
                DateTime dt;
                if (d.TryGetValue("LastCleanedUtc", out dtStr) &&
                    DateTime.TryParse(dtStr, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out dt))
                    s.LastCleanedUtc = dt.ToUniversalTime();
                string fbStr;
                long fb;
                if (d.TryGetValue("LastFreedBytes", out fbStr) &&
                    long.TryParse(fbStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out fb) && fb >= 0)
                    s.LastFreedBytes = fb;
                string gs;
                if (d.TryGetValue("LastGameStamp", out gs)) s.LastGameStamp = gs;
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Util.AppDataRoot);
                var ci = CultureInfo.InvariantCulture;
                var lines = new[]
                {
                    "Enabled=" + (Enabled ? "true" : "false"),
                    "Mode=" + Mode,
                    "MaxSizeGB=" + MaxSizeGB.ToString(ci),
                    "IntervalDays=" + IntervalDays.ToString(ci),
                    "IncludeNvidia=" + (IncludeNvidia ? "true" : "false"),
                    "OnAppStart=" + (OnAppStart ? "true" : "false"),
                    "BeforeGameLaunch=" + (BeforeGameLaunch ? "true" : "false"),
                    "AfterGameExit=" + (AfterGameExit ? "true" : "false"),
                    "LastCleanedUtc=" + (LastCleanedUtc == DateTime.MinValue ? "" : LastCleanedUtc.ToString("o", ci)),
                    "LastFreedBytes=" + LastFreedBytes.ToString(ci),
                    "LastGameStamp=" + (LastGameStamp ?? "")
                };
                File.WriteAllLines(SettingsPath, lines, Encoding.UTF8);
            }
            catch { }
        }

        static bool ParseBool(Dictionary<string, string> d, string k, bool def)
        {
            string v;
            if (!d.TryGetValue(k, out v)) return def;
            if (v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1") return true;
            if (v.Equals("false", StringComparison.OrdinalIgnoreCase) || v == "0") return false;
            return def;
        }

        static int ParseInt(Dictionary<string, string> d, string k, int def)
        {
            string v; int n;
            return d.TryGetValue(k, out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : def;
        }

        static int ClampInt(int v, int lo, int hi) { return v < lo ? lo : v > hi ? hi : v; }
    }

    public sealed class AutoCacheResult
    {
        public bool Ran;
        public long FreedBytes;
        public string ReasonText = "";
        public List<string> Warnings = new List<string>();
    }

    public static class AutoCache
    {
        public static readonly int[] SizePresetsGB = { 1, 2, 4, 6, 8, 12, 16 };
        public static readonly int[] DayPresets = { 1, 3, 7, 14, 30 };

        public static string ComputeGameStamp(SystemReport r)
        {
            if (r == null || r.Game == null || string.IsNullOrEmpty(r.Game.InstallDir)) return "";
            try
            {
                var parts = new List<string>();
                foreach (var exe in r.Game.Exes.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    if (!File.Exists(exe)) continue;
                    var fi = new FileInfo(exe);
                    parts.Add(fi.Name + ":" + fi.Length.ToString(CultureInfo.InvariantCulture) + ":" + fi.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture));
                }
                string ggpk = Path.Combine(r.Game.InstallDir, "Content.ggpk");
                if (File.Exists(ggpk))
                {
                    var fi = new FileInfo(ggpk);
                    parts.Add("ggpk:" + fi.Length.ToString(CultureInfo.InvariantCulture) + ":" + fi.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture));
                }
                return string.Join("|", parts);
            }
            catch { return ""; }
        }

        public static void RefreshCacheSizes(SystemReport r)
        {
            if (r == null || r.Game == null) return;
            var g = r.Game;
            g.ShaderCacheBreakdown.Clear();
            long total = 0;
            foreach (var d in g.ShaderCacheDirs.Where(Directory.Exists).ToList())
            {
                long sz = Util.DirSize(d);
                g.ShaderCacheBreakdown.Add(new KeyValuePair<string, long>(Path.GetFileName(d), sz));
                total += sz;
            }
            g.ShaderCacheBytes = total;
            if (!string.IsNullOrEmpty(g.NvidiaCacheDir) && Directory.Exists(g.NvidiaCacheDir))
                g.NvidiaCacheBytes = Util.DirSize(g.NvidiaCacheDir);
            else
                g.NvidiaCacheBytes = 0;
        }

        public static string ButtonLabel(AutoCacheSettings s)
        {
            if (s == null || !s.Enabled) return Loc.T("ac.btn_off");
            switch (s.Mode)
            {
                case AutoCacheMode.SizeLimit:
                    return Loc.F("ac.btn_size", Util.Bytes(s.MaxSizeGB * 1024L * 1024L * 1024L));
                case AutoCacheMode.IntervalDays:
                    return Loc.F("ac.btn_days", s.IntervalDays);
                case AutoCacheMode.OnPatch:
                    return Loc.T("ac.btn_patch");
                default:
                    return Loc.T("ac.btn_always");
            }
        }

        public static string ButtonTooltip(AutoCacheSettings s)
        {
            if (s == null || !s.Enabled) return Loc.T("ac.tip_off");
            string last = s.LastCleanedUtc == DateTime.MinValue
                ? Loc.T("ac.never")
                : Loc.F("ac.last_short", s.LastCleanedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm"), Util.Bytes(s.LastFreedBytes));
            return Loc.F("ac.tip_on", ButtonLabel(s), last);
        }

        public static bool ShouldClean(SystemReport r, AutoCacheSettings s, AutoCacheTrigger trigger, out string reason, out bool stampInitialized)
        {
            reason = "";
            stampInitialized = false;
            if (r == null || s == null) return false;
            if (trigger != AutoCacheTrigger.ManualCheck)
            {
                if (!s.Enabled) return false;
                if (trigger == AutoCacheTrigger.AppStart && !s.OnAppStart) return false;
                if (trigger == AutoCacheTrigger.BeforeGameLaunch && !s.BeforeGameLaunch) return false;
                if (trigger == AutoCacheTrigger.AfterGameExit && !s.AfterGameExit) return false;
            }

            long poeBytes = r.Game.ShaderCacheBytes;
            long nvBytes = s.IncludeNvidia ? r.Game.NvidiaCacheBytes : 0;
            if (poeBytes + nvBytes <= 0) return false;

            switch (s.Mode)
            {
                case AutoCacheMode.SizeLimit:
                    long limit = s.MaxSizeGB * 1024L * 1024L * 1024L;
                    if (poeBytes >= limit)
                    {
                        reason = Loc.F("ac.why_size", Util.Bytes(poeBytes), Util.Bytes(limit));
                        return true;
                    }
                    return false;

                case AutoCacheMode.IntervalDays:
                    if (s.LastCleanedUtc == DateTime.MinValue)
                    {
                        reason = Loc.F("ac.why_days", s.IntervalDays);
                        return true;
                    }
                    double elapsed = (DateTime.UtcNow - s.LastCleanedUtc).TotalDays;
                    if (elapsed >= s.IntervalDays)
                    {
                        reason = Loc.F("ac.why_days", s.IntervalDays);
                        return true;
                    }
                    return false;

                case AutoCacheMode.OnPatch:
                    string curStamp = ComputeGameStamp(r);
                    if (string.IsNullOrEmpty(curStamp)) return false;
                    if (string.IsNullOrEmpty(s.LastGameStamp))
                    {
                        s.LastGameStamp = curStamp;
                        stampInitialized = true;
                        return false;
                    }
                    if (!string.Equals(curStamp, s.LastGameStamp, StringComparison.Ordinal))
                    {
                        reason = Loc.T("ac.why_patch");
                        return true;
                    }
                    return false;

                case AutoCacheMode.Always:
                    reason = Loc.T("ac.why_always");
                    return true;

                default:
                    return false;
            }
        }

        public static AutoCacheResult TryRun(SystemReport r, AutoCacheSettings s, AutoCacheTrigger trigger)
        {
            var res = new AutoCacheResult();
            if (r == null || s == null) return res;
            if (GameLocator.IsGameRunning()) return res;

            RefreshCacheSizes(r);
            string reason;
            bool stampInit;
            if (!ShouldClean(r, s, trigger, out reason, out stampInit))
            {
                if (stampInit) s.Save();
                return res;
            }

            long freedPoe;
            List<string> errs;
            Engine.ClearShaderCache(r, out freedPoe, out errs);
            res.FreedBytes += freedPoe;
            res.Warnings.AddRange(errs);

            if (s.IncludeNvidia && !string.IsNullOrEmpty(r.Game.NvidiaCacheDir) && Directory.Exists(r.Game.NvidiaCacheDir))
            {
                long freedNv;
                int failedNv;
                Util.ClearDirContents(r.Game.NvidiaCacheDir, out freedNv, out failedNv);
                res.FreedBytes += freedNv;
                r.Game.NvidiaCacheBytes = Util.DirSize(r.Game.NvidiaCacheDir);
                if (failedNv > 0)
                    res.Warnings.Add(Loc.F("eng.skip_busy", "NVIDIA DXCache", Loc.Plural(failedNv, "pl.busy")));
            }

            string stamp = ComputeGameStamp(r);
            if (!string.IsNullOrEmpty(stamp)) s.LastGameStamp = stamp;
            s.LastCleanedUtc = DateTime.UtcNow;
            s.LastFreedBytes = res.FreedBytes;
            s.Save();

            res.Ran = true;
            res.ReasonText = reason;
            return res;
        }
    }

    public sealed class AutoCacheDialog : Form
    {
        readonly AutoCacheSettings settings;
        readonly SystemReport report;

        PoeCheckBox cbEnabled;
        PoeRadioButton rbSize, rbDays, rbPatch, rbAlways;
        ComboBox cmbSize, cmbDays;
        PoeCheckBox cbOnStart, cbBeforeLaunch, cbAfterExit, cbNvidia;
        Panel pnlBody;

        public AutoCacheDialog(AutoCacheSettings current, SystemReport sysReport)
        {
            settings = current;
            report = sysReport;

            Text = Loc.T("ac.dlg_title");
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = PoeTheme.BgCanvas;
            ForeColor = PoeTheme.TextPrimary;
            Font = PoeTheme.FontBody;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(520, 490);
            var appIcon = PoeTheme.LoadAppIcon();
            if (appIcon != null) Icon = appIcon;

            BuildUi();
            LoadValues();
            UpdateEnabledState();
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
        }

        void BuildUi()
        {
            int pad = 18;
            int y = 16;
            int innerW = ClientSize.Width - pad * 2;

            var lblHead = new Label
            {
                Text = Loc.T("ac.dlg_head"),
                Font = PoeTheme.FontSection,
                ForeColor = PoeTheme.Gold,
                AutoSize = false,
                Location = new Point(pad, y),
                Size = new Size(innerW, 24)
            };
            Controls.Add(lblHead);
            y += 28;

            long curPoe = report != null ? report.Game.ShaderCacheBytes : 0;
            long curNv = report != null ? report.Game.NvidiaCacheBytes : 0;
            string curInfo = curNv > 0
                ? Loc.F("ac.cur_both", Util.Bytes(curPoe), Util.Bytes(curNv))
                : Loc.F("ac.cur_poe", Util.Bytes(curPoe));
            var lblCur = new Label
            {
                Text = curInfo,
                Font = PoeTheme.FontSmall,
                ForeColor = PoeTheme.TextMuted,
                AutoSize = false,
                Location = new Point(pad, y),
                Size = new Size(innerW, 20)
            };
            Controls.Add(lblCur);
            y += 26;

            cbEnabled = new PoeCheckBox(Loc.T("ac.enable"), false)
            {
                Location = new Point(pad, y),
                BackColor = PoeTheme.BgCanvas
            };
            cbEnabled.CheckedChanged += (s, e) => UpdateEnabledState();
            Controls.Add(cbEnabled);
            y += cbEnabled.Height + 6;

            var line1 = new Panel { Location = new Point(pad, y), Size = new Size(innerW, 1), BackColor = PoeTheme.BorderSubtle };
            Controls.Add(line1);
            y += 10;

            pnlBody = new Panel
            {
                Location = new Point(pad, y),
                Size = new Size(innerW, 300),
                BackColor = PoeTheme.BgCanvas
            };
            Controls.Add(pnlBody);

            int by = 0;
            var lblMode = new Label
            {
                Text = Loc.T("ac.sec_cond"),
                Font = PoeTheme.FontSmallBold,
                ForeColor = PoeTheme.GoldSoft,
                AutoSize = true,
                Location = new Point(0, by)
            };
            pnlBody.Controls.Add(lblMode);
            by += 24;

            // Size mode row
            rbSize = new PoeRadioButton(Loc.T("ac.mode_size"), true) { Location = new Point(4, by), BackColor = PoeTheme.BgCanvas };
            rbSize.CheckedChanged += (s, e) => UpdateEnabledState();
            cmbSize = MakeDarkCombo();
            foreach (int gb in AutoCache.SizePresetsGB)
                cmbSize.Items.Add(Util.Bytes(gb * 1024L * 1024L * 1024L));
            cmbSize.Location = new Point(Math.Min(innerW - 114, rbSize.Right + 10), by + 4);
            cmbSize.Size = new Size(110, 26);
            pnlBody.Controls.Add(rbSize);
            pnlBody.Controls.Add(cmbSize);
            by += 34;

            // Days mode row
            rbDays = new PoeRadioButton(Loc.T("ac.mode_days"), false) { Location = new Point(4, by), BackColor = PoeTheme.BgCanvas };
            rbDays.CheckedChanged += (s, e) => UpdateEnabledState();
            cmbDays = MakeDarkCombo();
            foreach (int days in AutoCache.DayPresets)
                cmbDays.Items.Add(Loc.F("ac.days_opt", days));
            cmbDays.Location = new Point(Math.Min(innerW - 114, Math.Max(cmbSize.Left, rbDays.Right + 10)), by + 4);
            cmbDays.Size = new Size(110, 26);
            cmbSize.Left = cmbDays.Left;
            pnlBody.Controls.Add(rbDays);
            pnlBody.Controls.Add(cmbDays);
            by += 34;

            // On patch row
            rbPatch = new PoeRadioButton(Loc.T("ac.mode_patch"), false) { Location = new Point(4, by), BackColor = PoeTheme.BgCanvas };
            rbPatch.CheckedChanged += (s, e) => UpdateEnabledState();
            pnlBody.Controls.Add(rbPatch);
            by += 34;

            // Always row
            rbAlways = new PoeRadioButton(Loc.T("ac.mode_always"), false) { Location = new Point(4, by), BackColor = PoeTheme.BgCanvas };
            rbAlways.CheckedChanged += (s, e) => UpdateEnabledState();
            pnlBody.Controls.Add(rbAlways);
            by += 40;

            // Triggers
            var lblTrig = new Label
            {
                Text = Loc.T("ac.sec_when"),
                Font = PoeTheme.FontSmallBold,
                ForeColor = PoeTheme.GoldSoft,
                AutoSize = true,
                Location = new Point(0, by)
            };
            pnlBody.Controls.Add(lblTrig);
            by += 22;

            cbOnStart = new PoeCheckBox(Loc.T("ac.on_start"), true) { Location = new Point(4, by), BackColor = PoeTheme.BgCanvas };
            pnlBody.Controls.Add(cbOnStart);
            by += 30;

            cbBeforeLaunch = new PoeCheckBox(Loc.T("ac.before_launch"), true) { Location = new Point(4, by), BackColor = PoeTheme.BgCanvas };
            pnlBody.Controls.Add(cbBeforeLaunch);
            by += 30;

            cbAfterExit = new PoeCheckBox(Loc.T("ac.after_exit"), false) { Location = new Point(4, by), BackColor = PoeTheme.BgCanvas };
            pnlBody.Controls.Add(cbAfterExit);
            by += 34;

            // Scope option (NVIDIA DXCache)
            cbNvidia = new PoeCheckBox(Loc.T("ac.inc_nv"), false) { Location = new Point(4, by), BackColor = PoeTheme.BgCanvas };
            bool hasNv = report != null && !string.IsNullOrEmpty(report.Game.NvidiaCacheDir);
            cbNvidia.Visible = hasNv;
            pnlBody.Controls.Add(cbNvidia);
            if (hasNv) by += 32;

            // Ensure controls fit horizontally inside dialog
            int maxRight = Math.Max(innerW, cbEnabled.Right - pad);
            foreach (Control c in pnlBody.Controls)
                if (c.Visible && c.Right > maxRight) maxRight = c.Right;
            if (maxRight > innerW)
            {
                int grow = maxRight - innerW + 8;
                ClientSize = new Size(ClientSize.Width + grow, ClientSize.Height);
                innerW = ClientSize.Width - pad * 2;
                lblHead.Width = innerW;
                lblCur.Width = innerW;
                line1.Width = innerW;
                pnlBody.Width = innerW;
            }

            pnlBody.Height = by + 4;
            y = pnlBody.Bottom + 6;

            var lblLast = new Label
            {
                Text = settings.LastCleanedUtc == DateTime.MinValue
                    ? Loc.F("ac.last_line", Loc.T("ac.never"))
                    : Loc.F("ac.last_line", Loc.F("ac.last_short", settings.LastCleanedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm"), Util.Bytes(settings.LastFreedBytes))),
                Font = PoeTheme.FontSmall,
                ForeColor = PoeTheme.TextMuted,
                AutoSize = false,
                Location = new Point(pad, y),
                Size = new Size(innerW, 20)
            };
            Controls.Add(lblLast);
            y += 24;

            var lblNote = new Label
            {
                Text = Loc.T("ac.note"),
                Font = PoeTheme.FontSmall,
                ForeColor = PoeTheme.GoldMuted,
                AutoSize = false,
                Location = new Point(pad, y),
                Size = new Size(innerW, 34)
            };
            Controls.Add(lblNote);
            y += 40;

            var btnCancel = new PoeButton { Text = Loc.T("ac.cancel"), ButtonStyle = PoeButtonStyle.Standard };
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            var btnSave = new PoeButton { Text = Loc.T("ac.save"), ButtonStyle = PoeButtonStyle.Primary };
            btnSave.Click += (s, e) => { SaveValues(); DialogResult = DialogResult.OK; Close(); };

            btnCancel.Location = new Point(pad + innerW - btnCancel.Width, y);
            btnSave.Location = new Point(btnCancel.Left - 10 - btnSave.Width, y);
            Controls.Add(btnSave);
            Controls.Add(btnCancel);

            ClientSize = new Size(ClientSize.Width, y + btnSave.Height + 16);
        }

        static ComboBox MakeDarkCombo()
        {
            return new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = PoeTheme.BgInput,
                ForeColor = PoeTheme.Gold,
                Font = PoeTheme.FontSmallBold
            };
        }

        void LoadValues()
        {
            cbEnabled.Checked = settings.Enabled;
            rbSize.Checked = settings.Mode == AutoCacheMode.SizeLimit;
            rbDays.Checked = settings.Mode == AutoCacheMode.IntervalDays;
            rbPatch.Checked = settings.Mode == AutoCacheMode.OnPatch;
            rbAlways.Checked = settings.Mode == AutoCacheMode.Always;

            int si = Array.IndexOf(AutoCache.SizePresetsGB, settings.MaxSizeGB);
            cmbSize.SelectedIndex = si >= 0 ? si : 2;
            int di = Array.IndexOf(AutoCache.DayPresets, settings.IntervalDays);
            cmbDays.SelectedIndex = di >= 0 ? di : 3;

            cbOnStart.Checked = settings.OnAppStart;
            cbBeforeLaunch.Checked = settings.BeforeGameLaunch;
            cbAfterExit.Checked = settings.AfterGameExit;
            cbNvidia.Checked = settings.IncludeNvidia;
        }

        void UpdateEnabledState()
        {
            bool on = cbEnabled.Checked;
            rbSize.Enabled = on;
            rbDays.Enabled = on;
            rbPatch.Enabled = on;
            rbAlways.Enabled = on;
            cmbSize.Enabled = on && rbSize.Checked;
            cmbDays.Enabled = on && rbDays.Checked;
            cbOnStart.Enabled = on;
            cbBeforeLaunch.Enabled = on;
            cbAfterExit.Enabled = on;
            cbNvidia.Enabled = on;
        }

        void SaveValues()
        {
            settings.Enabled = cbEnabled.Checked;
            settings.Mode = rbDays.Checked ? AutoCacheMode.IntervalDays
                          : rbPatch.Checked ? AutoCacheMode.OnPatch
                          : rbAlways.Checked ? AutoCacheMode.Always
                          : AutoCacheMode.SizeLimit;
            settings.MaxSizeGB = AutoCache.SizePresetsGB[Math.Max(0, cmbSize.SelectedIndex)];
            settings.IntervalDays = AutoCache.DayPresets[Math.Max(0, cmbDays.SelectedIndex)];
            settings.OnAppStart = cbOnStart.Checked;
            settings.BeforeGameLaunch = cbBeforeLaunch.Checked;
            settings.AfterGameExit = cbAfterExit.Checked;
            if (!settings.OnAppStart && !settings.BeforeGameLaunch && !settings.AfterGameExit && settings.Enabled)
                settings.OnAppStart = true;
            settings.IncludeNvidia = cbNvidia.Visible && cbNvidia.Checked;
            if (settings.Mode == AutoCacheMode.OnPatch && string.IsNullOrEmpty(settings.LastGameStamp))
                settings.LastGameStamp = AutoCache.ComputeGameStamp(report);
            settings.Save();
        }
    }
}

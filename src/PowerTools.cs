using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace Poe2Optimizer
{
    // =========================================================================
    // 1. Анти-фриз загрузок (управление ProcessorAffinity и приоритетом PoE 2)
    // =========================================================================
    public enum AffinityMode
    {
        SkipFirstTwo,
        FirstN
    }

    public sealed class AffinitySettings
    {
        public bool Enabled;
        public AffinityMode Mode = AffinityMode.SkipFirstTwo;
        public int FirstNCount = 8;
        public bool AboveNormalPriority = true;
        public bool BackgroundWatch;
        public bool MinimizeToTray;

        static string SettingsPath { get { return Path.Combine(Util.AppDataRoot, "affinity.ini"); } }

        public static AffinitySettings Load()
        {
            var s = new AffinitySettings();
            int maxCpu = Math.Max(4, Math.Min(64, Environment.ProcessorCount));
            s.FirstNCount = Math.Max(4, Math.Min(maxCpu, maxCpu >= 16 ? maxCpu / 2 : Math.Max(4, maxCpu - 2)));
            try
            {
                if (!File.Exists(SettingsPath)) return s;
                var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var ln in File.ReadAllLines(SettingsPath, Encoding.UTF8))
                {
                    int eq = ln.IndexOf('=');
                    if (eq > 0) d[ln.Substring(0, eq).Trim()] = ln.Substring(eq + 1).Trim();
                }
                s.Enabled = ReadBool(d, "Enabled", false);
                string mv;
                AffinityMode m;
                if (d.TryGetValue("Mode", out mv) && Enum.TryParse(mv, true, out m)) s.Mode = m;
                s.FirstNCount = Clamp(ReadInt(d, "FirstNCount", s.FirstNCount), 4, maxCpu);
                s.AboveNormalPriority = ReadBool(d, "AboveNormalPriority", true);
                s.BackgroundWatch = ReadBool(d, "BackgroundWatch", false);
                s.MinimizeToTray = ReadBool(d, "MinimizeToTray", false);
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Util.AppDataRoot);
                var lines = new[]
                {
                    "Enabled=" + (Enabled ? "1" : "0"),
                    "Mode=" + Mode.ToString(),
                    "FirstNCount=" + FirstNCount.ToString(CultureInfo.InvariantCulture),
                    "AboveNormalPriority=" + (AboveNormalPriority ? "1" : "0"),
                    "BackgroundWatch=" + (BackgroundWatch ? "1" : "0"),
                    "MinimizeToTray=" + (MinimizeToTray ? "1" : "0")
                };
                File.WriteAllLines(SettingsPath, lines, Encoding.UTF8);
            }
            catch { }
        }

        static bool ReadBool(Dictionary<string, string> d, string key, bool def)
        {
            string v;
            if (!d.TryGetValue(key, out v)) return def;
            return v == "1" || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase);
        }

        static int ReadInt(Dictionary<string, string> d, string key, int def)
        {
            string v;
            int n;
            return d.TryGetValue(key, out v) && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : def;
        }

        static int Clamp(int v, int lo, int hi) { return v < lo ? lo : v > hi ? hi : v; }
    }

    public sealed class AffinityApplyResult
    {
        public int FoundCount;
        public int AppliedCount;
        public string MaskLabel = "";
        public string Error = "";
    }

    public static class AffinityGuard
    {
        static readonly HashSet<int> AppliedPids = new HashSet<int>();

        public static int SupportedLogicalCount()
        {
            int maxBits = IntPtr.Size >= 8 ? 64 : 31;
            return Math.Max(1, Math.Min(maxBits, Environment.ProcessorCount));
        }

        public static ulong ComputeMask(AffinitySettings s, int logicalCount)
        {
            int n = Math.Max(1, Math.Min(IntPtr.Size >= 8 ? 64 : 31, logicalCount));
            ulong full = n == 64 ? ulong.MaxValue : ((1UL << n) - 1UL);
            if (s == null) return full;

            if (s.Mode == AffinityMode.FirstN)
            {
                int keep = Math.Max(4, Math.Min(n, s.FirstNCount));
                return keep >= 64 ? ulong.MaxValue : ((1UL << keep) - 1UL);
            }

            // SkipFirstTwo: оставляем Windows потоки CPU 0 и CPU 1, чтобы загрузки не вешали ОС
            if (n < 6) return full;
            ulong mask = full & ~3UL;
            return mask != 0 ? mask : full;
        }

        public static string DescribeMask(AffinitySettings s, int logicalCount)
        {
            int n = Math.Max(1, Math.Min(IntPtr.Size >= 8 ? 64 : 31, logicalCount));
            if (s == null) return "CPU 0–" + (n - 1);
            if (s.Mode == AffinityMode.FirstN)
            {
                int keep = Math.Max(4, Math.Min(n, s.FirstNCount));
                return Loc.F("af.mask_first", keep, keep - 1);
            }
            if (n < 6) return Loc.F("af.mask_few", n);
            string desc = Loc.F("af.mask_skip2", n - 2, n - 1);
            if (n <= 12) desc += " " + Loc.T("af.mask_12_warn");
            return desc;
        }

        public static IntPtr MaskToIntPtr(ulong mask)
        {
            if (IntPtr.Size >= 8) return new IntPtr(unchecked((long)mask));
            return new IntPtr(unchecked((int)(mask & 0x7FFFFFFFUL)));
        }

        public static void ResetTracked()
        {
            lock (AppliedPids) AppliedPids.Clear();
        }

        public static AffinityApplyResult ApplyToRunning(AffinitySettings s, bool force)
        {
            var res = new AffinityApplyResult();
            int logical = SupportedLogicalCount();
            res.MaskLabel = DescribeMask(s, logical);
            if (s == null || (!s.Enabled && !force)) return res;

            ulong mask = ComputeMask(s, logical);
            IntPtr maskPtr = MaskToIntPtr(mask);
            var alive = new HashSet<int>();

            foreach (var name in GameLocator.ProcessNames)
            {
                Process[] procs = null;
                try
                {
                    procs = Process.GetProcessesByName(name);
                    foreach (var p in procs)
                    {
                        try
                        {
                            if (p.HasExited) continue;
                            int pid = p.Id;
                            alive.Add(pid);
                            res.FoundCount++;

                            bool already;
                            lock (AppliedPids) already = AppliedPids.Contains(pid);
                            if (already && !force) continue;

                            if (s.Mode == AffinityMode.FirstN || logical >= 6)
                                p.ProcessorAffinity = maskPtr;
                            if (s.AboveNormalPriority)
                                p.PriorityClass = ProcessPriorityClass.AboveNormal;

                            lock (AppliedPids) AppliedPids.Add(pid);
                            res.AppliedCount++;
                        }
                        catch (Exception ex)
                        {
                            if (string.IsNullOrEmpty(res.Error)) res.Error = ex.Message;
                        }
                    }
                }
                catch { }
                finally
                {
                    if (procs != null)
                        foreach (var p in procs) { try { p.Dispose(); } catch { } }
                }
            }

            lock (AppliedPids) AppliedPids.RemoveWhere(id => !alive.Contains(id));
            return res;
        }
    }

    // =========================================================================
    // 2. Разбор вылетов и дисконнектов по хвосту Client.txt (read-only)
    // =========================================================================
    public enum CrashAction
    {
        None,
        OpenPing,
        OpenOptimize,
        OpenCache
    }

    public sealed class CrashEntry
    {
        public string Key = "";
        public string Title = "";
        public int Count;
        public DateTime? LastSeen;
        public Severity Level = Severity.Warning;
        public string Advice = "";
        public string SampleLine = "";
        public CrashAction Action = CrashAction.None;
    }

    public sealed class CrashReport
    {
        public string LogPath = "";
        public long TotalBytes;
        public long ScannedBytes;
        public int DaysWindow;
        public int TotalEvents;
        public string Error = "";
        public List<CrashEntry> Entries = new List<CrashEntry>();
    }

    public static class CrashAnalyzer
    {
        sealed class Rule
        {
            public readonly string Key;
            public readonly string TitleKey;
            public readonly string AdviceKey;
            public readonly Severity Level;
            public readonly CrashAction Action;
            public readonly string[] Needles;
            public Rule(string key, string titleKey, string adviceKey, Severity level, CrashAction action, params string[] needles)
            {
                Key = key;
                TitleKey = titleKey;
                AdviceKey = adviceKey;
                Level = level;
                Action = action;
                Needles = needles;
            }
        }

        static readonly Rule[] Rules =
        {
            new Rule("dxgi", "cr.r_dxgi", "cr.a_dxgi", Severity.Critical, CrashAction.OpenOptimize,
                "dxgi_error_device_removed", "dxgi_error_device_hung", "dxgi_error_device_reset", "dxgi_error_driver_internal_error"),
            new Rule("vulkan", "cr.r_vk", "cr.a_vk", Severity.Critical, CrashAction.OpenOptimize,
                "vk_error_device_lost", "vk_error_out_of_device_memory", "devicelosterror"),
            new Rule("oom", "cr.r_oom", "cr.a_oom", Severity.Critical, CrashAction.OpenOptimize,
                "e_outofmemory", "vk_error_out_of_host_memory", "out of memory", "std::bad_alloc", "bad allocation"),
            new Rule("shader", "cr.r_shader", "cr.a_shader", Severity.Warning, CrashAction.OpenCache,
                "failed to compile shader", "failed to create shader", "shader compilation failed", "error loading shader", "failed to load pipeline"),
            new Rule("corrupt", "cr.r_bundle", "cr.a_bundle", Severity.Warning, CrashAction.None,
                "failed to decompress", "corrupt bundle", "invalid bundle", "bundleexception", "hash mismatch"),
            new Rule("disconnect", "cr.r_dc", "cr.a_dc", Severity.Warning, CrashAction.OpenPing,
                "abnormal disconnection", "unexpected disconnection occurred"),
            new Rule("instance", "cr.r_inst", "cr.a_inst", Severity.Warning, CrashAction.OpenPing,
                "failed to connect to instance", "failed to join any instances", "unable to connect to login server", "timed out while connecting")
        };

        public static string FindClientLog(SystemReport r)
        {
            var candidates = new List<string>();
            if (r != null && r.Maintenance != null)
                candidates.AddRange(r.Maintenance.LogFiles);
            if (r != null && r.Game != null && !string.IsNullOrEmpty(r.Game.InstallDir))
            {
                string logDir = Path.Combine(r.Game.InstallDir, "logs");
                candidates.Add(Path.Combine(logDir, "Client.txt"));
                candidates.Add(Path.Combine(logDir, "LatestClient.txt"));
                candidates.Add(Path.Combine(logDir, "KakaoClient.txt"));
            }
            string best = candidates.FirstOrDefault(p => !string.IsNullOrEmpty(p) &&
                string.Equals(Path.GetFileName(p), "Client.txt", StringComparison.OrdinalIgnoreCase) && File.Exists(p));
            if (best != null) return best;
            return candidates.FirstOrDefault(p => !string.IsNullOrEmpty(p) && File.Exists(p));
        }

        public static CrashReport Analyze(SystemReport r, int daysWindow, int maxTailMB)
        {
            var rep = new CrashReport { DaysWindow = daysWindow };
            string path = FindClientLog(r);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                rep.Error = Loc.T("cr.no_log");
                return rep;
            }
            rep.LogPath = path;
            DateTime cutoff = daysWindow > 0 ? DateTime.Now.AddDays(-daysWindow) : DateTime.MinValue;
            long maxBytes = Math.Max(1, maxTailMB) * 1024L * 1024L;
            var map = new Dictionary<string, CrashEntry>(StringComparer.Ordinal);

            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    rep.TotalBytes = fs.Length;
                    long start = Math.Max(0, fs.Length - maxBytes);
                    rep.ScannedBytes = fs.Length - start;
                    if (start > 0) fs.Seek(start, SeekOrigin.Begin);

                    using (var sr = new StreamReader(fs, Encoding.UTF8, true, 65536))
                    {
                        if (start > 0) sr.ReadLine(); // пропускаем обрезанную первую строку
                        DateTime? currentTs = null;
                        string line;
                        while ((line = sr.ReadLine()) != null)
                        {
                            if (line.Length < 10) continue;
                            DateTime parsedTs;
                            if (TryParsePoeTimestamp(line, out parsedTs))
                                currentTs = parsedTs;

                            if (daysWindow > 0 && currentTs.HasValue && currentTs.Value < cutoff)
                                continue;

                            string lower = line.ToLowerInvariant();
                            for (int i = 0; i < Rules.Length; i++)
                            {
                                var rule = Rules[i];
                                if (!ContainsAny(lower, rule.Needles)) continue;
                                CrashEntry entry;
                                if (!map.TryGetValue(rule.Key, out entry))
                                {
                                    entry = new CrashEntry
                                    {
                                        Key = rule.Key,
                                        Title = Loc.T(rule.TitleKey),
                                        Advice = Loc.T(rule.AdviceKey),
                                        Level = rule.Level,
                                        Action = rule.Action
                                    };
                                    map[rule.Key] = entry;
                                }
                                entry.Count++;
                                rep.TotalEvents++;
                                if (!entry.LastSeen.HasValue || (currentTs.HasValue && currentTs.Value >= entry.LastSeen.Value))
                                {
                                    entry.LastSeen = currentTs;
                                    entry.SampleLine = line.Length > 340 ? line.Substring(0, 340) + "…" : line;
                                }
                                break;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                rep.Error = ex.Message;
            }

            rep.Entries = map.Values
                .OrderByDescending(x => x.Level == Severity.Critical ? 2 : 1)
                .ThenByDescending(x => x.LastSeen ?? DateTime.MinValue)
                .ThenByDescending(x => x.Count)
                .ToList();
            return rep;
        }

        static bool ContainsAny(string lower, string[] needles)
        {
            for (int i = 0; i < needles.Length; i++)
                if (lower.IndexOf(needles[i], StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        static bool TryParsePoeTimestamp(string line, out DateTime dt)
        {
            dt = DateTime.MinValue;
            // Формат PoE: 2026/12/11 21:43:09
            if (line.Length < 19 || line[4] != '/' || line[7] != '/' || line[10] != ' ' || line[13] != ':' || line[16] != ':')
                return false;
            return DateTime.TryParseExact(line.Substring(0, 19), "yyyy/MM/dd HH:mm:ss",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out dt);
        }
    }

    // =========================================================================
    // 3. Аудитор лут-фильтров (.filter) и проверка CustomAlertSound
    // =========================================================================
    public sealed class LootFilterItem
    {
        public string FileName = "";
        public string FullPath = "";
        public long Bytes;
        public DateTime LastWrite;
        public int AgeDays;
        public int SoundRefs;
        public bool IsOld;
        public List<string> MissingSounds = new List<string>();
        public Severity Status = Severity.Ok;
        public string StatusText = "";
    }

    public sealed class LootFilterReport
    {
        public string Directory = "";
        public List<LootFilterItem> Items = new List<LootFilterItem>();
        public int BrokenCount;
        public int TotalMissingSounds;
        public int OldCount;
    }

    public static class LootFilterAuditor
    {
        static string SettingsPath { get { return Path.Combine(Util.AppDataRoot, "filters.ini"); } }

        static readonly Regex RxCustomSound = new Regex(
            @"^\s*CustomAlertSound\s+(?:""([^""]+)""|(\S+))",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static bool IncludeInBackup
        {
            get
            {
                try
                {
                    if (!File.Exists(SettingsPath)) return false;
                    foreach (var ln in File.ReadAllLines(SettingsPath, Encoding.UTF8))
                    {
                        int eq = ln.IndexOf('=');
                        if (eq > 0 && string.Equals(ln.Substring(0, eq).Trim(), "IncludeInBackup", StringComparison.OrdinalIgnoreCase))
                        {
                            string v = ln.Substring(eq + 1).Trim();
                            return v == "1" || string.Equals(v, "true", StringComparison.OrdinalIgnoreCase);
                        }
                    }
                }
                catch { }
                return false;
            }
            set
            {
                try
                {
                    Directory.CreateDirectory(Util.AppDataRoot);
                    File.WriteAllText(SettingsPath, "IncludeInBackup=" + (value ? "1" : "0") + "\r\n", Encoding.UTF8);
                }
                catch { }
            }
        }

        public static string GetFilterDir(SystemReport r)
        {
            if (r != null && r.Game != null && !string.IsNullOrEmpty(r.Game.ConfigPath))
            {
                string d = Path.GetDirectoryName(r.Game.ConfigPath);
                if (!string.IsNullOrEmpty(d)) return d;
            }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"My Games\Path of Exile 2");
        }

        public static LootFilterReport Scan(SystemReport r)
        {
            var rep = new LootFilterReport { Directory = GetFilterDir(r) };
            if (string.IsNullOrEmpty(rep.Directory) || !Directory.Exists(rep.Directory))
                return rep;

            string[] files;
            try { files = Directory.GetFiles(rep.Directory, "*.filter", SearchOption.TopDirectoryOnly); }
            catch { return rep; }

            var now = DateTime.Now;
            foreach (var f in files)
            {
                try
                {
                    var fi = new FileInfo(f);
                    var item = new LootFilterItem
                    {
                        FileName = fi.Name,
                        FullPath = fi.FullName,
                        Bytes = fi.Length,
                        LastWrite = fi.LastWriteTime,
                        AgeDays = Math.Max(0, (int)(now - fi.LastWriteTime).TotalDays)
                    };
                    item.IsOld = item.AgeDays > 90;
                    InspectSounds(item, rep.Directory);

                    if (item.MissingSounds.Count > 0)
                    {
                        item.Status = Severity.Critical;
                        item.StatusText = Loc.F("flt.st_missing", item.MissingSounds.Count);
                        rep.BrokenCount++;
                        rep.TotalMissingSounds += item.MissingSounds.Count;
                    }
                    else if (item.IsOld)
                    {
                        item.Status = Severity.Warning;
                        item.StatusText = Loc.F("flt.st_old", item.AgeDays);
                        rep.OldCount++;
                    }
                    else
                    {
                        item.Status = Severity.Ok;
                        item.StatusText = Loc.T("flt.st_ok");
                    }
                    rep.Items.Add(item);
                }
                catch { }
            }

            rep.Items = rep.Items
                .OrderByDescending(x => x.MissingSounds.Count > 0 ? 1 : 0)
                .ThenByDescending(x => x.LastWrite)
                .ToList();
            return rep;
        }

        static void InspectSounds(LootFilterItem item, string baseDir)
        {
            var missingSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var fs = new FileStream(item.FullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var sr = new StreamReader(fs, Encoding.UTF8, true))
            {
                string raw;
                while ((raw = sr.ReadLine()) != null)
                {
                    if (raw.IndexOf("CustomAlertSound", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    string line = StripComment(raw).Trim();
                    if (line.Length == 0) continue;
                    // Пропускаем CustomAlertSoundOptional — PoE 2 не падает при отсутствии такого звука
                    if (line.StartsWith("CustomAlertSoundOptional", StringComparison.OrdinalIgnoreCase)) continue;

                    var m = RxCustomSound.Match(line);
                    if (!m.Success) continue;
                    string snd = m.Groups[1].Success ? m.Groups[1].Value.Trim() : m.Groups[2].Value.Trim();
                    if (string.IsNullOrEmpty(snd) || string.Equals(snd, "None", StringComparison.OrdinalIgnoreCase)) continue;
                    if (snd.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || snd.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) continue;

                    item.SoundRefs++;
                    bool exists = false;
                    try
                    {
                        string full = Path.IsPathRooted(snd) ? snd : Path.Combine(baseDir, snd);
                        exists = File.Exists(full);
                    }
                    catch { exists = false; }

                    if (!exists && missingSet.Add(snd))
                        item.MissingSounds.Add(snd);
                }
            }
        }

        static string StripComment(string line)
        {
            bool inQuotes = false;
            for (int i = 0; i < line.Length; i++)
            {
                char ch = line[i];
                if (ch == '"') inQuotes = !inQuotes;
                else if (ch == '#' && !inQuotes) return line.Substring(0, i);
            }
            return line;
        }
    }

    // =========================================================================
    // 4. Генератор PNG-карточки готовности ПК в стиле Path of Exile 2
    // =========================================================================
    public static class ShareCardRenderer
    {
        public static Bitmap Render(SystemReport r, Plan plan, PingResult bestPing)
        {
            const int W = 880, H = 452;
            var bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb);
            var hs = (r != null && r.Score != null) ? r.Score : (r != null ? HardwareScorer.Evaluate(r) : new HardwareScore());

            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;

                var fullRect = new Rectangle(0, 0, W, H);
                bool light = PoeTheme.IsLight;
                using (var bg = new LinearGradientBrush(fullRect,
                    light ? Color.FromArgb(255, 255, 255) : Color.FromArgb(14, 12, 18),
                    light ? Color.FromArgb(247, 244, 236) : Color.FromArgb(24, 19, 28),
                    25f))
                    g.FillRectangle(bg, fullRect);

                // Тонкое золотое свечение под эмблемой ранга
                Color rankColor = PoeScoreCard.ColorForScore(hs.Overall);
                using (var gp = new GraphicsPath())
                {
                    gp.AddEllipse(18, 52, 260, 260);
                    using (var pgb = new PathGradientBrush(gp))
                    {
                        pgb.CenterColor = Color.FromArgb(light ? 28 : 44, rankColor);
                        pgb.SurroundColors = new[] { Color.FromArgb(0, rankColor) };
                        g.FillPath(pgb, gp);
                    }
                }

                // Лёгкий водяной знак рыцаря справа
                DrawKnightOverlay(g, W, H);

                // Двойная бронзово-золотая рамка + угловые акценты
                using (var pOut = new Pen(PoeTheme.BorderGold, 1.5f))
                    g.DrawRectangle(pOut, 8, 8, W - 17, H - 17);
                using (var pIn = new Pen(light ? Color.FromArgb(224, 206, 168) : PoeTheme.BorderBronze, 1f))
                    g.DrawRectangle(pIn, 14, 14, W - 29, H - 29);
                PoeTheme.DrawCornerAccents(g, new Rectangle(8, 8, W - 16, H - 16), PoeTheme.BorderGold, 14);

                string serif = PoeTheme.FontDisplay.FontFamily.Name;
                string ui = PoeTheme.FontBody.FontFamily.Name;
                string uiBold = PoeTheme.FontBodyBold.FontFamily.Name;

                using (var fTitle = new Font(serif, 15.5f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var fSub = new Font(ui, 11.5f, FontStyle.Regular, GraphicsUnit.Pixel))
                using (var fBadge = new Font(uiBold, 11f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var fScore = new Font(serif, 46f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var fRank = new Font(serif, 18f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var fTarget = new Font(uiBold, 14f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var fBarLbl = new Font(uiBold, 12f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var fSpecLbl = new Font(uiBold, 10f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var fSpecVal = new Font(uiBold, 12.2f, FontStyle.Regular, GraphicsUnit.Pixel))
                using (var bGold = new SolidBrush(PoeTheme.Gold))
                using (var bGoldSoft = new SolidBrush(PoeTheme.GoldSoft))
                using (var bGoldMuted = new SolidBrush(PoeTheme.GoldMuted))
                using (var bText = new SolidBrush(PoeTheme.TextPrimary))
                using (var bMuted = new SolidBrush(PoeTheme.TextMuted))
                using (var bRank = new SolidBrush(rankColor))
                using (var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                using (var sfRight = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
                using (var sfLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                {
                    // Заголовок
                    PoeTheme.DrawDiamond(g, 38f, 40f, 5.5f, PoeTheme.Gold);
                    g.DrawString(Loc.T("shr.card_title"), fTitle, bGold, new RectangleF(52, 27, 560, 26), sfLeft);
                    string stamp = DateTime.Now.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);
                    g.DrawString(stamp, fSub, bGoldMuted, new RectangleF(W - 180, 29, 146, 22), sfRight);

                    using (var div = new LinearGradientBrush(new Rectangle(28, 60, W - 56, 1),
                        Color.FromArgb(140, PoeTheme.BorderGold), Color.FromArgb(20, PoeTheme.BorderGold), 0f))
                    using (var dp = new Pen(div, 1f))
                        g.DrawLine(dp, 28, 60, W - 28, 60);

                    // Левая часть: ромб с общим баллом и рангом
                    float cx = 148f, cy = 162f, rad = 66f;
                    var outer = new[] { new PointF(cx, cy - rad), new PointF(cx + rad, cy), new PointF(cx, cy + rad), new PointF(cx - rad, cy) };
                    var inner = new[] { new PointF(cx, cy - rad + 7), new PointF(cx + rad - 7, cy), new PointF(cx, cy + rad - 7), new PointF(cx - rad + 7, cy) };
                    using (var fbr = new SolidBrush(light ? Color.FromArgb(248, 255, 255, 255) : Color.FromArgb(236, 13, 11, 17))) g.FillPolygon(fbr, outer);
                    using (var p1 = new Pen(rankColor, 2.4f)) g.DrawPolygon(p1, outer);
                    using (var p2 = new Pen(Color.FromArgb(125, PoeTheme.BorderGold), 1f)) g.DrawPolygon(p2, inner);

                    g.DrawString(hs.Overall.ToString(CultureInfo.InvariantCulture), fScore, bRank,
                        new RectangleF(cx - 56, cy - 34, 112, 48), sfCenter);
                    g.DrawString(Loc.F("shr.rank_lbl", hs.Rank), fRank, bGoldSoft,
                        new RectangleF(cx - 52, cy + 16, 104, 24), sfCenter);

                    string targetTxt = string.IsNullOrEmpty(hs.TargetKey) ? "" : Loc.T(hs.TargetKey);
                    g.DrawString(targetTxt, fTarget, bText, new RectangleF(28, 240, 240, 22), sfCenter);

                    if (hs.Weakest != null)
                    {
                        string wk = Loc.F("sc2.weak", hs.Weakest.Label, hs.Weakest.Score);
                        using (var bw = new SolidBrush(hs.Weakest.Score < 60 ? PoeTheme.Warn : PoeTheme.TextMuted))
                            g.DrawString(wk, fSub, bw, new RectangleF(28, 263, 240, 18), sfCenter);
                    }

                    // Вертикальный разделитель
                    using (var vp = new Pen(PoeTheme.BorderSubtle, 1f))
                        g.DrawLine(vp, 286, 80, 286, 280);

                    // Правая часть: 5 шкал компонентов
                    int bx = 314, bwArea = W - bx - 36, by = 82, rowStep = 40;
                    for (int i = 0; i < hs.All.Count; i++)
                    {
                        var c = hs.All[i];
                        Color cc = PoeScoreCard.ColorForScore(c.Score);
                        int ry = by + i * rowStep;

                        using (var bLbl = new SolidBrush(hs.Weakest == c && c.Score < 72 ? PoeTheme.Warn : PoeTheme.GoldSoft))
                            g.DrawString(c.Label.ToUpperInvariant(), fBarLbl, bLbl, new RectangleF(bx, ry, 108, 17), sfLeft);

                        g.DrawString(c.Detail ?? "", fSub, bMuted, new RectangleF(bx + 108, ry, bwArea - 168, 17), sfLeft);

                        using (var bVal = new SolidBrush(cc))
                            g.DrawString(c.Score.ToString(CultureInfo.InvariantCulture) + " / 100", fBarLbl, bVal,
                                new RectangleF(bx + bwArea - 62, ry, 62, 17), sfRight);

                        var track = new Rectangle(bx, ry + 20, bwArea, 10);
                        using (var tbr = new SolidBrush(light ? Color.FromArgb(255, 236, 230, 216) : Color.FromArgb(235, 11, 10, 15)))
                            g.FillRectangle(tbr, track);
                        int fw = Math.Max(3, (int)Math.Round((bwArea - 2) * (Math.Max(0, Math.Min(100, c.Score)) / 100.0)));
                        var fill = new Rectangle(bx + 1, ry + 21, fw, 8);
                        using (var fbr = new LinearGradientBrush(fill, PoeTheme.Blend(cc, Color.Black, 0.35f), cc, 0f))
                            g.FillRectangle(fbr, fill);
                        using (var tp = new Pen(PoeTheme.BorderBronze, 1f))
                            g.DrawRectangle(tp, track);
                        using (var tk = new Pen(light ? Color.FromArgb(100, 255, 255, 255) : Color.FromArgb(80, 10, 9, 12), 1f))
                        {
                            g.DrawLine(tk, bx + bwArea / 4, ry + 21, bx + bwArea / 4, ry + 29);
                            g.DrawLine(tk, bx + bwArea / 2, ry + 21, bx + bwArea / 2, ry + 29);
                            g.DrawLine(tk, bx + bwArea * 3 / 4, ry + 21, bx + bwArea * 3 / 4, ry + 29);
                        }
                    }

                    // Нижняя панель характеристик (3x2)
                    var specBox = new Rectangle(28, 298, W - 56, 102);
                    using (var sbr = new SolidBrush(light ? Color.FromArgb(240, 255, 255, 255) : Color.FromArgb(198, 12, 11, 16)))
                        g.FillRectangle(sbr, specBox);
                    using (var sp = new Pen(PoeTheme.BorderBronze, 1f))
                        g.DrawRectangle(sp, specBox);

                    string cpuTxt = r != null ? ShortHardware(r.CpuName) : "—";
                    string gpuTxt = (r != null && r.MainGpu != null) ? ShortHardware(r.MainGpu.Name) + (r.MainGpu.VramMB > 0 ? " · " + (r.MainGpu.VramMB / 1024) + " GB" : "") : "—";
                    string ramTxt = r != null ? string.Format(CultureInfo.InvariantCulture, "{0} {1}{2}",
                        Util.Bytes(r.RamTotalMB * 1048576L), r.RamType != "?" ? r.RamType : "RAM",
                        r.RamConfigured > 0 ? " @ " + r.RamConfigured + " MT/s" : "") : "—";
                    string dispTxt = r != null ? string.Format(CultureInfo.InvariantCulture, "{0}×{1} @ {2} Hz",
                        r.Display.Width, r.Display.Height, r.Display.Refresh) : "—";
                    string rendTxt = ReadRenderer(r, plan);
                    string netLabel = (bestPing != null && bestPing.Ok) ? Loc.T("shr.gateway") : Loc.T("sc2.disk").ToUpperInvariant();
                    string netVal = (bestPing != null && bestPing.Ok)
                        ? string.Format(CultureInfo.InvariantCulture, "{0} · {1} ms (±{2})", bestPing.Name, bestPing.AvgMs, bestPing.JitterMs)
                        : (r != null && r.Game != null ? r.Game.DriveType + (r.Game.DriveFreeBytes > 0 ? " · " + Util.Bytes(r.Game.DriveFreeBytes) : "") : "—");

                    var cells = new[]
                    {
                        Tuple.Create("CPU", cpuTxt),
                        Tuple.Create("GPU", gpuTxt),
                        Tuple.Create("RAM", ramTxt),
                        Tuple.Create(Loc.T("shr.display"), dispTxt),
                        Tuple.Create(Loc.T("shr.renderer"), rendTxt),
                        Tuple.Create(netLabel, netVal)
                    };

                    int cellW = specBox.Width / 3;
                    int cellH = specBox.Height / 2;
                    using (var gridP = new Pen(PoeTheme.BorderSubtle, 1f))
                    {
                        g.DrawLine(gridP, specBox.Left + cellW, specBox.Top + 10, specBox.Left + cellW, specBox.Bottom - 10);
                        g.DrawLine(gridP, specBox.Left + cellW * 2, specBox.Top + 10, specBox.Left + cellW * 2, specBox.Bottom - 10);
                        g.DrawLine(gridP, specBox.Left + 14, specBox.Top + cellH, specBox.Right - 14, specBox.Top + cellH);
                    }

                    for (int i = 0; i < cells.Length; i++)
                    {
                        int col = i % 3;
                        int row = i / 3;
                        int tx = specBox.Left + col * cellW + 16;
                        int ty = specBox.Top + row * cellH + 8;
                        int tw = cellW - 28;
                        g.DrawString(cells[i].Item1, fSpecLbl, bGoldMuted, new RectangleF(tx, ty, tw, 14), sfLeft);
                        g.DrawString(cells[i].Item2, fSpecVal, bText, new RectangleF(tx, ty + 16, tw, 20), sfLeft);
                    }

                    // Футер
                    g.DrawString("POE2 Optimizer · Unofficial", fBadge, bGoldSoft, new RectangleF(30, 412, 340, 20), sfLeft);
                    g.DrawString(Loc.T("shr.footer_right"), fSub, bMuted, new RectangleF(W - 390, 412, 360, 20), sfRight);
                }
            }
            return bmp;
        }

        static void DrawKnightOverlay(Graphics g, int w, int h)
        {
            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Poe2Optimizer.bg_knight.png"))
                {
                    if (s == null) return;
                    using (var raw = new Bitmap(s))
                    using (var ia = new ImageAttributes())
                    {
                        var cm = new ColorMatrix { Matrix33 = PoeTheme.IsLight ? 0.045f : 0.085f };
                        ia.SetColorMatrix(cm, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
                        int side = h - 20;
                        int x = w - side + 60;
                        g.DrawImage(raw, new Rectangle(x, 10, side, side), 0, 0, raw.Width, raw.Height, GraphicsUnit.Pixel, ia);
                    }
                }
            }
            catch { }
        }

        static string ShortHardware(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "—";
            return s.Replace("(R)", "").Replace("(TM)", "").Replace("CPU ", "")
                .Replace("Processor", "").Replace("11th Gen ", "").Replace("12th Gen ", "")
                .Replace("13th Gen ", "").Replace("14th Gen ", "").Replace("NVIDIA GeForce ", "")
                .Replace("AMD Radeon ", "").Replace("  ", " ").Trim();
        }

        static string ReadRenderer(SystemReport r, Plan plan)
        {
            try
            {
                if (r != null && r.Game != null && r.Game.ConfigExists && File.Exists(r.Game.ConfigPath))
                {
                    var ini = IniFile.Load(r.Game.ConfigPath);
                    string v = ini.Get("DISPLAY", "renderer_type");
                    if (!string.IsNullOrWhiteSpace(v)) return v.Trim();
                }
            }
            catch { }
            if (plan != null)
            {
                var ch = plan.Changes.FirstOrDefault(x => string.Equals(x.Key, "renderer_type", StringComparison.OrdinalIgnoreCase));
                if (ch != null && !string.IsNullOrWhiteSpace(ch.NewValue)) return ch.NewValue;
            }
            return "DirectX12";
        }
    }
}

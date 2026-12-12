using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;

namespace Poe2Optimizer
{
    public class PatchDriftInfo
    {
        public Profile Profile = Profile.MaxFps;
        public string ProfileName = "";
        public int ChangedCount;
        public DateTime AppliedAt;
        public List<string> Keys = new List<string>();
    }

    public static class Engine
    {
        static string AppliedStatePath { get { return Path.Combine(Util.AppDataRoot, "last_applied.txt"); } }

        public class Result
        {
            public bool Ok;
            public string BackupDir;
            public List<string> Done = new List<string>();
            public List<string> Errors = new List<string>();
            public string ReportPath;
        }

        public static Result Apply(SystemReport r, Plan plan, List<Tweak> tweaks, PlanOptions o)
        {
            var res = new Result();
            if (GameLocator.IsGameRunning())
            {
                res.Errors.Add(Loc.T("eng.running"));
                return res;
            }
            BackupSession s;
            try { s = BackupSession.Create(); }
            catch (Exception ex) { res.Errors.Add(Loc.F("eng.bak_err", ex.Message)); return res; }
            res.BackupDir = s.Dir;

            var changes = plan.Changes.Where(c => c.Enabled).ToList();
            if (changes.Count > 0 && r.Game.ConfigExists)
            {
                try
                {
                    s.BackupIni(r.Game.ConfigPath);
                    if (LootFilterAuditor.IncludeInBackup) s.BackupFilters(r.Game.ConfigPath);
                    GameOptimizer.Apply(r.Game.ConfigPath, changes);
                    foreach (var c in changes)
                    {
                        string line = Loc.F("eng.cfg_line", c.Title, c.Key, c.OldValue, c.NewValue);
                        s.Log.Add("Config: " + c.Key + ": " + c.OldValue + " -> " + c.NewValue);
                        res.Done.Add(line);
                    }
                    SaveAppliedState(o, changes);
                }
                catch (Exception ex) { res.Errors.Add(Loc.F("eng.cfg_err", ex.Message)); }
            }

            foreach (var t in tweaks.Where(x => x.Available && x.Recommended))
            {
                int before = s.Log.Count;
                try
                {
                    t.Apply(s);
                    res.Done.Add(t.Title);
                }
                catch (Exception ex) { res.Errors.Add(t.Title + ": " + ex.Message); }
                if (s.Log.Count == before) s.Log.Add(Loc.F("eng.no_chg", t.Title));
            }

            try { s.Finish(); }
            catch (Exception ex) { res.Errors.Add(Loc.F("eng.script_err", ex.Message)); }
            try
            {
                res.ReportPath = Path.Combine(s.Dir, Loc.Current == "ru" ? "ОТЧЁТ.txt" : "REPORT.txt");
                File.WriteAllText(res.ReportPath, Report.Build(r, plan, tweaks, res), new UTF8Encoding(true));
            }
            catch { }
            res.Ok = res.Errors.Count == 0;
            return res;
        }

        public static bool BackupFiltersOnly(string configPath, out string backupDir, out int count)
        {
            backupDir = "";
            count = 0;
            string srcDir = !string.IsNullOrEmpty(configPath) ? Path.GetDirectoryName(configPath) : null;
            if (string.IsNullOrEmpty(srcDir) || !Directory.Exists(srcDir)) return false;
            string[] files;
            try { files = Directory.GetFiles(srcDir, "*.filter", SearchOption.TopDirectoryOnly); }
            catch { return false; }
            if (files.Length == 0) return false;
            string stamp = "Filters_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
            string dir = Path.Combine(BackupSession.BackupsRoot, stamp);
            int n = 2;
            while (Directory.Exists(dir)) dir = Path.Combine(BackupSession.BackupsRoot, stamp + "_" + n++);
            Directory.CreateDirectory(dir);
            foreach (var f in files)
            {
                try
                {
                    File.Copy(f, Path.Combine(dir, Path.GetFileName(f)), true);
                    count++;
                }
                catch { }
            }
            backupDir = dir;
            return count > 0;
        }

        static void SaveAppliedState(PlanOptions o, List<PlannedChange> changes)
        {
            try
            {
                Directory.CreateDirectory(Util.AppDataRoot);
                var lines = new List<string>();
                lines.Add("#profile=" + (o != null ? o.Profile.ToString() : "MaxFps"));
                lines.Add("#date=" + DateTime.Now.ToString("o", System.Globalization.CultureInfo.InvariantCulture));
                foreach (var c in changes)
                    lines.Add(c.Key + "=" + c.NewValue);
                File.WriteAllLines(AppliedStatePath, lines, Encoding.UTF8);
            }
            catch { }
        }

        public static PatchDriftInfo CheckPatchDrift(string configPath)
        {
            try
            {
                if (string.IsNullOrEmpty(configPath) || !File.Exists(configPath) || !File.Exists(AppliedStatePath))
                    return null;
                var ini = IniFile.Load(configPath);
                var info = new PatchDriftInfo();
                foreach (var ln in File.ReadAllLines(AppliedStatePath, Encoding.UTF8))
                {
                    if (ln.StartsWith("#profile="))
                    {
                        Profile pr;
                        string raw = ln.Substring(9).Trim();
                        if (Enum.TryParse(raw, true, out pr))
                        {
                            info.Profile = pr;
                            info.ProfileName = GameOptimizer.ProfileRu(pr);
                        }
                        else
                        {
                            info.ProfileName = raw;
                        }
                        continue;
                    }
                    if (ln.StartsWith("#date="))
                    {
                        DateTime dt;
                        if (DateTime.TryParse(ln.Substring(6).Trim(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind, out dt))
                            info.AppliedAt = dt;
                        continue;
                    }
                    int eq = ln.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = ln.Substring(0, eq).Trim();
                    string expected = ln.Substring(eq + 1).Trim();
                    string sec, foundKey, cur;
                    if (ini.Find(new[] { key }, out sec, out foundKey, out cur) &&
                        !string.Equals(cur.Trim(), expected, StringComparison.OrdinalIgnoreCase))
                    {
                        info.ChangedCount++;
                        info.Keys.Add(key);
                    }
                }
                return info.ChangedCount > 0 ? info : null;
            }
            catch { return null; }
        }

        public static int ClearShaderCache(SystemReport r, out long freedBytes, out List<string> errors)
        {
            freedBytes = 0;
            errors = new List<string>();
            int clearedDirs = 0;
            foreach (var d in r.Game.ShaderCacheDirs.ToList())
            {
                if (!Directory.Exists(d)) continue;
                long freed;
                int failed;
                int removed = Util.ClearDirContents(d, out freed, out failed);
                freedBytes += freed;
                if (removed > 0) clearedDirs++;
                if (failed > 0) errors.Add(Loc.F("eng.skip_busy", Path.GetFileName(d), Loc.Plural(failed, "pl.busy")));
            }
            r.Game.ShaderCacheDirs.RemoveAll(d => !Directory.Exists(d));
            r.Game.ShaderCacheBreakdown.Clear();
            long totalLeft = 0;
            foreach (var d in r.Game.ShaderCacheDirs)
            {
                long sz = Util.DirSize(d);
                r.Game.ShaderCacheBreakdown.Add(new KeyValuePair<string, long>(Path.GetFileName(d), sz));
                totalLeft += sz;
            }
            r.Game.ShaderCacheBytes = totalLeft;
            return clearedDirs;
        }

        public static string SummarizeBackup(string dir, bool isOriginal)
        {
            if (isOriginal) return Loc.T("eng.sum_orig");
            try
            {
                string logPath = Path.Combine(dir, "changes.log");
                if (File.Exists(logPath))
                {
                    var lines = File.ReadAllLines(logPath);
                    int cfg = lines.Count(l => l.StartsWith("Конфиг:", StringComparison.OrdinalIgnoreCase) || l.StartsWith("Config:", StringComparison.OrdinalIgnoreCase));
                    int reset = lines.Count(l => l.IndexOf("сброшен к заводскому", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("reset to default", StringComparison.OrdinalIgnoreCase) >= 0);
                    int reg = lines.Count(l => l.IndexOf("Реестр", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("HKCU", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("HKLM", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("HKEY_", StringComparison.OrdinalIgnoreCase) >= 0);
                    int pwr = lines.Count(l => l.IndexOf("Схема питания", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("Boost", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("power", StringComparison.OrdinalIgnoreCase) >= 0);
                    int shd = lines.Count(l => l.IndexOf("кэш шейдеров", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("shader", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("DXCache", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("着色器", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("셰이더", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("シェーダー", StringComparison.OrdinalIgnoreCase) >= 0);
                    if (reset > 0) return Loc.T("eng.sum_reset");
                    var parts = new List<string>();
                    if (cfg > 0) parts.Add(Loc.Plural(cfg, "pl.cfg"));
                    if (reg + pwr > 0) parts.Add(Loc.Plural(reg + pwr, "pl.tw"));
                    if (shd > 0) parts.Add(Loc.T("eng.sum_shd"));
                    if (parts.Count > 0) return string.Join(" · ", parts);
                }
            }
            catch { }
            return Loc.T("eng.sum_def");
        }

        public static bool RunRestore(string dir, out string error)
        {
            error = null;
            string ps1 = Path.Combine(dir, "restore.ps1");
            if (!File.Exists(ps1)) { error = Loc.T("eng.no_ps1"); return false; }
            try
            {
                var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + ps1 + "\"");
                psi.UseShellExecute = true;
                Process.Start(psi);
                return true;
            }
            catch (Exception ex) { error = ex.Message; return false; }
        }

        public static string ResetGameConfig(SystemReport r)
        {
            if (GameLocator.IsGameRunning()) throw new Exception(Loc.T("eng.close"));
            if (!File.Exists(r.Game.ConfigPath)) throw new Exception(Loc.T("eng.no_cfg"));
            var s = BackupSession.Create();
            s.BackupIni(r.Game.ConfigPath);
            string renamed = r.Game.ConfigPath + ".reset_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".bak";
            File.Move(r.Game.ConfigPath, renamed);
            s.Log.Add("Config reset to default (renamed to " + Path.GetFileName(renamed) + ")");
            s.Finish();
            try { if (File.Exists(AppliedStatePath)) File.Delete(AppliedStatePath); } catch { }
            return s.Dir;
        }
    }

    public static class Report
    {
        static string Sev(Severity s)
        {
            switch (s)
            {
                case Severity.Ok: return Loc.T("rep.sev_ok");
                case Severity.Warning: return Loc.T("rep.sev_warn");
                case Severity.Critical: return Loc.T("rep.sev_crit");
                default: return Loc.T("rep.sev_info");
            }
        }

        public static string Findings(SystemReport r)
        {
            var sb = new StringBuilder();
            foreach (var grp in r.Findings.GroupBy(f => f.Category))
            {
                sb.AppendLine("── " + grp.Key + " ──");
                foreach (var f in grp) sb.AppendLine(Sev(f.Level) + f.Text);
                sb.AppendLine();
            }
            return sb.ToString();
        }

        public static string Sheet(Plan plan)
        {
            var sb = new StringBuilder();
            foreach (var n in plan.Notes) sb.AppendLine("• " + n);
            sb.AppendLine();
            foreach (var s in plan.Sheet)
            {
                string status = s.WillChange ? Loc.T("rep.will") : s.AlreadyOk ? Loc.T("rep.ok") : s.Note;
                sb.AppendLine(string.Format("{0,-42} {1,-30} [{2}]", s.Title, s.Value, status));
                sb.AppendLine("      " + s.Reason);
            }
            return sb.ToString();
        }

        public static string Build(SystemReport r, Plan plan, List<Tweak> tweaks, Engine.Result res)
        {
            var sb = new StringBuilder();
            sb.AppendLine(Loc.T("rep.title"));
            sb.AppendLine(Loc.T("rep.sub"));
            sb.AppendLine(Loc.F("rep.date", DateTime.Now.ToString("dd.MM.yyyy HH:mm")));
            sb.AppendLine(new string('=', 70));
            sb.AppendLine();
            sb.AppendLine(Loc.T("rep.sec_sys"));
            sb.AppendLine(Findings(r));
            if (r.ThrottleTested) { sb.AppendLine(Loc.T("rep.sec_thr")); sb.AppendLine(r.ThrottleSummary); sb.AppendLine(); }
            if (r.MonitorDone) { sb.AppendLine(Loc.T("rep.sec_mon")); sb.AppendLine(r.MonitorSummary); sb.AppendLine(); }
            if (plan != null) { sb.AppendLine(Loc.T("rep.sec_game")); sb.AppendLine(Sheet(plan)); }
            if (res != null)
            {
                sb.AppendLine(Loc.T("rep.sec_done"));
                foreach (var d in res.Done) sb.AppendLine("  ✓ " + d);
                foreach (var e in res.Errors) sb.AppendLine("  ✕ " + e);
                sb.AppendLine();
                sb.AppendLine(Loc.T("rep.undo"));
                sb.AppendLine("  " + res.BackupDir);
                sb.AppendLine(Loc.F("rep.undo_orig", BackupSession.OriginalDir));
            }
            else if (tweaks != null)
            {
                sb.AppendLine(Loc.T("rep.sec_tw"));
                foreach (var t in tweaks)
                    sb.AppendLine((t.Available ? (t.Recommended ? "  [x] " : "  [ ] ") : "  [-] ") + t.Title + (t.Available ? "" : " (" + t.UnavailableReason + ")"));
            }
            return sb.ToString();
        }
    }
}

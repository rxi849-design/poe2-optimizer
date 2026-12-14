using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;

namespace Poe2Optimizer
{
    public class RegEntry
    {
        public RegistryHive Hive;
        public string Path = "";
        public string Name = "";
        public bool Existed;
        public RegistryValueKind Kind;
        public string Value = "";      // DWORD -> число, String -> строка
        public string CreatedRoot;      // самый верхний ключ, созданный программой (удаляется при откате)
        public string Id { get { return "REG|" + Hive + "|" + Path.ToLowerInvariant() + "|" + Name.ToLowerInvariant(); } }
    }

    public class BoostEntry { public string Scheme = ""; public int Ac = -1, Dc = -1; public string Id { get { return "BOOST|" + Scheme; } } }

    public class PowerSettingEntry
    {
        public string Scheme = "";
        public string Subgroup = "";
        public string Setting = "";
        public int Ac = -1;
        public int Dc = -1;
        public string Id { get { return "PWR|" + Scheme.ToLowerInvariant() + "|" + Subgroup.ToLowerInvariant() + "|" + Setting.ToLowerInvariant(); } }
    }

    /// <summary>Сессия бэкапа: перед каждым изменением запоминает исходное состояние и генерирует автономный скрипт отката.</summary>
    public class BackupSession
    {
        public string Dir;
        public string IniOriginalPath;   // где лежал конфиг
        public List<RegEntry> Reg = new List<RegEntry>();
        public List<BoostEntry> Boost = new List<BoostEntry>();
        public List<PowerSettingEntry> PowerSettings = new List<PowerSettingEntry>();
        public string OrigPowerScheme;
        public List<string> CreatedSchemes = new List<string>();
        public List<string> Log = new List<string>();

        public static string BackupsRoot { get { return System.IO.Path.Combine(Util.AppDataRoot, "Backups"); } }
        public static string OriginalDir { get { return System.IO.Path.Combine(BackupsRoot, "_ORIGINAL (заводские)"); } }

        public static BackupSession Create()
        {
            var s = new BackupSession();
            string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
            string dir = System.IO.Path.Combine(BackupsRoot, stamp);
            int n = 2;
            while (Directory.Exists(dir)) dir = System.IO.Path.Combine(BackupsRoot, stamp + "_" + n++);
            s.Dir = dir;
            Directory.CreateDirectory(s.Dir);
            return s;
        }

        // ---------- снапшоты ----------
        public void BackupIni(string path)
        {
            if (!File.Exists(path)) return;
            IniOriginalPath = path;
            File.Copy(path, System.IO.Path.Combine(Dir, System.IO.Path.GetFileName(path)), true);
            Directory.CreateDirectory(OriginalDir);
            string orig = System.IO.Path.Combine(OriginalDir, System.IO.Path.GetFileName(path));
            if (!File.Exists(orig)) File.Copy(path, orig, false);
        }

        public int BackupFilters(string configPath)
        {
            string srcDir = !string.IsNullOrEmpty(configPath) ? System.IO.Path.GetDirectoryName(configPath) : null;
            if (string.IsNullOrEmpty(srcDir) || !Directory.Exists(srcDir)) return 0;
            string[] files;
            try { files = Directory.GetFiles(srcDir, "*.filter", SearchOption.TopDirectoryOnly); }
            catch { return 0; }
            if (files.Length == 0) return 0;
            string dstDir = System.IO.Path.Combine(Dir, "Filters");
            Directory.CreateDirectory(dstDir);
            int copied = 0;
            foreach (var f in files)
            {
                try
                {
                    File.Copy(f, System.IO.Path.Combine(dstDir, System.IO.Path.GetFileName(f)), true);
                    copied++;
                }
                catch { }
            }
            if (copied > 0) Log.Add("Лут-фильтры (.filter): скопировано " + copied + " шт. → Filters\\");
            return copied;
        }

        public void SetReg(RegistryHive hive, string path, string name, object value, RegistryValueKind kind)
        {
            var e = new RegEntry { Hive = hive, Path = path, Name = name };
            object old; RegistryValueKind oldKind;
            if (Util.RegTryRead(hive, path, name, out old, out oldKind) && (oldKind == RegistryValueKind.DWord || oldKind == RegistryValueKind.String))
            {
                e.Existed = true; e.Kind = oldKind;
                e.Value = oldKind == RegistryValueKind.DWord ? Convert.ToInt32(old).ToString() : old.ToString();
            }
            else if (old != null) throw new Exception("Значение " + name + " имеет неподдерживаемый тип, пропущено ради безопасности.");
            else
            {
                e.Existed = false;
                // найти самый верхний несуществующий ключ
                string p = path; string created = null;
                while (!string.IsNullOrEmpty(p) && !Util.RegKeyExists(hive, p))
                {
                    created = p;
                    int i = p.LastIndexOf('\\');
                    p = i > 0 ? p.Substring(0, i) : null;
                }
                e.CreatedRoot = created;
            }
            if (!Reg.Any(x => x.Id == e.Id)) Reg.Add(e);
            Util.RegWrite(hive, path, name, value, kind);
            Log.Add("Реестр: " + Util.HiveName(hive) + "\\" + path + " → " + name + " = " + value);
        }

        public void SetActiveScheme(string current, string target)
        {
            if (OrigPowerScheme == null) OrigPowerScheme = current;
            int ec;
            Util.Run("powercfg", "/setactive " + target, 15000, out ec);
            if (ec != 0) throw new Exception("powercfg /setactive вернул код " + ec);
            Log.Add("Схема питания: " + current + " → " + target);
        }

        public void SetBoost(string scheme, int ac)
        {
            var b = new BoostEntry { Scheme = scheme };
            int oac, odc;
            if (!PowerUtil.QueryBoost(scheme, out oac, out odc)) throw new Exception("Не удалось прочитать режим Turbo Boost.");
            b.Ac = oac; b.Dc = odc;
            if (!Boost.Any(x => x.Id == b.Id)) Boost.Add(b);
            int ec;
            Util.Run("powercfg", "/setacvalueindex " + scheme + " SUB_PROCESSOR PERFBOOSTMODE " + ac, 15000, out ec);
            if (ec != 0) throw new Exception("powercfg вернул код " + ec);
            Util.Run("powercfg", "/setactive " + scheme, 15000, out ec);
            Log.Add("Режим ускорения CPU (от сети): " + oac + " → " + ac);
        }

        public void SetPowerAc(string scheme, string subgroup, string setting, int ac, string label)
        {
            if (string.IsNullOrEmpty(scheme)) scheme = PowerUtil.GetActiveSchemeGuid();
            if (string.IsNullOrEmpty(scheme)) throw new Exception("Не удалось определить активную схему питания.");
            int oac, odc;
            if (!PowerUtil.QueryAcDc(scheme, subgroup, setting, out oac, out odc))
                throw new Exception("Не удалось прочитать параметр питания " + setting + ".");
            var pe = new PowerSettingEntry { Scheme = scheme, Subgroup = subgroup, Setting = setting, Ac = oac, Dc = odc };
            if (!PowerSettings.Any(x => x.Id == pe.Id)) PowerSettings.Add(pe);
            int ec;
            Util.Run("powercfg", "/setacvalueindex " + scheme + " " + subgroup + " " + setting + " " + ac, 15000, out ec);
            if (ec != 0) throw new Exception("powercfg вернул код " + ec);
            Util.Run("powercfg", "/setactive " + scheme, 15000, out ec);
            Log.Add("Питание (" + (label ?? setting) + ", AC): " + oac + " → " + ac);
        }

        // ---------- скрипты отката ----------
        public void Finish()
        {
            WriteScripts(Dir, IniOriginalPath, File.Exists(System.IO.Path.Combine(Dir, IniName)) ? IniName : null, Reg, Boost, OrigPowerScheme, CreatedSchemes,
                "Откат к состоянию ПЕРЕД оптимизацией от " + DateTime.Now.ToString("dd.MM.yyyy HH:mm"), PowerSettings);
            File.WriteAllLines(System.IO.Path.Combine(Dir, "changes.log"), Log, new UTF8Encoding(true));
            MergeIntoOriginal();
        }

        string IniName { get { return IniOriginalPath == null ? "poe2_production_Config.ini" : System.IO.Path.GetFileName(IniOriginalPath); } }

        void MergeIntoOriginal()
        {
            Directory.CreateDirectory(OriginalDir);
            string stateFile = System.IO.Path.Combine(OriginalDir, "state.dat");
            var st = OriginalState.Load(stateFile);
            if (st.IniPath == null && IniOriginalPath != null) st.IniPath = IniOriginalPath;
            foreach (var e in Reg) if (!st.Reg.Any(x => x.Id == e.Id)) st.Reg.Add(e);
            foreach (var b in Boost) if (!st.Boost.Any(x => x.Id == b.Id)) st.Boost.Add(b);
            foreach (var ps in PowerSettings) if (!st.PowerSettings.Any(x => x.Id == ps.Id)) st.PowerSettings.Add(ps);
            if (st.PowerScheme == null && OrigPowerScheme != null) st.PowerScheme = OrigPowerScheme;
            foreach (var c in CreatedSchemes) if (!st.Created.Contains(c)) st.Created.Add(c);
            st.Save(stateFile);
            string iniFile = st.IniPath != null && File.Exists(System.IO.Path.Combine(OriginalDir, System.IO.Path.GetFileName(st.IniPath))) ? System.IO.Path.GetFileName(st.IniPath) : null;
            WriteScripts(OriginalDir, st.IniPath, iniFile, st.Reg, st.Boost, st.PowerScheme, st.Created,
                "Полный откат к ЗАВОДСКОМУ состоянию (до первого запуска POE2 Optimizer)", st.PowerSettings);
        }

        static string PsStr(string s) { return "'" + (s ?? "").Replace("'", "''") + "'"; }

        static string PsPath(RegistryHive hive, string path)
        {
            return (hive == RegistryHive.LocalMachine ? "HKLM:\\" : "HKCU:\\") + path;
        }

        public static void WriteScripts(string dir, string iniTarget, string iniFileName, List<RegEntry> reg, List<BoostEntry> boost,
            string origScheme, List<string> created, string title, List<PowerSettingEntry> powerSettings = null)
        {
            var pwrList = powerSettings ?? new List<PowerSettingEntry>();
            bool needAdmin = reg.Any(x => x.Hive == RegistryHive.LocalMachine) || boost.Count > 0 || pwrList.Count > 0;
            var sb = new StringBuilder();
            sb.AppendLine("# POE2 Optimizer — " + title);
            sb.AppendLine("# Скрипт автономный: работает даже без программы. Запускайте через RESTORE.cmd");
            sb.AppendLine("$ErrorActionPreference = 'Continue'");
            sb.AppendLine("$Host.UI.RawUI.WindowTitle = 'POE2 Optimizer — восстановление'");
            if (needAdmin)
            {
                sb.AppendLine("$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)");
                sb.AppendLine("if (-not $isAdmin) { Start-Process powershell.exe -Verb RunAs -ArgumentList ('-NoProfile -ExecutionPolicy Bypass -File \"' + $PSCommandPath + '\"'); exit }");
            }
            sb.AppendLine("Write-Host " + PsStr(title) + " -ForegroundColor Cyan");
            sb.AppendLine("$names = @(" + string.Join(",", GameLocator.ProcessNames.Select(x => PsStr(x)).ToArray()) + ")");
            sb.AppendLine("if (Get-Process -Name $names -ErrorAction SilentlyContinue) { Write-Host 'Path of Exile 2 запущена. Закройте игру и запустите восстановление снова.' -ForegroundColor Red; if (-not $env:POE2OPT_NOPAUSE) { Read-Host 'Enter — выход' }; exit 2 }");
            sb.AppendLine("function Set-Reg($p, $n, $t, $v) { if (-not (Test-Path -LiteralPath $p)) { New-Item -Path $p -Force | Out-Null }; New-ItemProperty -LiteralPath $p -Name $n -PropertyType $t -Value $v -Force | Out-Null; Write-Host ('  восстановлено: ' + $n) }");
            sb.AppendLine("function Del-Reg($p, $n) { if (Test-Path -LiteralPath $p) { Remove-ItemProperty -LiteralPath $p -Name $n -ErrorAction SilentlyContinue; Write-Host ('  удалено: ' + $n) } }");
            sb.AppendLine("function Del-Key($p) { if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Recurse -Force -ErrorAction SilentlyContinue; Write-Host ('  удалён ключ: ' + $p) } }");

            if (!string.IsNullOrEmpty(iniFileName) && !string.IsNullOrEmpty(iniTarget))
            {
                sb.AppendLine("Write-Host 'Конфиг игры...'");
                sb.AppendLine("$src = Join-Path $PSScriptRoot " + PsStr(iniFileName));
                sb.AppendLine("$dst = " + PsStr(iniTarget));
                sb.AppendLine("if (Test-Path -LiteralPath $src) { if (Test-Path -LiteralPath $dst) { Set-ItemProperty -LiteralPath $dst -Name IsReadOnly -Value $false -ErrorAction SilentlyContinue }; New-Item -ItemType Directory -Force -Path (Split-Path -Parent $dst) | Out-Null; Copy-Item -LiteralPath $src -Destination $dst -Force; Write-Host '  конфиг восстановлен' }");
                sb.AppendLine("$fltSrc = Join-Path $PSScriptRoot 'Filters'");
                sb.AppendLine("if (Test-Path -LiteralPath $fltSrc) { $fltDst = Split-Path -Parent $dst; New-Item -ItemType Directory -Force -Path $fltDst | Out-Null; Copy-Item -Path (Join-Path $fltSrc '*.filter') -Destination $fltDst -Force -ErrorAction SilentlyContinue; Write-Host '  лут-фильтры восстановлены' }");
            }
            if (reg.Count > 0)
            {
                sb.AppendLine("Write-Host 'Реестр...'");
                foreach (var e in reg)
                {
                    string p = PsPath(e.Hive, e.Path);
                    if (e.Existed)
                    {
                        string t = e.Kind == RegistryValueKind.DWord ? "DWord" : "String";
                        string v;
                        if (e.Kind == RegistryValueKind.DWord)
                        {
                            int dv;
                            v = int.TryParse(e.Value, out dv) ? unchecked((uint)dv).ToString(System.Globalization.CultureInfo.InvariantCulture) : e.Value;
                        }
                        else v = PsStr(e.Value);
                        sb.AppendLine("Set-Reg " + PsStr(p) + " " + PsStr(e.Name) + " " + t + " " + v);
                    }
                    else if (e.CreatedRoot != null) sb.AppendLine("Del-Key " + PsStr(PsPath(e.Hive, e.CreatedRoot)));
                    else sb.AppendLine("Del-Reg " + PsStr(p) + " " + PsStr(e.Name));
                }
            }
            if (boost.Count > 0 || pwrList.Count > 0 || !string.IsNullOrEmpty(origScheme) || created.Count > 0)
            {
                sb.AppendLine("Write-Host 'Электропитание...'");
                foreach (var b in boost)
                {
                    if (b.Ac >= 0) sb.AppendLine("powercfg /setacvalueindex " + b.Scheme + " SUB_PROCESSOR PERFBOOSTMODE " + b.Ac);
                    if (b.Dc >= 0) sb.AppendLine("powercfg /setdcvalueindex " + b.Scheme + " SUB_PROCESSOR PERFBOOSTMODE " + b.Dc);
                }
                foreach (var ps in pwrList)
                {
                    if (ps.Ac >= 0) sb.AppendLine("powercfg /setacvalueindex " + ps.Scheme + " " + ps.Subgroup + " " + ps.Setting + " " + ps.Ac);
                    if (ps.Dc >= 0) sb.AppendLine("powercfg /setdcvalueindex " + ps.Scheme + " " + ps.Subgroup + " " + ps.Setting + " " + ps.Dc);
                }
                if (!string.IsNullOrEmpty(origScheme)) sb.AppendLine("powercfg /setactive " + origScheme + "; Write-Host '  схема питания восстановлена'");
                else if (boost.Count > 0 || pwrList.Count > 0) sb.AppendLine("powercfg /setactive SCHEME_CURRENT");
                foreach (var c in created)
                    if (c != origScheme) sb.AppendLine("powercfg /delete " + c + " 2>$null");
            }
            sb.AppendLine("Write-Host ''");
            sb.AppendLine("Write-Host 'Готово. Все изменения откатены.' -ForegroundColor Green");
            sb.AppendLine("if (-not $env:POE2OPT_NOPAUSE) { Read-Host 'Enter — выход' }");
            File.WriteAllText(System.IO.Path.Combine(dir, "restore.ps1"), sb.ToString(), new UTF8Encoding(true));

            string cmd = "@echo off\r\nchcp 65001 >nul\r\npowershell.exe -NoProfile -ExecutionPolicy Bypass -File \"%~dp0restore.ps1\"\r\n";
            File.WriteAllText(System.IO.Path.Combine(dir, "RESTORE.cmd"), cmd, new UTF8Encoding(false));

            var readme = new StringBuilder();
            readme.AppendLine(title);
            readme.AppendLine();
            readme.AppendLine("Чтобы откатить изменения: закройте Path of Exile 2 и дважды кликните RESTORE.cmd.");
            readme.AppendLine("Программа для этого не нужна.");
            File.WriteAllText(System.IO.Path.Combine(dir, "ПРОЧТИ.txt"), readme.ToString(), new UTF8Encoding(true));
        }
    }

    /// <summary>Накопительное «заводское» состояние: первое увиденное значение каждого изменённого параметра.</summary>
    public class OriginalState
    {
        public string IniPath;
        public string PowerScheme;
        public List<string> Created = new List<string>();
        public List<RegEntry> Reg = new List<RegEntry>();
        public List<BoostEntry> Boost = new List<BoostEntry>();
        public List<PowerSettingEntry> PowerSettings = new List<PowerSettingEntry>();

        static string E(string s) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(s ?? "")); }
        static string D(string s) { return Encoding.UTF8.GetString(Convert.FromBase64String(s)); }

        public static OriginalState Load(string file)
        {
            var st = new OriginalState();
            if (!File.Exists(file)) return st;
            foreach (var line in File.ReadAllLines(file))
            {
                var p = line.Split('\t');
                try
                {
                    switch (p[0])
                    {
                        case "INI": st.IniPath = D(p[1]); break;
                        case "SCHEME": st.PowerScheme = p[1]; break;
                        case "CREATED": st.Created.Add(p[1]); break;
                        case "BOOST": st.Boost.Add(new BoostEntry { Scheme = p[1], Ac = int.Parse(p[2]), Dc = int.Parse(p[3]) }); break;
                        case "PWR":
                            st.PowerSettings.Add(new PowerSettingEntry { Scheme = p[1], Subgroup = p[2], Setting = p[3], Ac = int.Parse(p[4]), Dc = int.Parse(p[5]) });
                            break;
                        case "REG":
                            var e = new RegEntry
                            {
                                Hive = (RegistryHive)Enum.Parse(typeof(RegistryHive), p[1]),
                                Path = D(p[2]), Name = D(p[3]), Existed = p[4] == "1",
                                Kind = (RegistryValueKind)Enum.Parse(typeof(RegistryValueKind), p[5]),
                                Value = D(p[6])
                            };
                            string cr = D(p[7]);
                            e.CreatedRoot = cr == "" ? null : cr;
                            st.Reg.Add(e);
                            break;
                    }
                }
                catch { }
            }
            return st;
        }

        public void Save(string file)
        {
            var l = new List<string>();
            if (IniPath != null) l.Add("INI\t" + E(IniPath));
            if (PowerScheme != null) l.Add("SCHEME\t" + PowerScheme);
            foreach (var c in Created) l.Add("CREATED\t" + c);
            foreach (var b in Boost) l.Add("BOOST\t" + b.Scheme + "\t" + b.Ac + "\t" + b.Dc);
            foreach (var ps in PowerSettings) l.Add("PWR\t" + ps.Scheme + "\t" + ps.Subgroup + "\t" + ps.Setting + "\t" + ps.Ac + "\t" + ps.Dc);
            foreach (var e in Reg)
                l.Add("REG\t" + e.Hive + "\t" + E(e.Path) + "\t" + E(e.Name) + "\t" + (e.Existed ? "1" : "0") + "\t" + e.Kind + "\t" + E(e.Value) + "\t" + E(e.CreatedRoot));
            File.WriteAllLines(file, l);
        }
    }

    public static class BackupList
    {
        public static List<string> All()
        {
            var list = new List<string>();
            try
            {
                if (!Directory.Exists(BackupSession.BackupsRoot)) return list;
                if (File.Exists(Path.Combine(BackupSession.OriginalDir, "restore.ps1"))) list.Add(BackupSession.OriginalDir);
                foreach (var d in Directory.GetDirectories(BackupSession.BackupsRoot).OrderByDescending(x => x))
                    if (d != BackupSession.OriginalDir && File.Exists(Path.Combine(d, "restore.ps1"))) list.Add(d);
            }
            catch { }
            return list;
        }
    }
}

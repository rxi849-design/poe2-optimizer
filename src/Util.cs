using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Poe2Optimizer
{
    public static class Util
    {
        public static bool IsAdmin()
        {
            try
            {
                var p = new WindowsPrincipal(WindowsIdentity.GetCurrent());
                return p.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        // ---------- WMI ----------
        public static List<ManagementBaseObject> Wmi(string scope, string query)
        {
            var list = new List<ManagementBaseObject>();
            try
            {
                using (var s = new ManagementObjectSearcher(scope, query))
                {
                    s.Options.Timeout = TimeSpan.FromSeconds(15);
                    using (var col = s.Get())
                    {
                        foreach (ManagementBaseObject o in col) list.Add(o);
                    }
                }
            }
            catch { }
            return list;
        }

        public static string S(ManagementBaseObject o, string prop)
        {
            try { object v = o[prop]; return v == null ? "" : v.ToString().Trim(); } catch { return ""; }
        }

        public static long L(ManagementBaseObject o, string prop)
        {
            try { object v = o[prop]; if (v == null) return 0; return Convert.ToInt64(v); } catch { return 0; }
        }

        public static object Obj(ManagementBaseObject o, string prop)
        {
            try { return o[prop]; } catch { return null; }
        }

        // ---------- Registry ----------
        public static object RegRead(RegistryHive hive, string path, string name)
        {
            try
            {
                using (var b = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                using (var k = b.OpenSubKey(path))
                {
                    return k == null ? null : k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                }
            }
            catch { return null; }
        }

        public static bool RegTryRead(RegistryHive hive, string path, string name, out object value, out RegistryValueKind kind)
        {
            value = null; kind = RegistryValueKind.Unknown;
            try
            {
                using (var b = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                using (var k = b.OpenSubKey(path))
                {
                    if (k == null) return false;
                    value = k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                    if (value == null) return false;
                    kind = k.GetValueKind(name);
                    return true;
                }
            }
            catch { return false; }
        }

        public static int RegInt(RegistryHive hive, string path, string name, int def)
        {
            object v = RegRead(hive, path, name);
            if (v is int) return (int)v;
            if (v is long) return (int)(long)v;
            var s = v as string;
            int x;
            if (s != null && int.TryParse(s, out x)) return x;
            return def;
        }

        public static bool RegKeyExists(RegistryHive hive, string path)
        {
            try
            {
                using (var b = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                using (var k = b.OpenSubKey(path)) return k != null;
            }
            catch { return false; }
        }

        public static void RegWrite(RegistryHive hive, string path, string name, object value, RegistryValueKind kind)
        {
            using (var b = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
            using (var k = b.CreateSubKey(path))
            {
                if (k == null) throw new Exception(Loc.F("util.reg_err", path));
                k.SetValue(name, value, kind);
            }
        }

        public static string HiveName(RegistryHive hive)
        {
            switch (hive)
            {
                case RegistryHive.CurrentUser: return "HKEY_CURRENT_USER";
                case RegistryHive.LocalMachine: return "HKEY_LOCAL_MACHINE";
                default: return hive.ToString();
            }
        }

        // ---------- Processes ----------
        public static string Run(string file, string args, int timeoutMs, out int exitCode)
        {
            exitCode = -1;
            try
            {
                var psi = new ProcessStartInfo(file, args);
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.CreateNoWindow = true;
                try { psi.StandardOutputEncoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.OEMCodePage); } catch { }
                using (var p = Process.Start(psi))
                {
                    Task<string> o = p.StandardOutput.ReadToEndAsync();
                    Task<string> e = p.StandardError.ReadToEndAsync();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                        return "";
                    }
                    o.Wait(2000); e.Wait(2000);
                    exitCode = p.ExitCode;
                    return o.Status == TaskStatus.RanToCompletion ? o.Result : "";
                }
            }
            catch { return ""; }
        }

        public static string Run(string file, string args)
        {
            int ec;
            return Run(file, args, 15000, out ec);
        }

        // ---------- Files ----------
        public static long DirSize(string dir)
        {
            long total = 0;
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return 0;
            DirSizeRec(dir, ref total);
            return total;
        }

        static void DirSizeRec(string dir, ref long total)
        {
            string[] files;
            try { files = Directory.GetFiles(dir); }
            catch { return; }
            foreach (var f in files)
            {
                try { total += new FileInfo(f).Length; } catch { }
            }
            string[] dirs;
            try { dirs = Directory.GetDirectories(dir); }
            catch { return; }
            foreach (var sub in dirs) DirSizeRec(sub, ref total);
        }

        public static string Bytes(long b)
        {
            if (b < 0) return "?";
            double v = b;
            string[] u = Loc.ByteUnits();
            int i = 0;
            while (v >= 1024 && i < u.Length - 1) { v /= 1024; i++; }
            return v.ToString(i == 0 ? "0" : "0.#", CultureInfo.InvariantCulture) + " " + u[i];
        }

        public static string Plural(int n, string one, string few, string many)
        {
            int m100 = Math.Abs(n) % 100;
            int m10 = m100 % 10;
            if (m100 >= 11 && m100 <= 19) return n + " " + many;
            if (m10 == 1) return n + " " + one;
            if (m10 >= 2 && m10 <= 4) return n + " " + few;
            return n + " " + many;
        }

        /// <summary>Безопасно очищает содержимое папки, сохраняя саму папку и пропуская занятые файлы.</summary>
        public static int ClearDirContents(string dir, out long freedBytes, out int failedFiles)
        {
            freedBytes = 0;
            failedFiles = 0;
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return 0;
            return ClearDirRec(dir, false, ref freedBytes, ref failedFiles);
        }

        static int ClearDirRec(string dir, bool removeSelf, ref long freedBytes, ref int failedFiles)
        {
            int removed = 0;
            string[] files;
            try { files = Directory.GetFiles(dir); }
            catch { failedFiles++; return 0; }
            foreach (var f in files)
            {
                long len = 0;
                try { len = new FileInfo(f).Length; } catch { }
                try
                {
                    var attr = File.GetAttributes(f);
                    if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, attr & ~FileAttributes.ReadOnly);
                    File.Delete(f);
                    freedBytes += len;
                    removed++;
                }
                catch { failedFiles++; }
            }
            string[] dirs;
            try { dirs = Directory.GetDirectories(dir); }
            catch { return removed; }
            foreach (var sub in dirs)
                removed += ClearDirRec(sub, true, ref freedBytes, ref failedFiles);
            if (removeSelf)
            {
                try { if (Directory.GetFileSystemEntries(dir).Length == 0) Directory.Delete(dir, false); } catch { }
            }
            return removed;
        }

        public static string AppDataRoot
        {
            get
            {
                string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (string.IsNullOrEmpty(docs)) docs = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(docs, "POE2 Optimizer");
            }
        }

        public static string Ps(string s)
        {
            return "'" + (s ?? "").Replace("'", "''") + "'";
        }
    }
}

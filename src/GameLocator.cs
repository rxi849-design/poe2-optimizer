using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Poe2Optimizer
{
    public static class GameLocator
    {
        public const string SteamAppId = "2694490";
        public static readonly string[] ProcessNames =
        {
            "PathOfExile", "PathOfExileSteam", "PathOfExile_x64", "PathOfExile_x64Steam", "PathOfExileEGS", "PathOfExile_KG", "PathOfExile_x64EGS"
        };

        public static void Locate(SystemReport r)
        {
            var g = r.Game;
            var candidates = new List<KeyValuePair<string, string>>();

            // 1) GGG standalone
            foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
            {
                var loc = Util.RegRead(hive, @"Software\GrindingGearGames\Path of Exile 2", "InstallLocation") as string;
                if (!string.IsNullOrEmpty(loc)) candidates.Add(new KeyValuePair<string, string>(loc, "Standalone (GGG)"));
            }
            // 2) Uninstall entries
            foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
            {
                foreach (var root in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
                {
                    try
                    {
                        using (var b = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
                        using (var k = b.OpenSubKey(root))
                        {
                            if (k == null) continue;
                            foreach (var sub in k.GetSubKeyNames())
                            {
                                using (var s = k.OpenSubKey(sub))
                                {
                                    if (s == null) continue;
                                    string dn = s.GetValue("DisplayName") as string ?? "";
                                    if (dn.IndexOf("Path of Exile 2", StringComparison.OrdinalIgnoreCase) < 0 && sub != "Steam App " + SteamAppId) continue;
                                    string il = s.GetValue("InstallLocation") as string;
                                    if (!string.IsNullOrEmpty(il)) candidates.Add(new KeyValuePair<string, string>(il, sub.StartsWith("Steam") ? "Steam" : "Standalone"));
                                }
                            }
                        }
                    }
                    catch { }
                }
            }
            // 3) Steam libraries
            foreach (var lib in SteamLibraries())
                candidates.Add(new KeyValuePair<string, string>(Path.Combine(lib, @"steamapps\common\Path of Exile 2"), "Steam"));
            // 4) Типовые пути
            try
            {
                foreach (var d in DriveInfo.GetDrives().Where(x => x.DriveType == DriveType.Fixed && x.IsReady))
                {
                    string root = d.RootDirectory.FullName;
                    string[] rel =
                    {
                        @"Program Files (x86)\Grinding Gear Games\Path of Exile 2", @"Program Files\Grinding Gear Games\Path of Exile 2",
                        @"Grinding Gear Games\Path of Exile 2", @"Games\Path of Exile 2", @"Path of Exile 2",
                        @"SteamLibrary\steamapps\common\Path of Exile 2", @"Steam\steamapps\common\Path of Exile 2",
                        @"Games\SteamLibrary\steamapps\common\Path of Exile 2", @"Program Files (x86)\Steam\steamapps\common\Path of Exile 2"
                    };
                    foreach (var rr in rel) candidates.Add(new KeyValuePair<string, string>(Path.Combine(root, rr), rr.Contains("steam") ? "Steam" : "Standalone"));
                }
            }
            catch { }

            foreach (var c in candidates)
            {
                try
                {
                    string dir = c.Key.Trim().Trim('"');
                    if (!Directory.Exists(dir)) continue;
                    var exes = Directory.GetFiles(dir, "PathOfExile*.exe", SearchOption.TopDirectoryOnly);
                    bool hasData = File.Exists(Path.Combine(dir, "Content.ggpk")) || Directory.Exists(Path.Combine(dir, "Bundles2"));
                    if (exes.Length == 0 && !hasData) continue;
                    g.InstallDir = dir;
                    g.Source = c.Value;
                    g.Exes.AddRange(exes);
                    break;
                }
                catch { }
            }

            // Конфиг
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            g.DocumentsOnOneDrive = docs.IndexOf("OneDrive", StringComparison.OrdinalIgnoreCase) >= 0;
            string cfgDir = Path.Combine(docs, @"My Games\Path of Exile 2");
            g.ConfigPath = Path.Combine(cfgDir, "poe2_production_Config.ini");
            try
            {
                if (!File.Exists(g.ConfigPath) && Directory.Exists(cfgDir))
                {
                    var any = Directory.GetFiles(cfgDir, "*production_Config.ini");
                    if (any.Length > 0) g.ConfigPath = any[0];
                }
            }
            catch { }
            g.ConfigExists = File.Exists(g.ConfigPath);

            // Кэш шейдеров PoE 2 (Shaders / Pipelines LMDB в новых версиях + legacy ShaderCache* / CachedHLSLShaders*)
            var cacheRoots = new List<string>
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Path of Exile 2"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Path of Exile 2")
            };
            if (g.ConfigExists)
            {
                try
                {
                    var ini = IniFile.Load(g.ConfigPath);
                    string cSec, cKey, cVal;
                    if (ini.Find(new[] { "cache_directory" }, out cSec, out cKey, out cVal) && !string.IsNullOrWhiteSpace(cVal))
                    {
                        string customDir = cVal.Trim().Trim('"');
                        if (Directory.Exists(customDir)) cacheRoots.Add(customDir);
                    }
                }
                catch { }
            }
            var seenCacheDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] exactCacheNames = { "Shaders", "Pipelines" };
            string[] globCacheNames = { "ShaderCache*", "CachedHLSLShaders*" };
            foreach (var p in cacheRoots.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    if (!Directory.Exists(p)) continue;
                    var found = new List<string>();
                    foreach (var name in exactCacheNames)
                    {
                        string full = Path.Combine(p, name);
                        if (Directory.Exists(full)) found.Add(full);
                    }
                    foreach (var pat in globCacheNames)
                        found.AddRange(Directory.GetDirectories(p, pat));

                    foreach (var d in found)
                    {
                        if (!seenCacheDirs.Add(d)) continue;
                        long sz = Util.DirSize(d);
                        g.ShaderCacheDirs.Add(d);
                        g.ShaderCacheBreakdown.Add(new KeyValuePair<string, long>(Path.GetFileName(d), sz));
                        g.ShaderCacheBytes += sz;
                    }
                }
                catch { }
            }

            // Кэш шейдеров NVIDIA DXCache (отдельный необязательный твик)
            if (r.MainGpu != null && r.MainGpu.Vendor == Vendor.Nvidia)
            {
                try
                {
                    string nvDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"NVIDIA\DXCache");
                    if (Directory.Exists(nvDir))
                    {
                        g.NvidiaCacheDir = nvDir;
                        g.NvidiaCacheBytes = Util.DirSize(nvDir);
                    }
                }
                catch { }
            }

            g.IsRunning = IsGameRunning();

            if (g.InstallDir != null)
            {
                try
                {
                    var root = Path.GetPathRoot(g.InstallDir);
                    g.DriveLetter = root.Substring(0, 1).ToUpperInvariant();
                    g.DriveFreeBytes = new DriveInfo(root).AvailableFreeSpace;
                    g.DriveType = DetectDriveType(g.DriveLetter[0]);
                }
                catch { }
            }
        }

        public static bool IsGameRunning()
        {
            foreach (var n in ProcessNames)
            {
                try { if (Process.GetProcessesByName(n).Length > 0) return true; } catch { }
            }
            return false;
        }

        public static List<string> ExeNames(SystemReport r)
        {
            var names = new List<string>();
            foreach (var e in r.Game.Exes) names.Add(Path.GetFileName(e));
            if (names.Count == 0) { names.Add("PathOfExile.exe"); names.Add("PathOfExileSteam.exe"); }
            return names;
        }

        static IEnumerable<string> SteamLibraries()
        {
            var libs = new List<string>();
            string steam = Util.RegRead(RegistryHive.CurrentUser, @"Software\Valve\Steam", "SteamPath") as string;
            if (string.IsNullOrEmpty(steam)) steam = Util.RegRead(RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath") as string;
            if (string.IsNullOrEmpty(steam)) return libs;
            steam = steam.Replace('/', '\\');
            libs.Add(steam);
            try
            {
                string vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
                if (File.Exists(vdf))
                {
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                        libs.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
                }
            }
            catch { }
            return libs.Distinct(StringComparer.OrdinalIgnoreCase);
        }

        static string DetectDriveType(char letter)
        {
            try
            {
                uint disk = uint.MaxValue;
                foreach (var p in Util.Wmi("root\\Microsoft\\Windows\\Storage", "SELECT DriveLetter, DiskNumber FROM MSFT_Partition"))
                {
                    object dl = Util.Obj(p, "DriveLetter");
                    if (dl == null) continue;
                    char c = Convert.ToChar(dl);
                    if (char.ToUpperInvariant(c) == letter) { disk = Convert.ToUInt32(Util.Obj(p, "DiskNumber")); break; }
                }
                if (disk == uint.MaxValue) return "unknown";
                foreach (var d in Util.Wmi("root\\Microsoft\\Windows\\Storage", "SELECT DeviceId, MediaType, BusType FROM MSFT_PhysicalDisk"))
                {
                    if (Util.S(d, "DeviceId") != disk.ToString()) continue;
                    long media = Util.L(d, "MediaType"), bus = Util.L(d, "BusType");
                    if (bus == 17) return "NVMe SSD";
                    if (media == 4) return bus == 7 ? "USB SSD" : "SATA SSD";
                    if (media == 3) return bus == 7 ? "USB HDD" : "HDD";
                    return bus == 7 ? "USB" : "unknown";
                }
            }
            catch { }
            return "unknown";
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Poe2Optimizer
{
    public static class Scanner
    {
        public static SystemReport Scan(Action<string> progress)
        {
            var r = new SystemReport();
            r.IsAdmin = Util.IsAdmin();
            Step(progress, "ОС..."); ScanOs(r);
            Step(progress, "Процессор..."); ScanCpu(r);
            Step(progress, "Видеокарта..."); ScanGpu(r);
            Step(progress, "Оперативная память и XMP..."); ScanRam(r);
            Step(progress, "Монитор..."); ScanDisplay(r);
            Step(progress, "Питание..."); ScanPower(r);
            Step(progress, "Настройки Windows..."); ScanWindows(r);
            Step(progress, "Фоновые программы..."); ScanBackground(r);
            Step(progress, "Поиск Path of Exile 2..."); GameLocator.Locate(r);
            Step(progress, "Анализ..."); Advisor.Analyze(r);
            Step(progress, "Готово");
            return r;
        }

        static void Step(Action<string> p, string s) { if (p != null) p(s); }

        // ================= OS =================
        static void ScanOs(SystemReport r)
        {
            foreach (var o in Util.Wmi("root\\CIMV2", "SELECT Caption, BuildNumber FROM Win32_OperatingSystem"))
            {
                r.OsName = Util.S(o, "Caption");
                int b; int.TryParse(Util.S(o, "BuildNumber"), out b); r.OsBuild = b;
            }
            r.IsWin11 = r.OsBuild >= 22000;
            Fallbacks.Os(r);
        }

        // ================= CPU =================
        static void ScanCpu(SystemReport r)
        {
            int cores = 0, threads = 0;
            foreach (var o in Util.Wmi("root\\CIMV2", "SELECT Name, Manufacturer, NumberOfCores, NumberOfLogicalProcessors, MaxClockSpeed FROM Win32_Processor"))
            {
                if (r.CpuName == "") r.CpuName = Regex.Replace(Util.S(o, "Name"), "\\s+", " ");
                cores += (int)Util.L(o, "NumberOfCores");
                threads += (int)Util.L(o, "NumberOfLogicalProcessors");
                r.CpuBaseMHz = (int)Util.L(o, "MaxClockSpeed");
                string m = Util.S(o, "Manufacturer").ToLowerInvariant();
                r.CpuVendor = m.Contains("intel") ? Vendor.Intel : (m.Contains("amd") ? Vendor.Amd : Vendor.Unknown);
            }
            if (threads == 0) threads = Environment.ProcessorCount;
            if (cores == 0) cores = threads;
            r.CpuCores = cores; r.CpuThreads = threads;
            if (r.CpuName == "") Fallbacks.Cpu(r);
            RateCpu(r);
        }

        public static void RateCpu(SystemReport r)
        {
            string n = r.CpuName;
            double perCore = -1;
            Match m;

            if ((m = Regex.Match(n, @"Ultra\s*[3579]\s*(\d)(\d{2})([A-Z]*)", RegexOptions.IgnoreCase)).Success)
            {
                int series = int.Parse(m.Groups[1].Value);
                perCore = series >= 2 ? 88 : 75;
                MobileSuffix(r, m.Groups[3].Value);
            }
            else if ((m = Regex.Match(n, @"i[3579]-(\d{4,5})([A-Z]*)", RegexOptions.IgnoreCase)).Success)
            {
                string d = m.Groups[1].Value;
                int gen = d.Length == 5 ? int.Parse(d.Substring(0, 2)) : int.Parse(d.Substring(0, 1));
                int[] table = { 30, 30, 30, 30, 30, 38, 38, 42, 52, 52, 56, 64, 80, 88, 90 };
                perCore = gen < table.Length ? table[gen] : 90;
                MobileSuffix(r, m.Groups[2].Value);
                if (gen >= 12 && r.CpuThreads < r.CpuCores * 2) r.CpuHybrid = true;
            }
            else if ((m = Regex.Match(n, @"Ryzen\s+AI", RegexOptions.IgnoreCase)).Success)
            {
                perCore = 90; r.CpuMobile = true;
            }
            else if ((m = Regex.Match(n, @"Ryzen\s+(?:Threadripper\s+)?(?:PRO\s+)?[3579]?\s*(?:PRO\s+)?(\d)(\d{3})\s*(X3D|XT|X|GE|G|U|HX|HS|H|F)?", RegexOptions.IgnoreCase)).Success)
            {
                int series = int.Parse(m.Groups[1].Value);
                string model = m.Groups[1].Value + m.Groups[2].Value;
                string suf = m.Groups[3].Value.ToUpperInvariant();
                int[] table = { 35, 35, 40, 58, 62, 78, 78, 92, 88, 98 };
                perCore = table[series];
                if (suf == "X3D")
                {
                    r.CpuX3D = true; perCore += 18;
                    if (model == "7900" || model == "7950" || model == "9900" || model == "9950") r.CpuDualCcdX3D = true;
                }
                MobileSuffix(r, suf);
            }
            else if (Regex.IsMatch(n, "Celeron|Pentium|Atom|Athlon|N100|N200|N95", RegexOptions.IgnoreCase))
            {
                perCore = 25; r.CpuLowPower = true;
            }

            if (perCore < 0)
            {
                double ghz = r.CpuBaseMHz / 1000.0;
                perCore = Math.Max(25, Math.Min(70, ghz * 17));
            }
            if (r.CpuMobile) perCore *= r.CpuLowPower ? 0.75 : 0.9;

            int eff = Math.Min(r.CpuCores, 12);
            double idx = perCore * (0.65 + 0.35 * eff / 8.0);
            if (r.CpuThreads <= 4) idx *= 0.8;
            r.CpuIndex = (int)Math.Round(idx);
            r.CpuTier = idx < 40 ? 1 : idx < 55 ? 2 : idx < 72 ? 3 : idx < 90 ? 4 : 5;
        }

        static void MobileSuffix(SystemReport r, string suf)
        {
            suf = (suf ?? "").ToUpperInvariant();
            if (suf.StartsWith("U") || suf == "Y" || suf.StartsWith("V")) { r.CpuMobile = true; r.CpuLowPower = true; }
            else if (suf.StartsWith("H") || suf == "P" || suf == "HS") r.CpuMobile = true;
        }

        // ================= GPU =================
        static readonly object[] GpuTable = new object[]
        {
            // NVIDIA RTX 50
            "rtx 5090", 330, "rtx 5080", 250, "rtx 5070 ti", 215, "rtx 5070", 175, "rtx 5060 ti", 140, "rtx 5060", 120, "rtx 5050", 95,
            // RTX 40
            "rtx 4090", 300, "rtx 4080", 230, "rtx 4070 ti", 190, "rtx 4070 super", 175, "rtx 4070", 160, "rtx 4060 ti", 130, "rtx 4060", 110, "rtx 4050", 85,
            // RTX 30
            "rtx 3090", 190, "rtx 3080 ti", 180, "rtx 3080", 170, "rtx 3070 ti", 145, "rtx 3070", 135, "rtx 3060 ti", 120, "rtx 3060", 100, "rtx 3050", 70,
            // RTX 20
            "rtx 2080 ti", 140, "rtx 2080", 120, "rtx 2070", 105, "rtx 2060", 85,
            // GTX
            "gtx 1660", 65, "gtx 1650", 45, "gtx 1080 ti", 100, "gtx 1080", 80, "gtx 1070", 70, "gtx 1060", 50, "gtx 1050", 30,
            "gtx 980", 45, "gtx 970", 40, "gtx 960", 28, "gtx 950", 22, "mx", 15,
            // AMD
            "rx 9070 xt", 220, "rx 9070", 190, "rx 9060 xt", 130, "rx 9060", 110,
            "rx 7900 xtx", 250, "rx 7900 xt", 215, "rx 7900 gre", 175, "rx 7800 xt", 170, "rx 7700 xt", 145, "rx 7600", 105,
            "rx 6950", 180, "rx 6900", 175, "rx 6800 xt", 165, "rx 6800", 145, "rx 6750", 120, "rx 6700", 115, "rx 6650", 100,
            "rx 6600 xt", 100, "rx 6600", 90, "rx 6500", 45, "rx 6400", 35,
            "rx 5700 xt", 95, "rx 5700", 85, "rx 5600", 75, "rx 5500", 50, "rx 590", 52, "rx 580", 50, "rx 570", 42, "rx 480", 48, "rx 470", 40,
            "vega 64", 70, "vega 56", 62, "radeon vii", 95,
            "890m", 48, "880m", 44, "780m", 40, "760m", 34, "680m", 35, "660m", 28,
            // Intel
            "arc b580", 115, "arc b570", 100, "arc a770", 105, "arc a750", 95, "arc a580", 85, "arc a380", 40, "arc a310", 28,
            "arc 140v", 40, "arc 130v", 34, "arc(tm) graphics", 32, "arc graphics", 32,
            "iris xe", 18, "iris", 14, "uhd", 10, "hd graphics", 7,
            "radeon(tm) graphics", 25, "radeon graphics", 25, "vega 8", 15, "vega 11", 18
        };

        public static int GpuPerf(string name)
        {
            string n = Regex.Replace(name.ToLowerInvariant().Replace("geforce", "").Replace("nvidia", "").Replace("amd", "").Replace("radeon rx", "rx"), "\\s+", " ").Trim();
            n = n.Replace("rtx5", "rtx 5").Replace("rtx4", "rtx 4").Replace("rtx3", "rtx 3");
            for (int i = 0; i < GpuTable.Length; i += 2)
            {
                if (n.Contains((string)GpuTable[i])) return (int)GpuTable[i + 1];
            }
            return 0;
        }

        static void ScanGpu(SystemReport r)
        {
            var vramByName = ReadVramFromRegistry();
            foreach (var o in Util.Wmi("root\\CIMV2", "SELECT Name, AdapterRAM, DriverVersion, DriverDate, PNPDeviceID, AdapterCompatibility FROM Win32_VideoController"))
            {
                long a = Util.L(o, "AdapterRAM");
                if (a < 0) a += 4294967296L;
                DateTime? date = null;
                string dd = Util.S(o, "DriverDate");
                if (dd.Length >= 14) { try { date = ManagementDateTimeConverter.ToDateTime(dd); } catch { } }
                AddGpu(r, Util.S(o, "Name"), Util.S(o, "PNPDeviceID"), vramByName, a, Util.S(o, "DriverVersion"), date);
            }
            if (r.Gpus.Count == 0)   // WMI недоступен — WinAPI + реестр
                foreach (var kv in Fallbacks.DisplayAdapters()) AddGpu(r, kv.Key, kv.Value, vramByName, 0, "", null);

            r.MainGpu = r.Gpus.OrderByDescending(x => x.PerfIndex).FirstOrDefault();
            if (r.MainGpu == null)
            {
                r.MainGpu = new GpuInfo { Name = "Не определена", PerfIndex = 80, Tier = 3 };
            }
            r.HybridGraphics = r.Gpus.Any(x => x.IsIntegrated) && r.Gpus.Any(x => !x.IsIntegrated);
        }

        static void AddGpu(SystemReport r, string name, string pnpId, Dictionary<string, long> vramByName, long adapterRam, string driverVersion, DateTime? driverDate)
        {
            var g = new GpuInfo();
            g.Name = (name ?? "").Trim();
            string pnp = (pnpId ?? "").ToUpperInvariant();
            string ln = g.Name.ToLowerInvariant();
            if (g.Name == "" || pnp.StartsWith("ROOT\\") || ln.Contains("basic display") || ln.Contains("basic render") ||
                ln.Contains("remote") || ln.Contains("virtual") || ln.Contains("parsec") || ln.Contains("dummy") || ln.Contains("indirect")) return;
            if (r.Gpus.Any(x => x.Name == g.Name)) return;
            if (pnp.Contains("VEN_10DE") || ln.Contains("nvidia") || ln.Contains("geforce")) g.Vendor = Vendor.Nvidia;
            else if (pnp.Contains("VEN_1002") || ln.Contains("amd") || ln.Contains("radeon")) g.Vendor = Vendor.Amd;
            else if (pnp.Contains("VEN_8086") || ln.Contains("intel")) g.Vendor = Vendor.Intel;

            long vram;
            g.VramMB = vramByName.TryGetValue(g.Name, out vram) && vram > 0 ? vram / (1024 * 1024) : adapterRam / (1024 * 1024);
            g.DriverVersion = driverVersion ?? "";
            g.DriverDate = driverDate;
            if (!g.DriverDate.HasValue) g.DriverDate = DriverDateFromRegistry(g.Name);

            g.IsIntegrated =
                (g.Vendor == Vendor.Intel && !ln.Contains("arc a") && !ln.Contains("arc b") && !Regex.IsMatch(ln, "arc\\(tm\\) [ab]\\d")) ||
                (g.Vendor == Vendor.Amd && (Regex.IsMatch(ln, "radeon\\(tm\\) graphics|radeon graphics|vega \\d+ graphics|\\d{3}m") && !ln.Contains("rx")));
            g.IsLaptopGpu = ln.Contains("laptop") || ln.Contains("mobile") || ln.Contains("max-q");
            g.PerfIndex = GpuPerf(g.Name);
            if (g.PerfIndex == 0) g.PerfIndex = g.IsIntegrated ? 12 : (g.VramMB >= 8000 ? 90 : g.VramMB >= 4000 ? 50 : 30);
            if (g.IsLaptopGpu && !g.IsIntegrated) g.PerfIndex = (int)(g.PerfIndex * 0.7);
            int p = g.PerfIndex;
            g.Tier = p < 35 ? 1 : p < 70 ? 2 : p < 110 ? 3 : p < 170 ? 4 : 5;
            r.Gpus.Add(g);
        }

        static DateTime? DriverDateFromRegistry(string name)
        {
            const string cls = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
            try
            {
                using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var k = b.OpenSubKey(cls))
                {
                    if (k == null) return null;
                    foreach (var sub in k.GetSubKeyNames())
                    {
                        if (!Regex.IsMatch(sub, "^\\d{4}$")) continue;
                        using (var s = k.OpenSubKey(sub))
                        {
                            if (s == null || !string.Equals(s.GetValue("DriverDesc") as string, name, StringComparison.OrdinalIgnoreCase)) continue;
                            DateTime d;
                            if (DateTime.TryParseExact(s.GetValue("DriverDate") as string ?? "", new[] { "M-d-yyyy", "MM-dd-yyyy" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return d;
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        static Dictionary<string, long> ReadVramFromRegistry()
        {
            var d = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            const string cls = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
            try
            {
                using (var b = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var k = b.OpenSubKey(cls))
                {
                    if (k == null) return d;
                    foreach (var sub in k.GetSubKeyNames())
                    {
                        if (!Regex.IsMatch(sub, "^\\d{4}$")) continue;
                        try
                        {
                            using (var s = k.OpenSubKey(sub))
                            {
                                if (s == null) continue;
                                string desc = s.GetValue("DriverDesc") as string;
                                if (string.IsNullOrEmpty(desc)) continue;
                                object q = s.GetValue("HardwareInformation.qwMemorySize");
                                long mem = 0;
                                if (q is long) mem = (long)q;
                                else if (q is byte[] && ((byte[])q).Length >= 8) mem = BitConverter.ToInt64((byte[])q, 0);
                                else
                                {
                                    object m2 = s.GetValue("HardwareInformation.MemorySize");
                                    if (m2 is int) mem = (uint)(int)m2;
                                    else if (m2 is long) mem = (long)m2;
                                    else if (m2 is byte[] && ((byte[])m2).Length >= 4) mem = BitConverter.ToUInt32((byte[])m2, 0);
                                }
                                if (mem > 0 && (!d.ContainsKey(desc) || d[desc] < mem)) d[desc] = mem;
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return d;
        }

        // ================= RAM / XMP =================
        static void ScanRam(SystemReport r)
        {
            foreach (var o in Util.Wmi("root\\CIMV2", "SELECT Capacity, Speed, ConfiguredClockSpeed, SMBIOSMemoryType, Manufacturer, PartNumber, DeviceLocator FROM Win32_PhysicalMemory"))
            {
                var s = new RamStick();
                s.CapacityMB = Util.L(o, "Capacity") / (1024 * 1024);
                s.RatedSpeed = (int)Util.L(o, "Speed");
                s.ConfiguredSpeed = (int)Util.L(o, "ConfiguredClockSpeed");
                if (s.ConfiguredSpeed == 0) s.ConfiguredSpeed = s.RatedSpeed;
                s.SmbiosType = (int)Util.L(o, "SMBIOSMemoryType");
                s.Manufacturer = Util.S(o, "Manufacturer");
                s.PartNumber = Util.S(o, "PartNumber");
                s.Locator = Util.S(o, "DeviceLocator");
                if (s.CapacityMB > 0) r.Ram.Add(s);
            }
            r.RamTotalMB = r.Ram.Sum(x => x.CapacityMB);
            if (r.RamTotalMB == 0)
            {
                foreach (var o in Util.Wmi("root\\CIMV2", "SELECT TotalPhysicalMemory FROM Win32_ComputerSystem"))
                    r.RamTotalMB = Util.L(o, "TotalPhysicalMemory") / (1024 * 1024);
            }
            Fallbacks.Ram(r);
            try { r.RamAvailMB = (long)(new Microsoft.VisualBasic.Devices.ComputerInfo().AvailablePhysicalMemory / (1024UL * 1024UL)); } catch { }
            if (r.Ram.Count == 0) { r.XmpStatus = "unknown"; return; }

            int type = r.Ram[0].SmbiosType;
            r.RamType = type == 34 ? "DDR5" : type == 26 ? "DDR4" : type == 24 ? "DDR3" : type == 35 ? "LPDDR5" : type == 30 ? "LPDDR4" : type == 36 ? "LPDDR5X" : "DDR?";
            r.RamConfigured = r.Ram.Min(x => x.ConfiguredSpeed);
            r.RamRated = r.Ram.Max(x => x.RatedSpeed);

            int partSpeed = 0;
            foreach (var s in r.Ram)
            {
                int ps = SpeedFromPartNumber(s.PartNumber, type);
                if (ps > partSpeed) partSpeed = ps;
            }

            if (type == 30 || type == 35 || type == 36) { r.XmpStatus = "n/a"; return; } // распаянная LPDDR

            int jedecCeil = type == 34 ? 4800 : type == 26 ? 2666 : 1600;
            int target = Math.Max(partSpeed, r.RamRated);
            if (target > r.RamConfigured + 150) r.XmpStatus = "off";
            else if (r.RamConfigured <= jedecCeil) r.XmpStatus = r.IsLaptop ? "n/a" : "likely_off";
            else r.XmpStatus = "on";
        }

        static int SpeedFromPartNumber(string pn, int type)
        {
            if (string.IsNullOrEmpty(pn)) return 0;
            int lo = type == 34 ? 4800 : 2133, hi = type == 34 ? 9000 : 5333;
            int best = 0;
            foreach (Match m in Regex.Matches(pn, "(\\d{4})"))
            {
                int v = int.Parse(m.Groups[1].Value);
                if (v >= lo && v <= hi && v % 100 == 0 || (v >= lo && v <= hi && (v % 100 == 33 || v % 100 == 66))) best = Math.Max(best, v);
            }
            // Kingston Fury: KF436C16..., KF560C36...
            var k = Regex.Match(pn, "^KF(\\d)(\\d{2})C", RegexOptions.IgnoreCase);
            if (best == 0 && k.Success)
            {
                int v = int.Parse(k.Groups[1].Value + k.Groups[2].Value) * 100;
                if (v >= lo && v <= hi) best = v;
            }
            return best;
        }

        // ================= Display =================
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref DEVMODE devMode);

        static void ScanDisplay(SystemReport r)
        {
            var d = r.Display;
            try
            {
                var scr = Screen.PrimaryScreen;
                d.DeviceName = scr.DeviceName;
                var dm = new DEVMODE(); dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
                if (EnumDisplaySettings(scr.DeviceName, -1, ref dm))
                {
                    d.Width = dm.dmPelsWidth; d.Height = dm.dmPelsHeight; d.Refresh = dm.dmDisplayFrequency;
                }
                int max = d.Refresh;
                for (int i = 0; i < 2000; i++)
                {
                    var m = new DEVMODE(); m.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
                    if (!EnumDisplaySettings(scr.DeviceName, i, ref m)) break;
                    if (m.dmPelsWidth == d.Width && m.dmPelsHeight == d.Height && m.dmDisplayFrequency > max) max = m.dmDisplayFrequency;
                }
                d.MaxRefreshAtRes = max;
            }
            catch { }
            if (d.Width == 0)
            {
                foreach (var o in Util.Wmi("root\\CIMV2", "SELECT CurrentHorizontalResolution, CurrentVerticalResolution, CurrentRefreshRate FROM Win32_VideoController"))
                {
                    if (Util.L(o, "CurrentHorizontalResolution") > 0)
                    {
                        d.Width = (int)Util.L(o, "CurrentHorizontalResolution");
                        d.Height = (int)Util.L(o, "CurrentVerticalResolution");
                        d.Refresh = (int)Util.L(o, "CurrentRefreshRate");
                        d.MaxRefreshAtRes = d.Refresh;
                    }
                }
            }
            if (d.Refresh <= 1) d.Refresh = 60;
        }

        // ================= Power =================
        static void ScanPower(SystemReport r)
        {
            foreach (var o in Util.Wmi("root\\CIMV2", "SELECT ChassisTypes FROM Win32_SystemEnclosure"))
            {
                var arr = Util.Obj(o, "ChassisTypes") as ushort[];
                if (arr == null) continue;
                foreach (var t in arr)
                    if (t == 8 || t == 9 || t == 10 || t == 11 || t == 14 || t == 30 || t == 31 || t == 32) r.IsLaptop = true;
            }
            if (!r.IsLaptop && Util.Wmi("root\\CIMV2", "SELECT Name FROM Win32_Battery").Count > 0 && (r.CpuMobile || r.Gpus.Any(g => g.IsLaptopGpu)))
                r.IsLaptop = true;
            Fallbacks.Laptop(r);
            if (r.IsLaptop && r.XmpStatus == "likely_off") r.XmpStatus = "n/a";
            try { r.OnBattery = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline; } catch { }

            string outp = Util.Run("powercfg", "/getactivescheme");
            var m = Regex.Match(outp, "([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})\\s*\\((.*)\\)");
            if (m.Success) { r.PowerSchemeGuid = m.Groups[1].Value.ToLowerInvariant(); r.PowerSchemeName = m.Groups[2].Value.Trim(); }
        }

        // ================= Windows =================
        static void ScanWindows(SystemReport r)
        {
            r.Hags = Util.RegInt(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", -1);
            int gm = Util.RegInt(RegistryHive.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", -1);
            r.GameModeOn = gm != 0;
            int dvr = Util.RegInt(RegistryHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", 0);
            int cap = Util.RegInt(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0);
            r.GameDvrBackgroundOn = cap == 1 || (dvr == 1 && cap != 0);

            foreach (var o in Util.Wmi("root\\Microsoft\\Windows\\DeviceGuard", "SELECT VirtualizationBasedSecurityStatus, SecurityServicesRunning FROM Win32_DeviceGuard"))
            {
                r.VbsRunning = Util.L(o, "VirtualizationBasedSecurityStatus") == 2;
                var running = Util.Obj(o, "SecurityServicesRunning") as uint[];
                if (running != null) r.HvciOn = running.Contains(2u);
            }
            if (!r.HvciOn)
                r.HvciOn = Util.RegInt(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", 0) == 1;

            Fallbacks.Pagefile(r);

            try
            {
                string sysRoot = Path.GetPathRoot(Environment.SystemDirectory);
                if (!string.IsNullOrEmpty(sysRoot))
                {
                    r.SystemDriveLetter = sysRoot.Substring(0, 1).ToUpperInvariant();
                    r.SystemDriveFreeBytes = new DriveInfo(sysRoot).AvailableFreeSpace;
                }
            }
            catch { }

            string[] smi = { Environment.ExpandEnvironmentVariables(@"%SystemRoot%\System32\nvidia-smi.exe"), @"C:\Program Files\NVIDIA Corporation\NVSMI\nvidia-smi.exe" };
            foreach (var p in smi) if (File.Exists(p)) { r.NvidiaSmiPath = p; break; }
        }

        static readonly string[,] KnownBackground =
        {
            { "nzxt cam", "NZXT CAM — известный источник микрофризов (опрос датчиков). Закрывайте на время игры." },
            { "icue", "Corsair iCUE — опрос датчиков/подсветки, иногда даёт статтеры." },
            { "armourycrate", "Armoury Crate — тяжёлый фон; оставьте только режим производительности." },
            { "wallpaper32", "Wallpaper Engine — нагружает GPU; включите паузу при полноэкранных приложениях." },
            { "wallpaper64", "Wallpaper Engine — нагружает GPU; включите паузу при полноэкранных приложениях." },
            { "obs64", "OBS — запись/стрим съедает ресурсы GPU-энкодера и CPU." },
            { "razer synapse", "Razer Synapse — фоновые сервисы, при статтерах закрывайте." },
            { "signalrgb", "SignalRGB — нагрузка на CPU при эффектах подсветки." },
            { "msedge", "Браузер с видео/вкладками использует GPU-декодер и ОЗУ." },
            { "chrome", "Браузер с видео/вкладками использует GPU-декодер и ОЗУ." },
            { "firefox", "Браузер с видео/вкладками использует GPU-декодер и ОЗУ." },
            { "discord", "Discord: отключите оверлей и аппаратное ускорение, если есть статтеры." },
            { "aida64", "AIDA64: частый опрос датчиков может давать микрофризы." },
            { "hwinfo64", "HWiNFO: ставьте интервал опроса ≥ 2000 мс." },
            { "lghub", "Logitech G HUB — иногда грузит CPU." },
            { "onedrive", "OneDrive синхронизирует «Документы», где лежит конфиг PoE 2." },
            { "nvidia overlay", "NVIDIA Overlay — расходует ~300–400 МБ ОЗУ и может давать микрофризы (отключается в NVIDIA App)." },
            { "nvidia share", "NVIDIA Share / GeForce Experience Overlay — может вызывать микрофризы и потреблять ОЗУ/GPU." },
            { "overwolf", "Overwolf — тяжёлый оверлей, частая причина статтеров и расхода ОЗУ." },
            { "rtss", "RivaTuner Statistics Server (RTSS) — оверлей/хук кадра; при вылетах или фризах временно отключите." },
            { "msiafterburner", "MSI Afterburner — мониторинг/оверлей; отключите опрос датчиков энергопотребления, если есть статтеры." },
            { "medal", "Medal — фоновая запись клипов и оверлей нагружают GPU-энкодер и ОЗУ." },
            { "outplayed", "Outplayed — фоновая запись и оверлей Overwolf расходуют ОЗУ и GPU." },
            { "amdow", "AMD Radeon Overlay — при статтерах попробуйте отключить в Adrenalin." },
            { "gameoverlayui", "Steam Overlay — при редких фризах можно отключить в свойствах PoE 2 в Steam." },
        };

        static readonly string[,] OverlayProcs =
        {
            { "nvidia overlay", "NVIDIA Overlay" },
            { "nvidia share", "NVIDIA Share" },
            { "overwolf", "Overwolf" },
            { "rtss", "RTSS" },
            { "medal", "Medal" },
            { "outplayed", "Outplayed" },
            { "amdow", "AMD Overlay" },
            { "gameoverlayui", "Steam Overlay" },
            { "discord", "Discord (если включён оверлей)" },
        };

        static readonly HashSet<string> BrowserProcs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "chrome", "browser", "msedge", "firefox", "opera", "brave", "vivaldi"
        };

        static readonly HashSet<string> RamSkipProcs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "idle", "system", "registry", "secure system", "memory compression",
            "svchost", "dwm", "csrss", "smss", "services", "lsass", "wininit", "winlogon",
            "poe2optimizer"
        };

        static void ScanBackground(SystemReport r)
        {
            var seen = new HashSet<string>();
            var seenOverlays = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var browsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var ramByName = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            var cntByName = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var displayByName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var gameProcs = new HashSet<string>(GameLocator.ProcessNames, StringComparer.OrdinalIgnoreCase);
            long sqlRam = 0;
            bool sqlProcFound = false;

            Process[] all;
            try { all = Process.GetProcesses(); } catch { return; }
            foreach (var p in all)
            {
                string rawName;
                long ws = 0;
                try
                {
                    rawName = p.ProcessName;
                    ws = p.WorkingSet64;
                }
                catch { continue; }
                finally { try { p.Dispose(); } catch { } }

                string n = rawName.ToLowerInvariant();
                if (n == "browser" && seen.Add("yandex_browser"))
                    r.BackgroundApps.Add(rawName + " (Яндекс Браузер) — видео/вкладки используют GPU-декодер и ОЗУ.");
                if (BrowserProcs.Contains(n)) browsers.Add(n);

                if (!RamSkipProcs.Contains(n) && !gameProcs.Contains(n) && ws > 0)
                {
                    long cur;
                    ramByName.TryGetValue(n, out cur);
                    ramByName[n] = cur + ws;
                    int cnt;
                    cntByName.TryGetValue(n, out cnt);
                    cntByName[n] = cnt + 1;
                    if (!displayByName.ContainsKey(n)) displayByName[n] = n == "browser" ? "Яндекс Браузер (browser)" : rawName;
                }

                string norm = n.Replace(" ", "");
                if (n == "sqlservr") { sqlProcFound = true; if (ws > 0) sqlRam += ws; }
                for (int i = 0; i < OverlayProcs.GetLength(0); i++)
                {
                    if (norm.Contains(OverlayProcs[i, 0].Replace(" ", "")) && seenOverlays.Add(OverlayProcs[i, 1]))
                        r.ActiveOverlays.Add(OverlayProcs[i, 1]);
                }
                for (int i = 0; i < KnownBackground.GetLength(0); i++)
                {
                    string key = KnownBackground[i, 0];
                    if (norm.Contains(key.Replace(" ", "")) && seen.Add(KnownBackground[i, 1]))
                        r.BackgroundApps.Add(rawName + " — " + KnownBackground[i, 1]);
                }
            }

            r.SqlRamBytes = sqlRam;
            foreach (var o in Util.Wmi("root\\CIMV2", "SELECT Name, State, StartMode FROM Win32_Service WHERE Name = 'MSSQL$SQLEXPRESS'"))
            {
                string state = Util.S(o, "State");
                string mode = Util.S(o, "StartMode");
                if (state.Equals("Running", StringComparison.OrdinalIgnoreCase))
                {
                    r.SqlExpressRunning = true;
                    r.SqlServiceInfo = "служба MSSQL$SQLEXPRESS активна (запуск: " + (mode == "" ? "?" : mode) + ")";
                }
            }
            if (!r.SqlExpressRunning && sqlProcFound)
            {
                r.SqlExpressRunning = true;
                r.SqlServiceInfo = "запущен процесс sqlservr";
            }

            r.ActiveBrowsersCount = browsers.Count;
            const long threshold = 500L * 1024 * 1024;
            foreach (var kv in ramByName.Where(x => x.Value >= threshold).OrderByDescending(x => x.Value).Take(5))
            {
                int cnt = cntByName[kv.Key];
                r.HeavyRamApps.Add(string.Format("{0}{1} — {2}",
                    displayByName[kv.Key],
                    cnt > 1 ? " (" + Util.Plural(cnt, "процесс", "процесса", "процессов") + ")" : "",
                    Util.Bytes(kv.Value)));
            }
        }
    }
}

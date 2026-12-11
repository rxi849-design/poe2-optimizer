using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Poe2Optimizer
{
    /// <summary>Резервные источники данных (реестр/WinAPI), если WMI недоступен или повреждён.</summary>
    public static class Fallbacks
    {
        public static void Os(SystemReport r)
        {
            if (r.OsBuild > 0 && r.OsName != "") return;
            const string k = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
            string name = Util.RegRead(RegistryHive.LocalMachine, k, "ProductName") as string ?? "Windows";
            int b; int.TryParse(Util.RegRead(RegistryHive.LocalMachine, k, "CurrentBuildNumber") as string ?? "0", out b);
            if (b >= 22000) name = name.Replace("Windows 10", "Windows 11");
            r.OsName = name; r.OsBuild = b; r.IsWin11 = b >= 22000;
        }

        public static void Cpu(SystemReport r)
        {
            if (r.CpuName == "")
            {
                const string k = @"HARDWARE\DESCRIPTION\System\CentralProcessor\0";
                r.CpuName = Regex.Replace((Util.RegRead(RegistryHive.LocalMachine, k, "ProcessorNameString") as string ?? "Неизвестный процессор").Trim(), "\\s+", " ");
                object mhz = Util.RegRead(RegistryHive.LocalMachine, k, "~MHz");
                if (mhz is int) r.CpuBaseMHz = (int)mhz;
                string ven = Util.RegRead(RegistryHive.LocalMachine, k, "VendorIdentifier") as string ?? "";
                r.CpuVendor = ven.Contains("Intel") ? Vendor.Intel : ven.Contains("AMD") ? Vendor.Amd : Vendor.Unknown;
                r.CpuThreads = Environment.ProcessorCount;
                int cores = PhysicalCores();
                r.CpuCores = cores > 0 ? cores : r.CpuThreads;
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetLogicalProcessorInformation(IntPtr buffer, ref uint length);

        static int PhysicalCores()
        {
            try
            {
                uint len = 0;
                GetLogicalProcessorInformation(IntPtr.Zero, ref len);
                if (len == 0) return 0;
                IntPtr buf = Marshal.AllocHGlobal((int)len);
                try
                {
                    if (!GetLogicalProcessorInformation(buf, ref len)) return 0;
                    int size = IntPtr.Size == 8 ? 32 : 24;
                    int cores = 0;
                    for (int off = 0; off + size <= len; off += size)
                        if (Marshal.ReadInt32(buf, off + IntPtr.Size) == 0) cores++;   // RelationProcessorCore
                    return cores;
                }
                finally { Marshal.FreeHGlobal(buf); }
            }
            catch { return 0; }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DISPLAY_DEVICE
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DISPLAY_DEVICE lpDisplayDevice, uint dwFlags);

        /// <summary>Активные видеоадаптеры через WinAPI: имя → PCI ID.</summary>
        public static List<KeyValuePair<string, string>> DisplayAdapters()
        {
            var list = new List<KeyValuePair<string, string>>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                for (uint i = 0; i < 32; i++)
                {
                    var d = new DISPLAY_DEVICE(); d.cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE));
                    if (!EnumDisplayDevices(null, i, ref d, 0)) break;
                    if (string.IsNullOrEmpty(d.DeviceString) || (d.StateFlags & 0x8) != 0) continue; // MIRRORING_DRIVER
                    if (seen.Add(d.DeviceString)) list.Add(new KeyValuePair<string, string>(d.DeviceString, d.DeviceID ?? ""));
                }
            }
            catch { }
            return list;
        }

        public static void Ram(SystemReport r)
        {
            if (r.RamTotalMB > 0) return;
            try
            {
                var ci = new Microsoft.VisualBasic.Devices.ComputerInfo();
                r.RamTotalMB = (long)(ci.TotalPhysicalMemory / (1024 * 1024));
            }
            catch { }
        }

        public static void Laptop(SystemReport r)
        {
            if (r.IsLaptop) return;
            try
            {
                var st = SystemInformation.PowerStatus.BatteryChargeStatus;
                if ((st & BatteryChargeStatus.NoSystemBattery) == 0 && st != BatteryChargeStatus.Unknown && (r.CpuMobile || r.Gpus.Any(g => g.IsLaptopGpu)))
                    r.IsLaptop = true;
            }
            catch { }
        }

        /// <summary>Файл подкачки: состояние из реестра и фактический размер через WMI / FileInfo (read-only).</summary>
        public static void Pagefile(SystemReport r)
        {
            var v = Util.RegRead(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management", "PagingFiles") as string[];
            var entries = v == null ? new List<string>() : v.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
            if (v != null)
            {
                r.PagefileEnabled = entries.Count > 0;
                r.PagefileAuto = entries.Any(x => x.Trim().StartsWith("?:"));
            }

            long allocSum = 0;
            bool gotAlloc = false;
            foreach (var o in Util.Wmi("root\\CIMV2", "SELECT AllocatedBaseSize FROM Win32_PageFileUsage"))
            {
                long a = Util.L(o, "AllocatedBaseSize");
                if (a > 0) { allocSum += a; gotAlloc = true; }
            }

            long maxSum = 0;
            bool gotMax = false;
            foreach (var o in Util.Wmi("root\\CIMV2", "SELECT MaximumSize FROM Win32_PageFileSetting"))
            {
                long mx = Util.L(o, "MaximumSize");
                if (mx > 0) { maxSum += mx; gotMax = true; }
            }

            if (!gotMax && entries.Count > 0)
            {
                long regMax = 0;
                bool allFixed = true;
                foreach (var e in entries)
                {
                    var parts = Regex.Split(e.Trim(), @"\s+");
                    long mx;
                    if (parts.Length >= 3 && long.TryParse(parts[2], out mx) && mx > 0) regMax += mx;
                    else allFixed = false;
                }
                if (allFixed && regMax > 0) { maxSum = regMax; gotMax = true; }
            }

            if (!gotAlloc)
            {
                long fileSum = 0;
                try
                {
                    foreach (var d in DriveInfo.GetDrives().Where(x => x.DriveType == DriveType.Fixed && x.IsReady))
                    {
                        string pf = Path.Combine(d.RootDirectory.FullName, "pagefile.sys");
                        try
                        {
                            var fi = new FileInfo(pf);
                            if (fi.Exists && fi.Length > 0) { fileSum += fi.Length / (1024L * 1024L); gotAlloc = true; }
                        }
                        catch { }
                    }
                }
                catch { }
                if (gotAlloc) allocSum = fileSum;
            }

            if (gotAlloc)
            {
                r.PagefileAllocatedMB = allocSum;
                r.PagefileEnabled = true;
            }
            if (gotMax) r.PagefileMaxMB = maxSum;
        }
    }
}

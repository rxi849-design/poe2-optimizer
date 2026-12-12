using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Poe2Optimizer
{
    /// <summary>Локальная безопасная проверка актуальности драйверов, рантаймов и лимита кэша шейдеров NVIDIA.</summary>
    public static class DriverChecker
    {
        static string BuildUrl(params string[] parts) { return "https://" + string.Concat(parts); }

        public static string FormatGpuVersion(Vendor v, string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "?";
            if (v == Vendor.Nvidia)
            {
                // WDDM 32.0.15.7283 -> 572.83
                var parts = raw.Split('.');
                if (parts.Length == 4 && parts[2].Length >= 1 && parts[3].Length == 4)
                {
                    string lastOfThird = parts[2].Substring(parts[2].Length - 1);
                    return lastOfThird + parts[3].Substring(0, 2) + "." + parts[3].Substring(2, 2);
                }
            }
            return raw;
        }

        public static string VendorUrl(Vendor v)
        {
            switch (v)
            {
                case Vendor.Nvidia: return BuildUrl("www.", "nvidia", ".com/drivers");
                case Vendor.Amd: return BuildUrl("www.", "amd", ".com/en/support/download/drivers.html");
                case Vendor.Intel: return BuildUrl("www.", "intel", ".com/content/www/us/en/download-center/home.html");
                default: return "";
            }
        }

        public static DriverReport Scan(SystemReport r)
        {
            var dr = new DriverReport();
            if (r == null) return dr;

            // 1. GPU drivers
            foreach (var g in r.Gpus)
            {
                var item = new DriverItem
                {
                    Category = "GPU",
                    Name = g.Name,
                    Version = FormatGpuVersion(g.Vendor, g.DriverVersion),
                    Date = g.DriverDate,
                    DownloadUrl = VendorUrl(g.Vendor)
                };
                if (g.DriverDate.HasValue)
                {
                    item.AgeDays = Math.Max(0, (int)(DateTime.Now - g.DriverDate.Value).TotalDays);
                    if (item.AgeDays > 365) { item.Status = Severity.Critical; item.StatusText = Loc.F("drv.old_days", item.AgeDays); }
                    else if (item.AgeDays > 150) { item.Status = Severity.Warning; item.StatusText = Loc.F("drv.aging_days", item.AgeDays); }
                    else { item.Status = Severity.Ok; item.StatusText = Loc.F("drv.fresh_days", item.AgeDays); }
                }
                else
                {
                    item.Status = Severity.Info;
                    item.StatusText = Loc.T("drv.no_date");
                }
                if (g == r.MainGpu && g.Vendor == Vendor.Nvidia && !string.IsNullOrEmpty(g.DriverVersion))
                    item.Note = "WDDM " + g.DriverVersion;
                dr.Items.Add(item);
            }

            // 2. NVIDIA Shader Cache size limit (best-effort read-only check of DRS binary DB)
            if (r.MainGpu != null && r.MainGpu.Vendor == Vendor.Nvidia)
            {
                dr.NvidiaCacheLimit = CheckNvidiaShaderCacheLimit();
                var lim = dr.NvidiaCacheLimit;
                long nvBytes = r.Game != null && r.Game.GpuCacheBytes > 0 ? r.Game.GpuCacheBytes : (r.Game != null ? r.Game.NvidiaCacheBytes : 0);
                var scItem = new DriverItem
                {
                    Category = Loc.T("drv.cat_cache"),
                    Name = Loc.T("drv.nv_limit_name"),
                    DownloadUrl = ""
                };
                if (lim.Disabled)
                {
                    scItem.Version = Loc.T("drv.lim_off");
                    scItem.Status = Severity.Critical;
                    scItem.StatusText = Loc.T("drv.lim_off_st");
                }
                else if (lim.Unlimited)
                {
                    scItem.Version = Loc.T("drv.lim_unlim");
                    scItem.Status = Severity.Ok;
                    scItem.StatusText = Loc.T("drv.ok");
                }
                else if (lim.Known && lim.LimitMB > 0)
                {
                    scItem.Version = Util.Bytes(lim.LimitMB * 1048576L);
                    if (lim.LimitMB < 5120)
                    {
                        scItem.Status = Severity.Warning;
                        scItem.StatusText = Loc.T("drv.lim_low");
                    }
                    else
                    {
                        scItem.Status = Severity.Ok;
                        scItem.StatusText = Loc.T("drv.ok");
                    }
                }
                else
                {
                    long maxNvDir = 0;
                    if (r.Game != null)
                        foreach (var ce in r.Game.GpuCacheEntries)
                            if (ce.Label.StartsWith("NVIDIA", StringComparison.OrdinalIgnoreCase) && ce.Bytes > maxNvDir) maxNvDir = ce.Bytes;
                    if (maxNvDir == 0) maxNvDir = nvBytes;
                    bool aboveDefault = maxNvDir > (long)(4.5 * 1024 * 1024 * 1024);
                    bool nearDefaultCap = !aboveDefault && maxNvDir >= (long)(3.3 * 1024 * 1024 * 1024);
                    scItem.Version = aboveDefault ? Loc.T("drv.lim_raised") : Loc.T("drv.lim_def");
                    scItem.Status = nearDefaultCap ? Severity.Warning : aboveDefault ? Severity.Ok : Severity.Info;
                    scItem.StatusText = nearDefaultCap ? Loc.T("drv.lim_near") : aboveDefault ? Loc.T("drv.ok") : Loc.T("drv.lim_check");
                }
                if (nvBytes > 0) scItem.Note = Loc.F("drv.lim_used", Util.Bytes(nvBytes));
                dr.Items.Add(scItem);
            }

            // 3. DirectX 12 & Vulkan Runtime
            string sys32 = Environment.SystemDirectory;
            dr.Items.Add(CheckDll("API", "DirectX 12 (d3d12.dll)", Path.Combine(sys32, "d3d12.dll"), BuildUrl("support.", "microsoft", ".com/windows"), true));
            dr.Items.Add(CheckDll("API", "Vulkan Runtime (vulkan-1.dll)", Path.Combine(sys32, "vulkan-1.dll"), BuildUrl("vulkan.", "lunarg", ".com/sdk/home"), false));

            // 4. Visual C++ 2015-2022 Redistributable (x64)
            var vc = new DriverItem
            {
                Category = "Runtime",
                Name = "Visual C++ 2015–2022 (x64)",
                DownloadUrl = BuildUrl("aka.", "ms/vs/17/release/vc_redist.x64.exe")
            };
            int vcInst = Util.RegInt(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64", "Installed", 0);
            string vcVer = Util.RegRead(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64", "Version") as string ?? "";
            if (vcInst == 1)
            {
                vc.Version = vcVer.TrimStart('v', 'V');
                vc.Status = Severity.Ok;
                vc.StatusText = Loc.T("drv.installed");
            }
            else
            {
                vc.Version = "—";
                vc.Status = Severity.Warning;
                vc.StatusText = Loc.T("drv.missing");
            }
            dr.Items.Add(vc);

            // 5. Audio & Network drivers via WMI (filtered, compact)
            AddPnpDrivers(dr, "NET", Loc.T("drv.cat_net"), 2, true);
            AddPnpDrivers(dr, "MEDIA", Loc.T("drv.cat_audio"), 2, false);

            // 6. BIOS
            foreach (var o in Util.Wmi("root\\CIMV2", "SELECT SMBIOSBIOSVersion, ReleaseDate, Manufacturer FROM Win32_BIOS"))
            {
                string ver = Util.S(o, "SMBIOSBIOSVersion");
                string mfg = Util.S(o, "Manufacturer");
                DateTime? dt = ParseWmiDate(Util.S(o, "ReleaseDate"));
                int age = dt.HasValue ? Math.Max(0, (int)(DateTime.Now - dt.Value).TotalDays) : -1;
                bool isIntel1314 = r.CpuVendor == Vendor.Intel && Regex.IsMatch(r.CpuName ?? "", @"i[579]-1[34]\d{3}");
                Severity st = Severity.Info;
                string stTxt = age >= 0 ? Loc.F("drv.age_short", age) : Loc.T("drv.ok");
                if (isIntel1314 && dt.HasValue && dt.Value < new DateTime(2024, 9, 1))
                {
                    st = Severity.Critical;
                    stTxt = Loc.T("drv.bios_i13");
                }
                else if (age > 730)
                {
                    st = Severity.Warning;
                    stTxt = Loc.F("drv.old_days", age);
                }
                dr.Items.Add(new DriverItem
                {
                    Category = "BIOS",
                    Name = string.IsNullOrEmpty(mfg) ? "BIOS" : mfg,
                    Version = ver == "" ? "?" : ver,
                    Date = dt,
                    AgeDays = age,
                    Status = st,
                    StatusText = stTxt
                });
                break;
            }

            // 7. Windows build
            string dispVer = Util.RegRead(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion") as string ?? "";
            dr.Items.Add(new DriverItem
            {
                Category = "OS",
                Name = string.IsNullOrEmpty(r.OsName) ? "Windows" : r.OsName,
                Version = (dispVer != "" ? dispVer + " · " : "") + "build " + r.OsBuild,
                Status = r.OsBuild > 0 && r.OsBuild < 19044 ? Severity.Warning : Severity.Ok,
                StatusText = r.OsBuild > 0 && r.OsBuild < 19044 ? Loc.T("drv.os_old") : Loc.T("drv.ok")
            });

            dr.Warnings = dr.Items.Count(x => x.Status == Severity.Warning);
            dr.Criticals = dr.Items.Count(x => x.Status == Severity.Critical);
            return dr;
        }

        static DriverItem CheckDll(string cat, string name, string path, string url, bool criticalIfMissing)
        {
            var it = new DriverItem { Category = cat, Name = name, DownloadUrl = url };
            try
            {
                if (File.Exists(path))
                {
                    var vi = FileVersionInfo.GetVersionInfo(path);
                    it.Version = !string.IsNullOrEmpty(vi.ProductVersion) ? vi.ProductVersion.Split(' ')[0] : vi.FileVersion;
                    it.Date = File.GetLastWriteTime(path);
                    it.Status = Severity.Ok;
                    it.StatusText = Loc.T("drv.installed");
                }
                else
                {
                    it.Version = "—";
                    it.Status = criticalIfMissing ? Severity.Critical : Severity.Warning;
                    it.StatusText = Loc.T("drv.missing");
                }
            }
            catch
            {
                it.Version = "?";
                it.Status = Severity.Info;
            }
            return it;
        }

        static void AddPnpDrivers(DriverReport dr, string devClass, string catLabel, int maxCount, bool filterNetNoise)
        {
            int added = 0;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string q = "SELECT DeviceName, DriverVersion, DriverDate FROM Win32_PnPSignedDriver WHERE DeviceClass='" + devClass + "'";
            foreach (var o in Util.Wmi("root\\CIMV2", q))
            {
                string name = Util.S(o, "DeviceName");
                if (string.IsNullOrEmpty(name)) continue;
                string ln = name.ToLowerInvariant();
                if (filterNetNoise && (ln.Contains("wan miniport") || ln.Contains("virtual") || ln.Contains("tap-") ||
                    ln.Contains("wintun") || ln.Contains("tun") || ln.Contains("vpn") || ln.Contains("bluetooth") ||
                    ln.Contains("hyper-v") || ln.Contains("loopback") || ln.Contains("kernel debug") || ln.Contains("wireguard") ||
                    ln.Contains("sing-box") || ln.Contains("xray") || ln.Contains("amnezia")))
                    continue;
                if (!filterNetNoise && (ln.Contains("virtual") || ln.Contains("oculus") || ln.Contains("steam streaming") || ln.Contains("vb-audio")))
                    continue;
                if (!seen.Add(name)) continue;

                DateTime? dt = ParseWmiDate(Util.S(o, "DriverDate"));
                int age = dt.HasValue ? Math.Max(0, (int)(DateTime.Now - dt.Value).TotalDays) : -1;
                dr.Items.Add(new DriverItem
                {
                    Category = catLabel,
                    Name = name,
                    Version = Util.S(o, "DriverVersion"),
                    Date = dt,
                    AgeDays = age,
                    Status = age > 1095 ? Severity.Warning : Severity.Ok,
                    StatusText = age > 1095 ? Loc.F("drv.old_days", age) : (age >= 0 ? Loc.F("drv.age_short", age) : Loc.T("drv.ok"))
                });
                added++;
                if (added >= maxCount) break;
            }
        }

        static DateTime? ParseWmiDate(string raw)
        {
            if (string.IsNullOrEmpty(raw) || raw.Length < 8) return null;
            try
            {
                if (raw.Length >= 14) return ManagementDateTimeConverter.ToDateTime(raw);
                DateTime dt;
                if (DateTime.TryParseExact(raw.Substring(0, 8), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
                    return dt;
            }
            catch { }
            return null;
        }

        static readonly HashSet<uint> KnownNvCacheValues = new HashSet<uint>
        {
            0u, 128u, 256u, 512u, 1024u, 5120u, 10240u, 102400u, 0xFFFFFFFFu
        };

        /// <summary>Аккуратное read-only чтение лимита кэша шейдеров NVIDIA (ID 0x00AC8497) из DRS базы, без ложных значений.</summary>
        public static ShaderCacheLimitInfo CheckNvidiaShaderCacheLimit()
        {
            var info = new ShaderCacheLimitInfo { Applicable = true };
            string drsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"NVIDIA Corporation\Drs");
            string[] files = { Path.Combine(drsDir, "nvdrsdb0.bin"), Path.Combine(drsDir, "nvdrsdb1.bin") };
            byte[] pattern = BitConverter.GetBytes(0x00AC8497u);

            foreach (var f in files)
            {
                try
                {
                    if (!File.Exists(f)) continue;
                    var fi = new FileInfo(f);
                    if (fi.Length <= 0 || fi.Length > 16 * 1024 * 1024) continue;
                    byte[] data = File.ReadAllBytes(f);
                    for (int i = 0; i <= data.Length - 16; i++)
                    {
                        if (data[i] == pattern[0] && data[i + 1] == pattern[1] && data[i + 2] == pattern[2] && data[i + 3] == pattern[3])
                        {
                            uint type = BitConverter.ToUInt32(data, i + 4);
                            uint val = BitConverter.ToUInt32(data, i + 8);
                            if (type == 0 && KnownNvCacheValues.Contains(val))
                            {
                                info.Known = true;
                                info.Source = Path.GetFileName(f);
                                if (val == 0u) info.Disabled = true;
                                else if (val == 0xFFFFFFFFu) info.Unlimited = true;
                                else info.LimitMB = (int)val;
                                return info;
                            }
                        }
                    }
                }
                catch { }
            }
            return info;
        }
    }
}

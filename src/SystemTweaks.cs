using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Poe2Optimizer
{
    public static class PowerUtil
    {
        public const string Balanced = "381b4222-f694-41f0-9685-ff5bb260df2e";
        public const string HighPerf = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
        public const string Ultimate = "e9a42b02-d5df-448d-aa00-03f14749eb61";
        public const string OurName = "POE2 Optimizer - High Performance";

        public const string SubUsb = "2a737441-1930-4402-8d77-b2bebba308a3";
        public const string SetUsbSuspend = "48e6b7a6-50f5-4782-a5d4-53bb8f07e226";

        public static string GetActiveSchemeGuid()
        {
            var m = Regex.Match(Util.Run("powercfg", "/getactivescheme"), "([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})");
            return m.Success ? m.Groups[1].Value.ToLowerInvariant() : null;
        }

        public static Dictionary<string, string> ListSchemes()
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Regex.Matches(Util.Run("powercfg", "/list"), "([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})\\s*\\(([^)]*)\\)"))
                d[m.Groups[1].Value.ToLowerInvariant()] = m.Groups[2].Value.Trim();
            return d;
        }

        public static bool IsHighPerf(string guid, string name)
        {
            guid = (guid ?? "").ToLowerInvariant();
            name = (name ?? "").ToLowerInvariant();
            return guid == HighPerf || guid == Ultimate || name.Contains("high performance") || name.Contains("высокая производительность") ||
                   name.Contains("ultimate") || name.Contains("максимальная производительность") || name.Contains("poe2 optimizer");
        }

        public static bool QueryAcDc(string scheme, string subgroup, string setting, out int ac, out int dc)
        {
            ac = dc = -1;
            if (string.IsNullOrEmpty(scheme)) scheme = "SCHEME_CURRENT";
            int ec;
            string o = Util.Run("powercfg", "/qh " + scheme + " " + subgroup + " " + setting, 6000, out ec);
            var ms = Regex.Matches(o, "0x([0-9a-fA-F]{8})");
            if (ms.Count < 2)
            {
                o = Util.Run("powercfg", "/query " + scheme + " " + subgroup + " " + setting, 6000, out ec);
                ms = Regex.Matches(o, "0x([0-9a-fA-F]{8})");
            }
            if (ms.Count < 2) return false;
            try
            {
                ac = Convert.ToInt32(ms[ms.Count - 2].Groups[1].Value, 16);
                dc = Convert.ToInt32(ms[ms.Count - 1].Groups[1].Value, 16);
                return true;
            }
            catch { return false; }
        }

        public static bool QueryBoost(string scheme, out int ac, out int dc)
        {
            return QueryAcDc(scheme, "SUB_PROCESSOR", "PERFBOOSTMODE", out ac, out dc);
        }
    }

    public class Tweak
    {
        public string Id = "";
        public string Category = "OS";
        public string Title = "";
        public string Description = "";
        public string CurrentValue = "";
        public string TargetValue = "";
        public string Impact = "";
        public string Risk = "";
        public bool RequiresAdmin;
        public bool RebootRequired;
        public bool AlreadyApplied;
        public bool DefaultRecommended;
        public bool Recommended;
        public bool Reversible = true;
        public bool Available = true;
        public string UnavailableReason = "";
        public Action<BackupSession> Apply;
    }

    public static class SystemTweaks
    {
        const string MmcssBase = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
        const string MmcssGames = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games";
        const string GpuPrefsKey = @"Software\Microsoft\DirectX\UserGpuPreferences";
        const string PrioCtrlKey = @"SYSTEM\CurrentControlSet\Control\PriorityControl";
        const string GraphicsDriversKey = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers";
        const string MouseKey = @"Control Panel\Mouse";
        const string LayersKey = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";

        public static List<Tweak> Build(SystemReport r, PlanOptions o, Plan plan)
        {
            var list = new List<Tweak>();
            var exes = r.Game.Exes.ToList();
            var names = GameLocator.ExeNames(r);
            var arch = r.ArchMatch ?? HardwareDb.Match(r);
            bool anti = o.AntiThrottle || o.Profile == Profile.LaptopCool || r.CpuThrottleDetected || r.LastBottleneck == Bottleneck.Thermal;
            bool ultraOrEnd = o.Profile == Profile.UltraPerf || o.Profile == Profile.Endgame;
            string activeScheme = !string.IsNullOrEmpty(r.PowerSchemeGuid) ? r.PowerSchemeGuid : "SCHEME_CURRENT";

            string riskSafe = Loc.T("tw.risk_safe");
            string riskOpt = Loc.T("tw.risk_opt");
            string onTxt = Loc.T("lvl.on");
            string offTxt = Loc.T("lvl.off");
            string alreadyTxt = Loc.T("tw.already_opt");

            // 1. High-performance GPU per executable
            bool gpuPrefAllOk = exes.Count > 0;
            foreach (var exe in exes)
            {
                string curPref = Util.RegRead(RegistryHive.CurrentUser, GpuPrefsKey, exe) as string ?? "";
                if (curPref.IndexOf("GpuPreference=2;", StringComparison.OrdinalIgnoreCase) < 0) { gpuPrefAllOk = false; break; }
            }
            var t1 = new Tweak
            {
                Id = "gpu_pref",
                Category = "GPU",
                Title = Loc.T("tw.gpu.t"),
                Description = Loc.T("tw.gpu.d"),
                CurrentValue = exes.Count == 0 ? "—" : (gpuPrefAllOk ? "High Perf (2)" : Loc.T("tw.val_auto")),
                TargetValue = "High Perf (2)",
                Impact = "GPU ↑",
                Risk = riskSafe,
                AlreadyApplied = gpuPrefAllOk,
                Recommended = !gpuPrefAllOk,
                Available = exes.Count > 0 && !gpuPrefAllOk,
                UnavailableReason = exes.Count == 0 ? Loc.T("tw.no_game") : alreadyTxt
            };
            t1.Apply = s =>
            {
                foreach (var exe in exes)
                    s.SetReg(RegistryHive.CurrentUser, GpuPrefsKey, exe, "GpuPreference=2;", RegistryValueKind.String);
            };
            list.Add(t1);

            // 2. Windows Game Mode
            list.Add(new Tweak
            {
                Id = "game_mode",
                Category = "OS",
                Title = Loc.T("tw.gm.t"),
                Description = r.GameModeOn ? Loc.T("tw.gm.d_on") : Loc.T("tw.gm.d_off"),
                CurrentValue = r.GameModeOn ? onTxt : offTxt,
                TargetValue = onTxt,
                Impact = arch.Cpu.IsDualCcdX3D ? "CPU ↑↑" : "1% low ↑",
                Risk = riskSafe,
                AlreadyApplied = r.GameModeOn,
                Available = !r.GameModeOn,
                UnavailableReason = alreadyTxt,
                Recommended = !r.GameModeOn && arch.RecommendGameMode,
                Apply = s =>
                {
                    s.SetReg(RegistryHive.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1, RegistryValueKind.DWord);
                    s.SetReg(RegistryHive.CurrentUser, @"Software\Microsoft\GameBar", "AllowAutoGameMode", 1, RegistryValueKind.DWord);
                }
            });

            // 3. Game DVR background capture
            list.Add(new Tweak
            {
                Id = "game_dvr",
                Category = "GPU",
                Title = Loc.T("tw.dvr.t"),
                Description = r.GameDvrBackgroundOn ? Loc.T("tw.dvr.d_on") : Loc.T("tw.dvr.d_off"),
                CurrentValue = r.GameDvrBackgroundOn ? onTxt : offTxt,
                TargetValue = offTxt,
                Impact = "1% low ↑",
                Risk = riskSafe,
                AlreadyApplied = !r.GameDvrBackgroundOn,
                Available = r.GameDvrBackgroundOn,
                UnavailableReason = alreadyTxt,
                Recommended = r.GameDvrBackgroundOn,
                Apply = s =>
                {
                    s.SetReg(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0, RegistryValueKind.DWord);
                    s.SetReg(RegistryHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", 0, RegistryValueKind.DWord);
                }
            });

            // 4. Hardware-Accelerated GPU Scheduling (HAGS) — architecture-aware!
            if (arch.Gpu.SupportsHags && r.OsBuild >= 19041)
            {
                int curHags = r.Hags;
                bool hagsOn = curHags == 2;
                bool wantHags = arch.RecommendHags;
                var tHags = new Tweak
                {
                    Id = "hags",
                    Category = "GPU",
                    Title = Loc.T("tw.hags.t"),
                    Description = wantHags
                        ? Loc.F("tw.hags.d_rec", arch.Gpu.Family)
                        : Loc.F("tw.hags.d_opt", arch.Gpu.Family),
                    CurrentValue = hagsOn ? onTxt : (curHags == 1 ? offTxt : Loc.T("tw.val_def")),
                    TargetValue = onTxt,
                    Impact = wantHags ? Loc.T("tw.imp_lat") : Loc.T("tw.imp_var"),
                    Risk = wantHags ? riskSafe : riskOpt,
                    RequiresAdmin = true,
                    RebootRequired = true,
                    AlreadyApplied = hagsOn,
                    Available = !hagsOn,
                    UnavailableReason = alreadyTxt,
                    Recommended = !hagsOn && wantHags,
                    Apply = s => s.SetReg(RegistryHive.LocalMachine, GraphicsDriversKey, "HwSchMode", 2, RegistryValueKind.DWord)
                };
                list.Add(tHags);
            }

            // 5. Power plan (High Performance for desktops, Balanced for dual-CCD X3D, untouched on laptops)
            var t4 = new Tweak
            {
                Id = "power",
                Category = Loc.T("tw.cat_pwr"),
                Title = Loc.T("tw.pwr.t"),
                CurrentValue = string.IsNullOrEmpty(r.PowerSchemeName) ? "?" : r.PowerSchemeName,
                Impact = "1% low ↑↑",
                Risk = riskSafe
            };
            bool curHigh = PowerUtil.IsHighPerf(r.PowerSchemeGuid, r.PowerSchemeName);
            if (arch.Cpu.IsDualCcdX3D)
            {
                t4.Title = Loc.T("tw.pwr_x3d.t");
                t4.Description = curHigh ? Loc.T("tw.pwr_x3d.d_h") : Loc.T("tw.pwr_x3d.d_ok");
                t4.TargetValue = "Balanced (X3D)";
                t4.AlreadyApplied = !curHigh;
                t4.Recommended = curHigh;
                t4.Available = curHigh;
                if (!curHigh) t4.UnavailableReason = alreadyTxt;
                t4.Apply = s => s.SetActiveScheme(r.PowerSchemeGuid, PowerUtil.Balanced);
            }
            else if (r.IsLaptop)
            {
                t4.Description = Loc.T("tw.pwr_lap.d");
                t4.TargetValue = Loc.T("tw.val_keep");
                t4.AlreadyApplied = true;
                t4.Available = false;
                t4.UnavailableReason = Loc.T("tw.laptop");
            }
            else
            {
                t4.Title = Loc.T("tw.pwr_hi.t");
                t4.Description = curHigh ? Loc.T("tw.pwr_hi.d_on") : Loc.T("tw.pwr_hi.d_off");
                t4.TargetValue = "High Performance";
                t4.AlreadyApplied = curHigh;
                t4.Recommended = !curHigh;
                t4.Available = !curHigh;
                if (curHigh) t4.UnavailableReason = Loc.F("tw.already_act", r.PowerSchemeName);
                t4.Apply = s =>
                {
                    var schemes = PowerUtil.ListSchemes();
                    string target = null;
                    if (schemes.ContainsKey(PowerUtil.HighPerf)) target = PowerUtil.HighPerf;
                    else
                    {
                        foreach (var kv in schemes) if (kv.Value.IndexOf("POE2 Optimizer", StringComparison.OrdinalIgnoreCase) >= 0) target = kv.Key;
                    }
                    if (target == null)
                    {
                        string outp = Util.Run("powercfg", "/duplicatescheme " + PowerUtil.HighPerf);
                        var m = Regex.Match(outp, "([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})");
                        if (!m.Success) throw new Exception(Loc.T("tw.pwr_unavail"));
                        target = m.Groups[1].Value.ToLowerInvariant();
                        Util.Run("powercfg", "/changename " + target + " \"" + PowerUtil.OurName + "\"");
                        s.CreatedSchemes.Add(target);
                    }
                    s.SetActiveScheme(r.PowerSchemeGuid, target);
                };
            }
            list.Add(t4);

            // 6. CPU Core Parking disable (desktop non-dual-CCD-X3D only!)
            if (!r.IsLaptop && !arch.Cpu.IsDualCcdX3D)
            {
                int parkAc, parkDc;
                bool parkRead = PowerUtil.QueryAcDc(activeScheme, "SUB_PROCESSOR", "CPMINCORES", out parkAc, out parkDc);
                bool unparked = parkRead && parkAc >= 100;
                list.Add(new Tweak
                {
                    Id = "core_parking",
                    Category = "CPU",
                    Title = Loc.T("tw.park.t"),
                    Description = Loc.T("tw.park.d"),
                    CurrentValue = parkRead ? (parkAc + "% min") : Loc.T("tw.val_def"),
                    TargetValue = "100% (" + offTxt + ")",
                    Impact = "1% low ↑↑",
                    Risk = riskSafe,
                    RequiresAdmin = true,
                    AlreadyApplied = unparked,
                    Available = parkRead && !unparked,
                    UnavailableReason = unparked ? alreadyTxt : Loc.T("tw.val_unavail"),
                    Recommended = parkRead && !unparked && arch.RecommendCoreUnpark,
                    Apply = s => s.SetPowerAc(null, "SUB_PROCESSOR", "CPMINCORES", 100, "CPU Core Parking")
                });
            }

            // 7. PCI Express Link State Power Management (ASPM = Off on desktop AC)
            if (!r.IsLaptop)
            {
                int aspmAc, aspmDc;
                bool aspmRead = PowerUtil.QueryAcDc(activeScheme, "SUB_PCIEXPRESS", "ASPM", out aspmAc, out aspmDc);
                bool aspmOff = aspmRead && aspmAc == 0;
                list.Add(new Tweak
                {
                    Id = "pcie_aspm",
                    Category = Loc.T("tw.cat_pwr"),
                    Title = Loc.T("tw.aspm.t"),
                    Description = Loc.T("tw.aspm.d"),
                    CurrentValue = aspmRead ? (aspmAc == 0 ? offTxt : (aspmAc == 1 ? Loc.T("lvl.med") : Loc.T("lvl.high"))) : Loc.T("tw.val_def"),
                    TargetValue = offTxt + " (0)",
                    Impact = "GPU 1% ↑",
                    Risk = riskSafe,
                    RequiresAdmin = true,
                    AlreadyApplied = aspmOff,
                    Available = aspmRead && !aspmOff,
                    UnavailableReason = aspmOff ? alreadyTxt : Loc.T("tw.val_unavail"),
                    Recommended = aspmRead && !aspmOff && arch.RecommendPcieAspmOff,
                    Apply = s => s.SetPowerAc(null, "SUB_PCIEXPRESS", "ASPM", 0, "PCIe ASPM")
                });
            }

            // 8. USB Selective Suspend (Off on desktop AC)
            if (!r.IsLaptop)
            {
                int usbAc, usbDc;
                bool usbRead = PowerUtil.QueryAcDc(activeScheme, PowerUtil.SubUsb, PowerUtil.SetUsbSuspend, out usbAc, out usbDc);
                bool usbOff = usbRead && usbAc == 0;
                list.Add(new Tweak
                {
                    Id = "usb_suspend",
                    Category = Loc.T("tw.cat_pwr"),
                    Title = Loc.T("tw.usb.t"),
                    Description = Loc.T("tw.usb.d"),
                    CurrentValue = usbRead ? (usbAc == 0 ? offTxt : onTxt) : Loc.T("tw.val_def"),
                    TargetValue = offTxt + " (0)",
                    Impact = Loc.T("tw.imp_stab"),
                    Risk = riskSafe,
                    RequiresAdmin = true,
                    AlreadyApplied = usbOff,
                    Available = usbRead && !usbOff,
                    UnavailableReason = usbOff ? alreadyTxt : Loc.T("tw.val_unavail"),
                    Recommended = usbRead && !usbOff && arch.RecommendUsbSuspendOff,
                    Apply = s => s.SetPowerAc(null, PowerUtil.SubUsb, PowerUtil.SetUsbSuspend, 0, "USB Selective Suspend")
                });
            }

            // 9. MMCSS Games scheduler profile (SystemResponsiveness=10, GPU Priority=8, Priority=6, High)
            int curResp = Util.RegInt(RegistryHive.LocalMachine, MmcssBase, "SystemResponsiveness", 20);
            int curGpuPrio = Util.RegInt(RegistryHive.LocalMachine, MmcssGames, "GPU Priority", 8);
            int curGamePrio = Util.RegInt(RegistryHive.LocalMachine, MmcssGames, "Priority", 2);
            string curSched = Util.RegRead(RegistryHive.LocalMachine, MmcssGames, "Scheduling Category") as string ?? "Medium";
            string curSfio = Util.RegRead(RegistryHive.LocalMachine, MmcssGames, "SFIO Priority") as string ?? "Normal";
            bool mmcssOk = curResp <= 10 && curGpuPrio >= 8 && curGamePrio >= 6 &&
                           curSched.Equals("High", StringComparison.OrdinalIgnoreCase) &&
                           curSfio.Equals("High", StringComparison.OrdinalIgnoreCase);
            list.Add(new Tweak
            {
                Id = "mmcss",
                Category = "CPU",
                Title = Loc.T("tw.mmcss.t"),
                Description = Loc.T("tw.mmcss.d"),
                CurrentValue = curResp + "% · " + curSched,
                TargetValue = "10% · High (GPU=8)",
                Impact = "1% low ↑↑",
                Risk = riskSafe,
                RequiresAdmin = true,
                RebootRequired = true,
                AlreadyApplied = mmcssOk,
                Available = !mmcssOk,
                UnavailableReason = alreadyTxt,
                Recommended = !mmcssOk && (arch.RecommendMmcss || ultraOrEnd),
                Apply = s =>
                {
                    s.SetReg(RegistryHive.LocalMachine, MmcssBase, "SystemResponsiveness", 10, RegistryValueKind.DWord);
                    s.SetReg(RegistryHive.LocalMachine, MmcssGames, "GPU Priority", 8, RegistryValueKind.DWord);
                    s.SetReg(RegistryHive.LocalMachine, MmcssGames, "Priority", 6, RegistryValueKind.DWord);
                    s.SetReg(RegistryHive.LocalMachine, MmcssGames, "Scheduling Category", "High", RegistryValueKind.String);
                    s.SetReg(RegistryHive.LocalMachine, MmcssGames, "SFIO Priority", "High", RegistryValueKind.String);
                }
            });

            // 10. NetworkThrottlingIndex = 0xFFFFFFFF (disable multimedia 10 pkt/ms throttle)
            object netObj = Util.RegRead(RegistryHive.LocalMachine, MmcssBase, "NetworkThrottlingIndex");
            uint curNet = 10;
            bool netExists = netObj != null;
            if (netObj is int) curNet = unchecked((uint)(int)netObj);
            else if (netObj is long) curNet = unchecked((uint)(long)netObj);
            bool netOk = netExists && curNet == 0xFFFFFFFFu;
            list.Add(new Tweak
            {
                Id = "net_throttle",
                Category = Loc.T("tw.cat_net"),
                Title = Loc.T("tw.net.t"),
                Description = Loc.T("tw.net.d"),
                CurrentValue = netOk ? offTxt : (netExists ? curNet.ToString(CultureInfo.InvariantCulture) : "10 (" + Loc.T("tw.val_def") + ")"),
                TargetValue = "0xFFFFFFFF (" + offTxt + ")",
                Impact = Loc.T("tw.imp_lat"),
                Risk = riskSafe,
                RequiresAdmin = true,
                RebootRequired = true,
                AlreadyApplied = netOk,
                Available = !netOk,
                UnavailableReason = alreadyTxt,
                Recommended = !netOk && arch.RecommendNetThrottleOff,
                Apply = s => s.SetReg(RegistryHive.LocalMachine, MmcssBase, "NetworkThrottlingIndex", unchecked((int)0xFFFFFFFF), RegistryValueKind.DWord)
            });

            // 11. Win32PrioritySeparation = 0x26 (short variable foreground boost — optional unless CPU-bound/Extreme)
            int curW32 = Util.RegInt(RegistryHive.LocalMachine, PrioCtrlKey, "Win32PrioritySeparation", 2);
            bool w32Ok = curW32 == 0x26;
            list.Add(new Tweak
            {
                Id = "win32_prio",
                Category = "CPU",
                Title = Loc.T("tw.w32.t"),
                Description = Loc.T("tw.w32.d"),
                CurrentValue = "0x" + curW32.ToString("X", CultureInfo.InvariantCulture),
                TargetValue = "0x26",
                Impact = "1% low ↑",
                Risk = riskOpt,
                RequiresAdmin = true,
                RebootRequired = true,
                AlreadyApplied = w32Ok,
                Available = !w32Ok,
                UnavailableReason = alreadyTxt,
                Recommended = !w32Ok && (arch.RecommendWin32Prio || ultraOrEnd),
                Apply = s => s.SetReg(RegistryHive.LocalMachine, PrioCtrlKey, "Win32PrioritySeparation", 0x26, RegistryValueKind.DWord)
            });

            // 12. Process priority (AboveNormal = 6 via IFEO)
            bool prioOk = names.Count > 0;
            foreach (var n in names)
            {
                int pVal = Util.RegInt(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + n + @"\PerfOptions", "CpuPriorityClass", -1);
                if (pVal != 6) { prioOk = false; break; }
            }
            list.Add(new Tweak
            {
                Id = "priority",
                Category = "CPU",
                Title = Loc.T("tw.prio.t"),
                Description = Loc.T("tw.prio.d"),
                CurrentValue = prioOk ? "AboveNormal (6)" : "Normal",
                TargetValue = "AboveNormal (6)",
                Impact = "CPU ↑",
                Risk = riskSafe,
                RequiresAdmin = true,
                AlreadyApplied = prioOk,
                Available = names.Count > 0 && !prioOk,
                UnavailableReason = prioOk ? alreadyTxt : Loc.T("tw.no_game"),
                Recommended = !prioOk && (r.CpuTier <= 3 || ultraOrEnd || arch.BalanceKey == "arch.bal_cpu"),
                Apply = s =>
                {
                    foreach (var n in names)
                        s.SetReg(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + n + @"\PerfOptions", "CpuPriorityClass", 6, RegistryValueKind.DWord);
                }
            });

            // 13. Anti-throttle Turbo Boost
            int boostAc, boostDc;
            bool boostRead = PowerUtil.QueryBoost(activeScheme, out boostAc, out boostDc);
            bool boostOk = boostRead && boostAc == 3;
            list.Add(new Tweak
            {
                Id = "boost",
                Category = "CPU",
                Title = Loc.T("tw.boost.t"),
                Description = Loc.T("tw.boost.d"),
                CurrentValue = boostRead ? ("Mode " + boostAc) : Loc.T("tw.val_def"),
                TargetValue = "Mode 3",
                Impact = Loc.T("tw.imp_heat"),
                Risk = riskSafe,
                RequiresAdmin = true,
                AlreadyApplied = boostOk && anti,
                Available = !boostRead || !boostOk,
                UnavailableReason = alreadyTxt,
                Recommended = anti && !boostOk,
                Apply = s =>
                {
                    string scheme = PowerUtil.GetActiveSchemeGuid();
                    if (scheme == null) throw new Exception(Loc.T("tw.pwr_no_act"));
                    s.SetBoost(scheme, 3);
                }
            });

            // 14. Windowed games optimizations (Win11 Flip Model)
            string curGlobal = Util.RegRead(RegistryHive.CurrentUser, GpuPrefsKey, "DirectXUserGlobalSettings") as string ?? "";
            bool swapOn = Regex.IsMatch(curGlobal, "SwapEffectUpgradeEnable=1;", RegexOptions.IgnoreCase);
            var t7 = new Tweak
            {
                Id = "swap_effect",
                Category = "GPU",
                Title = Loc.T("tw.swap.t"),
                Description = Loc.T("tw.swap.d"),
                CurrentValue = !r.IsWin11 ? "Win 10" : (swapOn ? onTxt : offTxt),
                TargetValue = onTxt,
                Impact = Loc.T("tw.imp_lat"),
                Risk = riskSafe,
                AlreadyApplied = r.IsWin11 && swapOn,
                Recommended = r.IsWin11 && !swapOn,
                Available = r.IsWin11 && !swapOn,
                UnavailableReason = !r.IsWin11 ? Loc.T("tw.win11_only") : alreadyTxt
            };
            t7.Apply = s =>
            {
                string cur = Util.RegRead(RegistryHive.CurrentUser, GpuPrefsKey, "DirectXUserGlobalSettings") as string ?? "";
                string nv;
                if (Regex.IsMatch(cur, "SwapEffectUpgradeEnable=\\d;")) nv = Regex.Replace(cur, "SwapEffectUpgradeEnable=\\d;", "SwapEffectUpgradeEnable=1;");
                else nv = (cur.Length > 0 && !cur.EndsWith(";") ? cur + ";" : cur) + "SwapEffectUpgradeEnable=1;";
                if (nv != cur) s.SetReg(RegistryHive.CurrentUser, GpuPrefsKey, "DirectXUserGlobalSettings", nv, RegistryValueKind.String);
            };
            list.Add(t7);

            // 15. Disable Mouse Acceleration (Enhanced Pointer Precision — optional opt-in)
            string ms = Util.RegRead(RegistryHive.CurrentUser, MouseKey, "MouseSpeed") as string ?? "1";
            bool mouseFlat = ms == "0";
            list.Add(new Tweak
            {
                Id = "mouse_accel",
                Category = "OS",
                Title = Loc.T("tw.mouse.t"),
                Description = Loc.T("tw.mouse.d"),
                CurrentValue = mouseFlat ? offTxt : onTxt,
                TargetValue = offTxt,
                Impact = Loc.T("tw.imp_ctrl"),
                Risk = riskOpt,
                AlreadyApplied = mouseFlat,
                Available = !mouseFlat,
                UnavailableReason = alreadyTxt,
                Recommended = false,
                Apply = s =>
                {
                    s.SetReg(RegistryHive.CurrentUser, MouseKey, "MouseSpeed", "0", RegistryValueKind.String);
                    s.SetReg(RegistryHive.CurrentUser, MouseKey, "MouseThreshold1", "0", RegistryValueKind.String);
                    s.SetReg(RegistryHive.CurrentUser, MouseKey, "MouseThreshold2", "0", RegistryValueKind.String);
                }
            });

            // 16. Disable Fullscreen Optimizations (Win10 legacy opt-in only)
            if (!r.IsWin11 && exes.Count > 0)
            {
                bool fsoDis = true;
                foreach (var exe in exes)
                {
                    string lay = Util.RegRead(RegistryHive.CurrentUser, LayersKey, exe) as string ?? "";
                    if (lay.IndexOf("DISABLEDXMAXIMIZEDWINDOWEDMODE", StringComparison.OrdinalIgnoreCase) < 0) { fsoDis = false; break; }
                }
                list.Add(new Tweak
                {
                    Id = "fso_off",
                    Category = "GPU",
                    Title = Loc.T("tw.fso.t"),
                    Description = Loc.T("tw.fso.d"),
                    CurrentValue = fsoDis ? offTxt : onTxt,
                    TargetValue = offTxt,
                    Impact = Loc.T("tw.imp_lat"),
                    Risk = riskOpt,
                    AlreadyApplied = fsoDis,
                    Available = !fsoDis,
                    UnavailableReason = alreadyTxt,
                    Recommended = false,
                    Apply = s =>
                    {
                        foreach (var exe in exes)
                        {
                            string lay = Util.RegRead(RegistryHive.CurrentUser, LayersKey, exe) as string ?? "";
                            if (lay.IndexOf("DISABLEDXMAXIMIZEDWINDOWEDMODE", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                            string nv = string.IsNullOrWhiteSpace(lay) ? "~ DISABLEDXMAXIMIZEDWINDOWEDMODE" : lay.Trim() + " DISABLEDXMAXIMIZEDWINDOWEDMODE";
                            s.SetReg(RegistryHive.CurrentUser, LayersKey, exe, nv, RegistryValueKind.String);
                        }
                    }
                });
            }

            // 17. Clear PoE 2 shader cache (manual opt-in)
            var dirs = r.Game.ShaderCacheDirs.ToList();
            list.Add(new Tweak
            {
                Id = "shader_cache",
                Category = Loc.T("tw.cat_cache"),
                Title = Loc.F("tw.shd.t", Util.Bytes(r.Game.ShaderCacheBytes)),
                Description = Loc.T("tw.shd.d"),
                CurrentValue = Util.Bytes(r.Game.ShaderCacheBytes),
                TargetValue = "0 B",
                Impact = Loc.T("tw.imp_stab"),
                Risk = riskOpt,
                Recommended = false,
                Reversible = false,
                Available = dirs.Count > 0 && r.Game.ShaderCacheBytes > 0,
                UnavailableReason = dirs.Count == 0 ? Loc.T("tw.cache_404") : Loc.T("tw.cache_empty"),
                Apply = s =>
                {
                    foreach (var d in dirs)
                    {
                        long freed; int failed;
                        int removed = Util.ClearDirContents(d, out freed, out failed);
                        s.Log.Add(Loc.F("tw.shd.log",
                            Path.GetFileName(d), Loc.Plural(removed, "pl.file"), Util.Bytes(freed),
                            failed > 0 ? Loc.F("tw.shd.skip", Loc.Plural(failed, "pl.busy")) : ""));
                    }
                }
            });

            // 18. Clear NVIDIA DXCache (manual opt-in)
            if (!string.IsNullOrEmpty(r.Game.NvidiaCacheDir))
            {
                string nvDir = r.Game.NvidiaCacheDir;
                list.Add(new Tweak
                {
                    Id = "nvidia_dxcache",
                    Category = Loc.T("tw.cat_cache"),
                    Title = Loc.F("tw.nv.t", Util.Bytes(r.Game.NvidiaCacheBytes)),
                    Description = Loc.T("tw.nv.d"),
                    CurrentValue = Util.Bytes(r.Game.NvidiaCacheBytes),
                    TargetValue = "0 B",
                    Impact = Loc.T("tw.imp_stab"),
                    Risk = riskOpt,
                    Recommended = false,
                    Reversible = false,
                    Available = r.Game.NvidiaCacheBytes > 0,
                    UnavailableReason = Loc.T("tw.cache_empty"),
                    Apply = s =>
                    {
                        long freed; int failed;
                        int removed = Util.ClearDirContents(nvDir, out freed, out failed);
                        s.Log.Add(Loc.F("tw.nv.log",
                            Loc.Plural(removed, "pl.file"), Util.Bytes(freed),
                            failed > 0 ? Loc.F("tw.shd.skip", Loc.Plural(failed, "pl.busy")) : ""));
                    }
                });
            }

            foreach (var t in list)
            {
                t.DefaultRecommended = t.Recommended;
                if (!r.IsAdmin && t.RequiresAdmin && t.Available)
                {
                    t.Available = false;
                    t.UnavailableReason = Loc.T("tw.need_admin");
                }
            }
            return list;
        }
    }
}

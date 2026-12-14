using System;
using System.Collections.Generic;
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

        public static bool QueryBoost(string scheme, out int ac, out int dc)
        {
            ac = dc = -1;
            string o = Util.Run("powercfg", "/query " + scheme + " SUB_PROCESSOR PERFBOOSTMODE");
            var ms = Regex.Matches(o, "0x([0-9a-fA-F]{8})");
            if (ms.Count < 2) return false;
            ac = Convert.ToInt32(ms[ms.Count - 2].Groups[1].Value, 16);
            dc = Convert.ToInt32(ms[ms.Count - 1].Groups[1].Value, 16);
            return true;
        }
    }

    public class Tweak
    {
        public string Id = "";
        public string Title = "";
        public string Description = "";
        public bool RequiresAdmin;
        public bool Recommended;
        public bool Reversible = true;
        public bool Available = true;
        public string UnavailableReason = "";
        public Action<BackupSession> Apply;
    }

    public static class SystemTweaks
    {
        public static List<Tweak> Build(SystemReport r, PlanOptions o, Plan plan)
        {
            var list = new List<Tweak>();
            var exes = r.Game.Exes.ToList();
            var names = GameLocator.ExeNames(r);
            bool anti = o.AntiThrottle || r.CpuThrottleDetected || r.LastBottleneck == Bottleneck.Thermal;

            // 1. High-performance GPU
            var t1 = new Tweak
            {
                Id = "gpu_pref",
                Title = Loc.T("tw.gpu.t"),
                Description = Loc.T("tw.gpu.d"),
                Recommended = true
            };
            if (exes.Count == 0) { t1.Available = false; t1.UnavailableReason = Loc.T("tw.no_game"); }
            t1.Apply = s =>
            {
                foreach (var exe in exes)
                    s.SetReg(RegistryHive.CurrentUser, @"Software\Microsoft\DirectX\UserGpuPreferences", exe, "GpuPreference=2;", RegistryValueKind.String);
            };
            list.Add(t1);

            // 2. Game Mode
            list.Add(new Tweak
            {
                Id = "game_mode",
                Title = Loc.T("tw.gm.t"),
                Description = r.GameModeOn ? Loc.T("tw.gm.d_on") : Loc.T("tw.gm.d_off"),
                Recommended = !r.GameModeOn,
                Apply = s =>
                {
                    s.SetReg(RegistryHive.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1, RegistryValueKind.DWord);
                    s.SetReg(RegistryHive.CurrentUser, @"Software\Microsoft\GameBar", "AllowAutoGameMode", 1, RegistryValueKind.DWord);
                }
            });

            // 3. Game DVR
            list.Add(new Tweak
            {
                Id = "game_dvr",
                Title = Loc.T("tw.dvr.t"),
                Description = r.GameDvrBackgroundOn ? Loc.T("tw.dvr.d_on") : Loc.T("tw.dvr.d_off"),
                Recommended = r.GameDvrBackgroundOn,
                Apply = s =>
                {
                    s.SetReg(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0, RegistryValueKind.DWord);
                    s.SetReg(RegistryHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", 0, RegistryValueKind.DWord);
                }
            });

            // 4. Power plan
            var t4 = new Tweak { Id = "power", Title = Loc.T("tw.pwr.t") };
            bool curHigh = PowerUtil.IsHighPerf(r.PowerSchemeGuid, r.PowerSchemeName);
            if (r.CpuDualCcdX3D)
            {
                t4.Title = Loc.T("tw.pwr_x3d.t");
                t4.Description = curHigh ? Loc.T("tw.pwr_x3d.d_h") : Loc.T("tw.pwr_x3d.d_ok");
                t4.Recommended = curHigh;
                t4.Available = curHigh;
                if (!curHigh) t4.UnavailableReason = Loc.T("tw.already_opt");
                t4.Apply = s => s.SetActiveScheme(r.PowerSchemeGuid, PowerUtil.Balanced);
            }
            else if (r.IsLaptop)
            {
                t4.Description = Loc.T("tw.pwr_lap.d");
                t4.Available = false; t4.UnavailableReason = Loc.T("tw.laptop");
            }
            else
            {
                t4.Title = Loc.T("tw.pwr_hi.t");
                t4.Description = curHigh ? Loc.T("tw.pwr_hi.d_on") : Loc.T("tw.pwr_hi.d_off");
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

            // 5. Anti-throttle Turbo Boost
            list.Add(new Tweak
            {
                Id = "boost",
                Title = Loc.T("tw.boost.t"),
                Description = Loc.T("tw.boost.d"),
                RequiresAdmin = true,
                Recommended = anti,
                Apply = s =>
                {
                    string scheme = null;
                    var m = Regex.Match(Util.Run("powercfg", "/getactivescheme"), "([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})");
                    if (m.Success) scheme = m.Groups[1].Value.ToLowerInvariant();
                    if (scheme == null) throw new Exception(Loc.T("tw.pwr_no_act"));
                    s.SetBoost(scheme, 3);
                }
            });

            // 6. Process priority
            list.Add(new Tweak
            {
                Id = "priority",
                Title = Loc.T("tw.prio.t"),
                Description = Loc.T("tw.prio.d"),
                RequiresAdmin = true,
                Recommended = r.CpuTier <= 3 || o.Profile == Profile.UltraPerf,
                Apply = s =>
                {
                    foreach (var n in names)
                        s.SetReg(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + n + @"\PerfOptions", "CpuPriorityClass", 6, RegistryValueKind.DWord);
                }
            });

            // 7. Windowed games optimizations (Win11, DX11)
            bool dx11 = plan != null && plan.Renderer == "DirectX11";
            var t7 = new Tweak
            {
                Id = "swap_effect",
                Title = Loc.T("tw.swap.t"),
                Description = Loc.T("tw.swap.d"),
                Recommended = dx11,
                Available = r.IsWin11
            };
            if (!r.IsWin11) t7.UnavailableReason = Loc.T("tw.win11_only");
            t7.Apply = s =>
            {
                string cur = Util.RegRead(RegistryHive.CurrentUser, @"Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings") as string ?? "";
                string nv;
                if (Regex.IsMatch(cur, "SwapEffectUpgradeEnable=\\d;")) nv = Regex.Replace(cur, "SwapEffectUpgradeEnable=\\d;", "SwapEffectUpgradeEnable=1;");
                else nv = (cur.Length > 0 && !cur.EndsWith(";") ? cur + ";" : cur) + "SwapEffectUpgradeEnable=1;";
                if (nv != cur) s.SetReg(RegistryHive.CurrentUser, @"Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings", nv, RegistryValueKind.String);
            };
            list.Add(t7);

            // 8. Clear PoE 2 shader cache
            var dirs = r.Game.ShaderCacheDirs.ToList();
            list.Add(new Tweak
            {
                Id = "shader_cache",
                Title = Loc.F("tw.shd.t", Util.Bytes(r.Game.ShaderCacheBytes)),
                Description = Loc.T("tw.shd.d"),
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

            // 9. Clear NVIDIA DXCache
            if (!string.IsNullOrEmpty(r.Game.NvidiaCacheDir))
            {
                string nvDir = r.Game.NvidiaCacheDir;
                list.Add(new Tweak
                {
                    Id = "nvidia_dxcache",
                    Title = Loc.F("tw.nv.t", Util.Bytes(r.Game.NvidiaCacheBytes)),
                    Description = Loc.T("tw.nv.d"),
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

            if (!r.IsAdmin)
                foreach (var t in list)
                    if (t.RequiresAdmin && t.Available) { t.Available = false; t.UnavailableReason = Loc.T("tw.need_admin"); }
            return list;
        }
    }
}

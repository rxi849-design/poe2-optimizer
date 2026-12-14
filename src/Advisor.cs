using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Poe2Optimizer
{
    /// <summary>System diagnostics: issues, warnings and recommendations.</summary>
    public static class Advisor
    {
        public static void Analyze(SystemReport r)
        {
            var g = r.MainGpu;
            var gm = r.Game;
            string CPU = Loc.T("cat.cpu");
            string GPU = Loc.T("cat.gpu");
            string RAM = Loc.T("cat.ram");
            string MON = Loc.T("cat.mon");
            string WIN = Loc.T("cat.win");
            string GAME = Loc.T("cat.game");
            string PWR = Loc.T("cat.pwr");
            string DISK = Loc.T("cat.disk");
            string BG = Loc.T("cat.bg");

            // Game
            if (gm.InstallDir == null) r.Add(Severity.Warning, GAME, Loc.T("a.g_404"));
            else r.Add(Severity.Ok, GAME, Loc.F("a.g_ok", gm.Source, gm.InstallDir));
            if (!gm.ConfigExists) r.Add(Severity.Critical, GAME, Loc.T("a.g_nocfg"));
            if (gm.IsRunning) r.Add(Severity.Critical, GAME, Loc.T("a.g_run"));
            if (gm.DocumentsOnOneDrive) r.Add(Severity.Warning, GAME, Loc.T("a.g_od"));
            if (gm.ShaderCacheBreakdown.Count > 0)
            {
                string parts = string.Join(", ", gm.ShaderCacheBreakdown.Select(kv => kv.Key + ": " + Util.Bytes(kv.Value)));
                if (gm.ShaderCacheBytes >= 4L * 1024 * 1024 * 1024)
                    r.Add(Severity.Warning, GAME, Loc.F("a.g_shd_big", Util.Bytes(gm.ShaderCacheBytes), parts));
                else
                    r.Add(Severity.Ok, GAME, Loc.F("a.g_shd_ok", Util.Bytes(gm.ShaderCacheBytes), parts));
            }
            else if (gm.ShaderCacheBytes > 0)
            {
                r.Add(gm.ShaderCacheBytes >= 4L * 1024 * 1024 * 1024 ? Severity.Warning : Severity.Ok, GAME, Loc.F("a.g_shd_ok2", Util.Bytes(gm.ShaderCacheBytes)));
            }
            else
            {
                r.Add(Severity.Info, GAME, Loc.T("a.g_shd_no"));
            }
            if (gm.ConfigExists) AnalyzeConfig(r, gm.ConfigPath, GAME);

            // Disk
            const long GB = 1024L * 1024 * 1024;
            if (gm.InstallDir != null)
            {
                if (gm.DriveType.Contains("HDD")) r.Add(Severity.Critical, DISK, Loc.T("a.d_hdd"));
                else if (gm.DriveType.Contains("SSD")) r.Add(Severity.Ok, DISK, Loc.F("a.d_ssd", gm.DriveType, gm.DriveLetter));
                if (gm.DriveFreeBytes >= 0)
                {
                    if (gm.DriveFreeBytes < 10L * GB)
                        r.Add(Severity.Critical, DISK, Loc.F("a.d_g10", gm.DriveLetter, Util.Bytes(gm.DriveFreeBytes)));
                    else if (gm.DriveFreeBytes < 20L * GB)
                        r.Add(Severity.Warning, DISK, Loc.F("a.d_g20", gm.DriveLetter, Util.Bytes(gm.DriveFreeBytes)));
                    else
                        r.Add(Severity.Ok, DISK, Loc.F("a.d_gok", gm.DriveLetter, Util.Bytes(gm.DriveFreeBytes)));
                }
            }
            if (r.SystemDriveFreeBytes >= 0 && !string.Equals(r.SystemDriveLetter, gm.DriveLetter, StringComparison.OrdinalIgnoreCase))
            {
                if (r.SystemDriveFreeBytes < 10L * GB)
                    r.Add(Severity.Critical, DISK, Loc.F("a.d_s10", r.SystemDriveLetter, Util.Bytes(r.SystemDriveFreeBytes)));
                else if (r.SystemDriveFreeBytes < 20L * GB)
                    r.Add(Severity.Warning, DISK, Loc.F("a.d_s20", r.SystemDriveLetter, Util.Bytes(r.SystemDriveFreeBytes)));
                else
                    r.Add(Severity.Ok, DISK, Loc.F("a.d_sok", r.SystemDriveLetter, Util.Bytes(r.SystemDriveFreeBytes)));
            }

            // CPU
            r.Add(Severity.Info, CPU, Loc.F("a.c_info",
                r.CpuName,
                Loc.Plural(r.CpuCores, "pl.core"),
                Loc.Plural(r.CpuThreads, "pl.thread"),
                r.CpuTier));
            if (r.CpuTier <= 2) r.Add(Severity.Warning, CPU, Loc.T("a.c_low"));
            if (r.CpuX3D) r.Add(Severity.Ok, CPU, Loc.T("a.c_x3d"));
            if (r.CpuDualCcdX3D) r.Add(Severity.Warning, CPU, Loc.T("a.c_x3d2"));
            if (r.CpuVendor == Vendor.Intel && System.Text.RegularExpressions.Regex.IsMatch(r.CpuName, @"i[579]-1[34]\d{3}"))
                r.Add(Severity.Critical, CPU, Loc.T("a.c_i13"));
            if (r.CpuHybrid) r.Add(Severity.Info, CPU, Loc.T("a.c_hyb"));

            // GPU
            r.Add(Severity.Info, GPU, Loc.F("a.v_info", g.Name, g.VramMB > 0 ? Util.Bytes(g.VramMB * 1024L * 1024) : "?", g.Tier));
            if (g.VramMB > 0 && g.VramMB < 6000 && !g.IsIntegrated) r.Add(Severity.Warning, GPU, Loc.T("a.v_lowv"));
            if (g.IsIntegrated) r.Add(Severity.Warning, GPU, Loc.T("a.v_igpu"));
            if (r.HybridGraphics) r.Add(Severity.Warning, GPU, Loc.T("a.v_hyb"));
            if (g.DriverDate.HasValue && (DateTime.Now - g.DriverDate.Value).TotalDays > 180)
                r.Add(Severity.Warning, GPU, Loc.F("a.v_drv", g.DriverDate.Value.ToString("dd.MM.yyyy")));
            if (g.Vendor == Vendor.Nvidia) r.Add(Severity.Info, GPU, Loc.T("a.v_nv"));
            if (g.Vendor == Vendor.Amd) r.Add(Severity.Info, GPU, Loc.T("a.v_amd"));
            if (g.Vendor == Vendor.Intel && !g.IsIntegrated) r.Add(Severity.Info, GPU, Loc.T("a.v_arc"));
            if (r.Drivers != null && r.Drivers.NvidiaCacheLimit != null && r.Drivers.NvidiaCacheLimit.Applicable)
            {
                var lim = r.Drivers.NvidiaCacheLimit;
                long nvBytes = gm.GpuCacheBytes > 0 ? gm.GpuCacheBytes : gm.NvidiaCacheBytes;
                if (lim.Disabled) r.Add(Severity.Critical, GPU, Loc.T("a.nv_lim_off"));
                else if (lim.Unlimited) r.Add(Severity.Ok, GPU, Loc.F("a.nv_lim_ok", Loc.T("drv.lim_unlim")));
                else if (lim.Known && lim.LimitMB > 0)
                    r.Add(lim.LimitMB < 5120 ? Severity.Warning : Severity.Ok, GPU,
                        Loc.F(lim.LimitMB < 5120 ? "a.nv_lim_low" : "a.nv_lim_ok", Util.Bytes(lim.LimitMB * 1048576L)));
                else
                {
                    long maxNvDir = 0;
                    foreach (var ce in gm.GpuCacheEntries)
                        if (ce.Label.StartsWith("NVIDIA", StringComparison.OrdinalIgnoreCase) && ce.Bytes > maxNvDir) maxNvDir = ce.Bytes;
                    if (maxNvDir == 0) maxNvDir = nvBytes;
                    if (maxNvDir >= (long)(3.3 * 1024 * 1024 * 1024) && maxNvDir <= (long)(4.5 * 1024 * 1024 * 1024))
                        r.Add(Severity.Warning, GPU, Loc.F("a.nv_lim_near", Util.Bytes(maxNvDir)));
                }
            }
            if (r.Drivers != null)
            {
                foreach (var it in r.Drivers.Items)
                    if ((it.Category == "API" || it.Category == "Runtime") && (it.Status == Severity.Warning || it.Status == Severity.Critical))
                        r.Add(it.Status, WIN, Loc.F("a.rt_miss", it.Name));
            }
            if (r.Maintenance != null && (r.Maintenance.TotalBytes >= 50L * 1024 * 1024 || r.Maintenance.DumpFiles.Count > 0))
                r.Add(Severity.Info, GAME, Loc.F("a.logs_big", Util.Bytes(r.Maintenance.TotalBytes)));

            // RAM
            int sticks = r.Ram.Count;
            if (sticks > 0)
                r.Add(Severity.Info, RAM, Loc.F("a.r_info",
                    Util.Bytes(r.RamTotalMB * 1024L * 1024), r.RamType, sticks, r.RamConfigured,
                    r.RamRated > r.RamConfigured ? Loc.F("a.r_rated", r.RamRated) : ""));
            else
                r.Add(Severity.Info, RAM, Loc.F("a.r_nowmi", Util.Bytes(r.RamTotalMB * 1024L * 1024)));
            if (r.RamTotalMB > 0 && r.RamTotalMB < 15000) r.Add(Severity.Critical, RAM, Loc.T("a.r_low"));
            if (r.RamAvailMB >= 0)
            {
                string availTxt = Util.Bytes(r.RamAvailMB * 1024L * 1024);
                string usageTxt;
                int usedPct = 0;
                if (r.RamTotalMB > 0)
                {
                    long usedMB = Math.Max(0, r.RamTotalMB - r.RamAvailMB);
                    usedPct = (int)Math.Round(100.0 * usedMB / r.RamTotalMB);
                    usageTxt = Loc.F("a.r_used",
                        Util.Bytes(usedMB * 1024L * 1024),
                        Util.Bytes(r.RamTotalMB * 1024L * 1024),
                        usedPct,
                        availTxt);
                }
                else
                {
                    usageTxt = Loc.F("a.r_free", availTxt);
                }

                if (!gm.IsRunning && (r.RamAvailMB < 4096 || usedPct >= 85))
                    r.Add(Severity.Critical, RAM, Loc.F("a.r_c1", usageTxt));
                else if (!gm.IsRunning && (r.RamAvailMB < 6144 || usedPct >= 75))
                    r.Add(Severity.Warning, RAM, Loc.F("a.r_w1", usageTxt));
                else if (gm.IsRunning && (r.RamAvailMB < 2048 || usedPct >= 92))
                    r.Add(Severity.Critical, RAM, Loc.F("a.r_c2", usageTxt));
                else if (gm.IsRunning && (r.RamAvailMB < 4096 || usedPct >= 85))
                    r.Add(Severity.Warning, RAM, Loc.F("a.r_w2", usageTxt));
                else
                    r.Add(Severity.Ok, RAM, Loc.F("a.r_ok", usageTxt));
            }
            if (sticks == 1 && !r.RamType.StartsWith("LP")) r.Add(Severity.Critical, RAM, Loc.T("a.r_1ch"));
            if (sticks >= 2 && r.Ram.Select(x => x.CapacityMB).Distinct().Count() > 1) r.Add(Severity.Warning, RAM, Loc.T("a.r_mix"));
            if (sticks == 4 && r.RamType == "DDR5") r.Add(Severity.Info, RAM, Loc.T("a.r_4d5"));
            switch (r.XmpStatus)
            {
                case "off": r.Add(Severity.Critical, RAM, Loc.F("a.r_xoff", r.RamConfigured)); break;
                case "likely_off": r.Add(Severity.Warning, RAM, Loc.F("a.r_xlo", r.RamConfigured)); break;
                case "on": r.Add(Severity.Ok, RAM, Loc.F("a.r_xon", r.RamConfigured)); break;
                case "n/a": r.Add(Severity.Info, RAM, Loc.T("a.r_xna")); break;
            }

            // Monitor
            var d = r.Display;
            r.Add(Severity.Info, MON, Loc.F("a.m_info", d.Width, d.Height, d.Refresh));
            if (d.MaxRefreshAtRes > d.Refresh + 5) r.Add(Severity.Critical, MON, Loc.F("a.m_hz", d.MaxRefreshAtRes, d.Refresh));
            if (d.Width >= 3800 && g.Tier <= 4) r.Add(Severity.Info, MON, Loc.T("a.m_4k"));

            // Power / thermals
            if (r.IsLaptop)
            {
                r.Add(Severity.Info, PWR, Loc.T("a.p_lap"));
                if (r.OnBattery) r.Add(Severity.Critical, PWR, Loc.T("a.p_bat"));
            }
            string pwrName = r.PowerSchemeName == "" ? "?" : r.PowerSchemeName;
            string pwrLower = pwrName.ToLowerInvariant();
            bool isPowerSaver = string.Equals(r.PowerSchemeGuid, "a1841308-3541-4fab-bc81-f71556f20b4a", StringComparison.OrdinalIgnoreCase)
                || pwrLower.Contains("power saver") || pwrLower.Contains("экономия энергии");
            bool isHighPerf = PowerUtil.IsHighPerf(r.PowerSchemeGuid, r.PowerSchemeName);
            if (r.PowerSchemeName == "")
                r.Add(Severity.Warning, PWR, Loc.T("a.p_none"));
            else if (isPowerSaver)
                r.Add(Severity.Critical, PWR, Loc.F("a.p_save", pwrName));
            else if (r.CpuDualCcdX3D)
                r.Add(isHighPerf ? Severity.Warning : Severity.Ok, PWR, Loc.F(isHighPerf ? "a.p_x3dh" : "a.p_x3do", pwrName));
            else if (!r.IsLaptop)
                r.Add(isHighPerf ? Severity.Ok : Severity.Warning, PWR, Loc.F(isHighPerf ? "a.p_pco" : "a.p_pcl", pwrName));
            else
                r.Add(Severity.Ok, PWR, Loc.F("a.p_lapo", pwrName));
            r.Add(Severity.Info, PWR, Loc.T("a.p_info"));

            // Windows
            r.Add(Severity.Info, WIN, Loc.F("a.w_os", r.OsName, r.OsBuild, r.IsAdmin ? "" : Loc.T("a.w_noadm")));
            if (!r.GameModeOn) r.Add(Severity.Warning, WIN, Loc.T("a.w_gm"));
            if (r.GameDvrBackgroundOn) r.Add(Severity.Warning, WIN, Loc.T("a.w_dvr"));
            if (!r.PagefileEnabled)
            {
                r.Add(Severity.Critical, WIN, Loc.T("a.w_pf0"));
            }
            else if (r.PagefileAllocatedMB >= 0)
            {
                string pfCur = Util.Bytes(r.PagefileAllocatedMB * 1024L * 1024);
                string pfDetails = r.PagefileMaxMB > 0
                    ? Loc.F("a.w_pfm", pfCur, Util.Bytes(r.PagefileMaxMB * 1024L * 1024))
                    : pfCur + (r.PagefileAuto ? Loc.T("a.w_pfa") : "");
                bool cappedBelow8 = r.PagefileMaxMB > 0 && r.PagefileMaxMB < 8192;
                bool cappedBelow4 = r.PagefileMaxMB > 0 && r.PagefileMaxMB < 4096;
                if ((!r.PagefileAuto && r.PagefileAllocatedMB < 4096) || cappedBelow4)
                    r.Add(Severity.Critical, WIN, Loc.F("a.w_pfc", pfDetails));
                else if (r.PagefileAllocatedMB < 8192 && (!r.PagefileAuto || cappedBelow8))
                    r.Add(Severity.Warning, WIN, Loc.F("a.w_pfw", pfDetails));
                else if (r.PagefileAllocatedMB < 8192 && r.PagefileAuto)
                    r.Add(r.SystemDriveFreeBytes >= 0 && r.SystemDriveFreeBytes < 16L * GB ? Severity.Warning : Severity.Ok, WIN, Loc.F("a.w_pfaw", pfDetails));
                else
                    r.Add(Severity.Ok, WIN, Loc.F("a.w_pfok", pfDetails));
            }
            if (r.Hags == 2) r.Add(Severity.Info, WIN, Loc.T("a.w_hags"));
            if (r.HvciOn) r.Add(Severity.Info, WIN, Loc.T("a.w_hvci"));
            if (r.ActiveBrowsersCount >= 2)
                r.Add(Severity.Warning, BG, Loc.F("a.b_br", Loc.Plural(r.ActiveBrowsersCount, "pl.br")));
            if (r.ActiveOverlays.Count > 0)
                r.Add(Severity.Warning, BG, Loc.F("a.b_ov", r.ActiveOverlays.Count, string.Join(", ", r.ActiveOverlays)));
            if (r.SqlExpressRunning)
                r.Add(Severity.Warning, BG, Loc.F("a.b_sql", r.SqlServiceInfo, r.SqlRamBytes > 0 ? Loc.F("a.b_sqlr", Util.Bytes(r.SqlRamBytes)) : ""));
            if (r.ActiveBrowsersCount < 2 && r.ActiveOverlays.Count == 0 && !r.SqlExpressRunning && r.HeavyRamApps.Count == 0)
                r.Add(Severity.Ok, BG, Loc.T("a.b_ok"));
            foreach (var h in r.HeavyRamApps)
                r.Add(Severity.Info, BG, Loc.F("a.b_heavy", h));
            foreach (var b in r.BackgroundApps) r.Add(Severity.Info, BG, b);
        }

        static void AnalyzeConfig(SystemReport r, string configPath, string cat)
        {
            try
            {
                if ((File.GetAttributes(configPath) & FileAttributes.ReadOnly) != 0)
                    r.Add(Severity.Info, cat, Loc.T("a.cf_ro"));
            }
            catch { }

            IniFile ini;
            try { ini = IniFile.Load(configPath); }
            catch { return; }

            string sec, key, val;
            if (ini.Find(new[] { "renderer_type", "renderer" }, out sec, out key, out val))
            {
                string cur = val.Trim();
                string cl = cur.ToLowerInvariant();
                bool modernGpu = r.MainGpu != null && !r.MainGpu.IsIntegrated && r.MainGpu.PerfIndex >= 30 && (r.MainGpu.VramMB == 0 || r.MainGpu.VramMB >= 2500);
                if (cl == "directx11" && modernGpu)
                    r.Add(Severity.Warning, cat, Loc.F("a.cf_dx11", key, cur, r.MainGpu.Vendor == Vendor.Amd ? Loc.T("a.cf_orvk") : ""));
                else if (cl == "directx12" || cl == "vulkan" || cl == "directx11")
                    r.Add(Severity.Ok, cat, Loc.F("a.cf_rend", cur));
            }
            if (r.MainGpu != null && r.MainGpu.VramMB > 0 && ini.Find(new[] { "texture_quality" }, out sec, out key, out val))
            {
                string cur = val.Trim();
                string vramTxt = Util.Bytes(r.MainGpu.VramMB * 1024L * 1024);
                var tm = System.Text.RegularExpressions.Regex.Match(cur, "(Low|Medium|High|Ultra|VeryHigh)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (tm.Success)
                {
                    string lvl = tm.Groups[1].Value.ToLowerInvariant();
                    bool isHigh = lvl == "high" || lvl == "ultra" || lvl == "veryhigh";
                    bool isMed = lvl == "medium";
                    if (isHigh && r.MainGpu.VramMB < 7000)
                        r.Add(Severity.Critical, cat, Loc.F("a.cf_thc", cur, vramTxt));
                    else if (isHigh && r.MainGpu.VramMB < 10000)
                        r.Add(Severity.Warning, cat, Loc.F("a.cf_thw", cur, vramTxt));
                    else if (isMed && r.MainGpu.VramMB < 4000)
                        r.Add(Severity.Warning, cat, Loc.F("a.cf_tmw", cur, vramTxt));
                    else if (isMed && r.MainGpu.VramMB < 6800)
                        r.Add(Severity.Info, cat, Loc.F("a.cf_tm6", cur, vramTxt));
                    else
                        r.Add(Severity.Ok, cat, Loc.F("a.cf_tok", cur, vramTxt));
                }
                else
                {
                    r.Add(Severity.Info, cat, Loc.F("a.cf_tinf", cur, vramTxt));
                }
            }
            if (ini.Find(new[] { "engine_multithreading_mode", "engine_multithreading", "multithreading" }, out sec, out key, out val))
            {
                string cl = val.Trim().ToLowerInvariant();
                if (cl == "disabled" || cl == "false" || cl == "0" || cl == "off")
                    r.Add(Severity.Critical, cat, Loc.F("a.cf_mt0", key, val.Trim()));
                else
                    r.Add(Severity.Ok, cat, Loc.F("a.cf_mt1", key, val.Trim()));
            }
            if (ini.Find(new[] { "vsync", "vertical_sync", "use_vsync" }, out sec, out key, out val))
            {
                string cl = val.Trim().ToLowerInvariant();
                if (cl == "true" || cl == "1" || cl == "on" || cl == "enabled")
                {
                    string vsSec, vsKey, vsMode;
                    bool locked = ini.Find(new[] { "vsync_mode" }, out vsSec, out vsKey, out vsMode) &&
                                  vsMode.Trim().Equals("locked", StringComparison.OrdinalIgnoreCase);
                    r.Add(locked ? Severity.Critical : Severity.Warning, cat,
                        locked ? Loc.F("a.cf_vslock", key, val.Trim()) : Loc.F("a.cf_vs1", key, val.Trim()));
                }
                else if (cl == "false" || cl == "0" || cl == "off" || cl == "disabled")
                    r.Add(Severity.Ok, cat, Loc.T("a.cf_vs0"));
            }
            if (ini.Find(new[] { "use_dynamic_particle_culling2", "dynamic_culling", "use_dynamic_particle_culling" }, out sec, out key, out val))
            {
                string cl = val.Trim().ToLowerInvariant();
                if (cl == "false" || cl == "0" || cl == "off")
                    r.Add(Severity.Warning, cat, Loc.F("a.cf_cu0", key, val.Trim()));
                else
                    r.Add(Severity.Ok, cat, Loc.F("a.cf_cu1", key, val.Trim()));
            }
            if (r.MainGpu != null && r.MainGpu.Tier <= 3 && ini.Find(new[] { "global_illumination_detail", "global_illumination" }, out sec, out key, out val))
            {
                int gi;
                if (int.TryParse(val.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out gi) && gi > 0)
                    r.Add(Severity.Warning, cat, Loc.F("a.cf_gi", key, gi, r.MainGpu.Tier));
            }
            if (r.CpuTier <= 3 && ini.Find(new[] { "channel_count" }, out sec, out key, out val))
            {
                if (val.Trim().Equals("high", StringComparison.OrdinalIgnoreCase))
                    r.Add(Severity.Warning, cat, Loc.F("a.cf_ch", r.CpuTier));
            }

            var noise = new List<string>();
            if (ini.Find(new[] { "bloom_strength" }, out sec, out key, out val))
            {
                double b;
                if (double.TryParse(val.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out b) && b > 0.15)
                    noise.Add("Bloom=" + b.ToString("0.00", CultureInfo.InvariantCulture));
            }
            if (ini.Find(new[] { "screenspace_effects" }, out sec, out key, out val) && val.Trim() == "1")
                noise.Add("Screen Space");
            if (ini.Find(new[] { "time_manipulation_effects" }, out sec, out key, out val) && val.Trim().Equals("true", StringComparison.OrdinalIgnoreCase))
                noise.Add(Loc.T("a.cf_tfx"));
            if (ini.Find(new[] { "runic_ward_screenspace_effects" }, out sec, out key, out val) && val.Trim().Equals("true", StringComparison.OrdinalIgnoreCase))
                noise.Add("Runic Ward");
            if (noise.Count >= 2)
                r.Add(Severity.Info, cat, Loc.F("a.cf_noise", string.Join(", ", noise)));

            var uiCpu = new List<string>();
            if (ini.Find(new[] { "hide_all_filtered_ground_items" }, out sec, out key, out val) && val.Trim().Equals("false", StringComparison.OrdinalIgnoreCase))
                uiCpu.Add(Loc.T("a.cf_ui_loot"));
            if (ini.Find(new[] { "show_enemy_mini_life_bars" }, out sec, out key, out val) && val.Trim().Equals("true", StringComparison.OrdinalIgnoreCase))
                uiCpu.Add(Loc.T("a.cf_ui_hp"));
            if (uiCpu.Count > 0)
                r.Add(Severity.Info, cat, Loc.F("a.cf_ui_cpu", string.Join(", ", uiCpu)));

            if (ini.Find(new[] { "networking_type" }, out sec, out key, out val) && val.Trim().Equals("lockstep", StringComparison.OrdinalIgnoreCase))
                r.Add(Severity.Info, cat, Loc.T("a.cf_lock"));
        }
    }
}

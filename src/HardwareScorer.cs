using System;
using System.Collections.Generic;
using System.Linq;

namespace Poe2Optimizer
{
    /// <summary>Вычисляет оценку готовности комплектующих ПК для Path of Exile 2 (0–100 баллов).</summary>
    public static class HardwareScorer
    {
        public static HardwareScore Evaluate(SystemReport r)
        {
            var hs = new HardwareScore();
            if (r == null) return hs;

            var g = r.MainGpu ?? new GpuInfo();
            int w = r.Display != null && r.Display.Width > 0 ? r.Display.Width : 1920;
            int h = r.Display != null && r.Display.Height > 0 ? r.Display.Height : 1080;

            // --- CPU (PoE 2 heavily rewards IPC + 3D V-Cache + 6–8+ fast cores) ---
            double cpuRaw = MapRange(r.CpuIndex, 22, 114, 15, 98);
            if (r.CpuX3D) cpuRaw += 4;
            if (r.CpuThreads <= 4) cpuRaw -= 10;
            else if (r.CpuCores >= 8) cpuRaw += 2;
            if (r.CpuLowPower) cpuRaw -= 8;
            if (r.CpuThrottleDetected) cpuRaw -= 10;
            int cpuScore = Clamp((int)Math.Round(cpuRaw), 5, 100);
            hs.Cpu = new ComponentScore
            {
                Key = "cpu",
                Label = "CPU",
                Score = cpuScore,
                Detail = string.Format("{0}C/{1}T{2}", r.CpuCores, r.CpuThreads, r.CpuX3D ? " · X3D" : ""),
                Hint = cpuScore < 60 ? Loc.T("sc2.h_cpu_low") : r.CpuX3D ? Loc.T("sc2.h_cpu_x3d") : Loc.T("sc2.h_cpu_ok")
            };

            // --- GPU (scaled to active monitor resolution) ---
            double resFactor = 1.0;
            string resTag = "1080p";
            if (w >= 3800) { resFactor = 0.50; resTag = "4K"; }
            else if (w >= 3400) { resFactor = 0.66; resTag = "UWQHD"; }
            else if (w >= 2500) { resFactor = 0.78; resTag = "1440p"; }
            else if (w < 1600) { resFactor = 1.18; resTag = h + "p"; }

            double effGpu = g.PerfIndex * resFactor;
            double gpuRaw = MapRange(effGpu, 12, 185, 10, 99);
            if (g.IsIntegrated) gpuRaw = Math.Min(gpuRaw, 42);
            int gpuScore = Clamp((int)Math.Round(gpuRaw), 5, 100);
            hs.Gpu = new ComponentScore
            {
                Key = "gpu",
                Label = "GPU",
                Score = gpuScore,
                Detail = string.Format("{0} · {1}", resTag, Loc.F("tile.tier", g.Tier)),
                Hint = gpuScore < 55 ? Loc.T("sc2.h_gpu_low") : Loc.T("sc2.h_gpu_ok")
            };

            // --- VRAM ---
            int vramScore;
            long vram = g.VramMB;
            if (g.IsIntegrated && vram <= 2048) vramScore = 24;
            else if (vram >= 15500) vramScore = 100;
            else if (vram >= 11500) vramScore = 88;
            else if (vram >= 9500) vramScore = 78;
            else if (vram >= 7500) vramScore = w >= 3800 ? 54 : 68;
            else if (vram >= 5500) vramScore = 50;
            else if (vram >= 3500) vramScore = 32;
            else if (vram > 0) vramScore = 16;
            else vramScore = 55;
            hs.Vram = new ComponentScore
            {
                Key = "vram",
                Label = "VRAM",
                Score = vramScore,
                Detail = vram > 0 ? Util.Bytes(vram * 1048576L) : "?",
                Hint = vramScore < 60 ? Loc.T("sc2.h_vram_low") : Loc.T("sc2.h_vram_ok")
            };

            // --- RAM ---
            int ramScore;
            long ram = r.RamTotalMB;
            if (ram >= 31000) ramScore = 96;
            else if (ram >= 23000) ramScore = 86;
            else if (ram >= 15000) ramScore = 74;
            else if (ram >= 11000) ramScore = 46;
            else if (ram > 0) ramScore = 24;
            else ramScore = 55;

            if (r.Ram.Count == 1 && !r.RamType.StartsWith("LP", StringComparison.OrdinalIgnoreCase)) ramScore -= 18;
            if (r.XmpStatus == "off") ramScore -= 12;
            else if (r.XmpStatus == "likely_off") ramScore -= 6;
            if (r.RamType == "DDR5" && r.RamConfigured >= 5600) ramScore += 4;
            else if (r.RamType == "DDR4" && r.RamConfigured >= 3200) ramScore += 2;
            ramScore = Clamp(ramScore, 5, 100);
            hs.Ram = new ComponentScore
            {
                Key = "ram",
                Label = "RAM",
                Score = ramScore,
                Detail = (ram > 0 ? Util.Bytes(ram * 1048576L) : "?") + (r.RamConfigured > 0 ? " · " + r.RamConfigured : ""),
                Hint = r.XmpStatus == "off" ? Loc.T("sc2.h_ram_xmp") : (ramScore < 65 ? Loc.T("sc2.h_ram_low") : Loc.T("sc2.h_ram_ok"))
            };

            // --- Storage ---
            string dt = r.Game != null ? (r.Game.DriveType ?? "unknown") : "unknown";
            int diskScore = 62;
            if (dt.IndexOf("NVMe", StringComparison.OrdinalIgnoreCase) >= 0) diskScore = 98;
            else if (dt.IndexOf("SATA SSD", StringComparison.OrdinalIgnoreCase) >= 0) diskScore = 82;
            else if (dt.IndexOf("USB SSD", StringComparison.OrdinalIgnoreCase) >= 0) diskScore = 64;
            else if (dt.IndexOf("HDD", StringComparison.OrdinalIgnoreCase) >= 0) diskScore = 22;

            const long GB = 1024L * 1024L * 1024L;
            long free = r.Game != null && r.Game.DriveFreeBytes >= 0 ? r.Game.DriveFreeBytes : r.SystemDriveFreeBytes;
            if (free >= 0)
            {
                if (free < 10L * GB) diskScore -= 28;
                else if (free < 20L * GB) diskScore -= 12;
            }
            diskScore = Clamp(diskScore, 5, 100);
            hs.Storage = new ComponentScore
            {
                Key = "disk",
                Label = Loc.T("sc2.disk"),
                Score = diskScore,
                Detail = dt == "unknown" ? "?" : dt,
                Hint = dt.IndexOf("HDD", StringComparison.OrdinalIgnoreCase) >= 0 ? Loc.T("sc2.h_disk_hdd")
                     : (free >= 0 && free < 20L * GB) ? Loc.T("sc2.h_disk_space")
                     : Loc.T("sc2.h_disk_ok")
            };

            hs.All = new List<ComponentScore> { hs.Cpu, hs.Gpu, hs.Vram, hs.Ram, hs.Storage };
            hs.Weakest = hs.All.OrderBy(x => x.Score).First();

            double weighted = hs.Cpu.Score * 0.30 + hs.Gpu.Score * 0.32 + hs.Vram.Score * 0.14 + hs.Ram.Score * 0.14 + hs.Storage.Score * 0.10;
            // Тяжёлое узкое место (например HDD или 8 ГБ ОЗУ) ограничивает итоговый балл
            if (hs.Weakest.Score < 35) weighted = Math.Min(weighted, hs.Weakest.Score + 28);
            hs.Overall = Clamp((int)Math.Round(weighted), 5, 100);

            hs.Rank = hs.Overall >= 88 ? "S"
                    : hs.Overall >= 76 ? "A"
                    : hs.Overall >= 62 ? "B"
                    : hs.Overall >= 46 ? "C"
                    : "D";

            if (hs.Overall >= 86) hs.TargetKey = w >= 3800 ? "sc2.t_4k" : "sc2.t_1440_hi";
            else if (hs.Overall >= 72) hs.TargetKey = "sc2.t_1440";
            else if (hs.Overall >= 56) hs.TargetKey = "sc2.t_1080_hi";
            else if (hs.Overall >= 40) hs.TargetKey = "sc2.t_1080_low";
            else hs.TargetKey = "sc2.t_weak";

            return hs;
        }

        static double MapRange(double v, double inMin, double inMax, double outMin, double outMax)
        {
            if (inMax <= inMin) return outMin;
            double t = (v - inMin) / (inMax - inMin);
            if (t < 0) t = 0;
            if (t > 1) t = 1;
            return outMin + t * (outMax - outMin);
        }

        static int Clamp(int v, int lo, int hi) { return v < lo ? lo : v > hi ? hi : v; }
    }
}

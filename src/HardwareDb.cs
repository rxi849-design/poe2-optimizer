using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Poe2Optimizer
{
    public sealed class GpuArchInfo
    {
        public string Family = "Unknown";
        public string Generation = "";
        public int Year;
        public string PreferredRenderer = "DirectX12";
        public string Upscaler = "FSR";
        public bool SupportsDlss;
        public bool SupportsXess;
        public bool SupportsReflex;
        public bool SupportsHags;
        public bool RecommendHags;
        public bool SupportsReBar;
        public bool RequiresReBar;
        public bool IsLegacy;
        public bool StrongAsyncCompute = true;
    }

    public sealed class CpuArchInfo
    {
        public string Family = "Unknown";
        public string Generation = "";
        public int Year;
        public bool IsHybrid;
        public bool IsX3D;
        public bool IsDualCcdX3D;
        public bool IsLowIpcManyCore;
        public bool IsLegacy;
        public bool NeedsBiosMicrocodeCheck;
        public bool PreferUnparkCores = true;
    }

    public sealed class SystemCheckItem
    {
        public string Category = "";
        public string Title = "";
        public string Current = "";
        public string Recommended = "";
        public Severity Level = Severity.Ok;
        public string ActionNote = "";
    }

    public sealed class HardwareMatch
    {
        public GpuArchInfo Gpu = new GpuArchInfo();
        public CpuArchInfo Cpu = new CpuArchInfo();
        public Profile RecommendedProfile = Profile.Balanced;
        public string StrategyKey = "arch.strat_bal";
        public string StrategyTitle = "";
        public string PreferredRenderer = "DirectX12";
        public string Upscaler = "FSR";
        public Lvl RecommendedTexture = Lvl.Medium;
        public string BalanceKey = "arch.bal_even";
        public string Summary = "";
        public string TextureReason = "";
        public bool RecommendMmcss = true;
        public bool RecommendCoreUnpark;
        public bool RecommendPcieAspmOff;
        public bool RecommendUsbSuspendOff;
        public bool RecommendHags;
        public bool RecommendWin32Prio;
        public bool RecommendNetThrottleOff = true;
        public bool RecommendGameMode = true;
        public bool RecommendHighPerfPlan;
        public bool RecommendBalancedPlanX3D;
        public List<SystemCheckItem> Checks = new List<SystemCheckItem>();
    }

    /// <summary>
    /// База современных и устаревших архитектур CPU/GPU для точного подбора
    /// конфигурации Path of Exile 2 и системных настроек Windows.
    /// </summary>
    public static class HardwareDb
    {
        public static GpuArchInfo ClassifyGpu(GpuInfo g)
        {
            var info = new GpuArchInfo();
            if (g == null) return info;
            string n = Normalize(g.Name);
            long vram = g.VramMB;

            if (g.Vendor == Vendor.Nvidia)
            {
                info.SupportsReflex = true;
                info.SupportsDlss = n.Contains("rtx");
                info.Upscaler = info.SupportsDlss ? "DLSS" : "FSR";

                if (Regex.IsMatch(n, @"\brtx\s*50\d{2}\b"))
                {
                    info.Family = "Blackwell"; info.Generation = "RTX 50"; info.Year = 2025;
                    info.PreferredRenderer = "DirectX12"; info.SupportsHags = true; info.RecommendHags = true;
                    info.SupportsReBar = true;
                }
                else if (Regex.IsMatch(n, @"\brtx\s*40\d{2}\b") || Regex.IsMatch(n, @"\brtx\s*\d{4}\s*ada\b"))
                {
                    info.Family = "Ada Lovelace"; info.Generation = "RTX 40"; info.Year = 2022;
                    info.PreferredRenderer = "DirectX12"; info.SupportsHags = true; info.RecommendHags = true;
                    info.SupportsReBar = true;
                }
                else if (Regex.IsMatch(n, @"\brtx\s*30\d{2}\b") || Regex.IsMatch(n, @"\brtx\s*a[2456]000\b"))
                {
                    info.Family = "Ampere"; info.Generation = "RTX 30"; info.Year = 2020;
                    info.PreferredRenderer = "DirectX12"; info.SupportsHags = true; info.RecommendHags = (vram == 0 || vram >= 7500);
                    info.SupportsReBar = true;
                }
                else if (Regex.IsMatch(n, @"\brtx\s*20\d{2}\b") || Regex.IsMatch(n, @"\bgtx\s*16\d{2}\b") || Regex.IsMatch(n, @"\bmx570\b"))
                {
                    bool isRtx = n.Contains("rtx");
                    info.Family = "Turing"; info.Generation = isRtx ? "RTX 20" : "GTX 16"; info.Year = 2019;
                    info.PreferredRenderer = "DirectX12";
                    info.SupportsHags = true;
                    info.RecommendHags = isRtx && (vram == 0 || vram >= 7500); // на 4–6 ГБ HAGS съедает лишнюю VRAM
                    info.SupportsReBar = false;
                }
                else if (Regex.IsMatch(n, @"\bgtx\s*10\d{2}\b") || Regex.IsMatch(n, @"\bgt\s*1030\b") || Regex.IsMatch(n, @"\bmx(150|230|250|330|350|450|550)\b"))
                {
                    info.Family = "Pascal"; info.Generation = "GTX 10"; info.Year = 2016;
                    info.PreferredRenderer = (vram >= 6000 || g.PerfIndex >= 70) ? "DirectX12" : "Vulkan";
                    info.SupportsHags = true;
                    info.RecommendHags = false;
                    info.StrongAsyncCompute = false;
                    info.IsLegacy = true;
                }
                else if (Regex.IsMatch(n, @"\bgtx\s*9\d{2}\b") || Regex.IsMatch(n, @"\bgtx\s*750\b") || Regex.IsMatch(n, @"\bmx(110|130)\b"))
                {
                    info.Family = "Maxwell"; info.Generation = "GTX 900"; info.Year = 2014;
                    info.PreferredRenderer = "DirectX11";
                    info.SupportsReflex = true;
                    info.StrongAsyncCompute = false;
                    info.IsLegacy = true;
                }
                else
                {
                    info.Family = g.PerfIndex >= 85 ? "GeForce Modern" : "Kepler / Legacy";
                    info.Generation = "NVIDIA";
                    info.Year = g.PerfIndex >= 85 ? 2021 : 2013;
                    info.PreferredRenderer = g.PerfIndex >= 40 ? "DirectX12" : "DirectX11";
                    info.IsLegacy = g.PerfIndex < 45;
                }
                return info;
            }

            if (g.Vendor == Vendor.Amd)
            {
                info.Upscaler = "FSR";
                if (Regex.IsMatch(n, @"\brx\s*90\d{2}\b"))
                {
                    info.Family = "RDNA 4"; info.Generation = "RX 9000"; info.Year = 2025;
                    info.PreferredRenderer = "Vulkan"; info.SupportsReBar = true;
                    info.SupportsHags = true; info.RecommendHags = false;
                }
                else if (Regex.IsMatch(n, @"\brx\s*7\d{3}\b") || Regex.IsMatch(n, @"\b(740m|760m|780m|860m|880m|890m|8060s|8050s)\b"))
                {
                    info.Family = "RDNA 3"; info.Generation = g.IsIntegrated ? "Radeon iGPU" : "RX 7000"; info.Year = 2023;
                    info.PreferredRenderer = "Vulkan"; info.SupportsReBar = !g.IsIntegrated;
                    info.SupportsHags = !g.IsIntegrated; info.RecommendHags = false;
                }
                else if (Regex.IsMatch(n, @"\brx\s*6\d{3}\b") || Regex.IsMatch(n, @"\b(660m|680m)\b"))
                {
                    info.Family = "RDNA 2"; info.Generation = g.IsIntegrated ? "Radeon iGPU" : "RX 6000"; info.Year = 2021;
                    info.PreferredRenderer = "Vulkan"; info.SupportsReBar = !g.IsIntegrated;
                }
                else if (Regex.IsMatch(n, @"\brx\s*5\d{3}\b"))
                {
                    info.Family = "RDNA 1"; info.Generation = "RX 5000"; info.Year = 2019;
                    info.PreferredRenderer = "Vulkan"; info.SupportsReBar = true;
                }
                else if (n.Contains("vega") || n.Contains("radeon vii"))
                {
                    info.Family = "Vega (GCN 5)"; info.Generation = g.IsIntegrated ? "Vega iGPU" : "RX Vega"; info.Year = 2018;
                    info.PreferredRenderer = g.IsIntegrated ? "DirectX11" : "Vulkan";
                    info.IsLegacy = g.IsIntegrated;
                }
                else if (Regex.IsMatch(n, @"\brx\s*[45][6789]0\b") || Regex.IsMatch(n, @"\brx\s*550\b"))
                {
                    info.Family = "Polaris (GCN 4)"; info.Generation = "RX 400/500"; info.Year = 2016;
                    info.PreferredRenderer = "Vulkan"; info.IsLegacy = true;
                }
                else
                {
                    info.Family = g.IsIntegrated ? "Radeon iGPU" : "GCN / Legacy";
                    info.Generation = "AMD";
                    info.Year = g.IsIntegrated ? 2020 : 2014;
                    info.PreferredRenderer = (g.IsIntegrated && g.PerfIndex < 30) || g.PerfIndex < 35 ? "DirectX11" : "Vulkan";
                    info.IsLegacy = g.PerfIndex < 40;
                }
                return info;
            }

            if (g.Vendor == Vendor.Intel)
            {
                info.SupportsXess = !g.IsIntegrated || n.Contains("arc");
                info.Upscaler = info.SupportsXess ? "XeSS" : "FSR";
                if (Regex.IsMatch(n, @"\barc\s*b\d{3}\b") || Regex.IsMatch(n, @"\b(130v|140v)\b"))
                {
                    info.Family = "Battlemage (Xe2)"; info.Generation = g.IsIntegrated ? "Arc iGPU" : "Arc B"; info.Year = 2024;
                    info.PreferredRenderer = "DirectX12"; // на Intel Arc DX12 заметно быстрее Vulkan в PoE 2
                    info.SupportsReBar = !g.IsIntegrated; info.RequiresReBar = !g.IsIntegrated;
                    info.SupportsHags = !g.IsIntegrated; info.RecommendHags = !g.IsIntegrated;
                }
                else if (Regex.IsMatch(n, @"\barc\s*a\d{3}\b") || n.Contains("arc"))
                {
                    info.Family = "Alchemist (Xe-HPG)"; info.Generation = g.IsIntegrated ? "Arc iGPU" : "Arc A"; info.Year = 2022;
                    info.PreferredRenderer = "DirectX12";
                    info.SupportsReBar = !g.IsIntegrated; info.RequiresReBar = !g.IsIntegrated;
                    info.SupportsHags = !g.IsIntegrated; info.RecommendHags = !g.IsIntegrated;
                }
                else
                {
                    info.Family = n.Contains("iris xe") ? "Xe-LP iGPU" : "UHD / HD iGPU";
                    info.Generation = "Intel iGPU"; info.Year = n.Contains("iris xe") ? 2021 : 2018;
                    info.PreferredRenderer = "DirectX11";
                    info.StrongAsyncCompute = false;
                    info.IsLegacy = true;
                }
            }
            return info;
        }

        public static CpuArchInfo ClassifyCpu(SystemReport r)
        {
            var info = new CpuArchInfo();
            if (r == null) return info;
            string n = r.CpuName ?? "";
            info.IsHybrid = r.CpuHybrid;
            info.IsX3D = r.CpuX3D;
            info.IsDualCcdX3D = r.CpuDualCcdX3D;

            Match m;
            if ((m = Regex.Match(n, @"Ultra\s*[3579]\s*(\d)(\d{2})([A-Z]*)", RegexOptions.IgnoreCase)).Success)
            {
                int series = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                string suf = m.Groups[3].Value.ToUpperInvariant();
                bool lunar = series >= 2 && suf.Contains("V");
                info.Family = lunar ? "Lunar Lake" : series >= 2 ? "Arrow Lake" : "Meteor Lake";
                info.Generation = "Core Ultra " + series + "00";
                info.Year = series >= 2 ? 2024 : 2023;
                info.IsHybrid = true;
            }
            else if ((m = Regex.Match(n, @"i[3579]-(\d{4,5})([A-Z]*)", RegexOptions.IgnoreCase)).Success)
            {
                string d = m.Groups[1].Value;
                int gen = (d.Length == 5 || (d.Length == 4 && d[0] == '1'))
                    ? int.Parse(d.Substring(0, 2), CultureInfo.InvariantCulture)
                    : int.Parse(d.Substring(0, 1), CultureInfo.InvariantCulture);
                info.Generation = "Intel " + gen + "th Gen";
                if (gen >= 14) { info.Family = "Raptor Lake Refresh"; info.Year = 2023; info.NeedsBiosMicrocodeCheck = !r.CpuMobile; }
                else if (gen == 13) { info.Family = "Raptor Lake"; info.Year = 2022; info.NeedsBiosMicrocodeCheck = !r.CpuMobile; }
                else if (gen == 12) { info.Family = "Alder Lake"; info.Year = 2021; }
                else if (gen == 11) { info.Family = "Rocket Lake"; info.Year = 2021; }
                else if (gen == 10) { info.Family = "Comet Lake"; info.Year = 2020; }
                else if (gen >= 8) { info.Family = "Coffee Lake"; info.Year = 2018; }
                else if (gen == 7) { info.Family = "Kaby Lake"; info.Year = 2017; info.IsLegacy = true; }
                else if (gen == 6) { info.Family = "Skylake"; info.Year = 2015; info.IsLegacy = true; }
                else { info.Family = "Haswell / Legacy"; info.Year = 2013; info.IsLegacy = true; }
                if (gen >= 12 && r.CpuThreads > 0 && r.CpuCores > 0 && r.CpuThreads < r.CpuCores * 2) info.IsHybrid = true;
            }
            else if (Regex.IsMatch(n, @"Xeon\s+E[357]-?26\d{2}|Xeon\s+E5", RegexOptions.IgnoreCase))
            {
                info.Family = "Xeon E5 (Haswell/Broadwell)";
                info.Generation = "Server Legacy";
                info.Year = 2014;
                info.IsLowIpcManyCore = r.CpuThreads >= 12;
                info.IsLegacy = true;
            }
            else if (Regex.IsMatch(n, @"Ryzen\s+AI", RegexOptions.IgnoreCase))
            {
                info.Family = "Zen 5 Mobile"; info.Generation = "Ryzen AI"; info.Year = 2024;
            }
            else if ((m = Regex.Match(n, @"Ryzen\s+(?:Threadripper\s+)?(?:PRO\s+)?[3579]?\s*(?:PRO\s+)?(\d)(\d{3})\s*(X3D|XT|X|GE|G|U|HX|HS|H|F)?", RegexOptions.IgnoreCase)).Success)
            {
                int series = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                string model = m.Groups[1].Value + m.Groups[2].Value;
                string suf = m.Groups[3].Value.ToUpperInvariant();
                bool x3d = suf == "X3D" || r.CpuX3D;
                info.IsX3D = x3d;
                info.IsDualCcdX3D = r.CpuDualCcdX3D || (x3d && (model == "7900" || model == "7950" || model == "9900" || model == "9950"));
                info.Generation = "Ryzen " + series + "000" + (x3d ? " X3D" : "");
                if (series >= 9) { info.Family = x3d ? "Zen 5 X3D" : "Zen 5"; info.Year = 2024; }
                else if (series >= 7) { info.Family = x3d ? "Zen 4 X3D" : "Zen 4"; info.Year = 2022; }
                else if (series >= 5) { info.Family = x3d ? "Zen 3 X3D" : "Zen 3"; info.Year = 2020; }
                else if (series >= 3) { info.Family = "Zen 2"; info.Year = 2019; }
                else if (series == 2) { info.Family = "Zen+"; info.Year = 2018; info.IsLegacy = true; }
                else { info.Family = "Zen 1"; info.Year = 2017; info.IsLegacy = true; }
            }
            else if (Regex.IsMatch(n, @"AMD\s+FX|Phenom|Athlon|Celeron|Pentium|N95|N100|N200", RegexOptions.IgnoreCase))
            {
                info.Family = n.IndexOf("FX", StringComparison.OrdinalIgnoreCase) >= 0 ? "Bulldozer / FX" : "Entry / Legacy";
                info.Generation = "Legacy";
                info.Year = 2013;
                info.IsLegacy = true;
            }
            else
            {
                info.Family = r.CpuVendor == Vendor.Amd ? "AMD x64" : r.CpuVendor == Vendor.Intel ? "Intel x64" : "x64 CPU";
                info.Generation = r.CpuCores + "C/" + r.CpuThreads + "T";
                info.Year = r.CpuTier >= 4 ? 2022 : 2018;
            }

            // На двухчиплетных X3D (7900X3D/7950X3D/9900X3D/9950X3D) Windows ДОЛЖЕН парковать второй CCD без 3D V-Cache!
            info.PreferUnparkCores = !r.IsLaptop && !info.IsDualCcdX3D;
            return info;
        }

        /// <summary>
        /// Возвращает оптимальное качество текстур с учётом реальной VRAM, мощности GPU и выбранного профиля.
        /// Сильные карты с большим запасом VRAM не сбрасываются в мыльный Low без реальной необходимости.
        /// </summary>
        public static Lvl PickTextureLevel(SystemReport r, GpuArchInfo gpuArch, Profile profile, out string reasonKey)
        {
            var g = r != null ? r.MainGpu : null;
            long vram = g != null ? g.VramMB : 0;
            int tier = g != null ? g.Tier : 2;
            int w = r != null ? r.Display.Width : 1920;
            bool isIgpu = g != null && g.IsIntegrated;
            bool vramBn = r != null && r.LastBottleneck == Bottleneck.Vram;
            Lvl tex;

            if (isIgpu || (vram > 0 && vram < 4200))
            {
                tex = Lvl.Low;
                reasonKey = "arch.tex_low_vram";
            }
            else if (profile == Profile.WeakPc)
            {
                tex = (vram >= 11500 && tier >= 3) ? Lvl.Medium : Lvl.Low;
                reasonKey = tex == Lvl.Medium ? "arch.tex_keep_vram" : "arch.tex_low_weak";
            }
            else if (profile == Profile.UltraPerf)
            {
                // На мощных картах 11+ ГБ снижение Medium -> Low почти не даёт FPS, но сильно портит чёткость
                if (vram >= 11500 && tier >= 4) { tex = Lvl.Medium; reasonKey = "arch.tex_ultra_strong"; }
                else { tex = Lvl.Low; reasonKey = "arch.tex_low_ultra"; }
            }
            else if (vram > 0 && vram < 6800)
            {
                // Карты 6 ГБ (GTX 1660 Super, RTX 2060, RTX 3060 Laptop и др.)
                if (profile == Profile.MaxFps || profile == Profile.Endgame || profile == Profile.LaptopCool)
                { tex = Lvl.Low; reasonKey = "arch.tex_low_6gb"; }
                else
                { tex = Lvl.Medium; reasonKey = "arch.tex_med_6gb"; }
            }
            else if (vram > 0 && vram < 10500)
            {
                // Карты 8 ГБ (RTX 3060 Ti/3070/4060/5060, RX 6600/7600)
                if ((profile == Profile.Balanced || profile == Profile.Quality) && w <= 2560 && !vramBn)
                { tex = Lvl.High; reasonKey = "arch.tex_high_8gb"; }
                else
                { tex = Lvl.Medium; reasonKey = "arch.tex_med_8gb"; }
            }
            else if (vram >= 15000)
            {
                // Карты 16+ ГБ (RTX 4070 Ti Super/4080/4090/5070 Ti/5080/5090, RX 6800/7800 XT/7900/9070 XT)
                tex = Lvl.High;
                reasonKey = "arch.tex_high_16gb";
            }
            else
            {
                // Карты 10–12 ГБ (RTX 3060 12GB, 3080, 4070/Ti, 5070, RX 6700/7700 XT, Arc B580, GTX 1080 Ti)
                if (profile == Profile.Endgame || (w >= 3800 && tier <= 3))
                { tex = Lvl.Medium; reasonKey = "arch.tex_med_12gb"; }
                else
                { tex = Lvl.High; reasonKey = "arch.tex_high_12gb"; }
            }

            if (vramBn && tex > Lvl.Low)
            {
                tex = tex - 1;
                reasonKey = "arch.tex_drop_bn";
            }
            return tex;
        }

        public static HardwareMatch Match(SystemReport r)
        {
            var m = new HardwareMatch();
            if (r == null) return m;
            var g = r.MainGpu ?? new GpuInfo { Name = "GPU", PerfIndex = 80, Tier = 3 };
            m.Gpu = ClassifyGpu(g);
            m.Cpu = ClassifyCpu(r);
            m.PreferredRenderer = m.Gpu.PreferredRenderer;
            m.Upscaler = m.Gpu.Upscaler;

            long vram = g.VramMB;
            int effGpu = g.Tier;
            if (r.Display.Width >= 3800) effGpu = Math.Max(1, effGpu - 1);
            else if (r.Display.Width >= 3400 && effGpu < 5) effGpu = Math.Max(1, effGpu - 1);

            int cpuTier = r.CpuTier;
            if (m.Cpu.IsLowIpcManyCore && cpuTier > 2) cpuTier = 2;

            // Выбор баланса CPU / GPU
            if (effGpu >= cpuTier + 2 || (m.Cpu.IsLegacy && effGpu >= 3)) m.BalanceKey = "arch.bal_cpu";
            else if (cpuTier >= effGpu + 2 || (vram > 0 && vram < 6800 && cpuTier >= 3)) m.BalanceKey = "arch.bal_gpu";
            else m.BalanceKey = "arch.bal_even";

            // Подбор оптимального профиля по архитектуре (не душит сильные карты в Low!)
            if (r.IsLaptop || g.IsLaptopGpu)
            {
                m.RecommendedProfile = Profile.LaptopCool;
                m.StrategyKey = "arch.strat_laptop";
            }
            else if (g.IsIntegrated || g.Tier <= 1 || m.Gpu.IsLegacy && g.PerfIndex < 48 || (vram > 0 && vram < 4200))
            {
                m.RecommendedProfile = Profile.WeakPc;
                m.StrategyKey = "arch.strat_weak";
            }
            else if (vram > 0 && vram < 6800)
            {
                m.RecommendedProfile = cpuTier <= 2 ? Profile.UltraPerf : Profile.Endgame;
                m.StrategyKey = "arch.strat_vram6";
            }
            else if (vram >= 6800 && vram <= 8500)
            {
                m.RecommendedProfile = cpuTier <= 2 ? Profile.Endgame : Profile.Vram8Gb;
                m.StrategyKey = "arch.strat_vram8";
            }
            else if (m.BalanceKey == "arch.bal_cpu" && g.Tier >= 3)
            {
                // Сильная видеокарта + более скромный процессор: держим чёткие текстуры, разгружаем CPU
                m.RecommendedProfile = Profile.MaxFps;
                m.StrategyKey = "arch.strat_smart_fps";
            }
            else if (effGpu >= 4 && vram >= 11500 && cpuTier >= 4)
            {
                m.RecommendedProfile = (effGpu >= 5 && vram >= 15000 && r.Display.Refresh <= 120) ? Profile.Quality : Profile.Balanced;
                m.StrategyKey = "arch.strat_bal";
            }
            else if (g.Tier >= 3 && vram >= 10500)
            {
                m.RecommendedProfile = Profile.Balanced;
                m.StrategyKey = "arch.strat_bal";
            }
            else
            {
                m.RecommendedProfile = Profile.MaxFps;
                m.StrategyKey = "arch.strat_smart_fps";
            }

            string texReasonKey;
            m.RecommendedTexture = PickTextureLevel(r, m.Gpu, m.RecommendedProfile, out texReasonKey);
            m.StrategyTitle = Loc.T(m.StrategyKey);
            m.TextureReason = Loc.T(texReasonKey);
            m.Summary = Loc.F("arch.summary",
                m.Cpu.Family, m.Gpu.Family,
                m.PreferredRenderer,
                LevelWord(m.RecommendedTexture),
                Loc.T(m.BalanceKey));

            // Рекомендации по системным (OS / hardware) твикам
            m.RecommendBalancedPlanX3D = m.Cpu.IsDualCcdX3D;
            m.RecommendHighPerfPlan = !r.IsLaptop && !m.Cpu.IsDualCcdX3D;
            m.RecommendCoreUnpark = m.Cpu.PreferUnparkCores;
            m.RecommendPcieAspmOff = !r.IsLaptop;
            m.RecommendUsbSuspendOff = !r.IsLaptop;
            m.RecommendHags = m.Gpu.RecommendHags && r.OsBuild >= 19041;
            m.RecommendMmcss = !r.IsLaptop || r.LastBottleneck == Bottleneck.Cpu || cpuTier <= 3;
            m.RecommendWin32Prio = m.BalanceKey == "arch.bal_cpu" || r.LastBottleneck == Bottleneck.Cpu || m.RecommendedProfile == Profile.UltraPerf;
            m.RecommendNetThrottleOff = true;
            m.RecommendGameMode = true;

            m.Checks = BuildChecks(r, m);
            return m;
        }

        static string LevelWord(Lvl lvl)
        {
            switch (lvl)
            {
                case Lvl.Off: return Loc.T("lvl.off");
                case Lvl.Low: return Loc.T("lvl.low");
                case Lvl.Medium: return Loc.T("lvl.med");
                default: return Loc.T("lvl.high");
            }
        }

        static List<SystemCheckItem> BuildChecks(SystemReport r, HardwareMatch m)
        {
            var list = new List<SystemCheckItem>();
            var g = r.MainGpu;

            // 1. GPU Driver
            if (g != null)
            {
                string ver = string.IsNullOrEmpty(g.DriverVersion) ? "?" : g.DriverVersion;
                if (g.DriverDate.HasValue)
                {
                    int days = (int)Math.Max(0, (DateTime.Now - g.DriverDate.Value).TotalDays);
                    string cur = ver + " (" + g.DriverDate.Value.ToString("dd.MM.yyyy") + ")";
                    list.Add(new SystemCheckItem
                    {
                        Category = "GPU",
                        Title = Loc.T("chk.drv"),
                        Current = cur,
                        Recommended = days > 180 ? Loc.T("chk.update") : days > 90 ? Loc.T("chk.check_new") : Loc.T("chk.ok"),
                        Level = days > 180 ? Severity.Warning : days > 90 ? Severity.Info : Severity.Ok,
                        ActionNote = days > 90 ? Loc.F("chk.drv_old", days) : Loc.T("chk.drv_ok")
                    });
                }
                else
                {
                    list.Add(new SystemCheckItem
                    {
                        Category = "GPU",
                        Title = Loc.T("chk.drv"),
                        Current = ver,
                        Recommended = Loc.T("chk.verify"),
                        Level = Severity.Info,
                        ActionNote = Loc.T("chk.drv_unk")
                    });
                }
            }

            // 2. Shader Cache Size (NVIDIA / AMD)
            if (g != null && g.Vendor == Vendor.Nvidia && !g.IsIntegrated)
            {
                var lim = r.Drivers != null ? r.Drivers.NvidiaCacheLimit : null;
                string cur = Loc.T("chk.default_unk");
                Severity lvl = Severity.Info;
                string note = Loc.T("chk.nv_cache_tip");
                if (lim != null)
                {
                    if (lim.Disabled) { cur = Loc.T("lvl.off"); lvl = Severity.Critical; note = Loc.T("chk.nv_cache_off"); }
                    else if (lim.Unlimited) { cur = Loc.T("drv.lim_unlim"); lvl = Severity.Ok; note = Loc.T("chk.nv_cache_ok"); }
                    else if (lim.Known && lim.LimitMB > 0)
                    {
                        cur = Util.Bytes(lim.LimitMB * 1048576L);
                        lvl = lim.LimitMB < 10240 ? Severity.Warning : Severity.Ok;
                        note = lim.LimitMB < 10240 ? Loc.T("chk.nv_cache_tip") : Loc.T("chk.nv_cache_ok");
                    }
                }
                list.Add(new SystemCheckItem
                {
                    Category = "GPU",
                    Title = Loc.T("chk.nv_cache"),
                    Current = cur,
                    Recommended = "100 GB / Unlimited",
                    Level = lvl,
                    ActionNote = note
                });
            }
            else if (g != null && g.Vendor == Vendor.Amd && !g.IsIntegrated)
            {
                list.Add(new SystemCheckItem
                {
                    Category = "GPU",
                    Title = Loc.T("chk.amd_cache"),
                    Current = "AMD Adrenalin",
                    Recommended = Loc.T("chk.amd_cache_rec"),
                    Level = Severity.Info,
                    ActionNote = Loc.T("chk.amd_cache_tip")
                });
            }

            // 3. Resizable BAR / AMD SAM
            if (m.Gpu.SupportsReBar)
            {
                bool largeBar = DetectLargePciBar();
                list.Add(new SystemCheckItem
                {
                    Category = "BIOS",
                    Title = g != null && g.Vendor == Vendor.Amd ? "Smart Access Memory (ReBAR)" : "Resizable BAR (ReBAR)",
                    Current = largeBar ? Loc.T("chk.active") : Loc.T("chk.check_bios"),
                    Recommended = Loc.T("lvl.on"),
                    Level = largeBar ? Severity.Ok : (m.Gpu.RequiresReBar ? Severity.Critical : Severity.Info),
                    ActionNote = largeBar ? Loc.T("chk.rebar_ok") : (m.Gpu.RequiresReBar ? Loc.T("chk.rebar_arc") : Loc.T("chk.rebar_tip"))
                });
            }

            // 4. RAM / XMP / EXPO / Dual-Channel
            if (r.Ram.Count > 0)
            {
                string speedCur = r.RamConfigured > 0 ? r.RamType + " " + r.RamConfigured + " MHz" : r.RamType;
                if (r.XmpStatus == "off" || r.XmpStatus == "likely_off")
                {
                    list.Add(new SystemCheckItem
                    {
                        Category = "BIOS",
                        Title = r.RamType == "DDR5" ? "XMP / EXPO" : "XMP",
                        Current = speedCur,
                        Recommended = r.RamRated > r.RamConfigured ? r.RamRated + " MHz" : Loc.T("lvl.on"),
                        Level = r.XmpStatus == "off" ? Severity.Critical : Severity.Warning,
                        ActionNote = Loc.T("chk.xmp_tip")
                    });
                }
                else if (r.XmpStatus == "on")
                {
                    list.Add(new SystemCheckItem
                    {
                        Category = "BIOS",
                        Title = r.RamType == "DDR5" ? "XMP / EXPO" : "XMP",
                        Current = speedCur,
                        Recommended = Loc.T("chk.ok"),
                        Level = Severity.Ok,
                        ActionNote = Loc.T("chk.xmp_ok")
                    });
                }

                if (r.Ram.Count == 1 && !r.RamType.StartsWith("LP"))
                {
                    list.Add(new SystemCheckItem
                    {
                        Category = "RAM",
                        Title = Loc.T("chk.dualch"),
                        Current = "1× " + Util.Bytes(r.Ram[0].CapacityMB * 1048576L),
                        Recommended = Loc.T("chk.dualch_rec"),
                        Level = Severity.Critical,
                        ActionNote = Loc.T("chk.dualch_tip")
                    });
                }
            }

            // 5. Monitor Refresh Rate
            if (r.Display.MaxRefreshAtRes > r.Display.Refresh + 5)
            {
                list.Add(new SystemCheckItem
                {
                    Category = "Display",
                    Title = Loc.T("chk.hz"),
                    Current = r.Display.Refresh + " Hz",
                    Recommended = r.Display.MaxRefreshAtRes + " Hz",
                    Level = Severity.Critical,
                    ActionNote = Loc.F("chk.hz_tip", r.Display.MaxRefreshAtRes)
                });
            }

            // 6. Intel 13/14th Gen BIOS microcode
            if (m.Cpu.NeedsBiosMicrocodeCheck)
            {
                list.Add(new SystemCheckItem
                {
                    Category = "BIOS",
                    Title = Loc.T("chk.i13_bios"),
                    Current = m.Cpu.Family,
                    Recommended = "0x12B+",
                    Level = Severity.Warning,
                    ActionNote = Loc.T("chk.i13_tip")
                });
            }

            // 7. Dual-CCD X3D chipset driver
            if (m.Cpu.IsDualCcdX3D)
            {
                list.Add(new SystemCheckItem
                {
                    Category = "CPU",
                    Title = "AMD 3D V-Cache Optimizer",
                    Current = m.Cpu.Family,
                    Recommended = "Balanced + Game Mode",
                    Level = PowerUtil.IsHighPerf(r.PowerSchemeGuid, r.PowerSchemeName) ? Severity.Warning : Severity.Ok,
                    ActionNote = Loc.T("chk.x3d_tip")
                });
            }

            // 8. OneDrive lock on Documents\My Games
            if (r.Game.DocumentsOnOneDrive)
            {
                list.Add(new SystemCheckItem
                {
                    Category = "Disk",
                    Title = "OneDrive (My Games)",
                    Current = Loc.T("chk.synced"),
                    Recommended = Loc.T("chk.local_folder"),
                    Level = Severity.Warning,
                    ActionNote = Loc.T("chk.onedrive_tip")
                });
            }

            // 9. Game drive HDD vs SSD
            if (r.Game.InstallDir != null && r.Game.DriveType.Contains("HDD"))
            {
                list.Add(new SystemCheckItem
                {
                    Category = "Disk",
                    Title = Loc.T("chk.disk"),
                    Current = "HDD (" + r.Game.DriveLetter + ":)",
                    Recommended = "SSD / NVMe",
                    Level = Severity.Critical,
                    ActionNote = Loc.T("chk.hdd_tip")
                });
            }

            return list;
        }

        static bool DetectLargePciBar()
        {
            try
            {
                // Консервативная проверка: ищем выделенный диапазон памяти >= 1 ГБ (признак активного Above 4G / ReBAR)
                foreach (var o in Util.Wmi("root\\CIMV2", "SELECT StartingAddress, EndingAddress FROM Win32_DeviceMemoryAddress"))
                {
                    ulong st = ToUInt64(Util.Obj(o, "StartingAddress"));
                    ulong en = ToUInt64(Util.Obj(o, "EndingAddress"));
                    if (en > st && (en - st) >= 1073741824UL) return true;
                }
            }
            catch { }
            return false;
        }

        static ulong ToUInt64(object v)
        {
            if (v == null) return 0;
            try { return Convert.ToUInt64(v, CultureInfo.InvariantCulture); } catch { return 0; }
        }

        static string Normalize(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            n = n.Replace("geforce", "").Replace("nvidia", "").Replace("amd", "").Replace("radeon rx", "rx");
            n = Regex.Replace(n, @"\s+", " ").Trim();
            n = n.Replace("rtx5", "rtx 5").Replace("rtx4", "rtx 4").Replace("rtx3", "rtx 3").Replace("rtx2", "rtx 2");
            n = n.Replace("gtx1", "gtx 1").Replace("gtx9", "gtx 9");
            return n;
        }
    }
}

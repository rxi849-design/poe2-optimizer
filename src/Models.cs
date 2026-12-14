using System;
using System.Collections.Generic;

namespace Poe2Optimizer
{
    public enum Severity { Ok, Info, Warning, Critical }
    public enum Vendor { Unknown, Nvidia, Amd, Intel }
    public enum Bottleneck { Unknown, Gpu, Cpu, Vram, Ram, Thermal, Balanced }
    public enum Profile { MaxFps, Balanced, Endgame, WeakPc, Vram8Gb, LaptopCool, Quality, UltraPerf }
    public enum Lvl { Off, Low, Medium, High }

    public class Finding
    {
        public Severity Level;
        public string Category;
        public string Text;
        public Finding(Severity level, string category, string text) { Level = level; Category = category; Text = text; }
    }

    public class GpuInfo
    {
        public string Name = "";
        public Vendor Vendor;
        public long VramMB;
        public string DriverVersion = "";
        public DateTime? DriverDate;
        public bool IsIntegrated;
        public bool IsLaptopGpu;
        public int PerfIndex;
        public int Tier = 1;
    }

    public class RamStick
    {
        public long CapacityMB;
        public int RatedSpeed;
        public int ConfiguredSpeed;
        public int SmbiosType;
        public string Manufacturer = "";
        public string PartNumber = "";
        public string Locator = "";
    }

    public class DisplayInfo
    {
        public int Width, Height, Refresh, MaxRefreshAtRes;
        public string DeviceName = "";
    }

    public class GameInfo
    {
        public string InstallDir;
        public string Source = "";
        public List<string> Exes = new List<string>();
        public string ConfigPath;
        public bool ConfigExists;
        public List<string> ShaderCacheDirs = new List<string>();
        public List<KeyValuePair<string, long>> ShaderCacheBreakdown = new List<KeyValuePair<string, long>>();
        public long ShaderCacheBytes;
        public List<CacheEntry> GpuCacheEntries = new List<CacheEntry>();
        public long GpuCacheBytes;
        public string NvidiaCacheDir;
        public long NvidiaCacheBytes;
        public bool IsRunning;
        public string DriveLetter;
        public string DriveType = "unknown";
        public long DriveFreeBytes = -1;
        public bool DocumentsOnOneDrive;
    }

    public class MonitorSnapshot
    {
        public DateTime TakenAt = DateTime.Now;
        public int Samples;
        public double GpuAvg = -1;
        public double GpuP90 = -1;
        public double CpuAvg = -1;
        public double CpuMaxCoreAvg = -1;
        public double VramMaxMB = -1;
        public double RamMinMB = -1;
        public double GpuTempMax = -1;
        public Bottleneck Bottleneck = Bottleneck.Unknown;
    }

    public class SystemReport
    {
        public DateTime ScanTime = DateTime.Now;
        public bool IsAdmin;
        public string OsName = "";
        public int OsBuild;
        public bool IsWin11;

        public string CpuName = "";
        public int CpuCores, CpuThreads, CpuBaseMHz;
        public Vendor CpuVendor;
        public int CpuIndex;
        public int CpuTier = 1;
        public bool CpuX3D, CpuDualCcdX3D, CpuHybrid, CpuMobile, CpuLowPower;

        public List<GpuInfo> Gpus = new List<GpuInfo>();
        public GpuInfo MainGpu;
        public bool HybridGraphics;

        public List<RamStick> Ram = new List<RamStick>();
        public long RamTotalMB;
        public long RamAvailMB = -1;
        public string RamType = "?";
        public int RamConfigured;
        public int RamRated;
        public string XmpStatus = "unknown"; // on, off, likely_off, n/a, unknown

        public DisplayInfo Display = new DisplayInfo();

        public bool IsLaptop;
        public bool OnBattery;
        public string PowerSchemeGuid = "";
        public string PowerSchemeName = "";

        public int Hags = -1;
        public bool GameModeOn = true;
        public bool GameDvrBackgroundOn;
        public bool VbsRunning;
        public bool HvciOn;
        public bool PagefileEnabled = true;
        public bool PagefileAuto;
        public long PagefileAllocatedMB = -1;
        public long PagefileMaxMB = -1;
        public string SystemDriveLetter = "";
        public long SystemDriveFreeBytes = -1;

        public List<string> BackgroundApps = new List<string>();
        public List<string> ActiveOverlays = new List<string>();
        public List<string> HeavyRamApps = new List<string>();
        public int ActiveBrowsersCount;
        public bool SqlExpressRunning;
        public string SqlServiceInfo = "";
        public long SqlRamBytes;
        public string NvidiaSmiPath;

        public GameInfo Game = new GameInfo();
        public List<Finding> Findings = new List<Finding>();

        // результаты тестов
        public bool ThrottleTested;
        public bool CpuThrottleDetected;
        public string ThrottleSummary = "";
        public bool MonitorDone;
        public Bottleneck LastBottleneck = Bottleneck.Unknown;
        public string MonitorSummary = "";
        public MonitorSnapshot LastSnapshot;

        // оценка железа, драйверы, обслуживание
        public HardwareScore Score;
        public DriverReport Drivers;
        public MaintenanceInfo Maintenance;
        public HardwareMatch ArchMatch;

        public void Add(Severity s, string cat, string text) { Findings.Add(new Finding(s, cat, text)); }
    }

    public class CacheEntry
    {
        public string Label = "";
        public string Path = "";
        public long Bytes;
        public bool IsGameCache;
    }

    public class ComponentScore
    {
        public string Key = "";
        public string Label = "";
        public int Score;          // 0..100
        public string Detail = "";
        public string Hint = "";
    }

    public class HardwareScore
    {
        public int Overall;        // 0..100
        public string Rank = "C";  // S, A, B, C, D
        public string TargetKey = "";
        public ComponentScore Cpu = new ComponentScore();
        public ComponentScore Gpu = new ComponentScore();
        public ComponentScore Vram = new ComponentScore();
        public ComponentScore Ram = new ComponentScore();
        public ComponentScore Storage = new ComponentScore();
        public ComponentScore Weakest;
        public List<ComponentScore> All = new List<ComponentScore>();
    }

    public class DriverItem
    {
        public string Category = "";
        public string Name = "";
        public string Version = "";
        public DateTime? Date;
        public int AgeDays = -1;
        public Severity Status = Severity.Info;
        public string StatusText = "";
        public string DownloadUrl = "";
        public string Note = "";
    }

    public class ShaderCacheLimitInfo
    {
        public bool Applicable;
        public bool Known;
        public bool Disabled;
        public bool Unlimited;
        public int LimitMB = -1;
        public string Source = "";
    }

    public class DriverReport
    {
        public List<DriverItem> Items = new List<DriverItem>();
        public ShaderCacheLimitInfo NvidiaCacheLimit = new ShaderCacheLimitInfo();
        public int Warnings;
        public int Criticals;
    }

    public class MaintenanceInfo
    {
        public List<string> LogFiles = new List<string>();
        public long LogBytes;
        public List<string> DumpFiles = new List<string>();
        public long DumpBytes;
        public long TotalBytes { get { return LogBytes + DumpBytes; } }
    }

    public class PlanOptions
    {
        public Profile Profile = Profile.MaxFps;
        public bool AntiThrottle;
        public bool MuteSfxCpu;
        public bool CleanScreen;
    }

    public class PlannedChange
    {
        public string Title = "";
        public string Section = "";
        public string Key = "";
        public string OldValue = "";
        public string NewValue = "";
        public string Impact = "";
        public string Reason = "";
        public bool Enabled = true;
        public bool IsUpgrade;
    }

    public class Recommendation
    {
        public string Title = "";
        public string Value = "";
        public string Impact = "";
        public string Reason = "";
        public string Key;        // найденный ключ ini (null — не найден)
        public bool AlreadyOk;
        public bool WillChange;
        public string Note = "";
    }

    public class Plan
    {
        public List<PlannedChange> Changes = new List<PlannedChange>();
        public List<Recommendation> Sheet = new List<Recommendation>();
        public List<string> Notes = new List<string>();
        public int FpsCap;
        public string Renderer = "";
    }
}

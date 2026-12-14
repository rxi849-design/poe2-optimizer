using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Poe2Optimizer
{
    public class Sample
    {
        public double Time;
        public double CpuTotal = -1, CpuMaxCore = -1, CpuPerf = -1, EffMHz = -1;
        public double GpuUtil = -1, VramMB = -1, RamAvailMB = -1, GameCpu = -1;
        public double GpuTemp = -1, GpuClock = -1, GpuPower = -1, GpuPowerLimit = -1;
        public bool GpuThermalThrottle, GpuPowerThrottle;
        public double PassiveLimit = -1, ZoneTempC = -1;
        public bool GameRunning;

        public string Line()
        {
            var sb = new StringBuilder();
            string mhz = Loc.T("mon.mhz");
            string mb = Loc.T("mon.mb");
            sb.AppendFormat(CultureInfo.InvariantCulture, Loc.T("mon.line_cpu"), Time, Math.Max(0, CpuTotal), Math.Max(0, CpuMaxCore));
            if (EffMHz > 0) sb.AppendFormat(CultureInfo.InvariantCulture, "  {0:0} {1}", EffMHz, mhz);
            if (GpuUtil >= 0) sb.AppendFormat(CultureInfo.InvariantCulture, "  |  GPU {0,3:0}%", GpuUtil);
            if (GpuTemp > 0) sb.AppendFormat(CultureInfo.InvariantCulture, " {0:0}°C", GpuTemp);
            if (GpuClock > 0) sb.AppendFormat(CultureInfo.InvariantCulture, " {0:0} {1}", GpuClock, mhz);
            if (GpuThermalThrottle) sb.Append(Loc.T("mon.throt"));
            else if (GpuPowerThrottle) sb.Append(Loc.T("mon.pwrlm"));
            if (VramMB >= 0) sb.AppendFormat(CultureInfo.InvariantCulture, "  |  VRAM {0:0} {1}", VramMB, mb);
            if (RamAvailMB >= 0) sb.AppendFormat(CultureInfo.InvariantCulture, Loc.T("mon.freeram"), RamAvailMB);
            if (PassiveLimit >= 0 && PassiveLimit < 100) sb.AppendFormat(CultureInfo.InvariantCulture, Loc.T("mon.acpi"), PassiveLimit);
            if (!GameRunning) sb.Append(Loc.T("mon.nogame"));
            return sb.ToString();
        }
    }

    public static class Sensors
    {
        public static Sample Read(SystemReport r, double t, bool withGame)
        {
            var s = new Sample { Time = t };
            try
            {
                double max = 0;
                foreach (var o in Util.Wmi("root\\CIMV2", "SELECT Name, PercentProcessorTime FROM Win32_PerfFormattedData_PerfOS_Processor"))
                {
                    string n = Util.S(o, "Name");
                    double v = Util.L(o, "PercentProcessorTime");
                    if (n == "_Total") s.CpuTotal = v; else if (v > max) max = v;
                }
                s.CpuMaxCore = max;
            }
            catch { }
            foreach (var o in Util.Wmi("root\\CIMV2", "SELECT PercentProcessorPerformance, ProcessorFrequency FROM Win32_PerfFormattedData_Counters_ProcessorInformation WHERE Name='_Total'"))
            {
                s.CpuPerf = Util.L(o, "PercentProcessorPerformance");
                double f = Util.L(o, "ProcessorFrequency");
                if (f <= 0) f = r.CpuBaseMHz;
                if (s.CpuPerf > 0 && f > 0) s.EffMHz = f * s.CpuPerf / 100.0;
            }
            foreach (var o in Util.Wmi("root\\CIMV2", "SELECT Name, PercentPassiveLimit, HighPrecisionTemperature, Temperature FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation"))
            {
                double pl = Util.L(o, "PercentPassiveLimit");
                if (pl > 0 && (s.PassiveLimit < 0 || pl < s.PassiveLimit)) s.PassiveLimit = pl;
                double k = Util.L(o, "HighPrecisionTemperature") / 10.0;
                if (k <= 0) k = Util.L(o, "Temperature");
                if (k > 200) { double c = k - 273.15; if (c > s.ZoneTempC) s.ZoneTempC = c; }
            }
            foreach (var o in Util.Wmi("root\\CIMV2", "SELECT AvailableMBytes FROM Win32_PerfFormattedData_PerfOS_Memory"))
                s.RamAvailMB = Util.L(o, "AvailableMBytes");

            if (withGame)
            {
                var perLuid = new Dictionary<string, double>();
                foreach (var o in Util.Wmi("root\\CIMV2", "SELECT Name, UtilizationPercentage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine"))
                {
                    string n = Util.S(o, "Name");
                    if (!n.EndsWith("engtype_3D", StringComparison.OrdinalIgnoreCase)) continue;
                    var m = Regex.Match(n, "luid_(0x[0-9a-fA-F]+_0x[0-9a-fA-F]+)");
                    string luid = m.Success ? m.Groups[1].Value : "x";
                    double v = Util.L(o, "UtilizationPercentage");
                    double cur; perLuid.TryGetValue(luid, out cur); perLuid[luid] = cur + v;
                }
                if (perLuid.Count > 0) s.GpuUtil = Math.Min(100, perLuid.Values.Max());
                double vram = -1;
                foreach (var o in Util.Wmi("root\\CIMV2", "SELECT Name, DedicatedUsage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUAdapterMemory"))
                {
                    double v = Util.L(o, "DedicatedUsage") / 1048576.0;
                    if (v > vram) vram = v;
                }
                s.VramMB = vram;
                s.GameRunning = GameLocator.IsGameRunning();
                if (s.GameRunning)
                {
                    double sum = 0; bool any = false;
                    foreach (var o in Util.Wmi("root\\CIMV2", "SELECT Name, PercentProcessorTime FROM Win32_PerfFormattedData_PerfProc_Process WHERE Name LIKE 'PathOfExile%'"))
                    { sum += Util.L(o, "PercentProcessorTime"); any = true; }
                    if (any) s.GameCpu = sum / Math.Max(1, r.CpuThreads);
                }
            }
            if (r.NvidiaSmiPath != null) ReadNvidia(r.NvidiaSmiPath, s);
            return s;
        }

        static bool nvUseEventNames;
        static void ReadNvidia(string smi, Sample s)
        {
            string fields = nvUseEventNames
                ? "temperature.gpu,clocks.sm,power.draw,power.limit,clocks_event_reasons.hw_thermal_slowdown,clocks_event_reasons.sw_thermal_slowdown,clocks_event_reasons.sw_power_cap,utilization.gpu,memory.used"
                : "temperature.gpu,clocks.sm,power.draw,power.limit,clocks_throttle_reasons.hw_thermal_slowdown,clocks_throttle_reasons.sw_thermal_slowdown,clocks_throttle_reasons.sw_power_cap,utilization.gpu,memory.used";
            int ec;
            string o = Util.Run(smi, "--query-gpu=" + fields + " --format=csv,noheader,nounits", 5000, out ec);
            if ((ec != 0 || o.Contains("Field")) && !nvUseEventNames) { nvUseEventNames = true; ReadNvidia(smi, s); return; }
            var line = o.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (line == null) return;
            var p = line.Split(',').Select(x => x.Trim()).ToArray();
            if (p.Length < 8) return;
            s.GpuTemp = Num(p[0]); s.GpuClock = Num(p[1]); s.GpuPower = Num(p[2]); s.GpuPowerLimit = Num(p[3]);
            s.GpuThermalThrottle = Active(p[4]) || Active(p[5]);
            s.GpuPowerThrottle = Active(p[6]);
            double u = Num(p[7]);
            if (u >= 0 && (s.GpuUtil <= 0)) s.GpuUtil = u;
            if (p.Length >= 9)
            {
                double mem = Num(p[8]);
                if (mem >= 0 && s.VramMB <= 0) s.VramMB = mem;
            }
        }

        static bool Active(string v) { return v.IndexOf("Active", StringComparison.OrdinalIgnoreCase) >= 0 && v.IndexOf("Not", StringComparison.OrdinalIgnoreCase) < 0; }
        static double Num(string v) { double d; return double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : -1; }
    }

    public static class ThrottleTest
    {
        static volatile bool stop;

        public static void Run(SystemReport r, int seconds, Action<Sample> onSample, Func<bool> cancelled)
        {
            stop = false;
            var threads = new List<Thread>();
            for (int i = 0; i < Environment.ProcessorCount; i++)
            {
                var th = new Thread(Burn) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
                th.Start(); threads.Add(th);
            }
            var samples = new List<Sample>();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            bool overheatStop = false;
            try
            {
                while (sw.Elapsed.TotalSeconds < seconds && !cancelled())
                {
                    Thread.Sleep(1000);
                    var s = Sensors.Read(r, sw.Elapsed.TotalSeconds, false);
                    samples.Add(s);
                    if (onSample != null) onSample(s);
                    if (s.ZoneTempC >= 98)
                    {
                        overheatStop = true;
                        r.ThrottleTested = true;
                        r.CpuThrottleDetected = true;
                        r.ThrottleSummary = Loc.F("mon.thr_stop", s.ZoneTempC.ToString("0"));
                        break;
                    }
                }
            }
            finally { stop = true; foreach (var t in threads) t.Join(2000); }
            if (!overheatStop) Analyze(r, samples, cancelled());
        }

        static void Burn()
        {
            double x = 1.0001;
            while (!stop) { for (int i = 0; i < 100000; i++) x = Math.Sqrt(x * 1.000001 + i) * 0.999; }
            if (x == 42) Console.Write("");
        }

        static void Analyze(SystemReport r, List<Sample> samples, bool cancelled)
        {
            r.ThrottleTested = true;
            r.CpuThrottleDetected = false;
            var perf = samples.Where(x => x.EffMHz > 0).Select(x => x.EffMHz).ToList();
            if (perf.Count < 15)
            {
                r.ThrottleSummary = cancelled ? Loc.T("mon.thr_cancel") : Loc.T("mon.thr_nodata");
                return;
            }
            double peak = perf.Skip(1).Take(8).Average();
            if (peak <= 0) { r.ThrottleSummary = Loc.T("mon.thr_nodata"); return; }
            double sustained = perf.Skip(Math.Max(0, perf.Count - Math.Min(20, perf.Count / 2))).Average();
            double min = perf.Skip(2).Min();
            double drop = (peak - sustained) / peak * 100;
            bool passive = samples.Count(x => x.PassiveLimit >= 0 && x.PassiveLimit < 100) > samples.Count / 10;
            var sb = new StringBuilder();
            sb.AppendFormat(CultureInfo.InvariantCulture, Loc.T("mon.thr_stats"),
                peak, samples.Last().Time, sustained, min, Math.Max(0, drop));
            var temps = samples.Where(x => x.ZoneTempC > 0).Select(x => x.ZoneTempC).ToList();
            if (temps.Count > 0) sb.AppendFormat(CultureInfo.InvariantCulture, Loc.T("mon.thr_temp"), temps.Max());
            if (passive) sb.Append(Loc.T("mon.thr_acpi"));
            if (drop > 15 || passive)
            {
                r.CpuThrottleDetected = true;
                sb.Append(Loc.T("mon.thr_v_bad"));
                if (r.CpuVendor == Vendor.Intel && !r.IsLaptop) sb.Append(Loc.T("mon.thr_v_intel"));
            }
            else if (drop > 7)
                sb.Append(Loc.T("mon.thr_v_mild"));
            else
                sb.Append(Loc.T("mon.thr_v_ok"));
            r.ThrottleSummary = sb.ToString();
        }
    }

    public static class GameMonitor
    {
        static string BaselinePath { get { return Path.Combine(Util.AppDataRoot, "monitor_baseline.txt"); } }

        public static void SaveBaseline(MonitorSnapshot snap)
        {
            if (snap == null) return;
            Directory.CreateDirectory(Util.AppDataRoot);
            var ci = CultureInfo.InvariantCulture;
            var lines = new[]
            {
                "TakenAt=" + snap.TakenAt.ToString("o", ci),
                "Samples=" + snap.Samples.ToString(ci),
                "GpuAvg=" + snap.GpuAvg.ToString("0.0", ci),
                "GpuP90=" + snap.GpuP90.ToString("0.0", ci),
                "CpuAvg=" + snap.CpuAvg.ToString("0.0", ci),
                "CpuMaxCoreAvg=" + snap.CpuMaxCoreAvg.ToString("0.0", ci),
                "VramMaxMB=" + snap.VramMaxMB.ToString("0", ci),
                "RamMinMB=" + snap.RamMinMB.ToString("0", ci),
                "GpuTempMax=" + snap.GpuTempMax.ToString("0", ci),
                "Bottleneck=" + snap.Bottleneck
            };
            File.WriteAllLines(BaselinePath, lines, Encoding.UTF8);
        }

        public static MonitorSnapshot LoadBaseline()
        {
            try
            {
                if (!File.Exists(BaselinePath)) return null;
                var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var ln in File.ReadAllLines(BaselinePath, Encoding.UTF8))
                {
                    int eq = ln.IndexOf('=');
                    if (eq > 0) d[ln.Substring(0, eq).Trim()] = ln.Substring(eq + 1).Trim();
                }
                var ci = CultureInfo.InvariantCulture;
                var s = new MonitorSnapshot();
                DateTime dt; if (d.ContainsKey("TakenAt") && DateTime.TryParse(d["TakenAt"], ci, DateTimeStyles.RoundtripKind, out dt)) s.TakenAt = dt;
                int smp; if (d.ContainsKey("Samples") && int.TryParse(d["Samples"], NumberStyles.Integer, ci, out smp)) s.Samples = smp;
                s.GpuAvg = ParseD(d, "GpuAvg");
                s.GpuP90 = ParseD(d, "GpuP90");
                s.CpuAvg = ParseD(d, "CpuAvg");
                s.CpuMaxCoreAvg = ParseD(d, "CpuMaxCoreAvg");
                s.VramMaxMB = ParseD(d, "VramMaxMB");
                s.RamMinMB = ParseD(d, "RamMinMB");
                s.GpuTempMax = ParseD(d, "GpuTempMax");
                Bottleneck bn; if (d.ContainsKey("Bottleneck") && Enum.TryParse(d["Bottleneck"], true, out bn)) s.Bottleneck = bn;
                return s;
            }
            catch { return null; }
        }

        public static string FormatComparison(MonitorSnapshot before, MonitorSnapshot after)
        {
            if (before == null || after == null) return "";
            var sb = new StringBuilder();
            string mb = " " + Loc.T("mon.mb");
            sb.Append(Loc.F("mon.cmp_hdr", before.TakenAt.ToString("dd.MM HH:mm"), after.TakenAt.ToString("dd.MM HH:mm")));
            AddDelta(sb, Loc.T("mon.cmp_gpu"), before.GpuAvg, after.GpuAvg, "%", true);
            AddDelta(sb, Loc.T("mon.cmp_cpu"), before.CpuAvg, after.CpuAvg, "%", true);
            AddDelta(sb, Loc.T("mon.cmp_core"), before.CpuMaxCoreAvg, after.CpuMaxCoreAvg, "%", true);
            AddDelta(sb, Loc.T("mon.cmp_temp"), before.GpuTempMax, after.GpuTempMax, " °C", true);
            AddDelta(sb, Loc.T("mon.cmp_vram"), before.VramMaxMB, after.VramMaxMB, mb, true);
            AddDelta(sb, Loc.T("mon.cmp_ram"), before.RamMinMB, after.RamMinMB, mb, false);
            return sb.ToString();
        }

        static void AddDelta(StringBuilder sb, string label, double a, double b, string unit, bool lowerIsBetter)
        {
            if (a < 0 || b < 0) return;
            double diff = b - a;
            string sign = diff > 0.5 ? "+" : "";
            string mark = Math.Abs(diff) < 1.0 ? Loc.T("mon.d_same") : ((lowerIsBetter ? diff < 0 : diff > 0) ? Loc.T("mon.d_better") : Loc.T("mon.d_worse"));
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0,-20} {1:0}{3}  →  {2:0}{3}   ({4}{5:0}{3}, {6})\n",
                label, a, b, unit, sign, diff, mark);
        }

        static double ParseD(Dictionary<string, string> d, string k)
        {
            string v; double x;
            return d.TryGetValue(k, out v) && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out x) ? x : -1;
        }

        public static string Analyze(SystemReport r, List<Sample> all)
        {
            var s = all.Where(x => x.GameRunning).ToList();
            var sb = new StringBuilder();
            if (s.Count < 15)
            {
                r.LastBottleneck = Bottleneck.Unknown;
                r.LastSnapshot = null;
                return Loc.F("mon.low_data", s.Count);
            }
            Func<IEnumerable<double>, double> avg = xs => { var l = xs.Where(v => v >= 0).ToList(); return l.Count == 0 ? -1 : l.Average(); };
            Func<IEnumerable<double>, double> mx = xs => { var l = xs.Where(v => v >= 0).ToList(); return l.Count == 0 ? -1 : l.Max(); };
            double gpu = avg(s.Select(x => x.GpuUtil));
            var gpuSorted = s.Where(x => x.GpuUtil >= 0).Select(x => x.GpuUtil).OrderBy(x => x).ToList();
            double gpuP90 = gpuSorted.Count > 0 ? gpuSorted[(int)(gpuSorted.Count * 0.9) - (gpuSorted.Count * 0.9 >= 1 ? 1 : 0)] : -1;
            double gpuP10 = gpuSorted.Count > 0 ? gpuSorted[Math.Max(0, (int)(gpuSorted.Count * 0.1))] : -1;
            double core = avg(s.Select(x => x.CpuMaxCore));
            var coreSorted = s.Where(x => x.CpuMaxCore >= 0).Select(x => x.CpuMaxCore).OrderBy(x => x).ToList();
            double coreP90 = coreSorted.Count > 0 ? coreSorted[(int)(coreSorted.Count * 0.9) - (coreSorted.Count * 0.9 >= 1 ? 1 : 0)] : -1;
            double cpu = avg(s.Select(x => x.CpuTotal));
            double vramMax = mx(s.Select(x => x.VramMB));
            double ramMin = s.Where(x => x.RamAvailMB >= 0).Select(x => x.RamAvailMB).DefaultIfEmpty(-1).Min();
            double tempMax = mx(s.Select(x => x.GpuTemp));
            double thermalShare = s.Count(x => x.GpuThermalThrottle) / (double)s.Count;
            double passiveShare = s.Count(x => x.PassiveLimit >= 0 && x.PassiveLimit < 100) / (double)s.Count;
            long vramTotal = r.MainGpu != null ? r.MainGpu.VramMB : 0;
            Vendor gpuVendor = r.MainGpu != null ? r.MainGpu.Vendor : Vendor.Unknown;
            double spanSec = s.Count >= 2 ? Math.Max(0, s[s.Count - 1].Time - s[0].Time) : s.Count * 2.0;
            if (spanSec <= 0) spanSec = s.Count * 2.0;

            sb.AppendFormat(CultureInfo.InvariantCulture, Loc.T("mon.s_cnt"), s.Count, spanSec / 60.0);
            sb.AppendFormat(CultureInfo.InvariantCulture, Loc.T("mon.s_gpu"), gpu, gpuP90, tempMax > 0 ? Loc.F("mon.s_gtemp", tempMax.ToString("0")) : "");
            sb.AppendFormat(CultureInfo.InvariantCulture, Loc.T("mon.s_cpu"), cpu, core);
            if (vramMax >= 0) sb.AppendFormat(CultureInfo.InvariantCulture, Loc.T("mon.s_vram"), vramMax, vramTotal);
            if (ramMin >= 0) sb.AppendFormat(CultureInfo.InvariantCulture, Loc.T("mon.s_ram"), ramMin);

            double vramCritRatio = (vramTotal > 0 && vramTotal <= 8500) ? 0.90 : 0.94;
            bool gpuDropInPacks = gpuP90 >= 85 && gpuP10 >= 0 && gpuP10 <= 62 && coreP90 >= 82;
            Bottleneck b;
            if (thermalShare > 0.1 || passiveShare > 0.1 || (gpuVendor == Vendor.Nvidia && tempMax >= 87))
            {
                b = Bottleneck.Thermal;
                sb.Append(Loc.T("mon.v_therm"));
            }
            else if (vramTotal > 0 && vramMax >= vramTotal * vramCritRatio)
            {
                b = Bottleneck.Vram;
                sb.Append(Loc.T("mon.v_vram"));
            }
            else if (ramMin >= 0 && ramMin < 1200)
            {
                b = Bottleneck.Ram;
                sb.Append(Loc.T("mon.v_ram"));
            }
            else if (gpuDropInPacks)
            {
                b = Bottleneck.Cpu;
                sb.Append(Loc.F("mon.v_cpudrop", gpuP90, gpuP10, coreP90));
            }
            else if (gpu >= 92 || gpuP90 >= 98)
            {
                b = Bottleneck.Gpu;
                sb.Append(Loc.T("mon.v_gpu"));
            }
            else if (gpu >= 0 && gpu < 80 && core >= 80)
            {
                b = Bottleneck.Cpu;
                sb.Append(Loc.T("mon.v_cpu"));
            }
            else
            {
                b = Bottleneck.Balanced;
                sb.Append(Loc.T("mon.v_bal"));
            }

            r.LastSnapshot = new MonitorSnapshot
            {
                TakenAt = DateTime.Now,
                Samples = s.Count,
                GpuAvg = gpu,
                GpuP90 = gpuP90,
                CpuAvg = cpu,
                CpuMaxCoreAvg = core,
                VramMaxMB = vramMax,
                RamMinMB = ramMin,
                GpuTempMax = tempMax,
                Bottleneck = b
            };
            r.LastBottleneck = b;
            r.MonitorDone = true;
            r.MonitorSummary = sb.ToString();
            return r.MonitorSummary;
        }
    }
}

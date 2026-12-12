using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Poe2Optimizer
{
    public class PingResult
    {
        public string Name = "";
        public string Region = "";
        public string Host = "";
        public string Ip = "";
        public string Method = "TCP";
        public string BypassAdapter = "";
        public bool IsAnycast;
        public bool Intercepted;
        public int Port;
        public int AvgMs = -1;
        public int MinMs = -1;
        public int MaxMs = -1;
        public int JitterMs = -1;
        public int LossPct = 100;
        public bool Ok { get { return AvgMs >= 0 && !Intercepted; } }
    }

    /// <summary>Расширенный безопасный поиск/очистка кэша шейдеров, ротация Client.txt, удаление дампов и TCP пинг-тест серверов.</summary>
    public static class Maintenance
    {
        public static void ScanGpuCaches(SystemReport r)
        {
            if (r == null || r.Game == null) return;
            var g = r.Game;
            g.GpuCacheEntries.Clear();
            g.GpuCacheBytes = 0;
            g.NvidiaCacheDir = null;
            g.NvidiaCacheBytes = 0;

            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string localLow = Path.Combine(userProfile, "AppData", "LocalLow");

            var candidates = new List<KeyValuePair<string, string>>();
            Vendor v = r.MainGpu != null ? r.MainGpu.Vendor : Vendor.Unknown;
            bool hasNv = v == Vendor.Nvidia || r.Gpus.Any(x => x.Vendor == Vendor.Nvidia);
            bool hasAmd = v == Vendor.Amd || r.Gpus.Any(x => x.Vendor == Vendor.Amd);
            bool hasIntel = v == Vendor.Intel || r.Gpus.Any(x => x.Vendor == Vendor.Intel && !x.IsIntegrated);

            if (hasNv)
            {
                candidates.Add(new KeyValuePair<string, string>("NVIDIA DXCache", Path.Combine(local, @"NVIDIA\DXCache")));
                candidates.Add(new KeyValuePair<string, string>("NVIDIA GLCache", Path.Combine(local, @"NVIDIA\GLCache")));
                candidates.Add(new KeyValuePair<string, string>("NVIDIA DXCache (LocalLow)", Path.Combine(localLow, @"NVIDIA\PerDriverVersion\DXCache")));
                candidates.Add(new KeyValuePair<string, string>("NVIDIA GLCache (LocalLow)", Path.Combine(localLow, @"NVIDIA\PerDriverVersion\GLCache")));
            }
            if (hasAmd)
            {
                candidates.Add(new KeyValuePair<string, string>("AMD DxCache", Path.Combine(local, @"AMD\DxCache")));
                candidates.Add(new KeyValuePair<string, string>("AMD DxcCache", Path.Combine(local, @"AMD\DxcCache")));
                candidates.Add(new KeyValuePair<string, string>("AMD VkCache", Path.Combine(local, @"AMD\VkCache")));
                candidates.Add(new KeyValuePair<string, string>("AMD DxCache (LocalLow)", Path.Combine(localLow, @"AMD\DxCache")));
            }
            if (hasIntel)
            {
                candidates.Add(new KeyValuePair<string, string>("Intel ShaderCache", Path.Combine(localLow, @"Intel\ShaderCache")));
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in candidates)
            {
                try
                {
                    if (!Directory.Exists(kv.Value) || !seen.Add(kv.Value)) continue;
                    long sz = Util.DirSize(kv.Value);
                    g.GpuCacheEntries.Add(new CacheEntry { Label = kv.Key, Path = kv.Value, Bytes = sz, IsGameCache = false });
                    g.GpuCacheBytes += sz;
                    if (kv.Key == "NVIDIA DXCache")
                    {
                        g.NvidiaCacheDir = kv.Value;
                        g.NvidiaCacheBytes = sz;
                    }
                }
                catch { }
            }
            if (g.NvidiaCacheDir == null && hasNv)
            {
                var firstNv = g.GpuCacheEntries.FirstOrDefault(x => x.Label.StartsWith("NVIDIA", StringComparison.OrdinalIgnoreCase));
                if (firstNv != null) { g.NvidiaCacheDir = firstNv.Path; g.NvidiaCacheBytes = g.GpuCacheBytes; }
            }
        }

        public static int ClearAllSafeCaches(SystemReport r, bool includeGpuCache, out long freedBytes, out List<string> warnings)
        {
            freedBytes = 0;
            warnings = new List<string>();
            if (r == null || r.Game == null || GameLocator.IsGameRunning()) return 0;

            int dirs = Engine.ClearShaderCache(r, out freedBytes, out warnings);
            if (includeGpuCache)
            {
                foreach (var entry in r.Game.GpuCacheEntries.ToList())
                {
                    if (!Directory.Exists(entry.Path)) continue;
                    long freed;
                    int failed;
                    int removed = Util.ClearDirContents(entry.Path, out freed, out failed);
                    freedBytes += freed;
                    if (removed > 0) dirs++;
                    if (failed > 0) warnings.Add(Loc.F("eng.skip_busy", entry.Label, Loc.Plural(failed, "pl.busy")));
                }
            }
            ScanGpuCaches(r);
            return dirs;
        }

        public static MaintenanceInfo Scan(SystemReport r)
        {
            var m = new MaintenanceInfo();
            if (r == null) return m;
            var seenLogs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (r.Game != null && !string.IsNullOrEmpty(r.Game.InstallDir))
            {
                string logDir = Path.Combine(r.Game.InstallDir, "logs");
                string[] names = { "Client.txt", "KakaoClient.txt", "LatestClient.txt" };
                foreach (var n in names)
                {
                    string p = Path.Combine(logDir, n);
                    try
                    {
                        if (File.Exists(p) && seenLogs.Add(p))
                        {
                            m.LogFiles.Add(p);
                            m.LogBytes += new FileInfo(p).Length;
                        }
                    }
                    catch { }
                }
            }

            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] dumpDirs =
            {
                Path.Combine(docs, @"My Games\Path of Exile 2\Minidumps"),
                Path.Combine(docs, @"My Games\Path of Exile 2\CrashDumps"),
                Path.Combine(docs, @"My Games\Path of Exile 2"),
                Path.Combine(local, "CrashDumps")
            };
            var seenDumps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var d in dumpDirs)
            {
                try
                {
                    if (!Directory.Exists(d)) continue;
                    bool filterName = d.EndsWith("CrashDumps", StringComparison.OrdinalIgnoreCase) &&
                                      d.StartsWith(local, StringComparison.OrdinalIgnoreCase);
                    foreach (var f in Directory.GetFiles(d, "*.dmp", SearchOption.TopDirectoryOnly))
                    {
                        if (filterName && Path.GetFileName(f).IndexOf("PathOfExile", StringComparison.OrdinalIgnoreCase) < 0)
                            continue;
                        if (!seenDumps.Add(f)) continue;
                        m.DumpFiles.Add(f);
                        try { m.DumpBytes += new FileInfo(f).Length; } catch { }
                    }
                }
                catch { }
            }
            return m;
        }

        /// <summary>Обрезает Client.txt до последних keepLines строк (атомарно через .tmp) и удаляет .dmp краш-дампы.</summary>
        public static void CleanLogsAndDumps(SystemReport r, int keepLines, out long freedBytes, out int trimmedLogs, out int removedDumps, out List<string> warnings)
        {
            freedBytes = 0;
            trimmedLogs = 0;
            removedDumps = 0;
            warnings = new List<string>();
            if (r == null || r.Maintenance == null || GameLocator.IsGameRunning()) return;

            foreach (var logPath in r.Maintenance.LogFiles.ToList())
            {
                try
                {
                    if (!File.Exists(logPath)) continue;
                    long before = new FileInfo(logPath).Length;
                    if (before <= 256 * 1024) continue; // меньше 256 КБ — не трогаем
                    TrimTailLines(logPath, keepLines);
                    long after = new FileInfo(logPath).Length;
                    if (before > after) freedBytes += (before - after);
                    trimmedLogs++;
                }
                catch (Exception ex) { warnings.Add(Path.GetFileName(logPath) + ": " + ex.Message); }
            }

            foreach (var dmp in r.Maintenance.DumpFiles.ToList())
            {
                try
                {
                    if (!File.Exists(dmp)) continue;
                    long sz = new FileInfo(dmp).Length;
                    File.Delete(dmp);
                    freedBytes += sz;
                    removedDumps++;
                }
                catch (Exception ex) { warnings.Add(Path.GetFileName(dmp) + ": " + ex.Message); }
            }

            r.Maintenance = Scan(r);
        }

        static void TrimTailLines(string path, int keepLines)
        {
            var ring = new Queue<string>(keepLines + 1);
            using (var sr = new StreamReader(path, Encoding.UTF8, true))
            {
                string line;
                while ((line = sr.ReadLine()) != null)
                {
                    if (ring.Count >= keepLines) ring.Dequeue();
                    ring.Enqueue(line);
                }
            }
            string tmp = path + ".poe2opt.tmp";
            try
            {
                File.WriteAllLines(tmp, ring.ToArray(), new UTF8Encoding(false));
                File.Replace(tmp, path, null);
            }
            catch
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                throw;
            }
        }
    }

    public static class PingTester
    {
        public static PingResult LastBestResult;

        public sealed class Gateway
        {
            public readonly string Name;
            public readonly string Region;
            public readonly string Prefix;
            public Gateway(string name, string region, string prefix) { Name = name; Region = region; Prefix = prefix; }
        }

        public static readonly Gateway[] Gateways =
        {
            new Gateway("Stockholm",     "EU", "sto"),
            new Gateway("Moscow",        "RU", "mos"),
            new Gateway("Frankfurt",     "EU", "fra"),
            new Gateway("Amsterdam",     "EU", "ams"),
            new Gateway("London",        "EU", "lon"),
            new Gateway("Paris",         "EU", "par"),
            new Gateway("Milan",         "EU", "mil"),
            new Gateway("Washington DC", "US", "wdc"),
            new Gateway("Texas",         "US", "dal"),
            new Gateway("California",    "US", "sjc"),
            new Gateway("Tokyo",         "AS", "tok"),
            new Gateway("Seoul",         "AS", "seo")
        };

        static readonly string[] TunKeywords =
        {
            "tun", "wintun", "xray", "sing-box", "singbox", "happ", "amnezia",
            "clash", "v2ray", "mihomo", "nekoray", "nekobox", "hiddify", "wireguard", "outline"
        };

        public static string DetectTunAdapterName()
        {
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    string combined = ((ni.Name ?? "") + " " + (ni.Description ?? "")).ToLowerInvariant();
                    if (combined.Contains("loopback") || combined.Contains("radmin") || combined.Contains("bluetooth"))
                        continue;
                    for (int i = 0; i < TunKeywords.Length; i++)
                    {
                        if (combined.Contains(TunKeywords[i]))
                            return string.IsNullOrWhiteSpace(ni.Name) ? ni.Description : ni.Name;
                    }
                }
            }
            catch { }
            return null;
        }

        public static bool IsFakeOrPrivateIp(IPAddress ip)
        {
            if (ip == null) return false;
            if (IPAddress.IsLoopback(ip)) return true;
            if (ip.AddressFamily == AddressFamily.InterNetwork)
            {
                byte[] b = ip.GetAddressBytes();
                if (b.Length == 4)
                {
                    if (b[0] == 10 || b[0] == 127) return true;
                    if (b[0] == 198 && (b[1] == 18 || b[1] == 19)) return true; // RFC 2544 Fake-IP
                    if (b[0] == 100 && b[1] >= 64 && b[1] <= 127) return true;  // CGNAT / VPN
                    if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return true;
                    if (b[0] == 192 && b[1] == 168) return true;
                }
            }
            return false;
        }

        [DllImport("iphlpapi.dll", SetLastError = true)]
        static extern IntPtr IcmpCreateFile();

        [DllImport("iphlpapi.dll", SetLastError = true)]
        static extern bool IcmpCloseHandle(IntPtr icmpHandle);

        [DllImport("iphlpapi.dll", SetLastError = true)]
        static extern uint IcmpSendEcho2Ex(
            IntPtr icmpHandle, IntPtr ev, IntPtr apcRoutine, IntPtr apcContext,
            uint sourceAddress, uint destinationAddress,
            byte[] requestData, ushort requestSize, IntPtr requestOptions,
            byte[] replyBuffer, uint replySize, uint timeout);

        static readonly string[] VirtualKeywords =
        {
            "loopback", "radmin", "bluetooth", "virtual", "hyper-v", "vethernet",
            "vmware", "vbox", "virtualbox", "hamachi", "zerotier", "tailscale", "npcap", "teredo", "isatap"
        };

        public static IPAddress DetectPhysicalIpv4(out string adapterName)
        {
            adapterName = "";
            IPAddress best = null;
            int bestScore = -1;
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    var nt = ni.NetworkInterfaceType;
                    bool isEth = nt == NetworkInterfaceType.Ethernet ||
                                 nt == NetworkInterfaceType.GigabitEthernet ||
                                 nt == NetworkInterfaceType.FastEthernetT;
                    bool isWifi = nt == NetworkInterfaceType.Wireless80211;
                    if (!isEth && !isWifi) continue;

                    string combined = ((ni.Name ?? "") + " " + (ni.Description ?? "")).ToLowerInvariant();
                    bool skip = false;
                    for (int i = 0; i < TunKeywords.Length; i++)
                        if (combined.Contains(TunKeywords[i])) { skip = true; break; }
                    if (!skip)
                    {
                        for (int i = 0; i < VirtualKeywords.Length; i++)
                            if (combined.Contains(VirtualKeywords[i])) { skip = true; break; }
                    }
                    if (skip) continue;

                    var props = ni.GetIPProperties();
                    if (props == null) continue;
                    IPAddress ipv4 = null;
                    foreach (var ua in props.UnicastAddresses)
                    {
                        if (ua.Address == null || ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        if (IPAddress.IsLoopback(ua.Address)) continue;
                        byte[] b = ua.Address.GetAddressBytes();
                        if (b.Length == 4 && b[0] == 169 && b[1] == 254) continue;
                        ipv4 = ua.Address;
                        break;
                    }
                    if (ipv4 == null) continue;

                    bool hasGw = false;
                    foreach (var gw in props.GatewayAddresses)
                    {
                        if (gw.Address != null && gw.Address.AddressFamily == AddressFamily.InterNetwork &&
                            !IPAddress.Any.Equals(gw.Address))
                        {
                            hasGw = true;
                            break;
                        }
                    }

                    int score = (hasGw ? 10 : 0) + (isEth ? 5 : 2);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = ipv4;
                        adapterName = string.IsNullOrWhiteSpace(ni.Name) ? ni.Description : ni.Name;
                    }
                }
            }
            catch { }
            return best;
        }

        public static bool IsKnownAnycastIp(IPAddress ip)
        {
            if (ip == null || ip.AddressFamily != AddressFamily.InterNetwork) return false;
            byte[] b = ip.GetAddressBytes();
            // Cloudflare Spectrum / edge login gateways used by PoE 2
            return b.Length == 4 && ((b[0] == 172 && b[1] == 65) || (b[0] == 104 && b[1] >= 16 && b[1] <= 31));
        }

        public static void MarkSharedAnycast(IEnumerable<PingResult> results)
        {
            if (results == null) return;
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var r in results)
            {
                if (r == null || string.IsNullOrEmpty(r.Ip)) continue;
                int c;
                counts.TryGetValue(r.Ip, out c);
                counts[r.Ip] = c + 1;
            }
            foreach (var r in results)
            {
                if (r == null || string.IsNullOrEmpty(r.Ip)) continue;
                int c;
                if (counts.TryGetValue(r.Ip, out c) && c >= 2)
                    r.IsAnycast = true;
            }
        }

        /// <summary>Физическая проверка: выделенные серверы в разных регионах мира не могут одновременно отвечать за &le; 8 мс.</summary>
        public static bool HasCrossRegionSpoof(IEnumerable<PingResult> results)
        {
            if (results == null) return false;
            var fastRegions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in results)
            {
                if (r != null && !r.IsAnycast && r.AvgMs >= 0 && r.AvgMs <= 8 && !string.IsNullOrEmpty(r.Region))
                    fastRegions.Add(r.Region);
            }
            return fastRegions.Count >= 2;
        }

        static IPAddress ResolveIpv4WithTimeout(string host, int timeoutMs)
        {
            try
            {
                var task = Dns.GetHostAddressesAsync(host);
                if (!task.Wait(timeoutMs) || task.Status != System.Threading.Tasks.TaskStatus.RanToCompletion)
                    return null;
                var addrs = task.Result;
                if (addrs == null || addrs.Length == 0) return null;
                return addrs.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);
            }
            catch { return null; }
        }

        public static PingResult Measure(Gateway gw, int attempts, int timeoutMs, Func<bool> cancelled)
        {
            var res = new PingResult { Name = gw.Name, Region = gw.Region };
            string[] suffixes = { ".login.pathofexile2.com", ".login.pathofexile.com" };
            int[] ports = { 21261, 21267, 20481, 6112, 443 };

            IPAddress resolvedIp = null;
            string resolvedHost = null;
            foreach (var suf in suffixes)
            {
                if (cancelled != null && cancelled()) return res;
                string host = gw.Prefix + suf;
                resolvedIp = ResolveIpv4WithTimeout(host, 1500);
                if (resolvedIp != null) { resolvedHost = host; break; }
            }
            if (resolvedIp == null) return res;
            res.Host = resolvedHost;
            res.Ip = resolvedIp.ToString();
            res.IsAnycast = IsKnownAnycastIp(resolvedIp);

            bool fakeIp = IsFakeOrPrivateIp(resolvedIp);
            string tunName = DetectTunAdapterName();
            bool tunActive = fakeIp || !string.IsNullOrEmpty(tunName);
            double spoofCutoffMs = tunActive ? 4.0 : 1.5;

            var times = new List<int>();
            string physName = "";
            IPAddress physIp = !fakeIp ? DetectPhysicalIpv4(out physName) : null;

            // При активном TUN/VPN сначала измеряем реальный ICMP напрямую через физический адаптер (IcmpSendEcho2Ex, без прав админа)
            if (tunActive && physIp != null)
            {
                int firstDir = DirectIcmpPingMs(physIp, resolvedIp, timeoutMs);
                if (firstDir > spoofCutoffMs)
                {
                    res.Port = 0;
                    res.Method = "ICMP";
                    res.BypassAdapter = physName;
                    times.Add(firstDir);
                    for (int i = 1; i < attempts; i++)
                    {
                        if (cancelled != null && cancelled()) break;
                        Thread.Sleep(35);
                        int ms = DirectIcmpPingMs(physIp, resolvedIp, timeoutMs);
                        if (ms > spoofCutoffMs) times.Add(ms);
                    }
                    FillStats(res, times, attempts);
                    return res;
                }
            }

            // Прямое подключение без активного TUN: TCP connect к портам логина
            int activePort = -1;
            double firstTcp = -1;
            if (!tunActive)
            {
                foreach (int port in ports)
                {
                    if (cancelled != null && cancelled()) return res;
                    double ms = TcpConnectMs(resolvedIp, port, timeoutMs);
                    if (ms >= 0) { activePort = port; firstTcp = ms; break; }
                }
                if (activePort > 0 && firstTcp > spoofCutoffMs)
                {
                    res.Port = activePort;
                    res.Method = "TCP";
                    times.Add((int)Math.Max(1, Math.Round(firstTcp)));
                    for (int i = 1; i < attempts; i++)
                    {
                        if (cancelled != null && cancelled()) break;
                        Thread.Sleep(35);
                        double ms = TcpConnectMs(resolvedIp, activePort, timeoutMs);
                        if (ms >= 0) times.Add((int)Math.Max(1, Math.Round(ms)));
                    }
                    FillStats(res, times, attempts);
                    return res;
                }
            }

            // Фоллбэк: обычный системный ICMP Echo
            double firstIcmp = IcmpPingMs(resolvedIp, timeoutMs);
            if (firstIcmp > spoofCutoffMs)
            {
                res.Port = 0;
                res.Method = "ICMP";
                times.Add((int)Math.Round(firstIcmp));
                for (int i = 1; i < attempts; i++)
                {
                    if (cancelled != null && cancelled()) break;
                    Thread.Sleep(35);
                    double ms = IcmpPingMs(resolvedIp, timeoutMs);
                    if (ms > spoofCutoffMs) times.Add((int)Math.Round(ms));
                }
                FillStats(res, times, attempts);
                return res;
            }

            // Попытка прямого ICMP через физический адаптер, если TUN не распознался по имени, но ответы были подменены
            if (!tunActive && physIp != null && firstTcp >= 0 && firstTcp <= spoofCutoffMs)
            {
                int firstDir = DirectIcmpPingMs(physIp, resolvedIp, timeoutMs);
                if (firstDir > 1)
                {
                    res.Port = 0;
                    res.Method = "ICMP";
                    res.BypassAdapter = physName;
                    times.Add(firstDir);
                    for (int i = 1; i < attempts; i++)
                    {
                        if (cancelled != null && cancelled()) break;
                        Thread.Sleep(35);
                        int ms = DirectIcmpPingMs(physIp, resolvedIp, timeoutMs);
                        if (ms > 1) times.Add(ms);
                    }
                    FillStats(res, times, attempts);
                    return res;
                }
            }

            if (tunActive || (firstTcp >= 0 && firstTcp <= spoofCutoffMs) || (firstIcmp >= 0 && firstIcmp <= spoofCutoffMs))
            {
                res.Port = activePort > 0 ? activePort : 0;
                res.Method = "TUN";
                res.Intercepted = true;
                res.AvgMs = 1;
                res.MinMs = 1;
                res.MaxMs = 1;
                res.JitterMs = 0;
                res.LossPct = 0;
            }
            return res;
        }

        public static int DirectIcmpPingMs(IPAddress srcIp, IPAddress dstIp, int timeoutMs)
        {
            if (srcIp == null || dstIp == null) return -1;
            if (srcIp.AddressFamily != AddressFamily.InterNetwork || dstIp.AddressFamily != AddressFamily.InterNetwork) return -1;
            IntPtr handle = IntPtr.Zero;
            try
            {
                handle = IcmpCreateFile();
                if (handle == IntPtr.Zero || handle == new IntPtr(-1)) return -1;
                uint src = BitConverter.ToUInt32(srcIp.GetAddressBytes(), 0);
                uint dst = BitConverter.ToUInt32(dstIp.GetAddressBytes(), 0);
                byte[] payload = new byte[32];
                byte[] reply = new byte[256];
                uint count = IcmpSendEcho2Ex(handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero,
                    src, dst, payload, (ushort)payload.Length, IntPtr.Zero,
                    reply, (uint)reply.Length, (uint)Math.Max(200, timeoutMs));
                if (count == 0) return -1;
                uint status = BitConverter.ToUInt32(reply, 4);
                if (status != 0) return -1;
                uint rtt = BitConverter.ToUInt32(reply, 8);
                return (int)rtt;
            }
            catch { return -1; }
            finally
            {
                if (handle != IntPtr.Zero && handle != new IntPtr(-1))
                    try { IcmpCloseHandle(handle); } catch { }
            }
        }
        static void FillStats(PingResult res, List<int> times, int attempts)
        {
            if (times.Count <= 0) return;
            res.MinMs = times.Min();
            res.MaxMs = times.Max();
            res.AvgMs = (int)Math.Round(times.Average());
            res.JitterMs = res.MaxMs - res.MinMs;
            res.LossPct = (int)Math.Round(100.0 * (attempts - times.Count) / Math.Max(1, attempts));
        }

        static double IcmpPingMs(IPAddress ip, int timeoutMs)
        {
            try
            {
                using (var ping = new Ping())
                {
                    var reply = ping.Send(ip, timeoutMs);
                    if (reply != null && reply.Status == IPStatus.Success)
                        return reply.RoundtripTime;
                }
            }
            catch { }
            return -1;
        }

        static double TcpConnectMs(IPAddress ip, int port, int timeoutMs)
        {
            using (var client = new TcpClient(ip.AddressFamily))
            {
                var sw = Stopwatch.StartNew();
                try
                {
                    var ar = client.BeginConnect(ip, port, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(timeoutMs, false)) return -1;
                    client.EndConnect(ar);
                    sw.Stop();
                    return sw.Elapsed.TotalMilliseconds;
                }
                catch { return -1; }
            }
        }

        static double TcpRoundTripViaProbeMs(IPAddress ip, int port, int timeoutMs)
        {
            using (var client = new TcpClient(ip.AddressFamily))
            {
                client.NoDelay = true;
                client.ReceiveTimeout = timeoutMs;
                client.SendTimeout = timeoutMs;
                try
                {
                    var ar = client.BeginConnect(ip, port, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(timeoutMs, false)) return -1;
                    client.EndConnect(ar);
                    var stream = client.GetStream();
                    byte[] probe = { 0x00, 0x00 };
                    byte[] buf = new byte[16];
                    var sw = Stopwatch.StartNew();
                    stream.Write(probe, 0, probe.Length);
                    stream.Flush();
                    try
                    {
                        stream.Read(buf, 0, buf.Length);
                        sw.Stop();
                        double ms = sw.Elapsed.TotalMilliseconds;
                        return ms < timeoutMs - 40 ? ms : -1;
                    }
                    catch (IOException ioEx)
                    {
                        sw.Stop();
                        var se = ioEx.InnerException as SocketException;
                        if (se != null && (se.SocketErrorCode == SocketError.ConnectionReset ||
                                           se.SocketErrorCode == SocketError.ConnectionAborted ||
                                           se.SocketErrorCode == SocketError.ConnectionRefused))
                        {
                            double ms = sw.Elapsed.TotalMilliseconds;
                            return ms < timeoutMs - 40 ? ms : -1;
                        }
                        return -1;
                    }
                }
                catch { return -1; }
            }
        }
    }
}

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace PowerEyes
{
    /// <summary>Orchestrates the full scan: ARP/ICMP sweep, name and service fingerprinting, UPnP and mDNS.</summary>
    internal class NetworkScanner
    {
        /// <summary>
        /// SendARP blocks for roughly four seconds when a host is absent. A small pool of dedicated
        /// threads keeps those calls off the .NET thread pool so ping timers and UI work stay responsive.
        /// </summary>
        private sealed class ArpPool
        {
            private class Job
            {
                public string IP;
                public TaskCompletionSource<string> Completion;
            }

            private readonly BlockingCollection<Job> queue = new BlockingCollection<Job>();
            private readonly int workerCount;

            public ArpPool(int requestedWorkers)
            {
                int count = Math.Max(1, Math.Min(256, requestedWorkers));
                int started = 0;
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        Thread thread = new Thread(Worker, 256 * 1024);
                        thread.IsBackground = true;
                        thread.Name = "PowerEyes-ARP-" + i;
                        thread.Start();
                        started++;
                    }
                    catch
                    {
                        break;
                    }
                }
                workerCount = Math.Max(1, started);
            }

            public int WorkerCount { get { return workerCount; } }

            public Task<string> Enqueue(string ip)
            {
                Job job = new Job();
                job.IP = ip;
                job.Completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                try { queue.Add(job); }
                catch { job.Completion.TrySetResult(""); }
                return job.Completion.Task;
            }

            private void Worker()
            {
                foreach (Job job in queue.GetConsumingEnumerable())
                {
                    string mac = "";
                    try { mac = ArpLookup(job.IP); }
                    catch { }
                    job.Completion.TrySetResult(mac ?? "");
                }
            }

            public void CompleteAdding()
            {
                try { queue.CompleteAdding(); } catch { }
            }
        }

        private readonly ScanTarget target;
        private readonly ScanOptions options;
        private readonly Action<ScanEvent> emit;
        private readonly CancellationToken ct;
        private readonly NetworkAdapterInfo adapter;
        private readonly Stopwatch clock = new Stopwatch();
        private readonly DateTime startedAt = DateTime.Now;
        private readonly ConcurrentDictionary<string, DeviceInfo> devices = new ConcurrentDictionary<string, DeviceInfo>();
        private readonly ConcurrentDictionary<string, DeviceInfo> latest = new ConcurrentDictionary<string, DeviceInfo>();
        private int hostDone;
        private int hostTotal;
        private int enriched;
        private int enrichTotal;
        private int arpWaitMs = 900;
        private const int DiscoveryPercent = 55;

        private NetworkScanner(ScanTarget target, ScanOptions options, Action<ScanEvent> emit, CancellationToken ct)
        {
            this.target = target;
            this.options = options;
            this.emit = emit;
            this.ct = ct;
            this.adapter = target.Adapter;
        }

        public static Task<ScanResult> RunAsync(ScanTarget target, ScanOptions options, Action<ScanEvent> emit, CancellationToken ct)
        {
            return new NetworkScanner(target, options, emit, ct).RunAsync();
        }

        private void SafeEmit(ScanEvent ev)
        {
            try { if (emit != null) emit(ev); }
            catch { }
        }

        private void Publish(DeviceInfo device, ScanEventKind kind, string phase, string message)
        {
            DeviceInfo snapshot = device.Clone();
            latest[device.IP] = snapshot;
            ScanEvent ev = new ScanEvent();
            ev.Kind = kind;
            ev.IP = device.IP;
            ev.Device = snapshot;
            ev.Phase = phase;
            ev.DevicesFound = latest.Count;
            ev.Message = message ?? "";
            SafeEmit(ev);
        }

        private async Task<ScanResult> RunAsync()
        {
            clock.Start();
            bool cancelled = false;
            SsdpResult ssdp = null;
            MdnsResult mdns = null;
            Task<SsdpResult> ssdpTask = null;
            Task<MdnsResult> mdnsTask = null;
            try
            {
                if (options.UpnpDiscovery)
                {
                    ssdpTask = SsdpDiscovery.DiscoverAsync(adapter.Ipv4, 2000, ct);
                    Forget(ssdpTask);
                }

                hostTotal = target.HostCount - ((!options.IncludeLocal && target.Addresses.Contains(adapter.Ipv4)) ? 1 : 0);
                EmitPhase("Discovering live hosts", 0, 0, hostTotal, 0);
                ArpPool arpPool = new ArpPool(hostTotal);
                int workers = arpPool.WorkerCount;
                int waves = (int)Math.Ceiling(hostTotal / (double)workers);
                arpWaitMs = 1800 + Math.Max(0, waves - 1) * 4400;
                try
                {
                    await DiscoverHostsAsync(arpPool, workers).ConfigureAwait(false);
                }
                finally
                {
                    arpPool.CompleteAdding();
                }

                // Make sure this PC is listed when it is inside the scanned range and included by the user.
                if (options.IncludeLocal && target.Addresses.Contains(adapter.Ipv4) && !devices.ContainsKey(adapter.Ipv4))
                {
                    DeviceInfo local = CreateLocalDevice();
                    devices[adapter.Ipv4] = local;
                    Publish(local, ScanEventKind.DeviceFound, "Discovering live hosts", "");
                }

                ct.ThrowIfCancellationRequested();

                List<DeviceInfo> found = devices.Values.OrderBy(d => NetUtil.ToLong(d.IP)).ToList();
                hostDone = hostTotal;
                if (found.Count > 0 && (options.ResolveNames || options.DeepScan))
                {
                    List<string> ips = found.Select(d => d.IP).ToList();
                    mdnsTask = MdnsDiscovery.DiscoverAsync(adapter.Ipv4, ips, options.DeepScan, 1600, ct);
                    Forget(mdnsTask);
                }

                enrichTotal = found.Count;
                enriched = 0;
                EmitPhase("Fingerprinting devices", 0, 0, enrichTotal, DiscoveryPercent);
                if (found.Count > 0)
                {
                    int concurrency = options.DeepScan ? 8 : 16;
                    SemaphoreSlim gate = new SemaphoreSlim(concurrency);
                    List<Task> enrichTasks = new List<Task>();
                    foreach (DeviceInfo device in found)
                        enrichTasks.Add(EnrichAsync(device, gate));
                    try
                    {
                        await Task.WhenAll(enrichTasks).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                }

                ct.ThrowIfCancellationRequested();
                EmitPhase("Collecting device details", 0, 0, enrichTotal, 97);

                if (ssdpTask != null)
                {
                    try { ssdp = await WithTimeout(ssdpTask, 5000).ConfigureAwait(false); }
                    catch (OperationCanceledException) { }
                    catch { }
                }
                if (mdnsTask != null)
                {
                    try { mdns = await WithTimeout(mdnsTask, 3500).ConfigureAwait(false); }
                    catch (OperationCanceledException) { }
                    catch { }
                }
                ct.ThrowIfCancellationRequested();

                if (ssdp != null) ApplySsdp(ssdp);
                if (mdns != null) ApplyMdns(mdns);

                foreach (DeviceInfo device in devices.Values.OrderBy(d => NetUtil.ToLong(d.IP)))
                {
                    ApplyHttpBanners(device);
                    DeviceClassifier.Apply(device);
                    Publish(device, ScanEventKind.DeviceUpdated, "Finishing", "");
                }
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
            }
            catch
            {
                // A scan should never crash the app; partial findings are still useful.
            }
            finally
            {
                clock.Stop();
            }

            List<DeviceInfo> resultDevices = latest.Values.OrderBy(d => NetUtil.ToLong(d.IP)).ToList();
            foreach (DeviceInfo d in resultDevices)
            {
                d.LastSeen = DateTime.Now;
                d.IsOnline = true;
            }
            int serviceCount = resultDevices.Sum(d => d.Services.Count);
            ScanResult result = new ScanResult();
            result.Devices = resultDevices;
            result.Duration = clock.Elapsed;
            result.Cancelled = cancelled;
            result.ServiceCount = serviceCount;
            result.TargetDisplay = target.Display;
            result.StartedAt = startedAt;
            result.FinishedAt = DateTime.Now;

            ScanEvent complete = new ScanEvent();
            complete.Kind = ScanEventKind.Completed;
            complete.Cancelled = cancelled;
            complete.Elapsed = clock.Elapsed;
            complete.DevicesFound = resultDevices.Count;
            complete.ServiceCount = serviceCount;
            complete.TargetDisplay = target.Display;
            complete.OverallPercent = 100;
            complete.Phase = cancelled ? "Scan stopped" : "Scan complete";
            SafeEmit(complete);
            return result;
        }

        private static void Forget(Task task)
        {
            if (task == null) return;
            task.ContinueWith(t => { if (t.IsFaulted) { Exception ignored = t.Exception; } }, TaskScheduler.Default);
        }

        private static async Task<T> WithTimeout<T>(Task<T> task, int timeoutMs)
        {
            Task delay = Task.Delay(timeoutMs);
            Task done = await Task.WhenAny(task, delay).ConfigureAwait(false);
            if (done != task)
            {
                Observe(task);
                throw new TimeoutException();
            }
            return await task.ConfigureAwait(false);
        }

        private static void Observe(Task task)
        {
            task.ContinueWith(t => { if (t.IsFaulted) { Exception ignored = t.Exception; } }, TaskScheduler.Default);
        }

        private void EmitPhase(string name, int phaseIndex, int completed, int total, int percent)
        {
            ScanEvent ev = new ScanEvent();
            ev.Kind = ScanEventKind.Phase;
            ev.Phase = name;
            ev.PhaseIndex = phaseIndex;
            ev.Completed = completed;
            ev.Total = total;
            ev.OverallPercent = percent;
            ev.DevicesFound = latest.Count;
            ev.TargetDisplay = target.Display;
            SafeEmit(ev);
        }

        private async Task DiscoverHostsAsync(ArpPool arpPool, int concurrency)
        {
            SemaphoreSlim gate = new SemaphoreSlim(concurrency);
            List<Task> tasks = new List<Task>();
            foreach (string ip in target.Addresses)
            {
                if (!options.IncludeLocal && ip == adapter.Ipv4) continue;
                string captured = ip;
                tasks.Add(DiscoverHostAsync(captured, gate, arpPool));
            }
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }

        private async Task DiscoverHostAsync(string ip, SemaphoreSlim gate, ArpPool arpPool)
        {
            bool entered = false;
            try
            {
                await gate.WaitAsync(ct).ConfigureAwait(false);
                entered = true;
                ct.ThrowIfCancellationRequested();
                Task<string> arpTask = arpPool.Enqueue(ip);
                Task<PingReply> pingTask = PingAsync(ip, 500);
                // Live LAN hosts answer ARP in a few milliseconds. Do not let an unresolved
                // address hold the whole sweep for the full OS ARP timeout. The wait grows for
                // large ranges where jobs have to queue behind earlier ARP attempts.
                await Task.WhenAny(arpTask, Task.Delay(arpWaitMs, ct)).ConfigureAwait(false);
                string mac = (arpTask.IsCompleted && !arpTask.IsFaulted && !arpTask.IsCanceled) ? (arpTask.Result ?? "") : "";
                PingReply reply = await pingTask.ConfigureAwait(false);
                bool pingOk = reply != null && reply.Status == IPStatus.Success;
                if (mac.Length == 0 && arpTask.IsCompleted && !arpTask.IsFaulted && !arpTask.IsCanceled)
                    mac = arpTask.Result ?? "";
                if (mac.Length == 0 && !pingOk) return;
                if (netutil_is_multicast(mac)) mac = "";
                if (ct.IsCancellationRequested) return;

                DeviceInfo device = new DeviceInfo();
                device.IP = ip;
                device.MAC = NetUtil.NormalizeMac(mac);
                device.IsLocal = ip == adapter.Ipv4;
                device.IsGateway = ip == adapter.Gateway;
                device.FirstSeen = DateTime.Now;
                device.LastSeen = device.FirstSeen;
                if (pingOk)
                {
                    device.LatencyMs = reply.RoundtripTime;
                    try { if (reply.Options != null) device.TTL = reply.Options.Ttl; } catch { }
                    device.AddSource("ICMP");
                }
                if (!string.IsNullOrEmpty(device.MAC)) device.AddSource("ARP");
                if (device.IsLocal) device.AddSource("This PC");
                if (string.IsNullOrEmpty(device.MAC) && device.IsLocal) device.MAC = NetUtil.NormalizeMac(adapter.Mac);
                DeviceClassifier.Apply(device);
                devices[ip] = device;
                Publish(device, ScanEventKind.DeviceFound, "Discovering live hosts", "");
            }
            catch (OperationCanceledException)
            {
                // The scan was stopped while this host was queued.
            }
            catch
            {
                // Individual host failures are normal.
            }
            finally
            {
                if (entered)
                {
                    gate.Release();
                    int done = Interlocked.Increment(ref hostDone);
                    if (!ct.IsCancellationRequested)
                    {
                        ScanEvent ev = new ScanEvent();
                        ev.Kind = ScanEventKind.HostProgress;
                        ev.Phase = "Discovering live hosts";
                        ev.Completed = done;
                        ev.Total = hostTotal;
                        ev.IP = ip;
                        ev.DevicesFound = latest.Count;
                        ev.OverallPercent = hostTotal > 0 ? (int)Math.Min(DiscoveryPercent, done * (double)DiscoveryPercent / hostTotal) : DiscoveryPercent;
                        SafeEmit(ev);
                    }
                }
            }
        }

        private static bool netutil_is_multicast(string mac)
        {
            return !string.IsNullOrEmpty(mac) && NetUtil.IsMulticastMac(mac);
        }

        private static string ArpLookup(string ip)
        {
            try
            {
                byte[] mac = new byte[6];
                uint length = 6;
                // SendARP wants the address in network byte order (the value stored in an in_addr).
                uint dest = BitConverter.ToUInt32(IPAddress.Parse(ip).GetAddressBytes(), 0);
                int result = Native.SendARP(dest, 0, mac, ref length);
                if (result != 0 || length < 6) return "";
                bool allZero = true;
                for (int i = 0; i < 6; i++) if (mac[i] != 0) { allZero = false; break; }
                if (allZero) return "";
                return NetUtil.MacFromBytes(mac);
            }
            catch
            {
                return "";
            }
        }

        private static async Task<PingReply> PingAsync(string ip, int timeoutMs)
        {
            try
            {
                using (Ping ping = new Ping())
                {
                    Task<PingReply> task = ping.SendPingAsync(ip, timeoutMs);
                    Task delay = Task.Delay(timeoutMs + 300);
                    Task done = await Task.WhenAny(task, delay).ConfigureAwait(false);
                    if (done != task)
                    {
                        Observe(task);
                        return null;
                    }
                    return await task.ConfigureAwait(false);
                }
            }
            catch
            {
                return null;
            }
        }

        private DeviceInfo CreateLocalDevice()
        {
            DeviceInfo device = new DeviceInfo();
            device.IP = adapter.Ipv4;
            device.MAC = NetUtil.NormalizeMac(adapter.Mac);
            device.IsLocal = true;
            device.IsGateway = adapter.Ipv4 == adapter.Gateway;
            device.FirstSeen = DateTime.Now;
            device.LastSeen = device.FirstSeen;
            device.AddSource("This PC");
            if (!string.IsNullOrEmpty(device.MAC)) device.AddSource("ARP");
            DeviceClassifier.Apply(device);
            return device;
        }

        private async Task<string> ResolveDnsAsync(string ip, int timeoutMs)
        {
            try
            {
                Task<IPHostEntry> task = Dns.GetHostEntryAsync(ip);
                Task delay = Task.Delay(timeoutMs, ct);
                Task done = await Task.WhenAny(task, delay).ConfigureAwait(false);
                if (done != task)
                {
                    Forget(task);
                    return "";
                }
                IPHostEntry entry = await task.ConfigureAwait(false);
                if (entry == null || string.IsNullOrEmpty(entry.HostName)) return "";
                string name = entry.HostName.Trim().TrimEnd('.');
                if (name.Length == 0 || name == ip || name.Equals("localhost", StringComparison.OrdinalIgnoreCase)) return "";
                if (name.Length > 120) name = name.Substring(0, 120);
                return name;
            }
            catch
            {
                return "";
            }
        }

        private async Task EnrichAsync(DeviceInfo device, SemaphoreSlim gate)
        {
            bool entered = false;
            try
            {
                await gate.WaitAsync(ct).ConfigureAwait(false);
                entered = true;
                ct.ThrowIfCancellationRequested();
                Task<List<ServiceInfo>> portsTask = ServiceProbe.ScanAsync(device.IP, options.DeepScan, ct);
                Task<NetBiosInfo> nbTask = options.ResolveNames ? NetBiosResolver.ResolveAsync(device.IP, ct) : null;
                Task<string> dnsTask = (options.ResolveNames && !device.IsLocal) ? ResolveDnsAsync(device.IP, 1100) : null;

                if (portsTask != null)
                {
                    try
                    {
                        List<ServiceInfo> services = await portsTask.ConfigureAwait(false);
                        device.Services = services;
                        ApplyHttpBanners(device);
                    }
                    catch (OperationCanceledException) { throw; }
                    catch { }
                }
                if (nbTask != null)
                {
                    try
                    {
                        NetBiosInfo nb = await nbTask.ConfigureAwait(false);
                        if (nb != null && nb.Found)
                        {
                            if (!string.IsNullOrEmpty(nb.Name)) device.NetBiosName = nb.Name;
                            if (!string.IsNullOrEmpty(nb.Workgroup)) device.Workgroup = nb.Workgroup;
                        }
                    }
                    catch (OperationCanceledException) { throw; }
                    catch { }
                }
                if (dnsTask != null)
                {
                    string host = await dnsTask.ConfigureAwait(false);
                    if (!string.IsNullOrEmpty(host) && device.Hostname.Length == 0) device.Hostname = host;
                }
                if (device.IsLocal && device.Hostname.Length == 0) device.Hostname = Environment.MachineName;
                DeviceClassifier.Apply(device);
                Publish(device, ScanEventKind.DeviceUpdated, "Fingerprinting devices", "");
            }
            catch (OperationCanceledException)
            {
                // Cancellation is handled by the caller.
            }
            catch
            {
                // Keep whatever was learned before the failure.
            }
            finally
            {
                if (entered)
                {
                    gate.Release();
                    int done = Interlocked.Increment(ref enriched);
                    ScanEvent ev = new ScanEvent();
                    ev.Kind = ScanEventKind.HostProgress;
                    ev.Phase = "Fingerprinting devices";
                    ev.Completed = done;
                    ev.Total = enrichTotal;
                    ev.IP = device.IP;
                    ev.DevicesFound = latest.Count;
                    ev.OverallPercent = enrichTotal > 0 ? DiscoveryPercent + (int)Math.Min(100 - DiscoveryPercent, done * (double)(100 - DiscoveryPercent) / enrichTotal) : 100;
                    SafeEmit(ev);
                }
            }
        }

        private static void ApplyHttpBanners(DeviceInfo device)
        {
            if (device.Services == null || device.Services.Count == 0) return;
            List<ServiceInfo> web = device.Services.Where(s => s.IsWeb).OrderBy(s => (s.Port == 80 || s.Port == 443 || s.Port == 5000 || s.Port == 8080) ? 0 : 1).ThenBy(s => s.Port).ToList();
            foreach (ServiceInfo svc in web)
            {
                if (device.HttpTitle.Length == 0 && !string.IsNullOrEmpty(svc.Title)) device.HttpTitle = svc.Title;
                if (device.HttpServer.Length == 0 && !string.IsNullOrEmpty(svc.Banner)) device.HttpServer = svc.Banner;
                if (device.HttpTitle.Length > 0 && device.HttpServer.Length > 0) break;
            }
        }

        private void ApplySsdp(SsdpResult result)
        {
            foreach (KeyValuePair<string, DeviceInfo> pair in devices)
            {
                UpnpDeviceInfo info;
                if (!result.ByIp.TryGetValue(pair.Key, out info)) continue;
                DeviceInfo device = pair.Value;
                if (device.UpnpFriendlyName.Length == 0) device.UpnpFriendlyName = info.FriendlyName;
                if (device.UpnpManufacturer.Length == 0) device.UpnpManufacturer = info.Manufacturer;
                if (device.UpnpModel.Length == 0) device.UpnpModel = info.ModelName;
                if (device.UpnpModelNumber.Length == 0) device.UpnpModelNumber = info.ModelNumber;
                if (device.UpnpDeviceType.Length == 0) device.UpnpDeviceType = info.DeviceType;
                if (device.UpnpPresentationUrl.Length == 0) device.UpnpPresentationUrl = info.PresentationUrl;
                if (device.UpnpServer.Length == 0) device.UpnpServer = info.Server;
                device.AddSource("UPnP");
                try
                {
                    Uri uri;
                    if (!string.IsNullOrEmpty(info.Location) && Uri.TryCreate(info.Location, UriKind.Absolute, out uri) && uri.Port > 0 && uri.Port <= 65535)
                    {
                        bool exists = device.Services.Any(s => s.Port == uri.Port);
                        if (!exists)
                        {
                            ServiceInfo svc = new ServiceInfo();
                            svc.Port = uri.Port;
                            svc.Protocol = "upnp";
                            svc.Name = "UPnP description";
                            device.UpsertService(svc);
                        }
                    }
                    if (!string.IsNullOrEmpty(device.UpnpPresentationUrl))
                    {
                        Uri pres;
                        if (Uri.TryCreate(new Uri(info.Location), device.UpnpPresentationUrl, out pres) && pres.Port > 0)
                        {
                            ServiceInfo existing = device.Services.FirstOrDefault(s => s.Port == pres.Port && s.Protocol == "tcp");
                            if (existing != null && !existing.IsWeb && (pres.Scheme == "http" || pres.Scheme == "https") && PortCatalog.IsWebPort(existing.Port))
                            {
                                existing.IsWeb = true;
                                existing.Scheme = pres.Scheme;
                            }
                        }
                    }
                }
                catch { }
            }
        }

        private void ApplyMdns(MdnsResult result)
        {
            foreach (KeyValuePair<string, string> pair in result.NamesByIp)
            {
                DeviceInfo device;
                if (devices.TryGetValue(pair.Key, out device))
                {
                    if (device.MdnsName.Length == 0) device.MdnsName = pair.Value;
                    device.MdnsResponder = true;
                    device.AddSource("mDNS");
                }
            }
            foreach (KeyValuePair<string, string> pair in result.FriendlyByIp)
            {
                DeviceInfo device;
                if (devices.TryGetValue(pair.Key, out device))
                {
                    if (device.MdnsFriendlyName.Length == 0) device.MdnsFriendlyName = pair.Value;
                    device.MdnsResponder = true;
                    device.AddSource("mDNS");
                }
            }
            foreach (KeyValuePair<string, string> pair in result.ModelByIp)
            {
                DeviceInfo device;
                if (devices.TryGetValue(pair.Key, out device) && device.MdnsModel.Length == 0) device.MdnsModel = pair.Value;
            }
            foreach (MdnsServiceRecord rec in result.Services)
            {
                DeviceInfo device;
                if (!devices.TryGetValue(rec.IP, out device)) continue;
                if (device.MdnsName.Length == 0 && !string.IsNullOrEmpty(rec.Host)) device.MdnsName = rec.Host;
                if (device.MdnsFriendlyName.Length == 0 && !string.IsNullOrEmpty(rec.FriendlyName)) device.MdnsFriendlyName = rec.FriendlyName;
                if (device.MdnsModel.Length == 0 && !string.IsNullOrEmpty(rec.Model)) device.MdnsModel = rec.Model;
                if (!device.MdnsServiceTypes.Contains(rec.ServiceType)) device.MdnsServiceTypes.Add(rec.ServiceType);
                device.AddSource("mDNS");
                device.MdnsResponder = true;
                if (!device.Services.Any(s => s.Port == rec.Port) && ShouldAddMdnsService(rec.ServiceType, rec.Port))
                {
                    ServiceInfo svc = new ServiceInfo();
                    svc.Port = rec.Port;
                    svc.Protocol = "mdns";
                    svc.Name = rec.ServiceName;
                    device.UpsertService(svc);
                }
            }
        }

        private static bool ShouldAddMdnsService(string serviceType, int port)
        {
            if (port <= 0 || port > 65535) return false;
            if (serviceType == "_http._tcp.local" || serviceType == "_https._tcp.local")
                return PortCatalog.IsWebPort(port);
            if (PortCatalog.IsWebPort(port) || port >= 1024) return true;
            return port == 22 || port == 139 || port == 445 || port == 548 || port == 554 || port == 631;
        }
    }
}

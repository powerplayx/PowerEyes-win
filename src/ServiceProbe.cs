using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace PowerEyes
{
    internal static class PortCatalog
    {
        public static readonly int[] QuickPorts = new int[]
        {
            22, 53, 80, 139, 443, 445, 554, 631, 3389, 5000, 8008, 8009, 8080, 9100, 62078
        };

        public static readonly int[] DeepPorts = new int[]
        {
            21, 22, 23, 25, 53, 80, 81, 110, 135, 139, 143, 443, 445, 515, 548, 554, 587, 631, 993, 995,
            1883, 3389, 5000, 5001, 5357, 5555, 5900, 62078, 7676, 8000, 8001, 8008, 8009, 8080, 8081,
            8443, 8883, 8888, 9100, 32400
        };

        private static readonly HashSet<int> BannerPorts = new HashSet<int>(new int[] { 21, 22, 25, 110, 143, 587 });

        public static bool HasLineBanner(int port)
        {
            return BannerPorts.Contains(port);
        }

        public static bool IsWebPort(int port)
        {
            switch (port)
            {
                case 80: case 81: case 443: case 5000: case 5001: case 8000: case 8001: case 8008:
                case 8080: case 8081: case 8443: case 8888: case 32400:
                    return true;
                default:
                    return false;
            }
        }

        public static bool IsHttpsPort(int port)
        {
            return port == 443 || port == 5001 || port == 8443;
        }

        public static string Name(int port)
        {
            switch (port)
            {
                case 21: return "FTP";
                case 22: return "SSH";
                case 23: return "Telnet";
                case 25: return "SMTP";
                case 53: return "DNS";
                case 80: return "HTTP";
                case 81: return "HTTP (alt)";
                case 110: return "POP3";
                case 135: return "MS RPC";
                case 139: return "NetBIOS";
                case 143: return "IMAP";
                case 443: return "HTTPS";
                case 445: return "SMB";
                case 515: return "LPD printing";
                case 548: return "AFP";
                case 554: return "RTSP";
                case 587: return "SMTP submission";
                case 631: return "IPP printing";
                case 993: return "IMAPS";
                case 995: return "POP3S";
                case 1883: return "MQTT";
                case 3389: return "Remote Desktop";
                case 5000: return "HTTP (UPnP)";
                case 5001: return "HTTPS (alt)";
                case 5357: return "WSD";
                case 5555: return "ADB (Android)";
                case 5900: return "VNC";
                case 62078: return "Apple Lockdown";
                case 7676: return "Samsung UPnP";
                case 8000: return "HTTP (alt)";
                case 8001: return "HTTP (alt)";
                case 8008: return "Chromecast HTTP";
                case 8009: return "Chromecast";
                case 8080: return "HTTP (proxy)";
                case 8081: return "HTTP (alt)";
                case 8443: return "HTTPS (alt)";
                case 8883: return "MQTT over TLS";
                case 8888: return "HTTP (alt)";
                case 9100: return "RAW printing";
                case 32400: return "Plex Media Server";
                default: return "TCP";
            }
        }
    }

    internal static class ServiceProbe
    {
        private static readonly Regex TitleRegex = new Regex(@"<title[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);
        private static readonly Regex TagRegex = new Regex(@"<[^>]+>", RegexOptions.Singleline | RegexOptions.Compiled);
        private static readonly Regex SpaceRegex = new Regex(@"\s+", RegexOptions.Compiled);

        private static void Observe(Task task)
        {
            if (task == null) return;
            task.ContinueWith(t => { if (t.IsFaulted) { Exception ignored = t.Exception; } }, TaskScheduler.Default);
        }

        public static async Task<List<ServiceInfo>> ScanAsync(string ip, bool deep, CancellationToken ct)
        {
            int[] ports = deep ? PortCatalog.DeepPorts : PortCatalog.QuickPorts;
            int timeout = deep ? 420 : 300;
            SemaphoreSlim gate = new SemaphoreSlim(16);
            List<Task<ServiceInfo>> tasks = new List<Task<ServiceInfo>>();
            foreach (int port in ports)
            {
                int captured = port;
                tasks.Add(Task.Run(async () =>
                {
                    await gate.WaitAsync(ct).ConfigureAwait(false);
                    try
                    {
                        ct.ThrowIfCancellationRequested();
                        bool open = await TryConnectAsync(ip, captured, timeout, ct).ConfigureAwait(false);
                        if (!open) return null;
                        ServiceInfo svc = new ServiceInfo();
                        svc.Port = captured;
                        svc.Name = PortCatalog.Name(captured);
                        svc.IsWeb = PortCatalog.IsWebPort(captured);
                        svc.Scheme = PortCatalog.IsHttpsPort(captured) ? "https" : "http";
                        return svc;
                    }
                    finally
                    {
                        gate.Release();
                    }
                }, ct));
            }
            ServiceInfo[] found = await Task.WhenAll(tasks).ConfigureAwait(false);
            List<ServiceInfo> services = found.Where(s => s != null).OrderBy(s => s.Port).ToList();
            if (services.Count == 0) return services;

            List<Task> probes = new List<Task>();
            foreach (ServiceInfo svc in services)
            {
                ServiceInfo captured = svc;
                if (captured.IsWeb)
                {
                    probes.Add(Task.Run(async () =>
                    {
                        try { await GrabHttpAsync(ip, captured, ct).ConfigureAwait(false); }
                        catch { }
                    }, ct));
                }
                else if (deep && PortCatalog.HasLineBanner(captured.Port))
                {
                    probes.Add(Task.Run(async () =>
                    {
                        try { await GrabLineBannerAsync(ip, captured, ct).ConfigureAwait(false); }
                        catch { }
                    }, ct));
                }
            }
            if (probes.Count > 0)
            {
                try { await Task.WhenAll(probes).ConfigureAwait(false); }
                catch (OperationCanceledException) { throw; }
                catch { }
            }
            return services;
        }

        public static async Task<bool> TryConnectAsync(string ip, int port, int timeoutMs, CancellationToken ct)
        {
            TcpClient client = new TcpClient();
            try
            {
                Task connect = client.ConnectAsync(ip, port);
                Task delay = Task.Delay(timeoutMs, ct);
                Task done = await Task.WhenAny(connect, delay).ConfigureAwait(false);
                if (done == connect)
                {
                    await connect.ConfigureAwait(false);
                    bool connected = client.Connected;
                    try { client.Close(); } catch { }
                    return connected;
                }
                ct.ThrowIfCancellationRequested();
                try { client.Close(); } catch { }
                Observe(connect);
                return false;
            }
            catch (OperationCanceledException)
            {
                try { client.Close(); } catch { }
                throw;
            }
            catch
            {
                try { client.Close(); } catch { }
                return false;
            }
        }

        private static async Task<bool> ConnectClientAsync(TcpClient client, string ip, int port, int timeoutMs, CancellationToken ct)
        {
            Task connect = client.ConnectAsync(ip, port);
            Task delay = Task.Delay(timeoutMs, ct);
            Task done = await Task.WhenAny(connect, delay).ConfigureAwait(false);
            if (done != connect)
            {
                ct.ThrowIfCancellationRequested();
                Observe(connect);
                return false;
            }
            await connect.ConfigureAwait(false);
            return client.Connected;
        }

        private static async Task GrabHttpAsync(string ip, ServiceInfo svc, CancellationToken ct)
        {
            using (TcpClient client = new TcpClient())
            {
                bool connected = false;
                try { connected = await ConnectClientAsync(client, ip, svc.Port, 1300, ct).ConfigureAwait(false); }
                catch (OperationCanceledException) { throw; }
                catch { return; }
                if (!connected) return;
                using (NetworkStream ns = client.GetStream())
                {
                    Stream stream = ns;
                    SslStream ssl = null;
                    if (svc.Scheme == "https")
                    {
                        ssl = new SslStream(ns, false, delegate { return true; });
                        try
                        {
                            Task auth = ssl.AuthenticateAsClientAsync(ip, null, SslProtocols.Tls12 | SslProtocols.Tls11 | SslProtocols.Tls, false);
                            Task delay = Task.Delay(1500, ct);
                            Task done = await Task.WhenAny(auth, delay).ConfigureAwait(false);
                            if (done != auth)
                            {
                                Observe(auth);
                                ct.ThrowIfCancellationRequested();
                                return;
                            }
                            await auth.ConfigureAwait(false);
                        }
                        catch (OperationCanceledException) { return; }
                        catch
                        {
                            return;
                        }
                        stream = ssl;
                    }
                    string request = "GET / HTTP/1.1\r\nHost: " + ip + (svc.Port == 80 || svc.Port == 443 ? "" : ":" + svc.Port) +
                                     "\r\nUser-Agent: Mozilla/5.0 (PowerEyes LAN Scanner)\r\nAccept: text/html,application/xhtml+xml,*/*\r\nAccept-Encoding: identity\r\nConnection: close\r\n\r\n";
                    byte[] req = Encoding.ASCII.GetBytes(request);
                    try
                    {
                        Task write = stream.WriteAsync(req, 0, req.Length);
                        if (await Task.WhenAny(write, Task.Delay(1000, ct)).ConfigureAwait(false) != write)
                        {
                            Observe(write);
                            ct.ThrowIfCancellationRequested();
                            return;
                        }
                        await write.ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) { return; }
                    catch { return; }

                    byte[] buffer = new byte[4096];
                    MemoryStream collected = new MemoryStream();
                    int total = 0;
                    while (total < 32768)
                    {
                        Task<int> readTask = stream.ReadAsync(buffer, 0, buffer.Length);
                        Task delay = Task.Delay(1300, ct);
                        Task done = await Task.WhenAny(readTask, delay).ConfigureAwait(false);
                        if (done != readTask)
                        {
                            Observe(readTask);
                            ct.ThrowIfCancellationRequested();
                            break;
                        }
                        int read;
                        try { read = await readTask.ConfigureAwait(false); }
                        catch { break; }
                        if (read <= 0) break;
                        collected.Write(buffer, 0, read);
                        total += read;
                    }
                    if (total == 0) return;
                    string text = Encoding.UTF8.GetString(collected.ToArray());
                    ParseHttp(text, svc);
                    if (ssl != null) { try { ssl.Dispose(); } catch { } }
                }
            }
        }

        private static void ParseHttp(string text, ServiceInfo svc)
        {
            int headerEnd = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
            string headers = headerEnd >= 0 ? text.Substring(0, headerEnd) : text;
            string body = headerEnd >= 0 ? text.Substring(headerEnd + 4) : "";
            if (!headers.StartsWith("HTTP/", StringComparison.OrdinalIgnoreCase)) return;
            string[] lines = headers.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 1; i < lines.Length; i++)
            {
                int colon = lines[i].IndexOf(':');
                if (colon <= 0) continue;
                string key = lines[i].Substring(0, colon).Trim();
                if (key.Equals("Server", StringComparison.OrdinalIgnoreCase))
                {
                    string value = lines[i].Substring(colon + 1).Trim();
                    if (value.Length > 80) value = value.Substring(0, 80);
                    svc.Banner = value;
                    break;
                }
            }
            Match m = TitleRegex.Match(body);
            if (m.Success)
            {
                string title = m.Groups[1].Value;
                title = TagRegex.Replace(title, " ");
                title = System.Net.WebUtility.HtmlDecode(title);
                title = SpaceRegex.Replace(title, " ").Trim();
                if (title.Length > 90) title = title.Substring(0, 90).TrimEnd() + "\u2026";
                svc.Title = title;
            }
        }

        private static async Task GrabLineBannerAsync(string ip, ServiceInfo svc, CancellationToken ct)
        {
            using (TcpClient client = new TcpClient())
            {
                bool connected = false;
                try { connected = await ConnectClientAsync(client, ip, svc.Port, 1000, ct).ConfigureAwait(false); }
                catch (OperationCanceledException) { throw; }
                catch { return; }
                if (!connected) return;
                try
                {
                    NetworkStream stream = client.GetStream();
                    byte[] buffer = new byte[512];
                    Task<int> readTask = stream.ReadAsync(buffer, 0, buffer.Length);
                    Task delay = Task.Delay(750, ct);
                    Task done = await Task.WhenAny(readTask, delay).ConfigureAwait(false);
                    if (done != readTask)
                    {
                        Observe(readTask);
                        ct.ThrowIfCancellationRequested();
                        return;
                    }
                    int read = await readTask.ConfigureAwait(false);
                    if (read <= 0) return;
                    string value = Encoding.ASCII.GetString(buffer, 0, read);
                    int nl = value.IndexOfAny(new char[] { '\r', '\n' });
                    if (nl >= 0) value = value.Substring(0, nl);
                    StringBuilder clean = new StringBuilder();
                    foreach (char c in value) if (c >= 32 && c < 127) clean.Append(c);
                    string banner = clean.ToString().Trim();
                    if (banner.Length > 100) banner = banner.Substring(0, 100);
                    if (svc.Port == 22 && banner.StartsWith("SSH-", StringComparison.OrdinalIgnoreCase))
                        svc.Name = "SSH";
                    svc.Banner = banner;
                }
                catch (OperationCanceledException) { throw; }
                catch { }
            }
        }
    }
}

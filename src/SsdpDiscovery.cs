using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;

namespace PowerEyes
{
    internal class UpnpDeviceInfo
    {
        public string IP = "";
        public string FriendlyName = "";
        public string Manufacturer = "";
        public string ModelName = "";
        public string ModelNumber = "";
        public string DeviceType = "";
        public string PresentationUrl = "";
        public string Server = "";
        public string Location = "";
        public int Score;
    }

    internal class SsdpResult
    {
        public Dictionary<string, UpnpDeviceInfo> ByIp = new Dictionary<string, UpnpDeviceInfo>();
        public int ResponseCount;
    }

    /// <summary>SSDP / UPnP discovery: finds media renderers, routers, printers, smart TVs and their descriptions.</summary>
    internal static class SsdpDiscovery
    {
        private class SsdpResponse
        {
            public string IP = "";
            public string Location = "";
            public string Server = "";
            public string ST = "";
            public string USN = "";
        }

        public static Task<SsdpResult> DiscoverAsync(string localIp, int waitMs, CancellationToken ct)
        {
            return Task.Run(() => Discover(localIp, waitMs, ct));
        }

        private static SsdpResult Discover(string localIp, int waitMs, CancellationToken ct)
        {
            SsdpResult result = new SsdpResult();
            List<SsdpResponse> responses = new List<SsdpResponse>();
            UdpClient udp = null;
            try
            {
                udp = new UdpClient(AddressFamily.InterNetwork);
                udp.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 4);
                if (!string.IsNullOrEmpty(localIp))
                {
                    try { udp.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, IPAddress.Parse(localIp).GetAddressBytes()); }
                    catch { }
                }
                byte[] request = Encoding.ASCII.GetBytes(
                    "M-SEARCH * HTTP/1.1\r\n" +
                    "HOST: 239.255.255.250:1900\r\n" +
                    "MAN: \"ssdp:discover\"\r\n" +
                    "MX: 1\r\n" +
                    "ST: ssdp:all\r\n" +
                    "USER-AGENT: Windows/10.0 UPnP/1.1 PowerEyes/1.0\r\n\r\n");
                IPEndPoint target = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);
                try { udp.Send(request, request.Length, target); } catch { }
                Stopwatch sw = Stopwatch.StartNew();
                int resendCount = 0;
                IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                while (sw.ElapsedMilliseconds < waitMs && !ct.IsCancellationRequested)
                {
                    bool got = false;
                    while (udp.Available > 0)
                    {
                        try
                        {
                            byte[] data = udp.Receive(ref remote);
                            got = true;
                            if (data == null || data.Length == 0) continue;
                            SsdpResponse response = ParseResponse(Encoding.UTF8.GetString(data), remote.Address.ToString());
                            if (response != null)
                            {
                                if (!responses.Any(r => r.IP == response.IP && r.Location == response.Location && r.USN == response.USN && r.ST == response.ST))
                                    responses.Add(response);
                            }
                        }
                        catch
                        {
                            break;
                        }
                    }
                    if (!got) Thread.Sleep(15);
                    while (resendCount < 2 && sw.ElapsedMilliseconds > (resendCount + 1) * (waitMs / 3))
                    {
                        resendCount++;
                        try { udp.Send(request, request.Length, target); } catch { }
                    }
                }
            }
            catch
            {
                // Best-effort protocol.
            }
            finally
            {
                if (udp != null) { try { udp.Close(); } catch { } }
            }

            result.ResponseCount = responses.Count;
            if (responses.Count == 0) return result;

            // Fetch each unique description URL once (bounded), in parallel.
            Dictionary<string, string> serverByLocation = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            List<string> locations = new List<string>();
            foreach (SsdpResponse r in responses)
            {
                if (string.IsNullOrEmpty(r.Location)) continue;
                if (!r.Location.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                    !r.Location.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) continue;
                if (r.Location.Length > 512) continue;
                if (!locations.Contains(r.Location)) locations.Add(r.Location);
                if (!string.IsNullOrEmpty(r.Server) && !serverByLocation.ContainsKey(r.Location)) serverByLocation[r.Location] = r.Server;
            }
            if (locations.Count > 32) locations = locations.Take(32).ToList();

            List<Task<UpnpDeviceInfo>> tasks = new List<Task<UpnpDeviceInfo>>();
            HashSet<string> seenLocations = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (SsdpResponse response in responses)
            {
                string location = response.Location;
                if (string.IsNullOrEmpty(location) || !locations.Contains(location)) continue;
                if (!seenLocations.Add(location)) continue;
                SsdpResponse captured = response;
                tasks.Add(Task.Run(() =>
                {
                    UpnpDeviceInfo info = FetchDescription(captured.Location, ct);
                    if (info != null)
                    {
                        info.IP = captured.IP;
                        info.Location = captured.Location;
                        string server;
                        if (serverByLocation.TryGetValue(captured.Location, out server)) info.Server = server;
                        else info.Server = captured.Server;
                        info.Score = Score(info);
                    }
                    return info;
                }, ct));
            }
            try
            {
                Task.WaitAll(tasks.ToArray(), Math.Max(2200, waitMs));
            }
            catch
            {
                // Timeouts and cancellations simply leave partial UPnP data.
            }

            Dictionary<string, List<UpnpDeviceInfo>> byIp = new Dictionary<string, List<UpnpDeviceInfo>>();
            foreach (Task<UpnpDeviceInfo> t in tasks)
            {
                if (!t.IsCompleted || t.IsFaulted || t.IsCanceled) continue;
                UpnpDeviceInfo info = t.Result;
                if (info == null || string.IsNullOrEmpty(info.IP)) continue;
                List<UpnpDeviceInfo> list;
                if (!byIp.TryGetValue(info.IP, out list)) { list = new List<UpnpDeviceInfo>(); byIp[info.IP] = list; }
                if (!list.Any(x => x.Location == info.Location && x.DeviceType == info.DeviceType))
                    list.Add(info);
            }
            foreach (KeyValuePair<string, List<UpnpDeviceInfo>> pair in byIp)
            {
                List<UpnpDeviceInfo> candidates = pair.Value.OrderByDescending(x => x.Score).ToList();
                UpnpDeviceInfo best = candidates[0];
                UpnpDeviceInfo merged = new UpnpDeviceInfo
                {
                    IP = pair.Key, FriendlyName = best.FriendlyName, Manufacturer = best.Manufacturer,
                    ModelName = best.ModelName, ModelNumber = best.ModelNumber, DeviceType = best.DeviceType,
                    PresentationUrl = best.PresentationUrl, Server = best.Server, Location = best.Location, Score = best.Score
                };
                foreach (UpnpDeviceInfo other in candidates.Skip(1))
                {
                    if (merged.FriendlyName.Length == 0) merged.FriendlyName = other.FriendlyName;
                    if (merged.Manufacturer.Length == 0) merged.Manufacturer = other.Manufacturer;
                    if (merged.ModelName.Length == 0) merged.ModelName = other.ModelName;
                    if (merged.ModelNumber.Length == 0) merged.ModelNumber = other.ModelNumber;
                    if (merged.PresentationUrl.Length == 0) merged.PresentationUrl = other.PresentationUrl;
                    if (merged.Server.Length == 0) merged.Server = other.Server;
                }
                if (merged.Server.Length == 0)
                {
                    foreach (UpnpDeviceInfo other in candidates)
                        if (other.Server.Length > 0) { merged.Server = other.Server; break; }
                }
                result.ByIp[pair.Key] = merged;
            }
            return result;
        }

        private static int Score(UpnpDeviceInfo info)
        {
            int score = 0;
            if (info.FriendlyName.Length > 0) score += 3;
            if (info.Manufacturer.Length > 0) score += 2;
            if (info.ModelName.Length > 0) score += 2;
            if (info.PresentationUrl.Length > 0) score += 1;
            string all = (info.FriendlyName + " " + info.Manufacturer + " " + info.ModelName + " " + info.DeviceType + " " + info.Location).ToLowerInvariant();
            if (all.Contains("windows media player")) score -= 4;
            if (all.Contains("microsoft corporation")) score -= 2;
            if (all.Contains("internetgatewaydevice")) score += 2;
            if (all.Contains("mediarenderer")) score += 1;
            if (all.Contains("printer")) score += 2;
            if (all.Contains("remotecontrolreceiver") || all.Contains("maintvserver")) score -= 1;
            return score;
        }

        private static SsdpResponse ParseResponse(string text, string remoteIp)
        {
            if (string.IsNullOrEmpty(text) || !text.StartsWith("HTTP/", StringComparison.OrdinalIgnoreCase)) return null;
            SsdpResponse response = new SsdpResponse();
            response.IP = remoteIp;
            foreach (string line in text.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                string key = line.Substring(0, colon).Trim().ToUpperInvariant();
                string value = line.Substring(colon + 1).Trim();
                if (key == "LOCATION") response.Location = value;
                else if (key == "SERVER") response.Server = value;
                else if (key == "ST") response.ST = value;
                else if (key == "USN") response.USN = value;
            }
            if (string.IsNullOrEmpty(response.Location)) return null;
            return response;
        }

        private static UpnpDeviceInfo FetchDescription(string location, CancellationToken ct)
        {
            try
            {
                if (ct.IsCancellationRequested) return null;
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(location);
                request.Method = "GET";
                request.Proxy = null;
                request.Timeout = 1600;
                request.ReadWriteTimeout = 1600;
                request.UserAgent = "Windows/10.0 UPnP/1.1 PowerEyes/1.0";
                request.Accept = "text/xml, application/xml, */*";
                request.AutomaticDecompression = DecompressionMethods.None;
                string xml;
                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                using (Stream stream = response.GetResponseStream())
                {
                    if (stream == null) return null;
                    byte[] buffer = new byte[65536];
                    int total = 0;
                    while (total < buffer.Length)
                    {
                        int read = stream.Read(buffer, total, buffer.Length - total);
                        if (read <= 0) break;
                        total += read;
                    }
                    xml = Encoding.UTF8.GetString(buffer, 0, total);
                }
                if (string.IsNullOrEmpty(xml) || xml.IndexOf("<root", StringComparison.OrdinalIgnoreCase) < 0) return null;
                XmlDocument doc = new XmlDocument();
                doc.XmlResolver = null;
                XmlReaderSettings settings = new XmlReaderSettings();
                settings.DtdProcessing = DtdProcessing.Prohibit;
                settings.XmlResolver = null;
                settings.IgnoreComments = true;
                using (XmlReader reader = XmlReader.Create(new StringReader(xml), settings))
                    doc.Load(reader);

                UpnpDeviceInfo info = new UpnpDeviceInfo();
                info.FriendlyName = CleanName(FindText(doc, "friendlyName"));
                info.Manufacturer = FindText(doc, "manufacturer");
                info.ModelName = FindText(doc, "modelName");
                info.ModelNumber = FindText(doc, "modelNumber");
                info.DeviceType = FindText(doc, "deviceType");
                info.PresentationUrl = FindText(doc, "presentationURL");
                if (info.FriendlyName.Length == 0 && info.Manufacturer.Length == 0 && info.ModelName.Length == 0) return null;
                return info;
            }
            catch
            {
                return null;
            }
        }

        private static string FindText(XmlDocument doc, string localName)
        {
            try
            {
                XmlNodeList nodes = doc.SelectNodes("//*[local-name()='" + localName + "']");
                if (nodes == null) return "";
                foreach (XmlNode node in nodes)
                {
                    string text = (node.InnerText ?? "").Trim();
                    if (text.Length > 0) return text;
                }
            }
            catch { }
            return "";
        }

        private static string CleanName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            string s = name.Trim();
            int open = s.LastIndexOf('(');
            if (open > 0 && s.EndsWith(")", StringComparison.Ordinal))
            {
                string inside = s.Substring(open + 1, s.Length - open - 2).Trim();
                IPAddress parsed;
                if (IPAddress.TryParse(inside, out parsed)) s = s.Substring(0, open).Trim();
            }
            return s;
        }
    }
}

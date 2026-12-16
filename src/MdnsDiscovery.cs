using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PowerEyes
{
    internal class MdnsServiceRecord
    {
        public string IP = "";
        public string Instance = "";
        public string ServiceType = "";
        public string ServiceName = "";
        public string FriendlyName = "";
        public string Model = "";
        public string Host = "";
        public int Port;
    }

    internal class MdnsResult
    {
        public Dictionary<string, string> NamesByIp = new Dictionary<string, string>();
        public Dictionary<string, string> FriendlyByIp = new Dictionary<string, string>();
        public Dictionary<string, string> ModelByIp = new Dictionary<string, string>();
        public List<MdnsServiceRecord> Services = new List<MdnsServiceRecord>();
    }

    /// <summary>Multicast DNS browser for reverse host names and common LAN service types.</summary>
    internal static class MdnsDiscovery
    {
        private static readonly string[] ServiceTypes = new string[]
        {
            "_googlecast._tcp.local", "_airplay._tcp.local", "_raop._tcp.local", "_ipp._tcp.local",
            "_ipps._tcp.local", "_printer._tcp.local", "_pdl-datastream._tcp.local", "_http._tcp.local",
            "_https._tcp.local", "_workstation._tcp.local", "_smb._tcp.local", "_ssh._tcp.local",
            "_sftp-ssh._tcp.local", "_rfb._tcp.local", "_companion-link._tcp.local",
            "_spotify-connect._tcp.local", "_homekit._tcp.local", "_hap._tcp.local", "_matter._tcp.local",
            "_androidtvremote2._tcp.local", "_amzn-wplay._tcp.local", "_esphomelib._tcp.local",
            "_axis-video._tcp.local", "_rtsp._tcp.local", "_kdeconnect._udp.local", "_adb-tls-connect._tcp.local",
            "_services._dns-sd._udp.local"
        };

        public static string FriendlyServiceName(string serviceType)
        {
            switch (serviceType)
            {
                case "_googlecast._tcp.local": return "Google Cast";
                case "_airplay._tcp.local": return "AirPlay";
                case "_raop._tcp.local": return "AirPlay Audio";
                case "_ipp._tcp.local": return "IPP Printing";
                case "_ipps._tcp.local": return "IPPS Printing";
                case "_printer._tcp.local": return "LPD Printing";
                case "_pdl-datastream._tcp.local": return "RAW Printing";
                case "_http._tcp.local": return "Web Service";
                case "_https._tcp.local": return "Secure Web Service";
                case "_workstation._tcp.local": return "Workstation";
                case "_smb._tcp.local": return "SMB File Sharing";
                case "_ssh._tcp.local": return "SSH";
                case "_sftp-ssh._tcp.local": return "SFTP";
                case "_rfb._tcp.local": return "Screen Sharing";
                case "_companion-link._tcp.local": return "Apple Continuity";
                case "_spotify-connect._tcp.local": return "Spotify Connect";
                case "_homekit._tcp.local":
                case "_hap._tcp.local": return "HomeKit";
                case "_matter._tcp.local": return "Matter";
                case "_androidtvremote2._tcp.local": return "Android TV Remote";
                case "_amzn-wplay._tcp.local": return "Amazon Device";
                case "_esphomelib._tcp.local": return "ESPHome";
                case "_axis-video._tcp.local": return "Axis Camera";
                case "_rtsp._tcp.local": return "RTSP";
                case "_kdeconnect._udp.local": return "KDE Connect";
                case "_adb-tls-connect._tcp.local": return "Android Debug Bridge";
                default: return "mDNS Service";
            }
        }

        public static Task<MdnsResult> DiscoverAsync(string localIp, IList<string> deviceIps, bool browseServices, int waitMs, CancellationToken ct)
        {
            return Task.Run(() => Discover(localIp, deviceIps, browseServices, waitMs, ct));
        }

        private static MdnsResult Discover(string localIp, IList<string> deviceIps, bool browseServices, int waitMs, CancellationToken ct)
        {
            MdnsResult result = new MdnsResult();
            UdpClient udp = null;
            try
            {
                udp = new UdpClient(AddressFamily.InterNetwork);
                udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                bool bound5353 = true;
                try
                {
                    udp.Client.Bind(new IPEndPoint(IPAddress.Any, 5353));
                }
                catch
                {
                    bound5353 = false;
                    udp.Client.Bind(new IPEndPoint(IPAddress.Any, 0));
                }
                IPAddress mcast = IPAddress.Parse("224.0.0.251");
                if (!string.IsNullOrEmpty(localIp))
                {
                    try
                    {
                        IPAddress local = IPAddress.Parse(localIp);
                        udp.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastInterface, local.GetAddressBytes());
                        if (bound5353)
                            udp.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.AddMembership, new MulticastOption(mcast, local));
                    }
                    catch
                    {
                        // Keep going on the default interface.
                    }
                }

                bool sentServices = false;
                if (browseServices)
                {
                    byte[] serviceQuery = BuildQuery(ServiceTypes, 0, ServiceTypes.Length);
                    if (serviceQuery != null)
                    {
                        Send(udp, serviceQuery, mcast);
                        sentServices = true;
                    }
                }

                // Reverse PTR queries are chunked so each datagram stays comfortably under the Ethernet MTU.
                List<string> reverseNames = new List<string>();
                foreach (string ip in deviceIps)
                {
                    string rev = ReverseName(ip);
                    if (rev != null) reverseNames.Add(rev);
                }
                bool sentReverse = false;
                if (reverseNames.Count > 0)
                {
                    for (int start = 0; start < reverseNames.Count; start += 36)
                    {
                        int count = Math.Min(36, reverseNames.Count - start);
                        string[] chunk = reverseNames.GetRange(start, count).ToArray();
                        byte[] q = BuildQuery(chunk, 0, chunk.Length);
                        if (q != null) { Send(udp, q, mcast); sentReverse = true; }
                    }
                }
                if (!sentServices && !sentReverse) return result;

                List<DnsRecord> records = new List<DnsRecord>();
                Stopwatch sw = Stopwatch.StartNew();
                bool resent = false;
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
                            if (data != null && data.Length >= 12 && data.Length <= 9000)
                                ParsePacket(data, records);
                        }
                        catch
                        {
                            break;
                        }
                    }
                    if (!resent && sentServices && sw.ElapsedMilliseconds > waitMs / 2)
                    {
                        resent = true;
                        byte[] serviceQuery = BuildQuery(ServiceTypes, 0, ServiceTypes.Length);
                        if (serviceQuery != null) Send(udp, serviceQuery, mcast);
                    }
                    if (!got) Thread.Sleep(15);
                }
                BuildResult(records, deviceIps, result);
            }
            catch
            {
                // mDNS is best-effort enrichment.
            }
            finally
            {
                if (udp != null) { try { udp.Close(); } catch { } }
            }
            return result;
        }

        private static void Send(UdpClient udp, byte[] packet, IPAddress mcast)
        {
            try { udp.Send(packet, packet.Length, new IPEndPoint(mcast, 5353)); }
            catch { }
        }

        private static string ReverseName(string ip)
        {
            IPAddress addr;
            if (string.IsNullOrEmpty(ip) || !IPAddress.TryParse(ip, out addr) || addr.AddressFamily != AddressFamily.InterNetwork) return null;
            byte[] b = addr.GetAddressBytes();
            return b[3] + "." + b[2] + "." + b[1] + "." + b[0] + ".in-addr.arpa";
        }

        private static byte[] BuildQuery(string[] names, int start, int count)
        {
            try
            {
                List<byte> bytes = new List<byte>(512);
                bytes.Add(0); bytes.Add(0); // transaction id
                bytes.Add(0); bytes.Add(0); // flags (standard query)
                bytes.Add((byte)(count >> 8)); bytes.Add((byte)(count & 0xFF));
                for (int i = 0; i < 6; i++) bytes.Add(0); // AN, NS, AR counts
                for (int i = 0; i < count; i++)
                {
                    string name = names[start + i];
                    foreach (string label in name.Trim('.').Split('.'))
                    {
                        byte[] lb = Encoding.UTF8.GetBytes(label);
                        if (lb.Length > 63) return null;
                        bytes.Add((byte)lb.Length);
                        bytes.AddRange(lb);
                    }
                    bytes.Add(0);
                    bytes.Add(0); bytes.Add(12);       // QTYPE = PTR
                    bytes.Add(0x80); bytes.Add(0x01);    // QU + IN: ask for unicast replies
                }
                return bytes.ToArray();
            }
            catch
            {
                return null;
            }
        }

        private static void BuildResult(List<DnsRecord> records, IList<string> deviceIps, MdnsResult result)
        {
            Dictionary<string, string> aRecords = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, DnsRecord> srvRecords = new Dictionary<string, DnsRecord>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, Dictionary<string, string>> txtRecords = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            List<DnsRecord> ptrRecords = new List<DnsRecord>();

            foreach (DnsRecord r in records)
            {
                if (r.Type == 1 && !string.IsNullOrEmpty(r.A)) aRecords[Normalize(r.Owner)] = r.A;
                else if (r.Type == 12) ptrRecords.Add(r);
                else if (r.Type == 33 && !string.IsNullOrEmpty(r.Target)) srvRecords[Normalize(r.Owner)] = r;
                else if (r.Type == 16)
                {
                    string owner = Normalize(r.Owner);
                    Dictionary<string, string> values;
                    if (!txtRecords.TryGetValue(owner, out values))
                    {
                        values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        txtRecords[owner] = values;
                    }
                    ParseTxt(r.Text, values);
                }
            }

            HashSet<string> wantedReverse = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> reverseToIp = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string ip in deviceIps)
            {
                string rev = ReverseName(ip);
                if (rev != null) { wantedReverse.Add(rev); reverseToIp[rev] = ip; }
            }

            // Reverse PTR answers give us "<host>.local" for a known LAN address.
            foreach (DnsRecord ptr in ptrRecords)
            {
                string owner = Normalize(ptr.Owner);
                string ip;
                if (wantedReverse.Contains(owner) && reverseToIp.TryGetValue(owner, out ip))
                {
                    string name = CleanHost(ptr.Target);
                    if (name.Length > 0 && !result.NamesByIp.ContainsKey(ip)) result.NamesByIp[ip] = name;
                }
            }

            HashSet<string> serviceTypeSet = new HashSet<string>(ServiceTypes, StringComparer.OrdinalIgnoreCase);
            foreach (DnsRecord ptr in ptrRecords)
            {
                string owner = Normalize(ptr.Owner);
                if (!serviceTypeSet.Contains(owner) || owner == "_services._dns-sd._udp.local") continue;
                string instance = ptr.Target ?? "";
                if (instance.Length == 0) continue;
                DnsRecord srv;
                if (!srvRecords.TryGetValue(Normalize(instance), out srv)) continue;
                string targetHost = srv.Target ?? "";
                string ipAddress;
                if (!aRecords.TryGetValue(Normalize(targetHost), out ipAddress)) continue;
                Dictionary<string, string> txt = null;
                txtRecords.TryGetValue(Normalize(instance), out txt);

                MdnsServiceRecord rec = new MdnsServiceRecord();
                rec.IP = ipAddress;
                rec.Instance = instance;
                rec.ServiceType = owner;
                rec.ServiceName = FriendlyServiceName(owner);
                rec.Host = CleanHost(targetHost);
                rec.Port = srv.Port;
                rec.FriendlyName = GetTxt(txt, "fn");
                if (rec.FriendlyName.Length == 0) rec.FriendlyName = GetTxt(txt, "n");
                rec.FriendlyName = CleanFriendly(rec.FriendlyName);
                if (rec.FriendlyName.Length == 0)
                {
                    string suffix = "." + owner;
                    string instanceName = instance;
                    int at = instanceName.IndexOf(suffix, StringComparison.OrdinalIgnoreCase);
                    if (at > 0) instanceName = instanceName.Substring(0, at);
                    rec.FriendlyName = instanceName.Trim().TrimEnd('.');
                }
                rec.Model = GetTxt(txt, "md");
                if (rec.Port <= 0 || rec.Port > 65535) continue;

                // Avoid duplicate PTR answers for the same service instance.
                if (!result.Services.Any(x => string.Equals(x.Instance, rec.Instance, StringComparison.OrdinalIgnoreCase) &&
                                              string.Equals(x.ServiceType, rec.ServiceType, StringComparison.OrdinalIgnoreCase)))
                    result.Services.Add(rec);

                if (!string.IsNullOrEmpty(rec.Host))
                {
                    string existing;
                    if (!result.NamesByIp.TryGetValue(rec.IP, out existing))
                        result.NamesByIp[rec.IP] = rec.Host;
                }
                if (rec.FriendlyName.Length > 0 && !result.FriendlyByIp.ContainsKey(rec.IP))
                    result.FriendlyByIp[rec.IP] = rec.FriendlyName;
                if (rec.Model.Length > 0 && !result.ModelByIp.ContainsKey(rec.IP))
                    result.ModelByIp[rec.IP] = rec.Model;
            }
        }

        private static string Normalize(string name)
        {
            return (name ?? "").Trim().TrimEnd('.').ToLowerInvariant();
        }

        private static string CleanHost(string name)
        {
            string s = (name ?? "").Trim().TrimEnd('.');
            if (s.EndsWith(".local", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 6);
            if (s.StartsWith("_")) return "";
            return s;
        }

        private static string CleanFriendly(string name)
        {
            string s = (name ?? "").Trim();
            int paren = s.LastIndexOf(" (", StringComparison.Ordinal);
            if (s.EndsWith(")", StringComparison.Ordinal) && paren > 0)
            {
                string inside = s.Substring(paren + 2, s.Length - paren - 3).Trim();
                IPAddress tmp;
                if (IPAddress.TryParse(inside, out tmp)) s = s.Substring(0, paren).Trim();
            }
            return s;
        }

        private static string GetTxt(Dictionary<string, string> txt, string key)
        {
            if (txt == null) return "";
            string v;
            return txt.TryGetValue(key, out v) ? (v ?? "") : "";
        }

        private static void ParseTxt(string text, Dictionary<string, string> values)
        {
            if (string.IsNullOrEmpty(text)) return;
            foreach (string part in text.Split('|'))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                string k = part.Substring(0, eq).Trim();
                string v = part.Substring(eq + 1).Trim();
                if (k.Length > 0) values[k] = v;
            }
        }

        private class DnsRecord
        {
            public string Owner = "";
            public int Type;
            public int Class;
            public uint Ttl;
            public string Target = "";
            public string Text = "";
            public int Port;
            public string A = "";
        }

        private static void ParsePacket(byte[] data, List<DnsRecord> records)
        {
            try
            {
                if (data.Length < 12) return;
                int flags = (data[2] << 8) | data[3];
                if ((flags & 0x8000) == 0) return; // only responses
                int qd = (data[4] << 8) | data[5];
                int an = (data[6] << 8) | data[7];
                int ns = (data[8] << 8) | data[9];
                int ar = (data[10] << 8) | data[11];
                int off = 12;
                for (int i = 0; i < qd; i++)
                {
                    string qname;
                    if (!ReadName(data, ref off, out qname)) return;
                    off += 4;
                }
                int total = an + ns + ar;
                for (int i = 0; i < total; i++)
                {
                    string owner;
                    if (!ReadName(data, ref off, out owner)) return;
                    if (off + 10 > data.Length) return;
                    int type = (data[off] << 8) | data[off + 1];
                    int cls = (data[off + 2] << 8) | data[off + 3];
                    uint ttl = ((uint)data[off + 4] << 24) | ((uint)data[off + 5] << 16) | ((uint)data[off + 6] << 8) | data[off + 7];
                    int rdLen = (data[off + 8] << 8) | data[off + 9];
                    int rdata = off + 10;
                    int next = rdata + rdLen;
                    if (next > data.Length) return;
                    DnsRecord rec = new DnsRecord();
                    rec.Owner = owner;
                    rec.Type = type;
                    rec.Class = cls;
                    rec.Ttl = ttl;
                    int ptrPos = rdata;
                    if (type == 12)
                    {
                        string target;
                        if (ReadName(data, ref ptrPos, out target)) rec.Target = target;
                    }
                    else if (type == 33 && rdLen >= 6)
                    {
                        rec.Port = (data[rdata + 4] << 8) | data[rdata + 5];
                        int tpos = rdata + 6;
                        string target;
                        if (ReadName(data, ref tpos, out target)) rec.Target = target;
                    }
                    else if (type == 16)
                    {
                        StringBuilder sb = new StringBuilder();
                        int pos = rdata;
                        while (pos < next)
                        {
                            int len = data[pos++];
                            if (len <= 0 || pos + len > next) break;
                            if (sb.Length > 0) sb.Append('|');
                            sb.Append(Encoding.UTF8.GetString(data, pos, len));
                            pos += len;
                        }
                        rec.Text = sb.ToString();
                    }
                    else if (type == 1 && rdLen == 4)
                    {
                        rec.A = data[rdata] + "." + data[rdata + 1] + "." + data[rdata + 2] + "." + data[rdata + 3];
                    }
                    else
                    {
                        off = next;
                        continue;
                    }
                    records.Add(rec);
                    off = next;
                }
            }
            catch
            {
                // Ignore malformed datagrams.
            }
        }

        private static bool ReadName(byte[] data, ref int off, out string name)
        {
            name = "";
            List<string> labels = new List<string>();
            int pos = off;
            int next = -1;
            int jumps = 0;
            try
            {
                while (pos < data.Length && jumps < 32)
                {
                    byte len = data[pos];
                    if (len == 0)
                    {
                        pos++;
                        if (next < 0) next = pos;
                        off = next;
                        name = string.Join(".", labels.ToArray());
                        return true;
                    }
                    if ((len & 0xC0) == 0xC0)
                    {
                        if (pos + 1 >= data.Length) return false;
                        int ptr = ((len & 0x3F) << 8) | data[pos + 1];
                        if (next < 0) next = pos + 2;
                        if (ptr >= data.Length || ptr == pos) return false;
                        pos = ptr;
                        jumps++;
                        continue;
                    }
                    if ((len & 0xC0) != 0) return false;
                    pos++;
                    if (pos + len > data.Length) return false;
                    labels.Add(Encoding.UTF8.GetString(data, pos, len));
                    pos += len;
                }
            }
            catch
            {
                return false;
            }
            return false;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace PowerEyes
{
    public static class NetUtil
    {
        public static uint ToUInt(IPAddress ip)
        {
            byte[] b = ip.GetAddressBytes();
            return ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
        }

        public static IPAddress FromUInt(uint value)
        {
            return new IPAddress(new byte[] { (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value });
        }

        public static uint ToUInt(string ip)
        {
            IPAddress addr;
            if (!IPAddress.TryParse(ip, out addr)) return 0;
            return ToUInt(addr);
        }

        public static string FromUIntString(uint value)
        {
            return FromUInt(value).ToString();
        }

        public static long ToLong(string ip)
        {
            IPAddress addr;
            if (ip == null || !IPAddress.TryParse(ip, out addr)) return 0;
            return ToUInt(addr);
        }

        public static string MacFromBytes(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 6) return "";
            return string.Format("{0:X2}:{1:X2}:{2:X2}:{3:X2}:{4:X2}:{5:X2}",
                bytes[0], bytes[1], bytes[2], bytes[3], bytes[4], bytes[5]);
        }

        public static string NormalizeMac(string mac)
        {
            if (string.IsNullOrEmpty(mac)) return "";
            string hex = new string(mac.ToUpperInvariant().Where(Uri.IsHexDigit).ToArray());
            if (hex.Length != 12) return mac.ToUpperInvariant();
            return hex.Substring(0, 2) + ":" + hex.Substring(2, 2) + ":" + hex.Substring(4, 2) + ":" +
                   hex.Substring(6, 2) + ":" + hex.Substring(8, 2) + ":" + hex.Substring(10, 2);
        }

        public static bool IsLocallyAdministered(string mac)
        {
            if (string.IsNullOrEmpty(mac) || mac.Length < 2) return false;
            string first = mac.Substring(0, 2);
            int value;
            if (!int.TryParse(first, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out value))
                return false;
            return (value & 0x02) != 0;
        }

        public static bool IsMulticastMac(string mac)
        {
            if (string.IsNullOrEmpty(mac) || mac.Length < 2) return false;
            int value;
            if (!int.TryParse(mac.Substring(0, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out value))
                return false;
            return (value & 0x01) != 0;
        }

        public static int PrefixFromMask(IPAddress mask)
        {
            if (mask == null) return 24;
            byte[] b = mask.GetAddressBytes();
            int bits = 0;
            foreach (byte x in b)
            {
                int v = x;
                while (v != 0)
                {
                    bits += v & 1;
                    v >>= 1;
                }
            }
            return bits;
        }

        public static int PrefixToMaskInt(int prefix)
        {
            if (prefix <= 0) return 0;
            if (prefix >= 32) return unchecked((int)0xFFFFFFFF);
            return unchecked((int)(0xFFFFFFFFu << (32 - prefix)));
        }
    }

    public class NetworkAdapterInfo
    {
        public string Id;
        public string Name;
        public string Description;
        public string Ipv4;
        public int PrefixLength;
        public string Mask;
        public string Gateway;
        public string Mac;
        public string TypeLabel;
        public bool IsWireless;
        public bool IsUp;
        public long SpeedMbps;

        public string Cidr
        {
            get
            {
                uint ip = NetUtil.ToUInt(Ipv4);
                uint mask = (uint)NetUtil.PrefixToMaskInt(PrefixLength);
                return NetUtil.FromUIntString(ip & mask) + "/" + PrefixLength;
            }
        }

        public string Label
        {
            get { return Name + "  \u00b7  " + Ipv4 + "/" + PrefixLength; }
        }

        public override string ToString()
        {
            return Label;
        }
    }

    public class ServiceInfo
    {
        public int Port;
        public string Protocol = "tcp";
        public string Name = "";
        public string Banner = "";
        public string Title = "";
        public bool IsWeb;
        public string Scheme = "http";

        public ServiceInfo Clone()
        {
            return new ServiceInfo
            {
                Port = Port, Protocol = Protocol, Name = Name, Banner = Banner,
                Title = Title, IsWeb = IsWeb, Scheme = Scheme
            };
        }

        public string Url(string ip)
        {
            bool defaultPort = (Scheme == "https" && Port == 443) || (Scheme == "http" && Port == 80);
            return Scheme + "://" + ip + (defaultPort ? "" : ":" + Port) + "/";
        }
    }

    public class DeviceInfo
    {
        public string IP = "";
        public string MAC = "";
        public string Vendor = "";
        public string Hostname = "";
        public string NetBiosName = "";
        public string Workgroup = "";
        public string MdnsName = "";
        public string MdnsFriendlyName = "";
        public string MdnsModel = "";
        public string UpnpFriendlyName = "";
        public string UpnpManufacturer = "";
        public string UpnpModel = "";
        public string UpnpModelNumber = "";
        public string UpnpDeviceType = "";
        public string UpnpPresentationUrl = "";
        public string UpnpServer = "";
        public string HttpTitle = "";
        public string HttpServer = "";
        public string SnmpDescr = "";
        public string SnmpName = "";
        public int TTL = -1;
        public long LatencyMs = -1;
        public bool IsGateway;
        public bool IsLocal;
        public bool IsOnline = true;
        public bool RandomizedMac;
        public bool MdnsResponder;
        public string Name = "";
        public string DeviceType = "Unknown Device";
        public string Category = "Other";
        public string OS = "";
        public List<ServiceInfo> Services = new List<ServiceInfo>();
        public List<string> MdnsServiceTypes = new List<string>();
        public List<string> Sources = new List<string>();
        public DateTime FirstSeen;
        public DateTime LastSeen;

        public DeviceInfo Clone()
        {
            DeviceInfo d = (DeviceInfo)MemberwiseClone();
            d.Services = new List<ServiceInfo>();
            foreach (ServiceInfo s in Services) d.Services.Add(s.Clone());
            d.MdnsServiceTypes = new List<string>(MdnsServiceTypes);
            d.Sources = new List<string>(Sources);
            return d;
        }

        public string BestHostName
        {
            get
            {
                if (!string.IsNullOrEmpty(Hostname)) return Hostname;
                if (!string.IsNullOrEmpty(NetBiosName)) return NetBiosName;
                if (!string.IsNullOrEmpty(MdnsName)) return MdnsName;
                if (!string.IsNullOrEmpty(UpnpFriendlyName)) return UpnpFriendlyName;
                return "";
            }
        }

        public int OpenTcpPortCount
        {
            get { return Services.Count(s => s.Protocol == "tcp" || s.Protocol == "upnp"); }
        }

        public bool HasWebInterface
        {
            get { return Services.Any(s => s.IsWeb); }
        }

        public ServiceInfo PrimaryWebService
        {
            get
            {
                ServiceInfo first = Services.Where(s => s.IsWeb).OrderBy(s => s.Port == 80 || s.Port == 443 || s.Port == 5000 || s.Port == 8080 ? 0 : 1).ThenBy(s => s.Port).FirstOrDefault();
                return first;
            }
        }

        public string AddressText
        {
            get { return IsGateway ? "Gateway" : (IsLocal ? "This PC" : ""); }
        }

        public string Subtitle
        {
            get
            {
                List<string> parts = new List<string>();
                if (IsLocal) parts.Add("This PC");
                else if (IsGateway) parts.Add("Gateway");
                if (!string.IsNullOrEmpty(Vendor)) parts.Add(Vendor);
                else if (RandomizedMac) parts.Add("Randomized MAC");
                if (parts.Count == 0) parts.Add("Unknown vendor");
                return string.Join("  \u00b7  ", parts);
            }
        }

        public void AddSource(string source)
        {
            if (!string.IsNullOrEmpty(source) && !Sources.Contains(source)) Sources.Add(source);
        }

        public void UpsertService(ServiceInfo svc)
        {
            if (svc == null || svc.Port <= 0) return;
            ServiceInfo existing = Services.FirstOrDefault(s => s.Port == svc.Port && s.Protocol == svc.Protocol);
            if (existing == null)
            {
                Services.Add(svc);
                SortServices();
                return;
            }
            if (string.IsNullOrEmpty(existing.Name) && !string.IsNullOrEmpty(svc.Name)) existing.Name = svc.Name;
            if (string.IsNullOrEmpty(existing.Banner) && !string.IsNullOrEmpty(svc.Banner)) existing.Banner = svc.Banner;
            if (string.IsNullOrEmpty(existing.Title) && !string.IsNullOrEmpty(svc.Title)) existing.Title = svc.Title;
            if (!existing.IsWeb && svc.IsWeb)
            {
                existing.IsWeb = true;
                existing.Scheme = svc.Scheme;
            }
        }

        public void SortServices()
        {
            Services = Services.OrderBy(s => s.Port).ThenBy(s => s.Protocol).ToList();
        }
    }

    public class ScanOptions
    {
        public bool DeepScan = true;
        public bool ResolveNames = true;
        public bool UpnpDiscovery = true;
        public bool IncludeLocal = true;
        public int MaxHosts = 4096;
    }

    public class ScanTarget
    {
        public NetworkAdapterInfo Adapter;
        public string StartIp;
        public string EndIp;
        public string Display;
        public string RangeText;
        public List<string> Addresses = new List<string>();
        public bool IsCidr;
        public int PrefixLength;

        public int HostCount { get { return Addresses.Count; } }
    }

    public static class RangeParser
    {
        public static ScanTarget Parse(string text, NetworkAdapterInfo adapter, out string error)
        {
            error = "";
            if (adapter == null)
            {
                error = "No active network adapter.";
                return null;
            }
            string input = (text ?? "").Trim().Replace("\u2013", "-").Replace("\u2014", "-");
            if (input.Length == 0) input = adapter.Cidr;
            uint adapterIp = NetUtil.ToUInt(adapter.Ipv4);
            uint mask = (uint)NetUtil.PrefixToMaskInt(adapter.PrefixLength);
            uint network = adapterIp & mask;
            uint broadcast = network | ~mask;
            uint prefixMask = (uint)NetUtil.PrefixToMaskInt(adapter.PrefixLength);
            uint start, end;
            bool isCidr = false;
            int prefix = adapter.PrefixLength;

            try
            {
                if (input.Contains("/"))
                {
                    string[] parts = input.Split(new char[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length != 2) { error = "Use CIDR, e.g. 192.168.1.0/24."; return null; }
                    IPAddress parsedIp;
                    if (!IPAddress.TryParse(parts[0].Trim(), out parsedIp) || parsedIp.AddressFamily != AddressFamily.InterNetwork)
                    {
                        error = "That IP address is not valid.";
                        return null;
                    }
                    if (!int.TryParse(parts[1].Trim(), out prefix) || prefix < 0 || prefix > 32)
                    {
                        error = "CIDR prefix must be 0\u201332.";
                        return null;
                    }
                    if (prefix < adapter.PrefixLength)
                    {
                        error = "Stay inside " + adapter.Cidr + ".";
                        return null;
                    }
                    uint cidrMask = prefix == 0 ? 0u : (prefix >= 32 ? 0xFFFFFFFFu : (0xFFFFFFFFu << (32 - prefix)));
                    uint cidrBase = NetUtil.ToUInt(parsedIp) & cidrMask;
                    if (prefix < 31) { start = cidrBase + 1; end = (cidrBase | ~cidrMask) - 1; }
                    else if (prefix == 31) { start = cidrBase; end = cidrBase + 1; }
                    else { start = cidrBase; end = cidrBase; }
                    isCidr = true;
                    if ((start & mask) != network || (end & mask) != network || start > end)
                    {
                        if (prefix < 31) { error = "Subnet does not align with adapter."; return null; }
                    }
                }
                else if (input.Contains("-"))
                {
                    string[] parts = input.Split(new char[] { '-' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length != 2) { error = "Example range: 192.168.1.1-254."; return null; }
                    start = ParseSide(parts[0].Trim(), true, 0);
                    string right = parts[1].Trim();
                    if (!right.Contains("."))
                    {
                        if (right.Length == 0) { error = "Range end is missing."; return null; }
                        byte[] sb = NetUtil.FromUInt(start).GetAddressBytes();
                        int lastOctet;
                        if (!int.TryParse(right, out lastOctet) || lastOctet < 0 || lastOctet > 255)
                        {
                            error = "End must be an IP or 0\u2013255.";
                            return null;
                        }
                        end = NetUtil.ToUInt(new IPAddress(new byte[] { sb[0], sb[1], sb[2], (byte)lastOctet }));
                    }
                    else
                    {
                        end = ParseSide(right, false, 0);
                    }
                    if (start > end) { error = "Start must not be after end."; return null; }
                }
                else
                {
                    start = ParseSide(input, true, 0);
                    end = start;
                }
            }
            catch (FormatException ex)
            {
                error = ex.Message;
                return null;
            }

            if (start < network || end > broadcast)
            {
                error = "Enter addresses inside " + adapter.Cidr + ".";
                return null;
            }
            long count = (long)end - (long)start + 1;
            if (count > 4096)
            {
                error = "Too large \u2014 maximum 4,096 addresses.";
                return null;
            }

            ScanTarget target = new ScanTarget();
            target.Adapter = adapter;
            target.IsCidr = isCidr;
            target.PrefixLength = isCidr ? prefix : adapter.PrefixLength;
            uint first = start, last = end;
            for (uint v = first; v <= last; v++)
            {
                if (v == network && adapter.PrefixLength < 31) { if (v == last) break; continue; }
                if (v == broadcast && adapter.PrefixLength < 31) { if (v == last) break; continue; }
                if (v == 0 || v == 0xFFFFFFFFu) { if (v == last) break; continue; }
                target.Addresses.Add(NetUtil.FromUIntString(v));
                if (v == last) break;
            }
            if (target.Addresses.Count == 0)
            {
                error = "No usable hosts in that range.";
                return null;
            }
            target.StartIp = target.Addresses[0];
            target.EndIp = target.Addresses[target.Addresses.Count - 1];
            if (isCidr)
            {
                uint cidrBase = prefix < 31 ? start - 1u : start;
                uint cmask = prefix == 0 ? 0u : (prefix >= 32 ? 0xFFFFFFFFu : (0xFFFFFFFFu << (32 - prefix)));
                target.Display = NetUtil.FromUIntString(cidrBase & cmask) + "/" + prefix;
                target.RangeText = target.Display;
            }
            else if (start == end)
            {
                target.Display = NetUtil.FromUIntString(start);
                target.RangeText = target.Display;
            }
            else
            {
                target.Display = NetUtil.FromUIntString(start) + " \u2013 " + NetUtil.FromUIntString(end);
                target.RangeText = NetUtil.FromUIntString(start) + "-" + NetUtil.FromUIntString(end);
            }
            return target;
        }

        private static uint ParseSide(string text, bool firstSide, int unused)
        {
            IPAddress ip;
            if (!IPAddress.TryParse(text, out ip) || ip.AddressFamily != AddressFamily.InterNetwork)
                throw new FormatException("Enter a valid IPv4 address.");
            return NetUtil.ToUInt(ip);
        }
    }

    public enum ScanEventKind { Phase, HostProgress, DeviceFound, DeviceUpdated, Log, Completed }

    public class ScanEvent
    {
        public ScanEventKind Kind;
        public string IP = "";
        public DeviceInfo Device;
        public string Phase = "";
        public int PhaseIndex;
        public int Completed;
        public int Total;
        public int OverallPercent;
        public int DevicesFound;
        public int ServiceCount;
        public string Message = "";
        public bool Cancelled;
        public TimeSpan Elapsed;
        public string TargetDisplay = "";
    }

    public class ScanResult
    {
        public List<DeviceInfo> Devices = new List<DeviceInfo>();
        public TimeSpan Duration;
        public bool Cancelled;
        public int ServiceCount;
        public string TargetDisplay = "";
        public DateTime StartedAt;
        public DateTime FinishedAt;
    }
}

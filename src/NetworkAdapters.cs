using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace PowerEyes
{
    internal static class NetworkAdapters
    {
        public static List<NetworkAdapterInfo> Discover()
        {
            List<NetworkAdapterInfo> result = new List<NetworkAdapterInfo>();
            NetworkInterface[] interfaces;
            try
            {
                interfaces = NetworkInterface.GetAllNetworkInterfaces();
            }
            catch
            {
                return result;
            }
            foreach (NetworkInterface ni in interfaces)
            {
                try
                {
                    NetworkInterfaceType type = ni.NetworkInterfaceType;
                    if (type == NetworkInterfaceType.Loopback || type == NetworkInterfaceType.Tunnel) continue;
                    IPInterfaceProperties props = ni.GetIPProperties();
                    string gateway = "";
                    IPAddress gatewayAddress = props.GatewayAddresses
                        .Select(g => g.Address)
                        .FirstOrDefault(a => a != null && a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any));
                    if (gatewayAddress != null) gateway = gatewayAddress.ToString();

                    foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        if (ua.IPv4Mask == null) continue;
                        string ip = ua.Address.ToString();
                        if (ip.StartsWith("169.254.") || ip.StartsWith("127.")) continue;
                        int prefix = NetUtil.PrefixFromMask(ua.IPv4Mask);
                        if (prefix < 8 || prefix > 32) continue;

                        NetworkAdapterInfo info = new NetworkAdapterInfo();
                        info.Id = ni.Id;
                        info.Name = ni.Name;
                        info.Description = ni.Description;
                        info.Ipv4 = ip;
                        info.PrefixLength = prefix;
                        info.Mask = ua.IPv4Mask.ToString();
                        info.Gateway = gateway;
                        info.IsUp = ni.OperationalStatus == OperationalStatus.Up;
                        info.IsWireless = type == NetworkInterfaceType.Wireless80211;
                        info.TypeLabel = type == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" :
                                         (type == NetworkInterfaceType.Ethernet || type == NetworkInterfaceType.GigabitEthernet || type == NetworkInterfaceType.FastEthernetT) ? "Ethernet" : "Other";
                        try
                        {
                            PhysicalAddress pa = ni.GetPhysicalAddress();
                            info.Mac = NetUtil.MacFromBytes(pa.GetAddressBytes());
                        }
                        catch { info.Mac = ""; }
                        try
                        {
                            long speed = ni.Speed;
                            if (speed > 0) info.SpeedMbps = speed / 1000000L;
                        }
                        catch { info.SpeedMbps = 0; }
                        result.Add(info);
                        break;
                    }
                }
                catch
                {
                    // Skip adapters that cannot be queried (VPN/virtual adapters sometimes throw).
                }
            }
            return result
                .OrderByDescending(a => !string.IsNullOrEmpty(a.Gateway))
                .ThenByDescending(a => a.IsWireless)
                .ThenBy(a => a.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }
}

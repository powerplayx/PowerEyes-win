using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace PowerEyes
{
    /// <summary>Heuristic fingerprinting of a device from its names, vendor, open ports and discovery records.</summary>
    internal static class DeviceClassifier
    {
        private static readonly Regex WordTv = Rx(@"\b(smart[\s\-]?tv|google[\s\-]?tv|android[\s\-]?tv|apple[\s\-]?tv|fire[\s\-]?tv|roku|bravia|webos|tizen|smartcast|television|tv)\b");
        private static readonly Regex WordPhone = Rx(@"\b(iphone|ipad|ipod|android|galaxy|pixel|oneplus|xiaomi|redmi|oppo|vivo|huawei|honor|motorola|moto[\s\-]?g|realme|mobile|phone|tablet|smartphone)\b");
        private static readonly Regex WordPrinter = Rx(@"\b(printer|print[\s\-]?server|scanner|laserjet|officejet|deskjet|envy|pixma|ecotank|workcentre|imageclass|brother|epson|kyocera|xerox|lexmark|ricoh)\b");
        private static readonly Regex WordCamera = Rx(@"\b(ipcam|ip[\s\-]?camera|camera|cam|hikvision|dahua|reolink|axis|tapo|wyze[\s\-]?cam|arlo|eufy)\b");
        private static readonly Regex WordSpeaker = Rx(@"\b(sonos|homepod|echo|alexa|smart[\s\-]?speaker|speaker|soundbar|raop|airplay[\s\-]?audio)\b");
        private static readonly Regex WordConsole = Rx(@"\b(xbox|playstation|ps4|ps5|nintendo)\b");
        private static readonly Regex WordNas = Rx(@"\b(synology|diskstation|qnap|terramaster|readynas|unraid|truenas|my[\s\-]?cloud|nas|openmediavault|omv)\b");
        private static readonly Regex WordRouter = Rx(@"\b(router|gateway|access[\s\-]?point|wi[\s\-]?fi[\s\-]?extender|mesh|repeater|wireless[\s\-]?ap|openwrt|dd[\s\-]?wrt|pfsense|opnsense|unifi|edgerouter|airport[\s\-]?extreme)\b");
        private static readonly Regex WordIot = Rx(@"\b(esp8266|esp32|esphome|tasmota|shelly|sonoff|tuya|smart[\s\-]?plug|smart[\s\-]?bulb|smart[\s\-]?light|smart[\s\-]?home|homekit|matter|aqara|zigbee|z[\s\-]?wave|philips[\s\-]?hue|signify|hue[\s\-]?bridge|ring|nest|ecobee|thermostat|doorbell|smart[\s\-]?lock)\b");
        private static readonly Regex WordLinuxHost = Rx(@"\b(linux|ubuntu|debian|fedora|arch|cachyos|manjaro|mint|raspbian|raspberry|centos|rhel|rocky|alma|opensuse|gentoo|freebsd|pve|proxmox|unraid|truenas)\b");
        private static readonly Regex WordWindowsHost = Rx(@"\b(windows|win10|win11|winxp|win7|win8|desktop|latitude|thinkpad|optiplex|surface)\b");
        private static readonly Regex WordMac = Rx(@"\b(macbook|imac|mac[\s\-]?mini|mac[\s\-]?pro|mac[\s\-]?studio)\b");
        private static readonly Regex WordAndroid = Rx(@"\b(android|galaxy|pixel|oneplus|xiaomi|redmi|oppo|vivo|huawei|honor|motorola|moto|realme|adb)\b");
        private static readonly Regex WordMobileVendor = Rx(@"\b(honor device|huawei device|vivo mobile|oppo|oneplus|xiaomi communications|realme|meizu|motorola mobility|tcl communication|transsion|tecno|infinix|itel)\b");
        private static readonly Regex WordIos = Rx(@"\b(iphone|ipad|ipod|ios)\b");
        private static readonly Regex WordSamsung = Rx(@"\b(samsung|tizen)\b");
        private static readonly Regex WordLg = Rx(@"\b(lg|webos)\b");
        private static readonly Regex WordSony = Rx(@"\b(sony|bravia|playstation)\b");
        private static readonly Regex WordTcl = Rx(@"\b(tcl)\b");
        private static readonly Regex WordApple = Rx(@"\b(apple|macbook|imac|iphone|ipad|ipod|homepod|airplay|airport|apple[\s\-]?tv)\b");
        private static readonly Regex WordGoogle = Rx(@"\b(google|chromecast|nest|pixel|android[\s\-]?tv|google[\s\-]?tv)\b");
        private static readonly Regex WordRoku = Rx(@"\b(roku)\b");
        private static readonly Regex WordVizio = Rx(@"\b(vizio|smartcast)\b");
        private static readonly Regex WordStreaming = Rx(@"\b(chromecast|google[\s\-]?tv[\s\-]?streamer|streamer|fire[\s\-]?stick|roku[\s\-]?stick|apple[\s\-]?tv|onn[\s\-]?box|mi[\s\-]?box|android[\s\-]?tv)\b");
        private static readonly Regex WordLinuxServer = Rx(@"\b(linux|ubuntu|debian|apache|nginx|lighttpd|synology|dsm)\b");
        private static readonly Regex WordLinuxHints = Rx(@"\b(cachyos|kde[\s\-]?connect|synology|diskstation|qnap|openwrt|dd[\s\-]?wrt)\b");

        private static Regex Rx(string pattern)
        {
            return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        private static bool Has(string text, Regex regex)
        {
            return !string.IsNullOrEmpty(text) && regex.IsMatch(text);
        }

        public static void Apply(DeviceInfo d)
        {
            // Vendor from the offline IEEE table. Locally administered addresses (privacy MACs) skip the lookup.
            bool localAdmin = NetUtil.IsLocallyAdministered(d.MAC);
            d.RandomizedMac = localAdmin;
            d.Vendor = localAdmin ? "" : FriendlyVendor(VendorDatabase.Lookup(d.MAC));
            if (d.FirstSeen == default(DateTime)) d.FirstSeen = DateTime.Now;
            d.LastSeen = DateTime.Now;
            d.SortServices();
            if (d.IP == null) d.IP = "";

            CleanIdentity(d);
            d.Name = ChooseName(d);

            HashSet<int> ports = new HashSet<int>(d.Services.Where(s => s.Protocol == "tcp" || s.Protocol == "upnp").Select(s => s.Port));
            HashSet<string> mdns = new HashSet<string>(d.MdnsServiceTypes, StringComparer.OrdinalIgnoreCase);
            string hints = BuildHints(d);
            string server = (d.HttpServer + " " + d.UpnpServer + " " + d.UpnpModel + " " + d.UpnpManufacturer).ToLowerInvariant();

            bool has445 = ports.Contains(445);
            bool hasRdp = ports.Contains(3389);
            bool hasSsh = ports.Contains(22) || mdns.Contains("_ssh._tcp.local") || mdns.Contains("_sftp-ssh._tcp.local");
            bool hasSmbMdns = mdns.Contains("_smb._tcp.local") || mdns.Contains("_workstation._tcp.local");
            bool hasKde = mdns.Contains("_kdeconnect._udp.local");
            bool hasAdb = mdns.Contains("_adb-tls-connect._tcp.local");
            bool hasGoogleCast = mdns.Contains("_googlecast._tcp.local");
            bool hasAirPlay = mdns.Contains("_airplay._tcp.local") || mdns.Contains("_raop._tcp.local");
            bool hasCompanion = mdns.Contains("_companion-link._tcp.local");
            bool hasGatewayUpnp = d.UpnpDeviceType.IndexOf("InternetGatewayDevice", StringComparison.OrdinalIgnoreCase) >= 0;
            bool ttlWindows = d.TTL >= 65 && d.TTL <= 128;
            bool ttlUnix = d.TTL > 0 && d.TTL <= 64;
            bool apple = d.Vendor.IndexOf("Apple", StringComparison.OrdinalIgnoreCase) >= 0 || Has(hints, WordApple);
            bool samsung = HintContains(hints, d.Vendor, "Samsung") || Has(hints, WordSamsung);
            bool lg = d.Vendor.IndexOf("LG ", StringComparison.OrdinalIgnoreCase) >= 0 || d.Vendor.StartsWith("LG Electronics", StringComparison.OrdinalIgnoreCase) || Has(hints, WordLg);
            bool sony = d.Vendor.IndexOf("Sony", StringComparison.OrdinalIgnoreCase) >= 0 || Has(hints, WordSony);
            bool google = Has(hints, WordGoogle) || hasGoogleCast;
            bool tcl = Has(hints, WordTcl);
            bool roku = Has(hints, WordRoku);
            bool vizio = Has(hints, WordVizio);
            bool tvHint = Has(hints, WordTv) || d.UpnpDeviceType.IndexOf("dial", StringComparison.OrdinalIgnoreCase) >= 0;
            bool tvModel = highlightsTvModel(d) && (d.UpnpDeviceType.IndexOf("MediaRenderer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                     d.UpnpDeviceType.IndexOf("dial", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                     Has(hints, WordTv) || hasGoogleCast || hasAirPlay);
            bool isTv = !d.IsLocal && !d.IsGateway && (tvHint || tvModel || ((samsung || lg || sony || tcl || roku || vizio || google) && (ports.Contains(8008) || ports.Contains(8009) || hasGoogleCast || hasAirPlay)));
            bool isConsole = Has(hints, WordConsole);
            bool iosName = Has(hints, WordIos);
            bool isPhoneByType = hasAdb || Has(d.Name + " " + d.Hostname, WordPhone);
            bool isIphone = iosName || (apple && (ports.Contains(62078) || (d.RandomizedMac && hasCompanion && !has445 && !hasSsh)));
            bool computerSignals = has445 || hasRdp || hasSsh || hasKde || hasSmbMdns || Has(hints, WordWindowsHost);
            bool isPhoneGuess = d.RandomizedMac && !computerSignals && !isConsole && !isTv && !ports.Contains(9100) && !ports.Contains(631) && d.UpnpDeviceType.IndexOf("printer", StringComparison.OrdinalIgnoreCase) < 0;
            bool mobileVendor = Has(d.Vendor ?? "", WordMobileVendor);
            bool isPhone = !d.IsLocal && !d.IsGateway && (isPhoneByType || isPhoneGuess || isIphone || (mobileVendor && !computerSignals && !isConsole && !isTv));
            bool isStreaming = !isTv && (hasGoogleCast || Has(hints, WordStreaming));
            bool isGameConsole = isConsole;
            bool isSpeaker = !isTv && !isPhone && (Has(hints, WordSpeaker) || (mdns.Contains("_raop._tcp.local") && (apple || sony) && !computerSignals));
            bool isPrinter = ports.Contains(9100) || ports.Contains(515) || (ports.Contains(631) && Has(hints, WordPrinter)) ||
                             Has(hints, WordPrinter) || d.UpnpDeviceType.IndexOf("printer", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isNas = Has(hints, WordNas) || (ports.Contains(5000) && ports.Contains(5001)) || (ports.Contains(5000) && has445 && !hasKde && !hasSsh);
            bool isCamera = Has(hints, WordCamera) || mdns.Contains("_axis-video._tcp.local");
            bool isIot = Has(hints, WordIot) || ports.Contains(1883) || ports.Contains(8883) || mdns.Contains("_esphomelib._tcp.local") ||
                         mdns.Contains("_hap._tcp.local") || mdns.Contains("_homekit._tcp.local") || mdns.Contains("_matter._tcp.local");
            bool isMac = !d.IsLocal && !isPhone && !isTv && apple && !isPrinter && (Has(d.Name + " " + d.Hostname, WordMac) || hasSmbMdns || hasSsh || hasCompanion || mdns.Contains("_rfb._tcp.local") || (ports.Contains(548) && !isNas));
            bool isPhoneFinal = isPhone && !isPrinter && !isNas;
            string osHint = ((d.Hostname + " " + d.Name + " " + d.UpnpFriendlyName + " " + d.HttpTitle + " " + d.HttpServer + " " + d.SnmpDescr).ToLowerInvariant());
            bool linuxHints = Has(osHint, WordLinuxHost) || Has(server, WordLinuxServer) ||
                              Has(hints, WordLinuxHints) || hasKde || hasSmbMdns;
            bool apacheOrNginx = Regex.IsMatch(server, @"\b(apache|nginx|lighttpd)\b", RegexOptions.IgnoreCase);
            bool kde = hasKde;
            bool freebsd = osHint.Contains("freebsd");

            string os = "";
            string type = "Unknown Device";
            string category = "Other";

            if (d.IsLocal)
            {
                category = "Computers";
                type = Environment.OSVersion.Platform == PlatformID.Win32NT ? "Windows PC" : "This PC";
                os = LocalOsName();
            }
            else if (d.IsGateway || (hasGatewayUpnp && !computerSignals && !isPhone && !isTv))
            {
                category = "Network";
                type = "Router / Gateway";
                os = !string.IsNullOrEmpty(d.UpnpServer) && d.UpnpServer.IndexOf("Linux", StringComparison.OrdinalIgnoreCase) >= 0 ? "Embedded Linux" : "Network appliance firmware";
            }
            else if (isGameConsole)
            {
                category = "Media";
                type = "Game Console";
                os = consoleOs(osHint);
            }
            else if (isTv)
            {
                category = "Media";
                type = "Smart TV";
                os = TvOs(hints, server, samsung, lg, sony, google, tcl, roku, vizio);
            }
            else if (isStreaming)
            {
                category = "Media";
                type = "Streaming Device";
                os = hasGoogleCast || google ? "Google Cast / Android TV" : (roku ? "Roku OS" : (apple ? "tvOS" : "Streaming OS"));
            }
            else if (isPhoneFinal)
            {
                category = "Mobile";
                bool android = Has(hints, WordAndroid) || hasAdb || ports.Contains(5555) || mobileVendor;
                if (isIphone || (apple && !android)) { type = "iPhone / iPad"; os = "iOS / iPadOS"; }
                else if (android) { type = "Android Phone"; os = osHint.Contains("harmony") ? "HarmonyOS" : "Android"; }
                else { type = "Mobile Device"; os = "Mobile OS"; }
            }
            else if (isPrinter)
            {
                category = "Other";
                type = "Printer";
                os = "Embedded printer firmware";
            }
            else if (isNas)
            {
                category = "Computers";
                type = "NAS";
                os = hints.Contains("synology") || hints.Contains("diskstation") ? "Synology DSM (Linux)" : (hints.Contains("qnap") ? "QTS (Linux)" : "Linux / NAS firmware");
            }
            else if (isSpeaker)
            {
                category = "Media";
                type = "Smart Speaker";
                os = apple ? "audioOS" : (hints.Contains("sonos") ? "Sonos OS" : "Embedded OS");
            }
            else if (isCamera)
            {
                category = "Smart Home";
                type = "IP Camera";
                os = "Embedded camera firmware";
            }
            else if (isIot)
            {
                category = "Smart Home";
                type = "Smart Home Device";
                os = "Embedded IoT firmware";
            }
            else
            {
                int winScore = 0;
                if (hasRdp) winScore += 3;
                if (ports.Contains(135)) winScore += 2;
                if (ports.Contains(5357) || ports.Contains(5985)) winScore += 1;
                if (has445 && has2(ports, 139)) winScore += 1;
                if (has445 && ttlWindows) winScore += 1;
                if (has445 && !string.IsNullOrEmpty(d.NetBiosName)) winScore += 1;
                if (apacheOrNginx) winScore -= 2;
                if (hasSsh) winScore -= 1;
                if (kde) winScore -= 3;
                if (freebsd) winScore -= 2;
                if (Has(osHint, WordLinuxHost)) winScore -= 2;
                // Samba/Linux machines often advertise SMB; with mDNS SMB the host is almost always Unix-like.
                if (hasSmbMdns && hasSsh) winScore -= 2;
                bool windows = winScore >= 2 && !isMac && !linuxHints;
                if (windows)
                {
                    category = "Computers";
                    type = "Windows PC";
                    os = "Windows 10 / 11";
                }
                else if (isMac)
                {
                    category = "Computers";
                    type = "Mac";
                    os = "macOS";
                }
                else if (hasSsh || kde || hasSmbMdns || linuxHints || ttlUnix || apacheOrNginx)
                {
                    category = "Computers";
                    type = "Linux PC";
                    os = LinuxOs(osHint, server, freebsd, hasSsh, hints);
                }
                else if (apple)
                {
                    category = "Computers";
                    type = "Apple Device";
                    os = "Apple OS";
                }
                else if (has445)
                {
                    category = "Computers";
                    type = "File Server";
                    os = ttlWindows ? "Windows" : "File sharing appliance";
                }
                else if (IsNetworkDevice(d, hints, server, computerSignals))
                {
                    category = "Network";
                    type = "Network Device";
                    os = "Network appliance firmware";
                }
                else if (ports.Contains(80) || ports.Contains(443) || ports.Contains(8080) || ports.Contains(8443))
                {
                    category = "Network";
                    type = "Network Device";
                    os = "Embedded web interface";
                }
                else
                {
                    category = "Other";
                    type = "Unknown Device";
                    os = d.TTL > 128 ? "Network device" : "";
                }
            }

            d.Category = category;
            d.DeviceType = type;
            d.OS = os ?? "";
        }

        private static bool has2(HashSet<int> ports, int port)
        {
            return ports.Contains(port);
        }

        private static void CleanIdentity(DeviceInfo d)
        {
            if (!string.IsNullOrEmpty(d.Hostname))
            {
                string h = d.Hostname.Trim().TrimEnd('.');
                if (h.EndsWith(".local", StringComparison.OrdinalIgnoreCase)) h = h.Substring(0, h.Length - 6);
                if (h.Length > 0 && h != d.IP && !h.Equals("localhost", StringComparison.OrdinalIgnoreCase)) d.Hostname = h;
                else d.Hostname = "";
            }
            if (!string.IsNullOrEmpty(d.NetBiosName)) d.NetBiosName = d.NetBiosName.Trim();
            if (!string.IsNullOrEmpty(d.MdnsName)) d.MdnsName = d.MdnsName.Trim().TrimEnd('.');
            if (!string.IsNullOrEmpty(d.UpnpFriendlyName)) d.UpnpFriendlyName = d.UpnpFriendlyName.Trim();
            if (!string.IsNullOrEmpty(d.MdnsFriendlyName)) d.MdnsFriendlyName = d.MdnsFriendlyName.Trim();
            if (!string.IsNullOrEmpty(d.HttpTitle)) d.HttpTitle = d.HttpTitle.Trim();
            if (!string.IsNullOrEmpty(d.HttpServer)) d.HttpServer = d.HttpServer.Trim();
        }

        private static string ChooseName(DeviceInfo d)
        {
            if (d.IsLocal) return Environment.MachineName;
            if (!string.IsNullOrEmpty(d.Hostname) && d.Hostname != d.IP) return d.Hostname;
            if (!string.IsNullOrEmpty(d.NetBiosName)) return d.NetBiosName;
            if (!string.IsNullOrEmpty(d.UpnpFriendlyName)) return d.UpnpFriendlyName;
            if (!string.IsNullOrEmpty(d.MdnsFriendlyName)) return d.MdnsFriendlyName;
            if (!string.IsNullOrEmpty(d.MdnsName)) return d.MdnsName;
            return "Unknown device";
        }

        private static string BuildHints(DeviceInfo d)
        {
            return string.Join(" ", new string[]
            {
                d.Name, d.Hostname, d.NetBiosName, d.MdnsName, d.MdnsFriendlyName, d.MdnsModel,
                d.UpnpFriendlyName, d.UpnpModel, d.UpnpModelNumber, d.UpnpManufacturer, d.UpnpDeviceType, d.UpnpServer,
                d.HttpTitle, d.HttpServer, d.Vendor, d.SnmpDescr, d.SnmpName
            }).ToLowerInvariant();
        }

        private static bool HintContains(string hints, string vendor, string word)
        {
            return (vendor ?? "").IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0 || hints.IndexOf(word.ToLowerInvariant(), StringComparison.Ordinal) >= 0;
        }

        private static bool highlightsTvModel(DeviceInfo d)
        {
            string model = (d.UpnpModel + " " + d.UpnpModelNumber + " " + d.MdnsModel).ToLowerInvariant();
            if (model.Length == 0) return false;
            return Regex.IsMatch(model, @"\b(tv|smart[\s\-]?tv|television|bravia|webos|tizen|smartcast)\b");
        }

        private static string TvOs(string hints, string server, bool samsung, bool lg, bool sony, bool google, bool tcl, bool roku, bool vizio)
        {
            if (samsung) return hints.Contains("tizen") ? "Tizen (Samsung Smart TV)" : "Samsung Smart TV OS";
            if (lg) return "webOS (LG Smart TV)";
            if (roku) return "Roku OS";
            if (vizio) return "Vizio SmartCast";
            if (google || tcl || server.Contains("chromecast") || server.Contains("android")) return "Google TV / Android TV";
            if (sony) return "Android TV / Google TV";
            return "Smart TV OS";
        }

        private static string consoleOs(string hints)
        {
            if (hints.Contains("xbox")) return "Xbox system software";
            if (hints.Contains("playstation") || hints.Contains("ps4") || hints.Contains("ps5")) return "PlayStation system software";
            if (hints.Contains("nintendo") || hints.Contains("switch")) return "Nintendo Switch OS";
            return "Console firmware";
        }

        private static string LinuxOs(string hints, string server, bool freebsd, bool hasSsh, string fullHints)
        {
            if (freebsd) return "FreeBSD";
            string s = hints + " " + server;
            if (s.Contains("ubuntu")) return "Ubuntu Linux";
            if (s.Contains("raspbian") || s.Contains("raspberry")) return "Raspberry Pi OS";
            if (s.Contains("debian")) return "Debian Linux";
            if (s.Contains("cachyos")) return "Arch Linux (CachyOS)";
            if (s.Contains("manjaro")) return "Manjaro Linux";
            if (s.Contains("arch")) return "Arch Linux";
            if (s.Contains("fedora")) return "Fedora Linux";
            if (s.Contains("linux mint") || s.Contains("linuxmint")) return "Linux Mint";
            if (s.Contains("centos")) return "CentOS Linux";
            if (s.Contains("rocky")) return "Rocky Linux";
            if (s.Contains("alma")) return "AlmaLinux";
            if (s.Contains("opensuse") || s.Contains("suse")) return "openSUSE";
            if (fullHints.Contains("cachyos")) return "Arch Linux (CachyOS)";
            return "Linux / Unix";
        }

        private static bool IsNetworkDevice(DeviceInfo d, string hints, string server, bool computerSignals)
        {
            string vendor = (d.Vendor ?? "").ToLowerInvariant();
            string[] networkVendors = new string[]
            {
                "tp-link", "netgear", "d-link", "ubiquiti", "mikrotik", "cisco", "aruba", "ruckus", "zyxel",
                "juniper", "fortinet", "netcomm", "tenda", "mercusys", "keenetic", "fritz", "avm", "actiontec",
                "calix", "adtran", "raisecom", "fiberhome", "zte", "nokia", "cambium", "extreme networks", "netonix"
            };
            if (networkVendors.Any(v => vendor.Contains(v))) return !computerSignals;
            if (Has(hints, WordRouter)) return !computerSignals;
            if (d.UpnpDeviceType.IndexOf("WANDevice", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static string FriendlyVendor(string vendor)
        {
            if (string.IsNullOrEmpty(vendor)) return "";
            bool hasLower = false;
            foreach (char c in vendor) if (char.IsLower(c)) { hasLower = true; break; }
            if (hasLower) return vendor;
            string lower = vendor.ToLowerInvariant();
            return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(lower);
        }

        public static string LocalOsName()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (key != null)
                    {
                        object productObj = key.GetValue("ProductName");
                        object buildObj = key.GetValue("CurrentBuildNumber");
                        object displayObj = key.GetValue("DisplayVersion");
                        string product = productObj != null ? productObj.ToString() : "Windows";
                        int build = 0;
                        if (buildObj != null) int.TryParse(buildObj.ToString(), out build);
                        if (build >= 22000) product = product.Replace("Windows 10", "Windows 11");
                        string display = displayObj != null ? displayObj.ToString() : "";
                        return (product + (display.Length > 0 ? " " + display : "") + (build > 0 ? " \u00b7 build " + build : "")).Trim();
                    }
                }
            }
            catch { }
            return "Windows";
        }
    }
}

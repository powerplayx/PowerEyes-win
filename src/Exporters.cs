using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;

namespace PowerEyes
{
    internal static partial class Exporters
    {
        private static string Stamp(DateTime time)
        {
            return time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }

        private static string Iso(DateTime time)
        {
            return time.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
        }

        private static string ServicesSummary(DeviceInfo d)
        {
            return string.Join("; ", d.Services.OrderBy(s => s.Port).Select(s =>
            {
                string extra = !string.IsNullOrEmpty(s.Title) ? " \u2014 " + s.Title : (!string.IsNullOrEmpty(s.Banner) ? " \u2014 " + s.Banner : "");
                return s.Port + "/" + s.Protocol + " " + s.Name + extra;
            }).ToArray());
        }

        public static string BuildPlainText(DeviceInfo d)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(d.Name);
            sb.AppendLine(new string('-', Math.Min(48, Math.Max(8, d.Name.Length))));
            sb.AppendLine("IP address:   " + d.IP);
            sb.AppendLine("Device type:  " + d.DeviceType + " (" + d.Category + ")");
            sb.AppendLine("MAC address:  " + (string.IsNullOrEmpty(d.MAC) ? "Unknown" : d.MAC));
            sb.AppendLine("Vendor:       " + (string.IsNullOrEmpty(d.Vendor) ? (d.RandomizedMac ? "Private / locally administered MAC" : "Unknown") : d.Vendor));
            sb.AppendLine("Hostname:     " + (string.IsNullOrEmpty(d.BestHostName) ? "Unknown" : d.BestHostName));
            if (!string.IsNullOrEmpty(d.NetBiosName)) sb.AppendLine("NetBIOS name: " + d.NetBiosName + (string.IsNullOrEmpty(d.Workgroup) ? "" : " (workgroup " + d.Workgroup + ")"));
            if (!string.IsNullOrEmpty(d.MdnsName)) sb.AppendLine("mDNS name:    " + d.MdnsName);
            sb.AppendLine("Operating sys:" + " " + (string.IsNullOrEmpty(d.OS) ? "Not identified" : d.OS));
            sb.AppendLine("Response:     " + (d.LatencyMs >= 0 ? d.LatencyMs + " ms" : "ARP only (no ICMP reply)") + (d.TTL > 0 ? ", TTL " + d.TTL : ""));
            sb.AppendLine("First seen:   " + Stamp(d.FirstSeen));
            sb.AppendLine("Last seen:    " + Stamp(d.LastSeen));
            sb.AppendLine("Sources:      " + string.Join(", ", d.Sources.ToArray()));
            if (!string.IsNullOrEmpty(d.UpnpFriendlyName) || !string.IsNullOrEmpty(d.UpnpModel) || !string.IsNullOrEmpty(d.UpnpManufacturer))
            {
                sb.AppendLine();
                sb.AppendLine("UPnP / device description");
                if (!string.IsNullOrEmpty(d.UpnpFriendlyName)) sb.AppendLine("  Name:         " + d.UpnpFriendlyName);
                if (!string.IsNullOrEmpty(d.UpnpManufacturer)) sb.AppendLine("  Manufacturer: " + d.UpnpManufacturer);
                if (!string.IsNullOrEmpty(d.UpnpModel)) sb.AppendLine("  Model:        " + d.UpnpModel + (string.IsNullOrEmpty(d.UpnpModelNumber) ? "" : " (" + d.UpnpModelNumber + ")"));
                if (!string.IsNullOrEmpty(d.UpnpDeviceType)) sb.AppendLine("  Type:         " + d.UpnpDeviceType);
                if (!string.IsNullOrEmpty(d.UpnpServer)) sb.AppendLine("  Server:       " + d.UpnpServer);
            }
            if (!string.IsNullOrEmpty(d.MdnsFriendlyName) || !string.IsNullOrEmpty(d.MdnsModel) || d.MdnsServiceTypes.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("mDNS / Bonjour");
                if (!string.IsNullOrEmpty(d.MdnsFriendlyName)) sb.AppendLine("  Name:     " + d.MdnsFriendlyName);
                if (!string.IsNullOrEmpty(d.MdnsModel)) sb.AppendLine("  Model:    " + d.MdnsModel);
                if (d.MdnsServiceTypes.Count > 0) sb.AppendLine("  Services: " + string.Join(", ", d.MdnsServiceTypes.ToArray()));
            }
            if (!string.IsNullOrEmpty(d.HttpTitle) || !string.IsNullOrEmpty(d.HttpServer))
            {
                sb.AppendLine();
                sb.AppendLine("Web interface");
                if (!string.IsNullOrEmpty(d.HttpTitle)) sb.AppendLine("  Title:  " + d.HttpTitle);
                if (!string.IsNullOrEmpty(d.HttpServer)) sb.AppendLine("  Server: " + d.HttpServer);
            }
            sb.AppendLine();
            sb.AppendLine("Open services (" + d.Services.Count + ")");
            if (d.Services.Count == 0) sb.AppendLine("  None detected");
            foreach (ServiceInfo s in d.Services)
            {
                string extra = !string.IsNullOrEmpty(s.Title) ? " \u2014 " + s.Title : (!string.IsNullOrEmpty(s.Banner) ? " \u2014 " + s.Banner : "");
                sb.AppendLine("  " + s.Port + "/" + s.Protocol + "  " + s.Name + extra);
            }
            return sb.ToString().TrimEnd();
        }

        public static string BuildPlainTextSummary(IEnumerable<DeviceInfo> devices)
        {
            StringBuilder sb = new StringBuilder();
            List<DeviceInfo> list = devices.ToList();
            sb.AppendLine("IP".PadRight(16) + "TYPE".PadRight(20) + "NAME".PadRight(30) + "SERVICES");
            foreach (DeviceInfo d in list)
            {
                sb.AppendLine(d.IP.PadRight(16) + (d.DeviceType ?? "").PadRight(20) + (d.Name ?? "").PadRight(30) +
                    string.Join(",", d.Services.Select(s => s.Port.ToString(CultureInfo.InvariantCulture)).Distinct().ToArray()));
            }
            if (list.Count == 0) sb.AppendLine("No devices were discovered.");
            return sb.ToString().TrimEnd();
        }

        public static string BuildCsv(IEnumerable<DeviceInfo> devices)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("IP Address,Name,Device Type,Category,Status,Hostname,NetBIOS Name,Workgroup,mDNS Name,MAC Address,Vendor,Private MAC,Operating System,Latency (ms),TTL,Open TCP Ports,Open Services,UPnP Name,UPnP Manufacturer,UPnP Model,UPnP Device Type,HTTP Title,HTTP Server,This PC,Gateway,First Seen,Last Seen,Sources");
            foreach (DeviceInfo d in devices)
            {
                List<string> row = new List<string>();
                row.Add(d.IP);
                row.Add(d.Name);
                row.Add(d.DeviceType);
                row.Add(d.Category);
                row.Add(d.IsOnline ? "Online" : "Offline");
                row.Add(d.BestHostName);
                row.Add(d.NetBiosName);
                row.Add(d.Workgroup);
                row.Add(d.MdnsName);
                row.Add(d.MAC);
                row.Add(d.Vendor);
                row.Add(d.RandomizedMac ? "Yes" : "No");
                row.Add(d.OS);
                row.Add(d.LatencyMs >= 0 ? d.LatencyMs.ToString(CultureInfo.InvariantCulture) : "");
                row.Add(d.TTL > 0 ? d.TTL.ToString(CultureInfo.InvariantCulture) : "");
                row.Add(string.Join(" ", d.Services.Where(s => s.Protocol == "tcp").OrderBy(s => s.Port).Select(s => s.Port.ToString(CultureInfo.InvariantCulture)).Distinct().ToArray()));
                row.Add(ServicesSummary(d));
                row.Add(d.UpnpFriendlyName);
                row.Add(d.UpnpManufacturer);
                row.Add(d.UpnpModel);
                row.Add(d.UpnpDeviceType);
                row.Add(d.HttpTitle);
                row.Add(d.HttpServer);
                row.Add(d.IsLocal ? "Yes" : "No");
                row.Add(d.IsGateway ? "Yes" : "No");
                row.Add(Stamp(d.FirstSeen));
                row.Add(Stamp(d.LastSeen));
                row.Add(string.Join(" + ", d.Sources.ToArray()));
                sb.AppendLine(string.Join(",", row.Select(CsvField).ToArray()));
            }
            return sb.ToString();
        }

        private static string CsvField(string value)
        {
            value = value ?? "";
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }

        public static string BuildJson(IEnumerable<DeviceInfo> devices, string targetDisplay, DateTime generatedAt)
        {
            List<DeviceInfo> list = devices.ToList();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine("  \"application\": \"PowerEyes\",");
            sb.AppendLine("  \"version\": \"" + AppVersion + "\",");
            sb.AppendLine("  \"build\": " + BuildNumber + ",");
            sb.AppendLine("  \"generatedAt\": \"" + Iso(generatedAt) + "\",");
            sb.AppendLine("  \"scanRange\": " + JsonString(targetDisplay ?? "") + ",");
            sb.AppendLine("  \"deviceCount\": " + list.Count + ",");
            sb.AppendLine("  \"serviceCount\": " + list.Sum(d => d.Services.Count) + ",");
            sb.AppendLine("  \"devices\": [");
            for (int i = 0; i < list.Count; i++)
            {
                DeviceInfo d = list[i];
                sb.AppendLine("    {");
                sb.AppendLine("      \"ip\": " + JsonString(d.IP) + ",");
                sb.AppendLine("      \"name\": " + JsonString(d.Name) + ",");
                sb.AppendLine("      \"deviceType\": " + JsonString(d.DeviceType) + ",");
                sb.AppendLine("      \"category\": " + JsonString(d.Category) + ",");
                sb.AppendLine("      \"online\": " + (d.IsOnline ? "true" : "false") + ",");
                sb.AppendLine("      \"hostname\": " + JsonString(d.BestHostName) + ",");
                sb.AppendLine("      \"netbiosName\": " + JsonString(d.NetBiosName) + ",");
                sb.AppendLine("      \"workgroup\": " + JsonString(d.Workgroup) + ",");
                sb.AppendLine("      \"mdnsName\": " + JsonString(d.MdnsName) + ",");
                sb.AppendLine("      \"mac\": " + JsonString(d.MAC) + ",");
                sb.AppendLine("      \"vendor\": " + JsonString(d.Vendor) + ",");
                sb.AppendLine("      \"privateMac\": " + (d.RandomizedMac ? "true" : "false") + ",");
                sb.AppendLine("      \"operatingSystem\": " + JsonString(d.OS) + ",");
                sb.AppendLine("      \"latencyMs\": " + (d.LatencyMs >= 0 ? d.LatencyMs.ToString(CultureInfo.InvariantCulture) : "null") + ",");
                sb.AppendLine("      \"ttl\": " + (d.TTL > 0 ? d.TTL.ToString(CultureInfo.InvariantCulture) : "null") + ",");
                sb.AppendLine("      \"isThisPc\": " + (d.IsLocal ? "true" : "false") + ",");
                sb.AppendLine("      \"isGateway\": " + (d.IsGateway ? "true" : "false") + ",");
                sb.AppendLine("      \"firstSeen\": \"" + Iso(d.FirstSeen) + "\",");
                sb.AppendLine("      \"lastSeen\": \"" + Iso(d.LastSeen) + "\",");
                sb.AppendLine("      \"sources\": [" + string.Join(", ", d.Sources.Select(JsonString).ToArray()) + "],");
                sb.AppendLine("      \"mdnsServiceTypes\": [" + string.Join(", ", d.MdnsServiceTypes.Select(JsonString).ToArray()) + "],");
                sb.AppendLine("      \"upnp\": {");
                sb.AppendLine("        \"friendlyName\": " + JsonString(d.UpnpFriendlyName) + ",");
                sb.AppendLine("        \"manufacturer\": " + JsonString(d.UpnpManufacturer) + ",");
                sb.AppendLine("        \"modelName\": " + JsonString(d.UpnpModel) + ",");
                sb.AppendLine("        \"modelNumber\": " + JsonString(d.UpnpModelNumber) + ",");
                sb.AppendLine("        \"deviceType\": " + JsonString(d.UpnpDeviceType) + ",");
                sb.AppendLine("        \"server\": " + JsonString(d.UpnpServer));
                sb.AppendLine("      },");
                sb.AppendLine("      \"http\": {");
                sb.AppendLine("        \"title\": " + JsonString(d.HttpTitle) + ",");
                sb.AppendLine("        \"server\": " + JsonString(d.HttpServer));
                sb.AppendLine("      },");
                sb.AppendLine("      \"services\": [");
                for (int j = 0; j < d.Services.Count; j++)
                {
                    ServiceInfo s = d.Services[j];
                    sb.Append("        { \"port\": " + s.Port + ", \"protocol\": " + JsonString(s.Protocol) + ", \"name\": " + JsonString(s.Name) +
                              ", \"banner\": " + JsonString(s.Banner) + ", \"title\": " + JsonString(s.Title) + ", \"web\": " + (s.IsWeb ? "true" : "false") + " }");
                    sb.AppendLine(j < d.Services.Count - 1 ? "," : "");
                }
                sb.AppendLine("      ]");
                sb.AppendLine("    }" + (i < list.Count - 1 ? "," : ""));
            }
            sb.AppendLine("  ]");
            sb.AppendLine("}");
            return sb.ToString();
        }

        private static string JsonString(string value)
        {
            if (value == null) return "null";
            StringBuilder sb = new StringBuilder(value.Length + 2);
            sb.Append('"');
            foreach (char c in value)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        public static string BuildHtml(IEnumerable<DeviceInfo> devices, string targetDisplay, DateTime generatedAt, TimeSpan duration)
        {
            List<DeviceInfo> list = devices.ToList();
            int serviceCount = list.Sum(d => d.Services.Count);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
            sb.AppendLine("<title>PowerEyes Network Inventory</title>");
            sb.AppendLine("<style>");
            sb.AppendLine(":root{--bg:#080d15;--panel:#0e1725;--panel2:#111d2f;--line:#1d2c41;--text:#e8f1fb;--dim:#8fa3bd;--accent:#30e3c5;--blue:#3aa8ff;}");
            sb.AppendLine("*{box-sizing:border-box}body{margin:0;background:radial-gradient(1200px 600px at 15% -10%,#10243a 0%,transparent 60%),var(--bg);color:var(--text);font-family:'Segoe UI',system-ui,-apple-system,sans-serif;line-height:1.5}");
            sb.AppendLine(".wrap{max-width:1400px;margin:0 auto;padding:38px 28px 60px}");
            sb.AppendLine(".top{display:flex;align-items:center;gap:18px;margin-bottom:26px}.logo{width:58px;height:58px;border-radius:16px;background:linear-gradient(135deg,#0d1a2d,#122a44);border:1px solid #2d5775;display:flex;align-items:center;justify-content:center}");
            sb.AppendLine(".logo svg{width:38px;height:38px}h1{font-size:30px;margin:0;letter-spacing:-.5px;font-weight:650}h1 span{color:var(--accent)}.sub{color:var(--dim);font-size:13px;margin-top:3px}");
            sb.AppendLine(".meta{margin-left:auto;text-align:right;color:var(--dim);font-size:12.5px}.meta b{color:var(--text);font-weight:600}");
            sb.AppendLine(".cards{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:14px;margin-bottom:22px}.card{background:linear-gradient(180deg,var(--panel2),var(--panel));border:1px solid var(--line);border-radius:15px;padding:17px 19px}");
            sb.AppendLine(".card .k{font-size:11px;text-transform:uppercase;letter-spacing:1.2px;color:var(--dim);font-weight:600}.card .v{font-size:27px;font-weight:650;margin-top:5px;letter-spacing:-.5px}.card .v small{font-size:13px;color:var(--dim);font-weight:500;letter-spacing:0}");
            sb.AppendLine(".tablewrap{background:var(--panel);border:1px solid var(--line);border-radius:17px;overflow:hidden}table{width:100%;border-collapse:collapse;font-size:13px}th{text-align:left;padding:13px 15px;color:#93a9c4;font-size:10.5px;letter-spacing:1.1px;text-transform:uppercase;background:#0c1523;border-bottom:1px solid var(--line);white-space:nowrap}");
            sb.AppendLine("td{padding:14px 15px;border-bottom:1px solid #16233a;vertical-align:top}tr:last-child td{border-bottom:none}tr:hover td{background:#101c2e}.dev{font-weight:650;font-size:13.5px}.small{color:var(--dim);font-size:11.5px;margin-top:2px}.mono{font-family:Consolas,'SFMono-Regular',monospace;font-size:12px}");
            sb.AppendLine(".pill{display:inline-block;padding:3px 9px;border-radius:20px;font-size:11px;font-weight:600;border:1px solid rgba(255,255,255,.13);white-space:nowrap}.svc{display:inline-block;background:#0b1626;border:1px solid #1e3350;border-radius:7px;padding:2px 7px;margin:1px 3px 1px 0;font-size:11px;color:#c4d5e9;white-space:nowrap}.svc b{color:var(--accent);font-family:Consolas,monospace;font-weight:600}.tag{display:inline-block;padding:1px 7px;border-radius:5px;background:rgba(48,227,197,.1);color:var(--accent);font-size:10.5px;font-weight:600;margin-right:4px}");
            sb.AppendLine(".foot{margin-top:22px;color:#667b95;font-size:11.5px;display:flex;justify-content:space-between;gap:20px;flex-wrap:wrap}.banner{padding:15px 19px;border-radius:14px;background:rgba(48,227,197,.06);border:1px solid rgba(48,227,197,.2);color:#b9e9e0;font-size:12.5px;margin-bottom:20px}");
            sb.AppendLine("@media(max-width:900px){.cards{grid-template-columns:repeat(2,1fr)}.tablewrap{overflow-x:auto}.meta{display:none}}@media print{body{background:#fff;color:#111}.wrap{padding:10px}.tablewrap,.card{background:#fff;border-color:#ddd}th{background:#f2f2f2;color:#333}td{border-color:#eee}}");
            sb.AppendLine("</style></head><body><div class=\"wrap\">");
            sb.AppendLine("<div class=\"top\"><div class=\"logo\"><svg viewBox=\"0 0 48 48\" fill=\"none\"><path d=\"M5 24C11 15.5 17.5 11.5 24 11.5S37 15.5 43 24C37 32.5 30.5 36.5 24 36.5S11 32.5 5 24Z\" fill=\"#eaf7ff\"/><circle cx=\"24\" cy=\"24\" r=\"8.6\" fill=\"url(#g)\"/><circle cx=\"24\" cy=\"24\" r=\"4.2\" fill=\"#061321\"/><circle cx=\"21.2\" cy=\"21.2\" r=\"1.7\" fill=\"#fff\"/><defs><linearGradient id=\"g\" x1=\"15\" y1=\"15\" x2=\"33\" y2=\"33\"><stop stop-color=\"#31ebcd\"/><stop offset=\"1\" stop-color=\"#2b8eff\"/></linearGradient></defs></svg></div><div><h1>Power<span>Eyes</span> Network Inventory</h1><div class=\"sub\">LAN discovery report \u00b7 " + WebUtility.HtmlEncode(targetDisplay ?? "") + "</div></div>");
            sb.AppendLine("<div class=\"meta\">Generated <b>" + Stamp(generatedAt) + "</b><br>Scan time <b>" + duration.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s</b> \u00b7 PowerEyes " + AppVersion + "</div></div>");
            sb.AppendLine("<div class=\"cards\">");
            sb.AppendLine("<div class=\"card\"><div class=\"k\">Devices found</div><div class=\"v\">" + list.Count + "</div></div>");
            sb.AppendLine("<div class=\"card\"><div class=\"k\">Open services</div><div class=\"v\">" + serviceCount + "</div></div>");
            sb.AppendLine("<div class=\"card\"><div class=\"k\">Web interfaces</div><div class=\"v\">" + list.Count(d => d.HasWebInterface) + "</div></div>");
            sb.AppendLine("<div class=\"card\"><div class=\"k\">Manufacturers identified</div><div class=\"v\">" + list.Count(d => !string.IsNullOrEmpty(d.Vendor) || !string.IsNullOrEmpty(d.UpnpManufacturer)) + "</div></div>");
            sb.AppendLine("</div>");
            sb.AppendLine("<div class=\"banner\">This snapshot lists devices that responded on the local network during the scan. Services were identified from open TCP ports, UPnP descriptions, mDNS records, DNS and NetBIOS names. Only scan networks you own or are authorized to assess.</div>");
            sb.AppendLine("<div class=\"tablewrap\"><table><thead><tr><th>Device</th><th>Address</th><th>Type</th><th>Vendor / Model</th><th>Operating system</th><th>Open services</th></tr></thead><tbody>");
            foreach (DeviceInfo d in list.OrderBy(x => NetUtil.ToLong(x.IP)))
            {
                Color color = Theme.ReportCategoryColor(d.Category);
                string colorHex = string.Format("#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B);
                sb.AppendLine("<tr><td><div class=\"dev\">" + WebUtility.HtmlEncode(d.Name) + "</div><div class=\"small\">" +
                              (d.IsLocal ? "<span class=\"tag\">This PC</span>" : "") + (d.IsGateway ? "<span class=\"tag\">Gateway</span>" : "") +
                              WebUtility.HtmlEncode(string.IsNullOrEmpty(d.BestHostName) ? "" : d.BestHostName) + "</div></td>");
                sb.AppendLine("<td><div class=\"mono\">" + d.IP + "</div><div class=\"mono small\">" + WebUtility.HtmlEncode(string.IsNullOrEmpty(d.MAC) ? "\u2014" : d.MAC) + "</div></td>");
                sb.AppendLine("<td><span class=\"pill\" style=\"color:" + colorHex + ";border-color:" + colorHex + "55;background:" + colorHex + "14\">" + WebUtility.HtmlEncode(d.DeviceType) + "</span><div class=\"small\">" + WebUtility.HtmlEncode(d.Category) + "</div></td>");
                string vendor = !string.IsNullOrEmpty(d.Vendor) ? d.Vendor : (!string.IsNullOrEmpty(d.UpnpManufacturer) ? d.UpnpManufacturer + " (UPnP)" : (d.RandomizedMac ? "Private / randomized MAC" : "Unknown"));
                sb.AppendLine("<td>" + WebUtility.HtmlEncode(vendor) + (!string.IsNullOrEmpty(d.UpnpModel) || !string.IsNullOrEmpty(d.UpnpModelNumber) ? "<div class=\"small\">" + WebUtility.HtmlEncode((d.UpnpModel + " " + d.UpnpModelNumber).Trim()) + "</div>" : "") + "</td>");
                sb.AppendLine("<td>" + WebUtility.HtmlEncode(string.IsNullOrEmpty(d.OS) ? "Not identified" : d.OS) + (string.IsNullOrEmpty(d.HttpTitle) ? "" : "<div class=\"small\">" + WebUtility.HtmlEncode(d.HttpTitle) + "</div>") + "</td>");
                sb.Append("<td>");
                if (d.Services.Count == 0) sb.Append("<span class=\"small\">None detected</span>");
                foreach (ServiceInfo s in d.Services)
                {
                    string label = PortCatalog.Name(s.Port);
                    sb.Append("<span class=\"svc\"><b>" + s.Port + "</b> " + WebUtility.HtmlEncode(s.Name) + "</span>");
                }
                sb.AppendLine("</td></tr>");
            }
            sb.AppendLine("</tbody></table></div>");
            sb.AppendLine("<div class=\"foot\"><div>Generated by <b>PowerEyes " + AppVersion + "</b> \u00b7 LAN discovery for Windows</div><div>Vendor data: IEEE Registration Authority public OUI registry</div></div>");
            sb.AppendLine("</div></body></html>");
            return sb.ToString();
        }

        public static void Save(string path, IEnumerable<DeviceInfo> devices, string targetDisplay, DateTime generatedAt, TimeSpan duration)
        {
            string ext = (Path.GetExtension(path) ?? "").ToLowerInvariant();
            string content;
            Encoding encoding;
            if (ext == ".json") { content = BuildJson(devices, targetDisplay, generatedAt); encoding = new UTF8Encoding(false); }
            else if (ext == ".html" || ext == ".htm") { content = BuildHtml(devices, targetDisplay, generatedAt, duration); encoding = new UTF8Encoding(false); }
            else { content = BuildCsv(devices); encoding = new UTF8Encoding(true); }
            File.WriteAllText(path, content, encoding);
        }
    }

    internal class AppSettings
    {
        public string AdapterId = "";
        public string Range = "";
        public bool DeepScan = true;
        public bool ResolveNames = true;
        public bool UpnpDiscovery = true;
        public bool IncludeLocal = true;
        public bool DarkTheme = true;

        private static string FilePath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PowerEyes", "settings.ini"); }
        }

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim();
                    string value = line.Substring(eq + 1).Trim();
                    if (key == "AdapterId") s.AdapterId = value;
                    else if (key == "Range") s.Range = value;
                    else if (key == "DeepScan") s.DeepScan = value != "false";
                    else if (key == "ResolveNames") s.ResolveNames = value != "false";
                    else if (key == "UpnpDiscovery") s.UpnpDiscovery = value != "false";
                    else if (key == "IncludeLocal") s.IncludeLocal = value != "false";
                    else if (key == "DarkTheme") s.DarkTheme = value != "false";
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                List<string> lines = new List<string>();
                lines.Add("AdapterId=" + AdapterId);
                lines.Add("Range=" + Range);
                lines.Add("DeepScan=" + (DeepScan ? "true" : "false"));
                lines.Add("ResolveNames=" + (ResolveNames ? "true" : "false"));
                lines.Add("UpnpDiscovery=" + (UpnpDiscovery ? "true" : "false"));
                lines.Add("IncludeLocal=" + (IncludeLocal ? "true" : "false"));
                lines.Add("DarkTheme=" + (DarkTheme ? "true" : "false"));
                File.WriteAllLines(FilePath, lines.ToArray(), new UTF8Encoding(false));
            }
            catch { }
        }
    }
}

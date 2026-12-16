using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyTitle("PowerEyes")]
[assembly: AssemblyDescription("LAN device discovery and inventory for Windows")]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyCompany("PowerEyes")]
[assembly: AssemblyProduct("PowerEyes")]
[assembly: AssemblyCopyright("Copyright \u00a9 2026 PowerEyes")]
[assembly: AssemblyTrademark("")]
[assembly: AssemblyCulture("")]
[assembly: ComVisible(false)]
[assembly: System.Runtime.InteropServices.Guid("d7a4f5c1-6e5e-4b3f-9a10-0f2e8c5b7a42")]

namespace PowerEyes
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] rawArgs)
        {
            string[] args = rawArgs;
            ThreadPool.SetMinThreads(64, 64);

            if (args.Length > 0 && (args[0] == "--scan" || args[0] == "--cli" || args[0] == "--help" || args[0] == "-h" || args[0] == "--version"))
            {
                int exitCode = RunCommandLine(args);
                Environment.ExitCode = exitCode;
                return;
            }

            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                Theme.Dpi = Math.Max(1f, g.DpiX / 96f);
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                LogError(e.Exception);
                MessageBox.Show("PowerEyes hit an unexpected error.\n\n" + e.Exception.Message + "\n\nDetails were written to the PowerEyes log in your AppData folder.",
                    "PowerEyes", MessageBoxButtons.OK, MessageBoxIcon.Error);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                LogError(e.ExceptionObject as Exception);
            };
            Application.Run(new MainForm());
        }

        private static void LogError(Exception ex)
        {
            try
            {
                if (ex == null) return;
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PowerEyes");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "power-eyes.log"),
                    "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "] " + ex + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }

        private static string DefaultRange(NetworkAdapterInfo adapter)
        {
            uint ip = NetUtil.ToUInt(adapter.Ipv4);
            uint mask = (uint)NetUtil.PrefixToMaskInt(adapter.PrefixLength);
            uint network = ip & mask;
            if (adapter.PrefixLength >= 20)
                return NetUtil.FromUIntString(network) + "/" + adapter.PrefixLength;
            uint start = network + 1;
            uint end = start + 1023;
            return NetUtil.FromUIntString(start) + "-" + NetUtil.FromUIntString(end);
        }

        private static int RunCommandLine(string[] args)
        {
            try { Native.AttachConsole(Native.ATTACH_PARENT_PROCESS); } catch { }
            if (args[0] == "--help" || args[0] == "-h")
            {
                Console.WriteLine(HelpText);
                return 0;
            }
            if (args[0] == "--version")
            {
                Console.WriteLine("PowerEyes " + Exporters.AppVersion + " (build " + Exporters.BuildNumber + ")");
                return 0;
            }

            string range = "auto";
            string outPath = "";
            string adapterFilter = "";
            bool quick = false, noNames = false, noUpnp = false, noLocal = false;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "--scan" || a == "--cli")
                {
                    if (i + 1 < args.Length && !args[i + 1].StartsWith("--")) { range = args[i + 1]; i++; }
                }
                else if (a == "--out" && i + 1 < args.Length) { outPath = args[i + 1]; i++; }
                else if ((a == "--adapter" || a == "-a") && i + 1 < args.Length) { adapterFilter = args[i + 1]; i++; }
                else if (a == "--range" && i + 1 < args.Length) { range = args[i + 1]; i++; }
                else if (a == "--quick" || a == "--no-deep") quick = true;
                else if (a == "--no-names" || a == "--no-dns") noNames = true;
                else if (a == "--no-upnp" || a == "--no-ssdp") noUpnp = true;
                else if (a == "--no-local") noLocal = true;
                else if (a == "--list-adapters") { adapterFilter = "__list__"; }
            }

            List<NetworkAdapterInfo> allAdapters = NetworkAdapters.Discover();
            if (adapterFilter == "__list__")
            {
                if (allAdapters.Count == 0) Console.WriteLine("No active network adapters found.");
                for (int i = 0; i < allAdapters.Count; i++)
                    Console.WriteLine((i + 1) + ". " + allAdapters[i].Name + "  " + allAdapters[i].Ipv4 + "/" + allAdapters[i].PrefixLength +
                                      (allAdapters[i].Gateway.Length > 0 ? "  gateway " + allAdapters[i].Gateway : "") + "  [" + allAdapters[i].Description + "]");
                return 0;
            }
            NetworkAdapterInfo adapter = null;
            if (adapterFilter.Length > 0)
            {
                int number;
                if (int.TryParse(adapterFilter, out number) && number >= 1 && number <= allAdapters.Count) adapter = allAdapters[number - 1];
                else adapter = allAdapters.FirstOrDefault(x => x.Name.IndexOf(adapterFilter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                               x.Description.IndexOf(adapterFilter, StringComparison.OrdinalIgnoreCase) >= 0);
                if (adapter == null) { Console.Error.WriteLine("No adapter matches '" + adapterFilter + "'."); return 2; }
            }
            else if (allAdapters.Count > 0) adapter = allAdapters[0];
            if (adapter == null) { Console.Error.WriteLine("No active IPv4 network adapter was found."); return 2; }
            if (range == "auto" || range.Length == 0) range = DefaultRange(adapter);

            string error;
            ScanTarget target = RangeParser.Parse(range, adapter, out error);
            if (target == null) { Console.Error.WriteLine("Invalid range: " + error); return 2; }
            ScanOptions options = new ScanOptions();
            options.DeepScan = !quick;
            options.ResolveNames = !noNames;
            options.UpnpDiscovery = !noUpnp;
            options.IncludeLocal = !noLocal;
            Console.WriteLine("PowerEyes " + Exporters.AppVersion + "  \u00b7  scanning " + target.Display + " (" + target.HostCount + " addresses) via " + adapter.Name + " (" + adapter.Ipv4 + ")");
            Console.WriteLine("Deep=" + options.DeepScan + " Names=" + options.ResolveNames + " UPnP=" + options.UpnpDiscovery + " IncludeLocal=" + options.IncludeLocal);
            using (CancellationTokenSource cts = new CancellationTokenSource())
            {
                Console.CancelKeyPress += delegate(object sender, ConsoleCancelEventArgs e) { e.Cancel = true; try { cts.Cancel(); } catch { } };
                object printLock = new object();
                ScanResult result = NetworkScanner.RunAsync(target, options, delegate(ScanEvent ev)
                {
                    lock (printLock)
                    {
                        if (ev.Kind == ScanEventKind.DeviceFound)
                            Console.WriteLine("  + " + ev.IP + "  " + ev.Device.DeviceType + "  " + ev.Device.Name);
                        else if (ev.Kind == ScanEventKind.Phase)
                            Console.WriteLine("  \u00b7 " + ev.Phase + " \u2026");
                    }
                }, cts.Token).GetAwaiter().GetResult();

                foreach (DeviceInfo d in result.Devices)
                    Console.WriteLine(d.IP.PadRight(16) + " " + d.DeviceType.PadRight(20) + " " + d.Name + "  [" + d.Services.Count + " services]");
                Console.WriteLine(result.Cancelled ? "Scan stopped." : "Scan complete." + "  " + result.Devices.Count + " devices, " + result.ServiceCount + " services, " + result.Duration.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s.");

                if (outPath.Length > 0)
                {
                    string ext = (Path.GetExtension(outPath) ?? "").ToLowerInvariant();
                    if (ext != ".json" && ext != ".csv" && ext != ".html" && ext != ".htm")
                    {
                        Console.Error.WriteLine("--out must end with .json, .csv or .html");
                        return 2;
                    }
                    Exporters.Save(outPath, result.Devices, result.TargetDisplay, DateTime.Now, result.Duration);
                    Console.WriteLine("Wrote " + Path.GetFullPath(outPath));
                }
                else
                {
                    Console.WriteLine();
                    Console.WriteLine(Exporters.BuildPlainTextSummary(result.Devices));
                }
                return result.Cancelled ? 1 : 0;
            }
        }

        private const string HelpText =
            "PowerEyes " + Exporters.AppVersion + " \u2014 LAN device discovery for Windows\n" +
            "\n" +
            "USAGE\n" +
            "  PowerEyes.exe                         Launch the graphical app (auto-scans your LAN)\n" +
            "  PowerEyes.exe --scan [range] [options]\n" +
            "\n" +
            "OPTIONS\n" +
            "  --scan [range]      CIDR (192.168.1.0/24), range (192.168.1.1-254) or single IP.\n" +
            "                      Omit the range (or use \"auto\") for the adapter's whole subnet.\n" +
            "  --adapter <name|n>  Pick an adapter by name substring or 1-based number.\n" +
            "  --list-adapters     List active IPv4 adapters and exit.\n" +
            "  --out <file>        Write .json, .csv or .html output to a file.\n" +
            "  --quick             Skip the extended port list and line banners.\n" +
            "  --no-names          Skip DNS, NetBIOS and mDNS name resolution.\n" +
            "  --no-upnp           Skip SSDP/UPnP discovery.\n" +
            "  --no-local          Exclude this computer from the results.\n" +
            "  --version           Print the version.\n" +
            "  --help              Show this help.\n" +
            "\n" +
            "EXAMPLES\n" +
            "  PowerEyes.exe --scan 192.168.1.0/24 --out inventory.json\n" +
            "  PowerEyes.exe --scan 192.168.1.1-120 --out report.html\n" +
            "  PowerEyes.exe --scan --adapter Wi-Fi --out lan.csv\n";
    }
}

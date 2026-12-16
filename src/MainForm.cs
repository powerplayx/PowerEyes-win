using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PowerEyes
{
    internal class MainForm : Form
    {
        private readonly AppSettings settings;
        private readonly List<NetworkAdapterInfo> adapters;
        private NetworkAdapterInfo currentAdapter;
        private readonly TopBar topBar;
        private readonly SidebarPanel sidebar;
        private readonly InputBox searchBox;
        private readonly UiButton exportButton;
        private readonly FilterChips filterChips;
        private readonly DeviceListControl deviceList;
        private readonly DetailsPanel details;
        private readonly ToolTip tips;
        private readonly Dictionary<string, DeviceInfo> devices = new Dictionary<string, DeviceInfo>(StringComparer.OrdinalIgnoreCase);
        private readonly System.Windows.Forms.Timer autoScanTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer statusTimer = new System.Windows.Forms.Timer();

        private ScanTarget currentTarget;
        private ScanTarget activeTarget;
        private ScanResult lastResult;
        private CancellationTokenSource scanCts;
        private bool scanning;
        private bool stopping;
        private int scanGeneration;
        private int activeGeneration;
        private string currentPhase = "";
        private int overallPercent;
        private string searchQuery = "";
        private string statusAfterFlash = "Ready";
        private DateTime lastScanClock;
        private TimeSpan lastScanDuration;
        private bool allowAutoScan;

        // Layout caches (logical coordinates are converted with Theme.S)
        private int mainX, mainY, mainW, headerSearchX;
        private Rectangle headerBounds;

        public MainForm()
        {
            settings = AppSettings.Load();
            Theme.Apply(settings.DarkTheme);
            adapters = NetworkAdapters.Discover();
            Text = "PowerEyes \u2014 LAN Device Scanner";
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            MinimumSize = new Size(Theme.S(1100), Theme.S(620));
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            tips = new ToolTip();
            tips.AutoPopDelay = 7000;
            tips.ShowAlways = true;

            topBar = new TopBar();
            topBar.SetStatus("Ready", Theme.Green, false);
            Controls.Add(topBar);

            sidebar = new SidebarPanel();
            Controls.Add(sidebar);

            searchBox = new InputBox();
            searchBox.BackColor = Theme.Bg;
            searchBox.CueText = "Search devices, IPs, vendors\u2026";
            searchBox.GlyphText = Glyph.Search;
            searchBox.TabStop = false;
            tips.SetToolTip(searchBox, "Filter the inventory by name, IP, MAC, vendor, type, OS or service.");
            Controls.Add(searchBox);

            exportButton = new UiButton();
            exportButton.ButtonStyle = ButtonStyle.Secondary;
            exportButton.BackColor = Theme.Bg;
            exportButton.SetLabel("Export", Glyph.Download);
            exportButton.Enabled = false;
            tips.SetToolTip(exportButton, "Save the inventory as a CSV spreadsheet, JSON data or an HTML report.");
            Controls.Add(exportButton);

            filterChips = new FilterChips();
            Controls.Add(filterChips);

            deviceList = new DeviceListControl();
            Controls.Add(deviceList);

            details = new DetailsPanel();
            Controls.Add(details);

            autoScanTimer.Interval = 450;
            autoScanTimer.Tick += AutoScanTimer_Tick;
            statusTimer.Interval = 3600;
            statusTimer.Tick += StatusTimer_Tick;

            topBar.AboutClicked += delegate { ShowAbout(); };
            topBar.ThemeToggleClicked += delegate { ToggleTheme(); };
            sidebar.ScanButton.Click += delegate { if (scanning) StopScan(); else StartScan(); };
            sidebar.AdapterBox.SelectedIndexChanged += AdapterBox_SelectedIndexChanged;
            sidebar.RangeBox.ValueChanged += delegate { ValidateRange(); };
            sidebar.RangeBox.EnterPressed += delegate { if (!scanning) StartScan(); };
            sidebar.DeepToggle.CheckedChanged += delegate { SaveSettings(); };
            sidebar.NamesToggle.CheckedChanged += delegate { SaveSettings(); };
            sidebar.UpnpToggle.CheckedChanged += delegate { SaveSettings(); };
            sidebar.LocalToggle.CheckedChanged += delegate { SaveSettings(); };
            searchBox.ValueChanged += delegate
            {
                searchQuery = (searchBox.Value ?? "").Trim();
                RefreshView();
            };
            searchBox.Editor.KeyDown += SearchBox_KeyDown;
            exportButton.Click += delegate { ExportInventory(); };
            filterChips.SelectedIndexChanged += delegate { RefreshView(); };
            deviceList.SelectionChanged += delegate { SyncDetailsFromSelection(); };
            deviceList.DeviceActivated += delegate { OpenPrimaryWeb(); };
            deviceList.ContextRequested += DeviceList_ContextRequested;
            details.OpenUrlRequested += delegate(object sender, UrlEventArgs e) { OpenUrl(e.Url); };
            details.CopyRequested += delegate { CopySelectedDeviceInfo(); };

            InitializeData();
            allowAutoScan = true;
        }

        private void InitializeData()
        {
            sidebar.DeepToggle.Checked = settings.DeepScan;
            sidebar.NamesToggle.Checked = settings.ResolveNames;
            sidebar.UpnpToggle.Checked = settings.UpnpDiscovery;
            sidebar.LocalToggle.Checked = settings.IncludeLocal;

            if (adapters.Count == 0)
            {
                currentAdapter = null;
                sidebar.AdapterBox.SetItems(new string[] { "No active network adapter" }, 0);
                sidebar.AdapterBox.Enabled = false;
                sidebar.AdapterBox.GlyphText = Glyph.Warning;
                sidebar.RangeBox.Value = "";
                sidebar.RangeBox.Enabled = false;
                sidebar.DeepToggle.Enabled = false;
                sidebar.NamesToggle.Enabled = false;
                sidebar.UpnpToggle.Enabled = false;
                sidebar.LocalToggle.Enabled = false;
                sidebar.ScanButton.Enabled = false;
                sidebar.SetHint("No active network adapter found.", Theme.Red);
                topBar.SetStatus("No active network adapter", Theme.Red, false);
                sidebar.Radar.SetState(false, 0, "No network connection", "Connect to Wi-Fi or Ethernet, then restart PowerEyes.", new List<DeviceInfo>());
                RefreshView();
                return;
            }

            int selected = 0;
            for (int i = 0; i < adapters.Count; i++)
            {
                if (adapters[i].Id == settings.AdapterId) { selected = i; break; }
            }
            currentAdapter = adapters[selected];
            List<string> labels = adapters.Select(a => a.Label).ToList();
            sidebar.AdapterBox.SetItems(labels, selected);
            string initialRange = DefaultRange(currentAdapter);
            if (selected == 0 && !string.IsNullOrEmpty(settings.Range))
            {
                // Use the saved range only if it is still valid on this network.
                string probeError;
                if (RangeParser.Parse(settings.Range, currentAdapter, out probeError) != null) initialRange = settings.Range;
            }
            sidebar.RangeBox.Value = initialRange;
            ValidateRange();
            RefreshView();
        }

        private string DefaultRange(NetworkAdapterInfo adapter)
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

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.UseDarkTitleBar(Handle, Theme.IsDark);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            WindowState = FormWindowState.Maximized;
            if (allowAutoScan && adapters.Count > 0 && currentTarget != null)
                autoScanTimer.Start();
        }

        private void AutoScanTimer_Tick(object sender, EventArgs e)
        {
            autoScanTimer.Stop();
            if (!scanning && currentTarget != null) StartScan();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            autoScanTimer.Stop();
            statusTimer.Stop();
            if (scanning && scanCts != null)
            {
                try { scanCts.Cancel(); } catch { }
            }
            SaveSettings();
            base.OnFormClosing(e);
        }

        private void SaveSettings()
        {
            if (currentAdapter != null) settings.AdapterId = currentAdapter.Id;
            settings.Range = sidebar.RangeBox.Value;
            settings.DeepScan = sidebar.DeepToggle.Checked;
            settings.ResolveNames = sidebar.NamesToggle.Checked;
            settings.UpnpDiscovery = sidebar.UpnpToggle.Checked;
            settings.IncludeLocal = sidebar.LocalToggle.Checked;
            settings.DarkTheme = Theme.IsDark;
            settings.Save();
        }

        /// <summary>Switches between the dark and light palettes and repaints every surface.</summary>
        private void ToggleTheme()
        {
            settings.DarkTheme = !Theme.IsDark;
            Theme.Apply(settings.DarkTheme);
            ApplyThemeToUi();
            SaveSettings();
        }

        private void ApplyThemeToUi()
        {
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            topBar.ApplyTheme();
            sidebar.ApplyTheme();
            searchBox.BackColor = Theme.Bg;
            searchBox.ApplyTheme();
            exportButton.BackColor = Theme.Bg;
            exportButton.Invalidate();
            filterChips.ApplyTheme();
            deviceList.ApplyTheme();
            details.ApplyTheme();
            if (IsHandleCreated) Native.UseDarkTitleBar(Handle, Theme.IsDark);
            if (headerBounds.Width > 0) Invalidate(headerBounds);
            Invalidate(true);
            Update();
        }

        private void ShowAbout()
        {
            using (AboutForm form = new AboutForm())
                form.ShowDialog(this);
        }

        private void StatusTimer_Tick(object sender, EventArgs e)
        {
            statusTimer.Stop();
            if (!scanning) topBar.SetStatus(statusAfterFlash, RevertStatusColor(), false);
        }

        private Color RevertStatusColor()
        {
            if (lastResult == null) return Theme.Green;
            return lastResult.Cancelled ? Theme.Amber : Theme.Green;
        }

        private void FlashStatus(string text, Color color, string revertText)
        {
            statusAfterFlash = revertText;
            topBar.SetStatus(text, color, false);
            statusTimer.Stop();
            statusTimer.Start();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutChildren();
        }

        private void LayoutChildren()
        {
            if (topBar == null || sidebar == null || searchBox == null || exportButton == null || filterChips == null || deviceList == null || details == null) return;
            int w = ClientSize.Width, h = ClientSize.Height;
            int topH = Theme.S(56);
            int sideW = Math.Min(Theme.S(276), Math.Max(Theme.S(246), w / 5));
            int detailsW = Theme.S(326);
            int margin = Theme.S(16);
            int gap = Theme.S(14);
            int mainLeft = sideW + Theme.S(18);
            topBar.SetBounds(0, 0, w, topH);
            sidebar.SetBounds(0, topH, sideW, Math.Max(0, h - topH));
            int panelTop = topH + margin;
            int panelBottom = h - margin;
            int detailsX = w - margin - detailsW;
            details.SetBounds(detailsX, panelTop, detailsW, Math.Max(0, panelBottom - panelTop));
            mainX = mainLeft;
            mainW = Math.Max(Theme.S(300), detailsX - gap - mainLeft);
            mainY = topH + Theme.S(16);
            headerBounds = new Rectangle(mainX, topH + Theme.S(8), mainW, Theme.S(54));

            int exportW = Theme.S(92), exportH = Theme.S(34), gapX = Theme.S(8);
            int searchW = Math.Min(Theme.S(190), Math.Max(Theme.S(120), mainW - Theme.S(180) - exportW - gapX));
            int searchX = mainX + mainW - exportW - gapX - searchW;
            int searchY = topH + Theme.S(13);
            searchBox.SetBounds(searchX, searchY, searchW, Theme.S(34));
            headerSearchX = searchX;
            exportButton.SetBounds(mainX + mainW - exportW, searchY, exportW, exportH);
            filterChips.SetBounds(mainX, topH + Theme.S(62), mainW, Theme.S(27));
            int listTop = topH + Theme.S(98);
            deviceList.SetBounds(mainX, listTop, mainW, Math.Max(Theme.S(180), h - listTop - margin));
            Invalidate(headerBounds);
        }

        private void AdapterBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (adapters.Count == 0) return;
            int idx = sidebar.AdapterBox.SelectedIndex;
            if (idx < 0 || idx >= adapters.Count) return;
            currentAdapter = adapters[idx];
            if (!scanning)
            {
                sidebar.RangeBox.Value = DefaultRange(currentAdapter);
                ValidateRange();
                sidebar.Radar.SetCaption("Ready to scan", currentAdapter.Label);
            }
        }

        private bool ValidateRange()
        {
            string error;
            if (currentAdapter == null)
            {
                currentTarget = null;
                sidebar.RangeBox.Invalid = true;
                sidebar.SetHint("No active network adapter found.", Theme.Red);
                if (!scanning) sidebar.ScanButton.Enabled = false;
                return false;
            }
            ScanTarget target = RangeParser.Parse(sidebar.RangeBox.Value, currentAdapter, out error);
            if (target == null)
            {
                currentTarget = null;
                sidebar.RangeBox.Invalid = true;
                sidebar.SetHint(error, Theme.Red);
                if (!scanning) sidebar.ScanButton.Enabled = false;
                return false;
            }
            currentTarget = target;
            sidebar.RangeBox.Invalid = false;
            sidebar.SetHint(target.HostCount + (target.HostCount == 1 ? " address" : " addresses") + "  \u00b7  " + target.Adapter.Cidr, Theme.Dim);
            if (!scanning)
            {
                sidebar.ScanButton.Enabled = true;
                sidebar.Radar.SetCaption("Ready to scan", target.Display + "  \u00b7  " + target.HostCount + " addresses");
            }
            return true;
        }

        private ScanOptions BuildOptions()
        {
            ScanOptions o = new ScanOptions();
            o.DeepScan = sidebar.DeepToggle.Checked;
            o.ResolveNames = sidebar.NamesToggle.Checked;
            o.UpnpDiscovery = sidebar.UpnpToggle.Checked;
            o.IncludeLocal = sidebar.LocalToggle.Checked;
            return o;
        }

        private void StartScan()
        {
            if (scanning) return;
            if (!ValidateRange() || currentTarget == null)
            {
                if (currentAdapter != null) System.Media.SystemSounds.Beep.Play();
                return;
            }
            scanning = true;
            stopping = false;
            scanGeneration++;
            activeGeneration = scanGeneration;
            activeTarget = currentTarget;
            currentPhase = "Discovering live hosts";
            overallPercent = 0;
            lastResult = null;
            devices.Clear();
            statusTimer.Stop();
            scanCts = new CancellationTokenSource();
            sidebar.SetScanningState(true, false);
            sidebar.Radar.SetState(true, 0, "Discovering hosts", activeTarget.Display + "  \u00b7  0 found", new List<DeviceInfo>());
            topBar.SetStatus("Scanning \u00b7 0%", Theme.Accent, true);
            exportButton.Enabled = false;
            filterChips.SetSelectedIndexSilent(0);
            if (searchBox.Value.Length > 0) searchBox.Value = "";
            else { searchQuery = ""; RefreshView(); }
            SaveSettings();
            ScanOptions options = BuildOptions();
            CancellationToken token = scanCts.Token;
            int generation = activeGeneration;
            RunScanAsync(activeTarget, options, token, generation);
        }

        private async void RunScanAsync(ScanTarget target, ScanOptions options, CancellationToken token, int generation)
        {
            ScanResult result = null;
            Exception failure = null;
            try
            {
                result = await NetworkScanner.RunAsync(target, options, ev => OnScanEvent(ev, generation), token);
            }
            catch (Exception ex)
            {
                failure = ex;
            }
            if (IsDisposed) return;
            if (generation != activeGeneration) return;
            CompleteScan(result, failure);
        }

        private void OnScanEvent(ScanEvent ev, int generation)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new Action<ScanEvent, int>(OnScanEvent), ev, generation); } catch { }
                return;
            }
            if (!scanning || generation != activeGeneration) return;
            try
            {
                if (ev.Kind == ScanEventKind.Phase)
                {
                    currentPhase = ev.Phase ?? currentPhase;
                    overallPercent = Math.Max(overallPercent, ev.OverallPercent);
                    UpdateScanProgress();
                }
                else if (ev.Kind == ScanEventKind.HostProgress)
                {
                    if (!string.IsNullOrEmpty(ev.Phase)) currentPhase = ev.Phase;
                    overallPercent = Math.Max(overallPercent, ev.OverallPercent);
                    UpdateScanProgress();
                }
                else if (ev.Kind == ScanEventKind.DeviceFound || ev.Kind == ScanEventKind.DeviceUpdated)
                {
                    if (ev.Device != null && !string.IsNullOrEmpty(ev.IP))
                    {
                        devices[ev.IP] = ev.Device;
                        RefreshView();
                        UpdateScanProgress();
                    }
                }
            }
            catch
            {
                // A rendering hiccup must not abort the scan.
            }
        }

        private string PhaseTitle()
        {
            if (currentPhase.StartsWith("Discover", StringComparison.OrdinalIgnoreCase)) return "Discovering hosts";
            if (currentPhase.StartsWith("Fingerprint", StringComparison.OrdinalIgnoreCase)) return "Fingerprinting devices";
            if (currentPhase.StartsWith("Collect", StringComparison.OrdinalIgnoreCase)) return "Collecting details";
            if (currentPhase.StartsWith("Finishing", StringComparison.OrdinalIgnoreCase)) return "Finishing up";
            return string.IsNullOrEmpty(currentPhase) ? "Scanning" : currentPhase;
        }

        private void UpdateScanProgress()
        {
            if (!scanning) return;
            if (stopping)
            {
                topBar.SetStatus("Stopping\u2026", Theme.Amber, true);
                sidebar.Radar.SetState(true, overallPercent, "Stopping scan\u2026", activeTarget != null ? activeTarget.Display : "", OrderedDevices());
            }
            else
            {
                topBar.SetStatus("Scanning \u00b7 " + overallPercent + "%", Theme.Accent, true);
                sidebar.Radar.SetState(true, overallPercent, PhaseTitle() + "  \u00b7  " + overallPercent + "%",
                    (activeTarget != null ? activeTarget.Display + "  \u00b7  " : "") + devices.Count + (devices.Count == 1 ? " found" : " found"), OrderedDevices());
            }
            deviceList.SetFooter(PhaseTitle() + " \u2026", overallPercent + "%  \u00b7  " + devices.Count + (devices.Count == 1 ? " device found" : " devices found"));
        }

        private List<DeviceInfo> OrderedDevices()
        {
            return devices.Values.OrderBy(d => NetUtil.ToLong(d.IP)).ToList();
        }

        private void StopScan()
        {
            if (!scanning || stopping) return;
            stopping = true;
            if (scanCts != null)
            {
                try { scanCts.Cancel(); } catch { }
            }
            sidebar.SetScanningState(true, true);
            UpdateScanProgress();
        }

        private void CompleteScan(ScanResult result, Exception failure)
        {
            bool wasStopping = stopping;
            scanning = false;
            stopping = false;
            sidebar.SetScanningState(false, false);
            if (result != null)
            {
                lastResult = result;
                lastScanClock = result.FinishedAt;
                lastScanDuration = result.Duration;
                devices.Clear();
                foreach (DeviceInfo d in result.Devices) devices[d.IP] = d;
                RefreshView();
                if (deviceList.SelectedDevice == null && deviceList.ItemCount > 0) deviceList.SelectFirst();
                string countText = devices.Count + (devices.Count == 1 ? " device" : " devices");
                if (result.Cancelled || wasStopping)
                {
                    topBar.SetStatus("Scan stopped \u00b7 " + countText, Theme.Amber, false);
                    sidebar.Radar.SetState(false, 100, "Scan stopped", countText + " found  \u00b7  " + result.Duration.TotalSeconds.ToString("0.0") + " s", OrderedDevices());
                    statusAfterFlash = "Scan stopped \u00b7 " + countText;
                }
                else
                {
                    topBar.SetStatus("Scan complete \u00b7 " + countText, Theme.Green, false);
                    sidebar.Radar.SetState(false, 100, countText + " found", "Last scan  \u00b7  " + result.Duration.TotalSeconds.ToString("0.0") + " s  \u00b7  " + result.TargetDisplay, OrderedDevices());
                    statusAfterFlash = "Scan complete \u00b7 " + countText;
                }
            }
            else
            {
                RefreshView();
                topBar.SetStatus("Scan failed", Theme.Red, false);
                sidebar.Radar.SetState(false, 0, "Scan failed", failure != null ? failure.Message : "No results were returned.", OrderedDevices());
                if (failure != null)
                    MessageBox.Show(this, "PowerEyes could not complete the scan.\n\n" + failure.Message, "Scan failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            exportButton.Enabled = devices.Count > 0;
            statusTimer.Stop();
            Invalidate(headerBounds);
        }

        private bool MatchesSearch(DeviceInfo d, string query)
        {
            if (string.IsNullOrEmpty(query)) return true;
            string hay = string.Join(" ", new string[]
            {
                d.IP, d.MAC, d.Name, d.BestHostName, d.Hostname, d.NetBiosName, d.MdnsName, d.MdnsFriendlyName,
                d.Vendor, d.DeviceType, d.Category, d.OS, d.UpnpFriendlyName, d.UpnpManufacturer, d.UpnpModel,
                d.UpnpModelNumber, d.HttpTitle, d.Workgroup, string.Join(" ", d.Sources.ToArray()),
                string.Join(" ", d.Services.Select(s => s.Port + " " + s.Name + " " + s.Title + " " + s.Banner).ToArray())
            });
            return hay.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void RefreshView()
        {
            if (deviceList == null) return;
            List<DeviceInfo> all = devices.Values.OrderBy(d => NetUtil.ToLong(d.IP)).ToList();
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (DeviceInfo d in all)
            {
                int c;
                counts.TryGetValue(d.Category, out c);
                counts[d.Category] = c + 1;
            }
            string category = FilterChips.Categories[filterChips.SelectedIndex];
            List<DeviceInfo> filtered = all.Where(d =>
                (category == "All" || string.Equals(d.Category, category, StringComparison.OrdinalIgnoreCase)) &&
                MatchesSearch(d, searchQuery)).ToList();
            filterChips.SetCounts(counts, all.Count);
            deviceList.SetItems(filtered);
            UpdateEmptyState(all.Count, filtered.Count);
            UpdateHeaderText(all);
            UpdateFooter(filtered.Count, all.Count);
            if (string.IsNullOrEmpty(deviceList.SelectedDevice != null ? deviceList.SelectedDevice.IP : "") && deviceList.ItemCount > 0)
                deviceList.SelectFirst();
            SyncDetailsFromSelection();
            exportButton.Enabled = all.Count > 0 && !scanning;
        }

        private void UpdateEmptyState(int total, int visible)
        {
            if (visible > 0) return;
            if (adapters.Count == 0)
                deviceList.SetEmptyState("No network adapter found", "Connect to Wi-Fi or Ethernet, then restart PowerEyes to scan your LAN.", false);
            else if (total > 0)
                deviceList.SetEmptyState("No matching devices", "Try a different search term or switch the category filter back to All.", false);
            else if (scanning)
                deviceList.SetEmptyState("Scanning your network\u2026", "Looking for live hosts, service banners, names and UPnP descriptions. Results appear as they are found.", true);
            else if (lastResult != null)
                deviceList.SetEmptyState("No devices found", "No live hosts answered in " + (lastResult.TargetDisplay ?? "that range") + ". Try widening the range or checking the network adapter.", false);
            else
                deviceList.SetEmptyState("Ready when you are", "Choose your network and press Start scan to discover every device on your LAN.", false);
        }

        private void UpdateHeaderText(List<DeviceInfo> all)
        {
            int serviceCount = all.Sum(d => d.Services.Count);
            string target = scanning && activeTarget != null ? activeTarget.Display : (lastResult != null ? lastResult.TargetDisplay : (currentTarget != null ? currentTarget.Display : ""));
            string subtitle;
            if (all.Count == 0)
                subtitle = scanning ? "Scanning " + target + " \u2026" : (target.Length > 0 ? "Ready to scan  \u00b7  " + target : "No devices discovered yet");
            else
                subtitle = all.Count + (all.Count == 1 ? " device" : " devices") + "  \u00b7  " + serviceCount + (serviceCount == 1 ? " service" : " services") + (target.Length > 0 ? "  \u00b7  " + target : "");
            headerSubtitle = subtitle;
            if (headerBounds.Width > 0) Invalidate(headerBounds);
        }

        private string headerSubtitle = "";

        private void UpdateFooter(int visible, int total)
        {
            if (scanning) return;
            if (lastResult == null)
            {
                deviceList.SetFooter("No scan yet", "Ready");
                return;
            }
            string left = total == 0 ? "0 devices" : (visible == total ? total + (total == 1 ? " device" : " devices") + " discovered" : "Showing " + visible + " of " + total + " devices");
            string right = "Last scan " + lastScanClock.ToString("HH:mm:ss") + "  \u00b7  " + lastScanDuration.TotalSeconds.ToString("0.0") + " s";
            deviceList.SetFooter(left, right);
        }

        private void SyncDetailsFromSelection()
        {
            DeviceInfo d = deviceList.SelectedDevice;
            if (d == null)
            {
                details.SetDevice(null);
                return;
            }
            if (details.Device == null || details.Device.IP != d.IP) details.SetDevice(d);
            else details.RefreshDevice(d);
        }

        private void DeviceList_ContextRequested(object sender, DeviceMenuEventArgs e)
        {
            if (e.Device == null) return;
            DeviceInfo d = e.Device;
            List<PopupItem> menuItems = new List<PopupItem>();
            ServiceInfo web = d.PrimaryWebService;
            if (web != null)
            {
                menuItems.Add(PopupItem.Create(Glyph.Globe, "Open web interface", true, delegate { OpenUrl(web.Url(d.IP)); }));
                menuItems.Add(PopupItem.Separator());
            }
            menuItems.Add(PopupItem.Create(Glyph.Copy, "Copy IP address", false, delegate { CopyText(d.IP, "IP address copied"); }));
            if (!string.IsNullOrEmpty(d.MAC))
                menuItems.Add(PopupItem.Create(Glyph.Copy, "Copy MAC address", false, delegate { CopyText(d.MAC, "MAC address copied"); }));
            menuItems.Add(PopupItem.Create(Glyph.Copy, "Copy device details", false, delegate { CopyText(Exporters.BuildPlainText(d), "Device details copied"); }));
            menuItems.Add(PopupItem.Separator());
            menuItems.Add(PopupItem.Create(Glyph.Download, "Export inventory\u2026", false, delegate { ExportInventory(); }));
            PopupItem picked = PopupMenu.ShowAt(this, e.ScreenLocation, Theme.S(226), menuItems);
            if (picked != null && picked.Action != null) picked.Action();
        }

        private void CopyText(string text, string status)
        {
            try
            {
                Clipboard.SetText(text ?? "");
                FlashStatus(status, Theme.Green, RevertStatusText());
            }
            catch { }
        }

        private void CopySelectedDeviceInfo()
        {
            DeviceInfo d = details.Device;
            if (d == null) return;
            CopyText(Exporters.BuildPlainText(d), "Device details copied");
        }

        private string RevertStatusText()
        {
            if (lastResult == null) return "Ready";
            string count = devices.Count + (devices.Count == 1 ? " device" : " devices");
            return (lastResult.Cancelled ? "Scan stopped \u00b7 " : "Scan complete \u00b7 ") + count;
        }

        private void OpenUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return;
            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return;
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not open the web interface.\n\n" + ex.Message + "\n\n" + url, "Open Web UI", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OpenPrimaryWeb()
        {
            DeviceInfo d = deviceList.SelectedDevice;
            if (d == null) return;
            ServiceInfo web = d.PrimaryWebService;
            if (web != null) OpenUrl(web.Url(d.IP));
        }

        private void ExportInventory()
        {
            if (devices.Count == 0) return;
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = "Export network inventory";
                dialog.Filter = "CSV spreadsheet (*.csv)|*.csv|JSON data (*.json)|*.json|HTML report (*.html)|*.html";
                dialog.FilterIndex = 1;
                dialog.AddExtension = true;
                dialog.OverwritePrompt = true;
                dialog.FileName = "PowerEyes_Inventory_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                string path = dialog.FileName;
                if (string.IsNullOrEmpty(Path.GetExtension(path)))
                {
                    string ext = dialog.FilterIndex == 2 ? ".json" : (dialog.FilterIndex == 3 ? ".html" : ".csv");
                    path += ext;
                }
                try
                {
                    List<DeviceInfo> ordered = devices.Values.OrderBy(d => NetUtil.ToLong(d.IP)).ToList();
                    string target = lastResult != null ? lastResult.TargetDisplay : (currentTarget != null ? currentTarget.Display : "");
                    TimeSpan duration = lastResult != null ? lastResult.Duration : TimeSpan.Zero;
                    Exporters.Save(path, ordered, target, DateTime.Now, duration);
                    string name = Path.GetFileName(path);
                    FlashStatus("Exported \u00b7 " + name, Theme.Green, RevertStatusText());
                    if (lastResult == null) Invalidate(headerBounds);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Could not write the export file.\n\n" + ex.Message, "Export failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void SearchBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                if (searchBox.Value.Length > 0) searchBox.Value = "";
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F5)
            {
                if (scanning) StopScan(); else StartScan();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Escape && scanning)
            {
                StopScan();
                e.Handled = true;
            }
            else if (e.Control && e.KeyCode == Keys.F)
            {
                searchBox.Editor.Focus();
                searchBox.Editor.SelectAll();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.Control && e.KeyCode == Keys.E)
            {
                if (exportButton.Enabled) ExportInventory();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.Control && e.KeyCode == Keys.T)
            {
                ToggleTheme();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // Main header: title + live subtitle
            int titleH = Theme.S(26);
            string title = "Network inventory";
            int titleW = Math.Min(headerSearchX - mainX - Theme.S(12), mainW);
            if (titleW > Theme.S(60))
            {
                Theme.DrawText(g, Theme.Fit(g, title, Theme.H1, titleW), Theme.H1, Theme.Text, new Rectangle(mainX, mainY - Theme.S(2), titleW, titleH),
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                int subW = Math.Max(Theme.S(80), headerSearchX - mainX - Theme.S(10));
                int subY = mainY + Theme.S(25);
                Theme.DrawText(g, Theme.Fit(g, headerSubtitle, Theme.Small, subW), Theme.Small, Theme.Dim, new Rectangle(mainX, subY, subW, Theme.S(18)),
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            }
        }
    }
}

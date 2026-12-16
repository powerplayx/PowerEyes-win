using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PowerEyes
{
    internal class SidebarPanel : Panel
    {
        public readonly DropdownBox AdapterBox;
        public readonly InputBox RangeBox;
        public readonly UiButton ScanButton;
        public readonly ToggleSwitch DeepToggle;
        public readonly ToggleSwitch NamesToggle;
        public readonly ToggleSwitch UpnpToggle;
        public readonly ToggleSwitch LocalToggle;
        public readonly RadarControl Radar;
        public readonly ToolTip Tips;

        private string hintText = "";
        private bool hintIsError;
        private int ySection, yAdapterLabel, yRangeLabel, yHint, yDivider, yOptions, yFooter;
        private const int Pad = 18;
        private bool initialized;

        public SidebarPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Sidebar;
            Tips = new ToolTip();
            Tips.AutoPopDelay = 9000;
            Tips.InitialDelay = 450;
            Tips.ReshowDelay = 100;
            Tips.ShowAlways = true;

            AdapterBox = new DropdownBox();
            AdapterBox.GlyphText = Glyph.Wifi;
            AdapterBox.BackColor = Theme.Sidebar;
            AdapterBox.Font = Theme.Body;
            Tips.SetToolTip(AdapterBox, "The active network adapter whose LAN will be scanned.");
            Controls.Add(AdapterBox);

            RangeBox = new InputBox();
            RangeBox.BackColor = Theme.Sidebar;
            RangeBox.CueText = "192.168.1.0/24 or 192.168.1.1-254";
            RangeBox.SetEditorFont(Theme.Mono);
            Tips.SetToolTip(RangeBox, "Enter a CIDR subnet, an address range, or a single IP address. Up to 4,096 addresses.");
            Controls.Add(RangeBox);

            ScanButton = new UiButton();
            ScanButton.ButtonStyle = ButtonStyle.Primary;
            ScanButton.BackColor = Theme.Sidebar;
            ScanButton.Text = "Start scan";
            ScanButton.GlyphText = Glyph.Play;
            ScanButton.Height = Theme.S(42);
            Controls.Add(ScanButton);

            DeepToggle = new ToggleSwitch("Deep scan", true);
            DeepToggle.BackColor = Theme.Sidebar;
            Tips.SetToolTip(DeepToggle, "Scan 40 common TCP ports and grab service banners and web page titles.");
            Controls.Add(DeepToggle);

            NamesToggle = new ToggleSwitch("Resolve names", true);
            NamesToggle.BackColor = Theme.Sidebar;
            Tips.SetToolTip(NamesToggle, "Use reverse DNS, NetBIOS and mDNS to find host names.");
            Controls.Add(NamesToggle);

            UpnpToggle = new ToggleSwitch("UPnP / SSDP", true);
            UpnpToggle.BackColor = Theme.Sidebar;
            Tips.SetToolTip(UpnpToggle, "Ask routers, smart TVs, media servers and printers for their UPnP description.");
            Controls.Add(UpnpToggle);

            LocalToggle = new ToggleSwitch("Include this PC", true);
            LocalToggle.BackColor = Theme.Sidebar;
            Tips.SetToolTip(LocalToggle, "Include this computer in the discovered device list.");
            Controls.Add(LocalToggle);

            Radar = new RadarControl();
            Radar.BackColor = Theme.Sidebar;
            Controls.Add(Radar);
            initialized = true;
        }

        public void SetHint(string text, Color color)
        {
            hintText = text ?? "";
            hintIsError = color == Theme.Red;
            Invalidate(new Rectangle(0, Math.Max(0, yHint - Theme.S(2)), Width, Theme.S(22)));
        }

        /// <summary>Re-reads theme colours after a light/dark switch.</summary>
        public void ApplyTheme()
        {
            BackColor = Theme.Sidebar;
            AdapterBox.BackColor = Theme.Sidebar;
            RangeBox.BackColor = Theme.Sidebar;
            RangeBox.ApplyTheme();
            ScanButton.BackColor = Theme.Sidebar;
            DeepToggle.BackColor = Theme.Sidebar;
            NamesToggle.BackColor = Theme.Sidebar;
            UpnpToggle.BackColor = Theme.Sidebar;
            LocalToggle.BackColor = Theme.Sidebar;
            Radar.BackColor = Theme.Sidebar;
            Invalidate(true);
        }

        public void SetScanningState(bool scanning, bool stopping)
        {
            AdapterBox.Enabled = !scanning;
            RangeBox.Enabled = !scanning;
            DeepToggle.Enabled = !scanning;
            NamesToggle.Enabled = !scanning;
            UpnpToggle.Enabled = !scanning;
            LocalToggle.Enabled = !scanning;
            ScanButton.Enabled = !stopping;
            if (!scanning)
            {
                ScanButton.ButtonStyle = ButtonStyle.Primary;
                ScanButton.SetLabel("Start scan", Glyph.Play);
                ScanButton.BackColor = Theme.Sidebar;
            }
            else if (stopping)
            {
                ScanButton.ButtonStyle = ButtonStyle.Secondary;
                ScanButton.SetLabel("Stopping\u2026", "");
            }
            else
            {
                ScanButton.ButtonStyle = ButtonStyle.Danger;
                ScanButton.SetLabel("Stop scan", Glyph.Stop);
            }
            scanStopping = stopping;
            scanActive = scanning;
        }

        private bool scanStopping;
        private bool scanActive;

        public bool IsScanning { get { return scanActive; } }
        public bool IsStopping { get { return scanStopping; } }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (!initialized) return;
            int pad = Theme.S(Pad);
            int contentW = Math.Max(40, Width - pad * 2);
            int y = Theme.S(14);
            ySection = y;
            y += Theme.S(18);
            yAdapterLabel = y;
            y += Theme.S(17);
            AdapterBox.SetBounds(pad, y, contentW, Theme.S(36));
            y += Theme.S(36) + Theme.S(8);
            yRangeLabel = y;
            y += Theme.S(17);
            RangeBox.SetBounds(pad, y, contentW, Theme.S(36));
            y += Theme.S(36) + Theme.S(4);
            yHint = y;
            y += Theme.S(20);
            ScanButton.SetBounds(pad, y, contentW, Theme.S(42));
            y += Theme.S(42) + Theme.S(12);
            yDivider = y;
            y += Theme.S(11);
            yOptions = y;
            y += Theme.S(17);
            int toggleH = Theme.S(27);
            DeepToggle.SetBounds(pad, y, contentW, toggleH); y += toggleH;
            NamesToggle.SetBounds(pad, y, contentW, toggleH); y += toggleH;
            UpnpToggle.SetBounds(pad, y, contentW, toggleH); y += toggleH;
            LocalToggle.SetBounds(pad, y, contentW, toggleH); y += toggleH;
            y += Theme.S(8);
            int radarTop = y;
            yFooter = Height - Theme.S(22);
            int radarBottom = Height - Theme.S(26);
            int radarH = Math.Max(Theme.S(112), radarBottom - radarTop);
            Radar.SetBounds(pad, radarTop, contentW, radarH);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Sidebar);
            using (Pen line = new Pen(Theme.Border, Math.Max(1f, Theme.Sf(1))))
                g.DrawLine(line, Width - 1, 0, Width - 1, Height);

            int pad = Theme.S(Pad);
            // Section: scan target
            Theme.DrawText(g, "SCAN TARGET", Theme.Tiny, Theme.Accent, new Rectangle(pad, ySection, Width - pad * 2, Theme.S(14)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            Theme.DrawText(g, "Network adapter", Theme.Small, Theme.Dim, new Rectangle(pad, yAdapterLabel, Width - pad * 2, Theme.S(16)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            Theme.DrawText(g, "IP range", Theme.Small, Theme.Dim, new Rectangle(pad, yRangeLabel, Width - pad * 2, Theme.S(16)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            if (!string.IsNullOrEmpty(hintText))
            {
                Color hintColor = hintIsError ? Theme.Red : Theme.Dim;
                int dot = Theme.S(5);
                using (SolidBrush b = new SolidBrush(hintColor))
                    g.FillEllipse(b, pad + 1, yHint + Theme.S(7), dot, dot);
                Theme.DrawText(g, hintText, Theme.Small, hintColor, new Rectangle(pad + Theme.S(11), yHint, Width - pad * 2 - Theme.S(11), Theme.S(19)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            }

            using (Pen line = new Pen(Theme.Border, Math.Max(1f, Theme.Sf(1))))
                g.DrawLine(line, pad, yDivider, Width - pad, yDivider);
            Theme.DrawText(g, "SCAN OPTIONS", Theme.Tiny, Theme.Dim, new Rectangle(pad, yOptions, Width - pad * 2, Theme.S(14)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            // Footer attribution
            Theme.DrawText(g, "PowerEyes " + Exporters.AppVersion, Theme.TinyRegular, Theme.Muted, new Rectangle(pad, yFooter, Theme.S(120), Theme.S(16)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            Theme.DrawText(g, "IEEE OUI registry", Theme.TinyRegular, Theme.Muted, new Rectangle(Width - pad - Theme.S(130), yFooter, Theme.S(130), Theme.S(16)),
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }
    }
}

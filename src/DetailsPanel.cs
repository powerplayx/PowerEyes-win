using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace PowerEyes
{
    internal class UrlEventArgs : EventArgs
    {
        public string Url;
    }

    /// <summary>The right-hand inspector: identity, fingerprint, discovery records and clickable services.</summary>
    internal class DetailsPanel : Control
    {
        private enum BlockKind { Section, Row, Service, Note }

        private class Block
        {
            public BlockKind Kind;
            public string Label = "";
            public string Text = "";
            public Font ValueFont;
            public Color ValueColor;
            public ServiceInfo Service;
            public bool First;
            public int Y;
            public int Height;
        }

        private DeviceInfo device;
        private readonly List<Block> blocks = new List<Block>();
        private readonly ContentView view;
        private readonly UiButton webButton;
        private readonly UiButton copyButton;
        private readonly ToolTip tips = new ToolTip();
        private int scrollOffset;
        private int contentHeight;
        private Rectangle trackRect;
        private Rectangle thumbRect;
        private bool scrollVisible;
        private bool draggingThumb;
        private int dragStartY;
        private int dragStartScroll;
        private ServiceInfo hoverService;
        private int pad = 16;
        private int headerHeight = 52;
        private int actionHeight = 64;
        private int labelWidth = 88;
        private bool controlsReady;

        /// <summary>
        /// Child window for the scrollable inspector content. Painting into a real child window
        /// gives native clipping (including GDI text) at the header and action bar without any
        /// offscreen bitmap resampling, so text stays as crisp as the rest of the UI.
        /// </summary>
        private class ContentView : Control
        {
            private readonly DetailsPanel owner;

            public ContentView(DetailsPanel panel)
            {
                owner = panel;
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
                TabStop = true;
                BackColor = Theme.DetailsCard;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Theme.DetailsCard);
                owner.PaintContent(g, this);
            }

            protected override bool IsInputKey(Keys keyData)
            {
                Keys key = keyData & Keys.KeyCode;
                if (key == Keys.Up || key == Keys.Down || key == Keys.PageUp || key == Keys.PageDown) return true;
                return base.IsInputKey(keyData);
            }

            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (owner.device != null)
                {
                    if (e.KeyCode == Keys.Down) { owner.SetScroll(owner.scrollOffset + Theme.S(28)); e.Handled = true; }
                    else if (e.KeyCode == Keys.Up) { owner.SetScroll(owner.scrollOffset - Theme.S(28)); e.Handled = true; }
                    else if (e.KeyCode == Keys.PageDown) { owner.SetScroll(owner.scrollOffset + Math.Max(Theme.S(40), owner.ViewHeight - Theme.S(30))); e.Handled = true; }
                    else if (e.KeyCode == Keys.PageUp) { owner.SetScroll(owner.scrollOffset - Math.Max(Theme.S(40), owner.ViewHeight - Theme.S(30))); e.Handled = true; }
                }
                base.OnKeyDown(e);
            }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                if (owner.device != null)
                {
                    int steps = e.Delta / 120;
                    if (steps == 0) steps = e.Delta > 0 ? 1 : -1;
                    owner.SetScroll(owner.scrollOffset - steps * Theme.S(52));
                }
                base.OnMouseWheel(e);
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                if (owner.hoverService != null) { owner.hoverService = null; Invalidate(); }
                Cursor = Cursors.Default;
                base.OnMouseLeave(e);
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                if (owner.draggingThumb)
                {
                    Rectangle track = owner.trackRect;
                    Rectangle thumb = owner.thumbRect;
                    int range = track.Height - thumb.Height;
                    if (range > 0)
                    {
                        int maxScroll = Math.Max(0, owner.contentHeight - owner.ViewHeight);
                        int delta = (int)Math.Round((e.Y - owner.dragStartY) * (maxScroll / (double)range));
                        owner.SetScroll(owner.dragStartScroll + delta);
                        owner.UpdateScrollGeometry();
                        Invalidate();
                    }
                    base.OnMouseMove(e);
                    return;
                }
                ServiceInfo svc = owner.ServiceAt(e.Location);
                ServiceInfo newHover = svc != null && svc.IsWeb ? svc : null;
                if (newHover != owner.hoverService)
                {
                    owner.hoverService = newHover;
                    Invalidate();
                }
                Rectangle hoverThumb = owner.thumbRect;
                Cursor = owner.hoverService != null ? Cursors.Hand : (hoverThumb.Contains(e.Location) ? Cursors.Hand : Cursors.Default);
                base.OnMouseMove(e);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left && owner.device != null)
                {
                    Focus();
                    Rectangle thumb = owner.thumbRect;
                    Rectangle track = owner.trackRect;
                    if (owner.scrollVisible && thumb.Contains(e.Location))
                    {
                        owner.draggingThumb = true;
                        owner.dragStartY = e.Y;
                        owner.dragStartScroll = owner.scrollOffset;
                        Capture = true;
                        base.OnMouseDown(e);
                        return;
                    }
                    if (owner.scrollVisible && track.Contains(e.Location))
                    {
                        int page = Math.Max(Theme.S(40), owner.ViewHeight - Theme.S(40));
                        if (e.Y < thumb.Y) owner.SetScroll(owner.scrollOffset - page);
                        else if (e.Y > thumb.Bottom) owner.SetScroll(owner.scrollOffset + page);
                        base.OnMouseDown(e);
                        return;
                    }
                    ServiceInfo svc = owner.ServiceAt(e.Location);
                    if (svc != null && svc.IsWeb) owner.RaiseOpen(svc.Url(owner.device.IP));
                }
                base.OnMouseDown(e);
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                if (owner.draggingThumb)
                {
                    owner.draggingThumb = false;
                    Capture = false;
                    Invalidate();
                }
                base.OnMouseUp(e);
            }
        }

        public event EventHandler<UrlEventArgs> OpenUrlRequested;
        public event EventHandler CopyRequested;

        public DetailsPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            webButton = new UiButton();
            webButton.ButtonStyle = ButtonStyle.Primary;
            webButton.BackColor = Theme.DetailsCard;
            webButton.SetLabel("Open Web UI", Glyph.Globe);
            webButton.Visible = false;
            webButton.Click += delegate
            {
                if (device != null)
                {
                    ServiceInfo svc = device.PrimaryWebService;
                    if (svc != null) RaiseOpen(svc.Url(device.IP));
                }
            };
            Controls.Add(webButton);
            copyButton = new UiButton();
            copyButton.ButtonStyle = ButtonStyle.Secondary;
            copyButton.BackColor = Theme.DetailsCard;
            copyButton.SetLabel("Copy info", Glyph.Copy);
            copyButton.Visible = false;
            copyButton.Click += delegate
            {
                EventHandler handler = CopyRequested;
                if (handler != null) handler(this, EventArgs.Empty);
            };
            Controls.Add(copyButton);
            view = new ContentView(this);
            view.BackColor = Theme.DetailsCard;
            view.Visible = false;
            Controls.Add(view);
            controlsReady = true;
            tips.AutoPopDelay = 7000;
            tips.ShowAlways = true;
        }

        public DeviceInfo Device { get { return device; } }

        /// <summary>Re-reads theme colours after a light/dark switch.</summary>
        public void ApplyTheme()
        {
            BackColor = Theme.Bg;
            webButton.BackColor = Theme.DetailsCard;
            copyButton.BackColor = Theme.DetailsCard;
            view.BackColor = Theme.DetailsCard;
            view.Invalidate();
            Invalidate(true);
        }

        public void SetDevice(DeviceInfo value)
        {
            device = value;
            scrollOffset = 0;
            hoverService = null;
            webButton.Visible = device != null;
            copyButton.Visible = device != null;
            view.Visible = device != null;
            webButton.Enabled = device != null && device.HasWebInterface;
            copyButton.Enabled = device != null;
            if (device != null)
            {
                ServiceInfo web = device.PrimaryWebService;
                tips.SetToolTip(webButton, web != null ? "Open " + web.Url(device.IP) + " in your browser" : "No web interface was detected on this device.");
                tips.SetToolTip(copyButton, "Copy this device's details to the clipboard.");
            }
            PerformLayout();
            view.Invalidate();
            Invalidate();
        }

        public void RefreshDevice(DeviceInfo value)
        {
            if (value == null) { SetDevice(null); return; }
            device = value;
            view.Visible = true;
            webButton.Enabled = device.HasWebInterface;
            ServiceInfo web = device.PrimaryWebService;
            tips.SetToolTip(webButton, web != null ? "Open " + web.Url(device.IP) + " in your browser" : "No web interface was detected on this device.");
            view.Invalidate();
            Invalidate();
        }

        private void RaiseOpen(string url)
        {
            EventHandler<UrlEventArgs> handler = OpenUrlRequested;
            if (handler != null)
            {
                UrlEventArgs args = new UrlEventArgs();
                args.Url = url;
                handler(this, args);
            }
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (!controlsReady) return;
            int p = Theme.S(pad);
            int buttonH = Theme.S(38);
            int buttonY = Height - Theme.S(14) - buttonH;
            int copyW = Theme.S(108);
            int gap = Theme.S(8);
            int innerW = Math.Max(40, Width - p * 2);
            copyButton.SetBounds(Width - p - copyW, buttonY, copyW, buttonH);
            webButton.SetBounds(p, buttonY, Math.Max(40, innerW - copyW - gap), buttonH);
            view.SetBounds(Theme.S(1), ContentTop, Math.Max(0, Width - Theme.S(2)), Math.Max(0, ViewHeight));
        }

        private static string ServiceProtocol(ServiceInfo s)
        {
            if (s.Protocol == "mdns") return "mdns";
            if (s.Protocol == "upnp") return "upnp";
            return "tcp";
        }

        private void AddRow(List<Block> list, string label, string value, Font font, Color color)
        {
            Block b = new Block();
            b.Kind = BlockKind.Row;
            b.Label = label;
            b.Text = string.IsNullOrEmpty(value) ? "\u2014" : value;
            b.ValueFont = font;
            b.ValueColor = color;
            list.Add(b);
        }

        private void AddNote(List<Block> list, string text)
        {
            Block b = new Block();
            b.Kind = BlockKind.Note;
            b.Text = text;
            list.Add(b);
        }

        private void AddSection(List<Block> list, string title, bool first)
        {
            Block b = new Block();
            b.Kind = BlockKind.Section;
            b.Label = title;
            b.First = first;
            list.Add(b);
        }

        private void AddService(List<Block> list, ServiceInfo svc)
        {
            Block b = new Block();
            b.Kind = BlockKind.Service;
            b.Service = svc;
            list.Add(b);
        }

        private static string FirstNonEmpty(params string[] values)
        {
            foreach (string v in values) if (!string.IsNullOrEmpty(v)) return v;
            return "";
        }

        private static string ShortDeviceType(string urn)
        {
            if (string.IsNullOrEmpty(urn)) return "";
            string[] parts = urn.Split(new char[] { ':' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2) return parts[parts.Length - 2] + "  \u00b7  v" + parts[parts.Length - 1];
            return parts.Length == 1 ? parts[0] : "";
        }

        private string NamesSummary(DeviceInfo d)
        {
            List<string> names = new List<string>();
            Action<string> add = delegate(string n)
            {
                if (string.IsNullOrEmpty(n)) return;
                if (!names.Any(x => string.Equals(x, n, StringComparison.OrdinalIgnoreCase))) names.Add(n);
            };
            add(d.BestHostName);
            add(d.UpnpFriendlyName);
            add(d.MdnsFriendlyName);
            add(d.Hostname);
            add(d.NetBiosName);
            add(d.MdnsName);
            return string.Join("  \u00b7  ", names.ToArray());
        }

        private void BuildContent(Graphics g, int contentWidth)
        {
            blocks.Clear();
            if (device == null) { contentHeight = 0; return; }
            DeviceInfo d = device;
            List<Block> list = blocks;

            AddSection(list, "OVERVIEW", true);
            AddRow(list, "IP address", d.IP, Theme.Mono, Theme.Text);
            AddRow(list, "MAC address", string.IsNullOrEmpty(d.MAC) ? "Not available" : d.MAC, Theme.Mono, Theme.TextSoft);
            string vendor = !string.IsNullOrEmpty(d.Vendor) ? d.Vendor : (d.RandomizedMac ? "Private / locally administered MAC" : (d.UpnpManufacturer.Length > 0 ? d.UpnpManufacturer + " (UPnP)" : "Unknown"));
            AddRow(list, "Vendor", vendor, Theme.Body, Theme.Text);
            AddRow(list, "Device type", d.DeviceType, Theme.Body, Theme.Text);
            AddRow(list, "System", string.IsNullOrEmpty(d.OS) ? "Not identified" : d.OS, Theme.Body, Theme.TextSoft);
            string names = NamesSummary(d);
            if (d.IsLocal) AddRow(list, "Name", Environment.MachineName, Theme.Body, Theme.Text);
            else AddRow(list, "Known names", names.Length > 0 ? names : "Not resolved", Theme.Body, names.Length > 0 ? Theme.TextSoft : Theme.Muted);
            string response = d.LatencyMs >= 0 ? d.LatencyMs + " ms" + (d.TTL > 0 ? "  \u00b7  TTL " + d.TTL : "") : "ARP reply  \u00b7  no ICMP response";
            AddRow(list, "Response", response, Theme.Body, Theme.TextSoft);
            AddRow(list, "Discovery", string.Join("  +  ", d.Sources.ToArray()), Theme.Body, Theme.TextSoft);

            bool hasUpnp = !string.IsNullOrEmpty(d.UpnpFriendlyName) || !string.IsNullOrEmpty(d.UpnpManufacturer) || !string.IsNullOrEmpty(d.UpnpModel) || !string.IsNullOrEmpty(d.UpnpModelNumber) || !string.IsNullOrEmpty(d.UpnpDeviceType) || !string.IsNullOrEmpty(d.UpnpServer);
            if (hasUpnp)
            {
                AddSection(list, "UPnP DESCRIPTION", false);
                if (!string.IsNullOrEmpty(d.UpnpFriendlyName)) AddRow(list, "Friendly name", d.UpnpFriendlyName, Theme.Body, Theme.Text);
                if (!string.IsNullOrEmpty(d.UpnpManufacturer)) AddRow(list, "Manufacturer", d.UpnpManufacturer, Theme.Body, Theme.TextSoft);
                string model = (d.UpnpModel + (string.IsNullOrEmpty(d.UpnpModelNumber) ? "" : "  (" + d.UpnpModelNumber + ")")).Trim();
                if (model.Length > 0) AddRow(list, "Model", model, Theme.Body, Theme.Text);
                string dtype = ShortDeviceType(d.UpnpDeviceType);
                if (dtype.Length > 0) AddRow(list, "Device class", dtype, Theme.Body, Theme.TextSoft);
                if (!string.IsNullOrEmpty(d.UpnpServer)) AddRow(list, "Server", d.UpnpServer, Theme.Small, Theme.Dim);
            }

            bool hasMdns = !string.IsNullOrEmpty(d.MdnsName) || !string.IsNullOrEmpty(d.MdnsFriendlyName) || !string.IsNullOrEmpty(d.MdnsModel) || d.MdnsServiceTypes.Count > 0;
            if (hasMdns)
            {
                AddSection(list, "mDNS / BONJOUR", false);
                if (!string.IsNullOrEmpty(d.MdnsName)) AddRow(list, "Host name", d.MdnsName + ".local", Theme.Body, Theme.TextSoft);
                if (!string.IsNullOrEmpty(d.MdnsFriendlyName)) AddRow(list, "Friendly name", d.MdnsFriendlyName, Theme.Body, Theme.Text);
                if (!string.IsNullOrEmpty(d.MdnsModel)) AddRow(list, "Model", d.MdnsModel, Theme.Body, Theme.TextSoft);
                if (d.MdnsServiceTypes.Count > 0)
                {
                    List<string> friendly = d.MdnsServiceTypes.Where(t => t != "_services._dns-sd._udp.local").Select(MdnsDiscovery.FriendlyServiceName).Distinct().ToList();
                    if (friendly.Count > 0) AddRow(list, "Advertising", string.Join("  \u00b7  ", friendly.ToArray()), Theme.Body, Theme.TextSoft);
                }
            }

            AddSection(list, "OPEN SERVICES" + (d.Services.Count > 0 ? "  \u00b7  " + d.Services.Count : ""), false);
            if (d.Services.Count == 0) AddNote(list, "No open services were detected on this device.");
            foreach (ServiceInfo svc in d.Services) AddService(list, svc);

            int labelW = Theme.S(labelWidth);
            int valueW = Math.Max(Theme.S(60), contentWidth - labelW - Theme.S(10));
            int y = 0;
            foreach (Block b in list)
            {
                b.Y = y;
                if (b.Kind == BlockKind.Section)
                {
                    b.Height = b.First ? Theme.S(24) : Theme.S(40);
                }
                else if (b.Kind == BlockKind.Row)
                {
                    Size vs = TextRenderer.MeasureText(g, b.Text, b.ValueFont, new Size(valueW, Theme.S(400)), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                    b.Height = Math.Max(Theme.S(24), vs.Height + Theme.S(7));
                }
                else if (b.Kind == BlockKind.Note)
                {
                    b.Height = Theme.S(26);
                }
                else
                {
                    bool hasDetail = !string.IsNullOrEmpty(b.Service.Title) || !string.IsNullOrEmpty(b.Service.Banner);
                    b.Height = hasDetail ? Theme.S(43) : Theme.S(30);
                }
                y += b.Height;
            }
            contentHeight = y + Theme.S(6);
        }

        private int ViewHeight
        {
            get
            {
                int top = Theme.S(pad) + Theme.S(headerHeight) + Theme.S(6);
                int bottom = Height - Theme.S(actionHeight);
                return Math.Max(0, bottom - top);
            }
        }

        private int ContentTop { get { return Theme.S(pad) + Theme.S(headerHeight) + Theme.S(6); } }

        private void UpdateScrollGeometry()
        {
            int viewH = ViewHeight;
            int trackX = Width - Theme.S(13);
            int trackY = Theme.S(2);
            trackRect = new Rectangle(trackX, trackY, Theme.S(5), Math.Max(0, viewH - Theme.S(4)));
            scrollVisible = contentHeight > viewH && viewH > 0;
            if (scrollVisible)
            {
                int thumbH = Math.Max(Theme.S(26), (int)Math.Round(trackRect.Height * (viewH / (double)contentHeight)));
                thumbH = Math.Min(thumbH, trackRect.Height);
                int maxScroll = Math.Max(1, contentHeight - viewH);
                int thumbY = trackRect.Y + (int)Math.Round((trackRect.Height - thumbH) * (scrollOffset / (double)maxScroll));
                thumbRect = new Rectangle(trackRect.X, thumbY, trackRect.Width, thumbH);
            }
            else
            {
                thumbRect = Rectangle.Empty;
            }
        }

        private void ClampScroll()
        {
            int max = Math.Max(0, contentHeight - ViewHeight);
            if (scrollOffset > max) scrollOffset = max;
            if (scrollOffset < 0) scrollOffset = 0;
        }

        private void SetScroll(int value)
        {
            int before = scrollOffset;
            scrollOffset = value;
            ClampScroll();
            if (before != scrollOffset) { view.Invalidate(); Invalidate(); }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.Up || key == Keys.Down || key == Keys.PageUp || key == Keys.PageDown) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Down) { SetScroll(scrollOffset + Theme.S(28)); e.Handled = true; }
            else if (e.KeyCode == Keys.Up) { SetScroll(scrollOffset - Theme.S(28)); e.Handled = true; }
            else if (e.KeyCode == Keys.PageDown) { SetScroll(scrollOffset + Math.Max(Theme.S(40), ViewHeight - Theme.S(30))); e.Handled = true; }
            else if (e.KeyCode == Keys.PageUp) { SetScroll(scrollOffset - Math.Max(Theme.S(40), ViewHeight - Theme.S(30))); e.Handled = true; }
            base.OnKeyDown(e);
        }

        private ServiceInfo ServiceAt(Point p)
        {
            if (device == null || p.Y < 0 || p.Y >= ViewHeight) return null;
            foreach (Block b in blocks)
            {
                if (b.Kind != BlockKind.Service) continue;
                Rectangle r = new Rectangle(0, b.Y - scrollOffset, Math.Max(0, Width - Theme.S(2)), b.Height);
                if (r.Contains(p)) return b.Service;
            }
            return null;
        }

        /// <summary>Draws the scrollable content and its scrollbar inside the child viewport.</summary>
        private void PaintContent(Graphics g, Control viewport)
        {
            if (device == null) return;
            int contentW = Math.Max(60, Width - Theme.S(pad) * 2 - Theme.S(12));
            BuildContent(g, contentW);
            ClampScroll();
            UpdateScrollGeometry();
            DrawBlocks(g, 0, viewport.Height);
            if (scrollVisible && !thumbRect.IsEmpty)
            {
                using (GraphicsPath tp = Theme.RoundRect(trackRect, trackRect.Width / 2f))
                using (SolidBrush tb = new SolidBrush(Theme.ScrollTrack))
                    g.FillPath(tb, tp);
                using (GraphicsPath thp = Theme.RoundRect(thumbRect, thumbRect.Width / 2f))
                using (SolidBrush hb = new SolidBrush(draggingThumb ? Theme.ScrollThumbHover : Theme.ScrollThumb))
                    g.FillPath(hb, thp);
            }
        }

        private void DrawHeader(Graphics g)
        {
            if (device == null) return;
            int p = Theme.S(pad);
            int right = Width - p;
            Color cat = Theme.CategoryColor(device.Category);
            int tile = Theme.S(44);
            RectangleF tileRect = new RectangleF(p, Theme.S(pad), tile, tile);
            using (GraphicsPath tp = Theme.RoundRect(tileRect, Theme.S(12)))
            using (SolidBrush tb = new SolidBrush(Theme.Alpha(cat, 28)))
            using (Pen tpen = new Pen(Theme.Alpha(cat, 80), Math.Max(1f, Theme.Sf(1))))
            {
                g.FillPath(tb, tp);
                g.DrawPath(tpen, tp);
            }
            string glyph = Theme.CategoryGlyph(device.Category);
            Size gs = Theme.Measure(g, glyph, Theme.IconLarge);
            Theme.DrawText(g, glyph, Theme.IconLarge, cat, new Rectangle((int)tileRect.X + (tile - gs.Width) / 2, (int)tileRect.Y + (tile - gs.Height) / 2, gs.Width + 2, gs.Height + 2),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            // Online pill
            string online = device.IsOnline ? "Online" : "Offline";
            Size os = Theme.Measure(g, online, Theme.Tiny);
            int pillW = Theme.S(14) + Theme.S(7) + Theme.S(6) + os.Width + Theme.S(10);
            int pillH = Theme.S(22);
            RectangleF pill = new RectangleF(right - pillW, Theme.S(pad) + Theme.S(2), pillW, pillH);
            using (GraphicsPath pp = Theme.RoundRect(pill, pillH / 2f))
            using (SolidBrush pb = new SolidBrush(Theme.Alpha(Theme.Green, 24)))
            using (Pen ppen = new Pen(Theme.Alpha(Theme.Green, 80), Math.Max(1f, Theme.Sf(1))))
            {
                g.FillPath(pb, pp);
                g.DrawPath(ppen, pp);
            }
            using (SolidBrush dot = new SolidBrush(Theme.Green))
                g.FillEllipse(dot, pill.X + Theme.S(9), pill.Y + (pillH - Theme.Sf(6)) / 2f, Theme.Sf(6), Theme.Sf(6));
            Theme.DrawText(g, online, Theme.Tiny, Theme.Green, new Rectangle((int)pill.X + Theme.S(20), (int)pill.Y + (pillH - os.Height) / 2, os.Width + 2, os.Height + 2),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            int titleX = p + tile + Theme.S(12);
            int titleRight = (int)pill.X - Theme.S(8);
            string name = string.IsNullOrEmpty(device.Name) ? device.IP : device.Name;
            name = Theme.Fit(g, name, Theme.H2, Math.Max(Theme.S(40), titleRight - titleX));
            Theme.DrawText(g, name, Theme.H2, Theme.Text, new Rectangle(titleX, Theme.S(pad) + Theme.S(2), titleRight - titleX, Theme.S(22)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            string meta = device.IP + "  \u00b7  " + device.DeviceType;
            if (device.IsGateway) meta += "  \u00b7  Gateway";
            else if (device.IsLocal) meta += "  \u00b7  This PC";
            meta = Theme.Fit(g, meta, Theme.Small, Math.Max(Theme.S(40), right - titleX));
            Theme.DrawText(g, meta, Theme.Small, Theme.Dim, new Rectangle(titleX, Theme.S(pad) + Theme.S(26), right - titleX, Theme.S(18)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }

        private void DrawBlocks(Graphics g, int viewTop, int viewHeight)
        {
            if (device == null) return;
            int p = Theme.S(pad);
            int contentW = Math.Max(60, Width - p * 2 - Theme.S(12));
            int labelW = Theme.S(labelWidth);
            int valueX = p + labelW;
            int valueW = Math.Max(Theme.S(50), contentW - labelW - Theme.S(6));
            foreach (Block b in blocks)
            {
                int y = viewTop + b.Y - scrollOffset;
                if (y + b.Height <= viewTop || y >= viewTop + viewHeight) continue;
                if (b.Kind == BlockKind.Section)
                {
                    int textY = y + (b.First ? Theme.S(2) : Theme.S(18));
                    Size ss = Theme.Measure(g, b.Label, Theme.Tiny);
                    Theme.DrawText(g, b.Label, Theme.Tiny, Theme.Accent, new Rectangle(p, textY, ss.Width + 2, ss.Height + 2),
                        TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                    int lineY = textY + ss.Height / 2;
                    using (Pen line = new Pen(Theme.Border, Math.Max(1f, Theme.Sf(1))))
                        g.DrawLine(line, p + ss.Width + Theme.S(9), lineY, Width - p, lineY);
                }
                else if (b.Kind == BlockKind.Row)
                {
                    Theme.DrawText(g, b.Label, Theme.Small, Theme.Dim, new Rectangle(p, y + Theme.S(3), labelW - Theme.S(4), Theme.S(18)),
                        TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                    Theme.DrawText(g, b.Text, b.ValueFont, b.ValueColor, new Rectangle(valueX, y + Theme.S(2), valueW, b.Height - Theme.S(2)),
                        TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                }
                else if (b.Kind == BlockKind.Note)
                {
                    Theme.DrawText(g, b.Text, Theme.Small, Theme.Muted, new Rectangle(p, y + Theme.S(2), contentW, b.Height - Theme.S(2)),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                }
                else if (b.Kind == BlockKind.Service && b.Service != null)
                {
                    ServiceInfo svc = b.Service;
                    bool hover = svc == hoverService && svc.IsWeb;
                    Rectangle rowRect = new Rectangle(p, y, contentW, b.Height - Theme.S(2));
                    if (hover)
                    {
                        using (GraphicsPath hp = Theme.RoundRect(rowRect, Theme.S(8)))
                        using (SolidBrush hb = new SolidBrush(Theme.Hover))
                            g.FillPath(hb, hp);
                    }
                    string proto = ServiceProtocol(svc);
                    string badgeText = svc.Port + "/" + proto;
                    int badgeW = Theme.S(68), badgeH = Theme.S(21);
                    RectangleF badge = new RectangleF(p + Theme.S(2), y + Theme.S(3), badgeW, badgeH);
                    Color badgeColor = svc.IsWeb ? Theme.Accent : Theme.TextSoft;
                    using (GraphicsPath bp = Theme.RoundRect(badge, Theme.S(6)))
                    using (SolidBrush bb = new SolidBrush(Theme.BadgeBg))
                    using (Pen bpen = new Pen(Theme.Alpha(svc.IsWeb ? Theme.Accent : Theme.BorderLight, svc.IsWeb ? 80 : 180), Math.Max(1f, Theme.Sf(1))))
                    {
                        g.FillPath(bb, bp);
                        g.DrawPath(bpen, bp);
                    }
                    Theme.DrawText(g, badgeText, Theme.MonoSmall, badgeColor, new Rectangle((int)badge.X, (int)badge.Y, (int)badge.Width, (int)badge.Height),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

                    int sx = p + Theme.S(80);
                    int sRight = Width - p - Theme.S(4);
                    Size nameSize = Theme.Measure(g, svc.Name, Theme.BodyStrong);
                    string detail = FirstNonEmpty(svc.Title, svc.Banner);
                    bool hasDetail = detail.Length > 0;
                    int iconW = svc.IsWeb ? Theme.S(18) : 0;
                    Rectangle nameRect = new Rectangle(sx, y + Theme.S(2), Math.Max(Theme.S(30), sRight - sx - iconW), Theme.S(19));
                    string nameFitted = Theme.Fit(g, svc.Name, Theme.BodyStrong, nameRect.Width);
                    Theme.DrawText(g, nameFitted, Theme.BodyStrong, svc.IsWeb ? Theme.Text : Theme.TextSoft, nameRect,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                    if (svc.IsWeb)
                    {
                        Size gl = Theme.Measure(g, Glyph.Link, Theme.IconSmall);
                        Theme.DrawText(g, Glyph.Link, Theme.IconSmall, hover ? Theme.Accent : Theme.Muted, new Rectangle(sRight - gl.Width, y + Theme.S(2) + (Theme.S(19) - gl.Height) / 2, gl.Width + 2, gl.Height + 2),
                            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                    }
                    if (hasDetail)
                    {
                        string fittedDetail = Theme.Fit(g, detail, Theme.Small, sRight - sx);
                        Theme.DrawText(g, fittedDetail, Theme.Small, Theme.Dim, new Rectangle(sx, y + Theme.S(21), sRight - sx, Theme.S(18)),
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                    }
                }
            }
        }

        private void DrawEmpty(Graphics g)
        {
            int cx = Width / 2;
            int cy = Height / 2 - Theme.S(50);
            int box = Theme.S(62);
            RectangleF tile = new RectangleF(cx - box / 2f, cy, box, box);
            using (GraphicsPath tp = Theme.RoundRect(tile, Theme.S(18)))
            using (SolidBrush tb = new SolidBrush(Theme.EmptyTile))
            using (Pen tpen = new Pen(Theme.BorderLight, Math.Max(1f, Theme.Sf(1))))
            {
                g.FillPath(tb, tp);
                g.DrawPath(tpen, tp);
            }
            Size gs = Theme.Measure(g, Glyph.Search, Theme.IconLarge);
            Theme.DrawText(g, Glyph.Search, Theme.IconLarge, Theme.Accent, new Rectangle((int)tile.X + (box - gs.Width) / 2, (int)tile.Y + (box - gs.Height) / 2, gs.Width + 2, gs.Height + 2),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            string title = "Select a device";
            string msg = "Pick a device from the inventory to inspect its addresses, services and discovery fingerprint.";
            Size ts = Theme.Measure(g, title, Theme.H2);
            int textW = Math.Max(Theme.S(180), Width - Theme.S(64));
            int ty = (int)tile.Bottom + Theme.S(22);
            Theme.DrawText(g, title, Theme.H2, Theme.Text, new Rectangle(cx - textW / 2, ty, textW, ts.Height + Theme.S(4)),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            Size ms = TextRenderer.MeasureText(g, msg, Theme.Body, new Size(textW, Theme.S(200)), TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            Theme.DrawText(g, msg, Theme.Body, Theme.Dim, new Rectangle(cx - textW / 2, ty + ts.Height + Theme.S(10), textW, ms.Height + Theme.S(8)),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Theme.Bg);
            RectangleF card = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float radius = Theme.S(14);
            using (GraphicsPath path = Theme.RoundRect(card, radius))
            using (SolidBrush bg = new SolidBrush(Theme.DetailsCard))
            using (Pen pen = new Pen(Theme.Alpha(Theme.BorderLight, 170), Math.Max(1f, Theme.Sf(1))))
            {
                g.FillPath(bg, path);
                g.DrawPath(pen, path);
                if (device == null)
                {
                    DrawEmpty(g);
                    return;
                }
                g.SetClip(path, CombineMode.Intersect);
                DrawHeader(g);
                int p = Theme.S(pad);
                int actionTop = Height - Theme.S(actionHeight);
                using (Pen sep = new Pen(Theme.Border, Math.Max(1f, Theme.Sf(1))))
                    g.DrawLine(sep, p, actionTop, Width - p, actionTop);
                g.ResetClip();
                using (GraphicsPath outline = Theme.RoundRect(card, radius))
                using (Pen outer = new Pen(Theme.Alpha(Theme.BorderLight, 200), Math.Max(1f, Theme.Sf(1))))
                    g.DrawPath(outer, outline);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace PowerEyes
{
    internal enum DeviceSortColumn { Name, IP, Mac, Type, OS, Services }
    internal enum ListColumnKind { Device, IP, Mac, Type, OS, Services }

    internal class DeviceMenuEventArgs : EventArgs
    {
        public DeviceInfo Device;
        public Point ScreenLocation;
    }

    internal class DeviceListControl : Control
    {
        private class ListColumn
        {
            public ListColumnKind Kind;
            public Rectangle Rect;
            public DeviceSortColumn Sort;
        }

        private readonly List<DeviceInfo> items = new List<DeviceInfo>();
        private readonly List<ListColumn> columns = new List<ListColumn>();
        private List<DeviceInfo> source = new List<DeviceInfo>();
        private DeviceSortColumn sortColumn = DeviceSortColumn.IP;
        private bool sortAscending = true;
        private string selectedIp = "";
        private int scrollOffset;
        private int hoverIndex = -1;
        private int hoverHeader = -1;
        private bool draggingThumb;
        private int dragStartY;
        private int dragStartScroll;
        private Rectangle trackRect;
        private Rectangle thumbRect;
        private bool scrollVisible;
        private int contentHeight;
        private int visibleRows;
        private int headerH;
        private int footerH;
        private int rowH;
        private int pad;
        private string footerLeft = "";
        private string footerRight = "";
        private string emptyTitle = "Ready when you are";
        private string emptyMessage = "Choose a network and press Start scan to discover devices on your LAN.";
        private bool emptyScanning;
        private readonly Timer emptyTimer = new Timer();
        private float emptyAngle;

        public event EventHandler SelectionChanged;
        public event EventHandler DeviceActivated;
        public event EventHandler<DeviceMenuEventArgs> ContextRequested;

        public DeviceListControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Theme.Bg;
            TabStop = true;
            emptyTimer.Interval = 40;
            emptyTimer.Tick += delegate
            {
                if (emptyScanning && items.Count == 0)
                {
                    emptyAngle += 4.5f;
                    if (emptyAngle >= 360f) emptyAngle -= 360f;
                    Invalidate();
                }
            };
        }

        public DeviceInfo SelectedDevice
        {
            get
            {
                if (string.IsNullOrEmpty(selectedIp)) return null;
                for (int i = 0; i < items.Count; i++) if (items[i].IP == selectedIp) return items[i];
                return null;
            }
        }

        public int ItemCount { get { return items.Count; } }
        public DeviceSortColumn SortColumn { get { return sortColumn; } }

        /// <summary>Re-reads theme colours after a light/dark switch.</summary>
        public void ApplyTheme()
        {
            BackColor = Theme.Bg;
            Invalidate();
        }

        public void SetItems(IEnumerable<DeviceInfo> values)
        {
            source = values != null ? new List<DeviceInfo>(values) : new List<DeviceInfo>();
            RebuildView(true);
        }

        public void SetFooter(string left, string right)
        {
            footerLeft = left ?? "";
            footerRight = right ?? "";
            Invalidate();
        }

        public void SetEmptyState(string title, string message, bool scanning)
        {
            emptyTitle = title ?? "";
            emptyMessage = message ?? "";
            bool changed = emptyScanning != scanning;
            emptyScanning = scanning;
            if (emptyScanning && items.Count == 0 && !emptyTimer.Enabled) emptyTimer.Start();
            if (!emptyScanning) emptyTimer.Stop();
            if (changed || items.Count == 0) Invalidate();
        }

        public void SelectIp(string ip)
        {
            ip = ip ?? "";
            if (selectedIp == ip) return;
            selectedIp = ip;
            EnsureVisible();
            Invalidate();
            RaiseSelectionChanged();
        }

        public void SelectFirst()
        {
            if (items.Count == 0) return;
            if (!string.IsNullOrEmpty(selectedIp) && items.Any(d => d.IP == selectedIp)) return;
            SelectIp(items[0].IP);
        }

        public void ClearSelection()
        {
            if (string.IsNullOrEmpty(selectedIp)) return;
            selectedIp = "";
            Invalidate();
            RaiseSelectionChanged();
        }

        private void RaiseSelectionChanged()
        {
            EventHandler handler = SelectionChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        private int CompareDevices(DeviceInfo a, DeviceInfo b)
        {
            int result;
            switch (sortColumn)
            {
                case DeviceSortColumn.Name:
                    result = string.Compare(a.Name ?? "", b.Name ?? "", StringComparison.OrdinalIgnoreCase);
                    break;
                case DeviceSortColumn.Mac:
                    result = string.Compare(a.MAC ?? "", b.MAC ?? "", StringComparison.OrdinalIgnoreCase);
                    break;
                case DeviceSortColumn.Type:
                    result = string.Compare(a.Category ?? "", b.Category ?? "", StringComparison.OrdinalIgnoreCase);
                    if (result == 0) result = string.Compare(a.DeviceType ?? "", b.DeviceType ?? "", StringComparison.OrdinalIgnoreCase);
                    break;
                case DeviceSortColumn.OS:
                    result = string.Compare(a.OS ?? "", b.OS ?? "", StringComparison.OrdinalIgnoreCase);
                    break;
                case DeviceSortColumn.Services:
                    result = a.Services.Count.CompareTo(b.Services.Count);
                    break;
                default:
                    result = NetUtil.ToLong(a.IP).CompareTo(NetUtil.ToLong(b.IP));
                    break;
            }
            if (result != 0) return sortAscending ? result : -result;
            return NetUtil.ToLong(a.IP).CompareTo(NetUtil.ToLong(b.IP));
        }

        private void RebuildView(bool preserveScroll)
        {
            items.Clear();
            items.AddRange(source);
            items.Sort(CompareDevices);
            if (!string.IsNullOrEmpty(selectedIp) && !items.Any(d => d.IP == selectedIp)) selectedIp = "";
            if (!preserveScroll) scrollOffset = 0;
            RecalcGeometry();
            ClampScroll();
            if (emptyScanning && items.Count == 0) emptyTimer.Start(); else emptyTimer.Stop();
            hoverIndex = -1;
            Invalidate();
        }

        private void RecalcGeometry()
        {
            pad = Theme.S(8);
            headerH = Theme.S(34);
            footerH = Theme.S(30);
            rowH = Theme.S(Theme.RowHeight);
            contentHeight = items.Count * rowH;
            int bodyH = Math.Max(0, Height - headerH - footerH);
            visibleRows = rowH > 0 ? bodyH / rowH : 0;
            scrollVisible = items.Count > visibleRows && visibleRows > 0;
            columns.Clear();
            int left = Theme.S(10);
            int gutter = scrollVisible ? Theme.S(11) : 0;
            int available = Math.Max(100, Width - left - Theme.S(12) - gutter);

            List<ListColumnKind> kinds = new List<ListColumnKind>();
            if (Width >= Theme.S(960))
                kinds.AddRange(new ListColumnKind[] { ListColumnKind.Device, ListColumnKind.IP, ListColumnKind.Mac, ListColumnKind.Type, ListColumnKind.OS, ListColumnKind.Services });
            else if (Width >= Theme.S(760))
                kinds.AddRange(new ListColumnKind[] { ListColumnKind.Device, ListColumnKind.IP, ListColumnKind.Mac, ListColumnKind.Type, ListColumnKind.Services });
            else if (Width >= Theme.S(640))
                kinds.AddRange(new ListColumnKind[] { ListColumnKind.Device, ListColumnKind.IP, ListColumnKind.Type, ListColumnKind.Services });
            else
                kinds.AddRange(new ListColumnKind[] { ListColumnKind.Device, ListColumnKind.IP, ListColumnKind.Type });

            Dictionary<ListColumnKind, int> fixedWidths = new Dictionary<ListColumnKind, int>();
            fixedWidths[ListColumnKind.IP] = Theme.S(132);
            fixedWidths[ListColumnKind.Mac] = Theme.S(146);
            fixedWidths[ListColumnKind.Type] = Theme.S(136);
            fixedWidths[ListColumnKind.OS] = Theme.S(112);
            fixedWidths[ListColumnKind.Services] = Theme.S(128);
            int fixedSum = 0;
            foreach (ListColumnKind k in kinds) if (k != ListColumnKind.Device) fixedSum += fixedWidths[k];
            int flex = available - fixedSum;
            if (flex < Theme.S(110))
            {
                // Drop secondary columns if the window became unusually narrow.
                while (kinds.Count > 2 && flex < Theme.S(120))
                {
                    ListColumnKind last = kinds[kinds.Count - 1];
                    if (last == ListColumnKind.Device) break;
                    kinds.RemoveAt(kinds.Count - 1);
                    fixedSum -= fixedWidths[last];
                    flex = available - fixedSum;
                }
            }
            int x = left;
            foreach (ListColumnKind k in kinds)
            {
                ListColumn c = new ListColumn();
                c.Kind = k;
                int w = k == ListColumnKind.Device ? Math.Max(Theme.S(90), flex) : fixedWidths[k];
                c.Rect = new Rectangle(x, 0, w, headerH);
                switch (k)
                {
                    case ListColumnKind.Device: c.Sort = DeviceSortColumn.Name; break;
                    case ListColumnKind.IP: c.Sort = DeviceSortColumn.IP; break;
                    case ListColumnKind.Mac: c.Sort = DeviceSortColumn.Mac; break;
                    case ListColumnKind.Type: c.Sort = DeviceSortColumn.Type; break;
                    case ListColumnKind.OS: c.Sort = DeviceSortColumn.OS; break;
                    default: c.Sort = DeviceSortColumn.Services; break;
                }
                columns.Add(c);
                x += w;
            }

            trackRect = new Rectangle(Width - Theme.S(11), headerH + Theme.S(6), Theme.S(5), Math.Max(0, bodyH - Theme.S(12)));
            if (scrollVisible && bodyH > 0 && contentHeight > 0)
            {
                int thumbH = Math.Max(Theme.S(28), (int)Math.Round(trackRect.Height * (visibleRows / (double)items.Count)));
                thumbH = Math.Min(thumbH, trackRect.Height);
                int maxScroll = Math.Max(1, (items.Count - visibleRows) * rowH);
                int thumbY = trackRect.Y + (int)Math.Round((trackRect.Height - thumbH) * (scrollOffset / (double)maxScroll));
                thumbRect = new Rectangle(trackRect.X, thumbY, trackRect.Width, thumbH);
            }
            else
            {
                thumbRect = Rectangle.Empty;
            }
        }

        private int BodyHeight { get { return Math.Max(0, Height - headerH - footerH); } }

        private void ClampScroll()
        {
            int maxScroll = Math.Max(0, (items.Count - visibleRows) * rowH);
            if (scrollOffset > maxScroll) scrollOffset = maxScroll;
            if (scrollOffset < 0) scrollOffset = 0;
            if (rowH > 0) scrollOffset = (scrollOffset / rowH) * rowH;
        }

        private void SetScroll(int value)
        {
            int before = scrollOffset;
            scrollOffset = value;
            ClampScroll();
            if (before != scrollOffset)
            {
                RecalcGeometry();
                Invalidate();
            }
        }

        private void EnsureVisible()
        {
            if (string.IsNullOrEmpty(selectedIp)) return;
            int index = items.FindIndex(d => d.IP == selectedIp);
            if (index < 0) return;
            int capacity = Math.Max(1, visibleRows);
            int first = scrollOffset / rowH;
            if (index < first) SetScroll(index * rowH);
            else if (index >= first + capacity) SetScroll((index - capacity + 1) * rowH);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            RecalcGeometry();
            ClampScroll();
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) emptyTimer.Dispose();
            base.Dispose(disposing);
        }

        private int RowIndexAt(Point p)
        {
            if (p.Y < headerH || p.Y >= Height - footerH) return -1;
            int slot = (p.Y - headerH) / Math.Max(1, rowH);
            if (slot < 0 || slot >= visibleRows) return -1;
            int index = scrollOffset / Math.Max(1, rowH) + slot;
            if (index < 0 || index >= items.Count) return -1;
            return index;
        }

        private int HeaderIndexAt(Point p)
        {
            if (p.Y < 0 || p.Y >= headerH) return -1;
            for (int i = 0; i < columns.Count; i++)
                if (p.X >= columns[i].Rect.X && p.X < columns[i].Rect.Right) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (draggingThumb)
            {
                int range = trackRect.Height - thumbRect.Height;
                if (range > 0)
                {
                    int maxScroll = Math.Max(0, (items.Count - visibleRows) * rowH);
                    int delta = (int)Math.Round((e.Y - dragStartY) * (maxScroll / (double)range));
                    SetScroll(dragStartScroll + delta);
                }
                base.OnMouseMove(e);
                return;
            }
            int row = RowIndexAt(e.Location);
            int header = HeaderIndexAt(e.Location);
            if (row != hoverIndex || header != hoverHeader)
            {
                hoverIndex = row;
                hoverHeader = header;
                Invalidate();
            }
            Cursor = (header >= 0 || thumbRect.Contains(e.Location)) ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hoverIndex = -1;
            hoverHeader = -1;
            Cursor = Cursors.Default;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (thumbRect.Contains(e.Location) && scrollVisible)
                {
                    draggingThumb = true;
                    dragStartY = e.Y;
                    dragStartScroll = scrollOffset;
                    Capture = true;
                    Cursor = Cursors.SizeNS;
                    base.OnMouseDown(e);
                    return;
                }
                if (trackRect.Contains(e.Location) && scrollVisible)
                {
                    int page = Math.Max(rowH, (Math.Max(1, visibleRows) - 1) * rowH);
                    if (e.Y < thumbRect.Y) SetScroll(scrollOffset - page);
                    else if (e.Y > thumbRect.Bottom) SetScroll(scrollOffset + page);
                    base.OnMouseDown(e);
                    return;
                }
                int header = HeaderIndexAt(e.Location);
                if (header >= 0)
                {
                    Focus();
                    DeviceSortColumn col = columns[header].Sort;
                    if (sortColumn == col) sortAscending = !sortAscending;
                    else
                    {
                        sortColumn = col;
                        sortAscending = col != DeviceSortColumn.Services;
                    }
                    RebuildView(false);
                    base.OnMouseDown(e);
                    return;
                }
                Focus();
                int row = RowIndexAt(e.Location);
                if (row >= 0)
                {
                    string ip = items[row].IP;
                    if (selectedIp != ip) SelectIp(ip);
                }
                else if (!ClientRectangle.Contains(e.Location))
                {
                    ClearSelection();
                }
            }
            else if (e.Button == MouseButtons.Right)
            {
                int row = RowIndexAt(e.Location);
                if (row >= 0)
                {
                    Focus();
                    string ip = items[row].IP;
                    if (selectedIp != ip) SelectIp(ip);
                    EventHandler<DeviceMenuEventArgs> handler = ContextRequested;
                    if (handler != null)
                    {
                        DeviceMenuEventArgs args = new DeviceMenuEventArgs();
                        args.Device = items[row];
                        args.ScreenLocation = PointToScreen(e.Location);
                        handler(this, args);
                    }
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (draggingThumb)
            {
                draggingThumb = false;
                Capture = false;
                Cursor = Cursors.Default;
                Invalidate();
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                int row = RowIndexAt(e.Location);
                if (row >= 0)
                {
                    EventHandler handler = DeviceActivated;
                    if (handler != null) handler(this, EventArgs.Empty);
                }
            }
            base.OnMouseDoubleClick(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (items.Count > 0)
            {
                int steps = e.Delta / 120;
                if (steps == 0) steps = e.Delta > 0 ? 1 : -1;
                SetScroll(scrollOffset - steps * rowH);
                hoverIndex = RowIndexAt(e.Location);
            }
            base.OnMouseWheel(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.Up || key == Keys.Down || key == Keys.PageUp || key == Keys.PageDown || key == Keys.Home || key == Keys.End)
                return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (items.Count == 0)
            {
                base.OnKeyDown(e);
                return;
            }
            int index = items.FindIndex(d => d.IP == selectedIp);
            int visibleCount = Math.Max(1, visibleRows);
            int target = index;
            if (e.KeyCode == Keys.Down) target = index < 0 ? 0 : Math.Min(items.Count - 1, index + 1);
            else if (e.KeyCode == Keys.Up) target = index < 0 ? 0 : Math.Max(0, index - 1);
            else if (e.KeyCode == Keys.PageDown) target = index < 0 ? 0 : Math.Min(items.Count - 1, index + visibleCount - 1);
            else if (e.KeyCode == Keys.PageUp) target = index < 0 ? 0 : Math.Max(0, index - visibleCount + 1);
            else if (e.KeyCode == Keys.Home) target = 0;
            else if (e.KeyCode == Keys.End) target = items.Count - 1;
            else if (e.KeyCode == Keys.Enter)
            {
                EventHandler handler = DeviceActivated;
                if (handler != null) handler(this, EventArgs.Empty);
                e.Handled = true;
                base.OnKeyDown(e);
                return;
            }
            if (target != index && target >= 0)
            {
                selectedIp = items[target].IP;
                EnsureVisible();
                Invalidate();
                RaiseSelectionChanged();
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        private ListColumn Column(ListColumnKind kind)
        {
            return columns.FirstOrDefault(c => c.Kind == kind);
        }

        private void DrawHeader(Graphics g)
        {
            Rectangle header = new Rectangle(0, 0, Width, headerH);
            using (SolidBrush b = new SolidBrush(Theme.HeaderBar))
                g.FillRectangle(b, header);
            using (Pen line = new Pen(Theme.Border, Math.Max(1f, Theme.Sf(1))))
                g.DrawLine(line, 0, headerH - 1, Width, headerH - 1);
            for (int i = 0; i < columns.Count; i++)
            {
                ListColumn c = columns[i];
                string text;
                switch (c.Kind)
                {
                    case ListColumnKind.Device: text = "DEVICE"; break;
                    case ListColumnKind.IP: text = "IP ADDRESS"; break;
                    case ListColumnKind.Mac: text = "MAC ADDRESS"; break;
                    case ListColumnKind.Type: text = "TYPE"; break;
                    case ListColumnKind.OS: text = "SYSTEM"; break;
                    default: text = "SERVICES"; break;
                }
                bool active = sortColumn == c.Sort;
                Color color = active ? Theme.TextSoft : (hoverHeader == i ? Theme.Text : Theme.Muted);
                int tx = c.Rect.X + (c.Kind == ListColumnKind.Device ? Theme.S(16) : Theme.S(8));
                Size ts = Theme.Measure(g, text, Theme.Tiny);
                int ty = (headerH - ts.Height) / 2;
                Theme.DrawText(g, text, Theme.Tiny, color, new Rectangle(tx, ty, ts.Width + 2, ts.Height + 2),
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                if (active)
                {
                    float ax = tx + ts.Width + Theme.S(5);
                    float ay = headerH / 2f;
                    PointF[] tri;
                    if (sortAscending) tri = new PointF[] { new PointF(ax, ay + Theme.Sf(2.5f)), new PointF(ax + Theme.Sf(7), ay + Theme.Sf(2.5f)), new PointF(ax + Theme.Sf(3.5f), ay - Theme.Sf(2.5f)) };
                    else tri = new PointF[] { new PointF(ax, ay - Theme.Sf(2.5f)), new PointF(ax + Theme.Sf(7), ay - Theme.Sf(2.5f)), new PointF(ax + Theme.Sf(3.5f), ay + Theme.Sf(2.5f)) };
                    using (SolidBrush ab = new SolidBrush(Theme.Accent))
                        g.FillPolygon(ab, tri);
                }
            }
        }

        private void DrawFooter(Graphics g)
        {
            int y = Height - footerH;
            using (SolidBrush b = new SolidBrush(Theme.HeaderBar))
                g.FillRectangle(b, 0, y, Width, footerH);
            using (Pen line = new Pen(Theme.Border, Math.Max(1f, Theme.Sf(1))))
                g.DrawLine(line, 0, y, Width, y);
            int ty = y + (footerH - Theme.Measure(g, "Ag", Theme.Small).Height) / 2;
            Theme.DrawText(g, footerLeft, Theme.Small, Theme.Dim, new Rectangle(Theme.S(14), ty, Width / 2 - Theme.S(14), footerH),
                TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            Theme.DrawText(g, footerRight, Theme.Small, Theme.Muted, new Rectangle(Width / 2, ty, Width / 2 - Theme.S(14), footerH),
                TextFormatFlags.Right | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }

        private void DrawRow(Graphics g, DeviceInfo d, Rectangle row, bool selected, bool hover)
        {
            int rowRadius = Theme.S(10);
            if (selected)
            {
                using (GraphicsPath p = Theme.RoundRect(row, rowRadius))
                using (SolidBrush b = new SolidBrush(Theme.ListSelected))
                using (Pen pen = new Pen(Theme.Alpha(Theme.Accent, 95), Math.Max(1f, Theme.Sf(1))))
                {
                    g.FillPath(b, p);
                    g.DrawPath(pen, p);
                }
                RectangleF bar = new RectangleF(row.X + Theme.S(1), row.Y + Theme.S(10), Theme.S(3), row.Height - Theme.S(20));
                using (GraphicsPath bp = Theme.RoundRect(bar, Theme.Sf(1.5f)))
                using (SolidBrush bb = new SolidBrush(Theme.Accent))
                    g.FillPath(bb, bp);
            }
            else if (hover)
            {
                using (GraphicsPath p = Theme.RoundRect(row, rowRadius))
                using (SolidBrush b = new SolidBrush(Theme.Hover))
                    g.FillPath(b, p);
            }

            int line1 = row.Y + Theme.S(9);
            int line2 = row.Y + Theme.S(28);
            ListColumn deviceCol = Column(ListColumnKind.Device);
            ListColumn ipCol = Column(ListColumnKind.IP);
            ListColumn macCol = Column(ListColumnKind.Mac);
            ListColumn typeCol = Column(ListColumnKind.Type);
            ListColumn osCol = Column(ListColumnKind.OS);
            ListColumn svcCol = Column(ListColumnKind.Services);
            if (deviceCol == null || ipCol == null || typeCol == null) return;

            // Status indicator
            Color statusColor = d.IsGateway ? Theme.Accent : Theme.Green;
            float dot = Theme.Sf(7.5f);
            float dotX = deviceCol.Rect.X + Theme.S(15);
            float dotY = row.Y + (row.Height - dot) / 2f;
            using (SolidBrush glow = new SolidBrush(Theme.Alpha(statusColor, selected ? 55 : 32)))
                g.FillEllipse(glow, dotX - Theme.Sf(4), dotY - Theme.Sf(4), dot + Theme.Sf(8), dot + Theme.Sf(8));
            using (SolidBrush sb = new SolidBrush(statusColor))
                g.FillEllipse(sb, dotX, dotY, dot, dot);

            int devX = deviceCol.Rect.X + Theme.S(30);
            int devRight = deviceCol.Rect.Right - Theme.S(8);
            string displayName = string.IsNullOrEmpty(d.Name) ? d.IP : d.Name;
            displayName = Theme.Fit(g, displayName, Theme.BodyStrong, Math.Max(10, devRight - devX));
            Theme.DrawText(g, displayName, Theme.BodyStrong, Theme.Text, new Rectangle(devX, line1, devRight - devX, Theme.S(19)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            string tag = d.IsLocal ? "This PC" : (d.IsGateway ? "Gateway" : "");
            string vendor = !string.IsNullOrEmpty(d.Vendor) ? d.Vendor : (d.RandomizedMac ? "Private MAC" : (d.UpnpManufacturer.Length > 0 ? d.UpnpManufacturer : "Unknown vendor"));
            int sx = devX;
            if (tag.Length > 0)
            {
                Color tagColor = d.IsLocal ? Theme.Green : Theme.Accent;
                Theme.DrawText(g, tag, Theme.SmallStrong, tagColor, new Rectangle(sx, line2, devRight - sx, Theme.S(16)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                sx += Theme.Measure(g, tag, Theme.SmallStrong).Width + Theme.S(5);
                Theme.DrawText(g, "\u00b7", Theme.SmallStrong, Theme.Muted, new Rectangle(sx, line2, Theme.S(10), Theme.S(16)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                sx += Theme.S(9);
            }
            if (sx < devRight - Theme.S(20))
            {
                string rest = Theme.Fit(g, vendor, Theme.Small, Math.Max(10, devRight - sx));
                Theme.DrawText(g, rest, Theme.Small, Theme.Dim, new Rectangle(sx, line2, devRight - sx, Theme.S(16)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            }

            // IP column (and MAC beneath when there is no dedicated MAC column)
            int ipX = ipCol.Rect.X + Theme.S(8);
            int ipRight = ipCol.Rect.Right - Theme.S(4);
            Theme.DrawText(g, d.IP, Theme.Mono, Theme.Text, new Rectangle(ipX, line1, ipRight - ipX, Theme.S(19)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            string lat = d.LatencyMs >= 0 ? d.LatencyMs + " ms" : "ARP reply";
            if (macCol == null)
            {
                string macText = string.IsNullOrEmpty(d.MAC) ? "No MAC" : d.MAC;
                macText = Theme.Fit(g, macText, Theme.MonoSmall, Math.Max(10, ipRight - ipX));
                Theme.DrawText(g, macText, Theme.MonoSmall, Theme.Muted, new Rectangle(ipX, line2 + Theme.S(1), ipRight - ipX, Theme.S(16)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            }
            else
            {
                Theme.DrawText(g, lat, Theme.Small, Theme.Muted, new Rectangle(ipX, line2, ipRight - ipX, Theme.S(16)),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            }

            // MAC column
            if (macCol != null)
            {
                int mx = macCol.Rect.X + Theme.S(8);
                int mw = macCol.Rect.Width - Theme.S(12);
                Theme.DrawText(g, string.IsNullOrEmpty(d.MAC) ? "\u2014" : d.MAC, Theme.Mono, Theme.TextSoft,
                    new Rectangle(mx, row.Y, mw, row.Height),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            }

            // Type pill
            Color cat = Theme.CategoryColor(d.Category);
            string typeText = d.DeviceType ?? "Unknown Device";
            int pillX = typeCol.Rect.X + Theme.S(8);
            int pillMaxW = Math.Max(Theme.S(30), typeCol.Rect.Width - Theme.S(12));
            Size fullType = Theme.Measure(g, typeText, Theme.SmallStrong);
            string fittedType = Theme.Fit(g, typeText, Theme.SmallStrong, Math.Max(10, pillMaxW - Theme.S(20)));
            int pillW = Math.Min(pillMaxW, Theme.Measure(g, fittedType, Theme.SmallStrong).Width + Theme.S(20));
            int pillH = Theme.S(23);
            RectangleF pill = new RectangleF(pillX, row.Y + (row.Height - pillH) / 2f, pillW, pillH);
            using (GraphicsPath p = Theme.RoundRect(pill, pillH / 2f))
            using (SolidBrush b = new SolidBrush(Theme.Alpha(cat, 24)))
            using (Pen pen = new Pen(Theme.Alpha(cat, 85), Math.Max(1f, Theme.Sf(1))))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
            Size ftSize = Theme.Measure(g, fittedType, Theme.SmallStrong);
            Theme.DrawText(g, fittedType, Theme.SmallStrong, cat,
                new Rectangle((int)pill.X + ((int)pill.Width - ftSize.Width) / 2, (int)pill.Y + ((int)pill.Height - ftSize.Height) / 2, ftSize.Width + 2, ftSize.Height + 2),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            // OS column
            if (osCol != null)
            {
                int ox = osCol.Rect.X + Theme.S(8);
                int ow = osCol.Rect.Width - Theme.S(12);
                string os = string.IsNullOrEmpty(d.OS) ? "Not identified" : d.OS;
                os = Theme.Fit(g, os, Theme.Body, ow);
                Theme.DrawText(g, os, Theme.Body, string.IsNullOrEmpty(d.OS) ? Theme.Muted : Theme.TextSoft,
                    new Rectangle(ox, row.Y, ow, row.Height),
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            }

            // Services column
            if (svcCol != null)
            {
                int vx = svcCol.Rect.X + Theme.S(8);
                int vw = svcCol.Rect.Width - Theme.S(12);
                int count = d.Services.Count;
                if (count == 0)
                {
                    Theme.DrawText(g, "None detected", Theme.Small, Theme.Muted, new Rectangle(vx, row.Y, vw, row.Height),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                }
                else
                {
                    string countText = count + (count == 1 ? " service" : " services");
                    Theme.DrawText(g, countText, Theme.BodyStrong, Theme.Text, new Rectangle(vx, line1, vw, Theme.S(19)),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                    List<int> ports = d.Services.OrderBy(s => s.Port).Select(s => s.Port).Distinct().ToList();
                    int show = Math.Min(3, ports.Count);
                    string preview = string.Join(", ", ports.Take(show).Select(p => p.ToString()).ToArray());
                    if (ports.Count > show) preview += "  +" + (ports.Count - show);
                    preview = Theme.Fit(g, preview, Theme.MonoSmall, vw);
                    Theme.DrawText(g, preview, Theme.MonoSmall, Theme.Dim, new Rectangle(vx, line2 + Theme.S(1), vw, Theme.S(16)),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                }
            }
        }

        private void DrawEmptyState(Graphics g)
        {
            int cx = Width / 2;
            int box = Theme.S(66);
            int cy = headerH + Math.Max(Theme.S(24), BodyHeight / 2 - Theme.S(96));
            RectangleF tile = new RectangleF(cx - box / 2f, cy, box, box);
            using (GraphicsPath tp = Theme.RoundRect(tile, Theme.S(18)))
            using (LinearGradientBrush lb = new LinearGradientBrush(tile, Theme.EmptyTile, Theme.CardBottom, 90f))
            using (Pen pen = new Pen(Theme.BorderLight, Math.Max(1f, Theme.Sf(1))))
            {
                g.FillPath(lb, tp);
                g.DrawPath(pen, tp);
            }
            if (emptyScanning)
            {
                float ringR = box / 2f + Theme.S(8);
                using (Pen ring = new Pen(Theme.Alpha(Theme.Accent, 190), Math.Max(1.5f, Theme.Sf(2f))))
                {
                    ring.StartCap = LineCap.Round;
                    ring.EndCap = LineCap.Round;
                    g.DrawArc(ring, cx - ringR, cy + box / 2f - ringR, ringR * 2, ringR * 2, emptyAngle, 100f);
                    g.DrawArc(ring, cx - ringR, cy + box / 2f - ringR, ringR * 2, ringR * 2, emptyAngle + 180f, 55f);
                }
            }
            RectangleF eye = new RectangleF(tile.X + box * 0.18f, tile.Y + box * 0.30f, box * 0.64f, box * 0.40f);
            using (GraphicsPath ep = UiArt.EyePath(eye))
            using (LinearGradientBrush eb = new LinearGradientBrush(eye, Theme.Accent, Theme.Accent2, 20f))
                g.FillPath(eb, ep);
            float irisR = box * 0.105f;
            float icy = cy + box / 2f;
            using (SolidBrush ib = new SolidBrush(Color.FromArgb(7, 21, 34)))
            {
                g.FillEllipse(ib, cx - irisR, icy - irisR, irisR * 2, irisR * 2);
                float pr = irisR * 0.48f;
                using (SolidBrush pb = new SolidBrush(Theme.Alpha(Color.White, 220)))
                    g.FillEllipse(pb, cx - pr - irisR * 0.22f, icy - pr - irisR * 0.24f, pr * 0.9f, pr * 0.9f);
            }

            int textW = Math.Max(Theme.S(220), Math.Min(Width - Theme.S(80), Theme.S(430)));
            Size titleSize = Theme.Measure(g, emptyTitle, Theme.H2);
            int titleY = (int)tile.Bottom + Theme.S(24);
            Theme.DrawText(g, emptyTitle, Theme.H2, Theme.Text, new Rectangle(cx - textW / 2, titleY, textW, titleSize.Height + Theme.S(4)),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            Size msgSize = TextRenderer.MeasureText(g, emptyMessage, Theme.Body, new Size(textW, Theme.S(200)),
                TextFormatFlags.WordBreak | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            Theme.DrawText(g, emptyMessage, Theme.Body, Theme.Dim, new Rectangle(cx - textW / 2, titleY + titleSize.Height + Theme.S(10), textW, msgSize.Height + Theme.S(8)),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(BackColor);
            RecalcGeometry();
            ClampScroll();
            RectangleF card = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            float radius = Theme.S(14);
            using (GraphicsPath cardPath = Theme.RoundRect(card, radius))
            using (LinearGradientBrush bg = new LinearGradientBrush(card, Theme.CardTop, Theme.CardBottom, 90f))
            using (Pen pen = new Pen(Theme.Alpha(Theme.BorderLight, 170), Math.Max(1f, Theme.Sf(1))))
            {
                g.FillPath(bg, cardPath);
                g.DrawPath(pen, cardPath);
                g.SetClip(cardPath, CombineMode.Intersect);
                DrawHeader(g);
                DrawFooter(g);

                int bodyH = BodyHeight;
                if (items.Count == 0)
                {
                    g.SetClip(new Rectangle(0, headerH, Width, bodyH), CombineMode.Intersect);
                    DrawEmptyState(g);
                }
                else
                {
                    GraphicsState state = g.Save();
                    g.SetClip(new Rectangle(0, headerH, Width, bodyH), CombineMode.Intersect);
                    int first = Math.Max(0, scrollOffset / Math.Max(1, rowH));
                    int capacity = Math.Max(0, visibleRows);
                    for (int i = first; i < items.Count && i < first + capacity; i++)
                    {
                        int rowTop = headerH + (i - first) * rowH;
                        Rectangle row = new Rectangle(Theme.S(6), rowTop + Theme.S(2), Width - Theme.S(12), rowH - Theme.S(4));
                        DeviceInfo d = items[i];
                        DrawRow(g, d, row, d.IP == selectedIp, i == hoverIndex);
                    }
                    g.Restore(state);
                    // Scrollbar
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
                g.ResetClip();
                using (GraphicsPath outline = Theme.RoundRect(card, radius))
                using (Pen outer = new Pen(Theme.Alpha(Theme.BorderLight, 200), Math.Max(1f, Theme.Sf(1))))
                    g.DrawPath(outer, outline);
            }
        }
    }
}

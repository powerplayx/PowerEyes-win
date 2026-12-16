using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PowerEyes
{
    internal class AboutForm : Form
    {
        private readonly UiButton closeButton;

        public AboutForm()
        {
            Text = "About PowerEyes";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            ClientSize = new Size(Theme.S(560), Theme.S(640));
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            KeyPreview = true;

            closeButton = new UiButton();
            closeButton.ButtonStyle = ButtonStyle.Primary;
            closeButton.BackColor = Theme.Bg;
            closeButton.SetLabel("Close", "");
            closeButton.Click += delegate { Close(); };
            Controls.Add(closeButton);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.UseDarkTitleBar(Handle, Theme.IsDark);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (closeButton != null)
                closeButton.Bounds = new Rectangle(ClientSize.Width - Theme.S(32) - Theme.S(116), ClientSize.Height - Theme.S(22) - Theme.S(38), Theme.S(116), Theme.S(38));
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape || e.KeyCode == Keys.Enter)
            {
                Close();
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        private void Bullet(Graphics g, string text, int x, int y, int width)
        {
            using (SolidBrush dot = new SolidBrush(Theme.Accent))
                g.FillEllipse(dot, x, y + Theme.S(8), Theme.S(5), Theme.S(5));
            Theme.DrawText(g, text, Theme.Body, Theme.TextSoft, new Rectangle(x + Theme.S(15), y, width - Theme.S(15), Theme.S(23)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = ClientSize.Width;
            int p = Theme.S(34);
            using (LinearGradientBrush glow = new LinearGradientBrush(new Rectangle(0, 0, w, Theme.S(170)), Theme.HeroGlow, Theme.Bg, 90f))
                g.FillRectangle(glow, 0, 0, w, Theme.S(170));

            RectangleF logo = new RectangleF(p, Theme.S(26), Theme.S(60), Theme.S(60));
            UiArt.DrawLogo(g, logo);
            int tx = p + Theme.S(60) + Theme.S(18);
            Theme.DrawText(g, "PowerEyes", Theme.Brand, Theme.Text, new Rectangle(tx, Theme.S(26), w - tx - p, Theme.S(30)),
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            Theme.DrawText(g, "LAN discovery & device intelligence for Windows", Theme.Body, Theme.Dim, new Rectangle(tx, Theme.S(58), w - tx - p, Theme.S(22)),
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            string ver = "Version " + Exporters.AppVersion + "  \u00b7  build " + Exporters.BuildNumber;
            Size vs = Theme.Measure(g, ver, Theme.SmallStrong);
            using (GraphicsPath vp = Theme.RoundRect(new RectangleF(p, Theme.S(102), vs.Width + Theme.S(20), Theme.S(24)), Theme.S(12)))
            using (SolidBrush vb = new SolidBrush(Theme.Alpha(Theme.Accent, 28)))
                g.FillPath(vb, vp);
            Theme.DrawText(g, ver, Theme.SmallStrong, Theme.Accent, new Rectangle(p + Theme.S(10), Theme.S(102) + (Theme.S(24) - vs.Height) / 2, vs.Width + 2, vs.Height + 2),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            Theme.DrawText(g, "by PowerEyes", Theme.Small, Theme.Muted, new Rectangle(p + Theme.S(30) + vs.Width, Theme.S(102) + (Theme.S(24) - Theme.Measure(g, "by", Theme.Small).Height) / 2, Theme.S(140), Theme.S(22)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            int y = Theme.S(146);
            int contentW = w - p * 2;
            string paragraph = "See every device on your local network. PowerEyes combines ARP and ICMP discovery with DNS, NetBIOS, mDNS and UPnP fingerprinting to reveal what is connected, who made it and which services it exposes.";
            Size ps = TextRenderer.MeasureText(g, paragraph, Theme.Body, new Size(contentW, Theme.S(200)), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            Theme.DrawText(g, paragraph, Theme.Body, Theme.TextSoft, new Rectangle(p, y, contentW, ps.Height + Theme.S(8)),
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            y += ps.Height + Theme.S(22);

            Theme.DrawText(g, "WHAT'S INSIDE", Theme.Tiny, Theme.Accent, new Rectangle(p, y, Theme.S(200), Theme.S(16)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            y += Theme.S(23);
            int vendorCount = VendorDatabase.Count;
            Bullet(g, "Live ARP + ICMP discovery on any IPv4 range up to 4,096 addresses", p, y, contentW); y += Theme.S(25);
            Bullet(g, "Offline MAC vendor lookup \u2014 " + vendorCount.ToString("N0") + " IEEE OUI prefixes built in", p, y, contentW); y += Theme.S(25);
            Bullet(g, "Hostnames, OS guesses and device types from 20+ network signals", p, y, contentW); y += Theme.S(25);
            Bullet(g, "Port scan with banners, web titles and one-click web interfaces", p, y, contentW); y += Theme.S(25);
            Bullet(g, "CSV, JSON and HTML reports \u2014 fully local, no cloud dependency", p, y, contentW); y += Theme.S(28);

            Theme.DrawText(g, "SHORTCUTS", Theme.Tiny, Theme.Dim, new Rectangle(p, y, Theme.S(200), Theme.S(16)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            y += Theme.S(21);
            Theme.DrawText(g, "F5  Start scan      Esc  Stop      Ctrl+F  Search      Ctrl+E  Export      Ctrl+T  Theme", Theme.Small, Theme.TextSoft,
                new Rectangle(p, y, contentW, Theme.S(20)),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            y += Theme.S(30);

            using (Pen line = new Pen(Theme.Border, Math.Max(1f, Theme.Sf(1))))
                g.DrawLine(line, p, y, w - p, y);
            y += Theme.S(10);
            string credit = "Vendor data: IEEE Registration Authority public MAC registries (MA-L, MA-M, MA-S). Built on .NET Framework 4.8. Device scanning is read-only and stays on your network.";
            Size cs = TextRenderer.MeasureText(g, credit, Theme.Small, new Size(contentW, Theme.S(100)), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            Theme.DrawText(g, credit, Theme.Small, Theme.Muted, new Rectangle(p, y, contentW, cs.Height + Theme.S(4)),
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }
    }
}

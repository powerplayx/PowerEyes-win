using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace PowerEyes
{
    internal class RadarControl : Control
    {
        private readonly Timer timer = new Timer();
        private float angle = 215f;
        private float pulseTime;
        private bool scanning;
        private int percent;
        private List<DeviceInfo> devices = new List<DeviceInfo>();
        private string caption = "Ready to scan";
        private string subCaption = "";

        public RadarControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Sidebar;
            timer.Interval = 33;
            timer.Tick += delegate
            {
                angle += scanning ? 2.4f : 0.16f;
                if (angle >= 360f) angle -= 360f;
                pulseTime += 0.035f;
                if (Visible) Invalidate();
            };
            timer.Start();
        }

        public void SetState(bool isScanning, int progress, string title, string sub, IList<DeviceInfo> list)
        {
            scanning = isScanning;
            percent = Math.Max(0, Math.Min(100, progress));
            caption = title ?? "";
            subCaption = sub ?? "";
            devices = list != null ? new List<DeviceInfo>(list) : new List<DeviceInfo>();
            Invalidate();
        }

        public void SetCaption(string title, string sub)
        {
            caption = title ?? "";
            subCaption = sub ?? "";
            Invalidate();
        }

        public void ApplyTheme()
        {
            BackColor = Theme.Sidebar;
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible) timer.Start(); else timer.Stop();
        }

        private static float Hash01(string text, int salt)
        {
            unchecked
            {
                uint h = 2166136261u;
                if (!string.IsNullOrEmpty(text))
                {
                    foreach (char c in text) { h ^= c; h *= 16777619u; }
                }
                h ^= (uint)salt * 2654435761u;
                h *= 16777619u;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(BackColor);

            RectangleF card = new RectangleF(Theme.S(1), Theme.S(1), Width - Theme.S(2), Height - Theme.S(2));
            using (GraphicsPath path = Theme.RoundRect(card, Theme.S(14)))
            using (LinearGradientBrush bg = new LinearGradientBrush(card, Theme.RadarTop, Theme.RadarBottom, 90f))
                g.FillPath(bg, path);
            using (GraphicsPath path = Theme.RoundRect(card, Theme.S(14)))
            using (Pen pen = new Pen(Theme.RadarBorder, Math.Max(1f, Theme.Sf(1))))
                g.DrawPath(pen, path);

            int captionH = Theme.S(46);
            float areaTop = Theme.S(8);
            float areaBottom = Height - captionH - Theme.S(4);
            float areaH = Math.Max(10, areaBottom - areaTop);
            float diameter = Math.Min(Width - Theme.S(44), areaH - Theme.S(4));
            if (diameter < Theme.S(36)) return;
            float radius = diameter / 2f;
            PointF center = new PointF(Width / 2f, areaTop + areaH / 2f);
            RectangleF circle = new RectangleF(center.X - radius, center.Y - radius, diameter, diameter);

            // Radar plate
            using (GraphicsPath plate = new GraphicsPath())
            {
                plate.AddEllipse(circle);
                using (PathGradientBrush pgb = new PathGradientBrush(plate))
                {
                    pgb.CenterPoint = new PointF(center.X - radius * 0.25f, center.Y - radius * 0.25f);
                    pgb.CenterColor = Theme.RadarPlateCenter;
                    pgb.SurroundColors = new Color[] { Theme.RadarPlateEdge };
                    g.FillEllipse(pgb, circle);
                }
            }
            // Rings and cross hairs
            using (Pen ring = new Pen(Theme.RadarRing, Math.Max(1f, Theme.Sf(1))))
            {
                for (int i = 1; i <= 3; i++)
                {
                    float rr = radius * i / 3f;
                    g.DrawEllipse(ring, center.X - rr, center.Y - rr, rr * 2, rr * 2);
                }
                g.DrawLine(ring, center.X - radius, center.Y, center.X + radius, center.Y);
                g.DrawLine(ring, center.X, center.Y - radius, center.X, center.Y + radius);
            }
            using (Pen outer = new Pen(Theme.RadarOuter, Math.Max(1f, Theme.Sf(1.2f))))
                g.DrawEllipse(outer, circle);

            // Sweep with trailing glow
            if (radius > 10)
            {
                float sweep = scanning ? 82f : 58f;
                int steps = 26;
                GraphicsState oldState = g.Save();
                using (GraphicsPath clip = new GraphicsPath())
                {
                    clip.AddEllipse(circle);
                    g.SetClip(clip, CombineMode.Intersect);
                    for (int i = 0; i < steps; i++)
                    {
                        float a0 = angle - sweep * (i + 1) / steps;
                        float a1 = angle - sweep * i / steps;
                        int alpha = (int)((scanning ? 56 : 30) * Math.Pow(1.0 - (double)i / steps, 1.6));
                        using (SolidBrush b = new SolidBrush(Theme.Alpha(scanning ? Theme.Accent : Theme.Accent2, alpha)))
                            g.FillPie(b, circle.X, circle.Y, circle.Width, circle.Height, a0 - 90f, a1 - a0 + 0.6f);
                    }
                    double rad = (angle - 90f) * Math.PI / 180.0;
                    PointF tip = new PointF(center.X + (float)Math.Cos(rad) * radius, center.Y + (float)Math.Sin(rad) * radius);
                    using (Pen beam = new Pen(Theme.Alpha(Theme.Accent, scanning ? 230 : 120), Math.Max(1.2f, Theme.Sf(1.4f))))
                        g.DrawLine(beam, center, tip);
                    g.Restore(oldState);
                }
            }

            // Progress arc on the outer ring
            if (percent > 0 && radius > 16)
            {
                using (Pen arc = new Pen(Theme.Accent, Math.Max(1.5f, Theme.Sf(2f))))
                {
                    arc.StartCap = LineCap.Round;
                    arc.EndCap = LineCap.Round;
                    g.DrawArc(arc, circle.X, circle.Y, circle.Width, circle.Height, -90f, 360f * (percent / 100f));
                }
            }

            // Device blips
            int count = Math.Min(devices.Count, 40);
            for (int i = 0; i < count; i++)
            {
                DeviceInfo d = devices[i];
                string key = string.IsNullOrEmpty(d.MAC) ? d.IP : d.MAC;
                float a = Hash01(key, 1) * 360f;
                float rf = 0.22f + Hash01(key, 2) * 0.70f;
                float br = radius * rf;
                double theta = (a - 90f) * Math.PI / 180.0;
                float bx = center.X + (float)Math.Cos(theta) * br;
                float by = center.Y + (float)Math.Sin(theta) * br;
                Color baseColor = Theme.CategoryColor(d.Category);
                if (d.IsGateway) baseColor = Theme.Accent;
                else if (d.IsLocal) baseColor = Theme.Green;
                float pulse = 0.75f + 0.25f * (float)Math.Sin(pulseTime * 1.8f + i * 1.7f);
                float glow = Theme.Sf(10) * pulse;
                using (SolidBrush gb = new SolidBrush(Theme.Alpha(baseColor, scanning ? (int)(70 * pulse) : 45)))
                    g.FillEllipse(gb, bx - glow / 2, by - glow / 2, glow, glow);
                float dot = Math.Max(Theme.Sf(3.2f), radius * 0.045f);
                using (SolidBrush db = new SolidBrush(Theme.Alpha(baseColor, 235)))
                    g.FillEllipse(db, bx - dot / 2, by - dot / 2, dot, dot);
                using (Pen halo = new Pen(Theme.Alpha(Theme.IsDark ? Color.White : Theme.Text, 110), Math.Max(1f, Theme.Sf(0.9f))))
                    g.DrawEllipse(halo, bx - dot / 2, by - dot / 2, dot, dot);
            }

            // Center point
            using (SolidBrush core = new SolidBrush(Theme.Accent))
                g.FillEllipse(core, center.X - Theme.Sf(2.2f), center.Y - Theme.Sf(2.2f), Theme.Sf(4.4f), Theme.Sf(4.4f));

            // Caption
            Rectangle titleRect = new Rectangle(Theme.S(14), Height - captionH + Theme.S(3), Width - Theme.S(28), Theme.S(21));
            Theme.DrawText(g, caption, Theme.BodyStrong, Theme.Text, titleRect,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            Rectangle subRect = new Rectangle(Theme.S(14), Height - captionH + Theme.S(23), Width - Theme.S(28), Theme.S(18));
            Theme.DrawText(g, subCaption, Theme.Small, Theme.Dim, subRect,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }
    }
}

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace PowerEyes
{
    internal static class UiArt
    {
        public static GraphicsPath EyePath(RectangleF r)
        {
            float cx = r.X + r.Width / 2f, cy = r.Y + r.Height / 2f;
            float w = r.Width, h = r.Height;
            PointF left = new PointF(r.X, cy);
            PointF right = new PointF(r.Right, cy);
            GraphicsPath path = new GraphicsPath();
            path.AddBezier(left, new PointF(r.X + w * 0.20f, r.Y + h * 0.04f), new PointF(r.X + w * 0.38f, r.Y), new PointF(cx, r.Y));
            path.AddBezier(new PointF(cx, r.Y), new PointF(r.X + w * 0.62f, r.Y), new PointF(r.X + w * 0.80f, r.Y + h * 0.04f), right);
            path.AddBezier(right, new PointF(r.X + w * 0.80f, r.Y + h * 0.96f), new PointF(r.X + w * 0.62f, r.Bottom), new PointF(cx, r.Bottom));
            path.AddBezier(new PointF(cx, r.Bottom), new PointF(r.X + w * 0.38f, r.Bottom), new PointF(r.X + w * 0.20f, r.Y + h * 0.96f), left);
            path.CloseFigure();
            return path;
        }

        /// <summary>The PowerEyes mark: a bright gradient tile with an eye.</summary>
        public static void DrawLogo(Graphics g, RectangleF bounds)
        {
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float radius = bounds.Width * 0.28f;
            using (LinearGradientBrush brush = new LinearGradientBrush(bounds, Theme.Accent, Theme.Accent2, 35f))
            using (GraphicsPath tile = Theme.RoundRect(bounds, radius))
                g.FillPath(brush, tile);

            RectangleF eye = new RectangleF(bounds.X + bounds.Width * 0.15f, bounds.Y + bounds.Height * 0.27f, bounds.Width * 0.70f, bounds.Height * 0.46f);
            using (GraphicsPath eyePath = EyePath(eye))
            using (SolidBrush dark = new SolidBrush(Color.FromArgb(6, 25, 34)))
                g.FillPath(dark, eyePath);
            float irisR = bounds.Width * 0.145f;
            float cx = bounds.X + bounds.Width / 2f, cy = bounds.Y + bounds.Height / 2f;
            using (SolidBrush glow = new SolidBrush(Theme.Alpha(Color.White, 235)))
                g.FillEllipse(glow, cx - irisR, cy - irisR, irisR * 2, irisR * 2);
            float pupilR = irisR * 0.50f;
            using (SolidBrush pupil = new SolidBrush(Color.FromArgb(7, 27, 44)))
                g.FillEllipse(pupil, cx - pupilR, cy - pupilR, pupilR * 2, pupilR * 2);
            using (SolidBrush hi = new SolidBrush(Color.FromArgb(210, 255, 255, 255)))
                g.FillEllipse(hi, cx - irisR * 0.55f, cy - irisR * 0.62f, irisR * 0.42f, irisR * 0.42f);
            g.SmoothingMode = old;
        }

        public static void DrawSpacedText(Graphics g, string text, Font font, Color color, float x, float y, float spacing)
        {
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(color))
            {
                float cx = x;
                foreach (char c in text)
                {
                    string s = c.ToString();
                    g.DrawString(s, font, b, cx, y, StringFormat.GenericTypographic);
                    cx += g.MeasureString(s, font, 1000, StringFormat.GenericTypographic).Width + spacing;
                }
            }
            g.SmoothingMode = old;
        }
    }
}

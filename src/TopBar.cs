using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PowerEyes
{
    internal class TopBar : Control
    {
        private enum Tone { Green, Accent, Amber, Red, Dim }

        private string statusText = "Ready";
        private Tone statusTone = Tone.Green;
        private bool scanning;
        private bool aboutHover;
        private bool themeHover;
        private bool pulse;
        private readonly Timer timer = new Timer();
        private Rectangle aboutRect = Rectangle.Empty;
        private Rectangle themeRect = Rectangle.Empty;

        public event EventHandler AboutClicked;
        public event EventHandler ThemeToggleClicked;

        public TopBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.TopBar;
            Font = Theme.Body;
            timer.Interval = 520;
            timer.Tick += delegate { pulse = !pulse; if (scanning) Invalidate(); };
        }

        public string StatusText { get { return statusText; } }

        private static Tone ToneOf(Color color)
        {
            if (color == Theme.Green) return Tone.Green;
            if (color == Theme.Accent || color == Theme.AccentFill) return Tone.Accent;
            if (color == Theme.Amber) return Tone.Amber;
            if (color == Theme.Red) return Tone.Red;
            return Tone.Dim;
        }

        private Color CurrentToneColor()
        {
            switch (statusTone)
            {
                case Tone.Green: return Theme.Green;
                case Tone.Accent: return Theme.Accent;
                case Tone.Amber: return Theme.Amber;
                case Tone.Red: return Theme.Red;
                default: return Theme.Dim;
            }
        }

        public void SetStatus(string text, Color color, bool isScanning)
        {
            statusText = text ?? "";
            statusTone = ToneOf(color);
            scanning = isScanning;
            if (scanning) timer.Start(); else { timer.Stop(); pulse = false; }
            Invalidate();
        }

        public void SetStatusOnly(string text, Color color)
        {
            statusText = text ?? "";
            statusTone = ToneOf(color);
            Invalidate();
        }

        /// <summary>Re-reads theme colours after a light/dark switch.</summary>
        public void ApplyTheme()
        {
            BackColor = Theme.TopBar;
            Invalidate();
        }

        private bool Hit(Rectangle rect, Point p) { return !rect.IsEmpty && rect.Contains(p); }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool insideAbout = Hit(aboutRect, e.Location);
            bool insideTheme = Hit(themeRect, e.Location);
            if (insideAbout != aboutHover || insideTheme != themeHover)
            {
                aboutHover = insideAbout;
                themeHover = insideTheme;
                Invalidate();
            }
            Cursor = (insideAbout || insideTheme) ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            aboutHover = false;
            themeHover = false;
            Cursor = Cursors.Default;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (Hit(aboutRect, e.Location))
                {
                    EventHandler handler = AboutClicked;
                    if (handler != null) handler(this, EventArgs.Empty);
                }
                else if (Hit(themeRect, e.Location))
                {
                    EventHandler handler = ThemeToggleClicked;
                    if (handler != null) handler(this, EventArgs.Empty);
                }
            }
            base.OnMouseDown(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) timer.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (LinearGradientBrush bg = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, Width), Height + 1), Theme.TopBar, Theme.TopBar2, 0f))
                g.FillRectangle(bg, ClientRectangle);
            using (Pen line = new Pen(Theme.Border, Math.Max(1f, Theme.Sf(1))))
                g.DrawLine(line, 0, Height - 1, Width, Height - 1);

            // Brand mark and wordmark
            RectangleF logo = new RectangleF(Theme.S(18), (Height - Theme.S(32)) / 2f, Theme.S(32), Theme.S(32));
            UiArt.DrawLogo(g, logo);
            int textX = Theme.S(60);
            Theme.DrawText(g, "PowerEyes", Theme.Brand, Theme.Text, new Rectangle(textX, Theme.S(8), Theme.S(260), Theme.S(24)),
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            UiArt.DrawSpacedText(g, "LAN DISCOVERY SUITE", Theme.Tiny, Theme.Alpha(Theme.Accent, 210), textX + 1, Theme.S(32), Theme.Sf(0.9f));

            // About button (right-most) and theme button to its left
            int aboutW = Theme.S(72), aboutH = Theme.S(30);
            aboutRect = new Rectangle(Width - Theme.S(18) - aboutW, (Height - aboutH) / 2, aboutW, aboutH);
            int themeSize = Theme.S(30);
            themeRect = new Rectangle(aboutRect.X - Theme.S(8) - themeSize, (Height - themeSize) / 2, themeSize, themeSize);

            using (GraphicsPath p = Theme.RoundRect(themeRect, Theme.S(15)))
            using (SolidBrush b = new SolidBrush(themeHover ? Theme.Hover : Theme.ChipBg))
            using (Pen pen = new Pen(themeHover ? Theme.BorderLight : Theme.Border, Math.Max(1f, Theme.Sf(1))))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
            string themeGlyph = Theme.IsDark ? Glyph.Brightness : Glyph.Moon;
            Size tgs = Theme.Measure(g, themeGlyph, Theme.Icon);
            Theme.DrawText(g, themeGlyph, Theme.Icon, themeHover ? Theme.Text : Theme.TextSoft,
                new Rectangle(themeRect.X + (themeRect.Width - tgs.Width) / 2, themeRect.Y + (themeRect.Height - tgs.Height) / 2, tgs.Width + 2, tgs.Height + 2),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            using (GraphicsPath p = Theme.RoundRect(aboutRect, Theme.S(15)))
            using (SolidBrush b = new SolidBrush(aboutHover ? Theme.Hover : Theme.ChipBg))
            using (Pen pen = new Pen(aboutHover ? Theme.BorderLight : Theme.Border, Math.Max(1f, Theme.Sf(1))))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
            Size isz = Theme.Measure(g, Glyph.Info, Theme.IconSmall);
            Theme.DrawText(g, Glyph.Info, Theme.IconSmall, aboutHover ? Theme.Text : Theme.Dim,
                new Rectangle(aboutRect.X + Theme.S(12), aboutRect.Y + (aboutRect.Height - isz.Height) / 2, isz.Width + 2, isz.Height + 2),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            Size asz = Theme.Measure(g, "About", Theme.SmallStrong);
            Theme.DrawText(g, "About", Theme.SmallStrong, aboutHover ? Theme.Text : Theme.TextSoft,
                new Rectangle(aboutRect.X + Theme.S(12) + isz.Width + Theme.S(6), aboutRect.Y + (aboutRect.Height - asz.Height) / 2, asz.Width + 2, asz.Height + 2),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);

            // Status pill
            Color statusColor = CurrentToneColor();
            Size st = Theme.Measure(g, statusText, Theme.SmallStrong);
            int chipRight = themeRect.X - Theme.S(9);
            int chipMinLeft = Theme.S(215);
            int chipW = Math.Min(st.Width + Theme.S(46), Math.Max(Theme.S(90), chipRight - chipMinLeft));
            chipW = Math.Max(Theme.S(84), chipW);
            RectangleF chip = new RectangleF(chipRight - chipW, (Height - Theme.S(30)) / 2f, chipW, Theme.S(30));
            using (GraphicsPath p = Theme.RoundRect(chip, Theme.S(15)))
            using (SolidBrush b = new SolidBrush(Theme.ChipBg))
            using (Pen pen = new Pen(Theme.Border, Math.Max(1f, Theme.Sf(1))))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
            float dotSize = Theme.Sf(7);
            float dotX = chip.X + Theme.S(13), dotY = chip.Y + (chip.Height - dotSize) / 2f;
            if (scanning)
            {
                float glowR = Theme.Sf(pulse ? 12 : 9);
                using (SolidBrush glow = new SolidBrush(Theme.Alpha(statusColor, pulse ? 70 : 35)))
                    g.FillEllipse(glow, dotX + dotSize / 2 - glowR / 2, dotY + dotSize / 2 - glowR / 2, glowR, glowR);
            }
            using (SolidBrush dot = new SolidBrush(scanning ? Theme.Mix(statusColor, Theme.Text, pulse ? 0.35f : 0f) : statusColor))
                g.FillEllipse(dot, dotX, dotY, dotSize, dotSize);
            Rectangle textRect = new Rectangle((int)chip.X + Theme.S(25), (int)chip.Y, (int)chip.Width - Theme.S(35), (int)chip.Height);
            Theme.DrawText(g, statusText, Theme.SmallStrong, Theme.TextSoft, textRect,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PowerEyes
{
    internal class FilterChips : Control
    {
        public static readonly string[] Categories = new string[] { "All", "Computers", "Mobile", "Media", "Network", "Smart Home", "Other" };
        private readonly int[] counts = new int[Categories.Length];
        private int selectedIndex;
        private int hoverIndex = -1;
        private readonly List<Rectangle> chipRects = new List<Rectangle>();
        private bool compact;

        public event EventHandler SelectedIndexChanged;

        public FilterChips()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = Theme.Bg;
            TabStop = true;
        }

        public int SelectedIndex { get { return selectedIndex; } }

        public void ApplyTheme()
        {
            BackColor = Theme.Bg;
            Invalidate();
        }

        public void SetCounts(IDictionary<string, int> categoryCounts, int total)
        {
            counts[0] = total;
            for (int i = 1; i < Categories.Length; i++)
            {
                int c;
                counts[i] = categoryCounts != null && categoryCounts.TryGetValue(Categories[i], out c) ? c : 0;
            }
            Invalidate();
        }

        public void SetSelectedIndexSilent(int index)
        {
            if (index >= 0 && index < Categories.Length) { selectedIndex = index; Invalidate(); }
        }

        private int MeasureChip(Graphics g, int index, bool withCount)
        {
            Size ts = Theme.Measure(g, Categories[index], Theme.SmallStrong);
            int w = ts.Width + Theme.S(22);
            if (withCount)
            {
                w += Theme.S(7) + Theme.Measure(g, counts[index].ToString(), Theme.SmallStrong).Width;
            }
            return w;
        }

        private void BuildLayout(Graphics g)
        {
            chipRects.Clear();
            compact = false;
            int gap = Theme.S(6);
            int total = 0;
            for (int i = 0; i < Categories.Length; i++) total += MeasureChip(g, i, true);
            total += gap * (Categories.Length - 1);
            if (total > Width - Theme.S(2)) { compact = true; total = 0; for (int i = 0; i < Categories.Length; i++) total += MeasureChip(g, i, false); total += gap * (Categories.Length - 1); }
            int pad = Theme.S(11);
            if (total > Width - Theme.S(2))
            {
                pad = Theme.S(8);
                gap = Theme.S(4);
            }
            int x = 0;
            for (int i = 0; i < Categories.Length; i++)
            {
                Size ts = Theme.Measure(g, Categories[i], Theme.SmallStrong);
                int w = ts.Width + pad * 2;
                if (!compact) w += Theme.S(7) + Theme.Measure(g, counts[i].ToString(), Theme.SmallStrong).Width;
                chipRects.Add(new Rectangle(x, 0, w, Theme.S(26)));
                x += w + gap;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int found = -1;
            for (int i = 0; i < chipRects.Count; i++) if (chipRects[i].Contains(e.Location)) { found = i; break; }
            if (found != hoverIndex) { hoverIndex = found; Invalidate(); }
            Cursor = found >= 0 ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e) { hoverIndex = -1; Cursor = Cursors.Default; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                for (int i = 0; i < chipRects.Count; i++)
                {
                    if (chipRects[i].Contains(e.Location))
                    {
                        Focus();
                        if (selectedIndex != i)
                        {
                            selectedIndex = i;
                            Invalidate();
                            EventHandler handler = SelectedIndexChanged;
                            if (handler != null) handler(this, EventArgs.Empty);
                        }
                        break;
                    }
                }
            }
            base.OnMouseDown(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right)
            {
                int next = selectedIndex + (e.KeyCode == Keys.Right ? 1 : -1);
                if (next >= 0 && next < Categories.Length)
                {
                    selectedIndex = next;
                    Invalidate();
                    EventHandler handler = SelectedIndexChanged;
                    if (handler != null) handler(this, EventArgs.Empty);
                }
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            BuildLayout(g);
            for (int i = 0; i < chipRects.Count; i++)
            {
                Rectangle r = chipRects[i];
                bool selected = i == selectedIndex;
                bool hover = i == hoverIndex;
                Color fill = selected ? Theme.Alpha(Theme.Accent, 30) : (hover ? Theme.Hover : Theme.Alpha(Theme.Surface, 170));
                Color border = selected ? Theme.Alpha(Theme.Accent, 150) : (hover ? Theme.BorderLight : Theme.Border);
                Color textColor = selected ? Theme.Accent : (hover ? Theme.Text : Theme.Dim);
                using (GraphicsPath p = Theme.RoundRect(r, Theme.S(13)))
                using (SolidBrush b = new SolidBrush(fill))
                using (Pen pen = new Pen(border, Math.Max(1f, Theme.Sf(1))))
                {
                    g.FillPath(b, p);
                    g.DrawPath(pen, p);
                }
                Size ts = Theme.Measure(g, Categories[i], Theme.SmallStrong);
                int tx = r.X + Theme.S(11);
                int ty = r.Y + (r.Height - ts.Height) / 2;
                Theme.DrawText(g, Categories[i], Theme.SmallStrong, textColor, new Rectangle(tx, ty, ts.Width + 2, ts.Height + 2),
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                if (!compact)
                {
                    tx += ts.Width + Theme.S(7);
                    string countText = counts[i].ToString();
                    Theme.DrawText(g, countText, Theme.SmallStrong, selected ? Theme.Mix(Theme.Accent, Theme.Text, 0.15f) : Theme.Muted,
                        new Rectangle(tx, ty, Theme.S(30), ts.Height + 2), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                }
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PowerEyes
{
    internal class PopupItem
    {
        public string Text = "";
        public string Glyph = "";
        public bool Enabled = true;
        public bool SeparatorItem;
        public bool AccentText;
        public Action Action;

        public static PopupItem Separator()
        {
            PopupItem item = new PopupItem();
            item.SeparatorItem = true;
            return item;
        }

        public static PopupItem Create(string glyph, string text, bool accent, Action action)
        {
            PopupItem item = new PopupItem();
            item.Glyph = glyph ?? "";
            item.Text = text ?? "";
            item.AccentText = accent;
            item.Action = action;
            return item;
        }
    }

    /// <summary>A small dark popup menu that replaces the light native context menu for visual consistency.</summary>
    internal class PopupMenu : Form
    {
        private const int ItemHeight = 32;
        private const int SepHeight = 9;
        private const int PadY = 6;
        private const int PadX = 6;

        private readonly List<PopupItem> items;
        private readonly int itemH;
        private readonly int sepH;
        private readonly int padY;
        private readonly int padX;
        private int hover = -1;
        private PopupItem chosen;

        private PopupMenu(List<PopupItem> menuItems, int width, Point location)
        {
            items = menuItems ?? new List<PopupItem>();
            itemH = Theme.S(ItemHeight);
            sepH = Theme.S(SepHeight);
            padY = Theme.S(PadY);
            padX = Theme.S(PadX);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Theme.Surface2;
            ForeColor = Theme.Text;
            Font = Theme.Body;
            KeyPreview = true;
            Text = "";
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            int height = padY * 2;
            foreach (PopupItem item in items) height += item.SeparatorItem ? sepH : itemH;
            Size = new Size(width, height);
            Screen screen = Screen.FromPoint(location);
            Rectangle area = screen.WorkingArea;
            int x = Math.Min(Math.Max(location.X, area.Left), Math.Max(area.Left, area.Right - Width));
            int y = Math.Min(Math.Max(location.Y, area.Top), Math.Max(area.Top, area.Bottom - Height));
            Location = new Point(x, y);
            try { Region = new Region(Theme.RoundRect(new RectangleF(0, 0, Width, Height), Theme.S(9))); } catch { }
            Deactivate += delegate { if (chosen == null) Close(); };
            Shown += delegate { Activate(); };
        }

        public static PopupItem ShowAt(IWin32Window owner, Point screenLocation, int width, List<PopupItem> menuItems)
        {
            using (PopupMenu menu = new PopupMenu(menuItems, width, screenLocation))
            {
                if (owner != null) menu.ShowDialog(owner); else menu.ShowDialog();
                return menu.chosen;
            }
        }

        private int ItemTop(int index)
        {
            int y = padY;
            for (int i = 0; i < index; i++) y += items[i].SeparatorItem ? sepH : itemH;
            return y;
        }

        private int CountRows()
        {
            int n = 0;
            foreach (PopupItem item in items) if (!item.SeparatorItem) n++;
            return n;
        }

        private int HitTest(Point p)
        {
            int y = padY;
            for (int i = 0; i < items.Count; i++)
            {
                PopupItem item = items[i];
                int h = item.SeparatorItem ? sepH : itemH;
                if (p.Y >= y && p.Y < y + h) return item.SeparatorItem ? -1 : i;
                y += h;
            }
            return -1;
        }

        private void InvokeItem(int index)
        {
            if (index < 0 || index >= items.Count) return;
            if (items[index].SeparatorItem || !items[index].Enabled) return;
            chosen = items[index];
            Close();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int hit = HitTest(e.Location);
            if (hit != hover) { hover = hit; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (hover != -1) { hover = -1; Invalidate(); }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) InvokeItem(HitTest(e.Location));
            else if (e.Button == MouseButtons.Right) Close();
            base.OnMouseDown(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                Close();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up)
            {
                int n = items.Count;
                if (n > 0)
                {
                    int next = hover;
                    for (int step = 0; step < n; step++)
                    {
                        next = (next + (e.KeyCode == Keys.Down ? 1 : -1) + n) % n;
                        if (!items[next].SeparatorItem && items[next].Enabled) { hover = next; Invalidate(); break; }
                    }
                }
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Enter)
            {
                if (hover >= 0) InvokeItem(hover);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Surface2);
            using (Pen border = new Pen(Theme.BorderLight, Math.Max(1f, Theme.Sf(1))))
            using (GraphicsPath outline = Theme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Theme.S(9)))
                g.DrawPath(border, outline);
            int y = padY;
            for (int i = 0; i < items.Count; i++)
            {
                PopupItem item = items[i];
                int h = item.SeparatorItem ? sepH : itemH;
                if (item.SeparatorItem)
                {
                    using (Pen sep = new Pen(Theme.Border, Math.Max(1f, Theme.Sf(1))))
                        g.DrawLine(sep, padX + Theme.S(8), y + h / 2, Width - padX - Theme.S(8), y + h / 2);
                }
                else
                {
                    bool isHover = i == hover && item.Enabled;
                    RectangleF row = new RectangleF(padX, y, Width - padX * 2f, h);
                    if (isHover)
                    {
                        using (GraphicsPath rp = Theme.RoundRect(row, Theme.S(6)))
                        using (SolidBrush hb = new SolidBrush(Theme.Hover))
                            g.FillPath(hb, rp);
                    }
                    Color color = !item.Enabled ? Theme.Muted : (item.AccentText ? Theme.Accent : (isHover ? Theme.Text : Theme.TextSoft));
                    int tx = (int)row.X + Theme.S(10);
                    if (!string.IsNullOrEmpty(item.Glyph))
                    {
                        Size gs = Theme.Measure(g, item.Glyph, Theme.IconSmall);
                        Theme.DrawText(g, item.Glyph, Theme.IconSmall, color, new Rectangle(tx, y + (h - gs.Height) / 2, gs.Width + 2, gs.Height + 2),
                            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                        tx += gs.Width + Theme.S(9);
                    }
                    Font font = item.AccentText ? Theme.BodyStrong : Theme.Body;
                    Size ts = Theme.Measure(g, item.Text, font);
                    Theme.DrawText(g, Theme.Fit(g, item.Text, font, Math.Max(10, (int)row.Right - tx - Theme.S(10))), font, color,
                        new Rectangle(tx, y + (h - ts.Height) / 2, (int)row.Right - tx - Theme.S(10), ts.Height + 2),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                }
                y += h;
            }
        }
    }
}

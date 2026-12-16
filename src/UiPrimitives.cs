using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PowerEyes
{
    internal enum ButtonStyle { Primary, Secondary, Danger, Ghost }

    internal class UiButton : Control
    {
        private ButtonStyle buttonStyle = ButtonStyle.Secondary;
        private string glyph = "";
        private bool hover;
        private bool pressed;

        public UiButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            Font = Theme.Button;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
        }

        public ButtonStyle ButtonStyle
        {
            get { return buttonStyle; }
            set { buttonStyle = value; Invalidate(); }
        }

        public string GlyphText
        {
            get { return glyph; }
            set { glyph = value ?? ""; Invalidate(); }
        }

        public void SetLabel(string text, string glyphText)
        {
            Text = text ?? "";
            glyph = glyphText ?? "";
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled) { pressed = true; Focus(); Invalidate(); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (pressed)
            {
                pressed = false;
                Invalidate();
                if (e.Button == MouseButtons.Left && ClientRectangle.Contains(e.Location)) OnClick(EventArgs.Empty);
            }
            base.OnMouseUp(e);
        }
        protected override void OnEnabledChanged(EventArgs e) { hover = false; pressed = false; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }
        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Space || keyData == Keys.Enter) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(BackColor);
            RectangleF rect = new RectangleF(Theme.S(1), Theme.S(1), Width - Theme.S(2), Height - Theme.S(2));
            float radius = Math.Min(Theme.S(10), Height / 2f - Theme.S(1));
            Color textColor;
            if (!Enabled)
            {
                using (GraphicsPath p = Theme.RoundRect(rect, radius))
                using (SolidBrush b = new SolidBrush(Theme.DisabledFill))
                using (Pen pen = new Pen(Theme.DisabledBorder, Math.Max(1f, Theme.Sf(1))))
                {
                    g.FillPath(b, p);
                    g.DrawPath(pen, p);
                }
                textColor = Theme.DisabledText;
            }
            else if (buttonStyle == ButtonStyle.Primary)
            {
                Color c1 = Theme.AccentFill, c2 = Theme.Accent2;
                if (pressed) { c1 = Theme.Darken(c1, 0.15f); c2 = Theme.Darken(c2, 0.15f); }
                else if (hover) { c1 = Theme.Lighten(c1, 0.12f); c2 = Theme.Lighten(c2, 0.12f); }
                using (GraphicsPath p = Theme.RoundRect(rect, radius))
                using (LinearGradientBrush b = new LinearGradientBrush(rect, c1, c2, 20f))
                    g.FillPath(b, p);
                if (Focused && ShowFocusCues)
                    Theme.DrawRound(g, Theme.Alpha(Color.White, 120), new RectangleF(rect.X + 2, rect.Y + 2, rect.Width - 4, rect.Height - 4), radius - 2, Math.Max(1f, Theme.Sf(1)));
                textColor = Theme.AccentInk;
            }
            else if (buttonStyle == ButtonStyle.Danger)
            {
                Color fill = Theme.Alpha(Theme.Red, hover ? 42 : 26);
                if (pressed) fill = Theme.Alpha(Theme.Red, 60);
                using (GraphicsPath p = Theme.RoundRect(rect, radius))
                using (SolidBrush b = new SolidBrush(fill))
                using (Pen pen = new Pen(Theme.Alpha(Theme.Red, hover ? 190 : 120), Math.Max(1f, Theme.Sf(1))))
                {
                    g.FillPath(b, p);
                    g.DrawPath(pen, p);
                }
                textColor = Theme.DangerText;
            }
            else if (buttonStyle == ButtonStyle.Ghost)
            {
                if (hover || pressed)
                {
                    using (GraphicsPath p = Theme.RoundRect(rect, radius))
                    using (SolidBrush b = new SolidBrush(pressed ? Theme.Selected : Theme.Hover))
                        g.FillPath(b, p);
                }
                textColor = hover ? Theme.Text : Theme.TextSoft;
            }
            else
            {
                Color fill = pressed ? Theme.SecondaryPressed : (hover ? Theme.Hover : Theme.Surface2);
                Color border = hover ? Theme.ButtonHoverBorder : Theme.BorderLight;
                using (GraphicsPath p = Theme.RoundRect(rect, radius))
                using (SolidBrush b = new SolidBrush(fill))
                using (Pen pen = new Pen(border, Math.Max(1f, Theme.Sf(1))))
                {
                    g.FillPath(b, p);
                    g.DrawPath(pen, p);
                }
                if (Focused && ShowFocusCues)
                    Theme.DrawRound(g, Theme.Alpha(Theme.Accent, 150), new RectangleF(rect.X + 2, rect.Y + 2, rect.Width - 4, rect.Height - 4), radius - 2, Math.Max(1f, Theme.Sf(1)));
                textColor = Theme.Text;
            }
            if (hover && Enabled && buttonStyle == ButtonStyle.Primary)
            {
                // Soft highlight along the top edge
                using (GraphicsPath p = Theme.RoundRect(rect, radius))
                using (Pen pen = new Pen(Theme.Alpha(Color.White, 60), Math.Max(1f, Theme.Sf(1))))
                    g.DrawPath(pen, p);
            }

            string label = Text ?? "";
            Size textSize = Theme.Measure(g, label, Font);
            Size glyphSize = string.IsNullOrEmpty(glyph) ? Size.Empty : Theme.Measure(g, glyph, Theme.Icon);
            int gap = string.IsNullOrEmpty(glyph) ? 0 : Theme.S(8);
            int total = glyphSize.Width + gap + textSize.Width;
            int x = (Width - total) / 2;
            if (!string.IsNullOrEmpty(glyph))
            {
                int gy = (Height - glyphSize.Height) / 2;
                Theme.DrawText(g, glyph, Theme.Icon, textColor, new Rectangle(x, gy, glyphSize.Width + 2, glyphSize.Height + 2),
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                x += glyphSize.Width + gap;
            }
            int ty = (Height - textSize.Height) / 2;
            Theme.DrawText(g, label, Font, textColor, new Rectangle(x, ty, textSize.Width + Theme.S(4), textSize.Height + Theme.S(2)),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }
    }

    internal class ToggleSwitch : Control
    {
        private bool isChecked;
        private float knob = 0f;
        private readonly Timer timer = new Timer();
        private bool hover;

        public event EventHandler CheckedChanged;

        public ToggleSwitch(string text, bool value)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            Text = text;
            isChecked = value;
            knob = value ? 1f : 0f;
            TabStop = true;
            Cursor = Cursors.Hand;
            BackColor = Theme.Sidebar;
            Font = Theme.Body;
            timer.Interval = 15;
            timer.Tick += delegate
            {
                float target = isChecked ? 1f : 0f;
                float step = 0.16f;
                if (Math.Abs(knob - target) <= step) { knob = target; timer.Stop(); }
                else knob += (target > knob ? step : -step);
                Invalidate();
            };
        }

        public bool Checked
        {
            get { return isChecked; }
            set
            {
                if (isChecked == value) return;
                isChecked = value;
                timer.Start();
                Invalidate();
            }
        }

        protected override void OnClick(EventArgs e)
        {
            if (!Enabled) return;
            isChecked = !isChecked;
            timer.Start();
            Invalidate();
            EventHandler handler = CheckedChanged;
            if (handler != null) handler(this, EventArgs.Empty);
            base.OnClick(e);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Enabled && e.KeyCode == Keys.Space)
            {
                isChecked = !isChecked;
                timer.Start();
                Invalidate();
                EventHandler handler = CheckedChanged;
                if (handler != null) handler(this, EventArgs.Empty);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }
        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Space) return true;
            return base.IsInputKey(keyData);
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
            g.Clear(BackColor);
            int sw = Theme.S(34), sh = Theme.S(18);
            int sx = 0, sy = (Height - sh) / 2;
            Color trackOff = Enabled ? Theme.ToggleOff : Theme.ToggleOffDisabled;
            Color trackOn = Enabled ? Theme.AccentFill : Theme.Alpha(Theme.AccentFill, 80);
            Color track = Theme.Mix(trackOff, trackOn, knob);
            RectangleF trackRect = new RectangleF(sx, sy, sw, sh);
            using (GraphicsPath p = Theme.RoundRect(trackRect, sh / 2f))
            using (SolidBrush b = new SolidBrush(track))
                g.FillPath(b, p);
            if (hover && Enabled)
            {
                using (GraphicsPath p = Theme.RoundRect(trackRect, sh / 2f))
                using (Pen pen = new Pen(Theme.Alpha(Theme.Accent, 110), Math.Max(1f, Theme.Sf(1))))
                    g.DrawPath(pen, p);
            }
            int d = Theme.S(14);
            float kx = sx + Theme.Sf(2) + (sw - Theme.Sf(4) - d) * knob;
            float ky = sy + (sh - d) / 2f;
            using (SolidBrush kb = new SolidBrush(Enabled ? Theme.ToggleKnob : Theme.ToggleKnobDisabled))
            using (SolidBrush sh2 = new SolidBrush(Theme.Alpha(Color.Black, 50)))
            {
                g.FillEllipse(sh2, kx + Theme.Sf(1), ky + Theme.Sf(1.5f), d, d);
                g.FillEllipse(kb, kx, ky, d, d);
            }
            Theme.DrawText(g, Text, Font, Enabled ? Theme.Text : Theme.Muted, new Rectangle(Theme.S(44), 0, Width - Theme.S(44), Height),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    internal class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkColorTable()) { RoundedEdges = false; }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            e.Graphics.Clear(Theme.Surface2);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            Rectangle r = new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            using (Pen pen = new Pen(Theme.BorderLight)) e.Graphics.DrawRectangle(pen, r);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (e.Item.Selected && e.Item.Enabled)
            {
                RectangleF r = new RectangleF(Theme.S(4), 0, e.Item.Width - Theme.S(8), e.Item.Height);
                using (SolidBrush b = new SolidBrush(Theme.Hover)) e.Graphics.FillRectangle(b, r);
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? (e.Item.Selected ? Theme.Text : Theme.TextSoft) : Theme.Muted;
            base.OnRenderItemText(e);
        }
    }

    internal class DarkColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Theme.Surface2; } }
        public override Color MenuBorder { get { return Theme.BorderLight; } }
        public override Color MenuItemSelected { get { return Theme.Hover; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.Hover; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.Hover; } }
        public override Color MenuItemBorder { get { return Theme.Hover; } }
        public override Color ImageMarginGradientBegin { get { return Theme.Surface2; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.Surface2; } }
        public override Color ImageMarginGradientEnd { get { return Theme.Surface2; } }
        public override Color SeparatorDark { get { return Theme.Border; } }
        public override Color SeparatorLight { get { return Theme.Border; } }
    }

    internal class DropdownBox : Control
    {
        private readonly List<string> items = new List<string>();
        private int selectedIndex = -1;
        private bool hover;
        private bool open;
        private string glyph = "";

        public event EventHandler SelectedIndexChanged;

        public DropdownBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
            Font = Theme.Body;
            BackColor = Theme.Sidebar;
        }

        public string GlyphText { get { return glyph; } set { glyph = value ?? ""; Invalidate(); } }
        public int SelectedIndex { get { return selectedIndex; } }
        public int Count { get { return items.Count; } }

        public void SetItems(IEnumerable<string> values, int index)
        {
            items.Clear();
            if (values != null) items.AddRange(values);
            selectedIndex = (index >= 0 && index < items.Count) ? index : (items.Count > 0 ? 0 : -1);
            Invalidate();
        }

        public void SetSelectedIndexSilent(int index)
        {
            if (index >= 0 && index < items.Count) { selectedIndex = index; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled) { Focus(); OpenMenu(); }
            base.OnMouseDown(e);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Down || e.KeyCode == Keys.Enter))
            {
                OpenMenu();
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }
        protected override void OnEnabledChanged(EventArgs e) { hover = false; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        private void OpenMenu()
        {
            if (items.Count == 0 || !Enabled) return;
            List<PopupItem> popupItems = new List<PopupItem>();
            for (int i = 0; i < items.Count; i++)
            {
                popupItems.Add(PopupItem.Create("", items[i], i == selectedIndex, null));
            }
            open = true;
            Invalidate();
            PopupItem picked = PopupMenu.ShowAt(FindForm(), PointToScreen(new Point(0, Height + Theme.S(4))), Width, popupItems);
            open = false;
            Invalidate();
            if (picked != null)
            {
                int index = popupItems.IndexOf(picked);
                if (index >= 0 && index != selectedIndex)
                {
                    selectedIndex = index;
                    Invalidate();
                    EventHandler handler = SelectedIndexChanged;
                    if (handler != null) handler(this, EventArgs.Empty);
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            RectangleF rect = new RectangleF(Theme.S(1), Theme.S(1), Width - Theme.S(2), Height - Theme.S(2));
            float radius = Theme.S(10);
            Color fill = Enabled ? (hover || open ? Theme.Hover : Theme.Input) : Theme.InputDisabled;
            Color border = !Enabled ? Theme.DisabledBorder : ((Focused || open) ? Theme.Accent : (hover ? Theme.BorderLight : Theme.Border));
            using (GraphicsPath p = Theme.RoundRect(rect, radius))
            using (SolidBrush b = new SolidBrush(fill))
            using (Pen pen = new Pen(border, Math.Max(1f, Theme.Sf(1))))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
            int textLeft = Theme.S(12);
            if (!string.IsNullOrEmpty(glyph))
            {
                int gy = (Height - Theme.Measure(g, glyph, Theme.Icon).Height) / 2;
                Theme.DrawText(g, glyph, Theme.Icon, Enabled ? Theme.Accent : Theme.Muted, new Rectangle(Theme.S(11), gy, Theme.S(20), Height - gy),
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                textLeft = Theme.S(36);
            }
            string label = selectedIndex >= 0 && selectedIndex < items.Count ? items[selectedIndex] : "No items";
            Color textColor = Enabled ? (selectedIndex >= 0 ? Theme.Text : Theme.Muted) : Theme.DisabledText;
            Theme.DrawText(g, label, Font, textColor, new Rectangle(textLeft, 0, Width - textLeft - Theme.S(28), Height),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
            Size cs = Theme.Measure(g, Glyph.ChevronDown, Theme.IconSmall);
            Theme.DrawText(g, Glyph.ChevronDown, Theme.IconSmall, Enabled ? Theme.Dim : Theme.Muted, new Rectangle(Width - Theme.S(22), (Height - cs.Height) / 2, cs.Width + 2, cs.Height + 2),
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }
    }

    internal class InputBox : Control
    {
        private readonly TextBox editor = new TextBox();
        private string cueText = "";
        private string glyph = "";
        private bool hover;
        private bool invalid;
        private Color borderOverride = Color.Empty;

        public event EventHandler ValueChanged;
        public event KeyEventHandler EnterPressed;

        public InputBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Sidebar;
            editor.BorderStyle = BorderStyle.None;
            editor.BackColor = Theme.Input;
            editor.ForeColor = Theme.Text;
            editor.Font = Theme.Body;
            editor.AutoSize = false;
            editor.TabStop = true;
            Controls.Add(editor);
            editor.HandleCreated += delegate { ApplyCue(); };
            editor.TextChanged += delegate { EventHandler h = ValueChanged; if (h != null) h(this, EventArgs.Empty); };
            editor.GotFocus += delegate { Invalidate(); };
            editor.LostFocus += delegate { Invalidate(); };
            editor.MouseEnter += delegate { hover = true; Invalidate(); };
            editor.MouseLeave += delegate { hover = false; Invalidate(); };
            editor.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    KeyEventHandler h = EnterPressed;
                    if (h != null) h(this, e);
                }
            };
        }

        public TextBox Editor { get { return editor; } }

        public string Value
        {
            get { return editor.Text; }
            set { if (editor.Text != (value ?? "")) editor.Text = value ?? ""; }
        }

        public string CueText
        {
            get { return cueText; }
            set { cueText = value ?? ""; ApplyCue(); }
        }

        public string GlyphText { get { return glyph; } set { glyph = value ?? ""; PerformLayout(); Invalidate(); } }

        public bool Invalid
        {
            get { return invalid; }
            set { if (invalid != value) { invalid = value; Invalidate(); } }
        }

        public Color BorderOverride
        {
            get { return borderOverride; }
            set { borderOverride = value; Invalidate(); }
        }

        public void SetEditorFont(Font font)
        {
            editor.Font = font;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyCue();
        }

        private void ApplyCue()
        {
            if (editor != null && editor.IsHandleCreated)
                Native.SetCueBanner(editor.Handle, cueText);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (editor == null) return;
            int left = string.IsNullOrEmpty(glyph) ? Theme.S(12) : Theme.S(33);
            int right = Theme.S(10);
            int editHeight = Theme.S(21);
            editor.SetBounds(left, (Height - editHeight) / 2, Math.Max(10, Width - left - right), editHeight);
        }

        protected override void OnResize(EventArgs e) { base.OnResize(e); PerformLayout(); }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (Enabled) { editor.Focus(); editor.SelectionStart = editor.TextLength; }
            base.OnMouseDown(e);
        }
        protected override void OnEnabledChanged(EventArgs e)
        {
            editor.Enabled = Enabled;
            editor.BackColor = Enabled ? Theme.Input : Theme.InputDisabled;
            editor.ForeColor = Enabled ? Theme.Text : Theme.DisabledText;
            Invalidate();
            base.OnEnabledChanged(e);
        }

        public void ApplyTheme()
        {
            editor.BackColor = Enabled ? Theme.Input : Theme.InputDisabled;
            editor.ForeColor = Enabled ? Theme.Text : Theme.DisabledText;
            Invalidate();
        }
        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            if (Enabled) editor.Focus();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            RectangleF rect = new RectangleF(Theme.S(1), Theme.S(1), Width - Theme.S(2), Height - Theme.S(2));
            float radius = Theme.S(10);
            Color fill = Enabled ? Theme.Input : Theme.InputDisabled;
            Color border = Theme.Border;
            if (invalid) border = Theme.Red;
            else if (borderOverride != Color.Empty) border = borderOverride;
            else if (Enabled && editor.Focused) border = Theme.Accent;
            else if (Enabled && hover) border = Theme.BorderLight;
            if (!Enabled) border = Theme.DisabledBorder;
            using (GraphicsPath p = Theme.RoundRect(rect, radius))
            using (SolidBrush b = new SolidBrush(fill))
            using (Pen pen = new Pen(border, Math.Max(1f, Theme.Sf(1))))
            {
                g.FillPath(b, p);
                g.DrawPath(pen, p);
            }
            if (!string.IsNullOrEmpty(glyph))
            {
                Size gs = Theme.Measure(g, glyph, Theme.Icon);
                Theme.DrawText(g, glyph, Theme.Icon, Enabled ? Theme.Dim : Theme.Muted, new Rectangle(Theme.S(11), (Height - gs.Height) / 2, gs.Width + 2, gs.Height + 2),
                    TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            }
        }
    }
}

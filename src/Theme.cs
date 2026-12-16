using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PowerEyes
{
    /// <summary>Visual language for PowerEyes: a deep-ocean dark theme with a mint/cyan accent.</summary>
    internal static class Theme
    {
        public static float Dpi = 1f;

        public static bool IsDark { get; private set; }

        // Canvas and surfaces
        public static Color Bg;
        public static Color TopBar;
        public static Color TopBar2;
        public static Color Sidebar;
        public static Color Surface;
        public static Color Surface2;
        public static Color Input;
        public static Color InputDisabled;
        public static Color Hover;
        public static Color Selected;
        public static Color Border;
        public static Color BorderLight;

        // Text
        public static Color Text;
        public static Color TextSoft;
        public static Color Dim;
        public static Color Muted;
        public static Color DisabledText;

        // Accents and status colours
        public static Color Accent;
        public static Color AccentFill;
        public static Color Accent2;
        public static Color AccentInk;
        public static Color Green;
        public static Color Amber;
        public static Color Red;
        public static Color DangerText;
        public static Color Violet;
        public static Color Pink;
        public static Color Orange;
        public static Color Blue;

        // Cards, rows, controls and the radar visual
        public static Color CardTop;
        public static Color CardBottom;
        public static Color DetailsCard;
        public static Color HeaderBar;
        public static Color ListSelected;
        public static Color ScrollTrack;
        public static Color ScrollThumb;
        public static Color ScrollThumbHover;
        public static Color DisabledFill;
        public static Color DisabledBorder;
        public static Color SecondaryPressed;
        public static Color ButtonHoverBorder;
        public static Color ToggleOff;
        public static Color ToggleOffDisabled;
        public static Color ToggleKnob;
        public static Color ToggleKnobDisabled;
        public static Color BadgeBg;
        public static Color ChipBg;
        public static Color HeroGlow;
        public static Color RadarTop;
        public static Color RadarBottom;
        public static Color RadarBorder;
        public static Color RadarPlateCenter;
        public static Color RadarPlateEdge;
        public static Color RadarRing;
        public static Color RadarOuter;
        public static Color EmptyTile;

        static Theme()
        {
            Apply(true);
        }

        /// <summary>Switches the whole palette between the dark and light appearance.</summary>
        public static void Apply(bool dark)
        {
            IsDark = dark;
            if (dark)
            {
                Bg = Color.FromArgb(8, 13, 21);
                TopBar = Color.FromArgb(10, 16, 26);
                TopBar2 = Color.FromArgb(11, 20, 32);
                Sidebar = Color.FromArgb(11, 18, 29);
                Surface = Color.FromArgb(13, 22, 35);
                Surface2 = Color.FromArgb(16, 27, 43);
                Input = Color.FromArgb(9, 17, 28);
                InputDisabled = Color.FromArgb(12, 21, 34);
                Hover = Color.FromArgb(19, 33, 52);
                Selected = Color.FromArgb(18, 45, 58);
                Border = Color.FromArgb(27, 42, 61);
                BorderLight = Color.FromArgb(40, 61, 86);

                Text = Color.FromArgb(233, 242, 252);
                TextSoft = Color.FromArgb(190, 204, 223);
                Dim = Color.FromArgb(132, 151, 177);
                Muted = Color.FromArgb(93, 112, 138);
                DisabledText = Color.FromArgb(95, 114, 140);

                Accent = Color.FromArgb(48, 227, 197);
                AccentFill = Color.FromArgb(48, 227, 197);
                Accent2 = Color.FromArgb(52, 168, 255);
                AccentInk = Color.FromArgb(4, 24, 27);
                Green = Color.FromArgb(61, 220, 151);
                Amber = Color.FromArgb(255, 184, 92);
                Red = Color.FromArgb(255, 107, 122);
                DangerText = Color.FromArgb(255, 146, 156);
                Violet = Color.FromArgb(167, 139, 250);
                Pink = Color.FromArgb(244, 114, 182);
                Orange = Color.FromArgb(251, 146, 60);
                Blue = Color.FromArgb(96, 165, 250);

                CardTop = Color.FromArgb(14, 25, 40);
                CardBottom = Color.FromArgb(11, 20, 33);
                DetailsCard = Color.FromArgb(13, 23, 37);
                HeaderBar = Color.FromArgb(10, 18, 30);
                ListSelected = Color.FromArgb(18, 44, 58);
                ScrollTrack = Color.FromArgb(19, 34, 53);
                ScrollThumb = Color.FromArgb(62, 91, 122);
                ScrollThumbHover = Color.FromArgb(132, 151, 177);
                DisabledFill = Color.FromArgb(22, 35, 53);
                DisabledBorder = Color.FromArgb(35, 53, 77);
                SecondaryPressed = Color.FromArgb(13, 26, 43);
                ButtonHoverBorder = Color.FromArgb(70, 100, 130);
                ToggleOff = Color.FromArgb(34, 52, 75);
                ToggleOffDisabled = Color.FromArgb(24, 38, 56);
                ToggleKnob = Color.FromArgb(247, 252, 255);
                ToggleKnobDisabled = Color.FromArgb(120, 138, 160);
                BadgeBg = Color.FromArgb(9, 19, 32);
                ChipBg = Color.FromArgb(15, 25, 40);
                HeroGlow = Color.FromArgb(28, 50, 72);
                RadarTop = Color.FromArgb(14, 27, 43);
                RadarBottom = Color.FromArgb(9, 18, 30);
                RadarBorder = Color.FromArgb(28, 51, 74);
                RadarPlateCenter = Color.FromArgb(17, 50, 65);
                RadarPlateEdge = Color.FromArgb(7, 17, 29);
                RadarRing = Color.FromArgb(35, 67, 88);
                RadarOuter = Color.FromArgb(48, 91, 116);
                EmptyTile = Color.FromArgb(18, 33, 52);
            }
            else
            {
                Bg = Color.FromArgb(242, 245, 249);
                TopBar = Color.FromArgb(255, 255, 255);
                TopBar2 = Color.FromArgb(248, 250, 252);
                Sidebar = Color.FromArgb(255, 255, 255);
                Surface = Color.FromArgb(255, 255, 255);
                Surface2 = Color.FromArgb(247, 249, 252);
                Input = Color.FromArgb(255, 255, 255);
                InputDisabled = Color.FromArgb(243, 246, 250);
                Hover = Color.FromArgb(234, 241, 247);
                Selected = Color.FromArgb(223, 244, 240);
                Border = Color.FromArgb(220, 228, 237);
                BorderLight = Color.FromArgb(192, 205, 220);

                Text = Color.FromArgb(15, 27, 45);
                TextSoft = Color.FromArgb(51, 65, 85);
                Dim = Color.FromArgb(90, 107, 129);
                Muted = Color.FromArgb(138, 153, 173);
                DisabledText = Color.FromArgb(148, 163, 184);

                Accent = Color.FromArgb(11, 143, 123);
                AccentFill = Color.FromArgb(18, 184, 160);
                Accent2 = Color.FromArgb(30, 143, 224);
                AccentInk = Color.FromArgb(255, 255, 255);
                Green = Color.FromArgb(14, 159, 110);
                Amber = Color.FromArgb(183, 110, 0);
                Red = Color.FromArgb(209, 67, 91);
                DangerText = Color.FromArgb(190, 45, 67);
                Violet = Color.FromArgb(109, 79, 216);
                Pink = Color.FromArgb(201, 59, 130);
                Orange = Color.FromArgb(194, 104, 10);
                Blue = Color.FromArgb(37, 99, 235);

                CardTop = Color.FromArgb(255, 255, 255);
                CardBottom = Color.FromArgb(250, 252, 254);
                DetailsCard = Color.FromArgb(255, 255, 255);
                HeaderBar = Color.FromArgb(247, 249, 252);
                ListSelected = Color.FromArgb(228, 246, 241);
                ScrollTrack = Color.FromArgb(238, 242, 246);
                ScrollThumb = Color.FromArgb(198, 210, 223);
                ScrollThumbHover = Color.FromArgb(143, 161, 181);
                DisabledFill = Color.FromArgb(241, 245, 249);
                DisabledBorder = Color.FromArgb(224, 232, 240);
                SecondaryPressed = Color.FromArgb(221, 232, 240);
                ButtonHoverBorder = Color.FromArgb(155, 176, 196);
                ToggleOff = Color.FromArgb(203, 213, 225);
                ToggleOffDisabled = Color.FromArgb(228, 234, 241);
                ToggleKnob = Color.FromArgb(255, 255, 255);
                ToggleKnobDisabled = Color.FromArgb(244, 247, 250);
                BadgeBg = Color.FromArgb(244, 248, 251);
                ChipBg = Color.FromArgb(255, 255, 255);
                HeroGlow = Color.FromArgb(223, 244, 240);
                RadarTop = Color.FromArgb(255, 255, 255);
                RadarBottom = Color.FromArgb(244, 248, 252);
                RadarBorder = Color.FromArgb(216, 226, 236);
                RadarPlateCenter = Color.FromArgb(226, 246, 242);
                RadarPlateEdge = Color.FromArgb(246, 251, 252);
                RadarRing = Color.FromArgb(201, 221, 228);
                RadarOuter = Color.FromArgb(176, 205, 214);
                EmptyTile = Color.FromArgb(232, 242, 249);
            }
        }

        /// <summary>Category colours used by the always-dark HTML export report.</summary>
        public static Color ReportCategoryColor(string category)
        {
            switch (category)
            {
                case "Computers": return Color.FromArgb(96, 165, 250);
                case "Mobile": return Color.FromArgb(167, 139, 250);
                case "Media": return Color.FromArgb(244, 114, 182);
                case "Network": return Color.FromArgb(48, 227, 197);
                case "Smart Home": return Color.FromArgb(255, 184, 92);
                default: return Color.FromArgb(148, 163, 184);
            }
        }

        // Fonts (point sizes scale with the system DPI automatically)
        public static readonly Font Brand = new Font("Segoe UI Semibold", 16.5f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font H1 = new Font("Segoe UI Semibold", 14.5f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font H2 = new Font("Segoe UI Semibold", 11.5f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font Body = new Font("Segoe UI", 9.25f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font BodyStrong = new Font("Segoe UI Semibold", 9.25f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font Button = new Font("Segoe UI Semibold", 9.75f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font Small = new Font("Segoe UI", 8.25f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font SmallStrong = new Font("Segoe UI Semibold", 8.25f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font Tiny = new Font("Segoe UI Semibold", 7.25f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font TinyRegular = new Font("Segoe UI", 7.25f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font Mono = new Font("Consolas", 9f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font MonoSmall = new Font("Consolas", 8f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font MonoBold = new Font("Consolas", 9.25f, FontStyle.Bold, GraphicsUnit.Point);
        public static readonly Font Icon = new Font("Segoe MDL2 Assets", 9f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font IconSmall = new Font("Segoe MDL2 Assets", 8f, FontStyle.Regular, GraphicsUnit.Point);
        public static readonly Font IconLarge = new Font("Segoe MDL2 Assets", 14f, FontStyle.Regular, GraphicsUnit.Point);

        public const int RowHeight = 51;

        public static int S(float logical)
        {
            return (int)Math.Round(logical * Dpi);
        }

        public static float Sf(float logical)
        {
            return logical * Dpi;
        }

        public static Color Alpha(Color color, int alpha)
        {
            return Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), color.R, color.G, color.B);
        }

        public static Color Mix(Color a, Color b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return Color.FromArgb(
                (int)Math.Round(a.A + (b.A - a.A) * t),
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        public static Color Lighten(Color c, float amount)
        {
            return Mix(c, Color.White, amount);
        }

        public static Color Darken(Color c, float amount)
        {
            return Mix(c, Color.Black, amount);
        }

        public static GraphicsPath RoundRect(RectangleF rect, float radius)
        {
            float r = Math.Max(0f, Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f));
            GraphicsPath path = new GraphicsPath();
            if (r <= 0.01f)
            {
                path.AddRectangle(rect);
                return path;
            }
            float d = r * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static GraphicsPath RoundRect(Rectangle rect, float radius)
        {
            return RoundRect(new RectangleF(rect.X, rect.Y, rect.Width, rect.Height), radius);
        }

        public static GraphicsPath RoundRect(RectangleF rect, float topLeft, float topRight, float bottomRight, float bottomLeft)
        {
            GraphicsPath path = new GraphicsPath();
            float max = Math.Min(rect.Width, rect.Height) / 2f;
            float tl = Math.Min(topLeft, max), tr = Math.Min(topRight, max), br = Math.Min(bottomRight, max), bl = Math.Min(bottomLeft, max);
            if (tl > 0) path.AddArc(rect.X, rect.Y, tl * 2, tl * 2, 180, 90); else path.AddLine(rect.X, rect.Y, rect.X, rect.Y);
            if (tr > 0) path.AddArc(rect.Right - tr * 2, rect.Y, tr * 2, tr * 2, 270, 90);
            if (br > 0) path.AddArc(rect.Right - br * 2, rect.Bottom - br * 2, br * 2, br * 2, 0, 90);
            if (bl > 0) path.AddArc(rect.X, rect.Bottom - bl * 2, bl * 2, bl * 2, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, Color color, RectangleF rect, float radius)
        {
            using (GraphicsPath p = RoundRect(rect, radius))
            using (SolidBrush b = new SolidBrush(color))
                g.FillPath(b, p);
        }

        public static void FillRound(Graphics g, Brush brush, RectangleF rect, float radius)
        {
            using (GraphicsPath p = RoundRect(rect, radius))
                g.FillPath(brush, p);
        }

        public static void DrawRound(Graphics g, Color color, RectangleF rect, float radius, float width)
        {
            using (GraphicsPath p = RoundRect(rect, radius))
            using (Pen pen = new Pen(color, width))
                g.DrawPath(pen, p);
        }

        /// <summary>Crisp GDI text helper. Returns the bounds used.</summary>
        public static void DrawText(Graphics g, string text, Font font, Color color, Rectangle bounds, TextFormatFlags flags)
        {
            if (string.IsNullOrEmpty(text)) return;
            TextRenderer.DrawText(g, text, font, bounds, color, flags | TextFormatFlags.NoPrefix);
        }

        public static Size Measure(Graphics g, string text, Font font)
        {
            if (string.IsNullOrEmpty(text)) return Size.Empty;
            return TextRenderer.MeasureText(g, text, font, new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        public static string Fit(Graphics g, string text, Font font, int maxWidth)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (Measure(g, text, font).Width <= maxWidth) return text;
            string t = text;
            while (t.Length > 1)
            {
                t = t.Substring(0, t.Length - 1);
                if (Measure(g, t.TrimEnd() + "\u2026", font).Width <= maxWidth)
                    return t.TrimEnd() + "\u2026";
            }
            return "\u2026";
        }

        public static Color CategoryColor(string category)
        {
            switch (category)
            {
                case "Computers": return Blue;
                case "Mobile": return Violet;
                case "Media": return Pink;
                case "Network": return Accent;
                case "Smart Home": return Amber;
                default: return Color.FromArgb(148, 163, 184);
            }
        }

        public static string CategoryGlyph(string category)
        {
            switch (category)
            {
                case "Computers": return Glyph.DeviceLaptop;
                case "Mobile": return Glyph.DevicePhone;
                case "Media": return Glyph.Media;
                case "Network": return Glyph.Network;
                case "Smart Home": return Glyph.Home;
                default: return Glyph.DeviceUnknown;
            }
        }

        public static string CategoryLabel(string category)
        {
            switch (category)
            {
                case "Computers": return "Computers";
                case "Mobile": return "Mobile";
                case "Media": return "Media";
                case "Network": return "Network";
                case "Smart Home": return "Smart Home";
                default: return "Other";
            }
        }
    }

    internal static class Glyph
    {
        public const string Search = "\uE721";
        public const string Download = "\uE896";
        public const string Copy = "\uE8C8";
        public const string Globe = "\uE774";
        public const string Play = "\uE768";
        public const string Stop = "\uE71A";
        public const string Refresh = "\uE72C";
        public const string ChevronDown = "\uE70D";
        public const string ChevronRight = "\uE76C";
        public const string Settings = "\uE713";
        public const string Info = "\uE946";
        public const string Close = "\uE711";
        public const string Check = "\uE73E";
        public const string Warning = "\uE7BA";
        public const string Error = "\uE783";
        public const string Link = "\uE71B";
        public const string DeviceLaptop = "\uE7F8";
        public const string DevicePhone = "\uE8EA";
        public const string Media = "\uE7F4";
        public const string Network = "\uE968";
        public const string Home = "\uE80F";
        public const string DeviceUnknown = "\uE9CE";
        public const string Wifi = "\uE701";
        public const string Ethernet = "\uE839";
        public const string Shield = "\uE83D";
        public const string Clock = "\uE823";
        public const string Radar = "\uE954";
        public const string List = "\uE8FD";
        public const string Signal = "\uE871";
        public const string Brightness = "\uE706";
        public const string Moon = "\uE708";
    }
}

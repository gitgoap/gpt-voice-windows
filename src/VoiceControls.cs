using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GPTVoiceWindows
{
    internal sealed class Palette
    {
        internal static readonly string[] Accents = { "Graphite", "Blue", "Violet", "Rose", "Amber", "Green", "Teal" };
        private static readonly int[] AccentColors = { 0x1c1c1e, 0x2563eb, 0x7c3aed, 0xe11d48, 0xb45309, 0x15803d, 0x0f766e };
        private static readonly int[] DarkForeground = { 0xececec, 0x60a5fa, 0xa78bfa, 0xfb7185, 0xfbbf24, 0x4ade80, 0x2dd4bf };
        internal readonly Color Page, Rail, Surface, Well, Text, Muted, Border, Accent, AccentInk, OnAccent, Record, Okay;
        internal readonly bool Dark;

        internal Palette(Preferences preferences)
        {
            Dark = preferences.Theme == 2 || (preferences.Theme == 0 && Windows.SystemDark);
            if (SystemInformation.HighContrast)
            {
                Page = Rail = Surface = Well = SystemColors.Window;
                Text = Muted = Border = Record = Okay = SystemColors.WindowText;
                Accent = AccentInk = SystemColors.Highlight;
                OnAccent = SystemColors.HighlightText;
                return;
            }
            int accent = Math.Max(0, Math.Min(Accents.Length - 1, preferences.Accent));
            Page = From(Dark ? 0x1a1a1c : 0xffffff);
            Rail = From(Dark ? 0x141415 : 0xf4f4f3);
            Surface = From(Dark ? 0x252527 : 0xf8f8f7);
            Well = From(Dark ? 0x303033 : 0xeaeae8);
            Text = From(Dark ? 0xececec : 0x1c1c1e);
            Muted = From(Dark ? 0xa9a9ae : 0x5e5e63);
            Border = From(Dark ? 0x3b3b3f : 0xdcdcd9);
            Accent = Swatch(accent);
            AccentInk = From(Dark ? DarkForeground[accent] : AccentColors[accent]);
            OnAccent = Dark && accent == 0 ? From(0x1c1c1e) : Color.White;
            Record = From(Dark ? 0xff7862 : 0xd5432b);
            Okay = From(Dark ? 0x77d099 : 0x267545);
        }

        internal Color Swatch(int index)
        {
            if (SystemInformation.HighContrast) return SystemColors.Highlight;
            return From(Dark && index == 0 ? 0xececec : AccentColors[index]);
        }

        private static Color From(int rgb) { return Color.FromArgb(unchecked((int)0xff000000) | rgb); }
    }

    internal static class VoiceShape
    {
        internal static GraphicsPath Rounded(RectangleF bounds, float radius)
        {
            var path = new GraphicsPath();
            if (bounds.Width <= 0 || bounds.Height <= 0) return path;
            float d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
            if (d < 2) { path.AddRectangle(bounds); return path; }
            path.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Top, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        internal static void Box(Graphics graphics, RectangleF bounds, float radius, Color fill, Color stroke)
        {
            using (var path = Rounded(bounds, radius))
            using (var brush = new SolidBrush(fill))
            {
                graphics.FillPath(brush, path);
                if (stroke.A != 0)
                    using (var pen = new Pen(stroke)) graphics.DrawPath(pen, path);
            }
        }

        internal static void Wave(Graphics graphics, float x, float middle, float scale, float level, Color color)
        {
            using (var brush = new SolidBrush(color))
            {
                for (int i = 0; i < 5; i++)
                {
                    float weight = 1 - Math.Abs(i - 2) * .22f;
                    float height = (3 + 23 * weight * level) * scale;
                    using (var bar = Rounded(new RectangleF(x + i * 5 * scale, middle - height / 2, 3 * scale, height), 2 * scale))
                        graphics.FillPath(brush, bar);
                }
            }
        }
    }

    internal sealed class VoiceCard : TableLayoutPanel
    {
        internal Palette Colors;

        internal VoiceCard() { DoubleBuffered = true; }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            base.OnPaintBackground(e);
            if (Colors == null || Width < 2 || Height < 2) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            VoiceShape.Box(e.Graphics, new RectangleF(.5f, .5f, Width - 1f, Height - 1f),
                12f * DeviceDpi / 96, Colors.Surface, Colors.Border);
        }
    }

    internal sealed class VoiceButton : Button
    {
        internal Palette Colors;
        internal bool Selected, IconOnly, Navigation;
        internal string Glyph;
        internal int Swatch = -1;
        private bool hovering, pressing;
        private readonly Font symbolFont = new Font("Segoe MDL2 Assets", 10);

        internal VoiceButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
        }

        protected override void OnMouseEnter(EventArgs e) { hovering = true; base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hovering = false; base.OnMouseLeave(e); Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { pressing = true; base.OnMouseDown(e); Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { pressing = false; base.OnMouseUp(e); Invalidate(); }
        protected override void OnMouseCaptureChanged(EventArgs e) { pressing = false; base.OnMouseCaptureChanged(e); Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Colors == null) { base.OnPaint(e); return; }
            e.Graphics.Clear(BackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            float scale = DeviceDpi / 96f;
            if (Swatch >= 0)
            {
                float size = Math.Min(19 * scale, Math.Min(Width, Height) - 5);
                var circle = new RectangleF((Width - size) / 2, (Height - size) / 2, size, size);
                using (var color = new SolidBrush(Colors.Swatch(Swatch))) e.Graphics.FillEllipse(color, circle);
                if (Selected || Focused || hovering)
                    using (var border = new Pen(Selected ? Colors.Text : Colors.Muted))
                        e.Graphics.DrawEllipse(border, RectangleF.Inflate(circle, 2 * scale, 2 * scale));
                return;
            }

            bool primary = Equals(Tag, "primary");
            Color fill = primary ? Colors.Accent : Selected || hovering ? Colors.Well : Navigation ? BackColor : Colors.Surface;
            Color ink = !Enabled ? Colors.Muted : primary ? Colors.OnAccent : Navigation && !Selected ? Colors.Muted : Colors.Text;
            Color line = Enabled && Focused ? Colors.AccentInk : !Navigation && !primary ? Colors.Border : Color.Transparent;
            if (pressing) fill = primary ? Blend(fill, ink) : Colors.Well;
            VoiceShape.Box(e.Graphics, new RectangleF(.5f, .5f, Width - 1f, Height - 1f), Navigation ? 7 * scale : 8 * scale, fill, line);
            const TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            if (!string.IsNullOrEmpty(Glyph))
            {
                var area = IconOnly ? ClientRectangle : new Rectangle((int)(9 * scale), 0, (int)(17 * scale), Height);
                TextRenderer.DrawText(e.Graphics, Glyph, symbolFont, area, ink, flags | TextFormatFlags.HorizontalCenter);
            }
            if (!IconOnly)
            {
                int left = Navigation ? (int)((Glyph == null ? 10 : 33) * scale) : 1;
                TextRenderer.DrawText(e.Graphics, Text, Font, new Rectangle(left, 0, Width - left - 1, Height), ink,
                    flags | TextFormatFlags.EndEllipsis | (Navigation ? TextFormatFlags.Left : TextFormatFlags.HorizontalCenter));
            }
        }

        private static Color Blend(Color fill, Color ink)
        {
            return Color.FromArgb((fill.R * 7 + ink.R) / 8, (fill.G * 7 + ink.G) / 8, (fill.B * 7 + ink.B) / 8);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) symbolFont.Dispose();
            base.Dispose(disposing);
        }
    }
}

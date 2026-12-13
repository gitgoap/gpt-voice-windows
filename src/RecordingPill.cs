using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GPTVoiceWindows
{
    internal sealed class Palette
    {
        internal static readonly string[] Accents = { "Graphite", "Blue", "Violet", "Rose", "Amber", "Green", "Teal" };
        private static readonly int[] AccentColors = { 0x20262e, 0x2563eb, 0x7c3aed, 0xbe123c, 0x9a4606, 0x18743b, 0x0f766e };
        private static readonly int[] DarkAccentColors = { 0xeceff4, 0x8bb6ff, 0xc0a5ff, 0xff8fa9, 0xffc068, 0x7adca1, 0x62d7c8 };
        internal readonly Color Page, Surface, Text, Muted, Border, Accent, OnAccent;

        internal Palette(Preferences preferences)
        {
            bool dark = preferences.Theme == 2 || (preferences.Theme == 0 && Windows.SystemDark);
            if (SystemInformation.HighContrast)
            {
                Page = Surface = SystemColors.Window;
                Text = Muted = Border = SystemColors.WindowText;
                Accent = SystemColors.Highlight;
                OnAccent = SystemColors.HighlightText;
                return;
            }
            int accent = Math.Max(0, Math.Min(Accents.Length - 1, preferences.Accent));
            Page = From(dark ? 0x171b21 : 0xf2f4f8);
            Surface = From(dark ? 0x222831 : 0xffffff);
            Text = From(dark ? 0xf0f3f8 : 0x20262e);
            Muted = From(dark ? 0xb9c3d0 : 0x505c6b);
            Border = From(dark ? 0x454e5b : 0xd2d8e1);
            Accent = From(dark ? DarkAccentColors[accent] : AccentColors[accent]);
            OnAccent = dark ? From(0x171b21) : Color.White;
        }

        private static Color From(int rgb) { return Color.FromArgb(unchecked((int)0xff000000) | rgb); }
    }

    internal sealed class RecordingPill : Form
    {
        private readonly Button stop = new Button();
        private readonly Button cancel = new Button();
        private readonly Timer noticeTimer = new Timer { Interval = 2800 };
        private readonly Font type = new Font("Segoe UI Semibold", 10);
        private Palette palette;
        private string label;
        private float level;
        private bool measuring;

        internal RecordingPill(Action stopAction, Action cancelAction)
        {
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            TopMost = true;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            Text = "GPT Voice recording";
            stop.Text = "Stop";
            cancel.Text = "×";
            cancel.AccessibleName = "Cancel recording or transcription";
            stop.Click += delegate { stopAction(); };
            cancel.Click += delegate { cancelAction(); };
            foreach (var button in new[] { stop, cancel })
            {
                button.FlatStyle = FlatStyle.Flat;
                button.FlatAppearance.BorderSize = 0;
                button.Font = type;
                button.TabStop = false;
                button.Cursor = Cursors.Hand;
                Controls.Add(button);
            }
            noticeTimer.Tick += delegate { Clear(); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |= 0x08000000 | 0x80; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
                return parameters;
            }
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x0021) { message.Result = new IntPtr(3); return; } // MA_NOACTIVATE
            base.WndProc(ref message);
        }

        internal void Present(IntPtr target, Preferences preferences, string text, bool recording, bool sending)
        {
            noticeTimer.Stop();
            palette = new Palette(preferences);
            measuring = recording;
            label = text;
            level = 0;
            BackColor = palette.Surface;
            stop.BackColor = palette.Accent;
            stop.ForeColor = palette.OnAccent;
            cancel.BackColor = palette.Surface;
            cancel.ForeColor = palette.Text;
            stop.Visible = recording;
            cancel.Visible = recording || sending;
            var screen = target == IntPtr.Zero ? Screen.FromPoint(Cursor.Position) : Screen.FromHandle(target);
            var work = screen.WorkingArea;
            float ratio = ScaleFor(target);
            int width = (int)(310 * ratio), height = (int)(56 * ratio), inset = (int)(16 * ratio);
            Bounds = new Rectangle(work.Left + (work.Width - width) / 2,
                preferences.BottomPill ? work.Bottom - height - inset : work.Top + inset, width, height);
            stop.SetBounds(width - (int)(108 * ratio), (int)(10 * ratio), (int)(61 * ratio), (int)(36 * ratio));
            cancel.SetBounds(width - (int)(42 * ratio), (int)(10 * ratio), (int)(32 * ratio), (int)(36 * ratio));
            var previousRegion = Region;
            using (var shape = Outline(width, height)) Region = new Region(shape);
            if (previousRegion != null) previousRegion.Dispose();
            if (!Visible) Show();
            Invalidate();
            if (!recording && !sending) noticeTimer.Start();
        }

        private static float ScaleFor(IntPtr target)
        {
            uint dpi = target == IntPtr.Zero ? 0 : GetDpiForWindow(target);
            return dpi == 0 ? 1f : dpi / 96f;
        }

        internal void Sample(TimeSpan elapsed, float amplitude)
        {
            string time = elapsed.ToString(@"mm\:ss");
            if (time == label && Math.Abs(level - amplitude) < 0.01f) return;
            label = time;
            level = amplitude;
            Invalidate();
        }

        internal void Clear() { noticeTimer.Stop(); Hide(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (palette == null) return;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float ratio = Height / 56f;
            using (var outline = Outline(Width - 1, Height - 1))
            using (var pen = new Pen(palette.Border)) g.DrawPath(pen, outline);
            using (var fill = new SolidBrush(palette.Accent))
            {
                if (measuring)
                {
                    for (int i = 0; i < 7; i++)
                    {
                        float bar = (4 + 28 * Math.Min(1, level * 7 / (i + 2))) * ratio;
                        g.FillRectangle(fill, (18 + i * 7) * ratio, (Height - bar) / 2, 4 * ratio, bar);
                    }
                }
                else g.FillEllipse(fill, 18 * ratio, (Height - 8 * ratio) / 2, 8 * ratio, 8 * ratio);
            }
            int left = (int)((measuring ? 78 : 37) * ratio);
            TextRenderer.DrawText(g, label, type, new Rectangle(left, 0, Width - left - (cancel.Visible ? 45 : 14), Height),
                palette.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private static GraphicsPath Outline(int width, int height)
        {
            var path = new GraphicsPath();
            int diameter = height;
            path.AddArc(0, 0, diameter, diameter, 90, 180);
            path.AddArc(width - diameter, 0, diameter, diameter, 270, 180);
            path.CloseFigure();
            return path;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { noticeTimer.Dispose(); type.Dispose(); }
            base.Dispose(disposing);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr window);
    }
}

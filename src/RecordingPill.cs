using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GPTVoiceWindows
{
    internal sealed class RecordingPill : Form
    {
        private readonly VoiceButton stop = new VoiceButton { Tag = "primary" };
        private readonly VoiceButton cancel = new VoiceButton();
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
            stop.Text = "■";
            stop.AccessibleName = "Stop recording and transcribe";
            cancel.Text = "×";
            cancel.AccessibleName = "Cancel recording or transcription";
            stop.Click += delegate { stopAction(); };
            cancel.Click += delegate { cancelAction(); };
            foreach (var button in new[] { cancel, stop })
            {
                button.Font = type;
                button.TabStop = false;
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
            foreach (var button in new[] { cancel, stop })
            {
                button.Colors = palette;
                button.BackColor = palette.Surface;
            }
            stop.Visible = recording;
            cancel.Visible = recording || sending;
            var screen = target == IntPtr.Zero ? Screen.FromPoint(Cursor.Position) : Screen.FromHandle(target);
            var work = screen.WorkingArea;
            float ratio = ScaleFor(target);
            int width = (int)(238 * ratio), height = (int)(46 * ratio), inset = (int)(16 * ratio);
            Bounds = new Rectangle(work.Left + (work.Width - width) / 2,
                preferences.BottomPill ? work.Bottom - height - inset : work.Top + inset, width, height);
            stop.SetBounds(width - (int)(42 * ratio), (int)(9 * ratio), (int)(28 * ratio), (int)(28 * ratio));
            cancel.SetBounds(width - (int)((recording ? 76 : 42) * ratio), (int)(9 * ratio), (int)(28 * ratio), (int)(28 * ratio));
            var previousRegion = Region;
            using (var shape = VoiceShape.Rounded(new Rectangle(0, 0, width, height), height / 2f)) Region = new Region(shape);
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
            float ratio = Height / 46f;
            using (var outline = VoiceShape.Rounded(new RectangleF(.5f, .5f, Width - 1, Height - 1), Height / 2f))
            using (var pen = new Pen(palette.Border)) g.DrawPath(pen, outline);
            using (var fill = new SolidBrush(measuring ? palette.Record : palette.AccentInk))
                g.FillEllipse(fill, 17 * ratio, (Height - 7 * ratio) / 2, 7 * ratio, 7 * ratio);
            if (measuring) VoiceShape.Wave(g, 35 * ratio, Height / 2f, ratio, level, palette.AccentInk);
            int left = (int)((measuring ? 69 : 34) * ratio);
            int right = (int)((measuring ? 80 : cancel.Visible ? 45 : 14) * ratio);
            TextRenderer.DrawText(g, label, type, new Rectangle(left, 0, Width - left - right, Height),
                palette.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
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

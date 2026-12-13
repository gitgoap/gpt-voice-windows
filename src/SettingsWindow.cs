using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GPTVoiceWindows
{
    internal sealed class SettingsWindow : Form
    {
        internal Action SignIn, Practice, TestShortcut, SavePreferences, Retry;
        internal Action<string> Copy;
        internal Func<Shortcut, bool> SaveShortcut;
        private readonly LocalData data;
        private readonly Preferences prefs;
        private readonly Control[] pages = new Control[4];
        private readonly VoiceButton[] navigation = new VoiceButton[4];
        private readonly VoiceButton[] themes = new VoiceButton[3];
        private readonly VoiceButton[] accents = new VoiceButton[Palette.Accents.Length];
        private readonly VoiceButton[] placements = new VoiceButton[2];
        private readonly Label intro = LabelOf("", "muted");
        private readonly Label account = LabelOf("", "muted");
        private readonly Label microphone = LabelOf("", "muted");
        private readonly Label shortcutHelp = LabelOf("", "muted");
        private readonly Label feedback = LabelOf("", "muted");
        private readonly Label historyStatus = LabelOf("", "muted");
        private readonly VoiceButton signIn = ButtonOf("Sign in with ChatGPT");
        private readonly VoiceButton practice = ButtonOf("Try a recording");
        private readonly VoiceButton retry = ButtonOf("Retry transcription");
        private readonly VoiceButton historyCopy = ButtonOf("Copy");
        private readonly VoiceButton historyDelete = ButtonOf("Delete");
        private readonly VoiceButton historyClear = ButtonOf("Clear all");
        private readonly VoiceButton historySave = ButtonOf("Retry save");
        private readonly ShortcutBox shortcut = new ShortcutBox();
        private readonly TextBox practiceText = new TextBox { ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 60 };
        private readonly ListBox history = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        private readonly TextBox preview = new TextBox { ReadOnly = true, Multiline = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical };
        private Bitmap mark;
        private int pageIndex;

        internal bool CapturingShortcut { get { return Visible && shortcut.Focused && shortcut.Capturing; } }

        internal SettingsWindow(LocalData data, Icon icon)
        {
            this.data = data;
            prefs = data.Preferences;
            Icon = icon;
            Text = "GPT Voice Windows";
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(820, 590);
            MinimumSize = new Size(730, 510);
            Font = new Font("Segoe UI", 10);

            var shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 171));
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            shell.Controls.Add(BuildNavigation(icon), 0, 0);

            var main = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
            main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            main.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var stack = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            pages[0] = BuildOverview();
            pages[1] = BuildShortcut();
            pages[2] = BuildAppearance();
            pages[3] = BuildHistory();
            stack.Controls.AddRange(pages);
            main.Controls.Add(stack, 0, 0);

            var done = ButtonOf("Done", delegate {
                prefs.SetupComplete = true;
                SavePreferences();
                UpdateIntro();
                Hide();
            });
            done.Tag = "primary";
            var footer = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2,
                Padding = new Padding(26, 6, 24, 9), Margin = Padding.Empty, Tag = "rail" };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            feedback.Dock = DockStyle.Fill;
            feedback.TextAlign = ContentAlignment.MiddleLeft;
            footer.Controls.Add(feedback, 0, 0);
            footer.Controls.Add(done, 1, 0);
            main.Controls.Add(footer, 0, 1);
            shell.Controls.Add(main, 1, 0);
            Controls.Add(shell);

            FormClosing += delegate(object sender, FormClosingEventArgs e) {
                if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
            };
            Activated += delegate { ApplyPalette(); };
            SelectPage(0);
            RefreshHistory();
        }

        private Control BuildNavigation(Icon icon)
        {
            var rail = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, Tag = "rail" };
            var links = Grid(new Padding(10, 22, 10, 0));
            var wordmark = LabelOf("GPT Voice");
            wordmark.Font = new Font("Segoe UI Semibold", 13);
            var brand = Flow();
            brand.Padding = new Padding(5, 0, 0, 22);
            if (icon != null)
            {
                mark = icon.ToBitmap();
                brand.Controls.Add(new PictureBox { Size = new Size(26, 26), Image = mark, SizeMode = PictureBoxSizeMode.Zoom,
                    Margin = new Padding(1, 1, 6, 0) });
            }
            brand.Controls.Add(wordmark);
            Append(links, brand);
            var names = new[] { "Overview", "Shortcut", "Appearance", "History" };
            var glyphs = new[] { "\uE80F", "\uE765", "\uE793", "\uE81C" };
            for (int i = 0; i < names.Length; i++)
            {
                int index = i;
                var button = ButtonOf(names[i], () => SelectPage(index));
                button.Navigation = true;
                button.Glyph = glyphs[i];
                button.Dock = DockStyle.Top;
                button.Margin = new Padding(0, 1, 0, 2);
                navigation[i] = button;
                Append(links, button);
            }
            rail.Controls.Add(links);
            return rail;
        }

        private Control BuildOverview()
        {
            var sections = Grid(Padding.Empty);
            Append(sections, Heading("Dictate into any app", intro));

            var chat = Card("ChatGPT account");
            signIn.Tag = "primary";
            signIn.Click += delegate { SignIn(); };
            Append(chat, account);
            Append(chat, Flow(signIn));
            Append(sections, chat);

            var mic = Card("Microphone");
            Append(mic, microphone);
            Append(mic, Flow(ButtonOf("Microphone settings", OpenMicrophoneSettings)));
            Append(sections, mic);

            var exercise = Card("Practice");
            Append(exercise, LabelOf("Try a recording here before dictating into another app.", "muted"));
            practice.Click += delegate { Practice(); };
            retry.Click += delegate { Retry(); };
            retry.Visible = false;
            Append(exercise, Flow(practice, retry));
            practiceText.Dock = DockStyle.Top;
            practiceText.AccessibleName = "Practice transcript";
            practiceText.Visible = false;
            Append(exercise, practiceText);
            Append(sections, exercise);
            return ScrollPage(sections);
        }

        private Control BuildShortcut()
        {
            var sections = Grid(Padding.Empty);
            Append(sections, Heading("Shortcut", LabelOf("Choose the keys you use to start dictation.", "muted")));
            var keys = Card("Global shortcut");
            Append(keys, shortcutHelp);
            shortcut.Text = prefs.Shortcut.ToString();
            shortcut.AccessibleName = "Global dictation shortcut";
            var change = ButtonOf("Change shortcut");
            change.Tag = "primary";
            var test = ButtonOf("Test shortcut", delegate { TestShortcut(); });
            Action endCapture = () => {
                shortcut.Capturing = false;
                shortcut.Text = prefs.Shortcut.ToString();
                UpdateShortcutHelp();
            };
            change.Click += delegate {
                shortcut.Capturing = true;
                shortcut.Text = "Press a new shortcut…";
                UpdateShortcutHelp();
                if (!shortcut.Focus()) endCapture();
            };
            shortcut.LostFocus += delegate { if (shortcut.Capturing) endCapture(); };
            shortcut.Change = key => {
                if (SaveShortcut(key))
                {
                    endCapture();
                    UpdateIntro();
                    change.Select();
                }
            };
            shortcut.Escape = () => change.Select();
            Append(keys, Flow(shortcut, change, test));
            Append(keys, Check("Hold to talk", prefs.HoldToTalk, value => {
                prefs.HoldToTalk = value;
                UpdateShortcutHelp();
                UpdateIntro();
                SavePreferences();
            }));
            UpdateShortcutHelp();
            Append(sections, keys);

            var delivery = Card("Paste");
            Append(delivery, LabelOf("Turn off automatic paste if you prefer to paste with Ctrl + V yourself.", "muted"));
            Append(delivery, Check("Paste automatically into the active app", prefs.AutoPaste, value => {
                prefs.AutoPaste = value;
                SavePreferences();
            }));
            Append(sections, delivery);
            return ScrollPage(sections);
        }

        private Control BuildAppearance()
        {
            var sections = Grid(Padding.Empty);
            Append(sections, Heading("Appearance", LabelOf("Match GPT Voice to your desktop.", "muted")));
            var appearance = Card();
            Append(appearance, OptionRow("Theme", Choices(new[] { "System", "Light", "Dark" }, themes,
                i => { prefs.Theme = i; ChangedAppearance(); })));
            Append(appearance, Rule());

            var swatches = Flow();
            for (int i = 0; i < accents.Length; i++)
            {
                int index = i;
                var button = new VoiceButton { Swatch = i, IconOnly = true, AccessibleName = Palette.Accents[i],
                    Size = new Size(30, 32), Margin = new Padding(0, 1, 1, 1) };
                button.Click += delegate { prefs.Accent = index; ChangedAppearance(); };
                accents[i] = button;
                swatches.Controls.Add(button);
            }
            Append(appearance, OptionRow("Accent", swatches));
            Append(appearance, Rule());
            Append(appearance, OptionRow("Bar position", Choices(new[] { "Top", "Bottom" }, placements,
                i => { prefs.BottomPill = i == 1; ChangedAppearance(); })));
            Append(sections, appearance);

            var bar = Card("Recording bar");
            Append(bar, new RecordingPreview { Dock = DockStyle.Top, Height = 53, Margin = new Padding(0, 2, 0, 0),
                AccessibleName = "Preview of the recording and transcribing states" });
            Append(sections, bar);

            var behavior = Card("Preferences");
            Append(behavior, Check("Play recording sounds", prefs.Sounds, value => { prefs.Sounds = value; SavePreferences(); }));
            Append(behavior, Check("Launch at Windows sign-in", Windows.StartsAtLogin, value => {
                try { Windows.StartsAtLogin = value; }
                catch (UnauthorizedAccessException) { ShowFeedback("Windows did not allow the startup setting to change."); }
                catch (System.Security.SecurityException) { ShowFeedback("Windows did not allow the startup setting to change."); }
            }));
            Append(sections, behavior);
            return ScrollPage(sections);
        }

        private Control BuildHistory()
        {
            var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(27, 23, 27, 10), RowCount = 4 };
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 43));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 57));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.Controls.Add(Heading("History", historyStatus), 0, 0);
            history.AccessibleName = "Saved transcripts";
            preview.AccessibleName = "Selected transcript";
            history.Margin = new Padding(0, 0, 0, 9);
            preview.Margin = new Padding(0, 0, 0, 9);
            page.Controls.Add(history, 0, 1);
            page.Controls.Add(preview, 0, 2);
            page.Controls.Add(Flow(historyCopy, historyDelete, historyClear, historySave), 0, 3);
            history.SelectedIndexChanged += delegate { ReadSelection(); };
            historyCopy.Click += delegate { if (history.SelectedIndex >= 0) Copy(data.Entries[history.SelectedIndex].Text); };
            historyDelete.Click += delegate {
                int index = history.SelectedIndex;
                if (index < 0 || MessageBox.Show(this, "Delete this transcript from this PC?", Text, MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) != DialogResult.Yes) return;
                data.Entries.RemoveAt(index);
                data.SaveHistory();
                RefreshHistory();
            };
            historyClear.Click += delegate {
                if (MessageBox.Show(this, "Clear all transcripts from this PC?", Text, MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) != DialogResult.Yes) return;
                data.Entries.Clear();
                data.SaveHistory();
                RefreshHistory();
            };
            historySave.Click += delegate { data.SaveHistory(); RefreshHistory(); };
            return page;
        }

        private void OpenMicrophoneSettings()
        {
            try
            {
                using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:privacy-microphone")
                    { UseShellExecute = true })) { }
            }
            catch (System.ComponentModel.Win32Exception) { ShowFeedback("Open Windows Settings and search for Microphone privacy."); }
        }

        internal void RefreshHistory()
        {
            history.BeginUpdate();
            history.Items.Clear();
            foreach (var entry in data.Entries) history.Items.Add(entry.Description);
            if (history.Items.Count > 0) history.SelectedIndex = 0;
            history.EndUpdate();
            historyStatus.Text = data.HistoryError ?? (history.Items.Count == 0 ? "Your transcripts will appear here." : "Transcripts saved on this PC");
            historySave.Visible = data.CanRetryHistory;
            ReadSelection();
        }

        private void ReadSelection()
        {
            int index = history.SelectedIndex;
            bool selected = index >= 0 && index < data.Entries.Count;
            preview.Text = selected ? ForDisplay(data.Entries[index].Text) : "";
            historyCopy.Enabled = historyDelete.Enabled = selected;
            historyClear.Enabled = data.Entries.Count > 0;
        }

        private static string ForDisplay(string text) { return text.Replace("\r\n", "\n").Replace("\n", "\r\n"); }

        internal void ShowSetup() { SelectPage(0); }
        internal void ShowFeedback(string text) { feedback.Text = text; }
        internal void SetRetry(bool available) { retry.Visible = available; }
        internal void SetPracticeActive(bool active) { practice.Text = active ? "Stop practice" : "Try a recording"; }
        internal void RefreshMicrophone() { microphone.Text = Microphone.Readiness; }

        internal void ShowPracticeResult(string text)
        {
            ShowSetup();
            practiceText.Text = ForDisplay(text);
            practiceText.Visible = true;
            ((Panel)pages[0]).ScrollControlIntoView(practiceText);
        }

        internal void ShowAccount(string text, bool connected, bool inProgress)
        {
            account.Text = text;
            account.Tag = connected ? "okay" : "muted";
            var colors = new Palette(prefs);
            account.ForeColor = connected ? colors.Okay : colors.Muted;
            signIn.Text = inProgress ? "Cancel sign-in" : connected ? "Sign in again" : "Sign in with ChatGPT";
        }

        private void SelectPage(int index)
        {
            pageIndex = index;
            for (int i = 0; i < pages.Length; i++) pages[i].Visible = i == index;
            pages[index].BringToFront();
            UpdateIntro();
            ApplyPalette();
        }

        private void UpdateIntro()
        {
            if (!prefs.SetupComplete) intro.Text = "Sign in, check your microphone, then try a recording.";
            else if (prefs.HoldToTalk) intro.Text = "Hold " + prefs.Shortcut + " to talk. Release to transcribe.";
            else intro.Text = "Press " + prefs.Shortcut + " to start or stop dictation.";
        }

        private void UpdateShortcutHelp()
        {
            shortcutHelp.Text = shortcut.Capturing ? "Use Ctrl, Alt, Shift or Win with another key. Esc cancels." :
                prefs.HoldToTalk ? "Hold the shortcut to record. Release to transcribe." :
                "Press once to record. Press again to transcribe.";
        }

        private void ChangedAppearance() { ApplyPalette(); SavePreferences(); }

        private void ApplyPalette()
        {
            for (int i = 0; i < navigation.Length; i++) navigation[i].Selected = i == pageIndex;
            for (int i = 0; i < themes.Length; i++) themes[i].Selected = i == prefs.Theme;
            for (int i = 0; i < accents.Length; i++)
            {
                bool selected = i == prefs.Accent;
                accents[i].Selected = selected;
                accents[i].AccessibleName = Palette.Accents[i] + (selected ? ", selected" : "");
            }
            for (int i = 0; i < placements.Length; i++) placements[i].Selected = i == (prefs.BottomPill ? 1 : 0);
            var palette = new Palette(prefs);
            ApplyColors(this, palette, palette.Page);
            if (IsHandleCreated) Windows.StyleCaption(Handle, palette);
        }

        private static void ApplyColors(Control control, Palette colors, Color parentBackground)
        {
            var card = control as VoiceCard;
            Color background = Equals(control.Tag, "rail") ? colors.Rail : card == null ? parentBackground : colors.Surface;
            control.BackColor = card == null ? background : parentBackground;
            control.ForeColor = Equals(control.Tag, "muted") ? colors.Muted : Equals(control.Tag, "okay") ? colors.Okay : colors.Text;
            if (control is TextBox || control is ListBox) control.BackColor = colors.Surface;
            if (Equals(control.Tag, "rule")) control.BackColor = colors.Border;
            if (card != null) card.Colors = colors;
            var button = control as VoiceButton;
            if (button != null) button.Colors = colors;
            var recording = control as RecordingPreview;
            if (recording != null) recording.Colors = colors;
            foreach (Control child in control.Controls) ApplyColors(child, colors, background);
            control.Invalidate();
        }

        private static Panel ScrollPage(Control sections)
        {
            var panel = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(27, 23, 27, 9) };
            panel.Controls.Add(sections);
            return panel;
        }

        private static TableLayoutPanel Grid(Padding padding)
        {
            var grid = new TableLayoutPanel();
            ConfigureGrid(grid, padding);
            return grid;
        }

        private static void ConfigureGrid(TableLayoutPanel grid, Padding padding)
        {
            grid.Dock = DockStyle.Top;
            grid.AutoSize = true;
            grid.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            grid.Padding = padding;
            grid.ColumnCount = 1;
            grid.Margin = Padding.Empty;
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        }

        private static Control Heading(string title, Control description)
        {
            var block = Grid(new Padding(0, 0, 0, 14));
            var label = LabelOf(title);
            label.Font = new Font("Segoe UI Semibold", 24);
            label.Margin = new Padding(0, 0, 0, 2);
            Append(block, label);
            Append(block, description);
            return block;
        }

        private static TableLayoutPanel Card(string title = null)
        {
            var card = new VoiceCard();
            ConfigureGrid(card, new Padding(14, 9, 14, 9));
            card.Margin = new Padding(0, 0, 0, 10);
            if (title != null)
            {
                var label = LabelOf(title);
                label.Font = new Font("Segoe UI Semibold", 11);
                Append(card, label);
            }
            return card;
        }

        private static void Append(TableLayoutPanel grid, Control control)
        {
            grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.Controls.Add(control, 0, grid.RowCount++);
        }

        private static FlowLayoutPanel Flow(params Control[] children)
        {
            var row = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
            row.Controls.AddRange(children);
            return row;
        }

        private static Label LabelOf(string value, string role = null)
        {
            return new Label { Text = value, AutoSize = true, MaximumSize = new Size(448, 0), Tag = role,
                Margin = new Padding(1, 3, 2, 3) };
        }

        private static VoiceButton ButtonOf(string title, Action action = null)
        {
            var button = new VoiceButton { Text = title, AutoSize = true, Padding = new Padding(10, 1, 10, 1),
                Margin = new Padding(1, 4, 5, 3), MinimumSize = new Size(0, 33) };
            if (action != null) button.Click += delegate { action(); };
            return button;
        }

        private static CheckBox Check(string title, bool selected, Action<bool> change)
        {
            var box = new CheckBox { Text = title, Checked = selected, AutoSize = true, Margin = new Padding(1, 4, 2, 3) };
            box.CheckedChanged += delegate { change(box.Checked); };
            return box;
        }

        private static Panel Rule()
        {
            return new Panel { Dock = DockStyle.Top, Height = 1, Tag = "rule", Margin = new Padding(1, 3, 1, 3) };
        }

        private static Control OptionRow(string title, Control choices)
        {
            var row = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Top,
                ColumnCount = 2, Margin = new Padding(0, 3, 0, 3) };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var label = LabelOf(title);
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            choices.Dock = DockStyle.None;
            row.Controls.Add(label, 0, 0);
            row.Controls.Add(choices, 1, 0);
            return row;
        }

        private static Control Choices(string[] labels, VoiceButton[] buttons, Action<int> choose)
        {
            var tray = Flow();
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                buttons[i] = ButtonOf(labels[i], () => choose(index));
                buttons[i].MinimumSize = new Size(60, 29);
                buttons[i].Margin = new Padding(1, 0, 1, 0);
                tray.Controls.Add(buttons[i]);
            }
            return tray;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (prefs != null) Windows.StyleCaption(Handle, new Palette(prefs));
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && mark != null) { mark.Dispose(); mark = null; }
        }

        private sealed class ShortcutBox : TextBox
        {
            internal Action<Shortcut> Change;
            internal Action Escape;
            internal bool Capturing;

            internal ShortcutBox() { ReadOnly = true; TabStop = false; Width = 174; Margin = new Padding(1, 8, 9, 3); }

            protected override bool ProcessCmdKey(ref Message message, Keys key)
            {
                if (!Capturing || key == Keys.Tab || key == (Keys.Shift | Keys.Tab))
                    return base.ProcessCmdKey(ref message, key);
                if (key == Keys.Escape) { Escape(); return true; }
                var choice = Shortcut.FromKeys(key);
                if (choice.IsValid) Change(choice);
                return true;
            }
        }

        private sealed class RecordingPreview : Control
        {
            internal Palette Colors;
            internal RecordingPreview() { DoubleBuffered = true; }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (Colors == null) return;
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float dpi = DeviceDpi / 96f;
                g.ScaleTransform(dpi, dpi);
                VoiceShape.Box(g, new RectangleF(1, 7, 172, 39), 19, Colors.Surface, Colors.Border);
                VoiceShape.Box(g, new RectangleF(185, 7, 143, 39), 19, Colors.Surface, Colors.Border);
                using (var red = new SolidBrush(Colors.Record)) g.FillEllipse(red, 13, 23, 7, 7);
                VoiceShape.Wave(g, 28, 26, .84f, .72f, Colors.AccentInk);
                VoiceShape.Box(g, new RectangleF(116, 15, 23, 23), 11, Colors.Well, Color.Transparent);
                VoiceShape.Box(g, new RectangleF(144, 15, 23, 23), 11, Colors.Accent, Color.Transparent);
                VoiceShape.Box(g, new RectangleF(199, 21, 10, 10), 5, Color.Transparent, Colors.Muted);
                using (var ink = new SolidBrush(Colors.Muted))
                {
                    g.DrawString("0:12", Font, ink, 63, 18);
                    g.DrawString("×", Font, ink, 121, 17);
                }
                using (var accent = new SolidBrush(Colors.OnAccent)) g.FillRectangle(accent, 152, 23, 7, 7);
                using (var ink = new SolidBrush(Colors.Text)) g.DrawString("Transcribing…", Font, ink, 217, 18);
            }
        }
    }
}

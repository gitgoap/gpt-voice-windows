using System;
using System.Drawing;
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
        private readonly Panel content = new Panel { Dock = DockStyle.Fill };
        private readonly Label intro = LabelOf("");
        private readonly Label account = LabelOf("");
        private readonly Label microphone = LabelOf("");
        private readonly Label shortcutHelp = LabelOf("", "muted");
        private readonly Label feedback = LabelOf("");
        private readonly Label historyStatus = LabelOf("");
        private readonly Button signIn = ButtonOf("Sign in with ChatGPT");
        private readonly Button practice = ButtonOf("Try a recording");
        private readonly Button retry = ButtonOf("Retry transcription");
        private readonly Button setupTab = ButtonOf("Settings");
        private readonly Button historyTab = ButtonOf("History");
        private readonly Button historyCopy = ButtonOf("Copy");
        private readonly Button historyDelete = ButtonOf("Delete");
        private readonly Button historyClear = ButtonOf("Clear all");
        private readonly Button historySave = ButtonOf("Retry save");
        private readonly ShortcutBox shortcut = new ShortcutBox();
        private readonly TextBox practiceText = new TextBox { ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 60 };
        private readonly ListBox history = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
        private readonly TextBox preview = new TextBox { ReadOnly = true, Multiline = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical };
        private readonly Panel setup;
        private readonly TableLayoutPanel historyPage;
        private bool showingHistory;

        internal bool CapturingShortcut { get { return Visible && shortcut.Focused && shortcut.Capturing; } }

        internal SettingsWindow(LocalData data, Icon icon)
        {
            this.data = data;
            prefs = data.Preferences;
            Icon = icon;
            Text = "GPT Voice Windows";
            BackColor = SystemColors.Control;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(650, 690);
            MinimumSize = new Size(595, 525);
            Font = new Font("Segoe UI", 10);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var header = Grid(new Padding(22, 14, 22, 6));
            var title = LabelOf("GPT Voice Windows");
            title.Font = new Font("Segoe UI Semibold", 21);
            title.ForeColor = SystemColors.WindowText;
            if (icon != null)
            {
                var mark = new PictureBox { Size = new Size(38, 38), Image = icon.ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom };
                Append(header, Flow(mark, title));
            }
            else Append(header, title);
            intro.Tag = "muted";
            Append(header, intro);
            root.Controls.Add(header, 0, 0);
            setupTab.Click += delegate { ShowSetup(); };
            historyTab.Click += delegate { SelectPage(true); };
            var tabs = Flow(setupTab, historyTab);
            tabs.Padding = new Padding(23, 1, 0, 3);
            root.Controls.Add(tabs, 0, 1);

            setup = BuildSetup();
            historyPage = BuildHistory();
            content.Controls.Add(historyPage);
            content.Controls.Add(setup);
            root.Controls.Add(content, 0, 2);

            var done = ButtonOf("Done", delegate { prefs.SetupComplete = true; SavePreferences(); Hide(); });
            var footer = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2,
                Padding = new Padding(23, 5, 22, 9), Tag = "card" };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            feedback.Dock = DockStyle.Fill;
            feedback.TextAlign = ContentAlignment.MiddleLeft;
            feedback.Tag = "muted";
            footer.Controls.Add(feedback, 0, 0);
            footer.Controls.Add(done, 1, 0);
            root.Controls.Add(footer, 0, 3);
            Controls.Add(root);
            FormClosing += delegate(object sender, FormClosingEventArgs e) {
                if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
            };
            Activated += delegate { ApplyPalette(); };
            SelectPage(false);
            RefreshHistory();
        }

        private Panel BuildSetup()
        {
            var scroller = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(22, 8, 22, 8) };
            var sections = Grid(Padding.Empty);
            var chat = Card("ChatGPT account");
            account.Tag = "muted";
            Append(chat, account);
            signIn.Tag = "primary";
            signIn.Click += delegate { SignIn(); };
            Append(chat, Flow(signIn));
            Append(sections, chat);

            var mic = Card("Microphone");
            microphone.Tag = "muted";
            Append(mic, microphone);
            Append(mic, Flow(ButtonOf("Microphone settings", delegate {
                try { using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    "ms-settings:privacy-microphone") { UseShellExecute = true })) { } }
                catch (System.ComponentModel.Win32Exception) { ShowFeedback("Open Windows Settings and search for Microphone privacy."); }
            })));
            Append(sections, mic);

            var dictation = Card("Shortcut and paste");
            Append(dictation, shortcutHelp);
            shortcut.Text = prefs.Shortcut.ToString();
            shortcut.AccessibleName = "Global dictation shortcut";
            var change = ButtonOf("Change shortcut");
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
            Append(dictation, Flow(shortcut, change, test));
            Append(dictation, Flow(Check("Hold to talk", prefs.HoldToTalk, value => {
                prefs.HoldToTalk = value;
                UpdateShortcutHelp();
                UpdateIntro();
                SavePreferences();
            }), Check("Paste automatically into the active app", prefs.AutoPaste, value => {
                prefs.AutoPaste = value; SavePreferences();
            })));
            UpdateShortcutHelp();
            Append(sections, dictation);

            var exercise = Card("Practice");
            Append(exercise, LabelOf("Try dictation here before using the shortcut in another app.", "muted"));
            practice.Click += delegate { Practice(); };
            retry.Click += delegate { Retry(); };
            retry.Visible = false;
            Append(exercise, Flow(practice, retry));
            practiceText.Dock = DockStyle.Top;
            practiceText.AccessibleName = "Practice transcript";
            practiceText.Visible = false;
            Append(exercise, practiceText);
            Append(sections, exercise);

            var appearance = Card("Appearance and startup");
            Append(appearance, Flow(
                Choice("Theme", new[] { "System", "Light", "Dark" }, prefs.Theme, i => { prefs.Theme = i; ChangedAppearance(); }),
                Choice("Accent", Palette.Accents, prefs.Accent, i => { prefs.Accent = i; ChangedAppearance(); }),
                Choice("Pill placement", new[] { "Top", "Bottom" }, prefs.BottomPill ? 1 : 0, i => { prefs.BottomPill = i == 1; SavePreferences(); })));
            Append(appearance, Check("Play recording sounds", prefs.Sounds, value => { prefs.Sounds = value; SavePreferences(); }));
            var startup = new CheckBox { Text = "Launch at Windows sign-in", AutoSize = true, Checked = Windows.StartsAtLogin };
            startup.CheckedChanged += delegate {
                try { Windows.StartsAtLogin = startup.Checked; }
                catch (UnauthorizedAccessException) { ShowFeedback("Windows did not allow the startup setting to change."); }
                catch (System.Security.SecurityException) { ShowFeedback("Windows did not allow the startup setting to change."); }
            };
            Append(appearance, startup);
            Append(sections, appearance);
            scroller.Controls.Add(sections);
            return scroller;
        }

        private TableLayoutPanel BuildHistory()
        {
            var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1,
                Padding = new Padding(22, 8, 22, 8), RowCount = 4 };
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 43));
            page.RowStyles.Add(new RowStyle(SizeType.Percent, 57));
            page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            historyStatus.Tag = "muted";
            page.Controls.Add(historyStatus, 0, 0);
            history.AccessibleName = "Saved transcripts";
            preview.AccessibleName = "Selected transcript";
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

        internal void ShowSetup() { SelectPage(false); }
        internal void ShowFeedback(string text) { feedback.Text = text; }
        internal void SetRetry(bool available) { retry.Visible = available; }
        internal void SetPracticeActive(bool active) { practice.Text = active ? "Stop practice" : "Try a recording"; }
        internal void RefreshMicrophone() { microphone.Text = Microphone.Readiness; }

        internal void ShowPracticeResult(string text)
        {
            ShowSetup();
            practiceText.Text = ForDisplay(text);
            practiceText.Visible = true;
            setup.ScrollControlIntoView(practiceText);
        }

        internal void ShowAccount(string text, bool connected, bool inProgress)
        {
            account.Text = text;
            signIn.Text = inProgress ? "Cancel sign-in" : connected ? "Sign in again" : "Sign in with ChatGPT";
        }

        private void SelectPage(bool showHistory)
        {
            showingHistory = showHistory;
            setup.Visible = !showHistory;
            historyPage.Visible = showHistory;
            if (showHistory) historyPage.BringToFront();
            else setup.BringToFront();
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
            setupTab.Tag = showingHistory ? null : "primary";
            historyTab.Tag = showingHistory ? "primary" : null;
            ApplyColors(this, new Palette(prefs), false);
        }

        private static void ApplyColors(Control control, Palette colors, bool insideCard)
        {
            bool card = insideCard || Equals(control.Tag, "card");
            control.BackColor = card ? colors.Surface : colors.Page;
            control.ForeColor = Equals(control.Tag, "muted") ? colors.Muted : colors.Text;
            if (control is TextBox || control is ListBox || control is ComboBox) control.BackColor = colors.Surface;
            var button = control as Button;
            if (button != null)
            {
                bool primary = Equals(button.Tag, "primary");
                button.BackColor = primary ? colors.Accent : colors.Surface;
                button.ForeColor = primary ? colors.OnAccent : colors.Text;
                button.FlatAppearance.BorderColor = primary ? colors.Accent : colors.Border;
            }
            foreach (Control child in control.Controls) ApplyColors(child, colors, card);
        }

        private static TableLayoutPanel Grid(Padding padding)
        {
            var grid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = padding, ColumnCount = 1 };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            return grid;
        }

        private static TableLayoutPanel Card(string title)
        {
            var card = Grid(new Padding(14, 6, 14, 6));
            card.Tag = "card";
            card.Margin = new Padding(0, 0, 0, 8);
            var label = LabelOf(title);
            label.Font = new Font("Segoe UI Semibold", 12);
            Append(card, label);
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
            return new Label { Text = value, AutoSize = true, MaximumSize = new Size(490, 0), Tag = role,
                Margin = new Padding(2, 3, 3, 3) };
        }

        private static Button ButtonOf(string title, Action action = null)
        {
            var button = new Button { Text = title, AutoSize = true, FlatStyle = FlatStyle.Flat,
                Padding = new Padding(8, 2, 8, 2), MinimumSize = new Size(0, 31), Cursor = Cursors.Hand };
            if (action != null) button.Click += delegate { action(); };
            return button;
        }

        private static CheckBox Check(string title, bool selected, Action<bool> change)
        {
            var box = new CheckBox { Text = title, Checked = selected, AutoSize = true };
            box.CheckedChanged += delegate { change(box.Checked); };
            return box;
        }

        private static Control Choice(string label, string[] values, int chosen, Action<int> change)
        {
            var grid = Grid(Padding.Empty);
            grid.Dock = DockStyle.None;
            grid.Width = 137;
            var box = new ComboBox { Width = 128, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = label };
            box.Items.AddRange(values);
            box.SelectedIndex = Math.Max(0, Math.Min(values.Length - 1, chosen));
            box.SelectedIndexChanged += delegate { change(box.SelectedIndex); };
            Append(grid, LabelOf(label));
            Append(grid, box);
            return grid;
        }

        private sealed class ShortcutBox : TextBox
        {
            internal Action<Shortcut> Change;
            internal Action Escape;
            internal bool Capturing;

            internal ShortcutBox() { ReadOnly = true; TabStop = false; Width = 198; Margin = new Padding(3, 6, 9, 3); }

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
    }
}

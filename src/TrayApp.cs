using System;
using System.Diagnostics;
using System.Drawing;
using System.Media;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace GPTVoiceWindows
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "--close-for-upgrade")
            {
                Environment.ExitCode = UpgradeShutdown.Close(args[1]);
                return;
            }

            bool first;
            using (var instance = new Mutex(false, @"Local\GPTVoiceWindows-230278ac-a621-455f-8684-35ff17441f35", out first))
            {
                bool background = Array.IndexOf(args, "--background") >= 0;
                if (!first)
                {
                    if (!background) TrayMessages.RequestOpen();
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var app = new TrayApp(new LocalData(LocalData.DefaultFolder), background))
                    Application.Run(app);
            }
        }
    }

    internal sealed class TrayApp : ApplicationContext
    {
        private readonly LocalData data;
        private readonly Preferences prefs;
        private readonly TrayMessages messages = new TrayMessages();
        private readonly SettingsWindow settings;
        private readonly NotifyIcon tray;
        private readonly Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        private readonly CodexSignIn account;
        private readonly TranscriptionClient client;
        private readonly RecordingPill pill;
        private readonly Timer recorder = new Timer { Interval = 40 };
        private readonly Timer shortcutTest = new Timer { Interval = 12000 };
        private readonly Stopwatch stopwatch = new Stopwatch();
        private readonly ToolStripMenuItem retryItem, copyItem, cancelItem, trayStatus;
        private Microphone microphone;
        private Take current, retry;
        private CancellationTokenSource signIn, request;
        private string lastTranscript;
        private bool delivering, quitting;

        internal TrayApp(LocalData data, bool background)
        {
            this.data = data;
            prefs = data.Preferences;
            account = new CodexSignIn(LocalData.DefaultFolder);
            client = new TranscriptionClient(account);
            settings = new SettingsWindow(data, icon);
            pill = new RecordingPill(Stop, Cancel);
            var menu = new ContextMenuStrip();
            var open = menu.Items.Add("Open GPT Voice Windows", null, delegate { Open(); });
            open.Font = new Font(open.Font, FontStyle.Bold);
            trayStatus = new ToolStripMenuItem("Ready") { Enabled = false };
            menu.Items.Add(trayStatus);
            menu.Items.Add(new ToolStripSeparator());
            copyItem = (ToolStripMenuItem)menu.Items.Add("Copy last transcript", null, delegate { Copy(lastTranscript); });
            retryItem = (ToolStripMenuItem)menu.Items.Add("Retry transcription", null, delegate { Retry(); });
            cancelItem = (ToolStripMenuItem)menu.Items.Add("Cancel dictation", null, delegate { Cancel(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit", null, delegate { Quit(); });
            tray = new NotifyIcon { Icon = icon, Text = "GPT Voice Windows", ContextMenuStrip = menu, Visible = true };
            tray.DoubleClick += delegate { Open(); };
            menu.Opening += delegate {
                copyItem.Enabled = lastTranscript != null;
                retryItem.Enabled = retry != null && signIn == null;
                cancelItem.Enabled = microphone != null || request != null;
            };

            messages.OpenRequested = Open;
            messages.UpgradeRequested = Quit;
            messages.Pressed = Pressed;
            settings.SignIn = Connect;
            settings.Practice = delegate { if (microphone != null) Stop(); else Start(true); };
            settings.Retry = Retry;
            settings.Copy = Copy;
            settings.SaveShortcut = SetShortcut;
            settings.TestShortcut = TestShortcut;
            settings.SavePreferences = SavePreferences;
            settings.Activated += delegate {
                if (signIn == null) RefreshAccount();
                settings.RefreshMicrophone();
            };
            recorder.Tick += delegate {
                try
                {
                    Shortcut heldShortcut = current.ReleaseShortcut;
                    if (heldShortcut != null && !heldShortcut.IsHeld(Windows.KeyDown))
                    {
                        Stop();
                        return;
                    }
                    microphone.Poll();
                    pill.Sample(stopwatch.Elapsed, microphone.Level);
                    if (stopwatch.Elapsed.TotalSeconds >= microphone.LimitSeconds) Stop();
                }
                catch (InvalidOperationException error) { Fail(error.Message, "Microphone unavailable"); }
            };
            shortcutTest.Tick += delegate {
                shortcutTest.Stop();
                Feedback("No shortcut received. Choose a different combination and try again.");
            };
            if (!messages.TryRegister(prefs.Shortcut))
                Feedback("The shortcut is unavailable. Choose another combination in Settings.");
            if (!background || !prefs.SetupComplete || messages.Registered == null) Open();
        }

        private void Open()
        {
            if (!settings.Visible) settings.Show();
            if (settings.WindowState == FormWindowState.Minimized) settings.WindowState = FormWindowState.Normal;
            settings.Activate();
        }

        private bool SetShortcut(Shortcut shortcut)
        {
            if (microphone != null || request != null || delivering)
            {
                Feedback("Finish the current recording before changing the shortcut.");
                return false;
            }
            if (!messages.TryRegister(shortcut))
            {
                Feedback("Windows or another app already uses this shortcut. Try another.");
                return false;
            }
            shortcutTest.Stop();
            prefs.HotkeyKey = shortcut.Key;
            prefs.HotkeyModifiers = shortcut.Modifiers;
            Feedback("Shortcut saved.");
            SavePreferences();
            return true;
        }

        private void TestShortcut()
        {
            if (messages.Registered == null) { Feedback("Choose an available shortcut first."); return; }
            if (microphone != null || request != null || delivering) return;
            Feedback("Press " + prefs.Shortcut + " now.");
            shortcutTest.Stop();
            shortcutTest.Start();
        }

        private void SavePreferences()
        {
            if (!data.SaveSettings()) Feedback("Windows could not save your settings.");
        }

        private void Pressed()
        {
            if (settings.CapturingShortcut) return;
            if (shortcutTest.Enabled)
            {
                shortcutTest.Stop();
                Feedback("Shortcut received.");
            }
            else if (microphone != null)
            {
                if (current.ReleaseShortcut == null) Stop();
            }
            else
            {
                Shortcut heldShortcut = prefs.HoldToTalk ? messages.Registered : null;
                if (heldShortcut == null || heldShortcut.IsHeld(Windows.KeyDown))
                    Start(settings.Visible && settings.ContainsFocus, heldShortcut);
            }
        }

        private async void Connect()
        {
            if (signIn != null) { signIn.Cancel(); return; }
            if (microphone != null || request != null || delivering)
            {
                Feedback("Finish the current recording before signing in.");
                return;
            }
            var cancel = new CancellationTokenSource();
            signIn = cancel;
            settings.ShowAccount("Starting Codex sign-in…", false, true);
            string outcome = null;
            try
            {
                await account.Connect(new Progress<string>(message => {
                    if (signIn == cancel && !quitting) settings.ShowAccount(message, false, true);
                }), cancel.Token);
            }
            catch (OperationCanceledException) { outcome = "Sign-in canceled."; }
            catch (DictationError error) { outcome = error.Message; }
            catch (Exception) { outcome = "Codex sign-in could not start. Try again or update Codex CLI."; }
            finally
            {
                signIn = null;
                cancel.Dispose();
                if (!quitting) RefreshAccount(outcome);
            }
        }

        private void RefreshAccount(string outcome = null)
        {
            var session = Session.Load();
            settings.ShowAccount(outcome ?? (session == null
                ? "Use your ChatGPT account through Codex."
                : session.ExpiresSoon ? "ChatGPT session found. Codex will renew it." : "Connected through Codex."),
                session != null, false);
        }

        private void Start(bool practice, Shortcut heldShortcut = null)
        {
            if (request != null || delivering || quitting) return;
            if (signIn != null) { Feedback("Finish ChatGPT sign-in before dictating."); return; }
            if (Session.Load() == null)
            {
                Open();
                settings.ShowSetup();
                Feedback("Sign in with ChatGPT before recording.");
                return;
            }
            shortcutTest.Stop();
            var take = new Take { Practice = practice, Target = new PasteTarget(), ReleaseShortcut = heldShortcut };
            current = take;
            try { microphone = new Microphone(); }
            catch (InvalidOperationException error) { Fail(error.Message, "Microphone unavailable"); return; }
            retry = null;
            settings.SetRetry(false);
            settings.SetPracticeActive(practice);
            Feedback(heldShortcut == null ? "Recording. Press " + prefs.Shortcut + " again or select Stop." :
                "Recording. Release " + heldShortcut + " to transcribe.");
            pill.Present(take.Target.Foreground, prefs, "00:00", true, false);
            stopwatch.Restart();
            recorder.Start();
            if (prefs.Sounds) SystemSounds.Asterisk.Play();
        }

        private void Stop()
        {
            if (microphone == null) return;
            recorder.Stop();
            try { current.Wave = microphone.Finish(); }
            catch (InvalidOperationException error) { Fail(error.Message, "Microphone unavailable"); return; }
            CloseMicrophone();
            if (prefs.Sounds) SystemSounds.Beep.Play();
            if (current.Wave == null) { Fail("No speech found. Try another recording.", "No speech found"); return; }
            Send(current);
        }

        private void Retry()
        {
            if (retry == null || request != null || signIn != null || delivering || microphone != null) return;
            Send(retry);
        }

        private async void Send(Take take)
        {
            var cancel = new CancellationTokenSource();
            request = cancel;
            current = take;
            retry = null;
            settings.SetRetry(false);
            settings.SetPracticeActive(false);
            Feedback("Transcribing with ChatGPT…");
            pill.Present(take.Target.Foreground, prefs, "Transcribing…", false, true);
            try
            {
                string transcript = await client.Transcribe(take.Wave, cancel.Token);
                if (request != cancel) return;
                request = null;
                delivering = true;
                try
                {
                    if (take.Practice)
                    {
                        settings.ShowPracticeResult(transcript);
                        Feedback("Practice complete.");
                        pill.Present(take.Target.Foreground, prefs, "Practice complete", false, false);
                    }
                    else await Deliver(take.Target, transcript);
                }
                finally { delivering = false; }
            }
            catch (Exception error)
            {
                if (request != cancel) return;
                var known = error as DictationError;
                if (known == null || known.CanRetry) retry = take;
                string reason = known != null ? known.Message :
                    error is HttpRequestException || error is OperationCanceledException
                    ? "ChatGPT could not be reached. Check your connection, then retry."
                    : "Transcription failed. Try again.";
                Fail(reason, "Transcription stopped");
                settings.SetRetry(retry != null);
            }
            finally
            {
                if (request == cancel) request = null;
                if (current == take && request == null) current = null;
                cancel.Dispose();
                if (quitting) ExitThread();
            }
        }

        private async Task Deliver(PasteTarget target, string transcript)
        {
            lastTranscript = transcript;
            var delivery = await TranscriptDelivery.Send(messages.Handle, target, transcript, prefs.AutoPaste);
            string label;
            string detail;
            switch (delivery)
            {
                case DeliveryResult.PasteSent:
                    label = "Paste sent"; detail = "Paste sent."; break;
                case DeliveryResult.TextSent:
                    label = "Text sent"; detail = "Text sent to the active field."; break;
                case DeliveryResult.PartialText:
                    label = "Text partly sent"; detail = "Text partly sent. The full transcript is available in History."; break;
                case DeliveryResult.Copied:
                    label = "Copied"; detail = "Transcript copied. Press Ctrl + V in your app."; break;
                default:
                    label = "Ready to copy";
                    string reason = !prefs.AutoPaste ? "The clipboard changed or was busy." :
                        !target.StillFocused ? "The original field lost focus." : "Windows could not insert the transcript.";
                    detail = reason + " Select Copy last transcript from the tray.";
                    break;
            }
            string appName = delivery == DeliveryResult.PasteSent || delivery == DeliveryResult.TextSent ? target.AppName() : null;
            data.Entries.Insert(0, new HistoryEntry { TimeUtc = DateTime.UtcNow, Text = transcript, Delivery = label, App = appName });
            data.SaveHistory();
            settings.RefreshHistory();
            Feedback(detail);
            pill.Present(target.Foreground, prefs, delivery == DeliveryResult.Copied ? "Copied · Ctrl + V" : label, false, false);
        }

        private void Copy(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            try { Windows.Copy(text); Feedback("Copied to the clipboard."); }
            catch (ExternalException) { Feedback("The clipboard is busy. Try Copy again."); }
        }

        private void CloseMicrophone()
        {
            recorder.Stop();
            if (microphone != null) microphone.Dispose();
            microphone = null;
            settings.SetPracticeActive(false);
        }

        private void Cancel()
        {
            var cancel = request;
            request = null;
            if (cancel != null) cancel.Cancel();
            retry = null;
            settings.SetRetry(false);
            Fail("Dictation canceled.", "Canceled");
        }

        private void Fail(string detail, string notice)
        {
            CloseMicrophone();
            IntPtr target = current == null ? Windows.GetForegroundWindow() : current.Target.Foreground;
            current = null;
            Feedback(detail);
            if (!quitting) pill.Present(target, prefs, notice, false, false);
        }

        private void Feedback(string detail)
        {
            settings.ShowFeedback(detail);
            trayStatus.Text = detail;
        }

        private void Quit()
        {
            quitting = true;
            if (!delivering) ExitThread();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                quitting = true;
                if (request != null) request.Cancel();
                if (signIn != null) signIn.Cancel();
                CloseMicrophone();
                recorder.Dispose();
                shortcutTest.Dispose();
                tray.Visible = false;
                tray.ContextMenuStrip.Dispose();
                tray.Dispose();
                messages.Dispose();
                pill.Dispose();
                settings.Dispose();
                client.Dispose();
                if (icon != null) icon.Dispose();
            }
            base.Dispose(disposing);
        }

        private sealed class Take
        {
            internal PasteTarget Target;
            internal Shortcut ReleaseShortcut;
            internal bool Practice;
            internal byte[] Wave;
        }
    }
}

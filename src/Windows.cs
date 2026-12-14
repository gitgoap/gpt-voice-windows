using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GPTVoiceWindows
{
    internal sealed class Shortcut
    {
        internal const uint Alt = 1, Control = 2, Shift = 4, Win = 8;
        internal static readonly Shortcut Default = new Shortcut(Control | Alt, (uint)Keys.Space);
        internal readonly uint Modifiers;
        internal readonly uint Key;

        internal Shortcut(uint modifiers, uint key)
        {
            Modifiers = modifiers;
            Key = key;
        }

        internal bool IsValid
        {
            get
            {
                return Modifiers > 0 && Modifiers <= 15 && Key > 0 && Key <= 254 &&
                    Key != (uint)Keys.F12 && Key != (uint)Keys.Tab && Key != (uint)Keys.Escape &&
                    Key != (uint)Keys.ControlKey && Key != (uint)Keys.Menu && Key != (uint)Keys.ShiftKey &&
                    Key != (uint)Keys.LWin && Key != (uint)Keys.RWin;
            }
        }

        internal static Shortcut FromKeys(Keys keys)
        {
            uint mods = 0;
            if ((keys & Keys.Control) != 0) mods |= Control;
            if ((keys & Keys.Alt) != 0) mods |= Alt;
            if ((keys & Keys.Shift) != 0) mods |= Shift;
            if (Windows.KeyDown(Keys.LWin) || Windows.KeyDown(Keys.RWin)) mods |= Win;
            return new Shortcut(mods, (uint)(keys & Keys.KeyCode));
        }

        internal bool IsHeld(Func<Keys, bool> keyDown)
        {
            return keyDown((Keys)Key) &&
                ((Modifiers & Control) == 0 || keyDown(Keys.ControlKey)) &&
                ((Modifiers & Alt) == 0 || keyDown(Keys.Menu)) &&
                ((Modifiers & Shift) == 0 || keyDown(Keys.ShiftKey)) &&
                ((Modifiers & Win) == 0 || keyDown(Keys.LWin) || keyDown(Keys.RWin));
        }

        public override string ToString()
        {
            var name = new StringBuilder();
            if ((Modifiers & Control) != 0) name.Append("Ctrl + ");
            if ((Modifiers & Alt) != 0) name.Append("Alt + ");
            if ((Modifiers & Shift) != 0) name.Append("Shift + ");
            if ((Modifiers & Win) != 0) name.Append("Win + ");
            return name.Append(new KeysConverter().ConvertToString((Keys)Key)).ToString();
        }
    }

    internal sealed class TrayMessages : NativeWindow, IDisposable
    {
        private static readonly uint OpenMessage = Windows.RegisterWindowMessage("GPTVoiceWindows.ShowSettings");
        internal static readonly uint UpgradeMessage = Windows.RegisterWindowMessage("GPTVoiceWindows.CloseForUpgrade");
        private int id;
        internal Shortcut Registered { get; private set; }
        internal Action Pressed, OpenRequested, UpgradeRequested;

        internal TrayMessages()
        {
            CreateHandle(new CreateParams { Caption = "GPT Voice Windows messages", Style = unchecked((int)0x80000000) });
        }

        internal static void RequestOpen()
        {
            Windows.PostMessage(new IntPtr(0xffff), OpenMessage, IntPtr.Zero, IntPtr.Zero);
        }

        internal bool TryRegister(Shortcut shortcut)
        {
            if (Registered != null && Registered.Key == shortcut.Key && Registered.Modifiers == shortcut.Modifiers)
                return true;

            int nextId = id == 1 ? 2 : 1;
            const uint noRepeat = 0x4000;
            if (!shortcut.IsValid || !Windows.RegisterHotKey(Handle, nextId, shortcut.Modifiers | noRepeat, shortcut.Key))
                return false;

            if (id != 0) Windows.UnregisterHotKey(Handle, id);
            id = nextId;
            Registered = shortcut;
            return true;
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x0312 && message.WParam.ToInt32() == id && Pressed != null) Pressed();
            else if (message.Msg == OpenMessage && OpenRequested != null) OpenRequested();
            else if (message.Msg == UpgradeMessage && UpgradeRequested != null) UpgradeRequested();
            else base.WndProc(ref message);
        }

        public void Dispose()
        {
            if (id != 0) Windows.UnregisterHotKey(Handle, id);
            DestroyHandle();
        }
    }

    internal sealed class PasteTarget
    {
        internal readonly IntPtr Foreground = Windows.GetForegroundWindow();
        internal readonly uint ClipboardVersion = Windows.GetClipboardSequenceNumber();
        private readonly IntPtr focus;
        private readonly uint processId;

        internal PasteTarget()
        {
            Windows.GetWindowThreadProcessId(Foreground, out processId);
            focus = Windows.FocusOf(Foreground);
        }

        internal bool ClipboardUnchanged
        {
            get { return ClipboardVersion == Windows.GetClipboardSequenceNumber(); }
        }

        internal bool StillFocused
        {
            get
            {
                uint currentProcess;
                Windows.GetWindowThreadProcessId(Foreground, out currentProcess);
                return focus != IntPtr.Zero && processId != Windows.ProcessId && currentProcess == processId &&
                    Windows.GetForegroundWindow() == Foreground && Windows.FocusOf(Foreground) == focus;
            }
        }

        internal string AppName()
        {
            try
            {
                using (var process = Process.GetProcessById((int)processId))
                {
                    var description = FileVersionInfo.GetVersionInfo(process.MainModule.FileName).FileDescription;
                    return string.IsNullOrWhiteSpace(description) ? process.ProcessName : description;
                }
            }
            catch (System.ComponentModel.Win32Exception) { return null; }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
        }
    }

    internal static class Windows
    {
        private const string StartupKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppName = "GPT Voice Windows";
        internal static readonly uint ProcessId = GetCurrentProcessId();

        internal static bool StartsAtLogin
        {
            get { return Registry.GetValue(@"HKEY_CURRENT_USER\" + StartupKey, AppName, null) != null; }
            set
            {
                using (var key = Registry.CurrentUser.CreateSubKey(StartupKey))
                {
                    if (value) key.SetValue(AppName, "\"" + Application.ExecutablePath + "\" --background");
                    else key.DeleteValue(AppName, false);
                }
            }
        }

        internal static bool SystemDark
        {
            get
            {
                return Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme", 1) ?? 1) == 0;
            }
        }

        internal static void StyleCaption(IntPtr window, Palette colors)
        {
            int dark = colors.Dark && !SystemInformation.HighContrast ? 1 : 0;
            if (DwmSetWindowAttribute(window, 20, ref dark, sizeof(int)) != 0)
                DwmSetWindowAttribute(window, 19, ref dark, sizeof(int));
            if (SystemInformation.HighContrast) return;
            int background = System.Drawing.ColorTranslator.ToWin32(colors.Rail);
            int foreground = System.Drawing.ColorTranslator.ToWin32(colors.Text);
            DwmSetWindowAttribute(window, 35, ref background, sizeof(int));
            DwmSetWindowAttribute(window, 36, ref foreground, sizeof(int));
        }

        internal static void Copy(string text)
        {
            Clipboard.SetDataObject(new DataObject(DataFormats.UnicodeText, text), true, 3, 20);
        }

        internal static bool Paste()
        {
            if (ModifiersDown || KeyDown(Keys.V)) return false;

            Input[] keys = { Keystroke(Keys.ControlKey, false), Keystroke(Keys.V, false),
                Keystroke(Keys.V, true), Keystroke(Keys.ControlKey, true) };
            uint sent = SendInput((uint)keys.Length, keys, Marshal.SizeOf(typeof(Input)));
            if (sent > 0 && sent < keys.Length)
            {
                Input[] release = { Keystroke(Keys.V, true), Keystroke(Keys.ControlKey, true) };
                SendInput((uint)release.Length, release, Marshal.SizeOf(typeof(Input)));
            }
            return sent >= 2; // The paste chord was already sent, even if a key-up needed repair.
        }

        internal static bool ModifiersDown
        {
            get
            {
                return KeyDown(Keys.ControlKey) || KeyDown(Keys.Menu) || KeyDown(Keys.ShiftKey) ||
                    KeyDown(Keys.LWin) || KeyDown(Keys.RWin);
            }
        }

        internal static DeliveryResult InsertText(string text)
        {
            // Keep the input queue bounded. The clipboard path handles longer recordings.
            if (ModifiersDown || text.Length == 0 || text.Length > 8192) return DeliveryResult.ReadyToCopy;

            const uint unicode = 4, keyUp = 2;
            var inputs = new Input[text.Length * 2];
            for (int i = 0; i < text.Length; i++)
            {
                inputs[2 * i] = new Input { Type = 1, Data = new InputData {
                    Keyboard = new KeyboardInput { Scan = text[i], Flags = unicode } } };
                inputs[2 * i + 1] = new Input { Type = 1, Data = new InputData {
                    Keyboard = new KeyboardInput { Scan = text[i], Flags = unicode | keyUp } } };
            }

            uint sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(Input)));
            if (sent == inputs.Length) return DeliveryResult.TextSent;
            if (sent == 0) return DeliveryResult.ReadyToCopy;
            if ((sent & 1) != 0)
                SendInput(1, new[] { inputs[sent] }, Marshal.SizeOf(typeof(Input)));
            return DeliveryResult.PartialText;
        }

        internal static string OneLine(string text)
        {
            return System.Text.RegularExpressions.Regex.Replace(text, @"[\p{Cc}\p{Zl}\p{Zp}]+", " ").Trim();
        }

        internal static bool KeyDown(Keys key) { return GetAsyncKeyState((int)key) < 0; }

        internal static IntPtr FocusOf(IntPtr window)
        {
            if (window == IntPtr.Zero) return IntPtr.Zero;
            uint process;
            uint thread = GetWindowThreadProcessId(window, out process);
            var info = new GuiThreadInfo { Size = Marshal.SizeOf(typeof(GuiThreadInfo)) };
            return thread != 0 && GetGUIThreadInfo(thread, ref info) ? info.Focus : IntPtr.Zero;
        }

        private static Input Keystroke(Keys key, bool up)
        {
            return new Input { Type = 1, Data = new InputData { Keyboard = new KeyboardInput {
                Key = (ushort)key, Flags = up ? 2u : 0u } } };
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct GuiThreadInfo
        {
            internal int Size, Flags;
            internal IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret;
            internal int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Input { internal uint Type; internal InputData Data; }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputData
        {
            [FieldOffset(0)] internal KeyboardInput Keyboard;
            [FieldOffset(0)] internal MouseInput Mouse; // The native union is sized by MOUSEINPUT.
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KeyboardInput
        {
            internal ushort Key, Scan;
            internal uint Flags, Time;
            internal UIntPtr Extra;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MouseInput
        {
            internal int X, Y;
            internal uint Data, Flags, Time;
            internal UIntPtr Extra;
        }

        [DllImport("user32.dll", SetLastError = true)] internal static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
        [DllImport("user32.dll")] internal static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint threadId, ref GuiThreadInfo info);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] private static extern uint SendInput(uint count, Input[] inputs, int size);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    }
}

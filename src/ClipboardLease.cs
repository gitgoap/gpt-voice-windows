using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace GPTVoiceWindows
{
    internal sealed class ClipboardLease : IDisposable
    {
        private const uint UnicodeText = 13;
        private const uint Moveable = 2;
        private readonly IntPtr owner;
        private readonly List<Format> original = new List<Format>();
        internal uint WrittenVersion { get; private set; }

        internal ClipboardLease(IntPtr owner) { this.owner = owner; }

        internal bool TryWrite(uint expectedVersion, string text, bool preserve)
        {
            if (!OpenClipboard(owner)) return false;
            try
            {
                if (Windows.GetClipboardSequenceNumber() != expectedVersion) return false;
                if (preserve && !Snapshot()) return false;
                if (Windows.GetClipboardSequenceNumber() != expectedVersion) return false;

                var bytes = Encoding.Unicode.GetBytes(text + "\0");
                IntPtr memory = GlobalAlloc(Moveable, (UIntPtr)bytes.Length);
                if (memory == IntPtr.Zero) return false;
                try
                {
                    IntPtr data = GlobalLock(memory);
                    if (data == IntPtr.Zero) return false;
                    try { Marshal.Copy(bytes, 0, data, bytes.Length); }
                    finally { GlobalUnlock(memory); }
                    if (!EmptyClipboard()) return false;
                    if (SetClipboardData(UnicodeText, memory) == IntPtr.Zero)
                    {
                        RestoreFormats();
                        return false;
                    }
                    memory = IntPtr.Zero; // Windows owns it now.
                    WrittenVersion = Windows.GetClipboardSequenceNumber();
                    return true;
                }
                finally { if (memory != IntPtr.Zero) GlobalFree(memory); }
            }
            finally { CloseClipboard(); }
        }

        internal void Restore()
        {
            if (!OpenClipboard(owner)) return;
            try
            {
                if (Windows.GetClipboardSequenceNumber() == WrittenVersion && EmptyClipboard())
                    RestoreFormats();
            }
            finally { CloseClipboard(); }
        }

        private bool Snapshot()
        {
            uint id = 0;
            while (true)
            {
                SetLastError(0);
                id = EnumClipboardFormats(id);
                if (id == 0) return Marshal.GetLastWin32Error() == 0;
                // Formats with private ownership or an embedded metafile cannot be safely restored here.
                if (id == 3 || id == 0x80 || id == 0x83 || (id >= 0x200 && id <= 0x3ff)) return false;
                IntPtr source = GetClipboardData(id);
                if (source == IntPtr.Zero) return false;
                IntPtr copy = OleDuplicateData(source, (ushort)id, Moveable);
                if (copy == IntPtr.Zero) return false;
                original.Add(new Format { Id = id, Handle = copy });
            }
        }

        private void RestoreFormats()
        {
            foreach (var format in original)
            {
                if (format.Handle != IntPtr.Zero && SetClipboardData(format.Id, format.Handle) != IntPtr.Zero)
                    format.Handle = IntPtr.Zero;
            }
        }

        public void Dispose()
        {
            foreach (var format in original)
            {
                if (format.Handle == IntPtr.Zero) continue;
                if (format.Id == 2 || format.Id == 9 || format.Id == 0x82) DeleteObject(format.Handle);
                else if (format.Id == 14 || format.Id == 0x8e) DeleteEnhMetaFile(format.Handle);
                else GlobalFree(format.Handle);
            }
            original.Clear();
        }

        private sealed class Format { internal uint Id; internal IntPtr Handle; }

        [DllImport("user32.dll")] private static extern bool OpenClipboard(IntPtr owner);
        [DllImport("user32.dll")] private static extern bool CloseClipboard();
        [DllImport("user32.dll")] private static extern bool EmptyClipboard();
        [DllImport("user32.dll", SetLastError = true)] private static extern uint EnumClipboardFormats(uint format);
        [DllImport("user32.dll")] private static extern IntPtr GetClipboardData(uint format);
        [DllImport("user32.dll")] private static extern IntPtr SetClipboardData(uint format, IntPtr data);
        [DllImport("ole32.dll")] private static extern IntPtr OleDuplicateData(IntPtr source, ushort format, uint flags);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);
        [DllImport("gdi32.dll")] private static extern bool DeleteEnhMetaFile(IntPtr handle);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalFree(IntPtr handle);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr handle);
        [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr handle);
        [DllImport("kernel32.dll")] private static extern void SetLastError(uint error);
    }
}

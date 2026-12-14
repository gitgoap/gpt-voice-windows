using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace GPTVoiceWindows
{
    internal static class UpgradeShutdown
    {
        internal static int Close(string installedExe)
        {
            string path;
            try { path = Path.GetFullPath(installedExe); }
            catch (ArgumentException) { return 1; }
            catch (NotSupportedException) { return 1; }
            if (!Path.IsPathRooted(installedExe) ||
                !string.Equals(Path.GetFileName(path), "GPTVoiceWindows.exe", StringComparison.OrdinalIgnoreCase))
                return 1;

            foreach (var process in Process.GetProcessesByName("GPTVoiceWindows"))
            {
                using (process)
                {
                    if (process.Id == Windows.ProcessId || !IsInstalledCopy(process, path)) continue;
                    try
                    {
                        RequestQuit((uint)process.Id);
                        if (!process.WaitForExit(2200) && IsInstalledCopy(process, path))
                        {
                            // Builds released before the upgrade message still need to be closed.
                            process.Kill();
                            if (!process.WaitForExit(4000)) return 1;
                        }
                    }
                    catch (InvalidOperationException) { } // The app exited while we were closing it.
                    catch (Win32Exception) { return 1; }
                }
            }

            // A running elevated copy may hide its executable path from this per-user installer.
            for (int attempt = 0; attempt < 4; attempt++)
            {
                try
                {
                    using (File.Open(path, FileMode.Open, FileAccess.Write, FileShare.None)) { }
                    return 0;
                }
                catch (FileNotFoundException) { return 0; }
                catch (UnauthorizedAccessException) { return 1; }
                catch (IOException) { Thread.Sleep(150); }
            }
            return 1;
        }

        private static bool IsInstalledCopy(Process process, string path)
        {
            try { return string.Equals(process.MainModule.FileName, path, StringComparison.OrdinalIgnoreCase); }
            catch (Win32Exception) { return false; }
            catch (InvalidOperationException) { return false; }
        }

        private static void RequestQuit(uint processId)
        {
            EnumWindows((window, parameter) =>
            {
                uint owner;
                Windows.GetWindowThreadProcessId(window, out owner);
                if (owner == processId) Windows.PostMessage(window, TrayMessages.UpgradeMessage, IntPtr.Zero, IntPtr.Zero);
                return true;
            }, IntPtr.Zero);
        }

        private delegate bool WindowCallback(IntPtr window, IntPtr parameter);
        [DllImport("user32.dll")] private static extern bool EnumWindows(WindowCallback callback, IntPtr parameter);
    }
}

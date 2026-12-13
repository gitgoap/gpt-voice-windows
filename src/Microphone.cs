using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace GPTVoiceWindows
{
    internal sealed class Microphone : IDisposable
    {
        private const uint HeaderDone = 1;
        private static readonly uint HeaderSize = (uint)Marshal.SizeOf(typeof(WaveHeader));
        private readonly Buffer[] buffers = new Buffer[8];
        private readonly MemoryStream samples = new MemoryStream();
        private IntPtr device;
        private int sampleRate, nextBuffer, maxBytes, loudest;
        internal float Level { get; private set; }
        internal double LimitSeconds { get { return maxBytes / (sampleRate * 2.0); } }
        internal bool HasSpeech { get { return samples.Length >= sampleRate / 2 && loudest >= 196; } }

        internal static string Readiness
        {
            get
            {
                const string microphone = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone";
                if (Denied(microphone) || Denied(microphone + @"\NonPackaged")) return "Microphone access is off in Windows.";
                return waveInGetNumDevs() == 0 ? "No microphone detected." : "Default Windows input detected.";
            }
        }

        private static bool Denied(string key)
        {
            return string.Equals(Registry.GetValue(key, "Value", null) as string, "Deny", StringComparison.OrdinalIgnoreCase);
        }

        internal Microphone()
        {
            if (Readiness != "Default Windows input detected.") throw new InvalidOperationException(Readiness);
            try
            {
                uint result = 32; // WAVERR_BADFORMAT
                foreach (int rate in new[] { 24000, 16000, 44100 })
                {
                    sampleRate = rate;
                    var format = new WaveFormat { Tag = 1, Channels = 1, SamplesPerSecond = (uint)rate,
                        BytesPerSecond = (uint)rate * 2, BlockAlign = 2, BitsPerSample = 16 };
                    result = waveInOpen(out device, uint.MaxValue, ref format, IntPtr.Zero, IntPtr.Zero, 0);
                    if (result != 32) break;
                }
                if (result != 0)
                {
                    device = IntPtr.Zero;
                    throw new InvalidOperationException(result == 4 ? "The microphone is busy." :
                        "Windows could not open the microphone. Check microphone access and the default input.");
                }
                maxBytes = Math.Min(300 * sampleRate * 2, 19999000);
                for (int i = 0; i < buffers.Length; i++)
                {
                    var buffer = new Buffer(sampleRate / 5);
                    buffers[i] = buffer;
                    Check(waveInPrepareHeader(device, buffer.Header, HeaderSize));
                    buffer.Prepared = true;
                    Check(waveInAddBuffer(device, buffer.Header, HeaderSize));
                }
                Check(waveInStart(device));
            }
            catch { Dispose(); throw; }
        }

        internal void Poll() { Drain(true); }

        internal byte[] Finish()
        {
            Check(waveInReset(device));
            Drain(false);
            return HasSpeech ? WaveFile(samples.ToArray(), sampleRate) : null;
        }

        private void Drain(bool requeue)
        {
            int peak = 0;
            for (int i = 0; i < buffers.Length; i++)
            {
                var buffer = buffers[nextBuffer];
                var header = (WaveHeader)Marshal.PtrToStructure(buffer.Header, typeof(WaveHeader));
                if ((header.Flags & HeaderDone) == 0) break;
                int length = Math.Min((int)header.BytesRecorded, maxBytes - (int)samples.Length) & ~1;
                if (length > 0)
                {
                    Marshal.Copy(buffer.Data, buffer.Bytes, 0, length);
                    samples.Write(buffer.Bytes, 0, length);
                    for (int offset = 0; offset < length; offset += 2)
                        peak = Math.Max(peak, Math.Abs((int)(short)(buffer.Bytes[offset] | (buffer.Bytes[offset + 1] << 8))));
                }
                if (requeue) Check(waveInAddBuffer(device, buffer.Header, HeaderSize));
                nextBuffer = (nextBuffer + 1) % buffers.Length;
            }
            loudest = Math.Max(loudest, peak);
            double meter = peak > 0 ? 1.0 + 20.0 * Math.Log10(peak / 32768.0) / 48.0 : 0.0;
            Level = (float)Math.Max(Level * 0.74, Math.Max(0, meter));
        }

        internal static byte[] WaveFile(byte[] pcm, int rate)
        {
            using (var output = new MemoryStream(44 + pcm.Length))
            using (var writer = new BinaryWriter(output, Encoding.ASCII))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + pcm.Length);
                writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(rate);
                writer.Write(rate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(pcm.Length);
                writer.Write(pcm);
                return output.ToArray();
            }
        }

        private static void Check(uint result)
        {
            if (result != 0) throw new InvalidOperationException("The microphone stopped responding. Check your default input and try again.");
        }

        public void Dispose()
        {
            if (device != IntPtr.Zero) waveInReset(device);
            foreach (var buffer in buffers)
            {
                if (buffer == null) continue;
                if (!buffer.Prepared || waveInUnprepareHeader(device, buffer.Header, HeaderSize) == 0)
                {
                    Marshal.FreeHGlobal(buffer.Header);
                    Marshal.FreeHGlobal(buffer.Data);
                }
            }
            if (device != IntPtr.Zero) waveInClose(device);
            device = IntPtr.Zero;
            Array.Clear(buffers, 0, buffers.Length);
            samples.Dispose();
        }

        private sealed class Buffer
        {
            internal readonly IntPtr Data, Header;
            internal readonly byte[] Bytes;
            internal bool Prepared;

            internal Buffer(int size)
            {
                Bytes = new byte[size];
                Data = Marshal.AllocHGlobal(size);
                try
                {
                    Header = Marshal.AllocHGlobal((int)HeaderSize);
                    Marshal.StructureToPtr(new WaveHeader { Data = Data, BufferLength = (uint)size }, Header, false);
                }
                catch
                {
                    if (Header != IntPtr.Zero) Marshal.FreeHGlobal(Header);
                    Marshal.FreeHGlobal(Data);
                    throw;
                }
            }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 2)]
        private struct WaveFormat
        {
            internal ushort Tag, Channels;
            internal uint SamplesPerSecond, BytesPerSecond;
            internal ushort BlockAlign, BitsPerSample, ExtraSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WaveHeader
        {
            internal IntPtr Data;
            internal uint BufferLength, BytesRecorded;
            internal UIntPtr User;
            internal uint Flags, Loops;
            internal IntPtr Next;
            internal UIntPtr Reserved;
        }

        [DllImport("winmm.dll")] private static extern uint waveInGetNumDevs();
        [DllImport("winmm.dll")] private static extern uint waveInOpen(out IntPtr handle, uint id, ref WaveFormat format, IntPtr cb, IntPtr data, uint flags);
        [DllImport("winmm.dll")] private static extern uint waveInPrepareHeader(IntPtr handle, IntPtr header, uint size);
        [DllImport("winmm.dll")] private static extern uint waveInUnprepareHeader(IntPtr handle, IntPtr header, uint size);
        [DllImport("winmm.dll")] private static extern uint waveInAddBuffer(IntPtr handle, IntPtr header, uint size);
        [DllImport("winmm.dll")] private static extern uint waveInStart(IntPtr handle);
        [DllImport("winmm.dll")] private static extern uint waveInReset(IntPtr handle);
        [DllImport("winmm.dll")] private static extern uint waveInClose(IntPtr handle);
    }
}

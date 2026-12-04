using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Othello.Basic {
    // Each player owns one output handle. Stopping a VI releases only its own stream.
    internal sealed class WaveLoop : IDisposable {
        [StructLayout(LayoutKind.Sequential, Pack = 2)]
        private struct WaveFormat {
            public ushort encoding, channels;
            public uint sampleRate, bytesPerSecond;
            public ushort blockAlign, bitsPerSample, extraSize;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct WaveHeader {
            public IntPtr data;
            public uint byteLength, recorded;
            public IntPtr user;
            public uint flags, loops;
            public IntPtr next, reserved;
        }
        [DllImport("winmm.dll")] private static extern uint waveOutOpen(out IntPtr device, uint id,
            ref WaveFormat format, IntPtr callback, IntPtr instance, uint flags);
        [DllImport("winmm.dll")] private static extern uint waveOutPrepareHeader(IntPtr device, IntPtr header, uint size);
        [DllImport("winmm.dll")] private static extern uint waveOutWrite(IntPtr device, IntPtr header, uint size);
        [DllImport("winmm.dll")] private static extern uint waveOutReset(IntPtr device);
        [DllImport("winmm.dll")] private static extern uint waveOutUnprepareHeader(IntPtr device, IntPtr header, uint size);
        [DllImport("winmm.dll")] private static extern uint waveOutClose(IntPtr device);

        private static readonly uint headerSize = (uint)Marshal.SizeOf(typeof(WaveHeader));
        private IntPtr device, header, data;
        private bool prepared;
        private int disposed;

        internal static IDisposable Play(short[] pcm) {
            WaveLoop loop = new WaveLoop();
            try {
                WaveFormat format = new WaveFormat { encoding = 1, channels = 1, sampleRate = MusicScore.SampleRate,
                    bytesPerSecond = MusicScore.SampleRate * 2, blockAlign = 2, bitsPerSample = 16 };
                Check(waveOutOpen(out loop.device, uint.MaxValue, ref format, IntPtr.Zero, IntPtr.Zero, 0));
                loop.data = Marshal.AllocHGlobal(pcm.Length * 2);
                Marshal.Copy(pcm, 0, loop.data, pcm.Length);
                loop.header = Marshal.AllocHGlobal((int)headerSize);
                WaveHeader block = new WaveHeader { data = loop.data, byteLength = (uint)(pcm.Length * 2) };
                Marshal.StructureToPtr(block, loop.header, false);
                Check(waveOutPrepareHeader(loop.device, loop.header, headerSize));
                loop.prepared = true;
                // Preserve the driver's prepared flag, set WHDR_BEGINLOOP | WHDR_ENDLOOP.
                block = (WaveHeader)Marshal.PtrToStructure(loop.header, typeof(WaveHeader));
                block.flags |= 4 | 8;
                block.loops = uint.MaxValue;
                Marshal.StructureToPtr(block, loop.header, false);
                Check(waveOutWrite(loop.device, loop.header, headerSize));
                return loop;
            } catch {
                loop.Dispose();
                throw;
            }
        }

        public void Dispose() {
            if (Interlocked.Exchange(ref disposed, 1) != 0) return;
            if (device != IntPtr.Zero && prepared) {
                waveOutReset(device);
                // A few older drivers can report WAVERR_STILLPLAYING briefly after reset.
                if (waveOutUnprepareHeader(device, header, headerSize) == 33) {
                    ThreadPool.QueueUserWorkItem(delegate {
                        do { Thread.Sleep(20); } while (waveOutUnprepareHeader(device, header, headerSize) == 33);
                        Free();
                    });
                    return;
                }
            }
            Free();
        }

        private void Free() {
            if (device != IntPtr.Zero) waveOutClose(device);
            if (header != IntPtr.Zero) Marshal.FreeHGlobal(header);
            if (data != IntPtr.Zero) Marshal.FreeHGlobal(data);
        }

        private static void Check(uint result) {
            if (result == 0) return;
            string message;
            switch (result) {
                case 2: case 6: message = "未找到音频输出设备"; break;
                case 4: message = "音频设备被占用"; break;
                case 32: message = "设备不支持 PCM 播放"; break;
                default: message = "音频设备错误 " + result; break;
            }
            throw new InvalidOperationException(message);
        }
    }
}

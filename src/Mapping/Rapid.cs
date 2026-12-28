using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32.SafeHandles;

namespace PadMapping
{
    // SendInput changes GetAsyncKeyState(E). A single physical E flag keeps the
    // release edge independent of our own key pulses. No key history or text.
    internal sealed class EHold : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Device
        {
            public ushort Page,
                Usage;
            public uint Flags;
            public IntPtr Target;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Packet
        {
            public uint Type,
                Size;
            public IntPtr Device,
                Param;
            public ushort Make,
                Flags,
                Reserved,
                Key;
            public uint Message,
                Extra;
        }

        [DllImport("user32.dll")]
        static extern bool RegisterRawInputDevices(Device[] devices, uint count, uint size);

        [DllImport("user32.dll", EntryPoint = "GetRawInputData")]
        static extern uint Read(IntPtr raw, uint what, out Packet data, ref uint size, uint header);

        HwndSource source;
        volatile bool held;
        int serial;
        internal int Serial
        {
            get { return Volatile.Read(ref serial); }
        }
        IntPtr physical;
        internal bool Pressed
        {
            get { return held; }
        }

        static bool Register(IntPtr target)
        {
            return RegisterRawInputDevices(
                new[]
                {
                    new Device
                    {
                        Page = 1,
                        Usage = 6,
                        Flags = target == IntPtr.Zero ? 1U : 0x2100U,
                        Target = target,
                    },
                },
                1,
                (uint)Marshal.SizeOf(typeof(Device))
            );
        }

        internal EHold(Window owner)
        {
            source = HwndSource.FromHwnd(new WindowInteropHelper(owner).Handle);
            if (source == null)
                throw new InvalidOperationException("请先打开安装器窗口。");
            source.AddHook(Input);
            if (!Register(source.Handle))
            {
                source.RemoveHook(Input);
                source = null;
                throw new InvalidOperationException("无法识别实体 E 键。请检查键盘连接后再启用。");
            }
        }

        internal void Accept(IntPtr device, int key, bool up, uint extra)
        {
            if (key != 69 || device == IntPtr.Zero || extra == 0x4D4D454B)
                return;
            if (!up)
            {
                if (!held || physical != device)
                    Interlocked.Increment(ref serial);
                physical = device;
                held = true;
            }
            else if (physical == device)
            {
                held = false;
                physical = IntPtr.Zero;
            }
        }

        IntPtr Input(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0xff)
            {
                uint size = 40;
                Packet p;
                if (Read(l, 0x10000003, out p, ref size, 24) == 40 && p.Type == 1)
                    Accept(p.Device, p.Key, (p.Flags & 1) != 0, p.Extra);
            }
            else if (msg == 0xfe && w.ToInt64() == 2 && l == physical)
            {
                physical = IntPtr.Zero;
                held = false;
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            if (source == null)
                return;
            Register(IntPtr.Zero);
            if (!source.IsDisposed)
                source.RemoveHook(Input);
            held = false;
            source = null;
        }
    }

    // One-shot high resolution waits only during rapid playback. No global
    // timeBeginPeriod changes, busy-waiting, or spin loop on older Windows.
    internal sealed class PulseTimer : WaitHandle
    {
        [DllImport("kernel32.dll", EntryPoint = "CreateWaitableTimerExW", ExactSpelling = true)]
        static extern IntPtr Create(IntPtr security, IntPtr name, uint flags, uint access);

        [DllImport("kernel32.dll", EntryPoint = "SetWaitableTimer", ExactSpelling = true)]
        static extern bool Set(SafeWaitHandle h, ref long due, int period, IntPtr a, IntPtr b, bool wake);

        readonly WaitHandle[] pair;
        readonly ManualResetEvent stop;
        bool available;

        internal PulseTimer(ManualResetEvent stop)
        {
            this.stop = stop;
            pair = new WaitHandle[] { stop, this };
            try
            {
                var h = Create(IntPtr.Zero, IntPtr.Zero, 2, 0x100002);
                if (h != IntPtr.Zero)
                {
                    SafeWaitHandle = new SafeWaitHandle(h, true);
                    available = true;
                }
            }
            catch (EntryPointNotFoundException) { }
        }

        static readonly long Millisecond = (Stopwatch.Frequency + 999L) / 1000L;

        // One millisecond E pulses only. Request the first wake slightly early
        // to compensate for scheduler latency. If the wake was actually early,
        // sleep the rest of the interval without spinning or sending a burst.
        internal bool QuickPulse()
        {
            if (!available)
                return stop.WaitOne(1);
            long began = Stopwatch.GetTimestamp();
            long due = -7000L;
            for (; ; )
            {
                if (!Set(SafeWaitHandle, ref due, 0, IntPtr.Zero, IntPtr.Zero, false))
                    return stop.WaitOne(1);
                if (WaitHandle.WaitAny(pair, 51) == 0)
                    return true;
                long remaining = Millisecond - (Stopwatch.GetTimestamp() - began);
                if (remaining <= 0)
                    return false;
                due = -Math.Max(1L, remaining * 10000000L / Stopwatch.Frequency);
            }
        }

        internal bool Delay(int ms)
        {
            long due = -10000L * ms;
            if (available && Set(SafeWaitHandle, ref due, 0, IntPtr.Zero, IntPtr.Zero, false))
                return WaitHandle.WaitAny(pair, ms + 50) == 0;
            return stop.WaitOne(ms);
        }
    }
}

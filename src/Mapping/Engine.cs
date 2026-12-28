using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;

namespace PadMapping
{
    internal sealed class Profile
    {
        internal int Mode,
            Slot; // 0 = keyboard to pad, 1 = pad to keyboard. Slot zero auto-selects.
        internal int[][] Keys = { new int[24], new int[24] };
        internal int[] Current
        {
            get { return Keys[Mode]; }
        }
        internal int Count
        {
            get { return Current.Count(k => k != 0); }
        }

        internal static bool Valid(int k)
        {
            return (k >= 0 && k < 255 && k != 3 && k != 7 && k != 91 && k != 92) || k == 256 || k == 257;
        }

        internal static Profile Load(string path)
        {
            if (!File.Exists(path))
                return new Profile();
            if (new FileInfo(path).Length > 2048)
                throw new InvalidDataException();
            string[] lines = File.ReadAllLines(path);
            if (lines.Length != 4 || lines[0] != "MMSJDY-PAD-1")
                throw new InvalidDataException();
            int[] modes = lines[1].Split(',').Select(int.Parse).ToArray();
            if (modes.Length != 2 || modes[0] < 0 || modes[0] > 1 || modes[1] < 0 || modes[1] > 4)
                throw new InvalidDataException();
            Profile p = new Profile { Mode = modes[0], Slot = modes[1] };
            for (int i = 0; i < 2; i++)
            {
                var data = lines[2 + i].Split(',').Select(int.Parse).ToArray();
                if (data.Length != 24 || data.Any(k => !Valid(k)))
                    throw new InvalidDataException();
                p.Keys[i] = data;
            }
            return p;
        }

        internal void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllLines(
                    tmp,
                    new[]
                    {
                        "MMSJDY-PAD-1",
                        Mode + "," + Slot,
                        string.Join(",", Keys[0]),
                        string.Join(",", Keys[1]),
                    }
                );
                if (File.Exists(path))
                    File.Replace(tmp, path, null);
                else
                    File.Move(tmp, path);
            }
            finally
            {
                if (File.Exists(tmp))
                    File.Delete(tmp);
            }
        }
    }

    internal static class Game
    {
        [DllImport("user32.dll")]
        static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);

        [DllImport("user32.dll")]
        static extern short GetAsyncKeyState(int k);

        [DllImport("user32.dll")]
        static extern int GetSystemMetrics(int n);

        internal static bool Matches(string n)
        {
            return string.Equals(n, "Backrooms-Win64-Shipping", StringComparison.OrdinalIgnoreCase)
                || string.Equals(n, "Backrooms", StringComparison.OrdinalIgnoreCase)
                || string.Equals(n, "EscapeTheBackrooms-Win64-Shipping", StringComparison.OrdinalIgnoreCase)
                || string.Equals(n, "EscapeTheBackrooms", StringComparison.OrdinalIgnoreCase);
        }

        [ThreadStatic]
        static int last;

        [ThreadStatic]
        static bool game;

        [ThreadStatic]
        static int tick;

        internal static bool Foreground()
        {
            int pid;
            GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            if (pid <= 0)
                return false;
            int now = Environment.TickCount;
            if (pid != last || unchecked((uint)(now - tick)) > 500)
            {
                last = pid;
                tick = now;
                game = false;
                try
                {
                    using (var p = Process.GetProcessById(pid))
                        game = Matches(p.ProcessName);
                }
                catch { }
            }
            return game;
        }

        internal static int ReadKeys(int[] keys, Func<int, bool> down)
        {
            int mask = 0;
            for (int i = 0; i < 24; i++)
                if (keys[i] != 0 && down(keys[i]))
                    mask |= 1 << i;
            return mask;
        }

        internal static bool Down(int k)
        {
            if ((k == 1 || k == 2) && GetSystemMetrics(23) != 0)
                k = 3 - k;
            return k < 255 && GetAsyncKeyState(k) < 0;
        }
    }

    // Only register raw mouse input when a wheel binding is used. Do not intercept application input.
    internal sealed class Wheel : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Device
        {
            public ushort Page,
                Usage;
            public uint Flags;
            public IntPtr Target;
        }

        [DllImport("user32.dll")]
        static extern bool RegisterRawInputDevices(Device[] devices, uint count, uint size);

        HwndSource src;
        readonly long[] timestamps = { -1, -1 };

        static bool Register(IntPtr target)
        {
            return RegisterRawInputDevices(
                new[]
                {
                    new Device
                    {
                        Page = 1,
                        Usage = 2,
                        Flags = target == IntPtr.Zero ? 1U : 256U,
                        Target = target,
                    },
                },
                1,
                (uint)Marshal.SizeOf(typeof(Device))
            );
        }

        internal Wheel(Window owner)
        {
            src = HwndSource.FromHwnd(new WindowInteropHelper(owner).Handle);
            if (src == null || !Register(src.Handle))
                throw new Exception("无法启用滚轮输入，移除滚轮绑定后可重试。");
            src.AddHook(Hook);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct RawMouse
        {
            public uint Type,
                Size;
            public IntPtr Device,
                WParam;
            public ushort Flags,
                Pad,
                Buttons;
            public short Delta;
            public uint Raw;
            public int X,
                Y;
            public uint Extra;
        }

        [DllImport("user32.dll", EntryPoint = "GetRawInputData")]
        static extern uint ReadMouse(IntPtr raw, uint what, out RawMouse data, ref uint size, uint header);

        IntPtr Hook(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0xff)
            {
                uint size = 48;
                RawMouse m;
                if (
                    ReadMouse(l, 0x10000003, out m, ref size, 24) == 48
                    && m.Type == 0
                    && (m.Buttons & 0x400) != 0
                    && m.Delta != 0
                    && Game.Foreground()
                )
                    Interlocked.Exchange(ref timestamps[m.Delta > 0 ? 0 : 1], Stopwatch.GetTimestamp());
            }
            return IntPtr.Zero;
        }

        internal bool Down(int key)
        {
            long t = Interlocked.Read(ref timestamps[key - 256]);
            return t >= 0 && Stopwatch.GetTimestamp() - t < Stopwatch.Frequency * 65 / 1000;
        }

        public void Dispose()
        {
            Register(IntPtr.Zero);
            if (src != null && !src.IsDisposed)
                src.RemoveHook(Hook);
            src = null;
        }
    }

    internal sealed class Controller
    {
        internal int Selected = -1;
        int nextCheck;
        bool waiting;

        internal int Poll(int slot)
        {
            if (waiting && unchecked(Environment.TickCount - nextCheck) < 0)
                return -1;
            waiting = false;
            if (Selected >= 0 && (slot == 0 || Selected == slot - 1))
            {
                int v = PhysicalPad.Read(Selected);
                if (v >= 0)
                    return v;
            }
            Selected = -1;
            for (int j = 0; j < 4; j++)
                if (slot == 0 || j == slot - 1)
                {
                    int v = PhysicalPad.Read(j);
                    if (v >= 0)
                    {
                        Selected = j;
                        return v;
                    }
                }
            waiting = true;
            nextCheck = unchecked(Environment.TickCount + 500);
            return -1;
        }
    }

    internal sealed class Engine : IDisposable
    {
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        readonly Controller controller = new Controller();
        readonly int[] keys;
        readonly int slot;
        readonly Func<int, bool> check;
        IOutput virtualPad;
        PhysicalPad physical;
        Wheel wheel;
        Thread worker;
        internal volatile string Status = "等待切入游戏",
            Failure;
        internal volatile int ActiveSlot = -1;

        internal Engine(Window owner, Profile p)
        {
            keys = (int[])p.Current.Clone();
            slot = p.Slot;
            check = Down;
            try
            {
                if (p.Mode == 0)
                {
                    if (keys.Any(k => k >= 256))
                        wheel = new Wheel(owner);
                    virtualPad = PadFactory.Open();
                }
                else
                    physical = new PhysicalPad(keys);
                worker = new Thread(Run) { IsBackground = true, Name = "MMSJDY Pad" };
                worker.Start();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        bool Down(int k)
        {
            return k >= 256 ? wheel.Down(k) : Game.Down(k);
        }

        void Run()
        {
            try
            {
                int interval;
                do
                {
                    bool active = Game.Foreground();
                    interval = 35;
                    if (virtualPad != null)
                    {
                        int m = active ? Game.ReadKeys(keys, check) : 0;
                        virtualPad.Apply(m);
                        Status = active ? "映射中" : "等待切入游戏";
                        if (active)
                            interval = 5;
                    }
                    else
                    {
                        int m = controller.Poll(slot);
                        ActiveSlot = controller.Selected;
                        physical.Apply(active && m > 0 && Game.Foreground() ? m : 0);
                        Status =
                            m < 0 ? "等待连接手柄"
                            : active ? "映射中"
                            : "等待切入游戏";
                        if (active && m >= 0)
                            interval = 5;
                    }
                } while (!stop.WaitOne(interval));
            }
            catch (Exception e)
            {
                Failure = physical == null ? "虚拟手柄已断开，请重新启用。" : e.Message;
            }
            finally
            {
                if (physical != null)
                    physical.Dispose();
                if (virtualPad != null)
                    virtualPad.Dispose();
            }
        }

        public void Dispose()
        {
            stop.Set();
            if (worker != null && worker.IsAlive)
                worker.Join();
            if (physical != null)
                physical.Dispose();
            if (virtualPad != null)
                virtualPad.Dispose();
            if (wheel != null)
                wheel.Dispose();
            stop.Dispose();
        }
    }
}

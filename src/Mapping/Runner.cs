using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace PadMapping
{
    // All input and output lives on a single worker. No message hook or key history.
    internal sealed class Runner : IDisposable
    {
        internal interface IDesktop
        {
            int Self { get; }
            IntPtr Foreground(out int pid);
            string Name(int pid);
            bool Down(int key);
            void Send(int key, bool down);
            long Now { get; }
        }

        internal interface IESequence
        {
            int ESerial { get; }
        }

        sealed class Desktop : IDesktop, IESequence
        {
            [DllImport("user32.dll")]
            static extern IntPtr GetForegroundWindow();

            [DllImport("user32.dll")]
            static extern uint GetWindowThreadProcessId(IntPtr hwnd, out int pid);

            readonly Stopwatch clock = Stopwatch.StartNew();
            public long Now
            {
                get { return clock.ElapsedMilliseconds; }
            }
            public int Self
            {
                get
                {
                    using (var p = Process.GetCurrentProcess())
                        return p.Id;
                }
            }

            public IntPtr Foreground(out int pid)
            {
                IntPtr h = GetForegroundWindow();
                pid = 0;
                return h != IntPtr.Zero && GetWindowThreadProcessId(h, out pid) != 0 ? h : IntPtr.Zero;
            }

            public string Name(int pid)
            {
                try
                {
                    using (var p = Process.GetProcessById(pid))
                        return p.ProcessName;
                }
                catch
                {
                    return null;
                }
            }

            readonly EHold e;

            internal Desktop(EHold sensor)
            {
                e = sensor;
            }

            public int ESerial
            {
                get { return e == null ? 0 : e.Serial; }
            }

            public bool Down(int key)
            {
                if (key == 258)
                    return e != null && e.Pressed && Game.Down(1);
                if (key == 69 && e != null)
                    return e.Pressed;
                return Game.Down(key);
            }

            public void Send(int key, bool down)
            {
                PhysicalPad.Send(key, down);
            }
        }

        const int Panic = 123;
        const string Emergency = "F12 已紧急停止全部宏。";
        internal volatile string Status = "等待切换到目标窗口",
            Failure;
        internal volatile bool Playing;
        readonly IDesktop io;
        readonly Preset[] choices;
        readonly int[] keys;
        readonly int self;
        readonly bool[] previous = new bool[259],
            down = new bool[259],
            edge = new bool[259];
        readonly List<int> held = new List<int>(16);
        readonly ManualResetEvent stop = new ManualResetEvent(false);
        readonly Thread thread;
        int disposed;
        IntPtr window;
        int process;
        string name;
        bool armed;
        long recheck,
            due;
        Preset active,
            pending;
        long pendingSince;
        readonly IESequence physical;
        int eSerial;
        int index,
            round,
            clickBase = -1;

        internal Runner(Preset[] enabled, EHold sensor)
            : this(enabled, new Desktop(sensor), true) { }

        internal Runner(Preset[] enabled, IDesktop desktop, bool background)
        {
            choices = enabled;
            io = desktop;
            physical = desktop as IESequence;
            self = io.Self;
            var selected = new List<int>();
            foreach (var item in choices)
                if (!selected.Contains(item.Trigger))
                    selected.Add(item.Trigger);
            keys = selected.ToArray();
            if (background)
            {
                thread = new Thread(Run) { Name = "MMSJDY Macro", IsBackground = true };
                try
                {
                    thread.Start();
                }
                catch
                {
                    stop.Dispose();
                    throw;
                }
            }
        }

        static bool Matches(string target, string current)
        {
            if (string.IsNullOrEmpty(current))
                return false;
            if (target == "#all")
                return true;
            if (target == "#etb")
                return Game.Matches(current);
            if (target == "#l4d2")
                target = "left4dead2";
            return string.Equals(current, target, StringComparison.OrdinalIgnoreCase);
        }

        static int Mod(int key)
        {
            if (key == 17 || key == 162 || key == 163)
                return 1;
            if (key == 16 || key == 160 || key == 161)
                return 2;
            if (key == 18 || key == 164 || key == 165)
                return 4;
            return 0;
        }

        static int VirtualMod(int bit)
        {
            return bit == 1 ? 17
                : bit == 2 ? 16
                : 18;
        }

        int Mods()
        {
            int bits = (io.Down(17) ? 1 : 0) | (io.Down(16) ? 2 : 0) | (io.Down(18) ? 4 : 0);
            // A combo emitted by this runner must not alter the toggle shortcut.
            foreach (int k in held)
                bits &= ~Mod(k);
            return bits;
        }

        void EmergencyCheck()
        {
            if (io.Down(Panic))
                throw new InvalidOperationException(Emergency);
        }

        bool TriggerHeld(Preset p)
        {
            if (!io.Down(p.Trigger))
                return false;
            if (p.LongE && (io.Down(91) || io.Down(92) || (physical != null && physical.ESerial != eSerial)))
                return false;
            int mods = Mods();
            if (p.HoldMs > 0)
                return p.Trigger == 258 ? (mods & ~2) == 0 : mods == p.Mods;
            return (mods & p.Mods) == p.Mods;
        }

        bool StillHeld()
        {
            return active.Mode != 1 || TriggerHeld(active);
        }

        bool Ready()
        {
            if (disposed != 0)
                return false;
            EmergencyCheck();
            int pid;
            return StillHeld() && io.Foreground(out pid) == window && pid == process;
        }

        bool Press(int key)
        {
            if (held.Contains(key))
                return true;
            int bit = Mod(key);
            if (bit != 0 && io.Down(VirtualMod(bit)))
                return true;
            if (!Ready())
                return false;
            io.Send(key, true);
            if (key < 255)
            {
                held.Add(key);
                previous[key] = true;
            }
            return true;
        }

        void Release(int i)
        {
            io.Send(held[i], false);
            held.RemoveAt(i);
        }

        void ReleaseFrom(int first)
        {
            Exception error = null;
            for (int i = held.Count - 1; i >= first; i--)
            {
                try
                {
                    Release(i);
                }
                catch (Exception ex)
                {
                    error = ex;
                }
            }
            if (error != null)
                throw error;
        }

        void End()
        {
            pending = null;
            active = null;
            Playing = false;
            clickBase = -1;
            ReleaseFrom(0);
            Status = armed ? "等待触发" : "等待切换到目标窗口";
        }

        void Fail(Exception error)
        {
            armed = false;
            try
            {
                End();
            }
            catch
            {
                try
                {
                    ReleaseFrom(0);
                }
                catch { }
            }
            Status = "已停止";
            Failure = string.IsNullOrEmpty(error.Message) ? "宏已停止，请重新启用。" : error.Message;
        }

        // Called at startup and when focus changes. A held shortcut never counts
        // as a new press on entry, even if the window has the same process name.
        bool Focus()
        {
            int pid;
            IntPtr h = io.Foreground(out pid);
            bool changed = h != window || pid != process;
            if (changed)
            {
                armed = false;
                End();
                window = h;
                process = pid;
                name = null;
                recheck = 0;
            }
            if (h == IntPtr.Zero || pid <= 0 || pid == self)
                return false;
            if (changed || (name == null && io.Now >= recheck))
            {
                name = io.Name(pid);
                recheck = io.Now + 500;
                bool allowed = false;
                foreach (Preset p in choices)
                    if (Matches(p.Target, name))
                    {
                        allowed = true;
                        break;
                    }
                if (allowed)
                {
                    if (physical != null)
                        eSerial = physical.ESerial;
                    foreach (int k in keys)
                        previous[k] = io.Down(k);
                    armed = true;
                    Status = "等待触发";
                }
                return false;
            }
            return armed;
        }

        void Poll()
        {
            EmergencyCheck();
            if (!Focus())
                return;
            // A complete physical release and re-press may occur inside one poll interval.
            if (physical != null && physical.ESerial != eSerial)
            {
                eSerial = physical.ESerial;
                if ((active != null && active.LongE) || (pending != null && pending.LongE))
                    End();
                previous[69] = false;
            }
            bool pressed = false;
            foreach (int k in keys)
            {
                bool value = io.Down(k);
                edge[k] = value && !previous[k] && !held.Contains(k);
                previous[k] = down[k] = value;
                pressed |= edge[k];
            }
            if (active != null)
            {
                if (
                    (active.Mode == 1 && (!down[active.Trigger] || !StillHeld()))
                    || (active.Mode == 2 && edge[active.Trigger] && Mods() == active.Mods)
                )
                {
                    End();
                    return;
                }
            }
            else
            {
                if (pending != null && !TriggerHeld(pending))
                    End();
                if (pending != null)
                {
                    if (io.Now - pendingSince < pending.HoldMs)
                        return;
                    active = pending;
                    pending = null;
                }
                else
                {
                    if (!pressed)
                        return;
                    int mods = Mods();
                    foreach (Preset p in choices)
                    {
                        if (
                            !edge[p.Trigger]
                            || (p.Trigger == 258 ? (mods & ~2) != 0 : mods != p.Mods)
                            || !Matches(p.Target, name)
                        )
                            continue;
                        active = p;
                        if (p.Target != "#all")
                            break;
                    }
                    if (active == null)
                        return;
                    if (active.HoldMs > 0)
                    {
                        if (!TriggerHeld(active))
                        {
                            End();
                            return;
                        }
                        pending = active;
                        active = null;
                        pendingSince = io.Now;
                        Status = "等待长按 · " + pending.Name;
                        return;
                    }
                }
                index = 0;
                round = 0;
                due = io.Now;
                Status = "播放中 · " + active.Name;
                Playing = true;
                if (
                    (active.Trigger == 258 || active.LongE)
                    && active.Steps[0].Key == 69
                    && active.Steps[0].Kind != 2
                )
                {
                    if (!Ready())
                    {
                        End();
                        return;
                    }
                    io.Send(69, false);
                    due = io.Now + Math.Min(active.Gap, 5);
                    return;
                }
            }

            // Never block in a step or inter-repeat delay. Even a 60 s delay
            // remains cancellable on the very next poll.
            for (int burst = 0; burst < 32 && io.Now >= due; burst++)
            {
                if (clickBase >= 0)
                {
                    ReleaseFrom(clickBase);
                    clickBase = -1;
                }
                if (index == active.Steps.Count)
                {
                    ReleaseFrom(0);
                    if (active.Mode == 0 && ++round >= active.Repeat)
                    {
                        End();
                        return;
                    }
                    index = 0;
                    due = io.Now + active.Gap;
                    return;
                }
                Step s = active.Steps[index++];
                if (s.Kind == 3)
                {
                    due = io.Now + s.Ms;
                    continue;
                }
                if (s.Kind == 2)
                {
                    int found = held.IndexOf(s.Key);
                    if (found >= 0)
                        Release(found);
                    continue;
                }
                if (s.Kind == 0)
                {
                    clickBase = held.Count;
                    if (
                        ((s.Mods & 1) != 0 && !Press(162))
                        || ((s.Mods & 2) != 0 && !Press(160))
                        || ((s.Mods & 4) != 0 && !Press(164))
                    )
                    {
                        End();
                        return;
                    }
                }
                if (!Press(s.Key))
                {
                    End();
                    return;
                }
                if (s.Kind == 0)
                    due = io.Now + s.Ms;
            }
        }

        internal void Tick()
        {
            if (disposed != 0 || Failure != null)
                return;
            try
            {
                Poll();
            }
            catch (Exception ex)
            {
                Fail(ex);
            }
        }

        void Run()
        {
            try
            {
                using (var pulse = new PulseTimer(stop))
                {
                    while (disposed == 0 && Failure == null)
                    {
                        Tick();
                        if (Failure != null)
                            break;
                        if (active != null && (active.Trigger == 258 || active.LongE))
                        {
                            int delay = (int)Math.Max(1L, Math.Min(5L, due - io.Now));
                            bool rapid =
                                delay == 1
                                && active.Gap == 1
                                && active.Steps.Count == 1
                                && active.Steps[0].Kind == 0
                                && active.Steps[0].Key == 69
                                && active.Steps[0].Ms == 1
                                && active.Steps[0].Mods == 0
                                && active.Target == "#etb";
                            if (rapid ? pulse.QuickPulse() : pulse.Delay(delay))
                                break;
                        }
                        else if (stop.WaitOne(armed ? 5 : 25))
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                Fail(ex);
            }
            finally
            {
                Shutdown();
            }
        }

        void Shutdown()
        {
            try
            {
                End();
            }
            catch (Exception ex)
            {
                Fail(ex);
            }
            Status = "已停止";
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref disposed, 1) != 0)
                return;
            stop.Set();
            if (thread != null)
                thread.Join();
            else
                Shutdown();
            stop.Dispose();
        }
    }
}

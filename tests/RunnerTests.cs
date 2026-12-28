// csc /nologo /langversion:5 /define:RUNNER_TESTS,RUNNER_STUBS /out:runnertest\RunnerTests.exe Runner.cs RunnerTests.cs
#if RUNNER_TESTS
using System;
using System.Collections.Generic;
using System.Threading;

namespace PadMapping
{
#if RUNNER_STUBS
    internal sealed class Preset
    {
        internal string Name,
            Target;
        internal int Trigger,
            Mods,
            Mode,
            Repeat,
            Gap;
        internal bool Included;
        internal List<Step> Steps;
    }

    internal sealed class Step
    {
        internal int Key,
            Kind,
            Ms,
            Mods;
    }

    internal static class Game
    {
        internal static bool Matches(string n)
        {
            return string.Equals(n, "Backrooms-Win64-Shipping", StringComparison.OrdinalIgnoreCase)
                || string.Equals(n, "EscapeTheBackrooms", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool Down(int key)
        {
            throw new Exception("No real input allowed");
        }
    }

    internal static class PhysicalPad
    {
        internal static void Send(int k, bool down)
        {
            throw new Exception("No real output allowed");
        }
    }
#endif

    internal static class RunnerTests
    {
        sealed class Fake : Runner.IDesktop
        {
            internal int pid = 8,
                hwnd = 20;
            internal string name = "Backrooms-Win64-Shipping";
            internal long time;
            internal readonly HashSet<int> physical = new HashSet<int>(),
                emitted = new HashSet<int>(),
                sampled = new HashSet<int>();
            internal readonly List<string> log = new List<string>();
            internal int fail,
                switchOn;
            internal bool retry;
            public int Self
            {
                get { return 100; }
            }

            public IntPtr Foreground(out int id)
            {
                id = pid;
                return new IntPtr(hwnd);
            }

            public string Name(int id)
            {
                return name;
            }

            public long Now
            {
                get { return time; }
            }

            bool Held(int k)
            {
                return physical.Contains(k) || emitted.Contains(k);
            }

            public bool Down(int key)
            {
                sampled.Add(key);
                if (key == 17)
                    return Held(17) || Held(162) || Held(163);
                if (key == 16)
                    return Held(16) || Held(160) || Held(161);
                if (key == 18)
                    return Held(18) || Held(164) || Held(165);
                return Held(key);
            }

            public void Send(int k, bool on)
            {
                if (on && k == fail)
                    throw new Exception("press failed");
                if (!on && retry)
                {
                    retry = false;
                    throw new Exception("release failed");
                }
                if (k >= 256)
                {
                    if (!on)
                        throw new Exception("wheel up event");
                }
                else if (on ? !emitted.Add(k) : !emitted.Remove(k))
                    throw new Exception("unbalanced input " + k);
                log.Add((on ? "+" : "-") + k);
                if (on && k == switchOn)
                    hwnd++;
            }

            internal void Key(Runner r, int k, bool value)
            {
                if (value)
                    physical.Add(k);
                else
                    physical.Remove(k);
                r.Tick();
            }

            internal void Advance(Runner r, int ms)
            {
                time += ms;
                r.Tick();
            }

            internal void Expect(string expected)
            {
                string actual = string.Join(" ", log);
                if (actual != expected)
                    throw new Exception("Expected " + expected + " got " + actual);
            }
        }

        static Step Click(int k, int ms = 20, int mods = 0)
        {
            return new Step
            {
                Key = k,
                Kind = 0,
                Ms = ms,
                Mods = mods,
            };
        }

        static Step Down(int key)
        {
            return new Step { Key = key, Kind = 1 };
        }

        static Step Up(int key)
        {
            return new Step { Key = key, Kind = 2 };
        }

        static Step Wait(int ms)
        {
            return new Step { Kind = 3, Ms = ms };
        }

        static Preset P(int mode, params Step[] steps)
        {
            return new Preset
            {
                Name = "test",
                Target = "#etb",
                Trigger = 65,
                Mode = mode,
                Repeat = 1,
                Gap = 10,
                Included = true,
                Steps = new List<Step>(steps),
            };
        }

        static Runner Start(Fake f, params Preset[] p)
        {
            var r = new Runner(p, f, false);
            r.Tick();
            return r;
        }

        static int passed;

        static void Check(bool condition, string name)
        {
            if (!condition)
                throw new Exception(name);
            Console.WriteLine("PASS " + name);
            passed++;
        }

        static void Scope()
        {
            var f = new Fake();
            f.physical.Add(65);
            var p = P(0, Click(1));
            using (var r = Start(f, p))
            {
                f.Advance(r, 500);
                f.Expect("");
                f.Key(r, 65, false);
                f.Key(r, 65, true);
                f.Expect("+1");
                f.hwnd++;
                r.Tick();
                f.Expect("+1 -1");
                f.Advance(r, 400);
                f.Expect("+1 -1");
                Check(!r.Playing, "no startup or refocus edge, same process new window aborts");
                f.Key(r, 65, false);
                f.Key(r, 65, true);
                f.pid++;
                r.Tick();
                f.Expect("+1 -1 +1 -1");
                Check(!r.Playing, "same handle with changed PID aborts");
                f.hwnd = 0;
                r.Tick();
                f.Key(r, 65, false);
                f.Key(r, 65, true);
                f.hwnd = 24;
                f.pid = 100;
                r.Tick();
                f.Key(r, 65, false);
                f.Key(r, 65, true);
                f.Expect("+1 -1 +1 -1");
                Check(!r.Playing && r.Failure == null, "null and own window excluded");
            }
            f = new Fake();
            f.name = "left4dead2_tools";
            p = P(0, Click(4, 0));
            p.Target = "#l4d2";
            var custom = P(0, Click(6, 0));
            custom.Target = "Custom";
            custom.Trigger = 5;
            using (var r = Start(f, p, custom))
            {
                f.Key(r, 65, true);
                f.Key(r, 65, false);
                f.Expect("");
                f.name = "LEFT4DEAD2";
                f.hwnd++;
                r.Tick();
                f.Key(r, 5, true);
                f.Key(r, 5, false);
                f.Expect("");
                f.Key(r, 65, true);
                f.Key(r, 65, false);
                f.Expect("+4 -4");
                f.name = "custom";
                f.hwnd++;
                r.Tick();
                f.Key(r, 5, true);
                f.Expect("+4 -4 +6 -6");
                Check(
                    f.sampled.IsSubsetOf(new[] { 5, 65, 16, 17, 18, 123 }),
                    "exact target, case-insensitive custom target, only shortcut keys sampled"
                );
            }
            f = new Fake();
            var all = P(0, Click(66, 0));
            all.Target = "#all";
            using (var r = Start(f, all, P(0, Click(67, 0))))
            {
                f.Key(r, 65, true);
                f.Key(r, 65, false);
                f.Expect("+67 -67");
                f.hwnd++;
                f.name = "Other";
                r.Tick();
                f.Key(r, 65, true);
                f.Key(r, 65, false);
                f.Expect("+67 -67 +66 -66");
                f.pid = f.Self;
                r.Tick();
                f.Key(r, 65, true);
                f.Expect("+67 -67 +66 -66");
                Check(!r.Playing, "specific target wins, all still excludes installer");
            }
        }

        static void Modes()
        {
            var f = new Fake();
            var p = P(0, Click(66));
            p.Repeat = 2;
            p.Gap = 60;
            using (var r = Start(f, p))
            {
                f.Key(r, 65, true);
                f.Key(r, 65, false);
                f.Advance(r, 19);
                f.Expect("+66");
                f.Advance(r, 1);
                f.Advance(r, 59);
                f.Expect("+66 -66");
                f.Advance(r, 1);
                f.Key(r, 65, true);
                f.Advance(r, 20);
                f.Advance(r, 60);
                f.Expect("+66 -66 +66 -66");
                Check(!r.Playing && r.Failure == null, "finite repeat, gap, no held or busy retrigger");
            }
            f = new Fake();
            p = P(1, Click(1, 10000, 3));
            p.Mods = 1;
            using (var r = Start(f, p))
            {
                f.Key(r, 65, true);
                f.Key(r, 162, true);
                f.Expect("");
                f.Key(r, 65, false);
                f.Key(r, 65, true);
                f.Advance(r, 50);
                f.Expect("+160 +1");
                f.Key(r, 162, false);
                f.Expect("+160 +1 -1 -160");
                Check(
                    !r.Playing && r.Failure == null,
                    "hold checks required modifiers, borrows physical Ctrl, releases own Shift"
                );
            }
            f = new Fake();
            p = P(1, Down(2), Wait(10));
            using (var r = Start(f, p))
            {
                f.Key(r, 65, true);
                f.Advance(r, 10);
                f.Expect("+2 -2");
                f.Advance(r, 10);
                f.Key(r, 65, false);
                f.Expect("+2 -2 +2 -2");
                Check(!r.Playing, "hold loop releases between rounds and stops on key up");
            }
            f = new Fake();
            p = P(2, Click(4, 5000, 7));
            using (var r = Start(f, p))
            {
                f.Key(r, 65, true);
                f.Advance(r, 5);
                f.Key(r, 65, false);
                f.Expect("+162 +160 +164 +4");
                f.Key(r, 65, true);
                f.Advance(r, 5000);
                f.Expect("+162 +160 +164 +4 -4 -164 -160 -162");
                Check(!r.Playing && r.Failure == null, "toggle stop despite synthesized modifiers");
            }
            f = new Fake();
            using (
                var r = Start(
                    f,
                    P(0, Down(162), Click(256, 0, 1), Click(257, 0), Click(70, 10, 3), Up(162), Up(71))
                )
            )
            {
                f.Key(r, 65, true);
                f.Advance(r, 10);
                f.Expect("+162 +256 +257 +160 +70 -70 -160 -162");
                Check(!r.Playing && r.Failure == null, "wheel pulses, combo nesting and unowned key-up ignored");
            }
        }

        static void Abort()
        {
            var f = new Fake();
            using (var r = Start(f, P(0, Down(70), Wait(60000), Click(71))))
            {
                f.Key(r, 65, true);
                f.Advance(r, 3);
                f.Key(r, 123, true);
                f.Key(r, 123, false);
                f.Advance(r, 65000);
                f.Key(r, 65, false);
                f.Key(r, 65, true);
                f.Expect("+70 -70");
                Check(
                    r.Failure == "F12 已紧急停止全部宏。" && !r.Playing,
                    "F12 permanently aborts engine during long wait"
                );
            }
            f = new Fake();
            f.switchOn = 162;
            using (var r = Start(f, P(0, Click(4, 50, 3))))
            {
                f.Key(r, 65, true);
                f.Expect("+162 -162");
                Check(!r.Playing && r.Failure == null, "focus changes mid-combination");
            }
            f = new Fake();
            f.fail = 66;
            using (var r = Start(f, P(0, Down(2), Click(66, 50, 1))))
            {
                f.Key(r, 65, true);
                f.Expect("+2 +162 -162 -2");
                Check(!r.Playing && r.Failure == "press failed", "send failure reverse cleanup");
            }
            f = new Fake();
            f.retry = true;
            using (var r = Start(f, P(0, Click(4, 1, 1))))
            {
                f.Key(r, 65, true);
                f.Advance(r, 1);
                f.Expect("+162 +4 -162 -4");
                Check(
                    !r.Playing && r.Failure == "release failed" && f.emitted.Count == 0,
                    "release retry after transient failure"
                );
            }
            f = new Fake();
            var live = Start(f, P(1, Down(1), Wait(60000)));
            f.Key(live, 65, true);
            live.Dispose();
            live.Dispose();
            f.Expect("+1 -1");
            Check(!live.Playing && f.emitted.Count == 0, "idempotent stop releases held mouse");
        }

        sealed class WorkerFake : Runner.IDesktop
        {
            internal readonly ManualResetEvent sent = new ManualResetEvent(false);
            internal bool up;
            int tick;
            public int Self
            {
                get { return 10; }
            }

            public IntPtr Foreground(out int pid)
            {
                pid = 20;
                return new IntPtr(2);
            }

            public string Name(int pid)
            {
                return "EscapeTheBackrooms";
            }

            public bool Down(int k)
            {
                return k == 65 && ++tick >= 2;
            }

            public void Send(int k, bool down)
            {
                if (down)
                    sent.Set();
                else
                    up = true;
            }

            public long Now
            {
                get { return 0; }
            }
        }

        static void ThreadStop()
        {
            var f = new WorkerFake();
            using (f.sent)
            {
                using (var r = new Runner(new[] { P(0, Down(70), Wait(60000)) }, f, true))
                {
                    Check(f.sent.WaitOne(2000) && r.Playing, "background worker started");
                }
                Check(f.up, "worker joined after releasing its key");
            }
        }

        public static int Main()
        {
            try
            {
                Scope();
                Modes();
                Abort();
                ThreadStop();
                Console.WriteLine("Runner tests passed: " + passed);
                return 0;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                return 1;
            }
        }
    }
}
#endif

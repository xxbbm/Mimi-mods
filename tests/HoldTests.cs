// /define:HOLD_TESTS /main:PadMapping.HoldTests with Model, Runner and their dependencies.
#if HOLD_TESTS
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace PadMapping
{
    internal static class HoldTests
    {
        const int E = 69,
            Left = 1,
            Combo = 258,
            Ctrl = 17,
            F12 = 123;
        static int checks;

        static void Check(bool ok, string what)
        {
            if (!ok)
                throw new Exception(what);
            checks++;
        }

        static Preset Make(int trigger = E, int output = E, int delay = 300)
        {
            var p = new Preset
            {
                Name = "Test " + trigger,
                Target = "#etb",
                Included = true,
                Trigger = trigger,
                Mode = 1,
                Repeat = 1,
                HoldMs = delay,
                Gap = trigger == Combo || trigger == E && delay > 0 ? 1 : 10,
            };
            p.Steps.Add(
                new Step
                {
                    Key = output,
                    Kind = 0,
                    Ms = output == E ? 1 : 12,
                }
            );
            return p;
        }

        // The physical E sensor is independent of both injected key edges.
        // Only the fake clock moves. No worker, native desktop or device is started.
        sealed class Sim : Runner.IDesktop, IDisposable
        {
            readonly HashSet<int> keys = new HashSet<int>();
            readonly int output;
            readonly Runner runner;
            int window = 1;
            internal int sends,
                clicks;
            internal bool held;
            public long Now { get; private set; }
            public int Self
            {
                get { return 100; }
            }

            public IntPtr Foreground(out int pid)
            {
                pid = window;
                return (IntPtr)window;
            }

            public string Name(int pid)
            {
                return pid == 1 ? "Backrooms-Win64-Shipping" : "notepad";
            }

            public bool Down(int key)
            {
                if (key == Combo)
                    return keys.Contains(E) && keys.Contains(Left);
                if (key == E)
                    return keys.Contains(E);
                return keys.Contains(key) || key == output && held;
            }

            public void Send(int key, bool down)
            {
                if (key != output || down && held || !down && !held && (key != E || !keys.Contains(E)))
                    throw new Exception("unexpected transition " + key + " at " + Now);
                sends++;
                if (down)
                    clicks++;
                held = down;
            }

            internal Sim(Preset p)
            {
                output = p.Steps[0].Key;
                runner = new Runner(MacroStore.Enabled(new List<Preset> { p }), this, false);
                runner.Tick();
            }

            internal void Key(int key, bool down)
            {
                if (down)
                    keys.Add(key);
                else
                    keys.Remove(key);
                runner.Tick();
            }

            internal void Focus(int id)
            {
                window = id;
                runner.Tick();
            }

            internal void Advance(int ms)
            {
                for (int i = 0; i < ms; i++)
                {
                    Now++;
                    runner.Tick();
                }
            }

            internal void UntilDown()
            {
                for (int i = 0; i < 10 && !held; i++)
                    Advance(1);
                Check(held && runner.Playing && runner.Failure == null, "no active click at " + Now);
            }

            internal void Quiet(string what, bool panic = false)
            {
                int before = sends;
                Check(!held && !runner.Playing, what + " did not stop immediately");
                Advance(600);
                Check(before == sends && !held && !runner.Playing, what + " resumed");
                Check(panic ? runner.Failure != null : runner.Failure == null, what + " failure state");
            }

            public void Dispose()
            {
                runner.Dispose();
            }
        }

        static void Timing()
        {
            using (var s = new Sim(Make()))
            {
                foreach (int duration in new[] { 1, 50, 125, 250, 299, 299 })
                {
                    s.Key(E, true);
                    s.Advance(duration);
                    s.Key(E, false);
                    s.Advance(5);
                    Check(s.sends == 0, "short tap or accumulated taps generated input");
                }
                s.Key(E, true);
                s.Advance(299);
                Check(s.sends == 0, "early output");
                s.Advance(1);
                Check(s.sends != 0, "threshold missed");
                s.UntilDown();
                s.Advance(800);
                Check(s.clicks > 10 && s.Down(E), "physical E interrupted by synthetic E");
                s.UntilDown();
                s.Key(E, false);
                s.Quiet("release during click");
                int before = s.sends;
                s.Key(E, true);
                s.Advance(299);
                Check(s.sends == before, "fresh hold reused old deadline");
                s.Advance(1);
                s.UntilDown();
                s.Advance(1);
                Check(!s.held, "one millisecond click did not release");
                s.Key(E, false);
                s.Quiet("release between clicks");
            }
            using (var s = new Sim(Make()))
            {
                s.Key(E, true);
                s.Advance(300);
                s.Key(E, false);
                s.Quiet("release at threshold");
            }
        }

        static void Cancellation(bool active)
        {
            foreach (int interrupt in new[] { Ctrl, 16, 18, 91, 92, F12, 0, -1 })
            {
                using (var s = new Sim(Make()))
                {
                    s.Key(E, true);
                    s.Advance(active ? 300 : 275);
                    if (active)
                        s.UntilDown();
                    if (interrupt == 0)
                        s.Focus(2);
                    else if (interrupt == -1)
                        s.Dispose();
                    else
                        s.Key(interrupt, true);
                    if (!active)
                        Check(s.sends == 0, "cancelling pending hold sent a key");
                    s.Quiet("interrupt " + interrupt, interrupt == F12);
                    if (interrupt == 0)
                        s.Focus(1);
                    else if (interrupt > 0)
                        s.Key(interrupt, false);
                    s.Quiet("still holding after " + interrupt, interrupt == F12);
                    s.Key(E, false);
                    s.Key(E, true);
                    if (interrupt >= 0 && interrupt != F12)
                    {
                        s.Advance(300);
                        s.UntilDown();
                    }
                    else
                        s.Quiet("disabled after " + interrupt, interrupt == F12);
                }
            }
        }

        static void Chords()
        {
            using (var s = new Sim(Make()))
            {
                s.Key(Ctrl, true);
                s.Key(E, true);
                s.Advance(600);
                s.Key(Ctrl, false);
                s.Advance(600);
                s.Key(E, false);
                Check(s.sends == 0, "Ctrl+E became plain E");
                s.Focus(2);
                s.Key(E, true);
                s.Advance(650);
                s.Focus(1);
                s.Advance(650);
                s.Key(E, false);
                Check(s.sends == 0, "E held on game entry armed the macro");
            }
            foreach (int first in new[] { Left, E })
            {
                using (var s = new Sim(Make(Combo, E, 0)))
                {
                    s.Key(first, true);
                    s.Advance(500);
                    Check(s.sends == 0, "partial E+LMB fired");
                    s.Key(first == E ? Left : E, true);
                    s.UntilDown();
                    s.Advance(40);
                    Check(s.clicks > 1, "legacy E+LMB no longer repeats");
                    s.Key(first, false);
                    s.Quiet("legacy combo release " + first);
                }
            }
        }

        static void General()
        {
            foreach (int trigger in new[] { 70, 5 })
            {
                foreach (int delay in new[] { 0, 50, 425, 5000 })
                {
                    using (var s = new Sim(Make(trigger, 71, delay)))
                    {
                        s.Key(trigger, true);
                        if (delay > 0)
                        {
                            s.Advance(delay - 1);
                            Check(s.sends == 0, "generic trigger fired early");
                            s.Advance(1);
                        }
                        Check(s.held && s.clicks == 1, "generic deadline " + delay);
                        s.Advance(25);
                        Check(s.clicks >= 2, "generic trigger did not loop");
                        s.Key(trigger, false);
                        s.Quiet("generic release");
                    }
                }
            }
        }

        static void Reject(params Preset[] presets)
        {
            try
            {
                MacroStore.Enabled(new List<Preset>(presets));
            }
            catch (InvalidDataException)
            {
                checks++;
                return;
            }
            throw new Exception("unsafe preset accepted");
        }

        static void Storage()
        {
            string path = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "hold-" + Guid.NewGuid().ToString("N") + ".bin"
            );
            try
            {
                // A real version-1 record, independent of the current writer.
                using (var w = new BinaryWriter(File.Open(path, FileMode.CreateNew, FileAccess.Write)))
                {
                    w.Write(Encoding.ASCII.GetBytes("MMSJDY-MACRO-1"));
                    w.Write(
                        new byte[]
                        {
                            1,
                            1,
                            0,
                            88,
                            4,
                            0,
                            35,
                            101,
                            116,
                            98,
                            2,
                            1,
                            0,
                            1,
                            1,
                            0,
                            1,
                            0,
                            1,
                            1,
                            0,
                            69,
                            0,
                            0,
                            1,
                            0,
                            0,
                        }
                    );
                }
                var old = MacroStore.Enabled(MacroStore.Load(path));
                Check(old.Length == 1 && old[0].Trigger == Combo && old[0].HoldMs == 0, "legacy config");
                var list = new List<Preset> { Make(), Make(70, 71, 425), Make(5, 72, 0) };
                MacroStore.Save(path, list);
                var saved = MacroStore.Enabled(MacroStore.Load(path));
                Check(
                    saved.Length == 3
                        && saved[0].HoldMs == 300
                        && saved[0].Trigger == E
                        && saved[0].Steps[0].Key == E
                        && saved[0].Gap == 1
                        && saved[1].HoldMs == 425
                        && saved[2].HoldMs == 0,
                    "hold configuration round trip"
                );
                using (var s = new Sim(saved[0]))
                {
                    s.Key(E, true);
                    s.Advance(299);
                    Check(s.sends == 0, "saved threshold lost");
                    s.Advance(1);
                    s.UntilDown();
                }
            }
            finally
            {
                File.Delete(path);
            }
            Reject(Make(70, 71, 49));
            Reject(Make(70, 71, 5001));
            Reject(Make(E, E, 0));
            Reject(Make(), Make(Combo, E, 0));
        }

        public static int Main()
        {
            try
            {
                Storage();
                Timing();
                Cancellation(false);
                Cancellation(true);
                Chords();
                General();
                Console.WriteLine("HoldTests: passed " + checks + " checks (simulated input only)");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
        }
    }
}
#endif

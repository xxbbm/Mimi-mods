// /main:PadMapping.SerialTests. This fixture never registers a raw input device.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;

namespace PadMapping
{
    internal static class SerialTests
    {
        const int E = 69;
        const uint Synthetic = 0x4D4D454B;
        static readonly IntPtr A = (IntPtr)12,
            B = (IntPtr)13;
        static int checks;

        static void Check(bool ok, string description)
        {
            if (!ok)
                throw new Exception(description);
            checks++;
        }

        static EHold Sensor()
        {
            return (EHold)FormatterServices.GetUninitializedObject(typeof(EHold));
        }

        static void Remove(EHold sensor, IntPtr device)
        {
            // Simulate WM_INPUT_DEVICE_CHANGE/GIDC_REMOVAL only, never WM_INPUT.
            var hook = typeof(EHold).GetMethod("Input", BindingFlags.NonPublic | BindingFlags.Instance);
            hook.Invoke(sensor, new object[] { IntPtr.Zero, 0xfe, (IntPtr)2, device, false });
        }

        static void PhysicalEvents()
        {
            var s = Sensor();
            s.Accept(A, 70, false, 0);
            s.Accept(IntPtr.Zero, E, false, 0);
            s.Accept(A, E, false, Synthetic);
            Check(!s.Pressed && s.Serial == 0, "wrong key, virtual device or tagged press counted");
            s.Accept(A, E, false, 0);
            Check(s.Pressed && s.Serial == 1, "missing physical press");
            for (int i = 0; i < 80; i++)
                s.Accept(A, E, false, 0);
            Check(s.Pressed && s.Serial == 1, "auto-repeat changed serial");
            s.Accept(A, E, true, Synthetic);
            s.Accept(IntPtr.Zero, E, true, 0);
            s.Accept(B, E, true, 0);
            s.Accept(A, 70, true, 0);
            Remove(s, B);
            Check(s.Pressed && s.Serial == 1, "unrelated release or removal cleared physical press");
            s.Accept(A, E, true, 0);
            Check(!s.Pressed && s.Serial == 1, "physical release");
            s.Accept(A, E, false, 0);
            Check(s.Pressed && s.Serial == 2, "second physical press");
            s.Accept(B, E, false, 0);
            s.Accept(A, E, true, 0);
            Check(s.Pressed && s.Serial == 3, "second keyboard not tracked independently");
            Remove(s, B);
            Check(!s.Pressed && s.Serial == 3, "keyboard removal left E held");
        }

        sealed class Sim : Runner.IDesktop, Runner.IESequence
        {
            internal readonly EHold sensor = Sensor();
            internal int sends,
                downs;
            internal bool output;
            public int ESerial
            {
                get { return sensor.Serial; }
            }
            public long Now { get; set; }
            public int Self
            {
                get { return 32; }
            }

            public IntPtr Foreground(out int pid)
            {
                pid = 35;
                return (IntPtr)10;
            }

            public string Name(int pid)
            {
                return "Backrooms-Win64-Shipping";
            }

            public bool Down(int key)
            {
                return key == E && sensor.Pressed;
            }

            public void Send(int key, bool down)
            {
                if (key != E || down && output)
                    throw new Exception("invalid simulated input");
                output = down;
                sends++;
                if (down)
                    downs++;
                sensor.Accept(A, key, !down, Synthetic);
            }

            internal void Tick(Runner runner, int ms)
            {
                Now += ms;
                runner.Tick();
                if (runner.Failure != null)
                    throw new Exception(runner.Failure);
            }

            internal void Hold(Runner runner, int duration)
            {
                for (int i = 0; i < duration; i += 5)
                {
                    sensor.Accept(A, E, false, 0); // OS repeats must not reset the wait
                    Tick(runner, Math.Min(5, duration - i));
                }
            }
        }

        static void BetweenPolls(bool active)
        {
            var d = new Sim();
            var p = new Preset
            {
                Name = "Physical E",
                Target = "#etb",
                Trigger = E,
                Included = true,
                Mode = 1,
                Repeat = 1,
                Gap = 1,
                HoldMs = 300,
            };
            p.Steps.Add(
                new Step
                {
                    Key = E,
                    Kind = 0,
                    Ms = 1,
                }
            );
            using (var r = new Runner(MacroStore.Enabled(new List<Preset> { p }), d, false))
            {
                d.Tick(r, 0);
                d.sensor.Accept(A, E, false, 0);
                d.Tick(r, 5);
                d.Hold(r, 295);
                Check(d.sends == 0 && d.ESerial == 1, "output before first deadline");
                if (active)
                {
                    d.Tick(r, 5);
                    d.Tick(r, 1);
                    Check(d.output && d.downs == 1 && r.Playing, "no click after auto-repeat");
                }
                // The next poll sees E down just as it did before the release.
                int before = d.sends;
                d.Now += 1;
                d.sensor.Accept(A, E, true, 0);
                d.Now += 2;
                d.sensor.Accept(A, E, false, 0);
                d.Tick(r, 2);
                Check(d.ESerial == 2 && d.sensor.Pressed, "release/re-press lost");
                Check(
                    !r.Playing && !d.output && d.sends == before + (active ? 1 : 0),
                    "previous hold survived a release between polls"
                );
                before = d.sends;
                d.Hold(r, 299);
                Check(d.sends == before, "re-press did not restart full wait");
                d.Tick(r, 1);
                d.Tick(r, 1);
                Check(d.output && r.Playing && d.ESerial == 2, "second hold did not start");
                Remove(d.sensor, A);
                d.Tick(r, 1);
                Check(!r.Playing && !d.output && !d.sensor.Pressed, "unplug did not stop playback");
                before = d.sends;
                d.Tick(r, 500);
                Check(d.sends == before, "playback returned after unplug");
            }
        }

        public static int Main()
        {
            try
            {
                PhysicalEvents();
                BetweenPolls(false);
                BetweenPolls(true);
                Console.WriteLine("SerialTests: passed " + checks + " checks (simulated input only)");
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

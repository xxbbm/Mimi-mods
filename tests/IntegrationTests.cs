using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PadMapping
{
    class IntegrationTests
    {
        class Sandbox : Runner.IDesktop
        {
            public int Self
            {
                get { return 102; }
            }

            public IntPtr Foreground(out int pid)
            {
                pid = 200;
                return (IntPtr)1;
            }

            public string Name(int pid)
            {
                return "Backrooms-Win64-Shipping";
            }

            public long Now { get; set; }
            public bool trigger;
            public List<string> sent = new List<string>();
            public HashSet<int> held = new HashSet<int>();

            public bool Down(int k)
            {
                return k == 119 ? trigger : held.Contains(k);
            }

            public void Send(int k, bool d)
            {
                sent.Add((d ? "+" : "-") + k + "@" + Now);
                if (k >= 256)
                    return;
                if (d)
                {
                    if (!held.Add(k))
                        throw new Exception("duplicate down");
                }
                else if (!held.Remove(k))
                    throw new Exception("spurious up");
            }
        }

        static int n;

        static void Verify(bool ok, string label)
        {
            if (!ok)
                throw new Exception("Failed " + label);
            n++;
        }

        static Preset PresetFor(List<Step> s)
        {
            return new Preset
            {
                Name = "录制测试",
                Target = "#etb",
                Trigger = 119,
                Included = true,
                Repeat = 1,
                Mode = 0,
                Gap = 50,
                Steps = s,
            };
        }

        static void Run(Sandbox io, Preset p)
        {
            var selected = MacroStore.Enabled(new List<Preset> { p });
            using (var r = new Runner(selected, io, false))
            {
                r.Tick();
                io.trigger = true;
                r.Tick();
                io.trigger = false;
                for (long i = 1; i < 2500 && r.Playing; i++)
                {
                    io.Now = i;
                    r.Tick();
                }
                Verify(!r.Playing && r.Failure == null && io.held.Count == 0, "simulation released all");
            }
        }

        public static int Main()
        {
            try
            {
                var c = new Recorder();
                c.Add(162, true, 400);
                c.Add(70, true, 450);
                c.Add(70, false, 520);
                c.Add(162, false, 590);
                c.Add(5, true, 640);
                c.Add(5, false, 680);
                c.Add(256, true, 725);
                var recorded = c.Finish(800);
                var io = new Sandbox();
                Run(io, PresetFor(recorded));
                Console.WriteLine("round trip events " + String.Join(" ", io.sent));
                Verify(
                    String.Join(" ", io.sent) == "+162@0 +70@50 -70@120 -162@190 +5@240 -5@280 +256@325",
                    "capture -> replay timeline"
                );
                var random = new Random(42);
                var keys = new[] { 160, 161, 162, 163, 65, 69, 32, 81, 1, 2, 4, 5, 6, 256, 257 };
                for (int round = 0; round < 500; round++)
                {
                    var recorder = new Recorder();
                    int t = 0;
                    for (int i = 0; i < 500 && !recorder.Full; i++)
                    {
                        t += random.Next(0, 65);
                        int key = keys[random.Next(keys.Length)];
                        recorder.Add(key, key > 255 || random.Next(2) == 1, t);
                    }
                    var steps = recorder.Finish(t + 38);
                    Verify(steps.Count <= 256, "step limit");
                    if (steps.Count > 0)
                        MacroStore.Enabled(new List<Preset> { PresetFor(steps) });
                }
                Console.WriteLine("CAPTURE PLAYBACK PASSED " + n);
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
                return 1;
            }
        }
    }
}

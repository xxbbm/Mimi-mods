// Compile with /define:MODEL_TESTS,MODEL_STANDALONE and Engine.cs, PhysicalPad.cs.
#if MODEL_TESTS
using System;
using System.IO;
using System.Collections.Generic;
using System.Text;

namespace PadMapping
{
#if MODEL_STANDALONE
    internal interface IOutput : IDisposable
    {
        void Apply(int mask);
    }

    internal static class PadFactory
    {
        internal static IOutput Open()
        {
            throw new Exception("Tests do not open devices");
        }
    }
#endif

    internal static class ModelTests
    {
        static string file;
        static int checks;

        static void Ok(bool ok, string name)
        {
            if (!ok)
                throw new Exception(name);
            checks++;
        }

        static void Bad(Action fn, string name)
        {
            try
            {
                fn();
            }
            catch (InvalidDataException e)
            {
                Ok(e.Message.IndexOfAny("宏步配置键触发".ToCharArray()) >= 0, name + " message");
                return;
            }
            throw new Exception(name + " accepted");
        }

        static Step Tap(int k)
        {
            return new Step { Key = k, Ms = k > 255 ? 0 : 1 };
        }

        static Preset P(string scope = "#etb", int trigger = 119, int key = 1)
        {
            return new Preset
            {
                Name = "测试 宏",
                Target = scope,
                Included = true,
                Trigger = trigger,
                Repeat = 1,
                Gap = 10,
                Steps = new List<Step> { Tap(key) },
            };
        }

        static Preset[] Run(params Preset[] p)
        {
            return MacroStore.Enabled(new List<Preset>(p));
        }

        static void CheckField(Action<Preset> change)
        {
            Preset p = P();
            change(p);
            Bad(
                delegate
                {
                    MacroStore.Save(file, new List<Preset> { p });
                },
                "field"
            );
        }

        static void Scopes()
        {
            foreach (
                string scope in new[]
                {
                    "#etb",
                    "Backrooms",
                    "backrooms-win64-shipping",
                    "EscapeTheBackrooms-Win64-Shipping",
                    "EscapeTheBackrooms",
                    "#all",
                }
            )
            {
                Bad(
                    delegate
                    {
                        Run(P(), P(scope));
                    },
                    "duplicate " + scope
                );
                Bad(
                    delegate
                    {
                        Run(P(scope), P());
                    },
                    "reverse duplicate"
                );
                Bad(
                    delegate
                    {
                        Run(P(), P(scope, 120, 119));
                    },
                    "shadow trigger"
                );
            }
            Bad(
                delegate
                {
                    Run(P("#l4d2"), P("Left4Dead2"));
                },
                "l4 alias"
            );
            Bad(
                delegate
                {
                    Run(P("#l4d2"), P("#l4d2"));
                },
                "l4 duplicate"
            );
            Bad(
                delegate
                {
                    Run(P("Demo.Game"), P("demo.game"));
                },
                "custom case"
            );
            Bad(
                delegate
                {
                    Run(P("#all"), P("SomeGame"));
                },
                "global"
            );
            Ok(Run(P(), P("#l4d2")).Length == 2, "separate scopes reuse shortcut");
            Ok(Run(P("#etb", 119, 120), P("#l4d2", 120, 119)).Length == 2, "cross-scope output is safe");
            Bad(
                delegate
                {
                    Run(P("#etb", 119, 119));
                },
                "self output"
            );
            Preset modified = P();
            modified.Mods = 1;
            Ok(Run(P(), modified).Length == 2, "different modifiers");
        }

        static void Actions()
        {
            foreach (
                int k in new[] { 1, 2, 4, 5, 6, 8, 13, 16, 17, 18, 65, 90, 111, 120, 160, 165, 192, 226, 256, 257 }
            )
            {
                Ok(MacroStore.ValidKey(k), "key " + k);
                Ok(Run(P("#etb", 119, k)).Length == 1, "output " + k);
            }
            foreach (int k in new[] { -1, 0, 3, 7, 10, 11, 91, 92, 123, 255, 258, 65537 })
                Ok(!MacroStore.ValidKey(k), "invalid key");
            foreach (int k in new[] { 16, 17, 18, 160, 161, 162, 163, 164, 165, 256, 257, 91, 123 })
                CheckField(p => p.Trigger = k);
            for (int i = 160; i <= 165; i++)
                Ok(MacroStore.Family(i) == 16 + (i - 160) / 2, "modifier family");
            CheckField(p => p.Mode = 3);
            CheckField(p => p.Mods = 8);
            CheckField(p => p.Repeat = 0);
            CheckField(p => p.Repeat = 1000);
            CheckField(p => p.Gap = 9);
            CheckField(p => p.Gap = 60001);
            CheckField(p => p.Name = new string('a', 25));
            CheckField(p => p.Target = "path/game");
            CheckField(p => p.Target = "abc.EXE");
            CheckField(p => p.Target = "#other");
            CheckField(p => p.Target = "");
            CheckField(p => p.Steps[0].Mods = -1);
            CheckField(p => p.Steps[0].Kind = 4);
            CheckField(p => p.Steps[0].Ms = 0);
            CheckField(p => p.Steps[0].Ms = 60001);
            CheckField(p => p.Steps[0].Key = 256);
            CheckField(p => p.Steps[0].Kind = 3);
            CheckField(p => p.Steps[0] = new Step { Kind = 1, Key = 257 });
            CheckField(p => p.Steps[0].Kind = 2);
            CheckField(p =>
            {
                while (p.Steps.Count <= 256)
                    p.Steps.Add(Tap(66));
            });
            Preset a = P();
            a.Included = false;
            Bad(
                delegate
                {
                    Run(a);
                },
                "none included"
            );
            a.Trigger = 0;
            a.Steps.Clear();
            Ok(Run(a, P()).Length == 1, "ignored draft");
            a.Included = true;
            Bad(
                delegate
                {
                    Run(a);
                },
                "no trigger"
            );
            a.Trigger = 119;
            Bad(
                delegate
                {
                    Run(a);
                },
                "empty steps"
            );
            a.Steps.Add(new Step { Kind = 3, Ms = 60000 });
            Bad(
                delegate
                {
                    Run(a);
                },
                "wait only"
            );
            a.Steps.Add(new Step { Kind = 1, Key = 162 });
            Bad(
                delegate
                {
                    Run(a);
                },
                "dangling"
            );
            a.Steps.Add(new Step { Kind = 2, Key = 163 });
            Bad(
                delegate
                {
                    Run(a);
                },
                "wrong side"
            );
            a.Steps[2].Key = 162;
            Ok(Run(a).Length == 1, "balanced");
            a.Steps[2].Kind = 1;
            Bad(
                delegate
                {
                    Run(a);
                },
                "double down"
            );
            a.Steps.RemoveAt(2);
            a.Steps[1].Kind = 2;
            Bad(
                delegate
                {
                    Run(a);
                },
                "orphan up"
            );
            var original = P();
            var snapshot = Run(original)[0];
            original.Name = "edited";
            original.Steps[0].Ms = 999;
            Ok(snapshot.Name != "edited" && snapshot.Steps[0].Ms == 1, "independent snapshot");
        }

        static void Storage()
        {
            Ok(MacroStore.Load(file) == null, "missing");
            var drafts = new List<Preset> { P("#etb", 0), P("#l4d2", 120) };
            drafts[0].Steps.Clear();
            drafts[1].Steps[0] = new Step { Key = 162, Kind = 1 };
            MacroStore.Save(file, drafts);
            var read = MacroStore.Load(file);
            Ok(
                read[0].Trigger == 0 && read[0].Steps.Count == 0 && read[1].Steps[0].Key == 162,
                "draft round trip"
            );
            var all = new List<Preset>();
            for (int i = 0; i < 24; i++)
            {
                var p = P(new string('测', 255), 65 + i, 257);
                p.Name = new string('中', 24);
                p.Repeat = 999;
                p.Gap = 60000;
                p.Mode = i % 3;
                p.Mods = 7;
                p.Steps[0].Mods = 7;
                while (p.Steps.Count < 256)
                    p.Steps.Add(new Step { Kind = 3, Ms = 60000 });
                all.Add(p);
            }
            MacroStore.Save(file, all);
            var loaded = MacroStore.Enabled(MacroStore.Load(file));
            Ok(
                loaded.Length == 24
                    && loaded[23].Steps.Count == 256
                    && loaded[23].Steps[255].Ms == 60000
                    && loaded[23].Gap == 60000
                    && loaded[23].Repeat == 999
                    && loaded[23].Mode == 2
                    && loaded[23].Steps[0].Key == 257
                    && loaded[23].Steps[0].Mods == 7,
                "maximum round trip"
            );
            all.Add(P());
            Bad(
                delegate
                {
                    MacroStore.Save(file, all);
                },
                "too many"
            );
            Ok(MacroStore.Load(file).Count == 24, "old file intact");
            using (var locked = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                bool failed = false;
                try
                {
                    MacroStore.Save(file, drafts);
                }
                catch (IOException)
                {
                    failed = true;
                }
                Ok(failed, "locked target");
            }
            Ok(
                MacroStore.Load(file).Count == 24 && Directory.GetFiles(Path.GetDirectoryName(file)).Length == 1,
                "no temp remnants"
            );
            MacroStore.Save(file, drafts);
            byte[] good = File.ReadAllBytes(file);
            for (int i = 0; i < good.Length; i++)
            {
                byte[] partial = new byte[i];
                Array.Copy(good, partial, i);
                File.WriteAllBytes(file, partial);
                Bad(
                    delegate
                    {
                        MacroStore.Load(file);
                    },
                    "truncated file"
                );
            }
            foreach (int n in new[] { 0, 14, 15, 17 })
            {
                var bad = (byte[])good.Clone();
                bad[n] = 255;
                File.WriteAllBytes(file, bad);
                Bad(
                    delegate
                    {
                        MacroStore.Load(file);
                    },
                    "malformed input"
                );
            }
            File.WriteAllBytes(file, good);
            File.AppendAllText(file, "!");
            Bad(
                delegate
                {
                    MacroStore.Load(file);
                },
                "trailing bytes"
            );
            File.WriteAllBytes(file, new byte[65537]);
            Bad(
                delegate
                {
                    MacroStore.Load(file);
                },
                "oversized"
            );
        }

        static int Main()
        {
            string root = Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "model-" + Guid.NewGuid().ToString("N")
            );
            file = Path.Combine(root, "测试宏.bin");
            try
            {
                Scopes();
                Actions();
                Storage();
                Console.WriteLine("PASS {0} model checks", checks);
                return 0;
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
                return 1;
            }
            finally
            {
                if (File.Exists(file))
                    File.Delete(file);
                if (Directory.Exists(root))
                    Directory.Delete(root);
            }
        }
    }
}
#endif

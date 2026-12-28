using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;

internal partial class Studio
{
    internal void TestPages(string folder)
    {
        keyStore = new InputStore(Path.Combine(folder, "controls.ini"));
        foreach (int index in new[] { 0, 1, 2, 3, 0 })
        {
            Navigate(index);
            Measure(new Size(1200, 780));
            Arrange(new Rect(0, 0, 1200, 780));
            UpdateLayout();
            if (active != index || pages[index] == null || pages[index].Visibility != Visibility.Visible)
                throw new Exception("Failed to activate tab " + index);
        }
        if (root.RowDefinitions.Count != 2 || root.ColumnDefinitions[0].MinWidth != 86)
            throw new Exception("DawnUI navigation is missing");
        if (mods.Count != 12 || L4Mods.order.Count != 91)
            throw new Exception("Unexpected catalog");
    }
}

internal static class LauncherTests
{
    private static int checks;

    private static void Verify(bool ok, string message)
    {
        if (!ok)
            throw new Exception(message);
        checks++;
    }

    private static void WriteFixture(string dir, string name)
    {
        string file = GamePath.Inside(dir, name);
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file, "fixture");
    }

    private static void TestKeys(string dir)
    {
        string file = Path.Combine(dir, "Input.ini");
        var original = Encoding.UTF8.GetBytes("[Unrelated]\r\nKeep=1\r\n");
        File.WriteAllBytes(file, original);
        var store = new InputStore(file);
        store.Model.Get("Interact").Set(new[] { "F6" });
        store.Apply();
        Verify(store.CanUndo && File.ReadAllText(file).Contains("Keep=1"), "input backup");
        Verify(store.Model.Get("Interact").Keys.Contains("F6"), "input persistence");
        store.Undo();
        Verify(File.ReadAllBytes(file).SequenceEqual(original), "lossless input rollback");
        store.Model.Get("Interact").Set(new[] { "F7" });
        File.AppendAllText(file, "New=2\r\n");
        bool refused = false;
        try
        {
            store.Apply();
        }
        catch (InvalidOperationException)
        {
            refused = true;
        }
        Verify(refused && File.ReadAllText(file).Contains("New=2"), "external edit protection");
    }

    private static void TestMods(string dir, bool paired, bool packOnly)
    {
        Verify(Package.Modules.Count == 12 && Package.Files.Count == 88, "backrooms manifest");
        Verify(Package.Owners(new[] { "model", "cn" }).Contains("note"), "compatibility dependency");
        Verify(Package.Owners(new[] { "guide" }).Contains("UE4SS"), "loader dependency");
        foreach (
            var name in new[]
            {
                "ETBGuide/Scripts/main.lua",
                "GaiaRifle/Scripts/main.lua",
                "GaiaRifle/Scripts/confirm.png",
                "MMSHost/Scripts/main.lua",
                "MMSHost/enabled.txt",
            }
        )
        {
            var key = "Binaries/Win64/ue4ss/Mods/" + name;
            using (var stream = typeof(LauncherTests).Assembly.GetManifestResourceStream(key))
                Verify(stream != null && Package.Hash(stream) == Package.Files[key].Hash, "4.11 overlay " + name);
        }
        foreach (var name in new[] { "Mimi.License", "MMSJDY.DawnLicense" })
        {
            using (var reader = new StreamReader(Package.Resource(name)))
                Verify(reader.ReadToEnd().Contains("PolyForm Noncommercial License 1.0.0"), "license " + name);
        }
        bool refused = false;
        try
        {
            GamePath.Inside(dir, "Content/../outside");
        }
        catch (InvalidOperationException)
        {
            refused = true;
        }
        Verify(refused, "directory traversal rejected");
        WriteFixture(dir, GamePath.Exe);
        WriteFixture(dir, GamePath.Pak);
        var manager = new Manager(dir);
        var plan = manager.Preview(new[] { "fov" });
        Verify(plan.Added == 1 && plan.Removed == 0, "preview install");
        var asset = plan.Work.Single().A;
        string target = GamePath.Inside(dir, asset.Rel);
        if (paired || packOnly)
        {
            Verify(LocalAssets.HasOriginal == paired, "4.11 resource detection");
            if (paired)
                Package.ValidatePayload(Package.Files.Values);
            else
            {
                Package.ValidatePayload(Package.Files.Values.Where(file => file.Owner != "gaia"));
                refused = false;
                try
                {
                    Package.ValidatePayload(Package.Files.Values);
                }
                catch (InvalidDataException error)
                {
                    refused = error.Message == LocalAssets.Help;
                }
                Verify(refused, "missing overlay never replaced by obsolete data");
            }
            Studio.L4Mods.ValidatePayload();
            manager.Apply(plan, delegate { });
            Verify(Package.Finger(target) == asset.Hash && manager.CanRestore, "verified extraction");
            Verify(manager.Preview(new[] { "fov" }).Work.Count == 0, "idempotent install");
            manager.Restore(delegate { });
            Verify(!File.Exists(target) && !manager.Pending, "mod rollback");
        }
        else if (!File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mmsjdy-mods.pack")))
        {
            refused = false;
            try
            {
                manager.Apply(plan, delegate { });
            }
            catch (IOException)
            {
                refused = true;
            }
            Verify(
                refused && !File.Exists(target) && !Directory.Exists(Path.Combine(dir, ".mmsjdy-mods-backups")),
                "missing assets fail before any write"
            );
        }
        WriteFixture(dir, asset.Rel);
        refused = false;
        try
        {
            manager.Preview(new[] { "fov" });
        }
        catch (IOException)
        {
            refused = true;
        }
        Verify(refused && File.ReadAllText(target) == "fixture", "foreign file protected");
    }

    [STAThread]
    public static int Main(string[] args)
    {
        string root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Package.Load();
            TestKeys(root);
            TestMods(root, args.Contains("--paired"), args.Contains("--pack-only"));
            var app = new Application();
            Studio.Setup();
            var window = new Studio(root, true);
            window.TestPages(root);
            window.Close();
            app.Shutdown();
            Console.WriteLine("Launcher passed {0} checks and all four WPF tabs.", checks);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }
}

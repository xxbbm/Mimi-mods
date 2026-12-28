using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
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
        Counter();
        if (manager == null && !busy && !pending && (!apply.IsEnabled
            || System.Windows.Automation.AutomationProperties.GetName(apply) != "选择游戏目录"))
            throw new Exception("A first-time player must have a working folder choice. "
                + System.Windows.Automation.AutomationProperties.GetName(apply) + " enabled=" + apply.IsEnabled
                + " own=" + apply.ReadLocalValue(System.Windows.UIElement.IsEnabledProperty)
                + " window=" + IsEnabled);
        var offer = (System.Windows.Controls.Button)DawnUI.Field(pages[3].Tag, "recommended");
        string expected = PackWindow.HasOptional ? "一键安装推荐模组" : "下载模组包";
        if (System.Windows.Automation.AutomationProperties.GetName(offer) != expected)
            throw new Exception("Unexpected download offer");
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

    private static void TestMods(string dir, bool paired, bool packOnly, bool baseOnly)
    {
        Verify(Package.Modules.Count == 12 && Package.Files.Count == 88, "backrooms manifest");
        Verify(Package.Owners(new[] { "model", "cn" }).Contains("note"), "compatibility dependency");
        Verify(Package.Owners(new[] { "guide" }).Contains("UE4SS"), "loader dependency");
        foreach (
            var name in new[]
            {
                "ETBGuide/Scripts/main.lua",
                "GaiaRifle/Scripts/main.lua",
                "B通压了/Scripts/main.lua",
                "QuietChat/Scripts/main.lua",
                "FogNotice/Scripts/main.lua",
                "MMSRestart/Scripts/main.lua",
                "MMSRestart/enabled.txt",
                "GaiaRifle/Scripts/confirm.png",
                "GaiaRifle/Scripts/put.png",
                "GaiaRifle/Scripts/put2.png",
                "GaiaRifle/Scripts/take.png",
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
        if (paired || packOnly || baseOnly)
        {
            Verify(LocalAssets.HasOriginal == paired, "4.11 resource detection");
            Package.ValidatePayload(Package.Files.Values);
            if (baseOnly)
            {
                refused = false;
                try
                {
                    Studio.L4Mods.ValidatePayload();
                }
                catch (IOException error)
                {
                    refused = error.Message.Contains("求生之路 2");
                }
                Verify(refused, "offer to add the optional game");
            }
            else
            {
                Studio.L4Mods.ValidatePayload();
                using (var data = Studio.PackWindow.Open("L4D2.Files"))
                    Verify(data.ReadByte() == 0x50 && data.ReadByte() == 0x4B, "L4D2 file offset");
            }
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

    // Optional deep check. Stream each entry through SHA-256 without installing
    // any plugin or executing any file in the pack.
    private static void TestAllEntries(bool baseOnly)
    {
        using (var input = Studio.PackWindow.Open("Files"))
        using (var zip = new ZipArchive(input, ZipArchiveMode.Read))
        {
            foreach (var asset in Package.Files.Values.Where(a => !a.Retired))
            {
                using (
                    var data =
                        Assembly.GetExecutingAssembly().GetManifestResourceStream(asset.Rel)
                        ?? zip.GetEntry(asset.Rel).Open()
                )
                    Verify(Package.Hash(data) == asset.Hash, asset.Rel);
            }
        }
        if (baseOnly)
            return;
        foreach (string table in new[] { "L4D2", "Starry" })
        {
            using (var input = Studio.PackWindow.Open(table + ".Files"))
            using (var zip = new ZipArchive(input, ZipArchiveMode.Read, false, Encoding.UTF8))
            using (var reader = new StreamReader(Package.Resource(table + ".Hashes")))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    string name = line.Substring(table == "Starry" ? 67 : 65).Replace('\\', '/');
                    using (var data = zip.GetEntry(name).Open())
                        Verify(Package.Hash(data) == line.Substring(0, 64), name);
                }
            }
        }
        for (int i = 1; i <= 2; i++)
        {
            using (var data = Studio.PackWindow.Open(i == 1 ? "Menu.Audio" : "Menu.Silent"))
                Verify(Package.Hash(data) == Studio.L4Menu.Expected(i), "menu " + i);
        }
        using (var stream = Studio.PackWindow.OpenPack(Assembly.GetExecutingAssembly().Location))
        {
            foreach (var entry in Studio.L4Mods.files.Values)
            {
                stream.Position =
                    Studio.PackWindow.WorkshopOffset - Studio.PackWindow.Origin(stream) + long.Parse(entry[5]);
                using (var data = new DeflateStream(stream, CompressionMode.Decompress, true))
                    Verify(Package.Hash(data) == entry[3], entry[2]);
            }
        }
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
            TestMods(root, args.Contains("--paired"), args.Contains("--pack-only"), args.Contains("--base-only"));
            if (args.Contains("--all-files"))
                TestAllEntries(args.Contains("--base-only"));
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

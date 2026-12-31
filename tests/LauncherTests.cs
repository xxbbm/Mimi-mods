using System;
using System.Collections.Generic;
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
            if (index == 1)
            {
                if (actionButtons.Count != 27 || actionButtons.Keys.Any(k => Model.Get(k).Group == "其他"))
                    throw new Exception("Unexpected WPF game actions");
                StartCapture("Crouch");
                RecordKey("F");
                if (!captureWarning.Text.Contains("交互") || Model.Changes != 0)
                    throw new Exception("WPF conflict or premature key edit");
                EndCapture();
                if (File.Exists(keyStore.PathName) || keyStore.CanUndo) throw new Exception("WPF cancel wrote a file");
                StartCapture("Crouch");
                ((System.Windows.Controls.Button)keyChips.Children[0]).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                if (confirmKey.IsEnabled || capturedKeys.Count != 0) throw new Exception("WPF empty selection");
                captureWheel.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                RecordKey("RightMouseButton");
                RecordKey("MouseScrollDown");
                RecordKey("F8");
                RecordKey("MouseWheelAxis");
                RecordKey("RightMouseButton");
                if (keyChips.Children.Count != 3 || !captureWarning.Text.Contains("次要操作"))
                    throw new Exception("WPF duplicate key or missed conflict");
                confirmKey.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                if (capturing || !keyStore.CanUndo || Model.Get("Crouch").Summary != "滚轮双向  /  鼠标右键  /  F8" ||
                    !Model.Get("Crouch").Keys.SequenceEqual(new[] { "MouseWheelAxis", "RightMouseButton", "F8" }))
                    throw new Exception("WPF wheel and right click assignment");
                StartCapture("Crouch");
                RecordKey("MouseScrollUp");
                if (confirmKey.IsEnabled || keyChips.Children.Count != 3)
                    throw new Exception("WPF reopened wheel was split");
                EndCapture();
                WriteKeys(true);
                if (!Model.Get("Crouch").Keys.SequenceEqual(new[] { "LeftControl" }))
                    throw new Exception("WPF key backup restore");
                File.WriteAllText(keyStore.PathName, "[/Script/Engine.InputSettings]\r\n" +
                    "ActionMappings=(ActionName=\"Crouch\",Key=RightMouseButton)\r\n" +
                    "ActionMappings=(ActionName=\"Crouch\",Key=MouseScrollUp)\r\n" +
                    "ActionMappings=(ActionName=\"Crouch\",Key=MouseScrollDown)\r\n");
                keyStore.Reload();
                StartCapture("Crouch");
                if (confirmKey.IsEnabled) throw new Exception("WPF opening old pair caused an edit");
                captureWheel.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                if (!confirmKey.IsEnabled || keyChips.Children.Count != 2)
                    throw new Exception("WPF must allow upgrading a split pair");
                confirmKey.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                if (!Model.Get("Crouch").Keys.SequenceEqual(new[] { "RightMouseButton", "MouseWheelAxis" }))
                    throw new Exception("WPF upgrade lost the original right click");
            }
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

        const string keep = "[/Script/Engine.InputSettings]\n" +
            "ActionMappings=(ActionName=\"Crouch\",Key=Gamepad_RightThumbstick)\n" +
            "ActionMappings=(ActionName=\"Crouch\",Key=Vive_Left_Grip_Click)\n" +
            "ActionMappings=(ActionName=\"DPadUp\",Key=F1)\n" +
            "ActionMappings=(ActionName=\"ResetVR\",Key=F2)\n" +
            "ActionMappings=(ActionName=\"CustomAction\",bCtrl=True,Key=F3)\n" +
            "ActionMappings=(ActionName=\"Interact\",Key=MouseScrollDown)\n" +
            "; untouched comment\n";
        File.WriteAllText(file, keep +
            "ActionMappings=(ActionName=\"Crouch\",Key=MouseWheelAxis)\n" +
            "ActionMappings=(ActionName=\"Crouch\",Key=RightMouseButton)\n", Encoding.Unicode);
        original = File.ReadAllBytes(file);
        store.Reload();
        var crouch = store.Model.Get("Crouch");
        Verify(crouch.Summary.Contains("滚轮双向") &&
            store.Model.Shared(crouch, new[] { "MouseWheelAxis" }).Contains("交互"), "native wheel and single-direction conflict");
        foreach (string hidden in new[] { "ResetVR", "DPadUp", "CustomAction" })
        {
            refused = false;
            try { store.ReplaceBinding(hidden, "F9"); }
            catch (InvalidOperationException) { refused = true; }
            Verify(refused && File.ReadAllBytes(file).SequenceEqual(original), "non-keyboard actions stay untouched");
        }
        store.ReplaceBinding("Crouch", "MouseWheelAxis");
        Verify(File.ReadAllText(file).StartsWith(keep) &&
            store.Model.Get("Crouch").Keys.SequenceEqual(new[] { "MouseWheelAxis" }),
            "remove right click without splitting the native crouch axis");
        store.ReplaceBinding("Crouch", "MouseWheelAxis");
        Verify(File.ReadAllBytes(store.Backup).SequenceEqual(original), "no-op keeps previous backup");
        store.Undo();
        Verify(File.ReadAllBytes(file).SequenceEqual(original), "UTF-16 key backup restored byte for byte");
        File.AppendAllText(file, "; changed by game\n", Encoding.Unicode);
        refused = false;
        try { store.ReplaceBinding("Crouch", "F8"); }
        catch (InvalidOperationException) { refused = true; }
        Verify(refused && store.Model.Changes == 0 && File.ReadAllText(file).EndsWith("; changed by game\n"),
            "failed edit cannot leak into the next assignment");

        file = Path.Combine(dir, "MultipleKeys.ini");
        File.WriteAllText(file, keep + "ActionMappings=(ActionName=\"Crouch\",bCtrl=True,Key=F4)\n", Encoding.Unicode);
        original = File.ReadAllBytes(file);
        store = new InputStore(file);
        MustReject(() => store.ReplaceBinding("Crouch"), "cannot save an empty selection");
        MustReject(() => store.ReplaceBinding("Crouch", "F7", "InvalidKey"), "reject the entire invalid selection");
        MustReject(() => store.ReplaceBinding("Crouch", "Ctrl+F5"), "cannot inject unexpected modifiers");
        Verify(store.Model.Changes == 0 && !store.CanUndo && File.ReadAllBytes(file).SequenceEqual(original), "no partial changes");
        store.ReplaceBinding("Crouch", "Ctrl+F4", "RightMouseButton");
        Verify(new InputStore(file).Model.Get("Crouch").Keys.SequenceEqual(new[]{"Ctrl+F4","RightMouseButton"}),
            "preserve existing modifier chord when adding a button");
        store.Undo();
        var tokens = store.Model.Actions.Where(a => a.Group != "其他").Select(a => a.Token).ToArray();
        Verify(tokens.Length == 27, "all keyboard/mouse actions");
        foreach (var token in tokens)
        {
            var expected = token == "Crouch"
                ? new[] { "MouseWheelAxis", "RightMouseButton", "F9" }
                : new[] { "MouseScrollUp", "MouseScrollDown", "RightMouseButton", "F9" };
            store.ReplaceBinding(token, "MouseWheelAxis", "RightMouseButton", "MouseScrollUp", "RightMouseButton", "F9");
            store = new InputStore(file);
            // A retained key stays on its original line in Input.ini, even
            // when the player chose that key last. Each key must occur once.
            var saved = store.Model.Get(token).Keys;
            Verify(saved.Count == expected.Length && expected.All(saved.Contains),
                "persist multi-key selection for " + token + " (" + String.Join(",", saved) + ")");
            Verify(File.ReadAllBytes(store.Backup).SequenceEqual(original), "single backup for " + token);
            store.Undo();
            Verify(File.ReadAllBytes(file).SequenceEqual(original), "exact undo for " + token);
        }
        string oldPair = keep +
            "ActionMappings=(ActionName=\"Crouch\",Key=RightMouseButton)\n" +
            "ActionMappings=(ActionName=\"Crouch\",Key=MouseScrollDown)\n" +
            "ActionMappings=(ActionName=\"Crouch\",Key=MouseScrollUp)\n" +
            "ActionMappings=(ActionName=\"Secondary\",Key=RightMouseButton)\n";
        File.WriteAllText(file, oldPair, Encoding.UTF8);
        original = File.ReadAllBytes(file);
        store = new InputStore(file);
        Verify(store.Model.Render().SequenceEqual(original), "reading a split wheel does not write");
        store.ReplaceBinding("Crouch", "RightMouseButton", "MouseScrollDown", "MouseScrollUp", "F8", "LeftControl");
        string[] rows = File.ReadAllLines(file);
        Verify(rows.Count(s => s.Contains("Key=MouseWheelAxis)")) == 1 &&
            !rows.Any(s => s.Contains("\"Crouch\"") && s.Contains("MouseScroll")) &&
            File.ReadAllText(file).StartsWith(keep) && store.Model.Get("Secondary").Keys.Single() == "RightMouseButton" &&
            store.Model.Get("Crouch").Keys.SequenceEqual(new[] { "RightMouseButton", "MouseWheelAxis", "F8", "LeftControl" }),
            "merge only the crouch pair, preserving right click, Ctrl, F8, controller, custom actions and other uses");
        store.ReplaceBinding("Crouch", "mousewheelaxis", "RightMouseButton", "F8", "LeftControl", "MouseScrollUp");
        Verify(File.ReadAllBytes(store.Backup).SequenceEqual(original), "no-op axis edit keeps split-pair backup");
        store.Undo();
        Verify(File.ReadAllBytes(file).SequenceEqual(original), "exact undo of split pair");
        store.ReplaceBinding("Crouch", "MouseScrollDown", "RightMouseButton");
        Verify(store.Model.Get("Crouch").Keys.SequenceEqual(new[]{"RightMouseButton", "MouseScrollDown"}),
            "one direction stays independent until both are selected");
        store.ReplaceBinding("Crouch", "MouseWheelAxis", "MouseScrollDown", "RightMouseButton", "F6");
        Verify(store.Model.Get("Crouch").Keys.SequenceEqual(new[]{"RightMouseButton", "MouseWheelAxis", "F6"}),
            "explicit wheel replaces even a single existing direction");
        Console.WriteLine("PASS native crouch axis, single scroll, legacy conversion, conflicts, deduplication and byte-exact undo");
        Console.WriteLine("PASS wheel + right click round-trip and undo for all 27 actions");
    }

    private static void MustReject(Action op, string label)
    {
        bool refused=false;
        try { op(); }
        catch (InvalidOperationException) { refused=true; }
        Verify(refused,label);
    }

    private static void TestMenuSettings(string dir)
    {
        string root=Directory.CreateDirectory(Path.Combine(dir,"MenuFixture")).FullName;
        WriteFixture(root,GamePath.Exe);
        WriteFixture(root,GamePath.Pak);
        var manager=new Manager(root);
        string mods=Path.Combine(root,@"Binaries\Win64\ue4ss\Mods");
        string host=Directory.CreateDirectory(Path.Combine(mods,@"MMSHost\Scripts")).FullName;
        string guide=Directory.CreateDirectory(Path.Combine(mods,@"ETBGuide\Scripts")).FullName;
        string main=Path.Combine(host,"main.lua"),companion=Path.Combine(guide,"main.lua");
        string theme=Path.Combine(host,"MimiTheme.ini"),controls=Path.Combine(guide,"ETBControls.ini");
        Func<Manager.MenuSettings> load=()=>new Manager.MenuSettings(manager);
        var defaults=new[]{"F1","M","B"};
        var shortcuts=new[]{"F6","N","G"};
        var sizes=new[]{75,150,60};
        var state=load();
        MustReject(()=>state.Save(shortcuts,sizes),"no MM installation");
        File.WriteAllText(main,"-- MMChatWidth");
        File.WriteAllText(companion,"-- legacy");
        state=load();
        Verify(state.HostReady&&!state.GuideReady,"host-only settings");
        MustReject(()=>state.Save(shortcuts,sizes),"shortcuts require both components");
        state.Save(new string[0],sizes);
        Verify(!File.Exists(controls) && load().Sizes.SequenceEqual(sizes),"host-only scale");
        File.WriteAllText(companion,"-- MMKeys");
        MustReject(()=>state.Save(new string[0],new[]{100,100,100}),"changed module version");
        const string legacy="menu=Home\nup=L\ndown=Two\nleft=LeftBracket\nright=RightBracket\npanel=J\nfire=R\nreload=T\ninspect=Z\n";
        File.WriteAllText(controls,legacy.Replace("\n","\r\n"),new UTF8Encoding(true));
        var original=File.ReadAllBytes(controls);
        File.WriteAllText(controls+".bak","older backup");
        File.WriteAllText(theme,"night\r\nreduced=1\r\n");
        state=load();
        Verify(state.GuideReady && state.Keys[9]=="F1" && state.Keys[6]=="LeftMouseButton" && state.Keys[7]=="R" &&
            state.Sizes.SequenceEqual(new[]{100,100,100}),"effective legacy keys match both Lua readers");
        foreach(var blocked in new[]{"F3","Insert","LeftMouseButton","M","R","N","Two","Unknown","F13",null})
            MustReject(()=>state.Save(new[]{blocked,"N","G"},sizes),"blocked room shortcut");
        MustReject(()=>state.Save(new[]{"F6","F1","G"},sizes),"room key reserved even if room rebound");
        MustReject(()=>state.Save(new[]{"F6","N","M"},sizes),"navigation key reserved even if menu rebound");
        MustReject(()=>state.Save(new[]{"F6","N"},sizes),"incomplete shortcuts");
        foreach(var bad in new[]{new[]{74,100,100},new[]{136,100,100},new[]{90,151,100},
            new[]{90,59,100},new[]{90,100,59},new[]{90,100,151},new[]{100},null})
            MustReject(()=>state.Save(shortcuts,bad),"invalid percentage");
        Verify(File.ReadAllBytes(controls).SequenceEqual(original),"invalid request leaves file intact");
        state.Save(new[]{"F1","Home","J"},sizes);
        Verify(File.ReadAllBytes(controls).SequenceEqual(original) &&
            File.ReadAllBytes(theme).SequenceEqual(Encoding.UTF8.GetBytes("night\nreduced=1\nmenuScale=75\nchatWidth=150\nchatHeight=60\n")),
            "scale-only save preserves existing controls, night mode and motion");
        MustReject(()=>state.Save(shortcuts,sizes),"stale size snapshot");
        state=load();
        state.Save(shortcuts,sizes);
        string expected=legacy.Replace("menu=Home","menu=N").Replace("panel=J","panel=G")
            .Replace("fire=R","fire=LeftMouseButton").Replace("reload=T","reload=R")+"room=F6\nkeymap=2\n";
        Verify(File.ReadAllBytes(controls).SequenceEqual(Encoding.UTF8.GetBytes(expected)) &&
            File.ReadAllText(controls+".bak")=="older backup","canonical LF menu, preserved seven hidden controls and backup");
        MustReject(()=>state.Save(defaults,sizes),"stale shortcut snapshot");
        state=load();
        File.SetAttributes(theme,FileAttributes.ReadOnly);
        try { MustReject(()=>state.Save(defaults,new[]{135,60,150}),"read-only settings"); }
        finally { File.SetAttributes(theme,FileAttributes.Normal); }
        Verify(File.ReadAllText(controls)==expected,"read-only second file stops both edits");
        bool locked=false;
        using(File.Open(theme,FileMode.Open,FileAccess.Read,FileShare.Read))
        {
            try { state.Save(defaults,new[]{135,60,150}); }
            catch(IOException) { locked=true; }
            catch(UnauthorizedAccessException) { locked=true; }
        }
        Verify(locked && File.ReadAllText(controls)==expected && load().Sizes.SequenceEqual(sizes)
            && !Directory.GetFiles(mods,"*.tmp",SearchOption.AllDirectories).Any(),"locked second file rolls first back");
        File.WriteAllText(main,"-- old script");
        MustReject(()=>state.Save(defaults,sizes),"downgraded modules");
        File.WriteAllText(main,"-- MMChatWidth");
        foreach(string invalid in new[]{legacy.Replace("Two","TWO"),legacy+"unknown=x\n",legacy+"room=M\nkeymap=2\n",
            legacy+"room=F6\nkeymap=3\n",legacy.Replace("fire=R","fire=Home"),legacy.Replace("reload=T","reload=LeftMouseButton")})
        {
            File.WriteAllText(controls,invalid);
            MustReject(()=>load(),"unrecognized controls");
            Verify(File.ReadAllText(controls)==invalid,"unknown controls preserved");
        }
        File.WriteAllText(controls,legacy+"keymap=2\n");
        Verify(load().Keys[9]=="F1" && load().Keys[6]=="R" && load().Keys[7]=="T","explicit keymap=2 keeps R and T");
        File.WriteAllText(controls,legacy.Replace("fire=R","fire=LeftMouseButton").Replace("up=L","up=R"));
        Verify(load().Keys[7]=="T","do not steal R from a legacy binding");
        File.Delete(controls);
        File.Delete(theme);
        File.WriteAllText(controls+".bak",expected);
        File.WriteAllText(theme+".bak","night\nreduced=1\nmenuScale=90\nchatWidth=120\nchatHeight=100\n");
        state=load();
        Verify(state.Keys[9]=="F6"&&state.Keys[0]=="N"&&state.Sizes.SequenceEqual(new[]{90,120,100}),
            "menu uses game backups when main files are missing");
        File.WriteAllText(controls+".bak",expected.Replace("room=F6","room=F7"));
        MustReject(()=>state.Save(defaults,sizes),"changed fallback shortcut file");
        state=load();
        File.WriteAllText(theme+".bak","day\nreduced=0\n");
        MustReject(()=>state.Save(defaults,sizes),"changed fallback preferences");
        Verify(!File.Exists(controls)&&!File.Exists(theme),"no stale file created");
        File.Delete(controls+".bak");
        string oldGuide=Path.Combine(guide,"GuideKey.ini");
        string oldReload=Path.Combine(Directory.CreateDirectory(Path.Combine(mods,@"GaiaRifle\Scripts")).FullName,"reload.ini");
        File.WriteAllText(oldGuide,"HOME\r\n");
        File.WriteAllText(oldReload,"T\r\nkeymap=2\r\n");
        state=load();
        Verify(state.Keys[0]=="Home"&&state.Keys[7]=="T","separate navigation and reload profiles");
        File.WriteAllText(oldReload,"T\n");
        MustReject(()=>state.Save(shortcuts,sizes),"standalone reload changed while editor open");
        state=load();
        state.Save(shortcuts,sizes);
        Verify(load().Keys[7]=="R"&&File.ReadAllText(oldGuide)=="HOME\r\n"&&File.ReadAllText(oldReload)=="T\n"&&
            File.ReadAllText(theme+".bak")=="day\nreduced=0\n","standalone upgrade preserves old files and effective R");
        foreach(string invalid in new[]{"day\n","night\nreduced=1\nunknown=1\n","custom\nreduced=0\n",
            "night\nreduced=1\nmenuScale=200\nchatWidth=100\nchatHeight=100\n"})
        {
            File.WriteAllText(theme,invalid);
            MustReject(()=>load(),"unrecognized theme");
            Verify(File.ReadAllText(theme)==invalid,"unknown theme preserved");
        }
    }

    private static void TestMods(string dir, bool paired, bool packOnly, bool baseOnly)
    {
        Verify(Package.Modules.Count == 12 && Package.Files.Count == 206 &&
            Package.Files.Values.Count(a => a.Retired) == 17, "backrooms manifest");
        Verify(Package.Owners(new[] { "model", "cn" }).Contains("note"), "compatibility dependency");
        Verify(Package.Owners(new[] { "guide" }).Contains("UE4SS"), "loader dependency");
        foreach (string key in Package.MenuGroup)
            Verify(Package.Owners(new[] { key }).SetEquals(Package.MenuGroup.Concat(new[] { "UE4SS", "Interpose" })),
                "menu dependencies " + key);
        Verify(Package.Owners(new[] { "chat" }).SetEquals(new[] { "chat", "UE4SS", "Interpose" }), "independent chat");
        foreach (var prior in new Dictionary<string,string> {
            { "ETBGuide", "DD52D4E658CD0033DBB1FCE503EBA7B3258B66454DB99D0E673F5ACB3C6F0372" },
            { "GaiaRifle", "4C449D7B9C786A3D446052072065E574577EBF4D7B0E937AC10ECE73FFA9E0FF" },
            { "MMSHost", "A435FAF4AB40B110162AC1D44DFC2AFE92C0F2C0634D92BCC19FC3D13C047F51" }
        })
        {
            var script = Package.Files["Binaries/Win64/ue4ss/Mods/" + prior.Key + "/Scripts/main.lua"];
            Verify(script.Hash != prior.Value && script.Known.Contains(prior.Value), "upgrade prior MM script " + prior.Key);
        }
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
                "mods.json",
                "mods.txt",
                "MMSHost/Scripts/main.lua",
                "MMSHost/enabled.txt",
            }
        )
        {
            var key = "Binaries/Win64/ue4ss/Mods/" + name;
            using (var stream = typeof(LauncherTests).Assembly.GetManifestResourceStream(key))
                Verify(stream != null && Package.Hash(stream) == Package.Files[key].Hash, "4.11 overlay " + name);
        }
        using (var art = new ZipArchive(Package.Resource("Mimi.MenuArt"), ZipArchiveMode.Read))
        {
            Verify(art.Entries.Count == 119, "menu art and audio worker");
            foreach (var entry in art.Entries)
            {
                var file = Package.Files[entry.FullName];
                using (var data = entry.Open())
                    Verify(!file.Retired && file.Size == entry.Length && Package.Hash(data) == file.Hash,
                        "embedded file " + file.Rel);
            }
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
            Package.ValidatePayload(Package.Files.Values.Where(a => !a.Retired));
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
            TestLoaderUpgrade(dir);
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

    // Exercise the actual prior defaults from the unchanged 4.11 pack.
    // A matching hash on its own never proves ownership of shared loader files.
    private static void TestLoaderUpgrade(string dir)
    {
        const string mods = "Binaries/Win64/ue4ss/Mods/";
        string root = Directory.CreateDirectory(Path.Combine(dir, "LoaderUpgrade")).FullName;
        WriteFixture(root, GamePath.Exe);
        WriteFixture(root, GamePath.Pak);
        var manager = new Manager(root);
        var old = Package.Files.Values.Where(a => (a.Shared && a.Retired) ||
            a.Rel == mods + "mods.txt" || a.Rel == mods + "mods.json").ToArray();
        var receipt = new StringBuilder();
        using (var pack = new ZipArchive(Package.Resource("Files"), ZipArchiveMode.Read))
        {
            foreach (var file in old)
            {
                var target = GamePath.Inside(root, file.Rel);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                using (var source = pack.GetEntry(file.Rel).Open())
                using (var output = File.Open(target, FileMode.CreateNew, FileAccess.Write))
                    source.CopyTo(output);
                string hash = Package.Finger(target);
                Verify(file.Known.Contains(hash), "previous loader hash " + file.Rel);
                receipt.Append(file.Rel + "\t-\t" + hash + "\r\n");
            }
        }
        Func<Plan> plan = () => manager.Preview(new[] { "chat" });
        Verify(plan().Removed == 0 && plan().Updated == 0, "preserve unowned loader defaults");
        var history = Directory.CreateDirectory(Path.Combine(root, ".mmsjdy-mods-backups",
            "step-0000000000000000001-" + Guid.NewGuid().ToString("N")));
        Package.WriteFile(Path.Combine(history.FullName, "done"), receipt.ToString());
        string custom = mods + "Keybinds/Scripts/custom.lua";
        WriteFixture(root, custom);
        Verify(plan().Removed == 0 && plan().Updated == 0, "preserve loader with third-party scripts");
        File.Move(GamePath.Inside(root, custom), Path.Combine(root, "custom.saved"));
        var changes = plan();
        Verify(changes.Removed == 9 && changes.Updated == 2, "retire only owned examples and update both loader defaults");
        manager.Apply(changes, delegate { });
        Verify(old.Where(a => a.Retired).All(a => !File.Exists(GamePath.Inside(root, a.Rel))) &&
            plan().Work.Count == 0, "loader migration is idempotent");
        manager.Restore(delegate { });
        Verify(old.All(a => a.Known.Contains(Package.Finger(GamePath.Inside(root, a.Rel)))) &&
            plan().Updated == 2, "rollback revives original loader defaults");
    }

    // Optional deep check. Stream each entry through SHA-256 without installing
    // any plugin or executing any file in the pack.
    private static void TestAllEntries(bool baseOnly)
    {
        using (var input = Studio.PackWindow.Open("Files"))
        using (var zip = new ZipArchive(input, ZipArchiveMode.Read))
        using (var art = new ZipArchive(Package.Resource("Mimi.MenuArt"), ZipArchiveMode.Read))
        {
            foreach (var asset in Package.Files.Values.Where(a => !a.Retired))
            {
                using (var data = Package.OpenAsset(zip, art, asset))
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
            // TEMP can use a short path. Resolve it as the launcher does
            // before validating any child path against the fixture root.
            root = GamePath.Physical(root);
            Package.Load();
            TestKeys(root);
            TestMenuSettings(root);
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

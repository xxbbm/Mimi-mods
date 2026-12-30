using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

internal sealed partial class Manager
{
    private const string History = ".mmsjdy-mods-backups";

    internal const string ControlSignature = "Binaries/Win64/ue4ss/UE4SS_Signatures/ConsoleManager.lua";

    internal readonly string Root;

    private static readonly StringComparer Eq = StringComparer.OrdinalIgnoreCase;

    internal bool Pending
    {
        get { return Journals("pending").Length != 0; }
    }

    internal bool CanRestore
    {
        get
        {
            if (!Pending)
            {
                return Journals("done").Length != 0;
            }
            return true;
        }
    }

    internal Manager(string path)
    {
        Root = GamePath.Root(path);
    }

    private string Safe(string rel)
    {
        return GamePath.Inside(Root, rel);
    }

    private string Target(Asset asset)
    {
        string text = Safe(asset.Rel);
        Package.Check(!Directory.Exists(text), "目标文件被文件夹占用：" + asset.Rel);
        return text;
    }

    private void Guard()
    {
        GamePath.Idle();
        Package.Check(Eq.Equals(Root, GamePath.Root(Root)), "游戏目录发生变化，请重新选择。");
    }

    internal HashSet<string> Detected()
    {
        HashSet<string> hashSet = new HashSet<string>();
        foreach (Module mod in Package.Modules)
        {
            Asset asset = Package.Files[mod.Marker];
            if (
                File.Exists(Target(asset))
                || Package.Files.Values.Any(
                    (Asset v) =>
                        v.Owner == mod.Key
                        && !v.Retired
                        && !v.Rel.EndsWith("/enabled.txt")
                        && !v.Rel.StartsWith("Binaries/Win64/ue4ss/Mods/MMSHost/Scripts/Mimi/", StringComparison.OrdinalIgnoreCase)
                        && File.Exists(Target(v))
                        && v.Known.Contains(Package.Finger(Target(v)))
                )
            )
            {
                hashSet.Add(mod.Key);
            }
        }
        return hashSet;
    }

    // Keep partial installations selectable so they can be repaired or removed.
    // Check the presence of required assets here, including the loader, enable
    // flags and joint patches. Preview hashes every payload before any write.
    internal bool NeedsScriptUpdate(HashSet<string> installed)
    {
        if (installed.Count == 0) return false;
        var owners = Package.Owners(installed);
        foreach (Asset part in Package.Files.Values)
        {
            if (part.Retired || !owners.Contains(part.Owner)) continue;
            try
            {
                string path = Target(part);
                if (!File.Exists(path))
                {
                    if (part.Rel == ControlSignature && !TestedGame()) continue;
                    return true;
                }
                if (part.Shared || !(part.Rel.EndsWith("/Scripts/main.lua", StringComparison.OrdinalIgnoreCase) ||
                                     part.Rel.EndsWith("/Scripts/ETBLastAudio.dll", StringComparison.OrdinalIgnoreCase)))
                    continue;
                if (new FileInfo(path).Length > 2 * 1024 * 1024) continue;
                string hash = Package.Finger(path);
                if (hash != part.Hash && part.Known.Contains(hash)) return true;
            }
            catch (IOException) { return true; }
            catch (UnauthorizedAccessException) { return true; }
        }
        return false;
    }

    private string[] Journals(string state)
    {
        string path = Safe(".mmsjdy-mods-backups");
        if (!Directory.Exists(path))
        {
            return new string[0];
        }
        List<string> list = new List<string>();
        string[] directories = Directory.GetDirectories(path, "step-*");
        foreach (string path2 in directories)
        {
            string text = Safe(".mmsjdy-mods-backups/" + System.IO.Path.GetFileName(path2) + "/" + state);
            if (File.Exists(text))
            {
                list.Add(text);
            }
        }
        return list.OrderBy((string k) => k, StringComparer.Ordinal).ToArray();
    }

    private List<Change> Read(string file)
    {
        List<Change> list = new List<Change>();
        HashSet<string> hashSet = new HashSet<string>(Eq);
        GamePath.NoLink(file);
        string[] array = File.ReadAllLines(file, Encoding.UTF8);
        foreach (string text in array)
        {
            string[] array2 = text.Split('\t');
            Package.Check(
                array2.Length == 3 && Package.Files.ContainsKey(array2[0]) && hashSet.Add(array2[0]),
                "备份清单异常。"
            );
            Asset asset = Package.Files[array2[0]];
            Package.Check(
                (array2[1] == "-" || asset.Known.Contains(array2[1]))
                    && (array2[2] == "-" || asset.Known.Contains(array2[2]))
                    && array2[1] != array2[2],
                "备份校验记录与当前版本不兼容。"
            );
            list.Add(
                new Change
                {
                    A = asset,
                    Old = array2[1],
                    Next = array2[2],
                }
            );
        }
        return list;
    }

    private HashSet<string> NewFiles()
    {
        HashSet<string> hashSet = new HashSet<string>(Eq);
        string[] array = Journals("done");
        foreach (string file in array)
        {
            foreach (Change item in Read(file))
            {
                if (item.Old == "-")
                {
                    hashSet.Add(item.A.Rel);
                }
                else if (item.Next == "-")
                {
                    hashSet.Remove(item.A.Rel);
                }
            }
        }
        return hashSet;
    }

    // 4.11.2.6 installed six UE4SS example folders. Only an untouched,
    // journalled copy is ours. Extra entries, links and user edits mean the
    // loader and its configuration must stay in place for the other mod.
    private bool OwnedExample(string folder, HashSet<string> owned)
    {
        string prefix = "Binaries/Win64/ue4ss/Mods/" + Path.GetFileName(folder) + "/Scripts/";
        if (!Package.Files.Values.Any(a => a.Shared && a.Retired &&
                a.Rel.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            return false;
        GamePath.NoLink(folder);
        foreach (string scripts in Directory.EnumerateFileSystemEntries(folder))
        {
            if (!Eq.Equals(Path.GetFileName(scripts), "Scripts") || !Directory.Exists(scripts)) return false;
            GamePath.NoLink(scripts);
            foreach (string path in Directory.EnumerateFileSystemEntries(scripts))
            {
                string rel = prefix + Path.GetFileName(path);
                Asset asset;
                if (!owned.Contains(rel) || !Package.Files.TryGetValue(rel, out asset) ||
                    !asset.Shared || !asset.Retired || !asset.Known.Contains(Package.Finger(Target(asset))))
                    return false;
            }
        }
        return true;
    }

    private bool OtherMods(HashSet<string> owned = null)
    {
        HashSet<string> folders = new HashSet<string>(
            from k in Package.Files.Keys
            where !Package.Files[k].Retired && k.StartsWith("Binaries/Win64/ue4ss/Mods/")
            select k.Split('/')[4],
            Eq
        );
        string path = Safe("Binaries/Win64/ue4ss/Mods");
        if (Directory.Exists(path))
        {
            foreach (string folder in Directory.GetDirectories(path))
            {
                if (folders.Contains(Path.GetFileName(folder))) continue;
                if (owned == null) owned = NewFiles();
                if (!OwnedExample(folder, owned)) return true;
            }
        }
        string[] array = new string[5]
        {
            "Content/Paks",
            "Content/Paks/LogicMods",
            "Content/Paks/~mods",
            "Content/Paks/-mods",
            "Content/Paks/Mods",
        };
        foreach (string sub in array)
        {
            string path2 = Safe(sub);
            if (
                Directory.Exists(path2)
                && Directory
                    .GetFiles(path2, "*.pak")
                    .Any(
                        (string k) =>
                            !Package.Files.ContainsKey(sub + "/" + System.IO.Path.GetFileName(k))
                            && !Eq.Equals(
                                sub + "/" + System.IO.Path.GetFileName(k),
                                "Content/Paks/EscapeTheBackrooms-WindowsNoEditor.pak"
                            )
                    )
            )
            {
                return true;
            }
        }
        return false;
    }

    private void CheckLoaders(HashSet<string> wanted)
    {
        if (wanted.Contains("UE4SS") && File.Exists(Safe("Binaries/Win64/UE4SS.dll")))
        {
            throw new IOException("检测到另一套 UE4SS，未覆盖。请先核对 Binaries/Win64 下的旧版 UE4SS.dll。");
        }
        if (wanted.Contains("room"))
        {
            string[] array = new string[2] { "mods.txt", "mods.json" };
            foreach (string text in array)
            {
                string text2 = Safe("Binaries/Win64/ue4ss/Mods/" + text);
                if (File.Exists(text2))
                {
                    Package.Check(new FileInfo(text2).Length <= 4194304, "加载器配置过大，请先核对 " + text);
                    string input = File.ReadAllText(text2, Encoding.UTF8);
                    bool flag = (
                        (text == "mods.txt")
                            ? Regex.IsMatch(input, "(?im)^\\s*BPModLoaderMod\\s*:\\s*0\\b")
                            : Regex.IsMatch(
                                input,
                                "(?is)\"BPModLoaderMod\"\\s*,\\s*\"(?:enabled|is_enabled|mod_enabled)\"\\s*:\\s*(false|0)\\b"
                            )
                    );
                    Package.Check(
                        !flag,
                        "16 人房间需要 BPModLoaderMod，当前已在 " + text + " 禁用。请保留自己的配置并先启用它。"
                    );
                }
            }
        }
        foreach (
            Asset item in Package.Files.Values.Where(
                (Asset x) => wanted.Contains(x.Owner) && x.Rel.EndsWith(".pak", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            string fileName = System.IO.Path.GetFileName(item.Rel);
            string[] array2 = (
                Eq.Equals(fileName, "Z_Interpose_P.pak")
                    ? new string[2] { fileName, "Interpose_P.pak" }
                    : new string[1] { fileName }
            );
            string[] array3 = new string[5]
            {
                "Content/Paks",
                "Content/Paks/~mods",
                "Content/Paks/-mods",
                "Content/Paks/Mods",
                "Content/Paks/LogicMods",
            };
            foreach (string text3 in array3)
            {
                string[] array4 = array2;
                foreach (string text4 in array4)
                {
                    string text5 = text3 + "/" + text4;
                    if (!Eq.Equals(text5, item.Rel) && File.Exists(Safe(text5)))
                    {
                        throw new IOException("另一目录已有同名或旧版模组，请先核对以免重复加载。\r\n" + text5);
                    }
                }
            }
        }
    }

    private bool TestedGame()
    {
        string text = Safe("Binaries/Win64/Backrooms-Win64-Shipping.exe");
        if (new FileInfo(text).Length == 93508096)
        {
            return Package.Finger(text) == "6637BE8BE5A6C71C2CDEB60D5733DF2230E7C46F768D93229BBAD385158EBA5B";
        }
        return false;
    }

    internal Plan Preview(IEnumerable<string> options)
    {
        Guard();
        Package.Check(!Pending, "发现上次未完成的操作，请先点“恢复上一步”。");
        HashSet<string> hashSet = Package.Owners(options);
        CheckLoaders(hashSet);
        HashSet<string> hashSet2 = NewFiles();
        Plan plan = new Plan();
        Dictionary<Asset, string> dictionary = Package.Files.Values.ToDictionary(
            (Asset a) => a,
            (Asset a) => Package.Finger(Target(a))
        );
        HashSet<string> hashSet3 = new HashSet<string>(
            from p in dictionary
            where !p.Key.Retired && p.Value != "-" && !p.Key.Known.Contains(p.Value)
            select p.Key.Owner
        );
        if (hashSet3.Overlaps(Package.MenuGroup)) hashSet3.UnionWith(Package.MenuGroup);
        bool flag = OtherMods(hashSet2) || hashSet3.Count > 0;
        foreach (KeyValuePair<Asset, string> item in dictionary)
        {
            Asset key = item.Key;
            string value = item.Value;
            if (key.Shared && key.Retired && (flag || !hashSet2.Contains(key.Rel))) continue;
            bool flag2 = hashSet.Contains(key.Owner) && !key.Retired;
            if (key.Rel == "Binaries/Win64/ue4ss/UE4SS_Signatures/ConsoleManager.lua" && flag2 && !TestedGame())
            {
                if (value != "-" && !key.Known.Contains(value))
                {
                    plan.Preserved++;
                    continue;
                }
                if (value == key.Hash)
                {
                    plan.Work.Add(
                        new Change
                        {
                            A = key,
                            Old = value,
                            Next = "-",
                        }
                    );
                    continue;
                }
                flag2 = false;
            }
            if (!(value != (flag2 ? key.Hash : "-")))
            {
                continue;
            }
            if (!flag2 && value != "-" && hashSet3.Contains(key.Owner))
            {
                plan.Preserved++;
                continue;
            }
            bool flag3 =
                key.Rel.EndsWith(".ini")
                || key.Rel.EndsWith("/mods.json")
                || key.Rel.EndsWith("/mods.txt")
                || key.Rel.EndsWith("/load_order.txt");
            if (flag2 && !flag && hashSet2.Contains(key.Rel) && key.Known.Contains(value) &&
                (key.Rel.EndsWith("/mods.txt") || key.Rel.EndsWith("/mods.json")))
                flag3 = false;
            if (flag2 && key.Rel == "Binaries/Win64/ue4ss/UE4SS-settings.ini" && key.Known.Contains(value))
            {
                flag3 = false;
            }
            if (value != "-" && (!key.Known.Contains(value) || (flag3 && (flag2 || !hashSet2.Contains(key.Rel)))))
            {
                if (flag2 && !flag3)
                {
                    throw new IOException("检测到其他版本或自定义文件，未覆盖。请先移出同名文件。\r\n" + key.Rel);
                }
                plan.Preserved++;
            }
            else if (!flag2 && key.Shared && (flag || !hashSet2.Contains(key.Rel)))
            {
                plan.Preserved++;
            }
            else
            {
                plan.Work.Add(
                    new Change
                    {
                        A = key,
                        Old = value,
                        Next = (flag2 ? key.Hash : "-"),
                    }
                );
            }
        }
        return plan;
    }

    private static string Saved(string dir, int i, string role)
    {
        string text = System.IO.Path.Combine(dir, role + "-" + i + ".bin");
        GamePath.NoLink(dir);
        GamePath.NoLink(text);
        return text;
    }

    private void ValidateUndo(string dir, List<Change> items, bool pending, HashSet<string> keep)
    {
        for (int i = 0; i < items.Count; i++)
        {
            Change change = items[i];
            if (keep != null && keep.Contains(change.A.Rel)) continue;
            string text = Package.Finger(Target(change.A));
            if (!pending || !(text == change.Old))
            {
                Package.Check(
                    text == change.Next || (pending && text == "-"),
                    "文件已被其他程序修改，无法自动恢复。\r\n" + change.A.Rel
                );
                if (change.Old != "-")
                {
                    Package.Check(
                        Package.Finger(Saved(dir, i, "old")) == change.Old,
                        "备份文件缺失或已改变。\r\n" + change.A.Rel
                    );
                }
            }
        }
    }

    private void Undo(string journal, Action<int> report, HashSet<string> keep = null)
    {
        Guard();
        string directoryName = System.IO.Path.GetDirectoryName(journal);
        List<Change> list = Read(journal);
        ValidateUndo(directoryName, list, System.IO.Path.GetFileName(journal) == "pending", keep);
        string text = System.IO.Path.Combine(directoryName, "pending");
        if (!Eq.Equals(journal, text))
        {
            File.Move(journal, text);
        }
        for (int num = list.Count - 1; num >= 0; num--)
        {
            Change change = list[num];
            if (keep != null && keep.Contains(change.A.Rel)) continue;
            string text2 = Target(change.A);
            string text3 = Package.Finger(text2);
            if (!(text3 == change.Old))
            {
                if (text3 != "-")
                {
                    Package.Check(text3 == change.Next, "恢复过程中检测到文件变化。");
                    File.Move(text2, Saved(directoryName, num, "reverted"));
                }
                if (change.Old != "-")
                {
                    string text4 = Saved(directoryName, num, "old");
                    Package.Check(Package.Finger(text4) == change.Old, "备份校验失败。");
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(text2));
                    File.Move(text4, Target(change.A));
                }
                Package.Check(Package.Finger(text2) == change.Old, "文件恢复失败：" + change.A.Rel);
                report(100 - num * 100 / list.Count);
            }
        }
        File.Move(text, System.IO.Path.Combine(directoryName, "restored"));
    }

    internal void Restore(Action<int> report)
    {
        Guard();
        string text = Journals("pending").LastOrDefault() ?? Journals("done").LastOrDefault();
        Package.Check(text != null, "没有可恢复的更改。");
        Undo(text, report);
    }

    internal void Apply(Plan plan, Action<int> report)
    {
        Guard();
        Asset[] additions = plan.Work.Where(change => change.Next != "-").Select(change => change.A).ToArray();
        if (additions.Length > 0)
            Package.ValidatePayload(additions);
        Package.Check(!Pending, "请先恢复上一次未完成的操作。");
        if (plan.Work.Count == 0)
        {
            report(100);
            return;
        }
        string text = Safe(
            ".mmsjdy-mods-backups/step-"
                + DateTime.UtcNow.Ticks.ToString("D19")
                + "-"
                + Guid.NewGuid().ToString("N")
        );
        Directory.CreateDirectory(text);
        string text2 = System.IO.Path.Combine(text, "pending");
        Package.Stage(text, plan.Work, report);
        Guard();
        foreach (Change item in plan.Work)
        {
            Package.Check(Package.Finger(Target(item.A)) == item.Old, "文件已变化，请重新确认。");
        }
        string text3 = System.IO.Path.Combine(text, "prepared");
        Package.WriteFile(text3, string.Join("\r\n", plan.Work.Select((Change c) => c.Record)) + "\r\n");
        ManagedGames.Remember(Root, false);
        File.Move(text3, text2);
        try
        {
            for (int num = 0; num < plan.Work.Count; num++)
            {
                Change change = plan.Work[num];
                string text4 = Target(change.A);
                Package.Check(Package.Finger(text4) == change.Old, "操作过程中检测到文件变化。");
                if (change.Old != "-")
                {
                    string text5 = Saved(text, num, "old");
                    File.Move(text4, text5);
                    Package.Check(Package.Finger(text5) == change.Old, "备份校验失败。");
                }
                if (change.Next != "-")
                {
                    string sourceFileName = Saved(text, num, "new");
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(text4));
                    File.Move(sourceFileName, Target(change.A));
                }
                Package.Check(Package.Finger(text4) == change.Next, "目标文件校验失败：" + change.A.Rel);
                report(50 + (num + 1) * 49 / plan.Work.Count);
            }
            File.Move(text2, System.IO.Path.Combine(text, "done"));
        }
        catch (Exception ex)
        {
            try
            {
                Undo(text2, delegate { });
            }
            catch (Exception ex2)
            {
                throw new IOException("操作中断，请先恢复上一步。\r\n" + ex2.Message + "\r\n" + text, ex);
            }
            throw new IOException("未完成，已恢复操作前状态。\r\n" + ex.Message, ex);
        }
        report(100);
    }
}

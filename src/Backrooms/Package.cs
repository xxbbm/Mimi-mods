using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

internal sealed class Module
{
    internal string Key;

    internal string Title;

    internal string Desc;

    internal string Hint;

    internal string Marker;

    internal string[] Deps;
}

internal sealed class Asset
{
    internal string Owner;

    internal string Rel;

    internal string Hash;

    internal bool Retired;

    internal long Size;

    internal HashSet<string> Known = new HashSet<string>();

    internal bool Shared
    {
        get
        {
            if (!(Owner == "UE4SS"))
            {
                return Owner == "Interpose";
            }
            return true;
        }
    }
}

internal sealed class Change
{
    internal Asset A;

    internal string Old;

    internal string Next;

    internal string Record
    {
        get { return A.Rel + "\t" + Old + "\t" + Next; }
    }
}

internal sealed class Plan
{
    internal List<Change> Work = new List<Change>();

    internal int Preserved;

    internal int Added
    {
        get { return Work.Count((Change c) => c.Old == "-"); }
    }

    internal int Removed
    {
        get { return Work.Count((Change c) => c.Next == "-"); }
    }

    internal int Updated
    {
        get { return Work.Count - Added - Removed; }
    }

    internal string Summary
    {
        get
        {
            return string.Format("新增 {0} 个，更新 {1} 个，移出 {2} 个文件。", Added, Updated, Removed)
                + ((Preserved == 0) ? "" : ("\r\n保留已有依赖或自定义文件 " + Preserved + " 个。"));
        }
    }
}

internal static class Package
{
    internal const string Note = "Content/Paks/~mods/ZZZ_Notes07_CN_9_P.pak";

    internal static readonly List<Module> Modules = new List<Module>();

    internal static readonly Dictionary<string, Asset> Files = new Dictionary<string, Asset>(
        StringComparer.OrdinalIgnoreCase
    );

    private static readonly UTF8Encoding UTF8 = new UTF8Encoding(false, true);

    internal static Stream Resource(string key)
    {
        Stream stream = Studio.PackWindow.Resource(Assembly.GetExecutingAssembly(), key);
        Check(stream != null, "缺少安装资源。" + key);
        return stream;
    }

    internal static void Check(bool ok, string message)
    {
        if (!ok)
        {
            throw new InvalidOperationException(message);
        }
    }

    internal static string Hash(Stream s)
    {
        using (SHA256 sha = SHA256.Create())
        {
            return BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "");
        }
    }

    internal static string Finger(string path)
    {
        if (!File.Exists(path))
        {
            return "-";
        }
        using (FileStream s = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            return Hash(s);
        }
    }

    internal static void Load()
    {
        using (Stream stream = Resource("Plan"))
        {
            Check(
                Hash(stream) == "B361E337BAE9E613B97602FDAEA2C9B2DC07C035894058FE2B415027AAA89CE2",
                "清单校验失败。请重新获取安装器。"
            );
            stream.Position = 0L;
            using (StreamReader streamReader = new StreamReader(stream, UTF8))
            {
                string text;
                while ((text = streamReader.ReadLine()) != null)
                {
                    string[] array = text.Split('\t');
                    if (array[0] == "M" && array.Length == 7)
                    {
                        Modules.Add(
                            new Module
                            {
                                Key = array[1],
                                Title = array[2],
                                Desc = array[3],
                                Hint = array[4],
                                Deps = array[5].Split(new char[1] { ',' }, StringSplitOptions.RemoveEmptyEntries),
                                Marker = array[6],
                            }
                        );
                        continue;
                    }
                    Check((array[0] == "F" || array[0] == "R") && array.Length == 6, "安装清单损坏。");
                    Asset asset = new Asset();
                    asset.Owner = array[1];
                    asset.Rel = array[2];
                    asset.Hash = array[3];
                    asset.Size = long.Parse(array[4]);
                    asset.Retired = array[0] == "R";
                    if (asset.Retired)
                    {
                        Check(
                            (asset.Owner == "gaia" && asset.Rel == "Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/CrestAudio.dll")
                            || (asset.Owner == "gaia" && asset.Rel == "Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/crest.pcm")
                            || (asset.Owner == "gaia" && asset.Rel == "Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/take.png")
                            || (asset.Owner == "gaia" && asset.Rel == "Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/put.png")
                            || (asset.Owner == "gaia" && asset.Rel == "Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/set.png")
                            || (asset.Owner == "UE4SS" && asset.Rel == "Binaries/Win64/ue4ss/Mods/CheatManagerEnablerMod/Scripts/main.lua")
                            || (asset.Owner == "UE4SS" && asset.Rel == "Binaries/Win64/ue4ss/Mods/ConsoleCommandsMod/Scripts/dump_object.lua")
                            || (asset.Owner == "UE4SS" && asset.Rel == "Binaries/Win64/ue4ss/Mods/ConsoleCommandsMod/Scripts/main.lua")
                            || (asset.Owner == "UE4SS" && asset.Rel == "Binaries/Win64/ue4ss/Mods/ConsoleCommandsMod/Scripts/set.lua")
                            || (asset.Owner == "UE4SS" && asset.Rel == "Binaries/Win64/ue4ss/Mods/ConsoleCommandsMod/Scripts/summon_unloaded_assets.lua")
                            || (asset.Owner == "UE4SS" && asset.Rel == "Binaries/Win64/ue4ss/Mods/ConsoleEnablerMod/Scripts/main.lua")
                            || (asset.Owner == "UE4SS" && asset.Rel == "Binaries/Win64/ue4ss/Mods/Keybinds/Scripts/main.lua")
                            || (asset.Owner == "UE4SS" && asset.Rel == "Binaries/Win64/ue4ss/Mods/LineTraceMod/Scripts/main.lua")
                            || (asset.Owner == "UE4SS" && asset.Rel == "Binaries/Win64/ue4ss/Mods/SplitScreenMod/Scripts/main.lua")
                            || (asset.Owner == "gaia" && asset.Rel == "Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/put2.png")
                            || (asset.Owner == "gaia" && asset.Rel == "Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/confirm.png")
                            || (asset.Owner == "gaia" && asset.Rel == "Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/RosterUI.dll"),
                            "旧版本文件路径异常。"
                        );
                    }
                    Check(
                        (asset.Rel.StartsWith("Binaries/Win64/") || asset.Rel.StartsWith("Content/Paks/"))
                            && asset.Rel.IndexOfAny(new char[2] { ':', '\\' }) < 0
                            && asset.Rel.Split('/').All((string p) => p != "" && p != "." && p != ".."),
                        "清单路径异常。"
                    );
                    asset.Known.Add(asset.Hash);
                    string[] array2 = array[5].Split(',');
                    foreach (string text2 in array2)
                    {
                        if (text2.Length == 64)
                        {
                            asset.Known.Add(text2);
                        }
                    }
                    Files.Add(asset.Rel, asset);
                }
            }
        }
        Check(
            Modules.Count == 12
                && Files.Count == 206
                && Files.Values.Count((Asset x) => x.Retired) == 17
                && Files.ContainsKey("Content/Paks/~mods/ZZZ_Notes07_CN_9_P.pak"),
            "安装清单不完整。"
        );
    }

    // The original 4.11 pack is shared with older launchers. Its directory
    // still contains superseded and retired files. Validate those entries
    // against their original lengths, but never install them from the pack.
    internal static void ValidatePayload(IEnumerable<Asset> selected)
    {
        foreach (Asset asset in selected)
        {
            Check(!asset.Retired && Files.ContainsKey(asset.Rel), "无法安装旧版文件。");
            if (!InMenuArt(asset.Rel) && UsesOverlay(asset))
                CheckOverlay(asset.Rel);
        }
        using (var archive = new ZipArchive(Resource("Files"), ZipArchiveMode.Read))
            CheckDirectory(archive, false);
        using (var art = new ZipArchive(Resource("Mimi.MenuArt"), ZipArchiveMode.Read))
            CheckDirectory(art, true);
    }

    private static void CheckDirectory(ZipArchive archive, bool menu)
    {
        var expected = new HashSet<string>(Files.Keys.Where(name => menu ? InMenuArt(name) : InBase(name)),
            StringComparer.Ordinal);
        Check(archive.Entries.Count == expected.Count, "文件数量不符。");
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            Check(expected.Remove(entry.FullName), "文件目录异常。");
            Asset asset = Files[entry.FullName];
            Check(entry.Length == (menu ? asset.Size : ZipLength(asset)), "文件长度异常。" + entry.FullName);
        }
    }

    internal static HashSet<string> Owners(IEnumerable<string> keys)
    {
        HashSet<string> hashSet = new HashSet<string>(keys);
        Check(hashSet.All((string k) => Modules.Any((Module m) => m.Key == k)), "模组选项异常。");
        if (hashSet.Overlaps(MenuGroup)) hashSet.UnionWith(MenuGroup);
        foreach (Module module in Modules)
        {
            if (hashSet.Contains(module.Key))
            {
                hashSet.UnionWith(module.Deps);
            }
        }
        if (hashSet.Contains("model") && hashSet.Contains("cn"))
        {
            hashSet.Add("note");
        }
        return hashSet;
    }

    internal static void Stage(string folder, List<Change> list, Action<int> report)
    {
        if (list.All(change => change.Next == "-"))
            return;
        using (var art = new ZipArchive(Resource("Mimi.MenuArt"), ZipArchiveMode.Read))
        using (Stream stream = Resource("Files"))
        {
            using (ZipArchive zipArchive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                for (int i = 0; i < list.Count; i++)
                {
                    Change change = list[i];
                    if (change.Next != "-")
                    {
                        string path = System.IO.Path.Combine(folder, "new-" + i + ".bin");
                        using (Stream stream2 = OpenAsset(zipArchive, art, change.A))
                        {
                            using (
                                FileStream fileStream = File.Open(
                                    path,
                                    FileMode.CreateNew,
                                    FileAccess.Write,
                                    FileShare.None
                                )
                            )
                            {
                                stream2.CopyTo(fileStream);
                                fileStream.Flush(true);
                            }
                        }
                        Check(Finger(path) == change.Next, "解包校验失败：" + change.A.Rel);
                    }
                    report(5 + (i + 1) * 44 / list.Count);
                }
            }
        }
    }

    internal static void WriteFile(string file, string data)
    {
        byte[] bytes = UTF8.GetBytes(data);
        using (FileStream fileStream = File.Open(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            fileStream.Write(bytes, 0, bytes.Length);
            fileStream.Flush(true);
        }
    }

    internal static readonly string[] MenuGroup = { "guide", "gaia", "hostpanel" };

    private const string Mods = "Binaries/Win64/ue4ss/Mods/";

    private static bool InMenuArt(string name)
    {
        return name.StartsWith(Mods + "MMSHost/Scripts/Mimi/", StringComparison.Ordinal)
            || name == Mods + "B通压了/Scripts/ETBLastAudio.dll";
    }

    private static bool InBase(string name)
    {
        return !OutsideArchive(name)
            && (!InMenuArt(name) || ReplacedEntries.ContainsKey(name))
            && name != Mods + "GaiaRifle/Scripts/CrestAudio.dll"
            && name != Mods + "GaiaRifle/Scripts/crest.pcm";
    }

    private static bool OutsideArchive(string name)
    {
        return name == "Binaries/Win64/ue4ss/Mods/MMSRestart/Scripts/main.lua"
            || name == "Binaries/Win64/ue4ss/Mods/MMSRestart/enabled.txt"
            || name == "Binaries/Win64/ue4ss/Mods/MMSHost/Scripts/main.lua"
            || name == "Binaries/Win64/ue4ss/Mods/MMSHost/enabled.txt";
    }

    internal static Stream OpenAsset(ZipArchive archive, ZipArchive art, Asset asset)
    {
        Check(!asset.Retired, "无法安装旧版文件。");
        if (InMenuArt(asset.Rel))
            return art.GetEntry(asset.Rel).Open();
        if (UsesOverlay(asset))
            return Resource(asset.Rel);
        return archive.GetEntry(asset.Rel).Open();
    }

    private static void CheckOverlay(string name)
    {
        Asset asset = Files[name];
        using (Stream stream = Resource(name))
        {
            Check(stream.Length == asset.Size && Hash(stream) == asset.Hash, "内嵌模组资源校验失败。" + name);
        }
    }

    private static readonly Dictionary<string, long> ReplacedEntries = new Dictionary<string, long>
    {
        { Mods + "mods.json", 682L },
        { Mods + "mods.txt", 220L },
        { Mods + "B通压了/Scripts/ETBLastAudio.dll", 3584L },
        { "Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/confirm.png", 20644L },
        { "Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/put2.png", 125393L },
        { "Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/put.png", 125701L },
        { "Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/take.png", 125920L },
        { "Binaries/Win64/ue4ss/Mods/ETBGuide/Scripts/main.lua", 156089L },
        { "Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/main.lua", 153348L },
        { "Binaries/Win64/ue4ss/Mods/B通压了/Scripts/main.lua", 5055L },
        { "Binaries/Win64/ue4ss/Mods/QuietChat/Scripts/main.lua", 6808L },
        { "Binaries/Win64/ue4ss/Mods/FogNotice/Scripts/main.lua", 6261L },
    };

    private static bool UsesOverlay(Asset asset)
    {
        return OutsideArchive(asset.Rel) || ReplacedEntries.ContainsKey(asset.Rel);
    }

    private static long ZipLength(Asset asset)
    {
        long length;
        return ReplacedEntries.TryGetValue(asset.Rel, out length) ? length : asset.Size;
    }
}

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
                Hash(stream) == "9DB05AB893EB425810D6D88A9520AC3F79602B4A800433D834E0C99459A41814",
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
                            asset.Owner == "gaia"
                                && (
                                    asset.Rel == "Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/CrestAudio.dll"
                                    || asset.Rel == "Binaries/Win64/ue4ss/Mods/GaiaRifle/Scripts/crest.pcm"
                                ),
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
                && Files.Count == 88
                && Files.Values.Count((Asset x) => x.Retired) == 2
                && Files.ContainsKey("Content/Paks/~mods/ZZZ_Notes07_CN_9_P.pak"),
            "安装清单不完整。"
        );
    }

    // Newer 4.11 scripts override some older entries in the pack. Only the selected
    // overlays need to be present. Never fall back to an outdated script.
    internal static void ValidatePayload(IEnumerable<Asset> selected)
    {
        foreach (Asset asset in selected.Where(UsesOverlay))
            CheckOverlay(asset.Rel);
        using (Stream stream2 = Resource("Files"))
        {
            using (ZipArchive zipArchive = new ZipArchive(stream2, ZipArchiveMode.Read))
            {
                Check(
                    zipArchive.Entries.Count
                        == Files.Values.Count((Asset x) => !x.Retired && !OutsideArchive(x.Rel)),
                    "文件数量不符。"
                );
                HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (ZipArchiveEntry entry in zipArchive.Entries)
                {
                    Check(
                        hashSet.Add(entry.FullName)
                            && !OutsideArchive(entry.FullName)
                            && Files.ContainsKey(entry.FullName)
                            && !Files[entry.FullName].Retired
                            && ZipLength(Files[entry.FullName]) == entry.Length,
                        "文件目录异常。"
                    );
                }
            }
        }
    }

    internal static HashSet<string> Owners(IEnumerable<string> keys)
    {
        HashSet<string> hashSet = new HashSet<string>(keys);
        Check(hashSet.All((string k) => Modules.Any((Module m) => m.Key == k)), "模组选项异常。");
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
                        using (Stream stream2 = OpenAsset(zipArchive, change.A.Rel))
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

    private static bool OutsideArchive(string name)
    {
        return name == "Binaries/Win64/ue4ss/Mods/MMSRestart/Scripts/main.lua"
            || name == "Binaries/Win64/ue4ss/Mods/MMSRestart/enabled.txt"
            || name == "Binaries/Win64/ue4ss/Mods/MMSHost/Scripts/main.lua"
            || name == "Binaries/Win64/ue4ss/Mods/MMSHost/enabled.txt";
    }

    private static Stream OpenAsset(ZipArchive archive, string name)
    {
        if (UsesOverlay(Files[name]))
            return Resource(name);
        return archive.GetEntry(name).Open();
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

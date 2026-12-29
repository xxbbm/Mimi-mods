using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

internal static class GamePath
{
    internal const string Exe = "Binaries/Win64/Backrooms-Win64-Shipping.exe";

    internal const string Pak = "Content/Paks/EscapeTheBackrooms-WindowsNoEditor.pak";

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(
        string file,
        uint access,
        int share,
        IntPtr security,
        int creation,
        int flags,
        IntPtr template
    );

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetFinalPathNameByHandle(
        SafeFileHandle h,
        StringBuilder name,
        uint chars,
        uint flags
    );

    internal static string Physical(string name)
    {
        using (SafeFileHandle safeFileHandle = CreateFile(name, 0u, 7, IntPtr.Zero, 3, 33554432, IntPtr.Zero))
        {
            StringBuilder stringBuilder = new StringBuilder(4096);
            uint num = (
                (!safeFileHandle.IsInvalid)
                    ? GetFinalPathNameByHandle(safeFileHandle, stringBuilder, (uint)stringBuilder.Capacity, 0u)
                    : 0u
            );
            Package.Check(num != 0 && num < stringBuilder.Capacity, "无法确认游戏文件夹的真实位置。");
            string text = stringBuilder.ToString();
            if (text.StartsWith("\\\\?\\"))
            {
                text = text.Substring(4);
            }
            Package.Check(text.Length > 3 && text[1] == ':' && text[2] == '\\', "仅支持本地游戏目录。");
            return System.IO.Path.GetFullPath(text).TrimEnd('\\');
        }
    }

    internal static void NoLink(string path)
    {
        try
        {
            Package.Check(
                (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0,
                "文件夹或文件含链接，已停止操作。\r\n" + path
            );
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { }
    }

    internal static string Inside(string root, string rel)
    {
        string text = root;
        NoLink(root);
        string[] array = rel.Split('/');
        foreach (string text2 in array)
        {
            Package.Check(
                text2.Length > 0
                    && text2 != "."
                    && text2 != ".."
                    && text2.IndexOfAny(new char[2] { ':', '\\' }) < 0,
                "相对路径异常。"
            );
            text = System.IO.Path.Combine(text, text2);
            NoLink(text);
        }
        Package.Check(
            System.IO.Path.GetFullPath(text).StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase),
            "文件路径越界。"
        );
        return text;
    }

    internal static string Root(string candidate)
    {
        string text = Physical(candidate);
        Package.Check(
            File.Exists(Inside(text, "Binaries/Win64/Backrooms-Win64-Shipping.exe"))
                && File.Exists(Inside(text, "Content/Paks/EscapeTheBackrooms-WindowsNoEditor.pak")),
            "请选择游戏安装文件夹，其中应有原版游戏程序和资源包。"
        );
        return text;
    }

    internal static void Idle()
    {
        string[] array = new string[2] { "Backrooms-Win64-Shipping", "Backrooms" };
        foreach (string processName in array)
        {
            Process[] processesByName = Process.GetProcessesByName(processName);
            foreach (Process process in processesByName)
            {
                using (process)
                {
                    Package.Check(process.HasExited, "请先完全退出《逃离后室》。");
                }
            }
        }
    }
}

internal static class Finder
{
    private static readonly StringComparer Eq = StringComparer.OrdinalIgnoreCase;

    private static IEnumerable<string> Lines(string file)
    {
        try
        {
            if (File.Exists(file) && new FileInfo(file).Length < 2097152)
            {
                return File.ReadAllLines(file, Encoding.UTF8);
            }
        }
        catch { }
        return new string[0];
    }

    private static void Library(HashSet<string> roots, string dir)
    {
        if (string.IsNullOrWhiteSpace(dir) || !Regex.IsMatch(dir, "^[a-zA-Z]:[\\\\/]"))
        {
            return;
        }
        try
        {
            string path = (
                System
                    .IO.Path.GetFileName(dir.TrimEnd('\\', '/'))
                    .Equals("steamapps", StringComparison.OrdinalIgnoreCase)
                    ? dir
                    : System.IO.Path.Combine(dir, "steamapps")
            );
            roots.Add(System.IO.Path.Combine(path, "common", "EscapeTheBackrooms", "EscapeTheBackrooms"));
            foreach (string item in Lines(System.IO.Path.Combine(path, "appmanifest_1943950.acf")))
            {
                Match match = Regex.Match(
                    item,
                    "^\\s*\"installdir\"\\s+\"([^\"/\\\\:]+)\"",
                    RegexOptions.IgnoreCase
                );
                if (match.Success && !match.Groups[1].Value.Contains(".."))
                {
                    roots.Add(System.IO.Path.Combine(path, "common", match.Groups[1].Value, "EscapeTheBackrooms"));
                }
            }
        }
        catch { }
    }

    private static void Search(HashSet<string> roots, string dir)
    {
        if (string.IsNullOrWhiteSpace(dir) || !Regex.IsMatch(dir, "^[a-zA-Z]:[\\\\/]"))
        {
            return;
        }
        try
        {
            roots.Add(dir);
            roots.Add(System.IO.Path.Combine(dir, "EscapeTheBackrooms"));
            roots.Add(System.IO.Path.Combine(dir, "EscapeTheBackrooms", "EscapeTheBackrooms"));
            string[] array = new string[4] { "\\Binaries\\Win64", "\\Binaries", "\\Content\\Paks", "\\Content" };
            foreach (string text in array)
            {
                string text2 = dir.TrimEnd('\\', '/').Replace('/', '\\');
                if (text2.EndsWith(text, StringComparison.OrdinalIgnoreCase))
                {
                    roots.Add(text2.Substring(0, text2.Length - text.Length));
                }
            }
            Library(roots, dir);
            string[] array2 = new string[2] { "steamapps", "config" };
            foreach (string path in array2)
            {
                foreach (string item in Lines(System.IO.Path.Combine(dir, path, "libraryfolders.vdf")))
                {
                    Match match = Regex.Match(
                        item,
                        "^\\s*\"(?:path|[0-9]+)\"\\s+\"([a-zA-Z]:[^\"\\r\\n]+)\"",
                        RegexOptions.IgnoreCase
                    );
                    if (match.Success)
                    {
                        Library(roots, match.Groups[1].Value.Replace("\\\\", "\\"));
                    }
                }
            }
        }
        catch { }
    }

    internal static Manager Find(string folder)
    {
        HashSet<string> hashSet = new HashSet<string>(Eq);
        if (folder != null)
        {
            Search(hashSet, folder);
        }
        else
        {
            string[] array = new string[3]
            {
                "HKEY_CURRENT_USER\\Software\\Valve\\Steam",
                "HKEY_LOCAL_MACHINE\\SOFTWARE\\WOW6432Node\\Valve\\Steam",
                "HKEY_LOCAL_MACHINE\\SOFTWARE\\Valve\\Steam",
            };
            foreach (string keyName in array)
            {
                string[] array2 = new string[2] { "InstallPath", "SteamPath" };
                foreach (string valueName in array2)
                {
                    try
                    {
                        Search(hashSet, Registry.GetValue(keyName, valueName, null) as string);
                    }
                    catch { }
                }
            }
            DriveInfo[] drives = DriveInfo.GetDrives();
            foreach (DriveInfo driveInfo in drives)
            {
                try
                {
                    if (driveInfo.DriveType == DriveType.Fixed && driveInfo.IsReady)
                    {
                        string[] array3 = new string[4]
                        {
                            "Steam",
                            "SteamLibrary",
                            "Program Files (x86)\\Steam",
                            "Program Files\\Steam",
                        };
                        foreach (string path in array3)
                        {
                            Search(hashSet, System.IO.Path.Combine(driveInfo.RootDirectory.FullName, path));
                        }
                    }
                }
                catch { }
            }
        }
        Dictionary<string, Manager> dictionary = new Dictionary<string, Manager>(Eq);
        foreach (string item in hashSet)
        {
            try
            {
                if (File.Exists(System.IO.Path.Combine(item, "Binaries/Win64/Backrooms-Win64-Shipping.exe")))
                {
                    Manager manager = new Manager(item);
                    dictionary[manager.Root] = manager;
                }
            }
            catch { }
        }
        Package.Check(
            dictionary.Count == 1,
            (dictionary.Count == 0)
                ? "未找到游戏，请手动选择 Steam 游戏目录。"
                : "发现多份游戏，请手动选择其中一份。"
        );
        return dictionary.Values.First();
    }
}

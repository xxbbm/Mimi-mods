using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32;

internal partial class Studio
{
    internal sealed class L4Pack
    {
        static Stream Resource(string name)
        {
            return PackWindow.Resource(Assembly.GetExecutingAssembly(), name);
        }

        internal static readonly Dictionary<string, string> files = new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase
        );

        static L4Pack()
        {
            using (var reader = new StreamReader(Resource("L4D2.Hashes")))
            {
                string s;
                while ((s = reader.ReadLine()) != null)
                {
                    string n = s.Substring(65);
                    if (Path.IsPathRooted(n) || n.Contains("..") || n.Contains(":"))
                        throw new InvalidDataException("文件路径无效");
                    files.Add(n, s.Substring(0, 64));
                }
                if (files.Count != 80)
                    throw new InvalidDataException("补丁清单不完整");
            }
        }

        static string Hash(Stream s)
        {
            using (s)
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "");
        }

        static string Digest(string f)
        {
            return File.Exists(f) ? Hash(File.OpenRead(f)) : "-";
        }

        internal static string P(string root, string name)
        {
            return Path.Combine(root, name);
        }

        internal static bool Game(string root)
        {
            if (String.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root))
                return false;
            foreach (
                string n in new[]
                {
                    @"left4dead2\gameinfo.txt",
                    @"left4dead2\bin\client.dll",
                    @"bin\engine.dll",
                    @"left4dead2\steam.inf",
                }
            )
                if (!File.Exists(P(root, n)))
                    return false;
            if (!File.Exists(P(root, "left4dead2.exe")) && !CanRestore(root))
                return false;
            var info = File.ReadAllText(P(root, @"left4dead2\steam.inf")).Replace(" ", "").Replace("\t", "");
            var lines = info.Split('\r', '\n');
            return lines.Contains("ProductName=left4dead2", StringComparer.OrdinalIgnoreCase)
                && lines.Contains("appID=550", StringComparer.OrdinalIgnoreCase);
        }

        internal static bool Supported(string root)
        {
            return File.ReadAllLines(P(root, @"left4dead2\steam.inf"))
                .Any(l => l.Trim() == "PatchVersion=2.2.4.3");
        }

        internal static string Detect()
        {
            var dirs = new List<string>();
            string steam = null;
            try
            {
                steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            }
            catch { }
            if (!String.IsNullOrEmpty(steam))
                dirs.Add(steam.Replace('/', '\\'));
            dirs.Add(@"C:\steam");
            dirs.Add(P(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
            foreach (var dir in dirs.ToArray())
                try
                {
                    foreach (string line in File.ReadLines(P(dir, @"steamapps\libraryfolders.vdf")))
                    {
                        var a = line.Split('"');
                        if (a.Length >= 4 && a[1] == "path")
                            dirs.Add(a[3].Replace(@"\\", @"\"));
                    }
                }
                catch { }
            foreach (var drive in DriveInfo.GetDrives())
                if (drive.DriveType == DriveType.Fixed)
                {
                    dirs.Add(drive.Name + "SteamLibrary");
                    dirs.Add(drive.Name + "Steam");
                }
            foreach (string dir in dirs.Distinct())
                try
                {
                    string g = P(dir, @"steamapps\common\Left 4 Dead 2");
                    if (Game(g))
                        return g;
                }
                catch { }
            return "";
        }

        internal static void Validate(string root, bool write)
        {
            if (!Game(root))
                throw new Exception("请选择包含 left4dead2.exe 的求生之路 2 根目录。");
            if (write)
            {
                if (!Supported(root))
                    throw new Exception("此补丁包适配游戏版本 2.2.4.3，已停止写入。");
                if (Process.GetProcessesByName("left4dead2").Length > 0)
                    throw new Exception("请先退出求生之路 2。");
            }
        }

        internal static List<string> Differences(string root)
        {
            var diff = new List<string>();
            foreach (var n in files.Keys)
                if (Digest(P(root, n)) != files[n])
                    diff.Add(n);
            return diff;
        }

        const string Backup = ".usb-l4d2-2580";

        internal static bool CanRestore(string root)
        {
            return !String.IsNullOrEmpty(root) && File.Exists(P(P(root, Backup), "backup.txt"));
        }

        internal static bool HasNeko(string root)
        {
            foreach (string n in new[] { @"bin\left4neko.dll", "left4dead2.exe" })
                if (Digest(P(root, n)) != files[n])
                    return false;
            return true;
        }

        internal static void Guard(string root, string relative)
        {
            string p = root;
            foreach (string part in relative.Split('\\'))
            {
                p = P(p, part);
                if (
                    (File.Exists(p) || Directory.Exists(p))
                    && (File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0
                )
                    throw new IOException("补丁子目录或文件是链接，已停止写入。\n" + p);
            }
        }

        static void Copy(string source, string dest)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            File.Copy(source, dest, true);
        }

        internal static void Restore(string root, bool rollback)
        {
            if (!rollback)
                Validate(root, true);
            Guard(root, Backup + @"\backup.txt");
            string dir = P(root, Backup);
            var data = File.ReadAllLines(P(dir, "backup.txt")).Select(l => l.Split('|')).ToArray();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (data.Length == 0)
                throw new Exception("备份为空。");
            foreach (var a in data)
            {
                if (a.Length != 2 || !files.ContainsKey(a[0]) || !seen.Add(a[0]))
                    throw new Exception("备份清单无效。");
                Guard(root, a[0]);
                Guard(dir, a[0]);
                if (Digest(P(dir, a[0])) != a[1])
                    throw new Exception("备份校验失败。");
                string now = Digest(P(root, a[0]));
                if (!rollback && now != "-" && now != files[a[0]] && now != a[1])
                    throw new Exception("安装后文件已变化，已停止还原以保护新文件。\n" + a[0]);
            }
            foreach (var a in data)
            {
                string f = P(root, a[0]);
                if (Digest(f) == a[1])
                    continue;
                if (a[1] == "-")
                    File.Delete(f);
                else
                    Copy(P(dir, a[0]), f);
                if (Digest(f) != a[1])
                    throw new Exception("还原失败 " + f);
            }
            Directory.Move(dir, dir + "-restored-" + DateTime.Now.ToString("yyyyMMddHHmmssfff"));
        }

        internal static void Install(string root, List<string> diff)
        {
            Validate(root, true);
            if (!diff.SequenceEqual(Differences(root)))
                throw new Exception("游戏文件已变化，请重新校验。");
            if (diff.Count == 0)
                return;
            string dir = P(root, Backup);
            Guard(root, Backup);
            if (Directory.Exists(dir))
                throw new Exception("已有此安装器创建的备份，请先还原再安装。\n" + dir);
            foreach (string n in diff)
                Guard(root, n);
            using (var zip = new ZipArchive(Resource("L4D2.Files"), ZipArchiveMode.Read, false, Encoding.UTF8))
            {
                var entries = zip.Entries.ToDictionary(e => e.FullName.Replace('/', '\\'));
                foreach (string n in files.Keys)
                    if (Hash(entries[n].Open()) != files[n])
                        throw new Exception("内置包校验失败 " + n);
                string temp = dir + "-" + Guid.NewGuid().ToString("N");
                Directory.CreateDirectory(temp);
                var lines = new List<string>();
                foreach (string n in diff)
                {
                    string src = P(root, n),
                        old = Digest(src);
                    if (old != "-")
                        Copy(src, P(temp, n));
                    if (Digest(P(temp, n)) != old)
                        throw new Exception("备份失败 " + n);
                    lines.Add(n + "|" + old);
                }
                File.WriteAllLines(P(temp, "backup.txt"), lines);
                ManagedGames.Remember(root, true);
                Directory.Move(temp, dir);
                try
                {
                    foreach (string n in diff)
                    {
                        string dest = P(root, n);
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        using (var input = entries[n].Open())
                        using (var output = File.Create(dest))
                            input.CopyTo(output);
                    }
                    if (Differences(root).Count != 0)
                        throw new Exception("安装后校验失败。");
                }
                catch (Exception ex)
                {
                    try
                    {
                        Restore(root, true);
                    }
                    catch (Exception err)
                    {
                        throw new Exception("自动还原未完成，请保留备份 " + dir + "\n" + err.Message);
                    }
                    throw new Exception("已回滚本次安装。\n" + ex.Message);
                }
            }
        }
    }
}

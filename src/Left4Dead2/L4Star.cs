using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

internal partial class Studio
{
    // Each game directory owns its own receipt. No original mod installer is invoked.
    internal sealed class L4Star
    {
        const string Shared = @"bin\neko\plugins\jc_weapons.dll";
        const string Vpk = @"left4dead2\addons\codm星月夜替换m16.vpk";
        const string Record = ".mmsjdy-starry-m16.txt";
        const string Art = @"bin\neko\plugins\starry_data\native-pbr-assets\inspection_background_alt";
        const string Plugins = @"bin\neko\plugins";
        internal static readonly Dictionary<string, string> hashes = new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase
        );
        static readonly HashSet<string> extras = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly string root;
        internal int version;
        internal bool owned,
            ownDll,
            missing,
            ready;
        internal string problem = "";

        static Stream Resource(string name)
        {
            return PackWindow.Resource(Assembly.GetExecutingAssembly(), name);
        }

        static string Digest(string path)
        {
            using (var f = File.OpenRead(path))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "");
        }

        static L4Star()
        {
            using (var r = new StreamReader(Resource("Starry.Hashes")))
            {
                string line;
                while ((line = r.ReadLine()) != null)
                {
                    string n = line.Substring(67);
                    if (
                        n.IndexOfAny(new char[] { ':', '/' }) >= 0
                        || n.Contains("..")
                        || Path.IsPathRooted(n)
                        || !(
                            n == Vpk
                            || n == Shared
                            || n.StartsWith(Plugins + @"\starry_data\")
                            || n == Plugins + @"\jc_resources\starry.jcx"
                            || n.StartsWith(@"left4dead2\bin\game_shader_generic_jcstarry")
                            || n.StartsWith(@"left4dead2\shaders\fxc\jcstarryshader_")
                        )
                    )
                        throw new InvalidDataException("星月夜清单中的路径无效。");
                    hashes.Add(n, line.Substring(0, 64));
                    if (line[65] == 'A')
                        extras.Add(n);
                }
            }
            if (
                hashes.Count != 234
                || extras.Count != 5
                || !hashes.ContainsKey(Shared)
                || !hashes.ContainsKey(Vpk)
            )
                throw new InvalidDataException("星月夜模组清单不完整。");
        }

        string Full(string n)
        {
            return Path.Combine(root, n);
        }

        internal L4Star(string path)
        {
            root = path;
            ready = L4Pack.HasNeko(root);
            L4Pack.Guard(root, Record);
            owned = File.Exists(Full(Record));
            if (owned)
            {
                string receipt = File.ReadAllText(Full(Record));
                if (receipt != "M16:1:0" && receipt != "M16:1:1" && receipt != "M16:2:0" && receipt != "M16:2:1")
                    throw new InvalidDataException("星月夜安装记录无法识别，已保留原文件。");
                version = receipt[4] - '0';
                ownDll = receipt[6] == '1';
            }
            int alt = 0;
            foreach (string n in hashes.Keys)
            {
                L4Pack.Guard(root, n);
                string f = Full(n);
                if (Directory.Exists(f) || File.Exists(f) && Digest(f) != hashes[n])
                {
                    problem =
                        (
                            n == Shared
                                ? "共享插件版本不同，已保留现有插件。"
                                : "发现同名文件且内容不同，已停止改动。"
                        )
                        + "\n"
                        + n;
                    return;
                }
                if (!File.Exists(f))
                    continue;
                present.Add(n);
                if (extras.Contains(n))
                    alt++;
            }
            if (!owned)
            {
                if (present.Count == 234)
                    version = 2;
                else if (present.Count == 229 && alt == 0)
                    version = 1;
                else if (present.Count > (present.Contains(Shared) ? 1 : 0))
                    problem = "检测到其他来源安装的部分星月夜文件，请先用原工具还原。";
            }
            else
            {
                if (version == 1 && alt != 0)
                    problem = "发现额外的检视背景文件，已保留这些文件。";
                missing = present.Count != (version == 2 ? 234 : 229);
            }
        }

        bool UsedElsewhere()
        {
            string dir = Full(Plugins);
            if (!Directory.Exists(dir))
                return false;
            foreach (string path in Directory.GetDirectories(dir, "*_data"))
                if (!String.Equals(Path.GetFileName(path), "starry_data", StringComparison.OrdinalIgnoreCase))
                    return true;
            string resources = Path.Combine(dir, "jc_resources");
            if (Directory.Exists(resources))
                foreach (string path in Directory.GetFiles(resources, "*.jcx"))
                    if (!String.Equals(Path.GetFileName(path), "starry.jcx", StringComparison.OrdinalIgnoreCase))
                        return true;
            return false;
        }

        static void Empty(string path)
        {
            try
            {
                if (Directory.Exists(path) && Directory.GetFileSystemEntries(path).Length == 0)
                    Directory.Delete(path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        internal static void Change(string root, int wanted)
        {
            if (wanted < 0 || wanted > 2)
                throw new ArgumentOutOfRangeException();
            L4Pack.Validate(root, true);
            if (wanted != 0)
                L4Mods.CheckStar(root);
            var current = new L4Star(root);
            if (current.problem.Length > 0)
                throw new IOException(current.problem);
            if (!current.owned && (current.version != 0 || wanted == 0))
                throw new IOException("仅能更改此安装器安装的星月夜模组。");
            if (wanted != 0 && !current.ready)
                throw new IOException("请先在求生之路 2 分区安装 L4N。");
            if (wanted != 0) ManagedGames.Remember(root,true);
            current.Commit(wanted);
        }

        void Commit(int wanted)
        {
            var add = new List<string>();
            var remove = new List<string>();
            bool manageDll = ownDll || !present.Contains(Shared);
            foreach (string n in hashes.Keys)
            {
                bool need = wanted == 2 || (wanted == 1 && !extras.Contains(n));
                if (need && !present.Contains(n))
                    add.Add(n);
                if (!need && present.Contains(n) && owned)
                {
                    if (n == Shared && (!ownDll || UsedElsewhere()))
                        continue;
                    remove.Add(n);
                }
            }
            var stage = Full(".mmsjdy-m16-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            var added = new List<string>();
            var moved = new Dictionary<string, string>();
            var temps = new List<string>();
            bool keep = false;
            try
            {
                if (add.Count > 0)
                    using (
                        var zip = new ZipArchive(
                            Resource("Starry.Files"),
                            ZipArchiveMode.Read,
                            false,
                            Encoding.UTF8
                        )
                    )
                    {
                        foreach (string n in add)
                        {
                            var entry = zip.GetEntry(n.Replace('\\', '/'));
                            if (entry == null)
                                throw new InvalidDataException("缺少星月夜资源。\n" + n);
                            string temp = Path.Combine(stage, "new" + temps.Count);
                            temps.Add(temp);
                            using (var input = entry.Open())
                            using (var output = File.Open(temp, FileMode.CreateNew, FileAccess.Write))
                                input.CopyTo(output);
                            if (Digest(temp) != hashes[n])
                                throw new InvalidDataException("星月夜资源校验未通过。\n" + n);
                        }
                    }
                if (owned)
                    remove.Add(Record);
                if (wanted != 0)
                {
                    var receipt = Path.Combine(stage, "receipt");
                    File.WriteAllText(receipt, "M16:" + wanted + ":" + (manageDll ? "1" : "0"));
                    add.Add(Record);
                    temps.Add(receipt);
                }
                L4Pack.Validate(root, true);
                foreach (string n in remove)
                {
                    L4Pack.Guard(root, n);
                    if (n != Record && Digest(Full(n)) != hashes[n])
                        throw new IOException("文件已变化，已停止操作。\n" + n);
                    string dest = Path.Combine(stage, "old" + moved.Count);
                    File.Move(Full(n), dest);
                    moved.Add(n, dest);
                }
                for (int i = 0; i < add.Count; i++)
                {
                    string n = add[i];
                    L4Pack.Guard(root, n);
                    Directory.CreateDirectory(Path.GetDirectoryName(Full(n)));
                    File.Move(temps[i], Full(n));
                    added.Add(n);
                }
                var result = new L4Star(root);
                if (
                    result.version != wanted
                    || result.missing
                    || result.problem.Length > 0
                    || result.owned != (wanted != 0)
                )
                    throw new InvalidDataException("星月夜安装状态校验失败。");
            }
            catch (Exception ex)
            {
                try
                {
                    foreach (string n in added)
                        File.Delete(Full(n));
                    foreach (var pair in moved)
                        File.Move(pair.Value, Full(pair.Key));
                }
                catch (Exception e)
                {
                    keep = true;
                    throw new IOException("还原未完成，请保留临时备份。\n" + stage + "\n" + e.Message);
                }
                throw new IOException("星月夜操作已取消。\n" + ex.Message);
            }
            finally
            {
                if (!keep)
                {
                    foreach (string f in temps)
                        try
                        {
                            File.Delete(f);
                        }
                        catch (IOException) { }
                        catch (UnauthorizedAccessException) { }
                    foreach (string f in moved.Values)
                        try
                        {
                            File.Delete(f);
                        }
                        catch (IOException) { }
                        catch (UnauthorizedAccessException) { }
                    Empty(stage);
                }
            }
            if (wanted != 2)
                Empty(Full(Art));
            if (wanted == 0)
            {
                Empty(Path.GetDirectoryName(Full(Art)));
                Empty(Full(Plugins + @"\starry_data"));
                Empty(Full(Plugins + @"\jc_resources"));
            }
        }
    }
}

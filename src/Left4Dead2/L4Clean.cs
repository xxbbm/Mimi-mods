using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

internal partial class Studio
{
    // The preview is the write allowlist. Only embedded names and files found in
    // mod directories can enter it. Never execute a third-party uninstall script.
    internal sealed class L4Clean
    {
        const string Original = "C1007187E05ED681173B1C44C043980EDF72DFCB2183AD90EC8E6D874D1B14E3";
        const string Exe = "left4dead2.exe",
            Addons = @"left4dead2\addons",
            Pack = ".usb-l4d2-2580",
            Old = ".dsh_l4d2_backup",
            Menu = ".mmsjdy-l4menu-3678945376";
        static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
        internal readonly string root;
        internal readonly List<string> items = new List<string>();
        internal readonly Dictionary<string, string> data = new Dictionary<string, string>(Names);
        internal readonly Dictionary<string, string> originals = new Dictionary<string, string>(Names);
        internal readonly HashSet<string> protect = new HashSet<string>(Names);
        readonly HashSet<string> folders = new HashSet<string>(Names);
        readonly Dictionary<string, string> existing = new Dictionary<string, string>(Names);
        internal long bytes,
            saved;
        internal int packs,
            workshop;
        internal bool patch,
            menu;
        internal string storage;
        readonly string tag;

        L4Clean(string dir)
        {
            root = Path.GetFullPath(dir).TrimEnd('\\');
            tag = DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            storage = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                @"MMSJDY\L4D2\" + tag
            );
        }

        static void Progress(BackgroundWorker w, int n, string msg)
        {
            if (w != null && w.WorkerReportsProgress)
                w.ReportProgress(n, msg);
        }

        static string Join(string dir, string n)
        {
            if (String.IsNullOrEmpty(n) || Path.IsPathRooted(n) || n.IndexOfAny(new[] { '/', '\0', ':' }) >= 0)
                throw new IOException("无效的文件名。");
            foreach (string p in n.Split('\\'))
                if (p.Length == 0 || p == "." || p == ".." || p.EndsWith(" ") || p.EndsWith("."))
                    throw new IOException("不安全的相对路径。\n" + n);
            string path = Path.GetFullPath(Path.Combine(dir, n));
            if (!path.StartsWith(dir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))
                throw new IOException("路径超出目标目录。");
            return path;
        }

        static void Safe(string dir, string n)
        {
            Join(dir, n);
            string path = dir;
            foreach (string p in n.Split('\\'))
            {
                path = Path.Combine(path, p);
                try
                {
                    if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("发现链接，清理已停止。\n" + path);
                }
                catch (FileNotFoundException)
                {
                    return;
                }
                catch (DirectoryNotFoundException)
                {
                    return;
                }
            }
        }

        static string Hash(string path)
        {
            if (Directory.Exists(path))
                throw new IOException("文件路径被目录占用。\n" + path);
            if (!File.Exists(path))
                return "-";
            using (var f = File.OpenRead(path))
            using (var h = SHA256.Create())
                return BitConverter.ToString(h.ComputeHash(f)).Replace("-", "");
        }

        string At(string n)
        {
            return Join(root, n);
        }

        string Current(string n)
        {
            Safe(root, n);
            string d;
            if (!existing.TryGetValue(n, out d))
            {
                d = Hash(At(n));
                existing.Add(n, d);
            }
            return d;
        }

        static bool Under(string n, string p)
        {
            return n.StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase);
        }

        static string Known(string n)
        {
            string h;
            string[] t;
            if (L4Mods.files.TryGetValue(n, out t))
                return t[3];
            if (L4Star.hashes.TryGetValue(n, out h) || L4Pack.files.TryGetValue(n, out h))
                return h;
            return "";
        }

        void FileEntry(string n)
        {
            if (Names.Equals(n, Addons + @"\readme.txt") || data.ContainsKey(n))
                return;
            var h = Current(n);
            if (h == "-")
                return;
            if (Names.Equals(n, Exe) && h != L4Pack.files[Exe])
                throw new IOException("未识别的游戏主程序，已停止清理。");
            long size = new FileInfo(At(n)).Length;
            bool known =
                Known(n) == h
                || n.StartsWith(@"left4dead2\media\l4d2_background0", StringComparison.OrdinalIgnoreCase)
                    && (h == L4Menu.Expected(1) || h == L4Menu.Expected(2));
            if (!known)
            {
                protect.Add(n);
                saved += size;
            }
            if (Under(n, Addons) && n.EndsWith(".vpk", StringComparison.OrdinalIgnoreCase))
            {
                packs++;
                if (Under(n, Addons + @"\workshop"))
                    workshop++;
            }
            if (L4Pack.files.ContainsKey(n))
                patch = true;
            items.Add(n);
            data.Add(n, h);
            bytes += size;
            for (string d = Path.GetDirectoryName(n); !String.IsNullOrEmpty(d); d = Path.GetDirectoryName(d))
            {
                if (
                    Names.Equals(d, "bin")
                    || Names.Equals(d, "left4dead2")
                    || Names.Equals(d, Addons)
                    || Names.Equals(d, @"left4dead2\bin")
                    || Names.Equals(d, @"left4dead2\media")
                    || Names.Equals(d, @"left4dead2\materials")
                )
                    break;
                folders.Add(d);
            }
        }

        void Tree(string n)
        {
            Safe(root, n);
            if (!Directory.Exists(At(n)))
            {
                if (File.Exists(At(n)))
                    throw new IOException("模组目录被同名文件占用。\n" + n);
                return;
            }
            if (!Names.Equals(n, Addons))
                folders.Add(n);
            foreach (string path in Directory.GetFileSystemEntries(At(n)))
            {
                string x = n + "\\" + Path.GetFileName(path);
                Safe(root, x);
                if (Directory.Exists(path))
                    Tree(x);
                else
                    FileEntry(x);
            }
        }

        void RestoreFrom(string dest, string src, string expected)
        {
            if (Current(dest) == expected)
                return;
            if (expected != "-" && (Current(src) != expected || !data.ContainsKey(src)))
                throw new IOException("原件不完整。\n" + src);
            FileEntry(dest);
            if (expected != "-")
                originals.Add(dest, src);
        }

        static bool IsPast(string n)
        {
            return Regex.IsMatch(n, @"^\.usb-l4d2-2580-restored-\d{17}$", RegexOptions.IgnoreCase);
        }

        void Patches()
        {
            var sources = new List<string>();
            Tree(Pack);
            Safe(root, Pack + @"\backup.txt");
            if (Directory.Exists(At(Pack)))
            {
                string manifest = At(Pack + @"\backup.txt");
                if (!File.Exists(manifest) || new FileInfo(manifest).Length > 65536)
                    throw new IOException("补丁备份记录缺失或异常，未改动游戏。");
                var seen = new HashSet<string>(Names);
                foreach (var line in File.ReadAllLines(manifest))
                {
                    var a = line.Split('|');
                    if (
                        a.Length != 2
                        || !L4Pack.files.ContainsKey(a[0])
                        || !seen.Add(a[0])
                        || Current(Pack + "\\" + a[0]) != a[1]
                    )
                        throw new IOException("补丁备份校验失败，未改动游戏。");
                    if (Names.Equals(a[0], Exe) && a[1] == Original)
                        sources.Add(Pack + "\\" + Exe);
                }
                if (seen.Count == 0)
                    throw new IOException("补丁备份清单为空。");
            }
            foreach (string p in Directory.GetDirectories(root))
            {
                string n = Path.GetFileName(p);
                if (n.StartsWith(".mmsjdy-clean-", StringComparison.OrdinalIgnoreCase))
                    throw new IOException("检测到上次未完成的清理，请保留此目录并检查恢复记录。\n" + p);
                if (IsPast(n))
                {
                    Tree(n);
                    sources.Add(n + "\\" + Exe);
                }
            }
            Tree(Old);
            if (Directory.Exists(At(Old)))
                foreach (string p in Directory.GetDirectories(At(Old)))
                {
                    string n = Path.GetFileName(p);
                    if (!Regex.IsMatch(n, @"^\d{8}-\d{6}$"))
                        continue;
                    sources.Add(Old + "\\" + n + "\\" + Exe);
                    sources.Add(Old + "\\" + n + @"\overwritten\" + Exe);
                }
            string exe = Current(Exe);
            if (exe != Original)
            {
                if (exe != L4Pack.files[Exe] && exe != "-")
                    throw new IOException(
                        "当前主程序与已知的原版和 L4N 均不匹配。请先在 Steam 验证游戏文件完整性，未改动任何文件。"
                    );
                string match = null;
                foreach (var n in sources)
                    if (Current(n) == Original)
                    {
                        match = n;
                        break;
                    }
                if (match == null)
                    throw new IOException(
                        "找不到校验通过的原版 left4dead2.exe。请先在 Steam 验证游戏文件完整性，再重试。未改动游戏。"
                    );
                RestoreFrom(Exe, match, Original);
            }
            foreach (var n in L4Pack.files.Keys)
                if (n != Exe)
                    FileEntry(n);
        }

        void Backgrounds()
        {
            Safe(root, Menu);
            Tree(Menu);
            var old = L4Menu.Read(root);
            for (int i = 1; i <= 5; i++)
            {
                string dest = L4Menu.Clip(i);
                string h = Current(dest);
                if (old == null)
                {
                    if (h == L4Menu.Expected(1) || h == L4Menu.Expected(2))
                        throw new IOException("缺少主界面原视频备份。请先在 Steam 验证游戏文件完整性。");
                }
                else
                {
                    if (old[i] == L4Menu.Expected(1) || old[i] == L4Menu.Expected(2))
                        throw new IOException("原视频备份中仍含替换视频，已停止清理。");
                    RestoreFrom(dest, L4Menu.Saved(i), old[i]);
                    menu = true;
                }
            }
        }

        internal static L4Clean Plan(string dir, BackgroundWorker w)
        {
            L4Pack.Validate(dir, true);
            var p = new L4Clean(dir);
            Progress(w, 4, "正在校验原版主程序、补丁备份和菜单视频…");
            p.Patches();
            p.Backgrounds();
            Progress(w, 22, "正在核对本地模组和创意工坊缓存…");
            p.Tree(Addons);
            Progress(w, 75, "正在检查插件、着色器和模组配置…");
            foreach (string n in L4Star.hashes.Keys)
                p.FileEntry(n);
            foreach (string n in L4Mods.files.Keys)
                p.FileEntry(n);
            foreach (
                string d in new[]
                {
                    @".mmsjdy-l4mods",
                    @"bin\neko",
                    @"left4dead2\neko",
                    @"left4dead2\materials\l4n",
                    @"reshade-shaders\Shaders\L4N",
                    @"left4dead2\ems\dynamic_light",
                    @"left4dead2\ems\survivor_legs",
                    @"left4dead2\ems\lxc\inspect_weapon",
                    @"left4dead2\ems\lxc\ads_base",
                }
            )
                p.Tree(d);
            foreach (
                string n in new[]
                {
                    ".mmsjdy-starry-m16.txt",
                    @"left4dead2\addonlist.txt",
                    @"left4dead2\ems\wabisuke\gads.cfg",
                    "left4dead2_d3d9.log",
                    "left4dead2.dxvk-cache",
                    "dxvk.conf",
                }
            )
                p.FileEntry(n);
            Progress(w, 100, "清理清单已就绪。");
            return p;
        }

        internal static string Size(long n)
        {
            return n >= 1073741824 ? (n / 1073741824.0).ToString("0.00") + " GB"
                : n >= 1048576 ? (n / 1048576.0).ToString("0.0") + " MB"
                : Math.Ceiling(n / 1024.0) + " KB";
        }

        internal string Run(bool all, BackgroundWorker w)
        {
            using (var gate = new Mutex(false, @"Local\MMSJDY_L4D2_ChooseMod"))
            {
                bool held = false;
                try
                {
                    try
                    {
                        held = gate.WaitOne(0);
                    }
                    catch (AbandonedMutexException)
                    {
                        held = true;
                    }
                    if (!held)
                        throw new IOException("其他窗口正在修改游戏，请稍后重试。");
                    return Commit(all, w);
                }
                finally
                {
                    if (held)
                        gate.ReleaseMutex();
                }
            }
        }

        static void MakeParent(string d)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(d));
        }

        static void Empty(string d)
        {
            if (
                Directory.Exists(d)
                && (File.GetAttributes(d) & FileAttributes.ReparsePoint) == 0
                && Directory.GetFileSystemEntries(d).Length == 0
            )
                Directory.Delete(d, false);
        }

        static void Verify(string path, string h)
        {
            if (Hash(path) != h)
                throw new IOException("文件已变化，请重新扫描。\n" + path);
        }

        static void SafeBase(string path)
        {
            string drive = Path.GetPathRoot(path);
            Safe(drive, path.Substring(drive.Length));
        }

        void Save(bool all, BackgroundWorker w)
        {
            storage = Path.GetFullPath(storage);
            if (Names.Equals(storage, root) || Under(storage, root) || Under(root, storage))
                throw new IOException("请在游戏目录之外保留备份。");
            SafeBase(storage);
            if (Directory.Exists(storage) || File.Exists(storage))
                throw new IOException("备份位置已被使用，请重新扫描。");
            Directory.CreateDirectory(storage);
            SafeBase(storage);
            var lines = new List<string>();
            lines.Add("游戏目录  " + root);
            int i = 0;
            foreach (string n in items)
            {
                i++;
                if (!all && !protect.Contains(n))
                    continue;
                Safe(root, n);
                Safe(storage, n);
                string dest = Join(storage, n);
                MakeParent(dest);
                Safe(storage, n);
                File.Copy(At(n), dest, false);
                Verify(dest, data[n]);
                lines.Add(data[n] + "  " + n);
                if (i % 20 == 0)
                    Progress(w, 5 + 25 * i / items.Count, "正在备份并核对移出的文件…");
            }
            File.WriteAllLines(Join(storage, "清理清单.txt"), lines, Encoding.UTF8);
        }

        string Commit(bool all, BackgroundWorker w)
        {
            L4Pack.Validate(root, true);
            if (items.Count == 0)
                return "未发现需要清理的模组或补丁。";
            var moved = new Dictionary<string, string>(Names);
            var inserted = new List<string>();
            var stage = At(".mmsjdy-clean-" + tag);
            var note = Join(stage, "recovery.txt");
            bool archive = all || protect.Count != 0;
            Progress(w, 2, "正在复核清单并备份文件…");
            if (archive)
                Save(all, w);
            L4Pack.Validate(root, true);
            Safe(root, Path.GetFileName(stage));
            if (Directory.Exists(stage) || File.Exists(stage))
                throw new IOException("暂存目录已被占用。");
            Directory.CreateDirectory(stage);
            var log = new List<string>();
            log.Add("清理前的文件位置  " + root);
            for (int i = 0; i < items.Count; i++)
                log.Add("f" + i + "|" + data[items[i]] + "|" + items[i]);
            foreach (var x in originals)
                log.Add("restore|" + x.Key + "|" + x.Value);
            try
            {
                Safe(root, Path.GetFileName(stage));
                File.WriteAllLines(note, log, Encoding.UTF8);
                for (int i = 0; i < items.Count; i++)
                {
                    var n = items[i];
                    Safe(root, n);
                    if (i % 16 == 0)
                        Progress(
                            w,
                            31 + i * 55 / items.Count,
                            "正在移出并校验文件  " + (i + 1) + " / " + items.Count
                        );
                    var path = Join(stage, "f" + i);
                    File.Move(At(n), path);
                    moved.Add(n, path);
                    Verify(path, data[n]);
                }
                Progress(w, 88, "正在还原游戏主程序和主界面…");
                foreach (var x in originals)
                {
                    Safe(root, x.Key);
                    MakeParent(At(x.Key));
                    Safe(root, x.Key);
                    File.Copy(moved[x.Value], At(x.Key), false);
                    inserted.Add(x.Key);
                    Verify(At(x.Key), data[x.Value]);
                }
                L4Pack.Validate(root, true);
                Safe(root, Exe);
                Verify(At(Exe), Original);
                foreach (string n in items)
                {
                    Safe(root, n);
                    if (!originals.ContainsKey(n))
                        Verify(At(n), "-");
                }
                foreach (var entry in existing)
                {
                    if (data.ContainsKey(entry.Key) || originals.ContainsKey(entry.Key))
                        continue;
                    Safe(root, entry.Key);
                    Verify(At(entry.Key), entry.Value);
                }
                VerifyEmpty(Addons);
                foreach (string d in new[] { @"bin\neko", @"left4dead2\neko", Pack, Old, Menu, ".mmsjdy-l4mods" })
                    VerifyEmpty(d);
            }
            catch (Exception e)
            {
                Progress(w, 90, "清理未完成，正在回滚…");
                var failures = new List<string>();
                for (int j = inserted.Count - 1; j >= 0; j--)
                {
                    string n = inserted[j];
                    try
                    {
                        Safe(root, n);
                        Verify(At(n), data[originals[n]]);
                        File.Delete(At(n));
                    }
                    catch (Exception problem)
                    {
                        failures.Add(problem.Message);
                    }
                }
                foreach (var x in moved)
                {
                    try
                    {
                        Safe(root, x.Key);
                        Safe(root, Path.GetFileName(stage) + "\\" + Path.GetFileName(x.Value));
                        File.Move(x.Value, At(x.Key));
                    }
                    catch (Exception problem)
                    {
                        failures.Add(problem.Message);
                    }
                }
                if (failures.Count > 0)
                    throw new IOException("回滚未完成，请保留暂存文件。\n" + stage + "\n" + failures[0]);
                try
                {
                    File.Delete(note);
                    Empty(stage);
                }
                catch { }
                throw new IOException(
                    "已撤销本次清理。\n" + e.Message + (archive ? "\n备份保留在 " + storage : "")
                );
            }
            Progress(w, 96, "原件已校验，正在清除暂存文件…");
            int pending = 0;
            foreach (var x in moved)
            {
                try
                {
                    Safe(root, Path.GetFileName(stage) + "\\" + Path.GetFileName(x.Value));
                    File.Delete(x.Value);
                }
                catch
                {
                    pending++;
                }
            }
            if (pending == 0)
                try
                {
                    File.Delete(note);
                    Empty(stage);
                }
                catch
                {
                    pending++;
                }
            var dirs = new List<string>(folders);
            dirs.Sort(Names);
            dirs.Reverse();
            foreach (var n in dirs)
                try
                {
                    Safe(root, n);
                    Empty(At(n));
                }
                catch { }
            string result =
                "已移出 "
                + packs
                + " 个 VPK"
                + (patch ? "，已还原稳定性补丁" : "")
                + (menu ? "，已还原主界面" : "")
                + "。";
            if (archive)
                result += "\n" + (all ? "完整备份" : "原有备份和其他文件") + "保存在\n" + storage;
            if (pending != 0)
                result += "\n有暂存文件被占用，已保留在\n" + stage;
            return result;
        }

        void VerifyEmpty(string dir)
        {
            Safe(root, dir);
            if (!Directory.Exists(At(dir)))
                return;
            foreach (string f in Directory.GetFileSystemEntries(At(dir)))
            {
                string n = dir + "\\" + Path.GetFileName(f);
                if (Names.Equals(n, Addons + @"\readme.txt"))
                    continue;
                Safe(root, n);
                if (Directory.Exists(f))
                    VerifyEmpty(n);
                else
                    throw new IOException("清理期间发现新增文件，已停止操作。\n" + n);
            }
        }
    }
}

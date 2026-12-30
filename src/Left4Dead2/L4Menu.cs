using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;

internal partial class Studio
{
    // 1 = authored soundtrack, 2 = no embedded audio. Only the numbered menu movies change.
    internal sealed class L4Menu
    {
        const string Base = @".mmsjdy-l4menu-3678945376",
            Record = Base + @"\original.txt";
        const string Audio = "8A929202F0CBB04B08A0DE6B8F0B3026C4042D9F6DC6E4CE2CF48A09A7D28295";
        const string Silent = "D2A4E0020647AD335E613C9D76AC27C01AE19632A94E5AF69269256CF01CF4D6";

        internal static string Clip(int i)
        {
            return @"left4dead2\media\l4d2_background0" + i + ".bik";
        }

        internal static string Saved(int i)
        {
            return Base + @"\old" + i + ".bik";
        }

        internal static string Expected(int v)
        {
            return v == 1 ? Audio : Silent;
        }

        static string Join(string d, string n)
        {
            return Path.Combine(d, n);
        }

        static string Hash(string file)
        {
            if (Directory.Exists(file))
                throw new IOException("同名路径已是文件夹。\n" + file);
            if (!File.Exists(file))
                return "-";
            using (var s = File.OpenRead(file))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "");
        }

        internal static string[] Read(string root)
        {
            L4Pack.Guard(root, Record);
            if (!Directory.Exists(Join(root, Base)))
            {
                if (File.Exists(Join(root, Base)))
                    throw new IOException("备份路径已被占用。");
                return null;
            }
            string f = Join(root, Record);
            if (!File.Exists(f) || new FileInfo(f).Length > 1024)
                throw new IOException("主界面备份记录不完整，已停止变更。");
            var lines = File.ReadAllLines(f);
            if (lines.Length != 6 || lines[0] != "1" && lines[0] != "2")
                throw new IOException("主界面备份记录无法识别。");
            for (int i = 1; i <= 5; i++)
            {
                L4Pack.Guard(root, Saved(i));
                if (Hash(Join(root, Saved(i))) != lines[i])
                    throw new IOException("主界面原视频备份未通过校验。\n" + Saved(i));
            }
            return lines;
        }

        static string[] Current(string root, string[] orig)
        {
            var result = new string[6];
            for (int i = 1; i <= 5; i++)
            {
                string n = Clip(i);
                L4Pack.Guard(root, n);
                result[i] = Hash(Join(root, n));
                if (
                    orig != null
                    && result[i] != "-"
                    && result[i] != Expected(int.Parse(orig[0]))
                    && result[i] != orig[i]
                )
                    throw new IOException("主界面视频已被其他程序修改，已保留当前文件和备份。\n" + n);
            }
            return result;
        }

        internal static string[] State(string root)
        {
            try
            {
                string[] orig = Read(root);
                if (orig == null)
                    return new[] { "0", "0", "自动备份 5 个背景视频。静音版只保留游戏原有音乐。" };
                var live = Current(root, orig);
                bool repair = false;
                for (int i = 1; i <= 5; i++)
                    if (live[i] != Expected(int.Parse(orig[0])))
                        repair = true;
                return new[]
                {
                    orig[0],
                    repair ? "1" : "0",
                    (orig[0] == "1" ? "有声版" : "静音版")
                        + (repair ? " · 可以修复" : " · 已安装，卸载可还原原背景。"),
                };
            }
            catch (Exception e)
            {
                return new[] { "-1", "0", e.Message };
            }
        }

        static void Empty(string dir)
        {
            try
            {
                if (Directory.Exists(dir) && Directory.GetFileSystemEntries(dir).Length == 0)
                    Directory.Delete(dir);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        static void Clean(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        internal static void Change(string root, int wanted)
        {
            if (wanted < 0 || wanted > 2)
                throw new ArgumentOutOfRangeException();
            L4Pack.Validate(root, true);
            using (var mutex = new Mutex(false, @"Local\MMSJDY_L4D2_ChooseMod"))
            {
                bool held = false;
                try
                {
                    try
                    {
                        held = mutex.WaitOne(0);
                    }
                    catch (AbandonedMutexException)
                    {
                        held = true;
                    }
                    if (!held)
                        throw new IOException("另一个安装窗口正在处理模组，请稍后重新校验。");
                    if (wanted != 0) ManagedGames.Remember(root,true);
                    Commit(root, wanted);
                }
                finally
                {
                    if (held)
                        mutex.ReleaseMutex();
                }
            }
        }

        static void Commit(string root, int wanted)
        {
            var orig = Read(root);
            if (orig == null && wanted == 0)
                throw new IOException("未找到此安装器的主界面备份。");
            var live = Current(root, orig);
            string stage = Join(root, ".mmsjdy-menu-task-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            var saved = new List<string>();
            var inserted = new List<string>();
            var moved = new List<int>();
            bool keep = false,
                removed = false,
                oldRecord = false,
                putRecord = false;
            string record = Join(root, Record),
                dir = Join(root, Base);
            try
            {
                var manifest = new string[6];
                manifest[0] = wanted.ToString();
                for (int i = 1; i <= 5; i++)
                {
                    manifest[i] = orig == null ? live[i] : orig[i];
                    string path = Join(stage, "next" + i);
                    if (wanted == 0)
                    {
                        if (manifest[i] != "-")
                            File.Copy(Join(root, Saved(i)), path);
                    }
                    else if (i == 1)
                    {
                        using (
                            var input = PackWindow.Resource(
                                Assembly.GetExecutingAssembly(),
                                wanted == 1 ? "Menu.Audio" : "Menu.Silent"
                            )
                        )
                        using (var output = File.Open(path, FileMode.CreateNew, FileAccess.Write))
                            input.CopyTo(output);
                    }
                    else
                        File.Copy(Join(stage, "next1"), path);
                    if (Hash(path) != (wanted == 0 ? manifest[i] : Expected(wanted)))
                        throw wanted != 0 && i == 1 ? (Exception)PackWindow.PackError() : new IOException("主界面安装文件校验失败。");
                }
                if (wanted != 0)
                    File.WriteAllLines(Join(stage, "next.txt"), manifest);
                if (orig == null)
                {
                    Directory.CreateDirectory(dir);
                    for (int i = 1; i <= 5; i++)
                        if (live[i] != "-")
                        {
                            string dest = Join(root, Saved(i));
                            L4Pack.Guard(root, Saved(i));
                            File.Copy(Join(root, Clip(i)), dest);
                            saved.Add(dest);
                            if (Hash(dest) != live[i])
                                throw new IOException("原始主界面备份校验失败。");
                        }
                }
                L4Pack.Validate(root, true);
                L4Pack.Guard(root, Record);
                if (orig != null)
                {
                    File.Move(record, Join(stage, "previous.txt"));
                    oldRecord = true;
                }
                if (wanted != 0)
                {
                    File.Move(Join(stage, "next.txt"), record);
                    putRecord = true;
                }
                for (int i = 1; i <= 5; i++)
                {
                    string n = Clip(i),
                        dest = Join(root, n),
                        next = Join(stage, "next" + i);
                    L4Pack.Guard(root, n);
                    if (Hash(dest) != live[i])
                        throw new IOException("主界面文件发生变化，已停止写入。");
                    if (live[i] != "-")
                    {
                        File.Move(dest, Join(stage, "current" + i));
                        moved.Add(i);
                    }
                    if (File.Exists(next))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        File.Move(next, dest);
                        inserted.Add(dest);
                    }
                    if (Hash(dest) != (wanted == 0 ? orig[i] : Expected(wanted)))
                        throw new IOException("主界面视频校验失败。");
                }
                if (wanted == 0)
                {
                    Directory.Move(dir, Join(stage, "restored"));
                    removed = true;
                }
                else if (Read(root)[0] != wanted.ToString())
                    throw new IOException("主界面安装记录有误。");
            }
            catch (Exception e)
            {
                try
                {
                    if (removed)
                        Directory.Move(Join(stage, "restored"), dir);
                    foreach (string file in inserted)
                        File.Delete(file);
                    foreach (int i in moved)
                        File.Move(Join(stage, "current" + i), Join(root, Clip(i)));
                    if (putRecord)
                        File.Delete(record);
                    if (oldRecord)
                        File.Move(Join(stage, "previous.txt"), record);
                    if (orig == null)
                    {
                        foreach (string file in saved)
                            Clean(file);
                        Empty(dir);
                    }
                }
                catch (Exception failure)
                {
                    keep = true;
                    throw new IOException(
                        "回滚未完成，请保留下列备份。\n" + stage + "\n" + dir + "\n" + failure.Message
                    );
                }
                throw new IOException("已撤销主界面操作。\n" + e.Message);
            }
            finally
            {
                if (!keep)
                {
                    for (int i = 1; i <= 5; i++)
                    {
                        Clean(Join(stage, "next" + i));
                        Clean(Join(stage, "current" + i));
                        if (removed)
                            Clean(Join(stage, @"restored\old" + i + ".bik"));
                    }
                    Clean(Join(stage, "next.txt"));
                    Clean(Join(stage, "previous.txt"));
                    if (removed)
                        Empty(Join(stage, "restored"));
                    Empty(stage);
                }
            }
        }
    }
}

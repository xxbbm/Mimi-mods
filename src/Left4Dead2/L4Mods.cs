using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

internal partial class Studio
{
    internal sealed class L4Mods
    {
        internal const string Flat = "3860967510",
            Car = "3259412196",
            Hq = "2624992654";
        internal static readonly string[] Covered =
            "3096352935 3462258852 3259412196 3860967510 3394272978 3211797530 3309408611 2870198980 3474220495 3845940074 3257727778 3706572651 3850032508 2822464525 3135706581 2908694694".Split(
                ' '
            );

        internal static bool Covers(string id)
        {
            return Array.IndexOf(Covered, id) >= 0;
        }

        static readonly long payloadStart;
        internal const string Generic = "3673055436",
            Animated = "3576501343";
        internal const string Inspect = "3566800973",
            Quick = "3404846348",
            Bot = "3407095274";

        // The bot add-on needs Quick. A failed batch is undone in reverse,
        // so restoring the main add-on will also precede restoring the bot.
        internal static IEnumerable<string> RemovalOrder(IEnumerable<string> ids)
        {
            return ids.OrderBy(id => id == Bot ? 0 : id == Quick ? 2 : 1);
        }

        const string Addons = @"left4dead2\addons\",
            Receipts = @".mmsjdy-l4mods\";
        static readonly Dictionary<string, string[]> meta = new Dictionary<string, string[]>();
        internal static readonly Dictionary<string, string[]> files = new Dictionary<string, string[]>(
            StringComparer.OrdinalIgnoreCase
        );
        static readonly Dictionary<string, List<string>> components = new Dictionary<string, List<string>>();
        static readonly Dictionary<string, List<string>> sets = new Dictionary<string, List<string>>();
        internal static readonly List<string> order = new List<string>();
        readonly string root;
        readonly Dictionary<string, string> cache = new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase
        );

        static Stream Resource(string name)
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        }

        static L4Mods()
        {
            long offset = 0;
            using (var r = new StreamReader(Resource("Mods.Index"), Encoding.UTF8))
            {
                string line;
                while ((line = r.ReadLine()) != null)
                {
                    var t = line.Split('|');
                    string id = t[1];
                    UInt64 num;
                    if (!UInt64.TryParse(id, out num) || num.ToString() != id)
                        throw new InvalidDataException("工坊编号错误。");
                    if (t[0] == "M" && t.Length == 10)
                    {
                        meta.Add(id, t);
                        order.Add(id);
                        continue;
                    }
                    if (
                        t[0] != "F"
                        || t.Length != 7
                        || t[3].Length != 64
                        || long.Parse(t[5]) != offset
                        || int.Parse(t[6]) < 1
                        || int.Parse(t[4]) < 1
                    )
                        throw new InvalidDataException("资源清单格式错误。");
                    offset += int.Parse(t[6]);
                    string n = t[2];
                    bool good =
                        id == Flat
                            ? n == @"bin\neko\plugins\Kanouaya_Skin.dll"
                                || n == @"bin\neko\plugins\kanouaya_flatline\audio\kanouaya_flatline_sfx.ksfx"
                                || n == @"bin\neko\plugins\kanouaya_flatline\renderer\kanouaya_flatline_pbr.kmat"
                                || n == Addons + "kanouaya_flatline_toptier.vpk"
                            : n == Addons + "mmsjdy_" + id + ".vpk"
                                || id == Generic
                                    && (
                                        n == Addons + "freeaim.dll"
                                            && t[3]
                                                == "4A61566B92C74569B02969661E44A64B56F2D201D814E5D0CCF3EE8EC394A665"
                                        || n == Addons + "freeaim.vdf"
                                            && t[3]
                                                == "2D7825EE2E759A340464ECBF50706700E4B0BDBE92BB8CCC28505690BD8B5C14"
                                    );
                    if (!good)
                        throw new InvalidDataException("安装文件名不在清单中。");
                    files.Add(n, t);
                    if (!components.ContainsKey(id))
                        components[id] = new List<string>();
                    components[id].Add(n);
                }
            }
            if (order.Count != 91 || files.Count != 110)
                throw new InvalidDataException("工坊清单不完整。");
            payloadStart = PackWindow.WorkshopOffset;
            payloadLength = offset;
            foreach (string id in order)
            {
                var set = new List<string>();
                foreach (string p in meta[id][8].Split(','))
                    set.AddRange(components[p]);
                sets.Add(id, set);
            }
        }

        static readonly long payloadLength;

        internal static void ValidatePayload()
        {
            long offset = payloadLength;
            using (var s = PackWindow.OpenPack(Assembly.GetExecutingAssembly().Location))
            using (var tail = new BinaryReader(s))
            {
                s.Seek(-24, SeekOrigin.End);
                if (tail.ReadInt64() != payloadStart)
                    throw PackWindow.PackError();
                if (
                    payloadStart < 4096
                    || s.Length + PackWindow.Origin(s) - payloadStart - 24 != offset
                    || tail.ReadInt64() != offset
                    || tail.ReadInt64() != 0x4D4D534A44594C34L
                    || order.Count != 91
                    || files.Count != 110
                )
                    throw PackWindow.PackError();
            }
        }

        internal L4Mods(string dir)
        {
            root = dir;
        }

        internal static string[] Info(string id)
        {
            return meta[id];
        }

        internal static List<string> Vpks(string dir)
        {
            var result = new List<string>();
            var ops = new L4Mods(dir);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var bases = new List<string>();
            for (int pass = 0; pass < 2; pass++)
                foreach (var id in order)
                {
                    if ((meta[id][2] == "8") != (pass == 0))
                        continue;
                    var own = ops.Read(id);
                    if (own == null)
                        continue;
                    foreach (string n in sets[id])
                    {
                        if (!own.Contains(n) || !n.EndsWith(".vpk") || !File.Exists(ops.At(n)) || !seen.Add(n))
                            continue;
                        (files[n][1] == id ? result : bases).Add(Path.GetFileName(n));
                    }
                }
            const string starName = "codm星月夜替换m16.vpk";
            if (File.Exists(ops.At(".mmsjdy-starry-m16.txt")) && File.Exists(ops.At(Addons + starName)))
                result.Add(starName);
            result.AddRange(bases);
            return result;
        }

        static string Record(string id)
        {
            return Receipts + id + ".txt";
        }

        string At(string n)
        {
            return Path.Combine(root, n);
        }

        static string Hash(string path)
        {
            using (var f = File.OpenRead(path))
            using (var h = SHA256.Create())
                return BitConverter.ToString(h.ComputeHash(f)).Replace("-", "");
        }

        string Digest(string n)
        {
            string d;
            if (!cache.TryGetValue(n, out d))
            {
                L4Pack.Guard(root, n);
                if (Directory.Exists(At(n)))
                    throw new IOException("同名路径已是文件夹。\n" + n);
                d = File.Exists(At(n)) ? Hash(At(n)) : "-";
                cache.Add(n, d);
            }
            return d;
        }

        static string Signature(string n)
        {
            return files[n][3] + "|" + n;
        }

        internal HashSet<string> Read(string id)
        {
            string n = Record(id);
            L4Pack.Guard(root, n);
            if (!File.Exists(At(n)))
                return null;
            var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (new FileInfo(At(n)).Length > 16384)
                throw new InvalidDataException("安装记录长度异常。");
            var lines = File.ReadAllLines(At(n));
            string error = "安装记录不匹配，已保留原文件。\n" + n;
            if (lines.Length != sets[id].Count + 1 || lines[0] != "USB-L4-1|" + id)
                throw new InvalidDataException(error);
            int i = 1;
            foreach (string name in sets[id])
            {
                string sig = Signature(name),
                    line = lines[i++];
                if (line == "own|" + sig)
                    result.Add(name);
                else if (line != "use|" + sig)
                    throw new InvalidDataException(error);
            }
            return result;
        }

        static string[] MakeRecord(string id, HashSet<string> own)
        {
            var text = new List<string>();
            text.Add("USB-L4-1|" + id);
            foreach (string n in sets[id])
                text.Add((own.Contains(n) ? "own|" : "use|") + Signature(n));
            return text.ToArray();
        }

        bool SharedByAnother(string id, string n)
        {
            foreach (string other in order)
            {
                if (id == other || !sets[other].Contains(n))
                    continue;
                var got = Read(other);
                if (got != null && got.Contains(n))
                    return true;
            }
            return false;
        }

        string Outside(string id)
        {
            foreach (string part in new[] { Addons + id + ".vpk", Addons + @"workshop\" + id + ".vpk" })
            {
                L4Pack.Guard(root, part);
                if (File.Exists(At(part)))
                    return part;
            }
            return "";
        }

        bool Exists(string id)
        {
            if (File.Exists(At(Record(id))) || Outside(id) != "")
                return true;
            foreach (string n in components[id])
                if (n.EndsWith(".vpk") && File.Exists(At(n)))
                    return true;
            return false;
        }

        internal static void CheckStar(string dir)
        {
            var check = new L4Mods(dir);
            if (check.Exists(Hq))
                throw new IOException("请先卸载原版 HQ 枪械整包。");
            if (check.Exists(Car))
                throw new IOException("M16 已使用 C.A.R 灭世者，请先卸载该模组。");
        }

        string Blocked(string id, bool star, bool ready)
        {
            if (id == Hq)
            {
                if (star)
                    return "M16 已使用星月夜，请在一键安装中切换枪械方案。";
                foreach (string x in Covered)
                    if (Exists(x))
                        return "已有「" + meta[x][4] + "」等单件枪皮，请在一键安装中切换枪械方案。";
            }
            if (Covers(id) && Exists(Hq))
                return "请先卸载原版 HQ 枪械整包，或在一键安装中切换枪械方案。";
            if (id == "3011835566" && Exists("2530625461") || id == "2530625461" && Exists("3011835566"))
                return "Kokomi 菜单和手臂长度滑块共用 Esc 菜单，请先卸载另一项。";
            if (id == Bot && !Exists(Quick))
                return "请先安装「肾上腺素快速救援」。";
            if (id == Animated && Exists(Inspect))
                return "动画开镜自带检视，请先卸载独立主动检视。";
            if (id == Inspect && Exists(Animated))
                return "当前动画开镜已带检视，请先卸载动画开镜。";
            if (id == Car && star)
                return "M16 已使用星月夜，请先卸载星月夜。";
            if (id == Animated && File.Exists(At(Addons + "freeaim.vdf")))
                return "请先卸载通用开镜或原有的 Freeaim 插件。";
            if ((id == Generic || id == Animated) && Exists(id == Generic ? Animated : Generic))
                return "请先卸载另一种开镜方式，再安装此版本。";
            if (id == Flat)
            {
                if (!ready)
                    return "请先到「稳定性补丁」安装 L4N。";
                foreach (
                    string n in new[]
                    {
                        @"bin\neko\plugins\kanouaya_flatline.dll",
                        @"bin\neko\plugins\flatline_evo.dll",
                        Addons + "flatline_toptier_ak47.vpk",
                    }
                )
                    if (File.Exists(At(n)))
                        return "已发现旧版平行步枪，请先用原工具移除。\n" + n;
            }
            foreach (string other in order)
            {
                if (id == other)
                    continue;
                bool fire =
                    id == "3850032508" && other == "342871992" || id == "342871992" && other == "3850032508";
                if ((fire || meta[other][3] == meta[id][3]) && Exists(other))
                {
                    return (
                            fire ? "火焰粒子重复。"
                            : meta[id][3] == "治疗动作" ? "已有其他治疗动作。"
                            : "同一武器已有替换。"
                        )
                        + "请先卸载「"
                        + meta[other][4]
                        + "」。";
                }
            }
            return "";
        }

        // 0 install, 1 installed, 2 repair, 3 foreign, 4 incompatible, 5 needs attention.
        internal string[] Status(string id, bool star, bool ready)
        {
            try
            {
                var own = Read(id);
                bool missing = false;
                if (own == null && Outside(id) != "")
                    return new[] { "3", "已有同编号工坊文件，请从原来源管理。" };
                foreach (string n in sets[id])
                {
                    var t = files[n];
                    var current = Digest(n);
                    if (current == "-")
                    {
                        string ext = t[1] != id ? Outside(t[1]) : "";
                        if (ext.Length > 0 && Digest(ext) != t[3])
                            return new[] { "5", "已有不同版本的配套文件，已保留。\n" + ext };
                        if (ext == "" || own != null && own.Contains(n))
                            missing = true;
                        continue;
                    }
                    if (current != t[3])
                        return new[] { "5", "文件已变化，已停止改动以保护原文件。\n" + n };
                    if (own == null && t[1] == id && (id != Flat || !n.EndsWith(".dll")))
                        return new[] { "3", "已有相同的模组文件，未由本安装器管理。\n" + n };
                }
                if (own != null)
                {
                    if (missing)
                        return new[] { "2", "部分文件缺失，可以修复或卸载。" };
                    return new[]
                    {
                        "1",
                        id == Flat && !ready ? "文件已安装，请恢复 L4N 后再使用。" : "安装记录和文件校验一致。",
                    };
                }
                var block = Blocked(id, star, ready);
                return block.Length == 0 ? new[] { "0", "" } : new[] { "4", block };
            }
            catch (Exception e)
            {
                return new[] { "5", e.Message };
            }
        }

        static void Unpack(Stream archive, string n, string dest)
        {
            var t = files[n];
            archive.Position = payloadStart - PackWindow.Origin(archive) + long.Parse(t[5]);
            long left = long.Parse(t[4]);
            using (var inf = new DeflateStream(archive, CompressionMode.Decompress, true))
            using (var output = File.Open(dest, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                byte[] bytes = new byte[131072];
                int count;
                while ((count = inf.Read(bytes, 0, bytes.Length)) > 0)
                {
                    left -= count;
                    if (left < 0)
                        throw PackWindow.PackError();
                    output.Write(bytes, 0, count);
                }
                output.Flush(true);
            }
            if (left != 0 || Hash(dest) != t[3])
                throw PackWindow.PackError();
        }

        internal static void Change(string root, string id, bool install)
        {
            L4Pack.Validate(root, true);
            if (!meta.ContainsKey(id))
                throw new ArgumentException("模组编号无效。");
            using (var mutex = new System.Threading.Mutex(false, @"Local\MMSJDY_L4D2_ChooseMod"))
            {
                bool held = false;
                try
                {
                    try
                    {
                        held = mutex.WaitOne(0);
                    }
                    catch (System.Threading.AbandonedMutexException)
                    {
                        held = true;
                    }
                    if (!held)
                        throw new IOException("另一个安装窗口正在处理模组，请稍后重新校验。");
                    Run(root, id, install);
                }
                finally
                {
                    if (held)
                        mutex.ReleaseMutex();
                }
            }
        }

        static void Run(string root, string id, bool install)
        {
            var ops = new L4Mods(root);
            if (!install && id == Quick && ops.Exists(Bot))
                throw new IOException("请先卸载快速救援的机器人扩展。");
            var star = id == Car || id == Hq ? new L4Star(root) : null;
            bool starPresent = star != null && (star.version > 0 || star.problem.Length > 0);
            bool ready = id != Flat || L4Pack.HasNeko(root);
            var status = ops.Status(id, starPresent, ready);
            if (
                install && (status[0] != "0" && status[0] != "2")
                || !install && (status[0] != "1" && status[0] != "2")
            )
                throw new IOException("状态已变化，请重新校验。\n" + status[1]);
            if (install)
            {
                string why = ops.Blocked(id, starPresent, ready);
                if (why != "")
                    throw new IOException(why);
            }
            if (install) ManagedGames.Remember(root,true);
            ops.Commit(id, install);
        }

        void Commit(string id, bool install)
        {
            var current = Read(id);
            var owned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var add = new List<string>();
            var remove = new List<string>();
            string record = Record(id);
            string recordHash = Digest(record);
            foreach (var n in sets[id])
            {
                string d = Digest(n);
                bool another = SharedByAnother(id, n);
                bool mine = current != null && current.Contains(n);
                if (install)
                {
                    if (d == "-")
                    {
                        string ext = files[n][1] != id ? Outside(files[n][1]) : "";
                        if (ext != "" && Digest(ext) == files[n][3] && !mine)
                            continue;
                        add.Add(n);
                        owned.Add(n);
                    }
                    else if (mine || another)
                        owned.Add(n);
                }
                else if (mine && !another && d != "-")
                    remove.Add(n);
            }
            string stage = At(".mmsjdy-task-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            var temps = new List<string>();
            var placed = new List<string>();
            var backup = new Dictionary<string, string>();
            bool keep = false;
            try
            {
                if (install)
                {
                    using (var source = PackWindow.OpenPack(Assembly.GetExecutingAssembly().Location))
                    {
                        foreach (var n in add)
                        {
                            string path = Path.Combine(stage, "n" + temps.Count);
                            temps.Add(path);
                            Unpack(source, n, path);
                        }
                    }
                    string receipt = Path.Combine(stage, "new.txt");
                    temps.Add(receipt);
                    File.WriteAllLines(receipt, MakeRecord(id, owned), Encoding.UTF8);
                    add.Add(record);
                }
                if (current != null)
                    remove.Add(record);
                L4Pack.Validate(root, true);
                foreach (string n in remove)
                {
                    L4Pack.Guard(root, n);
                    if (Hash(At(n)) != (n == record ? recordHash : files[n][3]))
                        throw new IOException("文件已变化，请重新校验。\n" + n);
                    string old = Path.Combine(stage, "b" + backup.Count);
                    File.Move(At(n), old);
                    backup.Add(n, old);
                }
                for (int i = 0; i < add.Count; i++)
                {
                    string n = add[i];
                    L4Pack.Guard(root, n);
                    Directory.CreateDirectory(Path.GetDirectoryName(At(n)));
                    File.Move(temps[i], At(n));
                    placed.Add(n);
                }
                if (install)
                {
                    if (new L4Mods(root).Status(id, false, true)[0] != "1")
                        throw new InvalidDataException("安装后文件校验未通过。");
                }
                else
                    foreach (string n in remove)
                        if (File.Exists(At(n)))
                            throw new IOException("卸载后文件仍存在。");
            }
            catch (Exception ex)
            {
                try
                {
                    foreach (string n in placed)
                        File.Delete(At(n));
                    foreach (var p in backup)
                        File.Move(p.Value, At(p.Key));
                }
                catch (Exception e)
                {
                    keep = true;
                    throw new IOException("未能完成回滚，请保留备份。\n" + stage + "\n" + e.Message);
                }
                throw new IOException("已撤销本次操作。\n" + ex.Message);
            }
            finally
            {
                if (!keep)
                {
                    foreach (string path in temps)
                        Clean(path);
                    foreach (string path in backup.Values)
                        Clean(path);
                    Empty(stage);
                }
            }
            if (!install)
            {
                Empty(At(Receipts));
                if (id == Flat)
                {
                    string path = At(@"bin\neko\plugins\kanouaya_flatline");
                    Empty(Path.Combine(path, "audio"));
                    Empty(Path.Combine(path, "renderer"));
                    Empty(path);
                }
            }
        }

        static void Clean(string f)
        {
            try
            {
                File.Delete(f);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        static void Empty(string p)
        {
            try
            {
                if (Directory.Exists(p) && Directory.GetFileSystemEntries(p).Length == 0)
                    Directory.Delete(p);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

internal partial class Studio
{
    // Valve reads top to bottom. Keep other users' entries and flags in their original order.
    internal sealed class L4Order
    {
        const string Name = @"left4dead2\addonlist.txt";
        static readonly Regex row = new Regex("^\\s*\"([^\"]+)\"\\s+\"([01])\"\\s*(?://.*)?$");

        internal static Encoding Codec(byte[] bytes)
        {
            if (bytes.Length >= 2 && bytes[0] == 255 && bytes[1] == 254)
                return Encoding.Unicode;
            if (bytes.Length >= 2 && bytes[0] == 254 && bytes[1] == 255)
                return Encoding.BigEndianUnicode;
            try
            {
                var enc = new UTF8Encoding(false, true);
                enc.GetString(bytes);
                return enc;
            }
            catch (DecoderFallbackException)
            {
                return Encoding.GetEncoding(
                    936,
                    EncoderFallback.ExceptionFallback,
                    DecoderFallback.ExceptionFallback
                );
            }
        }

        static bool Same(byte[] x, byte[] y)
        {
            if (x.Length != y.Length)
                return false;
            for (int i = 0; i < x.Length; i++)
                if (x[i] != y[i])
                    return false;
            return true;
        }

        internal static void Sync(string dir, List<string> prior, HashSet<string> enable)
        {
            L4Pack.Validate(dir, true);
            L4Pack.Guard(dir, Name);
            var current = L4Mods.Vpks(dir);
            var known = new HashSet<string>(prior, StringComparer.OrdinalIgnoreCase);
            known.UnionWith(current);
            if (known.Count == 0)
                return;
            string file = Path.Combine(dir, Name);
            bool existed = File.Exists(file);
            if (existed && new FileInfo(file).Length > 4194304)
                throw new IOException("模组列表过大，未改动。");
            var original = existed ? File.ReadAllBytes(file) : new byte[0];
            Encoding enc = Codec(original);
            string txt = enc.GetString(original);
            if (!Same(original, enc.GetBytes(txt)))
                throw new IOException("无法识别 addonlist.txt 编码，未改动。");
            if (txt.Trim("\uFEFF\r\n \t".ToCharArray()).Length == 0)
                txt = "\"AddonList\"\r\n{\r\n}\r\n";
            string nl = txt.Contains("\r\n") ? "\r\n" : "\n";
            int a = txt.IndexOf('{'),
                b = txt.LastIndexOf('}');
            if (
                a < 0
                || a >= b
                || !Regex.IsMatch(txt.Substring(0, a), "(?i)\"?addonlist\"?")
                || txt.Substring(a + 1, b - a - 1).IndexOfAny(new char[] { '{', '}' }) >= 0
            )
                throw new IOException("addonlist.txt 格式无法识别。为保护现有配置，未改动。");
            var flags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var body = txt.Substring(a + 1, b - a - 1);
            var lines = body.Replace("\r\n", "\n").Split('\n');
            var keep = new List<string>();
            int pos = -1;
            foreach (var line in lines)
            {
                var m = row.Match(line);
                if (m.Success && known.Contains(m.Groups[1].Value))
                {
                    if (pos < 0)
                        pos = keep.Count;
                    flags[m.Groups[1].Value] = m.Groups[2].Value;
                }
                else
                    keep.Add(line);
            }
            if (pos < 0)
                pos =
                    keep.Count > 0 && String.IsNullOrWhiteSpace(keep[keep.Count - 1])
                        ? keep.Count - 1
                        : keep.Count;
            var block = new List<string>();
            foreach (string key in current)
            {
                string bit;
                if (!flags.TryGetValue(key, out bit) || enable.Contains(key))
                    bit = "1";
                block.Add("\t\"" + key + "\"\t\t\"" + bit + "\"");
            }
            keep.InsertRange(pos, block);
            string mid = String.Join(nl, keep.ToArray());
            if (!mid.StartsWith(nl))
                mid = nl + mid;
            if (!mid.EndsWith(nl))
                mid += nl;
            byte[] bytes = enc.GetBytes(txt.Substring(0, a + 1) + mid + txt.Substring(b));
            if (Same(bytes, original))
                return;
            string unique = Guid.NewGuid().ToString("N");
            string temp = Path.Combine(dir, ".mmsjdy-order-" + unique + ".tmp");
            string backupRel = @".mmsjdy-l4mods\order-backups\addonlist-" + unique + ".bak";
            string old = Path.Combine(dir, backupRel);
            bool moved = false,
                placed = false;
            try
            {
                using (var f = File.Open(temp, FileMode.CreateNew, FileAccess.Write))
                {
                    f.Write(bytes, 0, bytes.Length);
                    f.Flush(true);
                }
                L4Pack.Validate(dir, true);
                L4Pack.Guard(dir, Name);
                if (existed)
                {
                    L4Pack.Guard(dir, backupRel);
                    Directory.CreateDirectory(Path.GetDirectoryName(old));
                    L4Pack.Guard(dir, backupRel);
                    if (!Same(File.ReadAllBytes(file), original))
                        throw new IOException("附加组件列表已经变化，请重新校验。");
                    File.Move(file, old);
                    moved = true;
                }
                File.Move(temp, file);
                placed = true;
                if (!Same(File.ReadAllBytes(file), bytes))
                    throw new IOException("附加组件排序校验失败。");
                if (ManagedGames.Profile!=null)
                    new ConfigSnapshot(file,Path.GetDirectoryName(old)).Record(existed,original,bytes,existed ? old : null);
            }
            catch
            {
                if (placed)
                    File.Delete(file);
                if (moved)
                    File.Move(old, file);
                throw;
            }
            finally
            {
                try
                {
                    if (File.Exists(temp))
                        File.Delete(temp);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        internal static void Enable(HashSet<string> files, string id)
        {
            if (id.StartsWith("star"))
                files.Add("codm星月夜替换m16.vpk");
            else if (!id.StartsWith("menu"))
                foreach (string part in L4Mods.Info(id)[8].Split(','))
                    files.Add(part == L4Mods.Flat ? "kanouaya_flatline_toptier.vpk" : "mmsjdy_" + part + ".vpk");
        }
    }
}

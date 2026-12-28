using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace PadMapping
{
    internal sealed class Step
    {
        internal int Key,
            Kind,
            Ms,
            Mods;
    }

    internal sealed class Preset
    {
        internal string Name,
            Target;
        internal int Trigger,
            Mods,
            Mode,
            Repeat,
            Gap,
            HoldMs;
        internal bool LongE
        {
            get { return Trigger == 69 && Mods == 0 && Mode == 1 && HoldMs > 0; }
        }
        internal bool Included;
        internal List<Step> Steps = new List<Step>();

        internal Preset Copy()
        {
            var copy = (Preset)MemberwiseClone();
            copy.Steps = new List<Step>(Steps.Count);
            foreach (Step s in Steps)
                copy.Steps.Add(
                    new Step
                    {
                        Key = s.Key,
                        Kind = s.Kind,
                        Ms = s.Ms,
                        Mods = s.Mods,
                    }
                );
            return copy;
        }
    }

    // Only the editable presets are persisted. Included is a selection, never a run state.
    internal static class MacroStore
    {
        const int MaxPresets = 24,
            MaxSteps = 256,
            MaxProcess = 255,
            MaxBytes = 65536;
        static readonly byte[] Header = Encoding.ASCII.GetBytes("MMSJDY-MACRO-");
        static readonly UTF8Encoding Text = new UTF8Encoding(false, true);
        static readonly char[] BadName = Path.GetInvalidFileNameChars();

        internal static int Family(int k)
        {
            return k >= 160 && k <= 165 ? 16 + (k - 160) / 2 : k;
        }

        internal static bool ValidKey(int k)
        {
            // Mouse buttons, wheel, keyboard and multimedia keys. No reserved codes,
            // gamepad pseudo-keys, unicode packets, Windows keys or the stop key F12.
            return k == 256
                || k == 257
                || k == 1
                || k == 2
                || (k >= 4 && k <= 6)
                || k == 8
                || k == 9
                || k == 12
                || k == 13
                || (k >= 16 && k <= 57)
                || (k >= 65 && k <= 90)
                || k == 93
                || (k >= 96 && k <= 135 && k != 123)
                || k == 144
                || k == 145
                || (k >= 160 && k <= 183)
                || (k >= 186 && k <= 192)
                || (k >= 219 && k <= 223)
                || k == 226;
        }

        static bool Modifier(int key)
        {
            int f = Family(key);
            return f == 16 || f == 17 || f == 18;
        }

        static bool ProcessName(string t)
        {
            if (t == "#etb" || t == "#l4d2" || t == "#all")
                return true;
            return t[0] != '#'
                && t.IndexOfAny(BadName) < 0
                && t == t.Trim()
                && !t.EndsWith(".", StringComparison.Ordinal)
                && !t.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
        }

        static bool InScope(string t, string name)
        {
            if (t == "#all" || t == name)
                return true;
            if (t == "#etb")
                return Game.Matches(name);
            if (t == "#l4d2")
                t = "left4dead2";
            return string.Equals(t, name, StringComparison.OrdinalIgnoreCase);
        }

        static bool Overlap(Preset first, Preset second)
        {
            return InScope(first.Target, second.Target) || InScope(second.Target, first.Target);
        }

        static void Check(bool ok, string message)
        {
            if (!ok)
                throw new InvalidDataException(message);
        }

        static void CheckText(string value, int max, string message)
        {
            Check(!string.IsNullOrWhiteSpace(value) && value.Length <= max, message);
            foreach (char c in value)
                Check(!char.IsControl(c), message);
            try
            {
                Text.GetByteCount(value);
            }
            catch (EncoderFallbackException)
            {
                throw new InvalidDataException(message);
            }
        }

        static void Count(int count)
        {
            Check(count >= 1 && count <= MaxPresets, "请保留 1 至 24 个按键宏。");
        }

        // Drafts can omit a trigger or steps and can contain unpaired key transitions.
        static void Validate(List<Preset> list)
        {
            Count(list == null ? 0 : list.Count);
            for (int i = 0; i < list.Count; i++)
            {
                Preset p = list[i];
                string where = "第 " + (i + 1) + " 个宏";
                Check(p != null, where + "的数据缺失。");
                CheckText(p.Name, 24, where + "的名称需为 1 至 24 个字符，不能包含换行。");
                where = "「" + p.Name + "」";
                string targetError = where + "请填写有效进程名，不含路径和末尾的 .exe。";
                CheckText(p.Target, MaxProcess, targetError);
                Check(ProcessName(p.Target), targetError);
                Check(
                    p.Trigger == 0
                        || (p.Trigger == 258 && p.Mode == 1 && p.Mods == 0)
                        || (ValidKey(p.Trigger) && p.Trigger < 255 && !Modifier(p.Trigger)),
                    where + "触发主键应为普通键或鼠标键，不能用滚轮、F12、Win 或单独的修饰键。"
                );
                Check(p.Mods >= 0 && p.Mods <= 7, where + "触发组合只支持 Ctrl、Shift、Alt。");
                Check(p.Mode >= 0 && p.Mode <= 2, where + "请选择有效的执行方式。");
                Check(p.Repeat >= 1 && p.Repeat <= 999, where + "执行次数需为 1 至 999 次。");
                Check(
                    p.HoldMs == 0 || (p.Mode == 1 && p.HoldMs >= 50 && p.HoldMs <= 5000),
                    where + "长按时间仅用于按住连发，可填 0 或 50 至 5000 毫秒。"
                );
                int minimum = (p.Trigger == 258 || p.LongE) ? 1 : 10;
                Check(p.Gap >= minimum && p.Gap <= 60000, where + "循环间隔需为 " + minimum + " 至 60000 毫秒。");
                Check(p.Steps != null && p.Steps.Count <= MaxSteps, where + "步骤列表无效，每个宏最多 256 步。");
                for (int j = 0; j < p.Steps.Count; j++)
                {
                    Step s = p.Steps[j];
                    string at = where + "第 " + (j + 1) + " 步";
                    Check(s != null && s.Kind >= 0 && s.Kind <= 3, at + "的动作类型无效。");
                    bool duration = s.Ms >= 1 && s.Ms <= 60000;
                    if (s.Kind == 3)
                    {
                        Check(duration && s.Key == 0 && s.Mods == 0, at + "等待只需填写 1 至 60000 毫秒。");
                        continue;
                    }
                    Check(ValidKey(s.Key), at + "的按键无效，请勿使用 F12 或 Win。");
                    if (s.Kind != 0)
                    {
                        Check(
                            s.Key < 255 && s.Ms == 0 && s.Mods == 0,
                            at + "按下和松开只能选择单个按键，不能附加滚轮、时长或修饰键。"
                        );
                    }
                    else
                    {
                        Check(s.Mods >= 0 && s.Mods <= 7, at + "组合只支持 Ctrl、Shift、Alt。");
                        if (s.Key >= 256)
                            Check(s.Ms == 0, at + "单次滚轮动作不设时长。");
                        else
                            Check(duration, at + "点击时长需为 1 至 60000 毫秒。");
                    }
                }
            }
        }

        static void CheckSequence(Preset p, List<Preset> selected)
        {
            string name = "「" + p.Name + "」";
            Check(p.Steps.Count > 0, name + "请先添加步骤。");
            var held = new Dictionary<int, int>();
            bool action = false;
            for (int i = 0; i < p.Steps.Count; i++)
            {
                Step s = p.Steps[i];
                if (s.Kind == 3)
                    continue;
                action = true;
                string at = name + "第 " + (i + 1) + " 步";
                if (s.Key == 69 && p.Trigger == 69 && p.Mode == 1 && p.Mods == 0 && p.HoldMs == 0)
                    throw new InvalidDataException(name + "用 E 连点自身时，请把长按时间设为 50 至 5000 毫秒。");
                foreach (Preset other in selected)
                    if (
                        (s.Key == other.Trigger || other.Trigger == 258 && s.Key == 1)
                        && Overlap(p, other)
                        && !(
                            object.ReferenceEquals(p, other)
                            && p.LongE
                            && s.Kind == 0
                            && s.Key == 69
                            && s.Mods == 0
                        )
                    )
                        throw new InvalidDataException(
                            at + "会输出「" + other.Name + "」的触发主键，请修改按键。"
                        );
                int f = Family(s.Key);
                if (s.Kind == 2)
                {
                    int start;
                    Check(
                        held.TryGetValue(f, out start) && p.Steps[start].Key == s.Key,
                        at + "没有对应的按下动作，左右修饰键也必须一致。"
                    );
                    held.Remove(f);
                }
                else
                {
                    Check(!held.ContainsKey(f), at + "的按键仍被按住，请先松开。");
                    if (s.Kind == 1)
                        held.Add(f, i);
                    int bit =
                        f == 17 ? 1
                        : f == 16 ? 2
                        : f == 18 ? 4
                        : 0;
                    Check((s.Mods & bit) == 0, at + "不能把同一个修饰键同时用作主键和组合键。");
                }
            }
            Check(action, name + "不能只有等待，请添加键盘或鼠标动作。");
            foreach (int index in held.Values)
                throw new InvalidDataException(
                    name + "第 " + (index + 1) + " 步按下后没有松开，请补上对应的松开动作。"
                );
        }

        internal static Preset[] Enabled(List<Preset> list)
        {
            Validate(list);
            var selected = new List<Preset>();
            foreach (Preset p in list)
            {
                if (!p.Included)
                    continue;
                Check(p.Trigger != 0, "「" + p.Name + "」请先设置触发键。");
                foreach (Preset other in selected)
                {
                    if (
                        (
                            p.Trigger == 258 && (other.Trigger == 1 || other.Trigger == 69)
                            || other.Trigger == 258 && (p.Trigger == 1 || p.Trigger == 69)
                        ) && Overlap(p, other)
                    )
                        throw new InvalidDataException("E + 鼠标左键与单独的 E 或左键触发冲突，请只勾选其一。");
                    if (p.Trigger != other.Trigger || p.Mods != other.Mods)
                        continue;
                    Check(
                        !Overlap(p, other),
                        "「" + p.Name + "」与「" + other.Name + "」在同一窗口使用相同触发键，请更换组合。"
                    );
                }
                selected.Add(p.Copy());
            }
            Check(selected.Count != 0, "请至少勾选一个要启用的宏。");
            foreach (Preset p in selected)
                CheckSequence(p, selected);
            return selected.ToArray();
        }

        // Versioned binary data. All counts, byte lengths and values are bounded.
        static void PutString(BinaryWriter writer, string s)
        {
            byte[] bytes = Text.GetBytes(s);
            writer.Write((ushort)bytes.Length);
            writer.Write(bytes);
        }

        static string GetString(BinaryReader reader, int max)
        {
            int n = reader.ReadUInt16();
            Check(n <= max * 3, "按键宏配置中的文本过长。");
            byte[] bytes = reader.ReadBytes(n);
            if (bytes.Length != n)
                throw new EndOfStreamException();
            return Text.GetString(bytes);
        }

        static List<Preset> Read(BinaryReader r)
        {
            Check(r.BaseStream.Length <= MaxBytes, "按键宏配置过大。");
            foreach (byte b in Header)
                Check(r.ReadByte() == b, "按键宏配置格式或版本不支持。");
            int version = r.ReadByte();
            Check(version == '1' || version == '2', "按键宏配置格式或版本不支持。");
            int count = r.ReadByte();
            Count(count);
            var list = new List<Preset>(count);
            for (int i = 0; i < count; i++)
            {
                var p = new Preset { Name = GetString(r, 24), Target = GetString(r, MaxProcess) };
                p.Trigger = r.ReadUInt16();
                p.Mods = r.ReadByte();
                p.Mode = r.ReadByte();
                p.Repeat = r.ReadUInt16();
                p.Gap = r.ReadUInt16();
                if (version == '2')
                    p.HoldMs = r.ReadUInt16();
                int flag = r.ReadByte();
                Check(flag <= 1, "按键宏配置中的勾选状态无效。");
                p.Included = flag != 0;
                int n = r.ReadUInt16();
                Check(n <= MaxSteps, "按键宏配置中的单个宏超过了 256 步。");
                for (int j = 0; j < n; j++)
                    p.Steps.Add(
                        new Step
                        {
                            Key = r.ReadUInt16(),
                            Kind = r.ReadByte(),
                            Ms = r.ReadUInt16(),
                            Mods = r.ReadByte(),
                        }
                    );
                list.Add(p);
            }
            Check(r.BaseStream.Position == r.BaseStream.Length, "按键宏配置末尾含有多余数据。");
            Validate(list);
            return list;
        }

        static void Write(BinaryWriter writer, List<Preset> list)
        {
            bool extended = list.Exists(p => p.HoldMs != 0);
            writer.Write(Header);
            writer.Write((byte)(extended ? '2' : '1'));
            writer.Write((byte)list.Count);
            foreach (Preset p in list)
            {
                PutString(writer, p.Name);
                PutString(writer, p.Target);
                writer.Write((ushort)p.Trigger);
                writer.Write((byte)p.Mods);
                writer.Write((byte)p.Mode);
                writer.Write((ushort)p.Repeat);
                writer.Write((ushort)p.Gap);
                if (extended)
                    writer.Write((ushort)p.HoldMs);
                writer.Write((byte)(p.Included ? 1 : 0));
                writer.Write((ushort)p.Steps.Count);
                foreach (Step s in p.Steps)
                {
                    writer.Write((ushort)s.Key);
                    writer.Write((byte)s.Kind);
                    writer.Write((ushort)s.Ms);
                    writer.Write((byte)s.Mods);
                }
            }
            writer.Flush();
        }

        internal static List<Preset> Load(string path)
        {
            try
            {
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var reader = new BinaryReader(file))
                    return Read(reader);
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (DirectoryNotFoundException)
            {
                return null;
            }
            catch (InvalidDataException)
            {
                throw;
            }
            catch (EndOfStreamException e)
            {
                throw new InvalidDataException("按键宏配置不完整。", e);
            }
            catch (DecoderFallbackException e)
            {
                throw new InvalidDataException("按键宏配置中的文字编码无效。", e);
            }
            catch (Exception e)
            {
                throw new IOException("无法读取按键宏配置，请检查文件权限和路径。", e);
            }
        }

        internal static void Save(string path, List<Preset> list)
        {
            Validate(list);
            string temp = null;
            bool created = false;
            try
            {
                string file = Path.GetFullPath(path);
                string dir = Path.GetDirectoryName(file);
                Directory.CreateDirectory(dir);
                temp = Path.Combine(dir, "macro-" + Guid.NewGuid().ToString("N") + ".tmp");
                using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new BinaryWriter(output))
                {
                    created = true;
                    Write(writer, list);
                    output.Flush(true);
                }
                if (File.Exists(file))
                    File.Replace(temp, file, null);
                else
                    File.Move(temp, file);
                created = false;
            }
            catch (Exception e)
            {
                throw new IOException("无法保存按键宏配置，请检查目录权限、磁盘空间或文件占用。", e);
            }
            finally
            {
                if (created)
                {
                    try
                    {
                        File.Delete(temp);
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
        }
    }
}

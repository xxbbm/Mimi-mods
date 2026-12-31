using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

internal sealed partial class Manager
{
    // Only the three exposed shortcuts and three percentages come from the UI.
    // Paths, the other seven controls and the theme flags stay native.
    internal sealed class MenuSettings
    {
        const string Mods = "Binaries/Win64/ue4ss/Mods/";
        const string Guide = Mods + "ETBGuide/Scripts/";
        const string Host = Mods + "MMSHost/Scripts/";
        const string Controls = Guide + "ETBControls.ini";
        const string Theme = Host + "MimiTheme.ini";
        const string Changed = "游戏内设置已在其他地方更改，请重新打开设置后再试。";
        const string BadKeys = "无法识别 ETBControls.ini，已保留原文件。";
        const string BadTheme = "无法识别 MimiTheme.ini，已保留原文件。";
        static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        static readonly string[] Order = "menu up down left right panel fire reload inspect room".Split(' ');
        static readonly int[] Editable = { 9, 0, 5 };
        static readonly string[] ScaleNames = { "menuScale", "chatWidth", "chatHeight" };
        internal static readonly string[] Allowed = Enumerable.Range('A',26).Select(i => ((char)i).ToString())
            .Concat("Zero One Two Three Four Five Six Seven Eight Nine".Split(' '))
            .Concat(Enumerable.Range(1,12).Where(i => i != 3).Select(i => "F" + i))
            .Concat("Comma Period Slash Semicolon Apostrophe LeftBracket RightBracket Backslash Hyphen Equals Home End PageUp PageDown Delete".Split(' '))
            .ToArray();
        internal static readonly string[] Stock = "W A S D Q E F I V C One Two Three".Split(' ');
        internal readonly Manager Game;
        internal readonly bool HostFound, HostReady, GuideReady;
        internal readonly string[] Keys = "M O P Comma Period B LeftMouseButton R Y F1".Split(' ');
        internal readonly int[] Sizes = { 100, 100, 100 };
        readonly byte[] oldKeys, oldTheme, keyBackup, themeBackup;
        readonly string appearance = "day", reduced = "reduced=0";

        internal MenuSettings(Manager game)
        {
            Game = game;
            Package.Check(Eq.Equals(game.Root, GamePath.Root(game.Root)), "游戏目录发生变化，请重新选择。");
            Package.Check(!game.Pending, "上次安装未完成，请先恢复上一步。");
            string host = game.Safe(Host + "main.lua");
            HostFound = File.Exists(host);
            HostReady = HasMarker(host, "MMChatWidth");
            if (!HostReady) return;
            GuideReady = HasMarker(game.Safe(Guide + "main.lua"), "MMKeys");
            if (GuideReady)
            {
                oldKeys = Read(game.Safe(Controls));
                if (oldKeys == null) keyBackup = Read(game.Safe(Controls + ".bak"));
                var controls = oldKeys ?? keyBackup;
                if (controls != null)
                {
                    var lines = Lines(controls, BadKeys);
                    // Pre-room tables can have nine bare lines or a final keymap=2.
                    Package.Check(lines.Length == 9 ||
                        ((lines.Length == 10 || lines.Length == 11) && lines.Last() == "keymap=2"), BadKeys);
                    for (int i=0; i<(lines.Length == 11 ? 10 : 9); i++)
                    {
                        string name = Order[i] + "=";
                        Package.Check(lines[i].StartsWith(name, StringComparison.Ordinal), BadKeys);
                        Keys[i] = lines[i].Substring(name.Length);
                    }
                    // Match ETBGuide.loadProfile and GaiaRifle.parse before stamping
                    // keymap=2. Otherwise changing a menu key also changes fire/reload.
                    if (lines.Length == 9 && Keys[7] == "T")
                    {
                        if (Keys[6] == "R") Keys[6] = "LeftMouseButton";
                        if (Keys[6] == "LeftMouseButton" && !Keys.Contains("R")) Keys[7] = "R";
                    }
                    ValidateKeys(Keys, BadKeys);
                }
                else ReadLegacyKeys();
            }
            oldTheme = Read(game.Safe(Theme));
            if (oldTheme == null) themeBackup = Read(game.Safe(Theme + ".bak"));
            if (oldTheme == null && themeBackup == null) return;
            var theme = Lines(oldTheme ?? themeBackup, BadTheme);
            Package.Check((theme.Length == 2 || theme.Length == 5) && (theme[0] == "night" || theme[0] == "day")
                && (theme[1] == "reduced=0" || theme[1] == "reduced=1"), BadTheme);
            appearance = theme[0];
            reduced = theme[1];
            if (theme.Length == 5)
            {
                for (int i=0; i<Sizes.Length; i++)
                {
                    string prefix = ScaleNames[i] + "=";
                    Package.Check(theme[i+2].StartsWith(prefix, StringComparison.Ordinal) &&
                        Int32.TryParse(theme[i+2].Substring(prefix.Length), NumberStyles.None,
                            CultureInfo.InvariantCulture, out Sizes[i]), BadTheme);
                }
                ValidateSizes(Sizes, BadTheme);
            }
        }

        // Before the shared menu, navigation and reload had their own INI files.
        // These are read-only sources. Only a shortcut edit creates ETBControls.ini.
        void ReadLegacyKeys()
        {
            var menu = Read(Game.Safe(Guide + "GuideKey.ini"));
            if (menu != null)
            {
                string key = Lines(menu, BadKeys)[0];
                if (key == "HOME") key = "Home";
                if (key == "END") key = "End";
                if ("N Home End F4 F5 F6 F7 F8 F9".Split(' ').Contains(key)) Keys[0] = key;
            }
            var reload = Read(Game.Safe(Mods + "GaiaRifle/Scripts/reload.ini"));
            if (reload != null)
            {
                var lines = Lines(reload, BadKeys);
                string key = lines[0];
                if (key.Length == 1 && ("RUGHJKL".Contains(key) ||
                    (key == "T" && lines.Length == 2 && lines[1] == "keymap=2"))) Keys[7] = key;
            }
        }

        static bool HasMarker(string path, string marker)
        {
            const int max = 2 * 1024 * 1024;
            return File.Exists(path) && new FileInfo(path).Length <= max &&
                Encoding.UTF8.GetString(OwnedFiles.Read(path,max)).Contains(marker);
        }

        static byte[] Read(string path)
        {
            Package.Check(!Directory.Exists(path), Changed);
            if (!File.Exists(path)) return null;
            Package.Check(new FileInfo(path).Length <= 2048, "游戏内设置文件过大，已保留原文件。");
            return OwnedFiles.Read(path,2048);
        }

        static string[] Lines(byte[] bytes, string message)
        {
            string value;
            try { value = Utf8.GetString(bytes).Replace("\r\n","\n"); }
            catch (DecoderFallbackException) { throw new InvalidDataException(message); }
            if (value.StartsWith("\uFEFF",StringComparison.Ordinal)) value = value.Substring(1);
            if (value.EndsWith("\n",StringComparison.Ordinal)) value = value.Substring(0,value.Length-1);
            return value.Split('\n');
        }

        static void ValidateKeys(string[] keys, string message)
        {
            var used = new HashSet<string>(StringComparer.Ordinal);
            for (int i=0; i<keys.Length; i++)
            {
                string k = keys[i];
                Package.Check((Allowed.Contains(k) || (k == "LeftMouseButton" && Order[i] == "fire"))
                    && (k != "F1" || Order[i] == "room") && (k != "M" || Order[i] == "menu")
                    && used.Add(k), message);
            }
        }

        static void ValidateSizes(int[] sizes, string message)
        {
            Package.Check(sizes != null && sizes.Length == 3 && sizes[0] >= 75 && sizes[0] <= 135 &&
                sizes.Skip(1).All(n => n >= 60 && n <= 150), message);
        }

        static bool Same(byte[] a, byte[] b)
        {
            return a == null ? b == null : b != null && a.SequenceEqual(b);
        }

        internal void Save(string[] shortcuts, int[] sizes)
        {
            Package.Check(HostReady && shortcuts != null && shortcuts.Length == (GuideReady ? 3 : 0), Changed);
            ValidateSizes(sizes, "请选择有效的界面大小。");
            var next = (string[])Keys.Clone();
            for (int i=0; i<shortcuts.Length; i++) next[Editable[i]] = shortcuts[i];
            ValidateKeys(next, "快捷键重复或不可用，请换一个。");
            Game.Guard();
            var fresh = new MenuSettings(Game);
            Package.Check(fresh.HostReady && fresh.GuideReady == GuideReady &&
                Same(oldKeys,fresh.oldKeys) && Same(oldTheme,fresh.oldTheme) &&
                Same(keyBackup,fresh.keyBackup) && Same(themeBackup,fresh.themeBackup) &&
                Keys.SequenceEqual(fresh.Keys), Changed);

            var edits = new List<SettingEdit>();
            if (!next.SequenceEqual(Keys))
            {
                string value = String.Join("\n",Order.Select((name,i) => name + "=" + next[i])) + "\nkeymap=2\n";
                edits.Add(new SettingEdit(Game.Safe(Controls), oldKeys, Utf8.GetBytes(value)));
            }
            if (!sizes.SequenceEqual(Sizes))
            {
                string value = appearance + "\n" + reduced + "\n" +
                    String.Join("\n",ScaleNames.Select((name,i) => name + "=" + sizes[i].ToString(CultureInfo.InvariantCulture))) + "\n";
                edits.Add(new SettingEdit(Game.Safe(Theme), oldTheme, Utf8.GetBytes(value)));
            }

            // If the second replacement fails (e.g. a new file lock), revert
            // the first one only while it still contains exactly our bytes.
            try
            {
                foreach (var edit in edits) edit.Commit();
            }
            catch
            {
                foreach (var edit in edits.AsEnumerable().Reverse()) edit.Rollback();
                throw;
            }
        }

        sealed class SettingEdit
        {
            readonly string path;
            readonly byte[] before, after;
            bool applied;

            internal SettingEdit(string path, byte[] before, byte[] after)
            {
                this.path = OwnedFiles.Check(path);
                this.before = before;
                this.after = after;
                Package.Check(before == null || (File.GetAttributes(path) & FileAttributes.ReadOnly) == 0,
                    "游戏内设置文件为只读，未保存。");
            }

            internal void Commit()
            {
                // Keep the temporary name shorter than either INI filename.
                string temp = Path.Combine(Path.GetDirectoryName(path), Path.GetRandomFileName());
                bool created = false;
                try
                {
                    using (var f=File.Open(OwnedFiles.Check(temp), FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        created = true;
                        f.Write(after,0,after.Length);
                        f.Flush(true);
                    }
                    Package.Check(Same(Read(temp),after), "临时文件写入不完整。");
                    GamePath.Idle();
                    Package.Check(Same(Read(OwnedFiles.Check(path)),before), Changed);
                    if (before == null) File.Move(temp,path);
                    else File.Replace(temp,path,null);
                    created = false;
                    applied = true;
                    Package.Check(Same(Read(path),after), "游戏内设置写入校验失败。");
                }
                finally { if (created && File.Exists(temp)) File.Delete(OwnedFiles.Check(temp)); }
            }

            internal void Rollback()
            {
                if (!applied) return;
                if (before != null) new SettingEdit(path,after,before).Commit();
                else
                {
                    GamePath.Idle();
                    Package.Check(Same(Read(OwnedFiles.Check(path)),after), Changed);
                    File.Delete(path);
                }
            }
        }
    }
}

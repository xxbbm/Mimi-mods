using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

internal sealed class BindKey
{
    internal readonly string Id;

    internal readonly string Text;

    internal readonly string Category;

    internal BindKey(string id, string text, string category)
    {
        Id = id;
        Text = text;
        Category = category;
    }

    public override string ToString()
    {
        return Text;
    }
}

internal static class BindKeys
{
    internal static readonly List<BindKey> All;

    internal static readonly Dictionary<string, BindKey> ById;

    internal static readonly Dictionary<Keys, string> Codes;

    private static void Reg(string group, string id, string name, Keys k = Keys.None)
    {
        BindKey bindKey = new BindKey(id, name, group);
        All.Add(bindKey);
        ById.Add(id, bindKey);
        if (k != Keys.None)
        {
            Codes[k] = id;
        }
    }

    static BindKeys()
    {
        All = new List<BindKey>();
        ById = new Dictionary<string, BindKey>(StringComparer.OrdinalIgnoreCase);
        Codes = new Dictionary<Keys, string>();
        string text = "鼠标";
        Reg(text, "MouseWheelAxis", "滚轮双向");
        Reg(text, "MouseScrollUp", "滚轮向上");
        Reg(text, "MouseScrollDown", "滚轮向下");
        Reg(text, "LeftMouseButton", "鼠标左键", Keys.LButton);
        Reg(text, "RightMouseButton", "鼠标右键", Keys.RButton);
        Reg(text, "MiddleMouseButton", "滚轮按下", Keys.MButton);
        Reg(text, "ThumbMouseButton", "鼠标侧键 1", Keys.XButton1);
        Reg(text, "ThumbMouseButton2", "鼠标侧键 2", Keys.XButton2);
        text = "常用键";
        Reg(text, "SpaceBar", "空格", Keys.Space);
        Reg(text, "Enter", "回车", Keys.Return);
        Reg(text, "Tab", "Tab", Keys.Tab);
        Reg(text, "Escape", "Esc", Keys.Escape);
        Reg(text, "BackSpace", "退格", Keys.Back);
        Reg(text, "CapsLock", "大写锁定", Keys.Capital);
        Reg(text, "LeftShift", "左 Shift", Keys.LShiftKey);
        Reg(text, "RightShift", "右 Shift", Keys.RShiftKey);
        Reg(text, "LeftControl", "左 Ctrl", Keys.LControlKey);
        Reg(text, "RightControl", "右 Ctrl", Keys.RControlKey);
        Reg(text, "LeftAlt", "左 Alt", Keys.LMenu);
        Reg(text, "RightAlt", "右 Alt", Keys.RMenu);
        Codes[Keys.ShiftKey] = "LeftShift";
        Codes[Keys.ControlKey] = "LeftControl";
        Codes[Keys.Menu] = "LeftAlt";
        for (int i = 0; i < 26; i++)
        {
            string text2 = ((char)(65 + i)).ToString();
            Reg("字母", text2, text2, (Keys)(65 + i));
        }
        string[] array = "Zero One Two Three Four Five Six Seven Eight Nine".Split(' ');
        for (int j = 0; j <= 9; j++)
        {
            Reg("数字", array[j], j.ToString(), (Keys)(48 + j));
        }
        text = "方向和导航";
        Reg(text, "Up", "↑ 上", Keys.Up);
        Reg(text, "Down", "↓ 下", Keys.Down);
        Reg(text, "Left", "← 左", Keys.Left);
        Reg(text, "Right", "→ 右", Keys.Right);
        Reg(text, "Insert", "Insert", Keys.Insert);
        Reg(text, "Delete", "Delete", Keys.Delete);
        Reg(text, "Home", "Home", Keys.Home);
        Reg(text, "End", "End", Keys.End);
        Reg(text, "PageUp", "Page Up", Keys.Prior);
        Reg(text, "PageDown", "Page Down", Keys.Next);
        Reg(text, "Pause", "Pause", Keys.Pause);
        Reg(text, "ScrollLock", "Scroll Lock", Keys.Scroll);
        for (int k = 0; k < 12; k++)
        {
            Reg("功能键", "F" + (k + 1), "F" + (k + 1), (Keys)(112 + k));
        }
        text = "符号";
        Reg(text, "Tilde", "反引号  ~", Keys.Oemtilde);
        Reg(text, "Hyphen", "减号  -", Keys.OemMinus);
        Reg(text, "Equals", "等号  =", Keys.Oemplus);
        Reg(text, "LeftBracket", "左方括号  [", Keys.OemOpenBrackets);
        Reg(text, "RightBracket", "右方括号  ]", Keys.OemCloseBrackets);
        Reg(text, "Backslash", "反斜杠  \\", Keys.OemPipe);
        Reg(text, "Semicolon", "分号  ;", Keys.OemSemicolon);
        Reg(text, "Apostrophe", "单引号  '", Keys.OemQuotes);
        Reg(text, "Comma", "逗号  ,", Keys.Oemcomma);
        Reg(text, "Period", "句号  .", Keys.OemPeriod);
        Reg(text, "Slash", "斜杠  /", Keys.OemQuestion);
        text = "小键盘";
        for (int l = 0; l <= 9; l++)
        {
            Reg(text, "NumPad" + array[l], "小键盘 " + l, (Keys)(96 + l));
        }
        Reg(text, "Add", "小键盘 +", Keys.Add);
        Reg(text, "Subtract", "小键盘 -", Keys.Subtract);
        Reg(text, "Multiply", "小键盘 *", Keys.Multiply);
        Reg(text, "Divide", "小键盘 /", Keys.Divide);
        Reg(text, "Decimal", "小键盘 .", Keys.Decimal);
        Reg(text, "NumLock", "Num Lock", Keys.NumLock);
    }

    internal static string Pretty(string id)
    {
        string text = id.Split('+').Last();
        BindKey value;
        return id.Substring(0, id.Length - text.Length).Replace("+", " + ")
            + (ById.TryGetValue(text, out value) ? value.Text : text);
    }

    internal static string FromCode(Keys k, long flags)
    {
        if (k == Keys.ShiftKey && ((flags >> 16) & 0xFF) == 54)
        {
            k = Keys.RShiftKey;
        }
        if (k == Keys.ControlKey && (flags & 0x1000000) != 0)
        {
            k = Keys.RControlKey;
        }
        if (k == Keys.Menu && (flags & 0x1000000) != 0)
        {
            k = Keys.RMenu;
        }
        string value;
        if (!Codes.TryGetValue(k, out value))
        {
            return null;
        }
        return value;
    }

    // Keep a previously split Crouch pair distinct until the user edits it.
    // Otherwise choosing the wheel button would look like a no-op and disable Save.
    internal static string[] EditingKeys(BindAction action)
    {
        return action.Token == "Crouch" ? action.Keys.ToArray() : Selection(action, action.Keys);
    }

    // Crouch uses the native wheel axis. Other actions retain the existing
    // independent directional bindings. Never merge modifier chords.
    internal static string[] Selection(BindAction action, IEnumerable<string> ids)
    {
        var keys = new List<string>();
        bool crouch = action.Token == "Crouch";
        foreach (var id in ids)
        {
            if (id != null && id.Contains("+") && action.Original.Contains(id))
            {
                keys.Add(id);
                continue;
            }
            Package.Check(!String.IsNullOrEmpty(id) && ById.ContainsKey(id), "无效按键。");
            string key = ById[id].Id;
            if (!crouch && key == "MouseWheelAxis")
            {
                keys.Add("MouseScrollUp");
                keys.Add("MouseScrollDown");
            }
            else keys.Add(key);
        }
        if (crouch && (keys.Contains("MouseWheelAxis") ||
            (keys.Contains("MouseScrollUp") && keys.Contains("MouseScrollDown"))))
            for (int i = 0; i < keys.Count; i++)
                if (keys[i] == "MouseScrollUp" || keys[i] == "MouseScrollDown")
                    keys[i] = "MouseWheelAxis";
        return keys.Distinct(StringComparer.Ordinal).ToArray();
    }

    internal static bool Overlap(string a, string b)
    {
        if (a == b)
        {
            return true;
        }
        string[] array = a.Split('+');
        string[] array2 = b.Split('+');
        if (
            array.Length == array2.Length
            && array.Take(array.Length - 1).SequenceEqual(array2.Take(array2.Length - 1))
        )
        {
            if (!(array.Last() == "MouseWheelAxis") || !array2.Last().StartsWith("MouseScroll"))
            {
                if (array2.Last() == "MouseWheelAxis")
                {
                    return array.Last().StartsWith("MouseScroll");
                }
                return false;
            }
            return true;
        }
        return false;
    }
}

internal sealed class BindAction
{
    internal string Id;

    internal string Title;

    internal string Group;

    internal int Direction;

    internal readonly List<string> Original = new List<string>();

    internal readonly List<string> Keys = new List<string>();

    internal readonly List<string> Defaults = new List<string>();

    internal bool Axis
    {
        get { return Direction != 0; }
    }

    internal string Token
    {
        get { return Id + ((Direction == 0) ? "" : ((Direction > 0) ? "+" : "-")); }
    }

    internal bool Dirty
    {
        get { return !new HashSet<string>(Keys).SetEquals(Original); }
    }

    internal string Summary
    {
        get
        {
            if (Keys.Count != 0)
            {
                bool both = Keys.Contains("MouseScrollUp") && Keys.Contains("MouseScrollDown");
                var labels = Keys.Select(k => both && (k == "MouseScrollUp" || k == "MouseScrollDown")
                    ? "MouseWheelAxis" : k);
                return string.Join("  /  ", labels.Distinct().Select(BindKeys.Pretty));
            }
            return "未绑定";
        }
    }

    public override string ToString()
    {
        return Title;
    }

    internal void Set(IEnumerable<string> ids)
    {
        Keys.Clear();
        Keys.AddRange(ids);
    }

    internal bool Add(string id)
    {
        if (!BindKeys.ById.ContainsKey(id.Split('+').Last()) || (Axis && id.Contains("+")) || Keys.Contains(id))
        {
            return false;
        }
        Keys.Add(id);
        return true;
    }

    internal string Line(string value)
    {
        string[] source = value.Split('+');
        string text = source.Last();
        if (Axis)
        {
            return "AxisMappings=(AxisName=\""
                + Id
                + "\",Scale="
                + ((Direction > 0) ? "" : "-")
                + "1.000000,Key="
                + text
                + ")";
        }
        return "ActionMappings=(ActionName=\""
            + Id
            + "\",bShift="
            + source.Contains("Shift")
            + ",bCtrl="
            + source.Contains("Ctrl")
            + ",bAlt="
            + source.Contains("Alt")
            + ",bCmd="
            + source.Contains("Cmd")
            + ",Key="
            + text
            + ")";
    }
}

internal sealed class InputModel
{
    private const string Section = "[/Script/Engine.InputSettings]";

    private static readonly Regex Heading = new Regex("^\\s*\\[([^\\]\\r\\n]+)\\]\\s*(?:[;#].*)?$");

    private static readonly Regex Record = new Regex(
        "^\\s*(?<type>Action|Axis)Mappings\\s*=\\s*\\((?<body>[^()\\r\\n]+)\\)\\s*(?:[;#].*)?$",
        RegexOptions.IgnoreCase
    );

    private static readonly Regex Field = new Regex("^\\s*(\\w+)\\s*=\\s*(?:\"([^\"]*)\"|([^\\s,]+))\\s*$");

    private static readonly Regex MapStart = new Regex(
        "^\\s*[.!+\\-]?(?:Axis|Action)Mappings\\s*=",
        RegexOptions.IgnoreCase
    );

    private static readonly Regex ActionId = new Regex("^[A-Za-z0-9_ .\\-/]{1,100}$");

    private static readonly string[] Stock = ReadDefaults();

    internal readonly List<BindAction> Actions = new List<BindAction>();

    private readonly Dictionary<string, BindAction> items = new Dictionary<string, BindAction>(
        StringComparer.OrdinalIgnoreCase
    );

    private readonly Encoding codec;

    private readonly byte[] bom;

    private readonly List<string> lines = new List<string>();

    private readonly string nl;

    private int end;

    private bool actualAction;

    private bool actualAxis;

    private bool sectionExists;

    private readonly Dictionary<int, Tuple<BindAction, string>> at =
        new Dictionary<int, Tuple<BindAction, string>>();

    internal int Changes
    {
        get { return Actions.Count((BindAction a) => a.Dirty); }
    }

    private static string[] ReadDefaults()
    {
        using (Stream stream = Package.Resource("Keys48"))
        {
            using (StreamReader streamReader = new StreamReader(stream, Encoding.UTF8))
            {
                return streamReader
                    .ReadToEnd()
                    .Split(new char[2] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            }
        }
    }

    internal BindAction Get(string token)
    {
        return items[token];
    }

    private void Group(string group, params string[] rows)
    {
        foreach (string text in rows)
        {
            string[] array = text.Split('|');
            int num = (array[0].EndsWith("+") ? 1 : (array[0].EndsWith("-") ? (-1) : 0));
            BindAction bindAction = new BindAction();
            bindAction.Group = group;
            bindAction.Title = array[1];
            bindAction.Id = ((num == 0) ? array[0] : array[0].Substring(0, array[0].Length - 1));
            bindAction.Direction = num;
            BindAction bindAction2 = bindAction;
            Actions.Add(bindAction2);
            items.Add(bindAction2.Token, bindAction2);
        }
    }

    internal InputModel(byte[] raw)
    {
        Group(
            "常用",
            "Crouch|下蹲",
            "Interact|交互",
            "LeanLeft|左探头",
            "LeanRight|右探头",
            "Jump|跳跃",
            "Sprint|冲刺"
        );
        Group(
            "移动",
            "MoveForward+|前进",
            "MoveForward-|后退",
            "MoveRight-|向左移动",
            "MoveRight+|向右移动",
            "MoveUp+|上移",
            "MoveUp-|下移"
        );
        Group(
            "物品",
            "Use|使用物品",
            "Secondary|次要操作",
            "Inventory|背包",
            "ItemSlot1|物品栏 1",
            "ItemSlot2|物品栏 2",
            "ItemSlot3|物品栏 3",
            "ShowIDCard|出示身份卡"
        );
        Group("联机", "Chat|文字聊天", "Talk|按键语音", "PlayerList|玩家列表", "ChatInteract|聊天交互");
        Group("菜单", "Settings|设置菜单", "Back|返回", "Confirm|确认", "SkipVideo|跳过视频");
        Group(
            "其他",
            "DPadUp|十字键上",
            "DpadDown|十字键下",
            "DPadLeft|十字键左",
            "DPadRight|十字键右",
            "ResetVR|重置 VR 视角"
        );
        string[] stock = Stock;
        foreach (string line in stock)
        {
            Tuple<BindAction, string> tuple = Read(line, false);
            if (tuple != null && !tuple.Item1.Defaults.Contains(tuple.Item2))
            {
                tuple.Item1.Defaults.Add(tuple.Item2);
            }
        }
        if (raw.Length >= 2 && raw[0] == byte.MaxValue && raw[1] == 254)
        {
            codec = new UnicodeEncoding(false, true, true);
        }
        else if (raw.Length >= 2 && raw[0] == 254 && raw[1] == byte.MaxValue)
        {
            codec = new UnicodeEncoding(true, true, true);
        }
        else
        {
            codec = new UTF8Encoding(raw.Length >= 3 && raw[0] == 239 && raw[1] == 187 && raw[2] == 191, true);
        }
        bom = codec.GetPreamble();
        string text = codec.GetString(raw, bom.Length, raw.Length - bom.Length);
        Package.Check(!text.Contains('\0'), "Input.ini 的编码异常，已停止读取。");
        nl = (
            text.Contains("\r\n") ? "\r\n" : (text.Contains("\n") ? "\n" : (text.Contains("\r") ? "\r" : "\r\n"))
        );
        lines.AddRange(
            from Match m in Regex.Matches(text, "[^\\r\\n]*(?:\\r\\n|\\r|\\n)|[^\\r\\n]+$")
            select m.Value
        );
        bool flag = false;
        for (int num = 0; num < lines.Count; num++)
        {
            string text2 = lines[num].TrimEnd('\r', '\n');
            Match match = Heading.Match(text2);
            if (match.Success)
            {
                flag = string.Equals(
                    "[" + match.Groups[1].Value.Trim() + "]",
                    "[/Script/Engine.InputSettings]",
                    StringComparison.OrdinalIgnoreCase
                );
                if (flag)
                {
                    sectionExists = true;
                    end = num + 1;
                }
            }
            else
            {
                if (!flag)
                {
                    continue;
                }
                end = num + 1;
                if (!MapStart.IsMatch(text2))
                {
                    continue;
                }
                Package.Check(Record.IsMatch(text2), "发现非标准映射，已停止修改以保护原键位。行号 " + (num + 1));
                if (Record.Match(text2).Groups["type"].Value.Equals("Axis", StringComparison.OrdinalIgnoreCase))
                {
                    actualAxis = true;
                }
                else
                {
                    actualAction = true;
                }
                Tuple<BindAction, string> tuple2 = Read(text2, true);
                if (tuple2 != null)
                {
                    at.Add(num, tuple2);
                    if (!tuple2.Item1.Original.Contains(tuple2.Item2))
                    {
                        tuple2.Item1.Original.Add(tuple2.Item2);
                    }
                }
            }
        }
        Package.Check(
            sectionExists || !text.Trim().Any() || lines.Any((string l) => Heading.IsMatch(l.Trim())),
            "文件缺少有效配置节，未修改。"
        );
        foreach (BindAction action in Actions)
        {
            if (!(action.Axis ? actualAxis : actualAction))
            {
                action.Original.AddRange(action.Defaults);
            }
            action.Set(action.Original);
        }
    }

    private Tuple<BindAction, string> Read(string line, bool extra)
    {
        Match match = Record.Match(line);
        if (!match.Success)
        {
            return null;
        }
        bool flag = string.Equals(match.Groups["type"].Value, "Axis", StringComparison.OrdinalIgnoreCase);
        Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string[] array = match.Groups["body"].Value.Split(',');
        foreach (string input in array)
        {
            Match match2 = Field.Match(input);
            if (!match2.Success || dictionary.ContainsKey(match2.Groups[1].Value))
            {
                return null;
            }
            dictionary.Add(
                match2.Groups[1].Value,
                match2.Groups[2].Success ? match2.Groups[2].Value : match2.Groups[3].Value
            );
        }
        string value;
        string value2;
        if (
            !dictionary.TryGetValue("Key", out value)
            || !dictionary.TryGetValue(flag ? "AxisName" : "ActionName", out value2)
            || !ActionId.IsMatch(value2)
        )
        {
            return null;
        }
        if (flag)
        {
            string value3;
            double result;
            if (
                !dictionary.TryGetValue("Scale", out value3)
                || !double.TryParse(value3, NumberStyles.Float, CultureInfo.InvariantCulture, out result)
                || Math.Abs(result) != 1.0
            )
            {
                return null;
            }
            value2 += ((result > 0.0) ? "+" : "-");
        }
        BindAction value4;
        if (!items.TryGetValue(value2, out value4))
        {
            if (!extra || flag || value2.EndsWith("-"))
            {
                return null;
            }
            Group("其他", value2 + "|" + value2);
            value4 = items[value2];
        }
        BindKey value5;
        if (value4.Axis != flag || !BindKeys.ById.TryGetValue(value, out value5))
        {
            return null;
        }
        string text = "";
        if (!flag)
        {
            string[] array2 = new string[4] { "Ctrl", "Shift", "Alt", "Cmd" };
            foreach (string text2 in array2)
            {
                string value6;
                if (dictionary.TryGetValue("b" + text2, out value6))
                {
                    if (value6.Equals("true", StringComparison.OrdinalIgnoreCase) || value6 == "1")
                    {
                        text = text + text2 + "+";
                    }
                    else if (!value6.Equals("false", StringComparison.OrdinalIgnoreCase) && value6 != "0")
                    {
                        return null;
                    }
                }
            }
        }
        return Tuple.Create(value4, text + value5.Id);
    }

    internal byte[] Render()
    {
        List<string> list = new List<string>();
        HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool flag = !actualAction && Actions.Any((BindAction a) => !a.Axis && a.Dirty);
        bool flag2 = !actualAxis && Actions.Any((BindAction a) => a.Axis && a.Dirty);
        string[] stock = Stock;
        foreach (string text in stock)
        {
            if (text.StartsWith("AxisMappings") ? flag2 : flag)
            {
                Tuple<BindAction, string> tuple = Read(text, false);
                if (tuple == null || tuple.Item1.Keys.Contains(tuple.Item2))
                {
                    list.Add(text);
                }
            }
        }
        foreach (BindAction item in Actions.Where((BindAction x) => x.Dirty))
        {
            foreach (string item2 in item.Keys.Except(item.Original))
            {
                list.Add(item.Line(item2));
            }
        }
        StringBuilder stringBuilder = new StringBuilder();
        int num2 = (sectionExists ? end : lines.Count);
        for (int num3 = 0; num3 <= lines.Count; num3++)
        {
            if (num3 == num2 && list.Count != 0)
            {
                if (
                    stringBuilder.Length > 0
                    && stringBuilder[stringBuilder.Length - 1] != '\n'
                    && stringBuilder[stringBuilder.Length - 1] != '\r'
                )
                {
                    stringBuilder.Append(nl);
                }
                if (!sectionExists)
                {
                    stringBuilder.Append("[/Script/Engine.InputSettings]").Append(nl);
                }
                foreach (string item3 in list)
                {
                    stringBuilder.Append(item3).Append(nl);
                }
            }
            if (num3 == lines.Count)
            {
                break;
            }
            Tuple<BindAction, string> value;
            if (
                !at.TryGetValue(num3, out value)
                || !value.Item1.Dirty
                || (value.Item1.Keys.Contains(value.Item2) && hashSet.Add(value.Item1.Token + "|" + value.Item2))
            )
            {
                stringBuilder.Append(lines[num3]);
            }
        }
        byte[] array = bom.Concat(codec.GetBytes(stringBuilder.ToString())).ToArray();
        InputModel inputModel = new InputModel(array);
        foreach (BindAction action in Actions)
        {
            BindAction value2;
            Package.Check(
                (
                    inputModel.items.TryGetValue(action.Token, out value2)
                    && new HashSet<string>(value2.Keys).SetEquals(action.Keys)
                ) || (action.Keys.Count == 0 && value2 == null),
                "键位回读不一致，未写入。请保留至少一个有效映射。"
            );
        }
        return array;
    }

    internal string[] Shared(BindAction a, string[] proposed)
    {
        return (
            from t in Actions
            where t != a && t.Group != "其他" && t.Keys.Any(k => proposed.Any(p => BindKeys.Overlap(p, k)))
            select t.Title
        ).ToArray();
    }
}

internal sealed class InputStore
{
    internal readonly string PathName;

    internal readonly string Backup;

    internal InputModel Model;

    private byte[] snapshot;

    private bool existed;

    internal bool CanUndo
    {
        get { return File.Exists(Backup); }
    }

    internal static InputStore Open()
    {
        string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        Package.Check(!string.IsNullOrEmpty(folderPath), "找不到当前用户的本地配置目录。");
        return new InputStore(
            GamePath.Inside(folderPath, "EscapeTheBackrooms/Saved/Config/WindowsNoEditor/Input.ini")
        );
    }

    internal InputStore(string path)
    {
        PathName = System.IO.Path.GetFullPath(path);
        Backup = PathName + ".mmsjdy-keys.bak";
        Reload();
    }

    private static byte[] SafeRead(string path)
    {
        GamePath.NoLink(path);
        if (!File.Exists(path))
        {
            return new byte[0];
        }
        Package.Check(new FileInfo(path).Length <= 2097152, "Input.ini 过大，请检查文件。");
        return File.ReadAllBytes(path);
    }

    internal void Reload()
    {
        bool flag = File.Exists(PathName);
        byte[] raw = SafeRead(PathName);
        InputModel model = new InputModel(raw);
        snapshot = raw;
        Model = model;
        existed = flag;
    }

    private void CheckFresh()
    {
        GamePath.Idle();
        GamePath.NoLink(System.IO.Path.GetDirectoryName(PathName));
        GamePath.NoLink(Backup);
        Package.Check(
            File.Exists(PathName) == existed && snapshot.SequenceEqual(SafeRead(PathName)),
            "游戏配置已在其他地方更改。此次未写入，请核对最新键位后再试。"
        );
        Package.Check(
            !existed || (File.GetAttributes(PathName) & FileAttributes.ReadOnly) == 0,
            "Input.ini 已设为只读。请先取消只读，再保存键位。"
        );
    }

    // Stage only the selected game action. Keep the current model unchanged
    // if the file is stale, read-only, or the game is still running.
    internal void ReplaceBinding(string token, params string[] keys)
    {
        var action = Model.Actions.FirstOrDefault(a => a.Token == token && a.Group != "其他");
        Package.Check(action != null && Model.Changes == 0, "请重新读取按键文件。");
        Package.Check(keys != null && keys.Length > 0, "请至少保留一个按键。");
        var selected = BindKeys.Selection(action, keys);
        action.Set(selected);
        try { Apply(); }
        catch
        {
            action.Set(action.Original);
            throw;
        }
    }

    internal void Apply()
    {
        if (Model.Changes != 0)
        {
            Write(Model.Render());
        }
    }

    internal void Undo()
    {
        Package.Check(CanUndo, "没有按键备份。");
        byte[] array = SafeRead(Backup);
        new InputModel(array);
        Write(array);
    }

    private static void Stage(string name, byte[] bytes)
    {
        using (FileStream fileStream = new FileStream(name, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            fileStream.Write(bytes, 0, bytes.Length);
            fileStream.Flush(true);
        }
        Package.Check(SafeRead(name).SequenceEqual(bytes), "临时文件写入不完整。");
    }

    private void Write(byte[] data)
    {
        CheckFresh();
        if (snapshot.SequenceEqual(data))
        {
            return;
        }
        string directoryName = System.IO.Path.GetDirectoryName(PathName);
        Directory.CreateDirectory(directoryName);
        string text = PathName + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Stage(text, data);
            CheckFresh();
            var receipt=ManagedGames.Profile!=null ? new ConfigSnapshot(PathName) : null;
            if(receipt!=null)receipt.Record(existed,snapshot,data,existed || !CanUndo ? Backup : null);
            try
            {
                if (existed)
                {
                    File.Replace(text, PathName, Backup);
                }
                else
                {
                    if (!CanUndo) Stage(Backup, new byte[0]);
                    File.Move(text, PathName);
                }
            }
            catch
            {
                if(receipt!=null)receipt.CancelIfUnchanged(existed,snapshot);
                throw;
            }
            Package.Check(SafeRead(PathName).SequenceEqual(data), "键位校验失败，请检查备份文件。");
            Reload();
        }
        finally
        {
            if (File.Exists(text))
            {
                File.Delete(text);
            }
        }
    }
}

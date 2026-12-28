using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

internal partial class Studio
{
    internal sealed partial class DesktopWindow
    {
        global::Manager back;
        InputStore keysFile;
        Plan preview;
        int revision;
        bool backScanned, leftScanned;

        async void AutoLocate()
        {
            try
            {
                var result = await Task.Run(() =>
                {
                    var found = Finder.Find(null);
                    return new { manager=found, state=BackState(found) };
                });
                if (!closed && !backScanned)
                {
                    back = result.manager;
                    Send(new { kind="located", page="back", data=result.state });
                }
            }
            catch { /* No unambiguous Steam library. The folder picker remains available. */ }
            try
            {
                var result = await Task.Run(() =>
                {
                    string found = L4Pack.Detect();
                    if (String.IsNullOrWhiteSpace(found)) return null;
                    L4Pack.Validate(found,false);
                    return new { root=found, state=LeftState(found) };
                });
                if (!closed && !leftScanned && result != null)
                {
                    leftRoot = result.root;
                    leftSnapshot = result.state;
                    Send(new { kind="located", page="left", data=result.state });
                }
            }
            catch { }
        }

        static object BackState(global::Manager m)
        {
            var active = m.Detected();
            var installed = Enumerable.Range(0,Package.Modules.Count)
                .Where(i => active.Contains(Package.Modules[i].Key)).ToArray();
            return new { dir=m.Root, installed, scriptUpdate=m.NeedsScriptUpdate(active),
                undo=m.CanRestore || m.Pending, pending=m.Pending };
        }

        object LocateBack(string folder)
        {
            var found = Finder.Find(folder);
            var data = BackState(found);
            preview = null;
            back = found;
            return data;
        }

        object PrepareBack(int[] selected)
        {
            preview = null;
            Package.Check(back != null, "请先选择游戏目录。");
            Package.Check(selected != null && selected.Length <= Package.Modules.Count
                && selected.All(i => i >= 0 && i < Package.Modules.Count), "请选择有效的模组。");
            preview = back.Preview(selected.Distinct().Select(i => Package.Modules[i].Key).ToArray());
            return new { number=++revision, added=preview.Added, removed=preview.Removed,
                updated=preview.Updated, preserved=preview.Preserved, summary=preview.Summary,
                work=preview.Work.Select(x => new { file=x.A.Rel, op=x.Old=="-" ? "新增" : x.Next=="-" ? "移出" : "更新" }).ToArray() };
        }

        object ChangeBack(Request r)
        {
            Package.Check(back != null, "请先选择游戏目录。");
            var plan = preview;
            preview = null;
            if (r.action == "backRestore") back.Restore(Report);
            else
            {
                Package.Check(plan != null && plan.Work.Count > 0 && r.number == revision, "请重新核对这次变更。");
                back.Apply(plan,Report);
            }
            return BackState(back);
        }

        static string KeyText(BindKey key)
        {
            if (key.Category == "符号") return key.Text.Substring(key.Text.Length-1);
            if (key.Id=="Left" || key.Id=="Right" || key.Id=="Up" || key.Id=="Down")
                return key.Text.Substring(0,1);
            return key.Text;
        }

        static string FormatKey(string id)
        {
            string[] parts = id.Split('+');
            BindKey key;
            if (BindKeys.ById.TryGetValue(parts.Last(), out key)) parts[parts.Length-1] = KeyText(key);
            return String.Join(" + ",parts);
        }

        static string ParseKey(string label)
        {
            if (String.IsNullOrEmpty(label) || label.Length > 80) throw new InvalidDataException("无效按键。");
            var parts = label.Split(new[] { " + " }, StringSplitOptions.None);
            var mods = parts.Take(parts.Length-1).ToArray();
            var key = BindKeys.All.FirstOrDefault(k => KeyText(k) == parts.Last());
            if (key == null || mods.Distinct().Count() != mods.Length ||
                mods.Any(s => !(new[] { "Shift","Ctrl","Alt","Cmd" }).Contains(s)))
                throw new InvalidDataException("无法识别按键 " + label);
            parts[parts.Length-1] = key.Id;
            return String.Join("+",parts);
        }

        object KeysState()
        {
            if (keysFile == null) keysFile = InputStore.Open();
            return new { undo=keysFile.CanUndo, rows=keysFile.Model.Actions.Select(a => new {
                id=a.Token, values=a.Keys.Select(FormatKey).ToArray(), defaults=a.Defaults.Select(FormatKey).ToArray()
            }).ToArray() };
        }

        object EditBindings(Request r)
        {
            if (r.action == "keyReload") { keysFile = null; return KeysState(); }
            Package.Check(keysFile != null,"请重新读取按键文件。");
            if (r.action == "keyRestore") keysFile.Undo();
            else
            {
                var actions = keysFile.Model.Actions;
                Package.Check(r.names != null && r.rows != null && r.rows.Length == actions.Count &&
                    r.names.Length == actions.Count && r.names.Distinct().Count() == actions.Count, "按键配置不完整。");
                var pending = new Dictionary<BindAction,string[]>();
                for (int i = 0; i < r.rows.Length; i++)
                {
                    var a = keysFile.Model.Get(r.names[i]);
                    var list = r.rows[i];
                    Package.Check(list != null && list.Length <= 128, "单个操作绑定的按键过多。");
                    // Preserve unknown engine keys when the row has not been touched.
                    if (list.SequenceEqual(a.Keys.Select(FormatKey))) continue;
                    var parsed = list.Select(ParseKey).Distinct().ToArray();
                    Package.Check(!a.Axis || parsed.All(v => !v.Contains("+")), "移动方向不能使用组合键。");
                    pending.Add(a,parsed);
                }
                var old = pending.Keys.ToDictionary(a => a, a => a.Keys.ToArray());
                try
                {
                    foreach (var pair in pending) pair.Key.Set(pair.Value);
                    keysFile.Apply();
                }
                catch { foreach (var pair in old) pair.Key.Set(pair.Value); throw; }
            }
            return KeysState();
        }
    }
}

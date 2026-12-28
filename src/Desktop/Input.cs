using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32;
using PadMapping;
using Forms = System.Windows.Forms;

internal partial class Studio
{
    internal sealed partial class DesktopWindow
    {
        sealed class MacroData
        {
            public string name { get; set; }
            public string trigger { get; set; }
            public bool on { get; set; }
            public int target { get; set; }
            public string exe { get; set; }
            public int mode { get; set; }
            public int gap { get; set; }
            public int repeat { get; set; }
            public int hold { get; set; }
            public ActionData[] steps { get; set; }
        }
        sealed class ActionData
        {
            public int kind { get; set; }
            public string key { get; set; }
            public int ms { get; set; }
        }

        static string VKText(int key, int mods)
        {
            string text;
            if (key == 0) return "";
            if (key == 258) return "E + 鼠标左键";
            if (key == 256 || key == 257) text = key == 256 ? "滚轮向上" : "滚轮向下";
            else if (key == 16 || key == 17 || key == 18) text = new[] { "Shift","Ctrl","Alt" }[key-16];
            else if (BindKeys.Codes.TryGetValue((Forms.Keys)key, out text)) text = KeyText(BindKeys.ById[text]);
            else text = "VK " + key;
            return ((mods & 1)!=0 ? "Ctrl + " : "") + ((mods & 2)!=0 ? "Shift + " : "")
                + ((mods & 4)!=0 ? "Alt + " : "") + text;
        }

        static int VirtualKey(string input, out int mods)
        {
            mods = 0;
            if (String.IsNullOrEmpty(input)) return 0;
            if (input == "E + 鼠标左键") return 258;
            var parts = input.Split(new [] { " + " }, StringSplitOptions.None);
            foreach (var mod in parts.Take(parts.Length-1))
            {
                if (mod == "Ctrl") mods |= 1;
                else if (mod == "Shift") mods |= 2;
                else if (mod == "Alt") mods |= 4;
                else throw new InvalidDataException("无法识别组合键 " + input);
            }
            var key = parts.Last();
            if (key == "滚轮向上") return 256;
            if (key == "滚轮向下") return 257;
            if (key == "Ctrl") return 17;
            if (key == "Alt") return 18;
            if (key == "Shift") return 16;
            int number;
            if (key.StartsWith("VK ") && Int32.TryParse(key.Substring(3),out number) && number > 0
                && number < 255 && Profile.Valid(number)) return number;
            foreach (var item in BindKeys.Codes)
            {
                int k = (int)item.Key;
                if (k != 16 && k != 17 && k != 18 && KeyText(BindKeys.ById[item.Value]) == key) return k;
            }
            throw new InvalidDataException("无法识别按键 " + input);
        }

        static int PadKey(string key)
        {
            int mods, vk = VirtualKey(key, out mods);
            Package.Check(mods == 0 && Profile.Valid(vk), "手柄映射请选择单个按键。");
            return vk;
        }

        object PadState()
        {
            var state = testMode ? BusState.Missing : BusSetup.Detect();
            return new {
                driver=state == BusState.Ready, bundled=BusSetup.Bundled, driverState=state.ToString(),
                repair=!testMode && GameBarRepair.Active(), fresh=!File.Exists(Path.Combine(settings,"backrooms-pad-v1.txt")), enabled=pad.engine != null, dir=pad.profile.Mode, unit=pad.profile.Slot,
                maps=pad.profile.Keys.Select(x => x.Select(k => VKText(k,0)).ToArray()).ToArray()
            };
        }

        static readonly string[] Scopes = { "#etb", "#l4d2", "#all" };
        static object[] ToUi(IEnumerable<Preset> data)
        {
            return data.Select(p =>
            {
                int index = Array.IndexOf(Scopes,p.Target);
                return (object)new {
                    name=p.Name, target=index < 0 ? 3 : index, exe=index < 0 ? p.Target + ".exe" : "",
                    trigger=VKText(p.Trigger,p.Mods), mode=p.Mode, gap=p.Gap, repeat=p.Repeat,
                    hold=p.HoldMs, on=p.Included,
                    steps=p.Steps.Select(s => new object[]{ s.Kind, VKText(s.Key,s.Mods), s.Ms }).ToArray()
                };
            }).ToArray();
        }
        object[] Presets(bool left) { return ToUi(pad.macros.Draft(left)); }

        static List<Preset> ConvertMacros(MacroData[] macros)
        {
            Package.Check(macros != null && macros.Length <= 64,"按键宏列表不完整。");
            return macros.Select(m =>
            {
                Package.Check(m != null && m.target >= 0 && m.target <= 3 && m.steps != null && m.steps.Length <= 256,
                    "请检查按键宏的目标和动作。");
                string target = m.target < 3 ? Scopes[m.target] : (m.exe ?? "").Trim();
                if (m.target == 3)
                {
                    if (target.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)) target=target.Substring(0,target.Length-4);
                    Package.Check(!target.StartsWith("#") && target.Length > 0, "请选择有效的程序。");
                }
                var p = new Preset { Name=m.name, Target=target, Mode=m.mode, Repeat=m.repeat,
                    Gap=m.gap, HoldMs=m.hold, Included=m.on };
                p.Trigger=VirtualKey(m.trigger,out p.Mods);
                foreach (var step in m.steps)
                {
                    var s = new Step { Kind=step.kind, Ms=step.ms };
                    s.Key=VirtualKey(step.key, out s.Mods);
                    p.Steps.Add(s);
                }
                return p;
            }).ToList();
        }

        const string MacroFilter="Mimi-mods 按键宏 (*.mmkeys)|*.mmkeys";
        async Task<object> InputCommand(Request r)
        {
            switch (r.action)
            {
                case "padState": return await Task.Run(() => PadState());
                case "padStop": pad.Stop(); return new { enabled=false };
                case "padSave":
                    Package.Check(pad.engine == null,"请先停止手柄映射。");
                    Package.Check(r.number >= 0 && r.number < 2 && r.unit >= 0 && r.unit < 5
                        && r.rows != null && r.rows.Length == 2 && r.rows.All(a => a != null && a.Length == 24),
                        "请检查映射方向和手柄编号。");
                    pad.profile = new Profile { Mode=r.number, Slot=r.unit,
                        Keys=r.rows.Select(row => row.Select(PadKey).ToArray()).ToArray() };
                    if (r.flag) pad.Start(); else pad.Save();
                    return new { enabled=pad.engine != null };
                case "driver":
                    Package.Check(!testMode && BusSetup.Bundled, "当前版本不内置驱动，请使用官方发布的 ViGEmBus 安装包。");
                    return await Task.Run(() => BusSetup.Install().ToString());
                case "repair":
                    if (testMode) throw new OperationCanceledException();
                    var result = await Task.Run(() => GameBarRepair.Run(r.flag));
                    if (result == GameBarRepair.Result.Installed || result == GameBarRepair.Result.Occupied)
                        throw new InvalidOperationException("已有 Game Bar 或其他程序接管此链接，未更改设置。");
                    if (result != GameBarRepair.Result.Applied && result != GameBarRepair.Result.Restored
                        && result != GameBarRepair.Result.Already)
                        throw new InvalidOperationException("当前系统无法完成此操作，请检查 Game Bar 设置。");
                    return GameBarRepair.Active();
                case "macroStop": StopMacros(); return true;
                case "macroSave":
                    var list = ConvertMacros(r.macros);
                    if (r.flag) pad.macros.Start(list);
                    else
                    {
                        Package.Check(pad.macros.runner==null,"请先停用宏。");
                        pad.macros.Save(list);
                    }
                    return new { active=pad.macros.runner!=null };
                case "macroImport":
                    var open = new OpenFileDialog { Filter=MacroFilter, CheckFileExists=true, Multiselect=false };
                    if (open.ShowDialog(this)!=true) throw new OperationCanceledException();
                    var imported = MacroStore.Load(open.FileName);
                    Package.Check(imported != null && imported.Count > 0, "没有找到有效的按键宏。");
                    foreach (var m in imported) m.Included=false;
                    return ToUi(imported);
                case "macroExport":
                    var save = new SaveFileDialog { Filter=MacroFilter, FileName="我的按键宏.mmkeys",
                        AddExtension=true, DefaultExt=".mmkeys", OverwritePrompt=true };
                    if (save.ShowDialog(this)!=true) throw new OperationCanceledException();
                    Package.Check(String.Equals(Path.GetExtension(save.FileName),".mmkeys",StringComparison.OrdinalIgnoreCase),
                        "请使用 .mmkeys 扩展名。");
                    MacroStore.Save(save.FileName,ConvertMacros(r.macros));
                    return true;
                default: throw new InvalidOperationException();
            }
        }

        bool padWasOn, macroWasOn;
        void StopMacros()
        {
            pad.macros.Stop("全部宏已停用。", false);
            macroWasOn = false;
            Send(new { kind="inputs", padOn=pad.engine!=null, macroOn=false, note=pad.macros.message });
        }

        void TickInputs()
        {
            bool a = pad.engine != null, b = pad.macros.runner != null;
            if (a == padWasOn && b == macroWasOn) return;
            string message = !a && padWasOn ? padButton.ToolTip as string : !b && macroWasOn ? pad.macros.message : null;
            padWasOn=a;
            macroWasOn=b;
            Send(new { kind="inputs", padOn=a, macroOn=b, note=message });
        }

        Meter output;
        readonly DispatcherTimer meterClock = new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(65) };
        void FollowAudio(bool on)
        {
            if (!on) { DisposeAudio(); return; }
            if (output != null) return;
            try
            {
                output = new Meter();
                meterClock.Tick += Sample;
                meterClock.Start();
            }
            catch { AudioError(); }
        }
        void Sample(object sender, EventArgs args)
        {
            if (!IsVisible) return;
            try { Send(new { kind="level", value=output.Read() }); }
            catch { AudioError(); }
        }
        void AudioError() { DisposeAudio(); Send(new { kind="noAudio" }); }
        void DisposeAudio()
        {
            meterClock.Stop();
            meterClock.Tick -= Sample;
            if (output != null) output.Dispose();
            output=null;
        }
    }
}

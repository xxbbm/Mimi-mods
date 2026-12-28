using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace PadMapping
{
    internal sealed partial class MacroEditor
    {
        readonly MacroHub hub;
        internal readonly Window window;
        internal readonly List<Preset> list;
        readonly string opening;
        internal int index;
        internal Preset Current
        {
            get { return list[index]; }
        }
        bool dirty,
            updating;
        bool Live
        {
            get { return hub.runner != null; }
        }
        internal readonly Grid root = new Grid();
        readonly StackPanel choices = new StackPanel(),
            sequence = new StackPanel(),
            settings = new StackPanel();
        readonly ScrollViewer presets = new ScrollViewer(),
            timeline = new ScrollViewer();
        readonly TextBlock status = Text("", 13, "Dim", true),
            msg = Text("", 13, "Muted"),
            count = Text("", 12, "Dim"),
            duration = Text("", 12, "Dim");
        readonly Border light = Tile(null, "Dim", 4);
        readonly TextBox title = new TextBox
        {
            MaxLength = 24,
            FontWeight = FontWeights.SemiBold,
            FontSize = 16,
        };
        readonly ComboBox scope = new ComboBox();
        readonly Button[] modes = new Button[3];
        Button import,
            export,
            addMacro,
            save,
            start,
            duplicate,
            remove,
            trigger,
            record,
            insert,
            pause,
            clear,
            preview;
        TextBox repetitions,
            hold,
            gap;
        TextBlock selectedKey;
        readonly Grid editor = Cols(0);
        readonly StackPanel timings = new StackPanel { Orientation = Orientation.Horizontal };

        internal static TextBlock Text(string s, double size = 13, string ink = "Txt", bool bold = false)
        {
            var b = new TextBlock
            {
                Text = s,
                FontSize = size,
                VerticalAlignment = VerticalAlignment.Center,
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            b.SetResourceReference(TextBlock.ForegroundProperty, ink);
            return b;
        }

        internal static Button ButtonFor(string s, Action a, string style = "Soft")
        {
            var b = new Button
            {
                Content = s,
                Style = (Style)Application.Current.FindResource(style),
                VerticalAlignment = VerticalAlignment.Center,
            };
            AutomationProperties.SetName(b, s);
            b.Click += delegate
            {
                a();
            };
            return b;
        }

        static void Caption(Button b, string s)
        {
            b.Content = s;
            AutomationProperties.SetName(b, s);
        }

        static void Paint(Button b, bool selected)
        {
            b.SetResourceReference(Control.ForegroundProperty, selected ? "Accent" : "Muted");
            b.SetResourceReference(Control.BackgroundProperty, selected ? "Glow" : "Well");
            b.SetResourceReference(Control.BorderBrushProperty, selected ? "Accent" : "Line");
            b.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
        }

        static Border Tile(UIElement what, string color, int rad)
        {
            var b = new Border { Child = what, CornerRadius = new CornerRadius(rad) };
            b.SetResourceReference(Border.BackgroundProperty, color);
            return b;
        }

        static GridLength Units(double w)
        {
            return w == 0 ? new GridLength(1, GridUnitType.Star)
                : w < 0 ? GridLength.Auto
                : new GridLength(w);
        }

        static Grid Cols(params double[] dims)
        {
            var g = new Grid();
            foreach (double w in dims)
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = Units(w) });
            return g;
        }

        static void Rows(Grid g, params double[] dims)
        {
            foreach (double n in dims)
                g.RowDefinitions.Add(new RowDefinition { Height = Units(n) });
        }

        static void Put(Grid g, UIElement el, int x, int y = 0)
        {
            Grid.SetColumn(el, x);
            Grid.SetRow(el, y);
            g.Children.Add(el);
        }

        static void Space(FrameworkElement el, double l, double t = 0, double r = 0, double b = 0)
        {
            el.Margin = new Thickness(l, t, r, b);
        }

        static void Width(Button b, double width)
        {
            b.Width = width;
            b.Padding = new Thickness(5, 0, 5, 0);
        }

        static void Hint(FrameworkElement el, string s)
        {
            el.ToolTip = s;
            AutomationProperties.SetHelpText(el, s);
        }

        static void Scroll(ScrollViewer v, UIElement u)
        {
            v.Content = u;
            v.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
            v.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        }

        internal static string Label(int k)
        {
            if (k == 0)
                return "点击绑定";
            if (k == 258)
                return "E + 鼠标左键";
            if (k == 17)
                return "Ctrl";
            if (k == 16)
                return "Shift";
            if (k == 18)
                return "Alt";
            if (k == 9)
                return "Tab";
            if (k == 27)
                return "Esc";
            return Editor.Name(k);
        }

        static string Combo(int key, int mods)
        {
            return ((mods & 1) > 0 ? "Ctrl + " : "")
                + ((mods & 2) > 0 ? "Shift + " : "")
                + ((mods & 4) > 0 ? "Alt + " : "")
                + Label(key);
        }

        static string ScopeName(string s)
        {
            return s == "#etb" ? "逃离后室"
                : s == "#l4d2" ? "求生之路 2"
                : s == "#all" ? "所有前台程序"
                : s + ".exe";
        }

        static string ModeName(int i)
        {
            return i == 0 ? "按次执行"
                : i == 1 ? "按住连发"
                : "开关循环";
        }

        void Note(string text, bool error = false)
        {
            msg.Text = text;
            msg.ToolTip = text;
            msg.SetResourceReference(TextBlock.ForegroundProperty, error ? "Bad" : "Muted");
        }

        static void Line(Grid grid, int x, int y, bool vertical = false)
        {
            var l = Tile(null, "Line", 0);
            if (vertical)
                l.Width = 1;
            else
                l.Height = 1;
            Put(grid, l, x, y);
        }

        static TextBox Number(
            int value,
            int low,
            int high,
            Action<int> set,
            string name,
            Predicate<int> accepts = null
        )
        {
            var t = new TextBox
            {
                Text = value.ToString(),
                Width = 64,
                MaxLength = high.ToString().Length,
                Padding = new Thickness(3),
                TextAlignment = TextAlignment.Center,
                FontSize = 13,
            };
            AutomationProperties.SetName(t, name);
            Hint(t, name + "  ·  " + low + " – " + high);
            t.GotKeyboardFocus += delegate
            {
                t.SelectAll();
            };
            t.PreviewTextInput += delegate(object o, TextCompositionEventArgs e)
            {
                e.Handled = e.Text.Any(c => c < '0' || c > '9');
            };
            t.TextChanged += delegate
            {
                int n;
                if (int.TryParse(t.Text, out n) && n >= low && n <= high && (accepts == null || accepts(n)))
                {
                    t.SetResourceReference(Control.BorderBrushProperty, "Line");
                    value = n;
                    set(n);
                }
                else
                    t.SetResourceReference(Control.BorderBrushProperty, "Bad");
            };
            t.LostKeyboardFocus += delegate
            {
                if (t.Text != value.ToString())
                    t.Text = value.ToString();
            };
            return t;
        }

        internal MacroEditor(MacroHub parent, bool l4)
        {
            hub = parent;
            opening = l4 ? "#l4d2" : "#etb";
            list = hub.Draft(l4);
            int i = list.FindIndex(p => p.Target == opening);
            index = i >= 0 ? i : 0;
            var area = SystemParameters.WorkArea;
            window = new Window
            {
                Title = "Mimi-mods · 按键宏",
                Owner = hub.owner,
                Icon = hub.owner.Icon,
                ShowInTaskbar = false,
                FontFamily = hub.owner.FontFamily,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                UseLayoutRounding = true,
                Width = Math.Min(928, area.Width - 18),
                Height = Math.Min(694, area.Height - 18),
                MinWidth = Math.Min(814, area.Width - 18),
                MinHeight = Math.Min(533, area.Height - 18),
            };
            window.SetResourceReference(Window.BackgroundProperty, "Bg");
            root.SetResourceReference(Grid.BackgroundProperty, "Bg");
            window.Content = root;
            var sheet = Cols(0);
            Rows(sheet, 64, 1, 0, 1, 68);
            root.Children.Add(sheet);
            var head = Cols(-1, 0, -1, -1, -1);
            Space(head, 22, 0, 22);
            var mark = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M0 10L5 10L9 0L14 20L18 10H24"),
                StrokeThickness = 2.6,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                VerticalAlignment = VerticalAlignment.Center,
            };
            mark.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Accent");
            Space(mark, 0, 0, 12);
            Put(head, mark, 0);
            Put(head, Text("按键宏", 21, "Txt", true), 1);
            light.Width = light.Height = 8;
            Space(light, 0, 0, 8);
            Put(head, light, 2);
            status.MaxWidth = 270;
            Put(head, status, 3);
            var panic = ButtonFor(
                "F12  紧急停用",
                delegate
                {
                    if (Live)
                        hub.Stop("已停止全部宏。", false);
                },
                "Soft"
            );
            Space(panic, 16);
            panic.SetResourceReference(Control.ForegroundProperty, "Bad");
            Hint(panic, "随时按 F12 停止全部宏，需重新启用才能再次触发");
            Put(head, panic, 4);
            Put(sheet, head, 0);
            Line(sheet, 0, 1);
            var body = Cols(205, 1, 0);
            Put(sheet, body, 0, 2);
            var side = Cols(0);
            Rows(side, 56, 0, -1);
            var cap = Cols(-1, 0, -1);
            Space(cap, 16, 0, 12);
            Put(cap, Text("我的宏", 15, "Txt", true), 0);
            Space(count, 8);
            Put(cap, count, 1);
            addMacro = ButtonFor("＋ 新建", New, "Bare");
            addMacro.SetResourceReference(Control.ForegroundProperty, "Accent");
            Put(cap, addMacro, 2);
            Put(side, cap, 0);
            Scroll(presets, choices);
            Space(presets, 9, 0, 7);
            Put(side, presets, 0, 1);
            var guide = new StackPanel();
            Put(side, guide, 0, 2);
            var desc = Text("勾选要一起启用的宏。\n每次只播放一条。", 12, "Dim");
            desc.LineHeight = 19;
            Space(desc, 16, 8, 12, 8);
            guide.Children.Add(desc);
            var io = Cols(0, 8, 0);
            Space(io, 14, 0, 14, 12);
            import = ButtonFor("导入", Import);
            export = ButtonFor("导出", Export);
            Hint(import, "从 .mmkeys 文件载入宏，检查后手动勾选并启用");
            Hint(export, "导出整套配置到 U 盘，换电脑后可再导入");
            Put(io, import, 0);
            Put(io, export, 2);
            guide.Children.Add(io);
            Put(body, side, 0);
            Line(body, 1, 0, true);
            Space(editor, 20, 15, 20, 12);
            Rows(editor, -1, 1, 52, 0, -1);
            Put(body, editor, 2);
            var name = Cols(0, -1, -1);
            AutomationProperties.SetName(title, "宏名称");
            title.TextChanged += delegate
            {
                if (!updating)
                {
                    Current.Name = title.Text;
                    Dirty();
                    Choices();
                }
            };
            duplicate = ButtonFor("复制", Duplicate, "Bare");
            remove = ButtonFor("删除", Delete, "Bare");
            Space(duplicate, 9);
            Put(name, title, 0);
            Put(name, duplicate, 1);
            Put(name, remove, 2);
            settings.Children.Add(name);
            var keys = Cols(0, 14, 0);
            Space(keys, 0, 13, 0, 10);
            var hot = new StackPanel();
            var target = new StackPanel();
            var top = Text("触发键", 12, "Muted", true);
            Space(top, 0, 0, 0, 5);
            hot.Children.Add(top);
            trigger = ButtonFor(
                "点击绑定",
                delegate
                {
                    Capture(-1);
                }
            );
            trigger.Height = 35;
            trigger.Padding = new Thickness(6, 0, 6, 0);
            Hint(trigger, "支持键盘、组合键及鼠标按键。触发键仍会传给原程序。");
            hot.Children.Add(trigger);
            top = Text("生效窗口", 12, "Muted", true);
            Space(top, 0, 0, 0, 5);
            target.Children.Add(top);
            scope.Height = 35;
            AutomationProperties.SetName(scope, "生效窗口");
            scope.SelectionChanged += ScopeChanged;
            target.Children.Add(scope);
            Put(keys, hot, 0);
            Put(keys, target, 2);
            settings.Children.Add(keys);
            var play = Cols(0, -1);
            Space(play, 0, 2, 0, 14);
            var segment = new StackPanel { Orientation = Orientation.Horizontal };
            for (int n = 0; n < 3; n++)
            {
                int v = n;
                var b = modes[n] = ButtonFor(
                    ModeName(n),
                    delegate
                    {
                        if (Current.Mode == v)
                            return;
                        Current.Mode = v;
                        NormalizeTiming(Current, true);
                        Dirty();
                        Timing();
                        Choices();
                    }
                );
                Width(b, 74);
                Space(b, 0, 0, 5);
                Hint(
                    b,
                    n == 0 ? "按一次触发键，执行设定的次数"
                        : n == 1 ? "按住触发键重复执行，松开立即停止。可设置长按多久才开始。"
                        : "按一下开始循环，再按一下停止"
                );
                segment.Children.Add(b);
            }
            Put(play, segment, 0);
            Put(play, timings, 1);
            settings.Children.Add(play);
            Put(editor, settings, 0);
            Line(editor, 0, 1);
            var tools = Cols(-1, 0, -1, -1, -1, -1);
            Put(tools, Text("动作序列", 14, "Txt", true), 0);
            record = ButtonFor(
                "● 录制",
                delegate
                {
                    Capture(-2);
                }
            );
            record.SetResourceReference(Control.ForegroundProperty, "Accent");
            Hint(record, "在本面板录制键鼠事件并追加到序列末尾");
            insert = ButtonFor(
                "＋ 按键",
                delegate
                {
                    Capture(-3);
                }
            );
            pause = ButtonFor(
                "＋ 等待",
                delegate
                {
                    Append(new Step { Kind = 3, Ms = 100 });
                }
            );
            clear = ButtonFor("清空", Clear, "Bare");
            int k = 2;
            foreach (var b in new[] { record, insert, pause, clear })
            {
                Space(b, 6);
                b.Padding = new Thickness(10, 0, 10, 0);
                Put(tools, b, k++);
            }
            Put(editor, tools, 0, 2);
            Scroll(timeline, sequence);
            Put(editor, timeline, 0, 3);
            var info = Cols(0, -1);
            Space(info, 0, 8);
            Put(info, duration, 0);
            preview = ButtonFor("▷ 预览一轮", Preview, "Bare");
            Hint(preview, "仅高亮步骤，不发送实际按键");
            Put(info, preview, 1);
            Put(editor, info, 0, 4);
            Line(sheet, 0, 3);
            var bottom = Cols(0, -1, -1, -1);
            Space(bottom, 20, 0, 20);
            msg.TextWrapping = TextWrapping.Wrap;
            msg.LineHeight = 19;
            msg.MaxHeight = 58;
            Space(msg, 0, 0, 10);
            Put(bottom, msg, 0);
            var close = ButtonFor(
                "关闭",
                delegate
                {
                    window.Close();
                },
                "Bare"
            );
            Put(bottom, close, 1);
            save = ButtonFor("保存配置", Save);
            save.Height = 38;
            Space(save, 8);
            Put(bottom, save, 2);
            start = ButtonFor("保存并启用", Toggle, "Primary");
            start.MinWidth = 120;
            Space(start, 10);
            Put(bottom, start, 3);
            Put(sheet, bottom, 0, 4);
            MakeCapture();
            window.Closing += Closing;
            window.Closed += delegate
            {
                timer.Stop();
                showTimer.Stop();
            };
            Refresh();
        }

        internal void RefreshStatus()
        {
            status.Text = Live ? hub.runner.Status : "未启用";
            status.SetResourceReference(TextBlock.ForegroundProperty, Live ? "Good" : "Muted");
            light.SetResourceReference(Border.BackgroundProperty, Live ? "Good" : "Off");
        }

        internal void Refresh()
        {
            StopPreview();
            updating = true;
            title.Text = Current.Name;
            import.IsEnabled =
                title.IsEnabled =
                duplicate.IsEnabled =
                trigger.IsEnabled =
                scope.IsEnabled =
                save.IsEnabled =
                    !Live;
            remove.IsEnabled = !Live && list.Count > 1;
            addMacro.IsEnabled = duplicate.IsEnabled = !Live && list.Count < 24;
            settings.IsEnabled = sequence.IsEnabled = !Live;
            Caption(start, Live ? "停用全部宏" : "保存并启用");
            Caption(trigger, Combo(Current.Trigger, Current.Mods));
            ScopeOptions();
            Choices();
            Timing();
            DrawSteps();
            RefreshStatus();
            updating = false;
            Guidance();
        }

        void Guidance()
        {
            var p = Current;
            if (hub.bad && !string.IsNullOrEmpty(hub.message))
            {
                Note(hub.message, true);
                return;
            }
            string state = string.IsNullOrEmpty(hub.message) ? (dirty ? "有未保存的修改。" : "") : hub.message;
            string guide = "";
            if (p.Mode == 1 && p.HoldMs > 0 && p.Trigger != 0)
            {
                bool rapid =
                    p.Trigger == 69
                    && p.Mods == 0
                    && p.Steps.Count == 1
                    && p.Steps[0].Key == 69
                    && p.Steps[0].Mods == 0
                    && p.Steps[0].Kind == 0;
                guide = rapid
                    ? "短按 E 正常使用，长按 " + p.HoldMs + " ms 后连点 E，松开即停。"
                    : "短按保留原操作，长按 " + p.HoldMs + " ms 后循环执行，松开即停。";
            }
            else if (p.Trigger == 258)
            {
                guide = "按住 E 和左键连发，松开任意一个即停。";
                if (state.Length == 0)
                    guide += "\n若游戏漏按，可将按住时长和轮间隔调到 10–20 ms。";
            }
            else if (p.Mode == 1 && p.Trigger == 69 && p.Mods == 0 && p.Steps.Any(s => s.Key == 69))
                guide = "要用 E 连点自身，请将长按时间设为 50–5000 ms。";
            if (guide.Length > 0)
                Note(state.Length > 0 ? state + "\n" + guide : guide);
            else
                Note(state.Length > 0 ? state : "仅在选定窗口位于前台时生效。切换窗口即停，原按键仍会传给游戏。");
        }

        void ScopeOptions()
        {
            bool before = updating;
            updating = true;
            scope.Items.Clear();
            scope.Items.Add("逃离后室");
            scope.Items.Add("求生之路 2");
            scope.Items.Add("所有前台程序");
            scope.Items.Add("选择其他程序…");
            var t = Current.Target;
            int key =
                t == "#etb" ? 0
                : t == "#l4d2" ? 1
                : t == "#all" ? 2
                : 4;
            if (key == 4)
                scope.Items.Add(ScopeName(t));
            scope.SelectedIndex = key;
            scope.ToolTip = "按前台进程名匹配。" + ScopeName(t);
            updating = before;
        }

        void ScopeChanged(object sender, SelectionChangedEventArgs args)
        {
            if (updating || scope.SelectedIndex < 0)
                return;
            string next = Current.Target;
            int selected = scope.SelectedIndex;
            if (selected == 3)
            {
                var choose = new OpenFileDialog
                {
                    Title = "选择要使用此宏的程序",
                    Filter = "程序 (*.exe)|*.exe",
                    CheckFileExists = true,
                    Multiselect = false,
                };
                if (choose.ShowDialog(window) == true)
                    next = Path.GetFileNameWithoutExtension(choose.FileName);
            }
            else if (selected < 3)
                next = new[] { "#etb", "#l4d2", "#all" }[selected];
            if (next != Current.Target)
            {
                Current.Target = next;
                Dirty();
                Choices();
            }
            ScopeOptions();
            Note(
                next == "#all"
                    ? "此宏将在所有前台程序中生效，安装器自身除外。切换窗口即停。"
                    : "仅当 " + ScopeName(next) + " 位于前台时生效。",
                next == "#all"
            );
        }

        static void NormalizeTiming(Preset p, bool newBinding)
        {
            if (p.Mode != 1)
                p.HoldMs = 0;
            else if (
                newBinding
                && p.Trigger == 69
                && p.Mods == 0
                && p.HoldMs == 0
                && p.Steps.Any(s => s.Key == 69)
            )
                p.HoldMs = 300;
            p.Gap = Math.Max(MinimumGap(p), p.Gap);
        }

        static int MinimumGap(Preset p)
        {
            return p.Trigger == 258 || p.LongE ? 1 : 10;
        }

        void UpdateGap(Preset p)
        {
            int minimum = MinimumGap(p);
            Hint(gap, "轮间隔（毫秒）  ·  " + minimum + " – 60000");
            if (p.Gap < minimum)
                gap.Text = minimum.ToString();
        }

        void Timing()
        {
            var p = Current;
            for (int n = 0; n < 3; n++)
            {
                modes[n].IsEnabled = p.Trigger != 258 || n == 1;
                Paint(modes[n], n == p.Mode);
            }
            timings.Children.Clear();
            hold = repetitions = null;
            if (p.Mode == 0)
            {
                repetitions = Number(
                    p.Repeat,
                    1,
                    999,
                    delegate(int n)
                    {
                        p.Repeat = n;
                        Dirty();
                        Summary();
                    },
                    "执行次数"
                );
                repetitions.Width = 49;
                timings.Children.Add(repetitions);
                var x = Text("次", 12, "Muted");
                Space(x, 5, 0, 10);
                timings.Children.Add(x);
            }
            else if (p.Mode == 1)
            {
                string help =
                    p.Trigger == 69 && p.Mods == 0 && p.Steps.Any(s => s.Key == 69)
                        ? "用 E 连点自身时可设为 50–5000 ms。短按正常使用，按满设定时间开始连点，松开即停。"
                        : "设为 0 时按下就连发。设为 50–5000 ms 时，短按保留原操作，长按到指定时间才连发，松开即停。";
                var label = Text("长按", 12, "Muted");
                Space(label, 0, 0, 5);
                Hint(label, help);
                timings.Children.Add(label);
                hold = Number(
                    p.HoldMs,
                    0,
                    5000,
                    delegate(int n)
                    {
                        if (n == p.HoldMs)
                            return;
                        p.HoldMs = n;
                        UpdateGap(p);
                        Dirty();
                        if (selectedKey != null)
                            selectedKey.Text = KeySummary(p);
                    },
                    "长按时间（毫秒）",
                    n => n == 0 || n >= 50
                );
                hold.Width = 52;
                Hint(hold, help);
                timings.Children.Add(hold);
                var unit = Text("ms", 12, "Dim");
                Space(unit, 5, 0, 14);
                timings.Children.Add(unit);
            }
            var l = Text("轮间隔", 12, "Muted");
            Space(l, 0, 0, 6);
            timings.Children.Add(l);
            gap = Number(
                p.Gap,
                1,
                60000,
                delegate(int n)
                {
                    p.Gap = n;
                    Dirty();
                    Summary();
                },
                "轮间隔（毫秒）",
                n => n >= MinimumGap(p)
            );
            UpdateGap(p);
            timings.Children.Add(gap);
            l = Text("ms", 12, "Dim");
            Space(l, 5);
            timings.Children.Add(l);
            Summary();
        }

        static string KeySummary(Preset p)
        {
            var key =
                p.Trigger == 0 ? "未绑定"
                : p.Trigger == 258 ? "E + 左键"
                : Combo(p.Trigger, p.Mods);
            return p.Mode == 1 && p.HoldMs > 0
                ? key + " · 长按 " + p.HoldMs + " ms"
                : key + "  /  " + ModeName(p.Mode);
        }

        void Choices()
        {
            choices.Children.Clear();
            count.Text = list.Count.ToString();
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                int id = i;
                var row = Cols(30, 0);
                row.Height = 78;
                var check = new CheckBox
                {
                    IsChecked = p.Included,
                    IsEnabled = !Live,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                };
                check.Click += delegate
                {
                    p.Included = check.IsChecked == true;
                    Dirty();
                };
                AutomationProperties.SetName(check, "启用 " + p.Name);
                Hint(check, "是否随本次配置一起启用");
                Put(row, check, 0);
                var b = ButtonFor(
                    p.Name,
                    delegate
                    {
                        if (index != id)
                        {
                            index = id;
                            Refresh();
                            timeline.ScrollToTop();
                        }
                    },
                    "Bare"
                );
                b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                b.Padding = new Thickness(3, 0, 4, 0);
                b.Height = 76;
                var wrap = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                var name = Text(
                    string.IsNullOrWhiteSpace(p.Name) ? "未命名" : p.Name,
                    14,
                    id == index ? "Accent" : "Txt",
                    true
                );
                var key = Text(KeySummary(p), 12, "Muted");
                Space(key, 0, 4);
                if (id == index)
                    selectedKey = key;
                var context = Text(ScopeName(p.Target), 12, p.Target == "#all" ? "Bad" : "Dim");
                Space(context, 0, 2);
                wrap.Children.Add(name);
                wrap.Children.Add(key);
                wrap.Children.Add(context);
                b.Content = wrap;
                Hint(b, p.Name + "  ·  " + ScopeName(p.Target));
                Put(row, b, 1);
                var back = Tile(row, id == index ? "Glow" : "Bg", 7);
                Space(back, 0, 0, 3, 4);
                choices.Children.Add(back);
            }
        }

        void Dirty()
        {
            if (updating)
                return;
            dirty = true;
            StopPreview();
            hub.message = "";
            hub.bad = false;
            Guidance();
        }

        const string FileFilter = "Mimi-mods 按键宏 (*.mmkeys)|*.mmkeys";

        void Import()
        {
            if (Live)
                return;
            var choose = new OpenFileDialog
            {
                Title = "导入按键宏",
                Filter = FileFilter,
                CheckFileExists = true,
                Multiselect = false,
                InitialDirectory = AppDomain.CurrentDomain.BaseDirectory,
            };
            if (choose.ShowDialog(window) != true)
                return;
            try
            {
                var items = MacroStore.Load(choose.FileName);
                if (items == null)
                    throw new IOException("找不到配置文件。");
                if (
                    !Confirm(
                        "用文件里的 "
                            + items.Count
                            + " 条宏替换当前列表？\n导入后默认全部取消勾选。点击保存前，本机原配置不变。"
                    )
                )
                    return;
                ApplyImport(items);
            }
            catch (Exception ex)
            {
                Note(ex.Message, true);
            }
        }

        void ApplyImport(List<Preset> items)
        {
            if (Live)
                return;
            list.Clear();
            foreach (var p in items)
            {
                p.Included = false;
                list.Add(p);
            }
            index = 0;
            Dirty();
            Refresh();
            presets.ScrollToTop();
            timeline.ScrollToTop();
            Note("已导入 " + items.Count + " 条宏。请检查动作和生效窗口，再勾选要启用的宏。");
        }

        void Export()
        {
            var choose = new SaveFileDialog
            {
                Title = "导出全部按键宏",
                Filter = FileFilter,
                DefaultExt = ".mmkeys",
                AddExtension = true,
                OverwritePrompt = true,
                FileName = "我的按键宏.mmkeys",
                InitialDirectory = AppDomain.CurrentDomain.BaseDirectory,
            };
            if (choose.ShowDialog(window) != true)
                return;
            try
            {
                if (
                    !string.Equals(
                        Path.GetExtension(choose.FileName),
                        ".mmkeys",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                    throw new IOException("请使用 .mmkeys 扩展名。");
                MacroStore.Save(choose.FileName, list);
                Note("已导出 " + list.Count + " 条宏到 " + choose.FileName + "。");
            }
            catch (Exception ex)
            {
                Note(ex.Message, true);
            }
        }

        void New()
        {
            if (list.Count >= 24)
                return;
            list.Add(
                new Preset
                {
                    Name = "新建宏 " + (list.Count + 1),
                    Target = opening,
                    Included = true,
                    Repeat = 1,
                    Gap = 100,
                }
            );
            SelectLast();
        }

        void Duplicate()
        {
            if (list.Count >= 24)
                return;
            var copy = Current.Copy();
            copy.Name = copy.Name.Substring(0, Math.Min(copy.Name.Length, 20)) + " 副本";
            copy.Trigger = copy.Mods = 0;
            copy.Included = false;
            NormalizeTiming(copy, false);
            list.Add(copy);
            SelectLast();
        }

        void SelectLast()
        {
            index = list.Count - 1;
            Dirty();
            Refresh();
            presets.ScrollToBottom();
            timeline.ScrollToTop();
            title.Focus();
            title.SelectAll();
        }

        bool Confirm(string message)
        {
            return MessageBox.Show(
                    window,
                    message,
                    "按键宏",
                    MessageBoxButton.OKCancel,
                    MessageBoxImage.Question,
                    MessageBoxResult.Cancel
                ) == MessageBoxResult.OK;
        }

        void Clear()
        {
            if (Confirm("清空当前宏的全部动作？"))
            {
                Current.Steps.Clear();
                Dirty();
                DrawSteps();
            }
        }

        void Delete()
        {
            if (list.Count < 2 || !Confirm("删除“" + Current.Name + "”？"))
                return;
            list.RemoveAt(index);
            index = Math.Min(index, list.Count - 1);
            Dirty();
            Refresh();
        }

        void Save()
        {
            try
            {
                hub.Save(list);
                dirty = false;
                Note("已保存配置，点击“保存并启用”后生效。");
            }
            catch (Exception e)
            {
                Note(e.Message, true);
            }
        }

        internal void Toggle()
        {
            StopPreview();
            if (Live)
            {
                hub.Stop("已停用全部宏，可以继续编辑。", false);
                return;
            }
            try
            {
                hub.Start(list);
                dirty = false;
            }
            catch (Exception e)
            {
                Note(e.GetBaseException().Message, true);
            }
        }

        void Closing(object o, System.ComponentModel.CancelEventArgs e)
        {
            if (capturing)
            {
                Cancel();
                e.Cancel = true;
                return;
            }
            if (dirty)
            {
                var result = MessageBox.Show(
                    window,
                    "要保存这次修改的宏吗？",
                    "按键宏",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Question
                );
                if (result == MessageBoxResult.Cancel)
                    e.Cancel = true;
                if (result == MessageBoxResult.Yes)
                {
                    Save();
                    e.Cancel = dirty;
                }
            }
        }
    }
}

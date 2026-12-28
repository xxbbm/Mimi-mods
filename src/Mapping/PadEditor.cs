using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace PadMapping
{
    public sealed class Manager
    {
        readonly Window owner;
        readonly Button entry;
        readonly string path;
        string warning;
        internal Profile profile;
        internal Engine engine;
        internal MacroHub macros;
        internal Editor editor;
        readonly DispatcherTimer monitor = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };

        public Manager(Window owner, Button entry, string directory)
        {
            this.owner = owner;
            this.entry = entry;
            path = Path.Combine(directory, "backrooms-pad-v1.txt");
            try
            {
                profile = Profile.Load(path);
            }
            catch
            {
                profile = new Profile();
                warning = "配置文件异常，保存会覆盖旧配置。";
            }
            entry.Click += delegate
            {
                Show();
            };
            owner.Closed += delegate
            {
                Stop();
            };
            monitor.Tick += delegate
            {
                if (engine != null && engine.Failure != null)
                {
                    warning = engine.Failure;
                    Stop();
                    if (editor != null)
                        editor.Refresh(warning, true);
                    else
                        entry.ToolTip = warning;
                }
            };
            entry.Tag = this;
            macros = new MacroHub(this, owner, entry, directory);
        }

        internal void Show()
        {
            editor = new Editor(this, owner);
            if (warning != null)
                editor.Refresh(warning, true);
            try
            {
                editor.dialog.ShowDialog();
            }
            finally
            {
                editor = null;
            }
        }

        internal void Save()
        {
            profile.Save(path);
            warning = null;
        }

        internal void Start()
        {
            if (profile.Count == 0)
                throw new Exception("请先绑定至少一个按键。");
            MacroHub.Conflicts(macros.armed, profile);
            Save();
            engine = new Engine(owner, profile);
            monitor.Start();
            State(true);
        }

        internal void Stop()
        {
            monitor.Stop();
            if (engine != null)
            {
                engine.Dispose();
                engine = null;
            }
            State(false);
        }

        void State(bool on)
        {
            string label = on ? "手柄映射 · 已启用" : "手柄映射";
            var line = entry.Content as StackPanel;
            if (line != null)
                ((TextBlock)line.Children[1]).Text = label;
            AutomationProperties.SetName(entry, label);
            entry.ToolTip = on ? "打开设置可停止映射。切出游戏时自动暂停。" : "设置键鼠和手柄之间的映射";
        }
    }

    internal sealed partial class Editor
    {
        static readonly string[] names =
        {
            "A",
            "B",
            "X",
            "Y",
            "LB   左肩键",
            "RB   右肩键",
            "LT   左扳机",
            "RT   右扳机",
            "Back   返回",
            "Start   菜单",
            "LS   左摇杆按下",
            "RS   右摇杆按下",
            "十字键   ↑",
            "十字键   ↓",
            "十字键   ←",
            "十字键   →",
            "左摇杆   ↑",
            "左摇杆   ↓",
            "左摇杆   ←",
            "左摇杆   →",
            "右摇杆   ↑",
            "右摇杆   ↓",
            "右摇杆   ←",
            "右摇杆   →",
        };
        readonly Manager host;
        readonly Profile p;
        internal readonly Window dialog;
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(65) };
        Controller controller = new Controller();
        readonly Button[] bind = new Button[24],
            clear = new Button[24],
            modes = new Button[2],
            categories = new Button[2];
        readonly TextBlock[] labels = new TextBlock[24];
        readonly Grid[] rows = new Grid[24];
        readonly Button slot,
            save,
            toggle,
            reset;
        readonly TextBlock status,
            hint,
            message,
            count;
        readonly Border capture;
        readonly TextBlock prompt;
        readonly ScrollViewer scroll;
        readonly Grid list;
        int focus = -1,
            marked;
        bool dirty;
        bool Enabled
        {
            get { return host.engine != null; }
        }

        static Thickness Gap(double l, double t, double r, double b)
        {
            return new Thickness(l, t, r, b);
        }

        static void Resource(FrameworkElement el, DependencyProperty prop, string key)
        {
            el.SetResourceReference(prop, key);
        }

        static TextBlock Text(string s, int size, string brush, bool bold = false)
        {
            var t = new TextBlock
            {
                Text = s,
                FontSize = size,
                VerticalAlignment = VerticalAlignment.Center,
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            };
            Resource(t, TextBlock.ForegroundProperty, brush);
            return t;
        }

        static Button Btn(string s, Action action, string style = "Soft")
        {
            var b = new Button
            {
                Content = s,
                VerticalAlignment = VerticalAlignment.Center,
                Style = (Style)Application.Current.FindResource(style),
            };
            AutomationProperties.SetName(b, s);
            b.Click += delegate
            {
                action();
            };
            return b;
        }

        static Grid GridCols(params double[] widths)
        {
            var g = new Grid();
            foreach (var w in widths)
                g.ColumnDefinitions.Add(
                    new ColumnDefinition
                    {
                        Width =
                            w < 0 ? GridLength.Auto
                            : w == 0 ? new GridLength(1, GridUnitType.Star)
                            : new GridLength(w),
                    }
                );
            return g;
        }

        static void Place(Grid g, UIElement e, int c, int r = 0)
        {
            Grid.SetColumn(e, c);
            Grid.SetRow(e, r);
            g.Children.Add(e);
        }

        static Border Panel(UIElement child, string color, int radius)
        {
            var b = new Border { Child = child, CornerRadius = new CornerRadius(radius) };
            Resource(b, Border.BackgroundProperty, color);
            return b;
        }

        static void Select(Button b, bool on)
        {
            Resource(b, Control.ForegroundProperty, on ? "Accent" : "Muted");
            Resource(b, Control.BorderBrushProperty, on ? "Accent" : "Line");
            Resource(b, Control.BackgroundProperty, on ? "Raised" : "Well");
            b.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
        }

        internal Editor(Manager host, Window owner)
        {
            this.host = host;
            p = host.profile;
            dialog = new Window
            {
                Title = "逃离后室 · 手柄映射",
                Owner = owner,
                ShowInTaskbar = false,
                FontFamily = owner.FontFamily,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                UseLayoutRounding = true,
                Width = Math.Min(826, SystemParameters.WorkArea.Width - 18),
                Height = Math.Min(706, SystemParameters.WorkArea.Height - 18),
                MinWidth = 700,
                MinHeight = 480,
            };
            Resource(dialog, Window.BackgroundProperty, "Bg");
            var page = GridCols(0);
            page.Margin = Gap(24, 18, 24, 19);
            for (int i = 0; i < 4; i++)
                page.RowDefinitions.Add(
                    new RowDefinition { Height = i == 2 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto }
                );
            var top = new StackPanel();
            var title = GridCols(0, -1, -1, -1);
            Place(title, Text("手柄映射", 22, "Txt", true), 0);
            status = Text("", 13, "Muted", true);
            Place(title, status, 1);
            slot = Btn("", CycleSlot);
            slot.Margin = Gap(12, 0, 0, 0);
            Place(title, slot, 2);
            AddDriver(title);
            top.Children.Add(title);
            var switcher = GridCols(0, 12, 0);
            switcher.Margin = Gap(0, 14, 0, 9);
            for (int i = 0; i < 2; i++)
            {
                int mode = i;
                modes[i] = Btn(
                    i == 0 ? "键盘 / 鼠标    →    手柄" : "手柄    →    键盘 / 鼠标",
                    delegate
                    {
                        Mode(mode);
                    }
                );
                modes[i].Height = 40;
                modes[i].FontSize = 15;
                Place(switcher, modes[i], i * 2);
            }
            top.Children.Add(switcher);
            hint = Text("", 13, "Muted");
            hint.TextWrapping = TextWrapping.Wrap;
            hint.LineHeight = 21;
            top.Children.Add(hint);
            Place(page, top, 0);
            var toolbar = GridCols(-1, -1, 0, -1);
            toolbar.Margin = Gap(0, 13, 0, 8);
            categories[0] = Btn(
                "常用按键",
                delegate
                {
                    Tab(0);
                }
            );
            categories[1] = Btn(
                "摇杆方向",
                delegate
                {
                    Tab(1);
                }
            );
            categories[1].Margin = Gap(7, 0, 0, 0);
            Place(toolbar, categories[0], 0);
            Place(toolbar, categories[1], 1);
            count = Text("", 13, "Muted");
            count.Margin = Gap(13, 0, 0, 0);
            Place(toolbar, count, 2);
            reset = Btn("清空当前方向", Reset, "Bare");
            Place(toolbar, reset, 3);
            Place(page, toolbar, 0, 1);
            list = GridCols(0, 14, 0);
            for (int i = 0; i < 8; i++)
                list.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (int i = 0; i < 24; i++)
            {
                int id = i;
                var g = GridCols(0, 30, 0, 32);
                g.Margin = Gap(10, 4, 6, 4);
                g.Height = 34;
                rows[i] = g;
                var label = labels[i] = Text(names[i], 14, "Txt", true);
                label.HorizontalAlignment = HorizontalAlignment.Center;
                var b = bind[i] = Btn(
                    "",
                    delegate
                    {
                        Capture(id);
                    }
                );
                b.Padding = Gap(4, 0, 4, 0);
                b.Height = 33;
                var x = clear[i] = Btn(
                    "×",
                    delegate
                    {
                        Assign(id, 0);
                    },
                    "Bare"
                );
                x.FontSize = 18;
                x.ToolTip = "清除这项绑定";
                AutomationProperties.SetName(x, "清除 " + names[i]);
                Place(g, label, 2);
                Place(g, Text(" →", 16, "Dim"), 1);
                Place(g, b, 0);
                Place(g, x, 3);
                var tile = Panel(g, "Well", 6);
                tile.Margin = Gap(0, 0, 0, 4);
                Place(list, tile, i < 16 ? i / 8 * 2 : (i - 16) / 4 * 2, i < 16 ? i % 8 : (i - 16) % 4);
            }
            scroll = new ScrollViewer
            {
                Content = list,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            };
            Place(page, scroll, 0, 2);
            var bottom = new StackPanel();
            var info = Text("仅游戏在前台时输出。请保持安装器运行，原按键仍会生效。", 13, "Muted");
            info.Margin = Gap(0, 9, 0, 11);
            info.TextWrapping = TextWrapping.Wrap;
            bottom.Children.Add(info);
            var bar = GridCols(0, -1, -1, -1);
            message = Text("", 13, "Muted");
            message.TextWrapping = TextWrapping.Wrap;
            message.Margin = Gap(0, 0, 12, 0);
            message.LineHeight = 19;
            Place(bar, message, 0);
            var close = Btn(
                "关闭",
                delegate
                {
                    dialog.Close();
                },
                "Bare"
            );
            close.Margin = Gap(0, 0, 10, 0);
            Place(bar, close, 1);
            save = Btn("保存配置", Save);
            save.Height = 38;
            save.Margin = Gap(0, 0, 10, 0);
            Place(bar, save, 2);
            toggle = Btn("保存并启用", Toggle, "Primary");
            toggle.MinWidth = 124;
            Place(bar, toggle, 3);
            bottom.Children.Add(bar);
            Place(page, bottom, 0, 3);
            var root = new Grid();
            Resource(root, Grid.BackgroundProperty, "Bg");
            root.Children.Add(page);
            var instruction = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            prompt = Text("", 20, "Txt", true);
            prompt.TextAlignment = TextAlignment.Center;
            instruction.Children.Add(prompt);
            var text = Text("请按键盘、点击鼠标或滚动滚轮", 15, "Muted");
            text.HorizontalAlignment = HorizontalAlignment.Center;
            text.Margin = Gap(0, 18, 0, 10);
            instruction.Children.Add(text);
            var esc = Text("Esc 取消    ·    退格键和 Delete 也可绑定", 13, "Dim");
            esc.HorizontalAlignment = HorizontalAlignment.Center;
            instruction.Children.Add(esc);
            capture = Panel(instruction, "Bg", 0);
            capture.Visibility = Visibility.Collapsed;
            root.Children.Add(capture);
            dialog.Content = root;
            dialog.PreviewKeyDown += KeyPress;
            dialog.PreviewMouseDown += MousePress;
            dialog.PreviewMouseWheel += delegate(object s, MouseWheelEventArgs a)
            {
                if (focus >= 0)
                {
                    a.Handled = true;
                    Assign(focus, a.Delta > 0 ? 256 : 257);
                }
            };
            dialog.Deactivated += delegate
            {
                Cancel();
            };
            dialog.Closing += delegate(object s, System.ComponentModel.CancelEventArgs a)
            {
                if (installing)
                {
                    a.Cancel = true;
                    return;
                }
                if (dirty)
                {
                    var answer = MessageBox.Show(
                        dialog,
                        "保存这次的映射更改吗？",
                        "手柄映射",
                        MessageBoxButton.YesNoCancel,
                        MessageBoxImage.Question
                    );
                    if (answer == MessageBoxResult.Cancel)
                        a.Cancel = true;
                    else if (answer == MessageBoxResult.Yes)
                    {
                        Save();
                        a.Cancel = dirty;
                    }
                    else
                        host.profile = original;
                }
            };
            dialog.Closed += delegate
            {
                timer.Stop();
            };
            original = Snapshot();
            timer.Tick += delegate
            {
                Update();
            };
            timer.Start();
            Tab(0);
            Refresh("", false);
        }

        Profile original;

        Profile Snapshot()
        {
            var copy = new Profile { Mode = p.Mode, Slot = p.Slot };
            for (int i = 0; i < 2; i++)
                copy.Keys[i] = (int[])p.Keys[i].Clone();
            return copy;
        }

        void Mode(int which)
        {
            if (Enabled || p.Mode == which)
                return;
            p.Mode = which;
            if (which == 0)
                bus = BusSetup.Detect();
            dirty = true;
            Refresh("", false);
        }

        void Tab(int t)
        {
            scroll.ScrollToTop();
            for (int i = 0; i < 2; i++)
                Select(categories[i], i == t);
            for (int i = 0; i < 24; i++)
                ((Border)rows[i].Parent).Visibility =
                    (i >= 16) == (t == 1) ? Visibility.Visible : Visibility.Collapsed;
        }

        void CycleSlot()
        {
            if (Enabled)
                return;
            p.Slot = (p.Slot + 1) % 5;
            controller = new Controller();
            dirty = true;
            Refresh("", false);
        }

        void Capture(int id)
        {
            if (Enabled)
                return;
            focus = id;
            prompt.Text =
                p.Mode == 0 ? "哪个键触发  " + names[id] + " ？" : "按下  " + names[id] + "  时输出哪个键？";
            capture.Visibility = Visibility.Visible;
            capture.Focusable = true;
            Keyboard.Focus(capture);
        }

        void Cancel()
        {
            focus = -1;
            capture.Visibility = Visibility.Collapsed;
        }

        void KeyPress(object sender, KeyEventArgs e)
        {
            var key =
                e.Key == Key.System ? e.SystemKey
                : e.Key == Key.ImeProcessed ? e.ImeProcessedKey
                : e.Key;
            if (focus < 0)
            {
                if (key == Key.Escape)
                {
                    e.Handled = true;
                    dialog.Close();
                }
                return;
            }
            e.Handled = true;
            if (e.IsRepeat)
                return;
            if (key == Key.Escape)
            {
                Cancel();
                return;
            }
            int k = KeyInterop.VirtualKeyFromKey(key);
            if (k > 0 && Profile.Valid(k))
                Assign(focus, k);
        }

        void MousePress(object sender, MouseButtonEventArgs e)
        {
            if (focus < 0)
                return;
            e.Handled = true;
            switch (e.ChangedButton)
            {
                case MouseButton.Left:
                    Assign(focus, 1);
                    break;
                case MouseButton.Right:
                    Assign(focus, 2);
                    break;
                case MouseButton.Middle:
                    Assign(focus, 4);
                    break;
                case MouseButton.XButton1:
                    Assign(focus, 5);
                    break;
                case MouseButton.XButton2:
                    Assign(focus, 6);
                    break;
            }
        }

        internal void Assign(int i, int key)
        {
            if (Enabled)
                return;
            Cancel();
            p.Current[i] = key;
            dirty = true;
            string msg = "";
            if (key > 0 && p.Mode == 0 && Array.IndexOf(p.Current, key) != Array.LastIndexOf(p.Current, key))
                msg = Name(key) + " 将同时触发多个手柄键。";
            Refresh(msg, false);
        }

        void Reset()
        {
            if (
                !Enabled
                && MessageBox.Show(
                    dialog,
                    "清空当前方向的全部绑定？另一方向的配置将保留。",
                    "手柄映射",
                    MessageBoxButton.OKCancel,
                    MessageBoxImage.Question
                ) == MessageBoxResult.OK
            )
            {
                Array.Clear(p.Current, 0, 24);
                dirty = true;
                Refresh("当前方向已清空，保存后生效。", false);
            }
        }

        void Save()
        {
            try
            {
                host.Save();
                dirty = false;
                original = Snapshot();
                Refresh("两个方向的配置都已保存。", false);
            }
            catch (Exception e)
            {
                Refresh("无法保存配置。" + e.Message, true);
            }
        }

        internal void Toggle()
        {
            if (installing)
                return;
            if (Enabled)
            {
                host.Stop();
                Refresh("映射已停止，可以修改绑定。", false);
                return;
            }
            try
            {
                if (p.Mode == 0)
                {
                    bus = BusSetup.Detect();
                    if (bus != BusState.Ready)
                    {
                        Refresh("", false);
                        return;
                    }
                }
                host.Start();
                dirty = false;
                original = Snapshot();
                Refresh("已启用，可关闭此窗口并最小化安装器。", false);
            }
            catch (Exception e)
            {
                Refresh(e.Message, true);
            }
        }

        internal static string Name(int k)
        {
            switch (k)
            {
                case 0:
                    return "点击绑定";
                case 1:
                    return "鼠标左键";
                case 2:
                    return "鼠标右键";
                case 4:
                    return "鼠标中键";
                case 5:
                    return "鼠标侧键 1";
                case 6:
                    return "鼠标侧键 2";
                case 256:
                    return "滚轮向上";
                case 257:
                    return "滚轮向下";
                case 32:
                    return "空格";
                case 13:
                    return "Enter";
                case 8:
                    return "退格";
                case 46:
                    return "Delete";
                case 160:
                    return "左 Shift";
                case 161:
                    return "右 Shift";
                case 162:
                    return "左 Ctrl";
                case 163:
                    return "右 Ctrl";
                case 164:
                    return "左 Alt";
                case 165:
                    return "右 Alt";
                case 37:
                    return "←";
                case 38:
                    return "↑";
                case 39:
                    return "→";
                case 40:
                    return "↓";
                case 186:
                    return ";";
                case 187:
                    return "=";
                case 188:
                    return ",";
                case 189:
                    return "-";
                case 190:
                    return ".";
                case 191:
                    return "/";
                case 192:
                    return " ~ ";
                case 219:
                    return "[";
                case 220:
                    return "\\";
                case 221:
                    return "]";
                case 222:
                    return "'";
            }
            if (k >= 48 && k <= 57)
                return ((char)k).ToString();
            return KeyInterop.KeyFromVirtualKey(k).ToString();
        }

        internal void Refresh(string msg, bool error)
        {
            bool reverse = p.Mode == 1;
            slot.Visibility = reverse ? Visibility.Visible : Visibility.Collapsed;
            slot.Content = p.Slot == 0 ? "手柄 · 自动" : "手柄 " + p.Slot;
            slot.ToolTip = "点击轮换自动选择和 1 至 4 号手柄";
            AutomationProperties.SetName(slot, slot.Content.ToString());
            hint.Text = reverse
                ? "点击右侧键位，录入要输出的键鼠按键。支持 XInput 手柄，按下手柄键可查看对应位置。"
                : "点击左侧键位，录入要按的键盘或鼠标键。通过 ViGEmBus 输出虚拟 Xbox 360 手柄信号。";
            for (int i = 0; i < 2; i++)
            {
                Select(modes[i], i == p.Mode);
                modes[i].IsEnabled = !Enabled || i == p.Mode;
            }
            count.Text = "已绑定  " + p.Count + " / 24";
            for (int i = 0; i < 24; i++)
            {
                int k = p.Current[i];
                Grid.SetColumn(labels[i], reverse ? 0 : 2);
                Grid.SetColumn(bind[i], reverse ? 2 : 0);
                bind[i].Content = Name(k);
                AutomationProperties.SetName(bind[i], names[i] + " " + Name(k));
                bind[i].ToolTip = Enabled ? "停止映射后可以编辑" : "点击录入键盘或鼠标按键";
                bind[i].IsHitTestVisible = bind[i].Focusable = !Enabled;
                Resource(bind[i], Control.ForegroundProperty, k == 0 ? "Muted" : "Accent");
                bind[i].FontWeight = k == 0 ? FontWeights.Normal : FontWeights.SemiBold;
                clear[i].Visibility = k == 0 || Enabled ? Visibility.Hidden : Visibility.Visible;
            }
            slot.IsEnabled = save.IsEnabled = !Enabled;
            reset.IsEnabled = !Enabled && p.Count > 0;
            toggle.Content = Enabled ? "停止映射" : "保存并启用";
            toggle.IsEnabled = Enabled || p.Count > 0;
            AutomationProperties.SetName(toggle, toggle.Content.ToString());
            message.Text =
                msg != "" ? msg
                : Enabled ? "已启用，可最小化安装器。"
                : dirty ? "更改尚未保存。"
                : "两种方向分别保存，每次启用一种。";
            ShowDriver();
            Resource(
                message,
                TextBlock.ForegroundProperty,
                error ? "Bad"
                    : Enabled ? "Good"
                    : "Muted"
            );
            Update();
        }

        void Update()
        {
            int mask = 0;
            string state;
            if (Enabled)
            {
                int index = host.engine.ActiveSlot;
                state = (index >= 0 ? "手柄 " + (index + 1) + "  ·  " : "") + host.engine.Status;
                if (index >= 0)
                    mask = Math.Max(0, PhysicalPad.Read(index));
            }
            else if (p.Mode == 1)
            {
                mask = Math.Max(0, controller.Poll(p.Slot));
                state = controller.Selected < 0 ? "未检测到手柄" : "已连接手柄 " + (controller.Selected + 1);
            }
            else
            {
                state = "未启用";
                if (dialog.IsActive && focus < 0)
                    mask = Game.ReadKeys(p.Current, Game.Down);
            }
            if (state != status.Text)
            {
                status.Text = state;
                Resource(
                    status,
                    TextBlock.ForegroundProperty,
                    Enabled || p.Mode == 1 && controller.Selected >= 0 ? "Good" : "Muted"
                );
            }
            if (mask != marked)
            {
                for (int i = 0; i < 24; i++)
                    if (((mask ^ marked) & (1 << i)) != 0)
                        Resource(
                            labels[i],
                            TextBlock.ForegroundProperty,
                            (mask & (1 << i)) != 0 ? "Accent" : "Txt"
                        );
                marked = mask;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace PadMapping
{
    internal sealed class MacroHub
    {
        readonly Manager pad;
        internal readonly Window owner;
        internal readonly string path;
        internal readonly List<Button> entries = new List<Button>();
        internal List<Preset> saved;
        internal Runner runner;
        internal EHold sensor;
        internal Preset[] armed;
        internal MacroEditor editor;
        internal string message = "";
        internal bool bad;
        bool damaged;
        readonly DispatcherTimer watch = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
        Forms.MenuItem panic;
        readonly Button padButton;
        StackPanel bar,
            gauge;
        Grid summary;

        internal MacroHub(Manager p, Window owner, Button padButton, string folder)
        {
            this.pad = p;
            this.owner = owner;
            this.padButton = padButton;
            path = Path.Combine(folder, "keyboard-mouse-macros.v1");
            owner.Loaded += Attach;
            owner.Closed += Closed;
            owner.IsVisibleChanged += VisibilityChanged;
            watch.Tick += delegate
            {
                if (runner == null)
                    return;
                string failure = runner.Failure;
                if (failure != null)
                {
                    Stop(failure, true);
                    return;
                }
                if (editor != null)
                    editor.RefreshStatus();
            };
        }

        void Fit()
        {
            if (gauge == null || summary.ActualWidth <= 0)
                return;
            gauge.Visibility =
                summary.ActualWidth - bar.ActualWidth < 184 ? Visibility.Collapsed : Visibility.Visible;
        }

        void Attach(object sender, RoutedEventArgs e)
        {
            owner.Loaded -= Attach;
            if (padButton.Parent == null) return; // The embedded desktop UI supplies its own controls.
            bar = (StackPanel)padButton.Parent;
            summary = (Grid)bar.Parent;
            gauge = summary.Children.OfType<StackPanel>().FirstOrDefault(g => g != bar && g.Children.Count == 12);
            padButton.Margin = new Thickness(0, 0, 6, 0);
            var item = Entry(false);
            item.Margin = new Thickness(0, 0, 8, 0);
            bar.Children.Insert(1, item);
            bar.SizeChanged += delegate
            {
                Fit();
            };
            summary.SizeChanged += delegate
            {
                Fit();
            };
            Fit();
            var field = owner
                .GetType()
                .GetField("pages", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            if (field != null)
            {
                var pages = field.GetValue(owner) as FrameworkElement[];
                var page = pages != null && pages.Length > 3 ? pages[3] as Grid : null;
                var box = page != null && page.Children.Count > 0 ? page.Children[0] as Border : null;
                var line = box == null ? null : box.Child as Grid;
                if (line != null && line.ColumnDefinitions.Count == 4)
                {
                    var other = Entry(true);
                    other.Margin = new Thickness(0, 0, 6, 0);
                    line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    Grid.SetColumn(other, 4);
                    line.Children.Add(other);
                }
            }
        }

        Button Entry(bool l4)
        {
            var b = MacroEditor.ButtonFor(
                "按键宏",
                delegate
                {
                    Show(l4);
                },
                "Soft"
            );
            b.Width = 86;
            b.Height = 32;
            b.Padding = new Thickness(6, 0, 6, 0);
            var panel = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M2 10 L5 10 8 3 12 17 15 10 19 10"),
                StrokeThickness = 1.7,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Stretch = Stretch.Uniform,
                Width = 17,
                Height = 16,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0),
            };
            icon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Accent");
            panel.Children.Add(icon);
            panel.Children.Add(MacroEditor.Text("按键宏", 13, "Txt", true));
            b.Content = panel;
            b.ToolTip = "录制和编辑键鼠操作，设置按住连发或循环";
            b.Tag = this;
            entries.Add(b);
            return b;
        }

        static Preset Default(
            string name,
            string target,
            bool on,
            int key,
            int trigger,
            int mode,
            int time,
            int mods,
            int gap
        )
        {
            var p = new Preset
            {
                Name = name,
                Target = target,
                Trigger = trigger,
                Mode = mode,
                Repeat = 1,
                Gap = gap,
                Included = on,
            };
            p.Steps.Add(
                new Step
                {
                    Key = key,
                    Kind = 0,
                    Ms = time,
                    Mods = mods,
                }
            );
            return p;
        }

        internal static Preset LongEExample()
        {
            var p = Default("E 长按连点", "#etb", true, 69, 69, 1, 1, 0, 1);
            p.HoldMs = 300;
            return p;
        }

        internal List<Preset> Draft(bool l4)
        {
            if (saved == null)
            {
                try
                {
                    saved = MacroStore.Load(path);
                }
                catch (Exception ex)
                {
                    damaged = true;
                    message = "配置读取失败，保存前会先备份原文件。" + ex.Message;
                    bad = true;
                }
                if (saved == null)
                {
                    var target = l4 ? "#l4d2" : "#etb";
                    return new List<Preset>
                    {
                        l4 ? Default("E 极速连点", target, true, 69, 258, 1, 1, 0, 1) : LongEExample(),
                        Default("鼠标连点", target, false, 1, 119, 1, 30, 0, 70),
                        Default("组合键示例", target, false, 32, 120, 0, 80, 2, 100),
                        Default("循环按 E", target, false, 69, 121, 2, 45, 0, 500),
                    };
                }
            }
            return saved.Select(x => x.Copy()).ToList();
        }

        internal void Show(bool l4)
        {
            if (editor != null)
            {
                editor.window.Activate();
                return;
            }
            try
            {
                editor = new MacroEditor(this, l4);
                editor.window.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    owner,
                    ex.GetBaseException().Message,
                    "按键宏",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning
                );
            }
            finally
            {
                editor = null;
            }
        }

        internal void Save(List<Preset> list)
        {
            if (File.Exists(path) && damaged)
            {
                File.Copy(path, path + "." + Guid.NewGuid().ToString("N") + ".bak", false);
            }
            MacroStore.Save(path, list);
            damaged = false;
            saved = list.Select(x => x.Copy()).ToList();
            message = "已保存到本机。";
            bad = false;
        }

        internal static void Conflicts(Preset[] batch, Profile profile)
        {
            if (profile == null || batch == null)
                return;
            var mapped = new HashSet<int>(profile.Current.Where(x => x > 0).Select(MacroStore.Family));
            if (profile.Mode == 1 && mapped.Contains(123))
                throw new Exception("手柄映射使用了 F12，请先改键或停止映射。");
            foreach (var p in batch)
            {
                if (p.Target != "#etb" && p.Target != "#all" && !Game.Matches(p.Target))
                    continue;
                var used = new HashSet<int>();
                Action<int> mods = m =>
                {
                    if ((m & 1) != 0)
                        used.Add(17);
                    if ((m & 2) != 0)
                        used.Add(16);
                    if ((m & 4) != 0)
                        used.Add(18);
                };
                if (p.Trigger == 258)
                {
                    used.Add(1);
                    used.Add(69);
                }
                if (profile.Mode == 1)
                {
                    used.Add(p.Trigger);
                    mods(p.Mods);
                }
                foreach (var s in p.Steps)
                    if (s.Kind != 3)
                    {
                        used.Add(MacroStore.Family(s.Key));
                        mods(s.Mods);
                    }
                int overlap = used.FirstOrDefault(k => mapped.Contains(k));
                if (overlap != 0)
                    throw new Exception(
                        "“"
                            + p.Name
                            + "”与手柄映射共用 "
                            + MacroEditor.Label(overlap)
                            + "，请改键或先停用其中一项。"
                    );
            }
        }

        internal void Start(List<Preset> list)
        {
            var items = MacroStore.Enabled(list);
            if (pad.engine != null)
                Conflicts(items, pad.profile);
            Save(list);
            if (runner != null)
                Stop("已停止。", false);
            try
            {
                if (items.Any(p => p.Trigger == 258 || p.LongE))
                    sensor = new EHold(owner);
                runner = new Runner(items, sensor);
            }
            catch
            {
                ReleaseSensor();
                throw;
            }
            armed = items;
            message = "已启用 " + items.Length + " 条宏，关闭此面板后仍然有效。";
            bad = false;
            watch.Start();
            Changed();
        }

        void ReleaseSensor()
        {
            if (sensor != null)
            {
                sensor.Dispose();
                sensor = null;
            }
        }

        internal void Stop(string why, bool warning)
        {
            watch.Stop();
            if (runner != null)
                runner.Dispose();
            runner = null;
            ReleaseSensor();
            armed = null;
            message = why;
            bad = warning;
            Changed();
        }

        void VisibilityChanged(object s, DependencyPropertyChangedEventArgs e)
        {
            Tray();
        }

        void Tray()
        {
            if (panic != null)
            {
                panic.Dispose();
                panic = null;
            }
            if (runner == null || owner.IsVisible)
                return;
            var host = owner.GetType().GetNestedType("TrayHost", BindingFlags.NonPublic);
            if (host == null)
                return;
            var current = host.GetField("main", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            if (current == null)
                return;
            var menu = (Forms.ContextMenu)
                host.GetField("menu", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(current);
            if (menu != null)
            {
                panic = new Forms.MenuItem(
                    "停用全部宏    F12",
                    delegate
                    {
                        Stop("已从系统托盘停用全部宏。", false);
                    }
                );
                menu.MenuItems.Add(1, panic);
            }
        }

        void Changed()
        {
            foreach (var b in entries)
            {
                bool run = runner != null;
                b.SetResourceReference(Control.BackgroundProperty, run ? "Glow" : "Raised");
                b.SetResourceReference(Control.BorderBrushProperty, run ? "Good" : "Line");
                var parts = (StackPanel)b.Content;
                ((FrameworkElement)parts.Children[0]).SetResourceReference(
                    System.Windows.Shapes.Shape.StrokeProperty,
                    run ? "Good" : "Accent"
                );
                b.ToolTip = run
                    ? "已启用 " + armed.Length + " 条宏  ·  F12 紧急停用"
                    : "录制和编辑键鼠操作，设置按住连发或循环";
                AutomationProperties.SetItemStatus(b, run ? "已启用" : "已停用");
            }
            Tray();
            if (editor != null)
                editor.Refresh();
        }

        void Closed(object sender, EventArgs e)
        {
            watch.Stop();
            if (runner != null)
            {
                runner.Dispose();
                runner = null;
            }
            ReleaseSensor();
            if (panic != null)
            {
                panic.Dispose();
                panic = null;
            }
            armed = null;
        }
    }
}

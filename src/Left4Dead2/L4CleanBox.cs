using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

internal partial class Studio
{
    internal sealed class L4CleanBox
    {
        internal readonly Window dialog = new Window();
        internal readonly CheckBox backup = new CheckBox();
        internal readonly Button cancel,
            accept;
        internal bool approved;
        readonly L4Clean plan;
        readonly TextBlock detail = Text("", 13, "Muted", false);

        static TextBlock Text(string msg, double size, string color, bool bold)
        {
            var v = Studio.T(msg, size, color, bold);
            v.TextWrapping = TextWrapping.Wrap;
            v.TextTrimming = TextTrimming.None;
            v.LineHeight = Math.Ceiling(size * 1.55);
            return v;
        }

        static void Place(Grid g, FrameworkElement ui, int i)
        {
            Grid.SetRow(ui, i);
            g.Children.Add(ui);
        }

        internal L4CleanBox(Studio owner, L4Clean pending)
        {
            plan = pending;
            dialog.Title = "求生之路 2 · 一键还原纯净游戏";
            dialog.Owner = owner;
            dialog.ShowInTaskbar = false;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dialog.Width = Math.Min(740, SystemParameters.WorkArea.Width - 24);
            dialog.Height = Math.Min(685, SystemParameters.WorkArea.Height - 24);
            dialog.MinWidth = 520;
            dialog.MinHeight = 460;
            dialog.UseLayoutRounding = true;
            dialog.FontFamily = owner.FontFamily;
            dialog.SetResourceReference(Window.BackgroundProperty, "Bg");
            dialog.PreviewKeyDown += Key;
            var g = new Grid { Margin = new Thickness(23, 16, 23, 18) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition());
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var top = new StackPanel();
            top.Children.Add(Text("还原纯净游戏", 21, "Txt", true));
            top.Children.Add(Text(plan.root, 13, "Muted", false));
            var stats = Text(
                plan.packs
                    + " 个 VPK    ·    "
                    + plan.workshop
                    + " 个来自工坊目录    ·    共 "
                    + L4Clean.Size(plan.bytes),
                15,
                "Accent",
                true
            );
            stats.Margin = new Thickness(0, 11, 0, 6);
            top.Children.Add(stats);
            Place(g, top, 0);
            var body = new StackPanel();
            string changes = "清空本地附加组件和加载列表，包括手动安装的模组、工坊缓存、插件和相关配置。";
            if (plan.patch)
                changes += " 移除 DXVK 和 L4N，核对原版游戏主程序。";
            if (plan.menu)
                changes += " 还原 5 个主界面背景。";
            body.Children.Add(Text(changes, 14, "Txt", false));
            var safe = Text(
                "保留存档、按键、画面设置和 Steam 启动选项。不会取消创意工坊订阅，已订阅的模组可能再次下载。",
                13,
                "Muted",
                false
            );
            safe.Margin = new Thickness(0, 6, 0, 12);
            body.Children.Add(safe);
            body.Children.Add(Text("移出游戏目录的文件  ·  " + plan.items.Count, 14, "Txt", true));
            var list = new ListBox
            {
                Height = 192,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(6),
                FontSize = 13,
            };
            list.SetResourceReference(Control.BackgroundProperty, "Well");
            list.SetResourceReference(Control.ForegroundProperty, "Txt");
            AutomationProperties.SetName(list, "清理文件明细");
            var paths = new System.Collections.Generic.List<string>();
            foreach (string n in plan.items)
                paths.Add(
                    (
                        plan.originals.ContainsKey(n) ? "还原    "
                        : plan.protect.Contains(n) ? "备份    "
                        : "移除    "
                    ) + n
                );
            paths.Sort(StringComparer.OrdinalIgnoreCase);
            list.ItemsSource = paths;
            list.Margin = new Thickness(0, 6, 0, 9);
            body.Children.Add(list);
            var path = Text("备份位置  " + plan.storage, 12, "Muted", false);
            path.IsHitTestVisible = true;
            body.Children.Add(path);
            Place(g, Studio.Scroll(body), 1);
            var bottom = new StackPanel();
            backup.Content = Text("额外备份所有将移除的模组和补丁", 14, "Txt", true);
            backup.IsChecked = false;
            backup.VerticalContentAlignment = VerticalAlignment.Center;
            backup.Margin = new Thickness(0, 11, 0, 4);
            backup.Checked += Refresh;
            backup.Unchecked += Refresh;
            bottom.Children.Add(backup);
            bottom.Children.Add(detail);
            Update();
            var bar = new Grid { Margin = new Thickness(0, 11, 0, 0) };
            bar.ColumnDefinitions.Add(new ColumnDefinition());
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var caution = Text("请先退出游戏和下载任务", 13, "Muted", false);
            caution.VerticalAlignment = VerticalAlignment.Center;
            bar.Children.Add(caution);
            cancel = Studio.Btn("取消", Cancel, "Soft");
            Grid.SetColumn(cancel, 1);
            cancel.Margin = new Thickness(0, 0, 10, 0);
            bar.Children.Add(cancel);
            accept = Studio.Btn("确认清理并还原", Accept, "Primary", "undo");
            accept.Height = 38;
            Grid.SetColumn(accept, 2);
            bar.Children.Add(accept);
            bottom.Children.Add(bar);
            Place(g, bottom, 2);
            dialog.Content = Studio.Box(g, "Bg", 0);
        }

        void Update()
        {
            detail.Text =
                backup.IsChecked == true
                    ? "备份并校验本次移出的所有文件，需额外空间 " + L4Clean.Size(plan.bytes) + "。"
                    : "校验一致的模组和补丁将永久删除。原有备份及其他文件移至游戏目录外，需 "
                        + L4Clean.Size(plan.saved)
                        + "。";
        }

        void Refresh(object o, RoutedEventArgs e)
        {
            Update();
        }

        void Key(object o, KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Escape)
                Cancel();
        }

        void Accept()
        {
            approved = true;
            dialog.Close();
        }

        void Cancel()
        {
            approved = false;
            dialog.Close();
        }
    }
}

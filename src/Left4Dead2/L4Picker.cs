using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;

internal partial class Studio
{
    internal sealed class L4Picker
    {
        internal readonly Window dialog = new Window();
        internal readonly int[] choices;
        readonly Dictionary<string, Button> buttons = new Dictionary<string, Button>();
        readonly TextBlock caption = Studio.T("", 14, "Accent", true);
        readonly TextBlock details = Studio.T("", 13, "Muted");
        readonly bool ready;
        internal bool approved,
            patch;

        static TextBlock Wrap(string text)
        {
            var note = Studio.T(text, 13, "Muted");
            note.TextWrapping = TextWrapping.Wrap;
            note.TextTrimming = TextTrimming.None;
            note.LineHeight = 21;
            return note;
        }

        static void Place(Grid g, FrameworkElement e, int row, int col)
        {
            Grid.SetRow(e, row);
            Grid.SetColumn(e, col);
            g.Children.Add(e);
        }

        static Border Line()
        {
            var line = new Border { Height = 1 };
            line.SetResourceReference(Border.BackgroundProperty, "Line");
            return line;
        }

        internal L4Picker(Studio owner, Dictionary<string, string[]> states, int star, int menu, bool hasNeko)
        {
            choices = L4Batch.Defaults(states, star, menu);
            ready = hasNeko;
            dialog.Title = "求生之路 2 · 一键安装推荐模组";
            dialog.Owner = owner;
            dialog.ShowInTaskbar = false;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            dialog.Width = Math.Min(735, SystemParameters.WorkArea.Width - 26);
            dialog.Height = Math.Min(850, SystemParameters.WorkArea.Height - 24);
            dialog.MinWidth = 540;
            dialog.MinHeight = 420;
            dialog.FontFamily = owner.FontFamily;
            dialog.UseLayoutRounding = true;
            dialog.SetResourceReference(Window.BackgroundProperty, "Bg");
            dialog.PreviewKeyDown += Key;
            var layout = new Grid { Margin = new Thickness(23, 18, 23, 16) };
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            layout.RowDefinitions.Add(new RowDefinition());
            layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var header = new StackPanel();
            header.Children.Add(Studio.T("选择冲突项和版本", 21, "Txt", true));
            var help = Wrap(
                "切换方案只替换本工具安装的同组模组。HQ 整包会替换同槽枪皮（含星月夜）。\n「不改」保留该组。其他推荐项和前置自动安装。R18 项需手动选择。\n选动作自带声音会移除本工具安装的塔菲打包声。画质组合优先保留专属效果。"
            );
            help.Margin = new Thickness(0, 5, 0, 12);
            header.Children.Add(help);
            header.Children.Add(Line());
            Place(layout, header, 0, 0);
            var content = new StackPanel();
            for (int pos = 0; pos < choices.Length; pos++)
            {
                int i =
                    pos == 0 ? 13
                    : pos <= 13 ? pos - 1
                    : pos;
                var titles = L4Batch.labels[i].Split('|');
                var row = new Grid { Margin = new Thickness(0, 3, 2, 3) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(99) });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                var title = Studio.T(titles[0], 14, "Txt", true);
                title.VerticalAlignment = VerticalAlignment.Center;
                Place(row, title, 0, 0);
                var options = new WrapPanel();
                for (int j = 1; j < titles.Length; j++)
                {
                    string key = i + "-" + (j - 1);
                    var b = Studio.Btn(titles[j], None, "Soft");
                    b.Tag = key;
                    b.Height = 33;
                    b.Margin = new Thickness(0, 2, 6, 2);
                    b.Padding = new Thickness(9, 0, 9, 0);
                    b.MinWidth = 61;
                    b.Click += Choose;
                    AutomationProperties.SetName(b, titles[0] + " " + titles[j]);
                    options.Children.Add(b);
                    buttons.Add(key, b);
                }
                Place(row, options, 0, 1);
                content.Children.Add(row);
                content.Children.Add(Line());
            }
            details.TextWrapping = TextWrapping.Wrap;
            details.TextTrimming = TextTrimming.None;
            details.LineHeight = 21;
            Place(layout, Studio.Scroll(content), 1, 0);
            var bottom = new StackPanel();
            bottom.Children.Add(Line());
            bottom.Children.Add(details);
            details.Margin = new Thickness(0, 8, 0, 1);
            var bar = new Grid { Margin = new Thickness(0, 9, 0, 0) };
            bar.ColumnDefinitions.Add(new ColumnDefinition());
            for (int i = 0; i < 2; i++)
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Place(bar, caption, 0, 0);
            var cancel = Studio.Btn("取消", Cancel, "Bare");
            cancel.Margin = new Thickness(0, 0, 10, 0);
            Place(bar, cancel, 0, 1);
            var accept = Studio.Btn("确认安装", Accept, "Primary", "apply");
            accept.Height = 38;
            Place(bar, accept, 0, 2);
            bottom.Children.Add(bar);
            Place(layout, bottom, 2, 0);
            dialog.Content = Studio.Box(layout, "Bg", 0);
            Refresh();
        }

        void None() { }

        void Key(object sender, KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Escape)
                Cancel();
        }

        void Choose(object sender, RoutedEventArgs e)
        {
            var a = ((string)((Button)sender).Tag).Split('-');
            choices[int.Parse(a[0])] = int.Parse(a[1]);
            Refresh();
        }

        void Refresh()
        {
            if (choices[13] == 1 && choices[4] == 0)
                choices[4] = 1;
            for (int i = 0; i < choices.Length; i++)
            {
                var labels = L4Batch.labels[i].Split('|');
                for (int j = 0; j < labels.Length - 1; j++)
                {
                    bool locked =
                        choices[13] != 0 && (i == 0 || i == 1)
                        || i == 4 && (choices[13] == 2 || choices[13] == 1 && j == 0);
                    bool chosen = !locked && choices[i] == j;
                    var b = buttons[i + "-" + j];
                    b.IsEnabled = !locked;
                    b.Content = (chosen ? "✓  " : "") + labels[j + 1];
                    b.FontWeight = chosen ? FontWeights.Bold : FontWeights.Normal;
                    Studio.Fore(b, chosen ? "Accent" : "Muted");
                    b.SetResourceReference(Control.BorderBrushProperty, chosen ? "Accent" : "Line");
                }
            }
            var list = L4Batch.Targets(choices, new HashSet<string>());
            patch = !ready && (list.Contains(L4Mods.Flat) || list.Contains("star1") || list.Contains("star2"));
            string text = patch ? "此方案还会备份并安装 DXVK 与 L4N，包含游戏主程序替换。\n" : "";
            var native = new List<string>();
            if (list.Contains(L4Mods.Generic))
                native.Add("freeaim.dll");
            if (list.Contains(L4Mods.Flat))
                native.Add("Kanouaya_Skin.dll");
            if (list.Contains("star1") || list.Contains("star2"))
                native.Add("jc_weapons.dll");
            if (native.Count > 0)
                text +=
                    "含第三方插件 "
                    + String.Join("、", native.ToArray())
                    + "。仅在信任来源时安装，使用 -insecure 在非官方环境游玩。";
            details.Text = text;
            caption.Text = "选中 " + list.Count + " 项  ·  请先退出游戏";
        }

        void Cancel()
        {
            approved = false;
            dialog.Close();
        }

        void Accept()
        {
            approved = true;
            dialog.Close();
        }
    }
}

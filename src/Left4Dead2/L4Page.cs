using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using Forms = System.Windows.Forms;

internal partial class Studio
{
    internal sealed class L4ModRow
    {
        internal readonly StackPanel body = new StackPanel();
        internal readonly string id;
        internal readonly int category;
        readonly L4Page host;
        readonly Button add,
            remove;
        readonly TextBlock label,
            desc;
        readonly string[] data;

        internal L4ModRow(L4Page page, string key)
        {
            id = key;
            host = page;
            data = L4Mods.Info(key);
            category = int.Parse(data[2]);
            var g = new Grid { Margin = new Thickness(0, 12, 6, 12) };
            for (int i = 0; i < 4; i++)
                g.ColumnDefinitions.Add(
                    new ColumnDefinition
                    {
                        Width = i == 0 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto,
                    }
                );
            var details = new StackPanel();
            var title = new DockPanel();
            var slot = Studio.T(data[3], 12, "Accent", true);
            slot.Margin = new Thickness(0, 0, 10, 0);
            slot.VerticalAlignment = VerticalAlignment.Center;
            var tag = Studio.Box(slot, "Glow", 5);
            tag.Padding = new Thickness(8, 3, 0, 3);
            tag.Margin = new Thickness(0, 0, 10, 0);
            title.Children.Add(tag);
            var name = Studio.T(data[4], 15, "Txt", true);
            name.VerticalAlignment = VerticalAlignment.Center;
            name.TextWrapping = TextWrapping.Wrap;
            name.TextTrimming = TextTrimming.None;
            title.Children.Add(name);
            details.Children.Add(title);
            desc = Studio.T(data[5], 13, "Muted");
            desc.TextWrapping = TextWrapping.Wrap;
            desc.TextTrimming = TextTrimming.None;
            desc.LineHeight = 20;
            desc.Margin = new Thickness(0, 4, 5, 0);
            details.Children.Add(desc);
            g.Children.Add(details);
            label = Studio.T(data[7], 12, "Dim");
            label.Margin = new Thickness(6, 0, 11, 0);
            label.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(label, 1);
            g.Children.Add(label);
            add = Studio.Btn("安装", Add, "Soft");
            remove = Studio.Btn("卸载", Remove, "Soft");
            Curve.HoverButton(add);
            Curve.HoverButton(remove);
            add.MinWidth = remove.MinWidth = 64;
            add.Height = remove.Height = 32;
            remove.Margin = new Thickness(5, 0, 0, 0);
            Grid.SetColumn(add, 2);
            Grid.SetColumn(remove, 3);
            g.Children.Add(add);
            g.Children.Add(remove);
            body.Children.Add(g);
            var line = new Border { Height = 1, Opacity = .55 };
            line.SetResourceReference(Border.BackgroundProperty, "Line");
            body.Children.Add(line);
        }

        void Add()
        {
            host.AskItem(id, true);
        }

        void Remove()
        {
            host.AskItem(id, false);
        }

        internal void Update(string[] state, bool visible, bool allow)
        {
            body.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            var c = state[0];
            var detail = state[1];
            bool installed = c == "1" || c == "2";
            string tooltip =
                data[4]
                + "  ·  "
                + data[7]
                + "\n"
                + data[5]
                + "\n"
                + (data[6] == "" ? "" : data[6] + "\n")
                + "工坊编号  "
                + id
                + (detail == "" ? "" : "\n" + detail);
            body.ToolTip = tooltip;
            label.Text =
                c == "1" ? "已安装"
                : c == "2" ? "文件缺失"
                : c == "3" ? "外部安装"
                : c == "4" ? "暂不可装"
                : c == "5" ? "文件冲突"
                : data[7];
            Studio.Fore(
                label,
                c == "1" ? "Good"
                    : c == "2" || c == "5" ? "Bad"
                    : c == "4" ? "Accent"
                    : "Dim"
            );
            desc.Text =
                c == "4" || c == "5" ? detail.Split('\n')[0]
                : c == "1" && id == L4Mods.Flat && detail.Contains("恢复") ? detail
                : data[5];
            Studio.Fore(
                desc,
                c == "4" ? "Accent"
                    : c == "5" ? "Bad"
                    : "Muted"
            );
            add.Content = c == "2" ? "修复" : "安装";
            add.IsEnabled = allow && (c == "0" || c == "2");
            remove.IsEnabled = allow && installed;
            add.Visibility = c == "1" ? Visibility.Collapsed : Visibility.Visible;
            remove.Visibility = installed ? Visibility.Visible : Visibility.Collapsed;
            AutomationProperties.SetName(add, add.Content.ToString() + " " + data[4]);
            AutomationProperties.SetName(remove, "卸载 " + data[4]);
        }
    }

    internal sealed partial class L4Page
    {
        readonly Studio s;
        readonly Grid page = new Grid();
        readonly TextBlock folder = Studio.T("正在定位求生之路 2…", 13, "Muted");
        readonly TextBlock dx = Studio.T("待校验", 13, "Muted", true);
        readonly TextBlock neko = Studio.T("待校验", 13, "Muted", true);
        readonly TextBlock status = Studio.T("", 13, "Muted");
        readonly TextBlock summary = Studio.T("适配游戏 2.2.4.3", 13, "Dim");
        readonly TextBlock copyText = Studio.T("复制参数", 13, "Accent", true);
        TextBlock heading,
            subtitle;
        Button browse,
            refresh,
            verify,
            restore,
            install;
        Button normal,
            alternate,
            unstar;
        readonly List<object> modRows = new List<object>();
        readonly Button[] subTabs = new Button[12];
        Button recommended,
            clean;
        L4Clean pending;
        bool keepAll;
        int[] picks;
        bool includePatch;
        string batchResult = "";
        readonly StackPanel menuBlock = new StackPanel(),
            adsHelp = new StackPanel();
        readonly TextBlock menuNote = Note("正在检查主界面文件…");
        Button soundtrack,
            noMusic,
            restoreMenu;
        string[] menuState;
        readonly StackPanel library = new StackPanel(),
            starBlock = new StackPanel();
        readonly TextBlock empty = Note("这里会列出由本安装器管理的模组。请先在枪械、近战或优化中选择。");
        readonly TextBlock tip = Studio.T("同一把武器只选一款，配套文件自动管理。", 13, "Dim");
        readonly TextBlock countText = Studio.T("已安装", 14, "Muted", true);
        readonly Dictionary<string, string[]> modStates = new Dictionary<string, string[]>();
        ScrollViewer modScroll,
            patchScroll;
        int section;
        string selected = "";
        readonly TextBlock starNote = Studio.T("正在检查模组…", 13, "Muted");
        L4Star star;
        string starError = "";
        string root = "",
            target = "",
            originalSubtitle;
        bool running,
            started,
            canRestore,
            supported;
        List<string> diff;
        int task;
        internal string GameFolder {get{return root;}}
        internal bool Working {get{return running;}}

        internal static void Attach(Studio window)
        {
            new L4Page(window);
        }

        internal static void AttachMapping(Studio window)
        {
            PadEntry.Attach(window);
        }

        internal static void Style(Studio window)
        {
            StudioSkin.Attach(window);
        }

        internal static void Activate(Studio window)
        {
            StudioSkin.Change(window);
            L4Page view = (L4Page)window.pages[3].Tag;
            bool l4 = window.active == 3;
            if (view.heading != null)
                view.heading.Text = l4 ? "求生之路 2" : "逃离后室";
            if (view.subtitle != null)
                view.subtitle.Text = l4 ? "L E F T   4   D E A D   2" : view.originalSubtitle;
            window.Title = l4 ? "Mimi-mods · 求生之路 2 模组管理器" : "Mimi-mods · 逃离后室模组管理器";
            if (l4) view.UpdateDownloadButton();
            if (l4 && !view.started && !window.testing)
            {
                view.started = true;
                view.Scan();
            }
        }

        void Titles(DependencyObject d)
        {
            var t = d as TextBlock;
            if (t != null)
            {
                if (t.Text == "逃离后室")
                    heading = t;
                if (t.Text.StartsWith("E S C A P E"))
                {
                    subtitle = t;
                    originalSubtitle = t.Text;
                }
                return;
            }
            foreach (object o in LogicalTreeHelper.GetChildren(d))
                if (o is DependencyObject)
                    Titles((DependencyObject)o);
        }

        static void Put(Grid g, FrameworkElement c, int col, int row = 0)
        {
            Grid.SetColumn(c, col);
            Grid.SetRow(c, row);
            g.Children.Add(c);
        }

        static Grid Cols(int n, int fill)
        {
            var g = new Grid();
            for (int i = 0; i < n; i++)
                g.ColumnDefinitions.Add(
                    new ColumnDefinition
                    {
                        Width = i == fill ? new GridLength(1, GridUnitType.Star) : GridLength.Auto,
                    }
                );
            return g;
        }

        static TextBlock Note(string text, double font = 13, string color = "Muted")
        {
            var t = Studio.T(text, font, color);
            t.TextWrapping = TextWrapping.Wrap;
            t.TextTrimming = TextTrimming.None;
            t.LineHeight = 22;
            return t;
        }

        static Border Rule()
        {
            var b = new Border { Height = 1 };
            b.SetResourceReference(Border.BackgroundProperty, "Line");
            return b;
        }

        static void Gap(FrameworkElement item, double l, double t, double r, double b)
        {
            item.Margin = new Thickness(l, t, r, b);
        }

        static Grid Item(string glyph, string name, string version, string desc, TextBlock state)
        {
            var g = Cols(3, 1);
            Gap(g, 0, 15, 0, 15);
            var icon = Studio.Box(Studio.I(glyph, 23, "Accent"), "Well", 9);
            icon.Width = 44;
            icon.Height = 44;
            icon.VerticalAlignment = VerticalAlignment.Center;
            Gap(icon, 0, 0, 14, 0);
            Put(g, icon, 0);
            var stack = new StackPanel();
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(Studio.T(name, 16, "Txt", true));
            var v = Studio.T(version, 13, "Dim");
            Gap(v, 9, 2, 0, 0);
            row.Children.Add(v);
            stack.Children.Add(row);
            var text = Note(desc);
            Gap(text, 0, 3, 6, 0);
            stack.Children.Add(text);
            Put(g, stack, 1);
            Gap(state, 10, 0, 1, 0);
            Put(g, state, 2);
            return g;
        }

        void ShowTab()
        {
            s.Navigate(3);
        }

        L4Page(Studio window)
        {
            s = window;
            Titles(s.mark);
            Studio.shapes["l4med"] =
                "M8 6 V4 Q8 3 9 3 H15 Q16 3 16 4 V6 M4 6 H20 Q22 6 22 8 V19 Q22 21 20 21 H4 Q2 21 2 19 V8 Q2 6 4 6 Z M12 10 V17 M8.5 13.5 H15.5";
            Studio.shapes["l4gpu"] =
                "M4 3 H20 Q22 3 22 5 V16 Q22 18 20 18 H4 Q2 18 2 16 V5 Q2 3 4 3 Z M12 18 V22 M8 22 H16 M6 11 H9 L11 7 14 14 16 10 H18";
            Studio.shapes["l4shield"] = "M12 2 L21 5 V11 Q21 18 12 22 Q3 18 3 11 V5 Z M8 11 L11 14 16 9";
            Studio.shapes["starry"] =
                "M12 2 L14.9 8.2 21.8 9.1 16.8 14 18.1 21 12 17.6 5.9 21 7.2 14 2.2 9.1 9.1 8.2 Z";
            var tab = Studio.Btn("", ShowTab, "Bare");
            var line = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = Studio.I("l4med", 18);
            Gap(icon, 0, 0, 8, 0);
            line.Children.Add(icon);
            line.Children.Add(Studio.T("求生之路 2", 15, null, true));
            tab.Content = line;
            tab.Height = 39;
            AutomationProperties.SetName(tab, "求生之路 2");
            Studio.Tip(s.tabs[0], "逃离后室 · 模组管理");
            Studio.Tip(s.tabs[1], "逃离后室 · 按键设置");
            var strip = (StackPanel)s.tabs[0].Parent;
            strip.Children.Insert(2, tab);
            s.tabs[3] = tab;
            foreach (Button b in s.tabs)
            {
                b.Padding = new Thickness(10, 0, 10, 0);
                Gap(b, 0, 0, 4, 0);
            }
            s.pages[3] = page;
            page.Tag = this;
            page.Visibility = Visibility.Collapsed;
            s.board.Children.Add(page);
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            page.RowDefinitions.Add(new RowDefinition());
            page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Gap(page, 28, 11, 28, 7);
            var path = Cols(4, 1);
            var f = Studio.I("folder", 18, "Muted");
            Gap(f, 14, 0, 9, 0);
            Put(path, f, 0);
            Put(path, folder, 1);
            refresh = Studio.Btn("", Scan, "Bare", "refresh", "重新查找求生之路 2 并校验文件", 16);
            Put(path, refresh, 2);
            browse = Studio.Btn("选择目录", Choose, "Bare");
            Studio.Fore(browse, "Txt");
            Gap(browse, 0, 0, 5, 0);
            Put(path, browse, 3);
            var pathBox = Studio.Box(path);
            pathBox.Height = 44;
            StudioSkin.Folder(pathBox, folder);
            Put(page, pathBox, 0);
            var row = Cols(8, 6);
            Gap(row, 0, 7, 0, 3);
            var second = Cols(7, 5);
            Gap(second, 0, 0, 0, 6);
            subTabs[0] = Studio.Btn("枪械  23", Guns, "Bare");
            subTabs[1] = Studio.Btn("近战  15", Melee, "Bare");
            subTabs[2] = Studio.Btn("优化  3", Optimizations, "Bare");
            subTabs[3] = Studio.Btn("稳定性补丁", Patches, "Bare");
            subTabs[4] = Studio.Btn("已安装", Installed, "Bare");
            subTabs[5] = Studio.Btn("界面与开镜", Extras, "Bare");
            subTabs[6] = Studio.Btn("感染者  9", Infected, "Bare");
            subTabs[7] = Studio.Btn("幸存者  8", Survivors, "Bare");
            subTabs[8] = Studio.Btn("音效  8", Sounds, "Bare");
            subTabs[9] = Studio.Btn("玩法  9", Gameplay, "Bare");
            subTabs[11] = Studio.Btn("画质  11", Graphics, "Bare");
            subTabs[10] = Studio.Btn("物品  2", Items, "Bare");
            subTabs[4].Content = countText;
            for (int i = 0; i < subTabs.Length; i++)
            {
                var b = subTabs[i];
                Curve.HoverButton(b);
                b.FontSize = 14;
                b.FontWeight = FontWeights.SemiBold;
                b.MinWidth = 65;
                b.Padding = new Thickness(8, 0, 8, 0);
                b.Height = 32;
                Gap(b, 0, 0, i == 4 ? 0 : 4, 0);
                if (i == 2 || i == 3 || i == 5 || i == 9 || i == 10)
                    Put(
                        second,
                        b,
                        i == 10 ? 0
                            : i == 9 ? 1
                            : i == 2 ? 2
                            : i == 5 ? 3
                            : 4
                    );
                else
                    Put(
                        row,
                        b,
                        i == 4 ? 7
                            : i == 11 ? 5
                            : i >= 6 ? i - 4
                            : i
                    );
            }
            recommended = Studio.Btn(
                "一键安装推荐模组",
                Recommend,
                "Primary",
                "apply",
                "选择冲突组合、自动安装并排序",
                15
            );
            Curve.HoverButton(recommended);
            recommended.Height = 34;
            recommended.Padding = new Thickness(12, 0, 12, 0);
            Put(second, recommended, 6);
            var subMenu = new StackPanel();
            subMenu.Children.Add(row);
            subMenu.Children.Add(second);
            subMenu.Children.Add(Rule());
            Put(page, subMenu, 0, 1);
            var content = new StackPanel();
            var title = Cols(2, 0);
            Gap(title, 0, 23, 0, 4);
            Put(title, Studio.T("稳定性补丁", 18, "Txt", true), 0);
            Put(title, summary, 1);
            content.Children.Add(title);
            content.Children.Add(
                Item("l4gpu", "DXVK", "2.7.1 · x86", "将 Direct3D 9 调用转换为 Vulkan，需显卡驱动支持。", dx)
            );
            content.Children.Add(Rule());
            content.Children.Add(
                Item("l4shield", "L4N", "2.58.0", "修复部分引擎问题，包含客户端补丁和着色器。", neko)
            );
            content.Children.Add(Rule());
            var modRow = Cols(5, 1);
            Gap(modRow, 0, 13, 0, 17);
            var starIcon = Studio.Box(Studio.I("starry", 24, "Accent"), "Well", 9);
            starIcon.Width = 44;
            starIcon.Height = 44;
            starIcon.VerticalAlignment = VerticalAlignment.Center;
            Gap(starIcon, 0, 0, 14, 0);
            Put(modRow, starIcon, 0);
            var details = new StackPanel();
            details.Children.Add(Studio.T("星月夜 · M16", 16, "Txt", true));
            Gap(starNote, 0, 4, 4, 0);
            details.Children.Add(starNote);
            Put(modRow, details, 1);
            normal = Studio.Btn("安装普通版", Normal, "Soft", null, "使用普通检视背景");
            alternate = Studio.Btn("安装奶龙版", Alternate, "Soft", null, "包含额外的检视背景与音效");
            unstar = Studio.Btn("卸载", RemoveStar, "Bare", null, "仅卸载本工具安装的星月夜模组");
            Gap(normal, 5, 0, 0, 0);
            Gap(alternate, 8, 0, 0, 0);
            Gap(unstar, 6, 0, 0, 0);
            Put(modRow, normal, 2);
            Put(modRow, alternate, 3);
            Put(modRow, unstar, 4);
            starBlock.Children.Add(modRow);
            starBlock.Children.Add(Rule());
            library.Children.Add(starBlock);
            MenuRow();
            foreach (string id in L4Mods.order)
            {
                var item = new L4ModRow(this, id);
                modRows.Add(item);
                library.Children.Add(item.body);
            }
            BindingHelp();
            Gap(empty, 2, 19, 12, 0);
            library.Children.Add(empty);
            var options = Studio.T("Steam 启动选项", 15, "Txt", true);
            Gap(options, 0, 18, 0, 10);
            content.Children.Add(options);
            var flags = Cols(2, 0);
            var arg = Studio.T("-insecure", 15, "Txt", true);
            arg.FontFamily = new System.Windows.Media.FontFamily("Consolas");
            Gap(arg, 14, 0, 0, 0);
            Put(flags, arg, 0);
            var copy = Studio.Btn("", CopyFlag, "Bare");
            copy.Content = copyText;
            AutomationProperties.SetName(copy, "复制 -insecure");
            Gap(copy, 0, 0, 5, 0);
            Put(flags, copy, 1);
            var flagBox = Studio.Box(flags);
            flagBox.Height = 40;
            content.Children.Add(flagBox);
            var notes = Note(
                "L4N 会替换游戏主程序并修改运行内存。建议在 Steam 的游戏属性中添加 -insecure，避免进入 VAC 服务器。请移除 -vulkan，以便使用此处的 DXVK。"
            );
            Gap(notes, 0, 11, 0, 4);
            content.Children.Add(notes);
            var more = Note("安装器会备份本次覆盖的文件，保留现有模组和 Steam 启动选项。", 13, "Dim");
            Gap(more, 0, 3, 0, 16);
            content.Children.Add(more);
            patchScroll = Studio.Scroll(content);
            modScroll = Studio.Scroll(library);
            Put(page, patchScroll, 0, 2);
            Put(page, modScroll, 0, 2);
            var footer = new StackPanel();
            footer.Children.Add(Rule());
            Gap(status, 0, 8, 0, 8);
            footer.Children.Add(status);
            var buttons = Cols(5, 3);
            verify = Studio.Btn("校验文件", Check, "Bare", "refresh", "检查所有模组、主界面和稳定性补丁");
            restore = Studio.Btn("还原补丁", Undo, "Bare", "undo", "仅撤销上次安装的 DXVK 和 L4N");
            install = Studio.Btn("安装 DXVK + L4N", Apply, "Primary", "apply");
            clean = Studio.Btn(
                "一键还原纯净游戏",
                Clean,
                "Soft",
                "undo",
                "扫描模组、工坊缓存和补丁，确认后清理并还原原件",
                15
            );
            clean.Height = 34;
            clean.Padding = new Thickness(9, 0, 9, 0);
            Gap(clean, 6, 0, 5, 0);
            Put(buttons, verify, 0);
            Put(buttons, clean, 1);
            Put(buttons, restore, 2);
            Put(buttons, install, 4);
            tip.HorizontalAlignment = HorizontalAlignment.Right;
            Gap(tip, 8, 0, 2, 0);
            Put(buttons, tip, 3);
            footer.Children.Add(buttons);
            Put(page, footer, 0, 3);
            Buttons();
        }

        void Guns()
        {
            Select(0);
        }

        void Melee()
        {
            Select(1);
        }

        void Optimizations()
        {
            Select(2);
        }

        void Patches()
        {
            Select(3);
        }

        void Installed()
        {
            Select(4);
        }

        void Extras()
        {
            Select(5);
        }

        void Infected()
        {
            Select(6);
        }

        void Survivors()
        {
            Select(7);
        }

        void Sounds()
        {
            Select(8);
        }

        void Gameplay()
        {
            Select(9);
        }

        void Items()
        {
            Select(10);
        }

        void Graphics()
        {
            Select(11);
        }

        void Recommend()
        {
            if (!recommended.IsEnabled || s.busy)
                return;
            if (!PackWindow.HasOptional)
            {
                OfferDownload();
                return;
            }
            int mv = menuState == null ? 0 : int.Parse(menuState[0]);
            var pick = new L4Picker(s, modStates, star == null ? 0 : star.version, mv, star != null && star.ready);
            pick.dialog.ShowDialog();
            if (!pick.approved)
                return;
            if (
                pick.patch
                && !s.Ask(
                    "推荐方案需要稳定性补丁",
                    "此方案需要 L4N。将先备份并安装 DXVK 和 L4N，包含游戏主程序替换。请先退出游戏，确认信任来源后再继续。\n"
                        + root,
                    "安装补丁并继续"
                )
            )
                return;
            picks = pick.choices;
            includePatch = pick.patch;
            Start(12, root);
        }

        void MenuRow()
        {
            var g = Cols(4, 0);
            Gap(g, 0, 14, 6, 14);
            var info = new StackPanel();
            var caption = new StackPanel { Orientation = Orientation.Horizontal };
            var badge = Studio.Box(Studio.T("主界面", 12, "Accent", true), "Well", 5);
            badge.Padding = new Thickness(8, 3, 8, 3);
            Gap(badge, 0, 0, 10, 0);
            caption.Children.Add(badge);
            caption.Children.Add(Studio.T("魔女审判 · 艾玛与希罗", 15, "Txt", true));
            info.Children.Add(caption);
            Gap(menuNote, 0, 5, 6, 0);
            info.Children.Add(menuNote);
            Put(g, info, 0);
            soundtrack = Studio.Btn("装有声版", AudioMenu, "Soft", null, "包含内嵌音轨，保留游戏原音乐");
            noMusic = Studio.Btn("装静音版", SilentMenu, "Soft", null, "只换主菜单画面，不带额外音轨");
            restoreMenu = Studio.Btn("卸载", UndoMenu, "Bare", null, "还原初次安装前的背景视频");
            Gap(soundtrack, 4, 0, 0, 0);
            Gap(noMusic, 6, 0, 0, 0);
            Gap(restoreMenu, 3, 0, 0, 0);
            Put(g, soundtrack, 1);
            Put(g, noMusic, 2);
            Put(g, restoreMenu, 3);
            menuBlock.Children.Add(g);
            menuBlock.Children.Add(Rule());
            library.Children.Add(menuBlock);
        }

        void BindingHelp()
        {
            var heading = Studio.T("通用开镜设置", 15, "Txt", true);
            Gap(heading, 0, 16, 0, 6);
            adsHelp.Children.Add(heading);
            adsHelp.Children.Add(
                Note(
                    "在 Steam 启动选项中加入 -insecure，仅用于单人或允许插件的服务器。启动游戏后在控制台执行下方命令即可用 J 键开镜。若 J 已占用，请换成空闲键。"
                )
            );
            var block = Cols(3, 0);
            var syntax = Studio.T("bind j +alt1", 15, "Txt", true);
            syntax.FontFamily = new System.Windows.Media.FontFamily("Consolas");
            Gap(syntax, 14, 0, 5, 0);
            Put(block, syntax, 0);
            Put(
                block,
                Studio.Btn("复制启动参数", CopyLaunch, "Bare", null, "只复制 -insecure，不改 Steam 设置"),
                1
            );
            var copy = Studio.Btn("复制 J 键命令", CopyAim, "Soft", null, "复制到游戏控制台使用");
            Gap(copy, 5, 0, 6, 0);
            Put(block, copy, 2);
            var box = Studio.Box(block);
            box.Height = 46;
            Gap(box, 0, 9, 6, 8);
            adsHelp.Children.Add(box);
            adsHelp.Children.Add(
                Note("动画开镜无需上面的按键命令。两种开镜选一种即可，切换前先卸载当前版本。", 13, "Dim")
            );
            Gap(adsHelp, 0, 0, 0, 15);
            library.Children.Add(adsHelp);
        }

        void CopyLaunch()
        {
            CopyAdsText("-insecure");
        }

        void CopyAim()
        {
            CopyAdsText("bind j +alt1");
        }

        void CopyAdsText(string value)
        {
            try
            {
                Clipboard.SetText(value);
                Say("已复制  " + value, "Good");
            }
            catch (Exception e)
            {
                s.Alert("未能复制", e.Message);
            }
        }

        void AudioMenu()
        {
            AskMenu(1);
        }

        void SilentMenu()
        {
            AskMenu(2);
        }

        void UndoMenu()
        {
            AskMenu(0);
        }

        void AskMenu(int v)
        {
            if (
                running
                || s.busy
                || menuState == null
                || !(
                    v == 0 ? restoreMenu
                    : v == 1 ? soundtrack
                    : noMusic
                ).IsEnabled
            )
                return;
            var title = v == 0 ? "还原主界面" : "魔女审判 · 艾玛与希罗  /  " + (v == 1 ? "有声版" : "静音版");
            var message =
                v == 0
                    ? "将恢复初次安装前的 5 个主菜单背景位置。"
                    : "将备份并替换 5 个主菜单背景视频，开场动画和原音乐文件保持不变。\n"
                        + (v == 1 ? "视频自带音轨，可能和游戏原音乐同时播放。" : "视频不带音轨，保留游戏原音乐。");
            if (s.Ask(title, message + "\n请先退出求生之路 2。\n" + root, v == 0 ? "确认卸载" : "确认安装"))
                Start(v == 0 ? 11 : v + 8, root);
        }

        void MenuButtons(bool have)
        {
            string v = menuState == null ? "-" : menuState[0];
            bool allow = !running && supported && menuState != null && v != "-1";
            bool repair = have && menuState[1] == "1";
            soundtrack.IsEnabled = allow && (v != "1" || repair);
            noMusic.IsEnabled = allow && (v != "2" || repair);
            restoreMenu.Visibility = have ? Visibility.Visible : Visibility.Collapsed;
            restoreMenu.IsEnabled = allow && have;
            soundtrack.Content =
                v == "1" ? (repair ? "修复有声版" : "有声版 ✓")
                : have ? "换有声版"
                : "安装有声版";
            noMusic.Content =
                v == "2" ? (repair ? "修复静音版" : "静音版 ✓")
                : have ? "换静音版"
                : "安装静音版";
            menuNote.Text = menuState == null ? "请选择游戏目录。" : menuState[2].Split('\n')[0];
            menuNote.ToolTip = menuState == null ? "创意工坊 3678945376" : menuState[2] + "\n创意工坊 3678945376";
            Studio.Fore(
                menuNote,
                repair || v == "-1" ? "Bad"
                    : have ? "Good"
                    : "Muted"
            );
        }

        void Select(int i)
        {
            section = i;
            Library();
            modScroll.ScrollToTop();
            patchScroll.ScrollToTop();
            Curve.Move(i == 3 ? patchScroll : modScroll, 14, 6, 0, 295);
        }

        void Library()
        {
            bool patch = section == 3;
            patchScroll.Visibility =
                restore.Visibility =
                install.Visibility =
                    patch ? Visibility.Visible : Visibility.Collapsed;
            modScroll.Visibility = tip.Visibility = patch ? Visibility.Collapsed : Visibility.Visible;
            tip.Text =
                section == 2 ? "一次只试一项，按实际卡顿情况选择。"
                : section == 4 ? "只卸载选中的项目，保留其他模组。"
                : "同一把武器只选一款，配套文件自动管理。";
            if (section == 5)
                tip.Text = "主界面可单独还原，开镜版本二选一。";
            if (section == 6)
                tip.Text = "每类感染者可独立替换。";
            if (section == 7)
                tip.Text = "共 8 名幸存者，R18 项默认不选。";
            if (section == 8)
                tip.Text = "音效优先于模型自带的同名声音。";
            if (section == 9)
                tip.Text = "玩法脚本建议单人或本地房主使用。";
            if (section == 10)
                tip.Text = "只替换物品模型，打包声和动作可另选。";
            if (section == 11)
                tip.Text = "双卷一起安装。画质脚本建议单人或本地开房。";
            for (int i = 0; i < subTabs.Length; i++)
            {
                Studio.Fore(subTabs[i], section == i ? "Accent" : "Muted");
                if (section == i)
                    subTabs[i].SetResourceReference(Button.BackgroundProperty, "Glow");
                else
                    subTabs[i].Background = System.Windows.Media.Brushes.Transparent;
            }
            Studio.Fore(countText, section == 4 ? "Accent" : "Muted");
            bool haveStar = star != null && star.owned;
            starBlock.Visibility =
                section == 0 || section == 4 && haveStar ? Visibility.Visible : Visibility.Collapsed;
            int count = haveStar ? 1 : 0;
            bool haveMenu = menuState != null && (menuState[0] == "1" || menuState[0] == "2");
            menuBlock.Visibility =
                section == 5 || section == 4 && haveMenu ? Visibility.Visible : Visibility.Collapsed;
            adsHelp.Visibility = section == 5 ? Visibility.Visible : Visibility.Collapsed;
            MenuButtons(haveMenu);
            if (haveMenu)
                count++;
            foreach (L4ModRow row in modRows)
            {
                string[] state;
                if (!modStates.TryGetValue(row.id, out state))
                    state = new[] { "-", "请选择求生之路 2 游戏目录。" };
                bool have = state[0] == "1" || state[0] == "2";
                if (have)
                    count++;
                row.Update(
                    state,
                    section == row.category || section == 4 && have,
                    !running && supported && root.Length != 0
                );
            }
            countText.Text = "已安装  " + count;
            empty.Visibility = section == 4 && count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        internal void AskItem(string id, bool add)
        {
            if (running || s.busy || !supported || root.Length == 0)
                return;
            string[] item = L4Mods.Info(id);
            string action = add ? (modStates[id][0] == "2" ? "修复" : "安装") : "卸载";
            string msg = item[3] + "  ·  " + item[4] + "\n";
            if (add)
            {
                msg += item[5] + "\n" + (item[6].Length > 0 ? item[6] + "\n" : "");
                if (id == L4Mods.Flat)
                    msg += "包含第三方插件，请只在信任作者时安装。\n";
                if (id == L4Mods.Generic)
                    msg +=
                        "将写入第三方 freeaim.dll 与 freeaim.vdf，请只在信任来源时安装。不会修改启动参数或按键。\n";
                msg += "所需空间最多 " + item[7] + "，请先退出游戏。";
            }
            else
                msg += "仅移除此项和不再使用的配套文件，保留其他模组。请先退出游戏。";
            if (s.Ask(action + " · " + item[4], msg + "\n" + root, "确认" + action))
            {
                selected = id;
                Start(add ? 7 : 8, root);
            }
        }

        void Buttons()
        {
            Library();
            clean.IsEnabled = !running && supported && root.Length > 0;
            UpdateDownloadButton();
            refresh.IsEnabled = browse.IsEnabled = !running;
            verify.IsEnabled = !running && root.Length > 0;
            restore.IsEnabled = !running && supported && canRestore;
            install.IsEnabled = !running && supported && diff != null && diff.Count > 0 && !canRestore;
            normal.IsEnabled = alternate.IsEnabled = unstar.IsEnabled = false;
            unstar.Visibility = Visibility.Collapsed;
            if (running)
            {
                starNote.Text = "正在检查模组…";
                Studio.Fore(starNote, "Muted");
                return;
            }
            normal.Content = "安装普通版";
            alternate.Content = "安装奶龙版";
            string note = "等待选择游戏目录";
            string color = "Muted";
            if (starError.Length != 0)
            {
                note = "文件冲突 · 悬停查看详情";
                color = "Bad";
            }
            else if (star != null)
            {
                bool active = star.version > 0;
                bool editable = star.owned || !active;
                bool ok = editable && star.ready && supported;
                normal.IsEnabled = ok && (star.version != 1 || star.missing);
                alternate.IsEnabled = ok && (star.version != 2 || star.missing);
                unstar.IsEnabled = star.owned && supported;
                if (star.owned)
                    unstar.Visibility = Visibility.Visible;
                if (active)
                {
                    string label = star.version == 1 ? "普通版" : "奶龙版";
                    normal.Content = star.version == 1 ? (star.missing ? "修复普通版" : "普通版 ✓") : "换普通版";
                    alternate.Content =
                        star.version == 2 ? (star.missing ? "修复奶龙版" : "奶龙版 ✓") : "换奶龙版";
                    note =
                        label
                        + (
                            star.missing ? " · 文件缺失"
                            : star.owned ? " · 已安装"
                            : " · 由其他工具安装"
                        );
                    color = star.missing ? "Bad" : "Good";
                    if (!star.ready)
                    {
                        note = label + " · 需要 L4N";
                        color = "Bad";
                    }
                }
                else
                {
                    note = star.ready ? "未安装 · 选择一个版本" : "请先在稳定性补丁中安装 L4N";
                    string[] car;
                    if (
                        modStates.TryGetValue(L4Mods.Car, out car)
                        && (car[0] == "1" || car[0] == "2" || car[0] == "3")
                    )
                    {
                        normal.IsEnabled = alternate.IsEnabled = false;
                        note = "请先卸载 C.A.R 灭世者";
                        color = "Accent";
                    }
                    if (
                        modStates.TryGetValue(L4Mods.Hq, out car)
                        && (car[0] == "1" || car[0] == "2" || car[0] == "3")
                    )
                    {
                        normal.IsEnabled = alternate.IsEnabled = false;
                        note = "请先卸载 HQ 整包";
                        color = "Accent";
                    }
                }
            }
            starNote.Text = note;
            starNote.ToolTip = starError.Length == 0 ? note : starError;
            Studio.Fore(starNote, color);
        }

        void Normal()
        {
            AskStar(1);
        }

        void Alternate()
        {
            AskStar(2);
        }

        void RemoveStar()
        {
            AskStar(0);
        }

        void AskStar(int v)
        {
            if (
                star == null
                || running
                || !(
                    v == 0 ? unstar
                    : v == 1 ? normal
                    : alternate
                ).IsEnabled
            )
                return;
            string title = v == 0 ? "卸载星月夜 · M16" : "星月夜 · M16  /  " + (v == 1 ? "普通版" : "奶龙版");
            string msg =
                v == 0
                    ? "仅移除本安装器写入的星月夜文件，保留其他模组和稳定性补丁。"
                    : (v == 1 ? "使用普通检视背景。" : "包含奶龙检视背景与音效。")
                        + "\n模组包含第三方插件 jc_weapons.dll 和着色器 DLL，请确认信任来源。";
            if (
                s.Ask(
                    title,
                    msg + "\n请先退出求生之路 2。\n" + root,
                    v == 0 ? "确认卸载"
                        : star.version == 0 ? "确认安装"
                        : "确认更改"
                )
            )
                Start(v == 0 ? 6 : v + 3, root);
        }

        void CopyFlag()
        {
            try
            {
                Clipboard.SetText("-insecure");
                copyText.Text = "已复制";
            }
            catch (Exception e)
            {
                s.Alert("未能复制参数", e.Message);
            }
        }

        void Choose()
        {
            using (var d = new Forms.FolderBrowserDialog())
            {
                d.Description = "选择包含 left4dead2.exe 的求生之路 2 根目录";
                d.ShowNewFolderButton = false;
                if (root.Length > 0)
                    d.SelectedPath = root;
                if (d.ShowDialog(new Studio.FolderHost(s)) == Forms.DialogResult.OK)
                    Start(1, d.SelectedPath);
            }
        }

        void Scan()
        {
            Start(0, "");
        }

        void Check()
        {
            Start(1, root);
        }

        void Clean()
        {
            if (!clean.IsEnabled || s.busy)
                return;
            pending = null;
            keepAll = false;
            Start(13, root);
        }

        void Apply()
        {
            if (!install.IsEnabled)
                return;
            if (
                s.Ask(
                    "安装求生之路 2 补丁",
                    "请先退出游戏。将备份并写入 "
                        + diff.Count
                        + " 个文件。\n"
                        + root
                        + "\n\nL4N 会替换游戏主程序，建议使用 -insecure 启动。",
                    "确认安装"
                )
            )
                Start(2, root);
        }

        void Undo()
        {
            if (
                restore.IsEnabled
                && s.Ask(
                    "还原稳定性补丁",
                    "将还原上次安装 DXVK 和 L4N 前的文件。移除 L4N 后，星月夜、平行步枪等模组将无法正常使用。\n"
                        + root,
                    "确认还原"
                )
            )
                Start(3, root);
        }

        void Say(string msg, string color)
        {
            status.Text = msg;
            Studio.Fore(status, color);
            status.ToolTip = msg;
        }

        void Start(int op, string path)
        {
            if (running || s.busy)
                return;
            running = true;
            task = op;
            target = path;
            batchResult = "";
            if (op >= 2)
            {
                s.busy = true;
                s.Counter();
            }
            Buttons();
            Say(
                op == 0 ? "正在查找求生之路 2…"
                    : op == 1 ? "正在校验文件…"
                    : op == 2 ? "正在备份并安装补丁，请勿拔出 U 盘…"
                    : "正在还原文件…",
                "Accent"
            );
            if (op >= 4)
                Say(op == 6 ? "正在卸载星月夜…" : "正在安装并校验星月夜，请勿拔出 U 盘…", "Accent");
            if (op == 7 || op == 8)
                Say(
                    (op == 7 ? "正在安装并校验 " : "正在卸载 ") + L4Mods.Info(selected)[4] + "，请勿拔出 U 盘…",
                    "Accent"
                );
            if (op >= 9 && op <= 11)
                Say(op == 11 ? "正在还原原主界面…" : "正在备份并校验主界面视频，请勿拔出 U 盘…", "Accent");
            if (op == 12)
                Say("正在准备推荐模组，请勿拔出 U 盘…", "Accent");
            dx.Text = neko.Text = "检查中";
            Studio.Fore(dx, "Dim");
            Studio.Fore(neko, "Dim");
            if (op == 13)
                Say("正在扫描本地模组和备份，确认后才会清理…", "Accent");
            if (op == 14)
                Say("正在还原纯净游戏，请勿退出安装器…", "Accent");
            var worker = new BackgroundWorker();
            worker.WorkerReportsProgress = true;
            worker.ProgressChanged += Progress;
            worker.DoWork += Work;
            worker.RunWorkerCompleted += Done;
            worker.RunWorkerAsync();
        }

        void Progress(object sender, ProgressChangedEventArgs a)
        {
            if (!s.Dispatcher.CheckAccess())
            {
                if (!s.Dispatcher.HasShutdownStarted)
                    s.Dispatcher.BeginInvoke(
                        new ProgressChangedEventHandler(Progress),
                        new object[] { sender, a }
                    );
                return;
            }
            if (running && task >= 12)
                Say(a.ProgressPercentage + "%   " + (string)a.UserState, "Accent");
        }

        void Work(object sender, DoWorkEventArgs args)
        {
            if (task == 0)
                target = L4Pack.Detect();
            if (target.Length == 0)
                return;
            if (task == 2 || task == 4 || task == 5 || task == 7 || task == 9 || task == 10 || task == 12)
                L4Mods.ValidatePayload();
            L4Pack.Validate(target, false);
            List<string> before = null;
            if (task >= 4 && task <= 8)
                before = L4Mods.Vpks(target);
            if (task == 2)
                L4Pack.Install(target, diff);
            if (task == 3)
                L4Pack.Restore(target, false);
            if (task >= 4 && task <= 6)
                L4Star.Change(target, task == 6 ? 0 : task - 3);
            if (task == 7 || task == 8)
                L4Mods.Change(target, selected, task == 7);
            if (task >= 9 && task <= 11)
                L4Menu.Change(target, task == 11 ? 0 : task - 8);
            if (task == 12)
                batchResult = L4Batch.Run(target, picks, includePatch, (BackgroundWorker)sender);
            if (task == 13)
            {
                args.Result = L4Clean.Plan(target, (BackgroundWorker)sender);
                return;
            }
            if (task == 14)
            {
                if (
                    pending == null
                    || !String.Equals(
                        pending.root,
                        Path.GetFullPath(target).TrimEnd('\\'),
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                    throw new IOException("游戏目录已更改，请重新扫描。");
                batchResult = pending.Run(keepAll, (BackgroundWorker)sender);
                pending = null;
            }
            if (before != null)
            {
                var enable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (task == 4 || task == 5)
                    L4Order.Enable(enable, "star1");
                if (task == 7)
                    L4Order.Enable(enable, selected);
                try
                {
                    L4Order.Sync(target, before, enable);
                }
                catch (Exception e)
                {
                    batchResult = "模组操作已完成，加载顺序未更新。\n" + e.Message;
                }
            }
            var result = new Dictionary<string, string[]>();
            L4Star now = null;
            string problem = "";
            try
            {
                now = new L4Star(target);
                problem = now.problem;
            }
            catch (Exception e)
            {
                problem = e.Message;
            }
            var vault = new L4Mods(target);
            foreach (string id in L4Mods.order)
                result.Add(
                    id,
                    vault.Status(id, problem != "" || now != null && now.version > 0, now != null && now.ready)
                );
            args.Result = new object[]
            {
                L4Pack.Differences(target),
                L4Pack.Supported(target),
                L4Pack.CanRestore(target),
                now,
                problem,
                result,
                L4Menu.State(target),
            };
        }

        void Done(object sender, RunWorkerCompletedEventArgs args)
        {
            if (!s.Dispatcher.CheckAccess())
            {
                if (!s.Dispatcher.HasShutdownStarted)
                    s.Dispatcher.BeginInvoke(
                        new RunWorkerCompletedEventHandler(Done),
                        new object[] { sender, args }
                    );
                return;
            }
            ((BackgroundWorker)sender).Dispose();
            if (!s.IsLoaded)
                return;
            if (task >= 2)
            {
                s.busy = false;
                s.Counter();
            }
            running = false;
            if (task == 13)
            {
                Buttons();
                if (args.Error != null)
                {
                    Say("扫描已停止，未改动游戏。", "Bad");
                    s.Alert("无法还原纯净游戏", args.Error.GetBaseException().Message);
                    return;
                }
                pending = (L4Clean)args.Result;
                if (pending.items.Count == 0)
                {
                    pending = null;
                    Say("未发现需要清理的模组或补丁，原版主程序已校验。", "Good");
                    return;
                }
                Say("请核对清理范围。尚未改动任何文件。", "Accent");
                var box = new L4CleanBox(s, pending);
                box.dialog.ShowDialog();
                if (!box.approved)
                {
                    pending = null;
                    Say("已取消清理，未更改任何文件。", "Muted");
                    return;
                }
                keepAll = box.backup.IsChecked == true;
                Start(14, target);
                return;
            }
            if (args.Error != null || target.Length == 0)
            {
                modStates.Clear();
                star = null;
                starError = "";
                menuState = null;
                root = task >= 2 ? target : "";
                diff = null;
                supported = false;
                canRestore = false;
                folder.Text = root == "" ? "请选择求生之路 2 根目录" : root;
                folder.ToolTip = folder.Text;
                dx.Text = neko.Text = "待校验";
                summary.Text = "适配游戏 2.2.4.3";
                Say(
                    args.Error == null
                        ? "未自动找到游戏，请选择包含 left4dead2.exe 的目录。"
                        : "操作未完成，请确认目录并重新校验。",
                    "Muted"
                );
                Buttons();
                if (args.Error != null)
                    s.Alert("求生之路 2", args.Error.GetBaseException().Message);
                return;
            }
            object[] res = (object[])args.Result;
            root = target;
            folder.Text = root;
            folder.ToolTip = root;
            diff = (List<string>)res[0];
            supported = (bool)res[1];
            canRestore = (bool)res[2];
            star = (L4Star)res[3];
            starError = (string)res[4];
            menuState = (string[])res[6];
            modStates.Clear();
            foreach (var pair in (Dictionary<string, string[]>)res[5])
                modStates.Add(pair.Key, pair.Value);
            int dxCount = diff.Contains("d3d9.dll") ? 1 : 0;
            int nekoCount = diff.Count - dxCount;
            dx.Text = dxCount == 0 ? "已安装" : "待安装";
            Studio.Fore(dx, dxCount == 0 ? "Good" : "Accent");
            neko.Text =
                nekoCount == 0 ? "已安装"
                : nekoCount == 79 ? "待安装"
                : nekoCount + " 个文件有差异";
            Studio.Fore(neko, nekoCount == 0 ? "Good" : "Accent");
            summary.Text = supported ? "游戏版本 2.2.4.3" : "需游戏版本 2.2.4.3";
            if (!supported)
                Say("游戏版本与补丁不匹配，已停用写入。", "Bad");
            else if (batchResult.Length > 0)
            {
                Say(batchResult.Split('\n')[0], batchResult.Contains("\n") ? "Accent" : "Good");
                if (batchResult.Contains("\n"))
                    s.Alert("求生之路 2 · 操作结果", batchResult);
            }
            else if (task >= 9)
                Say(
                    task == 11
                        ? "已还原安装前的主界面，开场动画和音乐未改动。"
                        : "主界面"
                            + (task == 9 ? "有声版" : "静音版")
                            + " · 5 个视频校验通过，重新启动游戏即可查看。",
                    "Good"
                );
            else if (task == 7 && selected == L4Mods.Generic)
                Say("通用开镜已安装。请阅读下方启动参数和按键说明。", "Good");
            else if (task >= 7)
                Say(
                    L4Mods.Info(selected)[4]
                        + (
                            task == 7
                                ? " · 已安装并校验，进游戏后在附加组件中确认启用。"
                                : " · 已卸载，其他模组已保留。"
                        ),
                    "Good"
                );
            else if (starError.Length > 0)
                Say(starError.Split('\n')[0], "Bad");
            else if (task >= 4)
                Say(
                    task == 6
                        ? "已卸载星月夜，稳定性补丁未改动。"
                        : "星月夜" + (task == 4 ? "普通版 · 229" : "奶龙版 · 234") + " 个文件校验通过。",
                    "Good"
                );
            else if (task == 3)
                Say("已还原上次安装前的文件。", "Good");
            else if (diff.Count == 0)
                Say(
                    (task == 2 ? "安装完成，" : "")
                        + "稳定性补丁 80 / 80 已校验  ·  模组按需安装，进游戏后检查附加组件。",
                    "Good"
                );
            else if (canRestore)
                Say("已有上次安装的备份，请先还原，再安装。", "Muted");
            else
                Say("有 " + diff.Count + " 个文件缺失或与内置版本不同。安装前请退出游戏。", "Muted");
            Buttons();
        }
    }
}

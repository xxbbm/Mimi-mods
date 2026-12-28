using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

public static partial class DawnUI
{
    static readonly DependencyProperty Choice = DependencyProperty.RegisterAttached(
        "Choice",
        typeof(Check),
        typeof(DawnUI)
    );

    sealed class Check
    {
        Border rail,
            knob;
        Border row;
        TranslateTransform move = new TranslateTransform();
        ScaleTransform press = new ScaleTransform();
        bool? old;

        public Check(Button b, Border container, TextBlock status)
        {
            row = container;
            knob = new Border
            {
                Width = 16,
                Height = 16,
                CornerRadius = new CornerRadius(8),
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(3, 0, 0, 0),
                RenderTransformOrigin = new Point(.5, .5),
            };
            var group = new TransformGroup();
            group.Children.Add(press);
            group.Children.Add(move);
            knob.RenderTransform = group;
            rail = new Border
            {
                Width = 39,
                Height = 22,
                CornerRadius = new CornerRadius(11),
                Child = knob,
            };
            b.Content = rail;
            b.SetValue(Choice, this);
            Button(b, "bare");
            b.Padding = new Thickness(0);
            b.Width = 47;
            b.MinWidth = 0;
            b.Height = 34;
            b.MinHeight = 0;
            b.Margin = new Thickness(0, 0, 14, 0);
            b.VerticalAlignment = VerticalAlignment.Center;
            Paint(F<bool>(b, "State"), false);
        }

        public void Paint(bool on, bool animate)
        {
            Bg(rail, on ? "Txt" : "Off");
            Bg(knob, on ? "Bg" : "Well");
            if (old.HasValue && on == old.Value)
                return;
            double end = on ? 17 : 0;
            if (animate && Motion() && row.IsVisible)
            {
                To(move, TranslateTransform.XProperty, end, 290, on ? .6 : -.6);
                var swell = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
                Key(swell, 1, 0, 0, 0, 1, 1);
                Key(swell, 1.32, 70, .35, 0, .3, 1);
                Key(swell, .92, 165, .21, .75, .2, 1);
                Key(swell, 1, 300, .14, .7, .3, 1);
                press.BeginAnimation(ScaleTransform.ScaleXProperty, swell);
            }
            else
            {
                move.BeginAnimation(TranslateTransform.XProperty, null);
                move.X = end;
                press.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            }
            old = on;
        }
    }

    internal static Border Ordinal(int value)
    {
        var number = Text(value.ToString("00"), 14, "Dim", false);
        number.FontFamily = new FontFamily("Consolas");
        number.Opacity = .76;
        var index = new Border
        {
            Child = number,
            VerticalAlignment = VerticalAlignment.Center,
            Height = 18,
            BorderThickness = new Thickness(0, 0, 1, 0),
            IsHitTestVisible = false,
        };
        index.SetResourceReference(Border.BorderBrushProperty, "Line");
        return index;
    }

    sealed partial class Shell
    {
        readonly Dictionary<Grid, Border> positions = new Dictionary<Grid, Border>();
        UniformGrid shelf;
        TextBlock countLabel;
        Grid footer;
        Grid buttons;

        void Home()
        {
            directory = (Border)((Grid)Get<TextBlock>("location").Parent).Parent;
            body.Children.Remove(directory);
            Add(head, directory, 0, 0);
            directory.HorizontalAlignment = HorizontalAlignment.Right;
            directory.Margin = new Thickness(0);
            directory.CornerRadius = new CornerRadius(20);
            directory.Height = 37;
            directory.BorderThickness = new Thickness(0);
            Bg(directory, "Well");
            Button(Get<Button>("refresh"), "bare");
            var browse = Get<Button>("browse");
            Button(browse, "soft");
            browse.SetResourceReference(Control.BackgroundProperty, "Raised");
            browse.Height = 29;
            browse.MinHeight = 0;
            browse.Padding = new Thickness(12, 0, 12, 0);
            Fg(browse, "Txt");
            var path = Get<TextBlock>("location");
            path.SetBinding(FrameworkElement.ToolTipProperty, new Binding("Text") { Source = path });
            path.FontSize = 12.5;
            Hero();
            body.RowDefinitions[0].Height = new GridLength(160);
            body.RowDefinitions[1].Height = new GridLength(61);
            var count = Get<TextBlock>("count");
            var top = (Grid)count.Parent;
            top.Margin = new Thickness(26, 0, 15, 0);
            bar = (StackPanel)((Button)Get<IList>("bulk")[0]).Parent;
            foreach (var b in bar.Children.OfType<Button>())
            {
                Button(b, "bare");
                b.Padding = new Thickness(11, 0, 11, 0);
            }
            foreach (var gauge in top.Children.OfType<StackPanel>().Where(v => v != bar))
            {
                gauge.Opacity = 0;
                gauge.IsHitTestVisible = false;
            }
            count.Visibility = Visibility.Collapsed;
            var t = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var heading = Text("全部模组", 19, "Txt", true);
            heading.FontWeight = FontWeights.Bold;
            t.Children.Add(heading);
            var line = new Border
            {
                Width = 1,
                Height = 14,
                Margin = new Thickness(15, 1, 15, 0),
            };
            Bg(line, "Line");
            t.Children.Add(line);
            countLabel = Text("", 13, "Muted", false);
            countLabel.Margin = new Thickness(0, 2, 0, 0);
            t.Children.Add(countLabel);
            top.Children.Add(t);
            var stack = (StackPanel)list.Content;
            stack.Margin = new Thickness(19, 0, 19, 0);
            stack.Children.Clear();
            shelf = new UniformGrid { Columns = 4 };
            stack.Children.Add(shelf);
            foreach (object mod in mods)
                Card(mod);
            ForecastPanel(t);
            list.SizeChanged += delegate
            {
                Fit();
            };
            var status = Get<TextBlock>("status");
            footer = (Grid)status.Parent;
            buttons = (Grid)Get<Button>("apply").Parent;
            footer.Margin = new Thickness(25, 5, 25, 0);
            status.Margin = new Thickness(1, 2, 6, 0);
            status.FontSize = 12.5;
            buttons.Margin = new Thickness(-9, 0, 0, 0);
            foreach (string name in new[] { "apply", "undo", "remove" })
            {
                var b = Get<Button>(name);
                Button(b, name == "apply" ? "primary" : "bare");
                if (name == "apply")
                {
                    b.Height = 42;
                    b.MinWidth = 158;
                    var c = (StackPanel)b.Content;
                    foreach (var text in c.Children.OfType<TextBlock>())
                        Fg(text, "Bg");
                    foreach (var v in c.Children.OfType<Viewbox>())
                        if (v.Child is Grid)
                            foreach (var p in ((Grid)v.Child).Children.OfType<Path>())
                                p.SetResourceReference(Shape.StrokeProperty, "Bg");
                }
            }
            Count();
        }

        void Card(object mod)
        {
            var wrap = F<Border>(mod, "wrap");
            shelf.Children.Add(wrap);
            Bg(wrap, "DawnPaper");
            wrap.CornerRadius = new CornerRadius(17);
            wrap.Margin = new Thickness(6, 6, 6, 6);
            wrap.BorderThickness = new Thickness(0);
            var row = (Grid)wrap.Child;
            var haze = (Border)row.Children[0];
            haze.CornerRadius = new CornerRadius(17);
            haze.Margin = new Thickness(0);
            var label = F<Button>(mod, "label");
            var words = (Grid)label.Content;
            Button(label, "card");
            label.Background = Brushes.Transparent;
            label.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            label.VerticalContentAlignment = VerticalAlignment.Center;
            label.Padding = new Thickness(17, 13, 13, 11);
            Grid.SetColumnSpan(label, 3);
            words.ColumnDefinitions[0].Width = new GridLength(0);
            words.ColumnDefinitions[3].Width = new GridLength(0);
            words.Children[0].Visibility = Visibility.Collapsed;
            words.Children[1].Visibility = Visibility.Collapsed;
            words.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var title = (TextBlock)words.Children[2];
            title.FontSize = 15.5;
            title.FontWeight = FontWeights.SemiBold;
            title.Margin = new Thickness(0, 0, 27, 0);
            Fg(title, "Txt");
            var caption = (TextBlock)words.Children[3];
            caption.Visibility = Visibility.Collapsed;
            var index = Ordinal(shelf.Children.Count);
            positions.Add(words, index);
            words.Children.Add(index);
            var state = F<TextBlock>(mod, "status");
            state.Visibility = Visibility.Collapsed;
            var info = (Button)row.Children[2];
            info.Visibility = Visibility.Collapsed;
            var spec = Field(mod, "spec");
            string intro = F<string>(spec, "Desc"),
                key = F<string>(spec, "Key"),
                shortcut = F<string>(spec, "Hint");
            if (key == "guide")
            {
                intro = "沿地面显示通往队友的路线。靠近支持的门锁、面板或电脑时，会自动提示解谜线索。";
                shortcut = "M  打开导航和设置";
            }
            if (key == "gaia")
            {
                title.Text = "盖亚枪械";
                intro = "在商店选用盖亚狂徒或侦察幻影。房主可开启队友伤害，切换关卡后自动关闭。";
                shortcut = "B 选枪  ·  左键射击  ·  右键开镜  ·  R 换弹  ·  Y 检视";
            }
            if (key == "escquick")
            {
                intro = "故事模式的简单或普通难度下，单人玩家或房主可以直接重开当前关卡。";
                shortcut = "1 秒内连按 3 次 Esc";
            }
            if (key == "hostpanel")
            {
                title.Text = "房间管理";
                intro = "房主可查看邀请码、管理最多 16 名成员，并调整房间保护设置。";
                shortcut = "F1  打开房间管理";
            }
            Hint(w, wrap, intro, shortcut, state);
            AutomationProperties.SetHelpText(label, intro + " " + shortcut);
            Action showDetails = delegate
            {
                if (!info.IsEnabled || !wrap.IsVisible)
                    return;
                FloatHint h;
                if (hints.TryGetValue(w, out h))
                    h.Close();
                info.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent, info));
            };
            wrap.PreviewMouseRightButtonUp += delegate(object sender, MouseButtonEventArgs e)
            {
                e.Handled = true;
                showDetails();
            };
            wrap.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == System.Windows.Input.Key.F1 || e.Key == System.Windows.Input.Key.Apps)
                {
                    e.Handled = true;
                    showDetails();
                }
            };
            ToolTipService.SetIsEnabled(label, false);
            var toggle = F<Button>(mod, "toggle");
            Grid.SetColumn(toggle, 0);
            Grid.SetColumnSpan(toggle, 3);
            toggle.HorizontalAlignment = HorizontalAlignment.Right;
            ToolTipService.SetIsEnabled(toggle, false);
            new Check(toggle, wrap, state);
            new Tilt(wrap, row, words, new Thickness(0));
        }

        void Fit()
        {
            if (root.ActualHeight < 1 || root.ActualWidth < 1)
                return;
            double ht = root.ActualHeight;
            bool dense = ht < 693;
            body.RowDefinitions[0].Height = new GridLength(Math.Max(110, Math.Min(180, Math.Round(ht * .196))));
            if (library != null)
                library.RowDefinitions[0].Height = body.RowDefinitions[0].Height;
            body.RowDefinitions[1].Height = new GridLength(dense ? 49 : 59);
            body.RowDefinitions[3].Height = new GridLength(dense ? 74 : 84);
            double photo = Math.Min(86, Math.Round(body.RowDefinitions[0].Height.Value * .555 / 2) * 2);
            portrait.Width = portrait.Height = photo + 12;
            portrait.Margin = new Thickness(0, 0, dense ? 22 : 31, 0);
            portrait.CornerRadius = new CornerRadius(photo * .20 + 6);
            rim.CornerRadius = new CornerRadius(photo * .20);
            heroTitle.FontSize = dense ? 29 : 36;
            if (list.ActualHeight < 1)
                return;
            int cols = 3;
            shelf.Columns = cols;
            footer.RowDefinitions[1].Height = new GridLength(dense ? 23 : 30);
            double h = Math.Max(44, Math.Floor(list.ActualHeight / Math.Ceiling((double)mods.Count / cols)) - 12);
            foreach (object item in mods)
            {
                var wrap = F<Border>(item, "wrap");
                wrap.MinHeight = h;
                wrap.MaxHeight = h;
                var label = F<Button>(item, "label");
                var words = (Grid)label.Content;
                var title = (TextBlock)words.Children[2];
                title.FontSize = list.ActualWidth > 961 ? 16 : 14.5;
                bool narrow = list.ActualWidth < 941;
                words.ColumnDefinitions[0].Width = new GridLength(narrow ? 36 : 49);
                var index = positions[words];
                index.Margin = new Thickness(0, 0, narrow ? 10 : 17, 0);
                ((TextBlock)index.Child).FontSize = narrow ? 12 : 14;
                title.Margin = new Thickness(0);
                label.Padding = new Thickness(narrow ? 15 : 21, 0, 65, 0);
            }
        }

        public void Count()
        {
            ClearForecast();
            mode.IsEnabled = !Get<bool>("busy");
            bool detecting = Get<bool>("pending") || Get<TextBlock>("location").Text.StartsWith("正在查找");
            int active = 0,
                installed = 0,
                add = 0,
                remove = 0;
            foreach (object item in mods)
            {
                bool on = F<bool>(Field(item, "toggle"), "State"),
                    has = F<bool>(item, "installed");
                if (on)
                    active++;
                if (has)
                    installed++;
                if (has && !on)
                    remove++;
                if (!has && on)
                    add++;
                var s = F<TextBlock>(item, "status");
                if (!on && !has)
                    s.Text = detecting ? "检测中" : "未安装";
                Fg(
                    s,
                    has == on ? (has ? "Good" : "Dim")
                        : on ? "Accent"
                        : "Bad"
                );
            }
            string msg = "已选 " + active + " / " + mods.Count;
            if (countLabel.Text != msg)
            {
                countLabel.Text = msg;
                if (countLabel.IsVisible)
                    Rise(countLabel, 0);
            }
            Totals(detecting, installed, add, remove);
        }
    }
}

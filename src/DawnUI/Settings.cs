using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

public static partial class DawnUI
{
    sealed partial class Shell
    {
        List<Action<int>> fans = new List<Action<int>>();

        void Bloom()
        {
            int i = 0;
            foreach (var action in fans)
                action(40 * i++);
        }

        void Fan(Border sample, int n)
        {
            var swatch = (Grid)sample.Child;
            var b = (Button)sample.Parent;
            var mount = new Grid
            {
                Width = 63,
                Height = 67,
                Margin = new Thickness(5, 0, 3, 0),
            };
            swatch.Children.RemoveAt(0);
            swatch.Children.Insert(0, mount);
            string[] colors = new[]
            {
                "C9350B FF560A FF9056 FFD3AB",
                "234293 3D80F1 76B4FF B5E3FF",
                "0E554C 149078 52C99B B7EFCA",
                "6477A6 A1B1D8 D7E3F4 FFFFFF",
            }[n]
                .Split(' ');
            var tx = new List<RotateTransform>();
            for (int i = 0; i < 4; i++)
            {
                var rot = new RotateTransform(-34 + 20 * i);
                var leaf = new Border
                {
                    Width = 24,
                    Height = 46,
                    CornerRadius = new CornerRadius(5),
                    Background = Grad(colors[i], i == 0 ? colors[i] : colors[i - 1]),
                    BorderThickness = new Thickness(1),
                    BorderBrush = Ink("59FFFFFF"),
                    RenderTransformOrigin = new Point(.5, .8),
                    RenderTransform = rot,
                    Margin = new Thickness(2, 0, 0, 0),
                };
                if (i == 3)
                    leaf.Child = new Ellipse
                    {
                        Width = 5,
                        Height = 5,
                        Fill = Ink("A0323235"),
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Margin = new Thickness(0, 0, 0, 6),
                    };
                mount.Children.Add(leaf);
                tx.Add(rot);
            }
            b.MouseEnter += delegate
            {
                for (int i = 0; i < tx.Count; i++)
                    To(tx[i], RotateTransform.AngleProperty, (i - 1.5) * 32, 408, (i - 1.5) * 3);
            };
            b.MouseLeave += delegate
            {
                for (int i = 0; i < tx.Count; i++)
                    To(tx[i], RotateTransform.AngleProperty, -34 + i * 20, 350, 0);
            };
            fans.Add(
                delegate(int delay)
                {
                    if (!Motion() || b.IsMouseOver)
                        return;
                    for (int i = 0; i < tx.Count; i++)
                        tx[i]
                            .BeginAnimation(
                                RotateTransform.AngleProperty,
                                Glide(-40, -34 + i * 20, 460, delay + i * 24, i * 3)
                            );
                }
            );
            b.Height = 82;
            sample.Height = 82;
            sample.CornerRadius = new CornerRadius(16);
            Bg(sample, "Well");
            Button(b, "row");
            b.Padding = new Thickness(0);
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            ((FrameworkElement)swatch.Children[2]).Margin = new Thickness(1, 0, 10, 0);
            sample.SizeChanged += delegate
            {
                bool narrow = sample.ActualWidth < 148;
                mount.LayoutTransform = narrow ? new ScaleTransform(.69, .69) : Transform.Identity;
                ((TextBlock)swatch.Children[1]).FontSize = narrow ? 13 : 14;
                ((FrameworkElement)swatch.Children[2]).Margin = new Thickness(1, 0, narrow ? 6 : 10, 0);
            };
            ((TextBlock)swatch.Children[1]).FontSize = 14;
            Fg((TextBlock)swatch.Children[1], "Txt");
        }

        const double iconSlotWidth = 128;
        readonly Button[] iconOptions = new Button[3];
        readonly Path[] iconChecks = new Path[3];
        readonly TranslateTransform iconPillMove = new TranslateTransform();
        int shownIconMode = -1;

        void PaintIconPicker()
        {
            if (iconOptions[2] == null)
                return;
            int picked = iconMode == 1 || iconMode == 2 ? iconMode : 0;
            bool animate =
                shownIconMode >= 0 && picked != shownIconMode && iconOptions[picked].IsVisible && Motion();
            if (animate)
                To(
                    iconPillMove,
                    TranslateTransform.XProperty,
                    picked * iconSlotWidth,
                    320,
                    (picked > shownIconMode ? 1 : -1) * 2.7
                );
            else if (shownIconMode != picked)
            {
                iconPillMove.BeginAnimation(TranslateTransform.XProperty, null);
                iconPillMove.X = picked * iconSlotWidth;
            }
            for (int i = 0; i < 3; i++)
            {
                bool selected = i == picked;
                var button = iconOptions[i];
                var tick = iconChecks[i];
                Fg((TextBlock)((Grid)button.Content).Children[1], selected ? "Txt" : "Muted");
                AutomationProperties.SetItemStatus(button, selected ? "已选择" : "未选择");
                if (animate)
                    Fade(tick, selected ? 1 : 0, selected ? 230 : 100);
                else
                    tick.Opacity = selected ? 1 : 0;
            }
            shownIconMode = picked;
        }

        Image IconSample(bool dark, double size)
        {
            var art = new Image
            {
                Source = IconPreview(dark),
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                SnapsToDevicePixels = true,
            };
            RenderOptions.SetBitmapScalingMode(art, BitmapScalingMode.HighQuality);
            return art;
        }

        void AddIconOption(Grid host, int i, string label, string tip)
        {
            var b = new Button
            {
                Width = iconSlotWidth,
                Height = 42,
                MinWidth = 0,
                MinHeight = 0,
                Padding = new Thickness(0),
                Margin = new Thickness(i * iconSlotWidth, 0, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                ToolTip = tip,
            };
            AutomationProperties.SetName(b, label);
            AutomationProperties.SetAutomationId(b, "ProgramIcon" + i);
            AutomationProperties.SetHelpText(b, tip);
            Button(b, "row");
            b.Background = Brushes.Transparent;
            var row = new Grid();
            b.Content = row;
            var scale = new ScaleTransform();
            var art = new Grid
            {
                Width = i == 0 ? 37 : 31,
                Height = 32,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(i == 0 ? 9 : 20, 0, 0, 0),
                RenderTransformOrigin = new Point(.5, .5),
                RenderTransform = scale,
            };
            if (i == 0)
            {
                var day = IconSample(false, 25);
                var night = IconSample(true, 25);
                day.HorizontalAlignment = HorizontalAlignment.Left;
                day.VerticalAlignment = VerticalAlignment.Top;
                night.HorizontalAlignment = HorizontalAlignment.Right;
                night.VerticalAlignment = VerticalAlignment.Bottom;
                art.Children.Add(day);
                art.Children.Add(night);
            }
            else
                art.Children.Add(IconSample(i == 2, 30));
            row.Children.Add(art);
            var text = Text(label, 13, "Txt", true);
            text.Margin = new Thickness(i == 0 ? 50 : 61, 0, 0, 0);
            text.HorizontalAlignment = HorizontalAlignment.Left;
            row.Children.Add(text);
            var tick = Glyph("M2 6L5.4 9.4L12 2.4", "Accent", 12, 10, false);
            tick.StrokeThickness = 1.9;
            tick.HorizontalAlignment = HorizontalAlignment.Right;
            tick.Margin = new Thickness(0, 0, 8, 0);
            row.Children.Add(tick);
            iconChecks[i] = tick;
            iconOptions[i] = b;
            host.Children.Add(b);
            b.MouseEnter += delegate
            {
                To(scale, ScaleTransform.ScaleXProperty, 1.09, 255, .023);
                To(scale, ScaleTransform.ScaleYProperty, 1.09, 255, .023);
            };
            b.MouseLeave += delegate
            {
                To(scale, ScaleTransform.ScaleXProperty, 1, 220, 0);
                To(scale, ScaleTransform.ScaleYProperty, 1, 220, 0);
            };
            b.Click += delegate
            {
                ChangeIconMode(i);
            };
        }

        void IconPicker(Grid palette)
        {
            // Keep the existing settings sections and wallpaper controls at their original indices.
            palette.Height = 156;
            palette.RowDefinitions.Add(Row(82));
            palette.RowDefinitions.Add(Row(74));
            var line = new Grid();
            line.ColumnDefinitions.Add(new ColumnDefinition());
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var frame = new Border
            {
                CornerRadius = new CornerRadius(16),
                Margin = new Thickness(0, 10, 0, 0),
                Padding = new Thickness(17, 0, 10, 0),
                Child = line,
            };
            Bg(frame, "Well");
            Grid.SetColumnSpan(frame, 4);
            Add(palette, frame, 0, 1);
            var copy = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
            };
            copy.Children.Add(Text("程序图标", 15, "Txt", true));
            const string description = "窗口、任务栏和托盘随选择切换，程序文件固定为浅色。";
            var note = Text(description, 12, "Dim", false);
            note.TextTrimming = TextTrimming.CharacterEllipsis;
            note.Margin = new Thickness(0, 3, 0, 0);
            note.ToolTip = description;
            copy.Children.Add(note);
            Add(line, copy, 0, 0);
            var host = new Grid { Width = 3 * iconSlotWidth, Height = 42 };
            var track = new Border
            {
                CornerRadius = new CornerRadius(15),
                Padding = new Thickness(4),
                Child = host,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Bg(track, "Bg");
            Add(line, track, 1, 0);
            var pill = new Border
            {
                Width = iconSlotWidth,
                Height = 42,
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Left,
                IsHitTestVisible = false,
                RenderTransform = iconPillMove,
            };
            Bg(pill, "Well");
            pill.SetResourceReference(Border.BorderBrushProperty, "Line");
            host.Children.Add(pill);
            AddIconOption(host, 0, "跟随系统", "根据 Windows 的浅色或深色模式自动切换图标");
            AddIconOption(host, 1, "浅色", "始终使用白底黑字图标");
            AddIconOption(host, 2, "深色", "始终使用黑底白字图标");
            PaintIconPicker();
        }

        void Settings()
        {
            var panel = (StackPanel)((ScrollViewer)pages[2]).Content;
            panel.Margin = new Thickness(23, 0, 24, 0);
            var samples = Get<Border[]>("looks");
            for (int i = 0; i < samples.Length; i++)
                Fan(samples[i], i);
            IconPicker((Grid)((Button)samples[0].Parent).Parent);
            foreach (var g in panel.Children.OfType<Grid>())
            {
                if (g.Children[0] is TextBlock)
                {
                    var title = (TextBlock)g.Children[0];
                    title.FontSize = 18;
                    title.Margin = new Thickness(0);
                    g.Margin = new Thickness(1, g == panel.Children[0] ? 0 : 17, 0, 11);
                    foreach (var b in g.Children.OfType<Border>())
                        b.Visibility = Visibility.Collapsed;
                }
                foreach (var btn in g.Children.OfType<Button>())
                {
                    if (btn.GetType().Name == "Switch")
                    {
                        SwitchStyle(btn, false);
                        continue;
                    }
                    if (btn.Content is Border)
                        continue;
                    Button(btn, "soft");
                }
            }
            foreach (var g in panel.Children.OfType<Grid>().Where(g => g.Children.OfType<Slider>().Any()))
                g.Height = 35;
            var block = (Border)((Grid)Get<Border>("thumb").Parent).Parent;
            block.CornerRadius = new CornerRadius(16);
            Bg(block, "Well");
            foreach (var key in new[] { "built", "import", "forget" })
            {
                var b = Get<Button>(key);
                Button(b, "soft");
                b.SetResourceReference(Control.BackgroundProperty, "Raised");
                Fg(b, "Txt");
            }
            var replay = F<Button>(Get<Grid>("board").Tag, "replay");
            replay.Click += delegate
            {
                Bloom();
            };
            var link = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Left,
                Height = 29,
                Margin = new Thickness(0, 5, 0, 5),
                Content = Text("仅供非商业使用   /   许可与署名   ↗", 12, "Dim", false),
                Padding = new Thickness(7, 0, 7, 0),
            };
            Button(link, "bare");
            panel.Children.Add(link);
            var reports=new Button {
                Height=34, Padding=new Thickness(7,0,7,0), Margin=new Thickness(0,2,0,12),
                HorizontalAlignment=HorizontalAlignment.Left,Content="导出崩溃记录"
            };
            Button(reports,"bare");
            Fg(reports,"Txt");
            reports.Click+=delegate{((Studio)w).ExportCrashes();};
            var tools=new WrapPanel();
            tools.Children.Add(reports);
            panel.Children.Add(tools);
            var remove=new Button {
                Height=34, Padding=new Thickness(7,0,7,0), Margin=new Thickness(0,2,0,12),
                HorizontalAlignment=HorizontalAlignment.Left,Content="卸载 Mimi-mods"
            };
            Button(remove,"bare");
            remove.Foreground=new SolidColorBrush(Color.FromRgb(194,58,77));
            remove.Click+=delegate{((Studio)w).RequestRemoval();};
            tools.Children.Add(remove);
            link.Click += delegate
            {
                License();
            };
        }

        string ReadLicense(string resource)
        {
            using (var stream = w.GetType().Assembly.GetManifestResourceStream(resource))
            using (var file = new System.IO.StreamReader(stream))
                return file.ReadToEnd();
        }

        void License()
        {
            string value =
                ReadLicense("Mimi.License")
                + "\n\nDawnUI\n"
                + ReadLicense("MMSJDY.DawnLicense")
                + "\r\n\r\n"
                + ReadLicense("Mimi.Galaxy")
                + "\n\nMIT · 早期版本\n"
                + ReadLicense("Mimi.MIT")
                + "\n\nViGEm.NET\n"
                + ReadLicense("Pad.License");
            var modal = new Window
            {
                Title = "Mimi-mods · 许可与署名",
                Owner = w,
                Width = 570,
                Height = 524,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                FontFamily = w.FontFamily,
            };
            modal.SetResourceReference(Window.BackgroundProperty, "Bg");
            var text = new TextBox
            {
                Text =
                    "Mimi-mods   ·   米米世界大玉\r\n本版仅供非商业使用，请勿商用。\r\n\r\nDawnUI   ·   清晨方白晓\r\nhttps://github.com/csuyincs-creator/dawnui\r\n\r\n参考意图提示、剪辑浮签、分段导航、弹性开关与折扇色卡，使用 WPF 实现。原库采用非商业许可，商业用途请先联系作者。\r\n\r\n"
                    + value.Replace("\r", "").Replace("\n", "\r\n"),
                FontSize = 14,
                IsReadOnly = true,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(20),
            };
            Fg(text, "Txt");
            modal.Content = text;
            modal.PreviewKeyDown += delegate(object sender, System.Windows.Input.KeyEventArgs e)
            {
                if (e.Key == System.Windows.Input.Key.Escape)
                    modal.Close();
            };
            modal.ShowDialog();
        }
    }
}

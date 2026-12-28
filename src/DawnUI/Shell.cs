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
using System.Windows.Threading;

public static partial class DawnUI
{
    static void Add(Grid panel, UIElement child, int col, int row)
    {
        Grid.SetColumn(child, col);
        Grid.SetRow(child, row);
        panel.Children.Add(child);
    }

    static RowDefinition Row(double h)
    {
        return new RowDefinition { Height = h == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(h) };
    }

    static Path Glyph(string shape, string key, double w, double h, bool filled)
    {
        var p = new Path
        {
            Data = Geometry.Parse(shape),
            Width = w,
            Height = h,
            Stretch = Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center,
            StrokeThickness = 1.55,
            StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
        };
        p.SetResourceReference(filled ? Shape.FillProperty : Shape.StrokeProperty, key);
        return p;
    }

    sealed partial class Shell
    {
        Window w;
        Grid root,
            main,
            head,
            cover,
            body,
            mark,
            tools;
        StackPanel tabsPanel,
            bar;
        Button[] tabs;
        FrameworkElement[] pages;
        IList mods;
        Border slug;
        TranslateTransform slide = new TranslateTransform();
        ScaleTransform stretch = new ScaleTransform();
        ScrollViewer list;
        int previous = -1,
            theme = -1;
        Button mode;

        T Get<T>(string name)
        {
            return F<T>(w, name);
        }

        public Shell(Window v)
        {
            w = v;
            root = Get<Grid>("root");
            main = Get<Grid>("mainPane");
            mark = Get<Grid>("mark");
            cover = Get<Grid>("leftFrame");
            tabs = Get<Button[]>("tabs");
            pages = Get<FrameworkElement[]>("pages");
            mods = Get<IList>("mods");
            list = Get<ScrollViewer>("list");
            body = Get<Grid>("body");
        }

        public void Setup()
        {
            Header();
            Home();
            WatchIcons();
            Settings();
            Cover();
            Sync();
            Page(false);
            w.Loaded += delegate
            {
                if (tools == null)
                    Shortcuts();
                Place(false);
                Fit();
                Preview();
                Count();
                DawnTools.Apply(w, Get<int>("active"));
                Resize();
                Rise(head, 0);
                Entrance();
            };
            root.SizeChanged += delegate
            {
                Resize();
            };
        }

        Grid rail,
            nav;
        TextBlock headline;
        Border directory,
            railBack;

        void Header()
        {
            head = (Grid)main.Children[0];
            main.Children.Remove(head);
            main.RowDefinitions[0].Height = new GridLength(0);
            root.RowDefinitions.Add(Row(72));
            root.RowDefinitions.Add(Row(0));
            Grid.SetRow(main, 1);
            Grid.SetColumn(main, 1);
            var col = root.ColumnDefinitions[0];
            col.MinWidth = col.MaxWidth = 86;
            Add(root, head, 1, 0);
            head.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
            head.ColumnDefinitions[1].Width = GridLength.Auto;
            foreach (var f in head.Children.OfType<Border>())
            {
                f.Opacity = 0;
                f.IsHitTestVisible = false;
            }
            tabsPanel = (StackPanel)tabs[0].Parent;
            head.Children.Remove(tabsPanel);
            tabsPanel.Margin = new Thickness(0);
            tabsPanel.Orientation = Orientation.Vertical;
            tabsPanel.VerticalAlignment = VerticalAlignment.Top;
            tabsPanel.HorizontalAlignment = HorizontalAlignment.Center;
            rail = new Grid();
            rail.RowDefinitions.Add(Row(86));
            rail.RowDefinitions.Add(Row(0));
            rail.RowDefinitions.Add(Row(75));
            railBack = new Border { Child = rail, BorderThickness = new Thickness(0, 0, 1, 0) };
            Bg(railBack, "Well");
            railBack.SetResourceReference(Border.BorderBrushProperty, "Line");
            Add(root, railBack, 0, 0);
            Grid.SetRowSpan(railBack, 2);
            var logo = new Canvas
            {
                Width = 50,
                Height = 32,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var monogram = Glyph(
                "M2 23 L10 6 Q11 4 13 4 H17 L19 14 L27 5 Q28 4 30 4 H34 L26 23 H20 L24 14 L17 22 H15 L13 14 L9 23 Z M29 23 L37 5 H43 L45 15 L53 5 H60 L52 23 H46 L50 14 L43 22 H41 L39 14 L35 23Z",
                "Txt",
                44,
                19,
                true
            );
            Position(logo, monogram, 1, 8);
            var markDot = new Ellipse
            {
                Width = 6,
                Height = 6,
                Fill = Ink("FF550E"),
            };
            Position(logo, markDot, 41, 2);
            logo.ToolTip = "Mimi-mods   " + ((TextBlock)((StackPanel)mark.Children[0]).Children[2]).Text;
            Add(rail, logo, 0, 0);
            nav = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Top,
            };
            Add(rail, nav, 0, 1);
            slug = new Border
            {
                Width = 62,
                Height = 62,
                VerticalAlignment = VerticalAlignment.Top,
                CornerRadius = new CornerRadius(18),
                IsHitTestVisible = false,
                Margin = new Thickness(0, 4, 0, 0),
            };
            var g = new TransformGroup();
            g.Children.Add(stretch);
            g.Children.Add(slide);
            slug.RenderTransform = g;
            slug.RenderTransformOrigin = new Point(.5, .5);
            Bg(slug, "Txt");
            nav.Children.Add(slug);
            nav.Children.Add(tabsPanel);
            string[] names = { "后室", "按键", "外观", "求生 2" };
            string[] glyphs =
            {
                "M5 3H8Q10 3 10 5V8Q10 10 8 10H5Q3 10 3 8V5Q3 3 5 3Z M5 14H8Q10 14 10 16V19Q10 21 8 21H5Q3 21 3 19V16Q3 14 5 14Z M16 14H19Q21 14 21 16V19Q21 21 19 21H16Q14 21 14 19V16Q14 14 16 14Z M14 6.5H21M17.5 3V10",
                "M4 5H20 Q22 5 22 7V17Q22 19 20 19H4Q2 19 2 17V7Q2 5 4 5Z M6 9H6.1M10 9H10.1M14 9H14.1M18 9H18.1M6 12H6.1M10 12H10.1M14 12H14.1M18 12H18.1M8 15.2H16",
                "M10 2Q22 2 22 12Q22 16 17 16H15Q13 16 14 19Q15 22 11 22Q2 21 2 12Q2 4 10 2Z M7 10A1 1 0 1 0 7 10.01 M11 7A1 1 0 1 0 11 7.01 M16 9A1 1 0 1 0 16 9.01 M7 15A1 1 0 1 0 7 15.01",
                "M3 9Q3 6 6 6H18Q21 6 21 9L23 17Q23 22 19 19L16 16H8L5 19Q1 22 1 17Z M6 11H10M8 9V13M15 12H15.2M18 10H18.2",
            };
            for (int i = 0; i < tabs.Length; i++)
            {
                var b = tabs[i];
                Button(b, "card");
                b.Background = Brushes.Transparent;
                b.Width = 62;
                b.Height = 62;
                b.MinWidth = 0;
                b.MinHeight = 0;
                b.Margin = new Thickness(0, 4, 0, 4);
                b.Padding = new Thickness(0);
                b.ToolTip = AutomationProperties.GetName(b);
                var p = new StackPanel
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                var ico = Glyph(glyphs[i], "Txt", 21, 20, false);
                ico.StrokeThickness = 1.6;
                p.Children.Add(ico);
                var s = Text(names[i], 11.5, "Txt", true);
                s.HorizontalAlignment = HorizontalAlignment.Center;
                s.Margin = new Thickness(0, 5, 0, 0);
                p.Children.Add(s);
                b.Content = p;
            }
            tabsPanel.SizeChanged += delegate
            {
                Place(false);
            };
            var chrome = (StackPanel)Get<Button>("zoomButton").Parent;
            Grid.SetColumn(chrome, 1);
            chrome.HorizontalAlignment = HorizontalAlignment.Right;
            chrome.Margin = new Thickness(15, 0, 19, 0);
            foreach (var b in chrome.Children.OfType<Button>())
            {
                Button(b, "bare");
                b.Height = b.Width = 34;
                b.Margin = new Thickness(1, 0, 1, 0);
                b.Padding = new Thickness(0);
            }
            var titles = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(26, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            var word = Text("Mimi-mods", 19, "Txt", true);
            word.FontFamily = new FontFamily("Segoe UI");
            word.FontWeight = FontWeights.Bold;
            word.Margin = new Thickness(0, -1, 0, 0);
            titles.Children.Add(word);
            var divider = new Border
            {
                Height = 18,
                Width = 1,
                Margin = new Thickness(17, 0, 17, 0),
            };
            Bg(divider, "Line");
            titles.Children.Add(divider);
            headline = Text("模组库", 16, "Txt", true);
            titles.Children.Add(headline);
            Add(head, titles, 0, 0);
            mode = new Button
            {
                Height = 39,
                Width = 39,
                HorizontalAlignment = HorizontalAlignment.Center,
                Padding = new Thickness(0),
            };
            Button(mode, "soft");
            mode.SetResourceReference(Control.BackgroundProperty, "Bg");
            Add(rail, mode, 0, 2);
            mode.Click += delegate
            {
                if (!Get<bool>("busy") && !Get<bool>("capturing"))
                    w.GetType()
                        .GetMethod("SelectLook", All)
                        .Invoke(w, new object[] { IsDay(theme) ? night : day });
            };
            var credit = (Grid)main.Children[main.Children.Count - 1];
            credit.Margin = new Thickness(25, 0, 26, 6);
            main.RowDefinitions[2].Height = new GridLength(31);
            Dock();
        }

        int day = 3,
            night = 1;

        bool IsDay(int i)
        {
            return i == 0 || i == 3;
        }

        public void Sync()
        {
            int i = Get<int>("theme");
            if (i == theme)
                return;
            if (IsDay(i))
                day = i;
            else
                night = i;
            theme = i;
            ColorHero();
            string desc = IsDay(i) ? "切换至深色主题" : "切换至浅色主题";
            AutomationProperties.SetName(mode, desc);
            mode.ToolTip = desc;
            var p = IsDay(i)
                ? Glyph(
                    "M19 15A9 9 0 0 1 9 3A9.2 9.2 0 1 0 19 15 Z M16 3L17 6 20 7 17 8 16 11 15 8 12 7 15 6Z",
                    "Txt",
                    19,
                    19,
                    true
                )
                : Glyph(
                    "M7 12A5 5 0 1 1 17 12A5 5 0 1 1 7 12M12 1V3M12 21V23M1 12H3M21 12H23M4 4L5.5 5.5M18.5 18.5L20 20M4 20L5.5 18.5M18.5 5.5L20 4",
                    "Txt",
                    18,
                    18,
                    false
                );
            mode.Content = p;
            mode.IsEnabled = !Get<bool>("busy");
            if (Motion() && w.IsLoaded)
            {
                var rot = new RotateTransform();
                p.RenderTransform = rot;
                p.RenderTransformOrigin = new Point(.5, .5);
                rot.BeginAnimation(RotateTransform.AngleProperty, Glide(-110, 0, 480, 0, 12));
            }
        }

        void Place(bool animate)
        {
            var b = tabs[Get<int>("active")];
            if (b.ActualWidth < 1)
                return;
            double pos = DockY(b);
            double dx = pos - slide.Y;
            if (animate)
                To(slide, TranslateTransform.YProperty, pos, 370, Math.Sign(dx) * 1.8);
            else
            {
                slide.BeginAnimation(TranslateTransform.YProperty, null);
                slide.Y = pos;
            }
            stretch.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            if (!Motion() || !animate || Math.Abs(dx) < 1)
                return;
            var a = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            Key(a, 1, 0, 0, 0, 1, 1);
            Key(a, 1 + Math.Min(.48, Math.Abs(dx) / 360), 80, .24, .43, .4, 1);
            Key(a, .952, 217, .22, .88, .27, 1);
            Key(a, 1, 395, .14, .5, .24, 1);
            stretch.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }

        public void Page(bool anim)
        {
            FloatHint pop;
            if (hints.TryGetValue(w, out pop))
                pop.Close();
            int n = Get<int>("active");
            for (int i = 0; i < tabs.Length; i++)
            {
                string color = i == n ? "Bg" : "Muted";
                Fg(tabs[i], color);
                var panel = (StackPanel)tabs[i].Content;
                foreach (var t in panel.Children.OfType<TextBlock>())
                    Fg(t, color);
                foreach (var p in panel.Children.OfType<Path>())
                    p.SetResourceReference(Shape.StrokeProperty, color);
            }
            headline.Text = new[] { "模组库", "后室按键", "外观设置", "模组库" }[n];
            directory.Visibility = n == 0 ? Visibility.Visible : Visibility.Collapsed;
            Place(anim);
            Preview();
            if (n == 1 || n == 3)
                DawnTools.Apply(w, n);
            ArrangeGame(n);
            if (n != previous && anim)
            {
                Rise(headline, 0);
                if (n == 2)
                    Bloom();
                if (n == 0 || n == 3)
                    Entrance();
            }
            previous = n;
        }
    }
}

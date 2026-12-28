using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

internal partial class Studio
{
    // Use short, finite compositor timelines. No extra render tick or global timer.
    internal sealed class Curve
    {
        internal static bool Enabled()
        {
            return Studio.Motion && SystemParameters.ClientAreaAnimation;
        }

        static KeyTime At(int ms)
        {
            return KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms));
        }

        static DoubleAnimationUsingKeyFrames Line(
            double start,
            double finish,
            int duration,
            int delay,
            bool bounce,
            bool arc
        )
        {
            if (!Enabled() || start == finish)
                return null;
            var a = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            a.KeyFrames.Add(new DiscreteDoubleKeyFrame(start, At(0)));
            if (delay > 0)
                a.KeyFrames.Add(new DiscreteDoubleKeyFrame(start, At(delay)));
            if (bounce)
            {
                double beyond =
                    finish + Math.Sign(finish - start) * Math.Min(1.2, Math.Abs(finish - start) * .055);
                a.KeyFrames.Add(
                    new SplineDoubleKeyFrame(
                        beyond,
                        At(delay + duration * 7 / 10),
                        new KeySpline(.19, .79, .25, 1)
                    )
                );
            }
            a.KeyFrames.Add(
                new SplineDoubleKeyFrame(
                    finish,
                    At(delay + duration),
                    arc ? new KeySpline(.37, .02, .21, 1) : new KeySpline(.16, .94, .23, 1)
                )
            );
            return a;
        }

        internal static void Ease(Animatable o, DependencyProperty dp, double start, double end, int ms)
        {
            o.BeginAnimation(dp, null);
            o.SetValue(dp, end);
            if (Enabled() && start != end)
                o.BeginAnimation(dp, Line(start, end, ms == 160 ? 230 : 315, 0, ms == 160, false));
        }

        internal static void Fade(UIElement el, double start, double end, int ms)
        {
            el.BeginAnimation(UIElement.OpacityProperty, null);
            el.Opacity = end;
            if (Enabled() && start != end)
                el.BeginAnimation(UIElement.OpacityProperty, Line(start, end, ms, 0, false, true));
        }

        internal static void Move(FrameworkElement el, double dx, double dy, int delay, int ms)
        {
            if (!Enabled())
                return;
            var t = new TranslateTransform();
            el.RenderTransform = t;
            if (dx != 0)
                t.BeginAnimation(TranslateTransform.XProperty, Line(dx, 0, ms, delay, false, false));
            if (dy != 0)
                t.BeginAnimation(TranslateTransform.YProperty, Line(dy, 0, ms, delay, false, true));
        }

        internal static void Reveal(FrameworkElement el, int step)
        {
            var s = el.Parent as Grid;
            var host = s == null ? null : s.Tag as StudioSkin;
            double dx = host == null ? 0 : host.direction * 22;
            if (Enabled())
            {
                Move(el, dx, step, 0, 340);
                Fade(el, .18, 1, 215);
            }
            else
            {
                el.RenderTransform = Transform.Identity;
                Fade(el, 1, 1, 0);
            }
        }

        internal static void Stretch(FrameworkElement el, double from, int ms)
        {
            if (!Enabled())
                return;
            el.RenderTransformOrigin = new Point(.5, .5);
            var t = new ScaleTransform();
            el.RenderTransform = t;
            t.BeginAnimation(ScaleTransform.ScaleXProperty, Line(from, 1, ms, 0, true, false));
            t.BeginAnimation(ScaleTransform.ScaleYProperty, Line(from, 1, ms, 0, true, false));
        }

        internal static void ShowBars(ScaleTransform scale)
        {
            if (!Enabled())
                return;
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, Line(.45, 1, 360, 0, true, false));
        }

        internal static void Trace(Path path)
        {
            if (!Enabled())
                return;
            path.BeginAnimation(Shape.StrokeDashOffsetProperty, Line(410, 0, 820, 95, false, true));
        }

        static ContentPresenter Presenter(DependencyObject root)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
            {
                var item = VisualTreeHelper.GetChild(root, i);
                var center = item as ContentPresenter;
                if (center != null)
                    return center;
                center = Presenter(item);
                if (center != null)
                    return center;
            }
            return null;
        }

        static void Lift(Button b, bool active)
        {
            // Leave the hit target fixed under the cursor.
            var el = Presenter(b);
            if (el == null)
                return;
            var t = el.RenderTransform as TranslateTransform;
            if (!Enabled())
            {
                if (t != null && !t.IsFrozen)
                {
                    t.BeginAnimation(TranslateTransform.YProperty, null);
                    t.Y = 0;
                }
                return;
            }
            if (t == null || t.IsFrozen)
            {
                t = new TranslateTransform();
                el.RenderTransform = t;
            }
            double from = t.Y,
                to = active ? -2 : 0;
            t.BeginAnimation(TranslateTransform.YProperty, null);
            t.Y = to;
            if (from != to)
                t.BeginAnimation(
                    TranslateTransform.YProperty,
                    Line(from, to, active ? 180 : 220, 0, false, false)
                );
        }

        internal static void HoverButton(Button b)
        {
            b.MouseEnter += Enter;
            b.MouseLeave += Leave;
        }

        static void Enter(object source, MouseEventArgs e)
        {
            var b = (Button)source;
            if (b.IsEnabled)
                Lift(b, true);
        }

        static void Leave(object source, MouseEventArgs e)
        {
            Lift((Button)source, false);
        }
    }

    internal sealed class ModLine
    {
        readonly StudioSkin host;
        readonly Border wrapper,
            plate,
            haze;
        readonly Viewbox icon;
        readonly TextBlock caption;
        readonly Grid words;
        readonly Button toggle;
        bool on;

        internal ModLine(StudioSkin skin, Border wrap)
        {
            host = skin;
            wrapper = wrap;
            var row = (Grid)wrap.Child;
            var label = (Button)row.Children[0];
            toggle = (Button)row.Children[2];
            words = (Grid)label.Content;
            icon = (Viewbox)words.Children[0];
            var title = (TextBlock)words.Children[1];
            caption = (TextBlock)words.Children[2];
            var state = (TextBlock)words.Children[3];
            label.Padding = new Thickness(10, 0, 4, 0);
            words.ColumnDefinitions[0].Width = new GridLength(46);
            words.ColumnDefinitions[1].Width = new GridLength(1, GridUnitType.Star);
            words.ColumnDefinitions[2].Width = new GridLength(0);
            words.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            words.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(caption, 1);
            Grid.SetRow(caption, 1);
            Grid.SetRowSpan(state, 2);
            state.VerticalAlignment = VerticalAlignment.Center;
            state.FontWeight = FontWeights.SemiBold;
            state.Margin = new Thickness(8, 0, 1, 0);
            title.FontSize = 14;
            title.FontWeight = FontWeights.SemiBold;
            caption.FontSize = 12.5;
            caption.TextTrimming = TextTrimming.CharacterEllipsis;
            caption.Margin = new Thickness(0, 1, 0, 0);
            string original = caption.Text;
            if (original.StartsWith("M ") || original.StartsWith("B ") || original.StartsWith("Enter "))
            {
                caption.Inlines.Clear();
                var parts = original.Split('·');
                for (int i = 0; i < parts.Length; i++)
                {
                    string p = parts[i].Trim();
                    if (i != 0)
                        caption.Inlines.Add("  ·  ");
                    if (p == "左键射击")
                        p = "左键 射击";
                    int pos = p.IndexOf(' ');
                    if (pos < 1)
                    {
                        caption.Inlines.Add(p);
                        continue;
                    }
                    var key = new System.Windows.Documents.Run(p.Substring(0, pos))
                    {
                        FontWeight = FontWeights.SemiBold,
                    };
                    key.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "Muted");
                    caption.Inlines.Add(key);
                    caption.Inlines.Add(p.Substring(pos));
                }
            }
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            plate = Studio.Box(null, "Well", 9);
            plate.Width = plate.Height = 34;
            plate.HorizontalAlignment = HorizontalAlignment.Left;
            Grid.SetRowSpan(plate, 2);
            words.Children.Insert(0, plate);
            icon.Margin = new Thickness(7, 0, 0, 0);
            Grid.SetRowSpan(icon, 2);
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.HorizontalAlignment = HorizontalAlignment.Left;
            haze = Studio.Box(null, "Hover", 8);
            haze.IsHitTestVisible = false;
            Grid.SetColumnSpan(haze, 3);
            haze.Margin = new Thickness(0, 1, 0, 1);
            haze.Opacity = 0;
            row.Children.Insert(0, haze);
            wrap.MouseEnter += Enter;
            wrap.MouseLeave += Leave;
            wrap.Tag = this;
        }

        void Enter(object sender, MouseEventArgs e)
        {
            Curve.Fade(haze, haze.Opacity, .9, 160);
            Curve.Stretch(icon, 1.14, 260);
            Curve.Move(words, -3, 0, 0, 195);
        }

        void Leave(object sender, MouseEventArgs e)
        {
            Curve.Fade(haze, haze.Opacity, 0, 190);
        }

        internal static void SetState(Border element, bool selected)
        {
            var item = element.Tag as ModLine;
            if (item != null)
                item.Select(selected);
        }

        void Select(bool value)
        {
            if (on == value)
                return;
            on = value;
            plate.SetResourceReference(Border.BackgroundProperty, value ? "Glow" : "Well");
            if (wrapper.IsVisible && Curve.Enabled())
            {
                Curve.Stretch(plate, .79, 270);
                Curve.Stretch(icon, .80, 320);
                Curve.Stretch(toggle, 1.08, 245);
            }
            host.Adjust(value ? 1 : -1);
        }

        internal void Appear(int index)
        {
            if (!Curve.Enabled())
                return;
            Curve.Move(wrapper, 18, 5, index * 19, 335);
        }
    }

    internal sealed class StudioSkin
    {
        readonly Studio w;
        readonly List<object> rows = new List<object>();
        readonly Border[] ticks = new Border[10];
        readonly ScaleTransform tabScale = new ScaleTransform();
        readonly StackPanel stamp;
        readonly Path flourish;
        readonly FrameworkElement title;
        readonly Border activeTab;
        int chosen,
            old = -1;
        bool keysReady;
        Button replay;
        internal int direction = 1;

        static void At(Grid g, FrameworkElement item, int col, int row)
        {
            Grid.SetColumn(item, col);
            Grid.SetRow(item, row);
            g.Children.Add(item);
        }

        static Path Mark(string d, string brush)
        {
            var p = new Path
            {
                Data = Geometry.Parse(d),
                IsHitTestVisible = false,
                Stretch = Stretch.None,
            };
            if (brush != null)
                p.SetResourceReference(Shape.FillProperty, brush);
            else
                p.Fill = Brushes.White;
            return p;
        }

        // A double-M cut into a single sloping stroke, used on the cover and signature.
        const string MM =
            "M0,19 L7,1 H12 L13,10 L21,1 H26 L19,19 H14 L18,9 L11,17 H9 L8,9 L4,19 Z M21,19 L28,1 H33 L34,10 L42,1 H47 L40,19 H35 L39,9 L32,17 H30 L29,9 L25,19 Z";

        static Viewbox Badge(string color, double width)
        {
            var mark = Mark(MM, color);
            return new Viewbox
            {
                Child = mark,
                Width = width,
                IsHitTestVisible = false,
                Stretch = Stretch.Uniform,
            };
        }

        internal static void Attach(Studio window)
        {
            new StudioSkin(window);
        }

        StudioSkin(Studio window)
        {
            w = window;
            w.board.Tag = this;
            TextOptions.SetTextFormattingMode(w.mainPane, TextFormattingMode.Display);
            w.mainPane.RowDefinitions[0].Height = new GridLength(62);
            w.mainPane.RowDefinitions.Add(new RowDefinition { Height = new GridLength(33) });
            var credit = new Grid { Margin = new Thickness(28, 0, 28, 5), IsHitTestVisible = false };
            credit.ColumnDefinitions.Add(new ColumnDefinition());
            credit.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            stamp = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var signed = Studio.T("作者", 12, "Dim");
            signed.VerticalAlignment = VerticalAlignment.Center;
            signed.Margin = new Thickness(0, 0, 8, 0);
            var by = Studio.T("米米世界大玉", 13, "Txt", true);
            by.VerticalAlignment = VerticalAlignment.Center;
            var logo = Badge("Accent", 27);
            logo.Margin = new Thickness(0, 0, 9, 0);
            stamp.Children.Add(logo);
            stamp.Children.Add(signed);
            stamp.Children.Add(by);
            AutomationProperties.SetName(stamp, "作者 米米世界大玉");
            At(credit, stamp, 1, 0);
            var hair = Studio.Box(null, "Line", 0);
            hair.Height = 1;
            hair.Margin = new Thickness(0, 0, 15, 0);
            hair.VerticalAlignment = VerticalAlignment.Center;
            At(credit, hair, 0, 0);
            At(w.mainPane, credit, 0, 2);

            var brand = (StackPanel)w.mark.Children[0];
            brand.Children.RemoveAt(0);
            brand.Children.Insert(0, Badge(null, 43));
            ((TextBlock)brand.Children[1]).FontSize = 19;
            ((TextBlock)brand.Children[1]).FontWeight = FontWeights.Bold;
            ((TextBlock)brand.Children[1]).FontStyle = FontStyles.Italic;
            brand.Margin = new Thickness(27, 24, 0, 0);
            var lockup = (StackPanel)w.mark.Children[1];
            title = (FrameworkElement)lockup.Children[0];
            lockup.Margin = new Thickness(30, 0, 22, 30);
            var cut = new Grid
            {
                Height = 32,
                HorizontalAlignment = HorizontalAlignment.Left,
                Width = 258,
            };
            var wedge = Mark(
                "M0,23 L7,10 L12,10 L5,23 Z M9,23 L16,10 L21,10 L14,23 Z M18,23 L25,10 L30,10 L23,23 Z",
                "Accent"
            );
            cut.Children.Add(wedge);
            flourish = new Path
            {
                Data = Geometry.Parse("M36,17 C80,17 107,15 137,11 C199,3 209,26 252,8"),
                Stroke = Brushes.White,
                StrokeThickness = 1.25,
                Opacity = .83,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeDashArray = new DoubleCollection { 410, 410 },
                IsHitTestVisible = false,
            };
            cut.Children.Add(flourish);
            lockup.Children.Insert(
                0,
                new Viewbox
                {
                    Child = cut,
                    StretchDirection = StretchDirection.DownOnly,
                    HorizontalAlignment = HorizontalAlignment.Left,
                }
            );
            var coverButtons = (Grid)lockup.Children[2];
            foreach (Button b in coverButtons.Children)
                Curve.HoverButton(b);

            var head = (Grid)w.mainPane.Children[0];
            var ribbon = (StackPanel)w.tabs[0].Parent;
            ribbon.Margin = new Thickness(17, 0, 0, 0);
            foreach (Button b in w.tabs)
            {
                b.Margin = new Thickness(0, 0, 6, 0);
                b.Padding = new Thickness(12, 0, 12, 0);
                b.Height = 38;
                Curve.HoverButton(b);
            }
            var band = new TransformGroup();
            band.Children.Add(tabScale);
            band.Children.Add(w.slide);
            w.marker.RenderTransform = band;
            w.marker.CornerRadius = new CornerRadius(1.5);
            activeTab = Studio.Box(null, "Glow", 0);
            activeTab.VerticalAlignment = VerticalAlignment.Bottom;
            activeTab.IsHitTestVisible = false;
            activeTab.HorizontalAlignment = HorizontalAlignment.Left;
            activeTab.Height = 42;
            activeTab.Opacity = .65;
            activeTab.OpacityMask = new LinearGradientBrush(
                Colors.Transparent,
                Colors.Black,
                new Point(.5, .0),
                new Point(.5, 1)
            );
            activeTab.RenderTransformOrigin = new Point(.5, 1);
            var slant = new TransformGroup();
            slant.Children.Add(new SkewTransform(-13, 0));
            slant.Children.Add(w.slide);
            activeTab.RenderTransform = slant;
            head.Children.Insert(0, activeTab);
            w.marker.SizeChanged += MarkerSize;

            Mods();
            Appearance();
            w.Loaded += Loaded;
        }

        void MarkerSize(object sender, SizeChangedEventArgs e)
        {
            activeTab.Width = w.marker.ActualWidth;
        }

        void Loaded(object sender, RoutedEventArgs args)
        {
            w.Loaded -= Loaded;
            if (!Curve.Enabled())
                return;
            Curve.Trace(flourish);
            Curve.Move(title, -28, 8, 95, 510);
            Curve.Move(stamp, 18, 4, 130, 435);
            Cascade();
        }

        internal static void Folder(Border pathBox, TextBlock path)
        {
            pathBox.CornerRadius = new CornerRadius(9);
            pathBox.BorderThickness = new Thickness(1);
            pathBox.SetResourceReference(Border.BorderBrushProperty, "Line");
            path.FontSize = 13;
            path.TextTrimming = TextTrimming.CharacterEllipsis;
            var line = pathBox.Child as Grid;
            if (line != null && line.Children.Count > 0)
            {
                var glyph = line.Children[0] as Viewbox;
                if (glyph != null)
                {
                    var frame = glyph.Child as Grid;
                    if (frame != null && frame.Children.Count > 0)
                        ((FrameworkElement)frame.Children[0]).SetResourceReference(Shape.StrokeProperty, "Accent");
                }
            }
        }

        void Mods()
        {
            var page = w.body;
            page.RowDefinitions[0].Height = new GridLength(58);
            page.RowDefinitions[1].Height = new GridLength(49);
            page.RowDefinitions[3].Height = new GridLength(83);
            var folder = (Border)((Grid)w.location.Parent).Parent;
            Folder(folder, w.location);
            folder.Margin = new Thickness(27, 11, 27, 3);
            var summary = (Grid)w.count.Parent;
            w.count.HorizontalAlignment = HorizontalAlignment.Left;
            var gauge = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(104, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left,
                IsHitTestVisible = false,
                RenderTransform = new SkewTransform(-17, 0),
            };
            for (int i = 0; i < ticks.Length; i++)
            {
                var bit = Studio.Box(null, "Line", 1);
                bit.Margin = new Thickness(0, 0, 2, 0);
                bit.Width = 5;
                bit.Height = 12;
                ticks[i] = bit;
                gauge.Children.Add(bit);
            }
            summary.Children.Add(gauge);
            var group = (StackPanel)w.bulk[0].Parent;
            var entry = (Button)group.Children[0];
            entry.SetResourceReference(Control.BorderBrushProperty, "Glow");
            entry.SetResourceReference(Control.BackgroundProperty, "Glow");
            Studio.Fore(entry, "Accent");
            foreach (Button b in group.Children)
                Curve.HoverButton(b);
            var list = (StackPanel)w.list.Content;
            list.Margin = new Thickness(18, 0, 18, 0);
            foreach (Border part in list.Children)
            {
                if (part.Child == null)
                {
                    part.Opacity = .58;
                    part.Margin = new Thickness(56, 0, 8, 0);
                    continue;
                }
                rows.Add(new ModLine(this, part));
            }
            var end = (Grid)w.status.Parent;
            end.RowDefinitions[1].Height = new GridLength(30);
            ((FrameworkElement)w.apply.Parent).Margin = new Thickness(20, 0, 28, 7);
            w.apply.MinWidth = 169;
            Curve.HoverButton(w.apply);
            Curve.HoverButton(w.undo);
            Curve.HoverButton(w.remove);
        }

        internal void Adjust(int change)
        {
            chosen += change;
            int i = change > 0 ? chosen - 1 : chosen;
            if (i < 0 || i >= ticks.Length)
                return;
            ticks[i].SetResourceReference(Border.BackgroundProperty, change > 0 ? "Accent" : "Line");
            if (ticks[i].IsVisible)
                Curve.Stretch(ticks[i], 1.42, 255);
        }

        void Cascade()
        {
            int i = 0;
            foreach (ModLine row in rows)
                row.Appear(i++);
        }

        static int Order(int n)
        {
            return n == 3 ? 2
                : n == 2 ? 3
                : n;
        }

        internal static void Change(Studio window)
        {
            var self = window.board.Tag as StudioSkin;
            if (self == null)
                return;
            int n = window.active;
            if (n == 1 && !self.keysReady)
            {
                self.Keyboard();
                self.keysReady = true;
            }
            if (self.old != n)
            {
                self.direction = Order(n) > Order(self.old) ? 1 : -1;
                if (window.IsLoaded)
                {
                    Curve.ShowBars(self.tabScale);
                    Curve.Stretch((FrameworkElement)window.tabs[n].Content, .91, 285);
                    if (n == 0)
                        self.Cascade();
                    if (n == 2)
                        self.PaletteWave();
                    if ((self.old == 3) != (n == 3))
                    {
                        Curve.Move(self.title, -20, 7, 0, 370);
                        Curve.Trace(self.flourish);
                    }
                }
                self.old = n;
            }
        }

        static void Heading(TextBlock text)
        {
            var grid = text.Parent as Grid;
            if (grid == null)
                return;
            text.Margin = new Thickness(14, 0, 0, 0);
            text.VerticalAlignment = VerticalAlignment.Center;
            var slash = Studio.Box(null, "Accent", 1);
            slash.Height = 17;
            slash.Width = 4;
            slash.HorizontalAlignment = HorizontalAlignment.Left;
            slash.Margin = new Thickness(2, 0, 0, 0);
            slash.IsHitTestVisible = false;
            slash.RenderTransformOrigin = new Point(.5, .5);
            slash.RenderTransform = new SkewTransform(-16, 0);
            grid.Children.Add(slash);
        }

        void Keyboard()
        {
            var edit = w.keyEdit as StackPanel;
            if (edit == null)
                return;
            Heading(w.keyName);
            Curve.HoverButton(w.saveKeys);
            w.keyRoot.RowDefinitions[1].Height = new GridLength(65);
            foreach (UIElement item in edit.Children)
            {
                var btn = item as Button;
                if (btn != null)
                {
                    Curve.HoverButton(btn);
                    Studio.Fore(btn, "Accent");
                    btn.SetResourceReference(Control.BackgroundProperty, "Glow");
                    btn.SetResourceReference(Control.BorderBrushProperty, "Line");
                }
            }
            var actions = (StackPanel)w.actionsBox.Content;
            actions.AddHandler(Button.ClickEvent, new RoutedEventHandler(KeyChanged), true);
        }

        void KeyChanged(object sender, RoutedEventArgs e)
        {
            if (Curve.Enabled())
            {
                Curve.Move(w.keyEdit, 15, 5, 0, 270);
                Curve.Fade(w.keyEdit, .58, 1, 170);
            }
        }

        void PaletteWave()
        {
            if (!Curve.Enabled())
                return;
            for (int i = 0; i < w.looks.Length; i++)
                Curve.Move(w.looks[i], 9, 8, i * 28, 330);
        }

        void Replay()
        {
            if (!Curve.Enabled())
                return;
            Curve.Move(title, -30, 12, 10, 510);
            Curve.Trace(flourish);
            Curve.Move(stamp, 20, 7, 110, 405);
            Curve.ShowBars(tabScale);
            PaletteWave();
            Curve.Stretch((FrameworkElement)replay.Content, .86, 290);
        }

        void SyncPreview(object sender, RoutedEventArgs args)
        {
            replay.IsEnabled = Curve.Enabled();
        }

        void PreviewRow(Grid g)
        {
            var text = g.Children[0] as StackPanel;
            if (text == null || text.Children.Count != 2 || g.Children.Count != 2)
                return;
            var headline = text.Children[0] as TextBlock;
            if (headline == null || headline.Text != "界面动画")
                return;
            var knob = (Button)g.Children[1];
            ((TextBlock)text.Children[1]).Text = "切换页面、悬停和操作开关时播放曲线动画";
            replay = Studio.Btn("预览动效", Replay, "Bare", null, "重播标题、色板和署名的动效");
            var inside = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var icon = Mark("M0,13 C11,13 4,1 16,1", null);
            icon.Fill = null;
            icon.SetResourceReference(Shape.StrokeProperty, "Accent");
            icon.StrokeThickness = 2;
            icon.Margin = new Thickness(0, 2, 8, 0);
            icon.StrokeStartLineCap = icon.StrokeEndLineCap = PenLineCap.Round;
            inside.Children.Add(icon);
            inside.Children.Add(Studio.T("预览动效", 13, "Accent", true));
            replay.Content = inside;
            replay.Margin = new Thickness(4, 0, 12, 0);
            replay.SetResourceReference(Button.BackgroundProperty, "Glow");
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(knob, 2);
            At(g, replay, 1, 0);
            Curve.HoverButton(replay);
            replay.IsEnabled = Curve.Enabled();
            knob.AddHandler(Button.ClickEvent, new RoutedEventHandler(SyncPreview), true);
            w.pages[2].AddHandler(Button.ClickEvent, new RoutedEventHandler(SyncPreview), true);
        }

        void Appearance()
        {
            var page = (StackPanel)((ScrollViewer)w.pages[2]).Content;
            foreach (var item in page.Children)
            {
                var grid = item as Grid;
                if (grid != null && grid.Children.Count > 0)
                {
                    PreviewRow(grid);
                    var label = grid.Children[0] as TextBlock;
                    if (label != null && label.FontSize >= 16)
                        Heading(label);
                }
            }
            foreach (Border swatch in w.looks)
            {
                var button = swatch.Parent as Button;
                if (button != null)
                    Curve.HoverButton(button);
                swatch.CornerRadius = new CornerRadius(8);
                var group = (StackPanel)((Grid)swatch.Child).Children[0];
                var colors = new List<Brush>();
                foreach (Ellipse e in group.Children)
                    colors.Add(e.Fill);
                group.Children.Clear();
                group.Margin = new Thickness(15, 0, 9, 0);
                foreach (Brush b in colors)
                {
                    var sample = new Border
                    {
                        Background = b,
                        Width = 11,
                        Height = 23,
                        CornerRadius = new CornerRadius(1),
                        Margin = new Thickness(0, 0, 2, 0),
                    };
                    sample.RenderTransformOrigin = new Point(.5, .5);
                    sample.RenderTransform = new SkewTransform(-16, 0);
                    sample.BorderThickness = new Thickness(.6);
                    sample.BorderBrush = new SolidColorBrush(Color.FromArgb(85, 150, 150, 155));
                    group.Children.Add(sample);
                }
            }
        }
    }
}

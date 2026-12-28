using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

public static partial class DawnUI
{
    internal static Canvas DeviceGlyph(bool pad)
    {
        return Shell.Device(pad);
    }

    sealed partial class Shell
    {
        void Cover()
        {
            main.Background = Brushes.Transparent;
            mark.Visibility = Visibility.Collapsed;
            Grid.SetColumn(cover, 1);
            Grid.SetRow(cover, 0);
            Grid.SetRowSpan(cover, 2);
            Panel.SetZIndex(cover, -2);
            veil = new Border { IsHitTestVisible = false };
            Bg(veil, "Bg");
            Add(root, veil, 1, 0);
            Grid.SetRowSpan(veil, 2);
            Panel.SetZIndex(veil, -1);
            cover.IsVisibleChanged += delegate
            {
                w.GetType().GetMethod("PlayState", All).Invoke(w, null);
            };
        }

        void Resize()
        {
            if (root.ActualWidth < 1)
                return;
            SizeDock();
            directory.Width = Math.Min(490, Math.Max(300, root.ActualWidth - 535));
            if (l4dir != null)
                l4dir.Width = directory.Width;
            Preview();
            Fit();
        }

        void PreviewOpacity()
        {
            if (veil == null)
                return;
            int n = Get<int>("active");
            var mask = new LinearGradientBrush { StartPoint = new Point(.5, 0), EndPoint = new Point(.5, 1) };
            foreach (double v in new[] { 0, .075, .15, .31, .355, .42, .57, .76, .81, .87, 1 })
            {
                // Reserve the stronger veil for text printed directly over the wallpaper.
                bool cards = n == 0 || n == 3;
                double a =
                    v <= .075 ? .80
                    : v >= .87 ? .84
                    : !cards ? .72
                    : v == .15 ? .48
                    : (v == .31 || v == .355) ? .73
                    : v == .81 ? .53
                    : .39;
                var c = Color.FromArgb((byte)(255 * a), 255, 255, 255);
                mask.GradientStops.Add(new GradientStop(c, v));
            }
            mask.Freeze();
            veil.OpacityMask = mask;
            veil.Opacity = .96;
        }

        public void Preview()
        {
            bool large = Get<bool>("preview");
            int n = Get<int>("active");
            bool dense = root.ActualHeight > 0 && root.ActualHeight < 685;
            head.Visibility = railBack.Visibility = large ? Visibility.Collapsed : Visibility.Visible;
            directory.Visibility = n == 0 ? Visibility.Visible : Visibility.Collapsed;
            root.RowDefinitions[0].Height = new GridLength(dense ? 59 : 72);
            Grid.SetColumn(cover, large ? 0 : 1);
            Grid.SetRow(cover, 0);
            Grid.SetColumnSpan(cover, large ? 2 : 1);
            Grid.SetRowSpan(cover, 2);
            mark.Visibility = Visibility.Collapsed;
            cover.Visibility = large || wallHome ? Visibility.Visible : Visibility.Collapsed;
            veil.Visibility = large || !wallHome ? Visibility.Collapsed : Visibility.Visible;
            if (!large && lastMask != n)
            {
                PreviewOpacity();
                lastMask = n;
            }
            cover.HorizontalAlignment = HorizontalAlignment.Stretch;
            cover.VerticalAlignment = VerticalAlignment.Stretch;
            cover.Margin = new Thickness(0);
            cover.Width = cover.Height = double.NaN;
            cover.Clip = null;
            if (cover.IsVisible && large)
                cover.BeginAnimation(UIElement.OpacityProperty, null);
            Paper();
        }

        static Brush Grad(string top, string bottom)
        {
            var b = new LinearGradientBrush(
                ((SolidColorBrush)Ink(top)).Color,
                ((SolidColorBrush)Ink(bottom)).Color,
                new Point(.38, 0),
                new Point(.64, 1)
            );
            b.Freeze();
            return b;
        }

        static void Position(Canvas c, FrameworkElement e, double x, double y)
        {
            Canvas.SetLeft(e, x);
            Canvas.SetTop(e, y);
            c.Children.Add(e);
        }

        static void Dot(Canvas c, double x, double y, double size, Brush b)
        {
            Position(
                c,
                new Ellipse
                {
                    Width = size,
                    Height = size,
                    Fill = b,
                },
                x,
                y
            );
        }

        static void Form(Canvas c, string d, double x, double y, Brush b)
        {
            Position(c, new Path { Data = Geometry.Parse(d), Fill = b }, x, y);
        }

        static Border Cap(Canvas c, double x, double y, int z, Brush b)
        {
            var f = new Border
            {
                Width = z,
                Height = z - 2,
                Background = b,
                CornerRadius = new CornerRadius(7),
            };
            Position(c, f, x, y);
            return f;
        }

        static void Keycap(Canvas c, double x, double y, bool red)
        {
            Cap(c, x, y + 6, 38, Ink("3E000000"));
            Cap(c, x, y + 4, 38, Grad(red ? "C74932" : "B1B1B3", red ? "8D2114" : "76767C"));
            Cap(c, x, y + 2, 38, Grad(red ? "FA6541" : "E2E1DF", red ? "D33821" : "A8A7A5"));
            var f = Cap(c, x + 1.5, y, 35, Grad(red ? "FF8B65" : "FFFFFF", red ? "F54628" : "E1DFDE"));
            f.BorderBrush = Ink("74FFFFFF");
            f.BorderThickness = new Thickness(1);
            var k = Text(red ? "E" : "⇧", red ? 19 : 22, "Txt", true);
            k.Foreground = red ? Brushes.White : Ink("454549");
            k.HorizontalAlignment = HorizontalAlignment.Center;
            k.Margin = new Thickness(0, -2, 0, 0);
            f.Child = k;
        }

        internal static Canvas Device(bool pad)
        {
            var c = new Canvas { Width = 110, Height = 68 };
            if (!pad)
            {
                Keycap(c, 16, 17, false);
                Keycap(c, 55, 6, true);
                return c;
            }
            string shape =
                "M14,46 Q17,28 24,17 C30,9 38,10 45,13 Q55,15 65,13 C73,10 80,9 86,17 Q93,27 96,46 C99,66 88,66 78,56 L69,47 Q55,45 41,47 L32,56 C21,67 11,64 14,46Z";
            Form(c, shape, 0, 4, Ink("50000000"));
            Form(c, shape, 0, 2, Grad("B9B9C1", "66676D"));
            Form(c, shape, 0, -1, Grad("FFFFFF", "AEADB2"));
            Form(c, shape, 0, -3, Grad("FFFFFF", "CDCCD1"));
            Form(c, "M32,17 H37 V23 H43 V28 H37 V34 H32 V28 H26 V23 H32Z", 0, 0, Grad("414148", "131316"));
            Dot(c, 71, 15, 6, Ink("29282C"));
            Dot(c, 71, 29, 6, Ink("29282C"));
            Dot(c, 64, 22, 6, Ink("29282C"));
            Dot(c, 78, 22, 6, Ink("FE562E"));
            foreach (int x in new[] { 39, 56 })
            {
                Dot(c, x, 31, 14, Ink("77787D"));
                Dot(c, x + 1, 31, 12, Grad("58585E", "141316"));
                Dot(c, x + 2, 31.5, 10, Grad("29282D", "424148"));
            }
            Form(c, "M51,17H59L57,20H53Z", 0, 0, Ink("F45437"));
            return c;
        }

        void Shortcuts()
        {
            var source = bar
                .Children.OfType<Button>()
                .Where(b => !Get<System.Collections.IList>("bulk").Contains(b))
                .Take(2)
                .ToArray();
            if (source.Length != 2)
                return;
            tools = MakeTools(hero, source, false);
        }

        Grid MakeTools(Grid parent, Button[] source, bool second)
        {
            var tools = new Grid { Margin = new Thickness(0) };
            tools.ColumnDefinitions.Add(new ColumnDefinition());
            tools.ColumnDefinitions.Add(new ColumnDefinition());
            Add(parent, tools, 1, 0);
            for (int i = 0; i < source.Length; i++)
            {
                var entry = source[i];
                entry.Visibility = Visibility.Collapsed;
                var proxy = new Button
                {
                    Margin = i == 0 ? new Thickness(0, 0, 6, 0) : new Thickness(6, 0, 0, 0),
                    VerticalContentAlignment = VerticalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(0),
                };
                var name = second && i == 0 ? "已安装" : AutomationProperties.GetName(entry);
                AutomationProperties.SetName(proxy, name);
                proxy.SetBinding(Control.ToolTipProperty, new Binding("ToolTip") { Source = entry });
                proxy.SetBinding(Control.IsEnabledProperty, new Binding("IsEnabled") { Source = entry });
                Button(proxy, "card");
                proxy.BorderThickness = new Thickness(0);
                proxy.SetResourceReference(Control.BorderBrushProperty, "Line");
                proxy.Click += delegate
                {
                    if (entry.IsEnabled)
                        entry.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent, entry));
                };
                Add(tools, proxy, i, 0);
                var inner = new Grid();
                proxy.Content = inner;
                inner.RowDefinitions.Add(Row(0));
                inner.RowDefinitions.Add(Row(42));
                var arrow = Glyph("M3,15 L15,3 M4,3 H15 V14", "Dim", 11, 11, false);
                arrow.HorizontalAlignment = HorizontalAlignment.Right;
                arrow.Margin = new Thickness(0, 0, 18, 12);
                Add(inner, arrow, 0, 1);
                var label = Text(name, 15, "Txt", true);
                label.Margin = new Thickness(18, 0, 0, 12);
                Add(inner, label, 0, 1);
                if (second && i == 0)
                {
                    var number = Text("0", 39, "Txt", true);
                    number.HorizontalAlignment = HorizontalAlignment.Center;
                    number.FontFamily = new FontFamily("Segoe UI");
                    number.FontWeight = FontWeights.Bold;
                    number.SetBinding(
                        TextBlock.TextProperty,
                        new Binding("Text")
                        {
                            Source = F<TextBlock>(library.Tag, "countText"),
                            Converter = new NumberOnly(),
                        }
                    );
                    Add(inner, number, 0, 0);
                    Rise(proxy, 130);
                    continue;
                }
                var art = new Viewbox
                {
                    Child = Device(i == 0),
                    Margin = new Thickness(10, 6, 10, 3),
                    Stretch = Stretch.Uniform,
                    RenderTransformOrigin = new Point(.5, .5),
                    MaxHeight = 103,
                };
                var rot = new RotateTransform(i == 0 ? -11 : 10);
                var scale = new ScaleTransform();
                var tx = new TransformGroup();
                tx.Children.Add(rot);
                tx.Children.Add(scale);
                art.RenderTransform = tx;
                Add(inner, art, 0, 0);
                double tilt = rot.Angle;
                proxy.MouseEnter += delegate
                {
                    To(rot, RotateTransform.AngleProperty, tilt * -.38, 450, -tilt * .21);
                    To(scale, ScaleTransform.ScaleXProperty, 1.105, 365, .04);
                    To(scale, ScaleTransform.ScaleYProperty, 1.105, 365, .04);
                };
                proxy.MouseLeave += delegate
                {
                    To(rot, RotateTransform.AngleProperty, tilt, 375, tilt * .09);
                    To(scale, ScaleTransform.ScaleXProperty, 1, 290, 0);
                    To(scale, ScaleTransform.ScaleYProperty, 1, 290, 0);
                };
                Rise(proxy, 130 + i * 42);
            }
            return tools;
        }
    }
}

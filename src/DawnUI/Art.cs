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
                var open = Text("打开", 12, "Muted", false);
                open.HorizontalAlignment = HorizontalAlignment.Right;
                open.Margin = new Thickness(0, 0, 18, 12);
                open.Opacity = 0;
                Add(inner, open, 0, 1);
                proxy.MouseEnter += delegate { Fade(open, 1, 190); };
                proxy.MouseLeave += delegate { Fade(open, 0, 145); };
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
                    Child = Device(i == 0, proxy),
                    Margin = new Thickness(14, 10, 14, 2),
                    Stretch = Stretch.Uniform,
                    MaxHeight = 98,
                };
                Add(inner, art, 0, 0);
                Rise(proxy, 130 + i * 42);
            }
            return tools;
        }
    }
}

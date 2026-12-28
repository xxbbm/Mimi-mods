// WPF layout and pointer behaviors informed by DawnUI Prism Dock and Elastic Tabs.
// Required Notice: Copyright 2026 清晨方白晓 (Fang Baixiao in the morning)
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

public static partial class DawnUI
{
    static double Limit(double v, double low, double high)
    {
        return Math.Max(low, Math.Min(high, v));
    }

    static void Fade(UIElement target, double end, int ms)
    {
        double from = target.Opacity;
        target.BeginAnimation(UIElement.OpacityProperty, null);
        target.Opacity = end;
        if (Motion() && Math.Abs(from - end) > .01)
            target.BeginAnimation(UIElement.OpacityProperty, Glide(from, end, ms, 0, 0));
    }

    sealed partial class Shell
    {
        Border lens;
        Button under;
        readonly TranslateTransform track = new TranslateTransform();
        readonly DispatcherTimer settle = new DispatcherTimer(DispatcherPriority.Input);
        double pitch = 70;

        void Dock()
        {
            lens = new Border
            {
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false,
                Opacity = 0,
                BorderThickness = new Thickness(1),
                RenderTransform = track,
            };
            Bg(lens, "Raised");
            lens.SetResourceReference(Border.BorderBrushProperty, "Line");
            var shimmer = new Border
            {
                Background = Grad("24FFFFFF", "00FFFFFF"),
                CornerRadius = new CornerRadius(18),
            };
            lens.Child = shimmer;
            nav.Children.Insert(0, lens);
            settle.Interval = Ms(85);
            settle.Tick += delegate
            {
                settle.Stop();
                PointTo(null);
            };
            foreach (Button button in tabs)
            {
                var contents = (StackPanel)button.Content;
                var icon = (Path)contents.Children[0];
                icon.RenderTransformOrigin = new Point(.5, .65);
                icon.RenderTransform = new ScaleTransform();
                var label = (TextBlock)contents.Children[1];
                label.RenderTransform = new TranslateTransform();
                button.MouseEnter += delegate
                {
                    settle.Stop();
                    PointTo(button);
                };
                button.MouseLeave += delegate
                {
                    if (under == button)
                        settle.Start();
                };
                ToolTipService.SetInitialShowDelay(button, 1050);
            }
            w.Deactivated += delegate
            {
                settle.Stop();
                PointTo(null);
            };
            w.Closed += delegate
            {
                settle.Stop();
            };
            nav.IsVisibleChanged += delegate
            {
                if (!nav.IsVisible)
                {
                    settle.Stop();
                    PointTo(null);
                }
            };
            SizeDock();
        }

        double DockY(Button b)
        {
            return tabsPanel.Children.IndexOf(b) * pitch;
        }

        void PointTo(Button button)
        {
            if (button == under)
                return;
            under = button;
            bool on = button != null;
            double pos = on ? DockY(button) : -500;
            if (on)
            {
                if (lens.Opacity < .05 || !Motion())
                {
                    track.BeginAnimation(TranslateTransform.YProperty, null);
                    track.Y = pos;
                }
                else
                    To(track, TranslateTransform.YProperty, pos, 245, Math.Sign(pos - track.Y) * 1.8);
            }
            Fade(lens, on ? 1 : 0, on ? 155 : 190);
            foreach (Button b in tabs)
            {
                double distance = Math.Abs(DockY(b) - pos);
                double factor =
                    !on ? 0
                    : b == button ? 1
                    : distance < pitch * 1.1 ? .23
                    : 0;
                var content = (StackPanel)b.Content;
                var scale = (ScaleTransform)((Path)content.Children[0]).RenderTransform;
                var drift = (TranslateTransform)((TextBlock)content.Children[1]).RenderTransform;
                double amp = Motion() ? 1 + .175 * factor : 1;
                To(scale, ScaleTransform.ScaleXProperty, amp, 280, .028 * factor);
                To(scale, ScaleTransform.ScaleYProperty, amp, 280, .028 * factor);
                To(drift, TranslateTransform.YProperty, Motion() ? 1.7 * factor : 0, 265, .25 * factor);
            }
        }

        void SizeDock()
        {
            if (lens == null || root.ActualWidth <= 0 || root.ActualHeight <= 0)
                return;
            double ww = root.ActualWidth,
                hh = root.ActualHeight;
            double t = Limit((ww - 920) / 500, 0, 1) * .32 + Limit((hh - 565) / 400, 0, 1) * .68;
            double side = 2 * Math.Round(30 + 9 * t);
            double padding = 2 * Math.Round(4.5 + 1.6 * t);
            double strip = side + 2 * padding;
            var column = root.ColumnDefinitions[0];
            if (column.MinWidth != strip || column.MaxWidth != strip)
            {
                column.MinWidth = 0;
                column.MaxWidth = strip;
                column.MinWidth = strip;
            }
            double top = Math.Round(72 + t * 23),
                bottom = Math.Round(63 + t * 19);
            rail.RowDefinitions[0].Height = new GridLength(top);
            rail.RowDefinitions[2].Height = new GridLength(bottom);
            double space = Math.Max(0, hh - top - bottom);
            double gap = Math.Floor(Limit((space * .63 / tabs.Length - side) * .5, 4, 21));
            pitch = side + gap * 2;
            double offset = Math.Round(Math.Max(0, space - pitch * tabs.Length) * .41);
            nav.Margin = new Thickness(0, offset, 0, 0);
            slug.Width = slug.Height = lens.Width = lens.Height = side;
            slug.Margin = lens.Margin = new Thickness(0, gap, 0, 0);
            slug.CornerRadius = lens.CornerRadius = new CornerRadius(Math.Round(side * .30));
            mode.Height = mode.Width = Math.Round(37 + t * 8);
            foreach (Button b in tabs)
            {
                b.Width = b.Height = side;
                b.Margin = new Thickness(0, gap, 0, gap);
                var contents = (StackPanel)b.Content;
                var icon = (Path)contents.Children[0];
                var label = (TextBlock)contents.Children[1];
                icon.Height = Math.Round(20 + 5 * t);
                icon.Width = icon.Height + 1;
                icon.StrokeThickness = 1.6 + .23 * t;
                label.FontSize = Math.Round(23 + 4 * t) / 2;
                label.Margin = new Thickness(0, Math.Round(5 + 2 * t), 0, 0);
            }
            if (under != null)
            {
                track.BeginAnimation(TranslateTransform.YProperty, null);
                track.Y = DockY(under);
            }
            Place(false);
        }
    }
}

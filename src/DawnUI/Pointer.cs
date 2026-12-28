// WPF variation on DawnUI Tilt Card and Filter Counts. Content motion is
// independent from the full, stationary hit targets.
// Required Notice: Copyright 2026 清晨方白晓 (Fang Baixiao in the morning)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

public static partial class DawnUI
{
    internal sealed class Tilt
    {
        readonly FrameworkElement hit;
        readonly Border gleam;
        readonly RadialGradientBrush mask;
        readonly TranslateTransform shift = new TranslateTransform();
        readonly SkewTransform angle = new SkewTransform();
        readonly ScaleTransform scale = new ScaleTransform();
        readonly TransformGroup group = new TransformGroup();
        bool over,
            running,
            held;
        Point target = new Point(.45, .42),
            current;
        TimeSpan last;

        internal Tilt(FrameworkElement item, Grid row, FrameworkElement words, Thickness inset)
        {
            hit = item;
            var field = new Grid
            {
                Margin = inset,
                IsHitTestVisible = false,
                Opacity = 1,
            };
            mask = new RadialGradientBrush
            {
                Center = target,
                GradientOrigin = target,
                RadiusX = .57,
                RadiusY = 1.34,
            };
            mask.GradientStops.Add(new GradientStop(Colors.White, 0));
            mask.GradientStops.Add(new GradientStop(Color.FromArgb(135, 255, 255, 255), .53));
            mask.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
            gleam = new Border
            {
                CornerRadius = new CornerRadius(17),
                IsHitTestVisible = false,
                Opacity = 0,
                OpacityMask = mask,
            };
            gleam.SetResourceReference(Border.BorderBrushProperty, "Accent");
            gleam.BorderThickness = new Thickness(1.45);
            var hue = new Border { Opacity = .145, CornerRadius = new CornerRadius(16) };
            Bg(hue, "Accent");
            gleam.Child = hue;
            field.Children.Add(gleam);
            Grid.SetColumnSpan(field, Math.Max(1, row.ColumnDefinitions.Count));
            Panel.SetZIndex(field, 12);
            row.Children.Add(field);
            if (words != null)
            {
                group.Children.Add(angle);
                group.Children.Add(scale);
                group.Children.Add(shift);
                words.RenderTransformOrigin = new Point(.43, .5);
                words.RenderTransform = group;
            }
            item.MouseEnter += Enter;
            item.MouseMove += Move;
            item.MouseLeave += delegate
            {
                Leave();
            };
            item.PreviewMouseLeftButtonDown += delegate
            {
                if (over && Motion())
                {
                    held = true;
                    Press(.962);
                }
            };
            item.PreviewMouseLeftButtonUp += delegate
            {
                if (held)
                {
                    held = false;
                    Press(1.025);
                }
            };
            item.IsVisibleChanged += delegate
            {
                if (!item.IsVisible)
                    Leave();
            };
            item.Unloaded += delegate
            {
                Leave();
                Stop();
            };
        }

        void Press(double v)
        {
            To(scale, ScaleTransform.ScaleXProperty, v, held ? 95 : 280, held ? 0 : .012);
            To(scale, ScaleTransform.ScaleYProperty, v, held ? 95 : 280, held ? 0 : .012);
        }

        Point Read(MouseEventArgs e)
        {
            var point = e.GetPosition(hit);
            if (point.X < 0 || point.Y < 0 || point.X > hit.ActualWidth || point.Y > hit.ActualHeight)
                return new Point(.39, .35);
            return new Point(
                Limit(point.X / Math.Max(1, hit.ActualWidth), .02, .98),
                Limit(point.Y / Math.Max(1, hit.ActualHeight), .06, .94)
            );
        }

        void Enter(object sender, MouseEventArgs e)
        {
            if (!hit.IsEnabled)
                return;
            over = true;
            held = false;
            current = target = Motion() ? Read(e) : new Point(.5, .5);
            Apply();
            Fade(gleam, .91, 200);
            if (Motion())
                Press(1.025);
        }

        void Move(object sender, MouseEventArgs e)
        {
            if (!over || !Motion())
                return;
            target = Read(e);
            if (running || (target - current).LengthSquared < .000004)
                return;
            running = true;
            last = TimeSpan.Zero;
            CompositionTarget.Rendering += Draw;
        }

        void Draw(object sender, EventArgs e)
        {
            if (!over || !hit.IsVisible || !Motion())
            {
                Leave();
                return;
            }
            var now = ((RenderingEventArgs)e).RenderingTime;
            if (now == last)
                return;
            double dt = last == TimeSpan.Zero ? 13 : Limit((now - last).TotalMilliseconds, 1, 65);
            last = now;
            current += (target - current) * (1 - Math.Exp(-dt / 48));
            if ((target - current).LengthSquared < .00001)
            {
                current = target;
                Stop();
            }
            Apply();
        }

        void Apply()
        {
            mask.Center = mask.GradientOrigin = current;
            if (!Motion())
                return;
            shift.X = (current.X - .5) * 4.4;
            shift.Y = -1.55 + (current.Y - .5) * 2.5;
            angle.AngleY = (current.X - .5) * 1.2;
        }

        void Stop()
        {
            if (running)
            {
                CompositionTarget.Rendering -= Draw;
                running = false;
            }
        }

        void Leave()
        {
            Stop();
            if (!over)
                return;
            over = held = false;
            Fade(gleam, 0, 195);
            To(shift, TranslateTransform.XProperty, 0, 235, 0);
            To(shift, TranslateTransform.YProperty, 0, 245, .25);
            To(angle, SkewTransform.AngleYProperty, 0, 215, 0);
            Press(1);
        }
    }

    sealed partial class Shell
    {
        readonly List<Border> forecasts = new List<Border>();
        Button pendingBulk;
        TextBlock after;

        // Keep the original hit area steady as the colour and text rise.
        // Both pointer and keyboard focus use the same interaction.
        static void HoverSurface(Border target, Grid content)
        {
            var edge = new Border
            {
                IsHitTestVisible = false,
                CornerRadius = target.CornerRadius,
                BorderThickness = new Thickness(1),
                Opacity = 0,
            };
            Grid.SetColumnSpan(edge, content.ColumnDefinitions.Count);
            edge.SetResourceReference(Border.BorderBrushProperty, "Accent");
            Panel.SetZIndex(edge, 11);
            content.Children.Add(edge);
            var face = new TranslateTransform();
            var words = (Grid)((Button)content.Children[1]).Content;
            var title = (TextBlock)words.Children[2];
            title.RenderTransform = face;
            bool inside = false;
            Action update = delegate
            {
                bool byKey = target.IsKeyboardFocusWithin && InputManager.Current.MostRecentInputDevice is KeyboardDevice;
                bool active = target.IsEnabled && target.IsVisible && (inside || byKey);
                Fade(edge, active ? .45 : 0, active ? 130 : 200);
                if (Motion())
                {
                    To(face, TranslateTransform.XProperty, active ? 3.5 : 0, 220, active ? .3 : 0);
                    To(face, TranslateTransform.YProperty, active ? -.9 : 0, 190, 0);
                }
                else
                {
                    face.BeginAnimation(TranslateTransform.XProperty, null);
                    face.BeginAnimation(TranslateTransform.YProperty, null);
                    face.X = face.Y = 0;
                }
            };
            target.MouseEnter += delegate { inside = true; update(); };
            target.MouseLeave += delegate { inside = false; update(); };
            target.IsVisibleChanged += delegate
            {
                if (!target.IsVisible)
                    inside = false;
                update();
            };
            target.IsEnabledChanged += delegate { update(); };
            target.IsKeyboardFocusWithinChanged += delegate { update(); };
        }

        void ForecastPanel(StackPanel heading)
        {
            after = Text("", 13, "Accent", true);
            after.Margin = new Thickness(10, 2, 0, 0);
            after.IsHitTestVisible = false;
            heading.Children.Add(after);
            foreach (object mod in mods)
            {
                var grid = (Grid)F<Border>(mod, "wrap").Child;
                var border = new Border
                {
                    CornerRadius = new CornerRadius(17),
                    IsHitTestVisible = false,
                    BorderThickness = new Thickness(1.4),
                    Opacity = 0,
                };
                Panel.SetZIndex(border, 13);
                Grid.SetColumnSpan(border, 3);
                grid.Children.Add(border);
                forecasts.Add(border);
            }
            foreach (Button b in Get<IList>("bulk"))
            {
                string action = b.Content as string;
                if (action != "全选" && action != "反选" && action != "清空")
                    continue;
                b.MouseEnter += delegate
                {
                    if (!b.IsEnabled || Get<bool>("busy"))
                        return;
                    Forecast(b, action);
                };
                b.MouseLeave += delegate
                {
                    if (pendingBulk == b)
                        ClearForecast();
                };
                b.Click += delegate
                {
                    ClearForecast();
                };
                b.IsEnabledChanged += delegate
                {
                    if (pendingBulk == b && !b.IsEnabled)
                        ClearForecast();
                };
            }
            body.IsVisibleChanged += delegate
            {
                if (!body.IsVisible)
                    ClearForecast();
            };
            w.Deactivated += delegate
            {
                ClearForecast();
            };
        }

        void ClearForecast()
        {
            if (pendingBulk == null)
                return;
            pendingBulk = null;
            after.Text = "";
            foreach (Border border in forecasts)
                if (border.Opacity > 0 || (double)border.GetAnimationBaseValue(UIElement.OpacityProperty) > 0)
                    Fade(border, 0, 160);
        }

        void Forecast(Button b, string action)
        {
            int total = 0;
            pendingBulk = b;
            for (int i = 0; i < mods.Count; i++)
            {
                bool on = F<bool>(Field(mods[i], "toggle"), "State");
                bool target = action == "全选" || (action == "反选" && !on);
                if (target)
                    total++;
                var edge = forecasts[i];
                edge.SetResourceReference(Border.BorderBrushProperty, target ? "Good" : "Bad");
                Fade(edge, on == target ? 0 : .72, 200);
            }
            after.Text = "将选 " + total + " 项";
            Rise(after, 0);
        }
    }
}

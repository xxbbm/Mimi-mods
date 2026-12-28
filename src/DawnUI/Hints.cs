// WPF implementation of the intent and follow behavior from DawnUI Intent Tooltip and Tool Peek.
// Required Notice: Copyright 2026 清晨方白晓 (Fang Baixiao in the morning)
using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

public static partial class DawnUI
{
    static ConditionalWeakTable<Window, FloatHint> hints = new ConditionalWeakTable<Window, FloatHint>();
    static readonly DependencyProperty Described = DependencyProperty.RegisterAttached(
        "Described",
        typeof(ItemHint),
        typeof(DawnUI)
    );

    sealed class ItemHint
    {
        public FrameworkElement Anchor;
        public string Intro,
            Detail;
        public TextBlock State;
    }

    public static void Hint(Window w, FrameworkElement anchor, string intro, string shortcut)
    {
        Hint(w, anchor, intro, shortcut, null);
    }

    static void Hint(Window w, FrameworkElement anchor, string intro, string shortcut, TextBlock state)
    {
        if (w == null || anchor == null || string.IsNullOrWhiteSpace(intro))
            return;
        var existing = anchor.GetValue(Described) as ItemHint;
        if (existing != null)
        {
            existing.Intro = intro;
            existing.Detail = shortcut;
            return;
        }
        var tip = hints.GetValue(w, x => new FloatHint(x));
        var i = new ItemHint
        {
            Anchor = anchor,
            Intro = intro.Trim(),
            Detail = shortcut,
            State = state,
        };
        anchor.SetValue(Described, i);
        ToolTipService.SetIsEnabled(anchor, false);
        AutomationProperties.SetHelpText(anchor, intro + " " + shortcut);
        anchor.MouseEnter += delegate(object o, MouseEventArgs e)
        {
            tip.Enter(i, e.GetPosition(tip.root));
        };
        anchor.MouseMove += delegate(object o, MouseEventArgs e)
        {
            tip.Move(i, e.GetPosition(tip.root));
        };
        anchor.MouseLeave += delegate
        {
            tip.Leave(i);
        };
        anchor.PreviewMouseDown += delegate
        {
            tip.Close();
        };
        anchor.GotKeyboardFocus += delegate
        {
            if (
                Keyboard.IsKeyDown(System.Windows.Input.Key.Tab)
                || Keyboard.IsKeyDown(System.Windows.Input.Key.Left)
                || Keyboard.IsKeyDown(System.Windows.Input.Key.Right)
            )
                tip.KeyboardShow(i);
        };
        anchor.LostKeyboardFocus += delegate
        {
            tip.Leave(i);
        };
        anchor.IsVisibleChanged += delegate
        {
            if (!anchor.IsVisible)
                tip.Leave(i);
        };
    }

    sealed class FloatHint
    {
        public Grid root;
        Canvas layer;
        Border bubble;
        Path arrow;
        TextBlock intro,
            detail,
            status;
        TranslateTransform move = new TranslateTransform(),
            pointer = new TranslateTransform();
        ItemHint current,
            shown;
        DispatcherTimer dwell,
            leave;
        Stopwatch clock = Stopwatch.StartNew();
        double lastAt,
            until;
        Point last;
        double speed;

        public FloatHint(Window w)
        {
            root = F<Grid>(w, "root");
            layer = new Canvas
            {
                IsHitTestVisible = false,
                Opacity = 0,
                ClipToBounds = true,
            };
            Grid.SetRowSpan(layer, 2);
            Grid.SetColumnSpan(layer, 2);
            Panel.SetZIndex(layer, 999);
            root.Children.Add(layer);
            var stack = new StackPanel();
            intro = Text("", 13.5, "Bg", false);
            intro.TextWrapping = TextWrapping.Wrap;
            intro.LineHeight = 21;
            intro.MaxWidth = 314;
            detail = Text("", 12.5, "Bg", true);
            detail.TextWrapping = TextWrapping.Wrap;
            detail.Margin = new Thickness(0, 8, 0, 0);
            detail.Opacity = .91;
            detail.MaxWidth = 314;
            status = Text("", 11.5, "Bg", false);
            status.Margin = new Thickness(0, 7, 0, 0);
            status.Opacity = .7;
            stack.Children.Add(intro);
            stack.Children.Add(detail);
            stack.Children.Add(status);
            bubble = new Border
            {
                Child = stack,
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(17, 13, 17, 13),
                RenderTransform = move,
            };
            Bg(bubble, "Txt");
            bubble.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                Opacity = .16,
                BlurRadius = 14,
                ShadowDepth = 3,
                Direction = 270,
            };
            arrow = Glyph("M0 0 H18 L9 9 Z", "Txt", 18, 9, true);
            arrow.RenderTransform = pointer;
            layer.Children.Add(bubble);
            layer.Children.Add(arrow);
            dwell = new DispatcherTimer(DispatcherPriority.Input) { Interval = Ms(90) };
            dwell.Tick += delegate
            {
                dwell.Stop();
                if (current != null && current.Anchor.IsVisible)
                    Show(current);
            };
            leave = new DispatcherTimer(DispatcherPriority.Input) { Interval = Ms(52) };
            leave.Tick += delegate
            {
                leave.Stop();
                if (current == null)
                    Hide(true);
            };
            w.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key == System.Windows.Input.Key.Escape && (current != null || shown != null))
                {
                    Close();
                    e.Handled = true;
                }
            };
            w.PreviewMouseWheel += delegate
            {
                Close();
            };
            w.Deactivated += delegate
            {
                Close();
            };
            w.Closed += delegate
            {
                Close();
            };
            w.SizeChanged += delegate
            {
                Close();
            };
            root.IsVisibleChanged += delegate
            {
                if (!root.IsVisible)
                    Close();
            };
        }

        public void Enter(ItemHint i, Point p)
        {
            leave.Stop();
            dwell.Stop();
            current = i;
            last = p;
            speed = 0;
            lastAt = clock.Elapsed.TotalMilliseconds;
            if (shown != null || lastAt < until)
                Show(i);
            else
                dwell.Start();
        }

        public void Move(ItemHint i, Point p)
        {
            if (i != current || shown == i)
                return;
            double now = clock.Elapsed.TotalMilliseconds;
            var dt = Math.Max(4.17, now - lastAt);
            // DawnUI Intent Tooltip: ignore a fast sweep, reveal after 90 ms of intent.
            speed = speed * .55 + (p - last).Length * 1000 / dt * .45;
            if (speed > 55)
            {
                dwell.Stop();
                dwell.Start();
            }
            lastAt = now;
            last = p;
        }

        public void KeyboardShow(ItemHint i)
        {
            leave.Stop();
            dwell.Stop();
            current = i;
            Show(i);
        }

        public void Leave(ItemHint i)
        {
            if (i != current)
                return;
            dwell.Stop();
            current = null;
            if (shown != null)
                leave.Start();
        }

        public void Close()
        {
            dwell.Stop();
            leave.Stop();
            current = null;
            Hide(false);
            until = 0;
        }

        void Hide(bool warm)
        {
            if (shown == null)
                return;
            shown = null;
            until = warm ? clock.Elapsed.TotalMilliseconds + 500 : 0;
            if (warm && Motion())
                layer.BeginAnimation(UIElement.OpacityProperty, Glide(layer.Opacity, 0, 122, 0, 0));
            else
                layer.BeginAnimation(UIElement.OpacityProperty, null);
            layer.Opacity = 0;
        }

        void Show(ItemHint i)
        {
            if (!i.Anchor.IsVisible || root.ActualWidth < 50 || !i.Anchor.IsDescendantOf(root))
                return;
            bool glide = shown != null && Motion();
            shown = i;
            intro.Text = i.Intro;
            detail.Text = i.Detail ?? "";
            detail.Visibility = string.IsNullOrWhiteSpace(i.Detail) ? Visibility.Collapsed : Visibility.Visible;
            status.Visibility = i.State == null ? Visibility.Collapsed : Visibility.Visible;
            if (i.State != null)
                status.Text = i.State.Text + "    ·    右键查看完整说明";
            double limited = Math.Max(100, Math.Min(345, root.ActualHeight * .46));
            intro.MaxHeight = limited;
            intro.TextTrimming = TextTrimming.CharacterEllipsis;
            detail.MaxHeight = limited * .44;
            detail.TextTrimming = TextTrimming.CharacterEllipsis;
            bubble.Measure(new Size(Math.Min(348, root.ActualWidth - 32), double.PositiveInfinity));
            double w = bubble.DesiredSize.Width,
                h = bubble.DesiredSize.Height;
            var p = i.Anchor.TranslatePoint(new Point(i.Anchor.ActualWidth * .5, 0), root);
            var x = Math.Round(Math.Max(14, Math.Min(root.ActualWidth - w - 14, p.X - w / 2)));
            bool top = p.Y > h + 24;
            var y = Math.Round(
                Math.Max(
                    12,
                    Math.Min(root.ActualHeight - h - 12, top ? p.Y - h - 10 : p.Y + i.Anchor.ActualHeight + 10)
                )
            );
            double ax = Math.Max(x + 13, Math.Min(x + w - 31, p.X - 9)),
                ay = top ? y + h - 1 : y - 8;
            arrow.Data = Geometry.Parse(top ? "M0 0 H18 L9 9Z" : "M0 9 H18 L9 0Z");
            if (glide)
            {
                To(move, TranslateTransform.XProperty, x, 205, 0);
                To(move, TranslateTransform.YProperty, y, 200, 0);
                To(pointer, TranslateTransform.XProperty, ax, 205, 0);
                To(pointer, TranslateTransform.YProperty, ay, 200, 0);
            }
            else
            {
                move.BeginAnimation(TranslateTransform.XProperty, null);
                move.BeginAnimation(TranslateTransform.YProperty, null);
                pointer.BeginAnimation(TranslateTransform.XProperty, null);
                pointer.BeginAnimation(TranslateTransform.YProperty, null);
                move.X = x;
                move.Y = y;
                pointer.X = ax;
                pointer.Y = ay;
                if (Motion())
                {
                    double dy = top ? 6 : -6;
                    move.BeginAnimation(TranslateTransform.YProperty, Glide(y + dy, y, 180, 0, 0));
                    pointer.BeginAnimation(TranslateTransform.YProperty, Glide(ay + dy, ay, 180, 0, 0));
                }
            }
            layer.BeginAnimation(UIElement.OpacityProperty, null);
            layer.Opacity = 1;
            if (!glide && Motion())
                layer.BeginAnimation(UIElement.OpacityProperty, Glide(.03, 1, 128, 0, 0));
        }
    }
}

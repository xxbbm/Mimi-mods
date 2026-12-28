using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

// Native WPF interpretation of DawnUI's elastic-tabs and command-search.
// https://github.com/csuyincs-creator/dawnui/tree/main/registry/components
// Required Notice: Copyright 2026 清晨方白晓 (Fang Baixiao in the morning)
// https://polyformproject.org/licenses/noncommercial/1.0.0/
public static partial class DawnDialogs
{
    // The class handler holds no window references. Only direct children of an
    // explicitly marked Studio window can opt into these local templates.
    static readonly DependencyProperty HostProperty = DependencyProperty.RegisterAttached(
        "DialogHost",
        typeof(bool),
        typeof(DawnDialogs),
        new PropertyMetadata(false)
    );
    static readonly DependencyProperty StyledProperty = DependencyProperty.RegisterAttached(
        "DialogStyled",
        typeof(bool),
        typeof(DawnDialogs),
        new PropertyMetadata(false)
    );
    static readonly DependencyProperty RailProperty = DependencyProperty.RegisterAttached(
        "Rail",
        typeof(Rail),
        typeof(DawnDialogs),
        new PropertyMetadata(null)
    );
    static readonly DependencyProperty TabWeightProperty = DependencyProperty.RegisterAttached(
        "TabWeight",
        typeof(FontWeight),
        typeof(DawnDialogs),
        new PropertyMetadata(FontWeights.Normal, WeightChanged)
    );
    static bool registered;

    public static void Attach(Window owner)
    {
        if (owner == null || (bool)owner.GetValue(HostProperty))
            return;
        if (!registered)
        {
            EventManager.RegisterClassHandler(
                typeof(Window),
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler(Opened)
            );
            registered = true;
        }
        owner.SetValue(HostProperty, true);
    }

    static void Opened(object sender, RoutedEventArgs args)
    {
        var w = sender as Window;
        if (
            w == null
            || w.Owner == null
            || !(bool)w.Owner.GetValue(HostProperty)
            || w.ShowInTaskbar
            || (bool)w.GetValue(StyledProperty)
        )
            return;
        w.SetValue(StyledProperty, true);
        try
        {
            if (!SystemParameters.HighContrast)
                Apply(w);
            if (w.Title == "逃离后室 · 手柄映射" && w.Content is Grid)
                InstallRepair((Grid)w.Content);
        }
        catch (Exception e)
        {
            System.Diagnostics.Trace.WriteLine("Studio dialog theme: " + e);
        }
    }

    static void Apply(Window w)
    {
        var grid = w.Content as Grid;
        var frame = w.Content as Border;
        if (grid != null && w.Title == "逃离后室 · 手柄映射")
            Pad(grid);
        else if (grid != null && w.Title == "Mimi-mods · 按键宏")
            Macros(grid);
        else if (frame != null && w.Title == "关闭模组安装器")
            Exit(frame);
        else if (frame != null && w.Title == "求生之路 2 · 一键安装推荐模组")
            Setup(frame, true);
        else if (frame != null && w.Title == "求生之路 2 · 一键还原纯净游戏")
            Setup(frame, false);
        else if (frame != null && w.WindowStyle == WindowStyle.None && w.SizeToContent == SizeToContent.Height)
            Notice(frame);
    }

    static T At<T>(Panel p, int i)
        where T : FrameworkElement
    {
        return p != null && i >= 0 && p.Children.Count > i ? p.Children[i] as T : null;
    }

    static void Brush(FrameworkElement el, DependencyProperty dp, string key)
    {
        el.SetResourceReference(dp, key);
    }

    static Border Surface(string color, double radius, bool line)
    {
        var b = new Border
        {
            CornerRadius = new CornerRadius(radius),
            IsHitTestVisible = false,
            Focusable = false,
        };
        Brush(b, Border.BackgroundProperty, color);
        if (line)
        {
            Brush(b, Border.BorderBrushProperty, "Line");
            b.BorderThickness = new Thickness(1);
        }
        return b;
    }

    static void Under(Grid g, UIElement el, int row, int col, int span = 1)
    {
        el.IsHitTestVisible = false;
        Grid.SetRow(el, row);
        Grid.SetColumn(el, col);
        Grid.SetColumnSpan(el, span);
        Panel.SetZIndex(el, -1);
        g.Children.Add(el);
    }

    static Path LineIcon(string data, string ink, double w, double h)
    {
        var p = new Path
        {
            Data = Geometry.Parse(data),
            StrokeThickness = 1.7,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            IsHitTestVisible = false,
            Width = w,
            Height = h,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Brush(p, Shape.StrokeProperty, ink);
        return p;
    }

    const string Gamepad =
        "M6,6 Q12,7.3 18,6 C21,5 22,11 23,16 C24,21.5 21,22 18,18 L16,16 L8,16 L6,18 C3,22 0,21.5 1,16 C2,11 3,5 6,6 Z M5,11 L9,11 M7,9 L7,13 M16,12 h.2 M19,10 h.2";
    const string Keyboard =
        "M3 4 H21 Q24 4 24 7 V17 Q24 20 21 20 H3 Q0 20 0 17 V7 Q0 4 3 4 Z M4 9 h.2 M8 9 h.2 M12 9 h.2 M16 9 h.2 M20 9 h.2 M4 12 h.2 M8 12 h.2 M12 12 h.2 M16 12 h.2 M20 12 h.2 M7 16 H17";

    static void ActionButton(Button b, string kind)
    {
        if (b == null || (bool)b.GetValue(StyledProperty))
            return;
        b.SetValue(StyledProperty, true);
        DawnUI.Button(b, kind);
    }

    static void Actions(Panel p)
    {
        if (p == null)
            return;
        foreach (var b in p.Children.OfType<Button>())
        {
            string mode =
                b.Style == b.TryFindResource("Primary") || b.IsDefault ? "primary"
                : b.Style == b.TryFindResource("Bare") || b.Style == b.TryFindResource("Chrome") ? "bare"
                : "soft";
            ActionButton(b, mode);
        }
    }

    static DoubleAnimation Ease(double a, double b, int ms)
    {
        return new DoubleAnimation(a, b, TimeSpan.FromMilliseconds(ms))
        {
            FillBehavior = FillBehavior.Stop,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
    }

    static void Reveal(FrameworkElement e, double offset)
    {
        if (e == null || !DawnUI.Motion() || !SystemParameters.ClientAreaAnimation)
            return;
        // Animate content only, never the hit surface of a modal overlay.
        var t = new TranslateTransform();
        e.RenderTransform = t;
        t.BeginAnimation(TranslateTransform.YProperty, Ease(offset, 0, 255));
        e.BeginAnimation(UIElement.OpacityProperty, Ease(.38, 1, 185));
    }

    static void RevealWhenShown(Border overlay, FrameworkElement content)
    {
        if (overlay == null || content == null)
            return;
        overlay.IsVisibleChanged += delegate(object sender, DependencyPropertyChangedEventArgs e)
        {
            if ((bool)e.NewValue)
                Reveal(content, 7);
        };
    }

    // A single non-interactive strip follows the *original* mode buttons.
    // A self-binding observes mode changes caused by loading another preset,
    // including those that don't involve mouse input.
    static void WeightChanged(DependencyObject o, DependencyPropertyChangedEventArgs args)
    {
        var rail = o.GetValue(RailProperty) as Rail;
        if (rail != null && ((FontWeight)args.NewValue).ToOpenTypeWeight() >= 600)
            rail.Place((Button)o, true);
    }

    sealed class Rail
    {
        readonly Grid parent;
        readonly Border track,
            plate;
        readonly Button[] items;
        readonly ScaleTransform width = new ScaleTransform();
        readonly TranslateTransform move = new TranslateTransform();
        Button active;

        public Rail(Grid panel, params Button[] buttons)
        {
            parent = panel;
            items = buttons;
            if (panel == null || items.Length < 2 || items.Any(b => b == null))
                return;
            track = Surface("Well", 13, false);
            plate = Surface("Raised", 10, true);
            var transform = new TransformGroup();
            transform.Children.Add(width);
            transform.Children.Add(move);
            plate.RenderTransform = transform;
            foreach (var b in new[] { track, plate })
            {
                b.HorizontalAlignment = HorizontalAlignment.Left;
                b.VerticalAlignment = VerticalAlignment.Top;
                Under(panel, b, 0, 0, Math.Max(1, panel.ColumnDefinitions.Count));
            }
            Panel.SetZIndex(track, -2);
            foreach (var b in items)
            {
                b.Template = Template("Tab");
                b.SetValue(RailProperty, this);
                BindingOperations.SetBinding(
                    b,
                    TabWeightProperty,
                    new Binding("FontWeight") { RelativeSource = RelativeSource.Self, Mode = BindingMode.OneWay }
                );
                b.SizeChanged += Snap;
            }
            parent.SizeChanged += Snap;
            Snap(null, null);
        }

        void Snap(object sender, SizeChangedEventArgs args)
        {
            var b = items.FirstOrDefault(x => x.FontWeight.ToOpenTypeWeight() >= 600);
            if (b != null)
                Place(b, false);
        }

        public void Place(Button b, bool animate)
        {
            if (b.ActualWidth < 4 || !b.IsDescendantOf(parent) || items.Any(item => !item.IsDescendantOf(parent)))
                return;
            var start = items[0].TranslatePoint(new Point(), parent);
            var end = items[items.Length - 1]
                .TranslatePoint(new Point(items[items.Length - 1].ActualWidth, 0), parent);
            if (end.X <= start.X)
                return;
            var origin = b.TranslatePoint(new Point(), parent);
            double oldX = move.X,
                oldW = plate.Width * width.ScaleX;
            double x = origin.X + 2,
                w = b.ActualWidth - 4;
            track.Width = end.X - start.X;
            track.Height = b.ActualHeight;
            track.Margin = new Thickness(start.X, start.Y, 0, 0);
            plate.Height = Math.Max(1, b.ActualHeight - 4);
            plate.Width = w;
            plate.Margin = new Thickness(0, origin.Y + 2, 0, 0);
            move.BeginAnimation(TranslateTransform.XProperty, null);
            width.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            move.X = x;
            width.ScaleX = 1;
            bool glide =
                active != null
                && active != b
                && animate
                && oldW > 0
                && DawnUI.Motion()
                && SystemParameters.ClientAreaAnimation;
            active = b;
            if (!glide)
                return;
            // The leading edge moves first. On rapid reversals the new
            // movement starts at the currently rendered position and width.
            var left = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            var stretch = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
            for (int i = 0; i <= 18; i++)
            {
                double u = i / 18.0;
                double lead = 1 - Math.Pow(1 - u, 4);
                double tail = 1 - Math.Pow(1 - u, 3);
                double a = oldX + (x - oldX) * (x > oldX ? tail : lead);
                double z = oldX + oldW + (x + w - oldX - oldW) * (x > oldX ? lead : tail);
                var k = KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(16 * i));
                left.KeyFrames.Add(new LinearDoubleKeyFrame(a, k));
                stretch.KeyFrames.Add(new LinearDoubleKeyFrame(Math.Max(.2, (z - a) / w), k));
            }
            move.BeginAnimation(TranslateTransform.XProperty, left);
            width.BeginAnimation(ScaleTransform.ScaleXProperty, stretch);
        }
    }

    static void Pad(Grid root)
    {
        var page = At<Grid>(root, 0);
        var header = At<StackPanel>(page, 0);
        var title = At<Grid>(header, 0);
        var caption = At<TextBlock>(title, 0);
        if (caption != null)
        {
            caption.Margin = new Thickness(35, 0, 0, 0);
            title.Children.Add(LineIcon(Gamepad, "Accent", 24, 20));
            Actions(title);
            foreach (var line in title.Children.OfType<StackPanel>())
                Actions(line);
        }
        var modes = At<Grid>(header, 1);
        if (modes != null && modes.ColumnDefinitions.Count == 3)
        {
            modes.ColumnDefinitions[1].Width = new GridLength(0);
            new Rail(modes, At<Button>(modes, 0), At<Button>(modes, 1));
        }
        var toolbar = At<Grid>(page, 1);
        if (toolbar != null)
        {
            var second = At<Button>(toolbar, 1);
            if (second != null)
                second.Margin = new Thickness(0);
            new Rail(toolbar, At<Button>(toolbar, 0), second);
            ActionButton(At<Button>(toolbar, 3), "bare");
        }
        var scroll = At<ScrollViewer>(page, 2);
        var list = scroll == null ? null : scroll.Content as Grid;
        if (list != null)
        {
            // Retain the exact grid and row parent identities. Editor.Tab
            // changes Visibility on each original Border, and Refresh swaps
            // the label and key positions when the direction is reversed.
            int i = 0;
            foreach (var tile in list.Children.OfType<Border>())
            {
                var g = tile.Child as Grid;
                int count = i < 16 ? 8 : 4;
                int slot = i++ % count;
                tile.CornerRadius = new CornerRadius(
                    slot == 0 ? 15 : 0,
                    slot == 0 ? 15 : 0,
                    slot == count - 1 ? 15 : 0,
                    slot == count - 1 ? 15 : 0
                );
                tile.Margin = new Thickness(0, 0, 0, slot == count - 1 ? 0 : 1);
                if (g == null)
                    continue;
                g.Margin = new Thickness(8, 5, 6, 5);
                var binding = At<Button>(g, 2);
                var clear = At<Button>(g, 3);
                if (binding != null)
                {
                    ActionButton(binding, "soft");
                    Brush(binding, Control.BackgroundProperty, "Raised");
                    binding.Height = 32;
                }
                if (clear != null)
                {
                    ActionButton(clear, "bare");
                    clear.Padding = new Thickness(0);
                }
                var arrow = At<TextBlock>(g, 1);
                if (arrow != null)
                    arrow.HorizontalAlignment = HorizontalAlignment.Center;
            }
        }
        var foot = At<StackPanel>(page, 3);
        Actions(At<Grid>(foot, 1));
        var overlay = At<Border>(root, 1);
        var instructions = overlay == null ? null : overlay.Child as StackPanel;
        if (instructions != null)
        {
            var plate = Surface("Well", 17, true);
            plate.Padding = new Thickness(48, 38, 48, 34);
            plate.HorizontalAlignment = HorizontalAlignment.Center;
            plate.VerticalAlignment = VerticalAlignment.Center;
            plate.IsHitTestVisible = true;
            var key = LineIcon(Keyboard, "Accent", 30, 21);
            key.HorizontalAlignment = HorizontalAlignment.Center;
            key.Margin = new Thickness(0, 0, 0, 18);
            instructions.Children.Insert(0, key);
            overlay.Child = null;
            plate.Child = instructions;
            overlay.Child = plate;
            RevealWhenShown(overlay, plate);
        }
        PolishPad(root);
        Reveal(page, 6);
    }

    static void Macros(Grid root)
    {
        var sheet = At<Grid>(root, 0);
        var header = At<Grid>(sheet, 0);
        var body = At<Grid>(sheet, 2);
        var left = At<Grid>(body, 0);
        var editor = At<Grid>(body, 2);
        var settings = At<StackPanel>(editor, 0);
        if (settings == null || left == null)
            return;
        var panic = At<Button>(header, 4);
        if (panic != null)
        {
            ActionButton(panic, "danger");
            Brush(panic, Control.BackgroundProperty, "Well");
            panic.Padding = new Thickness(12, 0, 12, 0);
        }
        var rail = Surface("Well", 17, false);
        rail.Margin = new Thickness(8, 10, 0, 10);
        Under(body, rail, 0, 0);
        var divider = At<Border>(body, 1);
        if (divider != null)
            divider.Visibility = Visibility.Collapsed;
        left.Margin = new Thickness(8, 8, 0, 8);
        Actions(At<Grid>(left, 0));
        var imports = At<Grid>(At<StackPanel>(left, 2), 1);
        Actions(imports);
        if (imports != null)
            foreach (var b in imports.Children.OfType<Button>())
                Brush(b, Control.BackgroundProperty, "Raised");
        Rows(At<ScrollViewer>(left, 1), true);
        var name = At<Grid>(settings, 0);
        var text = At<TextBox>(name, 0);
        if (text != null)
        {
            Field(text);
            text.Padding = new Thickness(10, 3, 10, 3);
        }
        Actions(name);
        var keys = At<Grid>(settings, 1);
        var trigger = At<Button>(At<StackPanel>(keys, 0), 1);
        ActionButton(trigger, "soft");
        if (trigger != null)
            trigger.FontWeight = FontWeights.SemiBold;
        Selector(At<ComboBox>(At<StackPanel>(keys, 1), 1));
        var play = At<Grid>(settings, 2);
        var tabs = At<StackPanel>(play, 0);
        var timing = At<StackPanel>(play, 1);
        if (tabs != null)
        {
            var buttons = tabs.Children.OfType<Button>().ToArray();
            foreach (var b in buttons)
                b.Margin = new Thickness(0);
            new Rail(play, buttons);
        }
        if (timing != null)
        {
            // Number() adds and removes fields as the playback mode changes.
            // Its TextChanged handler retains ownership of the validation ink.
            var style = new Style(typeof(TextBox), timing.TryFindResource(typeof(TextBox)) as Style);
            style.Setters.Add(new Setter(Control.TemplateProperty, Template("Field")));
            timing.Resources[typeof(TextBox)] = style;
            foreach (var value in timing.Children.OfType<TextBox>())
                Field(value);
        }
        Actions(At<Grid>(editor, 2));
        Rows(At<ScrollViewer>(editor, 3), false);
        Actions(At<Grid>(editor, 4));
        Actions(At<Grid>(sheet, 4));
        var overlay = At<Border>(root, 1);
        var page = overlay == null ? null : overlay.Child as Grid;
        var card = At<Border>(page, 2);
        if (card != null)
        {
            card.CornerRadius = new CornerRadius(17);
            var pad = card.Child as StackPanel;
            if (pad != null)
            {
                var wave = LineIcon("M0 10 H5 L9 2 L14 18 L18 10 H24", "Accent", 32, 23);
                wave.HorizontalAlignment = HorizontalAlignment.Center;
                wave.Margin = new Thickness(0, 0, 0, 16);
                pad.Children.Insert(0, wave);
            }
            RevealWhenShown(overlay, card);
        }
        Actions(At<Grid>(page, 4));
        MacroPolish.Finish(root);
        Reveal(sheet, 6);
    }

    // Choices and DrawSteps recreate whole rows on demand. A style local
    // to the two list panels decorates those rows once, not on every layout.
    static void Rows(ScrollViewer list, bool preset)
    {
        var stack = list == null ? null : list.Content as StackPanel;
        if (stack == null)
            return;
        var rows = new Style(typeof(Border));
        rows.Setters.Add(
            new EventSetter(
                FrameworkElement.LoadedEvent,
                new RoutedEventHandler(
                    delegate(object sender, RoutedEventArgs args)
                    {
                        var tile = sender as Border;
                        if (tile == null || tile.Parent != stack || (bool)tile.GetValue(StyledProperty))
                            return;
                        try
                        {
                            Decorate(tile, preset);
                        }
                        catch (Exception e)
                        {
                            System.Diagnostics.Trace.WriteLine("Studio row theme: " + e);
                        }
                    }
                )
            )
        );
        stack.Resources[typeof(Border)] = rows;
        foreach (var tile in stack.Children.OfType<Border>())
            Decorate(tile, preset);
    }

    static void Decorate(Border tile, bool preset)
    {
        if ((bool)tile.GetValue(StyledProperty))
            return;
        tile.SetValue(StyledProperty, true);
        tile.CornerRadius = new CornerRadius(preset ? 13 : 14);
        var g = tile.Child as Grid;
        if (g == null)
            return;
        if (preset)
        {
            var box = At<CheckBox>(g, 0);
            if (box != null)
                box.Template = Template("Tick");
            var button = At<Button>(g, 1);
            ActionButton(button, "bare");
            if (Object.ReferenceEquals(tile.Background, tile.TryFindResource("Bg")))
                tile.Background = Brushes.Transparent;
            else
            {
                Brush(tile, Border.BorderBrushProperty, "Line");
                tile.BorderThickness = new Thickness(1);
            }
        }
        else
        {
            // The player changes the step background to Glow during preview.
            // Leave this dynamic property and every existing Grid index alone.
            var number = At<TextBlock>(g, 0);
            if (number != null)
            {
                var badge = Surface("Raised", 8, false);
                badge.Width = 28;
                badge.Height = 25;
                Under(g, badge, 0, 0);
                Brush(number, TextBlock.ForegroundProperty, "Muted");
            }
            foreach (var c in g.Children.OfType<ComboBox>())
                Selector(c);
            foreach (var label in g.Children.OfType<StackPanel>())
            foreach (var t in label.Children.OfType<TextBox>())
                Field(t);
            foreach (var b in g.Children.OfType<Button>())
            {
                if (Grid.GetColumn(b) == 2)
                {
                    ActionButton(b, "soft");
                    Brush(b, Control.BackgroundProperty, "Raised");
                }
                else
                {
                    ActionButton(b, "bare");
                    b.Padding = new Thickness(0);
                }
            }
        }
    }

    static void Field(TextBox field)
    {
        field.Template = Template("Field");
        Brush(field, TextBox.SelectionBrushProperty, "Accent");
        field.SelectionOpacity = .34;
    }

    static void Selector(ComboBox box)
    {
        if (box == null)
            return;
        box.Template = Template("Selector");
        box.ItemContainerStyle = (Style)parts["Entry"];
    }

    static void Exit(Border frame)
    {
        var layout = frame.Child as StackPanel;
        if (layout == null)
            return;
        var head = At<DockPanel>(layout, 0);
        var bar = At<Grid>(layout, 2);
        PolishClose(frame, layout, head, bar);
    }

    static void Notice(Border frame)
    {
        var layout = frame.Child as Grid;
        var bar = At<StackPanel>(layout, 2);
        if (layout == null || bar == null)
            return;
        frame.CornerRadius = new CornerRadius(16);
        Brush(frame, Border.BackgroundProperty, "Raised");
        Brush(frame, Border.BorderBrushProperty, "Line");
        foreach (var b in bar.Children.OfType<Button>())
        {
            var ink = b.Background as SolidColorBrush;
            if (ink != null && ink.Color == Color.FromRgb(199, 39, 75))
            {
                ActionButton(b, "danger");
                Brush(b, Control.BackgroundProperty, "Well");
            }
            else
                ActionButton(b, b.IsCancel ? "soft" : "primary");
        }
        PolishNotice(frame, layout, bar);
        Reveal(layout, 5);
    }

    static void Setup(Border frame, bool picker)
    {
        var layout = frame.Child as Grid;
        if (layout == null)
            return;
        var scroller = At<ScrollViewer>(layout, 1);
        var list = scroller == null ? null : scroller.Content as StackPanel;
        var bottom = At<StackPanel>(layout, 2);
        if (bottom != null)
        {
            foreach (var c in bottom.Children.OfType<CheckBox>())
                c.Template = Template("Tick");
            foreach (var g in bottom.Children.OfType<Grid>())
                Actions(g);
        }
        if (picker && list != null)
        {
            foreach (var row in list.Children.OfType<Grid>())
            {
                var options = At<WrapPanel>(row, 1);
                if (options == null)
                    continue;
                foreach (var b in options.Children.OfType<Button>())
                {
                    // L4Picker.Refresh colors the border of the selected version.
                    var thickness = b.BorderThickness;
                    ActionButton(b, "soft");
                    b.BorderThickness = thickness;
                }
            }
        }
        PolishSetup(frame, layout, scroller, bottom);
        Reveal(layout, 6);
    }

    // Local, lazy templates, never put into the application's resource map.
    // All input and automation stays on the original WPF controls.
    static ResourceDictionary parts;

    static ControlTemplate Template(string key)
    {
        if (parts == null)
            parts = (ResourceDictionary)XamlReader.Parse(Templates);
        return (ControlTemplate)parts[key];
    }

    const string Templates =
        @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <ControlTemplate x:Key='Tab' TargetType='Button'>
    <Grid Background='Transparent'>
      <Border x:Name='Ink' Margin='2' CornerRadius='10' BorderThickness='1' BorderBrush='Transparent' Background='Transparent'/>
      <ContentPresenter x:Name='Label' Margin='{TemplateBinding Padding}' VerticalAlignment='Center' HorizontalAlignment='Center' RenderTransformOrigin='.5,.5'/>
    </Grid>
    <ControlTemplate.Triggers>
      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Ink' Property='Background' Value='{DynamicResource Hover}'/></Trigger>
      <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Ink' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger>
      <Trigger Property='IsPressed' Value='True'><Setter TargetName='Label' Property='Opacity' Value='.66'/></Trigger>
      <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Label' Property='Opacity' Value='.48'/></Trigger>
    </ControlTemplate.Triggers>
  </ControlTemplate>
  <ControlTemplate x:Key='Field' TargetType='TextBox'>
    <Grid>
      <Border x:Name='Face' CornerRadius='9' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1'>
        <ScrollViewer x:Name='PART_ContentHost' Margin='2,0' Focusable='False'/>
      </Border>
      <Border x:Name='Ring' BorderThickness='1' CornerRadius='9' IsHitTestVisible='False'/>
    </Grid>
    <ControlTemplate.Triggers>
      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Face' Property='Background' Value='{DynamicResource Raised}'/></Trigger>
      <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Ring' Property='BorderBrush' Value='{DynamicResource Accent}'/><Setter TargetName='Ring' Property='Opacity' Value='.52'/></Trigger>
      <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Face' Property='Opacity' Value='.55'/></Trigger>
    </ControlTemplate.Triggers>
  </ControlTemplate>
  <ControlTemplate x:Key='Tick' TargetType='CheckBox'>
    <DockPanel Background='Transparent'>
      <Border x:Name='Mark' VerticalAlignment='Center' Width='17' Height='17' CornerRadius='5' BorderThickness='1' Background='{DynamicResource Raised}' BorderBrush='{DynamicResource Dim}'>
        <Path x:Name='Check' Opacity='0' Data='M0 4 L3.3 7 L10 0' Stretch='Uniform' Width='11' Height='9' StrokeThickness='1.8' StrokeLineJoin='Round' StrokeStartLineCap='Round' StrokeEndLineCap='Round' Stroke='{DynamicResource Bg}'/>
      </Border>
      <ContentPresenter x:Name='Label' Margin='8,0,0,0' VerticalAlignment='Center'/>
    </DockPanel>
    <ControlTemplate.Triggers>
      <Trigger Property='HasContent' Value='False'><Setter TargetName='Label' Property='Visibility' Value='Collapsed'/></Trigger>
      <Trigger Property='IsChecked' Value='True'>
        <Setter TargetName='Check' Property='Opacity' Value='1'/>
        <Setter TargetName='Mark' Property='Background' Value='{DynamicResource Txt}'/>
        <Setter TargetName='Mark' Property='BorderBrush' Value='{DynamicResource Txt}'/>
      </Trigger>
      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Mark' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger>
      <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Mark' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger>
      <Trigger Property='IsPressed' Value='True'><Setter TargetName='Mark' Property='Opacity' Value='.7'/></Trigger>
      <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.55'/></Trigger>
    </ControlTemplate.Triggers>
  </ControlTemplate>
  <Style x:Key='Entry' TargetType='ComboBoxItem'>
    <Setter Property='Foreground' Value='{DynamicResource Txt}'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ComboBoxItem'>
          <Border x:Name='Item' CornerRadius='7' Background='Transparent' Padding='9,7'>
            <ContentPresenter VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsSelected' Value='True'><Setter Property='Foreground' Value='{DynamicResource Accent}'/><Setter TargetName='Item' Property='Background' Value='{DynamicResource Glow}'/></Trigger>
            <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Item' Property='Background' Value='{DynamicResource Hover}'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <ControlTemplate x:Key='Selector' TargetType='ComboBox'>
    <Grid>
      <ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen,Mode=TwoWay,RelativeSource={RelativeSource TemplatedParent}}'>
        <ToggleButton.Template>
          <ControlTemplate TargetType='ToggleButton'>
            <Border x:Name='Face' CornerRadius='9' BorderThickness='1' BorderBrush='{DynamicResource Line}' Background='{DynamicResource Well}'>
              <Path x:Name='Chevron' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,11,0' Data='M0 0 L4 4 8 0' StrokeThickness='1.5' StrokeLineJoin='Round' StrokeStartLineCap='Round' StrokeEndLineCap='Round' Stroke='{DynamicResource Muted}' RenderTransformOrigin='.5,.5'/>
            </Border>
            <ControlTemplate.Triggers>
              <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Face' Property='Background' Value='{DynamicResource Raised}'/></Trigger>
              <Trigger Property='IsChecked' Value='True'>
                <Setter TargetName='Face' Property='BorderBrush' Value='{DynamicResource Accent}'/>
                <Setter TargetName='Chevron' Property='RenderTransform'><Setter.Value><RotateTransform Angle='180'/></Setter.Value></Setter>
              </Trigger>
            </ControlTemplate.Triggers>
          </ControlTemplate>
        </ToggleButton.Template>
      </ToggleButton>
      <Border x:Name='Ring' BorderThickness='1' CornerRadius='9' IsHitTestVisible='False'/>
      <ContentPresenter IsHitTestVisible='False' Margin='10,0,26,0' VerticalAlignment='Center' Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}'/>
      <Popup x:Name='PART_Popup' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False'>
        <Border Background='{DynamicResource Raised}' Margin='0,4,0,0' BorderThickness='1' BorderBrush='{DynamicResource Line}' CornerRadius='12' Padding='4' MinWidth='{Binding ActualWidth,RelativeSource={RelativeSource TemplatedParent}}' MaxHeight='{TemplateBinding MaxDropDownHeight}'>
          <ScrollViewer CanContentScroll='True' VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled'><ItemsPresenter/></ScrollViewer>
        </Border>
      </Popup>
    </Grid>
    <ControlTemplate.Triggers>
      <Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='Ring' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger>
      <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.55'/></Trigger>
    </ControlTemplate.Triggers>
  </ControlTemplate>
</ResourceDictionary>";
}

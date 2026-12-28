using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

// Visual adapters for the two pages that create controls on demand. All data,
// action routing, automation names, visibility and enabled states stay with Studio.
public static class DawnTools
{
    static readonly DependencyProperty Ready = DependencyProperty.RegisterAttached(
        "DawnToolsReady",
        typeof(bool),
        typeof(DawnTools),
        new PropertyMetadata(false)
    );
    static readonly DependencyProperty RefreshProperty = DependencyProperty.RegisterAttached(
        "RefreshTools",
        typeof(Action),
        typeof(DawnTools),
        new PropertyMetadata(null)
    );

    static bool First(FrameworkElement el)
    {
        if (el == null || (bool)el.GetValue(Ready))
            return false;
        el.SetValue(Ready, true);
        return true;
    }

    static T Field<T>(object o, string name)
        where T : class
    {
        return o == null ? null : DawnUI.Field(o, name) as T;
    }

    static void Button(Button b, string kind)
    {
        if (First(b))
            DawnUI.Button(b, kind);
    }

    static Border Surface(string brush, double radius)
    {
        Border b = new Border { CornerRadius = new CornerRadius(radius) };
        b.SetResourceReference(Border.BackgroundProperty, brush);
        b.SetResourceReference(Border.BorderBrushProperty, "Line");
        return b;
    }

    static void Fade(FrameworkElement element, double target)
    {
        double start = element.Opacity;
        element.Opacity = target;
        var fade = new DoubleAnimation(start, target, TimeSpan.FromMilliseconds(145))
        {
            FillBehavior = FillBehavior.Stop,
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
        };
        element.BeginAnimation(UIElement.OpacityProperty, DawnUI.Motion() ? fade : null);
    }

    // The selection plate sits behind the category buttons.
    static ControlTemplate ChoiceTemplate(bool installed)
    {
        var t = new ControlTemplate(typeof(Button));
        var grid = new FrameworkElementFactory(typeof(Grid));
        grid.SetValue(Grid.BackgroundProperty, Brushes.Transparent);
        var tint = new FrameworkElementFactory(typeof(Border), "Tint");
        tint.SetValue(Border.CornerRadiusProperty, new CornerRadius(14));
        tint.SetResourceReference(Border.BackgroundProperty, "Hover");
        tint.SetValue(UIElement.OpacityProperty, 0.0);
        grid.AppendChild(tint);
        if (installed)
        {
            var plate = new FrameworkElementFactory(typeof(Border));
            plate.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
            plate.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            grid.AppendChild(plate);
        }
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        content.SetValue(FrameworkElement.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
        grid.AppendChild(content);
        t.VisualTree = grid;
        foreach (
            var prop in new[]
            {
                UIElement.IsMouseOverProperty,
                UIElement.IsKeyboardFocusedProperty,
                ButtonBase.IsPressedProperty,
            }
        )
        {
            var on = new Trigger { Property = prop, Value = true };
            on.Setters.Add(
                new Setter(UIElement.OpacityProperty, prop == ButtonBase.IsPressedProperty ? 1.0 : 0.56, "Tint")
            );
            t.Triggers.Add(on);
        }
        return t;
    }

    // Ctrl, Shift and Alt remain ordinary, keyboard-accessible check boxes.
    static ControlTemplate ModifierTemplate()
    {
        var t = new ControlTemplate(typeof(CheckBox));
        var cap = new FrameworkElementFactory(typeof(Border), "Cap");
        cap.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        cap.SetResourceReference(Border.BackgroundProperty, "Well");
        cap.SetResourceReference(Border.BorderBrushProperty, "Line");
        cap.SetValue(Border.BorderThicknessProperty, new Thickness(1, 1, 1, 2));
        cap.SetValue(Border.PaddingProperty, new Thickness(9, 0, 10, 0));
        var line = new FrameworkElementFactory(typeof(StackPanel));
        line.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        line.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        var led = new FrameworkElementFactory(typeof(Border), "Led");
        led.SetValue(Border.CornerRadiusProperty, new CornerRadius(3));
        led.SetResourceReference(Border.BackgroundProperty, "Dim");
        led.SetValue(FrameworkElement.WidthProperty, 5.0);
        led.SetValue(FrameworkElement.HeightProperty, 5.0);
        led.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 1, 7, 0));
        led.SetValue(UIElement.OpacityProperty, .45);
        line.AppendChild(led);
        line.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        cap.AppendChild(line);
        t.VisualTree = cap;
        foreach (
            var prop in new[]
            {
                UIElement.IsMouseOverProperty,
                UIElement.IsKeyboardFocusedProperty,
                ToggleButton.IsCheckedProperty,
            }
        )
        {
            var trigger = new Trigger { Property = prop, Value = true };
            trigger.Setters.Add(
                new Setter(Border.BorderBrushProperty, new DynamicResourceExtension("Accent"), "Cap")
            );
            if (prop == ToggleButton.IsCheckedProperty)
            {
                trigger.Setters.Add(
                    new Setter(Border.BackgroundProperty, new DynamicResourceExtension("Glow"), "Cap")
                );
                trigger.Setters.Add(
                    new Setter(Border.BackgroundProperty, new DynamicResourceExtension("Accent"), "Led")
                );
                trigger.Setters.Add(new Setter(UIElement.OpacityProperty, 1.0, "Led"));
                trigger.Setters.Add(new Setter(Border.BorderThicknessProperty, new Thickness(1), "Cap"));
            }
            t.Triggers.Add(trigger);
        }
        return t;
    }

    static void RoundInput(Control input)
    {
        if (input == null)
            return;
        input.MinHeight = 35;
        input.ApplyTemplate();
        // The input box templates both expose the outside border; the combo
        // places its border one level down in a toggle.
        DependencyObject child = input;
        for (int i = 0; i < 4 && child != null; i++)
        {
            var element = child as FrameworkElement;
            if (element != null)
                element.ApplyTemplate();
            Border edge = child as Border;
            if (edge != null)
            {
                edge.CornerRadius = new CornerRadius(11);
                break;
            }
            child = VisualTreeHelper.GetChildrenCount(child) == 0 ? null : VisualTreeHelper.GetChild(child, 0);
        }
        var combo = input as ComboBox;
        if (combo == null || combo.Template == null)
            return;
        var popup = combo.Template.FindName("PART_Popup", combo) as Popup;
        Border box = popup == null ? null : popup.Child as Border;
        if (box != null)
            box.CornerRadius = new CornerRadius(12);
    }

    static void SearchBox(TextBox search)
    {
        Grid container = search.Parent as Grid;
        if (container == null)
            return;
        search.Padding = new Thickness(31, 5, 28, 5);
        foreach (var hint in container.Children.OfType<TextBlock>())
            hint.Margin = new Thickness(35, 0, 0, 0);
        foreach (var clear in container.Children.OfType<Button>())
            Button(clear, "bare");
        var icon = new Path
        {
            Data = Geometry.Parse("M12.5 7 A5.5 5.5 0 1 1 1.5 7 A5.5 5.5 0 1 1 12.5 7 M11.2 11.2 L15.2 15.2"),
            StrokeThickness = 1.55,
            StrokeEndLineCap = PenLineCap.Round,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(11, 0, 0, 0),
            Width = 17,
            Height = 17,
            IsHitTestVisible = false,
        };
        icon.SetResourceReference(Shape.StrokeProperty, "Dim");
        container.Children.Add(icon);
        search.IsKeyboardFocusedChanged += delegate
        {
            icon.SetResourceReference(Shape.StrokeProperty, search.IsKeyboardFocused ? "Accent" : "Dim");
        };
    }

    // A passive map of the assigned bindings. The paths are built once, and
    // only their highlighted subset changes when an action is edited. No
    // input hook, key polling, or per-frame drawing is involved.
    sealed class BindingMap
    {
        const double Width = 176;
        readonly Dictionary<string, Geometry> keys = new Dictionary<string, Geometry>(
            StringComparer.OrdinalIgnoreCase
        );
        readonly GeometryGroup caps = new GeometryGroup();
        readonly Grid drawing = new Grid
        {
            Width = Width,
            Height = 44,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Hidden,
            IsHitTestVisible = false,
        };
        readonly Path lights = new Path();
        readonly WrapPanel chips;
        string seen = "";

        void Add(string id, Geometry geo)
        {
            caps.Children.Add(geo);
            if (id != "_")
                keys[id] = geo;
        }

        // A standard key is six units wide. Wider keys are expressed in quarters.
        void Row(double x, int row, string names)
        {
            foreach (string item in names.Split(' '))
            {
                var parts = item.Split(':');
                double width = parts.Length == 1 ? 6 : 1.5 * int.Parse(parts[1]);
                Add(
                    parts[0],
                    new RectangleGeometry(
                        new Rect(x, 4 + row * 6 + (row > 0 ? 1 : 0), width - 1.25, 4.6),
                        1.05,
                        1.05
                    )
                );
                x += width;
            }
        }

        public BindingMap(Panel host, WrapPanel panel)
        {
            chips = panel;
            Row(4, 0, "Escape");
            Row(16, 0, "F1 F2 F3 F4");
            Row(43, 0, "F5 F6 F7 F8");
            Row(70, 0, "F9 F10 F11 F12");
            Row(4, 1, "Tilde One Two Three Four Five Six Seven Eight Nine Zero Hyphen Equals BackSpace:8");
            Row(4, 2, "Tab:6 Q W E R T Y U I O P LeftBracket RightBracket Backslash:6");
            Row(4, 3, "CapsLock:7 A S D F G H J K L Semicolon Apostrophe Enter:9");
            Row(4, 4, "LeftShift:9 Z X C V B N M Comma Period Slash RightShift:11");
            Row(4, 5, "LeftControl:5 _:5 LeftAlt:5 SpaceBar:25 RightAlt:5 _:5 _:5 RightControl:5");
            Row(97, 0, "_ ScrollLock Pause");
            Row(97, 1, "Insert Home PageUp");
            Row(97, 2, "Delete End PageDown");
            Row(103, 4, "Up");
            Row(97, 5, "Left Down Right");
            Row(118, 1, "NumLock Divide Multiply Subtract");
            Row(118, 2, "NumPadSeven NumPadEight NumPadNine Add");
            Row(118, 3, "NumPadFour NumPadFive NumPadSix _");
            Row(118, 4, "NumPadOne NumPadTwo NumPadThree _");
            Row(118, 5, "NumPadZero:8 Decimal _");
            Add("LeftMouseButton", Geometry.Parse("M152 19 L152 15 Q152 7 160 6 L160 19 Z"));
            Add("RightMouseButton", Geometry.Parse("M164 6 Q172 7 172 15 L172 19 L164 19 Z"));
            Add("ThumbMouseButton", new RectangleGeometry(new Rect(147, 22, 2, 6), 1, 1));
            Add("ThumbMouseButton2", new RectangleGeometry(new Rect(147, 14, 2, 6), 1, 1));
            Add("MouseWheelAxis", new RectangleGeometry(new Rect(160.8, 9, 2.4, 8), 1.2, 1.2));
            foreach (string id in new[] { "MouseScrollUp", "MouseScrollDown", "MiddleMouseButton" })
                keys[id] = keys["MouseWheelAxis"];
            keys["Ctrl"] = keys["LeftControl"];
            keys["Shift"] = keys["LeftShift"];
            keys["Alt"] = keys["LeftAlt"];
            caps.Freeze();
            var outline = new GeometryGroup();
            outline.Children.Add(new RectangleGeometry(new Rect(.5, .5, 144, 42), 5, 5));
            outline.Children.Add(new RectangleGeometry(new Rect(150.5, 4.5, 23, 35), 11.5, 11.5));
            outline.Freeze();
            var caseLine = new Path
            {
                Data = outline,
                Opacity = .48,
                StrokeThickness = 1,
            };
            caseLine.SetResourceReference(Shape.StrokeProperty, "Dim");
            var baseKeys = new Path { Data = caps, Opacity = .3 };
            baseKeys.SetResourceReference(Shape.FillProperty, "Dim");
            lights.SetResourceReference(Shape.FillProperty, "Accent");
            drawing.Children.Add(caseLine);
            drawing.Children.Add(baseKeys);
            drawing.Children.Add(lights);
            // Zero-size overlay cannot force a taller row when all bindings are removed.
            var layer = new Canvas
            {
                Height = 0,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
            };
            Canvas.SetTop(drawing, -22);
            Canvas.SetRight(drawing, 0);
            layer.Children.Add(drawing);
            host.Children.Add(layer);
            chips.SizeChanged += delegate
            {
                Fit();
            };
        }

        void Fit()
        {
            double used = chips.Children.OfType<FrameworkElement>().Sum(c => c.DesiredSize.Width);
            drawing.Visibility =
                used > 0 && chips.ActualWidth >= used + Width + 12 ? Visibility.Visible : Visibility.Hidden;
        }

        public void Update(Window w)
        {
            var bindings = Field<IEnumerable<string>>(DawnUI.Field(w, "chosen"), "Keys");
            string signature = bindings == null ? "" : String.Join("+", bindings);
            if (signature == seen)
                return;
            seen = signature;
            var active = new GeometryGroup { FillRule = FillRule.Nonzero };
            foreach (var id in signature.Split('+'))
            {
                Geometry geo;
                if (keys.TryGetValue(id, out geo))
                    active.Children.Add(geo);
            }
            active.Freeze();
            lights.Data = active;
            lights.BeginAnimation(UIElement.OpacityProperty, null);
            lights.Opacity = .15;
            Fade(lights, 1);
            chips.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(Fit));
        }
    }

    static void KeyPage(Window w, Grid page)
    {
        var search = Field<TextBox>(w, "search");
        var edit = Field<StackPanel>(w, "keyEdit");
        var current = Field<WrapPanel>(w, "currentKeys");
        var shortcuts = Field<WrapPanel>(w, "shortcuts");
        var actions = Field<StackPanel>(w, "actionList");
        var group = Field<ComboBox>(w, "group");
        var title = Field<TextBlock>(w, "keyName");
        if (
            search == null
            || edit == null
            || current == null
            || actions == null
            || shortcuts == null
            || group == null
            || title == null
        )
            return;
        var head = title.Parent as Grid;
        if (head != null)
        {
            title.FontSize = 22;
            title.Margin = new Thickness(0);
            foreach (var slash in head.Children.OfType<Border>().Where(b => b.RenderTransform is SkewTransform))
                slash.Visibility = Visibility.Collapsed;
        }
        if (!First(edit))
        {
            var update = edit.GetValue(RefreshProperty) as Action;
            if (update != null)
                update();
            return;
        }
        var split = page.Children.OfType<Grid>().FirstOrDefault();
        if (split != null)
        {
            split.Margin = new Thickness(20, 17, 16, 6);
            foreach (var line in split.Children.OfType<Border>())
                line.Opacity = .7;
        }
        SearchBox(search);
        RoundInput(search);
        RoundInput(group);
        RoundInput(Field<ComboBox>(w, "device"));
        RoundInput(Field<ComboBox>(w, "keyCode"));
        group.Margin = new Thickness(0, 8, 0, 10);
        var help = Field<TextBlock>(w, "help");
        if (help != null)
            help.Margin = new Thickness(0, 3, 0, 12);
        var info = Field<TextBlock>(w, "keyInfo");
        int pos = edit.Children.IndexOf(current);
        BindingMap map = null;
        if (
            pos > 0
            && info != null
            && edit.Children[pos - 1] is TextBlock
            && edit.Children.IndexOf(info) == pos + 1
        )
        {
            var groupBox = Surface("Well", 15);
            groupBox.Padding = new Thickness(14, 11, 12, 10);
            groupBox.Margin = new Thickness(0, 0, 0, 10);
            var area = new StackPanel();
            var top = new Grid();
            var chips = new StackPanel();
            top.Children.Add(chips);
            area.Children.Add(top);
            for (int n = 0; n < 3; n++)
            {
                var child = edit.Children[pos - 1];
                edit.Children.RemoveAt(pos - 1);
                (n < 2 ? chips : area).Children.Add(child);
            }
            map = new BindingMap(top, current);
            groupBox.Child = area;
            edit.Children.Insert(pos - 1, groupBox);
            var rule = pos < edit.Children.Count ? edit.Children[pos] as Border : null;
            if (rule != null && rule.Height == 1)
                rule.Visibility = Visibility.Collapsed;
            current.Margin = new Thickness(0, 8, 0, 0);
        }
        shortcuts.Margin = new Thickness(0, 6, 0, 1);
        var mods = ModifierTemplate();
        foreach (string name in new[] { "ctrl", "shift", "alt" })
        {
            var cb = Field<CheckBox>(w, name);
            if (cb == null)
                continue;
            cb.Height = 29;
            cb.FontSize = 12.5;
            cb.Margin = new Thickness(0, 0, 7, 0);
            cb.Template = mods;
            cb.Cursor = System.Windows.Input.Cursors.Hand;
            var travel = new TranslateTransform();
            cb.RenderTransform = travel;
            cb.Click += delegate
            {
                if (DawnUI.Motion())
                    travel.BeginAnimation(
                        TranslateTransform.YProperty,
                        new DoubleAnimation(1.7, 0, TimeSpan.FromMilliseconds(220))
                        {
                            FillBehavior = FillBehavior.Stop,
                            EasingFunction = new BackEase { Amplitude = .6, EasingMode = EasingMode.EaseOut },
                        }
                    );
            };
        }
        var hint = Field<TextBlock>(w, "comboHint");
        if (hint != null)
            hint.Margin = new Thickness(4, 0, 0, 0);
        foreach (var line in edit.Children.OfType<Grid>())
        foreach (var b in line.Children.OfType<Button>())
            Button(b, Grid.GetColumn(b) == 2 ? "soft" : "bare");
        foreach (var capture in edit.Children.OfType<Button>())
        {
            capture.Margin = new Thickness(0, 14, 0, 0);
            capture.Height = 38;
            Button(capture, "soft");
            capture.SetResourceReference(Control.ForegroundProperty, "Txt");
        }
        var save = Field<Button>(w, "saveKeys");
        if (save != null && save.Parent is Grid)
        {
            var footer = (Grid)save.Parent;
            footer.Margin = new Thickness(22, 4, 22, 7);
            foreach (var button in footer.Children.OfType<Button>())
                Button(button, button == save ? "primary" : "bare");
            save.MinHeight = save.Height = 39;
        }
        Action refresh = delegate
        {
            foreach (var item in actions.Children.OfType<Button>())
                if (First(item))
                {
                    // The host restores this dynamic brush whenever the selection changes.
                    var brush = item.Background as SolidColorBrush;
                    DawnUI.Button(item, "row");
                    if (brush != null && brush.Color.A > 0)
                        item.SetResourceReference(Control.BackgroundProperty, "Glow");
                    item.Padding = new Thickness(11, 7, 9, 7);
                    item.Margin = new Thickness(0, 0, 4, 3);
                }
            int delay = 0;
            foreach (var key in current.Children.OfType<Border>())
                if (First(key))
                {
                    key.CornerRadius = new CornerRadius(9);
                    key.SetResourceReference(Border.BackgroundProperty, "Bg");
                    key.SetResourceReference(Border.BorderBrushProperty, "Line");
                    key.BorderThickness = new Thickness(1, 1, 1, 2);
                    var row = key.Child as StackPanel;
                    if (row != null)
                        foreach (var remove in row.Children.OfType<Button>())
                            Button(remove, "bare");
                    if (edit.IsVisible && delay < 85)
                    {
                        DawnUI.Rise(key, delay);
                        delay += 28;
                    }
                }
            foreach (var quick in shortcuts.Children.OfType<Button>())
            {
                Button(quick, "soft");
                quick.Padding = new Thickness(7, 0, 7, 0);
                quick.Margin = new Thickness(0, 0, 5, 7);
            }
            if (map != null)
                map.Update(w);
        };
        // Coalesce all events of one edit, including key capture and undo.
        // Do not observe LayoutUpdated or start a polling timer.
        bool scheduled = false;
        Action queue = delegate
        {
            if (scheduled)
                return;
            scheduled = true;
            edit.Dispatcher.BeginInvoke(
                DispatcherPriority.Render,
                new Action(
                    delegate
                    {
                        scheduled = false;
                        refresh();
                    }
                )
            );
        };
        search.TextChanged += delegate
        {
            queue();
        };
        group.SelectionChanged += delegate
        {
            queue();
        };
        page.AddHandler(
            ButtonBase.ClickEvent,
            new RoutedEventHandler(
                delegate
                {
                    queue();
                }
            ),
            true
        );
        var captureOverlay = Field<FrameworkElement>(w, "captureScreen");
        if (captureOverlay != null)
            captureOverlay.IsVisibleChanged += delegate
            {
                queue();
            };
        edit.IsVisibleChanged += delegate
        {
            if (edit.IsVisible)
                queue();
        };
        edit.SetValue(RefreshProperty, queue);
        refresh();
    }

    // A single rounded selection plate travels across each segmented track.
    // Both tracks live behind the existing buttons and never intercept input.
    sealed class Rail
    {
        readonly Grid row;
        readonly Border plate;
        readonly TranslateTransform slide = new TranslateTransform();
        readonly ScaleTransform expand = new ScaleTransform();

        public Rail(Grid g, int count)
        {
            row = g;
            var tray = Surface("Well", 17);
            tray.Height = 35;
            tray.IsHitTestVisible = false;
            Grid.SetColumnSpan(tray, count);
            g.Children.Insert(0, tray);
            var track = new Canvas
            {
                Height = 35,
                IsHitTestVisible = false,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumnSpan(track, count);
            g.Children.Insert(1, track);
            plate = Surface("Bg", 14);
            plate.Height = 29;
            plate.BorderThickness = new Thickness(1);
            plate.Visibility = Visibility.Hidden;
            var transforms = new TransformGroup();
            transforms.Children.Add(expand);
            transforms.Children.Add(slide);
            plate.RenderTransform = transforms;
            Canvas.SetTop(plate, 3);
            track.Children.Add(plate);
        }

        public void Update(Button button, bool animate)
        {
            if (button == null || button.Parent != row || button.ActualWidth < 2)
            {
                plate.Visibility = Visibility.Hidden;
                return;
            }
            var x = VisualTreeHelper.GetOffset(button).X;
            var old = slide.X;
            var oldWidth = plate.ActualWidth * expand.ScaleX;
            bool moving = plate.Visibility == Visibility.Visible && oldWidth > 0;
            slide.BeginAnimation(TranslateTransform.XProperty, null);
            expand.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            slide.X = x;
            plate.Width = button.ActualWidth;
            plate.Visibility = Visibility.Visible;
            if (!animate || !DawnUI.Motion())
                return;
            var spring = new CubicEase { EasingMode = EasingMode.EaseOut };
            if (moving)
                slide.BeginAnimation(
                    TranslateTransform.XProperty,
                    new DoubleAnimation(old, x, TimeSpan.FromMilliseconds(240))
                    {
                        EasingFunction = spring,
                        FillBehavior = FillBehavior.Stop,
                    }
                );
            else
            {
                plate.Opacity = .25;
                Fade(plate, 1);
            }
            expand.BeginAnimation(
                ScaleTransform.ScaleXProperty,
                new DoubleAnimation(moving ? oldWidth / plate.Width : .86, 1, TimeSpan.FromMilliseconds(260))
                {
                    EasingFunction = new BackEase { Amplitude = .35, EasingMode = EasingMode.EaseOut },
                    FillBehavior = FillBehavior.Stop,
                }
            );
        }
    }

    static void Categories(Grid page, object model, Button[] tabs)
    {
        var top = tabs[0].Parent as Grid;
        var bottom = tabs[2].Parent as Grid;
        if (top == null || bottom == null)
            return;
        var template = ChoiceTemplate(false);
        var recommend = Field<Button>(model, "recommended");
        top.Margin = new Thickness(0, 10, 0, 5);
        bottom.Margin = new Thickness(0, 0, 0, 9);
        if (recommend != null)
        {
            Button(recommend, "primary");
            recommend.Padding = new Thickness(10, 0, 10, 0);
            recommend.MinHeight = recommend.Height = 35;
            recommend.MinWidth = 0;
        }
        for (int n = 0; n < tabs.Length; n++)
        {
            var tab = tabs[n];
            tab.Cursor = System.Windows.Input.Cursors.Hand;
            tab.FontSize = 13;
            tab.MinWidth = 0;
            tab.Margin = new Thickness(0, 3, 0, 3);
            tab.Height = 29;
            tab.MinHeight = 29;
            tab.Padding = new Thickness(5, 0, 5, 0);
            if (n == 4)
            {
                tab.Template = ChoiceTemplate(true);
                tab.Padding = new Thickness(12, 0, 12, 0);
                tab.HorizontalContentAlignment = HorizontalAlignment.Center;
            }
            else
                tab.Template = template;
        }
        // Proportional slots keep the labels centred as the window resizes.
        foreach (var track in new[] { top, bottom })
        {
            var cells = track.ColumnDefinitions;
            int count = cells.Count - 2;
            for (int i = 0; i < count; i++)
            {
                cells[i].Width = new GridLength(
                    track == bottom && i >= 3 ? 1.4
                        : track == top && (i == 2 || i == 3) ? 1.17
                        : 1,
                    GridUnitType.Star
                );
            }
            cells[count].Width = new GridLength(10);
            foreach (var button in track.Children.OfType<Button>())
            {
                int index = Grid.GetColumn(button);
                if (index == 0)
                    button.Margin = new Thickness(3, 3, 0, 3);
                if (index == count - 1)
                    button.Margin = new Thickness(0, 3, 3, 3);
            }
        }
        var first = new Rail(top, top.ColumnDefinitions.Count - 2);
        var second = new Rail(bottom, bottom.ColumnDefinitions.Count - 2);
        Action<bool> choose = delegate(bool animate)
        {
            object value = DawnUI.Field(model, "section");
            int index = value is int ? (int)value : 0;
            Button selected = index >= 0 && index < tabs.Length && index != 4 ? tabs[index] : null;
            first.Update(selected, animate);
            second.Update(selected, animate);
        };
        foreach (var tab in tabs)
            tab.Click += delegate
            {
                choose(true);
            };
        top.SizeChanged += delegate
        {
            choose(false);
        };
        bottom.SizeChanged += delegate
        {
            choose(false);
        };
        tabs[4].SizeChanged += delegate
        {
            choose(false);
        };
        page.Loaded += delegate
        {
            choose(false);
        };
        page.IsVisibleChanged += delegate
        {
            if (page.IsVisible)
                choose(false);
        };
        choose(false);
    }

    // The text block is also the host's live warning field. Collapse only the
    // exact catalogue description so conflict and repair messages reappear
    // as soon as the host changes the text, including after a rescan.
    static void HideDescription(TextBlock text, string description)
    {
        if (text == null || String.IsNullOrEmpty(description))
            return;
        var style = new Style(typeof(TextBlock), text.Style);
        var match = new DataTrigger
        {
            Binding = new Binding("Text") { RelativeSource = RelativeSource.Self },
            Value = description,
        };
        match.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
        style.Triggers.Add(match);
        text.Style = style;
    }

    static void ModIntro(Window w, StackPanel row, object model)
    {
        string[] data = Field<string[]>(model, "data");
        var desc = Field<TextBlock>(model, "desc");
        if (data == null || data.Length < 8 || desc == null)
            return;
        string intro = data[5];
        if (!String.IsNullOrWhiteSpace(data[6]))
            intro += "\n" + data[6];
        intro += "\n工坊编号  " + data[1];
        HideDescription(desc, data[5]);
        // Keep installation restrictions readable without having to hover.
        // All other background information is available from the row.
        var warnings = data[5]
            .Split('。')
            .Where(s =>
                s.Contains("二选一")
                || s.Contains("成人内容")
                || s.Contains("第三方插件")
                || s.Contains(".dll")
                || s.Contains("仅供本人")
                || s.StartsWith("只支持")
                || s.StartsWith("需要")
            );
        string warning = String.Join("。", warnings);
        var parent = desc.Parent as StackPanel;
        if (warning.Length > 0 && parent != null)
        {
            var note = new TextBlock
            {
                Text = warning,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12,
                Margin = new Thickness(0, 3, 4, 0),
                LineHeight = 18,
            };
            note.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            parent.Children.Add(note);
        }
        // The host repopulates ToolTip with diagnostic details on each scan.
        // Keep those live details available to accessibility clients.
        DawnUI.Hint(w, row, intro, "");
        ToolTipService.SetIsEnabled(row, false);
        row.SetBinding(
            AutomationProperties.HelpTextProperty,
            new Binding("ToolTip") { RelativeSource = RelativeSource.Self }
        );
    }

    static void LibraryRow(StackPanel row)
    {
        var layout = row.Children.OfType<Grid>().FirstOrDefault();
        if (layout == null)
            return;
        row.Background = Brushes.Transparent;
        layout.Margin = new Thickness(9, 11, 8, 11);
        // Soft inset on hover. The two-column tag/name pairing remains free
        // to wrap on small windows and for long workshop titles.
        var hover = Surface("Well", 14);
        hover.Opacity = 0;
        hover.IsHitTestVisible = false;
        hover.Margin = new Thickness(-9, -10, -8, -10);
        Grid.SetColumnSpan(hover, Math.Max(1, layout.ColumnDefinitions.Count));
        layout.Children.Insert(0, hover);
        layout.Background = Brushes.Transparent;
        layout.MouseEnter += delegate
        {
            Fade(hover, .68);
        };
        layout.MouseLeave += delegate
        {
            Fade(hover, 0);
        };
        foreach (var border in row.Children.OfType<Border>())
        {
            border.Margin = new Thickness(9, 0, 8, 0);
            border.Opacity = .56;
        }
        foreach (var icon in layout.Children.OfType<Border>().Where(b => b != hover))
        {
            if (icon.Child is Viewbox)
                icon.Visibility = Visibility.Collapsed;
            else
                icon.CornerRadius = new CornerRadius(13);
        }
        foreach (var details in layout.Children.OfType<StackPanel>())
        {
            details.VerticalAlignment = VerticalAlignment.Center;
            var heading = details.Children.OfType<Panel>().FirstOrDefault();
            if (heading == null)
                continue;
            foreach (var tag in heading.Children.OfType<Border>())
            {
                tag.CornerRadius = new CornerRadius(7);
                tag.SetResourceReference(Border.BackgroundProperty, "Well");
                if (tag.Child is TextBlock)
                    ((TextBlock)tag.Child).SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            }
        }
        foreach (var button in layout.Children.OfType<Button>())
        {
            string label = AutomationProperties.GetName(button) ?? "";
            bool remove = label.StartsWith("卸载", StringComparison.Ordinal) || button.Content as string == "卸载";
            Button(button, remove ? "danger" : "soft");
            button.Padding = new Thickness(11, 0, 11, 0);
        }
    }

    static void CommandBox(Border box)
    {
        var line = box.Child as Grid;
        if (line == null)
            return;
        box.CornerRadius = new CornerRadius(13);
        foreach (var b in line.Children.OfType<Button>())
            Button(b, "bare");
    }

    static void VariantHint(Window w, StackPanel row, TextBlock status, string intro)
    {
        if (status != null)
        {
            ToolTipService.SetIsEnabled(status, false);
            string last = "";
            // These two rows place conflict diagnostics in a child tooltip.
            // Keep that detail in the shared hint instead of opening two popups.
            Action update = delegate
            {
                string info = status.ToolTip as string;
                if (info != null)
                    info = info.Replace("创意工坊 3678945376", "").Trim();
                if (String.IsNullOrEmpty(info) || info == status.Text || info == intro || intro.Contains(info))
                    info = "";
                if (last == info)
                    return;
                last = info;
                DawnUI.Hint(w, row, intro, info);
            };
            row.MouseEnter += delegate
            {
                update();
            };
            row.GotKeyboardFocus += delegate
            {
                update();
            };
        }
        foreach (var button in row.Children.OfType<Grid>().SelectMany(g => g.Children.OfType<Button>()))
            ToolTipService.SetIsEnabled(button, false);
        DawnUI.Hint(w, row, intro, "");
    }

    static void LibraryRows(Window w, object model)
    {
        var rows = Field<IEnumerable<object>>(model, "modRows");
        if (rows != null)
            foreach (var item in rows)
            {
                var row = Field<StackPanel>(item, "body");
                if (row == null || row.Children.Count == 0 || !First(row))
                    continue;
                LibraryRow(row);
                ModIntro(w, row, item);
            }
        var star = Field<StackPanel>(model, "starBlock");
        if (star != null && star.Children.Count > 0 && First(star))
        {
            LibraryRow(star);
            VariantHint(
                w,
                star,
                Field<TextBlock>(model, "starNote"),
                "普通版使用普通检视背景。奶龙版包含额外的检视背景与音效。\n需要 L4N，包含第三方插件 jc_weapons.dll 和着色器 DLL。"
            );
        }
        var menu = Field<StackPanel>(model, "menuBlock");
        if (menu != null && menu.Children.Count > 0 && First(menu))
        {
            LibraryRow(menu);
            const string intro = "自动备份 5 个背景视频。静音版只保留游戏原有音乐。";
            HideDescription(Field<TextBlock>(model, "menuNote"), intro);
            VariantHint(w, menu, Field<TextBlock>(model, "menuNote"), intro + "\n工坊编号  3678945376");
        }
    }

    static void L4Page(Window w, Grid page)
    {
        var model = page.Tag;
        var tabs = Field<Button[]>(model, "subTabs");
        if (tabs == null || tabs.Length < 12 || tabs.Any(b => b == null))
            return;
        var path = page.Children.OfType<Border>().FirstOrDefault();
        if (path != null && path.Child is Grid)
        {
            path.CornerRadius = new CornerRadius(14);
            path.Height = 45;
            foreach (var b in ((Grid)path.Child).Children.OfType<Button>())
            {
                Button(b, Grid.GetColumn(b) > 3 ? "soft" : "bare");
                if (Grid.GetColumn(b) > 3)
                    b.SetResourceReference(Control.BackgroundProperty, "Bg");
            }
        }
        LibraryRows(w, model);
        DawnL4Cards.Attach(w, model, Field<StackPanel>(model, "library"));
        if (!First(tabs[0]))
            return;
        page.Margin = new Thickness(25, 0, 25, 0);
        Categories(page, model, tabs);
        var stack = Field<StackPanel>(model, "library");
        var help = Field<StackPanel>(model, "adsHelp");
        if (help != null)
            foreach (var box in help.Children.OfType<Border>())
                CommandBox(box);
        var scroll = Field<ScrollViewer>(model, "patchScroll");
        var patches = scroll == null ? null : scroll.Content as StackPanel;
        if (patches != null)
        {
            foreach (var box in patches.Children.OfType<Border>())
                CommandBox(box);
            foreach (var line in patches.Children.OfType<Grid>())
            {
                foreach (var tile in line.Children.OfType<Border>())
                    tile.CornerRadius = new CornerRadius(14);
            }
        }
        foreach (string name in new[] { "verify", "clean", "restore", "install" })
        {
            var button = Field<Button>(model, name);
            if (button == null)
                continue;
            Button(
                button,
                name == "install" ? "primary"
                    : name == "clean" ? "soft"
                    : "bare"
            );
            button.MinHeight = button.Height = name == "install" ? 37 : 34;
            button.Padding = new Thickness(name == "install" ? 14 : 8, 0, name == "install" ? 14 : 8, 0);
        }
        var status = Field<TextBlock>(model, "status");
        if (status != null)
            status.Margin = new Thickness(5, 8, 4, 8);
        // The host uses Rise for entering pages. Keep list motion local:
        // only the first few visible rows move when changing categories.
        if (stack != null)
            foreach (var button in tabs)
                button.Click += delegate
                {
                    if (!stack.IsVisible || !DawnUI.Motion())
                        return;
                    int delay = 0;
                    foreach (
                        var item in stack
                            .Children.OfType<FrameworkElement>()
                            .Where(c => c.Visibility == Visibility.Visible)
                            .Take(4)
                    )
                    {
                        DawnUI.Rise(item, delay);
                        delay += 28;
                    }
                };
    }

    public static void Apply(Window w, int page)
    {
        if (w == null || (page != 1 && page != 3))
            return;
        var pages = Field<FrameworkElement[]>(w, "pages");
        if (pages == null || pages.Length <= page)
            return;
        Grid view = pages[page] as Grid;
        if (view == null)
            return;
        if (page == 1)
            KeyPage(w, view);
        else
            L4Page(w, view);
    }
}

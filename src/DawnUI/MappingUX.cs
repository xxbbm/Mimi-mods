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

public static partial class DawnDialogs
{
    static ControlTemplate bindTemplate;

    static ControlTemplate BindingFace()
    {
        if (bindTemplate == null)
            bindTemplate = (ControlTemplate)
                XamlReader.Parse(
                    @"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
 <Grid Background='Transparent'>
  <Border Name='base' Height='30' Background='{DynamicResource Line}' CornerRadius='8' Margin='0,2,0,0'/>
  <Border Name='hover' Height='30' Margin='0,0,0,2' Background='{DynamicResource Raised}' BorderThickness='1' CornerRadius='8' BorderBrush='{DynamicResource Line}'/>
  <Border Name='wash' Margin='0,0,0,2' Height='30' Background='{DynamicResource Glow}' CornerRadius='8'/>
  <StackPanel Name='label' VerticalAlignment='Center' HorizontalAlignment='Center' Orientation='Horizontal' Margin='0,0,0,2'>
   <Path Name='plus' Data='M0 5 H10 M5 0 V10' StrokeThickness='1.35' StrokeStartLineCap='Round' StrokeEndLineCap='Round' Stroke='{TemplateBinding Foreground}' VerticalAlignment='Center' Margin='0,0,7,0' Visibility='Collapsed'/>
   <TextBlock Name='desc' Text='{TemplateBinding Content}' Foreground='{TemplateBinding Foreground}' FontWeight='{TemplateBinding FontWeight}' FontSize='13' VerticalAlignment='Center' TextTrimming='CharacterEllipsis'/>
  </StackPanel>
  <Border Name='focus' BorderThickness='1' CornerRadius='8' IsHitTestVisible='False'/>
 </Grid>
 <ControlTemplate.Triggers>
  <Trigger Property='FontWeight' Value='Normal'>
   <Setter TargetName='base' Property='Visibility' Value='Hidden'/>
   <Setter TargetName='wash' Property='Visibility' Value='Hidden'/>
   <Setter TargetName='hover' Property='Margin' Value='0'/>
   <Setter TargetName='hover' Property='BorderThickness' Value='0'/>
   <Setter TargetName='hover' Property='Background' Value='{DynamicResource Bg}'/>
   <Setter TargetName='label' Property='Margin' Value='0'/>
   <Setter TargetName='plus' Property='Visibility' Value='Visible'/>
  </Trigger>
  <MultiTrigger>
    <MultiTrigger.Conditions>
     <Condition Property='FontWeight' Value='Normal'/><Condition Property='IsHitTestVisible' Value='False'/>
    </MultiTrigger.Conditions>
    <Setter TargetName='desc' Property='Text' Value='未绑定'/>
    <Setter TargetName='plus' Property='Visibility' Value='Collapsed'/>
    <Setter TargetName='hover' Property='Background' Value='Transparent'/>
    <Setter TargetName='label' Property='Opacity' Value='.72'/>
  </MultiTrigger>
  <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='hover' Property='Background' Value='{DynamicResource Glow}'/><Setter TargetName='focus' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger>
  <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='focus' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger>
  <Trigger Property='IsPressed' Value='True'><Setter TargetName='label' Property='Opacity' Value='.65'/></Trigger>
 </ControlTemplate.Triggers>
</ControlTemplate>"
                );
        return bindTemplate;
    }

    static void ModeButton(Button b, bool reverse)
    {
        string name = b.Content.ToString();
        AutomationProperties.SetName(b, name);
        var run = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            IsHitTestVisible = false,
            VerticalAlignment = VerticalAlignment.Center,
        };
        for (int i = 0; i < 2; i++)
        {
            bool pad = reverse == (i == 0);
            if (i == 1)
            {
                var arrow = LineIcon("M1 6 H22 M17 1 L22 6 17 11", "Dim", 21, 12);
                arrow.Margin = new Thickness(15, 0, 15, 0);
                run.Children.Add(arrow);
            }
            var symbol = LineIcon(pad ? Gamepad : Keyboard, "Muted", pad ? 22 : 20, 16);
            symbol.StrokeThickness = 1.45;
            symbol.SetBinding(Shape.StrokeProperty, new Binding("Foreground") { Source = b });
            var text = new TextBlock
            {
                Text = pad ? "手柄" : "键盘 / 鼠标",
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0),
            };
            run.Children.Add(symbol);
            run.Children.Add(text);
        }
        b.Content = run;
    }

    static readonly Color[] caps =
    {
        Color.FromRgb(116, 230, 146),
        Color.FromRgb(255, 126, 114),
        Color.FromRgb(123, 190, 255),
        Color.FromRgb(255, 208, 93),
    };

    static void PadLabel(Grid cell, int i, TextBlock original)
    {
        string[] parts = original.Text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return;
        bool face = i < 4,
            dir = i >= 12;
        var strip = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            IsHitTestVisible = false,
        };
        strip.SetBinding(
            Grid.ColumnProperty,
            new Binding { Source = original, Path = new PropertyPath(Grid.ColumnProperty) }
        );
        var holder = new Grid
        {
            Width =
                face ? 28
                : dir ? 29
                : i == 8 || i == 9 ? 49
                : 34,
            Height = face ? 28 : 25,
        };
        var well = Surface("Raised", face ? 14 : 7, false);
        var cap = Surface("Well", face ? 14 : 7, true);
        cap.Margin = new Thickness(0, 0, 0, 2);
        if (face)
        {
            well.Background = new SolidColorBrush(Color.FromRgb(16, 18, 22));
            cap.Background = new LinearGradientBrush(Color.FromRgb(64, 68, 77), Color.FromRgb(35, 38, 45), 90);
            cap.BorderBrush = new SolidColorBrush(Color.FromRgb(72, 74, 82));
        }
        else
        {
            Brush(well, Border.BackgroundProperty, "Line");
            Brush(cap, Border.BackgroundProperty, "Bg");
        }
        holder.Children.Add(well);
        holder.Children.Add(cap);
        var glyph = CopyLine(
            dir ? parts.Last() : parts[0],
            face ? 14
                : dir ? 15
                : 11.6,
            "Txt",
            true
        );
        glyph.Margin = new Thickness(0, -2, 0, 0);
        glyph.FontFamily = new FontFamily(dir ? "Segoe UI Symbol" : "Segoe UI");
        glyph.FontWeight = FontWeights.Bold;
        if (face)
            glyph.Foreground = new SolidColorBrush(caps[i]);
        CenterIn(holder, glyph, 0);
        strip.Children.Add(holder);
        if (parts.Length > 1)
        {
            var desc = CopyLine(dir ? parts[0] : parts.Last(), 13, "Txt", false);
            desc.SetBinding(TextBlock.ForegroundProperty, new Binding("Foreground") { Source = original });
            desc.Margin = new Thickness(8, 0, 0, 0);
            strip.Children.Add(desc);
        }
        // Carry both the original column swap and live hardware highlight forward.
        var light = Surface("Glow", 9, false);
        light.Margin = new Thickness(5, 0, 5, 0);
        light.SetBinding(
            Grid.ColumnProperty,
            new Binding { Source = original, Path = new PropertyPath(Grid.ColumnProperty) }
        );
        var style = new Style(typeof(Border));
        style.Setters.Add(new Setter(UIElement.OpacityProperty, 0.0));
        var pressed = new DataTrigger
        {
            Binding = new Binding("Foreground") { Source = original },
            Value = original.FindResource("Accent"),
        };
        pressed.Setters.Add(new Setter(UIElement.OpacityProperty, 1.0));
        style.Triggers.Add(pressed);
        light.Style = style;
        cell.Children.Add(light);
        cell.Children.Add(strip);
        original.Opacity = 0;
    }

    static void TweakRail(Grid g)
    {
        var track = At<Border>(g, g.Children.Count - 2);
        var plate = At<Border>(g, g.Children.Count - 1);
        if (track == null || plate == null)
            return;
        Brush(track, Border.BackgroundProperty, "Raised");
        Brush(plate, Border.BackgroundProperty, "Well");
    }

    // A live, clickable diagram mirrors the four existing rows per stick.
    // It owns no profile state and never reads input or starts a timer.
    static void StickPreview(Grid list, ScrollViewer scroll, int side)
    {
        var rows = list.Children.OfType<Border>().Skip(16 + side * 4).Take(4).ToArray();
        if (rows.Length != 4)
            return;
        var card = new Border
        {
            CornerRadius = new CornerRadius(15),
            Margin = new Thickness(0, 12, 0, 0),
            Height = 174,
        };
        Brush(card, Border.BackgroundProperty, "Well");
        var grid = new Grid { Margin = new Thickness(10, 7, 10, 7) };
        card.Child = grid;
        GridCols(grid, -1, 80, -1);
        foreach (var h in new[] { 41, 78, 41 })
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(h) });
        var core = new Grid { Width = 68, Height = 68 };
        Grid.SetRow(core, 1);
        CenterIn(grid, core, 1);
        var ring = Surface("Raised", 34, true);
        core.Children.Add(ring);
        var shadow = new Ellipse
        {
            Width = 55,
            Height = 55,
            Fill = new SolidColorBrush(Color.FromRgb(18, 21, 27)),
            Margin = new Thickness(0, 3, 0, 0),
        };
        core.Children.Add(shadow);
        var stick = new Ellipse
        {
            Width = 53,
            Height = 53,
            Margin = new Thickness(0, 0, 0, 4),
            Fill = new LinearGradientBrush(Color.FromRgb(85, 90, 103), Color.FromRgb(36, 40, 49), 90),
        };
        core.Children.Add(stick);
        var rim = new Ellipse
        {
            Width = 45,
            Height = 45,
            Margin = new Thickness(0, 0, 0, 4),
            StrokeThickness = 1.3,
            StrokeDashArray = new DoubleCollection { 1.2, 2.15 },
            Stroke = new SolidColorBrush(Color.FromArgb(115, 188, 197, 211)),
        };
        core.Children.Add(rim);
        core.Children.Add(
            new Ellipse
            {
                Width = 37,
                Height = 37,
                Margin = new Thickness(0, 0, 0, 4),
                Fill = new LinearGradientBrush(Color.FromRgb(37, 42, 50), Color.FromRgb(64, 69, 79), 90),
            }
        );
        var letter = CopyLine(side == 0 ? "L" : "R", 16, "Txt", true);
        letter.Foreground = Brushes.White;
        letter.FontFamily = new FontFamily("Segoe UI");
        letter.Margin = new Thickness(0, -4, 0, 0);
        CenterIn(core, letter, 0);
        for (int j = 0; j < 4; j++)
        {
            var g = rows[j].Child as Grid;
            var key = At<Button>(g, 2);
            var source = At<TextBlock>(g, 0);
            if (key == null || source == null)
                return;
            var btn = new Button
            {
                Template = Template("Tab"),
                Padding = new Thickness(0),
                Height = 35,
                Width = 90,
                MaxWidth = 94,
                Focusable = false,
                Cursor = System.Windows.Input.Cursors.Hand,
            };
            btn.SetBinding(UIElement.IsHitTestVisibleProperty, new Binding("IsHitTestVisible") { Source = key });
            btn.SetBinding(
                AutomationProperties.NameProperty,
                new Binding { Source = key, Path = new PropertyPath(AutomationProperties.NameProperty) }
            );
            var inner = new Border
            {
                CornerRadius = new CornerRadius(9),
                BorderThickness = new Thickness(1),
                Height = 30,
                MinWidth = 72,
                MaxWidth = 90,
                Padding = new Thickness(6, 0, 6, 0),
            };
            var text = CopyLine("", 12.5, "Muted", true);
            text.TextTrimming = TextTrimming.CharacterEllipsis;
            text.HorizontalAlignment = HorizontalAlignment.Center;
            text.ClearValue(TextBlock.TextProperty);
            text.ClearValue(TextBlock.ForegroundProperty);
            var appearance = new Style(typeof(TextBlock));
            appearance.Setters.Add(new Setter(TextBlock.TextProperty, new Binding("Content") { Source = key }));
            appearance.Setters.Add(
                new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension("Accent"))
            );
            var empty = new DataTrigger
            {
                Binding = new Binding("FontWeight") { Source = key },
                Value = FontWeights.Normal,
            };
            empty.Setters.Add(new Setter(TextBlock.TextProperty, "未绑定"));
            empty.Setters.Add(new Setter(TextBlock.ForegroundProperty, new DynamicResourceExtension("Dim")));
            appearance.Triggers.Add(empty);
            text.Style = appearance;
            inner.Child = text;
            btn.Content = inner;
            var state = new Style(typeof(Border));
            state.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("Bg")));
            state.Setters.Add(new Setter(Border.BorderBrushProperty, Brushes.Transparent));
            foreach (
                var signal in new[]
                {
                    new DataTrigger
                    {
                        Binding = new Binding("Foreground") { Source = source },
                        Value = source.FindResource("Accent"),
                    },
                    new DataTrigger
                    {
                        Binding = new Binding("IsMouseOver") { Source = btn },
                        Value = true,
                    },
                }
            )
            {
                signal.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("Glow")));
                signal.Setters.Add(new Setter(Border.BorderBrushProperty, new DynamicResourceExtension("Accent")));
                state.Triggers.Add(signal);
            }
            inner.Style = state;
            btn.Click += delegate
            {
                if (key.IsHitTestVisible && key.IsEnabled)
                    key.RaiseEvent(new RoutedEventArgs(Button.ClickEvent, key));
            };
            Grid.SetRow(btn, j < 2 ? j * 2 : 1);
            CenterIn(
                grid,
                btn,
                j < 2 ? 1
                    : j == 2 ? 0
                    : 2
            );
        }
        Grid.SetColumn(card, side * 2);
        Grid.SetRow(card, 4);
        Grid.SetRowSpan(card, 4);
        list.Children.Add(card);
        Action update = delegate
        {
            card.Visibility =
                rows[0].Visibility == Visibility.Visible && scroll.ActualHeight >= 374
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        };
        scroll.SizeChanged += delegate
        {
            update();
        };
        rows[0].IsVisibleChanged += delegate
        {
            update();
        };
        update();
    }

    static void PolishPad(Grid root)
    {
        var page = At<Grid>(root, 0);
        var header = At<StackPanel>(page, 0);
        var title = At<Grid>(header, 0);
        var caption = At<TextBlock>(title, 0);
        var modes = At<Grid>(header, 1);
        var bar = At<Grid>(page, 1);
        var scroll = At<ScrollViewer>(page, 2);
        var list = scroll.Content as Grid;
        if (list == null || caption == null || modes == null || bar == null)
            return;
        page.Margin = new Thickness(23, 13, 23, 16);
        foreach (var path in title.Children.OfType<Path>())
            path.Visibility = Visibility.Collapsed;
        var padArt = new Viewbox
        {
            Child = DawnUI.DeviceGlyph(true),
            Width = 61,
            Height = 38,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(-6, 0, 0, 0),
            RenderTransformOrigin = new Point(.5, .5),
            RenderTransform = new RotateTransform(-9),
            IsHitTestVisible = false,
        };
        title.Children.Add(padArt);
        caption.Margin = new Thickness(59, 0, 0, 0);
        caption.VerticalAlignment = VerticalAlignment.Center;
        caption.FontSize = 21;
        var status = At<TextBlock>(title, 1);
        status.Margin = new Thickness(21, 0, 11, 0);
        var badge = Surface("Well", 13, false);
        badge.Height = 26;
        Under(title, badge, 0, 2);
        var led = new Ellipse
        {
            Width = 6,
            Height = 6,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(10, 0, 0, 0),
            IsHitTestVisible = false,
        };
        led.SetBinding(Shape.FillProperty, new Binding("Foreground") { Source = status });
        Grid.SetColumn(led, 2);
        title.Children.Add(led);
        var driver = At<StackPanel>(title, 3);
        driver.Margin = new Thickness(0, 0, 12, 0);
        modes.Margin = new Thickness(0, 10, 0, 8);
        TweakRail(modes);
        TweakRail(bar);
        bar.Margin = new Thickness(0, 10, 0, 8);
        for (int j = 0; j < 2; j++)
        {
            var dir = At<Button>(modes, j);
            ModeButton(dir, j != 0);
            dir.Click += delegate
            {
                Reveal(list, 5);
            };
            At<Button>(bar, j).Click += delegate
            {
                Reveal(list, 5);
            };
        }
        int i = 0;
        foreach (var item in list.Children.OfType<Border>())
        {
            var g = item.Child as Grid;
            var label = At<TextBlock>(g, 0);
            var arrow = At<TextBlock>(g, 1);
            var bind = At<Button>(g, 2);
            if (label == null || bind == null || arrow == null)
            {
                i++;
                continue;
            }
            bind.Template = BindingFace();
            bind.MaxWidth = 136;
            bind.Padding = new Thickness(0);
            bind.HorizontalAlignment = HorizontalAlignment.Stretch;
            arrow.Visibility = Visibility.Hidden;
            var flow = LineIcon("M1 6 H18 M13 1 L18 6 13 11", "Dim", 17, 12);
            flow.StrokeThickness = 1.45;
            CenterIn(g, flow, 1);
            PadLabel(g, i++, label);
            item.MouseEnter += delegate
            {
                if (!DawnUI.Motion() || !SystemParameters.ClientAreaAnimation)
                    return;
                var move = new TranslateTransform();
                flow.RenderTransform = move;
                move.BeginAnimation(TranslateTransform.XProperty, Ease(-4, 0, 200));
            };
        }
        StickPreview(list, scroll, 0);
        StickPreview(list, scroll, 1);
        var foot = At<StackPanel>(page, 3);
        var info = At<TextBlock>(foot, 0);
        info.Text = "仅在游戏位于前台时生效。请保持安装器运行，原按键仍可使用。";
        info.Margin = new Thickness(0, 8, 0, 10);
        var directions = At<TextBlock>(header, 2);
        var note = CopyLine("映射已启用。要修改按键或切换方向，请先停止映射。", 13, "Muted", false);
        note.Margin = directions.Margin;
        note.LineHeight = 21;
        header.Children.Add(note);
        var commands = At<Grid>(foot, 1);
        var save = At<Button>(commands, 2);
        save.MinWidth = 94;
        Action enabledHint = delegate
        {
            note.Visibility = save.IsEnabled ? Visibility.Collapsed : Visibility.Visible;
            directions.Visibility = save.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
        };
        save.IsEnabledChanged += delegate
        {
            enabledHint();
        };
        enabledHint();
        var overlay = At<Border>(root, 1);
        var plate = overlay == null ? null : overlay.Child as Border;
        var instructions = plate == null ? null : plate.Child as StackPanel;
        if (instructions != null && At<Path>(instructions, 0) != null)
        {
            instructions.Children[0].Visibility = Visibility.Collapsed;
            var cap = new Viewbox
            {
                Child = DawnUI.DeviceGlyph(false),
                Width = 92,
                Height = 58,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 14),
                IsHitTestVisible = false,
            };
            instructions.Children.Insert(0, cap);
            // Keep the editing context visible through the input-blocking layer.
            overlay.Background = new SolidColorBrush(Color.FromArgb(144, 17, 23, 34));
            plate.Padding = new Thickness(40, 25, 40, 29);
            plate.CornerRadius = new CornerRadius(20);
        }
    }
}

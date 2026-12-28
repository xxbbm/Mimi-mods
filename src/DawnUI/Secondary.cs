using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;

public static partial class DawnDialogs
{
    static TextBlock CopyLine(string text, double size, string ink, bool em)
    {
        var b = new TextBlock
        {
            Text = text,
            FontSize = size,
            FontWeight = em ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
        };
        Brush(b, TextBlock.ForegroundProperty, ink);
        return b;
    }

    static void GridCols(Grid grid, params double[] widths)
    {
        foreach (double w in widths)
            grid.ColumnDefinitions.Add(
                new ColumnDefinition
                {
                    Width =
                        w < 0 ? new GridLength(1, GridUnitType.Star)
                        : w == 0 ? GridLength.Auto
                        : new GridLength(w),
                }
            );
    }

    static void CenterIn(Grid g, FrameworkElement x, int col)
    {
        x.HorizontalAlignment = HorizontalAlignment.Center;
        x.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(x, col);
        g.Children.Add(x);
    }

    static ControlTemplate leaveTemplate;

    static void LeaveAction(Button b, bool keep)
    {
        if (leaveTemplate == null)
            leaveTemplate = (ControlTemplate)
                XamlReader.Parse(
                    @"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
  <Grid Background='Transparent'>
    <Border Background='{TemplateBinding Background}' CornerRadius='14'/>
    <Border Name='tint' Background='{DynamicResource Glow}' CornerRadius='14' Opacity='0'/>
    <Border Name='edge' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='14'/>
    <ContentPresenter Name='label' VerticalAlignment='Center' HorizontalAlignment='Stretch' Margin='12,12'/>
  </Grid>
  <ControlTemplate.Triggers>
    <Trigger Property='IsDefault' Value='True'><Setter TargetName='tint' Property='Opacity' Value='.68'/></Trigger>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='tint' Property='Opacity' Value='1'/><Setter TargetName='edge' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger>
    <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='edge' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger>
    <Trigger Property='IsPressed' Value='True'><Setter TargetName='label' Property='Opacity' Value='.72'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.47'/></Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>"
                );
        var text = keep ? "最小化到托盘" : "直接关闭";
        AutomationProperties.SetName(b, text);
        b.Template = leaveTemplate;
        b.Cursor = Cursors.Hand;
        b.Height = Double.NaN;
        b.MinHeight = 73;
        b.Margin = new Thickness(0, keep ? 0 : 10, 0, 0);
        b.Padding = new Thickness(0);
        Brush(b, Control.BorderBrushProperty, "Line");
        Brush(b, Control.BackgroundProperty, "Well");
        var inner = new Grid { IsHitTestVisible = false };
        GridCols(inner, 48, -1, 24);
        var disc = Surface(keep ? "Accent" : "Raised", 12, false);
        disc.Width = disc.Height = 40;
        CenterIn(inner, disc, 0);
        var symbol = LineIcon(
            keep
                ? "M3 14 L3 18 Q3 20 5 20 H19 Q21 20 21 18 V14 M12 2 V14 M7 9 L12 14 17 9"
                : "M12 2 V11 M6 5.3 A9 9 0 1 0 18 5.3",
            keep ? "Well" : "Muted",
            20,
            20
        );
        CenterIn(inner, symbol, 0);
        var lines = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(11, 0, 2, 0),
        };
        Grid.SetColumn(lines, 1);
        inner.Children.Add(lines);
        lines.Children.Add(CopyLine(text, 15.5, "Txt", true));
        var sub = CopyLine(
            keep ? "映射和按键宏继续运行，单击托盘图标可恢复。" : "停止映射和按键宏，保留已保存的配置。",
            12.6,
            "Muted",
            false
        );
        sub.TextWrapping = TextWrapping.Wrap;
        sub.LineHeight = 18;
        sub.Margin = new Thickness(0, 4, 0, 0);
        lines.Children.Add(sub);
        var mark = LineIcon(
            keep ? "M15 2 V9 Q15 11 13 11 H2 M6 7 L2 11 6 15" : "M2 1 L7 6 2 11",
            keep ? "Accent" : "Dim",
            keep ? 15 : 9,
            14
        );
        CenterIn(inner, mark, 2);
        b.Content = inner;
        b.MouseEnter += delegate
        {
            if (DawnUI.Motion() && b.IsEnabled)
            {
                var t = new TranslateTransform();
                symbol.RenderTransform = t;
                t.BeginAnimation(TranslateTransform.YProperty, Ease(keep ? -4 : 2, 0, 225));
                var u = new TranslateTransform();
                mark.RenderTransform = u;
                u.BeginAnimation(TranslateTransform.XProperty, Ease(keep ? 4 : -4, 0, 230));
            }
        };
    }

    static void PolishClose(Border frame, StackPanel layout, DockPanel head, Grid bar)
    {
        var exit = At<Button>(bar, 0);
        var tray = At<Button>(bar, 1);
        var info = At<TextBlock>(layout, 1);
        if (exit == null || tray == null || info == null || head == null)
            return;
        frame.CornerRadius = new CornerRadius(20);
        frame.Padding = new Thickness(20, 18, 20, 20);
        Brush(frame, Border.BackgroundProperty, "Bg");
        Brush(frame, Border.BorderBrushProperty, "Line");
        Actions(head);
        head.Margin = new Thickness(4, 0, 5, 16);
        var title = head.Children.OfType<TextBlock>().FirstOrDefault();
        if (title != null)
            title.FontSize = 18;
        bar.ColumnDefinitions.Clear();
        bar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        bar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetColumn(tray, 0);
        Grid.SetRow(exit, 1);
        LeaveAction(tray, true);
        LeaveAction(exit, false);
        KeyboardNavigation.SetTabIndex(tray, 0);
        KeyboardNavigation.SetTabIndex(exit, 1);
        info.Margin = new Thickness(6, 0, 0, 13);
        info.FontSize = 13;
        info.LineHeight = 20;
        Action busy = delegate
        {
            info.Visibility = exit.IsEnabled ? Visibility.Collapsed : Visibility.Visible;
        };
        busy();
        exit.IsEnabledChanged += delegate
        {
            busy();
        };
        // Leave the dialog's enter/escape routes and file-operation lock untouched.
        Reveal((Grid)tray.Content, 4);
        Reveal((Grid)exit.Content, 7);
    }

    static void PolishNotice(Border frame, Grid layout, StackPanel bar)
    {
        var title = At<TextBlock>(layout, 0);
        var body = At<ScrollViewer>(layout, 1);
        if (title == null || body == null)
            return;
        frame.CornerRadius = new CornerRadius(19);
        frame.Padding = new Thickness(21, 20, 21, 18);
        Brush(frame, Border.BackgroundProperty, "Bg");
        title.Margin = new Thickness(37, 0, 0, 0);
        title.VerticalAlignment = VerticalAlignment.Center;
        title.FontSize = 18;
        var stamp = Surface("Glow", 10, false);
        stamp.Width = stamp.Height = 28;
        stamp.HorizontalAlignment = HorizontalAlignment.Left;
        Under(layout, stamp, 0, 0);
        var icon = LineIcon("M10 1 A9 9 0 1 0 10.1 1 Z M10 9 V15 M10 5.6 v.1", "Accent", 17, 17);
        icon.Margin = new Thickness(5.5, 0, 0, 0);
        layout.Children.Add(icon);
        body.Margin = new Thickness(0, 15, 0, 15);
        var sheet = Surface("Well", 13, false);
        sheet.Margin = body.Margin;
        Under(layout, sheet, 1, 0);
        body.Padding = new Thickness(16, 13, 14, 13);
        var note = body.Content as TextBlock;
        if (note != null)
        {
            note.TextWrapping = TextWrapping.Wrap;
            note.TextTrimming = TextTrimming.None;
            note.LineHeight = 23;
        }
        foreach (var b in bar.Children.OfType<Button>())
        {
            b.MinWidth = 94;
            b.Height = 38;
        }
    }

    static void PolishSetup(Border frame, Grid layout, ScrollViewer list, StackPanel bottom)
    {
        Brush(frame, Border.BackgroundProperty, "Bg");
        Brush(frame, Border.BorderBrushProperty, "Line");
        frame.CornerRadius = new CornerRadius(18);
        if (list != null)
        {
            var paper = Surface("Well", 14, false);
            paper.Margin = list.Margin;
            Under(layout, paper, Grid.GetRow(list), Grid.GetColumn(list), Grid.GetColumnSpan(list));
            list.Padding = new Thickness(12, 8, 10, 8);
        }
        if (bottom != null)
            foreach (var grid in bottom.Children.OfType<Grid>())
            foreach (var b in grid.Children.OfType<Button>())
                b.MinHeight = 36;
    }
}

using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

internal static class MacroPolish
{
    static T Child<T>(Panel parent, int index)
        where T : FrameworkElement
    {
        return parent != null && parent.Children.Count > index ? parent.Children[index] as T : null;
    }

    static Border Plane(Grid host, int row, int count, Thickness margin, string color, double radius)
    {
        var plane = new Border
        {
            Margin = margin,
            CornerRadius = new CornerRadius(radius),
            IsHitTestVisible = false,
        };
        plane.SetResourceReference(Border.BackgroundProperty, color);
        Grid.SetRow(plane, row);
        Grid.SetRowSpan(plane, count);
        Panel.SetZIndex(plane, -4);
        host.Children.Add(plane);
        return plane;
    }

    static void Tint(Control c, string fill, string ink = null)
    {
        if (c == null)
            return;
        c.SetResourceReference(Control.BackgroundProperty, fill);
        if (ink != null)
            c.SetResourceReference(Control.ForegroundProperty, ink);
    }

    // A content template follows Caption() without replacing the string, automation
    // name or input surface. Keep long chords on one line in narrow windows.
    sealed class KeyLegend : IValueConverter
    {
        static TextBlock Label(string s, string ink)
        {
            var t = new TextBlock
            {
                Text = s,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            t.SetResourceReference(TextBlock.ForegroundProperty, ink);
            return t;
        }

        public object Convert(object value, Type type, object param, CultureInfo culture)
        {
            string text = value as string ?? "";
            bool panic = text.StartsWith("F12  ", StringComparison.Ordinal);
            var line = new StackPanel { Orientation = Orientation.Horizontal, IsHitTestVisible = false };
            foreach (var key in (panic ? "F12" : text).Split(new[] { " + " }, StringSplitOptions.None))
            {
                if (line.Children.Count > 0)
                    line.Children.Add(Label("  +  ", "Dim"));
                var cap = new Border
                {
                    CornerRadius = new CornerRadius(5),
                    BorderThickness = new Thickness(1, 1, 1, 2),
                    Padding = new Thickness(7, 0, 7, 0),
                    MinWidth = 26,
                    Height = 23,
                    Child = Label(key, panic ? "Bad" : "Txt"),
                };
                cap.SetResourceReference(Border.BackgroundProperty, "Well");
                cap.SetResourceReference(Border.BorderBrushProperty, "Line");
                line.Children.Add(cap);
            }
            if (panic)
                line.Children.Add(Label("  " + text.Substring(5), "Bad"));
            return new Viewbox { StretchDirection = StretchDirection.DownOnly, Child = line };
        }

        public object ConvertBack(object value, Type type, object param, CultureInfo culture)
        {
            return Binding.DoNothing;
        }
    }

    static void Key(Button button)
    {
        if (button == null)
            return;
        Tint(button, "Raised");
        var factory = new FrameworkElementFactory(typeof(ContentPresenter));
        factory.SetBinding(
            ContentPresenter.ContentProperty,
            new Binding(".") { Converter = new KeyLegend(), Mode = BindingMode.OneWay }
        );
        button.ContentTemplate = new DataTemplate { VisualTree = factory };
    }

    internal static void Finish(Grid root)
    {
        var sheet = Child<Grid>(root, 0);
        var header = Child<Grid>(sheet, 0);
        var editor = Child<Grid>(Child<Grid>(sheet, 2), 2);
        var settings = Child<StackPanel>(editor, 0);
        var bottom = Child<Grid>(sheet, 4);
        if (header == null || settings == null || bottom == null)
            return;
        Plane(sheet, 0, 1, new Thickness(0), "Well", 0);
        Plane(sheet, 4, 1, new Thickness(0), "Well", 0);
        var badge = Plane(header, 0, 1, new Thickness(0, 0, 12, 0), "Glow", 12);
        badge.Height = badge.Width = 38;
        var mark = Child<FrameworkElement>(header, 0);
        if (mark != null)
            mark.Margin = new Thickness(7, 0, 18, 0);
        Key(Child<Button>(header, 4));
        Tint(Child<Button>(bottom, 2), "Raised");

        editor.Margin = new Thickness(23, 20, 22, 18);
        Plane(editor, 0, 1, new Thickness(-13, -10, -12, 2), "Well", 16);
        Plane(editor, 2, 3, new Thickness(-13, 7, -12, -8), "Well", 16);
        var divider = Child<Border>(editor, 1);
        if (divider != null)
            divider.Opacity = 0;
        var name = Child<Grid>(settings, 0);
        var title = Child<TextBox>(name, 0);
        if (title != null)
        {
            title.FontSize = 15;
            title.FontWeight = FontWeights.SemiBold;
            Tint(title, "Bg");
        }
        Tint(Child<Button>(name, 1), "Raised", "Muted");
        Tint(Child<Button>(name, 2), "Well", "Bad");
        var keys = Child<Grid>(settings, 1);
        if (keys != null)
            keys.Margin = new Thickness(0, 9, 0, 10);
        Key(Child<Button>(Child<StackPanel>(keys, 0), 1));
        Tint(Child<ComboBox>(Child<StackPanel>(keys, 1), 1), "Raised");
        var tools = Child<Grid>(editor, 2);
        if (tools != null)
            tools.Margin = new Thickness(0, 7, 0, 0);
        var heading = Child<TextBlock>(tools, 0);
        if (heading != null)
            heading.FontSize = 15;
        var record = Child<Button>(tools, 1);
        Tint(record, "Raised", "Bad");
        if (record != null)
            record.FontWeight = FontWeights.SemiBold;
        Tint(Child<Button>(tools, 2), "Raised");
        Tint(Child<Button>(tools, 3), "Raised");
        Tint(Child<Button>(Child<Grid>(editor, 4), 1), "Glow", "Accent");
    }
}

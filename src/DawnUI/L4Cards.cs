using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

public static class DawnL4Cards
{
    static readonly DependencyProperty Decorated = DependencyProperty.RegisterAttached(
        "L4Decorated",
        typeof(bool),
        typeof(DawnL4Cards),
        new PropertyMetadata(false)
    );

    static T F<T>(object host, string name)
        where T : class
    {
        return DawnUI.Field(host, name) as T;
    }

    // The model owns each row and its Visibility. Only lay out visible rows:
    // no placeholders for filtered items, and no rearrangement on each click.
    static readonly DependencyProperty Slot = DependencyProperty.RegisterAttached(
        "Ordinal",
        typeof(TextBlock),
        typeof(DawnL4Cards)
    );

    static void Position(UIElement item, int n)
    {
        var number = item.GetValue(Slot) as TextBlock;
        if (number == null)
            return;
        string next = n.ToString("00");
        if (number.Text != next)
            number.Text = next;
    }

    sealed class Shelf : Panel
    {
        int columns;
        public StackPanel star,
            menu;

        public void Refresh()
        {
            InvalidateMeasure();
        }

        readonly List<double> heights = new List<double>();

        protected override Size MeasureOverride(Size available)
        {
            double width = Double.IsInfinity(available.Width) ? 900 : available.Width;
            columns =
                width >= 786 ? 3
                : width >= 522 ? 2
                : 1;
            int n = 0;
            heights.Clear();
            int index = 0;
            if (star != null && star.Visibility == Visibility.Visible)
                Position(star, ++index);
            if (menu != null && menu.Visibility == Visibility.Visible)
                Position(menu, ++index);
            foreach (UIElement child in InternalChildren)
            {
                if (child.Visibility == Visibility.Collapsed)
                    continue;
                Position(child, ++index);
                int k = n % columns;
                double col = Math.Round((k + 1) * width / columns) - Math.Round(k * width / columns);
                // Horizontal StackPanel lets its only visible child fill the
                // line height. Constrain that child's width to retain wrapping.
                var body = (StackPanel)child;
                var inset = (Border)body.Children[0];
                double target = Math.Max(0, col - body.Margin.Left - body.Margin.Right);
                if (inset.Width != target)
                    inset.Width = target;
                child.Measure(new Size(col, double.PositiveInfinity));
                if (n % columns == 0)
                    heights.Add(0);
                int row = n++ / columns;
                heights[row] = Math.Max(heights[row], child.DesiredSize.Height);
            }
            return new Size(width, heights.Sum());
        }

        protected override Size ArrangeOverride(Size final)
        {
            int n = 0;
            double top = 0;
            foreach (UIElement child in InternalChildren)
            {
                if (child.Visibility == Visibility.Collapsed)
                    continue;
                int row = n / columns,
                    col = n % columns;
                if (row >= heights.Count)
                    break;
                double x = Math.Round(col * final.Width / columns);
                double right = Math.Round((col + 1) * final.Width / columns);
                child.Arrange(new Rect(x, top, Math.Max(0, right - x), heights[row]));
                if (++n % columns == 0)
                    top += heights[row];
            }
            return final;
        }
    }

    static void Controls(Grid grid, bool wide)
    {
        foreach (var b in grid.Children.OfType<Button>())
        {
            b.SetResourceReference(Control.BackgroundProperty, "Bg");
            b.MinWidth = wide ? 62 : 50;
            b.MinHeight = 0;
            b.Height = 32;
            b.Padding = new Thickness(wide ? 12 : 10, 0, wide ? 12 : 10, 0);
            b.FontSize = 13;
        }
    }

    static void Surface(StackPanel row, Grid grid, bool wide)
    {
        row.Margin = new Thickness(6);
        if (!wide)
            row.Orientation = Orientation.Horizontal;
        foreach (var rule in row.Children.OfType<Border>())
            rule.Visibility = Visibility.Collapsed;
        foreach (var item in grid.Children.OfType<Border>())
        {
            if (item.IsHitTestVisible)
                item.Visibility = Visibility.Collapsed;
            else
            {
                item.SetResourceReference(Border.BackgroundProperty, "Hover");
                item.Margin = new Thickness(-17, -10, -14, -10);
                item.CornerRadius = new CornerRadius(17);
            }
        }
        grid.Margin = new Thickness(17, 10, 14, 10);
        grid.MinHeight = 56;
        var inset = new Border { CornerRadius = new CornerRadius(17) };
        inset.SetResourceReference(Border.BackgroundProperty, "DawnPaper");
        row.Children.Remove(grid);
        inset.Child = grid;
        row.Children.Insert(0, inset);
        Controls(grid, wide);
        var index = DawnUI.Ordinal(1);
        index.HorizontalAlignment = HorizontalAlignment.Left;
        index.Width = 26;
        ((TextBlock)index.Child).FontSize = 13;
        Grid.SetColumnSpan(index, grid.ColumnDefinitions.Count);
        grid.Children.Add(index);
        row.SetValue(Slot, index.Child);
        new DawnUI.Tilt(
            row,
            grid,
            grid.Children.OfType<StackPanel>().FirstOrDefault(x => Grid.GetColumn(x) <= 1),
            new Thickness(-17, -10, -14, -10)
        );
        foreach (var words in grid.Children.OfType<StackPanel>().Where(x => Grid.GetColumn(x) <= 1))
        {
            var m = words.Margin;
            words.Margin = new Thickness(39, m.Top, m.Right, m.Bottom);
        }
    }

    static void Variant(StackPanel row)
    {
        if (row == null || (bool)row.GetValue(Decorated))
            return;
        var grid = row.Children.OfType<Grid>().FirstOrDefault();
        if (grid == null)
            return;
        Surface(row, grid, true);
        foreach (var info in grid.Children.OfType<StackPanel>())
        {
            foreach (var line in info.Children.OfType<StackPanel>())
            foreach (var badge in line.Children.OfType<Border>())
                badge.Visibility = Visibility.Collapsed;
        }
        row.SetValue(Decorated, true);
    }

    static void StyleCard(Window w, object model, StackPanel row, Grid grid)
    {
        var data = F<string[]>(model, "data");
        var status = F<TextBlock>(model, "label");
        var desc = F<TextBlock>(model, "desc");
        if (data == null || data.Length < 8 || status == null || desc == null)
            return;
        var words = desc.Parent as StackPanel;
        if (words == null)
            return;
        var heading = words.Children.OfType<DockPanel>().FirstOrDefault();
        if (heading != null)
        {
            foreach (var badge in heading.Children.OfType<Border>())
                badge.Visibility = Visibility.Collapsed;
            foreach (var title in heading.Children.OfType<TextBlock>())
            {
                title.FontSize = 15;
                title.FontWeight = FontWeights.SemiBold;
                title.TextWrapping = TextWrapping.Wrap;
                title.LineHeight = 21;
            }
        }
        // The status slot normally shows a file size. Preserve live state and
        // warnings while moving size and weapon slot into the existing hint.
        var style = new Style(typeof(TextBlock), status.Style);
        var trigger = new DataTrigger
        {
            Binding = new Binding("Text") { RelativeSource = RelativeSource.Self },
            Value = data[7],
        };
        trigger.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
        style.Triggers.Add(trigger);
        status.Style = style;
        status.Margin = new Thickness(0, 3, 0, 0);
        grid.Children.Remove(status);
        words.Children.Insert(Math.Min(1, words.Children.Count), status);
        words.Margin = new Thickness(39, 0, 10, 0);
        var add = F<Button>(model, "add");
        var remove = F<Button>(model, "remove");
        // When a file is missing Repair and Remove both appear. Stack the
        // original controls so that the title never loses another column.
        if (add != null && remove != null)
        {
            var actions = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            grid.Children.Remove(add);
            grid.Children.Remove(remove);
            Grid.SetColumn(actions, 2);
            Grid.SetColumnSpan(actions, 2);
            add.Margin = remove.Margin = new Thickness(0, 1, 0, 1);
            actions.Children.Add(add);
            actions.Children.Add(remove);
            grid.Children.Add(actions);
        }
        DawnUI.Hint(
            w,
            row,
            data[5] + (String.IsNullOrWhiteSpace(data[6]) ? "" : "\n" + data[6]),
            data[3] + "    ·    " + data[7] + "    ·    工坊 " + data[1]
        );
    }

    public static void Attach(Window w, object model, StackPanel library)
    {
        if (w == null || model == null || library == null)
            return;
        var entries = F<IEnumerable<object>>(model, "modRows");
        if (entries == null)
            return;
        var shelf = library.Children.OfType<Shelf>().FirstOrDefault();
        Variant(F<StackPanel>(model, "starBlock"));
        Variant(F<StackPanel>(model, "menuBlock"));
        foreach (var item in entries)
        {
            var row = F<StackPanel>(item, "body");
            if (row == null || row.Parent != library || (bool)row.GetValue(Decorated))
                continue;
            var grid = row.Children.OfType<Grid>().FirstOrDefault();
            if (grid == null)
                continue;
            if (shelf == null)
            {
                shelf = new Shelf
                {
                    star = F<StackPanel>(model, "starBlock"),
                    menu = F<StackPanel>(model, "menuBlock"),
                };
                var group = shelf;
                if (group.star != null)
                    group.star.IsVisibleChanged += delegate
                    {
                        group.Refresh();
                    };
                if (group.menu != null)
                    group.menu.IsVisibleChanged += delegate
                    {
                        group.Refresh();
                    };
                library.Children.Insert(library.Children.IndexOf(row), shelf);
                library.Margin = new Thickness(-6, 0, -6, 0);
            }
            Surface(row, grid, false);
            StyleCard(w, item, row, grid);
            library.Children.Remove(row);
            shelf.Children.Add(row);
            row.SetValue(Decorated, true);
        }
    }
}

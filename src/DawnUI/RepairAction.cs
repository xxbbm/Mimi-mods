using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using R = GameBarRepair.Result;

public static partial class DawnDialogs
{
    const string FixName = "修复 Game Bar 弹窗";
    const string FixHelp = "若提示「获取打开此 ms-gamebar 链接的应用」，\n点此修复，无需安装 Xbox Game Bar。";
    const string FixScope = "仅对本机当前账户生效，可撤销。";
    const string Wrench =
        "M21 4.5 A6 6 0 0 1 13.4 12 L6 19.5 A2.5 2.5 0 0 1 2.5 16 L10 8.5 A6 6 0 0 1 17.5 1 L14 4.5 14.5 7.5 17.5 8 Z";

    static TextBlock Wrapped(string message, double size, string color)
    {
        var t = CopyLine(message, size, color, false);
        t.TextWrapping = TextWrapping.Wrap;
        t.LineHeight = Math.Ceiling(size * 1.55);
        return t;
    }

    static ToolTip FixTip(Button b)
    {
        var inside = new StackPanel { Width = 316 };
        var heading = CopyLine("启用虚拟手柄时弹窗？", 14, "Bg", true);
        var hint = Wrapped(FixHelp, 13, "Bg");
        hint.Margin = new Thickness(0, 6, 0, 9);
        var separator = Surface("Bg", 0, false);
        separator.Height = 1;
        separator.Opacity = .17;
        var scope = Wrapped(FixScope, 12, "Bg");
        scope.Opacity = .81;
        scope.Margin = new Thickness(0, 7, 0, 0);
        inside.Children.Add(heading);
        inside.Children.Add(hint);
        inside.Children.Add(separator);
        inside.Children.Add(scope);
        var box = Surface("Txt", 13, false);
        box.Padding = new Thickness(16, 13, 16, 11);
        box.Child = inside;
        var tip = new ToolTip
        {
            Content = box,
            Placement = PlacementMode.Bottom,
            PlacementTarget = b,
            HorizontalOffset = 0,
            VerticalOffset = 7,
            HasDropShadow = false,
            Focusable = false,
            FontFamily = b.FontFamily,
            UseLayoutRounding = true,
        };
        tip.Template = (ControlTemplate)
            XamlReader.Parse(
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ToolTip'><ContentPresenter Content='{TemplateBinding Content}'/></ControlTemplate>"
            );
        tip.Opened += delegate
        {
            Reveal(inside, 3);
        };
        return tip;
    }

    static void InstallRepair(Grid root)
    {
        var page = At<Grid>(root, 0);
        var header = At<StackPanel>(page, 0);
        var title = At<Grid>(header, 0);
        if (title == null || title.ColumnDefinitions.Count != 4)
            return;
        bool contrast = SystemParameters.HighContrast;
        var action = new Button
        {
            Height = 31,
            Margin = new Thickness(12, 0, 0, 0),
            Padding = new Thickness(12, 0, 12, 0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 13,
            Focusable = true,
        };
        AutomationProperties.SetName(action, FixName);
        AutomationProperties.SetHelpText(action, "启用虚拟手柄时弹窗？" + FixHelp + FixScope);
        var face = new StackPanel { Orientation = Orientation.Horizontal, IsHitTestVisible = false };
        var wrench = LineIcon(Wrench, "Accent", 15, 15);
        wrench.Margin = new Thickness(0, 0, 7, 0);
        wrench.StrokeThickness = 1.55;
        var caption = CopyLine(FixName, 13, "Accent", true);
        face.Children.Add(wrench);
        face.Children.Add(caption);
        action.Content = face;
        if (!contrast)
        {
            ActionButton(action, "soft");
            action.ToolTip = FixTip(action);
        }
        else
        {
            action.Content = caption.Text;
            action.ToolTip = FixHelp + FixScope;
        }
        ToolTipService.SetInitialShowDelay(action, 310);
        ToolTipService.SetShowDuration(action, 21000);
        title.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(action, 4);
        title.Children.Add(action);
        Action resize = delegate
        {
            bool shortTitle = title.ActualWidth < 695;
            caption.Text = shortTitle ? "修复弹窗" : FixName;
            if (contrast)
                action.Content = caption.Text;
        };
        title.SizeChanged += delegate
        {
            resize();
        };
        resize();
        // Only a click below can reach the OS check. All hover, page entry
        // and mapping operations are independent of that check.
        var result = Surface("Well", 15, true);
        result.Width = 340;
        result.HorizontalAlignment = HorizontalAlignment.Right;
        result.VerticalAlignment = VerticalAlignment.Top;
        result.Padding = new Thickness(15, 14, 15, 13);
        result.IsHitTestVisible = true;
        result.Visibility = Visibility.Collapsed;
        result.Margin = new Thickness(0, 59, 23, 0);
        var body = new StackPanel();
        result.Child = body;
        var heading = CopyLine("", 15, "Txt", true);
        var message = Wrapped("", 13, "Muted");
        message.Margin = new Thickness(0, 6, 0, 12);
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        var undo = new Button
        {
            Content = "撤销修复",
            MinWidth = 87,
            Height = 31,
            Margin = new Thickness(0, 0, 6, 0),
            Padding = new Thickness(10, 0, 10, 0),
        };
        var done = new Button
        {
            Content = "知道了",
            MinWidth = 80,
            Height = 31,
            Padding = new Thickness(10, 0, 10, 0),
        };
        foreach (var b in new[] { undo, done })
        {
            b.FontSize = 13;
            b.HorizontalContentAlignment = HorizontalAlignment.Center;
            b.VerticalContentAlignment = VerticalAlignment.Center;
            AutomationProperties.SetName(b, b.Content.ToString());
            row.Children.Add(b);
        }
        if (contrast)
        {
            result.Background = SystemColors.WindowBrush;
            result.BorderBrush = SystemColors.WindowTextBrush;
            heading.Foreground = message.Foreground = SystemColors.WindowTextBrush;
        }
        else
        {
            ActionButton(undo, "bare");
            Brush(undo, Control.ForegroundProperty, "Muted");
            ActionButton(done, "primary");
            result.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Color.FromRgb(13, 22, 39),
                BlurRadius = 18,
                ShadowDepth = 4,
                Direction = 270,
                Opacity = .18,
            };
        }
        body.Children.Add(heading);
        body.Children.Add(message);
        body.Children.Add(row);
        root.Children.Add(result);
        Panel.SetZIndex(result, 2);
        var capture = At<Border>(root, 1);
        if (capture != null)
            Panel.SetZIndex(capture, 3);
        Action dismiss = delegate
        {
            result.Visibility = Visibility.Collapsed;
        };
        done.Click += delegate
        {
            dismiss();
            action.Focus();
        };
        root.PreviewMouseDown += delegate
        {
            if (result.IsVisible && !result.IsMouseOver && !action.IsMouseOver)
                dismiss();
        };
        var owner = Window.GetWindow(root);
        if (owner != null)
            owner.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (result.IsVisible && e.Key == Key.Escape)
                {
                    e.Handled = true;
                    dismiss();
                    action.Focus();
                }
            };
        bool running = false;
        Action<R, bool> show = (value, remove) =>
        {
            running = false;
            if (!root.IsLoaded)
                return;
            action.IsEnabled = true;
            ToolTipService.SetIsEnabled(action, true);
            bool own = value == R.Applied || value == R.Already;
            undo.Visibility = own ? Visibility.Visible : Visibility.Collapsed;
            if (!contrast)
                Brush(heading, TextBlock.ForegroundProperty, own ? "Good" : "Txt");
            switch (value)
            {
                case R.Applied:
                    heading.Text = "已修复 Game Bar 弹窗";
                    message.Text = "修复已在当前账户生效。如果之前的提示还在，关闭它后重新启用手柄映射即可。";
                    break;
                case R.Already:
                    heading.Text = "本机已修复";
                    message.Text = "当前账户已启用修复，无需重复操作。如果以后装回 Xbox Game Bar，可在这里撤销。";
                    break;
                case R.Restored:
                    heading.Text = "已撤销修复";
                    message.Text = "已移除本工具添加的设置。再次连接手柄时，Windows 可能重新提示选择应用。";
                    break;
                case R.Missing:
                    heading.Text = "没有可撤销的修复";
                    message.Text = "本机当前账户未启用此修复。";
                    break;
                case R.Installed:
                    heading.Text = "已安装 Xbox Game Bar";
                    message.Text = "已保留原设置。如果仍然弹窗，可在 Windows 的应用设置里修复 Xbox Game Bar。";
                    break;
                case R.Occupied:
                    heading.Text = "已保留现有设置";
                    message.Text = "本机已有其他 ms-gamebar 链接设置。为避免影响其他应用，没有覆盖或删除它。";
                    break;
                case R.Denied:
                    heading.Text = "当前账户没有修改权限";
                    message.Text = "请联系这台电脑的管理员。仍可照常使用手柄映射。";
                    break;
                case R.Unavailable:
                    heading.Text = "暂时无法修复";
                    message.Text = "无法确认本机的 Game Bar 或系统组件状态，已跳过修改。";
                    break;
                default:
                    heading.Text = remove ? "撤销未完成" : "修复未完成";
                    message.Text = "请稍后再试。手柄映射和按键配置不受影响。";
                    break;
            }
            AutomationProperties.SetName(result, heading.Text + "。" + message.Text);
            result.Visibility = Visibility.Visible;
            if (!contrast)
                Reveal(result, 5);
            if (root.IsKeyboardFocusWithin)
                done.Focus();
        };
        var ui = root.Dispatcher;
        Action<bool> handle = remove =>
        {
            if (running)
                return;
            running = true;
            action.IsEnabled = false;
            dismiss();
            ToolTipService.SetIsEnabled(action, false);
            Task.Run(
                delegate
                {
                    R value = R.Failure;
                    try
                    {
                        value = GameBarRepair.Run(remove);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Trace.WriteLine("Game Bar: " + ex.Message);
                    }
                    if (!ui.HasShutdownStarted && !ui.HasShutdownFinished)
                        ui.BeginInvoke(
                            new Action(
                                delegate
                                {
                                    show(value, remove);
                                }
                            )
                        );
                }
            );
        };
        action.Click += delegate
        {
            handle(false);
        };
        undo.Click += delegate
        {
            handle(true);
        };
    }
}

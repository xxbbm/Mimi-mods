using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

internal partial class Studio
{
    // Invoked by the main window's X only. The owner's Closing and Closed handlers
    // keep responsibility for unsaved changes, preference writes and pad cleanup.
    internal sealed class ExitPrompt
    {
        readonly Studio owner;
        readonly Window dialog;
        readonly Button exit;
        readonly TextBlock explanation;
        bool minimize;

        internal static void Show(Studio window)
        {
            if (!window.IsVisible)
                return;
            foreach (Window other in window.OwnedWindows)
                if (other.IsVisible)
                    return;
            var prompt = new ExitPrompt(window);
            var poll = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            poll.Tick += prompt.CheckBusy;
            prompt.CheckBusy(null, EventArgs.Empty);
            if (!prompt.exit.IsEnabled)
                poll.Start();
            bool? leave;
            try
            {
                leave = prompt.dialog.ShowDialog();
            }
            finally
            {
                poll.Stop();
                poll.Tick -= prompt.CheckBusy;
            }
            if (!window.IsVisible)
                return;
            if (prompt.minimize)
                window.WindowState = WindowState.Minimized;
            else if (leave == true)
                window.Close();
        }

        ExitPrompt(Studio window)
        {
            owner = window;
            dialog = new Window
            {
                Title = "关闭模组安装器",
                Owner = owner,
                ShowInTaskbar = false,
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Width = Math.Min(456, Math.Max(364, owner.ActualWidth - 36)),
                SizeToContent = SizeToContent.Height,
                FontFamily = owner.FontFamily,
                FontSize = 13,
                UseLayoutRounding = true,
            };
            dialog.SetResourceReference(Window.BackgroundProperty, "Bg");
            dialog.PreviewKeyDown += OnKey;
            var layout = new StackPanel();
            var border = Studio.Box(layout, "Bg", 0, true);
            border.Padding = new Thickness(24, 18, 24, 22);
            dialog.Content = border;

            var header = new DockPanel();
            var cancel = Studio.Btn("", Cancel, "Chrome", "close", "取消", 14);
            cancel.Width = 32;
            cancel.Height = 32;
            cancel.Margin = new Thickness(0, 0, -7, 0);
            DockPanel.SetDock(cancel, Dock.Right);
            header.Children.Add(cancel);
            var title = Studio.T("关闭模组安装器？", 19, "Txt", true);
            title.VerticalAlignment = VerticalAlignment.Center;
            header.Children.Add(title);
            layout.Children.Add(header);

            explanation = Studio.T("", 14, "Muted");
            explanation.TextWrapping = TextWrapping.Wrap;
            explanation.TextTrimming = TextTrimming.None;
            explanation.LineHeight = 23;
            explanation.Margin = new Thickness(0, 10, 0, 22);
            layout.Children.Add(explanation);

            var bar = new Grid();
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4, GridUnitType.Star) });
            bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(5, GridUnitType.Star) });
            exit = Studio.Btn("直接关闭", Quit, "Soft");
            exit.Margin = new Thickness(0, 0, 6, 0);
            var keep = Studio.Btn("最小化到任务栏", Keep, "Primary", "min", null, 15);
            keep.Margin = new Thickness(6, 0, 0, 0);
            keep.IsDefault = true;
            exit.Height = keep.Height = 40;
            Grid.SetColumn(keep, 1);
            bar.Children.Add(exit);
            bar.Children.Add(keep);
            layout.Children.Add(bar);
            Curve.Move(layout, 0, 8, 0, 255);
            Curve.Fade(layout, .22, 1, 225);
            Curve.HoverButton(exit);
            Curve.HoverButton(keep);
        }

        void CheckBusy(object sender, EventArgs args)
        {
            bool locked = owner.busy || owner.turning;
            exit.IsEnabled = !locked;
            explanation.Text = locked
                ? "正在处理文件，请稍后再关闭安装器。\n你可以先最小化到任务栏，当前操作会继续。"
                : "最小化后，已启用的手柄映射会继续在游戏内生效。\n直接关闭会停止映射，已保存的设置会保留。";
            if (!locked && sender != null)
                ((DispatcherTimer)sender).Stop();
        }

        void Quit()
        {
            if (owner.busy || owner.turning)
            {
                CheckBusy(null, EventArgs.Empty);
                return;
            }
            dialog.DialogResult = true;
        }

        void Keep()
        {
            minimize = true;
            dialog.Close();
        }

        void Cancel()
        {
            dialog.Close();
        }

        void OnKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Cancel();
            }
        }
    }
}

using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Icon = System.Drawing.Icon;

internal partial class Studio
{
    // Only the main window owns the notification icon. Hiding never tears down a mapping.
    internal sealed class TrayHost
    {
        const string WakeName = @"Local\MMSJDY_Backrooms_Offline_v4_Restore";
        static TrayHost main;
        readonly Studio owner;
        readonly string signalName;
        EventWaitHandle signal;
        RegisteredWaitHandle registration;
        Forms.NotifyIcon icon;
        Icon glyph;
        Forms.ContextMenu menu;
        Forms.MenuItem open,
            exit;
        bool hidden,
            wasTaskbar,
            disposed,
            working;
        WindowState previous = WindowState.Normal;

        internal static Icon WindowIcon(string ignored)
        {
            return ReadIcon(32);
        }

        static Icon ReadIcon(int px)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("MMSJDY.AppIcon"))
            using (var image = new Icon(stream, px, px))
                return (Icon)image.Clone();
        }

        internal static void Header(System.Windows.Controls.DockPanel row, Studio w)
        {
            var image = new System.Windows.Controls.Image
            {
                Source = w.Icon,
                Width = 30,
                Height = 30,
                IsHitTestVisible = false,
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            System.Windows.Media.RenderOptions.SetBitmapScalingMode(
                image,
                System.Windows.Media.BitmapScalingMode.HighQuality
            );
            row.Children.Add(image);
        }

        internal static void Attach(Studio w)
        {
            Studio.shapes["sendTray"] = "M4 14V19H20V14 M12 3V14 M7 9L12 14L17 9";
            main = new TrayHost(w);
        }

        TrayHost(Studio w)
        {
            owner = w;
            if (w.WindowState == WindowState.Maximized)
                previous = WindowState.Maximized;
            w.Closed += Closed;
            w.StateChanged += State;
            signalName =
                WakeName + (owner.testing ? "_Test_" + System.Diagnostics.Process.GetCurrentProcess().Id : "");
            try
            {
                signal = new EventWaitHandle(false, EventResetMode.AutoReset, signalName);
                registration = ThreadPool.RegisterWaitForSingleObject(
                    signal,
                    Signalled,
                    null,
                    Timeout.Infinite,
                    false
                );
            }
            catch (UnauthorizedAccessException) { }
            catch (WaitHandleCannotBeOpenedException) { }
        }

        internal static bool Signal(string name)
        {
            try
            {
                using (var e = EventWaitHandle.OpenExisting(name))
                    return e.Set();
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        internal static void WakeExisting()
        {
            if (!Signal(WakeName))
                MessageBox.Show(
                    "安装器已经在运行。请在右下角系统托盘中单击双 M 图标，或切回已打开的窗口。",
                    "Mimi-mods 模组安装器"
                );
        }

        void Signalled(object state, bool timeout)
        {
            if (!timeout && !owner.Dispatcher.HasShutdownStarted)
                owner.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(Restore));
        }

        internal static void Keep(Studio w)
        {
            var host = main;
            if (host != null && host.owner == w)
                host.Park();
            else
                w.WindowState = WindowState.Minimized;
        }

        void State(object sender, EventArgs args)
        {
            if (disposed || working)
                return;
            if (owner.WindowState == WindowState.Minimized)
                owner.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(CheckMinimize));
            else if (!hidden)
                previous = owner.WindowState;
        }

        void CheckMinimize()
        {
            if (!disposed && owner.WindowState == WindowState.Minimized && owner.IsVisible && !hidden)
                Park();
        }

        Window Dialog()
        {
            foreach (Window child in owner.OwnedWindows)
                if (child.IsVisible)
                    return child;
            return null;
        }

        void CreateIcon()
        {
            if (icon != null)
                return;
            glyph = ReadIcon(Math.Max(16, Forms.SystemInformation.SmallIconSize.Width));
            menu = new Forms.ContextMenu();
            open = menu.MenuItems.Add("打开安装器", OpenClicked);
            open.DefaultItem = true;
            menu.MenuItems.Add("-");
            exit = menu.MenuItems.Add("退出安装器", ExitClicked);
            menu.Popup += MenuPopup;
            icon = new Forms.NotifyIcon
            {
                Icon = glyph,
                Text = "Mimi-mods 模组安装器 · 单击打开，右键查看菜单",
                ContextMenu = menu,
            };
            icon.MouseClick += IconClicked;
        }

        void MenuPopup(object sender, EventArgs e)
        {
            exit.Enabled = !owner.busy && !owner.turning && Dialog() == null;
        }

        void IconClicked(object sender, Forms.MouseEventArgs e)
        {
            if (e.Button == Forms.MouseButtons.Left)
                Restore();
        }

        void OpenClicked(object sender, EventArgs e)
        {
            Restore();
        }

        void ExitClicked(object sender, EventArgs e)
        {
            if (disposed)
                return;
            Restore();
            if (!owner.busy && !owner.turning && Dialog() == null)
                owner.Close();
        }

        void Park()
        {
            if (disposed || hidden || working || !owner.IsVisible || Dialog() != null)
                return;
            working = true;
            wasTaskbar = owner.ShowInTaskbar;
            if (owner.WindowState != WindowState.Minimized)
                previous = owner.WindowState;
            try
            {
                CreateIcon();
                icon.Visible = true;
                hidden = true;
                owner.Hide();
                owner.ShowInTaskbar = false;
                owner.PlayState();
            }
            catch (Exception)
            {
                hidden = false;
                owner.ShowInTaskbar = wasTaskbar;
                ShowOwner();
                if (icon != null)
                    icon.Visible = false;
                owner.PlayState();
                MessageBox.Show(owner, "无法创建托盘图标，安装器会保持打开。", "Mimi-mods 模组安装器");
            }
            finally
            {
                working = false;
            }
        }

        void ShowOwner()
        {
            bool resume = hidden || !owner.IsVisible || owner.WindowState == WindowState.Minimized;
            if (!owner.IsVisible)
            {
                if (owner.WindowState == WindowState.Maximized && !owner.ShowActivated)
                    owner.WindowState = WindowState.Normal;
                owner.Show();
            }
            if (resume && owner.WindowState != previous)
                owner.WindowState = previous;
        }

        void Restore()
        {
            if (disposed || working || owner.Dispatcher.HasShutdownStarted)
                return;
            working = true;
            try
            {
                if (hidden)
                    owner.ShowInTaskbar = wasTaskbar;
                ShowOwner();
                hidden = false;
                if (icon != null)
                    icon.Visible = false;
                owner.PlayState();
                var target = Dialog() ?? owner;
                if (!owner.testing)
                    target.Activate();
            }
            finally
            {
                working = false;
            }
        }

        void Closed(object sender, EventArgs args)
        {
            disposed = true;
            owner.Closed -= Closed;
            owner.StateChanged -= State;
            if (registration != null)
                registration.Unregister(null);
            if (signal != null)
                signal.Dispose();
            if (icon != null)
            {
                icon.MouseClick -= IconClicked;
                icon.Visible = false;
                icon.Dispose();
            }
            if (menu != null)
                menu.Dispose();
            if (glyph != null)
                glyph.Dispose();
            if (main == this)
                main = null;
        }
    }
}

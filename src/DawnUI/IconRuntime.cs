using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;
using TrayGlyph = System.Drawing.Icon;

public static partial class DawnUI
{
    sealed partial class Shell
    {
        int iconMode;
        string iconFile;
        bool iconClosed;
        int displayed = -1;
        Image liveIcon;
        HwndSource iconSource;
        readonly DispatcherTimer themeDelay = new DispatcherTimer(DispatcherPriority.Background);
        readonly BitmapFrame[] iconFrames = new BitmapFrame[2];
        readonly BitmapSource[] iconArt = new BitmapSource[2];
        Forms.NotifyIcon lastNotification;
        int trayArt = -1;

        // Use the Windows shell color for the taskbar and tray, independent of the app palette.
        static bool WindowsDark()
        {
            try
            {
                using (
                    var k = Registry.CurrentUser.OpenSubKey(
                        @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                        false
                    )
                )
                {
                    if (k != null)
                    {
                        var flag = k.GetValue("SystemUsesLightTheme") ?? k.GetValue("AppsUseLightTheme");
                        if (flag is int)
                            return (int)flag == 0;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            var bg = SystemColors.WindowColor;
            return (bg.R * 299 + bg.G * 587 + bg.B * 114) < 128000;
        }

        Func<bool> readSystemTheme = WindowsDark;

        static Stream IconBytes(int i)
        {
            return typeof(DawnUI).Assembly.GetManifestResourceStream(i == 1 ? "Night.ico" : "MMSJDY.AppIcon");
        }

        BitmapSource IconPreview(bool dark)
        {
            int i = dark ? 1 : 0;
            if (iconArt[i] == null)
            {
                using (var s = IconBytes(i))
                {
                    var dec = new IconBitmapDecoder(
                        s,
                        BitmapCreateOptions.PreservePixelFormat,
                        BitmapCacheOption.OnLoad
                    );
                    var small = dec.Frames.First(f => f.PixelWidth == 32);
                    var large = dec.Frames.First(f => f.PixelWidth == 128);
                    if (small.CanFreeze)
                        small.Freeze();
                    if (large.CanFreeze)
                        large.Freeze();
                    iconFrames[i] = small;
                    iconArt[i] = large;
                }
            }
            return iconArt[i];
        }

        int PreferredIcon()
        {
            try
            {
                if (File.Exists(iconFile))
                {
                    var p = new FileInfo(iconFile);
                    if (p.Length > 16)
                        return 0;
                    var value = File.ReadAllText(iconFile).Trim();
                    if (value == "light")
                        return 1;
                    if (value == "dark")
                        return 2;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            return 0;
        }

        bool SaveIconMode()
        {
            string dir = Path.GetDirectoryName(iconFile),
                tmp = Path.Combine(dir, ".icon-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                Directory.CreateDirectory(dir);
                string v =
                    iconMode == 1 ? "light"
                    : iconMode == 2 ? "dark"
                    : "system";
                File.WriteAllText(tmp, v);
                if (File.Exists(iconFile))
                    File.Replace(tmp, iconFile, null);
                else
                    File.Move(tmp, iconFile);
                return true;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            finally
            {
                try
                {
                    if (File.Exists(tmp))
                        File.Delete(tmp);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (System.Security.SecurityException) { }
            }
            return false;
        }

        void ChangeIconMode(int mode)
        {
            if (iconClosed || mode < 0 || mode > 2)
                return;
            iconMode = mode;
            ApplyIconMode();
            PaintIconPicker();
            if (!SaveIconMode())
                MessageBox.Show(
                    w,
                    "图标已切换，本次无法保存。请检查设置目录是否可写。",
                    "程序图标",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );
        }

        void SyncTrayArt(int i)
        {
            var type = w.GetType().GetNestedType("TrayHost", BindingFlags.NonPublic | BindingFlags.Public);
            var host = Field(type, "main");
            if (host == null || Field(host, "owner") != w || F<bool>(host, "disposed"))
                return;
            var notification = Field(host, "icon") as Forms.NotifyIcon;
            if (notification == null || (lastNotification == notification && trayArt == i))
                return;
            var slot = type.GetField("glyph", All);
            if (slot == null)
                return;
            var old = slot.GetValue(host) as TrayGlyph;
            int px = Math.Max(16, Forms.SystemInformation.SmallIconSize.Width);
            using (var stream = IconBytes(i))
            using (var temp = new TrayGlyph(stream, px, px))
            {
                var fresh = (TrayGlyph)temp.Clone();
                try
                {
                    notification.Icon = fresh;
                }
                catch
                {
                    fresh.Dispose();
                    throw;
                }
                slot.SetValue(host, fresh);
                lastNotification = notification;
                trayArt = i;
                if (old != null)
                    old.Dispose();
            }
        }

        void ApplyIconMode()
        {
            if (iconClosed || w.Dispatcher.HasShutdownStarted)
                return;
            int current = iconMode == 0 ? (readSystemTheme() ? 1 : 0) : iconMode - 1;
            if (current != displayed)
            {
                var preview = IconPreview(current == 1);
                w.Icon = iconFrames[current];
                if (liveIcon != null)
                {
                    liveIcon.Source = preview;
                    if (Motion() && liveIcon.IsVisible)
                        liveIcon.BeginAnimation(UIElement.OpacityProperty, Glide(.35, 1, 200, 0, 0));
                }
                displayed = current;
            }
            try
            {
                SyncTrayArt(current);
            }
            catch (System.ComponentModel.Win32Exception)
            {
                trayArt = -1;
            }
            catch (ObjectDisposedException)
            {
                trayArt = -1;
            }
            catch (System.Runtime.InteropServices.ExternalException)
            {
                trayArt = -1;
            }
        }

        void QueueIconChange()
        {
            if (iconClosed || iconMode != 0)
                return;
            themeDelay.Stop();
            themeDelay.Start();
        }

        IntPtr IconNotice(IntPtr hwnd, int msg, IntPtr wp, IntPtr lp, ref bool handled)
        {
            if (msg == 0x1A || msg == 0x31A || msg == 0x320 || msg == 0x15)
                QueueIconChange();
            return IntPtr.Zero;
        }

        void WatchIcons()
        {
            iconFile = Path.Combine(Get<string>("prefDir"), "dawn-icon.choice");
            iconMode = PreferredIcon();
            var logo = rail.Children.OfType<Canvas>().First();
            logo.Children.Clear();
            logo.Height = 48;
            liveIcon = new Image
            {
                Width = 46,
                Height = 46,
                IsHitTestVisible = false,
                Stretch = Stretch.Uniform,
            };
            RenderOptions.SetBitmapScalingMode(liveIcon, BitmapScalingMode.HighQuality);
            Position(logo, liveIcon, 2, 1);
            ApplyIconMode();
            themeDelay.Interval = TimeSpan.FromMilliseconds(165);
            themeDelay.Tick += delegate
            {
                themeDelay.Stop();
                ApplyIconMode();
            };
            w.SourceInitialized += delegate
            {
                iconSource = PresentationSource.FromVisual(w) as HwndSource;
                if (iconSource != null)
                    iconSource.AddHook(IconNotice);
            };
            w.IsVisibleChanged += delegate
            {
                if (!iconClosed)
                    ApplyIconMode();
            };
            w.Activated += delegate
            {
                QueueIconChange();
            };
            w.Closed += delegate
            {
                iconClosed = true;
                themeDelay.Stop();
                lastNotification = null;
                if (iconSource != null && !iconSource.IsDisposed)
                    iconSource.RemoveHook(IconNotice);
                iconSource = null;
            };
            var panel = (StackPanel)((ScrollViewer)pages[2]).Content;
            var reset = ((Grid)panel.Children[0]).Children.OfType<Button>().First();
            reset.Click += delegate
            {
                ChangeIconMode(0);
            };
        }
    }
}

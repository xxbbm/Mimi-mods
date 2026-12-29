using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using Forms = System.Windows.Forms;

internal partial class Studio
{
    internal sealed partial class DesktopWindow : Window
    {
        const string Address = "https://mimi.localhost/";
        readonly string settings;
        readonly bool testMode;
        readonly WebView2 view;
        readonly System.Windows.Controls.Button padButton = new System.Windows.Controls.Button();
        readonly Forms.NotifyIcon tray;
        readonly PadMapping.Manager pad;
        readonly EventWaitHandle signal;
        readonly RegisteredWaitHandle listener;
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(420) };
        readonly DispatcherTimer deadline = new DispatcherTimer { Interval = TimeSpan.FromSeconds(25) };
        bool loaded, quit, closed, busy, fallingBack, night;
        CoreWebView2 browser;
        byte[] page;
        CancellationTokenSource download;
        System.Drawing.Icon activeIcon;

        internal DesktopWindow(string path, bool test)
        {
            testMode = test;
            settings = path;
            Title = "Mimi-mods · 模组管理器";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.CanResize;
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 0, GlassFrameThickness = new Thickness(0), ResizeBorderThickness = new Thickness(4),
                CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false
            });
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Rect bounds = SystemParameters.WorkArea;
            double scale = Math.Max(.36, Math.Min(1, Math.Min((bounds.Width-24)/925, (bounds.Height-24)/684)));
            Width = 925 * scale;
            Height = 684 * scale;
            MinWidth = Math.Min(680, Width);
            MinHeight = Math.Min(503, Height);
            Background = new SolidColorBrush(Color.FromRgb(244,245,247));
            FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
            view = new WebView2 { AllowExternalDrop = false, DefaultBackgroundColor = System.Drawing.Color.FromArgb(244,245,247) };
            Content = view;
            pad = new PadMapping.Manager(this, padButton, settings);
            tray = new Forms.NotifyIcon { Text = "Mimi-mods" };
            SetIcon(false);
            tray.DoubleClick += delegate { RestoreWindow(); };
            tray.ContextMenu = new Forms.ContextMenu(new[] {
                new Forms.MenuItem("打开 Mimi-mods", delegate { RestoreWindow(); }),
                new Forms.MenuItem("停用全部按键宏　F12", delegate { StopMacros(); }),
                new Forms.MenuItem("退出", delegate { RestoreWindow(); RequestClose(); })
            });
            signal = new EventWaitHandle(false, EventResetMode.AutoReset, test ? null : @"Local\MMSJDY_Backrooms_Offline_v4_Restore");
            listener = ThreadPool.RegisterWaitForSingleObject(signal, (state, timedOut) =>
            {
                if (!closed) Dispatcher.BeginInvoke(new Action(RestoreWindow));
            }, null, -1, false);
            StateChanged += delegate
            {
                if (WindowState == WindowState.Minimized) Park();
                else Send(new { kind = "size", maximized = WindowState == WindowState.Maximized });
            };
            timer.Tick += delegate { if (loaded && !closed) TickInputs(); };
            deadline.Tick += delegate { Fallback(new TimeoutException("界面加载超时。")); };
            Loaded += Start;
            Closing += BeforeClose;
            Closed += DisposeWindow;
        }

        void SetIcon(bool dark)
        {
            if (activeIcon != null && night == dark) return;
            night = dark;
            using (var stream = new MemoryStream(DesktopRuntime.Bytes(dark ? "Night.ico" : "MMSJDY.AppIcon")))
            using (var source = new System.Drawing.Icon(stream, 32, 32))
            {
                var previous = activeIcon;
                activeIcon = (System.Drawing.Icon)source.Clone();
                Icon = Imaging.CreateBitmapSourceFromHIcon(activeIcon.Handle, Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                Icon.Freeze();
                tray.Icon = activeIcon;
                if (previous != null) previous.Dispose();
            }
        }

        async void Start(object sender, RoutedEventArgs args)
        {
            Loaded -= Start;
            deadline.Start();
            try
            {
                CoreWebView2Environment.SetLoaderDllFolderPath(DesktopRuntime.Loader(settings));
                var options = new CoreWebView2EnvironmentOptions(
                    "--autoplay-policy=no-user-gesture-required --disk-cache-size=10485760", "zh-CN", null, false);
                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(settings,"Browser","Profile"), options);
                if (closed) return;
                await view.EnsureCoreWebView2Async(env);
                if (closed) return;
                browser = view.CoreWebView2;
                var policy = browser.Settings;
                policy.AreDefaultContextMenusEnabled = policy.AreDevToolsEnabled = policy.IsStatusBarEnabled = false;
                policy.IsZoomControlEnabled = policy.AreDefaultScriptDialogsEnabled = policy.AreHostObjectsAllowed = false;
                policy.AreBrowserAcceleratorKeysEnabled = policy.IsGeneralAutofillEnabled = policy.IsPasswordAutosaveEnabled = false;
                policy.IsPinchZoomEnabled = policy.IsSwipeNavigationEnabled = false;
                policy.IsNonClientRegionSupportEnabled = true;
                browser.NavigationStarting += (s, e) => e.Cancel = e.Uri != Address || loaded;
                browser.FrameNavigationStarting += (s, e) => e.Cancel = true;
                browser.NewWindowRequested += (s, e) => e.Handled = true;
                browser.DownloadStarting += (s, e) => e.Cancel = true;
                browser.PermissionRequested += (s, e) => e.State = CoreWebView2PermissionState.Deny;
                browser.ProcessFailed += (s, e) =>
                {
                    if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited ||
                        e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
                        Dispatcher.BeginInvoke(new Action(() => Fallback(new InvalidOperationException("界面进程已退出。"))));
                };
                // The UI and its art live only in the executable. No TCP socket or local HTTP server.
                page = DesktopRuntime.Bytes("Mimi.Window");
                browser.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
                browser.WebResourceRequested += (s,e) =>
                {
                    bool local = e.Request.Uri == Address && e.Request.Method == "GET"
                        && e.ResourceContext == CoreWebView2WebResourceContext.Document;
                    e.Response = env.CreateWebResourceResponse(
                        new MemoryStream(local ? page : new byte[0], false),
                        local ? 200 : 403, local ? "OK" : "Forbidden",
                        "Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff");
                };
                browser.WebMessageReceived += Message;
                browser.Navigate(Address);
            }
            catch (Exception e) { Fallback(e); }
        }

        void Fallback(Exception reason)
        {
            if (closed || fallingBack) return;
            DesktopRuntime.Diagnostics(settings, reason);
            if (busy) { if (download != null) download.Cancel(); deadline.Start(); return; }
            fallingBack = true;
            deadline.Stop();
            quit = true;
            if (testMode) { Console.Error.WriteLine(reason); Environment.ExitCode = 1; Close(); return; }
            var alternate = new Studio(settings);
            Application.Current.MainWindow = alternate;
            alternate.Show();
            Close();
        }

        void Park()
        {
            if (closed) return;
            tray.Visible = true;
            Hide();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        }

        void RestoreWindow()
        {
            if (closed) return;
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            tray.Visible = false;
            Activate();
            view.Focus();
        }

        internal void RequestRemoval()
        {
            if(RemovalWindow.FocusExisting() || closed || fallingBack)return;
            if(!IsVisible || WindowState==WindowState.Minimized)RestoreWindow();
            if(!loaded || busy || download!=null) {Send(new {kind="wait"});return;}
            RemovalWindow.Open(this,delegate{
                if(busy || download!=null)return false;
                StopMacros();
                quit=true;
                Close();
                if(!closed)quit=false;
                return closed;
            },back==null?null:back.Root,leftRoot,night,testMode,new InterfacePreferences(settings).Get("language"));
        }

        void RequestClose()
        {
            if (!loaded) { quit = true; Close(); return; }
            Send(new { kind = "close" });
        }

        void BeforeClose(object sender, CancelEventArgs e)
        {
            if (quit && !busy) return;
            e.Cancel = true;
            if (busy) { Send(new { kind = "wait" }); return; }
            Dispatcher.BeginInvoke(new Action(RequestClose));
        }

        void DisposeWindow(object sender, EventArgs e)
        {
            closed = true;
            timer.Stop();
            deadline.Stop();
            listener.Unregister(null);
            signal.Dispose();
            tray.Visible = false;
            tray.ContextMenu.Dispose();
            tray.Dispose();
            if (activeIcon != null) activeIcon.Dispose();
            if (browser != null) browser.WebMessageReceived -= Message;
            view.Dispose();
            page = null;
            DisposeAudio();
        }
    }
}

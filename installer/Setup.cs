using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Shape = System.Windows.Shapes.Path;

[assembly: AssemblyTitle("Mimi-mods 在线安装器")]
[assembly: AssemblyProduct("Mimi-mods")]
[assembly: AssemblyFileVersion("4.11.0.0")]
[assembly: AssemblyVersion("4.11.0.0")]

internal sealed class Setup
{
    internal readonly Window window;
    static readonly string DefaultFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Programs",
        "Mimi-mods"
    );
    string folder = DefaultFolder;
    string lastFolderFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Mimi-mods",
        "install-4.11.txt"
    );
    CancellationTokenSource stop;
    bool closeRequested,
        done,
        shortcutSaved;

    static Stream Open(string name)
    {
        return typeof(Setup).Assembly.GetManifestResourceStream(name);
    }

    static string Read(string name)
    {
        using (var reader = new StreamReader(Open(name)))
            return reader.ReadToEnd();
    }

    T Find<T>(string name)
        where T : FrameworkElement
    {
        return (T)window.FindName(name);
    }

    TextBlock Label(string name)
    {
        return Find<TextBlock>(name);
    }

    Button Button(string name)
    {
        return Find<Button>(name);
    }

    CheckBox Extra
    {
        get { return Find<CheckBox>("Extra"); }
    }

    static string Size(long bytes)
    {
        return bytes >= 1000000000 ? (bytes / 1e9).ToString("0.00") + " GB" : (bytes / 1e6).ToString("0") + " MB";
    }

    static BitmapSource Picture(string name)
    {
        using (var source = Open(name))
        {
            var image = BitmapFrame.Create(
                source,
                BitmapCreateOptions.PreservePixelFormat,
                BitmapCacheOption.OnLoad
            );
            image.Freeze();
            return image;
        }
    }

    static SolidColorBrush Brush(string color)
    {
        return new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
    }

    internal Setup()
    {
        using (var markup = Open("Window"))
            window = (Window)XamlReader.Load(markup);
        var desk = SystemParameters.WorkArea;
        double scale = Math.Min(1, Math.Min(desk.Width / window.Width, desk.Height / window.Height));
        window.Width *= scale;
        window.Height *= scale;
        using (var s = Open("Logo.ico"))
        {
            var icon = new IconBitmapDecoder(s, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            window.Icon = icon.Frames.OrderByDescending(f => f.PixelWidth).First();
        }
        Find<Image>("Logo").Source = window.Icon;
        Find<Image>("Controller").Source = Picture("Controller");
        Find<Image>("Keys").Source = Picture("Keycaps");
        Find<Border>("BaseIcon").Background = new ImageBrush(Picture("Backrooms"));
        Find<Border>("OptionalIcon").Background = new ImageBrush(Picture("Left4Dead"));
        DrawWaves(Find<Canvas>("Waves"));
        Find<Grid>("Bar").MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
                window.DragMove();
        };
        Button("Exit").Click += delegate
        {
            window.Close();
        };
        Button("Min").Click += delegate
        {
            window.WindowState = WindowState.Minimized;
        };
        Button("Change").Click += delegate
        {
            ChangeDirectory();
        };
        Button("Browse").Click += delegate
        {
            OpenFolder();
        };
        Button("Go").Click += delegate
        {
            Primary();
        };
        Button("Terms").Click += delegate
        {
            ShowTerms();
        };
        Extra.Checked += delegate
        {
            UpdateOption(true);
        };
        Extra.Unchecked += delegate
        {
            UpdateOption(true);
        };
        window.Closing += Closing;
        Label("BaseSize").Text = "启动器和 12 款模组  ·  " + Size(Downloader.Total(false));
        RestoreLocation();
        UpdatePath();
    }

    // Original Mimi-mods WPF homepage wave, adapted to the narrower setup window.
    static void DrawWaves(Canvas canvas)
    {
        for (int i = 0; i < 22; i++)
        {
            double f = i / 21.0;
            var path = new StreamGeometry();
            using (var g = path.Open())
            {
                g.BeginFigure(new Point(35, 148 + 20 * f), false, false);
                g.BezierTo(
                    new Point(175, 139 - 24 * f),
                    new Point(213, 115 - 19 * f),
                    new Point(305, 103 + 14 * f),
                    true,
                    false
                );
                g.BezierTo(
                    new Point(404, 98 + 48 * f),
                    new Point(451, 71 - 65 * f),
                    new Point(505, 26 + 42 * f),
                    true,
                    false
                );
            }
            path.Freeze();
            canvas.Children.Add(
                new Shape
                {
                    Data = path,
                    Stroke = Brush("#72FF713B"),
                    StrokeThickness = .65,
                }
            );
        }
    }

    void RestoreLocation()
    {
        try
        {
            if (!File.Exists(lastFolderFile) || new FileInfo(lastFolderFile).Length > 8192)
                return;
            string[] lines = File.ReadAllLines(lastFolderFile);
            if (lines.Length < 3 || lines[0].Length < 3 || lines[0][1] != ':' || lines[0][2] != '\\')
                return;
            string path = Path.GetFullPath(lines[0]);
            var drive = new DriveInfo(Path.GetPathRoot(path));
            if (drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable)
                return;
            if (
                !File.Exists(Path.Combine(path, "Mimi-4.11-backrooms.pack"))
                && !File.Exists(Path.Combine(path, "Mimi-4.11-backrooms.pack.downloading"))
            )
                return;
            folder = path;
            Extra.IsChecked = lines[1] == "1";
            Find<CheckBox>("Shortcut").IsChecked = lines[2] == "1";
        }
        catch (Exception)
        { /* A missing drive or old preference must not prevent setup. */
        }
    }

    void RememberLocation()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(lastFolderFile));
            File.WriteAllLines(
                lastFolderFile,
                new[]
                {
                    folder,
                    Extra.IsChecked == true ? "1" : "0",
                    Find<CheckBox>("Shortcut").IsChecked == true ? "1" : "0",
                }
            );
        }
        catch (Exception)
        { /* The installation itself can still proceed. */
        }
    }

    void UpdatePath()
    {
        var label = Label("Folder");
        label.Text = String.Equals(folder, DefaultFolder, StringComparison.OrdinalIgnoreCase)
            ? "默认安装到 " + Path.GetPathRoot(folder).Substring(0, 1) + " 盘"
            : folder;
        label.ToolTip = folder;
        UpdateOption(false);
    }

    static double Spring(double t, double k, double d)
    {
        double speed = Math.Sqrt(k - d * d / 4);
        return 1 - Math.Exp(-d * t / 2) * (Math.Cos(speed * t) + d / (2 * speed) * Math.Sin(speed * t));
    }

    // DawnUI elastic-switch: track the leading and trailing edges independently.
    // Required Notice: Copyright 2026 清晨方白晓 (Fang Baixiao in the morning)
    void UpdateOption(bool animate)
    {
        bool on = Extra.IsChecked == true;
        Label("ExtraSize").Text = on ? "已选择  ·  额外下载 2.77 GB" : "额外下载 2.77 GB，也可以以后再装";
        Label("Subtitle").Text = on ? "两个游戏都已选好。" : "后室已选好，可以直接开始安装。";
        bool baseInstalled = File.Exists(Path.Combine(folder, "Mimi-4.11-backrooms.pack"));
        bool appInstalled = File.Exists(Path.Combine(folder, "Mimi-mods.exe"));
        bool extraInstalled = File.Exists(Path.Combine(folder, "Mimi-4.11-l4d2.pack"));
        bool resume =
            File.Exists(Path.Combine(folder, "Mimi-4.11-backrooms.pack.downloading"))
            || File.Exists(Path.Combine(folder, "Mimi-mods.exe.downloading"))
            || on && File.Exists(Path.Combine(folder, "Mimi-4.11-l4d2.pack.downloading"));
        long bytes =
            (baseInstalled ? 0L : 333161614L)
            + (appInstalled ? 0L : Downloader.Total(false) - 333161614L)
            + (on && !extraInstalled ? 2769116270L : 0L);
        if (extraInstalled)
            Label("ExtraSize").Text = "已下载，可在启动器里选择模组";
        Label("Action").Text =
            resume ? "继续安装"
            : bytes == 0 ? "检查已安装的文件"
            : "开始安装";
        Label("Total").Text = bytes == 0 || resume ? "" : Size(bytes);
        if (resume)
            Label("Subtitle").Text = "已找到上次的进度，可以接着下载。";
        else if (baseInstalled)
            Label("Subtitle").Text = "已找到后室资源，检查通过后会直接使用。";
        Find<Border>("Switch").Background = Brush(on ? "#17191F" : "#C7CCD5");
        var knob = Find<Border>("Knob");
        double from = Canvas.GetLeft(knob),
            right = from + knob.Width,
            to = on ? 26 : 3;
        knob.BeginAnimation(Canvas.LeftProperty, null);
        knob.BeginAnimation(FrameworkElement.WidthProperty, null);
        Canvas.SetLeft(knob, to);
        knob.Width = 19;
        if (!animate || !SystemParameters.ClientAreaAnimation)
            return;
        var leftFrames = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        var widthFrames = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        for (int i = 0; i <= 30; i++)
        {
            double t = i * .016;
            double lead = Spring(t, 520, 34),
                trail = Spring(t, 150, 19);
            double a = from + (to - from) * (on ? trail : lead);
            double b = right + (to + 19 - right) * (on ? lead : trail);
            var when = KeyTime.FromTimeSpan(TimeSpan.FromSeconds(t));
            leftFrames.KeyFrames.Add(new LinearDoubleKeyFrame(a, when));
            widthFrames.KeyFrames.Add(new LinearDoubleKeyFrame(Math.Max(18, b - a), when));
        }
        knob.BeginAnimation(Canvas.LeftProperty, leftFrames);
        knob.BeginAnimation(FrameworkElement.WidthProperty, widthFrames);
    }

    void ChangeDirectory()
    {
        using (var dialog = new Forms.FolderBrowserDialog())
        {
            dialog.Description = "选择安装文件夹。以后补装求生之路 2 时选同一位置即可。";
            dialog.SelectedPath = Directory.Exists(folder) ? folder : Path.GetDirectoryName(folder);
            dialog.ShowNewFolderButton = true;
            if (dialog.ShowDialog() != Forms.DialogResult.OK)
                return;
            folder = dialog.SelectedPath;
            UpdatePath();
        }
    }

    void ShowTerms()
    {
        var dialog = new Window
        {
            Owner = window,
            Title = "Mimi-mods · 许可与署名",
            Width = Math.Min(580, SystemParameters.WorkArea.Width),
            Height = Math.Min(525, SystemParameters.WorkArea.Height),
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
        };
        dialog.Content = new TextBox
        {
            Text =
                "Mimi-mods  ·  米米世界大玉\r\n本版仅供非商业使用，请保留作者署名。\r\n界面组件参考 DawnUI  ·  清晨方白晓\r\nhttps://github.com/csuyincs-creator/dawnui\r\n\r\n"
                + Read("License")
                + "\r\n\r\nDawnUI\r\n"
                + Read("DawnNotice"),
            IsReadOnly = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontSize = 14,
            Padding = new Thickness(17),
            Background = Brushes.White,
            BorderThickness = new Thickness(0),
        };
        dialog.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
                dialog.Close();
        };
        dialog.ShowDialog();
    }

    void Closing(object sender, CancelEventArgs e)
    {
        if (stop == null)
            return;
        e.Cancel = true;
        if (stop.IsCancellationRequested)
            return;
        if (
            MessageBox.Show(
                window,
                "可以保留当前进度，下次打开安装器选择同一位置就能继续。",
                "暂停并退出安装？",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No
            ) == MessageBoxResult.Yes
        )
        {
            if (stop == null)
            {
                window.Dispatcher.BeginInvoke(new Action(window.Close));
                return;
            }
            closeRequested = true;
            Cancel();
        }
    }

    void Cancel()
    {
        Button("Go").IsEnabled = false;
        Label("Action").Text = "正在暂停…";
        stop.Cancel();
    }

    void Progress(long downloaded, long total, string text)
    {
        if (stop == null || stop.IsCancellationRequested)
            return;
        double ratio = Math.Max(0, Math.Min(1, (double)downloaded / total));
        Label("Status").Text = text;
        Label("Number").Text = (int)(ratio * 100) + "%";
        Label("Details").Text = Size(downloaded) + " / " + Size(total);
        var fill = Find<Border>("Fill");
        double width = 430 * ratio;
        double start = fill.ActualWidth;
        fill.Width = width;
        if (SystemParameters.ClientAreaAnimation)
            fill.BeginAnimation(
                FrameworkElement.WidthProperty,
                new DoubleAnimation(start, width, TimeSpan.FromMilliseconds(130))
            );
    }

    void State(bool running)
    {
        Find<StackPanel>("Choices").Visibility = running ? Visibility.Collapsed : Visibility.Visible;
        Find<Border>("Activity").Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        Find<Shape>("Glyph").Visibility = running ? Visibility.Collapsed : Visibility.Visible;
        Label("Total").Visibility = running ? Visibility.Collapsed : Visibility.Visible;
        Button("Go").IsEnabled = true;
        Button("Go").IsDefault = !running;
        Label("Title").Text = running ? "正在安装" : "继续安装";
        Label("Subtitle").Text = running ? "请稍等，下载和检查会自动完成。" : "选择上次的安装位置就能接着下载。";
        Label("Action").Text = running ? "暂停安装" : "继续安装";
    }

    void CreateShortcut(string desktop)
    {
        string file = Path.Combine(desktop, "Mimi-mods.lnk");
        string target = Path.Combine(folder, "Mimi-mods.exe");
        var type = Type.GetTypeFromProgID("WScript.Shell", true);
        var shell = Activator.CreateInstance(type);
        object link = null;
        try
        {
            link = type.InvokeMember(
                "CreateShortcut",
                BindingFlags.InvokeMethod,
                null,
                shell,
                new object[] { file }
            );
            var api = link.GetType();
            if (File.Exists(file))
            {
                string existing = (string)
                    api.InvokeMember("TargetPath", BindingFlags.GetProperty, null, link, null);
                shortcutSaved = String.Equals(existing, target, StringComparison.OrdinalIgnoreCase);
                return;
            }
            api.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { target });
            api.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { folder });
            api.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
            shortcutSaved = File.Exists(file);
        }
        finally
        {
            if (link != null)
                Marshal.FinalReleaseComObject(link);
            Marshal.FinalReleaseComObject(shell);
        }
    }

    void Complete()
    {
        done = true;
        if (Find<CheckBox>("Shortcut").IsChecked == true)
        {
            try
            {
                CreateShortcut(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            }
            catch (Exception)
            {
                shortcutSaved = false;
            }
        }
        Button("Go").IsDefault = true;
        Button("Go").IsEnabled = true;
        Label("Title").Text = "安装完成";
        Label("Subtitle").Text = "打开启动器，选择想用的模组。";
        Label("Action").Text = "打开 Mimi-mods";
        Label("Number").Text = "✓";
        Label("Number").Foreground = Brush("#138053");
        Label("Status").Text = Extra.IsChecked == true ? "后室和求生之路 2 已准备好" : "后室模组已准备好";
        Label("Details").Text =
            shortcutSaved ? "以后可以从桌面打开 Mimi-mods。"
            : Find<CheckBox>("Shortcut").IsChecked == true ? "桌面快捷方式未创建，可以从安装文件夹打开。"
            : "从安装文件夹打开 Mimi-mods.exe 即可。";
        Find<Border>("Track").Visibility = Visibility.Collapsed;
        Button("Browse").Visibility = Visibility.Visible;
    }

    void OpenFolder()
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + folder + "\"") { UseShellExecute = false });
        }
        catch (Exception)
        {
            MessageBox.Show(window, folder, "安装位置");
        }
    }

    async void Primary()
    {
        if (done)
        {
            try
            {
                Process.Start(
                    new ProcessStartInfo(Path.Combine(folder, "Mimi-mods.exe"))
                    {
                        WorkingDirectory = folder,
                        UseShellExecute = false,
                    }
                );
                window.Close();
            }
            catch (Exception)
            {
                MessageBox.Show(window, "请在安装文件夹中打开 Mimi-mods.exe。", "启动器暂时无法打开");
            }
            return;
        }
        if (stop != null)
        {
            Cancel();
            return;
        }
        RememberLocation();
        State(true);
        bool includeL4 = Extra.IsChecked == true;
        stop = new CancellationTokenSource();
        var token = stop.Token;
        Progress(0, Downloader.Total(includeL4), "正在准备安装");
        string error = null;
        bool success = false;
        try
        {
            await Task.Run(
                () =>
                    Downloader.Install(
                        folder,
                        includeL4,
                        (received, all, status) =>
                            window.Dispatcher.BeginInvoke(new Action(() => Progress(received, all, status))),
                        token
                    )
            );
            success = true;
        }
        catch (OperationCanceledException) { }
        catch (UnauthorizedAccessException)
        {
            error = "这个文件夹不能写入。请点「更改位置」，选择你自己的文件夹。";
        }
        catch (IOException e)
        {
            error = e.Message;
        }
        catch (Exception)
        {
            if (!token.IsCancellationRequested)
                error = "这次安装没有完成。请检查网络和安装位置，再试一次。";
        }
        finally
        {
            stop.Dispose();
            stop = null;
        }
        if (closeRequested)
        {
            window.Close();
            return;
        }
        if (success)
        {
            Complete();
            return;
        }
        State(false);
        UpdateOption(false);
        if (error != null)
        {
            Label("Title").Text = "安装未完成";
            Label("Action").Text = "重新尝试";
            MessageBox.Show(window, error, "Mimi-mods 安装提示", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    [STAThread]
    public static void Main()
    {
        var app = new Application();
        try
        {
            app.Run(new Setup().window);
        }
        catch (Exception e)
        {
            MessageBox.Show(
                "请确认系统已安装 .NET Framework 4.8，并重新下载安装器。\n" + e.Message,
                "Mimi-mods 安装器"
            );
        }
    }
}

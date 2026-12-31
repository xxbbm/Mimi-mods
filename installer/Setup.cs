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
[assembly: AssemblyFileVersion("4.11.2.10")]
[assembly: AssemblyVersion("4.11.2.10")]

internal sealed partial class Setup
{
    internal readonly Window window;
    string folder = InstallLocation.Suggest(false, null);
    bool automatic = true;
    bool confirmedSystem;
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

    internal Setup() : this(InterfacePreferences.Profile, null) { }

    internal Setup(string profile, string locationFile)
    {
        preferences = new InterfacePreferences(profile);
        if (locationFile != null) lastFolderFile = locationFile;
        using (var markup = Open("Window"))
            window = (Window)XamlReader.Load(markup);
        string release = typeof(Setup).Assembly.GetName().Version.ToString();
        Find<TextBlock>("ReleaseTag").Text = "v" + release;
        Find<TextBlock>("SettingsRelease").Text = "Mimi-mods   " + release;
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
        Find<Border>("Backdrop").Background = new ImageBrush(Picture("LevelZero"))
        {
            Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Center, AlignmentY = AlignmentY.Center,
        };
        Find<Border>("BaseIcon").Background = new ImageBrush(Picture("Backrooms"));
        Find<Border>("OptionalIcon").Background = new ImageBrush(Picture("Left4Dead"));
        Find<Grid>("Bar").MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
                window.DragMove();
        };
        Button("Theme").Click += delegate { Theme(); };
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
        SetLabel("BaseSize", "启动器和 12 款模组  ·  " + Size(Downloader.Total(false)));
        RestoreLocation();
        UpdatePath();
        InitializeGuide();
    }

    bool night, changing;
    void ApplyTheme(bool on)
    {
        string[] names = {
            "Ink","Muted","Fill","Line","Pill","Primary","Secondary",
            "Pos","Over","Link","TrackColor","SoftHover","Paper","PrimaryText"
        };
        string[] values = on ? new string[] {
            "#F0F1F6","#BAC2D0","#16181C","#353A43","#30343C","#F1F3F8","#535C6B",
            "#84E6BE","#2C323C","#A7C5FF","#484F5A","#25FFFFFF","#23262D","#191D25"
        } : new string[] {
            "#17191F","#525D70","#F4F5F6","#DFE3EB","#EBEDF2","#191B20","#C7CAD2",
            "#167052","#F9FAFD","#245CCB","#C7CCD5","#11000000","#FFFFFF","#FFFFFF"
        };
        for (int i=0;i<values.Length;i++) window.Resources[names[i]]=Brush(values[i]);
        Find<Shape>("Moon").Data=Geometry.Parse(on ?
            "M12,6 A6,6 0 1 1 11.99,6 M11,0 H13 V4 H11 Z M11,20 H13 V24 H11 Z M0,11 H4 V13 H0 Z M20,11 H24 V13 H20 Z M3,4 L4,3 L7,6 L6,7 Z M17,6 L20,3 L21,4 L18,7 Z M17,18 L18,17 L21,20 L20,21 Z M3,20 L6,17 L7,18 L4,21 Z" :
            "M 12 2 A 9 9 0 1 0 21 13 A 8 8 0 0 1 12 2 M 18 1 L 19 4 L 22 5 L 19 6 L 18 9 L 17 6 L 14 5 L 17 4 Z");
        Find<Border>("Switch").Background=Brush(Extra.IsChecked==true ? (on?"#588CF0":"#17191F") : (on?"#484F5A":"#C7CCD5"));
        if (done) Label("Number").SetResourceReference(TextBlock.ForegroundProperty,"Pos");
    }

    void Theme()
    {
        if (changing) return;
        night=!night;
        preferences.Set("setupNight", night?"on":"off");
        RefreshToggles(true);
        if (!AnimateUI) { ApplyTheme(night); return; }
        var page=Find<Grid>("Surface");
        var layer=Find<Image>("TransitionLayer");
        try
        {
            changing=true;
            ApplyTheme(true);
            window.UpdateLayout();
            var frame=new RenderTargetBitmap(1112,1232,192,192,PixelFormats.Pbgra32);
            frame.Render(page);
            frame.Freeze();
            ApplyTheme(false);
            var center=Button(PanelOpen?"NightSwitch":"Theme").TranslatePoint(new Point(17,17),page);
            var clip=new EllipseGeometry(center,1,1);
            layer.Source=frame;
            layer.Clip=clip;
            layer.Visibility=Visibility.Visible;
            var wave=new DoubleAnimation(night?0:850,night?850:0,TimeSpan.FromMilliseconds(520));
            wave.EasingFunction=new CubicEase { EasingMode=night?EasingMode.EaseOut:EasingMode.EaseIn };
            var across=wave.Clone();
            wave.Completed+=delegate {
                ApplyTheme(night);
                layer.Visibility=Visibility.Collapsed;
                layer.Source=null;
                layer.Clip=null;
                changing=false;
            };
            clip.BeginAnimation(EllipseGeometry.RadiusXProperty,across);
            clip.BeginAnimation(EllipseGeometry.RadiusYProperty,wave);
        }
        catch
        {
            changing=false;
            layer.Visibility=Visibility.Collapsed;
            layer.Source=null;
            ApplyTheme(night);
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
            if (!InstallLocation.Started(path))
                return;
            // Never follow an outdated USB drive letter on another PC.
            if (drive.DriveType != DriveType.Fixed)
                return;
            automatic = false;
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
        label.Text = folder;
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
        if (animate && automatic && !InstallLocation.Started(folder))
        {
            folder = InstallLocation.Suggest(on, null);
            Label("Folder").Text = folder;
            Label("Folder").ToolTip = folder;
        }
        SetLabel("ExtraSize", on ? "已选择，额外下载 2.77 GB" : "额外下载 2.77 GB，也可以以后再装");
        SetLabel("Subtitle", on ? "将安装两个游戏的模组。" : "后室已选好，可以直接开始安装。");
        bool baseInstalled = File.Exists(Path.Combine(folder, "Mimi-4.11-backrooms.pack"));
        bool appInstalled = File.Exists(Path.Combine(folder, "Mimi-mods.exe"));
        bool extraInstalled = File.Exists(Path.Combine(folder, "Mimi-4.11-l4d2.pack"));
        bool updating = appInstalled && Downloader.CanUpdate(folder);
        bool resume =
            File.Exists(Path.Combine(folder, "Mimi-4.11-backrooms.pack.downloading"))
            || File.Exists(Path.Combine(folder, "Mimi-mods.exe.downloading"))
            || on && File.Exists(Path.Combine(folder, "Mimi-4.11-l4d2.pack.downloading"));
        long bytes =
            (baseInstalled ? 0L : 333161614L)
            + (appInstalled && !updating ? 0L : Downloader.Total(false) - 333161614L)
            + (on && !extraInstalled ? 2769116270L : 0L);
        if (extraInstalled)
            SetLabel("ExtraSize", "已下载，可在启动器里选择模组");
        SetLabel("Action", resume ? "继续安装"
            : updating ? "更新启动器"
            : bytes == 0 ? "检查已安装的文件"
            : "开始安装");
        Label("Total").Text = bytes == 0 || resume ? "" : Size(bytes);
        if (resume)
            SetLabel("Subtitle", "已找到上次的进度，可以接着下载。");
        else if (updating && baseInstalled && (!on || extraInstalled))
            SetLabel("Subtitle", "将保留已有模组包，只更新启动器。");
        else if (baseInstalled)
            SetLabel("Subtitle", "已找到后室资源，检查通过后会直接使用。");
        if (automatic && !resume && !baseInstalled && InstallLocation.OnSystemDrive(folder))
            SetLabel("Subtitle", "其他盘空间不足或不可用，可以更改位置。");
        Find<Border>("Switch").Background = Brush(on ? (night ? "#588CF0" : "#17191F") : (night ? "#484F5A" : "#C7CCD5"));
        var knob = Find<Border>("Knob");
        double from = Canvas.GetLeft(knob),
            right = from + knob.Width,
            to = on ? 26 : 3;
        knob.BeginAnimation(Canvas.LeftProperty, null);
        knob.BeginAnimation(FrameworkElement.WidthProperty, null);
        Canvas.SetLeft(knob, to);
        knob.Width = 19;
        if (!animate || !AnimateUI)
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
            dialog.Description = L("选择要安装到的磁盘或文件夹。安装器会自动新建 Mimi-mods 文件夹。");
            dialog.SelectedPath = Directory.Exists(folder) ? folder : Path.GetDirectoryName(folder);
            dialog.ShowNewFolderButton = true;
            if (dialog.ShowDialog() != Forms.DialogResult.OK)
                return;
            folder = InstallLocation.Inside(dialog.SelectedPath);
            automatic = false;
            confirmedSystem = InstallLocation.OnSystemDrive(folder);
            UpdatePath();
        }
    }

    bool PrepareLocation()
    {
        if (automatic && !InstallLocation.OnSystemDrive(folder) && !InstallLocation.Prepare(folder))
        {
            string other = InstallLocation.Suggest(Extra.IsChecked == true, folder);
            if (!InstallLocation.OnSystemDrive(other) && !InstallLocation.Prepare(other))
            {
                MessageBox.Show(window, L("无法写入这个位置，请点「更改位置」选择其他文件夹。"), L("请选择安装位置"));
                return false;
            }
            folder = other;
            UpdatePath();
        }
        if (InstallLocation.OnSystemDrive(folder) && !confirmedSystem)
        {
            if (MessageBox.Show(
                window,
                String.Format(L("将安装到 {0}。\n\n如果想换盘，请点「否」，再点「更改位置」。要继续吗？"),folder),
                L("确认使用系统盘"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No) != MessageBoxResult.Yes)
                return false;
            confirmedSystem = true;
        }
        automatic = false;
        return true;
    }

    void ShowTerms()
    {
        var dialog = new Window
        {
            Owner = window,
            Title = L("Mimi-mods · 许可与署名"),
            Width = Math.Min(580, SystemParameters.WorkArea.Width),
            Height = Math.Min(525, SystemParameters.WorkArea.Height),
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ShowInTaskbar = false,
        };
        dialog.Content = new TextBox
        {
            Text =
                "Mimi-mods  ·  米米世界大玉\r\n本版仅供非商业使用，请保留作者署名。\r\n界面与交互设计  ·  米米世界大玉\r\n部分组件源自 DawnUI  ·  清晨方白晓\r\nhttps://github.com/csuyincs-creator/dawnui\r\n\r\n"
                + Read("License")
                + "\r\n\r\nDawnUI\r\n"
                + Read("DawnNotice")
                + "\r\n\r\n"
                + Read("GalaxyNotice")
                + "\r\n\r\nViGEmBus 1.22.0  ·  Nefarius Software Solutions e.U.\r\n"
                + Read("BusNotice"),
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
                L("可以保留当前进度，下次打开安装器选择同一位置就能继续。"),
                L("暂停并退出安装？"),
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
        SetLabel("Action", "正在暂停…");
        stop.Cancel();
    }

    void Progress(long downloaded, long total, string text)
    {
        if (stop == null || stop.IsCancellationRequested)
            return;
        double ratio = Math.Max(0, Math.Min(1, (double)downloaded / total));
        SetLabel("Status", text);
        Label("Number").Text = (int)(ratio * 100) + "%";
        SetLabel("Details", Size(downloaded) + " / " + Size(total));
        var fill = Find<Border>("Fill");
        double width = 430 * ratio;
        double start = fill.ActualWidth;
        fill.Width = width;
        if (AnimateUI)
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
        var strip = Find<Border>("Flow");
        var offset = (TranslateTransform)strip.RenderTransform;
        bool showFlow = running && AnimateUI;
        strip.Visibility = showFlow ? Visibility.Visible : Visibility.Collapsed;
        offset.BeginAnimation(TranslateTransform.XProperty, showFlow
            ? new DoubleAnimation(0, 24, TimeSpan.FromSeconds(.82)) { RepeatBehavior = RepeatBehavior.Forever }
            : null);
        SetLabel("Title", running ? "正在安装" : "继续安装");
        Label("Subtitle").ToolTip = folder;
        SetLabel("Subtitle", running ? "安装到 " + folder : "选择上次的安装位置就能接着下载。");
        SetLabel("Action", running ? "暂停安装" : "继续安装");
        Label("Subtitle").MaxWidth = 388;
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
        SetLabel("Title", "安装完成");
        SetLabel("Subtitle", "打开启动器，选择想用的模组。");
        SetLabel("Action", "打开 Mimi-mods");
        Find<Shape>("Glyph").Data = Geometry.Parse("M4,1 L16,9 L4,17 Z");
        Find<Shape>("Glyph").SetResourceReference(Shape.FillProperty, "PrimaryText");
        Label("Number").Text = "✓";
        Label("Number").SetResourceReference(TextBlock.ForegroundProperty, "Pos");
        SetLabel("Status", Extra.IsChecked == true ? "后室和求生之路 2 已准备好" : "后室模组已准备好");
        SetLabel("Details", shortcutSaved ? "以后可以从桌面打开 Mimi-mods。"
            : Find<CheckBox>("Shortcut").IsChecked == true ? "桌面快捷方式未创建，可以从安装文件夹打开。"
            : "从安装文件夹打开 Mimi-mods.exe 即可。");
        ((TranslateTransform)Find<Border>("Flow").RenderTransform).BeginAnimation(
            TranslateTransform.XProperty, null);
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
            MessageBox.Show(window, folder, L("安装位置"));
        }
    }

    async void Primary()
    {
        if (PanelOpen) return;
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
                MessageBox.Show(window, L("请在安装文件夹中打开 Mimi-mods.exe。"), L("启动器暂时无法打开"));
            }
            return;
        }
        if (stop != null)
        {
            Cancel();
            return;
        }
        if (!PrepareLocation())
            return;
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
                () => {
                    using(var gate=new Mutex(false,MimiInstall.InstallGate))
                    {
                        bool held=false;
                        try
                        {
                            try {held=gate.WaitOne(0);}catch(AbandonedMutexException){held=true;}
                            if(!held) throw new IOException("安装或卸载正在进行，请稍后重试。");
                            Downloader.Install(
                                folder,
                                includeL4,
                                (received, all, status) =>
                                    window.Dispatcher.BeginInvoke(new Action(() => Progress(received, all, status))),
                                token
                            );
                            MimiInstall.Register(folder);
                            MimiInstall.RememberSetup(folder);
                        }
                        finally {if(held)gate.ReleaseMutex();}
                    }
                }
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
            SetLabel("Title", "安装未完成");
            SetLabel("Action", "重新尝试");
            MessageBox.Show(window, L(error), L("Mimi-mods 安装提示"), MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    // The host passes only its process id, never an arbitrary path or URL.
    // Preserve both the offline volume search and the installed update receipt.
    internal static string PackagePath(string hostId)
    {
        int id;
        if (!Int32.TryParse(hostId,out id) || id<=0) throw new InvalidDataException("安装器来源无法确认。");
        using (var host=Process.GetProcessById(id))
        {
            var name=host.MainModule.FileName;
            var info=FileVersionInfo.GetVersionInfo(name);
            if (info.ProductName!="Mimi-mods" || info.FileDescription!="Mimi-mods 在线安装器" ||
                info.OriginalFilename!="Mimi-mods-Setup.exe" ||
                info.FileVersion!=typeof(Setup).Assembly.GetName().Version.ToString())
                throw new InvalidDataException("安装器版本不同，请重新下载。");
            return Path.GetFullPath(name);
        }
    }

    [STAThread]
    public static int Main(string[] args)
    {
        bool check=args.Length==2 && args[0]=="--check-host";
        try
        {
            if(args.Length!=2 || (!check && args[0]!="--host"))
                throw new InvalidDataException("请双击下载的 Mimi-mods-Setup.exe。");
            MimiInstall.SetupFile=PackagePath(args[1]);
            var app=new Application();
            if(check)
            {
                // No UI, profile updates, registry writes, or network requests.
                using(var markup=Open("Window"))
                    if(!(XamlReader.Load(markup) is Window))return 12;
                var probe=new Downloader(AppDomain.CurrentDomain.BaseDirectory,false,delegate{},CancellationToken.None);
                return Downloader.Total(false)>0 && probe.Offline==Path.Combine(
                    Path.GetDirectoryName(MimiInstall.SetupFile),"Mimi-mods-files") ? 0 : 13;
            }
            return app.Run(new Setup().window);
        }
        catch (Exception e)
        {
            if(check)return 14;
            MessageBox.Show(
                "安装界面未能打开。请关闭安装器后重试。\n\n" + e.GetBaseException().Message,
                "Mimi-mods 安装器",MessageBoxButton.OK,MessageBoxImage.Information
            );
            return 15;
        }
    }
}

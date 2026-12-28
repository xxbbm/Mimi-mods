using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;

namespace PadMapping
{
    internal enum BusState
    {
        Missing,
        Ready,
        Unavailable,
        Restart,
    }

    internal static class BusSetup
    {
        const string Digest = "89220A7865076B342892F98865F3499FB7C4CFD673159E89D352C360FD014C6A";
        internal static bool Bundled
        {
            get
            {
                return Array.IndexOf(typeof(BusSetup).Assembly.GetManifestResourceNames(), "Pad.ViGEmBus") >= 0;
            }
        }

        internal static BusState Detect()
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\ViGEmBus"))
                {
                    if (key == null)
                    {
                        if (File.Exists(Path.Combine(Environment.SystemDirectory, @"drivers\ViGEmBus.sys")))
                            return BusState.Unavailable;
                        return BusState.Missing;
                    }
                }
                PadFactory.Probe();
                return BusState.Ready;
            }
            catch
            {
                return BusState.Unavailable;
            }
        }

        static void Verify(Stream input)
        {
            using (var sha = SHA256.Create())
            {
                if (BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "") != Digest)
                    throw new InvalidDataException("驱动安装包未通过完整性校验，已停止安装。");
            }
        }

        static int Launch(ProcessStartInfo info)
        {
            using (var proc = Process.Start(info))
            {
                if (proc == null)
                    throw new InvalidOperationException("无法启动 ViGEmBus 安装程序。");
                proc.WaitForExit();
                return proc.ExitCode;
            }
        }

        static int ExtractAndRun(Func<ProcessStartInfo, int> run)
        {
            string dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MMSJDY",
                "ModManager",
                "ViGEm-" + Guid.NewGuid().ToString("N")
            );
            string file = Path.Combine(dir, "ViGEmBus_1.22.0_x64_x86_arm64.exe");
            Directory.CreateDirectory(dir);
            bool created = false;
            try
            {
                using (var source = typeof(BusSetup).Assembly.GetManifestResourceStream("Pad.ViGEmBus"))
                {
                    if (source == null)
                        throw new FileNotFoundException("没有找到内置驱动安装包。");
                    Verify(source);
                    source.Position = 0;
                    using (var output = File.Open(file, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        created = true;
                        source.CopyTo(output);
                        output.Flush(true);
                    }
                }
                using (var locked = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    Verify(locked);
                    return run(
                        new ProcessStartInfo(file, "/exenoui /passive /norestart")
                        {
                            UseShellExecute = true,
                            Verb = "runas",
                            WorkingDirectory = dir,
                        }
                    );
                }
            }
            finally
            {
                if (created)
                    try
                    {
                        File.Delete(file);
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                try
                {
                    Directory.Delete(dir, false);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        internal static BusState Install()
        {
            var before = Detect();
            if (before != BusState.Missing)
                return before;
            int result;
            try
            {
                result = ExtractAndRun(Launch);
            }
            catch (Win32Exception e)
            {
                if (e.NativeErrorCode == 1223)
                    throw new OperationCanceledException();
                throw;
            }
            if (result == 0 || result == 3010 || result == 1641)
            {
                for (int i = 0; i < 12; i++)
                {
                    if (Detect() == BusState.Ready)
                        return BusState.Ready;
                    Thread.Sleep(400);
                }
            }
            return Result(result, Detect());
        }

        static BusState Result(int code, BusState after)
        {
            if (after == BusState.Ready)
                return after;
            if (code == 3010 || code == 1641)
                return BusState.Restart;
            if (code == 1223 || code == 1602)
                throw new OperationCanceledException();
            if (code == 0)
                return BusState.Unavailable;
            throw new InvalidOperationException("驱动安装未完成，错误码 " + code + "。请检查管理员权限。");
        }
    }

    internal sealed partial class Editor
    {
        BusState bus;
        Button installBus;
        TextBlock busLabel;
        bool installing;

        void AddDriver(Grid title)
        {
            busLabel = Text("", 13, "Muted", true);
            installBus = Btn("", DriverClick);
            installBus.Margin = Gap(10, 0, 0, 0);
            var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = Gap(0, 0, 18, 0) };
            line.Children.Add(busLabel);
            line.Children.Add(installBus);
            Grid.SetColumn(status, 2);
            Grid.SetColumn(slot, 3);
            Place(title, line, 1);
            bus = BusSetup.Detect();
        }

        void ShowDriver()
        {
            bool reverse = p.Mode == 1,
                missing = bus == BusState.Missing,
                ready = bus == BusState.Ready;
            ((StackPanel)busLabel.Parent).Visibility = reverse ? Visibility.Collapsed : Visibility.Visible;
            busLabel.Text =
                installing ? "正在安装 ViGEmBus…"
                : ready ? "ViGEmBus 已就绪"
                : missing ? "未安装 ViGEmBus"
                : bus == BusState.Restart ? "驱动需要重启"
                : "ViGEmBus 未就绪";
            Resource(
                busLabel,
                TextBlock.ForegroundProperty,
                ready ? "Good"
                    : installing ? "Muted"
                    : "Accent"
            );
            installBus.Visibility = ready || installing || Enabled ? Visibility.Collapsed : Visibility.Visible;
            installBus.Content = missing && BusSetup.Bundled ? "一键安装驱动" : "重新检测";
            installBus.ToolTip =
                missing && BusSetup.Bundled
                    ? "使用内置的 ViGEmBus 1.22.0 离线安装包，需要管理员授权。"
                    : "重新检查驱动服务和连接状态";
            AutomationProperties.SetName(installBus, installBus.Content.ToString());
            if (!reverse && !ready && !Enabled)
            {
                toggle.IsEnabled = false;
                hint.Text =
                    installing ? "请在 Windows 提示中允许安装。安装结束后会自动检测驱动。"
                    : missing && !BusSetup.Bundled ? "键鼠转手柄需要另行安装 ViGEmBus 1.22.0，安装后请重新检测。"
                    : missing ? "内置 ViGEmBus 1.22.0，可离线安装。请在 Windows 提示中允许安装，完成后会自动检测。"
                    : bus == BusState.Restart ? "请重启电脑后再启用键鼠转手柄。手柄转键鼠不需要此驱动。"
                    : "检测到驱动文件或服务，但连接失败。请重启电脑，检查设备管理器后重新检测。";
            }
        }

        void DriverClick()
        {
            if (installing || Enabled || p.Mode != 0)
                return;
            bool requested = bus == BusState.Missing;
            bus = BusSetup.Detect();
            if (!BusSetup.Bundled || !requested || bus != BusState.Missing)
            {
                Refresh("", false);
                return;
            }
            installing = true;
            Refresh("正在准备离线安装包…", false);
            ((UIElement)dialog.Content).IsEnabled = false;
            var job = new BackgroundWorker();
            job.DoWork += delegate(object sender, DoWorkEventArgs args)
            {
                args.Result = BusSetup.Install();
            };
            job.RunWorkerCompleted += delegate(object sender, RunWorkerCompletedEventArgs args)
            {
                installing = false;
                ((UIElement)dialog.Content).IsEnabled = true;
                if (args.Error != null)
                {
                    bus = BusSetup.Detect();
                    Refresh(
                        args.Error is OperationCanceledException
                            ? "已取消安装，可再次点击安装。"
                            : args.Error.Message,
                        true
                    );
                    return;
                }
                bus = (BusState)args.Result;
                Refresh(
                    bus == BusState.Ready ? "驱动已就绪，可以启用映射。"
                        : bus == BusState.Restart ? "安装完成，请重启电脑。"
                        : "驱动尚未就绪，请重启后重新检测。",
                    bus != BusState.Ready
                );
            };
            job.RunWorkerAsync();
        }
    }
}

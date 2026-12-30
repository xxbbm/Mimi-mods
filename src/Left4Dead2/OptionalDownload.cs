using System;
using System.ComponentModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

internal partial class Studio
{
    internal sealed partial class L4Page
    {
        void UpdateDownloadButton()
        {
            var file = PackWindow.InspectOptional();
            bool installed = file.pack;
            string label = file.packIssue != null ?
                (file.packIssue == "unreadable" ? "资源包无法读取" : "资源包损坏") : installed ? "一键安装推荐模组" : "下载模组包";
            var content = (StackPanel)recommended.Content;
            ((TextBlock)content.Children[1]).Text = label;
            recommended.IsEnabled = !running && (!installed || supported && root.Length > 0);
            Studio.Tip(
                recommended,
                file.packIssue != null ? PackWindow.Recovery(file.packIssue) :
                installed ? "选择冲突组合、自动安装并排序" : "下载求生之路 2 模组包，约 2.77 GB"
            );
            AutomationProperties.SetName(recommended, label);
        }

        void OfferDownload()
        {
            var file = PackWindow.InspectOptional();
            if (file.packIssue != null)
            {
                s.Alert("请检查资源包", PackWindow.Recovery(file.packIssue));
                UpdateDownloadButton();
                return;
            }
            if (
                !s.Ask(
                    "下载求生之路 2 模组包？",
                    "需要约 2.77 GB 空间，将保存在启动器旁边。\n下载后可自由挑选模组，确认安装前不会改动游戏文件。",
                    "开始下载"
                )
            )
                return;

            var panel = new StackPanel { Margin = new Thickness(25, 22, 25, 22) };
            var status = Studio.T("正在准备下载", 18, "Txt", true);
            var details = Studio.T("可以随时暂停，稍后继续。", 13, "Dim");
            var track = new ProgressBar
            {
                Minimum = 0,
                Maximum = 100,
                Height = 8,
                Margin = new Thickness(0, 21, 0, 12),
                BorderThickness = new Thickness(0),
            };
            track.SetResourceReference(Control.ForegroundProperty, "Accent");
            track.SetResourceReference(Control.BackgroundProperty, "Well");
            var dialog = new Window
            {
                Title = "Mimi-mods · 求生之路 2",
                Owner = s,
                Width = 410,
                SizeToContent = SizeToContent.Height,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ResizeMode = ResizeMode.CanMinimize,
                FontFamily = s.FontFamily,
                Content = panel,
            };
            dialog.SetResourceReference(Window.BackgroundProperty, "Bg");
            using (var stop = new CancellationTokenSource())
            {
                bool verified = false, finished = false,
                    downloading = false;
                string message = null;
                var pause = Studio.Btn(
                    "暂停下载",
                    delegate
                    {
                        dialog.Close();
                    },
                    "Soft"
                );
                pause.Margin = new Thickness(0, 22, 0, 0);
                pause.HorizontalAlignment = HorizontalAlignment.Right;
                DawnUI.Button(pause, "soft");
                panel.Children.Add(status);
                panel.Children.Add(track);
                panel.Children.Add(details);
                panel.Children.Add(pause);
                dialog.Closing += delegate(object sender, CancelEventArgs e)
                {
                    if (finished)
                        return;
                    e.Cancel = true;
                    pause.IsEnabled = false;
                    status.Text = "正在保存进度…";
                    stop.Cancel();
                };
                dialog.ContentRendered += async delegate
                {
                    if (downloading)
                        return;
                    downloading = true;
                    try
                    {
                        await Task.Run(
                            () =>
                                Downloader.AddOptional(
                                    (bytes, total, text) =>
                                    {
                                        dialog.Dispatcher.BeginInvoke(
                                            new Action(
                                                delegate
                                                {
                                                    if (stop.IsCancellationRequested || finished)
                                                        return;
                                                    track.Value = 100.0 * bytes / total;
                                                    status.Text = text;
                                                    details.Text = String.Format(
                                                        "{0:0.00} / {1:0.00} GB    ·    {2:0}%",
                                                        bytes / 1e9,
                                                        total / 1e9,
                                                        Math.Floor(track.Value)
                                                    );
                                                }
                                            )
                                        );
                                    },
                                    stop.Token
                                )
                        );
                        verified = true;
                    }
                    catch (OperationCanceledException) { }
                    catch (UnauthorizedAccessException)
                    {
                        message = "当前文件夹不能写入，请将启动器放到可写文件夹后重试。";
                    }
                    catch (Exception ex)
                    {
                        if (!stop.IsCancellationRequested)
                            message = ex.Message;
                    }
                    finally
                    {
                        finished = true;
                        dialog.Close();
                    }
                };
                dialog.ShowDialog();
                UpdateDownloadButton();
                if (message != null)
                    s.Alert("下载暂未完成", message);
                else if (verified && PackWindow.HasOptional)
                    Say("资源包已验证，可选择想要的模组并安装。", "Good");
                else
                    Say("下载已暂停。再次点击「下载模组包」即可继续。", "Accent");
            }
        }
    }
}

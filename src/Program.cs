using System;
using System.Threading;
using System.Windows;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using (Mutex mutex = new Mutex(false, "Local\\MMSJDY_Backrooms_Offline_v4"))
        {
            bool flag = false;
            try
            {
                try
                {
                    flag = mutex.WaitOne(0);
                }
                catch (AbandonedMutexException)
                {
                    flag = true;
                }
                if (!flag)
                {
                    Studio.TrayHost.WakeExisting();
                    return;
                }
                Package.Load();
                System.Windows.Application application = new System.Windows.Application();
                Studio.Setup();
                string settings = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "MMSJDY",
                    "ModManager"
                );
                bool classic = Array.Exists(Environment.GetCommandLineArgs(), a => a == "--classic");
                application.Run(classic ? new Studio(settings) : DesktopRuntime.Create(settings));
            }
            catch (Exception ex2)
            {
                System.Windows.MessageBox.Show(
                    ex2.GetBaseException().Message,
                    "模组管理器",
                    MessageBoxButton.OK,
                    MessageBoxImage.Hand
                );
            }
            finally
            {
                if (flag)
                {
                    mutex.ReleaseMutex();
                }
            }
        }
    }
}

using System;
using System.Threading;
using System.Windows;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        bool remove = Array.Exists(Environment.GetCommandLineArgs(), a => a == "--uninstall");
        string signalName=@"Local\Mimi.RequestRemoval."+MimiInstall.Id(AppDomain.CurrentDomain.BaseDirectory);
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
                    if(remove)
                    {
                        try {using(var signal=EventWaitHandle.OpenExisting(signalName))signal.Set();}
                        catch(WaitHandleCannotBeOpenedException)
                        {MessageBox.Show("请先退出正在运行的另一份 Mimi-mods。","Mimi-mods");}
                    }
                    else Studio.TrayHost.WakeExisting();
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
                ManagedGames.Profile=settings;
                using(var request=new EventWaitHandle(false,EventResetMode.AutoReset,signalName))
                {
                    var listen=ThreadPool.RegisterWaitForSingleObject(request,delegate(object state,bool timeout){
                        if(!application.Dispatcher.HasShutdownStarted)
                            application.Dispatcher.BeginInvoke(new Action(()=>{
                                if(RemovalWindow.FocusExisting())return;
                                var window=application.MainWindow;
                                var modern=window as Studio.DesktopWindow;
                                if(modern!=null)modern.RequestRemoval();
                                var legacy=window as Studio;
                                if(legacy!=null)legacy.RequestRemoval();
                            }));
                    },null,-1,false);
                    try
                    {
                        if(remove)
                        {
                            var dialog=new RemovalWindow(null,null,null,null,
                                new InterfacePreferences(settings).Get("setupNight")=="on");
                            application.Run(dialog);
                        }
                        else application.Run(classic ? new Studio(settings) : DesktopRuntime.Create(settings));
                    }
                    finally {listen.Unregister(null);}
                }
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

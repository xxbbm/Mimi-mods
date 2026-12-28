using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

internal partial class Studio
{
    // Give Windows Attachment Services the source URL and local file. Never
    // suppress SmartScreen, elevation or security prompts. No elevation verb.
    [ComImport, Guid("73DB1241-1E85-4581-8E4F-A81E1D0F8C57"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAttachment
    {
        void SetClientTitle([MarshalAs(UnmanagedType.LPWStr)]string title);
        void SetClientGuid(ref Guid id);
        void SetLocalPath([MarshalAs(UnmanagedType.LPWStr)]string path);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)]string name);
        void SetSource([MarshalAs(UnmanagedType.LPWStr)]string url);
        void SetReferrer([MarshalAs(UnmanagedType.LPWStr)]string url);
        void CheckPolicy();
        void Prompt(IntPtr owner,uint prompt,out uint action);
        void Save();
    }

    static void MarkDownload(ReleaseUpdate item,string path)
    {
        var type=Type.GetTypeFromCLSID(new Guid("4125DD96-E03A-4103-8F70-E0597D803B9C"),true);
        var attachment=(IAttachment)Activator.CreateInstance(type);
        try
        {
            attachment.SetLocalPath(path);
            attachment.SetSource(item.Origin);
            attachment.Save();
        }
        finally { Marshal.FinalReleaseComObject(attachment); }
        if(!item.Matches(path)) throw new InvalidDataException("安装器校验失败，请重新下载。");
    }

    // Classic WPF fallback for computers without the WebView2 runtime.
    async void CheckClassicUpdate()
    {
        if(testing)return;
        try
        {
            var item=await Task.Run(()=>ReleaseUpdate.Check());
            if(item==null || !item.Newer || !IsLoaded || !IsVisible || busy || turning)return;
            if(!item.Ready){Alert("发现新版 "+item.Display,"安装器还没发布，请稍后再试。");return;}
            if(!Ask("发现新版 "+item.Display,"下载安装器到启动器所在文件夹？下载完成后由你决定何时安装。","下载更新"))return;
            if(busy || !IsLoaded)return;
            busy=true;
            try
            {
                string path=await Task.Run(()=>item.Download(AppDomain.CurrentDomain.BaseDirectory,i=>{},CancellationToken.None));
                MarkDownload(item,path);
                Alert("安装器已下载","退出启动器后，双击下面的安装器，选择原安装位置。\n\n"+path);
            }
            catch { Alert("未完成更新","请稍后重试，或从 https://mimi.pwpxx.top/ 获取新版安装器。"); }
            finally { busy=false; }
        }
        catch { /* Offline startup remains usable. */ }
    }

    internal sealed partial class DesktopWindow
    {
        Task<ReleaseUpdate> checking;
        ReleaseUpdate available, downloaded;
        string verifiedPath;

        async void CheckRelease(int id)
        {
            // This does not lock the application or take the file-operation slot.
            try
            {
                if(checking==null || checking.IsCompleted)
                    checking=Task.Run(()=>testMode?null:ReleaseUpdate.Check());
                var result=await checking;
                if(result!=null && result.Newer && (available==null || result.Number>=available.Number))
                    available=result;
                var update=available;
                Send(new {id, data=new {online=result!=null, version=update==null?null:update.Display,
                    ready=update!=null && update.Ready, saved=update!=null && update==downloaded}});
            }
            catch { Send(new {id,data=new {online=false}}); }
        }

        async Task<object> FetchRelease(string version)
        {
            var item=available;
            if(testMode || item==null || !item.Ready || !item.Newer || version!=item.Display)
                throw new InvalidOperationException("请重新检查更新。");
            using(var cts=new CancellationTokenSource())
            {
                download=cts;
                try
                {
                    string path=await Task.Run(()=>item.Download(AppDomain.CurrentDomain.BaseDirectory,Report,cts.Token));
                    cts.Token.ThrowIfCancellationRequested();
                    MarkDownload(item,path);
                    downloaded=item;
                    verifiedPath=path;
                    Report(100);
                    return new {file=Path.GetFileName(path),version=item.Display};
                }
                catch(UnauthorizedAccessException)
                {
                    throw new IOException("启动器所在文件夹不可写，请从官网下载新版安装器。");
                }
                catch(COMException)
                {
                    throw new IOException("Windows 未通过文件检查，请从官网下载新版安装器。");
                }
                finally { download=null; }
            }
        }

        void OpenRelease(int id,string version)
        {
            // Opening is a separate click. Recheck the held file, even after a
            // successful download. Only this instance's validated file is eligible.
            try
            {
                var item=downloaded;
                if(testMode || busy || item==null || item!=available || item.Display!=version || !item.Newer)
                    throw new InvalidOperationException();
                using(var held=File.Open(verifiedPath,FileMode.Open,FileAccess.Read,FileShare.Read))
                {
                    if(!item.Matches(verifiedPath)) throw new InvalidDataException();
                    var child=Process.Start(new ProcessStartInfo(verifiedPath)
                        {UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(verifiedPath)});
                    if(child==null)throw new IOException();
                    child.Dispose();
                }
                quit=true;
                Close();
            }
            catch
            {
                Send(new {id,error="没有打开安装器。请检查文件或重新下载，当前启动器仍可使用。"});
            }
        }
    }
}

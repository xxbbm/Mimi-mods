using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

// Windows holds a lock on the running launcher and the loaded WebView DLL.
// A stock Windows process handles only the last files, after the UI exits.
// No task, temp script, elevated process or startup entry is left behind.
internal sealed class ExitCleanup : IDisposable
{
    readonly Process helper;
    bool committed;
    ExitCleanup(Process process) { helper=process; }

    internal static async Task<ExitCleanup> Prepare(RemovalPlan plan,string complete,string failure)
    {
        if (!OwnedFiles.Eq.Equals(Assembly.GetExecutingAssembly().Location,plan.Exe)) throw new IOException("安装位置不一致。");
        string script;
        using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("Mimi.Finish"))
        using(var reader=new StreamReader(input,Encoding.UTF8))script=reader.ReadToEnd();
        if(script.Contains("\""))throw new InvalidDataException("收尾组件格式错误。");
#if REMOVAL_TESTS
        // The isolated harness can run while the user's actual launcher is open.
        if(plan.Live || plan.Registered || complete.Length>0)throw new InvalidOperationException();
        script=script.Replace(@"Local\MMSJDY_Backrooms_Offline_v4",@"Local\Mimi.RemoveTest."+MimiInstall.Id(plan.Folder))
            .Replace(MimiInstall.InstallGate,@"Local\Mimi.SetupTest."+MimiInstall.Id(plan.Folder))
            .Replace("if ($committed) {","if ($false) {");
#endif
        var start=new ProcessStartInfo{
            FileName=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe"),
            Arguments="-NoLogo -NoProfile -NonInteractive -STA -Command \""+script+"\"",
            WorkingDirectory=Environment.SystemDirectory,
            UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
        };
        var vars=start.EnvironmentVariables;
        using(var me=Process.GetCurrentProcess())vars["MIMI_FINISH_PARENT"]=me.Id.ToString();
        vars["MIMI_FINISH_DIGEST"]=plan.ImageHash;
        vars["MIMI_FINISH_ID"]=MimiInstall.Id(plan.Folder);
        vars["MIMI_FINISH_BROWSER"]=plan.Live && !plan.Shared && File.Exists(plan.Loader) &&
            OwnedFiles.Hash(plan.Loader)==RemovalPlan.LoaderHash ? "yes":"no";
        vars["MIMI_FINISH_REGISTERED"]=plan.Live && plan.Registered ? "yes":"no";
        vars["MIMI_FINISH_SUCCESS"]=complete;
        vars["MIMI_FINISH_ERROR"]=failure;
        var process=Process.Start(start);
        var job=new ExitCleanup(process);
        try
        {
            var answer=process.StandardOutput.ReadLineAsync();
            if(await Task.WhenAny(answer,Task.Delay(20000))!=answer || await answer!="READY" || process.HasExited)
                throw new IOException("无法启动 Windows 卸载组件。请确认 Windows PowerShell 可用后重试。");
            return job;
        }
        catch {job.Dispose();throw;}
    }

    internal void Complete()
    {
        if(helper.HasExited)throw new IOException("卸载组件已关闭，请重新尝试。");
        helper.StandardInput.WriteLine("complete");
        helper.StandardInput.Flush();
        committed=true;
    }

    public void Dispose()
    {
        try { helper.StandardInput.Close(); } catch(IOException){}
        if(!committed) try { helper.WaitForExit(2000); } catch(InvalidOperationException){}
        helper.Dispose();
    }
}

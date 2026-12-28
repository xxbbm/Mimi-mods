using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Web.WebView2.Core;

internal partial class Studio
{
    internal sealed partial class DesktopWindow
    {
        async Task Check(string condition, string action)
        {
            string last = "";
            for (int i=0;i<45;i++)
            {
                last = await browser.ExecuteScriptAsync("(()=>{try{return Boolean("+condition+")}catch(e){return e.message}})()");
                if (last == "true") return;
                await Task.Delay(45);
            }
            string context = await browser.ExecuteScriptAsync(
                "[document.body.innerText.slice(-360),typeof gameErrors!=='undefined'?gameErrors:null,typeof S!=='undefined'?S.page:null]");
            throw new Exception(action+" failed. "+last+" "+context);
        }

        async Task ExecuteScript(string code)
        {
            string status = await browser.ExecuteScriptAsync("(()=>{try{"+code+";return true}catch(e){return e.stack}})()");
            if (status != "true") throw new Exception(code+": "+status);
        }

        async Task Snapshot(string name)
        {
            if (String.IsNullOrEmpty(DesktopTests.Pictures)) return;
            await Task.Delay(640);
            using (var file = File.Create(Path.Combine(DesktopTests.Pictures,name+".png")))
                await browser.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
        }

        partial void OnReady()
        {
            if (testMode) RunChecks();
        }

        async void RunChecks()
        {
            try
            {
                await Task.Delay(180);
                await Check("initialized && !workspace.inert && S.page==='back' && !topDialog() && !gameErrors.keys","initial state");
                await Check("many('#deck .tile').length===12 && L4.length===93 && DATA.licenses.length===8","catalog");
                await Check("!document.querySelector('#preview') && !window.startTour && !window.seeSetup","release-only build");
                await Check("DATA.kb.length===S.keys.data.length && S.pad.maps[0].length===24","settings");
                Console.WriteLine("PASS desktop runtime, offline interface, native messaging, real key and mod catalogs");
                for (int night=0;night<=1;night++)
                {
                    if (night==1)
                    {
                        await ExecuteScript("run('night')");
                        await Check("S.look.night && ring.dir===0 && root.dataset.night==='1'","night");
                    }
                    foreach(var id in new[]{"back","keys","look","left","pad","macro"})
                    {
                        if (id=="pad") await ExecuteScript("go('back',{instant:true})");
                        await ExecuteScript("go('"+id+"',{instant:true})");
                        await Check("S.page==='"+id+"' && !topDialog() && !(home.hidden && !sub.innerText)","view "+id);
                        await Snapshot(id+(night==1?"-night":""));
                    }
                    await ExecuteScript("go('back',{instant:true})");
                }
                await ExecuteScript("run('night');settleTheme();go('back',{instant:true});pick('#deck .tile:nth-child(2)').click()");
                await Check("S.back.chosen.includes(1)","card selection");
                await ExecuteScript("go('keys',{instant:true});S.keys.idx=0;addBinding('F9');run('keySave');run('accept')");
                await Check("!appBusy && S.keys.backup && !S.keys.dirty.length && S.keys.data[0].includes('F9')","save key");
                await ExecuteScript("run('keyBackup');run('accept')");
                await Check("!appBusy && !S.keys.data[0].includes('F9')","restore key");
                await ExecuteScript("go('pad');S.pad.maps[1][2]='F';S.pad.maps[0][3]='滚轮向上';renderPad(false);run('padSave')");
                await Check("!appBusy&&!S.pad.dirty && !topDialog()","save pad");
                var padData=PadMapping.Profile.Load(Path.Combine(settings,"backrooms-pad-v1.txt"));
                if(padData.Keys[0][3]!=256||padData.Keys[1][2]!=70)throw new Exception("Pad direction round trip");
                await ExecuteScript("go('macro');run('macroSave')");
                await Check("!appBusy&&!S.macro.dirty&&!topDialog()","save macro");
                if(pad.macros.saved==null||pad.macros.saved.Count==0)throw new Exception("No presets");
                await ExecuteScript("go('left');run('recommend')");
                await Check("many('select',topDialog().el).length===18","recommended choices");
                await ExecuteScript("closeDialog(true);go('look');run('credits');run('license/7')");
                await Check("topDialog().el.innerText.includes('Nefarius')","driver credits");
                Console.WriteLine("PASS six pages in both modes, real Input.ini undo, pad and macro persistence, recommendations and credits");
            }
            catch (Exception e) { Console.Error.WriteLine(e); Environment.ExitCode=1; }
            finally { quit=true; Close(); }
        }
    }
}

internal static class DesktopTests
{
    internal static string Pictures;

    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            if (args.Length > 0 && !String.IsNullOrWhiteSpace(args[0]))
                Pictures=Directory.CreateDirectory(args[0]).FullName;
            string settings=Path.Combine(Path.GetTempPath(),"Mimi-UI-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(settings);
            Console.WriteLine("Isolated desktop test folder: "+settings);
            Package.Load();
            var application=new Application();
            Studio.Setup();
            var window=DesktopRuntime.Create(settings,true);
            window.ShowInTaskbar=false;
            window.ShowActivated=false;
            window.WindowStartupLocation=WindowStartupLocation.Manual;
            window.Left=SystemParameters.VirtualScreenLeft-window.Width-24;
            window.Top=SystemParameters.VirtualScreenTop;
            application.Run(window);
            return Environment.ExitCode;
        }
        catch(Exception ex){ Console.Error.WriteLine(ex); return 1; }
    }
}

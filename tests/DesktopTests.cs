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
                "[document.documentElement.lang,document.body.innerText.slice(-370),typeof gameErrors!=='undefined'?gameErrors:null,typeof S!=='undefined'?S.page:null]");
            throw new Exception(action+" failed. "+last+" "+context);
        }

        async Task ExecuteScript(string code)
        {
            string status = await browser.ExecuteScriptAsync("(()=>{try{"+code+";return true}catch(e){return e.stack}})()");
            if (status != "true") throw new Exception(code+": "+status);
        }

        async Task TestCrashPreview(bool sample)
        {
            string src=Path.Combine(settings,@"EscapeTheBackrooms\Saved\Crashes\fixture");
            if(sample)
            {
                Directory.CreateDirectory(src);
                File.WriteAllText(Path.Combine(src,"CrashContext.runtime-xml"),
                    "<FGenericCrashContext><RuntimeProperties><GameName>UE4-EscapeTheBackrooms</GameName>"+
                    "<LoginId>private-ID</LoginId><ErrorMessage>EXCEPTION_ACCESS_VIOLATION reading address 0x0000000000000058</ErrorMessage>"+
                    "<SecondsSinceStart>74</SecondsSinceStart><PCallStack>UE4SS 0x7ff900000 + beea</PCallStack>"+
                    "</RuntimeProperties></FGenericCrashContext>");
                Directory.CreateDirectory(Path.Combine(settings,"CrashDumps"));
                File.WriteAllText(Path.Combine(settings,@"CrashDumps\left4dead2.exe.778.dmp"),"never-share");
            }
            await Check("!!pick('[data-a=exportCrashes]') && pick('[data-a=exportCrashes]').getBoundingClientRect().bottom<innerHeight","crash export entry");
            await ExecuteScript("pick('[data-a=exportCrashes]').click()");
            await Check("!appBusy && !!topDialog()?.el.querySelector('.crashSummary')","report preview");
            var condition=sample?"s.includes('UE4SS+BEEA') && s.includes('求生之路 2　1 条')":"s.includes('逃离后室　0 条') && s.includes('求生之路 2　0 条')";
            await Check("(()=>{const s=pick('.crashSummary').textContent;return !s.includes('private-ID')&&!s.includes('never-share')&&"+condition+"})()","report data");
            if(Directory.Exists(Path.Combine(settings,"TestDesktop")))throw new Exception("silent file export");
            await Snapshot(sample?"crash-review":"crash-empty");
            if(sample)
            {
                await ExecuteScript("pick('[data-a=saveCrashes]').click()");
                await Check("!appBusy && !!pick('[data-a=showCrashes]') && pick('.savedName').innerText.endsWith('.txt')","save report");
                var report=Directory.GetFiles(Path.Combine(settings,"TestDesktop"),"*.txt").Single();
                if(File.ReadAllText(report)!=summary.Text || File.ReadAllText(report).Contains("private-ID"))
                    throw new Exception("export contents");
                await Snapshot("crash-saved");
                await ExecuteScript("pick('[data-a=showCrashes]').click()");
                await Check("!appBusy","show file (isolated)");
                await ExecuteScript("pick('[data-a=copyCrashes]').click()");
                await Check("!appBusy","copy report (isolated)");
            }
            await ExecuteScript("closeDialog(true,true);toast('')");
            await Check("!!topDialog()?.el.querySelector('.preferences')","back to preferences");
            Console.WriteLine("PASS MM crash report, "+(sample?"both games, reviewed save, redaction and actions":"no matches, no write"));
        }

        async Task TestRemovalPreview(string picture)
        {
            await Check("!!pick('[data-a=removeApp]') && pick('[data-a=removeApp]').getBoundingClientRect().bottom<innerHeight","visible uninstall entry");
            await ExecuteScript("pick('[data-a=removeApp]').click()");
            for(int i=0;i<30 && !RemovalWindow.Active;i++)await Task.Delay(70);
            var prompt=Application.Current.Windows.OfType<RemovalWindow>().Single();
            await Task.Delay(320);
            if(!prompt.IsVisible || prompt.ActualHeight<200 || IsEnabled)throw new Exception("native uninstall dialog");
            if(!String.IsNullOrEmpty(DesktopTests.Pictures))
            {
                var image=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(prompt.ActualWidth),
                    (int)Math.Ceiling(prompt.ActualHeight),96,96,System.Windows.Media.PixelFormats.Pbgra32);
                image.Render(prompt);
                var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
                png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
                using(var file=File.Create(Path.Combine(DesktopTests.Pictures,picture+".png"))) png.Save(file);
            }
            prompt.Close();
            if(RemovalWindow.Active || !IsEnabled)throw new Exception("cancel did not return to settings");
            await Check("topDialog().el.innerText.includes('卸载 Mimi-mods')","cancel preserved settings");
            Console.WriteLine("PASS "+picture+" native removal preview, cancellation and no changes");
        }

        async Task Snapshot(string name)
        {
            if (String.IsNullOrEmpty(DesktopTests.Pictures)) return;
            await Task.Delay(640);
            using (var file = File.Create(Path.Combine(DesktopTests.Pictures,name+".png")))
                await browser.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,file);
        }

        async Task Lesson(string id,int count)
        {
            await ExecuteScript("run('nav/"+id+"')");
            await Check("tutorial?.id==='"+id+"' && tutorial.automatic && workspace.inert","first "+id);
            await ExecuteScript("window.beforeLesson=JSON.stringify([S.pad.maps,S.macro.macros,S.keys.dirty]);");
            for(int i=0;i<count;i++)
            {
                await Check("tutorial?.index==="+i+" && tutorial.steps.length==="+count+" && !S.pad.enabled && !S.macro.active && !appBusy","safe "+id+" "+i);
                await Snapshot("lesson-"+id+"-"+(i+1));
                await Check("(()=>{const a=pick('.guideFocus').getBoundingClientRect(),b=pick('.guideCard').getBoundingClientRect();return a.width>4 && a.height>4 && b.width>4 && (a.bottom<b.top||a.top>b.bottom||a.right<b.left||a.left>b.right)})()","spotlight "+id+" "+i);
                await ExecuteScript("pick('[data-a=guideNext]').click()");
            }
            await Check("!tutorial && !topDialog() && !workspace.inert && window.beforeLesson===JSON.stringify([S.pad.maps,S.macro.macros,S.keys.dirty])","no changes during "+id);
            await ExecuteScript("go('back',{instant:true});run('nav/"+id+"')");
            await Check("!tutorial && !topDialog()","no repeated prompt for "+id);
            await ExecuteScript("go('back',{instant:true});pick('.brand').click();run('reviewGuide/"+id+"')");
            await Check("tutorial.id==='"+id+"' && tutorial.index===0 && !tutorial.automatic","replay "+id);
            await ExecuteScript("run('guideSkip');toast('')");
            await Check("S.page==='back' && !tutorial","restore previous page");
        }

        async Task Languages(InterfacePreferences preferences)
        {
            await ExecuteScript("pick('.brand').click();many('.prefLang button',topDialog().el)[2].click()");
            await Check("document.documentElement.lang==='en' && topDialog().el.innerText.includes('Settings') && topDialog().el.innerText.includes('Replay')","switch to English");
            await Snapshot("settings-en");
            await ExecuteScript("run('dismiss');window.languageData=JSON.stringify([S.keys.data,S.pad.maps,S.macro.macros])");
            foreach(var id in new[]{"back","pad","macro","keys","left","look"})
            {
                await ExecuteScript("go('"+id+"',{instant:true})");
                await Check("S.page==='"+id+"' && !topDialog() && !/[一-龥]/.test(pick('#heading').innerText)","English title "+id);
                await Snapshot(id+"-en");
                if(id=="back" || id=="pad" || id=="macro")
                {
                    await ExecuteScript("startGuide(false,'"+id+"')");
                    int n=id=="back"?6:id=="pad"?5:7;
                    for(int i=0;i<n;i++)
                    {
                        await Check("tutorial?.index==="+i+" && !/[一-龥]/.test(pick('.guideCard').innerText)","English tour "+id+" "+i);
                        if(i==1) await Snapshot(id+"-guide-en");
                        await ExecuteScript("run('guideNext')");
                    }
                }
            }
            await Check("window.languageData===JSON.stringify([S.keys.data,S.pad.maps,S.macro.macros]) && !appBusy && !S.macro.active && !S.pad.enabled","translations leave data unchanged");
            if(preferences.Get("language")!="en") throw new Exception("English preference was not persisted");
            await ExecuteScript("go('back',{instant:true});pick('.brand').click();many('.prefLang button',topDialog().el)[1].click()");
            await Check("document.documentElement.lang==='zh-TW' && topDialog().el.innerText.includes('設定') && topDialog().el.innerText.includes('巨集')","traditional Chinese");
            await Snapshot("settings-tw");
            await ExecuteScript("many('.prefLang button',topDialog().el)[0].click();run('dismiss')");
            await Check("document.documentElement.lang==='zh-CN' && pick('#heading').innerText.includes('模组库') && S.back.chosen.join()==='0,6,7'","restore Chinese");
            Console.WriteLine("PASS three languages, live translation of all 18 steps and original binding data");
        }

        async Task UpdateScenarios()
        {
            // A controlled bridge simulates a future release, without network,
            // file writes, launching processes or stopping the test application.
            await ExecuteScript("window.actualInvoke=invoke;window.requests=[];window.fixture={online:true,version:'4.11.3',ready:true,saved:false};invoke=async(a,d)=>{requests.push(a);if(a==='checkRelease')return fixture;if(a==='downloadRelease')return {version:d.value};throw Error(a)};environment.updates.check(false)");
            await Check("!pick('#updateChip').hidden && pick('#updateChip').innerText.includes('4.11.3') && !topDialog() && requests.join()==='checkRelease'","background update check without automatic download");
            await Snapshot("update-badge");
            await ExecuteScript("pick('#updateChip').click()");
            await Check("topDialog().el.innerText.includes('下载更新') && requests.length===1","review before any download");
            await Snapshot("update-review");
            await ExecuteScript("run('dismiss');pick('.brand').click();pick('.checkNow',topDialog().el).click()");
            await Check("topDialog().el.innerText.includes('稍后再说') && requests.length===1","defer and reopen from settings");
            await ExecuteScript("run('accept')");
            await Check("!appBusy && topDialog().el.innerText.includes('退出并打开安装器') && requests.join()==='checkRelease,downloadRelease'","download on explicit action, no auto-run");
            await Snapshot("update-downloaded");
            await ExecuteScript("cleanDialogs();S.pad.dirty=true;pick('#updateChip').click()");
            await Check("topDialog().el.innerText.includes('未保存') && !pick('[data-a=accept]',topDialog().el) && requests.length===2","protect unsaved work before restart");
            await ExecuteScript("S.pad.dirty=false;cleanDialogs();invoke=actualInvoke;pick('#updateChip').hidden=true");
            Console.WriteLine("PASS update notice, defer, manual download, no automatic execution and unsaved edits");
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
                await Check("initialized && workspace.inert && tutorial?.index===0 && S.page==='back' && topDialog()?.options.locked","first launch");
                await ExecuteScript("hostData({kind:'located',page:'back',data:{dir:'D:/SteamLibrary',installed:[]}})");
                await Check("tutorial?.index===0 && pick('.guideCard').innerText.includes('确认游戏目录') && pick('.pathbar').innerText.includes('SteamLibrary') && workspace.inert","background scan during tour");
                await ExecuteScript("hostData({kind:'located',page:'back',data:{dir:'',installed:[]}})");
                await Snapshot("guide-first");
                await ExecuteScript("document.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape'})); pick('.guideLayer').click(); pick('#deck .tile:nth-child(2)').click()");
                await Check("tutorial.index===0 && workspace.inert && !S.back.chosen.includes(1)","no click-through or automatic advancement");
                await ExecuteScript("pick('[data-a=guideNext]').click()");
                await Check("tutorial.index===1 && !pick('[data-a=guideBack]').hidden","next");
                await Snapshot("guide-cards");
                await Task.Delay(120);
                if(new InterfacePreferences(settings).Get("guide")!="step1") throw new Exception("Unfinished lesson was not persisted");
                await ExecuteScript("closeDialog(true,true);startGuide(true,'back')");
                await Check("tutorial?.index===1 && workspace.inert","resume interrupted guide");
                await ExecuteScript("pick('[data-a=guideBack]').click();pick('[data-a=guideSkip]').click()");
                await Check("!topDialog() && !tutorial && !workspace.inert","skip");
                await ExecuteScript("toast('');pick('.brand').click()");
                await Snapshot("settings");
                await TestRemovalPreview("uninstall");
                await TestCrashPreview(false);
                await Check("topDialog().el.innerText.includes('重看教程')","settings open");
                var preferences = new InterfacePreferences(settings);
                if(preferences.Get("guide")!="skipped") throw new Exception("Failed to persist skip");
                await ExecuteScript("pick('[data-a=reviewGuide]').click()");
                for(int step=0;step<6;step++)
                {
                    await Check("tutorial.index==="+step+" && workspace.inert","replay step "+step);
                    if(step>1)await Snapshot("guide-"+(step+1));
                    await ExecuteScript("pick('[data-a=guideNext]').click()");
                }
                await Check("!tutorial && S.back.chosen.join()==='0,6,7'","end guide");
                await ExecuteScript("pick('.brand').click();many('.prefLine .seg button')[0].click()");
                await Check("revealAfter===360","hover delay");
                await ExecuteScript("many('.prefLine .seg button')[1].click();pick('[data-a=prefNight]').click()");
                await Check("S.look.night && !ring.dir && revealAfter===680","night switch");
                await Snapshot("settings-night");
                await TestRemovalPreview("uninstall-night");
                await TestCrashPreview(true);
                await ExecuteScript("pick('[data-a=reviewGuide]').click();pick('[data-a=guideNext]').click()");
                await Snapshot("guide-cards-night");
                await ExecuteScript("pick('[data-a=guideNext]').click();pick('[data-a=guideNext]').click();pick('[data-a=guideNext]').click();pick('[data-a=guideNext]').click();pick('[data-a=guideNext]').click();run('night');settleTheme()");
                await Task.Delay(160);
                if(preferences.Get("guide")!="complete") throw new Exception("Failed to persist completion");
                Console.WriteLine("PASS first use, click gating, skip, MM settings, replay, completion and theme");
                await Check("initialized && !workspace.inert && S.page==='back' && !topDialog() && !gameErrors.keys","initial state");
                await Check("many('#deck .tile').length===12 && L4.length===93 && DATA.licenses.length===8","catalog");
                await Check("!document.querySelector('#preview') && !window.startTour && !window.seeSetup","release-only build");
                await Check("DATA.kb.length===S.keys.data.length && S.pad.maps[0].length===24","settings");
                Console.WriteLine("PASS desktop runtime, offline interface, native messaging, real key and mod catalogs");
                await Lesson("pad",5);
                await Lesson("macro",7);
                await ExecuteScript("go('pad',{instant:true});S.pad.maps[0][3]='G';renderPad(false);pick('.brand').click();run('reviewGuide/macro');run('guideSkip');toast('')");
                await Check("S.page==='pad' && S.pad.maps[0][3]==='G' && S.pad.dirty && !appBusy","replay preserves unsaved mapping");
                await ExecuteScript("discardPad();go('back',{force:true,instant:true});pick('.brand').click()");
                await Snapshot("settings-seen");
                await ExecuteScript("run('dismiss')");
                Console.WriteLine("PASS controller and macro tours, independent skip/replay and preservation of uncommitted edits");
                await Languages(preferences);
                await ExecuteScript("window.beforeMpTest=structuredClone(S.back);setBack({dir:'D:/Games/EscapeTheBackrooms',installed:Array.from({length:12},(_,i)=>i),scriptUpdate:true,undo:true,pending:false});go('back',{force:true,instant:true})");
                await Check("pick('#gamefoot .hint').innerText.includes('有联机修复待安装') && S.back.chosen.length===12 && !appBusy","pending multiplayer fix with identical selections");
                await Snapshot("multiplayer-update");
                await ExecuteScript("S.back.scriptUpdate=false;renderHere('back')");
                await Check("pick('#gamefoot .hint').innerText.includes('核对文件') && S.back.chosen.length===12","clear multiplayer fix after applying");
                await ExecuteScript("Object.assign(S.back,{scriptUpdate:false},window.beforeMpTest);delete window.beforeMpTest;renderHere('back')");
                Console.WriteLine("PASS multiplayer update status appears and clears without changing selections");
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
                await ExecuteScript("go('back',{instant:true})");
                await UpdateScenarios();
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
            string trial=Path.Combine(Path.GetTempPath(),"Mimi-UI-"+Guid.NewGuid().ToString("N"));
            string settings=Path.Combine(trial,@"Local\MMSJDY\ModManager");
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
            if(Environment.ExitCode==0)
            {
                var folder=Path.Combine(trial,"Mimi-mods");
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder,MimiInstall.App),"fixture");
                var plan=new RemovalPlan(folder,Path.Combine(trial,"Local"),Path.Combine(trial,"Desktop"));
                if(plan.Profile!=settings || !Directory.Exists(Path.Combine(settings,@"Browser\Profile")))
                    throw new Exception("test browser location");
                plan.Preflight();
                plan.Apply(delegate{});
                if(Directory.Exists(Path.Combine(settings,@"Browser\Profile")) || OwnedFiles.Hash(plan.Loader)!=RemovalPlan.LoaderHash)
                    throw new Exception("WebView data not cleaned or loaded component changed");
                Console.WriteLine("PASS real WebView profile removed after host exit, loaded DLL reserved for finalizer");
            }
            return Environment.ExitCode;
        }
        catch(Exception ex){ Console.Error.WriteLine(ex); return 1; }
    }
}

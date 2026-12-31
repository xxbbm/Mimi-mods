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
            await Check("document.documentElement.lang==='zh-CN' && pick('#heading').innerText.includes('模组库') && S.back.chosen.join()==='0,1,2,11'","restore Chinese");
            Console.WriteLine("PASS three languages, live translation of all 18 steps and original binding data");
        }

        async Task MenuPreferences()
        {
            string root=Path.Combine(Path.GetDirectoryName(settings),"MenuFixture");
            foreach(var path in new[]{GamePath.Exe,GamePath.Pak})
            {
                string file=Path.Combine(root,path);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file,"fixture");
            }
            string mods=Path.Combine(root,@"Binaries\Win64\ue4ss\Mods");
            string host=Directory.CreateDirectory(Path.Combine(mods,@"MMSHost\Scripts")).FullName;
            string guide=Directory.CreateDirectory(Path.Combine(mods,@"ETBGuide\Scripts")).FullName;
            string controls=Path.Combine(guide,"ETBControls.ini"),theme=Path.Combine(host,"MimiTheme.ini");
            var previous=back;
            await ExecuteScript(@"go('back',{instant:true});toast('');window.mmDir=S.back.dir;S.back.dir='';pick('.brand').click();
                window.mmHit=a=>pick('[data-a=""'+a+'""]',topDialog().el).click();
                window.mmPress=(code,key=code)=>document.dispatchEvent(new KeyboardEvent('keydown',{code,key,bubbles:true,cancelable:true}));
                window.mmSet=(i,n)=>{const slider=many('.mmRange input',topDialog().el)[i];slider.value=n;slider.dispatchEvent(new Event('input',{bubbles:true}))};
                window.mmOpen=()=>mmHit('menuOpen');
                window.mmValues=()=>many('.mmKey kbd',topDialog().el).map(k=>k.innerText).join();
                window.mmSizes=()=>many('.mmRange output',topDialog().el).map(o=>o.innerText).join();
                window.mmCards=()=>[0,1,11].every(i=>many('.brief,.keysLine',many('#deck .tile')[i]).every(el=>el.scrollWidth<=el.clientWidth));
                window.mmFit=()=>{const n=pick('.dialog-body',topDialog().el);return n.clientHeight>=n.scrollHeight&&n.clientWidth>=n.scrollWidth}");
            await Check("pick('.mmEntry',topDialog().el) && mmCards() && mmFit()","MM settings fit with original preferences");
            await Snapshot("mm-entry");
            await ExecuteScript("mmOpen()");
            await Check("topDialog().el.innerText.includes('选择游戏目录')","choose a folder first");
            back=new global::Manager(root);
            await ExecuteScript("closeDialog(true);S.back.dir='D:/Game';mmOpen()");
            await Check("topDialog().el.innerText.includes('尚未安装 MM 菜单')","missing host");
            File.WriteAllText(Path.Combine(host,"main.lua"),"-- legacy host");
            File.WriteAllText(Path.Combine(guide,"main.lua"),"-- MMKeys");
            await ExecuteScript("closeDialog(true);mmOpen()");
            await Check("topDialog().el.innerText.includes('版本过旧')","legacy host");
            File.WriteAllText(Path.Combine(host,"main.lua"),"-- MMChatWidth");
            File.WriteAllText(Path.Combine(guide,"main.lua"),"-- legacy guide");
            await ExecuteScript("closeDialog(true);mmOpen()");
            await Check("mmValues()==='' && mmSizes()==='100%,100%,100%' && topDialog().el.innerText.includes('新版自动寻路')","legacy guide");
            File.WriteAllText(Path.Combine(guide,"main.lua"),"-- MMKeys");
            await ExecuteScript("closeDialog(true);mmOpen()");
            await Check("mmValues()==='F1,M,B'&&mmFit()&&pick('[data-a=mmSave]',topDialog().el).disabled","MM shortcut defaults");
            await Snapshot("mm-settings");
            await ExecuteScript("mmHit('mmKey/9');mmPress('KeyO','o')");
            await Check("pick('.mmHint.warn',topDialog().el).innerText.includes('上移') && topDialog().gameKey","hidden key conflict");
            await Snapshot("mm-conflict");
            await ExecuteScript("mmPress('KeyM','m')");
            await Check("topDialog().el.innerText.includes('只用于后室导航')","reserved navigation");
            await ExecuteScript("mmPress('F3')");
            await Check("topDialog().el.innerText.includes('不支持')","reserved F3");
            await ExecuteScript("mmPress('KeyW','w')");
            await Check("mmValues()==='W,M,B' && topDialog().el.innerText.includes('默认键')","default game key warning");
            await ExecuteScript("mmHit('mmKey/0');mmPress('F1')");
            await Check("topDialog().el.innerText.includes('只用于房间管理')","reserved F1");
            await ExecuteScript("mmPress('KeyB','b')");
            await Check("topDialog().el.innerText.includes('已用于「武器商店」')","menu duplicate");
            await ExecuteScript("mmPress('Escape');mmSet(0,135);mmSet(1,150);mmSet(2,60);mmHit('mmReset')");
            await Check("mmValues()==='W,M,B' && mmSizes()==='100%,100%,100%'","reset scale only");
            await ExecuteScript("mmSet(0,75);mmSet(1,60);mmSet(2,150);mmHit('dismiss')");
            await Check("stack.length===1 && !appBusy","cancel MM settings");
            if(File.Exists(controls)||File.Exists(theme))throw new Exception("Cancelled settings touched the game");
            await ExecuteScript("mmOpen()");
            await Check("mmValues()==='F1,M,B' && mmSizes()==='100%,100%,100%'","fresh settings after cancel");
            await ExecuteScript(@"mmHit('mmKey/9');mmPress('F5');mmHit('mmKey/0');mmPress('KeyN','n');
                mmHit('mmKey/5');mmPress('KeyG','g');mmSet(0,110);mmSet(1,120);mmSet(2,90)");
            await Check("mmValues()==='F5,N,G' && mmSizes()==='110%,120%,90%' && !pick('[data-a=mmSave]',topDialog().el).disabled","stage MM edits");
            await Snapshot("mm-edit");
            await ExecuteScript("mmHit('mmSave')");
            await Check("!appBusy&&stack.length===1&&pick('.preferences',topDialog().el)","save menu settings once");
            string expected="menu=N\nup=O\ndown=P\nleft=Comma\nright=Period\npanel=G\nfire=LeftMouseButton\nreload=R\ninspect=Y\nroom=F5\nkeymap=2\n";
            if(!File.ReadAllBytes(controls).SequenceEqual(System.Text.Encoding.UTF8.GetBytes(expected))||
               !File.ReadAllBytes(theme).SequenceEqual(System.Text.Encoding.UTF8.GetBytes("day\nreduced=0\nmenuScale=110\nchatWidth=120\nchatHeight=90\n"))||
               File.Exists(Path.Combine(settings,"Input.ini")))throw new Exception("MM settings protocol or isolation");
            await ExecuteScript("toast('');mmHit('prefNight');settleTheme();mmOpen()");
            await Check("mmValues()==='F5,N,G' && mmSizes()==='110%,120%,90%' && S.look.night","persisted menu and chat sizes");
            await Snapshot("mm-settings-night");
            await ExecuteScript("closeDialog(true);mmHit('prefNight');settleTheme();languageUI.use('en')");
            await Check("mmCards() && mmFit() && !/[一-龥]/.test(pick('.mmEntry',topDialog().el).innerText)","English preferences fit");
            await Snapshot("mm-entry-en");
            await ExecuteScript("mmOpen()");
            await Check("mmValues()==='F5,N,G' && mmFit() && !/[一-龥]/.test(topDialog().el.innerText)","English menu settings");
            await Snapshot("mm-settings-en");
            string input=Path.Combine(settings,"Input.ini");
            const string custom="[/Script/Engine.InputSettings]\nActionMappings=(ActionName=\"Inventory\",Key=N)\n"+
                "ActionMappings=(ActionName=\"Talk\",bShift=True,Key=G)\n";
            File.WriteAllText(input,custom);
            await ExecuteScript("closeDialog(true);mmOpen()");
            await Check("pick('.mmHint.warn',topDialog().el).innerText.includes('N / G may also trigger a game action') && mmFit()","fresh custom game keys including modifiers");
            await ExecuteScript("mmHit('mmKey/0');mmPress('KeyI','i');mmHit('mmKey/5');mmPress('KeyK','k')");
            await Check("mmValues()==='F5,I,K' && !pick('.mmHint.warn',topDialog().el)","freed default key is no longer a conflict");
            if(File.ReadAllText(input)!=custom || File.Exists(input+".mmsjdy-keys.bak"))throw new Exception("MM read wrote to Input.ini");
            File.WriteAllText(input,"[/Script/Engine.InputSettings]\n+ActionMappings=nonstandard\n");
            await ExecuteScript("closeDialog(true);mmOpen();");
            await Check("!appBusy && mmValues()==='F5,N,G' && !pick('.mmHint.warn',topDialog().el)","invalid input does not block MM settings");
            File.Delete(input);
            await ExecuteScript("mmHit('mmKey/9');mmPress('KeyR','r')");
            await Check("topDialog().el.innerText.includes('Reload') && !/[一-龥]/.test(topDialog().el.innerText)","English conflict");
            await ExecuteScript("closeDialog(true);languageUI.use('zh-TW');mmOpen()");
            await Check("mmValues()==='F5,N,G' && mmCards() && mmFit() && topDialog().el.innerText.includes('遊戲內設定') && topDialog().el.innerText.includes('寬度')","Traditional Chinese menu");
            await Snapshot("mm-settings-tw");
            var priorTheme=File.ReadAllBytes(theme);
            await ExecuteScript(@"mmHit('mmKey/9');mmPress('Slash','/');mmHit('mmKey/0');mmPress('PageUp');
                mmHit('mmKey/5');mmPress('Digit0','0');mmHit('mmSave')");
            await Check("!appBusy&&stack.length===1","save punctuation, navigation and number input");
            if(File.ReadAllText(controls)!=expected.Replace("F5","Slash").Replace("menu=N","menu=PageUp").Replace("panel=G","panel=Zero")
                || !File.ReadAllBytes(theme).SequenceEqual(priorTheme))throw new Exception("shortcut-only write or native key names");
            await ExecuteScript("cleanDialogs();languageUI.use('zh-CN');S.back.dir=window.mmDir;go('back',{instant:true})");
            back=previous;
            Console.WriteLine("PASS in-game MM settings, version checks, shortcut conflicts, scale reset, exact file protocol, cancel, save and three languages");
        }

        async Task KeyBindings()
        {
            string file=Path.Combine(settings,"Input.ini");
            if(keysFile.PathName!=file || File.Exists(file))throw new Exception("Key test must be isolated");
            await ExecuteScript(@"go('keys',{instant:true});
                window.hitKeyAction=a=>pick('[data-a=""'+a+'""]',topDialog()?.el||sub).click();
                window.sendKey=(code,key=code,type='keydown',repeat=false)=>
                    document.dispatchEvent(new KeyboardEvent(type,{code,key,repeat,bubbles:true,cancelable:true}));
                window.sendButton=button=>topDialog().el.dispatchEvent(new PointerEvent('pointerdown',{button,bubbles:true,cancelable:true}));
                window.sendWheel=deltaY=>topDialog().el.dispatchEvent(new WheelEvent('wheel',{deltaY,bubbles:true,cancelable:true}));
                window.keyWrites=[];window.keyInvoke=invoke;
                invoke=(action,data)=>{if(action==='keySave')keyWrites.push(data);return keyInvoke(action,data)}");
            await Check("many('.kColumn').length===3 && many('.kColumn').every(c=>many('.kRow',c).length===9) && "+
                "new Set(many('.kRow').map(b=>b.dataset.a)).size===27 && !pick('.keyBoard,.kAside,.kDetails,.preset,select',sub) && "+
                "!sub.innerText.includes('十字键') && !sub.innerText.includes('VR')","keyboard/mouse actions only");
            await ExecuteScript("hitKeyAction('kSel/0')");
            await Check("topDialog().el.innerText.includes('下蹲') && pick('[data-a=keySave]',topDialog().el).disabled","capture on click");
            await Snapshot("keys-listen");
            await ExecuteScript("sendKey('KeyF','f');sendKey('KeyG','g','keydown',true)");
            await Check("pick('.kPreview',topDialog().el).textContent==='F' && pick('.kFeedback.warn',topDialog().el).textContent.includes('交互')","conflict and ignored repeats");
            await Snapshot("keys-conflict");
            await ExecuteScript(@"for(const [i,label] of ['鼠标左键','滚轮按下','鼠标右键','鼠标侧键 1','鼠标侧键 2'].entries()){
                 sendButton(i);if(pick('.kPreview',topDialog().el).textContent!==label)throw Error(label)
                }
                for(const [code,key,label] of [['ControlRight','Control','右 Ctrl'],['Tab','Tab','Tab'],['Enter','Enter','回车'],
                  ['Space',' ','空格'],['Numpad1','End','小键盘 1'],['ArrowDown','ArrowDown','↓']]){
                 sendKey(code,key);if(pick('.kPreview',topDialog().el).textContent!==label)throw Error(code)
                }
                sendKey('F24')");
            await Check("many('.kChip',topDialog().el).length===13 && S.keys.dirty.length===1 && !keyWrites.length && "+
                "pick('.kCapture',topDialog().el).innerText.includes('不支持') && pick('.kFeedback.warn',topDialog().el).innerText.includes('交互')",
                "unsupported input leaves pending keys and their conflicts intact");
            await ExecuteScript("sendWheel(120);hitKeyAction('dismiss')");
            await Check("!topDialog()&&!S.keys.dirty.length&&S.keys.data[0].join()==='左 Ctrl'","cancel pending capture");
            await ExecuteScript("hitKeyAction('kSel/0');sendKey('Escape');sendKey('Escape','Escape','keyup')");
            await Check("!topDialog()&&S.page==='keys'","tap Esc to cancel");
            await ExecuteScript("hitKeyAction('kSel/0');sendKey('Escape')");
            await Check("pick('.kPreview',topDialog().el).textContent==='Esc'","hold Esc to bind");
            await ExecuteScript("sendKey('Escape','Escape','keydown',true);sendKey('Escape','Escape','keyup')");
            await Check("pick('.kPreview',topDialog().el).textContent==='Esc'&&!keyWrites.length","release preserves bound Escape");
            if(File.Exists(file)||File.Exists(keysFile.Backup))throw new Exception("Capture wrote before confirmation");
            await ExecuteScript("hitKeyAction('keyClear')");
            await Check("pick('[data-a=keySave]',topDialog().el).disabled && !many('.kChip',topDialog().el).length","empty selection cannot save");
            await ExecuteScript("hitKeyAction('keyWheel');sendButton(2)");
            await Snapshot("keys-wheel");
            await ExecuteScript("sendButton(2);hitKeyAction('keyWheel')");
            await Check("many('.kChip',topDialog().el).length===2 && pick('.kPreview',topDialog().el).textContent==='滚轮双向' && "+
                "pick('.kWheel',topDialog().el).getAttribute('aria-pressed')==='true' && "+
                "pick('.kFeedback.warn',topDialog().el).innerText.includes('次要操作') && S.keys.data[0].join()==='左 Ctrl'",
                "both directions plus right click, repeated inputs deduplicated");
            await ExecuteScript("hitKeyAction('keySave')");
            await Check("!appBusy&&!topDialog()&&S.keys.backup&&!S.keys.dirty.length&&keyWrites.length===1&&"+
                "keyWrites[0].value==='Crouch' && keyWrites[0].names.join()==='滚轮双向,鼠标右键' && "+
                "S.keys.data[0].join()===keyWrites[0].names.join() && pick('.kRow .kValue').innerText==='滚轮双向 / 鼠标右键'","one confirmation saves axis and right click");
            var wheel=File.ReadAllBytes(file);
            var model=new InputModel(wheel);
            if(!model.Get("Crouch").Keys.SequenceEqual(new[]{"MouseWheelAxis","RightMouseButton"}) ||
               File.ReadAllLines(file).Count(s=>s.Contains("Key=MouseWheelAxis)"))!=1 ||
               File.ReadAllLines(file).Any(s=>s.Contains("\"Crouch\"") && s.Contains("MouseScroll")) ||
               !model.Get("Secondary").Keys.SequenceEqual(new[]{"RightMouseButton"}) ||
               !File.ReadAllText(file).Contains("Key=Gamepad_RightThumbstick") || File.ReadAllBytes(keysFile.Backup).Length!=0)
                throw new Exception("Wheel and right click must coexist without changing Secondary or gamepad");
            await Snapshot("keys-saved");
            await ExecuteScript("toast('')");
            await Snapshot("keys-multiple");
            await ExecuteScript("languageUI.use('en');hitKeyAction('kSel/0')");
            await Check("pick('.kRow',sub).title==='Wheel up & down / Right click' && "+
                "topDialog().el.innerText.includes('Selected keys') && pick('.kFeedback.warn',topDialog().el).innerText.includes('May also trigger')",
                "localized keys, tooltip and conflict");
            await ExecuteScript("languageUI.use('zh-TW')");
            await Check("topDialog().el.innerText.includes('滑鼠右鍵') && S.keys.data[0].join()===keyWrites[0].names.join()",
                "changing language does not change stored keys");
            await ExecuteScript("hitKeyAction('dismiss');languageUI.use('zh-CN')");
            await ExecuteScript("hitKeyAction('kSel/0');hitKeyAction('keyRemove/0')");
            await Check("many('.kChip',topDialog().el).map(b=>b.querySelector('span').innerText).join()==='鼠标右键'","remove axis as one binding");
            await ExecuteScript("sendWheel(-80)");
            await Check("many('.kChip',topDialog().el).map(b=>b.querySelector('span').innerText).join()==='鼠标右键,滚轮向上'","one direction stays separate");
            await ExecuteScript("sendWheel(80)");
            await Check("pick('[data-a=keySave]',topDialog().el).disabled && !S.keys.dirty.length","reordering is a no-op");
            await ExecuteScript("hitKeyAction('dismiss')");
            await ExecuteScript("hitKeyAction('kSel/1');sendWheel(-120)");
            await Check("pick('.kFeedback.warn',topDialog().el).innerText.includes('下蹲')","single scroll conflicts with pair");
            await ExecuteScript("hitKeyAction('keyWheel')");
            await Check("many('.kChip',topDialog().el).map(b=>b.querySelector('span').innerText).join()==='F,滚轮向上,滚轮向下'","independent directions for interact");
            await ExecuteScript("sendKey('F9')");
            await Check("pick('.kFeedback.warn',topDialog().el).innerText.includes('下蹲')","adding a free key preserves a prior conflict");
            await ExecuteScript("hitKeyAction('keyClear');sendKey('F9')");
            await Check("!pick('.kFeedback.warn',topDialog().el)","cleared conflicts disappear");
            await ExecuteScript("hitKeyAction('keySave')");
            await Check("!appBusy && !topDialog() && keyWrites.length===2 && S.keys.data[1].join()==='F9'","explicit replacement with F9");
            if(!File.ReadAllBytes(keysFile.Backup).SequenceEqual(wheel))throw new Exception("Wrong backup");
            await ExecuteScript("hitKeyAction('keyBackup');run('accept')");
            await Check("!appBusy && !topDialog() && S.keys.data[1].join()==='F'","restore last action");
            if(!File.ReadAllBytes(file).SequenceEqual(wheel))throw new Exception("Inexact key rollback");
            await ExecuteScript("hitKeyAction('kSel/7');sendButton(4);hitKeyAction('keySave')");
            await Check("!appBusy&&!topDialog()&&S.keys.data[7].join()==='S,鼠标侧键 2'&&keyWrites.length===3","add side mouse button to movement");
            model=new InputModel(File.ReadAllBytes(file));
            if(!model.Get("MoveForward-").Keys.SequenceEqual(new[]{"S","ThumbMouseButton2"}) ||
               !model.Get("MoveForward+").Keys.SequenceEqual(new[]{"W"}))throw new Exception("Movement sign changed");
            // A prior build may have split the wheel. Converting just this
            // pair must enable Save, preserving other keys and foreign rows.
            string foreign="ActionMappings=(ActionName=\"CustomAction\",Key=F11)\r\n";
            string external=File.ReadAllText(file).Replace("Key=MouseWheelAxis)",
                "Key=MouseScrollUp)\r\nActionMappings=(ActionName=\"Crouch\",Key=MouseScrollDown)") + foreign;
            File.WriteAllText(file,external);
            await ExecuteScript("hitKeyAction('kSel/0');sendKey('F10');hitKeyAction('keySave')");
            await Check("!appBusy && topDialog()?.el.innerText.includes('游戏配置已在其他地方更改') && "+
                "S.keys.data[0].join()==='滚轮向上,滚轮向下,鼠标右键'","external edit protection and reload");
            if(File.ReadAllText(file)!=external || keysFile.PathName!=file)throw new Exception("External changes overwritten");
            await ExecuteScript("run('dismiss');hitKeyAction('kSel/0')");
            await Check("pick('[data-a=keySave]',topDialog().el).disabled && !S.keys.dirty.length","read old wheel without saving");
            await ExecuteScript("hitKeyAction('keyWheel')");
            await Check("!pick('[data-a=keySave]',topDialog().el).disabled && many('.kChip',topDialog().el).length===2","upgrade pair with only the wheel button");
            await ExecuteScript("hitKeyAction('keySave')");
            await Check("!topDialog() && !appBusy && S.keys.data[0].join()==='鼠标右键,滚轮双向'","upgrade pair without losing right click");
            if(!File.ReadAllText(file).Contains(foreign) || File.ReadAllText(keysFile.Backup)!=external)
                throw new Exception("Unknown binding lost");
            await ExecuteScript("hitKeyAction('kSel/0');sendWheel(-120);sendButton(2);sendKey('F8');hitKeyAction('keySave')");
            await Check("!topDialog() && !appBusy && S.keys.data[0].join()==='鼠标右键,滚轮双向,F8'","keep native wheel alongside mouse and keyboard");
            model=new InputModel(File.ReadAllBytes(file));
            if(!model.Get("Crouch").Keys.SequenceEqual(new[]{"RightMouseButton","MouseWheelAxis","F8"}) ||
               !model.Get("Secondary").Keys.SequenceEqual(new[]{"RightMouseButton"}) || !File.ReadAllText(file).Contains(foreign))
                throw new Exception("Saved crouch keys changed after reopening");
            await ExecuteScript("hitKeyAction('kSel/0');hitKeyAction('keyRemove/0');hitKeyAction('keySave')");
            await Check("!topDialog() && !appBusy && S.keys.data[0].join()==='滚轮双向,F8'","removing right click keeps native wheel and keyboard");
            await ExecuteScript("invoke=keyInvoke;toast('')");
            Console.WriteLine("PASS 27 game actions, multi-key capture, conflicts, cancel, deduplication, removal, wheel plus mouse, signed axes and backup");
        }

        async Task MacroRoundTrip()
        {
            // Exercise the real capture controls, bridge, and binary store. Never enable a runner.
            await ExecuteScript(@"run('macroNew');run('macroTrigger');sendKey('F8');
                window.macroWheel=(deltaY,ctrlKey=false)=>pick('.capture',topDialog().el)
                 .dispatchEvent(new WheelEvent('wheel',{deltaY,ctrlKey,bubbles:true,cancelable:true}));
                run('addStep');macroWheel(-120);
                run('macroRecord');macroWheel(120,true);run('recordDone')");
            await Check(@"currentM().steps.length===2 && currentM().steps[0].join()==='0,滚轮向上,0' &&
                currentM().steps[1].join()==='0,Ctrl + 滚轮向下,0' && !pick('#sequence input') &&
                !checkMacro(currentM(),true) && !topDialog()", "instant manual and recorded wheel steps");
            await ExecuteScript(@"run('stepEdit/0');sendKey('Numpad1','End')");
            await Check("currentM().steps[0].join()==='0,小键盘 1,50'", "wheel to key restores duration");
            await ExecuteScript(@"run('stepEdit/0');macroWheel(-120);
                run('addStep');sendKey('NumpadEnter','Enter');run('addStep');
                document.dispatchEvent(new KeyboardEvent('keydown',{code:'Slash',key:'?',shiftKey:true,bubbles:true}));
                run('addStep');sendKey('Numpad1','End');run('macroSave')");
            await Check("!topDialog()&&!appBusy&&!S.macro.dirty&&currentM().steps.length===5",
                "save macro with scroll, Shift+slash and numpad");
            var list=PadMapping.MacroStore.Load(pad.macros.path);
            var last=list.Last();
            if(last.Included || last.Trigger!=119 || pad.macros.runner!=null ||
                !last.Steps.Select(s=>s.Key).SequenceEqual(new[]{256,257,13,191,97}) ||
                !last.Steps.Select(s=>s.Mods).SequenceEqual(new[]{0,1,0,2,0}) ||
                !last.Steps.Select(s=>s.Ms).SequenceEqual(new[]{0,0,50,50,50}))
                throw new Exception("Macro file differs from captured steps");
            last.Included=true;
            PadMapping.MacroStore.Enabled(list);
            await ExecuteScript(@"run('macroTrigger');run('comboE');run('macroMode/2')");
            await Check("currentM().mode===1 && currentM().trigger==='E + 鼠标左键'", "combo trigger stays in hold mode");
            await ExecuteScript(@"run('macroTrigger');sendKey('F8');run('macroMode/0');
                const type=pick('[data-c=""stepType/0""]',sub);type.value='1';type.dispatchEvent(new Event('change',{bubbles:true}))");
            await Check("currentM().steps[0].join()==='0,滚轮向上,0'&&!S.macro.dirty","wheel cannot become a held key");
            await ExecuteScript("toast('')");
            Console.WriteLine("PASS manual and recorded wheel macros, modifiers, numpad, native save/reload and validation");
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
                await Check("tutorial.index===0 && workspace.inert && S.back.chosen.join()==='0,1,2,11'","no click-through or automatic advancement");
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
                await Check("!tutorial && S.back.chosen.join()==='0,1,2,11'","end guide");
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
                await Check("pick('#gamefoot .hint').innerText.includes('有模组文件需要检查') && S.back.chosen.length===12 && !appBusy","pending mod repair with identical selections");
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
                await Check("S.back.chosen.join()==='2'","unlink menus without altering chat");
                await ExecuteScript("pick('#deck .tile:nth-child(12)').click()");
                await Check("S.back.chosen.slice().sort((a,b)=>a-b).join()==='0,1,2,11'","reselect all linked menus from room management");
                await MenuPreferences();
                await KeyBindings();
                await ExecuteScript("go('pad');S.pad.maps[1][2]='F';S.pad.maps[0][3]='滚轮向上';renderPad(false);run('padSave')");
                await Check("!appBusy&&!S.pad.dirty && !topDialog()","save pad");
                var padData=PadMapping.Profile.Load(Path.Combine(settings,"backrooms-pad-v1.txt"));
                if(padData.Keys[0][3]!=256||padData.Keys[1][2]!=70)throw new Exception("Pad direction round trip");
                await ExecuteScript("go('macro');run('macroSave')");
                await Check("!appBusy&&!S.macro.dirty&&!topDialog()","save macro");
                if(pad.macros.saved==null||pad.macros.saved.Count==0)throw new Exception("No presets");
                await MacroRoundTrip();
                await ExecuteScript("go('back',{instant:true})");
                await UpdateScenarios();
                await ExecuteScript("go('left');run('recommend')");
                await Check("many('select',topDialog().el).length===18","recommended choices");
                await ExecuteScript("closeDialog(true);go('look');run('credits');run('license/7')");
                await Check("topDialog().el.innerText.includes('Nefarius')","driver credits");
                DesktopTests.TestBrowser=System.Diagnostics.Process.GetProcessById((int)browser.BrowserProcessId);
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
    internal static System.Diagnostics.Process TestBrowser;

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
                // WebView2 may finish flushing its isolated profile just after its
                // owner closes. Let this instance exit before testing removal.
                using(var process=TestBrowser)
                {
                    if(process==null || !process.WaitForExit(5000))
                        throw new Exception("The isolated WebView2 browser did not exit");
                }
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

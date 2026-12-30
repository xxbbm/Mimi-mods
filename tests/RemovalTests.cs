#if REMOVAL_TESTS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

// All mutations are restricted to new synthetic installations under %TEMP%.
// Never discover real game libraries, write to the real Desktop or change HKCU.
internal static class RemovalTests
{
    static int count;
    static string temp, root;
    const string Packs="Mimi-4.11-backrooms.pack", Left="Mimi-4.11-l4d2.pack";
    static string Join(string p,string name) {return OwnedFiles.Child(p,name);}
    static void Check(bool ok,string msg)
    {
        if(!ok)throw new Exception("FAILED: "+msg);
        count++;
    }
    static void Blocked(Action work,string msg)
    {
        bool rejected=false;
        try{work();}catch(IOException){rejected=true;}catch(InvalidOperationException){rejected=true;}
        Check(rejected,msg);
    }
    static void UnderTemp(string path)
    {
        string full=OwnedFiles.Check(path);
        if(!full.StartsWith(temp+"\\",StringComparison.OrdinalIgnoreCase) ||
            !Regex.IsMatch(full.Substring(temp.Length+1),@"^MimiRemoval-[0-9a-f]{32}(\\|$)"))
            throw new InvalidOperationException("Not a test location.");
    }
    static string Put(string file,string data)
    {
        UnderTemp(file);
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file,data,new UTF8Encoding(false));
        return file;
    }
    static RemovalPlan Plan(string dir,bool shared=false)
    {
        UnderTemp(dir);
        string folder=Join(dir,"Mimi-mods");
        Put(Join(folder,MimiInstall.App),"stand-in");
        var plan=new RemovalPlan(folder,Join(dir,"Local"),Join(dir,"Desktop"),shared);
        ManagedGames.Profile=plan.Profile;
        return plan;
    }
    static string Shortcut(RemovalPlan p,string target)
    {
        string link=Join(p.Desktop,"Mimi-mods.lnk");
        Directory.CreateDirectory(p.Desktop);
        var type=Type.GetTypeFromProgID("WScript.Shell",true);
        object shell=Activator.CreateInstance(type),sc=null;
        try
        {
            sc=type.InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{link});
            sc.GetType().InvokeMember("TargetPath",BindingFlags.SetProperty,null,sc,new object[]{target});
            sc.GetType().InvokeMember("Save",BindingFlags.InvokeMethod,null,sc,null);
        }
        finally
        {
            if(sc!=null) Marshal.FinalReleaseComObject(sc);
            Marshal.FinalReleaseComObject(shell);
        }
        return link;
    }
    static void SaveInput(RemovalPlan p,string name)
    {
        var input=new InputStore(p.Input);
        input.Model.Get("Interact").Set(new[]{name});
        input.Apply();
    }
    static void Files()
    {
        var p=Plan(Join(root,"常规 & ' %"));
        Check(MimiInstall.Command(p.Folder)=="\""+p.Exe+"\" --uninstall","quoted ARP command");
        Check(MimiInstall.Id(p.Folder)==MimiInstall.Id(p.Folder.ToLowerInvariant()+"\\") &&
            MimiInstall.Id(p.Folder)!=MimiInstall.Id(p.Desktop),"unique, stable uninstall keys");
        Blocked(()=>Join(p.Folder,@"..\other.exe"),"no parent traversal");
        Blocked(()=>Join(p.Folder,@"x.exe:stream"),"no ADS");
        Blocked(()=>OwnedFiles.Check(Path.GetPathRoot(root)),"no root");
        Blocked(()=>OwnedFiles.Check(@"\\server\share\folder"),"no UNC");
        Blocked(()=>Join(p.Folder,"*.pack"),"no wildcards");
        var profile=new[]{"look.txt","wall.dat","backrooms-pad-v1.txt","keyboard-mouse-macros.v1","dawn-icon.choice",
            "renderer.log",@"Interface\language.txt",@"Interface\guide.txt",@"Interface\motion.txt",@"Interface\padGuide.txt",
            @"Interface\macroGuide.txt",@"Interface\setupGuide.txt",@"Interface\setupNight.txt",@"Browser\Profile\Default\local\cache.db"};
        foreach(var f in profile) Put(Join(p.Profile,f),"own");
        var unrelated=new[]{Join(p.Profile,"export.txt"),Join(p.Folder,"my notes.md"),
            Join(p.Folder,"other pack.pack"),Join(p.Folder,@"联机排查\玩家报告.txt"),Join(p.Folder,Left),
            Join(p.Folder,"Mimi-mods-Setup-4.99.exe"),Join(p.Folder,MimiInstall.App+".downloading"),
            Join(p.Desktop,"another.lnk"),Join(Path.GetDirectoryName(p.Input),"Game.ini")};
        foreach(var f in unrelated)Put(f,"user");
        Put(p.Location,p.Folder+"\r\n0\r\n1\r\n");
        string[] extra={Join(p.Folder,"使用说明.txt"),Join(p.Folder,"许可与署名.txt"),Join(p.Folder,@"联机排查\生成联机摘要.exe")};
        foreach(string f in extra)Put(f,"extra:"+f);
        string receipt=Put(Join(p.Folder,".mimi-package"),"Mimi.Offline/1\n"+String.Join("\n",extra.Select(OwnedFiles.Hash))+"\n");
        Put(extra[1],"my text");
        string setup=Put(Join(p.Folder,"Mimi-mods-Setup-4.11.2.7.exe"),"owned setup");
        Put(setup+".mimi",OwnedFiles.Hash(setup));
        string part=Join(p.Folder,Packs+".downloading");
        using(var f=File.Open(part,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {
            f.WriteByte(47);
            Check(MimiInstall.MarkPart(f,true)!=null,"marked partial");
        }
        string link=Shortcut(p,p.Exe);
        const string original="[Unrelated]\r\nKeep=1\r\n";
        Put(p.Input,original);
        SaveInput(p,"F6");
        SaveInput(p,"F7");
        var receiptHash=OwnedFiles.Hash(p.Input+".mimi-original");
        using(var hold=File.Open(p.Input,FileMode.Open,FileAccess.Read,FileShare.Read))
            Blocked(()=>SaveInput(p,"F8"),"failed keyboard save");
        Check(OwnedFiles.Hash(p.Input+".mimi-original")==receiptHash,"failed write keeps earlier recovery record");
        var progress=new List<int>();
        using(var locked=File.Open(part,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            Blocked(p.Preflight,"locked download stops before removal");
        Check(File.Exists(link) && File.Exists(p.Location) && File.Exists(receipt),"preflight non destructive");
        p.Preflight();
        p.Apply(progress.Add);
        Check(progress.SequenceEqual(new[]{2,3,4}),"progress");
        Check(File.ReadAllText(p.Input)==original && !File.Exists(p.Input+".mimi-original") &&
            !File.Exists(p.Input+".mmsjdy-keys.bak"),"first keyboard configuration restored after multiple saves");
        Check(!File.Exists(link) && !File.Exists(p.Location),"targeted shortcut, path hint");
        Check(!File.Exists(part) && !File.Exists(part+".mimi"),"owned unfinished download removed");
        Check(!File.Exists(setup) && !File.Exists(setup+".mimi"),"approved update installer removed");
        Check(!File.Exists(receipt) && !File.Exists(extra[0]) && !File.Exists(extra[2]) &&
            File.ReadAllText(extra[1])=="my text","offline files and edited license");
        Check(profile.All(f=>!File.Exists(Join(p.Profile,f))),"preferences, pad, macros, browser");
        Check(unrelated.All(f=>File.ReadAllText(f)=="user"),"unrelated data preserved");
        Check(p.Retained.Contains(extra[1]) && p.Retained.Contains(Join(p.Folder,Left)),"report changes");
        p.Preflight();p.Apply(delegate{});
        Check(File.Exists(p.Exe) && unrelated.All(f=>File.ReadAllText(f)=="user"),"retry safe");
        Console.WriteLine("PASS settings, game keys, recovery, shortcuts, offline files, locked files, ownership and retry");
    }
    static void Preserve()
    {
        var p=Plan(Join(root,"multiple"),true);
        string prefs=Put(Join(p.Profile,@"Interface\guide.txt"),"shared");
        string other=Put(Join(root,"other.exe"),"user");
        var link=Shortcut(p,other);
        var legacy=Join(root,"prior");
        Directory.CreateDirectory(legacy);
        File.Copy(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,MimiInstall.App),Join(legacy,MimiInstall.App));
        Put(p.Location,legacy+"\n0\n1\n");
        Check(RemovalPlan.AnotherSetup(p.Folder,p.Location) && !RemovalPlan.AnotherSetup(legacy,p.Location),
            "older registered location protects shared data before ARP was introduced");
        p.LoadGames(root,root);
        p.Preflight();p.Apply(delegate{});
        Check(File.Exists(prefs) && File.Exists(link) && File.Exists(p.Location) && p.Left.Count+p.Back.Count==0,
            "second installation keeps shared state and different shortcut");
        var one=Plan(Join(root,"manual"));
        SaveInput(one,"F6");
        Put(one.Input,"[newer]\r\nuser=1\r\n");
        one.Preflight();one.Apply(delegate{});
        Check(File.ReadAllText(one.Input).Contains("newer") && one.Retained.Contains(one.Input) &&
            File.Exists(one.Input+".mimi-original"),"manual changes preserved with backup");
        var clean=Plan(Join(root,"new"));
        SaveInput(clean,"F6");
        clean.Preflight();clean.Apply(delegate{});
        Check(!File.Exists(clean.Input) && !File.Exists(clean.Input+".mmsjdy-keys.bak"),"new keyboard file reversed");
        var p2=Plan(Join(root,"conflict"));
        Put(p2.Exe,"substituted");
        Blocked(p2.Preflight,"substituted launcher stopped");
        string tmp=Join(p2.Folder,Packs+".downloading");
        using(var f=File.Open(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            Check(MimiInstall.MarkPart(f,true)!=null,"ownership tag");
        File.Move(tmp,tmp+".old");
        Put(tmp,"player");
        p2.RemoveResources();
        Check(File.ReadAllText(tmp)=="player","replaced partial file kept");
        var game=Join(root,"journal");
        Put(Join(game,GamePath.Exe),"original");
        Put(Join(game,GamePath.Pak),"data");
        string bad=Put(Join(game,@".mmsjdy-mods-backups\step-0000000000000000001-12345678123456781234567812345678\done"),"../other.exe\t-\tinvalid\n");
        ManagedGames.Remember(game,false);
        var p3=Plan(Join(root,"conflict"));
        p3.LoadGames(null,null);
        Check(p3.Back.Contains(game),"manual game path tracked");
        Blocked(p3.Preflight,"bad journal refused");
        Check(File.Exists(bad) && File.Exists(other),"bad receipt cannot delete anything");
        Console.WriteLine("PASS multiple installation, edited input, missing input, file replacement and bad journal");
    }
    static int FinishChild(bool commit)
    {
        var here=OwnedFiles.Check(AppDomain.CurrentDomain.BaseDirectory);
        UnderTemp(here);
        Check(Path.GetFileName(here)=="Mimi-mods","child path");
        var plan=new RemovalPlan(here,Join(here,"Local"),Join(here,"Desktop"));
        using(var tail=ExitCleanup.Prepare(plan,"","").GetAwaiter().GetResult())
            if(commit)tail.Complete();
        return 0;
    }
    static void Finish()
    {
        string folder=Join(root,@"路径 % & ' 中文\Mimi-mods");
        string exe=Join(folder,MimiInstall.App);
        Directory.CreateDirectory(folder);
        File.Copy(Assembly.GetExecutingAssembly().Location,exe);
        foreach(var mode in new[]{"--abort","--finish"})
        {
            var start=new ProcessStartInfo(exe,mode){WorkingDirectory=temp,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardOutput=true,RedirectStandardError=true};
            using(var child=Process.Start(start))
            {
                Check(child.WaitForExit(30000),"exit helper timeout");
                if(child.ExitCode!=0)throw new Exception(child.StandardError.ReadToEnd()+child.StandardOutput.ReadToEnd());
            }
            if(mode=="--abort")Check(File.Exists(exe),"helper must not remove without commit");
        }
        for(int i=0;i<200 && Directory.Exists(folder);i++)Thread.Sleep(100);
        Check(!File.Exists(exe) && !Directory.Exists(folder),"verified post-exit deletion");
        Console.WriteLine("PASS cancel handshake and actual post-exit removal on a test EXE under a Unicode path");
    }
    static Dictionary<string,string> Snapshot(string dir)
    {
        return Directory.GetFiles(dir,"*",SearchOption.AllDirectories).ToDictionary(f=>f,OwnedFiles.Hash,OwnedFiles.Eq);
    }
    static void Match(string dir,Dictionary<string,string> original)
    {
        var now=Snapshot(dir);
        var changed=original.Keys.Concat(now.Keys).Distinct(OwnedFiles.Eq).Where(k=>!original.ContainsKey(k) || !now.ContainsKey(k) || now[k]!=original[k]).ToArray();
        Check(changed.Length==0,"different files: "+String.Join(", ",changed.Take(6)));
    }
    static void Full()
    {
        string app=OwnedFiles.Check(AppDomain.CurrentDomain.BaseDirectory);
        UnderTemp(app);
        Check(Path.GetFileName(app)=="Mimi-mods" && File.Exists(Join(app,Packs)) && File.Exists(Join(app,Left)),"isolated packs");
        string active=Path.GetDirectoryName(app);
        var p=new RemovalPlan(app,Join(active,"Local"),Join(active,"Desktop"));
        ManagedGames.Profile=p.Profile;
        string back=Join(active,"Backrooms"),left=Join(active,"Left 4 Dead 2");
        Check(!Directory.Exists(back) && !Directory.Exists(left),"new game fixtures");
        Put(Join(back,GamePath.Exe),"game");
        Put(Join(back,GamePath.Pak),"data");
        Put(Join(back,"Saved/game.sav"),"save");
        var original=Snapshot(back);
        var mgr=new Manager(back);
        mgr.Apply(mgr.Preview(Package.Modules.Select(m=>m.Key)),delegate{});
        Check(mgr.Detected().Count==12,"all Backrooms modules installed");
        mgr.Apply(mgr.Preview(new[]{"fov"}),delegate{});
        Check(mgr.Detected().Count==1,"second journal");
        Console.WriteLine("PASS all 12 Backrooms modules, then switch to FOV only");
        foreach(var f in new[]{@"left4dead2\gameinfo.txt",@"left4dead2\bin\client.dll",@"bin\engine.dll","left4dead2.exe",
            @"left4dead2\addons\workshop\other.vpk",@"left4dead2\save\manual.sav"})
            Put(Join(left,f),"original "+f);
        for(int i=1;i<=5;i++)Put(Join(left,Studio.L4Menu.Clip(i)),"original video "+i);
        Put(Join(left,@"left4dead2\steam.inf"),"ProductName=left4dead2\r\nappID=550\r\nPatchVersion=2.2.4.3\r\n");
        Put(Join(left,@"left4dead2\addonlist.txt"),"\"AddonList\"\r\n{\r\n\t\"workshop/other.vpk\" \"1\"\r\n}\r\n");
        var leftOriginal=Snapshot(left);
        Studio.L4Pack.Install(left,Studio.L4Pack.Differences(left));
        Studio.L4Mods.Change(left,Studio.L4Mods.Quick,true);
        Studio.L4Mods.Change(left,Studio.L4Mods.Bot,true);
        var rescue = new HashSet<string>{Studio.L4Mods.Quick, Studio.L4Mods.Bot};
        var none = new HashSet<string>();
        Blocked(()=>Studio.L4Batch.Run(left,null,false,null,
            new HashSet<string>{Studio.L4Mods.Bot},new HashSet<string>{Studio.L4Mods.Quick}),
            "keep the rescue add-on while its bot is installed");
        Check(rescue.All(id=>new Studio.L4Mods(left).Status(id,false,true)[0]=="1"),
            "refused main-only removal retained both rescue modules");
        Studio.L4Batch.Run(left,null,false,null,none,rescue);
        var removedRescue = new Studio.L4Mods(left);
        Check(removedRescue.Status(Studio.L4Mods.Quick,false,true)[0]=="0"
            && removedRescue.Status(Studio.L4Mods.Bot,false,true)[0]=="4",
            "batch removal uninstalled both rescue modules and blocked the standalone bot");
        Studio.L4Batch.Run(left,null,false,null,rescue,none);
        Check(rescue.All(id=>new Studio.L4Mods(left).Status(id,false,true)[0]=="1"),
            "batch reinstall restored the rescue pair");
        Studio.L4Star.Change(left,1);
        Studio.L4Menu.Change(left,2);
        Studio.L4Order.Sync(left,new List<string>(),new HashSet<string>());
        p.LoadGames(null,null);
        Check(p.Left.Contains(left) && p.Back.Contains(back),"both roots remembered");
        Console.WriteLine("PASS L4N, quick rescue + bot, starry M16, menu and load order, both game locations");
        var old=Directory.GetFiles(Join(back,".mmsjdy-mods-backups"),"old-*.bin",SearchOption.AllDirectories).First();
        File.Move(old,old+".hold");
        try {Blocked(p.Preflight,"missing backup");}
        finally{File.Move(old+".hold",old);}
        var l4original=Join(left,@".usb-l4d2-2580\left4dead2.exe");
        File.Move(l4original,l4original+".hold");
        try {Blocked(p.Preflight,"missing patch backup");}
        finally{File.Move(l4original+".hold",l4original);}
        Check(mgr.Detected().Count==1 && Studio.L4Pack.HasNeko(left),"preflight has not mutated either game");
        Console.WriteLine("PASS missing backups block all changes");
        p.Preflight();p.Apply(delegate{});
        Match(back,original);
        Match(left,leftOriginal);
        Check(!File.Exists(Join(app,Packs)) && !File.Exists(Join(app,Left)) && File.Exists(p.Exe),"packs removed, launcher left to finalizer");
        Check(p.Retained.Count==0,"unexpected retained: "+String.Join(", ",p.Retained.Take(5)));
        Console.WriteLine("PASS file-by-file SHA-256 restoration of both games, saves and Workshop file preserved, packs removed");
    }
    static void Junctions(string folder)
    {
        UnderTemp(folder);
        root=OwnedFiles.Check(folder);
        var p=Plan(Join(root,"Trial"));
        string left=Join(root,"Real Left"),back=Join(root,@"Real Back\EscapeTheBackrooms");
        string alias=Path.Combine(root,@"Steam\steamapps\common\Left 4 Dead 2");
        string second=Path.Combine(root,@"Steam\steamapps\common\EscapeTheBackrooms\EscapeTheBackrooms");
        foreach(string name in Studio.L4Pack.GameFiles)Put(Join(left,name),"marker");
        Put(Join(left,@"left4dead2\steam.inf"),"ProductName=left4dead2\r\nappID=550\r\nPatchVersion=2.2.4.3\r\n");
        var exe=Put(Join(left,"left4dead2.exe"),"original");
        var save=Put(Join(left,@"left4dead2\save\unrelated.sav"),"user");
        Put(Join(back,GamePath.Exe),"exe");
        Put(Join(back,GamePath.Pak),"pak");
        var other=Put(Join(root,@"Unrelated\engine.dll"),"untouched");
        Blocked(()=>OwnedFiles.Check(alias),"ordinary deletion still rejects junctions");
        Blocked(()=>p.AddGame(@"\\host\share\test",true),"network path refused");
        Blocked(()=>p.AddGame(alias+":other",true),"streams refused");
        Blocked(()=>p.AddGame(alias+@"\..\Left 4 Dead 2",true),"parent refused");
        p.LoadGames(second,alias);
        p.Preflight();
        Check(p.Back.Count+p.Left.Count+p.Retained.Count==0,"unmanaged linked games ignored");
        var source=Put(Join(left,@".usb-l4d2-2580\left4dead2.exe"),"original");
        Put(Join(left,@".usb-l4d2-2580\backup.txt"),"left4dead2.exe|"+OwnedFiles.Hash(source)+"\r\n");
        var dir=Join(back,@".mmsjdy-mods-backups\step-0000000000000000001-12345678123456781234567812345678");
        var retired=Package.Files.Keys.First()+"\t-\t"+new String('F',64)+"\n";
        var old=Put(Join(dir,"restored"),retired);
        var archived=Put(Join(dir,"reverted-0.bin"),"keep");
        ManagedGames.Remember(alias,true);
        ManagedGames.Remember(second,false);
        Check(ManagedGames.Load(p.Profile).SequenceEqual(new[]{"L\t"+left,"B\t"+back},OwnedFiles.Eq),"record only physical game roots");
        p.LoadGames(second,alias);
        Check(p.Left.SetEquals(new[]{left}) && p.Back.SetEquals(new[]{back}),"nested Steam junctions resolve once");
        Blocked(()=>p.AddGame(Join(root,"Invalid"),true),"linked Left receipt rejected");
        Blocked(()=>p.AddGame(Join(root,"Invalid Back"),false),"linked Backrooms history rejected");
        Directory.CreateDirectory(Join(root,@"Invalid Marker\.mmsjdy-l4mods"));
        Blocked(()=>p.AddGame(Join(root,"Invalid Marker"),true),"linked game marker rejected");
        foreach(var state in new[]{"pending","done"})
        {
            string active=Put(Join(dir,state),retired);
            OwnedFiles.Delete(old,OwnedFiles.Hash(old));
            Blocked(p.Preflight,"obsolete active "+state+" must stop before writes");
            Check(File.Exists(source) && File.Exists(archived),"no changes on ambiguous active journal");
            OwnedFiles.Delete(active,OwnedFiles.Hash(active));
            Put(old,retired);
        }
        p.Preflight();
        p.Apply(delegate{});
        Check(File.ReadAllText(exe)=="original" && File.ReadAllText(save)=="user" && !File.Exists(source),
            "linked game restored, user files untouched");
        Check(p.Retained.Contains(dir) && File.ReadAllText(old)==retired && File.ReadAllText(archived)=="keep",
            "retired restored step retained without blocking other game");
        Check(File.ReadAllText(other)=="untouched","linked targets untouched");
        // Rename only this isolated physical fixture to simulate a disconnected drive.
        var offline=Join(root,"Disconnected Left");
        Directory.Move(left,offline);
        try { Blocked(p.Preflight,"disconnected target after preview"); }
        finally { Directory.Move(offline,left); }
        Console.WriteLine("PASS linked Steam and games, physical receipts, preflight, old backups and nested link protection");
    }
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            temp=OwnedFiles.Check(Path.GetTempPath());
            if(args.Length==1 && (args[0]=="--abort" || args[0]=="--finish"))return FinishChild(args[0]=="--finish");
            Package.Load();
            if(args.Length==2 && args[0]=="--junctions")Junctions(args[1]);
            else if(args.Length==1 && args[0]=="--with-packs")Full();
            else
            {
                if(args.Length!=0)throw new InvalidOperationException();
                root=Join(temp,"MimiRemoval-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(root);
                Console.WriteLine("Test folder: "+root);
                Files();Preserve();Finish();
            }
            Console.WriteLine("Removal passed "+count+" checks.");
            return 0;
        }
        catch(Exception e){Console.Error.WriteLine(e);return 1;}
    }
}
#endif

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

internal sealed partial class RemovalPlan
{
    internal readonly string Folder, Profile, Desktop, Location, Input, Exe;
    internal readonly HashSet<string> Retained=new HashSet<string>(OwnedFiles.Eq);
    internal readonly HashSet<string> Back=new HashSet<string>(OwnedFiles.Eq);
    internal readonly HashSet<string> Left=new HashSet<string>(OwnedFiles.Eq);
    readonly Dictionary<string,string> gamePaths=new Dictionary<string,string>(OwnedFiles.Eq);
    internal readonly bool Shared;
    internal readonly string ImageHash;
    internal readonly bool Live;
    internal bool Registered;
    internal string Loader { get { return Path.Combine(Profile,@"Browser\1.0.3405.78-x64\WebView2Loader.dll"); } }
    internal const string LoaderHash="AE26D6EF7C8F6B533585EAD76318B6CBF8EFAD708064953A312DD97F4761BA45";
    const string BackPack="Mimi-4.11-backrooms.pack", LeftPack="Mimi-4.11-l4d2.pack";

    internal RemovalPlan(string folder,string local,string desktop,bool shared=false,bool live=false)
    {
        Folder=OwnedFiles.Check(folder);
        Exe=OwnedFiles.Child(Folder,MimiInstall.App);
        ImageHash=OwnedFiles.Hash(Exe);
        Profile=OwnedFiles.Child(local,@"MMSJDY\ModManager");
        Desktop=desktop;
        Location=OwnedFiles.Child(local,@"Mimi-mods\install-4.11.txt");
        Input=OwnedFiles.Child(local,@"EscapeTheBackrooms\Saved\Config\WindowsNoEditor\Input.ini");
        Shared=shared;
        Live=live;
        if(live && (ImageHash=="-" || !OwnedFiles.Eq.Equals(Exe,Assembly.GetExecutingAssembly().Location)))
            throw new IOException("请从原安装目录打开 Mimi-mods.exe。");
    }

    internal static RemovalPlan Current(string back,string left)
    {
        string folder=OwnedFiles.Check(AppDomain.CurrentDomain.BaseDirectory);
        bool shared=false,registered=false;
        using (var parent=Registry.CurrentUser.OpenSubKey(MimiInstall.Parent))
        {
            if(parent!=null)
                foreach(var id in parent.GetSubKeyNames().Where(n=>n.StartsWith("Mimi-mods-",StringComparison.Ordinal)))
                using(var k=parent.OpenSubKey(id))
                {
                    if(k==null || k.GetValue("MimiModsOwner") as string!=MimiInstall.Owner)continue;
                    string p=k.GetValue("InstallLocation") as string;
                    if(String.IsNullOrWhiteSpace(p) || !Path.IsPathRooted(p) || !MimiInstall.Ours(k,p)) continue;
                    if(OwnedFiles.Eq.Equals(p,folder))registered=true;
                    else if(File.Exists(Path.Combine(p,MimiInstall.App))) shared=true;
                }
        }
        string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if(!shared) shared=AnotherSetup(folder,OwnedFiles.Child(local,@"Mimi-mods\install-4.11.txt"));
        var plan=new RemovalPlan(folder,local,Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),shared,true);
        plan.Registered=registered;
        if(!shared)
        {
            plan.LoadGames(back,left);
            string found=null;
            try{found=Finder.Find(null).Root;}catch(InvalidOperationException){}
            plan.AddGame(found,false);
            plan.AddGame(Studio.L4Pack.Detect(),true);
        }
        return plan;
    }

    // Versions before 4.11.2.4 saved the last setup location without registering in Windows.
    static string ReadLocation(byte[] data)
    {
        var lines=Encoding.UTF8.GetString(data).TrimStart('\uFEFF').Replace("\r\n","\n").TrimEnd('\n').Split('\n');
        if(lines.Length!=3 || lines.Skip(1).Any(s=>s!="0" && s!="1"))return null;
        return lines[0].TrimEnd('\\');
    }

    internal static bool AnotherSetup(string folder,string file)
    {
        if(!File.Exists(OwnedFiles.Check(file)) || new FileInfo(file).Length>8192)return false;
        var prev=ReadLocation(OwnedFiles.Read(file,8192));
        if(String.IsNullOrEmpty(prev) || OwnedFiles.Eq.Equals(folder,prev) ||
            !Regex.IsMatch(prev,@"^[a-zA-Z]:\\") || !File.Exists(Path.Combine(prev,MimiInstall.App)))return false;
        string actual=OwnedFiles.Check(prev);
        if(OwnedFiles.Eq.Equals(folder,actual))return false;
        var info=System.Diagnostics.FileVersionInfo.GetVersionInfo(OwnedFiles.Child(actual,MimiInstall.App));
        return info.ProductName=="Mimi-mods" && OwnedFiles.Eq.Equals(info.OriginalFilename,MimiInstall.App);
    }

    internal void LoadGames(string back,string left)
    {
        if(Shared)return;
        foreach(string line in ManagedGames.Load(Profile)) AddGame(line.Substring(2),line[0]=='L');
        AddGame(back,false);
        AddGame(left,true);
    }

    internal void AddGame(string path,bool left)
    {
        if(String.IsNullOrWhiteSpace(path) || Shared) return;
        var root=OwnedFiles.GameFolder(path);
        if(root==null){Retained.Add(path);return;}
        if(left ? !Studio.LeftRemoval.Recorded(root)
                : !Directory.Exists(OwnedFiles.Child(root,".mmsjdy-mods-backups")))return;
        if(left)Studio.LeftRemoval.CheckGame(root);
        else Package.Check(OwnedFiles.Eq.Equals(root,GamePath.Root(root)),"后室游戏目录发生了变化。");
        string previous;
        if(gamePaths.TryGetValue(path,out previous) && !OwnedFiles.Eq.Equals(root,previous))
            throw new IOException("游戏目录已变化，请重新核对。\n"+path);
        gamePaths[path]=root;
        (left?Left:Back).Add(root);
    }

    internal void CheckGames(bool apply)
    {
        if (Shared) return;
        // Recheck even manually added aliases. Never switch targets after the
        // confirmation window has shown the player a different physical path.
        foreach(var pair in gamePaths)
            if(!OwnedFiles.Eq.Equals(OwnedFiles.GameFolder(pair.Key),pair.Value))
                throw new IOException("游戏目录已变化，请重新核对。\n"+pair.Key);
        foreach(string root in Left) Studio.LeftRemoval.CheckGame(root);
        foreach(string root in Back)
        {
            var manager=new Manager(OwnedFiles.Check(root));
            Package.Check(OwnedFiles.Eq.Equals(manager.Root,root),"游戏目录发生了变化。");
            manager.RemoveRecorded(apply,Retained);
        }
        foreach(string root in Left)Studio.LeftRemoval.Restore(root,apply,Retained);
        if(File.Exists(OwnedFiles.Check(Input+".mimi-original")))
        {
            GamePath.Idle();
            new ConfigSnapshot(Input).Restore(apply,Retained);
        }
        var backup=OwnedFiles.Check(Input+".mmsjdy-keys.bak");
        if(apply && File.Exists(backup))
        {
            // Legacy versions did not remember the last write. Never guess which
            // of two different keyboard configurations a player wants to keep.
            if(OwnedFiles.Hash(backup)==OwnedFiles.Hash(Input)) OwnedFiles.Delete(backup,OwnedFiles.Hash(Input));
            else Retained.Add(backup);
        }
    }

    internal void Preflight()
    {
        if(ImageHash=="-" || OwnedFiles.Hash(Exe)!=ImageHash) throw new IOException("启动器文件已更改，请重新打开。");
        if(!Shared)
        {
            string browser=OwnedFiles.Child(Profile,@"Browser\Profile");
            if(Directory.Exists(browser)) WalkProfile(browser,false);
            CheckGames(false);
        }
        foreach(var path in new[]{BackPack,LeftPack,MimiInstall.App+".downloading",BackPack+".downloading",LeftPack+".downloading"})
        {
            var f=OwnedFiles.Child(Folder,path);
            if(File.Exists(f))using(File.Open(f,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete)){}
        }
    }

    internal void Apply(Action<int> progress)
    {
        // The caller has stopped the renderer, input hooks and writes before this point.
        CheckGames(true);
        progress(2);
        if(!Shared && Live && GameBarRepair.Active() && GameBarRepair.Run(true)!=GameBarRepair.Result.Restored)
            throw new IOException("未能撤销 Mimi-mods 的 Game Bar 修复，请在手柄映射中撤销后再试。");
        RemoveResources();
        progress(3);
        if (!Shared) RemoveProfile();
        if(Directory.Exists(Desktop)) RemoveShortcut();
        if(File.Exists(Location) && new FileInfo(Location).Length<=8192)
        {
            var bytes=OwnedFiles.Read(Location,8192);
            if(OwnedFiles.Eq.Equals(ReadLocation(bytes),Folder))
            {
                using(var s=new MemoryStream(bytes)) OwnedFiles.Delete(Location,Package.Hash(s));
                OwnedFiles.Empty(Path.GetDirectoryName(Location));
            }
        }
        if(OwnedFiles.Hash(Exe)!=ImageHash)throw new IOException("启动器已被其他程序替换，已保留该文件。");
        progress(4);
    }

    internal void RemoveShortcut()
    {
        string link=OwnedFiles.Child(Desktop,"Mimi-mods.lnk");
        if(!File.Exists(link))return;
        var digest=OwnedFiles.Hash(link);
        var type=Type.GetTypeFromProgID("WScript.Shell",true);
        object shell=Activator.CreateInstance(type), sc=null;
        bool same=false;
        try
        {
            sc=type.InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{link});
            string dest=(string)sc.GetType().InvokeMember("TargetPath",BindingFlags.GetProperty,null,sc,null);
            same=OwnedFiles.Eq.Equals(dest,Exe);
        }
        finally
        {
            if(sc!=null)Marshal.FinalReleaseComObject(sc);
            Marshal.FinalReleaseComObject(shell);
        }
        if(same)OwnedFiles.Delete(link,digest);
    }

    // Only this launcher's WebView2 user data folder is a dedicated, disposable tree.
    // Every other folder, even the installation folder, uses an explicit list of files.
    static void WalkProfile(string dir,bool apply)
    {
        foreach(string item in Directory.GetFileSystemEntries(OwnedFiles.Check(dir)))
        {
            OwnedFiles.Check(item);
            if(Directory.Exists(item)) WalkProfile(item,apply);
            else if(apply) OwnedFiles.Delete(item,null);
        }
        if(apply) OwnedFiles.Empty(dir);
    }

    internal void RemoveProfile()
    {
        string data=OwnedFiles.Child(Profile,@"Browser\Profile");
        OwnedFiles.Retry(()=>{if(Directory.Exists(data))WalkProfile(data,true);});
        foreach(var key in new[]{"language","guide","motion","padGuide","macroGuide","setupGuide","setupNight"})
            OwnedFiles.Delete(OwnedFiles.Child(Profile,@"Interface\"+key+".txt"),null);
        OwnedFiles.Empty(OwnedFiles.Child(Profile,"Interface"));
        foreach(var f in new[]{"look.txt","wall.dat","backrooms-pad-v1.txt","keyboard-mouse-macros.v1",
            "dawn-icon.choice","renderer.log",ManagedGames.Index})
            OwnedFiles.Delete(OwnedFiles.Child(Profile,f),null);
        if(Directory.Exists(Profile))
        {
            foreach(var file in Directory.GetFiles(Profile))
                if(Regex.IsMatch(Path.GetFileName(file),@"^(?:keyboard-mouse-macros\.v1\.[a-f0-9]{32}\.bak|(?:backrooms-pad-v1\.txt\.|macro-|\.icon-)?[a-f0-9]{32}\.tmp)$"))
                    OwnedFiles.Delete(file,null);
        }
        if(Directory.Exists(Profile))
            foreach(var d in Directory.GetDirectories(Profile,"ViGEm-*"))
            {
                if(!Regex.IsMatch(Path.GetFileName(d),@"^ViGEm-[a-f0-9]{32}$")) continue;
                string driver=OwnedFiles.Child(d,"ViGEmBus_1.22.0_x64_x86_arm64.exe");
                if(File.Exists(driver) && OwnedFiles.Hash(driver)=="89220A7865076B342892F98865F3499FB7C4CFD673159E89D352C360FD014C6A")
                    OwnedFiles.Delete(driver,"89220A7865076B342892F98865F3499FB7C4CFD673159E89D352C360FD014C6A");
                OwnedFiles.Empty(d);
            }
        // A loaded native WebView2Loader.dll may remain locked until the host exits.
        if(File.Exists(OwnedFiles.Check(Loader)) && OwnedFiles.Hash(Loader)!=LoaderHash)
            Retained.Add(Loader);
        if(!File.Exists(Loader))
        {
            OwnedFiles.Trim(Loader,Profile);
            OwnedFiles.Empty(Profile);
            OwnedFiles.Empty(Path.GetDirectoryName(Profile));
        }
    }
}

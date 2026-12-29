using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

internal static class OwnedFiles
{
    internal static readonly StringComparer Eq = StringComparer.OrdinalIgnoreCase;

    static string LocalPath(string file)
    {
        if (String.IsNullOrWhiteSpace(file) || !Regex.IsMatch(file, @"^[A-Za-z]:[\\/]") ||
            file.IndexOf(':',2)>=0 || file.IndexOfAny(new[]{'*','?','\0','\r','\n'})>=0 ||
            file.Substring(3).Split('\\','/').Any(s=>s.EndsWith(".") || s.EndsWith(" ")))
            throw new IOException("无法确认本地路径。\n"+file);
        string full = Path.GetFullPath(file).TrimEnd('\\');
        if (full.Length<=3 || new DriveInfo(full.Substring(0,3)).DriveType==DriveType.Network)
            throw new IOException("请选择本机的安装文件夹。");
        return full;
    }

    // Steam and the game folder may each be a junction. Resolve only a selected
    // library/game boundary, never a relative file, backup or application path.
    internal static string GameFolder(string path)
    {
        string local=LocalPath(path);
        if(!Directory.Exists(local))return null;
        string root=Check(GamePath.Physical(local));
        if(!Directory.Exists(root)) throw new IOException("无法确认游戏目录。\n"+path);
        return root;
    }

    // Every destructive target, including its physical ancestors, stays link-free.
    internal static string Check(string file)
    {
        string full=LocalPath(file);
        for (string p=full; !String.IsNullOrEmpty(p) && p.Length>3; p=Path.GetDirectoryName(p))
        {
            GamePath.NoLink(p);
        }
        return full;
    }

    internal static string Child(string root, string name)
    {
        if (String.IsNullOrEmpty(name) || Path.IsPathRooted(name) ||
            name.Split('\\','/').Any(x=>x=="" || x=="." || x==".."))
            throw new IOException("相对路径异常。");
        var p = Check(Path.Combine(root,name));
        if (!p.StartsWith(Path.GetFullPath(root).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))
            throw new IOException("路径超出文件夹。");
        return p;
    }

    internal static string Hash(string f) { return Package.Finger(Check(f)); }

    internal static void Delete(string f, string digest)
    {
        f = Check(f);
        if (!File.Exists(f)) return;
        if (digest=="-" || (digest!=null && Hash(f)!=digest))
            throw new IOException("文件已更改，已保留。\n"+f);
        File.Delete(Check(f));
    }

    internal static void Empty(string dir)
    {
        dir=Check(dir);
        if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
            Directory.Delete(dir,false);
    }

    internal static void Trim(string path, string stop)
    {
        stop = Check(stop);
        var p=Path.GetDirectoryName(path);
        while (!String.IsNullOrEmpty(p) && p.StartsWith(stop+"\\",StringComparison.OrdinalIgnoreCase))
        {
            Empty(p);
            p=Path.GetDirectoryName(p);
        }
    }

    internal static void AtomicText(string path, string value)
    {
        Check(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var t=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        using (var f=File.Open(t,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using (var w=new StreamWriter(f,new UTF8Encoding(false))) w.Write(value);
        try
        {
            if(File.Exists(Check(path))) File.Replace(t,path,null);
            else File.Move(t,path);
        }
        finally { if (File.Exists(t)) File.Delete(t); }
    }

    internal static byte[] Read(string f, int limit)
    {
        if (new FileInfo(Check(f)).Length>limit) throw new IOException("记录过大，已保留。\n"+f);
        return File.ReadAllBytes(f);
    }

    internal static void Retry(Action work)
    {
        for (int i=0;;i++)
        {
            try { work(); return; }
            catch(IOException) { if(i>=35) throw; }
            catch(UnauthorizedAccessException) { if(i>=35) throw; }
            Thread.Sleep(200);
        }
    }
}

// An explicit, app-written list of game roots handles multiple Steam libraries
// and manual selections. A path alone never authorizes deleting any game file.
internal static class ManagedGames
{
    internal const string Index = "managed-games-4.11.txt";
    internal static string Profile { get; set; }
    static readonly object Gate=new object();

    internal static void Remember(string root, bool left)
    {
        if (Profile==null) return;
        try
        {
            lock(Gate)
            {
                var index=OwnedFiles.Child(Profile,Index);
                var physical=OwnedFiles.GameFolder(root);
                if(physical==null)return;
                var row=(left?"L":"B")+"\t"+physical;
                var lines=Load(Profile);
                if(!lines.Contains(row,OwnedFiles.Eq))
                    OwnedFiles.AtomicText(index,String.Join("\r\n",lines.Concat(new[]{row}))+"\r\n");
            }
        }
        catch(IOException) { }
        catch(UnauthorizedAccessException) { }
        catch(InvalidOperationException) { }
    }

    internal static string[] Load(string profile)
    {
        var f=OwnedFiles.Child(profile,Index);
        if (!File.Exists(f)) return new string[0];
        var lines=Encoding.UTF8.GetString(OwnedFiles.Read(f,65536)).Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
        if(lines.Length>128 || lines.Any(x=>!Regex.IsMatch(x,@"^[BL]\t[A-Za-z]:\\[^\t]+$")))
            throw new IOException("游戏目录记录异常，已保留。\n"+f);
        return lines;
    }
}

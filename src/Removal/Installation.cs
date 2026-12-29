using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Security.Cryptography;
using Microsoft.Win32;

// Only Setup registers an installation. Running an extracted copy stays portable.
internal static class MimiInstall
{
    internal const string InstallGate = @"Local\MimiMods_InstallOrRemove_411";
    internal const string Parent = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
    internal const string Owner = "Mimi-mods.Windows.4.11";
    internal const string App = "Mimi-mods.exe";
    // A native prerequisite check now launches Setup from a private, temporary
    // folder. Ownership receipts must still refer to the file the user opened.
    internal static string SetupFile=typeof(MimiInstall).Assembly.Location;
    [StructLayout(LayoutKind.Sequential)]
    struct Identity
    {
        internal uint attributes, createdLow, createdHigh, accessLow, accessHigh, writeLow, writeHigh;
        internal uint volume, lengthHigh, lengthLow, links, indexHigh, indexLow;
    }

    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool GetFileInformationByHandle(Microsoft.Win32.SafeHandles.SafeFileHandle file,out Identity id);

    internal static string IdentityOf(FileStream f)
    {
        Identity id;
        if(!GetFileInformationByHandle(f.SafeFileHandle,out id) || id.links!=1) return null;
        return "Mimi.Part/1 "+id.volume.ToString("X8")+id.indexHigh.ToString("X8")+id.indexLow.ToString("X8")+
            id.createdHigh.ToString("X8")+id.createdLow.ToString("X8");
    }

    internal static string MarkPart(FileStream f,bool created)
    {
        try
        {
            string id=IdentityOf(f), note=f.Name+".mimi";
            if(id==null) return null;
            if(created && !File.Exists(note))
            {
                using(var w=new FileStream(note,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    var bytes=Encoding.ASCII.GetBytes(id);
                    w.Write(bytes,0,bytes.Length);
                }
            }
            return SamePart(note,id)?id:null;
        }
        catch(IOException) {return null;}
        catch(UnauthorizedAccessException) {return null;}
    }

    static bool SamePart(string note,string id)
    {
        var f=new FileInfo(note);
        return id!=null && f.Exists && (f.Attributes & FileAttributes.ReparsePoint)==0 &&
            f.Length==id.Length && File.ReadAllText(note,Encoding.ASCII)==id;
    }

    internal static void ForgetPart(string stage,string id)
    {
        try { if(SamePart(stage+".mimi",id))File.Delete(stage+".mimi"); }
        catch(IOException){}
        catch(UnauthorizedAccessException){}
    }

    internal static void RememberSetup(string folder)
    {
        try
        {
            string exe=SetupFile;
            string expected=Path.Combine(folder,"Mimi-mods-Setup-"+typeof(MimiInstall).Assembly.GetName().Version+".exe");
            if(!String.Equals(exe,expected,StringComparison.OrdinalIgnoreCase))return;
            using(var f=File.OpenRead(exe))
            using(var sha=SHA256.Create())
            using(var note=File.Open(exe+".mimi",FileMode.CreateNew,FileAccess.Write,FileShare.None))
            {
                byte[] bytes=Encoding.ASCII.GetBytes(BitConverter.ToString(sha.ComputeHash(f)).Replace("-",""));
                note.Write(bytes,0,bytes.Length);
            }
        }
        catch(IOException){}
        catch(UnauthorizedAccessException){}
    }

    internal static string Id(string folder)
    {
        var path = Path.GetFullPath(folder).TrimEnd('\\').ToUpperInvariant();
        using (var sha = SHA256.Create())
            return "Mimi-mods-" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(path)), 0, 12).Replace("-", "");
    }

    internal static string Command(string folder)
    {
        return "\"" + Path.Combine(Path.GetFullPath(folder), App) + "\" --uninstall";
    }

    internal static bool Ours(RegistryKey k, string folder)
    {
        return k != null && k.GetValue("MimiModsOwner") as string == Owner &&
            String.Equals(k.GetValue("InstallLocation") as string, folder, StringComparison.OrdinalIgnoreCase) &&
            String.Equals(k.GetValue("UninstallString") as string, Command(folder), StringComparison.OrdinalIgnoreCase);
    }

    internal static bool Register(RegistryKey parent, string path, string version)
    {
        string folder = Path.GetFullPath(path).TrimEnd('\\');
        var exe = Path.Combine(folder, App);
        if (!File.Exists(exe) || (File.GetAttributes(exe) & FileAttributes.ReparsePoint) != 0) return false;
        var name = Id(folder);
        using (var prior = parent.OpenSubKey(name))
            if (prior != null && !Ours(prior,folder)) return false;
        long bytes = 0;
        foreach (var file in new[] {exe, Path.Combine(folder,"Mimi-4.11-backrooms.pack"), Path.Combine(folder,"Mimi-4.11-l4d2.pack")})
        {
            var info = new FileInfo(file);
            if (info.Exists && (info.Attributes & FileAttributes.ReparsePoint) == 0) bytes += info.Length;
        }
        using (var k = parent.CreateSubKey(name))
        {
            k.SetValue("MimiModsOwner",Owner);
            k.SetValue("InstallLocation",folder);
            k.SetValue("UninstallString",Command(folder));
            k.SetValue("DisplayIcon","\"" + exe + "\",0");
            k.SetValue("DisplayVersion",version);
            k.SetValue("Publisher","Mimi-mods");
            k.SetValue("URLInfoAbout","https://mimi.pwpxx.top/");
            k.SetValue("EstimatedSize",(int)Math.Min(Int32.MaxValue, (bytes+1023)/1024),RegistryValueKind.DWord);
            k.SetValue("NoModify",1,RegistryValueKind.DWord);
            k.SetValue("NoRepair",1,RegistryValueKind.DWord);
            k.SetValue("DisplayName","Mimi-mods");
            return Ours(k,folder);
        }
    }

    internal static bool Register(string folder)
    {
        try
        {
            using (var parent = Registry.CurrentUser.CreateSubKey(Parent))
                return Register(parent,folder,typeof(MimiInstall).Assembly.GetName().Version.ToString());
        }
        catch (Exception) { return false; } // The launcher also has its own uninstall button.
    }
}

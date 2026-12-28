using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;

internal static class DownloadTests
{
    static void Assert(bool ok, string why)
    {
        if (!ok)
            throw new Exception(why);
    }

    static void Locations()
    {
        var c = new InstallLocation.Disk { Root = @"C:\", Type = DriveType.Fixed, Available = 900000000000L };
        var d = new InstallLocation.Disk { Root = @"D:\", Type = DriveType.Fixed, Available = 5000000000L };
        var e = new InstallLocation.Disk { Root = @"E:\", Type = DriveType.Fixed, Available = 8000000000L };
        var drives = new[] { e, c, d };
        long small = Downloader.Total(false), large = Downloader.Total(true);
        Assert(InstallLocation.Choose(drives, large, c.Root) == @"D:\Mimi-mods", "prefer D even if E is larger");
        Assert(InstallLocation.Choose(drives, large, d.Root) == @"E:\Mimi-mods", "skip D when it is Windows");
        d.Available = small;
        Assert(InstallLocation.Choose(drives, small, c.Root) == @"D:\Mimi-mods", "small install fits");
        Assert(InstallLocation.Choose(drives, large, c.Root) == @"E:\Mimi-mods", "full install needs another disk");
        d.Type = DriveType.Removable;
        Assert(InstallLocation.Choose(drives, small, c.Root) == @"E:\Mimi-mods", "skip USB");
        e.Type = DriveType.Network;
        Assert(InstallLocation.Choose(drives, small, c.Root) == null, "system disk needs user choice");
        Assert(InstallLocation.Inside(@"D:\Mimi-mods") == @"D:\Mimi-mods", "do not nest a second folder");
        Assert(InstallLocation.Inside(@"E:\Games\Mimi-mods") == @"E:\Games\Mimi-mods", "custom base");
        Console.WriteLine("PASS data drive selection, USB avoidance, disk size and folder names.");
    }

    static void Manifest()
    {
        Locations();
        Assert(Downloader.All.Length == 33, "unexpected files");
        Assert(Downloader.Total(true) - Downloader.Total(false) == 2769116270L, "optional download length");
        Assert(Downloader.All.Select(p => p.Name).Distinct().Count() == Downloader.All.Length, "duplicate name");
        Assert(Downloader.All.Last().Name == "Mimi-mods.exe", "application name");
        Assert(Downloader.Prefixes.Length >= 6 && Downloader.Prefixes[0] == "", "direct route + five alternatives");
        Assert(Downloader.Prefixes.Skip(1).All(x => new Uri(x).Scheme == "https"), "non HTTPS mirror");
        Assert(Downloader.Prefixes.Distinct().Count() == Downloader.Prefixes.Length, "duplicate mirror");
        Assert(Downloader.AppRelease.EndsWith("/v4.11.1/") && Downloader.Release.EndsWith("/v4.11/")
            && Downloader.SiteApp == "https://mimi.pwpxx.top/v4.11.1/Mimi-mods.exe"
            && Downloader.SiteAlias == "https://mimi-mods.vercel.app/v4.11.1/Mimi-mods.exe","component versions");
        Console.WriteLine("Manifest, HTTPS fallback routes and component sizes verified.");
    }

    static void Volumes(string payload, string target)
    {
        if (Directory.Exists(target))
            throw new IOException("Use a new empty test folder.");
        Directory.CreateDirectory(target);
        long highest = 0;
        Action<long, long, string> progress = (done, total, label) =>
        {
            Assert(done >= 0 && done <= total && label.Length > 0, "progress");
            highest = Math.Max(highest, done);
        };
        var cancel = new CancellationTokenSource();
        var first = new Downloader(target, false, progress, cancel.Token);
        int attempts = 0;
        first.TestSource = (url, offset) =>
        {
            attempts++;
            if (attempts == 1)
            {
                Assert(url.StartsWith(Downloader.Release), "first try must use GitHub");
                throw new WebException("offline");
            }
            if (attempts == 2)
            {
                Assert(url.StartsWith("https://gh-proxy.com/"), "a mirror must be attempted");
                return new MemoryStream(new byte[96 * 1024 * 1024]);
            }
            Assert(offset == 0, "a bad hash must restart at zero");
            if (url.EndsWith("backrooms-02.bin"))
            {
                cancel.Cancel();
                cancel.Token.ThrowIfCancellationRequested();
            }
            return File.OpenRead(Path.Combine(payload, Path.GetFileName(url)));
        };
        try
        {
            first.Run(false);
            throw new Exception("did not cancel");
        }
        catch (OperationCanceledException) { }
        Assert(attempts == 4, "did not reject corrupted mirror or try fallback");
        var temp = Path.Combine(target, "Mimi-4.11-backrooms.pack.downloading");
        Assert(new FileInfo(temp).Length == 96 * 1024 * 1024, "keep verified first chunk");
        using (var file = File.Open(temp, FileMode.Append))
        using (var part = File.OpenRead(Path.Combine(payload, "backrooms-02.bin")))
        {
            var prefix = new byte[65536];
            part.Read(prefix, 0, prefix.Length);
            file.Write(prefix, 0, prefix.Length);
        }
        int count = 0;
        var basic = new Downloader(target, false, progress, CancellationToken.None);
        basic.TestSource = (url, offset) =>
        {
            count++;
            var name = Path.GetFileName(url);
            Assert(!name.StartsWith("l4d2-") && name != "backrooms-01.bin", "unexpected download");
            if (count == 1)
                Assert(name == "backrooms-02.bin" && offset == 65536, "resume byte range");
            var path =
                name == "Mimi-mods.exe"
                    ? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name)
                    : Path.Combine(payload, name);
            var stream = File.OpenRead(path);
            stream.Position = offset;
            return stream;
        };
        basic.Run(false);
        Assert(count == 4 && highest == Downloader.Total(false), "incorrect basic install");
        Assert(!File.Exists(Path.Combine(target, "Mimi-4.11-l4d2.pack")), "optional files not requested");
        Console.WriteLine("PASS failed origin, incorrect mirror, cancel, resume and base only.");
        var add = new Downloader(target, true, progress, CancellationToken.None);
        count = 0;
        add.TestSource = (url, offset) =>
        {
            string name = Path.GetFileName(url);
            Assert(name.StartsWith("l4d2-"), "downloaded an existing component");
            count++;
            var file = File.OpenRead(Path.Combine(payload, name));
            file.Position = offset;
            return file;
        };
        add.Run(true);
        Assert(count == 28 && highest == Downloader.Total(true), "missing optional content");
        var recheck = new Downloader(target, true, progress, CancellationToken.None);
        recheck.TestSource = (url, offset) =>
        {
            throw new Exception("downloaded verified file twice");
        };
        recheck.Run(true);
        Console.WriteLine("PASS optional installation, all hashes and local file reuse.");

        var emergency = new Downloader(Path.Combine(target, "fallback"), false, progress, CancellationToken.None);
        int sources = 0;
        bool triedCustomDomain = false;
        emergency.TestSource = (url, offset) =>
        {
            if (url.EndsWith("backrooms-01.bin"))
            {
                Assert(url.StartsWith(Downloader.Prefixes[sources] + Downloader.Release), "wrong source order");
                if (++sources < Downloader.Prefixes.Length) throw new WebException("unavailable");
            }
            if (url.EndsWith("Mimi-mods.exe"))
            {
                if (url == Downloader.SiteApp) triedCustomDomain = true;
                if (url != Downloader.SiteAlias) throw new WebException("exe blocked");
                Assert(triedCustomDomain, "custom domain should precede Vercel alias");
                return File.OpenRead(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Mimi-mods.exe"));
            }
            return File.OpenRead(Path.Combine(payload, Path.GetFileName(url)));
        };
        emergency.Run(false);
        Assert(sources == Downloader.Prefixes.Length && triedCustomDomain, "missing fallback");

        var local = new Downloader(Path.Combine(target, "offline"), false, progress, CancellationToken.None);
        local.Offline = payload;
        local.TestSource = (url, offset) =>
        {
            Assert(url.EndsWith("Mimi-mods.exe"), "offline parts were not reused");
            return File.OpenRead(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Mimi-mods.exe"));
        };
        local.Run(false);
        Console.WriteLine("PASS final mirror, website executable and offline pack volumes.");
    }

    static void Upgrade(string previous,string target)
    {
        string app=Path.Combine(target,"Mimi-mods.exe");
        string current=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Mimi-mods.exe");
        Assert(!Downloader.CanUpdate(target) && !File.Exists(app+".downloading"), "unexpected starting file");
        File.Copy(previous,app,true);
        Assert(Downloader.CanUpdate(target),"wrong original launcher");
        int count=0;
        var update=new Downloader(target,false,delegate{},CancellationToken.None);
        update.TestSource=(url,offset)=>{
            Assert(url==Downloader.AppRelease+"Mimi-mods.exe" && offset==0,"unexpected update download");
            count++;
            return File.OpenRead(current);
        };
        update.Run(false);
        Assert(count==1 && !Downloader.CanUpdate(target) && File.ReadAllBytes(app).SequenceEqual(File.ReadAllBytes(current)),
            "update should replace the verified executable only");
        File.Copy(previous,app,true);
        using(var file=File.Open(app,FileMode.Open,FileAccess.ReadWrite))
        {
            byte b=(byte)file.ReadByte();
            file.Position=0;
            file.WriteByte((byte)(b^1));
        }
        Assert(!Downloader.CanUpdate(target),"modified file should not match the release");
        var custom=File.ReadAllBytes(app);
        bool refused=false;
        try { update.Run(false); }
        catch(IOException) { refused=true; }
        Assert(refused && count==1 && custom.SequenceEqual(File.ReadAllBytes(app)), "unknown build was overwritten");
        File.Copy(current,app,true);
        Console.WriteLine("PASS 4.11 upgrade, one executable requested, changed binary preserved.");
    }

    public static int Main(string[] args)
    {
        try
        {
            Manifest();
            if (args.Length >= 2 && args[0].Length > 0 && args[1].Length > 0)
                Volumes(args[0], args[1]);
            if(args.Length>=3 && args[2].Length>0 && args[1].Length>0 && args[0].Length>0)
                Upgrade(args[2],args[1]);
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 1;
        }
    }
}

using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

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
        var mirrors = Enumerable.Range(1,Downloader.Prefixes.Length-1).ToArray();
        Assert(mirrors.Length >= 12 && Downloader.Prefixes[0] == "", "direct route and twelve or more mirrors");
        Assert(Downloader.Prefixes.Skip(1).All(x => new Uri(x).Scheme == "https"), "non HTTPS mirror");
        Assert(Downloader.Prefixes.Distinct().Count() == Downloader.Prefixes.Length, "duplicate mirror");
        foreach (int route in mirrors)
        {
            var origin=new Uri(Downloader.Prefixes[route]);
            Assert(origin.GetLeftPart(UriPartial.Authority)+"/"==origin.AbsoluteUri &&
                   origin.IsDefaultPort && origin.UserInfo=="" && !origin.IsLoopback,"expected a public mirror root");
            foreach (var part in Downloader.All)
                Assert(Downloader.Source(route,part)==origin.AbsoluteUri+
                    (part.Group=="app"?Downloader.AppRelease:Downloader.Release)+part.Name,"wrong mirror URL");
        }
        Assert(Downloader.AppRelease.EndsWith("/v4.11.2.10/") && Downloader.Release.EndsWith("/v4.11/")
            && Downloader.SiteApp == "https://mimi.pwpxx.top/v4.11.2.10/Mimi-mods.exe"
            && Downloader.SitePack == "https://mimi.pwpxx.top/dist/v4.11/","component versions");
        int sample=Downloader.SampleSize;
        double fast=Downloader.Estimate(100663296,sample,1200,32);
        double slow=Downloader.Estimate(100663296,sample,360,220);
        Assert(Downloader.Pick(fast,slow)==0 && Downloader.Pick(slow,fast)==-1, "bandwidth over initial latency");
        Assert(Downloader.Pick(double.PositiveInfinity,slow)==-1 &&
               Downloader.Pick(fast,double.PositiveInfinity)==0 &&
               Downloader.Pick(double.PositiveInfinity,double.PositiveInfinity)==0,"one or both probes blocked");
        Assert(Downloader.RouteOrder(-1).SequenceEqual(new[]{-1,0}.Concat(mirrors).Concat(new[]{-1})),"website first");
        Assert(Downloader.RouteOrder(0).SequenceEqual(new[]{0,-1}.Concat(mirrors).Concat(new[]{0})),"origin first");
        Assert(Downloader.RouteOrder(3).SequenceEqual(new[]{3,0,-1}.Concat(mirrors.Where(r=>r!=3)).Concat(new[]{3})),"sticky fallback");
        var ranked=Downloader.Rank(new[]{0,-1,1,5},new[]{slow,double.PositiveInfinity,fast,double.NaN});
        Assert(ranked.SequenceEqual(new[]{1,0}),"ignore unavailable probes");
        Assert(Downloader.Candidates(1,ranked,false).SequenceEqual(new[]{1,0}.Concat(mirrors.Skip(1)).Concat(new[]{1})),"volume routes without CDN");
        Assert(Downloader.Candidates(5,new[]{-1,5,1},false).SequenceEqual(
            new[]{5,-1,1,0}.Concat(mirrors.Where(r=>r!=1 && r!=5)).Concat(new[]{5})),"sticky source and enabled CDN");
        Assert(Downloader.Candidates(0,new int[0],false).SequenceEqual(new[]{0}.Concat(mirrors).Concat(new[]{0})),"failed probes still try all mirrors");
        Assert(Downloader.Candidates(-2,new[]{-2,0},true).Contains(-1) &&
               Downloader.Source(-2,Downloader.All.Last())=="https://mimi-mods.vercel.app/v4.11.2.10/Mimi-mods.exe","site alias fallback");
        var canceled=new CancellationToken(true);
        try { Downloader.Fastest("invalid","invalid",100663296,canceled); throw new Exception("expected cancellation"); }
        catch(OperationCanceledException) { }
        Console.WriteLine("PASS speed scoring, source order, unavailable routes and cancellation.");
        Console.WriteLine("Manifest, HTTPS fallback routes and component sizes verified.");
    }

    static void Scheduling()
    {
        Assert(Downloader.ValidRange(HttpStatusCode.OK,null,100,0) &&
            !Downloader.ValidRange(HttpStatusCode.OK,null,100,10) &&
            Downloader.ValidRange(HttpStatusCode.PartialContent,"bytes 10-99/100",100,10) &&
            !Downloader.ValidRange(HttpStatusCode.PartialContent,"bytes 0-99/100",100,10) &&
            !Downloader.ValidRange(HttpStatusCode.NoContent,null,100,0),"do not clobber a prefix on a full or stale response");
        Assert(!Downloader.Slow(4096,5999,10000000) && Downloader.Slow(4096,6000,10000000),
            "short pauses or a few KB per second");
        Assert(!Downloader.Slow(6*128*1024,6000,10000000) && !Downloader.Slow(4000,6100,900),
            "finish a healthy or nearly completed transfer");
        Assert(Downloader.Rate(3300,1000).EndsWith(" KB/s") &&
               Downloader.Rate(2*1024*1024,1000).EndsWith(" MB/s"),"download rate units");
        var hosts = new[]{0,1,2,3,4,5};
        var costs = new[]{10.0,10.4,10.9,11.4,20,Double.PositiveInfinity};
        int[] hits = new int[hosts.Length];
        for (int i=0;i<100;i++)
            hits[Downloader.Balance(hosts,costs,(i+.5)/100)[0]]++;
        Assert(hits.SequenceEqual(new[]{25,25,25,25,0,0}),"spread comparable hosts only");
        var utc = DateTimeOffset.UtcNow;
        Assert(Downloader.RetrySeconds(429,"120",utc)==120 &&
               Downloader.RetrySeconds(503,utc.AddMinutes(2).ToString("R"),utc)==120 &&
               Downloader.RetrySeconds(429,"bad",utc)==45 &&
               Downloader.RetrySeconds(500,"123",utc)==0, "server retry delay");
        long ms=0;
        var d = new Downloader(Path.GetTempPath(),false,delegate{},CancellationToken.None);
        d.TestClock = () => ms;
        int active=0, last=Downloader.Prefixes.Length-1;
        var seen = new System.Collections.Generic.HashSet<int>();
        d.TestProbe=(route,cancel) => {
            Assert(Interlocked.Increment(ref active)<=Downloader.ProbeLimit,"probe fan-out");
            try
            {
                lock(seen) Assert(seen.Add(route),"repeated probe");
                Thread.Sleep(12);
                return route==last?100:Double.PositiveInfinity;
            }
            finally { Interlocked.Decrement(ref active); }
        };
        var order = d.Measure(Downloader.All[0], CancellationToken.None);
        var all=Enumerable.Range(-1,last+2);
        Assert(order.SequenceEqual(new[]{last}) && seen.SetEquals(all) && active==0,"last mirror reachable with old routes offline");
        seen.Clear();
        Assert(d.Measure(Downloader.All.Last(),CancellationToken.None).SequenceEqual(new[]{last}) &&
            seen.SetEquals(all.Concat(new[]{-2})),"launcher also tries new mirrors");
        d.PauseRoute(last,120);
        seen.Clear();
        ms=119000;
        Assert(!d.Measure(Downloader.All[0], CancellationToken.None).Any() && seen.SetEquals(all.Where(n=>n!=last)),
            "busy source excluded even from probes");
        ms=122000;
        Assert(d.Available(last),"expired backoff");
        int started=0;
        d.TestProbe=(route,cancel) => { Interlocked.Increment(ref started); return 20; };
        order=d.Measure(Downloader.All[0],CancellationToken.None);
        Assert(order.Length>=Downloader.ProbeTarget && started<=Downloader.ProbeTarget+Downloader.ProbeLimit-1,
            "a healthy network must not probe every mirror");
        Assert(Downloader.SampleSize * (last+3) <= 1024*1024,"probe budget per group");
        Console.WriteLine("PASS bounded probes, new mirrors, near-tie spread, 429/503 cooldown and speed thresholds.");
    }

    sealed class TimedStream : MemoryStream
    {
        readonly Action advance;
        public TimedStream(byte[] data,long offset,Action advance) : base(data,false)
        {
            Position=offset;
            this.advance=advance;
        }
        public override int Read(byte[] buffer,int start,int count)
        {
            advance();
            return base.Read(buffer,start,Math.Min(4096,count));
        }
    }

    // Real file writes and SHA checks with a virtual transfer clock. No public
    // mirrors, game folders, accounts or network connections are used here.
    static void Congestion()
    {
        byte[] data = new byte[256*1024];
        new Random(4122).NextBytes(data);
        string sha;
        using(var h=SHA256.Create()) sha=BitConverter.ToString(h.ComputeHash(data)).Replace("-","");
        var part=new Downloader.Part("backrooms backrooms-01.bin "+data.Length+" "+sha);
        var path=Path.Combine(Path.GetTempPath(),"Mimi-net-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        try
        {
            Parallel.For(0,100,new ParallelOptions{MaxDegreeOfParallelism=12},client=>
            {
                int calls=0;
                long ms=0;
                bool allSlow=(client%10==0);
                var d=new Downloader(path,false,delegate{},CancellationToken.None);
                d.TestClock=()=>ms;
                d.TestSource=(url,offset)=>
                {
                    int n=calls++;
                    Assert(offset==4096*n,"must preserve every slow prefix when switching");
                    if(allSlow && n==Downloader.Prefixes.Length+1)
                        Assert(url==Downloader.Prefixes[2]+Downloader.Release+part.Name,"best sustained slow route");
                    Assert(n<Downloader.Prefixes.Length+2,"unbounded retries");
                    int delay=allSlow ? (n==3?6050:11000) : n<2?6250:1;
                    return new TimedStream(data,offset,()=>ms+=delay);
                };
                string location=Path.Combine(path,"test-"+client+".part");
                using(var output=new FileStream(location,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,4096,FileOptions.DeleteOnClose))
                {
                    d.Fetch(part,output,0,0,"test");
                    Assert(calls==(allSlow ? Downloader.Prefixes.Length+2 : 3) && output.Length==data.Length,"bounded completion");
                }
            });
            Console.WriteLine("PASS 100 simulated installs (up to 12 parallel), two slow routes, all slow, exact offsets and final hashes.");
        }
        finally { Directory.Delete(path); }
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
                Assert(url.StartsWith(Downloader.SitePack), "the first-party host comes before mirrors");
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
        basic.TestPreferred = -1;
        basic.TestSource = (url, offset) =>
        {
            count++;
            var name = Path.GetFileName(url);
            Assert(!name.StartsWith("l4d2-") && name != "backrooms-01.bin", "unexpected download");
            if (count == 1)
                Assert(name == "backrooms-02.bin" && offset == 65536 && url.StartsWith(Downloader.SitePack), "resume on faster source");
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
                string prefix=sources==0?Downloader.Release:sources==1?Downloader.SitePack:Downloader.Prefixes[sources-1]+Downloader.Release;
                Assert(url.StartsWith(prefix),"wrong source order");
                if (++sources <= Downloader.Prefixes.Length) throw new WebException("unavailable");
            }
            if (url.EndsWith("Mimi-mods.exe"))
            {
                if (url == Downloader.SiteApp) triedCustomDomain = true;
                if (!triedCustomDomain) throw new WebException("exe blocked");
                return File.OpenRead(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Mimi-mods.exe"));
            }
            return File.OpenRead(Path.Combine(payload, Path.GetFileName(url)));
        };
        emergency.Run(false);
        Assert(sources == Downloader.Prefixes.Length+1 && triedCustomDomain, "missing fallback");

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
        Console.WriteLine("PASS old release upgrade, one executable requested, changed binary preserved.");
    }

    public static int Main(string[] args)
    {
        try
        {
            Manifest();
            Scheduling();
            Congestion();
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

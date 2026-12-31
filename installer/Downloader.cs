using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

// Release names, sizes and SHA-256 digests are built into the installer.
// Mirrors only receive public URLs. They cannot supply a different manifest.
internal sealed class Downloader
{
    internal const string Release = "https://github.com/xxbbm/Mimi-mods/releases/download/v4.11/";
    // Fixed HTTPS endpoints only. Each route uses the same locally pinned length and hash.
    internal static readonly string[] Prefixes = {
        "", "https://gh-proxy.com/", "https://ghproxy.net/",
        "https://fastgit.cc/", "https://github.ednovas.xyz/", "https://gh-proxy.org/",
        "https://gh.monlor.com/", "https://ghm.078465.xyz/", "https://ghproxy.icu/",
        "https://git.yylx.win/", "https://gh.dpik.top/", "https://proxy.gitwarp.top/",
        "https://hub.glowp.xyz/"
    };
    internal const string AppRelease = "https://github.com/xxbbm/Mimi-mods/releases/download/v4.11.2.10/";
    internal const string SiteApp = "https://mimi.pwpxx.top/v4.11.2.10/Mimi-mods.exe";
    internal const string SiteAlias = "https://mimi-mods.vercel.app/v4.11.2.10/Mimi-mods.exe";
    // This endpoint redirects only to an explicitly configured CDN. No volume passes through a function.
    internal const string SitePack = "https://mimi.pwpxx.top/dist/v4.11/";
#if LAUNCHER
    internal string Offline = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Mimi-mods-files");
#else
    internal string Offline = Path.Combine(Path.GetDirectoryName(MimiInstall.SetupFile), "Mimi-mods-files");
#endif
    const string BaseName = "Mimi-4.11-backrooms.pack";
    const string OptionalName = "Mimi-4.11-l4d2.pack";
    const string AppName = "Mimi-mods.exe";

    internal sealed class Part
    {
        internal readonly string Group,
            Name,
            Hash;
        internal readonly long Length;

        internal Part(string row)
        {
            var p = row.Split(' ');
            Group = p[0];
            Name = p[1];
            Length = long.Parse(p[2]);
            Hash = p[3];
            if (Length <= 0 || Hash.Length != 64 || Path.GetFileName(Name) != Name)
                throw new InvalidDataException("安装器信息不完整，请重新下载安装器。");
        }
    }

    internal static readonly Part[] All = ReadParts();

    static Downloader()
    {
        // The system csc.exe can otherwise target the pre-4.7 TLS defaults.
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
    }

    static Part[] ReadParts()
    {
        using (var reader = new StreamReader(typeof(Downloader).Assembly.GetManifestResourceStream("Mimi.Parts")))
        {
            var rows = reader.ReadToEnd().Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            var parts = rows.Select(s => new Part(s)).ToArray();
            if (
#if !LAUNCHER
                parts.Count(p => p.Group == "app") != 1
                ||
#endif
                parts.Where(p => p.Group == "backrooms").Sum(p => p.Length) != 333161614L
                || parts.Where(p => p.Group == "l4d2").Sum(p => p.Length) != 2769116270L
            )
                throw new InvalidDataException("安装器信息不完整，请重新下载安装器。");
            return parts;
        }
    }

    internal static long Total(bool includeL4)
    {
        return All.Where(p => includeL4 || p.Group != "l4d2").Sum(p => p.Length);
    }

    readonly Action<long, long, string> report;
    readonly CancellationToken token;
    readonly string folder;
    readonly long total;
    readonly byte[] buffer = new byte[128 * 1024];
    readonly Stopwatch sinceReport = Stopwatch.StartNew();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool GetDiskFreeSpaceEx(string path, out ulong available, out ulong capacity, out ulong free);

    long finished;
    int preferred;

    internal Downloader(string folder, bool includeL4, Action<long, long, string> report, CancellationToken token)
    {
        this.folder = Path.GetFullPath(folder);
        this.report = report;
        this.token = token;
#if LAUNCHER
        total = All.Where(p => p.Group == "l4d2").Sum(p => p.Length);
#else
        total = Total(includeL4);
#endif
    }

#if LAUNCHER
    internal static void AddOptional(Action<long, long, string> report, CancellationToken token)
    {
        var d = new Downloader(AppDomain.CurrentDomain.BaseDirectory, true, report, token);
        d.token.ThrowIfCancellationRequested();
        d.CheckSpace(d.Remaining("l4d2", OptionalName));
        d.InstallGroup("l4d2", OptionalName, "求生之路 2 模组");
    }
#else
    internal static void Install(
        string folder,
        bool includeL4,
        Action<long, long, string> report,
        CancellationToken token
    )
    {
        var download = new Downloader(folder, includeL4, report, token);
        download.Run(includeL4);
    }

    internal void Run(bool includeL4)
    {
        token.ThrowIfCancellationRequested();
        Directory.CreateDirectory(folder);
        long needed = Remaining("backrooms", BaseName) + Remaining("app", AppName);
        if (includeL4)
            needed += Remaining("l4d2", OptionalName);
        CheckSpace(needed);
        // The app is made available only after all selected resources are complete.
        InstallGroup("backrooms", BaseName, "后室模组");
        if (includeL4)
            InstallGroup("l4d2", OptionalName, "求生之路 2 模组");
        InstallGroup("app", AppName, "启动器");
        report(total, total, "安装完成");
    }
#endif

    // Only an exact, known older release binary is eligible for in-place upgrade.
    // Leave all user builds, game packs and unrelated files untouched.
    internal static bool CanUpdate(string folder)
    {
#if LAUNCHER
        return false;
#else
        try
        {
            string path=Path.Combine(folder,AppName);
            var existing=new FileInfo(path);
            if(!existing.Exists || (existing.Attributes & FileAttributes.ReparsePoint)!=0) return false;
            using(var reader=new StreamReader(typeof(Downloader).Assembly.GetManifestResourceStream("Mimi.KnownLaunchers")))
            {
                string digest=null;
                string line;
                while((line=reader.ReadLine())!=null)
                {
                    string[] parts=line.Split(' ');
                    if(parts.Length!=3 || existing.Length!=long.Parse(parts[1])) continue;
                    if(digest==null)
                        using(var input=File.OpenRead(path))
                        using(var sha=SHA256.Create())
                            digest=BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");
                    if(digest==parts[2] && !All.Any(p=>p.Group=="app" && p.Hash==digest)) return true;
                }
                return false;
            }
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
#endif
    }

    long Remaining(string group, string filename)
    {
        string path = Path.Combine(folder, filename);
        RejectLinks(path);
        RejectLinks(path + ".downloading");
        if (File.Exists(path) && (group != "app" || !CanUpdate(folder)))
            return 0;
        long size = All.Where(p => p.Group == group).Sum(p => p.Length);
        var partial = new FileInfo(path + ".downloading");
        return Math.Max(0, size - (partial.Exists ? partial.Length : 0));
    }

    void CheckSpace(long required)
    {
        ulong available,
            capacity,
            free;
        if (GetDiskFreeSpaceEx(folder, out available, out capacity, out free) && available < (ulong)required)
        {
            string size =
                required > 1000000000
                    ? (required / 1e9).ToString("0.00") + " GB"
                    : Math.Ceiling(required / 1e6) + " MB";
#if LAUNCHER
            throw new IOException("启动器所在的盘空间不足，请先腾出约 " + size + " 的可用空间。");
#else
            throw new IOException("这里空间不足，还需约 " + size + " 的可用空间。请点「更改位置」换一个盘。");
#endif
        }
    }

    static void RejectLinks(string name)
    {
        if (File.Exists(name) && (File.GetAttributes(name) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("这里有同名的文件链接，请换一个空文件夹。");
    }

    void InstallGroup(string group, string filename, string title)
    {
        var parts = All.Where(p => p.Group == group).ToArray();
        string target = Path.Combine(folder, filename);
        string stage = target + ".downloading";
        RejectLinks(target);
        RejectLinks(stage);
        long length = parts.Sum(p => p.Length);
        bool upgrade = false;
        if (File.Exists(target))
        {
            report(finished, total, "正在检查已有的" + title);
            using (var file = File.OpenRead(target))
            {
                if (file.Length == length && parts.All(p => Matches(file, file.Position, p)))
                {
                    finished += length;
                    report(finished, total, "已找到" + title);
                    return;
                }
            }
            // Do not overwrite an unfamiliar file, including a manually modified build.
            upgrade = group == "app" && filename == AppName && CanUpdate(folder);
            if (!upgrade)
#if LAUNCHER
                throw new IOException(Studio.PackWindow.Recovery(filename));
#else
                throw new IOException("这里已有不同版本的 " + filename + "。请换一个文件夹，或先把原文件移走。");
#endif
        }

        bool created = !File.Exists(stage);
        string identity;
        using (var output = new FileStream(stage, created ? FileMode.CreateNew : FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            identity=MimiInstall.MarkPart(output,created);
            if (output.Length > length)
                throw new IOException("这里有其他未完成的下载，请换一个文件夹。");
            CheckSpace(length - output.Length);
            long start = 0;
            foreach (var part in parts)
            {
                token.ThrowIfCancellationRequested();
                long saved = Math.Min(part.Length, Math.Max(0, output.Length - start));
                if (saved == part.Length)
                {
                    report(finished, total, "正在检查已有的" + title);
                    if (!Matches(output, start, part))
                        saved = 0;
                }
                if (saved != part.Length && !CopyLocal(part, output, start, title))
                    Fetch(part, output, start, saved, title);
                start += part.Length;
                finished += part.Length;
                report(finished, total, "正在安装" + title);
            }
            output.Flush(true);
        }
        token.ThrowIfCancellationRequested();
        if (!upgrade) { File.Move(stage, target); MimiInstall.ForgetPart(stage,identity); return; }
        // Recheck just before the atomic swap. A failed replacement leaves
        // the verified download in place for the next attempt.
        RejectLinks(stage);
        if (!CanUpdate(folder))
            throw new IOException("原启动器已被修改，请核对安装目录后重试。");
        try { File.Replace(stage, target, null); MimiInstall.ForgetPart(stage,identity); }
        catch (IOException e) { throw new IOException("请先退出正在运行的 Mimi-mods，再重试更新。", e); }
        catch (UnauthorizedAccessException e) { throw new IOException("请先退出正在运行的 Mimi-mods，再重试更新。", e); }
    }

    bool Matches(Stream source, long start, Part part)
    {
        source.Position = start;
        using (var sha = SHA256.Create())
        {
            long remaining = part.Length;
            while (remaining > 0)
            {
                token.ThrowIfCancellationRequested();
                int read = source.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                if (read <= 0)
                    return false;
                sha.TransformBlock(buffer, 0, read, null, 0);
                remaining -= read;
            }
            sha.TransformFinalBlock(new byte[0], 0, 0);
            return BitConverter.ToString(sha.Hash).Replace("-", "") == part.Hash;
        }
    }

    // A friend can copy the original release files to this folder for an offline installation.
    // The optional directory is never enumerated. Only names in the embedded manifest are read.
    bool CopyLocal(Part part, FileStream output, long start, string title)
    {
        string file = Path.Combine(Offline, part.Name);
        if (!File.Exists(file)) return false;
        FileStream local;
        try
        {
            RejectLinks(file);
            local = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        using (local)
        {
            report(finished, total, "正在检查离线文件 " + part.Name);
            if (local.Length != part.Length || !Matches(local, 0, part)) return false;
            local.Position = 0;
            output.Position = start;
            int n;
            while ((n = local.Read(buffer, 0, buffer.Length)) > 0)
            {
                token.ThrowIfCancellationRequested();
                output.Write(buffer, 0, n);
                if (sinceReport.ElapsedMilliseconds >= 110)
                {
                    report(finished + local.Position, total, "正在安装" + title);
                    sinceReport.Restart();
                }
            }
        }
        if (!Matches(output, start, part)) throw new IOException("本地写入校验未通过，请检查磁盘。");
        return true;
    }

    // Each group has one short race, with a single connection for the actual file.
    // Stop at four usable results rather than contacting every public host by default.
    internal const int SampleSize = 64 * 1024;
    internal const int ProbeLimit = 4;
    internal const int ProbeTarget = 4;
    internal const int WindowMs = 6000;
    readonly Random random = new Random(Guid.NewGuid().GetHashCode());
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly Dictionary<int,long> unavailableUntil = new Dictionary<int,long>();

    long Now
    {
        get
        {
#if INSTALLER_TESTS
            if (TestClock != null) return TestClock();
#endif
            return clock.ElapsedMilliseconds;
        }
    }

    internal static int RetrySeconds(int status, string value, DateTimeOffset utc)
    {
        if (status != 429 && status != 503) return 0;
        long seconds;
        DateTimeOffset after;
        if (!long.TryParse(value, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out seconds))
            seconds = DateTimeOffset.TryParse(value, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal, out after)
                ? (long)Math.Ceiling((after - utc).TotalSeconds) : 45;
        return (int)Math.Min(86400, Math.Max(5, seconds));
    }

    void Busy(int route, HttpWebResponse response)
    {
        if (response != null)
            PauseRoute(route, RetrySeconds((int)response.StatusCode, response.Headers["Retry-After"], DateTimeOffset.UtcNow));
    }

    internal void PauseRoute(int route, int seconds)
    {
        if (seconds <= 0) return;
        lock (unavailableUntil)
        {
            long until;
            unavailableUntil.TryGetValue(route, out until);
            // A little spread prevents everyone waking up on the same millisecond.
            unavailableUntil[route] = Math.Max(until, Now + seconds * 1000L + random.Next(250, 1751));
        }
    }

    internal bool Available(int route)
    {
        lock (unavailableUntil)
        {
            long until;
            return !unavailableUntil.TryGetValue(route, out until) || until <= Now;
        }
    }

    internal static double Estimate(long length, int bytes, double elapsed, double warm)
    {
        if(bytes<1 || elapsed<0 || warm<0 || length<bytes) return double.PositiveInfinity;
        return elapsed + Math.Max(Math.Max(1, elapsed * .08),warm) * (length-bytes) / Math.Max(1,bytes-32768);
    }

    internal static int Pick(double github, double website)
    {
        return website < github ? -1 : 0;
    }

    static double Probe(string url, long length, CancellationToken cancel, Action<HttpWebResponse> busy = null)
    {
        int requested = (int)Math.Min(length, SampleSize);
        var watch = Stopwatch.StartNew();
        try
        {
            cancel.ThrowIfCancellationRequested();
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Mimi-mods-Setup/4.11.2.10";
            req.Timeout = 3950;
            req.ReadWriteTimeout = 3950;
            req.MaximumAutomaticRedirections = 6;
            req.AutomaticDecompression = DecompressionMethods.None;
            req.AddRange(0,requested-1);
            req.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.BypassCache);
            using(cancel.Register(req.Abort))
            using(var response=(HttpWebResponse)req.GetResponse())
            {
                if(response.ResponseUri.Scheme!=Uri.UriSchemeHttps ||
                   response.StatusCode!=HttpStatusCode.PartialContent ||
                   response.Headers["Content-Range"]!="bytes 0-"+(requested-1)+"/"+length ||
                   (response.ContentLength>=0 && response.ContentLength!=requested) ||
                   (!String.IsNullOrEmpty(response.ContentEncoding) &&
                    !String.Equals(response.ContentEncoding, "identity", StringComparison.OrdinalIgnoreCase)) ||
                   (response.ContentType??"").StartsWith("text/",StringComparison.OrdinalIgnoreCase))
                    return double.PositiveInfinity;
                using(var stream=response.GetResponseStream())
                {
                    byte[] chunk=new byte[32768];
                    int received=0; double first=0;
                    while(received<requested)
                    {
                        cancel.ThrowIfCancellationRequested();
                        int n=stream.Read(chunk,0,Math.Min(chunk.Length,requested-received));
                        if(n<=0)return double.PositiveInfinity;
                        received+=n;
                        if(first==0 && received>=32768)first=watch.Elapsed.TotalMilliseconds;
                    }
                    double elapsed=watch.Elapsed.TotalMilliseconds;
                    return Estimate(length,received,elapsed,elapsed-first);
                }
            }
        }
        catch(WebException ex)
        {
            using(var response = ex.Response)
                if(busy != null) busy(response as HttpWebResponse);
        }
        catch(IOException){}
        catch(OperationCanceledException){}
        catch(ObjectDisposedException){}
        catch(InvalidOperationException){}
        return double.PositiveInfinity;
    }

    internal static int Fastest(string origin, string website, long length, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using(var stop=CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            stop.CancelAfter(4200);
            var cancel=stop.Token;
            var first=Task.Run(()=>Probe(origin,length,cancel));
            var second=Task.Run(()=>Probe(website,length,cancel));
            try { Task.WaitAll(new Task[]{first,second},4300,cancel); }
            catch(OperationCanceledException) { token.ThrowIfCancellationRequested(); }
            finally { stop.Cancel(); }
            token.ThrowIfCancellationRequested();
            return Pick(first.Status==TaskStatus.RanToCompletion ? first.Result : double.PositiveInfinity,
                        second.Status==TaskStatus.RanToCompletion ? second.Result : double.PositiveInfinity);
        }
    }

    // Preserve the ordered list of responding sources if the fastest connection stalls.
    // The CDN is opt-in. With no configured source the endpoint returns 204 and is skipped.
    internal static int[] Rank(int[] candidates, double[] times)
    {
        return candidates.Select((route,index)=>new {route, elapsed=times[index]})
            .Where(x=>x.elapsed>=0 && !double.IsInfinity(x.elapsed) && !double.IsNaN(x.elapsed))
            .OrderBy(x=>x.elapsed).Select(x=>x.route).Distinct().ToArray();
    }

    // Randomize only comparable results. A clearly faster host always wins.
    internal static int[] Balance(int[] routes, double[] costs, double sample)
    {
        var order = Rank(routes, costs);
        if (order.Length < 2) return order;
        double ceiling = costs[Array.IndexOf(routes, order[0])] * 1.15;
        int count = order.TakeWhile(r => costs[Array.IndexOf(routes, r)] <= ceiling).Count();
        int at = Math.Min(count - 1, (int)(sample * count));
        if (at == 0) return order;
        int first = order[at];
        return new[]{ first }.Concat(order.Where(r => r != first)).ToArray();
    }

    internal int[] Measure(Part part, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        int[] candidates;
        double sample;
        lock (unavailableUntil)
        {
            // Keep GitHub and the website in the first wave. Rotate the mirrors
            // for every group, including the executable, to spread concurrent installs.
            var primary = part.Group == "app" ? new[]{ 0, -1, -2 } : new[]{ 0, -1 };
            candidates = primary.Concat(Enumerable.Range(1, Prefixes.Length - 1)
                .OrderBy(n => random.Next())).Where(Available).ToArray();
            sample = random.NextDouble();
        }
        var times = Enumerable.Repeat(double.PositiveInfinity, candidates.Length).ToArray();
        int next = -1, good = 0;
        var enough = new TaskCompletionSource<bool>();
        using (var stop = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            stop.CancelAfter(6000);
            var cancel = stop.Token;
            var workers = Enumerable.Range(0, Math.Min(ProbeLimit, candidates.Length)).Select(i => Task.Run(() =>
            {
                while (!cancel.IsCancellationRequested && !enough.Task.IsCompleted)
                {
                    int index = Interlocked.Increment(ref next);
                    if (index >= candidates.Length) break;
                    int route = candidates[index];
                    using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancel))
                    {
                        deadline.CancelAfter(2850);
                        double cost;
#if INSTALLER_TESTS
                        if (TestProbe != null) cost = TestProbe(route, deadline.Token);
                        else
#endif
                            cost = Probe(Source(route,part), part.Length, deadline.Token, r => Busy(route,r));
                        lock (times)
                        {
                            times[index] = cost;
                            if (cost >= 0 && !double.IsInfinity(cost) && ++good == ProbeTarget)
                                enough.TrySetResult(true);
                        }
                    }
                }
            })).ToArray();
            try { Task.WaitAny(new Task[]{ Task.WhenAll(workers), enough.Task }, 6100, cancel); }
            catch (OperationCanceledException) { token.ThrowIfCancellationRequested(); }
            finally { stop.Cancel(); }
            token.ThrowIfCancellationRequested();
            lock (times) return Balance(candidates, times, sample);
        }
    }

    string measuredGroup;
    int[] ranked = new int[0];

    internal static string Source(int route, Part part)
    {
        if(route==-2 && part.Group=="app")return SiteAlias;
        if(route==-1)return part.Group=="app" ? SiteApp : SitePack+part.Name;
        return Prefixes[route]+(part.Group=="app" ? AppRelease : Release)+part.Name;
    }

    internal static int[] RouteOrder(int preferred)
    {
        return new[]{preferred,0,-1}.Concat(Enumerable.Range(1,Prefixes.Length-1)).Distinct()
            .Concat(new[]{preferred}).ToArray();
    }

    internal static int[] Candidates(int current, int[] measuredOrder, bool application)
    {
        // 0 is GitHub, -1 is the project site and -2 is its direct Vercel alias.
        var fallback=RouteOrder(current).Where(n=>application || (n!=-2 && (n!=-1 || measuredOrder.Contains(-1))));
        if(application)fallback=fallback.Concat(new[]{-2});
        return new[]{current}.Concat(measuredOrder).Concat(fallback).Distinct().Concat(new[]{current}).ToArray();
    }

    internal static bool Slow(long bytes, long ms, long left)
    {
        // Don't abandon a connection that's only seconds away from finishing.
        return ms >= WindowMs && bytes * 1000L < ms * 128L * 1024L
            && left * ms > bytes * 8000L;
    }

    internal static string Rate(long bytes, long ms)
    {
        if (ms < 750 || bytes <= 0) return "";
        double kb = bytes * 1000.0 / ms / 1024;
        return "  ·  " + (kb >= 1024 ? (kb / 1024).ToString("0.0") + " MB/s"
            : kb.ToString(kb >= 10 ? "0" : "0.0") + " KB/s");
    }

#if INSTALLER_TESTS
    internal
#endif
    void Fetch(Part part, FileStream output, long start, long saved, string title)
    {
        Exception last = null;
        bool application=part.Group=="app";
        // A CDN may serve just Backrooms. Never carry its result into the optional pack.
        if(measuredGroup != part.Group)
        {
            report(finished+saved,total,"正在比较下载速度…");
#if INSTALLER_TESTS
            if(TestSource!=null)
                ranked=new[]{TestPreferred,0,-1}.Distinct().ToArray();
            else
#endif
                ranked=Measure(part,token);
            preferred=ranked.FirstOrDefault();
            measuredGroup=part.Group;
        }
        var routes = Candidates(preferred,ranked,application).ToList();
        bool canRetryPartial = true;
        // Each host gets at most one speed trial per volume. If every route is
        // congested, finish on the best working one instead of cycling forever.
        var slow = new Dictionary<int,double>();
        bool finalAttempt = false;
        for (int attempt = 0; attempt < routes.Count; attempt++)
        {
            token.ThrowIfCancellationRequested();
            int line = routes[attempt];
            if (attempt == routes.Count - 1)
            {
                finalAttempt = true;
                var best = slow.Where(r => Available(r.Key)).OrderByDescending(r => r.Value).ToArray();
                if (best.Length != 0) line = best[0].Key;
                else if (last != null && Available(line))
                {
                    int delay;
                    lock (unavailableUntil) delay = random.Next(350, 1101);
                    if (token.WaitHandle.WaitOne(delay)) token.ThrowIfCancellationRequested();
                }
            }
            if (!Available(line)) continue;
            long resumeOffset = saved;
            string url = Source(line,part);
            string status = line == 0 ? "GitHub · " + title
                : line < 0 ? "官网 · " + title : "备用线路 " + line + " · " + title;
            report(finished + saved, total, attempt == 0 ? status : "正在切换下载线路…");
            try
            {
                using (var remote = Open(url, part.Length, saved))
                {
                    report(finished + saved, total, status);
                    long since = Now, from = saved;
                    string rate = "";
                    output.Position = start + saved;
                    while (saved < part.Length)
                    {
                        token.ThrowIfCancellationRequested();
                        int count;
                        try
                        {
                            count = remote.Read(buffer, 0, (int)Math.Min(buffer.Length, part.Length - saved));
                        }
                        catch (IOException e)
                        {
                            throw new WebException("下载连接中断。", e);
                        }
                        if (count <= 0)
                            throw new WebException("文件下载中断。");
                        output.Write(buffer, 0, count);
                        saved += count;
                        long elapsed = Now - since;
                        if (elapsed >= WindowMs && saved < part.Length)
                        {
                            if (!finalAttempt && Slow(saved - from, elapsed, part.Length - saved))
                            {
                                slow[line] = (saved - from) * 1000.0 / elapsed;
                                bool other = routes.Skip(attempt + 1).Any(r => r != line && Available(r)
                                    && !slow.ContainsKey(r));
                                bool better = slow.Any(r => r.Key != line && Available(r.Key)
                                    && r.Value > slow[line] * 1.15);
                                if (other || better) throw new WebException("当前线路过慢。");
                            }
                            rate = Rate(saved - from, elapsed);
                            from = saved;
                            since = Now;
                        }
                        if (sinceReport.ElapsedMilliseconds >= 110)
                        {
                            if (Now - since >= 750) rate = Rate(saved - from, Now - since);
                            report(finished + saved, total, status + rate);
                            sinceReport.Restart();
                        }
                    }
                }
                report(finished + saved, total, "正在检查" + title);
                if (Matches(output, start, part))
                {
                    preferred = line;
                    return;
                }
                slow.Remove(line);
                saved = 0;
                // A corrupted partial prefix may have preceded a correct response. Recheck
                // once from zero on this same route before abandoning an otherwise good source.
                if (resumeOffset > 0 && canRetryPartial)
                {
                    canRetryPartial = false;
                    routes.Insert(attempt + 1, line);
                }
                last = new InvalidDataException("下载文件校验不一致。");
            }
            catch (WebException e)
            {
                using (var response = e.Response)
                    Busy(line, response as HttpWebResponse);
                last = e;
            }
            token.ThrowIfCancellationRequested();
        }
        throw new IOException("所有线路暂时不可用，或文件校验未通过。进度已保留，可重试或使用离线文件。", last);
    }

#if INSTALLER_TESTS
    // Simulate failed connections and damaged files without contacting live mirrors.
    internal Func<string, long, Stream> TestSource;
    internal int TestPreferred;
    internal Func<long> TestClock;
    internal Func<int, CancellationToken, double> TestProbe;
#endif

    internal static bool ValidRange(HttpStatusCode code, string contentRange, long size, long saved)
    {
        if (saved < 0 || saved >= size) return false;
        if (code == HttpStatusCode.OK) return saved == 0;
        return code == HttpStatusCode.PartialContent
            && contentRange == "bytes " + saved + "-" + (size - 1) + "/" + size;
    }

    Stream Open(string url, long size, long saved)
    {
#if INSTALLER_TESTS
        if (TestSource != null)
            return TestSource(url, saved);
#endif
        var req = (HttpWebRequest)WebRequest.Create(url);
        req.Method = "GET";
        req.UserAgent = "Mimi-mods-Setup/4.11.2.10";
        req.Timeout = 6000;
        req.ReadWriteTimeout = 7500;
        req.MaximumAutomaticRedirections = 6;
        req.AutomaticDecompression = DecompressionMethods.None;
        if (saved != 0)
            req.AddRange(saved);
        var cancel = token.Register(req.Abort);
        HttpWebResponse response = null;
        try
        {
            response = (HttpWebResponse)req.GetResponse();
            // A server ignoring Range must not destroy an already downloaded prefix.
            if (!ValidRange(response.StatusCode, response.Headers["Content-Range"], size, saved))
                throw new WebException("不支持此下载范围。");
            if (
                response.ResponseUri.Scheme != Uri.UriSchemeHttps
                || (!String.IsNullOrEmpty(response.ContentEncoding) && !String.Equals(response.ContentEncoding, "identity", StringComparison.OrdinalIgnoreCase))
                || (response.ContentLength >= 0 && response.ContentLength != size - saved)
                || (response.ContentType ?? "").StartsWith("text/", StringComparison.OrdinalIgnoreCase)
            )
                throw new WebException("服务器没有返回所需文件。");
            return new ResponseStream(response, cancel);
        }
        catch (IOException e)
        {
            cancel.Dispose();
            if (response != null)
                response.Dispose();
            throw new WebException("连接下载服务失败。", e);
        }
        catch
        {
            cancel.Dispose();
            if (response != null)
                response.Dispose();
            throw;
        }
    }

    sealed class ResponseStream : Stream
    {
        readonly HttpWebResponse response;
        readonly Stream stream;
        readonly CancellationTokenRegistration cancel;

        internal ResponseStream(HttpWebResponse response, CancellationTokenRegistration cancel)
        {
            this.response = response;
            this.cancel = cancel;
            stream = response.GetResponseStream();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                cancel.Dispose();
                response.Dispose();
            }
            base.Dispose(disposing);
        }

        public override bool CanRead
        {
            get { return true; }
        }
        public override bool CanSeek
        {
            get { return false; }
        }
        public override bool CanWrite
        {
            get { return false; }
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            return stream.Read(buffer, offset, count);
        }

        public override long Length
        {
            get { return response.ContentLength; }
        }
        public override long Position
        {
            get { throw new NotSupportedException(); }
            set { throw new NotSupportedException(); }
        }

        public override long Seek(long a, SeekOrigin b)
        {
            throw new NotSupportedException();
        }

        public override void Flush() { }

        public override void SetLength(long a)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] a, int b, int c)
        {
            throw new NotSupportedException();
        }
    }
}

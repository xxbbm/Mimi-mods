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

    static void Manifest()
    {
        Assert(Downloader.All.Length == 33, "unexpected files");
        Assert(Downloader.Total(true) - Downloader.Total(false) == 2769116270L, "optional download length");
        Assert(Downloader.All.Select(p => p.Name).Distinct().Count() == Downloader.All.Length, "duplicate name");
        Assert(Downloader.All.Last().Name == "Mimi-mods.exe", "application name");
        Console.WriteLine("Manifest and component sizes verified.");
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
    }

    public static int Main(string[] args)
    {
        try
        {
            Manifest();
            if (args.Length >= 2 && args[0].Length > 0 && args[1].Length > 0)
                Volumes(args[0], args[1]);
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 1;
        }
    }
}

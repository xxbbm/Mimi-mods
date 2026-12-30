using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

internal static class UpdateTests
{
    static void Require(bool expected,string name)
    {
        if(!expected) throw new Exception("Update test failed: "+name);
    }

    static string Digest(byte[] bytes)
    {
        using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
    }

    static byte[] Metadata(string tag,string hash,int size,bool beta=false,bool draft=false)
    {
        return Encoding.UTF8.GetBytes("{\"tag_name\":\""+tag+"\",\"draft\":"+(draft?"true":"false")+
            ",\"prerelease\":"+(beta?"true":"false")+",\"assets\":[{\"name\":\"Mimi-mods-Setup.exe\","+
            "\"browser_download_url\":\"https://example.org/wrong-file.exe\",\"state\":\"uploaded\","+
            "\"digest\":\"sha256:"+hash+"\",\"size\":"+size+"}]}");
    }

    [STAThread]
    internal static int Main(string[] args)
    {
        try
        {
            if(args.Length>0 && args[0]=="--live")
            {
                var live=ReleaseUpdate.Check();
                if(live==null){Console.WriteLine("Live version unavailable.");return 2;}
                Console.WriteLine("Stable "+live.Display+" ready="+live.Ready+" newer="+live.Newer);
                return 0;
            }
            var setup=File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,ReleaseUpdate.Installer));
            string digest=Digest(setup),version=ReleaseUpdate.Current.ToString();
            byte[] payload=Metadata("v"+version,digest,setup.Length);
            var latest=ReleaseUpdate.Parse(payload);
            Require(latest.Ready&&!latest.Newer && latest.Number==ReleaseUpdate.Current,"same version");
            var nextRevision=ReleaseUpdate.Current.ToString(3)+"."+(ReleaseUpdate.Current.Revision+1);
            Require(ReleaseUpdate.Parse(Metadata("v"+nextRevision,digest,1)).Newer,"four part revision");
            var old=new Version(4,11,2,7);
            var offer=ReleaseUpdate.Check(u=>payload,old);
            Require(offer!=null && offer.Ready && offer.Number>old && offer.Number==ReleaseUpdate.Current,
                "previous public installation receives a valid update");
            Require(!ReleaseUpdate.Parse(Metadata("v4.11.2",digest,1)).Newer,"old three part tag");
            Require(ReleaseUpdate.Check(u=>u==ReleaseUpdate.Alias+"api/latest"?payload:new byte[0],new Version(4,11,1,0)).Number==latest.Number,"Vercel alias check");
            Require(latest.Routes().Contains(ReleaseUpdate.Alias+ReleaseUpdate.Installer),"Vercel alias installer");
            Require(!ReleaseUpdate.Parse(Metadata("v4.11",digest,1)).Newer,"old tag");
            Require(ReleaseUpdate.Parse(Metadata("v4.11.10",digest,1)).Newer,"numeric patch");
            Require(ReleaseUpdate.Parse(Metadata("4.12",digest,1)).Newer,"minor upgrade");
            Require(new[]{"v4.12-rc.1","v4.13/next","../4.12","v4.12 ","v4.12?x=1","v4.12\n"}.All(tag=>
                ReleaseUpdate.Check(u=>Metadata(tag,digest,1),ReleaseUpdate.Current)==null),"unsupported tags");
            Require(ReleaseUpdate.Check(u=>Metadata("v4.12",digest,1,true),ReleaseUpdate.Current)==null,"pre-release");
            Require(ReleaseUpdate.Check(u=>Metadata("v4.12",digest,1,false,true),ReleaseUpdate.Current)==null,"draft");
            Require(ReleaseUpdate.Check(u=>Metadata("v4.12","short",1),ReleaseUpdate.Current)==null,"bad digest");
            Require(ReleaseUpdate.Check(u=>Metadata("v4.12",digest,33554433),ReleaseUpdate.Current)==null,"oversize");
            Require(ReleaseUpdate.Check(u=>{throw new WebException();},ReleaseUpdate.Current)==null,"offline");
            int checks=0;
            var found=ReleaseUpdate.Check(u=>{
                checks++;
                Require(!u.EndsWith(".exe"),"metadata only");
                if(u==ReleaseUpdate.Api)throw new WebException("rate limited");
                Require(u==ReleaseUpdate.Site+"api/latest","official fallback");
                return payload;
            },ReleaseUpdate.Current);
            Require(checks==2 && found!=null && found.Number==latest.Number,"fallback responds");
            Func<string,byte[]> snapshot=u=>u.EndsWith("update.json")?payload:Encoding.UTF8.GetBytes("<html>offline</html>");
            Require(ReleaseUpdate.Check(snapshot,ReleaseUpdate.Current)==null,"offline snapshot not proof of freshness");
            Require(ReleaseUpdate.Check(snapshot,new Version(4,10))!=null,"snapshot offers upgrade");
            Require(latest.Routes().All(s=>s.StartsWith("https://")&&!s.Contains("example.org")),"no external release links");
            string folder=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"Mimi-Update-"+Guid.NewGuid().ToString("N"))).FullName;
            var token=CancellationToken.None;
            int attempts=0;
            var wrong=(byte[])setup.Clone();wrong[wrong.Length-1]^=1;
            string path=latest.Save(folder,url=>{
                if(++attempts==1)throw new WebException("unreachable");
                if(attempts==2)return wrong;
                return setup;
            },token);
            Require(attempts==3 && latest.Matches(path),"alternate route and verified content");
            Require(latest.Save(folder,u=>{throw new Exception("unexpected second download");},token)==path,"reuse");
            File.WriteAllText(path,"local test file");
            try{latest.Save(folder,u=>setup,token);throw new Exception("overwrote user file");}
            catch(IOException){}
            Require(File.ReadAllText(path)=="local test file","preserve local file");
            File.Delete(path);
            var mirrors=Downloader.Prefixes.Skip(1).Select(p=>p+latest.Origin).ToArray();
            Require(latest.Routes().Skip(3).SequenceEqual(mirrors),"installer mirrors match the launcher");
            attempts=0;
            path=latest.Save(folder,url=>{
                attempts++;
                if(url!=mirrors.Last())throw new WebException("offline");
                return setup;
            },token);
            Require(attempts==3+mirrors.Length && latest.Matches(path),"update via last available mirror");
            File.Delete(path);
            try{latest.Save(folder,u=>wrong,token);throw new Exception("accepted damaged file");}
            catch(IOException){}
            try{ReleaseUpdate.Parse(Metadata("v4.12",digest,setup.Length)).Save(folder,u=>setup,token);throw new Exception("wrong file version");}
            catch(InvalidDataException){}
            using(var c=new CancellationTokenSource())
            {
                try{latest.Save(folder,u=>{c.Cancel();return setup;},c.Token);throw new Exception("ignored cancel");}
                catch(OperationCanceledException){}
            }
            Require(!Directory.EnumerateFileSystemEntries(folder).Any(),"no partial installers");
            Directory.Delete(folder);
            Console.WriteLine("PASS release metadata, versions, offline behavior, installer validation, cancellation and file protection.");
            return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}

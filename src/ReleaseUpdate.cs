using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;

// Only metadata is fetched on startup. The UI receives a version, never an
// externally supplied path, command, URL, release body or installer argument.
internal sealed class ReleaseUpdate
{
    internal const string Api = "https://api.github.com/repos/xxbbm/Mimi-mods/releases/latest";
    internal const string Site = "https://mimi.pwpxx.top/";
    internal const string Alias = "https://mimi-mods.vercel.app/";
    internal const string Installer = "Mimi-mods-Setup.exe";
    const int MaxBytes = 32 * 1024 * 1024;
    const int MetaBytes = 1024 * 1024;
    internal static readonly Version Current = typeof(ReleaseUpdate).Assembly.GetName().Version;

    [DataContract] sealed class Asset
    {
        [DataMember] public string name { get; set; }
        [DataMember] public string state { get; set; }
        [DataMember] public long size { get; set; }
        [DataMember] public string digest { get; set; }
    }
    [DataContract] sealed class Release
    {
        [DataMember(IsRequired=true)] public bool draft { get; set; }
        [DataMember(IsRequired=true)] public bool prerelease { get; set; }
        [DataMember(IsRequired=true)] public string tag_name { get; set; }
        [DataMember(IsRequired=true)] public Asset[] assets { get; set; }
    }

    readonly string tag, hash;
    readonly int size;
    internal readonly Version Number;

    internal string Display { get { return tag.TrimStart('v'); } }
    internal bool Ready { get { return hash != null; } }
    internal bool Newer { get { return Number > Current; } }
    internal string FileName { get { return "Mimi-mods-Setup-" + Display + ".exe"; } }
    internal string Origin { get { return "https://github.com/xxbbm/Mimi-mods/releases/download/" + tag + "/" + Installer; } }

    ReleaseUpdate(string name, Version number, string digest, int length)
    {
        tag=name; Number=number; hash=digest; size=length;
    }

    internal static ReleaseUpdate Parse(byte[] data)
    {
        if(data==null || data.Length==0 || data.Length>MetaBytes) throw new InvalidDataException();
        Release r;
        using(var input=new MemoryStream(data,false))
            r=(Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(input);
        if(r==null || r.draft || r.prerelease || r.assets==null || String.IsNullOrEmpty(r.tag_name)
            || !Regex.IsMatch(r.tag_name,@"\Av?[0-9]{1,5}(?:\.[0-9]{1,5}){1,3}\z"))
            throw new InvalidDataException();
        // GitHub tags may omit trailing zeroes. Never use string order for versions.
        Version version=new Version(r.tag_name.TrimStart('v'));
        version=new Version(version.Major,version.Minor,Math.Max(0,version.Build),Math.Max(0,version.Revision));
        var installer=r.assets.SingleOrDefault(a=>a!=null && a.name==Installer && a.state=="uploaded");
        if(installer==null) return new ReleaseUpdate(r.tag_name,version,null,0);
        if(installer.size<0 || installer.size>MaxBytes || installer.digest==null ||
           !Regex.IsMatch(installer.digest,@"\Asha256:[a-fA-F0-9]{64}\z")) throw new InvalidDataException();
        return new ReleaseUpdate(r.tag_name,version,installer.digest.Substring(7).ToUpperInvariant(),(int)installer.size);
    }

    // Startup and manual checks share this read-only, fixed set of endpoints.
    internal static ReleaseUpdate Check()
    {
        // Older Framework hosts can default to TLS 1.0. Leave OS defaults intact.
        if((int)ServicePointManager.SecurityProtocol!=0 &&
           (ServicePointManager.SecurityProtocol & SecurityProtocolType.Tls12)==0)
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        return Check(url=>Read(url,MetaBytes,null,CancellationToken.None),Current);
    }

    internal static ReleaseUpdate Check(Func<string,byte[]> read,Version current)
    {
        foreach(string url in new[]{Api,Site+"api/latest",Alias+"api/latest",Site+"update.json",Alias+"update.json"})
        {
            try
            {
                var candidate=Parse(read(url));
                // A static snapshot can offer a verified upgrade, never prove freshness.
                if(!url.EndsWith("/update.json",StringComparison.Ordinal) || candidate.Number>current)
                    return candidate;
            }
            catch(Exception ex)
            {
                if(!(ex is WebException || ex is IOException || ex is InvalidDataException ||
                    ex is SerializationException || ex is ArgumentException || ex is InvalidOperationException ||
                    ex is System.Xml.XmlException || ex is FormatException || ex is OverflowException ||
                    ex is TimeoutException || ex is OperationCanceledException)) throw;
            }
        }
        return null;
    }

    static bool CanRedirect(Uri target)
    {
        if(!target.IsAbsoluteUri || target.Scheme!=Uri.UriSchemeHttps || !target.IsDefaultPort ||
            !String.IsNullOrEmpty(target.UserInfo)) return false;
        string host=target.DnsSafeHost.ToLowerInvariant();
        return host=="github.com" || host=="release-assets.githubusercontent.com" ||
            host=="objects.githubusercontent.com" || host=="github-releases.githubusercontent.com" ||
            host=="mimi.pwpxx.top" || host=="mimi-mods.vercel.app" ||
            Downloader.Prefixes.Skip(1).Any(x=>new Uri(x).DnsSafeHost==host);
    }

    static byte[] Read(string url,int limit,Action<int> progress,CancellationToken token)
    {
        bool metadata=progress==null;
        var uri=new Uri(url);
        using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            deadline.CancelAfter(metadata ? (url==Api?4600:8500) : 25000);
            for(int hop=0;hop<5;hop++)
            {
                deadline.Token.ThrowIfCancellationRequested();
                var request=(HttpWebRequest)WebRequest.Create(uri);
                request.AllowAutoRedirect=false;
                request.UserAgent="Mimi-mods/"+Current.ToString();
                request.Accept=metadata?"application/json":"application/octet-stream";
                request.Timeout=metadata ? 7800:10500;
                request.ReadWriteTimeout=request.Timeout;
                request.AutomaticDecompression=metadata?DecompressionMethods.GZip|DecompressionMethods.Deflate:DecompressionMethods.None;
                request.UseDefaultCredentials=false;
                request.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.BypassCache);
                using(deadline.Token.Register(request.Abort))
                {
                    HttpWebResponse response;
                    try { response=(HttpWebResponse)request.GetResponse(); }
                    catch(WebException e) { if(e.Response!=null)e.Response.Dispose(); throw; }
                    using(response)
                    {
                        if(!metadata && (int)response.StatusCode>=300 && (int)response.StatusCode<400)
                        {
                            Uri next;
                            if(!Uri.TryCreate(uri,response.Headers["Location"],out next) || !CanRedirect(next))
                                throw new InvalidDataException();
                            uri=next;
                            continue;
                        }
                        if(response.StatusCode!=HttpStatusCode.OK || response.ContentLength>limit)
                            throw new InvalidDataException();
                        using(var source=response.GetResponseStream())
                        using(var output=new MemoryStream())
                        {
                            var buffer=new byte[32768];
                            int n,prior=-1;
                            while((n=source.Read(buffer,0,buffer.Length))>0)
                            {
                                deadline.Token.ThrowIfCancellationRequested();
                                if(output.Length+n>limit)throw new InvalidDataException();
                                output.Write(buffer,0,n);
                                if(!metadata && response.ContentLength>0)
                                {
                                    int pct=(int)(98*output.Length/response.ContentLength);
                                    if(pct>prior){progress(pct);prior=pct;}
                                }
                            }
                            return output.ToArray();
                        }
                    }
                }
            }
        }
        throw new InvalidDataException();
    }

    internal bool Matches(string path)
    {
        var file=new FileInfo(path);
        if(!Ready || !file.Exists || file.Length==0 || file.Length>MaxBytes ||
            (size>0 && file.Length!=size) || (file.Attributes&FileAttributes.ReparsePoint)!=0)return false;
        using(var input=File.OpenRead(path))
        using(var sha=SHA256.Create())
            if(BitConverter.ToString(sha.ComputeHash(input)).Replace("-","")!=hash)return false;
        var info=FileVersionInfo.GetVersionInfo(path);
        return info.ProductName=="Mimi-mods" && info.FileDescription=="Mimi-mods 在线安装器" &&
            new Version(info.FileMajorPart,info.FileMinorPart,info.FileBuildPart,info.FilePrivatePart)==Number;
    }

    internal IEnumerable<string> Routes()
    {
        yield return Origin;
        yield return Site+Installer;
        yield return Alias+Installer;
        foreach(var prefix in Downloader.Prefixes.Skip(1))yield return prefix+Origin;
    }

    // Called only from the user-confirmed download command, outside the UI thread.
    internal string Download(string folder,Action<int> progress,CancellationToken token)
    {
        if(!Newer)throw new InvalidOperationException();
        bool siteFirst=size>0 && !File.Exists(Path.Combine(folder,FileName)) &&
            Downloader.Fastest(Origin,Site+Installer,size,token)==-1;
        return Save(folder,url=>Read(url,size>0?size:MaxBytes,progress,token),token,siteFirst);
    }

    internal string Save(string folder,Func<string,byte[]> read,CancellationToken token,bool siteFirst=false)
    {
        if(!Ready)throw new InvalidOperationException();
        token.ThrowIfCancellationRequested();
        string final=Path.Combine(folder,FileName);
        if(File.Exists(final))
        {
            if(Matches(final))return final;
            throw new IOException("同名安装器已存在，且校验不一致。请先将它移到其他位置。");
        }
        var routes=Routes().ToArray();
        if(siteFirst){routes[0]=Site+Installer;routes[1]=Origin;}
        foreach(string url in routes)
        {
            token.ThrowIfCancellationRequested();
            byte[] bytes;
            try { bytes=read(url); }
            catch(Exception e)
            {
                token.ThrowIfCancellationRequested();
                if(e is InvalidDataException || e is IOException || e is WebException || e is OperationCanceledException ||
                   e is TimeoutException)continue;
                throw;
            }
            token.ThrowIfCancellationRequested();
            if(bytes==null || bytes.Length==0 || bytes.Length>MaxBytes || (size>0 && size!=bytes.Length))continue;
            using(var sha=SHA256.Create())
                if(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","")!=hash) continue;
            string tmp=Path.Combine(folder,"Mimi-Setup-"+Guid.NewGuid().ToString("N")+".exe");
            bool written=false;
            try
            {
                using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                {
                    written=true;
                    stream.Write(bytes,0,bytes.Length);
                }
                token.ThrowIfCancellationRequested();
                if(!Matches(tmp))throw new InvalidDataException("安装器版本校验失败。请稍后再试。");
                token.ThrowIfCancellationRequested();
                File.Move(tmp,final);
                written=false;
                return final;
            }
            finally { if(written)File.Delete(tmp); }
        }
        throw new IOException("暂时无法下载通过校验的安装器。请稍后重试，现有版本可以继续使用。");
    }
}

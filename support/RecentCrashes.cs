// Manual, read-only scan. A report is assembled entirely from fixed labels,
// bounded numbers and known game/module names. Do not copy arbitrary log lines.
using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

internal sealed class RecentCrashes
{
    const int PerGame=5;
    internal const int Days=30;
    static readonly string[] BackNames={"Backrooms-Win64-Shipping.exe","Backrooms.exe","EscapeTheBackrooms.exe"};
    static readonly string[] LeftNames={"left4dead2.exe"};
    static readonly string[] Modules={
        "engine.dll","client.dll","server.dll","tier0.dll","steamclient.dll","steam_api.dll","steam_api64.dll",
        "filesystem_stdio.dll","shaderapidx9.dll","materialsystem.dll","left4neko.dll","vstdlib.dll","gameui.dll",
        "UE4SS.dll","dwmapi.dll","RifleAudio.dll","ETBLastAudio.dll","GaiaPeer.dll","GaiaInput.dll","RosterUI.dll",
        "ntdll.dll","KERNELBASE.dll","KERNEL32.dll","VCRUNTIME140.dll","VCRUNTIME140_1.dll","ucrtbase.dll",
        "d3d9.dll","D3D12Core.dll","d3d12.dll","d3d11.dll","dxgi.dll","nvwgf2umx.dll","nvwgf2um.dll",
        "amdxx64.dll","atidxx64.dll","igd12umd64.dll","EOSSDK-Win64-Shipping.dll"
    };
    sealed class Row
    {
        internal DateTime When;
        internal bool Left;
        internal int Rank;
        internal string Description;
    }
    internal readonly DateTime Now;
    readonly List<Row> rows=new List<Row>();
    internal bool WindowsUnavailable;
    internal int Skipped;
    internal int BackCount,LeftCount;
    internal string Text;
    internal RecentCrashes(DateTime now){Now=now.ToUniversalTime();}

    bool Recent(DateTime utc){return utc>=Now.AddDays(-Days) && utc<=Now.AddMinutes(5);}
    static string Known(string[] table,string name)
    {
        return table.FirstOrDefault(v=>String.Equals(v,name,StringComparison.OrdinalIgnoreCase));
    }
    static bool Plain(string dir)
    {
        for(var d=new DirectoryInfo(dir);d!=null;d=d.Parent)
            if(!d.Exists || (d.Attributes&FileAttributes.ReparsePoint)!=0)return false;
        return true;
    }
    internal void ReadUE(string dir)
    {
        if(String.IsNullOrEmpty(dir) || !Directory.Exists(dir))return;
        try
        {
            if(!Plain(dir)){Skipped++;return;}
            var found=new List<FileInfo>();
            foreach(var d in new DirectoryInfo(dir).EnumerateDirectories().Take(2048))
            {
                try
                {
                    if((d.Attributes&FileAttributes.ReparsePoint)!=0)continue;
                    var f=new FileInfo(Path.Combine(d.FullName,"CrashContext.runtime-xml"));
                    if(f.Exists && (f.Attributes&FileAttributes.ReparsePoint)==0 && Recent(f.LastWriteTimeUtc))found.Add(f);
                }
                catch{Skipped++;}
            }
            int used=0;
            foreach(var file in found.OrderByDescending(f=>f.LastWriteTimeUtc).Take(32))
            {
                try
                {
                    if(file.Length>4194304 || file.Length==0){Skipped++;continue;}
                    string summary;
                    using(var f=new FileStream(file.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                        summary=MultiplayerReport.ReadCrash(f);
                    if(String.IsNullOrEmpty(summary))continue;
                    rows.Add(new Row{When=file.LastWriteTimeUtc,Rank=3,Description=summary.TrimEnd()});
                    if(++used==PerGame)break;
                }
                catch{Skipped++;}
            }
        }
        catch{Skipped++;}
    }

    static string Field(XmlNode data,string name)
    {
        var child=data.SelectSingleNode("*[local-name()='Data' and @Name='"+name+"']");
        return child==null?"":child.InnerText;
    }
    static string Hex(string value,bool pad)
    {
        if(!Regex.IsMatch(value,@"\A(?:0[xX])?[a-fA-F0-9]{1,16}\z"))return null;
        uint n;
        if(!UInt32.TryParse(Regex.Replace(value,"^0[xX]",""),NumberStyles.HexNumber,CultureInfo.InvariantCulture,out n))return null;
        return n.ToString(pad?"X8":"X",CultureInfo.InvariantCulture);
    }

    // The event filter is also enforced here. Never format the localized event
    // message: that would expose paths, command lines, SIDs and device names.
    internal void ReadEvent(string xml,int id,DateTime when)
    {
        if((id!=1000 && id!=1002) || !Recent(when) || String.IsNullOrEmpty(xml) || xml.Length>131072)return;
        var doc=new XmlDocument { XmlResolver=null };
        var options=new XmlReaderSettings{XmlResolver=null,DtdProcessing=DtdProcessing.Prohibit,MaxCharactersInDocument=131072};
        using(var reader=XmlReader.Create(new StringReader(xml),options))doc.Load(reader);
        var data=doc.SelectSingleNode("/*[local-name()='Event']/*[local-name()='EventData']");
        if(data==null)return;
        string app=Field(data,"AppName");
        bool left=Known(LeftNames,app)!=null;
        if(!left && Known(BackNames,app)==null)return;
        var details=new StringBuilder();
        if(id==1002)details.Append("报错类型　无响应（Windows 1002）");
        else
        {
            string code=Hex(Field(data,"ExceptionCode"),true);
            string type=code=="C0000005"?"访问冲突":code=="C00000FD"?"栈溢出":code=="C000001D"?"非法指令":
                code=="C0000374"?"堆损坏":code=="80000003"?"断点异常":code=="E06D7363"?"C++ 异常":"应用程序错误";
            details.Append("报错类型　"+type+"（Windows 1000）");
            if(code!=null)details.Append("　0x"+code);
            string name=Field(data,"ModuleName");
            string module=Known(Modules,name) ?? Known(BackNames,name) ?? Known(LeftNames,name);
            string offset=Hex(Field(data,"FaultingOffset"),false);
            if(module!=null)details.AppendLine().Append("故障模块　"+module+(offset!=null?"+"+offset:""));
        }
        string ver=Field(data,"AppVersion");
        if(Regex.IsMatch(ver,@"\A[0-9]{1,5}(?:\.[0-9]{1,5}){2,3}\z"))
            details.AppendLine().Append("游戏版本　"+ver);
        rows.Add(new Row{Left=left,When=when,Rank=2,Description=details.ToString()});
    }

    internal void ReadWindows()
    {
        try
        {
            var names=BackNames.Concat(LeftNames).SelectMany(x=>new[]{x,x.ToLowerInvariant(),x.ToUpperInvariant()})
                .Concat(new[]{"Left4Dead2.exe"}).Distinct();
            string filter="*[System[(EventID=1000 or EventID=1002) and TimeCreated[timediff(@SystemTime) <= "+
                (Days*86400000L).ToString(CultureInfo.InvariantCulture)+"]] and EventData["+
                String.Join(" or ",names.Select(n=>"Data='"+n+"'"))+"]]";
            var query=new EventLogQuery("Application",PathType.LogName,filter){ReverseDirection=true};
            using(var reader=new EventLogReader(query))
            {
                for(int i=0;i<80;i++)
                using(var row=reader.ReadEvent(TimeSpan.FromSeconds(2)))
                {
                    if(row==null)break;
                    try
                    {
                        if(!row.TimeCreated.HasValue || (row.ProviderName!="Application Error" &&
                            row.ProviderName!="Application Hang"))continue;
                        ReadEvent(row.ToXml(),row.Id,row.TimeCreated.Value.ToUniversalTime());
                    }
                    catch{Skipped++;}
                }
            }
        }
        catch{WindowsUnavailable=true;}
    }

    // Some Steam crashes only leave a minidump. Its name and contents can be
    // sensitive. Use only its timestamp and the matched title, never open it.
    internal void ReadDumps(string dir)
    {
        if(String.IsNullOrEmpty(dir)||!Directory.Exists(dir))return;
        try
        {
            if(!Plain(dir))return;
            foreach(var info in new DirectoryInfo(dir).EnumerateFiles("*.mdmp").Concat(
                new DirectoryInfo(dir).EnumerateFiles("*.dmp")).Take(2048))
            {
                try
                {
                    if((info.Attributes&FileAttributes.ReparsePoint)!=0 || !Recent(info.LastWriteTimeUtc))continue;
                    var hit=Regex.Match(info.Name,@"\A(?:crash_)?(left4dead2|backrooms-win64-shipping|backrooms|escapethebackrooms)(?:\.exe)?(?:[._-][0-9a-z_-]{1,90})?\.(?:mdmp|dmp)\z",
                        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
                    if(!hit.Success)continue;
                    rows.Add(new Row{Left=String.Equals(hit.Groups[1].Value,"left4dead2",StringComparison.OrdinalIgnoreCase),
                        When=info.LastWriteTimeUtc,Rank=1,Description="仅发现转储文件，未读取转储内容，无法确定原因。"});
                }
                catch{Skipped++;}
            }
        }
        catch{Skipped++;}
    }

    internal void Finish(string backInfo,DateTime lastWrite,string leftInfo)
    {
        var output=new StringBuilder();
        output.AppendLine("Mimi-mods "+Assembly.GetExecutingAssembly().GetName().Version+"  |  游戏崩溃记录");
        output.AppendLine("最近 30 天，每款游戏最多 5 条。时间按玩家电脑本地时间显示。");
        output.AppendLine("仅含筛选后的诊断信息，不含账号、完整路径、原始日志或转储文件。");
        foreach(bool left in new[]{false,true})
        {
            var selected=new List<Row>();
            foreach(var row in rows.Where(r=>r.Left==left).OrderByDescending(r=>r.Rank).ThenByDescending(r=>r.When))
            {
                // Do not merge two separate UE4 crashes just because they were close.
                var same=selected.Where(r=>r.Rank!=row.Rank && Math.Abs((r.When-row.When).TotalSeconds)<=75)
                    .OrderBy(r=>Math.Abs((r.When-row.When).TotalSeconds)).FirstOrDefault();
                if(same!=null)
                {
                    if(row.Rank==2 && same.Rank==3 && !same.Description.Contains("（Windows "))
                        same.Description+=Environment.NewLine+row.Description;
                    continue;
                }
                if(selected.Any(r=>r.When==row.When && r.Description==row.Description))continue;
                selected.Add(row);
            }
            var recent=selected.OrderByDescending(r=>r.When).Take(PerGame).ToArray();
            if(left)LeftCount=recent.Length;else BackCount=recent.Length;
            output.AppendLine().AppendLine((left?"求生之路 2":"逃离后室")+"　"+recent.Length+" 条");
            if(recent.Length==0)output.AppendLine("没找到可用的近期记录。");
            foreach(var row in recent)
            {
                string source=row.Rank==3?"UE4":row.Rank==2?"Windows":"转储时间";
                output.AppendLine().AppendLine(row.When.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture)+"　"+source);
                if(!left && lastWrite>row.When.AddMinutes(1))output.AppendLine("这次报错早于当前的模组文件。");
                output.AppendLine(row.Description);
            }
        }
        if(WindowsUnavailable)output.AppendLine().AppendLine("未能读取 Windows 应用程序事件，已检查可用的本地游戏记录。");
        if(Skipped>0)output.AppendLine("部分文件不可读、过大或格式异常，已跳过。");
        output.AppendLine().AppendLine("当前模组状态（不代表崩溃时的配置）");
        output.AppendLine("逃离后室").AppendLine(backInfo.TrimEnd());
        output.AppendLine("求生之路 2").AppendLine(leftInfo.TrimEnd());
        output.AppendLine().AppendLine("反馈时请说明最后一步操作、所在地图、房主或加入者，以及能否重复触发。");
        Text=output.ToString();
    }

    internal string Save(string folder)
    {
        if(String.IsNullOrWhiteSpace(Text) || String.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            throw new IOException("没有可用的保存位置。");
        string stem="Mimi-mods-崩溃记录-"+Now.ToLocalTime().ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture);
        for(int i=0;i<100;i++)
        {
            string path=Path.Combine(folder,stem+(i==0?"":"-"+i)+".txt");
            if(File.Exists(path)||Directory.Exists(path))continue;
            using(var file=File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var writer=new StreamWriter(file,new UTF8Encoding(true)))writer.Write(Text);
            return path;
        }
        throw new IOException("同名记录过多，请稍后重试。");
    }
}

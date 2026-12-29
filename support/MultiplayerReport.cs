// Read-only, manual, offline support tool. The only write is a new text file.
// Never print arbitrary XML values, exception text, usernames, paths or absolute addresses.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Windows.Forms;
using System.Globalization;
using System.Reflection;

internal static class MultiplayerReport
{
    private static readonly string[] Allowed = {
        "Backrooms-Win64-Shipping", "UE4SS", "dwmapi", "VCRUNTIME140", "VCRUNTIME140_1",
        "ucrtbase", "KERNELBASE", "KERNEL32", "ntdll", "D3D12Core", "d3d12", "d3d11", "dxgi",
        "nvwgf2umx", "amdxx64", "atidxx64", "igd12umd64", "steam_api64", "EOSSDK-Win64-Shipping",
        "RifleAudio", "ETBLastAudio", "GaiaPeer", "GaiaInput", "RosterUI"
    };
    private const string Caption="Mimi-mods · 联机排查";
    private static string Tag(string message,string kind)
    {
        var m=message.ToUpperInvariant();
        if (kind=="GPUCrash" || m.Contains("DXGI_ERROR") || m.Contains("D3D12") || m.Contains("D3D11"))
            return "图形接口或显卡";
        if (m.Contains("OUT OF MEMORY") || m.Contains("RAN OUT OF MEMORY")) return "内存分配失败";
        if (m.Contains("EXCEPTION_ACCESS_VIOLATION"))
        {
            var hit=Regex.Match(m,@"(READING|WRITING) ADDRESS 0X0{4,}([0-9A-F]{1,3})\b");
            string direction=m.Contains("READING ADDRESS")?"读取":m.Contains("WRITING ADDRESS")?"写入":"";
            return direction+"访问冲突"+(hit.Success?"，低地址 0x"+Convert.ToUInt32(hit.Groups[2].Value,16).ToString("X"):"");
        }
        if (m.Contains("ASSERTION FAILED")) return "引擎断言";
        if (m.Contains("LOWLEVELFATALERROR")) return "引擎致命错误";
        if (kind=="Hang") return "无响应";
        return "其他";
    }
    private static string Frames(string data)
    {
        var frames=new List<string>();
        foreach (Match hit in Regex.Matches(data,@"(?im)^[ \t]*([a-z0-9_.-]{1,48})[ \t]+0x[a-f0-9]{1,16}[ \t]+\+[ \t]+(?:0x)?([a-f0-9]{1,8})[ \t]*\r?$"))
        {
            string key=Regex.Replace(hit.Groups[1].Value,@"(?i)\.(dll|exe)$","");
            string module=Allowed.FirstOrDefault(x=>String.Equals(x,key,StringComparison.OrdinalIgnoreCase));
            if (module==null) continue;
            frames.Add((module==Allowed[0]?"Game":module)+"+"+hit.Groups[2].Value.ToUpperInvariant());
            if(frames.Count==16) break;
        }
        return frames.Count==0?"无可用模块偏移":String.Join("  ",frames);
    }
    private static string Value(XmlNode p,string key)
    {
        var child=p.SelectSingleNode(key);
        return child==null?"":child.InnerText;
    }
    internal static string ReadCrash(Stream input)
    {
        var xml=new XmlDocument { XmlResolver=null };
        var options=new XmlReaderSettings {
            DtdProcessing=DtdProcessing.Prohibit, XmlResolver=null, MaxCharactersInDocument=4194304
        };
        using(var r=XmlReader.Create(input,options)) xml.Load(r);
        var p=xml.SelectSingleNode("/FGenericCrashContext/RuntimeProperties");
        if(p==null || Value(p,"GameName")!="UE4-EscapeTheBackrooms")return null;
        string error=Value(p,"ErrorMessage");
        var s=new StringBuilder();
        s.AppendLine("报错类型　"+Tag(error,Value(p,"CrashType")));
        foreach(string hint in new[]{"DXGI_ERROR_INVALID_CALL","DXGI_ERROR_DEVICE_REMOVED","DXGI_ERROR_DEVICE_HUNG",
            "DXGI_ERROR_DEVICE_RESET","D3D12Viewport.cpp","D3D12","D3D11","EXCEPTION_STACK_OVERFLOW","EXCEPTION_ILLEGAL_INSTRUCTION"})
            if(error.IndexOf(hint,StringComparison.OrdinalIgnoreCase)>=0) s.AppendLine("引擎标记　"+hint);
        int seconds;
        if(Int32.TryParse(Value(p,"SecondsSinceStart"),out seconds)&&seconds>=0&&seconds<604800)
            s.AppendLine("启动后　"+seconds+" 秒");
        s.AppendLine("模块偏移　"+Frames(Value(p,"PCallStack")));
        return s.ToString();
    }
    private static void Crash(StringBuilder report,string dir,DateTime install)
    {
        report.AppendLine().AppendLine("最近一次游戏报错");
        try
        {
            if(Directory.Exists(dir))
            {
                var candidates=new DirectoryInfo(dir).EnumerateDirectories()
                    .Where(d=>(d.Attributes&FileAttributes.ReparsePoint)==0)
                    .Select(d=>new FileInfo(Path.Combine(d.FullName,"CrashContext.runtime-xml")))
                    .Where(f=>f.Exists && (f.Attributes&FileAttributes.ReparsePoint)==0)
                    .OrderByDescending(f=>f.LastWriteTimeUtc).Take(10);
                int unreadable=0;
                foreach(var f in candidates)
                {
                    if(f.Length>4194304){unreadable++;continue;}
                    try
                    {
                        string summary;
                        using(var input=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
                            summary=ReadCrash(input);
                        if(summary==null)continue;
                        if(unreadable>0)report.AppendLine("有较新的记录无法解析，以下是较早记录。");
                        if(install>f.LastWriteTimeUtc.AddMinutes(1))report.AppendLine("注意，报错早于目前的模组文件，不能当成本次更新后的结果。");
                        int days=(int)(DateTime.UtcNow-f.LastWriteTimeUtc).TotalDays;
                        if(days>=0 && days<3650)report.AppendLine(days==0?"记录时间　最近 24 小时":"记录时间　约 "+days+" 天前");
                        report.Append(summary);
                        return;
                    }
                    catch{unreadable++;}
                }
            }
            report.AppendLine("没找到可用的游戏报错记录。");
        }
        catch {report.AppendLine("读不到游戏报错记录。");}
    }
    private static string Inspect(Manager m, Asset a, ref DateTime newest)
    {
        try
        {
            string p=GamePath.Inside(m.Root,a.Rel);
            if(!File.Exists(p))return "未找到";
            FileInfo f=new FileInfo(p);
            if(f.LastWriteTimeUtc>newest)newest=f.LastWriteTimeUtc;
            if(f.Length>Math.Max(a.Size*2,8388608))return "文件大小异常";
            string sha=Package.Finger(p);
            return sha==a.Hash?"匹配":a.Known.Contains(sha)?"旧版":"不同版本或已改动";
        }
        catch{return "无法读取";}
    }
    internal static string Inventory(string folder,out DateTime lastWrite)
    {
        var report=new StringBuilder();
        DateTime installed=DateTime.MinValue;
        try
        {
            var manager=Finder.Find(folder);
            string exe=GamePath.Inside(manager.Root,GamePath.Exe);
            string build=(new FileInfo(exe).Length==93508096 && Package.Finger(exe)=="6637BE8BE5A6C71C2CDEB60D5733DF2230E7C46F768D93229BBAD385158EBA5B")
                ?"匹配本次实测版本":"与本次实测版本不同";
            report.AppendLine("游戏程序　"+build);
            var current=new HashSet<string>();
            foreach(var mod in Package.Modules)
            {
                var files=Package.Files.Values.Where(a=>!a.Retired && a.Owner==mod.Key).ToArray();
                var states=files.Select(a=>Inspect(manager,a,ref installed)).ToArray();
                if(states.All(s=>s=="未找到")) continue;
                current.Add(mod.Key);
                string state=states.All(s=>s=="匹配")?"匹配":String.Join("、",states.Where(s=>s!="匹配").Distinct());
                if(state.Contains("未找到"))state=state.Replace("未找到","部分文件缺失");
                report.AppendLine(mod.Title+"　"+state);
            }
            report.AppendLine("检测到的模组　"+current.Count+" / 12");
            var owners=Package.Owners(current);
            foreach(string rel in new[]{"Binaries/Win64/dwmapi.dll","Binaries/Win64/ue4ss/UE4SS.dll",
                "Binaries/Win64/ue4ss/UE4SS-settings.ini","Binaries/Win64/ue4ss/Mods/BPModLoaderMod/Scripts/main.lua",
                "Content/Paks/Z_Interpose_P.pak","Content/Paks/~mods/ZZZ_Notes07_CN_9_P.pak"})
            {
                var a=Package.Files[rel];
                var status=Inspect(manager,a,ref installed);
                if(status=="未找到" && !owners.Contains(a.Owner))continue;
                string label=rel.EndsWith("main.lua")?"蓝图加载器":Path.GetFileName(rel);
                report.AppendLine(label+"　"+status);
            }
            if(File.Exists(GamePath.Inside(manager.Root,"Binaries/Win64/UE4SS.dll")))
                report.AppendLine("发现旧位置的 UE4SS.dll，可能有两套加载器。");
        }
        catch{report.AppendLine("无法唯一定位游戏或检查全部文件，仍会检查报错。");}
        lastWrite=installed;
        return report.ToString();
    }
    internal static string Report(string folder,string dir)
    {
        var report=new StringBuilder();
        report.AppendLine("Mimi-mods "+Assembly.GetExecutingAssembly().GetName().Version+"  |  逃离后室联机排查");
        report.AppendLine("文件状态以生成摘要时为准。报错可能来自更早的一次游戏。").AppendLine();
        DateTime installed;
        report.Append(Inventory(folder,out installed));
        Crash(report,dir,installed);
        report.AppendLine().AppendLine("如果愿意反馈，请补充崩溃发生在房间列表、创建房间、加入房间还是加载地图，自己是房主还是加入者。");
        return report.ToString();
    }
    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            Package.Load();
            string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"EscapeTheBackrooms","Saved","Crashes");
            string text=Report(args.Length==1?args[0]:null,dir);
            string label="联机排查摘要-"+DateTime.Now.ToString("yyyyMMdd-HHmmss",CultureInfo.InvariantCulture)+".txt";
            string dest=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,label);
            bool desktop=false;
            try{Save(dest,text);}
            catch(IOException){desktop=true;}
            catch(UnauthorizedAccessException){desktop=true;}
            if(desktop) Save(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),label),text);
            MessageBox.Show("已在"+(desktop?"桌面":"排查工具旁")+"生成「"+label+"」。\r\n\r\n只在本机检查了游戏和模组文件、最近的游戏报错。没有上传或修改游戏。\r\n愿意反馈时，打开摘要检查后再分享。",Caption,MessageBoxButtons.OK,MessageBoxIcon.Information);
            return 0;
        }
        catch{MessageBox.Show("未能生成摘要。请先将压缩包完整解压到可写入的文件夹，再试一次。",Caption);return 1;}
    }
    private static void Save(string path,string text)
    {
        using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        using(var output=new StreamWriter(file,new UTF8Encoding(true)))output.Write(text);
    }
}

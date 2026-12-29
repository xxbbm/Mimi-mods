using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;

internal partial class Studio
{
    static string LeftInventory(string folder)
    {
        if(String.IsNullOrEmpty(folder))return "未找到游戏目录。";
        try
        {
            if(!L4Pack.Game(folder))return "游戏目录不可用。";
            var known=new List<string>();
            var mods=new L4Mods(folder);
            bool partial=false;
            foreach(string id in L4Mods.order)
            {
                try
                {
                    if(mods.Read(id)!=null)known.Add(L4Mods.Info(id)[4]+" ["+id+"]");
                }
                catch{partial=true;}
            }
            if(File.Exists(Path.Combine(folder,".mmsjdy-starry-m16.txt")))known.Add("星月夜 M16");
            if(File.Exists(Path.Combine(folder,@".mmsjdy-l4menu-3678945376\original.txt")))known.Add("主菜单替换");
            var line=new StringBuilder();
            line.AppendLine(L4Pack.Supported(folder)?"游戏版本　2.2.4.3":"游戏版本　其他");
            line.AppendLine(L4Pack.HasNeko(folder)?"L4N　匹配":"L4N　未匹配");
            line.AppendLine("本工具的安装记录　"+known.Count+" 项");
            foreach(string item in known)line.AppendLine(item);
            if(partial)line.AppendLine("有安装记录无法核对。");
            return line.ToString();
        }
        catch{return "无法检查全部模组记录。";}
    }

    // No file, directory or log text is accepted from the web UI.
    internal static RecentCrashes ScanReports(string backFolder,string leftFolder,string fixture=null)
    {
        var scan=new RecentCrashes(DateTime.UtcNow);
        var local=fixture ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if(!String.IsNullOrWhiteSpace(local))
        {
            scan.ReadUE(Path.Combine(local,@"EscapeTheBackrooms\Saved\Crashes"));
            scan.ReadDumps(Path.Combine(local,"CrashDumps"));
        }
        if(fixture==null)
        {
            scan.ReadWindows();
            try
            {
                var steam=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;
                if(!String.IsNullOrWhiteSpace(steam) && System.Text.RegularExpressions.Regex.IsMatch(steam,@"^[A-Za-z]:[\\/]"))
                    scan.ReadDumps(Path.Combine(steam,"dumps"));
            }
            catch{scan.Skipped++;}
            if(String.IsNullOrEmpty(leftFolder))try{leftFolder=L4Pack.Detect();}catch{}
        }
        if(!String.IsNullOrEmpty(leftFolder))
        {
            scan.ReadDumps(leftFolder);
            scan.ReadDumps(Path.Combine(leftFolder,"left4dead2"));
        }
        DateTime installed;
        string current=MultiplayerReport.Inventory(fixture==null?backFolder:"",out installed);
        scan.Finish(current,installed,LeftInventory(leftFolder));
        return scan;
    }

    // Classic UI for machines without WebView2.
    internal async void ExportCrashes()
    {
        var left=pages[3].Tag as L4Page;
        if(testing || busy || turning || (left!=null && left.Working))return;
        string one=manager==null?null:manager.Root, two=left==null?null:left.GameFolder;
        try
        {
            Busy(true,"正在检查最近 30 天的游戏崩溃记录…");
            var scan=await Task.Run(()=>ScanReports(one,two));
            if(!IsLoaded)return;
            string count="逃离后室 "+scan.BackCount+" 条　·　求生之路 2 "+scan.LeftCount+" 条";
            if(!Ask("导出崩溃记录",count+"\n\n仅保存诊断摘要和当前模组状态。不会上传，也不包含原始日志、账号或路径。","保存到桌面"))return;
            string name=scan.Save(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            Alert("已保存到桌面",Path.GetFileName(name)+"\n\n检查内容后，将这份文本发给作者即可。");
        }
        catch{if(IsLoaded)Alert("无法保存崩溃记录","请确认桌面可写，稍后重试。");}
        finally{if(IsLoaded)Busy(false,"");}
    }

    internal sealed partial class DesktopWindow
    {
        RecentCrashes summary;
        string summaryFile;
        async Task<object> CrashCommand(Request r)
        {
            if(r.action=="scanCrashes")
            {
                string one=back==null?null:back.Root, two=leftRoot;
                summary=null;
                summaryFile=null;
                summary=await Task.Run(()=>ScanReports(one,two,testMode?settings:null));
                return new {back=summary.BackCount,left=summary.LeftCount,text=summary.Text,
                    limited=summary.WindowsUnavailable || summary.Skipped>0};
            }
            if(summary==null)throw new InvalidOperationException("请重新扫描崩溃记录。");
            if(r.action=="saveCrashes")
            {
                try
                {
                    string folder=testMode?Path.Combine(settings,"TestDesktop"):
                        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    if(testMode)Directory.CreateDirectory(folder);
                    if(String.IsNullOrEmpty(summaryFile)||!File.Exists(summaryFile))summaryFile=summary.Save(folder);
                    return Path.GetFileName(summaryFile);
                }
                catch{throw new IOException("无法保存到桌面。可以复制摘要，粘贴给作者。");}
            }
            if(r.action=="copyCrashes")
            {
                try{if(!testMode)Clipboard.SetText(summary.Text);return true;}
                catch{throw new IOException("暂时无法复制，请稍后重试。");}
            }
            if(r.action=="showCrashes")
            {
                if(testMode)return true;
                try
                {
                    if(summaryFile==null || !File.Exists(summaryFile))throw new FileNotFoundException();
                    using(Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                        "/select,\""+summaryFile+"\""){UseShellExecute=false})){}
                    return true;
                }
                catch{throw new IOException("未能打开文件夹，请到桌面查看记录。");}
            }
            throw new InvalidOperationException();
        }
    }
}

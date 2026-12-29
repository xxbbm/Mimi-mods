using System;
using System.IO;
using System.Text;
using System.Xml;
internal static class ReportTests
{
    private static void Check(bool value,string why){if(!value)throw new Exception(why);}
    private static string Parse(string s){
        using(var f=new MemoryStream(Encoding.UTF8.GetBytes(s)))return MultiplayerReport.ReadCrash(f);
    }
    static void Recent(string context)
    {
        var now=DateTime.UtcNow;
        var root=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"MimiReport-"+Guid.NewGuid().ToString("N"))).FullName;
        const string windows=@"<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><EventData>
             <Data Name='AppName'>left4dead2.exe</Data><Data Name='AppVersion'>2.2.4.3</Data>
             <Data Name='AppPath'>C:\Users\Nickname\secret.exe</Data><Data Name='ModuleName'>ENGINE.DLL</Data>
             <Data Name='ExceptionCode'>c0000005</Data><Data Name='FaultingOffset'>00000000000ABC12</Data>
             <Data Name='ProcessId'>76561199888888888</Data></EventData></Event>";
        string[] privateValues={"Nickname","NeverShare","PrivateArgs","00007ff","765611","Users","LoginId","source-secret","dump-secret","secret.exe","1.2.3.4","ArgumentText"};
        for(int i=0;i<=7;i++)
        {
            var dir=Directory.CreateDirectory(Path.Combine(root,"sample-"+i)).FullName;
            var path=Path.Combine(dir,"CrashContext.runtime-xml");
            File.WriteAllText(path,context.Replace("<SecondsSinceStart>64","<SecondsSinceStart>"+(100+i)));
            File.SetLastWriteTimeUtc(path,now.AddDays(-i).AddMinutes(-1));
        }
        foreach(string bad in new[]{"<xml",new string('A',4194305),"<root>other game</root>"})
        {
            var d=Directory.CreateDirectory(Path.Combine(root,Guid.NewGuid().ToString("N")));
            File.WriteAllText(Path.Combine(d.FullName,"CrashContext.runtime-xml"),bad);
        }
        var dump=Path.Combine(root,"crash_left4dead2.exe_20261219_0001.mdmp");
        File.WriteAllText(dump,"dump-secret");
        File.SetLastWriteTimeUtc(dump,now.AddHours(-4));
        File.WriteAllText(Path.Combine(root,"other.exe.123.dmp"),"source-secret");
        File.WriteAllText(Path.Combine(root,"left4dead2.exe.123.dmp"),"dump-secret");
        var r=new RecentCrashes(now);
        r.ReadUE(root);
        r.ReadDumps(root);
        r.ReadEvent(windows,1000,now);
        r.ReadEvent(windows.Replace("left4dead2.exe","other.exe"),1000,now.AddHours(-2));
        r.ReadEvent(windows.Replace("left4dead2.exe","Backrooms-Win64-Shipping.exe"),1000,now.AddMinutes(-1));
        r.ReadEvent(windows,1002,now.AddDays(-1));
        r.ReadEvent(windows,1002,now.AddDays(-31));
        r.ReadEvent(windows,1001,now.AddDays(-2));
        r.ReadEvent(windows.Replace("ENGINE.DLL","source-secret").Replace("2.2.4.3","ArgumentText")
            .Replace("c0000005","1.2.3.4").Replace("00000000000ABC12","76561199888888888"),1000,now.AddHours(-3));
        r.Finish("12 / 12",now,"L4N");
        Check(r.Skipped==2 && r.BackCount==5 && r.LeftCount==4,"limits, dates, fallback and dedup");
        Check(r.Text.IndexOf("engine.dll+ABC12")<r.Text.IndexOf("求生之路 2") && r.Text.Contains("engine.dll+ABC12") &&
            r.Text.Contains("0xC0000005") &&
            r.Text.Contains("无响应") && r.Text.Contains("仅发现转储") && r.Text.Contains("早于当前"),"useful diagnostics");
        Check(r.Text.Contains("100 秒") && r.Text.Contains("104 秒") && !r.Text.Contains("105 秒") &&
            r.Text.IndexOf("100 秒")<r.Text.IndexOf("101 秒"),"recent-first ordering");
        foreach(var marker in privateValues)Check(!r.Text.Contains(marker),"leak: "+marker);
        var first=r.Save(root);
        string original=File.ReadAllText(first);
        var second=r.Save(root);
        Check(first!=second && File.ReadAllText(first)==original && original==r.Text && File.ReadAllText(second)==original,"new file only");
        Check(File.ReadAllText(dump)=="dump-secret","no dump access for contents");
        var empty=new RecentCrashes(now);
        empty.WindowsUnavailable=true;
        empty.ReadUE(Path.Combine(root,"missing"));
        empty.Finish("",DateTime.MinValue,"");
        Check(empty.LeftCount==0 && empty.BackCount==0 && empty.Text.Contains("没找到") && empty.Text.Contains("未能读取 Windows"),"offline fallback");
        Console.WriteLine("PASS time limits, top five per title, duplicate events, invalid XML, private values, dump timestamps and collision-safe export");
    }
    static int Main(string[] args)
    {
        Package.Load();
        var a=@"<FGenericCrashContext><RuntimeProperties><GameName>UE4-EscapeTheBackrooms</GameName>
<ErrorMessage>Unhandled Exception: EXCEPTION_ACCESS_VIOLATION reading address 0x0000000000000058 C:\Users\Nickname\Game</ErrorMessage>
<CommandLine>PrivateArgs</CommandLine><SecondsSinceStart>64</SecondsSinceStart>
<PCallStack>UE4SS  0x00007ff997580000 + b0dca5
Nickname 0x00007ff997580000 + 765432
Backrooms-Win64-Shipping   0x00007ff556000000 + 3aab8
ue4ss.dll 0x00007ff997580000 + 1234
UE4SS 0x00007ff997580000 + 76561199888888888
UE4SS 0x00007ff997580000 + 1510 PrivateArgs</PCallStack>
<MachineId>NeverShare</MachineId><LoginId>NeverShare</LoginId></RuntimeProperties></FGenericCrashContext>";
        Recent(a);
        string parsed=Parse(a);
        Check(parsed.Contains("读取访问冲突") && parsed.Contains("0x58") && parsed.Contains("64 秒") && parsed.Contains("Game+3AAB8") && parsed.Contains("UE4SS+B0DCA5") && parsed.Contains("UE4SS+1234"),"stack parser");
        foreach(string term in new[]{"Nickname","NeverShare","PrivateArgs","00007ff","765432","765611","1510","Users","LoginId"})Check(!parsed.Contains(term),"redaction");
        Check(Parse(a.Replace("UE4-EscapeTheBackrooms","unknown"))==null,"wrong title");
        Check(Parse(a.Replace("EXCEPTION_ACCESS_VIOLATION","DXGI_ERROR_INVALID_CALL D3D12")).Contains("图形接口"),"graphics");
        Check(Parse(a.Replace("EXCEPTION_ACCESS_VIOLATION","Ran out of memory")).Contains("内存分配"),"memory");
        bool safe=false;
        try{Parse("<!DOCTYPE test [<!ENTITY x 'a'>]>"+a);}catch(XmlException){safe=true;}
        Check(safe,"DTD");
        string no=MultiplayerReport.Report(@"","no-crashes-for-report-tests");
        Check(no.Contains("没找到可用") && no.Contains("无法唯一定位"),"missing paths");
        Console.WriteLine("PASS XML limits, unknown modules, private data, no report, stack, graphics and memory classification");
        if(args.Length>=2)
        {
            string r=MultiplayerReport.Report(args[0]=="auto"?null:args[0],args[1]);
            if(args.Length>2)Check(r.Contains(args[2]),"missing expected diagnostic");
            Check(!r.Contains(@":\") && !r.Contains(Environment.UserName),"identifiers");
            Console.WriteLine(r);
        }
        return 0;
    }
}

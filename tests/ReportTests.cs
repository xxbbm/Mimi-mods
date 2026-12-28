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

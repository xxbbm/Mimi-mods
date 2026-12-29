#pragma once
#include "Runtime.h"
static int locale;
static const WCHAR *title;
#define TXT(cn,tw,en) (locale==2?L##en:locale==1?L##tw:L##cn)

static void selectLanguage(void) {
    LANGID lang=GetUserDefaultUILanguage();
    locale=PRIMARYLANGID(lang)==LANG_ENGLISH?2:
        (lang==0x0404 || lang==0x0c04 || lang==0x1404)?1:0;
    title=TXT("Mimi-mods 安装器","Mimi-mods 安裝程式","Mimi-mods Setup");
}
static int ask(const WCHAR *heading,const WCHAR *text,const WCHAR *primary,BOOL manual) {
    TASKDIALOG_BUTTON buttons[3]={
        {IDOK,primary?primary:TXT("知道了","知道了","Close")},
        {IDHELP,TXT("微软下载页","微軟下載頁","Microsoft download page")},
        {IDCANCEL,TXT("取消","取消","Cancel")}
    };
    if(!manual)buttons[1]=buttons[2];
    TASKDIALOGCONFIG d={0};
    d.cbSize=sizeof d;
    d.hInstance=GetModuleHandleW(NULL);
    d.pszWindowTitle=title;
    d.pszMainIcon=MAKEINTRESOURCEW(101);
    d.pszMainInstruction=heading;
    d.pszContent=text;
    d.pButtons=buttons;
    d.cButtons=manual?3:(primary?2:1);
    d.nDefaultButton=IDOK;
    d.dwFlags=TDF_ALLOW_DIALOG_CANCELLATION;
#ifdef MIMI_DIALOG_TESTS
    d.pfCallback=dialogTestChoice;
#endif
    int result=IDCANCEL;
    if(FAILED(TaskDialogIndirect(&d,&result,NULL,NULL))){
        MessageBoxW(NULL,text,title,MB_OK|MB_ICONINFORMATION);
        return IDCANCEL;
    }
    return result;
}
static BOOL confirmRuntime(void) {
    return ask(TXT("还差一个 Windows 组件","還差一個 Windows 元件","One Windows component is needed"),
        TXT("Mimi-mods 需要 .NET Framework 4.8。\n\n点击下方按钮，从微软下载约 121 MB。按 Windows 和微软的提示确认，装好后会自动继续。",
            "Mimi-mods 需要 .NET Framework 4.8。\n\n按下方按鈕，從微軟下載約 121 MB。依 Windows 和微軟的提示確認，裝好後會自動繼續。",
            "Mimi-mods needs .NET Framework 4.8.\n\nDownload about 121 MB from Microsoft, then follow the Windows and Microsoft prompts. Setup will continue automatically."),
        TXT("安装并继续","安裝並繼續","Install and continue"),FALSE)==IDOK;
}
static const WCHAR *reason(Outcome result) {
    switch(result) {
    case STORAGE:
        return TXT("临时文件夹无法写入。请检查磁盘空间和文件夹权限，再重试。",
            "暫存資料夾無法寫入。請檢查磁碟空間和資料夾權限，再重試。",
            "Check the free space and permissions of your Windows temporary folder, then retry.");
    case UNCONFIRMED:
        return TXT("暂时无法确认 Windows 组件版本。请先完成系统更新或重启，再重新检测。",
            "目前無法確認 Windows 元件版本。請先完成系統更新或重新啟動，再重新偵測。",
            "Windows could not confirm the component version. Finish Windows Update or restart, then retry.");
    case BUSY:
        return TXT("另一个安装程序正在运行。等它完成后再试。","另一個安裝程式正在執行。等它完成後再試。",
            "Wait for the other installation to finish, then retry.");
    case UNSUPPORTED:
        return TXT("微软安装程序提示当前系统不满足要求。请先检查 Windows 更新。",
            "微軟安裝程式提示目前系統不符合需求。請先檢查 Windows 更新。",
            "Microsoft Setup reported that the system requirements were not met. Check Windows Update.");
    case TRANSPORT:
        return TXT("没能从微软下载组件。请检查网络后重试，也可以到微软下载页安装 .NET Framework 4.8 运行时。",
            "無法從微軟下載元件。請檢查網路後重試，也可以到微軟下載頁安裝 .NET Framework 4.8 執行階段。",
            "Check your connection and retry, or get the .NET Framework 4.8 runtime from Microsoft.");
    case CORRUPT: case UNTRUSTED:
        return TXT("下载的文件或数字签名没能通过验证，已停止运行。请重试或到微软官网下载运行时。",
            "下載的檔案或數位簽章無法通過驗證，已停止執行。請重試或到微軟官網下載執行階段。",
            "The file or signature could not be verified. Nothing was run. Retry or use the Microsoft download page.");
    case FAILED:
        return TXT("微软组件安装未完成。请按微软提示处理后重试，也可从微软官网下载运行时。",
            "微軟元件安裝未完成。請依微軟提示處理後重試，也可從微軟官網下載執行階段。",
            "Microsoft Setup did not finish. Check its message and retry, or download the runtime from Microsoft.");
    case REBOOT:
        return TXT("微软组件已安装。请先保存工作，重启电脑后再双击 Mimi-mods 安装器。",
            "微軟元件已安裝。請先儲存工作，重新啟動電腦後再按兩下 Mimi-mods 安裝程式。",
            "The Microsoft component was installed. Save your work, restart Windows and reopen Mimi-mods Setup.");
    default:
        return TXT("无法打开安装程序。请检查 Windows 提示和磁盘空间，再从官网重新下载安装器。",
            "無法開啟安裝程式。請檢查 Windows 提示和磁碟空間，再從官網重新下載安裝程式。",
            "Setup could not start. Check Windows notifications and free disk space, then download a fresh copy.");
    }
}
static BOOL showReason(Outcome result,DWORD code) {
    if(result==READY || result==CANCELLED)return FALSE;
    const WCHAR *message=reason(result);
    if(result==REBOOT) {
        ask(TXT("请先重启电脑","請先重新啟動電腦","Restart Windows to finish"),message,NULL,FALSE);
        return FALSE;
    }
    BOOL manual=result==TRANSPORT || result==CORRUPT || result==UNTRUSTED || result==FAILED;
    WCHAR withCode[640];
    if(code && SUCCEEDED(StringCchPrintfW(withCode,ARRAYSIZE(withCode),L"%ls\n\n%ls %lu",message,
        TXT("错误代码","錯誤代碼","Error code"),code)))message=withCode;
    int choice=ask(TXT("暂时无法继续","目前無法繼續","Setup paused"),message,
        TXT("重试","重試","Retry"),manual);
    if(choice==IDHELP && manual){
        const WCHAR *page=L"https://dotnet.microsoft.com/download/dotnet-framework/net48";
        if((INT_PTR)ShellExecuteW(NULL,L"open",page,NULL,NULL,SW_SHOWNORMAL)<=32)
            MessageBoxW(NULL,page,title,MB_OK);
    }
    return choice==IDOK;
}

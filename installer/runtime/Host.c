#include "Microsoft.h"
#include <objbase.h>
#include <shellapi.h>
#include "Messages.h"

// Windows PowerShell can append spaces to the raw wWinMain argument string.
// Parse the full command line so self-checks never open the interactive installer.
static BOOL isPackageCheck(LPCWSTR command) {
    int count=0;
    LPWSTR *argv=CommandLineToArgvW(command,&count);
    if(!argv)return FALSE;
    BOOL check=count==2 && wcscmp(argv[1],L"--check-package")==0;
    LocalFree(argv);
    return check;
}

static BOOL finishing,verifying;

#ifndef MIMI_DIALOG_TESTS
static HANDLE trustedFile;
static DWORD WINAPI downloadThread(void *arg) {
    Transfer *t=arg;
    t->result=fetchRuntime(t);
    if(!t->cancelled && t->result==READY){
        InterlockedExchange(&t->verifying,1);
        t->result=verifyRuntime(t->name,&trustedFile);
    }
    return 0;
}
#endif

static HRESULT CALLBACK tick(HWND h,UINT event,WPARAM w,LPARAM l,LONG_PTR cookie) {
    (void)w; (void)l;
    Transfer *t=(Transfer*)cookie;
#ifdef MIMI_DIALOG_TESTS
    dialogTestEvent(h,event,TRUE);
#endif
    if(event==TDN_BUTTON_CLICKED && !finishing){
        InterlockedExchange(&t->cancelled,1);
        SendMessageW(h,TDM_ENABLE_BUTTON,IDCANCEL,FALSE);
        SendMessageW(h,TDM_SET_ELEMENT_TEXT,TDE_CONTENT,(LPARAM)
            TXT("正在取消下载…","正在取消下載…","Cancelling the download…"));
        return S_FALSE;
    }
    if(event==TDN_TIMER && !finishing){
        SendMessageW(h,TDM_SET_PROGRESS_BAR_POS,t->percent,0);
        if(t->verifying && !verifying && !t->cancelled){
            verifying=TRUE;
            SendMessageW(h,TDM_SET_ELEMENT_TEXT,TDE_CONTENT,(LPARAM)
                TXT("正在核对文件和微软数字签名…","正在核對檔案和微軟數位簽章…","Checking the file and Microsoft signature…"));
        }
        if(WaitForSingleObject(t->thread,0)==WAIT_OBJECT_0){
            finishing=TRUE;
            SendMessageW(h,TDM_ENABLE_BUTTON,IDCANCEL,TRUE);
            SendMessageW(h,TDM_CLICK_BUTTON,IDCANCEL,0);
        }
    }
    return S_OK;
}
static Outcome progress(const WCHAR *file,LPTHREAD_START_ROUTINE work) {
    Transfer t={.name=file,.result=TRANSPORT};
    TASKDIALOGCONFIG d={0};
    d.cbSize=sizeof d;
    d.hInstance=GetModuleHandleW(NULL);
    d.pszWindowTitle=title;
    d.pszMainIcon=MAKEINTRESOURCEW(101);
    d.pszMainInstruction=TXT("正在准备 .NET Framework 4.8","正在準備 .NET Framework 4.8","Preparing .NET Framework 4.8");
    d.pszContent=TXT("正在从微软下载。完成后请按提示确认安装。","正在從微軟下載。完成後請依提示確認安裝。",
        "Downloading from Microsoft. Follow the installation prompts when the download finishes.");
    d.dwCommonButtons=TDCBF_CANCEL_BUTTON;
    d.dwFlags=TDF_ALLOW_DIALOG_CANCELLATION|TDF_CALLBACK_TIMER|TDF_SHOW_PROGRESS_BAR;
    d.pfCallback=tick;
    d.lpCallbackData=(LONG_PTR)&t;
    finishing=verifying=FALSE;
    t.thread=CreateThread(NULL,0,work,&t,0,NULL);
    if(!t.thread)return START_ERROR;
    HRESULT hr=TaskDialogIndirect(&d,NULL,NULL,NULL);
    if(!finishing)InterlockedExchange(&t.cancelled,1);
    WaitForSingleObject(t.thread,INFINITE);
    CloseHandle(t.thread);
    if(FAILED(hr))return START_ERROR;
    return t.cancelled?CANCELLED:t.result;
}
#ifndef MIMI_DIALOG_TESTS
static Outcome download(const WCHAR *file) {
    return progress(file,downloadThread);
}
static Outcome installVerified(const WCHAR *path,DWORD *code) {
    // The interactive Microsoft installer handles licensing and Windows approval.
    // Only the exact signed, locked file can reach this point.
    if(!trustedFile)return UNTRUSTED;
    WCHAR system[MAX_PATH];
    UINT n=GetSystemDirectoryW(system,ARRAYSIZE(system));
    if(!n || n>=ARRAYSIZE(system))return START_ERROR;
    SHELLEXECUTEINFOW launch={0};
    launch.cbSize=sizeof launch;
    launch.fMask=SEE_MASK_NOCLOSEPROCESS|SEE_MASK_NOASYNC|SEE_MASK_FLAG_NO_UI;
    launch.lpVerb=L"open";
    launch.lpFile=path;
    launch.lpParameters=L"/norestart";
    launch.lpDirectory=system;
    launch.nShow=SW_SHOWNORMAL;
    if(!ShellExecuteExW(&launch)){
        *code=GetLastError();
        return *code==ERROR_CANCELLED?CANCELLED:START_ERROR;
    }
    if(!launch.hProcess)return START_ERROR;
    BOOL done=WaitForSingleObject(launch.hProcess,INFINITE)==WAIT_OBJECT_0 &&
        GetExitCodeProcess(launch.hProcess,code);
    CloseHandle(launch.hProcess);
    return done?READY:FAILED;
}

int WINAPI wWinMain(HINSTANCE instance,HINSTANCE prior,PWSTR args,int show) {
    (void)instance; (void)prior; (void)show;
    SetDefaultDllDirectories(LOAD_LIBRARY_SEARCH_SYSTEM32);
    (void)args;
    BOOL check=isPackageCheck(GetCommandLineW());
    selectLanguage();
    INITCOMMONCONTROLSEX controls={sizeof controls,ICC_STANDARD_CLASSES|ICC_PROGRESS_CLASS};
    InitCommonControlsEx(&controls);
    HRESULT com=CoInitializeEx(NULL,COINIT_APARTMENTTHREADED);
    const RuntimeOps ops={detectRuntime,confirmRuntime,download,installVerified};
    int exitCode=1;
    do {
        Stage s={0};
        DWORD detail=0;
        Outcome result=prepare(&s)?READY:STORAGE;
        if(result==READY){
            if(check)result=detectRuntime()==PRESENT?READY:UNCONFIRMED;
            else result=ensureRuntime(&ops,s.package,&detail);
        }
        if(trustedFile){CloseHandle(trustedFile);trustedFile=NULL;}
        if(result==READY){
            detail=startEngine(&s,check);
            discard(&s);
            if(!detail || detail==15 || check){exitCode=(int)detail;break;}
            result=START_ERROR;
        } else discard(&s);
        if(check || !showReason(result,detail)){
            exitCode=result==REBOOT?3010:result==CANCELLED?1602:1;
            break;
        }
    }while(TRUE);
    if(SUCCEEDED(com))CoUninitialize();
    return exitCode;
}
#endif

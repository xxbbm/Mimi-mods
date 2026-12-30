// Exercises only this test executable's own, off-screen native dialogs. No OS
// prompts, registry changes, extra downloads or installer processes are involved.
#define MIMI_DIALOG_TESTS
#include "Runtime.h"
#include <stdio.h>
#include <stdlib.h>
static int choice,events;
static BOOL sent;
static void dialogTestEvent(HWND h,UINT event,BOOL progress) {
    if(event==TDN_DIALOG_CONSTRUCTED || event==TDN_CREATED)
        SetWindowPos(h,NULL,GetSystemMetrics(SM_XVIRTUALSCREEN)-4000,
                     GetSystemMetrics(SM_YVIRTUALSCREEN)-4000,0,0,SWP_NOSIZE|SWP_NOACTIVATE|SWP_NOZORDER);
    if(event==TDN_CREATED) {
        events++;
        if(choice && (!progress || !sent)) {
            sent=TRUE;
            PostMessageW(h,TDM_CLICK_BUTTON,choice,0);
        }
    }
}
static HRESULT CALLBACK dialogTestChoice(HWND h,UINT event,WPARAM w,LPARAM l,LONG_PTR cookie){
    (void)w;(void)l;(void)cookie;
    dialogTestEvent(h,event,FALSE);
    return S_OK;
}
#include "Host.c"
static DWORD WINAPI fakeProgress(void *ctx){
    Transfer *t=ctx;
    for(int i=0;i<20 && !t->cancelled;i++){
        InterlockedExchange(&t->percent,(i+1)*5);
        if(i==9)InterlockedExchange(&t->verifying,1);
        Sleep(25);
    }
    t->result=t->cancelled?CANCELLED:READY;
    return 0;
}
int wmain(void){
    if(!isPackageCheck(L"Setup.exe --check-package") ||
       !isPackageCheck(L"\"D:\\Mimi mods\\Setup.exe\" --check-package  \t") ||
       !isPackageCheck(L"Setup.exe \"--check-package\"") ||
       isPackageCheck(L"Setup.exe") ||
       isPackageCheck(L"Setup.exe --check-package-bad") ||
       isPackageCheck(L"Setup.exe --check-package extra"))return 8;
    puts("PASS native package check with spaces, quoting, and strict argument validation");
    selectLanguage();
    INITCOMMONCONTROLSEX controls={sizeof controls,ICC_STANDARD_CLASSES|ICC_PROGRESS_CLASS};
    InitCommonControlsEx(&controls);
    for(locale=0;locale<3;locale++){
        choice=IDOK;
        if(!confirmRuntime())return 1;
        choice=IDCANCEL;
        if(confirmRuntime())return 2;
        choice=IDOK;
        if(!showReason(TRANSPORT,0))return 3;
        if(showReason(REBOOT,3010))return 4;
    }
    choice=0;
    if(progress(L"test",fakeProgress)!=READY || !verifying)return 5;
    choice=IDCANCEL;sent=FALSE;
    if(progress(L"test",fakeProgress)!=CANCELLED || !sent)return 6;
    if(events!=14)return 7;
    puts("PASS 14 native dialogs: confirm, cancel, retry, reboot in three languages, progress finish and cancellation");
    return 0;
}

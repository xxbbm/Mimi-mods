#pragma once
#include "Files.h"

// The Microsoft .NET Framework 4.8 offline runtime from the official download page.
// This is not a general-purpose downloader. Redirects, mirrors, user-supplied paths,
// other versions and unsigned content are never accepted for elevation.
static const WCHAR msHost[]=L"download.microsoft.com";
static const WCHAR msPath[]=L"/download/f/3/a/f3a6af84-da23-40a5-8d1c-49cc10c8e76f/NDP48-x86-x64-AllOS-ENU.exe";
static const DWORD packageSize=121346568;
static const BYTE packageHash[32]={
    0x0A,0x3A,0x39,0x0C,0x47,0xE6,0x39,0xD0,0xF7,0xFC,0x65,0xB2,0x11,0x95,0xFE,0xE6,
    0xB7,0xF6,0x5B,0x06,0x6F,0x80,0xF7,0x0C,0x60,0xFA,0xB1,0x91,0xD1,0x4B,0x7E,0x40
};
static BOOL signedPackage(const WCHAR *path,HANDLE file) {
    GUID action=WINTRUST_ACTION_GENERIC_VERIFY_V2;
    WINTRUST_FILE_INFO info={.cbStruct=sizeof info,.pcwszFilePath=path,.hFile=file};
    WINTRUST_DATA trust={0};
    trust.cbStruct=sizeof trust;
    trust.dwUIChoice=WTD_UI_NONE;
    trust.fdwRevocationChecks=WTD_REVOKE_WHOLECHAIN;
    trust.dwUnionChoice=WTD_CHOICE_FILE;
    trust.pFile=&info;
    trust.dwStateAction=WTD_STATEACTION_VERIFY;
    trust.dwProvFlags=WTD_REVOCATION_CHECK_CHAIN_EXCLUDE_ROOT;
    LONG verified=WinVerifyTrust((HWND)INVALID_HANDLE_VALUE,&action,&trust);
    trust.dwStateAction=WTD_STATEACTION_CLOSE;
    WinVerifyTrust((HWND)INVALID_HANDLE_VALUE,&action,&trust);
    return verified==ERROR_SUCCESS;
}
static Outcome verifyRuntime(const WCHAR *path,HANDLE *hold) {
    HANDLE file=lockedFile(path,packageSize);
    if(!file)return CORRUPT;
    Outcome result=!shaMatches(file,packageHash)?CORRUPT:
        !signedPackage(path,file)?UNTRUSTED:READY;
    if(result==READY)*hold=file;
    else CloseHandle(file);
    return result;
}
static Outcome fetchRuntime(Transfer *t) {
    Outcome result=TRANSPORT;
    HINTERNET session=NULL,server=NULL,request=NULL;
    HANDLE output=INVALID_HANDLE_VALUE;
    DWORD status=0,n=sizeof status,declared=0,written=0;
    DWORD policy=WINHTTP_OPTION_REDIRECT_POLICY_NEVER;
    BYTE bytes[65536];
    if(t->cancelled)return CANCELLED;
    session=WinHttpOpen(L"Mimi-mods-Setup/4.11.2.10",WINHTTP_ACCESS_TYPE_AUTOMATIC_PROXY,
        WINHTTP_NO_PROXY_NAME,WINHTTP_NO_PROXY_BYPASS,0);
    if(!session)goto finish;
    if(!WinHttpSetTimeouts(session,6000,10000,12000,20000))goto finish;
    server=WinHttpConnect(session,msHost,INTERNET_DEFAULT_HTTPS_PORT,0);
    if(!server)goto finish;
    request=WinHttpOpenRequest(server,L"GET",msPath,NULL,WINHTTP_NO_REFERER,
        WINHTTP_DEFAULT_ACCEPT_TYPES,WINHTTP_FLAG_SECURE|WINHTTP_FLAG_REFRESH);
    if(!request || !WinHttpSetOption(request,WINHTTP_OPTION_REDIRECT_POLICY,&policy,sizeof policy))goto finish;
    if(t->cancelled || !WinHttpSendRequest(request,WINHTTP_NO_ADDITIONAL_HEADERS,0,
        WINHTTP_NO_REQUEST_DATA,0,0,0) || !WinHttpReceiveResponse(request,NULL))goto finish;
    if(!WinHttpQueryHeaders(request,WINHTTP_QUERY_STATUS_CODE|WINHTTP_QUERY_FLAG_NUMBER,
        NULL,&status,&n,NULL) || status!=200){t->detail=status;goto finish;}
    n=sizeof declared;
    if(WinHttpQueryHeaders(request,WINHTTP_QUERY_CONTENT_LENGTH|WINHTTP_QUERY_FLAG_NUMBER,
        NULL,&declared,&n,NULL) && declared!=packageSize){result=CORRUPT;goto finish;}
    output=CreateFileW(t->name,GENERIC_WRITE,0,NULL,CREATE_NEW,FILE_ATTRIBUTE_NORMAL,NULL);
    if(output==INVALID_HANDLE_VALUE){result=STORAGE;goto finish;}
    while(!t->cancelled){
        if(!WinHttpReadData(request,bytes,sizeof bytes,&n))goto finish;
        if(!n)break;
        if(n>packageSize-written){result=CORRUPT;goto finish;}
        DWORD stored;
        if(!WriteFile(output,bytes,n,&stored,NULL) || stored!=n){result=STORAGE;goto finish;}
        written+=n;
        InterlockedExchange(&t->percent,(LONG)((ULONGLONG)written*100/packageSize));
    }
    result=written==packageSize?READY:TRANSPORT;
finish:
    if(output!=INVALID_HANDLE_VALUE)CloseHandle(output);
    if(request)WinHttpCloseHandle(request);
    if(server)WinHttpCloseHandle(server);
    if(session)WinHttpCloseHandle(session);
    return t->cancelled?CANCELLED:result;
}

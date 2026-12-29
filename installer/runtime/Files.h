#pragma once
#include "Runtime.h"

// Per-run local directory with unpredictable name. Never reuse, traverse, or
// recursively delete a directory, even after cancellation or a failed download.
static BOOL prepare(Stage *s) {
    WCHAR tmp[MAX_PATH];
    DWORD length=GetTempPathW(ARRAYSIZE(tmp),tmp);
    if(length<3 || length>=ARRAYSIZE(tmp) || tmp[1]!=L':' || tmp[2]!=L'\\')return FALSE;
    WCHAR drive[]={tmp[0],L':',L'\\',0};
    if(GetDriveTypeW(drive)!=DRIVE_FIXED)return FALSE;
    DWORD nonce[4];
    if(BCryptGenRandom(NULL,(PUCHAR)nonce,sizeof nonce,BCRYPT_USE_SYSTEM_PREFERRED_RNG)!=0)return FALSE;
    if(FAILED(StringCchPrintfW(s->folder,ARRAYSIZE(s->folder),L"%lsMimiSetup-%08lx%08lx%08lx%08lx",
        tmp,nonce[0],nonce[1],nonce[2],nonce[3])))return FALSE;
    if(FAILED(StringCchPrintfW(s->package,ARRAYSIZE(s->package),L"%ls\\NDP48-x86-x64-AllOS-ENU.exe",s->folder)) ||
       FAILED(StringCchPrintfW(s->engine,ARRAYSIZE(s->engine),L"%ls\\Mimi-mods.Install.exe",s->folder)))return FALSE;
    if(!CreateDirectoryW(s->folder,NULL))return FALSE;
    s->lock=CreateFileW(s->folder,FILE_READ_ATTRIBUTES,FILE_SHARE_READ|FILE_SHARE_WRITE,NULL,OPEN_EXISTING,
        FILE_FLAG_BACKUP_SEMANTICS|FILE_FLAG_OPEN_REPARSE_POINT,NULL);
    BY_HANDLE_FILE_INFORMATION info;
    if(s->lock==INVALID_HANDLE_VALUE || !GetFileInformationByHandle(s->lock,&info) ||
       (info.dwFileAttributes&FILE_ATTRIBUTE_REPARSE_POINT)){
        if(s->lock!=INVALID_HANDLE_VALUE)CloseHandle(s->lock);
        s->lock=NULL;
        return FALSE;
    }
    return TRUE;
}
static void discard(Stage *s) {
    if(s->lock) {
        DeleteFileW(s->engine);
        DeleteFileW(s->package);
        CloseHandle(s->lock);
        s->lock=NULL;
        RemoveDirectoryW(s->folder);
    }
}
static HANDLE lockedFile(const WCHAR *path,DWORD length) {
    HANDLE f=CreateFileW(path,GENERIC_READ,FILE_SHARE_READ,NULL,OPEN_EXISTING,
        FILE_FLAG_OPEN_REPARSE_POINT|FILE_FLAG_SEQUENTIAL_SCAN,NULL);
    if(f==INVALID_HANDLE_VALUE)return NULL;
    BY_HANDLE_FILE_INFORMATION i;
    if(GetFileInformationByHandle(f,&i) && i.nNumberOfLinks==1 && !i.nFileSizeHigh &&
       i.nFileSizeLow==length && !(i.dwFileAttributes&(FILE_ATTRIBUTE_REPARSE_POINT|FILE_ATTRIBUTE_DIRECTORY)))return f;
    CloseHandle(f);
    return NULL;
}
static BOOL shaMatches(HANDLE f,const BYTE expected[32]) {
    BCRYPT_ALG_HANDLE provider=NULL;
    BCRYPT_HASH_HANDLE hash=NULL;
    BYTE digest[32],buffer[65536];
    DWORD count;
    BOOL ok=FALSE;
    if(BCryptOpenAlgorithmProvider(&provider,BCRYPT_SHA256_ALGORITHM,NULL,0)!=0)return FALSE;
    if(BCryptCreateHash(provider,&hash,NULL,0,NULL,0,0)!=0)goto done;
    for(;;){
        if(!ReadFile(f,buffer,sizeof buffer,&count,NULL))goto done;
        if(!count)break;
        if(BCryptHashData(hash,buffer,count,0)!=0)goto done;
    }
    ok=BCryptFinishHash(hash,digest,sizeof digest,0)==0 && memcmp(digest,expected,sizeof digest)==0;
done:
    if(hash)BCryptDestroyHash(hash);
    BCryptCloseAlgorithmProvider(provider,0);
    return ok;
}
static DWORD startEngine(const Stage *s,BOOL check) {
    HRSRC item=FindResourceW(NULL,MAKEINTRESOURCEW(102),RT_RCDATA);
    if(!item)return ERROR_RESOURCE_DATA_NOT_FOUND;
    DWORD length=SizeofResource(NULL,item);
    const BYTE *bytes=LockResource(LoadResource(NULL,item));
    if(!length || !bytes)return ERROR_RESOURCE_DATA_NOT_FOUND;
    HANDLE f=CreateFileW(s->engine,GENERIC_WRITE,0,NULL,CREATE_NEW,FILE_ATTRIBUTE_NORMAL,NULL);
    if(f==INVALID_HANDLE_VALUE)return GetLastError();
    DWORD written=0;
    BOOL ok=WriteFile(f,bytes,length,&written,NULL) && written==length;
    CloseHandle(f);
    if(!ok)return ERROR_WRITE_FAULT;
    f=lockedFile(s->engine,length);
    if(!f)return ERROR_SHARING_VIOLATION;
    DWORD result=ERROR_INVALID_DATA;
    BYTE buffer[32768];
    for(DWORD pos=0;pos<length;){
        DWORD n=0;
        if(!ReadFile(f,buffer,sizeof buffer,&n,NULL) || !n || n>length-pos || memcmp(buffer,bytes+pos,n))goto done;
        pos+=n;
    }
    WCHAR args[MAX_PATH+96];
    if(FAILED(StringCchPrintfW(args,ARRAYSIZE(args),L"\"%ls\" %ls %lu",s->engine,
        check?L"--check-host":L"--host",GetCurrentProcessId())))goto done;
    STARTUPINFOW si={.cb=sizeof si};
    PROCESS_INFORMATION child={0};
    // Never forward arbitrary arguments, URLs or a working directory from a download.
    if(!CreateProcessW(s->engine,args,NULL,NULL,FALSE,0,NULL,s->folder,&si,&child)){
        result=GetLastError();
        goto done;
    }
    CloseHandle(child.hThread);
    if(WaitForSingleObject(child.hProcess,INFINITE)==WAIT_OBJECT_0)
        GetExitCodeProcess(child.hProcess,&result);
    CloseHandle(child.hProcess);
done:
    CloseHandle(f);
    return result;
}

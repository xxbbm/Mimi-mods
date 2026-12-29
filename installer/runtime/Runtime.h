#pragma once
#define WIN32_LEAN_AND_MEAN
#define WINVER 0x0A00
#ifndef _WIN32_WINNT
#define _WIN32_WINNT 0x0A00
#endif
#include <windows.h>
#include <commctrl.h>
#include <shellapi.h>
#include <winhttp.h>
#include <wintrust.h>
#include <softpub.h>
#include <bcrypt.h>
#include <strsafe.h>
#include <wchar.h>

// Nothing in the prerequisite path may depend on the CLR or PowerShell.
typedef enum { NOT_FOUND, PRESENT, UNREADABLE } Detection;
typedef enum { READY, CANCELLED, REBOOT, UNSUPPORTED, FAILED, UNCONFIRMED,
               STORAGE, TRANSPORT, CORRUPT, UNTRUSTED, BUSY, START_ERROR } Outcome;
typedef struct {
    WCHAR folder[MAX_PATH],package[MAX_PATH],engine[MAX_PATH];
    HANDLE lock;
} Stage;
typedef struct {
    const WCHAR *name;
    volatile LONG cancelled, percent, verifying;
    HANDLE thread;
    Outcome result;
    DWORD detail;
} Transfer;
typedef struct {
    Detection (*detect)(void);
    BOOL (*confirm)(void);
    Outcome (*download)(const WCHAR *path);
    Outcome (*install)(const WCHAR *path,DWORD *exitCode);
} RuntimeOps;

static Detection classify(LSTATUS code,DWORD release) {
    if(code==ERROR_FILE_NOT_FOUND || code==ERROR_PATH_NOT_FOUND)return NOT_FOUND;
    if(code!=ERROR_SUCCESS)return UNREADABLE;
    // 528040 is the minimum Release value across all Framework 4.8 builds.
    return release>=528040 ? PRESENT : NOT_FOUND;
}
static Detection detectRuntime(void) {
    const WCHAR key[]=L"SOFTWARE\\Microsoft\\NET Framework Setup\\NDP\\v4\\Full";
    DWORD version=0, bytes=sizeof version;
    LSTATUS rc=RegGetValueW(HKEY_LOCAL_MACHINE,key,L"Release",
        RRF_RT_REG_DWORD|RRF_SUBKEY_WOW6464KEY,NULL,&version,&bytes);
    return classify(rc,version);
}
static Outcome installed(DWORD code,Detection state) {
    switch(code) {
        case 1641: case 3010: return REBOOT;
        case 1602: case ERROR_CANCELLED: return CANCELLED;
        case 5100: return UNSUPPORTED;
        case 1618: return BUSY;
        default: break;
    }
    if(code!=0)return FAILED;
    return state==PRESENT ? READY : UNCONFIRMED;
}
static Outcome ensureRuntime(const RuntimeOps *ops,const WCHAR *package,DWORD *detail) {
    *detail=0;
    Detection state=ops->detect();
    if(state==PRESENT)return READY;
    if(state!=NOT_FOUND)return UNCONFIRMED;
    if(!ops->confirm())return CANCELLED;
    state=ops->detect();
    if(state!=NOT_FOUND)return state==PRESENT?READY:UNCONFIRMED;
    Outcome result=ops->download(package);
    if(result!=READY)return result;
    // A second installer or Windows Update might have completed in the meantime.
    state=ops->detect();
    if(state!=NOT_FOUND)return state==PRESENT?READY:UNCONFIRMED;
    DWORD code=0;
    result=ops->install(package,&code);
    *detail=code;
    if(result!=READY)return result;
    return installed(code,ops->detect());
}

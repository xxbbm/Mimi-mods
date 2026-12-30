/* The two Lua entry points only publish an edge. All playback state, including
   COM interfaces, belongs to a single native worker. No Lua or UE API is used. */
#define WIN32_LEAN_AND_MEAN
#define COBJMACROS
#define INITGUID
#define _WIN32_WINNT 0x0a00
#include <windows.h>
#include <stdint.h>
#include <string.h>
#include <wchar.h>
#ifndef AUDIO_STUB
#include <objbase.h>
#include <mmdeviceapi.h>
#include <audioclient.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mfreadwrite.h>
#endif

typedef struct lua_State lua_State;
static SRWLOCK gate = SRWLOCK_INIT;
static HANDLE wake;
/* Every change increments the generation. Odd means play and even means stop.
   Keep an ended request latched until the next stop. A duplicate cannot loop it. */
static volatile LONG64 generation;
static LONG64 requested(void) { return InterlockedCompareExchange64(&generation, 0, 0); }
static BOOL current(LONG64 ticket) { return requested() == ticket; }

/* Use the loaded module's own directory, independent of the process CWD.
   The worker owns the returned buffer. Only local DOS drive paths are used. */
static WCHAR *track_path(HMODULE module)
{
    static const WCHAR leaf[] = L"last.mp3";
    const DWORD cap = 32768;
    WCHAR *path = HeapAlloc(GetProcessHeap(), 0, (cap+4)*sizeof(WCHAR));
    if (!path) return NULL;
    DWORD count = GetModuleFileNameW(module, path+4, cap);
    if (count < 4 || count >= cap) goto fail;
    if (path[4] == L'\\' && path[5] == L'\\' && path[6] == L'?' && path[7] == L'\\') {
        memmove(path, path+4, count*sizeof(WCHAR));
    } else {
        memcpy(path, L"\\\\?\\", 4*sizeof(WCHAR));
        count += 4;
    }
    if (count < 8 || path[5] != L':' || path[6] != L'\\') goto fail;
    WCHAR root[] = { path[4], L':', L'\\', 0 };
    UINT type = GetDriveTypeW(root);
    if (type != DRIVE_FIXED && type != DRIVE_REMOVABLE && type != DRIVE_RAMDISK) goto fail;
    while (count && path[count-1] != L'\\') --count;
    if (count < 7 || count + ARRAYSIZE(leaf) > cap) goto fail;
    memcpy(path+count, leaf, sizeof(leaf));
    return path;
fail:
    HeapFree(GetProcessHeap(), 0, path);
    return NULL;
}

#ifdef AUDIO_STUB
/* Offline tests never initialize COM, decode media, or open an audio device. */
enum { ENTERED, STARTED, STOPPED, ACTIVE, OVERLAP, FINISHED, PATH_OK, NCOUNTERS };
static volatile LONG counters[NCOUNTERS];
static volatile LONG open_delay, lifetime;
__declspec(dllexport) LONG qaRead(unsigned index)
{
    if (index < NCOUNTERS) return InterlockedCompareExchange(counters+index, 0, 0);
    AcquireSRWLockShared(&gate);
    LONG idle = !wake;
    ReleaseSRWLockShared(&gate);
    return idle;
}
__declspec(dllexport) void qaTiming(LONG delay, LONG length)
{
    InterlockedExchange(&open_delay, delay);
    InterlockedExchange(&lifetime, length);
}
static void run_session(const WCHAR *path, LONG64 ticket, HANDLE event)
{
    size_t n = wcslen(path);
    if (n > 260 && wcsstr(path, L"\x6D4B\x8BD5") && wcscmp(path+n-9, L"\\last.mp3") == 0)
        InterlockedIncrement(&counters[PATH_OK]);
    LONG delay = InterlockedCompareExchange(&open_delay, 0, 0);
    LONG length = InterlockedCompareExchange(&lifetime, 0, 0);
    InterlockedIncrement(&counters[ENTERED]);
    if (delay > 0) Sleep((DWORD)delay);
    if (!current(ticket)) return;
    if (InterlockedIncrement(&counters[ACTIVE]) != 1) InterlockedIncrement(&counters[OVERLAP]);
    InterlockedIncrement(&counters[STARTED]);
    ULONGLONG end = GetTickCount64() + (DWORD)length;
    while (current(ticket) && GetTickCount64() < end) WaitForSingleObject(event, 8);
    InterlockedDecrement(&counters[ACTIVE]);
    InterlockedIncrement(&counters[current(ticket) ? FINISHED : STOPPED]);
}
#else
/* The media DLLs are optional on some Windows editions. Resolve only fixed
   system libraries here, on the worker, after opening the local track. */
struct Media {
    HMODULE plat, reader, shell;
    HRESULT (WINAPI *startup)(ULONG, DWORD);
    HRESULT (WINAPI *shutdown)(void);
    HRESULT (WINAPI *stream)(IStream *, IMFByteStream **);
    HRESULT (WINAPI *type)(IMFMediaType **);
    HRESULT (WINAPI *format)(IMFMediaType *, WAVEFORMATEX **, UINT32 *, UINT32);
    HRESULT (WINAPI *source)(IMFByteStream *, IMFAttributes *, IMFSourceReader **);
    IStream *(WINAPI *memory)(const BYTE *, UINT);
};
static BOOL load_media(struct Media *m)
{
    m->plat = LoadLibraryExW(L"mfplat.dll", NULL, LOAD_LIBRARY_SEARCH_SYSTEM32);
    m->reader = LoadLibraryExW(L"mfreadwrite.dll", NULL, LOAD_LIBRARY_SEARCH_SYSTEM32);
    m->shell = LoadLibraryExW(L"shlwapi.dll", NULL, LOAD_LIBRARY_SEARCH_SYSTEM32);
    if (!m->plat || !m->reader || !m->shell) return FALSE;
#define BIND(field, lib, name) do { \
    m->field = (void *)GetProcAddress(m->lib, name); if (!m->field) return FALSE; \
} while (0)
    BIND(startup, plat, "MFStartup");
    BIND(shutdown, plat, "MFShutdown");
    BIND(stream, plat, "MFCreateMFByteStreamOnStream");
    BIND(type, plat, "MFCreateMediaType");
    BIND(format, plat, "MFCreateWaveFormatExFromMFMediaType");
    BIND(source, reader, "MFCreateSourceReaderFromByteStream");
    BIND(memory, shell, "SHCreateMemStream");
#undef BIND
    return TRUE;
}

/* Use a memory stream so the Windows decoder does not need to understand
   long filenames or perform a second path lookup. Never resolve a URL. */
static BYTE *read_track(const WCHAR *path, LONG64 ticket, DWORD *length)
{
    HANDLE file = CreateFileW(path, GENERIC_READ, FILE_SHARE_READ, NULL, OPEN_EXISTING,
                              FILE_FLAG_OPEN_REPARSE_POINT | FILE_FLAG_SEQUENTIAL_SCAN, NULL);
    if (file == INVALID_HANDLE_VALUE) return NULL;
    BYTE *data = NULL;
    BY_HANDLE_FILE_INFORMATION info;
    if (GetFileType(file) != FILE_TYPE_DISK || !GetFileInformationByHandle(file, &info) ||
        (info.dwFileAttributes & (FILE_ATTRIBUTE_REPARSE_POINT | FILE_ATTRIBUTE_DIRECTORY)) ||
        info.nFileSizeHigh || info.nFileSizeLow < 4 || info.nFileSizeLow > 32*1024*1024) goto done;
    *length = info.nFileSizeLow;
    data = HeapAlloc(GetProcessHeap(), 0, *length);
    if (!data) goto done;
    for (DWORD pos = 0; pos < *length;) {
        DWORD n = 0, want = *length - pos;
        if (want > 65536) want = 65536;
        if (!current(ticket) || !ReadFile(file, data+pos, want, &n, NULL) || !n) {
            HeapFree(GetProcessHeap(), 0, data);
            data = NULL;
            break;
        }
        pos += n;
    }
done:
    CloseHandle(file);
    return data;
}

#define DROP(ptr) do { if (ptr) { (ptr)->lpVtbl->Release(ptr); (ptr) = NULL; } } while (0)
/* WASAPI copies each packet into a system-owned buffer. No driver callback
   points into this DLL. Check for cancellation before starting and while full. */
static void render(IMFSourceReader *reader, WAVEFORMATEX *fmt, LONG64 ticket, HANDLE event)
{
    IMMDeviceEnumerator *enumerator = NULL;
    IMMDevice *device = NULL;
    IAudioClient *client = NULL;
    IAudioRenderClient *sink = NULL;
    IMFSample *sample = NULL;
    IMFMediaBuffer *buf = NULL;
    BYTE *locked = NULL;
    BOOL started = FALSE;
    UINT32 capacity = 0, empty = 0, queued = 0;
    DWORD flags = AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM | AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY;
    if (!current(ticket) ||
        FAILED(CoCreateInstance(&CLSID_MMDeviceEnumerator, NULL, CLSCTX_INPROC_SERVER,
                                &IID_IMMDeviceEnumerator, (void **)&enumerator)) ||
        FAILED(IMMDeviceEnumerator_GetDefaultAudioEndpoint(enumerator, eRender, eConsole, &device)) ||
        FAILED(IMMDevice_Activate(device, &IID_IAudioClient, CLSCTX_INPROC_SERVER, NULL, (void **)&client)) ||
        !current(ticket) ||
        FAILED(IAudioClient_Initialize(client, AUDCLNT_SHAREMODE_SHARED, flags, 1000000, 0, fmt, NULL)) ||
        FAILED(IAudioClient_GetBufferSize(client, &capacity)) || !capacity ||
        FAILED(IAudioClient_GetService(client, &IID_IAudioRenderClient, (void **)&sink))) goto done;
    ULONGLONG progress = GetTickCount64();
    while (current(ticket)) {
        DWORD status = 0;
        if (FAILED(IMFSourceReader_ReadSample(reader, MF_SOURCE_READER_FIRST_AUDIO_STREAM,
                                              0, NULL, &status, NULL, &sample)) ||
            (status & (MF_SOURCE_READERF_ERROR | MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED))) goto done;
        if (sample) {
            DWORD bytes = 0;
            empty = 0;
            if (FAILED(IMFSample_ConvertToContiguousBuffer(sample, &buf)) ||
                FAILED(IMFMediaBuffer_Lock(buf, &locked, NULL, &bytes)) ||
                !locked || bytes % fmt->nBlockAlign) goto done;
            for (DWORD pos = 0; pos < bytes;) {
                UINT32 used = 0;
                if (!current(ticket) || FAILED(IAudioClient_GetCurrentPadding(client, &used)) ||
                    used > capacity) goto done;
                if (used == capacity) {
                    if (GetTickCount64()-progress > 2500) goto done;
                    WaitForSingleObject(event, 8);
                    continue;
                }
                UINT32 count = (bytes - pos) / fmt->nBlockAlign;
                if (count > capacity - used) count = capacity - used;
                BYTE *dst = NULL;
                if (FAILED(IAudioRenderClient_GetBuffer(sink, count, &dst))) goto done;
                DWORD size = count * fmt->nBlockAlign;
                memcpy(dst, locked+pos, size);
                if (FAILED(IAudioRenderClient_ReleaseBuffer(sink, count, 0))) goto done;
                pos += size;
                progress = GetTickCount64();
                if (!started) {
                    queued += count;
                    if (queued >= (capacity+1)/2) {
                        if (!current(ticket) || FAILED(IAudioClient_Start(client))) goto done;
                        started = TRUE;
                    }
                }
            }
            IMFMediaBuffer_Unlock(buf);
            locked = NULL;
            DROP(buf);
            DROP(sample);
        } else if (++empty > 128) goto done;
        if (status & MF_SOURCE_READERF_ENDOFSTREAM) break;
    }
    if (!started && queued && current(ticket) && SUCCEEDED(IAudioClient_Start(client))) started = TRUE;
    progress = GetTickCount64();
    while (started && current(ticket) && GetTickCount64()-progress < 2500) {
        UINT32 used = 0;
        if (FAILED(IAudioClient_GetCurrentPadding(client, &used)) || !used) break;
        WaitForSingleObject(event, 8);
    }
done:
    if (started) {
        IAudioClient_Stop(client);
        IAudioClient_Reset(client);
    }
    if (locked) IMFMediaBuffer_Unlock(buf);
    DROP(buf); DROP(sample); DROP(sink); DROP(client); DROP(device); DROP(enumerator);
}

static void describe_stream(IMFByteStream *source)
{
    IMFAttributes *attr = NULL;
    if (SUCCEEDED(IMFByteStream_QueryInterface(source, &IID_IMFAttributes, (void **)&attr))) {
        /* Fixed format hints for memory streams. No user-controlled filenames. */
        static const GUID origin = {0xfc358288,0x3cb6,0x460c,{0xa4,0x24,0xb6,0x68,0x12,0x60,0x37,0x5a}};
        static const GUID content = {0xfc358289,0x3cb6,0x460c,{0xa4,0x24,0xb6,0x68,0x12,0x60,0x37,0x5a}};
        IMFAttributes_SetString(attr, &origin, L"last.mp3");
        IMFAttributes_SetString(attr, &content, L"audio/mpeg");
        DROP(attr);
    }
}

static void run_session(const WCHAR *path, LONG64 ticket, HANDLE event)
{
    DWORD length = 0;
    BYTE *bytes = read_track(path, ticket, &length);
    if (!bytes) return;
    struct Media m = {0};
    IStream *stream = NULL;
    IMFByteStream *source = NULL;
    IMFSourceReader *reader = NULL;
    IMFMediaType *pcm = NULL, *actual = NULL;
    WAVEFORMATEX *fmt = NULL;
    UINT32 size = 0;
    BOOL com = FALSE, mf = FALSE;
    if (!current(ticket) || FAILED(CoInitializeEx(NULL, COINIT_MULTITHREADED))) goto done;
    com = TRUE;
    if (!load_media(&m) || !current(ticket) || FAILED(m.startup(MF_VERSION, MFSTARTUP_NOSOCKET))) goto done;
    mf = TRUE;
    stream = m.memory(bytes, length);
    if (!stream || FAILED(m.stream(stream, &source)) || !current(ticket)) goto done;
    describe_stream(source);
    if (FAILED(m.source(source, NULL, &reader)) || !current(ticket) ||
        FAILED(IMFSourceReader_SetStreamSelection(reader, MF_SOURCE_READER_ALL_STREAMS, FALSE)) ||
        FAILED(IMFSourceReader_SetStreamSelection(reader, MF_SOURCE_READER_FIRST_AUDIO_STREAM, TRUE)) ||
        FAILED(m.type(&pcm)) ||
        FAILED(IMFMediaType_SetGUID(pcm, &MF_MT_MAJOR_TYPE, &MFMediaType_Audio)) ||
        FAILED(IMFMediaType_SetGUID(pcm, &MF_MT_SUBTYPE, &MFAudioFormat_PCM)) ||
        FAILED(IMFSourceReader_SetCurrentMediaType(reader, MF_SOURCE_READER_FIRST_AUDIO_STREAM, NULL, pcm)) ||
        FAILED(IMFSourceReader_GetCurrentMediaType(reader, MF_SOURCE_READER_FIRST_AUDIO_STREAM, &actual)) ||
        FAILED(m.format(actual, &fmt, &size, 0)) || !fmt || size < sizeof(*fmt) ||
        !fmt->nBlockAlign || !fmt->nChannels || !fmt->nSamplesPerSec) goto done;
    render(reader, fmt, ticket, event);
done:
    if (fmt) CoTaskMemFree(fmt);
    DROP(actual); DROP(pcm); DROP(reader); DROP(source); DROP(stream);
    if (mf) m.shutdown();
    if (com) CoUninitialize();
    if (m.shell) FreeLibrary(m.shell);
    if (m.reader) FreeLibrary(m.reader);
    if (m.plat) FreeLibrary(m.plat);
    HeapFree(GetProcessHeap(), 0, bytes);
}
#endif

static DWORD WINAPI worker(void *arg)
{
    HMODULE module = (HMODULE)arg;
    WCHAR *path = track_path(module);
    AcquireSRWLockExclusive(&gate);
    HANDLE event = wake;
    LONG64 ticket = requested();
    while (path && (ticket & 1)) {
        ReleaseSRWLockExclusive(&gate);
        run_session(path, ticket, event);
        AcquireSRWLockExclusive(&gate);
        LONG64 latest = requested();
        if (latest == ticket) break;
        ticket = latest;
    }
    wake = NULL;
    ReleaseSRWLockExclusive(&gate);
    if (path) HeapFree(GetProcessHeap(), 0, path);
    CloseHandle(event);
    FreeLibraryAndExitThread(module, 0);
}

static void request_audio(BOOL play)
{
    HMODULE undo = NULL;
    AcquireSRWLockExclusive(&gate);
    if ((requested() & 1) != play) {
        InterlockedIncrement64(&generation);
        if (wake) {
            SetEvent(wake);
        } else if (play) {
            /* Keep our own module reference until the worker exits, even if
               the Lua module releases its last handle during a level load. */
            HMODULE module = NULL;
            if (GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS, (LPCWSTR)&generation, &module)) {
                wake = CreateEventW(NULL, FALSE, FALSE, NULL);
                HANDLE thread = wake ? CreateThread(NULL, 0, worker, module, 0, NULL) : NULL;
                if (thread) CloseHandle(thread);
                else {
                    if (wake) CloseHandle(wake);
                    wake = NULL;
                    undo = module;
                }
            }
            if (!wake) InterlockedIncrement64(&generation);
        }
    }
    ReleaseSRWLockExclusive(&gate);
    if (undo) FreeLibrary(undo);
}
__declspec(dllexport) int playSong(lua_State *unused)
{
    (void)unused;
    request_audio(TRUE);
    return 0;
}
__declspec(dllexport) int stopSong(lua_State *unused)
{
    (void)unused;
    request_audio(FALSE);
    return 0;
}

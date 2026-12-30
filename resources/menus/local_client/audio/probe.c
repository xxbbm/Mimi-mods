/* Test host. No playback files or external DLLs beyond our own builds. */
#define WIN32_LEAN_AND_MEAN
#define _WIN32_WINNT 0x0a00
#include <windows.h>
#include <stdio.h>
#include <stdlib.h>
#include <wchar.h>
enum { ENTERED, STARTED, STOPPED, ACTIVE, OVERLAP, FINISHED, PATH_OK, IDLE };
typedef int (*Action)(void *);
typedef LONG (*ReadCounter)(unsigned);
typedef void (*Timing)(LONG,LONG);
static Action play, stop;
static ReadCounter counter;
static Timing configure;
static LARGE_INTEGER hz;
static HANDLE go;
static LONG count;
static double times[65536];
#define CHECK(cond) do { if (!(cond)) { \
    fprintf(stderr, "FAIL at %d: %s (Win32=%lu)\n", __LINE__, #cond, GetLastError()); \
    ExitProcess(1); } } while(0)
static LONGLONG stamp(void)
{
    LARGE_INTEGER now;
    QueryPerformanceCounter(&now);
    return now.QuadPart;
}
static double elapsed(LONGLONG start)
{
    return (double)(stamp() - start) * 1000.0 / hz.QuadPart;
}
static double invoke(Action action)
{
    LONGLONG start = stamp();
    int returned = action(NULL);
    double latency = elapsed(start);
    CHECK(returned == 0);
    LONG pos = InterlockedIncrement(&count)-1;
    CHECK((unsigned)pos < ARRAYSIZE(times));
    times[pos] = latency;
    return latency;
}
static HMODULE acquire(const WCHAR *path, BOOL stub)
{
    HMODULE m = LoadLibraryExW(path, NULL, LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32);
    CHECK(m != NULL);
    play = (void *)GetProcAddress(m, "playSong");
    stop = (void *)GetProcAddress(m, "stopSong");
    counter = (void *)GetProcAddress(m, "qaRead");
    configure = (void *)GetProcAddress(m, "qaTiming");
    CHECK(play && stop);
    CHECK(stub ? (counter && configure) : (!counter && !configure));
    return m;
}
static void until(unsigned id, LONG val, DWORD timeout)
{
    LONGLONG start = stamp();
    while (counter(id) != val) {
        if (elapsed(start) > timeout) {
            fprintf(stderr, "counter %u = %ld, expected %ld\n", id, counter(id), val);
            ExitProcess(1);
        }
        Sleep(1);
    }
}
static void drop(HMODULE module, const WCHAR *path)
{
    CHECK(FreeLibrary(module));
    LONGLONG start = stamp();
    while (GetModuleHandleW(path)) {
        CHECK(elapsed(start) < 3000);
        Sleep(1);
    }
}
static DWORD WINAPI hammer(void *index)
{
    CHECK(WaitForSingleObject(go, 3000) == WAIT_OBJECT_0);
    unsigned x = 1 + (unsigned)(ULONG_PTR)index;
    for (unsigned i = 0; i < 6000; ++i) {
        x = 1664525u*x + 1013904223u;
        invoke((x & 0x80000000u) ? play : stop);
    }
    return 0;
}
static int compare(const void *a, const void *b)
{
    double x = *(const double *)a, y = *(const double *)b;
    return (x>y) - (x<y);
}
static void stats(void)
{
    qsort(times, count, sizeof(double), compare);
    printf("calls=%ld p50=%.6fms p99=%.6fms max=%.6fms\n",
           count, times[count/2], times[count*99/100], times[count-1]);
    CHECK(times[count-1] < 100.0);
}
int wmain(int argc, WCHAR **argv)
{
    CHECK(argc == 3 && QueryPerformanceFrequency(&hz));
    const WCHAR *path = argv[1];
    BOOL real = wcscmp(argv[2], L"release") == 0;
    HMODULE module = acquire(path, !real);
    CHECK(GetModuleHandleW(path) == module);
    if (real) {
        /* The caller also checks for an empty directory. Never play a song. */
        WCHAR filename[32768];
        CHECK(wcslen(path)+10 < ARRAYSIZE(filename));
        wcscpy(filename, path);
        WCHAR *leaf = wcsrchr(filename, L'\\');
        CHECK(leaf != NULL && wcscmp(leaf+1, L"ETBLastAudio.dll") == 0);
        wcscpy(leaf+1, L"last.mp3");
        CHECK(GetFileAttributesW(filename) == INVALID_FILE_ATTRIBUTES && GetLastError() == ERROR_FILE_NOT_FOUND);
        invoke(stop);
        invoke(play);
        Sleep(75);
        invoke(play);
        invoke(stop);
        drop(module, path);
        printf("release: no QA exports, no adjacent song, call and unload passed\n");
        stats();
        return 0;
    }
    if (wcscmp(argv[2], L"exit") == 0) {
        configure(0, 8000);
        invoke(play);
        until(ACTIVE, 1, 1000);
        printf("returning from main with active 8s stub\n");
        return 0;
    }
    CHECK(wcscmp(argv[2], L"stub") == 0);
    configure(454, 3000);
    double first = invoke(play);
    until(ENTERED, 1, 2000);
    for (unsigned i=0; i<30; ++i) invoke(play);
    double cancelled = invoke(stop);
    for (unsigned i=0; i<30; ++i) invoke(stop);
    CHECK(counter(IDLE) == 0);
    until(IDLE, 1, 2000);
    CHECK(counter(ENTERED) == 1 && counter(STARTED) == 0 && counter(PATH_OK) == 1);
    printf("454ms startup cancelled: play=%.6fms stop=%.6fms started=0 path=%zu UTF-16 units\n",
           first, cancelled, wcslen(path));
    configure(109, 3000);
    invoke(play);
    until(ENTERED, 2, 1000);
    invoke(stop);
    invoke(play);
    until(STARTED, 1, 2000);
    CHECK(counter(ENTERED) == 3 && counter(ACTIVE) == 1);
    for (unsigned i=0; i<100; ++i) invoke(play);
    LONGLONG t = stamp();
    double direct = invoke(stop);
    until(STOPPED, 1, 1500);
    double wake = elapsed(t);
    CHECK(wake < 100 && counter(STARTED) == 1);
    until(IDLE, 1, 1500);
    printf("109ms startup play/stop/play: one start, stop=%.6fms observed=%.3fms\n", direct, wake);
    configure(0, 25);
    invoke(play);
    until(FINISHED, 1, 1000);
    until(IDLE, 1, 1500);
    for (unsigned i=0; i<40; ++i) invoke(play);
    Sleep(50);
    CHECK(counter(STARTED) == 2 && counter(ENTERED) == 4 && counter(FINISHED) == 1);
    invoke(stop);
    printf("natural end: no replay until next stop/play\n");
    configure(17, 5000);
    HANDLE clients[8];
    go = CreateEventW(NULL, TRUE, FALSE, NULL);
    CHECK(go);
    for (unsigned i=0; i<ARRAYSIZE(clients); ++i) {
        clients[i] = CreateThread(NULL, 0, hammer, (void *)(ULONG_PTR)i, 0, NULL);
        CHECK(clients[i]);
    }
    CHECK(SetEvent(go));
    CHECK(WaitForMultipleObjects(ARRAYSIZE(clients), clients, TRUE, 12000) == WAIT_OBJECT_0);
    for (unsigned i=0; i<ARRAYSIZE(clients); ++i) CloseHandle(clients[i]);
    CloseHandle(go);
    invoke(stop);
    invoke(play);
    until(ACTIVE, 1, 2500);
    Sleep(65);
    CHECK(counter(ACTIVE) == 1 && counter(OVERLAP) == 0);
    invoke(stop);
    until(IDLE, 1, 2500);
    CHECK(counter(ACTIVE) == 0 && counter(PATH_OK) == counter(ENTERED));
    printf("8 threads x 6000 requests: latest state wins, overlap=0\n");
    configure(50, 70);
    LONG next = counter(ENTERED)+1;
    invoke(play);
    until(ENTERED, next, 1000);
    t = stamp();
    drop(module, path);
    double held = elapsed(t);
    CHECK(held > 40);
    for (int i=0; i<24; ++i) {
        module = acquire(path, TRUE);
        configure(1, 4500);
        invoke(play);
        if (i%2 == 0) until(STARTED, 1, 1000);
        invoke(stop);
        drop(module, path);
    }
    printf("FreeLibrary during open: held %.2fms, 24 unload cycles passed\n", held);
    stats();
    return 0;
}

/* In-memory capability check only. Never opens a file, audio endpoint or song. */
#include "ETBLastAudio.c"
#include <stdio.h>
#define VERIFY(expr) do { \
    HRESULT hr = (expr); \
    if (FAILED(hr)) { fprintf(stderr, "service failed at %d: %s 0x%08lx\n", __LINE__, #expr, (unsigned long)hr); return 1; } \
} while (0)
int main(void)
{
    struct Media m = {0};
    VERIFY(CoInitializeEx(NULL, COINIT_MULTITHREADED));
    if (!load_media(&m)) { fprintf(stderr, "missing Windows media API\n"); return 1; }
    VERIFY(m.startup(MF_VERSION, MFSTARTUP_NOSOCKET));
    IStream *stream = m.memory(NULL, 0);
    if (!stream) return 1;
    IMFByteStream *source = NULL;
    VERIFY(m.stream(stream, &source));
    describe_stream(source);
    IMFAttributes *attr = NULL;
    VERIFY(IMFByteStream_QueryInterface(source, &IID_IMFAttributes, (void **)&attr));
    WCHAR name[64] = {0}, content[64] = {0};
    VERIFY(IMFAttributes_GetString(attr,&MF_BYTESTREAM_ORIGIN_NAME,name,ARRAYSIZE(name),NULL));
    VERIFY(IMFAttributes_GetString(attr,&MF_BYTESTREAM_CONTENT_TYPE,content,ARRAYSIZE(content),NULL));
    if (wcscmp(name,L"last.mp3") || wcscmp(content,L"audio/mpeg")) return 1;
    IMFMediaType *pcm = NULL;
    VERIFY(m.type(&pcm));
    VERIFY(IMFMediaType_SetGUID(pcm, &MF_MT_MAJOR_TYPE, &MFMediaType_Audio));
    VERIFY(IMFMediaType_SetGUID(pcm, &MF_MT_SUBTYPE, &MFAudioFormat_PCM));
    VERIFY(IMFMediaType_SetUINT32(pcm, &MF_MT_AUDIO_NUM_CHANNELS, 2));
    VERIFY(IMFMediaType_SetUINT32(pcm, &MF_MT_AUDIO_BITS_PER_SAMPLE, 16));
    VERIFY(IMFMediaType_SetUINT32(pcm, &MF_MT_AUDIO_BLOCK_ALIGNMENT, 4));
    VERIFY(IMFMediaType_SetUINT32(pcm, &MF_MT_AUDIO_SAMPLES_PER_SECOND, 44100));
    VERIFY(IMFMediaType_SetUINT32(pcm, &MF_MT_AUDIO_AVG_BYTES_PER_SECOND, 176400));
    WAVEFORMATEX *fmt = NULL;
    UINT32 size = 0;
    VERIFY(m.format(pcm, &fmt, &size, 0));
    if (!fmt || size < sizeof(*fmt) || fmt->nBlockAlign != 4) return 1;
    CoTaskMemFree(fmt);
    DROP(pcm); DROP(attr); DROP(source); DROP(stream);
    VERIFY(m.shutdown());
    CoUninitialize();
    FreeLibrary(m.shell); FreeLibrary(m.reader); FreeLibrary(m.plat);
    puts("Media Foundation: system functions, empty memory stream, MIME and PCM metadata OK. No device or audio.");
    return 0;
}

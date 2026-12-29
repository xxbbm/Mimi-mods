#include "Microsoft.h"
#include "Messages.h"
#include <stdio.h>
#include <stdlib.h>

// Test only. No branch launches Microsoft Setup, requests elevation, or changes
// Windows features. The optional network test downloads the signed package only.
static int checks;
#define REQUIRE(x) do { if(!(x)){fprintf(stderr,"Failed at %d: %s\n",__LINE__,#x);exit(1);} ++checks; }while(0)
static Detection before,after;
static int reads,asked,fetches,launched,becomesReady;
static DWORD exitStatus;
static Outcome fetched,launchedResult;
static BOOL permit;

static Detection detect(void){
    ++reads;
    return reads>=becomesReady?after:before;
}
static BOOL prompt(void){++asked;return permit;}
static Outcome get(const WCHAR *path){
    REQUIRE(!wcscmp(path,L"test") && asked==1 && permit);
    ++fetches;
    return fetched;
}
static Outcome install(const WCHAR *path,DWORD *status){
    REQUIRE(!wcscmp(path,L"test") && fetches==1 && fetched==READY);
    ++launched;
    *status=exitStatus;
    return launchedResult;
}
static void reset(void){
    before=NOT_FOUND;after=PRESENT;reads=asked=fetches=launched=0;
    becomesReady=4;exitStatus=0;fetched=launchedResult=READY;permit=TRUE;
}
static void run(Outcome expected,int questions,int downloads,int starts){
    RuntimeOps ops={detect,prompt,get,install};
    DWORD detail;
    REQUIRE(ensureRuntime(&ops,L"test",&detail)==expected);
    REQUIRE(asked==questions && fetches==downloads && launched==starts);
    REQUIRE(detail==(starts?exitStatus:0));
}
static void stateTests(void) {
    REQUIRE(classify(ERROR_FILE_NOT_FOUND,0)==NOT_FOUND);
    REQUIRE(classify(ERROR_PATH_NOT_FOUND,0)==NOT_FOUND);
    REQUIRE(classify(ERROR_ACCESS_DENIED,0)==UNREADABLE);
    REQUIRE(classify(ERROR_UNSUPPORTED_TYPE,0)==UNREADABLE);
    REQUIRE(classify(0,461814)==NOT_FOUND && classify(0,528039)==NOT_FOUND);
    const DWORD versions[]={528040,528049,528372,533320,533509,600000};
    for(int i=0;i<6;i++){
        reset();before=classify(0,versions[i]);run(READY,0,0,0);
    }
    reset();before=UNREADABLE;run(UNCONFIRMED,0,0,0);
    reset();permit=FALSE;run(CANCELLED,1,0,0);
    reset();becomesReady=2;run(READY,1,0,0);
    reset();becomesReady=3;run(READY,1,1,0);
    reset();becomesReady=3;after=UNREADABLE;run(UNCONFIRMED,1,1,0);
    const Outcome cases[]={TRANSPORT,UNTRUSTED,CORRUPT,CANCELLED,STORAGE};
    for(int i=0;i<5;i++){reset();fetched=cases[i];run(cases[i],1,1,0);}
    reset();run(READY,1,1,1);
    reset();after=NOT_FOUND;run(UNCONFIRMED,1,1,1);
    reset();after=UNREADABLE;run(UNCONFIRMED,1,1,1);
    reset();launchedResult=CANCELLED;run(CANCELLED,1,1,1);
    reset();launchedResult=START_ERROR;run(START_ERROR,1,1,1);
    const DWORD codes[]={1641,3010,1602,ERROR_CANCELLED,5100,1603,1618,999};
    const Outcome outcomes[]={REBOOT,REBOOT,CANCELLED,CANCELLED,UNSUPPORTED,FAILED,BUSY,FAILED};
    for(int i=0;i<8;i++){reset();exitStatus=codes[i];run(outcomes[i],1,1,1);}
    for(locale=0;locale<3;locale++){
        for(int r=REBOOT;r<=START_ERROR;r++)REQUIRE(wcslen(reason((Outcome)r))>6);
    }
    puts("PASS missing, older, 4.8/4.8.1, unknown, updates, consent, cancellation, offline, reboot and failure messages");
}
static void packageTests(void) {
    Stage s={0};
    REQUIRE(prepare(&s));
    Transfer t={.name=s.package,.cancelled=1};
    REQUIRE(fetchRuntime(&t)==CANCELLED && GetFileAttributesW(s.package)==INVALID_FILE_ATTRIBUTES);
    HANDLE out=CreateFileW(s.package,GENERIC_WRITE,0,NULL,CREATE_NEW,FILE_ATTRIBUTE_NORMAL,NULL);
    REQUIRE(out!=INVALID_HANDLE_VALUE);
    CloseHandle(out);
    HANDLE hold=NULL;
    REQUIRE(verifyRuntime(s.package,&hold)==CORRUPT && !hold);
    out=CreateFileW(s.package,GENERIC_WRITE,0,NULL,OPEN_EXISTING,FILE_ATTRIBUTE_NORMAL,NULL);
    REQUIRE(out!=INVALID_HANDLE_VALUE);
    REQUIRE(SetFilePointer(out,packageSize,NULL,FILE_BEGIN)==packageSize && SetEndOfFile(out));
    CloseHandle(out);
    REQUIRE(verifyRuntime(s.package,&hold)==CORRUPT && !hold);
    REQUIRE(!signedPackage(s.package,NULL));
    discard(&s);
    REQUIRE(GetFileAttributesW(s.folder)==INVALID_FILE_ATTRIBUTES);
    puts("PASS rejected truncated, wrong-content and unsigned files; private temporary files cleaned");
}
static void downloadCheck(void) {
    Stage stage={0};
    REQUIRE(prepare(&stage));
    Transfer t={.name=stage.package};
    HANDLE h=NULL;
    Outcome result=fetchRuntime(&t);
    if(result==READY)result=verifyRuntime(stage.package,&h);
    if(h)CloseHandle(h);
    discard(&stage);
    printf("Microsoft offline package: outcome=%d http=%lu progress=%ld\n",result,t.detail,t.percent);
    REQUIRE(result==READY && t.percent==100);
    REQUIRE(GetFileAttributesW(stage.folder)==INVALID_FILE_ATTRIBUTES);
    puts("PASS live Microsoft runtime, HTTPS, exact length, SHA-256, Authenticode and cleanup. Not executed.");
}
int wmain(int argc,WCHAR **argv) {
    if(argc==2 && !wcscmp(argv[1],L"--verify-download"))downloadCheck();
    else if(argc==1){stateTests();packageTests();}
    else return 1;
    printf("Prerequisite verification passed %d checks.\n",checks);
    return 0;
}

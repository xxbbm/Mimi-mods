"""Offline QA. Build-Travel.ps1 + Python with lupa (Lua 5.4). No game or network access."""
from pathlib import Path
from lupa.lua54 import LuaRuntime
import sys
root=Path(__file__).resolve().parents[1]
stage=root/'.cache/travel'
def vm():
    return LuaRuntime(register_eval=False,register_builtins=False)
def clip(src, left, right):
    start=src.index(left)
    return src[start:src.index(right,start)]
def run(src):
    return vm().execute(src, name='@T:/isolated/main.lua')
def module(name): return (stage/(name+'.lua')).read_text('utf-8-sig')
def original(name): return (Path(sys.argv[1])/name/'Scripts/main.lua').read_text('utf-8-sig')
common=(root/'resources/overlays/MimiTravel.lua').read_text('utf-8-sig')
for name in ['GaiaRifle','ETBGuide','MMSHost','MMSMusic','MMSRestart','QuietChat','FogNotice']:
    code=module(name)
    vm().compile(code)
    assert code.count(common.strip())==1,name
    assert 'require("MimiTravel")' not in code
    assert 'FindAllOf("UserWidget")' not in code
print("PASS 7 packaged modules, one guard per Lua state, no global UserWidget walks")
mock=r'''
local time,queries,stale,playing,stops=0,0,0,0,0
local post,pre,timers={}, {}, {}
local function emit(t) for _,f in ipairs(t) do f() end end
function RegisterLoadMapPreHook(f) pre[#pre+1]=f end
function RegisterLoadMapPostHook(f) post[#post+1]=f end
function LoopInGameThreadWithDelay(ms,f) timers[#timers+1]=f end
os.clock=function()return time end
local function tick(t)
 time=time+(t or .25)
 for _,f in ipairs(timers) do f() end
end
local seq=0
local function obj(t)
 seq=seq+1
 local x=t or {}
 x.id=seq
 function x:IsValid()
  if self.poison then stale=stale+1 error("read old object") end
  return not self.gone
 end
 function x:GetAddress()return self.id end
 function x:GetFName()return {ToString=function()return self.name or tostring(self.id) end} end
 function x:GetFullName()return "Actor."..(self.name or self.id) end
 function x:GetWorld()return self.world end
 function x:IsA()return true end
 function x:IsActorBeingDestroyed() return self.dying==true end
 return x
end
local w=obj{name="Level0",PersistentLevel=obj(),AuthorityGameMode=obj()}
local vp=obj{world=w}
local player=obj{world=w,bIsDead=false}
local mate=obj{world=w,bIsDead=false}
local self=obj{PlayerId=1,world=w,PawnPrivate=player}
local other=obj{PlayerId=2,world=w,PawnPrivate=mate}
local gs=obj{world=w,PlayerArray={self,other}}
w.GameState=gs
local pc=obj{PlayerState=self,Player=obj(),world=w,Pawn=player}
function pc:IsLocalPlayerController()return not self.foreign end
function pc:HasAuthority()return not self.client end
local stat=obj()
function stat:GetPlayerController(ctx,index) queries=queries+1 return pc end
local H={GetGameViewportClient=function()return vp end,GetGameplayStatics=function()return stat end}
local engine=obj{GameViewport=vp}
local function require(name) assert(name=="UEHelpers")return H end
function StaticFindObject(path)if path:find('GameplayStatics') then return stat end return obj() end
function FindFirstOf(name)return engine end
function print(_) end
package.loadlib=function(lib,name)
 if name=='playSong' then return function()playing=playing+1 end end
 if name=='stopSong' then return function()stops=stops+1 end end
 error('unexpected DLL request')
end
'''
guard="local Gate=(function()\n"+common+"\nend)()\n"
run(mock+guard+r'''
assert(Gate.view(H,false,true)==pc)
for i=1,30 do
 emit(pre)
 local limit=queries
 for j=1,90 do tick() assert(not Gate.view(H,false,false)) end
 assert(queries==limit)
 emit(post)
 assert(not Gate.view(H,false,false))
 tick(.46)
 assert(Gate.view(H,false,false)==pc)
end
pc.client=true
assert(not Gate.view(H,true,true) and Gate.view(H,false,false)==pc)
pc.client=false
for _,map in ipairs({"MainMenuMap","SplashScreenMap","TransitionLevel","Lobby","Level0"})do
 w.name=map w.PersistentLevel=obj()
 local before=queries
 assert(not Gate.view(H,false,false))
 tick(.46)
 assert((Gate.view(H,false,false)==pc)==(map=="Level0"))
 if map~="Level0" then assert(queries==before) end
 if map=="Lobby" then assert(Gate.view(H,true,true)==pc) end
end
w.GameState=nil assert(not Gate.view(H,true,true)) w.GameState=gs
pc.PlayerState=nil assert(not Gate.view(H,true,true)) pc.PlayerState=self
pc.foreign=true assert(not Gate.view(H,true,true)) pc.foreign=false
pc.world=obj() assert(not Gate.view(H,false,false)) pc.world=w
self.world=obj() assert(not Gate.view(H,false,false)) self.world=w
self.bIsInactive=true assert(not Gate.view(H,false,false)) self.bIsInactive=false
gs.world=obj() assert(not Gate.view(H,false,false)) gs.world=w
pc.Player=obj{gone=true} assert(not Gate.view(H,false,false)) pc.Player=obj()
pc.PlayerState=obj{world=w}
assert(not Gate.view(H,true,true)) tick(.16) assert(Gate.view(H,true,true))
assert(stale==0)
''')
print("PASS prolonged travel, missing notifications, local ownership, menu, lobby, member replacement")
music=module('MMSMusic')
case=r'''
assert(#timers==1)
tick() tick() tick()
local initial=queries
emit(pre)
for i=1,40 do tick()end
local warm=queries-initial
emit(post)
tick(.60)
return warm
'''
assert run(mock+music+'\n'+case)==0
run(mock+music+r'''
tick() tick() tick()
assert(playing==0)
mate.bIsDead=true tick() assert(playing==0)
tick() assert(playing==1)
for i=1,10 do tick() end
assert(playing==1)
mate.bIsDead=false tick() assert(stops==1)
gs.PlayerArray={self}
for i=1,20 do tick() end
assert(playing==1)
gs.PlayerArray={self,other}
tick() tick() tick()
mate.bIsDead=true tick() tick() assert(playing==2)
w.PersistentLevel=obj()
mate.poison=true
tick() assert(stops==2)
mate.poison=false
w.name="Lobby" w.PersistentLevel=obj()
for i=1,20 do tick()end
assert(stale==0 and playing==2)
''')
print("PASS local last-survivor audio, respawn, disconnect, travel, no false starts")
def peer_check(src):
    body=clip(src,' local function alive(p)',' local function take(id,data,t)')
    return run(mock+r'''
local S={world=w,id=player:GetAddress(),level=w:GetAddress()}
local function ok(x)return x and x:IsValid()end
local function inWorld(x)return ok(x) and x.world==w and not x.dying end
local Life={tag=function(x)return x:GetFName():ToString()end}
local Friend={dead=function(x)return x.bIsDead end}
'''+body+r'''
local rec={ps=other,ptr=other.id,id=2,name=Life.tag(other)}
assert(alive(rec)==mate)
gs.PlayerArray={self}
other.poison=true
pcall(alive,rec)
local before=stale
other.poison=false
local replacement=obj{PlayerId=other.PlayerId,world=w,PawnPrivate=mate,name="reconnected"}
replacement.id=other.id
gs.PlayerArray={self,replacement}
local acceptsReplacement=alive(rec)~=nil
return before,acceptsReplacement
''')
assert peer_check(module('GaiaRifle'))==(0,False)
print("PASS peer disconnect and reuse of address + PlayerId before next roster refresh")
run(mock+guard+clip(module('ETBGuide'),'local function rootsHere()', 'local function panel()').replace('local function rootsHere()',r'''
local S={world=w,worldId=w:GetAddress()}
local function valid(x)return x and x:IsValid()end
local localWidget,remoteWidget=obj{world=w},obj{world=obj()}
local lib=obj()
function lib:GetAllWidgetsOfClass(world,found,cls,top)
 assert(world==w and top)
 found[1]={get=function()return localWidget end}
 found[2]=remoteWidget
 found[3]=obj{gone=true}
end
function StaticFindObject(path)return lib end
local function rootsHere()''')+r'''
assert(Gate.view(H,false,false))
local active=rootsHere()
assert(#active==1 and active[1]==localWidget)
emit(pre) tick(10) assert(#rootsHere()==0)
''')
print("PASS guide viewport roots from active world only")
callbacks=r'''
local event,notified,delay,keys={},{},{},{}
function RegisterHook(path,cb) event[path]=cb end
function NotifyOnNewObject(path,cb) notified[path]=cb end
function ExecuteWithDelay(ms,fn)delay[#delay+1]=fn end
function ExecuteInGameThread(cb) cb() end
Key={ESCAPE=27}
function RegisterKeyBind(key,f) keys[key]=f end
local function stepGame(dt)
 tick(dt)
 -- QuietChat runs a game-thread timer. FogNotice still receives a pawn tick.
 local pawnTick=event["/Game/Game/BPCharacter_Demo.BPCharacter_Demo_C:ReceiveTick"]
 if pawnTick then pawnTick() end
end
'''
run(mock+callbacks+module('MMSRestart')+r'''
local n=0
local function key()
 tick(.12)
 keys[27]()
end
local function inspectPress()
 key() table.remove(delay,1)()
end
w.OwningGameInstance=obj{CurrentMode=0,Difficulty=1}
local menu=obj{IsMenu=false,IsLobby=false,IsClosingMenu=false,open=true}
local restart=obj{}
restart.Button=restart
function restart:IsVisible()return true end
function restart:GetIsEnabled()return true end
menu.WB_Button_RestartGame_C_0=restart
menu.W_Confirmation=obj{IsVisible=function()return false end}
function menu:GetIsEnabled()return true end
function menu:IsInViewport()return self.open end
function menu:IsVisible()return self.open end
function menu:IsConfirmationWindowOpen()return false end
menu.ManualRestartLevel=setmetatable(obj(),{__call=function()n=n+1 end})
pc.SettingsUI_Ref=menu
local function toggle(open)menu.open=open menu.IsClosingMenu=not open end
key() emit(pre) tick(7) emit(post) tick(.5)
table.remove(delay,1)() assert(queries==0)
pc.client=true
inspectPress() toggle(false) inspectPress() toggle(true) inspectPress()
assert(n==0)
pc.client=false
inspectPress() toggle(false) inspectPress() toggle(true) inspectPress()
assert(n==1)
''')
print("PASS queued ESC ignored on travel, client denied, solo/host three-press accepted")
ui=r'''
local foreign=obj{world=obj()}
local bad=0
function foreign:IsInViewport()bad=bad+1 error("old widget")end
function foreign:GetClass()bad=bad+1 error("old widget")end
function foreign:GetFullName()bad=bad+1 error("old widget")end
local count=0
function FindAllOf(n) count=count+1 return {foreign} end
'''
for mod in ['QuietChat','FogNotice']:
    run(mock+callbacks+ui+module(mod)+r'''
emit(pre)
for _,eventFn in pairs(notified)do eventFn(foreign)end
time=time+30
emit(post)
stepGame(.55)
assert(count>0 and bad==0)
emit(pre)
local oldCount=count
for _,eventFn in pairs(notified)do eventFn(foreign)end
stepGame(30)
assert(count==oldCount and bad==0)
w.PersistentLevel=obj()
emit(post) stepGame(.60)
assert(count>oldCount and bad==0)
''')
    print("PASS",mod,"ignores former world and suppresses scan during map load")
if len(sys.argv)>1:
    old_reads=run(mock+original('B通压了')+'\n'+case)
    legacy=peer_check(original("GaiaRifle"))
    assert old_reads>0 and legacy[0]>0 and legacy[1] is True
    guide=original('ETBGuide')
    previous=clip(guide,'function U.loading()','function U.current(')
    timed_out=run(mock+'\nlocal U={loadUntil=4}\n'+previous+'\ntime=10 return not U.loading()')
    assert timed_out
    print("Repro with old Lua in mocks: stale PlayerState reads",legacy[0],"-> 0, accepts replacement",legacy[1],"-> False, controller polls during 10s blocked travel",old_reads,"-> 0, old guide resumed early:",timed_out)

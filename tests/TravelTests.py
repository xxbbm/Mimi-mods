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
input_helper=(root/'resources/menus/public/MimiInput.lua').read_text('utf-8-sig')
for name in ['GaiaRifle','ETBGuide','MMSHost','MMSMusic','MMSRestart','QuietChat','FogNotice']:
    code=module(name)
    vm().compile(code)
    assert code.count(common.strip())==1,name
    assert code.count(input_helper.strip())==int(name in ('ETBGuide','GaiaRifle','MMSHost')),name
    assert 'require("MimiInput")' not in code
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
run(mock+"local Input=(function()\n"+input_helper+"\nend)()\n"+r'''
local classes={}
function FindAllOf(name) return classes[name] end
local otherWorld=obj()
local function widget(world,owner)
 local panel=obj{world=world,owner=owner,inViewport=true,visible=true}
 function panel:GetOwningPlayer()return self.owner end
 function panel:IsInViewport()return self.inViewport end
 function panel:IsVisible()return self.visible end
 function panel:HasKeyboardFocus()return self.focus end
 function panel:HasFocusedDescendants()return self.child end
 return panel
end
local box=widget(w,pc)
classes.EditableText={box}
assert(not Input.editing(w.id))
box.focus=true
assert(Input.editing(w.id) and not Input.editing(otherWorld.id))
box.focus=false
local pack=widget(w,pc)
classes.UI_Inventory_C={pack}
assert(Input.blocked(w.id,pc.id) and not Input.blocked(otherWorld.id,pc.id))
assert(not Input.blocked(w.id,other.id))
pack.visible=false
assert(not Input.blocked(w.id,pc.id))
pack.visible=true pack.inViewport=false
assert(not Input.blocked(w.id,pc.id))
for _,class in ipairs({"WB_RdYmCustonChat_C","WB_Chat_C"}) do
 local chat=widget(w,pc)
 classes[class]={chat}
 assert(not Input.blocked(w.id,pc.id))
 chat.child=true
 assert(Input.blocked(w.id,pc.id))
 chat.gone=true
 assert(not Input.blocked(w.id,pc.id))
end
local function label(s)return {ToString=function()return s end}end
local function action(a,k,mod)
 return {ActionName=label(a),Key={KeyName=label(k)},bCtrl=mod}
end
local cfg=obj{ActionMappings={action("Inventory","R"),action("Inventory","J",true)},
              AxisMappings={action("Move","W")}}
function StaticFindObject(path)assert(path=="/Script/Engine.Default__InputSettings")return cfg end
local mapped=Input.mappings()
assert(mapped.inventory.R and not mapped.inventory.J and mapped.used.W)
local keys={"M","O","P","Comma","Period","B","LeftMouseButton","R","Y","F1"}
assert(Input.reload(mapped,"R",keys)=="T" and keys[8]=="R")
assert(Input.reload(mapped,"Y",keys)=="Y")
assert(Input.reload(mapped,"R",{reload="R",room="T"})=="U")
mapped.used.T=true
assert(Input.reload(mapped,"R",{menu="U"})=="G")
for _,k in ipairs({"G","H","U","L"}) do mapped.used[k]=true end
assert(Input.reload(mapped,"R",keys)==nil)
cfg.AxisMappings=nil
assert(Input.mappings()==nil and Input.reload(nil,"R",keys)=="R")
''')
print("PASS lobby text focus, local inventory, chat, actual game mappings and temporary reload keys")
rifle_code=module("GaiaRifle")
run("local GameInput=(function()\n"+input_helper+"\nend)()\n"+r'''
local S,dir,io={on=true},"",{open=function()return nil end}
local inventory,reads,latched="I",0
function GameInput.mappings()
 reads=reads+1
 return {inventory={[inventory]=true},used={[inventory]=true}}
end
''' + clip(rifle_code,'local options="RT UGHJKL"','local function inputFunc(') + r'''
local function reuse()return true end
local function latchKeys()latched=key end
local function tick(clock)
''' + clip(rifle_code," if S.parked then\n  if not S.stable"," if not S.on and not S.wanted and not Life.pick") + r'''
end
assert(key=="R" and reads==0)
for i,newKey in ipairs({"R","I","R"}) do
 S.parked,inventory,latched=true,newKey,nil
 tick(1) tick(1.25)
 assert(not latched and reads==i-1)
 tick(1.4)
 assert(latched==(newKey=="R" and "T" or "R") and key==latched and not S.parked)
 tick(1.5) tick(1.6)
 assert(reads==i)
end
''')
print("PASS equipped rifle refreshes reload once on native resume, before latching, in both directions")
run(r'''
local MM={size=function()end}
local pixels={}
local function layout()
 return {GetViewportSize=function()return pixels end,GetViewportScale=function()return .75 end}
end
''' + clip(module("MMSHost"),"function MM.bounds(v)","-- A level-local collapsed widget") + r'''
local v={unit={},ctx={}}
for _,screen in ipairs({{1024,576},{1280,720},{1920,1080},{2560,1440},{3440,1440}}) do
 pixels.X,pixels.Y=table.unpack(screen)
 local last=0
 for value=75,135 do
  MM.menuScale=value
  assert(MM.bounds(v))
  local k=v.unit.pixel
  assert(k>last and k*868<=pixels.X+.001 and k*604<=pixels.Y+.001)
  if pixels.X==1920 then assert(math.abs(k-value/100)<.0001) end
  last=k
 end
end
''')
print("PASS menu scale moves at every setting on five viewport sizes and remains within bounds")
guide=clip(module("ETBGuide"),'U={order={"menu"',' function U.persist(values)')
rifle=clip(module("GaiaRifle"),' local keys={}\n for k in ("Zero One',' function controls.read(')
run(r'''
local function fromGuide(data)
 local io={open=function()return {read=function()return data end,close=function()end} end}
 local U
''' + guide + r'''
  return U.value[7],U.value[8]
 end
end
''' + rifle + r'''
local old="menu=Home\nup=L\ndown=Two\nleft=LeftBracket\nright=RightBracket\npanel=J\nfire=R\nreload=T\ninspect=Z\n"
local function check(data,fire,reload)
 local f,k=fromGuide(data)
 local gun=parse(data)
 assert(f==fire and k==reload and gun.fire==f and gun.reload==k)
end
check(old,"LeftMouseButton","R")
check(old:gsub("up=L","up=R"),"LeftMouseButton","T")
check(old.."keymap=2\n","R","T")
check(old.."room=F6\nkeymap=2\n","R","T")
''')
print("PASS guide and rifle agree on legacy controls, occupied R and explicit keymap=2")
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
nav=module('ETBGuide')
navmock=mock+guard+r'''
local Route,S={}, {world=w,worldId=w:GetAddress(),rootId=w.PersistentLevel:GetAddress(),
                   map="Level0",pawn=player,owner=player:GetAddress(),tick=10,targets={}}
local function valid(o)return o and o:IsValid()end
local function alive(o)return valid(o) and not o:IsActorBeingDestroyed()end
'''+clip(nav,'local function v(x,y,z)','local stages=')+clip(nav,'function Route.inCave()','local function refreshTeam()')
run(navmock+clip(nav,'Route.exitInfo={}','local function scan(pos)')+
    clip(nav,'function Route.recheckClass()','function Route.enabledPortal(')+r'''
local calls,full,loaded=0,0,false
local item=Route.exitInfo["Maps/Level0/Level0Exit"]
function FindAllOf(cls)
 assert(cls==item.cls.."_C")
 calls=calls+1
 if loaded then return {obj()} end
end
function StaticFindObject(ref)
 assert(ref==item.ref or ref:find("KOKOPortal"))
 full=full+1
 return obj()
end
assert(not Route.classKnown(item.ref) and calls==1 and full==0)
assert(Route.classKnown("/Game/B25/KOKO/BP_KOKOPortal.BP_KOKOPortal_C") and calls==1 and full==1)
S.known={[item.ref]=false}
Route.recheckClass()
assert(calls==2 and not S.known[item.ref] and full==1)
loaded=true
S.tick=S.classDue
Route.recheckClass()
assert(calls==3 and S.known[item.ref] and full==2)
function FindAllOf()error("query unavailable")end
assert(Route.classKnown(item.ref) and full==3)
function FindAllOf()S={} return {obj()}end
assert(not pcall(Route.classKnown,item.ref) and full==3)
''')
print("PASS absent exits skip expensive path misses, streamed actors, portals, query fallback and travel")
run(navmock+r'''
local calls,samples=0,0
local function refreshTeam()calls=calls+1 S.ignored={mate}end
local function runnerFloor()
 assert(S.ignored and S.ignored[1]==mate)
 samples=samples+1
 return nil,"hold"
end
S.base=v(0,0,0) S.glideFrom=S.base S.live=v(60,0,3.8) S.segments={obj{world=w}}
'''+clip(nav,'local function glide(pos)','local lights={}')+r'''
for i=1,100 do glide(v(0,0,88)) end
assert(calls==0 and samples==0)
glide(v(3,0,88))
assert(calls==1 and samples==1)
S.ignored=nil
glide(v(0,0,150))
assert(calls==2 and samples==2)
refreshTeam=function()S={}end
glide(v(3,0,88))
assert(samples==2)
''')
print("PASS stationary glide skips rosters, movement and jumps refresh peers, interrupted world discarded")
run(navmock+clip(nav,'local savedPC','local function v(x,y,z)')+r'''
local U={pollDue=10,frame=function()end}
local enabled=true
local jobs,peers,ticks,detached=0,0,0,0
local function tick(p)assert(p==pc)ticks=ticks+1 end
local function advance()
 assert(S.ignored~=nil)
 jobs=jobs+1
 S.workDone=S.stepNo
end
local function refreshTeam()peers=peers+1 S.ignored={}end
local function detachWorld()detached=detached+1 end
local function suspend(reason)S.paused=reason end
function pc:GetViewTarget()return player end
S.job=true
'''+clip(nav,'local lastError,previous,slow=','local retryAt,running=')+r'''
step(.01)
assert(queries==1 and ticks==1 and jobs==1 and peers==1)
S.ignored=nil
step(.026)
assert(queries==2 and ticks==1 and jobs==2 and peers==2 and S.frameGap>=.015)
S.ignored=nil
pc.Pawn=mate
step(.042)
assert(S.paused=="possession" and jobs==2 and peers==2)
pc.Pawn=player S.paused=nil
U.pollDue=nil
U.frame=function() vp.world=obj{PersistentLevel=obj()} end
step(.058)
assert(detached==1 and jobs==2 and peers==2)
''')
print("PASS one controller lookup per ordinary frame, live possession and menu-triggered travel guards")
run(navmock+r'''
local calls,delay=0,0
local function charge()calls=calls+1 time=time+delay end
local function hit(a,b,ground)charge() return v(a.X,a.Y,0) end
local function contact()return false end
function Route.pickupApproach()end
function Route.caveEdge(a,b)
 charge()
 -- The test wall at X=320 has just one passage beyond Y=256.
 if a.X<=320 and b.X>=320 and math.min(a.Y,b.Y)<256 then return false end
 return true
end
'''+clip(nav,'local function search(origin,target,repair)','local function paint()')+r'''
local start,target=v(0,0,0),v(1100,0,0)
local function solve()
 local job=search(start,target)
 for n=1,1000 do
  calls=0
  local done,path=job()
  if done then
   assert(path and path[1]==start and path[#path]==target and #path>2)
   for i=2,#path do assert(Route.caveEdge(path[i-1],path[i]))end
   return n
  end
  assert(calls<=(S.frameGap and 34 or 18))
 end
 error("search exceeded iteration budget")
end
local cheap=solve()
S.frameGap=.016 S.stepStart=time
assert(solve()<cheap)
S.live=true
assert(solve()==cheap)
S.live=nil S.stepStart=time-.002
assert(solve()==cheap)
S.frameGap=nil
delay=.001
assert(solve()>cheap)
local old=search(start,target)
S={}
assert(not pcall(old))
''')
print("PASS grid search has bounded work, respects its deadline, routes around walls, drops stale jobs")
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

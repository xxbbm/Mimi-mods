-- Stabilized local rig. Never use a cached pawn or widget to identify the
-- current world. ClientRestart and possession changes may occur mid-frame.
local H=require("UEHelpers")
local Gate = require("MimiTravel")
local GameInput = require("MimiInput")
local function log(s) print("[Gaia] "..s.."\n") end
local function ok(a) return a and a:IsValid() end
local function v(x,y,z) return {X=x,Y=y,Z=z} end
local function col(r,g,b,a) return {R=r,G=g,B=b,A=a or 1} end
local last={}
local function warnOnce(e)
 local msg=tostring(e)
 if not last[msg] then log(msg) last[msg]=true end
end
local function guard(f,...)
 local good,e=pcall(f,...)
 if not good then warnOnce(e) end
 return good
end
local weapons={
 {id="gaia",body="Desert_Eagle_Gun__Metal_Body",clip="Desert_Eagle_Gun_Metal_Parts",icon="crest",
  rounds=25,reload=3,inspect=4.82,interval=.103,kick=1},
 {id="phantom",body="Custom_Rifle_Body",clip="Custom_Rifle_Clip",icon="recon",
  rounds=30,reload=3,inspect=4.28,interval=.091,kick=.70}
}
local S={gun=1,ammo=25,reserve={25,30},phase=-1,shot=-10,clock=0}
local function current() return weapons[S.gun] end
local function live(a)
 return ok(a) and not a:IsActorBeingDestroyed()
end
local function inWorld(a)
 if not ok(a) then return false end
 local w=a:GetWorld()
 return ok(w) and w:GetAddress()==S.level and not a:IsActorBeingDestroyed()
end
-- Invalidate work before deferred callbacks can see a replacement world.
local Life={epoch=0}
function Life.bump()
 Life.epoch=Life.epoch+1
 Life.prep=nil Life.pick=nil Life.shopAt=nil
 Life.ticket=nil Life.wake=nil Life.idle=nil Life.front=nil
 S.block=true S.pendingB=nil S.trigger=nil S.bufferShot=nil S.removal=nil
 S.aiList=nil S.aiMembers=nil S.aiEpoch=nil S.aiDue=nil S.aiLevel=nil
end
function Life.tag(o)
 return o:GetFName():ToString()
end
function Life.localPC()
 if Life.map or Life.loading or Gate.busy() or not S.controller then return end
 local vp=H.GetGameViewportClient()
 if not ok(vp) then return end
 local w=vp:GetWorld()
 if not ok(w) or w:GetAddress()~=S.level or not ok(w.PersistentLevel)
    or w.PersistentLevel:GetAddress()~=S.persistent then return end
 local pc=H.GetGameplayStatics():GetPlayerController(vp,0)
 if not live(pc) or pc:GetAddress()~=S.controller or not pc:IsLocalPlayerController()
    or not inWorld(pc) then return end
 return pc
end
function Life.current()
 if S.refresh or not S.play or S.transition then return false end
 local pc=Life.localPC()
 local p=pc and pc.Pawn
 return inWorld(p) and p:GetAddress()==S.id and Life.tag(p)==S.pawnTag
  and p.bIsDead~=true and p.HasBeenKilled~=true and p.IsDead~=true
end
local function retire(o)
 local epoch=Life.epoch
 if Life.map or Life.loading then return end
 if not inWorld(o) then return end
 o:SetActorHiddenInGame(true)
 if epoch==Life.epoch and inWorld(o) then o:K2_DestroyActor() end
end
local function retireAfter(n)
 -- Child meshes must be released before their parent. A failure on one
 -- component must not strand the remaining actors on the camera.
 for i=#(S.actors or {}),n+1,-1 do
  local o=S.actors[i]
  S.actors[i]=nil
  guard(retire,o)
 end
end
local function detach(ui)
 if ok(ui) then ui:RemoveFromParent() end
end
local function rgba(active) return active and col(1,.19,.12) or col(.97,.97,.94) end
local dir=debug.getinfo(1,'S').source:match("^@(.+[\\/])")
local Ace={}
do
 local names={"Core","Spray","Fleck","Trail","Ring","Spark"}
 function Ace.reset()
  S.ace=nil S.cell=nil S.paint=nil S.aceAt=nil S.aceSeen=nil S.adsImg=nil
 end
 function Ace.make(c)
  local a=H.GetGameplayStatics():SpawnObject(StaticFindObject("/Script/UMG.CanvasPanel"),c)
  if not ok(a) then return end
  local sl=c:AddChildToCanvas(a)
  sl:SetPosition({X=-133,Y=-29}) sl:SetSize({X=480,Y=272})
  a:SetVisibility(1) a:SetClipping(1)
  S.ace=a S.paint={} S.aceAt=1
 end
 local function prepare(i)
  local a=S.ace
  local lib=StaticFindObject("/Script/Engine.Default__KismetRenderingLibrary")
  local t=lib:ImportFileAsTexture2D(S.world,dir.."ace"..names[i+(S.gun==2 and 3 or 0)]..".png")
  if not ok(t) then return end
  local m=H.GetGameplayStatics():SpawnObject(StaticFindObject("/Script/UMG.Image"),a)
  local sl=a:AddChildToCanvas(m)
  sl:SetPosition({X=0,Y=0}) sl:SetSize({X=1920,Y=544})
  m:SetVisibility(1) m:SetBrushFromTexture(t,false)
  S.paint[i]=m
 end
 function Ace.load(all)
  if not S.aceAt or S.aceAt>3 or not ok(S.ace) then return end
  repeat
   local j=S.aceAt S.aceAt=j+1
   guard(prepare,j)
  until not all or S.aceAt>3
 end
 function Ace.hide()
  if S.aceSeen and ok(S.ace) then S.ace:SetVisibility(1) end
  if S.aceSeen and ok(S.showing) then S.showing:SetColorAndOpacity(col(1,1,1)) end
  S.aceSeen=nil S.cell=nil
 end
 function Ace.frame(t)
  if not ok(S.ace) or S.chain~=5 or t>=1.02 or t<0 then Ace.hide() return end
  if not S.aceSeen then
   if not ok(S.ace) then return end
   if not ok(S.paint[1]) then Ace.load(false) end
   if not ok(S.ace) then return end
   S.ace:SetVisibility(3) S.aceSeen=true
  end
  local index=math.min(23,math.floor(t*30))
  if S.cell~=index then
   local chunk=index//8+1
   if S.aceAt and S.aceAt<=chunk then Ace.load(false) end
   for k=1,3 do
    local sheet=S.paint[k]
    if ok(sheet) then
     if k==chunk then
      sheet:SetRenderTranslation({X=-480*(index%4),Y=-272*((index%8)//4)})
      sheet:SetVisibility(3)
     else sheet:SetVisibility(1) end
    end
   end
   if ok(S.showing) then
    local f=(S.head and (index==2 or index==5 or index==8)) and .09 or 1
    S.showing:SetColorAndOpacity(col(1,f,f))
   end
   S.cell=index
  end
  S.ace:SetRenderOpacity(math.max(0,math.min(1,(1.02-t)/.3)))
 end
 function Ace.sight(p)
  local tex=StaticFindObject("/Script/Engine.Default__KismetRenderingLibrary"):ImportFileAsTexture2D(S.world,dir.."sight.png")
  if not ok(tex) then return end
  local im=H.GetGameplayStatics():SpawnObject(StaticFindObject("/Script/UMG.Image"),p)
  local sl=p:AddChildToCanvas(im)
  sl:SetAnchors({Minimum={X=.5,Y=.5},Maximum={X=.5,Y=.5}})
  sl:SetPosition({X=-106,Y=-106}) sl:SetSize({X=212,Y=212})
  im:SetVisibility(1) im:SetBrushFromTexture(tex,false) S.adsImg=im
 end
 function Ace.aim()
  local u=math.max(0,math.min(1,((S.zoom or 0)-.42)/.58))
  if u==S.sightAt or not ok(S.adsImg) then return end
  S.sightAt=u
  if u==0 then S.adsImg:SetVisibility(1) return end
  S.adsImg:SetVisibility(3) S.adsImg:SetRenderOpacity(u)
  local d=1.20-.20*u
  S.adsImg:SetRenderScale({X=d,Y=d})
 end
end

local function resetHUD(abandon)
 Ace.reset()
 local ui=S.ui
 S.ui=nil S.digits=nil S.bars=nil S.hudReady=false S.hudAt=nil S.drawn=nil S.colors=nil
 S.crest=nil S.sheets=nil S.showing=nil S.bloom=nil S.frameN=nil S.nextSheet=nil
 S.hudRetry=nil
 if not abandon then guard(detach,ui) end
end

local function crestCanvas(root)
 local c=H.GetGameplayStatics():SpawnObject(StaticFindObject("/Script/UMG.CanvasPanel"),root)
 local sl=root:AddChildToCanvas(c)
 sl:SetAnchors({Minimum={X=.5,Y=.797},Maximum={X=.5,Y=.797}})
 sl:SetPosition({X=-107,Y=-107}) sl:SetSize({X=214,Y=214})
 c:SetVisibility(1)
 guard(Ace.make,c)
 S.crest=c S.sheets={} S.nextSheet=1 S.loadAt=S.clock+.08 S.frameN=nil
end
local function sheet(j)
 local c=S.crest
 if not ok(c) or not j or j<1 or j>10 then return end
 local img=S.sheets[j]
 if ok(img) then return img end
 local filename=dir..current().icon..(j>5 and "Head" or "")..((j-1)%5+1)..".png"
 local tex=StaticFindObject("/Script/Engine.Default__KismetRenderingLibrary"):ImportFileAsTexture2D(S.world,filename)
 if not ok(tex) then warnOnce("missing medal "..filename) return end
 img=H.GetGameplayStatics():SpawnObject(StaticFindObject("/Script/UMG.Image"),c)
 local sl=c:AddChildToCanvas(img)
 sl:SetPosition({X=0,Y=0}) sl:SetSize({X=214,Y=214})
 img:SetBrushFromTexture(tex,false)
 img:SetVisibility(1)
 S.sheets[j]=img
 return img
end
local function endCrest()
 Ace.hide()
 if ok(S.crest) then S.crest:SetVisibility(1) end
 if ok(S.showing) then S.showing:SetVisibility(1) end
 S.showing=nil S.bloom=nil S.frameN=nil
end
local function crestFrame()
 if not S.crest then return end
 Ace.aim()
 if S.aceAt and S.aceAt<=3 and S.clock>=S.loadAt and S.clock-S.shot>.15 then
  Ace.load(false) S.loadAt=S.clock+.08
 end
 if not S.bloom then
  if S.nextSheet<=10 and S.clock>=S.loadAt and S.clock-S.shot>.15 then
   local i=S.nextSheet S.nextSheet=i+1 S.loadAt=S.clock+.16
   sheet(i)
   if i==10 then log("medals "..current().id.." "..#S.sheets) end
  end
  return
 end
 local age=S.clock-S.bloom
 local j=S.chain+(S.head and 5 or 0)
 local duration=S.chain==5 and 2.05 or 1.45
 if age<0 or age>=duration or not ok(S.crest) then endCrest() return end
 if S.chain==5 or S.aceSeen then guard(Ace.frame,age) end
 if age>.36 and age<duration-.25 and S.frameN==j then return end
 local img=sheet(j)
 if not ok(img) then endCrest() return end
 if S.showing~=img then
  if ok(S.showing) then S.showing:SetVisibility(1) end
  img:SetVisibility(3) S.showing=img S.crest:SetVisibility(3)
 end
 local u=math.min(1,age/.32)
 local fade=math.max(0,math.min(1,(duration-age)/.24))
 local scale=1-.32*(1-u)^3+.11*math.sin(math.pi*u)^2-.055*(1-fade)
 S.crest:SetRenderScale({X=scale,Y=scale})
 S.crest:SetRenderOpacity(math.min(1,.55+age*7)*fade)
 S.crest:SetRenderTranslation({X=0,Y=16*(1-u)^3-9*(1-fade)})
 if u==1 then S.frameN=j end
end
local function buildHUD()
 local lib=StaticFindObject("/Script/UMG.Default__WidgetBlueprintLibrary")
 local cls=StaticFindObject("/Game/UI/WB_SimpleNonModalMessageQueueDisplay.WB_SimpleNonModalMessageQueueDisplay_C")
 if not ok(lib) or not ok(cls) then return end
 local ui=lib:Create(S.world,cls,S.pc)
 if not ok(ui) or not ok(ui.WidgetTree) then return end
 local p=ui.WidgetTree.RootWidget
 if not ok(p) or not p:IsA(StaticFindObject("/Script/UMG.CanvasPanel")) then return end
 S.ui=ui
 ui:AddToViewport(9060)
 ui:SetVisibility(3) p:SetVisibility(3)
 local image=StaticFindObject("/Script/UMG.Image")
 local statics=H.GetGameplayStatics()
 assert(ok(image) and ok(statics),"missing HUD image class")
 local anchor={Minimum={X=.905,Y=.906},Maximum={X=.905,Y=.906}}
 local function rect(x,y,w,h,c)
  local t=statics:SpawnObject(image,p)
  assert(ok(t),"HUD image failed")
  local slot=p:AddChildToCanvas(t)
  assert(ok(slot),"HUD layout failed")
  slot:SetAnchors(anchor)
  slot:SetPosition({X=x-86,Y=y-38})
  slot:SetSize({X=w,Y=h})
  t:SetVisibility(3)
  -- hud() paints the digits and magazine immediately using the retained
  -- ammo count; avoid a redundant white pass on every respawn.
  if c then t:SetColorAndOpacity(c) end
  return t
 end
 rect(0,0,172,77,col(.005,.008,.013,.73))
 rect(0,0,3,77,S.gun==2 and col(.10,.89,.74) or col(1,.045,.02))
 local white=col(.92,.94,.98)
 local dim=col(.57,.61,.68)
 S.digits={}
 for i=1,2 do
  local d={}
  for j,seg in ipairs({{3,0,17,5},{19,3,5,16},{19,22,5,16},{3,36,17,5},{0,22,5,16},{0,3,5,16},{3,18,17,5}}) do
   d[j]=rect(18+(i-1)*30+seg[1],12+seg[2],seg[3],seg[4])
  end
  S.digits[i]=d
 end
 rect(86,16,2,32,dim):SetRenderTransformAngle(15)
 for i=0,31 do
  local a=math.pi*2*i/32
  rect(125+20*math.sin(a),30+9*math.sin(a*2),4,4,white)
 end
 S.bars={}
 local interval=150/current().rounds
 for i=1,current().rounds do S.bars[i]=rect(12+(i-1)*interval,61,interval-1.3,5) end
 crestCanvas(p)
 S.sightAt=nil guard(Ace.sight,p)
 S.hudReady=true
 S.colors={}
 S.drawn=-1
 log("HUD ready")
end
local nums={"123456","23","12754","12734","6723","16734","165437","123","1234567","123467"}
local function hud()
 if not S.hudReady or not ok(S.ui) then
  if S.hudRetry and S.clock<S.hudRetry then return end
  resetHUD(false)
  S.hudRetry=S.clock+2
  buildHUD()
  if not S.hudReady then return end
  S.hudRetry=nil
 end
 if not ok(S.ui) or not S.bars then return end
 if not S.hudAt or S.clock>=S.hudAt then
  S.hudAt=S.clock+1
  if not S.ui:IsInViewport() then S.ui:AddToViewport(9060) end
 end
 local n=S.ammo
 local fill=S.phase>=0 and math.floor(current().rounds*S.phase) or n
 if S.drawn==n*100+fill then return end
 S.drawn=n*100+fill
 -- A reload advances one bar at a time. Only send changed colors to UMG.
 local active=n<=5 or S.phase>=0
 local c,hidden,dim=rgba(active),col(0,0,0,0),col(.16,.17,.19,.7)
 local lit=active and 2 or 1
 local function paint(t,index,on,off)
  local state=on and lit or 0
  if S.colors[index]==state then return end
  assert(ok(t),"invalid HUD element")
  t:SetColorAndOpacity(on and c or off)
  S.colors[index]=state
 end
 for i,d in ipairs(S.digits) do
  local bits=nums[1+(i==1 and math.floor(n/10) or n%10)]
  for j,t in ipairs(d) do paint(t,7*(i-1)+j,bits:find(tostring(j),1,true),hidden) end
 end
 for i,t in ipairs(S.bars) do paint(t,14+i,i<=fill,dim) end
end
local function refreshHUD()
 if S.hudRetry and S.clock<S.hudRetry then return end
 if not guard(hud) then
  resetHUD(false)
  S.hudRetry=S.clock+2
 elseif S.hudReady and not guard(crestFrame) then
  -- Keep the ammo counter and the weapon responsive if a sprite is missing.
  guard(endCrest)
  S.nextSheet=11
 end
end

local Audio={}
do
 local path=dir.."RifleAudio.dll"
 local function bind(name)
  local f,err=package.loadlib(path,name)
  if f then return f end
  warnOnce("audio "..name.." "..tostring(err))
  return function() return false end
 end
 for _,name in ipairs({"init","stop","stow","cancel"}) do Audio[name]=bind(name) end
 for id,w in ipairs(weapons) do
  local handlers={}
  for _,name in ipairs({"Fire","Equip","Reload","Inspect","Kill1","Kill2","Kill3","Kill4","Kill5","Near","Mid","Far",id==1 and "Finish" or "Head"}) do
   handlers[name]=bind(w.id..name)
  end
  for _,name in ipairs(id==1 and {"ADS","Burst","In","Out"} or {"In","Out"}) do handlers[name]=bind(w.id..name) end
  Audio[id]=handlers
 end
 function Audio.call(name,id)
  local f=Audio[name] or Audio[id or S.gun][name]
  if not f then return false end
  local success,result=pcall(f,true)
  if not success then warnOnce(result) end
  return success and result==true
 end
 function Audio.prepare()
  if not S.audio and (not S.audioRetry or S.clock>=S.audioRetry) then
   S.audio=Audio.call("init")
   S.audioRetry=S.clock+4
   if not S.audio then warnOnce("sound device unavailable") end
  end
  return S.audio
 end
 function Audio.play(event,id)
  return Audio.prepare() and Audio.call(event,id)
 end
end
local options="RT UGHJKL"
local key="R"
local inspectKey="Y"
local panelKey,fireKey="B","LeftMouseButton"

local controls={}
do
 local function exchange(name,value)
  if value~=nil then ModRef:SetSharedVariable(name,value) return true end
  return ModRef:GetSharedVariable(name)
 end
 function controls.shared(name,value)
  if not ModRef then return end
  local success,result=pcall(exchange,name,value)
  if success then return result end
 end
 local function read(path,n)
  local file=io.open(dir..path,"r")
  if not file then return end
  local data=file:read(n)
  file:close()
  return data
 end
 local keys={}
 for k in ("Zero One Two Three Four Five Six Seven Eight Nine Comma Period Slash Semicolon Apostrophe LeftBracket RightBracket Backslash Hyphen Equals Home End Delete PageUp PageDown"):gmatch("%S+") do keys[k]=true end
 for n=1,12 do if n~=1 and n~=3 then keys["F"..n]=true end end
 local order={"menu","up","down","left","right","panel","fire","reload","inspect"}
 local path="../../ETBGuide/Scripts/ETBControls.ini"
 local function parse(data)
  if not data or #data>2048 then return end
  local bindings,used={},{}
  for name,k in data:gmatch("([a-z]+)=([A-Za-z0-9]+)") do bindings[name]=k end
  if bindings.keymap~="2" and bindings.reload=="T" then
   if bindings.fire=="R" then bindings.fire="LeftMouseButton" end
   local free=true
   for _,name in ipairs(order) do if bindings[name]=="R" then free=false end end
   if bindings.fire=="LeftMouseButton" and free then bindings.reload="R" end
  end
  for _,name in ipairs(order) do
   local k=bindings[name]
   if not k or used[k] or not ((name=="fire" and k=="LeftMouseButton") or keys[k] or k:match("^[A-Z]$")) then return end
   if name~="menu" and k=="M" then return end
   used[k]=true
  end
  return bindings
 end
 function controls.read(initializing)
  local linked=controls.shared("ETBGuideReady")==1
  local data=linked and read(path,2049)
  local bindings=parse(data) or (linked and parse(read(path..".bak",2049)))
  if data and not bindings and controls.unified then return end
  controls.linked=linked controls.unified=not not bindings
  if not bindings then
   local oldReload=read("reload.ini",32) or ""
   local c=oldReload:sub(1,1)
   if c=="" or (c=="T" and not oldReload:match("^T\r?\nkeymap=2%s*$")) then c="R" end
   bindings={panel="B",fire="LeftMouseButton",reload=c and c~=" " and options:find(c,1,true) and c or "R",inspect="Y"}
  end
  local mapped=not initializing and GameInput.mappings()
  local effective=GameInput.reload(mapped,bindings.reload,bindings)
  controls.noReload=not effective
  if effective then bindings.reload=effective end
  if panelKey~=bindings.panel or fireKey~=bindings.fire or key~=bindings.reload or inspectKey~=bindings.inspect then
   for _,n in ipairs({panelKey,key,inspectKey,bindings.panel,bindings.reload,bindings.inspect}) do
    S[n]=nil S[n.."time"]=nil
   end
   S.pendingB=nil S.block=true S.trigger=nil S.handledB=nil
  end
  panelKey,fireKey,key,inspectKey=bindings.panel,bindings.fire,bindings.reload,bindings.inspect
 end
 controls.shared("ETBGaiaPanelOpen",false)
 controls.shared("ETBGaiaPanelRequested",false)
 controls.shared("ETBGaiaReady",1)
 controls.read(true)
end
local function inputFunc(name)
 local fn,why=package.loadlib(dir.."GaiaInput.dll",name)
 if not fn then log("input: "..tostring(why)) return function()end end
 return fn
end
local onGameThread=inputFunc("onGameThread")
-- The old native reload bridge consumes R. Observe both triggers through
-- the local controller only, and require release on any focus change.
local function normalInput()
 S.block=true S.trigger=nil S.bufferShot=nil
end
-- Prepare only after a shop visit, an explicit selection or a requested
-- remount. Never pin actors, materials or UObject wrappers across frames.
-- The game thread resolves the exact path again on use. A failed warm-up
-- or engine GC must still allow the normal asset loader to recover.
local Prep={}
do
 -- Interpose resolves the same cooked Arsenal table on each restart.
 -- Share that table and only the small set of static meshes already
 -- used by the local shop. No actor, widget, dynamic material or Lua
 -- object wrapper from one level is carried into a new level.
 local arsenal="/Game/Mods/Z_Traps_P/DataTables/DT_Traps.DT_Traps"
 local tried,shared={},{}
 local disabled=false
 local function retain(world,path,kind,obj)
  if Life.map or Life.loading or S.refresh or S.transition or not onGameThread(true)
     or not ok(world) or not Life.current() then return end
  local gi=world.OwningGameInstance
  if not ok(gi) or not gi:IsA(StaticFindObject("/Script/Engine.GameInstance")) then return end
  if not ok(obj) or obj:GetFullName()~=kind.." "..path then return end
  local refs=gi.ReferencedObjects
  if not refs or refs:type()~="TArray" then return end
  local n=#refs
  if n<0 or n>128 or refs:GetArrayNum()~=n then return end
  for i=1,n do
   local o=refs[i]
   if ok(o) and o:GetAddress()==obj:GetAddress() then return true end
  end
  if #refs~=n then return end
  -- UE4SS 4.0 appends one initialized entry at index Num+1.
  -- Never replace, clear or remove entries owned by the game.
  refs[n+1]=obj
  local check=gi.ReferencedObjects
  if #check==n+1 then
   local last=check[n+1]
   if ok(last) and last:GetAddress()==obj:GetAddress() then return true end
  end
  disabled=true
 end
 local function share(world,path,kind,obj)
  if disabled or tried[path] then return end
  tried[path]=true
  local okShare,added=pcall(retain,world,path,kind,obj)
  if not okShare then disabled=true end
  if okShare and added then shared[path]=true end
 end
 function Prep.share(world)
  if disabled or tried[arsenal] then return end
  local found,obj=pcall(StaticFindObject,arsenal)
  if found then share(world,arsenal,"DataTable",obj) end
  if shared[arsenal] then log("shared Arsenal table ready")
  else log("using standard Arsenal loading") end
 end
 local function file(n)
  if n:sub(1,1)=="/" then return n end
  return "/Game/Mods/Z_Traps_P/"..n.."."..n
 end
 local jobs={}
 for id,gun in ipairs(weapons) do
  jobs[id]={
   "/Game/DirtyLobby/Materials/MI_Glow_Green.MI_Glow_Green",
   "Glove_L_Cuff","Glove_R_Grip","Glove_L_Palm","Glove_R_Base",
   "Glove_L_LinkA","Glove_L_LinkB","Glove_L_LinkC",
   id==1 and "Glove_L_Gaia" or "Glove_L_Front",
   gun.body,gun.clip
  }
 end
 function Prep.get(n)
  local path=file(n)
  local job=Life.prep
  if job and job.loaded[n] then
   local obj=StaticFindObject(path)
   if ok(obj) then return obj end
  end
  return LoadAsset(path)
 end
 function Prep.advance(id)
  local state=Life.prep
  if state and state.done[id] then return true end
  if Life.map or Life.loading or S.refresh or not Life.current() then return false end
  if not state then
   state={attempted={},loaded={},done={}}
   Life.prep=state
  end
  if state.frame==S.clock then return false end
  state.frame=S.clock
  -- Only one blocking read in a distinct character tick. Even two weapons
  -- hovered alternately share the completed work until possession changes.
  for _,name in ipairs(jobs[id]) do
   if not state.attempted[name] then
    state.attempted[name]=true
    local path=file(name)
    local found,cached=false,nil
    if shared[path] then found,cached=pcall(StaticFindObject,path) end
    if found and ok(cached) and cached:GetFullName()=="StaticMesh "..path then
     state.loaded[name]=true
     state.hits=(state.hits or 0)+1
     -- Keep the same one-read ceiling. Batch at most three resident hits.
     if state.hits%3==0 then return false end
    else
     local yes,obj=pcall(LoadAsset,path)
     if Life.prep~=state or S.refresh then return false end
     if yes and ok(obj) then
      state.loaded[name]=true
      -- Only this fixed job list can call share. Exclude the game's
      -- material and the two large Gaia assets used by Arsenal itself.
      if name:sub(1,6)=="Glove_" or name==weapons[2].body or name==weapons[2].clip then
       share(S.world,path,"StaticMesh",obj)
      end
     end
     return false
    end
   end
  end
  if not S.audio and not state.audio then
   state.audio=true
   Audio.prepare()
   return false
  end
  state.done[id]=true
  log("prepared "..weapons[id].id)
  if state.hits then log("static mesh reuse "..state.hits) end
  return true
 end
end
local function asset(n) return Prep.get(n) end
local function spawn(cls)
 assert(ok(cls) and inWorld(S.pawn) and ok(S.world) and ok(S.cam),"camera unavailable")
 local o=S.world:SpawnActor(cls,S.pawn:K2_GetActorLocation(),{})
 assert(live(o),"rig actor unavailable")
 S.actors[#S.actors+1]=o
 o:SetActorEnableCollision(false)
 return o
end
local function attach(o,parent)
 assert(ok(parent) and o:K2_AttachToComponent(parent,FName("None"),0,0,0,false)~=false,"rig attachment failed")
end
local function visual(name,slot)
 local shape=asset(name)
 assert(ok(shape) and ok(S.base),"rifle assets missing")
 local obj=spawn(StaticFindObject("/Script/Engine.StaticMeshActor"))
 local m=obj.StaticMeshComponent
 assert(ok(m),"missing rifle component")
 m:SetMobility(2)
 assert(m:SetStaticMesh(shape)~=false,"rifle mesh failed")
 m:SetCastShadow(false)
 if S.gun==1 then
  m:SetMaterial(slot-1,S.base) m:SetMaterial(slot,ok(S.glow) and S.glow or S.base)
 else
  m:SetCollisionEnabled(0)
  local mat=asset("Custom_Rifle_Mat")
  assert(ok(mat),"missing recon material")
  m:SetMaterial(0,mat)
 end
 attach(obj,S.cam)
 m:SetRelativeScale3D(v(.119,.119,.119))
 return m
end
local function light()
 local o=spawn(StaticFindObject("/Script/Engine.PointLight"))
 local m=o:GetComponentByClass(StaticFindObject("/Script/Engine.PointLightComponent"))
 assert(ok(m),"missing muzzle light")
 m:SetMobility(2) m:SetCastShadows(false) m:SetLightColor(S.gun==2 and col(.74,.84,1) or col(1,.125,.526),true)
 m:SetAttenuationRadius(150) m:SetIntensity(0)
 attach(o,S.cam)
 S.light=m
end
local function muzzle()
 S.bits={} S.visibleBits={}
 local mesh=LoadAsset("/Engine/BasicShapes/Sphere.Sphere")
 if not ok(mesh) then mesh=LoadAsset("/Engine/BasicShapes/Cube.Cube") end
 local src=Prep.get("/Game/DirtyLobby/Materials/MI_Glow_Green.MI_Glow_Green")
 local lib=StaticFindObject("/Script/Engine.Default__KismetMaterialLibrary")
 assert(ok(mesh) and ok(src) and ok(lib),"muzzle assets missing")
 local function tint(c,p)
  local m=lib:CreateDynamicMaterialInstance(S.world,src,FName("None"),0)
  assert(ok(m),"muzzle material failed")
  m:SetScalarParameterValue(FName("EmissiveValue"),p)
  m:SetVectorParameterValue(FName("EmissiveColor"),c)
  m:SetVectorParameterValue(FName("ColorOnly"),c)
  return m
 end
 local white=tint(S.gun==2 and col(.68,.81,1) or col(1,.65,.87),S.gun==2 and 1.4 or 13)
 local red=tint(S.gun==2 and col(.41,.53,.65) or col(1,.058,.405),S.gun==2 and .64 or 6)
 local amber=tint(S.gun==2 and col(.52,.65,.78) or col(1,.13,.54),S.gun==2 and .94 or 3.6)
 local cls=StaticFindObject("/Script/Engine.StaticMeshActor")
 for i=1,10 do
  local o=spawn(cls)
  local m=o.StaticMeshComponent
  assert(ok(m),"missing muzzle component")
  m:SetMobility(2) m:SetVisibility(false,false) m:SetCastShadow(false)
  m:SetStaticMesh(mesh) m:SetMaterial(0,i==1 and white or i%2==0 and amber or red)
  attach(o,i==9 and S.cam or S.body)
  S.bits[i]=m
 end
 log("muzzle ready")
end
local Rig={}
local function arms()
 local cls=StaticFindObject("/Script/Engine.StaticMeshActor")
 local mat=asset(S.gun==2 and "Glove_Mat" or "Glove_Dark_Mat")
 assert(ok(mat),"missing glove fabric")
 S.grips={}
 local models={hold=S.gun==2 and "L_Front" or "L_Gaia",mag="L_Mag",bolt="L_Bolt",open="L_Open",right="R_Grip",arm="L_Cuff"}
 models.lift="L_Lift"
 models.trigger="R_Trigger" S.finger="right"
 local required={"arm","hold","right","mag","bolt","open","lift","trigger"}
 for _,family in ipairs({"hold","mag","bolt","lift"}) do
  for i=1,4 do
   local id=family..i
   models[id]=models[family]..i
   required[#required+1]=id
  end
 end
 for _,kind in ipairs(required) do
  local name=models[kind]
  if kind=="hold" or kind=="right" or kind=="arm" then
  log("mount "..name)
  local shape=asset("Glove_"..name)
  assert(ok(shape),"missing "..name)
  S.grips[kind]=shape
  end
 end
 S.fabric=mat S.handNames=models
 local function limb(name)
  local o=spawn(cls)
  local m=o.StaticMeshComponent
  assert(ok(m),"glove component")
  m:SetMobility(2) m:SetCastShadow(false) m:SetCollisionEnabled(0)
  assert(m:SetStaticMesh(S.grips[name])~=false,"glove mesh")
  m:SetMaterial(0,mat)
  attach(o,name=="arm" and S.cam or S.body)
  m:SetRelativeScale3D(v(1,1,1))
  return m
 end
 S.left=limb("hold") S.right=limb("right")
 S.armL=limb("arm") S.armR=limb("arm")
 S.handPose="hold"
 log("glove rig ready")
end
-- Sweep is disabled for all cosmetic transforms. Reuse a single scratch
-- table per rig. No hit values are shared with gameplay or trace functions.
local function scratch()
 local t=S.discard
 if not t then t={} S.discard=t else for k in pairs(t) do t[k]=nil end end
 return t
end
local function place(m,x,y,z,p,yaw,r)
 m:K2_SetRelativeLocationAndRotation(v(x,y,z),{Pitch=p,Yaw=yaw,Roll=r},false,scratch(),true)
end
-- The instance holds the rigid view-space pose. Its parent holds the
-- camera-space lens correction, multiplied AFTER rotation by the renderer.
-- Keeping these two transforms separate avoids local-axis stretching.
local Layer={}
function Layer.clear()
 local L=S.layer
 S.layer=nil
 if not L then return end
 if ok(L.root) then L.root:SetVisibility(false,true) end
 for _,node in ipairs(L.nodes) do
  if ok(node.raw) then node.raw:SetVisibility(true,false) end
 end
end
local function renderMount()
 local cls=StaticFindObject("/Script/Engine.InstancedStaticMeshComponent")
 local mathlib=StaticFindObject("/Script/Engine.Default__KismetMathLibrary")
 local lib=StaticFindObject("/Script/Engine.Default__KismetMaterialLibrary")
 if not ok(cls) or not ok(mathlib) or not ok(lib) or not mathlib.MakeRelativeTransform or not S.body.K2_GetComponentToWorld then return end
 local base=LoadAsset("/Game/CrazyDoctor/Materials/MasterMaterials/M_Generic.M_Generic")
 local recon=S.gun==2
 local face=not recon and LoadAsset("/Game/Level188/Materials/M_Base_Emissive.M_Base_Emissive")
 if not ok(base) or base.bUsedWithInstancedStaticMeshes~=true or (not recon and (not ok(face) or face.bUsedWithInstancedStaticMeshes~=true)) then return end
 local function create(parent)
  local material=lib:CreateDynamicMaterialInstance(S.world,parent,FName("None"),0)
  assert(ok(material),"lens material")
  return material
 end
 local function cloth(name,metal,rough)
  local texture=asset(name)
  assert(ok(texture),"lens texture "..name)
  local mat=create(base)
  mat:SetTextureParameterValue(FName("T_BaseColor"),texture)
  mat:SetScalarParameterValue(FName("Metalness"),metal)
  mat:SetScalarParameterValue(FName("Roughness"),rough)
  mat:SetScalarParameterValue(FName("Specular"),.4)
  return mat
 end
 local function solid(c,light)
  local mat=create(face)
  local engine=StaticFindObject("/Script/Engine.Default__KismetRenderingLibrary")
  local paint=engine:CreateRenderTarget2D(S.world,8,8,2,c,false)
  assert(ok(paint),"lens tint")
  engine:ClearRenderTarget2D(S.world,paint,c)
  mat:SetTextureParameterValue(FName("Texture"),paint)
  mat:SetTextureParameterValue(FName("Emissive"),paint)
  mat:SetScalarParameterValue(FName("Emissive"),light)
  return mat
 end
 local glove=cloth(recon and "Glove_Tex" or "Glove_Dark_Tex",0,.51)
 local skin=cloth(recon and "Custom_Rifle_Tex" or "Brushed_Metal_Diffuse",.34,.53)
 local body,mag={skin},{skin}
 if not recon then
  local pale=cloth("Brushed_Metal_Bump",.21,.50)
  local rose=solid(col(.94,.096,.43),1.32)
  local trim=solid(col(.025,.032,.044),.06)
  body={skin,pale,rose,trim}
  mag={pale,rose,skin}
 end
 local holder=spawn(StaticFindObject("/Script/Engine.StaticMeshActor"))
 local root=holder.StaticMeshComponent
 root:SetMobility(2) root:SetCollisionEnabled(0) root:SetCastShadow(false)
 attach(holder,S.cam)
 place(root,0,0,0,0,0,0)
 local L={nodes={},root=root,lib=mathlib}
 S.layer=L
 local identity=mathlib:MakeTransform(v(0,0,0),{Pitch=0,Yaw=0,Roll=0},v(1,1,1))
 local function mount(raw,paints,custom,n)
  local mesh=holder:AddComponentByClass(cls,false,identity,true)
  assert(ok(mesh),"lens component")
  mesh:SetMobility(2) mesh:SetCastShadow(false) mesh:SetCollisionEnabled(0)
  local shape=custom and asset("Glove_"..custom) or (not custom and raw.StaticMesh)
  assert(ok(shape) and mesh:SetStaticMesh(shape)~=false,"lens shape")
  for i,mat in ipairs(paints) do mesh:SetMaterial(i-1,mat) end
  holder:FinishAddComponent(mesh,false,identity)
  for j=1,n or 1 do assert(mesh:AddInstance(identity)==j-1,"lens index") end
  if n then return mesh end
  L.nodes[#L.nodes+1]={raw=raw,mesh=mesh,paint=paints[1]}
  raw:SetVisibility(false,false)
 end
 mount(S.body,body) mount(S.clip,mag)
 mount(S.left,{glove},"L_Palm") mount(S.right,{glove},"R_Base")
 mount(S.armL,{glove}) mount(S.armR,{glove})
 L.links={}
 for i,suffix in ipairs({"A","B","C"}) do
  L.links[i]=mount(nil,{glove},"L_Link"..suffix,6)
 end
 log("joint rig active "..current().id)
 log("lens active "..current().id)
end
function Layer.mount()
 S.layer=nil
 local count=#S.actors
 local success,err=pcall(renderMount)
 if not success then
  Layer.clear()
  retireAfter(count)
  warnOnce("lens fallback "..tostring(err))
 end
end
function Layer.frame(r)
 local L=S.layer
 if not L then return end
 assert(ok(L.root) and ok(L.lib),"retired lens")
 if not L.aspect or math.abs(L.aspect-r.lensRatio)>.00001 then
  L.root:SetRelativeScale3D(v(1,r.lensRatio,r.lensRatio))
  L.aspect=r.lensRatio
 end
 local using=Layer.native(r)
 local scale=v(r.s,r.l,r.h)
 for i=1,2 do
  assert(ok(L.nodes[i].mesh),"retired lens mesh")
  local transform=L.lib:MakeTransform(i==1 and r.body or r.clip,r.rot,scale)
  assert(L.nodes[i].mesh:UpdateInstanceTransform(0,transform,false,true,true),"lens pose")
 end
 if not using then
  local camera=S.cam:K2_GetComponentToWorld()
  for i=4,6 do
   local node=L.nodes[i]
   assert(ok(node.raw) and ok(node.mesh),"retired glove")
   local localPose=L.lib:MakeRelativeTransform(node.raw:K2_GetComponentToWorld(),camera)
   assert(node.mesh:UpdateInstanceTransform(0,localPose,false,true,true),"glove pose")
  end
  Layer.joints(r)
 end
end

local function sat(t) return math.min(1,math.max(0,t)) end
local function smooth(t) t=sat(t) return t*t*(3-2*t) end
local function blend(a,b,t) return a+(b-a)*t end
local function add(a,b,k)
 k=k or 1
 return v(a.X+k*b.X,a.Y+k*b.Y,a.Z+k*b.Z)
end
local function dot(a,b) return a.X*b.X+a.Y*b.Y+a.Z*b.Z end
local function unit(a)
 local l=math.sqrt(dot(a,a))
 if l<1e-7 then return v(1,0,0),0 end
 return v(a.X/l,a.Y/l,a.Z/l),l
end
local function cross(a,b)
 return v(a.Y*b.Z-a.Z*b.Y,a.Z*b.X-a.X*b.Z,a.X*b.Y-a.Y*b.X)
end
local function axes(p,y,r)
 p,y,r=math.rad(p),math.rad(y),math.rad(r)
 local P,Y,R=math.cos(p),math.cos(y),math.cos(r)
 p,y,r=math.sin(p),math.sin(y),math.sin(r)
 return v(P*Y,P*y,p),v(Y*p*r-y*R,y*p*r+Y*R,-P*r),v(-Y*p*R-y*r,-y*p*R+Y*r,P*R)
end
local function angles(a,b,c)
 return {Pitch=math.deg(math.atan(a.Z,math.sqrt(a.X*a.X+a.Y*a.Y))),Yaw=math.deg(math.atan(a.Y,a.X)),Roll=math.deg(math.atan(-b.Z,c.Z))}
end
local function offset(x,y,z,r,a,b,c)
 local p=r.vx local q=r.vy local t=r.vz
 a,b,c=a*r.s,b*r.l,c*r.h
 return x+a*p.X+b*q.X+c*t.X,y+a*p.Y+b*q.Y+c*t.Y,z+a*p.Z+b*q.Z+c*t.Z
end
local function quaternion(e)
 local hp,hy,hr=math.rad(-e[5])*.5,math.rad(e[6])*.5,math.rad(-e[7])*.5
 local a,b,c=math.cos(hr),math.cos(hp),math.cos(hy)
 local i,j,k=math.sin(hr),math.sin(hp),math.sin(hy)
 return {i*b*c-a*j*k,a*j*c+i*b*k,a*b*k-i*j*c,a*b*c+i*j*k}
end
local function interpolate(A,B,t)
 local q,u=A.q,B.q
 local d=q[1]*u[1]+q[2]*u[2]+q[3]*u[3]+q[4]*u[4]
 local a,b=1-t,t
 if math.abs(d)<.9995 then
  local h=math.acos(math.abs(d))
  a=math.sin((1-t)*h)/math.sin(h)
  b=math.sin(t*h)/math.sin(h)
 end
 if d<0 then b=-b end
 local x,y,z,w=q[1]*a+u[1]*b,q[2]*a+u[2]*b,q[3]*a+u[3]*b,q[4]*a+u[4]*b
 local n=2/(x*x+y*y+z*z+w*w)
 local r=angles(v(1-n*(y*y+z*z),n*(x*y+z*w),n*(x*z-y*w)),v(n*(x*y-z*w),1-n*(x*x+z*z),n*(y*z+x*w)),v(n*(x*z+y*w),n*(y*z-x*w),1-n*(x*x+y*y)))
 return blend(A[2],B[2],t),blend(A[3],B[3],t),blend(A[4],B[4],t),r.Pitch,r.Yaw,r.Roll,blend(A[8],B[8],t)
end
local function curve(seq,t)
 local k=1
 while k<#seq-1 and t>seq[k+1][1] do k=k+1 end
 local a,b=seq[k],seq[k+1]
 local span=b[1]-a[1]
 local u=sat((t-a[1])/span)
 local u2=u*u
 local u3=u2*u
 local p,q=1-3*u2+2*u3,3*u2-2*u3
 local m,n=span*(u-2*u2+u3),span*(u3-u2)
 local function component(j)
  return a.unit[j]*p+b.unit[j]*q+m*a.slope[j]+n*b.slope[j]
 end
 local out={0,component(1),component(2),component(3),0,0,0,component(4)}
 out.q={component(5),component(6),component(7),component(8)}
 return interpolate(out,out,0)
end
local function prepare(seq)
 for k,h in ipairs(seq) do
  local f=h.q
  local sign=1
  if k>1 then
   local v=seq[k-1].unit
   if v[5]*f[1]+v[6]*f[2]+v[7]*f[3]+v[8]*f[4]<0 then sign=-1 end
  end
  h.unit={h[2],h[3],h[4],h[8],sign*f[1],sign*f[2],sign*f[3],sign*f[4]}
 end
 for k,h in ipairs(seq) do
  h.slope={}
  local a,b=seq[k-1],seq[k+1]
  for j=1,8 do
   local value=0
   if a and b then
    local left=(h.unit[j]-a.unit[j])/(h[1]-a[1])
    local right=(b.unit[j]-h.unit[j])/(b[1]-h[1])
    if left*right>0 then value=2*left*right/(left+right) end
   end
   h.slope[j]=value
  end
 end
end
-- Virtual camera poses. Sampled in seconds and interpolated on the short
-- rotation arc. Positions are per weapon, including the two sight heights.
local hip={{0,61,11.16,-15.27,-.65,-94.72,-2.85,47.6},{0,61,11.43,-14.65,-1.8,-93.64,-.68,53.2}}
local ads={{0,54,0,-13.56,0,-90,0,51},{0,54,0,-13.38,0,-90,0,49}}
local drawSeq={
 {{0,53,17,-40,17,-75,14,61},{.20,49,9,-25,24,-89,11,58},{.48,57,7,-8,21,-96,-21,55},{.84,59,8,-8,16,-91,-19,54},{1.11,58,8,-10,9,-89,-22,54},{1.38,59,8,-8,4,-94,-20,52},{1.68,61,11,-15.9,2,-98,-5.8,48}},
 {{0,58,17,-36,18,-69,22,61},{.23,52,13,-21,8,-92,11,59},{.49,59,10,-10,-12,-104,-6,54},{.72,58,11,-10,-18,-106,-8,54},{1.0,60,11,-13,-5,-97,-5,54},{1.22,61,11.2,-14.5,-1,-93.8,-1.4,53.3}}}
local inspectSeq={
 {{.0},{.36,57,3,-11,-7,-129,-11,54},{.67,53,-2,-16,-19,-152,-16,60},{1.05,52,-.8,-13.8,-23,-159,-20,62},{1.83,52,-.6,-13.4,-19,-158,-18,62},{2.20,64,1,-10,-26,-108,-17,53},{2.60,73,-1,-1.4,-43,1,-116,48},{3.14,75,-1.6,-1.6,-42,1,-116,48},{3.70,75,-1.9,-1.6,-41,0,-115,48},{4.11,65,1,-8,-26,-90,-29,54},{4.52,60,9,-15,-3,-101,-6.3,49}},
 {{.0},{.38,57,2,-12,-4,-125,-8,57},{.64,54,-7,-15,-6,-151,-12,60},{1.01,54,-6.4,-13.6,-11,-158,-17,61},{1.83,55,-6.25,-13.3,-9,-157,-16,61},{2.13,62,-1,-11,-16,-110,-13,54},{2.50,73,-3,-.5,-51,-10,-106,46},{2.94,74,-3,-.6,-50,-11,-105,46},{3.35,73,-3,-.5,-50,-10,-105,46},{3.76,65,2,-9.5,-22,-91,-24,53},{4.03,60,10,-13,-3,-97,-3,53}}}
local reloadSeq={
 {{.0},{.32,59,9,-13,8,-97,-10,51},{.51,57,9,-10,17,-98,-16,54},{.81,56,9,-9,26,-104,-25,55},{1.12,57,10,-9,27,-105,-26,55},{1.37,57,9,-8,23,-103,-21,54},{1.52,57,10,-7,20,-102,-20,53},{1.62,56,9,-9,13,-98,-19,53},{1.93,57,10,-8,-29,-85,-23,55},{2.08,56,9,-9,-27,-84,-27,55},{2.25,57,10,-8,-24,-86,-27,54},{2.54,58,9,-10,-10,-94,-14,51},{2.83,61,11,-15.5,2,-98,-4,48}},
 {{.0},{.25,59,10,-13,4,-100,-9,54},{.45,58,10,-10,17,-107,-18,54},{.74,59,10,-8,33,-119,-35,54},{1.05,59,10,-8,34,-118,-35,54},{1.45,59,10,-8,33,-117,-34,53},{1.76,58,9,-8,30,-116,-29,53},{1.86,59,9,-9,18,-107,-22,53},{2.08,58,9,-7,-24,-92,-22,55},{2.24,57,9,-8,-24,-91,-25,55},{2.39,58,10,-8,-21,-91,-23,54},{2.67,59,10,-10,-9,-94,-14,54},{2.86,61,11,-14.2,-1,-94,-1.6,53}}}
for j=1,2 do
 hip[j].q=quaternion(hip[j]) ads[j].q=quaternion(ads[j])
 for _,s in ipairs({drawSeq[j],inspectSeq[j],reloadSeq[j]}) do
  if s~=drawSeq[j] then s[1]=hip[j] end
  if j==1 then
   local finish={table.unpack(hip[j])}
   finish[1]=s[#s][1] finish[3]=finish[3]-.29
   finish[4]=finish[4]+.44 finish[5]=finish[5]+1.18
   finish[6]=finish[6]-.7 finish[7]=finish[7]-.74
   s[#s]=finish
  end
  local final={table.unpack(hip[j])}
  final[1]=s==drawSeq[j] and (j==2 and 1.35 or 1.9) or s==inspectSeq[j] and weapons[j].inspect or 3
  s[#s+1]=final
  for _,e in ipairs(s) do e.q=quaternion(e) end
  prepare(s)
 end
end
-- The same nominal points on a forestock or sight move by very different
-- amounts near the edge of a wide lens. Reproject against the fitted poses.
-- Fade corrections using the gun axes, not a hard animation or FOV switch.
local correction={
 {
  {
   b=v(0.99533,-0.0827468,0.0497182), c=v(-0.0504851,-0.00720055,0.998699),
   {0.466308,-0.0107562,0.00989505,-0.0314405,0.000475009,-0.00642078,-0.068952,-0.0162396,-0.0287996},
   {0.700208,-0.000356912,0.00293612,-0.0193711,-0.0016557,-0.00903938,-0.0407298,-0.0149925,-0.0181409},
   {1,0,0,0,0,0,0,0,0},
   {1.30323,-0.0236753,0.00835424,0.0172379,0.0162662,0.0336928,0.0318068,0.0258463,0.0166862},
   {1.73205,-0.0774398,0.0284864,0.0303806,0.0631643,0.111586,0.0562207,0.0537213,0.0278076},
   {2.41421,-0.115944,0.0360442,0.029392,0.155299,0.241376,0.0694236,0.043127,0.0214108},
   {3.17159,-0.207847,0.0608722,0.0250565,0.250882,0.387018,0.0792219,0.0111319,0.000466763},
   {3.73205,-0.228428,0.0718481,0.0144251,0.312917,0.469115,0.0810814,-0.036784,-0.0171582},
  },
  {
   b=v(0.997932,-0.0631685,0.0118618), c=v(-0.0138715,-0.0314718,0.999408),
   {0.466308,-0.00582951,-0.00688011,-0.00195004,-0.00375844,-0.00820481,-0.0333292,-0.020763,0.00226136},
   {0.700208,0.00279503,-0.00161303,-2.73507e-05,-0.00613403,-0.0119635,-0.0183959,-0.0202905,0.00341875},
   {1,0,0,0,0,0,0,0,0},
   {1.30323,0.0371811,-0.000353823,0.000378319,-0.00104494,8.71239e-05,0.027926,-0.0051099,0.000475292},
   {1.73205,0.0662179,-0.0161268,-0.010783,0.0229002,0.0407584,0.0484806,0.0101059,-0.0144443},
   {2.41421,0.113489,-0.032293,-0.0400915,0.0748494,0.133983,0.0605532,0.0165579,-0.0493821},
   {3.17159,0.165262,-0.0147044,-0.0660152,0.117641,0.242814,0.0635531,-0.000498711,-0.0772304},
   {3.73205,0.201218,0.0115007,-0.0742951,0.134719,0.320371,0.0640587,-0.0223015,-0.0840125},
  },
 },
 {
  {
   b=v(0.211994,-0.92517,0.314831), c=v(-0.465349,0.187722,0.864992),
   {0.466308,0.0432386,-0.0143528,0.0127086,-0.0980003,-0.0285056,0.094238,-0.0276263,-0.0229598},
   {0.700208,-0.0103389,0.00181535,0.0105396,-0.0787352,0.0119627,0.0523348,-0.0077156,0.0207989},
   {1,0,0,0,0,0,0,0,0},
   {1.30323,0.0317996,-0.00745362,-0.00670067,0.0787308,-0.0246877,-0.0896422,0.00237902,-0.0307435},
   {1.73205,0.0695775,-0.0135229,-0.0106822,0.166873,-0.05519,-0.249807,0.00306928,-0.0611166},
   {2.41421,0.103471,-0.0137782,-0.0114369,0.257189,-0.0868354,-0.503629,0.00249443,-0.085911},
   {3.17159,0.120781,-0.0112683,-0.0101155,0.31317,-0.106218,-0.741018,0.00172982,-0.0984989},
   {3.73205,0.127711,-0.00979669,-0.00896346,0.339005,-0.115066,-0.888178,0.00132893,-0.103689},
  },
  {
   b=v(0.306513,-0.907569,0.287), c=v(-0.278709,0.202727,0.938735),
   {0.466308,0.175976,-0.0270601,0.0157338,-0.0766471,-0.0297612,0.174774,-0.0127691,-0.00847982},
   {0.700208,0.061812,0.00800695,0.00748359,-0.041759,0.00140627,0.115543,-0.000227563,-0.00156203},
   {1,0,0,0,0,0,0,0,0},
   {1.30323,-0.0137042,-0.0279032,-0.00504234,0.0430256,-0.0125251,-0.130293,-0.00175908,-0.00564205},
   {1.73205,-0.00664763,-0.0637481,-0.00847297,0.0944821,-0.0297668,-0.314793,-0.00383855,-0.016356},
   {2.41421,0.0109463,-0.0962498,-0.00938841,0.147885,-0.0476014,-0.576985,-0.00574193,-0.0289535},
   {3.17159,0.0242741,-0.112445,-0.00850097,0.181403,-0.0584352,-0.815154,-0.00680652,-0.0368093},
   {3.73205,0.0308807,-0.118611,-0.00764763,0.197171,-0.0634105,-0.962576,-0.00727314,-0.0403077},
  },
 },
 {
  {
   b=v(0.60897,-0.427808,0.667934), c=v(-0.277597,-0.903776,-0.325773),
   {0.466308,-0.00441938,-0.0413206,0.0603212,-0.095544,0.0561942,-0.183601,-0.0517495,0.0046938},
   {0.700208,-0.0083789,-0.0257359,0.0184665,-0.0467623,0.0287904,-0.0499713,-0.0210356,0.00899455},
   {1,0,0,0,0,0,0,0,0},
   {1.30323,0.0262443,0.023175,-0.00307506,0.0244418,-0.0162955,-0.0249753,0.0116557,-0.0230372},
   {1.73205,0.0779144,0.0416758,0.00192855,0.0284658,-0.01407,-0.143872,0.0200437,-0.0669549},
   {2.41421,0.144551,0.0192676,0.0130779,-0.0147877,0.0441471,-0.45646,0.0218957,-0.119985},
   {3.17159,0.175229,-0.0340811,0.0171817,-0.0714264,0.120662,-0.785838,0.0176765,-0.132545},
   {3.73205,0.185081,-0.0607188,0.01648,-0.0981111,0.157991,-0.966684,0.0149599,-0.131141},
  },
  {
   b=v(0.676962,-0.395251,0.620885), c=v(-0.378932,-0.910348,-0.166366),
   {0.466308,-0.105096,-0.0690104,0.0964133,-0.0775868,0.0915513,-0.298049,-0.0202077,-0.0323083},
   {0.700208,-0.0614714,-0.0342551,0.0298835,-0.0383508,0.0411335,-0.120587,-0.00784795,-0.00139319},
   {1,0,0,0,0,0,0,0,0},
   {1.30323,0.0588881,-0.00975533,-0.00988301,0.00887043,-0.0188312,0.069058,-0.00130304,-0.0294809},
   {1.73205,0.123792,-0.043531,-0.0176359,0.00854025,-0.0341005,0.0646949,-0.00477031,-0.090092},
   {2.41421,0.190848,-0.123503,-0.0233676,-0.00478003,-0.0303918,-0.156577,-0.00960689,-0.197302},
   {3.17159,0.203723,-0.338879,-0.0211151,-0.0721052,0.0689457,-0.670076,-0.0160962,-0.27278},
   {3.73205,0.199441,-0.48674,-0.0209064,-0.124859,0.155307,-1.01541,-0.0198107,-0.281902},
  },
 },
}

local function calibrate(a,b,c,X,Y,Z,f,scope)
 if math.abs(f-90)<.001 or scope>.999 then return X,Y,Z,0,0,1,1,1 end
 local zoom=math.tan(math.rad(f*.5))
 local d={0,0,0,0,0,0,0,0}
 for j,set in ipairs(correction) do
  local entry=set[S.gun]
  local angle=.78*dot(b,entry.b)+.22*dot(c,entry.c)
  local wt=smooth(1-(1-angle)/(j==1 and .035 or .115))*(1-smooth(scope))
  if wt>.00001 then
   local i=1
   while i<#entry-1 and entry[i+1][1]<zoom do i=i+1 end
   local l,h=entry[i],entry[i+1]
   local u=sat((zoom-l[1])/(h[1]-l[1]))
   for m=1,8 do d[m]=d[m]+wt*blend(l[m+1],h[m+1],u) end
  end
 end
 local axis,theta=unit(v(d[3],d[4],d[5]))
 local sn,cs=math.sin(theta),math.cos(theta)
 local function rotate(q)
  return add(add(v(q.X*cs,q.Y*cs,q.Z*cs),cross(axis,q),sn),axis,dot(q,axis)*(1-cs))
 end
 return rotate(X),rotate(Y),rotate(Z),d[1],d[2],math.exp(d[6]),math.exp(d[7]),math.exp(d[8])
end
function Rig.lens(x,y,z,p,yaw,r,lens,scope)
 local cam=S.cam
 local f=cam.FieldOfView or 90
 local view=S.pc.PlayerCameraManager
 if ok(view) and view.GetFOVAngle then
  local actual=view:GetFOVAngle()
  if type(actual)=="number" and actual>25 and actual<170 then f=actual end
 end
 if f~=f or f<25 or f>169 then f=90 end
 local lensRatio=math.tan(math.rad(f*.5))
 if S.layer then f=90 end
 -- The two cross axes of a viewmodel need a different projection from its
 -- long axis. Match the barrel's vanishing line, pivot about the bore and
 -- transport the transverse frame without a twist, even during inspection.
 local k=math.tan(math.rad(f*.5))/math.tan(math.rad(lens*.5))
 local a,b,c=axes(p,yaw,r)
 local q,len=unit(v(b.X,k*b.Y,k*b.Z))
 local function align(d)
  return unit(add(d,add(q,b),-dot(q,d)/(1+dot(b,q))))
 end
 local X=align(a)
 local Z=cross(X,q)
 local dy,dz,sx,sy,sz
 X,q,Z,dy,dz,sx,sy,sz=calibrate(a,b,c,X,q,Z,f,scope)
 local roll=angles(X,q,Z)
 local dist=S.gun==1 and .387 or .426+.044*smooth((f-118)/32)
 local s,l,h=.119*dist*k*sx,.119*dist*len*sy,.119*dist*k*sz
 local pivot=78*.119
 local center=v((x+pivot*c.X)*dist,(y+dy+pivot*c.Y)*dist*k,(z+dz+pivot*c.Z)*dist*k)
 local root=add(center,Z,-78*h)
 local data={vx=X,vy=q,vz=Z,s=s,l=l,h=h,k=k,dist=dist,rot=roll,f=f,lensRatio=lensRatio}
 return root.X,root.Y,root.Z,data
end
local function sleeve(m,wrist,endp,radius,twist)
 local axis,len=unit(add(endp,wrist,-1))
 if len<1 then return end
 local dir=math.deg(math.atan(axis.Y,axis.X))
 local pitch=math.deg(math.atan(axis.Z,math.sqrt(axis.X^2+axis.Y^2)))
 m:SetRelativeScale3D(v(len*.0106,radius,radius))
 place(m,wrist.X,wrist.Y,wrist.Z,pitch,dir,twist)
end
-- Bind positions in the palm frame. The first five points are the
-- metacarpals. Each digit has three independently oriented rigid links.
local Joints={}
do
 local base={{-9,49,27.8},{-10,51,13.1},{-10,49,-1.7},{-10,45,-15.8},{-14,9,14}}
 local width={5.95,6.21,5.91,5.14,7.20,5.86}
 local poses={
  open={
   {{-13,68,29},{-21,85,31},{-30,97,32}},
   {{-14,73,13},{-23,91,14},{-34,103,14}},
   {{-14,70,-2},{-23,85,-3},{-33,96,-4}},
   {{-15,62,-17},{-24,74,-19},{-34,82,-20}},
   {{-24,12,24},{-33,18,33},{-39,27,38}}
  },
  gaia={
   {{-29,60,28},{-47,60,28},{-58,55,28}},
   {{-30,62,13},{-49,61,13},{-62,55,13}},
   {{-29,61,-2},{-47,60,-2},{-59,55,-2}},
   {{-27,59,-16},{-42,59,-17},{-54,56,-17}},
   {{-24,12,22},{-37,17,29},{-47,18,41}}
  },
  front={
   {{-14,74,28},{-29,84,28},{-45,84,28}},
   {{-15,76,13},{-33,85,13},{-49,82,13}},
   {{-15,74,-2},{-32,84,-2},{-47,82,-2}},
   {{-13,66,-15},{-27,83,-15},{-41,83,-15}},
   {{-27,15,21},{-40,21,22},{-50,26,22}}
  },
  mag={
   {{-12,70,27},{-25,82,27},{-40,85,27}},
   {{-12,74,13},{-26,88,13},{-43,89,13}},
   {{-12,71,-2},{-24,87,-2},{-40,91,-2}},
   {{-12,63,-16},{-18,78,-16},{-30,87,-16}},
   {{-18,17,21},{-18,30,22},{-17,43,23}}
  },
  clip={
   {{-15,71,27},{-28,84,27},{-44,83,27}},
   {{-15,74,13},{-30,86,13},{-47,84,13}},
   {{-14,71,-2},{-28,85,-2},{-44,84,-2}},
   {{-14,63,-16},{-18,78,-16},{-31,84,-16}},
   {{-28,11,18},{-41,14,20},{-52,18,22}}
  },
  bolt={
   {{-16,69,28},{-33,75,27},{-46,69,27}},
   {{-20,71,13},{-38,74,13},{-51,64,13}},
   {{-20,68,-2},{-37,71,-2},{-49,62,-2}},
   {{-19,64,-15},{-32,72,-15},{-44,71,-15}},
   {{-27,15,20},{-36,28,19},{-37,41,17}}
  },
  lift2={
   {{-29,66,27},{-46,67,27},{-58,66,27}},
   {{-31,68,13},{-50,69,13},{-64,67,13}},
   {{-29,67,-2},{-47,68,-2},{-60,66,-2}},
   {{-25,63,-16},{-40,67,-16},{-52,65,-16}},
   {{-27,11,21},{-41,15,23},{-54,18,23}}
  },
  lift={
   {{-29,63,27},{-46,63,27},{-58,60,27}},
   {{-31,65,13},{-50,64,13},{-64,59,13}},
   {{-29,64,-2},{-47,64,-2},{-60,60,-2}},
   {{-25,60,-16},{-40,62,-16},{-52,59,-16}},
   {{-27,13,21},{-41,17,25},{-52,21,29}}
  }
 }
 -- Mirror of the index on the right hand, already in grip coordinates.
 local rootR={11,56,23}
 local extended={{13,77,28},{17,94,31},{22,108,30}}
 local poised={{14,77,26},{18,94,22},{27,105,21}}
 local pressed={{15,77,25},{22,95,22},{30,105,21}}
 local function mixture(a,b,c,x,y,z)
  return v(a.X*x+b.X*y+c.X*z,a.Y*x+b.Y*y+c.Y*z,a.Z*x+b.Z*y+c.Z*z)
 end
 local function span(r,a)
  return math.sqrt((r.s*a.X)^2+(r.l*a.Y)^2+(r.h*a.Z)^2)
 end
 local function wrist(h,r)
  -- A continuous rotation about the wrist, including the reverse inspection.
  local i,j=h.under,h.over
  local x,y,z,w=(j-i)*.5,(i-j)*.5,(i+j)*.5,1-(i+j)*.5
  local n=2/(x*x+y*y+z*z+w*w)
  local a,b,c=axes(h[4],h[5],h[6])
  local function rotate(i,j,k)
   local q=mixture(a,b,c,i,j,k)
   return mixture(r.vx,r.vy,r.vz,q.X,q.Y,q.Z),span(r,q)
  end
  local A,s=rotate(1-n*(y*y+z*z),n*(x*y+z*w),n*(x*z-y*w))
  local B,l=rotate(n*(x*y-z*w),1-n*(x*x+z*z),n*(y*z+x*w))
  local C,d=rotate(n*(x*z+y*w),n*(y*z-x*w),1-n*(x*x+y*y))
  return A,B,C,s,l,d
 end
 Joints.basis=wrist
 local function draw(group,i,origin,rot,scale,dirty)
  local localPose=S.layer.lib:MakeTransform(origin,rot,scale)
  assert(group:UpdateInstanceTransform(i,localPose,false,dirty,true),"glove joint pose")
 end
 local function digit(L,id,origin,A,B,C,s,l,d,start,p,q,amt)
  local prev=add(origin,mixture(A,B,C,s*start[1],l*start[2],d*start[3]))
  local plane=id==5 and mixture(A,B,C,0,-.93,.37) or C
  local x,y,z=start[1],start[2],start[3]
  local u,vv,w=x,y,z
  for j=1,3 do
   local a,b=p[j],q[j]
   local phase=id==6 and 0 or (.047*(2-j)-.022*(id-1))
   local progress=amt+4*amt*(1-amt)*phase
   local px,py,pz=a[1]-x,a[2]-y,a[3]-z
   local dx,dy,dz=b[1]-u,b[2]-vv,b[3]-w
   x,y,z=a[1],a[2],a[3]
   u,vv,w=b[1],b[2],b[3]
   local len=blend(math.sqrt(px*px+py*py+pz*pz),math.sqrt(dx*dx+dy*dy+dz*dz),progress)
   local i0,j0,k0=blend(px,dx,progress),blend(py,dy,progress),blend(pz,dz,progress)
   local gain=len/math.max(1,math.sqrt(i0*i0+j0*j0+k0*k0))
   local vec=mixture(A,B,C,i0*s*gain,j0*l*gain,k0*d*gain)
   local X,length=unit(vec)
   local Z=unit(cross(X,plane))
   if id==6 then Z=v(-Z.X,-Z.Y,-Z.Z) end
   local Y=cross(Z,X)
   local size=width[id]/6
   local function scale(q)
    return math.sqrt((s*dot(q,A))^2+(l*dot(q,B))^2+(d*dot(q,C))^2)
   end
   local breadth=scale(Y)
   -- Keep a minimum of material inside the hinge as the wrist rolls.
   local depth=math.max(.72*math.min(s,d),scale(Z))
   draw(L.links[j],id-1,prev,angles(X,Y,Z),v(length*.05,breadth*size,depth*size),id==6)
   prev=add(prev,vec)
  end
 end
 function Joints.frame(r)
  local L=S.layer
  local h=S.lastPose.hand
  local A,B,C,s,l,d=wrist(h,r)
  draw(L.nodes[3].mesh,0,h.base,angles(A,B,C),v(s,l,d),true)
  local kind=h[10]=="hold" and (S.gun==2 and "front" or "gaia") or h[10]
  if kind=="mag" and S.gun==2 then kind="clip" end
  if kind=="lift" and S.gun==2 then kind="lift2" end
  for i=1,5 do
   digit(L,i,h.base,A,B,C,s,l,d,base[i],poses.open[i],poses[kind][i],h[11])
  end
  local t=h.trigger
  local p,q,amt=extended,poised,math.min(1,2*t)
  if t>.5 then p,q,amt=poised,pressed,2*t-1 end
  digit(L,6,h.grip,r.vx,r.vy,r.vz,r.s,r.l,r.h,rootR,p,q,amt)
 end
end

Layer.joints=Joints.frame
-- First person only. The engine owns the skin and its materials. No assets
-- are serialized or remapped. A separate pose component drives the rifle.
local Native={}
do
 local function validSource(c)
  if not ok(c) or c:GetFName():ToString():lower()~="arms" then return false end
  local owner=c:GetOwner()
  return ok(owner) and owner:GetAddress()==S.id and ok(c.SkeletalMesh)
 end
 local function ownArms()
  local cls=StaticFindObject("/Script/Engine.SkeletalMeshComponent")
  if not ok(cls) or not S.pawn.GetComponentsByClass then return end
  local parts=S.pawn:GetComponentsByClass(cls)
  for i=1,#parts do
   local c=parts[i]
   if validSource(c) then return c end
  end
 end
 local function discover()
  local found,arm=pcall(function() return S.pawn.Arms end)
  if found and validSource(arm) then return arm end
  -- Some character variants do not publish Arms. Search the possessed
  -- character first. Keep the legacy lookup for incompatible bindings.
  found,arm=pcall(ownArms)
  if found and arm then return arm end
  for _,part in ipairs(FindAllOf("SkeletalMeshComponent") or {}) do
   if validSource(part) then return part end
  end
 end
 local function useLining(show)
  local L=S.layer
  if not L then return end
  for i=3,6 do local m=L.nodes[i].mesh if ok(m) then m:SetVisibility(show,false) end end
  for _,m in ipairs(L.links) do if ok(m) then m:SetVisibility(show,false) end end
 end
 function Native.unmask()
  local m=S.skin
  if m and m.muted then
   m.muted=nil
   if ok(m.src) and not m.src:IsVisible() then m.src:SetVisibility(true,false) end
  end
 end
 function Native.shutdown(abandon)
  local saved=S.skin
  if not abandon then
   Native.unmask()
   if saved and ok(saved.mesh) then saved.mesh:SetVisibility(false,false) end
  end
  S.skin=nil S.skinDue=nil S.skinBlocked=nil S.retrySkinAt=nil
 end
 local function scaled(x,k) return v(x.X*k,x.Y*k,x.Z*k) end
 local function project(a,b) return add(a,b,-dot(a,b)) end
 local function basis(x,y,z) return {x,y,z} end
 local function transform(a,p)
  local x,y,z=a[1],a[2],a[3]
  return v(x.X*p.X+y.X*p.Y+z.X*p.Z,x.Y*p.X+y.Y*p.Y+z.Y*p.Z,x.Z*p.X+y.Z*p.Y+z.Z*p.Z)
 end
 local function multi(a,b)
  return basis(transform(a,b[1]),transform(a,b[2]),transform(a,b[3]))
 end
 local function xyz(r)
  local x,y,z,w=r.X,r.Y,r.Z,r.W
  local t=2/(x*x+y*y+z*z+w*w)
  return basis(v(1-t*(y*y+z*z),t*(x*y+z*w),t*(x*z-y*w)),
    v(t*(x*y-z*w),1-t*(x*x+z*z),t*(y*z+x*w)),
    v(t*(x*z+y*w),t*(y*z-x*w),1-t*(x*x+y*y)))
 end
 local function bind(n,name)
  local idx=n.lookup[name] or n.lookup[name:lower()]
  assert(idx,"missing bone "..name)
  local b=n.mesh:GetBoneTransformByName(idx,1)
  return {id=idx,name=name,p=v(b.Translation.X,b.Translation.Y,b.Translation.Z),rot=xyz(b.Rotation)}
 end
 local names={"Index","Middle","Ring","Pinky","Thumb"}
 local function calibrate(n,side)
  local s=side=="Left" and 1 or -1
  local h={side=s,collar=bind(n,side.."Shoulder"),arm=bind(n,side.."Arm"),fore=bind(n,side.."ForeArm"),wrist=bind(n,side.."Hand"),digits={}}
  local _,u=unit(add(h.fore.p,h.arm.p,-1))
  local _,l=unit(add(h.wrist.p,h.fore.p,-1))
  assert(l>14 and l<49 and u>14 and u<48 and h.wrist.p.X*s>32,"incompatible arm proportions")
  h.u=u h.l=l
  for i,name in ipairs(names) do
   local finger={}
   for j=1,4 do
    local k=side.."Hand"..name..j
    local b=bind(n,k)
    local prior=j>1 and finger[j-1] or h.wrist
    assert(n.mesh:GetParentBone(b.id):ToString():lower()==prior.name:lower(),"incompatible chain")
    b.localP=add(b.p,prior.p,-1)
    finger[j]=b
   end
   if i~=5 then
    local p=finger[2].localP
    finger.spread=s*math.deg(math.atan(p.Y,p.X*s))
    assert(math.abs(finger.spread)<60,"incompatible finger axes")
    finger.unwind=basis(axes(0,-finger.spread,0))
   end
   h.digits[i]=finger
  end
  local ref=h.digits[2][1].localP
  assert(ref.X*s>6 and ref.X*s<20 and math.abs(ref.Z)<5,"unexpected hand rest pose")
  h.reach=ref.X*s
  return h
 end
 local function stage(n,src)
  local source=src.SkeletalMesh
  local count=src:GetNumBones()
  assert(count>=45 and count<=130 and src:GetNumMaterials()>=1 and src:GetNumMaterials()<=12,"unsupported arm layout")
  local m=n.mesh
  m:SetVisibility(false,false)
  -- create() bound the mesh before registration. Rebind a changed
  -- skin or an incomplete registration, never reset a good fresh one.
  if not n.fresh or not ok(m.SkeletalMesh) or m.SkeletalMesh:GetAddress()~=source:GetAddress() or m:GetNumBones()~=count then
   m:SetSkeletalMesh(source,true)
  end
  assert(ok(m.SkeletalMesh) and m.SkeletalMesh:GetAddress()==source:GetAddress() and m:GetNumBones()==count,"arm bind failed")
  n.address=nil n.lookup={}
  for i=0,count-1 do
   local id=m:GetBoneName(i)
   -- FName display casing depends on the first package loaded. Resolve
   -- by folded name and retain the original ID for the engine calls.
   local label=id:ToString():lower()
   assert(not n.lookup[label],"incompatible duplicate bone")
   n.lookup[label]=id
   -- UE can keep the previous component-space pose for equal bone counts.
   if not n.fresh then m:ResetBoneTransformByName(id) end
  end
  n.fresh=false
  n.hips=bind(n,"Hips") n.left=calibrate(n,"Left") n.right=calibrate(n,"Right")
  n.address=source:GetAddress() n.name=source:GetFullName()
  n.src=src n.mats={} n.drawn=false n.ratio=nil
  log("arm skeleton "..n.name.." bones="..count)
 end
 local function sync(n,c)
  local count=c:GetNumMaterials()
  local changed=false
  for i=0,count-1 do
   local m=c:GetMaterial(i)
   assert(ok(m),"skin material not ready")
   if n.mats[i]~=m:GetAddress() then
    n.mesh:SetMaterial(i,m) n.mats[i]=m:GetAddress() changed=true
   end
  end
  if changed then
   n.auto=false
   for i=0,count-1 do
    local mat=c:GetMaterial(i)
    if mat:GetFullName():lower():find("fov",1,true) then n.auto=true break end
   end
   n.ratio=nil
  end
  if changed then log("arm materials "..count.." "..c:GetMaterial(0):GetFullName()) end
 end
 local function create(src)
  local cls=StaticFindObject("/Script/Engine.PoseableMeshComponent")
  assert(ok(cls),"missing pose component")
  local owner=spawn(StaticFindObject("/Script/Engine.StaticMeshActor"))
  local root=owner.StaticMeshComponent
  root:SetMobility(2) root:SetCollisionEnabled(0)
  attach(owner,S.cam)
  place(root,0,0,0,0,0,0)
  local lib=S.layer.lib
  local id=lib:MakeTransform(v(0,0,0),{Pitch=0,Yaw=0,Roll=0},v(1,1,1))
  local m=owner:AddComponentByClass(cls,false,id,true)
  assert(ok(m),"pose pool unavailable")
  m:SetVisibility(false,false) m:SetMobility(2) m:SetCastShadow(false) m:SetCollisionEnabled(0)
  m:SetSkeletalMesh(src.SkeletalMesh,true)
  owner:FinishAddComponent(m,false,id)
  -- First-person materials shift vertices after frustum culling. Include the
  -- whole pair of arms in the bounds even for a narrow screen or ADS.
  -- TG_PostUpdateWork refreshes the pose after the pawn moves the rifle.
  if m.SetTickGroup then m:SetTickGroup(5) end
  m:SetBoundsScale(4.0)
  -- Use the skin's highest available LOD on this first-person copy only.
  if m.SetForcedLOD then m:SetForcedLOD(1) end
  local n={mesh=m,lib=lib,src=src,fresh=true}
  S.skin=n
  return n
 end
 local function refresh()
  local n=S.skin
  local c=n and n.src
  if not validSource(c) then c=discover() end
  if not c then
   if n then
    Native.unmask()
    if ok(n.mesh) then n.mesh:SetVisibility(false,false) end
    n.suspended=true n.drawn=false useLining(true)
   end
   return nil
  end
  local address=c.SkeletalMesh:GetAddress()
  if S.skinBlocked==address then return nil end
  S.skinBlocked=nil
  if not n or not ok(n.mesh) then Native.unmask() n=create(c) end
  if n.address~=address then
   Native.unmask()
   n.src=c n.address=nil
   stage(n,c)
  elseif not ok(n.src) or c:GetAddress()~=n.src:GetAddress() then
   Native.unmask()
   n.src=c n.mats={}
  end
  if n.muted and c:IsVisible() then n.muted=nil end
  sync(n,c)
  n.suspended=false
  return n
 end
 local one=v(1,1,1)
 local function put(n,b,pos,rot)
  local q=multi(rot,b.rot)
  local data=n.lib:MakeTransform(pos,angles(q[1],q[2],q[3]),one)
  n.mesh:SetBoneTransformByName(b.id,data,1)
 end
 local rad=math.pi/180
 -- Measured from an open hand, in degrees. Joint stops are applied *after*
 -- blending. The tip is driven by its preceding joint, not independently.
 local grasp={
  free={{9,15,10},{13,22,14},{16,26,16},{20,33,19},{-5,3,3}},
  gaia={{53,44,12},{52,48,14},{61,48,17},{59,49,22},{11,20,9}},
  front={{27,69,42},{34,72,42},{34,71,41},{35,68,45},{32,35,12}},
  lift={{53,43,19},{56,46,18},{64,47,16},{61,49,18},{16,24,17}},
  mag={{14,58,34},{17,62,36},{27,63,39},{36,61,42},{50,29,13}},
  bolt={{29,50,36},{33,55,45},{38,57,44},{39,58,42},{25,31,20}},
  right={{3,4,4},{37,67,39},{39,70,42},{41,66,39},{34,29,16}},
  fire={{8,34,17},{37,67,39},{39,70,42},{41,66,39},{34,29,16}}
 }
 local function bend(p,y,r)
  return basis(axes(p,y,r))
 end
 -- Every digit has its own hinge plane in the skin's bind pose. Open the
 -- fingers before crossing the receiver. Curl proximal joints first and let
 -- the distal joint follow the middle phalanx instead of snapping it shut.
 local fan={6,1,-4,-9}
 local closeFan={2.6,.5,-2.3,-4.5}
 local lag={.005,.037,.061,.084,.036}
 local function fingers(n,chain,pose,origin,family,flex)
  local sign=chain.side
  if chain.lastGrip==family and chain.lastFlex==flex then return end
  local base=sign==1 and grasp.free or grasp.right
  local goal=grasp[family]
  local stop=sign==-1 and chain.lastGrip==family and 1 or 5
  for i=1,stop do
   local finger=chain.digits[i]
   local from,to=base[i],goal[i]
   local location=origin
   local last=pose
   local q=sign==1 and flex or (i==1 and flex or 1)
   local weight=4*q*(1-q)
   local middle=0
   for j=1,3 do
    local bone=finger[j]
    location=add(location,transform(last,bone.localP))
    local u=q+weight*((j==1 and .048 or j==2 and .01 or -.052)-lag[i])
    local c=blend(from[j],to[j],u)
    local inc
    local k=chain.tune
    local hold=sign==1 and flex or 1
    if i==5 then
     local opening=(family=="lift" or family=="gaia") and flex or 0
     local pitch=-c*sign*(.58-.41*opening)
     local yaw=-c*sign*(.43-.86*opening)
     local roll=c*(.72-.51*opening)
     if j==1 then
      pitch=pitch+hold*(k[7] or 0)
      yaw=yaw+hold*(k[8] or 0)
      roll=roll+hold*(k[9] or 0)
     elseif j==2 then
      pitch=pitch+hold*(k[14] or 0)
      yaw=yaw+hold*(k[15] or 0)
     end
     inc=bend(pitch,yaw,roll)
    else
     local offset=i==1 and (k[13] or 0) or i==4 and (k[12] or 0) or 0
     if i==1 and sign<0 then
      c=c+offset*(j==1 and 1 or .35)
     else
      c=c+hold*((j==1 and (k[10] or 0) or (k[11] or 0)*(j==3 and .55 or 1))+offset*(j==1 and 1 or .5))
     end
     c=math.min(j==1 and 75 or j==2 and 93 or 60,math.max(0,c))
     if j==2 then middle=c
     elseif j==3 then c=math.min(c,.72*middle+3) end
     local yaw=finger.spread
     if j==1 then
      yaw=sign*blend(fan[i],closeFan[i],sign==1 and flex or 1)
     end
     inc=multi(bend(-sign*c,yaw,0),finger.unwind)
    end
    last=multi(last,inc)
    put(n,bone,location,last)
   end
  end
  chain.lastGrip=family chain.lastFlex=flex
 end

 -- Transport the rest frame by the shortest swing. Projecting hand-up on
 -- the upper arm used to reverse the sleeve at the inspection crossover.
 local function carry(from,to,normal)
  return unit(add(normal,add(from,to),-dot(normal,to)/math.max(.0001,1+dot(from,to))))
 end
 local function armBasis(first,last,X,z)
  local ref=unit(add(last.p,first.p,-1))
  local bz=unit(project(v(0,0,1),ref))
  local by=cross(bz,ref)
  local y=cross(z,X)
  local function col(x,b,c) return add(add(scaled(X,x),y,b),z,c) end
  return basis(col(ref.X,by.X,bz.X),col(ref.Y,by.Y,bz.Y),col(ref.Z,by.Z,bz.Z))
 end
 -- Continuous at the soft stop, with unit derivative on entry.
 local function bound(angle,neg,pos)
  local lim=(angle<0 and neg or pos)*rad
  local t=math.abs(angle)-.66*lim
  if t<=0 then return angle end
  return (angle<0 and -1 or 1)*lim*(1-.34*math.exp(-t/(.34*lim)))
 end
 local function solve(n,chain,hand,wp)
  local side=chain.side
  local goal=v(6,-side*23,-29)
  local dir,reach=unit(add(wp,goal,-1))
  local u,l=chain.u,chain.l
  reach=math.min(u+l-1.35,math.max(math.abs(u-l)+3,reach))
  local pole=unit(project(v(-.14,-side*.77,-1),dir))
  local along=(l*l+reach*reach-u*u)/(2*reach)
  local height=math.sqrt(math.max(0,l*l-along*along))
  local favored=unit(add(scaled(dir,along),pole,-height))
  local forward=scaled(hand[1],side)
  local y,z=dot(favored,hand[2]),dot(favored,hand[3])
  local x=dot(forward,favored)
  local mag=math.sqrt(y*y+z*z)
  local amount=math.atan(mag,x)/math.max(.0001,mag)
  -- Separate deviation from flexion, and taper the range for combined motion.
  y=math.sin(bound(amount*y,21,26))
  z=math.sin(bound(amount*z,40,43))
  -- Keep the shooting elbow outside the stock as the rifle rotates.
  if side<0 then
   local cap=S.gun==1 and -.09 or -.29
   z=.5*(z+cap-math.sqrt((z-cap)^2+.004))
  end
  local k=1/math.sqrt(1+1.18*y*y*z*z)
  y,z=y*k,z*k
  local fore=add(add(scaled(forward,math.sqrt(math.max(0,1-y*y-z*z))),hand[2],y),hand[3],z)
  local elbow=add(wp,fore,-l)
  -- When turning the palm up, lower the shoulder before the end of
  -- the sleeve would come into the lower part of the camera frustum.
  if side>0 then
   local lower=smooth((elbow.X-44)/26)
   goal.Z=goal.Z-23*lower
  end
  local top=unit(add(elbow,goal,-1))
  local c=dot(top,fore)
  local angle=math.acos(math.min(1,math.max(-1,c)))
  local limited=angle
  if angle>126*rad then limited=(126+12*(1-math.exp(-(angle/rad-126)/12)))*rad
  elseif angle<12*rad then limited=(8+4*math.exp((angle/rad-12)/4))*rad end
  if limited~=angle then
   local tangent=project(top,fore)
   if dot(tangent,tangent)<1e-7 then tangent=project(pole,fore) end
   top=add(scaled(fore,math.cos(limited)),unit(tangent),math.sin(limited))
  end
  local shoulder=add(elbow,top,-u)
  local z1=carry(forward,fore,hand[3])
  local z2=carry(fore,top,z1)
  local upper=armBasis(chain.arm,chain.fore,top,z2)
  put(n,chain.collar,add(shoulder,transform(upper,add(chain.collar.p,chain.arm.p,-1))),upper)
  put(n,chain.arm,shoulder,upper)
  put(n,chain.fore,elbow,armBasis(chain.fore,chain.wrist,fore,z1))
  put(n,chain.wrist,wp,hand)
 end

 -- Offsets in the native skeleton's units. Grip rotations pivot inside the
 -- palm, so the knuckles stay close to the point of support. A new grip
 -- starts with zero weight while the fingers are open.
 -- x/y/z, palm pitch/yaw/roll, thumb base pitch/yaw/roll, MCP/PIP,
 -- little and index curls, thumb second joint pitch/yaw.
 local seats={
  {
   rear={-0.5962,0.4601,-0.138,-1.2605,-0.736,-1.4446,-2.0133,-7.5664,-7.6772,-1.3894,-1.2129,-3.6107,-1.9558,-1.5856,-4.0568},
   mag={1.0007,-0.7124,-2.5756,4.7705,-0.9184,1.2555,-16.0718,5.084,11.777,-6.5708,-6.017,0.0396,-2.4059,-5.9356,-4.2105},
   bolt={-1.4277,-1.7897,-5.0208,1.7841,1.7671,2.0662,0.9761,0.4245,-0.5381,-0.6701,0.4961,0.7576,0.8666,0.1359,-0.0224},
   hold={-0.1845,0.5824,0.5076,-0.7831,4.5944,0.8877,-2.1055,0.3943,0.353,-0.121,-0.1445,-3.676,-0.2795,-1.2317,0.7519},
   lift={0.1731,0.0298,0.4808,-0.2032,-0.1089,-0.243,-1.6993,1.027,-0.6845,-0.1071,0.0923,-0.1573,-1.3943,-0.6124,0.6577}
  },
  {
   rear={-1.4841,-1.3808,-1.1019,-9.5646,-4.0856,-4.0282,19,-17.8426,11.7467,-9,-9,-6.5229,-4.2452,-8.131,8.0184},
   mag={2.4361,-1.3575,-3.3522,-1.2681,2.4985,-1.0401,-2.5511,-3.6947,3.5546,0.8573,1.6627,0.7459,0.6878,-1.1251,-1.228},
   bolt={3.2531,3.2901,-6.3289,18.4503,-19.7382,5.6734,2.4967,0.9413,-7.8329,-9,8.9122,9,0.4218,-0.0109,-0.0092},
   hold={-0.8811,-1.2692,-0.6615,-0.6906,-3.9899,-3.6748,-9.2193,2.6497,2.8271,-3.6624,-3.9887,1.0561,2.0055,-2.0451,1.2411},
   lift={0.7344,0.0869,-0.6584,2.7681,1.246,0.5368,-4.0364,5.3971,-4.5548,-2.2744,-1.495,2.0194,-1.8899,0.0468,1.5615}
  }
 }
 local function contact(ch,pose,p,r,key,weight)
  local k=seats[S.gun][key]
  if ch.tune~=k then ch.lastGrip=nil end
  ch.tune=k
  local amount=weight
  local rot=multi(pose,bend(k[4]*amount,k[5]*amount,k[6]*amount))
  local anchor=scaled(ch.digits[2][1].localP,.70)
  local changed=add(transform(pose,anchor),transform(rot,anchor),-1)
  p=add(p,changed)
  p=add(add(add(p,r.vx,amount*k[1]),r.vy,amount*k[2]),r.vz,amount*k[3])
  return rot,p
 end
 local function animate(n,r,h)
  local unitScale=.119*r.dist*r.k*4.58
  if not n.drawn then
   n.left.lastGrip=nil n.right.lastGrip=nil
   put(n,n.hips,v(-4,0,-86),basis(axes(0,-90,0)))
  end
  local lensRatio=n.auto and 1 or r.lensRatio
  if n.ratio~=lensRatio or n.scale~=unitScale then
   n.mesh:SetRelativeScale3D(v(unitScale,lensRatio*unitScale,lensRatio*unitScale))
   n.scale=unitScale n.ratio=lensRatio
  end
  local a,b,c=Joints.basis(h,r)
  local hand=basis(b,c,a)
  local left=scaled(h.base,1/unitScale)
  local family=h[10]=="hold" and (S.gun==1 and "gaia" or "front") or h[10]
  local f=h[11]
  -- The barrel is foreshortened by the sight lens. Preserve real finger
  -- lengths and shift contact along the weapon as it turns in the hand.
  local relative=r.l/r.s
  local d=relative-.6
  local recon=S.gun==2
  local y,z,x=0,0,0
  if family=="gaia" then y=-1.36-.28*d z=1.1+.16*d x=-1.13+.94*d
  elseif family=="lift" then y=recon and .36-.1*d or -.85*d z=recon and -.9 or -.7 x=recon and -1.45-.12*d or -1.73
  elseif family=="front" then y=18.2*relative-n.left.reach-.18-1.95*d z=.78+1.44*d x=.4+2.14*d
  elseif family=="mag" then y=(recon and 18.4 or 16.7)*relative-n.left.reach+(recon and -1.34+.63*d or -2.86-.1*d)
   z=recon and 1.48 or -3.65 x=recon and -3.92-.87*d or -2.67
  elseif family=="bolt" then y=2-10*relative+(recon and 1.5 or .97)
   z=recon and 3.51 or 2.8 x=recon and -3.03 or .8 end
  left=add(add(add(left,b,y*f),c,z*f),a,x*f)
  -- Give the open hand room to clear the foregrip and the magazine lip.
  -- Distances vanish at either end so the hand never jumps on contact.
  local mode=S.lastPose.mode
  if mode=="hold" and S.recover then mode=S.recover.mode end
  if f>0 and f<1 then
   local u,vv,w=0,0,0
   if family=="gaia" then
    if mode=="reload" then u,vv,w=.5,3.16,-4.96
    elseif mode=="inspect" then u,vv,w=4.9,1,-5 end
   elseif family=="front" then
    if mode=="inspect" then u,vv,w=.28,-4.5,-1.78
    elseif mode=="reload" then u,vv,w=1.86,0,-2.83
    else u,vv,w=1.7,-1.07,-1.06 end
   elseif family=="mag" then
    if recon then u,vv,w=1.76,-2.2,-2.4 else u,vv,w=6.2,.1,-2.28 end
   elseif family=="bolt" and not recon then
    if mode=="draw" then u,vv,w=2.89,-1.1,-1.15 else u,vv,w=1.45,-.46,-1.01 end
   elseif family=="lift" then
    if recon then u,vv,w=-1.68,-.2,.62 else u,vv,w=-1.52,-1.13,1.51 end
   end
   local arc=4*f*(1-f)
   left=add(add(add(left,r.vx,u*arc),r.vy,vv*arc),r.vz,w*arc)
  end
  hand,left=contact(n.left,hand,left,r,h[10],f)
  if not recon then
   -- Trace a wider arc below the branching fore-end. Clear both the
   -- lower ridge at the fingertip and the rear spur near the knuckles.
   local pivot=h.under
   local pass=4*pivot*(1-pivot)
   local near=11*pass*pivot^11
   local edge=33*pass*pivot^33
   local bolt=family=="bolt" and f or 0
   local dx,dy,dz
   if mode=="inspect" then
    dx=2.01*pass+1.26*near-2.10*edge
    dy=-3.17*near-.74*edge
    dz=-1.91*pass-1.96*near-.31*edge
   elseif mode=="draw" then
    dx=.78*pass-.42*near-.36*edge+.21*bolt
    dy=.07*pass+.07*near+.04*edge-.03*bolt
    dz=-1.18*pass+.23*near+.02*edge+.38*bolt
   else
    dx=1.35*pass-1.33*near-.18*edge+1.72*bolt
    dy=-.45*pass+.14*near+.10*edge+.2*bolt
    dz=-2*pass-.16*near-.03*edge+.78*bolt
   end
   left=add(add(add(left,r.vx,dx),r.vy,dy),r.vz,dz)
   if family=="lift" then
    local knuckles=12*pivot*f^5
    left=add(add(left,r.vx,-1.12*knuckles),r.vz,.75*knuckles)
   elseif family=="mag" then
    left=add(add(left,r.vx,.53*f),r.vy,-.32*f)
   end
  elseif family=="mag" then
   left=add(add(left,r.vx,1.04*f),r.vy,-.08*f)
  elseif mode=="reload" and family=="front" then
   local thumb=4*f*(1-f)
   left=add(add(left,r.vx,1.31*thumb),r.vz,-1.9*thumb)
  elseif family=="lift" then
   local amount=f*smooth((1-f)*72)
   left=add(add(left,r.vx,-1.56*amount-.36*f),r.vz,.6*amount)
  end
  solve(n,n.left,hand,left)
  fingers(n,n.left,hand,left,family,f)
  local rightHand=basis(scaled(r.vy,-1),r.vz,scaled(r.vx,-1))
  local k=(S.gun==2 and 80 or 82)*r.l/unitScale
  local right=add(scaled(h.grip,1/unitScale),r.vy,k-n.right.reach+(recon and -2.41+.81*d or -.66-1.06*d))
  right=add(add(right,r.vx,recon and 3.38+1.99*d or 1.36+2.88*d),r.vz,recon and -3.18+2.42*d or .35+.68*d)
  rightHand,right=contact(n.right,rightHand,right,r,"rear",1)
  if recon then
   local thumb=smooth((relative-.79)/.17)
   right=add(add(right,r.vx,-1.03*thumb),r.vy,-.21*thumb)
  end
  solve(n,n.right,rightHand,right)
  fingers(n,n.right,rightHand,right,"fire",h.trigger)
  if not n.drawn then
   useLining(false) n.mesh:SetVisibility(true,false)
   n.drawn=true
   log("native skin ready "..current().id)
  end
  if not n.muted and ok(n.src) and n.src:IsVisible() then n.src:SetVisibility(false,false) n.muted=true end
 end
 local function render(r)
  local n=S.skin
  if not S.skinDue or S.clock>=S.skinDue then
   n=refresh()
   S.skinDue=S.clock+(n and .35 or 2.5)
  end
  if not n or not n.address or S.skinBlocked or n.suspended then return false end
  if not ok(n.mesh) or not ok(n.src) then
   if n.drawn then
    Native.unmask()
    if ok(n.mesh) then n.mesh:SetVisibility(false,false) end
    n.drawn=false useLining(true)
    S.skinDue=nil
   end
   return false
  end
  animate(n,r,S.lastPose.hand)
  return true
 end
 function Layer.native(r)
  local good,result=pcall(render,r)
  if good then S.retrySkinAt=nil return result end
  local n=S.skin
  local reason=tostring(result)
  if n and n.drawn and reason:find("process_lua_function",1,true) then
   -- Avoid re-entering UE bindings on a failing stack. Retry the next
   -- distinct frame using last frame's visible pose, once per incident.
   if not S.retrySkinAt or S.clock>S.retrySkinAt+.2 then
    S.retrySkinAt=S.clock n.left.lastGrip=nil n.right.lastGrip=nil
    S.skinDue=nil
    return true
   end
  end
  pcall(Native.unmask)
  if n then
   if ok(n.mesh) then n.mesh:SetVisibility(false,false) end
   n.drawn=false n.fresh=false n.address=nil
   if (reason:find("incompatible",1,true) or reason:find("missing bone",1,true) or reason:find("unexpected hand",1,true) or reason:find("unsupported arm",1,true)) and ok(n.src) and ok(n.src.SkeletalMesh) then
    S.skinBlocked=n.src.SkeletalMesh:GetAddress()
   end
  end
  S.skinDue=S.clock+1
  useLining(true)
  warnOnce("native fallback "..tostring(result))
  return false
 end
end

local function grip(t,mode,gx,gy,gz,rot,dx,dy,dz)
 local recon=S.gun==2
 local x,y,z=recon and 32 or 36,recon and 4 or 63,recon and 0 or 26
 local p,yw,r=0,0,0
 local family,curl="hold",1
 local side,turn,arch=0,0,0
 local under,over=recon and 0 or 1,0
 if S.layer then x,y,z=recon and 35 or 38,recon and 3 or 95,recon and 3 or 22 end
 if mode=="reload" then
  local out=recon and .47 or .51
  local put=recon and 1.77 or 1.52
  local bolt=recon and 2.085 or 1.93
  local grab=smooth((t-.07)/(out-.07))
  local rack=smooth((t-put-.062)/(bolt-put-.062))
  local release=smooth((t-2.29)/.52)
  local a=grab*(1-rack)
  local b=rack*(1-release)
  local pass=4*(grab*(1-grab)+rack*(1-rack)+release*(1-release))
  local pull=63*smooth((t-bolt)/.104)*(1-smooth((t-bolt-.129)/.118))
  local magx,magy,magz=32+dx,(recon and -118 or -58)+dy,(recon and -38 or -34)+dz
  local bx,by,bz=36,(recon and -117 or -49)-pull,76
  if S.layer then
   magx,magy,magz=(recon and 36 or 40)+dx,(recon and -116 or -39)+dy,(recon and -30 or -29)+dz
   bx,by,bz=36,(recon and -117 or -49)-pull,recon and 99 or 91
  end
  under=under*(1-grab+release)
  x=x+a*(magx-x)+b*(bx-x)+52*pass
  y=y+a*(magy-y)+b*(by-y)-21*pass
  z=z+a*(magz-z)+b*(bz-z)-32*4*grab*(1-grab)+24*4*release*(1-release)
  p=-12*pass-12*b yw=-10*pass r=11*pass
  if a>.48 then family="mag" curl=smooth((a-.48)/.48)
  elseif b>.48 then family="bolt" curl=smooth((b-.48)/.48)
  else curl=1-smooth((a+b)/.43) end
  arch=pass*.6+b*.58
  if S.layer then
   -- Leave the magazine before reaching over the top rail.
   p=-6*pass-4*b yw=-6*pass r=9*pass-25*b
   if a>.51 then family="mag" curl=smooth((a-.51)/.45)
   elseif b>.49 then family="bolt" curl=smooth((b-.49)/.48)
   else family="hold" curl=1-smooth((a+b)/.46) end
   z=z+16*4*rack*(1-rack)
   if not recon then z=z-536*(a+b)*(1-a-b)^5 end
   local t0=math.min(1,a+b)
   local escape=4*t0*(1-t0)
   if recon then
    y=y+142*t0*(1-t0)^6+9*4*rack*(1-rack)
    x=x+22*escape+14*4*rack*(1-rack)+119*rack*(1-rack)^8
    z=z-217*rack*(1-rack)^8
    z=z-31*t0*(1-t0)^3
    if a<.48 and b<.48 then curl=1-smooth(t0/.29) end
   end
  end
 elseif mode=="draw" then
  local up=smooth(t/.39)*(1-smooth((t-(recon and .44 or .86))/(recon and .39 or .66)))
  local from=1-smooth(t/.48)
  x=x+up*32+from*71 y=y-up*(recon and 38 or 117)-from*112
  z=z+up*(recon and 14 or 43)-from*110
  if up>.50 and not recon then family="bolt" curl=.91*smooth((up-.50)/.50)
  else curl=1-smooth(math.max(up,from)/.49) end
  p=-up*7 yw=-up*7 r=from*14
  arch=up
  under=under*(1-math.max(from,up))
  if S.layer then
   x=x-27*up+30*4*up*(1-up)
   if not recon then z=z-430*up*(1-up)^4 end
   if not recon then z=z+23*up y=y-21*up r=r-19*up
   else x=x+32*up y=y+45*up+42*up*(1-up) z=z-17*up end
  end
 elseif mode=="inspect" or (mode=="hold" and S.recover and S.recover.mode=="inspect" and S.recover.hand and S.layer) then
  local back=recon and 3.37 or 3.69
  turn=smooth((t-(recon and 1.86 or 1.90))/(recon and .62 or .70))*(1-smooth((t-back)/(recon and .68 or .81)))
  side=smooth(t/.52)*(1-smooth((t-1.82)/.53))
  if mode=="hold" then
   turn=S.recover.hand[8]*(1-S.recover.mix)
   side=S.recover.hand[7]*(1-S.recover.mix)
  end
  local open=4*turn*(1-turn)
  x=blend(x,48,turn)+52*open
  y=blend(y,25,turn)-10*open
  z=blend(z,recon and 120 or 122,turn)+24*open
  yw=-5*open
  if turn>.50 then family="lift" curl=smooth((turn-.50)/.46)
  else curl=1-smooth(turn/.45) end
  arch=turn
  under=under*(1-turn) over=turn
  if S.layer then
   x=x-7*turn+11*open y=y+12*turn
   z=z+(recon and 7 or 8)*turn+12*open
   local cross=smooth((turn-.19)/.50)
   local raise=smooth((1-turn)/.29)
   if recon then
    x=blend(35,41,turn)+67*smooth(turn/.25)*smooth((1-turn)/.40)
    y=blend(3,37,cross)+12*smooth(turn/.09)*(1-smooth((turn-.14)/.20))
    z=blend(3,127,cross)+55*cross*raise
    over=cross
    if turn<.50 then curl=1-smooth(turn/.22) end
   else
    z=z+58*cross*smooth((1-turn)/.155)-315*turn*(1-turn)^9
   end
  end
 end
 -- When a shot breaks an inspection, use the same eased clock on the
 -- wrist as on the receiver. Release before changing the grasp axis.
 if S.recover and S.recover.hand and not (mode=="hold" and S.recover.mode=="inspect" and S.layer) then
  local h=S.recover.hand
  local u=S.recover.mix
  under,over=blend(h.under,under,u),blend(h.over,over,u)
  x,y,z=blend(h[1],x,u),blend(h[2],y,u),blend(h[3],z,u)
  p,yw,r=blend(h[4],p,u),blend(h[5],yw,u),blend(h[6],r,u)
  side,turn,arch=blend(h[7],side,u),blend(h[8],turn,u),blend(h[9],arch,u)
  if family==h[10] then curl=blend(h[11],curl,u)
  elseif u<.5 then family=h[10] curl=h[11]*(1-2*u)
  else curl=curl*(2*u-1) end
  x=x+28*(4*u*(1-u))*h[8]
 end
 S.lastPose.hand={x,y,z,p,yw,r,side,turn,arch,family,curl,under=under,over=over}
 local n=math.floor(curl*5+.5)
 local which=n==0 and "open" or (n==5 and family or family..n)
 if S.layer then
  S.handPose=which
 elseif which~=S.handPose then
  if not ok(S.grips[which]) then S.grips[which]=asset("Glove_"..S.handNames[which]) end
  if ok(S.grips[which]) and ok(S.fabric) and S.left:SetStaticMesh(S.grips[which])~=false then
   S.left:SetMaterial(0,S.fabric) S.handPose=which
  end
 end
 if not S.layer then place(S.left,x,y,z,p,yw,r) end
 local pose=mode=="hold" and (S.clock-S.shot<.23 or (S.zoom or 0)>.6) and "trigger" or "right"
 if S.layer then S.finger=pose
 elseif pose~=S.finger then
  if not ok(S.grips[pose]) then S.grips[pose]=asset("Glove_"..S.handNames[pose]) end
  if ok(S.grips[pose]) and ok(S.fabric) and S.right:SetStaticMesh(S.grips[pose])~=false then
   S.right:SetMaterial(0,S.fabric) S.finger=pose
  end
 end
 local rx,ry,rz=-32,(recon and -234 or -213),0
 if S.layer then rx=-36 ry=recon and -232 or -220 end
 local l=v(offset(gx,gy,gz,rot,x,y,z))
 local b=v(offset(gx,gy,gz,rot,rx,ry,rz))
 local hand=S.lastPose.hand
 hand.base=l hand.grip=b
 local age=S.clock-S.shot
 -- Settle close to the trigger during a burst, then extend smoothly.
 local dt=math.min(.07,math.max(0,S.clock-(S.flexAt or S.clock)))
 local hold=mode=="hold" and math.max(smooth(S.zoom or 0),1-smooth((age-.165)/.155)) or 0
 local squeeze=1-smooth((age-.028)/.073)
 local goal=mode=="hold" and .5*(hold+squeeze) or 0
 local prev=S.flex or 0
 hand.trigger=blend(prev,goal,1-math.exp(-dt*(goal>prev and 57 or 32)))
 if math.abs(hand.trigger-goal)<.0001 then hand.trigger=goal end
 S.flex=hand.trigger S.flexAt=S.clock
 if S.skin and S.skin.drawn then return end
 place(S.right,rx,ry,rz,0,0,0)
 local d,k=rot.dist,rot.k*rot.dist
 local wide=smooth((rot.f-90)/60)
 local thick=.119*k*(.94-.19*wide)
 sleeve(S.armL,l,v((24+9*wide)*d,(-11-17*side-3*arch)*k,(-29+6*side-3*turn)*k),thick,16+14*side-31*turn)
 sleeve(S.armR,b,v((16+8*wide)*d,(27+4*side)*k,(-28+4*side)*k),thick,-23+16*turn)
end
-- An isolated slow world frame should not skip the whole magazine seat or
-- recoil crest. Keep gameplay on world time. Only smooth the visible age.
function Rig.presentation(track,start,now)
 local elapsed=now-start
 if elapsed<0 or elapsed>6 then return elapsed end
 local a=S[track]
 if not a or start~=a.start or now<a.world or now-a.world>.31 then
  S[track]={start=start,world=now,shown=elapsed}
  return elapsed
 end
 local dt=now-a.world
 if dt<=0 then return a.shown end
 local catch=elapsed-a.shown
 local advance=math.min(catch,dt*1.46)
 if dt>math.max(.035,(a.last or .040)*1.5) then
  advance=math.min(advance,track=="recoilTime" and .028 or .034)
 end
 a.shown=math.min(elapsed,a.shown+advance)
 a.world=now
 a.last=dt
 return a.shown
end

function Rig.reset(abandon)
 S.motionTime=nil S.recoilTime=nil S.flex=nil S.flexAt=nil S.tailShot=nil S.bufferShot=nil S.scaleS=nil S.scaleL=nil S.recover=nil
 if not abandon and S.fov and ok(S.cam) and (not S.applied or math.abs(S.cam.FieldOfView-S.applied)<.05) then
  pcall(function() S.cam:SetFieldOfView(S.fov) end)
 end
 S.applied=nil S.fov=nil S.adsCut=nil S.zoom=0 S.zoomAt=nil S.scope=false S.sightAt=nil S.adsHeld=nil
 S.traceLength=nil S.tracer=nil S.aimLock=nil S.anim=nil S.lastPose=nil S.switchAt=nil
end
function Rig.aim(pressed,force)
 if force then S.bufferShot=nil end
 local t=S.clock
 local dt=math.min(.05,math.max(0,t-(S.zoomAt or t)))
 S.zoomAt=t
 local aim=pressed and not force and not S.reload and not S.panel and not S.typing
 if aim and not S.scope then
  S.scope=true S.inspect=nil S.adsCut=S.draw+1.91 Audio.play("In")
 elseif not aim and S.scope then
  S.scope=false
  if not force and not S.reload then Audio.play("Out") end
 end
 local old=S.zoom or 0
 S.zoom=force and 0 or sat(old+(aim and dt/.24 or -dt/.26))
 local changed=false
 if S.fov and S.applied and ok(S.cam) and type(S.cam.FieldOfView)=="number" and math.abs(S.cam.FieldOfView-S.applied)>.08 and S.cam.FieldOfView>=50 and S.cam.FieldOfView<=150 then
  S.fov=S.cam.FieldOfView changed=true
 end
 if (S.zoom~=old or changed) and ok(S.cam) then
  if not S.fov and type(S.cam.FieldOfView)=="number" and S.cam.FieldOfView>35 and S.cam.FieldOfView<160 then S.fov=S.cam.FieldOfView end
  if S.fov then
   S.applied=S.fov*(1-.159*smooth(S.zoom))
   pcall(function() S.cam:SetFieldOfView(S.applied) end)
   if S.zoom==0 then S.fov=nil S.applied=nil end
  end
  if force then Ace.aim() end
 end
end

local function equip()
 controls.read()
 S.cam=S.pawn:GetComponentByClass(StaticFindObject("/Script/Engine.CameraComponent"))
 if not ok(S.cam) then return end
 -- Audio is started only when the model has been mounted.
 S.actors={}
 S.base=asset("Brushed_Metal_Bump_Mat")
 guard(function()
  local source=Prep.get("/Game/DirtyLobby/Materials/MI_Glow_Green.MI_Glow_Green")
  local lib=StaticFindObject("/Script/Engine.Default__KismetMaterialLibrary")
  if not ok(lib) or not ok(source) then return end
  local mat=lib:CreateDynamicMaterialInstance(S.world,source,FName("None"),0)
  if not ok(mat) then return end
  mat:SetScalarParameterValue(FName("EmissiveValue"),1.4)
  mat:SetVectorParameterValue(FName("EmissiveColor"),col(.96,.069,.414))
  mat:SetVectorParameterValue(FName("ColorOnly"),col(.82,.061,.36))
  S.glow=mat
 end)
 S.body=visual(current().body,2)
 S.clip=visual(current().clip,1)
 arms()
 Layer.mount()
 local count=#S.actors
 if not guard(light) then retireAfter(count) S.light=nil end
 count=#S.actors
 if not guard(muzzle) then retireAfter(count) S.bits=nil S.visibleBits=nil end
 S.leftRest=nil S.rightRest=nil S.nextPose=nil S.lastGrip=nil S.armAction=nil
 Rig.reset(false) S.poseAt=nil S.walk=0 S.stride=0
 S.draw=S.clock S.on=true S.block=true S.inspect=nil
 S.wanted=true
 Audio.play("Equip")
 log("equipped ammo="..S.ammo.." weapon="..current().id)
end
local function off(abandon)
 if not guard(Native.shutdown,abandon) then
  S.skin=nil S.skinDue=nil S.skinBlocked=nil S.retrySkinAt=nil
 end
 S.discard=nil
 S.layer=nil
 if not guard(Rig.reset,abandon) then Rig.reset(true) end
 S.grips=nil S.fabric=nil S.handPose=nil
 guard(normalInput)
 if S.on then log("stowed") end
 if S.audio then Audio.call(abandon and "stop" or "stow") end
 S.removal=nil S.on=false S.phase=-1 S.inspect=nil S.reload=nil
 S.aiList=nil S.aiMembers=nil S.aiEpoch=nil S.aiDue=nil S.aiLevel=nil S.hudAmmo=nil
 if not abandon then retireAfter(0) end
 resetHUD(abandon)
 S.lastGrip=nil S.nextPose=nil S.base=nil S.visibleBits=nil
 S.left=nil S.right=nil S.armL=nil S.armR=nil S.cuffR=nil S.cuffL=nil
 S.body=nil S.clip=nil S.cam=nil
 S.actors={} S.light=nil S.bits=nil S.lit=false S.glow=nil
end
local function tryEquip()
 S.wanted=true
 local yes,why=pcall(equip)
 if yes and S.on then S.retry=nil S.failures=0 return end
 if not yes then
  guard(off)
  warnOnce("equip retry "..tostring(why))
 end
 -- A missing PAK or camera must not spawn and tear down dozens of meshes
 -- every frame. A deliberate click can always retry immediately.
 S.failures=math.min(5,(S.failures or 0)+1)
 S.retry=S.clock+math.min(8,.65*2^(S.failures-1))
end
-- Retire the old rig before mounting the new one. A failed load rolls back to
-- the previous model without refilling either magazine or keeping a retry loop.
local function choose(id)
 if not weapons[id] then return end
 local old,was=S.gun,S.on
 S.reserve[old]=S.ammo
 if was then S.wanted=false off() end
 S.retry=nil S.failures=0
 if old==id and was then return end
 S.gun=id S.ammo=S.reserve[id] S.shot=-10
 tryEquip()
 if not S.on then
  S.wanted=false S.retry=nil S.gun=old S.ammo=S.reserve[old]
  if was then tryEquip() end
  warnOnce("unable to switch to "..weapons[id].id)
 end
end
local Shop={}
do
 local parts
 local function nameOf(ps)
  local name=ps:GetPlayerName()
  if type(name)~="string" then name=name:ToString() end
  name=name:gsub("[%c]","")
  while #name>128 do name=name:sub(1,(utf8.offset(name,-1) or 129)-1) end
  return name
 end
 local function grey(n,alpha)
  local v=(n/255)^4.45
  return col(v,v,v,alpha)
 end
 local function textBox(parent,box,x,y,w,h,name,label,size,color,align)
  local lib=H.GetGameplayStatics()
  local item=lib:SpawnObject(StaticFindObject("/Script/UMG.TextBlock"),parent)
  local slot=parent:AddChildToCanvas(item)
  slot:SetPosition({X=x,Y=y}) slot:SetSize({X=w,Y=h})
  local font=item.Font font.Size=size item:SetFont(font)
  item:SetJustification(align or 0) item:SetClipping(1)
  item:SetText(FText(label)) item:SetVisibility(3)
  item:SetColorAndOpacity({SpecifiedColor=color,ColorUseRule=0})
  box[name]=item
  return item
 end
 local function makeList(p)
  if ok(S.rosterImage) then return end
  local lib=H.GetGameplayStatics()
  local root=lib:SpawnObject(StaticFindObject("/Script/UMG.CanvasPanel"),S.board)
  local slot=S.board:AddChildToCanvas(root)
  slot:SetPosition({X=-226,Y=-119}) slot:SetSize({X=452,Y=215})
  slot:SetZOrder(3) root:SetVisibility(1)
  local cover=lib:SpawnObject(StaticFindObject("/Script/UMG.Image"),root)
  local s=root:AddChildToCanvas(cover)
  s:SetPosition({X=0,Y=0}) s:SetSize({X=452,Y=215})
  cover:SetVisibility(3) cover:SetColorAndOpacity(grey(23))
  p.names={}
  for i=1,4 do
   local y=5+(i-1)*51
   textBox(root,p.names,14,y+6,40,30,i+4,"0"..i,12,grey(160))
   textBox(root,p.names,53,y+3,302,36,i,"—",14,grey(242))
   textBox(root,p.names,359,y+6,78,32,i+8,"",13,grey(181),2)
   if i<4 then
    local bar=lib:SpawnObject(StaticFindObject("/Script/UMG.Image"),root)
    local sl=root:AddChildToCanvas(bar) sl:SetPosition({X=15,Y=y+45}) sl:SetSize({X=422,Y=1})
    bar:SetColorAndOpacity(grey(51)) bar:SetVisibility(3)
   end
  end
  S.rosterImage=root
 end
 local function picture(rows)
  local p=parts
  for i=1,4 do
   local label=rows[i] or "—"
   local n=utf8.offset(label,16)
   if n then label=label:sub(1,n-1).."…" end
   p.names[i]:SetText(FText(label))
   p.names[i+8]:SetText(FText(i==1 and "自己" or rows[i] and "队友" or ""))
  end
  log("team displayed "..#rows)
  return true
 end


 function Shop.refresh()
  if not S.rosterOpen or not ok(S.rosterImage) or S.settings or S.confirming or S.clock<(S.rosterTime or 0) then return end
  S.rosterTime=S.clock+1
  local me=S.pc.PlayerState
  if not ok(me) then return end
  local rows={nameOf(me)}
  if rows[1]=="" then rows[1]="自己" end
  local gs=S.world.GameState
  local all=ok(gs) and gs.PlayerArray
  local seen={[me:GetAddress()]=true}
  if all then
   for i=1,math.min(#all,32) do
    local p=all[i]
    if ok(p) and not seen[p:GetAddress()] then
     seen[p:GetAddress()]=true
     local good,s=pcall(nameOf,p)
     if good and s~="" then rows[#rows+1]=s end
     if #rows==4 then break end
    end
   end
  end
  local signature=table.concat(rows,"\0")
  if S.rosterSig==signature and not (S.rosterRetry and S.clock>=S.rosterRetry) then return end
  if S.rosterSig~=signature then S.rosterRetry=S.clock+2.4 else S.rosterRetry=nil end
  local r,data=pcall(picture,rows)
  if r and data then S.rosterSig=signature
  else S.rosterTime=S.clock+3 warnOnce("team art unavailable") end
 end
 -- Native panel based on the M and F1 interfaces, with motions from
 -- DawnUI command-search, elastic-tabs and elastic-switch. Original UI artwork.
 -- Required Notice: Copyright 2026 清晨方白晓 (Fang Baixiao in the morning)
 -- https://github.com/csuyincs-creator/dawnui/blob/main/LICENSE.md
 -- PolyForm Noncommercial 1.0.0 https://polyformproject.org/licenses/noncommercial/1.0.0
 -- No web runtime, shader, per-frame asset loading, timer or separate input hook.
 local masks={disk="89504E470D0A1A0A0000000D49484452000000280000002808060000008CFEB86D000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA86400000250494441545847D599316853511486FFFFD2218343870E111CBA083A088E15BB38B74341C70E0E0EED2674A9D0CDC1491C3B28387416EAECA87B5B1C5A70A8A0D04003ED66A1E1FF1D7A5F490E91266D9277FDE041F2CE79E7FCDC97DC77CE79C435B1DDB4BD08E03180997C34B3B99D8F16803D92DB247F8610A3C7F6B4A49792BE7A4824ED48DAB03D13E3DE18DB539256241DC5C4C322E9C4F6BAED46CC732D24CD49DA8F896E8AA443498B31DF50485A96F427061F1592CE6DAFC7BC57926FE9EB18705C48FA687B2AEAF82793145721692BEAE88BA4E578F1A490B411F5F490FF1063FBCD0DC852B726561F6C4FD9FE4EF25EB7C3A4B1DD22799FE42900A42EC38BBAC50100C9A6EDB5CBEFC84F08DBFB24AB4755ADD83E037037A5F43BE513CF4B11878B556C005843D72D7EDAEB5204CF0080B69B008EA2B5046C3F4AB9642A958594EBB952994FB9D02C9599FF426031DB4B8464330118BCCCA981941B9B22B1DD4EB9FB2A9576D12B08A09500ECC5B305B14BDBB3000EA3A5109E101795F40EC987D15A27B6DB246F57D5CCA7602F816D929DAA606DE682753A7AD581ED0EC907240F122E76EC1680B7D1B1463E903C40689A1AB67F90BCD3E33A616C9FE6A6A985EEA689E4198055DB9D9E2B26CFAB4A5C5FF2E4A916246D463D7DC9B3928922E9CBC0F319DB0D495B31C8B8C8E26E451D579227A26345D2E6C02BD70FDB4B928E63E09B22E944D24ACC772DF26CFACD28064B92CEF3AA8DBE92B73D2BE99DA45F31F155483A96F4DEF650F39FCB8D7A5824CD015800305FBD86A8C627B6BB5F43EC92FC0CE01BC9A1F7D8BF47D89EEEB686F4C60000000049454E44AE426082",track="89504E470D0A1A0A0000000D49484452000000340000001C08060000002E879CB0000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA864000001C8494441545847DD98B16A14611485CFF9C903586C916285140A6B1F41C122C12D94582A5868215898C7C853F8081669923A428A4458D907B0C8825B2C6C8A40EC1DCEB1F967D8BD66490449E69F0FA6987BEF5CEE1DFE19CEBDC40DB0BD6EFB1580E700FA00FA243762DCFFC4F614C02C5FDF491E909CC6B87FC2F63349476E0992C6925EC43AAFC5764FD27E4CD816241DDBBED909B13D90F42326691B92E6B6B762FD5CBCB13DB07D42B2B7686F2BB62B922F497EAD6D4D43B67BB99941F34401D8FE05E0714A69020069C1F1B9B4660080E43D005FEAFB84FC3723F97A29B220486E4A7A8BFAC8493A22398C8125617B92527A48DBEB00E631A0446C3F4D590174859D94E54C57D84A599B75857EA71A22B99100AC4547C9A42CCF3B81ED59A71A02304B00BE456BC18C98E78A9FD15328DBB5F41993DC8CDE92B07D4EF27EADB6F782BF44F64856CD3C24E998E45F136009D89E907C44B26AE621921F6C5F2C87B61FDB1580F7242B2C0E7824A724DFE48092D84D298DA2B1C1F650D2655C4AB40D49BF257D8CF55F89A40792C631495B907426E949ACFB5A24BD93741613DE1592E6923ED95EA93F97D658ABC86F6307C030AF816F45A1DBAE57C1239287004EEB8F7F157F000AC756070470C9820000000049454E44AE426082",shell="89504E470D0A1A0A0000000D49484452000000E00000002F0806000000FA93C680000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000018649444154785EEDD8214E43511085E1732648040B402031248826B0019680A8C3B00256C20E701816812C01D1040412D105202A490EA690E63A12FAC6FC9F9CB94FFEB937CFDA92642FC995A4334933DBA7DB7B007F97E44DD252D293ED3BDBEB9F9DB70E1D27B9273A6077927C489A57D5423F016EE27BB6BD3F7E00E07F25F9B27D61FBD19B67E733371F309D242BDB2795E48AF88069D93E4C72539B1F2E00A6775E9266E314C024664E92710A601A350E004C870081460408342240A01101028D0810684480402302041A1120D0880081460408342240A01101028D0810684480402302041A1120D0880081460408342240A01101028D0810684480402302041A1120D0880081460408342240A01101028D0810684480402302041A5592F7710860F792AC4BD2CBB800308965497A1AA70026B17092FD24AFB68FC62D80DD48F229E9A46CAF25CD937C8D8700ECCC7555AD4A92AA6A61FB22C96A3C05E0FF24F94C7259550F92E4617990E446D2B9A499ED83ED3D80BF4BB296B494B490745B55BF17DD37264974E0586C6C9B0000000049454E44AE426082",guns="89504E470D0A1A0A0000000D4948445200000072000000300806000000CD4D2E1A000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000066049444154785EED9A4F88D55514C7CFF732C12C0C5CCCC260160AB3101A48486816131819181404B5090A4770E142C8408310C970616150E1C2C06082025B1415B6085A28683831858A86428581C2B8105C24288C7CBF2DDEB93FEFBBEFF7FECE6B7CC2FDC08F37EF9E737FEFF7BBE7DE73CE3D77CC0A8542A15028140A8542A1502814560B496BF2B6C22306C929927749EECD6585C10879C36A006016C0B8993D99CB0A83B1AA86243929694ED22BDEF434C9DD926633D5C22842F22592E7D50192D749EE953496F71F36245F2379CDAF13B9BC139236913C45F294A4B95C1E213913F5FC9AC9751E1924AD25395F63B02BFEF78DDCC024CF49DA98DF6B10246D8957D63E97FCDEA954D60DBF5FE4602EB786CE787CC7C8239B0F90DC46F27AF22227A30BF5952749A7FDFB24C94324975D77288950358A92B2F6D490D7241D6C73354D00EFDBD590248F243A52E37796EBEE37D2485A4FF25F7F81DBB90B22F98ECB16D376775BD50A25B93B95F74B3A90597B65C82EB418AA9B21256D4926E432C9E35199E412C9C9BCCF482269CCE3873C06B53C781C4892F335B2B1E88E7D32ACCF757AE5C178AFDC90244FF8FB2C4521C9DB699C95341B27B0CBDFF0BE5578F1D0B1367D9E9124BA4D9F95B5D96827435A43BEC65D9EFA8D612971F0D4C1903EB0EBDB5CD580C7C95987CB9A8C984E029F9C6712FD2B24A7AA071A353CD6DDF5873D92CB23DD0C690F667774513B73792F2483DAC9903D4D942E86BC9EADC4964C58D23A927F263A4BED26FA20206F580924F700F858D24D001B00DCCB75CC07D2CCE6257D1142D891CB2324E701CC493A1D42782E97E7489A90544D2000556C96F445A568360560D6DB6F9AD94F89AC05001F02B86A8D677A03C0972E7ADFCCCE4AFA0EC01A6BDCEF2C8017EADE5DD246498B89EE5721843773BD874E741F9D569AF5B822ADA1B7D5F5967B892BEE0EFF0FAA6CD3B3EFC8410F034D5B8D6E90FCD733F3A1B9D76157766262F34BD63E2867ADB122C686B5B75C099226CC6C5BF27DBB996D32B39725FDD5ACDD1E002F9BD9BE1042CF7DBAB162D72A6956D249004D2B4692000C7CFFBAFE92EE9BD907218403697BC4AB422D59720D9BFC3233BBE057276E02B847722F80A6D8EFCFF49199FD0DE0B8B77D0FE062A6B71D40CCC03700F827953F74BCFCB69CBB8FFF8B6EEE3847D21CC94BE98A76971869D90BD6E155AADB49BF0ADF2FA6458096D25D9A2CE5B261B062D71A42F83184F01800488AB36C87993D6E661BEA2E49FBAC3138DFE4B2E47AC2CC1E4B7EEA5900E8941CA578CA7FD4CCE6014C4B3A457273AE97E331EF3B927BB2F6FD355E6741D21D000700FC91CA6A8809CEFD5C3072905CF4197A2C97A5F491ECCC26B37C2297B7C353FD73495FF9A67CDCE5B52BD2FB2D267D2A63C6AD43DC5EC5BE24A7258D654586393FE959EBF7DD1A05242FC57B0E9315AFC88C1FFC73DB304E3124BDEA9F0B006EE5F23A48CE483A0F60C67C05487A3B84B0A36E4B1021B953D22500E9AA7D26798FDFFCF3B3446E2184CB00EA56D90933BBAD862BFD39693F3BCC6C35326C437E2DE93E80F5929A5C53BF909C36B35DFEF5DB4CDC89F700ACB386116F01783184F049AE1491F414C94500C7014C785B34FEEB89917EF53D629CACDD8886AF907401C00133BBE2458443B9CEC81083BEEF93A673B9F5E05A3DBE9D779DF3FDAC6E49135EFFBCD46EE667AEB509EFDB124BDD3DC663B148EA9673D7BA393B4979C5DF6B322A913CD7FC2B23849FC5A54668F927AB6E862479D8E5CB92E236A167484EA5BFEB316C8B1F9535C5CE8867A407DB151EE264EAC5909D561AC99712BDA3B97CA4F0E3A85827BD969FC3917CCB6567B2F6C9BC7292CABB21698DA4AD2477BAD1BE2479262B6637E19EE3703B03E6B43324C9D7927B2EF9F7BC083F9B255303D5905715772F6921F9683CD222B9DFDB165C77DC07BFDAA7913CDA8F4BB5072EB92A4C77C20DBC47D2BAFC3E9DE860C8A9A4BD2BFE9CE3CD771F51FC80B9E9D4C00730D664AFFA9E2D3578CB0AEE872C5655F8CAFB99E4AEBA33D25E6967486B18F358226B8B3F4B55EA1B060397D0FAC14FFADF8B59611D92EE99D9E700DE05702797F78AC7C3336676CBCCAE9AD9EF667639847039D71D04FF27AA784CF5699E11BB813603A8F326F7CC6CC1CC163A6D850661550C690F92851933DB2AE97900B392AEF9D6E22280EF5762C0C243A05BD65AE89F6117047A259E36DCC8DA0B8F1A9EE5D5C59142A15028140A8542A15028140A85422FFC072FDDA966D91A65440000000049454E44AE426082",squad="89504E470D0A1A0A0000000D4948445200000072000000300806000000CD4D2E1A000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000062249444154785EED9A4188955514C7CFFF318B59CCC285410BA159B870613091D22C94145D28180C340BC31613B8503032122A12525C14CC62040B03176354B45018C94585C6081A5606BA08140C14A6309842C16004E3FF6FF1CE7D9E77E77BBE376F667406EE0F86F9DE3DE7DEEF7EEF7CE7DC73CF7D668542A15028140A8542A15028140A8542A15058D2905C457294E424C9FB24AF923C417247AE6B75FDE156B2C25342D208C9BB6A01C953925606FD1E920F5D7642526FF3888B0BC9317FE126258DE4F22A7CCE6324774A7A36973F4990372C0424F7013866F587BD66669F03F8CD1F760B80912403B01EC07FA99F998D01E8917409C07600FFE6E37702C9F1749F2A245DA8D56A9BD36792930036F9C7C3000E3DD2AE46D290994DF8F50333DB08A02FD76BC33D00D7F2C6A78EA47E92F7DDB38E49EAA9D0D99A7424357D615146F2DB289B0B24C76304C8213999E94F06715B235ABDCFD761BC53EDEE59453E8F6EA9E50DF345D23B00FADCDBDE4EDE160170DECCDE77FD0F621805701EC076490F006CF3B77E5E483A696687259D09CDBF87EB3923A9CFCC1A7303F055B3C63287E4157FD376E7B29CE09503B94CD2211FE76C2EEB84CC3B3679DB89D0B635D36F7824C903515685A491A03F2DA957D2066F1F89F722793DB5E77F24B7E5633F757CF19FF1F9CF324E0EC9CBFEA0AFE73249032EBB99CB3A2137A4CF6DDAC79CCE437E165A5BAEAD0992E79232C9E315F203413E9ECB179A050DAD1E465372D2C8481F439FD5FB552534A97F95AC1B0601A4314F5784FCFE74216955B3A8194903001A1E0DE0E7660D33337B2E5CFF11AE17850535A4F393D51F764B2E88905C0560ADD5757FCDE5923EF4CB4B99A82B24BD9AAE5BAC67D1435F0CD7B308737B1CF165F8335C2F0F48EEF1703223694D2E4F903CEB7AD72B6463618CAEF6677968253915C66C0AAB92FA82AE484E45792485FC8C59A198E4D5245C96450E5F8BD2DA37953F84A495C1880F490E06591FC989F0050CC7BE73A1C290A3E173BEE5A9324EE5D210E71748FBE23941F2563EFE9242D29AE40169C2BECFBA929221AFE2BC17FBA5B7D80DBC2FCAE64A6E487FC1E2F86B936ECC4013F90B9808C95CE4A91B7231D648037003C0F3BE7F3300FD008601AC03D02BE98657413ECEBAAE9074DBCC36D66AB54F32D9BCF0E4E653BFEE01D03094A4979B94EBECCA1B9C9403E4C992493AE97FA75BB49F94F45D942D1B48AE2779D03DF228C9577C33BDA8E41E691E298237A4D25A1FC93BDE3615968519492B2AC63D4272DAAB5689A63592E460B8CF9D28F3E890644BD723256D203991422B805F001C718F7C0BC03766769FE45D0FB57B16BB402E69971718C642738FCBDE059012AA3300BEB7BAD7F64A9AB5BF35B31FCD6C2F807F72412066AC8BBEF5585048EE4C559D1C5F232F92BC1EAA39513E4DF2485582E1C76077FDF8AB9118B5237A64DCBC87B6FD5E178E6BDE86CC9BA672AF4C196FAA3C39B947EE0F634C44D96279E48240725F98DC0CC9E33EE1C6263B2269A5A40192FB49DE0C7D2FE75B83ACAC2637D0AC427C4E66C8DDE17AC65F9A9E943D7B7BA3789D95EB2AAB326D0CD9C890491E8BB2256B489283E11C71B4CAABDA41724758A7F207EFF113912FC27DCEB50BC7F91AE967865B7DCFD8E3E7A1910DA9AFA4A128A8CAA0DB18B2712A9267E64BD290BE274C06A87C733BC5C35A3254D5DA64D911D7FE5C1EC90D99DA3DB9897555918C6BA759BD7FC35B5D67344682DC901E65FA3D5C5F0EFD0EA47697ED0CB2296FEFAAE8B160901CF6095DEF24DCB583E4411FAFE58947DAF3F90BD4D22BAB0CE99E981BF16AD538F15CD5F51E925C17E44D86ECE62C32B1106792F3CD5A5FF2FFE72B8AD0DD90F6588D2FAC822F25DDF64CB3110E3BC1E7F843FA2CE92F00AF0178D0AC6906E036803743D3D15AAD36AB26BC5498D74F3D489E05B043D2DE5AADF6592E9F2BEE1933FEF119007F672A661DDE97CD3FF5D80CE0823D5A732F9A593F80CD006E34F76C86E447663604E08568702FF3A5E2F91B6676CFCCDA1EDDB5E036809379E31323649CDD3EC02C42B1B9A5B785A2FAC15C96F06DCB2DFF6BDAB6F8BAD4B2A01FF170BCBAA27D88E4B887D496735D16F8C2DDD1EF5B3AC5139AD1AA752B4172B5FF7A6DD6175C28140A8542A15028140A8542A15028140A8542B7FC0F0EB2A2FD4501DDEF0000000049454E44AE426082",pill="89504E470D0A1A0A0000000D494844520000005200000020080600000081C62F51000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000023C494441546843EDDA216F144118C6F1E799549CA8A8A0C98A0A902415354DA82041D454A08A004D3F449BE04A43700804AE083CBD8404812181043EC28926905071091527101597FD233ADBEE4DEF7ABDDE21E8CECFDDBCA39ECCEDCEBE33D60480156053D2B2A4425261FB763AEF7F04FC94742CA92BA963BB6DFB6B3A6F14A70329A025691B786A7B29ADDF64C0B1A4B7B6F76CF7D27ADDA5419665B92569D77691D69A04E849DAB3FDCA763FAD6B5490C03CB06FFB515A6B32E0B3ED27B6BB69ED429040017CB4BD92D6B2D367A9ED0DDB9DFAF8409071257EC9215E0E38B2BD5A5F992199B09F431CCFF612F01E98ABC6CE822CCB722B3F13AFCEF63D49CFCE7E2B6E71801F4D7F3B4F0A38B17DC776B75A91DB39C4C9D96E01BBAA56645996BF9AB6D99E95B82A1703B09243BC3EDB2D49EB217E3B67530036436C4064D3590EB18B934DA7C841CE80ED22483ADB9D67D7176223339B02709C839C8D6E9034D00ECAAEA5136CB7D3D16C62EDEA13F1B7ED5B69351B0FE8DB5EAC9A16EF927A767507B67B551B6D21B6D116D259D968405FD2DD10C261D0E986B267FB653A311BEB4D08E150F5331B600EF864FBC1C0D46C28A013CF6DFE68C8E157017CBB29B727FE15A0677BAD7E923870F865BB6B7B0338AA8F67E762880FD3E3D88120751A66C7F62AF03DAD355DFC3BAF0DBB137421489DAFCCFBC073E024AD370DD0075EC767E2D02FC10B372D52F1B9F942D2E3D8566F8CB8BD3990B453BD9D47191B64059897B45EBFD677D34E1EE3EDB36EEC3FB46D7F18770BADF2174714F87C049DD72E0000000049454E44AE426082",glaze="89504E470D0A1A0A0000000D49484452000000EE000000BF0806000000F93CE070000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA864000003DA49444154785EEDDAA18E5C6518C7E1F73DA9A85889AC58818064496A9A40D24B802C821BE825D423B8030424482AB980DD04471304A2028119B962C4CA0A046A5E44A7307B020EBAE79F3C8F9AF37DEF8CFBE59C99F9BAFEC5CC3CACAAA733735955175575DEDDE7EB39E0BF31333755B5AFAA5D775F57D58FDDFDC77AAEAAAAD70BF5E6031ECFCCF7DDFD78BD07BC1B3373D3DDCFBAFBE57A6F39BD98990733F3D5CCBC122DDCAFE313EE4F87C3E19B9939BBB3F7F6C531DA9FBBFBE3D301E0FECDCCAEBB3FE9EED7B5BAE37E295AD8A6EEFE6066BEFEEBBAFEFE4EFBAABB1FDC99063665663E5B96E5AA67E6E1CCFCE23B2D6CDFCCECBBFBA3A5AA9E8A163274F7A399F96239FE4F0BE4B85C8E872B801C174B55390D0541BAFBBC6766D61BC0B6DD39390564102E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E04122E045A6666BF5E04B66DA9AA9BF522B05D33B35FAA6AB7DE00366DB774F7F57A15D8B4EB9E99B399F9ADBBCFD7BBC0B6CCCCEBEEFE70E9EEDFBBFBD97A00D89EEE7EDEDDB7CBF1E2E5CC7CBB1E02B66366AEBAFB4555559F2C9ECDCCAFDDFDFE9D69E0DECDCC6D553D5996655FA707308E8FCC4F66E6C59D7700F76A66AE4EA3ADD33BEEA9C3E1F069557DD7DD8FD67BC0BB71FC21EAF9DBC7E353FF186EBD79D37B33F379555D56D5855F9DE1FF773CC9B8ABAAEBEEFEA1BB6FD73355557F02DF4CAFC4094EBDF20000000049454E44AE426082"}
 local function bindShape(image,name)
  local renderer=StaticFindObject("/Script/Engine.Default__KismetRenderingLibrary")
  if not ok(renderer) or not renderer.ImportBufferAsTexture2D then return end
  local bytes={}
  for pair in masks[name]:gmatch("..") do bytes[#bytes+1]=tonumber(pair,16) end
  local tx=renderer:ImportBufferAsTexture2D(S.world,bytes)
  if ok(tx) and ok(image) then image:SetBrushFromTexture(tx,false) return true end
 end
 -- Only references from the currently open view, all cleared on travel.
 function Shop.clear()
  parts=nil
  S.confirming=nil S.confirm=nil S.switch=nil S.thumb=nil S.thumbSlot=nil S.hover=nil
  S.rosterImage=nil S.rosterSig=nil S.rosterTime=nil S.rosterRetry=nil S.hoverSlot=nil S.hoverDue=nil
  S.rosterOpen=nil S.hoverPos=nil S.board=nil S.cardSlot=nil S.ratio=nil
 end
 local function progress(t,d) return math.max(0,math.min(1,t/d)) end
 local function out(p) return 1-(1-p)^3 end
 -- Exact settling sample of a response/damping spring. No iteration count
 -- or frame-rate dependent physics, even if the game was paused midway.
 local function spring(t,response,damp)
  if t<=0 then return 0 end
  if t>response*1.6 then return 1 end
  local w=6.283185307/response
  local h=math.sqrt(1-damp*damp)
  return 1-math.exp(-damp*w*t)*(math.cos(w*h*t)+damp/h*math.sin(w*h*t))
 end
 local function applyTransform(p)
  local r=S.settings and 1 or S.ratio
  local a=1
  if p.at and not S.settings then
   a=out(progress(S.clock-p.at,.26))
   if a>=1 then p.at=nil end
  end
  p.dy=(1-a)*14*r
  p.scale=r*(.976+.024*a)
  S.board:SetRenderScale({X=p.scale,Y=p.scale})
  S.board:SetRenderTranslation({X=0,Y=p.dy})
  S.board:SetRenderOpacity(.35+.65*a)
 end
 local function tabs(p,t)
  local a=p.roster and 1 or 0
  local k=p.tabAt and spring(t-p.tabAt,.32,.82) or 1
  if k==1 then p.tabAt=nil end
  p.cursor=(p.from or 0)*(1-k)+a*k
  local x=638+82*p.cursor
  local w=82+15*math.max(0,4*p.cursor*(1-p.cursor))
  p.tabSlot:SetPosition({X=x-720-(w-82)*.5,Y=-173})
  p.tabSlot:SetSize({X=w,Y=32})
  local selected=p.cursor>=.5 and 2 or 1
  if p.selected~=selected then
   p.selected=selected
   for i=1,2 do
    local c=grey(i==selected and 23 or 185)
    if p.tabText[i] then p.tabText[i]:SetColorAndOpacity({SpecifiedColor=c,ColorUseRule=0})
    else p.labels[i]:SetColorAndOpacity(c) end
   end
  end
 end
 local function bindTab(p,tile,i,name,cx)
  local widget=tile(76,32,cx-38,232)
  p.labels[i]=widget
  local loaded,yes=pcall(bindShape,widget,name)
  if loaded and yes then return end
  widget:SetVisibility(1)
  textBox(S.board,p.tabText,cx-37-720,235-405,74,30,i,i==1 and "步枪" or "队伍",11,grey(184),1)
 end
 function Shop.init(tile)
  local on=S.friendly and 1 or 0
  parts={position=on,swTo=on,level=0,labels={},tabText={}}
  local p=parts
  -- Compensate the in-game texture transfer at the very dark end only.
  -- No changes to the user's display, post processing, or gamma settings.
  p.glaze=tile(476,382,482,214)
  local valid,bound=pcall(bindShape,p.glaze,"glaze")
  if valid and bound then p.glaze:SetColorAndOpacity(col(1,1,1,.083))
  else p.glaze:SetVisibility(1) p.glaze=nil end
  S.switch=tile(52,28,886,536)
  S.thumb,S.thumbSlot=tile(20,20,890,540)
  p.indicator,p.indicatorSlot=tile(5.4,5.4,897.3,547.3)
  S.hover,S.hoverSlot=tile(448,94,496,293)
  p.other,p.otherSlot=tile(50,43,0,0)
  p.other:SetColorAndOpacity(col(.9,.96,1,.10)) p.other:SetVisibility(1)
  S.hover:SetColorAndOpacity(col(1,1,1,.064)) S.hover:SetVisibility(1) S.hover:SetRenderOpacity(0)
  p.tab,p.tabSlot=tile(82,32,638,232)
  p.tab:SetColorAndOpacity(grey(234))
  pcall(bindShape,p.tab,"pill")
  bindTab(p,tile,1,"guns",679) bindTab(p,tile,2,"squad",761)
  pcall(bindShape,S.switch,"track")
  pcall(bindShape,S.thumb,"disk")
  pcall(bindShape,p.indicator,"disk")
  pcall(bindShape,S.hover,"shell")
  pcall(bindShape,p.other,"pill")
  tabs(p,S.clock)
 end
 local function knob(p,now)
  local z=p.position
  if p.swAt then
   local t=now-p.swAt
   z=p.swFrom+(p.swTo-p.swFrom)*spring(t,.30,.74)
   if t>=.48 then z=p.swTo p.swAt=nil end
   p.position=z
  end
  local stretch=math.max(0,4*z*(1-z))
  S.thumbSlot:SetPosition({X=170+24*z,Y=135})
  S.thumb:SetRenderScale({X=1+.24*stretch,Y=1-.095*stretch})
  S.thumb:SetColorAndOpacity(grey(245-211*z))
  p.indicatorSlot:SetPosition({X=177.3+24*z,Y=142.3})
  p.indicator:SetColorAndOpacity(z>.5 and col(1,.054,.015) or grey(97))
 end
 function Shop.paint()
  local p=parts
  if not p then return end
  local on=S.friendly
  S.switch:SetColorAndOpacity(on and grey(245) or grey(97))
  local target=on and 1 or 0
  if p.swTo~=target then p.swAt=S.clock p.swFrom=p.position p.swTo=target end
  knob(p,S.clock)
 end
 function Shop.index(x,y)
  if x<496 or x>944 then return end
  if y>=293 and y<=387 then return 1 end
  if y>=399 and y<=493 then return 2 end
 end
 local function inside(x,y,a,b,w,h) return x>=a and x<=a+w and y>=b and y<=b+h end
 local regions={
  {"close",904,230,36,36},{"team",720,230,82,36},{"rifles",638,230,82,36},
  {"settings",822,230,38,36},{"friendly",800,529,140,42}
 }
 local answers={{"cancel",537,469,174,42},{"yes",729,469,174,42}}
 function Shop.action(x,y)
  for _,r in ipairs(S.confirming and answers or regions) do
   if inside(x,y,r[2],r[3],r[4],r[5]) then return r[1],r end
  end
 end
 local function hint(p,x,y)
  local a,r=Shop.action(x,y)
  if (S.rosterOpen and a=="team") or (not S.rosterOpen and a=="rifles") then a=nil end
  if p.hint==a then return end
  p.hint=a
  if a then
   p.otherSlot:SetSize({X=r[4],Y=r[5]})
   p.otherSlot:SetPosition({X=r[2]-720,Y=r[3]-405})
  end
  p.other:SetVisibility(a and 3 or 1)
 end
 function Shop.focus(x,y)
  local p=parts
  if not p or not ok(S.hover) or S.settings then return end
  hint(p,x,y)
  local target
  if not S.rosterOpen and not S.confirming then target=Shop.index(x,y) end
  if S.hoverPos==target then return end
  S.hoverPos=target
  p.enter=S.clock p.start=p.level
  if target then
   local y=target==1 and 293 or 399
   p.prev=p.left or y p.finish=y
   if p.level<.05 then p.prev=p.finish end
   S.hoverSlot:SetPosition({X=-224,Y=p.prev-405})
   S.hover:SetVisibility(3)
  end
 end
 local function motion(p)
  if p.at then applyTransform(p) end
  if p.tabAt then tabs(p,S.clock) end
  if p.swAt then knob(p,S.clock) end
  if p.enter then
   local dt=S.clock-p.enter
   local target=S.hoverPos and 1 or 0
   p.level=p.start+(target-p.start)*out(progress(dt,.145))
   if target==0 and dt>=.145 then
    S.hover:SetVisibility(1) p.enter=nil
   elseif p.finish then
    local k=spring(dt,.31,.82)
    p.left=p.prev+(p.finish-p.prev)*k
    S.hoverSlot:SetPosition({X=-224,Y=p.left-405})
    S.hover:SetRenderOpacity(p.level)
    if dt>=.50 then p.enter=nil end
   end
  end
  if p.warnAt and ok(S.confirm) then
   local a=out(progress(S.clock-p.warnAt,.18))
   S.confirm:SetRenderOpacity(.4+.6*a)
   if a>=1 then p.warnAt=nil end
  end
  if p.teamAt then
   local a=out(progress(S.clock-p.teamAt,.21))
   if ok(S.rosterImage) then
    S.rosterImage:SetRenderOpacity(.30+.7*a) S.rosterImage:SetRenderTranslation({X=0,Y=(a-1)*6})
   end
   if a>=1 then p.teamAt=nil end
  end
 end
 local function viewport(p,force)
  if force or not p.checkAt or S.clock>=p.checkAt then
   local lib=StaticFindObject("/Script/UMG.Default__WidgetLayoutLibrary")
   local size=lib:GetViewportSize(S.world)
   local d=lib:GetViewportScale(S.world)
   if not (d>0 and d<100 and size.X>0 and size.Y>0 and size.X<1e6 and size.Y<1e6) then error("invalid shop viewport") end
   p.checkAt=S.clock+.15 p.cx=size.X/(2*d) p.cy=size.Y/(2*d)
   local ratio=.7533*math.min(size.X/1440,size.Y/810)/d
   if force or ratio~=S.ratio then S.ratio=ratio applyTransform(p) end
  end
 end
 function Shop.point(fast)
  local p=parts
  local lib=StaticFindObject("/Script/UMG.Default__WidgetLayoutLibrary")
  viewport(p,not fast)
  local mouse=lib:GetMousePositionOnViewport(S.world)
  local x,y=(mouse.X-p.cx)/p.scale+(S.settings and 330 or 720),(mouse.Y-p.cy-p.dy)/p.scale+(S.settings and 181 or 405)
  return x,y
 end
 function Shop.team(open)
  local p=parts
  if open then makeList(p) end
  p.from=p.cursor or 0 p.tabAt=S.clock p.roster=open
  S.rosterOpen=open
  if open then
   p.teamAt=S.clock S.rosterTime=nil S.rosterSig=nil
   S.rosterImage:SetRenderOpacity(.3) S.rosterImage:SetRenderTranslation({X=0,Y=-6})
   S.rosterImage:SetVisibility(3)
   S.hoverPos=nil p.enter=nil p.level=0
   S.hover:SetVisibility(1)
   pcall(Shop.refresh)
  else
   p.teamAt=nil
   if ok(S.rosterImage) then S.rosterImage:SetVisibility(1) end
  end
  S.hoverDue=nil
 end
 function Shop.stage(settings)
  local p=parts
  local w,h=settings and 330 or 256, settings and 181 or 208
  S.cardSlot:SetSize({X=w*2,Y=h*2}) S.cardSlot:SetPosition({X=-w,Y=-h})
  if p.glaze then p.glaze:SetVisibility(settings and 1 or 3) end
  S.switch:SetVisibility(settings and 1 or 3) S.thumb:SetVisibility(settings and 1 or 3)
  S.hover:SetVisibility(1) S.hoverPos=nil
  p.other:SetVisibility(1) S.hover:SetRenderOpacity(0)
  for _,item in ipairs({p.indicator,p.tab,p.tabText[1] or p.labels[1],p.tabText[2] or p.labels[2]}) do item:SetVisibility(settings and 1 or 3) end
  p.hint=nil p.level=0 p.enter=nil p.at=not settings and S.clock or nil
  Shop.team(false) p.tabAt=nil tabs(p,S.clock) Shop.paint() viewport(p,true)
 end
 function Shop.update()
  local p=parts
  if not p or S.settings then return end
  if p.at or p.enter or p.swAt or p.tabAt or p.teamAt or p.warnAt then motion(p) end
  if S.clock<(S.hoverDue or 0) then return end
  S.hoverDue=S.clock+.021
  Shop.focus(Shop.point(true))
  if S.rosterOpen then Shop.refresh() end
 end
 function Shop.ask()
  if not ok(S.confirm) then
   local tex=StaticFindObject("/Script/Engine.Default__KismetRenderingLibrary"):ImportFileAsTexture2D(S.world,dir.."confirm.png")
   if not ok(tex) then return end
   local im=H.GetGameplayStatics():SpawnObject(StaticFindObject("/Script/UMG.Image"),S.board)
   local slot=S.board:AddChildToCanvas(im)
   slot:SetZOrder(6) slot:SetPosition({X=-256,Y=-208}) slot:SetSize({X=512,Y=416})
   im:SetBrushFromTexture(tex,false) S.confirm=im
  end
  S.confirming=true S.confirm:SetVisibility(3)
  parts.otherSlot:SetZOrder(8)
  Shop.focus(-100,-100)
  parts.warnAt=S.clock S.confirm:SetRenderOpacity(.4)
  S.hoverDue=nil
 end
end

local function close(keepCursor)
 Shop.clear()
 S.LeftMouseButton=false S.LeftMouseButtontime=nil
 local view,active=S.view,S.panel
 local epoch=Life.epoch
 local function restoreHUD()
  if active and S.on and not S.parked and ok(S.ui) then S.ui:SetVisibility(3) end
 end
 S.panel=false S.block=true S.view=nil S.card=nil S.slot=nil S.mark=nil S.settings=nil S.keycap=nil
 controls.shared("ETBGaiaPanelOpen",false)
 guard(restoreHUD)
 if epoch~=Life.epoch then return end
 if not guard(detach,view) and epoch==Life.epoch then
  guard(function() if ok(view) then view:SetVisibility(1) end end)
 end
 if active and epoch==Life.epoch then
  local pc=Life.localPC()
  if not pc then return end
  guard(function() pc:SetIgnoreLookInput(false) end)
  if keepCursor or epoch~=Life.epoch then return end
  pc.bShowMouseCursor=false
  local lib=StaticFindObject("/Script/UMG.Default__WidgetBlueprintLibrary")
  if ok(lib) then lib:SetInputMode_GameOnly(pc) end
 end
end
-- Compact labels for remapped keys. Only allocate the small UMG strokes
-- when a card with a non-default binding is opened.
local function keyLabel(name)
 local names={
  LeftMouseButton="LMB",Zero="0",One="1",Two="2",Three="3",Four="4",Five="5",Six="6",Seven="7",Eight="8",Nine="9",
  Comma=",",Period=".",Slash="/",Semicolon=";",Apostrophe="'",LeftBracket="[",RightBracket="]",
  Backslash="\\",Hyphen="-",Equals="=",Home="HOME",End="END",Insert="INS",Delete="DEL",
  PageUp="PGUP",PageDown="PGDN",Up="UP",Down="DOWN",Left="LEFT",Right="RT"
 }
 return names[name] or name
end
local function keyGlyph(part,name,x,y,right,bg,ink)
 local font={
  A="0e11111f111111",B="1e11111e11111e",C="0f10101010100f",D="1e11111111111e",
  E="1f10101e10101f",F="1f10101e101010",G="0e11101711110f",H="1111111f111111",
  I="0e04040404040e",J="0702020202120c",K="11121418141211",L="1010101010101f",
  M="111b1515111111",N="11191513111111",O="0e11111111110e",P="1e11111e101010",
  Q="0e11111115120d",R="1e11111e141211",S="0f10100e01011e",T="1f040404040404",
  U="1111111111110e",V="11111111110a04",W="1111111515150a",X="11110a040a1111",
  Y="11110a04040404",Z="1f01020408101f",
  ["0"]="0e11131519110e",["1"]="040c040404040e",["2"]="0e11010204081f",["3"]="1e01010e01011e",
  ["4"]="02060a121f0202",["5"]="1f10101e01011e",["6"]="0e10101e11110e",["7"]="1f010204080808",
  ["8"]="0e11110e11110e",["9"]="0e11110f01010e",["."]="00000000000c0c",[","]="000000000c0c08",
  [";"]="000c0c000c0c08",["'"]="0c0c0800000000",["/"]="01010204081010",["\\"]="10100804020101",
  ["["]="0e08080808080e",["]"]="0e02020202020e",["-"]="0000001f000000",["="]="00001f001f0000"
 }
 local text=keyLabel(name)
 local width=math.max(26,#text*12+6)
 if right then x=right-width end
 part(false,x,y,width,26,bg)
 x=x+math.floor((width-#text*12+2)/2)
 for ch in text:gmatch(".") do
  local glyph=font[ch]
  for row=0,6 do
   local bits=tonumber(glyph:sub(row*2+1,row*2+2),16)
   local col=0
   while col<5 do
    if bits & (16>>col)~=0 then
     local first=col
     repeat col=col+1 until col>=5 or bits & (16>>col)==0
     part(false,x+first*2,y+6+row*2,2*(col-first),2,ink)
    else col=col+1 end
   end
  end
  x=x+12
 end
 return width
end
-- The four standard keycaps are part of the art. Redraw only an actual remap.
local function buildShortcuts(tile)
 local ink,bg=col(.9,.9,.94),col(.001,.001,.0011)
 S.keycap={inspect=keyLabel(inspectKey),panel=keyLabel(panelKey),fire=keyLabel(fireKey)}
 local function cap(k,default,cx,cy)
  if k==default then return end
  local short=keyLabel(k)
  local w=math.max(26,#short*12+6)
  local scale=math.min(1,(cy==248 and 40 or 60)/w)
  local function part(settings,x,y,width,h,color)
   local image=tile(width*scale,h,cx+(x-w/2)*scale,cy-13+y)
   image:SetColorAndOpacity(color)
   S.keycap[#S.keycap+1]={image=image,settings=false}
  end
  if cy~=248 then part(false,w/2-24/scale,-2,48/scale,30,bg) end
  keyGlyph(part,k,0,0,nil,bg,ink)
 end
 cap(fireKey,"LeftMouseButton",528,534)
 cap(key,"R",601,534) cap(inspectKey,"Y",674,534) cap(panelKey,"B",883,248)
end
local function show(settings)
 local lib=StaticFindObject("/Script/UMG.Default__WidgetBlueprintLibrary")
 if not S.panel then
  controls.read()
  local cls=StaticFindObject("/Game/UI/WB_SimpleNonModalMessageQueueDisplay.WB_SimpleNonModalMessageQueueDisplay_C")
  if not ok(lib) or not ok(cls) then return end
  local ui=lib:Create(S.world,cls,S.pc)
  if not ok(ui) or not ok(ui.WidgetTree) then return end
  local p=ui.WidgetTree.RootWidget
  if not ok(p) or not p:IsA(StaticFindObject("/Script/UMG.CanvasPanel")) then return end
  S.view=ui ui:AddToViewport(9070) ui:SetVisibility(3) p:SetVisibility(3)
  local board=H.GetGameplayStatics():SpawnObject(StaticFindObject("/Script/UMG.CanvasPanel"),p)
  local slot=p:AddChildToCanvas(board)
  slot:SetAnchors({Minimum={X=.5,Y=.5},Maximum={X=.5,Y=.5}})
  slot:SetPosition({X=0,Y=0}) slot:SetSize({X=0,Y=0})
  board:SetVisibility(3) S.board=board
  local function tile(w,h,x,y)
   local t=H.GetGameplayStatics():SpawnObject(StaticFindObject("/Script/UMG.Image"),board)
   local sl=board:AddChildToCanvas(t)
   sl:SetPosition({X=(x or 0)-720,Y=(y or 0)-405}) sl:SetSize({X=w,Y=h}) t:SetVisibility(3)
   return t,sl
  end
  S.card,S.cardSlot=tile(1440,810)
  S.mark,S.slot=tile(55,4)
  Shop.init(tile)
  buildShortcuts(tile)
  Life.pick=nil Life.shopAt=S.clock+.05
  S.panel=true
  S.pc:SetIgnoreLookInput(true)
  S.pc.bShowMouseCursor=true
  controls.shared("ETBGaiaPanelOpen",true)
  lib:SetInputMode_GameAndUIEx(S.pc,ui,0,false)
 end
 S.settings=settings
 if ok(S.ui) then S.ui:SetVisibility(1) end
 local tex=StaticFindObject("/Script/Engine.Default__KismetRenderingLibrary"):ImportFileAsTexture2D(S.world,dir..(settings and "set" or S.on and (S.gun==2 and "put2" or "put") or "take")..".png")
 if not ok(tex) then close() return end
 S.card:SetBrushFromTexture(tex,false)
 S.mark:SetColorAndOpacity(col(1,.08,.04,settings and 1 or 0))
 S.slot:SetPosition({X=-296+((options:find(key,1,true) or 1)-1)*66,Y=119})
 Shop.stage(settings)
 for _,part in ipairs(S.keycap) do
  if not ok(part.image) then close() return end
  part.image:SetVisibility(part.settings==settings and 3 or 1)
 end
 log("panel "..tostring(ok(tex)))
end
-- World authority owns every hit. Other players do not need this script
-- to receive the character's normal replicated knife death.
local Friend={epoch=0,pending={}}
function Friend.set(on)
 Friend.epoch=Friend.epoch+1
 Friend.pending={} Friend.sync=true
 S.friendly=on==true
 if S.friendly then log("friendly enabled, one knife hit; authority required") end
end
function Friend.note(why)
 if S.shotMsg~=why or not S.shotMsgAt or S.clock-S.shotMsgAt>=4 then
  if S.shotMsgAt and S.clock>=S.shotMsgAt and S.clock-S.shotMsgAt<.55 then return end
  log("shot "..why)
  S.shotMsg=why S.shotMsgAt=S.clock
 end
end
local function click()
 local x,y=Shop.point()
 log("click "..x.." "..y)
 local action
 if not S.settings then action=Shop.action(x,y) end
 if S.confirming then
  if action=="cancel" or action=="yes" then
   Friend.set(action=="yes")
   S.confirming=nil S.confirm:SetVisibility(1) Shop.paint()
   Shop.focus(x,y)
  end
  return
 end
 if action=="close" then close() return end
 if action=="team" or action=="rifles" then
  if S.rosterOpen~=(action=="team") then Shop.team(action=="team") end
  return
 end
 if S.rosterOpen and action~="settings" and action~="friendly" then return end
 if action=="settings" or (S.settings and y>=0 and y<78 and x>440 and x<575) then
  if controls.shared("ETBGuideReady")==1 then
   close()
   if controls.shared("ETBGaiaSettingsRequested",true) then S.waitGuide=S.clock+.45 end
  else show(not S.settings) end
 elseif S.settings and y>=0 and y<78 and x>=575 and x<=660 then close()
 elseif S.settings then
  if y>220 and y<290 and x>=34 and x<628 then
   local i=1+math.floor((x-34)/66)
   local choice=options:sub(i,i)
   if choice==" " then return end
   key=choice
   local file=io.open(dir.."reload.ini","w")
   if file then file:write(key.."\nkeymap=2\n") file:close() end
   close() show(false) S.LeftMouseButton=true
  end
 elseif action=="friendly" then
  if S.friendly then Friend.set(false) Shop.paint() else Shop.ask() end
 else
  local index=Shop.index(x,y)
  if index then
   local epoch=Life.epoch
   close()
   if Life.epoch~=epoch or not Life.current() then return end
   if S.on and S.gun==index then choose(index)
   else Life.pick=index S.block=true end
  end
 end
end

-- Only combat pawns from this game. Narrow names deliberately exclude
-- puzzle helpers, scares, spawners, cutscene crowds and managers.
local enemies={}
for name in ([[
 Bacteria_BP_C Bacteria_Roaming_BP_C BP_Animation_C BP_Membri_C
 BP_Clump_C BP_Clump_Poolrooms_C BP_Smiler_Dash_C BP_Moth_C BP_Cave_Moth_C
 BP_Faceling_C BP_HidingPartyGoer_C BP_Hound_C BP_Hound_Hotel_C
 BP_RoamingPartygoer_C BP_RoamingPartygoer_Idle_C BP_RoamingPartygoer_Slow_C
 BP_Roaming_Smiler_C BP_SkinStealer_C BP_SkinStealer_Hotel_C
 BP_SkinStealer_Level07_C BP_SkinStealer_Cave_C BP_Strangler_C BP_Wretch_Basement_C
 BP_Wretch_House_C BP_PMShark_C BP_Partygoer_Afterparty_C BP_NPC_Type01_C BP_NPC_Type02_C
 Scratcher_BP_C Scratcher_BP_PM_C BP_DarkPartyGoer_C BP_Wretch_C BP_Faceling_Road_C
 Smiler_BP2_C BP_WanderingSnowAngel_C BP_KillerClown_C BP_CheatParty_C BP_Fish_C
]]):gmatch("%S+") do enemies[name:lower()]=true end
local function hostile(name) return enemies[name:lower()]==true end
function Friend.dead(o)
 return o.bIsDead==true or o.IsDead==true or o.HasBeenKilled==true
end
-- This one chase entity is an Actor. Its namesakes are unrelated set pieces.
function Friend.pipe(o)
 return inWorld(o) and not o.bHidden and o:GetClass():GetFullName():lower()=="blueprintgeneratedclass /game/entity/smiler_bp.smiler_bp_c"
end
-- UE4SS can return a streaming sublevel's package from Actor:GetWorld().
-- Prove membership with GameplayStatics in the current world. Never admit a
-- foreign object by a map prefix, FindAllOf, class name or location alone.
-- Separate this from inWorld(), which protects players, UI and inventory.
do
 local function value(item) return item:get() end
 local function unwrap(item)
  local good,obj=pcall(value,item)
  if good and obj then return obj end
  return item
 end
 local function stamp(o,cls)
  local id=o:GetAddress()
  return {id=id,pawn=o,tag=Life.tag(o),class=cls:GetAddress()}
 end
 local function matches(o,entry)
  return entry~=nil and ok(o) and not o:IsActorBeingDestroyed()
     and o:GetAddress()==entry.id and Life.tag(o)==entry.tag and o:GetClass():GetAddress()==entry.class
 end
 -- K2_DestroyActor may synchronously retire related pawns, or defer removal
 -- of a direct trace result until after the next peer in this game tick.
 function Friend.retired(id)
  return S.shotEpoch==Life.epoch and S.shotTime==S.clock and S.shotLevel==S.level and S.shotIds and S.shotIds[id]
 end
 function Friend.forget(id)
  if S.shotEpoch~=Life.epoch or S.shotTime~=S.clock or S.shotLevel~=S.level or not S.shotIds then
   S.shotIds={} S.shotEpoch=Life.epoch S.shotTime=S.clock S.shotLevel=S.level
  end
  S.shotIds[id]=true
  S.aiDue=nil S.aiList=nil S.aiMembers=nil S.aiEpoch=nil
 end
 function Friend.scene(o)
  if inWorld(o) then return true end
  if not ok(o) or S.aiDue~=S.clock or S.aiLevel~=S.level or S.aiEpoch~=Life.epoch or not S.aiMembers then return false end
  return matches(o,S.aiMembers[o:GetAddress()])
 end
 function Friend.registered(o)
  if inWorld(o) then return true end
  if not Friend.scene(o) or not Friend.host() then return false end
  local epoch,level=Life.epoch,S.level
  local entry=S.aiMembers[o:GetAddress()]
  local rows={}
  H.GetGameplayStatics():GetAllActorsOfClass(S.world,o:GetClass(),rows)
  if epoch~=Life.epoch or level~=S.level or S.refresh or Gate.busy() then return false end
  for i=1,#rows do
   local other=unwrap(rows[i])
   if matches(other,entry) then return true end
  end
  return false
 end
 function Friend.registration(o,ai)
  if inWorld(ai) then return true end
  if not Friend.scene(o) or inWorld(o) then return false end
  local a,b=o:GetWorld(),ai:GetWorld()
  return ok(a) and ok(b) and a:GetAddress()==b:GetAddress() and not ai:IsActorBeingDestroyed()
 end
 function Friend.gather()
  if S.aiDue==S.clock and S.aiLevel==S.level and S.aiEpoch==Life.epoch and S.aiMembers then return end
  S.aiLevel=S.level S.aiDue=S.clock S.aiEpoch=Life.epoch
  S.aiMembers={} S.aiList={}
  local epoch,level=Life.epoch,S.level
  local function current()
   return epoch==Life.epoch and level==S.level and not S.refresh and not Gate.busy()
  end
  local pawn=StaticFindObject("/Script/Engine.Pawn")
  local actor=StaticFindObject("/Script/Engine.Character")
  if not ok(pawn) or not ok(actor) or not ok(S.world) then return end
  local function add(o,registered)
   if not ok(o) or o:IsActorBeingDestroyed() or not o:IsA(pawn) then return end
   local cls=o:GetClass()
   if not hostile(cls:GetFName():ToString()) or o:IsPlayerControlled() or ok(o.PlayerState) then return end
   if not registered and not inWorld(o) then return end
   local entry=stamp(o,cls)
   if Friend.retired(entry.id) or S.aiMembers[entry.id] then return end
   S.aiMembers[entry.id]=entry
   if o:IsA(actor) then S.aiList[#S.aiList+1]=entry end
  end
  local function active()
   local found={}
   H.GetGameplayStatics():GetAllActorsOfClass(S.world,pawn,found)
   if not current() then return false end
   local function collect(item) add(unwrap(item),true) end
   for _,item in ipairs(found) do
    if epoch~=Life.epoch or S.refresh then return false end
    pcall(collect,item)
   end
   return #found>0
  end
  local good,done=pcall(active)
  if not (good and done) and current() then
   -- Legacy bindings: fall back only to the original, strictly local world.
   for _,o in ipairs(FindAllOf("Character") or {}) do pcall(add,o,false) end
  end
  if not current() then
   S.aiList=nil S.aiMembers=nil S.aiEpoch=nil S.aiDue=nil
  end
 end
end
function Friend.enemy(o)
 if not Friend.scene(o) or o.bHidden==true or o:IsPlayerControlled() or ok(o.PlayerState) then return false end
 local cls=o:GetClass()
 local key=cls:GetFName():ToString():lower()
 if not hostile(key) then return false end
 if o.RootComponent and not ok(o.RootComponent) then return false end
 local path=cls:GetFullName():lower()
 if key=="bp_fish_c" then return path=="blueprintgeneratedclass /game/entity/fish/bp_fish.bp_fish_c" end
 if key=="bp_killerclown_c" then return path=="blueprintgeneratedclass /game/entity/animatedking/bp_killerclown.bp_killerclown_c" end
 if key=="bp_cheatparty_c" then return path=="blueprintgeneratedclass /game/entity/bp_cheatparty.bp_cheatparty_c" end
 if key=="bp_animation_c" then return path:find("/game/entity/animateddoll/bp_animation.",1,true)~=nil end
 if key=="bp_npc_type01_c" or key=="bp_npc_type02_c" then return path:find("/game/level9/npc/",1,true)~=nil end
 return path:find("/game/entity/",1,true)~=nil or path:find("/game/levelplasticmariana/blueprints/entity/",1,true)~=nil
    or path:find("/game/level_afterparty/blueprints/",1,true)~=nil
    or path:find("/game/level_winterplaypark/blueprints/wanderingsnowangel/",1,true)~=nil
end
-- Both hounds carry a short movement capsule near the head. Their attack
-- sphere and box can block different trace channels before the actual mesh.
-- The caller traces past those components and supplies the first solid stop.
do
 local names={
  bp_hound_c="blueprintgeneratedclass /game/entity/hound/bp_hound.bp_hound_c",
  bp_hound_hotel_c="blueprintgeneratedclass /game/entity/hound/bp_hound_hotel.bp_hound_hotel_c"
 }
 function Friend.hound(o)
  if not ok(o) then return false end
  local cls=o:GetClass()
  if not ok(cls) then return false end
  local path=names[cls:GetFName():ToString():lower()]
  return path~=nil and cls:GetFullName():lower()==path
 end
 local function point(p)
  return p and type(p.X)=="number" and type(p.Y)=="number" and type(p.Z)=="number"
 end
 local function vector(p,q,s)
  return v(p.X+q.X*s,p.Y+q.Y*s,p.Z+q.Z*s)
 end
 local function dot(p,q) return p.X*q.X+p.Y*q.Y+p.Z*q.Z end
 local function socket(mesh,name)
  local key=FName(name)
  if not mesh:DoesSocketExist(key) then return end
  local p=mesh:GetSocketLocation(key)
  if point(p) then return v(p.X,p.Y,p.Z) end
 end
 local function meshTrace(mesh,a,b)
  local hit={}
  if mesh:K2_LineTraceComponent(a,b,false,false,false,{},{},{},hit) then return hit end
 end
 function Friend.houndRay(o,a,b,limit)
  if not Friend.scene(o) or not Friend.hound(o) or o.bHidden or o:IsPlayerControlled() or ok(o.PlayerState)
     or not point(a) or not point(b) or not (limit and limit>.1) then return end
  local u=vector(b,a,-1)
  local length=math.sqrt(dot(u,u))
  if not (length>.1) then return end
  u=v(u.X/length,u.Y/length,u.Z/length)
  local best=math.min(limit,length)
  local hit,physical=nil,false
  local cap=o.CapsuleComponent
  local mesh=o.Mesh
  local haveMesh=ok(mesh)
  if haveMesh and (mesh.bHiddenInGame or not mesh:IsVisible()) then return end
  local scale=1
  if ok(cap) then
   local r=cap:GetScaledCapsuleRadius()
   if not (r>0) then return end
   scale=math.min(2,r/26.58237)
  end
  -- Keep unrelated shots cheap. The longest measured limb is 140 cm from
  -- the root, including the two hotel poses. This test never awards a hit.
  local root=vector(o:K2_GetActorLocation(),a,-1)
  local closest=vector(root,u,-math.min(best,math.max(0,dot(root,u))))
  if dot(closest,closest)>(210*math.max(1,scale))^2 then return end
  if haveMesh then
   local good,h=pcall(meshTrace,mesh,a,b)
   if good and h and type(h.Distance)=="number" and h.Distance>.1 and h.Distance<length
      and (type(h.Time)~="number" or h.Time>0) then
    physical=true
    if h.Distance<best then hit=h best=h.Distance end
   end
  end
  -- Intersect a finite capsule, keeping the entry on the original camera
  -- ray. A joint behind cover must never become a target by clamping t.
  local function part(p,q,r,bone)
   local axis=vector(q,p,-1)
   local rel=vector(a,p,-1)
   local ll=dot(axis,axis)
   local function accept(t)
    if t>.1 and t<best then
     best=t
     hit={ImpactPoint=vector(a,u,t),Distance=t,BoneName=bone and FName(bone)}
    end
   end
   local function sphere(x)
    local d=dot(x,u)
    local det=d*d-dot(x,x)+r*r
    if det>=0 then accept(-d-math.sqrt(det)) end
   end
   sphere(rel)
   if ll<.0001 then return end
   sphere(vector(a,q,-1))
   local au,ar=dot(axis,u),dot(axis,rel)
   local c=ll-au*au
   if c<.0001 then return end
   local d=ll*dot(rel,u)-ar*au
   local det=d*d-c*(ll*(dot(rel,rel)-r*r)-ar*ar)
   if det<0 then return end
   local t=(-d-math.sqrt(det))/c
   local along=ar+t*au
   if along>0 and along<ll then accept(t) end
  end
  if haveMesh then
   local head=socket(mesh,"Bone_head01")
   local nose=socket(mesh,"Bone_nose01")
   if head and nose then
    local face=vector(nose,head,-1)
    local span=math.sqrt(dot(face,face))
    -- The nose and jaw extend beyond the stock head physics body. Keep
    -- the added volume inside the moving face, including when it looks up.
    if span>12*scale and span<48*scale then
     part(vector(head,face,.16),vector(head,face,.72),math.min(11.5*scale,.33*span),"Bone_head01")
    end
   end
   if not physical then
    local pelvis=socket(mesh,"Bip001-Pelvis")
    local spine=socket(mesh,"Bip001-Spine1")
    local neck=socket(mesh,"Bip001-Neck")
    if pelvis and spine and neck then
     part(pelvis,spine,13*scale,"Bip001-Spine")
     part(spine,neck,13*scale,"Bip001-Spine2")
     if head then part(neck,head,9*scale,"Bip001-Neck") end
    elseif not head then haveMesh=false end
   end
  end
  if not haveMesh and ok(cap) then
   local radius=math.min(54,cap:GetScaledCapsuleRadius()*.98)
   local span=math.min(108,cap:GetScaledCapsuleHalfHeight())-radius
   if radius>0 and span>=0 then
    local c=cap:K2_GetComponentLocation()
    local axis=o:GetActorUpVector()
    part(vector(c,axis,span),vector(c,axis,-span),radius)
   end
  end
  if hit then return best,hit end
 end
end
-- Several enemies use a small upright movement capsule and a much wider
-- interaction volume. Neither describes wings, shoulders or a long muzzle.
-- A positive range to a sensor is not proof of a hit, even on a direct shot.
do
 local precise={
  bp_skinstealer_c="blueprintgeneratedclass /game/entity/skinstealer/bp_skinstealer.bp_skinstealer_c",
  bp_skinstealer_hotel_c="blueprintgeneratedclass /game/entity/skinstealer/bp_skinstealer_hotel.bp_skinstealer_hotel_c",
  bp_skinstealer_level07_c="blueprintgeneratedclass /game/entity/skinstealer/bp_skinstealer_level07.bp_skinstealer_level07_c",
  bp_skinstealer_cave_c="blueprintgeneratedclass /game/entity/skinstealer/cave/bp_skinstealer_cave.bp_skinstealer_cave_c",
  bp_strangler_c="blueprintgeneratedclass /game/entity/strangler/bp_strangler.bp_strangler_c",
  bp_partygoer_afterparty_c="blueprintgeneratedclass /game/level_afterparty/blueprints/bp_partygoer_afterparty.bp_partygoer_afterparty_c",
  bp_wanderingsnowangel_c="blueprintgeneratedclass /game/level_winterplaypark/blueprints/wanderingsnowangel/bp_wanderingsnowangel.bp_wanderingsnowangel_c",
 }
 function Friend.sensorBody(o)
  if not o or not Friend.scene(o) then return false end
  if Friend.hound(o) then return true end
  local cls=o:GetClass()
  local want=precise[cls:GetFName():ToString():lower()]
  return want~=nil and cls:GetFullName():lower()==want
 end
 local function segment(mesh,a,b)
  local raw={}
  if mesh:K2_LineTraceComponent(a,b,false,false,false,{},{},{},raw) then return raw end
 end
 function Friend.surface(o,a,b,limit,dx,dy,dz)
  if Friend.hound(o) then
   local distance,hit=Friend.houndRay(o,a,b,limit)
   return distance,hit,true
  end
  local p=o:K2_GetActorLocation()
  local x,y,z=p.X-a.X,p.Y-a.Y,p.Z-a.Z
  local t=math.min(limit,math.max(0,x*dx+y*dy+z*dz))
  if (x-t*dx)^2+(y-t*dy)^2+(z-t*dz)^2>275^2 then return end
  local mesh=o.Mesh
  if not ok(mesh) or not mesh:IsVisible() or mesh.bHiddenInGame then return end
  local safe,h=pcall(segment,mesh,a,b)
  if safe and h and type(h.Distance)=="number" and h.Distance>.10 and h.Distance<limit
     and (type(h.Time)~="number" or h.Time>0) then return h.Distance,h,true end
 end
end
-- Capsule fallback for pawns which ignore both visibility and profile
-- queries. World geometry always caps the distance, even on a miss.
local function partyRay(a,b,limit,shooter,includeAI,sensors)
 local dx,dy,dz=(b.X-a.X)/12000,(b.Y-a.Y)/12000,(b.Z-a.Z)/12000
 local xy=dx*dx+dy*dy
 local best,who=limit,nil
 local meshHit,meshOwner
 local seenBody={}
 local function test(o,enemy)
  local id=o:GetAddress()
  if seenBody[id] then return end
  seenBody[id]=true
  if enemy then
   if not Friend.scene(o) or (shooter:HasAuthority() and not o:HasAuthority()) or not Friend.enemy(o) then return end
   local okTest,d,h,only=pcall(Friend.surface,o,a,b,best,dx,dy,dz)
   if okTest then
    if d and d>0 and d<best then best,who,meshHit,meshOwner=d,o,h,o end
    if only then return end
   elseif Friend.hound(o) then return end
  end
  local cap=o.CapsuleComponent
  if not ok(cap) then return end
  local r=math.min(154,cap:GetScaledCapsuleRadius()*.98)
  local h=math.min(195,cap:GetScaledCapsuleHalfHeight())-r
  if r<=0 or h<0 then return end
  local c=o:K2_GetActorLocation()
  local x,y,z=c.X-a.X,c.Y-a.Y,c.Z-a.Z
  local dot=x*dx+y*dy
  local d=x*x+y*y-r*r
  local q=dot*dot-xy*d
  if q<0 then return end
  if xy>1e-8 then
   local t=(dot-math.sqrt(q))/xy
   if t>0 and t<best and math.abs(z-dz*t)<=h then best,who=t,o end
  end
  for side=-1,1,2 do
   local k=z+h*side
   local proj=dot+k*dz
   local disc=proj*proj-d-k*k
   if disc>=0 then
    local t=proj-math.sqrt(disc)
    if t>0 and t<best then best,who=t,o end
   end
  end
 end
 local cls=StaticFindObject("/Script/Engine.Character")
 if not ok(cls) then return end
 local gs=S.world.GameState
 local roster=inWorld(gs) and gs.PlayerArray
 if roster and #roster<=32 then
  for i=1,#roster do
   local ps=roster[i]
   if inWorld(ps) then
    local o=ps.PawnPrivate
    if inWorld(o) and o:GetAddress()~=shooter:GetAddress() and o:IsA(cls) and o:IsPlayerControlled() then test(o) end
   end
  end
 end
 if includeAI then
  -- A large detection volume can contain the muzzle. Its owner is still
  -- eligible only if the body intersects the shot before the first wall.
  for i=2,#(sensors or {}) do test(sensors[i],true) end
  if not S.aiList then return who,best end
  for i=#S.aiList,1,-1 do
   local entry=S.aiList[i]
   local o=entry.pawn
   if not Friend.scene(o) or o:GetAddress()~=entry.id or not o:IsA(cls) or (shooter:HasAuthority() and not o:HasAuthority()) then
    table.remove(S.aiList,i)
   else test(o,true) end
  end
 end
 return who,best,who==meshOwner and meshHit or nil
end
do
 local function deref(value)
  if not value then return end
  local good,actor=pcall(function() return value:Get() end)
  if good and actor then return actor end
  return value
 end
 local function hitActor(hit)
  local good,o=pcall(H.GetActorFromHitResult,hit)
  if good and Friend.scene(o) then return o end
  local actor=deref(hit.Actor)
  if actor and actor.IsValid and Friend.scene(actor) then return actor end
  local comp=deref(hit.Component)
  if comp and comp.IsValid and ok(comp) then return comp:GetOwner() end
 end
 local function pawnOf(o,cls)
  if not Friend.scene(o) then return end
  if o:IsA(cls) then return o end
  if o.GetAttachParentActor then
   local p=o:GetAttachParentActor()
   if Friend.scene(p) and p:IsA(cls) then return p end
  end
 end
 local function impact(hit,a,reach)
  local x=hit.ImpactPoint
  if not x or type(x.X)~="number" or type(x.Y)~="number" or type(x.Z)~="number" then return 0 end
  local d=math.sqrt((x.X-a.X)^2+(x.Y-a.Y)^2+(x.Z-a.Z)^2)
  -- This UE4SS build can set bStartPenetrating for valid distant hits.
  -- Never shoot past a real initial overlap or an invalid first contact.
  if not (d>.10 and d<=reach+1) or (type(hit.Time)=="number" and hit.Time<=0) then return 0 end
  return math.min(d,reach)
 end
 function Friend.cast(shooter,a,r)
  local epoch,level=Life.epoch,S.level
  Friend.gather()
  if epoch~=Life.epoch or level~=S.level or S.refresh or Gate.busy() then return nil,{},0,"world changed" end
  local p,y=math.rad(r.Pitch),math.rad(r.Yaw)
  local ux,uy,uz=math.cos(p)*math.cos(y),math.cos(p)*math.sin(y),math.sin(p)
  local function endpoint(d) return v(a.X+d*ux,a.Y+d*uy,a.Z+d*uz) end
  local b,hit,zero=endpoint(12000),{},col(0,0,0,0)
  local sys=H.GetKismetSystemLibrary()
  local cls=StaticFindObject("/Script/Engine.Pawn")
  local limit,o=12000,nil
  local skip={shooter}
  local function candidate(out)
   local good,raw=pcall(hitActor,out)
   if not good or not Friend.scene(raw) then return end
   if Friend.pipe(raw) then
    -- Reject grazing hits on the large trigger sphere surrounding the model.
    local p=raw:K2_GetActorLocation()
    local x,y,z=p.X-a.X,p.Y-a.Y,p.Z-a.Z
    local t=x*ux+y*uy+z*uz
    if t>0 and t<12000 and (x-t*ux)^2+(y-t*uy)^2+(z-t*uz)^2<=105^2 then return raw end
    return
   end
   return pawnOf(raw,cls)
  end
  local function sensor(body)
   if not body or not body:IsA(cls) or #skip>5 or not Friend.enemy(body) or not ok(body.CapsuleComponent) then return false end
   for _,x in ipairs(skip) do if x:GetAddress()==body:GetAddress() then return false end end
   skip[#skip+1]=body
   return true
  end
  -- Recheck visibility after each ignored enemy sensor. Never ignore a
  -- wall, scenery, player, unknown entity or a failed trace.
  while true do
   hit={}
   local blocked=sys:LineTraceSingle(shooter,a,b,0,true,skip,0,hit,true,zero,zero,0)
   if blocked==false then break end
   if blocked~=true then return nil,hit,0,"trace failed" end
   local d=impact(hit,a,12000)
   local body=candidate(hit)
   if d>0 and not Friend.sensorBody(body) then limit,o=d,body break end
   if not sensor(body) then return nil,hit,0,"initial contact" end
  end
  if not o and sys.LineTraceSingleByProfile then
   while true do
    local other={}
    local good,solid=pcall(function()
     return sys:LineTraceSingleByProfile(shooter,a,endpoint(limit),FName("Pawn"),false,skip,0,other,true,zero,zero,0)
    end)
    if not good or solid==nil then return nil,other,0,"profile trace failed" end
    if not solid then break end
    local d=impact(other,a,limit)
    local body=candidate(other)
    if d>0 and not Friend.sensorBody(body) then o,limit,hit=body,d,other break end
    if not sensor(body) then return nil,other,0,"profile initial contact" end
   end
  end
  local fine,other,distance,surface=pcall(partyRay,a,b,limit,shooter,shooter:HasAuthority() or shooter:GetAddress()==S.id,skip)
  if fine and other then
   if surface then hit=surface elseif not o or o:GetAddress()~=other:GetAddress() then hit={ImpactPoint=endpoint(distance)} end
   o,limit=other,distance
  elseif not fine then
   warnOnce("capsule check: "..tostring(other))
   return nil,hit,0,"capsule trace failed"
  end
  return o,hit,limit,(o and "pawn" or limit<12000 and "world obstruction" or "miss")
 end
end
do
 local path="/Game/Game/BPCharacter_Demo.BPCharacter_Demo_C"
 local function same(a,b) return ok(a) and ok(b) and a:GetAddress()==b:GetAddress() end
 function Friend.host()
  if not Life.current() then return false end
  local w,pc=S.world,S.pc
  return ok(w) and w:GetAddress()==S.level and inWorld(pc) and pc:IsLocalPlayerController()
    and pc:HasAuthority() and inWorld(S.pawn) and S.pawn:GetAddress()==S.id
    and same(pc.Pawn,S.pawn) and S.pawn:HasAuthority() and S.pawn:IsLocallyControlled()
    and H.GetKismetSystemLibrary():IsServer(w)
 end
 local function participant(a,cls,finishingLocal)
  if not inWorld(a) or not a:IsA(cls) or not a:HasAuthority() or not a:IsPlayerControlled()
    or a.bIsDead==true or a.IsDead==true or (a.HasBeenKilled==true and not finishingLocal) then return end
  local ps,pc=a.PlayerState,a.Controller
  if not inWorld(ps) or ps.bIsInactive==true or not inWorld(pc) or not same(pc.Pawn,a) or not same(pc.PlayerState,ps)
    or not same(ps.PawnPrivate,a) then return end
  return ps
 end
-- An automatic rifle may fire while a player or a remote weapon is inside
 -- its tick. Never remove possession from that call stack. Queue only scalar
 -- identities, and look up both characters afresh for each Blueprint event.
 local function identify(p,ps)
  local pc=p.Controller
  return {pawn=p:GetAddress(),name=Life.tag(p),ps=ps:GetAddress(),n=Life.tag(ps),
    pc=pc:GetAddress(),controller=Life.tag(pc),id=ps.PlayerId}
 end
 -- On a listen server the host is both client and authority. KillClient sets
 -- HasBeenKilled synchronously on this one local pawn. This is the midpoint
 -- of one accepted event, not permission to start a new shot from a dead host.
 local function markedHost(q)
  if not q.remote or not Friend.busy or not S.play or S.transition or q.other.pawn~=S.id
    or q.other.name~=S.pawnTag or not ok(S.world) or S.world:GetAddress()~=S.level then return false end
  local pc=Life.localPC()
  local actor=pc and pc.Pawn
  return inWorld(pc) and pc:GetAddress()==q.other.pc and Life.tag(pc)==q.other.controller
    and pc:HasAuthority() and pc:IsLocalPlayerController() and inWorld(actor)
    and actor:GetAddress()==S.id and Life.tag(actor)==q.other.name and actor:HasAuthority()
    and actor:IsLocallyControlled() and actor:IsPlayerControlled() and actor.HasBeenKilled==true
    and actor.IsDead==false and actor.bIsDead==false and H.GetKismetSystemLibrary():IsServer(S.world)
 end
 local function current(q,afterClient)
  return S.friendly and not Gate.busy() and q.epoch==Life.epoch and q.mode==Friend.epoch
   and (not q.remote or q.remote==Friend.permit(q.own.id,q.own.ps))
   and q.level==S.level and q.root==S.persistent and not S.refresh and not Life.loading
   and not Life.map and controls.shared("MMSHostNoTeamFire")~=true
   and (Friend.host() or (afterClient and markedHost(q)))
 end
 local function player(row,stamp,cls,afterClient)
  if not inWorld(row) or row:GetAddress()~=stamp.ps or row.PlayerId~=stamp.id or Life.tag(row)~=stamp.n then return end
  local o=row.PawnPrivate
  if not inWorld(o) or o:GetAddress()~=stamp.pawn or Life.tag(o)~=stamp.name then return end
  if not same(participant(o,cls,afterClient),row) then return end
  local pc=o.Controller
  if pc:GetAddress()==stamp.pc and Life.tag(pc)==stamp.controller then return o end
 end
 local function resolve(q,afterClient)
  if not current(q,afterClient) then return end
  local gs=S.world.GameState
  local rows=inWorld(gs) and gs.PlayerArray
  if not rows or #rows<2 or #rows>32 then return end
  local cls=StaticFindObject(path)
  if not ok(cls) then return end
  local a,b
  for i=1,#rows do
   local row=rows[i]
   if inWorld(row) then
    local key=row:GetAddress()
    if key==q.own.ps then
     if a then return end
     a=player(row,q.own,cls)
    elseif key==q.other.ps then
     if b then return end
     b=player(row,q.other,cls,afterClient and q.remote and q.other.pawn==S.id)
    end
   end
  end
  if not a or not b or same(a,b) or not current(q,afterClient) or b.CanKill==false or b.bCanBeDamaged==false then return end
  return b
 end
 local function dispatch(q)
  if not current(q) or os.clock()>q.untilTime then return end
  if not ok(StaticFindObject(path..":KillClient")) or not ok(StaticFindObject(path..":KillServer")) then
   warnOnce("character death events unavailable") return
  end
  local target=resolve(q)
  if not target then return end
  -- Reserve the life before calling either event. Re-entry, a volley and a
  -- rapid settings toggle cannot submit a second request for that same life.
  Friend.cooldown[q.key]=os.clock()+3
  log("friendly hit 1/1, deferred character events")
  if target:KillClient(FName("Knife(BP_Item_Knife)"))==false then return end
  target=nil
  -- KillClient can synchronously detach or replace an actor. Reacquire from
  -- GameState, including the original controller, and never use a held wrapper.
  local liveTarget=resolve(q,true)
  if liveTarget then liveTarget:KillServer(true) end
 end
 Friend.cooldown={}
 function Friend.hit(shooter,o)
  if Friend.busy then return end
  if not S.friendly or not Friend.host() or not inWorld(o) or same(o,shooter) then return end
  if controls.shared("MMSHostNoTeamFire")==true then Friend.note("room protection") return end
  local cls=StaticFindObject(path)
  if not ok(cls) then return end
  local own,other=participant(shooter,cls),participant(o,cls)
  if not own or not other or same(own,other) then Friend.note("player state invalid") return end
  if o.CanKill==false or o.bCanBeDamaged==false then Friend.note("player protected") return end
  local now=os.clock()
  local key=table.concat({other:GetAddress(),o:GetAddress(),Life.tag(o),S.level},"/")
  for k,t in pairs(Friend.cooldown) do if t<=now then Friend.cooldown[k]=nil end end
  if Friend.pending[key] or Friend.cooldown[key] then return end
  local q={epoch=Life.epoch,mode=Friend.epoch,level=S.level,root=S.persistent,
    own=identify(shooter,own),other=identify(o,other),key=key,at=now+.018,untilTime=now+.45}
  if q.own.pawn~=S.id then
   q.remote=Friend.permit(q.own.id,q.own.ps)
   if not q.remote then return end
  end
  if resolve(q) then Friend.pending[key]=q end
 end
 local function drain()
  if Friend.busy or not next(Friend.pending) then return false end
  local now=os.clock()
  for k,q in pairs(Friend.pending) do
   if q.epoch~=Life.epoch or q.mode~=Friend.epoch or q.untilTime<now or Gate.busy() then
    Friend.pending[k]=nil
   elseif now>=q.at and not Friend.inFrame then
    Friend.pending[k]=nil Friend.busy=true
    local success,e=pcall(dispatch,q)
    Friend.busy=false
    if not success then warnOnce("team hit canceled: "..tostring(e)) end
    break
   end
  end
  return false
 end
 LoopInGameThreadWithDelay(16,drain)

 -- Only an idle/fire frame uses this spare phase. Old clients emit zero,
 -- and reload and inspection keep their original animation timing.
 Friend.marker=175 Friend.normal=174
 function Friend.clear(p)
  local f=p.fire
  if f then
   -- A late pair of packets must not replay the last shot after stowing.
   -- Keep only the scalar sequence and timing for this exact life.
   p.previous={life=f.life,world=f.world,root=f.root,id=f.id,tag=f.tag,
     counter=f.counter,shot=f.shot,at=S.clock}
  end
  p.fire=nil
 end
 local permitSerial=0
 local function finite(x) return type(x)=="number" and math.abs(x)<math.huge end
 function Friend.peer(p,shooter,mode,gun,counter,age,phase,t,ps)
  local armed=mode==1 and (phase==Friend.marker or phase==Friend.normal)
  if (not armed and mode~=2 and mode~=3) or not shooter or not Friend.host()
    or not inWorld(shooter) or same(shooter,S.pawn) or not shooter:HasAuthority()
    or not inWorld(ps) or ps.bIsInactive==true or ps.PlayerId~=p.id or Life.tag(ps)~=p.name
    or not same(shooter.PlayerState,ps) or not same(ps.PawnPrivate,shooter)
    or ps:GetAddress()~=p.ptr then Friend.clear(p) return end
  local pc=shooter.Controller
  if not ok(pc) then pc=nil
  elseif not inWorld(pc) or not same(pc.Pawn,shooter) or not same(pc.PlayerState,ps)
    or not pc:HasAuthority() or not shooter:IsPlayerControlled() then Friend.clear(p) return end
  local f=p.fire
  local id,tag=shooter:GetAddress(),Life.tag(shooter)
  local prev=f or p.previous
  local recent=prev and prev.life==Life.epoch and prev.id==id and prev.tag==tag
    and prev.world==S.level and prev.root==S.persistent and t>=prev.at
    and ((f and p.expires and p.expires>=t) or (not f and t-prev.at<.45))
  -- Old samples cannot rewind the baseline through a phase or gun change.
  local n=recent and ((counter-prev.counter)&255) or 0
  if n>=128 then return end
  local continuous=recent and f and (not pc or (pc:GetAddress()==f.pc and Life.tag(pc)==f.controller))
  if not continuous or f.epoch~=Friend.epoch or f.gun~=gun or (armed and f.phase~=phase) then
   Friend.clear(p)
   if armed and pc then
    p.previous=nil
    p.fire={id=id,tag=tag,epoch=Friend.epoch,life=Life.epoch,gun=gun,world=S.level,root=S.persistent,
      pc=pc:GetAddress(),controller=Life.tag(pc),counter=counter,at=t,phase=phase,
      shot=recent and prev.shot or nil}
   end
   return
  end
  if not armed then
   f.permit=nil f.retry=nil
   if n>0 then f.counter=counter f.at=t end
   return
  end
  if not pc then f.permit=nil end
  if Friend.busy then return end
  local minimum=weapons[gun].interval*.70
  if n>0 then
   local elapsed=t-(f.shot or f.at)
   f.counter=counter f.at=t f.retry=nil
   -- At most one current shot after one missing sample. Never reconstruct
   -- an absent shot or accept a burst for a large counter jump.
   if age>=12 or n>2 or (n==2 and elapsed<minimum*(f.shot and 2 or 1)) then return end
   f.retry=t+math.min(.16,(12-age)*.02)
  else
   -- The sender repeats at 81 ms. Only a newer age for this exact
   -- uncommitted edge can retry a transient controller or timing failure.
   if not f.retry or t>=f.retry or age>=12 then f.retry=nil return end
   if age<=f.age then return end
   f.retry=nil
  end
  f.age=age
  if not pc or (f.shot and t-f.shot<minimum) then return end
  local eye=shooter.BaseEyeHeight
  if not finite(eye) or eye<0 or eye>140 then return end
  local pos=shooter:K2_GetActorLocation()
  if not pos or not finite(pos.X) or not finite(pos.Y) or not finite(pos.Z) then return end
  local a=v(pos.X,pos.Y,pos.Z+eye)
  local r=pc:GetControlRotation()
  if not r or not finite(r.Pitch) or not finite(r.Yaw) then return end
  local epoch=Life.epoch
  if p.fire~=f or f.life~=epoch or f.epoch~=Friend.epoch or not Friend.host() then return end
  -- Commit before tracing, even on a miss. Repeats must never re-aim a
  -- resolved shot. Origin, rotation and visibility belong to the host.
  f.retry=nil f.shot=t
  local allow=phase==Friend.marker and S.friendly==true
  if allow and not f.permit then permitSerial=permitSerial+1 f.permit=permitSerial end
  Friend.resolve(shooter,a,r,false,allow)
  if epoch==Life.epoch and not Life.current() then
   S.removal=nil S.ready=false S.refresh=true normalInput()
  end
 end
end

local function lastEnemy(removed)
 -- No round-end signal in this game. An empty or unavailable AI registry
 -- alone is insufficient: require a positive pre-kill observation as well.
 -- Avoid a process-wide scan when another active AI is already visible.
 for _,entry in ipairs(S.aiList or {}) do
  local o=entry.pawn
  if entry.id~=removed and inWorld(o) and o:GetAddress()==entry.id and o:HasAuthority()
     and Friend.enemy(o) and ok(o.Controller) then return false end
 end
 local list=FindAllOf("AIController")
 if not list then return false end
 local saw=false
 for _,ai in ipairs(list) do
  if inWorld(ai) then
   local p=ai.Pawn
   if inWorld(p) and not p:IsPlayerControlled() then
    if p:GetAddress()==removed then saw=true
    elseif hostile(p:GetClass():GetFName():ToString():lower()) then return false end
   end
  end
 end
 return saw
end
local function headshot(hit,o)
 local bone=hit.BoneName
 local name=bone and bone:ToString():lower()
 if name and name~="" and name~="none" then
  return name:find("head",1,true)~=nil or name:find("skull",1,true)~=nil
 end
 -- Capsule hits have no bone. Only accept a nearby named head socket.
 local mesh=o.Mesh
 if not ok(mesh) or not hit.ImpactPoint then return false end
 for _,joint in ipairs({"head","Head","Bip001-Head","mixamorig:Head"}) do
  local key=FName(joint)
  if mesh:DoesSocketExist(key) then
   local h=mesh:GetSocketLocation(key)
   local p=hit.ImpactPoint
   return (p.X-h.X)^2+(p.Y-h.Y)^2+(p.Z-h.Z)^2<=22^2
  end
 end
 return false
end
local function burst(head,finish)
 local chained=S.lastKill and S.clock>=S.lastKill and S.clock-S.lastKill<=12
 S.chain=chained and math.min(5,(S.chain or 0)+1) or 1
 S.lastKill=S.clock S.bloom=S.clock S.frameN=nil S.head=head==true
 local played=Audio.play("Kill"..S.chain)
 if S.gun==2 and S.head then Audio.play("Head") end
 if S.gun==1 and finish and (not S.finisherAt or S.clock-S.finisherAt>8) then
  S.finisherAt=S.clock Audio.play("Finish")
 end
 log("kill confirmed stage="..S.chain.." audio="..tostring(played or false).." "..current().id.." head="..tostring(S.head))
 guard(crestFrame)
end
function Friend.resolve(shooter,a,r,ownShot,allowTeam)
 if not inWorld(shooter) or Friend.dead(shooter) or S.refresh or S.transition then return end
 local epoch=Life.epoch
 local o,hit,distance,reason=Friend.cast(shooter,a,r)
 if epoch~=Life.epoch or S.refresh then return end
 if ownShot then S.traceLength=distance end
 if not Friend.host() then
  if ownShot then Friend.note(S.gunPaired and "client paired, host decides" or "client without paired host") end
  return
 end
 if not Friend.scene(o) then Friend.note(reason) return end
 if not inWorld(shooter) or not shooter:HasAuthority() or shooter:GetAddress()==o:GetAddress() then return end
 if not o:HasAuthority() then Friend.note("no target authority") return end
 local class=o:GetClass():GetFName():ToString()
 if not Friend.pipe(o) then
  if o:IsPlayerControlled() or ok(o.PlayerState) then
   if allowTeam and S.friendly then Friend.hit(shooter,o) else Friend.note("friendly blocked") end
   return
  end
  if not Friend.enemy(o) then Friend.note("protected or unknown pawn "..class) return end
  local ai=o.Controller
  if ok(ai) and (not Friend.registration(o,ai) or not ai:IsA(StaticFindObject("/Script/AIModule.AIController"))
     or not ok(ai.Pawn) or ai.Pawn:GetAddress()~=o:GetAddress()) then
   Friend.note("controller mismatch "..class) return
  end
 end
 if o:IsActorBeingDestroyed() then return end
 local id=o:GetAddress()
 if Friend.retired(id) then return end
 if ownShot then
  local good,head=pcall(headshot,hit,o)
  local checked,final=false,false
  if S.gun==1 then checked,final=pcall(lastEnemy,id) end
  if epoch~=Life.epoch or not Friend.scene(o) or o:GetAddress()~=id then return end
  local full=o:GetFullName():match("^%S+ (.+)$")
  local kind=o:GetClass()
  if not ok(kind) then return end
  -- Retain scalar metadata only, never the victim or its reflected class.
  local path=kind:GetFullName():match("^%S+ (.+)$")
  S.removal={id=id,epoch=epoch,class=class,full=full,path=path,kindId=kind:GetAddress(),root=ok(o.RootComponent),at=S.clock,level=S.level,player=S.id,head=good and head,final=checked and final}
 end
 if epoch~=Life.epoch or not Friend.host() or not Friend.scene(o) or o:GetAddress()~=id
   or not o:HasAuthority() or not inWorld(shooter) or Friend.dead(shooter) then
  if ownShot then S.removal=nil end
  return
 end
 if not Friend.registered(o) or epoch~=Life.epoch or S.refresh or Gate.busy()
    or not Friend.host() or not Friend.scene(o) or o:GetAddress()~=id or o:IsActorBeingDestroyed() then
  if ownShot then S.removal=nil end
  return
 end
 Friend.forget(id)
 log("enemy hit "..class..(ownShot and " local" or " paired"))
 o:K2_DestroyActor()
end
local function trace()
 S.traceLength=12000
 local cam=S.pc.PlayerCameraManager
 if not ok(cam) then Friend.note("camera unavailable") return end
 Friend.resolve(S.pawn,cam:GetCameraLocation(),cam:GetCameraRotation(),true,S.friendly==true)
end
local function checkRemoval()
 local q=S.removal
 if not q or S.clock-q.at<.07 then return end
 S.removal=nil
 if q.epoch~=Life.epoch or q.level~=S.level or q.player~=S.id or S.clock-q.at>.5
   or not S.on or not Life.current() then return end
 -- The UObject, its root and its name can all survive until the next GC.
 -- Use the live world registry first. For multiple instances of one type,
 -- verify identity rather than testing for absence of the entire class.
 local function inScene()
  local kind=q.path and StaticFindObject(q.path)
  if not ok(kind) or kind:GetAddress()~=q.kindId then return end
  local stat=H.GetGameplayStatics()
  local first=stat:GetActorOfClass(S.world,kind)
  if not ok(first) then return false end
  local firstId=first:GetAddress()
  if firstId==q.id then return true end
  local found={}
  stat:GetAllActorsOfClass(S.world,kind,found)
  local saw=false
  for _,item in ipairs(found) do
   local actor=item
   if not actor.GetAddress then actor=item:get() end
   if not ok(actor) then return end
   local id=actor:GetAddress()
   if id==q.id then return true end
   if id==firstId then saw=true end
  end
  if saw then return false end
 end
 local good,active=pcall(inScene)
 if good and active~=nil then
  if active then Friend.note("enemy still active "..q.class) return end
  if q.epoch==Life.epoch and Life.current() then burst( q.head,q.final) end return
 end
 local function remains(actor)
  if not ok(actor) or actor:GetAddress()~=q.id or actor:IsActorBeingDestroyed() then return false end
  if q.root and (not ok(actor.RootComponent) or not actor:HasAuthority()) then
   local p=actor:K2_GetActorLocation()
   if p.X==0 and p.Y==0 and p.Z==0 then return false end
  end
  return true
 end
 local objects=FindAllOf(q.class)
 if not objects and not q.full then return end
 if not objects and remains(StaticFindObject(q.full)) then return end
 for _,actor in ipairs(objects or {}) do
  if remains(actor) then Friend.note("enemy still present "..q.class) return end
 end
 if q.epoch==Life.epoch and Life.current() then burst(q.head,q.final) end
end
local function reload()
 if S.ammo>=current().rounds or S.reload then return end
 log("reload "..S.ammo) S.inspect=nil S.reload=S.clock S.phase=0
 Audio.play("Reload")
end
local function pose()
 local t=S.clock
 local age=t-S.shot
 local recon=S.gun==2
 local aim=smooth(S.zoom or 0)
 local function impulse(t)
  if t<0 or t>.202 then return 0 end
  if t<.028 then return smooth(t/.028) end
  return (1-smooth((t-.028)/.151))*(1-.23*smooth((t-.028)/.053))-.046*math.sin(math.pi*smooth((t-.11)/.092))
 end
 local k=(impulse(Rig.presentation("recoilTime",S.shot,t))+impulse(t-(S.tailShot or -10)))*current().kick*(1-.64*aim)
 local vel=S.pawn:GetVelocity()
 local speed=math.min(1,math.sqrt(vel.X^2+vel.Y^2)/355)
 local dt=math.min(.08,math.max(0,t-(S.poseAt or t)))
 S.poseAt=t
 S.walk=blend(S.walk or 0,speed,1-math.exp(-dt*10))
 S.stride=((S.stride or 0)+dt*(6+4*S.walk))%(2*math.pi)
 local walk=S.walk*(1-.83*aim)
 local mode,time="hold",0
 local x,y,z,p,yw,r,lens=interpolate(hip[S.gun],ads[S.gun],aim)
 local dx,dy,dz=0,0,0
 if S.reload then
  time=Rig.presentation("motionTime",S.reload,t) mode="reload"
  x,y,z,p,yw,r,lens=curve(reloadSeq[S.gun],time)
  local loose=recon and .49 or .55
  local away=recon and 1.01 or .96
  local fresh=recon and 1.18 or 1.07
  local seated=recon and 1.77 or 1.52
  local drop=smooth((time-loose)/(away-loose))*(1-smooth((time-fresh)/(seated-fresh)))
  local lateral=smooth((time-away)/(fresh-away))
  dx=blend(118,79,lateral)*drop*drop dy=-23*drop dz=-227*drop
 elseif S.inspect then
  time=Rig.presentation("motionTime",S.inspect,t) mode="inspect"
  x,y,z,p,yw,r,lens=curve(inspectSeq[S.gun],time)
 elseif t-S.draw<(recon and 1.35 or 1.9) and age>t-S.draw and not S.scope and t>(S.adsCut or -1) then
  time=Rig.presentation("motionTime",S.draw,t) mode="draw"
  x,y,z,p,yw,r,lens=curve(drawSeq[S.gun],time)
 end
 local a=S.stride
 -- Use an interruptible blend for cancelling an inspection or a draw.
 -- The cached visual state is pure numbers, so interrupted actions can
 -- never hold actors belonging to a retired world.
 local prev=S.lastPose
 if prev and prev.mode~=mode and prev.mode~="hold" and not prev.ending then
  S.recover=prev S.recoverAt=t S.settle=S.bufferShot and .131 or (age<.12 and .106 or .185)
 end
 if S.recover then
  local u=(t-S.recoverAt)/S.settle
  if u>=1 then S.recover=nil
  else
   local dest={0,x,y,z,p,yw,r,lens}
   dest.q=quaternion(dest)
   S.recover.mix=smooth(u)
   x,y,z,p,yw,r,lens=interpolate(S.recover,dest,S.recover.mix)
  end
 end
 local noJump={0,x,y,z,p,yw,r,lens,mode=mode,ending=mode=="hold" or time+math.min(.019,dt)+.045>=(mode=="draw" and (recon and 1.35 or 1.90) or mode=="reload" and current().reload or current().inspect)}
 noJump.q=quaternion(noJump) S.lastPose=noJump
 x=x-1.30*k+math.sin(a*2)*walk*.25
 y=y+(math.sin(t*1.74)*.051+walk*.50*math.sin(a))*(1-aim)+.11*k*math.sin(S.shot*144)
 z=z+(math.sin(2.61*t)*.079+walk*.35*math.cos(2*a))*(1-aim)+.29*k
 p=p+1.01*walk*math.sin(a)
 yw=yw+.32*walk*math.sin(a)
 r=r-2.2*k+.34*walk*math.cos(2*a)
 local rot
 x,y,z,rot=Rig.lens(x,y,z,p,yw,r,lens,aim)
 if not S.scaleS or math.abs(rot.s-S.scaleS)>.00003 or math.abs(rot.l-S.scaleL)>.00003 or math.abs(rot.h-S.scaleH)>.00003 then
  local sc=v(rot.s,rot.l,rot.h)
  S.body:SetRelativeScale3D(sc)
  S.clip:SetRelativeScale3D(sc)
  S.scaleS=rot.s S.scaleL=rot.l S.scaleH=rot.h
 end
 local mx,my,mz=offset(x,y,z,rot,dx,dy,dz)
 rot.body=v(x,y,z) rot.clip=v(mx,my,mz)
 local raw=not S.layer or not S.skin or not S.skin.drawn
 if raw or age<.155 then S.body:K2_SetRelativeLocationAndRotation(rot.body,rot.rot,false,scratch(),true) end
 if not S.layer then S.clip:K2_SetRelativeLocationAndRotation(rot.clip,rot.rot,false,scratch(),true) end
 if ok(S.left) and ok(S.right) and ok(S.armL) and ok(S.armR) then
  grip(time,mode,x,y,z,rot,dx,dy,dz)
 end
 if S.layer then
  local epoch=Life.epoch
  local done,reason=pcall(Layer.frame,rot)
  if epoch~=Life.epoch or S.refresh then return end
  if not done then
   guard(Native.shutdown,false) Layer.clear()
   S.body:K2_SetRelativeLocationAndRotation(rot.body,rot.rot,false,scratch(),true)
   S.clip:K2_SetRelativeLocationAndRotation(rot.clip,rot.rot,false,scratch(),true)
   warnOnce("lens pose fallback "..tostring(reason))
  end
 end
 S.anim=mode

 if age<.155 or S.lit then
  S.lit=age<.155
  local seed=S.shot*128
  local fX,fY,fZ=offset(x,y,z,rot,0,301,68)
  -- Particle children stay on the hidden mount. Align the origin to the
  -- projected muzzle only after copying the rigid pose for this frame.
  local beam=S.layer and rot.lensRatio or 1
  if math.abs(beam-1)>.0001 then
   S.body:K2_SetRelativeLocation(v(x,y+fY*(beam-1),z+fZ*(beam-1)),false,scratch(),true)
   fY,fZ=fY*beam,fZ*beam
  end
  for j,m in ipairs(S.bits or {}) do
   if ok(m) then
    local life=j==9 and .077 or j==1 and .051 or j==2 and .043 or j<6 and .062 or .112+.026*math.sin(seed+j)
    local f=sat(age/life)
    local lit=f<1 and (not recon or j==1 or j==9 or j==10 or j==4) and (j~=9 or (S.traceLength or 0)>fX+4)
    if lit~=(S.visibleBits[j] or false) then
     m:SetVisibility(lit,false) S.visibleBits[j]=lit
    end
    if lit then
     local shrink=1-f
     if j==9 then
      local stop=math.min(12000,S.traceLength)
      local len=math.min(stop-fX,math.min(1700,36+1540*f))
      local st=math.min(stop-fX-len,math.max(0,(f-.2)*950))
      local t0,t1=st/(stop-fX),(st+len)/(stop-fX)
      local qx,qy,qz=fX+st,fY*(1-t0),fZ*(1-t0)
      local ex,ey,ez=fX+st+len,fY*(1-t1),fZ*(1-t1)
      local a,b,c=ex-qx,ey-qy,ez-qz
      local length=math.sqrt(a*a+b*b+c*c)
      local w=(recon and .0027 or .0042)*shrink
      m:SetRelativeScale3D(v(length*.01,w,w))
      place(m,(qx+ex)*.5,(qy+ey)*.5,(qz+ez)*.5,math.deg(math.atan(c,math.sqrt(a*a+b*b))),math.deg(math.atan(b,a)),0)
     elseif j==2 then
      m:SetRelativeScale3D(v(1.54*shrink,.041*shrink*beam,.048*shrink*beam))
      place(m,6,309,68,1,0,0)
     else
      local a=seed+j*2.4
      local hot=j==1
      local radius=hot and 0 or j<=5 and 10+18*f or 10+82*f
      local depth=hot and 21 or j<=5 and 18 or 12+f*(68+30*math.sin(a))
      local width=(hot and .22 or j<=5 and .067 or .017)*shrink*(recon and .34 or 1)*(1-.48*aim)
      local len=(hot and .71 or j<=5 and .53 or .19)*shrink*(recon and .56 or 1)
      m:SetRelativeScale3D(v(len,width*beam,width*beam))
      place(m,beam*radius*math.cos(a),301+depth,68+beam*radius*math.sin(a)-f*f*9,
       math.deg(math.atan(radius*math.sin(a),depth)),90-math.deg(math.atan(radius*math.cos(a),depth)),0)
     end
    end
   end
  end
  if ok(S.light) then
   S.light:K2_SetRelativeLocation(v(fX,fY,fZ),false,scratch(),true)
   S.light:SetIntensity((recon and 62 or 455)*(1-.7*aim)*math.max(0,1-age/.075)^2)
  end
 end
end

local keys={}
local function down(n)
 if not keys[n] then keys[n]={KeyName=FName(n)} end
 return S.pc:IsInputKeyDown(keys[n]) or S.pc:WasInputKeyJustPressed(keys[n])
end
local function edge(n)
 local k=down(n)
 local yes=k and not S[n]
 if yes and S[n.."time"] and S.clock-S[n.."time"]<.16 then yes=false end
 if yes then S[n.."time"]=S.clock end
 S[n]=k
 return yes
end
local function latchKeys()
 S[panelKey]=down(panelKey) S[inspectKey]=down(inspectKey) S[key]=down(key)
 S.LeftMouseButton=down("LeftMouseButton")
end
local function typing(refresh)
 if Gate.busy() then return true end
 -- Never retain a widget pointer across GC or possession. Cache only the
 -- answer for idle frames. Real input always gets a fresh focus check.
 local now=os.clock()
 if not refresh and S.chatTime and now-S.chatTime<.04 then return S.chat end
 S.chatTime=now S.chat=false
 if GameInput.blocked(S.level,S.controller) then
  normalInput() S.pendingB=nil S.typing=true S.chat=true return true
 end
 return false
end
-- Third-person presentation only. One context per peer, no controller or
-- inventory changes. A world change discards old wrappers without touching them.
local Remote={}
do
 local scale=.138
 local function reveal(c,shown)
  if shown==c.shown then return end
  for _,o in ipairs(c.parts or {}) do
   if live(o) then o:SetActorHiddenInGame(not shown) end
  end
  c.shown=shown
 end
 function Remote.clear(c,destroy)
  if not c then return end
  local same=c.level and ok(S.world) and c.level==S.world:GetAddress()
  if destroy or not same then
   if same then
    for j=#(c.parts or {}),1,-1 do pcall(retire,c.parts[j]) end
   end
   c.parts=nil c.body=nil c.clip=nil c.bits=nil c.shown=nil c.level=nil
   c.hand=nil c.socket=nil c.search=nil c.pawnId=nil c.retry=nil
  elseif c.parts then
   reveal(c,false)
  end
  c.hand=nil c.socket=nil c.search=nil
  c.pitch=nil c.yaw=nil c.poseAt=nil c.lit=nil c.lastShot=nil
 end
 local function build(c,pos,gun)
  c.gun=gun or 1
  local weapon=weapons[c.gun]
  c.parts={} c.level=S.world:GetAddress() c.shown=false
  local cls=StaticFindObject("/Script/Engine.StaticMeshActor")
  local function part(shape,attach)
   assert(ok(shape),"missing rifle mesh")
   local o=S.world:SpawnActor(cls,pos,{})
   assert(live(o),"peer mesh unavailable")
   c.parts[#c.parts+1]=o
   o:SetActorHiddenInGame(true)
   o:SetActorEnableCollision(false)
   -- Engine.StaticMeshActor defaults to local-only even on the listen host.
   if o.bReplicates then o:SetReplicates(false) end
   local m=o.StaticMeshComponent
   assert(ok(m),"peer component unavailable")
   m:SetMobility(2) m:SetCastShadow(false)
   m:SetStaticMesh(shape)
   if attach then
    assert(o:K2_AttachToComponent(c.body,FName("None"),0,0,0,false)~=false,"peer attachment")
   end
   return m
  end
  local metal=asset("Brushed_Metal_Bump_Mat")
  assert(ok(metal),"missing peer material")
  local src=LoadAsset("/Game/DirtyLobby/Materials/MI_Glow_Green.MI_Glow_Green")
  local lib=StaticFindObject("/Script/Engine.Default__KismetMaterialLibrary")
  local function tint(color,power)
   if not ok(src) or not ok(lib) then return metal end
   local m=lib:CreateDynamicMaterialInstance(S.world,src,FName("None"),0)
   if not ok(m) then return metal end
   m:SetScalarParameterValue(FName("EmissiveValue"),power)
   m:SetVectorParameterValue(FName("EmissiveColor"),color)
   m:SetVectorParameterValue(FName("ColorOnly"),color)
   return m
  end
  local crystal=tint(col(.96,.069,.414),1.4)
  c.body=part(asset(weapon.body),false)
  c.body:SetRelativeScale3D(v(scale,scale,scale))
  if c.gun==1 then c.body:SetMaterial(1,metal) c.body:SetMaterial(2,crystal) else c.body:SetCollisionEnabled(0) end
  c.clip=part(asset(weapon.clip),true)
  c.clip:SetRelativeScale3D(v(1,1,1))
  if c.gun==2 then
   local mat=asset("Custom_Rifle_Mat")
   if ok(mat) then c.body:SetMaterial(0,mat) c.clip:SetMaterial(0,mat) end
  end
  if c.gun==1 then c.clip:SetMaterial(0,metal) c.clip:SetMaterial(1,crystal) else c.clip:SetCollisionEnabled(0) end
  c.bits={}
  local bulb=LoadAsset("/Engine/BasicShapes/Sphere.Sphere")
  if not ok(bulb) then bulb=LoadAsset("/Engine/BasicShapes/Cube.Cube") end
  if ok(bulb) then
   local core=tint(c.gun==1 and col(1,.65,.87) or col(1,.65,.34),9)
   local sparks=tint(c.gun==1 and col(1,.075,.46) or col(1,.11,.01),5)
   for i=1,4 do
    local m=part(bulb,true)
    m:SetMaterial(0,i==1 and core or sparks)
    m:SetVisibility(false,false)
    c.bits[i]=m
   end
  end
 end
 local function flash(c,age,seed)
  local on=age>=0 and age<.10
  if not on and c.lit==false then return end
  for j,m in ipairs(c.bits) do
   if ok(m) then
    local f=age/(j==1 and .065 or .10)
    if f>=0 and f<1 then
     local a=seed*37+j*2.0944
     local radius=j==1 and 0 or 8+41*f
     local depth=j==1 and 31 or 19+56*f
     local side,up=radius*math.cos(a),radius*math.sin(a)
     local width=(1-f)*(j==1 and .31 or .062)
     m:SetRelativeScale3D(v((1-f)*(j==1 and .88 or .46),width,width))
     place(m,side,300+depth,68+up,math.deg(math.atan(up,depth)),90-math.deg(math.atan(side,depth)),0)
     m:SetVisibility(true,false)
    else m:SetVisibility(false,false) end
   end
  end
  c.lit=on
 end
 local function findHand(c,pawn)
  local mesh=pawn.Mesh
  if not ok(mesh) then mesh=pawn:GetComponentByClass(StaticFindObject("/Script/Engine.SkeletalMeshComponent")) end
  if not ok(mesh) then return end
  for _,name in ipairs({"RightHandMiddle1","middle_01_r","index_01_r","hand_r","RightHand","mixamorig:RightHand","Bip01-R-Hand","Bip01 R Hand"}) do
   local key=FName(name)
   if mesh:DoesSocketExist(key) then
    c.hand=mesh c.socket=key c.palm=name=="RightHandMiddle1"
    c.wrist=not c.palm and name~="middle_01_r" and name~="index_01_r"
    return
   end
  end
 end
 local function handLocation(c)
  local loc=c.hand:GetSocketLocation(c.socket)
  return v(loc.X,loc.Y,loc.Z)
 end
 local function gripPoint(c,pawn,pos,cy,sy,t)
  if not ok(c.hand) and (not c.search or t>=c.search) then
   c.search=t+2
   pcall(findHand,c,pawn)
  end
  if ok(c.hand) then
   local success,h=pcall(handLocation,c)
   if success then
    local d=(h.X-pos.X)^2+(h.Y-pos.Y)^2+(h.Z-pos.Z)^2
    if d>25 and d<140^2 and (h.X~=0 or h.Y~=0 or h.Z~=0) then
     if c.palm then return h.X+1.3*cy-1.6*sy,h.Y+1.3*sy+1.6*cy,h.Z+.4 end
     local gap=c.wrist and 4.5 or 0
     return h.X+gap*cy,h.Y+gap*sy,h.Z-1
    end
   else c.hand=nil end
  end
  local height=pawn.bIsCrouched and 13 or 21
  return pos.X+21*cy-16*sy,pos.Y+21*sy+16*cy,pos.Z+height
 end
 local function aimPitch(pawn) return pawn:GetBaseAimRotation().Pitch end
 local function update(c,pawn,state,dt,t)
  if not state or not state.active or not ok(pawn) or not ok(S.world) or pawn:IsActorBeingDestroyed() then
   Remote.clear(c,false) return false
  end
  local id=pawn:GetAddress()
  local level=S.world:GetAddress()
  if id==S.id or not inWorld(pawn) or pawn.bHidden then
   Remote.clear(c,false) return false
  end
  if c.level and (c.pawnTag~=Life.tag(pawn) or c.level~=level or c.gun~=(state.gun or 1) or c.pawnId~=id or not live(c.parts[1]) or not live(c.parts[2]) or not ok(c.body) or not ok(c.clip)) then Remote.clear(c,true) end
  if c.retry and t<c.retry then return false end
  if c.poseAt and t<c.poseAt and c.lastShot==state.shot then return c.shown end
  local p=pawn:K2_GetActorLocation()
  local pos=v(p.X,p.Y,p.Z)
  if not (math.abs(pos.X)<2e7 and math.abs(pos.Y)<2e7 and math.abs(pos.Z)<2e7) then
   Remote.clear(c,false) return false
  end
  if not c.parts then
   c.pawnId=id c.pawnTag=Life.tag(pawn)
   build(c,pos,state.gun)
  end
  local yaw=pawn:K2_GetActorRotation().Yaw
  local pitch=state.pitch
  if type(pitch)~="number" and not c.noAim then
   local good,angle=pcall(aimPitch,pawn)
   if good then pitch=angle else c.noAim=true end
  end
  if type(pitch)~="number" then pitch=(tonumber(pawn.RemoteViewPitch) or 0)*360/256 end
  pitch=math.max(-76,math.min(76,(pitch+180)%360-180))
  local elapsed=c.lastPose and t-c.lastPose or dt or .02
  local alpha=1-math.exp(-math.max(0,elapsed)*28)
  c.pitch=c.pitch and c.pitch+(pitch-c.pitch)*alpha or pitch
  c.yaw=c.yaw and c.yaw+((yaw-c.yaw+180)%360-180)*alpha or yaw
  c.lastPose=t c.poseAt=t+1/60 c.lastShot=state.shot
  local age=state.shot and t-state.shot or 999
  local kick=age>=0 and math.max(0,1-age/.145)^2 or 0
  local u=state.reload and math.min(1,math.max(0,(t-state.reload)/weapons[c.gun].reload)) or 0
  local lift=math.max(0,math.sin(math.pi*u))^.75
  local drop=math.sin(math.pi*math.min(1,math.max(0,(u-.15)/.58)))^2
  local i=state.inspect and math.min(1,math.max(0,(t-state.inspect)/weapons[c.gun].inspect)) or 0
  local q=math.sin(math.pi*i)^2
  local y=math.rad(c.yaw)
  local x,y0,z=gripPoint(c,pawn,pos,math.cos(y),math.sin(y),t)
  -- Source weapon points along local +Y. Rotate about the actual pistol
  -- grip (0,-164,-9), so recoil and inspection don't pull it off the hand.
  local rot={Yaw=c.yaw-90-13*lift-35*q,Pitch=18*lift+35*q*math.sin(i*7),Roll=-(c.pitch+4*kick+11*lift+8*q)}
  local a,b,r=math.rad(rot.Yaw),math.rad(rot.Pitch),math.rad(rot.Roll)
  local ca,sa,cb,sb,cr,sr=math.cos(a),math.sin(a),math.cos(b),math.sin(b),math.cos(r),math.sin(r)
  local forward=164*scale-1.85*kick
  local up=9*scale
  local dx=sb*(forward*sr-up*cr)
  local dy=forward*cr+up*sr
  local dz=cb*(-forward*sr+up*cr)
  c.parts[1]:K2_SetActorLocationAndRotation(v(x+ca*dx-sa*dy,y0+sa*dx+ca*dy,z+dz),rot,false,scratch(),true)
  if c.drop~=drop or not c.shown then
   place(c.clip,-25*drop,-12*drop,-190*drop,0,0,-8*drop)
   c.drop=drop
  end
  flash(c,age,state.shot or 0)
  reveal(c,true)
  return true
 end
 function Remote.tick(c,pawn,state,dt,t)
  local good,shown=pcall(update,c,pawn,state,dt,t)
  if good then return shown end
  Remote.clear(c,true)
  c.retry=t+2
  if c.error~=tostring(shown) then c.error=tostring(shown) log("peer rig "..c.error) end
  return false
 end
end

-- Steam presentation. With explicit opt-in on both sides the room host
-- independently tests new shot edges. No peer commands or damage RPCs.
local Peer={}
do
 local api,write={},{}
 local function loadPeer()
  local function fn(n) return assert(package.loadlib(dir.."GaiaPeer.dll","gp"..n)) end
  for _,n in ipairs({"Discover","Begin","End","Roster","Send","Recv","Read","Paired"}) do api[n]=fn(n) end
  api.Marked=package.loadlib(dir.."GaiaPeer.dll","gpMarked")
  for n=0,15 do write[n]=fn(("%X"):format(n)) end
 end
 local enabled=pcall(loadPeer)
 local members,paired,known={},false,false
 local rosterDue,pollDue,nextSend,retry,tag=0,0,0,0,nil
 local lastMode,lastShot,lastStart,lastT,repeatAt
 local function u32(n)
  for i=28,0,-4 do write[(n>>i)&15]() end
 end
 local function read32()
  local n=0
  for i=1,8 do n=n*16+api.Read(15,14,13,12,11,10,9,8,7,6,5,4,3,2,1,0) end
  return n
 end
 local function component(s)
  return type(s)=="string" and s or s:ToString()
 end
 local function roomTag()
  local level=S.pawn:GetFullName():match("/Game/[^%.]+%.([^:]+):")
  if not level then
   local a,b=pcall(function() return component(H.GetGameplayStatics():GetCurrentLevelName(S.world,true)) end)
   level=a and b or S.world:GetFullName():match("%.([^%s:]+)$")
  end
  if not level or level=="" then return end
  local session=""
  local lib=StaticFindObject("/Script/AdvancedSessions.Default__AdvancedSessionsLibrary")
  if ok(lib) then
   local sid={}
   lib:GetCurrentSessionID_AsString(S.pc,sid)
   if sid.SessionId or sid.SessionID or sid[1] then session=component(sid.SessionId or sid.SessionID or sid[1]) end
   if session=="" then return end
  end
  -- The full session identifier isn't written to disk or published.
  local k=(level.."|"..session):lower()
  local stamp=5381
  for j=1,#k do stamp=((stamp*33)~k:byte(j))&0xffffffff end
  return stamp|1
 end
 local function drop(p,destroy)
  Friend.clear(p)
  if p.rig.parts or destroy then Remote.clear(p.rig,destroy) end
  p.state=nil p.expires=nil p.lastCounter=nil p.soundAt=nil p.pending=nil
 end
 function Peer.reset(travel)
  S.gunPaired=nil
  if not enabled then return end
  if not travel then for _,p in pairs(members) do pcall(drop,p,true) end end
  members={} paired=false known=false tag=nil
  lastT=nil lastMode=nil lastShot=nil lastStart=nil repeatAt=nil
  rosterDue=0 pollDue=0 nextSend=0 retry=0
  api.End()
 end
 local function soloStory()
  local sys=H.GetKismetSystemLibrary()
  local gi=S.world.OwningGameInstance
  return ok(sys) and ok(gi) and gi.CurrentMode==0 and sys:IsStandalone(S.world)==true
 end
 local function refresh(t)
  rosterDue=t+.65
  local gs,me=S.world.GameState,S.pc.PlayerState
  local roster=ok(gs) and gs.PlayerArray
  if not roster or not ok(me) or #roster<1 or #roster>32 then
   if known or paired then Peer.reset(false) rosterDue=t+.65 end
   return
  end
  -- Do not query the session ID or send a roster to the transport in
  -- verified offline story mode. Recheck membership at the normal rate.
  -- A lone network host, an existing pair and unknown modes stay intact.
  if #roster==1 and not known and not paired and not tag and next(members)==nil and
     ok(roster[1]) and roster[1]:GetAddress()==me:GetAddress() then
   local tested,solo=pcall(soloStory)
   if tested and solo then return end
  end
  if #roster>1 and not known then pcall(Peer.discover) end
  local my=math.tointeger(me.PlayerId)
  if not my or my<0 then
   if known or paired then Peer.reset(false) rosterDue=t+.65 end
   return
  end
  local list,byId,dup={},{},{}
  local self=false
  for j=1,#roster do
   local ps=roster[j]
    if inWorld(ps) and ps.bIsInactive~=true then
    local id=math.tointeger(ps.PlayerId)
    if id and id>=0 then
     if id==my then self=ps:GetAddress()==me:GetAddress()
     elseif byId[id] then dup[id]=true
     else byId[id]=ps end
    end
   end
  end
  if not self then
   if known or paired then Peer.reset(false) rosterDue=t+.65 end
   return
  end
  if not tag then tag=roomTag() end
  if not tag then return end
  for id,ps in pairs(byId) do
   if not dup[id] then
    local p=members[id]
    local name=Life.tag(ps)
    if p and (p.ptr~=ps:GetAddress() or p.name~=name) then drop(p,true) p=nil end
    if not p then p={ptr=ps:GetAddress(),name=name,rig={}} end
    p.id=id
    list[id]=p
   end
  end
  for id,p in pairs(members) do if not list[id] then drop(p,true) end end
  members=list
  api.Begin() u32(my) u32(tag)
  for id in pairs(members) do u32(id) end
  local ready=api.Roster(true) or false
  local connected=ready and next(members)~=nil and api.Paired(true) or false
  if ready~=known then
   known=ready
   log(ready and ("peer room verified marker="..tostring(not api.Marked or api.Marked(true) or false)) or "peer room unavailable")
  end
  if paired~=connected then
   paired=connected S.gunPaired=connected nextSend=0 lastMode=nil
   log(paired and "peer paired" or "peer waiting")
   if not paired then for _,p in pairs(members) do drop(p,true) end end
  end
 end
 function Friend.permit(id,ptr)
  local p=known and paired and members[id]
  local f=p and p.id==id and p.ptr==ptr and p.fire
  if f and f.phase==Friend.marker and p.expires and S.clock<=p.expires then return f.permit end
 end
 local function alive(p)
  -- A peer can leave between two transport polls. Resolve the address
  -- against the current roster before touching any player object.
  local gs=S.world.GameState
  local roster=ok(gs) and gs.PlayerArray
  if not roster or #roster<2 or #roster>32 then return end
  local ps
  for i=1,#roster do
   local row=roster[i]
   if ok(row) and row:GetAddress()==p.ptr and row.PlayerId==p.id then
    if ps then return end
    ps=row
   end
  end
   if not inWorld(ps) or ps.bIsInactive==true or Life.tag(ps)~=p.name then return end
  local pawn=ps.PawnPrivate
  if not inWorld(pawn) or pawn:GetAddress()==S.id or Friend.dead(pawn) then return end
  if not pawn:IsA(StaticFindObject("/Script/Engine.Character")) then return end
  return pawn,ps
 end
 local function take(id,data,t)
  local p=members[id]
  if not p then return end
  local mode,pitch,counter,age,phase=data>>28,((data>>20)&255)-90,(data>>12)&255,(data>>8)&15,data&255
  if mode==0 then
   Friend.clear(p)
   if p.state then drop(p,false) p.retire=t+6 end
   p.lastCounter=counter return
  end
  local gun=mode>=5 and 2 or 1
  if gun==2 then mode=mode-4 end
  if mode<1 or mode>3 or pitch < -90 or pitch>90 or phase>230 then return end
  local st=p.state or {}
  if st.gun~=gun then st={} end
  st.active=true st.pitch=pitch st.gun=gun
  local reload,inspect=mode==2,mode==3
  local at=t-phase*.01*(inspect and weapons[gun].inspect/2.3 or reload and weapons[gun].reload/1.65 or 1)
  if reload then
   if not st.reload or math.abs(st.reload-at)>.20 then st.reload=at end
  else st.reload=nil end
  if inspect then
   if not st.inspect or math.abs(st.inspect-at)>.20 then st.inspect=at end
  else st.inspect=nil end
  if age<12 and p.lastCounter~=counter and (not st.shot or t-st.shot>.055) then
   st.shot=t
   p.pending=true
  end
  if paired and known and (mode~=1 or phase==Friend.normal or phase==Friend.marker) then
   if not guard(function()
    local pawn,ps=alive(p)
    Friend.peer(p,pawn,mode,gun,counter,age,phase,t,ps)
   end) then Friend.clear(p) end
  else Friend.clear(p) end
  p.lastCounter=counter p.state=st p.expires=t+2.4 p.retire=nil
 end
 local function announce(t)
  local on=S.on and not S.parked and not S.away and ok(S.pawn) and not Friend.dead(S.pawn)
  local mode=on and (S.reload and 2 or S.inspect and 3 or 1) or 0
  if on and S.gun==2 then mode=mode+4 end
  local start=S.reload or S.inspect
  local shot=on and S.shot or -10
  local changed=Friend.sync or lastMode~=mode or lastShot~=shot or lastStart~=start
  if not changed and t<nextSend and (not repeatAt or t<repeatAt) then return end
  local pitch=90
  if on then
   local r=S.pc.PlayerCameraManager
   if ok(r) then pitch=math.floor(math.max(-90,math.min(90,(r:GetCameraRotation().Pitch+180)%360-180))+90.5) end
  end
  local age=math.min(15,math.max(0,math.floor((t-shot)*50)))
  local phase=start and math.min(230,math.max(0,math.floor((t-start)*100*(S.inspect and 2.30/current().inspect or 1.65/current().reload)))) or 0
  if mode==1 or mode==5 then phase=S.friendly and Friend.marker or Friend.normal end
  local bits=(mode<<28)|(pitch<<20)|(((S.shots or 0)&255)<<12)|(age<<8)|phase
  api.Begin() u32(bits) api.Send(true) Friend.sync=nil
  repeatAt=changed and t+.081 or nil
  nextSend=t+(on and .38 or .85)
  lastMode=mode lastShot=shot lastStart=start
 end
 local function step()
  if not S.play or not S.id or not ok(S.world) or not ok(S.pc) then return end
  local t=S.clock
  if lastT and lastT==t then return end
  if lastT and lastT>t then Peer.reset(false) end
  local dt=lastT and t-lastT or .02
  lastT=t
  if t>=rosterDue then refresh(t) end
  if not paired then return end
  announce(t)
  if t>=pollDue then
   pollDue=t+.014
   for i=1,16 do
    if not api.Recv(true) then break end
    local id=read32()
     local epoch=Life.epoch
     take(id,read32(),t)
     if epoch~=Life.epoch or S.refresh then return end
   end
  end
  for _,p in pairs(members) do
   if p.expires and t>p.expires then drop(p,true) end
   if p.retire and t>p.retire then drop(p,true) p.retire=nil end
   if p.state then
    local pawn=alive(p)
    if not pawn or S.parked then
     if not pawn then
      Friend.clear(p)
      if p.rig.parts and not p.rig.lost then
       Remote.clear(p.rig,false)
       p.rig.hand=nil p.rig.socket=nil p.rig.search=nil p.rig.lost=true
      end
     elseif p.rig.shown then Remote.clear(p.rig,false) end
     p.pending=nil
    else
     local epoch=Life.epoch
     p.rig.lost=nil
     local shown=Remote.tick(p.rig,pawn,p.state,dt,t)
     if epoch~=Life.epoch or S.refresh then return end
     if shown and p.pending and inWorld(pawn) and (not p.soundAt or t>p.soundAt+.08) and ok(S.pawn) then
      local a=pawn:K2_GetActorLocation()
      local b=S.pawn:K2_GetActorLocation()
      local d=(a.X-b.X)^2+(a.Y-b.Y)^2+(a.Z-b.Z)^2
      if d<2200*2200 and p.state.shot and t-p.state.shot<.1 then
       p.soundAt=t
       Audio.play(d<550*550 and "Near" or d<1200*1200 and "Mid" or "Far",p.state.gun)
      end
     end
     p.pending=nil
    end
   end
  end
 end
 function Peer.frame()
  if not enabled or os.clock()<retry then return end
  local yes,e=pcall(step)
  if not yes then
   pcall(Peer.reset,false)
   retry=os.clock()+1.5
   if Peer.error~=tostring(e) then Peer.error=tostring(e) log("peer retry "..Peer.error) end
  end
 end
 function Peer.discover()
  if enabled and onGameThread(true) then
   if api.Discover(true) and not Peer.seen then Peer.seen=true log("peer Steam lobby found") end
  end
 end
 if enabled then
  -- Remote shots use a separate sound bus.
  -- A lobby may have no character tick. Discover after the load completes.
  local function onMap() pcall(Peer.discover) end
  if RegisterLoadMapPostHook then pcall(RegisterLoadMapPostHook,onMap) end
 else log("peer transport unavailable, local mode") end
end


local function stop(abandon)
 Life.bump()
 S.pawnTag=nil S.panelTag=nil
 Shop.clear() Friend.set(false) Life.menuReset()
 S.dead=nil S.aiDue=nil S.aiLevel=nil S.aiList=nil S.aiMembers=nil S.aiEpoch=nil S.shotMsg=nil S.shotMsgAt=nil
 guard(normalInput)
 guard(Peer.reset,abandon)
 if not abandon then guard(close) end
 guard(off,abandon)
 controls.shared("ETBGaiaPanelOpen",false)
 controls.shared("ETBGaiaPanelRequested",false)
 S.inGuide=nil S.guideDue=nil S.waitGuide=nil
 S.view=nil S.card=nil S.slot=nil S.mark=nil S.settings=nil S.keycap=nil S.parked=nil S.concealed=false
 S.bufferShot=nil S.chatTime=nil S.poseAt=nil S.nextPose=nil
 S.panelId=nil S.away=nil S.viewDue=nil S.stable=nil S.pendingB=nil
 S.pc=nil S.pawn=nil S.world=nil S.id=nil S.lastFrame=nil S.chat=nil
 S.controller=nil S.level=nil S.persistent=nil S.ready=false S.handledB=nil S.failures=0 S.typing=nil
 S.removal=nil S.hudAt=nil S.play=false S.on=false S.panel=false S.block=true S.retry=nil
 S.reload=nil S.inspect=nil S.phase=-1
 for _,n in ipairs({panelKey,key,inspectKey}) do S[n]=nil S[n.."time"]=nil end
 S.LeftMouseButton=nil S.LeftMouseButtontime=nil
end
-- Main menus have no character tick. Check the new local viewport once,
-- on the game thread, without dereferencing objects from the old world.
function Friend.frontend(name)
 return name=="MainMenuMap" or name=="SplashScreenMap" or name=="Lobby"
end
function Friend.endSession()
 stop(true)
 S.wanted=nil S.gun=1 S.reserve={weapons[1].rounds,weapons[2].rounds}
 S.ammo=S.reserve[1] S.shot=-10 S.shots=0 S.draw=-10
 S.chain=0 S.lastKill=nil S.finisherAt=nil S.refresh=false
 log("session cleared")
end
Gate.onSwitch=function()
 if Friend.frontend(Gate.map) then Friend.endSession()
 else Life.bump() Life.map=true S.refresh=true end
end
do
 local function loaded()
  if Gate.waiting or not S.level or not onGameThread(true) then return end
  local vp=H.GetGameViewportClient()
  if not ok(vp) then return end
  local w=vp:GetWorld()
  if ok(w) and ok(w.PersistentLevel) and Friend.frontend(w:GetFullName():match("%.([^%.]+)$")) then
   Friend.endSession()
  end
 end
 if RegisterLoadMapPostHook then
  local installed=pcall(RegisterLoadMapPostHook,function()
   Life.bump()
   Life.loading=nil Life.map=true S.refresh=true
   local epoch=Life.epoch
   if S.level then
    pcall(ExecuteInGameThread,function() if epoch==Life.epoch then guard(loaded) end end)
   end
  end)
  if installed and RegisterLoadMapPreHook then
   pcall(RegisterLoadMapPreHook,function()
    Life.bump() Life.loading=true S.refresh=true
   end)
  end
 end
end
-- Keep a single set of meshes and a single rooted HUD while possession is
-- temporarily handed to a puzzle. Lua references alone do not pin a UWidget.
local function conceal()
 guard(Native.unmask) S.skinDue=nil
 for _,actor in ipairs(S.actors or {}) do
  if live(actor) then actor:SetActorHiddenInGame(true) end
 end
 if ok(S.ui) then S.ui:SetVisibility(1) end
 if ok(S.light) then S.light:SetIntensity(0) end
 for _,bit in ipairs(S.bits or {}) do if ok(bit) then bit:SetVisibility(false,false) end end
 endCrest()
 S.lit=false S.visibleBits={}
 S.concealed=true
end
local function pauseForPanel(pawn)
 Life.pick=nil
 Rig.aim(false,true)
 normalInput()
 S.pendingB=nil S.stable=nil S.block=true
 S.bufferShot=nil S.removal=nil S.trigger=nil
 if not S.parked then
  if S.panel then guard(close) end
  S.parked=true S.concealed=false
  if S.audio then Audio.call("cancel") end
  S.reload=nil S.inspect=nil S.removal=nil S.phase=-1 S.shot=-10
  S.LeftMouseButton=nil S.LeftMouseButtontime=nil
  S[panelKey]=nil S[key]=nil S[inspectKey]=nil
  if S.on then log("pause "..(ok(pawn) and pawn:GetFullName() or "no pawn").." ammo="..S.ammo) end
 end
 if S.on and not S.concealed then conceal() end
end
local function reuse(pawn)
 if not ok(S.cam) or not ok(S.body) or not ok(S.clip) then return false end
 if not (ok(S.left) and ok(S.right) and ok(S.armL) and ok(S.armR)) then return false end
 local cam=pawn:GetComponentByClass(StaticFindObject("/Script/Engine.CameraComponent"))
 if not ok(cam) or cam:GetAddress()~=S.cam:GetAddress() then return false end
 for _,actor in ipairs(S.actors) do if not inWorld(actor) then return false end end
 if S.ui and not ok(S.ui) then resetHUD(true) end
 S.draw=S.clock S.lastGrip=nil S.nextPose=nil S.shot=-10 S.phase=-1
 S.drawn=-1 S.hudAt=nil S.leftRest=nil S.rightRest=nil
 -- Position while hidden so that a previous reload/inspection cannot flash.
 pose()
 for _,actor in ipairs(S.actors) do actor:SetActorHiddenInGame(false) end
 if ok(S.ui) then S.ui:SetVisibility(3) end
 S.block=true
 log("resume reuse actors="..#S.actors.." sheets="..(S.sheets and #S.sheets or 0).." ammo="..S.ammo)
 return true
end
-- Runs in Gaia's existing character frame after possession and death checks.
-- A new viewport or pawn discards pending operations. Never use a cached pawn.
do
 local lastToken,seen,wait,last,expiry="",nil,nil,"",0
 local function share(k,v) return controls.shared(k,v) end
 function Life.menuReset()
  lastToken,seen,wait,last,expiry="",nil,nil,"",0
 end
 local function weapon(id)
  local v=weapons[id]
  return v.rounds..","..math.floor(10/v.interval+.5)/10 ..","..v.reload
 end
 local stats=weapon(1).."|"..weapon(2)
 local function send(token)
  local data=table.concat({token,tostring(S.on and S.gun or 0),S.friendly and "1" or "0",
      wait and tostring(wait) or "0",stats,S.gunPaired and "1" or "0"},"|")
  if data~=last then share("MMShop",data) last=data end
 end
 local function ack(text)
  if seen then share("MMShopAck",seen.."|"..(text or "")) end
 end
 local function process(token,pc,pawn)
  local command=share("MMShopCmd")
  if command and command~="" and command~=seen and command:match("^([^|]+)")==token then
   local op=command:match("^[^|]+|%d+|([a-z0-9]+)$")
   seen=command wait=nil
   if op=="friend1" or op=="friend0" then
    if op=="friend0" then Friend.set(false) ack("队友伤害已关闭")
    elseif Friend.host() and share("MMSHostNoTeamFire")~=true then
     Friend.set(true) ack("队友伤害已开启，换关后自动关闭")
    else ack("当前无法开启队友伤害") end
   elseif op=="gun1" or op=="gun2" then
    local id=tonumber(op:sub(-1))
    if S.on and S.gun==id then choose(id) ack("已收起武器")
    else wait=id expiry=os.clock()+10 end
   end
  end
  if wait then
   if os.clock()>expiry then
    wait=nil ack("武器准备超时，请重新选择")
   elseif Prep.advance(wait) then
    local id=wait wait=nil
    if not Life.current() or not ok(pc:GetViewTarget()) or pc:GetViewTarget():GetAddress()~=S.id then
     ack("请回到角色视角再装备")
    elseif not ok(pawn:GetComponentByClass(StaticFindObject("/Script/Engine.CameraComponent"))) then
     ack("当前角色无法装备")
    else
     choose(id)
     -- Keep a fresh mesh off camera until reuse() places the rig.
     S.concealed=false
     if S.on then pauseForPanel(pawn) end
     S.bufferShot=nil S.block=true
     if S.on and S.gun==id then
      ack((pc:HasAuthority() or S.gunPaired) and "已装备，返回游戏即可使用" or "已装备，等待房主同步枪械模组")
     else ack("未能装备，请核对武器资源") end
    end
   end
  elseif share("MMPage")==3 then
   local id=share("MMShopHover")
   if (id==1 or id==2) and (not S.on or S.gun~=id) then Prep.advance(id) end
  end
  send(token)
 end
 function Life.menuFrame(pc,pawn)
  local token=share("MMActive")
  if token and token~="" and token:match("^([^#]+)")==S.level.."/"..S.persistent.."/"..S.controller then
   if token~=lastToken then Life.menuReset() lastToken=token end
   S.inGuide=true S.pendingB=nil S.waitGuide=nil S.bufferShot=nil S.block=true
   if S.on and not S.concealed then pauseForPanel(pawn) end
   normalInput()
   if S.friendly and share("MMSHostNoTeamFire")==true then Friend.set(false) end
   if Life.current() then process(token,pc,pawn) end
   return true
  end
  if lastToken~="" then
   Life.menuReset()
   S.inGuide=nil S.pendingB=nil S.bufferShot=nil S.block=true
   controls.read() latchKeys() normalInput()
   return true
  end
  return false
 end
 log("Mimi native armory link ready")
end
local function tick()
 S.ready=false
 if Life.loading or Gate.busy() then return end
 if Life.map then
  if S.level then stop(true) end
  Life.map=nil
 end
 -- Resolve the local world from the viewport before touching a cached
 -- object. An old world can still pass IsValid during seamless travel.
 local pc,world=Gate.view(H,false,false)
 if not pc then normalInput() return end
 local statics=H.GetGameplayStatics()
 local persistent=world.PersistentLevel
 if not ok(persistent) then normalInput() return end
 local level,root,controller=world:GetAddress(),persistent:GetAddress(),pc:GetAddress()
 local clock=statics:GetTimeSeconds(world)
 if type(clock)~="number" or not (clock>=0 and clock<math.huge) then normalInput() return end
 local travel=S.level~=level or S.persistent~=root
 if not travel and S.controller==controller and S.lastFrame==clock and not S.refresh then return end
 if S.level and (travel or S.controller~=controller or (S.lastFrame and clock<S.lastFrame)) then
  if S.controller~=controller then S.pc=nil end
  stop(travel)
 end
 if travel then
  -- The same character may briefly inhabit the seamless-travel map.
  -- Loading a new rig and textures there would immediately discard them.
  local name=world:GetFullName()
  if Friend.frontend(name:match("%.([^%.]+)$")) then
   if S.wanted or S.shots and S.shots>0 or S.gun~=1 then Friend.endSession() end
   S.pendingB=nil S.refresh=false Life.front=os.clock()+.2
   return
  end
  controls.read()
  Friend.set(false) S.chain=0 S.lastKill=nil S.finisherAt=nil S.audioRetry=nil
  S.transition=name:match("%.TransitionLevel$")~=nil or name:find("/TransitionLevel.",1,true)~=nil
 end
 if S.refresh then S.viewDue=nil end
 S.refresh=false
 S.pc=pc S.world=world S.level=level S.persistent=root S.controller=controller
 S.clock=clock S.heartbeat=os.time()
 if S.transition then S.lastFrame=clock S.pendingB=nil normalInput() return end
 local pawn=pc.Pawn
 if not inWorld(pawn) then S.lastFrame=clock pauseForPanel(nil) return end
 local id=pawn:GetAddress()
 local pawnTag=Life.tag(pawn)
 if id==S.id and pawnTag==S.pawnTag and S.lastFrame==clock then return end
 S.lastFrame=clock
 if id~=S.id or pawnTag~=S.pawnTag then
  if S.panelId~=id or S.panelTag~=pawnTag then
   S.panelId=nil S.panelTag=nil
   if not pawn:IsA(StaticFindObject("/Script/Engine.Character")) then S.panelId=id S.panelTag=pawnTag end
  end
  if S.panelId==id then pauseForPanel(pawn) return end
  if S.id then
   stop(false)
   S.pc=pc S.world=world S.level=level S.persistent=root S.controller=controller
   S.clock=clock S.lastFrame=clock
  end
  S.pawn=pawn S.play=true S.id=id S.pawnTag=pawnTag S.viewDue=nil
  Prep.share(world)
  local tested,isServer=pcall(Friend.host)
  log("gun role "..(tested and (isServer and "host/solo" or "client") or "unavailable"))
  S.shot=-10 S.shots=0 S.draw=-10
  S.parked=S.wanted or nil S.stable=nil S.concealed=false
  log("pawn "..pawn:GetFullName().." keep="..tostring(S.wanted or false).." ammo="..S.ammo)
 end
 S.panelId=nil S.pawn=pawn S.ready=true
 -- A pawn can still be possessed during a death animation.
 if Friend.dead(pawn) then
  if not S.dead then
   S.dead=true S.aiList=nil S.aiMembers=nil S.aiEpoch=nil S.aiDue=nil Friend.pending={}
   S.reload=nil S.inspect=nil S.phase=-1 S.shot=-10
   if S.panel then guard(close) end
  end
  pauseForPanel(pawn)
  return
 end
 S.dead=nil
 if Life.menuFrame(pc,pawn) then return end
 if not controls.linked and (not S.guideDue or clock>=S.guideDue) then
  S.guideDue=clock+1
  if controls.shared("ETBGuideReady")==1 then controls.read() end
 end
 if controls.linked then
  if controls.shared("ETBGuideMenuOpen")==true then
   if S.panel then close(true) end
   Rig.aim(false,true)
   S.inGuide=true S.pendingB=nil S.waitGuide=nil normalInput()
   return
  elseif S.waitGuide then
   S.pendingB=nil normalInput()
   if clock>=S.waitGuide then S.waitGuide=nil latchKeys() end
   return
  elseif S.inGuide then
   if pc.bShowMouseCursor then return end
   S.inGuide=nil S.pendingB=nil S.handledB=nil
   controls.read() latchKeys() normalInput()
   return
  end
 end
 if S.panel and not (ok(S.view) and S.view:IsInViewport() and ok(S.card) and ok(S.mark) and ok(S.slot)
    and ok(S.board) and ok(S.cardSlot) and ok(S.switch) and ok(S.thumb) and ok(S.thumbSlot)
    and (not S.confirming or ok(S.confirm))) then
  close()
  return
 end
 if S.on or S.parked then
  if S.parked or not S.viewDue or clock>=S.viewDue then
   local target=pc:GetViewTarget()
   S.away=not ok(target) or target:GetAddress()~=id
   S.viewDue=clock+.08
  end
  if S.away or (pc.bShowMouseCursor and not S.panel) then pauseForPanel(pawn) return end
 end
 if S.parked then
  if not S.stable then S.stable=clock end
  -- Allow the viewport to settle before issuing any remount reads.
  -- Spread them across the existing wait; never prepare a puzzle pawn.
  if not S.on and S.wanted then
   if clock-S.stable<.10 or not Prep.advance(S.gun) then return end
  end
  if clock-S.stable<.35 then return end
  if S.on and not reuse(pawn) then
   log("retired invalid rig")
   off()
   S.retry=clock+.45
  end
  S.parked=nil S.stable=nil S.concealed=nil S.viewDue=nil S.pendingB=nil
  -- The native Controls screen can rebind Inventory without opening Mimi.
  -- Resolve the current reload key before latching held keys on resume.
  controls.read()
  latchKeys()
 end



 if not S.on and not S.wanted and not Life.pick and not S.typing then return end
 if typing(false) then Rig.aim(false,true) return end
 if S.typing then S.typing=nil S.pendingB=nil latchKeys() S.block=true return end
 if Life.pick then
  local id=Life.pick
  if pc.bShowMouseCursor or not Life.current() then Life.pick=nil return end
  if not Prep.advance(id) then return end
  Life.pick=nil
  choose(id)
  return
 end
 if not S.on and S.wanted and not pc.bShowMouseCursor and (not S.retry or clock>=S.retry) then
  tryEquip()
 end
 if not S.on then return end
 if not live(S.actors[1]) or not live(S.actors[2]) or not ok(S.body) or not ok(S.clip) or not ok(S.cam) then
  off() S.retry=clock+.65 return
 end
 if pc.bShowMouseCursor then S.bufferShot=nil normalInput() S.block=true return end
 if S.removal then
  local epoch=Life.epoch
  guard(checkRemoval)
  if epoch~=Life.epoch or S.refresh then return end
 end
 local secondary=down("RightMouseButton")
 Rig.aim(secondary and not S.block,false)
 local hold=down(fireKey) or (fireKey~="LeftMouseButton" and down("LeftMouseButton"))
 local pressed=hold and not S.trigger
 S.trigger=hold
 if S.block or (S.bufferShot and (clock<S.bufferShot-.18 or clock>S.bufferShot+.14)) then S.bufferShot=nil end
 if not hold then S.block=false end
 if not S.block then
  local request=not controls.noReload and edge(key)
  local inspect=edge(inspectKey)
  -- A chat widget can appear between periodic scans. Check fresh presses,
  -- never once per frame while either trigger is held.
  -- A short tap during the reverse inspection needs one return to the
  -- shoulder before a shot. Never let that tap survive a menu or a reload.
  if request or inspect then S.bufferShot=nil end
  if S.bufferShot and clock>=S.bufferShot then
   pressed=true hold=true S.bufferShot=nil
  end
  if (pressed or request or inspect) and typing(true) then S.bufferShot=nil return end
  if request then reload() end
  if inspect and not S.reload and not S.scope then S.inspect=S.clock Audio.play("Inspect") log("inspect") end
  if hold and not S.bufferShot and S.ammo>0 and not S.reload and
     S.lastPose and S.lastPose.mode=="inspect" and not S.lastPose.ending and
     (not S.inspect or S.clock-S.inspect>.17) then
   Audio.call("cancel")
   S.inspect=nil S.draw=-10 S.nextPose=nil S.bufferShot=clock+.146
  end
  if hold and not S.bufferShot and S.clock-S.draw>.27 and S.clock-S.shot>=current().interval and not S.reload and S.ammo>0 then
   if S.inspect then Audio.call("cancel") end
   local event=(S.gun==1 and (S.zoom or 0)>.68 and "ADS") or (S.gun==1 and not pressed and S.clock-S.shot<.2 and "Burst") or "Fire"
   S.inspect=nil S.ammo=S.ammo-1 S.tailShot=S.shot S.shot=S.clock S.draw=-10
   if not Audio.play(event) and S.audio then warnOnce("audio busy") end
   S.shots=S.shots+1
   if S.ammo==0 then log("empty shots="..S.shots) end
   local epoch=Life.epoch
   if not guard(trace) then S.removal=nil end
   if epoch~=Life.epoch or not Life.current() then
    S.removal=nil S.ready=false S.refresh=true normalInput() return
   end
   if not (ok(S.cam) and ok(S.body) and ok(S.clip)) then S.ready=false normalInput() return end
  end
 end
 if S.ammo==0 and S.clock-S.shot>.16 then reload() end
 if S.reload then
  S.phase=(S.clock-S.reload)/current().reload
  if S.phase>=1 then log("full") S.reload=nil S.ammo=current().rounds S.phase=-1 end
 end
 if S.inspect and S.clock-S.inspect>=current().inspect then S.inspect=nil log("inspect done") end
 -- Animation follows every distinct game frame. Rate-limit only widget work.
 pose()
 if S.refresh or Life.map or Life.loading then return end
 if not S.nextPose or clock>=S.nextPose or clock==S.shot or S.phase==-1 and S.hudAmmo~=S.ammo then
  S.nextPose=clock+1/60 S.hudAmmo=S.ammo
  refreshHUD()
 end
end
-- One tick per world timestamp. A non-local UE4SS error must never leave
-- a persistent 'busy' flag set, or B would be disabled for the rest of the session.
local characterTick="/Game/Game/BPCharacter_Demo.BPCharacter_Demo_C:ReceiveTick"
-- UE4SS keys Blueprint hooks by their full name chain. Travel can change
-- the UFunction address without removing the original registration.
local bound
local inside,backoff=false,0
-- UE reflection creates short-lived value wrappers. Spread reclamation
-- across the local view update, never force a full collection on travel.
local function recycle()
 if collectgarbage("count")>4096 then collectgarbage("step",64) end
end
local heapStep=type(collectgarbage)=="function" and recycle
local function runFrame()
 tick()
 if S.ready and not S.refresh then
  Peer.frame()
  if heapStep and not pcall(heapStep) then heapStep=nil end
 end
end
local function frame()
 if inside or Friend.busy or Gate.busy() then return end
 local now=os.clock()
 if now<backoff or not onGameThread(true) then return end
 if Life.front and now<Life.front and not S.refresh and not S.pendingB then return end
 -- ReceiveTick runs once per character. Coalesce duplicate probes only when
 -- stowed, unpaired and idle. Never throttle mounted poses or active menus.
 if S.play and not S.on and not S.panel and not S.wanted and not S.gunPaired
   and not S.parked and not Life.pick and not S.pendingB and not S.refresh then
  if Life.idle and now<Life.idle then return end
  Life.idle=now+.004
 else Life.idle=nil end
 inside=true Friend.inFrame=true
 local good,e=pcall(runFrame)
 inside=false Friend.inFrame=false
 if not good then
  backoff=os.clock()+.4
  S.block=true S.removal=nil S.refresh=true S.pendingB=nil S.lastGrip=nil
  guard(normalInput)
  warnOnce("frame retry "..tostring(e))
 end
end
local function bindFrame()
 -- TrapActor can be re-created for each level. Bind only the player class.
 -- If it has not loaded yet, ClientRestart or the B key will try again.
 if bound or not ok(StaticFindObject(characterTick)) then return end
 RegisterHook(characterTick,frame)
 bound=true
 log("frame "..characterTick)
end
if RegisterLoadMapPostHook then pcall(RegisterLoadMapPostHook,function() guard(bindFrame) end) end
RegisterHook("/Script/Engine.PlayerController:ClientRestart",function()
 if onGameThread(true) then
  Life.bump()
  S.refresh=true
  if Gate.waiting then return end
  if not Gate.busy() then pcall(Peer.discover) end
  guard(bindFrame)
 end
end)
-- B is normally consumed in the same character frame as all other inputs.
-- Never create UMG controls from queued input callbacks. A dormant world
-- only needs a hook refresh, not a nested UI or world update.
RegisterKeyBind(Key.B,function()
 if Gate.busy() or Life.loading or panelKey~="B" or S.inGuide or S.waitGuide or S.play then return end
 local now=os.time()
 if not Life.map then S.pendingB=now end
 if Life.ticket or now<(Life.wake or 0) or (not Life.map and S.heartbeat and now-S.heartbeat<2) then return end
 Life.wake=now+1
 local epoch=Life.epoch
 Life.ticket=epoch
 local sent=pcall(ExecuteInGameThread,function()
  if Life.ticket~=epoch or Life.epoch~=epoch then return end
  Life.ticket=nil
  if not onGameThread(true) then return end
  pcall(Peer.discover)
  S.refresh=true
  guard(bindFrame)
 end)
 if not sent and Life.ticket==epoch then Life.ticket=nil end
end)
log("ready crest 5.9 (armory)")

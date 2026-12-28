-- MMSJDY • Local room management for Escape the Backrooms
local H=require("UEHelpers")
local function log(x) print("[MMSHost] "..tostring(x).."\n") end
local function valid(x) return x and x:IsValid() end
local function same(a,b) return valid(a) and valid(b) and a:GetAddress()==b:GetAddress() end
local function read(x)
 if type(x)=="string" then return x end
 if not x then return "" end
 local ok,s=pcall(function()return x:ToString()end)
 return ok and type(s)=="string" and s or ""
end
local function cut(s,budget)
 local len,t=0,{}
 if not utf8.len(s) then return "未知玩家" end
 for _,n in utf8.codes(s) do
  if n>31 and n~=127 and not (n>=0x200b and n<=0x200f or n>=0x2028 and n<=0x202e or n>=0x2066 and n<=0x2069) then
   len=len+(n<128 and (n==87 or n==77) and 1 or n<128 and .66 or 1.05)
   if len>budget then return table.concat(t).."…" end
   t[#t+1]=utf8.char(n)
  end
 end
 return table.concat(t)
end
local function shared(k,v)
 if not ModRef then return end
 local good,result=pcall(function()
  if v==nil then return ModRef:GetSharedVariable(k) end
  ModRef:SetSharedVariable(k,v)
 end)
 if good then return result end
end
local S={opts={team=true,items=true,air=true,speed=true,level=true,lock=false,entity=true,warp=true,phase=true,jump=true},events={},pins={},activity={},blocked={},page=1,tab=1,next=0}
local function share(v) if S.flag~=v then shared("MMSHostNoTeamFire",v) S.flag=v end end
share(false)
local function context()
 local view=H.GetGameViewportClient()
 if not valid(view) then return end
 local pc=H.GetGameplayStatics():GetPlayerController(view,0)
 if not valid(pc) or not pc:IsLocalPlayerController() or not pc:HasAuthority() or pc:IsActorBeingDestroyed() then return end
 local w=pc:GetWorld()
 if not valid(w) or not same(w,view:GetWorld()) or not valid(w.PersistentLevel) then return end
 local gm,gs,me=w.AuthorityGameMode,w.GameState,pc.PlayerState
 if not valid(gm) or not valid(gs) or not valid(me) or not same(me:GetOwner(),pc)
  or not H.GetKismetSystemLibrary():IsServer(w) then return end
 local map=w:GetFName():ToString()
 if map:find("MainMenu") or map:find("Transition") or map:find("Splash") then return end
 local lobby=gs:GetClass():GetFName():ToString()=="Lobby_GS_C"
 local game=StaticFindObject("/Game/Modes/MP_GameMode.MP_GameMode_C")
 if not lobby and not (valid(game) and gm:IsA(game)) then return end
 local key=w:GetAddress().."/"..w.PersistentLevel:GetAddress().."/"..pc:GetAddress()
 return {pc=pc,world=w,gs=gs,gm=gm,me=me,key=key,map=map,lobby=lobby}
end
-- The authoritative room can receive its code after the first panel draw.
-- A placeholder from GameState must not block a usable GameInstance value.
local function invite(c)
 local function source(obj)
  if not valid(obj) then return end
  local ok,x=pcall(function()return obj.LobbyCode end)
  if not ok then return end
  local s=math.type(x)=="integer" and tostring(x) or read(x)
  s=s:match("^%s*([A-Za-z0-9%-]+)%s*$")
  if not s or #s<3 or #s>16 or not s:match("^[A-Za-z0-9]") or not s:match("[A-Za-z0-9]$") then return end
  local a=s:lower()
  if a=="none" or a=="null" or a=="invalid" or a=="undefined" or a:match("^x+$") then return end
  return s
 end
 local code=source(c.gs)
 if code then return code end
 local ok,gi=pcall(function()return c.world.OwningGameInstance end)
 if ok and valid(gi) then return source(gi) end
 ok,gi=pcall(function()return H.GetGameplayStatics():GetGameInstance(c.world)end)
 if ok then return source(gi) end
end
local function alive(p,w)
 return valid(p) and not p:IsActorBeingDestroyed() and same(p:GetWorld(),w) and p:HasAuthority()
end
local function member(c,ps,i,char)
 if not alive(ps,c.world) or ps.bIsInactive==true then return end
 local self=same(ps,c.me)
 local pid=math.tointeger(ps.PlayerId)
 local name=cut(read(ps:GetPlayerName()),32)
 if name=="" then name="成员 "..i end
 local r={ps=ps,self=self,name=name,pid=pid,id=tostring(pid).."/"..ps:GetAddress().."/"..ps:GetFName():ToString()}
 local pc=ps:GetOwner()
 if not alive(pc,c.world) or not same(pc.PlayerState,ps) or not pc:IsPlayerController() then return r end
 if self~=pc:IsLocalPlayerController() or self~=same(c.pc,pc) then return r end
 r.pc=pc
 if c.lobby then return r end
 local p=pc.Pawn
 if not alive(p,c.world) or not valid(char) or not p:IsA(char) or not p:IsPlayerControlled() or not same(p.Controller,pc)
    or not same(p.PlayerState,ps) or not same(ps.PawnPrivate,p) or p.bIsDead==true or p.HasBeenKilled==true or p.IsDead==true then return r end
 r.pawn=p
 return r
end
local function roster(c)
 local list,seen={},{}
 local a=c.gs.PlayerArray
 if not a or #a>32 then return list end
 local ch=not c.lobby and StaticFindObject("/Game/Game/BPCharacter_Demo.BPCharacter_Demo_C")
 for i=1,#a do
  local ok,r=pcall(member,c,a[i],i,ch)
  if ok and r and not seen[r.id] then
   seen[r.id]=true
   if r.self then table.insert(list,1,r) else list[#list+1]=r end
  end
 end
 if not list[1] or not list[1].self then return {} end
 return list
end
local function byId(list,id)
 for i,r in ipairs(list) do if r.id==id then return r,i end end
end
local function notice(kind,msg,r)
 local t=os.clock()
 table.insert(S.events,1,{kind=kind,message=msg,who=r and r.name or "",id=r and r.id,t=t,clock=os.date("%H:%M:%S")})
 if #S.events>40 then table.remove(S.events) end
 S.flash=(r and (cut(r.name,10).."   ·   ") or "")..msg S.untilTime=t+4 S.redraw=true
 if kind~="op" then S.unread=true S.alert=t+4 end
end
local function safe(r)
 return r and r.self==false and valid(r.pc) and valid(r.ps) and not r.pc:IsLocalPlayerController() and same(r.ps:GetOwner(),r.pc) and same(r.pc.PlayerState,r.ps)
end
local function special(p)
 return p.IsClimbingLadder==true or p.IsClimbing==true or p.IsBalancing==true or p.IsPushing==true or p.IsTangled==true
   or p.InBallPit==true or p.InDivingCage==true or p.HasWaterPhysics==true or p["Is Diving"]==true or p["Is in Water"]==true
   or p.CanMove==false or valid(p:GetAttachParentActor())
end
-- Keep only scalar IDs across ticks. Never hold a UE actor after travel.
local Admin={pending={},late={}}
function Admin.scene(c)
 local gi=c.world.OwningGameInstance
 return c.pc.bCinematicMode==true or (valid(gi) and (gi.IsLoading==true or gi.bIsInCinematic==true))
end
function Admin.stamp(o)
 if valid(o) then return o:GetAddress().."/"..o:GetFName():ToString() end
end
function Admin.live(r,expectedKey)
 local c=context()
 if not c or (expectedKey and c.key~=expectedKey) or c.lobby or not safe(r) or same(c.me,r.ps) or same(c.pc,r.pc)
  or not alive(r.ps,c.world) or not alive(r.pc,c.world) or r.ps.bIsInactive==true then return end
 local p=r.pawn
 if not alive(p,c.world) or not same(p.Controller,r.pc) or not same(r.pc.Pawn,p)
  or not same(p.PlayerState,r.ps) or not same(r.ps.PawnPrivate,p) or not p:IsPlayerControlled()
  or p.bIsDead==true or p.HasBeenKilled==true or p.IsDead==true then return end
 return c
end
function Admin.matches(pin,r,m)
 return pin.pawn==Admin.stamp(r.pawn) and pin.pc==Admin.stamp(r.pc) and pin.movement==Admin.stamp(m)
end
-- Native movement notifications can replace a pawn, detach its component,
-- or load a map inline. Use only the newly acquired component after a call.
function Admin.afterMove(r,token,generation)
 if S.generation~=generation then S.abortBatch=true return end
 local current=Admin.live(r,token.key)
 if current and S.generation==generation then
  local fresh=r.pawn.CharacterMovement
  if valid(fresh) and Admin.matches(token,r,fresh) then return fresh end
 end
 S.abortBatch=true
end
local function restrain(r,seconds,reason)
 local c=Admin.live(r)
 if not c or Admin.scene(c) or S.pins[r.id] or Admin.pending[r.id] or r.pc.bCinematicMode==true then return false end
 local p=r.pawn
 local m=p.CharacterMovement
 if not valid(m) or special(p) then return false end
 local mode=m.MovementMode
 if not (mode==1 or mode==2 or mode==3 or mode==5) then return false end
 if mode==5 then
  local ok,fly=pcall(function() return m.NavAgentProps.bCanFly end)
  if not ok or type(fly)~="boolean" then fly=m.bCanFly end
  if fly~=true then mode=3 end
 end
 local pin={key=c.key,pc=Admin.stamp(r.pc),pawn=Admin.stamp(p),movement=Admin.stamp(m),
            mode=mode,expires=os.clock()+seconds,why=reason}
 -- Record ownership first, in case the engine raises after accepting the change.
 local generation=S.generation
 S.pins[r.id]=pin
 local ok=pcall(function()m:DisableMovement()end)
 -- If a call failed after applying, preserve a release-only record.
 local expiry=pin.expires
 pin.expires=os.clock()
 m=Admin.afterMove(r,pin,generation)
 if not m or S.pins[r.id]~=pin then return false end
 if m.MovementMode~=0 then S.pins[r.id]=nil return false end
 if not ok then return false end
 pcall(function()m:StopMovementImmediately()end)
 m=Admin.afterMove(r,pin,generation)
 if not m or S.pins[r.id]~=pin then return false end
 if m.MovementMode~=0 then S.pins[r.id]=nil return false end
 pin.expires=expiry
 S.activity[r.id]=nil
 return true
end
local function unpin(r)
 local pin=S.pins[r.id]
 local c=pin and Admin.live(r,pin.key)
 if not c or c.key~=pin.key then return false end
 local m=r.pawn.CharacterMovement
 if not valid(m) then return false end
 if not Admin.matches(pin,r,m) then S.pins[r.id]=nil return false end
 if m.MovementMode==0 then
  -- Do not unlock a cutscene, ladder, swimming or attachment state.
  if Admin.scene(c) or special(r.pawn) or r.pc.bCinematicMode==true then return false end
  local generation=S.generation
  local ok=pcall(function() m:SetMovementMode(pin.mode,0) end)
  m=Admin.afterMove(r,pin,generation)
  if not m or not ok or S.pins[r.id]~=pin or m.MovementMode==0 then return false end
 end
 S.pins[r.id]=nil S.activity[r.id]=nil S.redraw=true
 return true
end
-- Extra signals are observational only. Discard data from transitions, vehicles and stale snapshots.
local function monitor(r,now,d,p,m,mode,shift,dz,dt,ground)
 local function warn(kind,message)
  local k=kind.."Alert"
  if now>=(d[k] or 0) then d[k]=now+24 notice(kind,message,r) end
 end
 local stable=dt<=.75 and p.CanMove==true and d.seen>=3
 local walk=mode==1 or mode==2
 if S.opts.warp and stable and walk and ground and dz<480 then
  if shift>=math.max(2500,dt*4700) then
   if not d.burst or now-d.burst>11 then d.burst=now d.leaps=0 end
   d.leaps=d.leaps+1
   if d.leaps>=3 then warn("warp","短时多次大幅移位，请核对传送与延迟") d.burst=nil end
  end
 elseif not S.opts.warp or not stable then d.burst=nil end
 if not stable or shift>2300 or dz>1200 then d.phasing=nil d.float=nil d.takeoff=nil d.solid=nil return end
 if S.opts.phase and walk and shift/dt>110 and shift/dt<2000 then
  local ok,enabled=pcall(function()return p:GetActorEnableCollision()end)
  if ok and enabled==true then d.solid=true d.phasing=nil
  elseif ok and enabled==false and d.solid then
   d.phasing=d.phasing or now
   if now-d.phasing>3 then warn("phase","移动中碰撞持续关闭，请核实场景") end
  else d.phasing=nil end
 else d.phasing=nil end
 if S.opts.jump then
  local gravity=tonumber(m.GravityScale)
  local jump=tonumber(m.JumpZVelocity)
  if walk and gravity and jump and gravity>.4 and jump>50 then
   d.gravity=d.gravity or gravity d.power=d.power or jump
  end
  if walk then d.takeoff=d.pos.Z elseif mode~=3 then d.takeoff=nil end
  if mode==3 and d.takeoff and d.power and d.gravity and gravity and jump then
   if d.pos.Z-d.takeoff>570 and jump>math.max(d.power*2,1100) then
    warn("jump","起跳高度与跳跃参数同时异常")
   elseif gravity<d.gravity*.16 and shift/dt<1900 and dz<180 then
    d.float=d.float or now
    if now-d.float>3.6 then warn("jump","重力异常且长时间滞空，请核实") end
   else d.float=nil end
  else d.float=nil end
 else d.float=nil d.takeoff=nil end
end
local function watch(r,now,inScene)
 local p=r.pawn
 if not safe(r) or not valid(p) then S.activity[r.id]=nil return end
 local pin=S.pins[r.id] or Admin.late[r.id]
 if pin then
  Admin.late[r.id]=nil S.pins[r.id]=pin
  local m=p.CharacterMovement
  if valid(m) and not Admin.matches(pin,r,m) then
   S.pins[r.id]=nil S.redraw=true
  elseif valid(m) and m.MovementMode~=0 then
   S.pins[r.id]=nil
   notice("op","角色移动状态已改变，禁锢结束",r)
  elseif now>=pin.expires then
   if unpin(r) then notice("op","禁锢已到期",r)
   elseif S.pins[r.id] and not pin.warned and now>=pin.expires+1 then
    pin.warned=true notice("op","正在等待角色恢复可移动状态",r)
   end
  end
  S.activity[r.id]=nil return
 end
 if inScene or not (S.opts.air or S.opts.speed or S.opts.phase or S.opts.jump or S.opts.warp) then S.activity[r.id]=nil return end
 local m=p.CharacterMovement
 local d=S.activity[r.id]
 local tag=p:GetFName():ToString()
 if not d or d.pid~=p:GetAddress() or d.tag~=tag or now<d.at or now-d.at>.75 then
  d={pid=p:GetAddress(),tag=tag,at=now,grace=now+5,seen=0,next=0}
  S.activity[r.id]=d
 end
 local dt=now-d.at if dt<.18 and d.pos then return end d.at=now
 if not valid(m) or p.CanMove~=true or r.pc.bCinematicMode==true or special(p) then
  S.activity[r.id]=nil
  return
 end
 local mode=m.MovementMode
 if mode~=1 and mode~=2 and mode~=3 and mode~=5 then S.activity[r.id]=nil return end
 local a=p:K2_GetActorLocation()
 if not a or not (math.abs(a.X)<1e9 and math.abs(a.Y)<1e9 and math.abs(a.Z)<1e9) then
  S.activity[r.id]=nil return
 end
 local last=d.pos d.pos={X=a.X,Y=a.Y,Z=a.Z}
 local ground=d.ground d.ground=mode==1 or mode==2
 if not last or dt<.18 or now<d.grace and not d.recentWarp then return end
 local shift=math.sqrt((a.X-last.X)^2+(a.Y-last.Y)^2)
 monitor(r,now,d,p,m,mode,shift,math.abs(a.Z-last.Z),dt,ground)
 if shift>math.max(2400,4000*dt) or math.abs(a.Z-last.Z)>1600 then
  d.air=nil d.fast=nil d.airGround=nil d.recentWarp=true d.grace=now+2
  d.phasing=nil d.takeoff=nil d.float=nil d.solid=nil
  return
 end
 if now<d.grace then return end
 d.recentWarp=nil
 if mode==1 or mode==2 then d.airGround=(d.airGround or 0)+1 end
 if mode==1 or mode==2 then d.seen=d.seen+1 end
 if mode==5 and S.opts.air and (d.airGround or 0)>=3 and now>=d.next then
  d.air=d.air or now
  if now-d.air>=3.2 then
   d.air=nil d.next=now+10
   local ok,canFly=pcall(function() return m.NavAgentProps.bCanFly end)
   local directOK,direct=pcall(function() return m.bCanFly end)
   if not ok or type(canFly)~="boolean" then canFly=nil if directOK then canFly=direct end end
   if directOK and direct==true then canFly=true end
   if canFly==false and not valid(p:GetAttachParentActor()) and p.CanMove==true then
     local c=context()
     if not c or c.lobby or (S.key and S.key~=c.key) or not alive(p,c.world)
      or Admin.scene(c)
      or not safe(r) or not alive(r.ps,c.world) or not alive(r.pc,c.world)
      or not same(p.Controller,r.pc) or not same(r.pc.Pawn,p) or not same(p.PlayerState,r.ps)
      or not same(r.ps.PawnPrivate,p) or not same(p.CharacterMovement,m) or m.MovementMode~=5
      or p.bIsDead==true or p.HasBeenKilled==true or p.IsDead==true or special(p) then return end
    local generation=S.generation
    local token={key=c.key,pc=Admin.stamp(r.pc),pawn=Admin.stamp(p),movement=Admin.stamp(m)}
    local ok=pcall(function()m:SetMovementMode(3,0)end)
    m=Admin.afterMove(r,token,generation)
    if not m then return end
    notice("air",ok and m.MovementMode==3 and "异常飞行已切回下落" or "持续飞行，请核实",r)
    return
   else notice("air","持续飞行，请核实场景",r) end
  end
 else d.air=nil end
 if S.opts.speed and ground and (mode==1 or mode==2) and shift/dt>math.max(1650,(tonumber(m.MaxWalkSpeed) or 600)*2.35) and now>=d.next then
  d.fast=d.fast or now
  if now-d.fast>2.0 then notice("speed","持续高速移动，建议观察",r) d.next=now+18 d.fast=nil end
 else d.fast=nil end
end
local function removePlayer(c,r)
 if not safe(r) or not alive(r.pc,c.world) or same(c.me,r.ps) then return false end
 if c.lobby then
  local gm=StaticFindObject("/Game/Multiplayer/Base_GM.Base_GM_C")
  if not valid(gm) or not c.gm:IsA(gm) then return false end
  local a=c.gm.PlayerControllers
  if not a or #a>32 then return false end
  local target=nil
  for i=1,#a do if same(a[i],r.pc) then if target~=nil then return false end target=i-1 end end
  if target==nil or not same(a[target+1].PlayerState,r.ps) then return false end
  if c.gm:KickPlayer(target)==false then return false end
 else
  local gm=StaticFindObject("/Game/Modes/MP_GameMode.MP_GameMode_C")
  if not valid(gm) or not c.gm:IsA(gm) then return false end
  if c.gm:KickPlayer(r.ps)==false then return false end
 end
 return true
end
local function knockOut(c,r)
 local p=r.pawn
 if c.lobby or not safe(r) or not alive(p,c.world) or p.CanKill==false or p.bCanBeDamaged==false
  or not same(p.Controller,r.pc) or not same(r.pc.Pawn,p) or not same(r.ps,p.PlayerState) then return false end
 local path="/Game/Game/BPCharacter_Demo.BPCharacter_Demo_C:"
 if not valid(StaticFindObject(path.."KillClient")) or not valid(StaticFindObject(path.."KillServer")) then return false end
 if Admin.scene(c) or r.pc.bCinematicMode==true or special(p) then return false end
 if S.pins[r.id] and not unpin(r) then return false end
 local generation=S.generation
 local live=Admin.live(r,c.key)
 if not live or live.key~=c.key then return false end
 local pending={pawn=Admin.stamp(p),pc=Admin.stamp(r.pc),expires=os.clock()+4}
 Admin.pending[r.id]=pending
 local ok,sent=pcall(function()
  if p:KillClient(FName("Knife(BP_Item_Knife)"))==false then return false end
  -- Client notification may synchronously detach or replace the pawn.
  if S.generation~=generation then return false end
  local current=Admin.live(r,c.key)
  if current and current.key==c.key and same(current.gm,c.gm)
   and Admin.stamp(p)==pending.pawn and Admin.stamp(r.pc)==pending.pc
   and p.CanKill~=false and p.bCanBeDamaged~=false then
   return p:KillServer(true)~=false
  end
  return true
 end)
 if S.generation~=generation then return false end
 if not ok or not sent then Admin.pending[r.id]=nil return false end
 return true
end
-- A request does not prove success. Only a matching death flag confirms it.
function Admin.outcome(list,t)
 for id,q in pairs(Admin.pending) do
  local r=byId(list,id)
  local p=r and r.pc and r.pc.Pawn
  local matches=r and safe(r) and Admin.stamp(r.pc)==q.pc and Admin.stamp(p)==q.pawn
  if matches and same(p.PlayerState,r.ps) and (p.bIsDead==true or p.HasBeenKilled==true or p.IsDead==true) then
   Admin.pending[id]=nil notice("op","已确认角色进入死亡状态",r)
  elseif t>=q.expires or (r and valid(r.pawn) and not matches) then
   Admin.pending[id]=nil notice("op","角色死亡未确认，请核实状态",r)
  end
 end
end
local actions={freeze="禁锢 30 秒",release="解除禁锢",kick="踢出房间",kill="角色死亡"}
local function confirm(c,q)
 if not q or q.used then return false end
 q.used=true
 if not c or c.key~=q.key or os.clock()>=q.expires then return false end
 local fresh=context()
 if not fresh or fresh.key~=c.key or not same(fresh.gm,c.gm) or not same(fresh.me,c.me) or S.blocked[q.id] and os.clock()<S.blocked[q.id] then return false end
 if not same(c.gs,fresh.gs) or c.lobby~=fresh.lobby or q.gm and q.gm~=Admin.stamp(fresh.gm)
  or q.gs and q.gs~=Admin.stamp(fresh.gs) or Admin.pending[q.id] then return false end
 c=fresh
 local r=byId(roster(c),q.id)
 if not safe(r) or same(r.ps,c.me) or same(r.pc,c.pc) or r.pc:GetAddress()~=q.pc or r.name~=q.name then return false end
 if q.control and q.control~=Admin.stamp(r.pc) then return false end
 if q.action~="kick" and (not valid(r.pawn) or r.pawn:GetAddress()~=q.pawn or r.pawn:GetFName():ToString()~=q.pawnTag) then return false end
 local action=q.action
 local generation=S.generation
 local sent,ok=pcall(function()
  if action=="kick" then return removePlayer(c,r)
  elseif action=="kill" then return knockOut(c,r)
  elseif action=="freeze" then return restrain(r,30,"房主操作")
  elseif action=="release" then return unpin(r) end
 end)
 if generation~=S.generation or not sent or not ok then return false end
 if ok then
  notice("op",action=="kick" and "已请求踢出，等待成员离开" or action=="kill" and "已发送处死请求，等待游戏确认" or actions[action],r)
  if action=="kick" then S.blocked[r.id]=os.clock()+4 end
 end
 return ok
end


-- Host-only policy. Use the game's ordinary blueprints as signals, never trust
-- names/indices alone, and never treat a post-event callback as cancellation.
local Defense = {}
do
 local CHAR="/Game/Game/BPCharacter_Demo.BPCharacter_Demo_C"
 local KNIFE="/Game/NewInventorySystem/Items/BP_Item_Knife.BP_Item_Knife_C"
 local states,gates,installed={},{},{}
 local key,nextBind,knifeCheck=nil,0,0
 local zero={R=0,G=0,B=0,A=0}
 local function raw(param) return param:get() end
 local function active(c) return c and not c.lobby and c.key~=nil and c.key==key end
 local function owns(p,w)
  return valid(w) and not w:IsActorBeingDestroyed() and w:HasAuthority() and same(p.CurrentItem_Rep,w)
      and same(w:GetWorld(),p:GetWorld()) and (same(w:GetOwner(),p) or same(w:GetOwner(),p.Controller))
 end
 local function live(c,r,p)
  return r and valid(p) and same(p,r.pawn) and p:HasAuthority() and same(c.world,p:GetWorld())
   and same(p.PlayerState,r.ps) and valid(r.pc) and same(r.pc.Pawn,p)
   and same(p.Controller,r.pc) and same(r.pc.PlayerState,r.ps)
   and same(r.ps:GetOwner(),r.pc) and same(r.ps.PawnPrivate,p)
   and not p:IsActorBeingDestroyed() and r.ps.bIsInactive~=true and r.pc.bCinematicMode~=true
   and p.bIsDead~=true and p.HasBeenKilled~=true and p.IsDead~=true
 end
 -- Change only the knife's own short use gate when it was freely usable.
 -- Restoration never enables an item that was already on cooldown.
 local nextScan,alarm=0,nil
 local function interrupted(generation)
  return S.generation~=generation or S.abortBatch
 end
 -- Index only the requested knives. Never carry a UObject to the next tick.
 -- A throttle shared with the timer also applies after a failed scan.
 local function offhand(batch,addr)
  if not batch.index then
   batch.index={}
   if batch.now<nextScan then return end
   nextScan=batch.now+.9
   local ok,items=pcall(FindAllOf,"BP_Item_Knife_C")
   if not ok or type(items)~="table" then return end
   local function collect(item)
    if not valid(item) or item:IsActorBeingDestroyed() then return end
    local n=item:GetAddress()
    if gates[n] then
     if batch.index[n]==nil then batch.index[n]=item else batch.index[n]=false end
    end
   end
   for _,item in ipairs(items) do
    if batch.group~=gates or interrupted(batch.generation) then return end
    pcall(collect,item)
   end
  end
  return batch.index[addr]
 end
 local function holder(c,r,g)
  return r and alive(r.pawn,c.world) and alive(r.ps,c.world) and alive(r.pc,c.world)
    and r.ps:GetAddress()==g.ps and r.ps.bIsInactive~=true and same(r.ps:GetOwner(),r.pc)
    and r.pc:GetAddress()==g.pc and r.pc:GetFName():ToString()==g.pcTag
    and r.pawn:GetAddress()==g.pawn and r.pawn:GetFName():ToString()==g.pawnTag
    and same(r.pc.PlayerState,r.ps) and same(r.pc.Pawn,r.pawn) and same(r.pawn.Controller,r.pc)
    and same(r.ps.PawnPrivate,r.pawn) and same(r.pawn.PlayerState,r.ps)
 end
 local function release(c,g,list,batch)
  if c.key~=g.world then return true end
  local r=byId(list,g.id)
  if c.lobby or not holder(c,r,g) then return end
  local w=r.pawn.CurrentItem_Rep
  if not valid(w) or w:IsActorBeingDestroyed() or w:GetAddress()~=g.addr then
   w=offhand(batch,g.addr)
   if interrupted(batch.generation) or gates[g.addr]~=g or not holder(c,r,g) then return end
  end
  if not alive(w,c.world) or w:GetAddress()~=g.addr then return end
  if w:GetFullName()~=g.tag then return true end
  local owner=w:GetOwner()
  if not valid(owner) then return end
  -- A transfer ends our claim, even if this knife later returns to the old owner.
  if not same(owner,r.pawn) and not same(owner,r.pc) then return true end
  if gates[g.addr]~=g or interrupted(batch.generation) then return end
  if w.CanUse==false then w.CanUse=true end
  return gates[g.addr]==g and not interrupted(batch.generation) and alive(w,c.world) and w.CanUse==true
 end
 local function recover(c,list,now,keep,expiredOnly)
  if not c or not c.key or not list or not next(gates) then return end
  local batch={now=now,group=gates,generation=S.generation}
  for addr,g in pairs(batch.group) do
   if interrupted(batch.generation) or batch.group~=gates then return end
   if not (keep and keep[g]) and (not expiredOnly or now>=g.expires) then
    local ok,done=pcall(release,c,g,list,batch)
    if interrupted(batch.generation) or batch.group~=gates then return end
    if gates[addr]==g and ((ok and done) or now>g.expires+2) then gates[addr]=nil end
   end
  end
 end
 -- One timer for all players. No UE references in the scheduled closure.
 local function watchdog()
  -- If the delayed task itself was lost, do not let its ticket suppress all
  -- future timers. The old callback becomes a no-op after replacement.
  local stamp=os.clock()
  if alarm and stamp>=alarm.at and stamp-alarm.at<1.5 then return true end
  local ticket={at=stamp}
  alarm=ticket
  local function check()
   if alarm~=ticket then return end
   alarm=nil
   local now=os.clock()
   local generation=S.generation
   local group=gates
   local due,retry=false,false
   for _,g in pairs(group) do
    if now>=g.expires then due=true end
    if now<=g.expires+2 then retry=true end
   end
   if due and not interrupted(generation) then
    local ok,c=pcall(context)
    if ok and c and gates==group and not interrupted(generation) then
     local good,list=pcall(roster,c)
     if good and gates==group and not interrupted(generation) then recover(c,list,now,nil,true) end
    end
   end
   if group==gates and retry and next(gates) then watchdog() end
  end
  local ok=pcall(ExecuteWithDelay,620,function() pcall(ExecuteInGameThread,check) end)
  if not ok and alarm==ticket then alarm=nil end
  return ok
 end
 local function guardKnife(c,r,rows,now,cls,generation)
  local p=r.pawn
  if not live(c,r,p) then return end
  local w=p.CurrentItem_Rep
  if not valid(w) or w:IsActorBeingDestroyed() or not w:IsA(cls) or not owns(p,w) then return end
  local addr=w:GetAddress()
  local g=gates[addr]
  if g and (g.id~=r.id or g.tag~=w:GetFullName() or not holder(c,r,g)) then
   -- A different owner or identity never inherits an old temporary restriction.
   gates[addr]=nil g=nil
  end
  if not g and w.CanUse~=true then return end
  if not valid(p.CameraComponent) or p.IsTangled~=false or p.CanMove~=true or special(p) then return end
  -- The knife blueprint uses a 200 cm trace on trace channel 1.
  -- Never infer a hit through a wall or treat a vine rescue as an attack.
  local start=p.CameraComponent:K2_GetComponentLocation()
  local rot=p:GetControlRotation()
  local a,b=math.rad(rot.Pitch),math.rad(rot.Yaw)
  local h=200*math.cos(a)
  local dest={X=start.X+h*math.cos(b),Y=start.Y+h*math.sin(b),Z=start.Z+200*math.sin(a)}
  local out={}
  if H.GetKismetSystemLibrary():LineTraceSingle(p,start,dest,1,false,{p,w},0,out,true,zero,zero,0)~=true then return false end
  if interrupted(generation) or not active(c) then return end
  local other=H.GetActorFromHitResult(out)
  if not valid(other) or same(p,other) then return false end
  local target=rows[other:GetAddress()]
  if not target or target.id==r.id or not live(c,target,other) or other.IsTangled~=false or other.CanKill==false or other.bCanBeDamaged==false then return false end
  if interrupted(generation) or not live(c,r,p) or not owns(p,w) or w:GetAddress()~=addr then return end
  if not watchdog() or interrupted(generation) or not active(c) then return end
  if not g then
   if w.CanUse~=true then return end
   g={id=r.id,ps=r.ps:GetAddress(),pc=r.pc:GetAddress(),pcTag=r.pc:GetFName():ToString(),
      pawn=p:GetAddress(),pawnTag=p:GetFName():ToString(),world=c.key,addr=addr,tag=w:GetFullName()}
   gates[addr]=g
  end
  g.expires=now+.58
  if w.CanUse==true then w.CanUse=false end
  return g
 end

 function Defense.owed()return next(gates)~=nil end
 function Defense.reset(travel)
  if not travel and next(gates) then
   local ok,c=pcall(context)
   if ok and c then
    local good,list=pcall(roster,c)
    if good then recover(c,list,os.clock()) end
   end
  end
  key,nextBind,knifeCheck=nil,0,0
  states={}
  -- Do not forget a short knife restriction if the user disabled the option
  -- while the roster was momentarily unavailable. Keep scalar IDs only.
  if travel then gates={} alarm=nil nextScan=0 end
 end
 local function find(c,p)
  if not valid(p) then return end
  local d=states[p:GetAddress()]
  if d and not d.self and d.key==c.key and same(c.world,p:GetWorld()) and p:HasAuthority()
    and p:GetFName():ToString()==d.tag and not p:IsActorBeingDestroyed()
    and valid(p.PlayerState) and p.PlayerState:GetAddress()==d.ps
    and valid(p.Controller) and p.Controller:GetAddress()==d.pc and same(p.Controller.Pawn,p)
    and not p.Controller:IsLocalPlayerController() and same(p.PlayerState:GetOwner(),p.Controller)
    and same(p.PlayerState.PawnPrivate,p) and not same(c.me,p.PlayerState)
    and p.PlayerState.bIsInactive~=true and p.Controller.bCinematicMode~=true then return d end
 end
 local function onKnife(c,weapon,instigator,victim)
  local p,other=raw(instigator),raw(victim)
  local d=find(c,p)
  if not d or not owns(p,weapon) or not valid(other) or same(p,other) or other.IsTangled~=false then return end
  local v=states[other:GetAddress()]
  if not v or v.id==d.id or not same(c.world,other:GetWorld()) or not other:HasAuthority() then return end
  if not valid(other.Controller) or other.Controller.bCinematicMode==true then return end
  if not valid(other.PlayerState) or other.PlayerState:GetAddress()~=v.ps or other:GetFName():ToString()~=v.tag then return end
  local t=os.clock()
  if t-d.at>.75 or t-v.at>.75 or not v.vulnerable or d.rescue or v.rescue or p.IsTangled~=false then return end
  -- A post-event hook alone does not establish that the target died.
  -- Check both the observed transition and the very same actor on the next roster.
  if t>=(d.teamNext or 0) then
   d.stab={at=t,id=v.id,ps=v.ps,pawn=other:GetAddress(),tag=v.tag,
    down=other.bIsDead==true or other.HasBeenKilled==true or other.IsDead==true}
   d.teamNext=t+5
  end
 end
 local allowed={almondwater=true,energybar=true,juice=true,mothjelly=true,flashlight=true}
 local function sample(c,p,what,arg)
  local d=find(c,p)
  if not d then return end
  local t=os.clock()
  if what=="reset" or p.HasBeenKilled==true or p.bIsDead==true or p.IsDead==true then
   d.batch=nil d.quiet=t+3 d.report=nil
   return
  end
  if t<d.quiet or t<(d.itemsNext or 0) then return end
  if t-d.at>.75 or p.CanMove~=true or special(p) then
   d.batch=nil d.report=nil d.quiet=t+3 return
  end
  local b=d.batch
  if not b or t-b.start>3 then
   local capOK,cap=pcall(function() return #p.PlayerState.Items_Rep end)
   b={start=t,drops=0,add=0,worldDrops=0,capacity=capOK and cap}
   d.report=nil
   d.batch=b
  end
  local ok,name=pcall(function() return raw(arg):ToString():lower() end)
  if not ok or type(name)~="string" or not allowed[name] then
   -- A multicast with no readable name cannot corroborate a named drop.
   if what=="world" then b.uncertain=true else d.batch=nil d.report=nil end
   return
  end
  if b.name and b.name~=name then d.batch=nil d.report=nil return end
  b.name=name
  if what=="world" then b.worldDrops=b.worldDrops+1
  elseif what=="drop" then b.drops=b.drops+1 else b.add=b.add+1 end
  if b.drops>=8 or b.add>=14 then d.report=t end
 end
 local function bind(path,policy,fn)
  local obj=StaticFindObject(path)
  if not valid(obj) then return end
  local address=obj:GetAddress()
  if installed[path]==address then return end
  RegisterHook(path,function(ctx,...)
   if key==nil or S.paused or installed[path]~=address or S.opts[policy]~=true then return end
   local function accept(...)
    local c=context()
    if active(c) and not Admin.scene(c) then fn(c,raw(ctx),...) end
   end
   pcall(accept,...)
  end)
  installed[path]=address
 end
 local function observe(name,what)
  pcall(bind,CHAR..":"..name,"items",function(c,p,arg) sample(c,p,what,arg) end)
 end
 local function slots(ps)
  local n=#ps.Items_Rep
  if n>0 and n<=64 then return n end
 end
 local function action(d,r,now,kind,seconds)
  local ok,done=pcall(restrain,r,seconds,kind=="team" and "刀具伤人" or "异常物品")
  local msg=kind=="team" and "刀具伤到队友" or "短时重复添加并丢出超出背包容量的同类物品"
  notice(kind,msg..(ok and done and (" · 已限制 "..seconds.." 秒") or " · 请房主核实"),r)
 end
 local function apply(c,r,d,now,list)
  if not live(c,r,r.pawn) or r.self or Admin.pending[r.id] or S.blocked[r.id] then return end
  if S.opts.team and d.stab then
   local hit=d.stab d.stab=nil
   if now-hit.at>=0 and now-hit.at<.75 then
    local victim=byId(list,hit.id)
    local p=victim and valid(victim.pc) and victim.pc.Pawn
    if hit.down and valid(p) and p:GetAddress()==hit.pawn and p:GetFName():ToString()==hit.tag
      and p:HasAuthority() and same(p:GetWorld(),c.world) and same(p.PlayerState,victim.ps)
      and victim.ps:GetAddress()==hit.ps and p.IsTangled==false
      and (p.bIsDead==true or p.HasBeenKilled==true or p.IsDead==true) then
     action(d,r,now,"team",4)
    else notice("team","刀具命中待核实 · 仅提醒，未处置",r) end
   end
  end
  if not S.opts.items then d.batch=nil d.report=nil return end
  local b=d.batch
  if b and b.drops>0 and b.worldDrops>0 and b.add>0 then b.observed=b.observed or b.drops end
  if not b or not d.report or now-d.report>1 then return end
  local ok,n=pcall(slots,r.ps)
  -- A name request can fail and MC_Drop can also represent normal play.
  -- Require all independent signals plus more drops than the entire bag.
  if ok and n and n==b.capacity and b.drops>n and b.drops>=8 and b.worldDrops==b.drops
    and b.add>=b.drops and not b.uncertain and b.observed and b.observed<b.drops
    and d.report-b.start>=.4 and now-b.start<=3.5 and now>=(d.itemsNext or 0)
    and r.pawn.CanMove==true and not special(r.pawn) then
   d.itemsNext=now+9 d.batch=nil d.report=nil
   action(d,r,now,"items",5)
  elseif now>=(d.warnNext or 0) and (b.drops>=12 or b.add>=16) then
   d.warnNext=now+15
   notice("items","同类物品操作频繁 · 仅提醒，未处置",r)
  end
 end
 function Defense.tick(c,list,now)
  local generation=S.generation
  if interrupted(generation) then return end
  if not c or not c.key or c.lobby or S.paused or not (S.opts.team or S.opts.items)
    or Admin.scene(c) then
   if key~=nil then Defense.reset(c and key~=c.key)
   elseif c and c.key then recover(c,list,now) end
   return
  end
  if key~=c.key then
   if key~=nil then Defense.reset(true) end
   key=c.key
  end
  if interrupted(generation) then return end
  if now>=nextBind then
   nextBind=now+5
   observe("DropItem_SERVER","drop")
   observe("ServerRequestAddItemByName","add")
   observe("MC_Drop","world")
   observe("PickUp_SERVER","reset")
   observe("DropAll","reset")
  end
  if interrupted(generation) then return end
  local knifeClass
  if S.opts.team and #list>1 then
   local ok,o=pcall(StaticFindObject,KNIFE)
   knifeClass=ok and valid(o) and o or nil
   if knifeClass and now>=knifeCheck then
    knifeCheck=now+2
    pcall(bind,KNIFE..":SRV_StabPlayer","team",onKnife)
   end
  end
  if interrupted(generation) then return end
  local rows,fresh={},{}
  for _,r in ipairs(list) do
   if valid(r.pawn) and valid(r.ps) then
    local addr,ps=r.pawn:GetAddress(),r.ps:GetAddress()
    local d=states[addr]
    local tag=r.pawn:GetFName():ToString()
    local pc=r.pc:GetAddress()
    if not d or d.ps~=ps or d.id~=r.id or d.tag~=tag or d.pc~=pc or d.self~=r.self or now-d.at>.75 or now<d.at then
     d={key=c.key,id=r.id,ps=ps,tag=tag,pc=pc,self=r.self,quiet=now+6}
    end
    d.at=now
    d.rescue=r.pawn.IsTangled~=false or r.pc.bCinematicMode==true
    d.vulnerable=not d.rescue and r.pawn.CanKill~=false and r.pawn.bCanBeDamaged~=false
    if not S.opts.team then d.stab=nil end
    rows[addr],fresh[addr]=r,d
   end
  end
  if interrupted(generation) then return end
  states=fresh
  local keep={}
  for addr,r in pairs(rows) do
   if S.opts.team and #list>1 and valid(knifeClass) then
    local ok,hold=pcall(guardKnife,c,r,rows,now,knifeClass,generation)
    if interrupted(generation) then return end
    if ok and hold then keep[hold]=true end
   end
   pcall(apply,c,r,fresh[addr],now,list)
   if interrupted(generation) then return end
  end
  recover(c,list,now,keep)
 end
end


-- Runs on the host game thread, after the ordinary roster pass. No UObject survives a tick.
local EntityGuard={}
do
 local epoch=0
 local previous,room,lastTick,quiet={},nil,nil,{}
 local normal="/Game/Game/BPCharacter_Demo.BPCharacter_Demo_C"
 local story,entities={},{}
 for name in ([[
  MP_Level0 MP_Level05 MP_BoilerRoom MP_Cave MP_Dark_PoolRooms MP_Garage MP_Garage_Bottom
  MP_Garage_Upper MP_Fun MP_Fun_Expanded MP_Fun_Expanded_Zones MP_Hotel MP_Hotel_Floor
  MP_Level07 MP_ElectricalStation MP_LightsOut MP_Level9 MP_Level9_Basement MP_Office
  MP_LevelTunnel MP_Pipes MP_PoolRooms
 ]]):gmatch("%S+") do story[name.."_C"]=true end
 local function known(paths,policy)
  for path in paths:gmatch("%S+") do
   entities[("blueprintgeneratedclass /game/entity/"..path.."."..path:match("[^/]+$").."_c"):lower()]=policy
  end
 end
 -- Exact stock combat blueprints with AI defaults. No inherited/renamed classes.
 known([[AI/Bacteria_BP Hound/BP_Hound SkinStealer/BP_SkinStealer
          RoamingPartyGoer/BP_RoamingPartygoer Strangler/BP_Strangler]],"ai")
 known([[RoamingBacteria/Bacteria_Roaming_BP Hound/BP_Hound_Hotel SkinStealer/BP_SkinStealer_Hotel
          SkinStealer/BP_SkinStealer_Level07 SkinStealer/Cave/BP_SkinStealer_Cave
          RoamingPartyGoer/BP_RoamingPartygoer_Idle RoamingPartyGoer/BP_RoamingPartygoer_Slow
          RoamingSmiler/BP_Roaming_Smiler Clumps/BP_Clump Clumps/Poolrooms/BP_Clump_Poolrooms
          PartyGoerDark/BP_DarkPartyGoer HidingPartyGoer/BP_HidingPartygoer
          AranaeMembri/BP_Membri Wretch/BP_Wretch Wretch/BP_Wretch_Basement]],"report")
 local function key(o) return o:GetAddress().."/"..o:GetFName():ToString() end
 local function scene(c)
  if not c or c.lobby or not alive(c.pc,c.world) or not alive(c.gm,c.world)
    or not c.pc:IsLocalPlayerController() or not H.GetKismetSystemLibrary():IsServer(c.world)
    or c.pc.bCinematicMode==true or c.map:find("B25",1,true) then return end
  local gi=c.world.OwningGameInstance
  if not valid(gi) or gi.bIsInCinematic==true or gi.IsLoading==true or gi.CurrentMode~=0 then return end
  if not alive(c.me,c.world) or c.me.bIsSpectator==true or c.me.bOnlySpectator==true
    or not alive(c.pc.Pawn,c.world) or c.pc.Pawn.bIsDead==true or c.pc.Pawn.IsDead==true then return end
  local mode=c.gm:GetClass():GetFName():ToString()
  if not story[mode] then return end
  return c.key.."/"..key(c.gm).."/"..mode
 end
 local function eligible(c,r)
  return safe(r) and not same(c.me,r.ps) and not same(c.pc,r.pc) and alive(r.pc,c.world)
     and alive(r.ps,c.world) and r.ps.bIsSpectator~=true and r.ps.bOnlySpectator~=true
     and r.ps.bIsInactive~=true and r.ps.bIsABot~=true
     and r.pc.bCinematicMode~=true and not S.pins[r.id] and not S.blocked[r.id]
 end
 local function active(p)
  return p.bHidden~=true and p.IsHidden~=true and p.bIsDead~=true and p.IsDead~=true and p.HasBeenKilled~=true
 end
 local function ordinary(p,ch)
  return valid(ch) and same(p:GetClass(),ch) and active(p) and not special(p)
     and p.IsHidden~=true and p.CanMove==true and p.CanKill~=false
     and not valid(p.CurrentInteractingPawn)
 end
 local function controlled(c,r,p)
  return alive(p,c.world) and same(r.pc.Pawn,p) and same(p.Controller,r.pc)
     and same(p.PlayerState,r.ps) and same(r.ps.PawnPrivate,p) and p:IsPlayerControlled()
     and active(p) and not valid(p.CurrentInteractingPawn) and not valid(p:GetAttachParentActor())
 end
 local function body(c,old,ch,scan)
  -- Find the previously observed pawn only on sustained, verified transfers.
  local function matches(p)
   return alive(p,c.world) and key(p)==old.tag and p:GetFullName()==old.path and same(p:GetClass(),ch)
  end
  local path=old.path:match("^%S+ (.+)$")
  if path then
   local found=StaticFindObject(path)
   if matches(found) then return found end
  end
  if not scan.pawns then scan.pawns=FindAllOf("BPCharacter_Demo_C") or {} end
  for _,p in pairs(scan.pawns) do
   if matches(p) then return p end
  end
 end
 local function restore(c,r,e,q,ch,scan)
  if not q.old or q.incomplete or q.policy~="ai" or e.AutoPossessAI~=3 or not valid(e.AIControllerClass)
     or not valid(StaticFindObject("/Script/Engine.Controller:Possess")) then return false end
  local p=body(c,q.old,ch,scan)
  if not p then return false end
  if not ordinary(p,ch) or p.IsPossessed==true then return nil end -- scripted interaction or death, ignore
  if valid(p.Controller) or valid(p.PlayerState) or valid(p:GetOwner()) or p:IsPlayerControlled() then return false end
  -- Refresh ownership immediately before the sole permitted change.
  local fresh=context()
  if not S.opts.entity or scene(fresh)~=room or not same(c.me,fresh.me) then return nil end
  local list=roster(fresh)
  local who=byId(list,r.id)
  if not eligible(fresh,who) or not same(who.pc,r.pc) or not same(who.ps,r.ps)
      or not controlled(fresh,who,e) or key(e)~=q.tag or key(who.pc)~=q.controller
      or e.AutoPossessAI~=3 or not valid(e.AIControllerClass) or e:GetFullName()~=q.path
      or entities[e:GetClass():GetFullName():lower()]~="ai" then return nil end
  if #list~=#fresh.gs.PlayerArray then return false end
  for _,x in ipairs(list) do
   if same(x.ps.PawnPrivate,p) or (valid(x.pc) and same(x.pc.Pawn,p)) then return false end
   if x.id~=r.id and (same(x.ps.PawnPrivate,e) or (valid(x.pc) and same(x.pc.Pawn,e))) then return false end
  end
  if not alive(p,fresh.world) or key(p)~=q.old.tag or valid(p.Controller) or valid(p.PlayerState)
     or p:GetFullName()~=q.old.path or valid(p:GetOwner()) or p:IsPlayerControlled()
     or p.IsPossessed==true or not ordinary(p,ch) or not S.opts.entity then return nil end
  local generation=epoch
  local ok=pcall(function()who.pc:Possess(p)end)
  if generation~=epoch then return nil end
  local known,current=pcall(context)
  if not known or not current or current.key~=fresh.key or scene(current)~=room or not same(current.me,fresh.me) then
   S.abortBatch=true
   EntityGuard.reset(true)
   return nil
  end
  return ok and eligible(current,who) and controlled(current,who,p)
 end
 local function report(r,now,msg)
  quiet[r.id]=now+30
  notice("entity",msg,r)
 end
 local function inspect(c,list,now,r,prior,owners,ch,scan)
  if not eligible(c,r) then return end
  local p=r.pc.Pawn
  if not alive(p,c.world) then return end
  local controller=key(r.pc)
  local tag=key(p)
  if prior and prior.controller~=controller then prior=nil end
  if r.pawn then
   if not ordinary(p,ch) then return end
   local was=owners[tag]
   local other=was and was~=r.id and byId(list,was)
   if other and eligible(c,other) and not other.pawn then
    local q=prior and prior.conflict==was and prior.tag==tag and prior or
      {conflict=was,tag=tag,controller=controller,start=now}
    if not q.done and now-q.start>=4 and not quiet[r.id] then
     q.done=true
     report(r,now,"角色控制权发生转移，请核实")
    end
    return q
   end
   if #list~=#c.gs.PlayerArray then return end
   if prior and prior.human and prior.tag==tag and now-prior.seen<=.85 then prior.seen=now return prior end
   return {human=true,tag=tag,path=p:GetFullName(),controller=controller,start=now,seen=now}
  end
  if not controlled(c,r,p) then return end
  local policy=entities[p:GetClass():GetFullName():lower()]
  if not policy then return end
  local path=p:GetFullName()
  local q=prior and prior.policy==policy and prior.tag==tag and prior.path==path and prior or
         {policy=policy,tag=tag,path=path,controller=controller,start=now}
  -- A gap in the roster makes ownership uncertain, even if everyone reappears.
  if #list~=#c.gs.PlayerArray then q.incomplete=true end
  if prior and prior.human and now-prior.start>=2.4 and now-prior.seen<=.85 then q.old=prior end
  if not q.done and now-q.start>=(q.old and 3.2 or 6) and not quiet[r.id] then
   q.done=true
   local ok,result=pcall(restore,c,r,p,q,ch,scan)
   if not ok then result=false end
   if result~=nil then
    report(r,now,result and "发现异常控怪，已恢复原角色" or "持续控制怪物，未变更角色，请核实")
   end
  end
  return q
 end
 function EntityGuard.reset(travel)
  if travel then epoch=epoch+1 end
  previous,room,lastTick,quiet={},nil,nil,{}
 end
 function EntityGuard.tick(c,list,now)
  local k=S.opts.entity and scene(c)
  if not k or not list or #list<2 then EntityGuard.reset() return end
  if k~=room or not lastTick or now<lastTick or now-lastTick>1.2 then EntityGuard.reset() end
  local generation=epoch
  room,lastTick=k,now
  local owners,nextState,scan={},{},{}
  for id,q in pairs(previous) do
   if q.human and now-q.start>=2.4 then owners[q.tag]=id
   elseif q.conflict then owners[q.tag]=q.conflict end
  end
  for id,t in pairs(quiet) do if t<=now then quiet[id]=nil end end
  local ch=StaticFindObject(normal)
  for _,r in ipairs(list) do
   if not r.self then
    local ok,q=pcall(inspect,c,list,now,r,previous[r.id],owners,ch,scan)
    if epoch~=generation then return end
    if ok then nextState[r.id]=q end
   end
  end
  previous=nextState
 end
end
-- F1 · Local host exit control. Observe game mode notifications; never call
-- travel, write player counts, or change the destination/save data.
local LevelGuard={}
LevelGuard.epoch=0
LevelGuard.skip=false
do
 local paths={
  "/Game/Game/BP_ExitZone.BP_ExitZone_C",
  "/Game/Level_AfterParty/Blueprints/BP_ExitZone_FunToAfterparty.BP_ExitZone_FunToAfterparty_C"
 }
 local LOAD="/Game/Modes/MP_GameMode.MP_GameMode_C:LoadLevel"
 local hold,monitor,hookAddress
 local function fingerprint(c)
  local w=c.world
  return w:GetAddress().."/"..w.PersistentLevel:GetAddress().."/"..w:GetFullName()
 end
 local function moved(h)
  local v=H.GetGameViewportClient()
  if not valid(v) then return false end
  local w=v:GetWorld()
  return valid(w) and valid(w.PersistentLevel) and fingerprint({world=w})~=h.world
 end
 local function room()
  local ok,c=pcall(context)
  if ok and c then return c end
 end
 local function story(c)
  if not c or c.lobby or c.map=="TheHub" or c.map=="L_DLCHub" then return false end
  local gi=c.world.OwningGameInstance
  return valid(gi) and gi.CurrentMode==0 and gi.IsLoading~=true
    and gi.bIsInCinematic~=true and c.pc.bCinematicMode~=true
 end
 local function together(c,list)
  if not list or #list<2 or not list[1].self or not valid(list[1].pawn) then return false end
  for _,r in ipairs(list) do
   if not r.self and valid(r.pawn) and valid(r.pc) and same(r.pc.Pawn,r.pawn)
      and same(r.pawn:GetWorld(),c.world) then return true end
  end
  return false
 end
 local function overlap(box)
  local ok,on=pcall(function()return box:GetGenerateOverlapEvents()end)
  if not ok or type(on)~="boolean" then on=box.bGenerateOverlapEvents end
  if type(on)=="boolean" then return on end
 end
 -- Keep only the full actor/component identities across ticks, not wrappers.
 local function identity(a,b)
  return a:GetAddress()..":"..a:GetFullName()..":"..b:GetAddress()..":"..b:GetFullName()
 end
 local function zones(c)
  local out={}
  for _,path in ipairs(paths) do
   local cls=StaticFindObject(path)
   if valid(cls) then
    local found={}
    local good=pcall(function()H.GetGameplayStatics():GetAllActorsOfClass(c.world,cls,found)end)
    if not good or #found==0 then found=FindAllOf(path:match("%.([^%.]+)$")) or {} end
    local function add(a)
     if valid(a) and a:IsA(cls) and same(a:GetWorld(),c.world) and a:HasAuthority() and not a:IsActorBeingDestroyed() then
      local b=a.Box
      if valid(b) and same(b:GetOwner(),a) then out[identity(a,b)]={a=a,b=b} end
     end
    end
    for _,raw in ipairs(found) do
     if not pcall(add,raw) then pcall(function()add(raw:get())end) end
    end
   end
  end
  return out
 end
 local function setOverlap(b,on) b:SetGenerateOverlapEvents(on) end
 local function active(h)
  return hold==h and h.epoch==LevelGuard.epoch
 end
 local function invalidate(h)
  if not active(h) then return end
  hold=nil
  S.opts.lock=false S.redraw=true
 end
 -- Each overlap write can destroy/replace this actor, a subsequent actor, or
 -- the world itself. Never carry a freshly invalidated object into an operation.
 local function sensor(c,a,b,id)
  return valid(a) and not a:IsActorBeingDestroyed() and a:HasAuthority()
    and same(a:GetWorld(),c.world) and valid(b) and same(a.Box,b)
    and same(b:GetOwner(),a) and identity(a,b)==id
 end
 local function current(h)
  if not active(h) then return end
  local c=room()
  if not active(h) then return end
  if not c then
   LevelGuard.skip=true
   local ok,left=pcall(moved,h)
   if ok and left then invalidate(h) end
   return
  end
  if fingerprint(c)~=h.world then
   LevelGuard.skip=true invalidate(h) return
  end
  return c
 end
 -- A missing actor may be temporarily streamed out. Keep only its original
 -- identity until verified open or a different world is positively identified.
 local function restore(h)
  local all
  local function resolve(c,id,path)
   if type(path)=="string" then
    local ok,a=pcall(StaticFindObject,path)
    if ok and valid(a) and not a:IsActorBeingDestroyed() and same(a:GetWorld(),c.world) then
     local b=a.Box
     if sensor(c,a,b,id) then return a,b end
    end
   end
   if not all then all=zones(c) end
   local z=all[id]
   if z and sensor(c,z.a,z.b,id) then return z.a,z.b end
  end
  local function one(c,id,path)
   local a,b=resolve(c,id,path)
   if not a or not active(h) then return end
   local on=overlap(b)
   if on==false then
    c=current(h)
    if not c or not sensor(c,a,b,id) then return end
    -- Discard the whole actor list before any write. Reacquire the next
    -- sensor even if this write throws after triggering an overlap callback.
    all=nil
    local before=c.key
    local ok=pcall(setOverlap,b,true)
    if not active(h) then return end
    c=current(h)
    if c and c.key~=before then LevelGuard.skip=true return end
    if not ok or not c or not sensor(c,a,b,id) or overlap(b)~=true then return end
   elseif on~=true then return end
   if active(h) then h.boxes[id]=nil end
  end
  for id,path in pairs(h.boxes) do
   local c=current(h)
   if not c then return end
   pcall(one,c,id,path)
   if not active(h) or LevelGuard.skip then return end
  end
  if not next(h.boxes) then h.done=true invalidate(h) end
 end
 -- The watchdog and normal update share one deadline. Reserve it before
 -- entering any native method. A reentrant release cannot start a second pass.
 local delays={1,2,3,4,5,6,8}
 local function release(reason,manual)
  local h=hold
  if S.opts.lock then S.opts.lock=false S.redraw=true end
  if not h or not active(h) or (h.stalled and not manual) then return end
  h.releasing=true
  local t=os.clock()
  if h.busy or t<(h.retryAt or 0) then return end
  if not manual then h.attempt=(h.attempt or 0)+1 end
  h.retryAt=t+(manual and 3 or delays[math.min(h.attempt,#delays)])
  h.busy=true
  LevelGuard.skip=false
  local ok=pcall(restore,h)
  h.busy=false
  if not ok then LevelGuard.skip=true end
  if h.epoch~=LevelGuard.epoch then return end
  if active(h) and manual then
   notice("level","出口感应尚未恢复，请稍后重试")
  elseif active(h) and h.attempt>=12 then
   h.stalled=true h.retryAt=t
   notice("level","出口恢复已暂停，请点击出口锁重试")
  elseif active(h) and not h.warned then
   h.warned=true
   notice("op","出口感应尚未恢复，将自动重试")
  elseif h.done and (reason or h.warned) then
   notice("op",h.warned and "已恢复全部出口感应" or reason)
  end
  return h.done==true
 end
 function LevelGuard.stalled()
  return hold~=nil and hold.stalled==true
 end
 -- Manual recovery never reactivates the watchdog. At most one attempt per
 -- click, and at most one attempt per three seconds until recovery succeeds.
 function LevelGuard.retry()
  if not LevelGuard.stalled() then return false end
  return release(nil,true)==true
 end
 -- Only one outstanding watchdog per lease. A new generation gets a new
 -- identity-only lease. Delayed callbacks from previous generations do nothing.
 local function watchdog(h)
  if not active(h) or h.stalled then return end
  local delay=h.releasing and math.max(1,(h.retryAt or 0)-os.clock()) or 1
  ExecuteWithDelay(math.ceil(delay*1000),function()
   if not active(h) or h.stalled then return end
   ExecuteInGameThread(function()
    if not active(h) or h.stalled then return end
    local t=os.clock()
    if h.releasing or not S.opts.lock then release()
    elseif t>=h.untilTime then release("出口锁已到期，已放行")
    elseif t-h.heartbeat>2.5 then release("监测中断，已放行") end
    if active(h) and not h.stalled and not pcall(watchdog,h) then release("定时器不可用，已放行") end
   end)
  end)
 end
 local function checkTargets(c,list)
  if not story(c) then return nil,"仅支持故事模式的常规出口" end
  if not together(c,list) then return nil,"需要房主和至少一名队友存活" end
  if #list~=#c.gs.PlayerArray then return nil,"成员仍在同步，请稍后重试" end
  if c.world.OwningGameInstance.IsLoading==true or c.gm.PlayersInZone~=0 then
   return nil,"正在过关或有人进入出口，暂不锁定"
  end
  local targets={}
  for id,z in pairs(zones(c)) do
   if z.a.IsFromHub==false and overlap(z.b)==true then
    for _,r in ipairs(list) do
     if valid(r.pawn) and z.a:IsOverlappingActor(r.pawn)~=false then
      return nil,"有人已在出口内，暂不锁定"
     end
    end
    targets[id]=z
   end
  end
  if not next(targets) then return nil,"未找到可锁定的常规出口" end
  return targets
 end
 local function start(c,now)
  if hold then return false,"正在恢复旧出口，请稍后重试" end
  local current=room()
  if not current or current.key~=c.key then return false,"当前房间状态已变化" end
  local targets,why=checkTargets(current,roster(current))
  if not targets then return false,why end
  local h={world=fingerprint(current),key=current.key,boxes={},untilTime=now+120,heartbeat=now,epoch=LevelGuard.epoch}
  hold=h
  watchdog(h)
  local count=0
  for id,z in pairs(targets) do
   local fresh=room()
   if not fresh or hold~=h or h.releasing or not S.opts.lock or fresh.key~=h.key
     or fingerprint(fresh)~=h.world or not story(fresh) or fresh.gm.PlayersInZone~=0 then error("exit state changed") end
   local b=z.b
   if not sensor(fresh,z.a,b,id) or overlap(b)~=true then error("exit sensor changed") end
   h.boxes[id]=z.a:GetFullName():match("^[^ ]+ (.+)$") or true
   h.busy=true
   local ok=pcall(setOverlap,b,false)
   h.busy=false
   if not active(h) then return false end
   fresh=room()
   if not ok or not active(h) or h.releasing or not fresh or fresh.key~=h.key or fingerprint(fresh)~=h.world
      or not story(fresh) or not sensor(fresh,z.a,b,id) or overlap(b)~=false then error("exit did not lock") end
   count=count+1
  end
  return true,"已锁 "..count.." 个常规出口 · 120 秒后放行"
 end
 function LevelGuard.update(c,name,now)
  if name=="level" then
   monitor=nil
   notice("op",S.opts.level and "切图监测已开启" or "切图监测已关闭")
  elseif name=="lock" then
   if LevelGuard.stalled() then S.opts.lock=false LevelGuard.retry() return end
   if not S.opts.lock then release("常规出口已放行") return end
   if hold and not hold.releasing then return end
   local generation=LevelGuard.epoch
   local ok,started,msg=pcall(start,c,now)
   if generation~=LevelGuard.epoch then return end
   if not ok or not started then
    release()
    if generation==LevelGuard.epoch then
     notice("level",hold and "出口感应恢复中，暂时无法锁定" or (ok and msg or "出口状态无法核实，未启用锁定"))
    end
   else
    S.redraw=true notice("op",msg)
   end
  end
 end
 function LevelGuard.remaining(now)
  return hold and not hold.releasing and math.max(0,math.ceil(hold.untilTime-now)) or 0
 end
 local function maintain(c,list,now,h)
  if fingerprint(c)~=h.world then invalidate(h) return end
  if h.stalled then return end
  if h.releasing or not S.opts.lock then release() return end
  if c.key~=h.key or not story(c) or not together(c,list) or #list~=#c.gs.PlayerArray then release("房间或存活成员变化，已放行") return end
  if now>=h.untilTime then release("出口锁已到期，已放行") return end
  if h.shown~=math.ceil(h.untilTime-now) then h.shown=math.ceil(h.untilTime-now) S.redraw=true end
  h.heartbeat=now
  if now<(h.nextScan or 0) then return end
  h.nextScan=now+1.5
  local all=zones(c)
  for id in pairs(h.boxes) do
   if not all[id] or overlap(all[id].b)~=false then release("出口状态变化，已解除锁定") return end
  end
 end
 -- A post-event notice is evidence of a request, never proof of a player
 -- offence. Custom sequences, portal travel and map restarts need no rollback.
 local function observed(ctx,map,hub)
  local m=monitor
  if not m or not S.opts.level then return end
  local c=room()
  if not c or c.key~=m.key or not story(c) or not same(ctx:get(),c.gm) or hub:get()~=false then return end
  local t=os.clock()
  local dest=read(map:get())
  if dest=="" or dest=="None" or dest==c.map then return end
  local msg
  if hold and not hold.releasing and hold.key==c.key then
   msg="锁定期间收到切图请求，可能是特殊出口"
  elseif m.last and t-m.at<2 and m.last~=dest then
   msg="短时收到不同切图目标，请核实"
  end
  m.last,m.at=dest,t
  if msg and t>=(m.warn or 0) then
   m.warn=t+8
   notice("level",msg)
  end
 end
 local function bind()
  local obj=StaticFindObject(LOAD)
  if not valid(obj) then return end
  local address=obj:GetAddress()
  if hookAddress==address then return end
  RegisterHook(LOAD,function(...)
   if hookAddress==address then pcall(observed,...) end
  end)
  hookAddress=address
 end
 local function watchLevel(c,list,now)
  if not S.opts.level or not story(c) then monitor=nil return end
  if #list<2 then monitor=nil return end
  if not monitor or monitor.key~=c.key then monitor={key=c.key,bind=0} end
  local m=monitor
  if now>=m.bind then m.bind=now+6 pcall(bind) end
  local n=c.gm.PlayersInZone
  if type(n)~="number" or c.world.OwningGameInstance.IsLoading==true then m.since=nil return end
  local max=math.max(#list,#c.gs.PlayerArray)
  local ok,npc=pcall(function()return #c.gm.PlayerControllers end)
  if ok and npc>max then max=npc end
  if n<0 or n>max then
   m.since=m.since or now
   if now-m.since>=2 and now>=(m.warn or 0) then
    m.warn=now+20
    notice("level","出口人数与房间不符，请核实过关进度")
   end
  else m.since=nil end
 end
 function LevelGuard.pending()
  return hold~=nil and hold.releasing==true
 end
 function LevelGuard.tick(c,list,now)
  LevelGuard.skip=false
  local generation=LevelGuard.epoch
  if hold then
   local ok=pcall(maintain,c,list,now,hold)
   if generation==LevelGuard.epoch and not ok then release("出口检测异常，已解除锁定") end
  elseif S.opts.lock then S.opts.lock=false S.redraw=true end
  if generation~=LevelGuard.epoch or LevelGuard.skip then return end
  if c then pcall(watchLevel,c,list,now) else monitor=nil end
 end
 function LevelGuard.reset(travel)
  monitor=nil
  S.opts.lock=false
  if not travel then release() return end
  LevelGuard.epoch=LevelGuard.epoch+1
  LevelGuard.skip=true
  if not hold then return end
  -- A controller reconnect can masquerade as travel. Retain the obligations
  -- without actor references, but never use the previous lease or its timers.
  local old=hold
  hold={epoch=LevelGuard.epoch,world=old.world,key=old.key,boxes=old.boxes,releasing=true,
        stalled=old.stalled,attempt=old.attempt,retryAt=old.retryAt,warned=old.warned}
  pcall(watchdog,hold)
 end
end



-- Original UE4 implementation based on the elastic-tabs, elastic-switch and
-- morph-pill interactions from DawnUI. No browser or remote assets required.
-- Required Notice: Copyright 2026 清晨方白晓 (Fang Baixiao in the morning)
-- DawnUI reference https://github.com/csuyincs-creator/dawnui/blob/main/LICENSE.md
-- https://polyformproject.org/licenses/noncommercial/1.0.0/
local U={}
local W,D=960,548
local function color(n,a)
 local function chan(x)return ((x&255)/255)^4.45 end
 return {R=chan(n>>16),G=chan(n>>8),B=chan(n),A=a or 1}
end
local C={
 veil=color(0x09090a,.21),shadow=color(0x000000,.24),bg=color(0x171719),
 edge=color(0x404043),raised=color(0x36363a),plate=color(0x313136),
 text=color(0xf4f4f5),sub=color(0xb8b8bb),dim=color(0xa2a2aa),soft=color(0x7e7e86),
 line=color(0x323234),glow=color(0xe9e9eb),deep=color(0x060607),red=color(0xff9488),
 hover=color(0x424246),danger=color(0x572422),gold=color(0xffbc8c),alert=color(0xff815e)
}
local MASK={ball="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA86400000268494441546843DD9B2D5443310C859148E4241289444E2291482412393987444E4E229148241289442291B81BCE1DB783658FC7DEEFDA7CE7CCAC7B7D4DD3A6499A1D1C0C80991D9AD9D4CCE6FC00580278729F656AD76F8F7C3F5961661300D7001EAC2512FCC6CC4E7CFF7BC3CC2E003CFBC17605C02B85F5EF1B0D00679C713FB0BEA1A09C44FFFEC130B36300F77E2043A3C93CF5E3E9152DC70FFFF231196CD9CADA65812CF0A11F632B68BEBB58C6A190619BF8F13642C2BDF8CE7301C01B6D821FF7CEE4A8398F14D07CB902B8F59DE50A15E1C75F0BADA5EFA400665E8E4AE82601F8F44F970080732FCF1625ECBBBFE07EF4F26C40F7CB3F541AB58E40CE47C2AE0078AFB4AA851A964A2AB518417B892D2DD21BF03F0AC0F4B78033DF5A3A00EED6028E11B88E0DFDD4A4BD23DF1888536AEFD27F1B885956816CDF005850830BDF1085559451B2EFF91F8CFA2960EF39CD5C58595285FD61A180746BC212CA07F5507914F0D137446115002B891A122A2FFA41BFA406AF7D4320E65163C1C4774CA83BB850E816EC3BAA2F298BBD2BBCC35C07BC2A0288C6D55A4069318C47A3CCFC66D546A465BAB13C13DC9011B428ED555F8CAA46A56836B2695594EC7CD76A2F51720ABF32655F05D5EC1FCE9D9563DD849292C1F2C49A15F3A9C222FB74865CB2769516BACEDE6B65531D322A3F972C6D60FA3B474D6AE2BB0997D072CD26BDA83DD76F4DA93C9DBD67C165FC9A199426A8AA7774974EFB6DEEC73308AAC9662DF6280648E772BD873204AAD3BE1BAA7048F726ED8E803E9111BA6498D245AB9C280AA544D8F81ADB1596546909A7BF106C1D33FC2EB52B75491F78BBBEA5235F12271F6800D2A8850000000049454E44AE426082",
pill="89504E470D0A1A0A0000000D494844520000008C0000002C0806000000B7DC50D0000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000023649444154785EEDDC2D70D5401486E14A6425B21289ACAC445622914824F23A2412595989AC442291486425B2EE3BCC174E3AC999E4E6870E7093F799A96936C99DD9339BDDB33F67677F28229E4B7A1B1107493792BEF82FF04FB5F520E936EBE65D445CD4FAFB2BFC62FF0002E3F448FA1611EF23E245ADD72797ADC9A7FA23709AB2F579FA562722CE257D90F4505F8AD327E9A31B835AEFABB8E992F4BDBE04DB22E95ED265ADFF4524BD92F4B33E1CDB945F9037350E66F18DF581D88D438D87A3DCB2D427605F9C2AA9713128FB2C7C86762E3F4F57353E7A7234F4A3DE8C7DCA86637CD89DC32BE091A4CF354E1A999423CF82212F6BBCB875B9A9A5009374D70B1677746B21A0CB23E76EC01C6A01A0CB5FA0C78091F4B51600BA3C75D0B62E17F52230E2CAAD8B17D600939C7671C0B0BE05B334A3252766EA05608857EBD1E1C56C4DC797B9232CE180B9AFFF04C63860BC8A1C98E4D96B07CC5DBD000CF1DA6E261D319BF7A139D3EB4D4DC024E7ECDCC25CD60BC01049AFDBC94786D6382A17D73D6B0386A59938AAB754D3B390B50050F437B831458031B955FAF7E7A8E585BEB52090AE7BC1D262E61A5533433D26773DB2D5045D93BB1FAFEB1DD827AFC6ACF13188EC2F9AACEE12CC31ED574E48F7474573F898B2FA306C5B3614CB83A5E5F9033AC2FB30BBCF32C5391A127BDB958BE88E8F86D6F0088A0312B723279DD79D69B7845FE2241F9FAAD3E44E6D9EDEBEBEAFB2865F987D9CDB3CA69C6512FF993C4ED575E32CBE0FBA3CAFF5B8C42FA416063F948C67F80000000049454E44AE426082",
rail="89504E470D0A1A0A0000000D4948445200000062000000300806000000EAE3AFF2000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000024349444154785EEDDCAD570241140570A3D14834128D46A2D13FC148241A6944A2D16824128D4623D16834DAEEF3DCF5E181C787BBECCE0CE2FD9D63DA0561DECEBCF9E4ECAC2366D6073032B331800700CFFCB313B1FC3E001EF91DCDECDECCAE62391401E01AC014C0227EF0FF02C03B1F3C33BB8DE5931CFF2980B7F8A1FE3B0FCA289657E7CC6C00E0257E0059E72D44F735C4CCCEBD6D940600CCCDEC2296E741F846AA0587F3DAD18FE5DA087B05CA05ED01F8007013CBB7160FC2477C5369A559DE30B39E6A42F7007CD61E7B7862564E48845D5C33BB8CE5BE41BDA3F400BCF2818F65FF830925BE48D2D83BF0F3484906DE446DD60A66F478B324771F83C004CD084946DE8BEAAD0662106F926CEE7E02E1D3B85200E7A35603A1C15B21DE3C9D575319F1A26477CB4070C94F0A626A60B3348D17242F003306E2295E90BC38B7C7409CCC4E8BBF8A9D25F5988E0403A111F5116020B4F650182B0303318B17242FCE7A6B7AE30854D31CBE8F530AE2AAA856E58E0080E1722D82134F52CEF766028DAECBA946D54B5C9C88374836E3D540707FAB9AA732D6F7C50298C43B24AD6AD635D20682BC36360EACF233709201D78162F9AFD1DC537ABECB7E7B6D58629F564D543ADE240D62B96FE567E5D48B4AA01A4537C117C43791767ECD0BBB287977A7DAA9D10627057584AB9DC6CDD12E3AD478187F80EB25E6BA7C1A64A2245E8F2FB8EDEFA2B6E1071DB5296D075F7AFEFD8C5C57F8CFB85D53A78CAAC25FF8C3D9EE607B5B5E4B867C1AFCA7744EF6D76A982BFD3BCEBD57D949E17F01568F372359A3D69B0000000049454E44AE426082",
dock="89504E470D0A1A0A0000000D49484452000001920000003A08060000009ABADFCD000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000033649444154785EEDDD2D705B471000E0C0C04043C3C0C042C3C2C040C3C0C042B3C0C0C2C0C2C0C2C0C2C0C2C0C2C2B2DDCE6A564AB3FED1936C35B6F47D33227A92DE13B99DBDBDDB7BF6EC4032F32C227ECECCAB7A45C4C788F85CAF04E020D6E36C44FCB61E7F33F375669ECF71FA51AA078D88B78205C0E313115F3AB0BC9CE3F70F979997FD80003C0111F16766FE92992FE698FEBFAA742922BECE0704E0698888BF22E25D663E9F63FC4165E6850C04E07874527039C7FB075711AB8AE6F30100380E5DE33ECC7457AFC2FA63DE1480E3D2D9C9C316E433F3955A08C0E98888BF6B0BC78C077BE982FA3FF326009C84FBD54D3A131144004ED8DE9949D7444C67019CB89AE6DAB966D2ABB314D60158E9C462F96AAEEED102001BBD3478FBC6C56EEE0500D7D42EF81937AEB1631D80DB544B953BB312D90800DB44C487193F56BAC05E9106006ED5DB42CE661CA929ADEAFE08005BDD9895746F7A00D8AAB3926FB592DA68323F04005BBCFE6F20A953B20060B13A56641348EC62076057D53A659D8D9CCF8B00B0D0450592CBF92E002C745581E46ABE0B004BACEA2411F1EBBC00004B44C4EF15483ECD0B00B044F567B4620B80BD556BAD0A244E4104606F1548346A04606FCE1F01606FAB4D8955719F170060896AF85B81E4E3BC00004BD439EE362402B0B7F586C4B7F302002C1111EF2B90FC342F00C01211F166DD46DE5E120076D2A724BE580712FDB600D8C9AACFD65AF5939F1F0080BB548D7D13483A2BB1C31D805D9CCF40F2617E02006E520D7FBF0B222533CFBA70020077AA15BF338EACC84A00D8A6CEB19AF163A3B312B51200EEF26AC68FEF44C4BBF90D0028357335E3C63599F9BCBA39CE2F0370DA7AC6EA6CC68D1BD592AEEA313F7F0480D3548BB16E2DB0DFA636295AC50540D9F4D4DA95CEC000AC3AFCDE47FDC0FC51004EC3EABC9187509989692E80D372EF4C64EA9A89023CC091EBC2FA7E35916D7A35D7977953008E432DF1DD7975D6AEEA10934A774C75011C97AA872CDE27F210BA9D4ADD148027AC0EA8DADAF6E490EAE6FD10003C215DAAB898E3FA0FD3194AADEEFA341F1680C7A1CE11E99E8A2FE738FEA874BFAE375D4BF9DCAFAFF30F0170185D345F8FBF7544C8E5A1EA1FFF0267598B7CF6EA4E5C0000000049454E44AE426082",
tile="89504E470D0A1A0A0000000D49484452000000B80000003608060000007489536F000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000018549444154785EEDDD2152C3501485E1CA4A649780AC6409489650C91290754896C01290C8CA4A24128944E2CE616E493AE432F5C999FF9BA9699AA8BF6FDE8BB9ABD505B6AF6DEF251DEA636046C62E253DD9DEF67E2FB27D25E9B93F10983349AFB637BDE70949B7923EFBCDC01248FAB2BDEB5D9F54DCFD06608924DD4FE21EB625ACDC8820E9BBCE907F576FF6DC8822E938AEDEDB7E1108B1ABD5FBB17F0B2490F452811FFB0520419D2B2BF08F7E0148517B70201681231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81231A81235A8D30613E266255E06FFD4B20418DF666082C62493A30A31EC9F675C85CB34D419AE16CB9398FF31E06D80329EE4E718F6C3FF45F004B54E7CA49DC23E6D663E9869726EBDEF699A41B49EFFD4660CEEA95E0BF6DC925F50FA82D8BA4637F103027F58264D879FC1E289B1F72B396B933A545850000000049454E44AE426082",
note="89504E470D0A1A0A0000000D49484452000000F4000000780806000000C55DDF5D000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA864000002F949444154785EEDDB2D7314411486D1C84824121919198944F21390C8C8C83824128944229148243212898C8CBB97EAD40295CB479182849DB7CEA98A99EECCAE79B6677B660F0E6EA9BB8FAAEAB4AA5E56D5FBF5D7C05FFBDA5355BDEAEEB3EE3E9EFDFD13DDFD7017F0A7F92680BB53559FABEA75773F9A5DDE5A771FAE4F8AAABA9C2F04DC9FAABAAAAA17DDFD6076FA47D62742555DCC1303FFCF6EC53E99BDFE56773FB62AC37EDAADD6CF67B73FB5629E2700F6CFDA9C9EFDDEB0BBCCB632C34654D593D9F1B5B501E63B336CCB6E01FE7107BCBBCFE76460FF55D5DB19F3BACF7C3527029BF1FD2194F5D0C81C05B6E3C62ABDEE6DCD09C0E63C58319FCCA3C0263DB3190621AE2FBBABEACD1C00B6A7AA3EAEA0FDFC1102ACBDB015B49F444288F51D1A082168082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268082268087250559FE741609B56D01FE641607BAAEA7205FD760E00DB5355172BE8977300D89EAA7AB7827E3207804D3A5BBBDC875575354780CD7974B054D59B39026C47557DBC8E79E9EEE33901D894A7DF82B64AC376DD589DBFEAEE87EB3ED69C0CECBDC7B3E76B6BD99E3381BD76363BBEA1BBCFE77F00FB673D1436FBFD290F9BC07EDB3DE17938DBFDA5EE7EE6FE34ECA5F3D9EB1FA9AA93AA7A3FCF06DCBFB59BBD9EEC9C9DDEDADA2C5B279B2F00DCBDAAFAB4AE9867977FADBB8FAAEA74ADDA6E71C1DD586DEDAE8CD706F5F1ECF077BE00F3346C7FA4FCF42E0000000049454E44AE426082",
digit="89504E470D0A1A0A0000000D49484452000000300000003C080600000020C039FC000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000014D494441546843ED9AA152425110868946A28F40241A8D3E82D14730126D461EC168341A8D44A3916834DABEDFD9EBB9CCB0823004F6ECCC7E33140E1CF6BB67F7DEC03F99FC83A439F008BCD94B6762FC3D6009DCF8BA0E226906ACFCC651001FC095AF73279216C0B7DFA407AC1B245DF89A379CB34D4EC54E43D2D4D73E5C79FFE15E019E7CF1D6F35DB6CD3E36C36D3DD5D3C01E0BF039CC83A46BBF98883B1BDCA57F370BC04B8A3BCF3E80B509ACFD42266C06525302D194403425104D09445302D194403425104D09445302D194403425104D09445302D194403425104D09445302D1944034F905DA5FF669318174398911BBF826F0EC17B260290313B8F50B8958D8104F33CE41CB37CD86CC50D25378D84A6D659A05E0FD4FF84FD26586566AAD33DF2A7EA449BCFA2FF5C2D1F9518B72015F7E83480E66463DED34EE231F74D6EBADF0DFBBCD0E7E0001C87E22A5868F330000000049454E44AE426082",
people="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000044F494441546843ED9A2F70543110C62B91C84A642512894456565656224FD6212B2B2B9148E4492412894422EB36CC77F7BD9BBC2F9BBFEFDE5198FBCD743A6D77734976B3BBD9F4E2E2CC9933675E3A21843766F6D1CC1ECD6C1B7D3D8510362184B7AAF34F1042B836B36FA10133FB894D0821BCD27162F0F710C2BD997DC1F710C27B95591D5AECBB2EA2052EF49D8E39012F70747E71B1AF55FEE86047CDECB74EA207337B36B33B1D1B98D957959FE042D7737733FBA01F3AC13377870D88BE6EE16A5890CA938D7E067572F2D3E6DCA8DE62E89689E5B8E3C55D0D215C32E0785C3BF253D0FA5C586CB2398BF0CE1C26A172251894669BC4055CAAEC0437E721D68938CE2231311DB97771133CC333AB60012AA778AECB9FAF54B61BB51ECE95CAF4C0DC188F57B4E204A2AFE3018BE682C95CC50392E299AB815CC7881873AB721E0830A207C6ADC8FC73004145654670ACD86C09C7A33EA94C338864F160AD3B5D035E100F6A663F5426875A11D594CA34A3A558A90AE98125593CEEB3CAE4C0791DD54D4069150F861CA532A3E839D4BF9788F57A7567A8BF2F0D3031326ED72497E8CE60551F93541E23C013E241E1292A93034577AC0B54A619AD225072A9CC08085632EE56657238BACD9B93C0A2391E0CE766F1B5C5B93534975DAABB284D30296BF5502DAD4A78A55FEBD94652774AB66591DD71535C59860665F13C8BCC08642AE701CF7174C7DD7382939A85F491CB2727A8511954DB12F424756B7094C223A91E005CB7F5F2C95B84E6D42677C7453BA3FBA8B28BC061D60F01B40A22DBEC46408BDD64761E7AD9BA963787BB82EEB6D6C01AC26B0A2919379CC189CF26C8A3A0793781D6AC5EAF8661FB6F989C6BE5AC15C380B7384D55418069D9ED185816E749C79AC08D42752658F47705B5A3C0BC840611CE44022686B3DB9256184C763917519A16FD3BCDDF33FF0B3C8B08E74FF2F0B2FBA28BEDDC4CA3E68B85495B5B195558E221302167362D764A1DDCB0EAE3CD2268A96CA4EB8141A43A614D1DAD7A5D3052363D93F5C29A365B4F16A2F36EA12ADF051B431BBD9EC4B01EDD85733ECE1C1E5FF8337EFFE0D592317CBB48ACC2335EFAFCA4226AA250BDEFE019ECCA4FF404E4C4E41107D0FD93A6165B14D8A89C1E4AC3F6EAA6B438EE7432891EA2092796A1A5DDF14B0BCD6D8E8BB738FA7CB6CC1A81164D8256AD98CEDD2B4B9B73C02BA49B1407A1B72429A7D6CACF7959512FD3EFE8F3EF41BCC2BD7699E622BD8755BFB5A966E76257B19CC2C9EA3301524835423A7AF0B8B99E3E86906C7E5A032F25B4E4BACCDCEF67427A53EF69C41E136D8BB4BE3A399D3F44DABD1519953464FB7EBC3274559D4B35DF720DFAA8BAD7D37F0F81A00E704A1C6F725B1C8AA3B7EFD8696A681D702DB4F3DDFAC099D5D33CD472B0D744FF2F00E749653C9C87D1BD273A61B6DA3F591B3D87FAF71C5AC64DBF3C4420E6C26AEE599BF83CB5BE5D0059CBDE45792D42118B107DFAD69C03DD0D73C242B375A9125DF14ED33F3DB3327F00316FFA80E13512E40000000049454E44AE426082",
eye="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA864000003C4494441546843ED992F6C544110C62B91C84A6425125959892CAEB2B2B2B2AE86A42121A9ACAC24C15422110824B2820424027182DC37E46BBE3BF6CD9BDDB77BF7AE40B2BFE444EF6667FFCD7C3BBBDDDBEB743A9D4EA7D3D906337B6E6687E907C00B6FF75FA0C99C037807E0874D006001E083995D0038F2FEFE09CCEC990678EF27D00A80EF00AEB950BE9F478783D0EAEF04009FCDECA5EF77E798D9BE56B90A2E42E6B3F0B611B27D9C9C35B393A98101B8057056332845C1A9DA147316C0A56F3F1B66F604C08DEF7405C3890335B3A7BE6D2DEAE318C09DF7BF02C047E6BC6FBB15667600E08BEF8CE8FBD9F34447092733823B3D9BE22A8446A1A34E4EBDFDDC70F1A8AC41FF3C5EB69B6461725CD9036FBF2B18F651D86E35C9C2E4AE982BDE3E8706C7BCBA4AD4F35AF9DA944B2C2082F1B44F52C74074685F78DB1252DCD122A548B85A16EC24F04155AF2B0CA4645172574F2E17523924547503CC4F921B32ADE0D151C0F0F2762536A96E34C06D7792FDE67DE41A79BB12CA2DEF838A7B29453C52DD1A29E3B5F757423E3D71A429EF069D566FBB908F4195A355DD0F6C19C6B7A9ADA80E55E253219B8FBE33A9D364A995E2774F0B369ADC0AE53B0BEAB44DD32E6AA10682480D19180178951AC8A8B9EE0BF2370E9704866DDA8013F63653781FF2F3666D00E05BFAE372B9FC5A4CD60CC16E4C9E4FDC61D766E16D6A582E97EF9D9F5FE98F3FDD8F9F06AD2BF1F56A4D887321D336C4DBD400E075EA0300D21FDFA63FCAE078E0A1023E53381F67DEC6C345706DEEBDCD14BA0C7871FBB3499964A740542B28F1A5947C1643DDE72D17C9DB4CE1CFDD50DCFC4ACAB0A9B38C8FAC5865CEDDA61B0A85CCFBA05F6FF740E619E2DCDB95F0E712D177872B1B15F25E7169C71C2EEE784A463DEFBCDD1A9D29A38B6D8D1AAE880A865A6A446985F26E50C8EBEFF20D85069986E3EA200317C4FBA8200EAB008D31BAEDACA3A488EAC501ADF72EEDE4285C3D8C98C69DCB4DAE2995468A4824C54DEF2F2AB0F9CABD1E948A6F5E7CCF1A738EB93B9A5CAB18AEC928141D36DDEAE7404F8BA3E74A9DBD9B8FA530C9F99FEF020AB70E8EE1C6DB6F4414AE4479C93B595341508B1E8F43B16ABD754CA277CA50FE3508EE74F66A548B6A53BEE58C8E2BA230AD56DC266ADE5A144E3C80AB7755A5228F16BEB6853B4654FAEDFEB9522B1CEE660A154F13E6EEF299E258FF005DFDCDA7C4E8816B4012219B8B492B0A250E72A46C73A11CA7626F1DFA1BA3039D6210E6CC26E8AC9B25A767450731F36870F5AA41FF9DBA69A996FE3ACA371E310F39E73FAA64EAEAC74EA7D3E9743A1DCF6F164C8DEB02B5C47E0000000049454E44AE426082",
shield="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000040A494441546843ED9A2D70D54014852B91482412894422914864251289ACABAC405456760683ACAC44222B514C656587197A96399D9337FB4EEE26BB2FC96B0AFD5CFBEE6EF6EEDEBFBDC9C1C1134F8C92527A96523A04F00DC025808F29A5E72EF7E800F006C029809B1400E01CC03B1FB76A524A2F007C0270E50A9500700DE038A5F4D2E75B0D003EF0447CF1AD00F84E73A659FB33F64E4AE91580139E802FD401F033A57444FFAB395D00B700CE68E6FEDC456170D022B9D383648BECF99936A7E89F39DA9CCF347F9F6736B8482DF6D617E050F9964829F3BEF079222847799F6327E8F4322BEEE0200A14273C199FA7169E104FAAF27937B4809D9EA74858BBA30CF5F3EC6886524CADC5FC4829BDF6398A8C29C720C154B0A84F88AC4818F4799EBA8F2D12994867127B8F6A197419E6CB52D476F922AEA04EEBE1F35206835EBE46E232455CC1B55618B6C6270537FC0F0A32ECE6FC730A5EDAD8BD29A81CCC687D3696DB6C8DEB57506960E31EB42497C9D95EE23405DFBACCDCA888F7F474ED721D2A2373D9A6444FF3C879EF327322E5DCEFB9E86397ED0814BC7299222A62730E5D662E584044A52137D965736855267FE932457883C807B3C27799B9282877E1728E57326C68B94C119566F9E0A2A94C217085FB93A8290BD5D6C8C70D9EF816AD8315FD78B5E182AB02929A4C5BC80F6B2FC9BC50E763EB0FA1F5F8FD24F87097C9095CE03E0AD62A478239EADD8809361F3914AE497457E3EDDEE5885B8764A95C53AEE5A6DB346D913EB8491777D74FBC438BD8F8131711C8B0E93458B144049DB9B6D6459097067D4B4DA95E874CF3B0FCE2EF5B9BA6BF9B95E366FB3C2E338A377119595DC6E162BD1A21777777BF00FCCEFFA79662AF9D5803BB0A36D760491712A48A539789D069F9E9F798D2A80AD676EE32A3B85F8D059A1C55271E04722655461ED46AACAB8716E93ED36452EA933A472ED70283894FD81A813704F9ADD914007C01F00700524A5FFDF756BC4068AA419DC04C79A2A365D49204416C92B97342EF41D6570C33E3458236BC989FAB084C8293B625D5195074DEDAEC5D5CA64761E2DDED7E47827830DF46BB698869B6DF805F6EC5A468DCC3FB34532A9116BC11A567B30E9D37D8E9419E17175532524ECF5DE6055064AA4B2939A05C780D9B8D9292CDF7B101F4FE3E526EB0B3301B9192442965926FE80307BF8BEE4FB98E0125590837876FF546C3EF6CF6AE5C875E2D47BBCD8B6F751AD1FBF89E4992A666D212E892EBED837B945A8A37F6EE458B8F237A653E7BF0DA095DAD7A3DCE0E29B1F960411F16F073915E8B83686316FFC0A19992C91229C3561F65BC80CF79B062BE0A85F85E3B7E0C7D1DB54C025F0275D142DFCC91AF0D368A578DBE1DED99A42A20E6CD69F7B935A01CC70F78EEFD5301697D41642A8A9E8FFFC4D6C45F635AA22015C13F940000000049454E44AE426082",
clock="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000042C494441546843ED9A2D70153114852B2B91486425B2B2125989AC44222B71C8CA4A6425B21289ACAC442211CC50C1CC09733A67B7D9F3926C92DD7DAF33F49B79E26D929B9F9BDC7B73778F8E5E78E1FF2484F026847006E06308E113801B00DFF4BBE1333DFFC0BADEFE5912423809215C02B80B8D00B8077005E09DCB3D3821840B003F7CD0BD00F829CD1F7B5F7B258470DEA3AD5A569D6808E135802F3A1F6FBD3C86678667C907E400F80EE0B3CEDB39CFE4F08BCEE657000FDE3686DB776E4CB3B0A348E09D970FB023AEEC74084F48CE0517CCDB96E0D9D319FCE532091701C07B6F578D0BF472C20E72ABAD899D789B564208AFA8F5423F57DEA60A179428BFF43A445BF5CCEB2F4547E6DAFB23006E9BCFA50B89CBA8392F275CE9B8DE16E4760D27EF758BB880E1398053EF60F1796844E77EC70DD15079DD2CDE58CFB84D268235B9536F3F478B954EA1B3999A645D60E00DF94C7B7D42AFE66AAD74091A31B7B2FA3F6FB1E346E238B135FB2C5842BE97D7428DB9ACAA7179233E8BA3146AD3DBB43095DE3F41E2165D8A2807EC7103A2678C5818715C78FD5652F27BD1EE9A041B3C025E6F425CB9855AA3E1EDBCBC152DBC93D7A2D76CA1C668781B2F6F455A648C1A73E9F54600FCB1CAD570BBB83CC7DB78790FBA2C8F30B8F73A23543980BF71831A68A6D991CB73BC9D97F740F7E072AB5CC616F828BCBC176A2D965BB3D89B100F8278792F0997D116A3AE453C08E2E5BDB8E35FEAAFBB890741BCBC1725BA468A163D0A88F96B0EA84BC483205EDE0BDD452C9746CFEB8C706251C5FC4A74100F62905F7D1398C103702F1F4938CEC529880100BF4DF623CA08CC4642255A2638B91EADB5C2447E16B1FC18857CF950AB80C979F0F211CF81ACED53749F1BEF858E2ED357BCDC7ADB1CEEEC7929F63A23099FB249CE4579D189838ED196E35866134B7A0712B7CDDB0E4F2ECD5E4116A2CCF84E1A624057A2E2F9540E366E93F783740D56F9DEEB6C81CE6732995CDC7266F945FE46914953ACEA0F73F0DC2995EFFD176F2A6E41E734BEB322FB8EEDE284AF8C4ED6D025765C51DB8FE8E548DC882B3A7BD80F815B642AC7EB244938FCC53999B5E156B4317282757E3BE12E38E167A5C584F6F2EEC171E72901F3B9C73DE1674F9C7BBD226E6C48F516D890CCEB847AED0DA4B256F25587C9793C8D291501F5BDBECBBC596207D5B1E29A78ACACF12C0B27DDE0482835DB15F9F720CDA526970FCB5A487D70A008A26F6B34A0D766A9FEB9C8EBEC2475B2B3F7E7228DA5E8D6B1138C6B7157BB8C3FA26DB26359C99AE907A237BA3BEF268934B7EEE46252677240DFA1754F541AE3CD3E89B6EA3ADBB284EE713B1F060C289DCF8116BF9751DC4B59CCE2F9AD60C2BE837E0EAE987E48A189377DFAA5FA9B1BB32C3A2F4D13AD81C6A5F77B804D5050709DB27AB548C334646D71E5BED1F6651AE236B725E562860F64F9C1DEE1B6E10B2F1C8E7F26357F2996ADACA80000000049454E44AE426082",
lock="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA86400000245494441546843ED9A216F1B411085030B03FB130A03030B0B0303030B0303C30A030B0B0B03C312185818585405458545F7A61A69BD5A3FD9B1D7F3F63291EE930CEC1B7D7A7BB7BB37B6EFE86861E155CCECB3995D03F809E0A1BCEECA67E75CFF2E30B30F6500BF6D0700FE02B831B363F6A404C02980271EC82E003C03F8C2BE5498D905807F1CBE936BF6A6C007C7491D1F70597FE7653DFAEB0CC0779F9E5C5FC835489F969CD0F181ED5A5B6676B5E5AA5F70ED9BE01BCAA63507E02BD76EC3CC4EF86A96F71FB97676007C6B8315BACFFE96413E70DDACF819E6E9E56B8BEBF665D33AF6E9CF75B3E19B018579F629CB753D007824E72DD7CC461950CB15D7F4E23B2C399D5737AA21F89A691394A92AD914366C5A675C331C00976D02E5542AAD5BEBBEE19AE100F841212EB9E650789A02F8C535C399A6E9BE0DE11D0AD71C8AAFB9563C4DD31FAE190E80973684997DE29A08E4363E3E1C0EA0DA6056B09C8F0F677480D1FE9D8C0E30DA5F29EDD8DA8E9981F24DE584F376E3F73796674172FB606936386F372CCC06E7ED462E0C22CF23170691E7910B83C8F3C88541E479E4C220F23C726110791EB930883C8F4AB86AF9A22D962A4F45256C5BBE488BB59EE6F03C1595309BA7A21266F35454C26C9E8A4A98CD535109B3792A2A61364F4525F45BC3CAE1FF69F0F17D594F73789E8A4AE83F0CFB5317E5A98ABDFF1C6554792A726110791EB930883C8F5C18449E472E0C22CF23170691E7910B83C8F3B0301B9CB71B166683F376D37620D9887444955507C2F2B726DA112D2C2CCCC37F4A93CA1D381645B40000000049454E44AE426082",
cross="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA86400000185494441546843EDD9314EC4301085E12D292929292929292939022547A0A4DC9B6CC951283906250D08219437282B3FC91A39D975E28C3D92FF321959FEA4C48D77BB5EAFD7EBF57A9389C815800380570077FABD752272CDFD88C8AD7E9F5D58E818801F000F7AC6AA1104E033DACFBB9EC90EC01B17AC89D4B8B0970F11B9D0B3598D9878D1B0B02932850BBDE8D94589C8935ED90A3983DBEBD955D5409AE19825D21CC72C90D5706C4B64751CDB02D90C8E95443687632590CDE2D81A64F338B604E906C77290EE70EC1CA45B1C9B43BAC7B1147218865F005FFAB93B1C4B2113F9C4B11348DFB8B1F0CF7D6B1980BFD4E9EAAA9903E5983E5D5D750AC75C226770FBD43FE90A39878B667C22CFC145B3BE903938E606B904C79A47AEC1B166912570AC3964491C6B06B9058E55476E8963D5901638668EB4C43133640D1CDB1C292237B5706C0A2922F77A36BBF88E3ECA0CC72690E5EFE86BE0984616B9A31F3F8371A1F09996B9135F118047EE07C0B37EBF3811B9D4CF6AD6DA7E7ABD5EAFE7B27FD8AF9F68D2F122A50000000049454E44AE426082",
sheet="89504E470D0A1A0A0000000D49484452000002580000015708060000007ED83094000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA864000007B349444154785EEDDD219314471880E19348241289442291C8FC04642412898B444646229191C8482412898CC47D9D9AAB23A9EB1C70BBBC8A7B9EAA33D37DB32BDFEAE9E9BDB838D15AEBD1CCBC9899D733F3EEF85B00003F892F7D3333BFAFB55EAEB51EEF3D94586B3DB80AAA8FFB970000F8D9CDCCA799F963ADF570EFA493ADB5EE1DE536337FEF1F040070D7CCCCE799F96DAD757FEFA65B390A6D663EEC370600B8EBAE56B49EECFDF44D6BADA756AD0000BEEE6A35EBD7BDA36E74C4D57E0300006E76BCFCB7F7D435578F05AD5C01009C60669EED5D75E9D8D06ECF1500C0E9AE16A8FEFF86E15AEBD53E190080DB9999B77B5C1DE75C7DDE2702007092FF0E253D0E11DD47010038CDB555ACE32C877D02000067B97FC4D593FD2A0000677B6E733B0040E8F231E1CCBCD907000038CFCCBC3F02EBDD3E0000C0798EBDED47607DDC07000038DFB1070B008090C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C008098C0020088092C0080D8C5CC7CDA2F020070BE23B0FEDA2F0200709E99F9FB08ACB7FB000000E799990F4760BDDE07000038CFCCFC7904D6B37D000080B3BD3CDE22BC37339FF7110000CEF2F0E230336FF61100004E3333EF2FE3EAB0D67ABC4F0000E064BFFC1B5856B100007ECCB5D5AB2FD65A0F8E731BF6C90000DCCAD3BDAF2E1DCB5AFB4C0000BEEBE5DE55D7ACB55EEDFF0100C0CD8E43DBF79EBA91C3470100BEEFEA1771EEED2DF5556BADE7CEC70200F8AA577B3FDDCACC3C999977FBDD0000EEAAE36DC1E39770F66E3AD9B1F9FDB8D9FE01000077C5CC7C3C9EF0ED9DF4C3D65A8F66E6C5B1AAE5480700E06776B4CED593BCE305C0C77B177DCB3F08DB6763377DE3BC0000000049454E44AE426082",
row="89504E470D0A1A0A0000000D494844520000014C000000200806000000792F41CA000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000015B49444154785EEDDDAD521C411486E195C8C84824924B88E412904824121917198944E6122291482432321289FB4EEAC090DA6DB6D8D6CCF354ADEA99916FF5FCD49ECD668FAA3A4E7295E4AE7F05F0C96DF5EE7B559D8C5DDCABAAAE933C8F17035893243FAAEA686CE48B6557793F9E04B056491EABEA748CE5519287F16080B54BF2B7AABE6C07B3EFD901D823C9ED5B2C4F3DB30438E89BDD25C084243F373E1B0238AC5BD9C1FC332E00B02BC953DF920330413001260926C024C10498249800930413609260024C124C8049820930493001260926C024C104982498009304136052FFBD5BCFAB00E0033D99A283695224C0013D28B28379332E00B0AB5BD9C13C1B170078E7E2657264925FE30A00AFFAD1E5F65CF2AF5EFE00BCB78C213FF91FCC659779D6437EC68301D66A89E5EBADF868D969FE1E4F02589BE50BA2DD9DE53E49CE93DCF66BF4F122009F5592C77EA793E472EC62FB07D9C986C1D833B44A0000000049454E44AE426082",
option="89504E470D0A1A0A0000000D4948445200000137000000330806000000F2C44F90000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000019A49444154785EEDDAA1521C411486D191C8C8C848248F80E4112223232323E39091C8957984C8482412198944E2FE4B351928D2B50FB07DEB9CAA357B67467ED53D3DDB7644557D4AF22DC99FF12B8013F2AE4D3FAAEA7C6ED85155F53DC9D3FC30805395E4BAAACEE69EBDD8576BB7F34D002B48725F551773D8CE92DCCD1703AC24C943557D781FB7B16F05585E92C36BD82EBC63039AB9B46A03DA49F273F3A907D0CDE8DA88DBDF7900B0B2248F635B0AD08EB8012D891BD092B8012D891BD092B8012D891BD092B8012D891BD092B8012D891BD092B8012D891BD092B8012D891BD092B8012D891BD092B8012D891BD092B8012D891BD092B8012D891BD092B8012D891BD092B8012D891BD092B8012D891BD092B8012D891BD092B8012D891BD0D296E461FE136065499E46DC6EE701C0CA92DC8DB8DDCC0380958DAE8DB85DCD0380C57DD98624BFE609C08AC6ABB697B00D55F5D1C102B0BA71905055E76F71DB576F57491EE78B0156B087EDDF7674B6AFE07ECF37019CB2FDAB8FFF576CC724F99CE4308E53E787009C8224F7E3BC20C9D7B961C33360540DBBAD31A28C0000000049454E44AE426082",
emblem="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA86400000302494441546843ED98217014411045232391C8C8C8486424321289442223E39048642412898C442291486464DC6FAAA999ADBEBFFD67F676375714CCAB3A73DB3337D7FDA7FBDF9D9D0D0683C16030180CFE05CCEC1AC0677F99D95B7E7E2C667603E01EC017006FF8F949F12F670480F71CB71400AF93FDDE71DCC900F03D39D09399BDE4D81E66760EE097D8EF3C89F74A3F94D7FE4930B30B3E4CE096E37BB8BC7993C00DC5DE7000800F3166332E45FE904AA9C42CEB2D323554FC4E52EC4312E3957E11E336917D48E4980601E015AF8F0078A478958CCD4DEE0F9E29DE99F143F03A85774C5E9F701DE2EFF9A103E0EBE1CE2BE9DC9709AF0CAF65BC21F1BA8C78C7B26EEBEC26D332F3BA7865782D03E023AFCB00F0B3AE291DF791630ADB645A36F74C75E98D8CCE41332EEBDA6793A99287C22BC47B545A9D58308D1F758ECD3205F089377554555B234375C3C65EDFEADA4EF5D7CB34731B8E37017EAF92D9B76C58076EF98DC024F9DD65AAE65595856AF7D9C8E8C502F8C1CF0A53757697A999DDF1664ECD58AB2A7E98B0CF153FAFD46A2B45C4EAEC2E5395D568761B31D3C850A321DED7EC978AC3E67B379976CCF5458DEB74C6CB2265D5440E3AAEBAEFD17CEF265375F0D8D99C966CFC0BA87D0A0733B3519DC97CB73EEF289936CCF55D12AB24F8A4AA92B91E75A713F3AD12B14CA61D737D95C42FF29791CCB7765C5334DFDB64AACC75F4878C1A0319D918A9A87DA2F9DE2C5365AEB929445417CC68FD765C9ADCD5325D2A930C65C5222D2BE774E41ECDF73A993616BA24E4C11C957D62D6A49846839BCCF76A9936CCF5C1FF2419E543D3AEE9F47E4E559437E511B54AA6EA80AD7B1351F6CE599224A718044534DF4A6DB94C7BE69AE333FC008D3B3C1B310A6501A3FC8E96A9CA7EB3E409D9E0F7CECC712D9698EF12B75CA6AE710E74D6FC93EC77D9B35BDC8CCFB6668362D4D8F1FD625C4BA631AE062B594CE6FA94A87E1063944CD5179CC922F38CA742487D263D11373F77C9C63426CA3CEAB6F5E7A2FCD49AEE983A4F89FB6BCE3D180C0683C1603018FC37FC0651CBFC540AD2D3220000000049454E44AE426082",
mask="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA864000003A7494441546843ED9A2F6C154110C62B9195C8CA4A6405A21259594352892C09E2E1EA2A312495C5552291084208AA1214380869020281BA6FC8F73277D9F7DDECDEDDEBBBD78AFD254D9BBBD9BD9B9DBFBBD79D9D4AA552A9542A1D66F6B8699AAF006E9AA6F90CE0C2CCCE003C31B3072A7F1798D9A1BFD3ABA6693E02F805E01B80A72ADB03C00F2B00E01D80631D3737000E005CEAFBA400F85734026FEAA01C007E7215CDECA1CEB329CC6C17C033005FF4F9051EE93C1D5C25951E03802BBAB0CEB72EADB5DC2293E082E87C1D004E45F883991DD1D7015CA7F722007C37B3C53A569D622D3EC7DDF5C4CCDEC8BD0B9DBBC3134ACA22BD6F667BAEEC1F91EB01E0BDBB3013421817EE310B006F87ACC5FB6ED583740E1A40E4AED3FB2B04563A5219E2B17A3266B55300FC05F05BAF9718F20A5E17F938D1F062B08AE1A42949BC0C5A750A53E2DA135E4A3FD1F0622AC1412A5322B1EAA7749E29B84764AD95832E2E53F53DCF63A58331A4326331B37D262CB782BA7D0715625D75A5FAAB3E92A03E9EA8CC4615DC3655415215BCC754055D68A50F2D7604F78C510AB2174C2558F455A6C5FB469600B663FDC93684F7C1DC9EB194ECEBFD96A0F6F6EB20093A8270522DACDE4E6D4C51576CA57EB266AA5C4BD04585EF4D41AE544AB8126EB91EB75534522C45E549D48BAA4C07770AA9B0EE265A989082BEB5C3158D5731C05D3EAB98132E9C1FA574147307F763227CA9322DBE75D2E0EEA0923A2607E359C7B7783864DBB8600F7BA5321DC16A64FDBE25A7E894663D72F921C55A8267875EB744FDD9197C0809140D5D2AC25D7E9928C62A46A22DDEE0164B532EE35265EE0B7E6491BE2B17A9BFD94D09E270B4AB6D1B75EDE2794C0BDD74B2D9EF804C381DAA5C4850C8F399E98EF04D72FA8EA3B3F6B2E0CA605A74D231C2DC04075E672A93C5B3D34AFB33CABFB784D63E674FE58A64261995BEE7C473C44ACF5C6A48B2B815B5E1650BB6ABB2DB44FBE55B858FC6A24FC807946BCD4C00380FDEE754E5261134E09C94F567AB960C5AB2E57BA8DC64DC557543C9C9E9BEA3770CEBE23117F5AA8CC3F55C53F13E93F1D7C3DDA698C1FC259F374D73C3EC0CE0F5D0E2245F9B7433CB67F2DA6613DED09ECDEFF16B123F2D1FFBEFF3C8FA2D7EB2CD1068C7B078F36F3D8AEFF085DEAC722DEEAED987CF8D2F56D15B36821F2DE8F9CD6C7829C8EFF3E6C0ADC90F2C59B74DA11C8097005E8CF5026FC766FD3F8051D06DDA7FED487FBC1BE2F59E5BF9312537BADC9EAD8CF3FA5B4C42954AA552A95486F90F624758A6B27449D80000000049454E44AE426082",
exit="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA86400000292494441546843ED9A216CDC40104503030B030B0B030B030303030B0B0B0F26A06A586061606061616161A492C0C2838505D1FDA9BE3A9636FF368EE59B5DEF4A7EF4C6E3FD77BB33DFE33B3A5A5959E91E337B07E03380071B01C0BD999DEAF5CD02E01CC00F153206BF04CDD31C667602E0A72E7E0A00B69AAF29CCEC0CC01F5DF814781D808F9AB319007CD2450FF8F9BBF26DFB5EAF6D1E33BB5051C4B7EA99C677057F11007F551C7F318DED0E2F28DB5415C5722B6A6C9700F89A8A733E685C97B029AB32005F34AE5BB48977D1A4A7C2C2928A73AA544B3FF777B476C55A8E9E3D00DF34A614EE5987FBC61734333B56B7127E9311D406868B04702937F8AD3125A198F4FEBE863891DC8E92BF7A43672B9235C489D4EDB9D4335C1191DAFBDCA21D6B5C2DC2456A42F6428DA98DAEC9D7354F64A63D34E15CC244B2C14A924B8D598A1091990A5AC5BD4CE56091EA3F3931D398290C764B721503FFB9D675EC01E051AE7DAB3153C8EC84E200D8E93AF6A06B91EBE60A1C9D9116E48DAEE519EA030FD8A29CBEE997551400BF741D7B64CE606B45E634E3B4C88DC666C914860B8D598A1171D3BDB20AE42C54639620441CD1E16ECD07DD9708134778E6D20C4CAC3135091547FC695E87BCB35AC5A1848B1BC8B48AEA73D062E288996DD28CB51F99FC856A1971843E5233CF6DF87348A76A0931E206007C4FB303B8D59852648E48AC38A2AFCBBCF05429366EF3B6BE4D37FA79085E4D9F79C9DA3DF155E37C28FA2B3ACD58B710D47CFBB6A956708AA3634417C9AD7BA2B1DDA2FE741059ECCDCF12E838D145B2B2D2142C36180E457BE380BFC3BFEAFE6C7AEBB8558153E9E6BF6A1C06BFE0155FA59BD7E074353C979947AB519AFFAF9AE2C67CB3DBED1E003CA9A094E6FFABB6B2B212CE3FAC80439F50D733DB0000000049454E44AE426082",
air="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA86400000203494441546843ED982F4F034110C59148641D954824920483E42354229195B8CA7E844A64251289AC21014750954882E81B32C9DBE4FABA2DDCD1D25D323FD99D6DE775FEDE1D1C04411004C1FE0170BC582C5E00BC01B8D0F3EA716146007C9AD9A1DA548B991D25710DCED5AE5ACC6CA0EA008CD4AE5A004C3202676A572566D603F0A102C9A9DA5787990D555502C054EDABC23B2580B90A137A7AAF1A00DC349578AA027892CFC67AAF0A587B4BD17331B98E5A652D6AE764A3E9316D5FE5ACAE8EEA43BC29800CD339804B3D6C9E178D99F533A939D3D50CC09DD87884CBDE6E987E8F4DC7E9FC59C6D66BF45DECFC8F29B7AB6ADD915BB54B98D9951A0378D0681781EF963967D54E6167D57BF74589F428659CF44E79A4B60AD3DAA3A6F7276ABB17D644C06BEBC7B38DF5B8343AF83DD3BD45D2A34307D4A956E212ECBE3991DE81FB6ABF53CCEC04C073C6994EE2121B44CE7D76AAFD4EF0819C7BFC618BEF2C2E41911EB515580EBB49596FE91B7E78AB69C4C6B392FE0E233CD03B9D61AD65853974E4DB6ED985DCE84950E889DE698DAE5409D6DBF6FEC935F81694AB77C745AA7D6BD6CC288FDA9FAD544CD991D6BED7BDDAB6C617E0B43352D8AF1B4957382FC70DA13BCFA020088220F89770A8E6DEB1140557C9F6CBC7BA6DBE443ABD38DEF404511A9D7652EEA02B4FD7A5E17B32806BF53F088220088220289E2F055A3B6EDACAE9970000000049454E44AE426082",
items="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA864000002CD494441546843ED98218F144110854F229148248AF01390C873203178E449FE011289449260904804E22412790A7060C82B52497732FBAA7BAAEA6E7AB637D94F4EF57BDD759779B3D5171767CE9C5144E412C067005F44E425D74F96D2D8B510007E9C74A3BDC698936B34DA18337DA391C6007C04F09E9F2F99AED1686322F264A179387DA3B7698C99B2D12D1A63A668744463CC511ADDA3316697468FD11833A451008F01FC62A325A31B63828DFE01F09CB506003F595CD9BB31C66B14C03FD618585401F0ED98CD554A939FF87C155E6F600103E0836EC2BAD188C87D006F01FCE5332D619D81052D7413DD4C3765FDD688C83D11B902F09BCFD182F5061600F8CACF2A65D32B3D04FB6C81A623801BDEB75212F400F630B404E59361CC2AE510F1A87600F06CED13A5FB0178AD6BB9C65E8635819A3A7FD16B3DDC52934143AC4CFC4DCAFBF766F96AF09A43C7069E40CD7593B597BD1C329CB8251935BCBA007827220F1ADA03B86E880A74B3B269172F7123C958BEBD8F585BE1F55C376405BA7939449356E24692B184DBD3C3DD2CACE3BA212D28E86122890BE095F31E6B985DB27F0FD673DD9016105EE2F658266306F6E1BA212DE8E0256EA5958C19D88FEB86B460052F717BC998813DB96E480B026813ECBB968C19D894EB86B420C834BE694190697CD38220D3F8A60541A6F14D0B824CE39B160499C6372D08328D6F5A10641ADFB420C834BE2CB8EB945E615FAE67E94DFFBCCE00E03B8B94EC94CEB01FD7A3AC4DFFFA9B97D71B00BC60E1126F4AEFC13E5CF7884CFFFAC39E754D6E33A57BB007D77B6C39FD1BA2537AE45E94B55C6F11BC170D4FFF5DBC293D722FCA1AAE2FC9DC8B6E8A37A5AF252EAFE5BAD24BC6CA5DA7FF10DE94AEB41297D750AD9B8C952DA6FF14D97B51AE95676E327AF7A2C349242E33261947E1256E94CD9271145EE2F618968CA3F012B7B24B328EC24BDCDD9371149CB8474FC65194DF95A7FF1F9B89FF9090C250B6E8722D0000000049454E44AE426082",
flash="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA864000002D1494441546843ED9A2170DC30104503030F0606161616060606160616160696050616061616161616061616060696FDEDFC9B7547FD5DD9B12DE756997B3301B15696D696F6EFCA777272E4C862CCEC0CC01700DFCDECADB6778D999D03F8650E8047B5E91633DB0178189C1B50BB2E31B35300DFD4B957F306B9E7D439C27DA8B6DD01E0561D1B00F059EDBB02C04775AA84EDDAA71BCCEC4A1D0AB8D27E5D606617007E979E0078E25F79CDCCDE68DFF470D2EA089D0570595E23DA373D2AE40300DE336B916B3FB57F6A6A423E0412DD9300BEEA3DD23222E47785CD4DAD2D3D9190F39AD8DC4BFB87B23D2D91907BA5702A763FC4ECA26C4F4924E4BE0F7781AD4AC499DAA4428306F1087A1ED8EEC4EE496D525113F25A010BE09DD83EA84D1A6A423EB6A7CCEC5AECFF094069181372B52D0902D127B5393853423E06455DFB2D85119A4B5EC758C573847C8CE8C1ACA179907A8E908FC1BC53FBAF817B5EC7584CB07F42211F839544B47797C239E9188B9823E45BB076E58C3247C8B780FB3B187FD6CAA93257C85BA395878FDF66E54442BE147FE2D50420C28B63BD4FBB95D352B3C89CC35D0F46D1CA697776D35AB3888E11C1E5AF2B672A055C843FC5264B947079E9188AA7808FDA37E5B1222BF5728653672F9E02FE9708A4ADF8791C2F73BD519B014F01B5D26F27E45B104CB8BACC2AF9EDBDDAA542A360ED682278D3748E0EAF17F2AD6038970987593FEBC1D2CE6D19BDF33A4754A4F946D446AB7BB7A390876F3A159A3F6AB088BE4FB824B5C952B64683467994E142AE590AFF7F91FCB6094182B04FB15CC8B58D0E5EEA3DD2C23D2493DF57DDFEBB98A8D8BDD67BA446EB47D7430A7994DBE63B559B42433F754EF7E4705DFB7681965951F21CC9463754F6D95F8625ABFDBA403FAE285E2DAC3F6E38142C4AD5A9015FAA7D08798DE87891BCE441D5A654CE2FF73F1D51DB2E89B46EEA8B535704456EB58AEF92E1B8CF93E7D7E5DC9103F00725F209E54258D2630000000049454E44AE426082",
phase="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA864000001A5494441546843EDD9314EC3401085E11C81922350525252720C4A8E40091DB7A0A4E41894485C80322525156FD0800D938914F40B653D1BEDD7CE73FC468AE495BD5A0DC330546366C792EE253D98D9699E47245B86A4479B487ACEF38864CB980BCFF23C22D9324869922D839426D9324869922D839426D9324869922D839426D9324869922D83942659174F3E92CEF2BC09529A64DD74A4FB22E95DD245CEECDD66E5DDA549D6497A8AF945968C055C9E4724EB7C997C4DF325FDD01C6EBECEF38864676676F9B3DDEFB5ED9634B37349AF92DE245DE57944B2D1E24BB630963C1463C943F1EF25E76352FE91EAF4ED36EFB325BE20EA8DA48FBCCF96F850EED451DE69C3FC50CE57F540D24BDEA73BFEE2D84F44793933BBCBD9EEEC58EE2667BB3396EBD562CB912F46241B2DB69C235F8C4876B6E8722EDF35CF2392756676B2E8722EDF39CF239275F1AD5AD06E3997EF9EE711C9BAFC56ADF9722E15D8599A64DD745C5C4F7FD3EB3C6F829426D9E8CF83F33E91D2245B06294DB26590D2245B06294DB26590D2245B06294DB26590D2245B06F96244B265902F46243B0CC3D09D4FF27100C8EA9DBB160000000049454E44AE426082",
jump="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000014D494441546843EDD7314AC54010C6F1575A7A0C4B1B7B4B8F602378044B4B6FE3512C3D809595A5A558EC37F2201FC481DDBC24B36F6760FE6576C8F2831098C321CBB22CCBB22C5B08C04D29E5A394F209E0419F874E44AE01FCCA148002E04ECF856CC27D133743FE8447D6702C347209C742221BB8171179D40F43215BB8D94C4CE429B8D96C2CE41A1C0B83DC8263EE917B70CC2DD202C7DC212D71CC0DB2078E0D47F6C4B1614811B9EA8D6335A488DCEA59B300BCEA4B7BE05805F9AEE7CC02F0A6EEEB86631A09E04B442EF49C49C7CFE378C1F4993EEBF3567B367A00F7BC17C0933E374F442EF5B356561BFDDA7BCF52EDAF7B96BF62EF6A38161AB9846321910D5C6EF4FFDFE6AC5370B3D958C835381606B905C7DC23F7E0985BA4058EB9435AE2981B640F1C1B8EEC8963C390B9D11B5741E646BFB93D1BFD9EDC6FF4568DBA37CBB22CCBA2F6072E72B1FDFA4C74070000000049454E44AE426082",
speed="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000038B494441546843ED9A2F6C544110C62B9148241289AC44222B914824B2B20E5909AE125989445620080A5941421534C154DD37E423732F7BDF9BDDDBBD7DEFAE25EF975CD2DECDFE79BB33DFCCEEDDD1D1C2C2C2C243C4CC9E9AD90B333B037001E073F03A37B3D766F64CDBDF4B001C03780FE0D61A611B009FF8C0DAEF4131B3C7BE4BD73AE95D01706366A7EC5BC7DB2B5C6D9FCC2C00B803F0CECC1EE9D8B362664FDC9DB2F8E4186774D9B71E8FE9EB8493779B3B6D9F02E0EBDEE2D4772D3B214ED885A3C9BD3C7E2FB4BF353EE6A9B69B149FF8081FFC8CCAA96D5A71EFE0CE8642E59E33BDCB7AD08F00703587FB94C200C047B5EFC2776704634B6DA7C64362B49B7467B5DD0900AFB473676FF98AAE1FA521160A6ADB84BBC9461A70757CA9B673937B482AB2DA5613C5C0211E6E0D635DDDD51FBA5D7400BC493B72CED46E2E7CC758C3F275BC7E9F7FEBA4A8BA9BADB7C015095C936AD9BE523BE0A131B823137DFAB95737CAF3D4A688EE9EE7B9C95341842F2E2B9774FC9BC0E6BBD85CA636458201FAD4AA014E341DDBC71FB9204B3DB5E3CEABDD088A88B6AA6A38017E3EDC8042A7766B8230DABE11AC12A451FDD677A061E163D393B271EF457C6ABFE1CA21810C0F0A361791D7B8C8146B5B8F452DFCF35AC10F534B36569BA9A1FA058BCA4957A9A29F5E52F215969E16D8586DA644D341326E7531A129A358A36A9047EA3515513AF0319B0A7875EFE2A604DB7DA23653914907DB5550F0DBBBB48F6BB519081E70F74236C15DF13CB92EFC26E37062D97450829E20FDDCAACD40E03255815EC2EF5E46E7B9946DE9601BAAA4FAF94010F04599DE8617CCC5875BAD563F7BC7D184AF9F0F040F98CF2915942E91D600F8A2ED5A91FEF2A92D88C12E91095C7E4431662A607C4B7F4591D15AB0EB9A2EF08811C515AF20284EAED46640EBC1DEDBAB2815287AD66B25A847F36AACA7659EB9D4A605BFC12EC245D5762D048B98BF75F02F5236E82DB6B5944A29AE7625814A9773B75F4D0CEC525D282CA752C1F1D378577C133DF47A3E2CE7D3200E9963CA8D0E84BA67D5D9956EAA95416FBA9803565932C7FA7906A77ABAD4BDDAC5608EF56A9C51BFBC3AED193D22916635D632ABE5943D271E427AD9944FEE39A28E56ABD5A53EF83EA15B02F820EFED7E67ABDF2C01F893FE7F0800FC96B7FA4287DFB1AF7B02F063B3EFFD03E057F237D344BFF8B924FFFB614F4D013D17FE5B1AE669864F5785B5B0B0B0B0B0B0F01FF017D1F858A7D90023990000000049454E44AE426082"}
local function texture(ctx,key,cache)
 local t=cache[key]
 if not valid(t) then
  local arr={}
  for b in MASK[key]:gmatch("..") do arr[#arr+1]=tonumber(b,16) end
  local loader=StaticFindObject("/Script/Engine.Default__KismetRenderingLibrary")
  local ok,image=pcall(function()return loader:ImportBufferAsTexture2D(ctx,arr) end)
  if not ok then return end
  t=image
  if not valid(t) then return end
  cache[key]=t
 end
 return t
end

local function lib()return StaticFindObject("/Script/UMG.Default__WidgetBlueprintLibrary")end
local function layout()return StaticFindObject("/Script/UMG.Default__WidgetLayoutLibrary")end
local function spawn(p,name)
 local cls=StaticFindObject("/Script/UMG."..name)
 local o=H.GetGameplayStatics():SpawnObject(cls,p)
 assert(valid(o),"UMG "..name)
 local slot=p:AddChildToCanvas(o)
 assert(valid(slot),"slot "..name)
 o:SetVisibility(3)
 return o,slot
end
local function need(i,kind,x,y,w,h)
 local m=U.pool
 local a=m[i]
 if not a then
  local o,slot=spawn(U.board,kind)
  a={o=o,s=slot} m[i]=a
  if kind=="TextBlock" then o:SetClipping(1) end
 end
 if not a.shown then a.o:SetVisibility(3) a.shown=true end
 if a.x~=x or a.y~=y then a.s:SetPosition({X=x,Y=y}) a.x=x a.y=y end
 if a.w~=w or a.h~=h then a.s:SetSize({X=w,Y=h}) a.w=w a.h=h end
 if a.z~=U.z then a.s:SetZOrder(U.z) a.z=U.z end
 U.z=U.z+1
 if a.angle then a.o:SetRenderTransformAngle(0) a.angle=nil end
 a.gen=U.gen
 a.wave=U.wave
 if a.wave~=nil then U.anim[#U.anim+1]=a end
 return a
end
local function rect(x,y,w,h,col)
 U.ri=U.ri+1
 local a=need(U.ri,"Image",x,y,w,h)
 if a.c~=col then a.o:SetColorAndOpacity(col) a.c=col end
 return a
end
local function txt(x,y,w,sz,text,col,align)
 U.ti=U.ti+1
 text=tostring(text)
 local a=need(-U.ti,"TextBlock",x,y,w,math.ceil(sz*1.95+6))
 if a.sz~=sz then local f=a.o.Font f.Size=sz a.o:SetFont(f) a.sz=sz end
 if a.text~=text then a.o:SetText(FText(text)) a.text=text end
 if a.align~=(align or 0) then a.align=align or 0 a.o:SetJustification(a.align) end
 if a.c~=col then a.o:SetColorAndOpacity({SpecifiedColor=col,ColorUseRule=0}) a.c=col end
 return a
end
local function rule(x,y,w)rect(x,y,w,1,C.line)end
local function hot(x,y,w,h,id,arg)
 if not id then return false end
 U.hits[#U.hits+1]={x,y,w,h,id,arg}
 return U.over==id
end

local function slant(a,v)
 a.o:SetRenderTransformAngle(v) a.angle=true
 return a
end
local function mark(x,y,w,h,col,degrees)
 return slant(rect(x,y,w,h,col),degrees)
end

local function icon(key,x,y,w,h,col)
 U.ii=U.ii+1
 U.byShape[key]=(U.byShape[key] or 0)+1
 local a=need(key..U.byShape[key],"Image",x,y,w,h)
 if a.shape~=key then
  local t=texture(U.ctx,key,U.textures)
  if t then a.o:SetBrushFromTexture(t,false) end
  a.shape=key
 end
 if a.c~=col then a.o:SetColorAndOpacity(col) a.c=col end
 return a
end
local function chip(x,y,w,h,col)
 return icon(w/h>5 and "dock" or w/h>2.6 and "pill" or "rail",x,y,w,h,col)
end
local function ball(x,y,w,col)
 return icon("ball",x,y,w,w,col)
end
local function button(x,y,w,h,title,id,arg,style)
 local on=hot(x,y,w,h,id,arg)
 local bg=style=="danger" and (on and C.red or C.danger) or style=="ink" and (on and C.text or C.glow) or on and C.hover or C.raised
 local fg=style=="ink" and C.bg or style=="danger" and (on and C.bg or C.red) or C.text
 if not id then bg=C.plate fg=C.soft end
 chip(x,y,w,h,bg)
 txt(x+3,y+math.floor((h-24)/2)-1,w-6,13,title,fg,1)
end
local function countOn()
 local n=0 for k,v in pairs(S.opts) do if v then n=n+1 end end return n
end
local eventName={op="操作",air="飞行",items="物品",team="友伤",speed="移速",level="关卡",lock="出口",entity="实体",phase="碰撞",jump="跳跃",warp="移位"}
local rules={
 {"level","跳关监测","核对出口人数与切图目标","提醒"},
 {"entity","异常控怪与变身","确认接管后尝试恢复原角色","纠正"},
 {"air","异常飞行","持续违规飞行时切回下落","纠正"},
 {"team","友伤保护","关闭盖亚友伤，保留救援用刀","限制"},
 {"items","异常刷物","多次核实异常投放后禁锢 5 秒","限制"},
 {"lock","临时锁出口","锁定常规出口，两分钟后放行","手动"},
 {"warp","连续瞬移","短时间内反复大幅改变位置","提醒"},
 {"phase","穿墙迹象","行走时持续关闭角色碰撞","提醒"},
 {"jump","异常跳跃","起跳异常或低重力长时间滞空","提醒"},
 {"speed","持续超速","在地面持续超速","提醒"}
}
local function titleFor(key)
 for _,v in ipairs(rules) do if v[1]==key then return v[2] end end
 return "保护"
end

local function tabBounds(s)
 local left=math.min(248,math.max(0,s.l))
 local right=math.min(370,math.max(left+80,122+s.r))
 return left,right-left
end
local function header(c)
 U.ctx=c.world U.textures=U.textures or {}
 U.wave=nil
 U.shell={
  icon("sheet",0,8,W,D,C.shadow),
  icon("sheet",0,0,W,D,C.edge),
  icon("sheet",1,1,W-2,D-2,C.bg)
 }
 U.wave=-1
 local over=hot(20,14,155,44,"intro")
 if over then icon("tile",20,14,155,44,C.plate) end
 icon("emblem",29,17,37,37,C.text)
 txt(76,23,105,13,over and "模组介绍  ›" or "房间管理",over and C.text or C.sub)
 icon("dock",290,13,380,46,C.plate)
 local left,width=U.ux,122
 if U.track then left,width=tabBounds(U.track) end
 U.marker=icon("pill",295+left,18,width,36,C.glow)
 U.tabItems={}
 for i,name in ipairs({"成员","房间保护","记录"}) do
  local x=295+(i-1)*124
  local hover=hot(x,14,123,44,"tab"..i,i)
  local center=(i-1)*124+61
  local ink=(center>=left and center<=left+width) and C.bg or hover and C.text or C.sub
  local a=icon(({"people","shield","clock"})[i],x+(i==2 and 14 or 29),26,19,19,ink)
  local b=txt(x+(i==2 and 39 or 55),23,80,13,name,ink)
  U.tabItems[i]={a,b}
  if i==3 and S.unread then ball(x+100,23,7,C.alert) end
 end
 local on=hot(847,14,92,44,"close")
 txt(852,24,32,13,"F1",C.dim,1)
 ball(894,17,37,on and C.hover or C.plate)
 icon("cross",904,27,17,17,C.text)
 rule(28,71,904)
 U.wave=0
end
local function heading(title,subtitle)
 txt(32,88,275,20,title,C.text)
 txt(32,126,660,12,subtitle,C.dim)
end
local function footer(s)
 local note=S.untilTime and S.untilTime>os.clock() and S.flash
 txt(33,500,727,12,note and cut(note,40) or s,note and C.gold or C.dim)
 txt(781,500,144,12,"米米世界大玉",C.dim,2)
end
local function syncInvite(c,now)
 local code=invite(c)
 if code~=U.code then
  U.code=code U.copyText=nil U.copyUntil=nil U.copyPending=nil
  U.copyEpoch=(U.copyEpoch or 0)+1
  S.redraw=true
 end
 if U.copyUntil and now>=U.copyUntil then
  if U.copyPending then U.copyText="复制超时" U.copyUntil=now+2.1 else U.copyText=nil U.copyUntil=nil end
  U.copyPending=nil S.redraw=true
 end
 return code
end
local function copyInvite(c,now)
 local previous=U.code
 local code=syncInvite(c,now)
 if not code or code~=previous or U.copyPending or now<(U.nextCopy or 0) then return end
 U.nextCopy=now+.40
 local epoch=(U.copyEpoch or 0)+1 U.copyEpoch=epoch
 local entered,key=U.entered,c.key
 U.copyPending=true U.copyText="复制中" U.copyUntil=now+4
 local function finish(ok)
  if U.entered~=entered or U.key~=key or U.copyEpoch~=epoch or U.code~=code or not U.copyPending then return end
  U.copyText=ok and "已复制" or "复制失败"
  U.copyUntil=os.clock()+2.1 U.copyPending=nil S.redraw=true
 end
 -- Prefer an exposed engine clipboard function. No session IDs, placeholders or logs.
 local native,done=pcall(function()
  local lib=H.GetKismetSystemLibrary()
  if valid(StaticFindObject("/Script/Engine.KismetSystemLibrary:ClipboardCopy")) and lib.ClipboardCopy then
   return lib:ClipboardCopy(code)~=false
  end
 end)
 if native and done then finish(true) return end
 -- UE 4.27 Windows build. Pass the validated code only to stdin, without CR/LF.
 -- Never interpolate a game value into a command or read the user's clipboard.
 local function send()
  local f=io.popen([["%SystemRoot%\System32\clip.exe"]],"w")
  if not f then return false end
  local wrote,bytes=pcall(f.write,f,code)
  local closed,success=pcall(f.close,f)
  return wrote and bytes~=nil and bytes~=false and closed and success==true
 end
 if type(ExecuteAsync)=="function" and type(ExecuteInGameThread)=="function" then
  local queued=pcall(ExecuteAsync,function()
   if U.key~=key or U.entered~=entered or U.copyEpoch~=epoch or not U.copyPending or S.paused then return end
   local ok,res=pcall(send)
   ExecuteInGameThread(function()finish(ok and res)end)
  end)
  if not queued then finish(false) end
 else
  local ok,res=pcall(send)
  finish(ok and res)
 end
end
local function invitation(c)
 local code=syncInvite(c,os.clock())
 U.eye=nil
 if not code then
  txt(596,100,100,13,"邀请码",C.dim,2)
  icon("tile",711,91,217,43,C.plate)
  txt(716,100,207,12,"未收到邀请码",C.dim,1)
  return
 end
 local over=hot(589,91,291,43,"code")
 local eye=hot(880,91,48,43,"reveal")
 txt(572,100,124,13,U.copyText or (over and "点击复制" or "邀请码"),U.copyText and C.gold or over and C.text or C.dim,2)
 icon("tile",711,91,217,43,over and C.hover or C.plate)
 local size=#code>13 and 9 or #code>10 and 11 or #code>8 and 13 or 15
 txt(715,U.conceal and 99 or 112-math.floor(size*.87),164,U.conceal and 15 or size,U.conceal and "•  •  •  •  •" or code,C.text,1)
 rect(879,101,1,23,C.edge)
 U.eye=icon("eye",892,101,23,23,eye and C.text or C.sub)
 if U.conceal then mark(892,112,23,2,C.text,43) end
end
local function radial(n)
 local cx,cy=710,301
 U.rays={}
 for j=1,16 do
  local a=(j-1)*math.pi/8
  local x,y=cx+math.sin(a)*98,cy-math.cos(a)*98
  local o=icon("digit",x-3,y-10,6,21,j<=n and (j==1 and C.alert or C.text) or C.line)
  slant(o,(j-1)*22.5)
  U.rays[j]=o
 end
 txt(cx-78,cy-46,156,35,("%02d"):format(n),C.text,1)
 txt(cx-84,cy+14,168,13,"房间人数  /  16",C.dim,1)
end
local function status(c,r)
 if r.self then return "房主",C.text end
 if not r.ready then return "连接中",C.dim end
 if c.lobby then return "已加入",C.sub end
 if not r.live then return "未在场",C.dim end
 local pin=S.pins[r.id]
 if Admin.pending[r.id] or S.blocked[r.id] then return "待确认",C.gold end
 if pin then return pin.expires<=os.clock() and "待解除" or "禁锢 "..math.ceil(pin.expires-os.clock()).."s",C.gold end
 return "在场",C.sub
end

local function members(c,list)
 local selected,index=byId(list,S.sel)
 if not selected then selected=list[1] index=1 S.sel=selected and selected.id end
 heading("房间成员"..(#list>8 and "    "..#list.." / 16" or ""),(c.lobby and "等待大厅" or cut(c.map,18)).."   ·   仅房主可见")
 invitation(c)
 rect(480,166,1,267,C.line)
 for i=1,(#list>8 and 16 or 8) do
  local x=i>8 and 498 or 25
  local y=155+((i-1)%8)*36
  U.wave=(i-1)%8+1
  local r=list[i]
  if r then
   local active=r.id==S.sel
   local over=hot(x,y,437,35,"user"..i,r.id)
   if active or over then icon("row",x,y,437,34,active and C.raised or C.plate) end
   if active then ball(x+7,y+5,24,C.text) end
   txt(x+6,y+7,26,11,("%02d"):format(i),active and C.bg or C.dim,1)
   txt(x+47,y+5,281,14,cut(r.name,14),C.text)
   local label,col=status(c,r)
   txt(x+324,y+6,98,12,label,col,2)
  else
   txt(x+6,y+7,26,11,("%02d"):format(i),C.soft,1)
   rect(x+49,y+16,13,2,C.line)
  end
 end
 U.wave=1
 if #list<=8 then radial(#list) end
 U.wave=6
 rule(28,452,904)
 local other=selected and selected.ready and not selected.self
 local live=other and selected.live and not c.lobby
 local pin=selected and S.pins[selected.id]
 txt(33,469,397,15,selected and ("#"..("%02d"):format(index).."   "..cut(selected.name,15)) or "正在同步",C.text)
 button(478,476,156,41,pin and "解除禁锢" or "禁锢 30 秒",live and (pin and "release" or "freeze") or nil,S.sel,"ink")
 button(646,476,138,41,"踢出房间",other and "kick" or nil,S.sel)
 button(796,476,134,41,"处死角色",live and "kill" or nil,S.sel,"danger")
 local s=selected and selected.self and "选中其他成员后可操作" or c.lobby and "大厅内仅可踢出成员" or pin and "可随时解除禁锢" or "踢出或处死前会再次确认"
 local hint=S.untilTime and S.untilTime>os.clock() and S.flash
 txt(33,503,426,12,hint and cut(hint,23) or s,hint and C.gold or C.dim)
end
local function protection(c)
 heading("房间保护","确认违规后才干预，证据不足时只提醒房主")
 local n=countOn()
 txt(698,100,224,15,"已开启   "..n.." / "..#rules,C.text,2)
 for k=1,#rules do icon("digit",780+14*k,130,10,4,k<=n and C.alert or C.hover) end
 local icons={"exit","mask","air","shield","items","lock","flash","phase","jump","speed"}
 rect(480,171,1,301,C.line)
 for i,r in ipairs(rules) do
  U.wave=(i-1)%5+1
  local k=r[1] local on=S.opts[k]
  local x=i<=5 and 22 or 493
  local y=158+(i-1)%5*65
  local over=hot(x,y,445,64,"opt_"..k,k)
  if over then icon("option",x,y+1,445,62,C.plate) end
  local tag=r[4]
  local recovering=k=="lock" and LevelGuard.pending()
  local stalled=recovering and LevelGuard.stalled()
  if k=="lock" and on then tag=math.ceil(LevelGuard.remaining(os.clock()) or 0).." 秒" end
  icon(icons[i],x+13,y+20,24,24,on and C.text or C.dim)
  txt(x+52,y+5,214,15,r[2],on and C.text or C.sub)
  txt(x+270,y+9,94,11,stalled and "点此重试" or recovering and "恢复中" or on and tag or "未开启",recovering and C.gold or on and C.sub or C.dim,2)
  txt(x+52,y+34,334,12,stalled and "出口未恢复，点击本行再次放行" or recovering and "正在恢复出口，暂时无法上锁" or r[3],C.dim)
  icon("rail",x+381,y+18,52,28,on and C.glow or C.hover)
  local l=on and 24 or 0
  local state=U.slides[k]
  if not state then state={l=l,r=l,v=0,w=0} U.slides[k]=state end
  local knob=ball(x+384+state.l,y+21,22,on and C.bg or C.glow)
  U.switches[k]={knob=knob,x=x+384,y=y+21,on=on}
  if i%5~=0 then rect(x+52,y+64,380,1,C.line) end
 end
 U.wave=6
 footer(LevelGuard.stalled() and "自动重试已暂停，点击临时锁出口一栏可重新放行" or S.opts.lock and "出口已锁定，再次点击即可放行" or "出口锁仅用于已加载的常规出口，剧情传送不受影响")
end
local function history()
 heading("管理记录","保留本关最近 40 条，最新记录在上方")
 local pages=math.max(1,math.ceil(#S.events/8))
 S.history=math.max(1,math.min(S.history or 1,pages))
 txt(686,101,236,14,#S.events.." 条记录",C.sub,2)
 if #S.events==0 then
  icon("clock",457,237,46,46,C.dim)
  txt(33,308,894,17,"本关暂无记录",C.text,1)
  txt(33,345,894,13,"成员操作和保护提醒会显示在这里",C.dim,1)
 end
 for i=1,8 do
  local e=S.events[(S.history-1)*8+i]
  if not e then break end
  U.wave=i
  local y=154+(i-1)*40
  txt(32,y+10,93,12,e.clock,C.dim)
  chip(129,y+5,67,29,C.plate)
  txt(129,y+9,67,12,eventName[e.kind] or "提醒",e.kind=="op" and C.sub or C.gold,1)
  txt(216,y+9,167,13,cut(e.who,8),C.sub)
  txt(386,y+10,539,12,cut(e.message,31),C.text)
  if i<8 then rule(32,y+39,893) end
 end
 U.wave=6
 if pages>1 then
  button(33,488,106,38,"上一页",S.history>1 and "prev" or nil)
  txt(151,495,80,13,S.history.."  /  "..pages,C.sub,1)
  button(243,488,106,38,"下一页",S.history<pages and "next" or nil)
 else footer("仅房主可见") end
end
local function popup(q)
 U.hits={}
 U.wave=8
 icon("sheet",0,0,W,D,color(0x09090b,.60))
 icon("note",233,148,494,252,C.soft)
 icon("note",234,149,492,250,C.plate)
 local kill=q.action=="kill"
 txt(263,178,431,20,kill and "确认处死该角色？" or "确认踢出该成员？",C.text)
 txt(264,232,431,15,"#"..("%02d"):format(q.slot).."    "..cut(q.name,17),C.text)
 txt(264,271,431,13,kill and "该角色将进入本关的死亡流程。" or "该成员会离开当前房间，不会加入黑名单。",C.sub)
 button(264,326,208,45,"取消","cancel")
 button(486,326,208,45,kill and "确认处死" or "确认踢出","yes",nil,"danger")
end
local function paint(c)
 U.anim={} U.gen=U.gen+1 U.ri=0 U.ti=0 U.ii=0 U.byShape={} U.z=1 U.hits={} U.switches={} U.eye=nil U.rays=nil
 for _,a in pairs(U.pool) do
  if a.fade then a.lastShow=nil a.o:SetRenderOpacity(1) a.o:SetRenderTranslation({X=0,Y=0}) a.fade=nil end
  if a.scaled then a.prev=nil a.o:SetRenderScale({X=1,Y=1}) a.scaled=nil end
 end
 header(c)
 if S.tab==1 then members(c,S.list or {}) elseif S.tab==2 then protection(c) else history() end
 if S.ask then popup(S.ask) end
 for _,a in pairs(U.pool) do if a.gen~=U.gen and a.shown then a.o:SetVisibility(1) a.shown=false end end
 S.redraw=false
end
local function hit(x,y)
 for _,h in ipairs(U.hits) do
  if x>=h[1] and x<h[1]+h[3] and y>=h[2] and y<h[2]+h[4] then return h[5],h[6] end
 end
end


local stopped=false
local function run(f,...)
 local ok,err=pcall(f,...)
 if not ok and (not S.warn or os.clock()>=S.warn) then log(err) S.warn=os.clock()+6 end
 return ok
end
local function roomList(c,list)
 local out={}
 for _,r in ipairs(list) do
  out[#out+1]={id=r.id,name=r.name,ready=r.pc~=nil,live=r.pawn~=nil,self=r.self,pid=r.pid,control=Admin.stamp(r.pc),pawnId=Admin.stamp(r.pawn)}
 end
 return out
end
local function snapshot(c,now)
 local list=roster(c)
 local display=roomList(c,list)
 local changed=#display~=#(S.list or {})
 for i,r in ipairs(display) do
  local old=S.list and S.list[i]
  if not old or old.id~=r.id or old.name~=r.name or old.ready~=r.ready or old.live~=r.live or old.control~=r.control or old.pawnId~=r.pawnId then changed=true end
 end
 if changed then S.redraw=true end
 S.list=display
 if S.ask then
  local q=S.ask
  local r=byId(display,q.id)
  if not r or not r.ready or q.expires<=now or r.name~=q.name or r.control~=q.control
   or (q.action=="kill" and (not r.live or r.pawnId~=q.pawnId)) then
   S.ask=nil S.redraw=true notice("op","确认已取消，请重新核对成员")
  end
 end
 return list
end
local function create(c,z)
 local cls=StaticFindObject("/Game/UI/WB_SimpleNonModalMessageQueueDisplay.WB_SimpleNonModalMessageQueueDisplay_C")
 if not valid(cls) then return end
 local ui=lib():Create(c.world,cls,c.pc)
 if not valid(ui) or not valid(ui.WidgetTree) then return end
 local parent=ui.WidgetTree.RootWidget
 if not valid(parent) or not parent:IsA(StaticFindObject("/Script/UMG.CanvasPanel")) then return end
 ui:AddToViewport(z)
 ui:SetVisibility(3) parent:SetVisibility(3)
 return ui,parent
end
local function reset(travel)
 S.generation=(S.generation or 0)+1
 if not travel then
  if U.ui and valid(U.ui) then U.ui:RemoveFromParent() end
  if S.toast and valid(S.toast) then S.toast:RemoveFromParent() end
 end
 share(false)
 U={} S.paused=nil S.key=nil S.list=nil S.page=1 S.sel=nil S.ask=nil S.flight=nil S.toast=nil S.tab=1 S.alert=nil
 Admin.pending={} Admin.late={} Admin.last=nil
 S.pins={} S.activity={} S.blocked={} S.unread=false S.events={} S.untilTime=nil S.clickAt=nil S.next=0
 run(Defense.reset,travel)
 run(LevelGuard.reset,travel) run(EntityGuard.reset,travel)
 S.opts.lock=false S.multiple=false
end
-- Authority is required to open the panel, but not to release our own input.
-- Store scalar identity only. Never dereference a UI object from a previous map.
local Panel={}
function Panel.owner(c)
 local v=H.GetGameViewportClient()
 if not valid(v) or not same(v:GetWorld(),c.world) then return end
 return {epoch=S.generation or 0,view=v:GetAddress(),world=c.world:GetAddress(),pc=c.pc:GetAddress()}
end
function Panel.bound(o)
 if not o or o.epoch~=(S.generation or 0) then return false end
 local v=H.GetGameViewportClient()
 if not valid(v) then return nil end
 if v:GetAddress()~=o.view then return false end
 local w=v:GetWorld()
 if not valid(w) then return nil end
 if w:GetAddress()~=o.world then return false end
 local pc=H.GetGameplayStatics():GetPlayerController(v,0)
 if not valid(pc) then return nil end
 if pc:GetAddress()~=o.pc then return false end
 if not pc:IsLocalPlayerController() or pc:IsActorBeingDestroyed() or not same(pc:GetWorld(),w) then return nil end
 return {pc=pc,world=w}
end
local function take(c)
 if not Panel.bound(U.owner) then error("panel owner changed") end
 c.pc.bShowMouseCursor=true
 lib():SetInputMode_UIOnlyEx(c.pc,U.ui,0)
end
local function restore(c,cursor)
 c.pc.bShowMouseCursor=cursor
 if cursor then lib():SetInputMode_GameAndUIEx(c.pc,nil,0,false)
 else lib():SetInputMode_GameOnly(c.pc) end
end
-- Hide only Interpose's stock F1 menu in this host world. Ctrl+\ remains independent.
local function existing(c)
 for _,a in ipairs(FindAllOf("BP_ModLoader_C") or {}) do
  if alive(a,c.world) and a:GetClass():GetFullName()=="BlueprintGeneratedClass /Game/Mods/Z_ModLoader_P/Blueprints/BP_ModLoader.BP_ModLoader_C" then
   local m=a.WBP_ModLoader
   if valid(m) then return m,a end
  end
 end
end
local function close(c)
 local old=U
 if not old.ui then return end
 local ok,bound=pcall(Panel.bound,old.owner)
 if not ok or bound==nil then
  -- A missing local controller can return. Retry without using its old pointer.
  old.intro=nil old.leaving=old.leaving or os.clock()
  return
 end
 U={} S.ask=nil S.untilTime=nil
 if not bound then return end
 local removed=pcall(function()
  if valid(old.ui) then old.ui:RemoveFromParent() end
 end)
 if not removed then
  pcall(function()
   if Panel.bound(old.owner) and valid(old.ui) then old.ui:SetVisibility(1) end
  end)
 end
 -- Cleanup errors must never skip restoring keyboard and mouse input.
 if old.taken then
  for i=1,2 do
   local success=pcall(function()
    local localView=Panel.bound(old.owner)
    if localView and not U.ui then restore(localView,old.cursor) end
   end)
   if success then break end
  end
 end
 if old.intro and c and c.key==old.key and Panel.bound(old.owner) and not U.ui then
  local m,a=existing(c)
  if m and not m:IsInViewport() and valid(a.ToggleModLoaderMenu) then a:ToggleModLoaderMenu() end
 end
end
function Panel.interrupt()
 local epoch=S.generation
 S.ask=nil
 if U.ui then U.intro=nil run(close,nil) end
 return epoch==S.generation
end
function Panel.sync(c)
 if S.key==c.key then return true end
 if not Panel.interrupt() then return false end
 local before=S.generation or 0
 reset(true)
 if S.generation~=before+1 then return false end
 S.key=c.key
 return true
end
local function size(c)
 local l=layout()
 local v=l:GetViewportSize(c.world)
 local scale=l:GetViewportScale(c.world)
 if scale<=0 or v.X<100 or v.Y<100 then return end
 U.cx=v.X/(scale*2) U.cy=v.Y/(scale*2)
 -- Keep all 16 slots and the confirmation buttons on the same transform
 -- as pointer(). Ease off the 10% reduction on smaller displays.
 local small=math.min(1,math.max(0,(1080-math.min(v.X*9/16,v.Y))/360))
 U.ratio=math.min(v.X/1960,v.Y/1096)*(.90+.06*small)/scale
end
local function open(c,cursor)
 if U.ui then return end
 local owner=Panel.owner(c)
 if not owner then return end
 local ui,parent=create(c,21800)
 if not Panel.bound(owner) then return end
 if not ui then log("canvas unavailable") return end
 S.panelSerial=(S.panelSerial or 0)+1
 U={ui=ui,owner=owner,serial=S.panelSerial,key=c.key,conceal=S.conceal,cursor=cursor or c.lobby,pool={},gen=0,slides={},hits={},switches={},entered=os.clock(),grow=os.clock(),ux=0}
 local shade,slot=spawn(parent,"Image")
 slot:SetAnchors({Minimum={X=0,Y=0},Maximum={X=1,Y=1}})
 slot:SetOffsets({Left=0,Right=0,Top=0,Bottom=0})
 shade:SetColorAndOpacity(C.veil) U.shade=shade shade:SetRenderOpacity(0)
 local board,pin=spawn(parent,"CanvasPanel")
 U.board=board
 pin:SetAnchors({Minimum={X=.5,Y=.5},Maximum={X=.5,Y=.5}})
 pin:SetSize({X=W,Y=D}) pin:SetPosition({X=-W/2,Y=-D/2}) pin:SetZOrder(4)
 size(c)
 if not U.ratio then close(c) return end
 board:SetRenderScale({X=U.ratio,Y=U.ratio})
 board:SetRenderOpacity(0)
 S.tab=1 S.page=1 S.sel=nil S.history=1
 snapshot(c,os.clock())
 paint(c)
 U.taken=true take(c)
end
local function pointer(c)
 local m=layout():GetMousePositionOnViewport(c.world)
 return hit((m.X-U.cx)/U.ratio+W/2,(m.Y-U.cy)/U.ratio+D/2)
end
local function choose(c,id,arg,now)
 if not id or U.leaving then return end
 if S.ask then
  local q=S.ask
  if id~="cancel" and id~="yes" then return end
  S.ask=nil
  if id=="yes" and not confirm(c,q) then notice("op","操作已取消，请重新核对成员和当前状态") end
 elseif id=="close" then U.leaving=now
 elseif id=="intro" then U.intro=true U.leaving=now
 elseif id=="code" then copyInvite(c,now)
  elseif id=="reveal" then S.conceal=not U.conceal U.conceal=S.conceal U.blink=now
 elseif id:match("^tab") then U.sign=arg>S.tab and 1 or -1 U.flip=now U.grow=now S.tab=arg S.history=1 if arg==3 then S.unread=false end
 elseif id=="prev" or id=="next" then
  local k=id=="prev" and -1 or 1
  if S.tab==1 then S.page=S.page+k S.sel=nil else S.history=S.history+k end
  U.flip=now U.sign=k
 elseif id:match("^user") then S.sel=arg
 elseif id:match("^opt_") and S.opts[arg]~=nil then
  if arg=="lock" and LevelGuard.pending() then
   if LevelGuard.stalled() then run(LevelGuard.retry)
   else notice("op","出口感应恢复中，请稍候") end
   S.redraw=true return
  end
  S.opts[arg]=not S.opts[arg]
  share(S.opts.team and not c.lobby)
  if arg=="team" or arg=="items" then run(Defense.reset,false) end
  if arg=="entity" then run(EntityGuard.reset,false) end
  if arg=="warp" or arg=="phase" or arg=="jump" or arg=="air" or arg=="speed" then S.activity={} end
  if arg=="level" or arg=="lock" then
   if not run(LevelGuard.update,c,arg,now) then S.opts.lock=false notice("op","出口状态不可用，请检查本关") end
  else notice("op",titleFor(arg)..(S.opts[arg] and "已开启" or "已关闭")) end
  
 elseif actions[id] then
  local list=roster(c)
  local r=byId(list,arg)
  local old,slot=byId(S.list,arg)
  if not old or not safe(r) or r.name~=old.name or S.sel~=arg or not slot
     or old.control~=Admin.stamp(r.pc) or (id~="kick" and (not old.live or old.pawnId~=Admin.stamp(r.pawn))) then
   notice("op","成员已变化，请重新选择")
  elseif (S.blocked[arg] or 0)>now or Admin.pending[arg] then notice("op","正在等待游戏确认")
  else
   local q={action=id,key=c.key,slot=slot,control=old.control,pawnId=old.pawnId,gm=Admin.stamp(c.gm),gs=Admin.stamp(c.gs),name=r.name,id=r.id,pc=r.pc:GetAddress(),pawn=r.pawn and r.pawn:GetAddress(),pawnTag=r.pawn and r.pawn:GetFName():ToString(),expires=now+10}
   if id=="kick" or id=="kill" then S.ask=q
   elseif Admin.last and Admin.last.id==arg and now-Admin.last.t<.28 then return
   elseif not confirm(c,q) then notice("op","角色当前无法操作，请在正常移动时重试")
   else Admin.last={id=arg,t=now} end
  end
 end
 S.redraw=true
end
-- DawnUI registry/components/elastic-tabs.html & elastic-switch.html.
-- Independent leading and trailing springs retain momentum on a quick reversal.
local function spring(pos,velocity,goal,h,front,switch)
 local k=front and 520 or 150
 local drag=switch and (front and 34 or 19) or (front and 38 or 21)
 local steps=math.max(1,math.ceil(h*160))
 for i=1,steps do
  velocity=velocity+((goal-pos)*k-velocity*drag)*h/steps
  pos=pos+velocity*h/steps
 end
 if math.abs(goal-pos)<.05 and math.abs(velocity)<.8 then return goal,0 end
 return pos,velocity
end
local function edges(s,target,dt,switch)
 if target~=s.goal then s.right=target>(s.l+s.r)*.5 s.goal=target end
 local right=s.right
 s.l,s.v=spring(s.l,s.v,target,dt,not right,switch)
 s.r,s.w=spring(s.r,s.w,target,dt,right,switch)
end
local function fit(a,x,y,w,h)
 if a.x~=x or a.y~=y then a.s:SetPosition({X=x,Y=y}) a.x=x a.y=y end
 if a.w~=w then a.s:SetSize({X=w,Y=h}) a.w=w end
end
local function motion(t,dt)
 local goal=(S.tab-1)*124
 U.track=U.track or {l=0,r=0,v=0,w=0}
 local s=U.track
 if s.l~=goal or s.r~=goal or U.marker.w~=122 then
  edges(s,goal,dt)
  U.ux=(s.l+s.r)/2
  local left,width=tabBounds(s)
  fit(U.marker,295+left,18,width,36)
  for i,pair in ipairs(U.tabItems) do
   local k=(i-1)*124+61
   local ink=(k>=left and k<=left+width) and C.bg or U.over=="tab"..i and C.text or C.sub
   if pair[1].c~=ink then pair[1].o:SetColorAndOpacity(ink) pair[1].c=ink end
   if pair[2].c~=ink then pair[2].o:SetColorAndOpacity({SpecifiedColor=ink,ColorUseRule=0}) pair[2].c=ink end
  end
 end
 for key,o in pairs(U.switches) do
  local st=U.slides[key]
  local dest=o.on and 24 or 0
  if st.l~=dest or st.r~=dest or o.knob.w~=22 then
   edges(st,dest,dt,true)
   fit(o.knob,o.x+st.l,o.y,math.max(16,22+st.r-st.l),22)

  end
 end
 -- The ray animation only exists on the small roster. Missing targets must
 -- not disable idle throttling after a tab switch, resize or roster change.
 if not U.rays then U.grow=nil end
 if not U.eye then U.blink=nil end
 if U.blink and U.eye then
  local a=math.min(1,(t-U.blink)/.19)
  U.eye.o:SetRenderScale({X=1,Y=1-.88*math.sin(math.pi*a)}) U.eye.scaled=true
  if a>=1 then U.blink=nil end
 end
 if U.rays and U.grow then
  local d=t-U.grow-.13
  for i,a in ipairs(U.rays) do
   local v=math.min(1,math.max(0,(d-i*.017)/.25))
   if a.prev~=v then a.o:SetRenderScale({X=1,Y=1-(1-v)^3*math.cos(6*v)}) a.scaled=true a.prev=v end
  end
  if d>.55 then U.grow=nil end
 end
end
-- Closed-form damped spring. The short edge settles after the long edge.
local function swell(t,k,h)
 local omega=math.sqrt(k-h*h/4)
 return 1-math.exp(-h*t*.5)*(math.cos(omega*t)+h/(2*omega)*math.sin(omega*t))
end
local function animate(c,t)
 if U.owner then
  local v=H.GetGameViewportClient()
  if not valid(v) or v:GetAddress()~=U.owner.view or U.owner.epoch~=(S.generation or 0) then
   Panel.interrupt() return
  end
 end
 if not valid(U.ui) or not U.ui:IsInViewport() or not valid(U.board) then close(c) return end
 local dt=math.min(.08,t-(U.last or t-.025)) U.last=t
 local age=t-U.entered
 local b=U.leaving and math.min(1,math.max(0,(t-U.leaving)/.18)) or 0
 if b>=1 then if not (U.intro and S.flight) then close(c) end return end
 if not U.resize or t>=U.resize then
  U.resize=t+.65 local old=U.ratio size(c)
  if old~=U.ratio then U.settled=false end
 end
 local over=age>.24 and pointer(c) or nil
 if over~=U.over then U.over=over S.redraw=true end
 if S.redraw then paint(c) end
 local page=U.flip and t-U.flip or 1
 if age<.64 or page<.42 or b>0 or not U.settled then
  U.settled=age>=.64 and page>=.42 and b==0
  local a=math.max(0,age)
  local v=1-(1-math.min(1,a/.17))^2
  local lead=a>=.61 and 1 or swell(a*1.23,260,20)
  local trail=a>=.63 and 1 or swell(a*1.27,150,15)
  U.board:SetRenderOpacity(v*(1-b^2))
  U.shade:SetRenderOpacity(v*(1-b))
  U.board:SetRenderTranslation({X=0,Y=U.ratio*(21*(1-trail)+9*b^2)})
  U.board:SetRenderScale({X=U.ratio*(1-.06*b^2),Y=U.ratio*(1-.12*b^2)})
  for _,o in ipairs(U.shell) do
   o.o:SetRenderScale({X=.29+.71*lead,Y=.095+.905*trail})
  end
  for _,o in ipairs(U.anim) do
   local g=o.wave
   local start=g<0 and .104 or .155+g*.023
   local intro=math.min(1,math.max(0,(a-start)/.21))
   local tab=g<0 and 1 or math.min(1,math.max(0,(page-g*.015)/.19))
   local show=math.min(intro,tab)
   if show~=o.lastShow then
    o.lastShow=show
    o.o:SetRenderOpacity(1-(1-show)^2)
    o.o:SetRenderTranslation({X=(U.sign or 0)*17*(1-tab)^3,Y=12*(1-show)^3})
    o.fade=show<1
   end
  end
 end
 motion(t,dt)
 local moving=U.track and (U.track.l~=(S.tab-1)*124 or U.track.r~=(S.tab-1)*124)
 if not moving then
  for key,o in pairs(U.switches) do
   local st=U.slides[key] local goal=o.on and 24 or 0
   if st.l~=goal or st.r~=goal then moving=true break end
  end
 end
 U.idleUntil=not moving and t+.015 or nil
end
local function handoff(c,t)
 local f=S.flight
 if t<f.due then return end
 f.due=t+.054
 local m,loader=existing(c)
 if f~=S.flight then return end
 local visible=m and m:IsInViewport()
 if visible and t-f.start<1.6 then
  if not f.masked then
   f.masked=true
   if not U.ui then f.cursor=loader.bOriginalCursorState==true end
  end
  m:SetRenderOpacity(0)
  m:SetRenderTranslation({X=-12000,Y=0})
  if not f.requested and m.bIsMenuReadyForTransition then
   f.requested=true m:FullyCloseMenu()
  end
 end
 if f~=S.flight then return end
 if not f.toggled and (visible or t-f.start>.09) then
  f.toggled=true
  if U.ui then U.leaving=t
  elseif c.lobby or not f.cursor then
   if not run(open,c,f.cursor) then run(close,c) end
  end
 end
 if f~=S.flight then return end
 if (not visible and (f.masked or t-f.start>.18)) or t-f.start>=1.6 then
  if m and f.masked then
   m:SetRenderOpacity(1) m:SetRenderTranslation({X=0,Y=0})
   if visible then m:RemoveFromParent() end
  end
  if f~=S.flight then return end
  S.flight=nil
  if U.ui and not U.leaving then take(c)
  elseif f.masked then restore(c,f.cursor or c.lobby) end
 end
end
local function f1()
 local t=os.clock()
 if t<(S.lastKey or -1)+.22 then return end
 S.lastKey=t
 local epoch,serial=S.generation or 0,U.serial
 ExecuteInGameThread(function()
  run(function()
   if epoch~=(S.generation or 0) or serial~=U.serial then return end
   local c=context()
   if S.flight then
    if U.ui and not U.leaving then U.leaving=t end
    return
   end
   if S.paused or not c or shared("ETBGuideMenuOpen")==true or shared("ETBGaiaPanelOpen")==true then return end
   if not Panel.sync(c) then return end
   S.flight={start=t,due=t+.018,cursor=c.lobby or (not U.ui and c.pc.bShowMouseCursor==true)}
  end)
 end)
end
local function click()
 if S.paused or not U.ui or U.leaving then return end
 local gen,epoch,serial=U.entered,S.generation or 0,U.serial
 ExecuteInGameThread(function()
  run(function()
   if epoch~=(S.generation or 0) or serial~=U.serial or U.leaving or gen~=U.entered or os.clock()-gen<.32 then return end
   local c=context()
   if S.paused or not c or c.key~=U.key then return end
   if U.flip and os.clock()-U.flip<.16 then return end
   local id,arg=pointer(c)
   choose(c,id,arg,os.clock())
  end)
 end)
end
local function esc()
 if not U.ui then return end
 local epoch,serial=S.generation or 0,U.serial
 ExecuteInGameThread(function()
  if epoch~=(S.generation or 0) or serial~=U.serial or not U.ui then return end
  if S.ask then S.ask=nil S.redraw=true else U.leaving=os.clock() end
 end)
end
local function alerts(c,t)
 if S.toast and (not S.alert or S.alert<t or U.ui or S.toastTime~=S.alert) then
  if valid(S.toast) then S.toast:RemoveFromParent() end S.toast=nil
 end
 if not S.toast and not U.ui and S.alert and t<S.alert then
  local event
  for _,e in ipairs(S.events) do
   if e.kind~="op" and e.t+4==S.alert then event=e break end
  end
  if not event then return end
  local message=(event.who~="" and (cut(event.who,8).."   ·   ") or "")..event.message
  local ui,p=create(c,8700)
  if not ui then return end
  S.toast=ui S.toastTime=S.alert
  local function stripe(kind,x,y,w,h)
   local o,s=spawn(p,kind)
   s:SetAnchors({Minimum={X=.5,Y=0},Maximum={X=.5,Y=0}})
   s:SetPosition({X=x,Y=y}) s:SetSize({X=w,Y=h}) return o
  end
  local function shape(key,x,y,w,h,tint)
   local o=stripe("Image",x,y,w,h)
   local tex=texture(c.world,key,{})
   if tex then o:SetBrushFromTexture(tex,false) end
   o:SetColorAndOpacity(tint)
  end
  shape("dock",-268,52,536,46,C.bg)
  shape("shield",-250,65,20,20,C.alert)
  local text=stripe("TextBlock",-220,65,468,28)
  local f=text.Font f.Size=12 text:SetFont(f)
  text:SetColorAndOpacity({SpecifiedColor=C.text,ColorUseRule=0})
  text:SetText(FText("F1  房间保护   ·   "..cut(message,20)))
 end
end
local function periodic(c,t)
 local generation,epoch=S.generation,LevelGuard.epoch
 S.abortBatch=nil
 if U.ui and U.key==c.key and S.tab==1 and not U.leaving then syncInvite(c,t) end
 share(not c.lobby and S.opts.team)
 if (S.untilTime or 0)>0 and S.untilTime<=t then S.untilTime=nil S.redraw=true end
 if not U.ui and not S.opts.lock and not LevelGuard.pending() and #c.gs.PlayerArray<2 and not next(S.pins) and not Defense.owed() and not next(Admin.pending) and not next(S.blocked) and not S.multiple and not S.toast then return end
 local list=snapshot(c,t)
 S.multiple=#list>1
 local ids={}
 local inScene=Admin.scene(c)
 for _,r in ipairs(list) do
  ids[r.id]=true
  if not c.lobby and not r.self then
   run(watch,r,t,inScene)
   if S.generation~=generation or S.abortBatch then return false end
  end
 end
 if #list>0 then
  for id in pairs(S.activity) do if not ids[id] then S.activity[id]=nil end end
  run(Admin.outcome,list,t)
  for id,pin in pairs(S.pins) do
   S.redraw=true
   -- Missing roster entries can return after a replication gap. A release
   -- still requires the same member, pawn address and pawn name.
   if not ids[id] and t>pin.expires+60 then
    -- Bounded release-only records for long roster gaps. No actor references.
    local n=0 for _ in pairs(Admin.late) do n=n+1 end
    if n>=32 then Admin.late[next(Admin.late)]=nil end
    Admin.late[id]=pin S.pins[id]=nil
   end
  end
  for id,untilTime in pairs(S.blocked) do
   if not ids[id] then S.blocked[id]=nil
   elseif t>untilTime then S.blocked[id]=nil notice("op","该成员仍在房间，踢出未确认",byId(list,id)) end
  end
 end
 run(Defense.tick,c,list,t)
 if S.generation~=generation or S.abortBatch then return false end
 run(LevelGuard.tick,c,list,t)
 if S.generation~=generation or LevelGuard.epoch~=epoch or LevelGuard.skip then return false end
 run(EntityGuard.tick,c,list,t)
 if S.generation~=generation or LevelGuard.epoch~=epoch or LevelGuard.skip or S.abortBatch then return false end
 run(alerts,c,t)
end
local function pauseRoom()
 if not Panel.interrupt() or S.paused then return end
 S.paused=true S.activity={} S.ask=nil
 share(false)
 run(EntityGuard.reset,false)
 run(LevelGuard.reset,false)
end
local function step(t)
 local c=context()
 if not c then if S.key then pauseRoom() end S.next=t+.42 return end
 if not Panel.sync(c) then return end
 if S.paused then
  S.paused=nil
  if not Panel.interrupt() then return end
  if S.flight then S.flight.toggled=true S.flight.start=t-2 end
  run(Defense.reset,false)
  if S.key~=c.key then return end
  S.next=t
 end
 if S.flight then
  local before=S.generation or 0
  handoff(c,t)
  if before~=(S.generation or 0) or c.key~=S.key then return end
 end
 local boundary=S.generation
 if t>=S.next then
  S.next=t+.40
  if periodic(c,t)==false or S.generation~=boundary then return end
 end
 if U.ui then animate(c,t) end
end
local function tick()
 if stopped then return true end
 local now=os.clock()
 if (S.paused or (not U.ui and not S.flight)) and now<S.next then return false end
 if U.ui and U.settled and not S.redraw and not U.leaving and not U.grow and not U.blink
  and not S.flight and now<(U.idleUntil or 0) and now<S.next then return false end
 if not run(step,now) then
  local good,c=pcall(context)
  if good and c and U.ui and c.key==U.key then run(close,c) end
  pauseRoom() S.next=now+1
 end
 return false
end
local function travel() reset(true) end



RegisterLoadMapPostHook(travel)
RegisterKeyBind(Key.F1,f1)
RegisterKeyBind(Key.ESCAPE,esc)
RegisterKeyBind(Key.LEFT_MOUSE_BUTTON,click)
LoopInGameThreadWithDelay(4,tick)
log("Room manager ready (compact UI 2)")


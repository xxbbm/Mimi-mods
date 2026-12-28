-- BetterChat owns the input, scroll position, message contents and fade.
-- We only translate newly attached rows, then restore their exact origin.
local H=require("UEHelpers")
local Gate = require("MimiTravel")
local root="/Game/Mods/BetterChat_P/CustomChat/"
local box,row="WB_RdYmCustonChat","WB_RdYmCustomChatMessage"
local function valid(o) return o and o:IsValid() end
local function log(s) print("[QuietChat] "..tostring(s).."\n") end
local function path(n) return root..n.."."..n.."_C" end
local roots,posts=1,0
local function observe(n,fn)
 if not pcall(NotifyOnNewObject,path(n),fn) then log("native chat visibility: "..n) end
end
-- Constructors may run before the widget has a parent. Never hold their
-- arguments or call UMG here. One game-thread scan can handle a whole burst.
observe(box,function() roots=roots+1 end)
observe(row,function() posts=posts+1 end)
local function fresh()
 return {roots=-1,posts=posts,seen={},active={},due=0,scan=0,watch=0,detected=0}
end
local state=fresh()
Gate.onSwitch=function() state=fresh() end
local function here(w)
 if not valid(w) then return false end
 local world=w:GetWorld()
 return valid(world) and world:GetAddress()==state.world
end
local function ours(w,pcId)
 if not here(w) then return false end
 local cls=w:GetClass()
 if not valid(cls) or not cls:GetFullName():lower():find("/game/mods/betterchat_p/",1,true) then return false end
 local owner=w:GetOwningPlayer()
 return not valid(owner) or owner:GetAddress()==pcId
end
local function attached(w)
 return w:IsInViewport() or valid(w:GetParent())
end
local function boxes(pcId)
 local found,views=nil,{}
 for _,w in ipairs(FindAllOf(box.."_C") or {}) do
  if ours(w,pcId) and attached(w) then
   found=found or w:GetAddress()
   views[#views+1]=w
  end
 end
 return found,views
end
local function position(w)
 local t=w.RenderTransform
 local v=t and t.Translation
 if v and type(v.X)=="number" and type(v.Y)=="number" then return v.X,v.Y end
end
local function animate(m,now,w,pc)
 if not here(w) or w:GetFullName()~=m.name then return false end
 local owner=w:GetOwningPlayer()
 if valid(owner) and owner:GetAddress()~=pc then return false end
 local x,y=position(w)
 -- Stop immediately if BetterChat itself took over the transform.
 if not x or math.abs(x-m.lastX)>.05 or math.abs(y-m.lastY)>.05 then return false end
 local u=math.min(1,math.max(0,(now-m.start)/.24))
 if not attached(w) then u=1 end
 local k=(1-u)^3
 m.lastX=m.x-18*k m.lastY=m.y+4*k
 w:SetRenderTranslation({X=m.lastX,Y=m.lastY})
 return u<1
end
local function scan(s,now,rows)
 local reset=s.roots~=roots
 s.roots=roots s.posts=posts s.scan=now+.05 s.watch=now+.18
 local chat,views=boxes(s.pc)
 local wake=reset or (chat and chat~=s.chat)
 if reset or (chat and chat~=s.chat) then s.mute=now+.55 end
 s.chat=chat
 local prime=now<s.mute
 local seen={}
 for id,w in pairs(rows) do
  local name=w:GetFullName()
  if s.seen[id]==name or prime then seen[id]=name
  elseif ours(w,s.pc) and attached(w) then
   seen[id]=name s.detected=s.detected+1 wake=true
   if #s.active<6 then
    local x,y=position(w)
    if x then s.active[#s.active+1]={name=name,id=id,x=x,y=y,lastX=x,lastY=y,start=now} end
   end
  end
 end
 s.seen=seen
 -- Never keep an idle panel awake when the game is fading it out.
 for _,w in ipairs(views) do
  if w.RenderOpacity<.99 and (wake or w:HasKeyboardFocus() or w:HasFocusedDescendants()) then
   w:SetRenderOpacity(1)
  end
 end
end
local qa,bindMessage
local function step(now)
 local pc,world=Gate.view(H,false,false)
 if not pc or not valid(pc.Pawn) then return end
 local wid,pid,lid=world:GetAddress(),pc:GetAddress(),world.PersistentLevel:GetAddress()
 if state.world~=wid or state.pc~=pid or state.level~=lid then
  state=fresh() state.world=wid state.pc=pid state.level=lid
 end
 local s=state
 -- Interpose can finish registering its widgets after ClientRestart.
 -- Try again in this world, without a persistent scan for event functions.
 if not s.bound and (s.tries or 0)<9 and now>=(s.nextBind or 0) then
  s.tries=(s.tries or 0)+1
  s.nextBind=now+math.min(4,.20*s.tries)
  s.bound=bindMessage()
 end
 s.due=now+.016
 if qa then qa(s,pc,world,now) end
 -- Cooked Blueprint widgets may never issue a native construction notice.
 -- Discover on a bounded cadence and resolve only frame-local references.
 local check=now>=s.watch or ((s.roots~=roots or s.posts~=posts) and now>=s.scan)
 if not check and #s.active==0 then return end
 -- During the slide only look up the six active IDs. Release every widget
 -- at the end of this frame, including widgets no longer in the viewport.
 local rows={}
 local pending=#s.active
 if not check then for _,m in ipairs(s.active) do rows[m.id]=false end end
 for _,w in ipairs(FindAllOf(row.."_C") or {}) do
  if here(w) then
   local id=w:GetAddress()
   if check then rows[id]=w
   elseif rows[id]==false then
    rows[id]=w pending=pending-1
    if pending==0 then break end
   end
  end
 end
 if check then scan(s,now,rows) end
 for i=#s.active,1,-1 do
  local ok,moving=pcall(animate,s.active[i],now,rows[s.active[i].id],pid)
  if not ok or not moving then table.remove(s.active,i) end
 end
end
local running,lastError,travelling=false,nil,false
local function update()
 local s=state
 if running or travelling or Gate.busy() then return end
 local now=os.clock()
 if now<s.due then return end
 if not qa and #s.active==0 and s.roots==roots and s.posts==posts and now<s.watch then return end
 s.due=now+.12 running=true
 local good,err=pcall(step,now)
 running=false
 if not good then
  state.due=now+.2
  if tostring(err)~=lastError then lastError=tostring(err) log(err) end
 end
end
-- UE4SS keys Blueprint hooks by their full name chain. Travel can change
-- the UFunction address without removing the original registration.
local bound,rowConstruct
bindMessage=function()
 -- Cooked widgets in some releases only report the Blueprint event.
 local created=path(row)..":Construct"
 if rowConstruct then return true end
 if not valid(StaticFindObject(created)) then return false end
 local ok=pcall(RegisterHook,created,function() posts=posts+1 end)
 if ok then rowConstruct=true end
 return ok
end
local function connect()
 local tick="/Game/Game/BPCharacter_Demo.BPCharacter_Demo_C:ReceiveTick"
 if bound or not valid(StaticFindObject(tick)) then return end
 RegisterHook(tick,update)
 bound=true
end
RegisterHook("/Script/Engine.PlayerController:ClientRestart",function()
 if not Gate.waiting then pcall(connect) end
end)
if RegisterLoadMapPostHook then
 if RegisterLoadMapPreHook then
  pcall(RegisterLoadMapPreHook,function() travelling=true state=fresh() end)
 end
 RegisterLoadMapPostHook(function() travelling=false state=fresh() pcall(connect) end)
end
pcall(connect)
log("ready (incoming messages visible)")

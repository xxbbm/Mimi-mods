-- BetterChat still owns input, delivery and history. Move its
-- single Windows overlay as a unit. Do not animate or read individual texts.
local H=require("UEHelpers")
local Gate = require("MimiTravel")
local box,row="WB_RdYmCustonChat","WB_RdYmCustomChatMessage"
local root="/Game/Mods/BetterChat_P/CustomChat/"
local function path(name) return root..name.."."..name.."_C" end
local function valid(o) return o and o:IsValid() end
local function log(s) print("[QuietChat] "..tostring(s).."\n") end
local function clamp(x,a,b) return math.max(a,math.min(b,x)) end
local function xy(x,y) return {X=x,Y=y} end
local function shared(key)
 if not ModRef then return end
 local ok,v=pcall(function()return ModRef:GetSharedVariable(key)end)
 if ok and (type(v)=="string" or type(v)=="number") then return tonumber(v) end
end
local folder=debug.getinfo(1,"S").source:match("^@(.+[\\/])") or "./"
local function defaults()
 local f=io.open(folder.."../../MMSHost/Scripts/MimiTheme.ini","r")
 local prefs={}
 if f then
  for k,v in (f:read(4096) or ""):gmatch("([%a]+)%s*=%s*([+-]?%d+)") do prefs[k]=tonumber(v) end
  f:close()
 end
 return prefs
end
local function configure(s,now)
 local w,h,r=shared("MMChatWidth"),shared("MMChatHeight"),shared("MMReduced")
 if not s.prefs or r~=s.reducedValue then s.prefs=defaults() s.reducedValue=r end
 s.width=clamp(w or s.prefs.chatWidth or 100,60,150)
 s.height=clamp(h or s.prefs.chatHeight or 100,60,150)
 s.reduced=r==1 or s.prefs.reduced==1
 s.configAt=now+.12
end
local function fresh()
 return {due=0,configAt=0,views={}}
end
local state=fresh()
local function reset() state=fresh() end
Gate.onSwitch=reset
if RegisterLoadMapPreHook then pcall(RegisterLoadMapPreHook,reset) end
if RegisterLoadMapPostHook then pcall(RegisterLoadMapPostHook,reset) end
local function current(s)
 return s==state and not Gate.busy() and Gate.world==s.world and Gate.level==s.level and Gate.controller==s.pc
end
local function ours(s,w)
 if not valid(w) or not current(s) then return false end
 local world=w:GetWorld()
 if not valid(world) or world:GetAddress()~=s.world then return false end
 if not w:IsInViewport() and not valid(w:GetParent()) then return false end
 local c=w:GetClass()
 if not valid(c) or not c:GetFullName():lower():find("/game/mods/betterchat_p/",1,true) then return false end
 local owner=w:GetOwningPlayer()
 return not valid(owner) or owner:GetAddress()==s.pc
end
-- Construction callbacks wake discovery only. A row counts once it has
-- actually joined this player's MessageMain. Reopening old rows is silent.
local revision=0
local function wake() state.due=0 end
local function posted() revision=revision+1 wake() end
if NotifyOnNewObject then
 pcall(NotifyOnNewObject,path(box),wake)
 pcall(NotifyOnNewObject,path(row),posted)
end
local bound={}
local function bind(s,now)
 if s.tried or now<(s.hookDue or 0) then return end
 s.hookDue=now+1
 local function try(name,event,fn)
  local key=path(name)..":"..event
  if bound[key] then return true end
  if valid(StaticFindObject(key)) and pcall(RegisterHook,key,fn) then bound[key]=true return true end
 end
 local first=try(box,"Construct",wake)
 local second=try(row,"Construct",posted)
 try(box,"PressEnter",wake)
 try(box,"KeyPressed",wake)
 s.tried=first and second
end
local function stamp(o)
 if valid(o) then return o:GetAddress().."/"..o:GetFName():ToString() end
end
local function incoming(v,list)
 local n=list:GetChildrenCount()
 local tail=n>0 and stamp(list:GetChildAt(n-1)) or nil
 if v.n==n and v.tail==tail and v.revision==revision then return false end
 local old,new,added=v.rows,{},false
 for i=0,n-1 do
  local item=list:GetChildAt(i)
  local id=stamp(item)
  if id then
   new[id]=true
   -- BetterChat's automatic startup notes carry HideMessage. Keep those
   -- in the native history, without announcing them as new player messages.
   if old and not old[id] and not (v.recent and v.recent[id])
     and item:GetClass():GetFName():ToString()==row.."_C" and item.HideMessage~=true then
    added=true
   end
  end
 end
 -- Detaching then reattaching history is not a new delivery. Keep only a
 -- bounded set of removed IDs, never their text or widget references.
 if old then
  for id in pairs(old) do
   if not new[id] and not (v.recent and v.recent[id]) then
    local recent=v.recent or {}
    local i=(v.cursor or 0)%128+1
    if recent[i] then recent[recent[i]]=nil end
    recent[i],recent[id]=id,true
    v.recent,v.cursor=recent,i
   end
  end
 end
 v.rows,v.n,v.tail,v.revision=new,n,tail,revision
 return added
end
local function motion(v,now,focus,added,reduced)
 local dt=math.min(.06,math.max(0,now-(v.last or now)))
 v.last=now
 if focus and not v.focused then v.untilTime=0 end
 if added then v.untilTime=now+4.6 end
 local on=focus or now<v.untilTime
 -- Native cancellation runs its own opacity animation on blur. Dismiss
 -- silently unless a message arrived while typing or on the same frame.
 if focus then v.phase=1
 elseif v.focused and not on then v.phase=0 end
 v.focused=focus
 if reduced then v.phase=on and 1 or 0
 elseif on then v.phase=math.min(1,v.phase+dt/.25)
 else v.phase=math.max(0,v.phase-dt/.32) end
 local t=v.phase
 return t*t*(3-2*t)
end
local function frame(s,v,w,now,area)
 local panel,canvas,list=w.Windows,w.CanvasPanel_0,w.MessageMain
 if not valid(panel) or not valid(canvas) or not valid(list) or not valid(panel.Slot) then return .08 end
 local focus=w:HasKeyboardFocus() or w:HasFocusedDescendants()
 local added=incoming(v,list)
 if not current(s) then return .1 end
 local visible=motion(v,now,focus,added,s.reduced)
 local slot=panel.Slot
 local width=math.floor(math.min(area.X*.46,426*s.width/100)+.5)
 local height=math.floor(math.min(area.Y*.34,184*s.height/100)+.5)
 local size=slot:GetSize()
 if math.abs(size.X-width)>.1 or math.abs(size.Y-height)>.1 then
  slot:SetSize(xy(width,height))
 end
 -- The first layout of a rich-text row can report its pre-wrap height.
 -- Let it settle before checking the tail. Leave focused history alone.
 if focus then v.follow=nil
 elseif added then v.follow=now+.13 v.again=true
 elseif v.follow and now>=v.follow then
  v.follow=v.again and now+.23 or nil
  v.again=nil
  local scroller=w.Message
  if valid(scroller) and scroller:GetScrollOffsetOfEnd()-scroller:GetScrollOffset()>1 then scroller:ScrollToEnd() end
 end
 -- The native Open event can move the canvas slot to the opposite edge.
 -- Account for its current offset without overwriting the saved position.
 local at=slot:GetPosition()
 local x=-width-12+(width+34)*visible-at.X
 local y=math.floor(area.Y-height-math.min(96,area.Y*.1))-at.Y
 local tr=panel.RenderTransform.Translation
 if math.abs(tr.X-x)>.03 or math.abs(tr.Y-y)>.03 then panel:SetRenderTranslation(xy(x,y)) end
 if not current(s) then return .1 end
 local alpha=visible>0 and 1 or 0
 if panel.RenderOpacity~=alpha then panel:SetRenderOpacity(alpha) end
 -- BetterChat fades the inner canvas down to 15% independently. Keep it
 -- readable throughout a notification and the whole time input has focus.
 if alpha==1 and canvas.RenderOpacity<.999 then canvas:SetRenderOpacity(1) end
 if not v.visibility then v.visibility=canvas:GetVisibility() end
 local vis=focus and v.visibility or 4
 if canvas:GetVisibility()~=vis then canvas:SetVisibility(vis) end
 if visible>0 then return 0 end
 return .05
end
local function step(now)
 local pc,world=Gate.view(H,true,false)
 if not pc then return end
 if state.world~=Gate.world or state.level~=Gate.level or state.pc~=Gate.controller then
  reset() state.world=Gate.world state.level=Gate.level state.pc=Gate.controller
 end
 local s=state
 bind(s,now)
 local views,area,delay={},nil,.22
 for _,w in ipairs(FindAllOf(box.."_C") or {}) do
  if not current(s) then return end
  if ours(s,w) then
   if now>=s.configAt then configure(s,now) end
   if not area then
    local l=StaticFindObject("/Script/UMG.Default__WidgetLayoutLibrary")
    if not valid(l) then return end
    local pixels=l:GetViewportSize(world)
    local dpi=l:GetViewportScale(world)
    if not pixels or pixels.X<180 or pixels.Y<144 or not dpi or dpi<=0 then return end
    area=xy(pixels.X/dpi,pixels.Y/dpi)
   end
   local id=stamp(w)
   local v=s.views[id] or {phase=0,untilTime=0}
   views[id]=v
   delay=math.min(delay,frame(s,v,w,now,area))
  end
 end
 if current(s) then s.views=views s.due=now+delay end
end
local running,errAt=false,0
LoopInGameThreadWithDelay(7,function()
 local now=os.clock()
 if not running and not Gate.busy() and now>=state.due then
  running=true state.due=now+.15
  local ok,why=pcall(step,now)
  running=false
  if not ok then
   state.due=now+.2
   if now>=errAt then errAt=now+6 log(tostring(why)) end
  end
 end
 return false
end)
log("Mimi chat ready")

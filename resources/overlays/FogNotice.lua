-- FogNotice owns layout
-- Keep compatibility with older ETBGuide releases that also arrange NoFog.
local dir=debug.getinfo(1,"S").source:match("^@(.+[\\/])")
if dir then
 local guide=dir.."../../ETBGuide/"
 local en=io.open(guide.."enabled.txt","rb")
 if en then
  en:close()
  local file=io.open(guide.."Scripts/main.lua","rb")
  if file then
   local text=file:read("*a") or ""
   file:close()
   if text:find("/game/mods/nofog/text",1,true) and not text:find("-- FogNotice owns layout",1,true) then return end
  end
 end
end
local H=require("UEHelpers")
local Gate = require("MimiTravel")
local function valid(o) return o and o:IsValid() end
local seen={}
local classes={}
local loaded={}
local prefix="/Game/Mods/NoFog/"
for i=1,5 do
 local name=i==1 and "Text" or "Text"..i
 local path=prefix..(i==1 and "text" or name).."."..name.."_C"
 classes[i]={name=name.."_C",path=path}
 loaded[path:lower()]=i
end
local last
local function report(err)
 local msg=tostring(err)
 if msg~=last then last=msg print("[FogNotice] "..msg.."\n") end
end
local function collect(rows,ui,slotClass,which)
 if not valid(ui) then return end
 local w=ui:GetWorld()
 if not valid(w) or w:GetAddress()~=Gate.world or not ui:IsInViewport() then return end
 local class=ui:GetClass()
 if not valid(class) then return end
 local name=class:GetFullName():lower():match("(/game/[^ ]+)$")
 if not name or loaded[name]~=which then return end
 local tree=ui.WidgetTree
 local root=valid(tree) and tree.RootWidget
 if not valid(root) then return end
 local parent=ui:GetAddress()
 local count=root:GetChildrenCount()
 if count<1 or count>256 then return end
 for i=0,count-1 do
  local child=root:GetChildAt(i)
  local slot=valid(child) and child.Slot
  if valid(slot) and slot:IsA(slotClass) then
   local key=table.concat({which,parent,child:GetAddress(),slot:GetAddress()},":")
   rows[#rows+1]={key=key,name=which,parent=parent,order=i,child=child,slot=slot,view=ui}
  end
 end
end
local function less(a,b)
 if a.name~=b.name then return a.name<b.name end
 if a.parent~=b.parent then return a.parent<b.parent end
 return a.order<b.order
end
local function place(row,index)
 local child,slot=row.child,row.slot
 if not valid(row.view) or not row.view:IsInViewport() or not valid(child) or not valid(slot) then return false end
 local current=child.Slot
 if not valid(current) or current:GetAddress()~=slot:GetAddress() then return false end
 slot:SetAnchors({Minimum={X=0,Y=1},Maximum={X=0,Y=1}})
 slot:SetAlignment({X=0,Y=1})
 slot:SetAutoSize(true)
 slot:SetPosition({X=26,Y=-28-(index-1)*34})
 child:SetRenderTransformPivot({X=0,Y=1})
 child:SetRenderScale({X=.56,Y=.56})
 -- Preserve the original opacity. No delayed Lua callbacks keep a widget alive.
 return true
end
-- Construction notifications can fire on a loading thread. Only bump a
-- counter there. The character tick discovers attached widgets afresh.
local signal,handled=1,0
local pending,visible={},{}
local function notify(i,source)
 signal=signal+1
 pending[i]=signal
end
-- UE4SS may not deliver object notifications for a Blueprint class which
-- wasn't loaded at startup. Its own Construct also covers reused widgets.
-- UE4SS keys Blueprint hooks by their full name chain. Travel can change
-- the UFunction address without removing the original registration.
local function bindConstruct(i,cls)
 local path=cls.path..":Construct"
 if cls.bound or not valid(StaticFindObject(path)) then return end
 RegisterHook(path,function() notify(i,"construct") end)
 cls.bound=true
end
local function restart()
 seen={} visible={}
 for i=1,#classes do notify(i) end
end
Gate.onSwitch=restart
local function refresh()
 local rows,nextSeen={},{}
 local slotClass=StaticFindObject("/Script/UMG.CanvasPanelSlot")
 if not valid(slotClass) then return 0 end
 for i,cls in ipairs(classes) do
  if (pending[i] or visible[i]) and valid(StaticFindObject(cls.path)) then
   local bound,problem=pcall(bindConstruct,i,cls)
   if not bound then report(problem) end
   for _,ui in ipairs(FindAllOf(cls.name) or {}) do
    local ok,err=pcall(collect,rows,ui,slotClass,i)
    if not ok then report(err) end
   end
  end
 end
 -- A class search can return surviving instances in a different order.
 table.sort(rows,less)
 local attached={}
 for index,row in ipairs(rows) do
  attached[row.name]=true
  local ok,placed=true,true
  if seen[row.key]~=index then ok,placed=pcall(place,row,index) end
  if not ok then report(placed)
  elseif placed then nextSeen[row.key]=index end
 end
 seen=nextSeen visible=attached
 return #rows
end
local gaps={.12,.36,.85,1.8}
local due,retry,running,lastScan=nil,0,false,-1
local qa
local function update()
 if qa and not running then qa() end
 if running or Gate.busy() or (not due and handled==signal) then return end
 local now=os.clock()
 if now-lastScan<.06 then return end
 if handled==signal and now<due then return end
 lastScan=now
 local ready,pc=pcall(Gate.view,H,false,false)
 if not ready or not pc or not valid(pc.Pawn) then return end
 if handled~=signal then handled=signal retry=1
 elseif now<due then return end
 lastScan=now running=true
 local ok,count=pcall(refresh)
 running=false
 if not ok then report(count) count=0 end
 if gaps[retry] then
  due=now+gaps[retry] retry=retry+1
 else
  for i,stamp in pairs(pending) do if stamp<=handled then pending[i]=nil end end
  -- Once only the bottom notice remains, removing it cannot leave a gap.
  -- Keep no UE references, and expire address history before the next burst.
  if count>1 then due=now+.65 else due=nil seen={} end
 end
end
for i,cls in ipairs(classes) do
 local ok,err=pcall(NotifyOnNewObject,cls.path,function() notify(i,"notify") end)
 if not ok then report(err) end
end
if RegisterLoadMapPreHook and RegisterLoadMapPostHook then
 pcall(RegisterLoadMapPreHook,function()
  seen={} visible={} pending={} handled=signal due=nil retry=0
 end)
end
local tick="/Game/Game/BPCharacter_Demo.BPCharacter_Demo_C:ReceiveTick"
local bound
local function connect()
 if bound or not valid(StaticFindObject(tick)) then return end
 RegisterHook(tick,update)
 bound=true
end
local function changed()
 restart()
 if Gate.waiting then return end
 local ok,err=pcall(connect)
 if not ok then report(err) end
end
RegisterHook("/Script/Engine.PlayerController:ClientRestart",changed)
if RegisterLoadMapPostHook then RegisterLoadMapPostHook(changed) end
-- Wait for map completion or possession. An early queued callback can
-- still run before the Blueprint tick entry is linked by the engine.
if not RegisterLoadMapPostHook and ExecuteInGameThread then
 pcall(ExecuteInGameThread,function() if not bound then changed() end end)
end

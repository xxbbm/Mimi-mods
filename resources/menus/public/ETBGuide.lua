-- ETBGuide
-- Local-only route markers. No save, network or progression edits.
local H=require("UEHelpers")
local Gate = require("MimiTravel")
local GameInput = require("MimiInput")
local function log(s) print("[ETBGuide] "..tostring(s).."\n") end
local function valid(a) return a and a:IsValid() end
local function alive(a)
 return valid(a) and not a:IsActorBeingDestroyed()
end
local savedPC
local function controller(refresh)
 -- Do not trust the controller from the previous character tick. Seamless
 -- travel can replace the local world without a LoadMap notification.
 savedPC=Gate.view(H,false,false)
 return savedPC
end
local function v(x,y,z) return {X=x,Y=y,Z=z} end
local function copy(p) return v(p.X,p.Y,p.Z) end
local function dz(p,z) return v(p.X,p.Y,p.Z+z) end
local function dist(a,b) return math.sqrt((a.X-b.X)^2+(a.Y-b.Y)^2+(a.Z-b.Z)^2) end
local function lerp(a,b,t) return v(a.X+(b.X-a.X)*t,a.Y+(b.Y-a.Y)*t,a.Z+(b.Z-a.Z)*t) end
local function words(s) local t={} for w in s:gmatch("%S+") do t[#t+1]=w end return t end
local exits=words([[
LightsOut/ExitZoneLightsOut Cave/CaveExit Hotel/Boilerroom_Checkpoint_Trigger
ElectricalStation/ElectricalExit Maps/Level0/Level0Exit Fun/Fun_Exit_Zone
LevelRun/RunExit LevelRun/Exit Office/HotelExit Grassrooms/Level11_Exit
Level_AfterParty/Blueprints/ExitDoors_Afterparty Level_AfterParty/Blueprints/ExitZone_FunToAfterparty
Level07/Elevator_Level07_Exit Level188/Lobby_Exit Level188/FallExit
Level9/Basement/ExitZone_Basement Level974/ExitZone_974 LevelCheat/ExitZone_Cheat
OceanLevel/Ocean_Exit Snackrooms/Snackrooms_Exit TheEnd/Vent_Exit TheEnd3/ExitZone_922
Tunnel/ExitZone_GameEnding_TunnelLevel Cave/ExitZone_ToCave Game/ExitZone_GameEnding
Game/ExitZone Interactables/ExitDoor Office/StationExit
]])
local stages={
 L_B25="B25/Blueprints/LevelCompleteCheckpoint_B25 B25/KOKO/KOKOPortal",
 LD_WinterPark="Level_WinterPlaypark/Blueprints/PlayparkDoorPortal",
 Level10="WindTurbines/Blueprints/Old_WindTurbine",
 Level52="Interactables/SchoolDoors",
 AnimatedKingdom="Level94/ToothDoor",
 Level922="Interactables/DoubleDoor_922",
 AbandonedBase="Interactables/MEGDoor Interactables/Computer",
 GraffitiLevel="Interactables/YouCheated_Door",
 L_DLCHub="Interactables/Computer_HubDLC Portal_Proto/HubPortalActor",
 Hotel="Interactables/PadLock Interactables/HotelLock Interactables/Lock_5 Interactables/BoilerDoor Hotel/Elevator_Hotel",
 Level0="Interactables/Ladder Interactables/LadderDoor Interactables/LadderPiece Interactables/PadLock",
 LightsOut="LightsOut/Checkpoint_Trigger Interactables/DarkDoor",
 CaveLevel="Cave/Cave_Checkpoint_Trigger Cave/Elevator_Cave Interactables/MEGDoor",
 Level05="Garage/Utility_Elevator Level05/Level05_Checkpoint_Trigger Level05/Vent_Volume",
 Level07="Level07/Level07_Elevator Level07/Elevator_Gate",
 Level9="Level9/BP/Fence/Level10Gate Level9/Basement/BasementComputer Level9/Level9_Checkpoint_Trigger",
 Level94="Interactables/Level94Rope Level94/ToothDoor Level94/Checkpoint_Trigger",
 Level188_Expanded="Level188/188_Elevator Interactables/Elevator_188 Interactables/188_Elevator_Button",
 Level3999="Level3999/Elevator/3999_Elevator Level3999/Endings/EndingsDoor",
 TheHub="Interactables/Computer TheHub/Hub_Elevator TheHub/SlideDoor",
 Office="Office/SecurityDoor Office/VendingDoor Interactables/VendingMachine",
 ElectricalStation="ElectricalStation/JailDoors Interactables/Fusebox_Base",
 Snackrooms="Interactables/TypeWriter Snackrooms/Elevator_Snackrooms",
 Pipes="Pipes/BoilerGate Pipes/JailGates", LevelFun="Fun/Exit_Gate Fun/Fun_Gate",
 LevelDash="LevelDash/Dash_Gate LevelDash/Blue_Door LevelDash/Checkpoint_Trigger_Dash",
 Poolrooms="Interactables/Pool_Valve Interactables/Ladder",
 Poolrooms_Expanded="Interactables/Pool_Valve Interactables/Ladder",
 Grassrooms_Expanded="Grassrooms/Elevator/Grassrooms_Elevator Grassrooms/Construction_Lift",
 Bunker="Bunker/Bunker_Elevator Bunker/BunkerDoor", OceanMap="OceanLevel/Lighthouse OceanLevel/RowBoat",
 TunnelLevel="Tunnel/Elevator", L_AfterParty="Level_AfterParty/Blueprints/CardReader_AP",
 LP_LevelPlasticMariana="Interactables/PM_LightHouse_Switch LevelPlasticMariana/Blueprints/PlasticMarianaCheckpoint_Trigger"
}
stages.LevelFun_Expanded=stages.LevelFun
stages.Level188=stages.Level188_Expanded
stages.BoilerRoom=stages.Hotel
stages.Level6=stages.LightsOut
stages.Level8=stages.CaveLevel
stages.Level0=stages.Level0.." Maps/Level0/Rope_Zone"
stages.BoilerRoom="Interactables/BoilerDoor"
stages.TopFloor="Interactables/ColorPicker"
stages.GarageLevel2="Garage/Utility_Elevator"
stages.Floor3="Interactables/PadLock"
stages.LightsOut=stages.LightsOut.." NewInventorySystem/DroppedItems/DroppedItem_LiDAR"
stages.Level05=stages.Level05.." Interactables/ColorPicker"
stages.LP_LevelPlasticMariana=stages.LP_LevelPlasticMariana.." LevelPlasticMariana/Blueprints/ColorPicker_PlasticMariana"
local hints={
 Floor3={"17564 / 05938 / 89472","PadLock Lock_5 HotelLock"},
 Level188_Expanded={"415314","188_Elevator Elevator_188 188_Elevator_Button"},
 Level3999={"931","3999_Elevator"},
 TheHub={"itheardyou","Computer"},
 Snackrooms={"3752","TypeWriter TypeWriterButton"},
 Level0={"# O >","PadLock"}
}
hints.Hotel=hints.Floor3
hints.Level188=hints.Level188_Expanded
local S={}
-- Choose a default only when entering a new world. A pawn respawn, a
-- temporary camera switch or a flashlight must not change a player's choice.
local darkMaps={
 GarageLevel2=true, Pipes=true, ElectricalStation=true, BoilerRoom=true,
 LightsOut=true, CaveLevel=true, Level9=true, Poolrooms_Expanded=true,
 -- Alternative names already recognised by the level tables.
 Level6=true, Level8=true
}
local enabled=false
local U
local function reset(w,map)
 if U then
  local old=S
  if S.row then U.close(controller(true),true) end
  if old~=S then return end
  U.set("ETBGuideMenuOpen",false) U.set("ETBGaiaSettingsRequested",false)
  U.set("ETBGaiaPanelRequested",false)
 end
 local gi=w.OwningGameInstance
 local instance=valid(gi) and gi:GetAddress() or nil
 local prior=U.routeResume
 U.routeResume=nil U.restartToken=nil
 enabled=darkMaps[map]==true
 if prior and prior.map==map and prior.instance==instance and prior.worldId==w:GetAddress()
   and prior.rootId==w.PersistentLevel:GetAddress()
   and (not prior.expires or (os.clock()<=prior.expires and prior.epoch==Gate.epoch
     and prior.controller==Gate.controller)) then
  enabled=prior.on
 end
 S={routePC=Gate.controller,routeInstance=instance,world=w,worldId=w:GetAddress(),rootId=w.PersistentLevel:GetAddress(),map=map,segments={},labels={},targets={},tick=0,choice=1}
 log(map.." route "..(enabled and "on" or "off"))
end

local function rect(p,x,y,w,h,color)
 if not valid(S.imageClass) then S.imageClass=StaticFindObject("/Script/UMG.Image") end
 local t=H.GetGameplayStatics():SpawnObject(S.imageClass,p)
 assert(valid(t),"missing label")
 local slot=p:AddChildToCanvas(t)
 assert(valid(slot),"missing label slot")
 local ax=(S.row or S.bearing) and 0 or .5
 slot:SetAnchors({Minimum={X=ax,Y=0},Maximum={X=ax,Y=0}})
 slot:SetPosition({X=x,Y=y})
 slot:SetSize({X=w,Y=h})
 slot:SetZOrder(5000)
 t:SetVisibility(3)
 t:SetColorAndOpacity(color)
 return t,slot
end
local glyph={
 ["0"]="0e11131519110e",["1"]="040c040404040e",["2"]="0e11010204081f",["3"]="1e01010e01011e",
 ["4"]="02060a121f0202",["5"]="1f10101e01011e",["6"]="0e10101e11110e",["7"]="1f010204080808",
 ["8"]="0e11110e11110e",["9"]="0e11110f01010e",["/"]="01010204081010",["?"]="0e110102040004",
 i="04000c0404040e",t="08081e08080906",h="10101619111111",e="00000e111f100e",a="00000e010f110f",
 r="00001619101010",d="01010d1311110f",y="000011110f010e",o="00000e1111110e",u="0000111111130d",
 ["#"]="1f11111111111f",[">"]="0004021f020400",O="0e11111111110e"
}
local function clear()
 local state,overlay,labels=S,S.overlay,S.labels
 S.fx=nil S.bearing=nil S.hud=nil
 S.overlay=nil S.labels={} S.untilTick=nil
 local function dismiss(o)
  if state~=S or not valid(o) then return end
  local ok=pcall(function()o:RemoveFromParent()end)
  if not ok and state==S and valid(o) then pcall(function()o:SetVisibility(1)end) end
 end
 if valid(overlay) then dismiss(overlay)
 else for _,t in ipairs(labels or {}) do if state~=S then break end dismiss(t) end end
end
-- This fallback runs only when our own overlay could not be created. Ask
-- the active viewport for its roots instead of walking every UserWidget,
-- which includes templates and objects the previous level still owns.
local function rootsHere()
 local state=S
 if Gate.busy() or not valid(S.world) or S.worldId~=Gate.world then return {} end
 local lib=StaticFindObject("/Script/UMG.Default__WidgetBlueprintLibrary")
 local cls=StaticFindObject("/Script/UMG.UserWidget")
 if not valid(lib) or not valid(cls) then return {} end
 local found,out={},{}
 if not pcall(function() lib:GetAllWidgetsOfClass(state.world,found,cls,true) end) then return out end
 for _,ref in ipairs(found) do
  if S~=state or Gate.busy() then return {} end
  pcall(function()
   local ui=ref
   if not ui.IsValid then ui=ref:get() end
   local world=valid(ui) and ui:GetWorld()
   if valid(world) and world:GetAddress()==state.worldId then out[#out+1]=ui end
  end)
 end
 return out
end
local function panel()
 local state=S
 local canvas=StaticFindObject("/Script/UMG.CanvasPanel")
 local lib=StaticFindObject("/Script/UMG.Default__WidgetBlueprintLibrary")
 local cls=StaticFindObject("/Game/UI/WB_SimpleNonModalMessageQueueDisplay.WB_SimpleNonModalMessageQueueDisplay_C")
 if valid(lib) and valid(cls) and valid(canvas) then
  local pc=controller()
  if state~=S or not alive(pc) then return end
  local ui=lib:Create(S.world,cls,pc)
  if state~=S then return end
  if valid(ui) and valid(ui.WidgetTree) and valid(ui.WidgetTree.RootWidget) and ui.WidgetTree.RootWidget:IsA(canvas) then
   S.overlay=ui
   ui:AddToViewport(S.row and 21600 or 9000)
   if state~=S or not valid(ui) then return end
   local tree=ui.WidgetTree
   local root=valid(tree) and tree.RootWidget
   if not valid(root) or not root:IsA(canvas) then clear() return end
   ui:SetVisibility(3)
   if state~=S then return end
   if not valid(ui) or not valid(root) then clear() return end
   root:SetVisibility(3)
   if state==S and valid(root) then return root end
   return
  end
 end
 if S.row then return end
 if os.clock()<(S.panelQuery or 0) then return end
 S.panelQuery=os.clock()+.45
 local best,rank=nil,-1
 for _,ui in ipairs(rootsHere()) do
  if valid(ui) and valid(ui.WidgetTree) and ui:IsInViewport() and ui:IsVisible() then
   local p=ui.WidgetTree.RootWidget
   if valid(p) and p:IsA(canvas) then
    local n=ui:GetFullName():lower()
    local r=(n:find("lock") or n:find("computer") or n:find("interact")) and 3 or (n:find("hud") and 2 or 1)
    if r>rank then best,rank=p,r end
   end
  end
 end
 return best
end

local teal={R=.16,G=1,B=.73,A=1}
local ink={R=.006,G=.014,B=.023,A=.97}
local white={R=.9,G=.96,B=1,A=1}
local function box(p,x,y,w,h,c)
 if not S.building then S.labels[#S.labels+1]=rect(p,x,y,w,h,c) return end
 local i=#S.labels+1
 local r=S.tiles[i]
 if not r or not valid(r.im) or not valid(r.slot) then
  local a,b=rect(p,x,y,w,h,c)
  r={im=a,slot=b} S.tiles[i]=r
 else
  if not r.shown then r.im:SetVisibility(3) end
  if r.x~=x or r.y~=y then r.slot:SetPosition({X=x,Y=y}) end
  if r.w~=w or r.h~=h then r.slot:SetSize({X=w,Y=h}) end
  if r.c~=c then r.im:SetColorAndOpacity(c) end
 end
 r.x=x r.y=y r.w=w r.h=h r.c=c r.shown=true S.labels[i]=r.im
end
local function letters(p,text,x,y,size,col)
 for ch in text:gmatch(utf8.charpattern) do
  local code=glyph[ch]
  if code then
   local width=#code>14 and 16 or 5
   local h=width==16 and 16 or 7
   local digs=width==16 and 4 or 2
   for j=0,h-1 do
    local bits=tonumber(code:sub(j*digs+1,j*digs+digs),16)
    local k=0
    while k<width do
     if bits & (1<<(width-1-k))~=0 then
      local start=k
      repeat k=k+1 until k>=width or bits & (1<<(width-1-k))==0
      box(p,x+start*size,y+j*size,(k-start)*size,size,col)
     else k=k+1 end
    end
   end
   x=x+(width+1)*size
  else x=x+4*size end
 end
end
local muted={R=.38,G=.51,B=.61,A=1}
local lineColor={R=.043,G=.083,B=.11,A=1}
local tile={R=.013,G=.032,B=.052,A=1}
local active={R=.013,G=.128,B=.139,A=1}
local function card(p,x,y,w,h)
 box(p,x-5,y+7,w+10,h+3,{R=0,G=.001,B=.003,A=.38})
 box(p,x,y,w,h,lineColor)
 box(p,x+1,y+1,w-2,h-2,ink)
 box(p,x,y,54,3,teal)
 box(p,x+w-17,y,17,3,teal)
end
local function animate(widget,x,y,steps)
 if not valid(widget) then return end
 S.fx=S.fx or {}
 S.fx[#S.fx+1]={widget,x,y,steps,os.clock()}
 widget:SetRenderOpacity(.12)
 widget:SetRenderTranslation({X=x,Y=y})
end
local function frame()
 for i=#S.fx,1,-1 do
  local f=S.fx[i]
  local obj=f[1]
  local q=math.max(0,1-(os.clock()-f[5])*60/f[4])
  if valid(obj) then
   obj:SetRenderOpacity(1-q*q)
   obj:SetRenderTranslation({X=q^3*f[2],Y=q^3*f[3]})
  end
  if q==0 or not valid(obj) then table.remove(S.fx,i) end
 end
end
-- FogNotice owns layout
local separateNotice=false
do
 local dir=debug.getinfo(1,"S").source:match("^@(.+[\\/])")
 if dir then
  local root=dir.."../../FogNotice/"
  local en=io.open(root.."enabled.txt","rb")
  if en then
   en:close()
   local f=io.open(root.."Scripts/main.lua","rb")
   if f then separateNotice=(f:read(128) or ""):find("-- FogNotice owns layout",1,true)~=nil f:close() end
  end
 end
end
local function grass()
 if separateNotice then return end
 local index=0
 for _,ui in ipairs(rootsHere()) do
  if valid(ui) and valid(ui.WidgetTree) and ui:IsInViewport() and ui:GetClass():GetFullName():lower():find("/game/mods/nofog/text",1,true) then
   local root=ui.WidgetTree.RootWidget
   if valid(root) then
    for i=0,root:GetChildrenCount()-1 do
     local child=root:GetChildAt(i)
     local slot=valid(child) and child.Slot
     if valid(slot) and slot:IsA(StaticFindObject("/Script/UMG.CanvasPanelSlot")) then
      index=index+1
      local id=child:GetAddress()
      S.notices=S.notices or {}
      if S.notices[id]~=index then
       slot:SetAnchors({Minimum={X=0,Y=1},Maximum={X=0,Y=1}})
       slot:SetAlignment({X=0,Y=1})
       slot:SetAutoSize(true)
       slot:SetPosition({X=26,Y=-28-(index-1)*34})
       child:SetRenderTransformPivot({X=0,Y=1})
       child:SetRenderScale({X=.56,Y=.56})
       animate(child,-18,0,11)
       S.notices[id]=index
       log("notice "..ui:GetClass():GetFullName().." "..child:GetFName():ToString())
      end
     end
    end
   end
  end
 end
end
-- Canvas coordinates are centred horizontally. Keep the whole card visible
-- in smaller windows and with non-default display scaling.
local function hintPosition(x,y,w,h)
 local ok,width,height,zoom=pcall(function()
  local lib=StaticFindObject("/Script/UMG.Default__WidgetLayoutLibrary")
  local size=lib:GetViewportSize(S.world)
  local scale=lib:GetViewportScale(S.world)
  if scale>0 and size.X>0 and size.Y>0 then
   local small=math.min(1,math.max(0,(1080-math.min(size.X*9/16,size.Y))/360))
   return size.X/scale,size.Y/scale,.90+.06*small
  end
 end)
 if ok and width and height then
  -- The toast scales about its centre. Hold the top-right edge in place,
  -- including after an interaction replays its spring.
  local sw,sh=w*zoom,h*zoom
  x=math.max(-width*.5+12,math.min(width*.476-sw,width*.5-sw-20))
  y=math.max(12,math.min(height*.083,height-sh-22))
  return x-(w-sw)*.5,y-(h-sh)*.5,zoom
 end
 return x,y,1
end
-- DawnUI / registry/components/{command-search,toast-stack}.html
-- Native Slate timing for reveal(), --spring and the standard CSS ease curves.
local dawn={}
do
 local function easing(x1,y1,x2,y2)
  local function at(t,a,b) local s=1-t return 3*t*s*(a*s+b*t)+t*t*t end
  local samples={[0]=0,[128]=1}
  for i=1,127 do
   local l,r=0,1
   for _=1,18 do
    local t=(l+r)*.5
    if at(t,x1,x2)<i/128 then l=t else r=t end
   end
   samples[i]=at((l+r)*.5,y1,y2)
  end
  return function(t)
   if t<=0 then return 0 elseif t>=1 then return 1 end
   local x=t*128
   local i=math.floor(x)
   return samples[i]+(samples[i+1]-samples[i])*(x-i)
  end
 end
 dawn.Rise=easing(.34,1.56,.64,1)
 dawn.Fade=easing(.25,.1,.25,1)
 dawn.Row=easing(0,0,.58,1)
end
-- Original UE4 implementation inspired by DawnUI toast-stack and padlock.
-- Required Notice: Copyright 2026 清晨方白晓 (Fang Baixiao in the morning)
-- https://github.com/csuyincs-creator/dawnui/blob/main/LICENSE.md
-- https://polyformproject.org/licenses/noncommercial/1.0.0/
local HINTMASK={lock="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA86400000245494441546843ED9A216F1B411085030B03FB130A03030B0B0303030B0303C30A030B0B0B03C312185818585405458545F7A61A69BD5A3FD9B1D7F3F63291EE930CEC1B7D7A7BB7BB37B6EFE86861E155CCECB3995D03F809E0A1BCEECA67E75CFF2E30B30F6500BF6D0700FE02B831B363F6A404C02980271EC82E003C03F8C2BE5498D905807F1CBE936BF6A6C007C7491D1F70597FE7653DFAEB0CC0779F9E5C5FC835489F969CD0F181ED5A5B6676B5E5AA5F70ED9BE01BCAA63507E02BD76EC3CC4EF86A96F71FB97676007C6B8315BACFFE96413E70DDACF819E6E9E56B8BEBF665D33AF6E9CF75B3E19B018579F629CB753D007824E72DD7CC461950CB15D7F4E23B2C399D5737AA21F89A691394A92AD914366C5A675C331C00976D02E5542AAD5BEBBEE19AE100F841212EB9E650789A02F8C535C399A6E9BE0DE11D0AD71C8AAFB9563C4DD31FAE190E80973684997DE29A08E4363E3E1C0EA0DA6056B09C8F0F677480D1FE9D8C0E30DA5F29EDD8DA8E9981F24DE584F376E3F73796674172FB606936386F372CCC06E7ED462E0C22CF23170691E7910B83C8F3C88541E479E4C220F23C726110791EB930883C8F4AB86AF9A22D962A4F45256C5BBE488BB59EE6F03C1595309BA7A21266F35454C26C9E8A4A98CD535109B3792A2A61364F4525F45BC3CAE1FF69F0F17D594F73789E8A4AE83F0CFB5317E5A98ABDFF1C6554792A726110791EB930883C8F5C18449E472E0C22CF23170691E7910B83C8F3B0301B9CB71B166683F376D37620D9887444955507C2F2B726DA112D2C2CCCC37F4A93CA1D381645B40000000049454E44AE426082",
badge="89504E470D0A1A0A0000000D49484452000000700000007108060000000DBC27EE000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000028749444154785EEDD921535B411885E1C8482412898C8C4422FB139095C8C8B84A646525125989AC4422914864DC399D2F7369275F2943DAC0EC99799F194CF67293B96FF6663799CDF664FB54D2A5A42B49B7F567FC93E7EB27E9ABED95ED45BFDE0761FB780AF6D05F040E4BD2A3A46FB64F7A87BDD99ED73B43D2537F22BC2F491B495F6C1FF52E6F52EF0049F7FDC4F858D38C5CF63EAFB27DC6AC1BC7341B3FF74E2FAA78FD0418432D1E7BAF1DD36D9399373049E7BDDB562D58F8CC1BDF34C1FE5CA1DA5EF783312649373D5EEDF336FD400CEDF7A6BF36E97D1463DB9985B5D7E80720C251C55BF64711E382C54BB0ED6D54D2751F4006497715909F8342D5DAA502F21351B0FA0C44300286236038028623603802862360380286236038028623603802862360380286236038028623603802862360380286236038028623603802862360380286236038028623603802862360380286236038028623603802862360380286236038028623603802862360380286236038028623603802862360380286236038028623603802862360380286236038028623603802862360380286236038028623603802862360380286236038028623603802862360380286236038028623603802862360B899A4C7FE207254C01FFD416490F454016FFA003248BAAF80577D0019247DAF80E77D003156B50A9D4BDAF4114438991549D77D04639374B78D576C2FFA0118DEA75F019985597666DF33DBC7B5AFE807634867BDDF564DCB7E2486B3EADD76D85EF7FFC018EA4B97DEEB456CEEC7337D6336EFADFECAF605FBC361AC7B9F3791B49474DBCF868F51ABCDFAA6AC77D95B2D6EEA64FD09F03E243DD41DB077F86FB64F255DD6AC64CB7138752DA73B5D2D2017FDBABFE62707E9A1124CD264A40000000049454E44AE426082",
ball="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA86400000268494441546843DD9B2D5443310C859148E4241289444E2291482412393987444E4E229148241289442291B81BCE1DB783658FC7DEEFDA7CE7CCAC7B7D4DD3A6499A1D1C0C80991D9AD9D4CCE6FC00580278729F656AD76F8F7C3F5961661300D7001EAC2512FCC6CC4E7CFF7BC3CC2E003CFBC17605C02B85F5EF1B0D00679C713FB0BEA1A09C44FFFEC130B36300F77E2043A3C93CF5E3E9152DC70FFFF231196CD9CADA65812CF0A11F632B68BEBB58C6A190619BF8F13642C2BDF8CE7301C01B6D821FF7CEE4A8398F14D07CB902B8F59DE50A15E1C75F0BADA5EFA400665E8E4AE82601F8F44F970080732FCF1625ECBBBFE07EF4F26C40F7CB3F541AB58E40CE47C2AE0078AFB4AA851A964A2AB518417B892D2DD21BF03F0AC0F4B78033DF5A3A00EED6028E11B88E0DFDD4A4BD23DF1888536AEFD27F1B885956816CDF005850830BDF1085559451B2EFF91F8CFA2960EF39CD5C58595285FD61A180746BC212CA07F5507914F0D137446115002B891A122A2FFA41BFA406AF7D4320E65163C1C4774CA83BB850E816EC3BAA2F298BBD2BBCC35C07BC2A0288C6D55A4069318C47A3CCFC66D546A465BAB13C13DC9011B428ED555F8CAA46A56836B2695594EC7CD76A2F51720ABF32655F05D5EC1FCE9D9563DD849292C1F2C49A15F3A9C222FB74865CB2769516BACEDE6B65531D322A3F972C6D60FA3B474D6AE2BB0997D072CD26BDA83DD76F4DA93C9DBD67C165FC9A199426A8AA7774974EFB6DEEC73308AAC9662DF6280648E772BD873204AAD3BE1BAA7048F726ED8E803E9111BA6498D245AB9C280AA544D8F81ADB1596546909A7BF106C1D33FC2EB52B75491F78BBBEA5235F12271F6800D2A8850000000049454E44AE426082",
toast="89504E470D0A1A0A0000000D49484452000000CE0000004E080600000068AF291C000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000023749444154785EEDDAA1531B4118C6E1486425923FA1B2125989442291C84A5C25128944222B2B914824125959F76E673317A659B8103EC7DCF3CC60B2771793DF7C77CBAD567B6AAD1DB6D6CE925C27F9DDFF1A7C629BDF71929B24E7ADB5A3F1775F96E4BB48588A248F7D408C1DECADB5F655302C559287D6DAF1D8C54EADB593247FC78BC1D2F45BB8B18F37F531359E0C4BD69FEBC74EB6F449339E04ACFD187B599B9E69DC9EC1BC93B19BBE7BD61F868019499E5B6B072FD1B84583FD24B9F87FDADC8F0700AFF5A9B3993647E322B0D3719F3617E3A7C0BC24573D9CDB710198D71F6D7A385EAB810F48F2D4C3791A1780DDFAE600F041C28102E1408170A0403850201C28100E1408070A840305C28102E1408170A0403850201C28100E1408070A840305C28102E1408170A0403850201C28100E1408070A840305C28102E1408170A0403850201C28100E1408070A840305C28102E1408170A0403850201C28100E1408070A840305C28102E1408170A0403850201C28100E1408070A56499EC70F81DD7A38F7E387C0BC3E6C7A3877E302302FC9437FC6B91C178079496EFAC4F9362E00F3929CAE3A1B04B09F247F5B6B5F36E15C8C0700AF25B95A47D3B5D60E4C1DD86D9A36872FE14CF19C8D07025B2EB7A2D9E863683C12584F9BBBB1972D497E8D27C192F5FFDBBC6C08EC92E47A3C1996687A41E0FD6836929C27F9335E089660DA0878FB99E63DBDB4243FA78BC022F437035EED9E554CDBD5A7FD82491EC72F82CF2CC95392DB696779AF60FE011A6284F1F7F9C07D0000000049454E44AE426082",
thin="89504E470D0A1A0A0000000D49484452000000C0000000340806000000DCDF3708000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA864000001FE49444154785EEDDD21531B5114C571646425125989EC4740222B2B919195FD06914824125989AC44562291C8BA7399135E18726702492BCAEEF9FF6630799B8DB967F7ED7B21F7E8E8005575226929E94AD2ADFF0AF88F367528E9BAAABE57D569AFDB7F368AFE77FF70E02392745F553FAAEA53AFE58354D5F938193039921E245DF4BA7E57552D245DF613025324E966EFBB810F94F4AB9F0498B231853FE9F5BE655CF9297ECCD298CEEFBE137875A7BF099813AF18F5BA5F93F4B51F0CCC915735B78A7F4C7D1EFA81C01C49FA5355C7AFAFFECB7E1030679256AF03C05A3FA28CBBC0C2D39FCF7D104820E9CC01F0963110C7AB9E9EFE78970C8823E9CE0160E30B91BCF2C90330A2F91900884500108D00201A0140340280680400D10800A21100442300884600108D00201A0140340280680400D10800A21100442300884600108D00201A014034FF533CBF098A580EC05D7F114820E9D101F8D9078004EE1AE300ACFA0090C0BF8AE8009CF50120C437AF02B939C6631F01023C37C9A0252AD2ACA73F1B4EC2681800A4387D09C008017D021061DD17A0A3473012BCD92BD89DB4D919C65C8D69FEF6D4A7F301AC0A616E5CFCEB9E60FB187702BE22815918D39EB7AFFCDD78266097189326E97AE79C7F1FE36E40233D4C8AA45B495F7A3DFF35EF1578EBD861A0AF183E1A2FDEF88B9D9296BE68F7FADDE5096E967DD448F1EC2E0000000049454E44AE426082",
hint="89504E470D0A1A0A0000000D49484452000000C90000008808060000004DC2CFCC000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA864000002FD49444154785EEDDA217314591486E1C84864241219191989DC9F805C898C8C5B895CB91289442291914824121977CED69D0CA1E600F3915AC4867E9EAA98B99D9E11F7ADDB7DBB4F4E1EA8BB9F55D5CBAA7A5555EFD65FC3FFD497395A557F77F755779FCF39FD4B74F7D93E8A8FF347C06353559FAAEA9FEE7E3AE7FA8375F7E9AAAFAA3ECF2F82C7AEAA6EABEAAFEE7E32E7FE4F599555D5877962F8DDEC57968BD9C051DD7D69F5604BF6ABCA9FB385EF5A81CC13C056AC4DA9D9C481FD259615844DABAAE7B38D9D7593EE1E047691AC85E2DB9DAFEEBE9E07C35655D59B19C87A0E723B0F848DFBFAE0713D289CA3B07507ABC9DA279E07003B4F562017F353E0DE0B37EC70C4EE92ABAA5ECF01E04E55DDAC48BCEA0E3FB0EED757245E7F8723D63D0970844820100904228140241088040291402012084402814820100904228140241088040291402012084402814820100904228140241088040291402012084402814820100904228140241088040291402012084402814820100904228140241088040291402012084402814820100904228140241088040291402012084402814820100904228140241088040291402012084402814820100904228140241088040291402012084402814820100904228140241088040291402012084402814820100904228140241088040291402012084402814820100904228140241088040291402012084402814820100904228140241088040291402012084402814820100904228140241088048293AAFA343F04BE5A91BC9F1F0277AAEAF38AE4CD1C00EE54D58715C9AB3900DCA9AAB72B92E77300B877B576B74EABEA768E003B4F4F96AA7A3D4760EBAAEA6617C8D2DDE7F300A0FFB88FC46A02870E56912FBAFB6CED09CF8361A32E67233B6B799947C2065DCD360E74F7F5FC0FD88AF5707D36F15D1E30B245FBB74F4E670F3FD4DD2F3C3F6143AE67033FA5AA2EAAEADD3C1BFC2ED62ED67AEB64CEFD075B37F4EB64F30BE0B1AAAA8FEB6A69CEF5FFACBB9F55D5CBB5BAD82EE63159F3757F55B436A6CEE7DC3EE65FEF3F291D487E564E0000000049454E44AE426082"}
local Hint={}
function Hint.current(st)
 return st and st.host==S and S.hintState==st and S.map==st.map
    and st.worldId==S.worldId and st.rootId==S.rootId and S.cleanUp~="travel"
end
function Hint.require(st)
 if not Hint.current(st) then error("hint world changed") end
end
local function note(text,samples)
 local st=S.hintState
 Hint.require(st)
 clear()
 Hint.require(st)
 local root=panel()
 Hint.require(st)
 if not valid(root) then return end
 if not S.overlay then
  -- A fallback HUD is borrowed, never owned or removed by the hint.
  local pc=root.GetOwningPlayer and root:GetOwningPlayer()
  if not valid(pc) or pc:GetAddress()~=st.owner then return end
 end
 local lines={}
 for s in text:gmatch("[^/]+") do lines[#lines+1]=s:match("^%s*(.-)%s*$") end
 local n=#lines
 if n==0 then return end
 local long=#lines[1]>7
 local w=samples and 206 or long and 206 or n>1 and 195 or #lines[1]==6 and 196 or 164
 local h=samples and 80 or n>1 and (43+29*n) or 65
 local x,y,zoom=hintPosition(12,72,w,h)
 local function grey(g,a)
  local v=(g/255)^4.45
  return {R=v,G=v,B=v,A=a or 1}
 end
 local dark,white,sub=grey(16),grey(243),grey(176)
 local z=0
 local function add(parent,kind,xx,yy,ww,hh)
  Hint.require(st)
  local cls=st.widgets[kind]
  if not valid(cls) then cls=StaticFindObject("/Script/UMG."..kind) st.widgets[kind]=cls end
  assert(valid(cls) and valid(parent),"hint class or parent")
  local obj=H.GetGameplayStatics():SpawnObject(cls,parent)
  Hint.require(st)
  assert(valid(obj) and valid(parent),"hint "..kind)
  local slot=parent:AddChildToCanvas(obj)
  Hint.require(st)
  assert(valid(slot) and valid(obj),"hint slot")
  if parent==root then slot:SetAnchors({Minimum={X=.5,Y=0},Maximum={X=.5,Y=0}}) slot:SetZOrder(5010)
  else z=z+1 slot:SetZOrder(z) end
  slot:SetPosition({X=xx,Y=yy}) slot:SetSize({X=ww,Y=hh})
  obj:SetVisibility(3)
  return obj
 end
 local p=add(root,"CanvasPanel",x,y,w,h)
 Hint.require(st)
 st.cardScale=zoom
 S.labels[1]=p
 local function caption(xx,yy,ww,size,value,c,align)
  local o=add(p,"TextBlock",xx,yy,ww,math.ceil(size*1.94+6))
  local f=o.Font f.Size=size o:SetFont(f)
  o:SetText(FText(value))
  o:SetJustification(align or 0)
  o:SetColorAndOpacity({SpecifiedColor=c,ColorUseRule=0})
  return o
 end
 local textures,parts=st.textures,{}
 local function image(key,xx,yy,ww,hh,c)
  local o=add(p,"Image",xx,yy,ww,hh)
  local texture=textures[key]
  if not valid(texture) and os.clock()>=(st.textureDue[key] or 0) then
   -- Keep validated textures only within this map. A missing decoder or
   -- unavailable icon must not retry once per duplicate layer.
   st.textureDue[key]=os.clock()+2
   local ok,t=pcall(function()
    local lib=StaticFindObject("/Script/Engine.Default__KismetRenderingLibrary")
    if not valid(lib) or not lib.ImportBufferAsTexture2D then return end
    local arr={}
    for b in HINTMASK[key]:gmatch("..") do arr[#arr+1]=tonumber(b,16) end
    return lib:ImportBufferAsTexture2D(S.world,arr)
   end)
   Hint.require(st)
   if ok and valid(t) then texture=t textures[key]=t st.textureDue[key]=nil end
  end
  assert(valid(o),"missing hint image")
  if valid(texture) then o:SetBrushFromTexture(texture,false)
  elseif key=="lock" then c=grey(0,0) end
  Hint.require(st)
  assert(valid(o),"expired hint image")
  o:SetColorAndOpacity(c)
  return o
 end
 local function piece(i,o) parts[#parts+1]={i=i,o=o} end
 local shape=samples and "toast" or n>1 and "hint" or "thin"
 image(shape,0,3,w,h,grey(0,.18))
 image(shape,0,0,w,h,grey(72))
 image(shape,1,1,w-2,h-2,grey(24))
 local accent={R=1,G=.049,B=.012,A=1}
 if n==1 and not samples then
  piece(0,image("badge",13,16,33,33,grey(239)))
  piece(0,image("lock",19,22,21,21,dark))
  caption(59,7,w-65,11,"密码提示",sub)
 else
  piece(0,image("lock",13,10,17,17,accent))
  caption(36,8,w-44,12,samples and (S.map=="TopFloor" and "颜色  ·  顺序不限" or "颜色顺序") or "密码提示",white)
 end
 if samples then
  for i,t in ipairs(samples) do
   local xx=15+(i-1)*46
   piece(i,image("ball",xx,43,17,17,{R=t[2]^2,G=t[3]^2,B=t[4]^2,A=1}))
   piece(i,caption(xx+20,40,23,13,t[1],white,1))
  end
 else
  for row,value in ipairs(lines) do
   if long then
    piece(1,caption(58,26,w-64,17,value,white))
   else
    local code=value:gsub("%s","")
    local step=n>1 and math.min(26,math.floor((w-60)/#code)) or math.min(27,math.floor((w-67)/#code))
    local left=n>1 and 43+math.floor((w-56-step*#code)/2) or 55
    local top=n>1 and 32+29*(row-1) or 24
    if n>1 then piece(row,caption(13,top+5,24,11,("0%d"):format(row),sub,1)) end
    for i=1,#code do
     local xx=left+(i-1)*step
     piece(i+(row-1)*.8,caption(xx,top,step,n>1 and 16 or 19,code:sub(i,i),white,1))
    end
   end
  end
 end
 Hint.require(st)
 st.parts=parts
end
function Hint.motion(st,now)
 if not Hint.current(st) then return false end
 local pc=controller()
 local w=alive(pc) and pc:GetWorld()
 if not valid(w) or w:GetAddress()~=st.worldId or not valid(w.PersistentLevel)
    or w.PersistentLevel:GetAddress()~=st.rootId or pc:GetAddress()~=st.owner then return false end
 local note=st.labels[1]
 if not valid(note) or not valid(note:GetParent()) or (st.overlay and not valid(st.overlay)) then return false end
 local elapsed=math.max(0,now-st.pillStart)
 local u=math.min(1,elapsed/.55)
 -- DawnUI toast stack, original spring, scale, opacity and stagger.
 local q=1-dawn.Rise(u)
 local k=st.replay and .60 or 1
 local zoom=(st.cardScale or 1)*(1+.04*q)
 note:SetRenderScale({X=zoom,Y=zoom})
 if not Hint.current(st) or not valid(note) then return false end
 note:SetRenderTranslation({X=0,Y=-36*q*k})
 if not Hint.current(st) or not valid(note) then return false end
 note:SetRenderOpacity(1-(1-dawn.Fade(elapsed/.40))*k)
 if st.parts then
  for _,a in ipairs(st.parts) do
   if a.settled~=st.pillStart then
    if not Hint.current(st) or not valid(a.o) then return false end
    local v=math.min(1,math.max(0,(elapsed-.024-a.i*.018)/.19))
    local z=(1-v)^3
    a.o:SetRenderOpacity(1-z*k)
    if a.i==0 then a.o:SetRenderScale({X=1-.19*z,Y=1-.19*z}) end
    a.o:SetRenderTranslation({X=0,Y=6*z*k})
    if v>=1 then a.settled=st.pillStart end
   end
  end
 end
 if u>=1 then st.pillStart=nil st.replay=nil end
 return true
end
local function badge(text)
 note(text)
 log("hint "..text)
end

glyph.F="1f10101e101010" glyph.H="1111111f111111" glyph.M="111b1515111111" glyph.N="11191915131311" glyph.E="1f10101e10101f" glyph.D="1e11111111111e" glyph.K="11121418141211" glyph.J="0702020212120c" glyph.P="1e11111e101010" glyph.U="1111111111110e" glyph.Y="11110a04040404"
glyph["后"]="001000f81f00100010001ffe10001000100017f8140824082408440887f80408"
glyph["室"]="020001007ffe400280043ff8040008201ff0011001003ff801000100fffe0000"
glyph["导"]="00003ff0201020103ff0200420041ffc00200020fffe08200420042000a00040"
glyph["航"]="104020207c0045fc6400540054f0fc90449064905490549244924512550e8a00"
glyph["目"]="00003ff82008200820083ff82008200820083ff820082008200820083ff82008"
glyph["标"]="100011fc10001000fc0013fe3020382055285524922412221422102010a01040"
glyph["队"]="00407c4044404840484050404840484044a044a044a069105110420844044802"
glyph["友"]="020002000200fffe040004000ff00a1012101120214040808140062018186006"
glyph["提"]="100011fc11041104fdfc1104110415fc180033fed0201120113c112052a0247e"
glyph["示"]="00003ff80000000000000000fffe010001001110110821044102810205000200"
glyph["密"]="020001007ffe40028224094028884b141c10e7f001002108210821083ff80008"
glyph["码"]="000001f8fc081008108820883c8864fe6402a402240225fa3c02240220140008"
glyph["菜"]="08200820fffe0820001000f83f001110082001007ffc054009203118c1060100"
glyph["单"]="1010082004403ff8210821083ff8210821083ff801000100fffe010001000100"
glyph["键"]="201020103b7c211441fe7a14a27c2710f97c251025fe22102a10350028fe0000"
glyph["开"]="00007ffc08200820082008200820fffe08200820082008201020102020204020"
glyph["关"]="10100810082000003ff8010001000100fffe010002800280044008203018c006"
glyph["自"]="0100020004001ff01010101010101ff0101010101ff01010101010101ff01010"
glyph["动"]="004000407c40004001fc0044fe4420442044208448844484fd04450402280410"
glyph["无"]="00003ff002000200020002007ffc0480048004800880088010842084407c8000"
glyph["选"]="00402240124013f804400040f7fc11201120112012241224141c280047fe0000"
glyph["择"]="200027f822082110f0a0204021b0264e3040e3f82040204027fc2040a0404040"
glyph["切"]="1000100011fc104410441e44f044104410441244144418841084010402280410"
glyph["换"]="1080108010f81108fa1015fc112419243124d12417fe10501050108851042602"
glyph["绑"]="2100211e211247d25114f11427d821144112f7d24112011a3114c21002100410"
glyph["定"]="020001007ffe4002800400003ff801000100110011f811001100290047fe8000"
glyph["上"]="02000200020002000200020003f80200020002000200020002000200fffe0000"
glyph["下"]="0000fffe02000200020002000240022002100208020802000200020002000200"
glyph["左"]="020002000200fffe04000400040008000ff8108010802080408080803ffe0000"
glyph["右"]="020002000200fffe04000400080008001ff8280848088808080808080ff80808"
glyph["按"]="10401020102013fefa02144410401bfe3088d088110810d01020105050882304"
glyph["保"]="08000bf80a081208120833f83040504097fc10e0115012481444184210401040"
glyph["存"]="04000400fffe0800080013f810103020504097fe104010401040104011401080"
glyph["返"]="0008203c13c01200020003fcf204128812501220125014881504280047fe0000"
glyph["回"]="00003ff82008200827c82448244824482448244827c8200820083ff820080000"
glyph["出"]="0100010021082108210821083ff801080100010041044104410441047ffc0004"
glyph["口"]="000000003ff820082008200820082008200820082008200820083ff820080000"
glyph["门"]="200013fc10044004400440044004400440044004400440044004400440144008"
glyph["梯"]="11081088109011fcfc24102431fc3920552051fe906210a2112a122414201020"
glyph["子"]="00007ff800100020004001800100fffe01000100010001000100010005000200"
glyph["锁"]="102011243ca420a84020bdfc11041124fd241124112411241450188811040202"
glyph["电"]="0100010001003ff82108210821083ff82108210821083ff8210a0102010200fe"
glyph["机"]="100011f011101110fd10111031103910551055109110111211121212120e1400"
glyph["检"]="1040104010a010a0fd10120835f6380054885048924811501110102017fe1000"
glyph["查"]="010001007ffc054009203118c1061ff010101ff010101ff010100000fffe0000"
glyph["点"]="02000200020003fc020002003ff02010201020103ff000002488224442448004"
glyph["物"]="10801080508050fc7d545254905410941c94f124522410441044108411281010"
glyph["品"]="00001ff010101010101010101ff0000000007c7c44444444444444447c7c4444"
glyph["激"]="021044102f9028900fbe88a44fd4541412142fd4e4142788248828942a941122"
glyph["光"]="010021081108091009200100fffe0440044004400440084208421042203ec000"
glyph["仪"]="088008480a481208120831103110511090a010a01040104010a0111012081406"
glyph["颜"]="100008fe7f102220147c7f444454485452544454485451544228442488423082"
glyph["色"]="080008001fe020204040bff82108210821083ff820002002200220021ffe0000"
glyph["红"]="1000100021fc24204420f820102020204020fc20402000201c20e02043fe0000"
glyph["绿"]="100011f82008200849f8f808100823fe4020fa22417400a81924e22240a00040"
glyph["蓝"]="08200820fffe08200480248024fc24a0251000003ff8244824482448fffe0000"
glyph["黄"]="04403ff804400440fffe01001ff0111011101ff0111011101ff0044008201010"
glyph["橙"]="102017a410a81292f914120835f4380257f85208920813f8120811101ffe1000"
glyph["紫"]="088028882ef028842e84f07c020004201fc0018006103ff80108112025104208"
glyph["白"]="0100020004003ff820082008200820083ff8200820082008200820083ff82008"
glyph["黑"]="00003ff82108292825483ff8010001003ff801000100fffe0000488844448444"
glyph["粉"]="101010509450545058881088fd0432fa38485448544890481088108811281210"
glyph["青"]="010001007ffc01003ff80100fffe00001ff010101ff010101ff0101010501020"
glyph["灰"]="040004000400fffe080008800884128412882490294041408220041018086006"
glyph["棕"]="1040102013fe1202fc0011fc3000380057fe5420912811241222142210a01040"
glyph["顺"]="040045fe5420544055fc55045524552455245524552455445450548885040602"
glyph["序"]="010000803ffe200023f8201020a020402ffe2042204420404040404081400080"
glyph["击"]="0100010001003ff8010001000100fffe0100010021082108210821083ff80008"
glyph["未"]="0100010001003ff8010001000100fffe03800540092011102108c10601000100"
glyph["识"]="0000200011fc110401040104f104110411fc1104100014901888110402020402"
glyph["别"]="00047f044104412441247f2410241024ff24112411241124210421044a148408"
glyph["方"]="020001000100fffe04000400040007f004100410041008100810101020a04040"
glyph["向"]="0200040008007ffc4004400447c4444444444444444447c44444400440144008"
glyph["刷"]="00023fc2204220423fd22212221222123fd252525252525293421282020a0204"
glyph["新"]="100008047f78004022401440ff7e084808487f4808482a484948888828881108"
glyph["寻"]="00003ff8000800081ff8000800083ff800200020fffe08200420042000a00040"
glyph["路"]="00407c404478448845507c201050108811065cf85088508850885c88e0f80088"
glyph["米"]="0100210811080910092001007ffc038005400540092011102108c10601000100"
glyph["第"]="20403f7e489085083ff8010801083ff8210021003ffc030405041928e1100100"
glyph["台"]="0200020004000820101020087ffc200400001ff010101010101010101ff01010"
glyph["玩"]="00000000fdfc10001000100013fe7c9010901090109010901d12e112420e0400"
glyph["家"]="020001007ffe400280047ffc02000d08719002a00cc071a006981886e2800100"
glyph["终"]="1080108020f821084b10fca0104020a04318fc0640c000201810e18040600010"
glyph["前"]="101008100820fffe00003e08224822483e48224822483e48220822082a282410"
glyph["往"]="08800840100027fc484008401040304057fc904010401040104010401ffe1000"
glyph["起"]="0800080008f87e0808080808fef80888288028802e842884287c58004ffe8000"
glyph["手"]="001000f83f00010001003ff8010001000100fffe010001000100010005000200"
glyph["其"]="082008207ffc082008200fe0082008200fe008200820fffe0000082010102008"
glyph["他"]="084008400a401258126832c833485e4892481248125812421202120211fe1000"
glyph["扫"]="1000100013fc1004fc041004100415fc18043004d0041004100413fc50042000"
glyph["描"]="1088108813fe1088fc88100011fc152419243124d1fc11241124112451fc2104"
glyph["暗"]="008000407bfc4800490848904ffe780049f84908490849f87908490801f80108"
glyph["区"]="00007ffc4000401044104220414040804140422044104810400040007ffe0000"
glyph["锅"]="200021fc39042104410479fca0202020fbfe22222252228a2b0a3202220a0204"
glyph["炉"]="10801040104015fc59045104510491fc11041100110029002600420044008800"
glyph["房"]="020001003ffc200420043ffc210020803ffc2200220023f84408440888281010"
glyph["格"]="1080108010f81108fb1014a0304038a05518520695f811081108110811f81108"
glyph["距"]="00007dfe4500450045007dfc110411045d04510451fc51005d00e10001fe0000"
glyph["离"]="02000100fffe00001450139014501ff001007ffc420444444fe4442440144008"
glyph["最"]="1ff010101ff010101ff00000fffe22003ef822883e9022502f20f25042880306"
glyph["近"]="0008201c11e01100010001fef110111011101110121012101410280047fe0000"
glyph["跟"]="00007df84508450845f87d08110811f85d445148513051205d10e14801860100"
glyph["随"]="0010781049fe5420524060fc514448444e7c4a446a7c524442544248450048fe"
glyph["等"]="20403f7e4890850801003ff801000100fffe000000207ffc0820042004a00040"
glyph["待"]="08400840104023fc4840084017fe3010501097fe101012101110111010501020"
glyph["中"]="01000100010001003ff8210821082108210821083ff821080100010001000100"

local Route={}
function Route.inCave()
 return S.map=="CaveLevel" or S.map=="Level8"
end
-- A synchronous Blueprint or physics callback can load another level.
-- Never commit an old query, spawn, or completed work item into a new S.
function Route.check(state)
 if state~=S then error("route world changed",0) end
end
function Route.point(p)
 return p and type(p.X)=="number" and type(p.Y)=="number" and type(p.Z)=="number"
    and math.abs(p.X)<1e9 and math.abs(p.Y)<1e9 and math.abs(p.Z)<1e9
end
local function inWorld(a)
 if not valid(a) or not valid(S.world) then return false end
 local w=a:GetWorld()
 return valid(w) and w:GetAddress()==S.world:GetAddress() and not a:IsActorBeingDestroyed()
end
local function refreshTeam()
 local state=S
 if not inWorld(S.pawn) then return end
 if S.ignored and S.teamDue and S.teamDue==S.stepNo and S.capsuleOwner==S.pawn:GetAddress() then return end
 local mine=S.pawn:GetAddress()
 local ids={[mine]=true}
 -- Pawn names change on respawn/possession. The PlayerState is stable within this world.
 local list,keys,byId,rostered={},{},{},{}
 local character=S.teamClass
 if not valid(character) then character=StaticFindObject("/Script/Engine.Character") S.teamClass=character end
 if valid(savedPC) and savedPC.GetAddress then ids[savedPC:GetAddress()]=true end
 local gs=S.world.GameState
 local roster=valid(gs) and gs.PlayerArray
 local retry=false
 if roster and #roster<=32 then
  local function take(i)
   local ps=roster[i]
   if valid(ps) and (not ps.GetWorld or inWorld(ps)) and ps.bIsInactive~=true then
    ids[ps:GetAddress()]=true
    local key=ps:GetFullName()
    rostered[key]=true
    local p=ps.PawnPrivate
    if valid(p) and inWorld(p) and valid(character) and p:IsA(character) then
     local id=p:GetAddress()
     if id~=mine and not ids[id] then
      list[#list+1]=p keys[#list]=key byId[key]=#list
     end
     ids[id]=true
     if valid(p.Controller) then ids[p.Controller:GetAddress()]=true end
    end
   end
  end
  for i=1,#roster do
   if not pcall(take,i) then retry=true end
   Route.check(state)
  end
 end
 S.teamKeys=keys S.teamIndex=byId S.rostered=rostered
 S.teamDue=not retry and S.stepNo or nil
 S.ignored=list S.teamIds=ids
 if not S.radius or S.capsuleOwner~=mine or S.crouch~=S.pawn.bIsCrouched then
  S.crouch=S.pawn.bIsCrouched S.profile=nil
  S.capsuleOwner=mine S.radius=34 S.height=88
  local cap=S.pawn.CapsuleComponent
  if valid(cap) then
   S.radius=math.max(22,math.min(60,cap:GetScaledCapsuleRadius()-.2))
   S.height=math.max(44,math.min(120,cap:GetScaledCapsuleHalfHeight()))
  end
 end
end
-- A dropped item can stay visible and collidable after pickup. Follow its
-- attachment and ownership links, not a proximity test around other players.
Route.ownerTypes={"/Script/Engine.Character","/Script/Engine.PlayerController","/Script/Engine.PlayerState"}
local function carried(a,depth,seen)
 if not valid(a) or (depth or 0)>5 then return false end
 if a.IsActorBeingDestroyed and a:IsActorBeingDestroyed() then return false end
 if a.GetAddress then
  local id=a:GetAddress()
  seen=seen or {}
  if seen[id]~=nil and seen[id]<=(depth or 0) then return false end
  seen[id]=depth or 0
 end
 if S.teamIds and a.GetAddress and S.teamIds[a:GetAddress()] then return true end
 if depth and a.IsA then
  S.ownerTypes=S.ownerTypes or {}
  for _,name in ipairs(Route.ownerTypes) do
   local cls=S.ownerTypes[name]
   if not valid(cls) then cls=StaticFindObject(name) S.ownerTypes[name]=cls end
   if valid(cls) and a:IsA(cls) then return true end
  end
 end
 local parent=a.GetAttachParentActor and a:GetAttachParentActor()
 if valid(parent) and carried(parent,(depth or 0)+1,seen) then return true end
 local owner=a.GetOwner and a:GetOwner()
 if valid(owner) and (not valid(parent) or parent:GetAddress()~=owner:GetAddress()) then
  return carried(owner,(depth or 0)+1,seen)
 end
 return false
end
local zero={R=0,G=0,B=0,A=0}
local system,mathlib
local function interactionIgnore(t)
 if not S.friend and t and t.actor and inWorld(t.actor) then
  local list={table.unpack(S.ignored or {})}
  list[#list+1]=t.actor
  return list
 end
end
-- Results are consumed synchronously. Reuse an empty table per world,
-- clearing all fields before each trace, including a miss after a hit.
local function queryOutput()
 local t=S.queryResult
 if t then for k in pairs(t) do t[k]=nil end
 else t={} S.queryResult=t end
 return t
end
local function ray(a,b,ground,ignore)
 local state=S
 if not system then system=H.GetKismetSystemLibrary() end
 local out=queryOutput()
 local found=system:LineTraceSingle(S.pawn,a,b,0,false,ignore or S.ignored or {},0,out,true,zero,zero,0.0)
 Route.check(state)
 if found then
  -- This UE4SS build reports bStartPenetrating even 90 cm before impact.
  if ground and ((out.Time and out.Time<=0) or (out.ImpactNormal and out.ImpactNormal.Z<.68)) then return end
  local p=out.ImpactPoint and copy(out.ImpactPoint)
  if not Route.point(p) then error("invalid trace result",0) end
  return p
 end
end
local function hit(a,b,ground,ignore)
 local q=ray(a,b,ground,ignore)
 if ground and not q and Route.inCave() and a.X>=115 and a.X<=168 and
    math.abs(a.Y-7280)<41 and a.Z> -344 and b.Z< -345 and
    math.abs(b.X-a.X)<.5 and math.abs(b.Y-a.Y)<.5 and (S.radius or 34)>30 then
  for _,offset in ipairs({25,30}) do
   local l=ray(v(a.X-offset,a.Y,-316),v(a.X-offset,a.Y,-374),true,ignore)
   local r=ray(v(a.X+offset,a.Y,-316),v(a.X+offset,a.Y,-374),true,ignore)
   if l and r and math.abs(l.Z+345)<13 and math.abs(r.Z-l.Z)<8 then
    local z=(l.Z+r.Z)*.5
    if z<a.Z and z>b.Z then return v(a.X,a.Y,z) end
   end
  end
 end
 -- Dark volumes move through this level and can overlap a floor trace
 -- at its origin. Require a real, upward Pawn hit when that happens.
 if not q and ground and S.map=="LightsOut" and system.LineTraceSingleByProfile then
  local out=queryOutput()
  local state=S
  local found=system:LineTraceSingleByProfile(S.pawn,a,b,FName("Pawn"),false,ignore or S.ignored or {},0,out,true,zero,zero,0.0)
  Route.check(state)
  if found and out.Time and out.Time>0 and out.ImpactNormal and out.ImpactNormal.Z>=.68 and Route.point(out.ImpactPoint) then q=copy(out.ImpactPoint) end
 end
 -- The first tread of the return flight and the landing have a small
 -- joint. Require two independent footholds before spanning that joint.
 if ground and S.map=="GarageLevel2" and a.X>1850 and a.X<1970 and math.abs(a.Y-7038)<16 and
    a.Z>2917 and b.Z<2918 and (not q or q.Z<2890) then
  local l=ray(v(a.X,a.Y-25,2955),v(a.X,a.Y-25,2880),true,ignore)
  local r=ray(v(a.X,a.Y+25,2955),v(a.X,a.Y+25,2880),true,ignore)
  if l and r and math.abs(l.Z-2917)<4 and math.abs(l.Z-r.Z)<16 then return v(a.X,a.Y,(l.Z+r.Z)*.5) end
 end
 if ground and S.map=="GarageLevel2" and a.X>1750 and a.X<1860 and a.Y>6745 and a.Y<7000 and
    a.Z>2917 and b.Z<2918 and (not q or q.Z<2900) then
  local l=ray(v(a.X-24,a.Y,2947),v(a.X-24,a.Y,2900),true,ignore)
  local r=ray(v(a.X+24,a.Y,2947),v(a.X+24,a.Y,2900),true,ignore)
  if l and r and math.abs(l.Z-2917)<3 and math.abs(r.Z-2917)<3 then return v(a.X,a.Y,(l.Z+r.Z)*.5) end
 end
 if not ground or S.map~="MiddleFloor" or math.abs(a.X-4290)>13 or math.abs(a.Y-2106)>52 or
    b.Z>3115 or a.Z<3114 or (q and math.abs(q.Z-3114)<3) then return q end
 -- A narrow seam between lift and concrete drops the centre ray. Only
 -- bridge it when both sides still support the same capsule. The body
 -- sweep, including the moving elevator doors, is checked separately.
 local l=ray(v(a.X-19,a.Y,3144),v(a.X-19,a.Y,3098),true,ignore)
 local r=ray(v(a.X+19,a.Y,3144),v(a.X+19,a.Y,3098),true,ignore)
 if l and r and math.abs(l.Z-3114)<3 and math.abs(r.Z-3114)<3 then return v(a.X,a.Y,(l.Z+r.Z)*.5) end
 return q
end
local function floor(p)
 if S.map=="Level10" or S.map=="Level94" or S.map=="LD_WinterPark" then return hit(dz(p,85),dz(p,-125),true) end
 return hit(dz(p,48),dz(p,-94),true)
end
-- Invisible blocking volumes may ignore Visibility. Sweep the player profile
-- as well when exposed by the engine. Keep the existing trace as a fallback.
local function playerSweep(a,b,r,h,ignore)
 return system:CapsuleTraceSingleByProfile(S.pawn,a,b,r,h,S.profile,false,ignore or S.ignored or {},0,queryOutput(),true,zero,zero,0.0)
end
local function clearPath(a,b)
 if not a or not b or math.abs(a.Z-b.Z)>42 then return false end
 local d=dist(a,b)
 if d<.5 then return true end
 if not system then system=H.GetKismetSystemLibrary() end
 local radius=S.radius or 34
 local top=math.max(2*radius+17,(S.height or 88)*2-2)
 -- Garage thresholds use a roughly 20 cm step with a wider Pawn hull
 -- than its visual floor. Don't start a sweep buried in that lip.
 local bottom=(S.map=="MiddleFloor" or S.map=="GarageLevel2") and 23 or S.map=="OceanMap" and 26 or 16
 if S.map=="OceanMap" and a.Y>=340 and b.Y>=340 and a.Y<500 and b.Y<500 and a.X> -1075 and a.X< -800 and b.X> -1075 and b.X< -800 then bottom=40 end
 if S.map=="OceanMap" and a.X>=-1270 and a.X< -780 and b.X>=-1270 and b.X< -780 and
    a.Y>1490 and b.Y>1490 and a.Y<1800 and b.Y<1800 and math.min(a.Z,b.Z)>=-42 then
  bottom=43 -- the stair noses project over the lower tread
 end
 local half=math.max(radius,(top-bottom)*.5)
 local z=bottom+half
 if system.CapsuleTraceSingle then
  local start,finish=dz(a,z),dz(b,z)
  local state=S
  local vis=system:CapsuleTraceSingle(S.pawn,start,finish,radius,half,0,false,S.ignored or {},0,queryOutput(),true,zero,zero,0.0)
  Route.check(state)
  -- The entry curtain blocks Visibility, while the real Pawn can pass.
  if vis and S.map~="LightsOut" then return false end
  if S.profile==nil then
   S.profile=false
   if system.CapsuleTraceSingleByProfile then
    local cap=S.pawn.CapsuleComponent
    local name=valid(cap) and cap.GetCollisionProfileName and cap:GetCollisionProfileName()
    local s=type(name)=="string" and name or (name and name:ToString())
    S.profile=FName((s and s~="None" and s~="Custom" and s~="") and s or "Pawn")
   end
  end
  if S.profile then
   local ok,blocked=pcall(playerSweep,start,finish,radius,half)
   Route.check(state)
   if not ok then S.profile=false log("profile sweep unavailable")
   elseif blocked then return false end
  end
  return not vis or not not S.profile
 end
 local x,y=radius*(a.Y-b.Y)/d,radius*(b.X-a.X)/d
 for _,h in ipairs({32,math.min(88,top-5),top-10}) do
  for _,k in ipairs({0,-1,1}) do
   if hit(v(a.X+x*k,a.Y+y*k,a.Z+h),v(b.X+x*k,b.Y+y*k,b.Z+h)) then return false end
  end
 end
 return true
end
local function supported(a,b)
 local steps=math.ceil(dist(a,b)/30)
 -- Long legs use checkRoute in slices, not an unbounded one-frame sweep.
 if steps>128 then return false end
 for j=1,steps-1 do
  local q=lerp(a,b,j/steps)
  local g=hit(dz(q,36),dz(q,-44),true)
  if not g or math.abs(g.Z-q.Z)>28 then return false end
 end
 return true
end
local function walkable(a,b)
 return clearPath(a,b) and supported(a,b)
end
local function nearFrame(origin,point,wall)
 local t=not S.friend and S.targets and S.targets[S.choice]
 if not t or t.actor or dist(wall,point)>26 or (point.X-t.pos.X)^2+(point.Y-t.pos.Y)^2>25 then return false end
 -- A fixed exit or switch may have its pivot inside the wall. Only allow
 -- a stand-off if the reverse trace also hits before reaching the pivot.
 local reverse=hit(lerp(point,origin,-55/math.max(1,dist(origin,point))),point)
 return reverse and dist(reverse,point)<=38
end
local function contact(a,b)
 if math.abs(a.Z-b.Z)>53 then return false end
 if dist(a,b)<2 then return true end
 local tip=dz(b,70)
 local ignore=interactionIgnore(S.targets[S.choice])
 if S.profile==nil then clearPath(a,b) end
 if S.profile then
  local d=dist(a,b)
  local t=not S.friend and S.targets and S.targets[S.choice]
  local frame=t and not t.actor and (t.name:find("Exit") or t.name:find("Door") or t.name:find("Lock") or t.name:find("KeyTurn"))
  local reach=frame and 24 or 3
  if d>reach then
   local state=S
   local ok,blocked=pcall(playerSweep,dz(a,76),dz(lerp(a,b,1-reach/d),76),1.5,3,ignore)
   Route.check(state)
   if ok and blocked then return false end
  end
 end
 local obstacle=hit(dz(a,70),tip,false,ignore)
 if obstacle and dist(obstacle,tip)>4 and not nearFrame(dz(a,70),tip,obstacle) then return false end
 local upper=hit(dz(a,117),dz(b,117),false,ignore)
 return (not upper or dist(upper,dz(b,117))<=4 or nearFrame(dz(a,117),dz(b,117),upper)) and supported(a,b)
end
local function navPath(a,b)
 if not Route.point(a) or not Route.point(b) then return end
 local state=S
 local function query()
  local n=state.navigation
  if not valid(n) then n=StaticFindObject("/Script/NavigationSystem.Default__NavigationSystemV1") state.navigation=n end
  if not valid(n) then return end
  local path=n:FindPathToLocationSynchronously(state.world,a,b,nil,nil)
  if state~=S or not valid(path) or path:IsPartial() then return end
  local points=path.PathPoints
  local ok,size=pcall(function() return #points end)
  if ok and size>4096 then return end
  local list,invalid={}
  points:ForEach(function(_,item)
   if state~=S or #list>=4096 then invalid=true return true end
   local p=copy(item:get())
   if not Route.point(p) then invalid=true return true end
   if #list==0 or dist(list[#list],p)>.05 then list[#list+1]=p end
  end)
  if not invalid and #list>1 and dist(list[1],a)<205 and dist(list[#list],b)<260 then return list end
 end
 local ok,path=pcall(query)
 Route.check(state)
 if ok then return path end
 -- A missing or unloading navigation mesh still permits the floor planner.
 state.navigation=nil
end

-- Time-sliced A* on floors when the level does not supply a continuous navmesh.
local function nearSegment(p,a,b)
 local x,y,z=b.X-a.X,b.Y-a.Y,b.Z-a.Z
 local t=math.min(1,math.max(0,((p.X-a.X)*x+(p.Y-a.Y)*y+(p.Z-a.Z)*z)/math.max(1,x*x+y*y+z*z)))
 return lerp(a,b,t)
end
-- Close nodes on expansion, not discovery. A cheaper approach can still
-- improve a queued corner. Position keys keep floors in a stack separate.
function Route.pickupApproach(origin,target,left)
 if S.map~="Level0" or S.friend or left<92 or left>156 then return end
 local t=S.targets and S.targets[S.choice]
 if not t or t.name~="LadderPiece" or not t.actor or not inWorld(t.actor)
    or t.id~=S.dest or not t.pos or (t.pos.X-target.X)^2+(t.pos.Y-target.Y)^2>4 then return end
 local reach=math.min(t.reach or 92,92)
 if reach<20 then return end
 for _,gap in ipairs({4,1}) do
  local p=floor(lerp(target,origin,(reach-gap)/left))
  if p and dist(p,target)<reach and walkable(origin,p) and contact(p,target) then return p end
 end
end
local function search(origin,target,repair)
 local state=S
 local outdoor=S.map=="LD_WinterPark" or S.map=="Level10" or S.map=="Level94"
 local cell=Route.inCave() and (repair and 26 or S.fine and 26 or 40) or repair and 36 or (outdoor and (S.fine and 54 or 92) or (S.fine and 34 or 64))
 local pass,passHint
 if not repair and S.map=="LD_WinterPark" and not S.friend then
  local t=S.targets and S.targets[S.choice]
  -- The station and barn sit above a cliff. The approach initially moves
  -- away from the toy. At the barn, heading for the closest wall misses
  -- the entrance. These are search aims, never injected route vertices.
  if t and t.id==S.dest then
   local station=t.name=="Plush_GasStation" and dist(target,v(-3914,6028,1695))<150
   local barn=t.name=="Plush_Barn" and dist(target,v(-14860,8294,1257))<150
   local anchor,tight
   if (station or barn) and (origin.Z<1030 or origin.Y>17500) then
    local approach=origin.Y>14600 or (origin.X> -10100 and origin.Z<880)
    anchor=approach and v(-10850,13450,-350) or v(-11975,11825,1168)
    tight=not approach or dist(origin,anchor)<2600
    passHint="沿坡道前进"
   elseif barn and origin.Y>11530 and origin.Y<14600 and origin.X> -18200 then
    -- The south wall is continuous here. Aim just outside the west door
    -- before asking for a route indoors, including when the door is shut.
    anchor=v(-18416,10841,1179)
    passHint="前往入口"
   elseif barn and (origin.X> -13420 or origin.X< -16240 or origin.Y<7900 or origin.Y>10450) then
    anchor=v(-15725,10075,1204)
    passHint="前往入口"
   end
   if anchor and dist(origin,anchor)>430 then
    local surface=hit(dz(anchor,35),dz(anchor,-35),true)
    if surface and dist(surface,anchor)<30 then
     pass=t.id target=surface
     if tight then cell=S.fine and 36 or 49 end
    end
   end
  end
 end
 local queue,best,closed,ground={},{},{},{}
 local cur,first,count=nil,1,0
 local winter,closest,announced,initial,extendAt
 if not repair and S.map=="LD_WinterPark" and not S.friend then
  local t=S.targets and S.targets[S.choice]
  if t and t.id==S.dest and t.name and (t.name=="PlayparkDoorPortal" or t.name:match("^Plush_")) then
   initial=dist(origin,target)
   if initial>2600 then winter=t.id end
  end
 end
 local function push(n)
  local i=#queue+1
  while i>1 and queue[i//2].f>n.f do queue[i]=queue[i//2] i=i//2 end
  queue[i]=n
 end
 local function pop()
  local n=queue[1] local last=table.remove(queue)
  if #queue>0 then
   local i=1
   while i*2<=#queue do
    local j=i*2
    if queue[j+1] and queue[j+1].f<queue[j].f then j=j+1 end
    if last.f<=queue[j].f then break end
    queue[i]=queue[j] i=j
   end
   queue[i]=last
  end
  return n
 end
 local function key(x,y,z)
  return x*16777216+y*1024+math.floor((z-origin.Z+32)/64)
 end
 local dirs={{1,0},{0,1},{-1,0},{0,-1},{1,1},{1,-1},{-1,1},{-1,-1}}
 local function chain(node)
  local path={}
  for i=node.depth+1,1,-1 do path[i]=node.p node=node.prev end
  return path
 end
 -- The graph only includes floor hits connected by a real capsule sweep.
 -- Keep the job alive while the first leg is visible. Do not extrapolate the
 -- remaining distance across a fence or mark a partial route as the goal.
 local function segment(last)
  if not winter or not closest or closest.depth<13 or S.dest~=winter or S.friend
     or not S.targets or not S.targets[S.choice] or S.targets[S.choice].id~=winter then return end
  local gain=initial-closest.h
  if gain<(last and 1100 or 3200) then return end
  local node=closest
  if not last then
   local limit=announced and announced.g+4900 or 3300
   while node.prev and node.prev.g>limit do node=node.prev end
   if announced then
    -- Only lengthen a displayed prefix along the very same parent chain.
    -- A competing fork must be solved before it can replace the visible route.
    local old=node
    while old and old.depth>announced.depth do old=old.prev end
    if old~=announced or node.g<announced.g+3000 then return end
   end
  end
  if node.depth<10 or node.h>=initial-700 then return end
  if not last then announced=node end
  local path=chain(node)
  path.interim=true path.hint="沿路前进" path.entry=true path.winterLeg=winter
  return path
 end
 local weight=winter and 1.51 or (S.map=="Level0" and not repair) and 1.46 or 1.23
 local function add(p,x,y,cost,parent,dir,id)
  local h=dist(p,target)
  best[id]=cost
  push({p=p,x=x,y=y,g=cost,f=cost+weight*h,h=h,prev=parent,dir=dir,id=id,depth=parent and parent.depth+1 or 0})
 end
 add(origin,0,0,0,nil,nil,0)
 -- A closing gate, a moving pawn or a floor trace which arrives late can
 -- temporarily reject the only useful connection. The large grid would
 -- never revisit that edge before exhausting its 4,200 nodes. Remember
 -- only nearby candidates, local to this job, without resetting the heap.
 local watch,seen,nextProbe,index
 if pass then watch={} seen={} nextProbe=os.clock()+.34 index=0 end
 local function remember(parent,k,x,y,i)
  -- Cover the first displayed leg, including the full walk between barn doors.
  if not watch or parent.g>3300 or seen[k] then return end
  local q=v(origin.X+x*cell,origin.Y+y*cell,parent.p.Z)
  local rank=parent.g+dist(q,target)
  local slot=#watch+1
  if slot>16 then
   slot=1
   for j=2,16 do if watch[j].rank>watch[slot].rank then slot=j end end
   if watch[slot].rank<=rank then return end
   seen[watch[slot].k]=nil
  end
  watch[slot]={parent=parent,x=x,y=y,i=i,k=k,q=q,rank=rank}
  seen[k]=true
 end
 local function retryEdge()
  if not watch or #watch==0 or os.clock()<nextProbe then return false end
  nextProbe=os.clock()+.075
  local t=S.targets and S.targets[S.choice]
  if S~=state or S.dest~=pass or not t or t.id~=pass or S.friend or S.paused or Gate.busy() then return false end
  for _=1,#watch do
   index=index%#watch+1
   local edge=watch[index]
   if not edge.done then
    local prev=edge.parent
    -- Re-read both surface and collision. Cached floor failures and hits
    -- above a removed obstacle must not outlive that obstacle.
    local p=hit(dz(edge.q,46),dz(edge.q,-47),true)
    if p then
     local id=key(edge.x,edge.y,p.Z)
     local cost=prev.g+dist(prev.p,p)+((prev.dir and prev.dir~=edge.i) and 7 or 0)
     if closed[id] or cost>=(best[id] or math.huge) then
      edge.done=true edge.rank=math.huge
     elseif walkable(prev.p,p) then
      Route.check(state)
      ground[edge.k]=p
      add(p,edge.x,edge.y,cost,prev,edge.i,id)
      edge.done=true edge.rank=math.huge
     end
    end
    return true
   end
  end
  return false
 end

 return function()
  Route.check(state)
  -- With fewer frame callbacks a long initial search can otherwise take
  -- many seconds. Allow one more millisecond only on a light frame, never
  -- while following a player, drawing a live line or repairing an edge.
  local now=os.clock()
  local extra=not repair and not S.friend and not S.live and not S.row and
      S.frameGap and S.frameGap>=.013 and S.frameGap<=.04 and now-S.stepStart<.0009
  local deadline=now+(extra and .00165 or .00085)
  -- Charge the slice for physics, not for closed neighbours or cached misses.
  local budget=S.friend and 12 or extra and 32 or 16
  if watch and retryEdge() then
   if os.clock()>=deadline then return false end
   budget=budget-1
  end
  for iteration=1,9 do
   if iteration>1 and os.clock()>=deadline then return false end
   if not cur then
    local skipped=0
    repeat
     if skipped>=32 then
      skipped=0
      if os.clock()>=deadline then cur=nil return false end
     end
     cur=pop()
     if not cur then return true,segment(true) end
     skipped=skipped+1
    until not closed[cur.id] and best[cur.id]==cur.g
    closed[cur.id]=true count=count+1 first=1
    if count>(repair and 640 or 4200) then return true,segment(true) end
    local left=cur.h
    if pass and left<150 and cur.prev and walkable(cur.p,target) then
     local path=chain(cur)
     path.entry=true path.interim=true path.winterLeg=pass path.hint=passHint
     return true,path
    end
    if not pass and not repair and S.map=="LD_WinterPark" and left<=250 then
     local p=Route.winterStand(cur.p,target,left)
     if p then
      local path=chain(cur)
      if dist(cur.p,p)>2 then path[#path+1]=p end
      if #path>1 then path.winterStand=true return true,path end
     end
    end
    if not pass then
    if left<(Route.inCave() and 86 or 460) and Route.caveEdge(cur.p,target) then
     local path=chain(cur)
     if left>2 then path[#path+1]=target end
     return true,path
    end
    if not repair and left>=92 and left<=156 and S.map=="Level0" then
     local closer=Route.pickupApproach(cur.p,target,left)
     if closer then
      local path=chain(cur)
      path[#path+1]=closer
      return true,path
     end
    end
    if not repair and left<92 and contact(cur.p,target) then
     return true,chain(cur)
    end
    end
    if winter and (not closest or left<closest.h) then
     closest=cur
     if left>800 and count>=38 and initial-left>=3200 and
       (not announced or (cur.g>announced.g+3800 and os.clock()>=extendAt)) then
      local p=segment(false)
      extendAt=os.clock()+(p and .62 or .25)
      if p then return false,p end
     end
    end

   end
   for i=first,8 do
    if budget<=0 or (i>first and os.clock()>=deadline) then first=i return false end
    local dir=dirs[i]
    local x,y=cur.x+dir[1],cur.y+dir[2]
    local k=key(x,y,cur.p.Z)
    local p=ground[k]
    if p==nil then
     budget=budget-1
     local q=v(origin.X+x*cell,origin.Y+y*cell,cur.p.Z)
     p=hit(dz(q,46),dz(q,-47),true)
     if not Route.inCave() then ground[k]=p or false end
    end
    if p then
     local id=key(x,y,p.Z)
     if not closed[id] then
      local cost=cur.g+dist(cur.p,p)+((cur.dir and cur.dir~=i) and 7 or 0)
      if cost<(best[id] or math.huge) then
       budget=budget-1
       if Route.caveEdge(cur.p,p) then
        add(p,x,y,cost,cur,i,id)
       elseif watch then
        remember(cur,k,x,y,i)
       end
      end
     end
    elseif watch then
     remember(cur,k,x,y,i)
    end
   end
   cur=nil
  end
  return false
 end
end
local function paint()
 local state=S
 if valid(S.mat) then return end
 local dark=S.map=="LightsOut"
 local source=LoadAsset(dark and "/Game/DirtyLobby/Materials/MI_Glow_Green.MI_Glow_Green" or "/Engine/BasicShapes/BasicShapeMaterial.BasicShapeMaterial")
 Route.check(state)
 if not valid(source) then return end
 local lib=StaticFindObject("/Script/Engine.Default__KismetMaterialLibrary")
 if not valid(lib) then return end
 local mat=lib:CreateDynamicMaterialInstance(S.world,source,FName("None"),0)
 Route.check(state)
 if not valid(mat) then return end
 local color={R=.026,G=.52,B=.62,A=1}
 if dark then
  mat:SetScalarParameterValue(FName("EmissiveValue"),.21)
  mat:SetVectorParameterValue(FName("EmissiveColor"),{R=.14,G=.82,B=.88,A=1})
  mat:SetVectorParameterValue(FName("ColorOnly"),color)
 else mat:SetVectorParameterValue(FName("Color"),color) end
 Route.check(state)
 S.mat=mat
 log("paint "..(dark and "dim" or "matte"))
end
local function hide(n)
 local state=S
 if n==0 then S.live=nil S.walk=nil S.safe=nil S.remaining=nil S.pendingMarks=nil end
 -- A failed spawn can leave a hole in segments. Use drawn keys instead of #.
 for i in pairs(S.drawn or {}) do
  if i>n then
   local obj=S.segments[i]
   if inWorld(obj) then obj:SetActorHiddenInGame(true) Route.check(state) end
   S.drawn[i]=nil
  end
 end
end
local function stroke(i,a,b,width)
 local state=S
 S.drawn=S.drawn or {}
 local last=S.drawn[i]
 local obj=S.segments[i]
 if not inWorld(obj) then
  S.drawn[i]=nil last=nil
  if S.markerRetry and os.clock()<S.markerRetry then return end
  -- Only new actors cost a spawn. Preserve the closest markers immediately.
  if S.spawnStep~=S.stepNo then S.spawnStep=S.stepNo S.spawns=0 end
  local busy=S.stepStart and (S.spawns or 0)>0 and os.clock()-S.stepStart>=.002
  if S.stepNo and (busy or (S.spawns or 0)>=4) then
   S.pendingMarks=S.pendingMarks or {}
   S.pendingMarks[i]={a,b,width}
   return
  end
  if not valid(S.mesh) then
   local mesh=LoadAsset("/Engine/BasicShapes/Cube.Cube")
   Route.check(state)
   S.mesh=mesh
  end
  paint()
  local cls=S.markerClass
  if not valid(cls) then cls=StaticFindObject("/Script/Engine.StaticMeshActor") S.markerClass=cls end
  if not valid(cls) or not valid(S.mesh) or not valid(S.mat) then S.markerRetry=os.clock()+.65 return end
  S.spawns=(S.spawns or 0)+1
  obj=S.world:SpawnActor(cls,a,{})
  Route.check(state)
  if not inWorld(obj) then S.markerRetry=os.clock()+.12 return end
  if obj.bReplicates then obj:SetReplicates(false) Route.check(state) end
  if not alive(obj) then return end
  obj:SetActorEnableCollision(false)
  Route.check(state)
  if not inWorld(obj) then return end
  local m=obj.StaticMeshComponent
  if not valid(m) then obj:K2_DestroyActor() Route.check(state) return end
  local function attached()
   Route.check(state)
   return alive(obj) and valid(m) and valid(obj.StaticMeshComponent) and m:GetAddress()==obj.StaticMeshComponent:GetAddress()
  end
  m:SetMobility(2)
  if not attached() then return end
  m:SetStaticMesh(S.mesh)
  if not attached() then return end
  m:SetMaterial(0,S.mat)
  if not attached() then return end
  m:SetCastShadow(false)
  if not attached() then return end
  pcall(function() m:SetBoundsScale(1.8) end)
  if not attached() then return end
  S.segments[i]=obj
 elseif last and dist(last.a,a)<.8 and dist(last.b,b)<.8 and not obj.bHidden then return end
 mathlib=mathlib or H.GetKismetMathLibrary()
 local rot=mathlib:FindLookAtRotation(a,b)
 Route.check(state)
 if not alive(obj) then return end
 obj:K2_SetActorLocationAndRotation(lerp(a,b,0.5),rot,false,queryOutput(),true)
 Route.check(state)
 if not alive(obj) then return end
 obj:SetActorScale3D(v((dist(a,b)+0.7)/100,width/100,0.014))
 Route.check(state)
 if not alive(obj) then return end
 if not last or obj.bHidden then obj:SetActorHiddenInGame(false) Route.check(state) end
 S.drawn[i]={a=a,b=b}
end
function Route.flush()
 local pending=S.pendingMarks
 if not pending then return end
 S.pendingMarks=nil
 if not S.drawAt or os.clock()-S.drawAt>.16 then return end
 for i=1,16 do
  local m=pending[i]
  if m then stroke(i,m[1],m[2],m[3]) end
 end
end

local lift=3.8
-- Player-foot samples are scoped to one goal and floor. They are candidate
-- waypoints only. The same floor and capsule tests still gate each marker.
local function recordStep(foot)
 local trail=S.history
 if not trail then S.history={copy(foot)} return end
 local d=dist(trail[#trail],foot)
 if d>195 or math.abs(foot.Z-trail[#trail].Z)>64 then S.history={copy(foot)}
 elseif d>=48 then
  if #trail>=52 then table.remove(trail,1) end
  trail[#trail+1]=copy(foot)
 end
end
local function routeAnchor(path,foot)
 local from=math.max(1,(path.cursor or 1)-2)
 local upto=math.min(#path-1,from+20)
 -- Rank with plain vectors first. Never issue a sweep for every single
 -- improvement while approaching a long straight line from far away.
 local best,point,index=216
 local function pick(p,lo,hi,radius)
  local first,second,third
  for i=lo,hi do
   local a,b=path[i],path[i+1]
   if p.X>=math.min(a.X,b.X)-radius and p.X<=math.max(a.X,b.X)+radius
     and p.Y>=math.min(a.Y,b.Y)-radius and p.Y<=math.max(a.Y,b.Y)+radius then
    local q=nearSegment(p,a,b)
    local d=dist(p,q)
    if d<radius and math.abs(q.Z-p.Z)<=55 and (not third or d<third.d) then
     local item={q=q,d=d,i=i}
     if not first or d<first.d then third,second,first=second,first,item
     elseif not second or d<second.d then third,second=second,item
     else third=item end
     if d<.45 then break end
    end
   end
  end
  for _,hit in ipairs({first,second,third}) do
   local g=Route.inCave() and p==foot and dist(hit.q,p)<.5 and p or floor(hit.q)
   if g and math.abs(g.Z-p.Z)<=42 and (dist(p,g)<1 or walkable(p,g)) then return hit.i,g,hit.d end
  end
 end
 index,point,best=pick(foot,from,upto,216)
 if not index and (from>1 or upto<#path-1) then index,point,best=pick(foot,1,#path-1,216) end
 -- Start on a verified point ahead of the projection. Looking straight
 -- across to the nearest point would continuously tug the needle sideways.
 local function lead()
  if best>24 and not S.gClosed and not S.doorGuide then
   local b=path[index+1]
   local len=dist(point,b)
   if len>26 and math.abs(point.Z-b.Z)<14 then
    local f=floor(lerp(point,b,math.min(1,(64+math.min(160,best*.62))/len)))
    if f and walkable(foot,f) then return index,f,dist(foot,f) end
   end
  end
  return index,point,best
 end
 if index then return lead() end
 -- Rejoin the same route on a wide turn, or retrace a few real footsteps
 -- around the corner taken during a multi-frame search. No straight-line
 -- fallback through a wall. Do not edit a preview while a repair owns it.
 if path~=S.route or S.job or #path<2 then return end
 local trail=S.history or {}
 local at=#trail+1
 index,point,best=pick(foot,1,#path-1,610)
 if index then return lead() end
 if not index then
  for j=#trail,1,-1 do
   local p=trail[j]
   local a=j==#trail and foot or trail[j+1]
   if dist(p,a)>195 or math.abs(p.Z-a.Z)>42 then break end
   if j%3==1 or j==#trail then
    index,point,best=pick(p,from,upto,158)
    if index then at=j break end
   end
  end
 end
 if not index then return end
 local link={copy(foot)}
 for j=#trail,at,-1 do
  local q=trail[j]
  if dist(link[#link],q)>5 then link[#link+1]=copy(q) end
 end
 if dist(link[#link],point)>4 then link[#link+1]=point end
 for j=index+1,#path do
  if dist(link[#link],path[j])>2 then link[#link+1]=path[j] end
 end
 if #link<2 or #link>#path+55 then return end
 for k=1,#link do path[k]=link[k] end
 for k=#path,#link+1,-1 do path[k]=nil end
 path.tail=nil path.cursor=1
 S.history={copy(foot)}
 return 1,link[1],0
end

-- A runner often crosses a marker between planning ticks. Consume only
-- the next already displayed segment, leaving the rest in place until
-- the scheduled full trace. Never skip a corner, door, or a failed sweep.
local function passedLeg(a,b,i)
 local n=S.safe and S.safe[i+1]
 if not n then return false end
 local x,y=n.X-b.X,n.Y-b.Y
 local dx,dy=a.X-b.X,a.Y-b.Y
 local along=x*dx+y*dy
 return along>0 and dx*dx+dy*dy<90^2 and (x*dy-y*dx)^2<=48^2*(x*x+y*y)
end
local function slideHead(a)
 local points=S.safe
 if not points or S.blocked or not S.live or not S.glideFrom or not S.drawPath
   or S.preview or S.doorGuide or dist(a,S.glideFrom)>106 then return false end
 local i=S.headIndex or 2
 local b=points[i]
 if not b or dist(b,dz(S.live,-lift))>1 then return false end
 local crossed=(b.X-a.X)*(b.X-S.glideFrom.X)+(b.Y-a.Y)*(b.Y-S.glideFrom.Y)<=0 or passedLeg(a,b,S.headIndex or 2)
 if crossed or dist(a,b)<3 then
  local nextPoint=points[i+1]
  if not nextPoint or dist(a,b)>95 or dist(a,nextPoint)>132 or dist(a,nextPoint)<4 then return false end
  if (nextPoint.X-a.X)*(nextPoint.X-b.X)+(nextPoint.Y-a.Y)*(nextPoint.Y-b.Y)<=0 then return false end
  if not walkable(a,nextPoint) then return false end
  if S.pendingMarks then S.pendingMarks[i]=nil end
  if S.drawn and S.drawn[i] then
   local obj=S.segments[i]
   if not inWorld(obj) then return false end
   local state=S
   obj:SetActorHiddenInGame(true)
   Route.check(state)
   S.drawn[i]=nil
  end
  S.headIndex=i+1
  S.live=dz(nextPoint,lift) S.walk=copy(nextPoint)
 else
  if dist(a,b)>150 or not walkable(a,b) then return false end
 end
 S.glideFrom=copy(a)
 stroke(1,dz(a,lift),S.live,S.width)
 return true
end
local function draw(path,foot,urgent)
 if not urgent and S.live and not S.blocked and inWorld(S.segments[1]) and S.drawPath==path and S.drawFrom and dist(foot,S.drawFrom)<2 and (S.tick==S.drawTime or (S.drawTime and S.tick-S.drawTime<2)) then return true end
 -- Reuse the distant part for at most one planning interval. A tail edit,
 -- first sight of a new route, or any unsafe local join forces a redraw.
 if not urgent and S.drawTime and S.tick-S.drawTime==1 and S.drawPath==path
    and S.drawFrom and S.drawAt and os.clock()-S.drawAt<.16 and dist(foot,S.drawFrom)<105
    and inWorld(S.segments[1]) and slideHead(foot) then return true end
 S.headIndex=2 S.drawAt=os.clock() S.pendingMarks=nil
 local start,anchor,offset=routeAnchor(path,foot)
 local staged={foot}
 local mapNext
 local arrows={}
 local bad=nil
 local width=S.map=="LightsOut" and 2.6 or 3.6
 local function append(p)
  local prev=staged[#staged]
  if not p then return false end
  local epsilon=(Route.inCave() or S.map=="BoilerRoom" or S.map=="LightsOut") and .55 or 4
  if (prev.X-p.X)^2+(prev.Y-p.Y)^2<epsilon^2 and math.abs(prev.Z-p.Z)<25 then return true end
  if not walkable(prev,p) then return false end
  staged[#staged+1]=p
  return true
 end
 if not start then
  bad={lost=true}
 else
  path.cursor=start
  if not path.tail then
   path.tail={[#path]=0}
   for j=#path-1,1,-1 do path.tail[j]=path.tail[j+1]+dist(path[j],path[j+1]) end
  end
  -- If just beside the route, aim along the corridor, not sideways at
  -- the nearest projection. append() retries via the anchor at a corner.
  if offset>24 then
   local pieces=math.ceil(offset/(Route.inCave() and 36 or 78))
   for j=1,pieces-1 do
    local p=floor(lerp(foot,anchor,j/pieces))
    if not p or not append(p) then bad={lost=true} break end
   end
   if not bad and not append(anchor) then bad={lost=true} end
  end
  for i=start+1,#path do
   if bad then break end
   local a,b=path[i-1],path[i]
   local length=math.max(1,dist(a,b))
   local steps=math.max(1,math.ceil(length/(Route.inCave() and 36 or S.map=="GarageLevel2" and 62 or 86)))
   local k0=i==start+1 and math.floor(dist(a,anchor)*steps/length)+1 or 1
   for k=k0,steps do
    local q=lerp(a,b,k/steps)
    local g=floor(q)
    local before=#staged
    if not append(g) then
     -- The projected connector may matter at a tight inner corner.
     if before~=1 or offset<.5 or not append(anchor) or not append(g) then
      bad={edge=i,k=k,steps=steps,point=q}
      break
     end
    end
    if #staged>before then
     mapNext=k==steps and i+1 or i
     local back=(125-(path.tail[i]+length*(1-k/steps)))%305
     if back<dist(staged[#staged-1],staged[#staged])-18 then arrows[#staged]=back end
    end
    if #staged>=11 then break end
   end
   if bad or #staged>=11 then break end
  end
 end
 local doorBlock=bad and bad.point and S.gClosed and dist(S.gClosed,bad.point)<145
 if bad and not doorBlock then
  -- Keep some distance from the new obstruction while finding a detour.
  local cut=0
  while #staged>1 and cut<90 do
   cut=cut+dist(staged[#staged],staged[#staged-1])
   table.remove(staged)
  end
 end
 S.blocked=bad S.blockedNear=bad and dist(foot,staged[#staged])<165
 S.drawPath=path S.drawFrom=copy(foot) S.drawTime=S.tick
 S.live=nil S.walk=nil S.remaining=nil
 if #staged<2 or (S.blockedNear and not doorBlock) or (doorBlock and dist(S.gClosed,foot)<108) then
  hide(0)
  return false
 end
 -- Commit only after checking every displayed segment. Recycle actors
 -- without clearing a safe prefix between consecutive route updates.
 S.safe=staged S.mapNext=mapNext
 if not bad and path~=S.preview and start and not S.doorGuide then
  S.remaining=dist(foot,anchor)+dist(anchor,path[start+1])+path.tail[start+1]
 end
 local n=0
 for j=2,#staged do
  local a,b=staged[j-1],staged[j]
  n=n+1 stroke(n,dz(a,lift),dz(b,lift),width)
  if j==2 then S.live=dz(b,lift) S.width=width S.glideFrom=copy(foot) end
  if not S.walk and dist(foot,b)>=42 and (j==2 or walkable(foot,b)) then S.walk=copy(b) end
 end
 -- A short stair tread can pass beneath the player between ticks.
 -- Prefer a reachable direction on the next tread to a marker at our heels.
 if (S.map=="GarageLevel2" or S.map=="OceanMap") and not S.walk and #staged>=3 then
  for j=3,#staged do
   local b=staged[j]
   if (b.X-foot.X)^2+(b.Y-foot.Y)^2>=16^2 and walkable(foot,b) then S.walk=copy(b) break end
  end
 end
 for j=2,#staged do
  local back=arrows[j]
  if back and n<=14 then
   local a,b=staged[j-1],staged[j]
   local d=dist(a,b)
   local tip=dz(lerp(b,a,back/d),lift+.22)
   local base=dz(lerp(b,a,(back+14)/d),lift+.22)
   for side=-1,1,2 do
    n=n+1
    stroke(n,tip,v(base.X+side*8*(b.Y-a.Y)/d,base.Y-side*8*(b.X-a.X)/d,base.Z),width)
   end
  end
 end
 hide(n)
 return not bad
end
local stopPlan
-- Ground the two endpoints with the same first-hit test. A long ray may
-- see the next storey through a hole. It is only eligible during a jump
-- when it continues the same verified surface. Never invent a floor.
local function runnerFloor(pos,remote,pawn)
 local key=remote and "peerFloor" or "ownFloor"
 if not Route.point(pos) or not inWorld(pawn) then S[key]=nil return nil,"lost" end
 local prev=S[key]
 local owner=pawn:GetAddress()
 local now=os.clock()
 local height=remote and 88 or (S.height or 88)
 if remote then
  local cap=pawn.CapsuleComponent
  if valid(cap) then height=math.max(44,math.min(120,cap:GetScaledCapsuleHalfHeight())) end
 end
 local moved=prev and ((pos.X-prev.floor.X)^2+(pos.Y-prev.floor.Y)^2) or 0
 local reset=prev and (prev.owner~=owner or (remote and prev.id~=S.friend) or moved>460^2 or now-prev.at>.8)
 if reset then prev=nil S[key]=nil end
 local g=hit(pos,dz(pos,-(height+425)),true)
 if not g and Route.inCave() and not remote and not S.friend then g=Route.caveFoot(pos,height) end
 if not g then
  -- Freeze only an already checked line. Do not extend it toward a
  -- missing hit or use a remembered plane as a new search origin.
  if prev and now-prev.at<=.30 and moved<=245^2 and pos.Z>prev.floor.Z+12 and pos.Z<=prev.floor.Z+height+425 then
   return nil,"hold"
  end
  S[key]=nil
  return nil,"lost"
 end
 local air=pos.Z-g.Z>height+32
 -- At 10 Hz a rapid jumper may never be sampled exactly at landing.
 -- A fresh route may start from a close, real hit during that low arc.
 -- This never joins two floors or reuses a previous path across a drop.
 if air and (prev or pos.Z-g.Z>height+96) then
  if not prev or now-prev.at>.40 or moved>290^2 or math.abs(g.Z-prev.floor.Z)>42 or
     (moved>24^2 and not walkable(prev.floor,g)) then
   S[key]=nil
   return nil,"lost"
  end
 elseif prev and math.abs(g.Z-prev.floor.Z)>85 then
  -- Genuine landing on another floor. Start a fresh route.
  reset=true
 end
 local sample=prev or {}
 sample.owner=owner sample.id=remote and S.friend or nil sample.floor=g sample.at=now
 S[key]=sample
 return g,reset and "reset" or nil
end
local function glide(pos)
 if not S.live or not inWorld(S.segments[1]) or not S.base or not S.glideFrom then return end
 local before=S
 local p=pos or S.pawn:K2_GetActorLocation()
 if not Route.point(p) then stopPlan() hide(0) S.base=nil return end
 if S.pendingMarks and dist(p,S.glideFrom)<165 then
  Route.flush()
  if before~=S or not S.live or not S.base or not S.glideFrom then return end
 end
 if (p.X-S.glideFrom.X)^2+(p.Y-S.glideFrom.Y)^2<(S.friend and 16 or 4) and
    math.abs(p.Z-S.base.Z)<=(S.height or 88)+32 then return end
 -- A stationary marker needs no sweeps. Refresh the roster immediately
 -- before moving, never keep peer UObject references between passes.
 refreshTeam()
 if before~=S or not S.ignored then return end
 local a,state=runnerFloor(p,false,S.pawn)
 if state=="hold" then return end
 if not a or state=="reset" then
  stopPlan() hide(0) S.base=nil S.urgent=true return
 end
 S.base=a
 if dist(a,S.glideFrom)<(S.friend and 4 or 2) then return end
 local b=dz(S.live,-lift)
 local crossed=(b.X-a.X)*(b.X-S.glideFrom.X)+(b.Y-a.Y)*(b.Y-S.glideFrom.Y)<=0 or passedLeg(a,b,S.headIndex or 2)
 if (crossed or dist(a,b)<3) and slideHead(a) then return end
 if crossed or dist(a,b)<3 or dist(a,S.glideFrom)>135 or dist(a,b)>185 or not walkable(a,b) then
  local path=S.drawPath or S.route or S.preview
  if not path then hide(0) S.urgent=true return end
  if not draw(path,a,true) then S.urgent=true end
  return
 end
 S.glideFrom=copy(a)
 stroke(1,dz(a,lift),S.live,S.width)
end
local lights={}
for x,y in ("-703 -46;-130 0;0 0;100 0;100 160;60 320;100 360;260 2040;460 2400;500 3120;1100 3760;1220 5000;1500 5440;2220 5640;2820 6280;3020 6440;3380 6680;3460 6800;3590 7145;4185 7495;4399 7620;5850 7600;6000 7450;6000 5500;6150 5400;6450 5450;6950 6150;7050 6250;7250 6300;7400 6250;7700 6250;7800 6350;8200 6350;8550 5900;8600 5550;8750 5500;10000 5350;10050 5200;10000 4700;9750 4450;9750 4000;9800 3950;10100 3950;10850 4700;11550 4700;11600 4600;11700 4050;11800 4050;12300 4900;12700 4750;12950 4000;13050 2900;13200 2800;14450 3150;14550 3350;14752 3376;14987 3462;15175 3525"):gmatch("([%-0-9]+) ([%-0-9]+)") do lights[#lights+1]=v(tonumber(x),tonumber(y),0) end
local function project(foot)
 local choices={}
 for i=2,#lights do
  local a,b=lights[i-1],lights[i]
  local x,y=b.X-a.X,b.Y-a.Y
  local t=math.min(1,math.max(0,((foot.X-a.X)*x+(foot.Y-a.Y)*y)/math.max(1,x*x+y*y)))
  local p=lerp(a,b,t)
  local d=dist(foot,p)
  if d<700 then choices[#choices+1]={p=p,d=d,i=i} end
 end
 table.sort(choices,function(a,b)return a.d<b.d or (a.d==b.d and a.i<b.i) end)
 for _,c in ipairs(choices) do
  if c.d<30 or not hit(dz(foot,63),dz(c.p,63)) or walkable(foot,c.p) then return c.p,c.i,c.d end
 end
 return nil,nil,math.huge
end
local function lightRoute(foot,goal)
 local anchor,i,d=project(foot)
 if not anchor then return end
 local endpt,finish,far=project(goal)
 if not endpt or far>450 then return end
 local path={foot}
 if d>12 then path[#path+1]=anchor end
 if i<finish then for j=i,finish-1 do path[#path+1]=lights[j] end
 elseif i>finish then for j=i-1,finish,-1 do path[#path+1]=lights[j] end end
 path[#path+1]=endpt
 if far>20 then path[#path+1]=goal end
 return path
end
U={order={"menu","up","down","left","right","panel","fire","reload","inspect"},
 defaults={"M","O","P","Comma","Period","B","LeftMouseButton","R","Y"},value={},names={},allowed={},keys={},code={},
 titles={"菜单键","上移","下移","向左","向右","武器面板","射击","换弹","检视"},
 short={LeftMouseButton="LMB",Comma=",",Period=".",Slash="/",Semicolon=";",Apostrophe="'",LeftBracket="[",RightBracket="]",Backslash="\\",Hyphen="-",Equals="=",PageUp="PGUP",PageDown="PGDN",Delete="DEL"},
 presets={{"M","N","L","F6","Home"},{"O","I","K","N","U"},{"P","J","L","H","N"},{"Comma","J","H","K","LeftBracket"},{"Period","L","K","N","RightBracket"},
 {"B","G","H","N","F6"},{"LeftMouseButton","G","H","J","K"},{"R","T","U","G","H"},{"Y","U","X","Z","L"}}}
do
 local root=(debug.getinfo(1,"S").source:match("^@(.+[\\/])") or "./")
 U.path=root.."ETBControls.ini"
 U.order[10]="room" U.defaults[10]="F1" U.titles[10]="房间管理"
 local function add(name,code)
  U.names[#U.names+1]=name U.allowed[name]=true U.code[name]=code or name
 end
 for i=65,90 do add(string.char(i)) end
 for i,n in ipairs({"Zero","One","Two","Three","Four","Five","Six","Seven","Eight","Nine"}) do
  add(n,n:upper()) U.short[n]=tostring(i-1)
 end
 for i=1,12 do add("F"..i) end
 local oems={Comma="OEM_COMMA",Period="OEM_PERIOD",Slash="OEM_TWO",Semicolon="OEM_ONE",Apostrophe="OEM_SEVEN",
  LeftBracket="OEM_FOUR",RightBracket="OEM_SIX",Backslash="OEM_FIVE",Hyphen="OEM_MINUS",Equals="OEM_PLUS",
  Home="HOME",End="END",PageUp="PAGE_UP",PageDown="PAGE_DOWN",Delete="DEL"}
 for k,v in pairs(oems) do add(k,v) end
 U.allowed.LeftMouseButton=true
 U.reserved={F1=true,F3=true,Insert=true}
 U.stock={}
 for _,k in ipairs({"W","A","S","D","Q","E","F","I","V","C","One","Two","Three"}) do U.stock[k]=true end
 local function read(p)
  local f=io.open(p,"r") if not f then return end
  local s=f:read("*a") f:close() return s
 end
 local function loadProfile(data)
  if not data then return end
  local saved,used,values={},{},{}
  for k,v in data:gmatch("([a-z]+)=([A-Za-z0-9]+)") do saved[k]=v end
  if saved.keymap~="2" and saved.reload=="T" then
   if saved.fire=="R" then saved.fire="LeftMouseButton" end
   local free=true
   for _,name in ipairs(U.order) do if saved[name]=="R" then free=false end end
   if saved.fire=="LeftMouseButton" and free then saved.reload="R" end
  end
  if saved.room==nil then saved.room="F1" end
  for i,k in ipairs(U.order) do
   local v=saved[k]
   if (v=="LeftMouseButton" and i~=7) or not v or not U.allowed[v] or used[v] or (v=="M" and i~=1) or (U.reserved[v] and not (i==10 and v=="F1")) then return end
   used[v]=true values[i]=v
  end
  return values
 end
 U.value=loadProfile(read(U.path)) or loadProfile(read(U.path..".bak"))
 if not U.value then
  U.value={}
  for i,k in ipairs(U.defaults) do U.value[i]=k end
  local old=(read(root.."GuideKey.ini") or ""):match("^([%w]+)")
  if old=="HOME" then old="Home" elseif old=="END" then old="End" end
  if old and (old=="N" or old=="Home" or old=="End" or old:match("^F[4-9]$")) then U.value[1]=old end
  local oldReload=read(root.."../../GaiaRifle/Scripts/reload.ini") or ""
  local prev=oldReload:sub(1,1)
  if #prev>0 and ("RTUGHJKL"):find(prev,1,true) and (prev~="T" or oldReload:match("^T\r?\nkeymap=2%s*$")) then U.value[8]=prev end
 end
 function U.persist(values)
  local lines={}
  for i,k in ipairs(U.order) do lines[i]=k.."="..values[i] end
  local data=table.concat(lines,"\n").."\nkeymap=2\n"
  if not loadProfile(data) then return false end
  local function write(path,s)
   local f=io.open(path,"w") if not f then return false end
   local good=f:write(s) local closed=f:close()
   return good and closed and read(path)==s
  end
  local prev=read(U.path)
  if prev==data then return true end
  if loadProfile(prev) and not write(U.path..".bak",prev) then return false end
  if write(U.path,data) then return true end
  if prev then write(U.path,prev) end
  return false
 end
 function U.get(name)
  if not ModRef then return nil end
  local ok,v=pcall(function() return ModRef:GetSharedVariable(name) end)
  if ok then return v end
 end
 function U.set(name,v)
  if ModRef then pcall(function() ModRef:SetSharedVariable(name,v) end) end
 end
 U.set("ETBGuideReady",1)
 U.set("ETBGuideMenuOpen",false)
 U.set("ETBGaiaSettingsRequested",false)
 function U.key(k) return U.short[k] or k:upper() end
end

local hintsOn=true
stopPlan=function()
 S.cave=nil
 S.recovery=nil S.checkPath=nil S.gridAim=nil
 S.history=nil S.arrived=nil S.pendingMarks=nil
 S.preview=nil S.plannedFrom=nil S.walk=nil S.drawPath=nil S.drawFrom=nil S.blockedNear=nil S.blocked=nil
 S.gClosed=nil S.gDoors=nil S.doorGuide=nil S.previewUntil=nil S.checking=nil S.remaining=nil S.safe=nil S.repair=nil
 S.job=nil S.route=nil S.live=nil S.nextTry=nil S.dest=nil S.lastGoal=nil S.retryFrom=nil S.forceGrid=nil
 S.fine=false S.urgent=nil
 S.winterNear=nil S.winterAt=nil
end
local function teammates()
 local out={}
 if not valid(S.pawn) or not valid(S.world) then return out end
 refreshTeam()
 for i,p in ipairs(S.ignored or {}) do
  if inWorld(p) and p.bIsDead~=true then
   local pos=copy(p:K2_GetActorLocation())
   if Route.point(pos) then out[#out+1]={id=S.teamKeys[i],name="队友",pos=pos,index=i} end
  end
 end
 return out
end
 glyph["娃"]="00000000204020407bf8484048404ffc4840504033f838406c4087fc00000000"
 glyph["零"]="000000007ff802007ff84208796802800e403130dfec00400f8001c000000000"
 glyph["件"]="0000000010403240224027fc6440e840a0402ffc204020402040204000000000"
 glyph["钥"]="0000000023f87a084208fbf822082208fa0823f82a0836082408087800000000"
 glyph["匙"]="000000003e4022403e48225822603e400240ff4448484f78680078008ffc0000"
 glyph["壁"]="000000007e6042fc7e8842507ffc6220bef8a22001007ff80100fffc00000000"
 glyph["炉"]="0000000020802040a7f8a6086a086a0823f8320832004c004400880000000000"
 glyph["灯"]="0000000023fc2020a420a420682068202020302078204820442083e000000000"
 glyph["阵"]="000000007880490057f85200544057f8484048404ff878404040404000000000"
 glyph["农"]="0000000001007ff8420846080510093019e038806840c8200b180e0810000000"
 glyph["场"]="0000000027f8203020c0fb0027f8212829283268624884880988027800000000"
 glyph["阀"]="0000000027f8100845c8496849e85f08692849c849a84ec84808403800000000"
 glyph["配"]="000000007f78140814087f0855785548674041407f4441447f44417800000000"
 glyph["箱"]="0000000010403efc28a0451013f87e081bf83e0857f8520813f8120800000000"
 glyph["钮"]="0000000027f0411079108110791027f02110f91021102910311027f800000000"

 glyph["画"]="00000000fffc00004fc849484fc8494849484fc8484840087ff8000800000000"
 glyph["交"]="00000000020001007ff8088010606870ccc80480030007001cc0603800000000"
 glyph["飞"]="00000000ff00011801300140018001c0013001080100008400cc007800000000"
 glyph["蛾"]="0000000010a013387d2c57fc552055247da85330153015641db4e71800000000"
 glyph["喷"]="0000000000407bf8484049104ffc49104bf84a084a48784041b80e0c00000000"
 glyph["雾"]="000000003ff002007ff85a083ff0486007801ce0e41c3ff00c1071f000000000"
 glyph["撬"]="0000000027f82080f7fc208421fc3e18e3602e3c23602e3c2364e43c00000000"
 glyph["棍"]="0000000027f82408fff8240837f868006444a758a46024442744267800000000"
 glyph["通"]="0000000047f8223011c007f8e48827f8248827f8248824f850008ffc00000000"
 glyph["风"]="000000003ff020102850249027902310231024902c5428345014400800000000"
 glyph["售"]="0000000013003ff821007ff0a1003ff021003ff8201020103ff0201000000000"
 glyph["货"]="00000000088810b063c4ae8420f800003ff020102110219006f0780c00000000"
 glyph["摄"]="000000002ff82410f7f0241037f06410aff820102ff82e482730f8fc00000000"
 glyph["像"]="00000000130033e024602ff86448e7f8a1882ed023702ce823242dc000000000"
 glyph["头"]="000000001100090025001100090001007ffc0100038006601818600c00000000"
 glyph["视"]="0000000023f812087a480a4832483a486e48626820e021a423242c3c00000000"
 glyph["录"]="000000001ff000101ff000107ffc0100210811900be00d6031304f0c00000000"
 glyph["带"]="0000000011207ff8112000007ff841083ff02110211021102170010000000000"
 glyph["传"]="00000000108037f8210021006ffce200a3f82018263021e02060203000000000"
 glyph["地"]="00000000204022402278fbe826482248224822782a447244c20403f800000000"
 glyph["图"]="000000007ff844084fe8586866c843887c78460841885c0843c87ff840080000"
 glyph["绳"]="0000000023f022104a105bf0f08027f8248847f87c8807f83c84608400780000"
 glyph["索"]="0000000001007ff801007ff844c85f8802600c303ff809403130cf0800000000"
 glyph["推"]="0000000021402220fffc24402ffc2c407440a7fc2440244027fce40000000000"
 glyph["块"]="000000002100210027f0f910211021102ff821803a80c6400c20181800000000"
 glyph["过"]="000000004020202017fc00206420222022202120202021e050008ffc00000000"
 glyph["山"]="0000000002000200421042104210421042104210421042107ff0001000000000"
 glyph["车"]="00000000040008007ff81000110021003ff001000100fffc0100010000000000"
 glyph["船"]="0000000010f07c9044907590461cfc0045f865085508450885f8bd0800000000"
 glyph["塔"]="00000000211027fc2110f84021a027182df420003bf8e20803f8020800000000"
 glyph["盔"]="000000000800fff81000289024a043609c1800003ff024902490fff800000000"
 glyph["控"]="000000002080204027f8f408213026183c04e7f8208020802080eff800000000"
 glyph["制"]="00000000280868487f48c8488848ffc808487f48494849084f08087800000000"
 glyph["板"]="00000000200427fcfc00240027f875086d10a490a4e02c6028b0330c00000000"
 glyph["拉"]="000000002080204027f8f800221022103a20e120212021402040eff800000000"
 glyph["杆"]="0000000013fc10407c40104038403ffc34405040504010401040104000000000"
 glyph["锯"]="0000000027f864087c0847f87448244027fcfc4025f825083508690809f80000"
 glyph["票"]="00000000fffc04807ff844887ff800007ff80000fffc19607138cf0c00000000"
 glyph["刀"]="000000007ff00410041004100410041008100810101030106010c1e000000000"
 glyph["卡"]="000000000200020003f802000200fffc02000380026002180200020000000000"
 glyph["救"]="0000000014401240fefc108853907590159018f03460d26010f0119872000000"
 glyph["援"]="00000000201c27e0fa88225027fc290077fca10023f827902ce0e7bc00000000"
 glyph["座"]="00000000010000807ffc408048905cb876ec40805ff84080c080bffc00000000"
 glyph["椅"]="00000000208027f0f9802360261077f86810a790a4902790241020f000000000"
 glyph["具"]="000000003ff020103ff020103ff020103ff02010fffc00001ce0e01c00000000"
 glyph["相"]="0000000023f82208fa0823f862087a08e3f8a2082208220823f8220800000000"
 glyph["照"]="000000007bf8488849887b78480049fc790449fc000028904cc8844400000000"
 glyph["片"]="000000001040104010401ffc100010001fe01020102020202020402000000000"
 glyph["放"]="00000000104008c01080fdfc210823083c9024b02460446044d09f0c00000000"
 glyph["补"]="00000000208010800080f88010e026b06c98b884248020802080208000000000"
 glyph["给"]="00000000218041c05260a430eff8400047f0f41004103410c7f0041000000000"
 glyph["站"]="000000002040304010407c7c044048404bf82a0832081e08e3f8020800000000"
 glyph["水"]="00000000020002000208fb300b60128012c0324022304218820c1e0000000000"
 glyph["瓶"]="0000000047f83880fc8028f02910ff90295029302914691449748b9c00000000"
 glyph["脑"]="00000000788048404bfc780049104ae84a487ae84b184a08cbf8b80800000000"
 glyph["球"]="00000000f8a0209027f82080fc8822d021e021a022b03c98c08c038000000000"
 glyph["投"]="0000000023e02220f22024382c0037f0e2102220214020802360ec1800000000"
 glyph["花"]="0000000008407ffc084000000888109010e030c053841684108410f800000000"
 glyph["盆"]="00000000048008403030dfec0420082071e000003ff024902490fffc00000000"
 glyph["软"]="00000000088011807dfc21042a4848407e4008400fa078b009180a0c00000000"
 glyph["盘"]="0000000002001ff0121011107ffc161031f040003ff024902490fffc00000000"
 glyph["牛"]="00000000090011001ff821002100410001007ffc010001000100010000000000"
 glyph["奶"]="0000000027f02110f9304920493849085108720832082a08440888f000000000"
 glyph["底"]="0000000001803ffc200027f02440244027fc244024c0272445b4485800000000"
 glyph["打"]="00000000100013f87c201020102014203820502010201020102071e000000000"
 glyph["字"]="00000000020001007ff840081fe000400080fff80100010001000f0000000000"
 glyph["踏"]="0000000078404bcc48f07b5057cc10005ff8520853f85e08e3f8020800000000"
 glyph["源"]="000000008ffc48402bf88a084bf82a080bf8484059505248b248a5c400000000"
 glyph["送"]="000000004210216017f8008060802ffc208021e023302c0870009ffc00000000"

local uiNames={["Painting"]="画",["Dumbwaiter"]="交换台",["Moths"]="飞蛾",["DroppedItem_BugSpray"]="喷雾",["DroppedItem_Crowbar"]="撬棍",["Vent"]="通风口",["VendingMachine"]="售货机",["SecurityCam"]="摄像头",["CameraButton"]="按钮",["TV"]="电视",["@Tape_BP"]="录像带",["Morse_Lamp"]="上传",["LevelMap"]="地图",["Old_WindTurbine"]="风机",["Level94Rope"]="绳索",["Pushable"]="推块",["PushableManager"]="推块",["RollerCoaster"]="过山车",["ConnectorValve"]="阀门",["RowBoat"]="船",["Lighthouse"]="灯塔",["DroppedItem_DivingHelmet"]="头盔",["ControlPanel"]="控制板",["Gate_Lever"]="拉杆",["DroppedItem_Chainsaw"]="锯",["DroppedItem_Chainsaw_Fast"]="锯",["Timed_Lever"]="拉杆",["DroppedItem_Ticket"]="票",["CardScanner"]="扫描",["DroppedItem_Knife"]="刀",["DroppedItem_Rope"]="绳索",["Grassrooms_Lever"]="拉杆",["Grassrooms_Floor_Lever"]="拉杆",["Construction_Lift"]="电梯",["Keycard_AP"]="门卡",["CardReader_AP"]="扫描",["CarryablePartyPooper"]="救援",["PartyChair"]="座椅",["DroppedItem_Toy"]="玩具",["DroppedItem_Camera"]="相机",["Photo_Image"]="照片",["Explorer"]="救援",["DropCarriedNPCZone"]="放下",["DeathSlides_Lever"]="拉杆",["AlmondStation"]="补给站",["DroppedItem_AlmondBottle"]="水瓶",["Computer"]="电脑",["Computer_HubDLC"]="电脑",["BasementComputer"]="电脑",["Computer_KOKO"]="电脑",["DroppedItem_Ball"]="球",["BallHoop"]="投球",["FlowerPotPuzzle"]="花盆",["PM_LightHouse_Switch"]="灯塔",["FloppyDiskPickup"]="软盘",["MilkTray"]="牛奶",["TikiPedestal"]="底座",["TypeWriter"]="打字机",["KeyMachine"]="钥匙",["PressurePlate"]="踏板",["MiniGameSwitcher"]="电源",["HubPortalActor"]="传送门",["KOKOPortal"]="传送门",["Lever"]="拉杆",["Dash_Lever"]="拉杆"}
glyph["潜"]="0110411027bc21100ffe811042a8544413fa2208e20823f82208220823f80208"
glyph["笼"]="104010403f7e28904508804004207ffc04800488089008a010c223824c82807e"
glyph["楼"]="2020212420a82020fbfe20a8212472026840a7fea08821082190206021982604"
glyph["星"]="00001ff010101ff010101ff0010011001ff8210041001ff0010001007ffc0000"
glyph["形"]="00007f8412041208121012221202ffc412081210122212022204220842108260"
glyph["圆"]="00007ffc40044fe448244fe440045ff45014511451145294444448247ffc4004"
glyph["组"]="100011f8210821084908f9f8110821084108f9f8410801081908e10847fe0000"
glyph["合"]="010001000280044008203018cfe6000000001ff010101010101010101ff01010"
glyph["蹲"]="008878504bfe485049fc7954118c117451045dfc500853fe5908e08800a80010"
glyph["行"]="080009fc100020004800080013fe302050209020102010201020102010a01040"
glyph["小"]="0100010001000100010011101108110421042102410281020100010005000200"
glyph["心"]="0000020001000080008004000408240424042402440244128410041003f00000"
glyph["怪"]="100017f81208111018a0544050a053189c46104017fc1040104010401ffe1000"
uiNames.Cage="潜水笼" uiNames.SeaStairs="下楼"
local function label(n)
 if uiNames[n] then return uiNames[n] end
 if n=="KeyTurn" then return "锁" end
 if n=="LadderPiece" then return "梯子零件" end
 if n=="TakeKey" or n=="KeyPiece" then return "钥匙" end
 if n:find("Plush") then return "娃娃" end
 if n=="FirePit" then return "壁炉" end
 if n=="Farm" then return "农场" end
 if n=="Lights" then return "灯阵" end
 if n=="Valve" then return "阀门" end
 if n=="Fusebox" then return "配电箱" end
 if n=="LadderDoor" then return "门" end
 if n:find("Plush") or n=="LadderPiece" then return "物品" end
 if n=="FirePit" then return "炉" end
 if n=="TakeKey" then return "梯子" end
 if n:find("LiDAR") then return "激光仪" end
 if n:find("Exit") then return "出口" end
 if n:find("Lock") then return "密码锁" end
 if n:find("Checkpoint") then return "检查点" end
 if n:find("Elevator") then return "电梯" end
 if n:find("Ladder") then return "梯子" end
 if n:find("Color") then return "颜色锁" end
 if n:find("Door") then return "门" end
 return "目标"
end
glyph["一"]="0000000000000000000000000000fffe00000000000000000000000000000000"
glyph["与"]="1000100010001ffc1000200020003ff8000800080008ffc80008000800500020"
glyph["个"]="0100010002800440082010102108c10601000100010001000100010001000100"
glyph["也"]="010001001100113011d017103910d1101110115011201102100210020ffe0000"
glyph["于"]="00003ff80100010001000100fffe010001000100010001000100010005000200"
glyph["亚"]="00007ffc044004400440044044442444244814481450044004400440fffe0000"
glyph["全"]="0100010002800440082010102fe8c106010001001ff00100010001007ffc0000"
glyph["功"]="004000400040fe4011fc1044104410441044108410841e84f104410402280410"
glyph["取"]="0000ff8022fc22443e44224422443e442228222827a8fa104210022802440282"
glyph["可"]="00007ffe001000101f10111011101110111011101f1011100010001000500020"
glyph["号"]="00001ff01010101010101ff00000fffe080010001ff000100010001000a00040"
glyph["同"]="00003ffc200420042ff42004200427e424242424242427e42424200420142008"
glyph["和"]="04000e007800087c0844ff44084418441c442a442a444844887c084408000800"
glyph["器"]="00003e7c224422443e7c01200110fffe02800c603018c0063e7c224422443e7c"
glyph["复"]="100010001ffc20005ff090101ff010101ff004000ff01820644003801c70e00e"
glyph["失"]="01001100110011003ff8210041000100fffe028004400440082010102008c006"
glyph["安"]="020001003ffc2004420802000200fffe0420082018400640018002600c107008"
glyph["射"]="080810083e0822083efe22083e0822082248fe2806280a08120822084a280410"
glyph["已"]="00003ff0001000100010201020103ff02000200020002004200420041ffc0000"
glyph["弹"]="0104f888085009fc0924792441fc4124412479fc082008200bfe082050202020"
glyph["徒"]="0820082011fc20204820082013fe302050209120113c112012a01260143e1800"
glyph["恢"]="10401040104013fe188054905090511291521154129012281428104410841102"
glyph["戏"]="0020002800247e240220023e25e0142408240828142812102232404a00860102"
glyph["持"]="10201020102011fcfc20102013fe1008180833fed00810881048100850282010"
glyph["指"]="11001104113811c0fd02110210fe140019fc3104d10411fc1104110451fc2104"
glyph["支"]="0100010001007ffc0100010001003ff01010082004400280010006c01830e00e"
glyph["效"]="102008200020ff3e00442444424481a424281428081014102228424880840102"
glyph["数"]="082049202a20083eff442a44494488a41028fe2822104210642818283444c282"
glyph["时"]="000800087c08440845fe440844087c0844884448444844087c08440800280010"
glyph["武"]="004000503f4800480040fffe0040044004402740242024222412278af8064002"
glyph["母"]="00001ff01010121011101110fffe20102210211021103ffc0010001000a00040"
glyph["消"]="0040224811481150804043f84a080a0813f81208e20823f82208220822280210"
glyph["游"]="02102110111017be8220424043bc128412882288e2be22882488248829a81010"
glyph["狂"]="0000440029fc1020282048208820082019fc2820482088200820082053fe2000"
glyph["生"]="01001100110011003ffc21004100810001003ff80100010001000100fffe0000"
glyph["用"]="00003ff82108210821083ff82108210821083ff8210821082108410841288010"
glyph["留"]="060078fc4044484444445a94610800003ff8210821083ff8210821083ff82008"
glyph["的"]="1040104020407e7c42844284430442447e2442244204420442047e0442280010"
glyph["盖"]="082004407ffc010001003ff801000100fffe000000003ff8244824482448fffe"
glyph["确"]="00400040fc7c1084110822fe3c92649264fea492249224fe3c922512210a0204"
glyph["移"]="08201c20f07c10841148fc30102030483990543e544291a41018101010601180"
glyph["符"]="104010403f7e489085080810081013fe30105110909010901010101010501020"
glyph["置"]="7ffc44447ffc01007ffc01001ff010101ff010101ff010101ff01010fffe0000"
glyph["能"]="104024444248ff70014000427e42423e42007e44424842707e4042424a42443e"
glyph["装"]="082048202bfe082018202820c9fc0a000100fffe05000c883450c530060e0400"
glyph["要"]="00007ffc044004403ff8244824483ff802007ffc042008401c80038006703808"
glyph["认"]="004020401040104000400040f040104010a010a010a015101910120804040802"
glyph["设"]="000021f0111011100110020ef40013f811081110109014a0184010a003180c06"
glyph["请"]="0040404027fc204003f80040e7fe200023f8220823f822082bf8320822280210"
glyph["败"]="00407c404440548054fe55085688548854885450545010202850248845048202"
glyph["部"]="1000083e7fa2002421241228ffe4002400223f222122213421283f2021200020"
glyph["重"]="001000f83f000100fffe01001ff011101ff011101ff001003ff80100fffe0000"
glyph["面"]="0000fffe0200020004003ff82448244827c82448244827c8244824483ff82008"
glyph["预"]="0000f9fe0820504021fc1104fd242524292421242124214420502088a1044202"
glyph["默"]="0020fe289224d624ba2093fefe201020fe2010501e50e0500288aa88a9048202"
glyph["鼠"]="0400387820083c78200820083ff800002948252821082948252a210a29463182"
glyph["A"]="0e11111f111111"
glyph["B"]="1e11111e11111e"
glyph["C"]="0e11101010110e"
glyph["G"]="0e11101711110e"
glyph["I"]="0e04040404040e"
glyph["L"]="1010101010101f"
glyph["Q"]="0e11111115120d"
glyph["R"]="1e11111e141211"
glyph["S"]="0f10100e01011e"
glyph["T"]="1f040404040404"
glyph["V"]="11111111110a04"
glyph["W"]="1111111515150a"
glyph["X"]="11110a040a1111"
glyph["Z"]="1f01020408101f"
glyph[","]="00000000060604"
glyph["."]="00000000000606"
glyph[";"]="00060600060604"
glyph["'"]="04040000000000"
glyph["["]="0e08080808080e"
glyph["]"]="0e02020202020e"
glyph["\\"]="10100804020101"
glyph["-"]="0000001f000000"
glyph["="]="00001f001f0000"
local hintMenuText
-- Compact guide, with locally drawn masks and native UMG controls.
-- Motion reference: DawnUI command-search and notice-stack.
do
 local mask={people="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000044F494441546843ED9A2F70543110C62B91C84A642512894456565656224FD6212B2B2B9148E4492412894422EB36CC77F7BD9BBC2F9BBFEFDE5198FBCD743A6D77734976B3BBD9F4E2E2CC9933675E3A21843766F6D1CC1ECD6C1B7D3D8510362184B7AAF34F1042B836B36FA10133FB894D0821BCD27162F0F710C2BD997DC1F710C27B95591D5AECBB2EA2052EF49D8E39012F70747E71B1AF55FEE86047CDECB74EA207337B36B33B1D1B98D957959FE042D7737733FBA01F3AC13377870D88BE6EE16A5890CA938D7E067572F2D3E6DCA8DE62E89689E5B8E3C55D0D215C32E0785C3BF253D0FA5C586CB2398BF0CE1C26A172251894669BC4055CAAEC0437E721D68938CE2231311DB97771133CC333AB60012AA778AECB9FAF54B61BB51ECE95CAF4C0DC188F57B4E204A2AFE3018BE682C95CC50392E299AB815CC7881873AB721E0830A207C6ADC8FC73004145654670ACD86C09C7A33EA94C338864F160AD3B5D035E100F6A663F5426875A11D594CA34A3A558A90AE98125593CEEB3CAE4C0791DD54D4069150F861CA532A3E839D4BF9788F57A7567A8BF2F0D3031326ED72497E8CE60551F93541E23C013E241E1292A93034577AC0B54A619AD225072A9CC08085632EE56657238BACD9B93C0A2391E0CE766F1B5C5B93534975DAABB284D30296BF5502DAD4A78A55FEBD94652774AB66591DD71535C59860665F13C8BCC08642AE701CF7174C7DD7382939A85F491CB2727A8511954DB12F424756B7094C223A91E005CB7F5F2C95B84E6D42677C7453BA3FBA8B28BC061D60F01B40A22DBEC46408BDD64761E7AD9BA963787BB82EEB6D6C01AC26B0A2919379CC189CF26C8A3A0793781D6AC5EAF8661FB6F989C6BE5AC15C380B7384D55418069D9ED185816E749C79AC08D42752658F47705B5A3C0BC840611CE44022686B3DB9256184C763917519A16FD3BCDDF33FF0B3C8B08E74FF2F0B2FBA28BEDDC4CA3E68B85495B5B195558E221302167362D764A1DDCB0EAE3CD2268A96CA4EB8141A43A614D1DAD7A5D3052363D93F5C29A365B4F16A2F36EA12ADF051B431BBD9EC4B01EDD85733ECE1C1E5FF8337EFFE0D592317CBB48ACC2335EFAFCA4226AA250BDEFE019ECCA4FF404E4C4E41107D0FD93A6165B14D8A89C1E4AC3F6EAA6B438EE7432891EA2092796A1A5DDF14B0BCD6D8E8BB738FA7CB6CC1A81164D8256AD98CEDD2B4B9B73C02BA49B1407A1B72429A7D6CACF7959512FD3EFE8F3EF41BCC2BD7699E622BD8755BFB5A966E76257B19CC2C9EA3301524835423A7AF0B8B99E3E86906C7E5A032F25B4E4BACCDCEF67427A53EF69C41E136D8BB4BE3A399D3F44DABD1519953464FB7EBC3274559D4B35DF720DFAA8BAD7D37F0F81A00E704A1C6F725B1C8AA3B7EFD8696A681D702DB4F3DDFAC099D5D33CD472B0D744FF2F00E749653C9C87D1BD273A61B6DA3F591B3D87FAF71C5AC64DBF3C4420E6C26AEE599BF83CB5BE5D0059CBDE45792D42118B107DFAD69C03DD0D73C242B375A9125DF14ED33F3DB3327F00316FFA80E13512E40000000049454E44AE426082",
lock="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA86400000245494441546843ED9A216F1B411085030B03FB130A03030B0B0303030B0303C30A030B0B0B03C312185818585405458545F7A61A69BD5A3FD9B1D7F3F63291EE930CEC1B7D7A7BB7BB37B6EFE86861E155CCECB3995D03F809E0A1BCEECA67E75CFF2E30B30F6500BF6D0700FE02B831B363F6A404C02980271EC82E003C03F8C2BE5498D905807F1CBE936BF6A6C007C7491D1F70597FE7653DFAEB0CC0779F9E5C5FC835489F969CD0F181ED5A5B6676B5E5AA5F70ED9BE01BCAA63507E02BD76EC3CC4EF86A96F71FB97676007C6B8315BACFFE96413E70DDACF819E6E9E56B8BEBF665D33AF6E9CF75B3E19B018579F629CB753D007824E72DD7CC461950CB15D7F4E23B2C399D5737AA21F89A691394A92AD914366C5A675C331C00976D02E5542AAD5BEBBEE19AE100F841212EB9E650789A02F8C535C399A6E9BE0DE11D0AD71C8AAFB9563C4DD31FAE190E80973684997DE29A08E4363E3E1C0EA0DA6056B09C8F0F677480D1FE9D8C0E30DA5F29EDD8DA8E9981F24DE584F376E3F73796674172FB606936386F372CCC06E7ED462E0C22CF23170691E7910B83C8F3C88541E479E4C220F23C726110791EB930883C8F4AB86AF9A22D962A4F45256C5BBE488BB59EE6F03C1595309BA7A21266F35454C26C9E8A4A98CD535109B3792A2A61364F4525F45BC3CAE1FF69F0F17D594F73789E8A4AE83F0CFB5317E5A98ABDFF1C6554792A726110791EB930883C8F5C18449E472E0C22CF23170691E7910B83C8F3B0301B9CB71B166683F376D37620D9887444955507C2F2B726DA112D2C2CCCC37F4A93CA1D381645B40000000049454E44AE426082",
ball="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA86400000268494441546843DD9B2D5443310C859148E4241289444E2291482412393987444E4E229148241289442291B81BCE1DB783658FC7DEEFDA7CE7CCAC7B7D4DD3A6499A1D1C0C80991D9AD9D4CCE6FC00580278729F656AD76F8F7C3F5961661300D7001EAC2512FCC6CC4E7CFF7BC3CC2E003CFBC17605C02B85F5EF1B0D00679C713FB0BEA1A09C44FFFEC130B36300F77E2043A3C93CF5E3E9152DC70FFFF231196CD9CADA65812CF0A11F632B68BEBB58C6A190619BF8F13642C2BDF8CE7301C01B6D821FF7CEE4A8398F14D07CB902B8F59DE50A15E1C75F0BADA5EFA400665E8E4AE82601F8F44F970080732FCF1625ECBBBFE07EF4F26C40F7CB3F541AB58E40CE47C2AE0078AFB4AA851A964A2AB518417B892D2DD21BF03F0AC0F4B78033DF5A3A00EED6028E11B88E0DFDD4A4BD23DF1888536AEFD27F1B885956816CDF005850830BDF1085559451B2EFF91F8CFA2960EF39CD5C58595285FD61A180746BC212CA07F5507914F0D137446115002B891A122A2FFA41BFA406AF7D4320E65163C1C4774CA83BB850E816EC3BAA2F298BBD2BBCC35C07BC2A0288C6D55A4069318C47A3CCFC66D546A465BAB13C13DC9011B428ED555F8CAA46A56836B2695594EC7CD76A2F51720ABF32655F05D5EC1FCE9D9563DD849292C1F2C49A15F3A9C222FB74865CB2769516BACEDE6B65531D322A3F972C6D60FA3B474D6AE2BB0997D072CD26BDA83DD76F4DA93C9DBD67C165FC9A199426A8AA7774974EFB6DEEC73308AAC9662DF6280648E772BD873204AAD3BE1BAA7048F726ED8E803E9111BA6498D245AB9C280AA544D8F81ADB1596546909A7BF106C1D33FC2EB52B75491F78BBBEA5235F12271F6800D2A8850000000049454E44AE426082",
cross="89504E470D0A1A0A0000000D4948445200000038000000380806000000A8863B1E000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA86400000185494441546843EDD9314EC4301085E12D292929292929292939022547A0A4DC9B6CC951283906250D08219437282B3FC91A39D975E28C3D92FF321959FEA4C48D77BB5EAFD7EBF57A9389C815800380570077FABD752272CDFD88C8AD7E9F5D58E818801F000F7AC6AA1104E033DACFBB9EC90EC01B17AC89D4B8B0970F11B9D0B3598D9878D1B0B02932850BBDE8D94589C8935ED90A3983DBEBD955D5409AE19825D21CC72C90D5706C4B64751CDB02D90C8E95443687632590CDE2D81A64F338B604E906C77290EE70EC1CA45B1C9B43BAC7B1147218865F005FFAB93B1C4B2113F9C4B11348DFB8B1F0CF7D6B1980BFD4E9EAAA9903E5983E5D5D750AC75C226770FBD43FE90A39878B667C22CFC145B3BE903938E606B904C79A47AEC1B166912570AC3964491C6B06B9058E55476E8963D5901638668EB4C43133640D1CDB1C292237B5706C0A2922F77A36BBF88E3ECA0CC72690E5EFE86BE0984616B9A31F3F8371A1F09996B9135F118047EE07C0B37EBF3811B9D4CF6AD6DA7E7ABD5EAFE7B27FD8AF9F68D2F122A50000000049454E44AE426082",
surface="89504E470D0A1A0A0000000D49484452000001C4000001AA080600000095A13435000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000079E49444154785EEDDD2D5455591CC66122D138D168244E341A8D46A29148A4112712271A8D44A2D168241A27DAFEDBB579370EECF1031D6471CF7E9EB52C9C73BCB7FDD6D95F776FEF1EB4D69E56D5516BEDA4AADE54D545FFD700E01E5DF7A5AADEF6E6B4D68E5B6BCFE62E3DA8FE0546003FCC5F18001E52555D56D55FADB5E773AF7E9BD6DA41559DCF5F06001E83AA7A5F552FE67EDD9B312CFA66FE6000788CC6CBDBC1DCB3FFA5B57658559FE60F03801D703C77ED978C315900D8596384737F6EDC9DB4D69E8C553C00B0F3FADC629FFE9B7BF74316CE00B0356367C493B979DF64981480ADEAA39F73F7BEAAAA5ECF0F03C09654D5E9DCBF5BC61E43AB4901D8BCEFEE55B488068055F445367307AFF4B7C3F96600D8B897730FFBDBA1C3B80158CA5875FAEFFEC4AAFA73BE0900565055AF6E06F174BE010056D04FB1B919C4CBF9060058C1D85DB17FFDBB8600B0ACAB2D18E3D7860160595575D6874BCFE60B00B0927E7EB7CDF8002CEF6A937E55BD9B2F00C04AAAEAA315A600D05AEB8B6A00607982080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800208800108208008208002188002088001082080082080021880020880010820800820800218800D08358551FE73F02C06A7A10DFCF7F04809554D53F3D88E7F305005849557DE841FC7BBE00002BA9AA8BBEA8E664BE00002BE92F873D88CFE70B00B098C31EC4FD3E99385F018085FCB1D7994704605557F387D7AAEAD57C03002CE2F84B10C7B0A90DFA002CA5AA3E7D192EBD11C5C3F94600D8B8935B31BCE6D41A0056314646F7E7165E69ADBD9C1F00802DAAAAA3B983B754D5D9FC10006C493FB674EEDF7F8C053617F3C300B0055575D95A7B32F7EFABFA8DE30100D88CB1AAF4D9DCBDEF6AAD1DD88A01C056F41856D58BB97777D2F76654D5BBF93F05805D32463D0FE6CEFD9431A7E868370076D2581773B739C3BBE8C7BB9957046057F469BF1F6EADF855E36DF1C8DC22008FD5982B3CBDD7B7C26F19AB505FDB9E01C063314E5BEB3F7A7FFB6CD287D23FB89F835A556F7B20BD3D02F0BBF5DFF11DCD39EF2F68ADB5A7739F7ED667F1E82A2573A98D490000000049454E44AE426082",
needle="89504E470D0A1A0A0000000D4948445200000060000000600806000000E2987738000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000076849444154785EED9D2D54EC4810859F4422572291C8954824722512891CF9DCC895C82757229148E44A2412B9F2B9EE3D9773C3C954BAAAFF33C990EF9C18E8994CBAABAB6E5577921F3F36363636363636364278EFCFBCF7D7DEFB5BEFFDCFE170CE3D39E75E46C77EF4FF3B7EE60FF97D1B11BCF797E840E7DCA373EE5F5F8973EEDD39F78F73EEC139F7A73CDF063B9D1DFE213BB035CEB9DF1C901BF93BBE15742DB0F457D9497381D9E1BDDF7D2B57858BA5B5FF273BE49870569CAE8BA2C5EFE002E4C52F09E7DCAF939B11F0B79CEE4538E7DED83183027AA0CA191F503EC3FFFFAE716D9C9D3B791DABC37B7FE19C7B96171803B2921D79E3BD3F97DF9B030707330FB235CBED61E0F179F99DAB80CA26F982E70888A581DF39F797FCAEC583A0262F24C4B124E148FA468D04F2587E7EF1D08DA8F0FF97F273730317878190BF4F223FB778B48B62B2752BDB1F1BEFFD95E69A100B64FBC543CBFA2A25300345BDE64CB65D128C115F19395DD4956CB71A4632B14ACDCCC9A800B8AADFBDB1B1B13107CC707F0D19EBD2036B2F90A021D367963D4F2E13CA70F12364BB538759BBA4BFBCD66A3B275DCA0D208D907D00F9DA4F35715D56639D45AB42E4C50F2001956D9B003FAF2D19B2C6BFCA38C00C782FFF1EC32AB574F1060CB61A3F65FBA583D93C7422D60FE4FF6360E064270CA00220DB5741D5135CC962197915D6CF597C1F581C2A2A3560E0C4F78C691790B91AA5D1EE449DE03AF45E099CC5D61A71CBC5DF7B008B6A9AF53FC9F64B82FEDD321E50B5F4181126F5C6C9F5D7091C94A3D7F3438CFD7B02D52B700197F609CADBB26D36DAEE3458966C7B4C0CFFAED22A81D48C945CC8F6C944227D7BA95580E5DF63B45AEBB5624195423456B5DA04980A12FDBB4AEBDC4553449891B26D329A5561CAC9B67391E9DF555ABB50CB5B14C95CED0B6939FDEA1D014AFC7B02CD4B27DC4734A1C860B5C032A7F4ACF1EF16556EC140AB1660C6CAB65134FF5A349A05A0F3E5B95B5152FB49816BC8138AE28D31DD9B4FDD105A506B4497FC85AE3298B466C501F878F96950349205D0F54C2EE4E3E3C33F3C3CF8EBEBEBCFE3FEFEDEBFBD05DDAE4A93E4C8002E5A9E1364495E2DBD9E4B7E86ACFFE9E9C99F9F9F6387DAC1717676E61F1F836A390882B93C5F4BB8F7694296DBC38F945F004ACAB6B984929AF7F7F760E78F8FD7D7E0A6B60338ABAA4B0F1646DFA58B172D9A5765758984D4D7DDDDDDA4C3E501971423AB130A4185409E17646D6F0CB9007227DBB62464FDE0EAEA6AD2E1F2C00C49A0BE3A1901B51F795290257D0D099A1E480AD0A6EFC5C5C5A4C3E5815860C15CA2BB8000F2DC00EE4FB653D1763EF496A05AE5F5F6F676D2E1F2C02CB1E8B6581E20A4E0806CA762D45AD2B56C269AF2022F2F2F930E97474C09CD59BDD57228D94E45B3C45E090C30CEF9C96EB79B74FA70DCDCE056329DAC00D800AD7422DBA91833A08B0BD25278C9F3F3F34140BEBCBCF4FB7D50764BBAABB731F2E42037086BF7777551115AF6D890F255A94C0C15943E0BB585981E32542B7BB7A2A81259011F363221EB77188958D50E821033587F73A3B1D0DC69D6FA73281B0559F58C047A969CC131168F902BC9DF01B256E078DBFF84D6A9BC91713701B14C9EB33786F1A6D7D134BF0C7925DB96A2959C5B32DB4D13230C979AA7C4342DDB2A17E869FDBC6BA56BD924046B59C17ECB3606A31C511DD4B4A25B0DF83ED6E267939C122300E72F64694AA8454D45F393251CCBDA43188B31E90A68808F8A999095D1056861FD4BB0F6105A39A5682383B62E0CB2FDD908ADE49CC292AC5D1291D4657153AB09D5C851CD4A34966AED12CDAD56790C23A9285A5BB54ACE92255BBBC472AB590998C4FAE292B244CCFAD762ED12CDFA418DBBFE44D3EB1C986469A54934B0266B975846DA641B8F961593E4EC4E66886BB5768965FDCDCAF7C693A49262C17810D76CED92EED63F6005CF1445C487E3ADDEDA25B358FF80519AA80F342B84C5C4FED63FC05B8282D54BDE98306BDDFD98D0F5047324D2D6FA07344504F8839255D19A89F4437BEB1FB0820EA84A3A5642241EC24374D939F285961D8F4896A66B830FAB0ABA615054742B41DB3B3AA27ACD606930E8AA7783A4A8C166D01559AAA8FF549C110A90E07643C0819937FEC927E34AB034770AF21486A42D33021A5B59B9B9163E4748B50CB2DA98C0C718AB3E9FF4919CA958F9C100DDD5AAF2046D79714CD656939E68CB97633853BA6D6F6F055D6B4C64E07A9A6E52AB2665BAF2FF58EC5FE46CE0BB6ED43C67A0F79D96C5C4D4C20083DA620622F55D37AB10169CC2D18B01C71E081A8CB615FF80B5B8D02FB47D45214603D1BD5CCDDD1E70975631ED00CAEDEEBFAD39F4A9AA860EC17786E13D60CDA63AB78CA0D3F1C220334E4918908F32439B40FF9A6C6D63D0595C411BBFB8CD4C7AD8D9C3BBC330906AF9C0828630DB8D7DDD61465934101A1C20BC4B381AF853E10CC193D1E72D2DCC458F816801071375FEE81AF749B09481A0B4FC3E1D2F819FE5A27D91AF2E8501F92476673483011B0FE7C32B41B2D44A0CC4090E341694D6AB6AE6843526BC55150FEE43B01D0E33E8621F1313ACE18DACEBD3F01B1B1B1B1B1B1B7DF91F8AC65CC12655DCEC0000000049454E44AE426082",
track="89504E470D0A1A0A0000000D4948445200000060000000600806000000E2987738000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA864000004AF49444154785EED9B2B7014411086239148243212898C8C4422914824320E894422914824124915268A0A0E890473FF500DFFC2A66FBB6F6F67E632B3DB5F554C6EF635DBDBEF3E3B0B822008822008822008822008828D9352BA9F527A9652BA02F051FDBD06F03CA5F4401F17649252BA00F021CD04C0677951FA3CC191A494CE01BCD71B3C1700D7002EF5798319A4949E00F8A137752157FAFC810380177A077301F0565F279840245F6F5E415EEAEB0523A8F35DB503E0861ECFA518E7E10FC02BF94DAF9FE0425F37209EC105F0532438A5744F1F37465C5100DFF5F103FCCD3DC726F1540F25FB913EC622A5F490AEE8246263F4319B07C027BD5102257FF6E60F48D066A9A4F80A1412BDEA4D1AC89156DA8749223E18C114C21E94E02C49B5EC0A80377A6D75E8395CED76BB2F87BC8D46C80EA0003CD52715C446E8B555A02E14B7AD870DBF450935C104DE1E6207F4DAE2C803782E59079CEB675A020DF91E7A5D3128F56FF5053BE4A17EB625585FBF5E57046EBEE903774676D42A465C9F5490AF42AF2DC24A24FF0F392EE880E58A4AAA5AAFCDC68B2607E405D133901B6BA27A24DE8EBE4FA184A722EEA63EAF00E09D5E9B856CA66770599C78AC8F6B0131B6FA7E473CD1EBE7C294C4A4012E5E311357535F6180529015D0D4C6491B5C8B5DD3EBE720B5627D3E812F65D1392791CDB5DE340D72D39B2F784518D6838F7A06CF164A74ACD76761E9FEA589ACBB8042E4A95011A483710155B159C0E79E1C3CCF513886E6F4F98E0CD872E2C267DD734F45D0E4374B130C88AAD6C766E3BCF1C506ECAEF0548746022CEFABD130E57D942A9B050DD5145DA89F31544596402D8646BE8EDB6D7910A542F953C39730A9569740C9AFB3F982E56E4DE9CA9E109B60E571E67212175CA23A7D61D27D1BC6289DEE1A570D0B3165BD1D8B9A15A556181A7345D8A60C2F0DF2FB3B69D0155DAF6F68A03757B45BACAE02A1446529388095761D90CEB1B5A8A36639E4BA315E90B445BC881AD07FB682B25B00D8E9FFB50E0DED57A61CA4A6D19E2049CEFF5897AD57E43999862F975A2E01BB21B202989E10B7B43947E3505A768D9C24EA3D16062F7B81CB5A295E6C2905D59218AF6FFAA65748D97A6FF02F1521B18E0CEFB935033A215D6682BB81DE9EA95A2543AC8F39195B99289FD10578DA82D41627CA590BB6E29EECF6F6596C7DA2BC6667DD4162A2FCAF00EA0711645FF4DAA278CD4C4BE975A2DC52437A5D31AC66AC427457CAB4B4805E57849828BF8D3386546D06C034B8FC14373551EE0CE2DDE8B5D978AA678B13E5AC814C7ED1C5670004ABF6BBB411B7F789F2036989B2314E4C94FF87926F6E7E15E1A9D9FF63D995D6DA5AE43919FBB8A557B10BFAD86C9C379E1D405986AC252C5F5F532D96B17A404BA809CB95EB0D6A833A3562E7B32BD203D963A7C4186E7EBD3A80E5AD94BA68CF2F80EAB98EE40F582AA844D44AE3D61DCC089475372DAC36F41C1774C073455B03C0AF5127745DA91F5333EF6DB5355689267BC5CA7B93C50379279D28EF1DCB10773151BE06BC224CF313E56B8039102F8DDCEE44F95AE876A27C4D78AA43D3CC44F99AA02A3255C852AA4E94AF0DBE8449FF7D09D527CAD74A3713E56BA68B89F22DD0F444791004411004411004411004411034C66F5EAE24608EC2CE760000000049454E44AE426082",
waypoint="89504E470D0A1A0A0000000D4948445200000060000000600806000000E2987738000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000075C49444154785EED9D2F8C254510C64F229148248A209148E449E4C99327579E3B7912B9F2120CF22486E4242108249220C8E108E255938F7CBD79D49BAAAEA9EEF9773BBF64CD6EBF999EFE53F55555CFDB274F4E4E4E4E4E3C4A291F9552BE2AA5DC89C8BD88FC60FCBC29A5BC64DB8FF5754E8288C8971CEC3722F26B492222BF6362EAA4E8FB9C5C81152B22CF45E4373D90A3E0B531199FEAFB3F5A4A295FD0ACFCAD076C4944E4AD887CA3FBF36828A53C1591777A60D68666EA85EEDF070B4DCD5B3D105BC3C5F099EEEF0785887C8D15A71F3E8288BCAF0E15D7A1D279F8E1EFF0B7EFB38E9B66F00EAA4BF7FDD070D5DFEB07F6E020C2613ECD38CD2A5D615E387161706F28317DCD43C24108AF7A6AF9E19211932822AF66F6E5D8BE8126A7A96E3828D8FA9FE86B2CC14C01F0527FFE10CC18FC575BD95C067BCD3E1E6E122283BF173B4BD3145165C79884E0E06FB6EA2D4A29CFA0B4745F15FB9E84D6E0E36F68A33FB717B81B5AA9903BFDB95DC0CE9B2B68EF835F094EC27095D68DA7B58F32F895D624F06FFB4977C37EEA4E568E36F895C024DCEBCF6C02B4BB657A8E3AF8154E8219B8ED229B8ADC8BEED815FB745833602A64122EBC5582C749B00274A72A22F2D3DEA466162F8F2522AF75FBD5F0B6270A2DBA7D2F3477CF99F5D4F560E4795E2C9152C642B2FC0165F7FABB80E9DF493018BA7D16665291D1C48E0AC1281BC1DEB081619D7A9291CF1B8659CB1BB852BA4D0F571D067ED2C147A008783D4A325AFE8E96A0FB99C3D0144C46BC239401D547AAA8320527B13B788259D5D7AEAC9ABAA6ADBD810FDAB512B0D57B56BD07FC87BEDF5CBC5DA0DB2E86658F7B15018B37933B6B205DD2D8F37D4B088F1B3C67D4D381562EA9521DEC445D18CA285A6479AAEF3F076B01AE922DA5BAB8019DD26DA37832AFC25C53D38E732227CD4485133DBBCE5C61ADFA06F451B71D8E53BC486F6DCBA754320E8E654773476192F467A270C7DD40F3D9E5039B58C157B6BAE5292A92361708CABC49E83199CE759BBB340D064BDFED8A94D6B6B633C8AC7C8DE7D87B768163E696F30396028063D46DA3587ABF6770340CC66EE0C4A4168E653611A0EAB6C3E0D1911BB2830547A8AF7545DA3C683C33970D1C1D3FB09C23B6D20F5907ECACA277BA6D2F5646335B58817FD1D7023DD6A08953764C394A6B5096B0A38EF94CC967982E7D2DB06844EC4C40CAF35BD75BA28A6609889E01D3D7AAE876C3B006AC6302261DF012397DA06F52D1EDA238C1E3B034F8FF586002AC074847A91E9623D6EDA2ACDDFF252660E8F53C1C9BFD5EB78D624DE862D1F0E801B354D588B4B1C64A2266550BDF3FB80193A2DB0EC3C9033DD36D233889BD545CE16145DCD97B59310CCC926E3B0C27A2FC56B78DE00433C30BDD96C3CFA63B9C1DB55C20669D80CB6A696025B57A8B3BD7F0248545CA615AE785B23B2A845513ED49C35AC1180BEAA90CEB353C55616570D311B7D3EF943508E378FE54EEC69A544099D7658A1CBF0552113C702468CA1F86B1CA7E3DCAC549EDD649983DB95CF9DE75D366D372C02465D2C2388E389D8665E1C4DA59B836DE1146E22E64E690E17456E87FF4A43B96F085619C9B772917EF9C69855F2B00E97AB323388938C835A976AEE93DC9E6D8FF61C2C1C4CBAD67D3D2152B2EB0A0A39E545116F009FABE73683C7FDAA7CCC25901E9CC62052A425F771474C8213366E198E074756D36561042BA5701BF37C85A65294698076FF52F2E3F35D6E1A45181088F285AB9A73070C63D0EF71AAB82476EFCD2A278D1E5A8070633BF56E0013AE3619ABC11D00D5974B3E069B64907C88E0EB5873CF106D3846FBABA91985448D831383830BCA063F93DB2EEEAAF580E09648BDD7BC493C88B26DF5AB4CE74668F7CEC093ADEC99D0E469ADB14564A195C2E97BF7A82B33D70B95C7ED1CF55595DF95878019488FCACDB1F8552CA77FA792A74F25D31C530688ACC14404FA26E2BAC73446054AA7C28D4EDA23B0B18BCA4EAC65B1038553DFCE0D81044E447DDD34AEF4B116B41BDEF098B3FF56776033BFF87EE7485666A687C301AAF802322FF88C8E7FA33BBA2F5AE576F367249BCB8066C2E39A3782F45801189B1D158758E4AF6F4C46678D123D853904601E12D987DE8FDB934E2835D28A3C077022111B80FBD9FA1511887AFD8269115533CDDA732368741DA64ED00F0215797A7817E61876EB6388612D8E6ABCA530EBE2937C19E7CD410F89F323C47B79AAD6DE4F6C13E23DD5EBCFC0A582346B04E49570EAB78A278A54CB0E40004EEBD7E69710B5AAB700913609D66AEB09CB98A09DC05013B3CACA00ED3D7F03F5043AB89805D10512223262130F89BC8E05DC040C8D4E2243D0981C1472038FC04C5A160D1DB8C46C9EC49080CFEFEAA5A5B11A84081F0C15F1EE66A0DFE3152CB6BC140CD9D043A6E57A904A4E639F816C149805C9C4C90050A2AE7E0B7084E028E213ED86FFA11F7FCE839F83360F2AEE59801CE8136FFF9CE39F809B8AA5B12B5C9D6358743C33821FD8E0077D1E3D6F9BD30629EFDDA12A3ECC7955E5812BE7A6A6A7B4538663899010336AFC68CFFA47146B74B43A9FAF05D4334379B9FB0383939393939393910FF0235DA4EDBDDE00FDD0000000049454E44AE426082",
keys="89504E470D0A1A0A0000000D4948445200000060000000600806000000E2987738000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA864000003B649444154785EEDDC2F8F144110867124128944229148241289442291C873482412C94740229148241289C45593225D95BE67A7E7CF4E1F6C66DF5F7286BC359B54ED4DCFF485BE774F4444444444444444444444A4514A79514AB931B32FFA99FC7967662F4B290FD8BB5DBCF166F6B3C82A66F6AB94F2967DDCCC2769661FF901B28E997D2DA53C665F5729A53CD1B77E3F33FB6D66CFD9DF59A594876AFE3875084FD9E72E33FBC48BC83E66F6BD94729FBD3E5157F1AE7A5F7B554A79E6BF29ACBF46B517FEA0F299FD6AF953126B6FF109F56E3DFE6B3464653F38FF72D6A7A013B587FD2FEDC2B75FCD5FC9175D362F98D91BE693997D6081F3DB0EB332AFB78EFABF339BFC6D8E05CE7F3398957975D7E0842FC6CC2633FBC182EA11B332CF7BC6260666536F01664ED6611F0373A9F71BC09CACC33E06E692063016FB18984B2306509F83FF6ECFAE7D743D5A4D601F037369EF00EA1B32DD30D73A5A4D8B8581B9B4770066F68DB5FE56C85CEB68352DD606E6D280019CD4FBEB3773ADA3D5B4581B984B531FE898EB31B3F7AC9D7DF33B604D8BB581B9B4770075332FFF8256770767FF3E7AB49A56D4117369EF00E436F63130973480B1D8C7C05CD200C6621F03734903188B7D0CCC250D602CF63130973480B1D8C7C05CD200C6621F037369C400CED9BC3A5A4D601F037369EF00CED9BC3A5A4D8B8581B9B47700E76C5E1DADA6C5DAC05C1A308093FAA5CDABA3D5B4581B984B531FE898EB3967F3EA68352DD606E6D2DE019CB37975B49A56D4117369EF00E436F63130973480B1D8C7C05CD200C6621F03734903188B7D0CCC250D602CF63130973480B1D8C7C05CD200C6621F03734903188B7D0CCC250D602CF6313097FEC500627B979FF1BF9DB3DDBC849F11984B773D80CEF6EEA559BDDDBC84170ECCA5BB1EC0D4F6EEA5D9B2DDBC84D70ECCA57F3080C9EB5F922DDBCD4B78EDC05CEA3588B9734D6DEF5E9A2DDBCD4B78EDC05CBAEB01707BF7D26CDD6E5EC2EB07E6D25D0FE0DAB08F81B9A4018CC53E06E692063016FB18984BBD01E83F6A6FE76B099B18984DBD37D4CD273E890FC08FB03931FB9E3173C0C40766659E6F6BB08FCE9FB4984D66F69A058D67CCCB34BF65D7B3814ECC1EDA54CF8AEB15FED874EED995AA3DF453C5262DDECE7D422C6AD5B759BFBF2D9F7F7645FCCBE98731F54ECB72BEC6B2EE447D5BF503E664A07A6759F734E9D3E405641F5F5FD9E759BD555CB6F3FD2FF677155F307A8738C9B221274DEAFCE8F3EC3A377A8A9F25DD1C5DDF5DE9AF59ED8D3F25BE60FF4444444444444444444444E47AFD010CC27E9C29F755860000000049454E44AE426082",
chevron="89504E470D0A1A0A0000000D4948445200000060000000600806000000E2987738000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA864000001AD49444154785EEDDCA14E03411485E14A248FC0832090481C48248F80C4F118283412041E8942A0F0180402CC9E4B26591272D3DDB4B333BD97E4FF92AAD211FF6958C4B2AB150000000000000000C08E98D9D1F8DAF7EFA123333B97F46123495F6676E97F0E1D48BAF80DEF49BA37B33DFF1934527ED58CDFF6498CD091999DF8E0EB30422792CE7CEC298CD081991DF8D07318A10349373EF41C46686CBC103FFBD07318A13146488011126084041821014648801112608404182101464880111260840418210146488011126084041821014648801112A819611886474668A87284574668A87284177F0E16A81941D2A93F070B6C3B82A43B7F06169274EB434F91F4E03F8F052AEEBABBF667A0D2B6F18761F8F467A0D2B6F1257D9BD9A13F07152AE2BF97BBB4FD39A85011FF8DF88D103F10F103113F10F103113F10F103113F10F103113F10F103113F10F103113F10F103113F10F103113F10F103CD3D35711DE23734DEB936FBD4C4BF88DFD8A64F4D2C88DFC1A64F4D247E2725AA8FED11BFB3B9BF8088BF03E385B8FCAF968FFF44FC1D92746C6657E555AE0DFE7D000000000000000080FFEC078437DB52EBB63F5B0000000049454E44AE426082",
returning="89504E470D0A1A0A0000000D4948445200000060000000600806000000E2987738000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000021949444154785EEDDC2D8F14411485E195C8758B442291FB13904824128944AE43F21390C8952B10389048248E9548307D2EB9490DE99CEC6CD7A4ABB68AE47D9251D3B7C539F3D1D353DD67670000000000000000000344C40B499FCBE38D3F8F8E22E22A8CA477BE1D3AB82BFC24E9976F8BC622E295077F20E9B76F8F86EE0B3F49BAF619345211FE8F8878E27368208F763CF035C2EF48D2F3FC6CF7D00FF28B37229EF91C1A20FC81087FA00C7623FC7C8EF07B28E1E7ABFB4E197EBE3B7C0E0D10FE4011F194F007C963F8722C7F94A4973E87066AC2CF5FC13E8706087FA0883827FC414AF8DF3C6D73E5736880F00722FC8122E291A41B4F7B4DD27B9F430395E17FF0393440F88311FE4019AE07BE96E5F80C1AA9093F3F9E7C0E0D10FE40B93CD0035FCB759C84DF89A42F1E38EE575E906F3DCB932DCBF2C9778E93EC3B03B02CCBE27B44BDDD0B8B25C9778A7ABB17164BFAE93B453D491F3DD39348BA90F4C7778C6DE5B0FCDC333D19A79B2740091328257CF7D4D724BDF63934C48A870950C204286102A504D67D8EC4CAE70950C2042A4BB8F43934C4F55F13A0840950C204B2040F7E4DD22D57C177C67D2026400913A82CE1B1CFA1A15CA2E1C1AF95FF1AF6FF7B84E38EDD92EC80121E00254CA0A284AF2C73EC8C85BE13A0840950C204F2B6941EFC1A77CEED6CEB82BFDD0B5CB16DAB04DF1E1D1C2B818BFE1E5029E1DF1773298493750000000000000000E0BFF5173C32BE2A735BA8770000000049454E44AE426082",
pill="89504E470D0A1A0A0000000D494844520000005A0000002C0806000000E5D3AFDE000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA86400000221494441546843EDDB2D50C3401005E04A6425B21289ACAC445622914824B20E89445656222B914824125989C4BD655EBA61C8D2BF4B379D297DDF0C86A449B373BDECEDDDF57A7B32B37300B76636013005F0C23F3B52F5F70730F367BA33B3417CEE83E08DF9058E39A0A500BC99D9BD995DC478A4F3D6FB14BFC4A9F1D69EDFCACDAC0FE001C057BCE92903F0C8C617E3D50A7F2A00DEE34D6409C002C030C6AD08802B009FF1E2D2E4BFF49B18BF9DF083F182B2D524C67123B6E47805D90D53DD18CF95BC4F5677D1927723A318D706CF2E3EE287A58C37D4F5E99FA72B9200C0738C6FC50723CA93735DC638B3354FE359B21F00F34690F9028C27490E6670BF033D8927480EF6143F8106F01A4F901C1CA2D7AD79100F4ABA115B330BDBD221A6CD0CF4C9D797BB56651F4CACE301C9C5D919BD080FA07A21AAB671180CF422FE53F231D09CDD950EB19AC740CFE301C9C5395715930E80EB5F3832E4A210E910C72A6CD1C378407201B8AE8B4A4AF13AE293296775A03585D591C69416AB4BF10449D35C58A3A1783E5F4AB7EC366A9C488C27CADEC68D20D754C9CB5355ECD6F1554A5A729063EB6AA571FC8494E1AC558CEB4A1A2DB6578D024BA80652CE0B74CD2C6317DC4E112F26AB79C32C0F728DE374BD2037DBB94FDE8639B606347FF9A4C9E6ECA20D6624DA3854059845B8767B564AF0261CDC9C5A97C2979DEF126EDF17B7C11B7A1F3EF36DBDFFA6DCEADBDAF84C1C2D73E3543F3E7F896F5F3CC692862F8A9D0000000049454E44AE426082",
row="89504E470D0A1A0A0000000D494844520000019D00000031080600000001767483000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA864000001ED49444154785EEDDC21531B4118C7E14824125959998FD08F80AC44565656F61B54462291482432125989442271FFED6CE6C834EF24252D97357D9E19CCBD9B43FE66EF36592CDED05A3B4FF239C94D92FBFED700F8EFBD36A1F7A1B576D57B511B72B4D6DA459255FD270070C814A08BDA943FEAC54AF25C6F06006F49F292E46B6DCB5E497ED41B00C0DF9A763D67B5335B8203C09C92DCD5D66C24F9521703C07BF50DCD4E70A643032F752100CC64F9FB2EE7BA4E01602E49D6DB5D4E1D02C0092C37C7A3EB55003881EFFDD1DA6DBD0A00734BF2D0A3B3AE0300985B92A71E9DC73A008053E8EF74006008D1016018D1016018D1016018D1016018D1016018D1016018D1016018D1016018D1016018D1016018D1016018D1016018D1016018D1016018D1016018D1016018D1016018D1016018D1016018D1016018D1016018D10160984592A77A11004EA147E7A15E0480B92579EED1B9AB0300985B929FFD9DCEB73A0080B92559F5E87CAC030038814F8B2EC9BA4E00602ED3A1B5B34D745A6BCBBA00006674B909CEABFEACADAE0080F74A72BF139CAE6F7BFAA02E06807F95E4B1B5765E9BB3D107BEB703C01CA6E07CA8ADD931ED786EEA8701E058D393B3FD3B9C7DFA4B9FFE459E7A230038643AA576559B72B4293E2BBFD106C03EBD0F49AE7B2FB6C7A20FF8057AD32A99E17A7EE10000000049454E44AE426082",
wider="89504E470D0A1A0A0000000D49484452000000B90000002B080600000024032914000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA8640000018A49444154785EEDDDA14E03411485E14A24B21289442279042412894456E29048641F814740229148241259776E739BD9A67BB361253B27FF97D4EC6EA9F93399DD0D33ABD58C88B895F42AE93D3F01FCB3A145495B4977117156BB9D955F92F428E9B7FE00B0349276929E23E2BCB63C29222E257DD53F042C5D1B946F6AD3236D6AC2E88DDEDDD7B60FDA08BEAB57039D1A8FE86D0EFE5DAF027AD56624EB63E47993592F027A27E9E57414679A025717398AE77346C0D52623DFD6A3808B7C699491F31613B6F2814A46CE531558CB1B4FC01A91C31E91C31E91C31E91C31E91C31E91C31E91C31E91C31E91C31E91C31E91C31E91C31E91C31E91C31E91C31E91C31E91C31E91C35EFE8FE74F3D0838C9C83FEA41C0450EE219F95B3D01B890F499913FD413808B5C9C3F6F3CD7F504E042D2F5B0AA2D4BC5C1CE6189B893F5C9D7AC6C0B4357C7C8DB68CEEAB670B219053E683B68015DCBE9776D7B244774A62EE8D8536D7A52DB248BE7E7E8467BA9F9F7F6865372E29EFBAEB0AF279628971DCFDDC2E7E2DE03FD3F429F47FCD3020000000049454E44AE426082",
tab="89504E470D0A1A0A0000000D494844520000004A00000028080600000059EC6C20000000017352474200AECE1CE90000000467414D410000B18F0BFC6105000000097048597300000EC300000EC301C76FA86400000136494441546843EDDAA14E034118C4F19395482412D94740F2089548241289432291481E0159598944229148DC4C33ED92DC7DBDD04970DDF925557B6DD27F6EB74DEE1B8619242F00DC0158EBC51337FA9E0F242F6B8F5924EF01FCD40FEB098047928BDA66A7DD459BFAA65E01F820B9AC911600DEEBC5BD03F045F26C1C4A7B33660078F98DB4ECFD4C325CE56E3200781A7AF8F9FF2F3552A8CFBA105300BEB5F5C29050A68432259429A14C09654A2853429912CA9450A68432259429A14C09654A2853429912CA9450A68432259429A14C0965D2E32A3D5F8F3FE849BA426582E5080DB028D4735D88293552A8EBBA10076E76132D005EEB4AECE9681ACF479DE7503FD4C6A1A6339DDA821A46A817F7AA45DA6FB9AADD596FF54DBD69FF048E4F0703586924AFA7B94E0DB7EAAC06705B7BC816BC0F37882454D18D0000000049454E44AE426082"}
 local function rgb(n,alpha)
  local function ch(v) return ((v&255)/255)^4.45 end
  return {R=ch(n>>16),G=ch(n>>8),B=ch(n),A=alpha or 1}
 end
 local bg,edge,shade=rgb(0x202024,.989),rgb(0x4a4a50),rgb(0x000000,.19)
 local bright,mid,dim=rgb(0xf6f6f7),rgb(0xc5c5c8),rgb(0x9e9ea4)
 local raised,hot,line,rail,accent=rgb(0x39393e),rgb(0x4b4b51),rgb(0x333336),rgb(0x616165),rgb(0xff815e)
 local tint=rgb(0x35353a,.54)
 local keyFace,keyLine,quiet=rgb(0x2f2f32),rgb(0x49494d),rgb(0xb1b1b6)
 local W=446
 local function create(parent,kind)
  local state=S
  local cls=state.menuClasses[kind]
  if not valid(cls) then
   cls=StaticFindObject("/Script/UMG."..kind)
   state.menuClasses[kind]=cls
  end
  assert(valid(cls) and valid(parent),"navigation class or parent")
  local o=H.GetGameplayStatics():SpawnObject(cls,parent)
  Route.check(state)
  assert(valid(o) and valid(parent),"navigation "..kind)
  local slot=parent:AddChildToCanvas(o)
  Route.check(state)
  assert(valid(slot) and valid(o),"navigation slot")
  o:SetVisibility(3)
  return o,slot
 end
 local function shape(o,key,d)
  local state=S
  local t=d.tex[key]
  if not valid(t) then
   local arr={}
   for hex in mask[key]:gmatch("..") do arr[#arr+1]=tonumber(hex,16) end
   local lib=StaticFindObject("/Script/Engine.Default__KismetRenderingLibrary")
   if not valid(lib) then return end
   t=lib:ImportBufferAsTexture2D(state.world,arr)
   if state~=S or not valid(t) or not valid(o) then return end
   d.tex[key]=t
  end
  o:SetBrushFromTexture(t,false)
 end
 local function pos(a,x,y)
  if a.x~=x or a.y~=y then a.slot:SetPosition({X=x,Y=y}) a.x=x a.y=y end
 end
 local function size(a,w,h)
  if a.w~=w or a.h~=h then a.slot:SetSize({X=w,Y=h}) a.w=w a.h=h end
 end
 local function layout(d)
  local lib=StaticFindObject("/Script/UMG.Default__WidgetLayoutLibrary")
  local v=lib:GetViewportSize(S.world)
  local scale=lib:GetViewportScale(S.world)
  if scale<=0 or v.X<=0 or v.Y<=0 then return end
  local w,h=v.X/scale,v.Y/scale
  -- Reduce the menu by 16% at 1080p and above, taper to 4% at 720p.
  -- The same transform drives text, animation and pointer hit testing.
  local small=math.min(1,math.max(0,(1080-math.min(v.X*9/16,v.Y))/360))
  local z=math.min(w/1792,h/1110)*(.84+.12*small)
  if z~=d.z or d.width~=w or d.height~=h or d.h~=d.body.h then
   d.z=z d.width=w d.height=h
   -- Both draw and input use the same DPI-adjusted local units.
   d.ox=w*.024 d.oy=h*.083
   size(d.body,W,d.h)
   pos(d.body,d.ox-(1-z)*W*.5,d.oy-(1-z)*d.h*.5)
   d.body.o:SetRenderScale({X=z,Y=z})
  end
 end
 local function place(group,key,kind,x,y,w,h)
  local a=group.pool[key]
  if not a then
   local o,s=create(group.o,kind)
   a={o=o,slot=s} group.pool[key]=a
   if kind=="TextBlock" then o:SetClipping(1) end
  end
  local d=S.compact
  a.gen=d.gen
  if not a.shown then
   a.o:SetVisibility(3) a.shown=true
   -- A quick page reversal can hide a row partway through its entrance.
   if kind=="CanvasPanel" and a.pool then
    a.o:SetRenderOpacity(1)
    a.o:SetRenderTranslation({X=0,Y=0}) a.dy=0
   end
  end
  pos(a,x,y) size(a,w,h)
  if a.z~=group.n then a.slot:SetZOrder(group.n) a.z=group.n end
  group.n=group.n+1
  return a
 end
 local function row(d,id,y,h,delay)
  local a=place(d.body,id,"CanvasPanel",0,y,W,h)
  a.pool=a.pool or {} a.n=1 a.by={}
  a.delay=delay or 0
  d.group=a
  return a
 end
 local function item(kind,name,x,y,w,h)
  local g=S.compact.group
  g.by[name]=(g.by[name] or 0)+1
  return place(g,name..g.by[name],kind,x,y,w,h)
 end
 local function icon(key,x,y,w,h,c,angle)
  local a=item("Image",key,x,y,w,h)
  if not a.ready and key~="rect" then
   local state=S
   pcall(shape,a.o,key,S.compact)
   Route.check(state)
   assert(valid(a.o),"expired navigation image")
   a.ready=true
  end
  if a.c~=c then a.o:SetColorAndOpacity(c) a.c=c end
  if (a.angle or 0)~=(angle or 0) then a.o:SetRenderTransformAngle(angle or 0) a.angle=angle end
  return a
 end
 local function txt(x,y,w,sz,str,c,align)
  local a=item("TextBlock","text",x,y,w,math.ceil(sz*1.96+4))
  if a.sz~=sz then local f=a.o.Font f.Size=sz a.o:SetFont(f) a.sz=sz end
  if a.str~=str then a.o:SetText(FText(str)) a.str=str end
  if a.align~=(align or 0) then a.o:SetJustification(align or 0) a.align=align or 0 end
  if a.c~=c then a.o:SetColorAndOpacity({SpecifiedColor=c,ColorUseRule=0}) a.c=c end
  return a
 end
 local function hit(id,x,y,w,h,arg)
  local d=S.compact
  d.hits[#d.hits+1]={id,x,y+d.group.y,w,h,arg,d.group}
  return d.hover==id
 end
 local function target(d,x,y)
  for _,e in ipairs(d.hits) do
   local actual=e[3]+(e[7].dy or 0)
   if x>=e[2] and x<e[2]+e[4] and y>=actual and y<actual+e[5] then return e[1],e[6] end
  end
 end
 local function button(id,x,y,w,h,str,selected)
  local on=hit(id,x,y,w,h)
  icon("wider",x,y,w,h,selected and bright or on and hot or raised)
  txt(x,y+8,w,14,str,selected and bg or bright,1)
 end
 local function keycap(x,y,w,h,str,selected,hover)
  if not selected and not hover and w==44 then
   icon("tab",x,y,w,h,keyLine)
   icon("tab",x+1,y+1,w-2,h-2,keyFace)
  else icon("tab",x,y,w,h,selected and bright or hover and hot or raised) end
  txt(x,y+math.floor((h-20)/2),w,12,str,selected and bg or w==44 and mid or bright,1)
 end
 local function move(name,tile,to,axis)
  local d=S.compact
  local s=d.travel[name]
  if not s then s={p=to,goal=to} d.travel[name]=s end
  s.tile=tile s.axis=axis s.gen=d.gen
  if s.goal~=to then s.from=s.p s.goal=to s.at=os.clock() d.moving=true end
  if axis=="x" then pos(tile,s.p,tile.y) else pos(tile,tile.x,s.p) end
 end
 local function sw(i,value)
  icon("pill",354,10,62,30,value and bright or rail)
  local p=value and 390 or 358
  local cap=icon("ball",p,14,22,22,value and bg or bright)
  move("toggle"..i,cap,p,"x")
  local center=icon("ball",p+8,22,6,6,value and accent or rail)
  move("center"..i,center,p+8,"x")
 end
 local function heading(d,edit)
  row(d,"head",0,74,0)
  if edit then
   local back=hit("back",8,10,53,49)
   icon("ball",18,16,37,37,back and hot or raised)
   icon("returning",26,24,21,21,bright)
   txt(68,19,200,18,"按键设置",bright)
  else
   d.needle=icon("needle",22,17,35,35,accent)
   txt(68,18,114,18,"后室导航",bright)
   local weapon=hit("weapon",221,13,97,44)
   icon("wider",222,17,94,35,weapon and hot or keyFace)
   txt(225,23,55,13,"武器",weapon and bright or mid,1)
   txt(276,26,36,10,U.key(U.value[6]),quiet,1)
   local editKeys=hit("edit",319,10,58,49)
   icon("tab",324,17,48,35,editKeys and hot or keyFace)
   icon("keys",336,23,24,24,editKeys and bright or mid)
  end
  local close=hit("close",382,10,52,49)
  icon("ball",390,17,35,35,close and hot or keyFace)
  icon("cross",398,25,19,19,close and bright or mid)
  icon("rect",22,69,402,1,line)
 end
 local function fit(val,available,maximum)
  local units=0
  for ch in val:gmatch(utf8.charpattern) do units=units+(#ch>1 and 1.03 or .63) end
  return math.max(10,math.min(maximum,math.floor(available*.72/math.max(1,units))))
 end
 local function drawMain(d,opts,code)
  local rows={"寻路","目标","队友","密码提示","按键设置"}
  local icons={"track","waypoint","people","lock","keys"}
  row(d,"selection",78,270,.018)
  local mark=icon("row",13,0,420,50,raised)
  move("focus",mark,(S.row-1)*52,"y")
  for i,title in ipairs(rows) do
   row(d,"row"..i,78+(i-1)*52,50,i*.019)
   local selected=i==S.row
   local on=hit("r"..i,12,-1,422,52,i)
   if on and not selected then icon("row",13,0,420,50,tint) end
   icon(icons[i],30,13,23,23,selected and accent or on and bright or mid)
   txt(66,12,115,15,title,bright)
   if i==1 or i==4 then sw(i,i==1 and enabled or i==4 and hintsOn)
   elseif i==5 then
    txt(294,15,86,12,U.key(U.value[1]),dim,2)
    icon("chevron",393,15,18,18,mid)
   else
    local val=opts[i]
    local n=fit(val,208,14)
    icon("chevron",153,15,18,18,selected and bright or mid,180)
    local title,index,meters=val:match("^(.+) (%d+/%d+) (%d+米)$")
    if i==2 and title and utf8.len(title)<=5 and #index<=5 and #meters<=7 then
     local f=fit(title,83,14)
     txt(176,25-math.floor(f*.86),83,f,title,selected and bright or mid,1)
     txt(259,16,53,11,index,quiet,1)
     txt(312,14,74,13,meters,selected and bright or mid,1)
    else
     txt(177,25-math.floor(n*.86),211,n,val,val=="暂无队友" and dim or selected and bright or mid,1)
    end
    icon("chevron",393,15,18,18,selected and bright or mid)
   end
  end
  row(d,"bottom",347,49,.105)
  icon("rect",22,0,402,1,line)
  for j=1,4 do
   local x=(j<3 and 22 or 228)+((j-1)%2)*50
   keycap(x,13,44,28,U.key(U.value[j+1]),false,hit("step"..j,x-2,6,48,42,j))
  end
  txt(128,17,91,12,"上下移动",quiet)
  txt(334,17,95,12,"左右调整",quiet)
  if code then
   row(d,"answer",399,48,.120)
   icon("row",14,1,418,43,raised)
   txt(30,12,108,12,"本关提示",dim)
   local n=fit(code,284,14)
   txt(129,22-math.floor(n*.86),284,n,code,bright,2)
  end
 end
 local function drawSettings(d)
  local weapon=S.edit>=6
  local first=weapon and 6 or 1
  row(d,"tabs",81,41,.014)
  icon("row",14,0,418,40,raised)
  move("tab",icon("wider",18,4,205,32,bright),weapon and 223 or 18,"x")
  for i,title in ipairs({"后室导航","武器面板"}) do
   local x=18+(i-1)*205
   local selected=weapon==(i==2)
   local over=hit("tab"..i,x,0,205,40,i==1 and 1 or 6)
   txt(x,8,205,13,title,selected and bg or over and bright or mid,1)
  end
  row(d,"cursor",133,195,.02)
  move("pick",icon("row",14,0,418,38,raised),(S.edit-first)*39,"y")
  for i=first,weapon and 9 or 5 do
   local selected=i==S.edit
   row(d,"binding"..i,133+(i-first)*39,38,.03+.018*(i-first))
   local hover=hit("key"..i,14,-.5,418,39,i)
   if hover and not selected and not S.capture and not S.confirm then icon("row",14,0,418,38,tint) end
   if selected then icon("ball",23,16,6,6,accent) end
   txt(39,7,195,14,U.titles[i],selected and bright or mid)
   if i==7 and U.value[i]=="LeftMouseButton" then txt(202,8,108,12,"鼠标左键",dim,2) end
   keycap(327,5,88,28,U.key(U.value[i]),selected,hover)
  end
  if weapon then
   row(d,"guninfo",290,39,.112)
   txt(28,9,387,12,U.get("ETBGaiaReady")==1 and "射击键可选鼠标左键" or "请同时安装武器模组",dim)
  end
  row(d,"actions",336,148,.122)
  icon("rect",22,0,402,1,line)
  if S.confirm or S.capture then
   local msg=S.confirm and (S.confirm=="reset" and "恢复全部默认按键？" or "与游戏按键重合") or "请按要指定的按键"
   txt(23,13,356,15,msg,bright)
   if S.confirm and S.confirm~="reset" then keycap(339,10,74,33,U.key(S.confirm),true) end
   txt(23,54,399,13,S.note or (S.capture and "支持字母、数字、符号和功能键" or "确认后生效"),S.note and accent or mid)
   button("cancel",18,97,S.confirm and 200 or 410,41,"取消",false)
   if S.confirm then button("confirm",228,97,200,41,"确认",true) end
  else
   txt(23,12,100,13,"预设按键",mid)
   if S.note then txt(119,12,303,12,S.note,S.saved and bright or accent,2) end
   for j,k in ipairs(U.presets[S.edit]) do
    local x=18+(j-1)*84
    local on=hit("preset"..j,x,43,74,38,k)
    keycap(x,43,74,38,U.key(k),U.value[S.edit]==k,on)
   end
   button("reset",18,97,200,41,"恢复默认",false)
   button("capture",228,97,200,41,"指定按键",true)
  end
 end
 local function tidy(g,d)
  for _,a in pairs(g.pool) do
   if a.shown and a.gen~=d.gen then a.o:SetVisibility(1) a.shown=false end
  end
 end
 -- A spring from rest with a short overshoot. Values settle exactly on the final frame.
 local function response(t)
  if t>=.37 then return 1 end
  if t<=0 then return 0 end
  return 1-math.exp(-15*t)*(math.cos(15*t)+math.sin(15*t))
 end
 local function offset(d,now)
  if d.enter then
   local dt=math.max(0,now-d.enter)
   local q=1-response(dt)
   local z=d.z
   local size=z*(1-.065*q)
   d.q=q
   if d.needle and d.needle.shown then d.needle.o:SetRenderTransformAngle(-26*q) end
   d.body.o:SetRenderScale({X=size,Y=size})
   d.body.o:SetRenderTranslation({X=-14*z*q,Y=-13*z*q})
   d.body.o:SetRenderOpacity(1-(1-math.min(1,dt/.20))^3)
   if dt>=.37 then d.enter=nil end
  end
  if d.wave then
   local dt=math.max(0,now-d.wave)
   for _,g in pairs(d.body.pool) do
    if g.shown and g.delay>0 then
     local t=math.max(0,dt-g.delay)
     local q=1-dawn.Row(t/.26)
     g.dy=q*3
     g.o:SetRenderTranslation({X=0,Y=g.dy})
     g.o:SetRenderOpacity(1-.65*q)
    end
   end
   if dt>=.39 then d.wave=nil end
  end
  if d.moving then
   d.moving=nil
   for _,s in pairs(d.travel) do
    if s.gen==d.gen and s.at then
     local time=math.max(0,now-s.at)
     s.p=s.from+(s.goal-s.from)*response(time)
     if s.axis=="x" then pos(s.tile,s.p,s.tile.y) else pos(s.tile,s.tile.x,s.p) end
     if time>=.37 then s.at=nil else d.moving=true end
    elseif s.gen~=d.gen and s.at then
     s.p=s.goal s.at=nil
    end
   end
  end
 end
 local function paint(opts)
  local d=S.compact
  if not d then
   -- A fresh tree keeps mouse focus isolated. Reuse surviving masks only
   -- inside this map. shape() reimports textures reclaimed by Unreal GC.
   S.menuClasses=S.menuClasses or {}
   S.menuTextures=S.menuTextures or {}
   local o,slot=create(S.root,"CanvasPanel")
   d={body={o=o,slot=slot,pool={}},tex=S.menuTextures,gen=0,enter=os.clock(),travel={}}
   S.compact=d S.labels={o}
   slot:SetZOrder(5100)
   -- Let Slate stop at the guide board; the rest of the screen stays transparent to input.
   S.overlay:SetVisibility(4) S.root:SetVisibility(4) o:SetVisibility(0)
  end
  local page=S.edit and "settings" or "main"
  local code=(not S.edit and S.row==4 and hintsOn and hintMenuText) and hintMenuText()
  d.h=S.edit and 491 or code and 456 or 403
  if page~=d.page then d.wave=os.clock() d.hover=nil d.travel={} d.page=page end
  d.opts=opts d.hits={} d.gen=d.gen+1 d.body.n=1
  local mode=page..tostring(S.edit)..tostring(S.confirm)..tostring(S.capture)
  if d.mode~=mode then d.mode=mode d.hover=nil end
  if d.h~=d.body.h or not d.z then layout(d) end
  assert(d.z,"guide viewport")
  row(d,"surface",0,d.h,0)
  icon("surface",0,5,W,d.h,shade)
  icon("surface",0,0,W,d.h,edge)
  icon("surface",1,1,W-2,d.h-2,bg)
  heading(d,S.edit)
  if S.edit then drawSettings(d) else drawMain(d,opts,code) end
  tidy(d.body,d)
  for _,a in pairs(d.body.pool) do if a.shown then tidy(a,d) end end
  offset(d,os.clock())
 end
 U.paint=paint
 U.hit=target
 -- Inverse of the board transform about the default centred UMG pivot.
 -- GetMousePositionOnViewport has already applied the DPI conversion.
 local function point(d)
  local mouse=StaticFindObject("/Script/UMG.Default__WidgetLayoutLibrary"):GetMousePositionOnViewport(S.world)
  local q=d.q or 0
  local zoom=1-.065*q
  local x=((mouse.X-d.ox)/d.z+14*q-W*.5)/zoom+W*.5
  local y=((mouse.Y-d.oy)/d.z+13*q-d.h*.5)/zoom+d.h*.5
  return x,y
 end
 local function press(d,pc,now,native)
  -- The same down edge may be reported both by UE4SS and by PlayerInput.
  -- Never execute it twice, including a page change under the pointer.
  if native then
   if d.heldAtOpen or (S.mouseHeld and d.handled) or now<(d.pollFence or 0) then return end
   d.nativeFence=now+.10
  else
   if now<(d.nativeFence or 0) then d.handled=true return end
   d.pollFence=now+.075
  end
  d.handled=true
  d.action=(d.action or 0)+1
  if not valid(S.overlay) or not S.overlay:IsInViewport() or not pc.bShowMouseCursor then return end
  local pawn,view=pc.Pawn,pc:GetViewTarget()
  if not alive(pawn) or pawn.bIsDead==true or pawn.HasBeenKilled==true or pawn.IsDead==true or not valid(view) or pawn:GetAddress()~=view:GetAddress() or U.chat(.35) then return end
  local x,y=point(d)
  d.hover=target(d,x,y)
  if d.hover then U.click(pc,x,y) end
 end
 function U.pointerDown()
  -- This callback is also registered outside guide mode. Never touch Unreal
  -- objects from the input thread, or run an action after the menu changed.
  local d=S.compact
  if not d or not S.row or not S.cursor then return end
  local mode,action,stamp=d.mode,d.action,os.clock()
  ExecuteInGameThread(function()
   if S.compact~=d or not S.row or d.mode~=mode or d.action~=action then return end
   local ok,err=pcall(function()
    local now=os.clock()
    if now-stamp>.35 then return end
    local pc=controller(true)
    if U.current(pc) and S.cursor==pc:GetAddress() and valid(S.root) then press(d,pc,now,true) end
   end)
   if not ok then
    if S.compact==d then pcall(U.close,savedPC) end
    log("guide pointer "..tostring(err))
   end
  end)
 end
 function U.motion(now,clicked,pc)
  local d=S.compact
  if not d then U.close(pc) return end
  if not S.mouseHeld then d.heldAtOpen=nil d.handled=nil end
  if clicked then press(d,pc,now,false) if S.compact~=d then return end end
  if now>=(d.resize or 0) then d.resize=now+.35 layout(d) end
  if d.enter or d.wave or d.moving then offset(d,now) end
  if clicked or now<(d.poll or 0) then return end
  d.poll=now+.024
  local x,y=point(d)
  local over=target(d,x,y)
  if d.hover~=over then d.hover=over paint(d.opts) end
 end
end


function U.targetValue(t)
 local cm=(S.dest and S.dest==t.id and S.remaining) or t.d
 local m=math.min(9999,math.floor(cm/100+.5))
 return (t.title or label(t.name)).." "..S.choice.."/"..#S.targets.." "..m.."米"
end
local function menu()
 if U.modern then return end
 if not valid(S.root) then return end
 S.fx=nil S.slide=nil
 if S.edit then
  U.paint()
  log("settings "..U.order[S.edit].." "..U.value[S.edit].." "..(S.capture and "listening" or S.confirm or S.note or "ready"))
  return
 end
 local opts={enabled and "开" or "关","自动","关",hintsOn and "开" or "关","设置"}
 local t=S.targets[S.choice]
 if S.selected and t then opts[2]=U.targetValue(t) end
 if not S.selected and t and t.rank<=0 then opts[2]="自动 "..(t.title or label(t.name)) end
 if S.friend then opts[2]="队友"
 elseif not t and S.row==2 then opts[2]=enabled and "正在查找" or "请先开启寻路" end
 local members=teammates()
 if S.friend then opts[3]="同步中" elseif #members==0 then opts[3]="暂无队友" end
 for i,pl in ipairs(members) do if S.friend==pl.id then opts[3]="#"..pl.index.." "..math.floor(dist(pl.pos,S.pawn:K2_GetActorLocation())/100).."米" end end
 U.paint(opts)
 log("menu "..S.row.." "..opts[S.row])
end

local function change(delta,vertical)
 if not S.row then return end
 S.slide=vertical and -delta*35 or 0
 if vertical then S.row=(S.row-1+delta)%5+1
 elseif S.row==1 then
  enabled=not enabled
  stopPlan() S.doorGuide=nil S.refresh=true
  if not enabled then hide(0) S.paused=true end
 elseif S.row==2 then
   if S.friend then S.friend=nil S.mate=nil S.selected=nil S.choice=1 stopPlan() hide(0) S.refresh=true menu() return end
   if #S.targets==0 then menu() return end
  local i=((S.selected and S.choice or 0)+delta)%(#S.targets+1)
  S.selected=i>0 and S.targets[i].id or nil S.choice=math.max(i,1)
  local keep=enabled and S.dest and S.targets[S.choice] and S.targets[S.choice].id==S.dest
  enabled=true
  if not keep then stopPlan() hide(0) end
 elseif S.row==3 then
  local team=teammates() local i=0
  if #team==0 then
   if S.friend then S.friend=nil S.mate=nil S.refresh=true stopPlan() hide(0) end
   menu() return
  end
  for j,m in ipairs(team) do if S.friend==m.id then i=j end end
  i=(i+delta)%(#team+1)
   S.missingAt=nil S.absentAt=nil S.nextMesh=nil S.repathAt=nil S.refresh=true
   S.friend=i>0 and team[i].id or nil S.mate=nil S.doorGuide=nil S.selected=nil S.choice=1 enabled=true stopPlan() hide(0)
 elseif S.row==4 then hintsOn=not hintsOn
 elseif S.row==5 then U.edit(1) return end
 menu()
end
function U.chat(period)
 local now=os.clock()
 if Gate.busy() then return true end
 if period and now<(S.chatDue or 0) then return S.chatFocused end
 S.chatDue=now+math.min(period or 0,.08)
 S.chatFocused=GameInput.blocked(S.worldId,Gate.controller)
 return S.chatFocused
end
function U.loading()
 return Gate.busy()
end
function U.current(pc)
 if U.loading() or S.cleanUp=="travel" or not alive(pc) or not pc:IsLocalPlayerController() then return false end
 local w=pc:GetWorld()
 return valid(w) and w:GetAddress()==S.worldId and valid(w.PersistentLevel) and w.PersistentLevel:GetAddress()==S.rootId
end
-- Camera input can be restored even if the overlay has already been destroyed.
-- Pending recovery holds scalar identity only, never references to old actors.
function U.captureOwner()
 if S.cursor then
  U.held={id=S.cursor,look=S.look,tag=S.cursorTag,world=S.worldId,root=S.rootId}
 end
end
function U.release(pc)
 local hold=U.held
 if not hold or not alive(pc) then return end
 local w=pc:GetWorld()
 if not valid(w) or not valid(w.PersistentLevel) then return end
 if pc:GetAddress()~=hold.id or not pc:IsLocalPlayerController()
  or (hold.tag and pc:GetFName():ToString()~=hold.tag)
  or (hold.world and w:GetAddress()~=hold.world)
  or (hold.root and w.PersistentLevel:GetAddress()~=hold.root) then U.held=nil return end
 local state=S
 if hold.look then
  local ok=pcall(function()pc:SetIgnoreLookInput(false)end)
  if state~=S then return end
  if ok then hold.look=nil end
 end
 if not alive(pc) then return end
 if pc.bShowMouseCursor or hold.input then
  hold.input=true
  local ok=pcall(function()
   pc.bShowMouseCursor=false
   if state~=S then return end
   StaticFindObject("/Script/UMG.Default__WidgetBlueprintLibrary"):SetInputMode_GameOnly(pc)
  end)
  if state~=S then return end
  if ok then hold.input=nil end
 end
 if not hold.look and not hold.input then U.held=nil
 else
  hold.tries=(hold.tries or 0)+1 hold.due=os.clock()+.2
  if hold.tries>=5 then U.held=nil log("input restoration failed") end
 end
end
function U.close(pc,travel)
 local state=S
 U.captureOwner()
 S.cursor=nil S.cursorTag=nil S.look=nil S.row=nil S.edit=nil S.capture=nil S.confirm=nil S.note=nil
 S.compact=nil S.tiles=nil S.building=nil S.root=nil S.buttons=nil S.mouseHeld=nil S.hint=nil S.refresh=true
 U.set("ETBGuideMenuOpen",false)
 pcall(U.release,pc)
 if state~=S then return end
 if travel then S.orphan=S.overlay S.labels={} S.overlay=nil S.fx=nil S.hud=nil S.bearing=nil else clear() end
end
function U.hasViewport()
 local state=S
 local layout=StaticFindObject("/Script/UMG.Default__WidgetLayoutLibrary")
 if not valid(layout) or not valid(state.world) then return false end
 local size=layout:GetViewportSize(state.world)
 if state~=S or not size or not (size.X>0 and size.Y>0) then return false end
 local scale=layout:GetViewportScale(state.world)
 return state==S and scale and scale>0 and scale<100 and not U.loading()
end
function U.open(pc,edit)
 local state=S
 if S.row or U.held or not S.world or not U.current(pc) or pc.bShowMouseCursor or U.chat() then return end
 if S.map=="SplashScreenMap" or S.map=="MainMenuMap" or S.map=="Lobby" or S.map=="TransitionLevel" then return end
 if U.get("ETBGaiaPanelOpen")==true or not U.hasViewport() or state~=S then return end
 local pawn,view=pc.Pawn,pc:GetViewTarget()
 if not alive(pawn) or pawn.bIsDead==true or pawn.HasBeenKilled==true or pawn.IsDead==true or not valid(view) or pawn:GetAddress()~=view:GetAddress() then return end
 local ok,e=pcall(function()
  clear()
  if state~=S then return end
  S.row=1 S.edit=edit S.hint=nil S.note=nil S.capture=nil S.confirm=nil
  S.compact=nil S.mouseHeld=U.down(pc,"LeftMouseButton") S.buttons={} S.slide=nil
  local p=panel()
  if state~=S then return end
  if not valid(p) or not valid(S.overlay) then error("missing menu canvas") end
  S.root=p
  menu()
  if state~=S then return end
  if not U.current(pc) or not valid(S.overlay) or not S.overlay:IsInViewport() or not U.hasViewport() then
   if state==S then U.close(nil,true) end
   return
  end
  S.compact.heldAtOpen=S.mouseHeld
  local lib=StaticFindObject("/Script/UMG.Default__WidgetBlueprintLibrary")
  S.cursorTag=pc:GetFName():ToString()
  S.cursor=pc:GetAddress()
  pc:SetIgnoreLookInput(true)
  if state~=S then return end
  S.look=true
  U.set("ETBGuideMenuOpen",true)
  if state~=S then return end
  pc.bShowMouseCursor=true
  if state~=S then return end
  lib:SetInputMode_GameAndUIEx(pc,S.overlay,0,false)
 end)
 if state==S and not ok then U.close(pc) log("open menu "..tostring(e)) end
end
local function toggle()
 local pc=controller(true)
 if S.row then U.close(pc) else U.open(pc) end
end
function U.edit(i)
 S.edit=i S.note=nil S.saved=nil S.capture=nil S.confirm=nil S.buttons={} S.slide=nil
 menu()
end
function U.commit(values)
 local ok,good=pcall(U.persist,values)
 if ok and good then
  U.value=values
  S.note="已保存" S.saved=true
  U.register()
 else S.note="保存失败" S.saved=false end
 S.capture=nil S.confirm=nil menu()
end
function U.choose(k,confirmed)
 if not S.edit then return end
 S.saved=nil S.confirm=nil S.capture=nil S.note=nil
 if not U.allowed[k] or (U.reserved[k] and not (S.edit==10 and k=="F1")) or (k=="M" and S.edit~=1) then S.note="保留按键 请换一个"
 else
  for i,v in ipairs(U.value) do
   if v==k and i~=S.edit then S.note="已用于"..U.titles[i] break end
  end
 end
 if S.note then menu() return end
 if not confirmed and k~=U.value[S.edit] and k~="LeftMouseButton" then
  local mapped=GameInput.mappings()
  if (mapped and mapped.used or U.stock)[k] then S.confirm=k menu() return end
 end
 local values={}
 for i,v in ipairs(U.value) do values[i]=v end
 values[S.edit]=k
 U.commit(values)
end
function U.click(pc,dx,dy)
 if not S.row or not S.compact then return end
 local id,arg=U.hit(S.compact,dx,dy)
 if not id then return end
 if id=="close" then U.close(pc) return end
 if S.edit then
  if id=="back" then U.edit(nil)
  elseif id=="cancel" then U.edit(S.edit)
  elseif id=="confirm" and S.confirm then
   if S.confirm=="reset" then
    local defaults={} for i,v in ipairs(U.defaults) do defaults[i]=v end
    U.commit(defaults)
   else U.choose(S.confirm,true) end
  elseif not S.capture and not S.confirm then
   if id=="reset" then S.note=nil S.confirm="reset" menu()
   elseif id=="capture" then
    S.note=nil S.capture=true S.buttons={} S.armAt=os.clock()+.12 menu()
   elseif id:sub(1,6)=="preset" then U.choose(arg)
   elseif arg then U.edit(arg) end
  end
 elseif id=="edit" then U.edit(1)
 elseif id=="weapon" then
  if U.get("ETBGaiaReady")==1 then U.close(pc) U.set("ETBGaiaPanelRequested",true)
  else U.edit(6) end
 elseif id:sub(1,4)=="step" then
  change((arg==1 or arg==3) and -1 or 1,arg<=2)
 elseif arg then
  S.row=arg
  if arg==5 then U.edit(1)
  elseif arg==1 or arg==4 then change(1,false)
  else change((dx>=133 and dx<198) and -1 or 1,false) end
 end
end


function U.down(pc,n)
 if not U.keys[n] then U.keys[n]={KeyName=FName(n)} end
 local key=U.keys[n]
 return pc:IsInputKeyDown(key) or pc:WasInputKeyJustPressed(key)
end
function U.frame(now)
 if not S.row then
  if U.held and now>=(U.held.due or 0) then
   local hold=U.held
   hold.due=now+.2
   local ok=pcall(function()U.release(controller(true))end)
   if not ok and U.held==hold then
    hold.errors=(hold.errors or 0)+1
    hold.due=now+math.min(1,.2*hold.errors)
    if hold.errors==5 then log("waiting for cursor owner") end
   end
  end
  if U.pollDue and now<U.pollDue then return end
  U.pollDue=now+.12
  if U.get("ETBGaiaSettingsRequested")==true then
   U.set("ETBGaiaSettingsRequested",false)
   U.open(controller(true),6)
  end
  return
 end
 local active=S.compact
 if active and not S.capture and not S.mouseHeld and not active.enter and not active.wave and not active.moving then
  if now<(active.checkAt or 0) then return end
  active.checkAt=now+.012
 end
 local before=S
 local ok,pc=pcall(controller,true)
 if before~=S then return end
 if not ok then U.close(nil,true) return end
 if not U.current(pc) or S.cursor~=pc:GetAddress() then U.close(pc,true) return end
 if not valid(S.overlay) or not S.overlay:IsInViewport() or not pc.bShowMouseCursor or not valid(S.root) then U.close(pc) return end
 if not S.nextChat or now>=S.nextChat then
  S.nextChat=now+.1
  local d=S.compact
  if d and d.opts and not S.edit and S.selected and not S.friend then
   local target=S.targets[S.choice]
   if target and target.id==S.selected then
    local val=U.targetValue(target)
    if d.opts[2]~=val then d.opts[2]=val U.paint(d.opts) end
   end
  end
  local pawn,view=pc.Pawn,pc:GetViewTarget()
  if not alive(pawn) or pawn.bIsDead==true or pawn.HasBeenKilled==true or pawn.IsDead==true or not valid(view) or pawn:GetAddress()~=view:GetAddress() or U.chat(.35) then U.close(pc) return end
 end
 local lmb=U.down(pc,"LeftMouseButton")
 local click=lmb and not S.mouseHeld
 S.mouseHeld=lmb
 U.motion(now,click,pc)
 if click or not S.row then return end
 if U.down(pc,"Escape") then U.close(pc) return end
 if not S.capture then return end
 local locked=false
 for _,n in ipairs({"LeftControl","RightControl","LeftAlt","RightAlt","LeftShift","RightShift"}) do
  if U.down(pc,n) then locked=true break end
 end
 if locked and not S.note then S.note="请按单个键" menu() end
 for _,n in ipairs(U.names) do
  local held=U.down(pc,n)
  if now>=S.armAt and not locked and held and not S.buttons[n] then
   U.suppress=n U.untilKey=now+.35
   U.choose(n) return
  end
  S.buttons[n]=held
 end
end
function U.action(n)
 if n=="M" or n==U.value[1] then return 1 end
 if not S.row then return end
 if n=="Up" then return 2 elseif n=="Down" then return 3 elseif n=="Left" then return 4 elseif n=="Right" then return 5 end
 for i=2,5 do if U.value[i]==n then return i end end
end
function U.register() U.set("MMKeys",table.concat(U.value,"|")) end
U.register()
local colorsByName={
 Red={"红",1,.055,.04},Blue={"蓝",.03,.28,1},Green={"绿",.01,.88,.26},Yellow={"黄",1,.77,.03},
 Pink={"粉",1,.1,.8},Cyan={"青",.1,1,1},Orange={"橙",1,.26,.02},Purple={"紫",.54,.09,1}
}
-- hintMenuText is declared before menu(). This block shares no navigation
-- controls. A nearby label and an actual puzzle possession are distinct.
local checkHint,hasHint
do
 local colorMaps={TopFloor="ColorPicker",Level05="ColorPicker",LP_LevelPlasticMariana="ColorPicker_PlasticMariana"}
 local codes={[0]="Red","Green","Blue","Yellow","Orange","Purple","Cyan","Pink"}
 local function fixedText()
  local rule=hints[S.map]
  if rule and rule[1] and not rule[1]:find("?",1,true) then return rule[1] end
 end
 hasHint=function() return hintsOn and (fixedText() or colorMaps[S.map]) end
 local function numberOf(value)
  if type(value)=="number" and codes[value] then return value end
 end
 local function encode(nums)
  if #nums~=4 then return end
  -- In TopFloor the game checks the four counts, not the order selected.
  -- The Plastic Mariana panel instead compares each row individually.
  if S.map=="TopFloor" then table.sort(nums) end
  local row={}
  for i=1,4 do
   if not codes[nums[i]] or (S.map=="TopFloor" and nums[i]>3) then return end
   row[i]=codes[nums[i]]
  end
  return "@"..table.concat(row," ")
 end
 local function colors(a)
  local nums={}
  if S.map=="LP_LevelPlasticMariana" then
   for j=0,3 do
    local n=numberOf(a["Row"..j.."Color"])
    if not n then return end
    nums[#nums+1]=n
   end
  else
   local manager=a.CarManager
   if not inWorld(manager) or not manager.CorrectColors then return end
   local bad=false
   manager.CorrectColors:ForEach(function(_,item)
    local n=numberOf(item:get())
    if not n or #nums>=4 then bad=true else nums[#nums+1]=n end
   end)
   if bad then return end
  end
  return encode(nums)
 end
 -- Resolve one class at a time. Discover unknown blueprint classes once,
 -- then query only the active world. A broken UE array export falls back to
 -- the existing global query on the same staggered schedule.
 local function live(a)
  local ok,yes=pcall(inWorld,a)
  return ok and yes
 end
 -- These three routes already identify their puzzle classes by this
 -- exact path. Check the resident class once per world before searching
 -- across all UObjects. Never request an asset load for a nearby puzzle.
 local primary={TopFloor="BP_ColorPicker_C",TheHub="BP_Computer_C",Level0="BP_PadLock_C"}
 local function roster(st,name)
  local cls=st.types[name]
  if not cls and not st.probed and primary[S.map]==name then
   st.probed=true
   local ok,resident=pcall(StaticFindObject,"/Game/Interactables/"..name:sub(1,-3).."."..name)
   Hint.require(st)
   if ok then cls=resident end
  end
  local out={}
  local function accept(a)
   if not inWorld(a) then return end
   local c=a:GetClass()
   if valid(c) and c:GetFName():ToString()==name then
    st.types[name]=c
    out[#out+1]=a
   end
  end
  local function collect(objs)
   for _,a in ipairs(objs or {}) do
    Hint.require(st)
    if not pcall(accept,a) then pcall(function()accept(a:get())end) end
   end
  end
  if cls then
   local ok,found=pcall(function()
    if not valid(cls) or cls:GetFName():ToString()~=name then return end
    local gp=H.GetGameplayStatics()
    if not valid(gp) or not gp.GetAllActorsOfClass then return end
    local list={}
    gp:GetAllActorsOfClass(S.world,cls,list)
    return list
   end)
   Hint.require(st)
   if ok and found then
    collect(found)
    if #out>0 then return out end
   end
   st.types[name]=nil
  end
  collect(FindAllOf(name))
  Hint.require(st)
  return out
 end
 local function garageCars(st)
  -- CorrectColors is not replicated to clients. Only the surviving puzzle
  -- cars in this room carry usable clues. Never combine maps or choose a
  -- subset while the level is still streaming in.
  if S.map~="TopFloor" then return end
  local nums={}
  for _,car in ipairs(roster(st,"BP_Car_C")) do
   if inWorld(car) and not car.bHidden then
    local p=car:K2_GetActorLocation()
    if p.X>=-1650 and p.X<=0 and p.Y>=5950 and p.Y<=7250 and math.abs(p.Z-4800)<150 then
     local n=numberOf(car.Color)
     if not n or n>3 or #nums>=4 then return end
     nums[#nums+1]=n
    end
   end
  end
  return encode(nums)
 end
 local function picker(msg)
  local samples={}
  for _,key in ipairs(words(msg:sub(2))) do samples[#samples+1]=colorsByName[key] end
  if #samples==4 then note(msg,samples) end
 end
 local function nameOf(a)
  if not inWorld(a) then return end
  local c=a:GetClass()
  if not valid(c) then return end
  local n=c:GetFName():ToString():match("^BP_(.+)_C$")
  if not n then return end
  if n==colorMaps[S.map] then return n end
  local rule=hints[S.map]
  if rule and (" "..rule[2].." "):find(" "..n.." ",1,true) then return n end
 end
 -- The local character must be looking at a nearby, unoccluded puzzle.
 -- Do not use S.pawn, which can be blank during camera changes, or any
 -- other player's view or camera. Test sight and Pawn-only blockers.
 -- Cache only this world's short-lived candidate list. Refresh one class
 -- per pass instead of querying every class on every line-of-sight check.
 local function candidates(st,now)
  if not st.classes then
   st.classes=words(colorMaps[S.map] or hints[S.map][2])
   st.cache={} st.refreshAt={} st.cursor=1
  end
  if not st.nextClass or now>=st.nextClass then
   local i=st.cursor
   local cls=st.classes[i]
   st.cursor=i%#st.classes+1
   st.nextClass=now+(#st.classes==1 and .70 or .22)
   -- Direct puzzle interaction bypasses this entire staggered proximity scan.
   if now<(st.refreshAt[i] or 0) then return st.cache end
   local list=roster(st,"BP_"..cls.."_C")
   st.cache[i]=list
   st.misses[i]=#list>0 and 0 or math.min(4,(st.misses[i] or 0)+1)
   st.refreshAt[i]=now+(#list>0 and 3.2 or .68*st.misses[i])
  end
  return st.cache
 end
 local function character(st,pawn)
  if not valid(st.character) then st.character=StaticFindObject("/Script/Engine.Character") end
  return valid(st.character) and pawn:IsA(st.character)
 end
 local function nearby(pc,pawn,view,st,now)
  if not inWorld(pawn) or not inWorld(view) or view:GetAddress()~=pawn:GetAddress()
     or not pawn:IsLocallyControlled() or pawn.bIsDead==true
     or not character(st,pawn) then return end
  local lists=candidates(st,now)
  Hint.require(st)
  local populated=false
  for _,list in pairs(lists) do if #list>0 then populated=true break end end
  -- Streaming and missing puzzles should not require any camera reads.
  if not populated or not live(pawn) or not live(pc) then return end
  local sys=H.GetKismetSystemLibrary()
  if not valid(sys) then return end
  local eye=dz(pawn:K2_GetActorLocation(),26)
  local cam=pc.PlayerCameraManager
  if live(cam) and cam.GetCameraLocation then
   local actual=cam:GetCameraLocation()
   if actual and dist(eye,actual)<94 then eye=copy(actual) end
  end
  local yaw=math.rad(pc:GetControlRotation().Yaw)
  local ux,uy=math.cos(yaw),math.sin(yaw)
  local first,second
  for i,list in pairs(lists) do
   for j=#list,1,-1 do
    local a=list[j]
    if not live(a) then
     table.remove(list,j)
     st.refreshAt[i]=0
    elseif not a.bHidden then
     local pos=copy(a:K2_GetActorLocation())
     local dx,dy=pos.X-eye.X,pos.Y-eye.Y
     local d=dist(eye,pos)
     local keep=st.lastId==a:GetAddress() and st.shown~=nil
     if d<(keep and 285 or 245) and math.abs(pos.Z-eye.Z)<165 and
        dx*ux+dy*uy>=(keep and .24 or .45)*math.sqrt(dx*dx+dy*dy) then
      local face=true
      if S.map=="TopFloor" and math.abs(pos.X-4244)<=12 and math.abs(pos.Y-2055)<=12 then
       face=eye.X<pos.X-9
       pos=v(pos.X-16,pos.Y,pos.Z)
      elseif (S.map=="Floor3" or S.map=="Hotel") and math.abs(pos.X+124)<=12 and math.abs(pos.Y+1100)<=12 then
       face=eye.Y>pos.Y+5
       pos=v(pos.X,pos.Y+10,pos.Z+4)
      elseif S.map=="TheHub" then
       pos=dz(pos,26)
      end
      if face then
       local rank=d-(keep and 24 or 0)
       if not first or rank<first.rank then
        second=first first={actor=a,pos=pos,rank=rank}
       elseif not second or rank<second.rank then second={actor=a,pos=pos,rank=rank} end
      end
     end
    end
   end
  end
  -- Bound tracing even in rooms with many buttons. Never show through a wall.
  for _,candidate in ipairs({first,second}) do
   local a,pos=candidate.actor,candidate.pos
   if not Hint.current(st) or not live(pawn) or not live(a) then return end
   local ignore={a}
   local wall=sys:LineTraceSingle(pawn,eye,pos,0,false,ignore,0,queryOutput(),true,zero,zero,0.0)
   if not Hint.current(st) or not live(pawn) or not live(a) then return end
   if not wall and sys.CapsuleTraceSingleByProfile then
    wall=sys:CapsuleTraceSingleByProfile(pawn,eye,pos,1.5,2,FName("Pawn"),false,ignore,0,queryOutput(),true,zero,zero,0.0)
   end
   if not wall and Hint.current(st) and live(a) then return a end
  end
 end
 -- Reuse the existing drawing routines in a private set of UI slots.
 -- No movement, target, route or menu state is changed. Restore the
 -- original references even if UE rejects a widget during construction.
 local function paint(st,msg)
  if not Hint.current(st) then return false end
  local state=S
  local ui,labels,hud,bearing,fx,untilTick=state.overlay,state.labels,state.hud,state.bearing,state.fx,state.untilTick
  state.overlay,state.labels,state.hud,state.bearing,state.fx,state.untilTick=st.overlay,st.labels or {},nil,nil,nil,nil
  local ok=pcall(function()
   if not msg then clear() return end
   if msg:sub(1,1)=="@" then picker(msg) else badge(msg) end
   Hint.require(st)
   if valid(state.overlay) then
    state.overlay:SetRenderOpacity(1)
    state.overlay:SetRenderTranslation({X=0,Y=0})
   end
  end)
  st.overlay,st.labels=state.overlay,state.labels
  state.overlay,state.labels,state.hud,state.bearing,state.fx,state.untilTick=ui,labels,hud,bearing,fx,untilTick
  return ok and Hint.current(st)
 end
 local function mounted(st)
  if not Hint.current(st) or st.broken then return false end
  if st.parts and os.clock()>=(st.nextParts or 0) then
   st.nextParts=os.clock()+.45
   for _,piece in ipairs(st.parts) do
    if not valid(piece.o) then st.broken=true return false end
   end
  end
  local first=st.labels and st.labels[1]
  if not valid(first) then return false end
  local parent=first:GetParent()
  if not valid(parent) or not parent:IsVisible() or not first:IsVisible() then return false end
  if st.overlay then
   local ui=st.overlay
   if not valid(ui) or not ui:IsInViewport() or not ui:IsVisible() then return false end
   local tree=ui.WidgetTree
   if not valid(tree) or not valid(tree.RootWidget) or tree.RootWidget:GetAddress()~=parent:GetAddress() then return false end
   if ui.GetRenderOpacity and ui:GetRenderOpacity()<.02 then return false end
  end
  return true
 end
 local function reattach(st)
  if st.broken then return false end
  -- The message-queue widget sometimes unmounts itself a second after
  -- creation. Reuse its live tree instead of rebuilding hundreds of tiles.
  local ui=st.overlay
  if not valid(ui) or not valid(ui.WidgetTree) or not valid(ui.WidgetTree.RootWidget) then return false end
  local root=ui.WidgetTree.RootWidget
  local first=st.labels and st.labels[1]
  if not valid(first) then return false end
  local parent=first:GetParent()
  if not valid(parent) or parent:GetAddress()~=root:GetAddress() then return false end
  if not ui:IsInViewport() then ui:AddToViewport(9000) end
  if not Hint.current(st) or not valid(ui) or not valid(root) then return false end
  ui:SetVisibility(3) root:SetVisibility(3) ui:SetRenderOpacity(1)
  return mounted(st)
 end
 local function dismiss(st)
  if st and not Hint.current(st) then return end
  S.hint=nil
  if not st then return end
  if st.overlay or (st.labels and #st.labels>0) then paint(st,nil) end
  st.broken=nil
  st.overlay=nil st.labels=nil st.pillStart=nil st.parts=nil st.shown=nil st.replay=nil st.focus=nil st.pulse=nil st.lastId=nil st.seen=nil
 end
 local function resolve(st,actor,now)
  if not colorMaps[S.map] then return fixedText() end
  local id=actor:GetAddress()
  if st.colorId~=id or (st.sampleAt and (now-st.sampleAt>1.35 or now<st.sampleAt)) then
   st.colorId=id st.nextColor=nil st.candidate=nil st.color=nil st.colorAt=nil
   st.nextCars=nil st.carMiss=nil st.sampleAt=nil
  end
  if st.colorAt and now-st.colorAt>1.35 then
   st.color=nil st.candidate=nil st.colorAt=nil
  end
  if not st.nextColor or now>=st.nextColor then
   local ok,value=pcall(colors,actor)
   Hint.require(st)
   local cars=false
   if (not ok or not value) and S.map=="TopFloor" and now>=(st.nextCars or 0) then
    cars=true
    ok,value=pcall(garageCars,st)
    Hint.require(st)
    st.carMiss=value and ok and 0 or math.min(5,(st.carMiss or 0)+1)
    st.nextCars=now+.24*st.carMiss
   end
   if not ok then value=nil end
   if value then
    -- A different complete sample invalidates the old answer immediately.
    -- Require two matching scans before showing a new one.
    if value==st.candidate then st.color=value st.colorAt=now
    else st.color=nil st.colorAt=nil end
    st.candidate=value st.sampleAt=now
   else
    -- Missing data is common during replication. Keep the last confirmed
    -- sample briefly, but never confirm from two distant partial reads.
    st.candidate=st.color
   end
   st.nextColor=now+(value and st.color and (cars and .77 or .55) or .24)
  end
  return st.color
 end
 hintMenuText=function()
  if not hintsOn then return end
  local fixed=fixedText()
  if fixed then return fixed end
  if not colorMaps[S.map] then return end
  local st=S.hintState
  if not Hint.current(st) or not st.color or not st.colorAt or os.clock()-st.colorAt>1.35 then return "等待中" end
  local result={}
  for _,key in ipairs(words(st.color:sub(2))) do result[#result+1]=colorsByName[key][1] end
  return table.concat(result)
 end
 local function present(st,msg,direct,now)
  S.hint=nil
  if st.shown==msg then
   if mounted(st) then S.hint=direct and msg or nil return end
   if st.nextRestore and now<st.nextRestore then return end
   st.nextRestore=now+.28
   local ok,restored=pcall(reattach,st)
   if not Hint.current(st) then return end
   if ok and restored then
    S.hint=direct and msg or nil
    return
   end
   if st.nextPaint and now<st.nextPaint then return end
  end
  if st.shown then dismiss(st) end
  if st.nextPaint and now<st.nextPaint then return end
  st.nextPaint=now+.6
  if paint(st,msg) and st.labels and valid(st.labels[1]) then
   st.failures=nil
   -- Newly added widgets can take a frame to register as visible.
   st.shown=msg st.nextRestore=now+.14 st.pillStart=now st.replay=nil
   if mounted(st) then S.hint=direct and msg or nil end
   if msg:sub(1,1)=="@" then log("colors "..msg) end
  elseif Hint.current(st) then
   st.widgets={} st.textures={}
   st.failures=math.min((st.failures or 0)+1,5)
   st.nextPaint=now+.6*st.failures
   dismiss(st)
  end
 end
 local function refresh(pc,view,st,now)
  if not inWorld(pc) or not pc:IsLocalPlayerController() then dismiss(st) return end
  local pawn=pc.Pawn
  if live(pawn) and character(st,pawn) and (pawn.bIsDead==true or pawn.IsDead==true or pawn.HasBeenKilled==true) then dismiss(st) return end
  local target
  local sameView=live(view) and live(pawn) and view:GetAddress()==pawn:GetAddress()
  if sameView and st.lastCamera==view:GetAddress() and st.skipUntil and now<st.skipUntil then
   if st.isPuzzle then target=view end
  else
   if nameOf(view) then target=view elseif not sameView and nameOf(pawn) then target=pawn end
   st.lastCamera=sameView and view:GetAddress() or nil
   st.skipUntil=now+.68 st.isPuzzle=target~=nil
  end
  local direct=target~=nil
  if not direct then
   S.hint=nil
   if st.wasDirect then st.nextScan=nil st.focus=nil end
   st.wasDirect=false
   -- A proximity toast must not cover inventory and other cursor panels.
   -- Direct puzzle views above still work with the mouse enabled.
   if sameView and pc.bShowMouseCursor==true then
    st.nextScan=nil
    dismiss(st)
    return
   end
   -- Let possession and first-frame resources settle before any class
   -- enumeration. Direct interaction never waits for this proximity scan.
   if S.tick and S.tick<3 then return end
   if st.nextScan and now<st.nextScan then return end
   st.nextScan=now+.23
   target=nearby(pc,pawn,view,st,now)
  end
  st.wasDirect=direct
  if not Hint.current(st) then return end
  if not target then
   -- A camera handoff or a player crossing the button should not recreate
   -- hundreds of tiles. Allow one missed scan only for a fixed answer.
   if fixedText() and st.shown and st.seen and now-st.seen<.55 and inWorld(pawn) then return end
   dismiss(st) return
  end
  local msg=resolve(st,target,now)
  if not Hint.current(st) then return end
  if not msg or not live(target) then dismiss(st) return end
  local tapped=direct and st.focus~=target:GetAddress()
  local samePanel=st.shown==msg
  local id=target:GetAddress()
  present(st,msg,direct,now)
  if not Hint.current(st) then return end
  if samePanel and tapped and st.shown==msg and (not st.pulse or now-st.pulse>.65) then
   st.pillStart=now st.replay=true st.pulse=now
  end
  st.focus=direct and id or nil
  st.lastId=id st.seen=now
 end
 checkHint=function(pc,view)
  if S.cleanUp=="travel" then return end
  local st=S.hintState
  if not hintsOn or S.row or not (fixedText() or colorMaps[S.map]) then
   dismiss(st)
   if not hintsOn then S.hintState=nil end
   return
  end
  local owner=live(pc) and pc:GetAddress() or nil
  if st and (not Hint.current(st) or st.owner~=owner) then
   if Hint.current(st) then dismiss(st) end
   if S.hintState~=st then return end
   S.hintState=nil S.hint=nil st=nil
  end
  if not owner then return end
  if not st then
   st={host=S,map=S.map,worldId=S.worldId,rootId=S.rootId,owner=owner,
       types={},misses={},textures={},textureDue={},widgets={}}
   S.hintState=st
  end
  local now=os.clock()
  if st.backoff and now<st.backoff then return end
  local ok,e=pcall(refresh,pc,view,st,now)
  if not Hint.current(st) then return end
  if not ok then
   st.character=nil st.types={}
   dismiss(st) st.cache=nil st.classes=nil st.nextClass=nil st.nextScan=nil st.backoff=now+.4
   if not st.warned then st.warned=true log("hint retry "..tostring(e)) end
  end
 end
end

local function available(a)
 if not inWorld(a) or a.bHidden or not a:GetActorEnableCollision() or carried(a) then return false end
 local p=copy(a:K2_GetActorLocation())
 if Route.point(p) and math.abs(p.X)+math.abs(p.Y)+math.abs(p.Z)>1 then return true,p end
 return false
end
local items={
 MiddleFloor="KeyPiece",
 Level0="LadderPiece",Level974="DroppedItem_Toy",TheEnd="@Tape_BP",Hotel="DroppedItem_BugSpray",
 LightsOut="DroppedItem_LiDAR",Office="DroppedItem_Crowbar",OceanMap="DroppedItem_DivingHelmet",
 Level05="DroppedItem_Chainsaw",LevelDash="DroppedItem_Chainsaw_Fast",Level3999="DroppedItem_Ticket",
 Grassrooms_Expanded="DroppedItem_Knife DroppedItem_Rope",TunnelLevel="DroppedItem_Camera",
 AbandonedBase="DroppedItem_AlmondBottle",LP_LevelPlasticMariana="DroppedItem_Ball",
 L_B25="FloppyDiskPickup",L_AfterParty="Keycard_AP",
 LD_WinterPark="DroppedItem_FirePitPage_Forest DroppedItem_FirePitPage_Maze DroppedItem_FirePitPage_Farm DroppedItem_FirePitPage_GasStation DroppedItem_FirePitPage_Barn DroppedItem_FirePitPage_Lightfield DroppedItem_FirePitPage_FirePlace"
}
local function cached(cls)
 local state=S
 S.candidates=S.candidates or {}
 local a=S.candidates[cls]
 if not a or S.tick>=a.next then
  -- Expired types can cluster after following a player or using a camera.
  -- Stagger cold lookups without publishing a partial set of objectives.
  if S.findTick~=S.tick then S.findTick=S.tick S.findCount=0 end
  if S.findCount>=2 then
   S.needScan=true
   if not a then S.coldScan=true end
   return a and a.list or {}
  end
  S.findCount=S.findCount+1
  local ok,list=pcall(FindAllOf,cls)
  Route.check(state)
  if not ok then
   a=a or {list={}}
   a.next=S.tick+12
  else
   S.phase=(S.phase or 0)+1
   a={next=S.tick+110+(S.phase%9)*9,list=list or {}}
  end
  S.candidates[cls]=a
 end
 return a.list
end
-- MiddleFloor. Measured lane centres and door axes. No fixed key spawns.
local function makeGarage()
 local nodes,links,gates={},{},{}
 local function pt(x,y) return v(x,y,3114) end
 local function flat(p) return pt(p.X,p.Y) end
 local function lane(zone,...)
  local last
  for _,n in ipairs({...}) do
   local id,x,y=n[1],n[2],n[3]
   if x then
    nodes[id]=pt(x,y) nodes[id].zone=zone links[id]={}
   end
   if last then
    links[last][id]=dist(nodes[last],nodes[id])
    links[id][last]=links[last][id]
   end
   last=id
  end
 end
 lane(0,{"cabin",4379,2106},{"lift",4120,2106},{"a",3450,2106},{"b",3450,4300},{"c",3450,6239},{"d",3450,6492},{"e",3450,9110},{"f",3450,11100},{"g",3450,13000},{"h",4165,13000})
 lane(0,{"a"},{"i",1830,2106},{"j",162,2106},{"k",-208,2106},{"l",-208,4120},{"m",-208,6100},{"n",-208,7900},{"o",-208,9110},{"p",162,9110},{"q",1886,9110},{"e"})
 lane(0,{"p"},{"r",715,9700},{"s",715,11100},{"f"})
 lane(0,{"s"},{"u",715,12900},{"g"})
 lane(0,{"f"},{"inside1",2500,11200},{"inside2",2500,13000},{"g"})
 lane(0,{"j"},{"n0",162,1780})
 lane(1,{"n1",162,1430},{"n2",0,1340},{"n3",-555,1340},{"n4",-1070,1340})
 lane(0,{"p"},{"w0",162,9450})
 lane(2,{"w1",162,9790},{"w2",-274,9850},{"w3",-922,9820})
 lane(0,{"c"},{"c0",3610,6239})
 lane(3,{"c1",3960,6239},{"c2",4020,6100},{"c3",4020,5765})
 lane(0,{"d"},{"d0",3610,6492})
 lane(4,{"d1",3937,6492},{"d2",4090,6492})
 lane(0,{"h"},{"h0",4165,13455})
 lane(5,{"h1",4165,13755},{"h2",4110,13893},{"h3",3750,13893},{"h4",3455,13893})
 lane(0,{"q"},{"q0",1886,8780})
 lane(6,{"q1",1886,8440},{"q2",1830,8160},{"q3",1320,8160},{"q4",986,8160})
 lane(6,{"q3"},{"x0",1320,8025})
 lane(7,{"x1",1320,7690},{"x2",1370,7500})
 local function gate(id,x,y)
  local a,b=id.."0",id.."1"
  gates[a]={a=a,b=b,mid=pt(x,y)}
  gates[b]=gates[a]
  lane(0,{a},{b})
 end
 gate("n",162,1614) gate("w",162,9614) gate("c",3788,6239) gate("d",3788,6492)
 gate("h",4165,13614) gate("q",1886,8615) gate("x",1320,7888)
 local function room(p)
  local x,y=p.X,p.Y
  if x<290 and y<1614 then return 1 end
  if x<290 and y>9614 and y<10115 then return 2 end
  if x>3788 and y>5605 and y<6608 then return y<6360 and 3 or 4 end
  if x>3290 and y>13614 then return 5 end
  if x>806 and x<2015 and y>7888 and y<8615 then return 6 end
  if x>1110 and x<1610 and y>7160 and y<=7888 then return 7 end
  return 0
 end
 local function tasks(ts,pos)
  local key=false
  for _,t in ipairs(ts) do if t.name=="KeyPiece" then key=true end end
  if not key then
   local done=false
   for _,m in ipairs(cached("BP_KeyManager_C")) do
    if inWorld(m) and (m.HasFinished or ((m.KeysNeeded or 0)>0 and (m.CurrentKeys or 0)>=m.KeysNeeded)) then done=true end
   end
   if not done then
    for _,a in ipairs(cached("BP_KeyTurn_C")) do
     if inWorld(a) and not a.HasKey then
      local p=copy(a:K2_GetActorLocation())
      ts[#ts+1]={id=a:GetFullName(),name="KeyTurn",pos=p,d=dist(pos,p),rank=0}
     end
    end
   end
  end
  local choice,held
  for _,t in ipairs(ts) do
   if t.id==S.gKeep then held=t end
   if not choice or t.rank<choice.rank or (t.rank==choice.rank and t.d<choice.d) then choice=t end
  end
  if held and held.rank==choice.rank and (held.d<choice.d+1550 or choice.d>1850) then choice=held end
  if choice then S.gKeep=choice.id choice.rank=choice.rank-1 end
 end
 local function direct(a,b)
  if dist(a,b)<1 then return true end
  local x,y=floor(a),floor(b)
  return x and y and clearPath(x,y)
 end
 local function attach(p,zone)
  local list={}
  for k,o in pairs(nodes) do if o.zone==zone then list[#list+1]={k,dist(o,p)} end end
  table.sort(list,function(a,b)return a[2]<b[2] end)
  local abc={}
  local n=0
  for i=1,math.min(8,#list) do
   local k,d=table.unpack(list[i])
   if d<(zone==0 and 2750 or 1000) and direct(p,nodes[k]) then
    abc[k]=d n=n+1 if n==3 then break end
   end
  end
  -- No visibility to a lane means the local planner must find the way out.
  return abc
 end
 local function finish(t)
  local q=flat(t.pos)
  local x,y=q.X,q.Y
  local r=room(q)
  if r==1 then
   if x< -1150 then x=-1090 y=math.max(1220,y)
   elseif x< -400 and x> -490 and y>1440 then x=-362 y=1452 else y=y<1300 and y+83 or y-80 end
  elseif r==2 then y=y<9820 and y+80 or y-80
  elseif r==3 then
   if y<5700 then y=5754 elseif x<4000 then x=x+86 else x=x-90 end
  elseif r==4 then y=6492
  elseif r==5 then
   if x<3400 then x=x+86 elseif y>14015 then y=y-80 elseif x>4200 then x=x-84 else y=y+82 end
  elseif r==6 then
   if x<890 then x=x+85 elseif x>1940 then x=x-85 elseif y<8010 then y=y+85 else y=y-85 end
  end
  return pt(x,y),r
 end
 local function solve(p,t)
  local start=room(p)
  local goal,zone=finish(t)
  local out={copy(p)}
  if p.X>4288 and p.Y>1955 and p.Y<2260 then out[#out+1]=nodes.cabin out[#out+1]=nodes.lift end
  if start==zone and direct(out[1],goal) then return {out[1],goal},{} end
  local costs=attach(out[#out],start)
  local tails=attach(goal,zone)
  if not next(tails) and zone~=0 and t.name=="KeyPiece" then
   -- A neighbouring locker can cover the nominal standing point.
   -- Try a small lateral adjustment, still in reach of the same key.
   for _,r in ipairs({38,66}) do
    for i=0,7 do
     local a=i*math.pi/4
     local p=pt(goal.X+r*math.cos(a),goal.Y+r*math.sin(a))
     if room(p)==zone and dist(p,flat(t.pos))<=123 then
      local test=attach(p,zone)
      if next(test) then goal=p tails=test break end
     end
    end
    if next(tails) then break end
   end
  end
  local closed,from={},{}
  local across=(zone==5 or start==5) and not direct(nodes.f,nodes.g)
  local edge,best=nil,math.huge
  while true do
   local k,d=nil,best
   for i,s in pairs(costs) do if not closed[i] and s<d then d=s k=i end end
   if not k then break end
   closed[k]=true
   if tails[k] and d+tails[k]<best then edge=k best=d+tails[k] end
   for i,s in pairs(links[k]) do
    local blocked=across and ((k=="f" and i=="g") or (k=="g" and i=="f"))
    if not blocked and (not costs[i] or costs[i]>d+s) then costs[i]=d+s from[i]=k end
   end
  end
  if not edge then return end
  local path={}
  while edge do table.insert(path,1,edge) edge=from[edge] end
  local doors={}
  for i,k in ipairs(path) do
   local q=nodes[k]
   local g=gates[k]
   local entering=g and gates[path[i+1]]==g
   if entering then doors[#doors+1]=g end
   local past=entering and #out==1 and dist(flat(p),g.mid)<dist(q,g.mid) and dist(flat(p),q)<dist(q,g.mid)
   if not past and dist(out[#out],q)>3 then out[#out+1]=q end
  end
  if dist(out[#out],goal)>3 then out[#out+1]=goal end
  return out,doors
 end
local function candidate(p,t)
  if t.name~="KeyPiece" and t.name~="ExitZone" and t.name~="KeyTurn" then return end
  if math.abs(p.Z-3114)>76 then return end
  local path,doors=solve(p,t)
  if not path then return end
  -- Check that the stand-off beside a key really reaches the key, not
  -- the other side of the wall of an adjacent room.
  local last=floor(path[#path])
  if not last or dist(last,flat(t.pos))>130 then return end
  local focus=v(t.pos.X,t.pos.Y,last.Z)
  local reachable=contact(last,focus)
  if not reachable and t.name=="KeyPiece" and room(last)==room(focus) then
   local endpt=dz(t.pos,24)
   local h=hit(dz(last,148),endpt,false,interactionIgnore(t))
   -- Some keys sit inside a locker. A visible front just short of its
   -- pivot is the interaction surface, only within the same mapped room.
   reachable=not h or dist(h,endpt)<6 or
    (room(last)>0 and dist(h,endpt)<=39 and dist(last,focus)<=125 and dist(dz(last,148),h)>42)
  end
  if not reachable then
   -- An enclosed pickup can be in a cabinet. Route only to its verified
   -- room entrance until the player can see the interaction from inside.
   if not doors or #doors==0 or room(last)==0 then return end
   local entry=nodes[doors[#doors].b]
   if room(entry)~=room(last) then return end
   local k
   for i,q in ipairs(path) do if q==entry then k=i end end
   if not k then return end
   while #path>k do table.remove(path) end
   path.entry=true
  else
   path[#path]=last
   if t.name=="KeyPiece" and room(last)>0 then path.pickup=last end
  end
  return path,doors
 end
 local function gateHint(p)
  S.doorGuide=nil S.gClosed=nil
  local closest=1050
  for _,g in ipairs(S.gDoors or {}) do
   local d=dist(p,g.mid)
   if d<closest then
    local w=hit(dz(nodes[g.a],91),dz(nodes[g.b],91))
    -- A rotating door uncovers its centre ray before the body fits.
    -- Wait for the complete doorway sweep before detouring or resuming.
    local a,b=floor(nodes[g.a]),floor(nodes[g.b])
    local moving=a and b and not clearPath(a,b)
    if (w and dist(flat(w),g.mid)<105) or moving then
     S.gClosed=g.mid closest=d
    end
   end
  end
  if closest<305 then S.doorGuide=S.gClosed end
 end
 return {tasks=tasks,candidate=candidate,gateHint=gateHint}
end
local garage=makeGarage()
-- scan() passes the pawn centre. Destinations for the walker are feet.
local function addSeaKingdom(pos,add)
 local function target(p,name,id,bearingOnly)
  add({pos=p,name=name,id=id,rank=0,d=dist(pos,p),bearingOnly=bearingOnly})
 end
 local function first(cls)
  for _,a in ipairs(cached(cls)) do
   if inWorld(a) then return a end
  end
 end
 if S.map=="AnimatedKingdom" then
  if pos.X> -3055 then
   local ride=first("BP_RollerCoaster_C")
   local p=ride and ride:K2_GetActorLocation() or v(485,-492,31)
   target(v(p.X,p.Y+140,0),"RollerCoaster","akRide")
   return
  end
  local manager=first("BP_PushableManager_C")
  local door=first("BP_ToothDoor_C")
  local open=door and door.IsClosed==false
  local left=0
  if not open then
   -- Each block's origin is at its base. A stable face towards the
   -- central aisle avoids steering through the block or its back wall.
   local function approach(p)
    local side=p.Y>0 and -1 or 1
    local across=p.X< -4620 and 1 or -1
    for _,dir in ipairs({{0,side},{across,0},{-across,0},{0,-side}}) do
     local dx,dy=dir[1],dir[2]
     local q=floor(v(p.X+dx*120,p.Y+dy*120,0))
     if q and math.abs(q.Z)<24 and clearPath(q,v(q.X+dx*22,q.Y+dy*22,q.Z)) then return q end
    end
   end
   local function block(kind,pad)
    if manager and manager["Has"..kind]==true then return end
    local a=first(kind.."Pushable_C")
    if not a then left=left+1 return end
    local p=a:K2_GetActorLocation()
    if not manager and (p.X-pad)^2+(p.Y+92)^2<50^2 then return end
    left=left+1
    if not a.bHidden then
     local q=approach(p)
     if q then
      local shape=({Star="星形",Square="方形",Circle="圆形",All="组合"})[kind]
      add({pos=q,name="Pushable",title=shape.."推块",id="ak"..kind,rank=0,d=dist(pos,q)})
     end
    end
   end
   block("Star",-5641)
   block("Square",-5027)
   block("Circle",-4411)
   block("All",-3796)
  end
  if left==0 then
   target(v(open and -2980 or -3200,37,0),"ToothDoor",open and "akThrough" or "akDoor")
  end
  return
 end
 if S.map~="OceanMap" then return end
 local x,y,z=pos.X,pos.Y,pos.Z-(S.height or 88)
 local pier=v(-8737,-50301,-16)
 -- Never send the walking planner across water, down the cage or to
 -- the exit on the seabed. The caller filters non-character pawns.
 if not S.isCharacter then
  target(pier,"Lighthouse","seaPier",true)
 elseif pos.Z< -400 then
  target(v(-3730,-54245,-7870),"Ocean_Exit","seaExit",true)
 elseif dist(pos,pier)<2400 then
  local helmet
  for _,a in ipairs(cached("BP_DroppedItem_DivingHelmet_C")) do
   local availableHere,p=available(a)
   if availableHere then
    if dist(p,pier)<2500 and (not helmet or dist(pos,p)<dist(pos,helmet)) then helmet=p end
   end
  end
  if S.pawn.HasDivingHelmet==true or not helmet and dist(pos,pier)<210 then
   target(v(-8910,-50386,228),"Cage","seaCage",true)
  else target(helmet or pier,"DroppedItem_DivingHelmet","seaHelmet",true) end
 elseif y< -240 or x< -2450 or x>1500 then
  target(pier,"Lighthouse","seaPier",true)
 elseif z>180 and y<1515 then
  target(v(-947,1438,261),"Door","seaUpperDoor")
  -- Use the level landing until our capsule is inside the stair corridor.
  -- The previous hand-off could run the descending sweep ten cm too early
  -- on the second spawn, then lose the line at the first tread.
 elseif z>175 and (x< -1254 or y<1706) then
  target(v(-1190,1743,262),"SeaStairs","seaStairHead")
 elseif y>1665 and x< -892 then
  target(v(-854,1743,37),"SeaStairs","seaTurn")
 elseif y>1588 or z>90 then
  target(v(-854,1515,-38),"SeaStairs","seaLanding")
 elseif y>1415 then
  target(v(-956,1302,-38),"RowBoat","seaDoor")
 elseif y>918 and x> -1190 and x< -503 then
  target(v(-956,835,-38),"RowBoat","seaRoom")
 elseif y>553 and x> -1190 and x< -503 then
  target(v(-913,475,-38),"RowBoat","seaSteps")
 elseif y>393 and x> -1110 and x< -503 then
  target(v(-913,350,41),"RowBoat","seaWindow")
 elseif y>300 and x> -1110 and x< -503 then
  target(v(-955,220,-62),"RowBoat","seaDock",true)
 else
  local boat
  for _,a in ipairs(cached("BP_RowBoat_C")) do
   if inWorld(a) and not a.bHidden then
    local p=copy(a:K2_GetActorLocation())
    if p.Y> -480 and p.Y<900 and (not boat or dist(pos,p)<dist(pos,boat)) then boat=p end
   end
  end
  target(boat or v(-955,-50,-76),"RowBoat","seaBoat",true)
 end
end
local function seaStairs(foot,dest,id)
 if id~="seaTurn" and id~="seaLanding" and id~="seaSteps" and id~="seaWindow" and id~="seaRoom" then return end
 local path={foot}
 local function node(x,y,z)
  local g=floor(v(x,y,z))
  if g and dist(path[#path],g)>4 then path[#path+1]=g end
 end
 if id=="seaRoom" then
  if foot.Y>1330 then node(-956,1308,-38) end
  if foot.Y>1260 then node(-956,1226,-38) end
 elseif id=="seaSteps" then
  for _,q in ipairs({{-819,739},{-819,600},{-839,500}}) do
   if foot.Y>q[2]+5 then node(q[1],q[2],-38) end
  end
 elseif id=="seaWindow" then
  if foot.Y>488 then node(-913,475,-38) end
  for _,q in ipairs({{445,-17},{424,-1},{398,13},{377,27},{350,41}}) do
   if foot.Y>q[1]+4 then node(-913,q[1],q[2]) end
  end
 elseif id=="seaTurn" then
  if foot.X< -1220 and math.abs(foot.Y-1743)>12 then node(-1220,1743,261) end
  for x=-1210,-910,25 do
   if x>foot.X+4 then node(x,1743,261-(x+1210)*.74) end
  end
  if foot.X< -882 then node(-880,1743,37) end
 else
  if foot.Y>1702 then node(-854,1697,37) end
  for y=1675,1525,-25 do
   if y<foot.Y-4 then node(-854,y,math.max(-38,37-(1675-y)*.70)) end
  end
 end
 node(dest.X,dest.Y,dest.Z)
 if #path>1 then return path end
end

-- Centre points measured along the entrance-to-door corridor. The stock
-- navigation mesh is for a narrower body and clips the inside of turns.
-- Revalidate the whole corridor in the current world before drawing.
local boilerRoute
do
 local points={}
 for x,y in ("-14318 687;-14269 475;-14197 403;-13509 247;-13473 139;-13528 -1577;-13566 -1615;-13946 -1672;-14250 -1824;-14535 -2278;-14535 -2314;-14193 -2660;-14193 -2736;-14256.3 -3156.3;-15333 -3534;-15428 -3667;-15485 -3800;-15557 -3836;-16872 -3971;-16948 -3990;-17575 -4940;-17993 -5225;-18012 -6498;-17841 -6973;-17841 -7106;-18012 -7657;-18012 -7729;-17537 -7928.4;-17321.7 -7999;-17214 -8056;-17176 -8094;-17176 -8508;-17084 -9060;-16808 -9290;-16624 -9658;-16624 -10486;-15796 -10486;-15612 -10118;-15520 -10118;-15474 -10440;-15474 -10716;-15152 -10992;-14554 -10992;-14416 -10624;-14416 -9750;-14370 -9612;-14140 -9842;-14022 -10241;-13091 -10431;-13019 -10539;-12920 -11039;-12848 -11075;-12560 -11075;-12524 -11039;-12388 -9823;-11388.6 -9680.5;-10999.4 -9563.3;-10038 -9179;-8248 -9006;-7374 -9006;-6822 -8776;-6316 -8684;-6270 -8546;-6270 -8454;-6500 -8316;-6960 -8316;-7052 -8224;-7052 -8040;-7006 -7994;-6316 -7856;-6132 -7488;-5764 -7166;-5396 -7166;-4844 -7304;-4430 -7764;-3952 -7923;-3914 -7942;-3800 -9158;-3548 -9266;-3368 -9302;-3332 -9338;-4009 -10298;-4094 -11140"):gmatch("([%-%.0-9]+) ([%-%.0-9]+)") do
  points[#points+1]=v(tonumber(x),tonumber(y),20)
 end
 -- The mid-level respawn is on the far side of the wall by the moths.
 -- This measured approach joins the same last corridor as the entrance.
 local respawn={}
 for x,y in ("-13678 -9363;-13984 -9139;-14089.7 -8161.3;-13376 -7334;-11951 -7334;-11647 -8493;-11385 -8605;-10122.5 -7554.8;-9994 -7448;-9804 -7030;-9328.8 -7033.2;-9253 -8740;-8531 -8968;-8284 -9006"):gmatch("([%-%.0-9]+) ([%-%.0-9]+)") do
  respawn[#respawn+1]=v(tonumber(x),tonumber(y),20)
 end
 local joint
 for i,q in ipairs(points) do if q.X==-8248 and q.Y==-9006 then joint=i break end end
 if joint then for i=joint,#points do respawn[#respawn+1]=points[i] end end
 local roads={points,respawn}
 boilerRoute=function(foot,dest)
  local candidates={}
  for branch,road in ipairs(roads) do
   local limit=branch==1 and #road or 15
   for i=2,math.min(limit,#road) do
    local q=nearSegment(foot,road[i-1],road[i])
    local d=dist(q,foot)
    if d<825 then candidates[#candidates+1]={q=q,d=d,i=i,branch=branch} end
   end
  end
  table.sort(candidates,function(a,b)
   if a.d~=b.d then return a.d<b.d end
   if a.branch~=b.branch then return a.branch<b.branch end
   return a.i>b.i
  end)
  for _,c in ipairs(candidates) do
   local points=roads[c.branch]
   local g=floor(c.q)
   if g and walkable(foot,g) then
    local path={foot}
    local start=c.i
    for i=math.min(#points,c.i+5),c.i,-1 do
     if dist(foot,points[i])<1400 and walkable(foot,points[i]) then start=i g=nil break end
    end
    if g and dist(foot,g)>1 then path[#path+1]=g end
    for i=start,#points do
     if dist(path[#path],points[i])>1 then path[#path+1]=points[i] end
    end
    if dist(path[#path],dest)>1 then path[#path+1]=dest end
    return path
   end
  end
 end
end

local function specialTargets(pos,targets)
 local function add(t) targets[#targets+1]=t end
 local function target(p,name,id)
  add({pos=p,id=id,name=name,rank=0,d=dist(p,pos)})
 end
 if S.map=="BoilerRoom" or S.map=="LightsOut" then
  local near,p=S.hazard and 1500 or 1150,nil
  for _,e in ipairs(cached(S.map=="BoilerRoom" and "BP_Moth_C" or "BP_Wretch_C")) do
   if inWorld(e) and not e.bHidden then
    local q=copy(e:K2_GetActorLocation())
    local d=dist(q,pos)
    if d<near and math.abs(q.Z-pos.Z)<200 then near,p=d,q end
   end
  end
  S.hazard=p
 end
 if S.map=="BoilerRoom" then
  local door=v(-4063,-11210,20)
  if pos.Y< -11348 and math.abs(pos.X+4094)<500 or dist(pos,door)<400 and walkable(door,v(-4063,-11460,20)) then
   target(v(-4066,-11700,20),"ExitZone","boilerExit")
  else target(door,"BoilerDoor","boilerDoor") end
 elseif S.map=="LightsOut" then
  local p,i=project(v(pos.X,pos.Y,0))
  -- Inside a trigger the visibility ray can start blocked. Never
  -- substitute an earlier milestone just because projection failed.
  if not i and not S.progress then
   local best=math.huge
   for j=2,#lights do
    local d=dist(pos,nearSegment(pos,lights[j-1],lights[j]))
    if d<best then i=j best=d end
   end
  end
  if i then S.progress=math.max(S.progress or 1,i) end
  local index=S.progress or 1
  local near=56
  for _,j in ipairs({21,24,28,33,36,39,43,46,50,53}) do
   if index<=j then
    if dist(pos,lights[j])>265 then near=j break end
    S.progress=j+1
   end
  end
  if near==56 and (pos.X>14920 or pos.X>14400 and walkable(lights[56],lights[57])) then near=58 end
  target(lights[math.min(near,57)],near==21 and "LiDAR" or near==56 and "DarkDoor" or "ExitZoneLightsOut","dark"..near)
 elseif (S.map=="AnimatedKingdom" or S.map=="OceanMap") and addSeaKingdom then addSeaKingdom(pos,add)
 else return false end
 return true
end

-- Cache string parsing only. Actor availability is scoped to the current
-- world and still rechecked when a streamed exit appears.
Route.exitInfo={}
Route.exitTypes={}
for _,path in ipairs(exits) do
 local folder,name=path:match("^(.*)/([^/]+)$")
 local cls="BP_"..name
 local ref="/Game/"..folder.."/"..cls.."."..cls.."_C"
 Route.exitInfo[path]={name=name,cls=cls,ref=ref,rank=path:find("Checkpoint") and 3 or (path:find("Game/") and 2 or 1)}
 Route.exitTypes[ref]=cls.."_C"
end
function Route.classKnown(ref)
 local state=S
 local cls=Route.exitTypes[ref]
 -- A failed full-path lookup walks the object array on this UE4SS build.
 -- Probe generic exits by short name first. Always resolve the exact path
 -- for positive matches, map-specific stages and streaming portals.
 if cls then
  local ok,list=pcall(FindAllOf,cls)
  Route.check(state)
  if ok and (not list or (type(list)=="table" and not next(list))) then return false end
 end
 local found=valid(StaticFindObject(ref)) or false
 Route.check(state)
 return found
end
local function scan(pos)
 local state=S
 if not Route.point(pos) then return end
 S.needScan=nil S.coldScan=nil
 local targets={}
 S.checked=false
 local seen={}
 local function find(path,priority)
  local info=Route.exitInfo[path]
  local folder,name,cls,ref
  if info then
   name,cls,ref=info.name,info.cls,info.ref
  else
   folder,name=path:match("^(.*)/([^/]+)$")
   cls="BP_"..name
   ref="/Game/"..folder.."/"..cls.."."..cls.."_C"
  end
  S.known=S.known or {}
  if S.known[ref]==nil then
   if S.checked then return end
   -- Finish cold high-priority item types before admitting another exit.
   if S.findTick==S.tick and S.findCount>=2 then S.checked=true return end
   S.checked=true S.known[ref]=Route.classKnown(ref)
   if priority==4 and not S.known[ref] then
    S.missingStages=S.missingStages or {}
    S.missingStages[#S.missingStages+1]=ref
   end
  end
  if not S.known[ref] then return end
  local portal=S.map=="L_B25" and path=="B25/KOKO/KOKOPortal"
  if portal and Route.scanKoko(ref,priority,pos,targets,seen) then return end
  for _,a in ipairs(cached(cls.."_C")) do
   if inWorld(a) and (not portal or Route.enabledPortal(a)) and not carried(a) then
    local id=a:GetFullName()
    if not seen[id] then
     seen[id]=true
     local loc=copy(a:K2_GetActorLocation())
     local rank=priority
     if S.map=="TopFloor" and name=="ColorPicker" then rank=0 loc=v(4110,2000,4824)
     elseif S.map=="LightsOut" and name=="ExitZoneLightsOut" then rank=0
     elseif S.map=="BoilerRoom" and name=="ExitZone" then
      if loc.Z< -500 then rank=10 else loc=v(-4106,-11664,22) rank=0 end
     elseif S.map=="Floor3" and name=="PadLock" then rank=0
     elseif S.map=="Hotel" and name=="Elevator_Hotel" then rank=0 end
     if not (S.map=="GarageLevel2" and name=="Utility_Elevator" and loc.X==0 and loc.Y==0 and loc.Z==0) then
      targets[#targets+1]={pos=loc,id=id,name=name,rank=rank,d=dist(pos,loc)}
     end
    end
   end
  end
 end
 if not specialTargets(pos,targets) then
 for _,name in ipairs(words(items[S.map] or "")) do
  local cls=name:sub(1,1)=="@" and name:sub(2).."_C" or "BP_"..name.."_C"
  for _,a in ipairs(cached(cls)) do
   local availableHere,p=available(a)
   if availableHere then
    local id=a:GetFullName()
    local title=name:gsub("DroppedItem_FirePitPage_","Plush_")
    seen[id]=true
    targets[#targets+1]={id=id,name=title,actor=a,scanClass=cls,pos=p,d=dist(pos,p),rank=-1}
   end
  end
 end

 if garage and S.map=="MiddleFloor" then garage.tasks(targets,pos) end
 if S.map=="Level0" then find("Maps/Level0/Level0Exit",1) end
 for _,path in ipairs(words(stages[S.map] or "")) do
  if not path:find("LadderPiece") and not path:find("DroppedItem_") then find(path,4) end
 end
 
 for _,path in ipairs(exits) do find(path,Route.exitInfo[path].rank) end
 end
 Route.check(state)
 S.loading=S.checked or S.needScan
 if S.coldScan then return end
 for i=#targets,1,-1 do
  if not Route.point(targets[i].pos) then table.remove(targets,i) end
 end
 table.sort(targets,function(a,b)
  if a.rank~=b.rank then return a.rank<b.rank end
  if a.d==b.d then return a.id<b.id end
  return a.d<b.d
 end)
 -- Keep a peer-ranked goal through small distance reversals.
 if not S.selected and not S.friend and targets[1] and S.dest then
  for i,t in ipairs(targets) do
   if t.id==S.dest and t.rank==targets[1].rank and
      (t.d<=targets[1].d*1.14+165 or (t.actor and t.rank==-1 and
        (S.route or S.job or S.preview) and targets[1].d>115)) then
    if i>1 then table.remove(targets,i) table.insert(targets,1,t) end
    break
   end
  end
 end
 local previous=S.targets[S.choice]
 if previous and previous.scanClass and not seen[previous.id] then
  local item=S.candidates[previous.scanClass]
  if item then item.next=math.min(item.next,S.tick+4) end
 end
 S.targets=targets S.choice=1
 if S.selected then for i,t in ipairs(targets) do if t.id==S.selected then S.choice=i break end end end
 local sig=""
 for i,t in ipairs(targets) do if i<12 then sig=sig.." "..t.name end end
 if S.sig~=sig then log("targets "..#targets..sig) S.sig=sig end
end
local navigate
-- Only edit a confirmed tail through a walkable link. Reuse the rest of the
-- corridor, including its cursor, when the remote player keeps running.
local function updateTail(path,dest)
 if #path<2 or path.entry or path.pickup then return false end
 local n=#path
 local prev=path[n-1]
 if dist(prev,dest)<360 and dist(prev,dest)>8 and walkable(prev,dest) then
  path[n]=dest
 elseif (path.extensions or 0)<8 and dist(path[n],dest)<310 and walkable(path[n],dest) then
  path[n+1]=dest path.extensions=(path.extensions or 0)+1
 else return false end
 path.tail=nil S.drawFrom=nil S.lastGoal=copy(dest)
 return true
end
local function follow(foot)
 if not S.friend then return false end
 local now=os.clock()
 local i=S.teamIndex and S.teamIndex[S.friend]
 local pawn=i and S.ignored and S.ignored[i]
 local pos
 if inWorld(pawn) and pawn.bIsDead~=true then
  local state=S
  local ok,p=pcall(function()return copy(pawn:K2_GetActorLocation())end)
  Route.check(state)
  if ok and Route.point(p) and inWorld(pawn) then pos=p end
 end
 if not pos then
  if not S.missingAt then S.missingAt=now log("team signal interrupted") end
  if S.rostered and S.rostered[S.friend] then S.absentAt=nil
  else S.absentAt=S.absentAt or now end
  -- Only snapshots of coordinates survive a lost actor, never a UObject.
  if S.mate and now-S.missingAt<=1.1 then
   if not foot then return true end
   if S.route then draw(S.route,foot) elseif S.preview then draw(S.preview,foot) end
  elseif S.mate or S.dest or S.live or S.job then
   S.mate=nil stopPlan() hide(0)
  end
  if S.absentAt and now-S.absentAt>=8 then
   S.friend=nil S.mate=nil S.absentAt=nil S.missingAt=nil
   stopPlan() hide(0) S.refresh=true log("team left roster")
  end
  return true
 end
 if S.missingAt then log("team signal restored") end
 S.missingAt=nil S.absentAt=nil
 local id="friend:"..S.friend
 local jump=S.mate and dist(pos,S.mate.pos)>1600
 local pl={id=S.friend,name="队友",pos=pos,index=i}
 S.mate=pl
 local dest,state=runnerFloor(pos,true,pawn)
 if not foot then return true end
 if not dest then
  if state=="hold" and not jump and S.dest==id then
   if S.route then draw(S.route,foot) elseif S.preview then draw(S.preview,foot) end
  elseif S.dest or S.live or S.job then stopPlan() hide(0) end
  return true
 end
 if state=="reset" then jump=true end
 if dist(foot,dest)<136 and contact(foot,dest) then
  if S.dest or S.live or S.job then stopPlan() hide(0) end
  return true
 end
 if S.dest~=id or jump or not S.lastGoal then
  stopPlan() hide(0) S.dest=id S.lastGoal=copy(dest) S.repathAt=now+.45
 else
  local moved=dist(S.lastGoal,dest)
  local due=now>=(S.repathAt or 0)
  -- Finish in-flight validation even if the remote player moves several
  -- metres. A short-lived preview is re-traced from the current local feet.
  if S.route and S.drawPath~=S.route and moved>150 and due then
   -- Validation may outlast several position updates. Commit the checked
   -- corridor once before scheduling a fresh end point. Otherwise a runner
   -- can starve the renderer forever on a long or winding section.
   S.repathAt=now+.30
  elseif S.route and moved>85 and not S.blocked and due and updateTail(S.route,dest) then
   S.repathAt=now+.22
  elseif moved>150 and due and (not S.job or (moved>1050 and now-(S.jobSince or now)>2.4)) then
   local safe=S.live and not S.blocked and (S.route or S.safe)
   if safe and (dist(foot,safe[#safe])<105 or dist(safe[#safe],dest)>dist(foot,dest)+120) then safe=nil end
   stopPlan() S.dest=id S.lastGoal=copy(dest) S.repathAt=now+.68
   if safe then S.preview=safe S.previewUntil=S.tick+22 end
  elseif not S.route and not S.job and not S.nextTry then
   S.lastGoal=copy(dest)
  end
 end
 navigate(foot,dest,pl)
 return true
end
-- Verify even the *far* branch before sending anyone into a junction.
-- Limit probes per frame, retain authored door interactions, and discard
-- partial or projected navmesh endpoints which cannot be walked to.
local function checkRoute(path,doors)
 local state=S
 local edge,k,prev=2,1,path[1]
 local bypass,attempts=nil,0
 local function isGate(q)
  for _,g in ipairs(doors or {}) do
   if dist(q,g.mid)<135 then return true end
  end
  return false
 end
 return function()
  Route.check(state)
  if bypass then
   local done,part=bypass()
   if not done then return false end
   bypass=nil
   if not part or #part<2 then return true end
   for j=#part,1,-1 do table.insert(path,edge,part[j]) end
   k=1 prev=path[edge-1]
   return false
  end
  local deadline=os.clock()+(S.friend and .00085 or .0011)
  for iteration=1,(S.friend and 6 or 12) do
   if edge>#path then return true,path end
   if iteration>1 and os.clock()>=deadline then return false end
   local a,b=path[edge-1],path[edge]
   local steps=math.max(1,math.ceil(dist(a,b)/(Route.inCave() and 36 or S.map=="GarageLevel2" and 62 or 84)))
   local q=lerp(a,b,k/steps)
   local g=floor(q)
   if not g or not walkable(prev,g) then
    if not isGate(q) and not isGate(prev) then
     -- Stay on the verified door sequence. A parked obstacle in a
     -- lane must not send the full-map search through a closed door.
     if not doors or #doors==0 or attempts>=2 or steps<7 then return true end
     local left=floor(lerp(a,b,math.max(0,k-4)/steps))
     local right=floor(lerp(a,b,math.min(steps,k+7)/steps))
     if not left or not right or dist(left,right)<90 then return true end
     attempts=attempts+1
     bypass=search(left,right,true)
     return false
    end
   end
   prev=g or q
   k=k+1
   if k>steps then edge=edge+1 k=1 end
  end
  return false
 end
end

-- A blocked leg of an otherwise good route only needs a short detour.
-- Keep the following waypoints, including the approach to the next door.
local function repairPoint(path,bad)
 if not bad or not bad.edge then return end
 local i=bad.edge
 local remaining=200
 local a=bad.point
 for j=i,#path do
  local b=path[j]
  local d=dist(a,b)
  if d>=remaining or j==#path then
   local p=floor(lerp(a,b,math.min(1,remaining/math.max(1,d))))
   if p and dist(bad.point,p)>88 then
    return {point=p,path=path,first=j}
   end
   return
  end
  remaining=remaining-d a=b
 end
end
local function keepPrefix(foot)
 if S.live and S.safe and dist(foot,S.safe[#S.safe])>=145 then
  S.preview=S.safe
  S.previewUntil=S.tick+16
 else
  S.preview=nil
 end
end
local function showPreview(foot)
 local path=S.preview
 if path and (not S.previewUntil or S.tick<=S.previewUntil) and dist(foot,path[#path])>=(S.map=="OceanMap" and 18 or 52) then
  if draw(path,foot) then return true end
  if S.live then keepPrefix(foot) return true end
 end
 S.preview=nil S.previewUntil=nil
 hide(0)
 return false
end
local function beginSearch(foot,dest,fix)
 if not S.history then S.history={copy(foot)} end
 S.plannedFrom=copy(foot) S.repair=fix
 S.jobSince=os.clock()
 S.gridAim=nil S.checkPath=nil
 if not fix and not S.friend then S.gridAim={start=copy(dest),point=copy(dest)} end
 S.job=search(foot,fix and fix.point or S.gridAim and S.gridAim.point or dest,fix~=nil)
 S.nextTry=nil S.retryFrom=nil S.route=nil
end
-- Inlined into ETBGuide by nav_patch.py. Keep the regular and recovery
-- queries identical, including authored stairs and garage door handling.
function Route.candidate(foot,goal,t,dest,garageMap,wide,probe)
 local path,direct,doors
 if S.map=="OceanMap" and not S.friend and wide then path=seaStairs(foot,dest,t.id) end
 if S.lowerStair and not S.friend and wide and S.map=="GarageLevel2" and t.name=="Utility_Elevator" then
  local stairs={v(1480,7570,3122),v(1720,7570,3122),v(1720,7443,3122),v(1720,7034,2917),
   v(1720,6900,2917),v(1910,6900,2917),v(1910,7010,2917),v(1910,7396,2745),dest}
  local index
  for i=#stairs,1,-1 do
   local g=floor(stairs[i])
   if g and math.abs(g.Z-foot.Z)<40 and walkable(foot,g) then index=i break end
  end
  if index then
   path={foot}
   for j=index,#stairs do if dist(path[#path],stairs[j])>3 then path[#path+1]=stairs[j] end end
  end
 end
 if wide and garageMap then
  path,doors=garage.candidate(foot,t)
 end
 if not path and dist(foot,dest)<(S.friend and 610 or 1250) and walkable(foot,dest) then
  path={foot,dest} direct=true
 end
 if not path and wide then
  if S.map=="LightsOut" and not S.friend then path=lightRoute(foot,goal) end
  if S.map=="BoilerRoom" and t.id=="boilerDoor" then path=boilerRoute(foot,dest) end
  if not path and (not S.friend or os.clock()>=(S.nextMesh or 0)) then
   if S.friend then S.nextMesh=os.clock()+.65 end
   local aim=dest
   if probe and dist(goal,dest)>25 then
    if probe.usePivot then aim=goal end
    probe.usePivot=not probe.usePivot
   end
   path=navPath(foot,aim)
  end
  if not path and not probe and dist(goal,dest)>25 then path=navPath(foot,goal) end
  if path then
   local last=path[#path]
   if dist(last,dest)>12 then
    if dist(last,dest)<265 and walkable(last,dest) then path[#path+1]=dest
    elseif dist(last,dest)>98 or not contact(last,dest) then path=nil end
   end
  end
 end
 return path,direct,doors
end

-- Streaming can finish long after the first scan. Use a deadline instead
-- of a modulo window. With no targets, alternate local stage misses and the
-- normal rotation. Both share one lookup per 30 planning ticks.
function Route.recheckClass()
 if not S.known or S.loading or S.tick<(S.classDue or 0) then return end
 -- A loaded exit class may not have an instance during the first scan.
 -- Rotate cheap probes on normal scan ticks, without repeatedly walking
 -- the object array for an unavailable map-specific stage.
 S.classDue=S.tick+5
 local k
 if #S.targets==0 and S.missingStages and S.tick>=(S.stageDue or 0) then
  S.stageDue=S.tick+30
  S.stageIndex=(S.stageIndex or 0)%#S.missingStages+1
  local ref=S.missingStages[S.stageIndex]
  if not S.known[ref] then k=ref end
 end
 if not k then
  k=next(S.known,S.lastCheck) or next(S.known)
  S.lastCheck=k
 end
 if k and not S.known[k] then
  S.known[k]=Route.classKnown(k)
 end
end

function Route.enabledPortal(a)
 return a.bEnablePortal==true and a.bHidden==false and a:GetActorEnableCollision() and not valid(a:GetOwner())
end

-- UE4SS can report the portal's streaming package instead of the persistent
-- world. Only accept actors enumerated for the current world and exact class.
-- Keep only names and coordinates across scans, never a streamed actor.
function Route.scanKoko(ref,priority,pos,targets,seen)
 local state,epoch=S,Gate.epoch
 local function current()
  return state==S and epoch==Gate.epoch and not Gate.busy() and not state.cleanUp and
     state.worldId==Gate.world and state.rootId==Gate.level
 end
 local function query()
  local cls=StaticFindObject(ref)
  if not current() or not valid(cls) or cls:GetFName():ToString()~="BP_KOKOPortal_C" then return end
  local gp=H.GetGameplayStatics()
  local rows,points={},{}
  if not current() or not valid(gp) or not valid(state.world) then return end
  gp:GetAllActorsOfClass(state.world,cls,rows)
  local function collect(row)
   local ok,obj=pcall(function() return row:get() end)
   local a=ok and obj or row
   if current() and alive(a) and a:GetClass():GetAddress()==cls:GetAddress() and valid(a:GetWorld()) and
      Route.enabledPortal(a) and not carried(a) then
    local p=copy(a:K2_GetActorLocation())
    if current() and Route.point(p) then points[a:GetFullName()]=p end
   end
  end
  for _,row in ipairs(rows) do
   if not current() then return end
   pcall(collect,row)
  end
  return points
 end
 if not current() then return true end
 S.candidates=S.candidates or {}
 local entry=S.candidates.koko
 local now=os.clock()
 if not entry or entry.epoch~=epoch or S.tick>=entry.next or now>=entry.expires then
  if S.findTick~=S.tick then S.findTick=S.tick S.findCount=0 end
  if S.findCount>=2 then S.needScan=true S.coldScan=true return true end
  S.findCount=S.findCount+1
  local ok,points=pcall(query)
  Route.check(state)
  if not current() then return true end
  -- On a missing binding, retain only the original strict inWorld scan.
  entry={epoch=epoch,next=S.tick+5,expires=now+.55,points=ok and points or nil}
  S.candidates.koko=entry
 end
 if not entry.points then return false end
 for id,p in pairs(entry.points) do
  if not seen[id] then
   seen[id]=true
   targets[#targets+1]={id=id,name="KOKOPortal",title="KOKO 传送门",rank=priority,pos=p,d=dist(pos,p)}
  end
 end
 return true
end

-- Do not cancel a long check every time the same physical objective moves.
-- Only append to an in-flight path, never mutate an edge under validation.
function Route.extend(goal,dest)
 if S.gDoors or S.lowerStair or S.blocked or S.map=="MiddleFloor" then return false end
 -- Only retarget a local, same-floor grid search by a bounded amount. The
 -- heap keeps already expanded corridors and scores new nodes to the new aim.
 local grid=S.gridAim
 if S.job and not S.checking and not S.repair and grid and
    math.abs(grid.start.Z-dest.Z)<42 and dist(grid.start,dest)<700 and dist(grid.point,dest)<310 then
  grid.point.X,grid.point.Y,grid.point.Z=dest.X,dest.Y,dest.Z
  S.lastGoal=copy(goal)
  return true
 end
 local path=S.job and S.checking and S.checkPath
 if path and not path.pickup and not path.entry and (path.extensions or 0)<8 then
  local tail=path[#path]
  if dist(tail,dest)<310 and walkable(tail,dest) then
   path[#path+1]=dest path.extensions=(path.extensions or 0)+1
   S.lastGoal=copy(goal)
   return true
  end
 elseif S.route and updateTail(S.route,dest) then
  S.lastGoal=copy(goal)
  return true
 end
 return false
end

function Route.recovered(path,doors)
 S.job=nil S.repair=nil S.checking=nil S.checkPath=nil S.recovery=nil S.gridAim=nil
 S.nextTry=nil S.retryFrom=nil S.forceGrid=nil S.plannedFrom=nil
 S.preview=nil S.previewUntil=nil S.drawPath=nil S.drawFrom=nil
 S.gDoors=doors S.gClosed=nil S.doorGuide=nil S.blocked=nil S.blockedNear=nil
 S.route=path S.urgent=true
end

-- A changed door, new navmesh or cleared obstruction need not wait for all
-- 4,200 A* nodes. Keep the open set intact until a replacement passes the
-- normal full check. Share the existing single work slice per game frame.
function Route.pollRecovery()
 local r=S.recovery
 local test=r and r.test
 if not test then return false end
 if S.job~=test.job or S.dest~=test.id or S.paused or S.checking or
    not S.base or dist(S.base,test.origin)>360 or S.live then
  r.test=nil
  return false
 end
 test.turn=not test.turn
 if not test.turn then return false end
 local state=S
 local done,path=test.check()
 Route.check(state)
 if done and r==S.recovery and test==r.test and S.job==test.job then
  r.test=nil
  r.wide=math.max(r.wide,os.clock()+1.5)
  if path and not S.paused and not Gate.busy() then Route.recovered(path,test.doors) end
 end
 return true
end

function Route.reconsider(foot,goal,t,dest,garageMap)
 if S.route or S.live or S.checking or S.gClosed or S.doorGuide or S.missingAt or
    (not S.job and not S.forceGrid) then return false end
 local now=os.clock()
 local r=S.recovery
 if not r then
  r={near=now+.65,wide=now+1.65}
  S.recovery=r
  return false
 end
 if r.test then
  if dist(dest,r.test.goal)>(S.friend and 150 or 95) or r.test.job~=S.job then r.test=nil end
  return false
 end
 local wide=now>=r.wide
 if not wide and (now<r.near or dist(foot,dest)>=(S.friend and 610 or 1250)) then return false end
 r.near=now+.8
 if wide then r.wide=now+2.4 end
 -- When between grid attempts, simply re-enable the stock candidate pass.
 if not S.job then
  if wide then S.forceGrid=nil S.nextTry=nil S.retryFrom=nil end
  return false
 end
 local state,job,id=S,S.job,S.dest
 S.workDone=S.stepNo
 local path,direct,doors=Route.candidate(foot,goal,t,dest,garageMap,wide,r)
 Route.check(state)
 if r~=S.recovery or S.job~=job or S.dest~=id or S.paused or Gate.busy() then return true end
 if not path or #path<2 or dist(foot,path[#path])<=14 then return false end
 if direct then
  Route.recovered(path,doors)
  return true
 end
 r.test={job=job,id=id,origin=copy(foot),goal=copy(dest),doors=doors,check=checkRoute(path,doors)}
 return false
end
local function advance()
 -- A planning tick can start a door check and then reach this function a
 -- second time. Respect the same time slice for both call sites.
 if S.stepNo and S.workDone==S.stepNo then return end
 S.workDone=S.stepNo
 if Route.pollRecovery() then return end
 local state,job=S,S.job
 local done,path=job()
 if state~=S or job~=S.job then return end
 if not done then
  if type(path)=="table" and path.winterLeg and path.winterLeg==S.dest
     and (not S.route or (S.route.winterLeg==S.dest and #S.route<#path and not S.blocked))
     and not S.friend and S.map=="LD_WinterPark" and not S.paused and not Gate.busy() then
   S.route=path S.drawPath=nil S.urgent=true S.recovery=nil
   S.preview=nil S.previewUntil=nil
  end
  return
 end
 S.checkPath=nil S.gridAim=nil
 if S.recovery then S.recovery.test=nil end
 if S.checking then
  S.checking=nil
  if not path then
   S.forceGrid=true S.gDoors=nil S.doorGuide=nil S.gClosed=nil
   S.job=nil S.urgent=true
   return
  end
 end
 local fix=S.repair
 S.job=nil S.repair=nil
 if path and #path>=2 then
  if fix then
   for j=fix.first,#fix.path do
    local pt=fix.path[j]
    if dist(path[#path],pt)>3 then path[#path+1]=pt end
   end
   path.repairs=(fix.path.repairs or 0)+1
   path.pickup=fix.path.pickup path.entry=fix.path.entry
   if fix.path.winterLeg then
    path.winterLeg=fix.path.winterLeg path.interim=true path.hint=fix.path.hint
   end
  end
  S.recovery=nil S.route=path S.plannedFrom=nil S.nextTry=nil
  S.drawPath=(S.map=="LightsOut" or S.map=="OceanMap") and S.preview or nil
  S.preview=nil S.previewUntil=nil S.urgent=true
 else
  S.forceGrid=true S.retryFrom=S.base
  if fix then
   S.nextTry=nil S.gDoors=nil S.urgent=true
  else
   S.fine=not S.fine
   S.nextTry=S.tick+(S.fine and 2 or 14)
   S.urgent=true
  end
 end
end
local function renderRoute(foot,dest)
 local path=S.route
 if not path then return false end
 if draw(path,foot) then
  S.waitMoving=nil S.preview=nil S.previewUntil=nil
  return true
 end
 if S.gClosed and S.blocked and S.blocked.point and dist(S.gClosed,S.blocked.point)<145 then return true end
 -- A passing enemy can block a leg for a fraction of a second.
 -- Recheck this same corridor before starting a different route.
 if S.hazard and S.blocked and S.blocked.point and dist(S.hazard,S.blocked.point)<280 then
  S.waitMoving=S.waitMoving or S.tick
  if S.tick-S.waitMoving<12 then
   if S.blockedNear then hide(0) end
   return true
  end
 end
 local fix
 if (path.repairs or 0)<2 then fix=repairPoint(path,S.blocked) end
 keepPrefix(foot)
 -- A fast frame can cross the next marker before the next planning
 -- tick. Advance on the verified prefix while repair owns the route.
 S.route=nil S.drawPath=S.preview
 if path.winterLeg and S.job then S.job=nil S.gridAim=nil S.plannedFrom=nil end
 if fix then
  beginSearch(foot,dest,fix)
  return true
 end
 S.forceGrid=not (S.blocked and S.blocked.lost)
 S.gDoors=nil
 return false
end
local function targetFloor(foot,goal,t)
 if S.friend then return goal end
 local ignore=interactionIgnore(t)
 local p=hit(dz(goal,22),dz(goal,-320),true,ignore)
 if t.actor and math.abs(goal.Z-foot.Z)<196 and (not p or math.abs(p.Z-foot.Z)>42) then
  p=hit(v(goal.X,goal.Y,foot.Z+38),v(goal.X,goal.Y,foot.Z-80),true,ignore) or p
 end
 return p or goal
end
-- The cave's exit is below a disconnected navmesh. These sparse points are
-- search hints, never drawable geometry. Only live floor hits that pass the
-- normal player sweep and support tests can enter a displayed route.
do
 local nodes={}
 local function chain(start,coords,narrow)
  local last=start
  for x,y,z in coords:gmatch("([%-0-9]+),([%-0-9]+),([%-0-9]+)") do
   local p=v(tonumber(x),tonumber(y),tonumber(z))
   p.parent=last p.narrow=narrow
   nodes[#nodes+1]=p
   last=p
  end
  return last
 end
 local south=chain(nil,[[
 6040,-560,233 5600,-1080,221 5280,-1440,221 5280,-1720,221 5120,-1960,234
 4880,-2200,219 4880,-2440,186 4800,-2600,175 4520,-2880,163 4280,-3240,60
 3960,-3560,73 3640,-3880,89 3520,-3880,86 3160,-4240,56 3040,-4240,58
 2840,-4440,59 2520,-4440,60 2200,-4360,73 1920,-4280,57 1840,-4240,58
 1600,-4280,48 1480,-4360,61 1360,-4440,75 1200,-4520,78
 920,-4520,67 800,-4600,72 400,-4600,52 320,-4520,59 360,-4040,92
 440,-3960,93 440,-3240,82 440,-2560,50 360,-2240,55 280,-2160,58
 -40,-2240,51 -880,-2200,64 -1320,-2200,123 -1720,-2200,94 -1880,-2120,117 -2030,-1916,111
 ]])
 local hub=chain(south,[[
 -2200,-1800,111 -2320,-1440,80 -2640,-1120,97 -2600,-640,98 -2400,-200,81
 -2240,-40,80 -2040,40,72 -1760,40,99 -1520,-120,116 -1240,-160,121
 -1040,-320,104 -800,-320,125 -600,-160,60 -440,-160,31 -320,-40,31 -45,17,93
 ]])
 local east=chain(hub,[[
 480,-40,90 880,0,24 1360,120,10 1840,240,60 2160,240,50 2480,240,24 3075,243,-33
 ]])
 local north=chain(hub,[[
 280,320,72 320,440,47 280,1040,69 280,1640,134 200,1720,144 182,1989,126
 ]])
 -- The descent is east of the last connector. The western side is a
 -- different floor. Never seek a straight shortcut from the central cavern.
 local bend=chain(east,[[
 3240,200,-35 3320,160,-41 3640,320,-97 3920,440,-131 4320,800,-123 4600,880,-109
 4960,1240,-104 5320,1600,-104 5320,1760,-94 5560,2160,-108 5520,2680,-134
 5480,3160,-204 5400,3680,-234 5360,4200,-272 5200,4240,-267 5040,4600,-252
 4640,5040,-228
 4200,5080,-220 3800,5080,-220 3600,5160,-235 3000,5160,-251 2880,5280,-253
 2560,5280,-256 2200,5560,-282 1880,5880,-334 1600,5960,-372 1240,6320,-385
 920,6640,-368 560,7000,-363
 ]])
 -- The two rock faces overlap on opposite sides of the passage. Skipping
 -- the entry by even 12 cm can leave a regular grid on the wrong side.
 local throat=chain(bend,"240,7280,-348 160,7280,-346 80,7280,-345",true)
 local approach=chain(throat,[[
 -120,7280,-352 -400,7560,-366
 -640,7720,-368 -1080,7720,-363 -1200,7680,-360 -1520,7680,-370
 -1800,7840,-365 -1872,7840,-397
 ]])
 local exit=chain(nil,"-7910,6549,-1068")
 local slope=chain(exit,[[
 -7520,6680,-1223 -7160,6800,-1376 -6840,6920,-1375 -6520,7000,-1323
 -6240,7240,-1245 -6120,7640,-1087 -6120,7720,-1084 -6080,7800,-1086
 ]])
 local liftEnd=chain(slope,"-6320,8000,-980 -6640,8000,-933")
 local barrier=chain(slope,"-5320,7800,-1029")
 local landingPass=chain(barrier,[[
 -5040,7880,-1067 -4720,7960,-1068 -4320,7960,-1066 -3880,7960,-1066
 -3480,7960,-1073 -3040,8000,-1084 -2720,7960,-1084 -2520,7960,-1086
 ]])
 chain(landingPass,"-2400,7960,-1090 -2360,7920,-1093",true)
 local function root(p)
  while p.parent do p=p.parent end
  return p
 end
 local function closest(p,list)
  local best,which=math.huge,nil
  for _,node in ipairs(list) do
   local d=dist(p,node)
   if d<best then best,which=d,node end
  end
  return which,best
 end
 local function itinerary(foot,t,dest)
  local src,offset=closest(foot,nodes)
  local finish,partial
  if t.name=="Cave_Checkpoint_Trigger" then finish=closest(dest,{south,hub,east,north})
  elseif t.name=="CaveExit" or t.name=="Elevator_Cave" then
   if root(src)==exit then finish=t.name=="CaveExit" and exit or liftEnd
   else finish=approach partial=true end
  else return end
  if not finish or root(src)~=root(finish) or offset>1700 then return end
  local back,seen={},{}
  local n=finish
  while n do back[#back+1]=n seen[n]=#back n=n.parent end
  local way={}
  n=src
  while not seen[n] do way[#way+1]=n n=n.parent end
  for i=seen[n],1,-1 do way[#way+1]=back[i] end
  if not partial then
   if dist(way[#way],dest)<90 then way[#way]=copy(dest)
   else way[#way+1]=copy(dest) end
  end
  if #way>1 then
   local aligned=way[2].narrow and not way[1].narrow and
    math.abs(foot.Y-way[2].Y)<40 and math.abs(foot.Z-way[2].Z)<42
   if aligned or dist(foot,nearSegment(foot,way[1],way[2]))<(way[1].narrow and 2 or 90) then table.remove(way,1) end
  end
  return way,partial
 end
 -- A single triangle can have a steep normal even when both sides of the
 -- capsule rest on the same surface. Keep the real centre hit, and only
 -- accept that foot position after checking both shoulders and clearance.
 -- This does not relax the ground rules for any point ahead of the player.
 function Route.caveFoot(pos,height)
  local g=ray(pos,dz(pos,-height-32),false)
  if not g or math.abs(pos.Z-height-g.Z)>32 then return end
  for _,off in ipairs({{20,0},{0,20}}) do
   local a=floor(v(g.X+off[1],g.Y+off[2],g.Z))
   local b=floor(v(g.X-off[1],g.Y-off[2],g.Z))
   if a and b and math.abs(a.Z-g.Z)<16 and math.abs(b.Z-g.Z)<16 and
      math.abs(a.Z-b.Z)<18 and clearPath(a,b) then return g end
  end
 end
 -- A long A* shortcut can pass a straight capsule sweep but fail after
 -- draw() projects it back onto uneven ground. Check those same substeps
 -- before accepting either a grid edge or a step around a rock.
 function Route.caveEdge(a,b)
  if not walkable(a,b) then return false end
  if not Route.inCave() then return true end
  local pieces=math.ceil(dist(a,b)/36)
  if pieces<=1 then return true end
  local last=a
  for i=1,pieces do
   local p=i==pieces and b or floor(lerp(a,b,i/pieces))
   if not p or not walkable(last,p) then return false end
   last=p
  end
  return true
 end
 local function project(a,x,y)
  local g=hit(v(x,y,a.Z+46),v(x,y,a.Z-47),true)
  if g and math.abs(g.Z-a.Z)<=42 and Route.caveEdge(a,g) then return g end
 end
 -- A closed connector is an intentional stop. Identify the actual hit,
 -- never infer an open door from a cached position or an interaction flag.
 local function gateActor(out)
  local ok,o=pcall(H.GetActorFromHitResult,out)
  if not ok or not inWorld(o) then
   local c=out.Component
   if c and c.Get then c=c:Get() end
   if c and c.IsValid and valid(c) then o=c:GetOwner() else return end
  end
  if inWorld(o) and o:GetFullName():match("^BP_SlidingDoors_C ") then return true end
 end
 local function closed(a,b)
  local dx,dy=b.X-a.X,b.Y-a.Y
  local d=math.sqrt(dx*dx+dy*dy)
  if d<1 then return end
  local at=dz(a,75)
  local tip=v(at.X+dx*145/d,at.Y+dy*145/d,at.Z)
  local out=queryOutput()
  local state=S
  local blocked=system:LineTraceSingle(S.pawn,at,tip,0,false,S.ignored or {},0,out,true,zero,zero,0.0)
  Route.check(state)
  if blocked and Route.point(out.ImpactPoint) then
   local loc=copy(out.ImpactPoint)
   local ok,door=pcall(gateActor,out)
   Route.check(state)
   if ok and door then return {aim=copy(b),loc=loc} end
  end
 end
 local function advancePoint(a,b)
  local dx,dy=b.X-a.X,b.Y-a.Y
  local d=math.sqrt(dx*dx+dy*dy)
  if d<1 then return end
  local step=math.min(32,d)
  dx,dy=dx/d,dy/d
  local x,y=a.X+step*dx,a.Y+step*dy
  local p=project(a,x,y)
  if p then return p end
  local gate=closed(a,b)
  if gate then return nil,gate end
  if d<25 then return end
  -- Probe both shoulders before starting a more expensive local search.
  for _,side in ipairs({16,-16,28,-28}) do
   p=project(a,x+side*dy,y-side*dx)
   if p and (b.X-p.X)^2+(b.Y-p.Y)^2<d*d-16 then return p end
  end
 end
 local function message(q,hint,point)
  q.path.hint=hint
  q.hint=hint
  q.stop=point
 end
 local function planner(q)
  local state=S
  local path,way=q.path,q.way
  local k=1
  local function append(p)
   if dist(p,path[#path])<1 then return end
   path[#path+1]=p
   path.tail=nil
   if q.waiting and q.stop and dist(q.stop,p)>60 then S.urgent=true end
   if #path==7 then S.route=path S.urgent=true end
  end
  local function finish(complete,reason)
   q.done=true
   path.interim=not complete
   if complete then message(q,nil,nil)
   else
    local tip=path[#path]
    if not reason and q.partial and dist(tip,approach)<180 then reason="前往下坡" end
    message(q,reason or "前往岔路",tip)
   end
   if #path>=2 then return true,path end
   return true
  end
  return function()
   Route.check(state)
   if q~=S.cave or q.id~=S.dest or Gate.busy() then return true end
   if q.bypass then
    local done,part=q.bypass()
    if not done then return false end
    q.bypass=nil
    if not part or #part<2 then return finish(false,way[k].narrow and "前方狭窄" or nil) end
    for i=2,#part do append(part[i]) end
    return false
   end
   local deadline=os.clock()+.001
   for step=1,14 do
    if step>1 and os.clock()>=deadline then return false end
    local a,b=path[#path],way[k]
    if not b then return finish(not q.partial) end
    local d=dist(a,b)
    if b.narrow and (a.X-b.X)^2+(a.Y-b.Y)^2<1 and d<5 then k=k+1
    elseif not b.narrow and (d<5 or (k<#way and d<48)) then k=k+1
    -- The lip is a walking destination. The broad interaction radius for
    -- actual targets would hide the last metre of the approach.
    elseif k==#way and q.partial and d<15 then return finish(false)
    elseif k==#way and not q.partial and d<88 and contact(a,b) then return finish(true)
    else
     local p,gate=advancePoint(a,b)
     if p then append(p)
     else
      if gate then
       q.gate=gate q.probe=os.clock()+.25
       path.interim=true message(q,"前方滑门",gate.loc)
       return true,path
      end
      if dist(a,barrier)<195 and b.X<=barrier.X then return finish(false,"前方阻挡") end
      local j=k
      while j<#way and not way[j].narrow and dist(a,way[j])<150 do j=j+1 end
      local aim=way[j]
      local g=floor(aim)
      if not g or dist(a,g)<5 or dist(a,g)>1200 then return finish(false,aim.narrow and "前方狭窄" or nil) end
      k=j
      q.bypass=search(a,g,true)
      return false
     end
    end
   end
   return false
  end
 end
 local function reset()
  hide(0) S.cave=nil S.job=nil S.route=nil S.drawPath=nil S.plannedFrom=nil
  S.blocked=nil S.blockedNear=nil
 end
 function Route.cavePlan(foot,t,dest)
  local q=S.cave
  if q and q.id~=t.id then reset() q=nil end
  -- Past the lip, a runner may slide or fall onto the lower floor. Do not
  -- point back up the chute or draw on an unchecked drop. A real runner
  -- floor on landing starts a new plan with the lower corridor's anchors.
  if (t.name=="CaveExit" or t.name=="Elevator_Cave") and foot.X< -1875 and foot.X> -2540
     and foot.Y>7630 and foot.Y<8080 and foot.Z< -400 and foot.Z> -980 then
   if not q or not q.descending then
    reset()
    q={id=t.id,descending=true,done=true,path={interim=true},way={}}
    message(q,"沿坡下行",nil)
    S.cave=q
   end
   q.path[1]=copy(foot)
   return true
  end
  -- The first low-arc hit can precede the actual landing by a few frames.
  -- Allow one early retry only if this short failed plan started by the
  -- rocks and the foot has moved. A stationary player keeps the usual delay.
  local realign=q and q.realignAt and q.done and q.path.interim and #q.path<=2
     and os.clock()>=q.realignAt and dist(foot,q.path[1])>10
  if q and (realign or q.descending or (q.partial and foot.Z<=-980) or
     (q.stoppedAt and dist(foot,q.stoppedAt)>70)) then reset() q=nil end
  if q then
   local path=q.path
   if q.gate then
    local a=path[#path]
    if os.clock()>=q.probe then
     q.probe=os.clock()+.25
     if not closed(a,q.gate.aim) then
      -- Resume from the last verified point. The next segment must still
      -- pass the full collision and floor checks, even if the ray is clear.
      q.gate=nil message(q,"前往岔路",nil)
      S.job=q.solve S.urgent=true
      return true
     end
    end
    local near=dist(foot,a)<65
    message(q,near and "等门开启" or "前方滑门",q.gate.loc)
    if near then
     if S.live then hide(0) end
     return true
    end
   end
   if S.route and S.route~=path then return false end
   if path.interim and dist(foot,path[#path])<(q.hint=="前往下坡" and 20 or 58) then
    if S.live then hide(0) end
    if not q.done then
     if not q.gate and S.job then
      q.waiting=true
      message(q,"寻找通路",path[#path])
     end
     return true
    end
    q.stoppedAt=q.stoppedAt or copy(foot)
    if q.hint=="前往下坡" then return true end
    if q.hint~="前方阻挡" and q.hint~="前方狭窄" then message(q,"寻找通路",path[#path]) end
    q.retry=q.retry or os.clock()+3
    if os.clock()<q.retry then return true end
   elseif S.route==path then
    if draw(path,foot) then
     if q.waiting and not q.gate and not q.done then message(q,"前往岔路",nil) end
     q.waiting=nil
     return true
    end
   elseif S.job then return true
   elseif #path>1 then return false end
   reset()
  end
  if S.job or S.route then return false end
  local way,partial=itinerary(foot,t,dest)
  if not way or #way==0 then return false end
  local path={copy(foot),interim=true,hint="前往岔路"}
  q={id=t.id,path=path,way=way,partial=partial,hint=path.hint}
  if not realign and foot.Z< -1000 and math.abs(foot.X+2370)<90 and math.abs(foot.Y-7900)<100 then
   q.realignAt=os.clock()+.24
  end
  q.solve=planner(q)
  S.cave=q S.job=q.solve S.plannedFrom=copy(foot) S.jobSince=os.clock()
  return true
 end
end
navigate=function(foot,goal,t)
 local dest=targetFloor(foot,goal,t)
 if Route.inCave() and not S.friend and Route.cavePlan(foot,t,dest) then return end
 local garageMap=S.map=="MiddleFloor" and not S.friend
 if garageMap and foot.X>4310 and foot.Y>1955 and foot.Y<2260 and foot.X<4630 and
    not clearPath(v(4379,2106,3114),v(4150,2106,3114)) then
  if S.job or S.route then stopPlan() end
  hide(0) return
 end
 if S.route and S.route.entry and
    ((not S.route.winterLeg and dist(foot,S.route[#S.route])<78)
     or (S.route.winterLeg and dist(foot,S.route[#S.route])<250
      and (not S.remaining or S.remaining<270) and walkable(foot,S.route[#S.route]))) then stopPlan() S.dest=t.id S.lastGoal=copy(goal) end
 if garageMap then garage.gateHint(foot) end
 if S.route and renderRoute(foot,dest) then return end
 if Route.reconsider(foot,goal,t,dest,garageMap) then return end
 if S.retryFrom and dist(foot,S.retryFrom)>90 then
  S.nextTry=nil S.retryFrom=nil S.forceGrid=nil
 end
 if S.job or (S.nextTry and S.tick<S.nextTry) then
  local moved=S.plannedFrom and dist(foot,S.plannedFrom) or math.huge
  local shown=showPreview(foot)
  -- Keep a long search alive while the player walks. routeAnchor will
  -- reconnect from the current position only if the connector is safe.
  if S.job and (moved<2200 or (S.history and #S.history>1 and moved<3100)) then return end
  if not S.job and moved<175 then return end
  S.job=nil S.repair=nil S.nextTry=nil S.preview=nil S.checking=nil S.forceGrid=nil
 end
 local path,direct,doors=Route.candidate(foot,goal,t,dest,garageMap,not S.forceGrid)
 if garageMap and not S.forceGrid then S.gDoors=doors garage.gateHint(foot) end
 if path and #path>1 and dist(foot,path[#path])>14 then
  if not direct then
   S.plannedFrom=copy(foot)
   S.jobSince=os.clock() S.checking=true S.checkPath=path S.job=checkRoute(path,S.gDoors)
   advance()
   if not S.route then showPreview(foot) return end
  end
  S.route=path
  if renderRoute(foot,dest) then return end
 end
 S.forceGrid=true
 beginSearch(foot,dest)
 showPreview(foot)
end
do
 local function current(t)
  return S.map=="LD_WinterPark" and enabled and not S.paused and not S.cleanUp and not S.friend
    and t and t.name and (t.name=="PlayparkDoorPortal" or (t.actor and t.name:match("^Plush_")))
    and t.pos and t.id==S.dest
    and S.targets and S.targets[S.choice]==t and not Gate.busy()
 end
 local function sight(p,goal,ignore)
  local eye=dz(p,math.min(148,(S.height or 88)*2-12))
  local focus=dz(goal,18)
  local h=hit(eye,focus,false,ignore)
  if h and dist(h,focus)>3 then return false end
  if S.profile then
   local state=S
   local ok,blocked=pcall(playerSweep,eye,focus,1.5,3,ignore)
   Route.check(state)
   if not ok or blocked then return false end
  end
  return true
 end
 function Route.winterStand(origin,target,left)
  if S.map~="LD_WinterPark" or not origin or not target or (left and left>250) then return end
  local t=S.targets and S.targets[S.choice]
  if not current(t) then return end
  local state=S
  local door=t.name=="PlayparkDoorPortal"
  local here,goal=true,t.pos
  if not door then here,goal=available(t.actor) end
  Route.check(state)
  if not here or not goal or dist(goal,t.pos)>5 or dist(origin,goal)>250
    or (goal.X-target.X)^2+(goal.Y-target.Y)^2>4 then return end
  local dzGoal=goal.Z-origin.Z
  if dzGoal< -24 or dzGoal>108 then return end
  local offset=v(goal.X,goal.Y,origin.Z)
  local d=dist(origin,offset)
  if d<1 then return end
  local function point(r)
   local q=lerp(offset,origin,r/d)
   local p=hit(dz(q,33),dz(q,-34),true)
   if p and math.abs(p.Z-origin.Z)<=30 and walkable(origin,p) then return p end
  end
  -- Preserve the original portal interaction distance and door collision.
  if door then
   if left and left>140 or d>140 or math.abs(goal.Z-origin.Z)>42 then return end
   for _,r in ipairs({65,79,88,91}) do
    if r<d-2 then
     local p=point(r)
     if p and dist(p,target)<92 and contact(p,target) then return p end
    end
   end
   if dist(origin,target)<92 and point(d+1) and contact(origin,target) then return origin end
   return
  end
  local ignore=interactionIgnore(t)
  local plinth=hit(dz(goal,23),dz(goal,-48),true,ignore)
  if not plinth or math.abs(plinth.Z-goal.Z)>34 then return end
  -- A real capsule must fit. Shrink the remaining horizontal distance
  -- along a verified approach instead of growing the global pickup radius.
  local lo,hi=math.max(54,(S.radius or 34)+18),d
  local best=origin
  for i=1,4 do
   if hi-lo<10 then break end
   local r=(lo+hi)*.5
   local p=point(r)
   if p then best=p hi=r else lo=r end
  end
  if best==origin then
   local g=hit(dz(origin,18),dz(origin,-18),true)
   if not g or math.abs(g.Z-origin.Z)>6 or not point(d+1) then return end
  end
  if not sight(best,goal,ignore) or (best~=origin and dist(best,origin)<=24 and not sight(origin,goal,ignore)) then return end
  -- Do not suggest reaching over a gap or a second floor. The support
  -- strip may rise onto the prop; it never enters the route itself.
  local pieces=math.ceil(hi/35)
  for j=1,pieces-1 do
   local q=lerp(best,goal,j/pieces)
   if not hit(v(q.X,q.Y,math.max(best.Z,plinth.Z)+33),
       v(q.X,q.Y,math.min(best.Z,plinth.Z)-30),true,ignore) then return end
  end
  return best
 end
 function Route.winterHint(t)
  if current(t) and S.winterNear==t.id and S.winterAt and os.clock()-S.winterAt<.32 then
   return t.name=="PlayparkDoorPortal" and "检查出口" or "靠近娃娃"
  end
 end
end
local function plan(foot)
 local t=S.targets[S.choice]
 if S.loading and t and t.rank>1 and not S.selected then
  if S.dest and S.dest~=t.id then hide(0) stopPlan() end
  return
 end
 if t and t.actor then
  local state=S
  local here,p=available(t.actor)
  Route.check(state)
  if here then t.pos=p t.d=dist(foot,p) else S.refresh=true t=nil end
 end
 if not t then
  hide(0) stopPlan() return
 end
 local goal=t.pos
 if S.map=="GarageLevel2" and t.name=="Utility_Elevator" and goal.Z<2840 then
  -- The working elevator changes floors. All lower destinations first
  -- share the same stairwell. Give the landing its own verified route.
  local landing=v(1910,7440,2745)
  if foot.Z>2820 and foot.Z<3150 and foot.X>1155 and foot.X<2020 and foot.Y>6740 and foot.Y<7880 then
   S.lowerStair=true
  end
  if S.lowerStair and (foot.Z<2700 or dist(foot,landing)<99 or foot.X<1100 or foot.X>2110 or foot.Y<6660 or foot.Y>7900) then
   S.lowerStair=nil
  end
  if S.lowerStair then goal=landing end
 end
 if t.bearingOnly then
  if S.route or S.job or S.live or S.dest~=t.id then hide(0) stopPlan() S.dest=t.id end
  return
 end
 if S.dest~=t.id or (S.lastGoal and dist(goal,S.lastGoal)>95 and not Route.extend(goal,targetFloor(foot,goal,t))) then
  local handoff=S.dest and ((S.map=="LightsOut" and S.dest:match("^dark%d+$") and t.id:match("^dark%d+$")) or
     (S.map=="OceanMap" and S.dest:match("^sea") and t.id:match("^sea"))) and S.route and not S.blocked and S.safe
  if not handoff then hide(0) end
  stopPlan() S.dest=t.id S.lastGoal=copy(goal)
  if handoff then S.preview=handoff S.previewUntil=S.tick+7 end
 end
 if S.map=="LD_WinterPark" and foot and t.name and (t.name:match("^Plush_") or t.name=="PlayparkDoorPortal") then
  local left=dist(foot,goal)
  local p=left<=250 and Route.winterStand(foot,goal,left)
  if p and dist(foot,p)<=24 and (t.name~="PlayparkDoorPortal" or (left<92 and contact(foot,goal))) then
   if S.winterNear~=t.id or S.route or S.job or S.live then
    hide(0) stopPlan() S.dest=t.id S.lastGoal=copy(goal)
   end
   S.winterNear=t.id S.winterAt=os.clock()
   return
  end
  S.winterNear=nil S.winterAt=nil
 end
 if S.arrived then
  if dist(foot,S.arrived)<65 and (dist(foot,S.arrived)<2 or walkable(foot,S.arrived)) then return end
  S.arrived=nil
 end
 if S.route and S.route.pickup and dist(foot,S.route.pickup)<25 then
  local p=S.route.pickup
  if dist(foot,p)<2 or walkable(foot,p) then
   hide(0) stopPlan() S.dest=t.id S.lastGoal=copy(goal) S.arrived=p
   return
  end
 end
 local reach=t.reach or ((S.map=="OceanMap" or t.name=="Pushable" or t.id=="boilerDoor" or t.id=="dark56" or t.id=="dark58") and 34 or 92)
 if (foot.X-goal.X)^2+(foot.Y-goal.Y)^2<reach^2 then
  local dest=targetFloor(foot,goal,t)
  if math.abs(foot.Z-dest.Z)<=42 and contact(foot,dest) then
   hide(0) stopPlan() S.dest=t.id S.lastGoal=copy(goal)
   return
  end
 end
 navigate(foot,goal,t)
end
-- Compact navigation HUD. The capsule, icons and labels are mounted once.
-- Switching targets, including both BoilerRoom warnings, only changes text/tint.
local bearing
do
 local masks={pill="89504e470d0a1a0a0000000d494844520000017c000000540806000000816f8c25000003fb4944415478daedddbd91da40008051272ee00a20a2004744b4410d441440440d570011d945aa41d1d54003441440a4b5345e3cf2190ec1f0a35dbd37b3b16716cf779ad5eeea4708e1470fc6b81eb37aaceab1a947598f6d3df6f538d4a30a00fd55c556ed63bbcad8b2556cdbb80fad7dd53f3caac7bc1e1ff5d8f9bf020cc02e366f1e1b9875f0dfeab1887ff90086ae8c4d7ccb29f8937aac2dcb009c5d0e5ac756261bfc693d0abf254067456c6732c16f5e4e6cfc6e0037db8407bce8bd77ec97c1d20dc03d54b1a9bd0bfeafe0652cc02394b1b1bd08fedc533dc0c39ff6e7af0efebbdf01e069de5f11fc9fc10e1c80572862839f12fce69080f57a80d729c30d07b66e89fda7b90678b9cf6ba37fed328e277b807e3de9775edeb926f8d6ec01faa7b877f0edc601e8af4ebb77baeeb307a0df2eeed3ef7282d6a12a80feabc28513b99782ef252d403aca5b83bf347700c9595e1bfc71b0940390a22a9cb95af95cf0dd670f90ae4dd7e04fcd1540f2a65d82ef801540fa8a4bc19f9823806c4cbe0bfedafc0064637d2ef8cdad6b76e600e4a30aad1b35dbc15f981b80ec2c4e05dfa95a80fc945f833f322700d91ab583ef464c807ccddbc1ff301f00d9fa68077f673e00b2b53b067f6c2e00b2376e823f330f00d99b35c15f990780ecad5c850c300c1b07ae0086a16c82bf350f00d9db36c1df9b0780eced9be01fcc0340f60e4df05d890c90bf4af00106147c4b3a00f93b78690b300c7bdb32018661ebe015c03094ae560018868dcbd3008661e57a64806198f9000ac0308c7de210207f7f3f71e823e60079fbe723e673f30190ad793bf823f30190ad513bf80e6001e4a93c76be1dfc857901c8cee254f0df82ab92017252c5b6ff17fc66accd0f4036d6edc67f0dfec4fc006463f25df09b51982380e4155ffb7e2af853f30490bc6997e0bb3219206d9b536d3f17fce642353b7600d253c586770e7e3396e60d2039cb735dff2ef84edf02a4a5fcaee99782ff2b58da014841159b7d73f0dda4099086f9a59e77097e33decd25406fbd776979d7e03b9005d04f45d78e5f13fc9fc14b5c803e29639bef1efce38d9a9fe618e0e53e43eb26cc4704ff187d4ffa00af7db2bf2af6b706ffb8bc634d1fe0f98a70c532ce3d826ff70ec0f375da8df3a8e01ff7e93b9c05f03855e8b0cffe19c13f9ec8b5ae0f707f65b87082f6d9c16f5fb8e6691fe03e4ff5cb7b36fadec13f5eadec3e7d80db6dc2992b8efb16fcf697b3ece401e8ae0827be549542f0db1f465f074b3d00a754b1919347f7f819c16f1fd85a042f7701426ce122dc70802a85e0b7c728fcd962f4518f9ddf1d18805d6cde3c36f0e9ed7d55f04fbde89dd56315febcac68fef26debb1afc7c1721090c0b2cc21366b1b1bb6894d9b8507bc80bd65fc06717705ae35ee6f510000000049454e44ae426082",ball="89504e470d0a1a0a0000000d4948445200000040000000400806000000aa6971de0000018b4944415478daed9bbd8d84400c85b7033aa0044aa00c4a2024a403c2298390126881704a20dc90907746f249e874ecde1e7f037e4f7a09da85e11330f68cfd00f0d8d9b1381357e246dc897bf1201ed5831eebf43795fe27de7b7c7b9d38153bb1c77a793d571a3a80485c6e74d3af60947aad600044fac80e384e835e333a1b40217ee23c3d750c870348c42dc251ab633a0440ae5feed034ead87605e010bedc5e006a5c47f5d6001a5c4fcd56006a5c57f55a000ed797fb2f801cf751fe298024d0a96ecd14997c02a0c5fdd4fe154081fbaa7807203a39b63f2277885e01a8707f554b00a28353dab334cc9f823980127654fe06c01b02e07f0248614fe91c803308c0cd01788300fc37801876154f0032c300322bc1cf625074d5d59eadd44c003ac300ba09406f1840ff3012ff2fe6051380d130809100f80af023c869d07c20643e14369f0c994f87cd2f8870490c5c14e5b2383746c0ad316e8e727b1c2c9060890c8ba4c03239164ab254162c9666b93c1b26c09619364db16d0e6c9c64eb2c9ba771f3f6f92ffc5557a9578738f30000000049454e44ae426082",arrow="89504e470d0a1a0a0000000d494844520000005800000058080600000071953034000002414944415478daeddcc16dc3300c85e19c3b8477f0104656f01019c23b7808af507808efe021725651c04083366d195a121fa947e09d05fcc7efa04b4ae9c2951b23303003d7dcdb31062eb4db31062eb4ed180317d890be6e60e0fc5b1e022f0c9c775dfa791d03e7dbf424f0c4c0f9b63f09bc33709e8de9f71b19f8fcd63f02af0c7c6e7dfaff7a06d66f16049e1958ef0e7741e03bb24fa0bb83f46e0cac7307e96d0cac7707e90d0cac7307e92d0cac7707e9750cac7307e94d0cac7307e9ed0cac7707e98d0cac7307e9ad0cac7707e9f50cac7307e9cd0cac7307e9c1f884477770e5131eddc1954f787507373ee1d51ddcf884677770e1139eddc1854f787607173ee1dd1de07dc2bb3bc0fb44047780f68908ee00ed1311dc01da27a2b803ac4f447107589f88e40e903e11c91d207d229a3bc0f944347780f38968ee00e71311dd01ca2722ba03944f447507189f88ea0e303e11d51d607c22b23b40f844647780f089e8ee60ee13d1ddc1dc275a7007539f68c11d4c7da2057730f58956dcc1cc275a7107339f68c91d4c7ca2257730f18996dcc1c4275a7387ea3ed19a3b54f7096feef07ecc8d4f787187cfa8d787f7ae15422f2881bb8a61bfaf74e80e21f06410b656e80921f06e18b674e8dd3af00812b664e8d132f00a16b644e8d52a700f1c3677e8de22f0ec206caed073edc0afba8375d8b3a1d53e51da1dd0c29e097dab1978731e56137aab15780814f6d5d0438dc04bc0b0d2d04b8dc091c34a42170f3c1d8b1cf659e8496313978622f16b4506e61898811998cbb90f00078747321bc0bd0000000049454e44ae426082"}
 local function color(r,g,b,a)
  return {R=(r/255)^4.45,G=(g/255)^4.45,B=(b/255)^4.45,A=a or 1}
 end
 local snow=color(247,247,248)
 local mist=color(186,186,190)
 local accent={R=.1714411,G=.3277781,B=1,A=1}
 local function tint(o,col) o:SetColorAndOpacity({SpecifiedColor=col,ColorUseRule=0}) end
 local function fit(h)
  local l=StaticFindObject("/Script/UMG.Default__WidgetLayoutLibrary")
  if not valid(l) then return end
  local size,scale=l:GetViewportSize(S.world),l:GetViewportScale(S.world)
  if size.X<100 or scale<=0 then return end
  -- Scale the whole capsule including the arrow, keeping its top-left pivot.
  local small=math.min(1,math.max(0,(1080-math.min(size.X*9/16,size.Y))/360))
  local q=math.min(1,size.X/scale*.119/190)*(.84+.12*small)
  if h.scale~=q then
   h.box:SetRenderScale({X=q,Y=q})
   h.scale=q
  end
 end
 local function build(root)
  local h={}
  local z=0
  local function add(parent,kind,x,y,w,height)
   local o=H.GetGameplayStatics():SpawnObject(StaticFindObject("/Script/UMG."..kind),parent)
   assert(valid(o),"compass "..kind)
   local slot=parent:AddChildToCanvas(o)
   assert(valid(slot),"compass slot")
   if parent==root then
    slot:SetAnchors({Minimum={X=.024,Y=.08},Maximum={X=.024,Y=.08}})
    slot:SetZOrder(5000)
   else z=z+1 slot:SetZOrder(z) end
   slot:SetPosition({X=x,Y=y})
   slot:SetSize({X=w,Y=height})
   o:SetVisibility(3)
   return o
  end
  h.box=add(root,"CanvasPanel",0,0,190,42)
  h.box:SetRenderTransformPivot({X=0,Y=0})
  S.labels[1]=h.box
  local cache={}
  local function fetch(key)
   local a={}
   for b in masks[key]:gmatch("..") do a[#a+1]=tonumber(b,16) end
   return StaticFindObject("/Script/Engine.Default__KismetRenderingLibrary"):ImportBufferAsTexture2D(S.world,a)
  end
  local function image(key,x,y,w,height,col)
   local o=add(h.box,"Image",x,y,w,height)
   if key then
    if cache[key]==nil then
     local ok,t=pcall(fetch,key)
     cache[key]=ok and valid(t) and t or false
    end
    if cache[key] then o:SetBrushFromTexture(cache[key],false)
    elseif key=="arrow" or key=="ball" then o:SetVisibility(1) return end
   end
   o:SetColorAndOpacity(col)
   return o
  end
  local function caption(x,y,w,height,sz,col,justify)
   local o=add(h.box,"TextBlock",x,y,w,height)
   local f=o.Font f.Size=sz o:SetFont(f)
   o:SetJustification(justify)
   tint(o,col)
   return o
  end
  image("pill",0,3,190,42,color(0,0,0,.21))
  image("pill",0,0,190,42,color(75,75,78,.95))
  image("pill",1,1,188,40,color(23,23,24,.99))
  image("ball",6,5,32,32,color(58,58,61))
  image(nil,120,12,1,18,color(81,81,85))
  h.shaft=image("arrow",11,10,22,22,accent)
  if not h.shaft then
   h.shaft=caption(10,9,24,24,14,accent,1)
   h.shaft:SetText(FText("↑"))
  end
  h.shaft:SetRenderTransformPivot({X=.5,Y=.5})
  h.standby=caption(7,8,30,26,13,mist,1)
  h.standby:SetText(FText("···"))
  h.title=caption(45,10,73,30,13,snow,0)
  h.range=caption(123,10,39,30,12,snow,2)
  caption(165,12,17,26,10,mist,0):SetText(FText("米"))
  return h
 end
 -- Input is the currently displayed and verified prefix only. The optional
 -- lookahead S.walk can already be on the far side of a corner, or behind
 -- the player after a jump. It is intentionally not used for the needle.
 local function course(pos,t,p)
  local x,y=pos.X,pos.Y
  if t.bearingOnly or (not S.live and S.doorGuide and not S.friend and S.map=="MiddleFloor") then
   local dx,dy=p.X-x,p.Y-y
   if dx*dx+dy*dy>16 then return dx,dy end
   return
  end
  local b=S.live
  if not b or S.blockedNear and not S.doorGuide then return end
  if S.dest and t.id and not S.friend and t.id~=S.dest then return end
  local pts=S.safe
  local i=S.headIndex or 2
  if pts then
   local head=pts[i]
   if not head or (head.X-b.X)^2+(head.Y-b.Y)^2>1 then return end
  end
  local origin=S.glideFrom or pts and pts[i-1]
  -- Crossings can occur between HUD samples. Do not use a later leg unless
  -- the current marker is underfoot or was passed within this corridor.
  for _=1,8 do
   local dx,dy=b.X-x,b.Y-y
   local d2=dx*dx+dy*dy
   local ax,ay=dx,dy
   if origin then ax,ay=b.X-origin.X,b.Y-origin.Y end
   local len=ax*ax+ay*ay
   local crossed=dx*ax+dy*ay<=0
   local n=pts and pts[i+1]
   local near=d2<16*16
   if not crossed and not near and n and d2<=42*42 then
    -- A redraw may put the connector a few cm *behind* the feet.
    -- If already on the outbound segment, retain its tangent.
    local u,v=n.X-b.X,n.Y-b.Y
    local dot=-(dx*u+dy*v)
    local out=u*u+v*v
    if dot>0 and dot<out and (dx*v-dy*u)^2<12*12*out then crossed=true end
   end
   if not near and not crossed and len>=1 then
    -- The player and the line's origin can diverge by a step while
    -- airborne. Match the visible floor tangent, not an unverified chord.
    return ax,ay
   end
   if not n then
    if not crossed and d2>=8*8 and len>=1 then return ax,ay end
    return
   end
   if crossed and not near and (len<1 or (dx*ay-dy*ax)^2>32*32*len) then return end
   origin,b,i=b,n,i+1
  end
 end
 local function turn(h,camera,pos,t,p,now)
  local dx,dy=course(pos,t,p)
  local waiting=not dx
  if h.waiting~=waiting then
   h.shaft:SetVisibility(waiting and 1 or 3)
   h.standby:SetVisibility(waiting and 3 or 1)
   h.waiting=waiting h.worldAngle=nil h.angle=nil
  end
  if waiting then return end
  -- UE +X is forward, +Y is right. Source art points up, and positive
  -- UMG rotation is clockwise about the centre. Smooth only the course
  -- in world space: turning the camera must take effect in this frame.
  local goal=math.deg(math.atan(dy,dx))
  if h.worldAngle and h.routeId==t.id then
   local delta=(goal-h.worldAngle+180)%360-180
   local dt=now-h.sample
   if dt>0 and dt<.10 and math.abs(delta)>.25 and math.abs(delta)<14 then
    goal=goal-delta*math.exp(-dt*42)
   end
  end
  h.worldAngle=goal h.sample=now h.routeId=t.id
  local state=S
  local rotation=camera:GetCameraRotation()
  if state~=S or not rotation or not valid(h.shaft) then return end
  local angle=(goal-rotation.Yaw+180)%360-180
  if not h.angle or math.abs((angle-h.angle+180)%360-180)>.18 then
   h.angle=angle
   h.shaft:SetRenderTransformAngle(angle)
  end
 end


 bearing=function(pc,pos)
 local state=S
 if S.row or S.hint or not valid(pc) then return end
 local camera=pc.PlayerCameraManager
 if not valid(camera) then return end
 local t=S.friend and S.mate or (not S.friend and S.targets[S.choice])
 if not t or not enabled or S.talking then
  if S.bearing then clear() end
  return
 end
 local name=S.friend and "队友" or t.title or label(t.name)
 if not S.friend and S.map=="LD_WinterPark" then name=Route.winterHint(t) or name end
 local p=t.pos
 if S.hazard and not S.friend and not t.name:find("Door") then name="小心怪物" end
 if S.hazard and not S.friend and S.map=="BoilerRoom" and p and dist(pos,p)>500 then name="关灯蹲行" end
 if S.lowerStair and t.name=="Utility_Elevator" and not S.friend then name="梯子" p=v(1910,7440,2745) end
 if S.map=="MiddleFloor" and not S.friend and S.doorGuide then name="开门" p=S.doorGuide end
 if S.cave and S.cave.id==t.id and S.cave.stop and not S.friend then
  name=S.cave.hint p=S.cave.stop
 end
 if not p then if S.bearing then clear() end return end
 local h=S.hud
 local now=os.clock()
 local fresh=not h or not valid(h.box) or not valid(h.standby) or not valid(h.shaft) or not valid(h.range) or not valid(h.title)
 if not fresh and now>=h.resizeAt then
  fresh=S.overlay and (not valid(S.overlay) or not S.overlay:IsInViewport())
 end
 if fresh then
  if S.panelDue and S.tick<S.panelDue then return end
  S.panelDue=S.tick+10
  clear()
  if state~=S then return end
  local root=panel()
  if state~=S or not valid(root) then return end
  S.bearing=name
  h=build(root)
  if state~=S then return end
  S.hud=h h.resizeAt=0
  S.panelDue=nil
  if now>=(S.hudEnterAt or 0) then
   S.hudEnterAt=now+1.2
   h.enter=now
  end
 end
 if now>=h.resizeAt then h.resizeAt=now+1 pcall(fit,h) end
 if h.enter then
  local u=math.min(1,math.max(0,(now-h.enter)/.22))
  local eased=(1-u)^3
  h.box:SetRenderOpacity(1-.85*eased)
  h.box:SetRenderTranslation({X=-14*eased,Y=0})
  if u==1 then h.enter=nil end
 end
 if fresh or S.bearing~=name then
  h.title:SetText(FText(name))
  tint(h.title,(name=="小心怪物" or name=="关灯蹲行") and accent or snow)
  S.bearing=name log("HUD "..name)
 end
 turn(h,camera,pos,t,p,now)
 if state~=S then return end
 local m=math.min(9999,math.floor(((not S.friend and S.remaining) or dist(pos,p))/100+.5))
 if h.m~=m then h.range:SetText(FText(tostring(m))) h.m=m end
end
end


-- The station panel is itself a Pawn. Its location must never be used as
-- either endpoint of a route, even while a previous search is in progress.
local function suspend(reason)
 local fresh=not S.pauseReason
 S.paused=true S.pauseReason=reason S.resumeAt=nil
 S.ownFloor=nil S.peerFloor=nil
 S.base=nil S.walk=nil S.drawPath=nil S.drawFrom=nil S.doorGuide=nil
 S.candidates=nil S.chat=nil S.kindAddr=nil
 S.missingAt=nil S.absentAt=nil S.teamIndex=nil S.teamKeys=nil S.rostered=nil S.nextMesh=nil
 S.floorMiss=0 S.refresh=true S.pawn=nil S.owner=nil S.ignored=nil S.teamDue=nil S.teamIds=nil S.mate=nil
 stopPlan()
 if fresh and enabled then log("pause "..reason) end
 if S.segments and (fresh or S.cleanUp) then hide(0) end
 if S.bearing and not S.row then clear() end
 S.cleanUp=nil
end
-- Never make cleanup calls on actors from a world being torn down.
local function detachWorld()
 if S.row then U.close(nil,true) end
 S.job=nil S.fx=nil S.pawn=nil S.owner=nil S.paused=true
 S.ignored=nil S.teamDue=nil S.candidates=nil S.chat=nil S.kindAddr=nil
 S.ownFloor=nil S.peerFloor=nil
 S.cleanUp="travel" S.refresh=true S.queryResult=nil
 savedPC=nil
end
local function tick(pc)
 pc=pc or controller(true)
 if not alive(pc) then detachWorld() return end
 local w=pc:GetWorld()
 if not valid(w) or not valid(w.PersistentLevel) then detachWorld() return end
 local map=S.map
 if not map or S.worldId~=w:GetAddress() or S.rootId~=w.PersistentLevel:GetAddress()
   or S.cleanUp or (S.tick or 0)%30==0 then map=w:GetFullName():match("%.([^%.]+)$") end
 if not map then detachWorld() return end
 if S.map~=map or S.worldId~=w:GetAddress() or S.rootId~=w.PersistentLevel:GetAddress() then
  system=nil mathlib=nil reset(w,map)
  if not S.worldId then return end
 else
  local previousState=S
  S.world=w
  if S.cleanUp=="travel" then S.cleanUp="recovered" end
  local orphan=S.orphan
  S.orphan=nil
  if valid(orphan) then
   local ok=pcall(function()orphan:RemoveFromParent()end)
   if not ok and S==previousState and valid(orphan) then pcall(function()orphan:SetVisibility(1)end) end
   if S~=previousState then return end
  end
 end
 local state=S
 S.tick=S.tick+1
 if (S.tick<=75 and (S.tick==2 or S.tick==7 or S.tick%12==0)) or S.tick%80==0 then local ok,e=pcall(grass) if not ok and not S.gerr then log(e) S.gerr=true end end
 if map=="MainMenuMap" or map=="SplashScreenMap" or map=="TransitionLevel" or map=="Lobby" then return end
 -- Real clicks reach CheckRestartGame without raising ManualRestartLevel.
 -- Only store scalar IDs, even when the post hook sees a closed panel.
 if not S.routeMenu and (S.tick==1 or S.tick%8==0) then
  local menu=pc.SettingsUI_Ref
  if valid(menu) and valid(menu.ManualRestartLevel) then
   if not U.restartBound then
    local path="/Game/SettingsMenu/Widgets/Settings/WB_SettingsPanel_Theme2.WB_SettingsPanel_Theme2_C:"
    local function mark(context,checked)
     if Gate.busy() or not S.map or Gate.map~=S.map or Gate.world~=S.worldId or Gate.level~=S.rootId
       or not S.routeInstance or S.routeInstance==0 or not Gate.controller or Gate.controller==0
       or not S.routeMenu or S.routeMenu==0 or Gate.controller~=S.routePC then return end
     local ok,same=pcall(function()
      local panel=context:get()
      if not valid(panel) or panel:GetAddress()~=S.routeMenu then return false end
      if not checked then return true end
      local vp=H.GetGameViewportClient()
      local world=valid(vp) and vp:GetWorld()
      if not valid(world) or world:GetAddress()~=S.worldId or not valid(world.PersistentLevel)
        or world.PersistentLevel:GetAddress()~=S.rootId or not valid(world.AuthorityGameMode) then return false end
      local gi=world.OwningGameInstance
      if not valid(gi) or gi:GetAddress()~=S.routeInstance or gi.CurrentMode~=0
        or (gi.Difficulty~=0 and gi.Difficulty~=1) then return false end
      local owner=H.GetGameplayStatics():GetPlayerController(vp,0)
      return valid(owner) and owner:GetAddress()==S.routePC and owner:IsLocalPlayerController()
        and valid(owner.SettingsUI_Ref) and owner.SettingsUI_Ref:GetAddress()==S.routeMenu
     end)
     if not ok or not same then return end
     U.restartToken={map=S.map,instance=S.routeInstance,on=enabled,epoch=Gate.epoch,controller=Gate.controller,
       from=S.worldId,root=S.rootId,expires=os.clock()+3}
    end
    local manual=pcall(RegisterHook,path.."ManualRestartLevel",function(context) mark(context,false) end)
    local check=valid(menu.CheckRestartGame) and pcall(RegisterHook,path.."CheckRestartGame",function(context) mark(context,true) end)
    U.restartBound=manual or check
   end
   if U.restartBound then S.routeMenu=menu:GetAddress() end
  end
 end
 local pawn=pc.Pawn
 local hints=hasHint() or S.hintState or S.hint
 local view=(enabled or hints) and pc:GetViewTarget() or nil
 if hints then
  local ok,hintErr=pcall(checkHint,pc,inWorld(view) and view or nil)
  if S~=state or S.cleanUp=="travel" then return end
  if not ok and not S.hintWarn then S.hintWarn=true log(hintErr) end
 end
 if not inWorld(pawn) then savedPC=nil suspend("pawn") return end
 local addr=pawn:GetAddress()
 if S.owner and S.owner~=addr then suspend("possession") end
 if S.kindAddr~=addr then
  S.isCharacter=pawn:IsA(StaticFindObject("/Script/Engine.Character"))
  S.kindAddr=addr
 end
 S.pawn=pawn S.owner=addr
 if S.cleanUp then suspend(S.cleanUp) return end
 if not enabled then
  if S.bearing and not S.row then clear() end
  if not S.paused then hide(0) S.paused=true end
  return
 end
 if not S.isCharacter then
  if map=="OceanMap" and pawn:GetClass():GetFName():ToString()=="BP_RowBoat_C" then
   if S.pauseReason~="boat" then suspend("boat") end
   S.pawn=pawn S.owner=addr
   local pos=copy(pawn:K2_GetActorLocation())
   if not S.scan or S.tick-S.scan>5 or S.refresh then S.refresh=nil S.scan=S.tick scan(pos) end
   if S.targets[S.choice] and S.targets[S.choice].bearingOnly then bearing(pc,pos) end
   return
  end
  suspend("interaction") return
 end
 if (pawn.IsLocallyControlled and not pawn:IsLocallyControlled()) or pawn.bIsDead==true or pawn.IsDead==true or pawn.HasBeenKilled==true then
  suspend("nonlocal") return
 end
 if S.hint or not valid(view) or view:GetAddress()~=addr then suspend("camera") return end
 if S.pauseReason then
  local now=os.clock()
  S.resumeAt=S.resumeAt or now+.50
  if now<S.resumeAt then return end
  S.pauseReason=nil S.resumeAt=nil S.refresh=true
  log("resume "..map)
 end
 S.paused=nil
 if S.tick<10 then return end
 refreshTeam()
 if S~=state or not inWorld(S.pawn) then return end
 local pos=copy(S.pawn:K2_GetActorLocation())
 if not S.friend or S.row then
 if map=="MiddleFloor" and S.targets then
  local cur=S.targets[S.choice]
  if cur and cur.actor and not available(cur.actor) then S.refresh=true end
 end
 -- The stairs and windows are less than half a second apart at
 -- walking speed. Refresh these geometric stages every planning tick.
 if map=="OceanMap" and pos.Y>320 and pos.Y<1860 and pos.X> -1550 and pos.X< -480 then S.refresh=true end
 if S.loading or not S.scan or S.tick-S.scan>((map=="Level0" or map=="LD_WinterPark" or map=="MiddleFloor" or map=="LightsOut" or map=="AnimatedKingdom" or map=="OceanMap" or map=="BoilerRoom") and 4 or 9) or S.refresh then
  Route.recheckClass()
  S.scan=S.tick S.refresh=nil scan(pos)
  if S~=state then return end
  if S.selected and (not S.targets[S.choice] or S.targets[S.choice].id~=S.selected) then S.selected=nil stopPlan() end
 end
 end
 if S~=state then return end
 S.talking=U.chat(S.row and .35 or 1.48)
 local foot,floorState=runnerFloor(pos,false,S.pawn)
 if S~=state then return end
 if floorState=="reset" then stopPlan() hide(0) end
 if not S.friend and S.targets[S.choice] and S.targets[S.choice].bearingOnly then
  S.base=foot S.floorMiss=0
  plan(foot or pos)
 elseif foot then
  S.floorMiss=0 S.base=foot
  recordStep(foot)
  if not follow(foot) and S==state then plan(foot) end
  if S~=state then return end
  if S.live and not S.blocked and S.drawn and S.drawn[1] and not S.localLine then
   S.localLine=true
   log("local route "..map.." start offset="..math.floor(dist(foot,dz(S.drawn[1].a,-lift))+.5)..
    " cm, radius="..tostring(S.radius)..", others="..#S.ignored)
  end
  if S.map=="MiddleFloor" and S.tick%12==0 and S.report~=(S.live~=nil) then
   S.report=S.live~=nil log("ground "..(S.report and "visible" or "waiting"))
  end
 else
  S.floorMiss=(S.floorMiss or 0)+1
  if floorState~="hold" or (not S.friend and (not S.targets[S.choice] or S.targets[S.choice].id~=S.dest)) then
   S.base=nil stopPlan() hide(0)
   -- Acquire both ground samples in parallel when selecting a runner in mid-air.
   if S.friend then follow(nil) end
  end
 end
 if S==state then bearing(pc,pos) end

end

local lastError,previous,slow="",-2,-1
local function step(now)
 local state=S
 local menuWork=S.row or U.held or not U.pollDue or now>=U.pollDue
 if not menuWork and not S.urgent and now<slow and not S.cleanUp
    and not (S.hintState and S.hintState.pillStart) and not (S.fx and #S.fx>0)
    and not (enabled and not S.paused and S.owner and (S.bearing or S.live or S.job)) then return end
 local pc=controller(true)
 if not pc or state~=S then
  if state==S and S.worldId and S.cleanUp~="travel" then detachWorld() end
  return
 end
 S.frameGap=S.job and S.stepStart and now-S.stepStart
 S.stepStart=now
 S.stepNo=(S.stepNo or 0)+1
 local ok,e=pcall(U.frame,now)
 if S~=state then return end
 if not ok then
  if S.row then pcall(U.close,savedPC,not savedPC) end
  if U.issue~=tostring(e) then U.issue=tostring(e) log("menu frame "..U.issue) end
 end
 -- Reuse this pass's viewport check only when no menu callback ran.
 -- Input capture, travel or a failed frame can replace the controller.
 if menuWork or not ok then
  pc=controller(true)
  if not pc or state~=S then
   if state==S and S.worldId and S.cleanUp~="travel" then detachWorld() end
   return
  end
 end
 local slowTick=now>=slow or S.urgent
 if slowTick then
  S.urgent=nil
  slow=now+.099
  tick(pc)
  if S~=state or S.cleanUp=="travel" then return end
  if not enabled and not hasHint() and not S.hintState and not S.cleanUp and not S.row then
   slow=now+.19
  end
 elseif enabled and not S.paused and S.owner and (S.live or S.job or S.bearing or (S.fx and #S.fx>0)) then
  -- ClientRestart can arrive later than a view change. Also guard the
  -- fast path so it cannot run an old grid search between two slow ticks.
  local w=alive(pc) and pc:GetWorld()
  if not valid(w) or not valid(w.PersistentLevel) or w:GetAddress()~=S.worldId or w.PersistentLevel:GetAddress()~=S.rootId then
   detachWorld() slow=-1 return
  end
  local pawn=pc.Pawn
  if not inWorld(pawn) or pawn:GetAddress()~=S.owner or pawn.bIsDead==true or pawn.IsDead==true or pawn.HasBeenKilled==true then suspend("possession") return end
  local view=pc:GetViewTarget()
  if not valid(view) or view:GetAddress()~=S.owner then suspend("camera") return end
  S.world=w S.pawn=pawn
  local hud=S.bearing and not S.row
  local move=S.live and now>=(S.glideDue or 0)
  if move or hud then
   local pos=pawn:K2_GetActorLocation()
   if move then S.glideDue=now+.012 glide(pos) end
    if state~=S then return end
   if hud and valid(S.world) then bearing(pc,pos) end
  end
 end
 if state~=S then return end
 if enabled and S.job and not S.paused and valid(S.pawn) and valid(S.world)
    and S.workDone~=S.stepNo then
  if not S.ignored then refreshTeam() end
  if S~=state or not S.ignored then return end
  advance()
 end
 if state~=S then return end
 local st=S.hintState
 if st and st.pillStart and not S.cleanUp and st.labels then
  local ok,err=pcall(Hint.motion,st,now)
  if not Hint.current(st) then return end
  if not ok or err==false then
   st.broken=true st.pillStart=nil st.replay=nil st.parts=nil
   S.hint=nil
  end
 end
 if S.fx and #S.fx>0 and not S.cleanUp then
  if not slowTick and not (enabled and not S.paused and S.owner) then
   local w=alive(pc) and pc:GetWorld()
   if not valid(w) or w:GetAddress()~=S.worldId or not valid(w.PersistentLevel) or w.PersistentLevel:GetAddress()~=S.rootId then
    detachWorld() slow=-1 return
   end
  end
  frame()
 end
end
local retryAt,running=0,false
local function pass(f,t)
 local before,route,live,walk=S,S.route,S.live,S.walk
 local start=os.clock()
 local good,e=pcall(f,t)
 if f==step then before.ignored=nil end
 if before~=S then return end
 if good and f==step then
  local cost=os.clock()-start
  if cost>=.008 and start>=(S.costDue or 0) then
   S.costDue=start+5
   local mode=S.row and "menu" or S.friend and "team" or enabled and "route" or S.hintState and "hints" or "idle"
   log("slow step "..math.floor(cost*1000+.5).."ms "..mode.." "..(S.job and "search" or S.live and "line" or "update"))
  end
 end
 if not good then
  -- A transient dispatch failure in UE4SS can interrupt an ordinary
  -- redraw. Keep its already verified markers for ONE tick only. Do not
  -- resume a half-completed search, or call UE again on the error stack.
  if before==S and route and route==S.route and not S.job and not S.paused and live and
     not S.blocked and tostring(e):find("has no instance inside lua_instances",1,true) and
     (not S.transient or os.clock()-S.transient>2) then
   S.transient=os.clock() S.drawFrom=nil S.urgent=true slow=-1
   S.live=live S.walk=walk retryAt=S.transient+.03
   log("retry draw")
   return
  end
  -- A failed UE4SS out-parameter conversion leaves the current search
  -- incomplete. Never resume its closure, or call back into UE on unwind.
  stopPlan()
  S.walk=nil S.base=nil S.paused=true S.cleanUp="retry" S.candidates=nil S.kindAddr=nil
  savedPC=nil system=nil mathlib=nil
  retryAt=os.clock()+.55 slow=-1
  if lastError~=tostring(e) then lastError=tostring(e) log(lastError) end
 end
end
local function update()
 local now=os.clock()
 -- One pawn tick per character on a listen server. Collapse same-frame
 -- callbacks without forcing 90/120/144 Hz displays down to a divisor.
 local active=S.row or S.bearing or (S.hintState and S.hintState.pillStart) or (S.fx and #S.fx>0)
 local cadence=(active or S.job) and .003 or (S.live and .006 or .014)
 if not running and now>=retryAt and now-previous>=cadence and not U.loading() then
  running=true previous=now
  local ok=pcall(pass,step,now)
  running=false
  if not ok then retryAt=now+.55 slow=-1 end
 end
end
-- UE4SS keys Blueprint hooks by their full name chain. Travel can change
-- the UFunction address without removing the original registration.
local bound
-- Passive, post-event diagnostics. Observe the game instance's own
-- Blueprint callbacks if loaded. No session data or remote address is read.
local diagnostics
do
 local base="/Game/MainMenu/Blueprints/BP_MyGameInstance.BP_MyGameInstance_C:"
 local seen,attempts,again={},0,0
 local failures={[0]="NetDriverAlreadyExists","NetDriverCreateFailure","NetDriverListenFailure",
  "ConnectionLost","ConnectionTimeout","FailureReceived","OutdatedClient","OutdatedServer",
  "PendingConnectionFailure","NetGuidMismatch","NetChecksumMismatch"}
 local function value(x)
  if type(x)=="number" or type(x)=="boolean" then return x end
  if x~=nil then return x:get() end
 end
 local function failure(_,kind,server)
  local success,n=pcall(value,kind)
  local yes,b=pcall(value,server)
  local role=yes and (b==true and "server" or b==false and "client") or "unknown"
  if success and type(n)=="number" and n>=0 and n<256 then
   log("session error "..n.." "..(failures[n] or "unknown").." role="..role)
  else log("session error unknown role="..role) end
 end
 local function bind(name,callback)
  if seen[name] then return end
  local path=base..name
  if valid(StaticFindObject(path)) then
   RegisterHook(path,callback)
   seen[name]=true
  end
 end
 diagnostics=function()
  if (seen.HandleNetworkError and seen.JoinServerSession) or attempts>=10 or os.clock()<again then return end
  attempts=attempts+1 again=os.clock()+1
  pcall(bind,"HandleNetworkError",failure)
  pcall(bind,"JoinServerSession",function() log("session join requested") end)
 end
end
local function connect()
 savedPC=nil slow=-1
 diagnostics()
 local path="/Game/Game/BPCharacter_Demo.BPCharacter_Demo_C:ReceiveTick"
 if not bound and valid(StaticFindObject(path)) then
  RegisterHook(path,update)
  bound=true
  log("bound "..path)
 end
end
-- A map replacement invalidates all actor, HUD, hint, search and texture references.
-- Do not invoke any engine methods on a wrapper belonging to the outgoing map.
local function onTravel(stage)
 if stage=="pre" and S.map and S.routeInstance and S.routeInstance~=0 then
  U.routeResume={map=S.map,instance=S.routeInstance,on=enabled}
 elseif stage=="post" and U.routeResume and not U.routeResume.expires and not U.routeResume.post then
  -- Frontends may have no character tick. Bind the token to the actual
  -- post-load world before Gate.view can skip that world entirely.
  local pending=U.routeResume
  pending.post=os.clock()
  pcall(ExecuteInGameThread,function()
   if U.routeResume~=pending or Gate.waiting or os.clock()-pending.post>.45 then return end
   pcall(function()
    local vp=H.GetGameViewportClient()
    local w=valid(vp) and vp:GetWorld()
    if valid(w) and valid(w.PersistentLevel) and w:GetFName():ToString()==pending.map then
     pending.worldId=w:GetAddress()
     pending.rootId=w.PersistentLevel:GetAddress()
    end
   end)
  end)
 else
  U.routeResume=nil
 end
 local r=U.restartToken
 U.restartToken=nil
 if stage==nil and r and os.clock()<=r.expires and Gate.epoch==r.epoch+1
   and Gate.world~=r.from and Gate.level~=r.root then
  r.epoch=Gate.epoch
  if Gate.map=="TransitionLevel" and not r.via then
   r.via=true U.restartToken=r
  elseif Gate.map==r.map then
   r.worldId=Gate.world r.rootId=Gate.level
   U.routeResume=r
  end
 end
 S={}
 enabled=false savedPC=nil system=nil mathlib=nil slow=-1 retryAt=0 previous=-2
 U.held=nil U.pollDue=nil U.suppress=nil U.untilKey=nil
 U.set("ETBGuideMenuOpen",false)
 U.set("ETBGaiaSettingsRequested",false)
 U.set("ETBGaiaPanelRequested",false)
end
Gate.onSwitch=onTravel
if RegisterLoadMapPreHook then pcall(RegisterLoadMapPreHook,function() onTravel("pre") end) end
if RegisterLoadMapPostHook then pcall(RegisterLoadMapPostHook,function() onTravel("post") end) end
RegisterHook("/Script/Engine.PlayerController:ClientRestart",function(context)
 -- ClientRestart runs before a possession change is complete. Avoid any
 -- reflected call on its argument. The next tick resolves the local pawn.
 S.teamDue=nil
 if Gate.busy() then return end
 if context then
  local good,remote=pcall(function()
   local pc=context:get()
   return not valid(pc) or pc:GetAddress()~=Gate.controller
  end)
  if not good or remote then return end
 end
 S.kindAddr=nil
 if enabled and S.owner then S.paused=true S.cleanUp="restart" S.resumeAt=nil stopPlan() end
 if os.clock()>=retryAt then pass(connect) else slow=-1 end
end)
-- The engine clock also ticks in menus. Use one persistent game-thread
-- timer, avoiding a worker that queues a fresh Lua call during travel.
local readyAfter=os.clock()+3.0
LoopInGameThreadWithDelay(450,function()
 local now=os.clock()
 if not running and now>=readyAfter and now>=retryAt and now-previous>.32 and not U.loading() then
  pass(connect)
  update()
 end
 return false
end)
log("ready ground 9.14")

-- Per-frame UObjects never cross Lua states. Only current-world scalar snapshots
-- and named operations are shared. Do not deserialize code from other mods.
do
 U.modern=true
 local last,request,warning,due="",nil,0,0
 local function enc(value)
  return (tostring(value or ""):gsub("[|%c]"," "))
 end
 local function keyInfo()
  U.set("MMKeys",table.concat(U.value,"|"))
 end
 local function bind(cmd)
  local i,k,yes=cmd:match("^bind:(%d+):(%w+):([01])$")
  i=tonumber(i)
  if not i or i<1 or i>10 or (k=="LeftMouseButton" and i~=7) then return end
  S.edit=i
  U.choose(k,yes=="1")
  local reply=S.confirm and ("confirm:"..S.confirm) or S.note or "无法设置该按键"
  S.edit=nil S.note=nil S.confirm=nil S.saved=nil
  keyInfo()
  return reply
 end
 local function apply(cmd)
  if cmd:sub(1,5)=="bind:" then return bind(cmd) end
  local row,sign=cmd:match("^route:([1-4]):([+-])$")
  row=tonumber(row)
  if not row or not S.targets then return end
  if row==2 and not enabled and #S.targets==0 then
   enabled=true S.refresh=true return "已开启自动寻路，正在寻找目标"
  end
  S.row=row
  local success,why=pcall(change,sign=="+" and 1 or -1,false)
  S.row=nil S.slide=nil
  if not success then error(why) end
 end
 -- Send the same checked prefix the player sees on the ground. Join it at
 -- the real solver segment and retain the remaining turns and elevations.
 local function plot(pawn)
  local line,safe=S.route,S.safe
  if not pawn or not enabled or not S.live or S.blocked or S.paused or S.cleanUp
     or S.missingAt or S.gClosed or S.preview or S.drawPath~=line
     or type(line)~="table" or #line<2 or not safe or not S.mapNext then return "","","" end
  local from=pawn:K2_GetActorLocation()
  local z=(S.base or safe[1]).Z
  local pts={}
  local function add(p)
   if not Route.point(p) then return end
   local x,y,d=p.X-from.X,p.Y-from.Y,p.Z-z
   if math.abs(x)>2000000 or math.abs(y)>2000000 or math.abs(d)>2000000 then return end
   local q=math.floor(x+.5)..":"..math.floor(y+.5)..":"..math.floor(d+.5)
   if q~=pts[#pts] then pts[#pts+1]=q end
   return true
  end
  for k=S.headIndex or 2,#safe do
   if not add(safe[k]) then return "","","" end
  end
  local complete=not line.interim
  for i=S.mapNext,#line do
   if #pts>=768 then complete=false break end
   if not add(line[i]) then return "","","" end
  end
  return table.concat(pts,","),("%.0f:%.0f:%.0f"):format(from.X,from.Y,from.Z),complete and "1" or "0"
 end
 local winterFrame
 local function publish(token,pc)
  local t=S.targets and S.targets[S.choice or 1]
  local name,metres,idx="","",""
  if enabled and t then
   name=t.title or label(t.name or "") or "目标"
   local d=(S.dest==t.id and S.remaining) or t.d
   if d then metres=tostring(math.min(9999,math.floor(d/100+.5))) end
   if S.selected then idx=S.choice.."/"..#S.targets end
  end
  local mate=""
  local pawn=pc.Pawn
  if not alive(pawn) or not inWorld(pawn) then return end
  local players={}
  if inWorld(S.pawn) and S.pawn:GetAddress()==pawn:GetAddress() then players=teammates() end
  if S.friend then
   mate="同步中"
   for _,m in ipairs(players) do
    if m.id==S.friend then
     mate="队友 "..m.index
     local other=S.ignored and S.ignored[m.index]
     if inWorld(other) and valid(other.PlayerState) then
      local ok,title=pcall(function()return other.PlayerState:GetPlayerName()end)
      if ok and type(title)=="string" and title~="" then mate=title end
     end
     metres=tostring(math.floor(dist(m.pos,pawn:K2_GetActorLocation())/100+.5))
     name=mate
    end
   end
  end
  local hint=""
  if hintsOn and hintMenuText then
   local ok,v=pcall(hintMenuText)
   if ok and type(v)=="string" and v~="等待中" then hint=v end
  end
  local points,origin,complete=plot(pawn)
  local previous=winterFrame
  winterFrame=nil
  if S.map=="LD_WinterPark" and enabled and not S.friend and t and S.dest==t.id and
     S.route and S.live and S.safe and not S.paused and not S.cleanUp and not S.blocked
     and not S.preview and not S.repair and not S.gClosed and not S.missingAt then
   if points~="" and S.route.winterLeg==t.id then
    winterFrame={id=t.id,token=token,at=os.clock(),world=S.worldId,level=S.rootId}
   elseif points=="" and S.urgent and not S.drawPath and previous and
      previous.id==t.id and previous.token==token and previous.world==S.worldId and
      previous.level==S.rootId and os.clock()-previous.at<=.21 then
    -- An already displayed prefix was extended between two render ticks.
    -- A single retry preserves the real draw/route identity check.
    due=0
    return
   end
  end
  local leg=points~="" and S.route and S.route.interim and (S.route.hint or "分段引导") or ""
  if enabled and S.map=="LD_WinterPark" and not S.friend and t and S.dest==t.id and points=="" then
   leg=Route.winterHint(t) or (S.job and "正在规划路线" or "")
   if leg=="靠近娃娃" or leg=="检查出口" then metres="" end
  end
  local q=S.cave
  if enabled and not S.friend and t and q and t.id==q.id and S.dest==t.id and q.path and q.path.interim then
   if q.gate or q.stop or q.done or points~="" then
    leg=q.path.hint or q.hint or "分段引导"
    -- No actionable distance while walking through a threshold. In
    -- particular, the height of a door hit is not remaining travel.
    if not S.remaining or not S.live or q.descending or q.waiting or leg=="等门开启" then
     metres=""
    elseif metres=="0" then metres="<1" end
   end
  end
  local data=table.concat({token,enabled and "1" or "0",hintsOn and "1" or "0",enc(name),enc(metres),
    enc(idx),enc(mate),tostring(#players),enc(hint),points,tostring(#(S.targets or {})),origin,complete,enc(leg)},"|")
  if data~=last then U.set("MMRoute",data) last=data end
 end
 local function updateLink()
  local token=U.get("MMActive")
  if not token or token=="" then last="" request=nil due=0 winterFrame=nil return end
  if Gate.busy() then return end
  local pc=controller(true)
  if not pc or not U.current(pc) or U.chat(.15) then return end
  local owner=Gate.world.."/"..Gate.level.."/"..pc:GetAddress()
  if token:sub(1,#owner+1)~=owner.."#" then return end
  local state=S
  local task=U.get("MMRouteCmd")
  if task and task~="" and task~=request and task:match("^([^|]+)")==token then
   request=task winterFrame=nil
   local verb=task:match("^[^|]+|%d+|(.+)$")
   if verb then
    local response=apply(verb)
    if S~=state then return end
    U.set("MMRouteAck",task.."|"..enc(response))
   end
   due=0
  end
  if U.get("MMPage")==2 and os.clock()>=due then
   due=os.clock()+.14
   publish(token,pc)
  end
 end
 LoopInGameThreadWithDelay(42,function()
  local yes,why=pcall(updateLink)
  if not yes and os.clock()>warning then log("route menu: "..tostring(why)) warning=os.clock()+6 end
  return false
 end)
 keyInfo()
 log("Mimi native route link ready")
end

-- Hotel entrance. BP_Painting.Index is zero based, in ascending age order.
-- Read the four live puzzle actors. Their art, names and spawn order can vary.
do
 local mods=debug.getinfo(1,"S").source:gsub("\\","/"):match("^@(.+/)[^/]+/[^/]+/[^/]+$")
 local art=mods and mods.."MMSHost/Scripts/Mimi/portrait_"
 local function current(st)
  return S.portraits==st and not Gate.busy() and S.worldId==Gate.world and S.rootId==Gate.level
 end
 local function close(st)
  if not current(st) then return end
  local ui=st.ui
  st.ui=nil st.badges=nil
  if valid(ui) then ui:RemoveFromParent() end
 end
 local function mount(st,pc)
  local lib=StaticFindObject("/Script/UMG.Default__WidgetBlueprintLibrary")
  local cls=StaticFindObject("/Game/UI/WB_SimpleNonModalMessageQueueDisplay.WB_SimpleNonModalMessageQueueDisplay_C")
  local loader=StaticFindObject("/Script/Engine.Default__KismetRenderingLibrary")
  local image=StaticFindObject("/Script/UMG.Image")
  if not (current(st) and valid(lib) and valid(cls) and valid(loader) and valid(image)) then return end
  local ui=lib:Create(S.world,cls,pc)
  if not current(st) or not valid(ui) then return end
  st.ui=ui
  st.badges={}
  ui:AddToViewport(8900)
  if not current(st) or not valid(ui) then return end
  local tree=ui.WidgetTree
  local root=valid(tree) and tree.RootWidget
  if not valid(root) or not root.AddChildToCanvas then close(st) return end
  ui:SetVisibility(3)
  root:SetVisibility(3)
  for i=1,4 do
   local texture=loader:ImportFileAsTexture2D(S.world,art..i..".png")
   if not current(st) then return end
   assert(valid(texture),"missing portrait "..i)
   local o=H.GetGameplayStatics():SpawnObject(image,root)
   if not current(st) then return end
   assert(valid(o) and valid(root),"portrait image")
   local slot=root:AddChildToCanvas(o)
   if not current(st) then return end
   assert(valid(o) and valid(slot),"portrait slot")
   o:SetVisibility(1)
   o:SetBrushFromTexture(texture,false)
   st.badges[i]={o=o,slot=slot,texture=texture}
  end
  return true
 end
 local function discover(st)
  local cls=StaticFindObject("/Game/Interactables/BP_Painting.BP_Painting_C")
  if not valid(cls) then return end
  local actors={}
  H.GetGameplayStatics():GetAllActorsOfClass(S.world,cls,actors)
  if not current(st) or #actors~=4 then return end
  local frames,manager={},nil
  for _,ref in ipairs(actors) do
   local a=ref.IsValid and ref or ref:get()
   if not inWorld(a) or not inWorld(a.PaintingManager) then return end
   if manager and a.PaintingManager:GetAddress()~=manager:GetAddress() then return end
   manager=a.PaintingManager
   local n=a.Index
   if type(n)~="number" or n<0 or n>3 or n%1~=0 or frames[n+1] then return end
   -- The local Y axis points into the lobby for both frame meshes.
   local p=copy(a:K2_GetActorLocation())
   local right=copy(a:GetActorForwardVector())
   local normal=copy(a:GetActorRightVector())
   frames[n+1]={a=a,at=p,normal=normal,right=right,ignore={a}}
  end
  if #frames~=4 or not inWorld(manager) or not inWorld(manager.LobbyDoor) or not current(st) then return end
  st.door=manager.LobbyDoor
  st.frames=frames
 end
 local function hide(b)
  if b and b.shown then
   if valid(b.o) then b.o:SetVisibility(1) end
   b.shown=false
  end
 end
 local function pause(st,now,delay)
  if not current(st) then return end
  st.next=now+delay
  for _,b in ipairs(st.badges or {}) do hide(b) end
 end
 local function place(b,x,y,w,h,dpi)
  assert(valid(b.o) and valid(b.slot),"expired portrait")
  x,y=math.floor(x-w*.5+.5)/dpi,math.floor(y-h*.5+.5)/dpi
  w,h=w/dpi,h/dpi
  if x~=b.x or y~=b.y then b.slot:SetPosition({X=x,Y=y}) b.x=x b.y=y end
  if w~=b.w or h~=b.h then b.slot:SetSize({X=w,Y=h}) b.w=w b.h=h end
  if not b.shown then b.o:SetVisibility(3) b.shown=true end
 end
 local function project(st,f,pc,pawn,eye,dim,scale)
  if f.a.bHidden or f.a.IsOn then return end
  local p,n,r=f.at,f.normal,f.right
  local d=dist(eye,p)
  local front=(eye.X-p.X)*n.X+(eye.Y-p.Y)*n.Y
  if d>1460 or front<math.max(18,d*.19) then return end
  local mid={}
  if not pc:ProjectWorldLocationToScreen(p,mid,false) then return end
  -- Attach to the lower moulding, clear of the face and the centre button.
  local w=math.floor(math.max(34,scale*math.max(43,math.min(78,32+9200/d)))+.5)
  local h=math.floor(w*1.125+.5)
  -- Keep a visible badge on its original side while the camera turns.
  local side=f.side or (mid.X>dim.X*.81 and -1 or 1)
  local corner=v(p.X+side*31*r.X,p.Y+side*31*r.Y,p.Z-31)
  local xy={}
  if not pc:ProjectWorldLocationToScreen(corner,xy,false) then return end
  local x=mid.X+side*math.max(w*.55,side*(xy.X-mid.X)+w*.15)
  local y=xy.Y
  if x<w*.48 or x>dim.X-w*.48 or y<h*.48 or y>dim.Y-h*.48 then return end
  -- The wall collision extends 12-13 cm in front of the canvas. Stop at
  -- its near surface on each sight line. Marble pillars can occlude a corner.
  local function blocked(point)
   if not current(st) then return true end
   return st.system:LineTraceSingle(pawn,eye,lerp(eye,point,1-15/front),0,false,f.ignore,0,{},true,zero,zero,0)
  end
  if blocked(p) or blocked(corner) then return end
  f.side=side
  return x,y,w,h
 end
 local function draw(st,now)
  local pc=controller(true)
  if not current(st) then return end
  if not U.current(pc) then pause(st,now,.12) return end
  if st.owner and st.owner~=pc:GetAddress() then close(st) end
  st.owner=pc:GetAddress()
  if st.failed then close(st) st.frames=nil st.failed=nil end
  if not hintsOn then close(st) return end
  if S.row or S.hint or pc.bShowMouseCursor or (U.get("MMActive") or "")~="" then
   pause(st,now,.08) return
  end
  local pawn,cam,view=pc.Pawn,pc.PlayerCameraManager,pc:GetViewTarget()
  if not inWorld(pawn) or not inWorld(cam) or not valid(view) or view:GetAddress()~=pawn:GetAddress()
    or pawn.bIsDead==true or pawn.IsDead==true or pawn.HasBeenKilled==true then pause(st,now,.12) return end
  if not st.frames then discover(st) end
  if not current(st) then return end
  if not st.frames or not inWorld(st.door) then st.frames=nil pause(st,now,.65) return end
  if st.door.IsDoorOpen then close(st) st.next=now+1 return end
  if not valid(st.layout) then st.layout=StaticFindObject("/Script/UMG.Default__WidgetLayoutLibrary") end
  if not valid(st.system) then st.system=H.GetKismetSystemLibrary() end
  if not valid(st.layout) or not valid(st.system) then pause(st,now,.12) return end
  local dim=st.layout:GetViewportSize(S.world)
  local dpi=st.layout:GetViewportScale(S.world)
  if not dim or dim.X<180 or dim.Y<144 or not dpi or dpi<=0 then pause(st,now,.1) return end
  local scale=math.min(dim.X/1600,dim.Y/900)
  local eye=copy(cam:GetCameraLocation())
  local any=false
  for i,f in ipairs(st.frames) do
   if not current(st) then return end
   if not inWorld(f.a) or f.a.Index~=i-1 then st.frames=nil pause(st,now,.4) return end
   local x,y,w,h=project(st,f,pc,pawn,eye,dim,scale)
   if not current(st) then return end
   if x then
    if not valid(st.ui) or not st.ui:IsInViewport() then
     if not mount(st,pc) then pause(st,now,.55) return end
    end
    place(st.badges[i],x,y,w,h,dpi)
    any=true
   else
    f.side=nil
    if st.badges then hide(st.badges[i]) end
   end
  end
  st.next=now+(any and 0 or .04)
 end
 LoopInGameThreadWithDelay(7,function()
  if not art or S.map~="Hotel" or S.cleanUp=="travel" or Gate.busy() then return false end
  local now=os.clock()
  local st=S.portraits
  if not st then st={next=0} S.portraits=st end
  if now>=st.next and (hintsOn or st.ui) then
   local ok,why=pcall(draw,st,now)
   if not ok and current(st) then
    st.failed=true st.next=now+1
    pcall(pause,st,now,1)
    if not st.warned then log("portrait "..tostring(why)) st.warned=true end
   end
  end
  return false
 end)
end

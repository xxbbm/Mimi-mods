-- Embedded once in each affected Lua state by build.ps1. Only scalar IDs
-- survive a tick. A load is complete only after Post, never on a timer.
local Gate={epoch=0,waiting=false,untilTime=0}
local function valid(o) return o and o:IsValid() end
local function invalidate(waiting)
 Gate.waiting=waiting
 Gate.epoch=Gate.epoch+1
 Gate.untilTime=os.clock()+.45
 Gate.world,Gate.level,Gate.map=nil,nil,nil
 Gate.controller,Gate.state,Gate.owner=nil,nil,nil
end
if type(RegisterLoadMapPostHook)=="function" then
 local hooked=pcall(RegisterLoadMapPostHook,function() invalidate(false) end)
 if hooked and type(RegisterLoadMapPreHook)=="function" then
  pcall(RegisterLoadMapPreHook,function() invalidate(true) end)
 end
end
function Gate.busy()
 return Gate.waiting or os.clock()<Gate.untilTime
end
-- Resolve from the local viewport first. The old world's controller and
-- even its PlayerState can still report IsValid during seamless travel.
function Gate.view(H,lobby,host)
 if Gate.busy() then return end
 local vp=H.GetGameViewportClient()
 if not valid(vp) then return end
 local w=vp:GetWorld()
 if not valid(w) or not valid(w.PersistentLevel) then return end
 local wid,lid=w:GetAddress(),w.PersistentLevel:GetAddress()
 if wid~=Gate.world or lid~=Gate.level then
  local replaced=Gate.world~=nil
  local sameWorld=wid==Gate.world
  Gate.world,Gate.level,Gate.map=wid,lid,w:GetFName():ToString()
  Gate.controller,Gate.state,Gate.owner=nil,nil,nil
  if replaced then
   Gate.epoch=Gate.epoch+1
   -- The host panel has its own persistent-level change handler. As long as
   -- the world is identical it must validate the local owner and release
   -- input there, before discarding the old UI. Never do this across worlds.
   if not (sameWorld and Gate.syncLevel) then
    Gate.untilTime=os.clock()+.45
    if Gate.onSwitch then Gate.onSwitch() end
    return
   end
  end
 end
 local name=Gate.map
 if not name or name:find("MainMenu",1,true) or name:find("Splash",1,true)
   or name:find("Transition",1,true) or (not lobby and name=="Lobby") then return end
 -- On network clients the menu can become a pending client before map
 -- load. IsLoading is also true on some fully active client worlds.
 if host and not valid(w.AuthorityGameMode) then return end
 local gs=w.GameState
 if not valid(gs) then return end
 local stat=H.GetGameplayStatics()
 if not valid(stat) then return end
 local pc=stat:GetPlayerController(vp,0)
 if not valid(pc) then return end
 local pw=pc:GetWorld()
 if not valid(pw) or pw:GetAddress()~=wid then return end
 if pc.Player~=nil and not valid(pc.Player) then return end
 local ps=pc.PlayerState
 if not valid(ps) then return end
 local sw=ps:GetWorld()
 if not valid(sw) or sw:GetAddress()~=wid or ps.bIsInactive==true then return end
 local gw=gs:GetWorld()
 if not valid(gw) or gw:GetAddress()~=wid then return end
 local cid,sid,oid=pc:GetAddress(),gs:GetAddress(),ps:GetAddress()
 if Gate.controller~=cid or Gate.state~=sid or Gate.owner~=oid then
  local replaced=Gate.controller~=nil
  Gate.controller,Gate.state,Gate.owner=cid,sid,oid
  if replaced then
   Gate.epoch=Gate.epoch+1
   Gate.untilTime=os.clock()+.15
   return
  end
 end
 if Gate.busy() or pc:IsActorBeingDestroyed() or not pc:IsLocalPlayerController() then return end
 if host and not pc:HasAuthority() then return end
 return pc,w,gs,ps,vp
end
return Gate

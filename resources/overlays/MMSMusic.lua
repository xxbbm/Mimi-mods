-- B通压了 for Escape the Backrooms. Local audio only.
local H=require("UEHelpers")
local Gate = require("MimiTravel")
local function log(s) print("[B通压了] "..s.."\n") end
local folder=debug.getinfo(1,"S").source:match("^@(.+[\\/])")
local function loadAudio(symbol)
 if not folder then return end
 local lib=folder.."ETBLastAudio.dll"
 local f=package.loadlib(lib,symbol)
 if f then return f end
 -- Windows ANSI DLL loader fallback for the Chinese mod folder.
 local alt=lib:gsub("B通压了","\066\205\168\209\185\193\203")
 return package.loadlib(alt,symbol)
end
local play,stop=loadAudio("playSong"),loadAudio("stopSong")
if not play or not stop then log("Audio unavailable. Skipping player checks.") return end
local function valid(o) return o and o:IsValid() end
local me,world,roster
local played,armed,missing,dead,stable=false,false,{},{},0
local lastError
local function report(err)
 local msg=tostring(err)
 if msg~=lastError then lastError=msg log(msg) end
end
local function silence()
 if not played then return end
 played=false
 local ok,err=pcall(stop)
 if not ok then report(err) end
end
local function reset()
 silence()
 if not world then return end
 me,world,roster=nil,nil,nil
 armed,missing,dead,stable=false,{},{},0
end
local function present(a,w)
 if not valid(a) then return false end
 if a.GetWorld then
  local other=a:GetWorld()
  if not valid(other) or other:GetAddress()~=w:GetAddress() then return false end
 end
 return not (a.IsActorBeingDestroyed and a:IsActorBeingDestroyed())
end
local function state(pawn,character,w)
 if not valid(pawn) then return "missing" end
 if not present(pawn,w) then return "unknown" end
 if pawn:GetFullName():lower():find("spectator",1,true) then return "spectator" end
 if not pawn:IsA(character) then return "unknown" end
 local deadFlag=pawn.bIsDead
 if deadFlag==true then return "dead" end
 if deadFlag==false then return "live" end
 return "unknown"
end
local function tick()
 local p,w,gs,own=Gate.view(H,false,false)
 if not p then reset() return end
 if not present(own,w) or not present(gs,w) then reset() return end
 local rosterArray=gs.PlayerArray
 local count=rosterArray and #rosterArray or 0
 if count<2 or count>32 then reset() return end
 local id=own:GetAddress()
 local key=table.concat({Gate.epoch,w:GetAddress(),w.PersistentLevel:GetAddress(),gs:GetAddress(),p:GetAddress()},":")
 local players,ids={},{}
 for i=1,count do
  local ps=rosterArray[i]
  if not present(ps,w) or ps.bIsInactive==true then reset() return end
  local addr=ps:GetAddress()
  if players[addr] then reset() return end
  ids[i]=addr
  players[addr]=ps
 end
 if not players[id] then reset() return end
 table.sort(ids)
 local sig=table.concat(ids,":")
 if key~=world or id~=me or sig~=roster then
  reset()
  world,me,roster=key,id,sig
  -- Join, leave and reconnect replicate in stages. Never read PawnPrivate
  -- on the first sample of a roster, or treat that sample as a death.
  return
 end
 local character=StaticFindObject("/Script/Engine.Character")
 if not valid(character) or state(p.Pawn,character,w)~="live" then reset() return end
 local allGone,otherLive=true,false
 for addr,ps in pairs(players) do
  if addr~=me then
   local st=state(ps.PawnPrivate,character,w)
   if st=="live" then
    otherLive=true
    dead[addr]=false
    missing[addr]=0
   elseif st=="dead" or st=="spectator" then
    dead[addr]=true
   elseif st=="missing" and dead[addr]==false then
    -- Require twelve consecutive quarter-second observations after seeing
    -- this teammate alive. Any roster change invalidates the sequence.
    missing[addr]=(missing[addr] or 0)+1
    if missing[addr]>=12 then dead[addr]=true end
   elseif st=="unknown" then
    -- Non-character puzzle pawns and possession hand-offs are ambiguous.
    -- Do not keep playing on a stale death flag or count a later disconnect.
    if dead[addr] then
     dead[addr]=nil
     silence()
    end
    missing[addr]=0
    allGone=false
   end
   if not dead[addr] then allGone=false end
  end
 end
 if otherLive then
  silence()
  armed=true
  stable=0
 elseif not allGone then stable=0
 elseif armed and not played then
  stable=stable+1
  if stable>=2 then
   armed=false
   local ok,err=pcall(play)
   if not ok then report(err) return end
   played=true
   log("Last alive / "..count)
  end
 end
end
-- Both the travel reset and sampling run on the game thread. A poll
-- uses only this frame's references and is never queued by a worker.
if RegisterLoadMapPreHook then pcall(RegisterLoadMapPreHook,reset) end
if RegisterLoadMapPostHook then pcall(RegisterLoadMapPostHook,reset) end
LoopInGameThreadWithDelay(250,function()
 if Gate.busy() then return false end
 local ok,err=pcall(tick)
 if not ok then reset() report(err) end
 return false
end)
log("Ready (game-thread timer)")

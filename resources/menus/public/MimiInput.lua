-- Embedded in the menu, guide and rifle. Never retain widgets or input
-- objects across frames. All comparisons are local to the current viewport.
local Input={}
local function valid(o) return o and o:IsValid() end
local function here(o,worldId)
 if not valid(o) then return false end
 local world=o:GetWorld()
 return valid(world) and world:GetAddress()==worldId
end
local editors={"EditableText","EditableTextBox","MultiLineEditableText","MultiLineEditableTextBox"}
function Input.editing(worldId)
 -- Only on a shortcut edge. A lobby button can have focus too, so checking
 -- HasFocusedDescendants on the entire lobby would block ordinary shortcuts.
 for _,name in ipairs(editors) do
  for _,e in ipairs(FindAllOf(name) or {}) do
   if here(e,worldId) and (e:HasKeyboardFocus() or e:HasFocusedDescendants()) then return true end
  end
 end
 return false
end
local panels={"UI_Inventory_C","WB_RdYmCustonChat_C","WB_Chat_C"}
function Input.blocked(worldId,controllerId)
 -- The game's inventory uses a custom cursor. bShowMouseCursor can stay
 -- false while dragging items, even though the panel owns all input.
 for _,name in ipairs(panels) do
  for _,w in ipairs(FindAllOf(name) or {}) do
   if here(w,worldId) then
    local owner=w:GetOwningPlayer()
    if not controllerId or not valid(owner) or owner:GetAddress()==controllerId then
     if name=="UI_Inventory_C" then
      if w:IsInViewport() and w:IsVisible() then return true end
     elseif w:HasKeyboardFocus() or w:HasFocusedDescendants() then return true end
    end
   end
  end
 end
 return false
end
local function snapshot()
 local settings=StaticFindObject("/Script/Engine.Default__InputSettings")
 if not valid(settings) then return end
 local actions,axes=settings.ActionMappings,settings.AxisMappings
 if #actions==0 or #axes==0 then return end
 local state={used={},inventory={}}
 for i=1,#actions do
  local a=actions[i]
  local key=a.Key.KeyName:ToString()
  state.used[key]=true
  if a.ActionName:ToString()=="Inventory" and not (a.bShift or a.bCtrl or a.bAlt or a.bCmd) then
   state.inventory[key]=true
  end
 end
 for i=1,#axes do state.used[axes[i].Key.KeyName:ToString()]=true end
 return state
end
function Input.mappings()
 -- Some older engines expose no mapping arrays. Keep the requested keys
 -- in that case. Read on open, key edits, equipment changes and resume.
 local success,state=pcall(snapshot)
 if success then return state end
end
local alternatives={"T","U","G","H","J","L"}
function Input.reload(state,requested,keys)
 if not state or not state.inventory[requested] then return requested end
 local taken={}
 for _,key in pairs(keys) do taken[key]=true end
 for _,key in ipairs(alternatives) do
  if not state.used[key] and not taken[key] then return key end
 end
 -- No safe alternative. Leave the inventory in control until the user
 -- selects another shortcut in the shop. Never rewrite their INI files.
 return nil
end
return Input

-- MMSJDY | Escape the Backrooms | Triple ESC to restart the current story level
-- Uses the same action as the pause menu. Never send a server command or load a map.
local H = require("UEHelpers")
local WINDOW, LOCKOUT = 1.0, 3.0
local lastKey, serial = -1, 0
local sequence, unlockAt = nil, 0

local function valid(x)
    return x and x:IsValid()
end

-- Read the local controller again after every key. Do not retain Unreal objects
-- across a menu close, a map transition or a respawn.
local function context()
    local viewport = H.GetGameViewportClient()
    local statics = H.GetGameplayStatics()
    if not valid(viewport) or not valid(statics) then return end
    local pc = statics:GetPlayerController(viewport, 0)
    if not valid(pc) or not pc:IsLocalPlayerController() or not pc:HasAuthority() then return end
    local world = pc:GetWorld()
    if not valid(world) or not valid(world.AuthorityGameMode) then return end
    local gi = world.OwningGameInstance
    -- In The Hub the same button means Return to Lobby.
    if not valid(gi) or gi.CurrentMode ~= 0 then return end
    local difficulty = gi.Difficulty
    if difficulty ~= 0 and difficulty ~= 1 then return end
    local panel = pc.SettingsUI_Ref
    if not valid(panel) or panel.IsMenu ~= false or panel.IsLobby ~= false then return end
    if not panel:GetIsEnabled() then return end
    return panel, world:GetAddress(), pc:GetAddress()
end

local function allowed(panel)
    if panel.IsClosingMenu ~= false or not panel:IsVisible() then return false end
    local restart = panel.WB_Button_RestartGame_C_0
    if not valid(restart) or not restart:IsVisible() or not restart:GetIsEnabled() then return false end
    local button = restart.Button
    if not valid(button) or not button:IsVisible() or not button:GetIsEnabled() then return false end
    local confirm = panel.W_Confirmation
    if not valid(confirm) or confirm:IsVisible() or panel:IsConfirmationWindowOpen() ~= false then return false end
    return valid(panel.ManualRestartLevel)
end

local function inspect(t, id)
    if id ~= serial then return end
    if t < unlockAt or os.clock() - t > 0.22 then sequence = nil return end
    local panel, world, pc = context()
    if not panel then sequence = nil return end
    local prior = sequence
    sequence = nil
    if prior and (prior.world ~= world or prior.pc ~= pc or t - prior.start > WINDOW) then
        prior = nil
    end
    -- Require the game to have opened, closed, and actually reopened its menu.
    -- Key repeat with a stationary menu cannot act like three presses.
    if not panel:IsInViewport() then
        if prior and not prior.closed and panel.IsClosingMenu == true then
            prior.closed = true
            sequence = prior
        end
        return
    end
    if not allowed(panel) then return end
    if not prior or not prior.closed then
        sequence = {start = t, pc = pc, world = world}
        return
    end
    unlockAt = os.clock() + LOCKOUT
    print("[MMSRestart] Triple ESC -> ManualRestartLevel\n")
    panel:ManualRestartLevel()
end

local function pressed()
    local t = os.clock()
    if t - lastKey < 0.04 then return end
    lastKey = t
    serial = serial + 1
    local id = serial
    -- The game may be paused. Give the normal ESC handler time to update the UI.
    ExecuteWithDelay(24, function()
        ExecuteInGameThread(function()
            local ok, err = pcall(inspect, t, id)
            if not ok then
                sequence = nil
                print("[MMSRestart] Quick restart skipped: " .. tostring(err) .. "\n")
            end
        end)
    end)
end

RegisterKeyBind(Key.ESCAPE, pressed)


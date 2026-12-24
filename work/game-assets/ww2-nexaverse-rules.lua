-- Nexaverse client rules, extracted from the user-supplied launcher. PERSEUS writes this file to
-- %LOCALAPPDATA%/s2x/data/ui_scripts/mp/perseus_nexaverse/__init__.lua before the game
-- starts. This PERSEUS-managed installation retains these rules. Other S2x
-- launches using this same runtime directory also load these rules.
-- Rules: player name, unlock-all removed, class customization, direct server join,
-- High supply-drop rarity (cg_lootRarityScale 3, the highest value the game accepts),
-- aim assist, 100,000 CoD Points, quick access buttons
-- (Create a Class, Open Supply Drop, Go to HQ), the vote menu (VOTE NEXT MATCH
-- button on the lobby screen and in the in-match pause menu: game mode and map
-- buttons that send the /vote chat vote), the in-match pause menu buttons
-- (EDIT CLASS, VOTE NEXT MATCH), the XP badge (TRIPLE XP, or QUAD XP for proven
-- legit players with 50 or more completed Nexaverse matches, plus the prestige
-- bonus; on the Christmas event server 6x event XP stacks on the 3x/4x base),
-- the prestige name tag ([P1] to [P9], [MP] at Master Prestige), the Master
-- Prestige badge, the prestige report chat line that unlocks the reserved slot
-- at prestige 5, bonus supply drop crates at the end of each completed
-- Multiplayer match (1 crate per prestige level), weapon prestige rewards
-- (2 crates per weapon prestige level), division prestige rewards (3 crates
-- per division prestige level), anti-cheat rules and the Perseus welcome
-- message with the Discord link.
if _G.__nexaverse_rules_loaded then return end
_G.__nexaverse_rules_loaded = true

-- __NEXAVERSE_NAME_BLOCK__
-- __NEXAVERSE_CONNECT_BLOCK__

-- Server browser: only the Nexaverse VPS servers are shown, and every live Nexaverse
-- server appears at once. The launcher writes the allowed server hosts and addresses
-- and starter rows from the gate URL and the live server list. S2x still probes the
-- favorite servers in the background, then its live rows replace the starter rows.
-- Headquarters (private HQ) entries stay in the HQ browser only.
local nv_allowed_server_hosts = {}
local nv_allowed_server_addresses = {}
local nv_browser_servers = {}
-- __NEXAVERSE_SERVERS_BLOCK__
local function nv_server_address_allowed(address)
    if type(address) ~= "string" then return false end
    local key = string.lower(address)
    if nv_allowed_server_addresses[key] then return true end
    local host = string.match(key, "^([^:]+):")
    return host ~= nil and nv_allowed_server_hosts[host] == true
end
local function nv_zombies_mode()
    if type(Engine) ~= "table" or type(Engine.IsZombiesMode) ~= "function" then return false end
    local ok, value = pcall(Engine.IsZombiesMode)
    return ok and value == true
end
local function nv_copy_server(entry)
    local copy = {}
    for key, value in pairs(entry) do copy[key] = value end
    return copy
end
local function nv_merge_server_list(servers)
    local out = {}
    local positions = {}
    if type(servers) == "table" then
        for _, server in ipairs(servers) do
            if type(server) == "table" then
                if server.headquarters == true or nv_server_address_allowed(server.address) then
                    out[#out + 1] = server
                    if type(server.address) == "string" then
                        positions[string.lower(server.address)] = #out
                    end
                end
            end
        end
    end
    local mode = nv_zombies_mode() and "zm" or "mp"
    for _, entry in ipairs(nv_browser_servers) do
        if type(entry) == "table" and entry.mode == mode and entry.online == true
            and nv_server_address_allowed(entry.address) then
            local key = string.lower(entry.address)
            local position = positions[key]
            if position == nil then
                out[#out + 1] = nv_copy_server(entry)
                positions[key] = #out
            elseif out[position].online ~= true then
                out[position] = nv_copy_server(entry)
            end
        end
    end
    return out
end
local nv_snapshot_wrapper = nil
local function nv_install_server_filter()
    if type(Lobby) ~= "table" or type(Lobby.GetServerSnapshot) ~= "function" then return end
    if Lobby.GetServerSnapshot == nv_snapshot_wrapper then return end
    local orig_snapshot = Lobby.GetServerSnapshot
    local wrapped = function(...)
        local snapshot = orig_snapshot(...)
        if type(snapshot) ~= "table" then snapshot = {} end
        local ok, merged = pcall(nv_merge_server_list, snapshot.servers)
        if ok and type(merged) == "table" then snapshot.servers = merged end
        return snapshot
    end
    nv_snapshot_wrapper = wrapped
    Lobby.GetServerSnapshot = wrapped
end
local nv_join_wrapper = nil
local function nv_join_allowed_address(address)
    if type(address) ~= "string" or not string.match(address, "^%d+%.%d+%.%d+%.%d+:%d+$") then return false end
    if not nv_server_address_allowed(address) then return false end
    if type(Engine) ~= "table" or type(Engine.Exec) ~= "function" then return false end
    local ok = pcall(Engine.Exec, "connect " .. address)
    return ok
end
local function nv_install_join_wrapper()
    if type(Lobby) ~= "table" or type(Lobby.JoinServerAddress) ~= "function" then return end
    if Lobby.JoinServerAddress == nv_join_wrapper then return end
    local orig_join = Lobby.JoinServerAddress
    local wrapped = function(address)
        local ok, result = pcall(orig_join, address)
        if ok and result then return result end
        if nv_join_allowed_address(address) then return true end
        if ok then return result end
        return false
    end
    nv_join_wrapper = wrapped
    Lobby.JoinServerAddress = wrapped
end
local function nv_install_browser_wrappers()
    pcall(nv_install_server_filter)
    pcall(nv_install_join_wrapper)
end
nv_install_browser_wrappers()

-- Proven legit player flag and completed Nexaverse match count. Nexaverse.exe
-- replaces the marker line below with the values from the join gate (the server
-- manager counts completed matches from games.log).
local nv_quad_eligible = false
local nv_legit_matches = 0
-- __NEXAVERSE_LEGIT_BLOCK__
local nv_legit_matches_needed = 50

-- Prestige starter pack. Every prestige level shows a tag before the in-game
-- name: [P1] to [P9] for prestige 1 to 9 and [MP] for Master Prestige (the
-- highest prestige level the game accepts). The launcher injects the clean base
-- name below; the tag only changes the in-game name dvar, so the join pass keeps
-- the clean base name. The total in-game name stays within 35 bytes (the S2x name
-- limit, cut on a character boundary), and the server manager ignores the tag
-- when it checks passes and match counts.
local nv_base_name = ""
-- __NEXAVERSE_PRESTIGE_BLOCK__
local nv_name_max_length = 35
local nv_last_name_dvar = nil
local nv_master_prestige_fallback = 10
local function nv_rank_play_mode()
    if type(CoD) ~= "table" or type(CoD.PlayMode) ~= "table" then return nil end
    if nv_zombies_mode() then return CoD.PlayMode.Zombies end
    return CoD.PlayMode.Core
end
local function nv_master_prestige_level()
    local value = nv_master_prestige_fallback
    pcall(function()
        if type(Rank) == "table" and type(Rank.GetMasterPrestigeLevel) == "function" then
            local mode = nv_rank_play_mode()
            if mode == nil then return end
            local number = tonumber(Rank.GetMasterPrestigeLevel(mode))
            if number and number >= 1 then value = math.floor(number) end
        end
    end)
    return value
end
local function nv_is_master_prestige(prestige)
    return prestige >= nv_master_prestige_level()
end
local function nv_prestige_tag(prestige)
    if prestige <= 0 then return "" end
    if nv_is_master_prestige(prestige) then return "[MP] " end
    return "[P" .. tostring(prestige) .. "] "
end
-- Drops a UTF-8 character that the byte cut left incomplete.
local function nv_trim_incomplete_utf8(text)
    while #text > 0 do
        local lead = #text
        while lead > 1 do
            local b = string.byte(text, lead)
            if b and b >= 0x80 and b <= 0xBF then lead = lead - 1 else break end
        end
        local b = string.byte(text, lead)
        local need = 1
        if b and b >= 0xF0 then need = 4 elseif b and b >= 0xE0 then need = 3 elseif b and b >= 0xC0 then need = 2 end
        if (#text - lead + 1) >= need then return text end
        text = string.sub(text, 1, lead - 1)
    end
    return ""
end
-- Cuts to the S2x name limit (35 bytes) like the game does, on a character boundary.
local function nv_cut_name_bytes(text, maxBytes)
    if #text <= maxBytes then return text end
    return nv_trim_incomplete_utf8(string.sub(text, 1, maxBytes))
end
local function nv_update_name_tag(prestige)
    if nv_base_name == "" then return end
    if not (Engine and type(Engine.SetDvarString) == "function") then return end
    local display = nv_prestige_tag(prestige) .. nv_base_name
    display = nv_cut_name_bytes(display, nv_name_max_length)
    if display == nv_last_name_dvar then return end
    local ok = pcall(Engine.SetDvarString, "name", display)
    if ok then
        nv_last_name_dvar = display
        if _G.__nexaverse_debug and print then print("[Nexaverse] name tag: " .. display) end
    end
end

-- XP multiplier: base 3x for every player; proven legit players (50 or more
-- completed Nexaverse matches) get 4x. Every prestige level adds a permanent
-- +10% XP on top. On the Christmas event server the server sets the client dvar
-- nv_christmas_event to 1: the 6x event modifier then stacks on the 3x/4x base
-- for rank, weapon and division XP (18x, or 24x for proven legit players). The
-- multiplier goes to nexaverse_xp.gsc through the dvar nv_xp_scale. The badge
-- shows the same values.
local nv_badge_labels = {}
local nv_last_xp_scale = nil
local nv_last_prestige = nil
local nv_last_event = nil
local nv_christmas_event_mult = 6
local nv_xp_scale_cap = 64
local function nv_current_prestige()
    local value = 0
    pcall(function()
        if type(Engine) ~= "table" or type(Engine.GetPlayerData) ~= "function" then return end
        if CoD == nil or CoD.StatsGroup == nil then return end
        local controller = Engine.GetFirstActiveController and Engine.GetFirstActiveController() or 0
        local group = CoD.StatsGroup.Ranked
        local key = "prestige"
        if type(Engine.IsZombiesMode) == "function" and Engine.IsZombiesMode() then
            group = CoD.StatsGroup.Coop
            key = "prestigeLevel"
        end
        local number = tonumber(Engine.GetPlayerData(controller, group, key))
        if number and number > 0 then value = math.floor(number) end
    end)
    return value
end
local function nv_xp_base()
    if nv_quad_eligible then return 4 end
    return 3
end
local function nv_christmas_event_active()
    if type(Engine) ~= "table" or type(Engine.GetDvarFloat) ~= "function" then return false end
    local value = 0
    pcall(function() value = tonumber(Engine.GetDvarFloat("nv_christmas_event")) or 0 end)
    if value < 0.5 then return false end
    -- The event server sends 1. Apply the event multiplier only during a match
    -- (or its pause menu), not while a frontend menu is open.
    local root = Engine.GetLuiRoot and Engine.GetLuiRoot() or nil
    if not root then return true end
    local menu = nil
    pcall(function()
        if root.flowManager and root.flowManager.menuInfoStack then
            local info = LUI.FlowManager.GetTopMenuInfo(root.flowManager.menuInfoStack)
            menu = info and info.menu or nil
        end
    end)
    if menu == nil then return true end
    local id = string.lower(tostring(menu.id or ""))
    return string.find(id, "pause", 1, true) ~= nil
end
local function nv_xp_scale_now()
    local base = nv_xp_base()
    local prestige = nv_current_prestige()
    local event = nv_christmas_event_active()
    local event_mult = 1
    if event then event_mult = nv_christmas_event_mult end
    local scale = base * event_mult * (1 + 0.10 * prestige)
    if scale > nv_xp_scale_cap then scale = nv_xp_scale_cap end
    return scale, base, prestige, event
end
local function nv_badge_text()
    local scale, base, prestige, event = nv_xp_scale_now()
    local text
    if event then
        text = "CHRISTMAS 6X EVENT  -  6X ON " .. tostring(base) .. "X = " .. tostring(base * nv_christmas_event_mult) .. "X XP"
    elseif base >= 4 then
        text = "QUAD XP  -  4X ACTIVE"
    else
        local left = nv_legit_matches_needed - nv_legit_matches
        if left < 0 then left = 0 end
        text = "TRIPLE XP  -  3X ACTIVE  -  " .. tostring(left) .. " LEGIT MATCHES TO 4X"
    end
    if prestige > 0 then
        if nv_is_master_prestige(prestige) then
            text = text .. "  |  MASTER PRESTIGE  +" .. tostring(prestige * 10) .. "% XP"
        else
            text = text .. "  |  PRESTIGE " .. tostring(prestige) .. "  +" .. tostring(prestige * 10) .. "% XP"
        end
    end
    return text
end
local function nv_refresh_badge_text()
    local text = nv_badge_text()
    for _, label in pairs(nv_badge_labels) do
        pcall(function() label:setText(text, 0) end)
    end
end

local function nv_key(name)
    return type(name) == "string" and string.lower(name) or ""
end

-- Unlock-all is fully disabled in the Nexaverse launcher: S2x Unlocks tab and menu
-- are removed and the unlock dvars cannot be turned on.
local nv_set_bool = Engine and Engine.SetDvarBool or nil
local nv_unlock_dvars = {
    cg_unlockall_items = true,
    cg_unlockall_loot = true,
    cg_unlimited_zm_consumables = true,
}
local function nv_force_unlock_off()
    if not nv_set_bool then return end
    pcall(nv_set_bool, "cg_unlockall_items", false)
    pcall(nv_set_bool, "cg_unlockall_loot", false)
    pcall(nv_set_bool, "cg_unlimited_zm_consumables", false)
end
nv_force_unlock_off()

if Engine then
    if type(Engine.SetDvarBool) == "function" then
        local orig_set_bool = Engine.SetDvarBool
        Engine.SetDvarBool = function(name, value, ...)
            if nv_unlock_dvars[nv_key(name)] then
                nv_force_unlock_off()
                return
            end
            return orig_set_bool(name, value, ...)
        end
    end

    local function nv_blocked_command(command)
        if type(command) ~= "string" then return false end
        local cmd = string.lower(command)
        -- Anti-cheat: no unlock commands, no permanent progression unlocks, no
        -- direct player stat edits (rank, prestige, XP, stats upload) and no
        -- unlock-all or rarity dvar changes from the console.
        if string.find(cmd, "unlock", 1, true) then return true end
        if string.find(cmd, "setplayerdata", 1, true) then return true end
        if string.find(cmd, "uploadstats", 1, true) then return true end
        if string.find(cmd, "cg_unlockall", 1, true) then return true end
        if string.find(cmd, "cg_unlimited_zm", 1, true) then return true end
        if string.find(cmd, "cg_lootrarity", 1, true) then return true end
        if string.find(cmd, "nv_christmas_event", 1, true) then return true end
        return false
    end
    local function nv_wrap_exec(fname)
        if type(Engine[fname]) ~= "function" then return end
        local orig_exec = Engine[fname]
        Engine[fname] = function(command, ...)
            if nv_blocked_command(command) then return end
            return orig_exec(command, ...)
        end
    end
    nv_wrap_exec("Exec")
    nv_wrap_exec("ExecNow")
end

-- HQ supply-drop rarity (High) and aim assist stay on. Supply drops: keep
-- cg_lootRarityScale at 3, the highest value the game accepts. The game engine
-- rejects values above 3, so this is the top setting. Other scripts cannot
-- change it.
local nv_loot_rarity = 3
local nv_set_float_orig = Engine and Engine.SetDvarFloat or nil
local nv_set_float_ours = false
local function nv_force_loot_rarity()
    if not nv_set_float_orig then return end
    nv_set_float_ours = true
    pcall(nv_set_float_orig, "cg_lootRarityScale", nv_loot_rarity)
    nv_set_float_ours = false
end
if Engine and type(Engine.SetDvarFloat) == "function" then
    Engine.SetDvarFloat = function(name, value, ...)
        local key = nv_key(name)
        if key == "cg_lootrarityscale" and not nv_set_float_ours then
            nv_force_loot_rarity()
            return
        end
        return nv_set_float_orig(name, value, ...)
    end
end
nv_force_loot_rarity()
if Engine and type(Engine.SetDvarBool) == "function" then
    pcall(Engine.SetDvarBool, "sv_allowAimAssist", true)
end

-- Sends the XP multiplier to nexaverse_xp.gsc through the dvar nv_xp_scale and
-- updates the badge when the multiplier or the prestige level changes.
-- Engine.SetDvarFloat cannot make a new dvar: the console command "set" makes
-- nv_xp_scale, and the game rule reads it with getdvarfloat.
local function nv_set_xp_dvar(scale)
    local text
    if scale == math.floor(scale) then text = string.format("%d", scale) else text = string.format("%.2f", scale) end
    if Engine and type(Engine.Exec) == "function" then
        pcall(Engine.Exec, "set nv_xp_scale " .. text)
    end
    local got = nil
    if Engine and type(Engine.GetDvarFloat) == "function" then
        local ok, value = pcall(Engine.GetDvarFloat, "nv_xp_scale")
        if ok then got = tonumber(value) end
    end
    return got ~= nil and math.abs(got - scale) < 0.05
end
local function nv_update_xp_scale()
    local scale, base, prestige, event = nv_xp_scale_now()
    pcall(nv_update_name_tag, prestige)
    if nv_last_xp_scale ~= scale then
        if nv_set_xp_dvar(scale) then nv_last_xp_scale = scale end
    end
    if prestige ~= nv_last_prestige or event ~= nv_last_event then
        nv_last_prestige = prestige
        nv_last_event = event
        nv_refresh_badge_text()
    end
end
nv_update_xp_scale()

-- Class customization: all custom class slots are usable at rank 1. Weapons,
-- attachments, perks and loot still unlock through normal play; unlock-all stays off.
if type(Cac) == "table" then
    if type(Cac.IsCustomClassLocked) == "function" then
        Cac.IsCustomClassLocked = function() return false end
    end
    if type(Cac.IsCustomClassDlcLocked) == "function" then
        Cac.IsCustomClassDlcLocked = function() return false end
    end
end

local function nv_is_unlocks_menu(name)
    if type(name) ~= "string" then return false end
    return string.find(string.lower(name), "s2x_unlocks", 1, true) == 1
end

local function nv_strip_unlocks_tab(menu)
    if menu == nil then return end
    local tab = nil
    pcall(function() tab = menu.S2xUnlocksTab end)
    if tab == nil then return end
    pcall(function() if menu.removeElement then menu:removeElement(tab) end end)
    pcall(function() if tab.close then tab:close() end end)
    pcall(function() if tab.setVisible then tab:setVisible(false) end end)
    pcall(function() if tab.setAlpha then tab:setAlpha(0) end end)
    -- Keep menu.S2xUnlocksTab set so the S2x unlock patch does not add the tab again.
end

-- 100,000 CoD Points: when the hub menu opens, top the CP balance up to 100,000
-- so the player can open supply drops from the start. If the balance cannot be
-- read, grant 100,000 once per game launch.
local function nv_read_cod_points(controller)
    local fn = Engine and Engine.Inventory_GetCurrencyBalance
    if type(fn) ~= "function" then return nil end
    local attempts = {
        function() return fn(controller, 2) end,
        function() return fn(2, controller) end,
        function() return fn(2) end,
        function() return fn(controller) end,
    }
    for _, call in ipairs(attempts) do
        local ok, value = pcall(call)
        if ok then
            local number = tonumber(value)
            if number ~= nil and number >= 0 and number < 1000000000 then return number end
        end
    end
    return nil
end

local nv_points_attempts = 0
local nv_points_last_try = nil
local function nv_top_up_cod_points(controller)
    controller = controller or 0
    local target = 100000
    local balance = nv_read_cod_points(controller)
    -- The balance already shows 100,000 or more: nothing to add.
    if balance ~= nil and balance >= target then return end
    -- When the balance can be read, try up to 3 top-ups (5 seconds apart) until it
    -- reaches 100,000, for example when the first grant ran before the inventory
    -- was ready. When it cannot be read, grant 100,000 once per game launch.
    if balance == nil and nv_points_attempts >= 1 then return end
    if nv_points_attempts >= 3 then return end
    local now = (os and os.time and os.time()) or nil
    if now and nv_points_last_try and now - nv_points_last_try < 5 then return end
    local amount = target
    if balance ~= nil then amount = math.floor(target - balance) end
    if amount <= 0 then return end
    nv_points_attempts = nv_points_attempts + 1
    nv_points_last_try = now
    if Engine and type(Engine.Exec) == "function" then
        pcall(Engine.Exec, "giveCurrency 2 " .. tostring(amount))
        if print then
            print("[Nexaverse] cod points top-up: balance=" .. tostring(balance) .. " grant=" .. tostring(amount)
                .. " attempt=" .. tostring(nv_points_attempts))
        end
    end
end

-- Nexaverse quick access on the hub menu: Create a Class, Open Supply Drop, Go to HQ.
local function nv_log(message)
    if print then print("[Nexaverse] " .. tostring(message)) end
end

-- Main-menu welcome panel: replace the stock "Welcome back, Soldier!" text with
-- the Perseus welcome message and the Discord link for issue reports. The stock
-- text comes from the packed UI localization, so catch it when the UI sets it.
local nv_welcome_title = "Welcome to Perseus!"
local nv_welcome_body = "We hope you enjoy the product.\n\nIf you have any issues, report them in our Discord server: https://discord.gg/Uyf7dde4s"
local function nv_welcome_text(text)
    if type(text) ~= "string" then return text end
    local low = string.lower(text)
    local has_title = string.find(low, "welcome back", 1, true) ~= nil and string.find(low, "soldier", 1, true) ~= nil
    local has_body = string.find(low, "roll up your sleeves", 1, true) ~= nil
        or string.find(low, "new content, events or activities", 1, true) ~= nil
        or string.find(low, "get back to the front lines", 1, true) ~= nil
    if has_title and has_body then
        if _G.__nexaverse_debug then nv_log("welcome replaced (title+body)") end
        return nv_welcome_title .. "\n\n" .. nv_welcome_body
    end
    if has_title then
        if _G.__nexaverse_debug then nv_log("welcome replaced (title)") end
        return nv_welcome_title
    end
    if has_body then
        if _G.__nexaverse_debug then nv_log("welcome replaced (body)") end
        return nv_welcome_body
    end
    return text
end
if LUI and LUI.UIText and type(LUI.UIText.setText) == "function" then
    local nv_orig_set_text = LUI.UIText.setText
    LUI.UIText.setText = function(self, text, ...)
        local ok, replaced = pcall(nv_welcome_text, text)
        if ok and replaced ~= nil then text = replaced end
        return nv_orig_set_text(self, text, ...)
    end
end

local function nv_menu_builder_exists(name)
    local builders = LUI and LUI.MenuBuilder and LUI.MenuBuilder.m_types_build
    return type(builders) == "table" and type(builders[name or ""]) == "function"
end

-- Open the class loadout editor (the screen with the division, weapon, basic
-- training, lethal and special slots). divisions_edit_loadout is the builder the
-- Soldier tab opens; division_select_menu is its fallback list screen.
local function nv_open_division_select(controller)
    if type(ACTIONS) ~= "table" or type(ACTIONS.OpenMenu) ~= "function" then return end
    local candidates = { "divisions_edit_loadout", "mp_loadout_select", "fte_division_select_menu", "division_select_menu", "divisions_select_menu", "loadout_select_menu" }
    local function nv_open_first()
        for _, name in ipairs(candidates) do
            if nv_menu_builder_exists(name) then
                ACTIONS.OpenMenu(name, false, controller)
                return true
            end
        end
        return false
    end
    if nv_open_first() then return end
    -- In-match LUI builds only some menus at start. Load the stock loadout editor
    -- module on demand, then open it.
    pcall(function() package.loaded["s2.divisions_edit_loadout"] = nil end)
    local loaded, err = pcall(require, "s2.divisions_edit_loadout")
    if _G.__nexaverse_debug then nv_log("load divisions_edit_loadout -> " .. tostring(loaded) .. " " .. tostring(err)) end
    if nv_open_first() then return end
    ACTIONS.OpenMenu("divisions_edit_loadout", false, controller)
end

-- The real top menu (the first stack entry). Do not pass the includePopups flag:
-- S2x patches call GetTopMenuInfo with one argument, and the second form returns
-- nil while a pause page or an error popup is open on the same stack.
local function nv_top_menu()
    local root = Engine and Engine.GetLuiRoot and Engine.GetLuiRoot() or nil
    if not root then return nil end
    local menu = nil
    pcall(function()
        if root.flowManager and root.flowManager.menuInfoStack then
            local info = LUI.FlowManager.GetTopMenuInfo(root.flowManager.menuInfoStack)
            menu = info and info.menu or nil
        end
    end)
    return menu
end

-- Runs callback once the hub menu is the top menu again. The hub also treats a
-- click as a press on its focused tile, which can open another menu (for example
-- the server browser) before our handler runs; leave that menu and retry.
local function nv_when_hub_top(callback, tries)
    tries = tries or 1
    local root = Engine and Engine.GetLuiRoot and Engine.GetLuiRoot() or nil
    local foreground = root and root.persistentForeground
    if not foreground then return end
    pcall(function()
        local timer = LUI.UITimer.new(200, { name = "nv_hub_wait_tick" }, nil, false, false, false, false)
        timer.timerEventTarget = timer
        timer:addEventHandler("nv_hub_wait_tick", function()
            pcall(function() timer:close() end)
            local top = nv_top_menu()
            if top and string.lower(tostring(top.id or "")) ~= "hub_menu" then
                pcall(function() LUI.FlowManager.RequestLeaveMenu(top) end)
                if tries < 20 then nv_when_hub_top(callback, tries + 1) end
            else
                callback()
            end
        end)
        foreground:addElement(timer)
    end)
end

local function nv_open_supply_drop()
    nv_when_hub_top(function()
        local foreground = PersistentForeground
        if foreground and type(foreground.ShowSupplyDropWidget) == "function" then
            local ok, err = pcall(foreground.ShowSupplyDropWidget)
            if _G.__nexaverse_debug then nv_log("ShowSupplyDropWidget -> " .. tostring(ok) .. " " .. tostring(err)) end
        elseif _G.__nexaverse_debug then
            nv_log("ShowSupplyDropWidget unavailable on " .. type(foreground))
        end
    end)
end

local function nv_debug_probe()
    if not _G.__nexaverse_debug then return end
    local foreground = PersistentForeground
    local keys = {}
    pcall(function()
        for k, v in pairs(foreground) do
            local key = string.lower(tostring(k))
            if string.find(key, "supply", 1, true) or string.find(key, "drop", 1, true)
                or string.find(key, "server", 1, true) or string.find(key, "browser", 1, true)
                or string.find(key, "hub", 1, true) or string.find(key, "open", 1, true)
                or string.find(key, "show", 1, true) or string.find(key, "loot", 1, true)
                or string.find(key, "widget", 1, true) then
                keys[#keys + 1] = tostring(k) .. ":" .. type(v)
            end
        end
    end)
    table.sort(keys)
    nv_log("foreground keys (" .. type(foreground) .. "): " .. table.concat(keys, ", "))
end

local function nv_open_hq(controller)
    if type(ACTIONS) == "table" and type(ACTIONS.OpenMenu) == "function" then
        ACTIONS.OpenMenu("s2x_hq_browser", false, controller)
    end
end

local function nv_run_action(label, action)
    nv_log(label .. " clicked")
    local ok, err = pcall(action)
    if not ok then nv_log(label .. " failed: " .. tostring(err)) end
end

-- Hub buttons get raw mouse events with root coordinates (about 517.6 pixels
-- per unit on a 1920x1080 screen). The hub's own mouse focus only knows its
-- stock tiles, so the quick buttons check the pointer themselves.
local nv_mouse_scale = 517.63
local function nv_point_in_rect(event, rect)
    local x, y = tonumber(event.x), tonumber(event.y)
    return x ~= nil and y ~= nil and x >= rect.x1 and x <= rect.x2 and y >= rect.y1 and y <= rect.y2
end

local function nv_hub_is_top()
    local top = nv_top_menu()
    return top ~= nil and string.lower(tostring(top.id or "")) == "hub_menu"
end

-- Controller navigation helpers. Every focusable button is linked to its nearest
-- button in each direction, so the D-pad and the left stick move focus in a grid.
local function nv_nav_apply(entries)
    local list = {}
    for _, entry in ipairs(entries or {}) do
        if entry and entry.button then list[#list + 1] = entry end
    end
    for _, entry in ipairs(list) do
        local button = entry.button
        pcall(function()
            if type(button.initNavTables) == "function" then button:initNavTables() end
        end)
    end
    local directions = { left = { -1, 0 }, right = { 1, 0 }, up = { 0, -1 }, down = { 0, 1 } }
    for _, entry in ipairs(list) do
        local ex = (entry.x1 + entry.x2) * 0.5
        local ey = (entry.y1 + entry.y2) * 0.5
        local nav = {}
        for dir_name, d in pairs(directions) do
            local best, best_score = nil, nil
            for _, other in ipairs(list) do
                if other ~= entry then
                    local ox = (other.x1 + other.x2) * 0.5
                    local oy = (other.y1 + other.y2) * 0.5
                    local dx, dy = ox - ex, oy - ey
                    local forward = dx * d[1] + dy * d[2]
                    if forward > 8 then
                        local side = math.abs(dx * d[2] - dy * d[1])
                        local score = forward + side * 1.5
                        if best == nil or score < best_score then
                            best = other.button
                            best_score = score
                        end
                    end
                end
            end
            nav[dir_name] = best
        end
        pcall(function() entry.button.navigation = nav end)
    end
end

local function nv_nav_root()
    if LUI and type(LUI.UIGenericNavigator) == "table" and type(LUI.UIGenericNavigator.new) == "function" then
        local ok, menu = pcall(function()
            return LUI.UIGenericNavigator.new({
                left = 0, right = 0, top = 0, bottom = 0,
                leftAnchor = true, rightAnchor = true, topAnchor = true, bottomAnchor = true,
            })
        end)
        if ok and menu then return menu end
    end
    return LUI.UIElement.new({
        left = 0, right = 0, top = 0, bottom = 0,
        leftAnchor = true, rightAnchor = true, topAnchor = true, bottomAnchor = true,
    })
end

local function nv_focus_first_later(menu_id)
    local root = Engine and Engine.GetLuiRoot and Engine.GetLuiRoot() or nil
    local foreground = root and root.persistentForeground or nil
    if not foreground then return end
    pcall(function()
        local timer = LUI.UITimer.new(80, { name = "nv_focus_tick" }, nil, false, false, false, false)
        timer.timerEventTarget = timer
        timer:addEventHandler("nv_focus_tick", function()
            pcall(function() timer:close() end)
            local top = nv_top_menu()
            if top and tostring(top.id or "") == menu_id and type(top.__nv_focus_first) == "function" then
                pcall(top.__nv_focus_first)
            end
        end)
        foreground:addElement(timer)
    end)
end

local function nv_gamepad_is_down(element, event)
    if type(event) ~= "table" then return false end
    if event.down == true then return true end
    local down = false
    pcall(function() down = CONDITIONS.IsButtonDown(element, event) == true end)
    return down
end

local function nv_gamepad_is_alt(element, event)
    if type(event) ~= "table" then return false end
    local alt1 = (type(LuaButton) == "table" and LuaButton.alt1) or "button_alt1"
    local alt2 = (type(LuaButton) == "table" and LuaButton.alt2) or "button_alt2"
    local button = event.button
    if button == alt1 or button == alt2 or button == "alt1" or button == "alt2" then return true end
    local alt = false
    pcall(function() alt = CONDITIONS.ButtonAltOne(element, event) == true or CONDITIONS.ButtonAltTwo(element, event) == true end)
    return alt
end

local function nv_gamepad_alt_pressed(element, event)
    return nv_gamepad_is_down(element, event) and nv_gamepad_is_alt(element, event)
end

-- ---- Vote menu (Perseus launcher only) ----
-- Players open a vote menu from the lobby screen or the pause menu and click a
-- gamemode and a map instead of typing /vote commands. The clicks send the same
-- /vote chat text to the server, so the existing server vote rules count them.
local nv_vote_map_labels = {
    mp_shipment_s2 = "Shipment 1944", mp_aachen_v2 = "Aachen", mp_london = "London Docks",
    mp_carentan_s2 = "Carentan", mp_prague = "Anthropoid", mp_d_day = "Pointe du Hoc",
    mp_flak_tower = "Flak Tower", mp_forest_01 = "Ardennes Forest", mp_gibraltar_02 = "Gibraltar",
    mp_stalingrad = "Stalingrad", mp_france_village = "Sainte Marie du Mont", mp_v2_rocket_02 = "V2",
    mp_egypt_02 = "Egypt", mp_house = "Groesten Haus", mp_paris_s2 = "Occupation",
    mp_dunkirk = "Dunkirk", mp_carentan_s2_winter = "Winter Carentan", mp_fuhrerbunker = "Chancellery",
    mp_tank_graveyard_2 = "Excavation", mp_battleship_2 = "USS Texas", mp_airship = "Airship",
    mp_market_garden = "Market Garden", mp_monte_cassino_v2 = "Monte Cassino", mp_canon_farm = "Canon Farm",
    mp_wolfslair = "Wolf's Lair", mp_sandbox_01 = "Sandbox",
    mp_raid_cobra = "Operation Breakout", mp_raid_d_day = "War Mode: D-Day", mp_raid_bulge = "War Mode: Bulge",
    mp_raid_aachen = "War Mode: Aachen", mp_raid_dlc2 = "War Mode DLC 2", mp_raid_dlc3 = "War Mode DLC 3",
    mp_raid_dlc4 = "War Mode DLC 4", mp_egypt_02_dogfight = "Egypt Dogfight", mp_mountain_dogfight = "Mountain Dogfight",
}
local nv_vote_modes = {
    { gt = "war", label = "Team Deathmatch", maps = { "mp_forest_01", "mp_battleship_2", "mp_flak_tower", "mp_d_day", "mp_france_village", "mp_market_garden", "mp_dunkirk", "mp_airship", "mp_tank_graveyard_2", "mp_sandbox_01", "mp_wolfslair" } },
    { gt = "dom", label = "Domination", maps = { "mp_aachen_v2", "mp_london", "mp_flak_tower", "mp_gibraltar_02", "mp_d_day", "mp_shipment_s2", "mp_carentan_s2", "mp_stalingrad", "mp_carentan_s2_winter", "mp_sandbox_01" } },
    { gt = "dm", label = "Free-for-All", maps = { "mp_aachen_v2", "mp_london", "mp_gibraltar_02", "mp_shipment_s2", "mp_carentan_s2", "mp_house", "mp_paris_s2", "mp_flak_tower", "mp_fuhrerbunker", "mp_sandbox_01" } },
    { gt = "conf", label = "Kill Confirmed", maps = { "mp_aachen_v2", "mp_london", "mp_battleship_2", "mp_gibraltar_02", "mp_france_village", "mp_shipment_s2", "mp_prague", "mp_monte_cassino_v2", "mp_fuhrerbunker", "mp_sandbox_01" } },
    { gt = "hp", label = "Hardpoint", maps = { "mp_shipment_s2", "mp_aachen_v2", "mp_london", "mp_gibraltar_02", "mp_flak_tower", "mp_carentan_s2", "mp_d_day", "mp_france_village", "mp_carentan_s2_winter", "mp_sandbox_01" } },
    { gt = "sd", label = "Search and Destroy", maps = { "mp_carentan_s2", "mp_london", "mp_gibraltar_02", "mp_aachen_v2", "mp_paris_s2", "mp_prague", "mp_wolfslair", "mp_v2_rocket_02", "mp_carentan_s2_winter", "mp_sandbox_01" } },
    { gt = "ctf", label = "Capture the Flag", maps = { "mp_aachen_v2", "mp_london", "mp_gibraltar_02", "mp_flak_tower", "mp_france_village", "mp_d_day", "mp_shipment_s2", "mp_egypt_02", "mp_tank_graveyard_2", "mp_sandbox_01" } },
    { gt = "sr", label = "Search and Rescue", maps = { "mp_carentan_s2", "mp_london", "mp_gibraltar_02", "mp_aachen_v2", "mp_paris_s2", "mp_prague", "mp_wolfslair", "mp_v2_rocket_02", "mp_fuhrerbunker" } },
    { gt = "demo", label = "Demolition", maps = { "mp_carentan_s2", "mp_london", "mp_gibraltar_02", "mp_aachen_v2", "mp_paris_s2", "mp_market_garden", "mp_dunkirk", "mp_france_village", "mp_tank_graveyard_2" } },
    { gt = "ball", label = "Gridiron", maps = { "mp_shipment_s2", "mp_aachen_v2", "mp_london", "mp_airship", "mp_battleship_2", "mp_gibraltar_02", "mp_d_day", "mp_house", "mp_fuhrerbunker", "mp_sandbox_01" } },
    { gt = "twar", label = "Momentum", maps = { "mp_airship", "mp_forest_01", "mp_battleship_2", "mp_flak_tower", "mp_d_day", "mp_france_village", "mp_market_garden", "mp_canon_farm", "mp_tank_graveyard_2" } },
    { gt = "gun", label = "Gun Game", maps = { "mp_shipment_s2", "mp_house", "mp_aachen_v2", "mp_carentan_s2", "mp_london", "mp_gibraltar_02", "mp_carentan_s2_winter", "mp_sandbox_01" } },
    { gt = "infect", label = "Infected", maps = { "mp_shipment_s2", "mp_aachen_v2", "mp_london", "mp_carentan_s2", "mp_gibraltar_02", "mp_france_village", "mp_fuhrerbunker", "mp_sandbox_01" } },
    { gt = "prop", label = "Prop Hunt", maps = { "mp_shipment_s2", "mp_aachen_v2", "mp_london", "mp_carentan_s2", "mp_france_village", "mp_house", "mp_tank_graveyard_2" } },
    { gt = "undead", label = "Hordepoint", maps = { "mp_shipment_s2", "mp_aachen_v2", "mp_london", "mp_carentan_s2", "mp_gibraltar_02", "mp_d_day", "mp_carentan_s2_winter" } },
    { gt = "relic", label = "Relic of the Undead", maps = { "mp_aachen_v2", "mp_london", "mp_carentan_s2", "mp_gibraltar_02", "mp_france_village", "mp_prague", "mp_fuhrerbunker" } },
    { gt = "raid", label = "War Mode", maps = { "mp_raid_cobra", "mp_raid_d_day", "mp_raid_bulge", "mp_raid_aachen", "mp_raid_dlc2", "mp_raid_dlc3", "mp_raid_dlc4" } },
    { gt = "dogfight", label = "Dogfight", maps = { "mp_egypt_02_dogfight", "mp_mountain_dogfight" } },
}
local nv_vote_sel = _G.__nv_vote_selected
local nv_vote_status_text = _G.__nv_vote_status or ""

local function nv_vote_set_status(text)
    _G.__nv_vote_status = text
    nv_vote_status_text = text
end

local function nv_vote_mode_for(gt)
    for _, m in ipairs(nv_vote_modes) do
        if m.gt == gt then return m end
    end
    return nil
end

-- S2x drops player chat while the lobby screen is open: in the lobby the
-- client is not in a match, so the say command never reaches the server and
-- never appears in games.log. S2x cannot create new client dvars, so a lobby
-- vote is saved in the registered string dvar ui_lastgame_gamemode (it keeps
-- the old value too and survives the LUI reload at match start). The vote is
-- sent when the player is in a match, where the server vote rules read the log.
local nv_vote_store_dvar = "ui_lastgame_gamemode"
local nv_vote_store_tag = "NV1|"

local function nv_vote_read_raw()
    if not Engine or type(Engine.GetDvarString) ~= "function" then return nil end
    local ok, value = pcall(Engine.GetDvarString, nv_vote_store_dvar)
    if ok and type(value) == "string" then return value end
    return nil
end

-- Writes the registered string dvar; a false result means the write failed.
local function nv_vote_write_raw(value)
    if not (Engine and type(Engine.SetDvarString) == "function") then return false end
    local ok, result = pcall(Engine.SetDvarString, nv_vote_store_dvar, tostring(value or ""))
    return ok and result == true
end

-- Returns the old dvar value and the saved mode and map vote texts.
local function nv_vote_read_saved()
    local raw = nv_vote_read_raw()
    if type(raw) ~= "string" or string.sub(raw, 1, #nv_vote_store_tag) ~= nv_vote_store_tag then
        return raw or "", "", ""
    end
    local rest = string.sub(raw, #nv_vote_store_tag + 1)
    local prev, mode_text, map_text = "", "", ""
    local first = string.find(rest, "|", 1, true)
    if first then
        prev = string.sub(rest, 1, first - 1)
        local tail = string.sub(rest, first + 1)
        local second = string.find(tail, "|", 1, true)
        if second then
            mode_text = string.sub(tail, 1, second - 1)
            map_text = string.sub(tail, second + 1)
        else
            map_text = tail
        end
    end
    return prev, mode_text, map_text
end

local function nv_vote_write_saved(prev, mode_text, map_text)
    if (mode_text or "") == "" and (map_text or "") == "" then
        return nv_vote_write_raw(prev or "")
    end
    return nv_vote_write_raw(nv_vote_store_tag .. tostring(prev or "") .. "|" .. tostring(mode_text or "") .. "|" .. tostring(map_text or ""))
end

-- True only when the vote menu was opened from an in-match menu (pause menu
-- or the CLASS AND VOTE MENU). The lobby screen opens the same menu, so the
-- context is recorded when the menu opens.
local function nv_vote_chat_ready()
    return _G.__nv_vote_in_match == true
end

local function nv_vote_context_is_match()
    local top = nv_top_menu()
    local id = top and string.lower(tostring(top.id or "")) or ""
    if id == "" then return false end
    if string.find(id, "lobby", 1, true) or string.find(id, "hub", 1, true) then return false end
    return string.find(id, "pause", 1, true) ~= nil or id == "nv_actions_menu"
end

local function nv_vote_send_now(text)
    if not (Engine and type(Engine.Exec) == "function") then return nil end
    local ok, err = pcall(Engine.Exec, "say " .. text)
    if _G.__nexaverse_debug then nv_log("vote chat: say " .. text .. " -> " .. tostring(ok) .. " " .. tostring(err)) end
    return ok, err
end

-- Prestige report for the reserved slot. The server manager reads the hidden
-- chat line "/nvprestige <n>" from games.log, checks the sender has a valid join
-- pass and saves the prestige level with the Discord ID from the pass. The join
-- gate marks the next pass "reserved" from prestige 5. Chat works only in a
-- match: Engine.InFrontend() is false in a match, and the message is retried a
-- few times because chat during loading is dropped.
local nv_prestige_report_tries = 0
local nv_prestige_report_next = 0
local nv_prestige_report_value = nil
local nv_prestige_report_in_match = false
local nv_prestige_report_retry_seconds = 5
local nv_prestige_report_max_tries = 12
local function nv_engine_in_frontend()
    local value = true
    if Engine and type(Engine.InFrontend) == "function" then
        local ok, result = pcall(Engine.InFrontend)
        if ok then value = result == true end
    end
    return value
end
local function nv_prestige_report_send()
    local prestige = nv_current_prestige()
    local ok = nv_vote_send_now("/nvprestige " .. tostring(prestige))
    if not ok then return false end
    nv_prestige_report_tries = nv_prestige_report_tries + 1
    local now = (os and os.time and os.time()) or 0
    nv_prestige_report_next = now + nv_prestige_report_retry_seconds
    return true
end
local function nv_prestige_report_now()
    -- Called from an in-match menu (pause menu or in-match vote menu).
    nv_prestige_report_in_match = true
    nv_prestige_report_value = nv_current_prestige()
    nv_prestige_report_tries = 0
    nv_prestige_report_next = 0
    -- Reserved slots use Multiplayer prestige only. A Zombies match must not
    -- report the Coop prestige level in place of the Multiplayer level.
    if nv_zombies_mode() then return false end
    return nv_prestige_report_send()
end
local function nv_update_prestige_report()
    if nv_zombies_mode() or nv_engine_in_frontend() then
        nv_prestige_report_in_match = false
        nv_prestige_report_tries = 0
        nv_prestige_report_value = nil
        return
    end
    local prestige = nv_current_prestige()
    if not nv_prestige_report_in_match or prestige ~= nv_prestige_report_value then
        nv_prestige_report_in_match = true
        nv_prestige_report_value = prestige
        nv_prestige_report_tries = 0
        nv_prestige_report_next = 0
    end
    if nv_prestige_report_tries >= nv_prestige_report_max_tries then return end
    local now = (os and os.time and os.time()) or 0
    if now < nv_prestige_report_next then return end
    nv_prestige_report_send()
end

-- ---- Prestige match reward: bonus supply drop crates ----
-- At the end of each completed Multiplayer match (the post-match AAR menu),
-- the rules give 1 supply drop crate per prestige level, rolled from the same
-- crate pool and weights as the S2x match drops. The crates go to the local S2x
-- supply drop inventory through the giveItem command (same client-side economy
-- path as the CoD Points top-up). Zombies, private matches and a second AAR
-- build for the same match give no extra crates.
-- Keep in sync with the drop_pool weights in s2x match_drop.cpp.
local nv_drop_pool = {
    { id = 2, weight = 60 },  -- Rare
    { id = 75, weight = 10 }, -- Winter Siege
    { id = 77, weight = 10 }, -- Resistance
    { id = 94, weight = 10 }, -- Blitzkrieg
    { id = 74, weight = 7 },  -- Legendary
    { id = 73, weight = 3 },  -- Epic
}
local nv_drop_total_weight = 100
local nv_drop_last_grant = nil
local nv_drop_min_seconds = 10
local function nv_roll_supply_drop()
    local roll = 0
    if type(math.random) == "function" then
        local ok, value = pcall(math.random, 1, nv_drop_total_weight)
        if ok then
            local number = tonumber(value)
            if number then roll = math.floor(number) - 1 end
        end
    end
    if roll < 0 or roll >= nv_drop_total_weight then roll = 0 end
    for _, drop in ipairs(nv_drop_pool) do
        if roll < drop.weight then return drop.id end
        roll = roll - drop.weight
    end
    return 2
end
local function nv_give_supply_drops(count, label)
    if not (Engine and type(Engine.Exec) == "function") then return false end
    if not count or count < 1 then return false end
    count = math.floor(count)
    if count > 40 then count = 40 end
    local counts = {}
    local order = {}
    for i = 1, count do
        local id = nv_roll_supply_drop()
        if not counts[id] then
            counts[id] = 0
            order[#order + 1] = id
        end
        counts[id] = counts[id] + 1
    end
    label = tostring(label or "prestige")
    local okAll = true
    for _, id in ipairs(order) do
        local ok = pcall(Engine.Exec, "giveItem " .. tostring(id) .. " " .. tostring(counts[id]))
        if not ok then okAll = false end
        nv_log(label .. " supply drop: giveItem " .. tostring(id) .. " " .. tostring(counts[id]) .. " -> " .. tostring(ok))
    end
    return okAll
end
local function nv_grant_prestige_drops(prestige)
    if not prestige or prestige < 1 then return false end
    local max = nv_master_prestige_level()
    if prestige > max then prestige = max end
    return nv_give_supply_drops(prestige, "prestige")
end
local function nv_on_match_end_reward(report)
    if not report then return end
    local post = false
    pcall(function() post = report.postMatch and true or false end)
    if not post then return end
    if nv_zombies_mode() then return end
    local privateData = false
    pcall(function() if AAR and AAR.IsPrivateMatchData then privateData = true end end)
    if privateData then return end
    local done = false
    pcall(function() done = report.__nexaverse_drop_done == true; report.__nexaverse_drop_done = true end)
    if done then return end
    local now = (os and os.time and os.time()) or 0
    if now > 0 and nv_drop_last_grant and (now - nv_drop_last_grant) < nv_drop_min_seconds then
        nv_log("prestige supply drop: duplicate AAR skipped")
        return
    end
    local prestige = nv_current_prestige()
    if prestige < 1 then return end
    if nv_grant_prestige_drops(prestige) and now > 0 then nv_drop_last_grant = now end
end
-- Wrap by function identity, like the server browser wrappers: the table or
-- the aar_menu builder can be replaced by a S2x patch or a LUI reload, and the
-- poll installs the wrapper again when the builder changes.
local nv_aar_builders = setmetatable({}, { __mode = "k" })
local function nv_install_match_end_hook()
    local builders = (LUI and LUI.MenuBuilder and LUI.MenuBuilder.m_types_build) or m_types_build
    if type(builders) ~= "table" then return end
    local orig = builders["aar_menu"]
    if type(orig) ~= "function" then return end
    local state = nv_aar_builders[builders]
    if state and state.orig == orig then return end
    local function wrapped(menu, properties)
        local report = orig(menu, properties)
        pcall(nv_on_match_end_reward, report)
        return report
    end
    nv_aar_builders[builders] = { orig = wrapped }
    builders["aar_menu"] = wrapped
end
pcall(nv_install_match_end_hook)

-- Weapon and division prestige rewards: when a weapon or division prestige
-- succeeds, give extra supply drop crates at once. The wrapper saves the
-- prestige level before the real Cac call and reads it again after the call,
-- so a refused or failed prestige gives no reward. The real return values pass
-- through unchanged, and wrapping by identity makes a UI reload safe.
local nv_weapon_prestige_reward = 2
local nv_division_prestige_reward = 3
local function nv_weapon_prestige_level(name)
    if type(name) ~= "string" then return nil, nil end
    if type(Cac) ~= "table" or type(Cac.GetWeaponPrestigeLevelStat) ~= "function" then return nil, nil end
    local candidates = { name }
    if type(Cac.GetWeaponNameFromLootGuid) == "function" then
        local ok, mapped = pcall(Cac.GetWeaponNameFromLootGuid, name)
        if ok and type(mapped) == "string" and mapped ~= name then candidates[#candidates + 1] = mapped end
    end
    if type(Cac.GetWeaponNameFromLootName) == "function" then
        local ok, mapped = pcall(Cac.GetWeaponNameFromLootName, name)
        if ok and type(mapped) == "string" and mapped ~= name then candidates[#candidates + 1] = mapped end
    end
    for _, candidate in ipairs(candidates) do
        local ok, value = pcall(Cac.GetWeaponPrestigeLevelStat, candidate)
        local level = ok and tonumber(value) or nil
        if level ~= nil then return candidate, level end
    end
    return nil, nil
end
local function nv_weapon_level_from_arg(arg)
    if type(arg) == "string" then return nv_weapon_prestige_level(arg) end
    if type(arg) == "table" then
        for _, key in ipairs({ "name", "weaponName", "weapon", "lootGuid", "guid", "assetName" }) do
            local name, level = nv_weapon_prestige_level(arg[key])
            if name then return name, level end
        end
        return nil, nil
    end
    if type(arg) == "number" and type(Cac) == "table" then
        for _, key in ipairs({ "GetWeaponName", "GetWeaponNameFromIndex" }) do
            local fn = Cac[key]
            if type(fn) == "function" then
                local ok, mapped = pcall(fn, arg)
                if ok then
                    local name, level = nv_weapon_prestige_level(mapped)
                    if name then return name, level end
                end
            end
        end
    end
    return nil, nil
end
local function nv_snapshot_weapon_prestige(...)
    local snap = {}
    local seen = {}
    for i = 1, select("#", ...) do
        local name, level = nv_weapon_level_from_arg(select(i, ...))
        if name and level ~= nil and not seen[name] then
            seen[name] = true
            snap[#snap + 1] = { name = name, level = level }
        end
    end
    return snap
end
local function nv_apply_weapon_prestige_reward(snap)
    if type(snap) ~= "table" then return end
    local crates = 0
    for _, entry in ipairs(snap) do
        local _, now = nv_weapon_prestige_level(entry.name)
        if now and now > entry.level then
            local gain = (now - entry.level) * nv_weapon_prestige_reward
            crates = crates + gain
            nv_log("weapon prestige reward: " .. tostring(entry.name) .. " prestige " .. tostring(entry.level)
                .. " -> " .. tostring(now) .. " (+" .. tostring(gain) .. " crates)")
        end
    end
    if crates > 0 then
        local ok = nv_give_supply_drops(crates, "weapon prestige")
        nv_log("weapon prestige reward: " .. tostring(crates) .. " crates -> " .. tostring(ok))
    end
end
local function nv_division_prestige_level(name)
    if type(name) ~= "string" then return nil, nil end
    if type(Cac) ~= "table" or type(Cac.GetDivisionPrestigeLevelStat) ~= "function" then return nil, nil end
    local ok, value = pcall(Cac.GetDivisionPrestigeLevelStat, name)
    local level = ok and tonumber(value) or nil
    if level == nil then return nil, nil end
    return name, level
end
local function nv_division_level_from_arg(arg)
    local names = {}
    if type(arg) == "string" then
        names[1] = arg
    elseif type(arg) == "table" then
        for _, key in ipairs({ "name", "divisionName", "division" }) do
            local value = arg[key]
            if type(value) == "string" then
                names[#names + 1] = value
            elseif type(value) == "number" and type(Cac) == "table" and type(Cac.GetDivisionNameFromIndex) == "function" then
                local ok, mapped = pcall(Cac.GetDivisionNameFromIndex, value)
                if ok and type(mapped) == "string" then names[#names + 1] = mapped end
            end
        end
    elseif type(arg) == "number" and type(Cac) == "table" and type(Cac.GetDivisionNameFromIndex) == "function" then
        local ok, mapped = pcall(Cac.GetDivisionNameFromIndex, arg)
        if ok and type(mapped) == "string" then names[1] = mapped end
    end
    for _, name in ipairs(names) do
        local found, level = nv_division_prestige_level(name)
        if found then return found, level end
    end
    return nil, nil
end
local function nv_snapshot_division_prestige(...)
    local snap = {}
    local seen = {}
    local function add(name, level)
        if name and level ~= nil and not seen[name] then
            seen[name] = true
            snap[#snap + 1] = { name = name, level = level }
        end
    end
    for i = 1, select("#", ...) do
        add(nv_division_level_from_arg(select(i, ...)))
    end
    -- Also read every division by index. Some game menus call PrestigeDivision
    -- for the selected division, so the arguments alone may not hold its name.
    if type(Cac) == "table" and type(Cac.GetDivisionNameFromIndex) == "function" then
        for index = 0, 15 do
            local ok, mapped = pcall(Cac.GetDivisionNameFromIndex, index)
            if ok and type(mapped) == "string" then
                add(nv_division_prestige_level(mapped))
            end
        end
    end
    return snap
end
local function nv_apply_division_prestige_reward(snap)
    if type(snap) ~= "table" then return end
    local crates = 0
    for _, entry in ipairs(snap) do
        local _, now = nv_division_prestige_level(entry.name)
        if now and now > entry.level then
            local gain = (now - entry.level) * nv_division_prestige_reward
            crates = crates + gain
            nv_log("division prestige reward: " .. tostring(entry.name) .. " prestige " .. tostring(entry.level)
                .. " -> " .. tostring(now) .. " (+" .. tostring(gain) .. " crates)")
        end
    end
    if crates > 0 then
        local ok = nv_give_supply_drops(crates, "division prestige")
        nv_log("division prestige reward: " .. tostring(crates) .. " crates -> " .. tostring(ok))
    end
end
local nv_prestige_wrappers = setmetatable({}, { __mode = "k" })
local nv_prestige_wrapper_fns = setmetatable({}, { __mode = "k" })
local function nv_install_prestige_hooks()
    if type(Cac) ~= "table" then return end
    local state = nv_prestige_wrappers[Cac]
    if not state then
        state = {}
        nv_prestige_wrappers[Cac] = state
    end
    local weapon_orig = Cac.PrestigeWeapon
    if type(weapon_orig) == "function" and state.weapon ~= weapon_orig then
        if nv_prestige_wrapper_fns[weapon_orig] then
            -- A reload put one of our own wrappers back: do not wrap it again.
            state.weapon = weapon_orig
            Cac.PrestigeWeapon = weapon_orig
        else
            local function wrapped_weapon(...)
                local snap = nv_snapshot_weapon_prestige(...)
                local a, b, c, d, e = weapon_orig(...)
                pcall(nv_apply_weapon_prestige_reward, snap)
                return a, b, c, d, e
            end
            nv_prestige_wrapper_fns[wrapped_weapon] = true
            state.weapon = wrapped_weapon
            Cac.PrestigeWeapon = wrapped_weapon
        end
    end
    local division_orig = Cac.PrestigeDivision
    if type(division_orig) == "function" and state.division ~= division_orig then
        if nv_prestige_wrapper_fns[division_orig] then
            state.division = division_orig
            Cac.PrestigeDivision = division_orig
        else
            local function wrapped_division(...)
                local snap = nv_snapshot_division_prestige(...)
                local a, b, c, d, e = division_orig(...)
                pcall(nv_apply_division_prestige_reward, snap)
                return a, b, c, d, e
            end
            nv_prestige_wrapper_fns[wrapped_division] = true
            state.division = wrapped_division
            Cac.PrestigeDivision = wrapped_division
        end
    end
end
pcall(nv_install_prestige_hooks)

-- Sends the saved lobby votes when the player is in a match.
local function nv_vote_flush_saved()
    if not (Engine and type(Engine.Exec) == "function") then return end
    local prev, mode_text, map_text = nv_vote_read_saved()
    if mode_text == "" and map_text == "" then return end
    nv_vote_write_saved(prev, "", "")
    if mode_text ~= "" then nv_vote_send_now(mode_text) end
    if map_text ~= "" then nv_vote_send_now(map_text) end
end

-- The 500 ms poll runs in the frontend and in match menus. Flush only while a
-- pause menu is on top (it exists only in a match, never on a loading screen);
-- drop the saved vote when the player is back at the hub.
local function nv_vote_flush_maybe()
    local prev, mode_text, map_text = nv_vote_read_saved()
    if mode_text == "" and map_text == "" then return end
    local top = nv_top_menu()
    local id = top and string.lower(tostring(top.id or "")) or ""
    if id == "hub_menu" then
        nv_vote_write_saved(prev, "", "")
        return
    end
    if string.find(id, "pause", 1, true) then
        nv_vote_flush_saved()
    end
end

local function nv_vote_send_chat(text)
    if not (Engine and type(Engine.Exec) == "function") then return nil end
    if nv_vote_chat_ready() then return nv_vote_send_now(text) end
    -- Mode votes and map votes use separate slots; a new pick of the same kind
    -- replaces the older one.
    local prev, mode_text, map_text = nv_vote_read_saved()
    if type(text) == "string" and string.find(text, "^/vote%s+mode%s") then
        mode_text = text
    else
        map_text = text
    end
    if not nv_vote_write_saved(prev, mode_text, map_text) then
        return nv_vote_send_now(text)
    end
    if _G.__nexaverse_debug then nv_log("vote saved until a match: " .. text) end
    return true, "saved"
end

-- Clickable LUI button with raw mouse click handling (same technique as the hub
-- quick-access buttons) plus the stock button_action event for keyboard selects.
local function nv_make_click_button(parent, controller, id, x1, y1, x2, y2, text, on_click)
    local s = _1080p or 1
    local button = LUI.MenuBuilder.BuildRegisteredType("GenericButton", {
        controllerIndex = controller, buttonText = text, desc_text = text, useSmallBorder = true
    })
    button.id = id
    button:setAnchorsAndPosition(0, 1, 0, 1, x1 * s, x2 * s, y1 * s, y2 * s, 0)
    if button.Name and button.Name.setupAutoScaleText then pcall(function() button.Name:setupAutoScaleText() end) end
    -- Mouse events arrive in root units: (screen pixel - center) / 517.63 on a
    -- 1920x1080 screen. The layout numbers above are already 1080p pixels.
    local rect = {
        x1 = (x1 - 4 - 960) / nv_mouse_scale, x2 = (x2 + 4 - 960) / nv_mouse_scale,
        y1 = (y1 - 2 - 540) / nv_mouse_scale, y2 = (y2 + 2 - 540) / nv_mouse_scale,
    }
    local function nv_fire(source)
        if _G.__nexaverse_debug then nv_log(id .. " " .. source) end
        local ok, err = pcall(on_click)
        if not ok then nv_log(id .. " failed: " .. tostring(err)) end
    end
    local armed = false
    local skip_action = false
    button:addEventHandler("mousedown", function(_, event)
        armed = type(event) == "table" and event.button == "left" and nv_point_in_rect(event, rect)
    end)
    button:addEventHandler("mouseup", function(_, event)
        local fire = armed and type(event) == "table" and event.button == "left" and nv_point_in_rect(event, rect)
        armed = false
        if fire then
            -- A mouse click also makes the stock button fire button_action. Skip
            -- that second event so one click sends one vote.
            skip_action = true
            nv_fire("click")
        end
    end)
    button:addEventHandler("button_action", function()
        if skip_action then skip_action = false; return end
        nv_fire("action")
    end)
    parent:addElement(button)
    return button
end

local function nv_vote_build_menu(controller)
    local s = _1080p or 1
    local self = nv_nav_root()
    self.id = "nv_vote_menu"
    pcall(function() self:playSound("menu_open") end)

    local bg_ok, background = pcall(function()
        return LUI.MenuBuilder.BuildRegisteredType("GenericMenuBackground", { controllerIndex = controller })
    end)
    if bg_ok and background then
        background:setAnchors(0, 0, 0, 0, 0)
        background:setLeft(0, 0)
        background:setRight(0, 0)
        background:setTop(0, 0)
        background:setBottom(0, 0)
        self:addElement(background)
    else
        local bg = LUI.UIImage.new({ material = RegisterMaterial("black"), alpha = 0.88 })
        bg:setAnchorsAndPosition(0, 1, 0, 1, 0, 1920 * s, 0, 1080 * s, 0)
        self:addElement(bg)
    end

    local function nv_add_text(id, x1, y1, x2, y2, size, color, align)
        local label = LUI.UIText.new()
        label.id = id
        label:setAnchorsAndPosition(0, 1, 0, 1, x1 * s, x2 * s, y1 * s, y2 * s, 0)
        local font = FONTS and FONTS.BodyBoldFont and FONTS.BodyBoldFont.Font
        if font then label:setFont(font) end
        label:setFontSize(size, 0)
        label:setRGBFromInt(color or 0xF2ECE2, 0)
        label:setHorizontalAlignment(align or LUI.HorizontalAlignment.Left)
        label:setVerticalAlignment(LUI.VerticalAlignment.Middle)
        self:addElement(label)
        return label
    end

    local gold = 0xFFD36A
    local offwhite = 0xD8D2C8
    nv_add_text("NvVoteTitle", 100, 50, 1400, 102, 34, gold, LUI.HorizontalAlignment.Left):setText("VOTE FOR THE NEXT MATCH", 0)
    nv_add_text("NvVoteHelp", 100, 106, 1840, 142, 18, offwhite, LUI.HorizontalAlignment.Left):setText("Click a game mode and a map, or use the D-pad and A. B closes this menu. In a match your vote is sent at once. In the lobby it is saved and sent when you are in a match.", 0)
    local mode_header = nv_add_text("NvVoteModeHeader", 100, 150, 760, 184, 22, gold, LUI.HorizontalAlignment.Left)
    mode_header:setText("GAME MODE", 0)
    local map_header = nv_add_text("NvVoteMapHeader", 790, 150, 1300, 184, 22, gold, LUI.HorizontalAlignment.Left)
    local status_label = nv_add_text("NvVoteStatus", 790, 560, 1840, 604, 20, gold, LUI.HorizontalAlignment.Left)
    status_label:setText(nv_vote_status_text or "", 0)

    local mode_buttons = {}
    local map_buttons = {}
    local mode_entries = {}
    local map_entries = {}
    local close_button = nil
    local first_button = nil

    local function nv_relink_vote_nav()
        local entries = {}
        for _, e in ipairs(mode_entries) do entries[#entries + 1] = e end
        for _, e in ipairs(map_entries) do entries[#entries + 1] = e end
        if close_button then
            entries[#entries + 1] = { button = close_button, x1 = 1600, y1 = 900, x2 = 1850, y2 = 950 }
        end
        nv_nav_apply(entries)
        local list = {}
        for _, e in ipairs(entries) do list[#list + 1] = e.button end
        self.__nv_nav_buttons = list
    end

    local function nv_refresh_modes()
        for gt, button in pairs(mode_buttons) do
            local m = nv_vote_mode_for(gt)
            if m and button and button.Name and button.Name.setText then
                local text = (gt == nv_vote_sel and "> " or "") .. m.label
                pcall(function() button.Name:setText(text, 0) end)
            end
        end
    end

    local function nv_refresh_maps()
        for _, b in ipairs(map_buttons) do
            pcall(function() self:removeElement(b) end)
        end
        map_buttons = {}
        map_entries = {}
        local mode = nv_vote_sel and nv_vote_mode_for(nv_vote_sel) or nil
        if not mode then
            pcall(function() map_header:setText("MAPS - PICK A GAME MODE FIRST", 0) end)
            nv_relink_vote_nav()
            return
        end
        pcall(function() map_header:setText("MAPS FOR " .. string.upper(mode.label) .. " - SELECT TO VOTE", 0) end)
        for i, mp in ipairs(mode.maps) do
            local col = math.floor((i - 1) / 6)
            local row = (i - 1) % 6
            local x1 = 790 + col * 530
            local y1 = 190 + row * 56
            local label = nv_vote_map_labels[mp] or mp
            local map_id = mp
            local mode_ref = mode
            local button = nv_make_click_button(self, controller, "NvVoteMap_" .. map_id, x1, y1, x1 + 505, y1 + 48, label, function()
                nv_vote_send_chat("/vote " .. mode_ref.gt .. " " .. map_id)
                nv_vote_set_status(nv_vote_chat_ready()
                    and ("Vote sent: " .. mode_ref.label .. " on " .. label .. ".")
                    or ("Vote saved: " .. mode_ref.label .. " on " .. label .. ". It is sent when you are in a match."))
                pcall(function() status_label:setText(nv_vote_status_text, 0) end)
            end)
            map_buttons[#map_buttons + 1] = button
            map_entries[#map_entries + 1] = { button = button, x1 = x1, y1 = y1, x2 = x1 + 505, y2 = y1 + 48 }
        end
        nv_relink_vote_nav()
    end

    local function nv_select_mode(mode)
        nv_vote_sel = mode.gt
        _G.__nv_vote_selected = mode.gt
        nv_vote_send_chat("/vote mode " .. mode.gt)
        nv_vote_set_status(nv_vote_chat_ready()
            and ("Mode vote sent: " .. mode.label .. ". Pick a map, or close this menu to keep the random map.")
            or ("Mode vote saved: " .. mode.label .. ". It is sent when you are in a match. Pick a map too if you want."))
        pcall(function() status_label:setText(nv_vote_status_text, 0) end)
        nv_refresh_modes()
        nv_refresh_maps()
        if map_buttons[1] then pcall(function() map_buttons[1]:processEvent({ name = "gain_focus" }) end) end
    end

    for i, mode in ipairs(nv_vote_modes) do
        local col = math.floor((i - 1) / 9)
        local row = (i - 1) % 9
        local x1 = 100 + col * 330
        local y1 = 190 + row * 46
        local m = mode
        local text = (nv_vote_sel == m.gt and "> " or "") .. m.label
        local button = nv_make_click_button(self, controller, "NvVoteMode_" .. m.gt, x1, y1, x1 + 315, y1 + 40, text, function() nv_select_mode(m) end)
        mode_buttons[m.gt] = button
        mode_entries[#mode_entries + 1] = { button = button, x1 = x1, y1 = y1, x2 = x1 + 315, y2 = y1 + 40 }
    end
    nv_refresh_maps()

    local function nv_close_menu()
        local ok, err = pcall(function() LUI.FlowManager.RequestLeaveMenu(self) end)
        if _G.__nexaverse_debug then nv_log("vote menu close -> " .. tostring(ok) .. " " .. tostring(err)) end
    end
    local close_ok, close_b = pcall(nv_make_click_button, self, controller, "NvVoteClose", 1600, 900, 1850, 950, "CLOSE", nv_close_menu)
    if close_ok then close_button = close_b end
    nv_relink_vote_nav()
    first_button = mode_buttons[nv_vote_modes[1].gt] or map_buttons[1] or close_button
    self.__nv_first_button = first_button
    self.__nv_focus_first = function()
        local target = self.__nv_first_button or first_button
        if target and target.processEvent then pcall(function() target:processEvent({ name = "gain_focus" }) end) end
    end
    pcall(function()
        self:registerEventHandler("gain_focus", function() self.__nv_focus_first() end)
        self:registerEventHandler("button_secondary", nv_close_menu)
    end)

    local hb_ok, helper_bar = pcall(function()
        return LUI.MenuBuilder.BuildRegisteredType("button_helper_bar", { controllerIndex = controller })
    end)
    if hb_ok and helper_bar then
        pcall(function()
            helper_bar:setAnchors(0, 0, 1, 0, 0)
            helper_bar:setLeft(0, 0)
            helper_bar:setRight(0, 0)
            helper_bar:setTop(s * -105, 0)
            helper_bar:setBottom(s * -55, 0)
            self:addElement(helper_bar)
            local h = helper_bar:BeginSet()
            h = h:AddBackButton()
            h:Finish()
        end)
    end
    return self
end

local function nv_register_vote_menu()
    if type(LUI) ~= "table" or type(LUI.MenuBuilder) ~= "table" or type(LUI.MenuBuilder.registerType) ~= "function" then return false end
    if _G.__nv_vote_menu_registered then return true end
    _G.__nv_vote_menu_registered = true
    local ok, err = pcall(LUI.MenuBuilder.registerType, "nv_vote_menu", function(_, properties)
        properties = properties or {}
        local controller = properties.controllerIndex
        if controller == nil and Engine and type(Engine.GetFirstActiveController) == "function" then controller = Engine.GetFirstActiveController() end
        return nv_vote_build_menu(controller or 0)
    end)
    if _G.__nexaverse_debug then nv_log("register vote menu -> " .. tostring(ok) .. " " .. tostring(err)) end
    return ok
end

local function nv_open_vote_menu(controller)
    _G.__nv_vote_in_match = nv_vote_context_is_match()
    if _G.__nv_vote_in_match then
        pcall(nv_vote_flush_saved)
        pcall(nv_prestige_report_now)
    end
    nv_register_vote_menu()
    if type(ACTIONS) == "table" and type(ACTIONS.OpenMenu) == "function" then
        local ok, err = pcall(ACTIONS.OpenMenu, "nv_vote_menu", false, controller)
        if _G.__nexaverse_debug then nv_log("open vote menu -> " .. tostring(ok) .. " " .. tostring(err)) end
        if ok then nv_focus_first_later("nv_vote_menu") end
        return ok, err
    end
end

-- ---- Class editor (Perseus launcher only) ----
-- EDIT CLASS in the in-match pause menu opens this menu. It lists the player's
-- class slots with their division, weapons, attachments, equipment and perks.
-- Choosing a class makes it the active class for the next respawn. The edit
-- buttons change the selected class through Cac.EquipItem: each CHANGE button
-- cycles a slot through the unlocked options the game accepts and saves at once.
-- The option lists start with none, so cycling past the last option clears the
-- slot. Locked or incompatible items are refused by the game, so the value
-- stays the same and the status line says so.
local nv_weapon_labels = {
    ["0x1011000"] = "M1 Garand", ["0x1012000"] = "Thompson", ["0x1013000"] = "MP40",
    ["0x1014000"] = "M1911", ["0x1015000"] = "Lewis", ["0x1016000"] = "Kar98k",
    ["0x1017000"] = "Winchester 1897", ["0x1018000"] = "Grease Gun", ["0x1019000"] = "STG44",
    ["0x101a000"] = "Sten", ["0x101b000"] = "Springfield", ["0x101c000"] = "MG42",
    ["0x101d000"] = "Beretta 1934", ["0x101e000"] = "Volkssturmgewehr", ["0x101f000"] = "SVT-40",
    ["0x1020000"] = "G43", ["0x1021000"] = "Walther P38", ["0x1022000"] = "Model 21",
    ["0x1023000"] = "M30 Drilling", ["0x1024000"] = "Arisaka", ["0x1025000"] = "Lee Enfield",
    ["0x1026000"] = "Bren", ["0x1027000"] = "M1919", ["0x1028000"] = "MG 15",
    ["0x1029000"] = "MP28", ["0x102a000"] = "PPSh-41", ["0x102b000"] = "Type 100",
    ["0x102c000"] = "P-08", ["0x102d000"] = "P-38", ["0x102e000"] = "Enfield No. 2",
    ["0x102f000"] = "Reichsrevolver", ["0x1030000"] = "Type 5", ["0x1031000"] = "M1941",
    ["0x1032000"] = "M1A1 Carbine", ["0x1036000"] = "Karabin", ["0x1037000"] = "Bazooka",
    ["0x1039000"] = "Panzerschreck", ["0x103a000"] = "C4", ["0x103b000"] = "Thermite",
    ["0x104c000"] = "Blunderbuss", ["0x104e000"] = "Flamethrower", ["0x1054000"] = "FG 42",
    ["0x1055000"] = "BAR", ["0x1056000"] = "Breda 30", ["0x105b000"] = "M712",
    ["0x1071000"] = "M1935", ["0x1072000"] = "VMG 1927", ["0x1073000"] = "Nambu",
    ["0x1074000"] = "Sterling", ["0x1075000"] = "MAS 38", ["0x107d000"] = "Lever Action",
    ["0x1081000"] = "KGM 21", ["0x1082000"] = "ZK-383", ["0x1083000"] = "Austen",
    ["0x1084000"] = "Bechowiec", ["0x1085000"] = "Blyskawica", ["0x1086000"] = "EMP44",
    ["0x1087000"] = "MAS 36", ["0x1088000"] = "Mosin-Nagant", ["0x1089000"] = "PTRS-41",
    ["0x108a000"] = "De Lisle", ["0x108d000"] = "M2 Carbine", ["0x1091000"] = "Riot Shield",
    ["0x1094000"] = "AVS-36", ["0x1095000"] = "Fedorov", ["0x1096000"] = "Sudaev",
    ["0x1097000"] = "Charlton", ["0x1098000"] = "Ribeyrolles", ["0x1099000"] = "M2 Hyde",
    ["0x109a000"] = "SDK", ["0x109c000"] = "Grofuss", ["0x109d000"] = "LAD",
    ["0x10a0000"] = "Tokyo", ["0x10a1000"] = "Erma", ["0x10a2000"] = "WZ.35",
    ["0x10a4000"] = "DP-28", ["0x10a5000"] = "Chatellerault", ["0x10a6000"] = "Wimmer",
    ["0x100a000"] = "Throwing Knife", ["0x1034000"] = "Bouncing Betty",
    ["0x1007000"] = "Frag Grenade", ["0x104b000"] = "Frag Grenade (German)",
    ["0x104f000"] = "Combat Knife", ["0x1050000"] = "Semtex", ["0x1052000"] = "Shovel",
    ["0x1053000"] = "Ice Pick", ["0x106f000"] = "Trench Knife", ["0x1070000"] = "Baseball Bat",
    ["0x1078000"] = "Dagger", ["0x1079000"] = "Axe", ["0x107c000"] = "Hammer", ["0x108c000"] = "Sword",
}

local function nv_clean_text(text)
    if type(text) ~= "string" then return "" end
    return (text:gsub("[%z\1-\31]", ""))
end

local function nv_weapon_label(guid)
    if type(guid) ~= "string" or guid == "" or guid == "none" or guid == "0x0" then return "-" end
    local label = nv_weapon_labels[string.lower(guid)]
    if label then return label end
    local ok, asset = pcall(Cac.GetWeaponNameFromLootGuid, guid)
    if ok and type(asset) == "string" and asset ~= "" then
        local name = string.lower((string.gsub(asset, "_mp$", "")))
        local known = { frag_grenade = "Frag Grenade", stun_grenade = "Stun Grenade",
            smoke_grenade = "Smoke Grenade", throwing_knife = "Throwing Knife" }
        if known[name] then return known[name] end
        return string.upper(name)
    end
    return guid
end

local nv_item_labels = {
    frag_grenade_mp = "Frag Grenade", thermite_mp = "Thermite", frag_grenade_german_mp = "Frag Grenade (German)",
    stun_grenade_mp = "Stun Grenade", smoke_grenade_mp = "Smoke Grenade", gas_grenade_mp = "Gas Grenade",
    signal_flare_mp = "Signal Flare", throwing_knife_mp = "Throwing Knife", semtex_mp = "Semtex",
    satchel_charge_mp = "Satchel Charge", bouncing_betty_mp = "Bouncing Betty", tripwire_mp = "Tripwire",
    extended_mag = "Extended Mags", rapid_fire = "Rapid Fire", grip = "Grip", fmj = "FMJ",
    suppressor = "Suppressor", bayonet = "Bayonet", fast_ads_smg = "Quickdraw (SMG)",
    fast_ads_lmg = "Quickdraw (LMG)", suppressor_smg = "Suppressor (SMG)",
    rapid_fire_lmg = "Rapid Fire (LMG)", rapid_fire_sniper = "Rapid Fire (Sniper)",
    dragon_breath = "Dragon's Breath",
}

-- Turns an internal item name into a short label for the class editor.
local function nv_item_label(value)
    local raw = string.lower(nv_clean_text(tostring(value or "")))
    if raw == "" or raw == "none" or raw == "0x0" then return "-" end
    local label = nv_item_labels[raw]
    if label then return label end
    local text = string.gsub(raw, "^specialty_class_", "")
    text = string.gsub(text, "_enlisted$", "")
    text = string.gsub(text, "_mp$", "")
    text = string.gsub(text, "_", " ")
    return string.upper(text)
end

-- Options for the class editor edit buttons. Cac.EquipItem accepts an option only
-- when the player has it unlocked and it fits the slot, so each edit button tries
-- the options in turn and keeps the first one the game accepts.
local nv_primary_weapons = {
    "0x1011000", "0x1012000", "0x1013000", "0x1015000", "0x1016000", "0x1017000", "0x1018000", "0x1019000",
    "0x101a000", "0x101b000", "0x101c000", "0x101e000", "0x101f000", "0x1020000", "0x1022000", "0x1023000",
    "0x1024000", "0x1025000", "0x1026000", "0x1027000", "0x1028000", "0x1029000", "0x102a000", "0x102b000",
    "0x1031000", "0x1032000", "0x1036000", "0x104c000", "0x104e000", "0x1054000", "0x1055000", "0x1056000",
    "0x1071000", "0x1072000", "0x1074000", "0x1075000", "0x107d000", "0x1081000", "0x1082000", "0x1083000",
    "0x1084000", "0x1085000", "0x1086000", "0x1087000", "0x1088000", "0x1089000", "0x108a000", "0x108d000",
    "0x1091000", "0x1094000", "0x1095000", "0x1096000", "0x1097000", "0x1098000", "0x1099000", "0x109a000",
    "0x109c000", "0x109d000", "0x10a0000", "0x10a1000", "0x10a2000", "0x10a4000", "0x10a5000", "0x10a6000",
}
local nv_secondary_weapons = {
    "0x1014000", "0x101d000", "0x1021000", "0x102c000", "0x102d000", "0x102e000", "0x102f000", "0x1030000",
    "0x105b000", "0x1073000", "0x1037000", "0x1039000",
}
local nv_attach_options = {
    "none", "extended_mag", "rapid_fire", "grip", "fmj", "suppressor", "bayonet", "fast_ads_smg", "fast_ads_lmg",
    "suppressor_smg", "rapid_fire_lmg", "rapid_fire_sniper", "dragon_breath",
    "lens", "reflex", "quickdraw", "high_caliber", "steady_aim", "advanced_rifling", "hollow_point",
    "fast_ads_rifle", "fast_ads_sniper", "fast_ads_shotgun", "fast_ads_pistol", "lens_smg", "lens_lmg",
    "lens_rifle", "lens_sniper", "lens_shotgun", "lens_pistol", "reflex_smg", "reflex_lmg", "reflex_rifle",
    "reflex_sniper", "reflex_shotgun", "reflex_pistol", "quickdraw_smg", "quickdraw_rifle", "high_caliber_smg",
    "high_caliber_lmg", "high_caliber_rifle", "high_caliber_sniper", "high_caliber_shotgun", "high_caliber_pistol",
    "steady_aim_smg", "steady_aim_rifle", "steady_aim_lmg", "steady_aim_sniper", "steady_aim_shotgun",
    "steady_aim_pistol", "advanced_rifling_smg", "advanced_rifling_rifle", "advanced_rifling_lmg",
    "advanced_rifling_sniper", "advanced_rifling_shotgun", "advanced_rifling_pistol", "hollow_point_smg",
    "extended_mag_smg", "extended_mag_lmg", "extended_mag_rifle", "extended_mag_sniper", "extended_mag_shotgun",
    "extended_mag_pistol", "fmj_smg", "fmj_lmg", "fmj_rifle", "fmj_sniper", "fmj_shotgun", "fmj_pistol",
    "grip_smg", "grip_lmg", "grip_rifle", "grip_sniper", "grip_shotgun", "grip_pistol", "suppressor_rifle",
    "suppressor_lmg", "suppressor_pistol", "bayonet_rifle", "bipod", "bipod_lmg", "rifle_grenade",
    "rifle_grenade_rifle", "sharpshooter", "tri_bolt", "incendiary_shells", "full_choke", "rifled_barrel",
    "4x_optic", "x4_optic", "acog", "scope",
}
local nv_lethal_options = {
    "none", "frag_grenade_mp", "thermite_mp", "frag_grenade_german_mp", "semtex_mp", "sticky_grenade_mp",
    "sticky_bomb_mp", "throwing_knife_mp", "throwing_knives_mp", "satchel_charge_mp", "satchel_mp",
    "bouncing_betty_mp", "bouncing_betty", "tripwire_mp", "trip_mine_mp", "molotov_mp",
    "incendiary_grenade_mp", "fire_bomb_mp", "mk2_grenade_mp", "frag_grenade_us_mp", "frag_grenade_uk_mp",
}
local nv_tactical_options = {
    "none", "stun_grenade_mp", "smoke_grenade_mp", "gas_grenade_mp", "signal_flare_mp", "flare_mp", "tabun_gas_mp",
    "tabun_mp", "poison_gas_mp", "no69_mp", "n69_mp", "smoke_mp", "gas_mp", "mk5_gas_mp", "tactical_insert_mp",
}
-- Division training (Perk_Slot1) for the class division: the game only accepts a
-- training that belongs to that division, and the slot must stay filled. These are
-- the six division bases used in the training item names (division index 0..5).
local nv_division_training_bases = {
    "infantry", "airborne", "armored", "mountain", "expeditionary", "resistance",
}
local nv_training_tiers = { "enlisted", "expert", "master", "grandmaster" }
-- Basic training (Perk_Slot2): every basic training in the list. The slot must stay
-- filled, so "none" is not an option here.
local nv_basic_options = {
    "specialty_class_espionage", "specialty_class_launched", "specialty_class_requisitions",
    "specialty_class_saboteur", "specialty_class_clandestine", "specialty_class_blitzkrieg",
    "specialty_class_escalation", "specialty_class_martyrdom", "specialty_class_juggernaut",
    "specialty_class_phantom", "specialty_class_instincts", "specialty_class_rifleman", "specialty_class_hustle",
    "specialty_class_lookout", "specialty_class_gunslinger", "specialty_class_ordnance", "specialty_class_undercover",
    "specialty_class_forage", "specialty_class_scoped", "specialty_class_duelist", "specialty_class_flanker",
    "specialty_class_concussed", "specialty_class_specialist", "specialty_class_catalyst", "specialty_class_hunker",
    "specialty_class_survivor", "specialty_class_hardened", "specialty_class_sharpshooter", "specialty_class_shifty",
    "specialty_class_blitz", "specialty_class_commando", "specialty_class_scavenger", "specialty_class_nimble",
    "specialty_class_dexterity", "specialty_class_skirmisher", "specialty_class_recon", "specialty_class_ghost",
    "specialty_class_tactician", "specialty_class_demolition", "specialty_class_marksman", "specialty_class_assassin",
    "specialty_class_anchor", "specialty_class_brawler", "specialty_class_guardian", "specialty_class_infiltrator",
}

local function nv_division_label(lo)
    if type(lo) ~= "table" then return "-" end
    local name = nil
    pcall(function() name = Cac.GetDivisionNameFromIndex(lo.division) end)
    name = nv_clean_text(tostring(name or ""))
    if name == "" or name == "none" then return "-" end
    return string.upper(string.sub(name, 1, 1)) .. string.sub(name, 2)
end

local function nv_class_list()
    local out = {}
    local c = (Engine and type(Engine.GetFirstActiveController) == "function" and Engine.GetFirstActiveController()) or 0
    local loc = nil
    if type(Cac) == "table" and type(Cac.GetCustomClassLoc) == "function" then
        pcall(function() loc = Cac.GetCustomClassLoc(c) end)
    end
    if not loc then return out, nil, c end
    for idx = 0, 19 do
        local ok, lo = pcall(Cac.GetLoadout, loc, idx)
        if ok and type(lo) == "table" then
            local name = ""
            pcall(function() name = tostring(select(1, Cac.GetCustomClassName(loc, idx))) end)
            name = nv_clean_text(name)
            local low = string.lower(name)
            if name == "" or low == "selection required" then name = "Custom Class " .. tostring(idx + 1) end
            out[#out + 1] = { idx = idx, name = name, lo = lo }
        end
    end
    return out, loc, c
end

-- Makes the chosen class the active class. It applies when the player respawns.
-- The game signature is Cac.SetSelectedClassIndex(controller, classIndex, location):
-- the class index is the second parameter and the class location (for example
-- "customClasses") is the last one. The result is read back right away.
local function nv_apply_class(controller, loc, idx)
    if type(Cac) ~= "table" or type(Cac.SetSelectedClassIndex) ~= "function" then return false, "unavailable" end
    if controller == nil then controller = 0 end
    if loc == nil and type(Cac.GetCustomClassLoc) == "function" then
        local ok, value = pcall(Cac.GetCustomClassLoc, controller)
        if ok then loc = value end
    end
    if loc == nil or idx == nil then return false, "no class location" end
    local ok, err = pcall(Cac.SetSelectedClassIndex, controller, idx, loc)
    if not ok then return false, tostring(err) end
    pcall(Cac.BroadcastCurrentClass, controller)
    if type(Cac.GetSelectedClassIndex) == "function" then
        local rok, now = pcall(Cac.GetSelectedClassIndex, loc)
        if rok and now ~= nil and now ~= idx then
            -- Older builds used (classIndex, location). Try it only when the read-back differs.
            local ok2 = pcall(Cac.SetSelectedClassIndex, idx, loc)
            if ok2 then
                pcall(Cac.BroadcastCurrentClass, controller)
                rok, now = pcall(Cac.GetSelectedClassIndex, loc)
            end
            if rok and now ~= nil and now ~= idx then
                return false, "selected class index stayed " .. tostring(now)
            end
        end
    end
    return true, "ok"
end

local nv_class_build_menu
local nv_class_menu_registered = false

-- True when the menu is opened from the in-match pause menu or its CLASS AND
-- VOTE MENU. The lobby and hub return false.
local function nv_class_editor_in_match()
    local top = nv_top_menu()
    local id = top and string.lower(tostring(top.id or "")) or ""
    if id == "" or id == "hub_menu" then return false end
    if string.find(id, "lobby", 1, true) then return false end
    return string.find(id, "pause", 1, true) ~= nil or id == "nv_actions_menu"
end

nv_class_build_menu = function(controller)
    local s = _1080p or 1
    local self = nv_nav_root()
    self.id = "nv_class_menu"
    -- In a match the menu only selects an existing class (APPLY ON RESPAWN).
    -- Slot edits save profile data, and the game returns the player to the main
    -- menu when a loadout edit happens in a live match. Edits stay in the lobby.
    local in_match = _G.__nv_class_in_match ~= false
    pcall(function() self:playSound("menu_open") end)
    local bg_ok, background = pcall(function()
        return LUI.MenuBuilder.BuildRegisteredType("GenericMenuBackground", { controllerIndex = controller })
    end)
    if bg_ok and background then
        background:setAnchors(0, 0, 0, 0, 0)
        background:setLeft(0, 0)
        background:setRight(0, 0)
        background:setTop(0, 0)
        background:setBottom(0, 0)
        self:addElement(background)
    else
        local bg = LUI.UIImage.new({ material = RegisterMaterial("black"), alpha = 0.88 })
        bg:setAnchorsAndPosition(0, 1, 0, 1, 0, 1920 * s, 0, 1080 * s, 0)
        self:addElement(bg)
    end

    local function nv_add_text(id, x1, y1, x2, y2, size, color, align)
        local label = LUI.UIText.new()
        label.id = id
        label:setAnchorsAndPosition(0, 1, 0, 1, x1 * s, x2 * s, y1 * s, y2 * s, 0)
        local font = FONTS and FONTS.BodyBoldFont and FONTS.BodyBoldFont.Font
        if font then label:setFont(font) end
        label:setFontSize(size, 0)
        label:setRGBFromInt(color or 0xF2ECE2, 0)
        label:setHorizontalAlignment(align or LUI.HorizontalAlignment.Left)
        label:setVerticalAlignment(LUI.VerticalAlignment.Middle)
        self:addElement(label)
        return label
    end

    local gold = 0xFFD36A
    local offwhite = 0xD8D2C8
    nv_add_text("NvClassTitle", 100, 40, 1100, 92, 34, gold, LUI.HorizontalAlignment.Left):setText(in_match and "CHANGE CLASS" or "CLASS EDITOR", 0)
    nv_add_text("NvClassHelp", 100, 96, 1840, 130, 18, offwhite, LUI.HorizontalAlignment.Left):setText(in_match
        and "Pick a class, then choose APPLY ON RESPAWN. To edit class slots, open the lobby and choose EDIT CLASS, or use CREATE A CLASS in the hub. On a gamepad use the D-pad, A and B."
        or "Select a class and CHANGE cycles a slot. APPLY ON RESPAWN uses the class. On a gamepad use the D-pad, A and B.", 0)
    local status_label = nv_add_text("NvClassStatus", 100, 786, 1840, 832, 22, gold, LUI.HorizontalAlignment.Left)
    local current_label = nv_add_text("NvClassCurrent", 820, 122, 1302, 160, 22, gold, LUI.HorizontalAlignment.Left)
    local function nv_info(id, x1, x2, y)
        local value = nv_add_text(id, x1, y, x2, y + 36, 18, offwhite, LUI.HorizontalAlignment.Left)
        value:setText("", 0)
        return value
    end
    local info_division = nv_info("NvClassDivision", 820, 1302, 166)
    local info_primary = nv_info("NvClassPrimary", 820, 1088, 212)
    local info_secondary = nv_info("NvClassSecondary", 820, 1088, 402)
    local info_lethal = nv_info("NvClassLethal", 1340, 1636, 212)
    local info_tactical = nv_info("NvClassTactical", 1340, 1636, 260)
    local info_basic = nv_info("NvClassBasic", 1340, 1636, 308)
    local info_training = nv_info("NvClassTraining", 1340, 1636, 356)
    local primary_att_labels = {}
    local secondary_att_labels = {}
    for i = 1, 4 do
        local py = 254 + (i - 1) * 36
        primary_att_labels[i] = nv_add_text("NvClassPAtt" .. tostring(i), 820, py, 1068, py + 32, 18, offwhite, LUI.HorizontalAlignment.Left)
        local sy = 444 + (i - 1) * 36
        secondary_att_labels[i] = nv_add_text("NvClassSAtt" .. tostring(i), 820, sy, 1068, sy + 32, 18, offwhite, LUI.HorizontalAlignment.Left)
    end

    local list, loc, c = nv_class_list()
    local buttons = {}
    local selected = nil
    local class_entries = {}
    local change_entries = {}
    local apply_button = nil
    local close_button = nil
    pcall(function()
        local cur = Cac.GetSelectedClassIndex(loc)
        for _, e in ipairs(list) do if e.idx == cur then selected = cur end end
    end)
    if selected == nil and list[1] then selected = list[1].idx end

    local function nv_entry_for(idx)
        for _, e in ipairs(list) do if e.idx == idx then return e end end
        return nil
    end

    local nv_refresh

    local function nv_set_status(text)
        pcall(function() status_label:setText(text, 0) end)
        if _G.__nexaverse_debug then nv_log("class editor: " .. tostring(text)) end
    end

    local function nv_reload_selected()
        local e = nv_entry_for(selected)
        if e and type(Cac) == "table" and type(Cac.GetLoadout) == "function" then
            local ok, lo = pcall(Cac.GetLoadout, loc, selected)
            if ok and type(lo) == "table" then e.lo = lo end
        end
        return e
    end

    local function nv_equip(category, widx, value)
        if in_match then
            nv_set_status("Class slots are edited in the lobby with EDIT CLASS, or in the hub with CREATE A CLASS, not in a match.")
            return false
        end
        if selected == nil or type(Cac) ~= "table" or type(Cac.EquipItem) ~= "function" then return false end
        local ok = pcall(Cac.EquipItem, c, category, widx, loc, selected, value)
        return ok == true
    end

    local function nv_norm_slot(value)
        local text = string.lower(tostring(value or ""))
        if text == "" or text == "none" or text == "0x0" then return "none" end
        return text
    end

    -- Options for the division training slot of the selected class: the four tiers
    -- of the class division. The division of the class wins; the division in the
    -- current training value is used only when it is one of the six divisions.
    -- The slot must stay filled, so there is no "none" option and the current
    -- value always stays in the list.
    local function nv_training_options_for(lo)
        local options = {}
        local current = string.lower(tostring(lo and lo.perkGUID1 or ""))
        local base = nil
        local division = lo and tonumber(lo.division) or nil
        if division ~= nil then base = nv_division_training_bases[division + 1] end
        if not base and type(Cac) == "table" and type(Cac.GetDivisionNameFromIndex) == "function" then
            local ok, name = pcall(Cac.GetDivisionNameFromIndex, lo and lo.division or 0)
            if ok and type(name) == "string" then
                local clean = string.lower((string.gsub(nv_clean_text(name), "%s+", "")))
                for _, known in ipairs(nv_division_training_bases) do
                    if clean == known then base = known; break end
                end
            end
        end
        if not base then
            local pattern_base = string.match(current, "^specialty_class_(.-)_(enlisted|expert|master|grandmaster)$")
            if pattern_base then
                for _, known in ipairs(nv_division_training_bases) do
                    if pattern_base == known then base = known; break end
                end
            end
        end
        if base then
            for _, tier in ipairs(nv_training_tiers) do
                options[#options + 1] = "specialty_class_" .. base .. "_" .. tier
            end
            if current ~= "" and current ~= "none" and current ~= "0x0" then
                local known = false
                for _, opt in ipairs(options) do if opt == current then known = true; break end end
                if not known then options[#options + 1] = current end
            end
        end
        return options
    end

    -- Options for the basic training slot of the selected class: every basic
    -- training, never "none". An unusual current value stays in the list.
    local function nv_basic_options_for(lo)
        local options = {}
        for _, opt in ipairs(nv_basic_options) do
            if opt ~= "none" then options[#options + 1] = opt end
        end
        local current = string.lower(tostring(lo and lo.perkGUID4 or ""))
        if current ~= "" and current ~= "none" and current ~= "0x0" then
            local known = false
            for _, opt in ipairs(options) do if opt == current then known = true; break end end
            if not known then options[#options + 1] = current end
        end
        return options
    end

    -- Cycles an item slot to the next option the game accepts. Weapon,
    -- attachment, lethal and tactical lists start with "none", so cycling past
    -- the last option clears the slot. The training lists never clear the slot.
    local function nv_cycle_equip(category, widx, field, options)
        local e = nv_entry_for(selected)
        if not e then return end
        if type(options) == "function" then
            local ok, built = pcall(options, e.lo)
            if not ok or type(built) ~= "table" or #built == 0 then
                nv_refresh()
                nv_set_status("No training option is available for this class.")
                return
            end
            options = built
        end
        local current = nv_norm_slot(e.lo[field])
        local start = 1
        for i, opt in ipairs(options) do
            if string.lower(opt) == current then start = i + 1; break end
        end
        if start > #options then start = 1 end
        for step = 0, #options - 1 do
            local option = options[((start - 1 + step) % #options) + 1]
            nv_equip(category, widx, option)
            local now = nv_reload_selected()
            if now and nv_norm_slot(now.lo[field]) == nv_norm_slot(option) then
                nv_refresh()
                if option == "none" then
                    nv_set_status("Slot cleared.")
                else
                    nv_set_status("Set to " .. nv_item_label(option) .. ".")
                end
                return
            end
        end
        nv_refresh()
        nv_set_status("No other option is unlocked for that slot.")
    end

    local function nv_cycle_weapon(category, field, options)
        local e = nv_entry_for(selected)
        if not e then return end
        local current = string.lower(tostring(e.lo[field] or ""))
        local start = 1
        for i, guid in ipairs(options) do
            if string.lower(guid) == current then start = i + 1; break end
        end
        if start > #options then start = 1 end
        for step = 0, #options - 1 do
            local guid = options[((start - 1 + step) % #options) + 1]
            nv_equip(category, 0, guid)
            local now = nv_reload_selected()
            if now and string.lower(tostring(now.lo[field] or "")) == string.lower(guid) then
                nv_refresh()
                nv_set_status("Weapon set to " .. nv_weapon_label(guid) .. ".")
                return
            end
        end
        nv_refresh()
        nv_set_status("No other weapon is unlocked for that slot.")
    end

    nv_refresh = function()
        for idx, button in pairs(buttons) do
            local e = nv_entry_for(idx)
            if button and button.Name and button.Name.setText then
                local text = ((idx == selected and "> " or "") .. (e and e.name or ("Class " .. tostring(idx + 1))) .. (idx == selected and " (SELECTED)" or ""))
                pcall(function() button.Name:setText(text, 0) end)
            end
        end
        local e = nv_reload_selected()
        if e and type(e.lo) == "table" then
            local lo = e.lo
            pcall(function() current_label:setText("SELECTED: " .. string.upper(e.name) .. " (CLASS " .. tostring(e.idx + 1) .. ")", 0) end)
            pcall(function() info_division:setText("DIVISION:  " .. string.upper(nv_division_label(lo)), 0) end)
            pcall(function() info_primary:setText("PRIMARY:  " .. string.upper(nv_weapon_label(lo.primaryGUID)), 0) end)
            pcall(function() info_secondary:setText("SECONDARY:  " .. string.upper(nv_weapon_label(lo.secondaryGUID)), 0) end)
            for i = 1, 4 do
                local pfield = "primaryAttachmentGUID" .. tostring(i)
                local sfield = "secondaryAttachmentGUID" .. tostring(i)
                pcall(function() primary_att_labels[i]:setText("ATT " .. tostring(i) .. ":  " .. string.upper(nv_item_label(lo[pfield])), 0) end)
                pcall(function() secondary_att_labels[i]:setText("ATT " .. tostring(i) .. ":  " .. string.upper(nv_item_label(lo[sfield])), 0) end)
            end
            pcall(function() info_lethal:setText("LETHAL:  " .. string.upper(nv_item_label(lo.lethalGUID)), 0) end)
            pcall(function() info_tactical:setText("TACTICAL:  " .. string.upper(nv_item_label(lo.tacticalGUID)), 0) end)
            pcall(function() info_basic:setText("BASIC TRAINING:  " .. string.upper(nv_item_label(lo.perkGUID4)), 0) end)
            pcall(function() info_training:setText("DIV. TRAINING:  " .. string.upper(nv_item_label(lo.perkGUID1)), 0) end)
        end
    end

    for i, e in ipairs(list) do
        local col = math.floor((i - 1) / 10)
        local row = (i - 1) % 10
        local x1 = 100 + col * 345
        local y1 = 170 + row * 50
        local idx = e.idx
        local button = nv_make_click_button(self, controller, "NvClass_" .. tostring(idx), x1, y1, x1 + 335, y1 + 42, e.name, function()
            selected = idx
            nv_set_status("")
            nv_refresh()
        end)
        buttons[idx] = button
        class_entries[#class_entries + 1] = { button = button, x1 = x1, y1 = y1, x2 = x1 + 335, y2 = y1 + 42 }
    end

    -- Edit buttons: CHANGE cycles the slot to the next option the game accepts
    -- for the selected class. The option lists start with "none", so cycling past
    -- the last option clears the slot. Every change is saved at once through
    -- Cac.EquipItem. One CHANGE button per slot keeps the menu at 36
    -- GenericButtons (20 classes, 14 CHANGE, APPLY, CLOSE); 39 or more crashed
    -- the game client in live tests. In a match the buttons are not built at
    -- all: the game boots the player to the main menu on a loadout edit.
    if not in_match then
    local nv_edit_specs = {
        { id = "NvClassPrimaryChange", x1 = 1100, y1 = 213, x2 = 1250, y2 = 247, text = "CHANGE",
          action = function() nv_cycle_weapon("Primary", "primaryGUID", nv_primary_weapons) end },
    }
    for i = 1, 4 do
        local py = 254 + (i - 1) * 36
        local sy = 444 + (i - 1) * 36
        local slot = i - 1
        local pfield = "primaryAttachmentGUID" .. tostring(i)
        local sfield = "secondaryAttachmentGUID" .. tostring(i)
        nv_edit_specs[#nv_edit_specs + 1] = { id = "NvClassPAttChange" .. tostring(i), x1 = 1100, y1 = py + 1, x2 = 1250, y2 = py + 33, text = "CHANGE",
            action = function() nv_cycle_equip("Primary_Attachment", slot, pfield, nv_attach_options) end }
        nv_edit_specs[#nv_edit_specs + 1] = { id = "NvClassSAttChange" .. tostring(i), x1 = 1100, y1 = sy + 1, x2 = 1250, y2 = sy + 33, text = "CHANGE",
            action = function() nv_cycle_equip("Secondary_Attachment", slot, sfield, nv_attach_options) end }
    end
    nv_edit_specs[#nv_edit_specs + 1] = { id = "NvClassSecondaryChange", x1 = 1100, y1 = 403, x2 = 1250, y2 = 437, text = "CHANGE",
        action = function() nv_cycle_weapon("Secondary", "secondaryGUID", nv_secondary_weapons) end }
    local function nv_add_edit(id, y, category, widx, field, options)
        nv_edit_specs[#nv_edit_specs + 1] = { id = id, x1 = 1642, y1 = y + 1, x2 = 1752, y2 = y + 33, text = "CHANGE",
            action = function() nv_cycle_equip(category, widx, field, options) end }
    end
    nv_add_edit("NvClassLethalChange", 212, "Lethal", 0, "lethalGUID", nv_lethal_options)
    nv_add_edit("NvClassTacticalChange", 260, "Tactical", 0, "tacticalGUID", nv_tactical_options)
    nv_add_edit("NvClassBasicChange", 308, "Perk_Slot2", 0, "perkGUID4", nv_basic_options_for)
    nv_add_edit("NvClassTrainingChange", 356, "Perk_Slot1", 0, "perkGUID1", nv_training_options_for)
        for _, spec in ipairs(nv_edit_specs) do
        local button = nv_make_click_button(self, controller, spec.id, spec.x1, spec.y1, spec.x2, spec.y2, spec.text, spec.action)
        change_entries[#change_entries + 1] = { button = button, x1 = spec.x1, y1 = spec.y1, x2 = spec.x2, y2 = spec.y2 }
    end
    end

    nv_refresh()

    local apply_ok, apply_b = pcall(nv_make_click_button, self, controller, "NvClassApply", 100, 720, 460, 772, "APPLY ON RESPAWN", function()
        if selected == nil then
            pcall(function() status_label:setText("Select a class first.", 0) end)
            return
        end
        local ok, msg = nv_apply_class(controller, loc, selected)
        if _G.__nexaverse_debug then nv_log("class editor apply idx=" .. tostring(selected) .. " -> " .. tostring(ok) .. " " .. tostring(msg)) end
        pcall(function() status_label:setText(ok and "Class selected. The new class applies when you respawn." or ("Could not select this class: " .. tostring(msg)), 0) end)
    end)
    if apply_ok then apply_button = apply_b end
    local function nv_close_class_menu()
        pcall(function() LUI.FlowManager.RequestLeaveMenu(self) end)
    end
    local close_ok, close_b = pcall(nv_make_click_button, self, controller, "NvClassClose", 480, 720, 780, 772, "CLOSE", nv_close_class_menu)
    if close_ok then close_button = close_b end
    local function nv_first_class_button()
        local chosen = selected ~= nil and buttons[selected] or nil
        if chosen then return chosen end
        for _, entry in ipairs(class_entries) do if entry.button then return entry.button end end
        return apply_button or close_button
    end
    local function nv_relink_class_nav()
        local entries = {}
        for _, e in ipairs(class_entries) do entries[#entries + 1] = e end
        for _, e in ipairs(change_entries) do entries[#entries + 1] = e end
        if apply_button then entries[#entries + 1] = { button = apply_button, x1 = 100, y1 = 720, x2 = 460, y2 = 772 } end
        if close_button then entries[#entries + 1] = { button = close_button, x1 = 480, y1 = 720, x2 = 780, y2 = 772 } end
        nv_nav_apply(entries)
        if apply_button and close_button then
            pcall(function()
                if apply_button.navigation then apply_button.navigation.right = close_button; apply_button.navigation.down = nil end
                if close_button.navigation then close_button.navigation.left = apply_button; close_button.navigation.down = nil end
            end)
        end
        local list = {}
        for _, e in ipairs(entries) do list[#list + 1] = e.button end
        self.__nv_nav_buttons = list
    end
    nv_relink_class_nav()
    self.__nv_first_button = nv_first_class_button()
    self.__nv_focus_first = function()
        local target = nv_first_class_button()
        if target and target.processEvent then pcall(function() target:processEvent({ name = "gain_focus" }) end) end
    end
    pcall(function()
        self:registerEventHandler("gain_focus", function() self.__nv_focus_first() end)
        self:registerEventHandler("button_secondary", nv_close_class_menu)
    end)

    local hb_ok, helper_bar = pcall(function()
        return LUI.MenuBuilder.BuildRegisteredType("button_helper_bar", { controllerIndex = controller })
    end)
    if hb_ok and helper_bar then
        pcall(function()
            helper_bar:setAnchors(0, 0, 1, 0, 0)
            helper_bar:setLeft(0, 0)
            helper_bar:setRight(0, 0)
            helper_bar:setTop(s * -105, 0)
            helper_bar:setBottom(s * -55, 0)
            self:addElement(helper_bar)
            local h = helper_bar:BeginSet()
            h = h:AddBackButton()
            h:Finish()
        end)
    end
    if _G.__nexaverse_debug then nv_log("class editor built classes=" .. tostring(#list) .. " selected=" .. tostring(selected)) end
    return self
end

local function nv_register_class_menu()
    if nv_class_menu_registered or _G.__nv_class_menu_registered then return true end
    if type(LUI) ~= "table" or type(LUI.MenuBuilder) ~= "table" or type(LUI.MenuBuilder.registerType) ~= "function" then return false end
    nv_class_menu_registered = true
    _G.__nv_class_menu_registered = true
    local ok, err = pcall(LUI.MenuBuilder.registerType, "nv_class_menu", function(_, properties)
        properties = properties or {}
        local controller = properties.controllerIndex
        if controller == nil and Engine and type(Engine.GetFirstActiveController) == "function" then controller = Engine.GetFirstActiveController() end
        return nv_class_build_menu(controller or 0)
    end)
    if _G.__nexaverse_debug then nv_log("register class menu -> " .. tostring(ok) .. " " .. tostring(err)) end
    return ok
end

local function nv_open_class_editor(controller)
    _G.__nv_class_in_match = nv_class_editor_in_match()
    nv_register_class_menu()
    if type(ACTIONS) == "table" and type(ACTIONS.OpenMenu) == "function" then
        local ok, err = pcall(ACTIONS.OpenMenu, "nv_class_menu", false, controller)
        if _G.__nexaverse_debug then nv_log("open class menu -> " .. tostring(ok) .. " " .. tostring(err)) end
        if ok then nv_focus_first_later("nv_class_menu") end
        return ok, err
    end
end

-- ---- Lower camo challenge requirements (Perseus launcher only) ----
-- Every multiplayer weapon camo challenge needs about one tenth of the stock
-- progress. The game's tracked stats stay the same. Only the targets and the
-- challenge state shown to the UI are lower, so the camo unlock checks pass at
-- the lower numbers. Multi-tier targets stay in order, for example the stock
-- 5, 10, 15, 20, 30, 40, 50, 75, 100 become 1, 2, 3, 4, 5, 6, 7, 8, 10.
local nv_camo_target_col = {}
for nv_tier = 1, 9 do nv_camo_target_col[9 + (nv_tier - 1) * 2] = nv_tier end
local nv_camo_raw_lookup = nil
local nv_camo_raw_lookup_row = nil
local nv_camo_row_cache = {}
local nv_camo_rows_by_ref = nil
local nv_camo_item_cache = {}
local nv_camo_guid_cache = nil
local nv_camo_camoref_cache = nil
local nv_camo_unlocked_state = (type(ItemLockStatus) == "table" and ItemLockStatus.Unlocked) or 0
local nv_camo_item_keys = { "guid", "itemGUID", "itemGuid", "lootName", "ref", "itemRef", "name", "baseName", "weaponName", "weaponRef", "parentRef", "camoRef", "id", "itemId", "itemID" }

local function nv_camo_file()
    if type(AllChallengesTable) == "table" and type(AllChallengesTable.File) == "string" then return AllChallengesTable.File end
    return "mp/allChallengesTable.csv"
end

local function nv_unlock_file()
    if type(UnlockTable) == "table" and type(UnlockTable.File) == "string" then return UnlockTable.File end
    return "mp/unlockTable.csv"
end

local function nv_camo_is_ref(ref)
    return type(ref) == "string" and string.sub(string.lower(ref), 1, 7) == "ch_camo"
end

local function nv_camo_row_info(row)
    if type(row) ~= "number" then return nil end
    local cached = nv_camo_row_cache[row]
    if cached ~= nil then
        if cached then return cached end
        return nil
    end
    local info = nil
    if nv_camo_raw_lookup_row then
        local file = nv_camo_file()
        local ok, ref = pcall(nv_camo_raw_lookup_row, file, row, 0)
        if ok and nv_camo_is_ref(ref) then
            local candidate = { row = row, ref = ref, targets = {}, reduced = {} }
            local previous = 0
            for tier = 1, 9 do
                local okv, value = pcall(nv_camo_raw_lookup_row, file, row, 9 + (tier - 1) * 2)
                local n = okv and tonumber(value) or nil
                if n == nil or n <= 0 then break end
                candidate.targets[tier] = n
                local reduced = math.ceil(n / 10)
                if reduced < 1 then reduced = 1 end
                if tier > 1 and reduced <= previous then reduced = previous + 1 end
                previous = reduced
                candidate.reduced[tier] = reduced
                candidate.numTiers = tier
            end
            if candidate.numTiers and candidate.numTiers > 0 then info = candidate end
        end
    end
    nv_camo_row_cache[row] = info or false
    return info
end

local function nv_camo_build_ref_map()
    if nv_camo_rows_by_ref then return nv_camo_rows_by_ref end
    nv_camo_rows_by_ref = {}
    if not nv_camo_raw_lookup_row then return nv_camo_rows_by_ref end
    local file = nv_camo_file()
    local okc, count = pcall(Engine.TableLookupGetRowCount, file)
    count = tonumber(count) or 0
    for row = 0, count - 1 do
        local ok, ref = pcall(nv_camo_raw_lookup_row, file, row, 0)
        if ok and nv_camo_is_ref(ref) then
            local info = nv_camo_row_info(row)
            if info then nv_camo_rows_by_ref[ref] = info end
        end
    end
    return nv_camo_rows_by_ref
end

local function nv_camo_info(ref)
    if not nv_camo_is_ref(ref) then return nil end
    local map = nv_camo_build_ref_map()
    return map[ref]
end

-- Raw challenge progress for a camo challenge. The engine getter and the global
-- helper return the same counter; a zero or missing value from one of them must
-- not hide real progress, so the larger value wins. The game's tracked stats stay
-- untouched; only the shown targets are lower.
local function nv_camo_progress(controller, ref)
    if controller == nil then controller = 0 end
    local best = nil
    local engine_fn = Engine and Engine.GetChallengeProgress
    if type(engine_fn) == "function" then
        local ok, value = pcall(engine_fn, controller, ref)
        local n = ok and tonumber(value) or nil
        if n and n >= 0 then best = n end
    end
    local helper_fn = rawget(_G, "GetChallengeProgress")
    if type(helper_fn) == "function" then
        local ok, value = pcall(helper_fn, controller, ref)
        local n = ok and tonumber(value) or nil
        if n and n >= 0 and (best == nil or n > best) then best = n end
    end
    if best == nil then return 0 end
    return best
end

local function nv_camo_state(info, controller)
    local progress = nv_camo_progress(controller, info.ref)
    local done = 0
    for tier = 1, info.numTiers do
        if progress >= info.reduced[tier] then done = done + 1 end
    end
    local state = done + 1
    if state > info.numTiers + 1 then state = info.numTiers + 1 end
    return state, progress
end

local function nv_camo_is_complete(info, controller)
    local state = nv_camo_state(info, controller)
    return state > info.numTiers
end

local function nv_camo_item(item_id)
    if type(item_id) ~= "string" or item_id == "" then return nil end
    local key = string.lower(item_id)
    local cached = nv_camo_item_cache[key]
    if cached ~= nil then
        if cached then return cached end
        return nil
    end
    local info = nil
    if nv_camo_raw_lookup then
        local ok, challenge = pcall(nv_camo_raw_lookup, nv_unlock_file(), 0, item_id, 3)
        if not (ok and nv_camo_is_ref(challenge)) and item_id ~= key then
            ok, challenge = pcall(nv_camo_raw_lookup, nv_unlock_file(), 0, key, 3)
        end
        if ok and nv_camo_is_ref(challenge) then
            local chinfo = nv_camo_info(challenge)
            if chinfo then
                info = { item_id = item_id, challenge = challenge, info = chinfo }
            else
                -- Tier rewards use tier-suffixed refs, for example ch_camo_m1garand_mp_1.
                local base_ref, tier_text = string.match(challenge, "^(.-)_(%d+)$")
                if base_ref then
                    local base_info = nv_camo_info(base_ref)
                    local tier_number = tonumber(tier_text)
                    if base_info and tier_number and tier_number >= 1 and tier_number <= base_info.numTiers then
                        info = { item_id = item_id, challenge = challenge, info = base_info, required_tier = tier_number }
                    end
                end
            end
        end
    end
    nv_camo_item_cache[key] = info or false
    return info
end

local function nv_camo_ref_from_guid(guid)
    if type(guid) ~= "string" then return nil end
    local g = string.lower(nv_clean_text(guid))
    if g == "" or g == "0x0" then return nil end
    local fn = Engine and Engine.GetItemReferenceFromGUID
    if type(fn) == "function" then
        local ok, ref = pcall(fn, guid)
        if ok and type(ref) == "string" and ref ~= "" and ref ~= "0x0" then return ref end
    end
    if not nv_camo_guid_cache then
        nv_camo_guid_cache = {}
        if nv_camo_raw_lookup_row then
            local file = nv_unlock_file()
            local okc, count = pcall(Engine.TableLookupGetRowCount, file)
            count = tonumber(count) or 0
            local guidfn = Engine.GetItemGUIDFromReference
            for row = 0, count - 1 do
                local ok, typ = pcall(nv_camo_raw_lookup_row, file, row, 1)
                if ok and typ == "weaponCamo" then
                    local okc2, ch = pcall(nv_camo_raw_lookup_row, file, row, 3)
                    if okc2 and nv_camo_is_ref(ch) and type(guidfn) == "function" then
                        local oki, id = pcall(nv_camo_raw_lookup_row, file, row, 0)
                        if oki and type(id) == "string" and id ~= "" then
                            local okg, gg = pcall(guidfn, id)
                            if okg and type(gg) == "string" and gg ~= "0x0" then nv_camo_guid_cache[string.lower(gg)] = id end
                        end
                    end
                end
            end
        end
    end
    return nv_camo_guid_cache[g]
end

local function nv_camo_items_for_camo_ref(camo_ref)
    if nv_camo_camoref_cache then return nv_camo_camoref_cache[camo_ref] or {} end
    nv_camo_camoref_cache = {}
    if nv_camo_raw_lookup_row then
        local file = nv_unlock_file()
        local okc, count = pcall(Engine.TableLookupGetRowCount, file)
        count = tonumber(count) or 0
        for row = 0, count - 1 do
            local ok, typ = pcall(nv_camo_raw_lookup_row, file, row, 1)
            if ok and typ == "weaponCamo" then
                local okc2, ch = pcall(nv_camo_raw_lookup_row, file, row, 3)
                if okc2 and nv_camo_is_ref(ch) then
                    local oki, id = pcall(nv_camo_raw_lookup_row, file, row, 0)
                    if oki and type(id) == "string" then
                        local suffix = string.match(string.lower(id), "%s([^%s]+)$")
                        if suffix then
                            local list = nv_camo_camoref_cache[suffix]
                            if not list then list = {}; nv_camo_camoref_cache[suffix] = list end
                            list[#list + 1] = id
                        end
                    end
                end
            end
        end
    end
    return nv_camo_camoref_cache[camo_ref] or {}
end

local function nv_camo_is_known_ref(camo_ref)
    if type(CamoTable) ~= "table" or type(CamoTable.File) ~= "string" then return false end
    local col = (CamoTable.Cols and CamoTable.Cols.Ref) or 1
    local ok, found = pcall(Engine.TableLookup, CamoTable.File, col, camo_ref, col)
    return ok and type(found) == "string" and found ~= ""
end

local function nv_camo_resolve_item(value, controller, hints)
    if type(value) ~= "string" then return nil end
    local text = nv_clean_text(value)
    if text == "" then return nil end
    local low = string.lower(text)
    if low == "none" or low == "0x0" then return nil end
    if string.sub(low, 1, 2) == "0x" then
        local guid_ref = nv_camo_ref_from_guid(text)
        if guid_ref then return nv_camo_item(guid_ref) end
        return nil
    end
    local direct = nv_camo_item(text)
    if direct then return direct end
    if not string.find(low, " ", 1, true) and type(hints) == "table" then
        local camo = string.gsub(low, "^camo_", "")
        for _, hint in ipairs(hints) do
            if type(hint) == "string" and hint ~= "" and #hint <= 64 then
                local h = string.lower(nv_clean_text(hint))
                local names = {}
                if string.sub(h, 1, 2) == "0x" then
                    if type(Cac) == "table" and type(Cac.GetWeaponNameFromLootGuid) == "function" then
                        local ok, asset = pcall(Cac.GetWeaponNameFromLootGuid, hint)
                        if ok and type(asset) == "string" and asset ~= "" then names[#names + 1] = asset end
                    end
                elseif not string.find(h, " ", 1, true) and not string.find(h, "camo", 1, true) then
                    names[#names + 1] = h
                end
                for _, name in ipairs(names) do
                    local base = string.gsub(string.gsub(name, "_mp$", ""), "_zm$", "")
                    for _, w in ipairs({ name, base }) do
                        if w ~= "" and w ~= camo then
                            local found = nv_camo_item(w .. " " .. camo)
                            if found then return found end
                        end
                    end
                end
            end
        end
    end
    return nil
end

local function nv_camo_collect_strings(args, out)
    if type(args) ~= "table" then return out end
    local count = 0
    for i = 1, #args do
        local value = args[i]
        local tv = type(value)
        if tv == "string" then
            out[#out + 1] = value
        elseif tv == "table" then
            for _, key in ipairs(nv_camo_item_keys) do
                local v = value[key]
                if type(v) == "string" then out[#out + 1] = v end
            end
            for _, v in pairs(value) do
                count = count + 1
                if count > 60 then break end
                if type(v) == "string" and #v <= 80 then
                    local low = string.lower(v)
                    if string.sub(low, 1, 2) == "0x" or string.find(v, " ", 1, true) then
                        out[#out + 1] = v
                    end
                end
            end
        end
    end
    return out
end

local function nv_camo_item_unlocked(item, controller)
    if type(item) ~= "table" or type(item.info) ~= "table" then return false end
    if item.required_tier then
        local state = nv_camo_state(item.info, controller)
        return state >= item.required_tier + 1
    end
    return nv_camo_is_complete(item.info, controller)
end

local function nv_camo_find_unlocked_item(controller, args)
    local strings = {}
    nv_camo_collect_strings(args, strings)
    local explicit_camo = false
    for _, value in ipairs(strings) do
        if type(value) == "string" then
            local low = string.lower(nv_clean_text(value))
            if string.sub(low, 1, 2) == "0x" or string.find(low, " ", 1, true) then
                local item = nv_camo_resolve_item(value, controller, nil)
                if item then
                    explicit_camo = true
                    if nv_camo_item_unlocked(item, controller) then return item end
                end
            end
        end
    end
    if explicit_camo then return nil end
    for _, value in ipairs(strings) do
        if type(value) == "string" then
            local text = nv_clean_text(value)
            local low = string.lower(text)
            if low ~= "" and string.sub(low, 1, 2) ~= "0x" and not string.find(low, " ", 1, true) then
                local item = nv_camo_resolve_item(text, controller, strings)
                if item and nv_camo_item_unlocked(item, controller) then return item end
            end
        end
    end
    return nil
end

local function nv_install_camo_rules()
    if _G.__nv_camo_rules_installed then return end
    _G.__nv_camo_rules_installed = true
    if type(Engine) ~= "table" then return end
    nv_camo_raw_lookup = Engine.TableLookup
    nv_camo_raw_lookup_row = Engine.TableLookupByRow
    local raw_engine_state = Engine.GetChallengeState
    local raw_engine_lock = Engine.GetItemLockState
    local function raw_global(name)
        local ok, fn = pcall(function() return _G[name] end)
        if ok and type(fn) == "function" then return fn end
        return nil
    end
    local raw_get_field = raw_global("GetFieldForChallenge")
    local raw_get_target_row = raw_global("GetChallengeTargetByRow")
    local raw_get_target = raw_global("GetChallengeTarget")
    local raw_get_data = raw_global("GetChallengeData")
    local raw_get_state = raw_global("GetChallengeState")

    if type(nv_camo_raw_lookup) == "function" then
        local orig_lookup = nv_camo_raw_lookup
        Engine.TableLookup = function(tbl, col, value, return_col, ...)
            if tbl == nv_camo_file() and nv_camo_target_col[return_col] and type(value) == "string" and nv_camo_is_ref(value) then
                local ok, info = pcall(nv_camo_info, value)
                if ok and info then
                    local reduced = info.reduced[nv_camo_target_col[return_col]] or info.reduced[info.numTiers]
                    if reduced ~= nil then return reduced end
                end
            end
            return orig_lookup(tbl, col, value, return_col, ...)
        end
    end
    if type(nv_camo_raw_lookup_row) == "function" then
        local orig_row = nv_camo_raw_lookup_row
        Engine.TableLookupByRow = function(tbl, row, col, ...)
            if tbl == nv_camo_file() and nv_camo_target_col[col] then
                local ok, info = pcall(nv_camo_row_info, row)
                if ok and info then
                    local reduced = info.reduced[nv_camo_target_col[col]] or info.reduced[info.numTiers]
                    if reduced ~= nil then return reduced end
                end
            end
            return orig_row(tbl, row, col, ...)
        end
    end
    local function nv_camo_state_override(controller, ref)
        if not nv_camo_is_ref(ref) then return nil end
        local info = nv_camo_info(ref)
        if not info then return nil end
        local state = nv_camo_state(info, controller)
        return state
    end
    if type(raw_engine_state) == "function" then
        Engine.GetChallengeState = function(controller, ref, ...)
            local state = nv_camo_state_override(controller, ref)
            if state ~= nil then return state end
            return raw_engine_state(controller, ref, ...)
        end
    end
    if raw_get_state then
        GetChallengeState = function(controller, ref, ...)
            local state = nv_camo_state_override(controller, ref)
            if state ~= nil then return state end
            return raw_get_state(controller, ref, ...)
        end
    end
    if raw_get_field then
        GetFieldForChallenge = function(ref, col, ...)
            if nv_camo_target_col[col] and nv_camo_is_ref(ref) then
                local info = nv_camo_info(ref)
                if info then
                    local reduced = info.reduced[nv_camo_target_col[col]] or info.reduced[info.numTiers]
                    if reduced ~= nil then return reduced end
                end
            end
            return raw_get_field(ref, col, ...)
        end
    end
    local function nv_camo_reduced_tier(info, tier)
        local t = tonumber(tier) or 1
        if t < 1 then t = 1 end
        if t > info.numTiers then t = info.numTiers end
        return info.reduced[t]
    end
    if raw_get_target_row then
        GetChallengeTargetByRow = function(row, tier, ...)
            local info = nv_camo_row_info(row)
            if info then return nv_camo_reduced_tier(info, tier) end
            return raw_get_target_row(row, tier, ...)
        end
    end
    if raw_get_target then
        GetChallengeTarget = function(ref, tier, ...)
            if nv_camo_is_ref(ref) then
                local info = nv_camo_info(ref)
                if info then return nv_camo_reduced_tier(info, tier) end
            end
            return raw_get_target(ref, tier, ...)
        end
    end
    -- Fills the display fields for one camo challenge row: lower target, capped
    -- progress, reduced tier and the description number. Other challenges pass through.
    local function nv_camo_apply_data(data, controller, ref)
        if type(data) ~= "table" or type(ref) ~= "string" or not nv_camo_is_ref(ref) then return data end
        local info = nv_camo_info(ref)
        if not info then return data end
        local state, progress = nv_camo_state(info, controller)
        local n = info.numTiers
        local completed = state > n
        local tier = state
        if tier > n then tier = n end
        if tier < 1 then tier = 1 end
        local target = info.reduced[tier]
        local shown = progress
        if shown > target then shown = target end
        if completed then shown = target end
        local raw_state = 1
        for i = 1, n do
            if progress >= info.targets[i] then raw_state = i + 1 end
        end
        local raw_tier = raw_state
        if raw_tier > n then raw_tier = n end
        if raw_tier < 1 then raw_tier = 1 end
        data.Ref = ref
        data.NumTiers = n
        data.ActiveTier = tier
        data.Progress = shown
        data.MaxProgress = target
        data.Completed = completed
        if completed then
            data.PercentProgress = 100
        elseif target > 0 and shown > 0 then
            data.PercentProgress = math.floor(shown * 100 / target)
            if data.PercentProgress > 99 then data.PercentProgress = 99 end
        else
            data.PercentProgress = 0
        end
        data.ProgressText = tostring(shown) .. " / " .. tostring(target)
        if type(data.Desc) == "string" and info.targets[raw_tier] and info.targets[raw_tier] ~= target then
            local pattern = "%f[%d]" .. tostring(info.targets[raw_tier]) .. "%f[%D]"
            local replaced, count = string.gsub(data.Desc, pattern, tostring(target), 1)
            if count > 0 then data.Desc = replaced end
        end
        return data
    end
    if raw_get_data then
        GetChallengeData = function(controller, ref, ...)
            local data = raw_get_data(controller, ref, ...)
            return nv_camo_apply_data(data, controller, ref)
        end
    end
    -- The camo list and the other challenge helpers use their own copies of the
    -- challenge rows. Wrap them too, so every screen shows the lower target and
    -- the real tracked progress of the challenge.
    local raw_get_all_data = raw_global("GetChallengesData")
    if raw_get_all_data then
        GetChallengesData = function(controller, refs, ...)
            local result = raw_get_all_data(controller, refs, ...)
            if type(result) == "table" then
                for i, entry in ipairs(result) do
                    if type(entry) == "table" then
                        local ref = entry.Ref or entry.ref
                        if type(ref) ~= "string" and type(refs) == "table" and type(refs[i]) == "string" then ref = refs[i] end
                        if type(ref) == "string" then nv_camo_apply_data(entry, controller, ref) end
                    end
                end
            end
            return result
        end
    end
    local raw_get_override_data = raw_global("GetChallengeDataOverrideTargetAndProgress")
    if raw_get_override_data then
        GetChallengeDataOverrideTargetAndProgress = function(controller, ref, ...)
            local result = { raw_get_override_data(controller, ref, ...) }
            if type(result[1]) == "table" then
                local target_ref = result[1].Ref
                if type(target_ref) ~= "string" then target_ref = ref end
                nv_camo_apply_data(result[1], controller, target_ref)
            end
            local unpack_fn = unpack or table.unpack
            return unpack_fn(result)
        end
    end
    local raw_get_progress_target = raw_global("GetChallengeProgressTarget")
    if raw_get_progress_target then
        GetChallengeProgressTarget = function(controller, ref, tier, ...)
            local target = raw_get_progress_target(controller, ref, tier, ...)
            if type(target) == "number" and nv_camo_is_ref(ref) then
                local info = nv_camo_info(ref)
                if info then
                    local t = tonumber(tier) or 1
                    if t < 1 then t = 1 end
                    if t > info.numTiers then t = info.numTiers end
                    return info.reduced[t]
                end
            end
            return target
        end
    end
    if type(raw_engine_lock) == "function" then
        Engine.GetItemLockState = function(controller, ...)
            local item = nv_camo_find_unlocked_item(controller, { ... })
            if item then return "Unlocked", nv_camo_unlocked_state, "" end
            return raw_engine_lock(controller, ...)
        end
    end
    if type(Customization) == "table" and type(Customization.GetLockState) == "function" then
        local raw_lock_state = Customization.GetLockState
        Customization.GetLockState = function(controller, category, weapon_class, ref, guid, ...)
            -- The camo can arrive under different category names. The resolver only
            -- matches real camo item IDs, GUIDs and weapon name hints, so all other
            -- items fall through to the stock lock check unchanged.
            local ok, item = pcall(nv_camo_find_unlocked_item, controller, { weapon_class, ref, guid, ... })
            if ok and item then return "Unlocked", nv_camo_unlocked_state end
            return raw_lock_state(controller, category, weapon_class, ref, guid, ...)
        end
    end
    if type(Cac) == "table" then
        if type(Cac.GetItemLockState) == "function" then
            local raw_item_lock = Cac.GetItemLockState
            Cac.GetItemLockState = function(controller, ...)
                local item = nv_camo_find_unlocked_item(controller, { ... })
                if item then return "Unlocked", nv_camo_unlocked_state, "" end
                return raw_item_lock(controller, ...)
            end
        end
        if type(Cac.PushLootDataToDataModel) == "function" then
            local raw_push = Cac.PushLootDataToDataModel
            Cac.PushLootDataToDataModel = function(category, item, model, controller, ...)
                if type(item) == "table" then
                    local ok, found = pcall(nv_camo_find_unlocked_item, controller, { item, model })
                    if ok and found then
                        item.lockState = "Unlocked"
                        item.lockStatus = nv_camo_unlocked_state
                    end
                end
                return raw_push(category, item, model, controller, ...)
            end
        end
    end
end
pcall(nv_install_camo_rules)

-- Gamepad menu for the in-match pause screen: EDIT CLASS, VOTE NEXT MATCH and BACK.
local nv_actions_build_menu
local nv_actions_menu_registered = false

local function nv_actions_menu_open()
    local top = nv_top_menu()
    return top ~= nil and string.lower(tostring(top.id or "")) == "nv_actions_menu"
end

nv_actions_build_menu = function(controller)
    local s = _1080p or 1
    local self = nv_nav_root()
    self.id = "nv_actions_menu"
    pcall(function() self:playSound("menu_open") end)
    local bg_ok, background = pcall(function()
        return LUI.MenuBuilder.BuildRegisteredType("GenericMenuBackground", { controllerIndex = controller })
    end)
    if bg_ok and background then
        background:setAnchors(0, 0, 0, 0, 0)
        background:setLeft(0, 0)
        background:setRight(0, 0)
        background:setTop(0, 0)
        background:setBottom(0, 0)
        self:addElement(background)
    else
        local bg = LUI.UIImage.new({ material = RegisterMaterial("black"), alpha = 0.88 })
        bg:setAnchorsAndPosition(0, 1, 0, 1, 0, 1920 * s, 0, 1080 * s, 0)
        self:addElement(bg)
    end
    local function add_text(id, x1, y1, x2, y2, size, color, align)
        local label = LUI.UIText.new()
        label.id = id
        label:setAnchorsAndPosition(0, 1, 0, 1, x1 * s, x2 * s, y1 * s, y2 * s, 0)
        local font = FONTS and FONTS.BodyBoldFont and FONTS.BodyBoldFont.Font
        if font then label:setFont(font) end
        label:setFontSize(size, 0)
        label:setRGBFromInt(color or 0xF2ECE2, 0)
        label:setHorizontalAlignment(align or LUI.HorizontalAlignment.Left)
        label:setVerticalAlignment(LUI.VerticalAlignment.Middle)
        self:addElement(label)
        return label
    end
    local gold = 0xFFD36A
    local offwhite = 0xD8D2C8
    add_text("NvActionsTitle", 100, 50, 1400, 102, 34, gold, LUI.HorizontalAlignment.Left):setText("CLASS AND VOTE MENU", 0)
    add_text("NvActionsHelp", 100, 106, 1840, 142, 18, offwhite, LUI.HorizontalAlignment.Left):setText("Use the D-pad and A. B returns to the pause menu.", 0)
    local function close()
        pcall(function() LUI.FlowManager.RequestLeaveMenu(self) end)
    end
    local buttons = {}
    local entries = {}
    local specs = {
        { id = "NvActionsEditClass", y1 = 330, text = "EDIT CLASS", action = function() close(); nv_open_class_editor(controller) end },
        { id = "NvActionsVote", y1 = 410, text = "VOTE NEXT MATCH", action = function() close(); nv_open_vote_menu(controller) end },
        { id = "NvActionsBack", y1 = 490, text = "BACK", action = function() close() end },
    }
    for _, spec in ipairs(specs) do
        local button = nv_make_click_button(self, controller, spec.id, 660, spec.y1, 1260, spec.y1 + 52, spec.text, spec.action)
        buttons[#buttons + 1] = button
        entries[#entries + 1] = { button = button, x1 = 660, y1 = spec.y1, x2 = 1260, y2 = spec.y1 + 52 }
    end
    nv_nav_apply(entries)
    self.__nv_first_button = buttons[1]
    self.__nv_nav_buttons = buttons
    self.__nv_focus_first = function()
        if buttons[1] and buttons[1].processEvent then pcall(function() buttons[1]:processEvent({ name = "gain_focus" }) end) end
    end
    pcall(function()
        self:registerEventHandler("gain_focus", function() self.__nv_focus_first() end)
        self:registerEventHandler("button_secondary", close)
    end)
    local hb_ok, helper_bar = pcall(function()
        return LUI.MenuBuilder.BuildRegisteredType("button_helper_bar", { controllerIndex = controller })
    end)
    if hb_ok and helper_bar then
        pcall(function()
            helper_bar:setAnchors(0, 0, 1, 0, 0)
            helper_bar:setLeft(0, 0)
            helper_bar:setRight(0, 0)
            helper_bar:setTop(s * -105, 0)
            helper_bar:setBottom(s * -55, 0)
            self:addElement(helper_bar)
            local h = helper_bar:BeginSet()
            h = h:AddBackButton()
            h:Finish()
        end)
    end
    return self
end

local function nv_register_actions_menu()
    if nv_actions_menu_registered or _G.__nv_actions_menu_registered then return true end
    if type(LUI) ~= "table" or type(LUI.MenuBuilder) ~= "table" or type(LUI.MenuBuilder.registerType) ~= "function" then return false end
    nv_actions_menu_registered = true
    _G.__nv_actions_menu_registered = true
    local ok, err = pcall(LUI.MenuBuilder.registerType, "nv_actions_menu", function(_, properties)
        properties = properties or {}
        local controller = properties.controllerIndex
        if controller == nil and Engine and type(Engine.GetFirstActiveController) == "function" then controller = Engine.GetFirstActiveController() end
        return nv_actions_build_menu(controller or 0)
    end)
    if _G.__nexaverse_debug then nv_log("register actions menu -> " .. tostring(ok) .. " " .. tostring(err)) end
    return ok
end

local function nv_open_actions_menu(controller)
    nv_register_actions_menu()
    if type(ACTIONS) == "table" and type(ACTIONS.OpenMenu) == "function" then
        local ok, err = pcall(ACTIONS.OpenMenu, "nv_actions_menu", false, controller)
        if _G.__nexaverse_debug then nv_log("open actions menu -> " .. tostring(ok) .. " " .. tostring(err)) end
        if ok then nv_focus_first_later("nv_actions_menu") end
        return ok, err
    end
end
pcall(nv_register_actions_menu)

-- In-match pause menu: add the Edit Class and Vote Next Match buttons.
-- Pause menu buttons: pause pages hide elements added to their root, so the two
-- buttons live on a small layer on the persistent foreground. The poll timer
-- shows the layer while the pause menu is the top menu and hides it otherwise.
local nv_pause_layer = nil
local nv_pause_shown = nil
local nv_pause_builders_logged = false

local function nv_pause_debug_builders()
    if nv_pause_builders_logged or not _G.__nexaverse_debug then return end
    nv_pause_builders_logged = true
    local builders = LUI and LUI.MenuBuilder and LUI.MenuBuilder.m_types_build
    if type(builders) ~= "table" then nv_log("no builders table"); return end
    local keys = {}
    for k, v in pairs(builders) do
        local lk = string.lower(tostring(k))
        if string.find(lk, "pause", 1, true) or string.find(lk, "division", 1, true)
            or string.find(lk, "loadout", 1, true) or string.find(lk, "cac", 1, true)
            or string.find(lk, "edit", 1, true) or string.find(lk, "soldier", 1, true) then
            keys[#keys + 1] = tostring(k)
        end
    end
    table.sort(keys)
    nv_log("builders: " .. table.concat(keys, ","))
end

local function nv_pause_menu_open()
    local top = nv_top_menu()
    if not top then return false end
    return string.find(string.lower(tostring(top.id or "")), "pause", 1, true) ~= nil
end

-- Controller buttons go to the focused pause menu button. Intercept gamepad
-- events while the pause menu is open and open the class and vote menu on X or Y.
local function nv_install_pause_gamepad_hook()
    if _G.__nv_pause_gamepad_hook then return end
    if type(LUI) ~= "table" or type(LUI.UIElement) ~= "table" or type(LUI.UIElement.processEvent) ~= "function" then return end
    _G.__nv_pause_gamepad_hook = true
    local raw_process = LUI.UIElement.processEvent
    LUI.UIElement.processEvent = function(element, event, ...)
        if type(event) == "table" and event.name == "gamepad_button" then
            local ok, handled = pcall(function()
                if not nv_pause_menu_open() or nv_actions_menu_open() then return false end
                if not nv_gamepad_alt_pressed(element, event) then return false end
                local controller = Engine and type(Engine.GetFirstActiveController) == "function" and Engine.GetFirstActiveController() or 0
                nv_open_actions_menu(controller)
                pcall(function() if type(ACTIONS) == "table" and type(ACTIONS.PlaySelectSound) == "function" then ACTIONS.PlaySelectSound() end end)
                return true
            end)
            if ok and handled then return end
        end
        return raw_process(element, event, ...)
    end
end
pcall(nv_install_pause_gamepad_hook)

local function nv_build_pause_layer(foreground, controller)
    local s = _1080p or 1
    local layer = LUI.UIElement.new({
        left = 0, right = 0, top = 0, bottom = 0,
        leftAnchor = true, rightAnchor = true, topAnchor = true, bottomAnchor = true,
    })
    layer.id = "NvPauseLayer"
    local hint = LUI.UIText.new()
    hint.id = "NvPauseGamepadHint"
    hint:setAnchorsAndPosition(0, 1, 0, 1, 90 * s, 1300 * s, 884 * s, 908 * s, 0)
    local hint_font = FONTS and FONTS.BodyBoldFont and FONTS.BodyBoldFont.Font
    if hint_font then pcall(function() hint:setFont(hint_font) end) end
    pcall(function() hint:setFontSize(15, 0) end)
    pcall(function() hint:setRGBFromInt(0xFFD36A, 0) end)
    pcall(function() hint:setHorizontalAlignment(LUI.HorizontalAlignment.Left) end)
    pcall(function() hint:setVerticalAlignment(LUI.VerticalAlignment.Middle) end)
    pcall(function() hint:setText("GAMEPAD: PRESS X OR Y FOR CLASS / VOTE", 0) end)
    layer:addElement(hint)
    local ok1, err1 = pcall(nv_make_click_button, layer, controller, "NvPauseEditClass", 90, 914, 350, 962, "EDIT CLASS", function()
        if not nv_pause_menu_open() then return end
        local ok, err = pcall(nv_open_class_editor, controller)
        if _G.__nexaverse_debug then nv_log("edit class -> " .. tostring(ok) .. " " .. tostring(err)) end
    end)
    local ok2, err2 = pcall(nv_make_click_button, layer, controller, "NvPauseVote", 364, 914, 674, 962, "VOTE NEXT MATCH", function()
        if not nv_pause_menu_open() then return end
        nv_open_vote_menu(controller)
    end)
    foreground:addElement(layer)
    if _G.__nexaverse_debug then nv_log("pause layer buttons: edit=" .. tostring(ok1) .. " " .. tostring(err1) .. " vote=" .. tostring(ok2) .. " " .. tostring(err2)) end
    return layer
end

local function nv_set_pause_layer(show)
    if nv_pause_shown == show then return end
    local root = Engine and Engine.GetLuiRoot and Engine.GetLuiRoot() or nil
    local foreground = root and root.persistentForeground or nil
    if not foreground then return end
    nv_pause_shown = show
    if show then
        nv_pause_debug_builders()
        if nv_pause_layer == nil then
            local controller = Engine and type(Engine.GetFirstActiveController) == "function" and Engine.GetFirstActiveController() or 0
            pcall(function() nv_pause_layer = nv_build_pause_layer(foreground, controller) end)
            if _G.__nexaverse_debug then nv_log("pause layer built " .. tostring(nv_pause_layer ~= nil)) end
        end
        if nv_pause_layer then
            pcall(function() nv_pause_layer:setAlpha(1, 0) end)
            pcall(function() nv_pause_layer:setVisible(true) end)
        end
    else
        -- Hide the buttons when the pause menu closes: remove the layer from the
        -- foreground and build a fresh one the next time the pause menu opens.
        if nv_pause_layer then
            pcall(function() nv_pause_layer:setAlpha(0, 0) end)
            pcall(function() nv_pause_layer:setVisible(false) end)
            pcall(function() foreground:removeElement(nv_pause_layer) end)
            nv_pause_layer = nil
        end
    end
end

local function nv_add_pause_gamepad(menu, controller)
    if not menu or menu.__nv_pause_gamepad then return end
    menu.__nv_pause_gamepad = true
    pcall(function()
        menu:addEventHandler("gamepad_button", function(element, event)
            if nv_gamepad_alt_pressed(menu, event) and nv_pause_menu_open() and not nv_actions_menu_open() then
                if _G.__nexaverse_debug then nv_log("pause gamepad action menu") end
                local target = controller
                if target == nil and Engine and type(Engine.GetFirstActiveController) == "function" then target = Engine.GetFirstActiveController() end
                nv_open_actions_menu(target or 0)
                pcall(function() if type(ACTIONS) == "table" and type(ACTIONS.PlaySelectSound) == "function" then ACTIONS.PlaySelectSound() end end)
            end
        end)
    end)
end

local function nv_add_pause_actions(menu, controller)
    nv_set_pause_layer(true)
    nv_pause_debug_builders()
    nv_add_pause_gamepad(menu, controller)
end

-- Lobby screen: add the Vote Next Match button to the dedicated lobby page.
local function nv_add_lobby_vote(page, controller)
    if not page or page.__nv_lobby_vote then return end
    page.__nv_lobby_vote = true
    local s = _1080p or 1
    local title = LUI.UIText.new()
    title:setAnchorsAndPosition(0, 1, 0, 1, 1250 * s, 1850 * s, 300 * s, 340 * s, 0)
    local font = FONTS and FONTS.BodyBoldFont and FONTS.BodyBoldFont.Font
    if font then title:setFont(font) end
    title:setFontSize(28, 0)
    title:setRGBFromInt(0xFFD36A, 0)
    title:setHorizontalAlignment(LUI.HorizontalAlignment.Left)
    title:setVerticalAlignment(LUI.VerticalAlignment.Middle)
    title:setText("VOTE FOR THE NEXT MATCH", 0)
    page:addElement(title)
    local desc = LUI.UIText.new()
    desc:setAnchorsAndPosition(0, 1, 0, 1, 1250 * s, 1850 * s, 344 * s, 380 * s, 0)
    if FONTS and FONTS.BodyFont and FONTS.BodyFont.Font then desc:setFont(FONTS.BodyFont.Font) end
    desc:setFontSize(18, 0)
    desc:setRGBFromInt(0xD8D2C8, 0)
    desc:setHorizontalAlignment(LUI.HorizontalAlignment.Left)
    desc:setVerticalAlignment(LUI.VerticalAlignment.Middle)
    desc:setText("Pick the next game mode and map. On a gamepad, press X or Y. EDIT CLASS opens your class editor.", 0)
    page:addElement(desc)
    nv_make_click_button(page, controller, "NvLobbyVoteButton", 1250, 400, 1750, 452, "VOTE NEXT MATCH", function()
        nv_open_vote_menu(controller)
    end)
    nv_make_click_button(page, controller, "NvLobbyEditClassButton", 1250, 460, 1750, 512, "EDIT CLASS", function()
        nv_open_class_editor(controller)
    end)
    pcall(function()
        if page.__nv_lobby_gamepad then return end
        page.__nv_lobby_gamepad = true
        page:addEventHandler("gamepad_button", function(element, event)
            if nv_gamepad_alt_pressed(page, event) then
                local top = nv_top_menu()
                if top and string.lower(tostring(top.id or "")) == "nv_vote_menu" then return end
                nv_open_vote_menu(controller)
            end
        end)
    end)
    nv_log("lobby vote button added")
end

local function nv_install_lobby_wrap()
    if _G.__nv_lobby_wrap_installed then return end
    local builders = (LUI and LUI.MenuBuilder and LUI.MenuBuilder.m_types_build) or m_types_build
    if type(builders) ~= "table" or type(builders["public_lobby_lobbyscreen"]) ~= "function" then return end
    _G.__nv_lobby_wrap_installed = true
    local orig_builder = builders["public_lobby_lobbyscreen"]
    builders["public_lobby_lobbyscreen"] = function(menu, properties)
        local page = orig_builder(menu, properties)
        if _G.__nexaverse_debug then nv_log("public_lobby_lobbyscreen built") end
        if page then
            local controller = properties and properties.controllerIndex
            if controller == nil and Engine and type(Engine.GetFirstActiveController) == "function" then controller = Engine.GetFirstActiveController() end
            local ok, err = pcall(nv_add_lobby_vote, page, controller or 0)
            if not ok then nv_log("lobby vote button failed: " .. tostring(err)) end
        end
        return page
    end
    if _G.__nexaverse_debug then nv_log("lobby wrap installed") end
end
pcall(nv_install_lobby_wrap)
pcall(nv_register_vote_menu)

local function nv_add_quick_access(menu)
    if not menu or menu.__nexaverse_quick_access then return end
    menu.__nexaverse_quick_access = true
    nv_debug_probe()
    local controller = Engine and type(Engine.GetFirstActiveController) == "function"
        and Engine.GetFirstActiveController() or 0
    local scale = _1080p or 1
    local specs = {
        { id = "NvCreateClass", left = 90, right = 350, text = "CREATE A CLASS",
          desc = "Choose a division and edit your class loadout.",
          action = function() nv_run_action("Create a class", function() nv_open_division_select(controller) end) end },
        { id = "NvOpenSupplyDrop", left = 364, right = 624, text = "OPEN SUPPLY DROP",
          desc = "Open the Supply Drops you have earned and bought.",
          action = function() nv_run_action("Open supply drop", nv_open_supply_drop) end },
        { id = "NvGoToHQ", left = 638, right = 898, text = "GO TO HQ",
          desc = "Enter Headquarters or create a private HQ.",
          action = function() nv_run_action("Go to HQ", function() nv_open_hq(controller) end) end },
    }
    for _, spec in ipairs(specs) do
        local ok, err = pcall(function()
            local button = LUI.MenuBuilder.BuildRegisteredType("GenericButton", {
                controllerIndex = controller, buttonText = spec.text, desc_text = spec.desc, useSmallBorder = true
            })
            button.id = spec.id
            button:setAnchorsAndPosition(0, 1, 0, 1, spec.left * scale, spec.right * scale, 914 * scale, 962 * scale, 0)
            if button.Name and button.Name.setupAutoScaleText then button.Name:setupAutoScaleText() end
            if _G.__nexaverse_debug then
                pcall(function()
                    nv_log("bounds " .. spec.id .. " l=" .. tostring(button:getLeft()) .. " r=" .. tostring(button:getRight())
                        .. " t=" .. tostring(button:getTop()) .. " b=" .. tostring(button:getBottom()))
                end)
            end
            button:addEventHandler("button_action", function() spec.action() end)
            -- Rendered button box on a 1920x1080 screen (the hub draws the
            -- button just below its layout slot), converted to mouse coordinates.
            local rect = {
                x1 = (spec.left - 4 - 960) / nv_mouse_scale, x2 = (spec.right + 4 - 960) / nv_mouse_scale,
                y1 = (962 - 540) / nv_mouse_scale, y2 = (1020 - 540) / nv_mouse_scale,
            }
            local armed = false
            local function nv_dbg_mouse(phase, event, inside, fire)
                if not _G.__nexaverse_debug then return end
                nv_log("mouse " .. phase .. " " .. spec.id .. " ev=" .. tostring(event and event.x) .. "," .. tostring(event and event.y)
                    .. " rect=" .. tostring(rect.x1) .. ".." .. tostring(rect.x2) .. "," .. tostring(rect.y1) .. ".." .. tostring(rect.y2)
                    .. " scale=" .. tostring(scale) .. " inside=" .. tostring(inside) .. " fire=" .. tostring(fire))
            end
            button:addEventHandler("mousedown", function(_, event)
                local inside = type(event) == "table" and event.button == "left" and nv_point_in_rect(event, rect)
                armed = inside
                nv_dbg_mouse("down", event, inside, false)
            end)
            button:addEventHandler("mouseup", function(_, event)
                local fire = armed and type(event) == "table" and event.button == "left"
                    and nv_point_in_rect(event, rect) and nv_hub_is_top()
                nv_dbg_mouse("up", event, nv_point_in_rect(event, rect), fire)
                armed = false
                if fire then spec.action() end
            end)
            menu:addElement(button)
            menu[spec.id] = button
        end)
        if not ok then nv_log("Quick button failed: " .. tostring(err)) end
    end
    nv_log("Quick access added to hub menu")
end

-- The hub menu can be rebuilt after supply-drop or HQ flows, so poll on the
-- persistent foreground and add the buttons again to every new hub menu.
local nv_quick_timers = {}
local nv_last_top_debug = nil
local function nv_poll_quick_access()
    local top = nv_top_menu()
    -- Anti-cheat and XP rules keep running for the whole game session.
    pcall(nv_install_browser_wrappers)
    pcall(nv_install_pause_gamepad_hook)
    pcall(nv_force_unlock_off)
    pcall(nv_force_loot_rarity)
    pcall(nv_update_xp_scale)
    pcall(nv_update_prestige_report)
    pcall(nv_install_match_end_hook)
    pcall(nv_install_prestige_hooks)
    pcall(nv_vote_flush_maybe)
    if _G.__nexaverse_debug then
        local tid = top and tostring(top.id) or "nil"
        local ttype = top and type(top) or "nil"
        if tid .. ":" .. ttype ~= nv_last_top_debug then
            nv_last_top_debug = tid .. ":" .. ttype
            nv_log("top " .. tid .. " type=" .. ttype)
        end
    end
    local show_pause = false
    if top then
        local top_id = string.lower(tostring(top.id or ""))
        if top_id == "hub_menu" then
            nv_add_quick_access(top)
            pcall(nv_top_up_cod_points, Engine and type(Engine.GetFirstActiveController) == "function"
                and Engine.GetFirstActiveController() or 0)
            -- The launcher connect block counts hub ticks here, so the direct join
            -- fires about 3 seconds after the hub menu is ready. This poll timer is
            -- re-armed on menu changes, so the countdown survives menu transitions.
            pcall(nv_poll_connect)
        end
        if string.find(top_id, "pause", 1, true) then show_pause = true end
    end
    pcall(nv_set_pause_layer, show_pause)
end
local function nv_schedule_quick_access()
    local root = Engine and Engine.GetLuiRoot and Engine.GetLuiRoot() or nil
    local foreground = root and root.persistentForeground or nil
    if not foreground then return end
    for _, old in ipairs(nv_quick_timers) do pcall(function() old:close() end) end
    nv_quick_timers = {}
    pcall(function()
        local timer = LUI.UITimer.new(500, { name = "nv_quick_tick" }, nil, false, false, false, false)
        timer.timerEventTarget = timer
        timer:addEventHandler("nv_quick_tick", function()
            local ok, err = pcall(nv_poll_quick_access)
            if not ok then nv_log("Quick access poll failed: " .. tostring(err)) end
        end)
        foreground:addElement(timer)
        nv_quick_timers[#nv_quick_timers + 1] = timer
    end)
end

-- Hide or show the pause buttons to match the current top menu. Escape closes
-- the pause menu through FlowManager close calls (not only RequestLeaveMenu),
-- so this runs after every FlowManager transition.
local function nv_sync_pause_layer()
    local top = nv_top_menu()
    local top_id = top and string.lower(tostring(top.id or "")) or ""
    local pause_open = string.find(top_id, "pause", 1, true) ~= nil
    if pause_open then
        if not nv_pause_shown then pcall(nv_set_pause_layer, true) end
    elseif nv_pause_shown then
        pcall(nv_set_pause_layer, false)
    end
end

-- Menu changes can remove timers attached to the persistent foreground, so
-- start a fresh poll timer whenever a menu is left, restored, pushed or closed.
-- Wrap every FlowManager Request/Close/Leave/Push/Pop/Restore function so the
-- pause buttons hide when the pause menu closes.
do
    local flow = LUI and LUI.FlowManager
    if type(flow) == "table" then
        local names = {}
        for name, fn in pairs(flow) do
            if type(fn) == "function" and type(name) == "string" then
                if string.sub(name, 1, 7) == "Request" or string.find(name, "Close", 1, true)
                    or string.find(name, "Leave", 1, true) or string.find(name, "Push", 1, true)
                    or string.find(name, "Pop", 1, true) or string.find(name, "Restore", 1, true) then
                    names[#names + 1] = name
                end
            end
        end
        for _, fname in ipairs(names) do
            local orig = flow[fname]
            flow[fname] = function(...)
                local result = orig(...)
                pcall(nv_schedule_quick_access)
                pcall(nv_sync_pause_layer)
                return result
            end
        end
    end
end

if type(ACTIONS) == "table" and type(ACTIONS.OpenMenu) == "function" then
    local orig_open_menu = ACTIONS.OpenMenu
    ACTIONS.OpenMenu = function(name, ...)
        if nv_is_unlocks_menu(name) then return end
        return orig_open_menu(name, ...)
    end
end

if LUI and LUI.MenuBuilder and type(LUI.MenuBuilder.BuildRegisteredType) == "function" then
    local orig_build = LUI.MenuBuilder.BuildRegisteredType
    LUI.MenuBuilder.BuildRegisteredType = function(menu_name, properties)
        local built = orig_build(menu_name, properties)
        if menu_name == "soldierscreen_menu" or menu_name == "zm_soldier_menu" then
            nv_strip_unlocks_tab(built)
        end
        pcall(nv_install_lobby_wrap)
        nv_force_unlock_off()
        return built
    end
end

-- The flow manager builds menus through the registered builder table. Wrap the
-- Soldier builders again (after the S2x unlock patch) so its Unlocks tab is removed.
do
    local builders = (LUI and LUI.MenuBuilder and LUI.MenuBuilder.m_types_build) or m_types_build
    if type(builders) == "table" then
        for _, menu_name in ipairs({ "soldierscreen_menu", "zm_soldier_menu" }) do
            local orig_builder = builders[menu_name]
            if type(orig_builder) == "function" then
                builders[menu_name] = function(menu, properties)
                    local built = orig_builder(menu, properties)
                    nv_strip_unlocks_tab(built)
                    nv_force_unlock_off()
                    return built
                end
            end
        end
    end
end

if TabMenuBase and type(TabMenuBase.ChangePage) == "function" then
    local orig_change_page = TabMenuBase.ChangePage
    TabMenuBase.ChangePage = function(tab_menu, ...)
        orig_change_page(tab_menu, ...)
        if tab_menu and tab_menu.CurrentMenuPage then
            nv_strip_unlocks_tab(tab_menu.CurrentMenuPage)
        end
        nv_force_unlock_off()
    end
end

do
    local function nexaverse_add_badge(parent, key)
        if not parent or parent[key] then return end
        pcall(function()
            local scale = _1080p or 1
            local box = LUI.UIElement.new()
            box:setAnchorsAndPosition(0.5, 0.5, 0, 0, -340 * scale, 340 * scale, 16 * scale, 58 * scale, 0)
            local backdrop = LUI.UIImage.new({ material = RegisterMaterial("black"), alpha = 0.55 })
            backdrop:setAnchorsAndPosition(0, 1, 0, 1, 0, 680 * scale, 0, 42 * scale, 0)
            box:addElement(backdrop)
            local label = LUI.UIText.new()
            label:setAnchorsAndPosition(0, 1, 0, 1, 0, 680 * scale, 0, 42 * scale, 0)
            if FONTS and FONTS.BodyBoldFont and FONTS.BodyBoldFont.Font then label:setFont(FONTS.BodyBoldFont.Font) end
            label:setFontSize(20, 0)
            local gold = (SWATCHES and SWATCHES.Menus and SWATCHES.Menus.MenuGold) or 0xFFD36A
            label:setRGBFromInt(gold, 0)
            label:setHorizontalAlignment(LUI.HorizontalAlignment.Center)
            label:setVerticalAlignment(LUI.VerticalAlignment.Middle)
            label:setText(nv_badge_text(), 0)
            box:addElement(label)
            parent:addElement(box)
            nv_badge_labels[key] = label
            parent[key] = true
        end)
    end
    if LUI and LUI.FlowManager and type(LUI.FlowManager.RequestAddMenu) == "function" then
        local nexaverse_add_menu = LUI.FlowManager.RequestAddMenu
        LUI.FlowManager.RequestAddMenu = function(element, menuName, ...)
            if nv_is_unlocks_menu(menuName) then return nil end
            if _G.__nexaverse_debug then nv_log("menu " .. tostring(menuName)) end
            local menu = nexaverse_add_menu(element, menuName, ...)
            nv_force_unlock_off()
            pcall(nv_strip_unlocks_tab, menu)
            if type(menuName) == "string" and string.lower(menuName) == "soldierscreen_menu" then
                pcall(nv_strip_unlocks_tab, menu)
            end
            pcall(function()
                local root = Engine and Engine.GetLuiRoot and Engine.GetLuiRoot() or nil
                if root then
                    if root.persistentForeground then nexaverse_add_badge(root.persistentForeground, "__nexaverse_triple_xp") end
                    if not menu and root.flowManager and root.flowManager.menuInfoStack then
                        local info = LUI.FlowManager.GetTopMenuInfo(root.flowManager.menuInfoStack, true)
                        menu = info and info.menu or nil
                    end
                end
                if menu then
                    nv_strip_unlocks_tab(menu)
                    nexaverse_add_badge(menu, "__nexaverse_triple_xp")
                end
            end)
            if type(menuName) == "string" and string.lower(menuName) == "hub_menu" then
                local hub = menu
                if not hub then
                    pcall(function()
                        local root = Engine and Engine.GetLuiRoot and Engine.GetLuiRoot() or nil
                        if root and root.flowManager and root.flowManager.menuInfoStack then
                            local info = LUI.FlowManager.GetTopMenuInfo(root.flowManager.menuInfoStack, true)
                            hub = info and info.menu or nil
                        end
                    end)
                end
                pcall(nv_top_up_cod_points, Engine and Engine.GetFirstActiveController and Engine.GetFirstActiveController() or 0)
                if hub then pcall(nv_add_quick_access, hub) end
                pcall(nv_schedule_quick_access)
                pcall(nv_try_connect)
            end
            if type(menuName) == "string" and string.lower(menuName) == "mp_pause_menu" then
                local pause = menu
                if _G.__nexaverse_debug then nv_log("pause wrapper menu=" .. tostring(menu) .. " type=" .. type(menu)) end
                if not pause then pause = nv_top_menu() end
                if _G.__nexaverse_debug then nv_log("pause target=" .. tostring(pause) .. " type=" .. type(pause)) end
                if pause then
                    -- The pause menu only exists in a match: send saved lobby votes now.
                    pcall(nv_vote_flush_saved)
                    pcall(nv_prestige_report_now)
                    local pause_controller = Engine and type(Engine.GetFirstActiveController) == "function" and Engine.GetFirstActiveController() or 0
                    local pause_ok, pause_err = pcall(nv_add_pause_actions, pause, pause_controller)
                    if not pause_ok then nv_log("pause actions error: " .. tostring(pause_err)) end
                end
            end
            return menu
        end
        pcall(function()
            local root = Engine and Engine.GetLuiRoot and Engine.GetLuiRoot() or nil
            if root and root.persistentForeground then nexaverse_add_badge(root.persistentForeground, "__nexaverse_triple_xp") end
        end)
    end
end

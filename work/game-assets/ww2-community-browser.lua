-- PERSEUS community browser: hide Nexaverse by name and its known dedicated host.
local function nv_zombies_mode()
    if type(Engine) ~= "table" or type(Engine.IsZombiesMode) ~= "function" then return false end
    local ok, value = pcall(Engine.IsZombiesMode)
    return ok and value == true
end
local function pv_visible(server)
    if type(server) ~= "table" then return false end
    local name = tostring(server.hostname or server.name or ""):gsub("%^%d", ""):lower()
    local host = tostring(server.address or ""):match("^([^:]+):")
    return not name:find("nexaverse", 1, true) and host ~= "194.156.89.66"
end
local function pv_filter(servers)
    local result = {}
    for _, server in ipairs(type(servers) == "table" and servers or {}) do
        if pv_visible(server) then result[#result + 1] = server end
    end
    return result
end
local pv_snapshot_wrapper, pv_model_wrapper
local function nv_install_browser_wrappers()
    if type(Lobby) == "table" and type(Lobby.GetServerSnapshot) == "function"
        and Lobby.GetServerSnapshot ~= pv_snapshot_wrapper then
        local original = Lobby.GetServerSnapshot
        pv_snapshot_wrapper = function(...)
            local snapshot = original(...)
            if type(snapshot) ~= "table" then return snapshot end
            snapshot.servers = pv_filter(snapshot.servers)
            return snapshot
        end
        Lobby.GetServerSnapshot = pv_snapshot_wrapper
    end
    -- Cover native model views, including Favorites, after startup replaces Lobby hooks.
    local ok, model = pcall(require, "s2x_server_browser_model")
    if ok and type(model) == "table" and type(model.visibleServers) == "function"
        and model.visibleServers ~= pv_model_wrapper then
        local original = model.visibleServers
        pv_model_wrapper = function(candidates, ...)
            return pv_filter(original(pv_filter(candidates), ...))
        end
        model.visibleServers = pv_model_wrapper
    end
end
nv_install_browser_wrappers()


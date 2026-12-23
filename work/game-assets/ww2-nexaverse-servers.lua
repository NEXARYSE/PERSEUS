if game:issingleplayer() or not Engine.InFrontend() then
    return
end

-- Filter the model rather than Lobby functions, which native startup replaces.
local model = require( "s2x_server_browser_model" )
local visible_servers = model.visibleServers

model.visibleServers = function ( candidates, ... )
    local servers = {}
    for _, server in ipairs( candidates or {} ) do
        local name = (server.hostname or ""):gsub( "%^%d", "" ):lower()
        if not name:match( "^%s*nexaverse%s*|" ) then
            table.insert( servers, server )
        end
    end
    return visible_servers( servers, ... )
end

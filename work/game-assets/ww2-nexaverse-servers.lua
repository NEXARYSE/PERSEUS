if game:issingleplayer() then
    return
end

local get_snapshot = Lobby.GetServerSnapshot

Lobby.GetServerSnapshot = function ( ... )
    local snapshot = get_snapshot( ... )
    local servers = {}

    for _, server in ipairs( snapshot.servers or {} ) do
        local name = (server.hostname or ""):gsub( "%^%d", "" ):lower()
        if name:match( "^%s*nexaverse%s*|" ) then
            table.insert( servers, server )
        end
    end

    snapshot.servers = servers
    return snapshot
end

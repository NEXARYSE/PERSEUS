local p=playerstats
local keys={ui_unlockall=true,cg_unlockall_items=true,cg_unlockall_loot=true,cg_unlockall_classes=true}
local setbool=Engine.SetDvarBool
local function off()
p:setunlockall(false)
for k in pairs(keys) do setbool(k,false) end
end
off()
playerstats=setmetatable({}, {__index=function(_,k)
if k=="setunlockall" then return function() return off() end end
if k=="getunlockall" then return function() return false end end
local v=p[k]
if type(v)=="function" then return function(_,...) return v(p,...) end end
return v
end})
Engine.SetDvarBool=function(k,v,...)
if keys[type(k)=="string" and k:lower() or ""] then v=false end
return setbool(k,v,...)
end
LUI.MenuBuilder.registerType("stats_menu", function(a1)
local menu = LUI.MenuTemplate.new(a1, {
menu_title = Engine.ToUpperCase(Engine.Localize("@LUA_MENU_STATS")),
menu_width = luiglobals.GenericMenuDims.OptionMenuWidth
})
createdivider(menu, "Level Options")
prestigeeditbutton(menu, function(value)
Engine.SetPlayerData(0, CoD.StatsGroup.Ranked, "prestige", tonumber(value))
end)
rankeditbutton(menu, function(value)
local rank = tonumber(value)
local prestige = Engine.GetPlayerData(0, CoD.StatsGroup.Ranked, "prestige") or 0
local experience = rank == 0 and 0 or Rank.GetRankMaxXP(rank, prestige)
Engine.SetPlayerData(0, CoD.StatsGroup.Ranked, "experience", experience)
end)
LUI.Options.InitScrollingList(menu.list, nil)
LUI.Options.AddOptionTextInfo(menu)
menu:AddBackButton()
return menu
end)
local request=LUI.FlowManager.RequestAddMenu
LUI.FlowManager.RequestAddMenu=function(...)
off()
return request(...)
end

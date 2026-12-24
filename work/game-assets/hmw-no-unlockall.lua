local p=playerstats
local keys={ui_unlockall=true,cg_unlockall_items=true,cg_unlockall_loot=true,cg_unlockall_classes=true}local setbool=Engine.SetDvarBool
local function off()p:setunlockall(false)for k in pairs(keys)do setbool(k,false)end
end
off()playerstats=setmetatable({},{__index=function(_,k)if k=="setunlockall" then return function()return off()end end
if k=="getunlockall" then return function()return false end end
if k=="setlevel" or k=="setprestige" then return function()end end
local v=p[k]if type(v)=="function" then return function(_,...)return v(p,...)end end
return v
end})Engine.SetDvarBool=function(k,v,...)if keys[type(k)=="string" and k:lower()or ""]then v=false end
return setbool(k,v,...)end
local function stats(t)local _,s=pcall(Engine.Localize,"@LUA_MENU_STATS")return t=="@LUA_MENU_STATS" or type(t)=="string" and type(s)=="string" and t:lower()==s:lower()end
local function lock(b)local a=b and b.AddButton
if a then b.AddButton=function(m,t,...)local v=a(m,t,...)if v and stats(t)then pcall(function()v:processEvent({name="disable"})end)end
return v
end end
end
lock(LUI.MenuTemplate)local b=LUI.MPLobbyBase
local a=b and b.AddPersonalizationButton
if a then b.AddPersonalizationButton=function(m,...)pcall(lock,m)return a(m,...)end end
LUI.MenuBuilder.registerType("stats_menu",function(a)local m=LUI.MenuTemplate.new(a,{menu_title=""})m:AddBackButton()return m
end)for _,k in ipairs({"RequestAddMenu","RequestPopupMenu"})do
local f=LUI.FlowManager[k]if f then LUI.FlowManager[k]=function(e,n,...)off()if n~="stats_menu" then return f(e,n,...)end
end end
end

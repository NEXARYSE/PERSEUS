param([Parameter(Mandatory=$true)][string]$MoonSharpPath,
    [string]$ModelPath = "$env:LOCALAPPDATA/s2x/data/ui_scripts/mp/find_match/s2x_server_browser_model.lua")
$ErrorActionPreference = 'Stop'
[Reflection.Assembly]::LoadFrom((Resolve-Path $MoonSharpPath)) | Out-Null
$assembly = [Reflection.Assembly]::LoadFrom((Join-Path $PWD 'work/PERSEUS.exe'))
$isNexaverse = $assembly.GetType('Launcher').GetMethod('IsNexaverseServer', [Reflection.BindingFlags]'Static,NonPublic')
foreach ($name in @('Nexaverse | TDM', '^5NEXAVERSE^7 | Zombies', '  nexaverse | Gun Game')) {
    if (!$isNexaverse.Invoke($null, [object[]]@([string]$name))) { throw "Launcher failed to recognize $name" }
}
foreach ($name in @('Other | TDM', 'NexaverseFake | TDM', '', 'Other | Nexaverse')) {
    if ($isNexaverse.Invoke($null, [object[]]@([string]$name))) { throw "Launcher incorrectly recognized $name" }
}
$model = Get-Content $ModelPath -Raw
$filter = Get-Content 'work/game-assets/ww2-nexaverse-servers.lua' -Raw
$lua = @'
game = {issingleplayer=function() return false end}
Engine = {InFrontend=function() return true end}
local model = (function()
'@ + "`n" + $model + "`nend)()`n" + @'
require=function(name) assert(name=='s2x_server_browser_model'); return model end
local controllerModel = model
'@ + "`n;(function()`n" + $filter + "`nend)()`n" + @'
-- Native startup installs Lobby functions after scripts have loaded.
Lobby={GetServerSnapshot=function() return {servers={
 {hostname='^5NEXAVERSE^7 | TDM',address='1',online=true,clients=15,bots=15,maxClients=18,ping=30,favorite=true},
 {hostname='Other | TDM',address='2',online=true,clients=8,bots=0,maxClients=18,ping=20,favorite=true},
 {hostname='Nexaverse | Zombies',address='3',online=true,clients=1,bots=0,maxClients=4,ping=40,favorite=true},
 {hostname='Other | Zombies',address='4',online=true,clients=0,bots=0,maxClients=4,ping=10},
 {hostname='Other | Offline',address='5',online=false,favorite=true,clients=0,bots=0,maxClients=18,ping=0},
 {hostname='Other | Full',address='6',online=true,favorite=false,clients=4,bots=0,maxClients=4,ping=50},
 {hostname='Nexaverse | Offline',address='7',online=false,favorite=true,clients=0,bots=0,maxClients=18,ping=0},
 {hostname='Nexaverse | Full',address='8',online=true,favorite=false,clients=4,bots=0,maxClients=4,ping=50},
 {hostname='NexaverseFake | TDM',address='9',online=true,favorite=true,clients=8,bots=0,maxClients=18,ping=5}
}} end}
local all=Lobby.GetServerSnapshot().servers
local visible=controllerModel.visibleServers(all,false,1,1,false)
assert(#visible==7 and visible[1].address=='9' and visible[2].address=='2')
local present={}
for _,s in ipairs(visible) do present[s.address]=true end
assert(present['1'] and present['2'] and present['3'] and present['4'] and present['6'] and present['8'] and present['9'])
assert(#all==9) -- original snapshot remains available to native code
local favorites=controllerModel.visibleServers(all,true,1,1,false)
assert(#favorites==6) -- offline favorites from every community survive
assert(#controllerModel.visibleServers(all,false,2,1,false)==5) -- has players
assert(#controllerModel.visibleServers(all,false,3,1,false)==5) -- open slots
assert(#controllerModel.visibleServers({},false,1,1,false)==0)
local wrapped=controllerModel.visibleServers
game.issingleplayer=function() return true end
'@ + "`n;(function()`n" + $filter + "`nend)()`nassert(controllerModel.visibleServers==wrapped)"
[MoonSharp.Interpreter.Script]::RunString($lua) | Out-Null
Write-Output 'PASS: all-community visibility, native startup ordering, sorting, all-community favorites, empty/full filters, snapshot preservation, SP guard'

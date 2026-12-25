param([Parameter(Mandatory=$true)][string]$MoonSharpPath)
$ErrorActionPreference='Stop'
function Assert($value,$message) {if(!$value){throw $message}}
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PWD 'work/PERSEUS.exe'))
$type=$assembly.GetType('Launcher')
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$read=$type.GetMethod('ReadServerList',$flags)
$json=@{servers=@(
 @{id='203.0.113.1:27015';name='Community MP';mode='MP';players=3;maxPlayers=18},
 @{id='203.0.113.2:27015';name='^5NEXAVERSE^7 | TDM';mode='MP'},
 @{id='194.156.89.66:27033';name='Renamed Zombies';mode='ZM'},
 @{id='203.0.113.3:27015';name='Community Zombies';mode='ZM';players=2;maxPlayers=4},
 @{id='203.0.113.4:27015';name='Other | Nexaverse';mode='MP'}
)}|ConvertTo-Json -Depth 5
$servers=$read.Invoke($null,[object[]]@([string]$json))
Assert ($servers.Count -eq 2) 'Launcher still displays Nexaverse or hides community servers'
$rules=$type.GetMethod('BuildWorldWarIIRules',$flags)
$lua=[string]$rules.Invoke($null,[object[]]@([string]'NEXARYSE',$servers))
Assert (!$lua.Contains('nv_unlock_dvars') -and !$lua.Contains('local orig_set_bool')) 'Unlock restriction remains'
Assert (!$lua.Contains('__NEXAVERSE_')) 'Unexpanded template'
[Reflection.Assembly]::LoadFrom((Resolve-Path $MoonSharpPath))|Out-Null
$nativeModel=Get-Content "$env:LOCALAPPDATA/s2x/data/ui_scripts/mp/find_match/s2x_server_browser_model.lua" -Raw
$harness=@'
local calls, dvars = {}, {}
local model=(function()
'@+"`n"+$nativeModel+"`nend)()`n"+@'
require=function(name) assert(name=='s2x_server_browser_model'); return model end
local nativeRows={
 {address='194.156.89.66:27016',hostname='Renamed',online=true,favorite=true,headquarters=true},
 {address='203.0.113.2:27015',hostname='^5NEXAVERSE^7 | TDM',online=true,favorite=true},
 {address='203.0.113.1:27015',hostname='Community',online=true,favorite=true,headquarters=false,clients=3,bots=0,maxClients=18,ping=30},
 {address='203.0.113.3:27015',hostname='Community Zombies',online=true,favorite=false,headquarters=false,clients=2,bots=0,maxClients=4,ping=40}}
Engine={SetDvarBool=function(k,v) dvars[k]=v end,Exec=function(c) calls[#calls+1]=c end}
game={issingleplayer=function() return false end}
Lobby={GetServerSnapshot=function() return {servers=nativeRows,marker='preserved'} end,
 JoinServerAddress=function(a) return a end}
local opened={}
ACTIONS={OpenMenu=function(name) opened[#opened+1]=name; return 'opened' end}
'@
$checks=@'
local snapshot=Lobby.GetServerSnapshot()
assert(snapshot.marker=='preserved' and #snapshot.servers==2)
assert(snapshot.servers[1].hostname=='Community' and snapshot.servers[2].hostname=='Community Zombies')
assert(#nativeRows==4) -- source data stays untouched
assert(#model.visibleServers(nativeRows,false,1,1,false)==2)
assert(#model.visibleServers(nativeRows,true,1,1,false)==1) -- favorites filtered too
local wrapped=Lobby.GetServerSnapshot
nv_install_browser_wrappers()
assert(Lobby.GetServerSnapshot==wrapped)
Lobby.GetServerSnapshot=function() return {servers=nativeRows} end
nv_install_browser_wrappers()
assert(#Lobby.GetServerSnapshot().servers==2)
assert(Lobby.JoinServerAddress('203.0.113.1:27015')=='203.0.113.1:27015')
Engine.SetDvarBool('cg_unlockall_items',true)
Engine.SetDvarBool('cg_unlockall_loot',true)
assert(dvars.cg_unlockall_items and dvars.cg_unlockall_loot)
Engine.Exec('cg_unlockall_items 1')
assert(calls[#calls]=='cg_unlockall_items 1')
assert(ACTIONS.OpenMenu('s2x_unlocks_menu')=='opened' and opened[#opened]=='s2x_unlocks_menu')
local removed=false
local menu={S2xUnlocksTab={},removeElement=function() removed=true end}
nv_strip_unlocks_tab(menu)
assert(not removed and not nv_is_unlocks_menu('s2x_unlocks_menu'))
nv_force_unlock_off()
assert(dvars.cg_unlockall_items and dvars.cg_unlockall_loot)
'@
$null=[MoonSharp.Interpreter.Script]::RunString($harness+"`n"+$lua+"`n"+$checks)
Write-Output 'PASS: launcher exclusion by colored name/address, native snapshot/model/favorites exclusion, community retention, wrapper reinstatement/idempotence, stock joining, Unlock All dvars/commands and Unlocks menu preserved; no native game executed'

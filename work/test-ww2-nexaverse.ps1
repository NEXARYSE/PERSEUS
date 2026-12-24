param([Parameter(Mandatory=$true)][string]$MoonSharpPath,[switch]$Live)
$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PWD 'work/PERSEUS.exe'))
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$type=$assembly.GetType('Launcher')
$read=$type.GetMethod('ReadWorldWarIIServers',$flags)
$rules=$type.GetMethod('BuildWorldWarIIRules',$flags)
$favorites=$type.GetMethod('WriteWorldWarIIFavorites',$flags)
function Read-Feed($json) { return ,$read.Invoke($null,[object[]]@([string]$json)) }
function Assert($value,$message) { if(!$value){throw $message} }
$feed=@{servers=@(
    @{id='01';name='Nexaverse 01';label='Team Deathmatch';mode='Team Deathmatch';map='mp_shipment_s2';port=27016;online=$true;players=0;bots=15;maxPlayers=18},
    @{id='18';name='Nexaverse 18';label='Zombies';mode='Zombies';map='mp_zombie_nest_01';port=27033;online=$true;players=2;bots=0;maxPlayers=4},
    @{id='19';name='Nexaverse Christmas Event';label='Moshpit';mode='Reindeer Rush';port=27034;online=$true},
    @{name='Nexaverse 02';port=27017;online=$false},
    @{name='Nexaverse 03';port=70000;online=$true},
    @{name='Nexaverse 04';address='127.0.0.1:27018';port=27018;online=$true},
    @{name='NexaverseFake';port=27019;online=$true},
    @{name='Nexaverse 01';port=27016;online=$true}
)}|ConvertTo-Json -Depth 5
$servers=Read-Feed $feed
Assert ($servers.Count -eq 3) 'Invalid/offline/duplicate records were not rejected'
$fields=[Reflection.BindingFlags]'Public,Instance'
function Field($server,$name) {$server.GetType().GetField($name,$fields).GetValue($server)}
Assert ((Field $servers[0] Address) -eq '194.156.89.66:27016') 'Numeric server ID was used as address'
Assert ((Field $servers[1] Mode) -eq 'ZM') 'Zombies mode was lost'
Assert ((Field $servers[0] Players) -eq 0) 'Bots were counted as human players'
Assert ((Field $servers[0] Bots) -eq 15) 'Bot count was lost from the seed data'
$root=Join-Path $env:TEMP ('perseus-nexaverse-test-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($root)|Out-Null
[IO.File]::WriteAllText((Join-Path $root 'server_favorites_mp.txt'),"203.0.113.10:27015`n")
$favorites.Invoke($null,[object[]]@([string]$root,$servers))|Out-Null
$mp=Get-Content (Join-Path $root 'server_favorites_mp.txt')
$zm=Get-Content (Join-Path $root 'server_favorites_zm.txt')
Assert ($mp -contains '203.0.113.10:27015' -and $mp -contains '194.156.89.66:27016') 'Favorites were overwritten or MP lobby omitted'
Assert ($zm -contains '194.156.89.66:27033' -and $mp -notcontains '194.156.89.66:27033') 'MP and Zombies favorites mixed'
[Reflection.Assembly]::LoadFrom((Resolve-Path $MoonSharpPath))|Out-Null
$lua=[string]$rules.Invoke($null,[object[]]@([string]"NEXARYSE\`"`n",$servers.PSObject.BaseObject))
Assert (!$lua.Contains('__NEXAVERSE_')) 'Unexpanded client rules template'
$interpreter=New-Object MoonSharp.Interpreter.Script
$null=$interpreter.LoadString($lua)
$null=$interpreter.DoString('Engine={SetDvarBool=function() end}; game={issingleplayer=function() return false end}')
$null=$interpreter.DoString($lua)
$harness=@'
local zombies=false
local commands={}
local nativeRows={}
Engine={SetDvarBool=function() end,IsZombiesMode=function() return zombies end,
 Exec=function(command) commands[#commands+1]=command end}
game={issingleplayer=function() return false end}
Lobby={GetServerSnapshot=function() return {servers=nativeRows,marker='preserved'} end,
 JoinServerAddress=function() return false end}
'@
$checks=@'
commands={}
local snapshot=Lobby.GetServerSnapshot()
assert(snapshot.marker=='preserved' and #snapshot.servers==2)
local seed=snapshot.servers[1]
assert(seed.address=='194.156.89.66:27016' and seed.clients==15 and seed.bots==15)
assert(seed.map=='Shipment 1944' and seed.mapReference=='mp_shipment_s2')
assert(seed.gametype=='Team Deathmatch' and seed.favorite and not seed.headquarters)
assert(seed.ping==0) -- a placeholder; no latency has been measured for a seed
nativeRows={
 {address='194.156.89.66:27016',online=true,ping=37,clients=4},
 {address='194.156.89.66:27034',online=false},
 {address='203.0.113.1:27015',online=true},
 {address='203.0.113.2:27015',online=true,headquarters=true}}
snapshot=Lobby.GetServerSnapshot()
assert(#snapshot.servers==3 and snapshot.servers[1].ping==37)
assert(snapshot.servers[2].online and snapshot.servers[3].headquarters)
assert(#nativeRows==4 and nativeRows[2].online==false)
local wrapped=Lobby.GetServerSnapshot
nv_install_browser_wrappers()
assert(Lobby.GetServerSnapshot==wrapped)
assert(Lobby.JoinServerAddress('194.156.89.66:27016')==true)
assert(#commands==1 and commands[1]=='connect 194.156.89.66:27016')
assert(Lobby.JoinServerAddress('203.0.113.1:27015')==false and #commands==1)
assert(Lobby.JoinServerAddress('194.156.89.66:27016; invalid')==false and #commands==1)
-- Native startup replaces these functions after Lua loads.
Lobby.GetServerSnapshot=function() return {} end
Lobby.JoinServerAddress=function() return 'native-success' end
nv_install_browser_wrappers()
assert(#Lobby.GetServerSnapshot().servers==2)
assert(Lobby.JoinServerAddress('194.156.89.66:27016')=='native-success' and #commands==1)
zombies=true
local zm=Lobby.GetServerSnapshot().servers
assert(#zm==1 and zm[1].address=='194.156.89.66:27033')
assert(zm[1].map=='The Final Reich' and zm[1].clients==2 and zm[1].bots==0)
'@
$null=[MoonSharp.Interpreter.Script]::RunString($harness+"`n"+$lua+"`n"+$checks)
$nativeModel=Get-Content "$env:LOCALAPPDATA/s2x/data/ui_scripts/mp/find_match/s2x_server_browser_model.lua" -Raw
$modelChecks=@'
local model=(function()
'@+"`n"+$nativeModel+"`nend)()`n"+@'
local rows=Lobby.GetServerSnapshot().servers
assert(#model.visibleServers(rows,false,1,1,false)==2)
assert(#model.visibleServers(rows,true,1,1,false)==2)
assert(#model.visibleServers(rows,false,2,1,false)==0) -- bots aren't human players
assert(#model.visibleServers(rows,false,3,1,false)==1)
zombies=true
rows=Lobby.GetServerSnapshot().servers
assert(#model.visibleServers(rows,false,1,1,false)==1)
assert(#model.visibleServers(rows,false,2,1,false)==1)
assert(model.selectionIndex(rows,'194.156.89.66:27033')==1)
'@
$null=[MoonSharp.Interpreter.Script]::RunString($harness+"`n"+$lua+"`n"+$modelChecks)
# No successful feed means no fabricated online seed rows.
$emptyList=$servers.GetType().GetConstructor([Type[]]@()).Invoke(@())
$emptyLua=[string]$rules.Invoke($null,[object[]]@([string]'',$emptyList))
$null=[MoonSharp.Interpreter.Script]::RunString($harness+"`n"+$emptyLua+"`nassert(#Lobby.GetServerSnapshot().servers==0)")
# Keep untrusted labels as data rather than executable Lua.
$unsafe=@{servers=@(@{name='Nexaverse 01';label='" ); error("injected"); --';mode='Team Deathmatch';map='mp_shipment_s2';port=27016;online=$true})}|ConvertTo-Json -Depth 4
$unsafeServers=Read-Feed $unsafe
$unsafeLua=[string]$rules.Invoke($null,[object[]]@([string]'',$unsafeServers.PSObject.BaseObject))
$null=[MoonSharp.Interpreter.Script]::RunString($harness+"`n"+$unsafeLua+"`nassert(#Lobby.GetServerSnapshot().servers==1)")
Write-Output 'PASS: dedicated feed parsing, bot/human seed counts, MP/Zombies separation, map labels/reference IDs, favorites, full Lua initialization, native browser-model sorting/filtering/selection, quoted labels, empty-feed behavior, native-row preference, offline-row replacement, HQ retention, wrapper reinstallation/idempotence, join fallback command, native join success preserved'
if($Live) {
    $json=(Invoke-WebRequest 'http://194.156.89.66:27080/v1/servers' -UseBasicParsing -TimeoutSec 10).Content
    $liveServers=Read-Feed $json
    Assert ($liveServers.Count -gt 0) 'No online Nexaverse lobbies'
    $modes=$liveServers|ForEach-Object {Field $_ Mode}|Group-Object
    Write-Output ('LIVE: '+$liveServers.Count+' online lobbies; '+(($modes|ForEach-Object {$_.Name+'='+$_.Count}) -join ', '))
}
Write-Output ('Fixtures: '+$root)

# Exercise the imported runtime helpers in their original lexical scope, without
# adding test exports to the shipped Lua or claiming a native match test.
$runtimeChecks=@'
local values={ui_lastgame_gamemode='original'}
local sent={}
local top={id='lobby_menu'}
Engine={
 GetDvarString=function(key) return values[key] end,
 SetDvarString=function(key,value) values[key]=value; return true end,
 Exec=function(command) sent[#sent+1]=command end,
 GetLuiRoot=function() return {flowManager={menuInfoStack={}}} end
}
LUI={FlowManager={GetTopMenuInfo=function() return {menu=top} end}}
assert(not nv_class_editor_in_match() and not nv_vote_context_is_match())
_G.__nv_vote_in_match=false
assert(nv_vote_send_chat('/vote mode war'))
assert(nv_vote_send_chat('/vote war mp_shipment_s2'))
assert(#sent==0)
local prev,mode,map=nv_vote_read_saved()
assert(prev=='original' and mode=='/vote mode war' and map=='/vote war mp_shipment_s2')
nv_vote_flush_maybe()
assert(#sent==0)
top.id='pause_menu'
assert(nv_class_editor_in_match() and nv_vote_context_is_match())
nv_vote_flush_maybe()
assert(#sent==2 and sent[1]=='say /vote mode war' and sent[2]=='say /vote war mp_shipment_s2')
assert(values.ui_lastgame_gamemode=='original')
nv_vote_flush_maybe()
assert(#sent==2) -- no duplicate vote on subsequent polls
nv_vote_send_chat('/vote mode dom')
top.id='hub_menu'
nv_vote_flush_maybe()
assert(#sent==2 and values.ui_lastgame_gamemode=='original')
_G.__nv_vote_in_match=true
nv_vote_send_chat('/vote mode dm')
assert(sent[3]=='say /vote mode dm')
local selected=0
Cac={SetSelectedClassIndex=function(controller,index,location)
 assert(controller==0 and index==4 and location=='customClasses'); selected=index
 end, BroadcastCurrentClass=function() end,
 GetSelectedClassIndex=function(location) return selected end}
assert(nv_apply_class(0,'customClasses',4) and selected==4)
Cac.SetSelectedClassIndex=function() error('native failure') end
assert(not nv_apply_class(0,'customClasses',4))
Engine.GetChallengeProgress=function() return 3 end
GetChallengeProgress=function() return 9 end
assert(nv_camo_progress(0,'ch_camo_test')==9)
Engine.GetChallengeProgress=function() return 12 end
assert(nv_camo_progress(0,'ch_camo_test')==12)
GetChallengeProgress=function() error('unavailable') end
assert(nv_camo_progress(0,'ch_camo_test')==12)
'@
$null=[MoonSharp.Interpreter.Script]::RunString($harness+"`n"+$lua+"`n"+$runtimeChecks)
Write-Output 'PASS: imported lobby vote deferral/flush/reset, match context detection, class-selection signature/error handling, and camo progress fallback'

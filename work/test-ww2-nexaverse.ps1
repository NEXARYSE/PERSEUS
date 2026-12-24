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
    @{id='01';name='Nexaverse 01';label='Team Deathmatch';mode='Team Deathmatch';port=27016;online=$true;players=0;bots=15;maxPlayers=18},
    @{id='18';name='Nexaverse 18';label='Zombies';mode='Zombies';port=27033;online=$true;players=2;bots=0;maxPlayers=4},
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
$root=Join-Path $env:TEMP ('perseus-nexaverse-test-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($root)|Out-Null
[IO.File]::WriteAllText((Join-Path $root 'server_favorites_mp.txt'),"203.0.113.10:27015`n")
$favorites.Invoke($null,[object[]]@([string]$root,$servers))|Out-Null
$mp=Get-Content (Join-Path $root 'server_favorites_mp.txt')
$zm=Get-Content (Join-Path $root 'server_favorites_zm.txt')
Assert ($mp -contains '203.0.113.10:27015' -and $mp -contains '194.156.89.66:27016') 'Favorites were overwritten or MP lobby omitted'
Assert ($zm -contains '194.156.89.66:27033' -and $mp -notcontains '194.156.89.66:27033') 'MP and Zombies favorites mixed'
[Reflection.Assembly]::LoadFrom((Resolve-Path $MoonSharpPath))|Out-Null
$lua=[string]$rules.Invoke($null,[object[]]@([string]"NEXARYSE\`"`n"))
Assert (!$lua.Contains('__NEXAVERSE_')) 'Unexpanded client rules template'
$interpreter=New-Object MoonSharp.Interpreter.Script
$null=$interpreter.LoadString($lua)
$null=$interpreter.DoString('Engine={SetDvarBool=function() end}; game={issingleplayer=function() return false end}')
$null=$interpreter.DoString($lua)
Write-Output 'PASS: dedicated feed parser, 19-style names, endpoint validation, offline/duplicate rejection, MP/Zombies favorites, user favorites preserved, full extracted Lua compilation and initialization, player-name escaping'
if($Live) {
    $json=(Invoke-WebRequest 'http://194.156.89.66:27080/v1/servers' -UseBasicParsing -TimeoutSec 10).Content
    $liveServers=Read-Feed $json
    Assert ($liveServers.Count -gt 0) 'No online Nexaverse lobbies'
    $modes=$liveServers|ForEach-Object {Field $_ Mode}|Group-Object
    Write-Output ('LIVE: '+$liveServers.Count+' online lobbies; '+(($modes|ForEach-Object {$_.Name+'='+$_.Count}) -join ', '))
}
Write-Output ('Fixtures: '+$root)

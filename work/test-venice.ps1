param([string]$PackagePath,[switch]$Live)
$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$installer=$assembly.GetType('VeniceUnleashedInstaller',$true)
$launcher=$assembly.GetType('Launcher',$true)
$root=[string](Join-Path $PSScriptRoot ('test-vu-'+[Guid]::NewGuid().ToString('N')))
$game=[string](Join-Path $root 'Battlefield 3')
[IO.Directory]::CreateDirectory((Join-Path $game 'Data'))|Out-Null
[IO.File]::WriteAllText((Join-Path $game 'bf3.exe_DiP_Staged'),'fixture, not executed')
$rejected=$false
try {$installer.GetMethod('ValidateGame',$flags).Invoke($null,[object[]]@($game))|Out-Null}catch{$rejected=$true}
if(!$rejected){throw 'Staged EA installation was accepted as complete'}
[IO.File]::WriteAllText((Join-Path $game 'bf3.exe'),'base-game fixture, never executed')
[IO.File]::WriteAllText((Join-Path $game 'player-save.txt'),'existing progress')
if($installer.GetMethod('Ready',$flags).Invoke($null,[object[]]@($game))){throw 'Base game without VU was marked ready'}
if($PackagePath) {
 $arguments=New-Object object[] 4
 $arguments[0]=$game;$arguments[1]=[string](Resolve-Path -LiteralPath $PackagePath);$arguments[2]=$null;$arguments[3]=[Threading.CancellationToken]::None
 $installer.GetMethod('InstallPackage',$flags).Invoke($null,$arguments)|Out-Null
 if(!$installer.GetMethod('Ready',$flags).Invoke($null,[object[]]@($game))){throw 'Installed official package failed readiness'}
 if([IO.File]::ReadAllText((Join-Path $game 'bf3.exe')) -ne 'base-game fixture, never executed' -or [IO.File]::ReadAllText((Join-Path $game 'player-save.txt')) -ne 'existing progress'){throw 'Client installation changed game files or progress'}
 $start=$installer.GetMethod('StartInfo',$flags).Invoke($null,[object[]]@($game))
 if($start.FileName -ne (Join-Path $game '.perseus-clients/venice-unleashed/vu.exe') -or $start.WorkingDirectory -ne [IO.Path]::GetDirectoryName($start.FileName) -or $start.Arguments -ne ('-gamepath "'+$game.Replace('\','/')+'"')){throw 'Play does not launch VU with the linked game folder'}
 Write-Output 'PASS: Official VU package installs separately, preserves game/progress files, and Play targets vu.exe with only -gamepath.'
}
$read=$launcher.GetMethod('ReadVeniceTotals',$flags)
$now=[DateTimeOffset]::UtcNow
$sample=@{samples=@(@{timestamp=$now.AddMinutes(-5).ToString('O');readings=@(@{game='vu';players=11;servers=56})},@{timestamp=$now.AddMinutes(-15).ToString('O');readings=@(@{game='vu';players=9;servers=54})})}|ConvertTo-Json -Depth 8
$total=$read.Invoke($null,[object[]]@([string]$sample,$now))
if($total.Players -ne 11 -or $total.Servers -ne 56){throw 'VU count parser did not select the newest sample'}
$negative=@{samples=@(@{timestamp=$now.ToString('O');readings=@(@{game='vu';players=-1;servers=56})})}|ConvertTo-Json -Depth 8
$unrelated=@{samples=@(@{timestamp=$now.ToString('O');readings=@(@{game='other';players=11;servers=56})})}|ConvertTo-Json -Depth 8
foreach($json in @('{"samples":[]}',$negative,$unrelated)) {
 $rejected=$false;try{$read.Invoke($null,[object[]]@([string]$json,$now))|Out-Null}catch{$rejected=$true}
 if(!$rejected){throw 'Invalid or unrelated census data accepted'}
}
if($launcher.GetField('Battlefield3DownloadUrl',$flags).GetRawConstantValue() -ne 'https://www.ea.com/games/battlefield/battlefield-3'){throw 'Download option is not the supplied official EA page'}
Write-Output 'PASS: Incomplete game rejected, official EA download destination, latest census sample and invalid-data rejection.'
if($Live) {
 $url=$launcher.GetField('VeniceCountSource',$flags).GetRawConstantValue()
 $json=(Invoke-WebRequest $url -UseBasicParsing -TimeoutSec 10).Content
 $total=$read.Invoke($null,[object[]]@([string]$json,[DateTimeOffset]::UtcNow))
 Write-Output ('VU reported players: '+$total.Players+'; servers: '+$total.Servers+'; sample: '+$total.At.ToString('O'))
}

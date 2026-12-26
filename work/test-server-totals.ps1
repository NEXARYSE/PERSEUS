$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$method=$assembly.GetType('Launcher').GetMethod('ReadServiceServerTotal',[Reflection.BindingFlags]'Static,NonPublic')
$marne=$method.Invoke($null,[object[]]@('{"data":{"serversOnline":7,"playersOnline":900}}',$false))
$warsaw=$method.Invoke($null,[object[]]@('{"data":{"serverStatistics":{"onlineServerCount":4,"onlinePlayerCount":800}}}',$true))
if($marne -ne 7 -or $warsaw -ne 4){throw 'Server count used players'}
$failed=$false;try{$method.Invoke($null,[object[]]@('{"data":{"playersOnline":900}}',$false))}catch{$failed=$true}
if(!$failed){throw 'Missing server total accepted'}
$bfv=(Invoke-WebRequest -UseBasicParsing https://api.marne.io/v2/games/bfv/statistics).Content
$count=$method.Invoke($null,[object[]]@($bfv,$false))
Write-Output "PASS: separate server/player totals, missing-total rejection; live BFV servers: $count"
param([switch]$Live)
$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$type=$assembly.GetType('Launcher',$true)
$flags=[Reflection.BindingFlags]'NonPublic,Static'
$read=$type.GetMethod('ReadMarnePlayers',$flags)
foreach($count in @(0,5,120)) {
 $json=@{data=@{playersOnline=$count;serversOnline=10;playerIds=2599}}|ConvertTo-Json -Compress -Depth 4
 foreach($fixture in @($json,(ConvertTo-Json -InputObject $json -Compress))) {
  if($read.Invoke($null,[object[]]@([string]$fixture)) -ne $count){throw 'MARNE parser lost zero, double encoding, or mixed online players with servers/lifetime IDs'}
 }
}
foreach($json in @('{}','{"data":null}','{"data":{"playersOnline":-1}}','{"data":{"playersOnline":"5"}}','{"data":{"serversOnline":10}}')) {
 $failed=$false;try{$read.Invoke($null,[object[]]@([string]$json))|Out-Null}catch{$failed=$true}
 if(!$failed){throw 'Invalid MARNE statistics accepted'}
}
if($type.GetMethod('ReadKillzonePlayers',$flags)){throw 'Killzone live-count code remains compiled'}
Write-Output 'PASS: MARNE online-player totals, genuine zero, double-encoded JSON, invalid-data rejection, and removed Killzone counter.'
if($Live) {
 $url=$type.GetField('MarneCountSource',$flags).GetRawConstantValue()
 $json=(Invoke-WebRequest $url -UseBasicParsing -TimeoutSec 15).Content
 Write-Output ('MARNE verified live players: '+$read.Invoke($null,[object[]]@([string]$json)))
}

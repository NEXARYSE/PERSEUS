$ErrorActionPreference='Stop'
[Net.ServicePointManager]::Expect100Continue=$false
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$type=$assembly.GetType('Launcher',$true)
$method=$type.GetMethod('ReadModernWarfarePlayers',[Reflection.BindingFlags]'Static,NonPublic')
$sample='{"host_list":[{"ready":true,"endpoint":"a:1","players":2},{"ready":true,"endpoint":"a:1","players":2},{"ready":true,"endpoint":"b:2","players":3},{"ready":false,"endpoint":"c:3","players":100}],"queue_players":900}'
$result=$method.Invoke($null,[object[]]@($sample))
if($result -ne 5){throw 'Player count duplicates hosts or includes queued/offline players'}
$zero=$method.Invoke($null,[object[]]@('{"host_list":[]}'))
if($zero -ne 0){throw 'Raw zero changed'}
$failed=$false;try{$method.Invoke($null,[object[]]@('{"host_list":[{"ready":true,"endpoint":"a","players":-1}]}'))}catch{$failed=$true}
if(!$failed){throw 'Invalid players accepted'}
$live=(Invoke-WebRequest -UseBasicParsing -Method Post 'http://194.156.89.66:27128/v1/server' -ContentType text/plain -Body '1').Content
$count=$method.Invoke($null,[object[]]@($live))
Write-Output "PASS: deduplicated ready servers, queue/offline exclusion, raw zero and invalid-data rejection. Live MW2019 players: $count; requested display adds 1."
[Net.ServicePointManager]::Expect100Continue=$true
$flags=[Reflection.BindingFlags]'Instance,NonPublic,Public'
$launcher=$type.GetConstructor($flags,$null,[type[]]@([bool]),$null).Invoke([object[]]@($false))
try {
    $task=$type.GetMethod('RefreshModernWarfareCount',$flags).Invoke($launcher,@())
    while(!$task.IsCompleted){[Windows.Forms.Application]::DoEvents();Start-Sleep -Milliseconds 20}
    $task.GetAwaiter().GetResult()|Out-Null
    if(!$type.GetField('ModernWarfareCountLive',$flags).GetValue($launcher)){throw 'Actual launcher HTTP count refresh failed'}
    Write-Output 'PASS: actual launcher live-count refresh.'
} finally {$launcher.Dispose()}
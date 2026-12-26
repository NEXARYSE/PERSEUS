$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$type=$assembly.GetType('Launcher',$true)
$flags=[Reflection.BindingFlags]'Instance,NonPublic,Public'
$launcher=$type.GetConstructor($flags,$null,[type[]]@([bool]),$null).Invoke([object[]]@($false))
try {
    $catalog=$type.GetField('LauncherCatalog',[Reflection.BindingFlags]'Static,NonPublic').GetValue($null)
    foreach($id in @('bf1','bfv','bf4','swbf2')) {
        $game=$catalog | Where-Object {$_.GetType().GetField('Id').GetValue($_) -eq $id}
        $task=$type.GetMethod('FetchClientServerList',$flags).Invoke($launcher,[object[]]@($game.PSObject.BaseObject))
        while(!$task.IsCompleted){[Windows.Forms.Application]::DoEvents();Start-Sleep -Milliseconds 20}
        $result=$task.GetAwaiter().GetResult()
        Write-Output "$id public rows: $($result.Count)"
    }
    $type.GetField('RenderedPage',$flags).SetValue($launcher,'Servers')
    $task=$type.GetMethod('RefreshServerTotals',$flags).Invoke($launcher,@())
    while(!$task.IsCompleted){[Windows.Forms.Application]::DoEvents();Start-Sleep -Milliseconds 20}
    $task.GetAwaiter().GetResult()
    $totals=$type.GetField('ServerTotals',$flags).GetValue($launcher)
    if(!$totals.ContainsKey('cod1') -or !$totals.ContainsKey('bf1') -or !$totals.ContainsKey('swbf2')){throw 'Expected independent live server totals did not load'}
    Write-Output "Independent server refresh populated $($totals.Count) game totals."
} finally {$launcher.Dispose()}
param([switch]$DownloadSamples)
$ErrorActionPreference = 'Stop'
$assembly = [Reflection.Assembly]::LoadFrom((Join-Path $PWD 'work/PERSEUS.exe'))
$installer = $assembly.GetType('BlackOpsIIInstaller', $true)
$flags = [Reflection.BindingFlags]'Static,NonPublic,Public'
$installer.GetMethod('EnableEmbeddedHasher', $flags).Invoke($null, @()) | Out-Null
$components = @($installer.GetMethod('GetComponents', $flags).Invoke($null, @('hmw')))
function Field($object, $name) { $object.GetType().GetField($name, [Reflection.BindingFlags]'Instance,Public,NonPublic').GetValue($object) }
function Assert($condition, $message) { if (!$condition) { throw $message } }
Assert ($components.Count -eq 2) 'Expected two Horizon components'
foreach ($component in $components) {
    Assert ((Field $component 'Required') -and (Field $component 'Visible')) 'Horizon packages must both be visible and required'
}
$entries = @($installer.GetMethod('SelectedFiles', $flags).Invoke($null, [object[]]@('hmw', [string[]]@(), [string[]]@())))
$base = @($entries | Where-Object {(Field $_ 'Component') -eq 'base'})
$hmw = @($entries | Where-Object {(Field $_ 'Component') -eq 'hmw'})
Assert ($base.Count -gt 7000 -and $hmw.Count -eq 135) 'Horizon manifest composition is incomplete'
Assert (($entries | Where-Object {(Field $_ 'Path') -eq 'hmw-mod.exe'}).Count -eq 1) 'HMW executable missing or duplicated'
Assert (($entries | Where-Object {(Field $_ 'Path') -eq 'h1_mp64_ship.exe'}).Count -eq 1) 'MWR multiplayer executable missing'
Assert (($entries | Where-Object {(Field $_ 'Path') -eq 'h1-mod.exe'}).Count -eq 0) 'Standalone H1 client should not replace HMW'
Assert (($entries | Where-Object {(Field $_ 'Component') -eq 'sp'}).Count -eq 0) 'Campaign was selected unnecessarily'
$video = @($entries | Where-Object {(Field $_ 'Path') -eq 'raw/video/default.bik'})
Assert ($video.Count -eq 1 -and (Field $video[0] 'Source') -eq 'h2m/') 'HMW video override did not win'
Assert (@($base | Where-Object {(Field $_ 'Source') -ne 'mwr_game_files/'}).Count -eq 0) 'Base files use the wrong provider path'
Assert (@($hmw | Where-Object {(Field $_ 'Source') -ne 'h2m/'}).Count -eq 0) 'HMW files use the wrong provider path'
$sum = ($entries | ForEach-Object {[long](Field $_ 'Size')} | Measure-Object -Sum).Sum
$componentSum = ($components | ForEach-Object {[long](Field $_ 'Size')} | Measure-Object -Sum).Sum
Assert ($sum -eq $componentSum) 'Displayed package sizes differ from the actual transfer'
Write-Output "PASS: two required packages; $($base.Count) base files; $($hmw.Count) HMW files; $sum bytes; distinct sources and correct overrides"

$campaign = @($installer.GetMethod('SelectedFiles', $flags).Invoke($null, [object[]]@('mw2r', [string[]]@('h2-mod'), [string[]]@())))
Assert ($campaign.Count -eq 257) 'MW2 Campaign Remastered manifest is incomplete'
$campaignExe = $campaign | Where-Object {(Field $_ 'Path') -eq 'MW2CR.exe'} | Select-Object -First 1
$campaignClient = $campaign | Where-Object {(Field $_ 'Path') -eq 'h2-mod.exe'} | Select-Object -First 1
Assert ($campaignExe -and (Field $campaignExe 'Source') -eq 'mw2r_game_files/') 'Campaign base executable uses the wrong source'
Assert ($campaignClient -and (Field $campaignClient 'Source') -eq 'h2-mod/' -and (Field $campaignClient 'Destination') -eq 'h2-mod.exe') 'H2 launch executable was not placed in the game folder'
$campaignData = @($campaign | Where-Object {(Field $_ 'Path').StartsWith('cdata/')})
Assert ($campaignData.Count -eq 68) 'H2 runtime assets missing'
foreach ($entry in $campaignData) {
    Assert ((Field $entry 'Destination') -eq ('.perseus-clients/h2-mod/' + (Field $entry 'Path'))) 'H2 runtime data was not staged correctly'
}
Write-Output 'PASS: MW2 Campaign Remastered base/client manifests, provider paths, executable placement and H2 runtime staging'

if ($DownloadSamples) {
    Add-Type 'public static class HorizonProgress { public static void Ignore(long offset, int count) {} }'
    $progress = [Delegate]::CreateDelegate([Action[long,int]], [HorizonProgress].GetMethod('Ignore'))
    $root = Join-Path ([IO.Path]::GetTempPath()) ('perseus-hmw-samples-' + [guid]::NewGuid())
    New-Item -ItemType Directory -Path $root | Out-Null
    $download = $installer.GetMethod('Download', $flags)
    $matches = $installer.GetMethod('Matches', $flags)
    $samples = @('hmw-mod.exe', 'h1_mp64_ship.exe', 'hmw-mod/maps/mp/mp_vlobby_room.d3dbsp.ents',
        'MW2CR.exe', 'h2-mod.exe', 'cdata/english/sound/voiceovers/afcaves/afcaves_nkl_2_3_r.flac')
    foreach ($name in $samples) {
        $entry = @($entries + $campaign) | Where-Object {(Field $_ 'Path') -eq $name} | Select-Object -First 1
        $target = Join-Path $root ([IO.Path]::GetFileName($name))
        $task = $download.Invoke($null, [object[]]@($entry.PSObject.BaseObject, [string]$target, $progress, [Threading.CancellationToken]::None))
        $null = $task.GetAwaiter().GetResult()
        Assert ($matches.Invoke($null, [object[]]@([string]$target, $entry.PSObject.BaseObject, [Threading.CancellationToken]::None))) "Integrity check failed for $name"
        Write-Output "PASS: downloaded and integrity-verified $name"
    }
    Write-Output "Samples: $root"
}

param([switch]$LiveDownload)
$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PWD 'work/PERSEUS.exe'))
$type=$assembly.GetType('Launcher')
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$read=$type.GetMethod('ReadWorldWarIIReloadedRelease',$flags)
$download=$type.GetMethod('WorldWarIIReloadedDownload',$flags)
$ensure=$type.GetMethod('EnsureWorldWarIIReloaded',$flags)
$retire=$type.GetMethod('RetireWorldWarIIManagedRules',$flags)
function Assert($condition,$message) {if(!$condition){throw $message}}
$json='{"version":"1.0.26","file":"WWII-Reloaded.exe","size":26834944,"sha256":"f48b1db9361d133137d9db418cac6f740dfa4f5f3a7f4e20aa124eb0a8343992"}'
$release=$read.Invoke($null,[object[]]@($json))
$url=$download.Invoke($null,[object[]]@($release))
Assert ($url.AbsoluteUri -eq 'https://github.com/alwaysbeast99-blip/nexaverse-ww2-updates/releases/download/v1.0.26/WWII-Reloaded.exe') 'Unexpected upstream binary URL'
foreach($bad in @($json.Replace('WWII-Reloaded.exe','s2x.exe'),$json.Replace('1.0.26','1.0.25'),
    $json.Replace('1.0.26','../1.0.26'),$json.Replace('26834944','0'),$json.Replace('f48b1db9','INVALID'),
    'null')) {
    $rejected=$false
    try {$null=$read.Invoke($null,[object[]]@($bad))}catch{$rejected=$true}
    Assert $rejected 'Invalid upstream feed was accepted'
}
$root=Join-Path $env:TEMP ('perseus-wwii-reloaded-test-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($root)|Out-Null
$cache=Join-Path $root 'client/WWII-Reloaded.exe'
$reference=Join-Path $env:TEMP 'perseus-ww2-upstream-v1.0.26/PERSEUS.exe'
if($LiveDownload) {
    $task=$ensure.Invoke($null,[object[]]@([string]$cache,$release,$null))
    $null=$task.GetAwaiter().GetResult()
} else {
    Assert (Test-Path $reference) 'Supply the inspected 1.0.26 reference or run -LiveDownload'
    [IO.Directory]::CreateDirectory((Split-Path $cache))|Out-Null
    Copy-Item -LiteralPath $reference -Destination $cache
}
Assert ((Get-FileHash $cache).Hash -eq 'F48B1DB9361D133137D9DB418CAC6F740DFA4F5F3A7F4E20AA124EB0A8343992') 'Official binary hash mismatch'
$before=(Get-Item $cache).LastWriteTimeUtc
$task=$ensure.Invoke($null,[object[]]@([string]$cache,$release,$null))
$null=$task.GetAwaiter().GetResult()
Assert ((Get-Item $cache).LastWriteTimeUtc -eq $before) 'Valid cached build was rewritten'
if($LiveDownload) {
    [IO.File]::WriteAllText($cache,'corrupt')
    $task=$ensure.Invoke($null,[object[]]@([string]$cache,$release,$null))
    $null=$task.GetAwaiter().GetResult()
    Assert ((Get-FileHash $cache).Hash -eq 'F48B1DB9361D133137D9DB418CAC6F740DFA4F5F3A7F4E20AA124EB0A8343992') 'Corrupt cache was not repaired'
}
$runtime=Join-Path $root 'runtime'
$files=@{
 'data/ui_scripts/mp/perseus_nexaverse/__init__.lua'="-- Nexaverse client rules, extracted from the user-supplied launcher.`nlegacy rules";
 'data/ui_scripts/mp/perseus_servers/__init__.lua'=(Get-Content work/game-assets/ww2-nexaverse-servers.lua -Raw);
 'data/scripts/mp/nexaverse_xp.gsc'=(Get-Content work/game-assets/ww2-nexaverse-xp.gsc -Raw);
 'profiles/NEXARYSE/mpdata'='existing earned progression';
 'data/ui_scripts/mp/unrelated/__init__.lua'='unrelated mod'
}
foreach($relative in $files.Keys) {
    $path=Join-Path $runtime $relative
    [IO.Directory]::CreateDirectory((Split-Path $path))|Out-Null
    [IO.File]::WriteAllText($path,$files[$relative])
}
$retire.Invoke($null,[object[]]@([string]$runtime))|Out-Null
Assert (!(Test-Path (Join-Path $runtime 'data/ui_scripts/mp/perseus_nexaverse/__init__.lua'))) 'Legacy managed rules are still active'
Assert (!(Test-Path (Join-Path $runtime 'data/ui_scripts/mp/perseus_servers/__init__.lua'))) 'Legacy managed filter is still active'
Assert (!(Test-Path (Join-Path $runtime 'data/scripts/mp/nexaverse_xp.gsc'))) 'Legacy managed XP script is still active'
Assert ((Get-Content (Join-Path $runtime 'profiles/NEXARYSE/mpdata') -Raw) -eq 'existing earned progression') 'Profile changed'
Assert ((Get-Content (Join-Path $runtime 'data/ui_scripts/mp/unrelated/__init__.lua') -Raw) -eq 'unrelated mod') 'Unrelated mod changed'
$backups=@(Get-ChildItem (Join-Path $runtime '.perseus-retired') -File -Recurse)
Assert ($backups.Count -eq 3) 'Retired managed script backups missing'
$retire.Invoke($null,[object[]]@([string]$runtime))|Out-Null
Assert (@(Get-ChildItem (Join-Path $runtime '.perseus-retired') -File -Recurse).Count -eq 3) 'Repeat retirement changed backups'
$unknown=Join-Path $runtime 'data/ui_scripts/mp/perseus_nexaverse/__init__.lua'
[IO.File]::WriteAllText($unknown,'unknown replacement')
$retire.Invoke($null,[object[]]@([string]$runtime))|Out-Null
Assert ((Get-Content $unknown -Raw) -eq 'unknown replacement') 'Unrecognized replacement was modified'
$catalog=$type.GetField('LauncherCatalog',$flags).GetValue($null)
$game=@($catalog|Where-Object {$_.GetType().GetField('Id').GetValue($_) -eq 'ww2'})[0]
Assert (!$game.GetType().GetProperty('DirectDownload').GetValue($game,$null)) 'WWII still advertises the legacy direct installer'
Assert ($game.GetType().GetField('ClientModes').GetValue($game)[0] -eq 'WWII-Reloaded.exe') 'WWII still points to S2x directly'
Write-Output 'PASS: official feed validation, upstream URL, exact binary/cached reuse, managed-script retirement/backups/idempotence, profiles and unrelated mods preserved, legacy direct installer disabled; upstream launcher not executed'
Write-Output ('Fixtures: '+$root)

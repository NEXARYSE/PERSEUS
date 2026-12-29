param([string]$Package,[switch]$Live)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms,System.Drawing,System.IO.Compression.FileSystem
$assembly=[Reflection.Assembly]::LoadFile((Join-Path $PSScriptRoot PERSEUS.exe))
$flags=[Reflection.BindingFlags]'Static,Instance,NonPublic,Public'
$installer=$assembly.GetType('NorthstarInstaller');$launcher=$assembly.GetType('Launcher')
$testRoot=Join-Path ([IO.Path]::GetTempPath()) ('perseus-northstar-tests-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($testRoot) | Out-Null
$passed=[Collections.Generic.List[string]]::new()
function Call($type,$instance,$name,[object[]]$values) {
    $parameters=[object[]]::new($values.Length)
    for($i=0;$i -lt $values.Length;$i++){if($null -ne $values[$i]){$parameters[$i]=$values[$i].PSObject.BaseObject}}
    $type.GetMethod($name,$flags).Invoke($instance,$parameters)
}
function Check($condition,$name){if(!$condition){throw "FAILED: $name"};$passed.Add($name)}
$base='{"lastHeartbeat":0,"id":"1234567890abcdef1234567890abcdef","name":"^FFFFFFFFTest server","map":"mp_glitch","playlist":"tdm","playerCount":3,"maxPlayers":12,"region":"US West","hasPassword":true}'
$servers=@(Call $launcher $null ReadNorthstarServers @('['+$base+','+$base+']'))
Check ($servers.Count -eq 1 -and $servers[0].Players -eq 3 -and $servers[0].Capacity -eq 12) 'Server records are deduplicated and counts are accurate'
Check ($servers[0].Name -eq 'Test server' -and $servers[0].Note -eq 'Password required') 'Formatting codes are removed and password status is retained'
Check ($servers[0].Map -eq 'mp_glitch' -and $servers[0].Mode -eq 'tdm' -and $servers[0].Region -eq 'US West') 'Reported map, playlist and region are preserved'
Check (@(Call $launcher $null ReadNorthstarServers @('[]')).Count -eq 0) 'A valid empty feed produces a real zero'
foreach($json in @('{}','[{}]',('['+$base.Replace('"playerCount":3','"playerCount":13')+']'),('['+$base.Replace('"playerCount":3','"playerCount":true')+']'),('['+$base.Replace('"playerCount":3','"playerCount":"unknown"')+']'))){
    $rejected=$false;try{Call $launcher $null ReadNorthstarServers @($json) | Out-Null}catch{$rejected=$true};Check $rejected 'Invalid server metadata is rejected instead of fabricating a count'
}
foreach($path in @('Titanfall2.exe','r2/cfg/autoexec.cfg','R2Northstar/enabledmods.json','R2Northstar/save_data/profile.json','../escape','R2Northstar/mods/../escape','bin/x64_retail/a:stream')) {
    $allowed=$false;try{$allowed=Call $installer $null AllowedFile @($path)}catch{}
    Check (!$allowed) "Client package cannot replace protected or unsafe path: $path"
}
Check (Call $installer $null AllowedFile @('R2Northstar/mods/Northstar.Client/mod.json')) 'Official client content has a supported destination'
Check ($installer.GetField('DownloadGameUrl',$flags).GetRawConstantValue() -eq 'https://www.ea.com/games/titanfall/titanfall-2') 'Download the game uses the requested EA page'
$folder=Join-Path $testRoot game
[IO.Directory]::CreateDirectory((Join-Path $folder r2)) | Out-Null
[IO.Directory]::CreateDirectory((Join-Path $folder vpk)) | Out-Null
[IO.File]::WriteAllText((Join-Path $folder Titanfall2.exe),'base game fixture; never executed')
Call $installer $null ValidateGame @($folder) | Out-Null
Check (!(Call $installer $null Ready @($folder))) 'A base game alone does not falsely report Northstar ready'
$token=[Threading.CancellationToken]::None
if($Package) {
    $sha=(Get-FileHash -LiteralPath $Package -Algorithm SHA256).Hash
    if($sha -ne 'E491AD232B35AAE4C5904EC58D900AE9B308A07CC7A9C5016F662AB508FD1DE0'){throw 'Expected the audited official v1.31.16 package'}
    $metadata=@{tag_name='v1.31.16';draft=$false;prerelease=$false;assets=@(@{name='Northstar.release.v1.31.16.zip';size=(Get-Item -LiteralPath $Package).Length;digest='sha256:'+$sha;browser_download_url='https://github.com/R2Northstar/Northstar/releases/download/v1.31.16/Northstar.release.v1.31.16.zip'})} | ConvertTo-Json -Depth 5
    $release=Call $installer $null ReadRelease @($metadata)
    Check ($release.Version -eq 'v1.31.16') 'Official release metadata and digest are accepted'
    $rejected=$false;try{Call $installer $null ReadRelease @($metadata.Replace('https://github.com/R2Northstar/Northstar/releases/','https://example.invalid/releases/')) | Out-Null}catch{$rejected=$true}
    Check $rejected 'Unexpected release download location is rejected'
    $custom=Join-Path $folder R2Northstar/mods/MyMod/settings.json
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($custom)) | Out-Null
    [IO.File]::WriteAllText($custom,'my custom settings')
    $original=Join-Path $folder bin/x64_retail/wsock32.dll
    [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($original)) | Out-Null
    [IO.File]::WriteAllText($original,'original file fixture')
    Call $installer $null InstallArchive @($folder,$Package,$release,$null,$token) | Out-Null
    Check (Call $installer $null Ready @($folder)) 'Real official package installs its required runtime and core mods'
    Check ([IO.File]::ReadAllText($custom) -eq 'my custom settings') 'Existing custom mods are preserved'
    Check ([IO.File]::ReadAllText((Join-Path $folder Titanfall2.exe)) -eq 'base game fixture; never executed') 'Base game executable remains unchanged'
    $backups=@(Get-ChildItem -LiteralPath (Join-Path $folder .perseus-northstar/backups) -File -Recurse)
    Check ($backups.Count -eq 1 -and [IO.File]::ReadAllText($backups[0].FullName) -eq 'original file fixture') 'Replaced files retain an exact original backup'
    Call $installer $null InstallArchive @($folder,$Package,$release,$null,$token) | Out-Null
    Check (@(Get-ChildItem -LiteralPath (Join-Path $folder .perseus-northstar/backups) -File -Recurse).Count -eq 1) 'Reinstall reuses identical content without redundant backups'
    $start=Call $installer $null StartInfo @($folder)
    Check ($start.WorkingDirectory -eq $folder -and $start.FileName -eq (Join-Path $folder NorthstarLauncher.exe) -and $start.Arguments -eq '') 'Play uses the native launcher and correct working directory without authentication overrides'
    $cancel=[Threading.CancellationTokenSource]::new();$cancel.Cancel();$rejected=$false
    try {Call $installer $null InstallArchive @($folder,$Package,$release,$null,$cancel.Token) | Out-Null}catch{$rejected=$true}finally{$cancel.Dispose()}
    Check ($rejected -and (Call $installer $null Ready @($folder))) 'Canceled installation preserves the previous ready client'
    if($Live) {
        $cacheBase=Join-Path $testRoot downloads
        $installer.GetField('CacheBase',$flags).SetValue($null,$cacheBase)
        $cache=Join-Path $cacheBase v1.31.16
        [IO.Directory]::CreateDirectory($cache) | Out-Null
        $partial=Join-Path $cache Northstar.zip.part
        $input=[IO.File]::OpenRead($Package);$output=[IO.File]::Create($partial)
        try{$bytes=[byte[]]::new(1048576);$read=$input.Read($bytes,0,$bytes.Length);$output.Write($bytes,0,$read)}finally{$input.Dispose();$output.Dispose()}
        (Call $installer $null Install @($folder,$null,$token)).GetAwaiter().GetResult() | Out-Null
        Check ((Get-FileHash -LiteralPath (Join-Path $cache Northstar.zip) -Algorithm SHA256).Hash -eq $sha) 'Production downloader resumes a real official package and validates its SHA-256'
        Check ((Call $installer $null Ready @($folder)) -and !(Test-Path -LiteralPath $partial)) 'Production download and installation complete without leftover partial files'
    }
}
if($Live) {
    [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
    $actual=@((Call $launcher $null FetchNorthstarServers @()).GetAwaiter().GetResult())
    Check ($actual.Count -gt 0) 'Production Northstar feed returns actual server listings'
    $actual | Select-Object Address,Name,Players,Capacity,Map,Mode,Region | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $testRoot live-servers.json)
    [pscustomobject]@{servers=$actual.Count;players=($actual | Measure-Object Players -Sum).Sum;capturedUtc=[DateTime]::UtcNow.ToString('O')} | ConvertTo-Json | Set-Content (Join-Path $testRoot live-count.json)
}else{$actual=$servers}
$launcher.GetField('Folder',$flags).SetValue($null,$testRoot)
$launcher.GetField('State',$flags).SetValue($null,(Join-Path $testRoot launcher.xml))
$launcher.GetField('HostedSelfTest',$flags).SetValue($null,$true)
$probe=$launcher.GetConstructor($flags,$null,[Type[]]@([bool]),$null).Invoke([object[]]@($false))
try {
    $probe.StartPosition=[Windows.Forms.FormStartPosition]::Manual;$probe.Location=[Drawing.Point]::new(-20000,-20000)
    $launcher.GetField('LastPublicCountPoll',$flags).SetValue($probe,[DateTime]::UtcNow)
    $launcher.GetField('LastBattleCatPoll',$flags).SetValue($probe,[DateTime]::UtcNow)
    $launcher.GetField('NorthstarPlayers',$flags).SetValue($probe,[long](($actual | Measure-Object Players -Sum).Sum))
    $launcher.GetField('NorthstarPlayersAt',$flags).SetValue($probe,[DateTime]::UtcNow)
    $game=$launcher.GetField('LauncherCatalog',$flags).GetValue($null) | Where-Object Id -eq tf2
    Check ($null -ne $game -and (Call $launcher $null HasServerList @($game))) 'Titanfall 2 appears in the catalog and server picker'
    Check ((Call $launcher $null CatalogClientLabel @($game)) -eq 'Northstar' -and !$game.DirectDownload) 'Library client label is Northstar; the base game is not falsely bundled'
    $launcher.GetField('ModGame',$flags) | Out-Null
    $launcher.GetField('Page',$flags).SetValue($probe,'Library');Call $launcher $probe ShowPage @() | Out-Null
    $pages=$launcher.GetField('Pages',$flags).GetValue($probe)
    $card=@($pages.Controls | ForEach-Object {$_.Controls} | Where-Object {$_.Tag -eq 'tf2'})[0]
    Check ($null -ne $card) 'Titanfall 2 library card is rendered'
    $badge=@($card.Controls | Where-Object {$_.GetType().Name -eq 'PlayerCountBadge'})
    Check ($badge.Count -eq 1 -and $badge[0].AccessibleName.StartsWith('Live player count')) 'Library has one live player badge and no fabricated launcher count'
    $probe.Show();[Windows.Forms.Application]::DoEvents()
    $bitmap=[Drawing.Bitmap]::new($probe.Width,$probe.Height)
    try{$probe.DrawToBitmap($bitmap,[Drawing.Rectangle]::new(0,0,$bitmap.Width,$bitmap.Height));$bitmap.Save((Join-Path $testRoot library.png))}finally{$bitmap.Dispose()}
    $bitmap=[Drawing.Bitmap]::new($card.Width,$card.Height)
    try{$card.DrawToBitmap($bitmap,[Drawing.Rectangle]::new(0,0,$bitmap.Width,$bitmap.Height));$bitmap.Save((Join-Path $testRoot titanfall-card.png))}finally{$bitmap.Dispose()}
    $launcher.GetField('Page',$flags).SetValue($probe,'Servers')
    $launcher.GetField('ServerGame',$flags).SetValue($probe,$game)
    Call $launcher $probe ShowPage @() | Out-Null
    $pages=$launcher.GetField('Pages',$flags).GetValue($probe)
    $table=@($pages.Controls | ForEach-Object {$_.Controls} | Where-Object {$_ -is [Windows.Forms.DataGridView]})[0]
    $deadline=[DateTime]::UtcNow.AddSeconds(10)
    while($table.Rows.Count -ne $actual.Count -and [DateTime]::UtcNow -lt $deadline){[Windows.Forms.Application]::DoEvents();[Threading.Thread]::Sleep(20)}
    Check ($table.Rows.Count -eq $actual.Count) 'Live Northstar servers render in the native PERSEUS table'
    Check ($table.Width -gt 700) 'Server browser fills the available page width'
    $bitmap=[Drawing.Bitmap]::new($probe.Width,$probe.Height)
    try{$probe.DrawToBitmap($bitmap,[Drawing.Rectangle]::new(0,0,$bitmap.Width,$bitmap.Height));$bitmap.Save((Join-Path $testRoot servers.png))}finally{$bitmap.Dispose()}
}finally{$probe.Dispose()}
$passed | Set-Content (Join-Path $testRoot passed.txt)
Write-Output ('Passed: '+$passed.Count)
Write-Output ('Evidence: '+$testRoot)

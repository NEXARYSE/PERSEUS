param([switch]$Live,[string]$Packages)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
$assembly=[Reflection.Assembly]::LoadFile((Join-Path $PSScriptRoot PERSEUS.exe))
$flags=[Reflection.BindingFlags]'Static,Instance,NonPublic,Public'
$launcher=$assembly.GetType('Launcher');$installer=$assembly.GetType('CommunityClientInstaller')
$testRoot=Join-Path ([IO.Path]::GetTempPath()) ('perseus-community-tests-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($testRoot) | Out-Null
$passed=[Collections.Generic.List[string]]::new()
function Call($type,$instance,$name,[object[]]$values){$parameters=[object[]]::new($values.Length);for($i=0;$i -lt $values.Length;$i++){if($null -ne $values[$i]){$parameters[$i]=$values[$i].PSObject.BaseObject}};$type.GetMethod($name,$flags).Invoke($instance,$parameters)}
function Check($condition,$name){if(!$condition){throw "FAILED: $name"};$passed.Add($name)}
function Pump($task){$deadline=[DateTime]::UtcNow.AddSeconds(45);while(!$task.IsCompleted -and [DateTime]::UtcNow -lt $deadline){[Windows.Forms.Application]::DoEvents();[Threading.Thread]::Sleep(20)};if(!$task.IsCompleted){throw 'Operation did not complete'};$task.GetAwaiter().GetResult()}
Call $assembly.GetType('BlackOpsIIInstaller') $null EnableEmbeddedHasher @() | Out-Null
$fixture='{"host_list":[{"ready":true,"endpoint":"203.0.113.1:3074","players":3,"capacity":12},{"ready":true,"endpoint":"203.0.113.2:3074","players":5,"capacity":12},{"ready":true,"endpoint":"203.0.113.1:3074","players":3,"capacity":12},{"ready":false,"players":99}]}'
Check ((Call $launcher $null ReadModernWarfarePlayers @($fixture)) -eq 8) 'MW19 totals ready CoD Reloaded servers once per endpoint'
Check ((Call $launcher $null ReadModernWarfarePlayers @('{"host_list":[]}')) -eq 0) 'An empty valid MW19 feed reports zero without a baseline'
Check ((Call $launcher $null ReadModernWarfarePlayers @('{"host_list":[{"ready":true,"endpoint":"203.0.113.1:3074","players":0,"capacity":12}]}')) -eq 0) 'A ready but empty MW19 server reports a genuine zero'
foreach($json in @($fixture.Replace('"players":3','"players":-1'),$fixture.Replace('"players":3','"players":13'),$fixture.Replace('"players":3','"players":"unknown"'),$fixture.Replace('"players":3,',''),'{"host_list":[null]}')){$rejected=$false;try{Call $launcher $null ReadModernWarfarePlayers @($json)|Out-Null}catch{$rejected=$true};Check $rejected 'Invalid or missing MW19 counts are rejected instead of invented'}
Check ($null -eq $launcher.GetField('SteamChartsClient',$flags) -and $null -eq $launcher.GetMethod('RefreshColdWarCount',$flags)) 'SteamCharts polling and Cold War count polling are removed'
foreach($id in @('bfbc2','halo2')) {
    $client=Call $installer $null Get @($id)
    foreach($path in @('../escape',$client.Executable,'profiles/account.json','settings.ini','mods/tool.ps1')){$allowed=$false;try{$allowed=Call $installer $null AllowedFile @($id,$path)}catch{};Check (!$allowed) "$id rejects unsafe or protected client destinations: $path"}
    if($Packages) {
        $package=Join-Path $Packages $(if($id -eq 'bfbc2'){'rome.zip'}else{'cartographer.zip'})
        $folder=Join-Path $testRoot $id
        [IO.Directory]::CreateDirectory((Join-Path $folder $client.RequiredFolder)) | Out-Null
        [IO.File]::WriteAllText((Join-Path $folder $client.Executable),'inert original game fixture; never executed')
        [IO.File]::WriteAllText((Join-Path $folder settings.ini),'saved user settings')
        [IO.File]::WriteAllBytes((Join-Path $folder $client.Runtime),[byte[]]::new(2048))
        Check (!(Call $installer $null Ready @($id,$folder))) "$id does not mistake an unrelated DLL for the community client"
        [IO.File]::WriteAllText((Join-Path $folder $client.Runtime),'original runtime fixture')
        Call $installer $null InstallArchive @($id,$folder,$package,$null,[Threading.CancellationToken]::None) | Out-Null
        Check (Call $installer $null Ready @($id,$folder)) "$id official package installs its runtime"
        Check ([IO.File]::ReadAllText((Join-Path $folder settings.ini)) -eq 'saved user settings') "$id preserves user settings"
        Check ([IO.File]::ReadAllText((Join-Path $folder $client.Executable)) -eq 'inert original game fixture; never executed') "$id preserves the base executable"
        $backup=@(Get-ChildItem -LiteralPath (Join-Path $folder ".perseus-community/$id/backups") -File -Recurse)
        Check ($backup.Count -eq 1 -and [IO.File]::ReadAllText($backup[0].FullName) -eq 'original runtime fixture') "$id preserves replaced originals in a backup"
        Call $installer $null InstallArchive @($id,$folder,$package,$null,[Threading.CancellationToken]::None) | Out-Null
        Check (@(Get-ChildItem -LiteralPath (Join-Path $folder ".perseus-community/$id/backups") -File -Recurse).Count -eq 1) "$id repeated installation avoids redundant backups"
        $start=Call $installer $null StartInfo @($id,$folder)
        Check ($start.FileName -eq (Join-Path $folder $client.Executable) -and $start.WorkingDirectory -eq $folder -and $start.Arguments -eq '') "$id uses the native game launch path without authentication overrides"
        $marker=Join-Path $folder ".perseus-community/$id/installing";[IO.File]::WriteAllText($marker,'incomplete fixture')
        Check (!(Call $installer $null Ready @($id,$folder))) "$id incomplete installation blocks Play"
        Call $installer $null InstallArchive @($id,$folder,$package,$null,[Threading.CancellationToken]::None) | Out-Null
        Check (Call $installer $null Ready @($id,$folder)) "$id repair recovers the incomplete installation"
    }
}
$liveLists=@{}
if($Live) {
    [Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
    foreach($id in @('bfbc2','bf3','halo2')){
        $list=if($id -eq 'halo2'){(Call $launcher $null FetchCartographerServers @()).GetAwaiter().GetResult()}else{(Call $launcher $null FetchBflistServers @($id)).GetAwaiter().GetResult()}
        Check ($list.Count -gt 0) "$id returns actual public listings before game setup"
        $liveLists[$id]=$list
        $list | Select-Object Address,Name,Map,Mode,Players,Capacity,Region | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $testRoot "$id-servers.json")
    }
}
$launcher.GetField('Folder',$flags).SetValue($null,$testRoot);$launcher.GetField('State',$flags).SetValue($null,(Join-Path $testRoot launcher.xml));$launcher.GetField('HostedSelfTest',$flags).SetValue($null,$true)
$probe=$launcher.GetConstructor($flags,$null,[Type[]]@([bool]),$null).Invoke([object[]]@($false))
try {
    $probe.StartPosition=[Windows.Forms.FormStartPosition]::Manual;$probe.Location=[Drawing.Point]::new(-20000,-20000)
    foreach($field in @('LastPublicCountPoll','LastBattleCatPoll','LastServerTotalPoll')){$launcher.GetField($field,$flags).SetValue($probe,[DateTime]::UtcNow)}
    $games=$launcher.GetField('LauncherCatalog',$flags).GetValue($null)
    $halo=$games|Where-Object Id -eq 'halo2'
    Check ($null -eq $halo.FeaturedLogo -and $halo.FeaturedArtwork.Width -gt 0) 'Halo 2 featured presentation uses clean artwork and its game title instead of the Cartographer logo'
    Check ((Call $launcher $null CommunitySetupDownloadUrl @('halo2')) -eq 'https://www.h2maps.net/Cartographer/Installer/h2pc_installer_2.1.zip.torrent') 'Halo 2 download opens the requested installer torrent'
    $launcher.GetField('FeaturedGame',$flags).SetValue($probe,[Array]::IndexOf($games,$halo))
    $launcher.GetField('Page',$flags).SetValue($probe,'Launch');Call $launcher $probe ShowPage @() | Out-Null
    $probe.Show();[Windows.Forms.Application]::DoEvents()
    $bitmap=[Drawing.Bitmap]::new($probe.Width,$probe.Height);try{$probe.DrawToBitmap($bitmap,[Drawing.Rectangle]::new(0,0,$bitmap.Width,$bitmap.Height));$bitmap.Save((Join-Path $testRoot 'halo2-featured.png'))}finally{$bitmap.Dispose()}
    $ids=@($games | ForEach-Object Id)
    Check ([Array]::IndexOf($ids,'halo2') -eq [Array]::IndexOf($ids,'coduo')+1) 'Halo 2 follows United Offensive in original release order'
    Check ([Array]::IndexOf($ids,'bfbc2') -eq [Array]::IndexOf($ids,'mw2')+1) 'Bad Company 2 follows Modern Warfare 2 in original release order'
    Check ([Array]::IndexOf($ids,'tf2') -eq [Array]::IndexOf($ids,'iw')-1) 'Titanfall 2 stays immediately left of Infinite Warfare'
    $launcher.GetField('Page',$flags).SetValue($probe,'Library');Call $launcher $probe ShowPage @() | Out-Null
    $pages=$launcher.GetField('Pages',$flags).GetValue($probe)
    $cards=@($pages.Controls | ForEach-Object {$_.Controls} | Where-Object {$_.GetType().Name -eq 'WallpaperPanel'})
    $cold=$cards | Where-Object Tag -eq cw;Check (@($cold.Controls | Where-Object {$_.GetType().Name -eq 'PlayerCountBadge'}).Count -eq 0) 'Cold War renders with no live-count badge'
    $mw=$cards | Where-Object Tag -eq mw2019
    $launcher.GetField('ModernWarfarePlayers',$flags).SetValue($probe,[long]8);$launcher.GetField('ModernWarfareCountLive',$flags).SetValue($probe,$true);$launcher.GetField('ModernWarfarePlayersAt',$flags).SetValue($probe,[DateTime]::UtcNow)
    Call $launcher $probe UpdateModernWarfareBadges @($mw) | Out-Null
    $badge=@($mw.Controls | Where-Object {$_.GetType().Name -eq 'PlayerCountBadge'})
    Check ($badge[0].AccessibleName.EndsWith('8')) 'MW19 badge renders the client-derived total'
    $launcher.GetField('ModernWarfarePlayersAt',$flags).SetValue($probe,[DateTime]::UtcNow.AddMinutes(-2));Call $launcher $probe UpdateModernWarfareBadges @($mw) | Out-Null
    Check ($badge[0].AccessibleName.EndsWith('unavailable')) 'Stale MW19 totals become unavailable'
    if($Live) {
        Pump (Call $launcher $probe RefreshModernWarfareCount @()) | Out-Null
        Check ($launcher.GetField('ModernWarfareCountLive',$flags).GetValue($probe)) 'Production MW19 count refresh succeeds from CoD Reloaded'
        Call $launcher $probe UpdateModernWarfareBadges @($mw) | Out-Null
        Check ($badge[0].AccessibleName.EndsWith([string]$launcher.GetField('ModernWarfarePlayers',$flags).GetValue($probe))) 'MW19 badge displays the actual live client result, including zero'
        [pscustomobject]@{source='CoD Reloaded ready public servers';players=$launcher.GetField('ModernWarfarePlayers',$flags).GetValue($probe);observedUtc=[DateTime]::UtcNow.ToString('O')} | ConvertTo-Json | Set-Content (Join-Path $testRoot mw19-count.json)
    }
    $probe.Show();[Windows.Forms.Application]::DoEvents()
    Check (!$badge[1].Visible) 'The orange MW19 launcher count stays hidden when unavailable'
    Check ([string]::IsNullOrEmpty($launcher.GetField('NavigationHints',$flags).GetValue($probe).GetToolTip($badge[0]))) 'MW19 live player count has no tooltip'
    foreach($id in @('halo2','bfbc2','cw','mw2019')){$card=$cards | Where-Object Tag -eq $id;$bitmap=[Drawing.Bitmap]::new($card.Width,$card.Height);try{$card.DrawToBitmap($bitmap,[Drawing.Rectangle]::new(0,0,$bitmap.Width,$bitmap.Height));$bitmap.Save((Join-Path $testRoot "$id-card.png"))}finally{$bitmap.Dispose()}}
    $launcher.GetField('Page',$flags).SetValue($probe,'Servers');$launcher.GetField('ServerGame',$flags).SetValue($probe,$null);Call $launcher $probe ShowPage @() | Out-Null
    $pages=$launcher.GetField('Pages',$flags).GetValue($probe);$picker=@($pages.Controls | Where-Object Tag -eq 'Servers overview')[0]
    Check ($picker.Controls.Count -eq $games.Length) 'Every catalog game appears in Servers without setup'
    foreach($id in @('cw','mw2r','bo4')){$launcher.GetField('ServerGame',$flags).SetValue($probe,($games|Where-Object Id -eq $id));Call $launcher $probe ShowPage @() | Out-Null;$pages=$launcher.GetField('Pages',$flags).GetValue($probe);Check (@($pages.Controls|Where-Object Tag -eq 'Unsupported server feed').Count -eq 1) "$id explains the absent public feed without demanding setup"}
    foreach($id in @('tf2','halo2','bfbc2','cw','ww2','bo4','hmw')){
        $launcher.GetField('Page',$flags).SetValue($probe,'Mods');$launcher.GetField('ModGame',$flags).SetValue($probe,($games|Where-Object Id -eq $id));Call $launcher $probe ShowPage @() | Out-Null
        $pages=$launcher.GetField('Pages',$flags).GetValue($probe);Check (@($pages.Controls|Where-Object Tag -eq 'Client mods').Count -eq 1) "$id exposes supported mod resources before setup"
    }
    if($Live){foreach($id in @('halo2','bfbc2','bf3')){
        $launcher.GetField('Page',$flags).SetValue($probe,'Servers');$launcher.GetField('ServerGame',$flags).SetValue($probe,($games|Where-Object Id -eq $id));Call $launcher $probe ShowPage @() | Out-Null
        $pages=$launcher.GetField('Pages',$flags).GetValue($probe);$table=@($pages.Controls | ForEach-Object {$_.Controls} | Where-Object {$_ -is [Windows.Forms.DataGridView]})[0]
        $deadline=[DateTime]::UtcNow.AddSeconds(20);while($table.Rows.Count -eq 0 -and [DateTime]::UtcNow -lt $deadline){[Windows.Forms.Application]::DoEvents();[Threading.Thread]::Sleep(20)}
        Check ($table.Rows.Count -gt 0 -and $table.Width -gt 700) "$id public server page renders and works before setup"
        $bitmap=[Drawing.Bitmap]::new($probe.Width,$probe.Height);try{$probe.DrawToBitmap($bitmap,[Drawing.Rectangle]::new(0,0,$bitmap.Width,$bitmap.Height));$bitmap.Save((Join-Path $testRoot "$id-page.png"))}finally{$bitmap.Dispose()}
    }}
}finally{$probe.Dispose()}
$passed | Set-Content (Join-Path $testRoot passed.txt)
Write-Output ('Passed: '+$passed.Count)
Write-Output ('Evidence: '+$testRoot)

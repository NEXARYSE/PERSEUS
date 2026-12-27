param([switch]$Live)
$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$type=$assembly.GetType('Launcher',$true)
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$combine=$type.GetMethod('CombineBattleCatCounts',$flags)
$combineArgs=New-Object object[] 1
$combineArgs[0]=[Nullable[long][]]@(40,2)
if($combine.Invoke($null,$combineArgs) -ne 42){throw 'BattleCat and Mals were not added into one total'}
$combineArgs[0]=[Nullable[long][]]@(0,0)
if($combine.Invoke($null,$combineArgs) -ne 0){throw 'Combined genuine zero was lost'}
$combineArgs[0]=[Nullable[long][]]@(40,$null)
if($null -ne $combine.Invoke($null,$combineArgs)){throw 'An unavailable server was silently counted as zero'}
$pinMethod=$type.GetMethod('PublicCertificatePin',$flags)
$verify=$type.GetMethod('StatusCertificateMatches',$flags)
$pem=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'battlecat-status-public.pem'))
$raw=[Convert]::FromBase64String(($pem -replace '-----[^-]+-----','' -replace '\s',''))
$pin=$pinMethod.Invoke($null,[object[]]@(,$raw))
if($pin -ne 'sha256//X6JI5AHkuPiFO5kL1lspZr99azm9ryIkwXEXZ413ycQ='){throw 'SPKI parser does not match the previously trusted server identity'}
if(!$verify.Invoke($null,[object[]]@($raw,[string]$pin,[DateTime]::UtcNow))){throw 'Trusted current certificate rejected'}
if($verify.Invoke($null,[object[]]@($raw,'sha256//wrong',[DateTime]::UtcNow))){throw 'Wrong certificate pin accepted'}
if($verify.Invoke($null,[object[]]@($raw,[string]$pin,[DateTime]::MaxValue))){throw 'Expired certificate accepted'}
Write-Output 'PASS: public-key pin, wrong-pin rejection, and certificate validity.'
$installer=$assembly.GetType('BattleCatInstaller',$true)
$config=$installer.GetMethod('ConfigureServer',$flags)
$directory=[string](Join-Path $PSScriptRoot ('test-defaults-'+[Guid]::NewGuid().ToString('N')))
$config.Invoke($null,[object[]]@($directory,'Fixture player')) | Out-Null
$settingsPath=Join-Path $directory 'settings.json'
$settings=Get-Content $settingsPath -Raw | ConvertFrom-Json
$addresses=@($settings.servers | ForEach-Object {$_.address})
if($addresses.Count -ne 2 -or 'https://195.26.247.55' -notin $addresses -or 'https://185.246.152.87' -notin $addresses -or 'https://45.94.31.65' -in $addresses){throw 'New XDefiant setup defaults are incorrect'}
$before=[IO.File]::ReadAllText($settingsPath)
$config.Invoke($null,[object[]]@($directory,'Fixture player')) | Out-Null
if([IO.File]::ReadAllText($settingsPath) -cne $before){throw 'Repeated default setup changed existing settings'}
Write-Output 'PASS: New setups contain BattleCat and Mals NA exactly once.'
$fixture=@{servers=@(
 @{name='BattleCat Official';address='https://45.94.31.65';identity=@{kind='key';key='old-host-identity'}},
 @{name='BattleCat';address='https://185.246.152.87';identity=@{kind='key';key='new-host-identity'}},
 @{name='My server';address='https://custom.example';preferP2p=$true}
 );selected='https://45.94.31.65';playerName='Existing player';extra='preserve'}
[IO.File]::WriteAllText($settingsPath,($fixture|ConvertTo-Json -Depth 10))
$config.Invoke($null,[object[]]@($directory,'Ignored new name'))|Out-Null
$migrated=Get-Content $settingsPath -Raw|ConvertFrom-Json
if(@($migrated.servers).Count -ne 3 -or @($migrated.servers|Where-Object {$_.address -eq 'https://45.94.31.65'}).Count -ne 0){throw 'Retired endpoint was not removed'}
$official=$migrated.servers|Where-Object {$_.address -eq 'https://185.246.152.87'}
if($migrated.selected -ne $official.address -or $official.identity.key -ne 'new-host-identity' -or $migrated.playerName -ne 'Existing player' -or $migrated.extra -ne 'preserve'){throw 'Migration changed active server identity or unrelated preferences'}
$before=[IO.File]::ReadAllText($settingsPath)
$config.Invoke($null,[object[]]@($directory,'Ignored new name'))|Out-Null
if([IO.File]::ReadAllText($settingsPath) -cne $before){throw 'Legacy migration was not idempotent'}
$fixture=@{servers=@(@{name='Old official';address='https://45.94.31.65/';identity=@{key='must-not-transfer'}});selected='https://45.94.31.65/'}
[IO.File]::WriteAllText($settingsPath,($fixture|ConvertTo-Json -Depth 10))
$config.Invoke($null,[object[]]@($directory,'Fixture'))|Out-Null
$migrated=Get-Content $settingsPath -Raw|ConvertFrom-Json
$official=$migrated.servers|Where-Object {$_.address -eq 'https://185.246.152.87'}
if(@($migrated.servers).Count -ne 2 -or $official.identity -or $migrated.selected -ne $official.address){throw 'Old-only setup copied the retired identity to a new host'}
Write-Output 'PASS: Legacy endpoint removal, selection migration, current trust/custom preference preservation, no cross-host identity copying, and idempotence.'
$fixture=@{servers=@(
 @{name='PERSEUS OFFICIAL';address='https://108.175.1.244/';identity=@{key='retired-key'}},
 @{name='Mals NA Central Server';address='https://195.26.247.55';identity=@{key='mals-key'}},
 @{name='BattleCat';address='https://185.246.152.87';identity=@{key='battlecat-key'}}
 );selected='https://108.175.1.244/';extra='keep'}
[IO.File]::WriteAllText($settingsPath,($fixture|ConvertTo-Json -Depth 10))
$config.Invoke($null,[object[]]@($directory,'Fixture'))|Out-Null
$migrated=Get-Content $settingsPath -Raw|ConvertFrom-Json
if(@($migrated.servers).Count -ne 2 -or ($migrated.servers.address -contains 'https://108.175.1.244/') -or $migrated.selected -ne 'https://185.246.152.87' -or $migrated.extra -ne 'keep'){throw 'PERSEUS removal failed'}
if(($migrated.servers|Where-Object address -eq 'https://195.26.247.55').identity.key -ne 'mals-key'){throw 'Existing Mals identity changed'}
$before=[IO.File]::ReadAllText($settingsPath)
$config.Invoke($null,[object[]]@($directory,'Fixture'))|Out-Null
if([IO.File]::ReadAllText($settingsPath) -cne $before){throw 'PERSEUS removal not idempotent'}
Write-Output 'PASS: PERSEUS removed, Mals retained once with its own identity, selected host migrated, and repeat migration unchanged.'
if($Live) {
 $fetch=$type.GetMethod('FetchBattleCatCount',$flags)
 $online=$type.GetMethod('FetchBattleCatOnline',$flags)
 foreach($pair in @(@{url='BattleCatStatusUrl';pin='OfficialStatusPin'},@{url='MalsStatusUrl';pin='MalsStatusPin'})) {
  $url=$type.GetField($pair.url,$flags).GetRawConstantValue();$trusted=$type.GetField($pair.pin,$flags).GetRawConstantValue()
  $onlineTask=$online.Invoke($null,[object[]]@([string]$url,[string]$trusted));if(!$onlineTask.GetAwaiter().GetResult()){throw ('Pinned server unavailable: '+$url)}
  $task=$fetch.Invoke($null,[object[]]@([string]$url,[string]$trusted));$value=$task.GetAwaiter().GetResult()
  if($null -eq $value){Write-Output ($url+' verified online; player count not supplied')}else{Write-Output ($url+' verified players: '+$value)}
 }
 Add-Type -AssemblyName System.Windows.Forms
 $instanceFlags=[Reflection.BindingFlags]'Instance,NonPublic,Public'
 $launcher=$type.GetConstructor($instanceFlags,$null,[type[]]@([bool]),$null).Invoke([object[]]@($false))
 try {
  $catalog=$type.GetField('LauncherCatalog',$flags).GetValue($null)
  $game=$catalog|Where-Object {$_.GetType().GetField('Id').GetValue($_) -eq 'xdefiant'}
  $task=$type.GetMethod('FetchClientServerList',$instanceFlags).Invoke($launcher,[object[]]@($game.PSObject.BaseObject))
  while(!$task.IsCompleted){[Windows.Forms.Application]::DoEvents();Start-Sleep -Milliseconds 20}
  $rows=$task.GetAwaiter().GetResult()
  $mals=@($rows|Where-Object {$_.GetType().GetField('Name').GetValue($_) -eq 'Mals NA Central Server'})
  if($mals.Count -ne 1 -or !$mals[0].GetType().GetField('PlayersUnknown').GetValue($mals[0])){throw 'Mals server row missing or unpublished player count shown as zero'}
  Write-Output 'PASS: Live browser includes Mals NA once and marks its unpublished player count unknown.'
 }finally{$launcher.Dispose()}
}

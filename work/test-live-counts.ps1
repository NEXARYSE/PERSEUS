param([switch]$Live)
$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$type=$assembly.GetType('Launcher',$true)
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$combine=$type.GetMethod('CombineBattleCatCounts',$flags)
$combineArgs=New-Object object[] 1
$combineArgs[0]=[Nullable[long][]]@(40,2)
if($combine.Invoke($null,$combineArgs) -ne 42){throw 'BattleCat and PERSEUS were not added into one total'}
$combineArgs[0]=[Nullable[long][]]@(0,0)
if($combine.Invoke($null,$combineArgs) -ne 0){throw 'Combined genuine zero was lost'}
$combineArgs[0]=[Nullable[long][]]@(40,$null)
if($null -ne $combine.Invoke($null,$combineArgs)){throw 'An unavailable server was silently counted as zero'}
$read=$type.GetMethod('ReadKillzonePlayers',$flags)
foreach($fixture in @(@{json='[]';count=0},@{json='[{"applicationId":23044,"playerCount":5},{"applicationId":23044,"playerCount":3}]';count=8})) {
 if($read.Invoke($null,[object[]]@([string]$fixture.json)) -ne $fixture.count){throw 'Killzone live count parser lost rooms or zero'}
}
foreach($json in @('{}','[{"applicationId":23044,"playerCount":-1}]','[{"applicationId":21784,"playerCount":39}]','[{"applicationId":23044,"playerCount":"39"}]')) {
 $rejected=$false;try{$read.Invoke($null,[object[]]@([string]$json))|Out-Null}catch{$rejected=$true}
 if(!$rejected){throw 'Invalid Killzone count accepted'}
}
$pinMethod=$type.GetMethod('PublicCertificatePin',$flags)
$verify=$type.GetMethod('StatusCertificateMatches',$flags)
$pem=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'battlecat-status-public.pem'))
$raw=[Convert]::FromBase64String(($pem -replace '-----[^-]+-----','' -replace '\s',''))
$pin=$pinMethod.Invoke($null,[object[]]@(,$raw))
if($pin -ne $type.GetField('PerseusStatusPin',$flags).GetRawConstantValue()){throw 'SPKI parser does not match the previously trusted server identity'}
if(!$verify.Invoke($null,[object[]]@($raw,[string]$pin,[DateTime]::UtcNow))){throw 'Trusted current certificate rejected'}
if($verify.Invoke($null,[object[]]@($raw,'sha256//wrong',[DateTime]::UtcNow))){throw 'Wrong certificate pin accepted'}
if($verify.Invoke($null,[object[]]@($raw,[string]$pin,[DateTime]::MaxValue))){throw 'Expired certificate accepted'}
Write-Output 'PASS: Killzone counts, zero, invalid-response rejection, public-key pin, wrong-pin rejection, and certificate validity.'
$installer=$assembly.GetType('BattleCatInstaller',$true)
$config=$installer.GetMethod('ConfigureServer',$flags)
$directory=[string](Join-Path $PSScriptRoot ('test-defaults-'+[Guid]::NewGuid().ToString('N')))
$config.Invoke($null,[object[]]@($directory,'Fixture player')) | Out-Null
$settingsPath=Join-Path $directory 'settings.json'
$settings=Get-Content $settingsPath -Raw | ConvertFrom-Json
$addresses=@($settings.servers | ForEach-Object {$_.address})
if($addresses.Count -ne 2 -or 'https://108.175.1.244' -notin $addresses -or 'https://185.246.152.87' -notin $addresses -or 'https://45.94.31.65' -in $addresses){throw 'New XDefiant setup defaults are incorrect'}
$before=[IO.File]::ReadAllText($settingsPath)
$config.Invoke($null,[object[]]@($directory,'Fixture player')) | Out-Null
if([IO.File]::ReadAllText($settingsPath) -cne $before){throw 'Repeated default setup changed existing settings'}
Write-Output 'PASS: New setups contain PERSEUS OFFICIAL and the new BattleCat address exactly once.'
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
if($Live) {
 $fetch=$type.GetMethod('FetchBattleCatCount',$flags)
 foreach($pair in @(@{url='BattleCatStatusUrl';pin='OfficialStatusPin'},@{url='PerseusStatusUrl';pin='PerseusStatusPin'})) {
  $url=$type.GetField($pair.url,$flags).GetRawConstantValue();$trusted=$type.GetField($pair.pin,$flags).GetRawConstantValue()
  $task=$fetch.Invoke($null,[object[]]@([string]$url,[string]$trusted));$value=$task.GetAwaiter().GetResult()
  if($null -eq $value){throw ('Live pinned count unavailable: '+$url)}
  Write-Output ($url+' verified players: '+$value)
 }
 $json=(Invoke-WebRequest 'https://api.psrewired.com/eu/api/rooms?applicationId=23044' -UseBasicParsing -TimeoutSec 8).Content
 Write-Output ('PS Rewired verified Killzone 3 players: '+$read.Invoke($null,[object[]]@([string]$json)))
}

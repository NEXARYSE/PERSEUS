param([string]$ExistingClient)
$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$type=$assembly.GetType('ModernWarfareReloaded',$true)
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$root=[string](Join-Path $PSScriptRoot ('test-mw2019-'+[guid]::NewGuid().ToString('N')))
$game=[string](Join-Path $root 'game');$client=[string](Join-Path $root 'client')
[IO.Directory]::CreateDirectory($game)|Out-Null
[IO.Directory]::CreateDirectory($client)|Out-Null
if($ExistingClient){Copy-Item -LiteralPath $ExistingClient -Destination (Join-Path $client 'Cod Reloaded.exe')}
$validate=$type.GetMethod('ValidateGame',$flags)
$failed=$false;try{$validate.Invoke($null,[object[]]@($game))}catch{$failed=$true}
if(!$failed){throw 'Incomplete MW2019 accepted'}
[IO.File]::WriteAllText((Join-Path $game 'game_dx12_ship_replay.exe'),'fixture only - not executed')
[IO.File]::WriteAllText((Join-Path $game 'profile.txt'),'existing progress')
[IO.File]::WriteAllLines((Join-Path $client 'config.txt'),@('game_folder=existing-WWII-folder','mw2019_access_code=fixture-only','custom_key=preserve','mw2019_folder=old'))
$prepare=$type.GetMethod('PrepareAt',$flags)
$path=$prepare.Invoke($null,[object[]]@($game,$client))
$validate.Invoke($null,[object[]]@($game))
if((Get-FileHash -LiteralPath $path).Hash -ne $type.GetField('LauncherHash',$flags).GetRawConstantValue()){throw 'Launcher mismatch'}
if([Diagnostics.FileVersionInfo]::GetVersionInfo($path).FileVersion -ne '1.3.1.0'){throw 'MW2019 setup did not deploy CoD Reloaded 1.3.1'}
if($ExistingClient -and @(Get-ChildItem -LiteralPath $client -Filter 'Cod Reloaded.exe.before-perseus-*').Count -ne 1){throw 'Previous client backup missing'}
if((Get-FileHash -LiteralPath (Join-Path $client 'XInput9_1_0.dll')).Hash -ne $type.GetField('RuntimeHash',$flags).GetRawConstantValue()){throw 'Runtime mismatch'}
$config=[IO.File]::ReadAllLines((Join-Path $client 'config.txt'))
foreach($line in @('game_folder=existing-WWII-folder','mw2019_access_code=fixture-only','custom_key=preserve',('mw2019_folder='+$game))){if($config -notcontains $line){throw 'Config field not preserved'}}
if(@($config|Where-Object {$_ -like 'mw2019_folder=*'}).Count -ne 1){throw 'Duplicate MW folder'}
$before=(Get-Item -LiteralPath $path).LastWriteTimeUtc
$prepare.Invoke($null,[object[]]@($game,$client))|Out-Null
if((Get-Item -LiteralPath $path).LastWriteTimeUtc -ne $before){throw 'Existing runtime overwritten'}
if([IO.File]::ReadAllText((Join-Path $game 'profile.txt')) -ne 'existing progress'){throw 'Profile changed'}
$start=$type.GetMethod('StartInfoAt',$flags).Invoke($null,[object[]]@($game,$client))
if($start.Arguments -ne '--mw2019' -or $start.WorkingDirectory -ne $client -or $start.FileName -ne $path){throw 'Production startup route does not select the MW19 screen'}
Write-Output 'PASS: supplied launcher/DLL hashes, MW2019 validation, folder linking, preserved settings/profiles, idempotent deployment. No executable was run.'

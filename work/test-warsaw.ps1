param([string]$PackagePath='C:/Users/tratr/Downloads/Warsaw Revamped_2.0.3820_x64-setup.exe',[switch]$CountsOnly)
$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$type=$assembly.GetType('WarsawRevampedInstaller',$true)
$flags=[Reflection.BindingFlags]'Static,NonPublic,Public'
if(!$CountsOnly) {
$verify=$type.GetMethod('VerifyPackage',$flags)
$verify.Invoke($null,[object[]]@($PackagePath))
$root=Join-Path $PSScriptRoot ('test-warsaw-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($root)|Out-Null
$validate=$type.GetMethod('ValidateGame',$flags)
$failed=$false;try{$validate.Invoke($null,[object[]]@([string]$root))}catch{$failed=$true}
if(!$failed){throw 'Incomplete Battlefield 4 was accepted'}
[IO.Directory]::CreateDirectory((Join-Path $root 'Data'))|Out-Null
[IO.File]::WriteAllText((Join-Path $root 'bf4.exe'),'fixture only - never executed')
[IO.File]::WriteAllText((Join-Path $root 'profile.txt'),'keep progress')
$validate.Invoke($null,[object[]]@([string]$root))
if([IO.File]::ReadAllText((Join-Path $root 'profile.txt')) -ne 'keep progress'){throw 'Profile changed'}
$bad=Join-Path $root 'bad-installer.exe'
Copy-Item -LiteralPath $PackagePath -Destination $bad
$stream=[IO.File]::Open($bad,[IO.FileMode]::Open,[IO.FileAccess]::ReadWrite)
try{$first=$stream.ReadByte();$stream.Position=0;$stream.WriteByte($first -bxor 1)}finally{$stream.Dispose()}
$failed=$false;try{$verify.Invoke($null,[object[]]@([string]$bad))}catch{$failed=$true}
if(!$failed){throw 'Tampered installer accepted'}
$expected=Join-Path $env:LOCALAPPDATA 'Warsaw Revamped/Warsaw Revamped.exe'
if($type.GetProperty('ClientPath',$flags).GetValue($null,$null) -ne $expected){throw 'Incorrect Warsaw launch path'}
Write-Output 'PASS: official package hash, tamper rejection, incomplete game rejection, profile preservation, and per-user client launch path. No fixture executable or installer was run.'
}
$launcher=$assembly.GetType('Launcher',$true)
$read=$launcher.GetMethod('ReadWarsawPlayers',$flags)
foreach($count in @(0,5,100)) {
 $json=@{data=@{serverStatistics=@{onlineServerCount=7;onlinePlayerCount=$count}}}|ConvertTo-Json -Depth 5
 if($read.Invoke($null,[object[]]@([string]$json)) -ne $count){throw 'Warsaw player count includes servers or rejects zero'}
}
foreach($json in @('{"data":null}','{"data":{"serverStatistics":{"onlinePlayerCount":-1}}}','{"errors":[{"message":"unavailable"}],"data":{"serverStatistics":{"onlinePlayerCount":5}}}')) {
 $failed=$false;try{$read.Invoke($null,[object[]]@([string]$json))|Out-Null}catch{$failed=$true}
 if(!$failed){throw 'Invalid Warsaw response accepted'}
}
Write-Output 'PASS: Warsaw count keeps players separate from servers, retains zero, and rejects missing/negative/error responses.'

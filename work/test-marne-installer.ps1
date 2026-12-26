param([string]$PackagePath='D:/MARNE-Setup/Dispatch.exe')
$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$type=$assembly.GetType('MarneInstaller',$true)
$flags=[Reflection.BindingFlags]'NonPublic,Public,Static'
$verify=$type.GetMethod('VerifyPackage',$flags)
$verify.Invoke($null,[object[]]@([string]$PackagePath))
$root=[string](Join-Path $PSScriptRoot ('test-marne-installer-'+[guid]::NewGuid().ToString('N')))
[IO.Directory]::CreateDirectory($root)|Out-Null
$validate=$type.GetMethod('ValidateGame',$flags)
$failed=$false;try{$validate.Invoke($null,[object[]]@([string]$root,"bf1"))}catch{$failed=$true}
if(!$failed){throw 'Incomplete BF1 accepted'}
[IO.Directory]::CreateDirectory((Join-Path $root 'Data'))|Out-Null
[IO.File]::WriteAllText((Join-Path $root 'bf1.exe'),'fixture only - never executed')
[IO.File]::WriteAllText((Join-Path $root 'profile.txt'),'existing progress')
$bootstrap=$type.GetMethod('BootstrapPath',$flags).Invoke($null,[object[]]@([string]$root))
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($bootstrap))|Out-Null
Copy-Item -LiteralPath $PackagePath -Destination $bootstrap
$start=$type.GetMethod('StartInfo',$flags).Invoke($null,[object[]]@([string]$root,"bf1"))
$installed=$type.GetProperty('InstalledClientPath',$flags).GetValue($null,$null)
$expected=if(Test-Path -LiteralPath $installed){$installed}else{$bootstrap}
if($start.FileName -ne $expected -or $start.Arguments -ne '' -or $start.WorkingDirectory -ne [IO.Path]::GetDirectoryName($expected)){throw 'Play does not open the installed DISPATCH client (or initial verified bootstrap) without credentials/undocumented arguments'}
if([IO.File]::ReadAllText((Join-Path $root 'profile.txt')) -ne 'existing progress'){throw 'Profile changed'}
$launcher=$assembly.GetType('Launcher',$true)
if($launcher.GetField('Battlefield1DownloadUrl',$flags).GetRawConstantValue() -ne 'https://www.ea.com/games/battlefield/battlefield-1'){throw 'EA link differs from user request'}
$bad=Join-Path $root 'bad.exe';Copy-Item -LiteralPath $PackagePath -Destination $bad
$stream=[IO.File]::Open($bad,[IO.FileMode]::Open,[IO.FileAccess]::ReadWrite)
try{$first=$stream.ReadByte();$stream.Position=0;$stream.WriteByte($first -bxor 1)}finally{$stream.Dispose()}
$failed=$false;try{$verify.Invoke($null,[object[]]@([string]$bad))}catch{$failed=$true}
if(!$failed){throw 'Tampered DISPATCH accepted'}
Write-Output 'PASS: official bootstrap hash/tamper rejection, incomplete BF1 rejection, preserved profile, installed-client preference and exact Play descriptor, supplied EA link. No fixture executable was run.'
$failed=$false;try{$validate.Invoke($null,[object[]]@([string]$root,"bfv"))}catch{$failed=$true}
if(!$failed){throw 'BF1 folder accepted as BFV'}
[IO.File]::WriteAllText((Join-Path $root 'bfv.exe'),'BFV fixture only - never executed')
$validate.Invoke($null,[object[]]@([string]$root,"bfv"))
$bfvStart=$type.GetMethod('StartInfo',$flags).Invoke($null,[object[]]@([string]$root,"bfv"))
if($bfvStart.FileName -ne $expected -or $bfvStart.Arguments -ne ''){throw 'BFV does not reuse DISPATCH'}
if($launcher.GetField('BattlefieldVDownloadUrl',$flags).GetRawConstantValue() -ne 'https://www.ea.com/games/battlefield/battlefield-5'){throw 'BFV EA link incorrect'}
$source=$launcher.GetField('MarneVCountSource',$flags).GetRawConstantValue()
if($source -ne 'https://api.marne.io/v2/games/bfv/statistics'){throw 'BFV count source is not isolated'}
$live=(Invoke-WebRequest -UseBasicParsing $source).Content
$actual=$launcher.GetMethod('ReadMarnePlayers',$flags).Invoke($null,[object[]]@($live))
Write-Output "PASS: BFV game validation, DISPATCH launch, supplied EA link and live BFV player total: $actual (display adds 1)."
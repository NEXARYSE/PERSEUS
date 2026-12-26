$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$flags=[Reflection.BindingFlags]'Static,NonPublic,Public'
$type=$assembly.GetType('KyberInstaller',$true)
$type.GetMethod('VerifyPackage',$flags).Invoke($null,[object[]]@('D:/KYBER-Setup/kyber-installer-win64.zip'))
$root=Join-Path $PSScriptRoot ('test-kyber-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($root)|Out-Null
$failed=$false;try{$type.GetMethod('ValidateGame',$flags).Invoke($null,[object[]]@([string]$root))}catch{$failed=$true}
if(!$failed){throw 'Incomplete game accepted'}
[IO.Directory]::CreateDirectory((Join-Path $root 'Data'))|Out-Null
[IO.File]::WriteAllText((Join-Path $root 'starwarsbattlefrontii.exe'),'fixture - never executed')
$type.GetMethod('ValidateGame',$flags).Invoke($null,[object[]]@([string]$root))
$launcher=$assembly.GetType('Launcher',$true)
if($launcher.GetField('BattlefrontDownloadUrl',$flags).GetRawConstantValue() -ne 'https://www.ea.com/games/starwars/star-wars-battlefront-2'){throw 'Wrong EA URL'}
$parser=$launcher.GetMethod('ReadKyberDiscordPlayers',$flags)
$count=$parser.Invoke($null,[object[]]@('{"guild":{"id":"305338604316655616"},"approximate_presence_count":42,"approximate_member_count":999}'))
if($count -ne 42){throw 'Online members confused with total members'}
$failed=$false;try{$parser.Invoke($null,[object[]]@('{"guild":{"id":"other"},"approximate_presence_count":42}'))}catch{$failed=$true}
if(!$failed){throw 'Wrong community accepted'}
$live=(Invoke-WebRequest -UseBasicParsing 'https://discord.com/api/v10/invites/kyber?with_counts=true').Content
$value=$parser.Invoke($null,[object[]]@($live))
Write-Output "PASS: official KYBER package, game validation, exact EA URL, Discord identity/count parsing. Discord online: $value. No game or installer executed."
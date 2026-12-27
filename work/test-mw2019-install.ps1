$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.IO.Compression
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$type=$assembly.GetType('ModernWarfareInstaller',$true)
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$root=[string](Join-Path $PSScriptRoot ('test-mw-install-'+[guid]::NewGuid().ToString('N')))
[IO.Directory]::CreateDirectory($root)|Out-Null
$install=$type.GetMethod('Install',$flags)
$startupCancel=[Threading.CancellationTokenSource]::new();$startupCancel.Cancel()
$startupGame=[string](Join-Path $root 'startup-game')
$startupTask=$install.Invoke($null,[object[]]@($startupGame,$null,$startupCancel.Token))
try{$startupTask.GetAwaiter().GetResult();throw 'Expected startup cancellation'}catch{if(!$startupTask.IsCanceled){throw}}
if(!(Test-Path -LiteralPath (Join-Path $startupGame '.perseus-downloads/mw2019/install.lock'))){throw 'Managed install paths failed before cancellation'}
function MakeZip([string]$path,[string[]]$names){
 $zip=[IO.Compression.ZipFile]::Open($path,[IO.Compression.ZipArchiveMode]::Create)
 try{foreach($name in $names){$entry=$zip.CreateEntry($name);$writer=[IO.StreamWriter]::new($entry.Open());try{$writer.Write('fixture content - never executed')}finally{$writer.Dispose()}}}finally{$zip.Dispose()}
}
$zipPath=[string](Join-Path $root 'fixture.zip');$game=[string](Join-Path $root 'game')
[IO.Directory]::CreateDirectory((Join-Path $game 'players'))|Out-Null
[IO.File]::WriteAllText((Join-Path $game 'players/progress.txt'),'existing progress')
MakeZip $zipPath @('package/game_dx12_ship_replay.exe','package/Data/game.dat','package/players/progress.txt')
$extract=$type.GetMethod('Extract',$flags)
$extract.Invoke($null,[object[]]@($game,$zipPath,$null,[Threading.CancellationToken]::None,[long]0))
if(!(Test-Path -LiteralPath (Join-Path $game 'game_dx12_ship_replay.exe'))){throw 'Nested game root was not normalized'}
if([IO.File]::ReadAllText((Join-Path $game 'players/progress.txt')) -ne 'existing progress'){throw 'Existing progress overwritten'}
$bad=[string](Join-Path $root 'bad.zip');$badGame=[string](Join-Path $root 'bad-game')
[IO.Directory]::CreateDirectory($badGame)|Out-Null
MakeZip $bad @('package/game_dx12_ship_replay.exe','package/../../escaped.txt')
$failed=$false;try{$extract.Invoke($null,[object[]]@($badGame,$bad,$null,[Threading.CancellationToken]::None,[long]0))}catch{$failed=$true}
if(!$failed -or (Test-Path -LiteralPath (Join-Path $badGame 'game_dx12_ship_replay.exe'))){throw 'Unsafe ZIP was not rejected before extraction'}
$reserved=[string](Join-Path $root 'reserved.zip')
MakeZip $reserved @('package/game_dx12_ship_replay.exe','package/.perseus-downloads/payload.txt')
$failed=$false;try{$extract.Invoke($null,[object[]]@($badGame,$reserved,$null,[Threading.CancellationToken]::None,[long]0))}catch{$failed=$true}
if(!$failed -or (Test-Path -LiteralPath (Join-Path $badGame 'game_dx12_ship_replay.exe'))){throw 'Archive could overwrite managed installer paths'}
$cancel=[Threading.CancellationTokenSource]::new();$cancel.Cancel()
$failed=$false;try{$extract.Invoke($null,[object[]]@($badGame,$zipPath,$null,$cancel.Token,[long]0))}catch{$failed=$true}
if(!$failed){throw 'Cancellation ignored'}
$request=[Net.HttpWebRequest]::Create($type.GetField('ArchiveUrl',$flags).GetRawConstantValue());$request.Method='GET';$request.Timeout=10000;$request.AddRange(0,3)
$response=$request.GetResponse()
try{if([int]$response.StatusCode -ne 206 -or $response.ContentLength -ne 4){throw 'Mirror does not support bounded resume reads'};$buffer=New-Object byte[] 4;$input=$response.GetResponseStream();$n=$input.Read($buffer,0,4);if($n -ne 4 -or $buffer[0] -ne 80 -or $buffer[1] -ne 75){throw 'Mirror response is not a ZIP'}}finally{$response.Dispose()}
Write-Output 'PASS: nested ZIP extraction, saved-progress preservation, traversal rejection before writes, cancellation, and live 4-byte mirror range request. Full game download was not started.'

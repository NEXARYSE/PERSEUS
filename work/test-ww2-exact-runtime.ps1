param([string]$ReferenceRoot='D:/World War II')
$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PWD 'work/PERSEUS.exe'))
$type=$assembly.GetType('Launcher')
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$start=$type.GetMethod('WorldWarIIRuntimeStartInfo',$flags)
function Assert($condition,$message){if(!$condition){throw $message}}
$root=Join-Path $env:TEMP ('perseus-exact-wwii-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($root)|Out-Null
$manifest=Get-Content work/game-assets/s2x.client.json -Raw|ConvertFrom-Json
$rows=@($manifest|Where-Object {$_ -is [array]})
Assert ($rows.Count -eq 39) 'Unexpected exact runtime package file count'
foreach($row in $rows) {
    $relative=[string]$row[0]
    $source=if($relative -eq 's2x.exe'){Join-Path $ReferenceRoot $relative}else{Join-Path $ReferenceRoot ('.perseus-clients/s2x/'+$relative)}
    Assert (Test-Path $source) ('Reference file missing: '+$relative)
    Assert ((Get-Item $source).Length -eq $row[1] -and (Get-FileHash $source -Algorithm SHA1).Hash -eq $row[2]) ('Source differs from exact upstream manifest: '+$relative)
    $destination=if($relative -eq 's2x.exe'){Join-Path $root $relative}else{Join-Path $root ('.perseus-clients/s2x/'+$relative)}
    [IO.Directory]::CreateDirectory((Split-Path $destination))|Out-Null
    Copy-Item -LiteralPath $source -Destination $destination
}
# Run the real client installer against already verified isolated files. It must
# not rewrite the provider's unlocks.lua with our former custom policy.
$installer=$assembly.GetType('BlackOpsIIInstaller')
$task=$installer.GetMethod('Install').Invoke($null,[object[]]@([string]$root,[string]'ww2',[string[]]@('s2x'),[string[]]@(),$null,[Threading.CancellationToken]::None,$true))
$null=$task.GetAwaiter().GetResult()
foreach($row in $rows) {
    $relative=[string]$row[0]
    $path=if($relative -eq 's2x.exe'){Join-Path $root $relative}else{Join-Path $root ('.perseus-clients/s2x/'+$relative)}
    Assert ((Get-Item $path).Length -eq $row[1] -and (Get-FileHash $path -Algorithm SHA1).Hash -eq $row[2]) ('Installer changed exact runtime payload: '+$relative)
}
$target=Join-Path $root 'deployed'
$extra=Join-Path $root '.perseus-clients/s2x/profiles/do-not-deploy.txt'
[IO.Directory]::CreateDirectory((Split-Path $extra))|Out-Null
[IO.File]::WriteAllText($extra,'unrelated extra')
$installer.GetMethod('DeployExactWorldWarIIClient',[Reflection.BindingFlags]'Static,NonPublic').Invoke($null,[object[]]@([string]$root,[string]$target))|Out-Null
Assert (!(Test-Path (Join-Path $target 'profiles/do-not-deploy.txt'))) 'Deployment copied files outside the exact provider manifest'
foreach($row in $rows|Where-Object {$_[0] -ne 's2x.exe'}) {
    Assert ((Get-FileHash (Join-Path $target $row[0]) -Algorithm SHA1).Hash -eq $row[2]) ('Deployed runtime changed: '+$row[0])
}
$sourceRules=Join-Path $env:TEMP 'perseus-ww2-upstream-v1.0.26/NexaverseRules.lua'
Assert ((Get-FileHash $sourceRules).Hash -eq (Get-FileHash work/game-assets/ww2-nexaverse-rules.lua).Hash) 'Rules template is not byte-identical to upstream 1.0.26'
foreach($mode in 0,1,2) {
    $info=$start.Invoke($null,[object[]]@([string]$root,[int]$mode))
    Assert ($info.FileName -eq (Join-Path $root 's2x.exe') -and $info.WorkingDirectory -eq $root) 'Play targets a launcher instead of the native runtime'
    Assert (!$info.Arguments.Contains('-profile') -and $info.Arguments.Contains(@('-singleplayer','-multiplayer','-zombies +zombiesMode 1')[$mode])) 'Runtime launch overrides the saved profile or drops the selected game mode'
    Assert ($info.Arguments.Contains('cg_unlockall_items 1') -and $info.Arguments.Contains('cg_unlockall_loot 1')) 'WWII Unlock All was not restored'
    Assert ($info.Arguments.Contains('master_server_enable 1')) 'WWII community discovery was not enabled'
}
$probeRoot=Join-Path $root 'launch-probe'
[IO.Directory]::CreateDirectory($probeRoot)|Out-Null
$probeSource=Join-Path $probeRoot 'probe.cs'
[IO.File]::WriteAllText($probeSource,@'
using System;
using System.IO;
class Probe {
 static void Main(string[] args) {
  File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"runtime-started.txt"),String.Join("\n",args));
 }
}
'@)
& C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /nologo /target:winexe ('/out:'+(Join-Path $probeRoot 's2x.exe')) $probeSource
Assert ($LASTEXITCODE -eq 0) 'Runtime launch probe compilation failed'
$probeStart=$start.Invoke($null,[object[]]@([string]$probeRoot,[int]1))
$process=[Diagnostics.Process]::Start($probeStart)
Assert ($process.WaitForExit(5000) -and $process.ExitCode -eq 0) 'Direct runtime launch probe did not complete'
$process.Dispose()
$arguments=Get-Content (Join-Path $probeRoot 'runtime-started.txt') -Raw
Assert ($arguments.Contains('-multiplayer') -and !$arguments.Contains('-profile')) 'Direct launch dropped its mode or forced a different profile'
$catalog=$type.GetField('LauncherCatalog',$flags).GetValue($null)
$game=@($catalog|Where-Object {$_.GetType().GetField('Id').GetValue($_) -eq 'ww2'})[0]
Assert ($game.GetType().GetProperty('DirectDownload').GetValue($game,$null)) 'WWII installer still delegates to a second launcher'
Assert (@($game.GetType().GetField('ClientModes').GetValue($game)|Where-Object {$_ -ne 's2x.exe'}).Count -eq 0) 'A WWII mode still targets the external launcher'
Write-Output 'PASS: all 39 exact upstream runtime files, real client-install/deploy byte preservation, unchanged rules template, SP/MP/Zombies direct-runtime targets and arguments, actual isolated launch probe, in-PERSEUS installation restored; native game not executed'
Write-Output ('Fixtures: '+$root)

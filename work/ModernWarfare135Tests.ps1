param([string]$Reference,[string]$PreviousContent,[string]$LegacyClient)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$assembly=[Reflection.Assembly]::LoadFile((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$type=$assembly.GetType('ModernWarfareReloaded');$flags=[Reflection.BindingFlags]'Static,Public,NonPublic'
$evidence=Join-Path $env:TEMP ('perseus-mw19-135-tests-'+[guid]::NewGuid().ToString('N'));New-Item -ItemType Directory -Path $evidence|Out-Null
$checks=[Collections.Generic.List[string]]::new()
function Check($ok,$name){if(!$ok){throw "FAILED: $name"};$checks.Add($name)}
function Call($name,[object[]]$values){$args=[object[]]::new($values.Length);for($i=0;$i -lt $values.Length;$i++){if($null -ne $values[$i]){$args[$i]=$values[$i].PSObject.BaseObject}};$type.GetMethod($name,$flags).Invoke($null,$args)}
function Hash($path){(Get-FileHash -LiteralPath $path).Hash}
$expected=$type.GetField('LauncherHash',$flags).GetRawConstantValue();$runtime=$type.GetField('RuntimeHash',$flags).GetRawConstantValue()
Check ($type.GetField('LauncherVersion',$flags).GetRawConstantValue() -eq '1.3.5.0') 'The integration targets CoD Reloaded 1.3.5'
Check ((Hash (Join-Path $PSScriptRoot 'game-assets/mw2019.CodReloaded.exe')) -eq $expected) 'The packaged startup-adjusted launcher matches its pin'
Check ((Hash (Join-Path $PSScriptRoot 'game-assets/mw2019.XInput9_1_0.dll')) -eq $runtime) 'The untouched upstream runtime matches its pin'
if($Reference){Check ((Hash (Join-Path $Reference 'Cod.Reloaded.exe')) -eq $type.GetField('OriginalLauncherHash',$flags).GetRawConstantValue()) 'The original upstream launcher matches the reviewed manifest'}
$game=Join-Path $evidence 'game';New-Item -ItemType Directory -Path $game|Out-Null;[IO.File]::WriteAllText((Join-Path $game 'game_dx12_ship_replay.exe'),'inert game fixture, never executed')
$gameHash=Hash (Join-Path $game 'game_dx12_ship_replay.exe')
foreach($scenario in @('fresh','upstream135','previousBundle','installed132')){
    if($scenario -eq 'upstream135' -and !$Reference){continue};if($scenario -eq 'previousBundle' -and !$PreviousContent){continue}
    if($scenario -eq 'installed132' -and !$LegacyClient){continue}
    $root=Join-Path $evidence $scenario;New-Item -ItemType Directory -Path $root|Out-Null
    if($scenario -eq 'upstream135'){Copy-Item -LiteralPath (Join-Path $Reference 'Cod.Reloaded.exe') -Destination (Join-Path $root 'Cod Reloaded.exe')}
    if($scenario -eq 'installed132'){
        foreach($name in @('Cod Reloaded.exe','XInput9_1_0.dll')){Copy-Item -LiteralPath (Join-Path $LegacyClient $name) -Destination $root}
    }
    if($scenario -eq 'previousBundle'){
        $zip=[IO.Compression.ZipFile]::OpenRead($PreviousContent)
        try{foreach($pair in @(@('mw2019.CodReloaded.exe','Cod Reloaded.exe'),@('mw2019.XInput9_1_0.dll','XInput9_1_0.dll'))){[IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry($pair[0]),(Join-Path $root $pair[1]),$true)}}finally{$zip.Dispose()}
    }
    $config=Join-Path $root 'config.txt';[IO.File]::WriteAllText($config,"player_name=FixturePlayer`r`naccess_key=fixture-only`r`nmw2019_folder=old-folder`r`n")
    [IO.File]::WriteAllText((Join-Path $root 'profile-marker.txt'),'saved profile fixture')
    $old=@{};foreach($name in @('Cod Reloaded.exe','XInput9_1_0.dll')){if(Test-Path (Join-Path $root $name)){$old[$name]=Hash (Join-Path $root $name)}}
    $start=Call StartInfoAt @($game,$root)
    Check ((Hash $start.FileName) -eq $expected -and (Hash (Join-Path $root 'XInput9_1_0.dll')) -eq $runtime) "$scenario installs the verified 1.3.5 launcher/runtime pair"
    Check ($start.Arguments -eq '--mw2019' -and $start.WorkingDirectory -eq $root) "$scenario uses the Modern Warfare startup argument and client working directory"
    $text=[IO.File]::ReadAllText($config)
    Check ($text.Contains('player_name=FixturePlayer') -and $text.Contains('access_key=fixture-only') -and $text.Contains('mw2019_folder='+$game)) "$scenario preserves configuration while linking the intended game"
    Check ([IO.File]::ReadAllText((Join-Path $root 'profile-marker.txt')) -eq 'saved profile fixture') "$scenario preserves profiles"
    foreach($name in $old.Keys){$backups=@(Get-ChildItem $root -Filter ($name+'.before-perseus-*'));Check ($backups.Count -eq 1 -and (Hash $backups[0].FullName) -eq $old[$name]) "$scenario retains the original $name backup"}
    $count=@(Get-ChildItem $root -Filter '*.before-perseus-*').Count;Call PrepareAt @($game,$root)|Out-Null
    Check (@(Get-ChildItem $root -Filter '*.before-perseus-*').Count -eq $count) "$scenario repeat preparation is idempotent"
}
$future=Join-Path $evidence future;New-Item -ItemType Directory -Path $future|Out-Null
$source=Join-Path $future fixture.cs;[IO.File]::WriteAllText($source,'using System.Reflection;[assembly:AssemblyFileVersion("9.0.0.0")]class Fixture {static void Main(){}}')
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /target:winexe ('/out:'+(Join-Path $future 'Cod Reloaded.exe')) $source
if($LASTEXITCODE){throw 'Fixture compilation failed'}
[IO.File]::WriteAllText((Join-Path $future 'XInput9_1_0.dll'),'future runtime fixture, never executed')
$futureExe=Hash (Join-Path $future 'Cod Reloaded.exe');$futureDll=Hash (Join-Path $future 'XInput9_1_0.dll');Call PrepareAt @($game,$future)|Out-Null
Check ((Hash (Join-Path $future 'Cod Reloaded.exe')) -eq $futureExe -and (Hash (Join-Path $future 'XInput9_1_0.dll')) -eq $futureDll) 'An unknown newer client and its runtime are preserved together'
$bad=$false;try{Call StartInfoAt @((Join-Path $evidence 'not-a-game'),(Join-Path $evidence 'invalid'))|Out-Null}catch{$bad=$true};Check $bad 'An invalid game folder prevents launch preparation'
Check ((Hash (Join-Path $game 'game_dx12_ship_replay.exe')) -eq $gameHash) 'The game executable is never changed or run'
Check ((Hash (Join-Path $PSScriptRoot 'game-assets/Cod.Reloaded.exe')) -eq '57A0148258ED77165F86E0215EC05404230FE01804EC195EAC32E6371F169578') 'The separate WWII launcher is unchanged'
$checks|Set-Content (Join-Path $evidence 'passed.txt');Write-Output ('Passed: '+$checks.Count);Write-Output ('Evidence: '+$evidence)

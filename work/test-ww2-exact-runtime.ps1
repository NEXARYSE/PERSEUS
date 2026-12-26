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
Assert ((Get-FileHash work/game-assets/ww2-nexaverse-rules.lua).Hash -eq '0400FA4BAABEFCD3F038798AE54BAD903A7A5043092736D63CE1930C74364F58') 'Rules template differs from inspected upstream 1.0.26'
$launcherRoot=Join-Path $root '.perseus-clients/cod-reloaded'
[IO.Directory]::CreateDirectory($launcherRoot)|Out-Null
$config=Join-Path $launcherRoot 'config.txt'
[IO.File]::WriteAllText($config,"gate_url=https://example.test`ncustom=preserve`ngame_folder=C:\old`ngame_folder=C:\duplicate`n")
$profile=Join-Path $root 'profiles/profile.txt'
[IO.Directory]::CreateDirectory((Split-Path $profile))|Out-Null
[IO.File]::WriteAllText($profile,'existing-named-profile')
foreach($mode in 0,1,2) {
    $info=$start.Invoke($null,[object[]]@([string]$root,[int]$mode))
    Assert ($info.FileName -eq (Join-Path $launcherRoot 'Cod.Reloaded.exe') -and $info.WorkingDirectory -eq $launcherRoot) 'Play does not target Cod Reloaded'
    Assert ([string]::IsNullOrEmpty($info.Arguments)) 'Unsupported profile/mode arguments were passed to Cod Reloaded'
    Assert ((Get-FileHash $info.FileName).Hash -eq '57A0148258ED77165F86E0215EC05404230FE01804EC195EAC32E6371F169578') 'Supplied launcher/profile patch differs'
}
$text=Get-Content $config -Raw
Assert ($text.Contains('game_folder='+$root) -and @($text -split "`n"|Where-Object {$_ -like 'game_folder=*'}).Count -eq 1) 'WWII folder was not linked unambiguously'
Assert ($text.Contains('gate_url=https://example.test') -and $text.Contains('custom=preserve')) 'Existing launcher options were reset'
Assert ((Get-Content $profile -Raw) -eq 'existing-named-profile') 'Profile selector was changed'
Assert (@(Get-ChildItem $launcherRoot -Filter 'config.txt.before-perseus-*').Count -eq 1) 'Settings backup/idempotence failed'
$external=[Reflection.Assembly]::LoadFile($info.FileName)
$argsMethod=$external.GetTypes()|ForEach-Object {$_.GetMethod('BuildClientArgs',$flags)}|Where-Object {$_}|Select-Object -First 1
$nativeArgs=$argsMethod.Invoke($null,[object[]]@([string]$root,[string]'203.0.113.1:27015'))
Assert (!$nativeArgs.Contains('-profile') -and $nativeArgs.Contains('+connect 203.0.113.1:27015')) 'Profile override remains or joining was broken'
$source=[IO.File]::ReadAllBytes('C:/Users/tratr/Downloads/Cod.Reloaded.exe')
$embedded=[IO.File]::ReadAllBytes($info.FileName)
$old=[Text.Encoding]::Unicode.GetBytes('-profile default')
$new=[Text.Encoding]::Unicode.GetBytes((' '*('-profile default'.Length)))
$offset=-1
for($i=0;$i -le $source.Length-$old.Length;$i++) {
    if($source[$i] -eq $old[0]) {
        $same=$true
        for($j=1;$j -lt $old.Length;$j++){if($source[$i+$j] -ne $old[$j]){$same=$false;break}}
        if($same){Assert ($offset -eq -1) 'Multiple profile arguments';$offset=$i}
    }
}
Assert ($offset -ge 0) 'Supplied launcher profile argument not found'
[Array]::Copy($new,0,$source,$offset,$new.Length)
Assert ([Convert]::ToBase64String($source) -eq [Convert]::ToBase64String($embedded)) 'Other supplied launcher bytes were modified'
Write-Output 'PASS: 39 native package files/install/deploy preserved; exact supplied Cod Reloaded plus approved profile-only patch; linked folder, settings backup/idempotence, all launch descriptors, join arguments and profile preservation. Native game/launcher UI not executed by this test.'
Write-Output ('Fixtures: '+$root)

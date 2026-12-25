param([Parameter(Mandatory=$true)][string]$OriginalClientPath)
$ErrorActionPreference='Stop'
function Assert($value,$message) {if(!$value){throw $message}}
$originalHash='940E70C7DE65C04DFEFD844D4F626A3321DD2F48F962315C1FE60B8FC493FDB8'
Assert ((Get-FileHash $OriginalClientPath -Algorithm SHA256).Hash -eq $originalHash) 'Expected the original supported provider client'
$original=[IO.File]::ReadAllBytes((Resolve-Path $OriginalClientPath))
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PWD 'work/PERSEUS.exe'))
$type=$assembly.GetType('BlackOpsIIInstaller')
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$restore=$type.GetMethod('RestoreHorizonClientSettings',$flags)
Assert ($null -ne $restore) 'Restore helper missing'
Assert ($null -ne $type.GetMethod('ApplyHorizonClientSettings',$flags)) 'Current unlock-only restriction helper missing'
Assert ($assembly.GetManifestResourceNames() -contains 'hmw-no-unlockall.lua') 'Current unlock-only restriction resource missing'
$root=Join-Path $env:TEMP ('perseus-hmw-restore-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($root)|Out-Null
$releases=@(
 @{Version='1.0.23';Commit='56416eb';Hash='C38409F82F073437CDA4EE4210B717DF8335154F829E07AFDF0C14E90F9B42D9'},
 @{Version='1.0.24';Commit='c7ad68d';Hash='5F76FA17C69E3112151123FE2816F69D7536D738F44ECE0E5D3955AB9F3D20E3'},
 @{Version='1.0.25';Commit='4de1b15';Hash='6D2D093E324FD07E784D15571DC7D3B5B4FC34993EB1CB308FE34FE3499B969A'}
)
foreach($release in $releases) {
    # Recreate the exact prior released client and verify its known artifact hash.
    $lines=@(git show ($release.Commit+':work/game-assets/hmw-no-unlockall.lua'))
    if($LASTEXITCODE -ne 0){throw 'Cannot read released policy fixture'}
    $lua=($lines -join "`n").TrimEnd("`r","`n")+"`n"
    $policy=[Text.Encoding]::ASCII.GetBytes($lua)
    $bytes=[byte[]]$original.Clone()
    for($index=0;$index -lt 1603;$index++) {$bytes[11382996+$index]=32}
    [Array]::Copy($policy,0,$bytes,11382996,$policy.Length)
    $folder=Join-Path $root $release.Version
    [IO.Directory]::CreateDirectory($folder)|Out-Null
    $target=Join-Path $folder 'hmw-mod.exe'
    [IO.File]::WriteAllBytes($target,$bytes)
    Assert ((Get-FileHash $target -Algorithm SHA256).Hash -eq $release.Hash) 'Prior release fixture mismatch'
    $backup=$target+'.perseus-unlocks-original'
    [IO.File]::WriteAllBytes($backup,$original)
    $profile=Join-Path $folder 'players2'
    [IO.Directory]::CreateDirectory($profile)|Out-Null
    $save=Join-Path $profile 'progress.json'
    [IO.File]::WriteAllText($save,'{"experience":123456,"prestige":2}')
    $restore.Invoke($null,[object[]]@([string]$folder))|Out-Null
    Assert ((Get-FileHash $target -Algorithm SHA256).Hash -eq $originalHash) 'Original client not restored'
    Assert ((Get-FileHash $backup -Algorithm SHA256).Hash -eq $originalHash) 'Original backup changed'
    Assert ((Get-Content $save -Raw) -ceq '{"experience":123456,"prestige":2}') 'Progression fixture changed'
    $restore.Invoke($null,[object[]]@([string]$folder))|Out-Null
    Assert ((Get-FileHash $target -Algorithm SHA256).Hash -eq $originalHash) 'Repeat launch changed stock client'
    $text=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($target))
    Assert ($text.Contains('playerstats:setunlockall(value)') -and $text.Contains('prestigeeditbutton(menu, function(value)')) 'Original Unlock All/Stats menu content missing'
    foreach($case in @('missing-backup','invalid-backup')) {
        $bad=Join-Path $folder $case
        [IO.Directory]::CreateDirectory($bad)|Out-Null
        $badTarget=Join-Path $bad 'hmw-mod.exe'
        [IO.File]::WriteAllBytes($badTarget,$bytes)
        if($case -eq 'invalid-backup') {[IO.File]::WriteAllText($badTarget+'.perseus-unlocks-original','not an original client')}
        $refused=$false
        try {$restore.Invoke($null,[object[]]@([string]$bad))|Out-Null} catch {$refused=$true}
        Assert $refused 'Unverified restore source was accepted'
        Assert ((Get-FileHash $badTarget -Algorithm SHA256).Hash -eq $release.Hash) 'Failed restore changed managed client'
    }
    Write-Output ('PASS: restore '+$release.Version+', exact stock controls, repeat launch, profile/backup preservation, missing/corrupt backup rejection')
}
$other=Join-Path $root 'unrelated-version'
[IO.Directory]::CreateDirectory($other)|Out-Null
$otherFile=Join-Path $other 'hmw-mod.exe'
[IO.File]::WriteAllText($otherFile,'unrelated upstream version')
$restore.Invoke($null,[object[]]@([string]$other))|Out-Null
Assert ((Get-Content $otherFile -Raw) -ceq 'unrelated upstream version') 'Unrelated client was changed'
Assert (!(Test-Path ($otherFile+'.perseus-unlocks-original'))) 'Unrelated client received a managed backup'
$fresh=Join-Path $root 'fresh-stock-install'
[IO.Directory]::CreateDirectory($fresh)|Out-Null
$freshFile=Join-Path $fresh 'hmw-mod.exe'
[IO.File]::WriteAllBytes($freshFile,$original)
$restore.Invoke($null,[object[]]@([string]$fresh))|Out-Null
Assert ((Get-FileHash $freshFile -Algorithm SHA256).Hash -eq $originalHash) 'Fresh stock installation changed'
Assert (!(Test-Path ($freshFile+'.perseus-unlocks-original'))) 'Fresh stock client required a managed backup'
Write-Output 'PASS: fresh stock installation needs no migration or backup'
Write-Output 'PASS: restoration leaves unrelated clients untouched; current unlock-only policy tested separately'
Write-Output ('Fixtures: '+$root)

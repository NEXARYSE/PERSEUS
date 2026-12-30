param([string]$Assembly=(Join-Path $PSScriptRoot 'PERSEUS.exe'),[string]$Client=(Join-Path $PSScriptRoot 'game-assets/MWIII.Lumen.2.0.1.rar'))
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$loaded=[Reflection.Assembly]::LoadFrom($Assembly)
$type=$loaded.GetType('MwiiiArchives',$true)
$flags=[Reflection.BindingFlags]'Static,NonPublic,Public'
$relative=$type.GetMethod('Relative',$flags)
$inventory=$type.GetMethod('Inventory',$flags)
$commit=$type.GetMethod('Commit',$flags)
$find=$type.GetMethod('FindGameRoot',$flags)
$token=[Threading.CancellationToken]::None
$script:checks=0
function Check($condition,$message) {if(-not $condition){throw $message};$script:checks++;Write-Output "PASS: $message"}
function Reject($method,$arguments) {try {$method.Invoke($null,$arguments)|Out-Null;return $false}catch{return $true}}
$root=Join-Path ([IO.Path]::GetTempPath()) ('perseus-mwiii-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $root|Out-Null
try {
    foreach($unsafe in @('../escape','C:/escape','/absolute','zone/../escape','zone//bad','zone/file:stream','zone/NUL.txt','zone/COM1','zone/trailing.','.perseus-backups/file')) {
        Check (Reject $relative @([string]$unsafe)) "Reject unsafe archive path $unsafe"
    }
    Check ($relative.Invoke($null,@('jupiter\Assets\Scripts\example.gscc')) -eq 'jupiter/Assets/Scripts/example.gscc') 'Normal Windows archive paths normalize safely'
    $entries=$inventory.Invoke($null,@([string]$Client,$token))
    Check ($entries -contains '_StartGame_Rel.bat' -and $entries -contains 'XInput9_1_0.dll') 'Actual 2.0.1 RAR inventory is readable through Windows tar'
    Check ((Get-FileHash -LiteralPath $Client -Algorithm SHA256).Hash -eq $type.GetField('ClientSha256',$flags).GetRawConstantValue()) 'Bundled 2.0.1 archive is byte-identical to the supplied original'
    $badZip=Join-Path $root 'unsafe.zip'
    $zip=[IO.Compression.ZipFile]::Open($badZip,[IO.Compression.ZipArchiveMode]::Create)
    try {$zip.CreateEntry('../escape.txt')|Out-Null}finally{$zip.Dispose()}
    Check (Reject $inventory @([string]$badZip,$token)) 'Hostile archive inventory is rejected before extraction'
    $stage=Join-Path $root 'client'
    New-Item -ItemType Directory -Path $stage|Out-Null
    & "$env:WINDIR/System32/tar.exe" -xf $Client -C $stage --no-same-owner --no-same-permissions
    Check ($LASTEXITCODE -eq 0 -and (Test-Path -LiteralPath (Join-Path $stage '_StartGame_Rel.bat'))) 'Actual client RAR extracts successfully into an isolated test folder'
    $target=Join-Path $root 'game';$backup=Join-Path $root 'backup'
    New-Item -ItemType Directory -Path $target|Out-Null
    [IO.File]::WriteAllText((Join-Path $target 'README.txt'),'Original game file')
    [IO.File]::WriteAllText((Join-Path $target 'preserve-profile.txt'),'Existing profile')
    $commit.Invoke($null,@([string]$stage,[string]$target,[string]$backup,$token))|Out-Null
    Check ((Get-Content -LiteralPath (Join-Path $backup 'README.txt') -Raw) -eq 'Original game file') 'Replaced existing files are preserved in backup'
    Check ((Get-Content -LiteralPath (Join-Path $target 'preserve-profile.txt') -Raw) -eq 'Existing profile') 'Unrelated existing files remain untouched'
    Check ((Test-Path -LiteralPath (Join-Path $target '_StartGame_Rel.bat')) -and (Test-Path -LiteralPath (Join-Path $target 'jupiter/Assets'))) 'Client files land directly in the selected game root'
    $testGame=Join-Path $root 'wrapped/download/game'
    New-Item -ItemType Directory -Path (Join-Path $testGame 'zone'),(Join-Path $testGame 'main') -Force|Out-Null
    [IO.File]::WriteAllText((Join-Path $testGame 'cod23-cod.exe'),'inert root-detection fixture; never executed')
    Check ($find.Invoke($null,@([string](Join-Path $root 'wrapped'))) -eq $testGame) 'Game root is discovered beneath an archive wrapper folder'
    $second=Join-Path $root 'wrapped/second';New-Item -ItemType Directory -Path $second|Out-Null
    [IO.File]::WriteAllText((Join-Path $second 'cod23-cod.exe'),'inert fixture')
    Check (Reject $find @([string](Join-Path $root 'wrapped'))) 'Ambiguous game roots are rejected'
    $cts=New-Object Threading.CancellationTokenSource;$cts.Cancel()
    try {Check (Reject $inventory @([string]$Client,$cts.Token)) 'Cancelled work stops before extraction'}finally{$cts.Dispose()}
    Write-Output "$script:checks archive checks passed. No installed game files were modified and no client or script was launched."
} finally {
    $resolved=[IO.Path]::GetFullPath($root)
    $tempPrefix=[IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\')+'\'
    if(-not $resolved.StartsWith($tempPrefix,[StringComparison]::OrdinalIgnoreCase) -or -not ([IO.Path]::GetFileName($resolved)).StartsWith('perseus-mwiii-')) {throw 'Unsafe test cleanup path'}
    Remove-Item -LiteralPath $resolved -Recurse -Force
}

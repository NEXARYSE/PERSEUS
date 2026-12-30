param([string]$Assembly=(Join-Path $PSScriptRoot 'PERSEUS.exe'),[string]$ExistingFolder)
$ErrorActionPreference='Stop'
$loaded=[Reflection.Assembly]::LoadFrom($Assembly)
$type=$loaded.GetType('MwiiiClient',$true)
$flags=[Reflection.BindingFlags]'Static,NonPublic,Public'
function Call($name,[object[]]$arguments){$raw=New-Object object[] $arguments.Length;for($i=0;$i -lt $arguments.Length;$i++){if($null -ne $arguments[$i]){$raw[$i]=$arguments[$i].PSObject.BaseObject}};$type.GetMethod($name,$flags).Invoke($null,$raw)}
$script:checks=0
function Check($value,$message){if(-not $value){throw $message};$script:checks++;Write-Output "PASS: $message"}
function Rejected($folder){try {Call StartInfo @([string]$folder)|Out-Null;return $false}catch{return $true}}
$root=Join-Path ([IO.Path]::GetTempPath()) ('perseus-mwiii-play-'+[guid]::NewGuid().ToString('N'))
$fixture=Join-Path $root 'MWIII folder with spaces'
New-Item -ItemType Directory -Path $fixture -Force|Out-Null
try {
    Check (-not (Call Ready @([string]$fixture))) 'An empty folder is not marked playable'
    Check (Rejected $fixture) 'An incomplete installation cannot produce launch instructions'
    foreach($name in $type.GetField('RequiredFiles',$flags).GetValue($null)){[IO.File]::WriteAllText((Join-Path $fixture $name),'inert launch fixture; never executed')}
    foreach($name in @('main','zone','jupiter')){New-Item -ItemType Directory -Path (Join-Path $fixture $name)|Out-Null}
    Check (Call Ready @([string]$fixture)) 'Complete linked files are recognized without an install receipt'
    $start=Call StartInfo @([string]$fixture)
    Check ($start.FileName -eq (Join-Path $fixture '_StartGame_Rel.bat')) 'Launch targets the installed Lumen script'
    Check ($start.WorkingDirectory -eq $fixture) 'Launch uses the game root as its working directory'
    Check ($start.UseShellExecute -and -not $start.Arguments -and $start.WindowStyle -eq 'Normal') 'Launch delegates normally without extra arguments or elevation overrides'
    [IO.File]::WriteAllText((Join-Path $fixture '.perseus-mwiii-installing'),'incomplete')
    Check (-not (Call Ready @([string]$fixture)) -and (Rejected $fixture)) 'An interrupted installation blocks Play'
    [IO.File]::Delete((Join-Path $fixture '.perseus-mwiii-installing'))
    $runtime=Join-Path $fixture 'XInput9_1_0.dll'
    [IO.File]::Delete($runtime)
    Check (-not (Call Ready @([string]$fixture))) 'A missing Lumen runtime blocks Play'
    [IO.File]::WriteAllText($runtime,'fixture')
    [IO.File]::WriteAllBytes((Join-Path $fixture '_StartGame_Rel.bat'),[byte[]]@())
    Check (-not (Call Ready @([string]$fixture))) 'An empty startup script blocks Play'
    if($ExistingFolder){
        $scriptPath=Join-Path $ExistingFolder '_StartGame_Rel.bat';$settings=Join-Path $ExistingFolder 'jupiter/settings.json'
        $beforeScript=(Get-FileHash -LiteralPath $scriptPath -Algorithm SHA256).Hash
        $beforeSettings=(Get-FileHash -LiteralPath $settings -Algorithm SHA256).Hash
        Check (Call Ready @([string]$ExistingFolder)) 'Actual linked MWIII installation passes read-only readiness checks'
        $actual=Call StartInfo @([string]$ExistingFolder)
        Check ($actual.WorkingDirectory -eq [IO.Path]::GetFullPath($ExistingFolder) -and $actual.FileName -eq [IO.Path]::GetFullPath($scriptPath)) 'Actual launch instruction paths are correct'
        Check ((Get-FileHash -LiteralPath $scriptPath -Algorithm SHA256).Hash -eq $beforeScript -and (Get-FileHash -LiteralPath $settings -Algorithm SHA256).Hash -eq $beforeSettings) 'Readiness and launch preparation preserve actual scripts and settings'
    }
    Write-Output "$script:checks Play checks passed. No game, batch file, or driver was executed."
}finally{
    $resolved=[IO.Path]::GetFullPath($root)
    if(-not $resolved.StartsWith([IO.Path]::GetTempPath(),[StringComparison]::OrdinalIgnoreCase) -or -not ([IO.Path]::GetFileName($resolved)).StartsWith('perseus-mwiii-play-')){throw 'Unsafe fixture cleanup path'}
    Remove-Item -LiteralPath $resolved -Recurse -Force
}

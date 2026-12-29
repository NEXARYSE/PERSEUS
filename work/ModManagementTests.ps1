param([switch]$Live)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
$assembly = [Reflection.Assembly]::LoadFile((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$flags = [Reflection.BindingFlags]'Static,Instance,NonPublic,Public'
$manager = $assembly.GetType('ModCatalogInstaller')
$launcher = $assembly.GetType('Launcher')
$testRoot = Join-Path ([IO.Path]::GetTempPath()) ('perseus-managed-mod-tests-' + [guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($testRoot) | Out-Null
$passed = [Collections.Generic.List[string]]::new()
function Invoke-Internal($type,$instance,$name,[object[]]$values) {
    $parameters = [object[]]::new($values.Length)
    for ($index=0; $index -lt $values.Length; $index++) {
        if ($null -ne $values[$index]) { $parameters[$index] = $values[$index].PSObject.BaseObject }
    }
    $type.GetMethod($name,$flags).Invoke($instance,$parameters)
}
function Check($condition,$name) {
    if (!$condition) { throw "FAILED: $name" }
    $passed.Add($name)
}
$manager.GetField('Base',$flags).SetValue($null,(Join-Path $testRoot 'receipts'))
$launcher.GetField('Folder',$flags).SetValue($null,$testRoot)
$launcher.GetField('State',$flags).SetValue($null,(Join-Path $testRoot 'launcher.xml'))
$launcher.GetField('HostedSelfTest',$flags).SetValue($null,$true)
$gameRoot = Join-Path $testRoot 'game'
$source = Join-Path $testRoot 'author-files'
[IO.Directory]::CreateDirectory($gameRoot) | Out-Null
[IO.Directory]::CreateDirectory($source) | Out-Null
[IO.File]::WriteAllText((Join-Path $source 'example.txt'),'version one')
$target = Join-Path $gameRoot 'mods/example/example.txt'
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target)) | Out-Null
[IO.File]::WriteAllText($target,'original author content')
$token = [Threading.CancellationToken]::None
$roots = [Collections.Generic.Dictionary[string,string]]::new()
$roots.Add('game',$gameRoot)
function Import-Fixture {
    Invoke-Internal $manager $null 'RecordFiles' @('cod4','import_example','Example mod',$gameRoot,$gameRoot,'game',$source,'mods/example',$null,$token) | Out-Null
}
function Read-Fixture { Invoke-Internal $manager $null 'Read' @('cod4','import_example',$gameRoot) }
Import-Fixture
$record = Read-Fixture
Check ($record.complete -and $record.files.Count -eq 1 -and [IO.File]::ReadAllText($target) -eq 'version one') 'Import copies verified files and saves a complete receipt'
Invoke-Internal $manager $null 'SetRemoteVersion' @('cod4','import_example',$gameRoot,'remote-version-2') | Out-Null
Check ((Read-Fixture).remoteVersion -eq 'remote-version-2') 'Remote update version persists'
[IO.File]::WriteAllText((Join-Path $source 'example.txt'),'version two')
Import-Fixture
Check ([IO.File]::ReadAllText($target) -eq 'version two') 'Reimport updates the mod'
Invoke-Internal $manager $null 'Uninstall' @((Read-Fixture),$roots,$token) | Out-Null
Check ([IO.File]::ReadAllText($target) -eq 'original author content') 'Uninstall restores the original content across updates'
Check ($null -eq (Read-Fixture)) 'Uninstall removes the managed receipt'
Import-Fixture
[IO.File]::WriteAllText($target,'user edit')
$rejected = $false
try { Invoke-Internal $manager $null 'Uninstall' @((Read-Fixture),$roots,$token) | Out-Null } catch { $rejected = $true }
Check ($rejected -and [IO.File]::ReadAllText($target) -eq 'user edit' -and $null -ne (Read-Fixture)) 'Uninstall preserves edited files and the recovery receipt'
Import-Fixture
$receiptFolder = Invoke-Internal $manager $null 'DirectoryFor' @('cod4','import_example')
$installedPath = Join-Path $receiptFolder 'installed.json'
$pendingPath = Join-Path $receiptFolder 'installing.json'
$pending = Get-Content -LiteralPath $installedPath -Raw | ConvertFrom-Json
$pending.complete = $false
$pending | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $pendingPath
Check (!(Read-Fixture).complete) 'Interrupted installs are displayed as incomplete'
Import-Fixture
Check ((Read-Fixture).complete -and !(Test-Path -LiteralPath $pendingPath)) 'Retry completes an interrupted receipt'
foreach ($unsafe in @('../escape','/absolute','mods/a:stream','mods/NUL.txt','mods/trailing.','mods//empty','mods\wrong')) {
    $rejected = $false
    try { Invoke-Internal $manager $null 'Relative' @($unsafe) | Out-Null } catch { $rejected = $true }
    Check $rejected "Reject unsafe mod path: $unsafe"
}
$rows = @(Invoke-Internal $launcher $null 'ReadModernWarfareServers' @('{"host_list":[{"ready":true,"endpoint":"203.0.113.7:3074","capacity":12,"players":3,"map":"mp_backlot","mode":"tdm"},{"ready":false,"endpoint":"203.0.113.8:3074","capacity":12,"players":8},{"ready":true,"endpoint":"203.0.113.7:3074","capacity":12,"players":3}]}'))
Check ($rows.Count -eq 1 -and $rows[0].Players -eq 3 -and $rows[0].Map -eq 'mp_backlot') 'MW19 preserves reported data and filters duplicate or unready sessions'
$rejected = $false
try { Invoke-Internal $launcher $null 'ReadModernWarfareServers' @('{"host_list":[{"ready":true,"endpoint":"203.0.113.7:3074","capacity":12,"players":13}]}') | Out-Null } catch { $rejected = $true }
Check $rejected 'MW19 rejects impossible player counts'
foreach($value in @('"not a count"','true','1.5')) {
    $rejected=$false
    try { Invoke-Internal $launcher $null 'ReadModernWarfareServers' @('{"host_list":[{"ready":true,"endpoint":"203.0.113.7:3074","capacity":12,"players":'+$value+'}]}') | Out-Null } catch { $rejected=$true }
    Check $rejected "MW19 rejects malformed count: $value"
}
Invoke-Internal $manager $null 'RecordFiles' @('cod4','catalog_fixture','Catalog fixture',$gameRoot,$gameRoot,'game',$source,'mods/catalog_fixture',$null,$token) | Out-Null
$probe = $launcher.GetConstructor($flags,$null,[Type[]]@([bool]),$null).Invoke([object[]]@($true))
try {
    $data = $launcher.GetField('Data',$flags).GetValue($probe)
    $data.OfflineMode = $true
    $placement = [Activator]::CreateInstance($assembly.GetType('GamePlacement'))
    $placement.Id = 'cod4'; $placement.Folder = $gameRoot
    $data.GamePlacements.Add($placement)
    $games = $launcher.GetField('LauncherCatalog',$flags).GetValue($null)
    $game = $games | Where-Object Id -eq 'cod4'
    $nativeExecutable = Join-Path $gameRoot $game.Executables[0]
    [IO.File]::WriteAllText($nativeExecutable,'non-executable fixture; never launched')
    $launcher.GetField('ModGame',$flags).SetValue($probe,$game)
    $launcher.GetField('ModTab',$flags).SetValue($probe,1)
    $launcher.GetField('Page',$flags).SetValue($probe,'Mods')
    Invoke-Internal $launcher $probe 'ShowPage' @() | Out-Null
    $pages = $launcher.GetField('Pages',$flags).GetValue($probe)
    $text = [Collections.Generic.List[string]]::new()
    function Collect-Text($control) { $text.Add($control.Text); foreach($child in $control.Controls) { Collect-Text $child } }
    Collect-Text $pages
    $text | Set-Content (Join-Path $testRoot 'managed-mods-controls.txt')
    Check (($text -icontains 'Example mod') -and ($text -icontains 'Uninstall') -and ($text -icontains 'Check updates / repair')) 'Installed mod cards and management actions are actually rendered'
    $probe.Show()
    [Windows.Forms.Application]::DoEvents()
    $bitmap = [Drawing.Bitmap]::new($probe.Width,$probe.Height)
    try { $probe.DrawToBitmap($bitmap,[Drawing.Rectangle]::new(0,0,$bitmap.Width,$bitmap.Height)); $bitmap.Save((Join-Path $testRoot 'managed-mods.png')) } finally { $bitmap.Dispose() }
} finally { $probe.Dispose() }
if ($Live) {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $task = Invoke-Internal $launcher $null 'FetchModernWarfareServers' @()
    $actual = @($task.GetAwaiter().GetResult())
    Check ($actual.Count -gt 0) 'Production MW19 server fetch returns real sessions'
    $actual | Select-Object Address,Map,GameType,Players,Capacity | ConvertTo-Json | Set-Content (Join-Path $testRoot 'mw19-live.json')
    $totals = foreach($id in @('cod1','coduo','cod2','cod4','mw2','ghosts','aw','mwr','iw','mw2r','waw','bo1','mw3','bo2','bo3')) {
        $catalog = Invoke-RestMethod "https://workshop.cbservers.dev/v1/search?archives=1&game=$id&kind=all&sort=popular&page=1&query="
        Check ($null -ne $catalog.total -and $null -ne $catalog.items) "CB catalog responds for $id"
        [pscustomobject]@{game=$id;total=$catalog.total}
    }
    $totals | ConvertTo-Json | Set-Content (Join-Path $testRoot 'cb-catalog-totals.json')
}
$passed | Set-Content (Join-Path $testRoot 'passed.txt')
Write-Output ("Passed: " + $passed.Count)
Write-Output ("Evidence: " + $testRoot)

param([switch]$Live)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
$assembly=[Reflection.Assembly]::LoadFile((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$flags=[Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$launcher=$assembly.GetType('Launcher');$installer=$assembly.GetType('BattleCatInstaller')
$evidence=Join-Path $env:TEMP ('perseus-battlecat-status-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $evidence|Out-Null
$checks=[Collections.Generic.List[string]]::new()
function Call($type,$instance,$name,[object[]]$values){$args=[object[]]::new($values.Length);for($i=0;$i -lt $values.Length;$i++){if($null -ne $values[$i]){$args[$i]=$values[$i].PSObject.BaseObject}};$type.GetMethod($name,$flags).Invoke($instance,$args)}
function Field($object,$name){$object.GetType().GetField($name,$flags).GetValue($object)}
function Check($value,$name){if(!$value){throw "FAILED: $name"};$checks.Add($name)}
$pem=Get-Content (Join-Path $PSScriptRoot 'battlecat-status-public.pem') -Raw
$raw=[Convert]::FromBase64String(($pem -replace '-----[^\r\n]+-----','' -replace '\s',''))
$pin=Call $launcher $null PublicCertificatePin (,$raw)
Check (Call $launcher $null StatusCertificateMatches @($raw,$pin,[DateTime]::UtcNow)) 'A known current certificate passes exact public-key/date verification'
Check (!(Call $launcher $null StatusCertificateMatches @($raw,'sha256//AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=',[DateTime]::UtcNow))) 'A different public key is rejected'
Check (!(Call $launcher $null StatusCertificateMatches @($raw,$pin,[DateTime]::UtcNow.AddYears(10)))) 'An expired pinned certificate is rejected'
$fixture='{"protocol":"xdefiant-revival","protocolVersion":2,"capacity":{"active":23,"maxPlayers":200}}'
$status=Call $launcher $null ReadBattleCatStatus @($fixture)
Check ((Field $status Online) -and (Field $status Players) -eq 23 -and (Field $status Capacity) -eq 200) 'Status retains actual reported online state, player count and capacity'
$status=Call $launcher $null ReadBattleCatStatus @($fixture.Replace('"active":23','"active":0'))
Check ((Field $status Online) -and (Field $status Players) -eq 0) 'A verified empty server is online with zero players'
$status=Call $launcher $null ReadBattleCatStatus @('{"protocol":"xdefiant-revival","protocolVersion":1}')
Check ((Field $status Online) -and $null -eq (Field $status Players)) 'Online status without a count keeps players unknown'
foreach($json in @('{}',$fixture.Replace('"active":23','"active":-1'),$fixture.Replace('"active":23','"active":201'),$fixture.Replace('"maxPlayers":200','"maxPlayers":"200"'),$fixture.Replace('"active":23','"active":4294967295'),$fixture.Replace('"protocolVersion":2','"protocolVersion":99'))){$rejected=$false;try{Call $launcher $null ReadBattleCatStatus @($json)|Out-Null}catch{$rejected=$true};Check $rejected 'Malformed or impossible status values are rejected'}
$folder=Join-Path $evidence 'migration';New-Item -ItemType Directory -Path $folder|Out-Null
$settings='{"servers":[{"name":"Old official","address":"https://45.94.31.65","identity":{"kind":"key","key":"old-test-key"}},{"name":"My custom server","address":"https://example.com","identity":{"kind":"key","key":"custom-test-key"}}],"selected":"https://45.94.31.65","playerName":"ExistingPlayer","inputFix":false}'
$path=Join-Path $folder 'settings.json';[IO.File]::WriteAllText($path,$settings)
Call $installer $null ConfigureServer @($folder,'IgnoredNewName')
$migrated=Get-Content $path -Raw|ConvertFrom-Json
$official=$installer.GetField('BattleCatServer',$flags).GetRawConstantValue()
Check ($migrated.selected -eq $official -and @($migrated.servers|Where-Object address -eq 'https://45.94.31.65').Count -eq 0) 'Retired address and selection migrate to the configured official endpoint'
Check (@($migrated.servers|Where-Object address -eq $official).Count -eq 1 -and $null -eq ($migrated.servers|Where-Object address -eq $official).identity) 'Old server trust is not transferred to the new host'
Check ($migrated.playerName -eq 'ExistingPlayer' -and !$migrated.inputFix -and ($migrated.servers|Where-Object address -eq 'https://example.com').identity.key -eq 'custom-test-key') 'Custom server trust, player name and settings are preserved'
Check (@(Get-ChildItem $folder -Filter 'settings.before-perseus-*.json').Count -eq 1) 'Migration backs up original settings'
Call $installer $null ConfigureServer @($folder,$null)
Check (@(Get-ChildItem $folder -Filter 'settings.before-perseus-*.json').Count -eq 1) 'Repeat migration does not create another backup'
foreach($retired in @('185.246.152.87','108.175.1.244')){
    $other=Join-Path $evidence $retired;New-Item -ItemType Directory -Path $other|Out-Null
    [IO.File]::WriteAllText((Join-Path $other 'settings.json'),$settings.Replace('45.94.31.65',$retired))
    Call $installer $null ConfigureServer @($other,$null)
    $updated=Get-Content (Join-Path $other 'settings.json') -Raw|ConvertFrom-Json
    Check ($updated.selected -eq $official -and @($updated.servers|Where-Object address -eq ('https://'+$retired)).Count -eq 0) "Retired $retired address migrates without retaining its server identity"
}
if($Live){
    foreach($pair in @(@('BattleCatStatusUrl','OfficialStatusPin'),@('MalsStatusUrl','MalsStatusPin'))){
        $url=$launcher.GetField($pair[0],$flags).GetRawConstantValue();$pin=$launcher.GetField($pair[1],$flags).GetRawConstantValue()
        $task=Call $launcher $null FetchBattleCatStatus @($url,$pin);$status=$task.GetAwaiter().GetResult()
        [ordered]@{url=$url;online=(Field $status Online);players=(Field $status Players);capacity=(Field $status Capacity);error=(Field $status Error)}|ConvertTo-Json|Set-Content (Join-Path $evidence ($pair[0]+'.json'))
        Check ((Field $status Online) -or ($null -eq (Field $status Players) -and (Field $status Error))) 'Live endpoint provides verified data or an explicit unknown/error result'
    }
    $probe=$launcher.GetConstructor($flags,$null,[Type[]]@([bool]),$null).Invoke([object[]]@($false))
    try {
        $probe.StartPosition=[Windows.Forms.FormStartPosition]::Manual;$probe.Location=[Drawing.Point]::new(-20000,-20000)
        $probe.Show();[Windows.Forms.Application]::DoEvents()
        $games=$launcher.GetField('LauncherCatalog',$flags).GetValue($null);$game=$games|Where-Object Id -eq xdefiant
        $launcher.GetField('Page',$flags).SetValue($probe,'Servers');$launcher.GetField('ServerGame',$flags).SetValue($probe,$game)
        Call $launcher $probe ShowPage @()|Out-Null;$probe.Show();[Windows.Forms.Application]::DoEvents()
        $pages=$launcher.GetField('Pages',$flags).GetValue($probe);$table=@($pages.Controls|ForEach-Object {$_.Controls}|Where-Object {$_ -is [Windows.Forms.DataGridView]})[0]
        $deadline=[DateTime]::UtcNow.AddSeconds(16);while($table.Rows.Count -ne 2 -and [DateTime]::UtcNow -lt $deadline){[Windows.Forms.Application]::DoEvents();[Threading.Thread]::Sleep(20)}
        Check ($table.Rows.Count -eq 2 -and $table.Columns[2].HeaderText -eq 'STATUS') 'Both configured servers render with a status column even when one is unreachable'
        $rows=@(foreach($row in $table.Rows){[ordered]@{server=$row.Cells[1].Value;status=$row.Cells[2].Value;players=$row.Cells[5].Value;diagnostic=$row.Cells[2].ToolTipText}})
        foreach($row in $rows){if($row.status -eq 'Unavailable'){Check ($row.players -eq [string][char]0x2014 -and $row.diagnostic -ne 'Unavailable') 'Unreachable server displays unknown players and a diagnostic'}}
        $rows|ConvertTo-Json|Set-Content (Join-Path $evidence 'live-server-rows.json')
        $bitmap=[Drawing.Bitmap]::new($probe.Width,$probe.Height);try{$probe.DrawToBitmap($bitmap,[Drawing.Rectangle]::new(0,0,$bitmap.Width,$bitmap.Height));$bitmap.Save((Join-Path $evidence 'xdefiant-servers.png'))}finally{$bitmap.Dispose()}
    }finally{$probe.Dispose()}
}
$checks|Set-Content (Join-Path $evidence 'passed.txt')
Write-Output ('Passed: '+$checks.Count);Write-Output ('Evidence: '+$evidence)

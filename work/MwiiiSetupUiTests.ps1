param([string]$Assembly=(Join-Path $PSScriptRoot 'PERSEUS.exe'),[string]$Evidence=(Join-Path $PSScriptRoot 'mwiii-setup-evidence'))
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[Windows.Forms.Application]::EnableVisualStyles()
$loaded=[Reflection.Assembly]::LoadFrom($Assembly)
$type=$loaded.GetType('Launcher',$true)
$all=[Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$static=[Reflection.BindingFlags]'Static,Public,NonPublic'
$instance=[Reflection.BindingFlags]'Instance,Public,NonPublic'
$fixture=Join-Path ([IO.Path]::GetTempPath()) ('perseus-mwiii-ui-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture,$Evidence -Force|Out-Null
$type.GetField('Folder',$static).SetValue($null,[string]$fixture)
$type.GetField('State',$static).SetValue($null,[string](Join-Path $fixture 'launcher.xml'))
Write-Output 'Constructing isolated launcher fixture'
$probe=$type.GetConstructors($instance)[0].Invoke(@($true))
$probe.StartPosition=[Windows.Forms.FormStartPosition]::Manual
$probe.Location=New-Object Drawing.Point(-20000,-20000)
Write-Output 'Launcher fixture constructed'
$catalog=$type.GetField('LauncherCatalog',$static).GetValue($null)
$game=$catalog|Where-Object {$_.GetType().GetField('Id',$all).GetValue($_) -eq 'mw2023'}
$label=$type.GetMethod('CatalogClientLabel',$static).Invoke($null,@($game.PSObject.BaseObject))
if($label -ne 'Lumen'){throw 'MWIII client label must be Lumen without a package version'}
$gameFixture=Join-Path $fixture 'Linked MWIII with spaces'
New-Item -ItemType Directory -Path $gameFixture,(Join-Path $gameFixture 'main'),(Join-Path $gameFixture 'zone'),(Join-Path $gameFixture 'jupiter') -Force|Out-Null
$clientType=$loaded.GetType('MwiiiClient',$true)
foreach($name in $clientType.GetField('RequiredFiles',$static).GetValue($null)){[IO.File]::WriteAllText((Join-Path $gameFixture $name),'inert UI fixture; never executed')}
$type.GetMethod('StoreGamePlacement',$instance).Invoke($probe,@($game.PSObject.BaseObject,[string]$gameFixture,$null))|Out-Null
if(-not $type.GetMethod('CatalogReady',$instance).Invoke($probe,@($game.PSObject.BaseObject))){throw 'Linked complete MWIII fixture must be recognized as installed'}
if($type.GetMethod('CatalogActionLabel',$instance).Invoke($probe,@($game.PSObject.BaseObject,$true)) -ne 'Play'){throw 'Installed MWIII must expose Play'}
$reload=$type.GetConstructors($instance)[0].Invoke(@($true))
try {if(-not $type.GetMethod('CatalogReady',$instance).Invoke($reload,@($game.PSObject.BaseObject))){throw 'Linked MWIII path did not persist after restart'}}finally{$reload.Dispose()}
$script:uiError=$null;$script:verified=$false
$timer=New-Object Windows.Forms.Timer
$timer.Interval=200
$script:uiTicks=0
$timer.Add_Tick({
    $script:uiTicks++
    if($script:uiTicks -gt 20){$timer.Stop();$script:uiError="Timed out inspecting modal"; foreach($open in @([Windows.Forms.Application]::OpenForms)){if($open -ne $probe){$open.Close()}};return}
    $dialog=@([Windows.Forms.Application]::OpenForms)|Where-Object {$_.Text -like 'Setup Modern Warfare III*Lumen'}
    if(-not $dialog){return}
    $timer.Stop()
    try {
        $controls=@($dialog.Controls)
        if(($controls|Where-Object {$_.Text -match '2\.0\.1'}).Count){throw 'A visible control exposes the package version'}
        if(-not ($controls|Where-Object {$_.Text -eq 'Download the game (GoFile)'})){throw 'GoFile download action is missing'}
        if(-not ($controls|Where-Object {$_.Text -eq 'Extract downloaded game + Lumen'})){throw 'Game extraction action is missing'}
        if(-not ($controls|Where-Object {$_.Text -eq 'Add Lumen to an existing MWIII folder'})){throw 'Existing-install client action is missing'}
        if(-not ($controls|Where-Object {$_.Text -eq 'Link existing MWIII folder (no installation)'})){throw 'Link-only action is missing'}
        $note=$controls|Where-Object {$_.Text -like 'Already have a working*'}
        $measured=[Windows.Forms.TextRenderer]::MeasureText($note.Text,$note.Font,(New-Object Drawing.Size($note.Width,10000)),[Windows.Forms.TextFormatFlags]::WordBreak)
        if($measured.Height -gt $note.Height){throw "Setup instructions clip ($($measured.Height) required, $($note.Height) available)"}
        $image=New-Object Drawing.Bitmap($dialog.ClientSize.Width,$dialog.ClientSize.Height)
        try {$dialog.DrawToBitmap($image,(New-Object Drawing.Rectangle([Drawing.Point]::Empty,$image.Size)));$image.Save((Join-Path $Evidence 'mwiii-lumen-setup.png'))}finally{$image.Dispose()}
        $script:verified=$true
    }catch{$script:uiError=$_}finally{$dialog.Close()}
})
try {
    Write-Output 'Opening archive setup dialog'
    $timer.Start()
    $type.GetMethod('ShowMwiiiArchiveSetup',$instance).Invoke($probe,@($game.PSObject.BaseObject))|Out-Null
    if($script:uiError){throw $script:uiError}
    if(-not $script:verified){throw 'Setup dialog was not inspected'}
    Write-Output 'PASS: Lumen label, installed Play state, persistent game link, link-only action, extraction actions, and unclipped instructions'
    Write-Output "Evidence: $Evidence"
}finally{
    $timer.Stop();$timer.Dispose();$probe.Dispose()
    $resolved=[IO.Path]::GetFullPath($fixture)
    if(-not $resolved.StartsWith([IO.Path]::GetTempPath(),[StringComparison]::OrdinalIgnoreCase) -or -not ([IO.Path]::GetFileName($resolved)).StartsWith('perseus-mwiii-ui-')){throw 'Unsafe test cleanup path'}
    Remove-Item -LiteralPath $resolved -Recurse -Force
}

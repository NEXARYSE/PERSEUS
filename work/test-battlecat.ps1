param([Parameter(Mandatory=$true)][string]$PackagePath)
$ErrorActionPreference='Stop'
$folder=Join-Path $env:TEMP ('perseus-battlecat-tests-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $folder|Out-Null
$exe=Join-Path $folder 'tests.exe'
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /target:exe "/out:$exe" /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll (Join-Path $PSScriptRoot 'BattleCatInstaller.cs') (Join-Path $PSScriptRoot 'BattleCatInstallerTests.cs')
if($LASTEXITCODE){throw 'BattleCat test compilation failed'}
& $exe $PackagePath $folder
if($LASTEXITCODE){throw 'BattleCat installer tests failed'}
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$type=$assembly.GetType('Launcher')
$start=$type.GetMethod('BattleCatStartInfo',[Reflection.BindingFlags]'Static,NonPublic')
$ready=Get-ChildItem -LiteralPath $folder -Directory|Where-Object {Test-Path (Join-Path $_.FullName 'BattleCatLauncher.exe')}|Select-Object -First 1
$info=$start.Invoke($null,[object[]]@([string]$ready.FullName))
if($info.FileName -ne (Join-Path $ready.FullName 'BattleCatLauncher.exe') -or $info.WorkingDirectory -ne $ready.FullName -or $info.Arguments){throw 'Play does not route to the BattleCat launcher'}
Write-Output 'PASS: shipping assembly Play descriptor routes to BattleCat with the game working directory; no native client executed'
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$games=$type.GetField('LauncherCatalog',$flags).GetValue($null)
$game=$games|Where-Object {$_.GetType().GetField('Id').GetValue($_) -eq 'xdefiant'}
if(!$game){throw 'XDefiant catalogue entry missing'}
foreach($asset in @{'xdefiant.png'='f424245257a2eaf62ccf6d371b385cf7.png';'xdefiant.logo.png'='1c234806c690dd5465d13c7931f63967.png';'xdefiant.icon.png'='ac91369bb37228bf2da3b201f0821907.png';'xdefiant.hero.jpg'='xdefiant-game-character-hd-wallpaper-uhdpaper.com-979@1@k.jpg'}.GetEnumerator()) {
 $stream=$assembly.GetManifestResourceStream($asset.Key)
 $sha=[Security.Cryptography.SHA256]::Create()
 try {$actual=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','')}
 finally {$sha.Dispose();$stream.Dispose()}
 $source=Join-Path 'C:/Users/tratr/Downloads' $asset.Value
 if($actual -ne (Get-FileHash $source -Algorithm SHA256).Hash){throw ('Artwork differs from attachment: '+$asset.Key)}
}
$fixtureState=Join-Path $folder 'launcher-settings'
[IO.Directory]::CreateDirectory($fixtureState)|Out-Null
$type.GetField('Folder',$flags).SetValue($null,$fixtureState)
$type.GetField('State',$flags).SetValue($null,(Join-Path $fixtureState 'launcher.xml'))
$launcher=$type.GetConstructor([Reflection.BindingFlags]'Instance,NonPublic',$null,[Type[]]@([bool]),$null).Invoke([object[]]@($true))
try {
 $method=$type.GetMethod('CreateBattleCatInstall',[Reflection.BindingFlags]'Instance,NonPublic')
 $arguments=[object[]]@($game.PSObject.BaseObject,$null)
 $dialog=$method.Invoke($launcher,$arguments)
 try {
  $path=$dialog.Controls|Where-Object {$_.Name -eq 'BattleCatInstallPath'}
  if(!$path -or $path.Text -or $dialog.AcceptButton.Enabled){throw 'Install form starts with a selected path or enabled Install button'}
 } finally {$dialog.Dispose()}
} finally {$launcher.Dispose()}
Write-Output 'PASS: all four supplied artwork resources match; Install form starts blank with Install disabled until Browse'

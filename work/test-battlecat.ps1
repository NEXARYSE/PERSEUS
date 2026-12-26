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
 if(!(Test-Path -LiteralPath $source)){$source=Join-Path $PSScriptRoot ('game-assets/'+$asset.Key)}
 if($actual -ne (Get-FileHash $source -Algorithm SHA256).Hash){throw ('Artwork differs from attachment: '+$asset.Key)}
}
$fixtureState=Join-Path $folder 'launcher-settings'
[IO.Directory]::CreateDirectory($fixtureState)|Out-Null
$type.GetField('Folder',$flags).SetValue($null,$fixtureState)
$type.GetField('State',$flags).SetValue($null,(Join-Path $fixtureState 'launcher.xml'))
$launcher=$type.GetConstructor([Reflection.BindingFlags]'Instance,NonPublic',$null,[Type[]]@([bool]),$null).Invoke([object[]]@($true))
try {
 $readCount=$type.GetMethod('ReadBattleCatPlayers',[Reflection.BindingFlags]'Static,NonPublic')
 foreach($number in @(0,37)) {
  $json='{"protocol":"xdefiant-revival","protocolVersion":2,"capacity":{"active":'+$number+'}}'
  if($readCount.Invoke($null,[object[]]@($json)) -ne $number){throw 'BattleCat active player count lost'}
 }
 foreach($json in @('{}','{"protocol":"other","protocolVersion":2,"capacity":{"active":99}}','{"protocol":"xdefiant-revival","protocolVersion":2,"capacity":{"active":-1}}','{"protocol":"xdefiant-revival","protocolVersion":2,"capacity":{"active":"37"}}')) {
  $rejected=$false;try{$null=$readCount.Invoke($null,[object[]]@($json))}catch{$rejected=$true}
  if(!$rejected){throw 'Invalid BattleCat count was accepted'}
 }
 $cacheReader=$type.GetMethod('ReadBattleCatCountCache',[Reflection.BindingFlags]'Static,NonPublic')
 $cacheJson=@{source='https://185.246.152.87/revival/v1/server|https://108.175.1.244/revival/v1/server';count=37;checkedAt=[DateTimeOffset]::UtcNow.AddMinutes(-2).ToString('O')}|ConvertTo-Json -Compress
 $cacheArgs=[object[]]@([string]$cacheJson,[DateTimeOffset]::UtcNow,[long]0,[DateTimeOffset]::MinValue)
 if(!$cacheReader.Invoke($null,$cacheArgs) -or $cacheArgs[2] -ne 37){throw 'Verified count cache could not be read'}
 $cacheArgs[0]=$cacheJson.Replace('https://185.246.152.87','https://wrong.example')
 if($cacheReader.Invoke($null,$cacheArgs)){throw 'Count cache for another server accepted'}
 $card=New-Object Windows.Forms.Panel
 try {
  $type.GetMethod('AddPlayerBadges',[Reflection.BindingFlags]'Instance,NonPublic').Invoke($launcher,[object[]]@($card.PSObject.BaseObject,$game.PSObject.BaseObject))|Out-Null
  $badge=$card.Controls|Where-Object {$_.GetType().Name -eq 'PlayerCountBadge'}
  if(!$badge -or !$badge.Visible -or $badge.AccessibleName -notlike '*unavailable*'){throw 'Unknown count badge disappeared or invented a count'}
  $type.GetField('BattleCatPlayers',[Reflection.BindingFlags]'Instance,NonPublic').SetValue($launcher,[long]37)
  $type.GetField('BattleCatCountChecked',[Reflection.BindingFlags]'Instance,NonPublic').SetValue($launcher,[DateTimeOffset]::UtcNow.AddMinutes(-5))
  $type.GetMethod('UpdateBattleCatBadge',[Reflection.BindingFlags]'Instance,NonPublic').Invoke($launcher,[object[]]@($card.PSObject.BaseObject))|Out-Null
  if(!$badge.Visible -or $badge.AccessibleName -notlike '*37*last verified*'){throw 'Last verified count did not remain visible with stale marker'}
 }finally{$card.Dispose()}
 $method=$type.GetMethod('CreateBattleCatInstall',[Reflection.BindingFlags]'Instance,NonPublic')
 $arguments=[object[]]@($game.PSObject.BaseObject,$null)
 $dialog=$method.Invoke($launcher,$arguments)
 try {
  $path=$dialog.Controls.Find('BattleCatInstallPath',$true)|Select-Object -First 1
  if(!$path -or $path.Text -or $dialog.AcceptButton.Enabled){throw 'Install form starts with a selected path or enabled Install button'}
  if($dialog.ClientSize.Width -ne 520 -or !($dialog.Controls|Where-Object {$_.Text -eq 'Manage Install'}) -or !($dialog.Controls|Where-Object {$_.Text -eq 'Download info'})){throw 'XDefiant does not use the shared install menu'}
  $dialog.Show();[Windows.Forms.Application]::DoEvents()
  $bitmap=New-Object Drawing.Bitmap $dialog.Width,$dialog.Height
  try{$dialog.DrawToBitmap($bitmap,[Drawing.Rectangle]::new(0,0,$dialog.Width,$dialog.Height));$bitmap.Save((Join-Path $folder 'xdefiant-install.png'))}finally{$bitmap.Dispose()}
 } finally {$dialog.Dispose()}
} finally {$launcher.Dispose()}
Write-Output 'PASS: all four supplied artwork resources match; Install form starts blank with Install disabled until Browse'
Write-Output 'PASS: BattleCat count parser, valid zero, invalid data rejection, always-visible unavailable state and visibly stale last-verified count'
Write-Output ('Install menu screenshot: '+(Join-Path $folder 'xdefiant-install.png'))

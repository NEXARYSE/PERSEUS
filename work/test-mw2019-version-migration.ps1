$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$type=$assembly.GetType('ModernWarfareReloaded',$true)
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$prepare=$type.GetMethod('PrepareAt',$flags)
$root=Join-Path $PSScriptRoot ('test-mw2019-versions-'+[guid]::NewGuid().ToString('N'))
[string]$game=Join-Path $root 'game'
[IO.Directory]::CreateDirectory($game)|Out-Null
[IO.File]::WriteAllText((Join-Path $game 'game_dx12_ship_replay.exe'),'test fixture; not executed')
foreach($version in @('1.2.9.0','9.9.9.0')) {
 [string]$client=Join-Path $root $version
 [IO.Directory]::CreateDirectory($client)|Out-Null
 $source=Join-Path $client 'fixture.cs'
 [IO.File]::WriteAllText($source,('[assembly: System.Reflection.AssemblyFileVersion("'+$version+'")]
class Fixture { static void Main() {} }'))
 $exe=Join-Path $client 'Cod Reloaded.exe'
 & C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /nologo /target:winexe "/out:$exe" $source
 if($LASTEXITCODE){throw 'Could not compile non-executed version fixture'}
 $before=(Get-FileHash -LiteralPath $exe).Hash
 $prepare.Invoke($null,[object[]]@($game,$client))|Out-Null
 $after=(Get-FileHash -LiteralPath $exe).Hash
 $backups=@(Get-ChildItem -LiteralPath $client -Filter 'Cod Reloaded.exe.before-perseus-*')
 if($version -eq '1.2.9.0') {
  if($after -ne $type.GetField('LauncherHash',$flags).GetRawConstantValue() -or $backups.Count -ne 1 -or (Get-FileHash -LiteralPath $backups[0].FullName).Hash -ne $before){throw 'Unlisted older release was not upgraded with a correct backup'}
 } else {
  if($before -ne $after -or $backups.Count -ne 0){throw 'Future client was downgraded'}
 }
}
Write-Output 'PASS: unlisted older versions upgrade with a verified backup; future versions remain untouched. No fixture executable was run.'

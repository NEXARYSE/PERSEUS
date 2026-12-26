$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$setup=$assembly.GetType('Killzone3Setup',$true)
function Invoke-SetupMethod($name,$values) {
    $setup.GetMethod($name,[Reflection.BindingFlags]'Public,Static').Invoke($null,[object[]]$values)
}
function Assert($condition,$description) { if(-not $condition){throw $description} }
$game='D:/User Games/Killzone 3/own copy #1.iso'
$existing="OTHER00001: 'D:/Other Game'`nBCUS98234: 'D:/old.iso'`n"
$registered=Invoke-SetupMethod 'Register' @($existing,$game)
Assert ($registered.Contains("OTHER00001: 'D:/Other Game'")) 'Another game was changed'
Assert ($registered.Contains('BCUS98234: "D:/User Games/Killzone 3/own copy #1.iso"')) 'Path was not YAML-quoted'
Assert ((Invoke-SetupMethod 'Register' @($registered,$game)) -ceq $registered) 'Registration was not idempotent'
Assert ((Invoke-SetupMethod 'Register' @('{}',$game)) -notmatch '\{\}') 'Empty map was not replaced'
$global="Core:`n  Example: true`nNet:`n  Internet enabled: Disconnected`n  PSN status: Disconnected`n  DNS address: 1.1.1.1`nMiscellaneous:`n  Use recursive scan: false`n"
$scan=Invoke-SetupMethod 'SetScan' @($global)
Assert ($scan.Contains('Use recursive scan: true')) 'Nested ISOs would be removed during refresh'
Assert ((Invoke-SetupMethod 'SetScan' @($scan)) -ceq $scan) 'Scan setting was not idempotent'
$net=Invoke-SetupMethod 'Set' @($scan,'Net','PSN status','RPCN')
Assert ($net.Contains('PSN status: RPCN') -and $net.Contains('Core:') -and $net.Contains('DNS address: 1.1.1.1')) 'Scoped settings edit changed unrelated values'
$rejected=$false
try { Invoke-SetupMethod 'SetScan' @("Core:`n  Example: true`n") | Out-Null } catch {$rejected=$true}
Assert $rejected 'Unsupported configuration was silently accepted'
$rejected=$false
try { Invoke-SetupMethod 'Register' @("BCUS98234: old`nBCUS98234: duplicate`n",$game) | Out-Null } catch {$rejected=$true}
Assert $rejected 'Ambiguous duplicate entry was accepted'
Write-Output 'Killzone registration: preserves other games, quotes paths, rejects ambiguous input, enables recursive scanning, and is idempotent.'
$installer=$assembly.GetType('Killzone3Installer',$true)
$select=$installer.GetMethod('SelectIso',[Reflection.BindingFlags]'Static,NonPublic')
$stage=[string](Join-Path ([IO.Path]::GetTempPath()) ('perseus-kz-test-'+[Guid]::NewGuid().ToString('N')))
$arguments=New-Object object[] 2
$arguments[0]=[string[]]@('own-copy.iso',"Vimm's Lair.txt")
$arguments[1]=$stage
$result=$select.Invoke($null,$arguments)
Assert ($result -eq 'own-copy.iso') 'Single ISO archive layout was rejected'
foreach($entries in @(@('../escape.iso'),@('one.iso','two.iso'),@('C:/escape.iso'))) {
    $rejected=$false
    $arguments[0]=[string[]]$entries
    try {$select.Invoke($null,$arguments) | Out-Null} catch {$rejected=$true}
    Assert $rejected 'Unsafe or ambiguous archive layout was accepted'
}
Write-Output 'Killzone download: single ISO selection and traversal/duplicate archive rejection passed.'

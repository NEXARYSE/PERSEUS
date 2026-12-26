$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $PSScriptRoot 'PERSEUS.exe'))
$type=$assembly.GetType('KyberServerCounts',$true)
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$task=$type.GetMethod('Fetch',$flags).Invoke($null,@())
$count=$task.GetAwaiter().GetResult()
Write-Output "Verified KYBER public server total: $count"
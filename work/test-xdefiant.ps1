param([Parameter(Mandatory=$true)][string]$PackagePath)
$ErrorActionPreference='Stop'
$root=Join-Path $env:TEMP ('perseus-xdefiant-tests-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $root|Out-Null
$exe=Join-Path $root 'tests.exe'
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /target:exe /main:XDefiantInstallerTests "/out:$exe" /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll (Join-Path $PSScriptRoot 'BattleCatInstaller.cs') (Join-Path $PSScriptRoot 'BattleCatInstallerTests.cs') (Join-Path $PSScriptRoot 'XDefiantInstaller.cs') (Join-Path $PSScriptRoot 'XDefiantInstallerTests.cs')
if($LASTEXITCODE){throw 'XDefiant test compilation failed'}
& $exe $root $PackagePath
if($LASTEXITCODE){throw 'XDefiant tests failed'}

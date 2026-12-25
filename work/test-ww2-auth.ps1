$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$folder = Join-Path $env:TEMP ('perseus-wwii-auth-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $folder | Out-Null
$exe = Join-Path $folder 'auth-tests.exe'
& 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe' /nologo /target:exe "/out:$exe" /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll /reference:System.Security.dll (Join-Path $PSScriptRoot 'WorldWarIIAuth.cs') (Join-Path $PSScriptRoot 'WorldWarIIAuthTests.cs')
if ($LASTEXITCODE) { throw 'WWII auth test compilation failed.' }
& $exe $folder
if ($LASTEXITCODE) { throw 'WWII auth tests failed.' }

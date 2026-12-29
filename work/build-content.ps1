$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$packDirectory = Join-Path $PSScriptRoot 'content-pack'
New-Item -ItemType Directory -Path $packDirectory -Force | Out-Null
$inputs = @{}
Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'game-assets') -File | ForEach-Object { $inputs.Add($_.Name,$_.FullName) }
foreach ($name in @('HomeWallpaper.jpg','ColdWarCover.png','BlackOpsIICover.jpg')) { $inputs.Add($name,(Join-Path $PSScriptRoot $name)) }
$packRows = @($inputs.Keys | Sort-Object | ForEach-Object {
    $file = Get-Item -LiteralPath $inputs[$_]
    [ordered]@{ name=$_; size=$file.Length; sha256=(Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant() }
})
$utf8 = New-Object System.Text.UTF8Encoding($false)
$hashAlgorithm = [Security.Cryptography.SHA256]::Create()
try { $packId = [BitConverter]::ToString($hashAlgorithm.ComputeHash($utf8.GetBytes(($packRows | ConvertTo-Json -Depth 4 -Compress)))).Replace('-','').ToLowerInvariant() } finally { $hashAlgorithm.Dispose() }
$archivePath = Join-Path $packDirectory 'PERSEUS-content.zip'
$stream = [IO.File]::Create($archivePath)
$zip = [IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create,$false)
try {
    foreach ($row in $packRows) {
        $entry = $zip.CreateEntry($row.name,[IO.Compression.CompressionLevel]::Optimal)
        $entry.LastWriteTime = [DateTimeOffset]::new(2000,1,1,0,0,0,[TimeSpan]::Zero)
        $output = $entry.Open(); $input = [IO.File]::OpenRead($inputs[$row.name])
        try { $input.CopyTo($output) } finally { $input.Dispose(); $output.Dispose() }
    }
} finally { $zip.Dispose(); $stream.Dispose() }
$manifest = [ordered]@{
    id=$packId
    url='https://github.com/NEXARYSE/PERSEUS/releases/download/v1.0.68/PERSEUS-content.zip'
    size=(Get-Item -LiteralPath $archivePath).Length
    sha256=(Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash.ToLowerInvariant()
    files=$packRows
}
[IO.File]::WriteAllText((Join-Path $packDirectory 'LauncherContent.json'),($manifest | ConvertTo-Json -Depth 5),$utf8)
Write-Output ('Content pack: {0:N0} bytes, {1} original files' -f $manifest.size,$packRows.Count)

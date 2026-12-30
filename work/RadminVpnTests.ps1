param([string]$Assembly = (Join-Path $PSScriptRoot 'PERSEUS.exe'))
$ErrorActionPreference = 'Stop'
$assemblyObject = [Reflection.Assembly]::LoadFrom($Assembly)
$type = $assemblyObject.GetType('RadminVpn', $true)
$flags = [Reflection.BindingFlags]'Static,NonPublic,Public'
$verified = $type.GetMethod('Verified', $flags)
$start = $type.GetMethod('InstallerStartInfo', $flags)
$download = $type.GetMethod('Download', $flags)
$script:checks = 0
function Check($condition, $message) {
    if (-not $condition) { throw $message }
    $script:checks++
    Write-Output "PASS: $message"
}
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('perseus-radmin-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $fixture | Out-Null
try {
    $missing = Join-Path $fixture 'missing.exe'
    Check (-not $verified.Invoke($null, @([string]$missing))) 'Missing installer is rejected'
    $bad = Join-Path $fixture 'bad.exe'
    [IO.File]::WriteAllText($bad, '<html>Not an installer</html>')
    Check (-not $verified.Invoke($null, @([string]$bad))) 'HTML/error response is rejected'
    $stream = [IO.File]::OpenWrite($bad)
    try { $stream.SetLength(55371080) } finally { $stream.Dispose() }
    Check (-not $verified.Invoke($null, @([string]$bad))) 'Correct-size corrupted installer is rejected'
    $rejected = $false
    try { $start.Invoke($null, @([string]$bad)) | Out-Null } catch { $rejected = $true }
    Check $rejected 'Unverified installer cannot produce launch instructions'
    $task = $download.Invoke($null, @($null, [Threading.CancellationToken]::None))
    $file = $task.GetAwaiter().GetResult()
    Check ($verified.Invoke($null, @([string]$file))) 'Production download matches pinned size and SHA-256'
    $signature = Get-AuthenticodeSignature -LiteralPath $file
    Check ($signature.Status -eq 'Valid' -and $signature.SignerCertificate.Subject -like '*Famatech Corp.*') 'Official installer has a valid Famatech signature'
    $info = $start.Invoke($null, @([string]$file))
    Check ($info.FileName -eq $file -and $info.UseShellExecute -and -not $info.Arguments) 'Verified installer opens normally without silent or security-bypass arguments'
    $before = (Get-Item -LiteralPath $file).LastWriteTimeUtc
    $task = $download.Invoke($null, @($null, [Threading.CancellationToken]::None))
    Check ($task.GetAwaiter().GetResult() -eq $file -and (Get-Item -LiteralPath $file).LastWriteTimeUtc -eq $before) 'Verified cached download is reused'
    $installed = $type.GetMethod('InstalledExecutable', $flags).Invoke($null, @())
    Check ($installed -and (Test-Path -LiteralPath $installed)) 'Installed Radmin is detected on this PC'
    Write-Output "$script:checks Radmin checks passed. No installer or game was launched by these tests."
} finally {
    if (Test-Path -LiteralPath (Join-Path $fixture 'bad.exe')) { [IO.File]::Delete((Join-Path $fixture 'bad.exe')) }
    [IO.Directory]::Delete($fixture)
}

$ErrorActionPreference = 'Stop'
$assembly = [Reflection.Assembly]::LoadFrom((Join-Path $PWD 'work/PERSEUS.exe'))
$type = $assembly.GetType('BlackOpsIIInstaller', $true)
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$grant = $type.GetMethod('GrantWorldWarIIProfilePoints', $flags)
$scripts = $type.GetMethod('ApplyWorldWarIIClientSettings', $flags)
$root = Join-Path ([IO.Path]::GetTempPath()) ('perseus-wallet-' + [guid]::NewGuid())
[IO.Directory]::CreateDirectory($root) | Out-Null
function Assert($value, $message) { if (!$value) { throw $message } }
function Grant($directory) { $grant.Invoke($null, [object[]]@([string]$directory)) | Out-Null }
function Read-Wallet($directory) { Get-Content (Join-Path $directory 'marketplace.json') -Raw | ConvertFrom-Json }

$fresh = Join-Path $root 'fresh'
Grant $fresh
Assert ((Read-Wallet $fresh).currencies[0].value -eq 100000) 'Fresh profile grant failed'
Grant $fresh
Assert ((Read-Wallet $fresh).currencies[0].value -eq 100000) 'Grant repeated'
$wallet = Read-Wallet $fresh
$wallet.currencies[0].value = 75000
$wallet | ConvertTo-Json -Depth 20 -Compress | Set-Content (Join-Path $fresh 'marketplace.json')
Grant $fresh
Assert ((Read-Wallet $fresh).currencies[0].value -eq 75000) 'Spent points were restored'

$existing = Join-Path $root 'existing'
[IO.Directory]::CreateDirectory($existing) | Out-Null
$seed = '{"schemaVersion":1,"achievementState":"{\"achievements\":[],\"orderActivations\":[]}","currencies":[{"currencyId":2,"value":300000},{"currencyId":6,"value":1000}],"inventory":[{"itemId":123}],"processedTransactions":[],"nextTransactionSequence":69}'
[IO.File]::WriteAllText((Join-Path $existing 'marketplace.json'), $seed)
Grant $existing
$wallet = Read-Wallet $existing
Assert ($wallet.currencies[0].value -eq 400000) 'Existing balance was reset'
Assert ($wallet.currencies[1].value -eq 1000 -and $wallet.inventory[0].itemId -eq 123 -and $wallet.nextTransactionSequence -eq 69) 'Unrelated progress changed'
Assert ((Get-Content (Join-Path $existing 'marketplace.pre-perseus-welcome.json') -Raw) -ceq $seed) 'Backup differs'

# Simulate interruption after a wallet replacement, before completing its receipt.
$receipt = Join-Path $existing 'perseus-welcome-cp-v1.json'
[IO.File]::WriteAllText($receipt, '{"original":300000,"target":400000,"complete":false}')
Grant $existing
Assert ((Read-Wallet $existing).currencies[0].value -eq 400000) 'Crash recovery granted twice'
[IO.File]::WriteAllText($receipt, '{"original":400000,"target":500000,"complete":false}')
Grant $existing
Assert ((Read-Wallet $existing).currencies[0].value -eq 500000) 'Pending grant recovery failed'

$bad = Join-Path $root 'unsupported'
[IO.Directory]::CreateDirectory($bad) | Out-Null
$invalid = $seed.Replace('"schemaVersion":1','"schemaVersion":2')
[IO.File]::WriteAllText((Join-Path $bad 'marketplace.json'), $invalid)
$rejected = $false
try { Grant $bad } catch { $rejected = $true }
Assert $rejected 'Unsupported schema accepted'
Assert ((Get-Content (Join-Path $bad 'marketplace.json') -Raw) -ceq $invalid) 'Unsupported wallet modified'

$legacy = Join-Path $root 'legacy'
[IO.Directory]::CreateDirectory($legacy) | Out-Null
[IO.File]::WriteAllText((Join-Path $legacy 'achievements.json'), '{}')
Grant $legacy
Assert (!(Test-Path (Join-Path $legacy 'marketplace.json'))) 'Legacy import was bypassed'

$runtime = Join-Path $root 'runtime'
$oldFilter = Join-Path $runtime 'data/ui_scripts/mp/perseus_servers/__init__.lua'
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($oldFilter)) | Out-Null
[IO.File]::WriteAllText($oldFilter, 'old Nexaverse-only filter')
$scripts.Invoke($null, [object[]]@([string]$runtime)) | Out-Null
$replacement = Get-Content $oldFilter -Raw
Assert ($replacement -match '(?m)^return\s*$' -and $replacement -notmatch 'model\.visibleServers') 'Legacy server filter survived migration'
Write-Output 'PASS: new/existing wallets, once-only grant, spending, backups, crash recovery, schema rejection, legacy saves, server filter migration'
Write-Output "Fixtures: $root"

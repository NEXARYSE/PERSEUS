$ErrorActionPreference = 'Stop'
$csc = 'C:/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$hashResources = @(Get-ChildItem work/bo2-hash -Filter *.dll | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" })
$gameResources = @(Get-ChildItem work/game-assets -File | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" })
$hostedResource = @()
if ($env:PERSEUS_HOSTED_ORIGIN) {
    $origin = [uri]$env:PERSEUS_HOSTED_ORIGIN
    if ($origin.Scheme -ne 'https' -or $origin.AbsolutePath -ne '/' -or $origin.Query -or $origin.Fragment -or $origin.UserInfo) {
        throw 'PERSEUS_HOSTED_ORIGIN must be the HTTPS origin of your hosted service.'
    }
    $config = [IO.Path]::GetTempFileName()
    [IO.File]::WriteAllText($config,$origin.AbsoluteUri)
    $hostedResource = @("/resource:$config,HostedOrigin.txt")
}
$presenceResource = @()
if ($env:PERSEUS_DISCORD_APP_ID) {
    if ($env:PERSEUS_DISCORD_APP_ID -notmatch '^\d{17,20}$') { throw 'Invalid public Discord Application ID.' }
    $presenceConfig = [IO.Path]::GetTempFileName()
    [IO.File]::WriteAllText($presenceConfig,$env:PERSEUS_DISCORD_APP_ID)
    $presenceResource = @("/resource:$presenceConfig,PerseusPresenceId.txt")
}
try {
& $csc @presenceResource @hostedResource @hashResources @gameResources /nologo /target:winexe '/win32icon:work\game.ico' '/resource:work\HomeWallpaper.jpg,HomeWallpaper.jpg' '/resource:work\LauncherArtwork.png,LauncherArtwork.png' '/resource:work\discord-public-client.txt,DiscordPublicClient.txt' '/resource:work\Rajdhani-Regular.ttf,Rajdhani.Regular.ttf' '/resource:work\Rajdhani-Bold.ttf,Rajdhani.Bold.ttf' '/resource:work\OFL.txt,Rajdhani.OFL.txt' '/resource:work\ColdWarCover.png,ColdWarCover.png' '/resource:work\BlackOpsIICover.jpg,BlackOpsIICover.jpg' '/out:work\PERSEUS.exe' /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Xml.dll /reference:System.Net.Http.dll /reference:System.Web.Extensions.dll '/resource:work\cb-bo2-manifest.json,BlackOpsII.Game.json' '/resource:work\cb-t6-manifest.json,BlackOpsII.Client.json' '.\work\Coldfront.cs' '.\work\BlackOpsIIInstaller.cs' '.\work\Friends.cs' '.\work\GameCatalog.cs' '.\work\PlayerCounts.cs' '.\work\Servers.cs' '.\work\WorldWarIINexaverse.cs' '.\work\ModernWarfareReloaded.cs' '.\work\ModernWarfareInstaller.cs' '.\work\ModernWarfareCounts.cs' '.\work\WorldWarIIAuth.cs' '.\work\GameDetails.cs' '.\work\Mods.cs' '.\work\HostedServices.cs' '.\work\DiscordPresence.cs' '.\work\BattleCatInstaller.cs' '.\work\BattleCatIntegration.cs' '.\work\BattleCatCounts.cs' '.\work\LiveGameCounts.cs' '.\work\VeniceUnleashed.cs' '.\work\VeniceCounts.cs' '.\work\WarsawRevamped.cs' '.\work\WarsawCounts.cs' '.\work\MarneCounts.cs' '.\work\MarneInstaller.cs' '.\work\KyberInstaller.cs' '.\work\KyberCounts.cs' '.\work\KyberServerCounts.cs' '.\work\ClientServerLists.cs' '.\work\XDefiantInstaller.cs' /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /reference:System.Security.dll
} finally {
    if ($hostedResource.Count) { Remove-Item -LiteralPath $config }
    if ($presenceResource.Count) { Remove-Item -LiteralPath $presenceConfig }
}
if ($LASTEXITCODE) { exit $LASTEXITCODE }
$t=Join-Path $PWD ('work/test-' + [guid]::NewGuid())
$probeDir=Join-Path $t 'probe'
New-Item -Path $probeDir -ItemType Directory -Force | Out-Null
$probe=Join-Path $probeDir 'LaunchProbe.exe'
$hashResources = @(Get-ChildItem work/bo2-hash -Filter *.dll | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" })
$gameResources = @(Get-ChildItem work/game-assets -File | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" })
& $csc @hashResources @gameResources /nologo /target:winexe "/out:$probe" '.\work\LaunchProbe.cs'
if ($LASTEXITCODE) { exit $LASTEXITCODE }
$arguments = '--self-test "{0}" "{1}"' -f $t,$probe
$p=Start-Process -FilePath (Join-Path $PWD 'work/PERSEUS.exe') -ArgumentList $arguments -Wait -PassThru -WindowStyle Hidden
if ($p.ExitCode) { exit $p.ExitCode }
Get-Content (Join-Path $probeDir 'launch-verified.txt')
$t

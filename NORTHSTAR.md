# Titanfall 2 / Northstar — 1.0.71

Titanfall 2 is immediately before Infinite Warfare in the Library. Its client label is Northstar. The cover, featured backdrop and logo use the original Titanfall 2 Steam artwork.

## Setup and Play

Setup offers:

- **Download the game:** opens the requested [Titanfall 2 EA page](https://www.ea.com/games/titanfall/titanfall-2). PERSEUS does not provide the paid base game.
- **I already have the game installed:** select the completed folder containing `Titanfall2.exe`, `r2` and `vpk`. Link an existing Northstar client or download/install the latest stable official Northstar release with the existing progress bar, pause/resume, cancel and retry controls.

Play starts `NorthstarLauncher.exe` with the game folder as its working directory. Normal game ownership, EA/Steam sign-in and Northstar access checks remain in effect. No player credentials are collected or authentication parameters overridden. An Update / repair Northstar action is available on the game page. Close the game and Northstar before installing or updating.

The official release metadata must provide an expected package name, canonical R2Northstar/Northstar GitHub URL, bounded size and SHA-256 digest. Downloads resume using validated HTTP ranges; incomplete transfers retain downloaded bytes. Checksum failures discard the corrupt partial package. ZIP inventories, required runtime files and safe destination paths are checked before installation. Replaced files are backed up under `<game>/.perseus-northstar/backups/`. The base `Titanfall2.exe`, `r2` configuration, custom mods outside the official package, profiles and save data are preserved. Interrupted installs retain a marker that blocks Play until setup/repair completes.

## Live count and Servers

The green **Live player count** badge sums the deduplicated `playerCount` values from [Northstar's public master-server feed](https://northstar.tf/client/servers). It is Northstar's reported public-server population, not Steam concurrency, vanilla matchmaking or players merely running PERSEUS. No extra orange launcher count is fabricated, and the badge has no tooltip. Failed/invalid observations display unavailable rather than an invented zero. A valid empty feed represents zero. Counts refresh through the existing approximately 30-second polling workflow; readings older than 90 seconds are unavailable.

Titanfall 2 is in Servers without requiring game setup first. Listings display reported names, maps, playlists, regions, players and capacities with the existing search, filters, favorites and sorting. Northstar color codes are stripped. Server IDs are opaque identifiers; PERSEUS does not probe them as IP addresses or invent latency measurements. Its overview badge shows server count. Requests share a 15-second cache to avoid duplicate feed traffic.

**Open** starts the configured Northstar client, or opens setup when needed. Select the server in Northstar's native browser and complete normal authentication/password requirements. PERSEUS does not claim a direct native join operation or a successful game connection.

## Verification

37 focused checks passed with the real official v1.31.16 package and public master-server API:

- Release identity, URL and digest validation; malformed server records/counts rejected; duplicates removed; real empty list accepted.
- Actual official package installed into an isolated temporary game folder. Required native client and core mod files verified; custom mod settings and base game fixture left unchanged; original replaced files backed up exactly.
- Reinstall avoided redundant backups. Canceled setup preserved the existing ready installation. Native launch path, working directory and absence of authentication overrides checked.
- Production installer resumed a real GitHub package from a one-megabyte partial file, verified SHA-256, installed it, and removed the completed partial file.
- Real Library card/client label and live badge rendered. The actual Servers page loaded its public listings and filled the available page width. Screenshots and API observations retained in the build's evidence folder.

The observed feed returned 80 servers and 19 players in the final focused run; these are a dated test observation, not fixed values in the UI.

Audited official package: `Northstar.release.v1.31.16.zip`, 107,271,672 bytes; SHA-256 `E491AD232B35AAE4C5904EC58D900AE9B308A07CC7A9C5016F662AB508FD1DE0`. Updates fetch official stable metadata rather than being permanently pinned to that version.

**Native Titanfall 2 gameplay and joining a live server have not been tested.** The automated installation used a temporary fixture containing inert base-game marker files, not the user's real game installation. Native launch configuration was inspected without executing Northstar against that fixture.

## Build and tests

From the repository root:

```powershell
./work/build.ps1
powershell.exe -NoProfile -STA -File work/NorthstarTests.ps1 -Live -Package C:/path/to/Northstar.release.v1.31.16.zip
powershell.exe -NoProfile -STA -File work/ModManagementTests.ps1 -Live
```

The Northstar script creates isolated game, download and profile fixtures under the Windows temporary directory. The package argument requires the audited hash above and does not execute its contents. `-Live` tests actual public requests; it also performs the production resumable download when the package is supplied.

The executable remains small. Including Titanfall 2, Halo 2 and Bad Company 2 artwork, the current content pack contains 139 resources (43,558,840 bytes). The v1.0.71 pack must be published with the next release because older packs do not contain the new artwork. The local candidate includes `PERSEUS-content.zip` beside its EXE for first-run import; existing profiles and game installs remain separate.

## Sources

- [Northstar installation and ownership requirements](https://docs.northstar.tf/Wiki/installing-northstar/manual-installation/)
- [Official Northstar releases](https://github.com/R2Northstar/Northstar/releases)
- [Native server browser](https://docs.northstar.tf/Wiki/using-northstar/server-browser/)
- [Atlas repository documentation](https://docs.northstar.tf/Wiki/development/repositories/atlas/)
- Artwork: `https://shared.fastly.steamstatic.com/store_item_assets/steam/apps/1237970/library_600x900.jpg`, `library_hero.jpg` and `logo.png` from the same official Steam app directory. Original bytes retained.

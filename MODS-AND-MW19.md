# Mods and Modern Warfare (2019) — 1.0.69

For the 1.0.71 changes, see [COMMUNITY-CLIENTS.md](COMMUNITY-CLIENTS.md). Cold War's badge is removed and MW19 now uses CoD Reloaded server-player totals instead of SteamCharts. The descriptions below record the original 1.0.69 release.

## Behavior

Modern Warfare (2019) now appears in Servers. The browser reads CoD Reloaded's actual ready sessions, deduplicates endpoints, and displays the reported map, mode, player count and capacity. Unknown values remain unknown. The source does not supply server names, regions or ping, so unnamed sessions use their endpoint. Refresh, searching and existing server filters apply. Open starts the configured MW19 client, where the player selects the server; direct native joining is not implemented. Library Live player count remains the separate SteamCharts feed.

Mods uses CB's live Workshop/community catalog, including archive-packaged entries. Search, game/category filters, sorting, paging, descriptions, previews and coming-soon status are supported. Modern Warfare Remastered and MW2 Campaign Remastered have been added to the game picker. Existing Battlefield and KYBER client-managed mod pages remain.

Install a game or link its existing installation first. Close the game before installing, updating or removing mods.

- Community catalog: download the listed files or ZIP members, validate sizes and XXH3 checksums, install dependencies, save ownership receipts and back up replaced originals. Split archives and resumable transfers are supported. Pause, Resume, Retry and Cancel are provided.
- BO3 Workshop: bootstrap Valve's official SteamCMD, download public items anonymously, validate Steam's fresh success result, installed-item size and publisher identity, and copy to the author's native mods/usermaps folder. Required Workshop items install first. Restricted/private/ownership-required items display an error and retain the Workshop link; no access checks are bypassed.
- Installed: browse files, check for updates, update/repair and uninstall managed items. An interrupted installation appears incomplete. Edited files are preserved during uninstall; matching owned files are removed and backed-up originals restored.
- Import: copy author-provided folders or ZIPs into the client's supported mods/usermaps location. COD1, United Offensive and COD2 support catalog installs only, matching CB's capability list. Ghosts, Advanced Warfare and MW2CR do not offer a usermaps import destination.

Select/load the installed mod through the game's own supported menus. Installing content does not verify that every mod is compatible with every client build. Native game loading of newly installed mods has not been tested in this phase. PERSEUS-managed game/client files are protected against mod replacement; a conflicting entry reports an error instead of overwriting those files.

## Catalog snapshot

The live catalog returned the following totals during validation. These are catalog entries, not guaranteed playable mods or a fixed bundled inventory.

| Game | Entries |
| --- | ---: |
| Black Ops III | 7,382 |
| Black Ops II | 33 |
| MW2 Campaign Remastered | 7 |
| Infinite Warfare | 2 (both coming soon) |
| COD1, United Offensive, COD2, COD4, MW2, Ghosts, Advanced Warfare, MWR, World at War, Black Ops, MW3 | 0 each |

No substitute/demo items are inserted when a game's catalog is empty.

## Validation

- Full embedded launcher UI/launch regression suite: passed, exit 0. Includes MW19 in the client-server browser checks.
- `powershell.exe -NoProfile -STA -File work/ModManagementTests.ps1 -Live`: 37 checks passed, including all 15 real catalog feeds, production MW19 fetching, invalid/malformed counts and paths, import/update/original restoration, modified-file preservation, interrupted receipt recovery, version persistence, and actual installed-mod control rendering.
- Real community CDN file: MW2CR Special Ops `aitype/enemy_juggernaut_arab.gsc`, 1,240 bytes, XXH3 `794C26D3FBCFC1BD`; install and repair verified in an isolated temporary game folder. Uninstall restored the original fixture file.
- Real split-transfer resume across a part boundary: passed against the CB CDN.
- ZIP tests: only manifest-listed members extracted; unsafe member paths rejected; edited files retained on uninstall.
- Real Valve SteamCMD test: BO3 Workshop item `3858001775`, 7,407 bytes, three files, native folder `zm_early_runners`; download, installed manifest, publisher ID and copied content verified in an isolated temporary game folder.
- Live MW19 feed returned five ready servers. Counts, maps and modes were saved as source evidence; no actual server connection was claimed or tested.

Tests did not install mods into the user's real game directories. No native gameplay compatibility claim is made from download/copy tests alone.

The existing window restoration regression needed a bounded message-pump wait for Windows to finish restoring a minimized window. Its original assertions remain intact.

## Build and storage

From the repository root, run `./work/build.ps1` for compilation and the full embedded suite, or add `-CompileOnly` to compile only. .NET Framework 4.x and Windows Forms are required. The new source files are ModManagement.cs, ModCatalogInstaller.cs, ModTransfer.cs and SteamWorkshopInstaller.cs. ModManagementTests.ps1 is a separate isolated validation script.

Receipts, original backups and partial downloads are under `%LOCALAPPDATA%/Coldfront/mods/<game>/<item>`. SteamCMD and its diagnostic log are under `%LOCALAPPDATA%/Coldfront/tools/steamcmd`; the latest process output is `last-download.log`. Imports keep their source archive/folder unchanged. Canceling a transfer retains resumable data. ZIP import staging is retained in the item's private cache.

The executable reuses the unchanged v1.0.68 content pack/cache. Cold War's browser-based MyAirBridge download and linked T9 Play flow are unchanged.

## Reviewed CB sources

- [Mod capabilities and UI workflow](https://github.com/CBServers/cb-launcher/blob/main/src/launcher-ui/assets/js/core/mods.js)
- [Catalog worker and API](https://github.com/CBServers/cb-launcher/blob/main/worker/workshop/src/index.js)
- [Catalog installer](https://github.com/CBServers/cb-launcher/blob/main/src/launcher/mods/catalog_installer.cpp)
- [Mod transfers](https://github.com/CBServers/cb-launcher/blob/main/src/launcher/mods/mod_download.cpp)
- [SteamCMD workflow](https://github.com/CBServers/cb-launcher/blob/main/src/launcher/mods/steamcmd.cpp)
- [Installed mod storage](https://github.com/CBServers/cb-launcher/blob/main/src/launcher/mods/mod_store.cpp)

This implements the catalog/install/update/import workflow using PERSEUS's existing Windows Forms UI. It does not reproduce CB's interface, automatically discover all existing Steam subscription libraries, or add per-mod game-launch flags.

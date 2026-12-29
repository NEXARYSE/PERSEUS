# Community clients, server browsing and counts — 1.0.72

## Included changes

- Halo 2 / Project Cartographer is after United Offensive, using Halo 2's original 2004 release year. Battlefield: Bad Company 2 / Project Rome is after Modern Warfare 2, using its 2010 release year. Titanfall 2 remains immediately left of Infinite Warfare. Other Library ordering is preserved.
- Cold War has no player-count badge or count polling. Its regular T9 setup/link/Play flow remains unchanged.
- MW19's **Live player count** comes from CoD Reloaded's ready public server records, not SteamCharts. Validated counts are summed once per endpoint. Missing/invalid totals become unavailable; a genuine zero stays zero. No minimum/baseline is added. Stale results expire after 90 seconds. The badge has no tooltip; the orange launcher badge only appears when its separate source provides a value.
- Every one of the 29 Library games appears in Servers. Browsing public listings does not require setup, and the game-page Servers action opens PERSEUS's browser before installation. Only Play/Open requires a client installation.
- Cartographer has a public session list; Rome/Bad Company 2 and VU/Battlefield 3 use bflist's public listings. These bflist feeds have incomplete coverage, prominently disclosed above the table. Rome's Library count is a reported minimum, displayed with `+`; it is not presented as the complete player population.
- Cold War/T9, MW2 Campaign Remastered and Project BO4 have no supported public multiplayer feed in this integration. The CB BO4 listing request returns HTTP 400. Their server pages explicitly explain the limitation; no matches or player counts are fabricated. Other upstream outages remain visible as refresh errors.
- Supported mod resources were added for Northstar, Cartographer custom maps, Rome/BFBC2 Toolkit, regular T9 Mod Manager, S2x, Project BO4/Shield mods and HorizonMW. There are 27 titles in Mods. Existing CB catalog installs, updates/repair, imports and uninstall remain. The seven added resource pages link the appropriate project tools/catalogs and known folders; they clearly identify manual/native-tool installation rather than claiming PERSEUS automatically installs those mods. MW19 and XDefiant are omitted from Mods because a compatible mod installation workflow was not verified.

## Project Rome setup

Select the completed, owned Bad Company 2 installation with `BFBC2Game.exe` and `Dist`. The required game version is R11 / 795745; Visual C++ 2010 x86 is required by the original game/client. PERSEUS downloads the official Rome client and installs `dinput8.dll` beside the original executable. Play starts `BFBC2Game.exe`; sign in inside the game with the normal Emulator Nexus/VU account. PERSEUS does not create accounts, handle passwords or alter account security.

The old forum download URL no longer works. The verified current official package is:

- URL: `https://veniceunleashed.net/files/rome.zip`
- Build: 914; archive: 539,682 bytes
- SHA-256: `89C62FD6B7A7756958FCD8CB3325DFC942448FDEA7CAD72E429E436CDDD1F088`
- XXH3: `F3587579994B2B62`

Bad Company 2 is no longer sold through its former storefronts. The setup help option opens the official Project Rome instructions for an existing library/disc installation; PERSEUS does not supply the base game.

## Project Cartographer setup

Select Halo 2 for Windows Vista with `halo2.exe` and `maps`, updated through its official updater to `1.00.00.11122`. The MCC version is a different game and is not supported by this setup. PERSEUS installs the verified official manual client package, including the native `xlive.dll` and its packaged resources. The original `halo2.exe` is not modified. Play starts the original executable with the game folder as working directory. Create/sign into a Cartographer account through the normal native menus.

- URL: `https://www.h2maps.net/Cartographer/Installer/manual_update/cartographer_manual_update.zip`
- Audited archive: 158,853,511 bytes
- SHA-256: `BEB7C40DF1CCEFB15172ED19949CE50020A69F9F00A431E163B4701F3E5B2C1D`
- XXH3: `7E802E3AEB533C63`

The Halo 2 **Download the game** option opens the requested installer torrent: `https://www.h2maps.net/Cartographer/Installer/h2pc_installer_2.1.zip.torrent`. Its downloaded metadata names a single `h2pc_installer_2.1.zip` payload of 3,244,480,695 bytes. PERSEUS opens this link externally; a BitTorrent application is required. Download, extract and run the installer, then return to **I already have the game installed**. There is no built-in torrent engine or claimed in-app base-game progress. The metadata was inspected; the payload was not downloaded or executed for this test.

Game ownership requirements and native access checks are preserved. Native client updates/sign-in remain the project's responsibility; the PERSEUS repair action uses the audited package. If an upstream package changes, verification fails until its new version is reviewed.

Halo 2's featured slide uses `work/game-assets/halo2.featured.jpg` and the native text title **Halo 2**, without the Cartographer-branded logo/background. The Library's client label remains Project Cartographer. The replacement is the existing Raptor040 Halo 2 wallpaper archived at https://halo.bungie.org/wallpaper.html?image=halo-2-background.jpg (image: https://halo.bungie.org/wallpaper/h/halo-2-background.jpg), copied unchanged. The built-in image edit was attempted with the prompt to remove only PROJECT CARTOGRAPHER and its divider while preserving the HALO 2 title and blue scene; the image service rejected it, and no generated image was used.

## Installation safety and recovery

Both clients use the existing resumable transfer/progress system. Packages must match their pinned size, XXH3 and SHA-256. ZIP inventories and destination paths are validated. Client installation is blocked while the game is running. Existing replaced files are backed up under `<game>/.perseus-community/<client>/backups/`; unchanged files are reused without redundant backups. Native game executables and user settings/profiles are preserved. Interrupted installs retain an `installing` marker and block Play until repair completes.

The game-page **Update / repair** actions perform the same verified client installation. They do not repair or download the paid base game. No game security interception or direct native session joining is implemented. Server-row Open launches the configured native client, where the user selects the server and completes normal access requirements.

Rome readiness verifies the known client DLL, with cached checks keyed by file timestamp; an unrelated `dinput8.dll` does not count as Rome. Cartographer readiness also requires its packaged shared-map resource, so a generic `xlive.dll` alone is insufficient.

## Verified tests and limits

The focused community suite validates both real official packages in temporary inert game fixtures, backup preservation, idempotent reinstall, interrupted-install recovery and launch configuration. It checks actual Cartographer, Rome and VU listings before setup; all-game Servers coverage; supported Mods pages; release ordering; Cold War badge removal; MW19 ready-server totals, true zero, invalid/missing data, staleness, tooltip behavior and hidden unavailable launcher counts. Native client binaries were not executed against those fixtures.

The full launcher suite now selects its COD2 count fixture by game ID rather than its previous hard-coded Library position, which changed when Halo 2 was inserted. All original assertions are retained. Screenshots and stripped public listing observations are included in the build evidence. Cartographer connection/invite data is ignored and is not used to authenticate or join.

**Native gameplay and successful server joining with the new clients remain unverified.** Installation/launch configuration and public browser tests are not substitutes for playing a match with an owned installation.

Run from the repository root:

```powershell
./work/build.ps1
powershell.exe -NoProfile -STA -File work/CommunityClientsTests.ps1 -Live -Packages C:/path/to/audited-package-directory
powershell.exe -NoProfile -STA -File work/ModManagementTests.ps1 -Live
powershell.exe -NoProfile -STA -File work/NorthstarTests.ps1 -Live -Package C:/path/to/Northstar.release.v1.31.16.zip
```

The community package directory must contain the audited `rome.zip` and `cartographer.zip`. Tests create unique temporary game/profile fixtures and retain their evidence. First local startup can import the included `PERSEUS-content.zip`. Publish the new v1.0.71 content pack with the EXE: it contains 139 resources including the new artwork, and older packs cannot satisfy its pinned inventory.

## Public sources

- [Current Rome download](https://veniceunleashed.net/downloads), [Rome setup](https://veniceunleashed.net/project-rome)
- [Cartographer manual package and owner installation resources](https://cartographer.online/), [native setup instructions](https://www.halo2pc.com/install/)
- [Cartographer public session browser](https://cartographer.online/serverlist/) — only public display fields are parsed from the embedded JSON; session invite information is ignored
- [bflist BC2 endpoint and coverage](https://bflist.io/api-endpoints/v2/battlefield-bad-company-2/), [VU endpoint and coverage](https://bflist.io/api-endpoints/v2/venice-unleashed/), [cursor pagination](https://bflist.io/api-endpoints/v2/)
- [Northstar mods](https://thunderstore.io/c/northstar/), [Halo custom maps](https://www.h2maps.net/), [BFBC2 Toolkit](https://community.veniceunleashed.net/t/tool-bfbc2-toolkit/297)
- [T9 Mod Manager](https://github.com/FanaticSoftware/T9ModManager), [S2x/AlterWare](https://alterware.dev/), [Shield-compatible Enhancement Mod instructions](https://github.com/NotNierPea/T8-EnhancementMod), [HorizonMW client](https://github.com/HorizonMW/HorizonMW-Client)

Halo artwork uses the official Cartographer package's `Square150x150Logo.png`, `steam_gridview.png` and the project's `https://www.halo2pc.com/theme/navbar/H2_Logo_PC.png`. Bad Company 2 artwork uses Steam app 24960's `library_600x900.jpg`, `library_hero.jpg` and `logo.png`. Original artwork bytes are preserved.

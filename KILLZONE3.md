# Killzone 3 — PERSEUS 1.0.45 local-game setup

Version 1.0.46 download integration: the user-supplied Vimm mediaId 14617 link is connected to Download the game, the normal installation-location/component dialog, and the shared progress/pause/retry bar. The source is tokenized; automated checks received HTTP 400, while the user reports browser downloads work. No bypass is attempted. The installer validates the 43,510,701,520-byte 7z against the user's downloaded archive SHA-1 `7EF21DF0ED8EE547FD575E200394C591FBD64021`, extracts only the single ISO with path/link checks, verifies its 44,942,688,256-byte size and BCUS98234 metadata, and registers it in the selected installed RPCS3. Download failures keep partial data and report the host rejection. A fresh successful download through PERSEUS remains unverified. Users still supply installed RPCS3/firmware and their own RPCN account.

Version 1.0.46 player badge: PS Rewired's public rooms endpoint for application 23044 provides the summed room player counts. The EU endpoint is used with US fallback (the regions are not added together, avoiding duplicate mirrored data). Genuine zero remains visible, unavailable is distinct from zero, and the last verified value is cached with a stale marker during outages. Live endpoint and parser/invalid-data tests passed; the live count was zero at validation. Counts refresh every 30 seconds while the library is visible.

The Killzone 3 card appears immediately before Modern Warfare 3. The working build now offers Setup using the standard existing-game/download choice dialog. Users select their own BCUS98234 ISO or the PARAM.SFO inside an extracted PS3_GAME folder, then their installed rpcs3.exe. No base-game download is offered.

Setup requires RPCS3 with Sony firmware already installed and RPCS3 closed. It validates the game's title ID, backs up modified configuration files, enables recursive library scanning, registers the game in games.yml while retaining other titles, and configures the per-game Connected/RPCN/PS Rewired DNS settings. RPCN credentials are never copied or changed. Play repeats registration before launching RPCS3 with the per-game configuration. Users still install RPCS3/firmware and the game update and create their own RPCN account; those steps are not automated in this build. Linking alone does not verify successful online admission.

The recursive scan setting is required for nested ISOs under RPCS3's games directory. With it disabled, refresh removed BCUS98234 immediately after Add ISO Games had added it. This was reproduced in the local log; enabling recursive scan made the game visibly appear as Disc Game, version 01.14.

Validation: full launcher build/self-test and work/test-killzone3.ps1 pass. Registration checks cover preservation of other titles, quoted paths, idempotence, duplicate rejection, scoped settings changes, and recursive scanning. The ISO metadata reader was also tested against the user's actual ISO and returned BCUS98234. Version 1.0.45 distributes the setup integration through PERSEUS's release feed.

All four user-supplied images are embedded unchanged:

- `killzone3.png`: library cover, from `cfc8e62fb3556624c35f6386cc084136.png`.
- `killzone3.hero.jpg`: featured background, from `thumb-1920-121929.jpg`.
- `killzone3.logo.png`: featured logo, from `dba630fbd45c202861245a5c119dcdd7.png`.
- `killzone3.icon.png`: installed-game sidebar icon, from `256x256.png`. The sidebar selection uses this resource when game installation support becomes available; the card currently cannot become installed.

Separate local emulator setup: RPCS3 0.0.44-20783 is installed at `D:\RPCS3`, with Sony firmware 4.93 and the BCUS98234 01.14 update. The user-provided ISO finished extraction (44,942,688,256 bytes); the library now visibly lists Killzone 3. RPCN account creation was confirmed by the user; PS Rewired settings are saved. Player 1 uses XInput Pad #1. Successful online joining remains unverified.

Compilation and existing launcher checks passed. All four embedded resources were verified against the supplied files. The local 1.0.44 desktop launcher opened successfully and displayed Killzone 3 before Modern Warfare 3 and XDefiant after Vanguard; WWII and XDefiant retained their installed state. Featured descriptions for Vanguard, MW2019, Cold War, XDefiant and Killzone 3 now use the other games' concise gameplay style.

Release artifact: `outputs/PERSEUS-1.0.44/PERSEUS.exe`, SHA-256 `C7333F2254191FBFB90C71552E19E0E14F0DD167B32CCE2A90AD84148B38240A`.

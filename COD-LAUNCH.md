# Call of Duty client preparation

Play now checks the current CBServers client manifest and verifies every client file before launching CoD 1, United Offensive, CoD 2, CoD 4, World at War, MW2, MW2 Campaign Remastered, Black Ops, MW3, BO2, Ghosts, Advanced Warfare, BO3, Infinite Warfare, Modern Warfare Remastered and BO4. Missing or changed files are downloaded and checked by size and checksum. Existing changed files receive the installer's original-file backup. Full game depots are not rehashed on every Play.

Each operation resolves the upstream GitHub revision once, reads manifests from that immutable revision, and downloads matching normal or Git LFS payloads from that revision. A failed update check, repair, or cancelled operation does not launch the game. Retry retains the intended game mode. Games and clients must be closed during repair. Offline launch requires reconnecting for verification.

The game page lists prerequisites and offers Repair client separately from full Verify files. Player names are passed using each supported client's argument syntax; Plutonium keeps its signed-in account identity, and AlterWare campaign launchers retain their own launch conventions. BO4 also prepares the empty current-user Battle.net registry key used by CB, preserving existing values. BO4 and MW2 Campaign Remastered accept CB's additional launcher executable variants when linking an existing installation.

HorizonMW has no live client-manifest feed in CB. Its executable is checked against the bundled release, including PERSEUS's recognized settings variant. Its map assets are not rehashed on every launch. MW19 continues its existing CoD Reloaded preparation/native update flow. WWII and unavailable Cold War support are unchanged.

Validation: `work/build.ps1` compiles and runs the launcher self-test. Run `powershell.exe -NoProfile -File work/test-cod-prelaunch.ps1` for live retrieval and validation of all 15 supported client manifests, immutable payload URLs, name arguments, aliases, prerequisite listings, missing/corrupted-file repair, backups, reuse of valid files and cancellation. The repair fixture uses real upstream Lua data; no game or third-party client executable runs. `work/test-bo4-client.ps1` retains the bundled-manifest regression checks. These tests do not establish that the reported BO4 runtime crash is fixed on the affected player's computer.

## MW19 / CoD Reloaded 1.2.7

The bundled MW19 launcher is now 1.2.7.0. Its existing `--mw2019` integration selects Modern Warfare after startup; ordinary startup without this flag retains the native default. The patch script verifies the source executable's SHA-256 and checks that only the startup constructor changes. The runtime DLL is unchanged. Original 1.2.7 and known previous bundled launchers migrate with executable backups, preserving configuration, access checks and game profiles. Unknown future native versions remain untouched.

Validation: build/self-test; fresh setup; migrations from original 1.2.7 and PERSEUS's corrected 1.2.6; settings/profile preservation and repeat-deployment checks. The installed corrected 1.2.7 client was opened with the production start information and visually confirmed on the Modern Warfare page with eight MW19 servers.

# WWII integration: 1.0.22

## Cod Reloaded handoff: 1.0.43 (current)

The supplied `Cod.Reloaded.exe` is a 436,224-byte .NET launcher, version 1.1.0.0, not a replacement native S2x game executable. Original SHA-256: `69005A18E16951B0F91171138B4E3271D7963B29B947443E4DABF69A13F08EAB`. Inspection found that it reads `game_folder=` from `config.txt` beside itself, lists servers and starts the linked folder's `s2x.exe` on Join. It does not support a game-path or mode command-line argument. PERSEUS now opens this supplied launcher from WWII Play; Multiplayer/Zombies selection happens on its server cards. PERSEUS still installs/repairs the required native client and base game.

With explicit user approval, its single UTF-16 `-profile default` literal was replaced by an equal-length string of spaces. Every other byte is unchanged. Patched SHA-256: `57A0148258ED77165F86E0215EC05404230FE01804EC195EAC32E6371F169578`. This removes the known named-profile selection regression without editing any profile files. The source download is unchanged. The managed copy is embedded as a launcher resource and deployed under `<WWII>/.perseus-clients/cod-reloaded/Cod.Reloaded.exe`. External self-updates can change that copy; PERSEUS verifies and restores its approved pinned copy before each opening. This does not disable the supplied launcher's update prompts.

PERSEUS atomically writes the linked absolute game directory into the adjacent config, preserving other settings and backing up replaced files. It does not modify the global CodReloaded config or S2x profile selector. Existing native S2x/supporting assets remain necessary. Legacy PERSEUS browser-filter overlays are retired before handoff; session rules and server choices are then handled by Cod Reloaded.

Reports that 1.0.42 unlinked WWII are not confirmed from other users' settings. That release changed XDefiant setup only. This PC still has its saved `ww2` placement pointing to `D:\World War II`. A readiness issue was identified: requiring `s2x.exe` to exist made a saved base installation appear uninstalled when the client was absent. Readiness now recognizes the base-game executable independently, with existing incomplete-install markers still honored; Play repairs the client rather than requiring a full base-game download. No arbitrary drive scan, profile reset or saved-path deletion is introduced. This does not recover a path that was actually erased; users whose settings no longer contain it must link the existing folder once.

Validation: Windows compilation/full launcher self-test passed, including saved WWII placement across reload, missing-client readiness and incomplete-install checks. The exact-package test passed for all 39 native files, client-only installer and manifest-only deployment; all three launch descriptors point to Cod Reloaded; config backup/idempotence, preservation of custom options/profile selector, exact single-literal patch and native join arguments were checked. The actual supplied launcher was opened on this PC and visibly showed `GAME LINKED: D:\WORLD WAR II` and 20 servers online. No Join/gameplay test was performed. Release artifact: outputs/PERSEUS-1.0.43/PERSEUS.exe, SHA-256 0D693BEF74B147F886C926396A225C783FDDF13BC0397F4168D7791D045376A8.

## Profile-selection correction: 1.0.34

Version 1.0.33 copied upstream's `-profile default` argument without its associated profile migration. This could open default instead of an existing selected named profile and appear to reset progress. It was a launch-selection regression, not a new profile deletion routine. Current direct Play omits that override and lets S2x use its saved selection. Preserve this fix during later imports; copying the upstream runtime does not require adopting its separate profile/reset policy.

Local investigation found `profiles/profile.txt` still set to `nexaryse`; the named profile's progress files remained present and default had recent game writes. The user closed WWII, then all profile files and the selector were backed up before applying the fix. No profile files or stats were edited, deleted or merged. Other users of 1.0.33 could encounter the same selection symptom, but their data has not been inspected and recovery must not be guaranteed without evidence.

Windows build/full self-test and exact provider-package/install/deploy tests pass. The three launch configurations and the actual isolated process launch probe now reject any `-profile` override. Native in-game rank/progress has not been rechecked. Artifact SHA-256 `76A3AFC08C27B5249A2A2A64BFF4D77ADD1EEADB148ACEAFF73E8D237CBBAC53`.

## Current architecture: 1.0.33 / direct exact native package

The user clarified that PERSEUS Play must start the game runtime, not a second launcher. The complete 1.0.26 executable was inspected to identify its runtime: `s2x.exe`, 10,740,224 bytes, SHA-1 `9D4258D73A85CA8B5DE9F601453AD1ADD62B8BD0`, with 38 supporting data files. The 40th JSON entry is manifest metadata. All 39 files in the local staging copy matched that source package; active `patches/unlocks.lua` differed because of our earlier override.

The 1.0.33 installer no longer applies that override. Direct Play verifies/repairs the exact native package through the existing manifest installer, deploys only listed data paths, archives recognized old PERSEUS UI/filter overlays, prepares the rules and starts `s2x.exe` with the upstream mode/profile/options. An external launcher in the cache no longer makes WWII appear installed and is never opened by Play. In-launcher installation and verification are restored as well. The cached external executable and its portable settings are left alone, not deleted.

The extracted NexaverseRules.lua template (SHA-256 `0400FA4BAABEFCD3F038798AE54BAD903A7A5043092736D63CE1930C74364F58`) is now included unchanged. Generated rules use the upstream game-local location, while the XP file uses its original global data location. Runtime rules still need dynamic player/feed state; PERSEUS does not have the complete upstream membership/pass flow and does not fabricate its eligibility state. No upstream profile-reset policy was copied. Exact static file/template identity is verified, but full account, join-pass, profile migration, cleanup watcher and completed-match behavior parity is not claimed.

Validation: Windows compilation/full self-test; all 39 exact reference file hashes and sizes; real installer and manifest-only deploy preservation; unrelated staged-file exclusion; original rules template hash; all three direct launch configurations; an actual isolated executable probe demonstrating the runtime process path; existing Lua/native-browser regressions. Native gameplay and lobby admission remain unverified. Applied the manifest-listed package on this PC with S2x stopped, restoring the one differing unlocks.lua and verifying all 39 active file hashes. Profile files were not modified by that application.

Release artifact: `outputs/PERSEUS-1.0.33/PERSEUS.exe`, SHA-256 `18F42E42ACC20F3603C6276377A00FDA8F95CC9BAB1E4F5B516916452CD952E5`.

## Active architecture: 1.0.32 / complete WWII Reloaded handoff

The user's latest instructions explicitly request using his `WWII-Reloaded.exe` and changing installation behavior away from PERSEUS-managed S2x. This supersedes the earlier in-PERSEUS integration choice and the all-community visibility policy. PERSEUS now delegates WWII Install/Setup/Play/Verify/Manage Install to the complete upstream launcher in a separate window, using `--portable` so launcher account/settings data is isolated from PERSEUS. Users link an existing game folder inside WWII Reloaded. No existing game directory or player profile is removed by this code.

The designated HTTPS GitHub update feed is read on every opening. Its metadata must specify the expected executable name, a valid version >=1.0.26, bounded size and SHA-256. The versioned release binary is downloaded with the existing redirect-host/range/size/hash validation and installed atomically under PERSEUS's `ExternalClients/WWII-Reloaded` directory. A valid cache is reused; stale/corrupt binaries are replaced after verification. The executable is run normally with its own window, not hidden and not renamed S2x. There is no legacy direct-installer/game-launch fallback. Missing network/feed produces an error rather than silently launching an unverified/stale build.

Before handoff, recognized PERSEUS-managed rules, legacy filter and XP script are moved from their active global/staged locations to `.perseus-retired/<unique id>` backups. Exact known resources (ignoring newline convention) or the specific PERSEUS rules header qualify; unrecognized files remain untouched. Other scripts, user favorites and player profiles are preserved by PERSEUS. WWII Reloaded itself retains its publisher's profile migration, sign-in and update behavior. PERSEUS does not copy OAuth tokens, obtain a pass itself or bypass the upstream access checks. The published upstream gate remains HTTP, and its HTTPS request fails; using the full upstream program delegates that behavior rather than claiming a secure in-process authentication integration.

Recorded source is tagged release 1.0.26/build 14, commit `71278af9656dd377163193c5fd99f61b6ef5425e`, asset `WWII-Reloaded.exe`, verified SHA-256 `F48B1DB9361D133137D9DB418CAC6F740DFA4F5F3A7F4E20AA124EB0A8343992`. Runtime rules/XP/native manifest/game-file rows/mirrors are unchanged from 1.0.25. PERSEUS's browser again reads only the dedicated Nexaverse feed. The upstream runtime inspected contains its Nexaverse-only browser policy; subsequent external updates are publisher-controlled.

Validation includes the Windows build/full self-test and catalogue route configuration, real HTTPS binary download/hash verification, valid-cache reuse and corrupt-cache repair, malformed/old/misnamed feed rejection, managed-script retirement/backups/idempotence and fixture profile/unrelated-mod preservation. Native-model Nexaverse-only and legacy runtime interpreter tests pass. No execution of the external program, live Discord login, game installation or match join is claimed.

## Current visibility policy: 1.0.31

The user requested all WWII communities, reversing Nexaverse-only visibility. Preserve this local policy during future upstream imports. Both visibility restrictions were removed: the legacy native model filter is replaced by a no-op managed script, and the imported snapshot merge preserves every native server row. Existing native filters, favorites, HQ/mode classification and sorting remain responsible for presentation. The runtime still seeds dedicated Nexaverse rows by mode without replacing measured online native rows. The native join function and the restricted fallback command are unchanged.

PERSEUS's list and WWII player totals now use merged public S2x discovery plus the dedicated Nexaverse feed, deduplicated by address with public-row precedence. Either source can fail independently without removing the other source's results; both failing produces an error. Public bot counts are preserved. No other community is automatically added to favorites. This expands discovery; it neither authenticates users with Nexaverse nor changes any server's access controls.

Validation: Windows build/full self-test, runtime regressions and updated native model tests pass. Tests cover preservation of unrelated native rows and HQ entries, all-community online/offline favorites, sorting and player/slot filters, public/dedicated deduplication, bot counts and single-source absence. Live combined discovery returned 34 distinct addresses including other communities; the dedicated source returned 19 (18 MP, one Zombies). No native in-game UI or match join was verified for this release. Users must restart WWII through updated PERSEUS to receive the scripts. Released as `v1.0.31`.

## Integration direction confirmed

The user selected keeping WWII inside PERSEUS instead of opening the complete upstream launcher in a separate window. Do not introduce a launcher handoff or claim full upstream parity from imported runtime scripts.

Inspection of the exact 1.0.25 executable and HOW-TO-JOIN release asset confirms additional launcher behavior: Discord membership/timeout checks, OAuth refresh-token handling, a name/IP-bound join pass and profile migration/checks. The upstream documentation requires membership in its Nexaverse Discord server (invite `Uyf7dde4s`), distinct from PERSEUS's configured community invite. PERSEUS's existing Discord identity display does not retain access/refresh tokens and cannot supply this gate flow as-is. No OAuth credentials were read or submitted during inspection.

The release embeds `http://194.156.89.66:27080` as GateUrl. Its join-pass method posts a JSON token/name request to `/v1/pass`. A credential-free HTTPS request to the same host/port failed SSL establishment on this workstation. Do not send Discord bearer tokens over the unencrypted gate or manufacture a pass, membership, match count or reservation. Completing the account integration requires a working HTTPS gate and the provider's authentication contract (supported OAuth application, required scopes, refresh/revocation handling and response schema). Merely displaying a Discord-linked ID is insufficient. Existing account-gate limitations remain explicit; 1.0.30 is a tested runtime-rule update, not a complete copy of the upstream launcher.

## Latest import: 1.0.30

Imported the user-requested [upstream 1.0.25 release](https://github.com/alwaysbeast99-blip/nexaverse-ww2-updates/releases/tag/v1.0.25). Its tag resolves to `9a4c92a31d5f9a2c8902819fc895b3b2fdf8565b`, the same commit as the previous import, but its release executable differs. Downloaded the exact tagged release asset rather than assuming that commit's repository binary was the new version. Source executable SHA-256 `9275F31C304A78C52C604FA476C08FFEB1CC2BC5D8D7757DADDB091DE065BF38`, 26,834,944 bytes, verified against the release's latest.json. It was not executed. Provenance records its release and artifact URLs.

The Lua import adds observed weapon-prestige and division-prestige increase rewards (2 and 3 crates per level gained respectively). It snapshots stats around the original Cac function and rechecks them before issuing giveItem commands. It uses function-identity wrappers and caps each grant at 40 crates. The native S2x manifest and XP script are byte-identical; all 638 game-file rows and mirrors match. Profiles and account integration are unchanged. Upstream's server match limits are outside this launcher/runtime update; no remote server settings were modified.

Windows build/full self-test, WWII interpreter/native-browser-model/live-feed tests and legacy filters pass. New tests exercise observed increments, unchanged/refused actions, native errors, native return positions, duplicate metadata arguments, the grant cap and restored-wrapper idempotence. These do not verify live inventory changes, prestige operations in a native game, reserved-slot access or completed matches. Existing join-pass and post-match duplicate-grant limitations remain. Live feed: 19 online entries (18 MP, one Zombies).

Local artifact: `outputs/PERSEUS-1.0.30/PERSEUS.exe`, SHA-256 `050704A35F99EEDA8EC9C27B301032BBFD969825B84923AC8C947AB428A865E3`. Published through the PERSEUS GitHub release feed as `v1.0.30`. Restart WWII through the updated launcher to deploy these rules.

## Latest import: 1.0.29

Source: upstream commit `9a4c92a31d5f9a2c8902819fc895b3b2fdf8565b`, launcher 1.0.24/build 9 (26,825,216 bytes), feed-verified SHA-256 `872A1D0305605395152D1CC87A5D73790605B15C7AAADC784E43ECC4790F7C27`. Downloaded and inspected without executing that launcher. `ww2-upstream.json` now pins this revision. The native S2x manifest and XP script remain byte-identical, all 638 game-file rows match, and both mirror URLs match.

Imported the prestige tag/Master Prestige badge, prestige-report retry and post-match bonus-crate Lua changes. The new `nv_base_name` template is filled with the user's existing name using the same escaped-data encoding as other Lua metadata. Profile files are not reset or copied from upstream. The prestige chat report is imported; it does not implement the missing Discord/account pass flow. No server configuration, gate data or qualification was fabricated. Reserved-slot access requires the upstream server bundle and valid join-pass integration and is not claimed to work here.

Build/self-test, dedicated feed/native-browser-model/interpreter tests and legacy filter tests pass. New interpreter fixtures cover name injection/escaping, prestige tag thresholds and byte-safe UTF-8 truncation, frontend/Zombies report exclusion, retries and prestige changes, reward eligibility/count limits, duplicate report/cooldown guards and function-identity AAR hook reinstallation. Native inventory changes, server acceptance, actual match completion and earned rewards remain unverified. The imported reward guard tracks the report instance and ten-second elapsed time; it does not persist a unique match ID and therefore is not a durable once-per-match guarantee across reloads or later AAR reconstruction. The live discovery feed reported 19 online rows (18 MP, one Zombies).

Build artifact: `outputs/PERSEUS-1.0.29/PERSEUS.exe`, SHA-256 `B8FE315BF8D5305A8772FA68C46E893C5DAE42A20EACAB83C804C01E66088474`. Published through the PERSEUS GitHub release feed as `v1.0.29`. A WWII restart through the updated launcher is required to deploy the rules.

## Current upstream and 1.0.28

Use [nexaverse-ww2-updates](https://github.com/alwaysbeast99-blip/nexaverse-ww2-updates) as the upstream source for future WWII updates, as requested. Inspect its feed and compare its resources before importing changes; this is separate from PERSEUS's own launcher release feed. Do not replace PERSEUS with the upstream launcher or silently adopt its account/profile reset behavior.

Imported commit `db70c02fa9152c7cdb2d6c96757da56f728b434a`, source launcher 1.0.23, SHA-256 `9E9B98320EE87E022698DD89A46264CF71BEEC7616D1FD971FA11181847FFF4C` (26,813,440 bytes). The downloaded binary matches its feed metadata and was inspected without running it. Provenance is also recorded in `work/game-assets/ww2-upstream.json`.

The 40-entry S2x manifest and XP script are byte-identical to our current resources; all 638 game-file rows also match. Existing mirrors match. The update replaces the Lua rules, retaining the PERSEUS deployment header. Imported changes include deferred lobby votes, corrected class-selection arguments, selection-only class controls during matches, lobby class editing, division/basic training choices, and camo progress/display hooks. These are supplied upstream behavior, not evidence of server-side acceptance or completed native gameplay validation. Existing profile preservation, browser seed generation and account/pass limitations remain unchanged. The live feed currently returns 19 online entries (18 MP, one Zombies), despite upstream release notes mentioning a twentieth server.

Dedicated feed/Lua/native-browser-model tests and legacy server-filter tests pass. New interpreter fixtures verify vote deferral, one-time flush and hub reset, match-context detection, corrected class selection and native error handling, and camo progress fallback. No live match-entry, class-change, voting or camo UI test has been performed for this update. Users need the updated PERSEUS build and a WWII restart through it to deploy these rules.

This local build imports the WWII client rules from the user-supplied Nexaverse launcher and replaces public-feed discovery with its dedicated Nexaverse feed. The user requested publication of this build after the remaining limitations were reported.

Verified on December 23, 2026:

- All 40 S2x manifest entries and all 638 game-file entries match the previous package. The native executable is unchanged.
- The dedicated feed reports 19 online entries: 18 Multiplayer and one Zombies.
- PERSEUS displays 19 of 19 entries. The native in-game Multiplayer browser displayed 17 Nexaverse entries at the observation time.
- Launch through the updated PERSEUS reached the Multiplayer hub. NEXARYSE's existing rank/progression remained present. The hub displayed 100,000 COD Points, the XP badge, and class/supply-drop/HQ shortcuts from the extracted rules.
- Windows build/self-test, dedicated-feed parser/favorites/Lua tests, native-browser-model tests and wallet regression tests pass.

The Team Deathmatch join attempt loaded Market Garden and then returned to the browser. Entry into a playable match was not verified. No explicit rejection reason was found in the checked console-log tail; this does not establish that the join gate caused the return.

The alternate launcher includes a Discord-account check and an HTTP `/v1/pass` request. That account/pass flow, automatic joining and server-confirmed match eligibility have not been imported. No stored credentials were read or transmitted. Existing profiles were preserved instead of importing the alternate launcher's profile-reset behavior. The extracted XP/voting scripts do not, by themselves, prove that server-side progression or voting works.

This release is not a fully verified replacement: the missing account/pass flow and actual match entry remain unresolved. Multiplayer XP awards, completed-match rotation/voting and co-op Zombies still need live validation.

Build: `outputs/PERSEUS-1.0.22/PERSEUS.exe`

SHA-256: `D664AE47D0D0FC0BC8ABAFDB62CD207C345F8E63658D09C44804C585A7576196`

## 1.0.27 browser/join update

Imported the new supplied build's starter-row merge and join fallback. Its S2x/game manifests and XP script are unchanged. PERSEUS now injects validated mode-specific starter rows, bot/human counts, display map names and raw reference IDs into the updated Lua template. Native online rows take precedence, startup-replaced hooks are reinstalled, and native join success is preserved before attempting the fallback command.

The live feed reports 19 online entries. Automated tests include the actual native browser model and pass for sorting/filtering/selection, merged rows, data escaping, mode separation and join command dispatch. There was no new live match-entry test. The earlier account/pass flow remains unintegrated; command dispatch and seeded online status do not prove connection success. Seed ping zero is a placeholder. HorizonMW stock Unlock All/Stats restoration remains enabled.

## 1.0.35 future Discord gate integration

The optional client-side Discord membership and join-pass flow is now implemented. It remains disabled by default pending an owner-supplied HTTPS gate and live verification. See [WWII_DISCORD.md](WWII_DISCORD.md) for the flow, configuration, test evidence and remaining deployment dependency. Runtime/profile behavior is preserved; this is not yet a verified live connection fix.

## 1.0.36 server visibility and separate game policies

WWII now uses the public community server list, excluding Nexaverse names (including color-coded names) and the known dedicated host 194.156.89.66. Its player count uses the same filtered records. In-game snapshot and native model/Favorites views exclude the same entries and preserve community rows; wrappers can reinstall after native startup. No new Nexaverse seed rows or favorites are added. Saved favorites/profile files are preserved. Native community discovery is enabled at launch.

The upstream Lua resource remains byte-identical for provenance, while generated launch rules replace the Nexaverse-only filter and remove its Unlock All dvar/command/menu restrictions. WWII starts with item/loot Unlock All enabled; stock Unlocks controls remain accessible. The optional Discord authorization implementation is retained for future development but no longer invoked by WWII Play, since the targeted Nexaverse servers are hidden.

HorizonMW has the previous tested Unlock All-only policy restored on install/verify and Play. Its Stats editor and Personalization remain accessible. The original supported client is backed up and verified; recognized prior PERSEUS policies are restored before the unlock-only policy is applied. Unknown client versions are rejected without patching. No profile reset or level/prestige changes are performed by deployment.

Validation: Windows compilation/self-test; WWII launcher/native snapshot/native model/Favorites exclusion and Unlocks controls; existing vote/prestige/reward-command tests; exact 39-file runtime/direct-launch/profile-selection regressions; HMW exact policy/backup/profile/repeat-application and Personalization/Stats route tests; migration/restoration tests. Native games were not executed for this change, so no live menu, progression or match-admission claim is made. Restart the game after updating PERSEUS to load the new policy.

## 1.0.37 HorizonMW Stats editor lock

Reinstates the previously tested 1.0.25 HorizonMW policy (patched client SHA-256 6D2D093E324FD07E784D15571DC7D3B5B4FC34993EB1CB308FE34FE3499B969A): Unlock All stays disabled; the Personalization Stats entry receives a disable event, Stats editor routes are blocked, and playerstats level/prestige setters are no-ops. Personalization and its other buttons remain available. This supersedes 1.0.36's deliberate retention of the Stats editor. WWII policies are unchanged.

Validation: Windows build/self-test and HMW policy regression test pass, covering byte-exact deployment, repeat application, verified backup/profile preservation, localized Stats labels, Personalization instance buttons, menu routes, and blocked level/prestige setters. The native UI was not executed for this change; the earlier user-verified policy is restored. All users need the PERSEUS update and a game restart; policy applies on installation/verification and Play.

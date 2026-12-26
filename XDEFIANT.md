# XDefiant / BattleCat integration — PERSEUS 1.0.42

Version 1.0.47 Discord onboarding: XDefiant setup and its game page include Join BattleCat Discord, opening `https://discord.gg/R629rYhCg5`. Discord's public invite API confirmed the invite resolves to BattleCat. A one-time first-Play notice explains that BattleCat Official requires membership and signing in through BattleCat with the same Discord account. Continuing opens the normal BattleCat launcher and remembers only that the notice was seen. PERSEUS does not verify membership itself, automatically join users, request new OAuth scopes, copy Discord tokens, or change PERSEUS OFFICIAL's access policy. The build and existing launcher self-test pass.

Version 1.0.47 server migration: Play now applies the default-server configuration before opening BattleCat, including users whose game was linked before the server change. Setup continues to configure it too. The retired default endpoint `45.94.31.65` is removed, a selection pointing there moves to `185.246.152.87`, and PERSEUS OFFICIAL is added if missing. An existing identity for the new server is preserved; the old host's identity is never copied to a different address. Custom servers, other settings and profile/session files are retained. BattleCat must be closed while settings are migrated, preventing its in-memory settings from overwriting the change. The user's visible old entry was removed through BattleCat's own server-settings UI and the working new server was reselected. Regression fixtures cover old-only and old-plus-new configurations, custom preferences, identity preservation and repeat application.

Version 1.0.46 update: fresh setups now add BattleCat Official at `https://185.246.152.87` alongside PERSEUS OFFICIAL at `https://108.175.1.244`. The local user's old `45.94.31.65` entry was removed from their saved settings, preserving the new server identity and selection. Existing users' unrelated/custom entries and identities are not automatically transferred between addresses.

The XDefiant badge now displays one combined count from both public `/revival/v1/server` endpoints. Each HTTPS request validates the exact previously trusted public certificate SPKI pin and its validity dates; no global certificate-validation override is used. Both counts must be obtained before replacing the displayed aggregate. If either fails, the previous combined count remains marked stale; absent any verified aggregate the badge shows unavailable. Live checks passed for both endpoints (42 + 0 at the time of validation). The source-bound cache and 30-second refresh remain. `work/test-live-counts.ps1 -Live` checks parsers, certificate pins, new setup defaults and actual endpoints.

XDefiant appears immediately to the right of Vanguard (updated for PERSEUS 1.0.44). The library cover, featured logo/background and installed sidebar icon are the four supplied images, embedded unchanged.

## Install and Play

XDefiant now uses the same installation form and Windows folder picker as the other games: blank installation location, required Base Game and BattleCat Client rows, download estimate, available space, Cancel and Install.

1. Click XDefiant → Install and choose a destination. New installations use an empty XDefiant folder. A supported existing Season 3 installation can be reused.
2. PERSEUS downloads the supplied 51,957,340,856-byte RAR, retaining partial data for Pause/Resume and Retry. It verifies the published file size and SHA-1 before extraction.
3. Windows tar.exe lists and extracts the archive into staging. Paths and entry types are validated; the extracted game must contain XDefiant.exe and the Season 3 main_1963 version marker before it is moved into place. Existing unrelated files are not overwritten. Current Windows with a RAR5-capable tar.exe is required; preflight checks for libarchive 3.4 or newer.
4. PERSEUS installs BattleCat's official seven-file client package next to XDefiant.exe, preserving package layout and backups, then adds PERSEUS OFFICIAL (https://108.175.1.244) and BattleCat Official (https://45.94.31.65) to BattleCat settings. A fresh configuration selects PERSEUS OFFICIAL and leaves P2P/hosting off. Existing server selections, identities and preferences are preserved. Localhost is never distributed as a public default.
5. Play opens BattleCatLauncher.exe. The user completes normal Discord consent and clicks BattleCat's Play button. BattleCat handles client updates, the server queue and optional P2P. PERSEUS does not impersonate Discord, bypass a queue or alter server trust checks.

The bottom bar shows downloading, archive verification, extraction and BattleCat setup. Pause/Resume retains the large game download and uses HTTP Range; if the mirror ignores Range, the transfer restarts safely rather than appending duplicate data. Cancellation during extraction removes uncommitted staging while retaining the verified archive. A failed checksum moves the bad cache aside so Retry can fetch a fresh file. Cache/backups remain available after failures. The successful installation removes PERSEUS's compressed archive cache to recover space. Separate browser downloads are never touched.

Download size is about 48.39 GiB plus the client. Extra free space is needed for the extracted game while the archive is present. The installer checks download headroom, but the exact full archive's expanded size has not been measured. Existing game folders are recognized by their executable/version marker, not a complete per-file verification. Repair client reinstalls BattleCat only; it does not verify every game file.

## Sources and pins

- Original supplied source: https://dn710102.ca.archive.org/0/items/xdefiant_20261012/XDefiant.rar
- Installer mirrors (tried in order, rotated on failures): https://ia601606.us.archive.org/6/items/xdefiant_20261012/XDefiant.rar and https://ia801606.us.archive.org/6/items/xdefiant_20261012/XDefiant.rar
- Archive metadata: https://archive.org/metadata/xdefiant_20261012
- Base file size: 51,957,340,856 bytes; SHA-1: 17A3C98A8D6D10148C89EB719A6409221367CAA6. This is the Internet Archive integrity checksum, not a claim of publisher authenticity or malware clearance.
- Official BattleCat project/instructions: https://github.com/BattleCat-Team/BattleCat-Client
- Official base client: https://github.com/BattleCat-Team/BattleCat-Assets/releases/tag/base_release
- BattleCat-Client.zip: 10,855,347 bytes; SHA-256: 6BDCAA5530929F41A57ECD9E80DB9D09CD801938C60182E3C4352AE3DEF38B9C.
- Expanded client: 20,444,937 bytes. Launcher, BattleCat DLL, UPC DLLs, BattlEye launcher configuration, host ZIP and third-party notices.
- Settings schema: upstream client/launcher/src/settings.rs and servers.rs; %LOCALAPPDATA%/BattleCat/settings.json. No session/token files are read or copied. BattleCat is GPL-3.0; PERSEUS downloads the original upstream package and retains its notices, without embedding or rehosting its binaries.

A prior Chrome entry reported a BattleCat virus detection on this PC. That alert is unresolved. A matching checksum establishes provenance, not safety. PERSEUS does not disable scanners, add exclusions, restore quarantined files or bypass security warnings. OS blocks surface as installation failures. The real BattleCat/XDefiant executables were not run for this change.

## Verification and remaining limits

- Windows compilation and launcher self-test pass.
- 30 BattleCat fixture checks: exact package deployment, backups, game/save preservation, cancellation/rollback, both public defaults/idempotence, migration from official-only settings without replacing identities or selections, existing configuration preservation and package validation.
- 25 XDefiant controlled checks: real HTTP pause/resume and byte ranges, ignored/invalid Range responses, 404 fallback and cross-mirror resume after a truncated transfer, checksums/progress, path safety, Windows native extraction using a synthetic game ZIP, followed by official client installation and isolated server configuration. No game/client executable was run.
- The installed Windows tar separately listed and extracted libarchive's compressed RAR5 test fixture. That fixture is not the full XDefiant RAR.
- Shipping-assembly tests check Play routing, exact artwork resources and the shared install form's blank initial path/disabled Install button. Existing WWII/HorizonMW policies are retained.

The supplied base URL returned HTTP 200 with the expected size and byte-range support. The entire 51.96 GB archive has NOT been downloaded/extracted here. Full archive completeness, actual expanded size, full-install success, Discord consent and live match admission remain unverified. Tests are evidence for the controlled pipeline, not an end-to-end production install claim.

## Official-server player badge

The XDefiant Library badge is always visible. It polls BattleCat's public `/revival/v1/server` endpoint alongside the existing 30-second player-count refresh. Only a supported xdefiant-revival protocol response with a valid numeric capacity.active value is accepted; a genuine zero is displayed as zero. No Discord login or token is used.

The last verified count and timestamp are cached locally across restarts. Failed polls retain that value with an amber dot and `*`, and the tooltip identifies it as last verified. Until any valid response/cache exists, the badge displays `—` with an unavailable tooltip. It never substitutes a fabricated zero or global launcher-user count.

Live access from this PC currently fails during HTTPS setup (corrupted/unrecognized TLS frame); an HTTP public-status probe also timed out. Thus a fresh live player number has NOT been verified. No certificate validation or network security settings were bypassed. Consistently live numbers depend on the official status service being reachable. Fixture tests cover count parsing/zero/invalid responses, source-bound cache parsing, a persistent unavailable badge and a visibly stale retained value.

Local setup: existing-install choice now validates and links Season 3 without downloading base files. The download options include Back to return to setup choices. Build and launcher self-test passed. Local D:\XDefiant client installation and official server configuration verified; gameplay and Discord sign-in remain untested.

## PERSEUS OFFICIAL VPS deployment (2026-12-25)

IONOS AlmaLinux 9.9, 2 vCPU / 4 GB plan, public IPv4 108.175.1.244. The control panel identifies the region as United States; no city has been verified. Official BattleCat-Server commit e4cefa345b4ffd14d2a8dbd52067d37f792dc3d8 was compiled with Rust 1.100.1 and Node 26.13.0. Season 3 data pack v7 is installed. The systemd perseus service runs as an unprivileged account and starts on boot.

Name=PERSEUS OFFICIAL, Mode=open, AllowedBuilds=main_1963, MaxPlayers=25, dedicated hosting enabled, Bots=Random, P2P disabled. Twenty-five is the configured admission limit, not a demonstrated load capacity. Matches retain upstream 12-player rules. No Discord authentication is needed for this open-profile server. Profiles are server-specific; local or BattleCat Official progress has not been migrated to the VPS.

Guest firewall permits TCP 443,8443,11000,11001,11005,11006 and UDP 20003; administrative console ports remain closed externally. Matching IONOS game-port rules were approved and added. BattleCat Release 16 on this PC successfully checked the public address and displayed PERSEUS OFFICIAL, Online, 0 / 25, Dedicated and Supported. This confirms launcher/backend reachability, not a completed gameplay or two-PC test.

Dedicated proxy tests: 158 passed. The initial full upstream proxy run had six native peer/NAT-program failures on this VPS; those P2P integration cases are excluded from the dedicated-only run because P2P is disabled. Their original failure log is retained. No claim that the complete upstream suite passed. Runtime credentials, TLS private keys, user profiles and databases are kept outside this repository.

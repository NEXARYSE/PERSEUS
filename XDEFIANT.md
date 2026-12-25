# XDefiant / BattleCat integration — PERSEUS 1.0.39

XDefiant appears immediately to the right of HorizonMW. The library cover, featured logo/background and installed sidebar icon are the four supplied images, embedded unchanged.

## Install and Play

XDefiant now uses the same installation form and Windows folder picker as the other games: blank installation location, required Base Game and BattleCat Client rows, download estimate, available space, Cancel and Install.

1. Click XDefiant → Install and choose a destination. New installations use an empty XDefiant folder. A supported existing Season 3 installation can be reused.
2. PERSEUS downloads the supplied 51,957,340,856-byte RAR, retaining partial data for Pause/Resume and Retry. It verifies the published file size and SHA-1 before extraction.
3. Windows tar.exe lists and extracts the archive into staging. Paths and entry types are validated; the extracted game must contain XDefiant.exe and the Season 3 main_1963 version marker before it is moved into place. Existing unrelated files are not overwritten. Current Windows with a RAR5-capable tar.exe is required; preflight checks for libarchive 3.4 or newer.
4. PERSEUS installs BattleCat's official seven-file client package next to XDefiant.exe, preserving package layout and backups, then adds the official server to BattleCat settings. A fresh configuration selects https://45.94.31.65 and leaves P2P/hosting off. Existing server selections, identities and preferences are preserved.
5. Play opens BattleCatLauncher.exe. The user completes normal Discord consent and clicks BattleCat's Play button. BattleCat handles client updates, the server queue and optional P2P. PERSEUS does not impersonate Discord, bypass a queue or alter server trust checks.

The bottom bar shows downloading, archive verification, extraction and BattleCat setup. Pause/Resume retains the large game download and uses HTTP Range; if the mirror ignores Range, the transfer restarts safely rather than appending duplicate data. Cancellation during extraction removes uncommitted staging while retaining the verified archive. A failed checksum moves the bad cache aside so Retry can fetch a fresh file. Cache/backups remain available after failures. The successful installation removes PERSEUS's compressed archive cache to recover space. Separate browser downloads are never touched.

Download size is about 48.39 GiB plus the client. Extra free space is needed for the extracted game while the archive is present. The installer checks download headroom, but the exact full archive's expanded size has not been measured. Existing game folders are recognized by their executable/version marker, not a complete per-file verification. Repair client reinstalls BattleCat only; it does not verify every game file.

## Sources and pins

- User-supplied base URL: https://dn710102.ca.archive.org/0/items/xdefiant_20261012/XDefiant.rar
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
- 28 BattleCat fixture checks: exact package deployment, backups, game/save preservation, cancellation/rollback, server setup/idempotence, existing configuration preservation and package validation.
- 21 XDefiant controlled checks: real HTTP pause/resume and byte ranges, ignored/invalid Range responses, checksums/progress, path safety, Windows native extraction using a synthetic game ZIP, followed by official client installation and isolated server configuration. No game/client executable was run.
- The installed Windows tar separately listed and extracted libarchive's compressed RAR5 test fixture. That fixture is not the full XDefiant RAR.
- Shipping-assembly tests check Play routing, exact artwork resources and the shared install form's blank initial path/disabled Install button. Existing WWII/HorizonMW policies are retained.

The supplied base URL returned HTTP 200 with the expected size and byte-range support. The entire 51.96 GB archive has NOT been downloaded/extracted here. Full archive completeness, actual expanded size, full-install success, Discord consent and live match admission remain unverified. Tests are evidence for the controlled pipeline, not an end-to-end production install claim.

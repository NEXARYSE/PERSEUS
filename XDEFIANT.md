# XDefiant / BattleCat integration — PERSEUS 1.0.38

XDefiant appears immediately to the right of HorizonMW in the Library and follows it in the featured carousel. Its cover, featured logo/background and installed sidebar icon are the four user-provided images, copied unchanged into embedded resources. Existing catalogue ordering, eight-column Library layout and other game policies are preserved.

## Install and Play

1. Finish downloading and extracting your own XDefiant Season 3 installation.
2. In PERSEUS, choose **XDefiant → Install → Browse** and select the folder containing `XDefiant.exe` and `version.txt`. The path starts blank. The version marker must identify `main_1963` (including the full `main_..._1963_S3_...` marker). This is a version-marker check, not verification of every base-game file.
3. PERSEUS downloads the official BattleCat client package and installs its seven files into the selected folder, preserving the package layout and backups of replaced files. It adds the official `https://45.94.31.65` server to BattleCat's settings. Fresh configurations select it and leave P2P/hosting off; existing settings, server identities and selections are preserved.
4. **Play** opens `BattleCatLauncher.exe` with the game working directory. **BattleCat servers** on the game page opens the same supported launcher. Sign in through BattleCat's normal Discord flow and click its Play button. Its own updater, waiting queue and optional P2P behavior remain in charge. PERSEUS does not sign in, inject credentials, bypass the queue, trust changed server identities or change security protections.

The shared PERSEUS download bar supplies progress, Cancel, Pause/Resume and Retry. Pausing cancels the small client transfer and rolls back any committed file replacements; resuming downloads the client ZIP again. Base-game files are not downloaded by this integration. **Repair client** reinstalls the pinned client package; it does not validate or repair the complete XDefiant game. An existing complete BattleCat installation can be linked without reinstalling it.

## Package and configuration provenance

- [Official project and Windows instructions](https://github.com/BattleCat-Team/BattleCat-Client)
- [Official base package release](https://github.com/BattleCat-Team/BattleCat-Assets/releases/tag/base_release)
- Package: `BattleCat-Client.zip`, 10,855,347 bytes.
- SHA-256: `6BDCAA5530929F41A57ECD9E80DB9D09CD801938C60182E3C4352AE3DEF38B9C`.
- Expanded files: 20,444,937 bytes: launcher, BattleCat DLL, UPC DLLs, BattlEye launcher configuration, host ZIP and third-party notices.
- BattleCat settings schema: upstream `client/launcher/src/settings.rs` and `servers.rs`; `%LOCALAPPDATA%/BattleCat/settings.json`. No session/token files are read or copied.
- BattleCat source is GPL-3.0. PERSEUS downloads the original upstream package; it does not embed or rehost the client binaries. Original package notices remain intact.

Package size, hash, exact paths, duplicates and expanded size are checked before deployment. Unsupported changed packages fail closed until the pinned metadata is updated. Installation rejects linked destinations, checks for a running game/client, serializes PERSEUS installations to the same folder, stages files, probes replacements, and retains backup journals under `.perseus-battlecat`. Cancellation/failure rolls back committed files; retained backups support recovery if rollback encounters an external lock.

Chrome previously displayed a virus-detection entry for one BattleCat download on this PC. That alert has not been adjudicated. A matching official package hash verifies provenance, not safety. PERSEUS does not disable scanners, add exclusions, restore quarantined files or bypass a security warning. Any OS block is surfaced as an installation failure. Neither the actual BattleCat launcher nor XDefiant was executed during this implementation.

## Verification and limits

- Windows build and launcher self-test pass with 22 Library entries and XDefiant's enabled Install action.
- `work/test-battlecat.ps1 -PackagePath <verified official ZIP>`: 28 isolated installer checks cover exact seven-file installation, game/save preservation, backup retention, repeat install, pre/mid-install cancellation and rollback, server setup/idempotence, existing configuration preservation, malformed settings, unsupported builds, corrupt packages and archive traversal rejection.
- Shipping-assembly checks cover the BattleCat Play descriptor, exact hashes of all four supplied artwork resources, and the install dialog's blank initial path/disabled Install button.
- No real game executable or BattleCat executable is run by these tests. No claim is made that the full game archive is complete, Discord sign-in succeeds, the official server is reachable or a match has been joined. Those remain live validation tasks after extraction and review of the security alert.

# Launcher content and updates

## Behavior in 1.0.68

PERSEUS.exe keeps the launcher code, bootstrap branding/fonts, essential configuration and hash dependencies. The remaining 130 resources are in PERSEUS-content.zip. Artwork and client bytes are unchanged; this is a packaging change, not an image-quality reduction.

On first launch, PERSEUS verifies its content cache. If content is missing or corrupt, it shows Content setup. It imports a matching PERSEUS-content.zip beside the EXE when available, otherwise downloads the version's GitHub release asset. Retry and Cancel are available. The archive and every extracted file are verified against SHA-256 values pinned inside the executable. Archive paths, lengths and file inventory are checked before extraction. Linked cache paths are rejected.

The cache is under `%LOCALAPPDATA%/Coldfront/content/<content-id>`. It persists across restarts and works offline. An unchanged content inventory retains its ID across launcher releases, so a code-only update reuses existing content. A first installation without internet needs the content ZIP beside the EXE. The pack includes bundled client content as well as artwork; it is currently a single pack, not per-game downloads. This does not download the games themselves.

Build from the repository root:

```powershell
./work/build.ps1 -CompileOnly
```

`work/build-content.ps1` generates a deterministic archive and embedded content manifest. Build artifacts are `work/PERSEUS.exe`, `work/content-pack/PERSEUS-content.zip` and `work/content-pack/LauncherContent.json`. Run the full build script without CompileOnly to run the existing UI self-test too.

For distribution, publish **both PERSEUS.exe and PERSEUS-content.zip** under the release URL embedded by build-content.ps1. The current URL targets v1.0.68. The supplied local bundle can prepare content without internet. Update the content-release URL when changing the release that hosts the pack. Never change archive bytes under an existing published URL.

## Self-update lifecycle

Windows requires a replacement file while the original executable runs. PERSEUS now uses fixed, per-installation paths rather than creating a permanent new helper and backup on every update:

- The new executable is temporarily staged beside the original as `.perseus.pending`.
- One helper lives under `%LOCALAPPDATA%/Coldfront/updates/<installation-id>/PERSEUS.updater.exe` during replacement.
- One `.perseus.previous` rollback copy is retained until the updated launcher reaches its Shown event.
- A receipt records target and verified old/new hashes. A per-installation lock prevents concurrent replacement.
- The helper waits for the previous process to exit, atomically replaces the executable and starts the replacement. A detected early nonzero exit or launch failure restores the verified rollback copy.
- After successful startup and helper exit, the new process removes its verified rollback copy, pending file, helper and receipt. Unknown/mismatched backups are retained rather than deleted.
- Legacy generated helper/backup filenames from 1.0.66 and 1.0.67 are cleaned only when their bytes exactly match the known shipped executables. Other old files and manually downloaded copies are preserved.

Content setup precedes successful-startup cleanup, so the rollback copy remains available if first-run content preparation is incomplete. This is early-startup recovery, not proof of gameplay stability. A power interruption or startup failure can retain recovery files until a later successful startup. Cleanup is intentionally limited to owned, verified update artifacts, not a general folder sweep.

## Verification

- Compilation passed; executable is approximately 2.04 MiB versus 62.19 MiB for 1.0.67 (about 96.7% smaller).
- Content pack is approximately 38.74 MiB. All 130 extracted resource hashes matched their original files.
- 140 focused assertions passed: cache availability, resource access, corruption detection/repair, corrupt-archive rejection, verified update-artifact cleanup, unrelated-profile preservation and unknown-backup preservation.
- A real isolated updater round trip passed: compiled test executable replacement, new-process startup and cleanup of helper/pending/backup/receipt. These were disposable test executables, not a game or the user's installed launcher.
- Full launcher UI self-test passed with exit 0 using the original renderer, including screenshots across pages/themes, profile persistence and a real harmless launch probe. Two stale Cold War checks were corrected: Setup is now enabled and Play directly starts the linked T9 target rather than presenting the old mode picker. A delayed check for that removed picker could run during a later screen's paint callback and terminate the process. The earlier generic Windows drawing errors did not establish a broken renderer; the original compositing and visuals are retained.
- The release validation record tracks the separate real content-download check. Native game launch and gameplay were not tested in this packaging phase.

## CB comparison

Reviewed CB's [launcher updater source](https://github.com/CBServers/cb-launcher/blob/main/src/launcher/updater/launcher_updater.cpp) and [client store source](https://github.com/CBServers/cb-launcher/blob/main/src/launcher/updater/client_store.cpp). CB checks manifest file sizes/hashes, downloads changed files, renames its running EXE to `.exe.old`, restores it if replacement fails, relaunches and deletes the old EXE on the next startup. Temporary update files are still necessary; reliable cleanup and caching prevent accumulation. PERSEUS retains its own implementation and does not copy CB's broad cache-folder sweep.

Modified code: LauncherContent.cs, build-content.ps1, build.ps1, HostedServices.cs, Coldfront.cs, BlackOpsIIInstaller.cs, ModernWarfareReloaded.cs and WorldWarIINexaverse.cs. `.gitignore` excludes generated content packs. Game files, profiles and progression databases were not changed.

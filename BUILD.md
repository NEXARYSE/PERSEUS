# Build PERSEUS

Run `powershell -ExecutionPolicy Bypass -File .\work\build.ps1` from the repository root on Windows. The script uses the .NET Framework C# compiler and runs the launcher self-test. The executable is written to `work/PERSEUS.exe`.

Stable releases use a `vMAJOR.MINOR.PATCH` tag and an uploaded asset named `PERSEUS.exe`. Increase `LauncherBuild.Version` before publishing a new version. Starting with 1.0.5, the launcher downloads the latest stable build, checks its size and SHA-256 against the GitHub asset metadata, and offers to restart to apply it. The launcher folder must be writable by the current user.

The launcher runs community clients and downloads game files through its configured providers. No installed games, local launcher settings, or credentials are kept in the repository.

Version 1.0.19 hides Nexaverse WWII servers in the launcher and S2x browser, including Multiplayer, Zombies and favorites. Other communities remain visible with the native sorting and filters. The managed Lua resource replaces older filters on the next PERSEUS launch of WWII. Restart an already running game to reload its Lua scripts. The points grant no longer recreates an empty default profile when named profiles already exist.

On launching WWII through PERSEUS, each local S2x profile receives a one-time grant of 100,000 COD Points (local currency ID 2). This does not grant platform or Activision-account currency. Existing balances are increased, and other wallet fields are preserved. PERSEUS refuses wallet updates while S2x is running. A pre-grant backup and pending/completed receipt protect against duplicate grants and interruptions. Legacy achievements-only profiles are left for S2x to import; their grant runs on the following launch. Unsupported wallet schemas remain unchanged and stop launch with an error.

Run `powershell -NoProfile -ExecutionPolicy Bypass -File work/test-ww2-wallet.ps1` after building. Verified 1.0.18 with the build self-test and isolated wallet fixtures covering fresh/existing balances, spending after the grant, backup preservation, interruption recovery, unsupported schemas, legacy import deferral, and replacement of the old server filter. A live in-game balance check has not been performed.

Version 1.0.19 passes the build self-test and wallet fixtures. `work/test-ww2-servers.ps1 -MoonSharpPath <MoonSharp.Interpreter.dll>` additionally tests the installed native S2x browser model with the managed Lua filter: startup callback ordering, MP/Zombies removal, color/case handling, sorting, favorites, empty/full filters, original snapshot preservation and singleplayer exclusion. These are interpreter tests, not a live in-game browser verification.

# Build PERSEUS

Run `powershell -ExecutionPolicy Bypass -File .\work\build.ps1` from the repository root on Windows. The script uses the .NET Framework C# compiler and runs the launcher self-test. The executable is written to `work/PERSEUS.exe`.

Stable releases use a `vMAJOR.MINOR.PATCH` tag and an uploaded asset named `PERSEUS.exe`. Increase `LauncherBuild.Version` before publishing a new version. Starting with 1.0.5, the launcher downloads the latest stable build, checks its size and SHA-256 against the GitHub asset metadata, and offers to restart to apply it. The launcher folder must be writable by the current user.

The launcher runs community clients and downloads game files through its configured providers. No installed games, local launcher settings, or credentials are kept in the repository.

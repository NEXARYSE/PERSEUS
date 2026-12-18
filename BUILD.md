# Build PERSEUS

Run `powershell -ExecutionPolicy Bypass -File .\work\build.ps1` from the repository root on Windows. The script uses the .NET Framework C# compiler and runs the launcher self-test. The executable is written to `work/PERSEUS.exe`.

Stable releases use a `vMAJOR.MINOR.PATCH` tag and an uploaded asset named `PERSEUS.exe`. Increase `LauncherBuild.Version` before publishing a new version. The launcher checks this repository's latest stable release and opens the download with the user's approval.

The launcher runs community clients and downloads game files through its configured providers. No installed games, local launcher settings, or credentials are kept in the repository.

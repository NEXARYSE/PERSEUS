# MWIII Lumen setup and Play

The Library entry displays **Lumen**. The supplied client archive is internally pinned to 2.0.1 by SHA-256; it is distributed in the normal PERSEUS content pack so its expiring Discord URL is not required at installation time.

## Player workflow

1. Select **Setup** on Modern Warfare III (2023).
2. Install Radmin VPN through the required networking step if it is missing. Complete any Windows approval yourself.
3. In Radmin, join **NEXAVERSE** using the password provided privately by the host. This first join remains manual; installation is not proof of network membership.
4. Select **Download the game (GoFile)**. The browser downloads the supplied archive from https://gofile.io/d/IWx3Fk14 and displays its own download progress.
5. After the download finishes, select **Extract downloaded game + Lumen**, choose the completed RAR, and choose a dedicated game folder. The supplied game archive is 107,991,066,535 bytes. PERSEUS requires 250 GiB free for full-game staging and installation.
6. PERSEUS validates archive paths, extracts into staging, locates the root containing `cod23-cod.exe`, `main`, and `zone`, and installs the game and bundled Lumen files. Replaced files are retained under `.perseus-backups` in the selected game folder.

For a working existing Lumen installation, select **Link existing MWIII folder (no installation)**. Linking saves the game folder without downloading, extracting, repairing, or changing game files. A linked installation with the required files shows **Play** in the Library, Home, game details, and Servers page.

If Lumen has not yet been installed into an existing base game, select **Add Lumen to an existing MWIII folder**. Close MWIII before extraction. This path requires 1 GiB free for staging the client.

**Play** opens the existing `_StartGame_Rel.bat` with the game root as its working directory. PERSEUS does not rewrite the script, add command arguments, change game settings, or request an elevation override. The installed script controls its normal startup and any Windows approval prompts. PERSEUS opens the installed Radmin application if it is not already running; first-time joining still happens in Radmin. A second game instance is blocked.

Readiness requires a nonempty game executable, startup script, Lumen runtime, bootstrap files, driver file, and the `main`, `zone`, and `jupiter` directories. An incomplete-extraction marker blocks Play. File readiness is not proof of successful startup or multiplayer connectivity. The working game installation was not modified during integration tests.

## Cancellation and recovery

Closing the setup dialog cancels archive work. Staging is removed; committed files and backups remain, and an incomplete-install marker prevents this setup from claiming completion. Repeat extraction to finish. No download is silently restarted, and original archives are retained.

## Requirements and limitations

- Windows with `tar.exe` supporting RAR extraction. Tested here with Windows bsdtar/libarchive 3.8.9 and the actual supplied Lumen RAR.
- The GoFile download runs in the browser, not PERSEUS's byte-progress download bar. No Premium API credentials, guest tokens, or reconstructed download sessions are embedded in the launcher.
- Automatic Radmin first-time joining and automatic connected-computer counts are not implemented. No supported integration API or verified machine-count feed was found. No count is fabricated or replaced with a baseline.
- A network-member count would include idle computers and would not establish that a member is playing MWIII.
- No live multiplayer session, full 108 GB game extraction, or actual script execution was performed for this update. Launch-command construction and the actual installed folder were checked without running the game.

## Verification

Build with `./work/build.ps1` from the repository root. Run the additional checks with Windows PowerShell:

```powershell
powershell.exe -NoProfile -File ./work/MwiiiArchivesTests.ps1
powershell.exe -NoProfile -File ./work/RadminVpnTests.ps1
powershell.exe -NoProfile -STA -File ./work/MwiiiSetupUiTests.ps1
powershell.exe -NoProfile -File ./work/MwiiiPlayTests.ps1 -ExistingFolder 'D:\Your MWIII folder'
```

The archive checks extract the actual client RAR into an isolated temporary fixture, verify direct placement and backups, reject unsafe paths and ambiguous roots, and test cancellation. The game-root fixtures are inert files and are not gameplay evidence. Play checks reject incomplete folders and interrupted installs, verify the startup script and working directory, and confirm that preparing a launch preserves existing scripts and settings. The UI check verifies the Lumen label, persistent links, the installed Play state, setup actions, and unclipped instructions, and retains a rendered setup screenshot.

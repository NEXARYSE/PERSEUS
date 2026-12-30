# MWIII archive setup candidate

The Library entry displays **Lumen**. The supplied client archive is internally pinned to 2.0.1 by SHA-256; it is distributed in the normal PERSEUS content pack so its expiring Discord URL is not required at installation time.

## Player workflow

1. Select **Setup** on Modern Warfare III (2023).
2. Install Radmin VPN through the required networking step if it is missing. Complete any Windows approval yourself.
3. In Radmin, join **NEXAVERSE** using the password provided privately by the host. This first join remains manual; installation is not proof of network membership.
4. Select **Download the game (GoFile)**. The browser downloads the supplied archive from https://gofile.io/d/IWx3Fk14 and displays its own download progress.
5. After the download finishes, select **Extract downloaded game + Lumen**, choose the completed RAR, and choose a dedicated game folder. The supplied game archive is 107,991,066,535 bytes. PERSEUS requires 250 GiB free for full-game staging and installation.
6. PERSEUS validates archive paths, extracts into staging, locates the root containing `cod23-cod.exe`, `main`, and `zone`, and installs the game and bundled Lumen files. Replaced files are retained under `.perseus-backups` in the selected game folder.

For an existing game installation, select **Add Lumen to an existing MWIII folder** instead. Close MWIII before either operation. This path requires 1 GiB free for staging the client.

The setup never executes a game, driver installer, or startup script. The PERSEUS Play route remains disabled; startup and multiplayer are not verified by this installation candidate. The existing working game installation was not modified during development.

## Cancellation and recovery

Closing the setup dialog cancels archive work. Staging is removed; committed files and backups remain, and an incomplete-install marker prevents this setup from claiming completion. Repeat extraction to finish. No download is silently restarted, and original archives are retained.

## Requirements and limitations

- Windows with `tar.exe` supporting RAR extraction. Tested here with Windows bsdtar/libarchive 3.8.9 and the actual supplied Lumen RAR.
- The GoFile download runs in the browser, not PERSEUS's byte-progress download bar. No Premium API credentials, guest tokens, or reconstructed download sessions are embedded in the launcher.
- Automatic Radmin first-time joining and automatic connected-computer counts are not implemented. No supported integration API or verified machine-count feed was found. No count is fabricated or replaced with a baseline.
- A network-member count would include idle computers and would not establish that a member is playing MWIII.
- No live multiplayer session, full 108 GB game extraction, or game-launch verification was performed for this candidate.

## Verification

Build with `./work/build.ps1` from the repository root. Run the additional checks with Windows PowerShell:

```powershell
powershell.exe -NoProfile -File ./work/MwiiiArchivesTests.ps1
powershell.exe -NoProfile -File ./work/RadminVpnTests.ps1
powershell.exe -NoProfile -STA -File ./work/MwiiiSetupUiTests.ps1
```

The archive checks extract the actual client RAR into an isolated temporary fixture, verify direct placement and backups, reject unsafe paths and ambiguous roots, and test cancellation. The game-root fixtures are inert files and are not gameplay evidence. The UI check verifies the Lumen label, actions, and unclipped instructions, and retains a rendered setup screenshot.

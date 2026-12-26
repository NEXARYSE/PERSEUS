# Battlefield 3 / Venice Unleashed — 1.0.48 working build

Battlefield 3 is immediately to the right of Killzone 3 in the library. The supplied cover, featured background/logo and sidebar icon are embedded unchanged as bf3.png, bf3.hero.jpg, bf3.logo.png and bf3.icon.png.

Setup offers the standard existing-install/download choice. Download opens the user-supplied official EA page, https://www.ea.com/games/battlefield/battlefield-3, rather than trying to treat its HTML as a game archive. After the EA app finishes installing, users select the folder containing bf3.exe and Data. PERSEUS installs the official Venice Unleashed ZIP into .perseus-clients/venice-unleashed inside that folder, displays progress, and saves the game placement. Play opens vu.exe with the documented -gamepath argument and the client directory as its working directory. The game page's VU servers action opens the same client. VU's normal updater owns subsequent client updates.

No game files, profiles, EA activation material or VU account credentials are bundled or copied. Each user creates/signs into their own VU account and completes VU's normal EA ownership check. This integration does not replace those checks. The base game must be fully installed; EA's bf3.exe_DiP_Staged is rejected as incomplete. The VU package is separately staged, validated and moved into its managed client directory, preserving the base-game files. An incomplete existing managed client directory is preserved and reported rather than silently overwritten.

## Package provenance

- Official page: https://veniceunleashed.net/
- Official ZIP: https://veniceunleashed.net/files/vu.zip
- Observed build: 21102, successfully opened locally at its login screen.
- ZIP bytes: 88,247,893; SHA-256: 1F0178190BA9DDA7FC6340209C2A3846561AA47BF2A2D2BB0295584D2D689F4A.
- Expanded bytes: 251,493,860.
- The hash records the official HTTPS download used for this integration; it is not a separately published vendor signature. A changed upstream ZIP requires updating PERSEUS's package pin before new installs.
- Launch argument documentation: https://docs.veniceunleashed.net/general/args/

## Counters

The library shows one green badge combining the latest reported VU players and server totals, as requested. For example, 15 players plus 56 servers displays 71. Its hover text is vu live player count. This combined value is not a players-only measurement. This source is recommended by bflist's VU documentation for broader coverage than its live query API, which reported only 40% coverage during development. Census samples update approximately every 10 minutes; PERSEUS fetches at most once every two minutes while its library is visible. The newest matching VU reading is used, never a sum of historical samples. Zero remains visible; missing data is unavailable, and the last verified values remain cached with a stale marker during outages or after 20 minutes without a fresh sample.

## Validation and local state

The build and launcher self-test pass. work/test-venice.ps1 checks rejection of incomplete EA installs, verified official ZIP installation into an isolated fixture, preservation of base-game/progression files, the actual Play descriptor, the exact EA destination, latest-sample selection and malformed/unrelated data rejection. Its optional live check successfully read the census endpoint. No fixture executable was run.

The user's local game is D:/Battlefield 3. Official VU build 21102 was installed separately there and opened with that game path. The user created a VU account and confirmed reaching its main menu. VU was reopened at the login screen on request. Local PERSEUS 1.0.48 was installed to the desktop with the BF3 placement saved, preserving the prior executable and settings backups. The installed executable's SHA-256 is DDF6EB4099E54EE11649E9FB733A63B034835468F86FA0634C47D0672AF715C3. Client readiness and the real launch descriptor were verified; joining a live match has not been tested. Release artifact prepared for PERSEUS 1.0.48.






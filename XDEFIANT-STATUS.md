# XDefiant status update — PERSEUS 1.0.73

BattleCat's current official catalog and launcher source list `https://77.90.57.225`:

- https://github.com/BattleCat-Team/BattleCat-Assets/blob/main/featured-servers.json
- https://github.com/BattleCat-Team/BattleCat-Client/blob/main/client/launcher/src/featured.rs

The pasted announcement's `185.246.152.87` is an earlier address. PERSEUS migrates only the known retired official addresses `45.94.31.65`, `108.175.1.244` and `185.246.152.87` to the current official address. A retired selected address changes to the replacement. Mals, custom servers, user selections on custom servers, player names and unrelated settings remain. Changed settings receive an original-file backup. A running native launcher owns its settings; migration retries when it is closed and PERSEUS starts or Play prepares its client.

Native launcher identity records are not copied to the new host. For public status tracking, the replacement host was independently observed presenting the same previously verified BattleCat public key (`sha256//hVQVp056+rxodkd5/LUYssSDepjllQ4HFxbQa6Gr/sY=`), with certificate validity through November 2027. The official catalog establishes the address, and PERSEUS retains its existing exact public-key pin and certificate-date checks. Unexpected keys are rejected. Authentication tokens are not read or sent by status requests; the native launcher remains responsible for account access and any normal server-trust interaction.

The server list retains both configured servers. It shows Online only after a validated public protocol response, reports `capacity.active` and `capacity.maxPlayers` when supplied, and keeps player counts unknown if a request fails or the count is absent. Unreachable entries show Unavailable with a diagnostic tooltip and a launcher-log entry. Status requests for the two servers run concurrently. Library counts remain a verified minimum when only one source supplies data. No zero player total is invented for a nonresponding server.

During initial checks, the earlier official endpoint timed out. After checking the current address and its known public key, the official host returned a verified online status with 175 active players and a capacity of 400; Mals returned zero active players and a capacity of 100. These are observations, not fixed counts. Build evidence includes the live status snapshots and rendered server list. A client update cannot make an unreachable upstream server respond. New native gameplay/client-17 fixes from the announcement were not reproduced or implemented by PERSEUS; BattleCat's own updater supplies those changes.

## MW19 update check

`http://194.156.89.66:27129/launcher.json` reports CoD Reloaded **1.3.5**, versus PERSEUS's bundled **1.3.1**. This phase checked the feed; it did not change MW19's bundled executable, runtime or startup behavior. Updating that integration requires verifying the new launcher's supported Modern Warfare startup route. No claim of 1.3.5 installation or gameplay testing is made.

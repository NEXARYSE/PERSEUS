# Future WWII Discord authorization — PERSEUS 1.0.35

Status: implemented and compiled locally; **not production-enabled, not published, and not verified against a live Discord account or join gate**. Existing WWII runtime files and profile selection are preserved. Gate checking remains disabled without explicit configuration, consistent with the owner's supplied screenshots reporting public servers.

## Flow

Settings → Discord account → Link requests `identify guilds.members.read` using the existing authorization-code flow, PKCE S256, random state and a loopback callback. The user approves access in Discord. Access/refresh tokens are encrypted with Windows DPAPI CurrentUser and stored in `%LOCALAPPDATA%/Coldfront/discord-oauth.dpapi`, separate from `launcher.xml`. Unlink removes that credential file; it does not revoke consent at Discord. Consent can also be revoked in Discord's Authorized Apps settings.

Older identity-only links do not contain reusable tokens. Unlink and link again when enabling the gate. No existing credentials are imported from the other launcher.

For Multiplayer/Zombies, a configured gate enables the following checks before native launch:

1. Read credentials bound to the linked account and public OAuth application ID.
2. Query Discord's `/users/@me/guilds/1563364055543185470/member`. Require matching account identity, completed screening and no current communication timeout. There are no locally fabricated membership or VIP exceptions.
3. On HTTP 401, refresh once through Discord and save rotated credentials, then repeat membership validation. Missing/expired consent fails closed. Rate limiting stops the attempt and displays the server's Retry-After when provided; there is no automatic retry loop.
4. POST `{"name":"<player name>","token":"<Discord access token>"}` to `<gate origin>/v1/pass`, matching the inspected upstream request. Require a successful response and a ten-character lowercase hexadecimal `pass`. The gate records the name/public-IP authorization; no pass is invented or injected as a game command.
5. Use only the response's verified `matches` and `quad` values for client rule initialization. Launch the installed `s2x.exe` directly. Do not open Nexaverse's separate launcher or force the default profile.

Failures, redirects and malformed authorization responses block launch. Requests do not follow redirects. Account unlink/name changes during authorization cancel completion. Closing PERSEUS cancels pending authorization. Singleplayer does not request membership or a pass.

## Deployment dependency

The public release currently advertises `http://194.156.89.66:27080`. This is not a secure credential transport. The owner must supply a working **HTTPS origin with a valid certificate**, implementing the same membership/pass contract. Do not substitute an unverified third-party proxy.

When available, configure that origin in either:

- `PERSEUS_WWII_GATE_ORIGIN`, or
- `%LOCALAPPDATA%/Coldfront/wwii-gate-url.txt` containing the HTTPS origin alone.

The environment setting takes precedence. HTTP, user information, URL paths, queries and fragments are rejected. Missing/blank configuration means no gate. The public OAuth application must permit the existing loopback redirect `http://127.0.0.1:42681/discord/callback`, public PKCE authorization and refresh, and the two requested scopes. No client secret is embedded.

Do not enable this configuration while the endpoint is unavailable. Changing a launcher-side setting cannot disable a server's authorization policy. Server-side acceptance still needs validation by the owner and an actual player.

## Verification

- `powershell -NoProfile -ExecutionPolicy Bypass -File work/build.ps1`: compilation and existing launcher self-test, including callback state/cancellation, gate-disabled default and insecure-gate rejection.
- `powershell -NoProfile -ExecutionPolicy Bypass -File work/test-ww2-auth.ps1`: 47 isolated checks covering DPAPI storage/replacement, account/client binding, corruption, scopes, membership restrictions, secure-origin validation, pass parsing/payload, refresh rotation and bounds, errors, rate limiting and cancellation. Uses a fixture HTTP handler, not real tokens or production requests.
- `work/test-ww2-exact-runtime.ps1`: exact 39 runtime files and direct SP/MP/Zombies launch descriptors; no forced profile. Executes an isolated launch probe, not the native game.
- `work/test-ww2-nexaverse.ps1` with MoonSharp: existing Lua/browser/name/favorites/reward-command regressions. Command execution in a fixture does not verify inventory changes or live server admission.

Still unverified: real OAuth consent with the configured Discord application, real token refresh, owner-approved HTTPS gate, live Multiplayer admission, Zombies admission, server-confirmed progress and end-to-end session expiry behavior. This build is prepared for integration testing, not a claim that the earlier kick is fixed.

## 1.0.36 community policy

WWII Play no longer invokes this optional authorization flow because Nexaverse servers are excluded. The implementation and isolated tests remain available for future integration work; setting the documented endpoint alone does not re-enable the call in 1.0.36. Community servers do not inherit a Nexaverse Discord requirement.

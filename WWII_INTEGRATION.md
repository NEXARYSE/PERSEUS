# WWII integration: 1.0.22

This local build imports the WWII client rules from the user-supplied Nexaverse launcher and replaces public-feed discovery with its dedicated Nexaverse feed. The user requested publication of this build after the remaining limitations were reported.

Verified on December 23, 2026:

- All 40 S2x manifest entries and all 638 game-file entries match the previous package. The native executable is unchanged.
- The dedicated feed reports 19 online entries: 18 Multiplayer and one Zombies.
- PERSEUS displays 19 of 19 entries. The native in-game Multiplayer browser displayed 17 Nexaverse entries at the observation time.
- Launch through the updated PERSEUS reached the Multiplayer hub. NEXARYSE's existing rank/progression remained present. The hub displayed 100,000 COD Points, the XP badge, and class/supply-drop/HQ shortcuts from the extracted rules.
- Windows build/self-test, dedicated-feed parser/favorites/Lua tests, native-browser-model tests and wallet regression tests pass.

The Team Deathmatch join attempt loaded Market Garden and then returned to the browser. Entry into a playable match was not verified. No explicit rejection reason was found in the checked console-log tail; this does not establish that the join gate caused the return.

The alternate launcher includes a Discord-account check and an HTTP `/v1/pass` request. That account/pass flow, automatic joining and server-confirmed match eligibility have not been imported. No stored credentials were read or transmitted. Existing profiles were preserved instead of importing the alternate launcher's profile-reset behavior. The extracted XP/voting scripts do not, by themselves, prove that server-side progression or voting works.

This release is not a fully verified replacement: the missing account/pass flow and actual match entry remain unresolved. Multiplayer XP awards, completed-match rotation/voting and co-op Zombies still need live validation.

Build: `outputs/PERSEUS-1.0.22/PERSEUS.exe`

SHA-256: `D664AE47D0D0FC0BC8ABAFDB62CD207C345F8E63658D09C44804C585A7576196`

## 1.0.27 browser/join update

Imported the new supplied build's starter-row merge and join fallback. Its S2x/game manifests and XP script are unchanged. PERSEUS now injects validated mode-specific starter rows, bot/human counts, display map names and raw reference IDs into the updated Lua template. Native online rows take precedence, startup-replaced hooks are reinstalled, and native join success is preserved before attempting the fallback command.

The live feed reports 19 online entries. Automated tests include the actual native browser model and pass for sorting/filtering/selection, merged rows, data escaping, mode separation and join command dispatch. There was no new live match-entry test. The earlier account/pass flow remains unintegrated; command dispatch and seeded online status do not prove connection success. Seed ping zero is a placeholder. HorizonMW stock Unlock All/Stats restoration remains enabled.

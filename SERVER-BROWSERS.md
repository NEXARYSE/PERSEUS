Fixes the Servers overview so totals refresh independently of unrelated player-count requests. Cards update as each result arrives, retaining the shared orange server-total tags.

Adds public, scrollable server tables for Battlefield 1, Battlefield V, Battlefield 4, and STAR WARS Battlefront II/KYBER without requiring game setup. Tables support search, filters, favorites and refresh. Open launches the relevant client or setup; it does not automatically join a selected server. VU's public listing remains unavailable, with a clear message directing users to its native browser.

Adds Battlefront II to Mods with KYBER collection tools and resources. Corrects Battlefield V client labels to TONGA / DISPATCH.

Validation: full launcher build/self-test, table rendering before setup, live BF1/BFV/BF4/KYBER public lists, independent refresh populating 22 game totals, and DISPATCH setup regression checks. Native KYBER querying uses Windows HTTP/2 with normal TLS validation and no authentication token. BFV was linked locally and DISPATCH showed Ready; no in-game session was tested.
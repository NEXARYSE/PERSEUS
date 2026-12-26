# Black Ops 4 client manifest repair

PERSEUS 1.0.50 updates project-bo4.client.json from the upstream CBServers/updater manifest at commit 01c9a64a1698d1b20557a5338654d613e840c49c. The old manifest expected CustomCamos.luacallstackdb to be 115,823 bytes with SHA1 BA5AB29CD98D50FE012B23024FEA897753E7C10C. The upstream manifest and both CDN mirrors now provide 158,344 bytes with SHA1 6529CEC4F381655A1BF3A78E3062202C1A829073. The installer correctly rejected the mismatch; this was an installation metadata issue, not evidence of an Arxan runtime crash.

The complete upstream client manifest is refreshed together. BO4 GitHub fallback URLs use the same immutable commit instead of main. Existing CDN mirrors remain first, with exact size and checksum checks unchanged. Other clients and game manifests are unchanged. Matching installed files are reused, and interrupted downloads retain the installer's existing resume/repair behavior. No profiles are deleted.

work/test-bo4-client.ps1 verifies the pinned fallback paths and downloads both CustomCamos files through the actual installer, checking their sizes and hashes without executing game/client code. The standard build/self-test also runs. A complete fresh BO4 install and runtime launch have not been tested.

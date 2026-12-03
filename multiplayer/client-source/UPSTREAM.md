# Multiplayer client source

- The temporary rocket-color overlay was removed. Players can use the game’s normal part skins; chat/map color remains separate.

Derived from [SFSPlayer-sys/Spaceflight-Simulator-MultiplayerMod](https://github.com/SFSPlayer-sys/Spaceflight-Simulator-MultiplayerMod), commit `abef86ac1cb1469321d3614e6a7b3e099a6db12c` (v0.5.0), GPL-3.0; see `LICENSE`. The `Common`, `Mod`, and `Server` directories provide all sources used by the client build. The client is built against the game DLLs in this repository rather than the upstream author's local installation.

Local changes:

- In-game host has a 1–4 player cap, including the host (default 4); host controls remain unverified in game.

- The rocket tint button and its visual overlay were removed at the user’s request.

- Guard player lookup before initialization and ignore null/empty incoming chat messages instead of throwing; added chat splitting tests.

- Corrected the chat UI wait condition when the local player is not yet ready and prevent stale asynchronous chat window creation across scenes. The previously added chat Leave button has been removed.

- Join captures the actual entered IP, port, username and password at connection time, validates the port and requires a custom player name. Password fields are visually masked, but this does not encrypt transport or storage.
- Time-warp UI accepts only finite speeds of at least 1x, closes an open selector for incoming votes, closes completed votes and resets client time state when multiplayer ends. Server-side time-warp problems may remain; the bundled upstream dedicated server is not modified.
- Admin chat commands hide their arguments in the local chat history. This does not secure the upstream admin protocol, which is unencrypted; use unique disposable passwords over a trusted private network only.

- Guard `LocalManager.DestroyAllLocalRockets` against uninitialized collections during scene unload. This addresses a null-reference exception observed in a user-provided Windows 7 log.
- Increase the client connection timeout from 5 to 15 seconds and show a sanitized category on disconnect. This is diagnostic and may tolerate short stalls; it is not a verified fix for a specific kick.
- Drive chat's main-thread cooldown queue from the chat holder in every scene, including build and hub, rather than only from `WorldTime.Update` in flight. Reset cooldown state on disconnect and ignore stale callbacks from prior sessions.

Multiplayer functionality and these fixes are not yet verified in a live game on that computer.
- Experimental create-world MP Cheats switch saves an in-game-host startup preset for all eight synchronized cheats, separately from WorldSettings.txt. Existing worlds without a preset retain their settings. It is global, not per-player, and is not implemented in the prebuilt dedicated server. The UI and multiplayer behavior have not been tested in-game.
- Remote rocket display drops invalid, duplicate and reordered samples instead of assigning them artificial future timestamps; handles a sustained sender clock rewind and discards local synthetic seed timestamps. Unit-tested logic, but not tested in live multiplayer. This does not synchronize astronauts or fix stale authoritative server state.

- Added admin chat commands /kick, /mute and /unmute on the updated in-game host. Mutes last only until the target disconnects, block ordinary chat (not commands or custom plugins), and name ambiguity refuses action. Commands rely on the existing shared admin password and are not account-based security. Server configuration parsing no longer logs configured password values, but config files and the existing protocol are not secure. The previous prebuilt dedicated server is unchanged; this code must be rebuilt for it. No live multiplayer test yet.
- In updated in-game host server source: /players lists connected names; case-insensitive duplicate-name option; ordinary outgoing player chat is attributed to the connection instead of supplied sender/color, server UI tokens are stripped, length is capped and normal-chat cooldown is enforced by the host. Color update player IDs are attributed to the connection. Slash commands and plugin handling are outside this chat cooldown and plugins can bypass these checks. This is not secure authentication or encryption. Prior bundled dedicated server remains unchanged.
- Before the first server autosave per WorldState instance, a uniquely named MultiplayerBackup folder is created in that world containing copies of WorldSettings.txt, Persistent/WorldState.txt and Persistent/Rockets.txt. Autosave stops if the initial backup fails; old backup folders are retained. This is not an atomic save and does not copy other world files or make the existing serializer lossless; manually back up the whole world. /save now reports a request rather than claiming unverified success. Helper tests run without the game; live save and reload remain untested.
- The experimental in-game LAN host validates UDP port input, tries at most the same ten valid ports scanned by discovery, informs the host if it falls back, and connects its own client to the actual listening port. Port-policy tests and a loopback discovery test exercise the shared server source; two-game gameplay, Radmin, firewall behavior and Windows 7 remain untested.

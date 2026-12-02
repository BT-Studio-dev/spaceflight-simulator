# Multiplayer client source

- Optional, client-local rocket tint uses each controlling player’s existing chat/map color. Off by default; toggled in chat. Applies only while rockets are synchronized and controlled; restores renderer colors on disable or scene exit. This is visual, not blueprint paint or persistent ownership; unverified in game and multiplayer.

Derived from [SFSPlayer-sys/Spaceflight-Simulator-MultiplayerMod](https://github.com/SFSPlayer-sys/Spaceflight-Simulator-MultiplayerMod), commit `abef86ac1cb1469321d3614e6a7b3e099a6db12c` (v0.5.0), GPL-3.0; see `LICENSE`. The `Common`, `Mod`, and `Server` directories provide all sources used by the client build. The client is built against the game DLLs in this repository rather than the upstream author's local installation.

Local changes:

- In-game host has a 1–4 player cap, including the host (default 4). Experimental rocket tint also attempts to recolor generated mesh vertex colors; visual behavior and restoration are not verified in game.

- Move the rocket tint toggle to its own full-width row so the state label is not clipped.

- Guard player lookup before initialization and ignore null/empty incoming chat messages instead of throwing; added chat splitting tests.

- Corrected the chat UI wait condition when the local player is not yet ready and prevent stale asynchronous chat window creation across scenes. The previously added chat Leave button has been removed.

- Join captures the actual entered IP, port, username and password at connection time, validates the port and requires a custom player name. Password fields are visually masked, but this does not encrypt transport or storage.
- Time-warp UI accepts only finite speeds of at least 1x, closes an open selector for incoming votes, closes completed votes and resets client time state when multiplayer ends. Server-side time-warp problems may remain; the bundled upstream dedicated server is not modified.
- Admin chat commands hide their arguments in the local chat history. This does not secure the upstream admin protocol, which is unencrypted; use unique disposable passwords over a trusted private network only.

- Guard `LocalManager.DestroyAllLocalRockets` against uninitialized collections during scene unload. This addresses a null-reference exception observed in a user-provided Windows 7 log.
- Increase the client connection timeout from 5 to 15 seconds and show a sanitized category on disconnect. This is diagnostic and may tolerate short stalls; it is not a verified fix for a specific kick.
- Drive chat's main-thread cooldown queue from the chat holder in every scene, including build and hub, rather than only from `WorldTime.Update` in flight. Reset cooldown state on disconnect and ignore stale callbacks from prior sessions.

Multiplayer functionality and these fixes are not yet verified in a live game on that computer.

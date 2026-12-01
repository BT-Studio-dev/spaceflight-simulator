# Multiplayer client source

Derived from [SFSPlayer-sys/Spaceflight-Simulator-MultiplayerMod](https://github.com/SFSPlayer-sys/Spaceflight-Simulator-MultiplayerMod), commit `abef86ac1cb1469321d3614e6a7b3e099a6db12c` (v0.5.0), GPL-3.0; see `LICENSE`. The `Common`, `Mod`, and `Server` directories provide all sources used by the client build. The client is built against the game DLLs in this repository rather than the upstream author's local installation.

Local changes:

- Guard `LocalManager.DestroyAllLocalRockets` against uninitialized collections during scene unload. This addresses a null-reference exception observed in a user-provided Windows 7 log.
- Increase the client connection timeout from 5 to 15 seconds and show a sanitized category on disconnect. This is diagnostic and may tolerate short stalls; it is not a verified fix for a specific kick.
- Drive chat's main-thread cooldown queue from the chat holder in every scene, including build and hub, rather than only from `WorldTime.Update` in flight. Reset cooldown state on disconnect and ignore stale callbacks from prior sessions.

Multiplayer functionality and these fixes are not yet verified in a live game on that computer.

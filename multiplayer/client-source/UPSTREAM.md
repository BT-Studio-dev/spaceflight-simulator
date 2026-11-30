# Multiplayer client source

Derived from [SFSPlayer-sys/Spaceflight-Simulator-MultiplayerMod](https://github.com/SFSPlayer-sys/Spaceflight-Simulator-MultiplayerMod), commit `abef86ac1cb1469321d3614e6a7b3e099a6db12c` (v0.5.0), GPL-3.0; see `LICENSE`. The `Common`, `Mod`, and `Server` directories provide all sources used by the client build. The client is built against the game DLLs in this repository rather than the upstream author's local installation.

Local change: guard `LocalManager.DestroyAllLocalRockets` against uninitialized collections during scene unload. This addresses a null-reference exception observed in a user-provided Windows 7 log; multiplayer functionality and compatibility are not yet verified on that computer.

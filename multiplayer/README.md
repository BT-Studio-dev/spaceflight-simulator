# Optional experimental four-player multiplayer

This setup uses the independent, work-in-progress [SFS Multiplayer Mod v0.5.0](https://github.com/SFSPlayer-sys/Spaceflight-Simulator-MultiplayerMod/releases/tag/v0.5.0). Its author states support for SFS 1.6 and provides shared-world rocket synchronization and in-game text chat. This is **not an official SFS or Radmin VPN feature**. Back up saves before trying it. A VPN alone does not add multiplayer. The scripts do not install Radmin VPN or alter firewall settings.

**Known problem:** the upstream prebuilt client downloaded by the installer reported a missing `MonoMod.Backports` dependency and scene-unload exceptions on one Windows 7 / SFS 1.6.00.16 system. An [experimental source-built client](https://github.com/BT-Studio-dev/spaceflight-simulator/actions/workflows/multiplayer-client-fix.yml) targets this repository's Harmony version and guards the observed null references. It has not yet been verified in that game or in a four-player session; the installer below still installs the upstream prebuilt client, not this experimental build.

## Every player: install the client

1. Use the same game version and the same multiplayer mod version. Install Radmin VPN from its official website, and join the host's private network. Only invite trusted people.
2. Extract this game to a writable folder. Close the game. Open **Windows PowerShell 5.1** and run:
   ```powershell
   cd 'C:\path\to\game\multiplayer'
   powershell -ExecutionPolicy Bypass -File .\Install-Multiplayer.ps1
   ```
   Windows 7 may require PowerShell 5.1, TLS 1.2 support, and updated root certificates. The installer downloads the two mod DLLs from the pinned upstream release, verifies their SHA-256 hashes, and refuses to overwrite different files.
3. The mod also requires **UITools 1.1.5 or later**. Download [UITools.dll from its developer](https://github.com/cucumber-sp/UITools/releases) and put it in the game's `Mods` folder. This separate third-party file is not downloaded or verified by our script. Enable both mods in the game mod loader if necessary and restart. Check that a **Multiplayer** button appears on the main menu.

## Host: install and run the dedicated server

1. Run the installer **with** `-IncludeServer` instead of the command above; it can also be run after client installation. This downloads and verifies the upstream self-contained Windows x64 server into `multiplayer/server`. It will not overwrite an existing server folder. Win7 compatibility of that upstream server is unverified.
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\Install-Multiplayer.ps1 -IncludeServer
   powershell -ExecutionPolicy Bypass -File .\Start-Server.ps1
   ```
2. On first start, choose a password. The generated configuration uses **four simultaneous connections total**, including the host if they join as a client; a dedicated server on its own does not occupy a player slot. The server creates its own `server/World`; back up this folder before updating or experimenting. Stop the server before copying it. The wrapper checks the four-player setting and password on later runs and will not overwrite an existing config. The in-game host button is separate and does **not** use this four-player config; use the dedicated server for the requested cap.
3. The server uses UDP port **9806** by default. It binds network interfaces, not exclusively the VPN. On the host, configure Windows Firewall to allow that UDP port **only from trusted VPN peers / the VPN network**; don't forward it on your router or expose it publicly. If port 9806 is busy, the upstream server may choose the next port; check its console and adjust the firewall and client port accordingly. Disable any old broader allow rules. Passwords are stored in plaintext in `Multiplayer.cfg` and may be printed by the upstream server: don't share the file, console logs or screenshots. The password is not a substitute for a firewall or a trusted VPN.
4. Host and friends open **Multiplayer** in the game. Enter the host's Radmin VPN IPv4 address and the actual server port (the host can use `127.0.0.1` on the same PC), the server password, and distinct player names. Join and use the mod's in-game text chat. Auto-discovery is disabled; enter the IP manually.

## High network lag / troubleshooting

- A VPN does not guarantee lower ping. Prefer a nearby host on Ethernet, avoid saturated uploads/downloads, and check Radmin's connection status. Test ping, packet loss, and jitter between VPN addresses; ping alone cannot prove UDP game traffic is reaching the server. Check firewall rules if joining fails.
- Upstream v0.5.0 includes adaptive remote-rocket interpolation, which may smooth jitter at the cost of some display delay. It cannot remove network latency or packet loss. This setup preserves its default `updateRocketsPeriod=20` ms; changing it trades bandwidth for responsiveness and hasn't been benchmarked here.
- Use smaller rockets, keep all clients on the same mod build, and test with two players before four. If the button or chat fails, inspect the game's mod list/logs and upstream issue tracker. Conflicting mods and mismatched game versions can break synchronization. Do not open an irreplaceable world without a backup.

## Attribution

The multiplayer components are downloaded from [SFSPlayer-sys/Spaceflight-Simulator-MultiplayerMod](https://github.com/SFSPlayer-sys/Spaceflight-Simulator-MultiplayerMod), licensed GPL-3.0; source and license are available there. UITools is independently published by [cucumber-sp](https://github.com/cucumber-sp/UITools). Neither is bundled in this repository. The scripts are optional and do not modify the base game binaries.

## SFS NEW WORLD LAN server (different mod)

`Mods/SFS NEW WORLD/SFS NEW WORLD.dll` is **Allsh0's SFS NEW WORLD**, an unrelated
multiplayer mod. Its beta is client-only: servers are hosted privately by its
author, so the client cannot find anything on a LAN by itself. The experimental
server in [`neworld-lan/`](neworld-lan/README.md) implements that client's
protocol (discovery, join, rooms, chat, rocket relay) so a LAN group can play
together.

Run `multiplayer/neworld-lan/Play-LAN.cmd` on the host and use **Multiplayer →
SERVERS → Refresh (LAN)** on every machine. It needs .NET Framework 4.x (already
present on Windows 10/11) and does not use the SFSPlayer mod below — disable
`Multiplayer.dll` while testing it. It is unverified and has no moderation,
time-warp voting or world saving yet.

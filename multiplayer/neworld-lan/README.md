# SFS NEW WORLD — LAN server (experimental)

A small standalone LAN server for the **SFS NEW WORLD** beta client (`1.0.0-beta.1`,
protocol 6). It lets a group on the same LAN (or the same Radmin VPN / Hamachi
network) share rooms and a world, because the beta is distributed **client only**
and its dedicated server is not public.

This is an independent reimplementation of the wire protocol for
interoperability. It is **not** made, endorsed or supported by the SFS NEW WORLD
author, and it ships no part of the mod.

> Status: **work in progress.** The packet layouts, ports, discovery strings and
> version numbers were read out of the shipped client assembly; the handshake,
> room and chat flow are covered by a headless protocol test in CI, but in-game
> synchronisation still needs testing on a real Windows machine.

---

## What is implemented

| Area | Status |
| :--- | :--- |
| LAN discovery (`Refresh (LAN)`, UDP 9807, `MPSFS_DISCOVER_V1`) | implemented |
| Connect / password / version check / `JoinResponse` hail | implemented |
| Server list entry + rooms (list, create, join, leave, owner, invite codes) | implemented |
| Player list, join/leave notifications, colours | implemented |
| Chat relay (server sets the sender id) | implemented |
| World clock (`UpdateWorldTime`), server stats panel | implemented |
| Rockets: global id assignment, create/destroy echo, state relay, resync, authority | implemented (opaque relay) |
| Admin / moderation packets | implemented for names in `admins=` (kick, ban, mute, unmute) |
| Time warp voting | denied (server answers "not active") |
| World save to disk | not yet — the world lives as long as the server runs |
| Planets pack sync, cheats, per-player rockets | not implemented |

## Requirements

* Windows 7 SP1 / 10 / 11 (x64) with **.NET Framework 4.x** — already present on
  Windows 10 and 11. The build uses the `csc.exe` that ships with the framework,
  so no .NET SDK is needed.
* Spaceflight Simulator `1.6.x` with the **SFS NEW WORLD** beta client in `Mods\`.
* The SFSPlayer-based `Multiplayer.dll` (the other multiplayer mod in this
  repository) must be **disabled**: both mods patch the same game code and use
  different protocols.

## Prebuilt download

CI compiles, smoke-tests and publishes this folder on every push:

* release asset **`SFS-NEW-WORLD-Experimental-LAN-Server.zip`** — the compiled
  `NewWorldLanServer.exe`, `Lidgren.Network.dll`, both `.cmd` files, `server.cfg`
  and the docs, ready to drop next to `Spaceflight Simulator.exe`;
* the same folder ships inside the **Experimental Play Update** package.

If you unzip the release asset you can skip the compile step entirely; validation
of the archive happens in the build (`Start-LAN-Server.cmd` still rebuilds when
the source is newer, which is harmless).

## Quick start (host)

1. Put the whole game folder on a writable path and close the game.
   This folder can sit anywhere inside it — `multiplayer\neworld-lan\` is the
   conventional place, but the launcher also finds the game from the game root
   by searching up to four folders upwards.
2. Double-click **`Play-LAN.cmd`** — it opens the server window and then the game.
   *(Or run `Start-LAN-Server.cmd` alone if you only want the server; it does not
   need to know where the game is.)*
3. The first run compiles `NewWorldLanServer.exe` next to the script.
4. In the game: **Multiplayer → SERVERS → Refresh (LAN)**. The server appears
   with the name from `server.cfg`. Select it, press **JOIN SERVER**, enter the
   password, then pick or create a room in **ROOMS**.
5. Tell friends the address printed in the server window, e.g. `192.168.1.20:9806`.
   They use the same steps; if the LAN scan finds nothing they press
   **Add server** and enter that address.
| `admins` | *(empty)* | names that get the moderation menu and own the default room |

### Checking the settings you edited

`server.cfg` is read **once, at start-up**. Saving the file changes nothing
until you close the black window and run `Start-LAN-Server.cmd` again. The
start-up block echoes what it loaded:

```
  name        sfs liekg
  game port   9806   UDP, players connect here
  password    none
  room        'lie_kg'  8 players
  admins      lie_kg   (own the room, can kick/ban/mute)
```

If `admins` says `none`, that line of the file was not read (typo in the key,
spaces around `=`, or the server was not restarted).

## Two players on a LAN / VPN: what actually causes lag

* **`updaterate` is the biggest lever.** It is the rocket sample period the
  server advertises, in milliseconds: `20` is 50 updates/s per ship, `50` is 20/s,
  `100` is 10/s. The shipped `server.cfg` uses `50`. A 200-part ship at 20 ms
  fills a Wi-Fi or Radmin link fast; the delay you then feel is queueing, not
  distance. 1-3 ms ping on a real LAN is normal and never the problem.
* **Fragmentation.** One ship update can split into many UDP packets. The server
  now uses 512 KB send/receive buffers instead of Lidgren's 128 KB, so a launch
  burst is not dropped and retransmitted.
* **The join diagnostic is capped.** The console prints at most 30 packets per
  join and never the high-rate state packets: writing a hundred lines a second to
  a Windows 7 console stalls the receive thread, which *feels* like lag.
* **One simulator per ship** (see above) - two clients simulating the same craft
  was the other source of stutter.
* Keep `verbose=false` while playing. `--verbose` logs every packet and is for
  diagnosing, not for play.
* **The tick clock no longer drifts.** The loop used to sleep a hard 50 ms while
  adding a hard 0.05 s to the shared world time. Windows actually sleeps 50-65 ms,
  so the world clock ran slow against wall time for the length of a session, and
  clients interpolating against it read that as growing lag. It is now paced by the
  Stopwatch and advances by the *measured* elapsed time (clamped at 0.25 s so a
  stall never fast-forwards everyone).
* **Clock and stats packets are Unreliable.** `UpdateWorldTime` and `ServerStats`
  are snapshots: a newer one replaces the old, so ordering buys nothing. Sent as
  ReliableOrdered, a single lost UDP packet made the next samples wait behind a
  retransmit - the "ping spike" with 1 or 2 players where nothing else is moving.
* **Ping is measured 4x/s and printed.** The peer pings every 250 ms instead of 1 s,
  and each player in the log now reads `Name#id/room/Connected/2ms`. If that number
  is 1-3 ms while the in-game indicator shows hundreds, the indicator is a display
  artefact, not the link.

### Reading the ping number

| Where | What it is |
| :--- | :--- |
| server log, `DescribePlayers()` / MODERATION ping column | Lidgren `AverageRoundtripTime` for that connection - the measured value |
| in-game server list / player list | the client's own estimate; it is stale for the first second after connecting and only refreshes on its own ping interval |
| `ping <host>` in Windows | ICMP; not used by the game - only useful to prove the LAN itself is fine |

If the server prints 1-3 ms and the game feels laggy, the cost is simulation and
rendering (part count), not the network; if it prints 40+ ms over a LAN cable, a
switch or Wi-Fi power saving is in the path.

## Rooms, owners and admins

* **The first player in a room owns it.** Create a room and you own it; if the
  server made the room (`roomname=`), whoever joins it first takes it, and a room
  whose members all left gives ownership back to the next player who joins. The owner's name appears in the room list and
  the ROOMS panel, and `ROOM OWNER` packets are sent to everyone in the room.
* If the owner leaves, ownership moves to the player who has been in the room
  longest, and the change is broadcast.
* The room the server creates at start-up (`roomname=`) has **no owner** until an
  admin connects — the first admin to join takes it.
* **Moderation is opt-in by name.** Put your in-game name in `server.cfg`:

  ```
  admins=Alice,Bob
  ```

  Those names get the in-game player list with kick / ban / mute / unmute, and the
  server answers with the matching result lines. Bans last until the server is
  restarted (nothing is written to disk). Muted players keep playing but their
  chat is dropped.

## How the world is kept in sync

* **One simulator per ship.** The player currently flying a rocket owns its
  physics; every other client follows a cut-down, unreliable snapshot stream. If
  nobody is flying it, the player who built it simulates it. Authority is
  re-sent every 200 ms (`UpdatePlayerAuthority`), so handing a ship over is fast.
* **Snapshots vs. structure.** Rocket state, moves and part values travel
  unreliable (dropped frames are replaced by the next one). Anything that
  changes the ship — new parts destroyed, staging, engines, wheels, boosters,
  parachutes, resources — travels reliable and ordered, so ships never end up
  half-different on two machines.
* **Stable ids.** Rocket ids are assigned once, per room. A client that re-sends
  a creation while its first packet is still in flight gets the same id back
  instead of a ghost copy.
* The world clock is broadcast once per second per room; the client advances it
  locally in between (`--updaterate` controls how often rockets are sampled).

## If the client drops straight back to the hub

The server prints what a player sent for 20 seconds after they enter a room, so
the window usually tells you where it stopped:

```
17:05:28 JOIN  'lie_kq' (#0) entered #1 'LAN World'  1/8
17:05:28 INFO  diag 'lie_kq' sent UpdatePlayerControl (9 bytes)
17:05:29 INFO  diag 'lie_kq' sent CreateRocket (412 bytes)
17:05:31 LEAVE 'lie_kq' (#0) disconnected - Left world
```

* `Left world` is the client returning to the main menu on its own, not a kick.
  It usually means the client failed to build the world scene.
* The client's own reasons are in the game log:
  `%USERPROFILE%\AppData\LocalLow\Jundroo\Spaceflight Simulator\Player.log`
  — look for lines starting with `Multiplayer:`.
* No `diag` lines at all after `entered` means the client never got as far as
  sending anything, so the failure is in its world setup.

## What the server window shows

Every line is `time  LEVEL  message`, with the level coloured so a busy console
stays readable (`INFO` grey, `JOIN` green, `LEAVE` cyan, `CHAT` magenta, `WARN`
yellow, `ERROR` red, `DEBUG` dark grey and only with `--verbose`):

```
SFS NEW WORLD  -  LAN server (experimental)
protocol 6  |  mod 1.0.0-beta.1  |  unofficial, not made or endorsed by the mod author
------------------------------------------------------------------------------
  name        LAN World
  game port   9806   UDP, players connect here
  discovery   9807   UDP, needed for 'Refresh (LAN)'
  players     8 max, 8 per room, 16 rooms
  password    none
  address     192.168.1.20:9806
              127.0.0.1:9806
------------------------------------------------------------------------------
12:04:01 INFO  ready - keep this window open while playing, Ctrl+C stops the server
12:04:31 INFO  join request from 192.168.1.31:52004 - 'Alice' (game 1.6.00.16, mod 1.0.0-beta.1)
12:04:31 JOIN  'Alice' (#0) connected   1/8
12:04:33 JOIN  'Alice' (#0) entered #1 'LAN World'   1/8
12:04:40 CHAT  Alice: here we go
12:05:12 JOIN  'Bob' (#1) connected   2/8
12:05:14 INFO  'Bob' built a rocket - id #1 (local 0)
12:21:09 LEAVE 'Bob' (#1) disconnected
```

Refusals are one warning line followed by nothing else, for example
`12:09:02 WARN  refused 192.168.1.77:51890 - Wrong password.`

## Firewall

Allow, on the **private** network only:

```
UDP 9806   game traffic
UDP 9807   LAN discovery broadcast
```

If discovery is blocked the server simply will not appear in the list — add it
by IP instead. Do not forward these ports on a router.

## Configuration

Edit **`server.cfg`** (or pass the same keys on the command line, e.g.
`NewWorldLanServer.exe --password secret --maxplayers 6`):

| Key | Default | Meaning |
| :--- | :--- | :--- |
| `name` | `SFS NEW WORLD LAN` | name in the server browser |
| `password` | *(empty)* | join password, empty = none |
| `motd` | welcome text | server details message |
| `port` | `9806` | UDP game port |
| `discoveryport` | `9807` | UDP discovery port |
| `maxplayers` | `8` | connection limit |
| `maxrooms` | `16` | room limit |
| `roomsize` | `8` | default room size |
| `roomname` | `LAN World` | room created at startup |
| `difficulty` | `1` | byte handed to the clients |
| `starttime` | `1000000` | world clock handed to clients |
| `updaterate` | `20` | rocket update period (ms) advertised |
| `chatcooldown` | `3` | chat cooldown advertised |
| `verbose` | `false` | Lidgren protocol logging |

`NewWorldLanServer.exe --help` lists the same options.

## Troubleshooting

| Symptom | Likely cause |
| :--- | :--- |
| Server not listed | UDP 9807 blocked, or friends are on a different network/VPN. Add the server by IP. |
| "Server did not respond" when joining | UDP 9806 blocked, or the server crashed — check its window. |
| "Incompatible server version" | The client is not `1.0.0-beta.1` / protocol 6. |
| "Wrong password" | `password=` in `server.cfg`. |
| Client connects, then the world never loads | The room join or rocket echo failed: enable `verbose=true` and check the log. |
| Game shows two multiplayer menus / odd patches | SFSPlayer `Multiplayer.dll` is still enabled. |

Log lines worth reporting: everything the server window prints, plus
`%USERPROFILE%\AppData\LocalLow\Jundroo\Spaceflight Simulator\Player.log`.

## Files

```
NewWorldLanServer.cs   server source (single file, no dependencies beyond Lidgren)
Lidgren.Network.dll    MIT-licensed UDP library (2012.1.7.0), same version the mod uses
Start-LAN-Server.cmd   build + run the server
Play-LAN.cmd           start the server, then the game
server.cfg             settings
PROTOCOL.md            what was reverse engineered, for future work
```

## Attribution and legal notes

* SFS NEW WORLD is closed source and copyright its author. This folder contains
  none of its code; only the message formats needed to interoperate were read
  from the public client binary.
* `Lidgren.Network.dll` is MIT licensed — <https://github.com/lidgren/lidgren-network-gen3>.
* Spaceflight Simulator is copyright Jundroo. Back up your worlds before
  experimenting; the server does not write saves yet.

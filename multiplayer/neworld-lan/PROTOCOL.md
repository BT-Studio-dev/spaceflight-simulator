# SFS NEW WORLD wire protocol (reverse engineered)

Everything here was read from the shipped client assembly
`Mods/SFS NEW WORLD/SFS NEW WORLD.dll` (`SFS NEW WORLD.dll`, .NET Framework,
namespaces `MultiplayerSFS.Mod` / `MultiplayerSFS.Common`, with Lidgren.Network
2012.1.7.0 linked in). It documents what a server has to speak; it is not
official documentation.

## Constants

| Item | Value | Where |
| :--- | :--- | :--- |
| Protocol version | `6` | `BuildInfo.ProtocolVersion`, `Packet_JoinRequest.ctor` |
| Mod version | `1.0.0-beta.1` | `BuildInfo.ModVersion` |
| Supported game | SFS `1.6.x` | `BuildInfo.SupportedGameMajor/Minor` |
| Lidgren app identifier | `multiplayersfs` | `ClientManager.TryConnect` |
| Game port (default) | `9806` | `ClientManager.pendingPort`, `DiscoveryResponse.ctor` |
| Discovery port | `9807` | `LanScanner.ScanBlocking` default |
| Discovery request payload | UTF-8 `MPSFS_DISCOVER_V1` | `DiscoveryProtocol.Magic` |
| Discovery protocol version | `1` | `DiscoveryProtocol.ProtocolVersion` |

## Discovery (plain UDP, not Lidgren)

`LanScanner.ScanBlocking`:

1. Binds a `UdpClient`, `EnableBroadcast = true`, 100 ms receive timeout.
2. Sends the raw bytes of `MPSFS_DISCOVER_V1` to `<broadcast or host>:9807`.
3. Reads datagrams for ~1.5 s and parses each as JSON
   (`LanScanner.ParseResponse`), requiring the text to start with `{`.

The JSON object mirrors `MultiplayerSFS.Common.DiscoveryResponse`:

```json
{
  "protocolVersion": 1,
  "name": "My LAN",
  "port": 9806,
  "players": 0,
  "maxPlayers": 8,
  "rooms": 1,
  "maxRooms": 16,
  "version": "1.0.0-beta.1",
  "gameProtocol": 6,
  "gameVersion": "1.6",
  "motd": "Welcome",
  "tags": ""
}
```

`protocolVersion` must be `1` or the entry is dropped; an invalid `port`
falls back to `9806`. The same probe is used for "add server by IP", so one
UDP responder covers both the LAN list and manual addresses.

## Connection and join

The client connects with **Lidgren.NetConnect hail** built as
`NetDataExtensions.Write(this NetOutgoingMessage, INetData)` — the hail is the
serialized `Packet_JoinRequest` **without any packet-type byte**:

```
int32   ProtocolVersion
string  ModVersion
string  GameVersion
string  Username
string  Password          (plain text: there is no GetPasswordHash in this build)
float   IconColor.r       (3 floats, alpha is not sent)
float   IconColor.g
float   IconColor.b
```

The server must answer with `NetConnection.Approve(hail)` where the hail is the
serialized `Packet_JoinResponse`, again **without a type byte**
(`ClientManager.ReadHailJoinResponse` reads `ServerConnection.RemoteHailMessage`):

```
int32   ProtocolVersion   (6)
string  ModVersion        ("1.0.0-beta.1")
int32   PlayerId
double  UpdateRocketsPeriod
double  ChatMessageCooldown
double  WorldTime
double  SendTime
byte    Difficulty
```

## Data packets

After approval every message is:

```
byte    PacketType
...     payload (packet.Serialize)
```

`ClientManager.SendPacket` writes `(byte)packet.Type` and then `Serialize`.
String = Lidgren `Write(string)`; `bool` = 1 byte; `double`/`float` little
endian; colour = 3 floats (r, g, b); Vector2 = 2 floats; Double2 = 2 doubles
(`ExistingTypeExtensions.Write/ReadColor`, `ReadVector2`, `ReadDouble2`).

Collections are `int32 count` followed by the items inline
(`NetDataExtensions.WriteCollection` calls `msg.Write(count)`).

### Packet ids

```
 0 JoinRequest            11 UpdateRocketPrimary      22 TimewarpVote
 1 JoinResponse           12 UpdateRocketSecondary    23 TimewarpStatus
 2 PlayerConnected        13 DestroyPart              24 RoomListRequest
 3 PlayerDisconnected     14 UpdateStaging            25 RoomList
 4 UpdatePlayerControl    15 UpdatePart_EngineModule  26 CreateRoom
 5 UpdatePlayerAuthority  16 UpdatePart_WheelModule   27 JoinRoom
 6 UpdateWorldTime        17 UpdatePart_BoosterModule 28 LeaveRoom
 7 UpdatePlayerColor      18 UpdatePart_Parachute     29 RoomJoined
 8 SendChatMessage        19 UpdatePart_MoveModule    30 RoomJoinDenied
 9 CreateRocket           20 UpdatePart_Resource      31 RoomClosed
10 DestroyRocket          21 TimewarpRequest          32 PlayerList
                                                      33 ServerStats
                                                      34 Kicked
                                                      35 AdminRequestPlayers
                                                      36 AdminPlayerList
                                                      37 AdminAction
                                                      38 AdminResult
                                                      39 AdminState
                                                      40 RoomOwner
                                                      41 ResyncRequest
                                                      42 LaunchDenied
```

### Layouts used by the server

```
RoomInfoData      int Id, string Name, int PlayerCount, int MaxPlayers, bool IsPrivate, bool HasCode
PlayerInfoData    int Id, string Username, colour IconColor, int ControlledRocket, bool IsAdmin, bool IsMuted

RoomList          int count, RoomInfoData...
PlayerList        int count, PlayerInfoData...
PlayerConnected   int PlayerId, string Username, colour IconColor, bool PrintMessage
PlayerDisconnected int PlayerId
RoomOwner         int RoomId, int OwnerPlayerId, string OwnerUsername
RoomJoined        int RoomId, string Name, double WorldTime, double UpdateRocketsPeriod,
                  double ChatMessageCooldown, byte Difficulty, string Code, bool IsPrivate
RoomJoinDenied    string Reason
RoomClosed        string Reason
CreateRoom        string Name, bool IsPrivate, int MaxPlayers
JoinRoom          int RoomId, string Code
UpdateWorldTime   double WorldTime
UpdatePlayerControl  int PlayerId, int RocketId
UpdatePlayerColor    int PlayerId, colour Color
UpdatePlayerAuthority int count, int RocketId...
SendChatMessage   int SenderId, string Message
ServerStats       int Players, int MaxPlayers, int Rooms, int Vehicles, float TickMs, double UptimeSeconds
TimewarpStatus    int VoteId, bool Active, float SpeedMultiplier, double EndTime, bool WasApproved
ResyncRequest     int RocketId, string Reason
LaunchDenied      int LocalId, string Reason
Kicked            bool Banned, bool RoomBan, string Reason
```

### Rocket packets (relayed)

```
CreateRocket      double WorldTime, int LocalId, int GlobalId, bool ForLaunch, RocketState ...
DestroyRocket     double WorldTime, int RocketId, byte Reason
UpdateRocketPrimary   double WorldTime, int RocketId, Double2 Location, float Rotation, float AngularVelocity
UpdateRocketSecondary double WorldTime, int RocketId, float Input_Turn, Vector2 Input_Raw,
                      Vector2 Input_Horizontal, Vector2 Input_Vertical, float ThrottlePercent,
                      bool ThrottleOn, bool RCS
```

`RocketState` is a large nested structure; the server does not parse it. It
relays those packets byte for byte and only rewrites the four `GlobalId` bytes
of `CreateRocket` (offset 12: `8` bytes world time + `4` bytes local id).

`CreateRocket` with `GlobalId < 0` means "assign an id": the reference server
behaviour (`OnPacket_CreateRocket`) inserts the rocket, sets `GlobalId`, then
broadcasts the packet **to everyone including the sender**, so the sending
client can map its local id onto the global one. `DestroyRocket` and the update
packets carry global ids.

## Client-side expectations observed in IL

* `ClientManager.LoadWorld` does not download a world: it creates a local world
  from `JoinResponse`/`RoomJoined` (difficulty + world time) and loads the hub
  scene. Rockets arrive later as `CreateRocket` packets, so a joining player
  must be sent the stored `CreateRocket` payloads of the room.
* Chat is displayed from `SendChatMessage.SenderId`; the server should overwrite
  it with the connection's own player id.
* `UpdatePlayerAuthority` decides which client simulates which rocket; without
  it remote rockets do not move.

## Things not covered

Admin/moderation packets (`Admin*`, `Kicked`), time-warp voting, the planets
pack handshake, world persistence, and `RocketState` semantics are not
implemented in `NewWorldLanServer.cs`.

## Moderation (implemented since the first LAN build)

| Packet | Fields |
| :--- | :--- |
| `AdminRequestPlayers` 35 | *(empty)* — client asks for the full player list |
| `AdminPlayerList` 36 | `int count` + `AdminPlayerInfo` each: `int Id`, `string Username`, `int RoomId`, `string RoomName`, `bool IsAdmin`, `bool IsMuted`, `int PingMs` |
| `AdminAction` 37 | `byte Action`, `int TargetPlayerId`, `string Reason` |
| `AdminResult` 38 | `bool Success`, `byte Action`, `string TargetUsername`, `string Message` |
| `AdminState` 39 | `bool IsAdmin`, `string Message` |
| `Kicked` 34 | `bool Banned`, `bool RoomBan`, `string Reason` |

`TimewarpStatus` = `int VoteId`, `bool Active`, `float SpeedMultiplier`,
`double EndTime`, `bool WasApproved`. The client only closes its "Request
Timewarp" window when `Active` is true and `WasApproved` is false, so a server
that does not simulate time warp must answer with exactly that, never with
`Active = false`.

`AdminActionType`: `Kick = 0`, `Ban = 1`, `Mute = 2`, `Unmute = 3`. The server
only accepts these from players whose name is listed in `admins=`, and answers a
refusal with `AdminResult(false, ...)` instead of ignoring the request.

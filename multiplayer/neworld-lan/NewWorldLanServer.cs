// NewWorldLanServer.cs
//
// LAN server for the SFS NEW WORLD client (protocol 6, mod 1.0.0-beta.1).
//
// The NEW WORLD beta ships a client only: its dedicated server is not public.
// The client is a .NET Framework mod that talks Lidgren.Network over UDP and
// finds servers with a raw UDP broadcast on port 9807 (payload
// "MPSFS_DISCOVER_V1", JSON reply). This program implements the server half of
// that protocol so a LAN group can share a world.
//
// Packet layouts were taken from the shipped client assembly; see PROTOCOL.md.
//
// Build (Windows, .NET Framework 4.x is enough - no SDK required):
//   %WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:exe ^
//     /out:NewWorldLanServer.exe /r:Lidgren.Network.dll NewWorldLanServer.cs
//
// Run:
//   NewWorldLanServer.exe --name "My LAN" --password secret --port 9806

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Lidgren.Network;

namespace NewWorldLan
{
    internal static class Proto
    {
        internal const int ProtocolVersion = 6;
        internal const string ModVersion = "1.0.0-beta.1";
        internal const int DefaultPort = 9806;
        internal const int DiscoveryPort = 9807;
        internal const string DiscoveryMagic = "MPSFS_DISCOVER_V1";
        internal const string AppIdentifier = "multiplayersfs";

        internal enum P : byte
        {
            JoinRequest = 0,
            JoinResponse = 1,
            PlayerConnected = 2,
            PlayerDisconnected = 3,
            UpdatePlayerControl = 4,
            UpdatePlayerAuthority = 5,
            UpdateWorldTime = 6,
            UpdatePlayerColor = 7,
            SendChatMessage = 8,
            CreateRocket = 9,
            DestroyRocket = 10,
            UpdateRocketPrimary = 11,
            UpdateRocketSecondary = 12,
            DestroyPart = 13,
            UpdateStaging = 14,
            UpdatePart_EngineModule = 15,
            UpdatePart_WheelModule = 16,
            UpdatePart_BoosterModule = 17,
            UpdatePart_ParachuteModule = 18,
            UpdatePart_MoveModule = 19,
            UpdatePart_ResourceModule = 20,
            TimewarpRequest = 21,
            TimewarpVote = 22,
            TimewarpStatus = 23,
            RoomListRequest = 24,
            RoomList = 25,
            CreateRoom = 26,
            JoinRoom = 27,
            LeaveRoom = 28,
            RoomJoined = 29,
            RoomJoinDenied = 30,
            RoomClosed = 31,
            PlayerList = 32,
            ServerStats = 33,
            Kicked = 34,
            AdminRequestPlayers = 35,
            AdminPlayerList = 36,
            AdminAction = 37,
            AdminResult = 38,
            AdminState = 39,
            RoomOwner = 40,
            ResyncRequest = 41,
            LaunchDenied = 42
        }
    }

    internal sealed class Config
    {
        public int Port = Proto.DefaultPort;
        public int DiscoveryPort = Proto.DiscoveryPort;
        public string Name = "SFS NEW WORLD LAN";
        public string Password = "";
        public string Motd = "Welcome to the LAN server!";
        public int MaxPlayers = 8;
        public int MaxRooms = 16;
        public int DefaultRoomSize = 8;
        public int Difficulty = 1;              // byte sent to the client
        public double StartWorldTime = 1000000.0;
        public double UpdateRocketsPeriod = 20.0;
        public double ChatMessageCooldown = 3.0;
        public bool Verbose;
        public bool AutoJoinDefaultRoom = false;
        public string DefaultRoomName = "LAN World";

        public static Config Load(string[] args, out string error)
        {
            error = null;
            Config c = new Config();

            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "server.cfg");
            if (!File.Exists(path)) path = Path.Combine(Directory.GetCurrentDirectory(), "server.cfg");
            if (File.Exists(path))
            {
                try { ApplyFile(c, File.ReadAllLines(path)); }
                catch (Exception e) { error = "server.cfg: " + e.Message; return c; }
            }
            try { ApplyArgs(c, args); }
            catch (Exception e) { error = e.Message; }
            return c;
        }

        static void ApplyFile(Config c, string[] lines)
        {
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#' || line[0] == ';') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                c.Set(line.Substring(0, eq).Trim(), line.Substring(eq + 1).Trim());
            }
        }

        static void ApplyArgs(Config c, string[] args)
        {
            if (args == null) return;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (!a.StartsWith("--")) continue;
                string key = a.Substring(2);
                // A bare switch (--verbose, --autoroomin) parses as "true"; an
                // option with no value (--password) stays empty rather than "true".
                string value = "";
                int eq = key.IndexOf('=');
                if (eq > 0) { value = key.Substring(eq + 1); key = key.Substring(0, eq); }
                else if (i + 1 < args.Length && !args[i + 1].StartsWith("--")) { value = args[++i]; }
                c.Set(key, value);
            }
        }

        public void Set(string key, string value)
        {
            switch (key.ToLowerInvariant())
            {
                case "port": Port = ParsePort(value); break;
                case "discoveryport": DiscoveryPort = ParsePort(value); break;
                case "name": Name = value; break;
                case "password": Password = value; break;
                case "motd": Motd = value; break;
                case "maxplayers": MaxPlayers = Math.Max(1, int.Parse(value, CultureInfo.InvariantCulture)); break;
                case "maxrooms": MaxRooms = Math.Max(1, int.Parse(value, CultureInfo.InvariantCulture)); break;
                case "roomsize": DefaultRoomSize = Math.Max(1, int.Parse(value, CultureInfo.InvariantCulture)); break;
                case "difficulty": Difficulty = (int)Math.Max(0, Math.Min(255, int.Parse(value, CultureInfo.InvariantCulture))); break;
                case "starttime": StartWorldTime = double.Parse(value, CultureInfo.InvariantCulture); break;
                case "updaterate": UpdateRocketsPeriod = double.Parse(value, CultureInfo.InvariantCulture); break;
                case "chatcooldown": ChatMessageCooldown = double.Parse(value, CultureInfo.InvariantCulture); break;
                case "autoroomin": AutoJoinDefaultRoom = ParseBool(value); break;
                case "roomname": DefaultRoomName = value; break;
                case "verbose": Verbose = ParseBool(value); break;
                default: Log.Warn("Unknown setting: " + key); break;
            }
        }

        static bool ParseBool(string s)
        {
            s = (s ?? "").Trim().ToLowerInvariant();
            return s == "" || s == "1" || s == "true" || s == "yes" || s == "on";
        }

        static int ParsePort(string s)
        {
            int p = int.Parse(s, CultureInfo.InvariantCulture);
            if (p < 1 || p > 65535) throw new ArgumentOutOfRangeException("port", "Port must be 1-65535.");
            return p;
        }
    }

    internal static class Log
    {
        static readonly object Gate = new object();
        public static volatile bool Verbose;

        public static void Info(string m) { Write(ConsoleColor.Gray, "info", m); }
        public static void Warn(string m) { Write(ConsoleColor.Yellow, "warn", m); }
        public static void Error(string m) { Write(ConsoleColor.Red, "error", m); }
        public static void Debug(string m) { if (Verbose) Write(ConsoleColor.DarkGray, "debug", m); }

        static void Write(ConsoleColor color, string level, string message)
        {
            lock (Gate)
            {
                ConsoleColor old = Console.ForegroundColor;
                Console.ForegroundColor = color;
                Console.Write(DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " [" + level + "] ");
                Console.ForegroundColor = old;
                Console.WriteLine(message);
            }
        }
    }

    internal sealed class PlayerRec
    {
        public NetConnection Connection;
        public int Id;
        public string Name;
        public float R, G, B;
        public int RoomId = -1;
        public int ControlledRocket = -1;
        public bool Muted;
    }

    internal sealed class RoomRec
    {
        public int Id;
        public string Name;
        public bool IsPrivate;
        public string Code = "";
        public int MaxPlayers = 8;
        public int OwnerId = -1;
        public double WorldTime;
        public readonly List<int> Members = new List<int>();
    }

    internal sealed class RocketRec
    {
        public int Id;
        public int RoomId;
        public int OwnerId;
        public byte[] CreatePayload;   // full CreateRocket payload with the assigned global id
        public double LastUpdate;
    }

    internal sealed class LanServer
    {
        readonly object gate = new object();
        readonly Config cfg;
        readonly NetServer peer;
        readonly UdpClient discovery;
        readonly Thread loopThread;
        readonly Thread tickThread;
        volatile bool running;

        readonly Dictionary<NetConnection, PlayerRec> players = new Dictionary<NetConnection, PlayerRec>();
        readonly Dictionary<int, RoomRec> rooms = new Dictionary<int, RoomRec>();
        readonly Dictionary<int, RocketRec> rockets = new Dictionary<int, RocketRec>();
        int nextPlayerId;
        int nextRoomId = 1;
        int nextRocketId = 1;
        readonly DateTime started = DateTime.UtcNow;
        double lastStats = 0;
        double lastAuthority = 0;

        public LanServer(Config config)
        {
            cfg = config;
            Log.Verbose = config.Verbose;

            NetPeerConfiguration npc = new NetPeerConfiguration(Proto.AppIdentifier);
            npc.Port = cfg.Port;
            npc.MaximumConnections = Math.Max(16, cfg.MaxPlayers + 8);
            npc.ConnectionTimeout = 15f;
            npc.EnableMessageType(NetIncomingMessageType.ConnectionApproval);
            npc.EnableMessageType(NetIncomingMessageType.StatusChanged);
            npc.EnableMessageType(NetIncomingMessageType.UnconnectedData);
            npc.EnableMessageType(NetIncomingMessageType.WarningMessage);
            npc.EnableMessageType(NetIncomingMessageType.ErrorMessage);
            if (cfg.Verbose) npc.EnableMessageType(NetIncomingMessageType.VerboseDebugMessage);

            peer = new NetServer(npc);
            discovery = new UdpClient();
            discovery.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            discovery.ExclusiveAddressUse = false;
            discovery.Client.Bind(new IPEndPoint(IPAddress.Any, cfg.DiscoveryPort));

            loopThread = new Thread(NetworkLoop) { IsBackground = true, Name = "nw-network" };
            tickThread = new Thread(TickLoop) { IsBackground = true, Name = "nw-tick" };
        }

        // ---------------------------------------------------------------- start

        public void Start()
        {
            EnsureDefaultRoom();
            peer.Start();
            running = true;
            loopThread.Start();
            tickThread.Start();
            Log.Info("SFS NEW WORLD LAN server listening on UDP " + peer.Port + ".");
            Log.Info("LAN discovery replies on UDP " + cfg.DiscoveryPort + " (" + Proto.DiscoveryMagic + ").");
            Log.Info("Name: " + cfg.Name + " | max players: " + cfg.MaxPlayers +
                     " | password: " + (cfg.Password.Length == 0 ? "none" : "set") + ".");
            foreach (string ip in LocalAddresses())
                Log.Info("Friends can enter this address: " + ip + ":" + peer.Port);
            Log.Info("Press Ctrl+C to stop. Keep this window open while playing.");
        }

        public void Stop()
        {
            try { running = false; } catch { }
            try { peer.Shutdown("Server stopped"); } catch { }
            try { discovery.Close(); } catch { }
        }

        // -------------------------------------------------------------- threads

        void NetworkLoop()
        {
            while (running)
            {
                NetIncomingMessage im;
                bool any = false;
                while (running && (im = peer.ReadMessage()) != null)
                {
                    any = true;
                    try { Handle(im); }
                    catch (Exception e) { Log.Error("message handling failed: " + e); }
                    finally { peer.Recycle(im); }
                }
                if (!any) Thread.Sleep(2);
            }
        }

        void TickLoop()
        {
            while (running)
            {
                try
                {
                    double now = Now();
                    lock (gate)
                    {
                        foreach (RoomRec room in rooms.Values)
                        {
                            room.WorldTime += 0.05;   // 20 ticks per second
                        }

                        if (now - lastAuthority >= 0.2)
                        {
                            lastAuthority = now;
                            SendAuthorities();
                        }
                        if (now - lastStats >= 1.0)
                        {
                            lastStats = now;
                            SendStats();
                            SendWorldTimes();
                        }
                    }
                }
                catch (Exception e) { Log.Error("tick failed: " + e); }
                Thread.Sleep(50);
            }
        }

        // Stopwatch keeps counting past the 24.9 day wrap of Environment.TickCount.
        static readonly Stopwatch Clock = Stopwatch.StartNew();

        static double Now()
        {
            return Clock.Elapsed.TotalSeconds;
        }

        // ------------------------------------------------------------- incoming

        void Handle(NetIncomingMessage im)
        {
            switch (im.MessageType)
            {
                case NetIncomingMessageType.StatusChanged:
                    OnStatusChanged(im);
                    break;
                case NetIncomingMessageType.ConnectionApproval:
                    OnApproval(im);
                    break;
                case NetIncomingMessageType.UnconnectedData:
                    OnUnconnected(im);
                    break;
                case NetIncomingMessageType.Data:
                    OnData(im);
                    break;
                case NetIncomingMessageType.WarningMessage:
                    Log.Warn("lidgren: " + im.ReadString());
                    break;
                case NetIncomingMessageType.ErrorMessage:
                    Log.Error("lidgren: " + im.ReadString());
                    break;
                case NetIncomingMessageType.VerboseDebugMessage:
                    Log.Debug("lidgren: " + im.ReadString());
                    break;
            }
        }

        void OnStatusChanged(NetIncomingMessage im)
        {
            NetConnection connection = im.SenderConnection;
            NetConnectionStatus status = (NetConnectionStatus)im.ReadByte();
            if (status == NetConnectionStatus.Disconnected)
            {
                string reason = im.LengthBytes > 1 ? im.ReadString() : "";
                RemovePlayer(connection, reason);
            }
            else if (status == NetConnectionStatus.Connected)
            {
                Log.Info("Connection established from " + connection.RemoteEndPoint + ".");
                if (cfg.AutoJoinDefaultRoom) AutoJoinDefaultRoomFor(connection);
            }
            else
            {
                Log.Debug("status " + status + " for " + connection.RemoteEndPoint);
            }
        }

        void AutoJoinDefaultRoomFor(NetConnection connection)
        {
            lock (gate)
            {
                PlayerRec player;
                if (!players.TryGetValue(connection, out player)) return;
                RoomRec room;
                if (!rooms.TryGetValue(1, out room)) return;
                if (player.RoomId == room.Id) return;
                JoinRoom(player, room, room.Code);
                BroadcastRoomList();
            }
        }

        void OnUnconnected(NetIncomingMessage im)
        {
            // Plain discovery is handled by the UDP socket thread, but answer the
            // Lidgren flavour too in case a build uses DiscoverLocalPeers.
            if (im.LengthBytes > 0)
            {
                try
                {
                    string text = im.ReadString();
                    if (text == Proto.DiscoveryMagic) ReplyDiscovery(im.SenderEndPoint);
                }
                catch { }
            }
        }

        // ------------------------------------------------------------ handshake

        void OnApproval(NetIncomingMessage im)
        {
            NetConnection connection = im.SenderConnection;
            NetIncomingMessage hail = connection.RemoteHailMessage;
            if (hail == null)
            {
                Deny(connection, "No join request.");
                return;
            }

            int protocol;
            string modVersion, gameVersion, username, password;
            float r, g, b;
            try
            {
                protocol = hail.ReadInt32();
                modVersion = hail.ReadString();
                gameVersion = hail.ReadString();
                username = hail.ReadString();
                password = hail.ReadString();
                r = hail.ReadFloat();
                g = hail.ReadFloat();
                b = hail.ReadFloat();
            }
            catch (Exception e)
            {
                Deny(connection, "Malformed join request: " + e.Message);
                return;
            }

            Log.Info("Join request from " + connection.RemoteEndPoint + ": '" + username +
                     "' game " + (gameVersion ?? "?") + " mod " + (modVersion ?? "?"));

            lock (gate)
            {
                if (protocol != Proto.ProtocolVersion)
                {
                    Deny(connection, "Incompatible protocol " + protocol + " (this server speaks " + Proto.ProtocolVersion + ").");
                    return;
                }
                if (!string.Equals(modVersion, Proto.ModVersion, StringComparison.Ordinal))
                {
                    Deny(connection, "Incompatible mod version '" + modVersion + "' (server runs " + Proto.ModVersion + ").");
                    return;
                }
                if (string.IsNullOrWhiteSpace(username))
                {
                    Deny(connection, "Username cannot be empty.");
                    return;
                }
                if (players.Count >= cfg.MaxPlayers)
                {
                    Deny(connection, "Server is full (" + players.Count + "/" + cfg.MaxPlayers + ").");
                    return;
                }
                if (cfg.Password.Length > 0 && password != cfg.Password)
                {
                    Deny(connection, "Wrong password.");
                    return;
                }
                foreach (PlayerRec other in players.Values)
                {
                    if (string.Equals(other.Name, username, StringComparison.OrdinalIgnoreCase))
                    {
                        Deny(connection, "Username '" + username + "' is already in use.");
                        return;
                    }
                }

                PlayerRec player = new PlayerRec();
                player.Connection = connection;
                player.Id = nextPlayerId++;
                player.Name = username;
                player.R = r; player.G = g; player.B = b;

                NetOutgoingMessage approve = peer.CreateMessage();
                WriteJoinResponse(approve, player, cfg.StartWorldTime);
                connection.Approve(approve);

                players[connection] = player;
                Log.Info("Approved '" + username + "' as player #" + player.Id + " (" + players.Count + "/" + cfg.MaxPlayers + ").");
            }
        }

        void Deny(NetConnection connection, string reason)
        {
            Log.Warn("Denied " + connection.RemoteEndPoint + ": " + reason);
            try { connection.Deny(reason); } catch { }
        }

        void WriteJoinResponse(NetOutgoingMessage msg, PlayerRec player, double worldTime)
        {
            // Hail payload: JoinResponse fields only, no packet type byte.
            msg.Write(Proto.ProtocolVersion);
            msg.Write(Proto.ModVersion);
            msg.Write(player.Id);
            msg.Write(cfg.UpdateRocketsPeriod);
            msg.Write(cfg.ChatMessageCooldown);
            msg.Write(worldTime);
            msg.Write(Now());
            msg.Write((byte)cfg.Difficulty);
        }

        // ---------------------------------------------------------------- data

        void OnData(NetIncomingMessage im)
        {
            PlayerRec player;
            lock (gate) { players.TryGetValue(im.SenderConnection, out player); }
            if (player == null)
            {
                Log.Warn("Data from unknown connection " + im.SenderEndPoint + ", ignoring.");
                return;
            }

            byte type = im.ReadByte();
            switch ((Proto.P)type)
            {
                case Proto.P.RoomListRequest: OnRoomListRequest(player); break;
                case Proto.P.CreateRoom: OnCreateRoom(player, im); break;
                case Proto.P.JoinRoom: OnJoinRoom(player, im); break;
                case Proto.P.LeaveRoom: OnLeaveRoom(player); break;
                case Proto.P.SendChatMessage: OnChat(player, im); break;
                case Proto.P.UpdatePlayerControl: OnPlayerControl(player, im); break;
                case Proto.P.UpdatePlayerColor: OnPlayerColor(player, im); break;
                case Proto.P.CreateRocket: OnCreateRocket(player, im); break;
                case Proto.P.DestroyRocket: OnDestroyRocket(player, im); break;
                case Proto.P.ResyncRequest: OnResync(player, im); break;
                case Proto.P.TimewarpRequest: OnTimewarpRequest(player, im); break;
                case Proto.P.TimewarpVote: break;                 // no voting on a LAN server
                case Proto.P.AdminRequestPlayers: OnAdminRequestPlayers(player); break;
                case Proto.P.AdminAction: OnAdminAction(player, im); break;

                // Server-to-client packets: never relayed from a client.
                case Proto.P.JoinRequest:
                case Proto.P.JoinResponse:
                case Proto.P.PlayerConnected:
                case Proto.P.PlayerDisconnected:
                case Proto.P.PlayerList:
                case Proto.P.ServerStats:
                case Proto.P.RoomList:
                case Proto.P.RoomJoined:
                case Proto.P.RoomJoinDenied:
                case Proto.P.RoomClosed:
                case Proto.P.RoomOwner:
                case Proto.P.Kicked:
                case Proto.P.AdminPlayerList:
                case Proto.P.AdminResult:
                case Proto.P.AdminState:
                case Proto.P.UpdatePlayerAuthority:
                case Proto.P.UpdateWorldTime:
                case Proto.P.TimewarpStatus:
                case Proto.P.LaunchDenied:
                    Log.Debug("ignoring client-sent " + (Proto.P)type);
                    break;

                default:
                    // Rocket state updates and part updates are pure relays.
                    RelayExcept(player, (byte)type, im, NetDeliveryMethod.Unreliable);
                    break;
            }
        }

        // --------------------------------------------------------------- rooms

        void EnsureDefaultRoom()
        {
            RoomRec room = new RoomRec();
            room.Id = nextRoomId++;
            room.Name = cfg.DefaultRoomName;
            room.MaxPlayers = Math.Min(cfg.MaxPlayers, cfg.DefaultRoomSize);
            room.OwnerId = -1;
            room.WorldTime = cfg.StartWorldTime;
            rooms[room.Id] = room;
        }

        void OnRoomListRequest(PlayerRec player)
        {
            lock (gate)
            {
                NetOutgoingMessage msg = NewMessage(Proto.P.RoomList);
                msg.Write(rooms.Count);
                foreach (RoomRec room in rooms.Values)
                {
                    msg.Write(room.Id);
                    msg.Write(room.Name);
                    msg.Write(room.Members.Count);
                    msg.Write(room.MaxPlayers);
                    msg.Write(room.IsPrivate);
                    msg.Write(room.Code.Length > 0);
                }
                SendTo(player.Connection, msg, NetDeliveryMethod.ReliableOrdered);
            }
        }

        void OnCreateRoom(PlayerRec player, NetIncomingMessage im)
        {
            string name;
            bool isPrivate;
            int maxPlayers;
            try
            {
                name = im.ReadString();
                isPrivate = im.ReadBoolean();
                maxPlayers = im.ReadInt32();
            }
            catch (Exception e) { Log.Warn("bad CreateRoom from " + player.Name + ": " + e.Message); return; }

            lock (gate)
            {
                if (rooms.Count >= cfg.MaxRooms)
                {
                    SendRoomDenied(player, "The server has reached its room limit.");
                    return;
                }
                if (string.IsNullOrWhiteSpace(name)) name = "Room " + nextRoomId;
                if (maxPlayers < 1 || maxPlayers > cfg.MaxPlayers) maxPlayers = Math.Min(cfg.MaxPlayers, cfg.DefaultRoomSize);

                RoomRec room = new RoomRec();
                room.Id = nextRoomId++;
                room.Name = name;
                room.MaxPlayers = maxPlayers;
                room.IsPrivate = isPrivate;
                room.OwnerId = player.Id;
                room.WorldTime = cfg.StartWorldTime;
                if (isPrivate) room.Code = MakeCode();
                rooms[room.Id] = room;

                Log.Info("'" + player.Name + "' created room #" + room.Id + " '" + room.Name + "'.");
                JoinRoom(player, room, "");
                BroadcastRoomList();
            }
        }

        void OnJoinRoom(PlayerRec player, NetIncomingMessage im)
        {
            int roomId;
            string code;
            try
            {
                roomId = im.ReadInt32();
                code = im.ReadString() ?? "";
            }
            catch (Exception e) { Log.Warn("bad JoinRoom from " + player.Name + ": " + e.Message); return; }

            lock (gate)
            {
                RoomRec room;
                if (!rooms.TryGetValue(roomId, out room))
                {
                    SendRoomDenied(player, "That room no longer exists.");
                    return;
                }
                if (room.Code.Length > 0 && !string.Equals(room.Code, code, StringComparison.OrdinalIgnoreCase))
                {
                    SendRoomDenied(player, "Wrong invite code.");
                    return;
                }
                if (room.Members.Count >= room.MaxPlayers && !room.Members.Contains(player.Id))
                {
                    SendRoomDenied(player, "That room is full.");
                    return;
                }
                JoinRoom(player, room, code);
            }
        }

        void JoinRoom(PlayerRec player, RoomRec room, string code)
        {
            if (player.RoomId == room.Id) return;
            if (player.RoomId >= 0) LeaveRoomInternal(player);

            player.RoomId = room.Id;
            player.Muted = false; // Mutes apply only while in this room.
            room.Members.Add(player.Id);
            // The first player to join an ownerless default room becomes its owner.
            if (room.OwnerId < 0) room.OwnerId = player.Id;

            NetOutgoingMessage joined = NewMessage(Proto.P.RoomJoined);
            joined.Write(room.Id);
            joined.Write(room.Name);
            joined.Write(room.WorldTime);
            joined.Write(cfg.UpdateRocketsPeriod);
            joined.Write(cfg.ChatMessageCooldown);
            joined.Write((byte)cfg.Difficulty);
            joined.Write(room.Code);
            joined.Write(room.IsPrivate);
            SendTo(player.Connection, joined, NetDeliveryMethod.ReliableOrdered);

            NetOutgoingMessage owner = NewMessage(Proto.P.RoomOwner);
            owner.Write(room.Id);
            owner.Write(room.OwnerId);
            owner.Write(room.OwnerId >= 0 ? NameOf(room.OwnerId) : "");
            SendTo(player.Connection, owner, NetDeliveryMethod.ReliableOrdered);

            SendPlayerListToRoom(room.Id);

            NetOutgoingMessage connected = NewMessage(Proto.P.PlayerConnected);
            connected.Write(player.Id);
            connected.Write(player.Name);
            connected.Write(player.R);
            connected.Write(player.G);
            connected.Write(player.B);
            connected.Write(true);
            BroadcastRoom(room.Id, connected, NetDeliveryMethod.ReliableOrdered, player.Id);

            // Existing rockets are replayed so the newcomer sees the current world.
            foreach (RocketRec rocket in rockets.Values)
            {
                if (rocket.RoomId != room.Id) continue;
                SendRaw(player.Connection, (byte)Proto.P.CreateRocket, rocket.CreatePayload, NetDeliveryMethod.ReliableOrdered);
            }

            Log.Info("'" + player.Name + "' joined room #" + room.Id + " (" + room.Members.Count + "/" + room.MaxPlayers + ").");
        }

        void OnLeaveRoom(PlayerRec player)
        {
            lock (gate)
            {
                if (player.RoomId < 0) return;
                LeaveRoomInternal(player);
                BroadcastRoomList();
            }
        }

        void LeaveRoomInternal(PlayerRec player)
        {
            RoomRec room;
            if (!rooms.TryGetValue(player.RoomId, out room)) { player.RoomId = -1; return; }
            room.Members.Remove(player.Id);
            player.RoomId = -1;
            player.Muted = false;

            NetOutgoingMessage left = NewMessage(Proto.P.PlayerDisconnected);
            left.Write(player.Id);
            BroadcastRoom(room.Id, left, NetDeliveryMethod.ReliableOrdered, player.Id);

            if (room.Members.Count == 0)
            {
                if (room.OwnerId == player.Id)
                {
                    if (room.Id == 1) room.OwnerId = -1;
                    else
                    {
                        rooms.Remove(room.Id);
                        Log.Info("Room #" + room.Id + " removed (owner left).");
                    }
                }
            }
            else if (room.OwnerId == player.Id)
            {
                room.OwnerId = room.Members[0];
                NetOutgoingMessage owner = NewMessage(Proto.P.RoomOwner);
                owner.Write(room.Id);
                owner.Write(room.OwnerId);
                owner.Write(NameOf(room.OwnerId));
                BroadcastRoom(room.Id, owner, NetDeliveryMethod.ReliableOrdered, -1);
            }
        }

        void SendRoomDenied(PlayerRec player, string reason)
        {
            NetOutgoingMessage msg = NewMessage(Proto.P.RoomJoinDenied);
            msg.Write(reason);
            SendTo(player.Connection, msg, NetDeliveryMethod.ReliableOrdered);
            Log.Info("Room request from '" + player.Name + "' denied: " + reason);
        }

        void BroadcastRoomList()
        {
            NetOutgoingMessage msg = NewMessage(Proto.P.RoomList);
            msg.Write(rooms.Count);
            foreach (RoomRec room in rooms.Values)
            {
                msg.Write(room.Id);
                msg.Write(room.Name);
                msg.Write(room.Members.Count);
                msg.Write(room.MaxPlayers);
                msg.Write(room.IsPrivate);
                msg.Write(room.Code.Length > 0);
            }
            BroadcastAll(msg, NetDeliveryMethod.ReliableOrdered);
        }

        // ------------------------------------------------------------- players

        void SendPlayerList(PlayerRec to)
        {
            List<PlayerRec> inRoom = RoomPlayers(to.RoomId);
            NetOutgoingMessage msg = NewMessage(Proto.P.PlayerList);
            msg.Write(inRoom.Count);
            foreach (PlayerRec p in inRoom)
            {
                msg.Write(p.Id);
                msg.Write(p.Name);
                msg.Write(p.R);
                msg.Write(p.G);
                msg.Write(p.B);
                msg.Write(p.ControlledRocket);
                msg.Write(false);   // isAdmin
                msg.Write(p.Muted);
            }
            SendTo(to.Connection, msg, NetDeliveryMethod.ReliableOrdered);
        }

        List<PlayerRec> RoomPlayers(int roomId)
        {
            List<PlayerRec> list = new List<PlayerRec>();
            foreach (PlayerRec p in players.Values) if (p.RoomId == roomId) list.Add(p);
            return list;
        }

        string NameOf(int playerId)
        {
            foreach (PlayerRec p in players.Values) if (p.Id == playerId) return p.Name;
            return "";
        }

        void RemovePlayer(NetConnection connection, string reason)
        {
            lock (gate)
            {
                PlayerRec player;
                if (!players.TryGetValue(connection, out player)) return;
                players.Remove(connection);

                Log.Info("'" + player.Name + "' disconnected" + (string.IsNullOrEmpty(reason) ? "." : (": " + reason)));

                if (player.RoomId >= 0)
                {
                    int roomId = player.RoomId;
                    LeaveRoomInternal(player);
                    foreach (RoomRec room in rooms.Values) SendPlayerListToRoom(room.Id);
                    Log.Debug("player left room #" + roomId);
                }
                BroadcastAll(PlayerDisconnectedPacket(player.Id), NetDeliveryMethod.ReliableOrdered);
                BroadcastRoomList();

                // Rockets owned by a player who left stay in the world but are handed to others.
                SendAuthorities();
            }
        }

        NetOutgoingMessage PlayerDisconnectedPacket(int id)
        {
            NetOutgoingMessage msg = NewMessage(Proto.P.PlayerDisconnected);
            msg.Write(id);
            return msg;
        }

        void SendPlayerListToRoom(int roomId)
        {
            List<PlayerRec> members = RoomPlayers(roomId);
            if (members.Count == 0) return;
            NetOutgoingMessage msg = NewMessage(Proto.P.PlayerList);
            msg.Write(members.Count);
            foreach (PlayerRec p in members)
            {
                msg.Write(p.Id);
                msg.Write(p.Name);
                msg.Write(p.R);
                msg.Write(p.G);
                msg.Write(p.B);
                msg.Write(p.ControlledRocket);
                msg.Write(false);
                msg.Write(p.Muted);
            }
            BroadcastRoom(roomId, msg, NetDeliveryMethod.ReliableOrdered, -1);
        }

        // ------------------------------------------------------ room moderation

        bool IsRoomOwner(PlayerRec player)
        {
            RoomRec room;
            return player.RoomId >= 0 && rooms.TryGetValue(player.RoomId, out room)
                && room.OwnerId == player.Id;
        }

        void OnAdminRequestPlayers(PlayerRec requester)
        {
            lock (gate)
            {
                if (!IsRoomOwner(requester)) return;
                List<PlayerRec> members = RoomPlayers(requester.RoomId);
                NetOutgoingMessage msg = NewMessage(Proto.P.AdminPlayerList);
                msg.Write(members.Count);
                foreach (PlayerRec member in members)
                {
                    msg.Write(member.Id);
                    msg.Write(member.Name);
                    msg.Write(member.RoomId);
                    msg.Write(rooms[member.RoomId].Name);
                    msg.Write(false); // No server-wide admin role in this build.
                    msg.Write(member.Muted);
                    msg.Write((int)(member.Connection.AverageRoundtripTime * 1000));
                }
                SendTo(requester.Connection, msg, NetDeliveryMethod.ReliableOrdered);
            }
        }

        void AdminResult(PlayerRec requester, bool success, byte action, string target, string message)
        {
            NetOutgoingMessage msg = NewMessage(Proto.P.AdminResult);
            msg.Write(success);
            msg.Write(action);
            msg.Write(target ?? "");
            msg.Write(message);
            SendTo(requester.Connection, msg, NetDeliveryMethod.ReliableOrdered);
        }

        void OnAdminAction(PlayerRec requester, NetIncomingMessage im)
        {
            byte action;
            int targetId;
            string reason;
            try { action = im.ReadByte(); targetId = im.ReadInt32(); reason = im.ReadString(); }
            catch { return; }
            lock (gate)
            {
                if (!IsRoomOwner(requester))
                {
                    AdminResult(requester, false, action, "", "Only the current room owner can moderate.");
                    return;
                }
                PlayerRec target = null;
                foreach (PlayerRec p in players.Values)
                    if (p.Id == targetId) { target = p; break; }
                if (target == null || target.RoomId != requester.RoomId || target.Id == requester.Id)
                {
                    AdminResult(requester, false, action, "", "Choose another player in your room.");
                    return;
                }
                if (action == 2 || action == 3) // Mute / unmute, scoped to this room session.
                {
                    target.Muted = action == 2;
                    AdminResult(requester, true, action, target.Name, target.Muted ? "Muted in this room." : "Unmuted.");
                    SendPlayerListToRoom(requester.RoomId);
                    OnAdminRequestPlayers(requester);
                }
                else if (action == 0) // Kick: disconnect, not a persistent ban.
                {
                    AdminResult(requester, true, action, target.Name, "Player disconnected; they can reconnect.");
                    target.Connection.Disconnect("Removed by the room owner.");
                }
                else
                {
                    // Never report a ban unless it is actually enforced.
                    AdminResult(requester, false, action, target.Name, "Ban is not supported in this experimental server.");
                }
            }
        }

        // ---------------------------------------------------------------- chat

        void OnChat(PlayerRec player, NetIncomingMessage im)
        {
            string message;
            try
            {
                im.ReadInt32();                 // sender id supplied by the client - never trusted
                message = im.ReadString();
            }
            catch (Exception e) { Log.Warn("bad chat from " + player.Name + ": " + e.Message); return; }

            if (string.IsNullOrWhiteSpace(message)) return;
            if (message.Length > 400) message = message.Substring(0, 400);

            lock (gate)
            {
                if (player.RoomId < 0 || player.Muted) return;
                Log.Info("[" + player.Name + "] " + message);
                NetOutgoingMessage outMsg = NewMessage(Proto.P.SendChatMessage);
                outMsg.Write(player.Id); // Never trust a sender id supplied by a client.
                outMsg.Write(message);
                BroadcastRoom(player.RoomId, outMsg, NetDeliveryMethod.ReliableOrdered, -1);
            }
        }

        // ------------------------------------------------------------- players

        void OnPlayerControl(PlayerRec player, NetIncomingMessage im)
        {
            int playerId, rocketId;
            try
            {
                playerId = im.ReadInt32();
                rocketId = im.ReadInt32();
            }
            catch { return; }

            lock (gate)
            {
                if (playerId != player.Id)
                {
                    Log.Debug("ignoring control packet with mismatched player id from " + player.Name);
                    return;
                }
                player.ControlledRocket = rocketId;

                NetOutgoingMessage msg = NewMessage(Proto.P.UpdatePlayerControl);
                msg.Write(player.Id);
                msg.Write(rocketId);
                BroadcastAll(msg, NetDeliveryMethod.ReliableOrdered);
                SendAuthorities();
            }
        }

        void OnPlayerColor(PlayerRec player, NetIncomingMessage im)
        {
            float r, g, b;
            try
            {
                im.ReadInt32();
                r = im.ReadFloat(); g = im.ReadFloat(); b = im.ReadFloat();
            }
            catch { return; }

            lock (gate)
            {
                player.R = r; player.G = g; player.B = b;
                NetOutgoingMessage msg = NewMessage(Proto.P.UpdatePlayerColor);
                msg.Write(player.Id);
                msg.Write(player.R); msg.Write(player.G); msg.Write(player.B);
                BroadcastAll(msg, NetDeliveryMethod.ReliableOrdered);
            }
        }

        // -------------------------------------------------------------- rockets

        void OnCreateRocket(PlayerRec player, NetIncomingMessage im)
        {
            byte[] payload = ReadRest(im);
            if (payload == null || payload.Length < 17)
            {
                Log.Warn("bad CreateRocket from " + player.Name);
                return;
            }

            int globalId = BitConverter.ToInt32(payload, 12);
            int localId = BitConverter.ToInt32(payload, 8);

            lock (gate)
            {
                if (player.RoomId < 0)
                {
                    Log.Warn("'" + player.Name + "' created a rocket outside a room; ignoring.");
                    return;
                }

                RocketRec known = null;
                bool exists = globalId >= 0 && rockets.TryGetValue(globalId, out known) && known.RoomId == player.RoomId;
                if (!exists)
                {
                    globalId = nextRocketId++;
                    Array.Copy(BitConverter.GetBytes(globalId), 0, payload, 12, 4);
                    known = new RocketRec();
                    known.Id = globalId;
                    known.RoomId = player.RoomId;
                    known.OwnerId = player.Id;
                    rockets[globalId] = known;
                    Log.Info("'" + player.Name + "' launched rocket #" + globalId + " (local " + localId + ").");
                }
                known.CreatePayload = payload;
                known.LastUpdate = Now();

                // The client expects the echo: it maps its local id onto the assigned global id.
                BroadcastRoom(player.RoomId, PacketFromBytes(Proto.P.CreateRocket, payload), NetDeliveryMethod.ReliableOrdered, -1);
            }
        }

        void OnDestroyRocket(PlayerRec player, NetIncomingMessage im)
        {
            byte[] payload = ReadRest(im);
            if (payload == null || payload.Length < 13) return;
            int rocketId = BitConverter.ToInt32(payload, 8);

            lock (gate)
            {
                RocketRec rocket;
                if (rockets.TryGetValue(rocketId, out rocket) && rocket.RoomId == player.RoomId)
                {
                    rockets.Remove(rocketId);
                    Log.Debug("rocket #" + rocketId + " destroyed by '" + player.Name + "'.");
                }
                BroadcastRoom(player.RoomId, PacketFromBytes(Proto.P.DestroyRocket, payload), NetDeliveryMethod.ReliableOrdered, player.Id);
            }
        }

        void OnResync(PlayerRec player, NetIncomingMessage im)
        {
            int rocketId;
            try { rocketId = im.ReadInt32(); }
            catch { return; }

            lock (gate)
            {
                RocketRec rocket;
                if (rockets.TryGetValue(rocketId, out rocket) && rocket.CreatePayload != null)
                {
                    SendRaw(player.Connection, (byte)Proto.P.CreateRocket, rocket.CreatePayload, NetDeliveryMethod.ReliableOrdered);
                    Log.Debug("resync of rocket #" + rocketId + " sent to '" + player.Name + "'.");
                }
            }
        }

        void OnTimewarpRequest(PlayerRec player, NetIncomingMessage im)
        {
            int voteId = 0;
            try
            {
                im.ReadInt32();      // requester id
                im.ReadFloat();      // duration
                im.ReadFloat();      // speed
                voteId = im.ReadInt32();
            }
            catch { }

            // Single-player-style timewarp is not simulated: deny politely.
            NetOutgoingMessage status = NewMessage(Proto.P.TimewarpStatus);
            status.Write(voteId);
            status.Write(false);
            status.Write(0f);
            status.Write(0.0);
            status.Write(false);
            SendTo(player.Connection, status, NetDeliveryMethod.ReliableOrdered);
        }

        void SendAuthorities()
        {
            Dictionary<int, List<int>> owned = new Dictionary<int, List<int>>();
            foreach (PlayerRec p in players.Values) owned[p.Id] = new List<int>();

            foreach (RocketRec rocket in rockets.Values)
            {
                List<int> list;
                if (rocket.OwnerId >= 0 && owned.TryGetValue(rocket.OwnerId, out list) && PlayerInRoom(rocket.OwnerId, rocket.RoomId))
                    list.Add(rocket.Id);
            }

            foreach (PlayerRec p in players.Values)
            {
                if (p.RoomId < 0) continue;
                List<int> ids = owned[p.Id];
                // A player's controlled rocket always follows the player.
                if (p.ControlledRocket >= 0 && !ids.Contains(p.ControlledRocket) && rockets.ContainsKey(p.ControlledRocket))
                    ids.Add(p.ControlledRocket);

                NetOutgoingMessage msg = NewMessage(Proto.P.UpdatePlayerAuthority);
                msg.Write(ids.Count);
                foreach (int id in ids) msg.Write(id);
                SendTo(p.Connection, msg, NetDeliveryMethod.ReliableOrdered);
            }
        }

        bool PlayerInRoom(int playerId, int roomId)
        {
            foreach (PlayerRec p in players.Values) if (p.Id == playerId) return p.RoomId == roomId;
            return false;
        }

        // ------------------------------------------------------------ broadcasts

        void SendStats()
        {
            int roomCount = rooms.Count;
            int vehicleCount = rockets.Count;
            float tickMs = 0f;
            double uptime = (DateTime.UtcNow - started).TotalSeconds;

            NetOutgoingMessage msg = NewMessage(Proto.P.ServerStats);
            msg.Write(players.Count);
            msg.Write(cfg.MaxPlayers);
            msg.Write(roomCount);
            msg.Write(vehicleCount);
            msg.Write(tickMs);
            msg.Write(uptime);
            BroadcastAll(msg, NetDeliveryMethod.ReliableOrdered);
        }

        void SendWorldTimes()
        {
            foreach (RoomRec room in rooms.Values)
            {
                NetOutgoingMessage msg = NewMessage(Proto.P.UpdateWorldTime);
                msg.Write(room.WorldTime);
                BroadcastRoom(room.Id, msg, NetDeliveryMethod.ReliableOrdered, -1);
            }
        }

        void RelayExcept(PlayerRec player, byte type, NetIncomingMessage im, NetDeliveryMethod method)
        {
            byte[] payload = ReadRest(im);
            if (payload == null) return;
            lock (gate)
            {
                if (player.RoomId < 0) return;
                BroadcastRoom(player.RoomId, PacketFromBytes((Proto.P)type, payload), method, player.Id);
            }
        }

        NetOutgoingMessage NewMessage(Proto.P type)
        {
            NetOutgoingMessage msg = peer.CreateMessage();
            msg.Write((byte)type);
            return msg;
        }

        NetOutgoingMessage PacketFromBytes(Proto.P type, byte[] payload)
        {
            NetOutgoingMessage msg = peer.CreateMessage();
            msg.Write((byte)type);
            msg.Write(payload, 0, payload.Length);
            return msg;
        }

        void SendRaw(NetConnection connection, byte type, byte[] payload, NetDeliveryMethod method)
        {
            if (payload == null) return;
            NetOutgoingMessage msg = peer.CreateMessage();
            msg.Write(type);
            msg.Write(payload, 0, payload.Length);
            SendTo(connection, msg, method);
        }

        void SendTo(NetConnection connection, NetOutgoingMessage msg, NetDeliveryMethod method)
        {
            if (connection == null || connection.Status != NetConnectionStatus.Connected) return;
            peer.SendMessage(msg, connection, method);
        }

        void BroadcastAll(NetOutgoingMessage msg, NetDeliveryMethod method)
        {
            // Iterate our own table: peer.Connections is owned by the network thread
            // and may be modified while we are sending. Lock is re-entrant, so
            // callers that already hold it are fine. Lidgren recycles an outgoing
            // message once every send has completed, so one instance may be handed
            // to several connections.
            lock (gate)
            {
                foreach (PlayerRec p in players.Values)
                {
                    if (p.Connection.Status != NetConnectionStatus.Connected) continue;
                    peer.SendMessage(msg, p.Connection, method);
                }
            }
        }

        void BroadcastRoom(int roomId, NetOutgoingMessage msg, NetDeliveryMethod method, int exceptPlayerId)
        {
            foreach (PlayerRec p in players.Values)
            {
                if (p.RoomId != roomId) continue;
                if (p.Id == exceptPlayerId) continue;
                if (p.Connection.Status != NetConnectionStatus.Connected) continue;
                peer.SendMessage(msg, p.Connection, method);
            }
        }

        static readonly Random Rng = new Random();

        static string MakeCode()
        {
            const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            StringBuilder sb = new StringBuilder(6);
            lock (Rng)
            {
                for (int i = 0; i < 6; i++) sb.Append(alphabet[Rng.Next(alphabet.Length)]);
            }
            return sb.ToString();
        }

        static byte[] ReadRest(NetIncomingMessage im)
        {
            int remaining = im.LengthBytes - im.PositionInBytes;
            if (remaining <= 0) return null;
            return im.ReadBytes(remaining);
        }

        // ------------------------------------------------------------ discovery

        public void DiscoveryLoop()
        {
            while (running)
            {
                try
                {
                    IPEndPoint remote = new IPEndPoint(IPAddress.Any, 0);
                    byte[] data = discovery.Receive(ref remote);
                    if (data == null || data.Length == 0) continue;
                    string text = Encoding.UTF8.GetString(data).Trim();
                    if (text == Proto.DiscoveryMagic)
                    {
                        byte[] reply = Encoding.UTF8.GetBytes(DiscoveryJson());
                        discovery.Send(reply, reply.Length, remote);
                        Log.Debug("discovery reply to " + remote);
                    }
                }
                catch (SocketException)
                {
                    if (!running) return;
                }
                catch (ObjectDisposedException) { return; }
                catch (Exception e) { Log.Debug("discovery: " + e.Message); }
            }
        }

        void ReplyDiscovery(IPEndPoint remote)
        {
            try
            {
                byte[] reply = Encoding.UTF8.GetBytes(DiscoveryJson());
                discovery.Send(reply, reply.Length, remote);
            }
            catch { }
        }

        string DiscoveryJson()
        {
            int roomCount, playerCount;
            lock (gate)
            {
                roomCount = rooms.Count;
                playerCount = players.Count;
            }
            StringBuilder sb = new StringBuilder(256);
            sb.Append('{');
            sb.Append("\"protocolVersion\":1,");
            sb.Append("\"name\":").Append(Json(cfg.Name)).Append(',');
            sb.Append("\"port\":").Append(cfg.Port).Append(',');
            sb.Append("\"players\":").Append(playerCount).Append(',');
            sb.Append("\"maxPlayers\":").Append(cfg.MaxPlayers).Append(',');
            sb.Append("\"rooms\":").Append(roomCount).Append(',');
            sb.Append("\"maxRooms\":").Append(cfg.MaxRooms).Append(',');
            sb.Append("\"version\":").Append(Json(Proto.ModVersion)).Append(',');
            sb.Append("\"gameProtocol\":").Append(Proto.ProtocolVersion).Append(',');
            sb.Append("\"gameVersion\":\"1.6\",");
            sb.Append("\"motd\":").Append(Json(cfg.Motd)).Append(',');
            sb.Append("\"tags\":\"\"");
            sb.Append('}');
            return sb.ToString();
        }

        static string Json(string value)
        {
            if (value == null) value = "";
            StringBuilder sb = new StringBuilder(value.Length + 8);
            sb.Append('"');
            foreach (char c in value)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        public static List<string> LocalAddresses()
        {
            List<string> list = new List<string>();
            try
            {
                foreach (IPAddress address in Dns.GetHostAddresses(Dns.GetHostName()))
                {
                    if (address.AddressFamily == AddressFamily.InterNetwork) list.Add(address.ToString());
                }
            }
            catch { }
            if (!list.Contains("127.0.0.1")) list.Add("127.0.0.1");
            return list;
        }
    }

    internal static class Program
    {
        static LanServer serverInstance;

        static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Banner();

            if (args.Length > 0 && (args[0] == "--help" || args[0] == "-h" || args[0] == "/?"))
            {
                Usage();
                return 0;
            }

            string error;
            Config cfg = Config.Load(args, out error);
            if (error != null) { Log.Error(error); return 2; }

            try
            {
                serverInstance = new LanServer(cfg);
                Console.CancelKeyPress += delegate(object sender, ConsoleCancelEventArgs e)
                {
                    e.Cancel = true;
                    Shutdown();
                };
                serverInstance.Start();

                Thread discovery = new Thread(serverInstance.DiscoveryLoop) { IsBackground = true, Name = "nw-discovery" };
                discovery.Start();

                while (true) Thread.Sleep(500);
            }
            catch (Exception e)
            {
                Log.Error(e.ToString());
                return 1;
            }
        }

        static void Shutdown()
        {
            Log.Info("Stopping...");
            if (serverInstance != null) serverInstance.Stop();
            Environment.Exit(0);
        }

        static void Banner()
        {
            Console.WriteLine("SFS NEW WORLD - LAN server (experimental)");
            Console.WriteLine("Protocol " + Proto.ProtocolVersion + " | mod " + Proto.ModVersion + " | not affiliated with the mod author");
            Console.WriteLine(new string('-', 72));
        }

        static void Usage()
        {
            Console.WriteLine("Usage: NewWorldLanServer.exe [--key value ...]");
            Console.WriteLine("  --port 9806              UDP game port (players connect here)");
            Console.WriteLine("  --discoveryport 9807     UDP LAN discovery port");
            Console.WriteLine("  --name \"My LAN\"          server name shown in the browser");
            Console.WriteLine("  --password secret        empty means no password");
            Console.WriteLine("  --maxplayers 8           connection limit");
            Console.WriteLine("  --maxrooms 16            room limit");
            Console.WriteLine("  --roomname \"LAN World\"   default room created at startup");
            Console.WriteLine("  --difficulty 1           byte sent to clients (game difficulty)");
            Console.WriteLine("  --starttime 1000000      initial world time in seconds");
            Console.WriteLine("  --updaterate 20          rocket update period (ms) sent to clients");
            Console.WriteLine("  --chatcooldown 3         chat cooldown (seconds) sent to clients");
            Console.WriteLine("  --autoroomin true        keep a default room available");
            Console.WriteLine("  --verbose                log Lidgren debug messages");
            Console.WriteLine("The same keys can be put in server.cfg next to the executable.");
        }
    }
}

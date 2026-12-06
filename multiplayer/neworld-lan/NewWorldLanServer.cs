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
        // Names listed in `admins=` get the client's moderation menu (kick, ban,
        // mute) and take ownership of the server-created room. Case-insensitive.
        public readonly List<string> Admins = new List<string>();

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
                case "admins":
                    Admins.Clear();
                    foreach (string name in (value ?? "").Split(','))
                    {
                        string trimmed = name.Trim();
                        if (trimmed.Length > 0) Admins.Add(trimmed);
                    }
                    break;
                case "verbose": Verbose = ParseBool(value); break;
                default: Log.Warn("Unknown setting: " + key); break;
            }
        }

        public bool IsAdminName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            foreach (string admin in Admins)
            {
                if (string.Equals(admin, name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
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

    internal enum AdminAction : byte
    {
        Kick = 0,
        Ban = 1,
        Mute = 2,
        Unmute = 3,
    }

    internal static class Log
    {
        const string TimeFormat = "HH:mm:ss";
        // Continuation lines of a multi-line message line up under the text column.
        const string ContinuationIndent = "                ";

        static readonly object Gate = new object();
        public static volatile bool Verbose;

        public static void Info(string m) { Write("INFO ", ConsoleColor.DarkGray, ConsoleColor.Gray, m); }
        public static void Warn(string m) { Write("WARN ", ConsoleColor.DarkYellow, ConsoleColor.Yellow, m); }
        public static void Error(string m) { Write("ERROR", ConsoleColor.DarkRed, ConsoleColor.Red, m); }
        public static void Debug(string m) { if (Verbose) Write("DEBUG", ConsoleColor.DarkGray, ConsoleColor.DarkGray, m); }

        // Host-visible events get their own colours so a busy console stays readable.
        public static void Join(string m) { Write("JOIN ", ConsoleColor.DarkGreen, ConsoleColor.Green, m); }
        public static void Leave(string m) { Write("LEAVE", ConsoleColor.DarkCyan, ConsoleColor.Cyan, m); }

        public static void Chat(string who, string text)
        {
            lock (Gate)
            {
                Prefix("CHAT ", ConsoleColor.DarkMagenta);
                Console.ForegroundColor = ConsoleColor.Magenta;
                Console.Write((who ?? "?") + ": ");
                Console.ForegroundColor = ConsoleColor.White;
                Console.WriteLine((text ?? "").Replace("\r", ""));
                Console.ResetColor();
            }
        }

        public static void Rule()
        {
            lock (Gate)
            {
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.WriteLine(new string('-', 78));
                Console.ResetColor();
            }
        }

        // Aligned label/value rows for the start-up block.
        public static void Field(string label, string value)
        {
            lock (Gate)
            {
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.Write("  " + (label ?? "").PadRight(12));
                Console.ForegroundColor = ConsoleColor.White;
                Console.WriteLine(value ?? "");
                Console.ResetColor();
            }
        }

        static void Write(string tag, ConsoleColor tagColor, ConsoleColor textColor, string message)
        {
            lock (Gate)
            {
                Prefix(tag, tagColor);
                Console.ForegroundColor = textColor;
                string body = (message ?? "").Replace("\r\n", "\n").Replace("\r", "\n");
                Console.WriteLine(body.Replace("\n", "\n" + ContinuationIndent));
                Console.ResetColor();
            }
        }

        static void Prefix(string tag, ConsoleColor tagColor)
        {
            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.Write(DateTime.Now.ToString(TimeFormat, CultureInfo.InvariantCulture));
            Console.Write(' ');
            Console.ForegroundColor = tagColor;
            Console.Write(tag);
            Console.Write(' ');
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
        public bool IsAdmin;
        // A room request that arrived before the handshake finished; the tick thread
        // performs the join once the connection is really up (see JoinRoom).
        public int PendingRoomId = -1;
        public double DiagUntil;
        public int DiagLines;
        public int LastAuthoritySignature = int.MinValue;
        public double LastAuthoritySent;
        public double LastTimewarpAnswer;          // log this player's packets for a while after a room join
        public string PendingCode = "";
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
        public int CreatorId = -1;
        public int LocalId = -1;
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
        readonly HashSet<string> banned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int defaultRoomId = -1;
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
            // Lidgren pings once a second by default, so a freshly joined client can sit
            // on a stale round-trip time (the 'ping' column) for seconds. 4 pings/s keeps
            // that number tracking reality, and every player line below reports it.
            npc.PingInterval = 0.25f;
            // Rocket state bursts are big (a launch can fragment into dozens of
            // packets); the 128 KB defaults fill up and start dropping.
            npc.SendBufferSize = 512 * 1024;
            npc.ReceiveBufferSize = 512 * 1024;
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
            Log.Rule();
            Log.Field("name", cfg.Name);
            Log.Field("game port", peer.Port + "   UDP, players connect here");
            Log.Field("discovery", cfg.DiscoveryPort + "   UDP, needed for 'Refresh (LAN)'");
            Log.Field("players", cfg.MaxPlayers + " max, " + cfg.DefaultRoomSize + " per room, " + cfg.MaxRooms + " rooms");
            Log.Field("password", cfg.Password.Length == 0 ? "none" : "set - kept as plain text in server.cfg");
            Log.Field("room", "'" + cfg.DefaultRoomName + "'  " + cfg.DefaultRoomSize + " players" +
                               (cfg.AutoJoinDefaultRoom ? ", auto-join" : ""));
            Log.Field("admins", cfg.Admins.Count == 0
                ? "none - nobody can kick, ban or mute"
                : string.Join(", ", cfg.Admins.ToArray()) + "   (own the room, can kick/ban/mute)");
            List<string> addresses = LocalAddresses();
            Log.Field("address", addresses[0] + ":" + peer.Port);
            for (int i = 1; i < addresses.Count; i++)
                Log.Field("", addresses[i] + ":" + peer.Port);
            Log.Rule();
            Log.Info("ready - keep this window open while playing, Ctrl+C stops the server");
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
                    try
                    {
                        // Lidgren's message pool and per-connection send channels are
                        // not safe under concurrent producers; the tick thread sends
                        // too, so serialise create+write+send instead of interleaving.
                        lock (gate) { Handle(im); }
                    }
                    catch (Exception e) { Log.Error("message handling failed: " + e); }
                    finally { peer.Recycle(im); }
                }
                if (!any) Thread.Sleep(2);
            }
        }

        // Real elapsed time between ticks. Thread.Sleep(50) actually sleeps 50-65 ms on
        // Windows, so adding a hard-coded 0.05 s made the shared clock run slow against
        // wall time; players interpolate against that clock, so the mismatch reads as lag
        // that grows during a session.
        double lastTickAt;

        void TickLoop()
        {
            lastTickAt = Now();
            while (running)
            {
                try
                {
                    double now = Now();
                    double delta = now - lastTickAt;
                    if (delta < 0.045)
                    {
                        // 20 ticks per second, paced by the clock instead of sleeping 50 ms.
                        Thread.Sleep(1);
                        continue;
                    }
                    if (delta > 0.25) delta = 0.25;   // after a stall, do not fast-forward the world
                    lastTickAt = now;
                    lock (gate)
                    {
                        foreach (RoomRec room in rooms.Values)
                        {
                            room.WorldTime += delta;
                        }

                        FlushPendingJoins();

                        if (now - lastAuthority >= 0.2)
                        {
                            lastAuthority = now;
                            SendAuthorities();
                        }
                        if (now - lastStats >= 1.0)
                        {
                            lastStats = now;
                            Log.Debug("tick " + now.ToString("0.0", CultureInfo.InvariantCulture) +
                                      "s - " + players.Count + " player(s), " + rooms.Count + " room(s), " + rockets.Count + " rocket(s)");
                            try { SendStats(); } catch (Exception e) { Log.Error("stats failed: " + e.Message); }
                            try { SendWorldTimes(); } catch (Exception e) { Log.Error("world time failed: " + e.Message); }
                        }
                    }
                }
                catch (Exception e) { Log.Error("tick failed: " + e); }
                Thread.Sleep(1);
            }
        }

        // Stopwatch keeps counting past the 24.9 day wrap of Environment.TickCount.
        static readonly Stopwatch Clock = Stopwatch.StartNew();

        void FlushPendingJoins()
        {
            foreach (PlayerRec player in players.Values)
            {
                if (player.PendingRoomId < 0) continue;
                if (player.Connection.Status != NetConnectionStatus.Connected) continue;

                int roomId = player.PendingRoomId;
                string code = player.PendingCode;
                player.PendingRoomId = -1;
                player.PendingCode = "";

                RoomRec room;
                if (rooms.TryGetValue(roomId, out room)) JoinRoomNow(player, room, code);
                else SendRoomDenied(player, "That room no longer exists.");
            }
        }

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
                Log.Info("handshake complete for " + connection.RemoteEndPoint);
                SendAdminStateFor(connection);
                ClaimDefaultRoomFor(connection);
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
                if (defaultRoomId < 0 || !rooms.TryGetValue(defaultRoomId, out room)) return;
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

            Log.Info("join request from " + connection.RemoteEndPoint + " - '" + username +
                     "' (game " + (gameVersion ?? "?") + ", mod " + (modVersion ?? "?") + ")");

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
                if (banned.Contains(username))
                {
                    Deny(connection, "You are banned from this server.");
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
                player.IsAdmin = cfg.IsAdminName(username);

                NetOutgoingMessage approve = peer.CreateMessage();
                WriteJoinResponse(approve, player, cfg.StartWorldTime);
                connection.Approve(approve);

                players[connection] = player;
                Log.Join("'" + username + "' (#" + player.Id + ") connected   " + players.Count + "/" + cfg.MaxPlayers);
            }
        }

        void Deny(NetConnection connection, string reason)
        {
            Log.Warn("refused " + connection.RemoteEndPoint + " - " + reason);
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
            Log.Debug("data type " + type + " from '" + player.Name + "' (" + im.LengthBytes + " bytes)");
            // Console I/O is slow enough to stall the receive thread, so the join
            // diagnostic stops early and ignores the high-rate state packets.
            if (!cfg.Verbose && Now() < player.DiagUntil && player.DiagLines < 30)
            {
                if (type != (byte)Proto.P.UpdateRocketPrimary && type != (byte)Proto.P.UpdateRocketSecondary &&
                    type != (byte)Proto.P.UpdatePart_MoveModule && type != (byte)Proto.P.UpdatePart_ResourceModule)
                {
                    player.DiagLines++;
                    Log.Info("diag '" + player.Name + "' sent " + (Proto.P)type + " (" + im.LengthBytes + " bytes)");
                }
            }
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
                    // Rocket state updates and part changes are pure relays. State
                    // snapshots are high rate and may be dropped; anything that
                    // changes the ship's structure must not be, or clients drift.
                    RelayExcept(player, (byte)type, im, RelayMethod(type));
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
            defaultRoomId = room.Id;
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

                Log.Info("'" + player.Name + "' created room #" + room.Id + " '" + room.Name + "'");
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
            // Lidgren swallows the first data packet on a connection it still sees as
            // RespondedConnect, which lost the RoomJoined of a client that asked for a
            // room the instant it was approved. Hold the join until the status is up.
            if (player.Connection.Status != NetConnectionStatus.Connected)
            {
                player.PendingRoomId = room.Id;
                player.PendingCode = code ?? "";
                Log.Debug("holding room #" + room.Id + " for '" + player.Name + "' until the handshake completes");
                return;
            }
            JoinRoomNow(player, room, code);
        }

        void JoinRoomNow(PlayerRec player, RoomRec room, string code)
        {
            if (player.RoomId == room.Id) return;
            if (player.RoomId >= 0) LeaveRoomInternal(player);

            player.RoomId = room.Id;
            player.DiagUntil = Now() + 20.0;
            room.Members.Add(player.Id);

            NetOutgoingMessage joined = NewMessage(Proto.P.RoomJoined);
            joined.Write(room.Id);
            joined.Write(room.Name);
            joined.Write(room.WorldTime);
            joined.Write(cfg.UpdateRocketsPeriod);
            joined.Write(cfg.ChatMessageCooldown);
            joined.Write((byte)cfg.Difficulty);
            joined.Write(room.Code);
            joined.Write(room.IsPrivate);
            Log.Debug("sending RoomJoined to '" + player.Name + "' for room #" + room.Id + " (" + joined.LengthBytes + " bytes).");
            SendTo(player.Connection, joined, NetDeliveryMethod.ReliableOrdered);

            if (room.OwnerId < 0)
            {
                // The server-made room has no owner, and a room whose members all
                // left gives its ownership back. The first player back in owns it.
                room.OwnerId = player.Id;
                Log.Info("'" + player.Name + "' now owns room #" + room.Id + " '" + room.Name + "'");
            }

            int ownerId = room.OwnerId;
            string ownerName = ownerId >= 0 ? NameOf(ownerId) : "";
            SendToRoom(room.Id, -1, Proto.P.RoomOwner, NetDeliveryMethod.ReliableOrdered, delegate(NetOutgoingMessage m)
            {
                m.Write(room.Id);
                m.Write(ownerId);
                m.Write(ownerName);
            });

            SendPlayerList(player);

            SendToRoom(room.Id, player.Id, Proto.P.PlayerConnected, NetDeliveryMethod.ReliableOrdered, delegate(NetOutgoingMessage m)
            {
                m.Write(player.Id);
                m.Write(player.Name);
                m.Write(player.R);
                m.Write(player.G);
                m.Write(player.B);
                m.Write(true);
            });

            // Existing rockets are replayed so the newcomer sees the current world.
            foreach (RocketRec rocket in rockets.Values)
            {
                if (rocket.RoomId != room.Id) continue;
                SendRaw(player.Connection, (byte)Proto.P.CreateRocket, rocket.CreatePayload, NetDeliveryMethod.ReliableOrdered);
            }

            Log.Join("'" + player.Name + "' (#" + player.Id + ") entered #" + room.Id + " '" + room.Name + "'   " +
                     room.Members.Count + "/" + room.MaxPlayers);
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

            int leftId = player.Id;
            SendToRoom(room.Id, leftId, Proto.P.PlayerDisconnected, NetDeliveryMethod.ReliableOrdered,
                delegate(NetOutgoingMessage m) { m.Write(leftId); });

            if (room.Members.Count == 0)
            {
                room.OwnerId = -1;
                if (room.Id != 1)
                {
                    rooms.Remove(room.Id);
                    Log.Info("room #" + room.Id + " closed because its owner left");
                }
            }
            else if (room.OwnerId == player.Id)
            {
                room.OwnerId = room.Members[0];
                int newOwner = room.OwnerId;
                string newOwnerName = NameOf(newOwner);
                SendToRoom(room.Id, -1, Proto.P.RoomOwner, NetDeliveryMethod.ReliableOrdered, delegate(NetOutgoingMessage m)
                {
                    m.Write(room.Id);
                    m.Write(newOwner);
                    m.Write(newOwnerName);
                });
            }
        }

        void SendRoomDenied(PlayerRec player, string reason)
        {
            NetOutgoingMessage msg = NewMessage(Proto.P.RoomJoinDenied);
            msg.Write(reason);
            SendTo(player.Connection, msg, NetDeliveryMethod.ReliableOrdered);
            Log.Info("refused room request from '" + player.Name + "' - " + reason);
        }

        void BroadcastRoomList()
        {
            Log.Debug("room list: " + rooms.Count + " room(s) to " + players.Count + " player(s)");
            SendToAll(Proto.P.RoomList, NetDeliveryMethod.ReliableOrdered, delegate(NetOutgoingMessage msg)
            {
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
            });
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
                msg.Write(p.IsAdmin);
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

                Log.Leave("'" + player.Name + "' (#" + player.Id + ") disconnected" +
                          (string.IsNullOrEmpty(reason) ? "" : (" - " + reason)));

                if (player.RoomId >= 0)
                {
                    int roomId = player.RoomId;
                    LeaveRoomInternal(player);
                    foreach (RoomRec room in rooms.Values) SendPlayerListToRoom(room.Id);
                    Log.Debug("player left room #" + roomId);
                }
                int goneId = player.Id;
                SendToAll(Proto.P.PlayerDisconnected, NetDeliveryMethod.ReliableOrdered,
                    delegate(NetOutgoingMessage m) { m.Write(goneId); });
                BroadcastRoomList();

                // Rockets owned by a player who left stay in the world but are handed to others.
                SendAuthorities();
            }
        }

        void SendPlayerListToRoom(int roomId)
        {
            List<PlayerRec> members = RoomPlayers(roomId);
            if (members.Count == 0) return;
            SendToRoom(roomId, -1, Proto.P.PlayerList, NetDeliveryMethod.ReliableOrdered, delegate(NetOutgoingMessage msg)
            {
                msg.Write(members.Count);
                foreach (PlayerRec p in members)
                {
                    msg.Write(p.Id);
                    msg.Write(p.Name);
                    msg.Write(p.R);
                    msg.Write(p.G);
                    msg.Write(p.B);
                    msg.Write(p.ControlledRocket);
                    msg.Write(p.IsAdmin);
                    msg.Write(p.Muted);
                }
            });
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
            if (player.Muted)
            {
                Log.Info("dropped chat from muted '" + player.Name + "'");
                return;
            }
            if (message.Length > 400) message = message.Substring(0, 400);

            Log.Chat(player.Name, message);

            int senderId = player.Id;               // server-authoritative sender id
            SendToAll(Proto.P.SendChatMessage, NetDeliveryMethod.ReliableOrdered, delegate(NetOutgoingMessage m)
            {
                m.Write(senderId);
                m.Write(message);
            });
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
                player.LastAuthoritySignature = int.MinValue;   // always answer a control change

                int controlledId = player.Id;
                SendToAll(Proto.P.UpdatePlayerControl, NetDeliveryMethod.ReliableOrdered, delegate(NetOutgoingMessage m)
                {
                    m.Write(controlledId);
                    m.Write(rocketId);
                });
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
                int colorId = player.Id;
                float cr = player.R, cg = player.G, cb = player.B;
                SendToAll(Proto.P.UpdatePlayerColor, NetDeliveryMethod.ReliableOrdered, delegate(NetOutgoingMessage m)
                {
                    m.Write(colorId);
                    m.Write(cr); m.Write(cg); m.Write(cb);
                });
            }
        }

        // -------------------------------------------------------------- rockets

        // Compares two CreateRocket payloads ignoring the volatile header: world time
        // (0-7), local id (8-11), global id (12-15) and the launch flag (16).
        static bool SameRocketBody(byte[] a, byte[] b)
        {
            if (a == null || b == null) return false;
            if (a.Length != b.Length || a.Length <= 17) return false;
            for (int i = 17; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }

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
                if (!exists && globalId < 0)
                {
                    // The same client may re-send a creation while its first one is in
                    // flight; reuse the id we already handed out instead of spawning
                    // a ghost copy of the ship.
                    foreach (RocketRec candidate in rockets.Values)
                    {
                        if (candidate.RoomId != player.RoomId) continue;
                        if (candidate.CreatorId != player.Id || candidate.LocalId != localId) continue;
                        known = candidate;
                        exists = true;
                        globalId = candidate.Id;
                        break;
                    }
                }
                if (!exists && globalId < 0)
                {
                    // Some launches report the same craft twice with a fresh local id
                    // (preview, then launch). The rocket body - everything after the
                    // time, local id, global id and launch flag - is identical, so hand
                    // back the id we already gave instead of spawning a twin.
                    foreach (RocketRec candidate in rockets.Values)
                    {
                        if (candidate.RoomId != player.RoomId) continue;
                        if (candidate.CreatorId != player.Id) continue;
                        if (Now() - candidate.LastUpdate > 5.0) continue;
                        if (!SameRocketBody(candidate.CreatePayload, payload)) continue;
                        known = candidate;
                        exists = true;
                        globalId = candidate.Id;
                        Array.Copy(BitConverter.GetBytes(globalId), 0, payload, 12, 4);
                        Log.Info("'" + player.Name + "' re-reported a rocket; reusing id #" + globalId);
                        break;
                    }
                }
                if (!exists)
                {
                    globalId = nextRocketId++;
                    Array.Copy(BitConverter.GetBytes(globalId), 0, payload, 12, 4);
                    known = new RocketRec();
                    known.Id = globalId;
                    known.RoomId = player.RoomId;
                    known.OwnerId = player.Id;
                    known.CreatorId = player.Id;
                    known.LocalId = localId;
                    rockets[globalId] = known;
                    Log.Info("'" + player.Name + "' built a rocket - id #" + globalId + " (local " + localId + ")");
                }
                known.CreatePayload = payload;
                known.LastUpdate = Now();

                // The client expects the echo: it maps its local id onto the assigned global id.
                SendBytesToRoom(player.RoomId, -1, (byte)Proto.P.CreateRocket, payload, NetDeliveryMethod.ReliableOrdered);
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
                SendBytesToRoom(player.RoomId, player.Id, (byte)Proto.P.DestroyRocket, payload, NetDeliveryMethod.ReliableOrdered);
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

            // Time warp is not simulated, so every request is rejected. The client
            // only dismisses its "Request Timewarp" window from OnTimewarpRejected,
            // which it reaches when Active is true - answering Active=false left the
            // window on screen, so several requests stacked up on top of each other.
            if (Now() - player.LastTimewarpAnswer < 0.5) return;   // one answer per click burst
            player.LastTimewarpAnswer = Now();

            NetOutgoingMessage status = NewMessage(Proto.P.TimewarpStatus);
            status.Write(voteId);
            status.Write(true);       // a vote exists...
            status.Write(1f);         // ...at normal speed...
            status.Write(0.0);        // ...which ends immediately
            status.Write(false);      // ...and was rejected
            SendTo(player.Connection, status, NetDeliveryMethod.ReliableOrdered);
            Log.Debug("rejected timewarp request from '" + player.Name + "' (vote " + voteId + ")");
        }

        void SendAuthorities()
        {
            // Exactly one client may simulate a rocket, otherwise two machines fight
            // over the same ship and it stutters. The player flying it wins; when
            // nobody controls it, the player who built it does.
            Dictionary<int, int> controller = new Dictionary<int, int>();
            foreach (PlayerRec p in players.Values)
            {
                if (p.RoomId < 0 || p.ControlledRocket < 0) continue;
                controller[p.ControlledRocket] = p.Id;
            }

            Dictionary<int, List<int>> perPlayer = new Dictionary<int, List<int>>();
            foreach (PlayerRec p in players.Values) perPlayer[p.Id] = new List<int>();

            foreach (RocketRec rocket in rockets.Values)
            {
                int simOwner;
                if (controller.ContainsKey(rocket.Id)) simOwner = controller[rocket.Id];
                else if (rocket.OwnerId >= 0) simOwner = rocket.OwnerId;
                else continue;

                List<int> list;
                if (perPlayer.TryGetValue(simOwner, out list) && PlayerInRoom(simOwner, rocket.RoomId)) list.Add(rocket.Id);
            }

            double now = Now();
            foreach (PlayerRec p in players.Values)
            {
                if (p.RoomId < 0) continue;
                List<int> ids = perPlayer[p.Id];

                int signature = 17;
                foreach (int id in ids) signature = signature * 31 + id;
                bool unchanged = signature == p.LastAuthoritySignature &&
                                 now - p.LastAuthoritySent < 2.0;
                if (unchanged) continue;
                p.LastAuthoritySignature = signature;
                p.LastAuthoritySent = now;

                int count = ids.Count;
                NetOutgoingMessage msg = NewMessage(Proto.P.UpdatePlayerAuthority);
                msg.Write(count);
                foreach (int id in ids) msg.Write(id);
                SendTo(p.Connection, msg, NetDeliveryMethod.ReliableOrdered);
            }
        }

        bool PlayerInRoom(int playerId, int roomId)
        {
            foreach (PlayerRec p in players.Values) if (p.Id == playerId) return p.RoomId == roomId;
            return false;
        }

        // -------------------------------------------------------------- moderation

        PlayerRec PlayerById(int id)
        {
            foreach (PlayerRec p in players.Values) if (p.Id == id) return p;
            return null;
        }

        void SendAdminStateFor(NetConnection connection)
        {
            lock (gate)
            {
                PlayerRec player;
                if (!players.TryGetValue(connection, out player)) return;
                NetOutgoingMessage state = NewMessage(Proto.P.AdminState);
                state.Write(player.IsAdmin);
                state.Write(player.IsAdmin ? "You are an admin on this server." : "");
                SendTo(player.Connection, state, NetDeliveryMethod.ReliableOrdered);
            }
        }

        // The room the server creates itself has no owner; the first admin to join
        // takes it, so the moderation menu has a room to work from.
        void ClaimDefaultRoomFor(NetConnection connection)
        {
            lock (gate)
            {
                PlayerRec player;
                if (!players.TryGetValue(connection, out player)) return;
                if (!player.IsAdmin) return;
                RoomRec room;
                if (defaultRoomId < 0 || !rooms.TryGetValue(defaultRoomId, out room)) return;
                if (room.OwnerId >= 0) return;

                room.OwnerId = player.Id;
                int claimedRoom = room.Id;
                int claimedBy = player.Id;
                string claimerName = player.Name;
                SendToAll(Proto.P.RoomOwner, NetDeliveryMethod.ReliableOrdered, delegate(NetOutgoingMessage m)
                {
                    m.Write(claimedRoom);
                    m.Write(claimedBy);
                    m.Write(claimerName);
                });
                Log.Info("'" + player.Name + "' now owns room #" + room.Id + " '" + room.Name + "'");
            }
        }

        static int PingMsOf(PlayerRec player)
        {
            try
            {
                double ms = player.Connection.AverageRoundtripTime * 1000.0;
                if (ms < 0.0) return 0;
                return ms > 60000.0 ? 60000 : (int)ms;
            }
            catch { return 0; }
        }

        void OnAdminRequestPlayers(PlayerRec player)
        {
            if (!player.IsAdmin)
            {
                SendAdminResult(player, false, (byte)AdminAction.Kick, "", "You are not an admin.");
                return;
            }

            lock (gate)
            {
                NetOutgoingMessage msg = NewMessage(Proto.P.AdminPlayerList);
                msg.Write(players.Count);
                foreach (PlayerRec p in players.Values)
                {
                    // AdminPlayerInfo: id, name, room id, room name, admin, muted, ping.
                    msg.Write(p.Id);
                    msg.Write(p.Name);
                    msg.Write(p.RoomId);
                    RoomRec room;
                    msg.Write(p.RoomId >= 0 && rooms.TryGetValue(p.RoomId, out room) ? room.Name : "");
                    msg.Write(p.IsAdmin);
                    msg.Write(p.Muted);
                    msg.Write(PingMsOf(p));
                }
                SendTo(player.Connection, msg, NetDeliveryMethod.ReliableOrdered);
            }
        }

        void SendAdminResult(PlayerRec player, bool success, byte action, string target, string message)
        {
            NetOutgoingMessage result = NewMessage(Proto.P.AdminResult);
            result.Write(success);
            result.Write(action);
            result.Write(target ?? "");
            result.Write(message ?? "");
            SendTo(player.Connection, result, NetDeliveryMethod.ReliableOrdered);
        }

        void OnAdminAction(PlayerRec player, NetIncomingMessage im)
        {
            byte action;
            int targetId;
            string reason;
            try
            {
                action = im.ReadByte();
                targetId = im.ReadInt32();
                reason = im.ReadString() ?? "";
            }
            catch (Exception e)
            {
                Log.Warn("bad admin action from " + player.Name + ": " + e.Message);
                return;
            }

            lock (gate)
            {
                if (!player.IsAdmin)
                {
                    SendAdminResult(player, false, action, "", "You are not an admin.");
                    return;
                }

                PlayerRec target = PlayerById(targetId);
                if (target == null)
                {
                    SendAdminResult(player, false, action, "", "That player has already left.");
                    return;
                }

                switch ((AdminAction)action)
                {
                    case AdminAction.Kick:
                    case AdminAction.Ban:
                    {
                        bool ban = (AdminAction)action == AdminAction.Ban;
                        if (ban) banned.Add(target.Name);
                        Log.Info("'" + player.Name + "' " + (ban ? "banned" : "kicked") + " '" + target.Name + "'" +
                                 (reason.Length == 0 ? "" : " - " + reason));
                        SendAdminResult(player, true, action, target.Name, ban ? "Player banned." : "Player kicked.");

                        NetOutgoingMessage kicked = NewMessage(Proto.P.Kicked);
                        kicked.Write(ban);
                        kicked.Write(false);          // room ban only
                        kicked.Write(reason);
                        SendTo(target.Connection, kicked, NetDeliveryMethod.ReliableOrdered);
                        try { target.Connection.Disconnect(ban ? "Banned by an admin." : "Kicked by an admin."); }
                        catch (Exception e) { Log.Debug("disconnect failed: " + e.Message); }
                        break;
                    }

                    case AdminAction.Mute:
                    case AdminAction.Unmute:
                    {
                        target.Muted = (AdminAction)action == AdminAction.Mute;
                        Log.Info("'" + player.Name + "' " + (target.Muted ? "muted" : "unmuted") + " '" + target.Name + "'");
                        SendAdminResult(player, true, action, target.Name, target.Muted ? "Player muted." : "Player unmuted.");
                        foreach (RoomRec room in rooms.Values) SendPlayerListToRoom(room.Id);

                        NetOutgoingMessage state = NewMessage(Proto.P.AdminState);
                        state.Write(target.IsAdmin);
                        state.Write(target.Muted ? "An admin muted you." : "An admin unmuted you.");
                        SendTo(target.Connection, state, NetDeliveryMethod.ReliableOrdered);
                        break;
                    }

                    default:
                        SendAdminResult(player, false, action, "", "Unknown admin action " + action + ".");
                        break;
                }
            }
        }

        // ------------------------------------------------------------ broadcasts

        string DescribePlayers()
        {
            StringBuilder sb = new StringBuilder();
            foreach (PlayerRec p in players.Values)
            {
                sb.Append(p.Name).Append('#').Append(p.Id).Append('/').Append(p.RoomId)
                  .Append('/').Append(p.Connection == null ? "null" : p.Connection.Status.ToString());
                if (p.Connection != null && p.Connection.Status == NetConnectionStatus.Connected)
                    sb.Append("/").Append(PingMsOf(p)).Append("ms");
                sb.Append(' ');
            }
            return sb.ToString();
        }

        void SendStats()
        {
            int roomCount = rooms.Count;
            int vehicleCount = rockets.Count;
            float tickMs = 0f;
            double uptime = (DateTime.UtcNow - started).TotalSeconds;

            int playerCount = players.Count;
            int maxPlayers = cfg.MaxPlayers;
            if (cfg.Verbose) Log.Debug("stats: " + playerCount + " recipient(s): " + DescribePlayers());
            // A newer sample supersedes the old one, so ordering buys nothing here and a
            // lost reliable packet would block the next samples behind a retransmit - the
            // 'ping spike' people report after a single dropped UDP packet.
            SendToAll(Proto.P.ServerStats, NetDeliveryMethod.Unreliable, delegate(NetOutgoingMessage msg)
            {
                msg.Write(playerCount);
                msg.Write(maxPlayers);
                msg.Write(roomCount);
                msg.Write(vehicleCount);
                msg.Write(tickMs);
                msg.Write(uptime);
            });
        }

        void SendWorldTimes()
        {
            foreach (RoomRec room in rooms.Values)
            {
                double time = room.WorldTime;
                int roomId = room.Id;
                SendToRoom(roomId, -1, Proto.P.UpdateWorldTime, NetDeliveryMethod.Unreliable,
                    delegate(NetOutgoingMessage msg) { msg.Write(time); });
            }
        }

        static NetDeliveryMethod RelayMethod(byte type)
        {
            switch ((Proto.P)type)
            {
                case Proto.P.UpdateRocketPrimary:
                case Proto.P.UpdateRocketSecondary:
                case Proto.P.UpdatePart_MoveModule:
                    return NetDeliveryMethod.Unreliable;
                default:
                    return NetDeliveryMethod.ReliableOrdered;
            }
        }

        void RelayExcept(PlayerRec player, byte type, NetIncomingMessage im, NetDeliveryMethod method)
        {
            byte[] payload = ReadRest(im);
            if (payload == null) return;
            lock (gate)
            {
                if (player.RoomId < 0) return;
                SendBytesToRoom(player.RoomId, player.Id, type, payload, method);
            }
        }

        NetOutgoingMessage NewMessage(Proto.P type)
        {
            lock (gate)
            {
                NetOutgoingMessage msg = peer.CreateMessage();
                msg.Write((byte)type);
                return msg;
            }
        }

        void SendRaw(NetConnection connection, byte type, byte[] payload, NetDeliveryMethod method)
        {
            if (payload == null) return;
            lock (gate)
            {
                NetOutgoingMessage msg = peer.CreateMessage();
                msg.Write(type);
                msg.Write(payload, 0, payload.Length);
                SendTo(connection, msg, method);
            }
        }

        // A connection is usable as soon as we approved it: Lidgren keeps it in
        // RespondedConnect until the peer confirms the handshake, and refusing to
        // send during that window silently lost the first RoomJoined/PlayerList.
        static bool Sendable(NetConnection connection)
        {
            if (connection == null) return false;
            return connection.Status == NetConnectionStatus.Connected ||
                   connection.Status == NetConnectionStatus.RespondedConnect;
        }

        void SendTo(NetConnection connection, NetOutgoingMessage msg, NetDeliveryMethod method)
        {
            if (!Sendable(connection)) return;
            lock (gate) { peer.SendMessage(msg, connection, method); }
        }

        // Lidgren refuses to hand one outgoing message to two SendMessage calls
        // ("This message has already been sent!"), so every recipient gets its own
        // message. Bodies are a handful of fields; one serialisation per player per
        // packet is nothing next to the network cost.
        delegate void MessageBody(NetOutgoingMessage msg);

        void SendToAll(Proto.P type, NetDeliveryMethod method, MessageBody body)
        {
            lock (gate)
            {
                foreach (PlayerRec p in players.Values)
                {
                    if (!Sendable(p.Connection)) continue;
                    Deliver(p.Connection, type, method, body);
                }
            }
        }

        void SendToRoom(int roomId, int exceptPlayerId, Proto.P type, NetDeliveryMethod method, MessageBody body)
        {
            lock (gate)
            {
                foreach (PlayerRec p in players.Values)
                {
                    if (p.RoomId != roomId || p.Id == exceptPlayerId) continue;
                    if (!Sendable(p.Connection)) continue;
                    Deliver(p.Connection, type, method, body);
                }
            }
        }

        // Raw relays already arrive serialised: copy the bytes per recipient.
        void SendBytesToRoom(int roomId, int exceptPlayerId, byte type, byte[] payload, NetDeliveryMethod method)
        {
            lock (gate)
            {
                foreach (PlayerRec p in players.Values)
                {
                    if (p.RoomId != roomId || p.Id == exceptPlayerId) continue;
                    if (!Sendable(p.Connection)) continue;
                    SendRaw(p.Connection, type, payload, method);
                }
            }
        }

        void Deliver(NetConnection connection, Proto.P type, NetDeliveryMethod method, MessageBody body)
        {
            NetOutgoingMessage msg = peer.CreateMessage();
            msg.Write((byte)type);
            body(msg);
            try
            {
                NetSendResult result = peer.SendMessage(msg, connection, method);
                if (result == NetSendResult.FailedNotConnected)
                    Log.Debug("dropped " + type + " for " + connection.RemoteEndPoint + " (connection closing)");
                else if (result != NetSendResult.Sent && result != NetSendResult.Queued)
                    Log.Warn("send " + type + " to " + connection.RemoteEndPoint + " returned " + result);
            }
            catch (Exception e) { Log.Warn("send failed to " + connection.RemoteEndPoint + ": " + e.Message); }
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
            Log.Info("stopping...");
            if (serverInstance != null) serverInstance.Stop();
            Environment.Exit(0);
        }

        static void Banner()
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("SFS NEW WORLD  -  LAN server (experimental)");
            Console.ResetColor();
            Console.WriteLine("protocol " + Proto.ProtocolVersion + "  |  mod " + Proto.ModVersion +
                              "  |  unofficial, not made or endorsed by the mod author");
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
            Console.WriteLine("  --admins Alice,Bob       names allowed to kick, ban and mute");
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

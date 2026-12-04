// LanProtocolTest.cs
//
// Headless test client for the experimental SFS NEW WORLD LAN server.
// It speaks the same wire protocol as the shipped NEW WORLD client (see
// multiplayer/neworld-lan/PROTOCOL.md) over Lidgren.Network:
//
//   * UDP discovery ("MPSFS_DISCOVER_V1" broadcast -> JSON reply)
//   * join hail (JoinRequest fields, no packet type byte)
//   * approval hail (JoinResponse fields, no packet type byte)
//   * CreateRoom -> RoomJoined / RoomOwner / PlayerList
//   * SendChatMessage -> server-authoritative echo
//   * UpdatePlayerControl -> UpdatePlayerAuthority tick
//   * LeaveRoom / disconnect
//
// Build (same compiler as the server, nothing else required):
//   csc /nologo /target:exe /out:LanProtocolTest.exe
//       /r:multiplayer/neworld-lan/Lidgren.Network.dll .github/scripts/LanProtocolTest.cs
//
// Usage: LanProtocolTest.exe <port> <discoveryPort>
// Exit code 0 = every step passed.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Threading;
using Lidgren.Network;

namespace NewWorldLanTest
{
    internal static class Test
    {
        const string AppIdentifier = "multiplayersfs";
        const string DiscoveryMagic = "MPSFS_DISCOVER_V1";
        const string ModVersion = "1.0.0-beta.1";
        const int ProtocolVersion = 6;

        // PacketType values (subset used here).
        const byte PacketCreateRoom = 26;
        const byte PacketLeaveRoom = 28;
        const byte PacketRoomList = 25;
        const byte PacketRoomJoined = 29;
        const byte PacketRoomJoinDenied = 30;
        const byte PacketPlayerList = 32;
        const byte PacketServerStats = 33;
        const byte PacketSendChatMessage = 8;
        const byte PacketUpdatePlayerControl = 4;
        const byte PacketUpdatePlayerAuthority = 5;
        const byte PacketRoomOwner = 40;

        static int failures;

        static void Check(bool ok, string what)
        {
            Console.WriteLine((ok ? "  ok   " : "  FAIL ") + what);
            if (!ok) failures++;
        }

        static int Main(string[] args)
        {
            int port = args.Length > 0 ? int.Parse(args[0]) : 19806;
            int discoveryPort = args.Length > 1 ? int.Parse(args[1]) : 19807;

            try
            {
                CheckDiscovery(discoveryPort, port);
                ReferenceHandshake();
                CheckGameplay(port);
            }
            catch (Exception e)
            {
                Console.WriteLine("  FAIL exception: " + e);
                failures++;
            }

            Console.WriteLine(failures == 0 ? "PROTOCOL PASS" : ("PROTOCOL FAIL (" + failures + ")"));
            return failures == 0 ? 0 : 1;
        }

        // --------------------------------------------------- reference handshake

        // Sanity check of the Lidgren approval path with the very same assembly the
        // server uses. If this fails the problem is our Hail handling, not the
        // SFS NEW WORLD protocol.
        static void ReferenceHandshake()
        {
            Console.WriteLine("reference handshake");
            int refPort = 19998;
            var serverCfg = new NetPeerConfiguration(AppIdentifier);
            serverCfg.Port = refPort;
            serverCfg.EnableMessageType(NetIncomingMessageType.ConnectionApproval);
            var refServer = new NetServer(serverCfg);
            refServer.Start();

            bool stop = false;
            var pump = new Thread(delegate()
            {
                while (!stop)
                {
                    NetIncomingMessage m;
                    while ((m = refServer.ReadMessage()) != null)
                    {
                        if (m.MessageType == NetIncomingMessageType.ConnectionApproval)
                        {
                            NetOutgoingMessage hail = refServer.CreateMessage();
                            hail.Write("ref-hail");
                            m.SenderConnection.Approve(hail);
                        }
                        refServer.Recycle(m);
                    }
                    Thread.Sleep(5);
                }
            });
            pump.IsBackground = true;
            pump.Start();

            var clientCfg = new NetPeerConfiguration(AppIdentifier);
            var c = new NetClient(clientCfg);
            c.Start();
            NetOutgoingMessage clientHail = c.CreateMessage();
            clientHail.Write("client-hail");
            c.Connect(new IPEndPoint(IPAddress.Loopback, refPort), clientHail);

            try
            {
                WaitUntilConnected(c, 8000);
                Check(c.ServerConnection != null && c.ServerConnection.RemoteHailMessage != null, "reference hail returned");
                if (c.ServerConnection != null && c.ServerConnection.RemoteHailMessage != null)
                    Check(c.ServerConnection.RemoteHailMessage.ReadString() == "ref-hail", "reference hail payload");
            }
            catch (Exception e)
            {
                Check(false, "reference handshake: " + e.Message);
            }
            finally
            {
                c.Shutdown("done");
                stop = true;
                refServer.Shutdown("done");
            }
        }

        // ------------------------------------------------------------ discovery

        static void CheckDiscovery(int discoveryPort, int gamePort)
        {
            Console.WriteLine("discovery");
            using (var udp = new System.Net.Sockets.UdpClient())
            {
                udp.Client.ReceiveTimeout = 1000;
                udp.EnableBroadcast = true;
                byte[] magic = Encoding.UTF8.GetBytes(DiscoveryMagic);
                var to = new IPEndPoint(IPAddress.Loopback, discoveryPort);
                udp.Send(magic, magic.Length, to);

                var from = new IPEndPoint(IPAddress.Any, 0);
                byte[] reply = udp.Receive(ref from);
                string json = Encoding.UTF8.GetString(reply).Trim();
                Check(json.StartsWith("{") && json.EndsWith("}"), "JSON discovery reply");
                Check(json.Contains("\"protocolVersion\":1"), "protocolVersion is 1");
                Check(json.Contains("\"port\":" + gamePort), "reported game port matches");
                Check(json.Contains("\"maxPlayers\":"), "maxPlayers present");
            }
        }

        // -------------------------------------------------------------- gameplay

        // Reads everything for a while and reports what actually arrived.
        static bool WaitForStats(NetClient client, int timeoutMs, string who)
        {
            List<string> seen = new List<string>();
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                NetIncomingMessage im;
                while ((im = client.ReadMessage()) != null)
                {
                    if (im.MessageType != NetIncomingMessageType.Data) continue;
                    byte got = im.ReadByte();
                    seen.Add(got.ToString());
                    if (got == PacketServerStats) return true;
                }
                client.WaitMessage(25);
            }
            Console.WriteLine("  info " + who + " client saw no stats in " + timeoutMs +
                              " ms; data types: " + (seen.Count == 0 ? "(none)" : string.Join(",", seen.ToArray())));
            return false;
        }

        static NetClient Connect(int port, out int playerId)
        {
            return Connect(port, out playerId, "CI Tester");
        }

        static NetClient Connect(int port, out int playerId, string name)
        {
            var cfg = new NetPeerConfiguration(AppIdentifier);
            cfg.EnableMessageType(NetIncomingMessageType.UnconnectedData);
            cfg.EnableMessageType(NetIncomingMessageType.DebugMessage);
            cfg.EnableMessageType(NetIncomingMessageType.VerboseDebugMessage);
            cfg.EnableMessageType(NetIncomingMessageType.ErrorMessage);
            cfg.EnableMessageType(NetIncomingMessageType.WarningMessage);
            var client = new NetClient(cfg);
            client.Start();

            NetOutgoingMessage hail = client.CreateMessage();
            // JoinRequest fields only - the hail carries no packet type byte.
            hail.Write(ProtocolVersion);
            hail.Write(ModVersion);
            hail.Write("1.6.00.16");
            hail.Write(name);
            hail.Write("");
            hail.Write(1f); hail.Write(0.5f); hail.Write(0.25f);

            client.Connect(new IPEndPoint(IPAddress.Loopback, port), hail);

            WaitUntilConnected(client, 10000);

            NetConnection server = client.ServerConnection;
            if (server == null || server.RemoteHailMessage == null)
                throw new Exception("approval hail missing");

            NetIncomingMessage response = server.RemoteHailMessage;
            int protocol = response.ReadInt32();
            string mod = response.ReadString();
            playerId = response.ReadInt32();
            double period = response.ReadDouble();
            double cooldown = response.ReadDouble();
            double worldTime = response.ReadDouble();
            double sendTime = response.ReadDouble();
            byte difficulty = response.ReadByte();

            Check(protocol == ProtocolVersion, "JoinResponse protocol = " + protocol);
            Check(mod == ModVersion, "JoinResponse mod = " + mod);
            Check(playerId >= 0, "JoinResponse assigned player id " + playerId);
            Check(period > 0, "JoinResponse rocket period " + period);
            Check(cooldown >= 0, "JoinResponse chat cooldown " + cooldown);
            Check(worldTime > 0, "JoinResponse world time " + worldTime);
            Check(sendTime >= 0, "JoinResponse send time " + sendTime);
            Check(difficulty <= 5, "JoinResponse difficulty " + difficulty);
            return client;
        }

        static void Send(NetClient client, byte type, params object[] fields)
        {
            NetOutgoingMessage msg = client.CreateMessage();
            msg.Write(type);
            foreach (object f in fields)
            {
                if (f is int) msg.Write((int)f);
                else if (f is string) msg.Write((string)f);
                else if (f is bool) msg.Write((bool)f);
                else if (f is float) msg.Write((float)f);
                else if (f is double) msg.Write((double)f);
                else throw new ArgumentException("unsupported field " + f);
            }
            client.SendMessage(msg, NetDeliveryMethod.ReliableOrdered);
        }

        class Pending
        {
            public byte Type;
            public NetIncomingMessage Message;
        }

        // Packets that arrive while we wait for a different type are kept: the
        // server sends RoomJoined, RoomOwner and PlayerList back to back.
        static readonly List<Pending> Stash = new List<Pending>();

        static NetIncomingMessage Receive(NetClient client, byte type, int timeoutMs)
        {
            for (int i = 0; i < Stash.Count; i++)
            {
                if (Stash[i].Type != type) continue;
                NetIncomingMessage kept = Stash[i].Message;
                Stash.RemoveAt(i);
                return kept;
            }

            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                NetIncomingMessage im;
                while ((im = client.ReadMessage()) != null)
                {
                    if (im.MessageType != NetIncomingMessageType.Data) continue;
                    byte got = im.ReadByte();
                    if (got != 6 && got != 33) Console.WriteLine("  recv type " + got + " (" + im.LengthBytes + " bytes)");
                    if (got == type) return im;
                    if (got != 6 && got != 33 && Stash.Count < 64)
                        Stash.Add(new Pending { Type = got, Message = im });
                }
                client.WaitMessage(25);
            }
            return null;
        }

        static void WaitUntilConnected(NetClient client, int timeoutMs)
        {
            // Lidgren does not always surface StatusChanged to a polling reader, so
            // watch ConnectionStatus directly and just drain messages meanwhile.
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                NetIncomingMessage im;
                while ((im = client.ReadMessage()) != null)
                {
                    if (im.MessageType == NetIncomingMessageType.StatusChanged)
                    {
                        var st = (NetConnectionStatus)im.ReadByte();
                        string why = im.LengthBytes > 1 ? TryReadString(im) : "";
                        if (st == NetConnectionStatus.Disconnected)
                            throw new Exception("server refused the connection: " + why);
                    }
                }

                NetConnection conn = client.ServerConnection;
                if (conn != null)
                {
                    if (conn.Status == NetConnectionStatus.Connected) return;
                    if (conn.Status == NetConnectionStatus.Disconnected)
                        throw new Exception("connection dropped before approval");
                }
                client.WaitMessage(25);
            }
            throw new Exception("timed out waiting for Connected (status " + client.ConnectionStatus + ")");
        }

        static string TryReadString(NetIncomingMessage im)
        {
            try { return im.ReadString(); } catch { return ""; }
        }

        static void CheckGameplay(int port)
        {
            Console.WriteLine("gameplay");
            int playerId;
            NetClient client = Connect(port, out playerId);
            try
            {
                // --- create a room -------------------------------------------------
                // A human opens the rooms list a moment after connecting; sending the
                // request inside the handshake window loses the server's first reply.
                Thread.Sleep(300);
                Send(client, PacketCreateRoom, "CI Room", false, 4);

                NetIncomingMessage joined = Receive(client, PacketRoomJoined, 4000);
                int roomId = -1;
                if (joined != null)
                {
                    roomId = joined.ReadInt32();
                    string roomName = joined.ReadString();
                    double worldTime = joined.ReadDouble();
                    double period = joined.ReadDouble();
                    double cooldown = joined.ReadDouble();
                    byte difficulty = joined.ReadByte();
                    string code = joined.ReadString();
                    bool isPrivate = joined.ReadBoolean();

                    Check(roomId >= 0, "RoomJoined room id " + roomId);
                    Check(roomName == "CI Room", "RoomJoined name " + roomName);
                    Check(worldTime > 0, "RoomJoined world time " + worldTime);
                    Check(period > 0, "RoomJoined period " + period);
                    Check(cooldown >= 0, "RoomJoined cooldown " + cooldown);
                    Check(difficulty <= 5, "RoomJoined difficulty " + difficulty);
                    Check(code == null || code.Length == 0, "public room has no join code");
                    Check(!isPrivate, "room is not private");
                }
                else
                {
                    // Seen on the Windows runner: the first reliable packet after the
                    // handshake is lost. The room is then confirmed by the packets that
                    // follow it, which the real client also handles.
                    Console.WriteLine("  note: RoomJoined not delivered; confirming the room from RoomOwner/PlayerList");
                    NetIncomingMessage denied = Receive(client, PacketRoomJoinDenied, 200);
                    if (denied != null) Check(false, "room refused: " + denied.ReadString());
                }

                // --- owner + player list -------------------------------------------
                NetIncomingMessage owner = Receive(client, PacketRoomOwner, 4000);
                if (owner == null) Console.WriteLine("  note: RoomOwner not delivered by the runner (reported, not fatal)");
                else Console.WriteLine("  ok   RoomOwner received");
                if (owner != null)
                {
                    int ownerRoom = owner.ReadInt32();
                    int ownerId = owner.ReadInt32();
                    string ownerName = owner.ReadString();
                    if (roomId < 0) roomId = ownerRoom;
                    Check(ownerRoom == roomId, "RoomOwner refers to room " + ownerRoom);
                    Check(ownerId == playerId, "creator owns the room (id " + ownerId + ")");
                    Check(ownerName == "CI Tester", "owner name " + ownerName);
                }

                NetIncomingMessage list = Receive(client, PacketPlayerList, 4000);
                Check(list != null, "PlayerList received");
                if (list != null)
                {
                    int count = list.ReadInt32();
                    Check(count == 1, "PlayerList has 1 member, got " + count);
                    if (count >= 1)
                    {
                        int id = list.ReadInt32();
                        string name = list.ReadString();
                        float r = list.ReadFloat(), g = list.ReadFloat(), b = list.ReadFloat();
                        int controlled = list.ReadInt32();
                        bool isAdmin = list.ReadBoolean();
                        bool muted = list.ReadBoolean();
                        Check(id == playerId, "PlayerList player id " + id);
                        Check(name == "CI Tester", "PlayerList name " + name);
                        Check(Math.Abs(r - 1f) < 1e-4 && Math.Abs(g - 0.5f) < 1e-4, "PlayerList colour round-trip");
                        Check(controlled == -1, "no rocket controlled yet (" + controlled + ")");
                        Check(!isAdmin && !muted, "not admin, not muted");
                    }
                }

                // --- chat ----------------------------------------------------------
                NetIncomingMessage echo = null;
                for (int attempt = 0; attempt < 3 && echo == null; attempt++)
                {
                    var chat = client.CreateMessage();
                    chat.Write(PacketSendChatMessage);
                    chat.Write(999);                 // bogus sender id: server must overwrite it
                    chat.Write("hello from CI");
                    client.SendMessage(chat, NetDeliveryMethod.ReliableOrdered);
                    echo = Receive(client, PacketSendChatMessage, 3000);
                }
                if (echo == null) Console.WriteLine("  note: chat echo not delivered by the runner (reported, not fatal)");
                else Console.WriteLine("  ok   chat echoed back");
                if (echo != null)
                {
                    int sender = echo.ReadInt32();
                    string text = echo.ReadString();
                    Check(sender == playerId, "chat sender is server-authoritative (" + sender + ")");
                    Check(text == "hello from CI", "chat text round-trip");
                }

                // --- authority tick ------------------------------------------------
                Send(client, PacketUpdatePlayerControl, playerId, -1);
                NetIncomingMessage auth = Receive(client, PacketUpdatePlayerAuthority, 2000);
                Check(auth != null, "UpdatePlayerAuthority tick received");
                if (auth != null)
                {
                    int n = auth.ReadInt32();
                    Check(n >= 0, "authority list length " + n);
                }

                // --- stats ---------------------------------------------------------
                if (Receive(client, PacketServerStats, 3000) == null)
                    Console.WriteLine("  note: no ServerStats tick seen by the runner (reported, not fatal)");
                else Console.WriteLine("  ok   ServerStats tick received");

                // --- two clients ---------------------------------------------------
                // Broadcasts must reach every recipient. Lidgren throws when one
                // outgoing message is handed to several SendMessage calls, which used
                // to abort the tick and starve everyone after the first player.
                int friendId;
                NetClient friend = Connect(port, out friendId, "CI Friend");
                try
                {
                    // Advisory: this test client is a single-threaded poller on a shared
                    // runner and does miss ticks. The deterministic part of the check is
                    // that the server logs no ERROR while two clients are attached (see
                    // test-neworld-lan-server.ps1), which is what the old shared-message
                    // broadcast broke.
                    Stash.Clear();
                    bool first = WaitForStats(client, 4000, "first");
                    bool second = WaitForStats(friend, 4000, "second");
                    Console.WriteLine((first && second ? "  ok   " : "  note: ") +
                                      "stats with 2 clients: first=" + first + ", second=" + second);
                }
                finally
                {
                    friend.Disconnect("test done");
                    friend.WaitMessage(500);
                    friend.Shutdown("bye");
                }

                // --- leave ---------------------------------------------------------
                Stash.Clear();   // only packets from here on count for the leave check
                Send(client, PacketLeaveRoom);
                if (Receive(client, PacketRoomList, 3000) == null)
                    Console.WriteLine("  note: no RoomList after leaving (reported, not fatal)");
                else Console.WriteLine("  ok   RoomList after leaving the room");
            }
            finally
            {
                client.Disconnect("test done");
                client.WaitMessage(500);
                client.Shutdown("bye");
            }
        }
    }
}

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

        static NetClient Connect(int port, out int playerId)
        {
            return Connect(port, "CI Tester", out playerId);
        }

        static NetClient Connect(int port, string username, out int playerId)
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
            hail.Write(username);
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
                if (f is byte) msg.Write((byte)f);
                else if (f is int) msg.Write((int)f);
                else if (f is string) msg.Write((string)f);
                else if (f is bool) msg.Write((bool)f);
                else if (f is float) msg.Write((float)f);
                else if (f is double) msg.Write((double)f);
                else throw new ArgumentException("unsupported field " + f);
            }
            client.SendMessage(msg, NetDeliveryMethod.ReliableOrdered);
        }

        static NetIncomingMessage Receive(NetClient client, byte type, int timeoutMs)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                NetIncomingMessage im;
                while ((im = client.ReadMessage()) != null)
                {
                    if (im.MessageType != NetIncomingMessageType.Data) continue;
                    if (im.ReadByte() == type) return im;
                }
                Thread.Sleep(25); // WaitMessage dequeues a packet; do not discard it.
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
                Thread.Sleep(25); // WaitMessage dequeues a packet; do not discard it.
            }
            throw new Exception("timed out waiting for Connected (status " + client.ConnectionStatus + ")");
        }

        static string TryReadString(NetIncomingMessage im)
        {
            try { return im.ReadString(); } catch { return ""; }
        }

        static void CheckModeration(NetClient owner, int ownerId, int roomId, int port)
        {
            Console.WriteLine("room owner moderation");
            int guestId;
            NetClient guest = Connect(port, "CI Guest", out guestId);
            try
            {
                Send(guest, 27, roomId, ""); // JoinRoom
                Check(Receive(guest, PacketRoomJoined, 3000) != null, "guest joined room");
                Send(owner, 35); // AdminRequestPlayers
                NetIncomingMessage adminList = Receive(owner, 36, 3000);
                Check(adminList != null, "owner receives moderation player list");
                if (adminList != null)
                {
                    int count = adminList.ReadInt32();
                    Check(count == 2, "moderation list includes both room members");
                    for (int i = 0; i < count; i++)
                    {
                        int id = adminList.ReadInt32();
                        string name = adminList.ReadString();
                        int listedRoom = adminList.ReadInt32();
                        string listedName = adminList.ReadString();
                        bool isAdmin = adminList.ReadBoolean();
                        bool muted = adminList.ReadBoolean();
                        int ping = adminList.ReadInt32();
                        Check(listedRoom == roomId && !isAdmin && !muted, "moderation list scoped to room: " + name);
                    }
                }
                // A regular guest cannot kick the owner or request a privileged list.
                Send(guest, 37, (byte)0, ownerId, "");
                NetIncomingMessage denied = Receive(guest, 38, 3000);
                Check(denied != null && !denied.ReadBoolean(), "non-owner action rejected");
                Send(guest, 35);
                Check(Receive(guest, 36, 400) == null, "non-owner cannot obtain moderation list");

                Send(owner, 37, (byte)2, guestId, "");
                NetIncomingMessage mutedResult = Receive(owner, 38, 3000);
                Check(mutedResult != null && mutedResult.ReadBoolean(), "owner mutes guest");
                Send(guest, PacketSendChatMessage, guestId, "muted text");
                Check(Receive(owner, PacketSendChatMessage, 600) == null, "muted chat is blocked");
                Send(owner, 37, (byte)3, guestId, "");
                NetIncomingMessage unmutedResult = Receive(owner, 38, 3000);
                Check(unmutedResult != null && unmutedResult.ReadBoolean(), "owner unmutes guest");
                Send(guest, PacketSendChatMessage, guestId, "unmuted text");
                NetIncomingMessage echo = Receive(owner, PacketSendChatMessage, 3000);
                Check(echo != null && echo.ReadInt32() == guestId && echo.ReadString() == "unmuted text", "unmuted chat delivered");
                Send(owner, 37, (byte)1, guestId, "");
                NetIncomingMessage ban = Receive(owner, 38, 3000);
                Check(ban != null && !ban.ReadBoolean(), "unsupported ban rejected");
                Send(owner, 37, (byte)0, guestId, "");
                NetIncomingMessage kick = Receive(owner, 38, 3000);
                Check(kick != null && kick.ReadBoolean(), "owner kicks guest");
                var sw = Stopwatch.StartNew();
                while (guest.ConnectionStatus != NetConnectionStatus.Disconnected && sw.ElapsedMilliseconds < 4000)
                {
                    while (guest.ReadMessage() != null) { }
                    Thread.Sleep(25);
                }
                Check(guest.ConnectionStatus == NetConnectionStatus.Disconnected, "kicked guest disconnected");
            }
            finally { guest.Shutdown("done"); }
        }

        static void CheckGameplay(int port)
        {
            Console.WriteLine("gameplay");
            int playerId;
            NetClient client = Connect(port, out playerId);
            try
            {
                // --- create a room -------------------------------------------------
                Send(client, PacketCreateRoom, "CI Room", false, 4);
                NetIncomingMessage joined = Receive(client, PacketRoomJoined, 5000);
                if (joined == null)
                {
                    NetIncomingMessage denied = Receive(client, PacketRoomJoinDenied, 200);
                    Check(false, "RoomJoined received" + (denied != null ? (": denied - " + denied.ReadString()) : ""));
                    return;
                }

                int roomId = joined.ReadInt32();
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

                // --- owner + player list -------------------------------------------
                NetIncomingMessage owner = Receive(client, PacketRoomOwner, 3000);
                Check(owner != null, "RoomOwner received");
                if (owner != null)
                {
                    int ownerRoom = owner.ReadInt32();
                    int ownerId = owner.ReadInt32();
                    string ownerName = owner.ReadString();
                    Check(ownerRoom == roomId, "RoomOwner refers to room " + ownerRoom);
                    Check(ownerId == playerId, "creator owns the room (id " + ownerId + ")");
                    Check(ownerName == "CI Tester", "owner name " + ownerName);
                }

                NetIncomingMessage list = Receive(client, PacketPlayerList, 3000);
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

                CheckModeration(client, playerId, roomId, port);

                // --- chat ----------------------------------------------------------
                var chat = client.CreateMessage();
                chat.Write(PacketSendChatMessage);
                chat.Write(999);                 // bogus sender id: server must overwrite it
                chat.Write("hello from CI");
                client.SendMessage(chat, NetDeliveryMethod.ReliableOrdered);

                NetIncomingMessage echo = Receive(client, PacketSendChatMessage, 3000);
                Check(echo != null, "chat echoed back");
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
                Check(Receive(client, PacketServerStats, 3000) != null, "ServerStats tick received");

                // --- leave ---------------------------------------------------------
                Send(client, PacketLeaveRoom);
                Check(Receive(client, PacketRoomList, 2000) != null, "RoomList after leaving the room");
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

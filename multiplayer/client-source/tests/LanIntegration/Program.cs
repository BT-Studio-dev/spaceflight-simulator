using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using Lidgren.Network;
using MultiplayerSFS.Server;
using HostServer = MultiplayerSFS.Server.Server;

class Program
{
    static void Main()
    {
        string path = Path.Combine(Path.GetTempPath(), "sfs-lan-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(path, "Persistent"));
        File.WriteAllText(Path.Combine(path, "WorldSettings.txt"), "{}");
        File.WriteAllText(Path.Combine(path, "Persistent", "WorldState.txt"), "{}");
        File.WriteAllText(Path.Combine(path, "Persistent", "Rockets.txt"), "[]");
        using Socket occupied = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        occupied.ExclusiveAddressUse = true;
        occupied.Bind(new IPEndPoint(IPAddress.Any, 0));
        int requested = ((IPEndPoint)occupied.LocalEndPoint).Port;
        NetClient client = null;
        Thread thread = null;
        try
        {
            HostServer.Initialize(new ServerSettings { worldSavePath = path, port = requested, maxConnections = 4, discoveryEnabled = true });
            int actual = HostServer.server.Port;
            if (actual <= requested || actual > Math.Min(65535, requested + 9)) throw new Exception("Fallback did not select a later port in range");
            thread = new Thread(HostServer.Run) { IsBackground = true };
            thread.Start();
            var cfg = new NetPeerConfiguration("multiplayersfs");
            cfg.EnableMessageType(NetIncomingMessageType.DiscoveryResponse);
            client = new NetClient(cfg);
            client.Start();
            client.DiscoverKnownPeer(new IPEndPoint(IPAddress.Loopback, actual));
            var timeout = DateTime.UtcNow.AddSeconds(8);
            bool received = false;
            while (DateTime.UtcNow < timeout && !received)
            {
                var message = client.ReadMessage();
                if (message == null) { Thread.Sleep(10); continue; }
                if (message.MessageType == NetIncomingMessageType.DiscoveryResponse)
                {
                    int reported = message.ReadInt32();
                    if (reported != actual) throw new Exception("Discovery returned the wrong port");
                    received = true;
                }
                client.Recycle(message);
            }
            if (!received) throw new Exception("LAN discovery did not reply");
            Console.WriteLine("LAN loopback discovery and occupied-port fallback passed.");
        }
        finally
        {
            client?.Shutdown("done");
            HostServer.Stop();
            thread?.Join(2000);
            Directory.Delete(path, true);
        }
    }
}

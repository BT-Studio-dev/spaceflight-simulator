using System;
using System.Net;
using System.Threading;
using SFS;
using MultiplayerSFS.Common;
using ModLoader.Helpers;
using HostServer = MultiplayerSFS.Server.Server;

namespace MultiplayerSFS.Mod
{
    public static class HostManager
    {
        static Thread serverThread;
        public static bool isHosting = false;
        static JoinInfo hostJoinInfo;
        static MultiplayerSFS.Server.ServerSettings hostSettings;

        public static void OnStart(JoinInfo joinInfo, MultiplayerSFS.Server.ServerSettings settings)
        {
            if (isHosting)
                return;
            isHosting = true;
            hostJoinInfo = joinInfo;
            hostSettings = settings;
            hostSettings.worldSavePath = Base.worldBase.paths?.path?.Path;
            SceneLoader.ExitToMainMenu();
            SceneHelper.OnHomeSceneLoaded += OnHomeLoaded;
        }

        static void OnHomeLoaded()
        {
            SceneHelper.OnHomeSceneLoaded -= OnHomeLoaded;
            if (!isHosting)
                return;
            if (!InitializeServer())
            {
                isHosting = false;
                return;
            }
            // The server may have selected a different free UDP port.
            // Join that actual port, not the original request.
            int requestedPort = hostJoinInfo.port;
            hostJoinInfo.port = LanPorts.HostJoinPort(HostServer.server.Port);
            serverThread = new Thread(HostServer.Run) { IsBackground = true };
            serverThread.Start();
            if (hostJoinInfo.port != requestedPort)
            {
                string message = "LAN host port changed to " + hostJoinInfo.port + ". Friends must use this port.";
                UnityEngine.Debug.LogWarning(message);
                ToastHelper.ShowToast(message);
            }
            JoinSelf();
        }

        static bool InitializeServer()
        {
            try
            {
                HostServer.isOpenToLan = true;
                HostServer.Initialize(hostSettings);
                // Older worlds without this explicit preset retain their existing cheat settings.
                if (HostCheatPreset.TryRead(hostSettings.worldSavePath, out bool cheatsEnabled))
                    HostCheatPreset.Apply(HostServer.world, cheatsEnabled);
                return true;
            }
            catch (Exception e)
            {
                Logger.Error(e);
                HostServer.Stop();
                return false;
            }
        }

        static async void JoinSelf()
        {
            try
            {
                ClientManager.multiplayerEnabled.Value = true;
                hostJoinInfo.address = IPAddress.Loopback;
                await ClientManager.TryConnect(hostJoinInfo);
            }
            catch (Exception e)
            {
                Logger.Error(e);
            }
        }

        public static void OnStop()
        {
            isHosting = false;
            HostServer.Stop();
            ClientManager.client?.Shutdown("Host stopped");
            if (serverThread != null)
            {
                serverThread.Join(1000);
                serverThread = null;
            }
        }
    }
}

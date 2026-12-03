using System;

namespace MultiplayerSFS.Common
{
    internal static class ChatPolicy
    {
        internal const int MaxPacketCharacters = 4096;
        internal const int MaxChatCharacters = 1000;

        internal static string CleanPublicMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message) || message.Length > MaxChatCharacters) return null;
            // These tokens are reserved for server-generated UI panels.
            string cleaned = message.Replace("#UI_START#", "").Replace("#UI_END#", "");
            return string.IsNullOrWhiteSpace(cleaned) ? null : cleaned;
        }

        internal static bool CanSend(double lastSent, double now, double configuredCooldown)
        {
            if (double.IsNaN(now) || double.IsInfinity(now)) return false;
            if (double.IsNaN(configuredCooldown) || double.IsInfinity(configuredCooldown) || configuredCooldown <= 0) return true;
            if (double.IsNaN(lastSent)) return true;
            // Allow for small transit-time fluctuations between client and server.
            return now >= lastSent && now - lastSent >= Math.Max(0, configuredCooldown - 0.1);
        }
    }
}

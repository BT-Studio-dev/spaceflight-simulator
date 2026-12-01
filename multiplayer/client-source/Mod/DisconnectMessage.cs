using System;

namespace MultiplayerSFS.Mod
{
    // Never display raw network-provided text: it may include an address or secrets.
    internal static class DisconnectMessage
    {
        public static string Describe(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason)) return "Disconnected from server. Check the connection and try again.";
            if (Has(reason, "banned")) return "Disconnected: this player is banned from the server.";
            if (Has(reason, "timed out") || Has(reason, "timeout")) return "Disconnected: connection timed out. Check LAN/VPN and UDP port.";
            if (Has(reason, "invalid password")) return "Connection denied: incorrect server password.";
            if (Has(reason, "server is full")) return "Connection denied: server is full.";
            if (Has(reason, "already in use")) return "Connection denied: player name is already in use.";
            if (Has(reason, "protocol version")) return "Connection denied: multiplayer versions do not match.";
            if (Has(reason, "kicked")) return "Disconnected: kicked by the server.";
            if (Has(reason, "shutdown") || Has(reason, "shut down") || Has(reason, "server closed")) return "Disconnected: server stopped or closed the connection.";
            return "Disconnected from server. Check the connection and try again.";
        }
        private static bool Has(string text, string term)
        {
            return text.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}

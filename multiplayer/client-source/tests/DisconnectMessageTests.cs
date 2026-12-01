using System;
using MultiplayerSFS.Mod;
public static class DisconnectMessageTests
{
    public static void Main()
    {
        Check(null, "Disconnected from server. Check the connection and try again.");
        Check("Connection timed out", "Disconnected: connection timed out. Check LAN/VPN and UDP port.");
        Check("INVALID PASSWORD", "Connection denied: incorrect server password.");
        Check("Server is full (4/4)", "Connection denied: server is full.");
        Check("Username 'test' is already in use", "Connection denied: player name is already in use.");
        Check("Unsupported protocol version 3", "Connection denied: multiplayer versions do not match.");
        Check("Kicked by server", "Disconnected: kicked by the server.");
        Check("You have been banned", "Disconnected: this player is banned from the server.");
        Check("Shutdown", "Disconnected: server stopped or closed the connection.");
        Check("sensitive password 192.168.0.1", "Disconnected from server. Check the connection and try again.");
        Console.WriteLine("10 disconnect message checks passed.");
    }
    static void Check(string input, string expected)
    {
        string actual = DisconnectMessage.Describe(input);
        if (actual != expected) throw new Exception("Mismatch: " + actual);
    }
}

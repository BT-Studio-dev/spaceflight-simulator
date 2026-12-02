using System;
using MultiplayerSFS.Mod;
public static class JoinValidationTests
{
    public static void Main()
    {
        int port;
        Check(JoinValidation.Port("1", out port) && port == 1);
        Check(JoinValidation.Port("65535", out port) && port == 65535);
        Check(!JoinValidation.Port("0", out port));
        Check(!JoinValidation.Port("65536", out port));
        Check(!JoinValidation.Port("no", out port));
        int players;
        Check(JoinValidation.MaxPlayers("1", out players) && players == 1);
        Check(JoinValidation.MaxPlayers("4", out players) && players == 4);
        Check(!JoinValidation.MaxPlayers("0", out players));
        Check(!JoinValidation.MaxPlayers("5", out players));
        Check(!JoinValidation.MaxPlayers("x", out players));
        Check(!JoinValidation.Username("  "));
        Check(!JoinValidation.Username("default_username"));
        Check(JoinValidation.Username("Dudu"));
        Check(!JoinValidation.TimeScale(float.NaN));
        Check(!JoinValidation.TimeScale(float.PositiveInfinity));
        Check(!JoinValidation.TimeScale(0));
        Check(JoinValidation.TimeScale(1));
        Check(JoinValidation.TimeScale(10));
        Check(JoinValidation.SafeLocalChat(" /ADMIN secret") == "/admin [hidden]");
        Check(JoinValidation.SafeLocalChat("/admin\tsecret") == "/admin [hidden]");
        Check(JoinValidation.SafeLocalChat("/admin") == "/admin");
        Check(JoinValidation.SafeLocalChat("hello") == "hello");
        Console.WriteLine("22 join, player-limit, time-scale and password-redaction checks passed.");
    }
    static void Check(bool passed) { if (!passed) throw new Exception("Check failed"); }
}

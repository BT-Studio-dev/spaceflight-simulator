using System;
using MultiplayerSFS.Common;
internal static class ChatPolicyTests
{
    static void Check(bool c) { if (!c) throw new Exception("Chat policy test failed"); }
    static void Main()
    {
        Check(ChatPolicy.CleanPublicMessage("hello") == "hello");
        Check(ChatPolicy.CleanPublicMessage("#UI_START#hello#UI_END#") == "hello");
        Check(ChatPolicy.CleanPublicMessage("#UI_START#") == null);
        Check(ChatPolicy.CleanPublicMessage(null) == null);
        Check(ChatPolicy.CleanPublicMessage("  ") == null);
        Check(ChatPolicy.CleanPublicMessage(new string('x', 1000)) != null);
        Check(ChatPolicy.CleanPublicMessage(new string('x', 1001)) == null);
        Check(ChatPolicy.CanSend(double.NaN, 10, 3));
        Check(!ChatPolicy.CanSend(10, 12, 3));
        Check(ChatPolicy.CanSend(10, 13, 3));
        Check(!ChatPolicy.CanSend(10, 9, 3));
        Check(ChatPolicy.CanSend(10, 10, 0));
        Check(!ChatPolicy.CanSend(10, double.NaN, 0));
        Console.WriteLine("Chat policy tests passed.");
    }
}

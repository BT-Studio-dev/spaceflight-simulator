using System;
using MultiplayerSFS.Common;
internal static class ModerationPolicyTests
{
    static void Check(bool condition) { if (!condition) throw new Exception("Moderation policy test failed"); }
    static void Main()
    {
        string target;
        Check(ModerationPolicy.FindTarget(new[] { "Alice", "Bob Smith" }, x => x, "bob smith", out target) == ModerationPolicy.TargetResult.Found && target == "Bob Smith");
        Check(ModerationPolicy.FindTarget(new[] { "Alice" }, x => x, "missing", out target) == ModerationPolicy.TargetResult.Missing && target == null);
        Check(ModerationPolicy.FindTarget(new[] { "Alice", "alice" }, x => x, "ALICE", out target) == ModerationPolicy.TargetResult.Ambiguous && target == null);
        Check(ModerationPolicy.FindTarget(new[] { "Alice" }, x => x, " ", out target) == ModerationPolicy.TargetResult.Missing);
        Check(ModerationPolicy.BlockChat(true, "hello"));
        Check(!ModerationPolicy.BlockChat(false, "hello"));
        Check(!ModerationPolicy.BlockChat(true, "/help"));
        Check(!ModerationPolicy.BlockChat(true, null));
        Console.WriteLine("Moderation policy tests passed.");
    }
}

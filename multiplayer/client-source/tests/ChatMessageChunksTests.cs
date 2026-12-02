using System;
using System.Linq;
using MultiplayerSFS.Mod;
public static class ChatMessageChunksTests
{
    public static void Main()
    {
        Check(!ChatMessageChunks.Split(null).Any());
        Check(!ChatMessageChunks.Split("").Any());
        Check(ChatMessageChunks.Split("hello").Single() == "hello");
        var text = new string('a', 45) + "world";
        var chunks = ChatMessageChunks.Split(text).ToArray();
        Check(chunks.Length == 2 && chunks[0].Length == 45 && chunks[1] == "world");
        Check(string.Concat(chunks) == text);
        Console.WriteLine("5 chat message checks passed.");
    }
    private static void Check(bool passed) { if (!passed) throw new Exception("Chat message test failed."); }
}

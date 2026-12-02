using System.Collections.Generic;
namespace MultiplayerSFS.Mod
{
    internal static class ChatMessageChunks
    {
        public static IEnumerable<string> Split(string message)
        {
            if (string.IsNullOrEmpty(message)) yield break;
            const int maxLength = 45;
            for (int i = 0; i < message.Length; i += maxLength)
                yield return message.Substring(i, System.Math.Min(maxLength, message.Length - i));
        }
    }
}

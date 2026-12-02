using System;
namespace MultiplayerSFS.Mod
{
    internal static class JoinValidation
    {
        public static bool Port(string text, out int port)
        {
            return int.TryParse(text, out port) && port >= 1 && port <= 65535;
        }
        public static bool MaxPlayers(string text, out int players)
        {
            return int.TryParse(text, out players) && players >= 1 && players <= 4;
        }
        public static bool Username(string name)
        {
            return !string.IsNullOrWhiteSpace(name) &&
                !string.Equals(name.Trim(), "DEFAULT_USERNAME", StringComparison.OrdinalIgnoreCase);
        }
        public static bool TimeScale(float scale)
        {
            return !float.IsNaN(scale) && !float.IsInfinity(scale) && scale >= 1f;
        }
        public static string SafeLocalChat(string message)
        {
            if (message == null) return "";
            string trimmed = message.TrimStart();
            if (trimmed.Equals("/admin", StringComparison.OrdinalIgnoreCase)) return "/admin";
            if (trimmed.StartsWith("/admin ", StringComparison.OrdinalIgnoreCase) || trimmed.StartsWith("/admin\t", StringComparison.OrdinalIgnoreCase)) return "/admin [hidden]";
            return message;
        }
    }
}

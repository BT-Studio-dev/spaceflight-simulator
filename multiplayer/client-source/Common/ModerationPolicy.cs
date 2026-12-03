using System;
using System.Collections.Generic;

namespace MultiplayerSFS.Common
{
    // Shared by the in-game host and the server. Mutes apply only to the
    // current connection, not to an authenticated identity.
    internal static class ModerationPolicy
    {
        internal enum TargetResult { Found, Missing, Ambiguous }

        internal static TargetResult FindTarget<T>(IEnumerable<T> players, Func<T, string> nameOf, string name, out T target) where T : class
        {
            target = null;
            if (string.IsNullOrWhiteSpace(name)) return TargetResult.Missing;
            foreach (T player in players)
            {
                if (player == null || !string.Equals(nameOf(player), name, StringComparison.OrdinalIgnoreCase)) continue;
                if (target != null) { target = null; return TargetResult.Ambiguous; }
                target = player;
            }
            return target == null ? TargetResult.Missing : TargetResult.Found;
        }

        internal static bool BlockChat(bool muted, string message)
        {
            // Commands remain available to muted players. This is a chat mute,
            // not a sandbox against arbitrary custom plugins or modified clients.
            return muted && !string.IsNullOrEmpty(message) && !message.StartsWith("/", StringComparison.Ordinal);
        }
    }
}

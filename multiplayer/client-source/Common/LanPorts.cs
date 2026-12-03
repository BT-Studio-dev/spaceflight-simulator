using System;
using System.Collections.Generic;

namespace MultiplayerSFS.Common
{
    // Host fallback and LAN discovery must inspect the same finite port range.
    internal static class LanPorts
    {
        internal const int Count = 10;
        internal static IEnumerable<int> Candidates(int requested)
        {
            if (requested < 1 || requested > 65535)
                throw new ArgumentOutOfRangeException("requested");
            int max = Math.Min(65535, requested + Count - 1);
            for (int port = requested; port <= max; port++) yield return port;
        }

        internal static int HostJoinPort(int actual)
        {
            if (actual < 1 || actual > 65535) throw new ArgumentOutOfRangeException("actual");
            return actual;
        }
    }
}

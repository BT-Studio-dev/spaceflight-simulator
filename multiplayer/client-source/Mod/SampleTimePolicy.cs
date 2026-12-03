using System;

namespace MultiplayerSFS.Mod
{
    // Display-side ordering only. This does not alter the network protocol or
    // prevent the server from accepting a stale packet into its own world state.
    internal static class SampleTimePolicy
    {
        internal enum Decision { Reject, Accept, Reset }
        internal static Decision Evaluate(double previous, double current, double elapsedSinceAccepted)
        {
            if (double.IsNaN(current) || double.IsInfinity(current)) return Decision.Reject;
            if (double.IsNaN(previous) || double.IsInfinity(previous)) return Decision.Accept;
            if (current > previous) return Decision.Accept;
            // Do not turn small packet reordering into fake future positions.
            // A substantial backward clock jump after a sustained gap can occur
            // after a world-time reset; resync instead of freezing forever.
            if (previous - current > 0.5 && elapsedSinceAccepted >= 2.0)
                return Decision.Reset;
            return Decision.Reject;
        }
    }
}

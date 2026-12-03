using System;
using System.Linq;
using MultiplayerSFS.Common;
internal static class LanPortsTests
{
    static void Check(bool value) { if (!value) throw new Exception("LAN port test failed"); }
    static void Main()
    {
        Check(LanPorts.Candidates(9806).SequenceEqual(Enumerable.Range(9806, 10)));
        Check(LanPorts.Candidates(65533).SequenceEqual(new[] { 65533, 65534, 65535 }));
        Check(LanPorts.Candidates(65535).SequenceEqual(new[] { 65535 }));
        Check(LanPorts.HostJoinPort(9807) == 9807);
        bool failed = false;
        try { LanPorts.Candidates(0).ToArray(); } catch (ArgumentOutOfRangeException) { failed = true; }
        Check(failed);
        failed = false;
        try { LanPorts.HostJoinPort(65536); } catch (ArgumentOutOfRangeException) { failed = true; }
        Check(failed);
        Console.WriteLine("LAN port selection tests passed.");
    }
}

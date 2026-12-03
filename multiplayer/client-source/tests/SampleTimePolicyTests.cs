using System;
using MultiplayerSFS.Mod;
internal static class SampleTimePolicyTests
{
    static void Expect(SampleTimePolicy.Decision expected, double previous, double current, double elapsed)
    {
        var actual = SampleTimePolicy.Evaluate(previous, current, elapsed);
        if (actual != expected) throw new Exception("Expected " + expected + " got " + actual);
    }
    static void Main()
    {
        Expect(SampleTimePolicy.Decision.Accept, double.NaN, 100, 0);
        Expect(SampleTimePolicy.Decision.Accept, 100, 100.02, 0.02);
        Expect(SampleTimePolicy.Decision.Reject, 100, 100, 0.02);
        Expect(SampleTimePolicy.Decision.Reject, 100, 99.98, 0.02);
        Expect(SampleTimePolicy.Decision.Reject, 100, 90, 0.2);
        Expect(SampleTimePolicy.Decision.Reset, 100, 90, 2.1);
        Expect(SampleTimePolicy.Decision.Reject, 100, 99.9, 10);
        Expect(SampleTimePolicy.Decision.Reject, 100, double.NaN, 10);
        Expect(SampleTimePolicy.Decision.Reject, 100, double.PositiveInfinity, 10);
        Console.WriteLine("Remote sample timestamp tests passed.");
    }
}

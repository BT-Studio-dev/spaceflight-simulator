using System;
using InspiredSpaceMusic;
public static class TestMelody
{
    public static void Main()
    {
        float[] data = SpaceMelody.Generate();
        if (data.Length != SpaceMelody.SampleRate * SpaceMelody.Duration) throw new Exception("wrong duration");
        if (Math.Abs(data[0]) > 0.00001f || Math.Abs(data[data.Length-1]) > 0.001f) throw new Exception("loop fade missing");
        double energy = 0;
        foreach (float x in data) {
            if (float.IsNaN(x) || float.IsInfinity(x) || Math.Abs(x) > 0.30f) throw new Exception("invalid or clipped sample");
            energy += x*x;
        }
        if (energy < 1) throw new Exception("silent audio");
        Console.WriteLine("Original music synthesis passed: {0} samples", data.Length);
    }
}

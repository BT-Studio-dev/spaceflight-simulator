using System;

namespace InspiredSpaceMusic
{
    // Synthesized from simple sine tones, independently composed for this mod.
    // 4 ambient chords with a one-note-per-second arpeggio, 32 seconds total.
    public static class SpaceMelody
    {
        public const int SampleRate = 16000;
        public const int Duration = 32;
        private static readonly int[,] Chords = {
            {48, 55, 60, 64}, {45, 52, 57, 60},
            {41, 48, 53, 57}, {43, 50, 55, 59}
        };
        private static double Hz(int note) { return 440.0 * Math.Pow(2.0, (note - 69) / 12.0); }
        public static float[] Generate()
        {
            float[] data = new float[SampleRate * Duration];
            double[,] frequency = new double[4,4];
            for (int c = 0; c < 4; c++)
                for (int n = 0; n < 4; n++) frequency[c,n] = Hz(Chords[c,n]);
            for (int i = 0; i < data.Length; i++)
            {
                double t = (double)i / SampleRate;
                int chord = Math.Min(3, (int)(t / 8));
                double local = t - chord * 8.0;
                double chordEnvelope = Math.Min(1.0, Math.Min(local / 1.5, (8.0 - local) / 1.5));
                double sum = 0;
                for (int n = 0; n < 4; n++)
                    sum += Math.Sin(2.0 * Math.PI * frequency[chord,n] * t);
                int beat = (int)local;
                double noteTime = local - beat;
                double noteEnvelope = Math.Min(1.0, noteTime / 0.05) * Math.Exp(-2.5 * noteTime);
                double melody = Math.Sin(2.0 * Math.PI * frequency[chord,beat % 4] * 2.0 * t);
                double loopEnvelope = Math.Min(1.0, Math.Min(t, Duration - t));
                data[i] = (float)((0.055 * chordEnvelope * sum + 0.07 * noteEnvelope * melody) * loopEnvelope);
            }
            return data;
        }
    }
}

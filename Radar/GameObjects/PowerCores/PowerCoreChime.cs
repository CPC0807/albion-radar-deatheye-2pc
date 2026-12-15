using System;
using System.IO;

namespace VRise.Radar.GameObjects.PowerCores
{
    /// <summary>
    /// Builds the power core alert sound in code: a rising three-note chime (E5, A5, C#6),
    /// each note with a soft attack, an octave overtone and an exponential decay.
    /// 16-bit mono PCM WAV, about one second, so no sound file has to ship with the app.
    /// </summary>
    public static class PowerCoreChime
    {
        private const int SampleRate = 22050;

        private static readonly double[] Notes = { 659.25, 880.00, 1108.73 };
        private const double NoteSpacing = 0.16;   // seconds between note starts
        private const double NoteLength = 0.55;    // each note rings this long
        private const double Volume = 0.35;

        private static byte[] cached;

        public static byte[] Wav => cached ?? (cached = Build());

        private static byte[] Build()
        {
            double total = NoteSpacing * (Notes.Length - 1) + NoteLength;
            int count = (int)(total * SampleRate);
            var samples = new double[count];

            for (int n = 0; n < Notes.Length; n++)
            {
                int start = (int)(n * NoteSpacing * SampleRate);
                int length = (int)(NoteLength * SampleRate);
                for (int i = 0; i < length && start + i < count; i++)
                {
                    double t = (double)i / SampleRate;
                    double attack = Math.Min(1.0, t / 0.008);
                    double decay = Math.Exp(-t * 6.0);
                    double tone = Math.Sin(2 * Math.PI * Notes[n] * t)
                                + 0.30 * Math.Sin(2 * Math.PI * Notes[n] * 2 * t);
                    samples[start + i] += tone * attack * decay;
                }
            }

            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                int dataBytes = count * 2;
                w.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
                w.Write(36 + dataBytes);
                w.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E', (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
                w.Write(16);                 // fmt chunk size
                w.Write((short)1);           // PCM
                w.Write((short)1);           // mono
                w.Write(SampleRate);
                w.Write(SampleRate * 2);     // byte rate
                w.Write((short)2);           // block align
                w.Write((short)16);          // bits per sample
                w.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
                w.Write(dataBytes);

                for (int i = 0; i < count; i++)
                {
                    double v = Math.Max(-1.0, Math.Min(1.0, samples[i] * Volume));
                    w.Write((short)(v * short.MaxValue));
                }

                w.Flush();
                return ms.ToArray();
            }
        }
    }
}

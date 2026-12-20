// Sons de l'intro, entièrement calculés ici : aucun fichier audio ni son d'un autre jeu.
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace IXIHUB
{
    public static class Sounds
    {
        const int Rate = 44100;

        // Souffle discret pendant le lancer.
        public static byte[] Throw()
        {
            var s = new double[(int)(Rate * 0.45)];
            var rnd = new Random();
            double low = 0, lower = 0;
            for (int i = 0; i < s.Length; i++)
            {
                double p = (double)i / s.Length, cut = 0.04 + 0.10 * Math.Sin(Math.PI * p);
                low += cut * (rnd.NextDouble() * 2 - 1 - low);
                lower += 0.02 * (low - lower);
                s[i] = (low - lower) * Math.Pow(Math.Sin(Math.PI * p), 2);
            }
            return Wav(s, 0.10);
        }

        // Verre brisé, puis liquide et petites bulles.
        public static byte[] Smash()
        {
            var s = new double[(int)(Rate * 1.1)];
            var rnd = new Random();

            // Choc : bruit aigu très court.
            double last = 0;
            for (int i = 0; i < Rate / 8; i++)
            {
                double n = rnd.NextDouble() * 2 - 1;
                s[i] += (n - last) * 0.5 * Math.Exp(-i / (Rate * 0.012));
                last = n;
            }
            // Éclats : tintements aigus qui retombent les uns après les autres.
            for (int k = 0; k < 26; k++)
            {
                double at = k < 8 ? rnd.NextDouble() * 0.015 : 0.02 + Math.Pow(rnd.NextDouble(), 1.6) * 0.4;
                Tone(s, at, 2400 + rnd.NextDouble() * 5600, 1, 0.02 + rnd.NextDouble() * 0.07, (k < 8 ? 0.22 : 0.13) * (1 - at));
            }
            // Liquide : bruit sourd qui s'assourdit encore.
            double a = 0, b = 0;
            for (int i = 0; i < s.Length; i++)
            {
                double t = (double)i / Rate, cut = 0.05 + 0.16 * Math.Exp(-t / 0.12);
                a += cut * (rnd.NextDouble() * 2 - 1 - a);
                b += cut * (a - b);
                s[i] += b * 1.5 * Math.Min(1, t / 0.012) * Math.Exp(-t / 0.17);
            }
            // Bulles : petites notes qui montent.
            for (int k = 0; k < 9; k++) Tone(s, 0.10 + rnd.NextDouble() * 0.55, 380 + rnd.NextDouble() * 520, 1.8, 0.03, 0.12);
            return Wav(s, 0.30);
        }

        // Début et fin d'un test de FPS : deux notes qui montent, puis trois qui descendent.
        public static byte[] Begin() { var s = new double[(int)(0.5 * Rate)]; Tone(s, 0, 660, 1, 0.06, 1); Tone(s, 0.14, 990, 1, 0.06, 1); return Wav(s, 0.35); }
        public static byte[] End() { var s = new double[(int)(0.7 * Rate)]; Tone(s, 0, 990, 1, 0.06, 1); Tone(s, 0.14, 830, 1, 0.06, 1); Tone(s, 0.28, 660, 1, 0.07, 1); return Wav(s, 0.35); }

        // Note qui s'éteint ; "rise" est le rapport entre la hauteur de fin et celle de départ.
        static void Tone(double[] s, double at, double hz, double rise, double decay, double level)
        {
            int start = (int)(at * Rate), length = (int)(decay * 6 * Rate);
            double phase = 0;
            for (int i = 0; i < length && start + i < s.Length; i++)
            {
                double p = (double)i / length;
                phase += 2 * Math.PI * hz * (1 + (rise - 1) * p) / Rate;
                s[start + i] += Math.Sin(phase) * level * Math.Min(1, i / 60.0) * Math.Exp(-i / (decay * Rate));
            }
        }

        // Règle le volume maximal, adoucit la fin et écrit un fichier WAV en mémoire.
        static byte[] Wav(double[] s, double peak)
        {
            double top = s.Max(x => Math.Abs(x)), gain = peak * 32767 / top;
            int fade = Rate / 50;
            var m = new MemoryStream();
            var w = new BinaryWriter(m);
            w.Write("RIFF".ToCharArray()); w.Write(36 + s.Length * 2); w.Write("WAVEfmt ".ToCharArray());
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write("data".ToCharArray()); w.Write(s.Length * 2);
            for (int i = 0; i < s.Length; i++) w.Write((short)(s[i] * gain * Math.Min(1, (s.Length - i) / (double)fade)));
            w.Flush();
            return m.ToArray();
        }

        [DllImport("winmm.dll")] static extern bool PlaySound(IntPtr sound, IntPtr module, uint flags);

        // Windows lit le son directement en mémoire : il doit rester à la même adresse jusqu'à la fermeture de l'appli.
        public static IntPtr Fix(byte[] wav) { return GCHandle.Alloc(wav, GCHandleType.Pinned).AddrOfPinnedObject(); }
        public static bool Play(IntPtr wav) { return PlaySound(wav, IntPtr.Zero, 1 | 2 | 4); }     // en arrière-plan, sans bip de secours, depuis la mémoire
    }
}

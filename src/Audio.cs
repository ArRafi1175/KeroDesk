using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Text;

namespace KeroDesk
{
    internal sealed partial class Companion
    {
        readonly Dictionary<string, SoundPlayer> sounds = new Dictionary<string, SoundPlayer>();
        SoundPlayer ambient;

        void PlaySound(string name)
        {
            if (safeMode || profile.Mute || ambient != null || IsQuiet(DateTime.Now)) return;
            try
            {
                SoundPlayer sound;
                if (!sounds.TryGetValue(name, out sound))
                {
                    sound = new SoundPlayer(new MemoryStream(CreateWave(name)));
                    sounds.Add(name, sound);
                }
                sound.Play();
            }
            catch (InvalidOperationException) { }
            catch (TimeoutException) { }
        }

        void PlayAmbient()
        {
            if (safeMode || !profile.Ambient || profile.Mute || ambient != null || IsQuiet(DateTime.Now)) return;
            try
            {
                ambient = new SoundPlayer(new MemoryStream(CreateWave("rain")));
                ambient.PlayLooping();
            }
            catch (InvalidOperationException) { StopAmbient(); }
            catch (TimeoutException) { StopAmbient(); }
        }

        void StopAmbient()
        {
            if (ambient == null) return;
            ambient.Stop();
            ambient.Dispose();
            ambient = null;
        }

        static byte[] CreateWave(string name)
        {
            int[] pitches;
            switch (name)
            {
                case "idle music": pitches = new[] { 392, 440, 523, 659, 587, 523, 440, 392, 330, 392 }; break;
                case "win": pitches = new[] { 587, 740, 880 }; break;
                case "loss": pitches = new[] { 494, 392 }; break;
                case "notice": pitches = new[] { 523, 659, 784 }; break;
                case "jump": pitches = new[] { 370, 540 }; break;
                default: pitches = new[] { 440 }; break;
            }
            const int rate = 16000;
            bool rain = name == "rain";
            int length = rain ? rate * 7 : (name == "click" || name == "count" ? 420 : name == "idle music" ? 5500 : 1400);
            int count = rain ? length : length * pitches.Length;
            var noise = new Random(18);
            double smooth = 0;
            using (var memory = new MemoryStream())
            using (var binary = new BinaryWriter(memory, Encoding.ASCII))
            {
                binary.Write(Encoding.ASCII.GetBytes("RIFF")); binary.Write(36 + count * 2);
                binary.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); binary.Write(16);
                binary.Write((short)1); binary.Write((short)1); binary.Write(rate); binary.Write(rate * 2);
                binary.Write((short)2); binary.Write((short)16); binary.Write(Encoding.ASCII.GetBytes("data"));
                binary.Write(count * 2);
                for (int index = 0; index < count; index++)
                {
                    if (rain)
                    {
                        smooth = .91 * smooth + .09 * (noise.NextDouble() * 2 - 1);
                        double seam = Math.Min(1, Math.Min(index, count - index - 1) / 1000.0);
                        binary.Write((short)(smooth * 1100 * seam));
                    }
                    else
                    {
                        double phase = (index % length) / (double)length;
                        double seconds = (index % length) / (double)rate;
                        double envelope = Math.Sin(phase * Math.PI) * (1 - phase);
                        double wave = Math.Sin(Math.PI * 2 * pitches[index / length] * seconds);
                        binary.Write((short)(wave * envelope * (name == "idle music" ? 750 : 1800)));
                    }
                }
                binary.Flush();
                return memory.ToArray();
            }
        }
    }
}

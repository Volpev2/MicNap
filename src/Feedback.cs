// A tiny "tick" when the user toggles the microphone (click or shortcut): lower when the mic goes to
// sleep, higher when it wakes up, so the state is clear without looking at the icon.
// Called only for the user's own toggles, never when MicNap silently re-applies the block.
// The sounds are made in code (no sound files); their volume is set with the slider in the tray menu.

using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace MicNap
{
    internal static class Feedback
    {
        private const int SampleRate = 44100;
        private const double SleepHz = 700;
        private const double WakeHz = 1400;

        // Loudest sample at volume 100. The default volume (50) gives a soft tick at 45% of full scale.
        private const double MaxPeak = 0.9;

        private const uint SndAsync = 0x0001;     // return at once, play in the background
        private const uint SndNoDefault = 0x0002; // if the sound can't play, stay silent (no Windows "ding")
        private const uint SndMemory = 0x0004;    // the sound is a WAV file in memory

        // The two ticks at the current volume, made again only when the volume changes. Windows reads a
        // sound from memory while it plays, so each tick lives in unmanaged memory that never moves.
        private static IntPtr _sleepSound;
        private static IntPtr _wakeSound;
        private static int _soundsVolume = -1;

        /// <summary>Plays the tick for the new state. Called just before the microphones change, so the
        /// sound starts as soon as possible after the click.</summary>
        public static void Toggling(bool blocked) => Play(blocked, Settings.SoundVolume);

        /// <summary>Plays the "wake" tick at this volume, so the user hears the level just chosen.</summary>
        public static void Preview(int volume) => Play(blocked: false, volume);

        private static void Play(bool blocked, int volume)
        {
            if (volume <= 0)
            {
                return;
            }

            if (volume != _soundsVolume)
            {
                // Stop any tick still playing before its memory is given back.
                _ = PlaySound(IntPtr.Zero, IntPtr.Zero, 0);
                Free(ref _sleepSound);
                Free(ref _wakeSound);
                _sleepSound = ToUnmanaged(CreateTick(SleepHz, volume));
                _wakeSound = ToUnmanaged(CreateTick(WakeHz, volume));
                _soundsVolume = volume;
            }

            // False when there is no sound device or it is busy: the icon still shows the state.
            _ = PlaySound(blocked ? _sleepSound : _wakeSound, IntPtr.Zero, SndAsync | SndNoDefault | SndMemory);
        }

        /// <summary>A short wooden tick as a WAV file in memory, 16-bit mono. Volume 0-100: at 100 the
        /// loudest sample is 90% of full scale.</summary>
        internal static byte[] CreateTick(double frequency, int volume)
        {
            const double length = 0.15;   // seconds of tick, including silence at its end
            const double toneLength = 0.10;
            const double attack = 0.001;  // how fast it starts
            const double decay = 0.022;   // how fast it fades
            double peak = MaxPeak * Math.Clamp(volume, 0, 100) / 100.0;

            // A main tone plus two higher ones: together they sound like a small piece of wood.
            (double Multiple, double Amount)[] partials = { (1, 1.0), (3.9, 0.35), (9.2, 0.08) };

            var samples = new double[(int)(length * SampleRate)];
            int toneSamples = (int)(toneLength * SampleRate);
            int fadeSamples = (int)(0.01 * SampleRate);
            for (int i = 0; i < toneSamples; i++)
            {
                double t = (double)i / SampleRate;
                double value = 0;
                foreach ((double multiple, double amount) in partials)
                {
                    value += amount * Math.Sin(2 * Math.PI * frequency * multiple * t);
                }

                double envelope = Math.Min(1, t / attack) * Math.Exp(-t / decay);
                double fadeOut = Math.Min(1, (toneSamples - i) / (double)fadeSamples);
                samples[i] = value * envelope * fadeOut;
            }

            double loudest = 0;
            foreach (double s in samples)
            {
                loudest = Math.Max(loudest, Math.Abs(s));
            }

            double gain = loudest > 0 ? peak / loudest : 0;
            return ToWav(samples, gain);
        }

        private static IntPtr ToUnmanaged(byte[] wav)
        {
            IntPtr memory = Marshal.AllocHGlobal(wav.Length);
            Marshal.Copy(wav, 0, memory, wav.Length);
            return memory;
        }

        private static void Free(ref IntPtr memory)
        {
            if (memory != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(memory);
                memory = IntPtr.Zero;
            }
        }

        [DllImport("winmm.dll", EntryPoint = "PlaySoundW", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PlaySound(IntPtr sound, IntPtr module, uint flags);

        private static byte[] ToWav(double[] samples, double gain)
        {
            int dataBytes = samples.Length * 2;
            using var stream = new MemoryStream(44 + dataBytes);
            using (var w = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + dataBytes);
                w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16);                 // size of the format block
                w.Write((short)1);           // PCM
                w.Write((short)1);           // mono
                w.Write(SampleRate);
                w.Write(SampleRate * 2);     // bytes per second
                w.Write((short)2);           // bytes per sample
                w.Write((short)16);          // bits per sample
                w.Write(Encoding.ASCII.GetBytes("data"));
                w.Write(dataBytes);
                foreach (double s in samples)
                {
                    w.Write((short)Math.Round(Math.Clamp(s * gain, -1, 1) * short.MaxValue));
                }
            }

            return stream.ToArray();
        }
    }
}

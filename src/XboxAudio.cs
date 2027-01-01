using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Microsoft.Xna.Framework.Audio;
using NVorbis;

namespace FNF
{
    public sealed class XboxSong : ISong
    {
        private const int ChunkFrames = 1024;

        private readonly byte[] instFile;
        private VorbisReader inst;
        private readonly Voices voices, others;
        private readonly int rate, channels;
        private readonly float[] buffer;
        private readonly byte[] pcm = new byte[ChunkFrames * 4];
        private readonly Stopwatch sinceChunk = new Stopwatch();
        private DynamicSoundEffectInstance output;
        private long submitted, played;
        private double position;
        private bool ended, paused, disposed;

        public float Volume { get; set; }
        public float VoiceVolume { get; set; }
        public float OtherVolume { get; set; }
        public bool Loop { get; set; }
        public float Level { get; private set; }

        public XboxSong(byte[] instFile, byte[] voiceFile, byte[] otherFile)
        {
            this.instFile = instFile;
            inst = new VorbisReader(new MemoryStream(instFile), true);
            rate = inst.SampleRate;
            channels = inst.Channels;
            buffer = new float[ChunkFrames * channels];
            if (voiceFile != null) voices = new Voices(new VorbisReader(new MemoryStream(voiceFile), true), rate);
            if (otherFile != null) others = new Voices(new VorbisReader(new MemoryStream(otherFile), true), rate);
            Volume = VoiceVolume = OtherVolume = 1;
        }

        public void Play(double fromMs)
        {
            output = new DynamicSoundEffectInstance(rate, AudioChannels.Stereo);
            Fill();
            output.Play();
            sinceChunk.Restart();
        }

        public void Pause() { if (output == null || paused) return; paused = true; output.Pause(); sinceChunk.Stop(); }
        public void Resume() { if (output == null || !paused) return; paused = false; output.Resume(); sinceChunk.Start(); }
        public bool Finished { get { return ended && output != null && output.PendingBufferCount == 0; } }

        public double Update()
        {
            if (output == null || paused || disposed) return position;
            long done = submitted - output.PendingBufferCount;
            if (done != played) { played = done; sinceChunk.Restart(); }
            double chunkMs = ChunkFrames * 1000.0 / rate;
            position = Math.Max(position, played * chunkMs + Math.Min(sinceChunk.Elapsed.TotalMilliseconds, chunkMs));
            Fill();
            return position;
        }

        private void Fill()
        {
            int queue = voices == null && others == null ? 12 : 5;
            while (!ended && output.PendingBufferCount < queue)
            {
                int got = ReadInst();
                if (got == 0) { ended = true; return; }
                float loud = 0;
                for (int f = 0; f < ChunkFrames; f++)
                {
                    float left = 0, right = 0, otherLeft = 0, otherRight = 0;
                    if (voices != null) voices.Next(out left, out right);
                    if (others != null) others.Next(out otherLeft, out otherRight);
                    int i = f * channels;
                    float l = i < got ? buffer[i] : 0, r = i < got ? buffer[i + channels - 1] : 0;
                    loud = Math.Max(loud, Math.Abs(l));
                    Put(f * 4, (l + otherLeft * OtherVolume + left * VoiceVolume) * Volume);
                    Put(f * 4 + 2, (r + otherRight * OtherVolume + right * VoiceVolume) * Volume);
                }
                Level = loud;
                output.SubmitBuffer(pcm);
                submitted++;
            }
        }

        private void Put(int at, float v)
        {
            short s = (short)(Math.Max(-1, Math.Min(1, v)) * short.MaxValue);
            pcm[at] = (byte)s;
            pcm[at + 1] = (byte)(s >> 8);
        }

        private int ReadInst()
        {
            int total = 0;
            bool restarted = false;
            while (total < buffer.Length)
            {
                int n = inst.ReadSamples(buffer, total, buffer.Length - total);
                if (n > 0) { total += n; restarted = false; continue; }
                if (!Loop || restarted) break;
                inst.Dispose();
                inst = new VorbisReader(new MemoryStream(instFile), true);
                restarted = true;
            }
            return total;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (output != null) { output.Stop(); output.Dispose(); }
            inst.Dispose();
            if (voices != null) voices.Dispose();
            if (others != null) others.Dispose();
        }

        private sealed class Voices : IDisposable
        {
            private readonly VorbisReader reader;
            private readonly double step;
            private readonly float[] buffer;
            private int frames, index;
            private double at = 1;
            private float lastL, lastR, nextL, nextR;

            public Voices(VorbisReader reader, int outputRate)
            {
                this.reader = reader;
                step = reader.SampleRate / (double)outputRate;
                buffer = new float[ChunkFrames * reader.Channels];
                Read(out nextL, out nextR);
            }

            public void Next(out float left, out float right)
            {
                while (at >= 1) { lastL = nextL; lastR = nextR; Read(out nextL, out nextR); at -= 1; }
                left = lastL + (nextL - lastL) * (float)at;
                right = lastR + (nextR - lastR) * (float)at;
                at += step;
            }

            private void Read(out float left, out float right)
            {
                if (index >= frames)
                {
                    int total = 0, n;
                    while (total < buffer.Length && (n = reader.ReadSamples(buffer, total, buffer.Length - total)) > 0) total += n;
                    frames = total / reader.Channels;
                    index = 0;
                    if (frames == 0) { left = right = 0; return; }
                }
                left = buffer[index * reader.Channels];
                right = buffer[index * reader.Channels + reader.Channels - 1];
                index++;
            }

            public void Dispose() { reader.Dispose(); }
        }
    }

    public sealed class XboxSound
    {
        private readonly byte[] pcm;
        private readonly int rate, channels;
        private SoundEffect effect;
        private static readonly List<SoundEffectInstance> playing = new List<SoundEffectInstance>();

        public XboxSound(byte[] file)
        {
            using (var r = new VorbisReader(new MemoryStream(file), true))
            {
                rate = r.SampleRate;
                channels = Math.Min(2, r.Channels);
                var samples = new float[4096 * r.Channels];
                var bytes = new MemoryStream();
                int n;
                while ((n = r.ReadSamples(samples, 0, samples.Length)) > 0)
                    for (int i = 0; i + r.Channels <= n; i += r.Channels)
                        for (int c = 0; c < channels; c++)
                        {
                            short s = (short)(Math.Max(-1, Math.Min(1, samples[i + c])) * short.MaxValue);
                            bytes.WriteByte((byte)s);
                            bytes.WriteByte((byte)(s >> 8));
                        }
                pcm = bytes.ToArray();
            }
        }

        public void Play(float volume)
        {
            if (pcm.Length == 0) return;
            if (effect == null) effect = new SoundEffect(pcm, rate, channels == 2 ? AudioChannels.Stereo : AudioChannels.Mono);
            for (int i = playing.Count - 1; i >= 0; i--)
                if (playing[i].State == SoundState.Stopped) { playing[i].Dispose(); playing.RemoveAt(i); }
            var sound = effect.CreateInstance();
            sound.Volume = Math.Max(0, Math.Min(1, volume));
            sound.Play();
            playing.Add(sound);
        }

        public static void PauseAll(bool on)
        {
            foreach (var s in playing)
            {
                if (on && s.State == SoundState.Playing) s.Pause();
                else if (!on && s.State == SoundState.Paused) s.Resume();
            }
        }

        public static void StopAll()
        {
            foreach (var s in playing) { s.Stop(); s.Dispose(); }
            playing.Clear();
        }
    }
}

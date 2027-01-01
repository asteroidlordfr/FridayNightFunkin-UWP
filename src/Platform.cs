using System;
using System.Collections.Generic;
using System.IO;

namespace FNF
{
    public interface ISong : IDisposable
    {
        float Volume { get; set; }
        float VoiceVolume { get; set; }
        float OtherVolume { get; set; }
        bool Loop { get; set; }
        bool Finished { get; }
        float Level { get; }
        void Play(double fromMs);
        void Pause();
        void Resume();
        double Update();
    }

    public abstract class Platform
    {
        public static Platform I;
        public bool Multiply;
        public virtual bool Grab() { return false; }
        public virtual void Release(float x, float y, float zoom, float time, float intensity, float size, uint color) { }

        public abstract Stream Open(string path);
        public abstract bool Has(string path);
        public abstract IEnumerable<string> Names(string folder, string end);
        public abstract byte[] DecodeImage(string path, out int width, out int height);
        public abstract byte[] DecodeImage(byte[] file, out int width, out int height);
        public abstract void Refresh(object texture, byte[] pixels);
        public abstract object Upload(byte[] pixels, int width, int height);
        public abstract void Free(object texture);
        public abstract void Draw(object texture, float x, float y, float scaleX, float scaleY,
                                  int sx, int sy, int sw, int sh, bool flipX, bool flipY, float r, float g, float b, float a, bool smooth, float angle = 0);
        public abstract ISong OpenSong(string inst, string voices, string others = null);
        public abstract IVideo OpenVideo(string path);
        public abstract object DecodeSound(string path);
        public abstract void PlaySound(object sound, float volume);
        public abstract void PauseSounds(bool on);
        public abstract void StopSounds();
        public abstract string LoadSave();
        public abstract void WriteSave(string text);
        public abstract void OpenUrl(string url);
        public abstract void Vibrate(float strength, float seconds);
        public abstract void Log(string text);

        public string ReadText(string path)
        {
            using (var r = new StreamReader(Open(path))) return r.ReadToEnd();
        }
    }
}

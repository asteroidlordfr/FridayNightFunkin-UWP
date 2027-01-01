using System;

namespace FNF
{
    public interface IVideo : IDisposable
    {
        bool Finished { get; }
        int Width { get; }
        int Height { get; }
        object Frame();
        void Play();
        void Pause();
    }

    public sealed class Film : IDisposable
    {
        private readonly IVideo video;
        private float time;

        private Film(IVideo video) { this.video = video; }

        public static Film Open(string name) { return Named(name + "Cutscene"); }

        public static Film Named(string name)
        {
            try { return new Film(Platform.I.OpenVideo("assets/videos/" + name + ".mp4")); }
            catch (Exception) { return null; }
        }

        public void Start() { video.Play(); }

        public bool Update(float dt)
        {
            time += dt;
            return video.Finished || (time > 6 && video.Frame() == null);
        }

        public void Pause(bool on) { if (on) video.Pause(); else video.Play(); }

        public void Draw()
        {
            Util.Rect(0, 0, Game.Width, Game.Height, 0, 1);
            var frame = video.Frame();
            if (frame == null) return;
            Platform.I.Draw(frame, 0, 0, Game.Width / (float)video.Width, Game.Height / (float)video.Height, 0, 0, video.Width, video.Height,
                            false, false, 1, 1, 1, 1, true);
        }

        public void Dispose() { video.Dispose(); }
    }
}

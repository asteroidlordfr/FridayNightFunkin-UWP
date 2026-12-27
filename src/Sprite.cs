using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace FNF
{
    public class Camera
    {
        public float ScrollX, ScrollY, Zoom = 1;
        public bool Visible = true;
        public bool Following;
        public float TargetX, TargetY, Lerp = 1;

        public void Follow(float x, float y, float lerp) { TargetX = x; TargetY = y; Lerp = lerp; Following = true; }
        public void FocusOn(float x, float y) { ScrollX = x - Game.Width / 2f; ScrollY = y - Game.Height / 2f; }
        public void Update(float dt)
        {
            if (!Following) return;
            float k = Util.PerFrame(Lerp, dt);
            ScrollX += (TargetX - Game.Width / 2f - ScrollX) * k;
            ScrollY += (TargetY - Game.Height / 2f - ScrollY) * k;
        }
    }

    public class Anim
    {
        public string Name;
        public Frame[] Frames;
        public float Fps;
        public bool Loop;
    }

    public interface IThing
    {
        void Update(float dt);
        void Draw(Camera cam);
    }

    public class Sprite : IThing
    {
        public float X, Y, OffsetX, OffsetY, OriginX, OriginY, ScaleX = 1, ScaleY = 1, Width, Height, Angle;
        public float ScrollX = 1, ScrollY = 1, Alpha = 1, VelX, VelY, AccX, AccY;
        public float R = 1, G = 1, B = 1;
        public bool FlipX, FlipY, UpsideDown, Visible = true, Smooth = true, Dead;
        public int Id;

        private Atlas atlas;
        private Frame frame;
        private readonly Dictionary<string, Anim> anims = new Dictionary<string, Anim>();
        private Anim cur;
        private float timer;
        private bool paused;

        public Sprite(float x = 0, float y = 0) { X = x; Y = y; }
        public Sprite(float x, float y, string image) : this(x, y) { Load(image); }

        public Sprite Load(string image) { SetAtlas(Assets.Single(image)); return this; }
        public Sprite Scroll(float x, float y) { ScrollX = x; ScrollY = y; return this; }
        public Sprite Scroll(float s) { return Scroll(s, s); }

        public void SetAtlas(Atlas a)
        {
            atlas = a;
            frame = a.Frames[0];
            Width = frame.FullW; Height = frame.FullH;
            CenterOrigin();
        }

        public int FrameW { get { return frame.FullW; } }
        public int FrameH { get { return frame.FullH; } }

        public Sprite SetSize(int w) { ScaleX = ScaleY = w / (float)frame.FullW; return this; }
        public Sprite Resize(float by) { SetSize((int)(Width * by)); UpdateHitbox(); return this; }
        public void UpdateHitbox()
        {
            Width = Math.Abs(ScaleX) * frame.FullW;
            Height = Math.Abs(ScaleY) * frame.FullH;
            OffsetX = -0.5f * (Width - frame.FullW);
            OffsetY = -0.5f * (Height - frame.FullH);
            CenterOrigin();
        }
        private void CenterOrigin() { OriginX = frame.FullW * 0.5f; OriginY = frame.FullH * 0.5f; }
        public void CenterOffsets() { OffsetX = (frame.FullW - Width) * 0.5f; OffsetY = (frame.FullH - Height) * 0.5f; }
        public void SetOffset(float x, float y) { OffsetX = x; OffsetY = y; }
        public void ScreenCenterX() { X = (Game.Width - Width) / 2; }
        public void ScreenCenter() { ScreenCenterX(); Y = (Game.Height - Height) / 2; }
        public float MidX { get { return X + Width * 0.5f; } }
        public float MidY { get { return Y + Height * 0.5f; } }
        public float GraphicMidX { get { return X + frame.FullW * 0.5f; } }
        public float GraphicMidY { get { return Y + frame.FullH * 0.5f; } }
        public void Tint(uint rgb)
        {
            R = ((rgb >> 16) & 255) / 255f; G = ((rgb >> 8) & 255) / 255f; B = (rgb & 255) / 255f;
        }

        private static int Number(string name, int from)
        {
            int i = from;
            while (i < name.Length && name[i] == ' ') i++;
            int s = i;
            while (i < name.Length && char.IsDigit(name[i])) i++;
            return i == s ? -1 : int.Parse(name.Substring(s, i - s), CultureInfo.InvariantCulture);
        }

        public Sprite AddByPrefix(string name, string prefix, float fps = 30, bool loop = true)
        {
            var f = atlas.Frames.Where(x => x.Name.StartsWith(prefix, StringComparison.Ordinal))
                                .OrderBy(x => Number(x.Name, prefix.Length)).ToArray();
            if (f.Length == 0) Platform.I.Log("No frames called " + prefix);
            else anims[name] = new Anim { Name = name, Frames = f, Fps = fps, Loop = loop };
            return this;
        }

        public Sprite AddByIndices(string name, string prefix, int[] indices, float fps = 24, bool loop = false)
        {
            var f = indices.Select(i => atlas.Frames.FirstOrDefault(x => x.Name.StartsWith(prefix, StringComparison.Ordinal)
                                                                      && Number(x.Name, prefix.Length) == i))
                           .Where(x => x != null).ToArray();
            if (f.Length == 0) Platform.I.Log("No frames called " + prefix);
            else anims[name] = new Anim { Name = name, Frames = f, Fps = fps, Loop = loop };
            return this;
        }

        public Sprite AddFrames(string name, int[] indices, float fps = 30, bool loop = true)
        {
            anims[name] = new Anim { Name = name, Frames = indices.Select(i => atlas.Frames[i]).ToArray(), Fps = fps, Loop = loop };
            return this;
        }

        public bool HasAnim(string name) { return anims.ContainsKey(name); }
        public void SwapAnims(string a, string b)
        {
            var f = anims[a].Frames; anims[a].Frames = anims[b].Frames; anims[b].Frames = f;
        }

        public void Play(string name, bool force = false, int startFrame = 0)
        {
            Anim a;
            if (!anims.TryGetValue(name, out a)) return;
            if (!force && cur == a && (a.Loop || !AnimFinished)) { paused = false; return; }
            cur = a; timer = 0; CurFrame = 0; AnimFinished = false; paused = false;
            SetFrame(Math.Min(startFrame, a.Frames.Length - 1));
            if (a.Frames.Length == 1 && !a.Loop) AnimFinished = true;
        }

        public string AnimName { get { return cur == null ? "" : cur.Name; } }
        public bool AnimFinished { get; private set; }
        public int FrameCount { get { return cur == null ? 0 : cur.Frames.Length; } }
        public int CurFrame { get; private set; }
        public void PauseAnim() { paused = true; }
        public void ResumeAnim() { paused = false; }
        public void SetFrame(int i) { CurFrame = i; frame = cur.Frames[i]; }

        public virtual void Update(float dt)
        {
            if (cur != null && !paused && !AnimFinished && cur.Fps > 0)
            {
                timer += dt;
                float step = 1 / cur.Fps;
                while (timer >= step && !AnimFinished)
                {
                    timer -= step;
                    if (CurFrame + 1 < cur.Frames.Length) SetFrame(CurFrame + 1);
                    else if (cur.Loop) SetFrame(0);
                    else AnimFinished = true;
                }
            }
            VelX += AccX * dt; VelY += AccY * dt;
            X += VelX * dt; Y += VelY * dt;
        }

        public class Snapshot { public Frame Frame; public float X, Y, OffsetX, OffsetY; }
        public Snapshot Snap() { return new Snapshot { Frame = frame, X = X, Y = Y, OffsetX = OffsetX, OffsetY = OffsetY }; }
        public void DrawSnapshot(Camera cam, Snapshot s, float alpha)
        {
            var now = Snap();
            Put(s); DrawAt(cam, 0, 0, alpha); Put(now);
        }
        private void Put(Snapshot s) { frame = s.Frame; X = s.X; Y = s.Y; OffsetX = s.OffsetX; OffsetY = s.OffsetY; }

        public virtual void Draw(Camera cam) { DrawAt(cam, 0, 0, Alpha); }

        public void DrawAt(Camera cam, float dx, float dy, float alpha)
        {
            if (!Visible || alpha <= 0 || frame == null || frame.W == 0) return;
            float ox = FlipX ? frame.FullW - frame.OffX - frame.W : frame.OffX;
            float px = X + dx - cam.ScrollX * ScrollX - OffsetX + OriginX + (ox - OriginX) * ScaleX;
            float py = Y + dy - cam.ScrollY * ScrollY - OffsetY + OriginY + (frame.OffY - OriginY) * ScaleY;
            float turn = Angle * (float)Math.PI / 180;
            if (Angle != 0)
            {
                float vx = (ox - OriginX) * ScaleX, vy = (frame.OffY - OriginY) * ScaleY, c = (float)Math.Cos(turn), s = (float)Math.Sin(turn);
                px += vx * c - vy * s - vx;
                py += vx * s + vy * c - vy;
            }
            if (UpsideDown) py = Game.Height - py - frame.H * ScaleY;
            float z = cam.Zoom;
            px = (px - Game.Width / 2f) * z + Game.Width / 2f;
            py = (py - Game.Height / 2f) * z + Game.Height / 2f;
            if (Angle == 0 && (px > Game.Width || py > Game.Height || px + frame.W * ScaleX * z < 0 || py + frame.H * ScaleY * z < 0)) return;
            int by = atlas.Tex.Shrink;
            if (by > 1)
            {
                int x0 = frame.X / by, y0 = frame.Y / by, x1 = (frame.X + frame.W + by - 1) / by, y1 = (frame.Y + frame.H + by - 1) / by;
                px -= (FlipX ? x1 * by - frame.X - frame.W : frame.X - x0 * by) * ScaleX * z;
                py -= (FlipY ? y1 * by - frame.Y - frame.H : frame.Y - y0 * by) * ScaleY * z;
                Platform.I.Draw(atlas.Tex.Handle, px, py, ScaleX * z * by, ScaleY * z * by, x0, y0, x1 - x0, y1 - y0, FlipX, FlipY,
                                R * alpha, G * alpha, B * alpha, alpha, Smooth, turn);
                return;
            }
            Platform.I.Draw(atlas.Tex.Handle, px, py, ScaleX * z, ScaleY * z, frame.X, frame.Y, frame.W, frame.H, FlipX, FlipY,
                            R * alpha, G * alpha, B * alpha, alpha, Smooth, turn);
        }
    }

    public static class Util
    {
        public static readonly Random Rng = new Random();
        public static int Int(int min, int max) { return Rng.Next(min, max + 1); }
        public static float Float(float min, float max) { return min + (float)Rng.NextDouble() * (max - min); }
        public static void Rumble(float strength, float seconds) { if (Options.Haptics) Platform.I.Vibrate(strength, seconds); }
        public static void MenuRumble() { Platform.I.Vibrate(0.6f, 0.18f); }
        public static bool Chance(int percent) { return Rng.Next(100) < percent; }
        public static float Lerp(float a, float b, float t) { return a + (b - a) * t; }
        public static float PerFrame(float k, float dt) { return k >= 1 ? 1 : 1 - (float)Math.Pow(1 - k, dt * 60); }
        public static int[] Range(int from, int count) { return Enumerable.Range(from, count).ToArray(); }

        public static void Rect(float x, float y, float w, float h, uint rgb, float alpha)
        {
            var t = Assets.Image("gen/white");
            float r = ((rgb >> 16) & 255) / 255f, g = ((rgb >> 8) & 255) / 255f, b = (rgb & 255) / 255f;
            Platform.I.Draw(t.Handle, x, y, w / t.Width, h / t.Height, 0, 0, t.Width, t.Height, false, false, r * alpha, g * alpha, b * alpha, alpha, false);
        }
        public static void Rect(Camera c, float x, float y, float w, float h, uint rgb, float alpha)
        {
            Rect((x - Game.Width / 2f) * c.Zoom + Game.Width / 2f, (y - Game.Height / 2f) * c.Zoom + Game.Height / 2f, w * c.Zoom, h * c.Zoom, rgb, alpha);
        }
    }

    public static class Ease
    {
        public static float Linear(float t) { return t; }
        public static float QuadOut(float t) { return -t * (t - 2); }
        public static float QuadInOut(float t) { return t <= .5f ? t * t * 2 : 1 - (--t) * t * 2; }
        public static float CubeInOut(float t) { return t <= .5f ? t * t * t * 4 : 1 + (--t) * t * t * 4; }
        public static float CircOut(float t) { return (float)Math.Sqrt(1 - (t - 1) * (t - 1)); }
        public static float ElasticInOut(float t)
        {
            if (t < 0.5) return (float)(-0.5 * (Math.Pow(2, 10 * (t -= 0.5f)) * Math.Sin((t - 0.4 / 4) * (2 * Math.PI) / 0.4)));
            return (float)(Math.Pow(2, -10 * (t -= 0.5f)) * Math.Sin((t - 0.4 / 4) * (2 * Math.PI) / 0.4) * 0.5 + 1);
        }
    }
}

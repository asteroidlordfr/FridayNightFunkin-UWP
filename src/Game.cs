using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace FNF
{
    public enum Key { NoteLeft, NoteDown, NoteUp, NoteRight, Left, Down, Up, Right, Accept, Back, Start, PageLeft, PageRight, Favorite, Switch, Count }

    public static class Keys
    {
        private static bool[] now = new bool[(int)Key.Count], before = new bool[(int)Key.Count];
        public static bool Locked;
        public static bool Interrupted;

        public static void Set(bool[] state) { var t = before; before = now; now = t; Array.Copy(state, now, now.Length); }
        public static bool Held(Key k) { return !Locked && now[(int)k]; }
        public static bool Pressed(Key k) { return !Locked && now[(int)k] && !before[(int)k]; }
        public static bool Released(Key k) { return !now[(int)k] && before[(int)k]; }
        public static bool Any { get { return Pressed(Key.Accept); } }
    }

    public static class Music
    {
        private static ISong song;
        private static Task<ISong> opening;
        private static float volume, fadeTo, fadeSpeed;
        private static bool loop;
        private static Task<ISong> after;
        public static double Time { get; private set; }
        public static bool Active { get { return song != null || opening != null; } }

        public static float Volume { get { return volume; } set { volume = value; fadeSpeed = 0; if (song != null) song.Volume = value; } }

        public static void Play(string path, float vol = 1, bool looped = true)
        {
            Stop();
            volume = vol; loop = looped;
            opening = Task.Run(() => Platform.I.OpenSong(path, null));
        }

        public static void WithIntro(string name, float vol = 1)
        {
            string intro = "assets/music/" + name + "/" + name + "-intro.ogg", main = "assets/music/" + name + ".ogg";
            if (!Platform.I.Has(intro)) { Play(main, vol); return; }
            Play(intro, vol, false);
            after = Task.Run(() => Platform.I.OpenSong(main, null));
        }

        public static void Menu(float vol = 1) { Play("assets/music/freakyMenu.ogg", vol); }

        public static void Fade(float seconds, float from, float to) { Volume = from; fadeTo = to; fadeSpeed = (to - from) / seconds; }

        public static void Pause(bool on) { if (song == null) return; if (on) song.Pause(); else song.Resume(); }

        private static void Drop(Task<ISong> t) { if (t != null) t.ContinueWith(x => { if (x.Status == TaskStatus.RanToCompletion) x.Result.Dispose(); }); }

        public static void Stop()
        {
            Drop(after);
            after = null;
            Drop(opening);
            opening = null;
            if (song != null) song.Dispose();
            song = null; Time = 0; fadeSpeed = 0;
        }

        public static void Update(float dt)
        {
            if (opening != null && opening.IsCompleted)
            {
                var t = opening; opening = null;
                if (t.IsFaulted) Platform.I.Log("Music: " + t.Exception.InnerException);
                else { song = t.Result; song.Volume = volume; song.Loop = loop; song.Play(0); }
            }
            if (song == null) return;
            if (fadeSpeed != 0)
            {
                volume += fadeSpeed * dt;
                if ((fadeSpeed > 0 && volume >= fadeTo) || (fadeSpeed < 0 && volume <= fadeTo)) { volume = fadeTo; fadeSpeed = 0; }
                song.Volume = volume;
            }
            Time = song.Update();
            if (after == null || !song.Finished) return;
            song.Dispose();
            song = null;
            opening = after;
            after = null;
            loop = true;
        }
    }

    public abstract class State
    {
        protected readonly Camera Cam = new Camera(), Hud = new Camera();
        protected readonly List<IThing> World = new List<IThing>(), HudThings = new List<IThing>();
        protected int TotalBeats, TotalSteps, CurStep, CurBeat;
        private double lastStep;

        private class Job { public float Wait, Every; public int Left; public Action Do; }
        private class TweenJob { public float Delay, Time, Length; public Func<float, float> Ease; public Action<float> Set; public Action Done; }
        private readonly List<Job> jobs = new List<Job>();
        private readonly List<TweenJob> tweens = new List<TweenJob>();
        private float flash, flashTime, fade, fadeTime;
        private uint flashColor;
        private Action fadeDone;

        public abstract IEnumerable<string> Images { get; }
        public virtual void LoadInBackground() { }
        public abstract void Create();
        public virtual void Closed() { }

        protected void After(float seconds, Action action, int times = 1) { jobs.Add(new Job { Wait = seconds, Every = seconds, Left = times, Do = action }); }
        protected void Tween(float seconds, Func<float, float> ease, Action<float> set, float delay = 0, Action done = null)
        {
            tweens.Add(new TweenJob { Length = seconds, Ease = ease, Set = set, Delay = delay, Done = done });
        }
        protected void Flash(uint rgb, float seconds) { flashColor = rgb; flash = 1; flashTime = seconds; }
        protected void FadeOut(float seconds, Action done) { fade = 0.0001f; fadeTime = seconds; fadeDone = done; }

        protected virtual double SongTime { get { return Music.Time; } }

        public virtual void Update(float dt)
        {
            Conductor.SongPosition = SongTime;
            CountBeats();
            foreach (var j in jobs.ToArray())
            {
                j.Wait -= dt;
                if (j.Wait > 0) continue;
                j.Wait += j.Every;
                if (--j.Left <= 0) jobs.Remove(j);
                j.Do();
            }
            foreach (var t in tweens.ToArray())
            {
                if (t.Delay > 0) { t.Delay -= dt; continue; }
                t.Time += dt;
                float p = Math.Min(1, t.Time / t.Length);
                t.Set(t.Ease(p));
                if (p < 1) continue;
                tweens.Remove(t);
                if (t.Done != null) t.Done();
            }
            foreach (var s in World.ToArray()) s.Update(dt);
            foreach (var s in HudThings.ToArray()) s.Update(dt);
            World.RemoveAll(s => s is Sprite && ((Sprite)s).Dead);
            HudThings.RemoveAll(s => s is Sprite && ((Sprite)s).Dead);
            Cam.Update(dt);
            if (flash > 0) flash -= dt / flashTime;
            if (fade > 0 && fade < 1)
            {
                fade += dt / fadeTime;
                if (fade >= 1) { fade = 1; if (fadeDone != null) fadeDone(); }
            }
        }

        public virtual void Draw()
        {
            foreach (var s in World) s.Draw(Cam);
            DrawFlash();
            if (Hud.Visible) foreach (var s in HudThings) s.Draw(Hud);
            DrawFade();
        }
        protected void DrawFlash() { if (flash > 0) Util.Rect(0, 0, Game.Width, Game.Height, flashColor, flash); }
        protected void DrawFade() { if (fade > 0) Util.Rect(0, 0, Game.Width, Game.Height, 0, fade); }

        private void CountBeats()
        {
            double pos = Conductor.SongPosition;
            if (Conductor.Mapped)
            {
                CurStep = (int)Math.Floor(Conductor.StepAt(pos));
                CurBeat = (int)Math.Floor(CurStep / 4.0);
                while (TotalSteps < CurStep)
                {
                    TotalSteps++;
                    StepHit(TotalSteps);
                    if (TotalSteps % 4 == 0) { TotalBeats++; BeatHit(); }
                }
                return;
            }
            if (pos > lastStep + Conductor.StepCrochet) StepHit();
            CurStep = (int)Math.Floor(pos / Conductor.StepCrochet);
            CurBeat = (int)Math.Floor(CurStep / 4.0 + 0.5);
        }

        private void StepHit()
        {
            TotalSteps++;
            lastStep += Conductor.StepCrochet;
            if (Conductor.SongPosition > lastStep + Conductor.StepCrochet * 3)
            {
                lastStep = Conductor.SongPosition;
                TotalSteps = (int)Math.Ceiling(lastStep / Conductor.StepCrochet);
            }
            if (TotalSteps % 4 == 0) { TotalBeats++; BeatHit(); }
        }
        protected virtual void BeatHit() { }
        protected virtual void StepHit(int step) { }
    }

    public static class Game
    {
        public const int Width = 1280, Height = 720;
        public static State Current { get; private set; }
        private static State next;
        private static float wipe;
        private static int phase;
        private static Task loading;
        private static float loadTime, loadingAlpha;

        private class Decoded { public string Name; public byte[] Pixels; public int W, H, Shrink; }
        private static readonly Queue<Decoded> decoded = new Queue<Decoded>();

        public static void Start(State first)
        {
            Save.Load();
            foreach (var m in Unpacker.Mods) m.On = !Save.ModsOff.Contains(m.Id);
            Unpacker.Apply();
            Assets.PreloadSounds();
            next = first; wipe = 1;
            BeginLoading();
        }

        public static void SwitchTo(State state)
        {
            if (phase == 1 || phase == 2 || Stickers.Covering) return;
            next = state; phase = 1; Keys.Locked = true;
        }

        public static void StickTo(State state)
        {
            if (phase == 1 || phase == 2 || Stickers.Covering) return;
            if (!Stickers.Begin(() => { next = state; wipe = 0; BeginLoading(); })) SwitchTo(state);
            else Keys.Locked = true;
        }

        private static void BeginLoading()
        {
            phase = 2; loadTime = 0; Keys.Locked = true;
            if (Current != null) Current.Closed();
            Current = null;
            var state = next;
            var names = state.Images.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            Assets.KeepOnly(names);
            var missing = names.Where(n => !Assets.Has(n)).ToList();
            loading = Task.Run(() =>
            {
                foreach (var n in missing)
                {
                    var d = new Decoded { Name = n };
                    d.Pixels = Assets.Decode(n, out d.W, out d.H, out d.Shrink);
                    while (true)
                    {
                        lock (decoded) if (decoded.Count < 1) { decoded.Enqueue(d); break; }
                        Task.Delay(5).Wait();
                    }
                }
                state.LoadInBackground();
            });
        }

        private static void GiveUp(Exception e)
        {
            Platform.I.Log("Song could not be opened: " + e);
            lock (decoded) decoded.Clear();
            next = new MainMenuState();
            BeginLoading();
        }

        public static void Update(float dt)
        {
            dt = Math.Min(dt, 0.1f);
            Music.Update(dt);
            Stickers.Update(dt);
            bool slow = phase == 2 && loadTime > 0.5f;
            loadingAlpha = Math.Max(0, Math.Min(1, loadingAlpha + (slow ? dt : -dt) / 0.35f));
            if (phase == 1)
            {
                wipe = Math.Min(1, wipe + dt / 0.6f);
                Current.Update(dt);
                if (wipe >= 1) BeginLoading();
            }
            else if (phase == 2)
            {
                loadTime += dt;
                Decoded d = null;
                lock (decoded) if (decoded.Count > 0) d = decoded.Dequeue();
                if (d != null) { Assets.Add(d.Name, d.Pixels, d.W, d.H, d.Shrink); return; }
                if (!loading.IsCompleted) return;
                if (loading.IsFaulted)
                {
                    if (!(next is PlayState)) throw new Exception("Loading failed: " + loading.Exception.InnerException, loading.Exception.InnerException);
                    GiveUp(loading.Exception.InnerException);
                    return;
                }
                lock (decoded) if (decoded.Count > 0) return;
                Current = next; next = null;
                try { Current.Create(); }
                catch (Exception e) when (Current is PlayState) { GiveUp(e); return; }
                GC.Collect();
                phase = 3; Keys.Locked = false;
                Stickers.Reveal();
            }
            else
            {
                if (phase == 3 && (wipe -= dt / 0.6f) <= 0) { wipe = 0; phase = 0; }
                Current.Update(dt);
            }
        }

        public static void Draw()
        {
            if (Current != null) Current.Draw();
            if (loadingAlpha > 0 && phase == 2 && !Stickers.Active) DrawLoading();
            if (phase == 1 || phase == 3) DrawWipe();
            if (loadingAlpha > 0 && phase == 3 && !Stickers.Active) DrawLoading();
            Stickers.Draw();
            if (Options.Fps) DrawFps();
        }

        private static void DrawLoading()
        {
            var t = new Text(0, 0, "LOADING...", 48) { Alpha = 0.4f * loadingAlpha };
            t.X = (Width - t.Width) / 2;
            t.Y = Height / 2 - 24;
            t.Draw(new Camera());
        }

        private static readonly System.Diagnostics.Stopwatch second = System.Diagnostics.Stopwatch.StartNew();
        private static int framesDrawn, fps;

        private static void DrawFps()
        {
            framesDrawn++;
            if (second.ElapsedMilliseconds >= 1000)
            {
                fps = (int)Math.Round(framesDrawn * 1000.0 / second.ElapsedMilliseconds);
                framesDrawn = 0;
                second.Restart();
            }
            new Text(10, 3, "FPS: " + fps, 16, true).Draw(new Camera());
        }

        private static void DrawWipe()
        {
            const float soft = 280, strip = 4;
            float edge = (phase == 1 ? wipe : 1 - wipe) * (Height + soft);
            for (float y = 0; y < Height; y += strip)
            {
                float covered = Math.Max(0, Math.Min(1, (edge - y) / soft));
                Util.Rect(0, y, Width, strip, 0, phase == 1 ? covered : 1 - covered);
            }
        }
    }
}

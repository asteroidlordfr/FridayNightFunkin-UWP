using System;
using System.Collections.Generic;
using System.Linq;

namespace FNF
{
    public class Point : Obj
    {
        private readonly Func<float> getX, getY;
        private readonly Action<float, float> set;
        public Point(float x, float y) { getX = () => x; getY = () => y; set = (a, b) => { x = a; y = b; }; }
        public Point(Func<float> x, Func<float> y, Action<float, float> set) { getX = x; getY = y; this.set = set; }
        public float X { get { return getX(); } }
        public float Y { get { return getY(); } }

        public override object Get(string name) { return name == "x" ? (double)X : name == "y" ? (object)(double)Y : null; }
        public override bool Set(string name, object v)
        {
            if (name == "x") set((float)Script.Num(v), Y); else if (name == "y") set(X, (float)Script.Num(v)); else return false;
            return true;
        }
        public override object Call(string name, object[] a)
        {
            if (name == "set" || name == "setPosition")
            {
                float x = (float)Script.Num(a.Length > 0 ? a[0] : null);
                set(x, (float)Script.Num(a.Length > 1 ? a[1] : null, name == "set" ? x : 0));
            }
            else if (name == "add") set(X + (float)Script.Num(a[0]), Y + (float)Script.Num(a[1]));
            return this;
        }
    }

    public abstract class Thing : Obj
    {
        public double Z;
        public object Where;
        public bool Gone;
        public abstract void Update(float dt);
        public abstract void Draw(Camera cam, float alpha = 1);

        public static Thing Of(object o)
        {
            while (o is Instance) o = ((Instance)o).Parent;
            return o as Thing;
        }
    }

    public class Sheet : Bag { public Sprite Of; }

    public class SpriteObj : Thing
    {
        public readonly Sprite S;
        private bool killed;
        private object onFinish, shader;
        private bool told;

        public SpriteObj(Sprite s) { S = s; if (s.Script == null) s.Script = this; }

        public static object For(Sprite s) { return s == null ? null : s.Script ?? new SpriteObj(s); }
        private static float F(object[] a, int i, float fallback = 0) { return a.Length > i ? (float)Script.Num(a[i], fallback) : fallback; }

        public static string Image(object path)
        {
            string s = path as string ?? "";
            if (s.StartsWith("assets/images/")) s = s.Substring(14);
            if (s.EndsWith(".png")) s = s.Substring(0, s.Length - 4);
            return s.Substring(s.IndexOf(':') + 1);
        }

        private static bool Exists(string image)
        {
            if (Platform.I.Has("assets/images/" + image + ".png")) return true;
            Script.Complain("no image " + image);
            return false;
        }

        public SpriteObj Show(object path)
        {
            string image = Image(path);
            if (Exists(image)) { S.Load(image); S.UpdateHitbox(); }
            return this;
        }

        public SpriteObj Sparrow(object path)
        {
            string image = Image(path);
            if (!Exists(image)) return this;
            if (Platform.I.Has("assets/images/" + image + ".xml")) S.SetAtlas(Assets.Sparrow(image)); else S.Load(image);
            S.UpdateHitbox();
            return this;
        }

        private SpriteObj Solid(object[] a)
        {
            S.Load("gen/white");
            S.Smooth = false;
            S.ScaleX = F(a, 0) / S.FrameW; S.ScaleY = F(a, 1) / S.FrameH;
            S.UpdateHitbox();
            long c = (long)(a.Length > 2 ? Script.Num(a[2], 0xFFFFFFFF) : 0xFFFFFFFF);
            S.Tint((uint)(c & 0xFFFFFF));
            return this;
        }

        protected virtual float X { get { return S.X; } set { S.X = value; } }
        protected virtual float Y { get { return S.Y; } set { S.Y = value; } }

        public override object Get(string name)
        {
            switch (name)
            {
                case "x": return (double)X;
                case "y": return (double)Y;
                case "width": return (double)S.Width;
                case "height": return (double)S.Height;
                case "frameWidth": return (double)S.FrameW;
                case "frameHeight": return (double)S.FrameH;
                case "alpha": return (double)S.Alpha;
                case "angle": return (double)S.Angle;
                case "visible": return S.Visible;
                case "alive": case "exists": return !killed && !Gone;
                case "active": return true;
                case "flipX": return S.FlipX;
                case "flipY": return S.FlipY;
                case "antialiasing": return S.Smooth;
                case "zIndex": return Z;
                case "shader": return shader;
                case "color": return (double)(((int)(S.R * 255) << 16) | ((int)(S.G * 255) << 8) | (int)(S.B * 255));
                case "cameras": return Where == null ? null : new List<object> { Where };
                case "camera": return Where;
                case "animation": case "anim": return new AnimObj(this);
                case "frames": return new Sheet { Of = S }.With("frames", S.SheetFrames.Cast<object>().ToList());
                case "numFrames": return (double)S.SheetFrames.Count;
                case "scrollFactor": return new Point(() => S.ScrollX, () => S.ScrollY, (x, y) => S.Scroll(x, y));
                case "scale": return new Point(() => S.ScaleX, () => S.ScaleY, (x, y) => { S.ScaleX = x; S.ScaleY = y; });
                case "offset": return new Point(() => S.OffsetX, () => S.OffsetY, (x, y) => S.SetOffset(x, y));
                case "origin": return new Point(() => S.OriginX, () => S.OriginY, (x, y) => { S.OriginX = x; S.OriginY = y; });
                case "velocity": return new Point(() => S.VelX, () => S.VelY, (x, y) => { S.VelX = x; S.VelY = y; });
                case "acceleration": return new Point(() => S.AccX, () => S.AccY, (x, y) => { S.AccX = x; S.AccY = y; });
            }
            return null;
        }

        public override bool Set(string name, object v)
        {
            float f = (float)Script.Num(v);
            switch (name)
            {
                case "x": X = f; return true;
                case "y": Y = f; return true;
                case "width": S.Width = f; return true;
                case "height": S.Height = f; return true;
                case "alpha": S.Alpha = Math.Max(0, Math.Min(1, f)); return true;
                case "angle": S.Angle = f; return true;
                case "visible": S.Visible = Script.True(v); return true;
                case "flipX": S.FlipX = Script.True(v); return true;
                case "flipY": S.FlipY = Script.True(v); return true;
                case "antialiasing": S.Smooth = Script.True(v); return true;
                case "zIndex": Z = f; return true;
                case "color": S.Tint((uint)((long)Script.Num(v) & 0xFFFFFF)); return true;
                case "cameras": Where = v is List<object> && ((List<object>)v).Count > 0 ? ((List<object>)v)[0] : null; return true;
                case "camera": Where = v; return true;
                case "frames": if (v is string) Sparrow(v); else if (v is Sheet) S.Borrow(((Sheet)v).Of); return true;
                case "frame": if (v is Frame) S.ShowFrame((Frame)v); return true;
                case "blend": S.Glow = Equals(v, "add") || Equals(v, "screen") || Equals(v, 0.0) || Equals(v, 12.0); S.Darkens = Equals(v, "multiply") || Equals(v, 9.0); return true;
                case "shader": shader = v; if (v is Fader) ((Fader)v).On.Add(S); return true;
                case "active": case "exists": return true;
            }
            return false;
        }

        public override object Call(string name, object[] a)
        {
            switch (name)
            {
                case "loadTexture": case "loadGraphic": return Show(a[0]);
                case "loadSparrow": return Sparrow(a[0]);
                case "makeSolidColor": case "makeGraphic": return Solid(a);
                case "setPosition": X = F(a, 0); Y = F(a, 1); return this;
                case "setGraphicSize":
                    float w = F(a, 0), h = F(a, 1);
                    float sx = w / S.FrameW, sy = h / S.FrameH;
                    S.ScaleX = w <= 0 ? sy : sx; S.ScaleY = h <= 0 ? sx : sy;
                    return this;
                case "updateHitbox": S.UpdateHitbox(); return this;
                case "centerOffsets": S.CenterOffsets(); return this;
                case "screenCenter":
                    string axis = a.Length > 0 ? a[0] as string : null;
                    if (axis != "y") S.ScreenCenterX();
                    if (axis != "x") S.Y = (Game.Height - S.Height) / 2;
                    return this;
                case "getGraphicMidpoint": case "getMidpoint": return new Point(X + (name == "getMidpoint" ? S.Width : S.FrameW * S.ScaleX) / 2, Y + (name == "getMidpoint" ? S.Height : S.FrameH * S.ScaleY) / 2);
                case "getPosition": return new Point(X, Y);
                case "clone":
                    var copy = new Sprite(S.X, S.Y) { ScaleX = S.ScaleX, ScaleY = S.ScaleY, Smooth = S.Smooth, ScrollX = S.ScrollX, ScrollY = S.ScrollY };
                    return new SpriteObj(copy) { Z = Z, Where = Where };
                case "kill": killed = true; S.Visible = false; return null;
                case "revive": killed = false; S.Visible = true; return null;
                case "destroy": Gone = true; S.Dead = true; return null;
                case "isAnimationFinished": return S.AnimFinished;
                case "scriptCall": case "scriptGet": return null;
            }
            return base.Call(name, a);
        }

        public void WhenFinished(object f) { onFinish = f; }
        public void Replay() { told = false; }

        public override void Update(float dt) { S.Update(dt); Tell(); }
        public void Tell()
        {
            if (onFinish == null || told || !S.AnimFinished) return;
            told = true;
            Script.Call(onFinish, S.AnimName);
        }

        public override void Draw(Camera cam, float alpha = 1) { if (!Gone) S.DrawAt(cam, 0, 0, S.Alpha * alpha); }
    }

    public class Fader : Obj
    {
        public readonly List<Sprite> On = new List<Sprite>();
        public float Speed = 1;
        private float gone = 1;
        public override object Call(string name, object[] a)
        {
            if (name == "scriptCall") return Call((string)a[0], a.Length > 1 && a[1] is List<object> ? ((List<object>)a[1]).ToArray() : new object[0]);
            if (name == "reset") gone = 0;
            if (name == "update") gone += Speed * (float)Script.Num(a[0]);
            foreach (var s in On) s.Alpha = Math.Max(0, 1 - gone);
            return null;
        }
    }

    public class AtlasObj : SpriteObj
    {
        private readonly HashSet<string> known = new HashSet<string>();
        public AtlasObj(float x, float y, string sheet) : base(new Sprite(x, y))
        {
            if (Platform.I.Has("assets/images/" + Puppet.Image(sheet) + ".png")) S.SetPuppet(Puppet.Load(sheet));
            else { S.Visible = false; Script.Complain("no atlas " + sheet); }
        }

        public override object Get(string name)
        {
            if (name == "onAnimationComplete") return new Signal(f => WhenFinished(f));
            return base.Get(name);
        }

        public override object Call(string name, object[] a)
        {
            if (name == "getCurrentAnimation") return S.AnimName;
            if (name != "playAnimation" && name != "play") return base.Call(name, a);
            string anim = a.Length > 0 ? a[0] as string ?? "" : "";
            bool loop = a.Length > 3 && Script.True(a[3]);
            string key = anim + (loop ? "+" : "");
            if (known.Add(key)) S.AddLabel(key, anim, 24, loop);
            Replay();
            S.Play(key, a.Length < 2 || Script.True(a[1]));
            return null;
        }
    }

    public class TileObj : SpriteObj
    {
        private readonly float width;
        private float shift;
        public TileObj(Sprite s, float width) : base(s) { this.width = width; }
        public override object Get(string name) { return name == "scrollX" ? (double)shift : base.Get(name); }
        public override bool Set(string name, object v) { if (name != "scrollX") return base.Set(name, v); shift = (float)Script.Num(v); return true; }

        public override void Draw(Camera cam, float alpha = 1)
        {
            if (Gone || !S.Visible) return;
            float step = S.FrameW * S.ScaleX, seen = Game.Width / Math.Max(0.1f, cam.Zoom), edge = cam.ScrollX * S.ScrollX + (Game.Width - seen) / 2;
            float from = ((S.X + shift * S.ScaleX - edge) % step + step) % step + edge - step, until = edge + seen;
            float pull = (S.ScaleX - 1) * S.FrameW / 2 + S.OffsetX;
            for (float x = from; x < until; x += step) S.DrawAt(cam, x - S.X + pull, 0, S.Alpha * alpha);
        }
    }

    public class AnimObj : Obj
    {
        private readonly SpriteObj of;
        public AnimObj(SpriteObj of) { this.of = of; }

        public override object Get(string name)
        {
            switch (name)
            {
                case "curAnim": return of.S.AnimName == "" ? null : new Bag().With("name", of.S.AnimName).With("finished", of.S.AnimFinished).With("curFrame", (double)of.S.CurFrame).With("numFrames", (double)of.S.FrameCount);
                case "name": return of.S.AnimName;
                case "finished": return of.S.AnimFinished;
                case "onFinish": return new Signal(f => of.WhenFinished(f));
            }
            return null;
        }

        public override bool Set(string name, object v)
        {
            if (name == "finishCallback") of.WhenFinished(v);
            return true;
        }

        public override object Call(string name, object[] a)
        {
            Func<int, object, object> arg = (i, other) => a.Length > i && a[i] != null ? a[i] : other;
            switch (name)
            {
                case "play":
                    if (!of.S.HasAnim(Script.Str(a[0]))) { Script.Complain("no animation " + a[0]); return null; }
                    of.Replay();
                    of.S.Play((string)a[0], Script.True(arg(1, false)), (int)Script.Num(arg(3, 0.0)));
                    return null;
                case "addByPrefix": of.S.AddByPrefix((string)a[0], (string)a[1], (float)Script.Num(arg(2, 30.0)), Script.True(arg(3, true))); return null;
                case "addByIndices":
                    of.S.AddByIndices((string)a[0], (string)a[1], ((List<object>)a[2]).Select(v => (int)Script.Num(v)).ToArray(), (float)Script.Num(arg(4, 30.0)), Script.True(arg(5, true)));
                    return null;
                case "getByName": return of.S.HasAnim((string)a[0]) ? new Bag().With("name", a[0]).With("frames", of.S.FramesOf((string)a[0]).Select(i => (object)(double)i).ToList()).With("frameRate", (double)of.S.FpsOf((string)a[0])) : null;
                case "add":
                    of.S.AddIfAny((string)a[0], ((List<object>)a[1]).Select(v => (int)Script.Num(v, -1)), (float)Script.Num(arg(2, 30.0)), Script.True(arg(3, true)));
                    return null;
                case "exists": return of.S.HasAnim((string)a[0]);
                case "pause": of.S.PauseAnim(); return null;
                case "resume": of.S.ResumeAnim(); return null;
            }
            return null;
        }
    }

    public class Signal : Obj
    {
        private readonly Action<object> add;
        public Signal(Action<object> add) { this.add = add; }
        public override object Call(string name, object[] a) { if (name.StartsWith("add")) add(a[0]); return null; }
    }

    public class CharacterObj : SpriteObj
    {
        public readonly Character C;
        public object Kind = "other";
        public CharacterObj(Character c) : base(c) { C = c; }

        protected override float X { get { return C.X; } set { Shift(value - C.X, 0); } }
        protected override float Y { get { return C.Y; } set { Shift(0, value - C.Y); } }
        private void Shift(float x, float y) { C.X += x; C.Y += y; C.FocusX += x; C.FocusY += y; }

        public override object Get(string name)
        {
            switch (name)
            {
                case "idleSuffix": return C.IdleSuffix;
                case "danceEvery": return (double)C.DanceEvery;
                case "holdTimer": return (double)C.HoldTimer;
                case "characterId": return C.Name;
                case "characterName": return C.Name;
                case "characterType": return Kind;
                case "debug": return false;
                case "cameraFocusPoint": return new Point(() => C.FocusX, () => C.FocusY, (x, y) => { C.FocusX = x; C.FocusY = y; });
                case "originalPosition": return new Point(C.X, C.Y);
            }
            return base.Get(name);
        }

        public override bool Set(string name, object v)
        {
            switch (name)
            {
                case "idleSuffix": C.IdleSuffix = v as string ?? ""; return true;
                case "danceEvery": C.DanceEvery = (float)Script.Num(v); return true;
                case "holdTimer": C.HoldTimer = (float)Script.Num(v); return true;
            }
            return base.Set(name, v);
        }

        private static readonly string[] Dirs = { "LEFT", "DOWN", "UP", "RIGHT" };

        public override object Call(string name, object[] a)
        {
            Func<int, bool> flag = i => a.Length > i && Script.True(a[i]);
            switch (name)
            {
                case "playAnimation":
                    Replay();
                    var hook = C.PlayHook;
                    C.PlayHook = null;
                    C.PlayAnim(Script.Str(a[0]), flag(1), flag(2));
                    C.PlayHook = hook;
                    return null;
                case "playSingAnimation":
                    string end = a.Length > 2 && a[2] is string && (string)a[2] != "" ? "-" + a[2] : "";
                    C.Sing(Dirs[(int)Script.Num(a[0]) & 3], end, flag(1));
                    return null;
                case "dance": C.Dance(flag(0)); return null;
                case "hasAnimation": return C.HasAnim(Script.Str(a[0]));
                case "getCurrentAnimation": return C.AnimName;
                case "isAnimationFinished": return C.AnimFinished;
                case "isSinging": return C.Singing;
                case "getSingingDuration": return (double)C.HoldTimer;
                case "resetCharacter": C.IdleSuffix = ""; C.Dance(true); return null;
                case "initHealthIcon": case "resetCameraFocusPoint": return null;
            }
            return base.Call(name, a);
        }
    }

    public class GroupObj : Thing
    {
        public readonly List<object> Members = new List<object>();
        private float x, y, alpha = 1;
        private bool visible = true;

        public override object Get(string name)
        {
            switch (name)
            {
                case "members": return Members;
                case "length": return (double)Members.Count;
                case "alpha": return (double)alpha;
                case "visible": return visible;
                case "x": return (double)x;
                case "y": return (double)y;
                case "zIndex": return Z;
                case "exists": case "alive": return !Gone;
            }
            return null;
        }

        private void Each(string name, Func<double, double> change)
        {
            foreach (var m in Members.OfType<Obj>()) m.Set(name, change(Script.Num(m.Get(name))));
        }

        public override bool Set(string name, object v)
        {
            float f = (float)Script.Num(v);
            switch (name)
            {
                case "alpha": alpha = f; return true;
                case "visible": visible = Script.True(v); return true;
                case "x": float dx = f - x; x = f; Each("x", n => n + dx); return true;
                case "y": float dy = f - y; y = f; Each("y", n => n + dy); return true;
                case "zIndex": Z = f; return true;
                case "cameras": Where = v is List<object> && ((List<object>)v).Count > 0 ? ((List<object>)v)[0] : null; return true;
                case "camera": Where = v; return true;
            }
            return false;
        }

        public override object Call(string name, object[] a)
        {
            switch (name)
            {
                case "add": Members.Add(a[0]); return a[0];
                case "remove": Members.Remove(a[0]); return a[0];
                case "clear": Members.Clear(); return null;
                case "forEach": case "forEachAlive": foreach (var m in Members.ToList()) Script.Call(a[0], m); return null;
                case "refresh": Members.Sort((p, q) => Depth(p).CompareTo(Depth(q))); return null;
                case "iterator": return Members.ToList();
                case "destroy": case "kill": Gone = true; return null;
                case "revive": Gone = false; return null;
                case "setPosition": Set("x", a[0]); Set("y", a[1]); return null;
            }
            return null;
        }

        private static double Depth(object o) { var t = Of(o); return t == null ? 0 : t.Z; }

        public override void Update(float dt)
        {
            foreach (var m in Members.ToList()) { var t = Of(m); if (t != null) t.Update(dt); }
        }

        public override void Draw(Camera cam, float fade = 1)
        {
            if (!visible || Gone) return;
            foreach (var m in Members) { var t = Of(m); if (t != null) t.Draw(cam, alpha * fade); }
        }
    }

    public class TextObj : Thing
    {
        private Text text;
        private float width;

        public TextObj(object[] a)
        {
            text = new Text(Arg(a, 0), Arg(a, 1), a.Length > 3 ? a[3] as string ?? "" : "", Arg(a, 4, 8));
            width = Arg(a, 2);
        }

        private static float Arg(object[] a, int i, float other = 0) { return a.Length > i ? (float)Script.Num(a[i], other) : other; }

        public override object Get(string name)
        {
            switch (name)
            {
                case "text": return text.Value;
                case "x": return (double)text.X;
                case "y": return (double)text.Y;
                case "alpha": return (double)text.Alpha;
                case "visible": return text.Visible;
                case "width": return (double)text.Width;
                case "height": return (double)(text.Size * text.Value.Split('\n').Length);
                case "zIndex": return Z;
                case "scrollFactor": return new Point(0, 0);
            }
            return null;
        }

        public override bool Set(string name, object v)
        {
            float f = (float)Script.Num(v);
            switch (name)
            {
                case "text": text.Value = width > 0 ? text.Wrap(Script.Str(v), width) : Script.Str(v); return true;
                case "x": text.X = f; return true;
                case "y": text.Y = f; return true;
                case "alpha": text.Alpha = f; return true;
                case "visible": text.Visible = Script.True(v); return true;
                case "color": text.Color = (uint)((long)Script.Num(v) & 0xFFFFFF); return true;
                case "size": text.Size = f; return true;
                case "font": text = new Text(text.X, text.Y, text.Value, text.Size, Text.Family(Script.Str(v))) { Color = text.Color, Alpha = text.Alpha, Visible = text.Visible, Center = text.Center }; return true;
                case "fieldWidth": width = f; return true;
                case "zIndex": Z = f; return true;
                case "cameras": Where = v is List<object> && ((List<object>)v).Count > 0 ? ((List<object>)v)[0] : null; return true;
                case "camera": Where = v; return true;
            }
            return true;
        }

        public override object Call(string name, object[] a)
        {
            switch (name)
            {
                case "setFormat":
                    if (a.Length > 0 && a[0] is string) Set("font", a[0]);
                    text.Size = Arg(a, 1, text.Size);
                    if (a.Length > 2) Set("color", a[2] ?? 16777215.0);
                    if (a.Length > 3) text.Center = Equals(a[3], "center");
                    return this;
                case "screenCenter":
                    string axis = a.Length > 0 ? a[0] as string : null;
                    if (axis != "y") text.ScreenCenterX();
                    if (axis != "x") text.Y = (Game.Height - text.Size) / 2;
                    return this;
                case "setPosition": text.X = Arg(a, 0); text.Y = Arg(a, 1); return this;
                case "destroy": case "kill": Gone = true; return null;
            }
            return null;
        }

        public override void Update(float dt) { }
        public override void Draw(Camera cam, float alpha = 1)
        {
            if (Gone) return;
            float was = text.Alpha;
            text.Alpha = was * alpha;
            text.Draw(cam);
            text.Alpha = was;
        }
    }

    public class SoundObj : Obj
    {
        private readonly string path;
        private readonly bool looped;
        private float volume;
        private ISong song;
        private System.Threading.Tasks.Task<ISong> opening;
        private bool playing, held;
        private double time;
        private float fadeTo, fadeBy;
        private object done;

        public SoundObj(string path, float volume, bool looped)
        {
            string last = path.Substring(path.LastIndexOf('/') + 1), kind = path.Contains("/music/") ? "assets/music/" : "assets/sounds/";
            this.path = Platform.I.Has(path) ? path : kind + last;
            this.volume = volume; this.looped = looped;
        }

        private bool Short { get { return !looped && path.Contains("/sounds/") && done == null; } }

        public void Play()
        {
            if (!Platform.I.Has(path)) { Script.Complain("no sound " + path); return; }
            Stop();
            if (Short) { Assets.Play(path, volume); return; }
            playing = true;
            opening = System.Threading.Tasks.Task.Run(() => Platform.I.OpenSong(path, null));
        }

        public void Stop()
        {
            playing = false;
            if (opening != null) opening.ContinueWith(t => { if (t.Status == System.Threading.Tasks.TaskStatus.RanToCompletion) t.Result.Dispose(); });
            opening = null;
            if (song != null) song.Dispose();
            song = null;
        }

        public void Hold(bool on)
        {
            held = on;
            if (song == null) return;
            if (on) song.Pause(); else song.Resume();
        }

        public void Update()
        {
            if (held) return;
            if (fadeBy != 0)
            {
                float next = volume + fadeBy / 60;
                if (fadeBy > 0 ? next >= fadeTo : next <= fadeTo) { next = fadeTo; fadeBy = 0; }
                Set("volume", (double)next);
            }
            if (opening != null && opening.IsCompleted)
            {
                var t = opening;
                opening = null;
                if (t.IsFaulted) { playing = false; Script.Complain(path + ": " + t.Exception.InnerException.Message); return; }
                song = t.Result;
                song.Loop = looped;
                song.Volume = volume;
                song.Play(0);
            }
            if (song == null) return;
            time = song.Update();
            if (!song.Finished) return;
            Stop();
            if (done != null) Script.Call(done);
        }

        public override object Get(string name)
        {
            switch (name)
            {
                case "volume": return (double)volume;
                case "time": return time;
                case "length": return 0.0;
                case "isPlaying": case "playing": return playing;
                case "exists": case "active": return true;
                case "looped": return looped;
            }
            return null;
        }

        public override bool Set(string name, object v)
        {
            if (name == "volume") { volume = (float)Script.Num(v); if (song != null) song.Volume = volume; }
            else if (name == "onComplete") done = v;
            return true;
        }

        public override object Call(string name, object[] a)
        {
            switch (name)
            {
                case "play": Play(); return this;
                case "stop": case "destroy": case "kill": Stop(); return this;
                case "fadeOut": case "fadeIn":
                    fadeTo = (float)Script.Num(a.Length > (name == "fadeIn" ? 2 : 1) ? a[name == "fadeIn" ? 2 : 1] : null, name == "fadeIn" ? 1 : 0);
                    if (name == "fadeIn") Set("volume", a.Length > 1 ? a[1] : 0.0);
                    fadeBy = (fadeTo - volume) / Math.Max(0.01f, (float)Script.Num(a.Length > 0 ? a[0] : null, 1));
                    return this;
                case "pause": Hold(true); return this;
                case "resume": Hold(false); return this;
            }
            return null;
        }
    }
}

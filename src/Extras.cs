using System;
using System.Collections.Generic;
using System.Linq;

namespace FNF
{
    public class CreditsState : State
    {
        private class Line { public Text Text; public float Y; }

        private readonly List<Line> lines = new List<Line>();
        private Sprite bg;
        private float y = Game.Height, length;
        private bool leaving;

        public override IEnumerable<string> Images { get { return new[] { "menuDesat" }; } }

        public override void Create()
        {
            bg = new Sprite(0, 0, "menuDesat") { Alpha = 0.1f }.SetSize(Game.Width);
            bg.UpdateHitbox();
            bg.Tint(0xB57EDC);
            foreach (var entry in Library.Json("credits")["entries"])
            {
                string header = (string)entry["header"];
                if (header != null) { Add(header, 32); length += 32; }
                if (entry["body"] != null) foreach (var l in entry["body"]) Add((string)l["line"] ?? "", 24);
                length += 60;
            }
            Music.Play("assets/music/freeplayRandom.ogg", 0);
            Music.Fade(6, 0, 0.8f);
        }

        private void Add(string words, float size)
        {
            var t = new Text(24, 0, "", size, true);
            t.Value = t.Wrap(words, Game.Width - 48);
            lines.Add(new Line { Text = t, Y = length });
            length += size * t.Value.Split('\n').Length;
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            if (leaving) return;
            y -= (Keys.Held(Key.Accept) ? 400 : 100) * dt;
            if (!Keys.Pressed(Key.Back) && y > -length) return;
            leaving = true;
            Assets.Play("cancelMenu");
            Music.Menu(0);
            Game.SwitchTo(new MainMenuState());
        }

        public override void Draw()
        {
            Util.Rect(0, 0, Game.Width, Game.Height, 0, 1);
            bg.Draw(Hud);
            foreach (var l in lines)
            {
                l.Text.Y = y + l.Y;
                if (l.Text.Y > -120 && l.Text.Y < Game.Height) l.Text.Draw(Hud);
            }
        }
    }

    public class VideoState : State
    {
        private readonly string name;
        private readonly Func<State> next;
        private Film film;
        private bool leaving;

        public VideoState(string name, Func<State> next) { this.name = name; this.next = next; }

        public static bool Exists(string name) { return Platform.I.Has("assets/videos/" + name + ".mp4"); }
        public override IEnumerable<string> Images { get { return new string[0]; } }

        public override void Create()
        {
            Music.Stop();
            film = Film.Named(name);
            if (film != null) film.Start();
        }

        public override void Closed() { if (film != null) film.Dispose(); film = null; }

        public override void Update(float dt)
        {
            base.Update(dt);
            if (leaving) return;
            if (film != null && !film.Update(dt) && !Keys.Pressed(Key.Accept) && !Keys.Pressed(Key.Start) && !Keys.Pressed(Key.Back)) return;
            leaving = true;
            Game.SwitchTo(next());
        }

        public override void Draw()
        {
            if (film != null) film.Draw(); else Util.Rect(0, 0, Game.Width, Game.Height, 0, 1);
        }
    }

    public class OffsetsState : State
    {
        private const double Gap = 500;
        private readonly Sprite[] notes = new Sprite[4];
        private readonly List<double> taps = new List<double>();
        private Sprite strum;
        private Text input, visual, average, help;
        private double last = double.NaN;
        private bool leaving;
        private float held;

        public override IEnumerable<string> Images { get { return new[] { "NOTE_assets" }; } }

        public override void Create()
        {
            Music.Play("assets/sounds/soundTest.ogg");
            strum = new Sprite(0, 50);
            strum.SetAtlas(Assets.Sparrow("NOTE_assets"));
            strum.AddByPrefix("static", "arrow static instance 2").AddByPrefix("pressed", "down press", 24, false).AddByPrefix("confirm", "down confirm", 24, false).Play("static");
            strum.Resize(0.7f);
            strum.ScreenCenterX();
            for (int i = 0; i < notes.Length; i++)
            {
                var n = notes[i] = new Sprite();
                n.SetAtlas(Assets.Sparrow("NOTE_assets"));
                n.AddByPrefix("scroll", "blue instance").Play("scroll");
                n.Resize(0.7f);
                n.X = strum.X;
            }
            visual = new Text(60, 60, "", 24);
            input = new Text(800, 60, "", 24);
            average = new Text(800, 170, "", 24);
            help = new Text(0, Game.Height - 50, "A: Tap to the beat    Left/Right: Input    Up/Down: Visual    X: Reset    B: Back", 22);
            help.ScreenCenterX();
        }

        private static int Clamp(int v) { return Math.Max(-500, Math.Min(500, v)); }

        private void Tap()
        {
            double now = Music.Time - 35 - Options.VisualOffset, off = now - Math.Round(now / Gap) * Gap;
            last = off;
            taps.Add(off);
            if (taps.Count > 16) taps.RemoveAt(0);
            strum.Play(Math.Abs(off - Options.InputOffset) < 90 ? "confirm" : "pressed", true);
            strum.CenterOffsets();
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            strum.Update(dt);
            if (strum.AnimName != "static" && strum.AnimFinished) { strum.Play("static"); strum.CenterOffsets(); }
            double beat = Math.Floor((Music.Time - Options.VisualOffset) / Gap);
            for (int i = 0; i < notes.Length; i++) notes[i].Y = (float)(50 + ((beat + i) * Gap - (Music.Time - Options.VisualOffset)) * 0.45);
            input.Value = "INPUT OFFSET: " + Options.InputOffset + "ms" + (double.IsNaN(last) ? "" : "\nLast tap: " + Math.Round(last) + "ms");
            visual.Value = "VISUAL OFFSET: " + Options.VisualOffset + "ms";
            average.Value = taps.Count < 4 ? "Keep tapping..." : "Input offset you need: " + Math.Round(taps.Average()) + "ms";
            if (leaving) return;
            if (Keys.Pressed(Key.Back))
            {
                leaving = true;
                Save.Write();
                Assets.Play("cancelMenu");
                Music.Menu(0);
                Game.SwitchTo(new OptionsState());
                return;
            }
            if (Keys.Pressed(Key.Accept)) Tap();
            if (Keys.Pressed(Key.Switch)) { Options.InputOffset = Options.VisualOffset = 0; taps.Clear(); }
            int side = (Keys.Held(Key.Right) ? 1 : 0) - (Keys.Held(Key.Left) ? 1 : 0), up = (Keys.Held(Key.Up) ? 1 : 0) - (Keys.Held(Key.Down) ? 1 : 0);
            if (side == 0 && up == 0) { held = 0; return; }
            bool first = held == 0;
            held += dt;
            if (!first && held < 0.45f) return;
            if (!first) held -= 0.04f;
            Options.InputOffset = Clamp(Options.InputOffset + side);
            Options.VisualOffset = Clamp(Options.VisualOffset + up);
        }

        public override void Draw()
        {
            Util.Rect(0, 0, Game.Width, Game.Height, 0, 1);
            int lit = (int)((Music.Time / Gap) % 8);
            for (int i = 0; i < 8; i++) Util.Rect(2, 92 * i, 40, 86, 0xFFFFFF, i == lit ? 0.9f : 0.1f);
            Util.Rect(strum.X, 0, strum.Width, Game.Height, 0xFFFFFF, 0.1f);
            strum.Draw(Hud);
            foreach (var n in notes) if (n.Y > -20) n.Draw(Hud);
            foreach (var t in new[] { visual, input, average, help }) t.Draw(Hud);
        }
    }
}

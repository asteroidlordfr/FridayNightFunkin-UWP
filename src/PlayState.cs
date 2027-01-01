using System;
using System.Collections.Generic;
using System.Linq;

namespace FNF
{
    public class Note : Sprite
    {
        public const float SwagWidth = 160 * 0.7f, HoldEdge = 50 + SwagWidth / 2;
        private static readonly string[] Colors = { "purple", "blue", "green", "red" };
        private static readonly string[] Ends = { "pruple end hold", "blue hold end", "green hold end", "red hold end" };

        public readonly double Time;
        public readonly int Dir;
        public readonly bool IsHold, MustPress;
        public readonly string Kind;
        private readonly double late;
        public bool CanBeHit, TooLate, WasGoodHit, Heard, Sung;
        public int Piece;

        public Note(double time, int dir, bool mustPress, Note previous, bool hold, bool pixel, double speed, string kind = "")
        {
            late = Math.Max(Conductor.Late, Math.Min(Conductor.LateSlow, 110 / (0.45 * speed)));
            Time = time; Dir = dir; IsHold = hold; MustPress = mustPress; Kind = kind;
            X = 50; Y = -2000; ScrollX = ScrollY = 0;
            if (pixel)
            {
                SetAtlas(hold ? Assets.Grid("weeb/pixelUI/arrowEndsNew", 9, 6) : Assets.Grid("weeb/pixelUI/arrows-pixels", 17, 17));
                if (hold) { AddFrames("end", new[] { dir * 2 + 1 }); AddFrames("hold", new[] { dir * 2 }); }
                else AddFrames("scroll", new[] { 4 + dir });
                Smooth = false;
                Resize(6);
            }
            else
            {
                SetAtlas(Assets.Sparrow("NOTE_assets"));
                AddByPrefix("scroll", Colors[dir] + " instance");
                if (hold) { AddByPrefix("end", Ends[dir]); AddByPrefix("hold", Colors[dir] + " hold piece"); }
                Resize(0.7f);
            }
            X += SwagWidth * dir;
            Play("scroll");
            if (hold)
            {
                Alpha = 0.6f;
                X += Width / 2;
                Play("end");
                UpdateHitbox();
                X -= Width / 2;
                if (pixel) X += 30;
                if (previous != null && previous.IsHold)
                {
                    previous.Play("hold");
                    previous.OffsetY = -19;
                    previous.ScaleY *= 2.25f * (float)Math.Round(speed, 1);
                }
            }
            UpsideDown = Options.Downscroll;
            FlipY = hold && Options.Downscroll;
            if (mustPress) X += Game.Width / 2;
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            double now = Conductor.SongPosition;
            if (MustPress)
            {
                now -= Conductor.InputDelay;
                CanBeHit = Time >= now - late && Time < now + Conductor.Early;
                if (Time < now - late && !(IsHold && WasGoodHit)) TooLate = true;
            }
            else if (Time <= now) WasGoodHit = true;
            CutAbove = IsHold && (!MustPress || WasGoodHit) ? HoldEdge : float.NaN;
            if (TooLate && Alpha > 0.3f) Alpha = 0.3f;
        }
    }

    public class HealthIcon : Sprite
    {
        public static string Image(string who) { return "icons/icon-" + Library.Character(who).Icon; }

        public HealthIcon(string who, bool isPlayer)
        {
            string image = Image(who);
            int size = Assets.Image(image).Height;
            var sheet = Assets.Grid(image, size, size);
            if (sheet.Frames.Count == 0) sheet = Assets.Single(image);
            SetAtlas(sheet);
            AddFrames("icon", new[] { 0, Math.Min(1, sheet.Frames.Count - 1) }, 0, false);
            Play("icon");
            FlipX = isPlayer;
            Smooth = size >= 100;
            SetSize(150);
            UpdateHitbox();
        }
    }

    public partial class PlayState : State
    {
        public static List<string> Playlist = new List<string>();
        public static bool StoryMode;
        public static int Week, CampaignScore;
        public static bool Botplay;
        public static int Deaths;

        private static readonly string[] Dirs = { "LEFT", "DOWN", "UP", "RIGHT" };

        protected readonly Song song;
        private readonly string stage;
        private readonly StageData layout;
        private readonly bool pixel;
        private ISong audio;

        protected Character dad, gf;
        protected Boyfriend bf;
        private readonly List<Note> unspawned = new List<Note>(), notes = new List<Note>();
        private readonly List<Sprite> strums = new List<Sprite>(), playerStrums = new List<Sprite>();
        private Sprite barBack, iconP1, iconP2;
        private Text score;

        protected float health = 1, defaultZoom = 1.05f;
        private int combo, misses, points, nextEvent, bopEvery = 4;
        private float zoom, bop = 1, bopBy = 0.015f;
        private int zoomTween;
        private bool started, songPlaying, ending;
        private double position = -5000;
        protected bool paused;
        public static bool Practice;
        private static string lastId;
        public static void DropHelp() { Botplay = Practice = false; }
        private Climb climb;
        private bool dead, usedBot, exploded;
        private Text botText;
        private readonly Tally tally = new Tally();
        public static Tally Campaign = new Tally();
        private bool newBest;
        private readonly double firstSpeed;
        private readonly int jeff = GameOver.PickJeff();
        private PauseMenu pause;
        private GameOver over;

        public PlayState(Song song, bool skipIntro = false)
        {
            this.skipIntro = skipIntro;
            this.song = song;
            stage = song.Stage;
            layout = Library.Stage(stage);
            zoom = defaultZoom = layout.Zoom;
            firstSpeed = song.Speed;
            pixel = song.Pixel;
        }

        private string DeadName { get { return Library.Character(song.Player).Has("firstDeath") ? song.Player : "bf"; } }
        private string GfName { get { return song.Girlfriend ?? "gf"; } }

        public override IEnumerable<string> Images
        {
            get
            {
                var l = new List<string> { HealthIcon.Image(song.Player), HealthIcon.Image(song.Opponent), "healthBar", "alphabet", "noteSplashes" };
                l.AddRange(new[] { "sick", "good", "bad", "shit" }.Concat(Enumerable.Range(0, 10).Select(i => "num" + i)).Select(Popup));
                l.AddRange(new[] { "ready", "set", "go" }.Select(Countdown));
                if (pixel) l.AddRange(new[] { "weeb/pixelUI/arrows-pixels", "weeb/pixelUI/arrowEndsNew" }); else l.Add("NOTE_assets");
                foreach (var c in new[] { new[] { GfName, "gf" }, new[] { song.Player, "bf" }, new[] { song.Opponent, "dad" }, new[] { DeadName, "bf" } })
                {
                    l.AddRange(Library.Character(c[0]).Sheets.Select(x => x + GradeOf(c[1])));
                    if (c[0].EndsWith("-dark")) l.AddRange(Library.Character(Bright(c[0])).Sheets);
                }
                l.AddRange(layout.Props.Where(x => !x.Sheet.StartsWith("#")).Select(x => x.Sheet + GradeOf(x.Name)));
                l.AddRange(WeekendImages());
                if (song.Key == "stress") l.Add("tankmanKilled1");
                if (HasDialogue) l.AddRange(DialogueBox.Images(song.Key));
                l.AddRange(ScriptImages());
                return l;
            }
        }

        private string Popup(string name) { return "ui/popup/" + (pixel ? "pixel/" : "funkin/") + name; }
        private string Countdown(string name) { return "ui/countdown/" + (pixel ? "pixel/" : "funkin/") + name; }

        public override void LoadInBackground()
        {
            audio = Platform.I.OpenSong(song.Inst, song.PlayerVoices, song.OpponentVoices);
            if (HasFilm) film = Film.Open(song.Key);
            WeekendSounds();
            if (stage == Tank) Assets.Load(GameOver.JeffLine(jeff));
        }

        public override void Closed() { CloseScripts(); if (audio != null) { audio.Dispose(); audio = null; } if (film != null) { film.Dispose(); film = null; } }

        protected override double SongTime { get { return position; } }

        public override void Create()
        {
            if (lastId != song.Id) DropHelp();
            lastId = song.Id;
            Conductor.Follow(song.Tempo);
            Cam.Zoom = defaultZoom;

            bool gfSings = song.Opponent == "gf";
            gf = new Character(GfName, false, GradeOf("gf")) { Visible = !gfSings };
            gf.Place(layout.Girlfriend, layout.Girlfriend);
            dad = new Character(song.Opponent, false, GradeOf("dad"));
            dad.Place(gfSings ? layout.Girlfriend : layout.Opponent, layout.Opponent);
            bf = new Boyfriend(song.Player, GradeOf("bf"));
            bf.Place(layout.Player, layout.Player);
            foreach (var c in new[] { gf, dad, bf }) AddTwin(c);
            BuildStage();
            float camX = Blazin ? gf.FocusX + 50 : dad.FocusX, camY = Blazin ? gf.FocusY - 90 : dad.FocusY;

            MakeNotes();
            Cam.Follow(camX, camY, 0.04f);
            Cam.FocusOn(camX, camY);

            barBack = new Sprite(0, Game.Height * (Options.Downscroll ? 0.1f : 0.9f), "healthBar").Scroll(0);
            barBack.ScreenCenterX();
            score = new Text(barBack.X + barBack.Width - 190, barBack.Y + 30, "", 16, true);
            botText = new Text(12, Options.Downscroll ? 12 : Game.Height - 58, "BOTPLAY", 44, true);
            iconP1 = new HealthIcon(song.Player, true).Scroll(0);
            iconP2 = new HealthIcon(song.Opponent, false).Scroll(0);
            iconP1.Y = iconP2.Y = barBack.Y + 4 - 75;

            Intro();
        }

        private void MakeNotes()
        {
            Note previous = null;
            foreach (var n in song.Notes)
            {
                int dir = n.Dir % 4;
                bool must = n.Dir < 4;
                previous = new Note(n.Time, dir, must, previous, false, pixel, song.Speed, n.Kind);
                if (Blazin || Options.Middlescroll) Center(previous, must);
                unspawned.Add(previous);
                int pieces = (int)Math.Floor(n.Length / Conductor.StepCrochet + 0.01);
                for (int i = 0; i < pieces; i++)
                {
                    previous = new Note(n.Time + Conductor.StepCrochet * (i + 1), dir, must, previous, true, pixel, song.Speed, n.Kind) { Piece = i };
                    if (Blazin || Options.Middlescroll) Center(previous, must);
                    unspawned.Add(previous);
                }
            }
            var sorted = unspawned.OrderBy(n => n.Time).ToList();
            unspawned.Clear();
            unspawned.AddRange(sorted);
        }

        private static void Center(Sprite s, bool player)
        {
            if (player) s.X -= 274; else s.Visible = false;
        }

        protected void StartCountdown()
        {
            for (int player = 0; player < 2; player++)
                for (int i = 0; i < 4; i++) MakeStrum(player, i);
            started = true;
            Hud.Visible = true;
            position = -Conductor.Crochet * 5;
            int count = 0;
            After((float)(Conductor.Crochet / 1000), () =>
            {
                foreach (var c in new[] { dad, gf, bf }) c.Beat(count);
                string sound = "gameplay/countdown/" + (pixel ? "pixel" : "funkin") + "/intro";
                switch (count++)
                {
                    case 0: Assets.Play(sound + "THREE", 0.6f); break;
                    case 1: CountPicture(Countdown("ready")); Assets.Play(sound + "TWO", 0.6f); break;
                    case 2: CountPicture(Countdown("set")); Assets.Play(sound + "ONE", 0.6f); break;
                    case 3: CountPicture(Countdown("go")); Assets.Play(sound + "GO", 0.6f); break;
                }
            }, 5);
        }

        private void CountPicture(string image)
        {
            var s = new Sprite(0, 0, image).Scroll(0);
            s.Smooth = !pixel;
            if (pixel) s.Resize(6);
            s.ScreenCenter();
            float y = s.Y;
            World.Add(s);
            Tween((float)(Conductor.Crochet / 1000), Ease.CubeInOut, p => { s.Y = y + 100 * p; s.Alpha = 1 - p; }, 0, () => s.Dead = true);
        }

        private void MakeStrum(int player, int i)
        {
            var s = new Sprite(Note.SwagWidth * i, 50).Scroll(0);
            string d = Dirs[i];
            if (pixel)
            {
                s.SetAtlas(Assets.Grid("weeb/pixelUI/arrows-pixels", 17, 17));
                s.AddFrames("static", new[] { i });
                s.AddFrames("pressed", new[] { 4 + i, 8 + i }, 12, false);
                s.AddFrames("confirm", new[] { 12 + i, 16 + i }, i == 2 ? 12 : 24, false);
                s.Smooth = false;
                s.Resize(6);
            }
            else
            {
                s.SetAtlas(Assets.Sparrow("NOTE_assets"));
                s.AddByPrefix("static", "arrow static instance " + new[] { 1, 2, 4, 3 }[i]);
                s.AddByPrefix("pressed", d.ToLowerInvariant() + " press", 24, false);
                s.AddByPrefix("confirm", d.ToLowerInvariant() + " confirm", 24, false);
                s.Resize(0.7f);
            }
            s.Id = i;
            s.X += 50 + Game.Width / 2 * player;
            if (Blazin || Options.Middlescroll) Center(s, player == 1);
            s.Alpha = 0;
            s.Play("static");
            Tween(1, Ease.CircOut, p => { s.Y = 40 + 10 * p; s.Alpha = p; }, 0.5f + 0.2f * i);
            s.Y = 40;
            s.UpsideDown = Options.Downscroll;
            strums.Add(s);
            if (player == 1) playerStrums.Add(s);
        }

        private void ZoomTo(float to, float seconds, Func<float, float> ease)
        {
            int mine = ++zoomTween;
            if (seconds <= 0) { zoom = to; return; }
            float from = zoom;
            Tween(seconds, ease, p => { if (mine == zoomTween) zoom = from + (to - from) * p; });
        }

        private void RunEvents()
        {
            while (nextEvent < song.Events.Count && song.Events[nextEvent].Time <= position) Run(song.Events[nextEvent++]);
        }

        private static string Curve(SongEvent e)
        {
            string ease = e.Text("ease") ?? "linear", way = e.Text("easeDir") ?? "";
            return ease == "linear" || ease == "INSTANT" || ease == "CLASSIC" || ease.EndsWith("In") || ease.EndsWith("Out") ? ease : ease + way;
        }

        private void Run(SongEvent e)
        {
            if (RunScripted(e)) return;
            switch (e.Name)
            {
                case "FocusCamera":
                    int who = e.Value is Newtonsoft.Json.Linq.JObject ? (int)e.Number("char", 0) : (int)e.Value;
                    var target = who == 0 ? bf : who == 1 ? dad : who == 2 ? gf : null;
                    if (who < 2) Look(who == 1);
                    Cam.TargetX = e.Number("x", 0) + (target == null ? 0 : target.FocusX);
                    Cam.TargetY = e.Number("y", 0) + (target == null ? 0 : target.FocusY);
                    if (e.Text("ease") == "INSTANT") Cam.FocusOn(Cam.TargetX, Cam.TargetY);
                    break;
                case "ZoomCamera":
                    string ease = Curve(e);
                    float to = e.Number("zoom", 1) * (e.Text("mode") == "direct" ? 1 : defaultZoom);
                    ZoomTo(to, ease == "INSTANT" ? 0 : e.Number("duration", 4) * (float)Conductor.StepCrochet / 1000, Ease.Named(ease));
                    break;
                case "ScrollSpeed":
                    float was = (float)song.Speed, goal = e.Number("scroll", 1) * (e.Value["absolute"] != null && (bool)e.Value["absolute"] ? 1 : (float)firstSpeed);
                    string curve = Curve(e);
                    if (curve == "INSTANT") { song.Speed = goal; break; }
                    Tween(Math.Max(0.001f, e.Number("duration", 4) * (float)Conductor.StepCrochet / 1000), Ease.Named(curve), p => song.Speed = was + (goal - was) * p);
                    break;
                case "SetCameraBop":
                    bopEvery = Math.Max(1, (int)e.Number("rate", 4));
                    bopBy = 0.015f * e.Number("intensity", 1);
                    break;
                case "PlayAnimation":
                    bool force = e.Value["force"] != null && (bool)e.Value["force"];
                    string name = e.Text("target"), anim = e.Text("anim");
                    Sprite prop;
                    if (name == "boyfriend" || name == "bf" || name == "player") bf.PlayAnim(anim, force, force);
                    else if (name == "dad" || name == "opponent") dad.PlayAnim(anim, force, force);
                    else if (name == "girlfriend" || name == "gf") gf.PlayAnim(anim, force, force);
                    else if (props.TryGetValue(name ?? "", out prop)) prop.Play(anim, force);
                    break;
            }
        }

        public override void Update(float dt)
        {
            if (dead) { over.Update(dt); return; }
            if (paused) { Keys.Interrupted = false; pause.Update(dt); return; }
            if (!started && (Keys.Pressed(Key.Start) || Interrupted)) { PauseCutscene(); return; }
            if (film != null) { UpdateFilm(dt); return; }

            if (started && !songPlaying)
            {
                position += dt * 1000;
                if (position >= 0 && !ending) { songPlaying = true; position = 0; Music.Stop(); audio.Play(0); if (Scripted) Tell("onSongStart", Event()); }
            }
            else if (songPlaying) position = audio.Update();

            if (songPlaying) RunEvents();
            UpdateStage(dt);
            UpdateWeekend(dt);
            base.Update(dt);
            if (dialogue != null) dialogue.Update(dt);
            UpdateScripts(dt);
            foreach (var s in strums) s.Update(dt);
            foreach (var n in notes) n.Update(dt);
            foreach (var s in splashes) s.Update(dt);
            splashes.RemoveAll(s => s.Dead);

            if ((Keys.Pressed(Key.Start) || Interrupted) && started && !ending) { OpenPause(); return; }

            UpdateIcons(dt);
            UpdateCamera(dt);

            if (Practice) { usedBot = true; health = Math.Max(health, 0.001f); }
            if (health <= 0) { Die(); return; }

            while (unspawned.Count > 0 && unspawned[0].Time - position < 1500) { notes.Add(unspawned[0]); unspawned.RemoveAt(0); }
            MoveNotes();
            if (started) HandleKeys();
            RestStrums();
            notes.RemoveAll(n => n.Dead);

            if (songPlaying && audio.Finished && !ending) EndSong();
        }

        private void UpdateIcons(float dt)
        {
            float k = Util.PerFrame(0.5f, dt);
            foreach (var i in new[] { iconP1, iconP2 })
            {
                i.SetSize((int)Math.Round(Util.Lerp(i.Width, 150, k)));
                i.UpdateHitbox();
            }
            PlaceIcons();
            health = Math.Min(health, 2);
            float percent = health * 50;
            iconP1.SetFrame(percent < 20 ? 1 : 0);
            iconP2.SetFrame(percent > 80 ? 1 : 0);
        }

        private void PlaceIcons()
        {
            float middle = barBack.X + 4 + (barBack.Width - 8) * (1 - Math.Max(0, Math.Min(2, health)) / 2);
            iconP1.X = middle - 26;
            iconP2.X = middle - (iconP2.Width - 26);
        }

        private void UpdateCamera(float dt)
        {
            if (!started) return;
            float k = Util.PerFrame(0.05f, dt);
            bop = Util.Lerp(bop, 1, k);
            Hud.Zoom = Util.Lerp(Hud.Zoom, 1, k);
            Cam.Zoom = zoom * bop;
        }

        private void MoveNotes()
        {
            double speed = 0.45 * Math.Round(song.Speed, 2);
            foreach (var n in notes)
            {
                if (n.Dead) continue;
                n.Y = (float)(50 - (position - Options.VisualOffset - n.Time) * speed);
                if (!n.MustPress && n.WasGoodHit && !n.Sung) OpponentHit(n);
                if (n.IsHold && n.WasGoodHit)
                {
                    if (n.Bottom <= Note.HoldEdge) n.Dead = true;
                    continue;
                }
                if (n.Y < -n.Height && n.TooLate)
                {
                    if (!n.WasGoodHit)
                    {
                        health -= 0.0475f;
                        audio.VoiceVolume = 0;
                        if (!n.IsHold) { gf.Drop(combo); combo = 0; misses++; Util.Rumble(0.5f, 0.15f); }
                        if (!n.IsHold && !PlayerKind(n, true, 0) && !bf.Stunned) bf.Sing(Dirs[n.Dir], "", true);
                        if (!n.IsHold) TellNote("onNoteMiss", n);
                    }
                    n.Dead = true;
                }
            }
        }

        private void OpponentHit(Note n)
        {
            n.Sung = true;
            if (OpponentKind(n)) dad.HoldTimer = 0;
            else if (n.Kind != "" && dad.HasAnim(n.Kind)) { dad.PlayAnim(n.Kind, true, true); dad.HoldTimer = 0; }
            else if (n.IsHold) dad.Keep(Dirs[n.Dir], n.Kind == "mom" ? "-alt" : "");
            else dad.Sing(Dirs[n.Dir], n.Kind == "mom" ? "-alt" : "");
            foreach (var s in strums) if (s.Id == n.Dir && !playerStrums.Contains(s)) s.Play("confirm", true);
            if (!n.IsHold) { n.Dead = true; TellNote("onNoteHit", n); }
        }

        private void RestStrums()
        {
            foreach (var s in strums)
            {
                if (playerStrums.Contains(s)) continue;
                if (s.AnimName == "confirm" && s.AnimFinished && !notes.Any(n => !n.Dead && !n.MustPress && n.IsHold && n.Dir == s.Id && n.Time - position < Conductor.StepCrochet)) s.Play("static");
                FitStrum(s);
            }
        }

        private void FitStrum(Sprite s)
        {
            s.CenterOffsets();
            if (s.AnimName == "confirm" && !pixel) { s.OffsetX -= 13; s.OffsetY -= 13; }
        }

        private void PlayBot(bool[] held)
        {
            usedBot = true;
            foreach (var n in notes)
                if (!n.Dead && n.MustPress && n.Time - (n.IsHold ? 90 : 0) <= position) Hit(n);

            foreach (var s in playerStrums)
                held[s.Id] = s.AnimName == "confirm" && (!s.AnimFinished ||
                    notes.Any(n => !n.Dead && n.MustPress && n.IsHold && n.Dir == s.Id && n.Time - position < Conductor.StepCrochet * 1.5));
        }

        private void HandleKeys()
        {
            var held = new bool[4]; var pressed = new bool[4]; bool anyHeld = false, anyPressed = false;
            if (Botplay)
            {
                PlayBot(held);
                anyHeld = held.Any(h => h);
            }
            else for (int i = 0; i < 4; i++)
            {
                held[i] = Keys.Held((Key)i); pressed[i] = Keys.Pressed((Key)i);
                anyHeld |= held[i]; anyPressed |= pressed[i];
            }

            if (anyPressed)
            {
                bf.HoldTimer = 0;
                for (int i = 0; i < 4; i++)
                {
                    if (!pressed[i]) continue;
                    int dir = i;
                    var lane = notes.Where(n => !n.Dead && n.Dir == dir && n.MustPress && n.CanBeHit && !n.TooLate && !n.WasGoodHit).OrderBy(n => n.Time).ToList();
                    var heads = lane.Where(n => !n.IsHold).ToList();
                    var next = heads.FirstOrDefault();
                    double judged = position - Conductor.InputDelay;
                    if (heads.Count > 1 && judged - next.Time > Conductor.Bad && Math.Abs(heads[1].Time - judged) < judged - next.Time) next = heads[1];
                    if (next != null) Hit(next);
                    else if (lane.Count == 0 && !Options.GhostTapping) Miss(i);
                }
            }

            if (anyHeld && !Botplay)
                foreach (var n in notes)
                    if (!n.Dead && n.CanBeHit && n.MustPress && n.IsHold && held[n.Dir]) Hit(n);

            bf.Holding = anyHeld;

            foreach (var s in playerStrums)
            {
                if (pressed[s.Id] && s.AnimName != "confirm") s.Play("pressed");
                if (!held[s.Id] && s.AnimName != "static") s.Play("static");
                FitStrum(s);
            }
        }

        private void Miss(int dir)
        {
            if (bf.Stunned) return;
            health -= 0.04f;
            gf.Drop(combo);
            misses++; combo = 0;
            points -= 10;
            Util.Rumble(0.5f, 0.15f);
            Assets.Play("missnote" + Util.Int(1, 3), Util.Float(0.1f, 0.2f));
            bf.Stunned = true;
            After(5 / 60f, () => bf.Stunned = false);
            if (Blazin) { Move(bf, "punchHigh"); Move(dad, Util.Chance(50) ? "dodge" : "block"); }
            else bf.Sing(Dirs[dir], "", true);
        }

        private void Hit(Note n)
        {
            if (n.WasGoodHit) return;
            if (!n.IsHold)
            {
                PopUp(n);
                combo++;
                tally.MaxCombo = Math.Max(tally.MaxCombo, combo);
                gf.Combo(combo);
                if (!Botplay) Util.Rumble(0.2f, 0.06f);
            }
            else if (!Botplay) Util.Rumble(Math.Min(0.8f, 0.15f + 0.12f * n.Piece), (float)Conductor.StepCrochet / 1000 + 0.05f);
            health += 0.023f;
            if (n.IsHold) bf.Keep(Dirs[n.Dir]);
            else if (!PlayerKind(n, false, Math.Abs(n.Time - position))) bf.Sing(Dirs[n.Dir]);
            foreach (var s in playerStrums) if (s.Id == n.Dir) s.Play("confirm", true);
            n.WasGoodHit = true;
            audio.VoiceVolume = 1;
            n.Dead = !n.IsHold;
            if (!n.IsHold) TellNote("onNoteHit", n);
        }

        private void PopUp(Note note)
        {
            double diff = Math.Abs(note.Time - (position - Conductor.InputDelay));
            string rating = "sick";
            if (Botplay) diff = 0;
            if (diff > Conductor.Bad) { rating = "shit"; tally.Shit++; }
            else if (diff > Conductor.Good) { rating = "bad"; tally.Bad++; }
            else if (diff > Conductor.Sick) { rating = "good"; tally.Good++; }
            else tally.Sick++;
            if (Options.Splashes && rating == "sick") splashes.Add(new NoteSplash(note));
            points += diff < 5 ? 500 : (int)(500 * (1 - 1 / (1 + Math.Exp(-0.08 * (diff - 54.99)))) + 9);

            float wait = (float)Conductor.Crochet * 0.001f;

            var r = new Sprite(0, 0, Popup(rating)).Scroll(0);
            r.AccY = 550;
            r.VelY = -Util.Int(140, 175); r.VelX = -Util.Int(0, 10);
            r.Smooth = !pixel;
            r.Resize(pixel ? 4.2f : 0.65f);
            r.X = Game.Width * 0.474f - r.Width / 2; r.Y = Game.Height * 0.45f - 60 - r.Height / 2;
            if (Blazin) { r.X += 480; r.Y -= 50; }
            World.Add(r);
            Tween(0.2f, Ease.Linear, p => r.Alpha = 1 - p, wait, () => r.Dead = true);

            if (combo < 10 && combo != 0) return;
            string digits = combo.ToString("000");
            for (int i = 0; i < digits.Length; i++)
            {
                var d = new Sprite(0, 0, Popup("num" + digits[i])).Scroll(0);
                d.X = Game.Width * 0.507f - 36 * (digits.Length - i) - 65; d.Y = Game.Height * 0.44f;
                if (Blazin) { d.X += 480; d.Y -= 50; }
                d.Smooth = !pixel;
                d.Resize(pixel ? 4.2f : 0.45f);
                d.AccY = Util.Int(200, 300); d.VelY = -Util.Int(140, 160); d.VelX = Util.Float(-5, 5);
                World.Add(d);
                Tween(0.2f, Ease.Linear, p => d.Alpha = 1 - p, wait * 2, () => d.Dead = true);
            }
        }

        protected override void BeatHit()
        {
            if (Options.CameraZoom && songPlaying && Cam.Zoom < 1.35f * defaultZoom && TotalBeats % bopEvery == 0)
            {
                bop += bopBy;
                Hud.Zoom += bopBy * 2;
            }
            foreach (var i in new[] { iconP1, iconP2 }) { i.SetSize((int)(i.Width + 30)); i.UpdateHitbox(); }
            PlaceIcons();
            foreach (var c in new[] { gf, dad, bf }) c.Beat(TotalBeats);
            StageBeat();
            if (Scripted && songPlaying) Tell("onBeatHit", Event("beat", (double)TotalBeats).With("step", (double)TotalSteps));
        }

        private void EndSong()
        {
            ending = true;
            if (Scripted && Tell("onSongEnd", Event())) { waiting = true; waited = 0; return; }
            waiting = false;
            Deaths = 0;
            if (usedBot) points = 0;
            tally.Missed = misses;
            tally.Notes = song.Notes.Count(n => n.Dir < 4);
            int before = Highscore.Mark(song.Id, song.Difficulty);
            climb = !usedBot && tally.Mark > 0 && Rank.Of(tally.Mark) > (before > 0 ? Rank.Of(before) : -1) ? new Climb { Id = song.Id, Difficulty = song.Difficulty, Old = before, New = tally.Mark } : null;
            newBest = Highscore.Save(song.Id, points, song.Difficulty, usedBot ? 0 : tally.Mark);
            if (StoryMode && (song.Key == "2hot" || Blazin) && (film = Film.Open(song.Key)) != null)
            {
                Hud.Visible = false;
                film.Start();
                return;
            }
            LeaveSong();
        }

        private void LeaveSong()
        {
            if (!StoryMode)
            {
                gf.PlayAnim("cheer", true, true);
                Game.SwitchTo(new ResultState(song.Name + " by " + Song.ArtistOf(song.Id, song.Difficulty), points, tally, song.Difficulty, newBest, song.Player) { Climb = climb });
                return;
            }
            Campaign.Add(tally);
            CampaignScore += points;
            Playlist.RemoveAt(0);
            if (Playlist.Count == 0)
            {
                newBest = Highscore.Save(Library.Levels[Week].Id, CampaignScore, song.Difficulty);
                Game.SwitchTo(new ResultState(Library.Levels[Week].Name, CampaignScore, Campaign, song.Difficulty, newBest, song.Player));
                return;
            }
            if (song.Key == "eggnog")
            {
                Hud.Visible = false;
                World.Clear();
                Assets.Play("Lights_Shut_off");
            }
            Game.SwitchTo(new PlayState(Song.Load(Playlist[0], song.Difficulty)));
        }

        private static bool Interrupted { get { return Keys.Interrupted && Options.AutoPause && !Keys.Locked; } }

        private void HoldCutscene(bool on)
        {
            paused = on;
            HoldScripts(on);
            Music.Pause(on);
            Platform.I.PauseSounds(on);
            if (film != null) film.Pause(on);
        }

        private void PauseCutscene()
        {
            HoldCutscene(true);
            pause = new PauseMenu(song, choice =>
            {
                if (choice == 0) { HoldCutscene(false); pause = null; return; }
                Platform.I.StopSounds();
                Music.Stop();
                if (choice == 1) Game.SwitchTo(new PlayState(song, true));
                else if (choice == 2) Game.SwitchTo(new PlayState(song));
                else { Deaths = 0; Practice = false; Music.Menu(); Game.StickTo(StoryMode ? (State)new StoryMenuState() : new FreeplayState()); }
            }, true);
        }

        private void OpenPause()
        {
            paused = true;
            if (songPlaying) audio.Pause();
            HoldScripts(true);
            pause = new PauseMenu(song, choice =>
            {
                if (choice == 2)
                {
                    Botplay = !Botplay;
                    choice = Botplay ? 1 : 0;
                }
                if (choice == 9) { Practice = true; return; }
                Music.Stop();
                if (choice == 0) { paused = false; pause = null; if (songPlaying) audio.Resume(); HoldScripts(false); }
                else if (choice == 1) Game.SwitchTo(new PlayState(song, true));
                else if (choice >= 10) Game.SwitchTo(new PlayState(Song.Load(song.Id, choice - 10), true));
                else { Deaths = 0; Practice = false; Music.Menu(); Game.StickTo(StoryMode ? (State)new StoryMenuState() : new FreeplayState()); }
            });
        }

        private void Die()
        {
            dead = true;
            if (Scripted) Tell("onGameOver", Event());
            Deaths++;
            Util.Rumble(1, 0.7f);
            audio.Dispose(); audio = null;
            over = new GameOver(bf, Cam.ScrollX, Cam.ScrollY, pixel, DeadName, stage == Tank ? jeff : 0, Cam.Zoom, gf, exploded, retry =>
            {
                Music.Stop();
                if (retry) Game.SwitchTo(new PlayState(song, true));
                else { Deaths = 0; Practice = false; Music.Menu(); Game.StickTo(StoryMode ? (State)new StoryMenuState() : new FreeplayState()); }
            });
        }

        public override void Draw()
        {
            if (dead) { over.Draw(); return; }
            if (film != null)
            {
                film.Draw();
                if (paused) pause.Draw();
                return;
            }
            float sway = shakeTime > 0 ? shake : 0, sx = Cam.ScrollX, sy = Cam.ScrollY;
            Cam.ScrollX += Util.Float(-sway, sway) * Game.Width;
            Cam.ScrollY += Util.Float(-sway, sway) * Game.Height;
            bool wet = rain != null && Platform.I.Grab();
            foreach (var s in World) s.Draw(Cam);
            if (rain != null && !wet) rain.Draw(Hud);
            DrawExtras(gameCam, Cam);
            if (wet) Platform.I.Release(Cam.ScrollX, Cam.ScrollY, Cam.Zoom, rain.Time, rain.Strength, rain.Size, rain.Color);
            Cam.ScrollX = sx; Cam.ScrollY = sy;
            DrawVeil();
            if (Hud.Visible)
            {
                foreach (var s in strums) s.Draw(Hud);
                foreach (var s in splashes) s.Draw(Hud);
                for (int i = notes.Count - 1; i >= 0; i--) if (notes[i].IsHold) notes[i].Draw(Hud);
                for (int i = notes.Count - 1; i >= 0; i--) if (!notes[i].IsHold) notes[i].Draw(Hud);
                barBack.Draw(Hud);
                float w = barBack.Width - 8, h = barBack.Height - 8, green = w * Math.Max(0, Math.Min(2, health)) / 2;
                Util.Rect(Hud, barBack.X + 4, barBack.Y + 4, w - green, h, 0xFF0000, 1);
                Util.Rect(Hud, barBack.X + 4 + w - green, barBack.Y + 4, green, h, 0x66FF33, 1);
                score.Value = "Score:" + points + "  Misses:" + misses + "  Combo:" + combo; score.ScreenCenterX();
                score.Draw(Hud);
                iconP1.Draw(Hud); iconP2.Draw(Hud);
                DrawExtras(hudCam, Hud);
            }
            if (cutCam.Cam.Visible)
            {
                DrawExtras(cutCam, cutCam.Cam);
                if (talk != null) talk.Draw(cutCam.Cam);
            }
            if (hudCam != null) { hudCam.DrawVeil(); cutCam.DrawVeil(); }
            if (dialogue != null) dialogue.Draw(Hud);
            foreach (var t in HudThings) t.Draw(Hud);
            if (white != null) white.Draw(Hud);
            if (paused) pause.Draw();
            if (Botplay) botText.Draw(new Camera());
        }
    }

    public class PauseMenu
    {
        private readonly List<Alphabet> items = new List<Alphabet>();
        private readonly Action<int> chosen;
        private readonly Camera cam = new Camera();
        private readonly Alphabet yes = new Alphabet(0, 470, "Yes"), no = new Alphabet(0, 470, "No");
        private readonly Text question = new Text(0, 190, "", 36, true) { Center = true };
        private int selected;
        private bool done, asking, sure;

        private static readonly string[] Main = { "Resume", "Restart Song", "Change Difficulty", "Enable Practice Mode", "Botplay", "Exit to Menu" };
        private static readonly string[] Cutscene = { "Resume", "Skip Cutscene", "Restart Cutscene", "Exit to Menu" };
        private static readonly string[] Levels = { "Easy", "Normal", "Hard", "Erect", "Nightmare" };
        private readonly List<int> choices = new List<int>();
        private readonly string artist, charter;
        private string[] difficulties;
        private readonly bool cutscene;
        private readonly Text[] info;
        private string[] names;
        private float shown;

        public PauseMenu(Song song, Action<int> chosen, bool cutscene = false)
        {
            this.chosen = chosen;
            this.cutscene = cutscene;
            if (!cutscene) Music.Play("assets/music/breakfast" + (song.Player.StartsWith("pico") ? "-pico" : "") + ".ogg", 0);
            artist = "Artist: " + Song.ArtistOf(song.Id, song.Difficulty);
            charter = "Charter: " + Song.CharterOf(song.Id, song.Difficulty);
            info = new[] { song.Name, artist, "Difficulty: " + Levels[song.Difficulty], PlayState.Deaths + " Blue Balls", "PRACTICE MODE" }.Select((t, i) => new Text(0, 15 + 32 * i, t, 32)).ToArray();
            for (int d = 0; d < 5; d++) if (PlayState.StoryMode ? Library.Levels[PlayState.Week].Difficulties.Contains(d) : Song.HasDifficulty(song.Id, d)) choices.Add(d);
            difficulties = choices.Select(d => Levels[d]).Concat(new[] { "Back" }).ToArray();
            question.Value = question.Wrap("THIS WILL RESTART THE RUN AND YOU WILL ALSO NOT GET A RECORD FOR COMPLETING WITH BOTPLAY, ARE YOU SURE?", 900);
            question.ScreenCenterX();
            yes.X = Game.Width / 2 - 100 - yes.Width;
            no.X = Game.Width / 2 + 100;
            Show(cutscene ? Cutscene : Entries);
        }

        private static string[] Entries { get { return PlayState.Practice ? Main.Where(m => m != "Enable Practice Mode").ToArray() : Main; } }

        private void Show(string[] list)
        {
            names = list;
            items.Clear();
            foreach (var t in list) items.Add(new Alphabet(0, 70 * items.Count + 30, t) { IsMenuItem = true });
            selected = 0;
            Move(0);
        }

        private void Choose()
        {
            if (names == difficulties)
            {
                if (selected == choices.Count) { Show(Entries); return; }
                done = true;
                chosen(10 + choices[selected]);
                return;
            }
            switch (names[selected])
            {
                case "Change Difficulty": Show(difficulties); return;
                case "Enable Practice Mode": chosen(9); Show(Entries); return;
                case "Botplay":
                    if (!PlayState.Botplay)
                    {
                        asking = true;
                        sure = false;
                        Assets.Play("scrollMenu", 0.4f);
                        return;
                    }
                    done = true; chosen(2); return;
            }
            done = true;
            chosen(selected == 0 ? 0 : selected == 1 ? 1 : names[selected] == "Restart Cutscene" ? 2 : 3);
        }

        private void Ask(float dt)
        {
            yes.Update(dt);
            no.Update(dt);
            if (Keys.Pressed(Key.Left) || Keys.Pressed(Key.Right))
            {
                sure = !sure;
                Assets.Play("scrollMenu", 0.4f);
            }
            yes.Alpha = sure ? 1 : 0.5f;
            no.Alpha = sure ? 0.5f : 1;
            if (Keys.Pressed(Key.Accept) && sure) { done = true; chosen(2); }
            else if (Keys.Pressed(Key.Accept) || Keys.Pressed(Key.Back))
            {
                asking = false;
                Assets.Play("cancelMenu");
            }
        }

        private void Move(int by)
        {
            selected = (selected + by + items.Count) % items.Count;
            for (int i = 0; i < items.Count; i++) { items[i].TargetY = i - selected; items[i].Alpha = i == selected ? 1 : 0.6f; }
        }

        public void Update(float dt)
        {
            if (!done && !cutscene && Music.Volume < 0.5f) Music.Volume += 0.01f * dt;
            shown += dt;
            foreach (var i in items) i.Update(dt);
            if (done) return;
            if (asking) { Ask(dt); return; }
            if (Keys.Pressed(Key.Up)) Move(-1);
            if (Keys.Pressed(Key.Down)) Move(1);
            if (Keys.Pressed(Key.Start)) { done = true; chosen(0); }
            else if (Keys.Pressed(Key.Accept)) Choose();
        }

        public void Draw()
        {
            Util.Rect(0, 0, Game.Width, Game.Height, 0, 0.6f);
            if (asking)
            {
                question.Draw(cam);
                yes.Draw(cam);
                no.Draw(cam);
                return;
            }
            foreach (var i in items) i.Draw(cam);
            for (int i = 0; i < info.Length; i++)
            {
                if (i == 4 && !PlayState.Practice) continue;
                info[i].Alpha = Math.Max(0, Math.Min(1, (shown - 0.1f - 0.1f * i) / 1.8f));
                if (i == 1 && shown > 15)
                {
                    float turn = shown % 15;
                    info[1].Value = (int)(shown / 15) % 2 == 1 != turn > 14.25f ? charter : artist;
                    if (turn < 0.75f) info[1].Alpha = turn / 0.75f;
                    else if (turn > 14.25f) { info[1].Value = (int)(shown / 15) % 2 == 1 ? charter : artist; info[1].Alpha = (15 - turn) / 0.75f; }
                }
                info[i].X = Game.Width - info[i].Width - 20;
                info[i].Draw(cam);
            }
        }
    }

    public class GameOver
    {
        public static readonly string[] PicoImages = { "characters/Pico_Death_Retry", "characters/NeneKnifeToss", "characters/picoExplosionDeath/spritemap1" };
        public const string XmasKnife = "characters/neneChristmas/neneChristmasKnife";
        private Sprite retryText, knife, blast;
        private bool exploded;
        private float shownFor;

        private void MakePico(Character gf, float scrollX, float scrollY, bool exploded)
        {
            this.exploded = exploded;
            retryText = new Sprite(bf.X + 416, bf.Y + 42) { Visible = false };
            retryText.SetAtlas(Assets.Sparrow("characters/Pico_Death_Retry"));
            retryText.AddByPrefix("idle", "Retry Text Loop0", 24).AddByPrefix("confirm", "Retry Text Confirm0", 24, false).Play("idle");
            if (exploded)
            {
                blast = new Sprite(bf.X - 640, bf.Y - 340);
                blast.SetPuppet(Puppet.Load("characters/picoExplosionDeath"));
                blast.AddLabel("intro", "intro", 24, false); blast.AddLabel("loop", "Loop Start", 24, true); blast.AddLabel("confirm", "Confirm", 24, false);
                blast.Play("intro");
                bf.Visible = false;
                return;
            }
            bool xmas = bf.Name == "pico-christmas";
            if (!gf.Name.StartsWith("nene")) return;
            knife = new Sprite(gf.X - scrollX + (xmas ? 0 : 120), gf.Y - scrollY - (xmas ? 0 : 200));
            knife.SetAtlas(Assets.Sparrow(xmas ? XmasKnife : "characters/NeneKnifeToss"));
            knife.AddByPrefix("throw", xmas ? "knife toss xmas0" : "knife toss0", 24, false).Play("throw");
        }

        private void UpdatePico(float dt)
        {
            shownFor += dt;
            foreach (var s in new[] { knife, blast, retryText }) if (s != null) s.Update(dt);
            if (knife != null && knife.AnimFinished) knife.Visible = false;
            if (retryText != null && !exploded && !retryText.Visible && bf.AnimName == "deathLoop")
            {
                retryText.Visible = true;
                retryText.X = bf.X + 195;
                retryText.Y = bf.Y - 70;
            }
            if (blast != null && blast.AnimName == "intro" && blast.AnimFinished) blast.Play("loop");
        }

        private void ConfirmPico()
        {
            if (blast != null) blast.Play("confirm", true);
            if (retryText == null || exploded) return;
            retryText.Play("confirm", true);
            retryText.X -= 250;
            retryText.Y -= 200;
            retryText.Visible = true;
        }

        private readonly Boyfriend bf;
        private readonly Camera cam = new Camera();
        private readonly Action<bool> done;
        private readonly string suffix;
        private bool music, ending, left;
        private float endTime;

        private static readonly float[] JeffSeconds =
        {
            5.29f, 5.20f, 5.00f, 5.99f, 3.79f, 4.13f, 4.37f, 4.16f, 3.59f, 3.86f, 5.52f, 3.34f, 8.43f,
            4.73f, 4.91f, 2.00f, 4.46f, 7.51f, 5.17f, 5.74f, 3.09f, 4.59f, 3.95f, 4.30f, 8.03f
        };
        private readonly int jeff;
        private float jeffLeft;

        public static int PickJeff()
        {
            int n;
            do n = Util.Int(1, 25); while (!Options.Naughty && new[] { 1, 3, 8, 13, 17, 21 }.Contains(n));
            return n;
        }
        public static string JeffLine(int n) { return "week7/jeffGameover/jeffGameover-" + n; }

        public GameOver(Character from, float scrollX, float scrollY, bool pixel, string sheet, int jeff, float zoom, Character gf, bool exploded, Action<bool> done)
        {
            this.jeff = jeff;
            this.done = done;
            bool pico = sheet.StartsWith("pico");
            suffix = pixel ? "-pixel" : pico ? "-pico" : "";
            cam.Zoom = zoom;
            bf = new Boyfriend(sheet, from.Grade) { X = from.X - scrollX, Y = from.Y - scrollY };
            bf.CopyPlace(from);
            if (pico && sheet != "pico-blazin") MakePico(gf, scrollX, scrollY, exploded);
            Assets.Play("fnf_loss_sfx" + suffix + (exploded ? "-explode" : sheet == "pico-blazin" ? "-gutpunch" : ""));
            Conductor.ChangeBpm(100);
            bf.PlayAnim("firstDeath", true, true);
        }

        public void Update(float dt)
        {
            if (bf.AnimName == "firstDeath" && bf.CurFrame >= 12 && !cam.Following) cam.Follow(bf.X + bf.FrameW / 2f + bf.Data.DeathCamera[0], bf.Y + bf.FrameH / 2f + bf.Data.DeathCamera[1], 0.01f);
            UpdatePico(dt);
            bool quiet = exploded ? shownFor > 3 : bf.AnimName == "deathLoop" || (bf.AnimName == "firstDeath" && bf.AnimFinished);
            if (quiet && !music)
            {
                music = true;
                if (!ending) Music.Play("assets/music/gameOver" + suffix + ".ogg", jeff > 0 ? 0.2f : 1);
                if (jeff > 0) { Assets.Play(JeffLine(jeff)); jeffLeft = JeffSeconds[jeff - 1]; }
            }
            if (jeffLeft > 0 && (jeffLeft -= dt) <= 0 && !ending) Music.Fade(4, 0.2f, 1);
            bf.Update(dt);
            cam.Update(dt);
            if (ending)
            {
                endTime += dt;
                if (endTime > 2.7f && !left) { left = true; done(true); }
            }
            else if (Keys.Pressed(Key.Accept) || Keys.Pressed(Key.Start))
            {
                ending = true;
                if (retryText != null && !exploded && bf.AnimName == "firstDeath") { bf.PlayAnim("deathLoop", true); UpdatePico(0); }
                bf.PlayAnim("deathConfirm", true, true);
                ConfirmPico();
                Music.Stop();
                Assets.Play("assets/music/gameOverEnd" + suffix + ".ogg");
            }
            else if (Keys.Pressed(Key.Back) && !left) { left = true; done(false); }
        }

        public void Draw()
        {
            bf.Draw(cam);
            foreach (var s in new[] { knife, blast, retryText }) if (s != null) s.Draw(cam);
            if (endTime > 0.7f) Util.Rect(0, 0, Game.Width, Game.Height, 0, Math.Min(1, (endTime - 0.7f) / 2));
        }
    }
}

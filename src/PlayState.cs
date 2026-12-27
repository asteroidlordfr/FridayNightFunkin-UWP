using System;
using System.Collections.Generic;
using System.Linq;

namespace FNF
{
    public class Note : Sprite
    {
        public const float SwagWidth = 160 * 0.7f;
        private static readonly string[] Colors = { "purple", "blue", "green", "red" };
        private static readonly string[] Ends = { "pruple end hold", "blue hold end", "green hold end", "red hold end" };

        public readonly double Time;
        public readonly int Dir;
        public readonly bool IsHold, MustPress, Alt;
        private readonly double late;
        public bool CanBeHit, TooLate, WasGoodHit;
        public int Piece;

        public Note(double time, int dir, bool mustPress, Note previous, bool hold, bool pixel, double speed, bool alt = false)
        {
            late = Math.Max(Conductor.Late, Math.Min(Conductor.LateSlow, 110 / (0.45 * speed)));
            Time = time; Dir = dir; IsHold = hold; MustPress = mustPress; Alt = alt;
            X = 50; Y = -2000; ScrollX = ScrollY = 0;
            if (pixel)
            {
                SetAtlas(hold ? Assets.Grid("weeb/pixelUI/arrowEnds", 7, 6) : Assets.Grid("weeb/pixelUI/arrows-pixels", 17, 17));
                if (hold) { AddFrames("end", new[] { 4 + dir }); AddFrames("hold", new[] { dir }); }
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
                if (Time < now - late) TooLate = true;
            }
            else if (Time <= now) WasGoodHit = true;
            if (TooLate && Alpha > 0.3f) Alpha = 0.3f;
        }
    }

    public class HealthIcon : Sprite
    {
        public static readonly Dictionary<string, string> Extra = new Dictionary<string, string>();
        public static string Image(string who) { return Extra.ContainsKey(who) ? Extra[who] : "icons/icon-" + (who == "bf-pixel" ? who : who.Split('-')[0]); }

        public HealthIcon(string who, bool isPlayer)
        {
            SetAtlas(Assets.Grid(Image(who), 150, 150));
            AddFrames("icon", new[] { 0, 1 }, 0, false);
            Play("icon");
            FlipX = isPlayer;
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
        private readonly bool pixel;
        private ISong audio;

        protected Character dad, gf;
        protected Boyfriend bf;
        private readonly List<Note> unspawned = new List<Note>(), notes = new List<Note>();
        private readonly List<Sprite> strums = new List<Sprite>(), playerStrums = new List<Sprite>();
        private Sprite barBack, iconP1, iconP2;
        private Text score;

        protected float health = 1, defaultZoom = 1.05f;
        private int combo, misses, points, gfSpeed = 1;
        protected bool zooming;
        private bool started, songPlaying, ending, camOnPlayer, camSet;
        private double position = -5000;
        protected bool paused;
        private bool dead, usedBot;
        private Text botText;
        private readonly int jeff = GameOver.PickJeff();
        private PauseMenu pause;
        private GameOver over;

        public PlayState(Song song, bool skipIntro = false)
        {
            this.skipIntro = skipIntro;
            this.song = song;
            stage = StageOf(song.Key);
            pixel = stage.StartsWith("school");
        }

        public static PlayState Make(Song song, bool skipIntro) { return song.Mod == null ? new PlayState(song, skipIntro) : song.Mod.Play(song, skipIntro); }

        public static string StageOf(string key)
        {
            switch (key)
            {
                case "spookeez": case "south": case "monster": return "spooky";
                case "pico": case "philly": case "blammed": return "philly";
                case "satin-panties": case "high": case "milf": return "limo";
                case "cocoa": case "eggnog": return "mall";
                case "winter-horrorland": return "mallEvil";
                case "ugh": case "guns": case "stress": return "tank";
                case "senpai": case "roses": return "school";
                case "thorns": return "schoolEvil";
                default: return "stage";
            }
        }

        private string DeadName { get { return pixel ? "bf-pixel-dead" : song.Key == "stress" ? "bf-holding-gf-dead" : "bf"; } }

        protected virtual string GfName
        {
            get
            {
                switch (stage)
                {
                    case "tank": return song.Key == "stress" ? "pico-speaker" : "gf-tankmen";
                    case "limo": return "gf-car";
                    case "mall": case "mallEvil": return "gf-christmas";
                    case "school": case "schoolEvil": return "gf-pixel";
                    default: return "gf";
                }
            }
        }

        public override IEnumerable<string> Images
        {
            get
            {
                var l = new List<string> { HealthIcon.Image(song.Player1), HealthIcon.Image(song.Player2), "healthBar", "alphabet", "noteSplashes" };
                string p = pixel ? "weeb/pixelUI/" : "", s = pixel ? "-pixel" : "";
                foreach (var n in new[] { "sick", "good", "bad", "shit", "combo", "ready", "set", pixel ? "date" : "go" }) l.Add(p + n + s);
                for (int i = 0; i < 10; i++) l.Add(p + "num" + i + s);
                if (pixel) l.AddRange(new[] { "weeb/pixelUI/arrows-pixels", "weeb/pixelUI/arrowEnds" }); else l.Add("NOTE_assets");
                foreach (var c in new[] { GfName, song.Player1, song.Player2, DeadName }) l.Add(Character.Sheets[c]);
                l.AddRange(StageImages());
                if (HasDialogue) l.AddRange(DialogueBox.Images(song.Key));
                return l;
            }
        }

        public override void LoadInBackground()
        {
            audio = Platform.I.OpenSong(song.Audio + "_Inst.ogg", song.NeedsVoices ? song.Audio + "_Voices.ogg" : null);
            if (HasFilm) film = Film.Open(song.Key);
            if (stage == "tank") Assets.Load(GameOver.JeffLine(jeff));
        }

        public override void Closed() { if (audio != null) { audio.Dispose(); audio = null; } if (film != null) { film.Dispose(); film = null; } }

        protected override double SongTime { get { return position; } }

        public override void Create()
        {
            Conductor.ChangeBpm(song.Bpm);
            BuildStage();
            Cam.Zoom = defaultZoom;

            gf = new Character(400, 130, GfName);
            gf.Scroll(0.95f);
            dad = new Character(100, 100, song.Player2);
            float camX = dad.GraphicMidX, camY = dad.GraphicMidY;
            switch (song.Player2)
            {
                case "gf": dad.X = gf.X; dad.Y = gf.Y; gf.Visible = false; if (StoryMode) { camX += 600; ZoomTo(1.3f); } break;
                case "spooky": dad.Y += 200; break;
                case "monster": dad.Y += 100; break;
                case "tankman": dad.Y += 180; break;
                case "monster-christmas": dad.Y += 130; break;
                case "dad": camX += 400; break;
                case "pico": camX += 600; dad.Y += 300; break;
                case "parents-christmas": dad.X -= 500; break;
                case "senpai": case "senpai-angry": dad.X += 150; dad.Y += 360; camX = dad.GraphicMidX + 300; camY = dad.GraphicMidY; break;
                case "spirit": dad.X -= 150; dad.Y += 100; camX = dad.GraphicMidX + 300; camY = dad.GraphicMidY; break;
            }
            bf = new Boyfriend(770, 450, song.Player1);
            switch (stage)
            {
                case "limo": bf.Y -= 220; bf.X += 260; break;
                case "tank":
                    gf.X -= 30; gf.Y += 10; bf.X += 40; dad.X -= 80; dad.Y += 60;
                    if (song.Key == "stress") { gf.X -= 50; gf.Y -= 200; } else { gf.X -= 170; gf.Y -= 75; }
                    break;
                case "mall": bf.X += 200; break;
                case "mallEvil": bf.X += 320; dad.Y -= 80; break;
                case "school": case "schoolEvil": bf.X += 200; bf.Y += 220; gf.X += 180; gf.Y += 300; break;
            }
            if (stage == "limo") { ResetCar(); World.Add(car); }
            World.Add(gf);
            if (stage == "limo") World.Add(limo);
            if (stage == "schoolEvil") World.Add(new Trail(dad));
            World.Add(dad); World.Add(bf);
            World.AddRange(foreground);

            MakeNotes();
            Cam.Follow(camX, camY, 0.04f);
            Cam.FocusOn(camX, camY);

            barBack = new Sprite(0, Game.Height * (Options.Downscroll ? 0.1f : 0.9f), "healthBar").Scroll(0);
            barBack.ScreenCenterX();
            score = new Text(barBack.X + barBack.Width - 190, barBack.Y + 30, "", 16, true);
            botText = new Text(12, Options.Downscroll ? 12 : Game.Height - 58, "BOTPLAY", 44, true);
            iconP1 = new HealthIcon(song.Player1, true).Scroll(0);
            iconP2 = new HealthIcon(song.Player2, false).Scroll(0);
            iconP1.Y = iconP2.Y = barBack.Y + 4 - 75;

            Intro();
        }

        private void MakeNotes()
        {
            Note previous = null;
            foreach (var section in song.Sections)
                foreach (var n in section.Notes)
                {
                    int dir = (int)(n[1] % 4);
                    bool must = n[1] > 3 ? !section.MustHit : section.MustHit;
                    previous = new Note(n[0], dir, must, previous, false, pixel, song.Speed, n[3] > 0);
                    unspawned.Add(previous);
                    int pieces = (int)Math.Floor(n[2] / Conductor.StepCrochet);
                    for (int i = 0; i < pieces; i++)
                    {
                        previous = new Note(n[0] + Conductor.StepCrochet * (i + 1), dir, must, previous, true, pixel, song.Speed, n[3] > 0) { Piece = i };
                        unspawned.Add(previous);
                    }
                }
            var sorted = unspawned.OrderBy(n => n.Time).ToList();
            unspawned.Clear();
            unspawned.AddRange(sorted);
        }

        protected void StartCountdown()
        {
            for (int player = 0; player < 2; player++)
                for (int i = 0; i < 4; i++) MakeStrum(player, i);
            started = true;
            position = -Conductor.Crochet * 5;
            int count = 0;
            After((float)(Conductor.Crochet / 1000), () =>
            {
                dad.Dance(); gf.Dance(); bf.PlayAnim("idle");
                string alt = pixel ? "-pixel" : "", folder = pixel ? "weeb/pixelUI/" : "";
                switch (count++)
                {
                    case 0: Assets.Play("intro3" + alt, 0.6f); break;
                    case 1: CountPicture(folder + "ready" + alt); Assets.Play("intro2" + alt, 0.6f); break;
                    case 2: CountPicture(folder + "set" + alt); Assets.Play("intro1" + alt, 0.6f); break;
                    case 3: CountPicture(folder + (pixel ? "date" : "go") + alt); Assets.Play("introGo" + alt, 0.6f); break;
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
            s.Alpha = 0;
            s.Play("static");
            Tween(1, Ease.CircOut, p => { s.Y = 40 + 10 * p; s.Alpha = p; }, 0.5f + 0.2f * i);
            s.Y = 40;
            s.UpsideDown = Options.Downscroll;
            strums.Add(s);
            if (player == 1) playerStrums.Add(s);
        }

        private void ZoomTo(float zoom)
        {
            float from = Cam.Zoom;
            Tween((float)(Conductor.StepCrochet * 4 / 1000), Ease.ElasticInOut, p => Cam.Zoom = from + (zoom - from) * p);
        }

        private Section SectionNow
        {
            get
            {
                int i = (int)Math.Floor(CurStep / 16.0);
                return i >= 0 && i < song.Sections.Count ? song.Sections[i] : null;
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
                if (position >= 0 && !ending) { songPlaying = true; position = 0; Music.Stop(); audio.Play(0); }
            }
            else if (songPlaying) position = audio.Update();

            UpdateStage(dt);
            base.Update(dt);
            if (dialogue != null) dialogue.Update(dt);
            foreach (var s in strums) s.Update(dt);
            foreach (var n in notes) n.Update(dt);
            foreach (var s in splashes) s.Update(dt);
            splashes.RemoveAll(s => s.Dead);

            if ((Keys.Pressed(Key.Start) || Interrupted) && started && !ending) { OpenPause(); return; }

            UpdateIcons(dt);
            UpdateCamera(dt);

            if (song.Name == "Fresh")
            {
                if (TotalBeats == 16) { zooming = true; gfSpeed = 2; }
                else if (TotalBeats == 48 || TotalBeats == 112) gfSpeed = 1;
                else if (TotalBeats == 80) gfSpeed = 2;
            }
            if (song.Name == "Bopeebo" && TotalBeats >= 128 && TotalBeats <= 130) audio.VoiceVolume = 0;
            else if (SectionNow != null && !SectionNow.MustHit) audio.VoiceVolume = 1;

            if (health <= 0) { Die(); return; }

            while (unspawned.Count > 0 && unspawned[0].Time - position < 1500) { notes.Add(unspawned[0]); unspawned.RemoveAt(0); }
            MoveNotes();
            if (started) HandleKeys();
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
            var section = SectionNow;
            if (section != null)
            {
                bool changed = !camSet || camOnPlayer != section.MustHit;
                camSet = true; camOnPlayer = section.MustHit;
                if (!section.MustHit)
                {
                    Cam.TargetX = dad.MidX + 150; Cam.TargetY = dad.MidY - 100;
                    if (dad.Name == "mom") Cam.TargetY = dad.MidY;
                    if (dad.Name.StartsWith("senpai")) { Cam.TargetY = dad.MidY - 430; Cam.TargetX = dad.MidX - 100; }
                    if (changed && song.Key == "tutorial") ZoomTo(1.3f);
                }
                else
                {
                    Cam.TargetX = bf.MidX - 100; Cam.TargetY = bf.MidY - 100;
                    if (stage == "limo") Cam.TargetX = bf.MidX - 300;
                    if (stage == "mall") Cam.TargetY = bf.MidY - 200;
                    if (pixel) { Cam.TargetX = bf.MidX - 200; Cam.TargetY = bf.MidY - 200; }
                    if (changed && song.Key == "tutorial") ZoomTo(1);
                }
            }
            if (zooming)
            {
                float k = Util.PerFrame(0.05f, dt);
                Cam.Zoom = Util.Lerp(Cam.Zoom, defaultZoom, k);
                Hud.Zoom = Util.Lerp(Hud.Zoom, 1, k);
            }
        }

        private void MoveNotes()
        {
            double speed = 0.45 * Math.Round(song.Speed, 2);
            foreach (var n in notes)
            {
                if (n.Dead) continue;
                if (!n.MustPress && n.WasGoodHit)
                {
                    if (song.Name != "Tutorial") zooming = true;
                    var s = SectionNow;
                    string anim = "sing" + Dirs[n.Dir] + (n.Alt || (s != null && s.AltAnim) ? "-alt" : "");
                    dad.PlayAnim(dad.HasAnim(anim) ? anim : "sing" + Dirs[n.Dir], true);
                    dad.HoldTimer = 0;
                    audio.VoiceVolume = 1;
                    n.Dead = true;
                    continue;
                }
                n.Y = (float)(50 - (position - n.Time) * speed);
                if (n.Y < -n.Height && n.TooLate)
                {
                    if (!n.WasGoodHit)
                    {
                        health -= 0.0475f;
                        audio.VoiceVolume = 0;
                        if (!n.IsHold) { combo = 0; misses++; Util.Rumble(0.5f, 0.15f); }
                        if (!n.IsHold && !bf.Stunned) { bf.PlayAnim("sing" + Dirs[n.Dir] + "miss", true); bf.HoldTimer = 0; }
                    }
                    n.Dead = true;
                }
            }
        }

        private void PlayBot(bool[] held)
        {
            usedBot = true;
            foreach (var n in notes)
                if (!n.Dead && n.MustPress && n.Time <= position) Hit(n);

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
                    var lane = notes.Where(n => !n.Dead && n.Dir == dir && n.MustPress && n.CanBeHit && !n.TooLate).OrderBy(n => n.Time).ToList();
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

            if (bf.HoldTimer > Conductor.StepCrochet * 4 * 0.001 && !anyHeld && bf.AnimName.StartsWith("sing") && !bf.AnimName.EndsWith("miss"))
                bf.PlayAnim("idle");

            foreach (var s in playerStrums)
            {
                if (pressed[s.Id] && s.AnimName != "confirm") s.Play("pressed");
                if (!held[s.Id] && s.AnimName != "static") s.Play("static");
                s.CenterOffsets();
                if (s.AnimName == "confirm" && !pixel) { s.OffsetX -= 13; s.OffsetY -= 13; }
            }
        }

        private void Miss(int dir)
        {
            if (bf.Stunned) return;
            health -= 0.04f;
            if (combo > 5) gf.PlayAnim("sad");
            misses++; combo = 0;
            points -= 10;
            Util.Rumble(0.5f, 0.15f);
            Assets.Play("missnote" + Util.Int(1, 3), Util.Float(0.1f, 0.2f));
            bf.Stunned = true;
            After(5 / 60f, () => bf.Stunned = false);
            bf.PlayAnim("sing" + Dirs[dir] + "miss", true);
        }

        private void Hit(Note n)
        {
            if (n.WasGoodHit) return;
            if (!n.IsHold)
            {
                PopUp(n);
                combo++;
                if (!Botplay) Util.Rumble(0.2f, 0.06f);
            }
            else if (!Botplay) Util.Rumble(Math.Min(0.8f, 0.15f + 0.12f * n.Piece), (float)Conductor.StepCrochet / 1000 + 0.05f);
            health += 0.023f;
            bf.PlayAnim("sing" + Dirs[n.Dir], true);
            bf.HoldTimer = 0;
            foreach (var s in playerStrums) if (s.Id == n.Dir) s.Play("confirm", true);
            n.WasGoodHit = true;
            audio.VoiceVolume = 1;
            n.Dead = true;
        }

        private void PopUp(Note note)
        {
            double diff = Math.Abs(note.Time - (position - Conductor.InputDelay));
            string rating = "sick"; int worth = 350;
            if (diff > Conductor.Bad) { rating = "shit"; worth = 50; }
            else if (diff > Conductor.Good) { rating = "bad"; worth = 100; }
            else if (diff > Conductor.Sick) { rating = "good"; worth = 200; }
            if (Options.Splashes && rating == "sick") splashes.Add(new NoteSplash(note));
            points += worth;

            string folder = pixel ? "weeb/pixelUI/" : "", end = pixel ? "-pixel" : "";
            float left = Game.Width * 0.55f, wait = (float)Conductor.Crochet * 0.001f;

            var r = new Sprite(0, 0, folder + rating + end);
            r.ScreenCenter();
            r.X = left - 40; r.Y -= 60; r.AccY = 550;
            r.VelY = -Util.Int(140, 175); r.VelX = -Util.Int(0, 10);
            r.Smooth = !pixel;
            r.Resize(pixel ? 6 * 0.7f : 0.7f);
            World.Add(r);
            Tween(0.2f, Ease.Linear, p => r.Alpha = 1 - p, wait, () => r.Dead = true);

            if (combo < 10 && combo != 0) return;
            var digits = new[] { combo / 100 % 10, combo / 10 % 10, combo % 10 };
            for (int i = 0; i < 3; i++)
            {
                var d = new Sprite(0, 0, folder + "num" + digits[i] + end);
                d.ScreenCenter();
                d.X = left + 43 * i - 90; d.Y += 80;
                d.Smooth = !pixel;
                d.Resize(pixel ? 6 : 0.5f);
                d.AccY = Util.Int(200, 300); d.VelY = -Util.Int(140, 160); d.VelX = Util.Float(-5, 5);
                World.Add(d);
                Tween(0.2f, Ease.Linear, p => d.Alpha = 1 - p, wait * 2, () => d.Dead = true);
            }
        }

        protected override void BeatHit()
        {
            var s = SectionNow;
            if (s != null)
            {
                Conductor.ChangeBpm(s.ChangeBpm ? s.Bpm : song.Bpm);
            }
            bool milf = song.Key == "milf" && CurBeat >= 168 && CurBeat <= 200;
            if (Options.CameraZoom && zooming && Cam.Zoom < 1.35f)
            {
                if (milf) { Cam.Zoom += 0.015f; Hud.Zoom += 0.03f; }
                if (TotalBeats % 4 == 0) { Cam.Zoom += 0.015f; Hud.Zoom += 0.03f; }
            }
            foreach (var i in new[] { iconP1, iconP2 }) { i.SetSize((int)(i.Width + 30)); i.UpdateHitbox(); }
            PlaceIcons();
            if (TotalBeats % gfSpeed == 0) gf.Dance();
            if (TotalBeats % 2 == 0 && !bf.AnimName.StartsWith("sing")) bf.PlayAnim("idle");
            if ((TotalBeats % 2 == 0 || dad.Name == "spooky") && !dad.AnimName.StartsWith("sing")) dad.Dance();
            if (TotalBeats % 8 == 7 && song.Name == "Bopeebo") bf.PlayAnim("hey", true);
            if (TotalBeats % 16 == 15 && song.Name == "Tutorial" && dad.Name == "gf" && TotalBeats > 16 && TotalBeats < 48)
            {
                bf.PlayAnim("hey", true);
                dad.PlayAnim("cheer", true);
            }
            StageBeat();
        }

        private void EndSong()
        {
            ending = true;
            Deaths = 0;
            if (usedBot) points = 0;
            Highscore.Save(song.Name, points, song.Difficulty);
            if (!StoryMode) { Music.Menu(0); Game.SwitchTo(new FreeplayState(song.Mod)); return; }
            CampaignScore += points;
            Playlist.RemoveAt(0);
            if (Playlist.Count == 0)
            {
                Highscore.Save("week" + Week, CampaignScore, song.Difficulty);
                Music.Menu();
                Game.SwitchTo(new StoryMenuState());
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
                if (choice == 1) Game.SwitchTo(Make(song, true));
                else { Deaths = 0; Music.Menu(); Game.SwitchTo(StoryMode ? (State)new StoryMenuState() : new FreeplayState(song.Mod)); }
            }, true);
        }

        private void OpenPause()
        {
            paused = true;
            if (songPlaying) audio.Pause();
            pause = new PauseMenu(song, choice =>
            {
                if (choice == 2)
                {
                    Botplay = !Botplay;
                    choice = Botplay ? 1 : 0;
                }
                Music.Stop();
                if (choice == 0) { paused = false; pause = null; if (songPlaying) audio.Resume(); }
                else if (choice == 1) Game.SwitchTo(Make(song, true));
                else if (choice >= 4) Game.SwitchTo(Make(Song.Load(song.Key, choice - 4, song.Mod), true));
                else { Deaths = 0; Music.Menu(); Game.SwitchTo(StoryMode ? (State)new StoryMenuState() : new FreeplayState(song.Mod)); }
            });
        }

        private void Die()
        {
            dead = true;
            Deaths++;
            Util.Rumble(1, 0.7f);
            audio.Dispose(); audio = null;
            over = new GameOver(bf.X - Cam.ScrollX, bf.Y - Cam.ScrollY, pixel, DeadName, stage == "tank" ? jeff : 0, Cam.Zoom, retry =>
            {
                Music.Stop();
                if (retry) Game.SwitchTo(Make(song, true));
                else { Deaths = 0; Music.Menu(); Game.SwitchTo(StoryMode ? (State)new StoryMenuState() : new FreeplayState(song.Mod)); }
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
            foreach (var s in World) s.Draw(Cam);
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
            }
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

        private static readonly string[] Main = { "Resume", "Restart Song", "Change Difficulty", "Botplay", "Exit to menu" };
        private static readonly string[] Cutscene = { "Resume", "Skip Cutscene", "Exit to menu" };
        private static readonly string[] Difficulties = { "Easy", "Normal", "Hard", "Back" };
        private readonly bool cutscene;
        private readonly Text[] info;
        private string[] names;
        private float shown;

        public PauseMenu(Song song, Action<int> chosen, bool cutscene = false)
        {
            this.chosen = chosen;
            this.cutscene = cutscene;
            if (!cutscene) Music.Play("assets/music/breakfast.ogg", 0);
            info = new[] { song.Name, new[] { "EASY", "NORMAL", "HARD" }[song.Difficulty], "Blue balled: " + PlayState.Deaths }
                .Select((t, i) => new Text(0, 20 + 32 * i, t, 32)).ToArray();
            foreach (var t in info) t.X = Game.Width - t.Width - 20;
            question.Value = question.Wrap("THIS WILL RESTART THE RUN AND YOU WILL ALSO NOT GET A RECORD FOR COMPLETING WITH BOTPLAY, ARE YOU SURE?", 900);
            question.ScreenCenterX();
            yes.X = Game.Width / 2 - 100 - yes.Width;
            no.X = Game.Width / 2 + 100;
            Show(cutscene ? Cutscene : Main);
        }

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
            if (names == Difficulties)
            {
                if (selected == 3) { Show(Main); return; }
                done = true;
                chosen(4 + selected);
                return;
            }
            switch (names[selected])
            {
                case "Change Difficulty": Show(Difficulties); return;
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
            chosen(selected == 0 ? 0 : selected == 1 ? 1 : 3);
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
                info[i].Alpha = Math.Max(0, Math.Min(1, (shown - 0.3f - 0.2f * i) / 0.4f));
                info[i].Draw(cam);
            }
        }
    }

    public class GameOver
    {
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

        public GameOver(float x, float y, bool pixel, string sheet, int jeff, float zoom, Action<bool> done)
        {
            this.jeff = jeff;
            this.done = done;
            suffix = pixel ? "-pixel" : "";
            cam.Zoom = zoom;
            bf = new Boyfriend(x, y, sheet);
            Assets.Play("fnf_loss_sfx" + suffix);
            Conductor.ChangeBpm(100);
            bf.PlayAnim("firstDeath");
        }

        public void Update(float dt)
        {
            if (bf.AnimName == "firstDeath" && bf.CurFrame >= 12 && !cam.Following) cam.Follow(bf.GraphicMidX, bf.GraphicMidY, 0.01f);
            if (bf.AnimName == "firstDeath" && bf.AnimFinished && !music) 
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
                bf.PlayAnim("deathConfirm", true);
                Music.Stop();
                Assets.Play("assets/music/gameOverEnd" + suffix + ".ogg");
            }
            else if (Keys.Pressed(Key.Back) && !left) { left = true; done(false); }
        }

        public void Draw()
        {
            bf.Draw(cam);
            if (endTime > 0.7f) Util.Rect(0, 0, Game.Width, Game.Height, 0, Math.Min(1, (endTime - 0.7f) / 2));
        }
    }
}

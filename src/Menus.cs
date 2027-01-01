using System;
using System.Collections.Generic;
using System.Linq;

namespace FNF
{
    public class TitleState : State
    {
        private static bool seenIntro;
        private readonly List<Alphabet> words = new List<Alphabet>();
        private Sprite logo, gf, enter, newgrounds;
        private string[] wacky;
        private bool intro = true, leaving, right;
        private float waited;
        private readonly HashSet<Key> secret = new HashSet<Key>();

        public override IEnumerable<string> Images { get { return new[] { "logoBumpin", "gfDanceTitle", "titleEnter", "newgrounds_logo", "alphabet" }; } }

        public override void Create()
        {
            if (!Music.Active) { Music.Menu(0); Music.Fade(4, 0, 0.7f); }
            Conductor.ChangeBpm(102);
            var lines = Assets.Lines("assets/data/introText.txt").Where(l => l.Contains("--")).ToList();
            wacky = lines[Util.Rng.Next(lines.Count)].Split(new[] { "--" }, StringSplitOptions.None);

            logo = new Sprite(-150, -100);
            logo.SetAtlas(Assets.Sparrow("logoBumpin"));
            logo.AddByPrefix("bump", "logo bumpin", 24).Play("bump");
            gf = new Sprite(Game.Width * 0.4f, Game.Height * 0.07f);
            gf.SetAtlas(Assets.Sparrow("gfDanceTitle"));
            gf.AddByIndices("danceLeft", "gfDance", new[] { 30 }.Concat(Util.Range(0, 15)).ToArray());
            gf.AddByIndices("danceRight", "gfDance", Util.Range(15, 15));
            enter = new Sprite(100, Game.Height * 0.8f);
            enter.SetAtlas(Assets.Sparrow("titleEnter"));
            enter.AddByPrefix("idle", "Press Enter to Begin", 24).AddByPrefix("press", "ENTER PRESSED", 24).Play("idle");
            World.Add(gf); World.Add(logo); World.Add(enter);

            newgrounds = new Sprite(0, Game.Height * 0.52f, "newgrounds_logo").Resize(0.8f);
            newgrounds.ScreenCenterX();
            newgrounds.Visible = false;
            if (seenIntro) SkipIntro();
            seenIntro = true;
        }

        private void Say(params string[] lines)
        {
            foreach (var l in lines)
            {
                var a = new Alphabet(0, words.Count * 60 + 200, l);
                a.ScreenCenterX();
                words.Add(a);
            }
        }

        private void SkipIntro()
        {
            if (!intro) return;
            intro = false;
            Flash(0xFFFFFF, 4);
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            foreach (var w in words) w.Update(dt);
            waited += dt;
            foreach (var k in new[] { Key.PageLeft, Key.PageRight, Key.Switch, Key.Favorite }) if (Keys.Pressed(k)) secret.Add(k);
            if (!intro && !leaving && (waited > 90 || secret.Count == 4) && VideoState.Exists("toyCommercial")) { leaving = true; Game.SwitchTo(new VideoState("toyCommercial", () => new TitleState())); return; }
            if (!Keys.Pressed(Key.Start) && !Keys.Pressed(Key.Accept)) return;
            if (intro) SkipIntro();
            else if (!leaving)
            {
                leaving = true;
                enter.Play("press");
                Platform.I.Vibrate(1, 0.5f);
                Flash(0xFFFFFF, 1);
                Assets.Play("confirmMenu", 0.7f);
                After(2, () => Game.SwitchTo(new MainMenuState()));
            }
        }

        protected override void BeatHit()
        {
            logo.Play("bump", true);
            right = !right;
            gf.Play(right ? "danceRight" : "danceLeft");
            switch (CurBeat)
            {
                case 1: Say("ninjamuffin99", "phantomArcade", "kawaisprite", "evilsk8er"); break;
                case 3: Say("present"); break;
                case 4: words.Clear(); break;
                case 5: Say("In association", "with"); break;
                case 7: Say("newgrounds"); newgrounds.Visible = true; break;
                case 8: words.Clear(); newgrounds.Visible = false; break;
                case 9: Say(wacky[0]); break;
                case 11: Say(wacky[1]); break;
                case 12: words.Clear(); break;
                case 13: Say("Friday"); break;
                case 14: Say("Night"); break;
                case 15: Say("Funkin"); break;
                case 16: SkipIntro(); break;
            }
        }

        public override void Draw()
        {
            if (!intro) { base.Draw(); return; }
            foreach (var w in words) w.Draw(Hud);
            newgrounds.Draw(Hud);
        }
    }

    public class MainMenuState : State
    {
        private static readonly string[] Buttons = new[] { "story mode", "freeplay", "mods", "options", "credits", "github" };
        private static int selected;
        private static float scroll;
        private readonly List<Sprite> items = new List<Sprite>();
        private Sprite magenta;
        private bool chosen;
        private float flicker;

        public override IEnumerable<string> Images { get { return new[] { "menuBG", "menuDesat", "mainmenu/storymode", "mainmenu/freeplay", "mainmenu/options", "mainmenu/credits", "alphabet" }; } }

        public override void Create()
        {
            if (!Music.Active) Music.Menu();
            Conductor.ChangeBpm(102);
            foreach (var name in new[] { "menuBG", "menuDesat" })
            {
                var bg = new Sprite(0, 0, name).Scroll(0, 0.17f).Resize(1.2f);
                bg.ScreenCenter();
                World.Add(bg);
                magenta = bg;
            }
            magenta.Visible = false;
            magenta.Tint(0xfd719b);
            for (int i = 0; i < Buttons.Length; i++)
            {
                var s = new Sprite(0, 0).Scroll(0);
                if (Buttons[i] == "github")
                {
                    s.SetAtlas(WordButton.Make("GITHUB"));
                    s.AddByPrefix("idle", "basic", 12).AddByPrefix("selected", "white", 12);
                }
                else
                {
                    string sheet = Buttons[i].Replace(" ", "");
                    s.SetAtlas(Assets.Sparrow((sheet == "mods" ? "gen/" : "mainmenu/") + sheet));
                    s.AddByPrefix("idle", sheet + " idle", 24).AddByPrefix("selected", sheet + " selected", 24);
                }
                items.Add(s);
                World.Add(s);
            }
            World.Add(new Text(5, Game.Height - 46, "v0.5.0", 16, true));
            var credit = new Text(5, Game.Height - 25, "Ported to Xbox by AsteroidLord", 16, true);
            World.Add(credit);
            World.Add(new Text(5 + credit.Width + 4, Game.Height - 25, "(and a bit of Claude)", 16, true) { Alpha = 0.5f });
            string mods = Unpacker.ModCount + (Unpacker.ModCount == 1 ? " mod loaded" : " mods loaded");
            World.Add(new Text(5, Game.Height - 67, mods, 16, true));
            Cam.Follow(0, 0, 0.06f);
            Move(0);
            Cam.FocusOn(Cam.TargetX, Cam.TargetY);
        }

        private static State Open(string button)
        {
            switch (button)
            {
                case "story mode": return new StoryMenuState();
                case "freeplay": return new FreeplayState();
                case "credits": return new CreditsState();
                case "mods": return new ModsState();
                default: return new OptionsState();
            }
        }

        private void Move(int by)
        {
            selected = (selected + by + items.Count) % items.Count;
            for (int i = 0; i < items.Count; i++)
            {
                items[i].Play(i == selected ? "selected" : "idle");
                if (Buttons[i] == "github") items[i].ScaleX = items[i].ScaleY = i == selected ? 0.66f : 0.53f;
                if (Buttons[i] == "mods") items[i].ScaleX = items[i].ScaleY = 0.9f;
                items[i].UpdateHitbox();
                items[i].ScreenCenterX();
                items[i].Y = 92 + i * 138 - scroll - items[i].Height / 2;
                if (i == selected) { Cam.TargetX = items[i].MidX; Cam.TargetY = items[i].MidY + scroll; }
            }
        }

        public override void Update(float dt)
        {
            if (Music.Volume < 0.8f) Music.Volume += 0.5f * dt;
            base.Update(dt);
            float goal = selected * 154f / (items.Count - 1), now = Util.Lerp(scroll, goal, Util.PerFrame(0.1f, dt));
            foreach (var s in items) s.Y -= now - scroll;
            scroll = now;
            if (chosen)
            {
                flicker += dt;
                magenta.Visible = Options.Flashing && flicker < 1.1f && (int)(flicker / 0.15f) % 2 == 0;
                items[selected].Visible = flicker < 1 && (int)(flicker / 0.06f) % 2 == 0;
                return;
            }
            if (Keys.Pressed(Key.Up)) { Assets.Play("scrollMenu"); Move(-1); }
            if (Keys.Pressed(Key.Down)) { Assets.Play("scrollMenu"); Move(1); }
            if (Keys.Pressed(Key.Back)) { Game.SwitchTo(new TitleState()); return; }
            if (!Keys.Pressed(Key.Accept) && !Keys.Pressed(Key.Start)) return;
            Util.MenuRumble();
            if (Buttons[selected] == "github") { Platform.I.OpenUrl("https://github.com/asteroidlordfr"); return; }
            chosen = true;
            Assets.Play("confirmMenu");
            foreach (var s in items) if (s != items[selected]) { var o = s; Tween(0.4f, Ease.QuadOut, p => o.Alpha = 1 - p); }
            After(1, () => Game.SwitchTo(Open(Buttons[selected])));
        }
    }

    public class StoryMenuState : State
    {
        private static readonly string[] Difficulties = { "easy", "normal", "hard", "erect", "nightmare" };
        private readonly List<Level> Weeks = Library.Levels.Where(l => l.Visible).ToList();

        private static int week, difficulty = 1, wanted = 1;
        private readonly List<Sprite> weekPictures = new List<Sprite>();
        private readonly List<float> tops = new List<float>();
        private readonly List<Sprite> characters = new List<Sprite>();
        private readonly Sprite[] levels = new Sprite[5];
        private Sprite left, right, level;
        private bool danceRight;
        private Text scoreText, title, tracks;
        private float shownScore, flash;
        private bool chosen, flashing;

        public override IEnumerable<string> Images
        {
            get
            {
                return new[] { "storymenu/ui/arrows" }.Concat(Difficulties.Select(d => "storymenu/difficulties/" + d)).Concat(Weeks.Select(w => w.Title))
                    .Concat(Weeks.SelectMany(w => w.Props).Select(p => p.Sheet)).Distinct();
            }
        }

        public override void Create()
        {
            if (!Music.Active) Music.Menu();
            Conductor.ChangeBpm(102);
            week = Math.Min(week, Weeks.Count - 1);
            float top = 0;
            foreach (var l in Weeks)
            {
                var w = new Sprite(0, 0, l.Title);
                w.ScreenCenterX();
                weekPictures.Add(w);
                tops.Add(top);
                top += Math.Max(120, w.Height + 25);
            }
            for (int i = 0; i < Weeks.Count; i++) weekPictures[i].Y = tops[i] - tops[week] + 480;
            left = Arrow(870, "left");
            right = Arrow(1245, "right");
            right.X -= Math.Max(0, right.X + right.Width - Game.Width + 8);
            for (int i = 0; i < 5; i++)
            {
                string image = "storymenu/difficulties/" + Difficulties[i];
                levels[i] = new Sprite(0, 490);
                if (Platform.I.Has("assets/images/" + image + ".xml"))
                {
                    levels[i].SetAtlas(Assets.Sparrow(image));
                    levels[i].AddByPrefix("idle", "idle0");
                    if (Options.Flashing) levels[i].Play("idle");
                }
                else levels[i].Load(image);
            }
            foreach (var l in levels) l.X = (left.X + left.Width + right.X - l.Width) / 2;
            scoreText = new Text(10, 10, "", 32);
            title = new Text(0, 10, "", 32) { Alpha = 0.7f };
            tracks = new Text(0, 500, "", 32) { Center = true, Color = 0xe55777 };
            ShowWeek();
            FitDifficulty();
            ShowDifficulty();
        }

        private void FitDifficulty()
        {
            var list = Weeks[week].Difficulties;
            difficulty = list.Contains(wanted) ? wanted : list.Any(d => d < wanted) ? list.Last(d => d < wanted) : list[0];
            left.Visible = right.Visible = list.Count > 1;
        }

        private static Sprite Arrow(float x, string side)
        {
            var s = new Sprite(x, 480);
            s.SetAtlas(Assets.Sparrow("storymenu/ui/arrows"));
            s.AddByPrefix("idle", side + "Idle0").AddByPrefix("press", side + "Confirm0", 24, false).Play("idle");
            return s;
        }

        protected override void BeatHit()
        {
            danceRight = !danceRight;
            foreach (var c in characters)
                if (c.AnimName != "confirm") c.Play(c.HasAnim("danceLeft") ? danceRight ? "danceRight" : "danceLeft" : "idle", true);
        }

        private void ShowWeek()
        {
            characters.Clear();
            for (int i = 0; i < Weeks[week].Props.Count; i++)
            {
                var p = Weeks[week].Props[i];
                var c = new Sprite(p.X + Game.Width * 0.25f * i, p.Y) { Smooth = !p.Pixel };
                c.SetAtlas(Assets.Sparrow(p.Sheet));
                c.AddAnims(p.Anims).Play(c.HasAnim("danceLeft") ? "danceLeft" : "idle");
                c.ScaleX = c.ScaleY = p.Scale * (p.Pixel ? 6 : 1);
                characters.Add(c);
            }
            tracks.Value = ("Tracks\n\n" + string.Join("\n", Weeks[week].Songs.Select(Song.NameOf))).ToUpperInvariant();
            tracks.ScreenCenterX();
            tracks.X -= Game.Width * 0.35f;
            title.Value = Weeks[week].Name.ToUpperInvariant();
            title.X = Game.Width - (title.Width + 10);
        }

        private void ShowDifficulty()
        {
            var now = level = levels[difficulty];
            float drop = 25 - (now.Height - levels[1].Height) / 2;
            Tween(0.07f, Ease.Linear, p => { now.Y = 465 + drop * p; now.Alpha = p; });
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            if (Music.Volume < 0.8f) Music.Volume += 0.5f * dt;
            int best = Highscore.Get(Weeks[week].Id, difficulty);
            shownScore = Util.Lerp(shownScore, best, Util.PerFrame(0.5f, dt));
            scoreText.Value = "WEEK SCORE:" + (int)Math.Round(shownScore);

            float k = Util.PerFrame(0.17f, dt);
            for (int i = 0; i < weekPictures.Count; i++)
            {
                var w = weekPictures[i];
                w.Y = Util.Lerp(w.Y, tops[i] - tops[week] + 480, k);
                w.Alpha = i == week ? 1 : 0.6f;
                w.Update(dt);
            }
            foreach (var c in characters) c.Update(dt);
            left.Update(dt); right.Update(dt); level.Update(dt);
            if (flashing) weekPictures[week].Tint((int)((flash += dt) * 20) % 2 == 0 ? 0x33ffffu : 0xffffffu);
            if (chosen) return;

            if (Keys.Pressed(Key.Up) || Keys.Pressed(Key.Down))
            {
                week = (week + (Keys.Pressed(Key.Up) ? -1 : 1) + Weeks.Count) % Weeks.Count;
                Assets.Play("scrollMenu");
                ShowWeek();
                int was = difficulty;
                FitDifficulty();
                if (difficulty != was) ShowDifficulty();
            }
            right.Play(Keys.Held(Key.Right) ? "press" : "idle");
            left.Play(Keys.Held(Key.Left) ? "press" : "idle");
            if (Keys.Pressed(Key.Left) || Keys.Pressed(Key.Right))
            {
                var list = Weeks[week].Difficulties;
                int was = difficulty;
                wanted = difficulty = list[(list.IndexOf(difficulty) + (Keys.Pressed(Key.Left) ? list.Count - 1 : 1)) % list.Count];
                if (difficulty != was) ShowDifficulty();
            }
            if (Keys.Pressed(Key.Accept) || Keys.Pressed(Key.Start))
            {
                chosen = true;
                Assets.Play("confirmMenu");
                Util.MenuRumble();
                flashing = true;
                foreach (var c in characters) c.Play("confirm");
                PlayState.Playlist = Weeks[week].Songs.ToList();
                PlayState.StoryMode = true;
                PlayState.DropHelp();
                PlayState.Week = Library.Levels.IndexOf(Weeks[week]);
                PlayState.CampaignScore = 0;
                PlayState.Campaign = new Tally();
                var song = Song.Load(Weeks[week].Songs[0], difficulty);
                After(1, () => { Music.Stop(); Game.SwitchTo(new PlayState(song)); });
            }
            else if (Keys.Pressed(Key.Back)) { chosen = true; Assets.Play("cancelMenu"); Game.SwitchTo(new MainMenuState()); }
        }

        public override void Draw()
        {
            foreach (var w in weekPictures) w.Draw(Hud);
            Util.Rect(0, 0, Game.Width, 56, 0, 1);
            left.Draw(Hud); level.Draw(Hud); right.Draw(Hud);
            Util.Rect(0, 56, Game.Width, 400, Weeks[week].Background, 1);
            foreach (var c in characters) c.Draw(Hud);
            tracks.Draw(Hud); scoreText.Draw(Hud); title.Draw(Hud);
        }
    }
}

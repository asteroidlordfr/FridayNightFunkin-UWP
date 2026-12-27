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
        private static readonly string[] Buttons = Mod.All.Count > 0
            ? new[] { "story mode", "freeplay", "mods", "options", "github" } : new[] { "story mode", "freeplay", "options", "github" };
        private static int selected;
        private readonly List<Sprite> items = new List<Sprite>();
        private Sprite magenta;
        private bool chosen;
        private float flicker;

        public override IEnumerable<string> Images { get { return new[] { "menuBG", "menuDesat", "main_menu", "alphabet" }.Concat(Buttons.Contains("mods") ? new[] { "gen/mods" } : new string[0]); } }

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
                    s.SetAtlas(Assets.Sparrow(Buttons[i] == "mods" ? "gen/mods" : "main_menu"));
                    s.AddByPrefix("idle", Buttons[i] + " idle", 24).AddByPrefix("selected", Buttons[i] + " selected", 24);
                }
                items.Add(s);
                World.Add(s);
            }
            World.Add(new Text(5, Game.Height - 46, "v0.2.8", 16, true));
            var credit = new Text(5, Game.Height - 25, "Ported to Xbox by AsteroidLord", 16, true);
            World.Add(credit);
            World.Add(new Text(5 + credit.Width + 4, Game.Height - 25, "(and a bit of Claude)", 16, true) { Alpha = 0.5f });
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
                case "mods": return new FreeplayState(null, true);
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
                items[i].UpdateHitbox();
                items[i].ScreenCenterX();
                items[i].Y = (Buttons.Length > 4 ? 80 + i * 140 : 120 + i * 160) - items[i].Height / 2;
                if (i == selected) { Cam.TargetX = items[i].MidX; Cam.TargetY = items[i].MidY; }
            }
        }

        public override void Update(float dt)
        {
            if (Music.Volume < 0.8f) Music.Volume += 0.5f * dt;
            base.Update(dt);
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
        private static readonly string[][] Weeks =
        {
            new[] { "Tutorial" }, new[] { "Bopeebo", "Fresh", "Dadbattle" }, new[] { "Spookeez", "South", "Monster" }, new[] { "Pico", "Philly", "Blammed" },
            new[] { "Satin-Panties", "High", "Milf" }, new[] { "Cocoa", "Eggnog", "Winter-Horrorland" }, new[] { "Senpai", "Roses", "Thorns" },
            new[] { "Ugh", "Guns", "Stress" }
        };
        private static readonly string[] Opponents = { "dad", "dad", "spooky", "pico", "mom", "parents-christmas", "senpai", "tankman" };
        private static readonly string[] Names = { "", "Daddy Dearest", "Spooky Month", "PICO", "MOMMY MUST MURDER", "RED SNOW", "hating simulator ft. moawling", "TANKMAN" };

        private static int week, difficulty = 1;
        private readonly List<Sprite> weekPictures = new List<Sprite>();
        private readonly Sprite[] characters = new Sprite[3];
        private Sprite left, right, level;
        private Text scoreText, title, tracks;
        private float shownScore, flash;
        private bool chosen, flashing;

        public override IEnumerable<string> Images { get { return new[] { "campaign_menu_UI_assets", "campaign_menu_UI_characters" }.Concat(Weeks.Select((w, i) => "storymenu/week" + i)); } }

        public override void Create()
        {
            if (!Music.Active) Music.Menu();
            Conductor.ChangeBpm(102);
            for (int i = 0; i < Weeks.Length; i++)
            {
                var w = new Sprite(0, (i - week) * 120 + 480, "storymenu/week" + i);
                w.ScreenCenterX();
                weekPictures.Add(w);
            }
            for (int i = 0; i < 3; i++)
            {
                var c = characters[i] = new Sprite(Game.Width * 0.25f * (1 + i) - 150, 70);
                c.SetAtlas(Assets.Sparrow("campaign_menu_UI_characters"));
                c.AddByPrefix("bf", "BF idle dance white", 24).AddByPrefix("bfConfirm", "BF HEY!!", 24, false).AddByPrefix("gf", "GF Dancing Beat WHITE", 24)
                 .AddByPrefix("dad", "Dad idle dance BLACK LINE", 24).AddByPrefix("spooky", "spooky dance idle BLACK LINES", 24)
                 .AddByPrefix("pico", "Pico Idle Dance", 24).AddByPrefix("mom", "Mom Idle BLACK LINES", 24)
                 .AddByPrefix("parents-christmas", "Parent Christmas Idle", 24).AddByPrefix("senpai", "SENPAI idle Black Lines", 24)
                 .AddByPrefix("tankman", "Tankman Menu BLACK", 24);
                c.Play(i == 0 ? "dad" : i == 1 ? "bf" : "gf");
                c.UpdateHitbox();
                c.Resize(i == 1 ? 0.9f : 0.5f);
                if (i == 1) c.X -= 80;
            }
            var first = weekPictures[0];
            left = Arrow(first.X + first.Width + 10, "arrow left", "arrow push left");
            level = new Sprite(left.X + 130, 490);
            level.SetAtlas(Assets.Sparrow("campaign_menu_UI_assets"));
            level.AddByPrefix("0", "EASY").AddByPrefix("1", "NORMAL").AddByPrefix("2", "HARD").Play("0");
            float levelWidth = level.Width;
            right = Arrow(Math.Min(level.X + levelWidth + 50, Game.Width - 48), "arrow right", "arrow push right");
            scoreText = new Text(10, 10, "", 32);
            title = new Text(0, 10, "", 32) { Alpha = 0.7f };
            tracks = new Text(0, 500, "", 32) { Center = true, Color = 0xe55777 };
            ShowWeek();
            ShowDifficulty();
        }

        private static Sprite Arrow(float x, string idle, string press)
        {
            var s = new Sprite(x, 490);
            s.SetAtlas(Assets.Sparrow("campaign_menu_UI_assets"));
            s.AddByPrefix("idle", idle).AddByPrefix("press", press, 24, false).Play("idle");
            return s;
        }

        private void ShowWeek()
        {
            var c = characters[0];
            c.Play(Opponents[week]);
            switch (Opponents[week])
            {
                case "parents-christmas": c.SetOffset(200, 200); c.SetSize((int)(c.Width * 0.99)); break;
                case "senpai": c.SetOffset(130, 0); c.SetSize((int)(c.Width * 1.4)); break;
                case "mom": c.SetOffset(100, 200); c.SetSize((int)c.Width); break;
                case "tankman": c.SetOffset(60, -20); c.SetSize((int)c.Width); break;
                case "dad": c.SetOffset(120, 200); c.SetSize((int)c.Width); break;
                default: c.SetOffset(100, 100); c.SetSize((int)c.Width); break;
            }
            tracks.Value = ("Tracks\n\n" + string.Join("\n", Weeks[week])).ToUpperInvariant();
            tracks.ScreenCenterX();
            tracks.X -= Game.Width * 0.35f;
            title.Value = Names[week].ToUpperInvariant();
            title.X = Game.Width - (title.Width + 10);
        }

        private void ShowDifficulty()
        {
            level.Play(difficulty.ToString());
            level.OffsetX = difficulty == 1 ? 74 : 20;
            Tween(0.07f, Ease.Linear, p => { level.Y = 475 + 30 * p; level.Alpha = p; });
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            if (Music.Volume < 0.8f) Music.Volume += 0.5f * dt;
            int best = Highscore.Get("week" + week, difficulty);
            shownScore = Util.Lerp(shownScore, best, Util.PerFrame(0.5f, dt));
            scoreText.Value = "WEEK SCORE:" + (int)Math.Round(shownScore);

            float k = Util.PerFrame(0.17f, dt);
            for (int i = 0; i < weekPictures.Count; i++)
            {
                var w = weekPictures[i];
                w.Y = Util.Lerp(w.Y, (i - week) * 120 + 480, k);
                w.Alpha = i == week ? 1 : 0.6f;
                w.Update(dt);
            }
            foreach (var c in characters) c.Update(dt);
            left.Update(dt); right.Update(dt); level.Update(dt);
            if (flashing) weekPictures[week].Tint((int)((flash += dt) * 20) % 2 == 0 ? 0x33ffffu : 0xffffffu);
            if (chosen) return;

            if (Keys.Pressed(Key.Up) || Keys.Pressed(Key.Down))
            {
                week = (week + (Keys.Pressed(Key.Up) ? -1 : 1) + Weeks.Length) % Weeks.Length;
                Assets.Play("scrollMenu");
                ShowWeek();
            }
            right.Play(Keys.Held(Key.Right) ? "press" : "idle");
            left.Play(Keys.Held(Key.Left) ? "press" : "idle");
            if (Keys.Pressed(Key.Left) || Keys.Pressed(Key.Right))
            {
                difficulty = (difficulty + (Keys.Pressed(Key.Left) ? 2 : 1)) % 3;
                ShowDifficulty();
            }
            if (Keys.Pressed(Key.Accept) || Keys.Pressed(Key.Start))
            {
                chosen = true;
                Assets.Play("confirmMenu");
                Util.MenuRumble();
                flashing = true;
                characters[1].Play("bfConfirm");
                PlayState.Playlist = Weeks[week].ToList();
                PlayState.StoryMode = true;
                PlayState.Week = week;
                PlayState.CampaignScore = 0;
                var song = Song.Load(Weeks[week][0], difficulty);
                After(1, () => { Music.Stop(); Game.SwitchTo(new PlayState(song)); });
            }
            else if (Keys.Pressed(Key.Back)) { chosen = true; Assets.Play("cancelMenu"); Game.SwitchTo(new MainMenuState()); }
        }

        public override void Draw()
        {
            foreach (var w in weekPictures) w.Draw(Hud);
            Util.Rect(0, 0, Game.Width, 56, 0, 1);
            left.Draw(Hud); level.Draw(Hud); right.Draw(Hud);
            Util.Rect(0, 56, Game.Width, 400, 0xF9CF51, 1);
            foreach (var c in characters) c.Draw(Hud);
            tracks.Draw(Hud); scoreText.Draw(Hud); title.Draw(Hud);
        }
    }

    public class FreeplayState : State
    {
        private static readonly string[] Songs =
        {
            "Test", "Tutorial", "Bopeebo", "Fresh", "Dadbattle", "Spookeez", "South", "Monster", "Pico", "Philly", "Blammed", "Satin-Panties", "High", "Milf",
            "Cocoa", "Eggnog", "Winter-Horrorland", "Senpai", "Roses", "Thorns", "Ugh", "Guns", "Stress"
        };
        private static readonly string[] Opponents =
        {
            "bf-pixel", "gf", "dad", "dad", "dad", "spooky", "spooky", "monster", "pico", "pico", "pico", "mom", "mom", "mom",
            "parents-christmas", "parents-christmas", "monster", "senpai", "senpai", "spirit", "tankman", "tankman", "tankman"
        };
        private static readonly int[] SongWeeks = { 1, 1, 1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 4, 5, 5, 5, 6, 6, 6, 7, 7, 7 };
        private static readonly uint[] Colors = { 0x9271fd, 0x9271fd, 0x223344, 0x941653, 0xfc96d7, 0xa0d1ff, 0xff78bf, 0xf6b604 };
        private readonly List<HealthIcon> icons = new List<HealthIcon>();
        private static readonly string[] Levels = { "EASY", "NORMAL", "HARD" };
        private static int freeplaySelected = 1, modSelected, difficulty = 1;
        private readonly Mod mod;
        private readonly bool picking;
        private readonly string[] names, who;
        private readonly uint[] colors;
        private int selected;
        private readonly List<Alphabet> items = new List<Alphabet>();
        private Sprite bg;
        private Text best, level;
        private float shown;
        private bool leaving;
        private float previewIn = 0;

        public FreeplayState(Mod mod = null, bool picking = false)
        {
            this.mod = mod;
            this.picking = picking;
            names = picking ? Mod.All.Select(m => m.Name).ToArray() : mod != null ? mod.Songs : Songs;
            who = picking ? Mod.All.Select(m => m.Icon).ToArray() : mod != null ? mod.Opponents : Opponents;
            colors = picking ? Mod.All.Select(m => m.Color).ToArray() : mod != null ? names.Select(n => mod.Color).ToArray() : SongWeeks.Select(w => Colors[w]).ToArray();
            selected = picking ? modSelected : mod != null ? mod.Selected : freeplaySelected;
        }

        public override IEnumerable<string> Images { get { return new[] { "menuDesat", "alphabet" }.Concat(who.Select(HealthIcon.Image)); } }

        public override void Create()
        {
            bg = new Sprite(0, 0, "menuDesat");
            if (names.Length > 0) bg.Tint(colors[selected]);
            foreach (var s in names) items.Add(new Alphabet(0, 70 * items.Count + 30, s) { IsMenuItem = true });
            foreach (var o in who) icons.Add(new HealthIcon(o, false));
            best = new Text(Game.Width * 0.7f, 5, "", 32);
            level = new Text(Game.Width * 0.7f, 41, "", 24);
            Move(0);
            foreach (var i in items) { i.Y = i.TargetY * 156 + Game.Height * 0.48f; i.X = i.TargetY * 20 + 90; }
        }

        private void Move(int by)
        {
            if (items.Count == 0) return;
            selected = (selected + by + items.Count) % items.Count;
            if (picking) modSelected = selected; else if (mod != null) mod.Selected = selected; else freeplaySelected = selected;
            Assets.Play("scrollMenu", 0.4f);
            for (int i = 0; i < items.Count; i++) { items[i].TargetY = i - selected; items[i].Alpha = i == selected ? 1 : 0.6f; }
            if (!picking) previewIn = 0.15f;
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            if (previewIn > 0 && !leaving && (previewIn -= dt) <= 0) Music.Play("assets/music/" + (mod == null ? "" : mod.Folder) + names[selected] + "_Inst.ogg", 0);
            if (Music.Active && Music.Volume < 0.7f) Music.Volume += 0.5f * dt;
            foreach (var i in items) i.Update(dt);
            if (items.Count > 0) UpdateSelected(dt);
            if (!leaving) ReadKeys();
        }

        private void UpdateSelected(float dt)
        {
            int score = Highscore.Get(names[selected], difficulty);
            shown = Util.Lerp(shown, score, Util.PerFrame(0.4f, dt));
            if (Math.Abs(shown - score) <= 10) shown = score;
            best.Value = "PERSONAL BEST:" + (int)shown;
            best.X = Game.Width - best.Width - 6;
            level.Value = "< " + Levels[difficulty] + " >";
            level.X = (best.X - 6 + Game.Width - level.Width) / 2;
            uint c = colors[selected];
            float k = Util.PerFrame(0.045f, dt);
            bg.R = Util.Lerp(bg.R, ((c >> 16) & 255) / 255f, k);
            bg.G = Util.Lerp(bg.G, ((c >> 8) & 255) / 255f, k);
            bg.B = Util.Lerp(bg.B, (c & 255) / 255f, k);
        }

        private void ReadKeys()
        {
            if (Keys.Pressed(Key.Up)) Move(-1);
            if (Keys.Pressed(Key.Down)) Move(1);
            if (Keys.Pressed(Key.Left)) difficulty = (difficulty + 2) % 3;
            if (Keys.Pressed(Key.Right)) difficulty = (difficulty + 1) % 3;
            if (Keys.Pressed(Key.Back)) { leaving = true; Assets.Play("cancelMenu"); if (!picking) Music.Menu(0); Game.SwitchTo(mod != null ? (State)new FreeplayState(null, true) : new MainMenuState()); }
            else if (items.Count > 0 && (Keys.Pressed(Key.Accept) || Keys.Pressed(Key.Start)))
            {
                leaving = true;
                Util.MenuRumble();
                if (picking) { Assets.Play("confirmMenu"); Game.SwitchTo(new FreeplayState(Mod.All[selected])); return; }
                PlayState.StoryMode = false;
                var song = Song.Load(names[selected], difficulty, mod);
                Music.Stop();
                Game.SwitchTo(PlayState.Make(song, false));
            }
        }

        public override void Draw()
        {
            bg.Draw(Hud);
            for (int i = 0; i < items.Count; i++)
            {
                icons[i].X = items[i].X + items[i].Width + 10;
                icons[i].Y = items[i].Y - 30;
                icons[i].Alpha = items[i].Alpha;
                icons[i].Draw(Hud);
                items[i].Draw(Hud);
            }
            if (picking) return;
            Util.Rect(best.X - 6, 0, Game.Width - best.X + 6, 66, 0, 0.6f);
            level.Draw(Hud); best.Draw(Hud);
        }
    }
}

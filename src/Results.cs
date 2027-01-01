using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace FNF
{
    public class Climb { public string Id; public int Difficulty, Old, New; }

    public class ResultState : State
    {
        public Climb Climb;
        private class Count { public Sprite[] Digits; public int Value; public float Shown, X, Y; public bool Visible; }

        private const string Folder = "resultScreen/", Font = "AaBbCcDdEeFfGgHhiIJjKkLlMmNnOoPpQqRrSsTtUuVvWwXxYyZz:1234567890";
        private static readonly string[] Names = { "easy", "normal", "hard", "erect", "nightmare" }, Kinds = { "loss", "good", "great", "excellent", "perfect", "perfect" };
        private static readonly string[] Labels = { "LOSS", "GOOD", "GREAT", "EXCELLENT", "PERFECT", "PERFECT" };
        private static readonly float[] MusicAt = { 2, 3, 5, 0, 95, 95 }, ActAt = { 95, 95, 95, 97, 95, 95 }, FlashAt = { 186, 107, 109, 122, 129, 129 }, BestAt = { 207, 127, 129, 140, 140, 140 };
        private static readonly string[] Words = { "ZERO", "ONE", "TWO", "THREE", "FOUR", "FIVE", "SIX", "SEVEN", "EIGHT", "NINE" };
        private readonly string title;
        private readonly int score, difficulty;
        private readonly Tally tally;
        private readonly bool best, story = PlayState.StoryMode;
        private readonly List<Count> counts = new List<Count>();
        private readonly List<Sprite> letters = new List<Sprite>(), digits = new List<Sprite>();
        private class Act { public Sprite Sprite; public int Z, Loop = -1; public string Label; public bool Once; }
        private readonly Player player;
        private readonly int rank;
        private readonly List<Act> acts = new List<Act>();
        private readonly Sprite[] big = new Sprite[3], small = new Sprite[3];
        private Sprite percent, percentSmall, rows, column;
        private float shownClear, clearAlpha, white, rolled, columnMoved, smallX, smallY;
        private bool smallOn, rankOn;
        private Sprite speakers, level, bar, results, ratings, tallyScore, newScore;
        private float nameX, nameY, levelX, levelY, slide, glow;
        private bool sliding, showScore, leaving;

        public ResultState(string title, int score, Tally tally, int difficulty, bool best, string character = "bf")
        {
            player = Player.Of(character);
            rank = Rank.Of(tally.Mark);
            this.title = title; this.score = Math.Max(0, score); this.tally = tally; this.difficulty = difficulty; this.best = best;
        }

        public override IEnumerable<string> Images
        {
            get
            {
                return ActData.Select(SheetOf).Concat(new[] { "clearPercent/clearPercentText", "clearPercent/clearPercentTextSmall", "clearPercent/clearPercentNumberLeft", "clearPercent/clearPercentNumberRight", "clearPercent/clearPercentNumberSmall",
                    "rankText/rankText" + Labels[rank], "rankText/rankScroll" + Labels[rank], "soundSystem", "topBarBlack", "results", "ratingsPopin", "scorePopin", "highscoreNew", "tallieNumber", "score-digital-numbers", "tardlingSpritesheet", "diff_" + Names[difficulty] }.Select(n => Folder + n));
            }
        }

        private IEnumerable<JToken> ActData
        {
            get
            {
                var all = player.Data["results"];
                return (all == null ? null : all[Kinds[rank]] as JArray) ?? new JArray();
            }
        }

        private static bool Atlas(JToken a) { return (string)a["renderType"] != "sparrow"; }
        private static string SheetOf(JToken a) { string p = Library.Path((string)a["assetPath"]); return Atlas(a) ? Puppet.Image(p) : p; }

        public override void LoadInBackground() { foreach (var a in ActData.Where(Atlas)) Puppet.Load(Library.Path((string)a["assetPath"])); }

        private void AddActs()
        {
            foreach (var a in ActData)
            {
                float x = a["offsets"] == null ? 0 : (float)a["offsets"][0], y = a["offsets"] == null ? 0 : (float)a["offsets"][1];
                var s = new Sprite(x, y) { Visible = false };
                if (Atlas(a)) { s.SetPuppet(Puppet.Load(Library.Path((string)a["assetPath"]))); s.AddLabel("go", "", 24, false); }
                else { s.SetAtlas(Assets.Sparrow(SheetOf(a))); s.AddByPrefix("go", "", 24, false); }
                s.ScaleX = s.ScaleY = (float?)a["scale"] ?? 1;
                var act = new Act { Sprite = s, Z = (int?)a["zIndex"] ?? 500, Loop = (int?)a["loopFrame"] ?? -1, Label = (string)a["loopFrameLabel"], Once = (bool?)a["looped"] == false };
                if (act.Label != null) s.AddLabel("loop", act.Label, 24, true);
                acts.Add(act);
                After(ActAt[rank] / 24 + ((float?)a["delay"] ?? 0), () => Show(s));
            }
            acts.Sort((a, b) => a.Z.CompareTo(b.Z));
        }

        private static Sprite Digit(string sheet)
        {
            var s = new Sprite();
            s.SetAtlas(Assets.Sparrow(Folder + "clearPercent/clearPercentNumber" + sheet));
            for (int i = 0; i < 10; i++) s.AddByPrefix(i.ToString(), "number " + i + " 0", 24, false);
            return s;
        }

        private static Sprite Piece(float x, float y, string sheet, string prefix)
        {
            var s = new Sprite(x, y) { Visible = false };
            s.SetAtlas(Assets.Sparrow(Folder + sheet));
            s.AddByPrefix("go", prefix, 24, false);
            return s;
        }

        private static void Show(Sprite s) { s.Visible = true; s.Play("go", true); }

        public override void Create()
        {
            Music.Stop();
            string tune = player.Data["results"] == null || player.Data["results"]["music"] == null ? null : (string)player.Data["results"]["music"][Rank.Names[rank]];
            After(Math.Max(0.01f, MusicAt[rank] / 24), () => Music.WithIntro(tune ?? "resultsNORMAL"));
            AddActs();
            speakers = Piece(-15, -180, "soundSystem", "sound system");
            results = Piece(-200, -10, "results", "results instance 1");
            ratings = Piece(-135, 135, "ratingsPopin", "Categories");
            tallyScore = Piece(-180, 515, "scorePopin", "tally score");
            newScore = Piece(44, 557, "highscoreNew", "highscoreAnim0");
            percent = new Sprite(0, 0, Folder + "clearPercent/clearPercentText");
            percentSmall = new Sprite(0, 0, Folder + "clearPercent/clearPercentTextSmall");
            for (int i = 0; i < 3; i++) { big[i] = Digit(i == 0 ? "Left" : "Right"); small[i] = Digit("Small"); }
            rows = new Sprite(0, 0, Folder + "rankText/rankScroll" + Labels[rank]) { OriginX = 0, OriginY = 0, Angle = -3.8f };
            column = new Sprite(0, 0, Folder + "rankText/rankText" + Labels[rank]);
            level = new Sprite(0, 0, Folder + "diff_" + Names[difficulty]);
            bar = new Sprite(0, 0, Folder + "topBarBlack");
            bar.Y = -bar.Height;
            Tween(7 / 24f, Ease.Named("quartOut"), p => bar.Y = -bar.Height * (1 - p), 3 / 24f);
            After(6 / 24f, () => Show(results));
            var font = Assets.Grid(Folder + "tardlingSpritesheet", 49, 62);
            foreach (char c in title)
            {
                int i = Font.IndexOf(c);
                if (i < 0) { letters.Add(null); continue; }
                var s = new Sprite { Angle = -4.4f };
                s.SetAtlas(font);
                s.ShowFrame(font.Frames[i]);
                letters.Add(s);
            }
            DropName();

            AddCount(375, 150, tally.Hit, 0xFFFFFF);
            AddCount(375, 200, tally.MaxCombo, 0xFFFFFF);
            AddCount(230, 277, tally.Sick, 0x89E59E);
            AddCount(210, 331, tally.Good, 0x89C9E5);
            AddCount(190, 385, tally.Bad, 0xE6CF8A);
            AddCount(220, 439, tally.Shit, 0xE68C8A);
            AddCount(260, 493, tally.Missed, 0xC68AE6);
            string number = score.ToString();
            for (int i = 0; i < 10; i++)
            {
                var d = new Sprite(70 + 65 * i, 610);
                d.SetAtlas(Assets.Sparrow(Folder + "score-digital-numbers"));
                int at = i - 10 + number.Length;
                d.AddByPrefix("go", at < 0 ? "DISABLED" : Words[number[at] - '0'] + " DIGITAL", 24, false);
                digits.Add(d);
            }

            After(8 / 24f, () => Show(speakers));
            After(21 / 24f, () => Show(ratings));
            After(36 / 24f, () => Show(tallyScore));
            After(37 / 24f, () =>
            {
                showScore = true;
                foreach (var d in digits) d.Play("go", true);
                Tween(5 / 24f, Ease.Linear, p => glow = 1 - p);
                CountClear();
            });
            After(ActAt[rank] / 24, () => { smallOn = true; white = 1; After(0.4f, () => white = 0); After(2.5f, StartSliding); });
            After(FlashAt[rank] / 24, () => { rankOn = true; rolled = columnMoved = 0; Tween(14 / 24f, Ease.Linear, p => glow = 1 - p); });
            if (best) After(BestAt[rank] / 24, () => Show(newScore));
        }

        private void CountClear()
        {
            int from = Math.Max(0, tally.Clear - 36);
            shownClear = from;
            clearAlpha = 1;
            Tween(58 / 24f, Ease.Named("quartOut"), p =>
            {
                int now = (int)(from + (tally.Clear - from) * p);
                if (now != (int)shownClear) Assets.Play("scrollMenu", 0.5f);
                shownClear = now;
            }, 0, () =>
            {
                shownClear = tally.Clear;
                Assets.Play("confirmMenu", 0.6f);
                white = 1;
                After(0.4f, () => white = 0);
                Tween(0.5f, Ease.Named("quartOut"), p => clearAlpha = 1 - p, 0.75f);
            });
        }

        private void AddCount(float x, float y, int value, uint color)
        {
            var c = new Count { X = x, Y = y, Value = value, Digits = new Sprite[Math.Max(1, value.ToString().Length)] };
            for (int i = 0; i < c.Digits.Length; i++)
            {
                var d = c.Digits[i] = new Sprite(x + 43 * i, y);
                d.SetAtlas(Assets.Sparrow(Folder + "tallieNumber"));
                for (int n = 0; n < 10; n++) d.AddByPrefix(n.ToString(), n + " small", 24, false);
                d.Tint(color);
            }
            After(0.3f * counts.Count + 1.2f, () =>
            {
                c.Visible = true;
                Tween(0.5f, Ease.Named("quartOut"), p => c.Shown = c.Value * p);
            });
            counts.Add(c);
        }

        private void StartSliding() { sliding = true; slide = 0; Tween(0.7f, Ease.Named("quadIn"), p => slide = p); }

        private void DropName()
        {
            sliding = false;
            levelX = 555;
            smallX = levelX + level.Width + 60;
            nameX = smallX + 94;
            levelY = nameY = smallY = -100;
            float rest = 97 - 10 * (title.Length / 15f);
            Tween(0.5f, Ease.ExpoOut, p => levelY = -level.Height + (122 + level.Height) * p, 0.8f);
            Tween(0.5f, Ease.ExpoOut, p => smallY = -percentSmall.Height + (117 + percentSmall.Height) * p, 0.85f);
            Tween(0.5f, Ease.ExpoOut, p => nameY = -62 + (rest + 62) * p, 0.9f);
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            foreach (var s in new[] { speakers, results, ratings, tallyScore, newScore }.Concat(digits).Concat(acts.Select(a => a.Sprite))) if (s.Visible) s.Update(dt);
            foreach (var a in acts.Where(a => a.Sprite.Visible && a.Sprite.AnimFinished && !a.Once))
            {
                if (a.Label != null) a.Sprite.Play("loop"); else if (a.Loop >= 0) a.Sprite.Play("go", true, a.Loop);
            }
            if (newScore.Visible && newScore.AnimFinished) newScore.Play("go", true, 16);
            if (rankOn) { rolled += dt * 7; if ((columnMoved += dt) > 1.25f) column.Y -= 80 * dt; }
            if (sliding)
            {
                double turn = -4.4 * Math.PI / 180;
                float dx = -(float)Math.Cos(turn) * slide * dt * 60, dy = -(float)Math.Sin(turn) * slide * dt * 60;
                nameX += dx; levelX += dx; smallX += dx; nameY += dy; levelY += dy; smallY += dy;
                if (nameX + letters.Count * 34 < 100) { DropName(); After(3, StartSliding); }
            }
            foreach (var c in counts)
            {
                string n = ((int)Math.Round(c.Shown)).ToString();
                for (int i = 0; i < c.Digits.Length; i++)
                {
                    c.Digits[i].Visible = c.Visible && i < n.Length;
                    if (i < n.Length) c.Digits[i].Play(n[i].ToString());
                }
            }
            if (leaving || !(Keys.Pressed(Key.Accept) || Keys.Pressed(Key.Start) || Keys.Pressed(Key.Back))) return;
            leaving = true;
            Assets.Play("confirmMenu", 0.6f);
            Music.Fade(0.6f, Music.Volume, 0);
            After(0.5f, () => {
                Music.Menu(0);
                if (Climb != null) Game.SwitchTo(new FreeplayState(false, Climb));
                else Game.StickTo(story ? (State)new StoryMenuState() : new FreeplayState());
            });
        }

        private void DrawClear(Sprite word, Sprite[] numbers, int value, float x, float y, bool tiny, float alpha)
        {
            string n = value.ToString();
            int shift = n.Length == 1 ? 1 : n.Length == 3 ? -1 : 0;
            word.DrawAt(Hud, x + (tiny ? 40 : 0), y, alpha);
            for (int i = 0; i < n.Length; i++)
            {
                var d = numbers[tiny ? i : n.Length == 3 ? i : 1 + Math.Min(i, 1)];
                d.Play(n[i].ToString());
                d.DrawAt(Hud, x + (i + shift) * (tiny ? 32 : 72) - (tiny ? 24 : 0), y + (tiny ? (i + shift) * -4 : 72), alpha);
                if (white > 0) { d.Glow = true; for (int k = 0; k < 3; k++) d.DrawAt(Hud, x + (i + shift) * (tiny ? 32 : 72) - (tiny ? 24 : 0), y + (tiny ? (i + shift) * -4 : 72), alpha); d.Glow = false; }
            }
        }

        private void DrawRows()
        {
            double turn = -3.8 * Math.PI / 180;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn), step = rows.Width + 10;
            for (int i = 0; i < 12; i++)
            {
                float y = 60 + 67.5f * i - 360, start = (320 + (i % 2 == 0 ? -rolled : rolled)) % step - step;
                for (float at = start - step; at < Game.Width + step; at += step)
                {
                    float x = at - 640;
                    rows.DrawAt(Hud, 640 + x * cos - y * sin, 360 + x * sin + y * cos, 1);
                }
            }
        }

        private static uint Mix(uint a, uint b, float t)
        {
            uint c = 0;
            for (int s = 0; s < 24; s += 8) c |= (uint)(((a >> s) & 255) + (((b >> s) & 255) - (float)((a >> s) & 255)) * t) << s;
            return c;
        }

        private void DrawName()
        {
            int cut = (int)Math.Max(0, 540 - levelX);
            if (cut < level.Width)
            {
                level.ShowFrame(new Frame { X = cut, W = (int)level.Width - cut, H = (int)level.Height, OffX = cut, FullW = (int)level.Width, FullH = (int)level.Height });
                level.DrawAt(Hud, levelX, levelY, 1);
            }
            if (smallOn && smallX > 520) DrawClear(percentSmall, small, tally.Clear, smallX, smallY, true, 1);
            double turn = -4.4 * Math.PI / 180;
            for (int i = 0; i < letters.Count; i++)
            {
                float x = nameX + 34 * i * (float)Math.Cos(turn), middle = letters.Count / 2f;
                if (letters[i] != null && x > 540) letters[i].DrawAt(Hud, x, nameY + 34 * (i - middle) * (float)Math.Sin(turn), 1);
            }
        }

        public override void Draw()
        {
            for (int i = 0; i < 24; i++) Util.Rect(0, i * 30, Game.Width, 30, Mix(Mix(0xFECC5C, 0xFDC05C, i / 23f), 0xFFE869, glow), 1);
            if (rankOn) DrawRows();
            if (clearAlpha > 0) DrawClear(percent, big, (int)shownClear, 830, 290, false, clearAlpha);
            foreach (var a in acts) a.Sprite.Draw(Hud);
            if (rankOn && (columnMoved > 0.25f || (int)(columnMoved * 12) % 2 == 0))
            {
                float step = column.Height + 30;
                column.X = Game.Width - 44;
                for (float y = (100 + column.Y) % step - step; y < Game.Height; y += step) column.DrawAt(Hud, 0, y - column.Y, 1);
            }
            DrawName();
            speakers.Draw(Hud);
            foreach (var s in new[] { bar, results, ratings, tallyScore, newScore }) s.Draw(Hud);
            foreach (var c in counts) foreach (var d in c.Digits) d.Draw(Hud);
            if (showScore) foreach (var d in digits) d.Draw(Hud);
        }
    }
}

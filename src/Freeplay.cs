using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace FNF
{
    public class Ticker
    {
        private readonly Text text;
        private readonly float speed, step;
        private float moved;

        public Ticker(float y, string words, float size, float speed, uint color, bool bold)
        {
            text = new Text(0, y, words, size, bold ? "5by7_b" : "5by7") { Color = color };
            this.speed = speed;
            step = text.Width + 20;
        }

        public void Update(float dt) { moved = ((moved - speed * 60 * dt) % step + step) % step; }

        public void Draw(Camera cam, float shift)
        {
            for (text.X = moved - step; text.X < Game.Width; text.X += step) { text.X += shift; text.Draw(cam); text.X -= shift; }
        }
    }

    public class SongDJ : Sprite
    {
        private enum Mood { Intro, Idle, Confirm, Spook, Tv, Leave, Cheer }
        private readonly JToken data, tv;
        private Mood mood = Mood.Intro;
        private float bored;
        private bool spooked, clicked, switched;
        private SoundObj cartoon;
        public Action Ready;

        public static string SheetOf(Player p) { var d = p.Data["freeplayDJ"]; return d == null ? null : Library.Path((string)d["assetPath"]); }

        public SongDJ(Player player, bool skipIntro) : base(640, 366)
        {
            Scroll(0);
            data = player.Data["freeplayDJ"];
            tv = data["cartoon"];
            SetPuppet(Puppet.Load(SheetOf(player)));
            foreach (var a in data["animations"]) AddLabel((string)a["name"], (string)a["prefix"], 24, (string)a["name"] == "idle");
            if (skipIntro || !HasAnim("intro")) Turn(Mood.Idle, "idle"); else Turn(Mood.Intro, "intro");
        }

        private int At(string name, int other) { return tv == null ? other : (int?)tv[name] ?? other; }

        private void Turn(Mood to, string anim)
        {
            mood = to;
            var a = data["animations"].First(x => (string)x["name"] == anim);
            SetOffset((float)a["offsets"][0] - 625, (float)a["offsets"][1] - 360);
            Play(anim, true);
        }

        public float ToSelect()
        {
            StopTv();
            if (HasAnim("charSelect")) Turn(Mood.Leave, "charSelect");
            return data["charSelect"] == null ? 0.25f : (float?)data["charSelect"]["transitionDelay"] ?? 0.25f;
        }

        public void Cheer(bool good)
        {
            string anim = good ? "fistPump" : "loss";
            if (HasAnim(anim)) Turn(Mood.Cheer, anim);
        }

        public void Wake() { bored = 0; spooked = false; }
        public void Confirm() { Turn(Mood.Confirm, "confirm"); }

        public override void Update(float dt)
        {
            base.Update(dt);
            if (cartoon != null) cartoon.Update();
            bored += dt;
            switch (mood)
            {
                case Mood.Intro:
                    if (!AnimFinished) return;
                    Turn(Mood.Idle, "idle");
                    if (Ready != null) Ready();
                    break;
                case Mood.Idle:
                    if (bored > 120 && !spooked && HasAnim("idleEasterEgg")) { spooked = true; Turn(Mood.Spook, "idleEasterEgg"); }
                    else if (bored > 180 && HasAnim("cartoon")) { clicked = switched = false; Turn(Mood.Tv, "cartoon"); }
                    break;
                case Mood.Spook: case Mood.Cheer:
                    if (AnimFinished) Turn(Mood.Idle, "idle");
                    break;
                case Mood.Tv:
                    if (bored < 1) { StopTv(); Turn(Mood.Idle, "idle"); return; }
                    if (!clicked && CurFrame >= At("soundClickFrame", 80)) { clicked = true; Assets.Play("remote_click"); }
                    if (!switched && CurFrame >= At("soundCartoonFrame", 85)) { switched = true; Assets.Play(cartoon == null ? "tv_on" : "channel_switch"); StartTv(); }
                    if (!AnimFinished) return;
                    int from = Util.Chance(33) ? At("loopBlinkFrame", 112) : At("loopFrame", 166);
                    if (Util.Chance(5)) { from = At("channelChangeFrame", 60); clicked = switched = false; }
                    Play("cartoon", true, from);
                    break;
            }
        }

        private void StartTv()
        {
            if (cartoon != null) cartoon.Stop();
            var list = Platform.I.Names("assets/sounds/cartoons/", ".ogg").ToList();
            if (list.Count == 0) return;
            cartoon = new SoundObj("assets/sounds/cartoons/" + list[Util.Int(0, list.Count - 1)] + ".ogg", 1, false);
            cartoon.Set("onComplete", (Fn)(a => { clicked = switched = false; Play("cartoon", true, At("channelChangeFrame", 60)); return null; }));
            cartoon.Play();
            Music.Fade(1, Music.Volume, 0.3f);
        }

        public void StopTv()
        {
            if (cartoon == null) return;
            cartoon.Stop();
            cartoon = null;
            Music.Fade(1, Music.Volume, 0.7f);
        }
    }

    public class FreeplayState : State
    {
        public const string Dad = "freeplay/freeplayBGdad", Albums = "freeplay/albumRoll/freeplayAlbum", Letters = "freeplay/sortedLetters", Stars = "freeplay/freeplayStars";
        private const string Guns = "freeplay/backingCards/pico/", Yeah = "freeplay/backing-text-yeah", Parts = "freeplay/freeplayCapsule/";
        private const float Gap = 115.6f;
        private static readonly string[] Levels = { "easy", "normal", "hard", "erect", "nightmare" };
        private static readonly string[] Filters = { "#", "fav", "ALL", "A-B", "C-D", "E-H", "I-L", "M-N", "O-R", "S", "T", "U-Z" };
        private static readonly string[] Words = { "ZERO", "ONE", "TWO", "THREE", "FOUR", "FIVE", "SIX", "SEVEN", "EIGHT", "NINE" };
        private readonly Player player = Player.Now;
        private readonly List<string> songs;
        private static string remembered = "tutorial";
        private static int difficulty = 1;

        private class Capsule
        {
            public string Id;
            public Text Title, Glow;
            public Sprite Icon;
            public float X = Game.Width, Y, ToX, ToY, Spin;
            public int Level = -1, Bpm, Rating, Week;
            public bool IsNew;
        }

        private readonly List<Capsule> capsules = new List<Capsule>();
        private readonly List<Ticker> tickers = new List<Ticker>();
        private readonly Sprite[] digits = new Sprite[7], clear = new Sprite[3], letters = new Sprite[5], gaps = new Sprite[4], levels = new Sprite[5];
        private readonly Dictionary<string, Sprite> covers = new Dictionary<string, Sprite>();
        private Sprite pink, orange, dad, shade, on, off, heart, highscore, clearBox, leftArrow, rightArrow, prev, next, album, title;
        private Text heading, ost;
        private static readonly string[] Badges = { "LOSS rank0", "GOOD rank0", "GREAT rank0", "EXCELLENT rank0", "PERFECT rank0", "PERFECT rank GOLD" };
        private readonly Sprite[] flames = new Sprite[5];
        private Sprite stars, bpmText, ratingText, weekText, badge, small, large, shine, gradient, glow, glowDark, card, lower, middle, blueBar, weapons;
        private float lift, dark, gradientY = 720, rolled, rollSpeed = 1, starsIn, shineIn = 1, shineX, shineY;
        private int pulses, rating = -1;
        private readonly Climb climb;
        private float climbTime;
        private bool slammed, landed;
        private Sprite sparks, fresh, box, boxLeft, boxRight;
        private Text boxTitle, boxName;
        private List<string> insts;
        private int inst;
        private SongDJ dj;
        private Character stand;
        private float beatIn;
        private int beats;
        private int selected, filter = 2;
        private float pinkIn, shadeIn, topIn, levelIn = -300, leave, shownScore, shownClear, previewIn, held, nudge, letterMove, sparkleIn = Util.Float(12, 50);
        private int letterWay, arrowWay;
        private bool ready, leaving, chosen;
        private string albumId, playing;

        private readonly bool returned;
        private readonly string boy, backdrop, capsuleSheet, selector, numbers;
        private readonly uint glowColor;
        private bool Gunman { get { return player.Id == "pico"; } }

        public FreeplayState(bool fromSelect = false, Climb climb = null)
        {
            this.climb = climb;
            returned = fromSelect;
            songs = player.Songs();
            boy = SongDJ.SheetOf(player);
            if (boy != null && !Platform.I.Has("assets/images/" + Puppet.Image(boy) + ".png")) boy = null;
            backdrop = player.Style("bgAsset", Dad);
            capsuleSheet = player.Style("capsuleAsset", Parts + "capsule/freeplayCapsule");
            selector = player.Style("selectorAsset", "freeplay/freeplaySelector/freeplaySelector");
            numbers = player.Style("numbersAsset", "digital_numbers");
            var j = player.Data["freeplayStyle"];
            glowColor = 0x00CCFF;
            string style = "ui/freeplay/styles/" + ((string)j ?? player.Id);
            if (!Platform.I.Has("assets/data/" + style + ".json")) return;
            var colors = Library.Json(style)["capsuleTextColors"];
            if (colors != null) glowColor = Convert.ToUInt32(((string)colors[0]).TrimStart('#'), 16) & 0xFFFFFF;
        }

        public static void Slant(byte[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w && x < 90 * y / (float)h; x++)
                {
                    int i = (y * w + x) * 4;
                    px[i] = px[i + 1] = px[i + 2] = px[i + 3] = 0;
                }
        }

        private static string IconOf(string id) { return IconFor(Song.OpponentOf(id)); }

        public static string IconFor(string who)
        {
            switch (who)
            {
                case "monster-christmas": who = "monster"; break;
                case "mom-car": case "mom": who = "mommy"; break;
                case "pico-playable": case "pico-blazin": case "pico-speaker": who = "pico"; break;
            }
            while (true)
            {
                string path = "freeplay/icons/" + who + "pixel";
                if (Platform.I.Has("assets/images/" + path + ".png")) return path;
                int cut = who.LastIndexOf('-');
                if (cut < 0) return null;
                who = who.Substring(0, cut);
            }
        }

        public override IEnumerable<string> Images
        {
            get
            {
                var l = new[] { "pinkBack", "favHeart", "highscore", "clearBox", "miniArrow", "seperator", "freeplayFlame", "rankbadges", "sparkle", "sparks", "instBox/instBox", "freeplaySelector", "transitionGradient" }.Select(n => "freeplay/" + n)
                    .Concat(new[] { "bpmtext", "difficultytext", "weektypes", "new", "smallnumbers", "bignumbers" }.Select(n => Parts + n))
                    .Concat(Levels.Select(d => "freeplay/freeplay" + d))
                    .Concat(new[] { backdrop, capsuleSheet, selector, numbers, "fonts/freeplay-clear", Puppet.Image(Albums), Puppet.Image(Letters), Puppet.Image(Stars) })
                    .Concat(boy != null ? new[] { Puppet.Image(boy) } : Library.Character(player.Look).Sheets)
                    .Concat(Gunman ? new[] { "lowerLoop", "middleLoop", "topLoop", "blueBar", "glow", "pico-confirm/spritemap1" }.Select(n => Guns + n) : new[] { "freeplay/beatglow", Puppet.Image(Yeah) })
                    .Concat(songs.Select(IconOf).Where(i => i != null));
                foreach (var id in Platform.I.Names("assets/data/ui/freeplay/albums/", ".json"))
                {
                    var j = Library.Json("ui/freeplay/albums/" + id);
                    l = l.Concat(new[] { "albumArtAsset", "albumTitleAsset" }.Select(n => Library.Path((string)j[n])).Where(n => n != null && Platform.I.Has("assets/images/" + n + ".png")));
                }
                return l.Distinct();
            }
        }

        public override void LoadInBackground()
        {
            foreach (var p in new[] { boy, Albums, Letters, Stars, Gunman ? Guns + "pico-confirm" : Yeah }.Where(p => p != null)) Puppet.Load(p);
        }

        public override void Closed() { if (dj != null) dj.StopTv(); }

        private static Sprite Piece(string sheet, string prefix, float x, float y, bool loop = true)
        {
            var s = new Sprite(x, y).Scroll(0);
            s.SetAtlas(Assets.Sparrow(sheet));
            s.AddByPrefix("idle", prefix, 24, loop).Play("idle");
            return s;
        }

        public override void Create()
        {
            if (!Music.Active) Music.Menu(0);
            pink = new Sprite(0, 0, "freeplay/pinkBack");
            pink.Tint(0xFFD4E9);
            orange = new Sprite(84, 440, "freeplay/pinkBack") { Visible = false };
            orange.ShowFrame(new Frame { X = 84, Y = 440, W = (int)pink.Width - 84, H = 75, FullW = (int)pink.Width - 84, FullH = 75 });
            orange.Tint(0xFEDA00);
            dad = new Sprite(pink.Width * 0.75f, 0, backdrop) { Visible = false };
            dad.ScaleX = dad.ScaleY = Game.Height / dad.Height;
            dad.UpdateHitbox();
            shade = new Sprite(0, 0, backdrop) { ScaleX = dad.ScaleX, ScaleY = dad.ScaleY };
            shade.UpdateHitbox();
            shade.Tint(0);
            pinkIn = -pink.Width;
            shadeIn = Game.Width - dad.X;
            topIn = -64;
            Tween(0.6f, Ease.Named("quartOut"), p => pinkIn = -pink.Width * (1 - p));
            Tween(0.7f, Ease.Named("quintOut"), p => shadeIn = (Game.Width - dad.X) * (1 - p));
            Tween(0.3f, Ease.Named("quartOut"), p => topIn = -64 * (1 - p));

            BuildCard();
            if (boy != null) dj = new SongDJ(player, returned || climb != null) { Ready = Ready };
            else
            {
                stand = new Character(player.Look).Loose();
                stand.Scroll(0);
                stand.X = 190 - stand.Width / 2;
                stand.Y = Game.Height + 10 - stand.Height;
                if (!returned && climb == null) After(0.7f, Ready);
            }
            on = Piece(capsuleSheet, "mp3 capsule w backing0", 0, 0);
            off = Piece(capsuleSheet, "mp3 capsule w backing NOT SELECTED", 0, 0);
            on.ScaleX = on.ScaleY = off.ScaleX = off.ScaleY = 0.8f;
            heart = Piece("freeplay/favHeart", "favorite heart", 0, 0, false);
            heart.SetSize(50);
            highscore = Piece("freeplay/highscore", "highscore small instance 1", 860, 70, false);
            clearBox = new Sprite(1165, 65, "freeplay/clearBox");
            leftArrow = Piece(selector, "arrow pointer loop", 20, 70);
            rightArrow = Piece(selector, "arrow pointer loop", 325, 70);
            rightArrow.FlipX = true;
            prev = new Sprite(380, 90, "freeplay/miniArrow") { FlipX = true };
            next = new Sprite(780, 90, "freeplay/miniArrow");
            heading = new Text(8, 8, "FREEPLAY", 48);
            ost = new Text(0, 8, "OFFICIAL OST", 48);
            ost.X = Game.Width - ost.Width - 8;
            for (int i = 0; i < 5; i++)
            {
                string sheet = "freeplay/freeplay" + Levels[i];
                if (Platform.I.Has("assets/images/" + sheet + ".xml")) levels[i] = Piece(sheet, "idle0", 0, 80); else levels[i] = new Sprite(0, 80, sheet);
            }
            for (int i = 0; i < 7; i++)
            {
                digits[i] = new Sprite(920 + 45 * i, 120);
                digits[i].SetAtlas(Assets.Sparrow(numbers));
                foreach (var w in Words) digits[i].AddByPrefix(w, w + " DIGITAL", 24, false);
                digits[i].Play("ZERO");
                digits[i].Resize(0.4f);
            }
            for (int i = 0; i < 3; i++)
            {
                clear[i] = new Sprite(0, 87);
                clear[i].SetAtlas(Assets.Sparrow("fonts/freeplay-clear"));
                for (int n = 0; n < 10; n++) clear[i].AddByPrefix(n.ToString(), n + "0000", 0);
            }
            for (int i = 0; i < 5; i++)
            {
                float light = 1 - Math.Abs(i - 2) / 6f;
                letters[i] = new Sprite(450 + 80 * i, 125) { R = light, G = light, B = light };
                letters[i].ScaleX = letters[i].ScaleY = i == 2 ? 1 : 0.8f;
                letters[i].SetPuppet(Puppet.Load(Letters));
                foreach (var f in Filters) letters[i].AddLabel(f, f.Replace("-", "") + " move", 24, false);
                if (i < 4) gaps[i] = new Sprite(460 + 80 * i, 95, "freeplay/seperator") { R = light * light, G = light * light, B = light * light };
            }
            album = new Sprite(640, 360) { Visible = false };
            album.SetPuppet(Puppet.Load(Albums));
            foreach (var l in new[] { "intro", "switch", "idle" }) album.AddLabel(l, l, 24, l == "idle");
            stars = new Sprite(140, 39);
            stars.SetPuppet(Puppet.Load(Stars));
            for (int i = 0; i < 15; i++) stars.AddPoses(i.ToString(), i * 100, 100, 24, true);
            stars.AddPoses("none", 1500, 1, 24, false);
            for (int i = 0; i < 5; i++)
            {
                flames[i] = new Sprite(917 + 140 + 29 * i, 103 + 39 + 6 * i);
                flames[i].SetAtlas(Assets.Sparrow("freeplay/freeplayFlame"));
                flames[i].AddByPrefix("go", "fire loop full instance 1", Util.Int(23, 25), false).Play("go");
            }
            bpmText = Tiny(Parts + "bpmtext"); ratingText = Tiny(Parts + "difficultytext");
            weekText = Tiny(Parts + "weektypes"); badge = Tiny("freeplay/rankbadges"); small = Tiny(Parts + "smallnumbers"); large = Tiny(Parts + "bignumbers");
            weekText.AddByPrefix("WEEK", "WEEK text instance 1", 24, false).AddByPrefix("WEEKEND", "WEEKEND text instance 1", 24, false);
            foreach (var w in Words) { small.AddByPrefix(w, w, 24, false); large.AddByPrefix(w, w, 24, false); }
            for (int i = 0; i < Badges.Length; i++) badge.AddByPrefix(i.ToString(), Badges[i], 24, false);
            shine = Piece("freeplay/sparkle", "sparkle Export0", 0, 0, false);
            shine.Glow = true;
            shine.ScaleX = shine.ScaleY = 0.8f;
            gradient = new Sprite(0, 0, "freeplay/transitionGradient") { OriginX = 0, ScaleX = Game.Width };
            sparks = Piece("freeplay/sparks", "sparks", 0, 0, false);
            sparks.Glow = true;
            sparks.Visible = false;
            fresh = Tiny(Parts + "new");
            fresh.AddByPrefix("go", "NEW notif", 24).Play("go");
            box = new Sprite();
            box.SetAtlas(Assets.Sparrow("freeplay/instBox/instBox"));
            box.AddByPrefix("open", "open0", 24, false).AddByPrefix("idle", "idle0", 24);
            boxLeft = Piece("freeplay/freeplaySelector", "arrow pointer loop", 0, 0);
            boxRight = Piece("freeplay/freeplaySelector", "arrow pointer loop", 0, 0);
            boxRight.FlipX = true;
            foreach (var b in new[] { boxLeft, boxRight }) { b.ScaleX = b.ScaleY = 0.6f; b.UpdateHitbox(); }
            boxTitle = new Text(0, 0, "INSTRUMENTAL", 24);
            boxName = new Text(0, 0, "", 40);
            if (climb != null) { remembered = climb.Id; difficulty = climb.Difficulty; }
            ShowLetters();
            Fill();
            if (climb != null)
            {
                Ready();
                levelIn = 90; pinkIn = shadeIn = topIn = 0;
                dj?.Cheer(Rank.Of(climb.New) > 0);
                return;
            }
            if (!returned) return;
            lift = dark = 1;
            Ready();
            levelIn = 90; pinkIn = shadeIn = topIn = 0;
            Tween(0.96f, Ease.ExpoOut, p => lift = 1 - p, 0.05f);
            Tween(0.8f, Ease.Named("quadIn"), p => dark = 1 - p);
            Tween(1.8f, Ease.ExpoOut, p => gradientY = 720 * p);
        }

        private static Sprite Tiny(string sheet)
        {
            var s = new Sprite().Scroll(0);
            if (Platform.I.Has("assets/images/" + sheet + ".xml")) s.SetAtlas(Assets.Sparrow(sheet)); else s.Load(sheet);
            s.OriginX = s.OriginY = 0;
            s.ScaleX = s.ScaleY = 0.9f;
            return s;
        }

        private void BuildCard()
        {
            string back = Gunman ? Guns + "glow" : "freeplay/beatglow";
            glowDark = new Sprite(-300, 330, back) { Darkens = true };
            glow = new Sprite(-300, 330, back) { Glow = true };
            glow.Alpha = glowDark.Alpha = 0;
            card = new Sprite();
            card.SetPuppet(Puppet.Load(Gunman ? Guns + "pico-confirm" : Yeah));
            card.AddLabel("go", "", 24, false);
            card.Visible = false;
            if (Gunman)
            {
                card.X = 5; card.Y = 55;
                lower = new Sprite(0, 0, Guns + "lowerLoop");
                middle = new Sprite(0, 346, Guns + "middleLoop");
                blueBar = new Sprite(0, 239, Guns + "blueBar") { Darkens = true, Alpha = 0.4f };
                weapons = new Sprite(0, 80);
                weapons.SetAtlas(Assets.Sparrow(Guns + "topLoop"));
                foreach (var w in new[] { "uzi", "sniper", "rifle", "rocket launcher" }) weapons.AddByPrefix(w, w + " info", 24, false);
                weapons.AddByPrefix("base", "base", 24, false).Play("base");
                return;
            }
            card.X = 640; card.Y = 370;
            var d = player.Data["freeplayDJ"];
            Func<int, string, string> words = (i, other) => d == null ? other : (string)d["text" + i] ?? other;
            string one = words(1, player.Name.ToUpperInvariant()), two = words(2, "HOT BLOODED IN MORE WAYS THAN ONE"), three = words(3, "PROTECT YO NUTS");
            foreach (float y in new[] { 160f, 397f }) tickers.Add(new Ticker(y, two, 43, 6.8f, 0xFFF383, true));
            foreach (float y in new[] { 220f, 335f }) tickers.Add(new Ticker(y, one, 60, -3.8f, 0xFF9963, false));
            tickers.Add(new Ticker(285, three, 43, 3.5f, 0xFFFFFF, true));
            tickers.Add(new Ticker(450, one, 60, -3.8f, 0xFEA400, false));
        }

        private static void Strip(Sprite s, float moved, float y, float gap, float alpha, bool flip = false)
        {
            float step = s.FrameW + gap;
            s.FlipX = flip;
            for (float x = (moved % step + step) % step - step; x < Game.Width; x += step) s.DrawAt(Instance, x, y, alpha);
        }

        private static readonly Camera Instance = new Camera();

        private void DrawCard(float left)
        {
            if (Gunman)
            {
                if (!chosen)
                {
                    Strip(lower, rolled * 110, 200 - 50 * lift, 20, 0.39f, true);
                    Strip(lower, -rolled * 110, 406 - 60 * lift, 20, 1);
                    DrawAt(blueBar, left, -70 * lift);
                    Strip(weapons, -rolled * 220, -90 * lift, 20, 1);
                    Strip(middle, rolled * 220, -80 * lift, 15, 1);
                }
            }
            else
            {
                DrawAt(orange, left, 0);
                Util.Rect(left, 440, 84, 75, 0xFFD400, 1);
                if (!chosen) foreach (var t in tickers) t.Draw(Hud, left);
            }
            DrawAt(card, left, 0);
            if (chosen) return;
            DrawAt(glowDark, left, 0);
            DrawAt(glow, left, 0);
        }

        private void BeatCard()
        {
            int pulse = ++pulses;
            float high = Gunman ? 1 : 0.8f, low = Gunman ? 1 : 0.6f;
            Tween(16 / 24f, Ease.Named("quartOut"), p => { if (pulse == pulses) glow.Alpha = high * (1 - p); });
            Tween(18 / 24f, Ease.Named("quartOut"), p => { if (pulse == pulses) glowDark.Alpha = low * p; });
        }

        private void RollCard(float dt)
        {
            rolled += dt * rollSpeed;
            card.Update(dt);
            if (!Gunman) return;
            weapons.Update(dt);
            if (!weapons.AnimFinished) return;
            float at = rolled * 220 % (weapons.FrameW + 20);
            string now = at > 500 && at < 700 ? "sniper" : at > 700 && at < 1300 ? "rifle" : at > 1450 && at < 2000 ? "rocket launcher" : at < 300 ? "uzi" : null;
            if (now != null && weapons.AnimName != now) weapons.Play(now, true);
        }

        private void Ready()
        {
            ready = true;
            pink.Tint(Gunman ? 0x98A2F3u : 0xFFD863u);
            orange.Visible = dad.Visible = true;
            Tween(0.6f, Ease.Named("quartOut"), p => levelIn = -300 + 390 * p);
            ShowAlbum(true);
        }

        private bool Fits(string id)
        {
            string f = Filters[filter], name = Song.NameOf(id).ToUpperInvariant();
            if (!Song.HasDifficulty(id, difficulty)) return false;
            if (f == "ALL") return true;
            if (f == "fav") return Save.Favorites.Contains(id);
            return f == "#" ? name[0] < 'A' || name[0] > 'Z' : name[0] >= f[0] && name[0] <= f[f.Length - 1];
        }

        private void Fill()
        {
            var old = capsules.ToDictionary(c => c.Id ?? "");
            capsules.Clear();
            foreach (var id in new string[] { null }.Concat(songs.Where(Fits)))
            {
                Capsule c;
                if (!old.TryGetValue(id ?? "", out c))
                {
                    string name = id == null ? "Random" : Song.NameOf(id), image = id == null ? null : IconOf(id);
                    c = new Capsule { Id = id, Title = new Text(0, 0, name, 32, "5by7"), Glow = new Text(0, 0, name, 32, "5by7") { Color = glowColor } };
                    while (c.Title.Width > 250) c.Title.Size = c.Glow.Size = c.Title.Size - 1;
                    if (image != null) c.Icon = Face(image);
                    c.IsNew = id != null && id.Contains("@") && !Enumerable.Range(0, 3).Any(d => Highscore.Mark(id, d) > 0 || Highscore.Get(id, d) > 0);
                }
                capsules.Add(c);
            }
            selected = Math.Max(0, capsules.FindIndex(c => c.Id == remembered));
            if (selected == 0 && remembered != null && capsules.Count > 1) selected = 1;
            Move(0);
        }

        public static Sprite Face(string image)
        {
            var s = new Sprite { Smooth = false };
            if (Platform.I.Has("assets/images/" + image + ".xml")) { s.SetAtlas(Assets.Sparrow(image)); s.AddByPrefix("idle", "idle0", 10).Play("idle"); }
            else s.Load(image);
            if (s.SheetFrames.Any(f => f.Name.StartsWith("confirm0"))) s.AddByPrefix("confirm", "confirm0", 10, false).AddByPrefix("hold", "confirm-hold0", 10);
            s.ScaleX = s.ScaleY = 2;
            s.OriginX = image.Contains("parents") ? 140 : 100;
            return s;
        }

        private void Move(int by)
        {
            if (by != 0) Assets.Play("scrollMenu", 0.4f);
            selected = (selected + by + capsules.Count) % capsules.Count;
            remembered = capsules[selected].Id;
            for (int i = 0; i < capsules.Count; i++)
            {
                int away = i + 1 - selected;
                capsules[i].ToY = away * Gap + 120 - (i + 1 < selected ? 100 : 0);
                capsules[i].ToX = 270 + 60 * (float)Math.Sin(away);
                if (capsules[i].Y == 0) capsules[i].Y = capsules[i].ToY;
            }
            previewIn = 0.15f;
            if (ready) ShowAlbum(false);
        }

        private void ChangeDifficulty(int by)
        {
            string id = capsules[selected].Id;
            do difficulty = (difficulty + by + 5) % 5; while (id == null ? !songs.Any(s => Song.HasDifficulty(s, difficulty)) : !Song.HasDifficulty(id, difficulty));
            Assets.Play("scrollMenu", 0.4f);
            arrowWay = by;
            nudge = 2 / 24f;
            Fill();
        }

        private void ChangeFilter(int by)
        {
            filter = (filter + by + Filters.Length) % Filters.Length;
            letterWay = by;
            letterMove = 4 / 24f;
            Assets.Play("scrollMenu", 0.4f);
            ShowLetters();
            Fill();
            if (remembered == null && capsules.Count > 1) Move(1);
        }

        private void ShowLetters()
        {
            for (int i = 0; i < 5; i++)
            {
                letters[i].Play(Filters[(filter - 2 + i + Filters.Length) % Filters.Length], true);
                if (i != 2) letters[i].PauseAnim();
            }
        }

        private void ShowAlbum(bool first)
        {
            string id = capsules[selected].Id, now = id == null ? null : Song.AlbumOf(id, difficulty);
            ShowRating(id == null ? 0 : Song.RatingOf(id, difficulty));
            if (now == albumId && !first) return;
            bool fresh = first || albumId == null;
            albumId = now;
            if (now == null) return;
            if (!Platform.I.Has("assets/data/ui/freeplay/albums/" + now + ".json")) now = "volume1";
            var j = Library.Json("ui/freeplay/albums/" + now);
            string art = Library.Path((string)j["albumArtAsset"]);
            if (Platform.I.Has("assets/images/" + art + ".png")) album.Skin = Assets.Image(art);
            title = Picture(Library.Path((string)j["albumTitleAsset"]));
            album.Visible = true;
            album.Play(fresh ? "intro" : "switch", true);
            if (fresh) starsIn = 0.75f;
            if (title != null && title.HasAnim("switch")) title.Play("switch", true);
        }

        private void ShowRating(int now)
        {
            if (now == rating) return;
            rating = now;
            stars.Play(now <= 0 ? "none" : (Math.Min(now, 15) - 1).ToString(), true);
        }

        private Sprite Picture(string image)
        {
            Sprite s;
            if (image == null || !Platform.I.Has("assets/images/" + image + ".png")) return null;
            if (covers.TryGetValue(image, out s)) return s;
            s = new Sprite(925, 500);
            if (Platform.I.Has("assets/images/" + image + ".xml"))
            {
                s.SetAtlas(Assets.Sparrow(image));
                s.AddByPrefix("idle", "idle0", 24).AddByPrefix("switch", "switch0", 24, false).Play("idle");
            }
            else s.Load(image);
            return covers[image] = s;
        }

        private void Preview()
        {
            string id = capsules[selected].Id, song = id == null ? "assets/music/freeplayRandom.ogg" : Song.InstOf(id, difficulty);
            if (song == playing) return;
            playing = song;
            Music.Play(song, 0);
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            if (dj != null) dj.Update(dt);
            if (stand != null) stand.Update(dt);
            if ((beatIn -= dt) <= 0)
            {
                string now = capsules[selected].Id;
                beatIn += 60 / (now == null ? 102 : (float)Song.BpmOf(now, difficulty));
                beats++;
                if (stand != null) stand.Beat(beats);
                if (ready && !chosen) BeatCard();
            }
            if (previewIn > 0 && !leaving && !chosen && (previewIn -= dt) <= 0) Preview();
            if (Music.Active && Music.Volume < 0.7f && !chosen) Music.Volume += 0.4f * dt;
            foreach (var t in tickers) t.Update(dt);
            foreach (var s in new[] { on, off, heart, highscore, leftArrow, rightArrow, album, title, stars, shine, levels[difficulty] }.Concat(digits).Concat(letters)) if (s != null) s.Update(dt);
            foreach (var f in flames) { f.Update(dt); if (f.AnimFinished) f.Play("go", true, 2); }
            if (album.AnimFinished && albumId != null) album.Play("idle");
            if (title != null && title.AnimFinished && title.AnimName == "switch") title.Play("idle");
            if (starsIn > 0) starsIn -= dt;
            if ((shineIn -= dt) <= 0) { shineIn = Util.Float(1.2f, 4.5f); shineX = Util.Float(-20, 3); shineY = Util.Float(-29, 4); shine.Play("idle", true); }
            RollCard(dt);
            if ((sparkleIn -= dt) <= 0) { sparkleIn = Util.Float(20, 60); highscore.Play("idle", true); }
            nudge -= dt;
            letterMove -= dt;

            for (int i = 0; i < capsules.Count; i++)
            {
                var c = capsules[i];
                if (!leaving) { c.X = Util.Lerp(c.X, c.ToX, Util.PerFrame(0.3f, dt)); c.Y = Util.Lerp(c.Y, c.ToY, Util.PerFrame(0.4f, dt)); }
                if (c.Icon != null) c.Icon.Update(dt);
            }
            string id = capsules[selected].Id;
            float k = Util.PerFrame(0.15f, dt);
            shownScore = Util.Lerp(shownScore, id == null ? 0 : Highscore.Get(id, difficulty), k);
            shownClear = Util.Lerp(shownClear, id == null ? 0 : Highscore.Clear(id, difficulty), k);
            int n = (int)Math.Round(shownScore);
            for (int i = 6; i >= 0; i--, n /= 10)
            {
                if (digits[i].AnimName != Words[n % 10]) digits[i].Play(Words[n % 10]);
                digits[i].UpdateHitbox();
                if (n % 10 == 1) digits[i].OffsetX -= 15;
            }
            sparks.Update(dt);
            fresh.Update(dt);
            if (climb != null && !landed) { Rise(dt); return; }
            if (insts != null) { PickInst(dt); return; }
            if (!leaving && !chosen) ReadKeys(dt);
        }

        private void ReadKeys(float dt)
        {
            int way = (Keys.Held(Key.Down) ? 1 : 0) - (Keys.Held(Key.Up) ? 1 : 0);
            if (Keys.Pressed(Key.Up) || Keys.Pressed(Key.Down)) { held = 0; Move(way == 0 ? 1 : way); }
            else if (way != 0 && (held += dt) > 0.6f) { held -= 0.07f; Move(way); }
            else if (way == 0) held = 0;
            if (way != 0 || Keys.Held(Key.Left) || Keys.Held(Key.Right)) dj?.Wake();
            if (Keys.Pressed(Key.Left)) ChangeDifficulty(-1);
            if (Keys.Pressed(Key.Right)) ChangeDifficulty(1);
            if (Keys.Pressed(Key.PageLeft)) ChangeFilter(-1);
            if (Keys.Pressed(Key.PageRight)) ChangeFilter(1);
            if (Keys.Pressed(Key.Favorite) && capsules[selected].Id != null) Favorite(capsules[selected]);
            if (Keys.Pressed(Key.Switch))
            {
                leaving = true;
                Assets.Play("confirmMenu", 0.6f);
                Music.Fade(1.2f, Music.Volume, 0);
                float wait = dj == null ? 0.25f : dj.ToSelect();
                After(wait, () =>
                {
                    Tween(0.8f, Ease.Linear, p => rollSpeed = 1 - p);
                    Tween(0.8f, Ease.Named("backIn"), p => { lift = p; gradientY = 720 * (1 - p); }, 0.1f);
                    Tween(0.8f, Ease.Named("quadIn"), p => dark = p);
                });
                After(wait + 0.9f, () => Game.SwitchTo(new CharacterState()));
            }
            else if (Keys.Pressed(Key.Back)) Leave();
            else if (Keys.Pressed(Key.Accept) || Keys.Pressed(Key.Start)) Choose();
        }

        private void Favorite(Capsule c)
        {
            if (!Save.Favorites.Remove(c.Id)) { Save.Favorites.Add(c.Id); heart.Play("idle", true); }
            Save.Write();
            Assets.Play("scrollMenu", 0.4f);
            Tween(0.4f, Ease.Named("elasticOut"), p => c.Spin = 360 * p, 0, () => c.Spin = 0);
        }

        private void Leave()
        {
            leaving = true;
            dj?.StopTv();
            Assets.Play("cancelMenu");
            Tween(0.5f, Ease.Named("expoIn"), p => leave = p);
            After(0.1f, () => { Music.Menu(0); Game.SwitchTo(new MainMenuState()); });
        }

        private void Rise(float dt)
        {
            climbTime += dt;
            int rank = Rank.Of(climb.New);
            if (!slammed && climbTime > 0.6f)
            {
                slammed = true;
                Assets.Play("ranks/rankin" + (rank == 0 ? "bad" : rank > 3 ? "perfect" : "normal"));
                Util.Rumble(1, 0.25f);
                sparks.Visible = climb.Old > 0;
                sparks.Play("idle", true);
                After(0.7f, () => Assets.Play("ranks/" + new[] { "loss", "good", "great", "excellent", "perfect", "perfect" }[rank]));
            }
            if (sparks.AnimFinished) sparks.Visible = false;
            if (climbTime > 2.2f) landed = true;
        }

        private void DrawClimb()
        {
            float fly = Math.Max(0, Math.Min(1, (climbTime - 1.7f) / 0.5f)), ease = Ease.Named("quintInOut")(fly), hit = climbTime - 0.6f;
            Util.Rect(0, 0, Game.Width, Game.Height, 0, 1 - ease);
            var c = capsules[selected];
            float x = c.X, y = c.Y, shake = hit > 0 && hit < 0.4f ? (0.4f - hit) * 30 : 0;
            c.X = Util.Lerp(334, x, ease) + Util.Float(-shake, shake);
            c.Y = Util.Lerp(293, y, ease) + Util.Float(-shake, shake);
            Hud.Zoom = Util.Lerp(hit < 0 ? 1.8f : 1.5f - 0.2f * Math.Max(0, 1 - hit / 0.3f), 1, ease);
            DrawCapsule(c, true);
            if (sparks.Visible) sparks.DrawAt(Hud, c.X + 455 - sparks.FrameW / 2f, c.Y + 70 - sparks.FrameH / 2f, 1);
            Hud.Zoom = 1;
            c.X = x; c.Y = y;
        }

        private void PickInst(float dt)
        {
            foreach (var s in new[] { box, boxLeft, boxRight }) s.Update(dt);
            if (box.AnimName == "open" && box.AnimFinished) box.Play("idle");
            int by = (Keys.Pressed(Key.Right) ? 1 : 0) - (Keys.Pressed(Key.Left) ? 1 : 0);
            if (by != 0) { inst = (inst + by + insts.Count) % insts.Count; Assets.Play("scrollMenu", 0.4f); }
            if (Keys.Pressed(Key.Back)) { insts = null; Assets.Play("cancelMenu"); return; }
            if (!Keys.Pressed(Key.Accept) && !Keys.Pressed(Key.Start)) return;
            string pick = insts[inst];
            insts = null;
            Begin(pick);
        }

        private void DrawInst()
        {
            var c = capsules[selected];
            float x = c.X + 175, y = c.Y + 115, wide = box.FrameW;
            box.DrawAt(Hud, x, y, 1);
            boxLeft.DrawAt(Hud, x + 4, y + 30, 1);
            boxRight.DrawAt(Hud, x + wide - boxRight.Width - 4, y + 30, 1);
            boxTitle.X = x + (wide - boxTitle.Width) / 2; boxTitle.Y = y + 5;
            boxName.Value = insts[inst] == "" ? "Default" : char.ToUpperInvariant(insts[inst][0]) + insts[inst].Substring(1);
            boxName.X = x + (wide - boxName.Width) / 2; boxName.Y = y + 36;
            boxTitle.Draw(Hud);
            boxName.Draw(Hud);
        }

        private void Choose()
        {
            if (capsules.Count == 1) { Assets.Play("cancelMenu"); return; }
            if (selected == 0) { selected = Util.Int(1, capsules.Count - 1); Move(0); }
            var list = Song.Insts(capsules[selected].Id, difficulty);
            if (list.Count == 0) { Begin(""); return; }
            list.Insert(0, "");
            insts = list;
            inst = 0;
            box.Play("open", true);
            Assets.Play("scrollMenu", 0.4f);
        }

        private void Begin(string other)
        {
            chosen = true;
            dj?.StopTv();
            dj?.Confirm();
            card.Visible = true;
            card.Play("go", true);
            var face = capsules[selected].Icon;
            if (face != null && face.HasAnim("confirm")) { face.Play("confirm"); After(0.4f, () => face.Play("hold")); }
            if (stand != null) foreach (var a in new[] { "cheer", "hey", "singUP" }.Where(a => stand.HasAnim(a)).Take(1)) stand.PlayAnim(a, true, true);
            Assets.Play("confirmMenu");
            Util.MenuRumble();
            PlayState.StoryMode = false;
            PlayState.DropHelp();
            var song = Song.Load(capsules[selected].Id, difficulty);
            if (other != "") song.OtherInst = "assets/songs/" + song.Key + "/Inst-" + other + ".ogg";
            After(1, () => { Music.Stop(); Game.SwitchTo(new PlayState(song)); });
        }

        private void DrawAt(Sprite s, float dx, float dy) { if (s != null) s.DrawAt(Hud, dx, dy, s.Alpha); }

        private void DrawCapsule(Capsule c, bool now)
        {
            float x = c.X + leave * leave * Game.Width, y = c.Y - 250 * lift;
            if (y < -150 || y > Game.Height + 20) return;
            var back = now ? on : off;
            back.Angle = c.Spin;
            back.DrawAt(Hud, x + (now ? 0 : 5), y, 1);
            if (c.Spin != 0) return;
            c.Title.X = x + 159; c.Title.Y = y + 45;
            c.Title.Alpha = now ? 1 : 0.6f;
            if (now)
            {
                c.Glow.Alpha = 0.35f;
                foreach (var at in new[] { new[] { -2, 0 }, new[] { 2, 0 }, new[] { 0, -2 }, new[] { 0, 2 }, new[] { -1, -1 }, new[] { 1, 1 } })
                {
                    c.Glow.X = c.Title.X + at[0]; c.Glow.Y = c.Title.Y + at[1];
                    c.Glow.Draw(Hud);
                }
            }
            c.Title.Draw(Hud);
            if (c.Icon != null) c.Icon.DrawAt(Hud, x + 160, y + 35, 1);
            if (c.Id == null) return;
            int mark = Highscore.Mark(c.Id, difficulty);
            float grow = 1;
            if (climb != null && !landed && now)
            {
                float hit = climbTime - 0.5f;
                mark = hit > 0 ? climb.New : climb.Old;
                if (hit > 0 && hit < 0.1f) grow = Util.Lerp(20, 1, hit * 10);
            }
            if (c.IsNew) fresh.DrawAt(Hud, x + 454, y + 9, 1);
            if (Save.Favorites.Contains(c.Id)) heart.DrawAt(Hud, x + (mark > 0 ? 370 : 405), y + 40, 1);
            if (mark > 0) { int r = Rank.Of(mark); badge.Play(r.ToString()); badge.ScaleX = badge.ScaleY = 0.9f * grow; badge.DrawAt(Hud, x + 420 - badge.FrameW * 0.45f * (grow - 1), y + 41 + (r == 1 || r == 2 ? 8 : 0) - badge.FrameH * 0.45f * (grow - 1), 1); if (r == 5) shine.DrawAt(Hud, x + 420 + shineX, y + 41 + shineY, 0.7f); }
            DrawSmall(c, x, y);
        }

        private void DrawNumber(Sprite set, int n, float x, float y) { set.Play(Words[n]); set.DrawAt(Hud, x, y, 1); }

        private void DrawSmall(Capsule c, float x, float y)
        {
            if (c.Level != difficulty) { c.Level = difficulty; c.Bpm = (int)Song.BpmOf(c.Id, difficulty); c.Rating = Song.RatingOf(c.Id, difficulty); }
            bpmText.DrawAt(Hud, x + 146, y + 88, 1);
            ratingText.DrawAt(Hud, x + 420, y + 88, 1);
            DrawNumber(large, c.Rating / 10 % 10, x + 466, y + 32);
            DrawNumber(large, c.Rating % 10, x + 496, y + 32);
            float at = x + (c.Bpm / 100 == 1 ? 186 : 191) - (c.Bpm / 10 % 10 == 1 ? 4 : 0);
            DrawNumber(small, c.Bpm / 100 % 10, at, y + 88.5f);
            DrawNumber(small, c.Bpm / 10 % 10, at + 11, y + 88.5f);
            DrawNumber(small, c.Bpm % 10, at + 22, y + 88.5f);
            if (c.Week == 0) c.Week = WeekOf(c.Id);
            if (c.Week < 0) return;
            bool end = c.Week >= 100;
            weekText.Play(end ? "WEEKEND" : "WEEK");
            weekText.DrawAt(Hud, x + 295, y + 88, 1);
            DrawNumber(small, c.Week % 100, x + (end ? 390 : 355), y + 88.5f);
        }

        private static int WeekOf(string id)
        {
            string key = id.Split('@')[0];
            var level = Library.Levels.FirstOrDefault(l => l.Songs.Contains(key));
            int n;
            if (level == null) return -1;
            if (level.Id.StartsWith("weekend") && int.TryParse(level.Id.Substring(7), out n) && n < 10) return 100 + n;
            return level.Id.StartsWith("week") && int.TryParse(level.Id.Substring(4), out n) && n < 10 && n > 0 ? n : -1;
        }

        public override void Draw()
        {
            float left = pinkIn - leave * pink.Width, right = leave * 900, up = -leave * 140 - lift * 300;
            Util.Rect(0, 0, Game.Width, Game.Height, 0, 1);
            DrawAt(pink, left, 0);
            if (ready) DrawCard(left);
            DrawAt(dj, left * 1.6f, -175 * lift);
            DrawAt(stand, left * 1.6f, -175 * lift);
            DrawAt(shade, dad.X + shadeIn + right, 0);
            Util.Rect(dad.X + shadeIn + right + dad.Width, 0, Game.Width, Game.Height, 0, 1);
            DrawAt(dad, right, 0);
            for (int i = 0; i < capsules.Count; i++) if (i != selected) DrawCapsule(capsules[i], false);
            if (climb == null || landed) DrawCapsule(capsules[selected], true);
            if (insts != null) DrawInst();
            var level = levels[difficulty];
            level.X = levelIn - leave * 390;
            level.DrawAt(Hud, 0, (nudge > 0 ? -5 : 0) + up, nudge > 0 ? 0.5f : 1);
            if (albumId != null && ready)
            {
                DrawAt(album, right, -175 * lift);
                if (starsIn <= 0) { for (int i = 0; i < Math.Min(5, rating - 10); i++) DrawAt(flames[i], right, -175 * lift); DrawAt(stars, right, -175 * lift); DrawAt(title, right, -190 * lift); }
            }
            Util.Rect(0, topIn + up, Game.Width, 64, 0, 1);
            if (!ready) { DrawDark(); return; }
            heading.Y = ost.Y = 8 + up;
            heading.Draw(Hud); ost.Draw(Hud);
            DrawAt(highscore, right, -300 * lift);
            foreach (var d in digits) DrawAt(d, right, -300 * lift);
            DrawAt(clearBox, right, -300 * lift);
            string percent = ((int)Math.Round(shownClear)).ToString();
            float x = 1185 - (percent.Length == 3 ? 10 : percent.Length == 1 ? -24 : 0);
            for (int i = 0; i < percent.Length; i++)
            {
                clear[i].Play(percent[i].ToString());
                clear[i].DrawAt(Hud, x + right, -300 * lift, 1);
                x += clear[i].FrameW;
            }
            foreach (var a in new[] { leftArrow, rightArrow })
            {
                bool hit = nudge > 0 && (a == rightArrow) == (arrowWay > 0);
                a.ScaleX = a.ScaleY = hit ? 0.5f : 1;
                a.DrawAt(Hud, -leave * 400, (hit ? 5 : 0) + up, 1);
            }
            float shift = letterMove <= 0 ? 0 : new[] { 0f, -2, 22, 10 }[Math.Min(3, (int)(letterMove * 24))] * letterWay;
            foreach (var g in gaps) DrawAt(g, shift, up);
            foreach (var l in letters) DrawAt(l, shift, up);
            DrawAt(prev, letterMove > 0 && letterWay < 0 ? 3 : 0, up);
            DrawAt(next, letterMove > 0 && letterWay > 0 ? -3 : 0, up);
            DrawDark();
        }

        private void DrawDark()
        {
            if (climb != null && !landed) DrawClimb();
            if (gradientY < 720) gradient.DrawAt(Hud, 0, gradientY, 1);
            if (dark > 0) Util.Rect(0, 0, Game.Width, Game.Height, 0x02040C, Math.Min(1, dark));
        }
    }
}

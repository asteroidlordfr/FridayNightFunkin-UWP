using System;
using System.Collections.Generic;
using System.Linq;

namespace FNF
{
    public class TiledSky : IThing
    {
        private readonly Sprite tile;
        private readonly float left, speed;
        private float moved;
        public TiledSky(string image, float x, float y, float scale, float scroll, float speed)
        {
            tile = new Sprite(x, y, image).Scroll(scroll);
            tile.ScaleX = tile.ScaleY = scale;
            tile.UpdateHitbox();
            left = x;
            this.speed = speed * scale;
        }
        public void Update(float dt) { moved = (moved + speed * dt) % tile.Width; }
        public void Draw(Camera cam)
        {
            for (float x = left - tile.Width - moved; x < left + 3200; x += tile.Width) { tile.X = x; tile.Draw(cam); }
        }
    }

    public class Rain : IThing
    {
        private readonly Sprite drop = new Sprite(0, 0, "gen/white").Scroll(0);
        private readonly float[] x = new float[90], y = new float[90], speed = new float[90];
        public float Amount, Time, Strength, Speed = 1, Size = 3.6f;
        public uint Color = 0xA8ADB5;

        public Rain()
        {
            drop.Tint(0x8FA3CF);
            drop.Angle = 11;
            for (int i = 0; i < x.Length; i++) { x[i] = Util.Float(-50, Game.Width + 150); y[i] = Util.Float(-80, Game.Height); speed[i] = Util.Float(1500, 2200); }
        }

        public void Update(float dt)
        {
            Time += dt * Speed;
            for (int i = 0; i < x.Length; i++)
            {
                y[i] += speed[i] * dt;
                x[i] -= speed[i] * dt * 0.19f;
                if (y[i] > Game.Height) { y[i] = Util.Float(-160, -80); x[i] = Util.Float(-50, Game.Width + 200); }
            }
        }

        public void Draw(Camera cam)
        {
            for (int i = 0; i < Amount * x.Length; i++)
            {
                drop.X = x[i]; drop.Y = y[i];
                drop.ScaleX = 2 / (float)drop.FrameW;
                drop.ScaleY = speed[i] / 28 / drop.FrameH;
                drop.Alpha = 0.35f;
                drop.Draw(cam);
            }
        }
    }

    public class SprayCan : Sprite
    {
        private readonly Action<SprayCan> burst;
        public SprayCan(float x, float y, Action<SprayCan> burst) : base(x, y)
        {
            this.burst = burst;
            SetPuppet(Puppet.Load("spraycanAtlas"));
            AddLabel("start", "Can Start", 24, false); AddLabel("shot", "Can Shot", 24, false); AddLabel("hit", "Hit Pico", 24, false);
            Play("start");
        }
        public SprayCan Shoot() { Play("shot", true); return this; }
        public bool Flying { get { return AnimName == "start"; } }
        public override void Update(float dt)
        {
            base.Update(dt);
            if (!AnimFinished) return;
            if (AnimName == "start") { Play("hit"); return; }
            if (AnimName == "hit") burst(this);
            Dead = true;
        }
    }

    public class OneShot : Sprite
    {
        public OneShot(float x, float y, string sheet, string prefix) : base(x, y)
        {
            SetAtlas(Assets.Sparrow(sheet));
            AddByPrefix("idle", prefix, 24, false).Play("idle");
        }
        public override void Update(float dt) { base.Update(dt); if (AnimFinished) Dead = true; }
    }

    public partial class PlayState
    {
        private static readonly string[] CanImages = { "spraycanAtlas/spritemap1", "spraypaintExplosionEZ" };
        private static readonly string[] AbotImages = { "characters/abot/abotSystem/spritemap1", "characters/abot/systemEyes/spritemap1", "characters/abot/stereoBG", "aBotViz" };
        private static readonly string[] StreetSounds = { "Darnell_Lighter", "Kick_Can_UP", "Kick_Can_FORWARD", "Gun_Prep", "Pico_Bonk", "shot1", "shot2", "shot3", "shot4" };
        private readonly List<SprayCan> cans = new List<SprayCan>();
        private Sprite abot, pupil;
        private readonly Sprite[] bars = new Sprite[7];
        private Rain rain;
        private int knife;
        private bool lookingLeft, lightsStop, carWaiting, carFree = true, car2Free = true, punchSwap, punchSwapDad, noUppercut;
        private int lastLight, lightWait = 8;
        private float stormIn = 3, shake, shakeTime, darkFor;

        private bool Blazin { get { return song.Key == "blazin"; } }

        private IEnumerable<string> WeekendImages()
        {
            var l = new List<string>();
            if (GfName.StartsWith("nene")) l.AddRange(AbotImages);
            if (HasFilm && song.Key == "darnell") l.Add("wked1_cutscene_1_can");
            if (stage == "phillyStreets") { l.AddRange(CanImages); l.Add("phillyStreets/phillySkybox"); }
            if (stage == "phillyBlazin") l.Add("phillyBlazin/skyBlur");
            if (song.Player.StartsWith("pico") && !Blazin) { l.AddRange(GameOver.PicoImages); if (song.Player == "pico-christmas") l.Add(GameOver.XmasKnife); }
            return l;
        }

        private void WeekendSounds()
        {
            if (song.Key == "2hot" || (HasFilm && song.Key == "darnell")) foreach (var s in StreetSounds) Assets.Load(s);
            if (Blazin) for (int i = 1; i < 4; i++) Assets.Load("Lightning" + i);
        }

        private void BuildWeekend()
        {
            if (GfName.StartsWith("nene")) BuildAbot();
            if (stage.StartsWith("philly") && !stage.StartsWith("phillyTrain")) rain = new Rain();
            if (stage == "phillyStreets")
            {
                Layer(10, new TiledSky("phillyStreets/phillySkybox", -139, -375, 0.85f, 0.1f, 22));
                foreach (var name in new[] { "phillyHighwayLights_lightmap", "phillyTraffic_lightmap" }) { props[name].Glow = true; props[name].Alpha = 0.6f; }
                foreach (var name in new[] { "phillyCars", "phillyCars2" }) { props[name].X = 1200; props[name].Y = 818; }
                props["phillyTraffic"].Play("togreen");
            }
            if (stage != "phillyBlazin") return;
            Layer(10, new TiledSky("phillyBlazin/skyBlur", -500, -120, 1, 0, 35));
            foreach (var name in new[] { "skyAdditive", "additionalLighten" }) props[name].Glow = true;
            foreach (var name in new[] { "skyAdditive", "additionalLighten", "lightning", "foregroundMultiply" }) props[name].Visible = false;
            dad.Tint(0xDEDEDE); bf.Tint(0xDEDEDE); gf.Tint(0x888888); abot.Tint(0x888888);
        }

        private static Sprite MakePuppet(string sheet, float x, float y)
        {
            var s = new Sprite(x, y);
            s.SetPuppet(Puppet.Load(sheet));
            return s;
        }

        private void BuildAbot()
        {
            int z = layout.Girlfriend.Z;
            abot = MakePuppet("characters/abot/abotSystem", gf.X - 100, gf.Y + 216);
            abot.AddLabel("all", "", 24, false);
            abot.Play("all");
            pupil = MakePuppet("characters/abot/systemEyes", gf.X - 607, gf.Y - 276);
            pupil.AddPoses("left", 0, 17, 24, false); pupil.AddPoses("right", 17, 14, 24, false);
            pupil.Play("left");
            var eyes = new Sprite(abot.X + 40, abot.Y + 250, "gen/white");
            eyes.ScaleX = 160 / eyes.Width; eyes.ScaleY = 60 / eyes.Height;
            eyes.UpdateHitbox();
            Layer(z - 20, eyes);
            Layer(z - 18, new Sprite(abot.X + 150, abot.Y + 30, "characters/abot/stereoBG"));
            Layer(z - 15, pupil);
            float barX = gf.X + 100, barY = gf.Y + 300;
            float[] stepX = { 0, 59, 56, 66, 54, 52, 51 }, stepY = { 0, -8, -3.5f, -0.4f, 0.5f, 4.7f, 7 };
            for (int i = 0; i < 7; i++)
            {
                bars[i] = new Sprite(barX += stepX[i], barY += stepY[i]);
                bars[i].SetAtlas(Assets.Sparrow("aBotViz"));
                bars[i].AddByPrefix("bar", "viz" + (i + 1), 0).Play("bar");
                bars[i].SetFrame(5);
                Layer(z - 11, bars[i]);
            }
            Layer(z - 10, abot);
            if (GfName == "nene-dark") foreach (var s in new[] { abot, eyes, pupil }) s.Tint(0x555566);
        }

        private void Look(bool left)
        {
            if (pupil == null || lookingLeft == left) return;
            lookingLeft = left;
            pupil.Play(left ? "left" : "right", true);
        }

        private void UpdateWeekend(float dt)
        {
            if (shakeTime > 0) shakeTime -= dt;
            if (rain != null)
            {
                float end = song.Notes.Count > 0 ? (float)song.Notes[song.Notes.Count - 1].Time : 1, gone = Math.Max(0, Math.Min(1, (float)position / end));
                rain.Amount = Blazin ? 1 : song.Key == "darnell" ? 0.25f * gone : song.Key == "lit-up" ? 0.25f + 0.25f * gone : 0.5f + 0.5f * gone;
                rain.Strength = Blazin ? 0.5f : (stage.EndsWith("Erect") ? 0.1f : 1) * (song.Key == "darnell" ? 0.1f * gone : song.Key == "lit-up" ? 0.1f + 0.1f * gone : 0.2f + 0.2f * gone);
                if (Blazin) rain.Speed = Util.Lerp(rain.Speed, 0.02f, Util.PerFrame(0.05f, dt));
                rain.Update(dt);
            }
            if (abot != null) { MoveBars(dt); if (!Blazin) Knife(); }
            if (darkFor > 0)
            {
                darkFor -= dt;
                float light = darkFor <= 0 ? 1 : Util.Lerp(1, 0.13f, darkFor / 1.4f);
                foreach (var p in props.Values) p.R = p.G = p.B = light;
            }
            if (song.Key == "2hot")
                foreach (var n in notes)
                {
                    double wait = n.Kind == "weekend-1-lightcan" ? 65 : n.Kind == "weekend-1-kickcan" ? 50 : n.Kind == "weekend-1-kneecan" ? 22 : 0;
                    if (wait == 0 || n.Heard || n.Time - position > wait) continue;
                    n.Heard = true;
                    Assets.Play(wait == 65 ? "Darnell_Lighter" : wait == 50 ? "Kick_Can_UP" : "Kick_Can_FORWARD");
                }
            if (Blazin && songPlaying && !ending && (stormIn -= dt) <= 0) { stormIn = Util.Float(7, 15); Storm(); }
        }

        private void Storm()
        {
            Sprite sky = props["skyAdditive"], bolt = props["lightning"], glow = props["additionalLighten"];
            sky.Visible = bolt.Visible = true;
            glow.Visible = Options.Flashing;
            bolt.Play("strike", true);
            bolt.X = Util.Chance(65) ? Util.Int(-250, 280) : Util.Int(780, 900);
            Tween(1.5f, Ease.Linear, p => sky.Alpha = 0.7f * (1 - p), 0, () => sky.Visible = bolt.Visible = glow.Visible = false);
            Tween(0.3f, Ease.Linear, p =>
            {
                glow.Alpha = 0.3f * (1 - p);
                bf.R = bf.G = bf.B = dad.R = dad.G = dad.B = 0.376f + 0.494f * p;
                gf.R = gf.G = gf.B = 0.376f + 0.157f * p;
            });
            Assets.Play("Lightning" + Util.Int(1, 3));
        }

        private void MoveBars(float dt)
        {
            float level = songPlaying && audio != null ? Math.Min(1, audio.Level * 1.2f) : 0;
            for (int i = 0; i < bars.Length; i++)
            {
                float wave = 0.6f + 0.4f * (float)Math.Sin(position / 1000 * (7 + i * 1.7f) + i * 2);
                int frame = 5 - (int)Math.Round(5 * level * wave);
                bars[i].SetFrame(Math.Max(0, Math.Min(5, frame)));
            }
        }

        private void Knife()
        {
            bool low = health <= 0.5f;
            if (knife == 0 && low && started) { knife = -1; gf.Busy = true; }
            else if (knife == -1 && gf.AnimFinished) { knife = 1; gf.PlayAnim("raiseKnife", true); }
            else if (knife == 1 && gf.AnimFinished) knife = 2;
            else if (knife == 2 && !low) { knife = 3; gf.PlayAnim("lowerKnife", true); }
            else if (knife == 2 && gf.AnimFinished && Util.Chance(1)) gf.PlayAnim("idleKnife", true);
            else if (knife == 3 && gf.AnimFinished) { knife = 0; gf.Busy = false; gf.Dance(true); }
        }

        private void Pan(float x, float y, float seconds, Func<float, float> ease)
        {
            float fromX = Cam.ScrollX + Game.Width / 2f, fromY = Cam.ScrollY + Game.Height / 2f;
            Tween(Math.Max(0.001f, seconds), ease, p =>
            {
                Cam.TargetX = fromX + (x - fromX) * p;
                Cam.TargetY = fromY + (y - fromY) * p;
                Cam.FocusOn(Cam.TargetX, Cam.TargetY);
            });
        }

        private void CanCutscene()
        {
            const float wait = 2;
            Hud.Visible = false;
            var black = new Cover(0);
            World.Add(black);
            var pile = props["spraycanPile"];
            var can = new Sprite(pile.X + 30, pile.Y - 320) { Visible = false };
            can.SetAtlas(Assets.Sparrow("wked1_cutscene_1_can"));
            can.AddByPrefix("forward", "can kick quick0", 24, false).AddByPrefix("up", "can kicked up0", 24, false);
            World.Insert(Math.Max(0, World.IndexOf(pile)), can);
            bf.PlayAnim("intro1", true, true);
            Cam.Zoom = 1.3f;
            Cam.TargetX = bf.FocusX + 250; Cam.TargetY = bf.FocusY;
            Cam.FocusOn(Cam.TargetX, Cam.TargetY);
            After(0.7f, () => Music.Play("assets/music/darnellCanCutscene.ogg"));
            Tween(2, Ease.Linear, p => black.Alpha = 1 - p, 1);
            After(0.357f, () => { foreach (var c in new[] { dad, gf }) if (c.AnimFinished && c.AnimName != "lightCan") c.Dance(true); }, 26);
            After(wait, () =>
            {
                Pan(dad.FocusX + 100, dad.FocusY, 2.5f, Ease.QuadInOut);
                Tween(2.5f, Ease.QuadInOut, p => Cam.Zoom = 1.3f - 0.64f * p);
            });
            After(wait + 3, () => { dad.PlayAnim("lightCan", true, true); Assets.Play("Darnell_Lighter"); });
            After(wait + 4, () => { bf.PlayAnim("cock", true, true); Pan(dad.FocusX + 180, dad.FocusY, 0.4f, Ease.CubeOut); Assets.Play("Gun_Prep"); });
            After(wait + 4.4f, () => { dad.PlayAnim("kickCan", true, true); Assets.Play("Kick_Can_UP"); can.Visible = true; can.Play("up", true); });
            After(wait + 4.9f, () => { dad.PlayAnim("kneeCan", true, true); Assets.Play("Kick_Can_FORWARD"); can.Play("forward", true); });
            After(wait + 5.1f, () =>
            {
                bf.PlayAnim("intro2", true, true);
                Assets.Play("shot" + Util.Int(1, 4));
                Pan(dad.FocusX + 100, dad.FocusY, 1, Ease.QuadInOut);
                can.Dead = true;
                World.Insert(Math.Max(0, World.IndexOf(pile)), new SprayCan(pile.X - 430, pile.Y - 840, c => { }).Shoot());
                darkFor = 1.4f;
            });
            After(wait + 5.9f, () => { dad.PlayAnim("laughCutscene", true, true); Assets.Play("darnell_laugh", 0.6f); });
            After(wait + 6.2f, () => { gf.PlayAnim("laughCutscene", true, true); Assets.Play("nene_laugh", 0.6f); });
            After(wait + 8, () =>
            {
                World.Remove(black);
                Hud.Visible = true;
                zoom = Cam.Zoom;
                ZoomTo(defaultZoom, 2, Ease.SineInOut);
                Pan(dad.FocusX + 180, dad.FocusY, 2, Ease.SineInOut);
                Music.Stop();
                StartCountdown();
            });
        }

        private void Shake(float strength, float seconds) { shake = strength; shakeTime = seconds; }

        private bool PlayerKind(Note n, bool miss, double diff)
        {
            if (n.Kind == "censor" && !miss) { bf.Sing(Dirs[n.Dir], "-censor"); return true; }
            if (!n.Kind.StartsWith("weekend-1-")) return false;
            string kind = n.Kind.Substring(10);
            if (Blazin) { rain.Speed += 0.7f; Fight(kind, miss, diff > Conductor.Good); return true; }
            if (kind == "cockgun")
            {
                if (!miss) { bf.PlayAnim("cock", true, true); Assets.Play("Gun_Prep"); }
                Look(false);
                return true;
            }
            if (kind != "firegun") return false;
            var can = cans.FirstOrDefault(c => c.Flying);
            if (miss)
            {
                bf.PlayAnim("shootMISS", true, true);
                Assets.Play("Pico_Bonk");
                health -= 0.45f;
                if (health <= 0) exploded = true;
                return true;
            }
            bf.PlayAnim("shoot", true, true);
            Assets.Play("shot" + Util.Int(1, 4));
            if (can != null) { can.Play("shot", true); darkFor = 1.4f; }
            return true;
        }

        private bool OpponentKind(Note n)
        {
            if (!n.Kind.StartsWith("weekend-1-")) return false;
            string kind = n.Kind.Substring(10);
            if (kind == "lightcan") { dad.PlayAnim("lightCan", true, true); Look(true); }
            else if (kind == "kneecan") dad.PlayAnim("kneeCan", true, true);
            else if (kind == "kickcan")
            {
                dad.PlayAnim("kickCan", true, true);
                var pile = props["spraycanPile"];
                var can = new SprayCan(pile.X - 430, pile.Y - 840, c => { if (!dead) World.Add(new OneShot(c.X + 1050, c.Y + 150, "spraypaintExplosionEZ", "explosion round 1 short0")); });
                cans.Add(can);
                World.Insert(Math.Max(0, World.IndexOf(pile)), can);
            }
            else return false;
            return true;
        }

        private void Front(Character who, bool front)
        {
            var other = who == bf ? (Character)dad : bf;
            int a = World.IndexOf(who), b = World.IndexOf(other);
            if (a < 0 || b < 0 || a > b == front) return;
            World[a] = other; World[b] = who;
        }

        private void Move(Character who, string anim)
        {
            if (anim == "punchHigh" || anim == "punchLow")
            {
                bool swap = who == bf ? punchSwap = !punchSwap : punchSwapDad = !punchSwapDad;
                anim += swap ? "1" : "2";
            }
            who.PlayAnim(anim, anim != "idle");
            Front(who, anim.StartsWith("punch") || anim == "uppercut" || anim == "uppercutPrep");
            if (anim == "block") Shake(0.002f, 0.1f);
            else if (anim.StartsWith("hit")) Shake(0.0025f, 0.15f);
            else if (anim == "uppercutHit") Shake(0.005f, 0.25f);
        }

        private void Fight(string kind, bool miss, bool poor)
        {
            bool low = health <= 0.6f, prepping = dad.AnimName == "uppercutPrep";
            string pico = miss ? "hitHigh" : "idle", darnell = miss ? "punchHigh" : "idle";
            if (miss && dad.AnimName.StartsWith("uppercut") && !prepping && dad.AnimName != "uppercutHit") { Move(bf, "uppercutHit"); return; }
            if (miss && prepping) { Move(bf, "hitHigh"); Move(dad, "uppercut"); return; }
            if (miss && health <= 0.05f) { Move(bf, "hitLow"); Move(dad, "punchLow"); return; }
            if (!miss && poor && low && prepping) { Move(bf, "punchHigh"); return; }
            if (!miss && poor && low && Util.Chance(30)) { Move(bf, "block"); Move(dad, "uppercutPrep"); return; }
            if (noUppercut)
            {
                noUppercut = false;
                Move(bf, miss ? "hitHigh" : "block");
                Move(dad, "punchHigh");
                return;
            }
            bool high = kind.Contains("high"), spin = kind.EndsWith("spin"), isLow = kind.Contains("low");
            if (kind.StartsWith("punch"))
            {
                pico = miss ? spin ? "hitSpin" : isLow ? "hitLow" : "hitHigh" : isLow ? "punchLow" : "punchHigh";
                darnell = miss ? isLow ? "punchLow" : "punchHigh" : kind.EndsWith("blocked") ? "block" : kind.EndsWith("dodged") ? "dodge" : spin ? "hitSpin" : high ? "hitHigh" : "hitLow";
            }
            else if (kind.StartsWith("block") || kind.StartsWith("dodge") || kind.StartsWith("hit"))
            {
                string hurt = spin ? "hitSpin" : isLow ? "hitLow" : "hitHigh";
                pico = miss || kind.StartsWith("hit") ? hurt : kind.StartsWith("block") ? "block" : "dodge";
                darnell = isLow ? "punchLow" : "punchHigh";
            }
            else
                switch (kind)
                {
                    case "picouppercutprep": pico = miss ? "punchHigh" : "uppercutPrep"; darnell = miss ? "hitHigh" : null; noUppercut = miss; break;
                    case "picouppercut": pico = "uppercut"; darnell = miss ? "dodge" : "uppercutHit"; break;
                    case "darnelluppercutprep": pico = "idle"; darnell = "uppercutPrep"; break;
                    case "darnelluppercut": pico = "uppercutHit"; darnell = "uppercut"; break;
                    case "fakeout": pico = miss ? "hitHigh" : "fakeout"; darnell = "cringe"; break;
                    case "taunt": pico = bf.AnimName == "fakeout" ? "taunt" : "idle"; darnell = dad.AnimName == "cringe" ? "pissed" : "idle"; break;
                    case "idle": pico = darnell = "idle"; break;
                }
            Move(bf, pico);
            if (darnell != null) Move(dad, darnell);
        }

        private void StreetBeat()
        {
            bool change = TotalBeats == lastLight + lightWait;
            Sprite cars = props["phillyCars"], cars2 = props["phillyCars2"];
            if (Util.Chance(10) && !change && carFree)
            {
                carFree = false;
                if (!lightsStop) Drive(cars, -8, 18, Ease.Linear, 0, () => carFree = true, 1263.4f, 850.7f, 2093.4f, 761.7f, 2795.4f, 998.7f);
                else Drive(cars, -7, -5, Ease.CubeOut, 0, () => { carWaiting = true; if (!lightsStop) LeaveLights(); }, 1173.4f, 860.7f, 1383.4f, 835.7f, 1563.4f, 826.7f);
            }
            if (Util.Chance(10) && !change && car2Free && !lightsStop)
            {
                car2Free = false;
                Drive(cars2, 18, -8, Ease.Linear, 0, () => car2Free = true, 2795.4f, 1018.7f, 2093.4f, 781.7f, 1263.4f, 870.7f);
            }
            if (!change) return;
            lastLight = TotalBeats;
            lightsStop = !lightsStop;
            props["phillyTraffic"].Play(lightsStop ? "tored" : "togreen", true);
            lightWait = lightsStop ? 20 : 30;
            if (!lightsStop && carWaiting) LeaveLights();
        }

        private void LeaveLights()
        {
            carWaiting = false;
            Drive(props["phillyCars"], -5, 18, t => 1 - (float)Math.Cos(t * Math.PI / 2), Util.Float(0.2f, 1.2f), () => carFree = true, 1563.4f, 826.7f, 2093.4f, 761.7f, 2795.4f, 998.7f, false);
        }

        private void Drive(Sprite s, float turnFrom, float turnTo, Func<float, float> ease, float delay, Action done, float x0, float y0, float x1, float y1, float x2, float y2, bool pick = true)
        {
            float seconds = Util.Float(1.8f, 3);
            if (pick)
            {
                int kind = Util.Int(1, 4);
                s.Play("car" + kind, true);
                s.SetOffset(kind == 1 ? 0 : kind == 2 ? 20 : kind == 3 ? 30 : 10, kind == 1 ? 0 : kind == 2 ? -15 : kind == 3 ? 50 : 60);
                seconds = kind == 1 ? Util.Float(1, 1.7f) : kind == 2 ? Util.Float(0.6f, 1.2f) : Util.Float(1.5f, 2.5f);
            }
            Tween(seconds, ease, t =>
            {
                float u = 1 - t;
                s.X = u * u * x0 + 2 * u * t * x1 + t * t * x2;
                s.Y = u * u * y0 + 2 * u * t * y1 + t * t * y2;
                s.Angle = turnFrom + (turnTo - turnFrom) * t;
            }, delay, done);
        }
    }
}

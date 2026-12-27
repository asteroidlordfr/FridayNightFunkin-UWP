using System;
using System.Collections.Generic;
using System.Linq;

namespace FNF
{
    public class NoteSplash : Sprite
    {
        private static readonly string[] Names = { "purple", "blue", "green", "red" };

        public NoteSplash(Note note)
        {
            int kind = Util.Int(1, 2);
            SetAtlas(Assets.Sparrow("noteSplashes"));
            AddByPrefix("splash", "note impact " + kind + (kind == 1 && note.Dir == 1 ? "  " : " ") + Names[note.Dir], 24 + Util.Int(-2, 2), false);
            Play("splash");
            ScrollX = ScrollY = 0;
            Alpha = 0.6f;
            X = note.X;
            Y = note.UpsideDown ? Game.Height - note.Y - note.Height : note.Y;
            UpdateHitbox();
            SetOffset(Width * 0.3f, Height * 0.3f);
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            if (AnimFinished) Dead = true;
        }
    }

    public class Runner : Sprite
    {
        private readonly double time;
        private readonly bool goingRight;
        private readonly float speed = Util.Float(0.6f, 1), ending = Util.Float(50, 200);

        public Runner(float y, double time, bool goingRight) : base(500, y)
        {
            this.time = time;
            this.goingRight = goingRight;
            SetAtlas(Assets.Sparrow("week7/tankmanKilled1"));
            AddByPrefix("run", "tankman running", 24);
            AddByPrefix("shot", "John Shot " + Util.Int(1, 2), 24, false);
            Play("run");
            SetFrame(Util.Int(0, FrameCount - 1));
            UpdateHitbox();
            Resize(0.8f);
            FlipX = goingRight;
            Visible = false;
        }

        public override void Update(float dt)
        {
            base.Update(dt);
            double now = Conductor.SongPosition;
            if (AnimName == "run")
            {
                float gone = (float)(now - time) * speed;
                X = goingRight ? Game.Width * 0.02f - ending + gone : Game.Width * 0.74f + ending - gone;
            }
            Visible = X < Game.Width * 1.2f && X > Game.Width * -0.5f;
            if (now > time)
            {
                Play("shot");
                if (goingRight) SetOffset(300, 200);
            }
            if (AnimName == "shot" && CurFrame >= FrameCount - 1) Dead = true;
        }
    }

    public partial class PlayState
    {
        private readonly List<Sprite> foreground = new List<Sprite>();
        private readonly List<NoteSplash> splashes = new List<NoteSplash>();
        private Sprite rollingTank, watchtower;
        private Film film;
        private float tankAngle = Util.Int(-90, 45);
        private readonly float tankSpeed = Util.Float(5, 7);

        private static readonly string[] TankImages =
        {
            "tankSky", "tankClouds", "tankMountains", "tankBuildings", "tankRuins", "smokeLeft", "smokeRight", "tankWatchtower",
            "tankRolling", "tankGround", "tank0", "tank1", "tank2", "tank3", "tank4", "tank5"
        };

        private bool HasFilm { get { return stage == "tank" && HasCutscenes; } }

        private static Sprite Tank(string image, float x, float y, float scrollX, float scrollY) { return new Sprite(x, y, "week7/" + image).Scroll(scrollX, scrollY); }

        private static Sprite TankAnim(string image, string prefix, float x, float y, float scrollX, float scrollY, bool loop)
        {
            var s = Animated(x, y, "week7/" + image).Scroll(scrollX, scrollY).AddByPrefix("idle", prefix, 24, loop);
            s.Play("idle");
            return s;
        }

        private void Tankmanstage()
        {
            defaultZoom = 0.9f;
            Put(Tank("tankSky", -400, -400, 0, 0));
            Put(Tank("tankClouds", Util.Int(-700, -100), Util.Int(-20, 20), 0.1f, 0.1f)).VelX = Util.Float(5, 15);
            Put(Tank("tankMountains", -300, -20, 0.2f, 0.2f).Resize(1.2f));
            Put(Tank("tankBuildings", -200, 0, 0.3f, 0.3f).Resize(1.1f));
            Put(Tank("tankRuins", -200, 0, 0.35f, 0.35f).Resize(1.1f));
            Put(TankAnim("smokeLeft", "SmokeBlurLeft", -200, -100, 0.4f, 0.4f, true));
            Put(TankAnim("smokeRight", "SmokeRight", 1100, -100, 0.4f, 0.4f, true));
            watchtower = Put(TankAnim("tankWatchtower", "watchtower gradient color", 100, 50, 0.5f, 0.5f, false));
            rollingTank = Put(TankAnim("tankRolling", "BG tank w lighting", 300, 300, 0.5f, 0.5f, true));
            if (song.Key == "stress")
            {
                Put(new Runner(600, 10, true));
                foreach (var n in Song.PicoNotes())
                    if (Util.Chance(16)) Put(new Runner(200 + Util.Int(50, 100), n[0], n[1] < 2));
            }
            Put(Tank("tankGround", -420, -150, 1, 1).Resize(1.15f));
            TankMovement(0);

            foreground.Add(TankAnim("tank0", "fg", -500, 650, 1.7f, 1.5f, false));
            foreground.Add(TankAnim("tank1", "fg", -300, 750, 2, 0.2f, false));
            foreground.Add(TankAnim("tank2", "foreground", 450, 940, 1.5f, 1.5f, false));
            foreground.Add(TankAnim("tank4", "fg", 1300, 900, 1.5f, 1.5f, false));
            foreground.Add(TankAnim("tank5", "fg", 1620, 700, 1.5f, 1.5f, false));
            foreground.Add(TankAnim("tank3", "fg", 1300, 1200, 3.5f, 2.5f, false));
        }

        private void TankMovement(float dt)
        {
            tankAngle += dt * tankSpeed;
            double a = (tankAngle + 180) * Math.PI / 180;
            rollingTank.Angle = tankAngle - 75;
            rollingTank.X = 400 + (float)Math.Cos(a) * 1500;
            rollingTank.Y = 1300 + (float)Math.Sin(a) * 1100;
        }

        private void TankBeat()
        {
            watchtower.Play("idle");
            foreach (var s in foreground) s.Play("idle");
        }

        private void TankIntro()
        {
            if (film == null) { StartCountdown(); return; }
            Cam.Zoom = defaultZoom * 1.2f;
            Cam.TargetX += 100;
            Cam.TargetY += 100;
            film.Start();
        }

        private void UpdateFilm(float dt)
        {
            if (!film.Update(dt)) return;
            film.Dispose();
            film = null;
            float from = Cam.Zoom;
            Tween((float)(Conductor.Crochet / 1000 * 5), Ease.QuadInOut, p => Cam.Zoom = from + (defaultZoom - from) * p);
            Cam.TargetX = dad.MidX + 150;
            Cam.TargetY = dad.MidY - 100;
            StartCountdown();
        }
    }
}
